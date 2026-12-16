using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ExitReady
{
    sealed class StudyDashboard
    {
        static readonly Color Background = new(.034f, .07f, .094f);
        static readonly Color Panel = new(.062f, .12f, .15f);
        static readonly Color Ink = new(.91f, .96f, .97f);
        static readonly Color Muted = new(.59f, .72f, .77f);
        static readonly Color Mint = new(.34f, .94f, .72f);
        static readonly Color Amber = new(.99f, .68f, .39f);
        StudyRun run;
        StudyRun.Entry[] poses;
        float replay, width, height;
        bool playing;
        bool reviewingImport;
        double lastFrame;
        string importPath = "", importError = "";
        GUIStyle title, text, small, metric, action;

        public void Show(StudyRun value)
        {
            run = value;
            poses = run.entries.Where(e => e.kind == "pose").ToArray();
            if (poses.Length == 0) poses = run.entries.ToArray();
            replay = run.duration;
            playing = false;
            importError = "";
        }

        public void Crosshair()
        {
            Fill(new Rect(Screen.width / 2f - 2, Screen.height / 2f - 2, 4, 4), Ink);
        }

        public void Draw(bool briefing, string notice, Action begin, Action reset, Action retry)
        {
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 680f);
            width = Screen.width / scale;
            height = Screen.height / scale;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            MakeStyles();
            if (briefing && !reviewingImport && Keyboard.current?.enterKey.wasPressedThisFrame == true &&
                Event.current.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != "Study run path")
            {
                begin();
                GUI.matrix = matrix;
                return;
            }
            if (briefing && reviewingImport) Results("Saved run", () => reviewingImport = false, null);
            else if (briefing) Briefing(begin);
            else Results(notice, reset, retry);
            GUI.matrix = matrix;
        }

        void MakeStyles()
        {
            if (title != null) return;
            title = Style(41, Ink, FontStyle.Bold);
            text = Style(17, Ink);
            small = Style(14, Muted);
            metric = Style(25, Mint, FontStyle.Bold);
            action = new GUIStyle(GUI.skin.button) {fontSize = 16, fontStyle = FontStyle.Bold};
        }

        void Briefing(Action begin)
        {
            var panel = new Rect(42, (height - 502) / 2, 494, 502);
            Fill(panel, Background);
            Fill(new Rect(panel.x, panel.y, panel.width, 4), Mint);
            float x = panel.x + 28, y = panel.y + 26;
            GUI.Label(new Rect(x, y, 385, 22), "CSCI 5629    /    DESKTOP PREVIEW", small);
            GUI.Label(new Rect(x, y + 24, 420, 62), "ExitReady", title);
            GUI.Label(new Rect(x, y + 100, 430, 32), "Find the exit in the simulated building.", text);
            GUI.Label(new Rect(x, y + 147, 430, 27), "WASD to walk  /  Mouse or arrows to look", text);
            GUI.Label(new Rect(x, y + 178, 530, 27), "Hold E to grab · Left click sprays · E alarm · Esc stop", text);
            if (GUI.Button(new Rect(x, y + 234, 248, 46), "Begin evacuation   [Enter]", action)) begin();
            GUI.Label(new Rect(x, y + 321, 420, 26), "Open a saved study run", text);
            GUI.SetNextControlName("Study run path");
            importPath = GUI.TextField(new Rect(x, y + 355, 346, 34), importPath, 512);
            if (GUI.Button(new Rect(x + 354, y + 355, 81, 34), "Open", action))
            {
                try
                {
                    Show(StudyRun.Open(importPath.Trim().Trim('"')));
                    reviewingImport = true;
                }
                catch (Exception error) { importError = error.Message; }
            }
            GUI.Label(new Rect(x, y + 393, 435, 32), importError, small);
        }

        void Results(string notice, Action reset, Action retry)
        {
            if (run == null) return;
            Fill(new Rect(0, 0, width, height), Background);
            float x = (width - 1040) / 2, y = (height - 630) / 2;
            GUI.Label(new Rect(x, y, 640, 24), $"EXITREADY   /   RUN REVIEW       {run.mode.ToUpperInvariant()}     {run.runId}", small);
            GUI.Label(new Rect(x, y + 22, 740, 59), Outcome(run.result), title);
            if (GUI.Button(new Rect(x + 866, y + 32, 174, 38), "Back to briefing", action)) { reset(); return; }

            string time = run.reachedExit ? $"{run.duration:0.0} s" : "—";
            Card(x, y + 94, "TIME TO EXIT", time);
            Card(x + 264, y + 94, "PATH LENGTH", $"{run.walkedMeters:0.0} m");
            Card(x + 528, y + 94, "OPTIMAL GRAPH ROUTE", $"{run.optimalMeters:0.0} m");
            Card(x + 792, y + 94, "BACKTRACKS", run.backtracks.ToString());

            var map = new Rect(x, y + 188, 662, 350);
            Fill(map, Panel);
            GUI.Label(new Rect(x + 16, y + 201, 620, 27), "Top-down replay       Mint · participant      Amber · optimal", small);
            DrawMap(new Rect(map.x + 46, map.y + 62, map.width - 92, map.height - 115));
            if (GUI.Button(new Rect(map.x + 16, map.yMax - 45, 79, 30), playing ? "Pause" : "Replay", action))
            {
                if (!playing && replay >= run.duration) replay = 0;
                playing = !playing;
                lastFrame = Time.realtimeSinceStartupAsDouble;
            }
            if (playing && Event.current.type == EventType.Repaint)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                replay = Mathf.Min(run.duration, replay + (float)(now - lastFrame));
                lastFrame = now;
                if (replay >= run.duration) playing = false;
            }
            float scrub = GUI.HorizontalSlider(new Rect(map.x + 111, map.yMax - 36, map.width - 214, 20), replay, 0,
                Mathf.Max(run.duration, .001f));
            if (!Mathf.Approximately(scrub, replay)) { replay = scrub; playing = false; }
            GUI.Label(new Rect(map.xMax - 84, map.yMax - 43, 75, 29), $"{replay:0.0} s", text);

            var details = new Rect(x + 678, y + 188, 362, 350);
            Fill(details, Panel);
            GUI.Label(new Rect(details.x + 18, details.y + 12, 320, 28), "Behavior and events", text);
            Detail(details, 52, "First movement", TimeValue(run.firstMotionAt));
            Detail(details, 84, "Stationary intervals", $"{run.stationarySeconds:0.0} s");
            Detail(details, 116, "Fire onset", TimeValue(run.fireAt));
            Detail(details, 148, "Alarm", TimeValue(run.alarmAt));
            Detail(details, 180, "Extinguisher picked up", TimeValue(run.extinguisherAt));
            var use = run.entries.FindIndex(e => e.kind == "extinguisher_used");
            Detail(details, 212, "Extinguisher used", use >= 0 ? TimeValue(run.entries[use].t) : "—");
            Detail(details, 244, "Tracking losses", run.trackingLosses.ToString());
            Detail(details, 276, "Optimal waypoint sequence", run.reachedExit ? run.matchedOptimalRoute ? "Matched" : "Different" : "—");
            string visited = string.Join("  /  ", run.route.Select(id => run.waypoints.FirstOrDefault(n => n.id == id).label ?? id));
            GUI.Label(new Rect(x, y + 548, 1035, 26), "WAYPOINTS    " + visited, small);
            GUI.Label(new Rect(x, y + 583, 1035, 26), notice == "Run saved locally." ?
                Path.Combine(StudyRun.Folder, run.runId + ".json") : notice, small);
            if (notice == "Save failed." && retry != null &&
                GUI.Button(new Rect(x + 866, y + 576, 174, 38), "Retry save", action)) retry();
        }

        void DrawMap(Rect area)
        {
            var points = run.waypoints.Select(w => w.position).Concat(poses.Select(p => p.position)).ToArray();
            float minX = points.Min(p => p.x), maxX = points.Max(p => p.x);
            float minZ = points.Min(p => p.z), maxZ = points.Max(p => p.z);
            float scale = Mathf.Min(area.width / Mathf.Max(1, maxX - minX), area.height / Mathf.Max(1, maxZ - minZ));
            Vector2 Project(Vector3 pos) => area.center + new Vector2(pos.x - (maxX + minX) / 2, (maxZ + minZ) / 2 - pos.z) * scale;
            for (int i = 0; i <= 8; i++)
            {
                var faint = new Color(.18f, .28f, .31f);
                Fill(new Rect(area.x + i * area.width / 8, area.y, 1, area.height), faint);
                Fill(new Rect(area.x, area.y + i * area.height / 8, area.width, 1), faint);
            }
            var optimal = run.optimalRoute.Select(id => run.waypoints.FirstOrDefault(n => n.id == id).position).ToArray();
            for (int i = 1; i < optimal.Length; i++) Line(Project(optimal[i - 1]), Project(optimal[i]), 2, Amber);
            foreach (var node in run.waypoints)
            {
                var p = Project(node.position);
                Fill(new Rect(p.x - 4, p.y - 4, 8, 8), Amber);
                float labelX = p.x + 7;
                if (p.x > area.center.x) labelX = p.x + 3 - small.CalcSize(new GUIContent(node.label)).x;
                GUI.Label(new Rect(labelX, p.y - 23, 200, 23), node.label, small);
            }
            int cursor = 0;
            for (int i = 1; i < poses.Length && poses[i].t <= replay; i++)
            {
                Line(Project(poses[i - 1].position), Project(poses[i].position), 3, Mint);
                cursor = i;
            }
            Vector2 current = Project(poses[cursor].position);
            Vector2 facing = new Vector2(poses[cursor].look.x, -poses[cursor].look.z).normalized;
            Line(current, current + facing * 15, 2, Ink);
            Fill(new Rect(current.x - 4, current.y - 4, 8, 8), Mint);
        }

        void Card(float x, float y, string label, string value)
        {
            Fill(new Rect(x, y, 248, 76), Panel);
            GUI.Label(new Rect(x + 15, y + 8, 222, 23), label, small);
            GUI.Label(new Rect(x + 15, y + 32, 222, 35), value, metric);
        }

        void Detail(Rect panel, float y, string label, string value)
        {
            GUI.Label(new Rect(panel.x + 18, panel.y + y, 236, 26), label, small);
            GUI.Label(new Rect(panel.x + 252, panel.y + y - 2, 102, 26), value, text);
        }

        static string Outcome(string result) => result switch
        {
            "exit_reached" => "Exit reached",
            "trapped" => "Drill over - trapped by fire",
            "timed_out" => "Time limit reached",
            "tracking_lost" => "Headset tracking lost",
            _ => "Run ended"
        };

        static string TimeValue(float time) => time < 0 ? "—" : $"{time:0.0} s";

        static GUIStyle Style(int size, Color color, FontStyle weight = FontStyle.Normal) =>
            new(GUI.skin.label) {fontSize = size, fontStyle = weight, normal = {textColor = color}};

        static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        static void Line(Vector2 start, Vector2 end, float weight, Color color)
        {
            Vector2 delta = end - start;
            if (delta.sqrMagnitude < .0001f) return;
            var previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            Fill(new Rect(start.x, start.y - weight / 2, delta.magnitude, weight), color);
            GUI.matrix = previous;
        }
    }
}
