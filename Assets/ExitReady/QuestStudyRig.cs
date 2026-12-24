using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace ExitReady
{
    [DefaultExecutionOrder(-20)]
    public sealed partial class QuestStudyRig : EvacuationStudy.Headset
    {
        const float MinimumWaypointSpacing = .75f;
        [SerializeField] OVRCameraRig rig;
        [SerializeField] MRUK scan;

        [Serializable]
        sealed class PlacedPoint
        {
            public string key, room;
            public Vector3 local;
        }

        [Serializable]
        sealed class Layout
        {
            public string scenario, id;
            public bool compactZones;
            public List<PlacedPoint> points = new();
        }

        readonly Dictionary<string, Vector3> points = new();
        readonly Dictionary<string, float> radii = new();
        readonly List<GameObject> markers = new();
        Layout layout;
        Scenario scenario;
        string[] keys, labels;
        string status = "Waiting for Quest passthrough.";
        string savePath, placementError;
        bool scanReady, loading, inRun, ready, startPressed;
        enum Page { Home, Setup, History, Capture, Confirm, Trapped, Drills }
        internal Drill Selected {get;private set;}
        int drillChoice;
        void DrawDrills()
        {
            status="<color=#66FFD3>SELECT DRILL</color>\n\n"+
                string.Join("\n",Drills.Names.Select((n,i)=>i==drillChoice ? $"<color=#66FFD3>▶  {n}</color>" : n))+
                "\n\n"+Drills.Goals[drillChoice]+"\nUp/down browse   ·   A select   ·   B cancel";
        }
        Page page;
        bool single = true, rescan;
        int selection = 7, review;
        readonly List<TextMesh> furniture = new();
        string scanSummary = "";
        const MRUKAnchor.SceneLabels Furnishings = MRUKAnchor.SceneLabels.TABLE |
            MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.STORAGE | MRUKAnchor.SceneLabels.BED;

        public MRUKRoom FireRoom => RoomFor(scenario.fire);
        internal MRUKRoom RoomFor(string id) => scan.Rooms.FirstOrDefault(r =>
            r.Anchor.Uuid.ToString()==layout.points.Find(p=>p.key==id)?.room);
        internal MRUKRoom[] DrillRooms() => scan.Rooms.Where(r=>layout.points.Any(p=>
            p.room==r.Anchor.Uuid.ToString())).ToArray();

        internal Vector3? TableSpot => onTable ? FireSpot : null;
        internal Vector3? FireSpot => firePreview && FireRoom ? FireRoom.transform.TransformPoint(localSource) : null;
        internal string PlacementKey => !FireSpot.HasValue ? "" :
            (onTable ? "table" : "floor")+Vector3Int.RoundToInt(localSource*10);
        Vector3 localSource;
        bool onTable, chosen;
        TextMesh firePreview;
        bool VaryFire => Selected==Drill.Standard || Selected==Drill.Kitchen ||
            Selected==Drill.Assist || Selected==Drill.Pet || Selected==Drill.Electrical;
        internal string FireHint => !VaryFire ? "" :
            "Fire: "+(onTable ? "table" : FireSpot.HasValue ? "floor" : "Route A")+
            "   L trigger shuffle / R reset"+(Selected==Drill.Electrical ? "" : " or aim at table")+"\n";

        void ClearSource()
        {
            if(firePreview) Destroy(firePreview.gameObject);
            firePreview=null;
            chosen=onTable=false;
        }

        bool ClearSpot(Vector3 p) => points.All(kv=>kv.Key==scenario.fire ||
            Scenario.HorizontalDistance(p,kv.Value)>=(kv.Key==scenario.exit || kv.Key==scenario.start ? 1.25f : .72f));

        IEnumerable<Vector3> Tables(MRUKRoom room)
        {
            if(Selected==Drill.Electrical) yield break;
            foreach (var a in room.Anchors)
            {
                if (!a.HasAnyLabel(MRUKAnchor.SceneLabels.TABLE)) continue;
                var t=a.transform;
                Vector3 top;
                if (a.VolumeBounds is Bounds box)
                {
                    var b=box.center;
                    int axis=0;
                    for (int i=1;i<3;i++)
                        if (Mathf.Abs(t.localToWorldMatrix.GetColumn(i).y)>Mathf.Abs(t.localToWorldMatrix.GetColumn(axis).y)) axis=i;
                    if (Mathf.Abs(t.localToWorldMatrix.GetColumn(axis).normalized.y)<.95f ||
                        box.size[(axis+1)%3]<1.1f || box.size[(axis+2)%3]<1.1f) continue;
                    b[axis]+=Mathf.Sign(t.localToWorldMatrix.GetColumn(axis).y)*box.extents[axis];
                    top=t.TransformPoint(b);
                }
                else if (a.PlaneRect is Rect plane && Mathf.Abs(t.forward.y)>.95f && Mathf.Min(plane.width,plane.height)>=1.1f)
                    top=t.TransformPoint(plane.center);
                else continue;
                float height=top.y-points[scenario.fire].y;
                if(height>=.45f && height<=1.25f && ClearSpot(top) && room.IsPositionInRoom(top,false))
                    yield return top;
            }
        }

        void PickSource(bool manual, bool shuffle)
        {
            var room=FireRoom;
            var previous=FireSpot;
            ClearSource();
            chosen=true;
            if(!room) return;
            var origin=points[scenario.fire];
            void Choose(Vector3 p,bool table)
            {
                localSource=room.transform.InverseTransformPoint(p);
                onTable=table;
                firePreview=StudyWorld.Label("Fire preview",transform,Vector3.zero,"FIRE",.075f,new Color(1,.47f,.18f));
            }
            if(!shuffle)
            {
                foreach(var top in Tables(room).OrderBy(t=>Scenario.HorizontalDistance(t,origin)))
                {
                    var delta=top-Aim.origin;
                    if(manual ? delta.magnitude>3 || Vector3.Angle(delta,Aim.direction)>15 :
                        Scenario.HorizontalDistance(top,origin)>1.6f) continue;
                    Choose(top,true);
                    return;
                }
                if(manual) return;
            }
            for(int i=0;i<64;i++)
            {
                var offset=UnityEngine.Random.insideUnitCircle*1.45f;
                if(offset.magnitude<.65f) continue;
                var p=origin+new Vector3(offset.x,0,offset.y);
                if(previous.HasValue && Scenario.HorizontalDistance(p,previous.Value)<.5f) continue;
                if(!ClearSpot(p) || !room.IsPositionInRoom(p,false) ||
                    room.IsPositionInSceneVolume(p+Vector3.up*.32f,.32f)) continue;
                bool inside=true;
                foreach(var dir in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                    inside &= room.IsPositionInRoom(p+dir*.36f,false);
                if(!inside) continue;
                Choose(p,false);
                return;
            }
        }

        void ShowFurniture()
        {
            if(autoSetup) { scanSummary="Single room  /  Choose exit"; return; }
            foreach (var room in scan.Rooms)
            foreach (var anchor in room.Anchors)
            {
                if (!anchor.HasAnyLabel(Furnishings)) continue;
                var label = StudyWorld.Label("MRUK furniture",transform,Vector3.zero,
                    anchor.Label.ToString().Replace('_',' '),.045f,new Color(.96f,.81f,.43f));
                label.transform.position = anchor.GetAnchorCenter() + Vector3.up*.18f;
                furniture.Add(label);
            }
            scanSummary = $"MRUK  ·  {scan.Rooms.Count} rooms  ·  {furniture.Count} furniture anchors";
        }
        string[] files;
        string notice = "";
        public string RoomMode => single ? "Single room" : "Multi-room";
        readonly string[] options = { "", "", "Manual setup / saved layout", "Scan a new room", "Rescan existing space",
            "Run dashboard", "Replay runs", "Single room / point to exit" };

        public override Camera View => rig.centerEyeAnchor.GetComponent<Camera>();
        public override bool Tracked => OVRManager.hasVrFocus && OVRManager.hasInputFocus &&
            OVRManager.IsInsightPassthroughInitialized() &&
            OVRPlugin.GetNodePositionTracked(OVRPlugin.Node.EyeCenter);
        public override bool Ready => ready;
        public override bool StartPressed => startPressed;
        public override bool StopPressed => OVRInput.GetDown(OVRInput.RawButton.B);
        public override Ray LeftAim => new(rig.leftControllerAnchor.position,rig.leftControllerAnchor.forward);
        public override Ray Aim => new(rig.rightControllerAnchor.position, rig.rightControllerAnchor.forward);
        public override string SetupMessage => page == Page.Setup && !loading ?
            scanSummary + "\n" + status + "\nX home" : status;
        public override IReadOnlyDictionary<string, Vector3> Waypoints => points;
        public override float WaypointRadius(Scenario.Node node) =>
            radii.TryGetValue(node.id, out float radius) ? radius : node.radius;
        public override string LayoutId => layout?.id;
        public override bool FacingStartDirection => Vector3.Angle(
            Vector3.ProjectOnPlane(View.transform.forward, Vector3.up),
            Vector3.ProjectOnPlane(points[scenario.alarm] - points[scenario.start], Vector3.up)) < 38;

        public override string Room
        {
            get
            {
                var room = RoomAt(View.transform.position);
                if (!room) return "unmapped";
                var rooms = layout.points.Select(p => p.room).Distinct().ToList();
                int index = rooms.IndexOf(room.Anchor.Uuid.ToString());
                return index < 0 ? "unmapped" : $"Room {index + 1}";
            }
        }

        public override bool InEndpointRoom(string waypoint)
        {
            var room = RoomAt(View.transform.position);
            return room && layout.points.Find(p => p.key == waypoint)?.room == room.Anchor.Uuid.ToString();
        }

        MRUKRoom RoomAt(Vector3 position)
        {
            var current = scan.GetCurrentRoom();
            if (current && current.IsPositionInRoom(position, testVerticalBounds: false)) return current;
            return scan.Rooms.FirstOrDefault(room => room.IsPositionInRoom(position, testVerticalBounds: false));
        }

        void Start()
        {
            scenario = Scenario.Load();
            keys = scenario.nodes.Select(n => n.id).Concat(new[] {"alarm_prop", "extinguisher_prop"}).ToArray();
            labels = scenario.nodes.Select(n => n.label).Concat(new[] {"Virtual alarm", "Virtual extinguisher"}).ToArray();
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Color.clear;
            View.allowHDR = false;
            Home();
        }

        void Home(string message = "")
        {
            scanReady = false;
            ResetLayout();
            page = Page.Home;
            notice = message;
            DrawHome();
        }

        void DrawHome()
        {
            options[0] = "Mode   /   " + RoomMode;
            options[1] = "Drill   /   " + Drills.Names[(int)Selected];
            status = "<color=#66FFD3>EXITREADY    /    TRAINING</color>\n\n" +
                string.Join("\n", options.Select((item, i) => i == selection ?
                    $"<color=#66FFD3>▶  {item}</color>" : item)) +
                "\n\nLeft stick up/down   ·   A select or switch mode\n" + notice;
        }

        void Menu(bool pressed)
        {
            if (StopPressed) { Home(); return; }
            if (page==Page.Trapped && !pressed) return;
            int step = OVRInput.GetDown(OVRInput.Button.PrimaryThumbstickDown) ? 1 :
                OVRInput.GetDown(OVRInput.Button.PrimaryThumbstickUp) ? -1 : 0;
            if (page==Page.Drills)
            {
                int count=Drills.Names.Length;
                drillChoice=(drillChoice+step+count)%count;
                if (pressed)
                {
                    Selected=(Drill)drillChoice;
                    selection=single ? 7 : 2;
                    Home(Drills.Goals[drillChoice]);
                }
                else if (step!=0) DrawDrills();
                return;
            }
            if (page == Page.History)
            {
                if (reviewRun!=null && OVRInput.GetDown(OVRInput.RawButton.Y))
                {
                    if (comparing) DrawRun();
                    else
                    {
                        comparing=true;
                        comparisonIndex=review;
                        StartCoroutine(ChooseComparison(++comparisonToken,0));
                    }
                    return;
                }
                if(comparing)
                {
                    if(step!=0) StartCoroutine(ChooseComparison(++comparisonToken,step));
                    return;
                }
                if (reviewRun!=null && (pressed || OVRInput.GetDown(OVRInput.RawButton.X)))
                {
                    if (pressed) OpenReplay(false,Pose.identity);
                    else OpenGhost();
                    return;
                }
                if (step != 0 && files.Length > 0)
                {
                    review = (review + step + files.Length) % files.Length;
                    DrawRun();
                }
                return;
            }
            if (page == Page.Capture || page == Page.Confirm)
            {
                if (pressed)
                {
                    if (page == Page.Capture) Capture();
                    else { single=true; BeginSetup(true,true); }
                }
                return;
            }
            if (page != Page.Trapped && step != 0)
            {
                selection = (selection + step + options.Length) % options.Length;
                notice = "";
                DrawHome();
            }
            if (!pressed) return;
            switch (selection)
            {
                case 0: single = !single; selection = single ? 7 : 2; notice = ""; DrawHome(); break;
                case 1: drillChoice=(int)Selected; page=Page.Drills; DrawDrills(); break;
                case 7: single=true; BeginSetup(true,true); break;
                case 2: BeginSetup(false); break;
                case 3:
                case 4:
                    rescan = selection == 4;
                    page = Page.Capture;
                    status = (rescan ? "Rescan   /   Update your existing space" : "New scan   /   Add your room") +
                        "\nFollow Quest Space Setup and save your changes.\nA open Space Setup   ·   B back";
                    break;
                case 5:
                case 6:
                    try
                    {
                        files = Directory.Exists(StudyRun.Folder) ? Directory.GetFiles(StudyRun.Folder, "*.json")
                            .OrderByDescending(File.GetLastWriteTimeUtc).ToArray() : Array.Empty<string>();
                        review = 0;
                        page = Page.History;
                        DrawRun();
                    }
                    catch (Exception e) { Debug.LogException(e); Home("Could not read saved runs."); }
                    break;
            }
        }

        bool comparing;
        int comparisonIndex,comparisonToken;

        System.Collections.IEnumerator ChooseComparison(int token,int direction)
        {
            if(files.Length<2)
            {
                status="Only one saved run. Finish another drill to compare.\nY details   ·   B home";
                yield break;
            }
            int best=6, bestIndex=-1;
            StudyRun match=null;
            status="Finding another saved run…  Y cancels";
            int origin=direction==0 ? review : comparisonIndex;
            for(int offset=1;offset<files.Length;offset++)
            {
                if(token!=comparisonToken || page!=Page.History || !comparing) yield break;
                int i=(origin+offset*(direction==0 ? 1 : direction)+files.Length)%files.Length;
                if(i==review) continue;
                try
                {
                    var candidate=StudyRun.Open(files[i]);
                    int rank=RunComparison.Rank(reviewRun,candidate);
                    if(rank<best)
                    {
                        best=rank;
                        match=candidate;
                        bestIndex=i;
                    }
                }
                catch(Exception error) { Debug.LogWarning(error.Message); }
                if(match!=null && (direction!=0 || best==0)) break;
                yield return null;
            }
            if(token!=comparisonToken || page!=Page.History || !comparing) yield break;
            if(match==null)
            {
                status="Other saved files could not be read.\nY details   ·   B home";
                yield break;
            }
            comparisonIndex=bestIndex;
            status=RunComparison.Compare(reviewRun,match,review,bestIndex);
        }
        void DrawRun()
        {
            comparisonToken++;
            comparing=false;
            reviewRun=null;
            if (files.Length == 0) { status = "Run dashboard\nNo saved runs yet.\nB back"; return; }
            string footer = "\nA map   X ghost   Y compare   Up/down runs   B home";
            try
            {
                var r = reviewRun = StudyRun.Open(files[review]);
                string TimeOf(float t) => t < 0 ? "—" : $"{t:0.0}s";
                string mode = r.roomMode ?? (r.mode == "quest" ? "Multi-room" : r.mode);
                status = $"<color=#66FFD3>RUN {review + 1} / {files.Length}    ·    {mode}</color>\n" +
                    $"{r.drill ?? "Standard Assessment"}   ·   {DateTime.Parse(r.utcStarted).ToLocalTime():MMM d  HH:mm}\n" +
                    $"{r.result.Replace('_',' ')}{(r.assisted ? "  ·  Occupant alerted" : "")}\n" +
                    $"Time  {r.duration:0.0}s     Distance  {r.walkedMeters:0.0} m\n" +
                    $"First move  {TimeOf(r.firstMotionAt)}     Still  {r.stationarySeconds:0.0}s\n" +
                    $"Fire  {TimeOf(r.fireAt)}     Alarm  {TimeOf(r.alarmAt)}\n" +
                    $"Extinguisher  {TimeOf(r.extinguisherAt)}     Backtracks  {r.backtracks}\n" +
                    $"Optimal route  {(r.matchedOptimalRoute ? "Yes" : "No")}     Tracking losses  {r.trackingLosses}" +
                    (r.standingHeight > 0 ? $"\nDuck  {r.duckSeconds:0.0}s   ·   In smoke  {r.smokeSeconds:0.0}s" +
                        $"\nFirst duck  {TimeOf(r.firstDuckAt)}   ·   Below smoke  {r.belowSmokeSeconds:0.0}s" : "") +
                    RunComparison.Detail(r) + (string.IsNullOrEmpty(r.grade) ? "" :
                        $"\n{r.score}/100  {r.grade}   Exit check {TimeOf(r.exitCheckedAt)}") + footer;
            }
            catch (Exception e) { Debug.LogWarning(e.Message); status = "Unreadable run record" + footer; }
        }

        StudyRun reviewRun;
        QuestReplay replay;
        MRUKRoom[] replayRooms;
        string reviewText;

        public StudyRun.RoomReference[] RoomReferences() => scan.Rooms
            .Where(r=>layout.points.Any(p=>p.room==r.Anchor.Uuid.ToString()))
            .Select(r=>new StudyRun.RoomReference { uuid=r.Anchor.Uuid.ToString(),
                position=r.transform.position, rotation=r.transform.rotation }).ToArray();

        internal void CaptureFrame(StudyWorld world,StudyRun run,float time,bool held)
        {
            bool tracked=OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch) &&
                OVRInput.GetControllerOrientationTracked(OVRInput.Controller.RTouch);
            world.Capture(run,time,rig.rightControllerAnchor,tracked,held,rig.leftControllerAnchor);
        }

        void OpenReplay(bool ghost, Pose pose)
        {
            reviewText=status;
            status="";
            replay=new QuestReplay(reviewRun,View.transform,ghost,pose);
        }

        bool AlignRooms(out Pose pose)
        {
            pose=Pose.identity;
            for(int i=0;i<replayRooms.Length;i++)
            {
                var room=replayRooms[i];
                if (!room) return false;
                var saved=reviewRun.rooms[i];
                if (i==0)
                {
                    var delta=room.transform.rotation*Quaternion.Inverse(saved.rotation);
                    pose=new Pose(room.transform.position-delta*saved.position,delta);
                }
                if (Vector3.Distance(pose.position+pose.rotation*saved.position,room.transform.position)>.15f ||
                    Quaternion.Angle(pose.rotation*saved.rotation,room.transform.rotation)>5) return false;
            }
            return true;
        }

        async void OpenGhost()
        {
            if (reviewRun.rooms==null || reviewRun.rooms.Length==0)
            {
                status="This older run has no room alignment.\nA map   ·   B home";
                return;
            }
            loading=true;
            status="Checking recorded room anchors…";
            try
            {
                var result=await scan.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound:false);
                if (!this) return;
                replayRooms=reviewRun.rooms.Select(saved=>scan.Rooms.FirstOrDefault(r=>
                    r.Anchor.Uuid.ToString()==saved.uuid)).ToArray();
                if (result!=MRUK.LoadDeviceResult.Success || !Tracked || !AlignRooms(out var pose) ||
                    !replayRooms.Any(r=>r.IsPositionInRoom(View.transform.position,false)))
                {
                    status="Return to the recorded space for MR replay.\nA map   ·   X retry   ·   B home";
                    return;
                }
                OpenReplay(true,pose);
            }
            catch(Exception error)
            {
                Debug.LogWarning(error);
                status="Room alignment unavailable.\nA map   ·   X retry   ·   B home";
            }
            finally { loading=false; }
        }

        void OnDestroy() => replay?.Dispose();

        async void Capture()
        {
            loading = true;
            status = "Opening Quest Space Setup…";
            try
            {
                bool opened = await OVRScene.RequestSpaceSetup();
                if (!this) return;
                if (!opened) { Home("Space Setup unavailable. Check Quest permissions."); return; }
                page = Page.Confirm;
                status = "Did you save the scan?\nA load and recalibrate   ·   B cancel\nPrevious layout stays until you save a new one.";
            }
            catch (Exception e) { if (this) Home("Space Setup failed. Try again."); Debug.LogException(e); }
            finally { loading = false; }
        }

        void BeginSetup(bool fresh,bool automatic=false)
        {
            if (Selected==Drill.Pet && !single) { Home("Pet Rescue requires Single room mode."); return; }
            autoSetup=automatic;
            page = Page.Setup;
            savePath = Path.Combine(Application.persistentDataPath, single ? "exitready-single.json" : "exitready-layout.json");
            ResetLayout();
            if (!fresh) RestoreLayout();
            LoadRooms();
        }

        void RestoreLayout()
        {
            try
            {
                if (!File.Exists(savePath)) return;
                var saved = JsonUtility.FromJson<Layout>(File.ReadAllText(savePath));
                if (saved?.scenario == scenario.id && saved.points != null && saved.points.Count == keys.Length &&
                    saved.points.Select(p => p?.key).SequenceEqual(keys))
                    layout = saved;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Saved calibration could not be read. {error.Message}");
            }
        }

        void Update()
        {
            startPressed = false;
            if (scenario == null || inRun || loading) return;
            bool pressed = OVRInput.GetDown(OVRInput.RawButton.A);
            if (replay!=null)
            {
                bool stop=StopPressed || !Tracked;
                if (!stop && replay.Ghost)
                {
                    if (AlignRooms(out var pose)) replay.Align(pose);
                    else stop=true;
                }
                if (stop)
                {
                    replay.Dispose();
                    replay=null;
                    status=reviewText;
                }
                else replay.Tick(pressed);
                return;
            }
            if (page != Page.Setup) { Menu(pressed); return; }
            if (OVRInput.GetDown(OVRInput.RawButton.X)) { Home(); return; }
            if (!Tracked)
            {
                ready = false;
                status = "Waiting for passthrough and position tracking.";
                return;
            }
            if (OVRInput.GetDown(OVRInput.RawButton.Y))
            {
                if(autoSetup)
                {
                    autoSetup=false;
                    ResetLayout();
                    RestoreLayout();
                    return;
                }
                ResetLayout();
                status = "Calibration reset.";
                return;
            }
            if(scanReady && autoSetup && (StopPressed || layout.points.Count==0))
            {
                ready=false;
                if(StopPressed) ResetLayout();
                AimExit(OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger));
                return;
            }
            if (scanReady && StopPressed && layout.points.Count > 0)
            {
                ClearSource();
                int last = layout.points.Count - 1;
                points.Remove(layout.points[last].key);
                layout.points.RemoveAt(last);
                layout.id = null;
                layout.compactZones = true;
                radii.Clear();
                if (markers.Count > last)
                {
                    Destroy(markers[last]);
                    markers.RemoveAt(last);
                }
                ready = false;
                placementError = null;
                return;
            }
            if (!scanReady)
            {
                if (pressed && !loading) LoadRooms();
                else if (!loading && status.StartsWith("Waiting", StringComparison.Ordinal))
                    status = "Operator setup\nPress A to load scanned rooms.";
                return;
            }

            foreach (var tag in furniture) tag.transform.rotation = View.transform.rotation;
            if (!ResolveLayout())
            {
                ready = false;
                return;
            }
            if (layout.points.Count < keys.Length)
            {
                ready = false;
                int index = layout.points.Count;
                if (index==0 && single && OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger))
                {
                    QuickLayout();
                    return;
                }
                if (keys[index]==scenario.exit && OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
                    Place(index,true);
                else if (pressed) Place(index);
                status = placementError ??
                    $"Setup {index + 1}/{keys.Length} · {labels[index]}\nStand on the spot. A records; B undoes the last point." +
                    (index==0 && single ? "\nLeft trigger previews a quick course ahead." :
                     keys[index]==scenario.exit ? "\nRight trigger uses nearest scanned doorway." : "");
                return;
            }
            string problem = LayoutProblem();
            if (problem != null)
            {
                ready = false;
                status = problem + "\nB undoes the last point. Y starts over.";
                return;
            }
            SetWaypointRadii();
            if (string.IsNullOrEmpty(layout.id))
            {
                ready = false;
                if(autoSetup)
                {
                    status=previewMessage;
                    if(pressed) layout.id="auto-"+Hash128.Compute(JsonUtility.ToJson(layout)).ToString().Substring(0,12);
                    return;
                }
                status = "Check both paths and boundary clearance before saving.\nA saves, B undoes the last point, Y starts over.";
                if (pressed) SaveLayout();
                return;
            }
            ready = true;
            if(VaryFire)
            {
                if(!chosen) PickSource(false,false);
                else if(OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger)) PickSource(false,true);
                else if(OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger)) PickSource(true,false);
                if(FireSpot is Vector3 spot)
                {
                    var pose=firePreview.transform;
                    pose.position=spot+Vector3.up*.4f;
                    var facing=Vector3.ProjectOnPlane(pose.position-View.transform.position,Vector3.up);
                    if(facing.sqrMagnitude>.01f) pose.rotation=Quaternion.LookRotation(facing);
                }
            }
            startPressed = pressed;
        }

        async void LoadRooms()
        {
            status = "Loading Quest Space Setup.";
            loading = true;
            try
            {
                var result = await scan.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false);
                if (!this) return;
                int needed = single ? 1 : 2;
                scanReady = result == MRUK.LoadDeviceResult.Success && scan.Rooms.Count >= needed;
                if (scanReady)
                {
                    ShowFurniture();
                }
                else Home($"{RoomMode} needs {needed} scanned room(s). Found {scan.Rooms.Count} ({result}).");
            }
            catch (Exception error)
            {
                status = "Could not load the room scan. Press A to retry.";
                Debug.LogException(error);
            }
            finally { loading = false; }
        }

        void ResetLayout()
        {
            if(cursor) Destroy(cursor.gameObject);
            aimError=null;
            layout = new Layout {scenario = scenario.id, compactZones = true};
            ready = false;
            ClearSource();
            points.Clear();
            foreach (var tag in furniture) Destroy(tag.gameObject);
            furniture.Clear();
            scanSummary = "";
            if (scanReady) ShowFurniture();
            radii.Clear();
            placementError = null;
            foreach (var marker in markers) Destroy(marker);
            markers.Clear();
        }

        void QuickLayout()
        {
            var eye=View.transform;
            var room=RoomAt(eye.position);
            var forward=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
            if(!room || room.FloorAnchors.Count==0 || forward.sqrMagnitude<.9f)
            { status="Face forward in a scanned room. Try again."; return; }
            var right=Vector3.Cross(Vector3.up,forward);
            var origin=eye.position;
            origin.y=room.FloorAnchors.OrderBy(a=>Mathf.Abs(a.transform.position.y-origin.y)).First().transform.position.y;
            Vector2[] offsets={new(0,0),new(0,.86f),new(-.82f,1.42f),new(.82f,1.42f),
                new(0,2.14f),new(-.68f,.55f),new(.68f,.55f)};
            // Reject a preview if any sampled part of the footprint leaves the room or hits a scanned volume.
            for(int x=-5;x<=5;x++)
            for(int z=-1;z<=12;z++)
            {
                var test=origin+right*(x*.2f)+forward*(z*.2f)+Vector3.up*.35f;
                if(!room.IsPositionInRoom(test,false) || room.IsPositionInSceneVolume(test,.20f))
                { placementError="Quick course needs clear space ahead. Turn or place manually."; return; }
            }
            for(int i=0;i<keys.Length;i++)
            {
                var p=origin+right*offsets[i].x+forward*offsets[i].y;
                layout.points.Add(new PlacedPoint{key=keys[i],room=room.Anchor.Uuid.ToString(),
                    local=room.transform.InverseTransformPoint(p)});
            }
            placementError=null;
        }

        void Place(int index,bool snap=false)
        {
            var position = View.transform.position;
            var room = RoomAt(position);
            if (!room || room.FloorAnchors.Count == 0)
            {
                placementError = $"Stand inside a scanned room to place {labels[index]}.\nPress A to retry.";
                return;
            }
            string key = keys[index];
            if(snap)
            {
                var door=room.Anchors.Where(a=>a.HasAnyLabel(MRUKAnchor.SceneLabels.DOOR_FRAME))
                    .OrderBy(a=>Scenario.HorizontalDistance(position,a.GetAnchorCenter())).FirstOrDefault();
                if(!door) { placementError="No scanned doorway here. A places a virtual exit."; return; }
                var center=door.GetAnchorCenter();
                var normal=Vector3.ProjectOnPlane(door.transform.forward,Vector3.up).normalized;
                if(Vector3.Dot(position-center,normal)<0) normal=-normal;
                position=center+normal*.85f;
                position.y=View.transform.position.y;
                if(normal.sqrMagnitude<.9f || !room.IsPositionInRoom(position,false) ||
                    room.IsPositionInSceneVolume(position,.25f))
                { placementError="Door approach unavailable. A places a virtual exit."; return; }
            }
            var obstacle = room.Anchors.FirstOrDefault(a => a.HasAnyLabel(Furnishings) &&
                a.VolumeBounds.HasValue && a.IsPositionInVolume(position, false));
            if (obstacle && key != "alarm_prop")
            {
                placementError = $"MRUK detected {obstacle.Label} here. Choose clear floor.";
                return;
            }
            string roomId = room.Anchor.Uuid.ToString();
            if (single && index > 0 && layout.points[0].room != roomId)
            {
                placementError = "Single room: place every marker inside the first room.";
                return;
            }
            if (!single && key == scenario.exit && layout.points.Find(p => p.key == scenario.start)?.room == roomId)
            {
                placementError = "Quest sees the exit and start in the same scanned room.\nStep farther inside the second room and press A.";
                Debug.LogWarning("ExitReady calibration: exit and start use the same MRUK room.");
                return;
            }
            if (index < scenario.nodes.Length)
            {
                var conflict = scenario.nodes.Take(index).FirstOrDefault(n =>
                    Scenario.HorizontalDistance(position, points[n.id]) < MinimumWaypointSpacing);
                if (conflict != null)
                {
                    placementError = $"Move {labels[index]} at least 0.75 m from {conflict.label}.\nPress A to retry, or B to undo the last point.";
                    Debug.LogWarning($"ExitReady calibration: {key} is too close to {conflict.id}.");
                    return;
                }
            }
            var floor = room.FloorAnchors.OrderBy(f => Mathf.Abs(position.y - f.transform.position.y)).First();
            position.y = floor.transform.position.y;
            layout.points.Add(new PlacedPoint
            {
                key = key, room = roomId, local = room.transform.InverseTransformPoint(position)
            });
            placementError = null;
        }

        bool ResolveLayout()
        {
            for (int i = 0; i < layout.points.Count; i++)
            {
                var saved = layout.points[i];
                var room = scan.Rooms.FirstOrDefault(r => r.Anchor.Uuid.ToString() == saved.room);
                if (!room)
                {
                    status = "A calibration room is missing.\nPress Y to recalibrate against the current scan.";
                    return false;
                }
                var world = room.transform.TransformPoint(saved.local);
                points[saved.key] = world;
                if (markers.Count <= i)
                {
                    string caption=autoSetup && Selected==Drill.Doors ?
                        (saved.key==scenario.exit || saved.key==scenario.fire ? "Check door" :
                        i>=5 || saved.key=="alternate" ? "" : labels[i]) : labels[i];
                    var marker = StudyWorld.Label(labels[i], transform, Vector3.zero, caption, .072f,
                        new Color(.36f, 1, .79f));
                    markers.Add(marker.gameObject);
                }
                var pose = markers[i].transform;
                pose.position = world + Vector3.up * .25f;
                var facing = Vector3.ProjectOnPlane(pose.position - View.transform.position, Vector3.up);
                if (facing.sqrMagnitude > .01f) pose.rotation = Quaternion.LookRotation(facing);
            }
            return true;
        }

        string LayoutProblem()
        {
            var start = layout.points.Find(p => p.key == scenario.start);
            var exit = layout.points.Find(p => p.key == scenario.exit);
            if (single && layout.points.Any(p => p.room != start.room)) return "All markers must share one room.";
            if (!single && start.room == exit.room) return "Quest sees the exit and start in the same scanned room.";
            for (int a = 0; a < scenario.nodes.Length; a++)
            for (int b = a + 1; b < scenario.nodes.Length; b++)
                if (Scenario.HorizontalDistance(points[keys[a]], points[keys[b]]) < MinimumWaypointSpacing)
                    return $"{labels[a]} and {labels[b]} need 0.75 m between them.";
            return null;
        }

        void SetWaypointRadii()
        {
            if (!layout.compactZones || radii.Count != 0) return;
            foreach (var node in scenario.nodes)
            {
                float nearest = scenario.nodes.Where(other => other.id != node.id).Min(other =>
                    Scenario.HorizontalDistance(points[node.id], points[other.id]));
                radii[node.id] = Mathf.Min(node.radius, nearest * .45f);
            }
        }

        void SaveLayout()
        {
            layout.id = Guid.NewGuid().ToString("N")[..8];
            try { File.WriteAllText(savePath, JsonUtility.ToJson(layout, true)); }
            catch (Exception error)
            {
                layout.id = null;
                status = "Calibration save failed. Press A to retry.";
                Debug.LogException(error);
            }
        }

        public void ShowResults(string message, StudyRun r)
        {
            selection=5;
            Home(message);
            page=Page.Trapped;
            status="<color=#FFAC73>DRILL OVER</color>\n"+
                (r.result=="trapped" ? "Trapped by simulated fire" : r.result.Replace('_',' '))+
                $"\n{r.score}/100   {r.grade}   ·   {r.duration:0.0}s\n"+r.feedback+
                "\n"+message+"\nA dashboard   ·   B home";
        }

        public override void SetRunning(bool running)
        {
            inRun = running;
            if(running) ClearSource();
            foreach (var marker in markers) marker.SetActive(!running);
            foreach (var tag in furniture) tag.gameObject.SetActive(!running);
        }
    }
}
