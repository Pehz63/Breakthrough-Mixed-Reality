# Engine Integration Reference

What this Unity project needs to know about the Breakthrough engine, which lives in a separate C++ repo at `D:\Downloads\Zeph\Board Games\Breakthrough` (branch `vr` holds the planning documents). Written 2026-11-11 from a read of that repo. File references below are paths inside the engine repo.

Nothing in the engine repo has been changed for this project. The engine currently has no server, so the opponent in stage 3 needs one new C++ program (see "Server" below).

## 1. Rules, as the engine implements them

Source of truth: `gui/gui_engine.cpp`, the section marked `RULES`. The C# port in `Assets/Scripts/Breakthrough/Rules/` reproduces it.

- 8x8 board. A piece moves one row forward onto the same column or an adjacent column.
- A straight move needs an empty square. A diagonal move may land on an empty square or an enemy piece (a capture).
- A side wins by putting a piece on the far row, or by capturing every enemy piece.
- A side that is to move and has no legal move loses. The engine uses this convention, and real games almost never reach it.
- There are no draws. Game-length caps exist in the ranking harness only.
- Opening position: `boards/board1.txt`, 16 pieces per side filling two home rows, White to move.

## 2. Coordinates, notation, board text

| Item | Convention |
|---|---|
| Cell index | `board[col][row]`, both 0 to 7. Column 0 is file `a`. |
| White | Home rows 0 and 1, moves toward row 7. Character `W`. |
| Black | Home rows 6 and 7, moves toward row 0. Character `B`. |
| Empty | Character `.`. |
| Board file text | 64 cells, whitespace-insensitive. Row 7 is printed first, row 0 last. Each row runs column 0 to 7. |
| Move text | Three characters: source file letter, source row digit (0-based), destination file letter. `a1b` moves the piece on column a, row 1, to column b, row 2 (White) or row 0 (Black). The destination row is implied by the mover. |
| Side values | White = 1, Black = -1, None = 0. |

`Position.TryParse` and `Position.ToBoardText` read and write the board text. `Move.ToString` and `Move.TryParse` handle move text. All four are covered by tests.

Board-local geometry (`BoardGeometry`) puts White's home row at negative Z, so a player standing on White's side sees their own pieces nearest. Rotating the board transform by 180 degrees about Y swaps which side faces the user.

## 3. What was ported, and how it was checked

Ported verbatim in behavior from `gui/gui_engine.h` and `gui/gui_engine.cpp`:

| C++ | C# (`BreakthroughGame` namespace) |
|---|---|
| `GuiPos` | `Position` (adds `Clone`, `Start`, `TryParse`, `ToBoardText`) |
| `GuiMove` | `Move` (adds `TryParse`, equality ignoring `Dy` as the C++ does) |
| `guiIsLegal`, `guiLegalMoves`, `guiApplyMove`, `guiWinner`, `guiCountPieces` | `Rules.IsLegal`, `LegalMoves`, `Apply`, `Winner`, `CountPieces` (adds `IsCapture`) |
| `guiMoveText`, `guiLoadBoardFile` | `Move.ToString`, `Position.TryParse` |
| `gui/presets.txt` format | `AgentPresets.Parse` |

Check performed 2026-11-11: the C++ rule functions were compiled unmodified in a scratch program, and the C# was driven by an equivalent program. Both walked the full move tree to depth 5 on five positions (`board1`, `board3`, `puzzle3`, `puzzle7`, `puzzle12`), hashing every move in generation order and counting game-ending moves. All five matched exactly, so the move lists agree in content and in order. Node counts at depth 5: `board1` 6,182,818, `board3` 14,215,896, `puzzle3` 56,498 (3,929 game-ending), `puzzle7` 341,534, `puzzle12` 672,376. The same numbers for `board1` (depth 1 to 4) and `puzzle3` (depth 1 to 5) are asserted in `Assets/Tests/EditMode/RulesTests.cs`. The nine tests also pass under `dotnet test` with NUnit 3.14 outside Unity. They have not been run inside the Unity Test Runner.

Not covered by that check: `BoardGeometry` against a real Unity transform (only its own round trip is tested), and anything that depends on the engine's search, which is not ported.

## 4. Agents

The engine identifies a player by a canonical ID string. Do not edit these strings. An ID with a stale module version fails to load in the engine.

`Assets/StreamingAssets/Breakthrough/presets.txt` is a byte copy of `gui/presets.txt` and carries the curated list:

