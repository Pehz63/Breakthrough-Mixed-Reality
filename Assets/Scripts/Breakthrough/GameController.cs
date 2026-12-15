using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meta.XR;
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
        public bool aiEnabled = true;
        [Range(1, 5)] public int aiDepth = 3;
        [Tooltip("When no real surface is hit, the board is placed this far below the head.")]
        public float fallbackDrop = 0.5f;
        [Tooltip("A controller grabs with a point this far in front of its tracked origin. Raise it if the grab point feels too close to you.")]
        public float controllerGrabOffset = 0.05f;

        Position pos;
        readonly Stack<Position> history = new Stack<Position>();
        bool placing = true;
        bool usingRealSurface, shownRealSurface;
        /// <summary>Shown in the status text and logs so a stale build is easy to spot. Bump on every change.</summary>
        const string Version = "v1.4";
        string lastSource = "";
        Vector3 placedPos;
        Quaternion placedRot = Quaternion.identity;
        bool gameOver;
        Side winner;
        int selCol = -1, selRow = -1;

        Task<Move> aiTask;
        int version, aiVersion;
        float aiStartTime;

        TextMeshPro statusText;
        TextMeshPro aiLabel;
        readonly Dictionary<Collider, Action> buttons = new Dictionary<Collider, Action>();
        LineRenderer line;
        Transform reticle;

        class Source
        {
            public OVRInput.Controller controller;
            public Transform anchor;
            public OVRHand hand;
            public List<Oculus.Interaction.Input.Hand> joints;
            public bool prevPinch, prevGrab;
            public readonly Queue<Ray> history = new Queue<Ray>();
        }
        readonly List<Source> sources = new List<Source>();

        struct Aim
        {
            public bool valid, down, held, up;
            /// <summary>Direct grab input: trigger or grip on a controller, pinch on a hand.</summary>
            public bool gDown, gHeld, gUp;
            /// <summary>Where the hand or controller tip is, in world space, when known.</summary>
            public bool hasPoint;
            public Vector3 point;
            public Ray ray, stableRay;
            public string source;
        }

        // ---------- Grab state ----------

        /// <summary>One frame's best guess of which square the held piece is over, with how long that frame lasted.</summary>
        struct Vote
        {
            public float time, weight;
            public int square;
        }

        class Grab
        {
            /// <summary>True when the piece is held in the hand. False when it is dragged along a pointer ray.</summary>
            public bool direct;
            /// <summary>Piece position minus hand position in board space when picked up, so the piece does not jump.</summary>
            public Vector3 offset;
            public int col, row, origin;
            public string source;
            public int target = -1;
            public readonly List<Vote> votes = new List<Vote>();
        }

        /// <summary>The ghost and the drop both use the square that got the most hover time in this window, so the flick of releasing cannot change the result.</summary>
        const float VoteWindow = 0.5f;
        /// <summary>A held piece snaps to a legal square only when it is within this many square sizes of its center.</summary>
        const float SnapRadius = 0.85f;

        Grab grab;
        string lockedSource;
        List<Move> selDests;
        readonly float[] voteSums = new float[Position.Size * Position.Size + 1];

        Transform Head => rig != null ? rig.centerEyeAnchor : (Camera.main != null ? Camera.main.transform : transform);

        void Start()
        {
            // The Interaction SDK rig includes a first-person locomotor with gravity. With no floor collider in the
            // scene it drops the whole rig forever, which carries the player away from the placed board.
            foreach (var locomotor in FindObjectsByType<Oculus.Interaction.Locomotion.FirstPersonLocomotor>())
                locomotor.GravityFactor = 0f;

            if (rig == null) rig = FindAnyObjectByType<OVRCameraRig>();
            if (envRaycast == null) envRaycast = FindAnyObjectByType<EnvironmentRaycastManager>();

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
            BuildStatusText();
            BuildButtons();

            NewGame();
            PositionBoard(DefaultBoardPoint());
            Debug.Log($"[Breakthrough {Version}] Start: head at {Head.position}, rig at {(rig != null ? rig.transform.position : Vector3.zero)}");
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
            version++;
            aiTask = null;
            pos = Position.Start();
            history.Clear();
            gameOver = false;
            winner = Side.None;
            ClearSelection();
            board.Rebuild(pos);
            UpdateStatus();
            MaybeStartAI();
        }

        void Undo()
        {
            if (aiTask != null || history.Count == 0) return;
            CancelGrab();
            version++;
            pos = history.Pop();
            if (aiEnabled)
                while (history.Count > 0 && pos.SideToMove == Side.Black) pos = history.Pop();
            gameOver = false;
            winner = Side.None;
            ClearSelection();
            board.Rebuild(pos);
            UpdateStatus();
        }

        void ToggleAI()
        {
            aiEnabled = !aiEnabled;
            if (aiLabel != null) aiLabel.text = aiEnabled ? "AI: On" : "AI: Off";
            UpdateStatus();
            MaybeStartAI();
        }

        void BeginPlacing()
        {
            CancelGrab();
            board.SetHover(-1, -1);
            placing = true;
            ClearSelection();
            UpdateStatus();
        }

        void PlayMove(Move m)
        {
            history.Push(pos.Clone());
            Side w = Rules.Apply(pos, m);
            board.ApplyMove(m);
            ClearSelection();
            if (w != Side.None)
            {
                gameOver = true;
                winner = w;
            }
            UpdateStatus();
            MaybeStartAI();
        }

        void MaybeStartAI()
        {
            if (!aiEnabled || gameOver || aiTask != null || pos.SideToMove != Side.Black) return;
            var snapshot = pos.Clone();
            int depth = aiDepth;
            aiVersion = ++version;
            aiStartTime = Time.time;
            aiTask = Task.Run(() => SimpleAI.Choose(snapshot, depth, new System.Random()));
            UpdateStatus();
        }

        void PollAI()
        {
            if (aiTask == null || !aiTask.IsCompleted || Time.time - aiStartTime < 0.5f) return;
            var task = aiTask;
            aiTask = null;
            if (task.IsFaulted)
            {
                Debug.LogError("AI failed: " + task.Exception);
                UpdateStatus();
                return;
            }
            if (aiVersion != version || gameOver) return;
            PlayMove(task.Result);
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
                    UpdateRayVisual(aim, point, true);
                    if (aim.down)
                    {
                        if (TryPlacementPoint(aim.stableRay, out Vector3 stablePoint)) PositionBoard(stablePoint);
                        placing = false;
                        placedPos = board.transform.position;
                        placedRot = board.transform.rotation;
                        UpdateStatus();
                        Debug.Log($"[Breakthrough] Board placed at {placedPos}, head at {Head.position}, rig at {(rig != null ? rig.transform.position : Vector3.zero)}, real surface: {usingRealSurface}");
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
                if (grab != null) UpdateGrab(aim);
                else
                {
                    UpdateHover(aim);
                    if (aim.valid && aim.gDown && TryBeginDirectGrab(aim)) { }
                    else if (aim.valid && aim.down) HandlePress(aim.stableRay, aim.source);
                }
            }
            PollAI();
        }

        void LateUpdate()
        {
            if (statusText == null || board == null) return;
            // Once placed, the board must not move unless the user asks. Log and undo any outside change.
            if (!placing && ((board.transform.position - placedPos).sqrMagnitude > 1e-4f
                || Quaternion.Angle(board.transform.rotation, placedRot) > 1f))
            {
                Debug.LogWarning($"[Breakthrough] Board was moved by something else to {board.transform.position}. Restoring {placedPos}.");
                board.transform.SetPositionAndRotation(placedPos, placedRot);
            }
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
                        // Either the trigger or the grip squeezes a piece held at the controller tip.
                        gHeld = held || OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, s.controller);
                        gDown = gHeld && !s.prevGrab;
                        gUp = !gHeld && s.prevGrab;
                        s.prevGrab = gHeld;
                        point = s.anchor.position + s.anchor.forward * controllerGrabOffset;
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
                    gDown = down;
                    gHeld = held;
                    gUp = up;
                    if (avail)
                    {
                        ray = new Ray(s.hand.PointerPose.position, s.hand.PointerPose.forward);
                        hasPoint = TryPinchPoint(s.joints, out point);
                    }
                }
                if (!avail)
                {
                    s.history.Clear();
                    s.prevGrab = false;
                    continue;
                }
                // A press nudges the pointer, so presses use the pose from a few frames earlier.
                s.history.Enqueue(ray);
                if (s.history.Count > 8) s.history.Dequeue();
                string key = s.hand == null ? s.controller.ToString() : "Hand " + s.hand.GetHand();
                // While a piece is held, only the controller or hand that picked it up is listened to.
                if (lockedSource != null && key != lockedSource) continue;
                if (!best.valid || ((down || gDown) && !(best.down || best.gDown)))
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
                        stableRay = s.history.Peek(),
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
                    stableRay = mouseRay,
                    source = "Mouse"
                };
            }
