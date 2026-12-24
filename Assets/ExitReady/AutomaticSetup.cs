using System;
using System.Collections.Generic;
using System.Linq;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace ExitReady
{
    public sealed partial class QuestStudyRig
    {
        bool autoSetup;
        string previewMessage;
        internal bool Automatic => autoSetup;
        internal struct Opening
        {
            public Vector3 pad, inward;
            public float width,height;
            public bool scanned;
        }
        Opening finish, decoy;
        internal Opening Door(bool hot)
        {
            var frame=hot ? decoy : finish;
            var room=RoomFor(scenario.start);
            if(autoSetup && room) frame.inward=room.transform.TransformDirection(frame.inward);
            return frame;
        }

        TextMesh cursor;
        string aimError;
        void AimExit(bool confirm)
        {
            if(cursor) cursor.gameObject.SetActive(false);
            var eye=View.transform.position;
            var room=RoomAt(eye);
            if(!room || room.FloorAnchors.Count==0)
            { status="Stand inside a scanned room with a floor. X home."; return; }
            var start=eye;
            start.y=room.FloorAnchors[0].transform.position.y;
            var ray=Aim;
            status="Point right controller at clear floor before the exit.\nRight trigger selects. Y manual.";
            if(!OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch) ||
                ray.direction.y>-.08f || ray.origin.y<=start.y) return;
            var target=ray.GetPoint((start.y-ray.origin.y)/ray.direction.y);
            float distance=Vector3.Distance(start,target);
            if(distance>8 || distance<1.65f || !room.IsPositionInRoom(target,false))
            { status="Aim at floor 1.7 to 8 m away in this room. Y manual."; return; }
            if(!cursor) cursor=StudyWorld.Label("Exit pointer",transform,Vector3.zero,"EXIT",.07f,Color.green);
            cursor.gameObject.SetActive(true);
            cursor.transform.SetPositionAndRotation(target+Vector3.up*.1f,View.transform.rotation);
            if(aimError!=null) status=aimError;
            if(!confirm) return;
            bool Clear(Vector3 p)
            {
                if(!room.IsPositionInRoom(p,false)) return false;
                foreach(var offset in roomMargins)
                    if(!room.IsPositionInRoom(p+offset,false)) return false;
                return !room.IsPositionInSceneVolume(p+Vector3.up*.38f,.22f) &&
                    !room.IsPositionInSceneVolume(p+Vector3.up*1.1f,.22f);
            }
            // Only borrow orientation and size. A semantic label cannot establish which door is the exit.
            var exit=new Opening{pad=target,inward=(start-target).normalized,width=.9f,height=2};
            float nearest=1.5f;
            foreach(var a in room.Anchors)
            {
                if(!a.HasAnyLabel(MRUKAnchor.SceneLabels.DOOR_FRAME)) continue;
                var center=a.GetAnchorCenter();
                center.y=start.y;
                var n=Vector3.ProjectOnPlane(a.transform.forward,Vector3.up).normalized;
                if(Vector3.Dot(start-center,n)<0) n=-n;
                var delta=target-center;
                if(delta.magnitude>=nearest || Vector3.Dot(n,delta)<.55f ||
                    Vector3.ProjectOnPlane(delta,n).magnitude>.5f) continue;
                nearest=delta.magnitude;
                exit.inward=n;
                exit.scanned=true;
                if(a.PlaneRect is Rect rect)
                {
                    exit.width=Mathf.Clamp(rect.width,.7f,1.6f);
                    exit.height=Mathf.Clamp(rect.height,1.85f,2.5f);
                }
            }
            if(!Plan(start,exit,Clear,out var path))
            {
                aimError="No clear routes. Aim elsewhere and trigger again. Y manual.";
                status=aimError;
                cursor.color=Color.yellow;
                return;
            }
            cursor.gameObject.SetActive(false);
            finish=exit;
            finish.inward=room.transform.InverseTransformDirection(exit.inward);
            decoy=default;
            for(int i=0;i<keys.Length;i++)
                layout.points.Add(new PlacedPoint{key=keys[i],room=room.Anchor.Uuid.ToString(),
                    local=room.transform.InverseTransformPoint(path[i])});
            previewMessage="Check markers, paths and Quest boundary.\nA accepts, B reselects exit, Y manual.";
        }

        static readonly Vector3[] roomMargins={Vector3.left*.24f,Vector3.right*.24f,Vector3.back*.24f,Vector3.forward*.24f};
        static bool SegmentClear(Vector3 a,Vector3 b,Func<Vector3,bool> clear)
        {
            int steps=Mathf.CeilToInt(Vector3.Distance(a,b)/.24f);
            for(int i=1;i<=steps;i++) if(!clear(Vector3.Lerp(a,b,(float)i/steps))) return false;
            return true;
        }

        static bool Plan(Vector3 start,Opening exit,Func<Vector3,bool> clear,out Vector3[] path)
        {
            path=null;
            float length=Vector3.Distance(start,exit.pad);
            if(length<1.65f || !clear(start) || !clear(exit.pad)) return false;
            var forward=(exit.pad-start).normalized;
            var side=Vector3.Cross(Vector3.up,forward);
            foreach(float shift in new[]{0f,.55f,-.55f,1.1f,-1.1f})
            {
                var j=start+forward*Mathf.Clamp(length*.32f,.81f,1.45f)+side*shift;
                if(Vector3.Distance(j,exit.pad)<.8f || !SegmentClear(start,j,clear)) continue;
                var mid=(j+exit.pad)*.5f;
                bool Branch(Vector3 p)=>Vector3.Distance(p,start)>.8f && Vector3.Distance(p,j)>.8f &&
                    Vector3.Distance(p,exit.pad)>.8f && SegmentClear(j,p,clear) && SegmentClear(p,exit.pad,clear);
                Vector3? Find(float sign)
                {
                    foreach(float delta in new[]{.84f,1.18f,.62f,1.6f})
                    {
                        var p=mid+side*(sign*delta);
                        if(Branch(p)) return p;
                    }
                    return null;
                }
                if(!(Find(-1) is Vector3 a) || !(Find(1) is Vector3 b)) continue;
                var used=new[]{start,j,a,b,exit.pad};
                bool Free(Vector3 p)=>used.All(q=>Vector3.Distance(p,q)>.5f) && clear(p);
                // Keep the alarm on the start side of the course, away from perimeter walls.
                var alarm=start+forward*.38f-side*.68f;
                if(!Free(alarm) || !SegmentClear(start,alarm,clear))
                {
                    alarm=start+forward*.38f+side*.68f;
                    if(!Free(alarm) || !SegmentClear(start,alarm,clear)) continue;
                }
                foreach(float sign in new[]{1f,-1f})
                {
                    var tank=start+forward*.35f+side*(sign*.66f);
                    if(!Free(tank) || Vector3.Distance(tank,alarm)<.6f || !SegmentClear(start,tank,clear)) continue;
                    path=new[]{start,j,a,b,exit.pad,alarm,tank};
                    return true;
                }
            }
            return false;
        }

#if UNITY_EDITOR
        internal static void CheckAutomatic()
        {
            foreach(float angle in new[]{0f,47f,180f})
            {
                var f=Quaternion.Euler(0,angle,0)*Vector3.forward;
                var door=new Opening{pad=f*3,inward=-f,width=.9f};
                if(!Plan(Vector3.zero,door,p=>true,out var points) || points.Length!=7 ||
                    points.Take(5).Any(a=>points.Take(5).Count(b=>Vector3.Distance(a,b)<.75f)!=1) ||
                    Plan(Vector3.zero,door,p=>Mathf.Abs(Vector3.Dot(p,f)-1.8f)>.27f,out _))
                    throw new Exception("Automatic course geometry failed.");
            }
            Debug.Log("ExitReady automatic layout checks passed.");
        }
#endif
    }
}
