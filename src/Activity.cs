using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Windows.Media.Control;

namespace PowerMenu {
    // Read-only BITS enumeration for this user's jobs. Unused COM slots preserve ABI order.
    static class Transfers {
        [ComImport,Guid("5CE34C0D-0DC9-4C1F-897C-DAA1B78CEE7C"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Manager {void Skip1();void Skip2();void EnumJobs(uint flags,out Jobs jobs);}
        [ComImport,Guid("1AF4F612-3B71-466F-8F58-7B6F73AC57AD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Jobs {[PreserveSig]int Next(uint count,out Job job,out uint fetched);}
        [ComImport,Guid("37668D37-507E-4160-9316-26306D150B12"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Job {
            void Skip1();void Skip2();void Skip3();void Skip4();void Skip5();void Skip6();void Skip7();void Skip8();
            void GetJobType(out int kind);void Skip10();void Skip11();void GetState(out int state);
        }
        public static bool Active(){
            var m=(Manager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("4991D34B-80A1-4291-83B6-3328366B9097")));
            Jobs e=null;
            try {
                m.EnumJobs(0,out e);
                uint count;Job job;
                while(e.Next(1,out job,out count)==0 && count==1)try {
                    int kind,state;job.GetJobType(out kind);job.GetState(out state);
                    if(kind==0 && (state==1 || state==2))return true;
                }finally{Marshal.ReleaseComObject(job);}
                return false;
            }finally{if(e!=null)Marshal.ReleaseComObject(e);Marshal.ReleaseComObject(m);}
        }
    }

    sealed class Activity : IDisposable {
        GlobalSystemMediaTransportControlsSessionManager media;
        readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
        string folders,folderWarning="";
        long refreshFolders;
        long download;
        public string Warning="";
        public static bool Partial(string path) {
            return Regex.IsMatch(path,@"\.(crdownload|part|partial|opdownload|download|aria2|!qb|fdmdownload|idm|bc!)$",RegexOptions.IgnoreCase);
        }
        public static bool Recent(long now,long last){return last>0 && now-last<=60000;}
        public static bool Playing(GlobalSystemMediaTransportControlsSessionPlaybackStatus state) {
            return state==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        bool Media(){
            if(media==null){
                var op=GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                for(int i=0;i<100 && op.Status==Windows.Foundation.AsyncStatus.Started;i++)Thread.Sleep(10);
                if(op.Status==Windows.Foundation.AsyncStatus.Started){op.Cancel();throw new TimeoutException();}
                media=op.GetResults();
            }
            return media.GetSessions().Any(s=>Playing(s.GetPlaybackInfo().PlaybackStatus));
        }
        public static bool Game(string names){
            foreach(string item in names.Split(';')){
                string name=Regex.Replace(item.Trim(),@"(?i)\.exe$","");
                if(name.Length==0)continue;
                var ps=Process.GetProcessesByName(name);
                foreach(var p in ps)p.Dispose();
                if(ps.Length>0)return true;
            }
            return false;
        }
        static long Now {get{return Stopwatch.GetTimestamp()/(Stopwatch.Frequency/1000);}}
        void Mark(){Interlocked.Exchange(ref download,Now);}
        void Watch(string path,bool client){
            try {
                if(!Directory.Exists(path) || watchers.Any(item=>item.Path.Equals(path,StringComparison.OrdinalIgnoreCase)))return;
                var w=new FileSystemWatcher(path){IncludeSubdirectories=client,NotifyFilter=NotifyFilters.Size|NotifyFilters.LastWrite|NotifyFilters.FileName};
                FileSystemEventHandler onChange=delegate(object s,FileSystemEventArgs e){if(client || Partial(e.Name))Mark();};
                w.Changed+=onChange;w.Created+=onChange;w.Error+=delegate{Mark();folders=null;};
                watchers.Add(w);w.EnableRaisingEvents=true;
                if(!client && new DirectoryInfo(path).EnumerateFiles().Any(x=>Partial(x.Name) && x.LastWriteTimeUtc>DateTime.UtcNow.AddMinutes(-1)))Mark();
            }catch(Exception){Warning+=L.T("Папка загрузок недоступна. ","Downloads folder unavailable. ");}
        }
        void Library(string root){
            Watch(Path.Combine(root,"steamapps","downloading"),true);
            Watch(Path.Combine(root,"steamapps","workshop","downloads"),true);
        }
        void Setup(string extra){
            Dispose();folders=extra;refreshFolders=Now+120000;
            string downloads=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
                "{374DE290-123F-4565-9164-39C4925E467B}",null) as string;
            foreach(string dir in extra.Split(';'))if(dir.Trim()!=""){
                if(!Directory.Exists(dir.Trim()))Warning+=L.T("Папка загрузок недоступна. ","Downloads folder unavailable. ");
                else Watch(dir.Trim(),true);
            }
            Watch(downloads??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),false);
            string steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            if(steam!=null){
                Library(steam);
                string libs=Path.Combine(steam,"steamapps","libraryfolders.vdf");
                if(File.Exists(libs))foreach(Match m in Regex.Matches(File.ReadAllText(libs),"\"path\"\\s*\"([^\"]+)\""))Library(m.Groups[1].Value.Replace(@"\\",@"\"));
            }
            var manifests=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
            if(Directory.Exists(manifests))foreach(string file in Directory.EnumerateFiles(manifests,"*.item")){
                var match=Regex.Match(File.ReadAllText(file),"\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"");
                if(match.Success)Watch(Path.Combine(match.Groups[1].Value.Replace(@"\\",@"\"),".egstore"),true);
            }
            var epic=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Epic Games");
            if(Directory.Exists(epic))foreach(var dir in Directory.EnumerateDirectories(epic))Watch(Path.Combine(dir,".egstore"),true);
        }
        public string Check(string games,string extra){
            Warning="";
            if(folders!=extra || Now>=refreshFolders){
                try {Setup(extra);}catch{Warning+=L.T("Часть папок недоступна. ","Some folders are unavailable. ");}
                folderWarning=Warning;
            }else Warning=folderWarning;
            bool playing=false,game=false;
            try{playing=Media();}catch{media=null;Warning+=L.T("Медиасеансы недоступны. ","Media sessions unavailable. ");}
            try{game=Game(games);}catch{Warning+=L.T("Нет данных об играх. ","Game status unavailable. ");}
            try{if(Transfers.Active())Mark();}catch{Warning+=L.T("BITS недоступен. ","BITS unavailable. ");}
            return game?"game":playing?"media":Recent(Now,Interlocked.Read(ref download))?"download":"";
        }
        public void Dispose(){foreach(var w in watchers)w.Dispose();watchers.Clear();folders=null;}
    }
}
