using System;
using System.IO;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace PowerMenu {
    static class FanSetup {
        static string Name {get{return "PowerMenu GCC "+GccFans.Sid;}}
        static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PowerMenu GCC "+GccFans.Sid);}}
        static string FileName {get{return Path.Combine(Folder,"FanHelper.exe");}}
        static dynamic Service(){
            dynamic s=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            s.Connect();return s;
        }
        static dynamic Job(){return Service().GetFolder(@"\").GetTask(Name);}
        public static bool Installed {get{return File.Exists(FileName);}}
        public static void Start(){
            dynamic job=Job();
            if(job.State!=4)job.Run(null);
        }
        public static int Configure(string[] args){
            try {
                if(args.Length!=2 || args[1]!=GccFans.Sid ||
                  !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 2;
                dynamic s=Service(),root=s.GetFolder(@"\");
                if(args[0]=="--remove-fans"){
                    if((File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)return 3;
                    try{root.DeleteTask(Name,0);}catch(FileNotFoundException){}
                    File.Delete(FileName);Directory.Delete(Folder);return 0;
                }
                GccFans.Validate();
                if(Directory.Exists(Folder))return 4;
                Directory.CreateDirectory(Folder);
                try {
                    using(var src=typeof(FanSetup).Assembly.GetManifestResourceStream("FanHelper.exe"))
                    using(var dest=new FileStream(FileName,FileMode.CreateNew,FileAccess.Write))src.CopyTo(dest);
                    dynamic d=s.NewTask(0);
                    d.RegistrationInfo.Description=L.T("PowerMenu — штатные профили вентиляторов GCC по запросу пользователя","PowerMenu — built-in GCC fan profiles on demand");
                    d.Principal.UserId=GccFans.Sid;d.Principal.LogonType=3;d.Principal.RunLevel=1;
                    d.Settings.ExecutionTimeLimit="PT0S";d.Settings.MultipleInstances=2;
                    d.Settings.DisallowStartIfOnBatteries=false;d.Settings.StopIfGoingOnBatteries=false;
                    dynamic action=d.Actions.Create(0);action.Path=FileName;action.WorkingDirectory=Folder;
                    root.RegisterTaskDefinition(Name,d,2,GccFans.Sid,null,3,
                        "D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;"+GccFans.Sid+")");
                    return 0;
                }catch{File.Delete(FileName);Directory.Delete(Folder);throw;}
            }catch(Exception e){MessageBox.Show(e.Message,"PowerMenu GCC");return 1;}
        }
        public static async Task Change(){
            bool remove=Installed;
            var info=new ProcessStartInfo(Application.ExecutablePath,(remove?"--remove-fans ":"--install-fans ")+GccFans.Sid);
            info.UseShellExecute=true;info.Verb="runas";
            using(var p=Process.Start(info)){
                await Task.Run(()=>p.WaitForExit());
                if(p.ExitCode!=0 || Installed==remove)throw new IOException(L.T("Операция GCC не выполнена (","GCC operation failed (")+p.ExitCode+").");
            }
        }
    }
}
