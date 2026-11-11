# Project Context and Handoff

Knowledge transfer for any new Claude session. Written 2026-11-11. Read this first, then verify anything marked "unverified" against the code before relying on it.

## 1. What this is

A student in a Mixed Reality class builds Unity apps for a Meta Quest 3. This repo is a personal project (Breakthrough) that was started by copying the student's class project, so it still contains class leftovers.

Folders, written relative to this repo's root:

| Project | Location | Notes |
|---|---|---|
| Breakthrough (this repo) | `.` | Fresh git history. Scene `Assets/breakthrough.unity`. |
| Class assignments A1 to A4 | `../A1 Setup/A1 Setup` | The original project the copy came from. Separate git repo. Scene `Assets/passthrough grabbable box.unity`. |

GitHub remote: `https://github.com/Pehz63/Breakthrough-Mixed-Reality` (private for now). `origin` is configured. Nothing had been committed or pushed as of this writing.

### Breakthrough goal

Recognize a real table through the headset, render an 8x8 checkerboard on it, and render simple pieces (black discs and white discs) so the user can play the board game Breakthrough in mixed reality.

Breakthrough rules (for game logic):
- 8x8 board. Each player starts with 16 pieces filling their two nearest rows.
- A piece moves one square forward, straight or diagonally forward, onto an empty square.
- A piece captures only diagonally forward, by moving onto an opponent piece's square. A straight move cannot capture.
- A player wins by moving a piece onto the opponent's home row, or by capturing every opposing piece.
- There are no draws.

## 2. Environment

- Unity 6000.6.3f1, Universal Render Pipeline template.
- Meta XR SDK `com.meta.xr.sdk.all` 207.0.0 (includes Interaction SDK, Passthrough, MR Utility Kit).
- `com.unity.ai.inference` 2.6.1.
- Target device: Meta Quest 3 (Android build). Editor testing also uses Quest Link on a Windows 11 PC.
- Shells: Bash is Git Bash, and PowerShell 5.1 is also available. `gh` was not on the Bash PATH when tried.
- Unity has an MCP bridge (`mcp__unity-mcp__*`) and there is a `metavr` MCP server for Quest docs and tooling.
- The scene file is large. Use Grep for facts in it and avoid reading it whole.

## 3. Working preferences

Applies everywhere:
- **Never state a Unity or Meta menu path from memory.** Verify against installed package source in `Library/PackageCache` or project files, or say plainly that it is unverified. Wrong paths wasted the user's time twice.
  - Verified: `Window > Meta > Tools > Building Blocks` (user confirmed).
  - Verified in uGUI source: `GameObject > UI (Canvas) > Canvas` and `GameObject > UI (Canvas) > Raw Image`.
  - Unverified: `Edit > Project Settings > Player` for this Unity version.
