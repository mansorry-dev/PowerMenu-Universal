using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Management;

namespace PowerMenu {
    sealed partial class PcMonitor {
        Trend plot;
        static string Storage() {
            string drives=string.Join("    ",DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed && x.IsReady)
                .Select(x=>x.Name+"  "+(x.AvailableFreeSpace/1073741824L)+L.T(" из "," of ")+(x.TotalSize/1073741824L)+L.T(" ГБ свободно"," GB free")));
            string thermal="";
            try{
                using(var query=new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage","SELECT DeviceId,Temperature FROM MSFT_StorageReliabilityCounter"))
                using(var items=query.Get())foreach(ManagementObject row in items)using(row){
                    int t=Convert.ToInt32(row["Temperature"]);
                    if(t>0 && t<150)thermal+=L.T("Диск ","Drive ")+row["DeviceId"]+" · "+t+" °C    ";
                }
            }catch{}
            return drives+Environment.NewLine+(thermal==""?L.T("Температура дисков · нет данных","Drive temperatures · no data"):thermal);
        }
        static long[] Traffic(){
            var interfaces=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up &&
                (n.NetworkInterfaceType==NetworkInterfaceType.Ethernet || n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))
                .Select(n=>n.GetIPStatistics()).ToArray();
            if(interfaces.Length==0)return null;
            return new long[]{interfaces.Sum(s=>s.BytesReceived),interfaces.Sum(s=>s.BytesSent)};
        }
        string Forecast(){
            var now=DateTime.Now;
            var day=history.Total(3,now);
            var first=EnergyHistory.StartDate(now,3);
            if(history.First.ToLocalTime()>first)first=history.First.ToLocalTime();
            var span=(now-first).TotalDays;
            decimal? kwh=Estimate(day.Active/(decimal)TimeSpan.TicksPerHour,day.Missing && day.Millijoules==0?(ulong?)null:(ulong)day.Millijoules,options.OtherWatts,options.EcoPcWatts);
            if(span<1 || !kwh.HasValue)return L.T("Прогноз · нужно от 24 часов данных о расходе","Forecast · requires 24 hours of usage data");
            decimal forecast=kwh.Value*DateTime.DaysInMonth(now.Year,now.Month)/(decimal)span;
            return L.T("За месяц при таком расходе  ≈ ","Monthly estimate  ≈ ")+forecast.ToString("F1")+L.T(" кВт·ч  ·  "," kWh  ·  ")+(forecast*options.EcoRate).ToString("F0")+" ₽";
        }
        void Details(){
            using(var f=new Form())using(var timer=new Timer{Interval=2200}){
                UI.FormStyle(f,L.T("Мониторинг ПК","PC monitor"),530,550);
                UI.Label(f,L.T("Нагрузка за последние 2 минуты","Load over the last 2 minutes"),21,12,495,39,15,true);
                string[] titles={L.T("ЦП, %","CPU, %"),"GPU, %",L.T("ОЗУ, %","RAM, %")};
                for(int i=0;i<3;i++)UI.Label(f,titles[i],23+i*160,55,157,24,10,true).ForeColor=Trend.Colors[i];
                plot=new Trend{Bounds=UI.Box(22,87,485,106)};f.Controls.Add(plot);
                var temp=UI.Label(f,L.T("Датчики · опрос…","Sensors · reading…"),22,203,485,26,10,false);
                var net=UI.Label(f,L.T("Сеть · измерение…","Network · measuring…"),22,234,485,26,10,false);
                var disks=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=L.T("Диски · опрос…","Drives · reading…"),
                    BorderStyle=BorderStyle.None,ForeColor=UI.Ink,BackColor=UI.Paper,Bounds=UI.Box(22,269,485,57)};
                f.Controls.Add(disks);
                var times=UI.Label(f,"",22,331,485,88,10,false);
                var money=UI.Label(f,"",22,422,485,32,10,true);
                UI.Label(f,L.T("Время по режимам доступно начиная с версии v5.","Time by mode is based on samples since v5 for this period."),22,459,485,25,9,false).ForeColor=UI.Muted;
                var close=UI.Button(f,L.T("Назад","Back"),378,493,132,42);close.DialogResult=DialogResult.Cancel;f.CancelButton=close;
                long[] before=null;var at=DateTime.UtcNow;
                bool reading=false;int count=0;Sensors sensors=null;
                EventHandler update=async delegate{
                    if(reading)return;reading=true;
                    try{
                        bool full=count++%5==0;
                        var traffic=await Task.Run(delegate{
                            if(full)sensors=Sensors.Read();return Traffic();
                        });
                        if(f.IsDisposed)return;
                        var now=DateTime.UtcNow;
                        double scale=8.0/1000000/Math.Max(0.1,(now-at).TotalSeconds);
                        temp.Text=sensors.Temperatures(meter);
                        if(traffic==null)net.Text=L.T("Сеть · нет данных","Network · no data");
                        else if(before!=null)net.Text=L.T("Сеть  ·  приём ","Network  ·  down ")+Math.Max(0,(traffic[0]-before[0])*scale).ToString("F2")+L.T(" Мбит/с    отдача "," Mbps    up ")+Math.Max(0,(traffic[1]-before[1])*scale).ToString("F2")+L.T(" Мбит/с"," Mbps");
                        before=traffic;at=now;
                        var totals=history.Total(history.Period,DateTime.Now);
                        times.Text=range.Text+Environment.NewLine+L.T("Турбо  ","Turbo  ")+Duration(TimeSpan.FromTicks(totals.ByMode[0]))+L.T("     Обычный  ","     Normal  ")+Duration(TimeSpan.FromTicks(totals.ByMode[1]))+
                            Environment.NewLine+L.T("Эко  ","Eco  ")+Duration(TimeSpan.FromTicks(totals.ByMode[2]))+L.T("     Свои  ","     Custom  ")+Duration(TimeSpan.FromTicks(totals.ByMode[3]));
                        money.Text=Forecast();
                        if(full){string text=await Task.Run(()=>Storage());if(!f.IsDisposed)disks.Text=text;}
                    }catch{if(!f.IsDisposed)disks.Text=L.T("Данные недоступны","Data unavailable");}
                    finally{reading=false;}
                };
                timer.Tick+=update;f.Shown+=delegate{timer.Start();update(null,EventArgs.Empty);};
                try{f.ShowDialog(this);}finally{plot=null;}
            }
        }
    }
}
