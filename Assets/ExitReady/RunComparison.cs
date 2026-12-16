using System;
using System.Linq;

namespace ExitReady
{
    internal static class RunComparison
    {
        internal static string Detail(StudyRun r)
        {
            if (r.protocol==null) return "";
            if (r.protocol=="exit-trigger-v3") return $"\nChecks {r.checkedDoors}  Early {r.earlyTriggers}  Hot attempts {r.hotAttempts}"+
                (r.corridorDoors>0 ? $"  Gates {r.doorsPassed}/{r.corridorDoors}" :
                r.detourAt>=0 ? $"  Detour {r.detourAt-r.closureAt:0.0}s" :
                r.assisted ? (r.occupantSafe ? "  Occupant arrived" : "  Occupant en route") : "");
            if (r.drill=="Door Check") return $"\nDoors {r.checkedDoors}/2   Hot grips {r.hotAttempts}   Cool opened {(r.coolOpened?"Yes":"No")}";
            if (r.corridorDoors>0) return $"\nCorridor gates {r.doorsPassed}/{r.corridorDoors}";
            if (r.blockedNode!=null && r.closureAt>=0)
                return $"\nClosed {r.blockedNode}   ·   Detour "+(r.detourAt<0 ? "missed" : $"{r.detourAt-r.closureAt:0.0}s");
            if (r.assisted) return r.occupantSafe ? $"\nOccupant arrived at {r.occupantAt:0.0}s" : "\nOccupant did not arrive before run ended";
            return "";
        }

        internal static bool Compatible(StudyRun a, StudyRun b) =>
            !string.IsNullOrEmpty(a.layout) && a.layout==b.layout && a.drill==b.drill &&
            a.roomMode==b.roomMode && a.mode==b.mode && a.scenario==b.scenario &&
            !string.IsNullOrEmpty(a.protocol) && a.protocol==b.protocol && (a.firePlacement??"")== (b.firePlacement??"") && a.blockedNode==b.blockedNode &&
            (a.fires?.Length>0)==(b.fires?.Length>0) &&
            (a.fires==null || a.fires.Length==0 ||
                Math.Abs(Scenario.HorizontalDistance(a.fires[0],a.waypoints[0].position)-
                Scenario.HorizontalDistance(b.fires[0],b.waypoints[0].position))<.2f);

        internal static string Compare(StudyRun a,string[] files,int index)
        {
            const string footer="\nY details   ·   Up/down runs   ·   B home";
            if (a.protocol==null) return "This older run has no comparison version.\nRecord two new runs in the same layout."+footer;
            StudyRun b=null;
            int matches=0,exits=0,read=0;
            float sum=0;
            for(int i=index+1;i<files.Length && read<20;i++)
            {
                read++;
                try
                {
                    var other=StudyRun.Open(files[i]);
                    if(!Compatible(a,other)) continue;
                    matches++;
                    if(other.reachedExit) {exits++; sum+=other.duration;}
                    if (b==null) b=other;
                }
                catch(Exception e) {UnityEngine.Debug.LogWarning(e.Message);}
            }
            if(b==null) return "No matching run among "+read+" earlier records.\nRepeat the same drill, mode and calibration."+footer;
            string Row(string name,float x,float y,string units) =>
                x<0 || y<0 ? $"\n{name}   —" : $"\n{name}   {x:0.0} / {y:0.0} {units}   ({x-y:+0.0;-0.0;0})";
            return $"<color=#66FFD3>{a.drill}   /   SELECTED vs PREVIOUS</color>\n"+
                $"Runs {a.runId.Substring(Math.Max(0,a.runId.Length-6))} / {b.runId.Substring(Math.Max(0,b.runId.Length-6))}   ·   Change in brackets\n"+
                $"Exit reached   {(a.reachedExit?"Yes":"No")} / {(b.reachedExit?"Yes":"No")}"+
                Row("Exit time",a.reachedExit?a.duration:-1,b.reachedExit?b.duration:-1,"s")+
                Row("Distance",a.walkedMeters,b.walkedMeters,"m")+Row("First move",a.firstMotionAt,b.firstMotionAt,"s")+
                Row("Smoke",a.smokeSeconds,b.smokeSeconds,"s")+Row("Still",a.stationarySeconds,b.stationarySeconds,"s")+
                Row("Backtracks",a.backtracks,b.backtracks,"")+
                $"\nPrior matches: {exits}/{matches} reached exit"+(exits>0?$"   ·   Mean {sum/exits:0.0}s":"")+footer;
        }
    }
}
