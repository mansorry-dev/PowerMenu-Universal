using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Serialization;

namespace PowerMenu {
    public sealed class CustomProfile {
        public Guid Plan=Guid.NewGuid();
        public string Name=L.T("Основной","Default");
        public int Brightness=100,ColorRgb=-1;
        public int Screen=10,Sleep=45,Minimum=0,Maximum=100,Energy=50,Boost=1,Fan=1;
        public bool LightsOff,PumpOff,Gpu;
        // null inherits the combined RGB switch saved by older versions.
        public int? BoardLight,CardLight;
        public int DisplayLevel=-1;
        public CustomProfile Copy(){return (CustomProfile)MemberwiseClone();}
        public int Light(bool board){return (board?BoardLight:CardLight)??(LightsOff?-1:0);}
        public bool Valid() {
            return !String.IsNullOrWhiteSpace(Name) && Name.Length<=24 && !Name.Any(Char.IsControl) &&
                Brightness>=0 && Brightness<=100 && ColorRgb>=-1 && ColorRgb<=0xffffff && Math.Abs((long)Light(true))<=1 && Math.Abs((long)Light(false))<=1 &&
                DisplayLevel>=-1 && DisplayLevel<=100 && Screen>=0 && Screen<=10080 && Sleep>=0 && Sleep<=10080 &&
                Minimum>=0 && Minimum<=Maximum && Maximum>=1 && Maximum<=100 &&
                Energy>=0 && Energy<=100 && Boost>=0 && Boost<=2 && Fan>=0 && Fan<=2;
        }
    }
    public sealed partial class Options {
        [XmlIgnore] internal EnergyHistory History;
        // Keep the original three arrays intact for v1 rollback.
        public CustomProfile Custom;
        public int Mode(Guid plan) {return plan==Custom.Plan ? Power.UserMode : Array.IndexOf(Plans,plan);}
        public int ScreenAt(int i) {return i==Power.UserMode ? Custom.Screen : Screen[i];}
        public int SleepAt(int i) {return i==Power.UserMode ? Custom.Sleep : Sleep[i];}
        public bool GpuAt(int i) {return i==Power.UserMode ? Custom.Gpu : i==0 && TurboGpu;}
        public int[] Screen = {30, 10, 1};
        public int[] Sleep = {0, 45, 0};
        public int RgbAt(int mode,bool board){
            return mode==Power.UserMode?Custom.Light(board):mode==2 && EcoLightsOff?-1:0;
        }
        public int DisplayAt(int mode){
            if(mode==Power.UserMode)return Custom.PumpOff?-2:Custom.DisplayLevel;
            return mode==2 && EcoPumpScreenOff?-2:-1;
        }
        public bool EcoLightsOff;
        public bool EcoPumpScreenOff;
        public bool SyncGccFans;
        public DeviceLinks Links=new DeviceLinks();
        public bool TurboGpu=true, TurboLaunchers=true, TurboReturn=false;
        [XmlElement("WatchCodex")] public bool MonitorApps;
        public string Monitored=null;
        public string Language="",Theme="",RgbDevice="";
        public decimal EcoRate=8.90m;
        public int EcoPcWatts;
        public int OtherWatts=60;
        [XmlElement("OfferFortnite")] public bool OfferApps=true; // Preserve v1/v2 preference.
        [XmlIgnore] public bool FirstRun;
        public Guid[] Plans = {Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()};
        public Binding Shortcut = new Binding { Key = 121, Modifiers = 3 };
        static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PowerMenuRU");
        static readonly string FileName = Path.Combine(Folder, "settings.xml");
        public static Options Load() {
            if (!File.Exists(FileName)) {
                var initial=new Options {Custom=new CustomProfile(),FirstRun=true,TurboGpu=false,TurboLaunchers=false,Monitored="",OfferApps=false};
                initial.Save();return initial;
            }
            Options c;
            using (var f = File.OpenRead(FileName)) c = (Options)new XmlSerializer(typeof(Options)).Deserialize(f);
            if (c.Screen == null || c.Sleep == null || c.Plans == null || c.Shortcut == null ||
                c.Screen.Length != 3 || c.Sleep.Length != 3 || c.Plans.Length != 3 ||
                c.Plans.Distinct().Count() != 3 || c.Plans.Any(g => g == Guid.Empty || Power.Templates.Contains(g)) ||
                c.Screen.Concat(c.Sleep).Any(n => n < 0 || n > 10080) || !c.Shortcut.Valid)
                throw new InvalidDataException(L.T("Некорректные настройки в ","Invalid settings in ") + FileName);
            if(c.EcoRate<0 || c.EcoRate>9999.99m || c.EcoPcWatts<0 || c.EcoPcWatts>9999 || c.OtherWatts<0 || c.OtherWatts>9999)
                throw new InvalidDataException(L.T("Проверьте тариф и мощность ПК в мониторинге ПК.","Check the rate and power in PC monitor."));
            if(c.Custom==null) {c.Custom=new CustomProfile();c.Save();}
            // Earlier versions always protected these processes. Preserve the user's exclusions.
            if(c.Monitored==null){
                c.Monitored=c.MonitorApps?"Happ;xray;Codex":"";
                var previous=AppNames.Parse(c.Protected).Select(n=>n.Split('\\','/').Last());
                c.Protected=string.Join(";",previous.Concat(new[]{"Happ","xray","Codex","ChatGPT","micmute","AutoHotkey","AutoHotkey64"}).Distinct(StringComparer.OrdinalIgnoreCase));
            }
            if(c.Links==null)c.Links=new DeviceLinks();
            c.ValidateExtra();
            if(!c.Custom.Valid() || c.Custom.Plan==Guid.Empty || c.Plans.Contains(c.Custom.Plan) || Power.Templates.Contains(c.Custom.Plan))
                throw new InvalidDataException(L.T("Проверьте параметры пользовательского режима.","Check your custom profile settings."));
            return c;
        }
        public void Save() {
            Directory.CreateDirectory(Folder);
            string temp = Path.Combine(Folder, Path.GetRandomFileName());
            try {
                using (var f = File.Create(temp)) new XmlSerializer(typeof(Options)).Serialize(f, this);
                if (!File.Exists(FileName)) File.Move(temp, FileName);
                else for(int attempt=0;;attempt++) {
                    try {File.Replace(temp,FileName,null);break;}
                    catch(IOException e) {
                        int code=e.HResult & 0xffff;
                        if(attempt>=3 || (code!=32 && code!=33 && code!=1175) || !File.Exists(temp)) throw;
                        System.Threading.Thread.Sleep(60*(attempt+1));
                    }
                }
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    static class Power {
        static Power() {} // Localized fields initialize after the language preference is read.
        public const int UserMode=3;
        public static string[] Titles {get{return new[]{L.T("Турбо","Turbo"), L.T("Обычный","Normal"), L.T("Эко","Eco"), L.T("Пользовательский","Custom")};}}
        public static string[] Descriptions {get{return new[]{L.T("Высокая производительность","High performance"), L.T("Баланс нагрузки и расхода энергии","Balance performance and power"), L.T("Экономия энергии","Save energy"), L.T("Ваши настройки питания","Your power settings")};}}
        public static readonly Guid[] Templates = {
            new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), new Guid("a1841308-3541-4fab-bc81-f71556f20b4a")};
        static readonly Guid Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        static readonly Guid Sleep = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        static readonly Guid Cpu = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        static readonly Guid Wireless = new Guid("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1");
        sealed class Setting {
            public Guid Group, Id;
            public string Name;
            public uint Value;
            public Setting(Guid group, string id, string name, int value) {
                Group = group; Id = new Guid(id); Name = name; Value = (uint)value;
            }
        }
        static IEnumerable<Setting> Settings(int mode, int screen, int sleep,CustomProfile custom) {
            var settings = new List<Setting> {
                new Setting(Video,"3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e",L.T("Экран","Display"),screen * 60),
                new Setting(Sleep,"29f6c1db-86da-48c5-9fdb-f2b67b1f44da",L.T("Сон","Sleep"),sleep * 60),
                new Setting(Sleep,"7bc4a2f9-d8fc-4469-b07b-33eb785aaca0",L.T("Сон после автоматического пробуждения","Unattended sleep timeout"),sleep * 60),
                new Setting(Sleep,"9d7815a6-7ee4-497e-8888-515a05f02364",L.T("Гибернация по таймеру","Hibernate timeout"),0),
                new Setting(Sleep,"94ac6d29-73ce-41a6-809f-6363ba21b47e",L.T("Гибридный сон","Hybrid sleep"),0),
                new Setting(Cpu,"36687f9e-e3a5-4dbf-b1dc-15eb381c6863",L.T("Предпочтение энергосбережения процессора","CPU energy preference"),mode==UserMode?custom.Energy:new [] {0,50,90}[mode])
            };
            if(mode==UserMode) {
                settings.Add(new Setting(Cpu,"893dee8e-2bef-41e0-89c6-b55d0929964c",L.T("Минимум ЦП","Minimum CPU"),custom.Minimum));
                settings.Add(new Setting(Cpu,"bc5038f7-23e0-4960-96da-33abaf5935ec",L.T("Максимум ЦП","Maximum CPU"),custom.Maximum));
                settings.Add(new Setting(Cpu,"be337238-0d82-4146-a960-4f3749d470c7",L.T("Ускорение процессора","CPU boost"),custom.Boost));
            }
            if(mode==0) {
                settings.Add(new Setting(Cpu,"893dee8e-2bef-41e0-89c6-b55d0929964c",L.T("Минимум ЦП","Minimum CPU"),0));
                settings.Add(new Setting(Cpu,"bc5038f7-23e0-4960-96da-33abaf5935ec",L.T("Максимум ЦП","Maximum CPU"),100));
                settings.Add(new Setting(Cpu,"be337238-0d82-4146-a960-4f3749d470c7",L.T("Ускорение процессора","CPU boost"),2));
                settings.Add(new Setting(Cpu,"0cc5b647-c1df-4637-891a-dec35c318583",L.T("Доступность ядер","Core availability"),100));
                settings.Add(new Setting(new Guid("501a4d13-42af-4429-9fd1-a8218c268e20"),"ee12f906-d277-404b-b6da-e5fa1a576df5",L.T("Экономия PCI Express","PCI Express savings"),0));
            }
            if (mode == 2) {
                // Limit boost during background builds while keeping the wireless link responsive.
                settings.Add(new Setting(Cpu,"893dee8e-2bef-41e0-89c6-b55d0929964c",L.T("Минимум ЦП","Minimum CPU"),0));
                settings.Add(new Setting(Cpu,"bc5038f7-23e0-4960-96da-33abaf5935ec",L.T("Максимум ЦП","Maximum CPU"),100));
                settings.Add(new Setting(new Guid("501a4d13-42af-4429-9fd1-a8218c268e20"),"ee12f906-d277-404b-b6da-e5fa1a576df5",L.T("Экономия PCI Express","PCI Express savings"),2));
                settings.Add(new Setting(Cpu,"be337238-0d82-4146-a960-4f3749d470c7",L.T("Ускорение процессора","CPU boost"),0));
                settings.Add(new Setting(Wireless,"12bbebe6-58d6-4636-95bb-3217ef867c1a",L.T("Энергосбережение Wi-Fi","Wi-Fi power saving"),0));
            }
            return settings;
        }
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr result);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr ptr);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr group, IntPtr setting, byte[] buf, ref uint size);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        static void Check(uint error, string what) {
            if (error != 0) throw new IOException(what + " (" + error + "): " + new Win32Exception((int)error).Message);
        }
        public static Guid Active() {
            IntPtr p; Check(PowerGetActiveScheme(IntPtr.Zero, out p), L.T("Чтение активной схемы","Read active plan"));
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); }
        }
        public static void Activate(Guid plan) {
            Check(PowerSetActiveScheme(IntPtr.Zero,ref plan),L.T("Смена схемы Windows","Change Windows plan"));
            if(Active()!=plan)throw new IOException(L.T("Схема не изменилась.","Power plan did not change."));
        }
        public static string Name(Guid plan) {
            uint size = 0;
            uint err = PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, null, ref size);
            if (err == 2 || err == 1168) return null;
            if (err != 234) Check(err, L.T("Чтение названия схемы","Read plan name"));
            var bytes = new byte[size];
            Check(PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, bytes, ref size), L.T("Название схемы","Plan name"));
            return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
        }
        static uint? Read(Guid plan, Setting s, bool dc) {
            uint value;
            uint result=dc ? PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref s.Group, ref s.Id, out value)
                     : PowerReadACValueIndex(IntPtr.Zero, ref plan, ref s.Group, ref s.Id, out value);
            if((result==2 || result==1168 || result==50) && s.Name!=L.T("Экран","Display") && s.Name!=L.T("Сон","Sleep")) return null;
            Check(result,s.Name + (dc ? L.T(" · батарея"," · battery") : L.T(" · сеть"," · AC")));
            return value;
        }
        static void Write(Guid plan, Setting s, bool dc, uint value) {
            Check(dc ? PowerWriteDCValueIndex(IntPtr.Zero, ref plan, ref s.Group, ref s.Id, value)
                     : PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref s.Group, ref s.Id, value), s.Name + (dc ? L.T(" · батарея"," · battery") : L.T(" · сеть"," · AC")));
        }
        static void Cfg(string args) {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), args);
            info.UseShellExecute = false; info.CreateNoWindow = true;
            using (var p = Process.Start(info)) {
                p.WaitForExit(); if (p.ExitCode != 0) throw new IOException("powercfg " + args + L.T(" (код ","  (code ") + p.ExitCode + ")");
            }
        }
        public static string Difference(Guid plan, int mode, int screen, int sleep,CustomProfile custom=null) {
            foreach (var s in Settings(mode,screen,sleep,custom))
                foreach (bool dc in new [] { false, true }) {
                    uint? value=Read(plan,s,dc);
                    if (value.HasValue && value.Value!=s.Value) return s.Name + (dc ? L.T(" · батарея"," · battery") : L.T(" · сеть"," · AC"));
                }
            return null;
        }
        public static string Apply(Options c, int i, int screen, int sleep) {
            var skipped=new HashSet<string>();
            Guid old = Active(), plan = i==UserMode?c.Custom.Plan:c.Plans[i];
            var undo = new Stack<Action>();
            bool activated = false;
            try {
                if (Name(plan) == null) {
                    // Balanced-derived plans are also allowed on Modern Standby devices.
                    Guid source=Name(Templates[1])!=null ? Templates[1] : old;
                    Cfg("/duplicatescheme " + source + " " + plan);
                    undo.Push(delegate { Cfg("/delete " + plan); });
                    Cfg("/changename " + plan + L.T(" \"Меню питания — "," \"Power menu — ") + Titles[i] + "\"");
                }
                foreach (var s in Settings(i,screen,sleep,c.Custom)) {
                    foreach (bool dc in new [] {false,true}) {
                        uint? prior=Read(plan,s,dc);
                        if(!prior.HasValue) {skipped.Add(s.Name);continue;}
                        uint before=prior.Value;
                        if (before == s.Value) continue;
                        Write(plan,s,dc,s.Value);
                        undo.Push(delegate { Write(plan,s,dc,before); });
                    }
                }
                Check(PowerSetActiveScheme(IntPtr.Zero, ref plan), L.T("Активация схемы","Activate plan"));
                activated = true;
                if (Active() != plan) throw new IOException(L.T("Windows оставила активной другую схему.","Windows kept another plan active."));
                var diff = Difference(plan,i,screen,sleep,c.Custom);
                if (diff != null) throw new IOException(L.T("Windows вернула другое значение: ","Windows returned a different value: ") + diff);
                return string.Join(", ",skipped);
            } catch (Exception ex) {
                var errors = new List<string>();
                if (activated && old != plan) {
                    try { Check(PowerSetActiveScheme(IntPtr.Zero, ref old), L.T("Возврат схемы","Restore plan")); } catch (Exception e) { errors.Add(e.Message); }
                }
                while (undo.Count != 0) {
                    try { undo.Pop()(); } catch (Exception e) { errors.Add(e.Message); }
                }
                if (old == plan) {
                    try { Check(PowerSetActiveScheme(IntPtr.Zero, ref old), L.T("Возврат параметров","Restore settings")); } catch (Exception e) { errors.Add(e.Message); }
                }
                throw new IOException(ex.Message + (errors.Count == 0 ? "" : L.T("\nОшибки восстановления: ","\nRestore errors: ") + string.Join(", ", errors)),ex);
            }
        }
        public static string Minutes(int n) { return n == 0 ? L.T("никогда","never") : n + L.T(" мин"," min"); }
    }
}
