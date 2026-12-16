<!--
Writing notes (delete before pasting into Google Docs)
Format: Markdown here, pasted into a Google Doc, exported to PDF. Solo project. Needs more than 1500 words and screenshots.
Word budget for the final report (aim about 1700 so the 1500 minimum is safe):
  Motivation and Goal ........ 200
  Design and Implementation .. 450
  Development Process ........ 650 (drafted below, about 2830 now)
  Reflection ................. 250 (work distribution 80, evaluation 170)
  Acknowledgments ............ 80
Screenshots: only v1.0 (frames from video) and v2.1 or later exist. No older versions will be recreated.
Voice: no semicolons, no dashes used as punctuation.
-->

# Breakthrough MR: A Mixed Reality Breakthrough Board Game for Quest 3

Zeph Johnson. Solo project, built with Claude Code as the coding assistant.

## 1. Motivation and Goal

*[TO WRITE, about 200 words. Facts to use:]*

- Problem: board games on a real table without a physical set. Breakthrough is a two player abstract game I had already built as a 2D engine, so the rules were solved and the open question was the mixed reality interaction.
- Goal from the project handoff: recognize or place a board on a real table, an 8x8 checkerboard, 32 discs, playable end to end.
- Intended users: Quest 3 owners who want a quick board game against an AI or a friend sitting at the same table, with no setup.
- Expected features: table placement, tap or grab to move, legal move display, captures, win detection, AI opponent, undo and new game.
- Added during testing: live tuning panel, AI strength and move arrows, clocks, a move list that can undo to any move, thumbstick flicks, premoves, vibration, depth occlusion and board thickness.

> **[Screenshot needed, v2.1 or later: the finished game on a real table with passthrough.]**

## 2. Design and Implementation

*[TO WRITE, about 450 words. Facts to use:]*

**User experience and interaction flow**
- Launch, aim at a table and pull the trigger or pinch to place the board, then play White against the AI or hot seat.
- Index finger (trigger or index pinch) is a ray that picks a piece or square, and pieces are solid to it. Press and move to drag. Middle finger (grip or middle pinch) grabs a piece by touching it.
- With controllers, pointing at a piece and flicking the thumbstick moves it with no button press. One premove can be queued while the AI is to move.
- The pointed target lights up, selecting shows legal squares, captures get red rings, a translucent ghost shows where a held piece will land, and the side to move breathes.
- Controller vibration marks events such as moves, captures, game end and refused moves, with a switch per event.
- Real hands and objects in front of the board hide it, in device builds.
- Near edge buttons: New Game, Undo and Move Board in front, then Moves, Timer, Tune and AI Menu.
- AI Menu: opponent on or off, Easy, Normal or Hard, move arrows Off, Best or Top 3. Beside the board are a scrollable move list that can undo to any move and a clock per side.

**System design**
- Three layers: a Unity free rules assembly (`Position`, `Rules`, `BoardGeometry`, `SimpleAI`, `MoveLog`, `VoteWindow`, `QuickMove`) with 17 edit mode tests, a `BoardView` that only draws, and a `GameController` that owns input, placement, grabbing, premoves and the AI turn flow.
- `Tuning` holds the feel numbers, editable in the headset. `TuningPanel`, `AiMenu`, `MovesPanel` and `ClockBar` share `FloatingPanel` for style, buttons and facing. `Options` saves menu choices and `Haptics` drives vibration.
- Board space has the origin at the board center, +Z from White to Black, squares 5 cm in board units, and the board is scaled as a whole. Its pose is anchored to the rig's tracking space.

**Major implementation choices**
- Placement uses the Meta environment raycast for a real surface with a fallback plane below the head.
- AI is alpha beta negamax with move ordering on a worker task, depth 1, 3 or 5 by strength.
- Every press, grab and drop takes the target held longest in the last 0.2 s, see v2.5.
- The SDK's first person locomotor is disabled, see v2.2.
- Occlusion uses the Meta Depth API with custom shaders, ignoring real surfaces close to the table, see v2.7.
- Text moved to a URP Unlit TextMeshPro material, see v0.7, and then to an occluded copy of it in v2.7.

**Tools and platforms**
- Unity 6000.6, URP, Meta XR SDK 207 (Interaction SDK, OVR input, MRUK environment raycast), OpenXR, Quest 3, Quest Link for fast iteration, device builds for occlusion, Claude Code with a Unity MCP bridge.

> **[Diagram needed, v2.1 or later: layers and data flow between rules, BoardView, GameController and Tuning.]**
> **[Screenshot needed, v2.1 or later: a piece held in the hand with the ghost on a legal square.]**

## 3. Development Process

Each subsection is one commit. Testing was mostly in Play mode over Quest Link, with device builds less often. I checked every fix below on the headset and each one held, except the board drift in v2.2, which was intermittent.

