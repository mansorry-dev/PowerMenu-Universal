using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;

namespace PowerMenu {
    public sealed class EnergyDay {
        public long Boot,Day,Active;
        public long[] ByMode=new long[4];
        public decimal Millijoules;
        public bool Estimated,Missing;
    }

    public sealed class EnergyLog {
        public long Boot,LastUtc,Awake;
        public int Period;
        public ulong? Counter;
        public List<EnergyDay> Days=new List<EnergyDay>();
    }

    // One writer on the UI thread, shared by the tray and both monitor entry points.
    sealed class EnergyHistory {
        [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out long ticks);
        static readonly XmlSerializer Serializer=new XmlSerializer(typeof(EnergyLog));
        readonly string file;
        readonly EnergyLog log;
        readonly bool readOnly;
        long saved;
        bool busy;
        public string Warning="";
        public bool Fallback;
        internal Func<int> CurrentMode;
        public int Period {
            get {return log.Period>=0 && log.Period<4?log.Period:0;}
            set {
                if(value<0 || value>3 || value==log.Period)return;
                log.Period=value;
                saved=0;
                Save();
            }
        }
        public DateTime Boot {get {return new DateTime(log.Boot,DateTimeKind.Utc);}}
        public DateTime First {get {return new DateTime(log.Days.Count==0?log.Boot:log.Days.Min(x=>x.Boot),DateTimeKind.Utc);}}
        public static DateTime StartDate(DateTime local,int period) {
            if(period==2)return local.Date.AddDays(-((int)local.DayOfWeek+6)%7);
            if(period==3)return local.Date.AddDays(1-local.Day);
            return local.Date;
        }
        static DateTime? LastStart() {
            // 0 = full boot, 1 = hybrid boot. A hibernation resume is not a new session.
            const string filter="*[System[Provider[@Name='Microsoft-Windows-Kernel-Boot'] and EventID=27]]";
            try {
                var q=new EventLogQuery("System",PathType.LogName,filter){ReverseDirection=true};
                using(var reader=new EventLogReader(q)) {
                    for(int i=0;i<128;i++)using(var e=reader.ReadEvent()) {
                        if(e==null)break;
                        if(!e.TimeCreated.HasValue || e.Properties.Count==0)continue;
                        int type=Convert.ToInt32(e.Properties[0].Value);
                        if(type==0 || type==1)return e.TimeCreated.Value.ToUniversalTime();
                    }
                }
            } catch(Exception) {}
            return null;
        }
        public static EnergyHistory Open() {
            string path=Path.Combine(Options.LocalFolder,"energy-history.xml");
            DateTime? start=LastStart();
            var history=new EnergyHistory(start??DateTime.UtcNow,path);
            history.Fallback=!start.HasValue;
            return history;
        }
        internal EnergyHistory(DateTime boot,string path=null) {
            file=path;
            if(file!=null && File.Exists(file)) {
                try {
                    using(var input=File.OpenRead(file))log=(EnergyLog)Serializer.Deserialize(input);
                    if(log.Days==null || log.Boot<=0 || log.Boot>DateTime.MaxValue.Ticks || log.LastUtc>DateTime.MaxValue.Ticks ||
                       log.Days.Any(x=>x==null || x.Active<0 || x.Boot<=0 || x.Boot>DateTime.MaxValue.Ticks || x.Millijoules<0))
                        throw new InvalidDataException();
                } catch(Exception) {
                    log=null;readOnly=true;Warning=L.T("История не читается. Исходный файл сохранён.","Cannot read history. Original file retained.");
                }
            }
            if(log==null)log=new EnergyLog();
            if(log.Boot!=boot.Ticks) {
                log.Boot=boot.Ticks;log.LastUtc=0;log.Awake=0;log.Counter=null;
            }
        }
        // Recover sleep gaps on first install, or when a pause straddles midnight.
        static List<Tuple<DateTime,DateTime>> AwakeParts(DateTime start,DateTime end) {
            var parts=new List<Tuple<DateTime,DateTime>>();
            var next=end;
            try {
                var q=new EventLogQuery("System",PathType.LogName,
                    "*[System[Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1]]"){ReverseDirection=true};
                using(var reader=new EventLogReader(q)) {
                    while(next>start)using(var e=reader.ReadEvent()) {
                        if(e==null || e.TimeCreated.Value.ToUniversalTime()<=start)break;
                        var xml=new XmlDocument();xml.LoadXml(e.ToXml());
                        DateTime sleep=XmlConvert.ToDateTime(xml.SelectSingleNode("//*[@Name='SleepTime']").InnerText,XmlDateTimeSerializationMode.Utc);
                        DateTime wake=XmlConvert.ToDateTime(xml.SelectSingleNode("//*[@Name='WakeTime']").InnerText,XmlDateTimeSerializationMode.Utc);
                        if(wake<=start)break;
                        if(wake>next || wake<=sleep || sleep<start)continue;
                        if(wake<next)parts.Add(Tuple.Create(wake,next));
                        next=sleep;
                    }
                }
            } catch(Exception) {}
            if(next>start)parts.Add(Tuple.Create(start,next));
            parts.Reverse();
            return parts;
        }
        internal void Record(DateTime now,long awake,ulong? mj,double? watts,bool recoverSleep=false) {
            if(now.Ticks<=log.LastUtc || now<=Boot)return;
            bool initial=log.LastUtc==0;
            var start=initial?Boot:new DateTime(log.LastUtc,DateTimeKind.Utc);
            long wall=(now-start).Ticks;
            long ticks=initial || awake<log.Awake ? wall : awake-log.Awake;
            // Avoid accumulating timer quantization error in short samples.
            if(Math.Abs(ticks-wall)<TimeSpan.TicksPerSecond/10)ticks=wall;
            var parts=recoverSleep && (initial || wall-ticks>TimeSpan.TicksPerMinute)
                ? AwakeParts(start,now) : new List<Tuple<DateTime,DateTime>>{Tuple.Create(start,now)};
            long span=parts.Sum(p=>(p.Item2-p.Item1).Ticks);
            ticks=Math.Min(span,ticks);
            decimal seconds=ticks/(decimal)TimeSpan.TicksPerSecond;
            // A cumulative NVML counter can contain energy from previous fast boots.
            decimal? delta=null;
            if(mj.HasValue && log.Counter.HasValue && mj.Value>=log.Counter.Value) {
                decimal diff=mj.Value-log.Counter.Value;
                if(diff<=seconds*1500000m)delta=diff;
            }
            bool estimated=!delta.HasValue;
            if(estimated && watts.HasValue)delta=(decimal)watts.Value*seconds*1000m;
            int mode=-1;
            if(CurrentMode!=null && !initial && wall<TimeSpan.TicksPerMinute)try{mode=CurrentMode();}catch{}
            long assigned=0,elapsed=0;
            foreach(var part in parts) {
                var cursor=part.Item1;
                while(cursor<part.Item2) {
                    var local=cursor.ToLocalTime();
                    var until=local.Date.AddDays(1).ToUniversalTime();
                    if(until>part.Item2 || until<=cursor)until=part.Item2;
                    elapsed+=(until-cursor).Ticks;
                    long total=(long)((decimal)ticks*elapsed/span);
                    long slice=total-assigned;
                    assigned=total;cursor=until;
                    if(slice<=0)continue;
                    var d=log.Days.LastOrDefault(x=>x.Day==local.Date.Ticks && x.Boot==log.Boot);
                    if(d==null) {d=new EnergyDay {Day=local.Date.Ticks,Boot=log.Boot};log.Days.Add(d);}
                    d.Active+=slice;
                    if(mode>=0 && mode<4 && d.ByMode.Length==4)d.ByMode[mode]+=slice;
                    d.Millijoules+=delta.GetValueOrDefault()*slice/ticks;
                    d.Estimated|=estimated;
                    d.Missing|=!delta.HasValue;
                }
            }
            log.Counter=mj;log.LastUtc=now.Ticks;log.Awake=awake;
            if(now.Ticks-saved>=30*TimeSpan.TicksPerSecond)Save();
        }
        public EnergyDay Total(int period,DateTime local) {
            var total=new EnergyDay();
            long from=StartDate(local,period).Ticks;
            foreach(var d in log.Days) {
                if(period==0 ? d.Boot!=log.Boot : d.Day<from || d.Day>local.Date.Ticks)continue;
                if(d.ByMode.Length==4)for(int i=0;i<4;i++)total.ByMode[i]+=d.ByMode[i];
                total.Active+=d.Active;total.Millijoules+=d.Millijoules;
                total.Estimated|=d.Estimated;total.Missing|=d.Missing;
            }
            return total;
        }
        public void AddSample(LoadMeter meter) {
            long awake;
            if(QueryUnbiasedInterruptTime(out awake))
                Record(DateTime.UtcNow,awake,meter.EnergyMj,meter.GpuWatts,true);
        }
        public async void Tick() {
            if(busy || DateTime.UtcNow.Ticks-log.LastUtc<15*TimeSpan.TicksPerSecond)return;
            busy=true;
            long before=log.LastUtc;
            try {
                var meter=new LoadMeter();
                await Task.Run(()=>meter.Read(false));
                if(log.LastUtc==before)AddSample(meter);
            } catch(Exception) {Warning=L.T("Не удалось обновить расход.","Could not update usage.");}
            finally {busy=false;}
        }
        public void Save() {
            if(readOnly || file==null || log.LastUtc==0 || saved==log.LastUtc)return;
            string tmp=file+".tmp";
            try {
                using(var output=File.Create(tmp))Serializer.Serialize(output,log);
                if(File.Exists(file))File.Replace(tmp,file,null);
                else File.Move(tmp,file);
                saved=log.LastUtc;Warning="";
            } catch(Exception) {Warning=L.T("Не удалось записать историю на диск.","Could not save history to disk.");}
        }
    }
}
