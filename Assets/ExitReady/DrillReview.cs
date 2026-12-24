using UnityEngine;

namespace ExitReady
{
    internal static class DrillReview
    {
        static bool TaskDone(Drill d,StudyRun r) => d switch
        {
            Drill.Assist => r.assisted,
            Drill.Pet => r.petSafe,
            Drill.Smoke => r.corridorDoors>0 && r.doorsPassed==r.corridorDoors,
            Drill.Blocked => r.detourAt>=0,
            Drill.Kitchen or Drill.Electrical => r.alarmAt>=0,
            Drill.Doors => r.hotAttempts==0 && r.earlyTriggers==0,
            _ => r.alarmAt>=0
        };

        static string TaskName(Drill d) => d switch
        {
            Drill.Assist => "Alert occupant", Drill.Pet => "Lead pet to exit",
            Drill.Smoke => "Count both gates", Drill.Blocked => "Visit detour",
            Drill.Doors => "Wait for COOL", _ => "Signal alarm"
        };

        public static string Checklist(Drill d,StudyRun r,float remaining)
        {
            string status=TaskDone(d,r) ? "Done" : d==Drill.Doors ? "Review" : "Pending";
            string exit=r.exitCheckedAt<0 ? "Check pad 3s" : "Trigger at cool pad";
            return $"{Mathf.CeilToInt(remaining)}s   ·   {TaskName(d)}: {status}   ·   {exit}";
        }

        public static void Grade(Drill d,StudyRun r)
        {
            bool task=TaskDone(d,r);
            int smoke=Mathf.Clamp(Mathf.RoundToInt(r.smokeSeconds),0,15);
            r.score=(r.reachedExit && r.coolOpened ? 40 : 0)+(r.exitCheckedAt>=0 ? 20 : 0)+
                (task ? 25 : 0)+(r.reachedExit ? 15-smoke : 0);
            r.grade=!r.reachedExit ? "Incomplete" : !task ? "Retry" :
                r.score>=95 ? "A" : r.score>=90 ? "B" : "C";
            r.feedback=!r.reachedExit ? "Finish by checking the exit and pressing trigger." :
                !task ? "Next run: "+TaskName(d)+"." :
                r.earlyTriggers>0 ? "Wait for COOL before pressing the trigger." :
                smoke>0 ? "Review your smoke exposure in replay." :
                r.backtracks>0 ? "Review where you doubled back." : "All drill objectives met.";
        }
#if UNITY_EDITOR
        public static void Verify()
        {
            var r=new StudyRun{coolOpened=true,exitCheckedAt=3,reachedExit=true,alarmAt=1};
            Grade(Drill.Standard,r);
            if(r.score!=100) throw new System.Exception("Standard score");
            Grade(Drill.Assist,r);
            if(r.score!=75 || r.grade!="Retry") throw new System.Exception("Missed objective");
            r.reachedExit=false;
            Grade(Drill.Standard,r);
            if(r.grade!="Incomplete") throw new System.Exception("Incomplete score");
        }
#endif
    }
}
