using System.Collections.Generic;
using UnityEngine;

namespace ExitReady
{
    sealed partial class StudyWorld
    {
        public Vector3? Tabletop;
        Transform pet, lid, ring;
        TextMesh petLabel, feedback;
        readonly Transform[] legs=new Transform[4];
        bool following, covered, off, splash;
        public bool PetSafe {get; private set;}
        float nextPlan;
        readonly List<Vector3> path=new();
        readonly Dictionary<Vector2Int,bool> floorCells=new();
        Vector3 gridOrigin;
        const float Cell=.25f;

        void ResetExtras()
        {
            pet=lid=ring=null;
            petLabel=feedback=null;
            following=covered=off=splash=PetSafe=false;
            nextPlan=0;
            path.Clear();
            floorCells.Clear();
        }

        void KitchenControls(Transform anchor)
        {
            lid=Primitive("Sliding lid",PrimitiveType.Cylinder,anchor,new(-.32f,.79f,0),
                new(.4f,.016f,.4f),metal,false).transform;
            lid.gameObject.SetActive(false);
            ring=anchor.Find("Ring");
            feedback=Label("Decision",anchor,new(0,1.28f,-.37f),"VIRTUAL CONTROLS",.036f,Color.white);
            string[] actions={"LID","OFF","WATER"};
            for(int i=0;i<actions.Length;i++)
            {
                var button=Box(actions[i],anchor,new((i-1)*.29f,1.07f,-.39f),new(.268f,.145f,.025f),dark,true);
                var hit=button.GetComponent<Collider>();
                hit.isTrigger=true;
                targets.Add(hit,actions[i]);
                Label(actions[i],anchor,button.transform.localPosition+Vector3.back*.016f,actions[i],.038f,Color.white);
            }
        }

        public string ExtraAction(string action)
        {
            if (action=="pet" && pet && !PetSafe)
            {
                following=!following;
                path.Clear();
                nextPlan=0;
                return following ? "pet_follow" : "pet_wait";
            }
            if (ActiveDrill!=Drill.Kitchen || Suppressed) return null;
            if (action=="OFF" && !off)
            {
                off=true;
                ring.GetComponent<Renderer>().sharedMaterial=dark;
                feedback.text="Burner off";
                return "burner_off";
            }
            if (action=="LID" && !covered)
            {
                if (Ignitions>1 || splash)
                {
                    feedback.text="Fire has spread  ·  Exit";
                    return "lid_too_late";
                }
                covered=true;
                lid.gameObject.SetActive(true);
                feedback.text=off ? "Covered  ·  Burner off" : "Covered";
                return "pan_covered";
            }
            if (action=="WATER" && !covered && !splash)
            {
                splash=true;
                heat[0]=1;
                growthTime+=SpreadInterval;
                feedback.text="Water worsened the fire  ·  Exit";
                return "water_flare";
            }
            return null;
        }

        void CreatePet(Vector3 spawn)
        {
            gridOrigin=spawn;
            pet=new GameObject("Scout").transform;
            pet.SetParent(props.transform,false);
            pet.position=spawn;
            var hit=pet.gameObject.AddComponent<BoxCollider>();
            hit.center=new(0,.34f,0); hit.size=new(.52f,.7f,.83f); hit.isTrigger=true;
            targets.Add(hit,"pet");
            void Part(string name, Vector3 p,Vector3 size,Material m) =>
                Primitive(name,PrimitiveType.Sphere,pet,p,size,m,false);
            Part("Body",new(0,.31f,0),new(.31f,.32f,.6f),amber);
            Part("Head",new(0,.52f,.24f),new(.35f,.33f,.34f),amber);
            Part("Muzzle",new(0,.465f,.385f),new(.22f,.14f,.15f),ivory);
            Part("Nose",new(0,.49f,.45f),Vector3.one*.075f,dark);
            Part("Collar",new(0,.391f,.194f),new(.318f,.07f,.29f),green);
            foreach(int side in new[]{-1,1})
            {
                Part("Eye",new(.075f*side,.554f,.386f),Vector3.one*.047f,dark);
                Part("Ear",new(.165f*side,.51f,.19f),new(.095f,.225f,.125f),trim);
            }
            for(int i=0;i<4;i++)
                legs[i]=Primitive("Paw",PrimitiveType.Capsule,pet,new(i%2==0 ? -.095f : .095f,.15f,i<2 ? .165f : -.165f),
                    new(.086f,.15f,.086f),ivory,false).transform;
            petLabel=Label("Scout status",props.transform,spawn+Vector3.up*.83f,"",.041f,Color.white);
        }

