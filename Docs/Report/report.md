<!--
TODO: delete this comment before pasting into Google Docs. Search for TODO to find everything left to remove or do.
Format: Markdown here, pasted into a Google Doc, exported to PDF. Solo project. Needs more than 1500 words and screenshots.
Word budget for the final report (aim about 1700 so the 1500 minimum is safe):
  Motivation and Goal ........ 200
  Design and Implementation .. 450
  Development Process ........ 650
  Reflection ................. 250 (work distribution 80, evaluation 170)
  Acknowledgments ............ 80
Screenshots: only v1.0 (frames from video) and v2.1 or later exist.
Draft total without TODO material: about 1950 words.
-->

# Breakthrough MR: A Mixed Reality Breakthrough Board Game for Quest 3

Zeph Johnson. Solo project, built with Claude Code as the coding assistant.

## 1. Motivation and Goal

Can Breakthrough be implemented in mixed reality to get the advantages of both digital and physical board gaming? Each medium offers something the other does not. A real board can be touched, sits in real space and is shared with another person. A digital game can offer a bot to play against, move recommendations from an engine and a memory of every move. My goal was to get as many of the advantages as I could of digital and physical board gaming all at once.

Breakthrough was invented by Dan Troyka in 2000 and won the 2001 8x8 Game Design Competition. It is like chess with only pawns. Each side starts with 16, which move one square forward, either straight or diagonally, and capture only diagonally. The first player to get a piece across the board wins. I recreated the game and trained bots to play it as a personal project this summer, so for this project the open question was not the game but the interaction.

The result I aimed for combines recognition of the environment with digital manipulation.

**Intended users:** board game players who like a physical board but also want a computer's help, playing alone against the AI or playing with a friend.

**Expected features:**

- A board that sits on a real table
- Pieces that can be picked up by hand
- A bot opponent and move suggestions
- Undo, clocks and a move history

## 2. Design and Implementation

**User experience and interaction flow**

- The player aims at any surface and pulls the trigger or pinches to place the board. Real hands and objects in front of the board hide it.
- There are four ways to move a piece:
  - Point and click: the index finger (trigger or index pinch) is a ray that picks a piece and then a square.
  - Point and drag: press on a piece, move the ray and release over a square.
  - Grab by hand: the middle finger (grip or middle pinch) picks up the piece the hand reaches.
  - Thumbstick flick (controllers only): point at a piece and flick left, right or forward, with no button press.
- Feedback: targets light up, legal squares and captures are marked, a ghost shows where a held piece will land, the side to move breathes and the controller vibrates.
- The opponent is an AI at three strengths, or one player controls both sides. Optional arrows suggest the best move or the top three, and one premove can be queued while the AI is to move.
- Buttons along the near edge start and undo games, move the board and open the move list, timers, tuning and AI menus. Clicking a past move undoes to it.

**System design**

- A rules assembly with no Unity dependency holds the position, legal moves, AI and move log, and is covered by tests.
- `BoardView` only draws.
- `GameController` owns input, placement, moves and turn flow.
- The menus share one panel class, and `Tuning` collects the values that affect feel so they can be changed in the headset.

**Major implementation choices**

- Meta's environment raycast finds a real surface for the board.
- The board's position is stored relative to the headset's tracking space, so it stays put in the room.
- The AI is an alpha beta search that runs off the main thread.
- Pressing a button nudges the hand, so each press acts on whatever was targeted longest in the previous 0.2 s.
- Occlusion uses Meta's Depth API with custom shaders.

**Tools and platforms**

Unity 6, the Universal Render Pipeline, Meta XR SDK (Interaction SDK, environment raycast, Depth API), OpenXR, Quest 3 and Claude Code.

