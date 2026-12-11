// Copyright (c) MR-ExitReady contributors.

using System;
using System.Collections.Generic;
using MRExitReady.Drill;

namespace MRExitReady.Scenarios
{
    /// <summary>
    /// Every drill the user can pick, in menu order. Add a scenario here to make it selectable.
    /// </summary>
    public static class ScenarioCatalog
    {
        public readonly struct Entry
        {
            public readonly string Title;
            public readonly Func<IDrillScenario> Create;

            public Entry(string title, Func<IDrillScenario> create)
            {
                Title = title;
                Create = create;
            }
        }

        public static readonly IReadOnlyList<Entry> All = new[]
        {
            new Entry("Room exit drill", () => new RoomExitScenario()),
            new Entry("Smoke-filled room", () => new SmokeFilledRoomScenario()),
            new Entry("Small fire: fight or flee", () => new SmallFireScenario()),
            new Entry("Trapped: the door is hot", () => new TrappedScenario()),
            new Entry("Multi-room evacuation", () => new EvacuateScenario()),
        };
    }
}
