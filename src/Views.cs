using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerMenu {
    class PanelButton : Button {
        readonly string glyph;
        public string Caption;
        protected bool SelectedMode;
        public PanelButton(string symbol) {
            glyph=symbol;
            TabStop=true; Cursor=Cursors.Hand; AccessibleRole=AccessibleRole.PushButton;
            DoubleBuffered=true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw,true);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent is LightRow?UI.Surface:UI.Paper);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            bool hover=Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
            bool close=glyph=="\uE8BB";
            Color bg=SelectedMode ? UI.Selected : hover ? UI.Hover : close ? UI.Paper : UI.Surface;
            float inset=UI.Px(2);
            var area=new RectangleF(inset,inset,Width-2*inset,Height-2*inset);
            using (var path=UI.Rounded(area,UI.Px(7)))
            using (var fill=new SolidBrush(bg))
            using (var edge=new Pen(Focused ? UI.Ink : close ? bg : UI.Edge,Focused ? UI.Px(2) : 1)) {
                g.FillPath(fill,path);
                g.DrawPath(edge,path);
            }
            DrawContent(g);
            if(!Enabled)using(var dim=new SolidBrush(Color.FromArgb(110,UI.Paper)))g.FillRectangle(dim,ClientRectangle);
        }
        protected const TextFormatFlags Center=TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;
        protected virtual void DrawContent(Graphics g) {
            string label=Caption ?? Text;
            int offset=0;
            if (glyph.Length>0) {
                int icon=UI.Px(18);
                int gap=label.Length==0 ? 0 : UI.Px(7);
                int available=Width-icon-gap-UI.Px(14);
                int textWidth=Math.Min(available,TextRenderer.MeasureText(g,label,Font,Size.Empty,Center).Width);
                int left=(Width-textWidth-icon-gap)/2;
                using (var font=new Font("Segoe Fluent Icons",UI.Px(15),GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g,glyph,font,new Rectangle(left,0,icon,Height),UI.Ink,Center);
                offset=icon+gap;
            }
            if (label.Length>0)
                TextRenderer.DrawText(g,label,Font,new Rectangle(offset,0,Width-offset,Height),UI.Ink,Center|TextFormatFlags.EndEllipsis);
        }
        protected override void OnGotFocus(EventArgs e) {base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e) {base.OnLostFocus(e);Invalidate();}
        protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);Invalidate();}
    }

    sealed class ModeCard : PanelButton {
        readonly int mode;
        public bool Active {
            get {return SelectedMode;}
            set {
                SelectedMode=value;
                AccessibleName=Text+(value ? L.T(", активен",", active") : "");
                Invalidate();
            }
        }
        public string Detail;
        public ModeCard(int i) : base("") {
            mode=i;
            RefreshTitle();
        }
        public void RefreshTitle(){
            Text=Power.Titles[mode];Active=SelectedMode;
        }
        protected override void DrawContent(Graphics g) {
            var state=g.Save();
            float scale=Width/368f;
            g.ScaleTransform(scale,scale);
            g.TranslateTransform(17,20);
            using (var pen=new Pen(Active ? UI.Accent : UI.Ink,1.55f)) {
                pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                if (mode==0) {
                    g.DrawPolygon(pen,new [] {new Point(14,2),new Point(4,14),new Point(11,14),new Point(9,22),new Point(20,10),new Point(13,10)});
                } else if (mode==1) {
                    g.DrawLine(pen,3,7,6,7);g.DrawLine(pen,12,7,21,7);
                    g.DrawLine(pen,3,17,12,17);g.DrawLine(pen,18,17,21,17);
                    g.DrawEllipse(pen,6,4,6,6);g.DrawEllipse(pen,12,14,6,6);
                } else if(mode==2) {
                    g.DrawBezier(pen,4,19,0,5,12,6,21,3);
                    g.DrawBezier(pen,21,3,21,17,14,23,4,19);
                    g.DrawLine(pen,3,21,15,10);
                } else {
                    g.DrawEllipse(pen,8,2,8,8);
                    g.DrawArc(pen,3,13,18,16,180,180);
                }
                if (Active) {
                    pen.Width=2.3f;
                    g.DrawLines(pen,new [] {new Point(316,12),new Point(321,17),new Point(331,6)});
                }
            }
            g.Restore(state);
            var format=TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            using (var title=UI.FontAt(16,true))
            using (var small=UI.FontAt(13,false)) {
                TextRenderer.DrawText(g,Text,title,UI.Box(55,10,264,23),UI.Ink,format);
                TextRenderer.DrawText(g,Detail,small,UI.Box(55,33,264,20),UI.Muted,format);
            }
        }
    }

    sealed class BindDialog : Form {
        public Binding Result;
        readonly Label hint;
        readonly Timer waiting = new Timer {Interval=4500};

        public BindDialog(Binding current) {
            waiting.Tick+=delegate {waiting.Stop();hint.Text=L.T("Windows не передала нажатие. Возможно, клавиша уже занята. Выберите другую клавишу или сочетание.","No key received. The shortcut may be in use. Try another.");};
            UI.FormStyle(this,L.T("Клавиша открытия","Menu shortcut"),440,212);
            UI.Label(this,L.T("Выберите горячую клавишу","Choose a hotkey"),20,10,405,40,15,true);
            hint=UI.Label(this,L.T("Можно нажать одну клавишу или сочетание.\nЕсли кнопка не определяется, назначьте ей F13 в программе клавиатуры и нажмите ещё раз.","Press a key or combination.\nIf undetected, map the key to F13 in your keyboard software and try again."),20,55,403,72,10,false);
            UI.Label(this,L.T("Сейчас   ","Current   ") + (current==null?L.T("не задано","unassigned"):current.ToString()),20,148,256,38,9,false);
            var cancel=UI.Button(this,L.T("Отмена","Cancel"),315,149,102,36); cancel.DialogResult=DialogResult.Cancel; CancelButton=cancel;
        }
        protected override void OnShown(EventArgs e) {base.OnShown(e);waiting.Start();}
        protected override void Dispose(bool disposing) {if (disposing) waiting.Dispose();base.Dispose(disposing);}
        public void Pick(Binding value) { Result=value; DialogResult=DialogResult.OK; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keys) {
            Keys key=keys & Keys.KeyCode;
            if (key==Keys.Escape) { DialogResult=DialogResult.Cancel; return true; }
            if (Keyboard.Modifier(key)) return true;
            if (key==Keys.F12 || (int)key==255 || key==Keys.None) {hint.Text=L.T("Эта клавиша зарезервирована или не имеет обычного кода. Нажмите другую клавишу.","This key is reserved or has no standard key code. Try another.");return true;}
            Pick(new Binding { Key=(int)key,Modifiers=Keyboard.Mods() }); return true;
        }
    }
    sealed class Timers : Form {
        public NumericUpDown[] Screen=new NumericUpDown[3], Sleep=new NumericUpDown[3];
        public Timers(Options c) {
            UI.FormStyle(this,L.T("Таймеры","Timers"),440,350);
            UI.Label(this,L.T("Таймеры бездействия","Idle timers"),20,10,400,38,15,true);
            UI.Label(this,L.T("Минуты для сети и батареи. 0 означает «никогда».","Minutes on AC and battery. 0 means never."),20,50,405,32,9,false);
            UI.Label(this,L.T("Режим","Mode"),20,93,125,25,9,true); UI.Label(this,L.T("Экран","Display"),173,93,107,25,9,true); UI.Label(this,L.T("Сон","Sleep"),306,93,100,25,9,true);
            for (int i=0;i<3;i++) {
                int y=129+i*42;
                UI.Label(this,Power.Titles[i],20,y,125,26,10,false);
                Screen[i]=Number(173,y,c.Screen[i],L.T("Экран · ","Display · ") + Power.Titles[i]);
                Sleep[i]=Number(306,y,c.Sleep[i],L.T("Сон · ","Sleep · ") + Power.Titles[i]);
            }
            UI.Label(this,L.T("Для своего режима откройте «Профили».","Open Profiles to edit custom timers."),20,252,401,26,9,false).ForeColor=UI.Muted;
            SettingsHub.Actions(this,290);
        }
        NumericUpDown Number(int x,int y,int value,string title) {
            var n=new NumericUpDown { Minimum=0,Maximum=10080,Value=value,Bounds=UI.Box(x,y,108,28),AccessibleName=title,
                BackColor=UI.Surface,ForeColor=UI.Ink,BorderStyle=BorderStyle.FixedSingle };
            foreach (Control child in n.Controls)
                if (!(child is TextBoxBase)) child.Paint+=PaintArrows;
            Controls.Add(n); return n;
        }
        internal static void PaintArrows(object sender,PaintEventArgs e) {
            var buttons=(Control)sender;
            var g=e.Graphics;
            g.Clear(UI.Hover);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(buttons.Width/16f,buttons.Height/20f);
            using (var pen=new Pen(UI.Ink,1.4f)) {
                g.DrawLines(pen,new [] {new Point(5,7),new Point(8,4),new Point(11,7)});
                g.DrawLines(pen,new [] {new Point(5,13),new Point(8,16),new Point(11,13)});
            }
        }
    }
}
