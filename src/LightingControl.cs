using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Reflection;

namespace PowerMenu {
    sealed class LightingControl : IDisposable {
        static readonly string Alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft","WindowsApps","PowerMenuLights.exe");
        public static bool HasPackage {get {return File.Exists(Alias);}}
        public static bool Installed {
            get {
                if(!HasPackage)return false;
                try {
                    using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages\PowerMenu.LocalLighting_1.3.0.0_x64__s8adzc5jxf3v6"))
                        if(key!=null)return true;
                    if(Hardware.Current.RgbId!="")return false;
                    using(var old=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                        @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages\PowerMenu.LocalLighting_1.2.0.0_x64__s8adzc5jxf3v6"))
                        return old!=null;
                }catch{return false;}
            }
        }
        int target,brightness,color;
        public string Status {get{return target==0?L.T("авто","auto"):previous==1?brightness+"%":previous==-2 && agent!=null?L.T("ожидание","waiting"):L.T("нет данных","no data");}}
        MemoryMappedFile map;
        MemoryMappedViewAccessor state;
        Process agent;
        int previous=-2;
        bool attempted;
        bool restorePending=true;
        bool warned;
        int retries, missed;
        string ReleaseBoard() {
            if(!restorePending) return null;
            try {
                BoardLighting.Restore();
                restorePending=false;
                warned=false;
            } catch(Exception e) {
                if(!warned) {
                    warned=true;
                    return L.T("Не удалось вернуть управление GIGABYTE: ","Could not restore GIGABYTE control: ")+e.Message;
                }
            }
            return null;
        }
        string StartAgent() {
            attempted=true;
            string key=Hardware.Current.RgbId;
            if(key=="")BoardLighting.Acquire();
            var session=Guid.NewGuid();
            map=MemoryMappedFile.CreateNew("PowerMenu.Lights."+session,84);
            state=map.CreateViewAccessor();
            if(key!=""){
                if(!System.Text.RegularExpressions.Regex.IsMatch(key,@"\A[A-F0-9]{64}\z"))throw new InvalidDataException();
                state.WriteArray(20,System.Text.Encoding.ASCII.GetBytes(key),0,64);
            }
            state.Write(16,key.Length);
            state.Write(8,brightness);state.Write(12,color);
            state.Write(0,target>0?4:2);
            state.Write(4,-1);
            var info=new ProcessStartInfo(Alias,session+" "+Process.GetCurrentProcess().Id);
            info.UseShellExecute=false;
            info.CreateNoWindow=true;
            agent=Process.Start(info);
            return null;
        }
        public string Sync(int wanted,int percent=100,int rgb=-1) {
            if(wanted<=0){percent=0;rgb=-1;}
            if(target!=wanted || percent!=brightness || rgb!=color || (wanted!=0 && agent==null && attempted && Installed && previous==-4)) {
                brightness=percent;color=rgb;
                if(attempted) StopAgent();
                retries=missed=0;
                target=wanted;
            }
            if(wanted==0) {
                retries=missed=0;
                if(attempted) StopAgent();
                return ReleaseBoard();
            }
            if(!attempted) {
                attempted=true;
                try {
                    if(!Installed){previous=-4;return L.T("Обновите PowerMenu Lighting в разделе «Подсветка».","Update PowerMenu Lighting in Lighting.");}
                    string error=ReleaseBoard();
                    if(error!=null) return error;
                    restorePending=true;
                    return StartAgent();
                } catch(Exception e) {
                    Dispose();attempted=true;
                    return L.T("Не удалось запустить контроллер. ","Controller could not start. ")+e.Message;
                }
            }
            if(agent==null) return null;
            int value=agent.HasExited ? -3 : state.ReadInt32(4);
            // GCC may disable Dynamic Lighting late in its startup. Reconnect
            // without surrendering the original state saved by BoardLighting.
            if(value==0 || value==-3) {
                if(++missed>=2 && retries<3) {
                    retries++;
                    missed=0;
                    try {
                        StopAgent();
                        return StartAgent();
                    } catch(Exception e) {
                        StopAgent();attempted=true;ReleaseBoard();
                        return L.T("Не удалось вернуть подсветку RGB: ","Could not restore RGB lighting: ")+e.Message;
                    }
                }
                if(retries<3) return null;
            } else missed=0;
            if(value==-3 || value==0) {StopAgent();attempted=true;ReleaseBoard();}
            if(value==previous || value==-1) return null;
            previous=value;
            switch(value) {
                case 1: return L.T("Windows приняла яркость ","Windows accepted brightness ")+brightness+L.T("% для RGB.","% for RGB.");
                case 0: return L.T("Нет доступа. Проверьте приоритет в динамическом освещении Windows.","No access. Check priority in Windows Dynamic Lighting.");
                default: return L.T("Контроллер подсветки завершился. Проверьте настройки.","Lighting controller stopped. Check settings.");
            }
        }
        public void Dispose() {
            StopAgent();
            string error=ReleaseBoard();
            if(error!=null) MessageBox.Show(error,L.T("Подсветка","Lighting"));
        }
        void StopAgent() {
            if(state!=null) {
                state.Write(0,0);
                state.Dispose();state=null;
            }
            if(map!=null) {map.Dispose();map=null;}
            if(agent!=null) {agent.WaitForExit(900);agent.Dispose();agent=null;}
            previous=-2;attempted=false;
        }

        public static async Task Install(Form parent) {
            string request=L.T("Установить локальный неподписанный пакет PowerMenu Lighting для текущего пользователя Windows? Потребуется подтверждение администратора. Удаление доступно через параметры приложений Windows.","Install the local unsigned PowerMenu Lighting package for this Windows user? Administrator confirmation is required. Remove it in Windows app settings.");
            if(MessageBox.Show(parent,request,L.T("Установка контроллера","Controller setup"),MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            var info=new ProcessStartInfo(Application.ExecutablePath,"--install-lighting");
            info.UseShellExecute=true;
            info.Verb="runas";
            using(var installer=Process.Start(info)) {
                await Task.Run(()=>installer.WaitForExit());
                if(installer.ExitCode!=0 || !Installed)
                    throw new IOException(L.T("Windows не зарегистрировала приложение. Проверьте разрешение на установку и псевдоним PowerMenuLights.exe.","Windows did not register the app. Check installation permissions and the PowerMenuLights.exe alias."));
            }
        }
        public static int InstallPackage() {
            // Install only the embedded build. Do not accept an external package path.
            string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".msix");
            try {
                using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("PowerMenuLighting.msix"))
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    source.CopyTo(output);
                var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                    "-NoProfile -NonInteractive -Command \"Add-AppxPackage -Path $env:PowerMenuPackage -AllowUnsigned -ErrorAction Stop\"");
                info.EnvironmentVariables["PowerMenuPackage"]=file;
                info.UseShellExecute=false;info.CreateNoWindow=true;info.RedirectStandardError=true;
                using(var p=Process.Start(info)) {
                    string error=p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if(p.ExitCode!=0) throw new IOException(error);
                }
                return 0;
            } catch(Exception e) {
                MessageBox.Show(e.Message,L.T("Установка PowerMenu Lighting","Install PowerMenu Lighting"),MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return 1;
            } finally {if(File.Exists(file)) File.Delete(file);}
        }
    }

}
