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

        internal static string Name(StudyRun r) => string.IsNullOrEmpty(r.drill) ? "Standard Assessment" : r.drill;
        internal static int Rank(StudyRun a,StudyRun b)
        {
            if(Compatible(a,b)) return 0;
            if(Name(a)!=Name(b)) return 5;
            if(a.mode!=b.mode || a.roomMode!=b.roomMode) return 4;
            if(string.IsNullOrEmpty(a.protocol) || a.protocol!=b.protocol) return 3;
            return !string.IsNullOrEmpty(a.layout) && a.layout==b.layout ? 1 : 2;
        }

        internal static string Compare(StudyRun a,StudyRun b,int selected,int other)
        {
            int rank=Rank(a,b);
            string condition=rank switch
            {
                0=>"Same drill and recorded conditions",
                1=>"Same layout, different hazard or route",
                2=>"Different or unknown layout",
                3=>"Different or unknown scoring version",
                4=>"Room or platform mode differs",
                _=>"Different drills"
            };
            bool scores=rank<=2 && !string.IsNullOrEmpty(a.grade) && !string.IsNullOrEmpty(b.grade);
            string Stamp(StudyRun r)=>DateTime.TryParse(r.utcStarted,out var t) ? t.ToLocalTime().ToString("MMM d HH:mm") : "";
            string Row(string name,float x,float y,string units) =>
                x<0 || y<0 ? $"\n{name}   —" : $"\n{name}   {x:0.0} / {y:0.0} {units}   ({x-y:+0.0;-0.0;0})";
            return $"<color=#66FFD3>SELECTED #{selected+1}   /   COMPARE #{other+1}</color>\n"+
                $"{Name(a)}   {Stamp(a)}\n{Name(b)}   {Stamp(b)}\n"+
                (rank==0 ? condition : "<color=#FFCC77>"+condition+"  ·  Context only</color>")+
                (scores ? $"\nScore   {a.score} / {b.score}   ({a.score-b.score:+0;-0;0})" : "\nScore comparison unavailable")+
                $"\nExit reached   {(a.reachedExit?"Yes":"No")} / {(b.reachedExit?"Yes":"No")}"+
                Row("Exit time",a.reachedExit?a.duration:-1,b.reachedExit?b.duration:-1,"s")+
                Row("Distance",a.walkedMeters,b.walkedMeters,"m")+Row("First move",a.firstMotionAt,b.firstMotionAt,"s")+
                Row("Smoke",a.smokeSeconds,b.smokeSeconds,"s")+Row("Still",a.stationarySeconds,b.stationarySeconds,"s")+
                Row("Backtracks",a.backtracks,b.backtracks,"")+
                "\nUp/down changes comparison   ·   Y details   ·   B home";
        }
    }
}
