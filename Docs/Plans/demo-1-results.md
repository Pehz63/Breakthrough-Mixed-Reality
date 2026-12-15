# Demo 1 Results

Goal: a minimal playable Breakthrough demo on Quest 3. Current version: v2.1 (`GameController.Version`). Last updated 2026-12-15.

## What exists

- A board of 64 tiles, 16 white and 16 black discs, built in code and drawn from a `Position`. The default square is 5 cm (`Tuning.squareSize`), so the board is 40 cm wide.
- Placement. At launch the board is placed by aiming at a table and pressing. It uses the depth-based environment raycast (real surface) and falls back to a plane 0.5 m below the head when no surface is hit. The status text says "(estimated height)" in that case. The Move Board button starts placement again.
- Input. Two buttons per hand do two different jobs. Presses use the pointer pose from 8 frames earlier, because pressing nudges the pointer.
  - Index finger (controller trigger or index pinch) is the ray. Press on a square to select the piece on it, then press a highlighted square to move. Press and hold to drag a piece along the ray. The square under the ray is highlighted and a dot marks where the ray meets the board.
  - Middle finger (controller grip or middle-finger pinch) grabs by touch. Reach until the hand point is inside the touch volume of one of your pieces (it enlarges as a hint), squeeze, and the piece stays in the hand. The hand point is the midpoint of thumb tip and the finger tip for a hand, and a point `controllerGrabOffset` in front of the tracked origin for a controller.
  - Mouse in the editor behaves like the ray.
- A translucent ghost shows the square a held piece will land on. Releasing plays the move. The landing square is the legal square with the most hover time in the last `voteWindow` seconds (0.5 by default), and the release frame is not sampled, so the flick of letting go cannot change it. Releasing over no legal square sends the piece home and keeps it selected. A quick press and release acts as a tap.
- Tuning panel, hidden at launch. The Tune button at the near right corner shows or hides a floating panel with +/- dials on three pages (Board, Touch, View), Tight, Medium and Loose presets for the touch values, a Reset button and a Log values button. Values are saved on the device between runs (`Tuning.cs`, `TuningPanel.cs`). Log values writes one line starting `[Breakthrough TUNING] I like these values:` to the console and logcat, so the chosen numbers can be read back from the logs and baked in as defaults. Dials: board size (scales the whole board), piece width as a fraction of a square, piece height in meters, touch radius and height above and below the board, controller grab offset, snap radius, snap window, ray line on or off and width, hit dot size, hand tip dot on or off and size, controller models hidden, and a debug view that draws every touch volume.
- Controller models are hidden by default so passthrough shows through. A small dot marks the grab point instead.
- Capture visibility. A capture destination is marked with a red ring wider than the piece sitting on it, so it stays visible under the opponent piece.
- Turn indicator. The side to move slowly grows and shrinks (8% over 2.4 s, set by `breathAmount` and `breathPeriod` on `BoardView`). While the AI thinks, Black breathes. After a win, the winner's pieces breathe. Nothing breathes while placing.
- Status text above the move line reads "Breakthrough v1.x" in bold, then whose move it is. The version string is also in the console logs, so a stale build is easy to spot. Bump `Version` on every change.
- Four buttons on the near edge of the board plus the Tune button: New Game, Undo, Move Board, AI On/Off. Their widths are proportional to the measured label widths and together span the full board width, so the longer labels fit at the same text size.
- Opponent: a local depth 3 alpha-beta player (`SimpleAI`) for Black, run on a worker thread. Turning the AI off gives hot-seat play.
- Win detection through `Rules.Winner`.

## Fixes worth remembering

