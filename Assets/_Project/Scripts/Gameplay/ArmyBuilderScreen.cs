using System.Collections.Generic;
using System.Linq;
using Eldoria.Rules;
using Eldoria.Units;
using UnityEngine;

namespace Eldoria.Gameplay
{
    /// <summary>
    /// The army builder, shown when the player presses Play. First the player picks a faction, which decides the units
    /// they can take; then they pick up to 6 of those units and Confirm. The list is checked against the army rules
    /// (<see cref="ArmyRules"/>); a valid army goes to the battlefield, an invalid one says why.
    /// </summary>
    public class ArmyBuilderScreen
    {
        public enum Result { None, Back, Confirmed }

        private readonly UnitCatalog catalog;
        private readonly List<UnitTemplate> army = new List<UnitTemplate>();
        /// <summary>Each slot's choices (weapon swaps, equipment), alongside <see cref="army"/>.</summary>
        private readonly List<UnitLoadout> loadouts = new List<UnitLoadout>();
        private List<UnitTemplate> available = new List<UnitTemplate>();
        private readonly List<Faction> factions;
        private readonly Faction lastFaction;
        private readonly List<UnitTemplate> lastArmy;
        private readonly List<UnitLoadout> lastLoadouts;
        /// <summary>The slot being customized (-1: none).</summary>
        private int customizing = -1;
        private List<string> problems = new List<string>();
        private Vector2 scroll;
        private Vector2 armyScroll;
        private const float MinArmyListHeight = 150f;
        /// <summary>The height of the army list: fitted to fill its column (see DrawScreen).</summary>
        private float armyListHeight = 200f;
        private GUIStyle title, heading, body, small, good, bad, warn, stat, paragraph, button, bigButton, factionButton, textField;

        /// <summary>The Save or Load panel, if open.</summary>
        public enum FilePanel { None, Save, Load }
        public FilePanel OpenPanel { get; private set; }
        /// <summary>The name the army is saved under (the last one saved or loaded, by default).</summary>
        public string SaveName = "";
        /// <summary>What the last save, load or delete said (null if it worked, or nothing has been done).</summary>
        public string FileMessage { get; private set; }
        private List<SavedArmy> savedArmies = new List<SavedArmy>();
        private string confirmDelete;
        private Vector2 fileScroll;

        /// <summary>The chosen faction (null while the player is still choosing one).</summary>
        public Faction Faction { get; private set; }
        public IReadOnlyList<Faction> Factions => factions;
        public IReadOnlyList<UnitTemplate> Army => army;
        /// <summary>Each slot's weapon swaps and equipment, in the same order as <see cref="Army"/>.</summary>
        public IReadOnlyList<UnitLoadout> Loadouts => loadouts;
        /// <summary>The slot being customized, or -1.</summary>
        public int Customizing => customizing;
        /// <summary>The units the chosen faction can take (none until a faction is chosen).</summary>
        public IReadOnlyList<UnitTemplate> Available => available;
        /// <summary>
        /// The units shown in the builder's list: the available ones, less those hidden until one of their required
        /// Commanders is in the army (<see cref="UnitTemplate.onlyWithCommanders"/>).
        /// </summary>
        public List<UnitTemplate> Shown => available.Where(u => ArmyRules.IsUnlocked(army, u)).ToList();
        /// <summary>Why the last Confirm was refused (empty if it wasn't).</summary>
        public IReadOnlyList<string> Problems => problems;

        /// <summary>
        /// Shown instead of the faction choice when no faction can field an army: every army needs exactly 1 Commander, so a
        /// faction can only field one once it has a Commander unit.
        /// </summary>
        public const string NoArmiesMessage =
            "No faction has a Commander yet, so a battle can't be started.\n\n" +
            "Every army needs exactly 1 Commander: add a Commander unit to a faction and rebuild the unit catalog to play.";

        /// <summary>True if the faction can field a valid army: it has at least one Commander unit.</summary>
        public static bool FactionCanFieldArmy(UnitCatalog catalog, Faction faction) =>
            catalog != null && faction != null && catalog.UnitsFor(faction).Any(u => u.role == UnitRole.Commander);

        /// <summary>True if at least one faction can field a valid army (see <see cref="FactionCanFieldArmy"/>).</summary>
        public static bool CatalogCanFieldArmies(UnitCatalog catalog) =>
            catalog != null && catalog.Factions.Any(f => FactionCanFieldArmy(catalog, f));

        /// <summary>True if an army can be built and taken to battle (see <see cref="CatalogCanFieldArmies"/>).</summary>
        public bool CanFieldArmies => CatalogCanFieldArmies(catalog);

