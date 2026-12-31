using System;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Xml.Serialization;
using System.Xml;

namespace PowerMenu {
    // Mute the existing default render endpoint only for a manual departure.
    sealed class OutputMute {
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Devices{void Skip();void Default(int flow,int role,out Device endpoint);}
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device{void Activate(ref Guid iid,int flags,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object volume);}
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Volume{
            void A();void B();void C();void D();void E();void F();void G();void H();void I();void J();void K();
            void SetMute(int mute,IntPtr ctx);void GetMute(out int value);
        }
        Volume saved;
        public void Mute(){
            if(saved!=null)return;
            var devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            Device device;devices.Default(0,1,out device);
            object endpoint;var id=typeof(Volume).GUID;device.Activate(ref id,23,IntPtr.Zero,out endpoint);
            var volume=(Volume)endpoint;int was;volume.GetMute(out was);
            if(was==0){volume.SetMute(1,IntPtr.Zero);saved=volume;}
        }
        public void Restore(){
            if(saved==null)return;
            var v=saved;saved=null;v.SetMute(0,IntPtr.Zero);
        }
    }
    sealed partial class Menu {
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,int msg,IntPtr w,IntPtr l);
        readonly OutputMute mute=new OutputMute();
        void ReleaseMute(){try{mute.Restore();}catch(Exception e){Issue(L.T("Не удалось вернуть звук. ","Could not restore audio. ")+e.Message);}}
        void LeaveHome(){
            if(!Apply(2))return;
            if(config.LeaveMute)try{mute.Mute();}catch(Exception e){NotifyFailure(e);}
            if(config.LeaveScreen)PostMessage((IntPtr)0xffff,0x112,(IntPtr)0xf170,(IntPtr)2);
        }
        void Issue(string text) {
            if(lastIssue==text)return;
            lastIssue=text;config.Record(text);Persist();
        }
        void BindExtra(Form f,int index,bool clear){
            Binding old=config.Quick[index],next=null;
            if(!clear)using(var d=new BindDialog(old)){
                if(d.ShowDialog(f)!=DialogResult.OK)return;
                next=d.Result;
                if(next.Key==0 || next.Modifiers==0){MessageBox.Show(f,L.T("Для быстрого действия используйте сочетание с Ctrl, Alt, Shift или Win.","Use a combination with Ctrl, Alt, Shift or Win."));return;}
                if(next.Same(old))return;
            }
            Keyboard.UnregisterHotKey(Handle,200+index);
            try{
                if(next!=null)Keyboard.Register(Handle,200+index,next);
                config.Quick[index]=next;config.Save();
            }catch(Exception e){
                config.Quick[index]=old;Keyboard.UnregisterHotKey(Handle,200+index);
                if(old!=null)try{Keyboard.Register(Handle,200+index,old);}catch{}
                MessageBox.Show(f,L.T("Не удалось назначить клавишу. Выберите другую. ","Could not assign shortcut. Try another. ")+e.Message);
            }
        }
        DateTime? shutdown;
        double nextWarning;
        bool readingWarning;
        readonly LoadMeter warnMeter=new LoadMeter();
        async void TickExtras(){
            if(shutdown.HasValue && DateTime.Now>=shutdown.Value){
                shutdown=null;
                if(MessageBox.Show(Form.ActiveForm??this,L.T("Время вышло. Завершить работу Windows сейчас? Сохраните файлы.","Time is up. Save your work. Shut down Windows now?"),L.T("Таймер выключения","Shutdown timer"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                    try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),"/s /t 0"){UseShellExecute=false,CreateNoWindow=true});}
                    catch(Exception e){NotifyFailure(e);}
                }
            }
            if(readingWarning || Now<nextWarning || (!config.WarnHeat && !config.WarnLoad))return;
            nextWarning=Now+16;readingWarning=true;
            try{
                bool load=config.WarnLoad && config.Mode(Power.Active())==2;
                if(!config.WarnHeat && !load)return;
                var sensors=await Task.Run(delegate {warnMeter.Read();return config.WarnHeat?Sensors.Read():new Sensors();});
                if(IsDisposed)return;
                bool hot=config.WarnHeat && (sensors.Cpu>=90 || warnMeter.Temperature>=85);
                if(hot || load && (warnMeter.Cpu>=80 || warnMeter.Gpu>=80)){
                    nextWarning=Now+120;
                    tray.ShowBalloonTip(7000,hot?L.T("Температура","Temperature"):L.T("Нагрузка в Эко","Eco load"),hot?sensors.Temperatures(warnMeter):
                        L.T("ЦП ","CPU ")+Pct(warnMeter.Cpu)+" · GPU "+Pct(warnMeter.Gpu),ToolTipIcon.Warning);
                }
            }catch(Exception e){Issue(e.Message);}finally{readingWarning=false;}
        }
        void ShutdownPage(Form owner){
            using(var f=Page(L.T("Таймер выключения","Shutdown timer"),264)){
                UI.Label(f,shutdown.HasValue?L.T("Подтверждение в ","Confirm at ")+shutdown.Value.ToString("dd.MM HH:mm"):L.T("Таймер не запущен","Timer inactive"),22,51,418,29,11,true);
                UI.Label(f,L.T("Через сколько минут","Delay in minutes"),22,88,197,31,10,false);
                var count=Entry(f,L.T("Минуты","Minutes"),"60",231,92,155);
                UI.Label(f,L.T("Перед выключением потребуется подтверждение. При выходе из PowerMenu таймер отменяется.","You must confirm before Windows shuts down. Exiting PowerMenu cancels the timer."),22,127,425,57,9.5f,false);
                var set=UI.Button(f,L.T("Запустить","Start"),18,201,146,40);
                var cancel=UI.Button(f,L.T("Остановить","Stop"),166,201,144,40);cancel.Enabled=shutdown.HasValue;
                cancel.Click+=delegate{shutdown=null;f.Close();};
                set.Click+=delegate{int mins;if(!IdlePolicy.Minutes(count.Text,out mins)||mins>10080){MessageBox.Show(f,L.T("Укажите от 1 до 10 080 минут.","Enter 1 to 10,080 minutes."));return;}
                    shutdown=DateTime.Now.AddMinutes(mins);f.Close();};
                Back(f,201);f.ShowDialog(owner);
            }
        }
        void Detection(Form owner){
            using(var f=Page(L.T("Распознавание активности","Activity detection"),427,440)){
                UI.Label(f,L.T("Процессы игр через «;»","Game processes separated by “;”"),22,52,401,30,10,true);
                var games=Entry(f,L.T("Игры","Games"),config.Games,22,88,393);
                UI.Label(f,L.T("Папки загрузок через «;»","Download folders separated by “;”"),22,124,295,26,10,true);
                var folders=Entry(f,L.T("Папки","Folders"),config.Folders,22,155,309);
                var add=UI.Button(f,L.T("Обзор","Browse"),335,147,86,39);
                add.Click+=delegate{using(var dialog=new FolderBrowserDialog()){
                    if(dialog.ShowDialog(f)==DialogResult.OK)folders.Text+=(folders.Text==""?"":";")+dialog.SelectedPath;
                }};
                UI.Label(f,L.T("В своих папках учитываются любые записи, включая подпапки. Выбирайте только папки загрузок. После записи защита действует ещё 60 секунд.","All writes in added folders and subfolders count. Select download folders only. Protection lasts another 60 seconds after a write."),22,192,396,70,9.5f,false);
                UI.Label(f,L.T("Медиасеансы Windows могут учитывать музыку. Игры вне списка и загрузки без видимых файлов могут быть пропущены.","Windows media sessions may include music. Games outside this list or downloads with hidden files may go unnoticed."),22,264,396,59,9.5f,false);
                UI.Label(f,activity.Warning,22,326,399,39,9,false).ForeColor=UI.Error;
                SettingsHub.Actions(f,371);
                if(f.ShowDialog(owner)==DialogResult.OK){config.Games=games.Text;config.Folders=folders.Text;Persist();ResetIdle();}
            }
        }
        void Advanced(Form owner){
            using(var f=Page(L.T("Доп. настройки","Advanced"),404,586)){
                string[] titles={L.T("Активность","Activity"),L.T("История","History"),L.T("Перенос настроек","Transfer settings"),L.T("Расположение","Position"),L.T("Выключение ПК","Shut down PC"),L.T("Схема Windows","Windows plan")};
                string[] hints={L.T("Игры и папки загрузок","Games and download folders"),L.T("Режимы и ошибки","Modes and errors"),L.T("Экспорт и импорт","Export and import"),L.T("Место открытия меню","Where the menu opens"),L.T("Таймер с подтверждением","Timer with confirmation"),L.T("Вернуть исходную схему","Restore original plan")};
                string[] icons={"\uE7FC","\uE81C","\uE8B7","\uE7C9","\uE916","\uE7E8"};
                Action[] actions={delegate{Detection(f);},delegate{
                    using(var log=Page(L.T("История","History"),420,560)){
                        log.Controls.Add(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Bounds=UI.Box(20,58,520,292),Text=config.Log.Length==0?L.T("Пока нет записей","No entries yet"):string.Join(Environment.NewLine,config.Log),BackColor=UI.Surface,ForeColor=UI.Ink});
                        Back(log,365,411);log.ShowDialog(f);
                    }
                },delegate{Transfer(f);},delegate{
                    using(var page=Page(L.T("Расположение меню","Menu position"),212)){
                        string[] names={L.T("По центру","Center"),L.T("Справа внизу","Bottom right"),L.T("У курсора","At cursor")};
                        for(int i=0;i<3;i++){int pos=i;var item=new PeriodButton(names[i]){Bounds=UI.Box(18+i*146,72,143,46),Active=i==config.Position};
                            item.Click+=delegate{config.Position=pos;Persist();page.Close();};page.Controls.Add(item);}
                        Back(page,149);page.ShowDialog(f);
                    }
                },delegate{ShutdownPage(f);},delegate{
                    string name=Power.Name(config.Original);
                    if(name==null){MessageBox.Show(f,L.T("Исходная схема больше не существует.","Original plan no longer exists."));return;}
                    if(MessageBox.Show(f,L.T("Включить схему «","Activate plan «")+name+"»?"+(config.Original==Power.Templates[1]?L.T(" Для старой установки используется «Сбалансированная»."," An older installation will use Balanced."):""),L.T("Схема Windows","Windows plan"),MessageBoxButtons.YesNo)==DialogResult.Yes){
                        Power.Activate(config.Original);ClearReturn();config.Record(L.T("Схема Windows · ","Windows plan · ")+name);Persist();Inspect();SyncLighting();
                    }
                }};
                for(int i=0;i<actions.Length;i++){
                    var act=actions[i];
                    var tile=new SectionButton(icons[i],titles[i],hints[i]){Bounds=UI.Box(18+i%2*278,61+i/2*72,272,68)};
                    tile.Click+=delegate{try{act();}catch(Exception ex){MessageBox.Show(f,ex.Message,L.T("Настройки","Settings"));}};f.Controls.Add(tile);
                }
                UI.Label(f,L.T("Последняя ошибка · ","Last error · ")+(lastIssue==""?L.T("нет","n/a"):lastIssue),22,280,540,54,9,false).ForeColor=UI.Muted;
                Back(f,346,440);f.ShowDialog(owner);
            }
        }
        void Transfer(Form owner){
            using(var f=Page(L.T("Перенос настроек","Transfer settings"),246)){
                UI.Label(f,L.T("Профили, таймеры, тариф и правила режимов. Клавиши, пути, история и привязки устройств остаются на этом ПК. Для импорта включите «Обычный».","Profiles, timers, rate and mode rules. Shortcuts, paths, history and device links stay on this PC. Switch to Normal to import."),22,51,426,76,10,false);
                var save=UI.Button(f,L.T("Экспорт","Export"),18,133,216,41);
                var open=UI.Button(f,L.T("Импорт","Import"),238,133,217,41);
                var serializer=new XmlSerializer(typeof(Options));
                save.Click+=delegate{
                    using(var dlg=new SaveFileDialog{Filter="PowerMenu XML|*.xml",FileName="PowerMenu-settings.xml"}){
                        if(dlg.ShowDialog(f)!=DialogResult.OK)return;
                        try{
                            var copy=config.Portable();
                            using(var file=File.Create(dlg.FileName))serializer.Serialize(file,copy);
                        }catch(Exception ex){MessageBox.Show(f,ex.Message);}
                    }
                };
                open.Click+=delegate{
                    using(var dlg=new OpenFileDialog{Filter="PowerMenu XML|*.xml"}){
                        if(config.Mode(Power.Active())!=1){MessageBox.Show(f,L.T("Сначала включите «Обычный».","Switch to Normal first."));return;}
                        if(dlg.ShowDialog(f)!=DialogResult.OK)return;
                        try {
                            Options other;
                            using(var reader=XmlReader.Create(dlg.FileName,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1048576}))
                                other=(Options)serializer.Deserialize(reader);
                            other.ValidateExtra();
                            if(other.Screen.Length!=3 || other.Sleep.Length!=3 || other.Screen.Concat(other.Sleep).Any(x=>x<0 || x>10080) ||
                                other.EcoRate<0 || other.EcoRate>9999.99m || other.OtherWatts<0 || other.OtherWatts>9999 || other.EcoPcWatts<0 || other.EcoPcWatts>9999)throw new InvalidDataException(L.T("Проверьте значения.","Check the values."));
                            if(MessageBox.Show(f,L.T("Заменить профили (","Replace profiles (")+other.Profiles.Count()+L.T("), таймеры, тариф и правила? Копия текущих настроек сохранится рядом с settings.xml.","), timers, rate and rules? A backup will be saved next to settings.xml."),L.T("Импорт","Import"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                            File.Copy(Path.Combine(Options.LocalFolder,"settings.xml"),Path.Combine(Options.LocalFolder,"before-import-"+Guid.NewGuid()+".xml"));
                            var before=config.Portable();
                            config.Import(other,true);
                            if(!Persist()){config.Import(before,false);return;}
                            ChangedAutomation();RefreshCards();Apply(1);
                            f.Close();owner.Close();if(owner.Owner!=null)owner.Owner.Close();
                        }catch(Exception e){MessageBox.Show(f,e.Message,L.T("Импорт","Import"));}
                    }
                };
                Back(f,191);f.ShowDialog(owner);
            }
        }
    }
    public sealed partial class Options {
        public Options Portable(){
            var copy=(Options)MemberwiseClone();
            copy.Links=new DeviceLinks();
            copy.Monitored=copy.Theme=copy.Language=copy.RgbDevice="";copy.MonitorApps=false;copy.Log=new string[0];copy.Folders=copy.Protected=copy.Games="";
            copy.Quick=new Binding[5];copy.Shortcut=new Binding{Key=121,Modifiers=3};
            copy.Plans=new Options().Plans;copy.Original=copy.Prior=copy.PriorProfile=Guid.Empty;
            copy.IdleStamp=0;return copy;
        }
        public void Import(Options other,bool fresh){
            Custom=other.Custom;Others=other.Others;
            if(!fresh)Paused=other.Paused;
            if(fresh)foreach(var p in Profiles)p.Plan=Guid.NewGuid();
            Screen=other.Screen;Sleep=other.Sleep;EcoRate=other.EcoRate;OtherWatts=other.OtherWatts;EcoPcWatts=other.EcoPcWatts;
            IdleMinutes=other.IdleMinutes;AutoEco=other.AutoEco;if(fresh)Paused=false;OfferApps=other.OfferApps;
            TurboGpu=other.TurboGpu;TurboLaunchers=other.TurboLaunchers;TurboReturn=other.TurboReturn;
            Night=other.Night;NightStart=other.NightStart;NightEnd=other.NightEnd;
            EcoLightsOff=other.EcoLightsOff;EcoPumpScreenOff=other.EcoPumpScreenOff;
        }
    }
}