- Gravity. The Interaction SDK rig includes a `FirstPersonLocomotor` with gravity. With no floor collider the rig fell without end (y about -3976), which made the board vanish on the first press. `GameController.Start` sets `GravityFactor = 0` on every locomotor.
- Board drifting down (v2.2). The rig's world height rose during a session (0.50, 0.63, 0.99 m at successive placements), and the board looked like it sank. The Interaction SDK `FirstPersonLocomotor` keeps a character capsule that follows the head, collides with the board and panel colliders, steps up onto them and rewrites the rig height from the capsule. With gravity at 0 the rig never came back down. Two layers of fix: `DisableLocomotors` turns every `FirstPersonLocomotor` off (rechecked every 20 frames, logs `Disabled locomotor` if it had to), and the board pose is stored relative to `OVRCameraRig.trackingSpace` and reapplied each `LateUpdate`, so any rig movement carries the board with the room instead of leaving it behind. `LogRigMovement` writes `RIG MOVED old -> new` warnings so a recurrence names its cause. Not yet confirmed on the headset.
- Text rendering. The default TextMeshPro shader (TMP_SDF-Mobile) drew text at the wrong stereo depth in the headset, so labels floated up to 10 cm off and shifted with head movement. All text now uses `TextB_URP.mat`, which uses the URP Unlit shader graph `TextMeshPro/SRP/TMP_SDF-URP Unlit`. Any new TMP text needs `textMat` assigned.
- Play over Link. Strobing or a crash on pressing Play is an editor and OpenXR session problem. Restarting Unity (and Link if needed) clears it. Environment Depth errors in Play are expected, because the Occlusion feature is on for Android only.

## Files

| File | Role |
|---|---|
| `Assets/Scripts/Breakthrough/BoardView.cs` | Tiles, pieces, move animation, selection markers, held piece and ghost, turn breathing, ray-to-square picking |
| `Assets/Scripts/Breakthrough/GameController.cs` | Game state, input, placement, grab and snap voting, buttons, status text, AI turn flow |
| `Assets/Scripts/Breakthrough/Rules/*` | Unity-free rules, geometry and `SimpleAI` (asmdef `Breakthrough.Rules`) |
| `Assets/Editor/BreakthroughSceneSetup.cs` | Menus `Breakthrough > Setup Scene` (rebuilds the scene objects and materials, safe to re-run) and `Breakthrough > Assign Ghost Materials` |
| `Assets/Materials/Breakthrough/*.mat` | Board, piece, marker, ghost, button, ray and text materials |

Scene changes: removed the A2 and A4 objects, the Object Detection block and the Passthrough Camera Access block. The class Cube is disabled and has no scripts. Added `Breakthrough Board`, `Breakthrough Game` and `Environment Depth` (depth manager plus environment raycast manager). Player settings changed to company `Pehz63`, product `Breakthrough MR`, package `com.pehz63.breakthroughmr`.

## Verified

In the editor and over Quest Link:

- Scripts compile with no console errors. Selecting a piece, an illegal move being rejected, a legal move being applied, and the AI replying within about 0.5 s all work through `GameController.PressAt`.
- AI self-play at depth 3 and 4 finished full games with only legal moves. Slowest move on the PC was about 50 ms at depth 3 and about 470 ms at depth 4.
- Placement, trigger input, the URP text shader and the wider equal-width buttons were checked in the headset over Link.

## Not verified

- The v2.1 defaults, which come from a tuning session on the headset (squares 5 cm, pieces 0.72 wide and 2.4 cm tall, touch volume 10 cm radius, snap radius 1.5 squares, snap window 0.2 s), have not been re-checked in a later session. The tuning panel is hidden at launch and opened with the Tune button.
- Hand pinch input, the environment raycast hitting a real table, and the standalone Quest build.
- Whether the depth permission prompt appears. `sceneSupport` is already set to Required in the project config.

## How to test

1. Build and run on the Quest, or press Play over Quest Link with Spatial Data over Link enabled. Build steps: File > Build Profiles, pick Meta Quest, check that `breakthrough` is in the scene list, set Run Device, then Build and Run.
2. Aim at a table and press the trigger or pinch to place the board. Turn the board by walking, since it faces away from where you stand when placed.
3. Play White. Either tap a piece and then a highlighted square, or hold on a piece, move to a highlighted square and let go.
4. Check that White's pieces breathe on your turn and Black's while the AI thinks.

## Known gaps

- Hand-versus-virtual occlusion. Virtual objects draw over passthrough, so a real hand in front of the board is still covered by the board. Hiding it needs Meta depth occlusion (Environment Depth with occlusion shaders on the board materials), which works on device builds but not over Link in this project.
- No MRUK table-anchor snap.
- `A2Interaction`, `A3TalkingCube` and `A3TriggerInput` scripts are still in `Assets/Scripts`, unused. Deleting them needs a Unity editor action.
- Open work is tracked in `Docs/TODO.md`.
