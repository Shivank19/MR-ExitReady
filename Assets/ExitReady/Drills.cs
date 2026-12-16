using System.Collections.Generic;
using UnityEngine;

namespace ExitReady
{
    internal enum Drill { Standard, Kitchen, Electrical, Smoke, Blocked, Assist, Pet, Doors }

    internal static class Drills
    {
#if UNITY_EDITOR
        public static void Check()
        {
            if (System.Enum.GetValues(typeof(Drill)).Length!=Names.Length || Names.Length!=Goals.Length)
                throw new System.Exception("Missing drill menu entry");
            var r=new StudyRun();
            foreach (Drill d in System.Enum.GetValues(typeof(Drill)))
            {
                bool secondary=d!=Drill.Standard && d!=Drill.Smoke;
                if ((Outcome(d,r)!="exit_reached")!=secondary) throw new System.Exception("Missed task: "+d);
            }
            var s=Scenario.Load();
            var points=s.DesktopPositions();
            foreach(var far in new[]{s.fire,"alternate"})
            {
                points=s.DesktopPositions();
                points[far]+=Vector3.right*100;
                StudyWorld.Block(s,null);
                var first=s.FindOptimal(points).route[2];
                StudyWorld.Block(s,first);
                if(first==far || s.FindOptimal(points).route[2]!=far)
                    throw new System.Exception("Branch change failed");
            }
            var previous=new StudyRun{layout="test",protocol="controller-v2"};
            r.layout="test"; r.protocol=previous.protocol;
            if(!RunComparison.Compatible(r,previous)) throw new System.Exception("Expected match");
            previous.firePlacement="table";
            if(RunComparison.Rank(r,previous)!=1 || !RunComparison.Compare(r,previous,1,0).Contains("Context only"))
                throw new System.Exception("Comparison fallback failed");
            if(RunComparison.Compatible(r,previous)) throw new System.Exception("Mixed fire locations");
            previous.firePlacement=null;
            previous.layout="other";
            if(RunComparison.Rank(r,previous)!=2) throw new System.Exception("Layout fallback failed");
            if(RunComparison.Compatible(r,previous)) throw new System.Exception("Mixed layouts");
            previous.layout="test"; previous.protocol=null;
            if(RunComparison.Compatible(r,previous)) throw new System.Exception("Mixed versions");
            DoorCheck.Verify();
            DrillReview.Verify();
            r.coolOpened=true; r.detourAt=3; r.alarmAt=1; r.assisted=true; r.petSafe=true; r.route.Add("alternate");
            foreach (Drill d in System.Enum.GetValues(typeof(Drill)))
                if (Outcome(d,r)!="exit_reached") throw new System.Exception("Completed task: "+d);
        }
#endif
        public static string Outcome(Drill drill, StudyRun run)
        {
            if (drill==Drill.Doors && !run.coolOpened) return "exit_reached_door_missed";
            if (drill==Drill.Pet && !run.petSafe) return "exit_reached_pet_outside_exit_zone";
            if (drill==Drill.Assist && !run.assisted) return "exit_reached_occupant_not_alerted";
            if (drill==Drill.Blocked && (run.protocol==null ? !run.route.Contains("alternate") : run.detourAt<0)) return "exit_reached_detour_missed";
            if ((drill==Drill.Kitchen || drill==Drill.Electrical) && run.alarmAt<0)
                return "exit_reached_alarm_missed";
            return "exit_reached";
        }

        public static readonly string[] Names = {
            "Standard Assessment","Kitchen Grease Fire","Electrical Fire",
            "Smoke Corridor","Blocked Exit","Assist an Occupant","Pet Rescue","Door Check"
        };
        public static readonly string[] Goals = {
            "Reach the marked exit.",
            "Virtual pan controls  ·  Signal alarm and exit.",
            "Sparking panel  ·  Signal the alarm and exit.",
            "Follow the smoke gates. Press X near each gate.",
            "Watch for the route change. Visit the marked detour.",
            "Point and trigger to alert the occupant, then exit.",
            "Single room  ·  Trigger the dog to follow. Exit first.",
            "Check a pad for 3s. Trigger the cool door."
        };
    }

    sealed partial class StudyWorld
    {
        public Drill ActiveDrill { get; set; }
        Transform occupant, arcs;
        TextMesh occupantLabel;
        bool alerted;
        public float SpreadInterval => ActiveDrill switch
        {
            Drill.Kitchen => 12, Drill.Electrical => 5, Drill.Smoke => 9, _ => 6
        };

        public string DrillOutcome(StudyRun run) => Drills.Outcome(ActiveDrill,run);

