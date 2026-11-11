# Knowledge Transfer from the Breakthrough Engine Repo

Written 2026-11-11. Read `Docs/PROJECT_CONTEXT.md` first for the environment, working preferences and setup cleanup. This file adds what was decided and learned in the engine repo, and records the code that was carried over.

## 1. Where things came from

| Item | Location |
|---|---|
| Engine repo (C++, AI, ranking, GUI) | `D:\Downloads\Zeph\Board Games\Breakthrough`, branch `vr` holds the Quest 3 plan |
| Planning conversation and plan (copied here byte for byte) | `Docs/Source/quest3-mr-conversation-1-velvet-marmot.md`, `Docs/Source/quest3-mr-plan-1-velvet-marmot.md` |
| Engine facts, ported code, server proposal | `Docs/ENGINE_INTEGRATION.md` |

The plan was written on 2026-09-16 before this Unity project existed. It assumed a fresh Unity install and an `xr/` subfolder in the engine repo. This repo already has the Android toolchain, Meta XR SDK 207.0.0 and a working class project behind it, so parts of the plan are already done or moot (section 3).

## 2. Decisions already made (do not re-open without a reason)

- **Scope.** Build the virtual-board game as the project. Computer vision on a physical board is a stretch stage that is expected to be cut.
- **Deadline.** 6 to 12 weeks from 2026-09-16, per the planning conversation. The user has not restated the date in this repo. Ask which week the due date falls in before sizing work.
- **Cut line.** After stage 2. A build with passthrough, a placed board, 32 grabbable pieces, legal-move enforcement, hot-seat play and a pressable panel is a complete mixed reality application.
- **Opponent.** The engine runs as a server on a PC on the same network, and the headset calls it. The demo may rely on that PC. A native Android build of the engine is optional and comes after stage 4. Reason: the server runs the exact binary the engine's Elo ladder rated.
- **Fallback.** If the server is unreachable, a local C# opponent plays so the demo does not hang.
- **Physical set (stages 4 and 5 only).** Breakthrough needs 16 pieces per side and a standard checkers set has 12. The plan recommends a matte printed 8x8 board with ArUco markers at the corners, dark squares that are not black, squares of 2 inches or more, and 32 matte discs in two colors. This is not needed for stages 0 to 3.
- **Repo layout.** Settled by the existence of this repo: separate repo, engine stays in the other one. The `xr/` subfolder option in the plan no longer applies.

## 3. Stage status against this repo

| Stage | Plan | Status here |
|---|---|---|
| 0 Toolchain | Unity, Meta SDK, device deploy, fast iteration path | Largely done by the class assignments (builds to Quest 3, Quest Link works). Verify a build from this repo deploys, and change the Android package name first (PROJECT_CONTEXT section 6) |
| 1 Placement | Passthrough, pinch-to-place board, MRUK table snap | Not started. Passthrough exists in the scene from the class setup |
| 2 Rules and interaction | 32 pieces, grab and snap, legality, turns, win, pressable panel | Rules layer done and tested (this transfer). Everything Unity-facing is not started |
| 3 Opponent | Server plus hints | Not started. Server must be written in the engine repo |
| 4 Manual alignment to a physical board | Corner handles, tap-to-enter position, move arrows | Not started |
| 5 Camera board reading | Passthrough camera, board quadrilateral, 64-cell classifier | Not started |

## 4. Corrections to the plan

The plan was written from memory of the Meta SDK. Two statements conflict with what this repo shows.

1. **Passthrough Camera API.** The plan says frames arrive as a `WebCamTexture` and that the API does not work in the Editor over Link. This repo's `Assets/Scripts/A4CameraFrameProvider.cs` uses `PassthroughCameraAccess` (package `com.meta.xr.mrutilitykit`), reads `GetTexture()`, and contains a code path for the Editor over Quest Link that returns a plain `Texture2D`. So the Editor path appears to exist in SDK 207. Whether it works on the user's setup is unconfirmed, since PROJECT_CONTEXT lists passthrough flashing over Link as a known issue. If it does work, stage 5 iteration is much faster than the plan assumed.
2. **Package names.** The plan names Unity Sentis for a learned cell classifier. The manifest carries `com.unity.ai.inference` (version 2.3.0 in `Packages/manifest.json`, 2.6.1 per PROJECT_CONTEXT, which disagree and need a check), which is the current package for that role.