### Groundwork (before v0.1)

The project began as a copy of the class A4 Unity project. The 2D engine repository supplied a Unity free rules layer and a knowledge transfer document, which I ported unchanged along with its tests. I added `SimpleAI`, a scene setup menu script, and removed the class assignment objects.

### v0.1: Board and pieces render with misplaced labels and placement breaks

First playable build with 64 tiles, 32 discs, tap to move, placement through the environment raycast, four buttons and the AI. In the first headset test, pressing the trigger made the board vanish. A rebuild gave the same result, so I suspected a stale build and added a version string to the status text and to every log line. Text labels were also misplaced, covered under v0.7.

### v0.5: Gravity fix

The logs showed `Press from RTouch` firing, so input was fine. The rig had fallen to a height of about -3976 m. The Interaction SDK rig includes a first person locomotor with gravity and the scene had no floor collider, so the player and the camera dropped forever while the board stayed behind. Setting `GravityFactor = 0` at startup fixed it. My first two guesses (the press path and pinch nudging the pointer) were wrong, so the lesson was to log positions before theorizing. Pressing Play also sometimes produced black and white strobes and then a crash. This was the editor's OpenXR session and restarting Unity cleared it.

### v0.7: Fix text position with URP shader

Text floated up to 10 cm from its place and shifted as I tilted my head, and button labels sat about 15 cm left of and 5 cm behind their buttons, as if centered on the left eye. Reparenting the text to the board did not help. An A/B/C experiment with three text materials showed the default TextMeshPro mobile shader was the cause. A material using the URP Unlit TextMeshPro shader graph was exactly right in both eyes, and all text now uses it.

> **[Screenshot optional, v2.1 or later: crisp aligned labels on the buttons.]**

### v1.0: Indicate player-to-move with breathe effect, resize buttons to fit

Headset feedback drove several small rounds. Buttons were too narrow for their labels, so they were widened to span the full board edge. Capture squares were unclear because the green destination dot hid under the opponent piece, so captures now show a larger red ring. Equal width buttons still let "New Game" and "Move Board" spill while "Undo" had room, so widths are now proportional to the measured label width. A bold "Breakthrough vX" title went above the move text. Finally, the side to move now has its pieces grow and shrink slowly (8 percent over 2.4 s), replacing a text only turn indicator.

> **[Screenshot needed, frame from the v1.0 video: full width buttons, red capture ring, breathing pieces.]**

### v2.0: Grab pieces with ghost snap and hand grab

The first grab held a piece on the pointer ray with a translucent ghost on the landing square. To keep the release from flicking the piece to another square, the landing square is the one hovered longest in the last 0.5 s and the release frame is ignored. Testing said "I can only point at them" and the board seemed to shift up on each grab. The logs showed many `Grab` lines and one `Drop`. The held point came from a plane 3.5 cm above the board, which at a normal pointing angle is about a square closer than the reticle. Intersecting the board surface fixed that.

It was also the wrong idea of grabbing. I meant reaching out and touching a piece, so I added a direct grab using the Interaction SDK hand joints (midpoint of thumb and fingertip), a point in front of a controller, a touch volume per piece and an enlarge on hover hint.

Two more problems showed up in the same commit. First, Play started jumping to the Quest home screen. Claude Code blamed three Standalone OpenXR features (Meta Session, Lifecycle, Occlusion) that the editor had switched on, and Play worked after reverting them. The Windows event log shows Meta's Link service (`OVRServer_x64.exe`) crashing at those times, and v2.7 showed that the features were what crashed it. Second, the board started far below me before I could place it. The head pose was read before tracking began, which put the board half a metre below the floor, so Claude Code made the board follow the head until a pointer was tracked. That looked even worse, with the board hovering in front of the headset and no way to place it, because no input was arriving at all (`XR_ERROR_ACTIONSET_NOT_ATTACHED`). Play mode had domain reload disabled, which kept stale OpenXR state between runs. Turning that option off fixed it.

### v2.1: Tuning panel, ray and touch grab split, tuned defaults

With input working, the problems were all about feel: pieces too small, controllers too big, a misleading line, and hitboxes much larger and taller than the pieces looked. I did not want guessed fixes, so I asked how we could iterate, with several options to compare at once or dials I could turn live. Claude Code proposed a floating panel, a debug view, presets and a log button. One cause was already visible in the code: a piece counted as touched anywhere in its square, from 3 cm below the board to 9 cm above.

I added my own requirements. The two buttons should do different jobs, so the trigger or index pinch became a ray that picks a square and the grip or middle pinch became a touch grab. Board size and piece height should be separate dials, with piece width scaling with the board. The log button should write my values where Claude Code could read them. Controller models are now hidden, with a small tip dot instead. I also asked whether the board would cover my real hands. It does, because virtual objects draw over passthrough without depth occlusion, which stayed on the to-do list until v2.7.

