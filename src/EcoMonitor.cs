using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PowerMenu {
    static class AppNames {
        public static string[] Parse(string list) {
            return (list??"").Split(';').Select(x=>x.Trim())
                .Select(x=>x.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?x.Substring(0,x.Length-4).Trim():x)
                .Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        public static string Normalize(string list) {
            var names=Parse(list);
            if(names.Any(x=>x.Length>128 || x.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0))
                throw new ArgumentException(L.T("Введите имена процессов без пути, до 128 символов каждое.","Use process names without paths, up to 128 characters each."));
            return string.Join(";",names);
        }
    }
    sealed class EcoMonitor {
        readonly Stopwatch clock=Stopwatch.StartNew();
        double due;
        string warning="";
        Task<string> pending;
        static bool Running(string name) {
            var ps=Process.GetProcessesByName(name);
            foreach(var p in ps) p.Dispose();
            return ps.Length>0;
        }
        string observed;
        static string Read(string list) {
            try {
                var missing=AppNames.Parse(list).Where(x=>!Running(x)).ToArray();
                return missing.Length==0?"":L.T("Не запущены: ","Not running: ")+string.Join(", ",missing);
            } catch(Exception) {return L.T("Не удалось проверить процессы.","Could not check running processes.");}
        }
        public string Tick(int mode,Options config) {
            if(observed!=config.Monitored){observed=config.Monitored;pending=null;due=0;warning="";}
            if(mode!=2 || !config.MonitorApps || String.IsNullOrEmpty(observed)) {
                pending=null;warning="";due=0;return null;
            }
            double now=clock.Elapsed.TotalSeconds;
            if(pending!=null && pending.IsCompleted) {
                string message=pending.Result;
                pending=null;
                if(message==warning)return null;
                warning=message;
                return message==""?null:message;
            }
            if(due==0)due=now+8;
            if(pending==null && now>=due) {
                string names=observed;pending=Task.Run(()=>Read(names));
                due=now+15;
            }
            return null;
        }
        internal static Form Settings(Options config) {
            var f=new Form();
            UI.FormStyle(f,L.T("Эко · настройки","Eco · settings"),448,548);
            UI.Label(f,L.T("Эко","Eco"),20,12,390,36,17,true);
            var watch=new CheckBox {Text=L.T("Сообщать, если приложение не запущено","Notify me if an app stops running"),Bounds=UI.Box(20,55,410,32),Checked=config.MonitorApps,ForeColor=UI.Ink};
            var apps=new CheckBox {Text=L.T("Предлагать закрыть другие приложения в «Эко»","Offer to close other apps in Eco"),Bounds=UI.Box(20,169,410,31),Checked=config.OfferApps,ForeColor=UI.Ink};
            f.Controls.Add(watch); f.Controls.Add(apps);
            UI.Label(f,L.T("Имена процессов через «;». Эти приложения также защищены.","Separate process names with “;”. These apps are also protected."),22,89,399,37,9.5f,false).ForeColor=UI.Muted;
            UI.Label(f,L.T("Вы выбираете окна. Системные и защищённые приложения не затрагиваются.","You choose the windows. System and protected apps stay open."),39,200,384,46,9.5f,false).ForeColor=UI.Muted;
            var load=new CheckBox{Text=L.T("Предупреждать при загрузке ЦП или GPU от 80%","Warn when CPU or GPU load reaches 80%"),Checked=config.WarnLoad,Bounds=UI.Box(20,247,410,31)};
            var screen=new CheckBox{Text=L.T("«Ухожу» · выключить экран","Away · turn off the display now"),Checked=config.LeaveScreen,Bounds=UI.Box(20,278,410,31)};
            var mute=new CheckBox{Text=L.T("«Ухожу» · отключить звук до выхода из «Эко»","Away · mute audio until I leave Eco"),Checked=config.LeaveMute,Bounds=UI.Box(20,309,410,31)};
            UI.Label(f,L.T("Защищённые приложения","Protected apps"),22,346,400,27,10,true);
            var keep=new TextBox{Text=config.Protected,Bounds=UI.Box(22,382,299,29),BackColor=UI.Surface,ForeColor=UI.Ink};
            UI.Label(f,L.T("Введите имена через «;» или выберите EXE. Сохраняются только имена процессов.","Separate names with “;” or select EXE files. Only process names are saved."),22,420,402,48,9,false);
            var names=new TextBox{Text=config.Monitored,Bounds=UI.Box(22,134,299,29),BackColor=UI.Surface,ForeColor=UI.Ink};
            f.Controls.Add(names);
            foreach(var box in new[]{keep,names}) {
                var pick=UI.Button(f,"+ EXE",326,box==keep?375:127,98,37);
                pick.Click+=delegate{
                    using(var d=new OpenFileDialog{Filter="*.exe|*.exe",Multiselect=true}){
                        if(d.ShowDialog(f)!=DialogResult.OK)return;
                        try{box.Text=AppNames.Normalize(box.Text+";"+string.Join(";",d.SafeFileNames));}
                        catch(ArgumentException err){MessageBox.Show(f,err.Message);}
                    }
                };
            }
            var leave=UI.Button(f,L.T("Ухожу","Away"),18,488,145,40,"\uEBAF");
            leave.DialogResult=DialogResult.Yes;
            f.Controls.AddRange(new Control[]{load,screen,mute,keep});
            SettingsHub.Actions(f,488);
            f.FormClosing+=delegate(object sender,FormClosingEventArgs e) {
                if(f.DialogResult!=DialogResult.OK && f.DialogResult!=DialogResult.Yes)return;
                string before=config.Monitored;
                try {
                    names.Text=AppNames.Normalize(names.Text);keep.Text=AppNames.Normalize(keep.Text);
                    if(watch.Checked && names.Text=="")throw new ArgumentException(L.T("Укажите хотя бы один процесс для проверки.","Enter at least one process to monitor."));
                }catch(ArgumentException ex){e.Cancel=true;MessageBox.Show(f,ex.Message);return;}
                config.Monitored=names.Text;
                bool w=config.MonitorApps,g=config.OfferApps;
                bool l=config.WarnLoad,s=config.LeaveScreen,m=config.LeaveMute;string k=config.Protected;
                config.WarnLoad=load.Checked;config.LeaveScreen=screen.Checked;config.LeaveMute=mute.Checked;config.Protected=keep.Text;
                config.MonitorApps=watch.Checked;config.OfferApps=apps.Checked;
                try {config.Save();}
                catch(Exception ex) {config.MonitorApps=w;config.OfferApps=g;config.WarnLoad=l;config.LeaveScreen=s;config.LeaveMute=m;config.Protected=k;config.Monitored=before;e.Cancel=true;MessageBox.Show(f,ex.Message);}
            };
            return f;
        }
        public bool Show(Form owner,Options config) {
            using(var f=Settings(config))return f.ShowDialog(owner)==DialogResult.Yes;
        }
    }
}