        /// <summary>How far along a faction is, e.g. "1 unit · no Commander yet" or "no units yet".</summary>
        public string FactionStatus(Faction faction)
        {
            int count = catalog != null ? catalog.UnitsFor(faction).Count() : 0;
            if (count == 0) return "no units yet";
            string units = count == 1 ? "1 unit" : $"{count} units";
            return FactionCanFieldArmy(catalog, faction) ? $"{units} available" : $"{units} · no Commander yet";
        }

        /// <param name="previousFaction">The faction of the player's last confirmed army, if any.</param>
        /// <param name="previousArmy">That army: the list starts from it if the same faction is chosen again.</param>
        /// <param name="previousLoadouts">That army's loadouts (same order).</param>
        public ArmyBuilderScreen(UnitCatalog catalog, Faction previousFaction = null, IEnumerable<UnitTemplate> previousArmy = null,
            IEnumerable<UnitLoadout> previousLoadouts = null)
        {
            this.catalog = catalog;
            factions = catalog != null ? catalog.Factions.ToList() : new List<Faction>();
            lastFaction = previousFaction;
            lastArmy = previousArmy?.Where(u => u != null).ToList();
            lastLoadouts = previousLoadouts?.ToList();
        }

        /// <summary>
        /// Chooses the faction: its units become the ones available, and the list starts from the player's last army
        /// for this faction, or the demo army (keeping only units the faction has).
        /// </summary>
        public void ChooseFaction(Faction faction)
        {
            Faction = faction;
            available = catalog != null ? catalog.UnitsFor(faction).ToList() : new List<UnitTemplate>();
            ClearList();
            bool resume = faction == lastFaction && lastArmy != null;
            var start = resume ? lastArmy : catalog != null ? catalog.defaultArmy : null;
            if (start != null)
                for (int i = 0; i < start.Count; i++)
                    if (ArmyRules.WhyCannotAdd(army, start[i], faction) == null)
                    {
                        army.Add(start[i]);
                        loadouts.Add(resume && lastLoadouts != null && i < lastLoadouts.Count && lastLoadouts[i] != null
                            ? lastLoadouts[i].Clone() : new UnitLoadout());
                    }
            problems.Clear();
        }

        private void ClearList()
        {
            army.Clear();
            loadouts.Clear();
            customizing = -1;
        }

        /// <summary>Back to choosing a faction (the list is rebuilt when one is chosen).</summary>
        public void ChangeFaction()
        {
            Faction = null;
            available = new List<UnitTemplate>();
            ClearList();
            problems.Clear();
        }

        /// <summary>Adds a unit to the next empty slot. Returns null if added; otherwise why not.</summary>
        public string Add(UnitTemplate unit)
        {
            if (Faction == null) return "Choose a faction first";
            string why = ArmyRules.WhyCannotAdd(army, unit, Faction);
            if (why == null)
            {
                army.Add(unit);
                loadouts.Add(new UnitLoadout());
            }
            problems.Clear();
            return why;
        }

        /// <summary>
        /// Removes a slot's unit. Removing a Commander also removes the units that need it (those only it unlocked: see
        /// <see cref="UnitTemplate.onlyWithCommanders"/>).
        /// </summary>
        public void RemoveAt(int slot)
        {
            if (slot >= 0 && slot < army.Count)
            {
                RemoveSlot(slot);
                for (int i = army.Count - 1; i >= 0; i--)
                    if (!ArmyRules.IsUnlocked(army, army[i])) RemoveSlot(i);
            }
            problems.Clear();
        }

        private void RemoveSlot(int slot)
        {
            army.RemoveAt(slot);
            loadouts.RemoveAt(slot);
            if (customizing == slot) customizing = -1;
            else if (customizing > slot) customizing--;
        }

        public void Clear()
        {
            ClearList();
            problems.Clear();
        }

        public void Randomize(System.Random rng)
        {
            ClearList();
            foreach (var u in ArmyRules.RandomArmy(available, rng))
            {
                army.Add(u);
                loadouts.Add(new UnitLoadout());
            }
            problems.Clear();
        }

        // ------------------------------------------------------------------ Saving and loading (army files)

        /// <summary>
        /// Saves the list as an army file named <paramref name="name"/> (replacing one of that name; see <see cref="ArmyFiles"/>).
        /// Returns null if saved; otherwise why not.
        /// </summary>
        public string SaveArmy(string name)
        {
            FileMessage = ArmyFiles.Save(name, Faction, army, loadouts);
            if (FileMessage == null) SaveName = ArmyFiles.CleanName(name);
            return FileMessage;
        }

