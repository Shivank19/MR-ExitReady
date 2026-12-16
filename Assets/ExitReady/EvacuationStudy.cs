using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ExitReady
{
    public sealed class EvacuationStudy : MonoBehaviour
    {
        public abstract class Headset : MonoBehaviour
        {
            public abstract Camera View { get; }
            public abstract bool Tracked { get; }
            public abstract bool Ready { get; }
            public abstract bool StartPressed { get; }
            public abstract bool StopPressed { get; }
            public abstract Ray LeftAim { get; }
            public abstract Ray Aim { get; }
            public abstract string Room { get; }
            public abstract string SetupMessage { get; }
            public abstract string LayoutId { get; }
            public abstract bool FacingStartDirection { get; }
            public abstract IReadOnlyDictionary<string, Vector3> Waypoints { get; }
            public abstract float WaypointRadius(Scenario.Node node);
            public abstract void SetRunning(bool running);
            public abstract bool InEndpointRoom(string waypoint);
        }

        [SerializeField] Headset headset;
        enum Stage { Briefing, Running, Finished }

        Scenario scenario;
        StudyRun run;
        StudyWorld world;
        Camera view;
        CharacterController character;
        TextMesh headsetPanel;
        Stage stage;
        float startTime, nextSample, yaw, pitch, lowMotionTime;
        Vector3 previousPosition, motionOrigin;
        string activeRoom, currentNode, saveMessage;
        bool hazardStarted, carryingExtinguisher, ducking, exposed;
        float lastSmokeSample, trappedSince;
        StudyDashboard dashboard;
        Dictionary<string, Vector3> runPositions;

        bool IsHeadset => headset != null;
        IReadOnlyDictionary<string, Vector3> Positions => stage == Stage.Running ? runPositions :
            IsHeadset ? headset.Waypoints : world.DesktopPositions;
        Transform Head => view.transform;
        float Elapsed => Mathf.Max(0, Time.unscaledTime - startTime);

        void Start()
        {
            scenario = Scenario.Load();
            view = IsHeadset ? headset.View : GetComponent<Camera>();
            if (!view) throw new InvalidOperationException("The study needs a desktop or headset camera.");
            view.nearClipPlane = .05f;
            world = new StudyWorld(scenario, transform, IsHeadset);
            if (IsHeadset)
            {
                headsetPanel = StudyWorld.Label("Study status", Head, new Vector3(0, -.14f, 1.3f), "", .033f, Color.white);
                headsetPanel.transform.localRotation = Quaternion.identity;
                headsetPanel.anchor = TextAnchor.MiddleCenter;
                headsetPanel.alignment = TextAlignment.Center;
            }
            else
            {
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = new Color(.035f, .06f, .08f);
                var player = new GameObject("Desktop participant") {layer = LayerMask.NameToLayer("Ignore Raycast")};
                character = player.AddComponent<CharacterController>();
                character.height = 1.8f;
                character.radius = .24f;
                character.center = new Vector3(0, .9f, 0);
                Head.SetParent(player.transform);
                dashboard = new StudyDashboard();
                ResetDesktop();
            }
        }

        void ResetDesktop()
        {
            character.enabled = false;
            character.transform.position = Positions[scenario.start] + Vector3.up * .02f;
            character.enabled = true;
            Head.localPosition = new Vector3(0, 1.66f, 0);
            yaw = 90;
            pitch = 0;
            Head.localRotation = Quaternion.Euler(pitch, yaw, 0);
        }

        float countdown=-1;
        void Update()
        {
            if (world == null) return;
            var keys = Keyboard.current;
            if (stage != Stage.Running)
            {
                if (IsHeadset)
                {
                    bool ready = headset.Ready && headset.Tracked;
                    bool atStart = ready && At(scenario.start) && headset.InEndpointRoom(scenario.start);
                    headsetPanel.text = !ready ? headset.SetupMessage : !atStart ? "Walk to the marked start position." :
                        !headset.FacingStartDirection ? "Face the hall junction." :
                        stage == Stage.Finished ? $"Run ended\n{saveMessage}\nPress A to start a new run." :
                        "ExitReady\nPress A to begin. Press B at any time to stop.";
                    if (ready && headset is QuestStudyRig setup)
                        headsetPanel.text=Drills.Names[(int)setup.Selected]+"\n"+Drills.Goals[(int)setup.Selected]+"\n"+
                            setup.FireHint+headsetPanel.text+"\nX home   ·   Y recalibrate";
                    world.ShowStart(ready ? Positions[scenario.start] : null);
                    if(!atStart || !headset.FacingStartDirection || headset.StopPressed) countdown=-1;
                    else if(countdown<0 && headset.StartPressed) countdown=Time.unscaledTime+3;
                    if(countdown>=0)
                    {
                        float remaining=countdown-Time.unscaledTime;
                        if(remaining<=0) { countdown=-1; Begin(); }
                        else headsetPanel.text="Get ready\n"+Mathf.CeilToInt(remaining);
                    }
                }
                return;
            }

            if (IsHeadset ? headset.StopPressed : keys?.escapeKey.wasPressedThisFrame == true)
            {
                Finish("stopped");
                return;
            }
            if (!IsHeadset) MoveDesktop(keys);

            float time = Elapsed;
            bool tracking = !IsHeadset || headset.Tracked;
            if (!tracking)
            {
                run.trackingLosses++;
                Record(time, "tracking_lost");
                Finish("tracking_lost");
                return;
            }
            if (time >= scenario.timeLimitSeconds)
            {
                Finish("timed_out");
                return;
            }
            if (world.ActiveDrill!=Drill.Doors && !hazardStarted && (world.ActiveDrill==Drill.Blocked ?
                time>=4 || At(scenario.alarm) || At(world.FireNode) || At(scenario.exit) : time>=scenario.fireAtSeconds)) Ignite(time);
            Equipment(time, keys);
            if (IsHeadset && hazardStarted) TrackSmoke(time);
            if (IsHeadset)
            {
                if (hazardStarted && run.blockedNode!=null && run.detourAt<0 && At(world.DetourNode))
                {
                    run.detourAt=time;
                    Record(time,"detour_reached",world.DetourNode);
                }
                if (world.CountGate(Head,run)) Record(time,"gate_counted",run.doorsPassed.ToString());
                if (world.OccupantSafe && !run.occupantSafe)
                {
                    run.occupantSafe=true; run.occupantAt=time;
                    Record(time,"occupant_at_exit");
                }
                string cue=world.DoorCue ?? world.Objective(run);
                string smoke=hazardStarted && headsetPanel.gameObject.activeSelf ? headsetPanel.text : "";
                headsetPanel.gameObject.SetActive(true);
                headsetPanel.text=DrillReview.Checklist(world.ActiveDrill,run,scenario.timeLimitSeconds-time)
                    +(string.IsNullOrEmpty(cue) ? "" : "\n"+cue)+(smoke.Length==0 ? "" : "\n"+smoke);
            }

            if (time >= nextSample)
            {
                Sample(time);
                nextSample = time + 1f / scenario.sampleHz;
            }
            if (IsHeadset ? run.coolOpened : At(scenario.exit))
            {
                Sample(time);
                if(IsHeadset && currentNode!=scenario.exit)
                {
                    run.Visit(scenario.exit);
                    Record(time,"waypoint",scenario.exit);
                }
                Finish(world.DrillOutcome(run));
                return;
            }
            if (!hazardStarted || !world.Trapped(Head.position,runPositions)) trappedSince=-1;
            else if (trappedSince<0) trappedSince=time;
            else if (time-trappedSince>=2f)
            {
                Sample(time);
                Finish("trapped");
            }
        }

        void MoveDesktop(Keyboard keys)
        {
            if (keys == null) return;
            Vector2 look = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
            look += new Vector2((keys.rightArrowKey.isPressed ? 1 : 0) - (keys.leftArrowKey.isPressed ? 1 : 0),
                (keys.upArrowKey.isPressed ? 1 : 0) - (keys.downArrowKey.isPressed ? 1 : 0)) *
                (470 * Time.unscaledDeltaTime);
            yaw += look.x * .16f;
            pitch = Mathf.Clamp(pitch - look.y * .16f, -82, 82);
            Head.localRotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 input = new((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), 0,
                (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            var step = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(input, 1);
            character.Move((step * 2.05f + Vector3.down * 2.5f) * Time.unscaledDeltaTime);
        }

        void Begin()
        {
            if (!IsHeadset) ResetDesktop();
            runPositions = new Dictionary<string, Vector3>(Positions);
            world.ActiveDrill=headset is QuestStudyRig picker ? picker.Selected : Drill.Standard;
            world.Tabletop=headset is QuestStudyRig layoutRig ? layoutRig.TableSpot : null;
            world.CustomFire=headset is QuestStudyRig sourceRig ? sourceRig.FireSpot : null;
            world.AutoCourse=headset is QuestStudyRig autoRig && autoRig.Automatic;
            world.ConfigureRoute(runPositions);
            if(headset is QuestStudyRig nav) world.NavigationRooms=nav.DrillRooms();
            world.Prepare(runPositions);
            run = StudyRun.Begin(scenario, runPositions, IsHeadset, IsHeadset ? headset.LayoutId : "desktop-v1",
                IsHeadset ? headset.WaypointRadius : null);
            if (headset is QuestStudyRig quest) run.roomMode = quest.RoomMode;
            run.firePlacement=headset is QuestStudyRig source ? source.PlacementKey : "";
            run.drill=Drills.Names[(int)world.ActiveDrill];
            run.protocol=IsHeadset ? "exit-trigger-v3" : "controller-v2";
            if (world.ActiveDrill==Drill.Blocked)
            {
                run.initialRoute=run.optimalRoute;
                run.blockedNode=world.FireNode;
                run.detourNode=world.DetourNode;
            }
            startTime = Time.unscaledTime;
            nextSample = 1f / scenario.sampleHz;
            lowMotionTime = 0;
            previousPosition = motionOrigin = Head.position;
            activeRoom = "";
            currentNode = "";
            hazardStarted = carryingExtinguisher = leftHolder = false;
            stage = Stage.Running;
            if (IsHeadset)
            {
                headset.SetRunning(true);
                headsetPanel.gameObject.SetActive(false);
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            Record(0, "run_started");
            ducking = exposed = false;
            trappedSince=-1;
            if (headset is QuestStudyRig rig)
            {
                run.standingHeight = Mathf.Clamp(Head.position.y-runPositions[scenario.start].y,.75f,2.3f);
                run.rooms=rig.RoomReferences();
                if (world.ActiveDrill==Drill.Doors)
                {
                    run.blockedNode=world.FireNode;

                }
                else world.PrepareSmoke(rig.RoomFor(world.FireNode));
                world.PrepareGates(run,runPositions);
                world.PrepareDoors(runPositions,rig);
            }
            if (world.ActiveDrill!=Drill.Doors && scenario.fireAtSeconds <= 0 && world.ActiveDrill!=Drill.Blocked) Ignite(0);
            Sample(0);
        }

        void Ignite(float time)
        {
            hazardStarted = true;
            lastSmokeSample = run.fireAt = time;
            if (world.ActiveDrill==Drill.Blocked)
            {
                run.closureAt=time;
                world.CloseRoute(run,runPositions);
                Record(time,"route_closed",world.FireNode);
            }
            world.StartHazard();
            Record(time, "fire_started", world.SourceLabel);
        }

        void TrackSmoke(float time)
        {
            float dt = time-lastSmokeSample;
            lastSmokeSample = time;
            float height = Head.position.y-runPositions[scenario.start].y;
            bool low = height < run.standingHeight*(ducking ? .87f : .81f);
            if (low != ducking)
            {
                ducking = low;
                if (low && run.firstDuckAt<0) run.firstDuckAt=time;
                Record(time,low ? "duck_started" : "duck_ended");
            }
            if (low) run.duckSeconds+=dt;
            bool reached = world.SpreadSmoke(Head,time-run.fireAt,run.standingHeight,out float bottom);
            bool inside = reached && Head.position.y >= bottom;
            if (inside) run.smokeSeconds+=dt;
            else if (reached && low) run.belowSmokeSeconds+=dt;
            if (inside!=exposed)
            {
                exposed=inside;
                Record(time,inside ? "smoke_entered" : "smoke_cleared");
            }
            headsetPanel.gameObject.SetActive(reached);
            if (reached) headsetPanel.text = inside ? "SIMULATED SMOKE  ·  Lower your head if comfortable" :
                "Below simulated smoke";
        }

        bool At(string id)
        {
            var node = Array.Find(scenario.nodes, n => n.id == id);
            float radius = IsHeadset ? headset.WaypointRadius(node) : node.radius;
            return Scenario.HorizontalDistance(Head.position, Positions[id]) <= radius;
        }

        void Sample(float time)
        {
            var room = IsHeadset ? headset.Room : StudyWorld.DesktopRoom(Head.position);
            if (room != activeRoom)
            {
                activeRoom = room;
                Record(time, "room_entered", room);
            }
            foreach (var node in scenario.nodes)
            {
                if (node.id == currentNode || !At(node.id)) continue;
                currentNode = node.id;
                run.Visit(node.id);
                Record(time, "waypoint", node.id);
                break;
            }
            float delta = Scenario.HorizontalDistance(previousPosition, Head.position);
            if (delta < .75f) run.walkedMeters += delta;
            previousPosition = Head.position;
            if (run.firstMotionAt < 0 && Scenario.HorizontalDistance(motionOrigin, Head.position) >= .25f)
                run.firstMotionAt = time;
            if (delta > .025f) lowMotionTime = time;
            else if (time - lowMotionTime >= 1 && run.entries.Count > 0)
            {
                var lastSample = run.entries.FindLast(entry => entry.kind == "pose");
                run.stationarySeconds += Mathf.Max(0, time - Mathf.Max(lastSample.t, lowMotionTime + 1));
            }
            Record(time, "pose");
            if (headset is QuestStudyRig rig) rig.CaptureFrame(world,run,time,carryingExtinguisher);
        }

        bool leftHolder;
        struct InputHand
        {
            public bool left, valid, grip, spray, press;
            public Ray aim;
            public OVRInput.Controller Controller => left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            public string Side => left ? "left" : "right";
        }

        InputHand ReadHand(bool left, Keyboard keys)
        {
            var hand = new InputHand { left=left };
            if (!IsHeadset)
            {
                hand.valid=!left;
                hand.aim=new Ray(Head.position,Head.forward);
                hand.grip=!left && keys?.eKey.isPressed==true;
                hand.press=!left && keys?.eKey.wasPressedThisFrame==true;
                hand.spray=!left && Mouse.current?.leftButton.isPressed==true;
                return hand;
            }
            hand.aim=left ? headset.LeftAim : headset.Aim;
            hand.valid=OVRInput.GetControllerPositionTracked(hand.Controller) &&
                OVRInput.GetControllerOrientationTracked(hand.Controller);
            var trigger=left ? OVRInput.RawButton.LIndexTrigger : OVRInput.RawButton.RIndexTrigger;
            hand.grip=hand.valid && OVRInput.Get(left ? OVRInput.RawButton.LHandTrigger : OVRInput.RawButton.RHandTrigger);
            hand.spray=hand.valid && OVRInput.Get(trigger);
            hand.press=hand.valid && OVRInput.GetDown(trigger);
            return hand;
        }

        static bool FreeToInteract(bool holding, bool ownerLeft, bool handLeft) => !holding || ownerLeft!=handLeft;
        static bool ChooseLeft(bool rightGrab, bool leftGrab) => leftGrab && !rightGrab;

#if UNITY_EDITOR
        public static void CheckDrillInput()
        {
            if (!FreeToInteract(true,false,true) || !FreeToInteract(true,true,false) ||
                FreeToInteract(true,true,true) || FreeToInteract(true,false,false) ||
                !ChooseLeft(false,true) || ChooseLeft(true,true) || ChooseLeft(true,false))
                throw new InvalidOperationException("Controller ownership check failed.");
            Drills.Check();
            QuestStudyRig.CheckAutomatic();
            Debug.Log("ExitReady input and drill checks passed.");
        }
#endif

        void Equipment(float time, Keyboard keys)
        {
            var right=ReadHand(false,keys);
            var left=ReadHand(true,keys);
            if(IsHeadset)
            {
                bool Free(InputHand h)=>h.valid && !h.grip && FreeToInteract(carryingExtinguisher,leftHolder,h.left);
                world.CheckDoors(Head,run,time,headset.InEndpointRoom(scenario.exit),
                    Free(right),right.aim.origin,right.press,Free(left),left.aim.origin,left.press,
                    (kind,detail)=>Record(time,kind,detail),
                    (isLeft,hot)=>StartCoroutine(Pulse(isLeft ? left : right,hot)));
                if(world.ActiveDrill==Drill.Doors || run.coolOpened) return;
                if(world.DoorCue!=null)
                {
                    if(Free(right) && world.NearPad(right.aim.origin)) right.press=false;
                    if(Free(left) && world.NearPad(left.aim.origin)) left.press=false;
                }
            }
            var owner=leftHolder ? left : right;
            bool dropped=carryingExtinguisher && !owner.grip;
            if (dropped)
            {
                carryingExtinguisher=false;
                Record(time,"extinguisher_released",owner.Side);
                if(IsHeadset) OVRInput.SetControllerVibration(0,0,owner.Controller);
            }
            bool nearR=!carryingExtinguisher && right.valid && world.CanGrab(right.aim);
            bool nearL=!carryingExtinguisher && left.valid && world.CanGrab(left.aim);
            bool grabbed=(nearR && right.grip) || (nearL && left.grip);
            if (grabbed)
            {
                leftHolder=ChooseLeft(nearR && right.grip,nearL && left.grip);
                owner=leftHolder ? left : right;
                if (run.extinguisherAt<0) run.extinguisherAt=time;
                carryingExtinguisher=true;
                Record(time,"extinguisher_taken",owner.Side);
            }
            bool spraying=world.Spraying, outBefore=world.Suppressed, empty=world.Empty;
            int before=world.Ignitions;
            world.Step(owner.aim,Head,carryingExtinguisher,owner.spray,dropped && !grabbed,nearR || nearL);
            world.DrillTick(Head,time);
            if (world.PetSafe && !run.petSafe) { run.petSafe=true; Record(time,"pet_at_exit"); }
            if (world.Ignitions>before) Record(time,"fire_spread",world.Ignitions.ToString());
            if (spraying!=world.Spraying) Record(time,world.Spraying ? "spray_started" : "spray_stopped",owner.Side);
            if (!empty && world.Empty) Record(time,"extinguisher_empty",$"{world.Burning} burning spots");
            if (!outBefore && world.Suppressed)
                Record(time,world.ActiveDrill==Drill.Kitchen ? "pan_fire_out" : "extinguisher_used",world.SourceLabel);
            if (IsHeadset && (grabbed || spraying!=world.Spraying))
            {
                if (grabbed && !world.Spraying) StartCoroutine(Pulse(owner));
                else OVRInput.SetControllerVibration(.6f,world.Spraying ? .2f : 0,owner.Controller);
            }
            UseFreeHand(right,time);
            UseFreeHand(left,time);
        }

        void UseFreeHand(InputHand hand,float time)
        {
            if (!hand.press || !FreeToInteract(carryingExtinguisher,leftHolder,hand.left)) return;
            string target=world.ActionTarget(hand.aim);
            if (target=="alarm" && run.alarmAt<0)
            {
                run.alarmAt=time;
                world.ActivateAlarm();
                Record(time,"alarm",hand.Side);
            }
            else if (target=="occupant" && world.Assist())
            {
                run.assisted=true;
                Record(time,"occupant_alerted",hand.Side);
            }
            else
            {
                string action=world.ExtraAction(target);
                if (action==null) return;
                if (world.ActiveDrill==Drill.Kitchen) run.kitchenActions+=action+" ";
                Record(time,action,hand.Side);
            }
            if(IsHeadset) StartCoroutine(Pulse(hand));
        }

        System.Collections.IEnumerator Pulse(InputHand hand, bool hot=false)
        {
            OVRInput.SetControllerVibration(hot ? 1f : .65f,hot ? .95f : .55f,hand.Controller);
            yield return new WaitForSecondsRealtime(hot ? .38f : .1f);
            if (stage!=Stage.Running || !world.Spraying || leftHolder!=hand.left)
                OVRInput.SetControllerVibration(0,0,hand.Controller);
        }

        void Record(float time, string kind, string detail = "") => run.Record(time, kind, detail, activeRoom, Head);

        void Finish(string outcome)
        {
            if (stage != Stage.Running) return;
            stage = Stage.Finished;
            if (headset is QuestStudyRig rig && view) rig.CaptureFrame(world,run,Elapsed,carryingExtinguisher);
            world.ClearEffects();
            if (IsHeadset) OVRInput.SetControllerVibration(0,0,OVRInput.Controller.Touch);
            float time = Elapsed;
            if (view) Record(time, outcome);
            run.Complete(time, outcome);
            if(IsHeadset) DrillReview.Grade(world.ActiveDrill,run);
            SaveRun();
            if (IsHeadset)
            {
                headset.SetRunning(false);
                if (headset is QuestStudyRig quest) quest.ShowResults(saveMessage, run);
                headsetPanel.gameObject.SetActive(true);
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                dashboard.Show(run);
            }
        }

        void SaveRun()
        {
            try
            {
                run.Save();
                saveMessage = "Run saved locally.";
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                saveMessage = "Save failed.";
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Finish("application_paused");
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) Finish("focus_lost");
        }

        void OnDisable()
        {
            Finish("session_ended");
            world?.Dispose();
        }

        void OnGUI()
        {
            if (IsHeadset || dashboard == null) return;
            if (stage == Stage.Running)
                dashboard.Crosshair();
            else
                dashboard.Draw(stage == Stage.Briefing, saveMessage, Begin, () => stage = Stage.Briefing, SaveRun);
        }
    }
}