I tuned on the headset, pressed Log values, and those numbers became the defaults (5 cm squares, pieces 0.72 of a square wide and 2.4 cm tall, 10 cm touch radius, 0.2 s snap window). The panel starts hidden.

> **[Screenshot needed, v2.1 or later: the tuning panel beside the board.]**
> **[Screenshot needed, v2.1 or later: the debug view showing touch volumes around pieces.]**

### v2.2: Fix board drifting down: disable ISDK locomotor, anchor board to tracking space

During grab testing the whole board shifted down again. Placing it again with Move Board seemed to clear it, and I could not reproduce it on demand. It had happened across many versions, and I told Claude Code it had either not tried to fix it or had missed the root cause. It had missed it. The v0.5 change only zeroed gravity, which stopped the fall but left the SDK's first person locomotor running. Its capsule follows the head, so it collided with the board and panels, stepped up onto them and raised the camera rig. The logs showed the rig at 0.50, 0.63 and 0.99 m across successive placements. With no gravity it never came back down, so the board looked like it sank although it had not moved. Placing it again only hid this, because the new position was relative to the raised rig.

The fix disables the locomotor (rechecked every 20 frames, because it was still enabled after startup), stores the board pose relative to the tracking space so any rig movement carries the board along, and logs `RIG MOVED` if the rig moves again. I have not seen the drift since, but with no reliable way to reproduce it I cannot call it proven.

Unity also crashed and closed during this version, then offered to keep scene backups. I deleted them because the saved scene matched git. Claude Code traced the crash to XR startup, with Unity dying inside Meta's environment raycast and none of our scripts on the stack, and the game ran on a later try. The event log later showed the Link service crashing 15 seconds before Unity did.

### v2.3: Add AI menu with strength settings, move arrows, timers and move history

This version added four features from my to-do list: move recommendation arrows, a timer, move history and AI strength settings. I asked for the AI settings to live in their own menu with an on/off switch, and for the timer to be optional. The menu opens to the right of the board with three strengths: Easy (depth 1, random 30% of the time, but still takes a win), Normal (depth 3) and Hard (depth 5). Arrows are off by default and show the best move or the top three, including an alternative only when it scores close to the best. A panel on the left held a clock per side and the last eight moves, and each game is saved to a text file. Hard needed move ordering in the search to stay usable. In self play it beat Normal and Easy, with its slowest move about 1.1 s on the PC.

### v2.4: Rework move list and clocks: win notation, scrolling, hiding, viewer-facing panels

I told Claude Code the v2.3 panel felt lazily made. The notation had no win marker, which is standard in chess. The list could not be scrolled, did not face me, could not be hidden and had no connection to the existing buttons. It had been built as the bare minimum of "record move history". The rework added `#` and a 1-0 or 0-1 result row, scrolling by button, drag or thumbstick with a scroll bar, panels that turn toward my head, a close button, and a second row of board buttons that light up when on. The clocks moved under the title. Editor renders during the rework also caught presses on a blank part of a panel selecting squares behind it, uneven text baselines and flickering stripes where surfaces overlapped. I then asked for the buttons to be reordered to match the side each panel opens on, putting AI Menu on the right.

> **[Screenshot needed, v2.1 or later: the move list, clocks, AI menu and both button rows.]**

### v2.5: Make pieces solid to the pointer and apply the press window to every press

Pointing at a piece was unintuitive. With tall pieces the ray passed through and hit the board one square behind (about 4 cm past the piece at a 30 degree angle). I asked to discuss the fix before any code. Claude Code proposed making pieces solid to the ray, with the target highlighted before the press, and offered standing ghost markers on legal squares and aim assist. It advised against shorter pieces, which only shrink the error, and against raising the invisible pick surface, which would make empty squares miss the other way. I took solid pieces alone.

I also found that my tuned hover time only applied to dropping a piece, not to selecting one or pressing a button, even though the jitter from pressing is the same everywhere. Other presses used the pointer pose from 8 frames earlier. Now every press, grab and drop takes the target held longest in the last 0.2 s, ignoring the press frame. The cost is that a flick followed at once by a press can hit the previous target. A tap also no longer drags, since a piece stays put until the pointer moves half a square.

Solid pieces then caused a new problem: while dragging, my own pieces caught the ray and pulled the held piece onto illegal squares. I had explained it badly, so I asked Claude Code to restate its plan first, and pointed out that clicking another of my pieces to switch moves is valid. So pieces stay solid when nothing is held, and during a drag only capturable pieces are. One limit remains: a selected piece hides the near part of the square straight ahead from a tap.

### v2.6: Add thumbstick flicks, premoves, vibration settings and click-to-undo in the move list

