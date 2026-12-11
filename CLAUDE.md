# MR-ExitReady

ExitReady is a mixed-reality fire-safety training app for Meta Quest 3, built in Unity with the
Meta XR SDK and MR Utility Kit (MRUK). It scans the user's real room, starts a fire on their own
furniture and scores how they get out.

## Read first

- **[docs/README.md](docs/README.md)**: the index of every doc.
- **[docs/v2-plan.md](docs/v2-plan.md)**: the current plan. It covers the phases, the named
  modules and a status table. Find the active phase in the status table and read its
  `docs/phases/<nn>-<name>.md` if it exists.
- **[README.md](README.md)**: pinned versions, build and deploy, scene layout and controls.

## Branches

- `feature/v2`: the v2 integration branch (based on `feature/v1`).
- `v2/<phase-name>`: one branch per phase, off `feature/v2`, merged back by PR.
- `feature/v1`: the presented v1 drill. `assignment/a4`: the A4 camera → LLM code.
  `assignment/a5`: the A5 talking dog (local only; see `docs/reference/a5-talking-dog.md`).
  `main`: the MRUK baseline.

## Conventions

- C# lives under `Assets/Script/`, in `MRExitReady.*` namespaces (see the Cross-cutting section
  of the v2 plan for the folder layout).
- Props and hazards are **built at runtime from code** against the scanned room. Don't add
  hand-placed scene objects that have to match a room.
- New drills implement `IDrillScenario` (`Assets/Script/Drill/IDrillScenario.cs`), or subclass
  `RoomExitScenario` for a variant, and are listed in `ScenarioCatalog`
  (`Assets/Script/Scenarios`) to become selectable. Use `RoomNav` (`Assets/Script/Rooms`) for
  floor placement and routes.
- Log with `TaggedLog` (`Assets/Script/Common/TaggedLog.cs`), one tag per area, for example
  `ExitReady-Drill`. Read logs with `adb logcat -s Unity | grep ExitReady`.
- **Never put API keys in serialized fields or tracked files.** An earlier key leaked that way.
  Keys live in the git-ignored `Assets/Resources/AppSecrets.asset` (`MRExitReady.App.AppSecrets`).
- Don't upgrade Unity or Meta packages outside a dedicated PR. The versions are pinned in the
  README.
- When a phase starts, write its phase doc, update the status table in `docs/v2-plan.md`, and
  add the doc to `docs/README.md`.