        /// <summary>
        /// Replaces the list with a saved army, switching to its faction. Returns null if loaded; otherwise why not (the list
        /// is left as it was). The loaded list is checked, so <see cref="Problems"/> says if it no longer fits the rules
        /// (e.g. after a unit's Supply Cost changed).
        /// </summary>
        public string LoadArmy(string path)
        {
            if (!ArmyFiles.TryLoad(path, catalog, out var faction, out var units, out var unitLoadouts, out var error))
                return FileMessage = error;
            if (!factions.Contains(faction)) return FileMessage = $"{faction.displayName} isn't in this game";
            var missing = units.FirstOrDefault(u => !faction.Has(u));
            if (missing != null) return FileMessage = $"{missing.displayName} isn't available to {faction.displayName}";
            Faction = faction;
            available = catalog.UnitsFor(faction).ToList();
            ClearList();
            army.AddRange(units);
            loadouts.AddRange(unitLoadouts);
            problems = ArmyRules.Problems(army, Faction);
            SaveName = ArmyFiles.Read(path, out _)?.name ?? SaveName;
            FileMessage = null;
            return null;
        }

        /// <summary>Deletes a saved army file. Returns null if deleted; otherwise why not.</summary>
        public string DeleteSavedArmy(string path)
        {
            FileMessage = ArmyFiles.Delete(path);
            RefreshSavedArmies();
            return FileMessage;
        }

        /// <summary>Opens the Save or Load panel (or closes it, with None).</summary>
        public void OpenFilePanel(FilePanel panel)
        {
            OpenPanel = panel;
            FileMessage = null;
            confirmDelete = null;
            if (panel == FilePanel.Save && ArmyFiles.CleanName(SaveName).Length == 0)
                SaveName = Faction != null ? $"{Faction.displayName} army" : "My army";
            if (panel == FilePanel.Load) RefreshSavedArmies();
        }

        /// <summary>The saved armies, as the Load panel lists them (most recent first).</summary>
        public IReadOnlyList<SavedArmy> SavedArmies => savedArmies;

        private void RefreshSavedArmies() => savedArmies = ArmyFiles.List(catalog);

        // ------------------------------------------------------------------ Customizing (weapons and equipment)

        /// <summary>
        /// The soldier types in a slot's unit with choices of their own: weapon swaps, equipment to give, or (unless the unit
        /// swaps equipment as a whole, see <see cref="UnitEquipmentSwaps"/>) equipment swaps. Leader first.
        /// </summary>
        public List<SoldierTemplate> CustomizableSoldiers(int slot)
        {
            if (slot < 0 || slot >= army.Count) return new List<SoldierTemplate>();
            bool wholeUnit = army[slot].equipmentSwapsForWholeUnit;
            return army[slot].Roster().Distinct().Where(s => s != null &&
                (s.weaponOptions.Any(o => o != null && o.IsValid) || s.equipmentOptions.Any(e => e != null)
                 || (!wholeUnit && s.equipmentSwaps.Any(o => o != null && o.IsValid)))).ToList();
        }

        /// <summary>
        /// For a unit that swaps equipment as a whole (e.g. the ISF Rifle Squad): each piece of standard equipment it can swap,
        /// with the choices, once for the unit. Empty for other units.
        /// </summary>
        public List<EquipmentOption> UnitEquipmentSwaps(int slot)
        {
            if (slot < 0 || slot >= army.Count || !army[slot].equipmentSwapsForWholeUnit) return new List<EquipmentOption>();
            return army[slot].Roster().Distinct().Where(s => s != null).SelectMany(s => s.equipmentSwaps)
                .Where(o => o != null && o.IsValid).GroupBy(o => o.equipment).Select(g => g.First()).ToList();
        }

        /// <summary>The Supply Cost of the units in the list.</summary>
        public int SupplyTotal => army.Where(u => u != null).Sum(u => u.supplyCost);

        public bool CanCustomize(int slot) => CustomizableSoldiers(slot).Count > 0 || UnitEquipmentSwaps(slot).Count > 0;

        /// <summary>Opens the customize panel for a slot (or closes it with -1).</summary>
        public void Customize(int slot) => customizing = slot >= 0 && CanCustomize(slot) ? slot : -1;

        /// <summary>
        /// Every soldier of this type in the slot's unit carries <paramref name="choice"/> instead of <paramref name="weapon"/>
        /// (choose the weapon itself to undo the swap). Null if done; otherwise why not.
        /// </summary>
        public string SetWeapon(int slot, SoldierTemplate soldier, WeaponTemplate weapon, WeaponTemplate choice)
        {
            if (slot < 0 || slot >= army.Count) return "No such slot";
            if (soldier == null || !army[slot].Roster().Contains(soldier)) return "That soldier isn't in this unit";
            var option = soldier.weaponOptions.FirstOrDefault(o => o != null && o.weapon == weapon);
            if (option == null) return $"{soldier.displayName}'s {weapon?.displayName ?? "weapon"} can't be swapped";
            var swaps = loadouts[slot].For(soldier).Swaps;
            if (choice == null || choice == weapon) { swaps.Remove(weapon); return null; }
            if (!option.alternatives.Contains(choice)) return $"{weapon.displayName} can't be swapped for {choice.displayName}";
            swaps[weapon] = choice;
            problems.Clear();
            return null;
        }

