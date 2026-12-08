using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Eldoria.CameraControl;
using Eldoria.Core;
using Eldoria.Network;
using Eldoria.Rules;
using Eldoria.Terrain;
using Eldoria.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Eldoria.Gameplay
{
    /// <summary>
    /// Player control of one squad's movement (test harness for the movement rules).
    ///   0. Each turn starts with no unit selected: click one of your units (or press Tab) to command it.
    ///   1. Click the ground to move the squad leader (gold marker): inside the blue ring = move (10 m),
    ///      inside the orange ring = sprint (20 m). H = hold position.
    ///   2. Click a soldier to select them, then click the ground to place them within
    ///      the green cohesion ring (5 m of the leader). G = gather everyone out of cohesion automatically.
    ///   3. Enter = end move (only once everyone is within 5 m). Backspace = undo the squad's move.
    ///   N = end your turn: the AI takes its turn (watch it, or Space to skip), then the next turn starts.
    ///   K = (debug) kill the squad leader to test succession.
    /// Camera: WASD / Q E / right-drag / middle-drag / scroll (left mouse is free for orders).
    /// </summary>
    public partial class MovementController : MonoBehaviour
    {
        /// <summary>The unit being commanded; null until the player picks one (each turn starts with none selected).</summary>
        private Unit squad;
        [SerializeField] private Side playerSide = Side.Player;
        [SerializeField] private Camera cam;
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float sprintSpeed = 7f;

        private static readonly Color MoveColor = new Color(0.3f, 0.75f, 1f, 0.9f);
        private static readonly Color SprintColor = new Color(1f, 0.6f, 0.15f, 0.9f);
        private static readonly Color FollowColor = new Color(0.35f, 1f, 0.45f, 0.9f);
        private static readonly Color InvalidColor = new Color(1f, 0.25f, 0.2f, 0.9f);
        private static readonly Color SelectColor = new Color(1f, 0.9f, 0.3f, 1f);

        private UnitMoveActivation activation;
        private Soldier selected;

        private readonly Dictionary<Soldier, Coroutine> walking = new Dictionary<Soldier, Coroutine>();
        private readonly Dictionary<Soldier, Quaternion> startRotations = new Dictionary<Soldier, Quaternion>();

        private RangeRing moveRing, sprintRing, followRing, selectRing, cursorRing, pathLine, weaponRing;

        /// <summary>Weapon range: the unit's primary weapon while placing the leader, the leader's weapon in shoot mode.</summary>
        private static readonly Color WeaponRangeColor = new Color(1f, 0.25f, 0.2f, 0.75f);

        /// <summary>
        /// While moving the leader: where the weapon range ring is drawn (the previewed destination) and its radius
        /// (the leader's primary weapon range). Null when not shown, e.g. the weapon has unlimited range.
        /// </summary>
        public (Vector3 center, float radius)? WeaponRangePreview { get; private set; }
        private readonly List<RangeRing> cohesionRings = new List<RangeRing>();

        private bool hasHover;
        private Vector3 hoverPoint;
        private Soldier hoverSoldier;
        private MoveCheck hoverCheck;
        private (Vector3 point, Soldier mover, MovePhase phase)? lastPreviewKey;

        private string message;
        private float messageUntil;
        private Rect hudRect = new Rect(10, 10, 420, 520);

        // Shooting (steps 3-4: declare shooting, pick an enemy unit; the rest is UnitShooting).
        private bool shootModeOn;
        /// <summary>The unit whose weapon pick this controller set (cleared when it stops aiming).</summary>
        private Unit pickedFor;
        /// <summary>Aiming a volley with the picked weapon. Leaving it clears the pick.</summary>
        private bool shootMode
        {
            get => shootModeOn;
            set
            {
                shootModeOn = value;
                if (!value) ClearPick();
            }
        }
        private bool actionTaken;
        private ShootingResult lastShooting;
        private readonly List<RangeRing> targetRings = new List<RangeRing>();
        private readonly List<RangeRing> tracers = new List<RangeRing>();
        private float tracersUntil;

        // Active abilities: pick one, then click a target soldier/unit.
        private Ability abilityMode;
        private Soldier abilityUser;
        /// <summary>A warp (e.g. Psionic Warp) in progress: the unit chosen, waiting for the spot to move it to.</summary>
        private Unit warpUnit;
        private RangeRing abilityRing;
        // Where the last area attack (e.g. Frag Grenade) went off, shown briefly.
        private RangeRing blastRing;
        private float blastUntil;
        private static readonly Color BlastColor = new Color(1f, 0.45f, 0.1f, 1f);
        private readonly List<string> recentLog = new List<string>();

        // The enemy's turn, played by the AI once the player ends theirs.
        private AITurnController ai;
        private bool aiTurn;
        /// <summary>The AI is taking its turn: the player can only watch (or skip).</summary>
        public bool IsAITurn => aiTurn;

        // Turn timer (optional, set on the main menu): time left in the player's current turn.
        private float turnTimeLeft;
        private bool timerRunning;

        /// <summary>Seconds left in the player's turn, or null if the turn timer is off.</summary>
        public float? TurnTimeLeft => timerRunning ? turnTimeLeft : (float?)null;

        /// <summary>Starts the player's turn timer from the full length (if the turn timer is on).</summary>
        public void ResetTurnTimer()
        {
            timerRunning = TurnTimerSettings.EffectiveEnabled;
            turnTimeLeft = TurnTimerSettings.EffectiveSeconds;
        }

        /// <summary>
        /// The player's time is up: their turn ends as if they'd pressed End turn. A unit half-way through its move
        /// gathers its stragglers into cohesion and finishes; if it can't, its move is undone.
        /// </summary>
        public void TurnTimeUp()
        {
            timerRunning = false;
            shootMode = false;
            abilityMode = null;
            if (activation != null && activation.Phase == MovePhase.MoveFollowers)
            {
                OrderGather();
                if (!activation.Complete()) OrderReset();
            }
            Flash("Time's up! Your turn is over.");
            CombatAudio.PlayError();
            EndTurn();
        }

        public ShootingResult LastShooting => lastShooting;
        /// <summary>The active unit has taken its action this turn (shot, or used an ability).</summary>
        public bool HasTakenAction => actionTaken;

        public UnitMoveActivation Activation => activation;
        public Soldier Selected => selected;

        // Step 1: the player picks which of their units to activate. Each unit acts once per turn.
        private readonly List<Unit> playerUnits = new List<Unit>();
        private readonly HashSet<Unit> actedThisTurn = new HashSet<Unit>();

        /// <summary>The unit currently being commanded (null when none is selected, e.g. at the start of a turn).</summary>
        public Unit ActiveUnit => squad;
        public IReadOnlyList<Unit> PlayerUnits => playerUnits;
        public bool HasActed(Unit unit) => actedThisTurn.Contains(unit);

        // ---- Multiplayer: the other side is another player, whose orders arrive over the network and are replayed here.
        private MultiplayerSession session;
        /// <summary>This battle is against another player over the network.</summary>
        public bool IsMultiplayer => session != null;
        private bool remoteTurn;
        /// <summary>It's the other player's turn: their orders are being replayed, and this player can only watch.</summary>
        public bool IsRemoteTurn => remoteTurn;
        /// <summary>Replaying an order from the other player (don't send it back; no prompts meant for the player).</summary>
        private bool applyingRemote;
        private bool quietFlash;
        private readonly List<Unit> remoteUnits = new List<Unit>();
        private readonly Dictionary<int, Unit> unitsById = new Dictionary<int, Unit>();
        private TacticalCameraController cameraRig;
        /// <summary>The units that can be given orders now: this player's, or on the other player's turn theirs (replayed).</summary>
        private List<Unit> TurnUnits => remoteTurn ? remoteUnits : playerUnits;
        /// <summary>This player tried to give an order on the other player's turn.</summary>
        private bool NotYourTurn => remoteTurn && !applyingRemote;
        /// <summary>The side this game's player commands.</summary>
        public Side LocalSide => playerSide;

        private void Awake()
        {
            // The armies chosen in the army builder replace the ones placed in the scene (before anything looks for units).
            ArmyDeployment.DeploySelected();
        }

        private void Start()
        {
            if (cam == null) cam = Camera.main;
            cameraRig = cam != null ? cam.GetComponentInParent<TacticalCameraController>() : null;
            // Multiplayer: this game's player commands the side the host rolled for them.
            session = MultiplayerSession.Active != null && MultiplayerSession.Active.BattleStarted ? MultiplayerSession.Active : null;
            if (session != null) playerSide = session.LocalSide;
            else TurnTimerSettings.MatchMinutes = null;   // single player: the player's own turn timer option
            CombatAudio.LocalSide = playerSide;   // the your-turn bell rings on this player's turns
            playerUnits.Clear();
            remoteUnits.Clear();
            unitsById.Clear();
            foreach (var u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            {
                if (u.Side == playerSide) playerUnits.Add(u);
                else remoteUnits.Add(u);
                if (u.NetId >= 0) unitsById[u.NetId] = u;
            }
            remoteUnits.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            // The north player looks at the battlefield from their own edge (the view turned half way round).
            if (playerSide == Side.AI && cameraRig != null)
            {
                var p = cameraRig.transform.position;
                cameraRig.SetView(new Vector3(-p.x, p.y, -p.z), cameraRig.Yaw + 180f);
            }
            if (playerUnits.Count == 0)
            {
                Debug.LogError("[Eldoria] MovementController needs at least one player unit.");
                enabled = false;
                return;
            }
            // A stable order for Tab: as listed in the scene hierarchy.
            playerUnits.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));

            moveRing = RangeRing.Create("Ring_Move", transform, 0.12f);
            sprintRing = RangeRing.Create("Ring_Sprint", transform, 0.12f);
            followRing = RangeRing.Create("Ring_Follow", transform, 0.1f);
            selectRing = RangeRing.Create("Ring_Selected", transform, 0.06f);
            cursorRing = RangeRing.Create("Ring_Cursor", transform, 0.06f);
            pathLine = RangeRing.Create("Line_Path", transform, 0.06f);
            weaponRing = RangeRing.Create("Ring_WeaponRange", transform, 0.08f);
            abilityRing = RangeRing.Create("Ring_Ability", transform, 0.1f);
            blastRing = RangeRing.Create("Ring_Blast", transform, 0.15f);

            if (BattlefieldNavigation.Measurer != null) RangeRing.SurfaceHeight = TerrainMeasurer.SurfaceHeight;

            foreach (var u in playerUnits) u.LeaderChanged += OnLeaderChanged;
            Victory.BattleEnded += OnBattleEnded;
            KeywordTriggers.Exploded += OnExploded;
            KeywordTriggers.DeathTriggerLogged += AddLog;
            ai = GetComponent<AITurnController>();
            if (ai == null) ai = gameObject.AddComponent<AITurnController>();

            Turns.ResetCounter();
            AI.AIBrain.ResetAll();   // a fresh AI plan for each battle
            // A battle from the menu (or a lobby) starts with deployment; the first turn starts once both sides are deployed.
            if (ShouldDeploy()) BeginDeployment();
            else NextTurn();
        }

        private void OnDestroy()
        {
            foreach (var u in playerUnits)
                if (u != null) u.LeaderChanged -= OnLeaderChanged;
            Victory.BattleEnded -= OnBattleEnded;
            KeywordTriggers.Exploded -= OnExploded;
            KeywordTriggers.DeathTriggerLogged -= AddLog;
        }

        // ------------------------------------------------------------------ End of the battle

        /// <summary>The battle has been decided (a side has no soldiers left): no more orders.</summary>
        public bool BattleOver => Victory.IsOver;

        /// <summary>
        /// Seconds after a victor is declared before the game goes back to the main menu by itself (the banner counts down;
        /// Restart or Main menu go sooner). 0 or less: stay on the battlefield.
        /// </summary>
        public static float ReturnToMenuAfter = 10f;
        /// <summary>When the battle ended (unscaled time; -1 while it's going on).</summary>
        private float battleEndedAt = -1f;

        /// <summary>Seconds left before going back to the main menu (null if the battle is going on or it won't).</summary>
        public float? SecondsUntilMenu => battleEndedAt >= 0f && ReturnToMenuAfter > 0f
            ? Mathf.Max(0f, ReturnToMenuAfter - (Time.unscaledTime - battleEndedAt)) : (float?)null;

        private void OnBattleEnded(BattleOutcome outcome)
        {
            // Raised in the middle of the killing volley or blast: just stop aiming and hide the move rings here;
            // Update and the public orders refuse anything further once the battle is over.
            shootMode = false;
            abilityMode = null;
            battleEndedAt = Time.unscaledTime;
            HideMoveVisuals();
            if (deploying) EndDeploymentState();   // conceded during deployment: show everyone
        }

        /// <summary>Starts the battle again from the beginning (reloads the map).</summary>
        public void Restart()
        {
            if (IsMultiplayer) return;   // both players would have to agree: go back to the menu instead
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
        }

        private void DrawBattleOverBanner()
        {
            var outcome = Victory.Outcome;
            // Victory and defeat are this player's: the side that won (south = Side.Player) against the side they command.
            Side? winner = outcome == BattleOutcome.PlayerWins ? Side.Player : outcome == BattleOutcome.AIWins ? Side.AI : (Side?)null;
            bool won = winner == playerSide, lost = winner != null && winner != playerSide;
            var colour = won ? new Color(1f, 0.85f, 0.3f) : lost ? new Color(1f, 0.35f, 0.3f) : new Color(0.85f, 0.85f, 0.85f);
            string title = won ? "VICTORY" : lost ? "DEFEAT" : "DRAW";
            var shownOutcome = won ? BattleOutcome.PlayerWins : lost ? BattleOutcome.AIWins : outcome;

            var box = new Rect(Screen.width / 2f - 260f, Screen.height / 2f - 110f, 520f, 228f);
            GUI.Box(box, GUIContent.none);
            GUI.Box(box, GUIContent.none); // darker backing
            var big = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = colour;
            var small = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Label(new Rect(box.x, box.y + 20f, box.width, 70f), title, big);
            GUI.Label(new Rect(box.x + 20f, box.y + 95f, box.width - 40f, 50f), Victory.Describe(shownOutcome), small);
            if (SecondsUntilMenu is float left)
            {
                var note = new GUIStyle(small) { fontSize = 13 };
                GUI.Label(new Rect(box.x + 20f, box.y + 196f, box.width - 40f, 22f), $"Returning to the main menu in {Mathf.CeilToInt(left)} s", note);
            }
            if (IsMultiplayer)
            {
                if (GUI.Button(new Rect(box.x + box.width / 2f - 90f, box.y + 155f, 180f, 40f), "Main menu")) MainMenu.BackToMenu();
                return;
            }
            if (GUI.Button(new Rect(box.x + box.width / 2f - 190f, box.y + 155f, 180f, 40f), "Restart (R)")) Restart();
            if (GUI.Button(new Rect(box.x + box.width / 2f + 10f, box.y + 155f, 180f, 40f), "Main menu")) MainMenu.BackToMenu();
        }

        /// <summary>Multiplayer: the other player left or the connection dropped before the battle was decided.</summary>
        private void DrawDisconnectedBanner()
        {
            var box = new Rect(Screen.width / 2f - 260f, Screen.height / 2f - 100f, 520f, 200f);
            GUI.Box(box, GUIContent.none);
            GUI.Box(box, GUIContent.none);
            var big = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Label(new Rect(box.x, box.y + 15f, box.width, 50f), "OPPONENT DISCONNECTED", big);
            GUI.Label(new Rect(box.x + 20f, box.y + 70f, box.width - 40f, 60f), session.Error ?? "The connection to the other player was lost.", small);
            if (GUI.Button(new Rect(box.x + box.width / 2f - 90f, box.y + 140f, 180f, 40f), "Main menu")) MainMenu.BackToMenu();
        }

        /// <summary>
        /// Step 1: make <paramref name="unit"/> the unit being commanded. Allowed before the current unit has started
        /// moving, or once it has finished. A unit that has already acted this turn can't be picked again.
        /// </summary>
        public bool SelectUnit(Unit unit)
        {
            if (Victory.IsOver || deploying || aiTurn || NotYourTurn) return false;
            if (unit == null || unit == squad || !TurnUnits.Contains(unit) || unit.IsDestroyed) return false;
            if (unit.IsEmbarked)
            {
                Flash($"{unit.DisplayName} is aboard {unit.Carrier.DisplayName}: use the transport's Disembark to get it out.");
                return false;
            }
            if (actedThisTurn.Contains(unit))
            {
                Flash($"{unit.DisplayName} has already acted this turn.");
                return false;
            }
            if (activation != null && activation.Phase == MovePhase.MoveFollowers)
            {
                Flash("Finish this unit's move first.");
                return false;
            }
            if (squad != null && activation != null && activation.Phase == MovePhase.Complete) actedThisTurn.Add(squad);

            squad = unit;
            actionTaken = false;
            shootMode = false;
            abilityMode = null;
            StartActivation();
            Flash($"Commanding {unit.DisplayName}.");
            if (applyingRemote && cameraRig != null && unit.Leader != null) cameraRig.FocusOn(unit.Leader.Position);
            if (!silentSelect) Broadcast(OrderKinds.Select, unit);
            return true;
        }

        /// <summary>Selects the next of the player's units that hasn't acted yet this turn.</summary>
        public bool SelectNextUnit()
        {
            var units = TurnUnits;
            if (NotYourTurn || units.Count == 0) return false;
            int start = units.IndexOf(squad); // -1 when none is selected: start from the first unit
            for (int i = 1; i <= units.Count; i++)
            {
                var u = units[(start + i + units.Count) % units.Count];
                if (u != squad && !actedThisTurn.Contains(u) && !u.IsDestroyed && !u.IsEmbarked) return SelectUnit(u);
            }
            Flash("No other unit can act this turn.");
            return false;
        }

        /// <summary>
        /// Leaves movement selection (Esc): the selected unit is deselected, as long as its leader hasn't moved yet and
        /// it hasn't taken its action. It hasn't acted, so it can be selected again later this turn. Returns false otherwise.
        /// </summary>
        public bool CancelSelection()
        {
            if (aiTurn || NotYourTurn || activation == null || actionTaken) return false;
            if (activation.Phase != MovePhase.MoveLeader || activation.LeaderMove != MoveKind.None) return false;
            if (squad.DisembarkingFrom != null)
            {
                Flash($"{squad.DisplayName} has just got out of {squad.DisembarkingFrom.DisplayName}: move it out first.");
                return false;
            }
            string name = squad.DisplayName;
            shootMode = false;
            abilityMode = null;
            Deselect();
            Flash($"{name} deselected. Click one of your units (or press Tab) to command it.");
            Broadcast(OrderKinds.Cancel);
            return true;
        }

        private bool CanSwitchUnit =>
            activation == null || activation.Phase == MovePhase.Complete
            || (activation.Phase == MovePhase.MoveLeader && activation.LeaderMove == MoveKind.None);

        // ------------------------------------------------------------------ Orders (public so AI/tests can drive them)

        private bool confirmingEndTurn;

        /// <summary>The player pressed End turn while some of their units can still move: they're asked to confirm.</summary>
        public bool ConfirmingEndTurn => confirmingEndTurn;

        /// <summary>
        /// This player's units that haven't moved yet this turn: not destroyed, not done, and not the selected unit
        /// once it has finished its move.
        /// </summary>
        public List<Unit> UnitsThatCanStillMove() =>
            TurnUnits.Where(u => u != null && !u.IsDestroyed && !u.IsEmbarked && !actedThisTurn.Contains(u)
                                 && !(u == squad && activation != null && activation.Phase == MovePhase.Complete)).ToList();

        /// <summary>
        /// The End turn button (and N): if any of the player's units can still move, asks them to confirm first;
        /// otherwise ends the turn. (<see cref="EndTurn"/> itself never asks: the turn timer, the AI and the other
        /// player's replayed orders use it.)
        /// </summary>
        public void RequestEndTurn()
        {
            if (Victory.IsOver || deploying || aiTurn || NotYourTurn) return;
            if ((activation == null || activation.Phase != MovePhase.MoveFollowers) && UnitsThatCanStillMove().Count > 0)
            {
                shootMode = false;
                abilityMode = null;
                confirmingEndTurn = true;
                return;
            }
            EndTurn();
        }

        /// <summary>The player chose to keep playing instead of ending their turn.</summary>
        public void CancelEndTurn() => confirmingEndTurn = false;

        private bool confirmingConcede;

        /// <summary>The "Concede the battle?" box is open.</summary>
        public bool ConfirmingConcede => confirmingConcede;

        /// <summary>
        /// The HUD's Concede button (no hotkey): asks first. Available whenever the battle is going on, on either side's
        /// turn (not once it's decided, or after the other player has disconnected).
        /// </summary>
        public void RequestConcede()
        {
            if (Victory.IsOver || (IsMultiplayer && session.Lost)) return;
            confirmingEndTurn = false;
            confirmingConcede = true;
        }

        /// <summary>The player chose to keep playing instead of conceding.</summary>
        public void CancelConcede() => confirmingConcede = false;

        /// <summary>
        /// The player concedes: the other side wins at once. In multiplayer the other player is told (and sees Victory).
        /// </summary>
        public void Concede()
        {
            confirmingConcede = false;
            if (Victory.IsOver || (IsMultiplayer && session.Lost)) return;
            shootMode = false;
            abilityMode = null;
            timerRunning = false;
            Victory.Concede(playerSide);
            Broadcast(OrderKinds.Concede);
        }

        /// <summary>
        /// The player ends their turn: the AI takes its turn (watchable, unit by unit, unless <paramref name="instant"/>),
        /// then the next turn starts. Not while a unit is half-way through its move.
        /// </summary>
        public void EndTurn(bool instant = false)
        {
            confirmingEndTurn = false;
            if (Victory.IsOver || deploying || aiTurn || NotYourTurn) return;
            if (activation != null && activation.Phase == MovePhase.MoveFollowers)
            {
                Flash("Finish this unit's move first.");
                return;
            }
            shootMode = false;
            abilityMode = null;
            ReembarkIfStillInside();
            Deselect();
            if (IsMultiplayer)
            {
                // South (Side.Player) has finished: north takes its part of the turn. North has finished: next turn.
                if (Turns.ActiveSide == Side.Player) StartSideTurn(Side.AI);
                else NextTurn();
                Broadcast(OrderKinds.EndTurn);
                return;
            }
            aiTurn = true;
            recentLog.Clear();
            var enemySide = playerSide == Side.Player ? Side.AI : Side.Player;
            StartCoroutine(ai.Run(this, enemySide, instant, () =>
            {
                aiTurn = false;
                if (!Victory.IsOver) NextTurn();
            }));
        }

        /// <summary>Starts the next turn straight away (the turn counter goes up; keywords that wear off now are removed).</summary>
        public void NextTurn()
        {
            if (Victory.IsOver) return;
            Turns.StartNextTurn(); // removes keywords that wear off now, e.g. "Moved"
            BeginSidePart(Side.Player);
        }

        /// <summary>Multiplayer: <paramref name="side"/> takes its part of the current turn.</summary>
        private void StartSideTurn(Side side)
        {
            Turns.StartSideTurn(side);
            BeginSidePart(side);
        }

        /// <summary>A side's part of the turn begins: this player's (timer starts, pick a unit) or the other player's (watch).</summary>
        private void BeginSidePart(Side side)
        {
            remoteTurn = IsMultiplayer && side != playerSide;
            if (remoteTurn) timerRunning = false;
            else ResetTurnTimer();      // the player's turn starts now
            actionTaken = false;
            shootMode = false;
            abilityMode = null;
            actedThisTurn.Clear();
            Deselect();
            if (remoteTurn) recentLog.Clear();
            ForceFlash(remoteTurn ? $"Round {Turns.Round}: your opponent's turn." : IsMultiplayer
                ? $"Round {Turns.Round}: your turn! Click one of your units (or press Tab) to command it."
                : $"Round {Turns.Round}: click one of your units (or press Tab) to command it.");
        }

        /// <summary>No unit is being commanded (the state at the start of every turn).</summary>
        private void Deselect()
        {
            StopAllWalking();
            squad = null;
            activation = null;
            selected = null;
            HideMoveVisuals();
        }

        private void HideMoveVisuals()
        {
            foreach (var r in new[] { moveRing, sprintRing, followRing, selectRing, cursorRing, pathLine, abilityRing, weaponRing }.Concat(cohesionRings))
                if (r != null) r.Hide();
            WeaponRangePreview = null;
        }

        /// <summary>True (and tells the player) if no unit is selected to give orders to.</summary>
        private bool NoActiveUnit()
        {
            if (activation != null) return false;
            Flash("Select one of your units first (click it or press Tab).");
            return true;
        }

        /// <summary>Begins a fresh move for the squad, led by whoever holds command right now.</summary>
        private void StartActivation()
        {
            StopAllWalking();
            if (squad == null || squad.IsDestroyed || squad.Leader == null)
            {
                string name = squad != null ? squad.DisplayName : "The unit";
                Deselect();
                Flash($"{name} has been wiped out.");
                return;
            }
            activation = new UnitMoveActivation(squad, FindObjectsByType<Soldier>(FindObjectsSortMode.None),
                BattlefieldNavigation.Measurer);
            lastPreviewKey = null;
            startRotations.Clear();
            foreach (var m in squad.LivingSoldiers) startRotations[m] = m.transform.rotation;
            selected = activation.Leader;
        }

        /// <summary>Debug: kills the current squad leader to test succession. Only before or after the squad moves.</summary>
        public bool DebugKillLeader()
        {
            if (IsMultiplayer || NoActiveUnit()) return false;
            if (activation.Phase == MovePhase.MoveFollowers)
            {
                Flash("Finish or undo the move before killing the leader.");
                return false;
            }
            bool wasWaitingToMove = activation.Phase == MovePhase.MoveLeader;
            squad.Leader.Kill(); // raises LeaderChanged
            if (wasWaitingToMove) StartActivation();
            return true;
        }

        private void OnLeaderChanged(Soldier fallen, Rules.SuccessionResult result)
        {
            if (result.NewLeader == null) Flash($"{fallen.name} is down. No one is left to lead.");
            else Flash($"{fallen.name} is down. {result.NewLeader.name} takes command" +
                       (result.WasTie ? $" (closest of {result.TiedCandidates} tied soldiers, decided by roll)." : "."));
        }

        public bool OrderLeaderMove(Vector3 destination)
        {
            if (NotYourTurn || NoActiveUnit()) return false;
            if (!activation.TryMoveLeader(destination, out var check))
            {
                Flash(check.Reason);
                return false;
            }
            WalkTo(activation.Leader, check.Path, check.Kind == MoveKind.Sprint);
            selected = NextOutOfCohesion();
            string who = activation.Leader.name;
            Flash(check.Kind == MoveKind.Sprint ? $"{who} sprints {check.Distance:0.0} m." : $"{who} moves {check.Distance:0.0} m.");
            Broadcast(OrderKinds.LeaderMove, point: destination);
            return true;
        }

        public bool OrderHold()
        {
            if (NotYourTurn || NoActiveUnit()) return false;
            if (squad.DisembarkingFrom != null)
            {
                Flash($"{squad.DisplayName} is inside {squad.DisembarkingFrom.DisplayName}: move its leader out.");
                CombatAudio.PlayError();
                return false;
            }
            if (!activation.HoldLeader()) return false;
            selected = NextOutOfCohesion();
            Flash($"{activation.Leader.name} holds position.");
            Broadcast(OrderKinds.Hold);
            return true;
        }

        public bool Select(Soldier soldier)
        {
            if (activation == null || activation.Phase != MovePhase.MoveFollowers || !activation.IsFollower(soldier)) return false;
            selected = soldier;
            return true;
        }

        public bool OrderSelectedMove(Vector3 destination)
        {
            if (NotYourTurn || activation == null || selected == null || selected == activation.Leader) return false;
            if (!activation.TryMoveFollower(selected, destination, out var check))
            {
                Flash(check.Reason);
                return false;
            }
            var mover = selected;
            WalkTo(selected, check.Path, false);
            selected = NextOutOfCohesion();
            Broadcast(OrderKinds.FollowerMove, soldier: mover, point: destination);
            return true;
        }

        public void OrderGather()
        {
            if (NotYourTurn || activation == null || activation.Phase != MovePhase.MoveFollowers) return;
            var moved = activation.GatherIntoCohesion();
            foreach (var m in moved) WalkTo(m, activation.PathOf(m), false);
            int left = activation.OutOfCohesion().Count;
            Flash(left == 0 ? $"Gathered {moved.Count} soldier(s)." : $"Gathered {moved.Count}; {left} could not find room.");
            selected = NextOutOfCohesion();
            Broadcast(OrderKinds.Gather);
        }

        public bool OrderEndMove()
        {
            if (NotYourTurn || activation == null) return false;
            if (!activation.Complete())
            {
                if (activation.Phase == MovePhase.MoveFollowers)
                    Flash($"{activation.OutOfCohesion().Count} soldier(s) still out of cohesion.");
                return false;
            }
            selected = null;
            squad.DisembarkingFrom = null;   // out of the transport
            Flash("Move complete.");
            Broadcast(OrderKinds.EndMove);
            return true;
        }

        public void OrderReset()
        {
            if (NotYourTurn || activation == null || activation.Phase == MovePhase.Complete) return;
            StopAllWalking();
            activation.Reset();
            foreach (var m in squad.LivingSoldiers)
            {
                m.transform.position = activation.PositionOf(m);
                if (startRotations.TryGetValue(m, out var rot)) m.transform.rotation = rot;
            }
            selected = activation.Leader;
            Flash("Move undone.");
            Broadcast(OrderKinds.Reset);
        }

        private Soldier NextOutOfCohesion()
        {
            var leaderPos = activation.LeaderPosition;
            return activation.OutOfCohesion()
                .OrderBy(m => Measure.Horizontal(activation.PositionOf(m), leaderPos))
                .FirstOrDefault();
        }

        // ------------------------------------------------------------------ Input

        private void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            // Multiplayer: replay the other player's orders as they arrive.
            if (IsMultiplayer) PumpRemoteOrders();

            if (Victory.IsOver)
            {
                // The battle is decided: the only order left is to play again. After a short wait, back to the main menu.
                if (GameInput.Restart) Restart();
                if (battleEndedAt < 0f) battleEndedAt = Time.unscaledTime;   // decided before this controller heard of it
                if (SecondsUntilMenu is float left && left <= 0f) { battleEndedAt = -1f; MainMenu.BackToMenu(); }
                UpdateTimedVisuals();
                return;
            }

            if (IsMultiplayer && session.Lost) { timerRunning = false; return; }

            if (confirmingConcede)
            {
                // Asked whether to concede: only the box's buttons work until it's answered (no hotkeys).
                UpdateTimedVisuals();
                return;
            }

            if (deploying)
            {
                // Before the battle: place this player's units in their deployment zone.
                UpdateDeployment(mouse, kb);
                UpdateTimedVisuals();
                return;
            }

            if (remoteTurn)
            {
                // The other player's turn: watch their orders play out.
                UpdateTimedVisuals();
                return;
            }

            if (aiTurn)
            {
                // Watching the AI: Space (or Start) skips to the end of its turn.
                if (GameInput.SkipAITurn) ai.Skip();
                UpdateTimedVisuals();
                return;
            }

            // The turn timer only runs during the player's turn.
            if (timerRunning)
            {
                turnTimeLeft -= Time.deltaTime;
                if (turnTimeLeft <= 0f)
                {
                    turnTimeLeft = 0f;
                    TurnTimeUp();
                    return;
                }
            }

            if (confirmingEndTurn)
            {
                // Asked whether to end the turn: N or Enter (Start or D-pad right) ends it, Esc (B) goes back; nothing else until then.
                if (GameInput.ConfirmEndTurn) EndTurn();
                else if (GameInput.Cancel) CancelEndTurn();
                UpdateTimedVisuals();
                return;
            }

            UpdateHover(mouse);

            if (activation == null)
            {
                // No unit selected (start of a turn): pick one with Tab or by clicking it.
                UpdateTimedVisuals();
                if (GameInput.NextUnit) SelectNextUnit();
                if (GameInput.EndTurn) RequestEndTurn();
                if (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverHud(mouse))
                {
                    if (hoverSoldier != null && playerUnits.Contains(hoverSoldier.Unit)) SelectUnit(hoverSoldier.Unit);
                    else Flash("Click one of your units (or press Tab) to command it.");
                }
                return;
            }

            {
                // Keyboard or gamepad (see GameInput).
                bool cancel = GameInput.Cancel;
                if (GameInput.Hold) OrderHold();
                if (GameInput.Gather) OrderGather();
                if (GameInput.EndMove) OrderEndMove();
                if (GameInput.ResetMove) OrderReset();
                if (GameInput.EndTurn && activation != null && activation.Phase == MovePhase.Complete) RequestEndTurn();
                if (cancel && activation != null && activation.Phase == MovePhase.MoveFollowers) selected = null;
                if (kb != null && kb.kKey.wasPressedThisFrame) DebugKillLeader();
                if (GameInput.ShootMode) ToggleShootMode();
                int weaponKey = GameInput.WeaponKey;
                if (weaponKey >= 0 && squad != null)
                {
                    var carried = squad.CarriedWeapons;
                    if (weaponKey < carried.Count) PickWeapon(carried[weaponKey]);
                }
                if (GameInput.NextUnit && CanSwitchUnit) SelectNextUnit();
                if (cancel)
                {
                    // Esc (B) backs out one step: stop aiming first; otherwise leave the unit if it hasn't moved yet.
                    if (shootMode || abilityMode != null) { shootMode = false; abilityMode = null; warpUnit = null; }
                    else CancelSelection();
                }
                if (activation == null) return;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverHud(mouse))
                HandleClick();

            UpdateVisuals();
        }

        private void HandleClick()
        {
            if (abilityMode != null)
            {
                if (abilityMode.IsWarp)
                {
                    if (warpUnit != null && !warpUnit.IsDestroyed)
                    {
                        if (hasHover) UseAbility(abilityMode, abilityUser, null, warpUnit, hoverPoint);
                        return;
                    }
                    if (hoverSoldier == null || hoverSoldier.Unit == null) { Flash($"Click a unit for {abilityMode.displayName} (Esc to cancel)."); return; }
                    string why = ActiveAbilities.WhyCannotUse(abilityUser, abilityMode, targetUnit: hoverSoldier.Unit);
                    if (why != null && why != ActiveAbilities.WarpChooseSpot) { Flash(why); CombatAudio.PlayError(); return; }
                    warpUnit = hoverSoldier.Unit;
                    Flash($"Now click where to move {warpUnit.DisplayName} (Esc to cancel).");
                    return;
                }
                if (abilityMode.targets == AbilityTarget.Point)
                {
                    if (hasHover) UseAbility(abilityMode, abilityUser, null, null, hoverPoint);
                    return;
                }
                if (hoverSoldier == null) { Flash($"Click a {(abilityMode.targets == AbilityTarget.Unit ? "unit" : "soldier")} for {abilityMode.displayName} (Esc to cancel)."); return; }
                UseAbility(abilityMode, abilityUser, hoverSoldier, hoverSoldier.Unit);
                return;
            }

            if (shootMode)
            {
                if (hoverSoldier != null && hoverSoldier.Unit != null && hoverSoldier.Unit.Side != squad.Side)
                    OrderShoot(hoverSoldier.Unit, hoverSoldier);   // the clicked soldier: Sniper Precision soldiers target them
                else Flash("Click an enemy soldier to shoot at their unit (Esc to cancel).");
                return;
            }

            // Step 1: clicking one of your other units switches to it (before moving, or after finishing).
            if (hoverSoldier != null && hoverSoldier.Unit != null && hoverSoldier.Unit != squad
                && playerUnits.Contains(hoverSoldier.Unit) && CanSwitchUnit)
            {
                SelectUnit(hoverSoldier.Unit);
                return;
            }

            switch (activation.Phase)
            {
                case MovePhase.MoveLeader:
                    if (hasHover) OrderLeaderMove(hoverPoint);
                    break;

                case MovePhase.MoveFollowers:
                    if (hoverSoldier != null && activation.IsFollower(hoverSoldier)) Select(hoverSoldier);
                    else if (hoverSoldier != null && hoverSoldier == activation.Leader) Flash("The squad leader has already moved this turn.");
                    else if (selected != null && hasHover) OrderSelectedMove(hoverPoint);
                    break;
            }
        }

        private void UpdateHover(Mouse mouse)
        {
            hasHover = false;
            hoverSoldier = null;
            if (mouse == null || cam == null || PointerOverHud(mouse)) return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out var hit, 500f, TerrainLayers.SoldierMask))
                hoverSoldier = hit.collider.GetComponentInParent<Soldier>();

            if (Physics.Raycast(ray, out var ground, 500f, TerrainLayers.TerrainMask, QueryTriggerInteraction.Ignore))
            {
                hasHover = true;
                hoverPoint = ground.point;
            }
            else if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter))
            {
                hasHover = true;
                hoverPoint = ray.GetPoint(enter);
            }
        }

        private bool PointerOverHud(Mouse mouse)
        {
            Vector2 p = mouse.position.ReadValue();
            p.y = Screen.height - p.y;
            return hudRect.Contains(p);
        }

        // ------------------------------------------------------------------ Visuals

        /// <summary>Shows the cursor preview at a world point (called every frame from mouse input).</summary>
        public void PreviewAt(Vector3 point)
        {
            hasHover = true;
            hoverPoint = point;
            hoverSoldier = null;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (Time.time > tracersUntil) foreach (var t in tracers) t.Hide();
            if (Time.time > blastUntil) blastRing.Hide();
            UpdateTargetRings();
            if (abilityMode != null || shootMode) HideWeaponPreview();
            if (abilityMode != null && abilityUser != null)
            {
                foreach (var r in new[] { moveRing, sprintRing, followRing, cursorRing, pathLine }.Concat(cohesionRings)) r.Hide();
                // (Embark is measured from the transport's hull, so its ring is that much wider.)
                float ringRadius = abilityMode.range + (abilityMode.transport == TransportAction.Embark ? abilityUser.Radius : 0f);
                if (abilityMode.unlimitedRange) abilityRing.Hide();   // anywhere on the battlefield
                else abilityRing.ShowCircle(abilityUser.Position, ringRadius, FollowColor);
                // Aiming at the ground: preview the blast area under the cursor (red if out of range).
                if (abilityMode.IsWarp && warpUnit != null && hasHover)
                {
                    bool ok = ActiveAbilities.WhyCannotUse(abilityUser, abilityMode, targetUnit: warpUnit, targetPoint: hoverPoint) == null;
                    cursorRing.ShowCircle(hoverPoint, 1f, ok ? FollowColor : InvalidColor);
                }
                else if (abilityMode.targets == AbilityTarget.Point && hasHover)
                {
                    bool ok = ActiveAbilities.WhyCannotUse(abilityUser, abilityMode, targetPoint: hoverPoint) == null;
                    cursorRing.ShowCircle(hoverPoint, abilityMode.areaRadius, ok ? BlastColor : InvalidColor);
                }
                return;
            }
            abilityRing.Hide();
            if (shootMode)
            {
                foreach (var r in new[] { moveRing, sprintRing, followRing, cursorRing, pathLine }.Concat(cohesionRings)) r.Hide();
                // The picked weapon's range, from the leader if they carry it, else its first carrier (each soldier measures
                // from where they stand).
                var ringSoldier = activation.Leader != null && activation.Leader.WeaponFor(null) != null ? activation.Leader
                    : squad.LivingSoldiers.FirstOrDefault(x => x.WeaponFor(null) != null);
                var ringWeapon = ringSoldier != null ? ringSoldier.WeaponFor(null) : null;
                if (ringWeapon != null && ringWeapon.HasRangeLimit)
                    abilityRing.ShowCircle(ringSoldier.Position, ringWeapon.Range, WeaponRangeColor);
                else abilityRing.Hide();
                return;
            }

            var phase = activation.Phase;
            var leader = activation.Leader;

            // Range rings.
            if (phase == MovePhase.MoveLeader)
            {
                moveRing.ShowCircle(activation.LeaderStart, leader.Move, MoveColor);
                if (leader.CanSprint) sprintRing.ShowCircle(activation.LeaderStart, leader.Sprint, SprintColor);
                else sprintRing.Hide();   // Mechanical: no sprinting
                followRing.Hide();
            }
            else
            {
                moveRing.Hide();
                sprintRing.Hide();
                if (phase == MovePhase.MoveFollowers) followRing.ShowCircle(activation.LeaderPosition, MovementRules.CohesionRangeFor(activation.Unit), FollowColor);
                else followRing.Hide();
            }

            // OutOfCohesion.
            var outside = activation.OutOfCohesion();
            while (cohesionRings.Count < outside.Count)
                cohesionRings.Add(RangeRing.Create("Ring_OutOfCohesion", transform, 0.05f));
            for (int i = 0; i < cohesionRings.Count; i++)
            {
                if (i < outside.Count) cohesionRings[i].ShowCircle(outside[i].Position, outside[i].Radius + 0.25f, InvalidColor);
                else cohesionRings[i].Hide();
            }

            // Selection.
            if (selected != null && phase != MovePhase.Complete)
                selectRing.ShowCircle(selected.Position, selected.Radius + 0.15f, SelectColor);
            else selectRing.Hide();

            // Cursor preview.
            Soldier mover = phase == MovePhase.MoveLeader ? leader
                : phase == MovePhase.MoveFollowers ? selected : null;
            bool pointingAtSoldier = hoverSoldier != null && phase == MovePhase.MoveFollowers;
            if (mover != null && hasHover && !pointingAtSoldier)
            {
                // Route finding is cheap but not free: only re-check when the cursor or mover changes.
                if (lastPreviewKey == null || Vector3.Distance(lastPreviewKey.Value.point, hoverPoint) > 0.02f
                    || lastPreviewKey.Value.mover != mover || lastPreviewKey.Value.phase != phase)
                {
                    hoverCheck = phase == MovePhase.MoveLeader
                        ? activation.CheckLeaderMove(hoverPoint)
                        : activation.CheckFollowerMove(mover, hoverPoint);
                    lastPreviewKey = (hoverPoint, mover, phase);
                }
                Color c = !hoverCheck.Ok ? InvalidColor
                    : hoverCheck.Kind == MoveKind.Sprint ? SprintColor
                    : phase == MovePhase.MoveLeader ? MoveColor : FollowColor;
                Vector3 from = phase == MovePhase.MoveLeader ? activation.LeaderStart : activation.PositionOf(mover);
                cursorRing.ShowCircle(hoverCheck.Ok ? hoverCheck.Destination : hoverPoint, mover.Radius, c);
                if (hoverCheck.Path != null && hoverCheck.Path.Points.Count > 1) pathLine.ShowPath(hoverCheck.Path.Points, c);
                else pathLine.ShowLine(from, hoverPoint, c);

                // Placing the leader: preview the unit's primary weapon range from where the leader would end up.
                var primary = phase == MovePhase.MoveLeader && hoverCheck.Ok ? leader.PrimaryWeapon : null;
                if (primary != null && primary.HasRangeLimit)
                {
                    weaponRing.ShowCircle(hoverCheck.Destination, primary.Range, WeaponRangeColor);
                    WeaponRangePreview = (hoverCheck.Destination, primary.Range);
                }
                else HideWeaponPreview();
            }
            else
            {
                hoverCheck = default;
                lastPreviewKey = null;
                cursorRing.Hide();
                pathLine.Hide();
                HideWeaponPreview();
            }
        }

        private void HideWeaponPreview()
        {
            weaponRing.Hide();
            WeaponRangePreview = null;
        }

        // ------------------------------------------------------------------ Walking

        private void WalkTo(Soldier m, MovePath path, bool fast)
        {
            if (path == null || path.Points.Count == 0) return;
            if (walking.TryGetValue(m, out var running) && running != null) StopCoroutine(running);
            walkTargets[m] = path.Points[path.Points.Count - 1];
            m.WalkingTo = walkTargets[m];
            m.Animation.SetMoving(true, fast);
            walking[m] = StartCoroutine(WalkRoutine(m, path.Points, fast ? sprintSpeed : walkSpeed));
        }

        /// <summary>Where each walking soldier is headed (they're placed there if their walk is cut short).</summary>
        private readonly Dictionary<Soldier, Vector3> walkTargets = new Dictionary<Soldier, Vector3>();

        /// <summary>Walks the soldier along the route, over hills and onto objects.</summary>
        private IEnumerator WalkRoutine(Soldier m, List<Vector3> points, float speed)
        {
            Transform t = m.transform;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 target = points[i];
                Vector3 flatDir = target - t.position;
                flatDir.y = 0f;
                if (flatDir.sqrMagnitude > 0.0025f) t.rotation = Quaternion.LookRotation(flatDir);

                while ((t.position - target).sqrMagnitude > 0.0001f)
                {
                    t.position = Vector3.MoveTowards(t.position, target, speed * Time.deltaTime);
                    yield return null;
                }
                t.position = target;   // exactly on the spot, not "close enough"
            }
            walking.Remove(m);
            walkTargets.Remove(m);
            m.WalkingTo = null;
            m.Animation.SetMoving(false);
        }

        /// <summary>Stops every walk animation, placing each soldier at the spot their move ends (where the rules have them).</summary>
        private void StopAllWalking()
        {
            foreach (var c in walking.Values)
                if (c != null) StopCoroutine(c);
            walking.Clear();
            foreach (var kv in walkTargets)
                if (kv.Key != null)
                {
                    kv.Key.transform.position = kv.Value;
                    kv.Key.WalkingTo = null;
                    kv.Key.Animation.SetMoving(false);
                }
            walkTargets.Clear();
        }

        // ------------------------------------------------------------------ Showing the AI's turn

        /// <summary>Walks a soldier along a route (sprinting soldiers go faster).</summary>
        public void WalkAlong(Soldier soldier, MovePath path, bool sprint) => WalkTo(soldier, path, sprint);

        /// <summary>Any soldier still walking to their spot.</summary>
        public bool AnyoneWalking => walking.Count > 0;

        public void StopWalkingNow() => StopAllWalking();

        /// <summary>Adds a line to the on-screen log.</summary>
        public void AddLog(string line) => recentLog.Add(line);

        /// <summary>Shows a volley someone else (the AI) fired: tracers, log and summary.</summary>
        public void PresentShooting(Unit attackers, Unit target, ShootingResult r)
        {
            recentLog.Add($"{attackers.DisplayName} shoots at {target.DisplayName}: {r.Hits}/{r.ShotsTaken} hits, {r.TotalDamage} damage, {r.Kills} down.");
            ShowTracers(r);
        }

        /// <summary>Shows an ability someone else (the AI) used: blast ring for area attacks, and the log.</summary>
        public void PresentAbility(Unit unit, Soldier user, Ability ability, AbilityResult r)
        {
            if (!r.Used)
            {
                recentLog.Add($"{unit.DisplayName} couldn't use {ability.displayName}: {r.Reason}.");
                return;
            }
            recentLog.Add($"{unit.DisplayName}: {user.name} uses {ability.displayName}.");
            recentLog.AddRange(r.Log);
            AnimateAbility(user, ability, r);
            if (r.Point.HasValue && ability.IsAreaAttack)
            {
                blastRing.ShowCircle(r.Point.Value, ability.areaRadius, BlastColor);
                blastUntil = Time.time + 2f;
            }
            if (ability.IsAimedAttack && r.Target != null && r.Attacks.Count > 0)
            {
                // A tracer from the user to the target, like a shot.
                var last = r.Attacks[r.Attacks.Count - 1];
                if (tracers.Count == 0) tracers.Add(RangeRing.Create("Tracer", transform, 0.05f));
                Color c = last.Crit ? new Color(1f, 0.5f, 0.1f) : last.Hit ? new Color(1f, 0.95f, 0.4f) : new Color(0.6f, 0.6f, 0.6f, 0.6f);
                tracers[0].ShowLine(user.Position + Vector3.up * user.Height * 0.8f, r.Target.transform.position + Vector3.up * r.Target.Height * 0.6f, c);
                for (int i = 1; i < tracers.Count; i++) tracers[i].Hide();
                tracersUntil = Time.time + 2.5f;
            }
        }

        /// <summary>A soldier exploded (e.g. Unstable on death): show the blast and say what happened.</summary>
        private void OnExploded(Soldier who, AreaAttackResult blast)
        {
            if (blastRing == null) return;
            blastRing.ShowCircle(blast.Point, blast.Radius, BlastColor);
            blastUntil = Time.time + 2.5f;
            int hurt = blast.Hits.Count(h => h.damage > 0), down = blast.Hits.Count(h => !h.soldier.IsAlive);
            Flash($"{who.name} explodes! {hurt} hurt, {down} down.");
        }

        /// <summary>Hides tracers and blast rings once their time is up.</summary>
        private void UpdateTimedVisuals()
        {
            if (Time.time > tracersUntil) foreach (var t in tracers) t.Hide();
            if (Time.time > blastUntil) blastRing.Hide();
        }

        // ------------------------------------------------------------------ HUD

        private void Flash(string text)
        {
            if (quietFlash) return;   // replaying the other player's moves: their prompts aren't for this player
            ForceFlash(text);
        }

        private void ForceFlash(string text)
        {
            message = text;
            messageUntil = Time.time + 4f;
        }

        /// <summary>
        /// GUI depth of the HUD, banners and dialogs: lower than the soldier labels' (SoldierLabels.LabelDepth), so they're
        /// drawn after (over) the floating names and health, and take clicks first.
        /// </summary>
        public const int HudDepth = -10;

        private void OnGUI()
        {
            if (!enabled) return;
            GUI.depth = HudDepth;

            // The panel grows to fit its contents (measured each repaint), up to the bottom of the screen.
            float maxHeight = Screen.height - hudRect.y - 10f;
            GUI.Box(hudRect, GUIContent.none);
            GUILayout.BeginArea(new Rect(hudRect.x + 10, hudRect.y + 8, hudRect.width - 20, maxHeight - 16));
            GUILayout.BeginVertical();
            GUI.enabled = !confirmingEndTurn && !confirmingConcede;
            DrawHud();
            GUI.enabled = true;
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
                hudRect.height = Mathf.Min(GUILayoutUtility.GetLastRect().height + 16f, maxHeight);
            GUILayout.EndArea();

            if (Victory.IsOver) DrawBattleOverBanner();
            else if (IsMultiplayer && session.Lost) DrawDisconnectedBanner();
            else if (confirmingConcede) DrawConcedeQuestion();
            else if (confirmingEndTurn) DrawEndTurnQuestion();
        }

        /// <summary>Concede: are you sure? (Buttons only: no hotkeys, so it can't be done by accident.)</summary>
        private void DrawConcedeQuestion()
        {
            var box = new Rect(Screen.width / 2f - 260f, Screen.height / 2f - 100f, 520f, 200f);
            GUI.Box(box, GUIContent.none);
            GUI.Box(box, GUIContent.none);
            var big = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Label(new Rect(box.x, box.y + 12f, box.width, 40f), "Concede the battle?", big);
            GUI.Label(new Rect(box.x + 20f, box.y + 55f, box.width - 40f, 75f),
                IsMultiplayer ? "Your opponent wins the battle straight away. This can't be undone."
                              : "The enemy wins the battle straight away. This can't be undone.", small);
            if (GUI.Button(new Rect(box.x + box.width / 2f - 190f, box.y + 140f, 180f, 40f), "Concede")) Concede();
            if (GUI.Button(new Rect(box.x + box.width / 2f + 10f, box.y + 140f, 180f, 40f), "Keep playing")) CancelConcede();
        }

        /// <summary>The HUD's Concede button, at the top right of the HUD (no hotkey).</summary>
        private void DrawConcedeButton()
        {
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Concede", GUILayout.Width(90f))) RequestConcede();
            GUILayout.EndHorizontal();
        }

        /// <summary>End turn while units can still move: are you sure?</summary>
        private void DrawEndTurnQuestion()
        {
            var waiting = UnitsThatCanStillMove();
            if (waiting.Count == 0) { confirmingEndTurn = false; return; }
            var box = new Rect(Screen.width / 2f - 260f, Screen.height / 2f - 100f, 520f, 200f);
            GUI.Box(box, GUIContent.none);
            GUI.Box(box, GUIContent.none);
            var big = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Label(new Rect(box.x, box.y + 12f, box.width, 40f), "End your turn?", big);
            string names = string.Join(", ", waiting.Select(u => u.DisplayName));
            GUI.Label(new Rect(box.x + 20f, box.y + 55f, box.width - 40f, 75f),
                (waiting.Count == 1 ? "1 unit hasn't moved yet: " : $"{waiting.Count} units haven't moved yet: ") + names + ".", small);
            if (GUI.Button(new Rect(box.x + box.width / 2f - 190f, box.y + 140f, 180f, 40f), "End turn (N)")) EndTurn();
            if (GUI.Button(new Rect(box.x + box.width / 2f + 10f, box.y + 140f, 180f, 40f), "Keep playing (Esc)")) CancelEndTurn();
        }

        private void DrawHud()
        {
            var wrap = new GUIStyle(GUI.skin.label) { wordWrap = true };
            var title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 14 };
            if (!Victory.IsOver && !(IsMultiplayer && session.Lost)) DrawConcedeButton();

            if (deploying)
            {
                DrawDeploymentHud(wrap, title);
                return;
            }

            if (aiTurn)
            {
                GUILayout.Label($"ENEMY TURN  —  Round {Turns.Round}", title);
                GUILayout.Label(ai.Status, wrap);
                if (GUILayout.Button("Skip (Space)")) ai.Skip();
                var smallLog = new GUIStyle(wrap) { fontSize = 11 };
                foreach (var line in recentLog.Skip(Mathf.Max(0, recentLog.Count - 12)))
                    GUILayout.Label(line, smallLog);
                return;
            }

            if (IsMultiplayer && session.Desyncs > 0)
            {
                var warn = new GUIStyle(wrap) { fontStyle = FontStyle.Bold };
                warn.normal.textColor = new Color(1f, 0.4f, 0.3f);
                GUILayout.Label($"Warning: this game and your opponent's disagree about the battle ({session.Desyncs} order(s)).", warn);
            }

            if (remoteTurn)
            {
                GUILayout.Label($"OPPONENT'S TURN  —  Round {Turns.Round}", title);
                DrawFactions(wrap);
                GUILayout.Label(squad != null ? $"They're commanding {squad.DisplayName}." : "Waiting for your opponent's orders…", wrap);
                if (!string.IsNullOrEmpty(message) && Time.time < messageUntil) GUILayout.Label(message, wrap);
                var smallLog = new GUIStyle(wrap) { fontSize = 11 };
                foreach (var line in recentLog.Skip(Mathf.Max(0, recentLog.Count - 12)))
                    GUILayout.Label(line, smallLog);
                return;
            }

            GUILayout.Label($"{(squad != null ? squad.DisplayName : "No unit selected")}  —  Round {Turns.Round}{(IsMultiplayer ? "  (your turn)" : "")}", title);
            DrawFactions(wrap);
            if (timerRunning)
            {
                var timerStyle = new GUIStyle(title);
                timerStyle.normal.textColor = turnTimeLeft <= 60f ? new Color(1f, 0.35f, 0.3f) : Color.white;
                GUILayout.Label($"Time left: {TurnTimerSettings.Format(turnTimeLeft)}", timerStyle);
            }
            if (playerUnits.Count > 1 || squad == null)
            {
                var units = playerUnits.Where(u => u != null).Select(u =>
                    u == squad ? $"[{u.DisplayName}]" : u.IsEmbarked ? $"{u.DisplayName} (aboard {u.Carrier.DisplayName})"
                    : actedThisTurn.Contains(u) || u.IsDestroyed ? $"{u.DisplayName} (done)" : u.DisplayName);
                GUILayout.Label("Units: " + string.Join(", ", units) + "  — Tab or click to switch", wrap);
            }

            // Every keyword on the selected unit's soldiers.
            if (squad != null) DrawUnitKeywords(squad, wrap);

            // Keywords of the soldier under the cursor (or the selected one).
            var shown = hoverSoldier != null ? hoverSoldier : selected;
            if (shown != null)
                GUILayout.Label($"{SoldierLabels.LabelFor(shown)}: {string.Join(", ", shown.Keywords.Select(k => k.displayName))}", wrap);

            if (activation == null)
            {
                GUILayout.Label("Click one of your units, or press Tab, to command it.", wrap);
                if (GUILayout.Button("End turn (N)")) RequestEndTurn();
                if (!string.IsNullOrEmpty(message) && Time.time < messageUntil) GUILayout.Label(message, wrap);
                if (recentLog.Count > 0)
                {
                    var smallLog = new GUIStyle(wrap) { fontSize = 11 };
                    foreach (var line in recentLog.Skip(Mathf.Max(0, recentLog.Count - 8)))
                        GUILayout.Label(line, smallLog);
                }
                return;
            }

            string leaderName = activation.Leader.name;
            switch (activation.Phase)
            {
                case MovePhase.MoveLeader:
                    var mover = activation.Leader;
                    GUILayout.Label(mover.CanSprint
                        ? $"1. Move the squad leader ({leaderName}, gold marker). Click inside the blue ring to move ({mover.Move:0.#} m) or the orange ring to sprint ({mover.Sprint:0.#} m)."
                        : $"1. Move {leaderName}. Click inside the blue ring to move ({mover.Move:0.#} m). {MovementRules.MechanicalKeyword}: can't sprint.", wrap);
                    GUILayout.Label(HoverReadout(), wrap);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Hold position (H)")) OrderHold();
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Deselect (Esc)")) CancelSelection();
                    if (!IsMultiplayer && GUILayout.Button("Kill leader (K, debug)")) DebugKillLeader();
                    GUILayout.EndHorizontal();
                    break;

                case MovePhase.MoveFollowers:
                    string how = activation.LeaderMove == MoveKind.Sprint ? "sprinted"
                        : activation.LeaderMove == MoveKind.Hold ? "held position" : "moved";
                    int outOfCohesion = activation.OutOfCohesion().Count;
                    GUILayout.Label($"2. {leaderName} {how}. Click a soldier, then click a spot inside the green cohesion ring ({MovementRules.CohesionRangeFor(activation.Unit):0} m).", wrap);
                    GUILayout.Label(outOfCohesion == 0 ? "Whole unit is in cohesion." : $"{outOfCohesion} soldier(s) out of cohesion.", wrap);
                    GUILayout.Label(HoverReadout(), wrap);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Gather (G)")) OrderGather();
                    GUI.enabled = activation.CanComplete;
                    if (GUILayout.Button("End move (Enter)")) OrderEndMove();
                    GUI.enabled = true;
                    if (GUILayout.Button("Undo (Bksp)")) OrderReset();
                    GUILayout.EndHorizontal();
                    break;

                case MovePhase.Complete:
                    GUILayout.Label(actionTaken ? "Unit has taken its action; its turn is over." : "Unit has finished moving. It may shoot OR use one ability.", wrap);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("End turn (N)")) RequestEndTurn();
                    if (!IsMultiplayer && GUILayout.Button("Kill leader (K, debug)")) DebugKillLeader();
                    GUILayout.EndHorizontal();
                    break;
            }

            if (!actionTaken && squad != null && activation.Phase != MovePhase.MoveFollowers) DrawWeaponButtons(wrap);

            if (CanUseAbilities)
            {
                // One button per ability, however many of the unit's soldiers have it (e.g. Frag Grenade).
                foreach (var (user, ability) in ActiveAbilities.UnitAbilities(squad))
                {
                    GUI.enabled = ActiveAbilities.WhyCannotCast(user, ability) == null;
                    if (GUILayout.Button(AbilityButtonLabel(user, ability)))
                        BeginAbility(user, ability);
                    GUI.enabled = true;
                }
            }
            if (abilityMode != null)
                GUILayout.Label($"{abilityMode.displayName.ToUpperInvariant()}: click " +
                    (abilityMode.IsWarp && warpUnit != null ? $"where to move {warpUnit.DisplayName}"
                        : abilityMode.targets == AbilityTarget.Point ? $"a spot within the green ring ({abilityMode.areaRadius:0.#} m blast)"
                        : $"{(abilityMode.affects == AuraAffects.Enemies ? "an enemy" : abilityMode.affects == AuraAffects.Everyone ? "a" : "a friendly")} " +
                          $"{(abilityMode.targets == AbilityTarget.Unit ? "unit" : "soldier")}" +
                          (abilityMode.unlimitedRange ? (abilityMode.needsLineOfSight ? $" {abilityUser.name} can see" : "") : " within the green ring")) +
                    ". Esc to cancel.", title);

            if (shootMode && squad != null && squad.PickedWeapon != null)
                GUILayout.Label($"FIRING: {squad.WeaponName(squad.PickedWeapon)} ({FiringCount(squad.PickedWeapon)} of {squad.LivingSoldiers.Count()} soldiers). F: next weapon.", title);
            if (shootMode)
                GUILayout.Label(AllSniperPrecision(squad)
                    ? "SHOOTING: click the enemy soldier to shoot. Esc to cancel."
                    : squad.LivingSoldiers.Any(s => s.HasKeyword(UnitShooting.SniperPrecisionKeyword))
                    ? "SHOOTING: click an enemy soldier: your Sniper Precision soldiers target that soldier, the rest shoot at their unit. Esc to cancel."
                    : "SHOOTING: click an enemy soldier to shoot at their unit. Esc to cancel.", title);

            if (!string.IsNullOrEmpty(message) && Time.time < messageUntil)
                GUILayout.Label(message, wrap);

            if (recentLog.Count > 0)
            {
                var small = new GUIStyle(wrap) { fontSize = 11 };
                foreach (var line in recentLog.Skip(Mathf.Max(0, recentLog.Count - 8)))
                    GUILayout.Label(line, small);
            }
        }

        /// <summary>The two factions: in multiplayer, this player's first.</summary>
        private void DrawFactions(GUIStyle wrap)
        {
            if (ArmySelection.PlayerFaction == null || ArmySelection.AIFaction == null) return;
            var mine = playerSide == Side.Player ? ArmySelection.PlayerFaction : ArmySelection.AIFaction;
            var theirs = playerSide == Side.Player ? ArmySelection.AIFaction : ArmySelection.PlayerFaction;
            GUILayout.Label($"{mine.displayName}  vs  {theirs.displayName}" + (IsMultiplayer ? "" : $"  (AI: {AI.AIBrain.For(playerSide == Side.Player ? Side.AI : Side.Player).Difficulty})"), wrap);
        }

        /// <summary>
        /// The unit's keywords: one line per keyword. Keywords every soldier has are listed once; others say how many
        /// soldiers have them and who.
        /// </summary>
        public static List<string> UnitKeywordLines(Unit unit)
        {
            var lines = new List<string>();
            int total = unit.LivingSoldiers.Count();
            foreach (var (keyword, soldiers) in unit.KeywordSummary())
            {
                string tag = keyword.category == KeywordCategory.Status ? " (status)" : "";
                string who = soldiers.Count == total
                    ? (total > 1 ? $"all {total}" : "")
                    : $"{soldiers.Count} of {total}: {string.Join(", ", soldiers.Select(s => s.name))}";
                lines.Add($"{keyword.displayName}{tag}{(who.Length > 0 ? " — " + who : "")}");
            }
            return lines;
        }

        private static void DrawUnitKeywords(Unit unit, GUIStyle wrap)
        {
            var bold = new GUIStyle(wrap) { fontStyle = FontStyle.Bold };
            var small = new GUIStyle(wrap) { fontSize = 11 };
            GUILayout.Label($"Role: {unit.Role.DisplayName()}", bold);
            GUILayout.Label("Unit keywords:", bold);
            var lines = UnitKeywordLines(unit);
            if (lines.Count == 0) GUILayout.Label("  (none)", small);
            foreach (var line in lines) GUILayout.Label("  • " + line, small);
        }

        // ------------------------------------------------------------------ Shooting

        // ------------------------------------------------------------------ Active abilities

        /// <summary>
        /// After moving or instead of moving, a unit takes ONE action: shoot, or use one ability of one of its soldiers.
        /// That ends the unit's turn.
        /// </summary>
        private bool CanUseAbilities => activation != null && !actionTaken && activation.Phase != MovePhase.MoveFollowers;

        /// <summary>
        /// The HUD button text for an ability: its name, [Spell] if it is one, and its range. Uses per turn are not
        /// shown; a limit is only shown for abilities limited per battle (e.g. Frag Grenade: "1 left this battle").
        /// If it can't be used right now for a reason other than this turn's use (e.g. a Spell after sprinting, or
        /// used up for the battle), the reason is shown instead of the range.
        /// </summary>
        public static string AbilityButtonLabel(Soldier user, Ability ability)
        {
            string spell = ability.IsSpell ? " [Spell]" : "";
            bool usedThisTurn = user.TimesUsedThisTurn(ability) >= ability.usesPerTurn;
            string why = usedThisTurn ? null : ActiveAbilities.WhyCannotCast(user, ability);
            if (why != null) return $"{ability.displayName}{spell} — {why}";
            string perBattle = ability.usesPerBattle > 0 && user.Unit != null ? $" ({user.Unit.UsesLeftThisBattle(ability)} left this battle)" : "";
            if (ability.transport == TransportAction.Disembark)
                return user.Unit != null && user.Unit.Passenger != null ? $"{ability.displayName} — {user.Unit.Passenger.DisplayName}" : $"{ability.displayName} — nobody aboard";
            if (ability.transport == TransportAction.Embark && user.Unit != null && user.Unit.Passenger != null)
                return $"{ability.displayName} — carrying {user.Unit.Passenger.DisplayName}";
            return $"{ability.displayName}{spell} — {(ability.unlimitedRange ? "unlimited range" : $"{ability.range:0.#} m")}{perBattle}";
        }

        /// <summary>Picks an ability to use (the HUD button): the next click chooses its target.</summary>
        public void BeginAbility(Soldier user, Ability ability)
        {
            shootMode = false;
            abilityUser = user;
            abilityMode = ability;
            warpUnit = null;
            // An ability with no target (e.g. Disembark) is used straight away.
            if (ability != null && ability.targets == AbilityTarget.Self)
            {
                UseAbility(ability, user, null, user != null ? user.Unit : null);
                if (abilityMode == ability) abilityMode = null;
            }
        }

        /// <summary>The ability waiting for the player to click a target (null if none).</summary>
        public Ability TargetingAbility => abilityMode;

        /// <summary>
        /// Uses an active ability on a soldier (or, for unit abilities, that soldier's unit / the given unit, or for
        /// ground-aimed abilities such as Frag Grenade, the spot <paramref name="point"/>). Ends the unit's turn.
        /// </summary>
        public AbilityResult UseAbility(Ability ability, Soldier user, Soldier targetSoldier, Unit targetUnit = null, Vector3? point = null)
        {
            if (ability != null && ability.transport == TransportAction.Disembark && user != null && user.Unit != null
                && user.Unit.Passenger != null && actedThisTurn.Contains(user.Unit.Passenger))
            {
                var refused = new AbilityResult { Reason = $"{user.Unit.Passenger.DisplayName} has already acted this turn: it can get out next turn" };
                Flash(refused.Reason);
                CombatAudio.PlayError();
                return refused;
            }
            if (!CanUseAbilities)
            {
                var refused = new AbilityResult { Reason = actionTaken ? "This unit has already taken its action this turn" : "Finish the move first" };
                Flash(refused.Reason);
                CombatAudio.PlayError();
                return refused;
            }
            if (NotYourTurn) return new AbilityResult { Reason = "It's your opponent's turn" };
            if (ability.targets == AbilityTarget.Unit && targetUnit == null && targetSoldier != null) targetUnit = targetSoldier.Unit;
            // Soldiers still walking are put at their spots first, so both multiplayer games measure from the same places.
            StopAllWalking();
            var result = ActiveAbilities.Use(user, ability, targetSoldier, targetUnit, point);
            if (!result.Used)
            {
                // Refused (e.g. healing a soldier at full health, or one who isn't Biological): nothing happens.
                // The ability stays selected, so the player can pick another target, or press Esc to do something else.
                Flash(result.Reason);
                CombatAudio.PlayError();
                return result;
            }
            abilityMode = null;
            actionTaken = true;
            actedThisTurn.Add(squad);
            activation.EndActivation(); // the unit's action ends its turn (no moving afterwards)
            recentLog.Clear();
            recentLog.AddRange(result.Log);
            AnimateAbility(user, ability, result);
            if (result.Point.HasValue && ability.IsAreaAttack)
            {
                blastRing.ShowCircle(result.Point.Value, ability.areaRadius, BlastColor);
                blastUntil = Time.time + 2f;
                int hit = result.AreaHits.Count(h => h.damage > 0), down = result.AreaHits.Count(h => !h.soldier.IsAlive);
                Flash($"{ability.displayName}: {hit} hurt, {down} down, {result.Shielded.Count} shielded by terrain. {squad.DisplayName}'s turn is over.");
            }
            else Flash($"{user.name} uses {ability.displayName}. {squad.DisplayName}'s turn is over.");
            if (applyingRemote) recentLog.Insert(0, $"{squad.DisplayName}: {user.name} uses {ability.displayName}.");
            Broadcast(OrderKinds.Ability, soldier: user, targetUnit: targetUnit, targetSoldier: targetSoldier, ability: ability.name, point: point);
            if (ability.transport == TransportAction.Disembark && result.TargetUnit != null) BeginDisembarkMove(result.TargetUnit);
            return result;
        }

        /// <summary>Selecting a unit without sending the selection to the other player (they work it out themselves).</summary>
        private bool silentSelect;

        /// <summary>
        /// After Disembark: the unit that got out is selected at once and starts its move, leader first, from inside the
        /// transport. Both multiplayer games do this as part of the Disembark order, so it isn't sent separately.
        /// </summary>
        private void BeginDisembarkMove(Unit unit)
        {
            silentSelect = true;
            try
            {
                if (!SelectUnit(unit)) return;
            }
            finally { silentSelect = false; }
            Flash($"{unit.DisplayName} gets out of {unit.DisembarkingFrom?.DisplayName}: move its leader out, then the rest follow.");
        }

        /// <summary>
        /// A unit that got out of a transport but whose leader hasn't moved yet when the turn ends goes back aboard (it can
        /// try again next turn); one that's half-way out is stopped by End turn as any move is.
        /// </summary>
        private void ReembarkIfStillInside()
        {
            if (squad == null || squad.DisembarkingFrom == null || activation == null) return;
            if (activation.Phase != MovePhase.MoveLeader || activation.LeaderMove != MoveKind.None) return;
            var transport = squad.DisembarkingFrom;
            if (transport.IsDestroyed || transport.Passenger != null) return;
            transport.Embark(squad);
        }

        /// <summary>
        /// F (X): aim with the first of the unit's weapons that can fire at something; while aiming, the next one (after the
        /// last, stop aiming).
        /// </summary>
        private void ToggleShootMode()
        {
            abilityMode = null;
            if (activation == null || squad == null) { shootMode = false; return; }
            var usable = squad.CarriedWeapons.Where(w => WhyCantFire(w) == null).ToList();
            if (shootMode)
            {
                int i = usable.IndexOf(squad.PickedWeapon);
                if (i >= 0 && i + 1 < usable.Count) PickWeapon(usable[i + 1]);
                else shootMode = false;
                return;
            }
            if (usable.Count == 0)
            {
                if (actionTaken) Flash("This unit has already taken its action this turn.");
                else if (activation.Phase == MovePhase.MoveFollowers) Flash("Finish the move before shooting.");
                else { Flash($"{squad.DisplayName} has no valid targets: it can use an ability, or do nothing."); CombatAudio.PlayError(); }
                return;
            }
            PickWeapon(usable[0]);
        }

        /// <summary>
        /// Picks the weapon the active unit fires (a weapon button, a number key, or F): only soldiers carrying it fire, and
        /// the player then clicks an enemy. Refused (with the reason) if it can't fire at anything right now.
        /// </summary>
        public bool PickWeapon(WeaponTemplate weapon)
        {
            abilityMode = null;
            if (NotYourTurn || squad == null || activation == null || weapon == null) return false;
            string why = WhyCantFire(weapon);
            if (why != null)
            {
                Flash($"{squad.WeaponName(weapon)}: {why}.");
                CombatAudio.PlayError();
                return false;
            }
            SetPick(weapon);
            shootModeOn = true;
            return true;
        }

        private void SetPick(WeaponTemplate weapon)
        {
            if (pickedFor != null && pickedFor != squad) pickedFor.PickedWeapon = null;
            squad.PickedWeapon = weapon;
            pickedFor = squad;
        }

        private void ClearPick()
        {
            if (pickedFor != null) pickedFor.PickedWeapon = null;
            pickedFor = null;
        }

        /// <summary>How many of the active unit's soldiers would fire this weapon right now.</summary>
        private int FiringCount(WeaponTemplate weapon) => WithPick(weapon, () => squad.LivingSoldiers.Count(x => x.WeaponFor(null) != null));

        /// <summary>Runs <paramref name="f"/> with the active unit's pick set to <paramref name="weapon"/>, then puts the pick back.</summary>
        private T WithPick<T>(WeaponTemplate weapon, System.Func<T> f)
        {
            var before = squad.PickedWeapon;
            squad.PickedWeapon = weapon;
            try { return f(); }
            finally { squad.PickedWeapon = before; }
        }

        private readonly Dictionary<WeaponTemplate, string> whyCantFireCache = new Dictionary<WeaponTemplate, string>();
        private Unit whyCantFireUnit;
        private float whyCantFireUntil;

        /// <summary>
        /// Why the active unit can't fire this weapon now (null: it can): already acted, still moving soldiers, no carrier
        /// can use it (Deployed after moving, Manual Load already fired), or nothing to shoot at with it. Checked a few times
        /// a second for the HUD.
        /// </summary>
        private string WhyCantFire(WeaponTemplate weapon)
        {
            if (squad == null || activation == null) return "no unit";
            if (actionTaken) return "already acted this turn";
            if (activation.Phase == MovePhase.MoveFollowers) return "finish the move first";
            if (Time.unscaledTime >= whyCantFireUntil || whyCantFireUnit != squad)
            {
                whyCantFireCache.Clear();
                whyCantFireUnit = squad;
                whyCantFireUntil = Time.unscaledTime + 0.25f;
            }
            if (whyCantFireCache.TryGetValue(weapon, out string cached)) return cached;
            string why = WithPick(weapon, () =>
            {
                var carriers = squad.CarriersOf(weapon);
                if (carriers.Count == 0) return "nobody carries it";
                if (carriers.All(x => x.WeaponFor(null) == null))
                {
                    var w = carriers[0].Weapons.First(x => x.Template == weapon);
                    return WeaponUse.WhyCannotUse(carriers[0], w);
                }
                return UnitShooting.HasAnyTarget(squad) ? null : "no valid targets";
            });
            whyCantFireCache[weapon] = why;
            return why;
        }

        /// <summary>One button per weapon the unit carries (1 - 9), with what it does and who fires it; greyed if it can't fire.</summary>
        private void DrawWeaponButtons(GUIStyle wrap)
        {
            var carried = squad.CarriedWeapons;
            if (carried.Count == 0) return;
            int total = squad.LivingSoldiers.Count();
            for (int i = 0; i < carried.Count; i++)
            {
                var weapon = carried[i];
                var sample = squad.CarriersOf(weapon).SelectMany(x => x.Weapons).First(x => x.Template == weapon);
                string pen = sample.PenetrationValue.HasValue ? $"pen {sample.PenetrationValue.Value}" : "no pen";
                string range = sample.HasRangeLimit ? $"{sample.Range:0} m" : "any range";
                string why = WhyCantFire(weapon);
                int carriers = squad.CarriersOf(weapon).Count;
                string who = carriers == total ? (total == 1 ? "" : "all fire") : $"{carriers} of {total} fire";
                bool current = shootMode && squad.PickedWeapon == weapon;
                string label = $"{(current ? "> " : "")}{(i < 9 ? $"{i + 1}. " : "")}{squad.WeaponName(weapon)} ({sample.BaseDamage} dmg x{sample.Shots}, {pen}, {range}" +
                               (who.Length > 0 ? $"; {who}" : "") + ")" + (why != null ? $" - {why}" : "");
                GUI.enabled = why == null;
                if (GUILayout.Button(label)) PickWeapon(weapon);
                GUI.enabled = true;
            }
        }

        /// <summary>
        /// For an order with no weapon picked (e.g. from a test or an old save): the weapon the most soldiers can fire at
        /// the enemy (ties: the first carried).
        /// </summary>
        private WeaponTemplate DefaultWeapon(Unit enemy, Soldier chosenTarget)
        {
            WeaponTemplate best = null;
            int most = 0;
            foreach (var w in squad.CarriedWeapons)
            {
                int n = WithPick(w, () => UnitShooting.SoldiersAbleToShoot(squad, enemy, chosenTarget));
                if (n > most) { most = n; best = w; }
            }
            return best ?? squad.CarriedWeapons.FirstOrDefault();
        }

        /// <summary>Every living soldier of the unit has Sniper Precision: it shoots at a soldier the player picks, never "a unit".</summary>
        private static bool AllSniperPrecision(Unit unit) =>
            unit != null && unit.LivingSoldiers.Any() && unit.LivingSoldiers.All(s => s.HasKeyword(UnitShooting.SniperPrecisionKeyword));

        /// <summary>Steps 3–4 then the shooting sequence: this unit shoots at <paramref name="enemy"/>. Ends the unit's turn.</summary>
        /// <param name="chosenTarget">The enemy soldier clicked: soldiers with Sniper Precision target them.</param>
        /// <param name="weapon">The weapon to fire (only its carriers fire). Null: the one picked, or else the one the most soldiers can fire.</param>
        public ShootingResult OrderShoot(Unit enemy, Soldier chosenTarget = null, WeaponTemplate weapon = null)
        {
            if (NotYourTurn || enemy == null || enemy == squad || actionTaken || activation == null || activation.Phase == MovePhase.MoveFollowers)
                return null;
            if (weapon != null) SetPick(weapon);
            else if (squad.PickedWeapon == null) SetPick(DefaultWeapon(enemy, chosenTarget));
            // Soldiers still walking are put at their spots first, so both multiplayer games measure from the same places.
            StopAllWalking();
            // Nobody can target any of them (out of range or out of sight): refuse, so the action isn't wasted.
            if (UnitShooting.SoldiersAbleToShoot(squad, enemy, chosenTarget) == 0)
            {
                Flash(UnitShooting.ArmorStopsEveryShot(squad, enemy, chosenTarget)
                    ? $"{enemy.DisplayName}'s armor would stop every shot {squad.DisplayName} can make: none of its weapons can hurt them. Pick another target."
                    : AllSniperPrecision(squad)
                    ? $"{squad.DisplayName} can't target {(chosenTarget != null ? chosenTarget.name : "that")}: out of range, out of sight or in full cover. Pick another soldier."
                    : $"None of {squad.DisplayName}'s soldiers can target {enemy.DisplayName}: out of range or out of sight.");
                CombatAudio.PlayError();
                return null;
            }
            bool sprinted = activation.LeaderMove == MoveKind.Sprint;
            var fired = squad.PickedWeapon;
            string firedName = fired != null ? squad.WeaponName(fired) : null;
            lastShooting = UnitShooting.Resolve(squad, enemy, sprinted, GameRandom.Shared, chosenTarget);
            actionTaken = true;
            actedThisTurn.Add(squad);
            recentLog.Clear();
            recentLog.AddRange(lastShooting.Log);
            shootMode = false;
            activation.EndActivation();
            selected = null;
            ShowTracers(lastShooting);
            Flash(lastShooting.HasLineOfSight || lastShooting.ShotsTaken > 0
                ? $"Shot at {enemy.DisplayName}{(firedName != null ? $" with the {firedName}" : "")}: {lastShooting.Hits}/{lastShooting.ShotsTaken} hits, {lastShooting.Crits} crits, {lastShooting.TotalDamage} damage, {lastShooting.Kills} down."
                : $"Can't see {enemy.DisplayName}.");
            if (applyingRemote)
                recentLog.Insert(0, $"{squad.DisplayName} shoots at {enemy.DisplayName}: {lastShooting.Hits}/{lastShooting.ShotsTaken} hits, {lastShooting.TotalDamage} damage, {lastShooting.Kills} down.");
            Broadcast(OrderKinds.Shoot, targetUnit: enemy, targetSoldier: chosenTarget, weapon: fired);
            return lastShooting;
        }

        // ------------------------------------------------------------------ Multiplayer orders

        /// <summary>Sends an order this player just gave (with the state after it) to the other player's game.</summary>
        private void Broadcast(string kind, Unit unit = null, Soldier soldier = null, Unit targetUnit = null, Soldier targetSoldier = null,
            string ability = null, Vector3? point = null, WeaponTemplate weapon = null)
        {
            if (!IsMultiplayer || applyingRemote) return;
            var order = new OrderMsg
            {
                kind = kind,
                unit = unit != null ? unit.NetId : -1,
                soldier = IndexInUnit(soldier),
                targetUnit = targetUnit != null ? targetUnit.NetId : -1,
                targetSoldier = IndexInUnit(targetSoldier),
                ability = ability ?? "",
            };
            if (point.HasValue) order.Point = point.Value;
            if (weapon != null) order.weapon = weapon.name;
            order.checksum = StateChecksum();
            session.SendOrder(order);
        }

        private static int IndexInUnit(Soldier soldier)
        {
            if (soldier == null || soldier.Unit == null) return -1;
            var all = soldier.Unit.Soldiers;
            for (int i = 0; i < all.Count; i++) if (all[i] == soldier) return i;
            return -1;
        }

        private static Soldier SoldierAt(Unit unit, int index) =>
            unit != null && index >= 0 && index < unit.Soldiers.Count ? unit.Soldiers[index] : null;

        private Unit UnitById(int id) => id >= 0 && unitsById.TryGetValue(id, out var u) ? u : null;

        private void PumpRemoteOrders()
        {
            while (session != null && session.TryNextOrder(out var order)) ApplyRemote(order);
        }

        /// <summary>
        /// Replays an order the other player gave, through the same orders, rules and dice as theirs; then checks this
        /// game's state matches what theirs was after it.
        /// </summary>
        public void ApplyRemote(OrderMsg order)
        {
            if (order == null) return;
            applyingRemote = true;
            quietFlash = order.kind != OrderKinds.Shoot && order.kind != OrderKinds.Ability;
            bool ok = true;
            try
            {
                var target = UnitById(order.targetUnit);
                switch (order.kind)
                {
                    case OrderKinds.Select: ok = SelectUnit(UnitById(order.unit)); break;
                    case OrderKinds.Cancel: ok = CancelSelection(); break;
                    case OrderKinds.LeaderMove: ok = OrderLeaderMove(order.Point); break;
                    case OrderKinds.Hold: ok = OrderHold(); break;
                    case OrderKinds.FollowerMove:
                        selected = SoldierAt(squad, order.soldier);
                        ok = OrderSelectedMove(order.Point);
                        break;
                    case OrderKinds.Gather: OrderGather(); break;
                    case OrderKinds.EndMove: ok = OrderEndMove(); break;
                    case OrderKinds.Reset: OrderReset(); break;
                    case OrderKinds.Shoot:
                        var weapon = squad != null && !string.IsNullOrEmpty(order.weapon)
                            ? squad.CarriedWeapons.FirstOrDefault(w => w.name == order.weapon) : null;
                        ok = OrderShoot(target, SoldierAt(target, order.targetSoldier), weapon) != null;
                        break;
                    case OrderKinds.Ability:
                        var user = SoldierAt(squad, order.soldier);
                        var ability = ActiveAbilities.UnitAbilities(squad).Where(p => p.user == user && p.ability.name == order.ability)
                            .Select(p => p.ability).FirstOrDefault();
                        ok = ability != null && UseAbility(ability, user, SoldierAt(target, order.targetSoldier), target,
                            order.hasPoint ? order.Point : (Vector3?)null).Used;
                        break;
                    case OrderKinds.Concede:
                        // The other player conceded (on either player's turn): this player wins.
                        Victory.Concede(playerSide == Side.Player ? Side.AI : Side.Player);
                        ok = Victory.IsOver;
                        break;
                    case OrderKinds.Deploy: ok = ReceiveDeployment(order); break;
                    case OrderKinds.EndTurn:
                        var before = (Turns.Current, Turns.ActiveSide);
                        EndTurn();
                        ok = (Turns.Current, Turns.ActiveSide) != before || Victory.IsOver;
                        break;
                    default: ok = false; break;
                }
            }
            finally
            {
                applyingRemote = false;
                quietFlash = false;
            }
            long mine = StateChecksum();
            // A deployment is sent before the sender knows the other side's, so its checksum can't match: only check it arrived.
            if (!ok || (order.kind != OrderKinds.Deploy && mine != order.checksum)) session.ReportDesync(order, mine);
        }

        /// <summary>
        /// A fingerprint of the battle (turn, every soldier's health and where they stand or are headed), compared
        /// between the two games after every multiplayer order.
        /// </summary>
        public long StateChecksum()
        {
            ulong h = 14695981039346656037UL;
            Mix(ref h, Turns.Current);
            Mix(ref h, (int)Turns.ActiveSide);
            foreach (var kv in unitsById.OrderBy(kv => kv.Key))
            {
                Mix(ref h, kv.Key);
                foreach (var s in kv.Value.Soldiers)
                {
                    if (s == null) { Mix(ref h, -7); continue; }
                    Mix(ref h, s.IsAlive ? 1 : 0);
                    Mix(ref h, s.Health);
                    Mix(ref h, s.TemporaryHealth);
                    var p = s.Position;
                    Mix(ref h, Mathf.RoundToInt(p.x * 100f));
                    Mix(ref h, Mathf.RoundToInt(p.z * 100f));
                }
            }
            return unchecked((long)h);
        }

        private static void Mix(ref ulong h, int value)
        {
            unchecked
            {
                h ^= (uint)value;
                h *= 1099511628211UL;
            }
        }

        /// <summary>A soldier using an attack ability (a weapon attack or a blast) plays the Shooting loop, facing the target.</summary>
        private static void AnimateAbility(Soldier user, Ability ability, AbilityResult r)
        {
            if (user == null || !user.IsAlive || ability == null || !r.Used) return;
            if (ability.attackWeapon == null && !ability.IsAreaAttack) return;
            Vector3? at = r.Target != null ? r.Target.transform.position
                : r.Point ?? (r.TargetUnit != null && r.TargetUnit.Leader != null ? r.TargetUnit.Leader.transform.position : (Vector3?)null);
            user.Animation.PlayShooting(at);
        }

        private void ShowTracers(ShootingResult r)
        {
            // Everyone who fired plays the Shooting loop, turned towards their first target.
            var faced = new HashSet<Soldier>();
            foreach (var shot in r.Shots)
                if (shot.Attack != null && shot.Shooter != null && shot.Shooter.IsAlive && shot.Target != null && faced.Add(shot.Shooter))
                    shot.Shooter.Animation.PlayShooting(shot.Target.transform.position);
            int i = 0;
            foreach (var shot in r.Shots)
            {
                if (shot.Attack == null || shot.Target == null || shot.Attack.NotTargetable) continue;
                while (tracers.Count <= i) tracers.Add(RangeRing.Create("Tracer", transform, 0.05f));
                Color c = shot.Attack.Crit ? new Color(1f, 0.5f, 0.1f) : shot.Attack.Hit ? new Color(1f, 0.95f, 0.4f) : new Color(0.6f, 0.6f, 0.6f, 0.6f);
                Vector3 from = shot.Shooter.Position + Vector3.up * shot.Shooter.Height * 0.7f;
                Vector3 to = shot.Target.transform.position + Vector3.up * shot.Target.Height * 0.6f;
                tracers[i++].ShowLine(from, to, c);
            }
            for (; i < tracers.Count; i++) tracers[i].Hide();
            tracersUntil = Time.time + 2.5f;
        }

        /// <summary>In shoot mode, red rings mark the enemy unit under the cursor.</summary>
        private void UpdateTargetRings()
        {
            var enemy = shootMode && hoverSoldier != null && hoverSoldier.Unit != null && hoverSoldier.Unit.Side != squad.Side
                ? hoverSoldier.Unit : null;
            // A sniper shoots one soldier, not a unit: mark just the soldier under the cursor.
            var soldiers = enemy == null ? new List<Soldier>()
                : AllSniperPrecision(squad) ? new List<Soldier> { hoverSoldier }
                : enemy.LivingSoldiers.ToList();
            while (targetRings.Count < soldiers.Count) targetRings.Add(RangeRing.Create("Ring_Target", transform, 0.06f));
            for (int i = 0; i < targetRings.Count; i++)
            {
                if (i < soldiers.Count) targetRings[i].ShowCircle(soldiers[i].Position, soldiers[i].Radius + 0.3f, InvalidColor);
                else targetRings[i].Hide();
            }
        }

        private string HoverReadout()
        {
            if (!cursorRing.gameObject.activeSelf) return " ";
            if (!hoverCheck.Ok) return $"{hoverCheck.Distance:0.0} m — {hoverCheck.Reason}";
            string wading = hoverCheck.Path != null && hoverCheck.Path.WadingMeters > 0.05f
                ? $" (wading {hoverCheck.Path.WadingMeters:0.0} m: counts double)" : "";
            return (hoverCheck.Kind == MoveKind.Sprint ? $"{hoverCheck.Distance:0.0} m — Sprint" : $"{hoverCheck.Distance:0.0} m") + wading;
        }
    }
}
