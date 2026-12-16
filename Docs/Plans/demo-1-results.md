# Demo 1 Results

Goal: a minimal playable Breakthrough demo on Quest 3. Current version: v2.7 (`GameController.Version`). Last updated 2026-12-16.

## What exists

- A board of 64 tiles, 16 white and 16 black discs, built in code and drawn from a `Position`. The default square is 5 cm (`Tuning.squareSize`), so the board is 40 cm wide.
- The board rests on the table as a slab, 1 cm thick by default (the Thickness dial). Board-local height zero is its top surface, so the board transform sits that far above the placed point. The board buttons rest on the table beside it.
- Placement. At launch the board is placed by aiming at a table and pressing. It uses the depth-based environment raycast (real surface) and falls back to a plane 0.5 m below the head when no surface is hit. The status text says "(estimated height)" in that case. The Move Board button starts placement again.
- Input. Two buttons per hand do two different jobs.
  - Press window. Every press, grab and drop acts on what was pointed at or touched longest in the last `voteWindow` seconds (0.2 by default, the "Press window" dial), not counting the frame of the press or release, so the twitch of working a button cannot change the result (`Rules/VoteWindow.cs`). This covers squares, pieces, board buttons, panel buttons, touch grabs and ray drops. What is lit or swollen is what a press will act on. Board placement uses the pointer pose from one window earlier.
  - Solid pieces. The ray stops at the first piece it touches and picks that piece's square, and the reticle stops there (`BoardGeometry.TryPickSolid`). A selected piece also blocks the ray, so at a 30 degree pointing angle only the far part of the square directly behind it can be picked. While a piece is being dragged, only pieces it can capture are solid, so the player's own pieces do not hide legal squares.
  - Index finger (controller trigger or index pinch) is the ray. Press on a piece or square to select, then press a highlighted square to move. Press, hold and move the pointer to drag a piece along the ray. The piece stays home until the pointer has moved half a square on the board, so a tap never moves it.
  - Middle finger (controller grip or middle-finger pinch) grabs by touch. Reach until the hand point is inside the touch volume of one of your pieces (it enlarges as a hint), squeeze, and the piece stays in the hand. The hand point is the midpoint of thumb tip and the finger tip for a hand, and a point `controllerGrabOffset` in front of the tracked origin for a controller.
  - Thumbstick flick (controllers). Point at one of your pieces and push that controller's stick forward, left or right to move it, with no button press. The piece goes the way the stick points as seen from the side of the board you are on. Forward means within 30 degrees of straight, anything further round up to 120 degrees is that diagonal, and pulling back names no move (`Rules/QuickMove.cs`). The stick has to return to center before it acts again. While the ray is off the board, either stick scrolls the move list.
  - Mouse in the editor behaves like the ray, and the arrow keys are its thumbstick.
  - The ray shown is the one of the controller or hand used last.