Every other Meta SDK statement in the plan (building block names, `TABLE` semantic label, Depth API) remains unverified for SDK 207. PROJECT_CONTEXT section 7 already says to check `Library/PackageCache` before relying on any component name.

## 5. What was carried over

New files, all Unity-independent so they can be unit tested:

| File | Role |
|---|---|
| `Assets/Scripts/Breakthrough/Rules/Breakthrough.Rules.asmdef` | Assembly with no engine references, so the rules compile and test without Unity |
| `Assets/Scripts/Breakthrough/Rules/Position.cs` | `Position`, `Move`, `Side`, `Cell`. Board text and move notation parsing |
| `Assets/Scripts/Breakthrough/Rules/Rules.cs` | Legality, legal move list, apply, winner, capture test |
| `Assets/Scripts/Breakthrough/Rules/BoardGeometry.cs` | Square center, point-to-square, nearest square for snapping |
| `Assets/Scripts/Breakthrough/Rules/AgentPresets.cs` | Parser for the engine's preset list |
| `Assets/Tests/EditMode/RulesTests.cs` and its `.asmdef` | Nine NUnit tests, including move-tree counts that match the engine |
| `Assets/StreamingAssets/Breakthrough/presets.txt`, `boards/board1-5.txt` | Byte copies of the engine's agent presets and starting boards |

Verification and its limits are in `Docs/ENGINE_INTEGRATION.md` section 3. Unity has not opened this project since these files were added, so Unity will generate `.meta` files on the next import, and those should be committed with the files. If Unity reports an asmdef error, the likely cause is the test assembly's references and the package version of the Test Framework, so check the Console first.

Scripts from the class assignments (`A2Interaction`, `A3TalkingCube`, `A3TriggerInput`, `A4CameraFrameProvider`, `AIGatewayHelpers`) were not changed. The engine repo has no C# at all, so there was nothing there to copy. Two class scripts have a future use:

- `A4CameraFrameProvider.cs` is the starting point for stage 5. It already captures a passthrough frame to a `Texture2D` with a non-blocking GPU readback.
- `A2Interaction.cs` reads hand joint poses. It may help with fingertip-to-piece tests, though the Interaction SDK's grab and poke interactors should be tried first.

PROJECT_CONTEXT section 6 plans to delete them. Keep `A4CameraFrameProvider.cs` until stage 5 is cut, or copy it out of the way first.

## 6. Suggested order of work

1. Finish the PROJECT_CONTEXT section 6 cleanup, rename the Android package, and confirm a build deploys to the Quest.
2. Open Unity, let it import the new files, and run the EditMode tests in the Test Runner. This is the first test that the asmdef setup is right.
3. Stage 1: pinch-to-place a flat 8x8 board using `BoardGeometry.SquareCenter` to place squares and `IsDark` to color them. Do this before any table detection. Then add the MRUK table snap.
4. Stage 2: spawn 32 pieces from `Position.Start()`. Grab with the Interaction SDK. On release, call `BoardGeometry.NearestSquare` then `Rules.IsLegal`. If illegal, return the piece to its square. On legal, call `Rules.Apply`, remove a captured piece, and check the returned winner. Keep a `Stack<Position>` of clones for undo. Keep game state in `Position` and treat the piece objects as a view of it.
5. Stage 2 UI: a poke-able panel with new game, undo, difficulty and hint buttons.
6. Stage 3: write the move server in the engine repo, then a Unity client that posts a position and validates the reply. Build the random C# opponent first so turn flow can be tested without the server.
7. Depth API occlusion if time allows, ahead of stages 4 and 5. The plan ranks it as the best visual gain per effort.

## 7. Open questions for the user

- The due date, and whether it is still 6 to 12 weeks from 2026-09-16.
- Whether Claude should write Unity scripts and edit the scene itself, or give steps for the user to do. PROJECT_CONTEXT section 3 records that the class assignments used steps only and that the choice for this project is unsettled.
- Whether the server should live in the engine repo (which owns the sources it needs) or be built from a copy of them here.