- **Never commit or push** without an explicit instruction in the current session.
- **Never print secrets.** Search for keys with count or file-list output only. A real API key was once printed into a session transcript by a grep that showed matching lines.
- **Writing voice** (from the user's global CLAUDE.md): no semicolons, no em or en dashes, no spaced hyphens used as dashes. Use `->` and `>=` instead of Unicode arrows or signs. Factual, non-marketing tone. Do not narrate edit history inside documents.
- Do not add to a project `CLAUDE.md` without confirming first with a multiple-choice question.

Stated during the class assignments only. Not confirmed for Breakthrough, so ask the user at the start of a session whether they want it here:
- **Teach, do not do.** For homework the user wanted to learn, so Claude gave steps and did not edit Unity assets, scenes or scripts or run Unity MCP commands.
- **Reply format.** Numbered action steps first, each with a sub-point labeled just "Why". No fluff, no recaps, no praise, many steps per reply.

For Breakthrough the user has not said which style they want. In this repo's setup session they allowed Claude to run file and git commands on the copy, but Unity editor work was still given as steps for the user to do.

## 4. History of the class assignments

All of A1 to A4 are finished by the student. The scripts are still present in this copy until removed (see section 6).

- **A1, setup.** Scene `passthrough grabbable box`, built from Meta Building Blocks: `[BuildingBlock] Camera Rig`, `[BuildingBlock] Passthrough`, `[BuildingBlock] Cube` (a grabbable cube), `[BuildingBlock] Controller Buttons Mapper`, `[BuildingBlock] HandGrabInstallationRoutine`, plus `Interaction Manager`, `Main Camera`, `Directional Light`.
- **A2, hand interaction.** `A2Interaction.cs` reads hand joint poses (default joint `HandIndex3`), shows each hand's joint position and rotation in TextMeshPro objects, reports whether the two joints are within `closeDistance` (0.05 m), and shows thumbs-up gesture messages.
- **A3, talking cube.** `A3TalkingCube.cs` plus `A3TriggerInput.cs`. Holding the right index trigger records microphone audio. Pipeline: speech-to-text, chat completion, text-to-speech, all through the university's OpenAI-compatible AI Gateway via the professor-supplied `AIGatewayHelpers.cs` (do not edit that file). The cube changes color with state. The API key is read from the `UMN_AI_KEY` environment variable when the serialized field is blank.
- **A4, object detection in the headset.** `A4CameraFrameProvider.cs` captures passthrough camera frames (`PassthroughCameraAccess` from package `com.meta.xr.mrutilitykit`) via `AsyncGPUReadback`. A3's cube then sends snapshots to the LLM as multimodal messages, and Meta's Object Detection building block runs on the local inference engine. Assignment text is in `Docs/A4.md`. The student reports A4 is finished.

## 5. Technical notes learned along the way

- Passthrough camera access needs "Enable Passthrough Camera Access" in the OVR project config (already enabled). OVRManager's "Permission Requests On Startup" section then shows `requestPassthroughCameraAccessPermissionOnStartup`.
- `PassthroughCameraAccess` members: `IsPlaying`, `IsUpdatedThisFrame`, `GetTexture()`, `CameraPosition` (Left or Right), `RequestedResolution` (default 1280x960), `CurrentResolution`.
- A Unity script's file name must match its class name to be attachable.
- World-space canvases: 1 unit is 1 meter, so a 640x480 canvas needs scale 0.001 to be about 0.64 m wide.
- Known class-project issues: passthrough flashes over Quest Link, and the microphone was not detected once after a PC restart.

## 6. Setup cleanup (leftovers from copying the class project)

This is not Breakthrough feature work. It exists only because the repo started as a copy of the class project, and it can be skipped or reordered if the user prefers.

Done:
- [x] Copied the original project without `.git`, `Library`, `Temp`, `Logs`, `obj`, `Builds`, `UserSettings`.
- [x] Confirmed the Unity `.gitignore` covers generated folders and does not ignore `.meta` files.
- [x] Deleted copied leftovers: `Assets/_Recovery/`, both `.apk` files, both `*_BackUpThisFolder_ButDontShipItWithYourGame` folders, `build/`, `TempAssembly.dll`, `.claude/`.
- [x] `git init -b main` and `git remote add origin`.
- [x] Scene renamed to `breakthrough` by the user.

Still to do:
- [ ] In the scene, remove `A2Interaction` and `A4CameraFrameProvider` from `Interaction Manager`, and remove `A3TalkingCube` and `A3TriggerInput` from `[BuildingBlock] Cube`. Keep the Cube for now as a reference for grabbable setup.
- [ ] Delete `A2Interaction`, `A3TalkingCube`, `A3TriggerInput`, `A4CameraFrameProvider` (and `AIGatewayHelpers` unless an AI opponent is wanted) from `Assets/Scripts`, then confirm a clean Console.
- [ ] Player settings: current values are Company `DefaultCompany`, Product Name `A1 Setup`, Android package `com.UnityTechnologies.com.unity.template.urpblank`. Change them so a Quest install does not overwrite the class app.
- [ ] First commit and push, only when the user says so.

## 7. Breakthrough feature work

Engine-side planning, decisions and the ported rules layer: `Docs/KNOWLEDGE_TRANSFER.md` and `Docs/ENGINE_INTEGRATION.md`. The plain C# rules item below is done as `Assets/Scripts/Breakthrough/Rules/`.

- [ ] Table detection. Expected approach is MR Utility Kit scene anchors with the TABLE label, which needs the Scene permission and a room scan (Space Setup) on the headset that marks a table. Exact component names, building block names, permission settings and label names are unverified for SDK 207.0.0. Check `Library/PackageCache/com.meta.xr.mrutilitykit*` and the Building Blocks window first. Scene anchors may not work over Quest Link in the editor, so on-device builds may be needed for testing.
- [ ] Fallback if table detection is unreliable: the user points at a surface or pinches a corner to place the board, and the board locks to that pose.
- [ ] Render an 8x8 board sized to the table top and aligned to its long axis.
- [ ] Pieces: 16 black and 16 white discs, selectable and movable by hand or controller, snapping to squares.
- [ ] Game logic: legal moves, captures, turn order, win detection. Keep the rules in a plain C# class with no Unity dependencies so it can be unit tested.
- [ ] Optional later: an AI opponent, through the gateway helper or a simple minimax player.

## 8. Gotchas

- `robocopy` exit codes 0 to 7 all mean success.
- Deleting assets in Explorer leaves orphaned `.meta` files. Delete in the Unity Project window.
- Remove a component from a GameObject before deleting its script, or Unity leaves "Missing Script" entries.
- Never commit `Library`, builds, or `_Recovery` scene backups. Scene backups can contain serialized secrets.
- Commit `.meta` files.
- `Docs/A4.md` is the A4 assignment text, carried over from the class project.
