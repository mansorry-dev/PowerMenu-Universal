using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PowerMenu {
    // Scale a single rendering of the menu so child controls keep their
    // original layout, keyboard focus and native window handles.
    sealed class MenuMotion : Form {
        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
        [DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action,uint param,out bool enabled,uint flags);

        readonly Timer frames=new Timer {Interval=15};
        readonly Stopwatch clock=new Stopwatch();
        readonly Form menu;
        readonly Action hidden;
        Bitmap image;
        Rectangle target;
        double start,progress;
        public bool ClosingMenu { get; private set; }

        public MenuMotion(Form owner,Action onHidden) {
            menu=owner;
            hidden=onHidden;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;
            TopMost=true;
            DoubleBuffered=true;
            ResizeRedraw=true;
            BackColor=UI.Paper;
            HandleCreated+=delegate {UI.WindowStyle(this);};
            frames.Tick+=delegate {Step();};
        }
        protected override bool ShowWithoutActivation {get {return true;}}
        protected override CreateParams CreateParams {
            get {
                var settings=base.CreateParams;
                // Non-activating, click-through tool window.
                settings.ExStyle|=0x08000000 | 0x20 | 0x80;
                return settings;
            }
        }
        bool CaptureMenu() {
            target=menu.Bounds;
            image=new Bitmap(target.Width,target.Height,PixelFormat.Format32bppRgb);
            using (var g=Graphics.FromImage(image)) {
                IntPtr dc=g.GetHdc();
                try {return PrintWindow(menu.Handle,dc,2);}
                finally {g.ReleaseHdc(dc);}
            }
        }
        public void Play(bool closing) {
            if (frames.Enabled && ClosingMenu==closing) return;
            ClosingMenu=closing;
            bool enabled;
            if (!frames.Enabled) {
                progress=closing ? 1 : 0;
                if ((SystemParametersInfo(0x1042,0,out enabled,0) && !enabled) || !CaptureMenu()) {
                    Finish();return;
                }
            }
            start=progress;
            clock.Restart();
            Step();
            if (image==null) return;
            if (!Visible) {Show();Update();}
            menu.Opacity=0;
            frames.Start();
        }
        void Step() {
            double elapsed=clock.Elapsed.TotalMilliseconds;
            progress=start+(ClosingMenu ? -elapsed/165 : elapsed/250);
            if (ClosingMenu ? progress<=0 : progress>=1) {Finish();return;}
            double remaining=1-progress;
            double ease=remaining*remaining*remaining;
            double scale=1-.125*ease;
            int w=(int)Math.Round(target.Width*scale);
            int h=(int)Math.Round(target.Height*scale);
            Bounds=new Rectangle(target.Left+(target.Width-w)/2,
                target.Top+(target.Height-h)/2+(int)(15*ease),w,h);
            Opacity=1-remaining*remaining;
        }
        protected override void OnPaint(PaintEventArgs e) {
            if (image==null) return;
            e.Graphics.InterpolationMode=InterpolationMode.Bilinear;
            e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
            e.Graphics.DrawImage(image,ClientRectangle);
        }
        public void Finish() {
            frames.Stop();
            if (ClosingMenu) hidden();
            else menu.Opacity=1;
            Hide();
            ClosingMenu=false;
            if (image!=null) {image.Dispose();image=null;}
        }
        protected override void Dispose(bool disposing) {
            if (disposing) {
                frames.Dispose();
                if (image!=null) image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
