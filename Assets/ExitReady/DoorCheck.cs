using System;
using System.Collections.Generic;
using UnityEngine;

namespace ExitReady
{
    // A virtual temperature pad. No heat sensor or physical contact is involved.
    sealed class DoorCheck
    {
        public Transform root;
        public Renderer pad;
        public TextMesh label;
        public string id;
        public bool hot, done;
        public float progress;
        int owner;
        public bool Advance(bool right,bool left,float delta)
        {
            if(done) return false;
            int next=owner==2 && left ? 2 : right ? 1 : left ? 2 : 0;
            if(next!=owner || next==0) progress=0;
            owner=next;
            if(owner==0) return false;
            progress+=Mathf.Min(delta,.1f);
            return done=progress>=3f;
        }
        public bool Left => owner==2;
        public bool CanOpen(bool justChecked,bool press) => done && !hot && !justChecked && press;
        public static bool Near(Vector3 point,Vector3 pad) => (point-pad).sqrMagnitude<=.30f*.30f;
#if UNITY_EDITOR
        public static void Verify()
        {
            var d=new DoorCheck();
            for(int i=0;i<8;i++) d.Advance(true,false,.1f);
            if(d.Advance(false,true,.1f) || d.progress>.11f) throw new Exception("Door hand swap");
            d.Advance(false,false,.1f);
            if(d.progress!=0 || Near(Vector3.zero,Vector3.right*.31f)) throw new Exception("Door distance");
            for(int i=0;i<29;i++) d.Advance(false,true,.1f);
            if(d.done) throw new Exception("Early door result");
            d.Advance(false,true,.1f); d.Advance(false,true,.1f);
            if(!d.done || !d.Left || d.Advance(false,true,.1f)) throw new Exception("Door dwell");
            if(d.CanOpen(true,true) || d.CanOpen(false,false) || !d.CanOpen(false,true)) throw new Exception("Trigger edge");
            d.hot=true;
            if(d.CanOpen(false,true)) throw new Exception("Hot door");
        }
#endif
    }

    sealed partial class StudyWorld
    {
        DoorCheck[] doors;
        string doorCue;
        bool hotIsA;

        public void PrepareDoors(IReadOnlyDictionary<string,Vector3> points,QuestStudyRig rig)
        {
            bool choice=ActiveDrill==Drill.Doors;
            if(choice)
            {
                extinguisher.SetActive(false);
                hint.gameObject.SetActive(false);
                alarm.SetActive(false);
            }
            hotIsA=rig.Automatic ? UnityEngine.Random.value<.5f : FireNode==scenario.fire;
            doors=new DoorCheck[choice ? 2 : 1];
            doorCue=null;
            for(int i=0;i<doors.Length;i++)
            {
                string id=i==0 ? scenario.exit : FireNode;
                var frame=new GameObject("Virtual door "+id).transform;
                frame.SetParent(props.transform,false);
                var direction=Vector3.ProjectOnPlane(points[id]-points[scenario.start],Vector3.up);
                var opening=rig.Automatic ? rig.Door(i!=0) : default;
                if(opening.inward.sqrMagnitude>.5f) direction=-opening.inward;
                float w=opening.scanned ? opening.width : .72f;
                float h=opening.scanned ? opening.height : 1.94f;
                frame.SetPositionAndRotation(points[id],Quaternion.LookRotation(direction));
                foreach(int side in new[]{-1,1})
                    Box("Jamb",frame,new Vector3(w*.5f*side,h*.5f,0),new(.045f,1.94f,.05f),trim);
                Box("Header",frame,new(0,h,0),new(w+.05f,.06f,.05f),trim);
                var pad=Box("Check pad",frame,new(0,1.12f,0),new(.26f,.26f,.05f),amber);
                doors[i]=new DoorCheck{root=frame,id=id,hot=id==FireNode,pad=pad.GetComponent<Renderer>(),
                    label=Label("Temperature",frame,new(0,1.54f,0),"",.047f,Color.white)};
            }
        }

        public bool NearPad(Vector3 pos)
        {
            foreach(var d in doors) if(DoorCheck.Near(pos,d.pad.transform.position)) return true;
            return false;
        }
        public string DoorCue => doorCue;
        public void CheckDoors(Transform eye,StudyRun run,float time,bool inRoom,
            bool rv,Vector3 r,bool rightPress,bool lv,Vector3 l,bool leftPress,
            Action<string,string> record,Action<bool,bool> buzz)
        {
            doorCue=null;
            if(run.coolOpened) return;
            foreach(var d in doors)
            {
                var pos=d.pad.transform.position;
                bool allowed=d.hot || inRoom;
                bool right=allowed && rv && DoorCheck.Near(r,pos);
                bool left=allowed && lv && DoorCheck.Near(l,pos);
                string name=doors.Length==1 ? "EXIT" : (d.hot==hotIsA ? "Door A" : "Door B");
                bool fresh=d.Advance(right,left,Time.unscaledDeltaTime);
                if(fresh)
                {
                    run.checkedDoors++;
                    if(run.firstDoorCheck<0) run.firstDoorCheck=time;
                    if(!d.hot) run.exitCheckedAt=time;
                    record(d.hot ? "door_hot" : "door_cool",d.id+(d.Left ? " left" : " right"));
                    buzz(d.Left,d.hot);
                    d.pad.sharedMaterial=d.hot ? red : green;
                }
                d.label.transform.rotation=eye.rotation;
                d.label.color=d.done ? (d.hot ? new Color(1,.36f,.24f) : Color.green) : Color.white;
                d.label.text=name+"\n"+(d.done ? (d.hot ? "HOT · BLOCKED" : "COOL · TRIGGER") :
                    d.progress>0 ? $"{Mathf.Clamp01(d.progress/3):P0}" : "CHECK 3s");
                if(!right && !left) continue;
                doorCue=!d.done ? $"Checking {name}  ·  {Mathf.Max(0,3-d.progress):0.0}s left" :
                    d.hot ? "HOT  ·  Try the other door" : "COOL  ·  Press index trigger at pad";
                bool rg=right && rightPress,lg=left && leftPress;
                if(!rg && !lg) continue;
                if(!d.done || fresh)
                {
                    if(!d.done) { run.earlyTriggers++; record("door_unchecked_trigger",d.id); }
                    continue;
                }
                if(d.hot)
                {
                    run.hotAttempts++;
                    record("hot_door_blocked",d.id);
                    buzz(!(right && rightPress),true);
                    continue;
                }
                if(!d.CanOpen(fresh,rg || lg)) continue;
                run.coolOpened=true;
                record("cool_door_opened",d.id);
                d.pad.gameObject.SetActive(false);
                d.label.text="OPEN";
                doorCue="Exit opened";
                return;
            }
        }
    }
}

