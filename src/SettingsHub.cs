using System;
using System.Drawing;
using System.Windows.Forms;

namespace PowerMenu {
    sealed class SectionButton : PanelButton {
        readonly string symbol;
        string detail;
        public string Detail {
            set {detail=value;AccessibleDescription=value;Invalidate();}
        }
        public SectionButton(string icon,string title,string hint):base("") {
            symbol=icon;SetLabels(title,hint);
        }
        public void SetLabels(string title,string hint){
            Text=AccessibleName=title;Detail=hint;
        }
        protected override void DrawContent(Graphics g) {
            var left=(Center & ~TextFormatFlags.HorizontalCenter)|TextFormatFlags.EndEllipsis;
            using(var icons=new Font("Segoe Fluent Icons",UI.Px(19),GraphicsUnit.Pixel))
            using(var arrow=new Font("Segoe Fluent Icons",UI.Px(11),GraphicsUnit.Pixel))
            using(var title=UI.FontAt(14,true))
            using(var small=UI.FontAt(12.5f,false)) {
                TextRenderer.DrawText(g,symbol,icons,UI.Box(10,0,33,68),UI.Accent,Center);
                var heading=UI.Box(49,10,193,25);
                var hint=UI.Box(49,34,193,22);
                heading.Width=hint.Width=Width-UI.Px(79);
                TextRenderer.DrawText(g,Text,title,heading,UI.Ink,left);
                TextRenderer.DrawText(g,detail,small,hint,UI.Muted,left);
                TextRenderer.DrawText(g,"\uE76C",arrow,new Rectangle(Width-UI.Px(28),0,UI.Px(20),Height),UI.Muted,Center);
            }
        }
    }