#endif
            return best;
        }

        /// <summary>The point between the thumb tip and index fingertip, where a pinched piece sits.</summary>
        static bool TryPinchPoint(List<Oculus.Interaction.Input.Hand> hands, out Vector3 point)
        {
            point = default;
            if (hands == null) return false;
            foreach (var h in hands)
            {
                if (h == null || !h.IsConnected) continue;
                if (h.GetJointPose(Oculus.Interaction.Input.HandJointId.HandIndexTip, out Pose index)
                    && h.GetJointPose(Oculus.Interaction.Input.HandJointId.HandThumbTip, out Pose thumb))
                {
                    point = (index.position + thumb.position) * 0.5f;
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
            board.transform.SetPositionAndRotation(point, Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        /// <summary>Current game position (read-only use).</summary>
        public Position CurrentPosition => pos;

        /// <summary>Treats the board as placed and processes a press along a world-space ray. Used by input and tests.</summary>
        public void PressAt(Ray ray)
        {
            placing = false;
            HandlePress(ray);
        }

        /// <param name="source">Which controller or hand pressed. When given, pressing one of your pieces also picks it up.</param>
        void HandlePress(Ray ray, string source = null)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, 5f) && buttons.TryGetValue(hit.collider, out var action))
            {
                action();
                return;
            }
            if (gameOver || aiTask != null) return;
            if (aiEnabled && pos.SideToMove == Side.Black) return;
            if (!board.TryPick(ray, out int c, out int r))
            {
                ClearSelection();
                return;
            }
            Cell mine = pos.SideToMove == Side.White ? Cell.White : Cell.Black;
            int dir = pos.SideToMove == Side.White ? 1 : -1;
            if (pos[c, r] == mine)
            {
                Select(c, r);
                if (source != null) BeginGrab(c, r, source);
                return;
            }
            if (selCol >= 0 && r == selRow + dir && Rules.IsLegal(pos, selCol, selRow, c))
            {
                PlayMove(new Move(selCol, selRow, c, r));
                return;
            }
            ClearSelection();
        }

        void Select(int c, int r)
        {
            selCol = c;
            selRow = r;
            int dir = pos.SideToMove == Side.White ? 1 : -1;
            var dests = new List<Move>();
            for (int dx = c - 1; dx <= c + 1; dx++)
                if (Rules.IsLegal(pos, c, r, dx)) dests.Add(new Move(c, r, dx, r + dir));
            selDests = dests;
            board.ShowSelection(c, r, dests, pos);
        }

        // ---------- Grabbing ----------

        void BeginGrab(int c, int r, string source)
        {
            if (!board.BeginHold(c, r)) return;
            grab = new Grab { col = c, row = r, origin = c * Position.Size + r, source = source };
            lockedSource = source;
            Debug.Log($"[Breakthrough {Version}] Grab {(char)('a' + c)}{r + 1} with {source}");
        }

        /// <summary>The square, encoded as col * size + row, that the held point is closest to among the origin and legal destinations. -1 if none is close enough.</summary>
        int NearestCandidate(Vector3 local)
        {
            float size = board.squareSize;
            int best = -1;
            float bestDist = size * SnapRadius;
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

        /// <summary>Square with the most hover time in the window. Ties go to the one hovered most recently.</summary>
        int WindowedTarget(List<Vote> votes)
        {
            Array.Clear(voteSums, 0, voteSums.Length);
            float max = 0f;
            foreach (var v in votes)
            {
                float s = voteSums[v.square + 1] += v.weight;
                if (s > max) max = s;
            }
            for (int i = votes.Count - 1; i >= 0; i--)
                if (voteSums[votes[i].square + 1] >= max - 1e-6f) return votes[i].square;
            return -1;
        }

        bool CanMoveNow() => !gameOver && aiTask == null && !(aiEnabled && pos.SideToMove == Side.Black);

        /// <summary>The own piece that a hand or controller tip at a world point is touching, if any.</summary>
        bool TryReach(Vector3 worldPoint, out int c, out int r)
        {
            c = r = -1;
            Vector3 local = board.transform.InverseTransformPoint(worldPoint);
            if (local.y < -0.03f || local.y > 0.09f) return false;
            if (!BoardGeometry.TryGetSquare(local.x, local.z, board.squareSize, out c, out r)) return false;
            Cell mine = pos.SideToMove == Side.White ? Cell.White : Cell.Black;
            return pos[c, r] == mine;
        }

        void UpdateHover(Aim aim)
        {
            if (aim.valid && aim.hasPoint && CanMoveNow() && TryReach(aim.point, out int c, out int r)) board.SetHover(c, r);
            else board.SetHover(-1, -1);
        }

        /// <summary>Picks up the piece the hand or controller is touching. Returns false when nothing is in reach.</summary>
        bool TryBeginDirectGrab(Aim aim)
        {
            if (!aim.hasPoint || !CanMoveNow() || !TryReach(aim.point, out int c, out int r)) return false;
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
            Debug.Log($"[Breakthrough {Version}] Hand grab {(char)('a' + c)}{r + 1} with {aim.source}");
            return true;
        }

        /// <summary>Records which square the held piece is over this frame and updates the ghost from the windowed result.</summary>
        void SampleGrab(Grab g, Vector3 local)
        {
            float now = Time.time;
            g.votes.Add(new Vote { time = now, weight = Mathf.Max(Time.deltaTime, 0.001f), square = NearestCandidate(local) });
            g.votes.RemoveAll(v => now - v.time > VoteWindow);
            g.target = WindowedTarget(g.votes);
            if (g.target >= 0 && g.target != g.origin)
            {
                int tc = g.target / Position.Size, tr = g.target % Position.Size;
                Cell mine = pos.SideToMove == Side.White ? Cell.White : Cell.Black;
                board.ShowGhost(tc, tr, mine, pos[tc, tr] != Cell.Empty);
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
                    SampleGrab(g, held);
                }
                if (gone || released) EndGrab(gone);
                return;
            }

            bool lost = !aim.valid;
            // The release frame is not sampled, since letting go is when the pointer moves the most.
            if (!lost && !aim.up && board.TryHoldPoint(aim.ray, out Vector3 local))
            {
                board.MoveHold(local);
                SampleGrab(g, local);
            }
            if (aim.up || lost) EndGrab(lost);
        }

        void EndGrab(bool cancel)
        {
            var g = grab;
            grab = null;
            lockedSource = null;
            int t = cancel ? -1 : g.target;
            if (t >= 0 && t != g.origin)
            {
                var m = new Move(g.col, g.row, t / Position.Size, t % Position.Size);
                Debug.Log($"[Breakthrough {Version}] Drop {(char)('a' + m.Sx)}{m.Sy + 1} -> {(char)('a' + m.Dx)}{m.Dy + 1}");
                PlayMove(m);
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
            else if (Physics.Raycast(aim.ray, out RaycastHit h, 3f))
            {
                end = h.point;
                hit = true;
            }
            else if (board != null && board.TryPick(aim.ray, out _, out _))
            {
                new Plane(board.transform.up, board.transform.position).Raycast(aim.ray, out float t);
                end = aim.ray.GetPoint(t);
                hit = true;
            }
            else end = aim.ray.GetPoint(1.5f);

            line.enabled = true;
            line.SetPosition(0, aim.ray.origin);
            line.SetPosition(1, end);
            reticle.gameObject.SetActive(hit);
            reticle.position = end;
        }

        void BuildStatusText()
        {
            // A plain child of the board, so it is placed by the same transform as the tiles and pieces.
            // Its front faces the White side, where the player stands.
            var go = new GameObject("Status");
            go.transform.SetParent(board.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.1f, board.HalfExtent + 0.03f);
            go.transform.localRotation = Quaternion.identity;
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
                s = "Black (AI) is thinking...";
            else
            {
                string who = pos.SideToMove == Side.White ? "White" : "Black";
                s = aiEnabled ? "Your move (White)" : who + " to move";
            }
            statusText.text = "<b>Breakthrough " + Version + "</b>\n" + s;
        }

        const float ButtonFontSize = 0.17f;
        const float ButtonGap = 0.012f;
        const float ButtonPadding = 0.024f;

        /// <summary>
        /// Four buttons spanning the full board width, outer edges flush with the board corners.
        /// Each width is proportional to its measured label width, so long labels get more room.
        /// </summary>
        void BuildButtons()
        {
            float z = -(board.HalfExtent + 0.045f);
            // Measure with the longest form of the AI label so toggling it never overflows.
            string[] labels = { "New Game", "Undo", "Move Board", "AI: Off" };
            Action[] actions = { NewGame, Undo, BeginPlacing, ToggleAI };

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
            for (int i = 0; i < labels.Length; i++)
            {
                float width = want[i] * scale;
                string text = i == 3 ? (aiEnabled ? "AI: On" : "AI: Off") : labels[i];
                AddButton(text, left + width * 0.5f, width, z, actions[i], out var labelText);
                if (i == 3) aiLabel = labelText;
                left += width + ButtonGap;
            }
        }

        void AddButton(string label, float x, float width, float z, Action action, out TextMeshPro labelText)
        {
            // The root stays at unit scale so the label is not distorted. The cube child is the visual and the collider.
            var root = new GameObject("Button " + label);
            root.transform.SetParent(board.transform, false);
            root.transform.localPosition = new Vector3(x, 0f, z);

            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "Body";
            b.transform.SetParent(root.transform, false);
            b.transform.localPosition = new Vector3(0f, 0.0075f, 0f);
            b.transform.localScale = new Vector3(width, 0.015f, 0.035f);
            var mr = b.GetComponent<MeshRenderer>();
            mr.sharedMaterial = buttonMat;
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
            labelText = tmp;
        }
    }
}