        Vector3 OccupantSpawn(IReadOnlyDictionary<string,Vector3> points)
        {
            var start=points[scenario.start];
            var junction=points[scenario.alarm];
            var forward=Vector3.ProjectOnPlane(junction-start,Vector3.up).normalized;
            if(!headset || forward.sqrMagnitude<.9f) return junction;
            var side=Vector3.Cross(Vector3.up,forward);
            var best=junction;
            float score=float.NegativeInfinity;
            foreach(var room in NavigationRooms)
            {
                if(!room || !room.IsPositionInRoom(start,false)) continue;
                foreach(float lateral in new[]{1.55f,-1.55f,1.15f,-1.15f,.85f,-.85f})
                foreach(float depth in new[]{.75f,1.25f,.2f,-.45f})
                {
                    var p=start+side*lateral+forward*depth;
                    if(Scenario.HorizontalDistance(p,fire.transform.position)<1.25f ||
                        Scenario.HorizontalDistance(p,start)<1.05f) continue;
                    bool clear=true;
                    foreach(var marker in points.Values)
                        if(Scenario.HorizontalDistance(p,marker)<.65f) { clear=false; break; }
                    if(!clear) continue;
                    float gap=float.MaxValue;
                    foreach(var edge in scenario.edges)
                        gap=Mathf.Min(gap,DistanceToLink(p,points[edge.from],points[edge.to]));
                    float rank=gap-.24f*Mathf.Abs(depth-.75f);
                    if(gap<.48f || rank<=score) continue;
                    foreach(var delta in new[]{side,-side,forward,-forward})
                        if(!room.IsPositionInRoom(p+delta*.34f,false)) { clear=false; break; }
                    // A clear lateral approach keeps the occupant visible and linked to the start.
                    for(int i=1;clear && i<=9;i++)
                    {
                        var q=Vector3.Lerp(start,p,i/9f);
                        clear=room.IsPositionInRoom(q,false) &&
                            !room.IsPositionInSceneVolume(q+Vector3.up*.35f,.27f) &&
                            !room.IsPositionInSceneVolume(q+Vector3.up*1.18f,.27f) &&
                            Scenario.HorizontalDistance(q,fire.transform.position)>.65f;
                    }
                    if(clear) { best=p; score=rank; }
                }
            }
            return best;
        }

