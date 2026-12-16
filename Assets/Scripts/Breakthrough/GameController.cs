using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Meta.XR;
using Meta.XR.EnvironmentDepth;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BreakthroughGame
{
    /// <summary>
    /// Runs one game of Breakthrough in mixed reality. Point a controller ray or a pinching hand at the board:
    /// first to place it on a surface, then to select a piece and a destination square.
    /// Game state lives in a Position. BoardView only draws it.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        [Header("Scene references")]
        public BoardView board;
        public OVRCameraRig rig;
        public EnvironmentRaycastManager envRaycast;

        [Header("Materials")]
        public Material buttonMat;
        public Material rayMat;
        [Tooltip("TMP material using the URP Unlit shader graph. The default TMP shader is drawn at the wrong depth in the headset.")]
        [UnityEngine.Serialization.FormerlySerializedAs("textMatB")]
        public Material textMat;

        [Header("Settings")]
        [Tooltip("When no real surface is hit, the board is placed this far below the head.")]
        public float fallbackDrop = 0.5f;

        [Header("Tuning panel")]
        [Tooltip("Dark material for the back of the tuning panel.")]
        public Material panelMat;

        /// <summary>Live-adjustable numbers. Edited from the in-headset panel and saved between runs.</summary>
        Tuning tuning;
        TuningPanel tuningPanel;

        /// <summary>AI, hint, timer and move list choices, set from the menus and saved between runs.</summary>
        Options options;
        AiMenu aiMenu;
        MovesPanel movesPanel;
        ClockBar clockBar;
        PanelStyle style;
        /// <summary>The status text and clocks at the far edge of the board, turned to face the player.</summary>
        Transform header;
        bool headerOriented;
        PanelButton undoButton, moveBoardButton, aiButton, movesButton, timerButton, tuneButton;
        bool draggingMoves;
        /// <summary>What the move list press was on, in case it turns out to be a click.</summary>
        Target pressedMove;
        float nextScroll;

        Haptics haptics;
        /// <summary>A move queued while the computer is to move. It is played after the reply if it is legal by then.</summary>
        Move? premove;
        float premoveAt;
        /// <summary>The controller or hand whose ray is shown when none is pressing: the one used last.</summary>
        string activeSource;

        Position pos;
        readonly Stack<Position> history = new Stack<Position>();
        bool placing = true;
        bool usingRealSurface, shownRealSurface;
        /// <summary>The computer never replies sooner than this, which is also the time there is to queue a move.</summary>
        const float ReplySeconds = 0.5f;
        /// <summary>Shown in the status text and logs so a stale build is easy to spot. Bump on every change.</summary>
        const string Version = "v2.7";
        string lastSource = "";
        // The placed pose is stored relative to the headset's tracking space (the real room), not the world. If
        // anything moves the rig (locomotion, recentering), the board stays put in the room.
        Vector3 placedLocalPos;
        readonly List<Transform> buttonRoots = new List<Transform>();
        Quaternion placedLocalRot = Quaternion.identity;
        Vector3 lastRigPos;
        float nextRigLog;
        bool gameOver;
        Side winner;
        int selCol = -1, selRow = -1;

        Task<Move> aiTask;
        int version, aiVersion;
        float aiStartTime;

        readonly MoveLog moveLog = new MoveLog();
        string gameFile;
        float whiteTime, blackTime;
        int shownSeconds = -1;

        // Recommended moves are searched on a worker thread. positionId changes whenever the board does.
        Task<List<Move>> hintTask;
        int positionId, hintTaskKey, shownHintKey = -1;

        TextMeshPro statusText;
        readonly Dictionary<Collider, Action> buttons = new Dictionary<Collider, Action>();
        LineRenderer line;
        Transform reticle;
        Transform tip;
        EnvironmentDepthManager depth;
        bool loggedDepth;
        static readonly int BoardPlaneId = Shader.PropertyToID("_BreakthroughBoardPlane");
        static readonly int OcclusionMarginId = Shader.PropertyToID("_BreakthroughOcclusionMargin");
        readonly List<GameObject> debugVolumes = new List<GameObject>();
        readonly List<Renderer> controllerRenderers = new List<Renderer>();
        float nextControllerScan;
        bool controllersWereHidden;

        class Source
        {
            public OVRInput.Controller controller;
            public Transform anchor;
            public OVRHand hand;
            public List<Oculus.Interaction.Input.Hand> joints;
            public bool prevPinch, prevGrab;
            // The last moments of what this pointer was on, what its hand point was touching, and where it aimed.
            public readonly VoteWindow<Target> pointed = new VoteWindow<Target>();
            public readonly VoteWindow<int> touched = new VoteWindow<int>();
            public readonly Queue<(float time, Ray ray)> rays = new Queue<(float time, Ray ray)>();
            /// <summary>Its name, whether it is tracked and what it is on, as of this frame.</summary>
            public string key;
            public bool live;
            public Target target;
            public StickUse stick;
            /// <summary>The movable piece it was on, so landing on a new one can be felt.</summary>
            public int aimed = -1;
        }
        readonly List<Source> sources = new List<Source>();
        /// <summary>The arrow keys, standing in for a thumbstick in the editor.</summary>
        readonly Source keys = new Source();

        /// <summary>A stick is at rest, was used for one flick, or is scrolling the move list.</summary>
        enum StickUse { Rest, Spent, Scrolling }

        struct Aim
        {
            public bool valid, down, held, up;
            /// <summary>Direct grab input: grip on a controller, middle-finger pinch on a hand. The trigger or index pinch is the ray.</summary>
            public bool gDown, gHeld, gUp;
            /// <summary>Where the hand or controller tip is, in world space, when known.</summary>
            public bool hasPoint;
            public Vector3 point;
            /// <summary>The current ray, and the one from a press window ago for placing the board.</summary>
            public Ray ray, pastRay;
            /// <summary>What a ray press this frame acts on.</summary>
            public Target target;
            /// <summary>The square, col * size + row, whose piece a touch grab this frame takes. -1 for none.</summary>
            public int reach;
            public string source;
        }

        /// <summary>What a pointer is on: a button or panel, or a board square. The default is nothing.</summary>
        readonly struct Target : IEquatable<Target>
        {
            public readonly Collider ui;
            /// <summary>Which move of the list, when ui is the list. -1 otherwise.</summary>
            public readonly int item;
            // One more than the square index, so that the default means no square.
            readonly int cell;

            public Target(Collider ui, int item = -1)
            {
                this.ui = ui;
                this.item = item;
                cell = 0;
            }

            public Target(int col, int row)
            {
                ui = null;
                item = -1;
                cell = col * Position.Size + row + 1;
            }

            public bool TryGetSquare(out int col, out int row)
            {
                col = cell > 0 ? (cell - 1) / Position.Size : -1;
                row = cell > 0 ? (cell - 1) % Position.Size : -1;
                return cell > 0;
            }

            public bool Equals(Target other) => ui == other.ui && item == other.item && cell == other.cell;
            public override bool Equals(object obj) => obj is Target other && Equals(other);
            public override int GetHashCode() => ((ui != null ? ui.GetHashCode() : 0) * 397 ^ item) * 397 ^ cell;
        }

        // ---------- Grab state ----------

        class Grab
        {
            /// <summary>True when the piece is held in the hand. False when it is dragged along a pointer ray.</summary>
            public bool direct;
            /// <summary>Piece position minus hand position in board space when picked up, so the piece does not jump.</summary>
            public Vector3 offset;
            public int col, row, origin;
            public string source;
            public int target = -1;
            public readonly VoteWindow<int> votes = new VoteWindow<int>();
            // A ray hold does not move the piece until the pointer has left the spot it was pressed on.
            public bool started, engaged;
            public Vector3 start;
        }

        /// <summary>How far, in squares, the pointer travels on the board before a press becomes a drag.</summary>
        const float DragStartSquares = 0.5f;

        // Presses, the ghost and the drop all use whatever got the most time in tuning.voteWindow, so the flick of
        // pressing or releasing cannot change the result. A held piece snaps to a legal square only when it is within
        // tuning.snapRadius square sizes of its center.

        Grab grab;
        string lockedSource;
        List<Move> selDests;

        /// <summary>The side a person is moving. Against the computer that is White, also while the computer thinks.</summary>
        Side Mover => options.aiEnabled ? Side.White : pos.SideToMove;
        Cell Mine => Mover == Side.White ? Cell.White : Cell.Black;
        int Forward => Mover == Side.White ? 1 : -1;

        /// <summary>The computer is to move, so what a person enters now is queued.</summary>
        bool Premoving => !gameOver && options.aiEnabled && pos.SideToMove == Side.Black;
        bool CanInput => CanMoveNow() || Premoving;

        /// <summary>Whether a person can enter this move now, to be played or queued.</summary>
        bool Allowed(Move m) => Premoving
            ? QuickMove.CanPremove(pos, m, Mover)
            : CanMoveNow() && Rules.IsLegal(pos, m.Sx, m.Sy, m.Dx);

        Move MoveFrom(int col, int row, int toCol) => new Move(col, row, toCol, row + Forward);

        /// <summary>Whether the selected piece can move to a square.</summary>
        bool IsDestination(int c, int r) => selDests != null && selDests.Exists(m => m.Dx == c && m.Dy == r);

        Transform Head => rig != null ? rig.centerEyeAnchor : (Camera.main != null ? Camera.main.transform : transform);

        void Awake()
        {
            tuning = Tuning.Load();
            options = Options.Load();
            haptics = new Haptics(tuning);
        }

        void Start()
        {
            // The Interaction SDK rig includes a first-person locomotor with gravity. With no floor collider in the
            // scene it drops the whole rig forever, which carries the player away from the placed board.
            DisableLocomotors();

            if (rig == null) rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null) lastRigPos = rig.transform.position;
            if (envRaycast == null) envRaycast = FindAnyObjectByType<EnvironmentRaycastManager>();
            depth = FindAnyObjectByType<EnvironmentDepthManager>();

            if (rig != null)
            {
                sources.Add(new Source { controller = OVRInput.Controller.RTouch, anchor = rig.rightControllerAnchor });
                sources.Add(new Source { controller = OVRInput.Controller.LTouch, anchor = rig.leftControllerAnchor });
                // Interaction SDK hands give the joint positions that a direct grab needs.
                var jointsRight = new List<Oculus.Interaction.Input.Hand>();
                var jointsLeft = new List<Oculus.Interaction.Input.Hand>();
                foreach (var ih in FindObjectsByType<Oculus.Interaction.Input.Hand>())
                    (ih.Handedness == Oculus.Interaction.Input.Handedness.Right ? jointsRight : jointsLeft).Add(ih);
                bool haveRight = false, haveLeft = false;
                foreach (var h in FindObjectsByType<OVRHand>())
                {
                    var side = h.GetHand();
                    if (side == OVRPlugin.Hand.HandRight && !haveRight) { sources.Add(new Source { hand = h, joints = jointsRight }); haveRight = true; }
                    else if (side == OVRPlugin.Hand.HandLeft && !haveLeft) { sources.Add(new Source { hand = h, joints = jointsLeft }); haveLeft = true; }
                }
            }

            BuildRayVisuals();
            style = new PanelStyle(buttonMat, panelMat != null ? panelMat : board.darkMat, textMat);
            BuildStatusText();
            BuildButtons();
            BuildPanels();

            NewGame();
            ApplyTuning();
            PositionBoard(DefaultBoardPoint());
            Debug.Log($"[Breakthrough {Version}] Start: head at {Head.position}, rig at {(rig != null ? rig.transform.position : Vector3.zero)}");
        }

        /// <summary>
        /// This game never walks the player. The locomotor's character capsule follows the head, collides with the
        /// board and panel, and rewrites the rig height from the capsule's feet. That raised the rig in steps
        /// (0.5, 0.63, 0.99 m in the logs) and made the board appear to drop. Rechecked every 20 frames because the rig can
        /// activate or re-enable the locomotor after Start.
        /// </summary>
        void DisableLocomotors()
        {
            foreach (var locomotor in FindObjectsByType<Oculus.Interaction.Locomotion.FirstPersonLocomotor>(FindObjectsInactive.Include))
            {
                locomotor.GravityFactor = 0f;
                if (locomotor.enabled)
                {
                    locomotor.enabled = false;
                    Debug.Log($"[Breakthrough {Version}] Disabled locomotor on {locomotor.name} (frame {Time.frameCount})");
                }
            }

            // The thumbsticks flick pieces, so the rig's teleport, turn and slide interactors must not react to them.
            if (stickLocomotion == null)
            {
                stickLocomotion = new List<GameObject>();
                foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (t.name == "LocomotionControllerInteractorGroup" || t.name == "MicroGesturesLocomotionHandInteractorGroup")
                        stickLocomotion.Add(t.gameObject);
            }
            foreach (var group in stickLocomotion)
                if (group != null && group.activeSelf) group.SetActive(false);
        }

        List<GameObject> stickLocomotion;

        Transform TrackingSpace => rig != null ? rig.trackingSpace : null;

        /// <summary>Remembers where the board is relative to the real room.</summary>
        void RecordPlacement()
        {
            Transform space = TrackingSpace;
            Vector3 table = board.transform.position - Vector3.up * tuning.boardThickness;
            placedLocalPos = space != null ? space.InverseTransformPoint(table) : table;
            placedLocalRot = space != null ? Quaternion.Inverse(space.rotation) * board.transform.rotation : board.transform.rotation;
        }

        /// <summary>Logs when the rig itself moves in the world, so any future drift shows up in the log with its cause nearby.</summary>
        void LogRigMovement()
        {
            if (rig == null) return;
            Vector3 p = rig.transform.position;
            if ((p - lastRigPos).sqrMagnitude > 1e-4f && Time.unscaledTime >= nextRigLog)
            {
                nextRigLog = Time.unscaledTime + 0.5f;
                Debug.LogWarning($"[Breakthrough {Version}] RIG MOVED {lastRigPos} -> {p}, head {Head.position}, placing={placing}, grab={(grab != null ? grab.source : "none")}");
            }
            lastRigPos = p;
        }

        /// <summary>A spot in front of the user and below head height, used until a pointer gives a better one.</summary>
        Vector3 DefaultBoardPoint()
        {
            Vector3 fwd = Head.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 p = Head.position + fwd * 0.6f;
            p.y = Head.position.y - fallbackDrop;
            return p;
        }

        // ---------- Game flow ----------

        void NewGame()
        {
            CancelGrab();
            ClearPremove();
            version++;
            aiTask = null;
            pos = Position.Start();
            history.Clear();
            moveLog.Clear();
            gameFile = null;
            whiteTime = blackTime = 0f;
            positionId++;
            gameOver = false;
            winner = Side.None;
            ClearSelection();
            board.Rebuild(pos);
            UpdateStatus();
            RefreshScore();
            MaybeStartAI();
        }

        void Undo()
        {
            if (aiTask != null || history.Count == 0) return;
            RewindTo(history.Count - 1);
        }

        /// <summary>
        /// The move that going back to before <paramref name="ply"/> really returns to. Against the computer it is
        /// always the player's turn, since the computer would only move again.
        /// </summary>
        int RewindPoint(int ply) => options.aiEnabled && ply % 2 == 1 ? ply - 1 : ply;

        /// <summary>Goes back to the position before a move was played. Ply 0 is White's first move.</summary>
        void RewindTo(int ply)
        {
            if (ply < 0 || ply >= history.Count) return;
            ply = RewindPoint(ply);
            CancelGrab();
            ClearPremove();
            // Also drops a search the computer may be running for a position that is going away.
            version++;
            aiTask = null;
            while (history.Count > ply) pos = history.Pop();
            gameOver = false;
            winner = Side.None;
            ClearSelection();
            board.Rebuild(pos);
            moveLog.TruncateTo(pos.HalfMove);
            positionId++;
            UpdateStatus();
            RefreshScore();
            SaveGameRecord();
        }

        // ---------- Menu choices ----------

        void ToggleAI()
        {
            options.aiEnabled = !options.aiEnabled;
            options.Save();
            // A move still being searched must not be played after the computer is turned off.
            if (!options.aiEnabled) CancelAI();
            CancelGrab();
            ClearPremove();
            ClearSelection();
            UpdateStatus();
            MaybeStartAI();
        }

        void SetStrength(AiStrength strength)
        {
            options.strength = strength;
            options.Save();
            if (aiTask == null) return;
            CancelAI();
            MaybeStartAI();
        }

        void SetArrows(int count)
        {
            options.arrows = count;
            options.Save();
        }

        void ToggleTimer()
        {
            options.timer = !options.timer;
            options.Save();
            RefreshScore();
        }

        void ToggleMoves()
        {
            options.moveList = !options.moveList;
            options.Save();
            movesPanel.Visible = options.moveList;
        }

        void CancelAI()
        {
            if (aiTask == null) return;
            version++;
            aiTask = null;
        }

        void BeginPlacing()
        {
            CancelGrab();
            board.SetHover(-1, -1);
            placing = true;
            ClearPremove();
            ClearSelection();
            UpdateStatus();
        }

        void PlayMove(Move m)
        {
            history.Push(pos.Clone());
            bool capture = Rules.IsCapture(pos, m);
            Side w = Rules.Apply(pos, m);
            moveLog.Add(m, capture, w != Side.None);
            positionId++;
            board.ApplyMove(m);
            ClearSelection();
            if (w != Side.None)
            {
                gameOver = true;
                winner = w;
            }
            UpdateStatus();
            RefreshScore();
            SaveGameRecord();
            var felt = w != Side.None && tuning.Buzzes(Buzz.GameOver) ? Buzz.GameOver
                : capture && tuning.Buzzes(Buzz.Capture) ? Buzz.Capture : Buzz.Move;
            haptics.Play(felt, OVRInput.Controller.Touch);
            MaybeStartAI();
        }

        /// <summary>Plays a move a person entered, or queues it while the computer is to move.</summary>
        void Commit(Move m, OVRInput.Controller hand)
        {
            if (Premoving) SetPremove(m, hand);
            else
            {
                ClearPremove();
                PlayMove(m);
            }
        }

        void SetPremove(Move m, OVRInput.Controller hand)
        {
            ClearSelection();
            premove = m;
            board.ShowPremove(m);
            UpdateStatus();
            haptics.Play(Buzz.Premove, hand);
            Debug.Log($"[Breakthrough {Version}] Premove {MoveLog.Notation(m, false)}");
        }

        void ClearPremove()
        {
            if (!premove.HasValue) return;
            premove = null;
            board.HidePremove();
            UpdateStatus();
        }

        /// <summary>Plays the queued move once the computer's piece has arrived.</summary>
        void UpdatePremove()
        {
            if (!premove.HasValue || pos.SideToMove != Side.White || Time.realtimeSinceStartup < premoveAt) return;
            Move m = premove.Value;
            ClearPremove();
            if (gameOver) return;
            if (Rules.IsLegal(pos, m.Sx, m.Sy, m.Dx))
            {
                CancelGrab();
                PlayMove(m);
            }
            else haptics.Play(Buzz.Refused, OVRInput.Controller.Touch);
        }

        void MaybeStartAI()
        {
            if (!options.aiEnabled || gameOver || aiTask != null || pos.SideToMove != Side.Black) return;
            var snapshot = pos.Clone();
            AiStrength strength = options.strength;
            aiVersion = ++version;
            aiStartTime = Time.realtimeSinceStartup;
            aiTask = Task.Run(() => SimpleAI.Choose(snapshot, strength, new System.Random()));
            UpdateStatus();
        }

        void PollAI()
        {
            if (aiTask == null || !aiTask.IsCompleted || Time.realtimeSinceStartup - aiStartTime < ReplySeconds) return;
            var task = aiTask;
            aiTask = null;
            if (task.IsFaulted)
            {
                Debug.LogError("AI failed: " + task.Exception);
                UpdateStatus();
                return;
            }
            if (aiVersion != version || gameOver) return;
            // Playing the reply clears the selection, and the player may have picked a piece for their next move.
            int c = selCol, r = selRow;
            PlayMove(task.Result);
            premoveAt = Time.realtimeSinceStartup + BoardView.SlideSeconds;
            if (gameOver) ClearPremove();
            // A piece selected or held during the computer's turn stays so, if it survived the reply.
            if (!gameOver && c >= 0 && pos[c, r] == Mine) Select(c, r);
            else CancelGrab();
        }

        // ---------- Clocks, record and hints ----------

        /// <summary>Time runs for the side to move once the first move is made. It runs even while hidden.</summary>
        void UpdateClocks()
        {
            if (placing || gameOver || moveLog.Count == 0) return;
            if (pos.SideToMove == Side.White) whiteTime += Time.deltaTime;
            else blackTime += Time.deltaTime;
            if ((int)(whiteTime + blackTime) != shownSeconds) RefreshScore();
        }

        void RefreshScore()
        {
            if (movesPanel == null) return;
            shownSeconds = (int)(whiteTime + blackTime);
            clockBar.Visible = options.timer;
            clockBar.Show(whiteTime, blackTime, gameOver ? Side.None : pos.SideToMove);
            movesPanel.Show(moveLog);
        }

        /// <summary>Rewrites this game's text file after every change, so a crash loses nothing.</summary>
        void SaveGameRecord()
        {
            try
            {
                if (gameFile == null)
                {
                    string dir = Path.Combine(Application.persistentDataPath, "games");
                    Directory.CreateDirectory(dir);
                    gameFile = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
                    Debug.Log($"[Breakthrough {Version}] Recording this game to {gameFile}");
                }
                string black = options.aiEnabled ? "computer (" + options.strength + ")" : "player";
                string result = !gameOver ? "unfinished" : moveLog.Result + (winner == Side.White ? " (White wins)" : " (Black wins)");
                File.WriteAllText(gameFile,
                    $"Breakthrough {Version}\nWhite: player\nBlack: {black}\nResult: {result}\n"
                    + $"Time: White {ClockBar.Clock(whiteTime)}, Black {ClockBar.Clock(blackTime)}\n\n"
                    + moveLog.Format() + "\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not save the game record: " + e.Message);
            }
        }

        /// <summary>Shows recommended moves as arrows whenever a person is to move and arrows are turned on.</summary>
        void UpdateHints()
        {
            if (options.arrows <= 0 || placing || !CanMoveNow())
            {
                board.HideArrows();
                shownHintKey = -1;
                return;
            }
            int key = positionId * 10 + options.arrows;
            if (hintTask != null && hintTask.IsCompleted)
            {
                if (hintTask.IsFaulted) Debug.LogError("Hint search failed: " + hintTask.Exception);
                if (hintTaskKey == key)
                {
                    if (!hintTask.IsFaulted) board.ShowArrows(hintTask.Result);
                    shownHintKey = key;
                }
                hintTask = null;
            }
            if (shownHintKey == key) return;
            board.HideArrows();
            if (hintTask != null) return;
            var snapshot = pos.Clone();
            int count = options.arrows;
            hintTaskKey = key;
            hintTask = Task.Run(() => SimpleAI.Hints(snapshot, count, new System.Random()));
        }

        // ---------- Input ----------

        void Update()
        {
            var aim = ReadAim();
            string src = aim.valid ? aim.source : "none";
            if (src != lastSource)
            {
                Debug.Log($"[Breakthrough {Version}] Input source changed: {lastSource} -> {src}");
                lastSource = src;
            }
            if (aim.valid && aim.down)
                Debug.Log($"[Breakthrough {Version}] Press from {aim.source}, placing={placing}, aim valid={aim.valid}");
            UpdateExtras(aim);
            // Buttons and the tuning panel work even while the board is being placed.
            if (placing && aim.valid && aim.down && TryPressButton(aim.target, false, ControllerOf(aim.source)))
            {
                PollAI();
                return;
            }
            if (placing)
            {
                Vector3 point = default;
                if (aim.valid && TryPlacementPoint(aim.ray, out point))
                {
                    PositionBoard(point);
                    if (usingRealSurface != shownRealSurface)
                    {
                        shownRealSurface = usingRealSurface;
                        UpdateStatus();
                    }
                    UpdateRayVisual(aim, point + Vector3.up * tuning.boardThickness, true);
                    if (aim.down)
                    {
                        if (TryPlacementPoint(aim.pastRay, out Vector3 pastPoint)) PositionBoard(pastPoint);
                        placing = false;
                        RecordPlacement();
                        UpdateStatus();
                        Debug.Log($"[Breakthrough] Board placed at {board.transform.position}, head at {Head.position}, rig at {(rig != null ? rig.transform.position : Vector3.zero)}, real surface: {usingRealSurface}");
                    }
                }
                else
                {
                    // With no pointer yet (tracking is often not ready on the first frames), keep the board in front of
                    // the head so it is never left at the spot computed before tracking started.
                    if (!aim.valid) PositionBoard(DefaultBoardPoint());
                    UpdateRayVisual(aim, default, false);
                }
            }
            else
            {
                // The ray is hidden while a piece sits in the hand.
                UpdateRayVisual(grab != null && grab.direct ? default : aim, default, false);
                if (draggingMoves) UpdateMovesDrag(aim);
                else if (grab != null) UpdateGrab(aim);
                else
                {
                    UpdateHover(aim);
                    if (aim.valid && aim.gDown && TryBeginDirectGrab(aim)) { }
                    else if (aim.valid && aim.down)
                    {
                        if (aim.target.ui == movesPanel.ListArea)
                        {
                            movesPanel.BeginDrag(aim.ray);
                            pressedMove = aim.target;
                            draggingMoves = true;
                            lockedSource = aim.source;
                        }
                        else Press(aim.target, aim.source);
                    }
                }
            }
            PollAI();
            UpdatePremove();
            UpdateClocks();
            UpdateHints();
            UpdateSticks(aim);
            haptics.Update();
        }

        void UpdateMovesDrag(Aim aim)
        {
            if (aim.valid && aim.held)
            {
                movesPanel.Drag(aim.ray);
                return;
            }
            draggingMoves = false;
            lockedSource = null;
            // A press that never scrolled is a click on a move.
            if (aim.valid && !movesPanel.Dragged) Press(pressedMove, aim.source);
        }

        // ---------- Thumbsticks ----------

        /// <summary>A stick acts when pushed past StickPush, and has to come back inside StickRest to act again.</summary>
        const float StickPush = 0.7f, StickRest = 0.35f;

        /// <summary>
        /// Pointing at the board, a thumbstick flick moves the piece under that controller's ray. Pointing anywhere
        /// else, either stick scrolls the move list.
        /// </summary>
        void UpdateSticks(Aim aim)
        {
            int scroll = 0;
            foreach (var s in sources)
            {
                if (s.hand != null) continue;
                if (!s.live)
                {
                    s.stick = StickUse.Rest;
                    s.aimed = -1;
                    continue;
                }
                FeelAim(s);
                scroll += ReadStick(s, OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, s.controller));
            }
