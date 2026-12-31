using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerMenu {
    static class LoginStart {
        const string Path=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name="PowerMenuRU";
        static readonly string Command="\""+Application.ExecutablePath+"\" --background";
        public static bool Enabled {
            get {
                using (var key=Registry.CurrentUser.OpenSubKey(Path))
                    return key!=null && string.Equals(key.GetValue(Name) as string,Command,StringComparison.OrdinalIgnoreCase);
            }
            set {
                using (var key=Registry.CurrentUser.CreateSubKey(Path)) {
                    if (value) key.SetValue(Name,Command,RegistryValueKind.String);
                    else if (Enabled) key.DeleteValue(Name,false);
                }
                if (Enabled!=value) throw new IOException(L.T("Не удалось изменить автозапуск.","Could not change startup."));
            }
        }
    }
}
