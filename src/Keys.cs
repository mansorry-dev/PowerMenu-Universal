using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace PowerMenu {
    public class Binding {
        public int Key, Modifiers, Scan;
        public bool Extended;
        [XmlIgnore] public bool Valid { get { return Modifiers >= 0 && Modifiers <= 15 &&
            ((Key > 0 && Key < 255 && Scan == 0) || (Key == 0 && Scan > 0 && Scan <= ushort.MaxValue)); } }
        public override string ToString() {
            string name = Key == 0 ? "Scan " + (Extended ? "E0 " : "") + Scan.ToString("X2") : ((Keys)Key).ToString();
            return ((Modifiers & 2) != 0 ? "Ctrl + " : "") + ((Modifiers & 1) != 0 ? "Alt + " : "") +
                ((Modifiers & 4) != 0 ? "Shift + " : "") + ((Modifiers & 8) != 0 ? "Win + " : "") + name;
        }
        public bool Same(Binding b) { return b != null && Key == b.Key && Scan == b.Scan && Modifiers == b.Modifiers && Extended == b.Extended; }
    }
    static class Keyboard {
        [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterHotKey(IntPtr window, int id, int mods, int vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] static extern short GetKeyState(int key);
        [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [StructLayout(LayoutKind.Sequential)] struct Header { public uint Type,Size; public IntPtr Device,Param; }
        [StructLayout(LayoutKind.Sequential)] struct RawKey { public ushort Scan,Flags,Reserved,Virtual; public uint Message,Extra; }
        [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterRawInputDevices(Device[] d, uint count, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr data,uint command,IntPtr buffer,ref uint size,uint header);
        public static void Register(IntPtr window,int id,Binding b) {
            if (b.Key != 0 && !RegisterHotKey(window,id,b.Modifiers | 0x4000,b.Key)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public static void Raw(IntPtr window, bool enable) {
            var device = new Device {Page=1, Usage=6, Flags=enable ? 0x100u : 1u, Target=enable ? window : IntPtr.Zero};
            if (!RegisterRawInputDevices(new [] {device},1,(uint)Marshal.SizeOf(typeof(Device)))) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public static Binding ScanOnly(IntPtr data, out bool release) {
            release = false;
            uint head = (uint)Marshal.SizeOf(typeof(Header)), size = 0;
            if (GetRawInputData(data,0x10000003,IntPtr.Zero,ref size,head) != 0 || size < head + Marshal.SizeOf(typeof(RawKey))) return null;
            IntPtr p = Marshal.AllocHGlobal((int)size);
            try {
                if (GetRawInputData(data,0x10000003,p,ref size,head) != size || Marshal.ReadInt32(p) != 1) return null;
                var key = (RawKey)Marshal.PtrToStructure(IntPtr.Add(p,(int)head),typeof(RawKey));
                if ((key.Virtual != 0 && key.Virtual != 255) || key.Scan == 0 || key.Scan == 255) return null;
                release = (key.Flags & 1) != 0;
                return new Binding { Scan = key.Scan, Extended = (key.Flags & 2) != 0, Modifiers = Mods() };
            } finally { Marshal.FreeHGlobal(p); }
        }
        public static int Mods() {
            return (Down(18) ? 1 : 0) | (Down(17) ? 2 : 0) | (Down(16) ? 4 : 0) | (Down(91) || Down(92) ? 8 : 0);
        }
        static bool Down(int key) { return GetKeyState(key) < 0; }
        public static bool Modifier(Keys key) {
            return key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin ||
                ((int)key >= 160 && (int)key <= 165);
        }
    }
}
