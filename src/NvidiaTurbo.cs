using System;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace PowerMenu {
    // NVDRS_SETTING_V1, pack 4, two 4100-byte unions. NVIDIA NvApiDriverSettings.h.
    static class NvidiaTurbo {
        const int Size=12320, Id=0x1057eb71, Current=8220;
        const string Key=@"Software\PowerMenuRU", Saved="TurboNvidiaPower";
        [DllImport(@"C:\Windows\System32\nvapi64.dll",EntryPoint="nvapi_QueryInterface")]
        static extern IntPtr Query(uint id);
        delegate int Simple();
        delegate int Start(out IntPtr s);
        delegate int One(IntPtr s);
        delegate int Profile(IntPtr s,out IntPtr profile);
        delegate int Get(IntPtr s,IntPtr p,int id,[In,Out]byte[] b);
        delegate int Set(IntPtr s,IntPtr p,[In]byte[] b);
        delegate int Reset(IntPtr s,IntPtr p,int id);
        static T Api<T>(uint id) {
            var ptr=Query(id);
            if(ptr==IntPtr.Zero) throw new IOException(L.T("Недоступен NVAPI.","NVAPI unavailable."));
            return (T)(object)Marshal.GetDelegateForFunctionPointer(ptr,typeof(T));
        }
        static void Check(int result) {
            if(result!=0) throw new IOException("NVAPI "+result);
        }
        static byte[] Packet() {
            byte[] b=new byte[Size];
            BitConverter.GetBytes(65536+Size).CopyTo(b,0);
            BitConverter.GetBytes(Id).CopyTo(b,4100);
            return b;
        }
        public static int Access(int? target) {
            Check(Api<Simple>(0x0150e828)());
            IntPtr s=IntPtr.Zero,p;
            try {
                Check(Api<Start>(0x0694d52e)(out s));
                Check(Api<One>(0x375dbd6b)(s));
                Check(Api<Profile>(0xda8466a0)(s,out p));
                var b=Packet();
                if(target.HasValue) {
                    if(target.Value==-1) Check(Api<Reset>(0x53f0381e)(s,p,Id));
                    else {
                        BitConverter.GetBytes(target.Value).CopyTo(b,Current);
                        Check(Api<Set>(0x577dd202)(s,p,b));
                    }
                    Check(Api<One>(0xfcbc7e14)(s));
                    b=Packet();
                }
                int code=Api<Get>(0x73bf8338)(s,p,Id,b);
                if(code==-160) return -1;
                Check(code);
                int value=BitConverter.ToInt32(b,Current);
                if(value<0 || value>5 || BitConverter.ToInt32(b,4104)!=0) throw new IOException(L.T("Неизвестный режим NVIDIA.","Unknown NVIDIA mode."));
                return BitConverter.ToInt32(b,4112)==1 ? -1 : value;
            } finally {
                if(s!=IntPtr.Zero) Api<One>(0xdad9cff8)(s);
                Api<Simple>(0xd22bdd7e)();
            }
        }
        public static string Apply(bool enable) {
            try {
                using(var k=Registry.CurrentUser.CreateSubKey(Key)) {
                    object old=k.GetValue(Saved);
                    if(!enable && old==null) return null;
                    int current=Access(null);
                    if(enable) {
                        if(current==1) return null;
                        k.SetValue(Saved,current);k.Flush();
                        Access(1);
                        if(Access(null)!=1) throw new IOException(L.T("Не включён максимум.","Maximum performance not enabled."));
                    } else {
                        int value=(int)old;
                        if(value< -1 || value>5) throw new IOException(L.T("Проверьте копию настройки.","Check the settings backup."));
                        if(current==1) {
                            Access(value);
                            if(Access(null)!=value) throw new IOException(L.T("Проверьте режим питания NVIDIA.","Check NVIDIA power mode."));
                        }
                        k.DeleteValue(Saved,false);
                    }
                }
                return null;
            } catch(Exception e) {return "NVIDIA: "+e.Message;}
        }
    }
}
