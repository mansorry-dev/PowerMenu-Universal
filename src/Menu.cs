using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyProduct("PowerMenu Universal v7.1")]
[assembly: System.Reflection.AssemblyCompany("mansorry-dev")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 mansorry-dev · GPL-3.0-only")]
[assembly: System.Reflection.AssemblyVersion("7.1.0.0")]

namespace PowerMenu {
    static class Program {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread] static void Main(string[] args) {
            if(args.Length>0 && (args[0]=="--install-fans" || args[0]=="--remove-fans")) {
                Environment.ExitCode=FanSetup.Configure(args);
                return;
            }
            bool background=args.Contains("--background");
            SetProcessDPIAware();
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if(args.Contains("--install-lighting")) {
                Environment.ExitCode=LightingControl.InstallPackage();
                return;
            }
            bool first,restart=false;
            using (var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PowerMenuRU.Open.1",out first)) {
                if (!first) {if (!background) signal.Set();return;}
                try {
                    L.Initialize(Options.LocalFolder);
                    var settings=Options.Load();
                    UI.ReadTheme(settings.Theme);
                    Hardware.Current=Hardware.Detect();
                    Hardware.Current.Configure(settings);
                    using (var form=new Menu(settings)) {
                        form.InitializeShortcut();
                        restart=RunMenu(form,signal,background,settings.FirstRun);
                    }
                } catch (Exception ex) {MessageBox.Show(ex.Message,L.T("Меню питания","Power menu"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
            }
            // Release the single-instance event and hotkeys before starting the replacement.
            if(restart)try{
                using(var child=System.Diagnostics.Process.Start(RestartInfo())){}
            }catch(Exception e){
                MessageBox.Show(L.T("Не удалось перезапустить PowerMenu. Откройте программу вручную. ","PowerMenu could not restart. Start it manually. ")+e.Message,
                    "PowerMenu",MessageBoxButtons.OK,MessageBoxIcon.Error);
            }
        }
        internal static bool RunMenu(Menu form,EventWaitHandle signal,bool background,bool firstRun){
            form.FormClosed+=delegate {Application.ExitThread();};
            var watch=ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                try {form.BeginInvoke((Action)form.OpenMenu);} catch (InvalidOperationException) {}
            },null,Timeout.Infinite,false);
            try {
                if(!background){
                    form.OpenMenu();
                    if(firstRun)form.BeginInvoke((Action)delegate {form.Equipment(true);});
                }
                Application.Run();
                return form.RestartRequested;
            }finally{
                using(var drained=new ManualResetEvent(false)){
                    if(watch.Unregister(drained))drained.WaitOne();
                }
            }
        }
        internal static System.Diagnostics.ProcessStartInfo RestartInfo(){
            return new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--background"){
                UseShellExecute=false,WorkingDirectory=Application.StartupPath
            };
        }
    }
    sealed partial class Menu : Form {
        readonly Options config;
        readonly ModeCard[] cards=new ModeCard[Power.Titles.Length];
        readonly Label current,status;
        readonly PanelButton profileButton;
        readonly Label summary,automatic;
        readonly ToolTip tips=new ToolTip();
        static string Navigation {get{return L.T("↑ ↓  Выбор      Enter  Применить      Esc  Закрыть","↑ ↓  Select      Enter  Apply      Esc  Close");}}
        internal bool RestartRequested {get;private set;}
        readonly ContextMenuStrip list;
        readonly Action localizeMenu;
        Action localizeTray;
        readonly NotifyIcon tray;
        readonly MenuMotion motion;
        readonly LightingControl lighting=new LightingControl();
        readonly PalitLighting palit=new PalitLighting();
        readonly PumpDisplay pump=new PumpDisplay();
        readonly EcoMonitor monitor=new EcoMonitor();
        readonly TurboControl turbo=new TurboControl();
        readonly GccFans fans=new GccFans();
        readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer();
        Binding registered;
        BindDialog capture;
        bool modal,scanDown,rawOn,quit;
        int regId=100, active=-1, feedbackMode=-1;
        IntPtr previous;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        public Menu(Options options) {
            config=options;
            turbo.Report=Issue;
#if UI_TEST
            config.History=new EnergyHistory(DateTime.UtcNow);
#else
            config.History=EnergyHistory.Open();
#endif
            config.History.CurrentMode=()=>config.Mode(Power.Active());
            UI.FormStyle(this,"",396,554);
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Opacity=0;
            motion=new MenuMotion(this,HideMenu);
            var title=UI.Label(this,"",18,9,313,30,15,true);
            current=UI.Label(this,"",19,39,320,21,9.75f,false);
            current.ForeColor=UI.Muted;
            title.MouseDown+=MovePanel;
            current.MouseDown+=MovePanel;
            for (int i=0;i<cards.Length;i++) {
                int index=i;
                var card=new ModeCard(i) {Bounds=UI.Box(14,68+i*66,368,64)};
                card.Click+=delegate {Apply(index);}; cards[i]=card; Controls.Add(card);
            }
            profileButton=UI.Button(this,L.T("Выбрать профиль","Select profile"),14,333,368,39,"\uE77B");
            profileButton.Click+=delegate {PanelAction(()=>Profiles(this));};
            automatic=UI.Label(this,"",18,374,360,24,9.5f,true);
            automatic.TextAlign=ContentAlignment.MiddleCenter;
            summary=UI.Label(this,"",16,398,364,27,9.75f,true);
            summary.TextAlign=ContentAlignment.MiddleCenter;
            status=UI.Label(this,Navigation,16,425,364,37,9.25f,false);
            status.TextAlign=ContentAlignment.MiddleCenter;
            status.ForeColor=UI.Muted;
            var light=UI.Button(this,"",14,463,182,39,"\uE706");
            light.Click+=delegate {PanelAction(()=>Lights(this));};
            var cooling=UI.Button(this,"",200,463,182,39,"\uE895");
            cooling.Click+=delegate {PanelAction(()=>Cooling(this));};
            var monitorButton=UI.Button(this,"",14,504,182,39,"\uE9D9");
            monitorButton.Click+=delegate {PanelAction(delegate {using(var f=new PcMonitor(config))f.ShowDialog(this);});};
            var timers=UI.Button(this,"",200,504,182,39,"\uE713");
            timers.Click+=delegate {ChangeSettings();};
            var close=UI.Button(this,"",342,14,38,36,"\uE8BB");
            close.Caption="";
            close.Click+=delegate {Dismiss();};
            localizeMenu=delegate{
                Text=L.T("Меню питания","Power menu");
                title.Text=L.T("Режим питания","Power mode");
                light.Text=L.T("Подсветка","Lighting");cooling.Text=L.T("Охлаждение","Cooling");
                monitorButton.Text=L.T("Мониторинг","Monitor");timers.Text=L.T("Настройки","Settings");
                close.Text=L.T("Закрыть","Close");
                tips.SetToolTip(close,L.T("Закрыть (Esc)","Close (Esc)"));
            };
            localizeMenu();
            list=new ContextMenuStrip {
                ShowImageMargin=false,ForeColor=UI.Ink,BackColor=UI.Paper,
                Renderer=new ToolStripProfessionalRenderer(new TrayColors())
            };
            TrayItem("Открыть меню","Open menu",delegate {OpenMenu();});
            TrayItem("Мониторинг ПК","PC monitor",delegate {
                if(modal)return;
                modal=true;
                try {using(var f=new PcMonitor(config)) {f.StartPosition=FormStartPosition.CenterScreen;f.ShowDialog(this);}}
                finally {modal=false;}
            });
            TrayItem("Оборудование","Hardware",delegate {if(!modal) Equipment(false);});
            TrayItem("Турбо · производительность","Turbo · performance",delegate {
                if(modal) return;
                modal=true;
                try {turbo.Show(this,config);} catch(Exception e) {Fail(L.T("Турбо","Turbo"),e);}
                finally {modal=false;SyncLighting();}
            });
            TrayItem("Эко · настройки","Eco · settings",delegate {
                if(modal) return;
                modal=true;
                try {if(monitor.Show(this,config))LeaveHome();} finally {modal=false;}
            });
            TrayItem("Настройки","Settings",delegate {if (!modal) {OpenMenu();motion.Finish();ChangeSettings();}});
            list.Items.Add(new ToolStripSeparator());
            var restart=TrayItem("Перезапустить","Restart",delegate{
                if(modal || RestartRequested)return;
                if(shutdown.HasValue && MessageBox.Show(this,L.T("Перезапуск отменит таймер выключения ПК. Продолжить?",
                    "Restarting cancels the PC shutdown timer. Continue?"),"PowerMenu",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                RestartRequested=quit=true;Close();
            });
            var exit=TrayItem("Выход","Exit",delegate {if(!modal){quit=true;Close();}});
            list.Opening+=delegate{
                restart.Enabled=exit.Enabled=!modal;
                restart.ToolTipText=modal?L.T("Сначала закройте окно настроек.","Close the open dialog first."):"";
            };
#if UI_TEST
            tray=null;quit=true;
            RefreshCards();
#else
            tray=new NotifyIcon {Icon=Icon,Text="PowerMenu Universal v7.1",ContextMenuStrip=list,Visible=true};
            tray.BalloonTipClicked+=delegate {if (!modal && registered==null) {OpenMenu();motion.Finish();ChangeKey();}};
            tray.MouseClick+=delegate(object sender,MouseEventArgs e) {if (e.Button==MouseButtons.Left) OpenMenu();};
            BootAutomation();
            for(int i=0;i<config.Quick.Length;i++)if(config.Quick[i]!=null)try{Keyboard.Register(Handle,200+i,config.Quick[i]);}
            catch{tray.ShowBalloonTip(6000,L.T("Клавиша занята","Key in use"),config.Quick[i]+L.T(" · выберите другую в настройках."," · choose another in Settings."),ToolTipIcon.Warning);}
            refresh.Interval=1400;
            refresh.Tick+=delegate {
                TickIdle();TickExtras();
                config.History.Tick();
                if (Visible && !modal) {Inspect();QuickStats();}
                SyncLighting();
            };
            refresh.Start();
            config.History.Tick();
            RefreshCards(); Place();
#endif
        }
        ToolStripItem TrayItem(string ru,string en,EventHandler click){
            var item=list.Items.Add(L.T(ru,en),null,click);
            localizeTray+=delegate{item.Text=L.T(ru,en);};
            return item;
        }
        void ChangeLanguage(){
            L.Select(config.Language);
            localizeMenu();localizeTray();KeyText();NavigationHint();RefreshCards();
            if(tray!=null && registered==null)tray.Text=L.T("Меню питания · выберите другую клавишу","Power menu · choose another key");
            Inspect();
            if(summary.Text.Length>0)ShowStats();
            Invalidate(true);
        }
        void SyncLighting() {
            if(changingDevices)return;
            int mode;
            try {mode=config.Mode(Power.Active());}
            catch(IOException) {lighting.Dispose();return;}
            bool custom=mode==Power.UserMode;
            var hw=Hardware.Current;
            if(mode!=lastFanMode){overrideFan=-1;lastFanMode=mode;}
            int fan=overrideFan>=0?overrideFan:custom ? config.Custom.Fan : mode;
            string fanError=fans.Sync(config.SyncGccFans && !hw.ExternalFans && hw.Fans ? fan : -1);
            if(fanError!=null) {
                Issue(fanError);
                if(Visible) Feedback(fanError,true);
                tray.ShowBalloonTip(7000,L.T("Вентиляторы GCC","GCC fans"),fanError,ToolTipIcon.Warning);
            }
            // Read-only monitoring must not suspend an enabled idle return.
            if(turbo.Tick(mode,config,tray) && (!modal || Application.OpenForms.OfType<PcMonitor>().Any(f=>f.Visible))) {
                Apply(1,true);
                return;
            }
            if(mode!=2)ReleaseMute();
            string note=monitor.Tick(mode,config);
            if(note!=null) tray.ShowBalloonTip(7000,L.T("Эко","Eco"),note,ToolTipIcon.Warning);
            bool dark=config.Blackout(DateTime.Now.Hour);
            string displayError=hw.Pump?pump.Sync(dark?-2:config.DisplayAt(mode)):null;
            // Let GCC finish loading its RGB settings before taking control.
            int target=dark?-1:config.RgbAt(mode,true);
            SyncLinks(fan,target);
            string message=hw.Rgb && !hw.OpenRgb?lighting.Sync(fans.Starting?0:target,config.Custom.Brightness,config.Custom.ColorRgb):null;
            string error=hw.Palit?palit.Sync(dark?-1:config.RgbAt(mode,false)):null;
            if(error!=null || displayError!=null) {
                message=string.Join(" · ",new[]{message,error,displayError}.Where(x=>x!=null && !x.StartsWith(L.T("Windows приняла","Windows accepted"))));
            }
            if(message==null) return;
            bool success=message.StartsWith(L.T("Windows приняла","Windows accepted"));
            if(!success)Issue(message);
            if(Visible) Feedback(message,!success);
            if((!Visible || modal) && !success) tray.ShowBalloonTip(7000,L.T("Подсветка","Lighting"),message,ToolTipIcon.Warning);
        }
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        void MovePanel(object sender,MouseEventArgs e) {
            if (e.Button!=MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
        }
        void UpdateTheme() {
            UI.ReadTheme(config.Theme);
            UI.WindowStyle(this);
            BackColor=motion.BackColor=UI.Paper;
            ForeColor=UI.Ink;
            foreach (Control item in Controls) item.ForeColor=UI.Ink;
            current.ForeColor=UI.Muted;
            automatic.ForeColor=UI.Accent;
            status.ForeColor=status.Text==Navigation ? UI.Muted : feedbackError ? UI.Error : UI.Accent;
            if(tray!=null){
                tray.ContextMenuStrip.BackColor=UI.Paper;
                tray.ContextMenuStrip.ForeColor=UI.Ink;
            }
            Invalidate(true);
        }
        public void InitializeShortcut() {
            try {Install(config.Shortcut);}
            catch (Exception ex) {
                string reason=ex is System.ComponentModel.Win32Exception &&
                    ((System.ComponentModel.Win32Exception)ex).NativeErrorCode==1409 ? L.T(" занята."," is in use.") : L.T(" недоступна."," is unavailable.");
                string message=L.T("Клавиша ","Shortcut ")+config.Shortcut+reason+L.T(" Выберите другую клавишу в меню."," Choose another key in the menu.");
                Feedback(message,true);
                tray.Text=L.T("Меню питания · выберите другую клавишу","Power menu · choose another key");
                tray.ShowBalloonTip(10000,L.T("Меню питания","Power menu"),message,ToolTipIcon.Warning);
            }
            KeyText();
        }
        void SetRaw(bool on) {
            if (rawOn==on) return;
            Keyboard.Raw(Handle,on); rawOn=on; scanDown=false;
        }
        void Install(Binding value) {
            if (value.Same(registered)) return;
            int next=regId==100 ? 101 : 100;
            if (value.Key==0) SetRaw(true);
            else Keyboard.Register(Handle,next,value);
            if (registered!=null && registered.Key!=0) Keyboard.UnregisterHotKey(Handle,regId);
            registered=value; regId=next;
            SetRaw(value.Key==0);
        }
        void KeyText() {
            tips.SetToolTip(current,L.T("Открыть меню · ","Open menu · ")+(registered==null?L.T("назначьте клавишу","assign shortcut"):registered.ToString()));
        }
        void PanelAction(Action show) {
            if(modal)return;
            modal=true;
            try {show();}
            catch(Exception e){Fail(L.T("Меню","Menu"),e);}
            finally {modal=false;RefreshCards();Inspect();}
        }
        readonly LoadMeter quick=new LoadMeter();
        bool sampling;
        static string Pct(double value){return value<0?"—":value.ToString("F0")+"%";}
        void ShowStats(){
            summary.Text=L.T("ЦП  ","CPU  ")+Pct(quick.Cpu)+"     GPU  "+Pct(quick.Gpu)
                +(quick.GpuWatts.HasValue?" · "+quick.GpuWatts.Value.ToString("F0")+L.T(" Вт"," W"):"")+L.T("     ОЗУ  ","     RAM  ")+Pct(quick.Ram);
        }
        async void QuickStats(){
            if(sampling || !Visible || modal)return;
            sampling=true;
            try {
                await System.Threading.Tasks.Task.Run(()=>quick.Read());
                if(!IsDisposed)ShowStats();
            } catch {if(!IsDisposed)summary.Text=L.T("Нет данных датчиков","Sensor data unavailable");}
            finally {sampling=false;}
        }
        public void Equipment(bool first) {
            modal=true;
            try {
                if(Visible) motion.Finish();
                if(first)Hardware.Current.Show(this,config,true,delegate {ChangeKey(Form.ActiveForm);});
                DeviceCenter(this,first);
            } finally {modal=false;}
        }
        void ChangeKey(Form parent=null) {
            bool wasModal=modal;
            modal=true;
            try {
                using (var dlg=new BindDialog(config.Shortcut)) {
                    capture=dlg; SetRaw(true);
                    if (dlg.ShowDialog(parent??this)!=DialogResult.OK) return;
                    Binding old=config.Shortcut;
                    Install(dlg.Result); config.Shortcut=dlg.Result;
                    try {config.Save();} catch {config.Shortcut=old; Install(old); throw;}
                    tray.Text="PowerMenu Universal v7.1";
                    Feedback(L.T("Клавиша открытия сохранена.","Menu shortcut saved."),false);
                }
            } catch (System.ComponentModel.Win32Exception e) {
                Fail(L.T("Назначение клавиши","Assign shortcut"),e.NativeErrorCode==1409 ?
                    new InvalidOperationException(L.T("Клавиша уже занята. Выберите другую клавишу или сочетание.","Already in use. Choose another key or shortcut.")) : (Exception)e);
            } catch (Exception e) {Fail(L.T("Назначение клавиши","Assign shortcut"),e);}
            finally {capture=null;modal=wasModal;SetRaw(registered!=null && registered.Key==0);KeyText();}
        }
        void ChangeSettings() {
            modal=true;
            try {
                using(var hub=new SettingsHub(config)) {
                    hub.About.Click+=delegate {About(hub);};
                    hub.Devices.Click+=delegate {DeviceCenter(hub);};
                    hub.Advanced.Click+=delegate {Advanced(hub);};
                    Action reflect=delegate {hub.Pause.Enabled=config.AutoEco;hub.Pause.Text=config.Paused?L.T("Возобновить","Resume"):L.T("Пауза авто-Эко","Pause Auto Eco");};
                    reflect();
                    hub.AutomationChanged+=delegate {ChangedAutomation();reflect();};
                    hub.Pause.Click+=delegate {config.Paused=!config.Paused;if(!Persist())config.Paused=!config.Paused;ChangedAutomation();reflect();};
                    hub.General.Click+=delegate {hub.ShowGeneral(config,ChangeKey,BindExtra);};
                    hub.Stats.Click+=delegate {if(monitor.Show(hub,config)){hub.Close();LeaveHome();}};
                    hub.Turbo.Click+=delegate {
                        try {turbo.Show(hub,config);SyncLighting();}
                        catch(Exception e) {MessageBox.Show(hub,e.Message,L.T("Турбо","Turbo"));}
                    };
                    hub.TimersButton.Click+=delegate {
                        using(var f=new Timers(config)) {
                            if(f.ShowDialog(hub)!=DialogResult.OK)return;
                            var oldScreen=config.Screen;var oldSleep=config.Sleep;
                            config.Screen=f.Screen.Select(n=>(int)n.Value).ToArray();
                            config.Sleep=f.Sleep.Select(n=>(int)n.Value).ToArray();
                            SaveSection(hub,delegate {config.Screen=oldScreen;config.Sleep=oldSleep;},
                                i=>i>=0 && i<oldScreen.Length && (config.Screen[i]!=oldScreen[i] || config.Sleep[i]!=oldSleep[i]));
                        }
                    };
                    hub.Custom.Click+=delegate {Profiles(hub);};
                    hub.ShowDialog(this);
                }
            } catch(Exception e) {Fail(L.T("Настройки","Settings"),e);}
            finally {modal=false;RefreshCards();Inspect();}
        }
        bool ApplyLighting(CustomProfile draft) {
            var old=config.Custom;
            config.Custom=draft;
            try {config.Save();}
            catch {config.Custom=old;throw;}
            if(Apply(Power.UserMode))return true;
            config.Custom=old;
            try {config.Save();}finally{SyncLighting();}
            return false;
        }
        void SaveSection(Form owner,Action undo,Func<int,bool> needsApply) {
            int i;
            try {i=config.Mode(Power.Active());config.Save();}
            catch(Exception e) {undo();MessageBox.Show(owner,e.Message,L.T("Не удалось сохранить настройки","Could not save settings"));return;}
            RefreshCards();
            if(needsApply(i))Apply(i);
            else {Feedback(L.T("Настройки сохранены.","Settings saved."),false);SyncLighting();}
        }
        bool Apply(int i,bool system=false) {
            bool ok=false;
            bool offer=i==2 && config.OfferApps && !modal && !system;
            UseWaitCursor=true;
            try {
                string skipped=Power.Apply(config,i,config.ScreenAt(i),config.SleepAt(i));
                ok=true;
                var hw=Hardware.Current;
                var missing=new System.Collections.Generic.List<string>();
                if(skipped!="")missing.Add(skipped);
                if(config.GpuAt(i) && !hw.Nvidia)missing.Add(L.T("профиль NVIDIA","NVIDIA profile"));
                if(config.SyncGccFans && !hw.ExternalFans && (!hw.Fans || !FanSetup.Installed))missing.Add(L.T("профиль GCC","GCC preset"));
                if(i==Power.UserMode){
                    if(config.Custom.Light(true)!=0 && !hw.Rgb)missing.Add(L.T("подсветка платы","board lighting"));
                    if(config.Custom.Light(false)!=0 && !hw.Palit)missing.Add(L.T("подсветка Palit","Palit lighting"));
                }
                if(config.DisplayAt(i)!=-1 && !hw.Pump)missing.Add(L.T("экран помпы","pump display"));
                skipped=string.Join(", ",missing);
                if(!system)ClearReturn();
                overrideFan=-1;fans.Retry();
                config.Record((system?(i==2?L.T("Простой → ","Idle → "):L.T("Автоматически → ","Automatic → ")):L.T("Вручную → ","Manual → "))+Power.Titles[i]+(i==3?" · "+config.Custom.Name:"")+(skipped==""?"":L.T(" · недоступно "," · unavailable ")+skipped));
                Persist();
                string message=Power.Descriptions[i]+L.T("\nЭкран: ","\nDisplay: ")+Power.Minutes(config.ScreenAt(i))+L.T(" · Сон: "," · Sleep: ")+Power.Minutes(config.SleepAt(i));
                Feedback(message+(skipped==""?L.T(" · Гибернация: выкл."," · Hibernate: off"):L.T(" · Частично"," · Partial")),skipped!="");
                if(skipped!="") tray.ShowBalloonTip(8000,L.T("Схема включена. Недоступные параметры","Plan active. Unavailable settings"),skipped,ToolTipIcon.Info);
                feedbackMode=i;
            } catch (Exception e) {offer=false;NotifyFailure(e);}
            finally {UseWaitCursor=false;Inspect();SyncLighting();}
            if(offer && active==2) {
                modal=true;
                try {EcoApps.Offer(this,config.Protected+";"+config.Monitored);}
                catch(Exception e){MessageBox.Show(this,e.Message,L.T("Приложения · Эко","Apps · Eco"));}
                finally {modal=false;}
            }
            return ok;
        }
        bool feedbackError;
        void Feedback(string message,bool error) {
            feedbackError=error;feedbackMode=-1;
            status.Text=message;status.ForeColor=error ? UI.Error : UI.Accent;
        }
        void NavigationHint() {feedbackMode=-1;status.Text=Navigation;status.ForeColor=UI.Muted;}
        void Fail(string title,Exception ex) {
            Feedback(title + ". " + ex.Message,true);
            bool saved=modal; modal=true;
            try {MessageBox.Show(this,ex.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally {modal=saved;}
        }
        void RefreshCards() {
            for (int i=0;i<cards.Length;i++) {
                cards[i].RefreshTitle();
                cards[i].Detail=L.T("Экран: ","Display: ") + Power.Minutes(config.ScreenAt(i)) + L.T("    ·    Сон: ","    · Sleep: ") + Power.Minutes(config.SleepAt(i));
                cards[i].AccessibleDescription=Power.Descriptions[i] + ". " + cards[i].Detail;
                cards[i].Invalidate();
            }
        }
        void Inspect() {
            active=-1;
            try {
                Guid id=Power.Active(); active=config.Mode(id);
                if (active<0) current.Text=L.T("Схема Windows   ·   ","Windows plan   ·   ") + (Power.Name(id) ?? id.ToString());
                else {
                    string difference=Power.Difference(id,active,config.ScreenAt(active),config.SleepAt(active),config.Custom);
                    current.Text= difference==null ? L.T("Активен   ·   ","Active   ·   ") + Power.Titles[active] : Power.Titles[active] + L.T(" · изменено в Windows: "," · changed in Windows: ") + difference;
                    if (difference!=null) active=-1;
                }
            } catch (Exception e) {active=-1;current.Text=L.T("Ошибка чтения: ","Read error: ") + e.Message;}
            profileButton.Text=L.T("Профиль  ·  ","Profile  ·  ")+config.Custom.Name+"    ›";
            profileButton.Invalidate();
            UpdateReason();
            if (feedbackMode!=-1 && feedbackMode!=active) NavigationHint();
            for (int i=0;i<cards.Length;i++) if (cards[i].Active!=(i==active)) {cards[i].Active=i==active;cards[i].Invalidate();}
        }
        void Place() {
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            int x=area.Left+(area.Width-Width)/2,y=area.Top+(area.Height-Height)/2;
            if(config.Position==1){x=area.Right-Width-12;y=area.Bottom-Height-12;}
            if(config.Position==2){x=Cursor.Position.X-Width/2;y=Cursor.Position.Y-65;}
            Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,x)),Math.Max(area.Top,Math.Min(area.Bottom-Height,y)));
        }
        public void OpenMenu() {
            if (modal) return;
            if (WindowState==FormWindowState.Minimized) WindowState=FormWindowState.Normal;
            if (feedbackMode!=-1) NavigationHint();
            IntPtr window=GetForegroundWindow(); if (window!=Handle) previous=window;
            UpdateTheme();
            if (!motion.Visible) Place();
            Show(); Activate(); SetForegroundWindow(Handle); Inspect();QuickStats();
            cards[active>=0 ? active : 0].Focus();
            if (Opacity==0 || motion.ClosingMenu) motion.Play(false);
        }
        void Dismiss() {
            if (Visible && !motion.ClosingMenu) motion.Play(true);
        }
        void HideMenu() {
            bool foreground=GetForegroundWindow()==Handle;
            Hide(); Opacity=0;
            if (foreground && previous!=IntPtr.Zero && IsWindowVisible(previous)) SetForegroundWindow(previous);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys) {
            if (keys==Keys.Escape) {Dismiss();return true;}
            if (motion.ClosingMenu) return true;
            if (motion.Visible) motion.Finish();
            if (keys==Keys.Up || keys==Keys.Down) {
                int i=Array.FindIndex(cards,x=>x.Focused);
                cards[i<0 ? 0 : (i+(keys==Keys.Down ? 1 : cards.Length-1))%cards.Length].Focus();return true;
            }
            return base.ProcessCmdKey(ref msg,keys);
        }
        protected override void WndProc(ref Message m) {
            if ((m.Msg==0x1a || m.Msg==0x320 || m.Msg==0x31a) && tray!=null && !Disposing)
                BeginInvoke((Action)delegate {if (!IsDisposed) UpdateTheme();});
            if(m.Msg==0x312 && m.WParam.ToInt32()>=200 && m.WParam.ToInt32()<205) {
                int index=m.WParam.ToInt32()-200;
                if(!modal && config.Quick[index]!=null){if(index==4)Blackout();else Apply(index);}
            } else if (m.Msg==0x312 && m.WParam.ToInt32()==regId) {
                if (capture!=null && registered!=null) capture.Pick(registered);
                else if (!modal) OpenMenu();
            } else if (m.Msg==0xff && rawOn) {
                bool up;
                Binding key=Keyboard.ScanOnly(m.LParam,out up);
                if (key!=null) {
                    if (up) scanDown=false;
                    else if (!scanDown && (capture!=null || key.Same(registered))) {
                        scanDown=true;
                        if (capture!=null) capture.Pick(key); else if (!modal) OpenMenu();
                    }
                }
            }
            base.WndProc(ref m);
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if (!quit && e.CloseReason==CloseReason.UserClosing) {e.Cancel=true;Dismiss();}
            if(!e.Cancel)config.History.Save();
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            // Close() and the owning using block can both dispose the same form.
            if (disposing && !IsDisposed && !Disposing) {
                Microsoft.Win32.SystemEvents.PowerModeChanged-=OnPower;
                Microsoft.Win32.SystemEvents.SessionSwitch-=OnSession;
                if(!probing)activity.Dispose();
                ReleaseMute();
                if(IsHandleCreated)for(int i=0;i<5;i++)Keyboard.UnregisterHotKey(Handle,200+i);
                refresh.Dispose();
                config.History.Save();
#if !UI_TEST
                refresh.Stop();refresh.Dispose();
                CloseLinks();
                fans.Dispose();
                turbo.Close();

                string displayError=Hardware.Current.Pump?pump.Close():null;
                if(displayError!=null) MessageBox.Show(displayError,L.T("Экран помпы","Pump display"));
                string error=Hardware.Current.Palit?palit.Close():null;
                if(error!=null) MessageBox.Show(error,L.T("Подсветка Palit","Palit lighting"));
                lighting.Dispose();
#endif
                tips.Dispose();
                if (motion!=null) motion.Dispose();
                if (IsHandleCreated) {
                    if (registered!=null && registered.Key!=0) Keyboard.UnregisterHotKey(Handle,regId);
                    if (rawOn) SetRaw(false);
                }
                if (tray!=null) {tray.Visible=false;tray.Dispose();}
                if(list!=null)list.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
