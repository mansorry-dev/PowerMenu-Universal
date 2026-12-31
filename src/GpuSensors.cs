using System;
using System.Collections.Generic;
using System.Management;
using System.Diagnostics;
using System.Linq;

namespace PowerMenu {
    // Read-only fallback. Energy history still requires a counter or a user-supplied wall estimate.
    sealed class GpuSensors {
        internal double Load=-1;
        internal double? Watts;
        internal uint? Temperature;
        string selected;
        static readonly object gate=new object();
        static GpuSensors latest;
        static readonly Stopwatch age=new Stopwatch();

        public static GpuSensors Current(){
            lock(gate){
                if(latest!=null && age.ElapsedMilliseconds<2800)return latest;
                var result=new GpuSensors();
                foreach(var provider in new[]{"LibreHardwareMonitor","OpenHardwareMonitor"}){
                    try{
                        using(var search=new ManagementObjectSearcher(@"root\"+provider,
                            "SELECT Name, Identifier, SensorType, Value FROM Sensor WHERE SensorType='Temperature' OR SensorType='Load' OR SensorType='Power'"))
                        using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
                            if(row["Value"]!=null)result.Add(Convert.ToString(row["Identifier"]),Convert.ToString(row["SensorType"]),
                                Convert.ToString(row["Name"]),Convert.ToDouble(row["Value"]));
                        }
                    }catch(ManagementException){} catch(UnauthorizedAccessException){} catch(System.Runtime.InteropServices.COMException){}
                    if(result.selected!=null)break;
                }
                // A Windows engine is split into process instances. Sum per engine and show the busiest one.
                if(result.Load<0)try{
                    var engines=new Dictionary<string,double>();
                    using(var search=new ManagementObjectSearcher(@"root\cimv2",
                        "SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"))
                    using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
                        if(row["UtilizationPercentage"]!=null)AddEngine(engines,Convert.ToString(row["Name"]),Convert.ToDouble(row["UtilizationPercentage"]));
                    }
                    if(engines.Count>0)result.Load=engines.Values.Max();
                }catch(ManagementException){}catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}
                latest=result;age.Restart();return latest;
            }
        }
        internal static void AddEngine(Dictionary<string,double> totals,string name,double value){
            int pos=name.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);
            if(pos<0 || value<0 || value>100 || double.IsNaN(value))return;
            string engine=name.Substring(pos);double prior;
            totals.TryGetValue(engine,out prior);
            totals[engine]=Math.Min(100,prior+value);
        }
        internal void Add(string id,string type,string label,double value){
            var parts=id.ToLowerInvariant().Trim('/').Split('/');
            if(parts.Length<4 || !parts[0].Contains("gpu") || value<0 || double.IsNaN(value))return;
            string device=parts[0]+"/"+parts[1];
            if(selected!=null && device!=selected)return;
            label=label.ToLowerInvariant();
            if(type=="Load" && value<=100 && (label=="gpu core" || label=="gpu total" || label=="gpu d3d 3d" || label=="d3d 3d" || label=="gpu utilization"))
                Load=Math.Max(Load,value);
            else if(type=="Temperature" && value>0 && value<150 && (label=="gpu core" || label=="gpu temperature" || label=="gpu"))
                Temperature=(uint)Math.Round(value);
            else if(type=="Power" && value<2000 && (label=="gpu package" || label=="gpu power" || label=="gpu total" || label=="gpu board power"))
                Watts=value;
            else return;
            selected=device;
        }
        public void Apply(LoadMeter meter){
            meter.Gpu=Load;meter.Temperature=Temperature;meter.GpuWatts=Watts;
            if(Load<0 && !Watts.HasValue && !Temperature.HasValue)return;
            meter.GpuText=(Load>=0?Load.ToString("F0")+" %":L.T("Нет данных","No data"))+
                (Temperature.HasValue?"   ·   "+Temperature.Value+" °C":"")+
                (Watts.HasValue?"   ·   "+Watts.Value.ToString("F1")+L.T(" Вт"," W"):"");
        }
    }
}