        Vector3 CellPoint(Vector2Int cell) => gridOrigin+new Vector3(cell.x*Cell,0,cell.y*Cell);
        bool CanStand(Vector2Int cell)
        {
            if (floorCells.TryGetValue(cell,out var free)) return free;
            var p=CellPoint(cell)+Vector3.up*.29f;
            free=OnFloor(p);
            floorCells[cell]=free;
            return free;
        }

        static readonly Vector2Int[] Neighbors={Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
        readonly Queue<Vector2Int> openCells=new();
        readonly Dictionary<Vector2Int,Vector2Int> parentCell=new();

        void PlanPath(Vector3 position,Vector3 goal)
        {
            path.Clear();
            var local=(position-gridOrigin)/Cell;
            var start=new Vector2Int(Mathf.RoundToInt(local.x),Mathf.RoundToInt(local.z));
            if (!CanStand(start)) return;
            openCells.Clear(); parentCell.Clear();
            openCells.Enqueue(start); parentCell[start]=start;
            while(openCells.Count>0 && parentCell.Count<1400)
            {
                var cell=openCells.Dequeue();
                if (Scenario.HorizontalDistance(CellPoint(cell),goal)<.46f)
                {
                    while(cell!=start) { path.Add(CellPoint(cell)); cell=parentCell[cell]; }
                    return;
                }
                foreach(var delta in Neighbors)
                {
                    var next=cell+delta;
                    if (parentCell.ContainsKey(next) || !CanStand(next) ||
                        !ClearSegment(CellPoint(cell),CellPoint(next))) continue;
                    parentCell[next]=cell;
                    openCells.Enqueue(next);
                }
            }
        }

        void UpdateExtras(Transform eye,float time)
        {
            WalkOccupant(eye,time);
            if (covered) lid.localPosition=Vector3.MoveTowards(lid.localPosition,new Vector3(0,.79f,0),Time.deltaTime*.85f);
            if (!pet) return;
            bool move=false;
            if (following && !PetSafe)
            {
                bool nearExit=Scenario.HorizontalDistance(eye.position,exitPoint)<1.65f;
                Vector3 goal=nearExit ? exitPoint : eye.position;
                if (time>=nextPlan) { PlanPath(pet.position,goal); nextPlan=time+.55f; }
                if (path.Count>0 && Scenario.HorizontalDistance(pet.position,goal)>(nearExit ? .4f : .88f))
                {
                    var dest=path[path.Count-1];
                    if (ClearSegment(pet.position,dest))
                    {
                        move=true;
                        if ((dest-pet.position).sqrMagnitude>.0001f)
                            pet.rotation=Quaternion.RotateTowards(pet.rotation,Quaternion.LookRotation(dest-pet.position),360*Time.deltaTime);
                        pet.position=Vector3.MoveTowards(pet.position,dest,1.28f*Time.deltaTime);
                        if ((pet.position-dest).sqrMagnitude<.0001f) path.RemoveAt(path.Count-1);
                    }
                }
                PetSafe=Scenario.HorizontalDistance(pet.position,exitPoint)<.78f;
            }
            for(int i=0;i<4;i++) legs[i].localRotation=Quaternion.Euler(move ? Mathf.Sin(time*13)*(i==1 || i==2 ? 24 : -24) : 0,0,0);
            petLabel.transform.position=pet.position+Vector3.up*.83f;
            petLabel.transform.rotation=eye.rotation;
            petLabel.text=PetSafe ? "Scout  ·  At exit" : !following ? "Scout  ·  Trigger to follow" :
                path.Count==0 && Scenario.HorizontalDistance(eye.position,pet.position)>1 ? "Route blocked  ·  Keep exiting" : "Following  ·  Trigger to wait";
        }
    }
}
