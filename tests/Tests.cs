using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows.Forms;
using Playback=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace PowerMenu {
    sealed partial class Menu {
        internal ToolStripItem RestartItem {get{return list.Items[list.Items.Count-2];}}
        internal void TestDialogGuard(){
            modal=true;RestartItem.PerformClick();modal=false;
            if(RestartRequested || IsDisposed)throw new Exception("Restart during dialog");
        }
        internal bool Localized(){
            return !RestartRequested && list.Items[0].Text==L.T("Открыть меню","Open menu")
                && RestartItem.Text==L.T("Перезапустить","Restart")
                && list.Items[list.Items.Count-1].Text==L.T("Выход","Exit")
                && cards[1].Text==L.T("Обычный","Normal") && cards[2].Text==L.T("Эко","Eco")
                && cards[2].Detail.Contains(L.T("Экран","Display")) && cards[0].AccessibleDescription.Contains(L.T("Высокая","High"))
                && profileButton.Text.Contains(config.Custom.Name) && profileButton.Text.StartsWith(L.T("Профиль","Profile"))
                && status.Text.Contains(L.T("Выбор","Select")) && summary.Text.Contains(L.T("ОЗУ","RAM"))
                && Controls.Cast<Control>().Any(x=>x.Text==L.T("Охлаждение","Cooling"));
        }
        internal void CheckCenter(string page){
            if(page=="advanced")Advanced(this);
            else if(page=="fan")FanSetupPage(this);
            else if(page=="rgb")OpenSetupPage(this);
            else DeviceCenter(this);
        }
        internal void CheckDialog(bool about) {
            if(about)using(var hub=new SettingsHub(config)){
                hub.StartPosition=FormStartPosition.Manual;hub.Left=-6000;hub.ShowInTaskbar=false;hub.Show(this);About(hub);
                if(hub.BackColor!=UI.Paper || hub.Minutes.BackColor!=UI.Surface || hub.Minutes.ForeColor!=UI.Ink)
                    throw new Exception("Settings theme mismatch");
            }
            else PickDevice(this);
        }
        internal void Preview(){
            current.Text=L.T("Активен   ·   Обычный","Active   ·   Normal");
            cards[1].Active=true;profileButton.Text=L.T("Профиль  ·  Основной    ›","Profile  ·  Default    ›");
            automatic.Text=L.T("Авто-Эко · после 30 мин простоя","Auto Eco · after 30 min idle");
            summary.Text=L.T("ЦП  12%     GPU  8% · 21 Вт     ОЗУ  42%","CPU  12%     GPU  8% · 21 W     RAM  42%");
        }
    }

    partial class Tests {
        static int count;
        static string lang;
        static bool capture;
        static void Assert(bool b,string what){if(!b)throw new Exception(what);count++;}
        static Version Parse(string tag){
            using(var data=new MemoryStream(Encoding.UTF8.GetBytes("{\"tag_name\":\""+tag+"\"}")))return Releases.Parse(data);
        }
        static void CheckLayout(Control area,string screen){
            var children=area.Controls.Cast<Control>().Where(x=>x.Visible).ToArray();
            for(int i=0;i<children.Length;i++){
                var a=children[i];
                Assert(area.ClientRectangle.Contains(a.Bounds),screen+" outside "+a.Text);
                bool languageChoice=screen=="updates" && (a.Text=="Language  ·  Язык" || a.Text=="Русский");
                if(lang=="en" && !languageChoice)Assert(!Regex.IsMatch(a.Text,@"[А-Яа-яЁё]"),screen+" not localized "+a.Text);
                for(int j=0;j<i;j++){
                    var r=Rectangle.Intersect(a.Bounds,children[j].Bounds);
                    Assert(r.Width<=2 || r.Height<=2,screen+" overlap "+a.Text+" / "+children[j].Text);
                }
                if(a is LightRow)CheckLayout(a,screen);
            }
        }
        static void Snap(Form f,string name){
            f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-6000,0);
            f.TopMost=false;f.ShowInTaskbar=false;f.Show();f.Opacity=1;
            Application.DoEvents();Capture(f,name);
        }
        static void Capture(Form f,string name){
            CheckLayout(f,name);
            if(!capture)return;
            using(var image=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
                using(var g=Graphics.FromImage(image))g.Clear(f.BackColor);
                foreach(Control c in f.Controls)if(c.Visible)c.DrawToBitmap(image,c.Bounds);
                image.Save("docs/"+name+"-"+lang+".png",ImageFormat.Png);
            }
        }
        static void Dialog(Menu parent,bool about){
            Exception failure=null;
            using(var timer=new Timer{Interval=140}){
                timer.Tick+=delegate{
                    timer.Stop();
                    var f=Application.OpenForms.Cast<Form>().Last(x=>x!=parent && x.Visible);
                    try {
                        if(about)Capture(f,"updates");else CheckLayout(f,"picker");
                        if(about){
                            var buttons=f.Controls.OfType<Button>().ToArray();
                            Assert(buttons.Single(x=>x.Text==L.T("Проверить версию","Check for updates")).Enabled==Releases.Valid(Releases.Repository),"update availability");
                            foreach(var option in new[]{L.T("Светлая","Light"),L.T("Тёмная","Dark"),L.T("Как в Windows","Windows")}){
                                var b=(PeriodButton)buttons.Single(x=>x.Text==option);
                                b.PerformClick();
                                string name=option==L.T("Светлая","Light")?"light":option==L.T("Тёмная","Dark")?"dark":"";
                                Assert(b.Active && Options.Load().Theme==name && parent.BackColor==UI.Paper && f.BackColor==UI.Paper,"theme persisted");
                                if(name!="")Assert((UI.Paper.GetBrightness()<.5)==(name=="dark"),"theme brightness");
                            }
                            bool english=L.English;
                            var hub=Application.OpenForms.OfType<SettingsHub>().Single();
                            var before=Options.Load();
                            var handle=f.Handle;
                            foreach(string language in new[]{english?"ru":"en","",lang}){
                                string name=language=="en"?"English":language=="ru"?"Русский":L.T("Системный","System");
                                var choice=(PeriodButton)buttons.Single(x=>x.Text==name);
                                choice.PerformClick();
                                var after=Options.Load();
                                Assert(after.Language==language && choice.Active,"language persisted");
                                Assert(L.English==(language==""?System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="ru":language=="en"),"live language");
                                Assert(f.Visible && f.Handle==handle && parent.Localized(),"live tray and menu");
                                Assert(hub.Visible && hub.About.Text==L.T("Язык, тема, версия","Language & theme")
                                    && hub.Advanced.Text==L.T("Доп. настройки","Advanced") && hub.Minutes.AccessibleName==L.T("Время бездействия в минутах","Idle timeout in minutes"),"live hub");
                                Assert(buttons.Any(x=>x.Text==L.T("Назад","Back")) && buttons.Any(x=>x.Text==L.T("Светлая","Light")),"live about");
                                Assert(before.Theme==after.Theme && before.Shortcut.Same(after.Shortcut) && before.Custom.Plan==after.Custom.Plan
                                    && before.Custom.Name==after.Custom.Name && before.IdleMinutes==after.IdleMinutes,"other settings unchanged");
                            }
                        }else Assert(f.Controls.OfType<ListBox>().Single().Items.Count>0,"picker default");
                    }catch(Exception e){failure=e;}
                    finally{f.Close();}
                };
                timer.Start();parent.CheckDialog(about);
            }
            if(failure!=null)throw failure;
        }
        static void FirstLaunch(Options c){
            Assert(c.Shortcut.Key==121 && c.Shortcut.Modifiers==3,"initial menu shortcut");
            Assert(!c.Links.UseRgb && !c.Links.UseFan && !c.SyncGccFans && !c.OfferApps,"optional features off");
            Assert(c.Screen.SequenceEqual(new[]{30,10,1}) && c.Sleep.SequenceEqual(new[]{0,45,0}),"initial timers");
            var before=LoginStart.Enabled;
            Hardware.Current=new Hardware();
            using(var menu=new Menu(c))
            using(var timer=new Timer{Interval=100}){
                int step=0;
                Exception failure=null;
                timer.Tick+=delegate{
                    var page=Application.OpenForms.Cast<Form>().LastOrDefault(x=>x!=menu && x.Visible);
                    if(page==null)return;
                    if(failure!=null){page.Close();return;}
                    try{
                        CheckLayout(page,"first run");
                        string title=step==0?L.T("Шаг 1 из 2","Step 1 of 2"):L.T("Шаг 2 из 2","Step 2 of 2");
                        Assert(page.Controls.OfType<Label>().Any(x=>x.Text.StartsWith(title)),"wizard order");
                        if(step==0)Assert(page.Controls.OfType<CheckBox>().Single().Checked==before,"startup unchanged");
                        string command=step++==0?L.T("Далее","Next"):L.T("Завершить","Finish");
                        page.Controls.OfType<Button>().Single(x=>x.Text==command).PerformClick();
                    }catch(Exception e){failure=e;page.Close();}
                };
                timer.Start();menu.Equipment(true);timer.Stop();
                if(failure!=null)throw failure;
                Assert(step==2 && before==LoginStart.Enabled,"wizard completion");
            }
            var again=Options.Load();
            Assert(!again.FirstRun && again.Custom.Plan==c.Custom.Plan && again.Shortcut.Same(c.Shortcut),"second launch");
        }
        static void Screens(Options c,float scale){
            capture=scale==1.5f;
            typeof(UI).GetField("scale",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,scale);
            UI.SetColors(lang=="ru",lang=="ru"?Color.FromArgb(95,224,166):Color.FromArgb(0,115,75));
            c.Language=lang;c.AutoEco=true;c.IdleMinutes=30;
            if(capture){
                UI.SetColors(lang=="en",lang=="en"?Color.FromArgb(95,224,166):Color.FromArgb(0,115,75));
                using(var alternate=new Menu(c)){
                    alternate.Preview();Snap(alternate,"menu-alt");
                }
                UI.SetColors(lang=="ru",lang=="ru"?Color.FromArgb(95,224,166):Color.FromArgb(0,115,75));
            }
            using(var f=new Menu(c)){
                f.Preview();Snap(f,"menu");
                foreach(string page in new[]{"hardware","advanced","fan","rgb"})Center(f,page);
                Dialog(f,true);
                UI.SetColors(lang=="ru",lang=="ru"?Color.FromArgb(95,224,166):Color.FromArgb(0,115,75));
                Dialog(f,false);
            }
            ColorCheck();
            using(var f=new SettingsHub(c)){
                Snap(f,"settings");
                foreach(string invalid in new[]{"","0","-1","1.5","2,5","2147483648"}){
                    f.Minutes.Focus();f.Minutes.Text=invalid;f.General.Focus();
                    Assert(c.IdleMinutes==30 && f.Minutes.Text=="30","bad interval "+invalid);
                }
                f.Minutes.Focus();f.Minutes.Text="55";f.General.Focus();Assert(Options.Load().IdleMinutes==55,"interval save");
                var click=typeof(CheckBox).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic);
                click.Invoke(f.EnableEco,new object[]{EventArgs.Empty});
                Assert(!f.Minutes.Enabled && f.Minutes.Text=="55" && !Options.Load().AutoEco,"disabled timer");
                click.Invoke(f.EnableEco,new object[]{EventArgs.Empty});
                Assert(f.Minutes.Enabled && Options.Load().AutoEco && Options.Load().IdleMinutes==55,"timer restart");
            }
            using(var f=EcoMonitor.Settings(c))Snap(f,"eco");
            using(var f=new ProfileEditor(c.Custom,true))Snap(f,"profile");
            var demo=c.Custom.Copy();demo.DisplayLevel=65;
            Hardware.Current=new Hardware{Rgb=true,Palit=true,Pump=true};
            using(var f=new LightEditor(demo,p=>true))Snap(f,"lighting");
            Hardware.Current=new Hardware();
            using(var f=new LightEditor(demo,p=>false))Assert(!f.ApplyButton.Enabled && f.Devices.Enabled,"unsupported lighting");
        }
        static void ProfileCycle(Options c){
            var original=c.Custom;
            var second=original.Copy();second.Plan=Guid.NewGuid();second.Name="QA";
            c.Others.Add(second);c.SelectProfile(second);second.Name="QA2";
            second.Screen=18;second.BoardLight=-1;second.CardLight=1;second.DisplayLevel=64;
            c.Prior=c.PriorProfile=second.Plan;c.Save();
            var copy=Options.Load();
            Assert(copy.Custom.Name=="QA2" && copy.Automatic && copy.Find(copy.PriorProfile)==copy.Custom,"resume profile");
            Assert(copy.ScreenAt(Power.UserMode)==18 && copy.Find(original.Plan).Screen==10,"independent timers");
            Assert(copy.RgbAt(3,true)==-1 && copy.RgbAt(3,false)==1 && copy.DisplayAt(3)==64,"independent lights");
            copy.SelectProfile(copy.Find(original.Plan));copy.Others.Clear();copy.Save();
            copy=Options.Load();
            Assert(copy.Find(copy.PriorProfile)==null && copy.Custom.Plan==original.Plan,"missing profile on resume");
            copy.Others.Add(copy.Custom.Copy());
            try{copy.ValidateExtra();Assert(false,"duplicate profile");}catch(InvalidDataException){count++;}
            c.SelectProfile(original);c.Others.Clear();c.Prior=c.PriorProfile=Guid.Empty;c.Save();
        }
        static void Transitions(){
            Assert(Activity.Playing(Playback.Playing) && !Activity.Playing(Playback.Paused),"media pause");
            Assert(Activity.Partial("file.CRDOWNLOAD") && Activity.Partial("test.part") && !Activity.Partial("test.mp4"),"download types");
            Assert(Activity.Recent(61000,1000) && !Activity.Recent(61001,1000) && !Activity.Recent(1,0),"download grace");
            Assert(Activity.Game(System.Diagnostics.Process.GetCurrentProcess().ProcessName+".exe"),"windowed process");
            var sunday=new DateTime(2026,3,1,16,30,0);
            Assert(EnergyHistory.StartDate(sunday,1)==sunday.Date && EnergyHistory.StartDate(sunday,2)==new DateTime(2026,2,23)
                && EnergyHistory.StartDate(sunday,3)==sunday.Date,"day week month boundaries");
            var p=new IdlePolicy();
            foreach(string reason in new[]{"video","game","download"}){
                p.Reset(0);
                Assert(p.Evaluate(59,59,1,true,false,false,reason)==IdleAction.None,"last second");
                Assert(p.Evaluate(500,500,1,true,false,false,reason)==IdleAction.None && p.Reason==reason,"long activity");
                Assert(p.Evaluate(501,501,1,true,false,false,"second")==IdleAction.None,"overlap");
                Assert(p.Evaluate(700,700,1,true,false,false,"")==IdleAction.None,"last activity ends");
                Assert(p.Evaluate(759,759,1,true,false,false,"")==IdleAction.None,"full delay");
                Assert(p.Evaluate(760,760,1,true,false,false,"")==IdleAction.Enter,"after activity");
                Assert(p.Evaluate(990,990,1,true,true,true,"")==IdleAction.None,"single transition");
                Assert(p.Evaluate(991,991,1,true,true,true,reason)==IdleAction.Restore,"activity restore");
                Assert(p.Evaluate(992,0,1,true,false,true,reason,true)==IdleAction.None,"manual eco remains");
            }
            Assert(p.Evaluate(1000,0,1,true,true,true,"",true)==IdleAction.Restore,"user returns");
            Assert(p.Evaluate(1001,500,1,false,true,true,"")==IdleAction.Restore,"disabled restores");
            Assert(p.Evaluate(2000,600,1,false,false,false,"")==IdleAction.None,"disabled");
            p.Reset(2000);
            Assert(p.Evaluate(2300,1,1,true,false,false,"")==IdleAction.None,"recent input");
            foreach(string json in new[]{"{\"draft\":true,\"tag_name\":\"v7\"}","{\"prerelease\":true,\"tag_name\":\"v7\"}","{}"}){
                using(var data=new MemoryStream(Encoding.UTF8.GetBytes(json))){
                    try{Releases.Parse(data);Assert(false,"bad release");}catch(InvalidDataException){count++;}
                }
            }
        }
        static void RestartCycle(Options c){
            bool restart;
            string name=@"Local\PowerMenu.Test."+Guid.NewGuid().ToString("N");
            using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,name))
            using(var f=new Menu(c)){
                f.TestDialogGuard();
                var handle=f.Handle;
                f.BeginInvoke((Action)delegate {f.RestartItem.PerformClick();});
                restart=Program.RunMenu(f,signal,true,false);
                Assert(restart && f.IsDisposed,"restart from hidden menu");
            }
            var info=Program.RestartInfo();
            Assert(!info.UseShellExecute && info.FileName==Application.ExecutablePath && info.Arguments=="--background","restart command");
            info.EnvironmentVariables["PM_TEST_SIGNAL"]=name;
            info.CreateNoWindow=true;
            using(var child=System.Diagnostics.Process.Start(info)){
                Assert(child.WaitForExit(6000) && child.ExitCode==0,"replacement process acquired signal");
            }
        }
        [STAThread] static int Main(string[] args){
            try{
                if(args[0]=="--background"){
                    bool first;
                    using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
                        Environment.GetEnvironmentVariable("PM_TEST_SIGNAL"),out first))return first?0:1;
                }
                lang=args[0];
                Application.EnableVisualStyles();
                string temp=Path.GetFullPath("local/check-"+lang);
                Directory.CreateDirectory(temp);
                string settings=Path.Combine(temp,"settings.xml");
                typeof(Options).GetField("Folder",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,temp);
                typeof(Options).GetField("FileName",BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,settings);
                File.WriteAllText(settings,"<Options><Language>"+lang+"</Language><WatchCodex>true</WatchCodex><Protected>Example</Protected><Custom /></Options>");
                L.Initialize(temp);
                Assert(L.English==(lang=="en"),"language");
                var old=Options.Load();
                Assert(old.MonitorApps && old.Monitored.Contains("Codex") && old.Protected.Contains("Example") && old.Protected.Contains("ChatGPT"),"migration");
                Assert(AppNames.Normalize(" Example.EXE;example;Tool.v2.exe; ")=="Example;Tool.v2","process normalization");
                try{AppNames.Normalize(@"C:\demo.exe");Assert(false,"accepted path");}catch(ArgumentException){count++;}
                File.Delete(settings);
                var c=Options.Load();
                Assert(c.FirstRun && c.IdleMinutes==30 && c.Monitored=="" && !c.MonitorApps && !c.AutoEco,"clean defaults");
                FirstLaunch(c);
                c.Monitored="Example";c.MonitorApps=true;c.Language=lang;c.RgbDevice=Lamps.Key("test");c.Save();
                c=Options.Load();Assert(c.MonitorApps && c.Monitored=="Example" && c.RgbDevice.Length==64,"persist");
                var export=c.Portable();Assert(export.RgbDevice=="" && export.Monitored=="" && !export.MonitorApps && c.MonitorApps,"private export exclusions");
                Assert(Lamps.Key("device 1")!=Lamps.Key("device 2"),"device match");
                c.Monitored="";c.MonitorApps=false;c.RgbDevice="";
                var data=new GpuSensors();
                data.Add("/gpu-amd/0/load/0","Load","GPU Core",34);
                data.Add("/gpu-amd/0/power/0","Power","GPU Package",24);
                data.Add("/gpu-amd/0/temperature/0","Temperature","GPU Core",55);
                data.Add("/gpu-intel/1/load/1","Load","D3D 3D",92);
                Assert(data.Load==34 && data.Watts==24 && data.Temperature==55,"AMD fixture, no mixing");
                data=new GpuSensors();data.Add("/intelgpu/0/load/1","Load","D3D 3D",44);
                Assert(data.Load==44 && !data.Temperature.HasValue,"Intel fixture");
                var engines=new Dictionary<string,double>();
                GpuSensors.AddEngine(engines,"pid_1_luid_0_eng_0",33);
                GpuSensors.AddEngine(engines,"pid_2_luid_0_eng_0",10);
                GpuSensors.AddEngine(engines,"pid_2_luid_0_eng_2",20);
                Assert(engines.Values.Max()==43,"peak engine");
                Assert(!Releases.Valid("") && !Releases.Valid("https://example.org/a/b") && Releases.Valid("example/power-menu"),"repository");
                Assert(Parse("v6.10")>Parse("v6.9") && Parse("v6")==new Version(6,0,0,0),"version");
                Assert(Parse("v7.1")==typeof(Menu).Assembly.GetName().Version,"public release tag matches application");
                try{Parse("v7-beta");Assert(false,"prerelease tag");}catch(InvalidDataException){count++;}
                var policy=new IdlePolicy();
                foreach(int mins in new[]{1,30,77}){
                    policy.Reset(0);int t=mins*60;
                    Assert(policy.Evaluate(t-1,t,mins,true,false,false,"")==IdleAction.None,"idle early");
                    Assert(policy.Evaluate(t,t,mins,true,false,false,"")==IdleAction.Enter,"idle enter");
                    Assert(policy.Evaluate(t+1,t,mins,true,true,true,"game")==IdleAction.Restore,"restore");
                    Assert(policy.Evaluate(t+2,t,mins,true,false,true,"game")==IdleAction.None,"manual");
                }
                ProfileCycle(c);Transitions();DeviceTests(temp,c);
                foreach(float scale in new[]{1f,1.25f,1.5f})Screens(c,scale);
                RestartCycle(c);
                Console.WriteLine(lang+" passed "+count+" assertions");return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