![Diagram of the app's parts and the data flow between them](architecture.png)
 TODO check this embeds right
*Figure: the main parts of the app and what passes between them.*

## 3. Development Process

### Groundwork (before v0.1)

I started from the class A4 project, ported the rules layer of my 2D engine with its tests and added a simple AI.

### v0.1: Board and pieces render with misplaced labels and placement breaks

The first build had tap to move, table placement and the AI. In the headset, pressing the trigger made the board vanish and text labels sat in the wrong places.

### v0.5: Gravity fix

The SDK's camera rig includes gravity and the scene had no floor, so the player fell thousands of meters while the board stayed behind. My first two guesses at the cause were wrong, which taught me to log positions before theorizing.

### v0.7: Fix text position with URP shader

Text floated up to 10 cm from its place and shifted as I tilted my head. Comparing three materials side by side showed that the default text shader was the cause.

> **[TODO optional screenshot, v2.1 or later: crisp aligned labels on the buttons.]**

### v1.0: Indicate player-to-move with breathe effect, resize buttons to fit

Headset testing also showed that the dot marking a legal move hid under the piece to be captured, so captures got a larger red ring. The breathing pieces replaced a plain text turn indicator.

> **[TODO screenshot, frame from the v1.0 video: full width buttons, red capture ring, breathing pieces.]**

### v2.0: Grab pieces with ghost snap and hand grab

The first grab held pieces on the end of the pointer ray. That was not what I meant by grabbing, which was reaching out and touching a piece, so a direct hand grab was added. To keep the release from flicking a piece elsewhere, it lands on the square hovered longest just before letting go.

### v2.1: Tuning panel, ray and touch grab split, tuned defaults

Pieces were too small, controllers too big and hitboxes much taller than the pieces. Instead of guessed fixes, I asked for dials I could turn live in the headset, and Claude Code added a debug view of the hitboxes alongside them.

> **[TODO screenshot, v2.1 or later: the tuning panel beside the board.]**
> **[TODO screenshot, v2.1 or later: the debug view showing touch volumes around pieces.]**

### v2.2: Fix board drifting down: disable ISDK locomotor, anchor board to tracking space

For many versions the board would sometimes sink. I told Claude Code it had missed the root cause, and it had: the v0.5 fix only removed gravity. The SDK's movement system was still running, so it climbed onto the board and panels and raised the camera, which made the board look lower. The drift has not returned, though it was too intermittent to prove fixed.

### v2.3: Add AI menu with strength settings, move arrows, timers and move history

Easy, Normal and Hard search one, three and five turns ahead, and Easy also plays some moves at random. Arrows show alternative moves only when they score close to the best.

### v2.4: Rework move list and clocks: win notation, scrolling, hiding, viewer-facing panels

The v2.3 panel felt lazily made. It had no win marker, no scrolling, no way to hide it and no link to the buttons. All were added, and panels now turn to face the player.

> **[TODO screenshot, v2.1 or later: the move list, clocks, AI menu and both button rows.]**

### v2.5: Make pieces solid to the pointer and apply the press window to every press

The ray passed through tall pieces and hit the square behind, so pieces became solid to it. My own pieces then caught the ray while dragging, so during a drag only capturable pieces block it. The press window I had tuned applied only to drops, and now covers every press.

### v2.6: Add thumbstick flicks, premoves, vibration settings and click-to-undo in the move list

I wanted to play quickly by flicking. A trigger flick would send the piece back, because the press window favors where the flick started, so I chose thumbstick flicks, which need no press.

> **[TODO screenshot, v2.1 or later: the purple premove arrow while the computer is to move.]**

### v2.7: Add depth occlusion and a tunable board thickness

Depth data is noisy near the table, so occlusion ignores surfaces just above it. I also asked why the tuning dials had limits. They were guesses, so they were removed, and the board can now even be recessed into the table.

> **[TODO screenshot, v2.7: my hand in front of the board, hiding part of it.]**

### Crashes

Meta's Quest Link, which streams the app from my PC, crashed repeatedly, both when depth features ran over it and later on its own when I put the headset on.

## 4. Reflection

**Work distribution.** This was a solo project. I set the direction, made the design decisions and tested in the headset, and Claude Code wrote the code and diagnosed problems. My proposal laid out six milestones over weeks 5 to 12, followed by two weeks of polish and writing.

| Milestone | Weeks | Outcome |
|---|---|---|
| 1. Virtual board on a real table | 5-6 | Done by the 11/11 progress report, by aiming at a surface instead of scanning the room |
| 2. Playable two-sided game | 7-8 | Point and click by 11/11, grabbing by hand in December |
| 3. Player vs bot | 9 | Done by 11/11 |
| 4 and 5. Adjustable opponent and move hints | 10 | Done in December |
| 6. Virtual pieces on a physical board | 11-12 | Not done |

Everything I listed as next in the progress report (picking pieces up, move arrows and a timer) is done, as is move history, which had been a stretch goal. The time planned for recognizing a real board went instead to how the pieces handle, quick moves and depth occlusion. Link crashes cut into the polish weeks, and I did not benchmark performance. In hindsight a lot of the issues took a lot of time to resolve because I kept trying one solution at a time instead of finding a way to build and test multiple solutions at once. The slow turnaround of getting it running on the headset is a cost I'm not used to paying.

**Evaluation.** This was an informal self evaluation of the values that affect how the game feels. While playing in the headset, I changed them on the live tuning panel until they felt right, then logged the result. The table compares Claude Code's starting guesses with what I chose.

| Setting | Start | Chosen |
|---|---|---|
| Square width | 6 cm | 5 cm |
| Piece height | 1.4 cm | 2.4 cm |
| Grab reach around a piece | 3 cm | 10 cm |
| Drop snap distance | 0.85 squares | 1.5 squares |
| Press window | 0.5 s | 0.2 s |
| Controller grab point | 5 cm ahead | 2 cm behind |

Grabbing and dropping needed to be far more forgiving in space than first guessed, but less patient in time. I more than tripled the grab reach and nearly doubled the snap distance, while cutting the press window to less than half. The chosen 0.2 s is close to human reaction time. The taller pieces later got in the way of the pointer ray, which led to solid pieces in v2.5. The main limit of this evaluation is that its one tester also built the game.

**What I learned.** The best experience came from features inspired by both kinds of play: grabbing a piece comes from the physical game, and arrows and undo come from the digital one. Small details, such as where the ray stops or how long a press is remembered, changed how the game felt, and only iterating got them right. Agreeing on what a word like "grab" meant before building beat rebuilding it.

**Limitations and future work.** The biggest limitation is the lack of multiplayer, since two people have to share one headset. Next would be milestone 6, recognizing a real checkerboard and rendering virtual pieces on it. After that the app could follow a fully real game, or a half real one where a bot controls the other side. A voice agent could run commands such as "Flip board so I play as black", "Hard difficulty" or "b3-c". Shared play across headsets would bring back playing with others.

## 5. Acknowledgments

Claude Code, from Anthropic, wrote the code and analyzed logs. The app uses Unity, the Universal Render Pipeline, TextMeshPro with the Liberation Sans font and the Meta XR SDK. Breakthrough was designed by Dan Troyka. I reused the rules layer of my own 2D Breakthrough engine and started from the class A4 project. No external datasets, images or 3D models were used. Thanks to the professor for the feedback on feature prioritization and ideas on how to approach board recognition.

**References**

- Code for this project: https://github.com/Pehz63/Breakthrough-Mixed-Reality
- Breakthrough (board game), Wikipedia: https://en.wikipedia.org/wiki/Breakthrough_(board_game)
- Environment raycasting, MR Utility Kit: https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-environment-raycast/
- OVRCameraRig: https://developers.meta.com/vr/documentation/unity/unity-ovrcamerarig/
- Hand joint positions, Interaction SDK: https://developers.meta.com/vr/documentation/unity/unity-isdk-get-bone-position/
- Depth API: https://developers.meta.com/horizon/documentation/unity/unity-depthapi-overview/
- TextMeshPro: https://docs.unity3d.com/Packages/com.unity.ugui@2.6/api/TMPro.TextMeshPro.html
- Physics.Raycast, Unity: https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/physics/raycast
- Task.Run, .NET: https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.task.run
- Liberation fonts, SIL Open Font License 1.1: https://github.com/liberationfonts/liberation-fonts
- Claude Code: https://claude.com/claude-code
