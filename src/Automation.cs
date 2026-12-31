using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PowerMenu {
    sealed partial class Menu {
        readonly Stopwatch time=Stopwatch.StartNew();
        readonly IdlePolicy policy=new IdlePolicy();
        readonly InputActivity input=new InputActivity();
        readonly Activity activity=new Activity();
        double nextProbe,retryAt;
        bool probing,restoring,returnRequested,locked;
        int revision;
        string reason="";
        double Now {get{return time.Elapsed.TotalSeconds;}}
        void ResetIdle(){
            revision++;policy.Reset(Now);nextProbe=retryAt=0;reason="";
        }
        void ClearReturn(){
            config.Prior=config.PriorProfile=Guid.Empty;returnRequested=false;ResetIdle();
        }
        void BootAutomation(){
            var plan=Power.Active();
            if(config.Original==Guid.Empty){
                config.Original=config.Mode(plan)<0?plan:Power.Templates[1];
                Persist();
            }
            if(config.Automatic && config.Mode(plan)!=2){ClearReturn();Persist();}
            SystemEvents.PowerModeChanged+=OnPower;
            SystemEvents.SessionSwitch+=OnSession;
            ResetIdle();UpdateReason();
        }
        void OnSession(object sender,SessionSwitchEventArgs e){
            if(e.Reason!=SessionSwitchReason.SessionLock && e.Reason!=SessionSwitchReason.SessionUnlock)return;
            if(IsHandleCreated)BeginInvoke((Action)delegate{
                locked=e.Reason==SessionSwitchReason.SessionLock;
                ResetIdle();if(!locked && config.Automatic)Restore();
            });
        }
        void OnPower(object sender,PowerModeChangedEventArgs e){
            if(e.Mode==PowerModes.Resume && IsHandleCreated)BeginInvoke((Action)delegate {
                ResetIdle();if(config.Automatic)Restore();
            });
        }
        string ActivityLabel(){
            switch(reason){
                case "game":return L.T("Запущена игра","Game running");
                case "media":return L.T("Воспроизведение медиа","Media playing");
                case "download":return L.T("Загрузка файла","File downloading");
                case "input":return L.T("Нет данных ввода","Input data unavailable");
                default:return "";
            }
        }
        void UpdateReason(){
            automatic.Text=config.Automatic?(returnRequested?L.T("Повтор восстановления…","Retrying restore…"):L.T("Эко автоматически · простой ","Auto Eco · idle for ")+config.IdleMinutes+L.T(" мин"," min")):
                !config.AutoEco?L.T("Авто-Эко выключено","Auto Eco is off"):config.Paused?L.T("Авто-Эко · пауза вручную","Auto Eco · paused manually"):locked?L.T("Авто-Эко · экран заблокирован","Auto Eco · screen locked"):
                active==2?L.T("Эко включён вручную","Eco selected manually"):reason!=""?L.T("Пауза · ","Paused · ")+ActivityLabel():
                L.T("Авто-Эко · после ","Auto Eco · after ")+config.IdleMinutes+L.T(" мин простоя"," min idle");
        }
        void ChangedAutomation(){
            ResetIdle();
            if(config.Automatic && (!config.AutoEco || config.Paused))Restore();
            UpdateReason();
        }
        void Restore(){
            if(!config.Automatic || restoring)return;
            returnRequested=true;
            if(Now<retryAt)return;
            restoring=true;
            try {
                if(Power.Active()!=config.Plans[2]){ClearReturn();Persist();Inspect();return;}
                var target=config.Prior;
                var profile=config.Find(config.PriorProfile);
                bool missing=target==config.PriorProfile && profile==null;
                if(profile!=null)config.SelectProfile(profile);
                if(missing || Power.Name(target)==null){target=config.Plans[1];missing=true;}
                int index=config.Mode(target);
                if(index>=0){if(!Apply(index,true))return;}
                else {Power.Activate(target);SyncLighting();}
                ClearReturn();
                string title=Power.Name(Power.Active());
                string message=(missing?L.T("Профиль удалён. Активен ","Profile deleted. Active mode "):L.T("Восстановлен ","Restored "))+title;
                config.Record(message);Persist();
                if(missing)tray.ShowBalloonTip(7000,L.T("Авто-Эко","Auto Eco"),message,ToolTipIcon.Warning);
            } catch(Exception e){NotifyFailure(e);}
            finally{restoring=false;if(config.Automatic)retryAt=Now+15;UpdateReason();}
        }
        void NotifyFailure(Exception e){
            string currentName=L.T("не удалось прочитать","unavailable");
            try {currentName=Power.Name(Power.Active())??currentName;}catch{}
            string text=e.Message+L.T(" · Активен "," · Active ")+currentName;
            Feedback(text,true);tray.ShowBalloonTip(7000,L.T("Смена режима","Mode change"),text,ToolTipIcon.Warning);
            config.Record(text);Persist();
        }
        void EnterEco(Guid before){
            config.Prior=before;config.PriorProfile=config.Custom.Plan;config.IdleStamp=input.Stamp;
            if(!Persist()){ClearReturn();retryAt=Now+30;return;}
            if(!Apply(2,true) && Power.Active()!=config.Plans[2]){ClearReturn();Persist();retryAt=Now+30;}
        }
        async void TickIdle(){
            if(IsDisposed || restoring)return;
            bool enabled=config.AutoEco && !config.Paused;
            if(!enabled || locked){
                if(!enabled && config.Automatic)Restore();
                if(!enabled && !probing)activity.Dispose();
                UpdateReason();return;
            }
            if(config.Automatic && returnRequested){Restore();return;}
            if(!input.Poll(Now)){reason="input";policy.Reset(Now);UpdateReason();return;}
            if(config.Automatic && (input.Changed || input.Stamp!=config.IdleStamp)){Restore();return;}
            if(probing || Now<nextProbe || Now<retryAt)return;
            probing=true;
            try{
                int generation=revision;
                string games=config.Games,folders=config.Folders;
                string busy=await Task.Run(()=>activity.Check(games,folders));
                if(IsDisposed || generation!=revision || !config.AutoEco || config.Paused || locked)return;
                nextProbe=Now+3;
                if(!input.Poll(Now))return;
                Guid before=Power.Active();int mode=config.Mode(before);
                if(config.Automatic && mode!=2){ClearReturn();Persist();return;}
                reason=busy;
                var action=policy.Evaluate(Now,input.Idle,config.IdleMinutes,true,config.Automatic,mode==2,busy,input.Changed || input.Stamp!=config.IdleStamp);
                if(action==IdleAction.Restore){Restore();return;}
                if(action!=IdleAction.Enter)return;
                busy=await Task.Run(()=>activity.Check(games,folders));
                if(IsDisposed || generation!=revision || locked || !config.AutoEco || config.Paused || Power.Active()!=before || !input.Poll(Now))return;
                reason=busy;
                if(policy.Evaluate(Now,input.Idle,config.IdleMinutes,true,false,false,busy)!=IdleAction.Enter)return;
                EnterEco(before);
            }catch(Exception e){if(!IsDisposed){retryAt=Now+15;NotifyFailure(e);}}
            finally{probing=false;if(!IsDisposed)UpdateReason();else activity.Dispose();}
        }
    }
}
