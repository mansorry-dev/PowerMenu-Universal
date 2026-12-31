using System;
using System.Collections.Generic;
using System.Management;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace PowerMenu {
    // Read optional published sensor values. No kernel driver or hardware writes.
    sealed class Sensors {
        public double? Cpu;
        public string Rpm=L.T("Обороты вентиляторов и помпы · нет данных","Fan and pump speeds · no data");
        public static Sensors Read() {
            var result=new Sensors();
            foreach(string provider in new[]{"LibreHardwareMonitor","OpenHardwareMonitor"}) {
                try {
                    var fans=new List<string>();
                    using(var search=new ManagementObjectSearcher(@"root\"+provider,
                        "SELECT Name, Identifier, SensorType, Value FROM Sensor WHERE SensorType='Temperature' OR SensorType='Fan'"))
                    using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
                        if(row["Value"]==null)continue;
                        double value=Convert.ToDouble(row["Value"]);
                        string name=Convert.ToString(row["Name"]);
                        if((string)row["SensorType"]=="Fan") fans.Add(name+" "+value.ToString("F0")+L.T(" об/мин"," RPM"));
                        else if(Convert.ToString(row["Identifier"]).ToLowerInvariant().Contains("cpu") && value>0 && value<150)
                            result.Cpu=Math.Max(result.Cpu??0,value);
                    }
                    if(fans.Count>0)result.Rpm=string.Join("    ·    ",fans);
                    break;
                }catch(Exception){}
            }
            return result;
        }
        public string Temperatures(LoadMeter meter) {
            return L.T("ЦП (макс.)  ","CPU (max.)  ")+(Cpu.HasValue?Cpu.Value.ToString("F0")+" °C":L.T("нет данных","no data"))+
                "      GPU  "+(meter.Temperature.HasValue?meter.Temperature+" °C":L.T("нет данных","no data"));
        }
    }

    sealed class Trend : Control {
        readonly List<double[]> points=new List<double[]>();
        public Trend(){DoubleBuffered=true;BackColor=UI.Surface;}
        public void Add(LoadMeter sample) {
            points.Add(new[]{sample.Cpu,sample.Gpu,sample.Ram});
            if(points.Count>60)points.RemoveAt(0);
            Invalidate();
        }
        public static readonly Color[] Colors={Color.FromArgb(32,153,220),Color.FromArgb(17,169,121),Color.FromArgb(219,134,48)};
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var line=new Pen(UI.Edge))for(int j=1;j<4;j++)g.DrawLine(line,0,j*Height/4,Width,j*Height/4);
            for(int k=0;k<3;k++)using(var p=new Pen(Colors[k],UI.Px(2))){
                for(int i=1;i<points.Count;i++) {
                    double a=points[i-1][k],b=points[i][k];
                    if(a<0 || b<0)continue;
                    float step=(Width-2)/59f;
                    g.DrawLine(p,(i-1)*step,1+(Height-3)*(float)(1-a/100),i*step,1+(Height-3)*(float)(1-b/100));
                }
            }
        }
    }
}
