using System;
using System.Collections.Generic;
using System.Linq;
using Eldoria.Core;
using Eldoria.Rules;
using UnityEngine;
using UnityEngine.Serialization;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Eldoria.Units
{
    public enum Side
    {
        Player,
        AI
    }

    /// <summary>
    /// A unit of soldiers that activate, move and fight together (e.g. 10 infantry with a sergeant),
    /// usually spawned from a <see cref="UnitTemplate"/>. Soldiers are the Soldier components among this object's children.
    /// One living soldier holds the unit-leader role; it starts with the sergeant and passes to the
    /// nearest soldier if the leader is killed (<see cref="LeaderSuccession"/>).
    /// </summary>
    public class Unit : MonoBehaviour
    {
        [FormerlySerializedAs("squadName")]
        [SerializeField] private string displayName = "Unit";
        [SerializeField] private UnitTemplate template;
        [SerializeField] private Side side = Side.Player;
        [FormerlySerializedAs("models")]
        [SerializeField] private List<Soldier> soldiers = new List<Soldier>();
        [SerializeField] private Soldier leader;

        /// <summary>Uses of per-battle-limited abilities (e.g. Frag Grenade), counted for the whole unit.</summary>
        private readonly Dictionary<Ability, int> battleUses = new Dictionary<Ability, int>();

        /// <summary>How many times this unit has used the ability this battle (any of its soldiers).</summary>
        public int TimesUsedThisBattle(Ability ability) => ability != null && battleUses.TryGetValue(ability, out int n) ? n : 0;

        /// <summary>
        /// Uses left this battle for an ability limited per battle (int.MaxValue if it isn't limited). The unit gets the
        /// ability's uses per battle once for each source of it its best-equipped soldier has (e.g. a soldier with two Frag
        /// Grenades: two throws); see <see cref="Soldier.AbilitySources"/>.
        /// </summary>
        public int UsesLeftThisBattle(Ability ability) =>
            ability == null || ability.usesPerBattle <= 0 ? int.MaxValue : Mathf.Max(0, UsesPerBattle(ability) - TimesUsedThisBattle(ability));

        /// <summary>How many times the unit may use a per-battle ability in all.</summary>
        public int UsesPerBattle(Ability ability)
        {
            if (ability == null || ability.usesPerBattle <= 0) return int.MaxValue;
            int sources = soldiers.Where(s => s != null).Select(s => s.AbilitySources(ability)).DefaultIfEmpty(0).Max();
            return ability.usesPerBattle * Mathf.Max(1, sources);
        }

        public void RecordBattleUse(Ability ability)
        {
            if (ability == null) return;
            battleUses[ability] = TimesUsedThisBattle(ability) + 1;
        }

        /// <summary>The turn number in which this unit sprinted (0 = hasn't sprinted).</summary>
        private int sprintedOnTurn;

        /// <summary>The unit's leader sprinted this turn, so the whole unit counts as having sprinted.</summary>
        public bool SprintedThisTurn => sprintedOnTurn != 0 && sprintedOnTurn == Turns.Current;

        /// <summary>Records whether the unit sprinted this turn (set when its leader sprints; cleared if the move is undone).</summary>
        public void SetSprintedThisTurn(bool sprinted) => sprintedOnTurn = sprinted ? Mathf.Max(1, Turns.Current) : 0;

        public string DisplayName => displayName;
        public UnitTemplate Template => template;

        private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        private readonly List<Collider> hiddenColliders = new List<Collider>();

        /// <summary>The unit is hidden from this game's player (the other side's units during deployment): not drawn, labelled or clickable.</summary>
        public bool Hidden { get; private set; }

        /// <summary>Hides the unit (its models and colliders) or shows it again.</summary>
        public void SetHidden(bool hidden)
        {
            if (hidden == Hidden) return;
            Hidden = hidden;
            if (hidden)
            {
                foreach (var r in GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
                foreach (var c in GetComponentsInChildren<Collider>())
                    if (c.enabled) { c.enabled = false; hiddenColliders.Add(c); }
            }
            else
            {
                foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
                foreach (var c in hiddenColliders) if (c != null) c.enabled = true;
                hiddenRenderers.Clear();
                hiddenColliders.Clear();
            }
        }

        /// <summary>The unit's id in this battle (the same in both games of a multiplayer battle); -1 if it has none.</summary>
        public int NetId { get; set; } = -1;

        [SerializeField] private Faction faction;
        /// <summary>The army's faction (null for units placed in a scene without one). It changes the stats and names of the unit's weapons.</summary>
        public Faction Faction => faction;
        public void SetFaction(Faction newFaction) => faction = newFaction;
        /// <summary>The unit's role (from its template; Specialist if it has none).</summary>
        public UnitRole Role => template != null ? template.role : UnitRole.Specialist;
        public Side Side => side;

        /// <summary>Every soldier in the unit, living or dead.</summary>
        public IReadOnlyList<Soldier> Soldiers => soldiers;
        public IEnumerable<Soldier> LivingSoldiers => soldiers.Where(m => m != null && m.IsAlive);
        public Soldier Leader => leader;

        /// <summary>
        /// The weapon picked for this unit's volley (by the player, or the AI): only soldiers carrying it fire. Null: none
        /// picked. Set while aiming; cleared once the unit has shot or stops aiming.
        /// </summary>
        public WeaponTemplate PickedWeapon { get; set; }

        /// <summary>
        /// The weapons the unit's living soldiers carry (not those used through abilities), each once: the leader's first,
        /// and each soldier's primary weapon before their others. These are what the unit can pick to fire.
        /// </summary>
        public List<WeaponTemplate> CarriedWeapons
        {
            get
            {
                var list = new List<WeaponTemplate>();
                foreach (var s in LivingSoldiers.OrderBy(s => s == leader ? 0 : 1))
                {
                    var primary = s.PrimaryWeapon;
                    foreach (var w in s.Weapons.OrderBy(w => w == primary ? 0 : 1))
                        if (w != null && w.Template != null && !list.Contains(w.Template)) list.Add(w.Template);
                }
                return list;
            }
        }

        /// <summary>The living soldiers carrying this weapon.</summary>
        public List<Soldier> CarriersOf(WeaponTemplate weapon) =>
            LivingSoldiers.Where(s => s.Weapons.Any(w => w.Template == weapon)).ToList();

        /// <summary>The name this unit's soldiers call the weapon (their faction's name for it).</summary>
        public string WeaponName(WeaponTemplate weapon)
        {
            foreach (var s in LivingSoldiers)
                foreach (var w in s.Weapons)
                    if (w.Template == weapon) return w.Name;
            return weapon != null ? weapon.displayName : "";
        }
        public bool IsDestroyed => !LivingSoldiers.Any();

        // ---- Transports ----

        /// <summary>The unit aboard this transport (null if none).</summary>
        public Unit Passenger { get; private set; }

        /// <summary>The transport this unit is aboard (null if it's on the battlefield).</summary>
        public Unit Carrier { get; private set; }

        /// <summary>Aboard a transport: off the battlefield (hidden), but still part of the battle.</summary>
        public bool IsEmbarked => Carrier != null;

        /// <summary>The transport this unit has just got out of, until it finishes the move that takes it out (else null).</summary>
        public Unit DisembarkingFrom { get; set; }

        /// <summary><paramref name="unit"/> boards this transport: it's taken off the battlefield until it disembarks.</summary>
        public void Embark(Unit unit)
        {
            if (unit == null || unit == this || Passenger != null) return;
            Passenger = unit;
            unit.Carrier = this;
            unit.DisembarkingFrom = null;
            unit.gameObject.SetActive(false);
        }

        /// <summary>
        /// The unit aboard gets out: every soldier is placed inside the transport (at its leader's spot), back on the
        /// battlefield; keywords that wore off while they were aboard are removed. Returns the unit (null if none).
        /// </summary>
        public Unit Disembark()
        {
            var unit = Passenger;
            if (unit == null) return null;
            Passenger = null;
            unit.Carrier = null;
            var spot = leader != null ? leader.Position : transform.position;
            unit.gameObject.SetActive(true);
            foreach (var s in unit.LivingSoldiers)
            {
                s.transform.position = spot;
                s.OnTurnStarted(Turns.Phase);
            }
            unit.DisembarkingFrom = this;
            return unit;
        }

        /// <summary>Raised when command passes to a new soldier (old leader, result).</summary>
        public event Action<Soldier, SuccessionResult> LeaderChanged;

        private void Awake() => RefreshSoldiers();
        private void OnValidate() => RefreshSoldiers();
        private void OnTransformChildrenChanged() => RefreshSoldiers();

        /// <summary>Sets up a unit spawned from a template (see <see cref="UnitFactory"/>).</summary>
        public void Configure(UnitTemplate newTemplate, Side newSide, string newName)
        {
            template = newTemplate;
            side = newSide;
            displayName = string.IsNullOrEmpty(newName) ? (newTemplate != null ? newTemplate.displayName : "Unit") : newName;
        }

        /// <summary>
        /// Re-reads the Soldier children. The leader defaults to the first sergeant.
        /// Only this unit's own soldiers count: a soldier belongs to the nearest unit above it, so a unit placed
        /// inside another never shares soldiers with it (and command can never pass between units).
        /// </summary>
        public void RefreshSoldiers()
        {
            soldiers.Clear();
            soldiers.AddRange(GetComponentsInChildren<Soldier>(true).Where(s => s.GetComponentInParent<Unit>(true) == this));
            if (leader == null || !soldiers.Contains(leader))
                leader = soldiers.FirstOrDefault(m => m.IsSergeant) ?? soldiers.FirstOrDefault();
        }

        /// <summary>Called by <see cref="Soldier.Kill"/> before the soldier is removed from play.</summary>
        public void OnSoldierKilled(Soldier soldier, System.Random rng = null)
        {
            // A transport destroyed with a unit aboard: the unit is lost with it.
            if (Passenger != null && IsDestroyed)
            {
                var lost = Passenger;
                Passenger = null;
                foreach (var s in lost.LivingSoldiers.ToList()) s.Kill();
            }
            if (soldier != leader) return;
            var result = LeaderSuccession.ChooseSuccessor(soldier.Position,
                LivingSoldiers.Where(m => m != soldier), rng ?? GameRandom.Shared);
            var old = leader;
            leader = result.NewLeader;
            LeaderChanged?.Invoke(old, result);
        }

        /// <summary>Living soldiers (other than the leader) standing farther than cohesion range from the leader.</summary>
        public List<Soldier> OutOfCohesion()
        {
            if (leader == null) return new List<Soldier>();
            return LivingSoldiers.Where(m => m != leader
                                           && !MovementRules.IsWithinCohesion(leader.Position, m.Position, MovementRules.CohesionRangeFor(this))).ToList();
        }

        public bool IsInFormation() => OutOfCohesion().Count == 0;

        /// <summary>
        /// Every keyword held by the unit's living soldiers (inherent, gained, and granted by nearby terrain or auras),
        /// with the soldiers who have it. Ordered by how many soldiers have it, then by name.
        /// </summary>
        public List<(Keyword keyword, List<Soldier> soldiers)> KeywordSummary()
        {
            var byKeyword = new List<(Keyword keyword, List<Soldier> soldiers)>();
            foreach (var s in LivingSoldiers)
            foreach (var k in s.Keywords)
            {
                if (k == null) continue;
                int i = byKeyword.FindIndex(e => e.keyword.SameAs(k));
                if (i < 0) byKeyword.Add((k, new List<Soldier> { s }));
                else if (!byKeyword[i].soldiers.Contains(s)) byKeyword[i].soldiers.Add(s);
            }
            return byKeyword.OrderByDescending(e => e.soldiers.Count).ThenBy(e => e.keyword.displayName).ToList();
        }

#if UNITY_EDITOR
        // Debug view: cohesion range around the leader, and red rings on soldiers outside it.
        private void OnDrawGizmos()
        {
            if (leader == null || !leader.IsAlive) return;

            Handles.color = new Color(0.3f, 1f, 0.4f, 0.8f);
            Handles.DrawWireDisc(leader.Position + Vector3.up * 0.05f, Vector3.up, MovementRules.CohesionRangeFor(this));

            Handles.color = Color.red;
            foreach (var m in OutOfCohesion())
                Handles.DrawWireDisc(m.Position + Vector3.up * 0.05f, Vector3.up, m.Radius + 0.2f, 3f);
        }
#endif
    }
}