        /// <summary>
        /// Every soldier of this type in the slot's unit carries <paramref name="choice"/> instead of their standard
        /// <paramref name="item"/> (choose the item itself to undo the swap). Null if done; otherwise why not.
        /// </summary>
        public string SetEquipmentSwap(int slot, SoldierTemplate soldier, Equipment item, Equipment choice)
        {
            if (slot < 0 || slot >= army.Count) return "No such slot";
            if (soldier == null || !army[slot].Roster().Contains(soldier)) return "That soldier isn't in this unit";
            var option = soldier.equipmentSwaps.FirstOrDefault(o => o != null && o.equipment == item);
            if (option == null) return $"{soldier.displayName}'s {item?.displayName ?? "equipment"} can't be swapped";
            if (choice != null && choice != item && !option.alternatives.Contains(choice)) return $"{item.displayName} can't be swapped for {choice.displayName}";
            // A unit that swaps equipment as a whole: every soldier type with this swap takes the same choice.
            var types = army[slot].equipmentSwapsForWholeUnit
                ? army[slot].Roster().Distinct().Where(s => s != null && s.equipmentSwaps.Any(o => o != null && o.equipment == item)).ToList()
                : new List<SoldierTemplate> { soldier };
            foreach (var t in types)
            {
                var swaps = loadouts[slot].For(t).EquipmentSwaps;
                if (choice == null || choice == item) swaps.Remove(item);
                else if (t.equipmentSwaps.Any(o => o != null && o.equipment == item && o.alternatives.Contains(choice))) swaps[item] = choice;
            }
            problems.Clear();
            return null;
        }

        /// <summary>
        /// For a unit that swaps equipment as a whole: every soldier in it carries <paramref name="choice"/> instead of their
        /// standard <paramref name="item"/> (choose the item itself to undo). Null if done; otherwise why not.
        /// </summary>
        public string SetUnitEquipmentSwap(int slot, Equipment item, Equipment choice)
        {
            if (slot < 0 || slot >= army.Count) return "No such slot";
            var soldier = army[slot].Roster().FirstOrDefault(s => s != null && s.equipmentSwaps.Any(o => o != null && o.equipment == item));
            if (soldier == null) return $"{army[slot].displayName}'s {item?.displayName ?? "equipment"} can't be swapped";
            return SetEquipmentSwap(slot, soldier, item, choice);
        }

        /// <summary>What a slot's unit carries in place of <paramref name="item"/> (the item itself if it isn't swapped).</summary>
        public Equipment ChosenEquipment(int slot, Equipment item)
        {
            if (slot < 0 || slot >= army.Count) return item;
            foreach (var s in army[slot].Roster().Distinct())
            {
                var l = loadouts[slot].Get(s);
                if (l != null && l.EquipmentSwaps.ContainsKey(item)) return l.SwapEquipment(item);
            }
            return item;
        }

        /// <summary>Gives (or takes away) a piece of equipment to every soldier of this type in the slot's unit. Null if done; otherwise why not.</summary>
        public string SetEquipment(int slot, SoldierTemplate soldier, Equipment item, bool given)
        {
            if (slot < 0 || slot >= army.Count) return "No such slot";
            if (soldier == null || !army[slot].Roster().Contains(soldier)) return "That soldier isn't in this unit";
            if (item == null || !soldier.equipmentOptions.Contains(item)) return $"{soldier.displayName} can't be given {item?.displayName ?? "that"}";
            var gear = loadouts[slot].For(soldier).Equipment;
            if (given && !gear.Contains(item)) gear.Add(item);
            if (!given) gear.Remove(item);
            problems.Clear();
            return null;
        }

        /// <summary>Checks the list. True if it's a valid army; otherwise <see cref="Problems"/> says why.</summary>
        public bool Confirm()
        {
            problems = Faction == null ? new List<string> { "Choose a faction first." } : ArmyRules.Problems(army, Faction);
            return problems.Count == 0;
        }

        // ------------------------------------------------------------------ Drawing