#if ENABLE_INPUT_SYSTEM
            // With the mouse as the pointer in the editor, the arrow keys are its thumbstick.
            if (Application.isEditor && Keyboard.current != null && aim.valid && aim.source == "Mouse")
            {
                var k = Keyboard.current;
                keys.target = aim.target;
                scroll += ReadStick(keys, new Vector2(
                    (k.rightArrowKey.isPressed ? 1f : 0f) - (k.leftArrowKey.isPressed ? 1f : 0f),
                    (k.upArrowKey.isPressed ? 1f : 0f) - (k.downArrowKey.isPressed ? 1f : 0f)));
            }
#endif
            ScrollMoves(Math.Sign(scroll));
        }

        /// <summary>A tick when a controller's ray lands on a piece that a flick would move.</summary>
        void FeelAim(Source s)
        {
            int on = -1;
            if (!placing && grab == null && CanInput && s.target.TryGetSquare(out int c, out int r) && pos[c, r] == Mine)
                on = c * Position.Size + r;
            if (on >= 0 && on != s.aimed) haptics.Play(Buzz.Aim, s.controller);
            s.aimed = on;
        }

        /// <summary>Acts on one stick. Returns which way it is scrolling the move list: 1 older, -1 newer, 0 not.</summary>
        int ReadStick(Source s, Vector2 stick)
        {
            float push = stick.magnitude;
            if (push >= StickRest && s.key != null) activeSource = s.key;
            if (push < StickRest) s.stick = StickUse.Rest;
            else if (s.stick == StickUse.Rest && push >= StickPush)
            {
                if (!placing && s.target.TryGetSquare(out int c, out int r))
                {
                    s.stick = StickUse.Spent;
                    Flick(c, r, stick, s.controller);
                }
                else s.stick = StickUse.Scrolling;
            }
            if (s.stick != StickUse.Scrolling || Mathf.Abs(stick.y) < 0.5f) return 0;
            return stick.y > 0f ? 1 : -1;
        }

        /// <summary>Moves or queues the piece on a square the way the stick was flicked, as the viewer sees it.</summary>
        void Flick(int c, int r, Vector2 stick, OVRInput.Controller hand)
        {
            if (grab != null || draggingMoves || !CanInput || pos[c, r] != Mine) return;
            Vector3 viewer = board.transform.InverseTransformPoint(Head.position);
            QuickMove.StickToBoard(stick.x, stick.y, viewer.x, viewer.z, out float x, out float z);
            if (!QuickMove.TryColumnStep(x, z, Mover, out int step))
            {
                // Pulling back takes a queued move away.
                if (premove.HasValue) haptics.Play(Buzz.Premove, hand);
                ClearPremove();
                return;
            }
            var m = MoveFrom(c, r, c + step);
            if (Allowed(m)) Commit(m, hand);
            else haptics.Play(Buzz.Refused, hand);
        }

        /// <summary>One line, then repeating while the stick is held.</summary>
        void ScrollMoves(int dir)
        {
            if (dir == 0)
            {
                nextScroll = 0f;
                return;
            }
            if (!movesPanel.Visible || Time.unscaledTime < nextScroll) return;
            movesPanel.Scroll(dir);
            nextScroll = Time.unscaledTime + (nextScroll == 0f ? 0.35f : 0.08f);
        }

        void LateUpdate()
        {
            if (statusText == null || board == null) return;
            if (Time.frameCount % 20 == 0) DisableLocomotors();
            // Once placed, the board must not move unless the user asks. Log and undo any outside change.
            if (!placing)
            {
                Transform space = TrackingSpace;
                Vector3 wantPos = space != null ? space.TransformPoint(placedLocalPos) : placedLocalPos;
                wantPos += Vector3.up * tuning.boardThickness;
                Quaternion wantRot = space != null ? space.rotation * placedLocalRot : placedLocalRot;
                if ((board.transform.position - wantPos).sqrMagnitude > 1e-6f || Quaternion.Angle(board.transform.rotation, wantRot) > 0.1f)
                    board.transform.SetPositionAndRotation(wantPos, wantRot);
            }
            LogRigMovement();
            UpdateOcclusion();

            // Menus stand to the right of the board and the move list to the left, all facing the player.
            float half = board.HalfExtent * board.transform.lossyScale.x;
            PlacePanel(tuningPanel, half + 0.25f);
            PlacePanel(aiMenu, half + 0.22f);
            PlacePanel(movesPanel, -(half + 0.16f));
            header.rotation = FloatingPanel.FaceViewer(header.rotation, header.position, Head.position, !headerOriented);
            headerOriented = true;
            UpdateButtons();

            UpdateControllerVisibility();
        }

        /// <summary>
        /// Tells the shaders where the table under the board is, so that real things above it hide the board and the
        /// table itself does not.
        /// </summary>
        void UpdateOcclusion()
        {
            Vector3 up = board.transform.up;
            Shader.SetGlobalVector(BoardPlaneId, new Vector4(up.x, up.y, up.z, -Vector3.Dot(up, board.transform.position - up * tuning.boardThickness)));
            Shader.SetGlobalFloat(OcclusionMarginId, tuning.occlusionMargin);
            if (!loggedDepth && depth != null && depth.IsDepthAvailable)
            {
                loggedDepth = true;
                Debug.Log($"[Breakthrough {Version}] Environment depth available, occlusion {(tuning.occlusion ? "on" : "off")}");
            }
        }

        // ---------- Feedback that depends on the tuning values ----------

        /// <summary>Pointer square highlight, hand tip dot and debug volumes. Runs every frame.</summary>
        void UpdateExtras(Aim aim)
        {
            // The lit square is the one a press would act on, or during a ray drag the one the piece would drop on.
            int pc = -1, pr = -1;
            if (grab == null)
            {
                if (!placing && aim.valid) aim.target.TryGetSquare(out pc, out pr);
            }
            else if (!grab.direct && grab.target >= 0)
            {
                pc = grab.target / Position.Size;
                pr = grab.target % Position.Size;
            }
            board.SetPointerSquare(pc, pr);

            // On the move list, show what a click would take back.
            int ply = -1;
            if (draggingMoves) ply = movesPanel.Dragged ? -1 : pressedMove.item;
            else if (!placing && grab == null && aim.valid && aim.target.ui != null && aim.target.ui == movesPanel.ListArea)
                ply = aim.target.item;
            if (ply >= moveLog.Count) ply = -1;
            movesPanel.SetHover(ply, ply < 0 ? -1 : RewindPoint(ply));

            if (tip != null)
            {
                bool show = tuning.showTip && aim.valid && aim.hasPoint;
                tip.gameObject.SetActive(show);
                if (show) tip.position = aim.point;
            }

            UpdateDebugVolumes();
        }

        /// <summary>Draws the touch volume around every piece you could pick up, so the real hitbox is visible.</summary>
        void UpdateDebugVolumes()
        {
            bool on = tuning.debugView && !placing && board.debugMat != null && CanInput;
            float sc = board.transform.lossyScale.x;
            int used = 0;
            if (on)
            {
                for (int c = 0; c < Position.Size; c++)
                    for (int r = 0; r < Position.Size; r++)
                    {
                        if (pos[c, r] != Mine || (grab != null && grab.col == c && grab.row == r)) continue;
                        if (used >= debugVolumes.Count) debugVolumes.Add(MakeDebugVolume());
                        var v = debugVolumes[used++];
                        BoardGeometry.SquareCenter(c, r, board.squareSize, out float x, out float z);
                        float below = tuning.reachBelow / sc, above = tuning.reachAbove / sc, rad = tuning.reachRadius / sc;
                        v.transform.localPosition = new Vector3(x, (above - below) * 0.5f, z);
                        v.transform.localScale = new Vector3(rad * 2f, Mathf.Max(0f, above + below) * 0.5f, rad * 2f);
                        v.SetActive(true);
                    }
            }
            for (int i = used; i < debugVolumes.Count; i++) debugVolumes[i].SetActive(false);
        }

        GameObject MakeDebugVolume()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Debug Touch Volume";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(board.transform, false);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = board.debugMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>Hides the controller models so passthrough shows through. The small tip dot marks the grab point instead.</summary>
        void UpdateControllerVisibility()
        {
            bool hide = tuning.hideControllers;
            if (Time.unscaledTime >= nextControllerScan)
            {
                nextControllerScan = Time.unscaledTime + 1f;
                controllerRenderers.Clear();
                foreach (var helper in FindObjectsByType<OVRControllerHelper>(FindObjectsInactive.Include))
                    controllerRenderers.AddRange(helper.GetComponentsInChildren<Renderer>(true));
            }
            if (!hide && !controllersWereHidden) return;
            foreach (var r in controllerRenderers)
                if (r != null) r.enabled = !hide;
            controllersWereHidden = hide;
        }

        // ---------- Panels and tuning ----------

        void BuildPanels()
        {
            Action<Collider, Action> register = (col, action) => buttons[col] = action;
            tuningPanel = new TuningPanel(tuning, OnTuningChanged, LogTuning, ResetTuning, ShowTuningPanel,
                kind => haptics.Play(kind, OVRInput.Controller.Touch), register, style);
            tuningPanel.Build();
            tuningPanel.Visible = false;
            aiMenu = new AiMenu(options, ToggleAI, SetStrength, SetArrows, ShowAiMenu, register, style);
            aiMenu.Build();
            aiMenu.Visible = false;
            movesPanel = new MovesPanel(ToggleMoves, register, style);
            movesPanel.Build();
            movesPanel.Visible = options.moveList;
            clockBar = new ClockBar(register, style);
            clockBar.Build(header, new Vector3(0f, -0.046f, 0f));
        }

        /// <summary>Stands a panel beside the board at a fixed world size, facing the player's head.</summary>
        void PlacePanel(FloatingPanel p, float x)
        {
            if (p == null || p.Root == null) return;
            Vector3 offset = new Vector3(x, p.Height * 0.5f + 0.02f, 0f);
            p.Place(board.transform.position + board.transform.rotation * offset, Head.position);
        }

        // Both menus use the same spot, so opening one closes the other.
        void ShowTuningPanel()
        {
            tuningPanel.Visible = !tuningPanel.Visible;
            aiMenu.Visible = false;
        }

        void ShowAiMenu()
        {
            aiMenu.Visible = !aiMenu.Visible;
            tuningPanel.Visible = false;
        }

        void OnTuningChanged()
        {
            tuning.Save();
            ApplyTuning();
        }

        void ResetTuning()
        {
            tuning.CopyFrom(new Tuning());
            OnTuningChanged();
        }

        void LogTuning()
        {
            Debug.Log($"[Breakthrough TUNING] I like these values: {tuning.Describe()} (version {Version})");
        }

        /// <summary>Pushes the tuning values into the scene. Safe to call any time.</summary>
        void ApplyTuning()
        {
            // The board is scaled as a whole. Squares are 0.05 in its own units, so the scale is the ratio.
            float scale = tuning.squareSize / board.squareSize;
            board.transform.localScale = Vector3.one * scale;
            // At zero or below, the board is a thin sheet at that height.
            board.SetTileThickness(Mathf.Max(tuning.boardThickness, 0.0001f) / scale);
            // The buttons rest on the table beside the board, not level with its top.
            foreach (var b in buttonRoots)
                b.localPosition = new Vector3(b.localPosition.x, -tuning.boardThickness / scale, b.localPosition.z);
            board.pieceDiameterFraction = tuning.pieceDiameter;

            // Piece height is set in world meters, so it stays put when the board size changes.
            float localHeight = Mathf.Max(tuning.pieceHeight, 0.0001f) / scale;
            if (!Mathf.Approximately(localHeight, board.pieceHeight))
            {
                CancelGrab();
                board.pieceHeight = localHeight;
                board.Rebuild(pos);
                ClearSelection();
                if (premove.HasValue) board.ShowPremove(premove.Value);
                UpdateStatus();
            }

            if (line != null)
            {
                line.startWidth = line.endWidth = tuning.rayWidth;
                line.gameObject.SetActive(tuning.showRay);
            }
            if (reticle != null) reticle.localScale = Vector3.one * tuning.reticleSize;
            if (tip != null) tip.localScale = Vector3.one * tuning.tipSize;
            if (depth != null) depth.OcclusionShadersMode = tuning.occlusion ? OcclusionShadersMode.SoftOcclusion : OcclusionShadersMode.None;
            tuningPanel?.Refresh();
        }

        Aim ReadAim()
        {
            Aim best = default;
            foreach (var s in sources)
            {
                bool avail, down = false, held = false, up = false;
                bool gDown = false, gHeld = false, gUp = false, hasPoint = false;
                Vector3 point = default;
                Ray ray = default;
                if (s.hand == null)
                {
                    avail = s.anchor != null && OVRInput.IsControllerConnected(s.controller);
                    if (avail)
                    {
                        ray = new Ray(s.anchor.position, s.anchor.forward);
                        down = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, s.controller);
                        held = OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, s.controller);
                        up = OVRInput.GetUp(OVRInput.Button.PrimaryIndexTrigger, s.controller);
                        // The grip (middle finger) picks up a piece at the controller tip. The trigger is the ray.
                        gHeld = OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, s.controller);
                        gDown = gHeld && !s.prevGrab;
                        gUp = !gHeld && s.prevGrab;
                        s.prevGrab = gHeld;
                        point = s.anchor.position + s.anchor.forward * tuning.controllerGrabOffset;
                        hasPoint = true;
                    }
                }
                else
                {
                    avail = s.hand.IsTracked && s.hand.IsPointerPoseValid && s.hand.PointerPose != null;
                    bool pinch = avail && s.hand.GetFingerIsPinching(OVRHand.HandFinger.Index);
                    down = pinch && !s.prevPinch;
                    up = avail && !pinch && s.prevPinch;
                    held = pinch;
                    s.prevPinch = pinch;
                    // A middle-finger pinch picks up a piece at the pinch point. The index pinch is the ray.
                    bool middle = avail && s.hand.GetFingerIsPinching(OVRHand.HandFinger.Middle);
                    gDown = middle && !s.prevGrab;
                    gUp = avail && !middle && s.prevGrab;
                    gHeld = middle;
                    s.prevGrab = middle;
                    if (avail)
                    {
                        ray = new Ray(s.hand.PointerPose.position, s.hand.PointerPose.forward);
                        // Always the middle finger, since that is the one that grabs, so the touch vote does not jump
                        // when the pinch starts.
                        hasPoint = TryPinchPoint(s.joints, Oculus.Interaction.Input.HandJointId.HandMiddleTip, out point);
                    }
                }
                if (!avail)
                {
                    s.pointed.Clear();
                    s.touched.Clear();
                    s.rays.Clear();
                    s.prevGrab = false;
                    s.live = false;
                    continue;
                }
                // A press nudges the pointer and the hand, so it acts on what they were on most over the last moments,
                // not counting the frame of the press itself.
                float now = Time.time, window = tuning.voteWindow;
                float weight = Mathf.Max(Time.deltaTime, 0.001f);
                Target under = RayTarget(ray);
                s.pointed.Trim(now, window);
                if (!s.pointed.TryWinner(out Target target)) target = under;
                s.pointed.Add(now, weight, under);

                int touching = hasPoint && TryReach(point, out int reachCol, out int reachRow) ? reachCol * Position.Size + reachRow : -1;
                s.touched.Trim(now, window);
                if (!s.touched.TryWinner(out int reach)) reach = touching;
                s.touched.Add(now, weight, touching);

                s.rays.Enqueue((now, ray));
                while (s.rays.Count > 1 && now - s.rays.Peek().time > window) s.rays.Dequeue();

                string key = s.hand == null ? s.controller.ToString() : "Hand " + s.hand.GetHand();
                s.key = key;
                s.live = true;
                s.target = target;
                if (down || gDown) activeSource = key;
                // While a piece is held, only the controller or hand that picked it up is listened to.
                if (lockedSource != null && key != lockedSource) continue;
                if (!best.valid || (!(best.down || best.gDown) && (down || gDown || key == activeSource)))
                    best = new Aim
                    {
                        valid = true,
                        down = down,
                        held = held,
                        up = up,
                        gDown = gDown,
                        gHeld = gHeld,
                        gUp = gUp,
                        hasPoint = hasPoint,
                        point = point,
                        ray = ray,
                        pastRay = s.rays.Peek().ray,
                        target = target,
                        reach = reach,
                        source = key
                    };
            }
