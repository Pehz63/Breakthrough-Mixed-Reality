# TODO

Outstanding work for the Breakthrough MR demo. Completed items are marked `[x]` and kept for history. Update this file whenever work starts, finishes or is added.

## Open

- [ ] Delete the unused class scripts `A2Interaction.cs`, `A3TalkingCube.cs` and `A3TriggerInput.cs` from `Assets/Scripts` in the Unity editor.

## Done

- [x] Port the rules layer from the 2D engine repo (`Assets/Scripts/Breakthrough/Rules`) with its edit-mode tests.
- [x] Board, 32 pieces, move animation and selection markers (`BoardView`).
- [x] Placement on a real surface with a fallback plane, plus the Move Board button.
- [x] Tap-to-move with controller trigger, hand pinch and editor mouse.
- [x] Local alpha-beta opponent (`SimpleAI`) on a worker thread, with an AI on/off button.
- [x] Fix the board vanishing on the first press by disabling locomotor gravity.
- [x] Fix text floating and misaligned in the headset by using the URP Unlit TMP material.
- [x] Version string in the status text and logs.
- [x] Four buttons spanning the full board width, sized by label width (v0.9).
- [x] Capture destinations shown as a red ring around the opponent piece (v0.8).
- [x] Bold "Breakthrough v1.x" title above the move line (v0.9).
- [x] Breathing pieces for the side to move (v1.0).
- [x] Grab a piece, translucent ghost at the landing square, snap to the most-hovered square over the last 0.5 s (v1.1).
- [x] Update `Docs/Plans/demo-1-results.md` to the current state.
- [x] Tuning panel, debug view, hidden controller models, ray and touch grab split, pointer square highlight (v1.5).
- [x] Use the tuning panel (v1.5) on the headset to find good values for board size, piece size, touch volume, controller offset and snap. Press Log values and give the line to Claude to bake in as defaults.
- [x] Direct hand grab: reach to touch a piece, pinch or squeeze to hold it in the hand (v1.3). The ray grab stays as a fallback.
- [x] Board drift fix: disable the ISDK first-person locomotor and anchor the board to the tracking space (v2.2, awaiting headset confirmation).
- [x] Move recommendation arrows (v2.3).
- [x] Per-side timer that can be turned off (v2.3).
- [x] Record move history, on a panel and in a file per game (v2.3).
- [x] AI menu with on/off and strength settings (v2.3).
- [x] Move list with chess notation for wins, scrolling and hiding, clocks at the far edge, panels that face the player, and panel toggles in the board buttons (v2.4).
- [x] Pieces are solid to the pointer ray, and one press window covers every press, grab and drop (v2.5).
- [x] Click a move in the move list to go back to before it was played (v2.6).
- [x] Thumbstick flick to move the piece being pointed at (v2.6).
- [x] Premove while the computer is to move (v2.6).
- [x] Controller vibration for game events, adjustable in the tuning panel (v2.6).
- [x] Depth occlusion: real hands and objects in front of the board hide it (v2.7).
- [x] Board thickness, adjustable in the tuning panel, with the board resting on the table (v2.7).