        void DressDrill(IReadOnlyDictionary<string,Vector3> points)
        {
            alerted=false;
            ResetExtras();
            if (ActiveDrill==Drill.Kitchen) { extinguisher.SetActive(false); hint.gameObject.SetActive(false); }
            occupant=arcs=null;
            occupantLabel=null;
            var source=fire.transform;
            Vector3 facing=Vector3.ProjectOnPlane(source.position-points[scenario.start],Vector3.up);
            var anchor=new GameObject("Scenario set").transform;
            anchor.SetParent(source,false);
            if (facing.sqrMagnitude>.001f) anchor.rotation=Quaternion.LookRotation(facing);
            float lift=Tabletop.HasValue ? Tabletop.Value.y-source.position.y : 0;
            switch(ActiveDrill)
            {
                case Drill.Pet:
                    CreatePet(points[scenario.alarm]);
                    break;
                case Drill.Kitchen:
                    if (!Tabletop.HasValue)
                    {
                    Box("Range",anchor,new(0,.32f,0),new(.68f,.64f,.54f),trim);
                    Box("Oven glass",anchor,new(0,.285f,-.279f),new(.56f,.37f,.02f),dark);
                    Box("Bar",anchor,new(0,.49f,-.31f),new(.55f,.032f,.035f),metal);
                    }
                    else anchor.localPosition=Vector3.up*(Tabletop.Value.y-source.position.y-.63f);
                    Box("Cooktop",anchor,new(0,.65f,0),new(.71f,.035f,.56f),dark);
                    for(int i=-1;i<=1;i++)
                        Primitive("Dial",PrimitiveType.Cylinder,anchor,new(i*.19f,.58f,-.29f),
                            new(.054f,.022f,.054f),metal,false).transform.localRotation=Quaternion.Euler(90,0,0);
                    Primitive("Ring",PrimitiveType.Cylinder,anchor,new(0,.68f,0),new(.32f,.012f,.32f),red,false);
                    Primitive("Pan",PrimitiveType.Cylinder,anchor,new(0,.72f,0),new(.38f,.043f,.38f),trim,false);
                    Primitive("Oil",PrimitiveType.Cylinder,anchor,new(0,.766f,0),new(.345f,.003f,.345f),amber,false);
                    Box("Handle",anchor,new(.309f,.74f,0),new(.29f,.04f,.055f),dark);
                    lift=.76f+anchor.localPosition.y;
                    KitchenControls(anchor);
                    break;
                case Drill.Electrical:
                    Box("Breaker cabinet",anchor,new(0,.46f,0),new(.48f,.92f,.24f),metal);
                    Box("Fuse recess",anchor,new(0,.55f,-.126f),new(.37f,.59f,.024f),dark);
                    for(int i=0;i<8;i++)
                    {
                        var p=new Vector3(i%2==0 ? -.09f : .09f,.34f+.135f*(i/2),-.157f);
                        Box("Breaker",anchor,p,new(.126f,.096f,.04f),trim);
                        Box("Switch",anchor,p+Vector3.back*.028f,new(.07f,.035f,.023f),i==3 ? red : ivory);
                    }
                    Label("Warning",anchor,new(0,.16f,-.13f),"HIGH VOLTAGE",.026f,Color.yellow);
                    arcs=new GameObject("Arc burst").transform;
                    arcs.SetParent(anchor,false);
                    arcs.localPosition=new(.05f,.5f,-.2f);
                    for(int i=0;i<7;i++)
                    {
                        var angle=Quaternion.Euler(0,0,51*i);
                        Box("Spark",arcs,angle*Vector3.up*.135f,new(.009f,.17f,.009f),ivory)
                            .transform.localRotation=angle;
                    }
                    lift=.43f;
                    break;
                case Drill.Blocked:
                    for(int i=-1;i<=1;i+=2)
                    {
                        Box("Post",anchor,new(.54f*i,.48f,0),new(.055f,.96f,.055f),trim);
                        Box("Foot",anchor,new(.54f*i,.03f,0),new(.2f,.06f,.37f),dark);
                    }
                    foreach(float h in new[]{.36f,.83f})
                    {
                        Box("Barricade",anchor,new(0,h,-.05f),new(1.26f,.135f,.06f),amber);
                        for(int i=-3;i<=3;i++)
                            Box("Stripe",anchor,new(i*.171f,h,-.083f),new(.078f,.137f,.008f),dark)
                                .transform.localRotation=Quaternion.Euler(0,0,-23);
                    }
                    detourSign=Sign("DETOUR",props.transform,points[DetourNode]+Vector3.up*1.42f,anchor.eulerAngles.y,green,.66f);
                    detourSign.SetActive(false);
                    break;
                case Drill.Assist:
                    occupant=new GameObject("Virtual occupant").transform;
                    occupant.SetParent(props.transform,false);
                    occupant.position=gridOrigin=OccupantSpawn(points);
                    occupant.localScale=Vector3.one*.86f;
                    var hit=occupant.gameObject.AddComponent<CapsuleCollider>();
                    hit.center=Vector3.up*.82f; hit.height=1.64f; hit.radius=.27f; hit.isTrigger=true;
                    targets.Add(hit,"occupant");
                    var person=Resources.Load<GameObject>("Models/Survivalist (1)");
                    if(person)
                    {
                        var avatar=Object.Instantiate(person,occupant,false);
                        avatar.transform.localPosition=Vector3.zero;
                        avatar.transform.localRotation=Quaternion.identity;
                        avatar.SetActive(true);
                        avatar.AddComponent<OccupantMotion>();
                        var toward=Vector3.ProjectOnPlane(points[scenario.start]-occupant.position,Vector3.up);
                        if(toward.sqrMagnitude>.01f) occupant.rotation=Quaternion.LookRotation(toward);
                    }
                    else
                    {
                    Primitive("Head",PrimitiveType.Sphere,occupant,new(0,1.48f,0),Vector3.one*.26f,ivory,false);
                    Primitive("Jacket",PrimitiveType.Capsule,occupant,new(0,1.03f,0),new(.43f,.35f,.31f),amber,false);
                    foreach(int side in new[]{-1,1})
                    {
                        Primitive("Leg",PrimitiveType.Capsule,occupant,new(side*.106f,.38f,0),new(.175f,.38f,.175f),trim,false);
                        Primitive("Arm",PrimitiveType.Capsule,occupant,new(side*.253f,1f,0),new(.12f,.295f,.12f),ivory,false);
                    }
                    }
                    occupantLabel=Label("Call",occupant,new(0,2.04f,0),"HELP  ·  Trigger to alert",.046f,Color.white);
                    break;
            }
            if (lift>0)
            {
                flames.transform.localPosition+=Vector3.up*lift;
                plume.transform.localPosition+=Vector3.up*lift;
                flameCore.localPosition+=Vector3.up*lift;
                smokeCore.localPosition+=Vector3.up*lift;
                glow.transform.localPosition+=Vector3.up*lift;
            }
        }

        public bool Assist()
        {
            if (!occupant || alerted) return false;
            alerted=true;
            occupantLabel.text="Alert received";
            occupantLabel.color=Color.green;
            return true;
        }

        public void DrillTick(Transform eye,float time)
        {
            UpdateExtras(eye,time);
            if (arcs)
            {
                arcs.gameObject.SetActive(!Suppressed && time%2.7f<.35f);
                arcs.localRotation=Quaternion.Euler(0,0,time*155);
            }
            if (occupant && !alerted)
            {
                var dir=Vector3.ProjectOnPlane(eye.position-occupant.position,Vector3.up);
                if(dir.sqrMagnitude>.01f) occupant.rotation=Quaternion.LookRotation(dir);
                occupantLabel.transform.rotation=eye.rotation;
            }
        }
    }
}
