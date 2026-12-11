# Assignment A5: talking dog (reference)

A summary of A5, for planning v2. The code is on `assignment/a5`, which sits on top of A4
(`c0f9655`). That branch is local to Devansh and not pushed; phase 0 brings in the parts listed
under [What v2 reuses](#what-v2-reuses).

## What it does

A dog stands on the floor of the user's scanned room. The user holds a button, speaks, and the
dog answers out loud. It can walk to a named object ("go to the couch on your left") and build a
small voxel model on a real table ("build a tower on the nearest table").

## How it works

| Step | Where | What happens |
| --- | --- | --- |
| Speech → text | `A5TalkingDog` | Records the mic and sends a WAV to `/v1/audio/transcriptions` on the UMN AI Gateway |
| Text → LLM with tools | `A5TalkingDog.GetReplyAsync` | Sends the chat history and the tool list to `/v1/chat/completions`. If the model asks for tools, it runs them, appends the results and asks again, up to `maxToolRounds` (5) |
| Tools | `DogTools` | `get_scene_candidates`, `walk_to_target`, `build_voxel_model` (tower, staircase, arch), `build_custom_voxel_model` (up to 24 blocks on a 5×5×5 grid) |
| Room model for the LLM | `A5DogWorld.BuildCandidateMetadata` | Every non-structural MRUK anchor becomes an object with a stable ID (anchor UUID), name, distance, world position, position relative to the headset (right / up / forward), and its 3 nearest neighbours with `left_of` / `right_of` / `in_front_of` / `behind` / `near` |
| Navigation | `A5DogWorld` | MRUK `SceneNavigation` bakes a NavMesh at runtime: floor walkable; tables, couches, storage, beds, screens, lamps, plants and inner walls as obstacles. A `NavMeshAgent` drives the dog |
| Spawn | `A5DogWorld.TryFindSpawn` | Tries 2 m in front of the user, then 8 points around it, and rejects any spot outside the room or inside a furniture volume |
| Approach point | `A5DogWorld.TryFindPath` | Finds a reachable floor spot beside an object, trying 8 directions starting from the near side and using the object's footprint so the spot is clear of it |
| Tabletop | `A5VoxelModels.TryGetTabletop` | Gets the top surface pose and size of a table from its volume or plane, and checks a model fits |
| Text → speech | `A5TalkingDog` | `/v1/audio/speech`, plays the WAV, then returns to Idle |

Also in the A5 commit: a `StartupRoomScan` retry for loads already in flight (v2 already has a
better retry), `horizonos.permission.HEADSET_CAMERA` and `VIBRATE` in the manifest, and the
`com.unity.ai.inference` package from A4.

## What v2 reuses

| A5 piece | v2 use | Phase |
| --- | --- | --- |
| NavMesh setup, spawn search, approach points, tabletop pose | Shared `RoomNav` module | 1 (then 5, 6) |
| The dog and its NavMesh walking | NPC for `AssistPersonScenario` | 5 |
| Tabletop pose | Pan on a real counter in `KitchenGreaseFireScenario` | 5 |
| NavMesh shortest path | Route efficiency score; `EvacuationRoute` | 6 |
| Room-as-data for the LLM (`get_scene_candidates`) | LLM hazard summary in Room Check | 3 (stretch) |
| Voice pipeline and tool loop | "Ask about your drill" after the debrief | 7 (stretch) |
| `HEADSET_CAMERA` permission | Needed for A4's camera code | 0 |

Not reused: the voxel presets and builder.

## Watch out for

- `A5TalkingDog` keeps the gateway key in a serialized `apiKey` field. Move it to `AppSecrets`
  in phase 0, like the A3 and A4 keys.
- The A5 commit also has about 90 MB of `.mp4` recordings and build output. Don't bring those
  into `feature/v2`.
- A5 switched the Android activity to `AppUIGameActivity` (pulled in by the Inference Engine
  package's UI dependency). Test it on the headset before keeping it.
