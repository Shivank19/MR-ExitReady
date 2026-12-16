using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ExitReady
{
    // Playback is read-only. No gameplay objects, interactions or hazard audio are started.
    sealed class QuestReplay : IDisposable
    {
        readonly StudyRun run;
        readonly Transform eye, root, panel, head, body, hand, leftHand, tank, alarm, smoke, petMarker, personMarker;
        readonly LineRenderer initial, finalRoute;
        readonly Transform[] fires;
        readonly LineRenderer path, heading, halo, spray, progress;
        readonly TextMesh caption, controls;
        readonly List<Material> materials = new();
        readonly List<StudyRun.Entry> events;
        readonly Vector3 center;
        readonly float scale, floor;
        readonly bool ghost;
        readonly float[] speeds={1,2,.5f};
        readonly Color mint=new(.23f,1,.83f), gold=new(1,.78f,.27f), orange=new(1,.28f,.08f);
        int speed, cursor, frameIndex;
        float time;
        bool paused;
        public bool Ghost => ghost;

        Material Paint(Color color)
        {
            var mat=new Material(Resources.Load<Shader>("ReplayInk")) {color=color};
            materials.Add(mat);
            return mat;
        }

        Transform Shape(string name, PrimitiveType type, Color color, Transform parent)
        {
            var go=GameObject.CreatePrimitive(type);
            go.name=name;
            go.GetComponent<Collider>().enabled=false;
            go.transform.SetParent(parent,false);
            go.GetComponent<Renderer>().sharedMaterial=Paint(color);
            return go.transform;
        }

        LineRenderer Line(Transform parent, Color color, float width, int count=2)
        {
            var go=new GameObject("Replay line");
            go.transform.SetParent(parent,false);
            var line=go.AddComponent<LineRenderer>();
            line.useWorldSpace=false;
            line.sharedMaterial=Paint(color);
            line.widthMultiplier=width;
            line.positionCount=count;
            line.numCapVertices=3;
            return line;
        }

        static void Segment(LineRenderer line,Vector3 a,Vector3 b)
        {
            line.SetPosition(0,a);
            line.SetPosition(1,b);
        }

        Vector3 Point(Vector3 p,float layer=0) => ghost ? p :
            new Vector3((p.x-center.x)*scale,(p.z-center.z)*scale,-.012f-layer*.004f);
        Vector3 Ground(Vector3 p) => Point(new Vector3(p.x,floor+.035f,p.z),1);

        public QuestReplay(StudyRun data, Transform camera, bool inRoom, Pose alignment)
        {
            run=data;
            eye=camera;
            ghost=inRoom;
            floor=data.waypoints[0].position.y;
            var bounds=new Bounds(data.waypoints[0].position,Vector3.zero);
            foreach(var w in data.waypoints) bounds.Encapsulate(w.position);
            foreach(var e in data.entries) bounds.Encapsulate(e.position);
            center=bounds.center;
            scale=Mathf.Min(.93f/Mathf.Max(1,bounds.size.x),.49f/Mathf.Max(1,bounds.size.z));
            events=data.entries.Where(e=>e.kind!="pose" && e.kind!="room_entered").ToList();
            panel=new GameObject("Replay controls").transform;
            panel.SetParent(eye,false);
            panel.localPosition=new Vector3(0,ghost ? -.36f : .015f,1.35f);
            root=new GameObject("Run reconstruction").transform;
            if (ghost) root.SetPositionAndRotation(alignment.position,alignment.rotation);
            else root.SetParent(panel,false);
            var bg=Shape("Replay background",PrimitiveType.Cube,new Color(.018f,.044f,.074f,.91f),panel);
            bg.localScale=new Vector3(1.23f,ghost ? .205f : .945f,.004f);
            bg.localPosition=Vector3.forward*.018f;
            float y=ghost ? .057f : -.316f;
            caption=StudyWorld.Label("Event",panel,new Vector3(0,y,-.04f),"",.022f,Color.white);
            controls=StudyWorld.Label("Controls",panel,new Vector3(0,y-.112f,-.04f),"",.019f,Color.white);
            var rail=Line(panel,new Color(.26f,.36f,.45f),.007f);
            Segment(rail,new(-.52f,y-.052f,-.024f),new(.52f,y-.052f,-.024f));
            progress=Line(panel,mint,.009f);
            if (!ghost)
                StudyWorld.Label("Map key",panel,new(0,.392f,-.04f),
                    "ROUTE REPLAY   /   "+run.result.Replace('_',' ').ToUpperInvariant()+
                    "\n<color=#3BFFD4>Actual path</color>     <color=#FFCA45>Optimal route</color>     Orange: fire",.023f,Color.white);
            if(data.initialRoute?.Length>0)
            {
                initial=Line(root,gold,ghost ? .016f : .006f,data.initialRoute.Length);
                for(int i=0;i<data.initialRoute.Length;i++)
                    initial.SetPosition(i,Point(AtFloor(data.waypoints.First(w=>w.id==data.initialRoute[i]).position)));
            }
            var route=finalRoute=Line(root,gold,ghost ? .016f : .006f,data.optimalRoute.Length);
            for(int i=0;i<data.optimalRoute.Length;i++)
                route.SetPosition(i,Point(AtFloor(data.waypoints.First(w=>w.id==data.optimalRoute[i]).position)));
            foreach(var w in data.waypoints)
            {
                var dot=Shape(w.id,PrimitiveType.Sphere,Color.white,root);
                dot.localPosition=Ground(w.position);
                dot.localScale=Vector3.one*(ghost ? .067f : .017f);
                if (!ghost) StudyWorld.Label(w.id,root,dot.localPosition+new Vector3(0,.024f,-.025f),w.label,.017f,Color.white);
            }
            path=Line(root,mint,ghost ? .022f : .008f,0);
            LineRenderer Beam(float width,float alpha)
            {
                var beam=Line(root,new Color(.45f,1f,.84f,alpha),1f);
                beam.numCapVertices=0;
                beam.startWidth=ghost ? .012f : .003f;
                beam.endWidth=width;
                beam.endColor=new Color(1,1,1,.12f);
                beam.sharedMaterial.SetFloat("_UseFade",1);
                return beam;
            }
            halo=Beam(ghost ? .54f : .084f,.31f);
            heading=Beam(ghost ? .23f : .038f,.76f);
            spray=Line(root,Color.white,ghost ? .023f : .008f);
            head=Shape("Participant",PrimitiveType.Sphere,new Color(.16f,1,.84f,.74f),root);
            body=Shape("Torso",PrimitiveType.Capsule,new Color(.18f,.85f,1,.35f),root);
            hand=Shape("Right controller",PrimitiveType.Cube,mint,root);
            leftHand=Shape("Left controller",PrimitiveType.Cube,new Color(.45f,.67f,1),root);
            leftHand.gameObject.SetActive(false);
            tank=Shape("Extinguisher",PrimitiveType.Cylinder,new Color(.94f,.14f,.13f,.8f),root);
            petMarker=Shape("Scout",PrimitiveType.Sphere,new Color(.84f,.53f,1),root);
            petMarker.gameObject.SetActive(false);
            personMarker=Shape("Occupant",PrimitiveType.Capsule,mint,root);
            personMarker.gameObject.SetActive(false);
            alarm=Shape("Alarm",PrimitiveType.Cube,Color.green,root);
            smoke=Shape("Smoke extent",PrimitiveType.Cylinder,new Color(.65f,.7f,.78f,.14f),root);
            fires=new Transform[data.fires?.Length ?? 0];
            for(int i=0;i<fires.Length;i++) fires[i]=Shape("Heat",PrimitiveType.Sphere,new Color(orange.r,orange.g,orange.b,.66f),root);
            Render();
        }

        Vector3 AtFloor(Vector3 p) => new(p.x,floor+.016f,p.z);
        public void Align(Pose pose) => root.SetPositionAndRotation(pose.position,pose.rotation);

        public void Tick(bool toggle)
        {
            if (toggle)
            {
                if (time>=run.duration) { time=0; paused=false; }
                else paused=!paused;
            }
            if (OVRInput.GetDown(OVRInput.RawButton.X)) speed=(speed+1)%speeds.Length;
            float stick=OVRInput.Get(OVRInput.RawAxis2D.LThumbstick).x;
            if (Mathf.Abs(stick)>.28f)
            {
                paused=true;
                time+=stick*Time.unscaledDeltaTime*Mathf.Max(5,run.duration*.25f);
            }
            else if (!paused) time+=Time.unscaledDeltaTime*speeds[speed];
            time=Mathf.Clamp(time,0,run.duration);
            if (time>=run.duration) paused=true;
            Render();
        }

        void Render()
        {
            if(initial)
            {
                initial.enabled=run.closureAt<0 || time<run.closureAt;
                finalRoute.enabled=!initial.enabled;
            }
            var entries=run.entries;
            int old=cursor;
            while(cursor>0 && entries[cursor].t>time) cursor--;
            while(cursor+1<entries.Count && entries[cursor+1].t<=time) cursor++;
            var a=entries[cursor]; var b=entries[Math.Min(cursor+1,entries.Count-1)];
            float u=Mathf.InverseLerp(a.t,b.t,time);
            var pos=Vector3.Lerp(a.position,b.position,u);
            var look=Quaternion.Slerp(a.headRotation,b.headRotation,u)*Vector3.forward;
            path.positionCount=cursor+2;
            for(int i=Math.Min(old,cursor);i<=cursor;i++) path.SetPosition(i,Ground(entries[i].position));
            path.SetPosition(cursor+1,Ground(pos));
            head.localPosition=Point(pos,5);
            head.localScale=Vector3.one*(ghost ? .215f : .034f);
            body.gameObject.SetActive(ghost);
            float height=Mathf.Max(.25f,pos.y-floor-.15f);
            body.localPosition=new Vector3(pos.x,floor+height*.5f,pos.z);
            body.localScale=new Vector3(.31f,height*.5f,.23f);
            body.localRotation=Quaternion.Euler(0,Quaternion.Slerp(a.headRotation,b.headRotation,u).eulerAngles.y,0);
            var tip=head.localPosition+(ghost ? look*.86f : new Vector3(look.x,look.z,0).normalized*.11f);
            Segment(heading,head.localPosition,tip);
            Segment(halo,head.localPosition,tip);
            bool low=false, exposed=false;
            string last="Start";
            foreach(var e in events)
            {
                if(e.t>time) break;
                if(e.kind=="duck_started" || e.kind=="duck_ended") low=e.kind=="duck_started";
                if(e.kind=="smoke_entered" || e.kind=="smoke_cleared") exposed=e.kind=="smoke_entered";
                last=e.kind=="waypoint" ? e.detail : e.kind;
            }
            bool detailed=run.frames!=null && run.frames.Count>0 && fires.Length>0;
            if (detailed) Equipment();
            else
            {
                hand.gameObject.SetActive(false); tank.gameObject.SetActive(false);
                alarm.gameObject.SetActive(false); smoke.gameObject.SetActive(false); spray.enabled=false;
            }
            float y=ghost ? .005f : -.368f;
            Segment(progress,new(-.52f,y,-.03f),new(-.52f+1.04f*time/Mathf.Max(.001f,run.duration),y,-.03f));
            caption.text=$"{(ghost ? "MR GHOST" : detailed ? "MAP" : "PATH ONLY")}   {time:0.0} / {run.duration:0.0}s   {speeds[speed]}x    {last.Replace('_',' ')}"+
                (low ? "   ·   DUCKING" : "")+(exposed ? "   ·   IN SMOKE" : "");
            controls.text=$"A {(time>=run.duration ? "restart" : paused ? "play" : "pause")}    Stick left/right seek    X speed    B back";
        }

        void Equipment()
        {
            var frames=run.frames;
            while(frameIndex>0 && frames[frameIndex].t>time) frameIndex--;
            while(frameIndex+1<frames.Count && frames[frameIndex+1].t<=time) frameIndex++;
            var a=frames[frameIndex]; var b=frames[Math.Min(frameIndex+1,frames.Count-1)];
            float t=Mathf.InverseLerp(a.t,b.t,time);
            hand.gameObject.SetActive(a.tracked && ghost);
            hand.localPosition=Point(Vector3.Lerp(a.hand,b.hand,t));
            hand.localRotation=Quaternion.Slerp(a.rotation,b.rotation,t);
            hand.localScale=new(.07f,.06f,.13f);
            leftHand.gameObject.SetActive(a.leftTracked && ghost);
            if (a.leftTracked)
            {
                leftHand.localPosition=Point(Vector3.Lerp(a.leftHand,b.leftHand,b.leftTracked ? t : 0));
                leftHand.localRotation=Quaternion.Slerp(a.leftRotation,b.leftRotation,b.leftTracked ? t : 0);
                leftHand.localScale=hand.localScale;
            }
            var rot=Quaternion.Slerp(a.tankRotation,b.tankRotation,t);
            personMarker.gameObject.SetActive(a.hasPerson);
            personMarker.localPosition=Point(Vector3.Lerp(a.person,b.person,t)+Vector3.up*.8f,4);
            personMarker.localScale=new Vector3(.35f,.8f,.35f)*(ghost ? 1f : .06f);
            petMarker.gameObject.SetActive(a.hasPet);
            petMarker.localPosition=Point(Vector3.Lerp(a.petPosition,b.petPosition,t)+Vector3.up*.3f,4);
            petMarker.localScale=Vector3.one*(ghost ? .31f : .035f);
            tank.gameObject.SetActive(!a.noTank);
            tank.localPosition=Point(Vector3.Lerp(a.tank,b.tank,t)-rot*Vector3.up*.21f,3);
            tank.localRotation=ghost ? rot : Quaternion.Euler(90,0,0);
            tank.localScale=ghost ? new(.14f,.24f,.14f) : new(.025f,.003f,.025f);
            spray.enabled=a.spraying;
            var source=Vector3.Lerp(a.nozzle,b.nozzle,t);
            Segment(spray,Point(source,4),Point(source+rot*Vector3.forward*3,4));
            alarm.localPosition=Point(run.alarmPosition,3);
            alarm.localScale=Vector3.one*(ghost ? .105f : .023f);
            alarm.GetComponent<Renderer>().sharedMaterial.color=run.alarmAt>=0 && time>=run.alarmAt ? Color.green : Color.red;
            for(int i=0;i<fires.Length;i++)
            {
                float heat=Mathf.Lerp(a.heat[i],b.heat[i],t);
                fires[i].gameObject.SetActive(heat>0);
                fires[i].localPosition=Point(run.fires[i],2);
                float size=Mathf.Sqrt(heat);
                fires[i].localScale=ghost ? new Vector3(.57f,1.04f,.57f)*size :
                    new Vector3(.92f*scale,.92f*scale,.003f)*size;
            }
            // A bounded indicator, never a full-screen smoke overlay during review.
            float radius=Mathf.Min(a.smokeRadius,ghost ? 1.1f : .31f/scale);
            smoke.gameObject.SetActive(radius>0);
            var p=run.fires[0]; p.y=a.smokeBottom;
            smoke.localPosition=Point(p);
            smoke.localRotation=ghost ? Quaternion.identity : Quaternion.Euler(90,0,0);
            float diameter=2*radius*(ghost ? 1 : scale);
            smoke.localScale=new(diameter,ghost ? .032f : .001f,diameter);
        }

#if UNITY_EDITOR
        public static void CheckPlayback()
        {
            var camera=new GameObject("Temporary replay test camera");
            try
            {
                var scenario=Scenario.Load();
                var sample=StudyRun.Begin(scenario,scenario.DesktopPositions(),true,"test");
                sample.Record(0,"run_started","","",camera.transform);
                camera.transform.position=new Vector3(1,1,2);
                sample.Record(1,"duck_started","","",camera.transform);
                sample.Complete(1,"stopped");
                camera.transform.position=Vector3.zero;
                void Verify(bool ghost)
                {
                    using var playback=new QuestReplay(sample,camera.transform,ghost,Pose.identity);
                    playback.time=1;
                    playback.Render();
                    if (playback.heading.startWidth>=playback.heading.endWidth || playback.halo.endWidth<=playback.heading.endWidth ||
                        !playback.caption.text.Contains("DUCKING") || playback.path.positionCount!=3 ||
                        playback.spray.enabled!=ghost) throw new Exception("Replay end state incorrect");
                    playback.time=.25f;
                    playback.Render();
                    if (playback.caption.text.Contains("DUCKING") || playback.spray.enabled ||
                        playback.path.positionCount!=2 || (ghost && Mathf.Abs(playback.head.localPosition.x-.25f)>.001f))
                        throw new Exception("Replay rewind incorrect");
                }
                Verify(false);
                sample.fires=new[]{Vector3.one};
                sample.frames.Add(new StudyRun.Frame{t=0,rotation=Quaternion.identity,tankRotation=Quaternion.identity,heat=new[]{.8f}});
                sample.frames.Add(new StudyRun.Frame{t=1,rotation=Quaternion.identity,tankRotation=Quaternion.identity,heat=new[]{.2f},spraying=true});
                Verify(true);
                Debug.Log("ExitReady replay checks passed: map, ghost, interpolation, event rewind, spray and path.");
            }
            finally { Object.DestroyImmediate(camera); }
        }
#endif

        static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            Release(root.gameObject);
            Release(panel.gameObject);
            foreach(var m in materials) Release(m);
        }
    }
}
