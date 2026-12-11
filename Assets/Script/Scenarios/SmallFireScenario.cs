// Copyright (c) MR-ExitReady contributors.

using MRExitReady.Common;
using MRExitReady.Drill;
using UnityEngine;

namespace MRExitReady.Scenarios
{
    /// <summary>
    /// "Small fire: fight or flee": the fire starts small and grows slowly, so putting it out is a
    /// fair choice, but only if the alarm is raised first, the extinguisher is used while the fire
    /// is still small, and the exit stays behind the user while they spray. Leaving is always a pass.
    /// Wait too long and the fire grows past what an extinguisher can handle.
    /// </summary>
    public class SmallFireScenario : RoomExitScenario
    {
        /// <summary>Above this the fire is too big to fight (matches the base scenario's warning).</summary>
        private const float TooBig = 0.5f;

        private readonly Objective _fightObjective = new("Put it out while it's small, or get out");
        private readonly Objective _behindObjective = new("Keep your exit behind you");

        private float _sprayTime;
        private float _sprayBehindTime;
        private bool _linesAdded;

        public SmallFireScenario()
        {
            // Replace the base "Get out through a safe exit" with the fight-or-flee choice.
            ObjectiveList.RemoveAt(ObjectiveList.Count - 1);
            ObjectiveList.Add(_fightObjective);
            ObjectiveList.Add(_behindObjective);
        }

        public override string Title => "Small fire: fight or flee";

        public override string Briefing =>
            "<b>A small fire will start somewhere in this room.</b>\n" +
            "You can try to put it out, but only while it's small.\n" +
            "Raise the alarm first, and keep your way out behind you.\n" +
            "If it grows, leave.\n\n" +
            "<b>Trigger</b>  pull the alarm, spray the extinguisher\n" +
            "<b>Grip</b>      pick up the extinguisher, open a door\n" +
            "<b>Check a door</b>  hold a controller on it for a second";

        protected override ScenarioSettings AdjustSettings(ScenarioSettings settings)
        {
            return new ScenarioSettings
            {
                fireStartIntensity = 0.2f,      // small enough to fight
                fireGrowthPerSecond = 0.012f,   // ~25 s until it's too big
                smokeDescendSeconds = settings.smokeDescendSeconds * 1.5f,
                smokeMinHeight = settings.smokeMinHeight,
                extinguisherSeconds = settings.extinguisherSeconds,
            };
        }

        protected override void OnTick(float elapsed, float remaining)
        {
            var fire = Fire;
            if (fire == null || fire.IsOut)
            {
                return;
            }

            var big = fire.Intensity > TooBig;
            if (big)
            {
                _fightObjective.Failed = Extinguisher != null && Extinguisher.IsSpraying;
            }

            TrackExitBehind(fire);

            // Instructions: alarm first, then the choice.
            if (Alarm != null && Alarm.Pulled && remaining >= 15f)
            {
                Instruction = big
                    ? "It's grown too big. Check a door and get out."
                    : Extinguisher != null && Extinguisher.IsHeld
                        ? "Back to the exit, aim at the base of the fire, squeeze the trigger."
                        : "Grab the extinguisher (grip), or check a door and leave.";
            }

            if (Warning == null && Extinguisher != null && Extinguisher.IsSpraying && !ExitBehind(fire))
            {
                Warning = "Keep the exit behind you while you spray.";
            }
        }

        /// <summary>Exit behind: the safe door is on the opposite side of the user from the fire.</summary>
        private bool ExitBehind(FireHazard fire)
        {
            var head = HeadLocator.Head;
            var door = SafeDoor();
            if (head == null || door == null)
            {
                return true;
            }

            var toFire = fire.transform.position - head.position;
            var toDoor = door.Center - head.position;
            toFire.y = 0f;
            toDoor.y = 0f;
            return Vector3.Angle(toFire, toDoor) > 100f;
        }

        private void TrackExitBehind(FireHazard fire)
        {
            if (Extinguisher == null || !Extinguisher.IsSpraying)
            {
                return;
            }

            _sprayTime += Time.deltaTime;
            if (ExitBehind(fire))
            {
                _sprayBehindTime += Time.deltaTime;
            }

            _behindObjective.Done = _sprayBehindTime / Mathf.Max(_sprayTime, 0.01f) >= 0.7f;
        }

        private ExitDoor SafeDoor()
        {
            foreach (var door in Doors)
            {
                if (!door.IsHot)
                {
                    return door;
                }
            }

            return Doors.Count > 0 ? Doors[0] : null;
        }

        protected override void OnFireOut()
        {
            if (IsFinished)
            {
                return;
            }

            _fightObjective.Done = true;
            Context.Scorer.Finish(DrillOutcome.PutOut, "Put the fire out");
            IsFinished = true;
        }

        protected override void OnFreeze()
        {
            if (_linesAdded || Context == null)
            {
                return;
            }

            _linesAdded = true;
            if (_sprayTime < 0.5f)
            {
                return; // they chose to leave: nothing to score about spraying
            }

            Context.Scorer.AddLine(_behindObjective.Done
                ? new ScoreLine(true, "Kept the exit behind you while spraying", 10)
                : new ScoreLine(false, "Fought the fire with it between you and the exit", 0,
                    "Before spraying, stand so the way out is behind you. If it doesn't go out, back out."));
        }
    }
}