    sealed class SettingsHub : Form {
        public readonly SectionButton Stats,Turbo,Custom,TimersButton,Advanced,General;
        public readonly PanelButton About,Devices;
        public readonly CheckBox EnableEco;
        public readonly TextBox Minutes;
        public readonly PanelButton Pause;
        public event Action AutomationChanged;
        SectionButton Tile(int col,int y,string icon) {
            var item=new SectionButton(icon,"",""){Bounds=UI.Box(18+col*278,y,272,68)};
            Controls.Add(item);return item;
        }
        readonly Action localize;
        Label Heading(int y) {
            var label=UI.Label(this,"",22,y,470,27,10,true);
            label.ForeColor=UI.Muted;return label;
        }
        public void RefreshLanguage(){
            localize();Invalidate(true);
        }
        public SettingsHub(Options c) {
            UI.FormStyle(this,"PowerMenu Universal v7.1",586,490);
            var title=UI.Label(this,"",20,10,365,40,17,true);
            Pause=UI.Button(this,"",385,11,182,38,"\uE769");
            var idle=Heading(58);
            EnableEco=new CheckBox {Checked=c.AutoEco,Bounds=UI.Box(22,87,252,34)};
            Controls.Add(EnableEco);
            var timeout=UI.Label(this,"",275,87,140,34,10,false);
            Minutes=new TextBox {Text=c.IdleMinutes.ToString(),Enabled=c.AutoEco,
                ForeColor=UI.Ink,BackColor=UI.Surface,TextAlign=HorizontalAlignment.Center,Bounds=UI.Box(416,93,97,26)};
            Controls.Add(Minutes);
            var unit=UI.Label(this,"",520,87,48,34,10,false);
            var hint=UI.Label(this,"",22,123,544,27,9.5f,false);
            hint.ForeColor=UI.Muted;
            Action save=delegate {
                int n;
                bool valid=IdlePolicy.Minutes(Minutes.Text,out n);
                bool was=c.AutoEco,paused=c.Paused;int before=c.IdleMinutes;
                c.AutoEco=EnableEco.Checked;
                if(!c.AutoEco)c.Paused=false;
                if(valid)c.IdleMinutes=n;
                try {
                    if(was!=c.AutoEco || before!=c.IdleMinutes)c.Save();
                    hint.Text=valid?L.T("Настройки сохранены.","Settings saved."):L.T("Введите целое число минут больше нуля. Сохранено ","Enter a positive whole number. Kept ")+before+L.T(" мин."," min.");
                    hint.ForeColor=valid?UI.Muted:UI.Error;
                }catch(Exception e){
                    c.AutoEco=was;c.Paused=paused;c.IdleMinutes=before;EnableEco.Checked=was;
                    MessageBox.Show(this,e.Message,L.T("Ошибка сохранения","Save error"));
                }
                Minutes.Text=c.IdleMinutes.ToString();Minutes.Enabled=c.AutoEco;
                if((was!=c.AutoEco || before!=c.IdleMinutes) && AutomationChanged!=null)AutomationChanged();
            };
            EnableEco.Click+=delegate {save();};
            Minutes.Leave+=delegate {save();};
            Minutes.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;save();}};
            FormClosing+=delegate {if(Minutes.Text!=c.IdleMinutes.ToString())save();};
            var modes=Heading(156);
            Custom=Tile(0,187,"\uE77B");
            TimersButton=Tile(1,187,"\uE916");
            Stats=Tile(0,259,"\uEBAF");
            Turbo=Tile(1,259,"\uE945");
            var application=Heading(335);
            General=Tile(0,365,"\uE765");
            Advanced=Tile(1,365,"\uE713");
            About=UI.Button(this,"",18,439,206,38,"\uE946");
            Devices=UI.Button(this,"",227,439,210,38,"\uE772");
            var close=UI.Button(this,"",445,439,122,38);
            close.DialogResult=DialogResult.Cancel;CancelButton=close;
            localize=delegate{
                title.Text=L.T("Настройки","Settings");
                Pause.Text=c.Paused?L.T("Возобновить","Resume"):L.T("Пауза авто-Эко","Pause Auto Eco");
                idle.Text=L.T("Бездействие","Idle time");
                EnableEco.Text=L.T("Автоматически включать Эко","Enable Eco automatically");
                timeout.Text=L.T("Время бездействия","Idle timeout");
                Minutes.AccessibleName=L.T("Время бездействия в минутах","Idle timeout in minutes");
                unit.Text=L.T("мин","min");
                hint.Text=L.T("После видео, игры или загрузки отсчёт начинается заново.","Countdown restarts after media, games and downloads.");
                hint.ForeColor=UI.Muted;
                modes.Text=L.T("Режимы и питание","Power and modes");
                application.Text=L.T("Приложение","Application");
                Custom.SetLabels(L.T("Профили","Profiles"),L.T("Выбор и настройка","Select and edit"));
                TimersButton.SetLabels(L.T("Таймеры","Timers"),L.T("Экран и переход в сон","Display and sleep"));
                Stats.SetLabels(L.T("Эко","Eco"),L.T("Приложения и уведомления","Apps and notifications"));
                Turbo.SetLabels(L.T("Турбо","Turbo"),L.T("NVIDIA и приоритеты","NVIDIA and launchers"));
                Advanced.SetLabels(L.T("Доп. настройки","Advanced"),L.T("Правила и диагностика","Rules and diagnostics"));
                RefreshGeneral(c);
                About.Text=L.T("Язык, тема, версия","Language & theme");
                Devices.Text=L.T("Оборудование","Hardware");
                close.Text=L.T("Закрыть","Close");
            };
            localize();
        }
        void RefreshGeneral(Options c){
            General.SetLabels(L.T("Запуск и клавиши","Startup & keys"),L.T("Меню  ·  ","Menu  ·  ")+c.Shortcut);
        }
        public void ShowGeneral(Options c,Action<Form> changeKey,Action<Form,int,bool> bind) {
            using(var f=new Form()) {
                UI.FormStyle(f,L.T("Приложение","Application"),440,480);
                UI.Label(f,L.T("Запуск и клавиша","Startup and keys"),20,10,400,39,15,true);
                var key=UI.Button(f,L.T("Открыть меню   ·   ","Open menu   ·   ")+c.Shortcut,18,55,404,45,"\uE765");
                key.Click+=delegate {changeKey(f);key.Text=L.T("Открыть меню   ·   ","Open menu   ·   ")+c.Shortcut;RefreshGeneral(c);};
                var check=new CheckBox {Text=L.T("Запускать при входе в Windows","Start when I sign in to Windows"),Checked=LoginStart.Enabled,Bounds=UI.Box(22,108,397,32)};
                f.Controls.Add(check);
                check.Click+=delegate {
                    try {LoginStart.Enabled=check.Checked;RefreshGeneral(c);}
                    catch(Exception ex){check.Checked=LoginStart.Enabled;MessageBox.Show(f,ex.Message,L.T("Автозапуск","Startup"));}
                };
                UI.Label(f,L.T("Изменения сохраняются сразу.","Changes are saved immediately."),22,140,398,24,9,false).ForeColor=UI.Muted;
                UI.Label(f,L.T("Быстрые действия","Quick actions"),22,173,395,28,11,true);
                for(int i=0;i<5;i++){
                    int action=i;
                    var item=UI.Button(f,"",18,205+i*43,334,41);
                    var clear=UI.Button(f,L.T("Сброс","Reset"),354,205+i*43,68,41);
                    Action show=delegate {
                        item.Text=(action==4?L.T("Весь свет","All lights"):Power.Titles[action])+"  ·  "+(c.Quick[action]==null?L.T("Не задано","Unassigned"):c.Quick[action].ToString());
                        item.Invalidate();clear.Enabled=c.Quick[action]!=null;
                    };
                    show();
                    item.Click+=delegate {bind(f,action,false);show();};
                    clear.Click+=delegate {bind(f,action,true);show();};
                }
                var done=UI.Button(f,L.T("Готово","Done"),290,427,132,40);
                done.DialogResult=DialogResult.Cancel;f.CancelButton=done;
                f.ShowDialog(this);
            }
        }
        public static void Actions(Form f,int y) {
            var cancel=UI.Button(f,L.T("Отмена","Cancel"),175,y,110,40);
            cancel.DialogResult=DialogResult.Cancel;f.CancelButton=cancel;
            var save=UI.Button(f,L.T("Сохранить","Save"),290,y,132,40);
            save.DialogResult=DialogResult.OK;f.AcceptButton=save;
        }
    }

    sealed class EquipmentSettings : Form {
        public readonly CheckBox Lights,PumpScreen;
        int row=58;
        CheckBox Option(string text,bool value,bool supported) {
            var box=new CheckBox {Text=text,Checked=value,Enabled=supported,Visible=supported,Bounds=UI.Box(21,row,405,36)};
            Controls.Add(box);if(supported) row+=36;
            return box;
        }
        public readonly CheckBox Night;
        public readonly NumericUpDown Start,End;
        NumericUpDown Hour(int x,int value){
            var n=new NumericUpDown{Maximum=23,Minimum=0,Value=value,Bounds=UI.Box(x,row+6,66,28),ForeColor=UI.Ink,BackColor=UI.Surface};
            Controls.Add(n);return n;
        }
        public EquipmentSettings(Options c) {
            var h=Hardware.Current;
            UI.FormStyle(this,L.T("Правила подсветки","Lighting rules"),440,345);
            UI.Label(this,L.T("Подсветка в Эко и ночью","Eco and night lighting"),20,12,410,36,15,true);
            Lights=Option(L.T("Отключать RGB-подсветку в режиме Эко","Switch off RGB in Eco"),c.EcoLightsOff,h.AnyLight);
            PumpScreen=Option(L.T("Затемнять экран помпы в режиме Эко","Dim the pump display in Eco"),c.EcoPumpScreenOff,h.Pump);
            Night=Option(L.T("Ночью отключать RGB и экран помпы","Turn off RGB and pump display at night"),c.Night,h.AnyLight || h.Pump);
            UI.Label(this,L.T("С","From"),16,row,42,34,10,false);
            Start=Hour(61,c.NightStart);End=Hour(180,c.NightEnd);
            Start.Enabled=End.Enabled=h.AnyLight || h.Pump;
            UI.Label(this,L.T("до","to"),139,row,36,34,10,false);
            UI.Label(this,L.T("часов · по местному времени","hours · local time"),255,row,180,34,9,false);
            row+=40;
            var hint=UI.Label(this,"",21,row+4,399,58,9.5f,false);
            hint.ForeColor=UI.Muted;row+=70;
            var install=UI.Button(this,"",18,row,403,41);
            install.Visible=h.Rgb && !h.OpenRgb;
            if(install.Visible)row+=50;
            Action refresh=delegate {
                bool ready=h.OpenRgb || LightingControl.Installed;
                install.Text=ready?L.T("Освещение Windows","Windows Lighting"):LightingControl.HasPackage?L.T("Обновить PowerMenu Lighting","Update PowerMenu Lighting"):L.T("Установить PowerMenu Lighting","Install PowerMenu Lighting");
                hint.Text=h.Rgb && !ready?L.T("Для управления RGB в фоне установите PowerMenu Lighting.","Install PowerMenu Lighting to control RGB in the background."):
                    !h.AnyLight && !h.Pump && !h.Fans?L.T("Совместимые устройства не найдены. Подробнее в разделе «Оборудование».","No supported devices. See Hardware."):
                    L.T("В конце ночного интервала восстановится подсветка режима. Для RGB Palit перезапускается ThunderMaster.","Mode lighting returns at the end of the interval. Palit RGB restarts ThunderMaster.");
            };
            refresh();
            install.Click+=async delegate {
                install.Enabled=false;
                try {
                    if(LightingControl.Installed) System.Diagnostics.Process.Start("ms-settings:personalization-lighting");
                    else await LightingControl.Install(this);
                } catch(Exception error) {if(!IsDisposed) MessageBox.Show(this,error.Message,L.T("Подсветка","Lighting"));}
                finally {if(!IsDisposed){install.Enabled=true;refresh();}}
            };
            ClientSize=UI.Box(0,0,440,row+65).Size;
            SettingsHub.Actions(this,row+4);
            FormClosing+=delegate(object sender,FormClosingEventArgs e) {
                if(DialogResult==DialogResult.OK && Night.Checked && Start.Value==End.Value){e.Cancel=true;MessageBox.Show(this,L.T("Задайте разные часы.","Choose different hours."));return;}
                if(DialogResult==DialogResult.OK && h.Rgb && !h.OpenRgb && (Lights.Checked || Night.Checked) && !LightingControl.Installed) {
                    e.Cancel=true;
                    MessageBox.Show(this,L.T("Сначала установите PowerMenu Lighting или снимите флажок.","Install PowerMenu Lighting first or uncheck this option."),L.T("Подсветка","Lighting"));
                }
            };
        }
    }
}
