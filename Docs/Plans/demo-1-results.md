# Demo 1 Results

Date: 2026-11-11. Goal: a minimal playable Breakthrough demo on Quest 3.

## What exists

- A board of 64 tiles, 16 white and 16 black discs, built in code and drawn from a `Position`.
- Tap-to-move input. A controller ray with the index trigger, or a hand pinch ray, selects a piece, highlights its legal squares (green, red for captures), then selects the destination. Illegal squares are ignored.
- Placement. At launch the board is placed by aiming at a table and pressing. It uses the depth-based environment raycast (real surface) and falls back to a plane 0.5 m below the head when no surface is hit. The status text says "(estimated height)" in that case.
- Four buttons on the near edge of the board: New Game, Undo, Move Board, AI On/Off.
- Opponent: a local depth 3 alpha-beta player (`SimpleAI`) for Black, run on a worker thread. Turning the AI off gives hot-seat play.
- Win detection through `Rules.Winner`.

## Files

| File | Role |
|---|---|
| `Assets/Scripts/Breakthrough/BoardView.cs` | Tiles, pieces, move animation, selection markers, ray-to-square picking |
| `Assets/Scripts/Breakthrough/GameController.cs` | Game state, input, placement, buttons, status text, AI turn flow |
| `Assets/Scripts/Breakthrough/Rules/SimpleAI.cs` | Unity-free opponent |
| `Assets/Editor/BreakthroughSceneSetup.cs` | Menu `Breakthrough > Setup Scene`. Rebuilds the scene objects and materials, safe to re-run |
| `Assets/Materials/Breakthrough/*.mat` | Board, piece, marker, button and ray materials |

Scene changes: removed the A2 and A4 objects, the Object Detection block and the Passthrough Camera Access block. The class Cube is disabled and has no scripts. Added `Breakthrough Board`, `Breakthrough Game` and `Environment Depth` (depth manager plus environment raycast manager). Player settings changed to company `Pehz63`, product `Breakthrough MR`, package `com.pehz63.breakthroughmr`.

## Verified in the editor (no headset)

- Scripts compile. Selecting a piece, an illegal move being rejected, a legal move being applied, and the AI replying within about 0.5 s all work through `GameController.PressAt`.
- AI self-play at depth 3 and 4 finished full games with only legal moves. Slowest move on the PC was about 50 ms at depth 3 and about 470 ms at depth 4.
- A rendered frame shows the board, pieces, status text and buttons.

## Not verified

- Anything on the headset: ray and pinch input, the environment raycast hitting a real table, text size, board scale at 5 cm squares, and the Quest build itself.
- Whether the depth permission prompt appears. `sceneSupport` is already set to Required in the project config.

## How to test

1. Build and run on the Quest (or press Play over Quest Link with Spatial Data over Link enabled).
2. Aim at a table and press the trigger or pinch to place the board. Turn the board by walking, since it faces away from where you stand when placed.
3. Play White. Select a piece, then a highlighted square.

## Known gaps and next steps

- Pieces are not grabbable. Grab-and-snap through the Interaction SDK is the next upgrade.
- No MRUK table-anchor snap and no board-size adjustment. Squares are 5 cm (`BoardView.squareSize`).
- `A2Interaction`, `A3TalkingCube` and `A3TriggerInput` scripts are still in `Assets/Scripts`, unused. Deleting them needs a Unity editor action.
- No commit has been made.