#if ENABLE_INPUT_SYSTEM
            if (!best.valid && (lockedSource == null || lockedSource == "Mouse")
                && Application.isEditor && Mouse.current != null && Camera.main != null)
            {
                var mouseRay = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                best = new Aim
                {
                    valid = true,
                    down = Mouse.current.leftButton.wasPressedThisFrame,
                    held = Mouse.current.leftButton.isPressed,
                    up = Mouse.current.leftButton.wasReleasedThisFrame,
                    ray = mouseRay,
                    pastRay = mouseRay,
                    target = RayTarget(mouseRay),
                    reach = -1,
                    source = "Mouse"
                };
            }
#endif
            return best;
        }

        /// <summary>The point between the thumb tip and the given fingertip, where a pinched piece sits.</summary>
        static bool TryPinchPoint(List<Oculus.Interaction.Input.Hand> hands, Oculus.Interaction.Input.HandJointId finger, out Vector3 point)
        {
            point = default;
            if (hands == null) return false;
            foreach (var h in hands)
            {
                if (h == null || !h.IsConnected) continue;
                if (h.GetJointPose(finger, out Pose tipPose)
                    && h.GetJointPose(Oculus.Interaction.Input.HandJointId.HandThumbTip, out Pose thumb))
                {
                    point = (tipPose.position + thumb.position) * 0.5f;
                    return true;
                }
            }
            return false;
        }

        bool TryPlacementPoint(Ray ray, out Vector3 point)
        {
            point = default;
            usingRealSurface = false;
            try
            {
                if (envRaycast != null && envRaycast.isActiveAndEnabled && EnvironmentRaycastManager.IsSupported
                    && envRaycast.Raycast(ray, out var hit) && hit.status == EnvironmentRaycastHitStatus.Hit
                    && (hit.normal == Vector3.zero || hit.normal.y > 0.7f))
                {
                    point = hit.point;
                    usingRealSurface = true;
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Environment raycast failed, using fallback plane: " + e.Message);
            }
            var plane = new Plane(Vector3.up, new Vector3(0f, Head.position.y - fallbackDrop, 0f));
            if (plane.Raycast(ray, out float t) && t < 5f)
            {
                point = ray.GetPoint(t);
                return true;
            }
            return false;
        }

        void PositionBoard(Vector3 point)
        {
            Vector3 fwd = point - Head.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Head.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            // The point is on the table. The board's origin is its top surface.
            board.transform.SetPositionAndRotation(point + Vector3.up * tuning.boardThickness, Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        /// <summary>The vibration events, so tests can watch them.</summary>
        public Haptics Haptics => haptics;

        /// <summary>Current game position (read-only use).</summary>
        public Position CurrentPosition => pos;

        /// <summary>Treats the board as placed and processes a press along a world-space ray. Used by input and tests.</summary>
        public void PressAt(Ray ray)
        {
            placing = false;
            RecordPlacement();
            Press(RayTarget(ray));
        }

        /// <summary>What a ray is on right now: the nearest button or panel, or the piece or square on the board.</summary>
        Target RayTarget(Ray ray)
        {
            bool onUi = Physics.Raycast(ray, out RaycastHit hit, 5f) && buttons.ContainsKey(hit.collider);
            int c = -1, r = -1;
            float distance = 0f;
            bool onBoard = !placing && board.TryPickSolid(ray, pos, out c, out r, out distance);
            if (onUi && (!onBoard || hit.distance < distance))
                return new Target(hit.collider, hit.collider == movesPanel.ListArea ? movesPanel.PlyAt(hit.point) : -1);
            return onBoard ? new Target(c, r) : default;
        }

        /// <param name="source">Which controller or hand pressed. When given, pressing one of your pieces also picks it up.</param>
        void Press(Target target, string source = null)
        {
            var hand = ControllerOf(source);
            if (target.ui != null && target.ui == movesPanel.ListArea)
            {
                if (!target.ui.gameObject.activeInHierarchy) return;
                haptics.Play(Buzz.Button, hand);
                RewindTo(target.item);
                return;
            }
            if (TryPressButton(target, true, hand)) return;
            if (!CanInput) return;
            if (!target.TryGetSquare(out int c, out int r))
            {
                ClearSelection();
                ClearPremove();
                return;
            }
            // Checked first because a queued move may land on an own piece, which is how a recapture is entered.
            if (selCol >= 0 && r == selRow + Forward && IsDestination(c, r))
            {
                Commit(MoveFrom(selCol, selRow, c), hand);
                return;
            }
            if (pos[c, r] == Mine)
            {
                Select(c, r);
                if (source != null) BeginGrab(c, r, source);
                return;
            }
            ClearSelection();
            ClearPremove();
        }

        /// <summary>The controller behind a source name. None for a hand or the mouse, which cannot vibrate.</summary>
        OVRInput.Controller ControllerOf(string source)
        {
            foreach (var s in sources)
                if (s.hand == null && s.key == source) return s.controller;
            return OVRInput.Controller.None;
        }

        /// <summary>
        /// Runs the button or panel control being pressed. Returns false when the target is not one. A blank part of a
        /// panel has no action but still takes the press, unless <paramref name="panelsBlock"/> is false.
        /// </summary>
        bool TryPressButton(Target target, bool panelsBlock = true, OVRInput.Controller hand = OVRInput.Controller.None)
        {
            // The target looks back a moment, so its panel may have closed since.
            if (target.ui == null || !target.ui.gameObject.activeInHierarchy || !buttons.TryGetValue(target.ui, out var action)) return false;
            if (action == null) return panelsBlock;
            action();
            haptics.Play(Buzz.Button, hand);
            return true;
        }

        void Select(int c, int r)
        {
            // Picking a piece up again means the queued move is being reconsidered.
            ClearPremove();
            selCol = c;
            selRow = r;
            var dests = new List<Move>();
            for (int dx = c - 1; dx <= c + 1; dx++)
                if (Allowed(MoveFrom(c, r, dx))) dests.Add(MoveFrom(c, r, dx));
            selDests = dests;
            board.ShowSelection(c, r, dests, pos);
        }

        // ---------- Grabbing ----------

        void BeginGrab(int c, int r, string source)
        {
            if (!board.BeginHold(c, r)) return;
            board.SetHover(-1, -1);
            grab = new Grab { col = c, row = r, origin = c * Position.Size + r, source = source };
            lockedSource = source;
            haptics.Play(Buzz.Grab, ControllerOf(source));
            Debug.Log($"[Breakthrough {Version}] Grab {(char)('a' + c)}{r + 1} with {source}");
        }

        /// <summary>The square, encoded as col * size + row, that the held point is closest to among the origin and legal destinations. -1 if none is close enough.</summary>
        int NearestCandidate(Vector3 local)
        {
            float size = board.squareSize;
            int best = -1;
            float bestDist = size * tuning.snapRadius;
            void Consider(int c, int r)
            {
                BoardGeometry.SquareCenter(c, r, size, out float x, out float z);
                float d = new Vector2(local.x - x, local.z - z).magnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c * Position.Size + r;
                }
            }
            Consider(grab.col, grab.row);
            if (selDests != null)
                foreach (var m in selDests) Consider(m.Dx, m.Dy);
            return best;
        }

        bool CanMoveNow() => !gameOver && aiTask == null && !(options.aiEnabled && pos.SideToMove == Side.Black);

        /// <summary>The own piece that a hand or controller tip at a world point is touching, if any.</summary>
        bool TryReach(Vector3 worldPoint, out int c, out int r)
        {
            c = r = -1;
            // The touch volume is a cylinder around each piece. The tuning values are world meters, so they are
            // converted to board units before comparing.
            Vector3 local = board.transform.InverseTransformPoint(worldPoint);
            float sc = board.transform.lossyScale.x;
            if (local.y < -tuning.reachBelow / sc || local.y > tuning.reachAbove / sc) return false;
            float radius = tuning.reachRadius / sc;
            float best = radius;
            for (int col = 0; col < Position.Size; col++)
                for (int row = 0; row < Position.Size; row++)
                {
                    if (pos[col, row] != Mine) continue;
                    BoardGeometry.SquareCenter(col, row, board.squareSize, out float x, out float z);
                    float d = new Vector2(local.x - x, local.z - z).magnitude;
                    if (d < best)
                    {
                        best = d;
                        c = col;
                        r = row;
                    }
                }
            return c >= 0;
        }

        void UpdateHover(Aim aim)
        {
            // Swell the piece a press would take: the one a hand is touching, otherwise the one the ray is on.
            int c = -1, r = -1;
            if (aim.valid && CanInput)
            {
                if (aim.hasPoint && aim.reach >= 0)
                {
                    c = aim.reach / Position.Size;
                    r = aim.reach % Position.Size;
                }
                else if (aim.target.TryGetSquare(out int tc, out int tr) && (pos[tc, tr] == Mine || IsDestination(tc, tr)))
                {
                    c = tc;
                    r = tr;
                }
            }
            board.SetHover(c, r);
        }

        /// <summary>Picks up the piece the hand or controller is touching. Returns false when nothing is in reach.</summary>
        bool TryBeginDirectGrab(Aim aim)
        {
            if (!aim.hasPoint || !CanInput || aim.reach < 0) return false;
            int c = aim.reach / Position.Size, r = aim.reach % Position.Size;
            // The vote looks back a moment, so check the piece is still there to take.
            if (pos[c, r] != Mine) return false;
            Select(c, r);
            if (!board.BeginHold(c, r, true)) return false;
            board.SetHover(-1, -1);
            Vector3 local = board.transform.InverseTransformPoint(aim.point);
            BoardGeometry.SquareCenter(c, r, board.squareSize, out float x, out float z);
            grab = new Grab
            {
                col = c,
                row = r,
                origin = c * Position.Size + r,
                source = aim.source,
                direct = true,
                offset = new Vector3(x, board.pieceHeight * 0.5f, z) - local
            };
            lockedSource = aim.source;
            haptics.Play(Buzz.Grab, ControllerOf(aim.source));
            Debug.Log($"[Breakthrough {Version}] Hand grab {(char)('a' + c)}{r + 1} with {aim.source}");
            return true;
        }

        /// <summary>Records which square the held piece is over this frame and updates the ghost from the windowed result.</summary>
        void SampleGrab(Grab g, int square)
        {
            float now = Time.time;
            g.votes.Add(now, Mathf.Max(Time.deltaTime, 0.001f), square);
            g.votes.Trim(now, tuning.voteWindow);
            int before = g.target;
            g.votes.TryWinner(out g.target);
            if (g.target >= 0 && g.target != g.origin)
            {
                if (g.target != before) haptics.Play(Buzz.Snap, ControllerOf(g.source));
                int tc = g.target / Position.Size, tr = g.target % Position.Size;
                board.ShowGhost(tc, tr, Mine, pos[tc, tr] != Cell.Empty);
            }
            else board.HideGhost();
        }

        void UpdateGrab(Aim aim)
        {
            var g = grab;
            if (g.direct)
            {
                bool gone = !aim.valid || !aim.hasPoint;
                bool released = !gone && (aim.gUp || !aim.gHeld);
                // The release frame is not sampled, since opening the fingers is when the hand moves the most.
                if (!gone && !released)
                {
                    Vector3 held = board.transform.InverseTransformPoint(aim.point) + g.offset;
                    board.MoveHoldLocal(held);
                    SampleGrab(g, NearestCandidate(held));
                }
                if (gone || released) EndGrab(gone);
                return;
            }

            bool lost = !aim.valid;
            // The release frame is not sampled, since letting go is when the pointer moves the most.
            if (!lost && !aim.up && board.TryHoldPoint(aim.ray, out Vector3 local))
            {
                // A tap must not move the piece. The ray that taps the top of a solid piece would reach the board
                // behind it once the piece is lifted, so it stays home until the pointer really moves.
                if (!g.started)
                {
                    g.started = true;
                    g.start = local;
                }
                if (!g.engaged && (local - g.start).magnitude > board.squareSize * DragStartSquares) g.engaged = true;
                if (g.engaged)
                {
                    // Only a piece that can be captured is solid while one is held. The others would hide legal squares.
                    // Pointing at a capture target means its square, so the held piece jumps onto it.
                    if (board.TryPickSolid(aim.ray, pos, out int c, out int r, out _, IsDestination)
                        && IsDestination(c, r) && pos[c, r] != Cell.Empty)
                    {
                        BoardGeometry.SquareCenter(c, r, board.squareSize, out float x, out float z);
                        local = new Vector3(x, 0f, z);
                    }
                    board.MoveHold(local);
                    SampleGrab(g, NearestCandidate(local));
                }
                else SampleGrab(g, g.origin);
            }
            if (aim.up || lost) EndGrab(lost);
        }

        void EndGrab(bool cancel)
        {
            var g = grab;
            grab = null;
            lockedSource = null;
            int t = cancel ? -1 : g.target;
            // Checked again here, since the computer may have moved while the piece was held.
            if (t >= 0 && t != g.origin && Allowed(MoveFrom(g.col, g.row, t / Position.Size)))
            {
                var m = MoveFrom(g.col, g.row, t / Position.Size);
                Debug.Log($"[Breakthrough {Version}] Drop {(char)('a' + m.Sx)}{m.Sy + 1} -> {(char)('a' + m.Dx)}{m.Dy + 1}");
                // A queued move is not played yet, so the piece goes back home for now.
                if (Premoving) board.ReturnHeld(g.col, g.row);
                Commit(m, ControllerOf(g.source));
            }
            else
            {
                // Dropped on its own square or away from every legal square: it goes home and stays selected.
                board.ReturnHeld(g.col, g.row);
            }
        }

        void CancelGrab()
        {
            if (grab == null) return;
            board.ReturnHeld(grab.col, grab.row);
            grab = null;
            lockedSource = null;
        }

        void ClearSelection()
        {
            selDests = null;
            selCol = selRow = -1;
            if (board != null) board.ClearMarkers();
        }

        // ---------- Visuals ----------

        void BuildRayVisuals()
        {
            var lineGo = new GameObject("Pointer Ray");
            lineGo.transform.SetParent(transform, false);
            line = lineGo.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = line.endWidth = 0.003f;
            line.sharedMaterial = rayMat;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;

            var ret = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ret.name = "Pointer Reticle";
            Destroy(ret.GetComponent<Collider>());
            ret.transform.SetParent(transform, false);
            ret.transform.localScale = Vector3.one * 0.012f;
            ret.GetComponent<MeshRenderer>().sharedMaterial = rayMat;
            ret.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ret.SetActive(false);
            reticle = ret.transform;

            // A small dot at the hand or controller grab point. It stands in for the hidden controller model.
            var tipGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tipGo.name = "Grab Tip";
            Destroy(tipGo.GetComponent<Collider>());
            tipGo.transform.SetParent(transform, false);
            // Never hidden by real objects: the grab point is between the fingers or inside the real controller.
            var tipMat = new Material(rayMat);
            tipMat.SetFloat("_Occlude", 0f);
            tipGo.GetComponent<MeshRenderer>().sharedMaterial = tipMat;
            tipGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tipGo.SetActive(false);
            tip = tipGo.transform;
        }

        void UpdateRayVisual(Aim aim, Vector3 placePoint, bool hasPlacePoint)
        {
            if (!aim.valid)
            {
                line.enabled = false;
                reticle.gameObject.SetActive(false);
                return;
            }
            Vector3 end;
            bool hit = false;
            if (hasPlacePoint)
            {
                end = placePoint;
                hit = true;
            }
            else
            {
                bool onUi = Physics.Raycast(aim.ray, out RaycastHit h, 3f);
                // The dot passes through whatever the held piece passes through.
                var solid = grab != null && grab.engaged ? (Func<int, int, bool>)IsDestination : null;
                bool onBoard = board.TryPickSolid(aim.ray, pos, out _, out _, out float distance, solid);
                hit = onUi || onBoard;
                if (onUi && (!onBoard || h.distance < distance)) end = h.point;
                else end = aim.ray.GetPoint(onBoard ? distance : 1.5f);
            }

            line.enabled = true;
            line.SetPosition(0, aim.ray.origin);
            line.SetPosition(1, end);
            reticle.gameObject.SetActive(hit);
            reticle.position = end;
        }

        void BuildStatusText()
        {
            // The header is a child of the board, so it moves and scales with it. The clock bar joins it later.
            header = new GameObject("Header").transform;
            header.SetParent(board.transform, false);
            header.localPosition = new Vector3(0f, 0.095f, board.HalfExtent + 0.035f);
            var go = new GameObject("Status");
            go.transform.SetParent(header, false);
            go.transform.localPosition = new Vector3(0f, 0.022f, 0f);
            statusText = go.AddComponent<TextMeshPro>();
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.enableAutoSizing = true;
            statusText.fontSizeMin = 0.1f;
            statusText.fontSizeMax = 0.4f;
            statusText.rectTransform.sizeDelta = new Vector2(0.5f, 0.08f);
            statusText.color = Color.white;
            if (textMat != null) statusText.fontSharedMaterial = textMat;
        }

        void UpdateStatus()
        {
            // The side to move (or the winner, once the game ends) breathes. Nothing breathes while placing.
            board.SetBreathing(placing ? Side.None : gameOver ? winner : pos.SideToMove);
            if (statusText == null) return;
            string s;
            if (placing)
                s = "Aim at a table and pinch or pull trigger to place the board" + (usingRealSurface ? "" : " (estimated height)");
            else if (gameOver)
                s = (winner == Side.White ? "White" : "Black") + " wins!";
            else if (aiTask != null)
                s = premove.HasValue
                    ? "Queued " + MoveLog.Notation(premove.Value, false) + ", Black is thinking"
                    : "Black (AI) is thinking...";
            else
            {
                string who = pos.SideToMove == Side.White ? "White" : "Black";
                s = options.aiEnabled ? "Your move (White)" : who + " to move";
            }
            statusText.text = "<b>Breakthrough " + Version + "</b>\n" + s;
        }

        const float ButtonFontSize = 0.17f;
        const float ButtonGap = 0.012f;
        const float ButtonPadding = 0.024f;

        /// <summary>
        /// Two rows along the near edge: game actions first, then the things that can be shown or hidden.
        /// A lit button means its panel or feature is on.
        /// </summary>
        void BuildButtons()
        {
            float z = -(board.HalfExtent + 0.045f);
            var actions = AddButtonRow(z, new[] { "New Game", "Undo", "Move Board" }, new Action[] { NewGame, Undo, BeginPlacing });
            undoButton = actions[1];
            moveBoardButton = actions[2];
            // Left to right matches where things open: the move list on the left, the two menus on the right.
            var views = AddButtonRow(z - 0.043f, new[] { "Moves", "Timer", "Tune", "AI Menu" },
                new Action[] { ToggleMoves, ToggleTimer, ShowTuningPanel, ShowAiMenu });
            movesButton = views[0];
            timerButton = views[1];
            tuneButton = views[2];
            aiButton = views[3];
        }

        /// <summary>
        /// Buttons spanning the full board width, outer edges flush with the board corners. Each width is proportional
        /// to its measured label width, so long labels get more room.
        /// </summary>
        PanelButton[] AddButtonRow(float z, string[] labels, Action[] actions)
        {
            var probeGo = new GameObject("Label Probe");
            var probe = probeGo.AddComponent<TextMeshPro>();
            probe.fontSize = ButtonFontSize;
            probe.textWrappingMode = TextWrappingModes.NoWrap;
            if (textMat != null) probe.fontSharedMaterial = textMat;
            var want = new float[labels.Length];
            float sum = 0f;
            for (int i = 0; i < labels.Length; i++)
            {
                want[i] = probe.GetPreferredValues(labels[i]).x + ButtonPadding;
                sum += want[i];
            }
            Destroy(probeGo);

            float usable = board.HalfExtent * 2f - ButtonGap * (labels.Length - 1);
            float scale = usable / sum;
            float left = -board.HalfExtent;
            var made = new PanelButton[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                float width = want[i] * scale;
                made[i] = AddButton(labels[i], left + width * 0.5f, width, z, actions[i]);
                left += width + ButtonGap;
            }
            return made;
        }

        PanelButton AddButton(string label, float x, float width, float z, Action action)
        {
            // The root stays at unit scale so the label is not distorted. The cube child is the visual and the collider.
            var root = new GameObject("Button " + label);
            root.transform.SetParent(board.transform, false);
            root.transform.localPosition = new Vector3(x, 0f, z);
            buttonRoots.Add(root.transform);

            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Body";
            b.transform.SetParent(root.transform, false);
            b.transform.localPosition = new Vector3(0f, 0.0075f, 0f);
            b.transform.localScale = new Vector3(width, 0.015f, 0.035f);
            var mr = b.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            buttons[b.GetComponent<Collider>()] = action;

            var t = new GameObject("Label");
            t.transform.SetParent(root.transform, false);
            // Lay the text flat on the button's top face, readable from the player's side.
            t.transform.localPosition = new Vector3(0f, 0.022f, 0f);
            t.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var tmp = t.AddComponent<TextMeshPro>();
            tmp.text = label;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = false;
            tmp.fontSize = ButtonFontSize;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(width, 0.03f);
            tmp.color = Color.white;
            if (textMat != null) tmp.fontSharedMaterial = textMat;
            return new PanelButton(style, mr, tmp);
        }

        /// <summary>Keeps the lit and dimmed states of the board buttons true to what is on screen.</summary>
        void UpdateButtons()
        {
            undoButton.Show(false, history.Count > 0);
            moveBoardButton.Show(placing);
            aiButton.Show(aiMenu.Visible);
            movesButton.Show(movesPanel.Visible);
            timerButton.Show(options.timer);
            tuneButton.Show(tuningPanel.Visible);
        }
    }
}
