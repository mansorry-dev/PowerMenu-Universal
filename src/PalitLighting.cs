using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PowerMenu {
    // ThunderMaster 4.17, Palit 1569:F330. Only the two LED mode strings
    // changed by the Lighting panel's Off button are touched.
    sealed class PalitLighting {
        const string Card=@"Software\Palit\THPanel\10DE2D041569F330\0";
        const string App=@"Software\PowerMenuRU";
        const string Pending="PalitF330PreviousModes";
        const string Restarting="PalitF330Restart";
        const string Off="9,9";
        static readonly string[] Names={"LedCtrlMode","UserMode1LedCtrlMode"};
        Task<string> worker;
        int? requested;
        const string Applied="PalitF330Applied";

        public string Status {
            get {
                if(worker!=null)return L.T("ожидание","waiting");
                try {using(var k=Registry.CurrentUser.OpenSubKey(Card))return Read(k).StartsWith("9,")?L.T("выкл","off"):L.T("вкл","on");}
                catch{return L.T("нет данных","no data");}
            }
        }
        public string Sync(int eco) {
            string result=null;
            if(worker!=null) {
                if(!worker.IsCompleted) return null;
                result=worker.Result;
                worker=null;
            }
            if(requested!=eco) {
                requested=eco;
                worker=Task.Run(()=>Apply(eco));
            }
            return result;
        }
        public string Close() {
            if(worker!=null) worker.Wait();
            return Apply(0);
        }
        static string Read(RegistryKey key) {
            string[] modes=new string[2];
            for(int i=0;i<2;i++) {
                string s=key.GetValue(Names[i]) as string;
                if(s==null || s.Length!=1 || s[0]<'0' || s[0]>'9')
                    throw new IOException(L.T("Неизвестный формат режима подсветки.","Unknown lighting mode format."));
                modes[i]=s;
            }
            return string.Join(",",modes);
        }
        static bool Running() {
            var processes=Process.GetProcessesByName("ThPanel");
            foreach(var p in processes) p.Dispose();
            if(processes.Length>1) throw new IOException(L.T("Запущено несколько экземпляров ThunderMaster.","Multiple ThunderMaster instances running."));
            return processes.Length==1;
        }
        public static bool Supported() {
            return File.Exists(@"C:\Program Files\Thunder Master\ThPanel.exe") && GetTask()!=null;
        }
        static object GetTask() {
            dynamic scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            scheduler.Connect();
            dynamic task=scheduler.GetFolder(@"\").GetTask("ThunderMaster");
            dynamic actions=task.Definition.Actions;
            if(actions.Count!=1 || !string.Equals((string)actions.Item(1).Path,
                @"C:\Program Files\Thunder Master\ThPanel.exe",StringComparison.OrdinalIgnoreCase)
                || actions.Item(1).Arguments!="/A") throw new IOException(L.T("Изменена задача ThunderMaster.","ThunderMaster task changed."));
            return task;
        }
        static void Restart(RegistryKey app,RegistryKey card,string before,string after) {
            dynamic task=GetTask();
            if(!Running() || task.State!=4 || task.GetInstances(0).Count!=1)
                throw new IOException(L.T("Запустите ThunderMaster и повторите переключение.","Start ThunderMaster and try again."));
            app.SetValue(Restarting,1);
            try {
                task.Stop(0);
                for(int i=0;i<40 && (Running() || task.State==4);i++) Thread.Sleep(100);
                if(Running() || task.State==4) throw new IOException(L.T("ThunderMaster не остановлен.","ThunderMaster did not stop."));
                if(Read(card)!=before) throw new IOException(L.T("Режим изменён вручную.","Mode changed manually."));
                try {
                    card.SetValue(Names[0],after.Substring(0,1));
                    card.SetValue(Names[1],after.Substring(2,1));
                } catch {
                    card.SetValue(Names[0],before.Substring(0,1));
                    card.SetValue(Names[1],before.Substring(2,1));
                    throw;
                }
            } finally {
                if(!Running()) task.Run(null);
            }
            Thread.Sleep(4500);
            if(!Running() || task.State!=4 || Read(card)!=after)
                throw new IOException(L.T("ThunderMaster не подтвердил режим подсветки.","ThunderMaster did not confirm the lighting mode."));
            app.DeleteValue(Restarting,false);
        }
        static string Apply(int eco) {
            try {
                using(var app=Registry.CurrentUser.CreateSubKey(App)) {
                    if(object.Equals(app.GetValue(Restarting),1)) {
                        if(!Running()) {
                            dynamic task=GetTask();
                            task.Run(null);
                            Thread.Sleep(4500);
                            if(!Running()) throw new IOException(L.T("Запустите ThunderMaster.","Start ThunderMaster."));
                        }
                        app.DeleteValue(Restarting,false);
                    }
                    var saved=app.GetValue(Pending) as string;
                    if(eco==0 && saved==null) return null;
                    if(saved!=null && !System.Text.RegularExpressions.Regex.IsMatch(saved,@"\A[0-9],[0-9]\z"))
                        throw new IOException(L.T("Повреждена копия режима Palit.","Invalid Palit preset backup."));
                    using(var card=Registry.CurrentUser.OpenSubKey(Card,true)) {
                        if(card==null) throw new IOException(L.T("Профиль ThunderMaster не найден.","ThunderMaster profile missing."));
                        string current=Read(card);
                        string applied=app.GetValue(Applied,Off) as string;
                        if(saved!=null && current!=applied) {
                            // A manual change in ThunderMaster becomes the new baseline.
                            app.DeleteValue(Pending,false);app.DeleteValue(Applied,false);
                            saved=null;
                        }
                        string baseline=saved??current;
                        string desired=eco<0?Off:eco>0 && baseline.StartsWith("9,")?"1,1":baseline;
                        if(desired!=current) {
                            for(int i=0;i<20 && !Running();i++) Thread.Sleep(500);
                            if(!Running()) throw new IOException(L.T("ThunderMaster не запущен.","ThunderMaster is not running."));
                            app.SetValue(Pending,baseline);
                            app.SetValue(Applied,desired);
                            app.Flush();
                            Restart(app,card,current,desired);
                        }
                        if(desired==baseline) {
                            app.DeleteValue(Pending,false);app.DeleteValue(Applied,false);
                        }
                    }
                }
                return null;
            } catch(Exception e) {return "Palit: "+e.Message;}
        }
    }
}
