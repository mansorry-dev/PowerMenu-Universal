using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerMenu {
    sealed class LoadMeter {
        const string Nv=@"C:\Windows\System32\nvml.dll";
        [DllImport(Nv)] static extern int nvmlInit_v2();
        [DllImport(Nv)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr d);
        [DllImport(Nv)] static extern int nvmlDeviceGetTemperature(IntPtr d,uint sensor,out uint temp);
        [DllImport(Nv)] static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint mw);
        [DllImport(Nv)] static extern int nvmlDeviceGetUtilizationRates(IntPtr d,out Util util);
        [DllImport(Nv)] static extern int nvmlShutdown();
        [DllImport(Nv)] static extern int nvmlDeviceGetTotalEnergyConsumption(IntPtr d,out ulong energy);
        public static bool Supported() {
            try {
                if(nvmlInit_v2()!=0) return false;
                try {
                    IntPtr d;ulong e;
                    return nvmlDeviceGetHandleByIndex_v2(0,out d)==0 && nvmlDeviceGetTotalEnergyConsumption(d,out e)==0;
                } finally {nvmlShutdown();}
            } catch(Exception) {return false;}
        }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory data);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input input);
        [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level,IntPtr input,int size,[Out]uint[] values,int bytes);
        struct Input {public uint size,time;}
        struct Util {public uint gpu,memory;}
        struct Memory {public uint size,load;public ulong total,available,page,freePage,virt,freeVirt,extended;}
        ulong previous,rest;
        public double Cpu=-1,Gpu=-1,Ram=-1;
        public uint Idle;
        public ulong? EnergyMj;
        public double? GpuWatts;
        public uint? Temperature;
        public string CpuText="…",GpuText="…",RamText="…";
        public void Read(bool includeOtherGpu=true) {
            ulong i,k,u;
            Cpu=Gpu=Ram=-1;Idle=0;EnergyMj=null;GpuWatts=null;Temperature=null;
            if(GetSystemTimes(out i,out k,out u)) {
                if(previous>0 && k+u>previous) Cpu=Math.Max(0,100-100.0*(i-rest)/(k+u-previous));
                previous=k+u;rest=i;
            }
            Input input=new Input{size=8};
            if(GetLastInputInfo(ref input)) Idle=unchecked((uint)Environment.TickCount-input.time)/1000;
            var clocks=new uint[6*Environment.ProcessorCount];
            CpuText=Cpu<0?L.T("Измеряем…","Measuring…"):Cpu.ToString("F0")+" %";
            if(CallNtPowerInformation(11,IntPtr.Zero,0,clocks,clocks.Length*4)==0 && clocks[2]>0)
                CpuText+="   ·   "+clocks[2]+L.T(" МГц (ядро 0)"," MHz (core 0)");
            Memory m=new Memory{size=64};
            RamText=L.T("Нет данных","No data");
            if(GlobalMemoryStatusEx(ref m)) {
                Ram=m.load;
                RamText=String.Format(L.T("{0:F1} из {1:F1} ГБ   ·   {2} %","{0:F1} of {1:F1} GB   ·   {2} %"),(m.total-m.available)/1073741824.0,m.total/1073741824.0,m.load);
            }
            GpuText=L.T("Датчики недоступны","Sensors unavailable");
            if(!Hardware.Current.Telemetry) {
                if(includeOtherGpu)GpuSensors.Current().Apply(this);
                return;
            }
            try {
                if(nvmlInit_v2()!=0) return;
                try {
                    IntPtr d;Util util;uint temp,mw;
                    if(nvmlDeviceGetHandleByIndex_v2(0,out d)!=0)return;
                    ulong mj;
                    if(nvmlDeviceGetTotalEnergyConsumption(d,out mj)==0)EnergyMj=mj;
                    if(nvmlDeviceGetPowerUsage(d,out mw)==0)GpuWatts=mw/1000.0;
                    if(nvmlDeviceGetUtilizationRates(d,out util)!=0) return;
                    Gpu=util.gpu;
                    GpuText=Gpu+" %";
                    if(nvmlDeviceGetTemperature(d,0,out temp)==0){Temperature=temp;GpuText+="   ·   "+temp+" °C";}else GpuText+=L.T("   ·   °C нет данных","   ·   °C unavailable");
                    if(GpuWatts.HasValue)GpuText+="   ·   "+GpuWatts.Value.ToString("F1")+L.T(" Вт"," W");
                } finally {nvmlShutdown();}
            } catch(Exception) {}
        }
    }

    sealed class TurboControl {
        public Action<string> Report;
        bool? graphics,launchers;
        Task<string> job;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly LoadMeter idleMeter=new LoadMeter();
        Task sample;
        double due,since=-1,last=-1,launcherDue;
        bool auto;
        public static bool Low(double cpu,double gpu,uint idle) {
            return cpu>=0 && cpu<4 && gpu>=0 && gpu<5 && idle>=10;
        }
        public bool Tick(int mode,Options config,NotifyIcon tray) {
            bool active=mode==0;
            bool g=config.GpuAt(mode) && Hardware.Current.Nvidia,l=active && config.TurboLaunchers;
            double now=clock.Elapsed.TotalSeconds;
            if(job!=null && job.IsCompleted) {
                string error=job.Result; job=null;
                if(error!=null){
                    if(Report!=null)Report(L.T("Производительность · ","Performance · ")+error);
                    tray.ShowBalloonTip(7000,L.T("Производительность","Performance"),error,ToolTipIcon.Warning);
                }
            }
            if(job==null && (graphics!=g || launchers!=l || (l && now>=launcherDue))) {
                bool update=graphics!=g;
                graphics=g;launchers=l;launcherDue=now+30;
                job=Task.Run(delegate {
                    string a=update && Hardware.Current.Nvidia?NvidiaTurbo.Apply(g):null;
                    string b=LauncherPriority.Apply(l);
                    return a??b;
                });
            }
            if(config.AutoEco || !active || !config.TurboReturn || !Hardware.Current.Telemetry) {auto=false;since=-1;last=-1;return false;}
            if(!auto) {auto=true;due=0;since=-1;}
            if(sample!=null && sample.IsCompleted) {
                if(sample.IsFaulted || last<0 || now-last>25 || !Low(idleMeter.Cpu,idleMeter.Gpu,idleMeter.Idle)) since=-1;
                else if(since<0) since=now;
                last=now;sample=null;
                if(since>=0 && now-since>=900 && idleMeter.Idle>=900) {since=-1;return true;}
            }
            if(sample==null && now>=due) {due=now+10;sample=Task.Run(()=>idleMeter.Read());}
            return false;
        }
        public void Close() {
            if(job!=null) job.Wait();
            string a=LauncherPriority.Apply(false),b=Hardware.Current.Nvidia?NvidiaTurbo.Apply(false):null;
            if(a!=null || b!=null) MessageBox.Show(a??b,L.T("Восстановление настроек Турбо","Restore Turbo settings"));
        }
        public void Show(Form owner,Options config) {
            using(var f=new Form()) {
                UI.FormStyle(f,L.T("Турбо · производительность","Turbo · performance"),448,332);
                UI.Label(f,L.T("Турбо","Turbo"),20,12,230,38,17,true);
                UI.Label(f,L.T("Эти настройки действуют только в режиме «Турбо».","These settings apply only in Turbo."),20,49,408,29,10,false).ForeColor=UI.Muted;
                CheckBox[] checks=new CheckBox[3];
                string[] text={L.T("NVIDIA · максимальная производительность","NVIDIA · maximum performance"),L.T("Снизить приоритет Epic Games и Steam","Lower priority of Epic and Steam launchers"),L.T("Вернуть «Обычный» после 15 мин простоя","Return to Normal after 15 min idle")};
                bool[] initial={config.TurboGpu,config.TurboLaunchers,config.TurboReturn};
                for(int i=0;i<3;i++) {
                    checks[i]=new CheckBox {Text=text[i],Checked=initial[i],Bounds=UI.Box(20,87+36*i,413,34),ForeColor=UI.Ink};
                    f.Controls.Add(checks[i]);
                }
                checks[0].Enabled=Hardware.Current.Nvidia;
                checks[2].Enabled=Hardware.Current.Telemetry;
                UI.Label(f,config.AutoEco?L.T("Автовозврат приостановлен, пока включено авто-Эко.","Auto return pauses while Auto Eco is enabled."):Hardware.Current.Telemetry?L.T("Автовозврат срабатывает при отсутствии ввода и низкой нагрузке на процессор и видеокарту. Для долгих расчётов оставьте его выключенным.","Returns when idle with low CPU and GPU load. Keep off during long computations."):L.T("Автовозврат недоступен без датчиков NVIDIA. Управление питанием ЦП работает отдельно.","Auto return requires NVIDIA sensors. CPU power management works independently."),20,198,409,68,9,false).ForeColor=UI.Muted;
                SettingsHub.Actions(f,274);
                if(f.ShowDialog(owner)!=DialogResult.OK) return;
                config.TurboGpu=checks[0].Checked; config.TurboLaunchers=checks[1].Checked; config.TurboReturn=checks[2].Checked;
                try {config.Save();} catch {
                    config.TurboGpu=initial[0];config.TurboLaunchers=initial[1];config.TurboReturn=initial[2];throw;
                }
            }
        }
    }
}
