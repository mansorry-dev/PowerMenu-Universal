using System;
using System.Runtime.InteropServices;
namespace PowerMenu {
    sealed class InputActivity {
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size,Time; }
        [StructLayout(LayoutKind.Sequential)] struct Pad {
            public uint Packet;
            public ushort Buttons;
            public byte Left,Right;
            public short LX,LY,RX,RY;
        }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint player,out Pad pad);
        [StructLayout(LayoutKind.Sequential)] struct Stroke {public ushort Key,Unicode,Flags; public byte Index,Code;}
        [DllImport("xinput1_4.dll")] static extern uint XInputGetKeystroke(uint player,uint reserved,out Stroke stroke);
        uint previous;
        public uint Stamp {get{return previous;}}
        bool initialized,noPads;
        double lastPad;
        public double Idle;
        public bool Changed;
        public static bool Engaged(int buttons,int trigger,int lx,int ly,int rx,int ry) {
            return buttons!=0 || trigger>30 || (long)lx*lx+(long)ly*ly>7849L*7849 || (long)rx*rx+(long)ry*ry>8689L*8689;
        }
        public bool Poll(double now) {
            LastInput input=new LastInput{Size=8};
            if(!GetLastInputInfo(ref input))return false;
            Changed=initialized && previous!=input.Time;
            previous=input.Time;initialized=true;
            Idle=unchecked((uint)Environment.TickCount-input.Time)/1000.0;
            if(!noPads)try {
                Stroke stroke;
                if(XInputGetKeystroke(255,0,out stroke)==0){lastPad=now;Changed=true;}
                for(uint i=0;i<4;i++) {
                    Pad p;
                    if(XInputGetState(i,out p)!=0)continue;
                    bool active=Engaged(p.Buttons,Math.Max(p.Left,p.Right),p.LX,p.LY,p.RX,p.RY);
                    if(active){lastPad=now;Changed=true;}
                }
            }catch(DllNotFoundException){noPads=true;}catch(EntryPointNotFoundException){noPads=true;}
            Idle=Math.Min(Idle,now-lastPad);
            return true;
        }
    }
}
