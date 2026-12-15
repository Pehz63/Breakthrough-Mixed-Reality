# Demo 1 Results

Goal: a minimal playable Breakthrough demo on Quest 3. Current version: v1.3 (`GameController.Version`). Last updated 2026-12-14.

## What exists

- A board of 64 tiles, 16 white and 16 black discs, built in code and drawn from a `Position`. Squares are 5 cm, so the board is 40 cm wide.
- Placement. At launch the board is placed by aiming at a table and pressing. It uses the depth-based environment raycast (real surface) and falls back to a plane 0.5 m below the head when no surface is hit. The status text says "(estimated height)" in that case. The Move Board button starts placement again.
- Input. A controller ray with the index trigger, a hand pinch ray, or the mouse in the editor. Presses use the pointer pose from 8 frames earlier, because pressing nudges the pointer.
- Moving pieces, two ways:
  - Tap. Press a piece to select it, which highlights its legal squares (green dots, red rings for captures), then press a highlighted square.
  - Hand grab. Reach until the hand touches one of your pieces (it enlarges slightly as a hint), then pinch, or squeeze the trigger or grip on a controller. The piece stays in the hand, and a translucent ghost shows the square it will land on. Releasing plays the move. The hand point is the midpoint of thumb tip and index tip for a hand, and a point `controllerGrabOffset` (5 cm) in front of the tracked origin for a controller.
  - Ray grab. Pressing on a piece from a distance also picks it up and drags it along the ray, as a fallback when nothing is in reach.
  - Snap rule for both. The landing square is the legal square with the most hover time in the last 0.5 s, and the release frame is not sampled, so the flick of letting go cannot change it. Releasing over no legal square sends the piece home and keeps it selected. A quick press and release acts as a tap.
- Capture visibility. A capture destination is marked with a red ring wider than the piece sitting on it, so it stays visible under the opponent piece.
- Turn indicator. The side to move slowly grows and shrinks (8% over 2.4 s, set by `breathAmount` and `breathPeriod` on `BoardView`). While the AI thinks, Black breathes. After a win, the winner's pieces breathe. Nothing breathes while placing.
- Status text above the move line reads "Breakthrough v1.1" in bold, then whose move it is. The version string is also in the console logs, so a stale build is easy to spot. Bump `Version` on every change.
- Four buttons on the near edge of the board: New Game, Undo, Move Board, AI On/Off. Their widths are proportional to the measured label widths and together span the full board width, so the longer labels fit at the same text size.
- Opponent: a local depth 3 alpha-beta player (`SimpleAI`) for Black, run on a worker thread. Turning the AI off gives hot-seat play.
- Win detection through `Rules.Winner`.

## Fixes worth remembering

- Gravity. The Interaction SDK rig includes a `FirstPersonLocomotor` with gravity. With no floor collider the rig fell without end (y about -3976), which made the board vanish on the first press. `GameController.Start` sets `GravityFactor = 0` on every locomotor.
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

- Grab and ghost snapping, the breathing indicator, the title line, the capture rings and the proportional button widths (v0.8 to v1.1) have not been confirmed on the headset.
- Hand pinch input, the environment raycast hitting a real table, and the standalone Quest build.
- Whether the depth permission prompt appears. `sceneSupport` is already set to Required in the project config.

## How to test

1. Build and run on the Quest, or press Play over Quest Link with Spatial Data over Link enabled. Build steps: File > Build Profiles, pick Meta Quest, check that `breakthrough` is in the scene list, set Run Device, then Build and Run.
2. Aim at a table and press the trigger or pinch to place the board. Turn the board by walking, since it faces away from where you stand when placed.
3. Play White. Either tap a piece and then a highlighted square, or hold on a piece, move to a highlighted square and let go.
4. Check that White's pieces breathe on your turn and Black's while the AI thinks.

## Known gaps

- The hand grab is not tested on the headset yet. The controller grab point offset and the reach window (square containing the hand point, 3 cm below to 9 cm above the board) may need tuning.
- No MRUK table-anchor snap and no board-size adjustment. Squares are 5 cm (`BoardView.squareSize`).
- `A2Interaction`, `A3TalkingCube` and `A3TriggerInput` scripts are still in `Assets/Scripts`, unused. Deleting them needs a Unity editor action.
- No commit has been made. Open work is tracked in `Docs/TODO.md`.
