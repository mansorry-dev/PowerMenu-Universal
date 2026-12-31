using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace PowerMenu {
    // Only the launchers' own processes are eligible. No tray enumeration or process termination.
    static class LauncherPriority {
        static readonly string[] Names={"EpicGamesLauncher","EpicWebHelper","steamwebhelper"};
        const string Key=@"Software\PowerMenuRU\TurboPriority";
        static readonly int Session=Process.GetCurrentProcess().SessionId;
        public static bool Eligible(string name) {
            return Array.Exists(Names,n=>String.Equals(n,name,StringComparison.OrdinalIgnoreCase));
        }
        public static string Apply(bool turbo) {
            try {
                using(var k=Registry.CurrentUser.CreateSubKey(Key)) {
                    foreach(var id in k.GetValueNames()) {
                        int pid;
                        if(!int.TryParse(id,out pid)) continue;
                        try {
                            using(var p=Process.GetProcessById(pid)) {
                                if(Eligible(p.ProcessName) && p.StartTime.ToUniversalTime().Ticks.ToString()==(string)k.GetValue(id)) {
                                    if(turbo) continue;
                                    if(p.PriorityClass==ProcessPriorityClass.BelowNormal) p.PriorityClass=ProcessPriorityClass.Normal;
                                }
                            }
                        } catch(ArgumentException) {} catch(InvalidOperationException) {}
                        k.DeleteValue(id,false);
                    }
                    if(turbo) foreach(var name in Names) foreach(var p in Process.GetProcessesByName(name)) using(p) {
                        try {
                            string id=p.Id.ToString();
                            if(!Eligible(p.ProcessName) || p.SessionId!=Session ||
                               k.GetValue(id)!=null || p.PriorityClass!=ProcessPriorityClass.Normal) continue;
                            k.SetValue(id,p.StartTime.ToUniversalTime().Ticks.ToString());
                            p.PriorityClass=ProcessPriorityClass.BelowNormal;
                        } catch(InvalidOperationException) {}
                    }
                }
                return null;
            } catch(Exception e) {return L.T("Приоритет игровых клиентов: ","Launcher priority: ")+e.Message;}
        }
    }

}
