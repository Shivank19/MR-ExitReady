// Copyright (c) MR-ExitReady contributors.

using MRExitReady.Drill;

namespace MRExitReady.Scenarios
{
    /// <summary>
    /// "Smoke-filled room": the same room layout as <see cref="RoomExitScenario"/> (fire on the
    /// furniture by a door, alarm by the safe exit, doors to check), but the fire has been burning
    /// for a while. Smoke banks down to below head height within seconds and the fire is already
    /// too big to fight, so the lesson is: get low, stay low, raise the alarm, check the door, leave.
    /// </summary>
    public class SmokeFilledRoomScenario : RoomExitScenario
    {
        public override string Title => "Smoke-filled room";

        public override string Briefing =>
            "<b>A fire will break out that has been smouldering unseen.</b>\n" +
            "When it does, smoke fills the room and is below head\n" +
            "height in seconds. It's too big to fight. Get low and get out.\n\n" +
            "<b>Trigger</b>  pull the fire alarm\n" +
            "<b>Grip</b>      open a door\n" +
            "<b>Check a door</b>  hold a controller on it for a second\n\n" +
            "Crouch or kneel to stay below the smoke the whole way.";

        protected override ScenarioSettings AdjustSettings(ScenarioSettings settings)
        {
            return new ScenarioSettings
            {
                fireStartIntensity = 0.6f,            // already past "small enough to fight"
                fireGrowthPerSecond = settings.fireGrowthPerSecond * 1.5f,
                smokeDescendSeconds = 10f,            // banks down almost straight away
                smokeMinHeight = 1.0f,                // standing is never safe; crouching is
                extinguisherSeconds = settings.extinguisherSeconds,
            };
        }

        protected override void OnTick(float elapsed, float remaining)
        {
            if (Smoke != null && Smoke.IsLow && !Smoke.HeadInSmoke && remaining >= 15f)
            {
                Instruction = "Stay low. " + Instruction;
            }
        }
    }
}
