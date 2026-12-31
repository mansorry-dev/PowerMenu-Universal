using System;
using System.Globalization;

namespace PowerMenu {
    enum IdleAction { None, Enter, Restore }
    // Monotonic seconds are supplied by the caller, including in deterministic tests.
    sealed class IdlePolicy {
        double resetAt;
        bool blocked;
        public string Reason {get;private set;}
        public static bool Minutes(string value,out int result) {
            return int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out result) && result>0;
        }
        public void Reset(double now) {resetAt=now;blocked=false;Reason="";}
        public IdleAction Evaluate(double now,double inputIdle,int minutes,bool enabled,bool automatic,bool inEco,string activity,bool newInput=false) {
            bool busy=!String.IsNullOrEmpty(activity);
            if(!enabled || busy || blocked)resetAt=now;
            blocked=busy;
            Reason=enabled?activity:"";
            if(automatic && inEco) {
                if(!enabled || busy || newInput) return IdleAction.Restore;
                return IdleAction.None;
            }
            if(inEco || !enabled || busy || minutes<=0)return IdleAction.None;
            return Math.Min(now-resetAt,inputIdle)>=minutes*60.0 ? IdleAction.Enter : IdleAction.None;
        }
    }
}
