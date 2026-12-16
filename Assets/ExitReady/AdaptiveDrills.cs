using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace ExitReady
{
    sealed partial class StudyWorld
    {
        public bool AutoCourse;
        public Vector3? CustomFire;
        public string SourceLabel => CustomFire.HasValue ? (Tabletop.HasValue ? "table" : "floor") : FireNode;
        string Branch(string id) => id==scenario.fire ? "Route A" : "Route B";
        public string FireNode {get; private set;}
        public string DetourNode {get; private set;}
        public bool OccupantSafe {get; private set;}
        public MRUKRoom[] NavigationRooms = System.Array.Empty<MRUKRoom>();
        GameObject detourSign;
        readonly List<TextMesh> gates=new();
        readonly List<Vector3> gatePositions=new();
        string[] gateIds;

        internal static void Block(Scenario s,string node)
        {
            foreach(var edge in s.edges)
                edge.blocked=edge.from==node || edge.to==node;
        }

        public void ConfigureRoute(IReadOnlyDictionary<string,Vector3> points)
        {
            fronts.Clear();
            System.Array.Clear(heat,0,heat.Length);
            detourSign=null;
            gates.Clear(); gatePositions.Clear();
            OccupantSafe=false;
            Block(scenario,ActiveDrill==Drill.Blocked || CustomFire.HasValue ? null : scenario.fire);
            FireNode=ActiveDrill==Drill.Blocked ? scenario.FindOptimal(points).route[2] : scenario.fire;
            if(ActiveDrill==Drill.Doors)
            {
                FireNode=AutoCourse || Random.value<.5f ? scenario.fire : "alternate";
                Block(scenario,FireNode);
            }
            DetourNode=FireNode==scenario.fire ? "alternate" : scenario.fire;
        }

        public void CloseRoute(StudyRun run,IReadOnlyDictionary<string,Vector3> points)
        {
            Block(scenario,FireNode);
            (run.optimalRoute,run.optimalMeters)=scenario.FindOptimal(points);
        }

        public string Objective(StudyRun r)
        {
            if (ActiveDrill==Drill.Doors) return doorCue;
            if (ActiveDrill==Drill.Blocked)
                return r.closureAt<0 ? "Primary branch: "+Branch(FireNode) :
                    r.detourAt<0 ? "Route closed  ·  Use "+Branch(DetourNode) : "Detour reached  ·  Exit";
            if (ActiveDrill==Drill.Smoke)
                return r.doorsPassed==r.corridorDoors ? "Gates counted  ·  Exit" :
                    $"Gates {r.doorsPassed}/{r.corridorDoors}  ·  X near the next gate";
            return null;
        }

        public void PrepareGates(StudyRun r,IReadOnlyDictionary<string,Vector3> points)
        {
            if (ActiveDrill!=Drill.Smoke) return;
            gateIds=new[]{scenario.alarm,"alternate"};
            foreach(string id in gateIds)
            {
                Vector3 p=points[id];
                gatePositions.Add(p);
                var dir=Vector3.ProjectOnPlane(p-points[scenario.start],Vector3.up);
                var rotation=Quaternion.LookRotation(dir.sqrMagnitude>.001f ? dir : Vector3.forward);
                foreach(int side in new[]{-1,1})
                    Box("Virtual gate",props.transform,p+rotation*new Vector3(.42f*side,.97f,0),
                        new(.035f,1.94f,.035f),amber);
                Box("Lintel",props.transform,p+Vector3.up*1.94f,new(.87f,.04f,.04f),amber).transform.rotation=rotation;
                gates.Add(Label("Gate",props.transform,p+Vector3.up*1.68f,"",.052f,Color.white));
                for(int j=0;j<3;j++)
                {
                    var cloud=Core("Corridor haze","SmokeLight",0);
                    cloud.position=p+rotation*new Vector3(.44f*(j-1),0,.35f);
                    clouds.Add(cloud);
                }
            }
            r.corridorDoors=gates.Count;
        }

        public bool CountGate(Transform eye,StudyRun r)
        {
            if (gates.Count==0) return false;
            bool counted=false;
            for(int i=0;i<gates.Count;i++)
            {
                bool close=Scenario.HorizontalDistance(eye.position,gatePositions[i])<=.7f;
                if (!counted && i==r.doorsPassed && close && OVRInput.GetDown(OVRInput.RawButton.X))
                { r.doorsPassed++; counted=true; }
                var tag=gates[i];
                tag.transform.rotation=eye.rotation;
                tag.text=i<r.doorsPassed ? "COUNTED" : $"GATE {i+1}"+(close && i==r.doorsPassed ? "  ·  X" : "");
                tag.color=i<r.doorsPassed ? Color.green : Color.white;
            }
            return counted;
        }

        bool InCorridor(Vector3 p)
        {
            for(int i=0;i<gatePositions.Count;i++)
                if (Scenario.HorizontalDistance(p,gatePositions[i])<1.35f) return true;
            return gatePositions.Count==2 && DistanceToLink(p,gatePositions[0],gatePositions[1])<.85f;
        }

        bool OnFloor(Vector3 p)
        {
            foreach(var room in NavigationRooms)
                if(room && room.IsPositionInRoom(p,false) &&
                    !room.IsPositionInSceneVolume(p,occupant ? .22f : .13f)) return true;
            return false;
        }

        void WalkOccupant(Transform eye,float time)
        {
            if (!occupant || !alerted) return;
            occupantLabel.transform.rotation=eye.rotation;
            if (OccupantSafe) return;
            if (time>=nextPlan)
            {
                PlanPath(occupant.position,exitPoint);
                nextPlan=time+.65f;
            }
            if (path.Count>0)
            {
                var dest=path[path.Count-1];
                var dir=dest-occupant.position;
                if (!ClearSegment(occupant.position,dest)) path.Clear();
                else
                {
                    if (dir.sqrMagnitude>.0001f) occupant.rotation=Quaternion.RotateTowards(occupant.rotation,
                        Quaternion.LookRotation(dir),Time.deltaTime*360);
                    occupant.position=Vector3.MoveTowards(occupant.position,dest,Time.deltaTime*1.12f);
                    if ((occupant.position-dest).sqrMagnitude<.0001f) path.RemoveAt(path.Count-1);
                }
            }
            OccupantSafe=Scenario.HorizontalDistance(occupant.position,exitPoint)<=.57f;
            occupantLabel.text=OccupantSafe ? "At exit" : path.Count==0 ? "Replanning  ·  Keep exiting" : "Heading to exit";
        }
    }
}
