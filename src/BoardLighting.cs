using System;
using System.IO;
using Microsoft.Win32;

namespace PowerMenu {
    // Record ownership before enabling Windows, so a later launch can undo a crash.
    static class BoardLighting {
        const string Devices=@"Software\Microsoft\Lighting\Devices";
        const string Prefix="HID#VID_048D&PID_5711&MI_00#";
        const string Flag="AmbientLightingEnabled";
        const string App=@"Software\PowerMenuRU";
        const string Pending="TemporaryGigabyteLighting";
        public static void Acquire() {
            using(var devices=Registry.CurrentUser.OpenSubKey(Devices)) {
                if(devices==null) return;
                string id=null;
                foreach(string item in devices.GetSubKeyNames()) {
                    if(!item.StartsWith(Prefix,StringComparison.OrdinalIgnoreCase)) continue;
                    if(id!=null) throw new IOException(L.T("Найдено несколько контроллеров GIGABYTE.","Multiple GIGABYTE controllers found."));
                    id=item;
                }
                if(id==null) return;
                using(var device=devices.OpenSubKey(id,true)) {
                    if(device==null || !object.Equals(device.GetValue(Flag),0)) return;
                    using(var app=Registry.CurrentUser.CreateSubKey(App)) {
                        app.SetValue(Pending,id);
                        app.Flush();
                    }
                    device.SetValue(Flag,1,RegistryValueKind.DWord);
                }
            }
        }
        public static void Restore() {
            using(var app=Registry.CurrentUser.OpenSubKey(App,true)) {
                if(app==null) return;
                var id=app.GetValue(Pending) as string;
                if(id==null) return;
                if(!id.StartsWith(Prefix,StringComparison.OrdinalIgnoreCase) || id.IndexOfAny(new[]{'\\','/'})>=0)
                    throw new IOException(L.T("Неверный идентификатор GIGABYTE.","Invalid GIGABYTE identifier."));
                using(var device=Registry.CurrentUser.OpenSubKey(Devices+"\\"+id,true)) {
                    if(device==null) throw new IOException(L.T("Нет контроллера GIGABYTE.","No GIGABYTE controller."));
                    if(object.Equals(device.GetValue(Flag),1)) device.SetValue(Flag,0,RegistryValueKind.DWord);
                }
                app.DeleteValue(Pending,false);
            }
        }
    }
}
