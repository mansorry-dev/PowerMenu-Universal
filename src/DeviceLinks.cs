using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Serialization;

namespace PowerMenu {
    public sealed class DeviceLinks {
        public string FanExe="",FanHash="",RgbKey="",RgbName="";
        public string[] Presets=new string[4]; // Turbo, Normal, Eco, return profile
        public bool PreviousSync;
        [XmlIgnore] public bool UseFan {get{return !String.IsNullOrEmpty(FanExe);}}
        [XmlIgnore] public bool UseRgb {get{return !String.IsNullOrEmpty(RgbKey);}}
        internal DeviceLinks Copy(){
            var copy=(DeviceLinks)MemberwiseClone();
            copy.Presets=Presets!=null && Presets.Length==4?(string[])Presets.Clone():new string[4];
            return copy;
        }
        internal static bool Running(string name){
            var all=Process.GetProcessesByName(name);
            foreach(var p in all)p.Dispose();
            return all.Length>0;
        }
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int id);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int length);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        internal static string RunningFan(){
            var paths=new System.Collections.Generic.List<string>();
            using(var self=Process.GetCurrentProcess())
            foreach(var p in Process.GetProcessesByName("FanControl"))using(p){
                try{
                    if(p.SessionId!=self.SessionId)continue;
                    var h=OpenProcess(0x1000,false,p.Id);
                    if(h==IntPtr.Zero)continue;
                    try{
                        int size=2048;var path=new StringBuilder(size);
                        if(QueryFullProcessImageName(h,0,path,ref size))paths.Add(path.ToString());
                    }finally{CloseHandle(h);}
                }catch(InvalidOperationException){}
            }
            return paths.Count==1?paths[0]:"";
        }
        internal static string Digest(string path){
            using(var hash=System.Security.Cryptography.SHA256.Create())
            using(var file=File.OpenRead(path))return Convert.ToBase64String(hash.ComputeHash(file));
        }
        internal static bool ValidName(string file){
            return !String.IsNullOrWhiteSpace(file) && file.Length<=180 && !file.StartsWith("-") &&
                file.IndexOfAny(Path.GetInvalidFileNameChars())<0 && file.EndsWith(".json",StringComparison.OrdinalIgnoreCase) && file.Length>5;
        }
        internal static string Folder(string exe){return Path.Combine(Path.GetDirectoryName(exe),"Configurations");}
        internal static void CheckFan(string exe){
            if(String.IsNullOrEmpty(exe) || exe.StartsWith(@"\\") || !Path.GetFileName(exe).Equals("FanControl.exe",StringComparison.OrdinalIgnoreCase) ||
                !exe.Equals(RunningFan(),StringComparison.OrdinalIgnoreCase))
                throw new IOException(L.T("Запустите один экземпляр Fan Control и повторите поиск.","Start one instance of Fan Control and scan again."));
            if(Running("GCC"))throw new IOException(L.T("Запущен GCC. Исключите одновременное управление вентиляторами.","GCC is running. Avoid simultaneous fan control."));
        }
        internal ProcessStartInfo Command(int mode){
            if(mode<0 || mode>=4 || Presets==null || Presets.Length!=4 || !ValidName(Presets[mode]) || !File.Exists(Path.Combine(Folder(FanExe),Presets[mode])))
                throw new IOException(L.T("Профиль Fan Control не найден.","Fan Control profile not found."));
            return new ProcessStartInfo(FanExe,"-c \""+Presets[mode]+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(FanExe)};
        }
        internal void SendFan(int mode){
            CheckFan(FanExe);
            if(FanHash!=Digest(FanExe))throw new IOException(L.T("Fan Control изменился. Подтвердите профили повторно.","Fan Control changed. Reconfirm profiles."));
            using(var p=Process.Start(Command(mode))){
                if(!p.WaitForExit(3500) || p.ExitCode!=0)throw new IOException(L.T("Проверьте загрузку профиля Fan Control.","Check profile loading in Fan Control."));
            }
        }
    }

    // One operation in flight per controller. A new desired value replaces queued work.
    sealed class LinkWorker {
        Task<string> job;
        string last="";
        Func<string> status=()=>L.T("Ожидание","Idle");
        Func<string> pending;
        public string Status {get{return status();}}
        public bool Busy {get{return job!=null;}}
        public void Retry(){last="";}
        public string Tick(string key,Action run,Func<string> describe){
            if(job!=null){
                if(!job.IsCompleted)return null;
                string result=job.Result;job=null;
                if(result!=null){status=()=>result;return result;}
                status=pending;
            }
            if(last==key || key==null)return null;
            last=key;pending=describe;status=()=>L.T("Применение…","Applying…");
            job=Task.Run(delegate{
                try{run();return (string)null;}
                catch(Exception e){return e.GetBaseException().Message;}
            });
            return null;
        }
        public bool Finish(){
            if(job!=null && !job.Wait(5500))return false;
            job=null;last="";return true;
        }
    }

    sealed partial class Menu {
        readonly LinkWorker fanWork=new LinkWorker(),rgbWork=new LinkWorker();
        readonly RgbSession openSession=new RgbSession(Options.LocalFolder);
        bool changingDevices;
        volatile bool sentFan;
        void LinkError(string source,string error){
            if(error==null || IsDisposed)return;
            string message=source+" · "+error;
            Issue(message);Feedback(message,true);
            if(tray!=null)tray.ShowBalloonTip(7000,source,error,ToolTipIcon.Warning);
        }
        void SyncLinks(int fan,int light){
            var links=config.Links;
            if(links.UseFan){
                int mode=config.SyncGccFans && fan>=0?fan:3;
                string err=fanWork.Tick(mode==3 && !sentFan?null:mode.ToString(),delegate{
                    links.SendFan(mode);sentFan=mode!=3;
                },()=>L.T("Запрошен профиль · ","Requested · ")+links.Presets[mode]);
                LinkError("Fan Control",err);
            }
            if(links.UseRgb){
                int level=config.Custom.Brightness,color=config.Custom.ColorRgb;
                string key=light<=0?light.ToString():light+"."+level+"."+color;
                string err=rgbWork.Tick(key,delegate{
                    openSession.Set(links.RgbKey,light,level,color);
                },()=>light==0?L.T("Авто","Auto"):light<0?L.T("Выкл","Off"):level+"%");
                LinkError("OpenRGB",err);
            }
        }
        void ReleaseLinks(bool fan,bool rgb){
            var links=config.Links;
            if(fan && links.UseFan){
                if(!fanWork.Finish())throw new TimeoutException("Fan Control");
                if(sentFan){links.SendFan(3);sentFan=false;}
                fanWork.Retry();
            }
            if(rgb && links.UseRgb){
                if(!rgbWork.Finish())throw new TimeoutException("OpenRGB");
                openSession.Set(links.RgbKey,0,100,-1);rgbWork.Retry();
            }
        }
        void CloseLinks(){
            if(!config.Links.UseFan && !config.Links.UseRgb)return;
            changingDevices=true;
            foreach(bool fan in new[]{true,false})try{ReleaseLinks(fan,!fan);}
            catch(Exception e){Issue(L.T("Восстановление оборудования · ","Device restore · ")+e.Message);}
        }
    }
}