I asked to click a move in the history and return to just before it. Hovering now highlights the move, strikes out what will be removed and shows "Undo N moves". Releasing without dragging applies it, so dragging still scrolls. Against the computer, picking a Black move also removes my White move before it. There is no redo.

Next I wanted to play very fast by flicking left, right or forward, and asked to talk about it first. Reading the code, Claude Code found that a fast trigger flick would send the piece home, because the press window picks the square with the most time, which is near the start. It suggested moving by flick direction, forgiving pickup, thumbstick flicks, premoves and vibration. I picked thumbstick flicks with no trigger press, premoves, and vibration with settings in the tune menu, and asked what else should vibrate. The trigger flick was left as it was.

Pointing at a piece and pushing the stick now moves it in that direction as seen from my side. While the computer is to move (at least 0.5 s), one premove can be queued. It shows as a purple arrow and plays after the reply if still legal, and a diagonal onto my own piece is allowed so I can queue a recapture. Moves, captures, game end, pointing at a movable piece, refusals and premoves vibrate by default, while pick up, ghost square changes and button presses start off. The rig's thumbstick teleport and turn had to be turned off so they would not react to flicks, and a tune panel page that was hiding its debug view dial was fixed. Two of Claude Code's first editor tests did not exercise what they claimed to (one pressed the wrong "Off" button, the other flicked while the board was still being placed) and had to be rerun.

> **[Screenshot needed, v2.1 or later: the purple premove arrow while the computer is to move.]**

### v2.7: Add depth occlusion and a tunable board thickness

I asked for depth occlusion, so that real hands and objects hide the board. It uses Meta's Depth API with replacement shaders for the board, pieces, panels and text. The table's depth is noisy and sits right under the board, so a real surface only counts when it is more than an adjustable margin above the table. Editor renders with simulated depth showed soft occlusion fading the board into the table and TextMeshPro needing two extra shader properties, both fixed there. I then asked for a board thickness I could tune, and why the dials had limits at all. The limits were Claude Code's guesses, so every upper limit came off, and thickness can now be zero or negative to sink the board below the table. Occlusion worked in a build on the headset.

Getting there meant giving up Play over Link for this feature. Depth over Link needs three OpenXR features that Claude Code switched on, and the first time I pressed Play with them, Unity hung. Meta's Link service had crashed within a second of the depth session starting, and Unity was stuck trying to reconnect until it was force closed. All three depth sessions in this project's Link logs ended in that crash (in `ntdll.dll`), including the ones from v2.0. The features are off for Standalone again, so occlusion only runs in a device build.

A second Link crash was not caused by depth. While I was testing v2.6, Play began crashing on nearly every start and dropping me out of Link, even after I restarted everything but the PC. The Windows event log showed the Link service crashing in Meta's own `RemoteHeadset.dll`, 11 times in about twelve hours at the same instruction, twice taking Unity with it. Claude Code at first could not rule out the new code, then showed that Link had died 15 seconds before the scene began running. My theory was that Unity's long domain reload caused it. The Link logs pointed elsewhere: 9 of the 11 came within a second of Link setting up its video stream, which happens when the headset goes on, and two had no Unity session open. No Link, Windows or driver update explained when it started. Putting the headset on before pressing Play and keeping it on helped for a while, but by the end it would not connect at all, so I moved to device builds.

> **[Screenshot needed, v2.7: my hand in front of the board, hiding part of it.]**

### Lessons

- Log positions and states first, then form a theory. Several early guesses were wrong.
- A version string in the UI makes stale builds obvious.
- For perception problems (text depth, hitbox size), side by side experiments and live dials beat repeated guesses.
- Quest Link speeds iteration but has session quirks that look like app bugs. Check the system's own logs before blaming project settings or code. A feature that works in a build can still break Link, as depth did.
- A fix that only removes the symptom comes back. Zeroing gravity stopped the fall and left the drift for later.
- Agree on meaning before building. "Grab" and "move history" were both built narrower than I meant, and talking first worked better.

## 4. Reflection

**Work distribution** *[TO WRITE, about 80 words]*
- Solo project. I tested and directed, Claude Code wrote the code and diagnosed from logs. Compare to the milestone plan and say what changed. What would I do differently in hindsight (for example build the tuning panel first).

**Evaluation** *[TO WRITE, about 170 words]*
- Small test with three people who have not seen the project. Method: [fill in tasks, for example place the board, make a capture, win a game]. Observations and feedback: [fill in]. What I changed or would change.

## 5. Acknowledgments

*[TO WRITE, about 80 words. Include:]*

- Team: Zeph Johnson (solo).
- Tools and code: Unity and URP, Meta XR SDK (Interaction SDK, OVR, MRUK), TextMeshPro, Claude Code from Anthropic for implementation and log analysis.
- Prior work: my 2D Breakthrough engine repository (rules layer), the class A4 starter project.
- People: [classmates or others who helped, and the three evaluation participants].
