using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerMenu {
    sealed class TrayColors : ProfessionalColorTable {
        public override Color ToolStripDropDownBackground {get {return UI.Paper;}}
        public override Color MenuBorder {get {return UI.Edge;}}
        public override Color MenuItemBorder {get {return UI.Hover;}}
        public override Color MenuItemSelected {get {return UI.Hover;}}
    }

    static class UI {
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Margins margins);
        struct Margins {public int Left,Right,Top,Bottom;}
        static float scale=Math.Min(GetDpiForSystem()/96f,Math.Min(
            (Screen.PrimaryScreen.WorkingArea.Height-50)/620f,(Screen.PrimaryScreen.WorkingArea.Width-34)/586f));
        public static Color Ink,Muted,Accent,Paper,Surface,Edge,Hover,Selected,Error;
        static bool dark;
        static UI() {ReadTheme();}

        public static void ReadTheme(string preference="") {
            const string root=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\";
            bool night=preference=="dark" || (preference!="light" &&
                (int)Registry.GetValue(root+@"Themes\Personalize","AppsUseLightTheme",1)==0);
            var palette=Registry.GetValue(root+@"Explorer\Accent","AccentPalette",null) as byte[];
            Color accent=SystemColors.Highlight;
            if (palette!=null && palette.Length>=20) {
                // Windows stores the light shades first, then the base accent and dark shades.
                int offset=night ? 4 : 16;
                accent=Color.FromArgb(palette[offset],palette[offset+1],palette[offset+2]);
            }
            SetColors(night,accent);
        }
        // Refresh the two open settings pages without discarding in-progress input.
        public static void RefreshPage(Form page,Color oldMuted,Color oldError) {
            page.BackColor=Paper;page.ForeColor=Ink;
            foreach(Control c in page.Controls){
                c.ForeColor=c.ForeColor==oldMuted?Muted:c.ForeColor==oldError?Error:Ink;
                if(c is TextBox)c.BackColor=Surface;
            }
            WindowStyle(page);page.Invalidate(true);
        }
        static Color Mix(Color a,Color b,int percent) {
            int p=100-percent;
            return Color.FromArgb((a.R*p+b.R*percent)/100,(a.G*p+b.G*percent)/100,(a.B*p+b.B*percent)/100);
        }
        public static void SetColors(bool night,Color accent) {
            dark=night;
            Ink=night ? Color.FromArgb(250,250,251) : Color.FromArgb(26,27,30);
            Muted=night ? Color.FromArgb(204,205,210) : Color.FromArgb(76,78,84);
            Paper=night ? Color.FromArgb(32,32,34) : Color.FromArgb(245,246,248);
            Surface=night ? Color.FromArgb(44,44,47) : Color.White;
            Edge=night ? Color.FromArgb(64,64,67) : Color.FromArgb(216,218,222);
            Hover=Mix(Surface,Ink,6);
            Accent=accent;
            while (Math.Abs(Accent.GetBrightness()-Surface.GetBrightness())<.43)
                Accent=Mix(Accent,Ink,15);
            Selected=Mix(Surface,Accent,night ? 18 : 12);
            Error=night ? Color.LightSalmon : Color.Firebrick;
        }
        public static int Px(float units) {return (int)Math.Round(units*scale);}
        public static Rectangle Box(int x,int y,int w,int h) {
            return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));
        }
        public static Font FontAt(float pixels,bool bold) {
            return new Font(bold ? "Segoe UI Variable Text Semibold" : "Segoe UI Variable Text",
                            pixels*scale,FontStyle.Regular,GraphicsUnit.Pixel);
        }
        public static Label Label(Control parent,string text,int x,int y,int width,int height,float size,bool bold) {
            var label=new Label {Text=text,Bounds=Box(x,y,width,height),Font=FontAt(size*96/72,bold),ForeColor=Ink,
                UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            parent.Controls.Add(label);return label;
        }
        public static PanelButton Button(Control parent,string text,int x,int y,int width,int height,string glyph="") {
            var button=new PanelButton(glyph) {Text=text,Bounds=Box(x,y,width,height),Font=FontAt(13,true)};
            parent.Controls.Add(button);return button;
        }
        public static void FormStyle(Form f,string title,int width,int height) {
            f.Text=title;f.Font=FontAt(13,false);f.ForeColor=Ink;f.BackColor=Paper;
            f.AutoScaleMode=AutoScaleMode.None;
            f.FormBorderStyle=FormBorderStyle.FixedDialog;
            f.ClientSize=new Size(Px(width),Px(height));
            f.MaximizeBox=false;f.MinimizeBox=false;f.TopMost=true;f.StartPosition=FormStartPosition.CenterParent;
            f.HandleCreated+=delegate {WindowStyle(f);};
        }
        public static void WindowStyle(Form form) {
            int mode=dark ? 1 : 0,caption=ColorTranslator.ToWin32(Paper),round=2;
            DwmSetWindowAttribute(form.Handle,20,ref mode,sizeof(int));
            DwmSetWindowAttribute(form.Handle,35,ref caption,sizeof(int));
            DwmSetWindowAttribute(form.Handle,33,ref round,sizeof(int));
            if (form.FormBorderStyle==FormBorderStyle.None) {
                // Reserve a one-pixel frame for the native compositor shadow.
                var frame=new Margins {Left=1,Right=1,Top=1,Bottom=1};
                DwmExtendFrameIntoClientArea(form.Handle,ref frame);
            }
        }
        public static GraphicsPath Rounded(RectangleF area,float radius) {
            float d=radius*2;
            var path=new GraphicsPath();
            path.AddArc(area.Left,area.Top,d,d,180,90);
            path.AddArc(area.Right-d,area.Top,d,d,270,90);
            path.AddArc(area.Right-d,area.Bottom-d,d,d,0,90);
            path.AddArc(area.Left,area.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
    }
}