| Role | Name | Notes |
|---|---|---|
| `easy` | Easy | Same search head as Hard, evaluator model 10, 20% of moves random |
| `medium` | Medium | Same search head, evaluator model 10, first 8 of its own moves random |
| `hard` | Hard | `ab(deep=6,tt,ord,nodes=200k)@3.learned(model=169,4975683c,tdleaf_self,lin,shape=129-1)@1`, deterministic |

The Elo figures in that file are from the engine's 2026-09-06 fit and are valid only within that fit and head (`ab(deep=6,tt,ord,nodes=200k)@3`). The engine repo's own rules require quoting them with the fit date. A claim such as "Hard is the strongest rated agent" should carry that date.

The `hard` preset uses a linear evaluator whose model file is `gui/web_models/models/sweep/slot169.txt` (2114 bytes). The 2 MB neural models in the engine's `models/` folder are not used by any curated preset.

"Hard" is deterministic, so the same position always yields the same move. Repeated games against it from the same start will repeat.

## 5. Server (stage 3, not yet written)

The engine has no move-query command line or network entry point. `rank.exe` and `train.exe` run tournaments and training, not single-position queries. A new C++ program is needed in the engine repo, most likely `tools/move_server.cpp`, built from the play-side sources plus `gui/gui_engine.cpp`.

Pieces that already exist in the engine and should be reused:

- `rankAgentFromId(id, RankAgent&, err)` in `src/ranking.h` turns a canonical ID string into an `AgentSpec` (`RankAgent.spec`).
- `engRequestMove(GuiPos, AgentSpec)`, `engTakeMoveResult` and `engTick` in `gui/gui_engine.h` run one search on the engine thread and publish the result. `gui_engine.h` states the threading contract: engine state is process-global and exactly one thread may touch it. The server must feed all requests to that one engine thread, one at a time.
- `EngMoveResult` already carries the move, node count, effective depth and milliseconds.

Build gotchas that apply (details in the engine repo's root `CLAUDE.md`): MSVC needs `vcvars64.bat` loaded, the link set must include `ml_cluster.cpp`, and a stale binary after a shared-header change fails silently.

Proposed wire protocol. This is a proposal, not an implemented interface. Keep it thin so the Unity side is a plain `UnityWebRequest`.

```
POST /move      (also used for hints: same call with the human's side to move)
request:  {"agent": "<canonical id>", "board": "<8 lines, row 7 first>", "side": "W" or "B", "halfMove": 12}
response: {"move": "a1b", "nodes": 183204, "ms": 41.2}
error:    {"error": "<message>"}      HTTP 200 with an error field, or 4xx for a malformed request

GET /agents     -> the presets.txt lines as JSON
GET /health     -> {"ok": true}
```

Rules for the client:

- Send the board text from `Position.ToBoardText()` and the side from `Position.SideToMove`.
- Validate the returned move with `Rules.IsLegal` before applying it. An illegal reply is a server bug and should show in the UI, not crash the game.
- Never block the main thread. Use `UnityWebRequest` with `await` or a coroutine.
- Show connection state in the UI panel. On timeout, fall back to the local C# opponent so the demo degrades instead of hanging.
- The headset and the PC must be on a network that allows client-to-client traffic. Test on the actual demo network early.

## 6. Time budget on the PC server

The curated presets use `nodes=200k`, a node budget calibrated on the engine author's desktop. On a PC this is a fraction of a second per move. The engine also has a wall-clock budget form (`time=150ms`) used for compute-normalized comparisons. The server can use either. If the server PC is slower than the development machine, measure milliseconds per move before the demo.

## 7. If a local C# opponent is wanted (fallback)

Stage 3's fallback is a C# searcher so the app plays without the PC. Options, cheapest first:

1. Random legal mover (`Rules.LegalMoves` plus a random pick). Enough to test turn flow.
2. Greedy one-ply with a piece-count and advancement score.
3. Alpha-beta to depth 4 to 6 over the same rules, with the piece-square style linear evaluator. The engine's evaluator is a linear model over piece-square features (`shape=129-1` in the ID suggests 128 square features plus one more, unverified here). Porting it would require reading `src/ml_features.cpp` and the model file format in `src/ml_model.cpp`.

A C# searcher is not the rated engine. Any strength claim in a report must name which one played.

## 8. Not verified

- Whether the engine builds cleanly for a server target without Windows-only code. The engine repo's survey (see `Docs/Source/quest3-mr-conversation-1-velvet-marmot.md`) found Windows-specific code only in the trainer and ranker files, and the GUI's engine file links on the web build, so a PC server should be low risk, but nothing was built.
- The meaning of `shape=129-1`.
- Move generation speed in C#. The test run walks about 6 million nodes in a few seconds, which is ample for UI use but untested on the headset.