        public Result Draw()
        {
            InitStyles();
            bool panelOpen = OpenPanel != FilePanel.None;
            var result = DrawScreen();
            if (OpenPanel != FilePanel.None)
            {
                float w = Mathf.Min(620f, Screen.width - 40f), h = Mathf.Min(OpenPanel == FilePanel.Save ? 300f : 560f, Screen.height - 40f);
                var rect = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
                if (Event.current.type == EventType.Repaint)
                {
                    // The builder dimmed behind the panel, and a solid panel (the default window is see-through).
                    var old = GUI.color;
                    GUI.color = new Color(0f, 0f, 0f, 0.65f);
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                    GUI.color = new Color(0.09f, 0.1f, 0.12f, 1f);
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                    GUI.color = old;
                }
                GUI.ModalWindow(0x4152, rect, DrawFilePanel, OpenPanel == FilePanel.Save ? "Save army" : "Load army");
            }
            return panelOpen ? Result.None : result;
        }

        private Result DrawScreen()
        {
            if (Faction == null) return DrawFactionChoice();
            var result = Result.None;
            float w = Mathf.Min(1280f, Screen.width - 40f), h = Mathf.Min(820f, Screen.height - 40f);
            var area = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUILayout.BeginArea(area);

            GUILayout.Label("BUILD YOUR ARMY", title);
            GUILayout.BeginHorizontal();
            GUILayout.Label("", GUILayout.Width(36f), GUILayout.Height(24f));
            FactionMark(GUILayoutUtility.GetLastRect(), Faction);
            GUILayout.Label(Faction.displayName, heading);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Change faction", button, GUILayout.Width(160f), GUILayout.Height(30f))) ChangeFaction();
            GUILayout.EndHorizontal();
            if (Faction == null) { GUILayout.EndArea(); return Result.None; }
            GUILayout.Label($"Supply Cap {ArmyRules.SupplyCap} · exactly 1 Commander · any number of other units", small);
            GUILayout.Space(10f);

            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));   // both columns run to the bottom

