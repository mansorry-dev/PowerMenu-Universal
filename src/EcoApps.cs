using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace PowerMenu {
    // Only normal visible windows. Never stop services or terminate processes.
    sealed class EcoApps : Form {
        delegate bool Visitor(IntPtr window,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visitor callback,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,int flag);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int size);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int value,int size);
        static readonly string[] Protected={"vpn","v2ray","wireguard",
            "sing-box","tailscale","outline","nekoray","nekobox","clash","hiddify","amnezia","warp","adguard",
            "powermenu","autohotkey","micmute","thpanel","thundermaster","id-cooling","gigabyte","nvidia overlay",
            "applicationframehost","shellexperiencehost","startmenuexperiencehost","textinputhost","systemsettings",
            "searchhost","micaforeveryone","securityhealth","windowsdefender","lockapp"};
        internal static bool Excluded(string name,string path) {
            if(string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path))return true;
            if(path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\",StringComparison.OrdinalIgnoreCase))return true;
            string lower=name.ToLowerInvariant();
            return lower=="explorer" || lower=="gcc" || lower=="dwm" || lower=="taskmgr" ||
                Protected.Any(x=>lower.Contains(x) || path.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
        }
        internal sealed class Window {
            public IntPtr Handle;
            public int Pid;
            public long Created;
            public string Name,Title;
            public override string ToString(){return Name+"   ·   "+Title;}
        }
        static readonly int self=Process.GetCurrentProcess().Id;
        static readonly int session=Process.GetCurrentProcess().SessionId;
        static Window Inspect(IntPtr handle) {
            try {
                int pid,cloaked;
                if(!IsWindowVisible(handle) || !IsWindowEnabled(handle) || GetWindow(handle,4)!=IntPtr.Zero ||
                   (GetWindowLong(handle,-20)&0x80)!=0 || DwmGetWindowAttribute(handle,14,out cloaked,4)!=0 || cloaked!=0) return null;
                GetWindowThreadProcessId(handle,out pid);
                if(pid==self)return null;
                using(var p=Process.GetProcessById(pid)) {
                    if(p.SessionId!=session || Excluded(p.ProcessName,p.MainModule.FileName))return null;
                    var title=new StringBuilder(512);
                    if(GetWindowText(handle,title,title.Capacity)==0)return null;
                    return new Window {Handle=handle,Pid=pid,Created=p.StartTime.Ticks,Name=p.ProcessName,Title=title.ToString()};
                }
            }catch(Exception){return null;}
        }
        internal static Window[] Candidates() {
            var windows=new List<Window>();
            EnumWindows(delegate(IntPtr h,IntPtr unused) {
                Window item=Inspect(h);if(item!=null)windows.Add(item);
                return true;
            },IntPtr.Zero);
            return windows.OrderBy(x=>x.Name).ToArray();
        }
        internal static bool Request(Window item) {
            var current=Inspect(item.Handle);
            return current!=null && current.Pid==item.Pid && current.Created==item.Created &&
                current.Name==item.Name && current.Title==item.Title && PostMessage(item.Handle,0x10,IntPtr.Zero,IntPtr.Zero);
        }
        readonly CheckedListBox list;
        internal EcoApps(Window[] items) {
            UI.FormStyle(this,L.T("Эко","Eco"),510,414);
            UI.Label(this,L.T("Какие окна закрыть?","Which windows should close?"),20,12,470,36,16,true);
            UI.Label(this,L.T("Защищённые приложения скрыты. Остальные могут попросить сохранить документы или свернуться в трей.","Protected apps are hidden. Other apps may ask you to save your work or minimize to the tray."),21,51,468,49,10,false).ForeColor=UI.Muted;
            list=new CheckedListBox {Bounds=UI.Box(22,107,466,191),BackColor=UI.Surface,ForeColor=UI.Ink,
                CheckOnClick=true,IntegralHeight=false,HorizontalScrollbar=true,BorderStyle=BorderStyle.FixedSingle,
                AccessibleName=L.T("Окна для закрытия","Windows to close")};
            list.Items.AddRange(items);Controls.Add(list);
            var all=UI.Button(this,L.T("Выбрать все","Select all"),18,303,150,35);
            var none=UI.Button(this,L.T("Снять выбор","Clear selection"),172,303,146,35);
            var skip=UI.Button(this,L.T("Оставить открытыми","Keep open"),20,353,216,42);
            skip.DialogResult=DialogResult.Cancel;CancelButton=skip;
            var close=UI.Button(this,L.T("Закрыть выбранные","Close selected"),244,353,246,42);
            close.Enabled=false;close.DialogResult=DialogResult.OK;
            all.Click+=delegate {for(int i=0;i<items.Length;i++)list.SetItemChecked(i,true);};
            none.Click+=delegate {for(int i=0;i<items.Length;i++)list.SetItemChecked(i,false);};
            list.ItemCheck+=delegate(object sender,ItemCheckEventArgs e) {
                int count=list.CheckedItems.Count+(e.NewValue==CheckState.Checked?1:0)-(e.CurrentValue==CheckState.Checked?1:0);
                close.Enabled=count>0;
                close.Text=L.T("Закрыть выбранные","Close selected")+(count>0?" ("+count+")":"");close.Invalidate();
            };
        }
        public static void Offer(Form owner,string extra="") {
            var protectedNames=AppNames.Parse(extra);
            var items=Candidates().Where(w=>!protectedNames.Contains(w.Name,StringComparer.OrdinalIgnoreCase)).ToArray();
            if(items.Length==0)return;
            using(var f=new EcoApps(items)) {
                if(f.ShowDialog(owner)!=DialogResult.OK)return;
                int failed=f.list.CheckedItems.Cast<Window>().Count(item=>!Request(item));
                if(failed>0)MessageBox.Show(owner,L.T("Не удалось передать запрос для ","Could not send the request to ")+failed+L.T(" окон. Возможно, они уже закрыты или изменились."," windows. They may have closed or changed."),L.T("Эко","Eco"));
            }
        }
    }
}
