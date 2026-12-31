using System;
using System.IO;
using System.Management;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerMenu {
    // All probes are local and read-only. Missing drivers must not prevent startup.
    sealed class Hardware {
        public static Hardware Current=new Hardware();
        public string Cpu,Board,Gpu;
        public bool Nvidia,Telemetry,Fans,Rgb,Palit,Pump;
        public bool BoardRgb,OpenRgb,ExternalFans;
        public string OpenName="OpenRGB";
        public void Configure(Options c){
            ChooseRgb(c.RgbDevice);OpenRgb=c.Links.UseRgb;ExternalFans=c.Links.UseFan;
            if(OpenRgb){Rgb=true;OpenName=c.Links.RgbName;}
        }
        public string RgbId="";
        public void ChooseRgb(string id) {
            RgbId=id??"";Rgb=RgbId.Length>0 || BoardRgb;
        }
        public bool AnyLight {get {return Rgb || Palit;}}
        static string Read(string query,string column) {
            try {
                using(var search=new ManagementObjectSearcher(query))
                using(var list=search.Get()) {
                    foreach(ManagementObject row in list) using(row) {
                        var s=Convert.ToString(row[column]).Trim();
                        if(s.Length>0) return s;
                    }
                }
            } catch(Exception) {}
            return "";
        }
        public static Hardware Detect() {
            var h=new Hardware();
            try {
                string cpu=Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","") as string;
                if(!String.IsNullOrWhiteSpace(cpu)) h.Cpu=cpu.Trim();
                string board=Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS","BaseBoardProduct","") as string;
                if(!String.IsNullOrWhiteSpace(board)) h.Board=board.Trim();
            } catch(Exception) {}
            bool palit=false, nv=false;
            try {
                using(var q=new ManagementObjectSearcher("SELECT Name,PNPDeviceID FROM Win32_VideoController"))
                using(var list=q.Get()) {
                    var names=new System.Collections.Generic.List<string>();
                    foreach(ManagementObject item in list) using(item) {
                        string id=Convert.ToString(item["PNPDeviceID"]).ToUpperInvariant();
                        string name=Convert.ToString(item["Name"]);
                        if(name!="") names.Add(name);
                        nv|=id.StartsWith(@"PCI\VEN_10DE&");
                        palit|=id.StartsWith(@"PCI\VEN_10DE&DEV_2D04&SUBSYS_F3301569&");
                    }
                    if(names.Count!=0) h.Gpu=String.Join(" · ",names);
                }
            } catch(Exception) {}
            if(nv && Environment.Is64BitProcess) {
                try {NvidiaTurbo.Access(null);h.Nvidia=true;} catch(Exception) {}
                h.Telemetry=LoadMeter.Supported();
            }
            if(palit) try {
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Palit\THPanel\10DE2D041569F330\0")) {
                    if(key!=null && key.GetValue("LedCtrlMode") is string && key.GetValue("UserMode1LedCtrlMode") is string)
                        h.Palit=PalitLighting.Supported();
                }
            } catch(Exception) {}
            try {
                if(string.Equals(h.Board,"B850M EAGLE WIFI6E ICE",StringComparison.OrdinalIgnoreCase)) {
                    GccFans.Validate();h.Fans=GccFans.Read()>=0;
                }
            } catch(Exception) {}
            try {
                using(var devices=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Lighting\Devices")) {
                    int count=0;
                    if(devices!=null) foreach(string id in devices.GetSubKeyNames())
                        if(id.StartsWith("HID#VID_048D&PID_5711&MI_00#",StringComparison.OrdinalIgnoreCase)) count++;
                    if(count==1) h.Rgb=Read("SELECT DeviceID FROM Win32_PnPEntity WHERE Present=True AND DeviceID LIKE '%VID[_]048D&PID[_]5711%'","DeviceID")!="";
                }
            } catch(Exception) {}
            try {PumpDisplay.Send(null);h.Pump=true;} catch(Exception) {}
            h.BoardRgb=h.Rgb;return h;
        }
        public void Show(Form parent,Options options,bool first,Action changeKey) {
            using(var f=new Form()) {
                UI.FormStyle(f,L.T("PowerMenu Universal v7.1 · Совместимость","PowerMenu Universal v7.1 · Compatibility"),454,changeKey==null?473:536);
                UI.Label(f,first?L.T("Шаг 1 из 2 · PowerMenu","Step 1 of 2 · PowerMenu"):L.T("Устройства и возможности","Devices and features"),20,10,419,40,15,true);
                UI.Label(f,L.T("Процессор    ","CPU    ")+(Cpu??L.T("Не определён","Unknown")),20,55,416,28,9.5f,false);
                UI.Label(f,L.T("Плата    ","Board    ")+(Board??L.T("Не определена","Unknown")),20,85,416,28,9.5f,false);
                var gpu=UI.Label(f,Gpu??L.T("Не определена","Unknown"),20,114,416,48,9.5f,false);
                gpu.ForeColor=UI.Muted;
                string[] titles={L.T("Турбо · профиль NVIDIA","Turbo · NVIDIA profile"),L.T("Датчики NVIDIA","NVIDIA sensors"),L.T("Устройство RGB","RGB device"),L.T("Подсветка Palit","Palit lighting"),L.T("Экран ID-COOLING","ID-COOLING display"),ExternalFans?"Fan Control":L.T("Вентиляторы GCC","GCC fans")};
                bool[] supported={Nvidia,Telemetry,Rgb,Palit,Pump,Fans || ExternalFans};
                for(int i=0;i<titles.Length;i++) {
                    int y=167+i*30;
                    UI.Label(f,titles[i],20,y,240,28,10,false);
                    var label=UI.Label(f,!supported[i]?L.T("Недоступно","Unavailable"):(i==2 && OpenRgb || i==5 && ExternalFans)?L.T("Настроено","Configured"):i==2 && !OpenRgb && !LightingControl.Installed?L.T("Нужен модуль","Module required"):L.T("Доступно","Available"),265,y,165,28,10,true);
                    label.TextAlign=System.Drawing.ContentAlignment.MiddleRight;
                    label.ForeColor=supported[i]?UI.Accent:UI.Muted;
                }
                var hint=UI.Label(f,L.T("Схемы питания и таймеры работают отдельно. Поддерживаемые функции можно включить в настройках.","Power plans and timers work independently. Enable supported features in Settings."),20,354,414,60,9,false);
                hint.ForeColor=UI.Muted;
                var start=new CheckBox {Text=L.T("Запускать при входе в Windows","Start when I sign in to Windows"),Bounds=UI.Box(20,422,411,34),ForeColor=UI.Ink,Checked=LoginStart.Enabled};
                f.Controls.Add(start);
                var key=UI.Button(f,L.T("Клавиша · ","Key · ")+options.Shortcut,18,472,270,44);
                key.Click+=delegate {changeKey();key.Text=L.T("Клавиша · ","Key · ")+options.Shortcut;key.Invalidate();};
                var done=UI.Button(f,first?L.T("Далее","Next"):L.T("Готово","Done"),296,472,140,44);
                if(changeKey==null) {
                    start.Visible=key.Visible=false;
                    done.Top=UI.Px(415);
                }
                done.Click+=delegate {
                    try {if(changeKey!=null && start.Checked!=LoginStart.Enabled) LoginStart.Enabled=start.Checked;f.Close();}
                    catch(Exception ex) {MessageBox.Show(f,ex.Message,L.T("Автозапуск","Startup"));}
                };
                f.AcceptButton=done;
                f.KeyPreview=true;
                f.KeyDown+=delegate(object sender,KeyEventArgs e) {if(e.KeyCode==Keys.Escape) f.Close();};
                f.ShowDialog(parent);
            }
        }
    }
}
