# Breakthrough MR

A mixed reality version of the board game Breakthrough for Meta Quest 3, made as the final project for a mixed reality class. Place a board on a real surface, then play against a built-in AI or have two players share the headset.

The rules: each side has 16 pieces. A piece moves one square forward, straight or diagonally, and captures only diagonally. The first player to reach the far row, or to capture every opposing piece, wins.

## Requirements

- Meta Quest 3 with developer mode on
- To build from source, Unity 6000.6.3f1 with Android Build Support. Packages, including the Meta XR All-in-One SDK 207, download automatically from `Packages/manifest.json`

## Build from source

1. Open this folder in Unity.
2. Open the scene `Assets/breakthrough.unity`.
3. In the Build Profiles window, activate the **Meta Quest** profile.
4. Connect the headset by USB and choose **Build And Run**.

Play mode over Quest Link also works, except for depth occlusion, which needs a build.

## Install the prebuilt app

1. Download the APK from this repository's Releases page.
2. Connect the headset by USB.
3. Install the APK with Meta Quest Developer Hub or `adb install -r <path to the APK>`.
4. Open **Breakthrough** from the headset's app library.

If the install fails because of a signature mismatch, another app with the same package ID is already on the headset. Uninstall it first with `adb uninstall com.UnityTechnologies.com.unity.template.urpblank`.

## Controls

| Action | Controllers | Hands |
|---|---|---|
| Place the board, press buttons | Trigger | Index pinch |
| Pick a piece and a square, or drag | Trigger | Index pinch |
| Grab a piece by touch | Grip | Middle pinch |
| Move a piece by flicking | Point at it, push the thumbstick left, right or forward | Not available |
| Scroll the move list | Thumbstick up or down while pointing away from the board | Drag the list |

Buttons along the near edge of the board: New Game, Undo, Move Board, Moves, Timer, Tune and AI Menu.

## Tests

17 EditMode tests in `Assets/Tests/EditMode` cover the rules layer. Run them from Unity's Test Runner.

## Project layout

| Path | Contents |
|---|---|
| `Assets/Scripts/Breakthrough/Rules` | Rules, AI and move log, with no Unity dependency |
| `Assets/Scripts/Breakthrough` | Game controller, board view, menus and tuning |
| `Assets/Shaders/Breakthrough` | Depth occlusion shaders |
| `Assets/Editor` | Scene setup script |
| `Docs` | Report, plans and notes |

The scripts directly in `Assets/Scripts` are left over from class assignments, and the game does not use them.

## Credits

Breakthrough was designed by Dan Troyka. The rules layer comes from my 2D Breakthrough engine. Built with Unity, the Meta XR SDK and the Liberation Sans font (SIL Open Font License 1.1). The code was written with Claude Code.
