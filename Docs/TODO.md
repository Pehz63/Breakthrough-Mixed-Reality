# TODO

Outstanding work for the Breakthrough MR demo. Completed items are marked `[x]` and kept for history. Update this file whenever work starts, finishes or is added.

## Open

- [ ] Check on the headset: ray grab, middle-finger touch grab, ghost snap, breathing, title line, button widths. Report what looks wrong.
- [ ] Test hand pinch input and the real-table environment raycast on the headset.
- [ ] Do a standalone Quest build (File > Build Profiles > Meta Quest) and confirm it matches Play over Link, including the ghost materials.
- [ ] Delete the unused class scripts `A2Interaction.cs`, `A3TalkingCube.cs` and `A3TriggerInput.cs` from `Assets/Scripts` in the Unity editor.
- [ ] Rotate the API key used by the leftover A4 assets (`AIGatewayHelpers.cs`), and remove those assets if they are no longer needed.
- [ ] Use the tuning panel (v1.5) on the headset to find good values for board size, piece size, touch volume, controller offset and snap. Press Log values and give the line to Claude to bake in as defaults.
- [ ] Depth occlusion so a real hand in front of the board hides the board. Needs the Environment Depth occlusion shaders on the board materials and a device build.
- [ ] MRUK table-anchor snap.
- [ ] Confirm the legal-move dots are readable (they are green, not white) and the black ghost is visible on dark squares. Tune `AssignGhostMaterials` if not.
- [ ] Create the project `CLAUDE.md` (commit workflow, build and test notes, doc sync rules, project goal). It needs a multiple-choice confirmation of its contents first.
- [ ] Mirror the project goal and key decisions into `Docs/Memories/` as a portable copy of the auto-memory entries.
- [ ] Commit the work when the developer asks.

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
- [x] Direct hand grab: reach to touch a piece, pinch or squeeze to hold it in the hand (v1.3). The ray grab stays as a fallback.
