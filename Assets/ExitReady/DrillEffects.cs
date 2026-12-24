using System.Collections.Generic;
using UnityEngine;

namespace ExitReady
{
    sealed partial class StudyWorld
    {
        const float Capacity = 12;
        readonly Dictionary<string,Material> finishes = new();
        readonly List<AudioClip> sounds = new();
        AudioSource crackle, siren, hiss;
        ParticleSystem flames, plume, spray;
        TextMesh hint;
        Transform nozzle;
        float charge, standHeight, growthTime;
        readonly List<Transform> fronts = new();
        readonly float[] heat = new float[5];
        public int Ignitions { get; private set; }
        public int Burning { get; private set; }
        Vector3 exitPoint;

        readonly HashSet<string> reachable = new();

        // A player already at the edge of a flame can still retreat away from it.
        bool ClearSegment(Vector3 a, Vector3 b, bool retreat=false)
        {
            var direction=b-a;
            direction.y=0;
            for (int i=0;i<Ignitions;i++)
            {
                if (heat[i]<=0) continue;
                var offset=fronts[i].position-a;
                offset.y=0;
                float radius=.46f*Mathf.Sqrt(heat[i]);
                float dot=Vector3.Dot(offset,direction);
                if (retreat && dot<=0 && (offset-direction).sqrMagnitude>radius*radius) continue;
                float t=Mathf.Clamp01(dot/Mathf.Max(.00001f,direction.sqrMagnitude));
                if ((offset-direction*t).sqrMagnitude<=radius*radius) return false;
            }
            return true;
        }

        public bool Trapped(Vector3 head, IReadOnlyDictionary<string,Vector3> positions)
        {
            if (Burning==0 || ClearSegment(head,head)) return false;
            if (headset && (!smokeRoom || !smokeRoom.IsPositionInRoom(head,false))) return false;

            // Flood from the exit using only scenario links free of active flames.
            reachable.Clear();
            reachable.Add(scenario.exit);
            int before;
            do
            {
                before=reachable.Count;
                foreach (var edge in scenario.edges)
                {
                    if (edge.blocked || reachable.Contains(edge.from)==reachable.Contains(edge.to)) continue;
                    if (!ClearSegment(positions[edge.from],positions[edge.to])) continue;
                    reachable.Add(edge.from);
                    reachable.Add(edge.to);
                }
            } while (before!=reachable.Count);

            // Join the nearest walkable route segment from either end, including mid-link starts.
            float nearest=float.PositiveInfinity;
            foreach (var edge in scenario.edges)
                if (!edge.blocked) nearest=Mathf.Min(nearest,DistanceToLink(head,positions[edge.from],positions[edge.to]));
            foreach (var edge in scenario.edges)
            {
                if (edge.blocked || DistanceToLink(head,positions[edge.from],positions[edge.to])>nearest+.25f) continue;
                if (reachable.Contains(edge.from) && ClearSegment(head,positions[edge.from],true)) return false;
                if (reachable.Contains(edge.to) && ClearSegment(head,positions[edge.to],true)) return false;
            }
            return true;
        }

