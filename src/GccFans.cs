using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PowerMenu {


    sealed class GccFans {
        const string Root=@"C:\Program Files\GIGABYTE\Control Center";
        const string Gcc=Root+@"\GCC.exe";
        const string Config=Root+@"\Fan\setupmode.xml";
        internal static string Sid {get{return System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;}}
        static string Channel {get{return @"Local\PowerMenu.GccFans.v36."+Sid;}}
        static readonly string[] Modes={"FullSpeed","Performance","Silent"};
        static string[] Titles {get{return new[]{L.T("Полная скорость","Full speed"),L.T("Нормально","Normal"),L.T("Тихо","Quiet")};}}
        static string Hash(string path) {
            using(var sha=SHA256.Create()) using(var f=File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
        }
        public static void Validate() {
            foreach(string path in new[]{Root,Root+@"\Fan",Gcc,Config})
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException(L.T("Проверьте установку GCC.","Check your GCC installation."));
            if(Hash(Gcc)!="16060ADA087A376BDCB35D9EA3B4FCCC8C6E865C24BE53879C91E8456A7B3937" ||
               Hash(Root+@"\Lib\MBEasyTune\MB.CPNT.EZTune.dll")!="794E7E817B3EF488F6FF4461F0C194D41782F5685973124000E7C58DC4561C22")
                throw new IOException(L.T("Обновилась версия GCC. Проверьте совместимость.","GCC version changed. Check compatibility."));
        }
        public static int Read() {
            string text=File.ReadAllText(Config);
            for(int i=0;i<Modes.Length;i++) if(text.Contains("<Mode>"+Modes[i]+"</Mode>")) return i;
            return -1;
        }
        static void Set(int n) {
            const string xml="<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<FanModeConfig xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n  <Mode>{0}</Mode>\r\n</FanModeConfig>";
            string temp=Config+"."+Guid.NewGuid()+".tmp";
            File.WriteAllText(temp,string.Format(xml,Modes[n]),new UTF8Encoding(false));
            File.Replace(temp,Config,null);
        }
        static Process Running() {
            Process found=null;
            foreach(var p in Process.GetProcessesByName("GCC")) {
                if(p.SessionId!=Process.GetCurrentProcess().SessionId) continue;
                if(found!=null || !string.Equals(p.MainModule.FileName,Gcc,StringComparison.OrdinalIgnoreCase))
                    throw new IOException(L.T("Проверьте процессы GCC.","Check GCC processes."));
                found=p;
            }
            return found;
        }
        static void Launch() {
            if(Running()!=null) return;
            var info=new ProcessStartInfo(Gcc,"-b"){UseShellExecute=false,WorkingDirectory=Root};
            using(Process p=Process.Start(info))
                if(p.WaitForExit(6000) && Running()==null) throw new IOException(L.T("GCC не запустился.","GCC failed to start."));
        }
        static int Switch(int mode) {
            Validate();
            int old=Read();
            if(old<0) return 4;
            using(var gcc=Running()) {
                if(gcc!=null && old==mode) return 0;
                if(gcc!=null) {
                    if(gcc.StartTime>DateTime.Now.AddSeconds(-8)) Thread.Sleep(8000);
                    if(gcc.HasExited || Read()!=old) return 5;
                    gcc.Kill();
                    if(!gcc.WaitForExit(5000)) return 5;
                }
            }
            try {
                Set(mode);
                Launch();
                return Read()==mode ? 0 : 6;
            } catch {
                if(Running()==null) {Set(old);Launch();}
                throw;
            }
        }
#if FAN_ONLY
        static int Main() {
            try {
                using(var map=MemoryMappedFile.OpenExisting(Channel))
                using(var data=map.CreateViewAccessor(0,20))
                using(var owner=Process.GetProcessById(data.ReadInt32(16))) {
                    if(owner.SessionId!=Process.GetCurrentProcess().SessionId || owner.ProcessName!="PowerMenu") return 2;
                    int last=0;
                    while(!owner.WaitForExit(300)) {
                        int id=data.ReadInt32(0);
                        if(id<0) break;
                        if(id==last) continue;
                        int mode=data.ReadInt32(4);
                        if(mode<0 || mode>=Modes.Length) return 2;
                        int status;
                        try {status=Switch(mode);} catch {status=7;}
                        data.Write(8,status);
                        data.Write(12,id);
                        last=id;
                    }
                }
                return 0;
            } catch {return 1;}
        }
#else
        MemoryMappedFile map;
        MemoryMappedViewAccessor data;
        int requested=-1,sequence;
        DateTime deadline,verify;
        bool retried;
        public bool Starting {get{return deadline!=DateTime.MinValue || verify>DateTime.UtcNow.AddSeconds(17);}}
        public void Retry(){requested=-1;retried=false;verify=DateTime.MinValue;}
        public string Sync(int mode) {
            if(mode<0){Dispose();return null;}
            try {
                if(deadline!=DateTime.MinValue) {
                    if(data.ReadInt32(12)!=sequence) {
                        if(DateTime.UtcNow>deadline) throw new IOException(L.T("Помощник не ответил. Проверьте установку в настройках.","Helper did not respond. Check installation in Settings."));
                        return null;
                    }
                    deadline=DateTime.MinValue;
                    int status=data.ReadInt32(8);
                    if(status!=0 && requested==mode) throw new IOException(L.T("Профиль не подтверждён (","Preset not confirmed (")+status+").");
                    verify=DateTime.UtcNow.AddSeconds(24);
                }
                if(requested==mode && DateTime.UtcNow<verify && Read()!=mode) {
                    if(retried) throw new IOException(L.T("GCC сменил профиль.","GCC changed the preset."));
                    retried=true;requested=-1;
                }
                if(requested==mode)return null;
                requested=mode;verify=DateTime.MinValue;
                if(Read()==mode && Process.GetProcessesByName("GCC").Length>0)return null;
                Validate();
                if(Read()<0)throw new IOException(L.T("Выберите штатный профиль GCC.","Select a built-in GCC preset."));
                if(!FanSetup.Installed)throw new IOException(L.T("Установите помощник GCC в разделе «Охлаждение».","Install the GCC helper in Cooling."));
                if(map==null) {
                    map=MemoryMappedFile.CreateNew(Channel,20);
                    data=map.CreateViewAccessor();
                    data.Write(16,Process.GetCurrentProcess().Id);
                }
                data.Write(4,mode);data.Write(0,++sequence);
                FanSetup.Start();
                deadline=DateTime.UtcNow.AddSeconds(40);
            } catch(Exception e) {
                deadline=verify=DateTime.MinValue;requested=mode;
                return "GCC · "+Titles[mode]+": "+e.GetBaseException().Message;
            }
            return null;
        }
        public void Dispose(){
            if(data!=null){data.Write(0,-1);data.Dispose();data=null;}
            if(map!=null){map.Dispose();map=null;}
            deadline=verify=DateTime.MinValue;requested=-1;retried=false;
        }
#endif
    }
}