- Premove. While the computer is to move (at least 0.5 s), a flick, a tap on a piece and a square, or a drag queues one move. It shows as a purple arrow and in the status text, and plays 0.25 s after the computer's reply if it is legal by then. A diagonal onto your own piece is accepted (to take back), and so is a straight step into an enemy piece that may move away. Picking up or tapping one of your pieces, pulling the stick back on one, pressing a square that is not a target, Undo, or New Game drops it.
- Vibration (`Haptics.cs`), on controllers. On by default: any move (the computer's too), captures, game end, the ray landing on a piece you can move, a refused move and a premove. Off by default: pick up, the ghost changing square during a drag, and button presses. The Buzz page of the tuning panel switches each one and sets strength and length.
- A translucent ghost shows the square a held piece will land on. Releasing plays the move. Releasing over no legal square sends the piece home and keeps it selected.
- Tuning panel, hidden at launch. The Tune button shows or hides a floating panel with +/- dials on four pages (Board, Touch, View, Buzz), Tight, Medium and Loose presets for the touch values, a Reset button and a Log values button. Values are saved on the device between runs (`Tuning.cs`, `TuningPanel.cs`). Log values writes one line starting `[Breakthrough TUNING] I like these values:` to the console and logcat, so the chosen numbers can be read back from the logs and baked in as defaults. Dials: board size (scales the whole board), board thickness, piece width as a fraction of a square, piece height in meters, occlusion on or off, table margin, touch radius and height above and below the board, controller grab offset, snap radius, snap window, ray line on or off and width, hit dot size, hand tip dot on or off and size, controller models hidden, and a debug view that draws every touch volume. Dials have no upper limit, and stop at zero only where a negative value means nothing. Thickness, table margin, reach above and below and the controller offset can go negative, and board size stops at 5 mm squares. At zero or negative thickness the board is a flat sheet, drawn over the table when below it.
- Depth occlusion. Real things in front of the board hide it, using Meta's Depth API (`EnvironmentDepthManager`, soft occlusion). Board, pieces, markers, ray, panels and text all use the shaders in `Assets/Shaders/Breakthrough`. A real surface only counts when it is higher above the table than the Table margin dial (1.5 cm by default), so the table's noisy depth does not eat into the board. The grab tip dot is never hidden, since the grab point is between the fingers or inside the real controller. The Occlusion dial turns it off.
- Controller models are hidden by default so passthrough shows through. A small dot marks the grab point instead.
- Capture visibility. A capture destination is marked with a red ring wider than the piece sitting on it, so it stays visible under the opponent piece.
- Turn indicator. The side to move slowly grows and shrinks (8% over 2.4 s, set by `breathAmount` and `breathPeriod` on `BoardView`). While the AI thinks, Black breathes. After a win, the winner's pieces breathe. Nothing breathes while placing.
- Status text above the move line reads "Breakthrough v2.x" in bold, then whose move it is. The version string is also in the console logs, so a stale build is easy to spot. Bump `Version` on every change.
- Board buttons on the near edge, in two rows. The front row holds game actions: New Game, Undo (dimmed with nothing to undo), Move Board (lit while placing). The second row holds what can be shown or hidden: Moves, Timer, Tune, AI Menu, each lit while on, ordered to match the side each panel opens on. Widths are proportional to the measured label widths and each row spans the board width.
- Opponent: a local alpha-beta player (`SimpleAI`) for Black, run on a worker thread.
- AI menu (`AiMenu`), right of the board in the same spot as the tuning panel (opening one closes the other), closed by its X or the AI Menu button. Opponent On/Off (off gives hot-seat play). Strength Easy (depth 1, random move 30% of the time, still takes a win), Normal (depth 3, the default) or Hard (depth 5). Move arrows Off (the default), Best or Top 3. The chosen options are lit.
- Move arrows. Drawn above the pieces for whichever person is to move, searched at depth 5 on a worker thread. Top 3 draws up to three: the alternatives are thinner and fainter, and only those scoring within 60 points of the best are shown, so a single arrow means one move stands out.
- Clocks (`ClockBar`) under the status text at the far edge, one per side, counting up from the first move, with the side to move lit. The Timer button hides them (time still counts).
- Move list (`MovesPanel`), left of the board: a scoresheet with a column per side, the latest move highlighted and the result as the last row. It shows 10 lines and scrolls with Older, Newer and Latest, by dragging the list with the ray, or with either thumbstick while pointing off the board. A scroll bar shows the position. While scrolled back, new moves do not push the view. Undo and New Game return to the newest move. Hidden or shown with the Moves button or its X, and remembered between runs.
- Going back from the move list. Pressing a move and releasing without dragging takes the game back to the position before that move (`GameController.RewindTo`). Hovering a move highlights it in orange, strikes out the moves that will be removed and shows "Undo N moves". Against the computer, pressing a Black move also removes the White move before it, the same as Undo, since the computer would otherwise move again at once. It works while the computer is thinking. Removed moves cannot be redone, and the clocks are not turned back.
- Panels, clocks and status text turn to face the player's head. The blank parts of a panel stop the ray, so a press on a panel never reaches the board behind it (except while placing the board).
- Game record. Every game is rewritten after each move to `games/<date_time>.txt` under `Application.persistentDataPath` (on the Quest, the app's `Android/data/com.pehz63.breakthroughmr/files`), with the players, result, times and all moves. The console logs the file path.
- Notation follows chess: `b2-b3`, `c4xd5` for a capture, `#` after the winning move, then the result `1-0` or `0-1`.
- Menu choices are saved in PlayerPrefs (`Options.cs`).
- Win detection through `Rules.Winner`.

## Fixes worth remembering

- Gravity. The Interaction SDK rig includes a `FirstPersonLocomotor` with gravity. With no floor collider the rig fell without end (y about -3976), which made the board vanish on the first press. `DisableLocomotors` sets `GravityFactor = 0` and disables every locomotor.
- Board drifting down (v2.2). The rig's world height rose during a session (0.50, 0.63, 0.99 m at successive placements), and the board looked like it sank. The Interaction SDK `FirstPersonLocomotor` keeps a character capsule that follows the head, collides with the board and panel colliders, steps up onto them and rewrites the rig height from the capsule. With gravity at 0 the rig never came back down. Two layers of fix: `DisableLocomotors` turns every `FirstPersonLocomotor` off (rechecked every 20 frames, logs `Disabled locomotor` if it had to), and the board pose is stored relative to `OVRCameraRig.trackingSpace` and reapplied each `LateUpdate`, so any rig movement carries the board with the room instead of leaving it behind. `LogRigMovement` writes `RIG MOVED old -> new` warnings so a recurrence names its cause. Not yet confirmed on the headset.
- Thumbsticks and locomotion. The rig's teleport, turn and slide interactors also read the thumbsticks. `DisableLocomotors` turns off the `LocomotionControllerInteractorGroup` and `MicroGesturesLocomotionHandInteractorGroup` objects, so a flick does not draw a teleport arc or turn arrows.
- Text rendering. The default TextMeshPro shader (TMP_SDF-Mobile) drew text at the wrong stereo depth in the headset, so labels floated up to 10 cm off and shifted with head movement. All text now uses `TextB_URP.mat`, which uses the URP Unlit shader graph `TextMeshPro/SRP/TMP_SDF-URP Unlit`. Any new TMP text needs `textMat` assigned.
- Play over Link. A drop to the Quest home around pressing Play is Meta's Link service crashing (`OVRServer_x64.exe` in `RemoteHeadset.dll`, listed in the Windows Application event log). Nine of eleven crashes, all at the same instruction, came within a second of Link setting up its video stream as the headset is put on, and two had no Unity VR session open. Link restarts by itself. Put the headset on first and press Play once Link is back. `%LOCALAPPDATA%\Oculus\Service_*.txt` has the Link side. Keep the Meta Quest Occlusion, Session and Lifecycle OpenXR features off for Standalone. With them on, the Link service crashed (in `ntdll.dll`) within about a second of each of the three depth sessions in the Link logs, and the last time left Unity hung until it was ended. Occlusion therefore runs only in a device build.

## Files

| File | Role |
|---|---|
| `Assets/Scripts/Breakthrough/BoardView.cs` | Tiles, pieces, move animation, selection markers, held piece and ghost, turn breathing, ray-to-square picking |
| `Assets/Scripts/Breakthrough/GameController.cs` | Game state, input, placement, grab and snap voting, buttons, status text, AI turn flow |
| `Assets/Scripts/Breakthrough/FloatingPanel.cs` | Shared panel style, buttons, text and facing for `TuningPanel`, `AiMenu`, `MovesPanel` and `ClockBar` |
| `Assets/Scripts/Breakthrough/Haptics.cs` | Controller vibration per game event |
| `Assets/Scripts/Breakthrough/Options.cs` | Saved AI, arrow, timer and move list choices |
| `Assets/Scripts/Breakthrough/Rules/*` | Unity-free rules, geometry, `SimpleAI`, `MoveLog` and `QuickMove` (flick and premove rules) (asmdef `Breakthrough.Rules`) |
| `Assets/Editor/BreakthroughSceneSetup.cs` | Menus `Breakthrough > Setup Scene` (rebuilds the scene objects and materials, safe to re-run) and `Breakthrough > Assign Ghost Materials` |
| `Assets/Shaders/Breakthrough/*` | Lit, unlit and text shaders that real objects can hide, sharing `BreakthroughOcclusion.hlsl` |
| `Assets/Materials/Breakthrough/*.mat` | Board, piece, marker, ghost, button, ray and text materials |

Scene changes: removed the A2 and A4 objects, the Object Detection block and the Passthrough Camera Access block. The class Cube is disabled and has no scripts. Added `Breakthrough Board`, `Breakthrough Game` and `Environment Depth` (depth manager plus environment raycast manager). Player settings changed to company `Pehz63`, product `Breakthrough MR`, package `com.pehz63.breakthroughmr`.

## Verified

In the editor and over Quest Link:

- Scripts compile with no console errors. Selecting a piece, an illegal move being rejected, a legal move being applied, and the AI replying within about 0.5 s all work through `GameController.PressAt`.
- AI self-play finished full games with only legal moves and legal hints. Hard beat Normal and Easy. Slowest move on the PC was about 1.1 s on Hard, slowest hint search about 0.55 s.
- v2.4 in a temporary editor scene, rendered from a seated viewpoint: both button rows, AI menu, tuning panel, move list (scrolling, dragging, result row, hiding), clocks, undo, New Game and the game record file.
- v2.5 solid pieces through `PressAt` in a temporary editor scene, with the board turned and moved: a shallow press on the top of a piece selects it, and a press past a selected piece reaches only the far part of the square behind. The vote window and ray and cylinder geometry have edit-mode tests.
- v2.6 going back from the move list, through `PressAt` in a temporary editor scene: hot-seat and against the computer, including while the computer was thinking, with no late computer move afterwards. The hover highlight was checked in a render.
- v2.6 flicks and premoves in a temporary editor scene, with the arrow keys as the stick: immediate and queued moves, cancel, refusal, tap premoves, a selection carried across the computer's reply, hot-seat flicks for Black, and which events ask for vibration. The premove arrow and Buzz page were checked in renders. Flick direction, column and premove rules have edit-mode tests.
- v2.7 occlusion in a temporary editor scene with a simulated depth map, hard and soft: a "hand" 8 cm above the table hides it, one 8 mm above does not, and 2 cm of table noise hides no pixels. The three shaders compile for Quest (Vulkan) and Link (Direct3D) stereo.
- v2.7 board thickness in a temporary editor scene: the tiles run from the table up to the board's top, the Thickness dial changes that live, and the buttons and the occlusion plane stay at table height.
- Placement, trigger input, the URP text shader and the wider equal-width buttons were checked in the headset over Link.
- v2.7 depth occlusion works in a device build on the headset.

## Not verified

- v2.7 in a device build: edge quality around hands and pieces held in the hand, whether 1.5 cm is the right table margin and 1 cm a good thickness, frame rate, and that text still sits at the right depth with its new shader.
- v2.4 to v2.6 on the headset: readability and placement of the panels, drag and thumbstick scrolling, arrows, running clocks, search times on the Quest (likely a few times slower than the PC on Hard), the feel of the press window on taps and grabs, the tap and drag threshold, and telling a move click from a list drag (the editor cannot simulate a press). Also the real thumbsticks, how each vibration feels, and that the rig's teleport and turn visuals stay away.
- The v2.1 defaults, which come from a tuning session on the headset (squares 5 cm, pieces 0.72 wide and 2.4 cm tall, touch volume 10 cm radius, snap radius 1.5 squares, snap window 0.2 s), have not been re-checked in a later session. The tuning panel is hidden at launch and opened with the Tune button.
- Hand pinch input and the environment raycast hitting a real table.

## How to test

1. Build and run on the Quest, or press Play over Quest Link with Spatial Data over Link enabled. Build steps: File > Build Profiles, pick Meta Quest, check that `breakthrough` is in the scene list, set Run Device, then Build and Run.
2. Aim at a table and press the trigger or pinch to place the board. Turn the board by walking, since it faces away from where you stand when placed.
3. Play White. Either tap a piece and then a highlighted square, or hold on a piece, move to a highlighted square and let go.
4. Check that White's pieces breathe on your turn and Black's while the AI thinks.

## Known gaps

- Occlusion is only as fine as the Quest's depth map, so edges around fingers are soft and lag fast movement. Real things lower than the table margin above the table do not hide it.
- No occlusion over Link, see Play over Link.
- No MRUK table-anchor snap.
- `A2Interaction`, `A3TalkingCube` and `A3TriggerInput` scripts are still in `Assets/Scripts`, unused. Deleting them needs a Unity editor action.
- Open work is tracked in `Docs/TODO.md`.
