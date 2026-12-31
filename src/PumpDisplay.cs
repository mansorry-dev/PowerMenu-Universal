using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Microsoft.Win32;
using System.Threading.Tasks;

namespace PowerMenu {
    // ID-COOLING RLCD 1.5 only. Never send image, power or motor commands.
    sealed class PumpDisplay {
        const string App=@"Software\PowerMenuRU";
        const string Pending="RestorePumpDisplay";
        Task<string> worker;
        int? requested;
        DateTime retry;
        bool warned;
        public string Status {get{return warned?L.T("ошибка","error"):worker!=null?L.T("ожидание","waiting"):requested==-2?L.T("выкл","off"):requested>=0?requested+"%":L.T("авто","auto");}}
        public string Sync(int dark) {
            string error=null;
            if(worker!=null) {
                if(!worker.IsCompleted) return null;
                error=worker.Result;
                worker=null;
                if(error!=null) {
                    if(warned || requested!=dark) error=null;
                    warned=true;
                    retry=DateTime.UtcNow.AddSeconds(15);
                } else {retry=DateTime.MaxValue;warned=false;}
            }
            if(requested!=dark || DateTime.UtcNow>=retry) {
                if(requested!=dark) warned=false;
                requested=dark;
                worker=Task.Run(()=>Apply(dark));
            }
            return error;
        }
        public string Close() {
            if(worker!=null) worker.Wait();
            return Apply(-1);
        }
        // -2 sleeps the LCD, -1 releases it, 0..100 selects a brightness.
        static string Apply(int target) {
            try {
                using(var app=Registry.CurrentUser.CreateSubKey(App)) {
                    if(target==-1 && !object.Equals(app.GetValue(Pending),1)) return null;
                    if(target!=-1) {app.SetValue(Pending,1);app.Flush();}
                    Send(target);
                    if(target==-1)app.DeleteValue(Pending,false);
                }
                return null;
            } catch(Exception e) {return L.T("Экран помпы: ","Pump display: ")+e.GetBaseException().Message;}
        }
        static readonly string Settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"HotSpot\ID-COOLING\config\StreamDockConfig.ini");
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int length,ref Guid guid,string id,int flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid guid,string id,[Out] char[] list,int length,int flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr security,int mode,uint flags,IntPtr template);
        [DllImport("hid.dll",CharSet=CharSet.Unicode)] static extern bool HidD_GetSerialNumberString(SafeFileHandle h,StringBuilder serial,int bytes);
        [DllImport("hid.dll",CharSet=CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h,StringBuilder product,int bytes);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,[Out] ushort[] caps);

        static SafeFileHandle Open(out int brightness) {
            string ini=File.ReadAllText(Settings);
            var matches=Regex.Matches(ini,@"(?m)^\[DeviceBrightness\]\r?\nRLCD_1_5([^=\r\n]+)=(\d{1,3})\r?$");
            if(matches.Count!=1 || !int.TryParse(matches[0].Groups[2].Value,out brightness) || brightness>100)
                throw new IOException(L.T("Не найдена яркость RLCD 1.5 в ID-COOLING.","RLCD 1.5 brightness missing from ID-COOLING."));
            Guid guid;
            HidD_GetHidGuid(out guid);
            int size;
            if(CM_Get_Device_Interface_List_SizeW(out size,ref guid,null,0)!=0) throw new IOException(L.T("Нет списка HID.","HID list missing."));
            var paths=new char[size];
            if(CM_Get_Device_Interface_ListW(ref guid,null,paths,size,0)!=0) throw new IOException(L.T("Не удалось получить список HID.","Could not read the HID list."));
            foreach(string path in new string(paths).Split('\0')) {
                if(!path.StartsWith(@"\\?\hid#vid_2000&pid_3000#",StringComparison.OrdinalIgnoreCase)) continue;
                var h=CreateFile(path,0x40000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
                if(h.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                bool ok=false;
                try {
                    var serial=new StringBuilder(128);
                    var product=new StringBuilder(128);
                    if(!HidD_GetSerialNumberString(h,serial,256) || serial.ToString()!=matches[0].Groups[1].Value) continue;
                    if(!HidD_GetProductString(h,product,256) || product.ToString()!="HOTSPOTEKUSB HID DEMO") continue;
                    IntPtr data;
                    if(!HidD_GetPreparsedData(h,out data)) continue;
                    try {
                        var caps=new ushort[32];
                        if(HidP_GetCaps(data,caps)!=0x110000 || caps[2]!=513 || caps[3]!=1025) continue;
                    } finally {HidD_FreePreparsedData(data);}
                    ok=true;
                    return h;
                } finally {if(!ok) h.Dispose();}
            }
            throw new IOException(L.T("Совместимый экран ID-COOLING не найден.","Compatible ID-COOLING display not found."));
        }
        // RLCD 1.5 CRT commands (CoolerLCD, LcdProtocol.cs). No motor commands.
        internal static byte[] Report(string name,int value) {
            if(name!="HAN" && name!="DIS" && name!="LIG")throw new ArgumentException();
            if(value<0 || value>100)throw new ArgumentOutOfRangeException();
            var report=new byte[1025];
            Encoding.ASCII.GetBytes("CRT\0\0"+name).CopyTo(report,1);
            report[11]=(byte)value;
            return report;
        }
        static void Write(FileStream stream,byte[] report) {
            if(!stream.WriteAsync(report,0,report.Length).Wait(1500)) throw new IOException(L.T("Нет ответа USB.","No USB response."));
        }
        public static int Send(int? target) {
            int level;
            using(var h=Open(out level)) {
                if(target.HasValue) {
                    using(var stream=new FileStream(h,FileAccess.Write,1,true)) {
                        Write(stream,Report(target==-2?"HAN":"DIS",1));
                        if(target!=-2)Write(stream,Report("LIG",target==-1?level:target.Value));
                    }
                }
                return level;
            }
        }
    }
}
