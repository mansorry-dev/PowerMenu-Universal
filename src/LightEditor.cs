using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerMenu {
    sealed class LightChoice : PanelButton {
        public void Mark(bool active) {
            SelectedMode=active;
            AccessibleDescription=active?L.T("Выбрано","Selected"):"";
            Invalidate();
        }
        public LightChoice(string text,string group):base("") {
            Text=text;AccessibleName=group+" · "+text;Font=UI.FontAt(13,true);
        }
        protected override void DrawContent(Graphics g) {
            base.DrawContent(g);
            if(SelectedMode)using(var pen=new Pen(UI.Accent,UI.Px(3))) {
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,Width/2-UI.Px(9),Height-UI.Px(7),Width/2+UI.Px(9),Height-UI.Px(7));
            }
        }
    }

    sealed class LightRow : Panel {
        readonly LightChoice[] choices=new LightChoice[3];
        public int Value {get;private set;}
        public event Action Changed;
        public void SelectValue(int value) {
            Value=value;
            for(int i=0;i<3;i++)choices[i].Mark(i==0?value==0:i==1?value==1:value==-1);
            if(Changed!=null)Changed();
        }
        public LightRow(Form owner,int y,string title,string hint,bool available,int initial,bool display=false) {
            Bounds=UI.Box(18,y,528,display?125:76);
            DoubleBuffered=true;BackColor=UI.Paper;owner.Controls.Add(this);
            var heading=UI.Label(this,title,16,12,249,26,10.5f,true);
            var note=UI.Label(this,available?hint:L.T("Устройство недоступно","Device unavailable"),16,38,249,23,9,false);
            heading.BackColor=note.BackColor=UI.Surface;note.ForeColor=UI.Muted;
            string[] labels={L.T("Авто","Auto"),L.T("Вкл","On"),L.T("Выкл","Off")};
            for(int i=0;i<3;i++){
                int value=i==0?0:i==1?1:-1;
                var b=new LightChoice(labels[i],title){Bounds=UI.Box(273+i*80,16,79,44)};
                b.Click+=delegate {SelectValue(value);};
                choices[i]=b;Controls.Add(b);b.Visible=available;
            }
            SelectValue(initial);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=UI.Rounded(new RectangleF(1,1,Width-2,Height-2),UI.Px(11)))
            using(var fill=new SolidBrush(UI.Surface))
            using(var border=new Pen(UI.Edge)) {g.FillPath(fill,path);g.DrawPath(border,path);}
        }
    }

    sealed class LightEditor : Form {
        internal readonly LightRow Board,Card,Display;
        internal readonly TrackBar Level;
        internal readonly PanelButton ApplyButton;
        readonly CustomProfile original;
        int rgb,brightness;
        internal readonly Label State;
        internal readonly PanelButton Rules,Black,Devices;
        internal readonly PanelButton Palette;
        public LightEditor(CustomProfile profile,Func<CustomProfile,bool> apply) {
            original=profile;rgb=profile.ColorRgb;brightness=profile.Brightness;
            var hw=Hardware.Current;
            UI.FormStyle(this,L.T("Подсветка","Lighting"),564,574);
            UI.Label(this,L.T("Подсветка","Lighting"),21,10,265,39,17,true);
            Devices=UI.Button(this,L.T("Источник RGB","RGB device"),311,8,235,38,"\uE772");
            UI.Label(this,L.T("«Применить» сохранит подсветку и включит пользовательский профиль.","Apply saves lighting and activates the entire Custom profile."),22,49,525,28,9.5f,false).ForeColor=UI.Muted;
            Board=new LightRow(this,89,hw.OpenRgb?L.T("Устройство OpenRGB","OpenRGB device"):hw.RgbId==""?L.T("Вентиляторы и СЖО","Fans and liquid cooling"):L.T("Устройство Windows","Windows device"),hw.OpenRgb?hw.OpenName:hw.RgbId==""?L.T("GIGABYTE  ·  общая RGB-зона","GIGABYTE · shared RGB zone"):"Dynamic Lighting",hw.Rgb,profile.Light(true));
            Card=new LightRow(this,171,L.T("Видеокарта Palit","Palit graphics card"),L.T("Полоска RGB  ·  ThunderMaster","RGB strip · ThunderMaster"),hw.Palit,profile.Light(false));
            Display=new LightRow(this,253,L.T("Экран помпы","Pump display"),L.T("ID-COOLING  ·  яркость экрана","ID-COOLING · brightness"),hw.Pump,
                profile.PumpOff?-1:profile.DisplayLevel<0?0:1,true);
            int level=profile.DisplayLevel;
            if(level<0 && hw.Pump)try {level=PumpDisplay.Send(null);}catch{}
            Level=new TrackBar {AccessibleName=L.T("Яркость экрана помпы, %","Pump display brightness, %"),AutoSize=false,Minimum=0,Maximum=100,
                Value=level<0?100:level,SmallChange=1,LargeChange=10,TickStyle=TickStyle.None,
                Bounds=UI.Box(13,78,428,34),BackColor=UI.Surface,Visible=hw.Pump};
            Display.Controls.Add(Level);
            var reading=UI.Label(Display,"",445,75,65,33,11,true);
            reading.BackColor=UI.Surface;reading.TextAlign=ContentAlignment.MiddleRight;
            reading.Visible=hw.Pump;
            Action refresh=delegate {
                Level.Enabled=Display.Value>=0;
                reading.Text=Display.Value<0?L.T("Выкл","Off"):Display.Value==0?L.T("Авто","Auto"):Level.Value+"%";
                reading.ForeColor=Display.Value==1?UI.Accent:UI.Muted;
            };
            Display.Changed+=refresh;
            Level.ValueChanged+=delegate {Display.SelectValue(1);};refresh();
            var info=UI.Label(this,L.T("«Авто» возвращает штатное управление. Изменение подсветки Palit перезапускает ThunderMaster.","Auto uses the device utility settings. Select Off to dim fully. Changing Palit lighting restarts ThunderMaster."),22,381,518,43,9.5f,false);
            info.ForeColor=UI.Muted;
            if(hw.Rgb && !hw.OpenRgb && !LightingControl.Installed)info.Text=L.T("Для RGB установите или обновите PowerMenu Lighting в разделе «Эко и ночь».","Install or update PowerMenu Lighting in Eco & night for RGB.");
            string hint=info.Text;
            Action edited=delegate {info.Text=hint;info.ForeColor=UI.Muted;};
            Board.Changed+=edited;Card.Changed+=edited;Display.Changed+=edited;
            State=UI.Label(this,"",22,425,522,30,9.25f,true);
            Palette=UI.Button(this,L.T("Цвет и яркость","Color & brightness"),18,458,176,41,"\uE790");
            Palette.Enabled=hw.Rgb;
            Palette.Click+=delegate {if(PickColor())Board.SelectValue(rgb<0?0:1);};
            Black=UI.Button(this,L.T("Выключить всё","Lights out"),197,458,172,41);
            Rules=UI.Button(this,L.T("Эко и ночь","Eco & night"),372,458,174,41);
            UI.Label(this,L.T("Профиль · ","Profile · ")+profile.Name,22,510,258,41,10,true);
            var cancel=UI.Button(this,L.T("Закрыть","Close"),285,510,119,41);
            cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
            ApplyButton=UI.Button(this,L.T("Применить","Apply"),409,510,138,41,"\uE73E");
            ApplyButton.Enabled=hw.Rgb || hw.Palit || hw.Pump;
            ApplyButton.Click+=delegate {
                if(hw.Rgb && !hw.OpenRgb && Board.Value!=0 && !LightingControl.Installed) {
                    MessageBox.Show(this,L.T("Обновите PowerMenu Lighting в разделе «Эко и ночь».","Update PowerMenu Lighting in Eco & night."),L.T("Подсветка","Lighting"));return;
                }
                edited();
                try {
                    if(!apply(Draft()))return;
                    info.Text=L.T("Настройки сохранены. Включён режим «Пользовательский».","Settings saved. Custom mode is active.");
                    info.ForeColor=UI.Accent;
                } catch(Exception e) {
                    MessageBox.Show(this,e.Message,L.T("Ошибка сохранения","Save error"));
                }
            };
            AcceptButton=ApplyButton;
        }
        bool PickColor(){
            using(var f=new ColorEditor(rgb,brightness)){
                if(f.ShowDialog(this)!=DialogResult.OK)return false;
                brightness=f.Level.Value;rgb=f.Rgb;return true;
            }
        }
        internal CustomProfile Draft(){
            var p=original.Copy();var h=Hardware.Current;
            if(h.Rgb){p.BoardLight=Board.Value;p.Brightness=brightness;p.ColorRgb=rgb;}
            if(h.Palit)p.CardLight=Card.Value;
            if(h.Pump) {
                p.PumpOff=Display.Value<0;
                p.DisplayLevel=Display.Value==0?-1:Level.Value;
            }
            return p;
        }
    }
}