        static float DistanceToLink(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y=a.y=b.y=0;
            var d=b-a;
            float t=Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.00001f,d.sqrMagnitude));
            return (p-a-d*t).magnitude;
        }

        void IgniteFront()
        {
            var front=fronts[Ignitions];
            heat[Ignitions]=Ignitions==0 ? (ActiveDrill==Drill.Kitchen ? .32f : .78f) : .38f;
            front.gameObject.SetActive(true);
            Ignitions++;
            Burning++;
        }

        void PlanSpread()
        {
            fronts.Clear();
            fronts.Add(flameCore);
            System.Array.Clear(heat,0,heat.Length);
            growthTime=0;
            Ignitions=Burning=0;
            var origin=fire.transform.position;
            var away=Vector3.ProjectOnPlane(origin-exitPoint,Vector3.up).normalized;
            if (away.sqrMagnitude<.01f) away=Vector3.forward;
            foreach (float angle in new float[]{-75,75,-26,26,-105,105,0,-48,48})
            {
                var offset=Quaternion.Euler(0,angle,0)*away*(fronts.Count<3 ? .64f : 1.05f);
                var candidate=origin+offset;
                if (headset && (!smokeRoom || !smokeRoom.IsPositionInRoom(candidate,false) ||
                    !smokeRoom.IsPositionInRoom(origin+offset*.5f,false))) continue;
                if (Physics.Linecast(origin+Vector3.up*.35f,candidate+Vector3.up*.35f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                bool crowded=false;
                foreach (var old in fronts)
                    if (Scenario.HorizontalDistance(old.position,candidate)<.44f) crowded=true;
                if (crowded) continue;
                var front=Core("Spreading flame","MediumFlame01",.54f);
                front.localPosition+=offset;
                front.gameObject.SetActive(false);
                fronts.Add(front);
                if (fronts.Count==heat.Length) break;
            }
            IgniteFront();
        }
        Transform flameCore, smokeCore;

        Transform Core(string name, string material, float height)
        {
            var card = Primitive(name,PrimitiveType.Quad,fire.transform,Vector3.up*height,
                Vector3.one,effects[material],false);
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Card",1);
            card.GetComponent<Renderer>().SetPropertyBlock(block);
            return card.transform;
        }
        public bool Spraying { get; private set; }
        public bool Suppressed { get; private set; }
        public bool Empty => charge <= 0;

        void CreateEquipment(Vector3 position, float yaw)
        {
            charge = Capacity;
            standHeight = position.y;
            Ignitions=Burning=0;
            Suppressed = Spraying = false;
            extinguisher = new GameObject("Extinguisher grip");
            var grip = extinguisher.transform;
            grip.SetParent(props.transform);
            grip.SetPositionAndRotation(position, Quaternion.identity);
            var replacement=Resources.Load<GameObject>("Models/Fire Extinguisher");
            var model = Object.Instantiate(replacement ? replacement : Resources.Load<GameObject>("korean_fire_extinguisher_01_1k"), grip);
            var parts = model.GetComponentsInChildren<MeshRenderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts)
            {
                bounds.Encapsulate(part.bounds);
                var slots = part.sharedMaterials;
                for (int i=0;i<slots.Length;i++)
                {
                    string key = slots[i] ? slots[i].name.ToLowerInvariant() : "";
                    string kind = replacement ? "redTank" : key.Contains("paper") ? "paper" : key.Contains("glass") ? "glass" : "body";
                    if (!finishes.TryGetValue(kind, out var mat))
                    {
                        mat = new Material(litTemplate) { color = Color.white };
                        mat.SetTexture("_BaseMap",Resources.Load<Texture2D>(replacement ? "Models/Fire Extinguisher Albedo" : "korean_fire_extinguisher_01_"+kind+"_diff_1k"));
                        mat.SetFloat("_Smoothness",kind=="paper" ? .18f : .48f);
                        finishes.Add(kind,mat);
                        materials.Add(mat);
                    }
                    slots[i]=mat;
                }
                part.sharedMaterials=slots;
            }
            float scale=.58f/bounds.size.y;
            model.transform.localScale*=scale;
            model.transform.localPosition+=(position-bounds.center)*scale-Vector3.up*.21f;
            var hit = extinguisher.AddComponent<BoxCollider>();
            hit.size=new(.32f,.63f,.32f);
            hit.center=Vector3.down*.2f;
            hit.isTrigger=true;
            targets.Add(hit,"extinguisher");
            nozzle = new GameObject("Discharge").transform;
            nozzle.SetParent(grip,false);
            nozzle.localPosition=new(0,-.045f,.19f);
            Primitive("Nozzle",PrimitiveType.Cylinder,grip,new(0,-.045f,.105f),
                new(.044f,.09f,.044f),dark,false).transform.localRotation=Quaternion.Euler(90,0,0);
            grip.rotation=Quaternion.Euler(0,yaw,0);
            hint=Label("Equipment feedback",props.transform,position,"",.029f,Color.white);
            spray=nozzle.gameObject.AddComponent<ParticleSystem>();
            spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=spray.main;
            m.playOnAwake=false;
            m.simulationSpace=ParticleSystemSimulationSpace.World;
            m.startSpeed=6;
            m.startLifetime=.5f;
            m.startSize=.14f;
            m.startColor=new Color(.9f,.96f,1,.65f);
            m.maxParticles=90;
            var shape=spray.shape;
            shape.shapeType=ParticleSystemShapeType.Cone;
            shape.radius=.015f;
            shape.angle=7;
            var emission=spray.emission;
            emission.rateOverTime=155;
            var size=spray.sizeOverLifetime;
            size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.5f,1,4));
            ApplyPack(spray,"SmokeySteam01",8);
        }

        public bool CanGrab(Ray ray) => ActiveDrill!=Drill.Kitchen && (Target(ray)=="extinguisher" ||
            Vector3.Distance(ray.origin,extinguisher.transform.position)<.29f);

        public void Step(Ray aim, Transform eye, bool held, bool trigger, bool dropped, bool focus)
        {
            float dt=Mathf.Min(.08f,Time.deltaTime);
            var grip=extinguisher.transform;
            if (held)
            {
                var rotation=Quaternion.LookRotation(aim.direction,Vector3.up);
                grip.SetPositionAndRotation(aim.origin+rotation*(headset ? new Vector3(0,0,.07f) :
                    new Vector3(.17f,-.12f,.45f)),rotation);
                if (!headset) grip.rotation=Quaternion.LookRotation(aim.GetPoint(2.3f)-grip.position);
            }
            if (dropped)
            {
                grip.position=new(grip.position.x,standHeight,grip.position.z);
                grip.rotation=Quaternion.Euler(0,grip.eulerAngles.y,0);
            }
            bool flow=held && trigger && !Empty;
            if (flow!=Spraying)
            {
                Spraying=flow;
                if (flow) { spray.Play(); hiss.Play(); }
                else { spray.Stop(true,ParticleSystemStopBehavior.StopEmitting); hiss.Stop(); }
            }
            if (flow) charge=Mathf.Max(0,charge-dt);
            float hit=0;
            int target=-1;
            for(int i=0;flow && i<Ignitions;i++)
            {
                if (heat[i]<=0) continue;
                var delta=fronts[i].position-Vector3.up*.14f-nozzle.position;
                float along=Vector3.Dot(delta,nozzle.forward);
                if (along<=0 || along>=3 || Physics.Raycast(nozzle.position,nozzle.forward,along,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                float quality=Mathf.Clamp01(1-(delta-nozzle.forward*along).magnitude/(.43f+along*.09f));
                if (quality>hit) { hit=quality; target=i; }
            }
            hint.transform.position=grip.position+Vector3.up*(held ? .115f : .24f);
            hint.transform.rotation=eye.rotation;
            hint.text=held ? Empty ? "EMPTY" :
                $"{charge/Capacity:P0}  ·  {(flow ? hit>0 ? "ON TARGET" : "SPRAYING" : "Trigger to spray")}" :
                focus ? (headset ? "Hold grip to pick up" : "Hold E to pick up") : "EXTINGUISHER";
            hint.color=hit>0 || focus ? new Color(.4f,1,.75f) : Color.white;
            if (Burning==0) return;
            // Only the best-aligned patch receives each frame's finite discharge.
            if (!covered && hit<.15f) growthTime+=dt;
            if (Ignitions<fronts.Count && growthTime>=Ignitions*SpreadInterval) IgniteFront();
            float total=0;
            for(int i=0;i<Ignitions;i++)
            {
                if (heat[i]<=0) continue;
                float change=covered && i==0 ? (off ? -.65f : -.12f) : .036f-(i==target ? .32f*hit : 0);
                if (covered && !off && i==0) heat[i]=Mathf.Max(.08f,heat[i]+change*dt);
                else heat[i]=Mathf.Clamp01(heat[i]+dt*change);
                var front=fronts[i];
                if (heat[i]<=0)
                {
                    Burning--;
                    front.gameObject.SetActive(false);
                    continue;
                }
                total+=heat[i];
                front.rotation=eye.rotation;
                float size=Mathf.Sqrt(heat[i])*(i==0 ? 1 : .84f);
                front.localScale=new Vector3(1.34f,1.72f+.18f*Mathf.Sin(Time.time*12+i*2),1)*size;
            }
            float intensity=Mathf.Min(1.6f,total);
            smokeCore.rotation=eye.rotation;
            smokeCore.localScale=new Vector3(1.05f,1.45f,1)*Mathf.Sqrt(intensity);
            var emission=flames.emission;
            emission.rateOverTime=68*heat[0];
            var smoke=plume.emission;
            smoke.rateOverTime=10+17*intensity;
            var main=flames.main;
            main.startSpeed=new(.5f+intensity*.5f,.8f+intensity*1.55f);
            glow.intensity=intensity*(2.4f+Mathf.PerlinNoise(Time.time*13,0)*2);
            crackle.volume=.12f+.45f*intensity;
            if (Burning==0)
            {
                Suppressed=true;
                flameCore.gameObject.SetActive(false);
                smokeCore.gameObject.SetActive(false);
                flames.Stop();
                plume.Stop();
                crackle.Stop();
                fire.GetComponent<BoxCollider>().enabled=false;
            }
        }

        readonly List<Transform> clouds = new();
        Meta.XR.MRUtilityKit.MRUKRoom smokeRoom;
        float dissipatingAt, replayBottom, replayRadius;

        public void Capture(StudyRun run, float time, Transform hand, bool tracked, bool held, Transform left)
        {
            if (run.fires==null && fronts.Count>0)
            {
                run.alarmPosition=alarm.transform.position;
                run.fires=fronts.ConvertAll(f=>f.position).ToArray();
            }
            run.frames.Add(new StudyRun.Frame {
                t=time, hand=hand.position, rotation=hand.rotation, tracked=tracked,
                leftHand=left.position,leftRotation=left.rotation,
                hasPet=pet!=null,petPosition=pet ? pet.position : Vector3.zero,noTank=ActiveDrill==Drill.Kitchen,
                hasPerson=occupant!=null,person=occupant ? occupant.position : Vector3.zero,
                leftTracked=OVRInput.GetControllerPositionTracked(OVRInput.Controller.LTouch) &&
                    OVRInput.GetControllerOrientationTracked(OVRInput.Controller.LTouch),
                nozzle=nozzle.position, tank=extinguisher.transform.position,
                tankRotation=extinguisher.transform.rotation, held=held, spraying=Spraying,
                heat=(float[])heat.Clone(), smokeBottom=replayBottom, smokeRadius=replayRadius
            });
        }

        public void PrepareSmoke(Meta.XR.MRUtilityKit.MRUKRoom room)
        {
            smokeRoom=room;
            clouds.Clear();
            dissipatingAt=-1;
            replayBottom=replayRadius=0;
            if (!room) return;
            var bounds=room.GetRoomBounds();
            float spacing=Mathf.Max(.95f,Mathf.Max(bounds.size.x,bounds.size.z)/6);
            for(float x=bounds.min.x+spacing*.5f;x<bounds.max.x;x+=spacing)
            for(float z=bounds.min.z+spacing*.5f;z<bounds.max.z;z+=spacing)
            {
                var point=new Vector3(x,fire.transform.position.y,z);
                if (!room.IsPositionInRoom(point,testVerticalBounds:false)) continue;
                var cloud=Core("Room smoke","SmokeLight",0);
                cloud.position=point;
                cloud.gameObject.SetActive(false);
                clouds.Add(cloud);
            }
        }

        public bool SpreadSmoke(Transform eye,float age,float baseline,out float bottom)
        {
            if (Suppressed && dissipatingAt<0) dissipatingAt=age;
            float elapsed=Suppressed ? dissipatingAt : age;
            float remaining=Suppressed ? Mathf.Clamp01(1-(age-dissipatingAt)/6) : 1;
            bool heavy=ActiveDrill==Drill.Smoke;
            float radius=heavy ? 2.6f+.72f*elapsed : .45f+.38f*elapsed;
            var origin=fire.transform.position;
            float depth=(heavy ? Mathf.Lerp(.76f,1,Mathf.SmoothStep(0,1,elapsed/10)) :
                Mathf.SmoothStep(0,1,elapsed/20))*remaining;
            bottom=origin.y+Mathf.Lerp(baseline+.58f,baseline*.79f,depth);
            replayBottom=bottom;
            replayRadius=remaining>.01f ? radius : 0;
            foreach(var cloud in clouds)
            {
                var p=cloud.position;
                float fill=(heavy && InCorridor(p) ? 1 : Mathf.Clamp01(radius-Scenario.HorizontalDistance(origin,p)))*remaining;
                bool show=fill>.01f && Scenario.HorizontalDistance(eye.position,p)>.75f;
                if (cloud.gameObject.activeSelf!=show) cloud.gameObject.SetActive(show);
                if (!show) continue;
                float h=(.55f+.65f*depth)*fill;
                cloud.position=new Vector3(p.x,bottom+h*.5f+.07f*Mathf.Sin(age+p.z),p.z);
                cloud.localScale=new Vector3(1.85f*fill,h,1);
                cloud.rotation=eye.rotation;
            }
            if (heavy && InCorridor(eye.position)) return remaining>.01f && bottom<=origin.y+baseline;
            return remaining>.01f && bottom<=origin.y+baseline && smokeRoom &&
                Scenario.HorizontalDistance(eye.position,origin)<radius &&
                smokeRoom.IsPositionInRoom(eye.position,testVerticalBounds:false);
        }

        void SetupSound()
        {
            flameCore=Core("Flame core","MediumFlame01",.67f);
            smokeCore=Core("Rising smoke","SmokeLight",1.13f);
            crackle=Loop(fire,0,.36f);
            hiss=Loop(nozzle.gameObject,1,.32f);
            siren=Loop(alarm,2,.14f);
        }

        AudioSource Loop(GameObject host,int kind,float volume)
        {
            if (sounds.Count<=kind)
            {
                const int rate=22050;
                var samples=new float[rate*4];
                var rng=new System.Random(315+kind);
                float low=0,pop=0;
                for(int i=0;i<samples.Length;i++)
                {
                    float t=i/(float)rate;
                    float noise=(float)rng.NextDouble()*2-1;
                    low+=.11f*(noise-low);
                    pop=rng.NextDouble()<.0007 ? .82f : pop*.994f;
                    float beat=t%1;
                    samples[i]=kind==0 ? low*.57f+pop*noise :
                        kind==1 ? (noise-low)*.48f :
                        Mathf.Sin(2*Mathf.PI*(660*beat+170*beat*beat))*Mathf.Clamp01(Mathf.Min(beat,.64f-beat)*35);
                }
                var clip=AudioClip.Create("Drill loop "+kind,samples.Length,1,rate,false);
                clip.SetData(samples,0);
                sounds.Add(clip);
            }
            var source=host.AddComponent<AudioSource>();
            source.clip=sounds[kind];
            source.loop=true;
            source.playOnAwake=false;
            source.volume=volume;
            source.spatialBlend=kind==2 ? .3f : .82f;
            source.minDistance=1.4f;
            source.dopplerLevel=0;
            return source;
        }
    }
}