            // --- Available units ---
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(w * 0.55f));
            if (customizing >= 0 && customizing < army.Count) DrawCustomize(customizing);
            else
            {
                GUILayout.Label("Available units", heading);
                scroll = GUILayout.BeginScrollView(scroll);
                foreach (var unit in Shown) DrawUnitEntry(unit);
                GUILayout.EndScrollView();
            }
            GUILayout.EndVertical();

            // --- The army ---
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandHeight(true));
            var supplyStyle = SupplyTotal > ArmyRules.SupplyCap ? bad : heading;
            GUILayout.Label($"Your army ({army.Count} unit{(army.Count == 1 ? "" : "s")})", heading);
            GUILayout.Label($"Supply {SupplyTotal} / {ArmyRules.SupplyCap}", supplyStyle);
            int remove = -1;   // applied after drawing, so every unit is drawn the same way this frame
            // The list fills the column's height (down to the problems and buttons), so most armies show without scrolling:
            // its height is fitted to the column after each repaint (see the end of the column).
            armyScroll = GUILayout.BeginScrollView(armyScroll, GUILayout.Height(armyListHeight));
            if (army.Count == 0) GUILayout.Label("— empty: add a Commander first —", small);
            for (int i = 0; i < army.Count; i++)
            {
                GUILayout.BeginHorizontal(GUI.skin.box, GUILayout.MinHeight(44f));
                string summary = loadouts[i].Describe(w => WeaponStats.For(w, Faction).Name);
                GUILayout.Label($"{i + 1}. {army[i].displayName}  ({army[i].supplyCost})\n    {army[i].role.DisplayName()}" +
                                (summary.Length > 0 ? $"\n    <size=11>{summary}</size>" : ""), body);
                if (CanCustomize(i) && GUILayout.Button(customizing == i ? "Done" : "Customize", button, GUILayout.Width(100f)))
                    Customize(customizing == i ? -1 : i);
                if (GUILayout.Button("Remove", button, GUILayout.Width(90f))) remove = i;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (remove >= 0) RemoveAt(remove);

            GUILayout.Space(8f);
            var current = ArmyRules.Problems(army);
            if (problems.Count > 0) foreach (var p in problems) GUILayout.Label(p, bad);
            else if (current.Count > 0) foreach (var p in current) GUILayout.Label(p, small);
            else GUILayout.Label("Your army is ready.", good);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Clear", button, GUILayout.Height(36f))) Clear();
            if (GUILayout.Button("Random", button, GUILayout.Height(36f))) Randomize(Core.GameRandom.Shared);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = army.Count > 0;
            if (GUILayout.Button("Save army", button, GUILayout.Height(36f))) OpenFilePanel(FilePanel.Save);
            GUI.enabled = true;
            if (GUILayout.Button("Load army", button, GUILayout.Height(36f))) OpenFilePanel(FilePanel.Load);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Back", bigButton, GUILayout.Height(50f))) result = Result.Back;
            if (GUILayout.Button("Confirm army", bigButton, GUILayout.Height(50f)) && Confirm()) result = Result.Confirmed;
            GUILayout.EndHorizontal();
            float contentBottom = Event.current.type == EventType.Repaint ? GUILayoutUtility.GetLastRect().yMax : 0f;
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                // Grow (or shrink) the list by the space left at the bottom of the column, for the next frame.
                float slack = GUILayoutUtility.GetLastRect().yMax - 8f - contentBottom;
                if (Mathf.Abs(slack) > 1f) armyListHeight = Mathf.Max(MinArmyListHeight, armyListHeight + slack);
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            return result;
        }

        /// <summary>
        /// The customize panel for a slot: for each soldier type with options, its weapon and equipment swaps (one button per
        /// choice, the chosen one marked) and its equipment (toggles). Changes apply to every soldier of that type in the unit.
        /// </summary>
        private void DrawCustomize(int slot)
        {
            var unit = army[slot];
            GUILayout.Label($"Customize: {unit.displayName} (slot {slot + 1})", heading);
            GUILayout.Label("Choices apply to every soldier of that type in the unit.", small);
            scroll = GUILayout.BeginScrollView(scroll);
            var unitSwaps = UnitEquipmentSwaps(slot);
            if (unitSwaps.Count > 0)
            {
                // One choice for the whole unit.
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"Whole {(unit.Size > 1 ? "unit" : "soldier")} (×{unit.Size})", heading);
                foreach (var option in unitSwaps)
                {
                    var chosen = ChosenEquipment(slot, option.equipment);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{option.equipment.displayName}:", body, GUILayout.Width(170f));
                    foreach (var e in new[] { option.equipment }.Concat(option.alternatives.Where(a => a != null && a != option.equipment)))
                    {
                        bool on = GUILayout.Toggle(chosen == e, e.displayName, button, GUILayout.Height(30f));
                        if (on && chosen != e) SetUnitEquipmentSwap(slot, option.equipment, e);
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }
            foreach (var soldier in CustomizableSoldiers(slot))
            {
                int count = unit.Roster().Count(s => s == soldier);
                var current = loadouts[slot].Get(soldier);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(count > 1 ? $"{soldier.displayName} (×{count})" : soldier.displayName, heading);
                foreach (var option in soldier.weaponOptions.Where(o => o != null && o.IsValid))
                {
                    var chosen = current != null ? current.Swap(option.weapon) : option.weapon;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{WeaponStats.For(option.weapon, Faction).Name}:", body, GUILayout.Width(170f));
                    foreach (var w in new[] { option.weapon }.Concat(option.alternatives.Where(a => a != null && a != option.weapon)))
                    {
                        bool on = GUILayout.Toggle(chosen == w, WeaponStats.For(w, Faction).Name, button, GUILayout.Height(30f));
                        if (on && chosen != w) SetWeapon(slot, soldier, option.weapon, w);
                    }
                    GUILayout.EndHorizontal();
                }
                foreach (var option in soldier.equipmentSwaps.Where(o => o != null && o.IsValid && !unit.equipmentSwapsForWholeUnit))
                {
                    var chosen = current != null ? current.SwapEquipment(option.equipment) : option.equipment;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{option.equipment.displayName}:", body, GUILayout.Width(170f));
                    foreach (var e in new[] { option.equipment }.Concat(option.alternatives.Where(a => a != null && a != option.equipment)))
                    {
                        bool on = GUILayout.Toggle(chosen == e, e.displayName, button, GUILayout.Height(30f));
                        if (on && chosen != e) SetEquipmentSwap(slot, soldier, option.equipment, e);
                    }
                    GUILayout.EndHorizontal();
                }
                foreach (var item in soldier.equipmentOptions.Where(e => e != null))
                {
                    bool has = current != null && current.Equipment.Contains(item);
                    bool on = GUILayout.Toggle(has, $" {item.displayName}" + (string.IsNullOrEmpty(item.description) ? "" : $" — {item.description}"), body);
                    if (on != has) SetEquipment(slot, soldier, item, on);
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Done", button, GUILayout.Height(32f))) Customize(-1);
        }

        /// <summary>
        /// One unit in the list: name, role and size with its Add button, then its stats (soldiers, weapons, abilities,
        /// keywords) and a paragraph on how it plays and what it does in an army.
        /// </summary>
        private void DrawUnitEntry(UnitTemplate unit)
        {
            GUILayout.BeginVertical(GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(unit.displayName, heading);
            string unique = ArmyRules.IsUnique(unit) ? " · one per army" : "";
            GUILayout.Label($"{unit.role.DisplayName()}{unique} · {unit.Size} soldier{(unit.Size == 1 ? "" : "s")} · Supply Cost {unit.supplyCost}", body);
            if (unit.NeedsCommander) GUILayout.Label($"Only with {ArmyRules.RequiredCommandersText(unit)}", warn);
            GUILayout.EndVertical();
            string why = ArmyRules.WhyCannotAdd(army, unit, Faction);
            GUI.enabled = why == null;
            if (GUILayout.Button(why == null ? "Add" : "—", button, GUILayout.Width(80f), GUILayout.Height(40f))) Add(unit);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (why != null) GUILayout.Label(why, warn);

            GUILayout.Space(4f);
            foreach (var line in UnitInfo.SoldierLines(unit, Faction)) GUILayout.Label(line, stat);
            foreach (var line in UnitInfo.WeaponLines(unit, Faction)) GUILayout.Label("<b>Weapon:</b> " + line, stat);
            foreach (var line in UnitInfo.AbilityLines(unit)) GUILayout.Label("<b>Ability:</b> " + line, stat);
            string keywords = UnitInfo.SharedKeywords(unit);
            if (keywords.Length > 0) GUILayout.Label("<b>Keywords:</b> " + keywords, stat);

            if (!string.IsNullOrEmpty(unit.description))
            {
                GUILayout.Space(4f);
                GUILayout.Label(unit.description, paragraph);
            }
            GUILayout.EndVertical();
            GUILayout.Space(4f);
        }

        /// <summary>The first step: choose a faction.</summary>
        private Result DrawFactionChoice()
        {
            var result = Result.None;
            float w = Mathf.Min(700f, Screen.width - 40f), h = Mathf.Min(560f, Screen.height - 40f);
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h));
            GUILayout.Label("CHOOSE YOUR FACTION", title);
            if (!CanFieldArmies)
            {
                GUILayout.Space(24f);
                GUILayout.Label(NoArmiesMessage, bad);
                // The factions are listed (greyed out) with how far along they are.
                GUILayout.Space(16f);
                GUI.enabled = false;
                foreach (var faction in factions)
                {
                    GUILayout.Button($"{faction.displayName}\n<size=14>{FactionStatus(faction)}</size>", factionButton, GUILayout.Height(78f));
                    FactionMark(ButtonMarkRect(GUILayoutUtility.GetLastRect()), faction);
                    GUILayout.Space(8f);
                }
                GUI.enabled = true;
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Back", bigButton, GUILayout.Height(50f))) result = Result.Back;
                GUILayout.EndArea();
                return result;
            }
            GUILayout.Label("Your faction decides which units and commanders you can take.", small);
            GUILayout.Space(16f);
            foreach (var faction in factions)
            {
                // A faction that can't field an army yet (no Commander, e.g. one with no units) is shown greyed out.
                GUI.enabled = FactionCanFieldArmy(catalog, faction);
                if (GUILayout.Button($"{faction.displayName}\n<size=14>{FactionStatus(faction)}</size>", factionButton, GUILayout.Height(78f)))
                    ChooseFaction(faction);
                FactionMark(ButtonMarkRect(GUILayoutUtility.GetLastRect()), faction);
                GUI.enabled = true;
                GUILayout.Space(8f);
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Load a saved army", button, GUILayout.Height(40f))) OpenFilePanel(FilePanel.Load);
            GUILayout.Space(8f);
            if (GUILayout.Button("Back", bigButton, GUILayout.Height(50f))) result = Result.Back;
            GUILayout.EndArea();
            return result;
        }

        /// <summary>The Save panel (a name, Save, Cancel) or the Load panel (the saved armies: Load or Delete each).</summary>
        private void DrawFilePanel(int id)
        {
            GUILayout.Space(6f);
            if (OpenPanel == FilePanel.Save)
            {
                GUILayout.Label("Name", heading);
                SaveName = GUILayout.TextField(SaveName ?? "", ArmyFiles.MaxNameLength, textField, GUILayout.Height(32f));
                string clean = ArmyFiles.CleanName(SaveName);
                if (clean.Length > 0 && ArmyFiles.Exists(clean)) GUILayout.Label($"An army called \"{clean}\" is already saved: saving replaces it.", warn);
                GUILayout.Label($"{army.Count} unit{(army.Count == 1 ? "" : "s")} · Supply {SupplyTotal} / {ArmyRules.SupplyCap} · {Faction?.displayName}", small);
                if (FileMessage != null) GUILayout.Label(FileMessage, bad);
                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Cancel", button, GUILayout.Height(40f))) OpenFilePanel(FilePanel.None);
                GUI.enabled = clean.Length > 0;
                bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
                if ((GUILayout.Button(ArmyFiles.Exists(clean) ? "Replace" : "Save", bigButton, GUILayout.Height(40f)) || (enter && clean.Length > 0))
                    && SaveArmy(clean) == null) OpenFilePanel(FilePanel.None);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                return;
            }

            GUILayout.Label($"Saved armies are kept in {ArmyFiles.Folder}. Army files can be shared: copy one into that folder to load it.", small);
            fileScroll = GUILayout.BeginScrollView(fileScroll);
            if (savedArmies.Count == 0) GUILayout.Label("No saved armies yet. Build an army and press Save army.", small);
            foreach (var saved in savedArmies)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.BeginVertical();
                GUILayout.Label(saved.Name, heading);
                if (saved.Error != null) GUILayout.Label(saved.Error, bad);
                else GUILayout.Label($"{saved.FactionName} · {saved.UnitCount} unit{(saved.UnitCount == 1 ? "" : "s")} · saved {saved.Saved:d MMM yyyy HH:mm}", small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                GUI.enabled = saved.Error == null;
                if (GUILayout.Button("Load", button, GUILayout.Width(90f), GUILayout.Height(34f)) && LoadArmy(saved.Path) == null)
                    OpenFilePanel(FilePanel.None);
                GUI.enabled = true;
                bool confirming = confirmDelete == saved.Path;
                if (GUILayout.Button(confirming ? "Really?" : "Delete", button, GUILayout.Width(90f), GUILayout.Height(34f)))
                {
                    if (confirming) { DeleteSavedArmy(saved.Path); confirmDelete = null; GUILayout.EndHorizontal(); break; }
                    confirmDelete = saved.Path;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (FileMessage != null) GUILayout.Label(FileMessage, bad);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Open folder", button, GUILayout.Height(40f)))
            {
                try { System.IO.Directory.CreateDirectory(ArmyFiles.Folder); Application.OpenURL("file:///" + ArmyFiles.Folder.Replace('\\', '/')); }
                catch (System.Exception e) { FileMessage = $"Couldn't open the folder: {e.Message}"; }
            }
            if (GUILayout.Button("Close", bigButton, GUILayout.Height(40f))) OpenFilePanel(FilePanel.None);
            GUILayout.EndHorizontal();
        }

        /// <summary>Where a faction button shows its flag: at the left, 3:2, with a margin.</summary>
        private static Rect ButtonMarkRect(Rect b)
        {
            float h = b.height - 24f;
            return new Rect(b.x + 14f, b.y + 12f, h * 1.5f, h);
        }

        /// <summary>
        /// The faction's flag in a 3:2 rect, framed (only drawn on Repaint). A faction without a flag shows a square of
        /// its colour instead, centred in the rect.
        /// </summary>
        private static void FactionMark(Rect rect, Faction faction)
        {
            if (faction == null || Event.current.type != EventType.Repaint) return;
            if (faction.flag == null)
            {
                Swatch(new Rect(rect.center.x - rect.height / 2f, rect.y, rect.height, rect.height), faction.color);
                return;
            }
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), Texture2D.whiteTexture);
            GUI.color = GUI.enabled ? Color.white : new Color(1f, 1f, 1f, 0.5f); // greyed-out factions: faded
            GUI.DrawTexture(rect, faction.flag, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>A square of the faction's colour (only drawn on Repaint, so it never disturbs the layout).</summary>
        private static void Swatch(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void InitStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(0.95f, 0.78f, 0.3f);
            heading = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, richText = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            small.normal.textColor = new Color(0.75f, 0.77f, 0.82f);
            good = new GUIStyle(body);
            good.normal.textColor = new Color(0.45f, 0.9f, 0.5f);
            stat = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, richText = true };
            stat.normal.textColor = new Color(0.82f, 0.84f, 0.88f);
            paragraph = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, fontStyle = FontStyle.Italic };
            paragraph.normal.textColor = new Color(0.93f, 0.9f, 0.82f);
            warn = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            warn.normal.textColor = new Color(1f, 0.7f, 0.35f);
            bad = new GUIStyle(body) { fontStyle = FontStyle.Bold };
            bad.normal.textColor = new Color(1f, 0.4f, 0.35f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 15 };
            bigButton = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold, richText = true };
            // Faction buttons: the name is centred in the space right of the flag (see ButtonMarkRect).
            textField = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleLeft };
            factionButton = new GUIStyle(bigButton);
            factionButton.padding = new RectOffset(110, 16, bigButton.padding.top, bigButton.padding.bottom);
        }
    }
}
