using System.Collections.Generic;
using System.Linq;
using Eldoria.Units;
using UnityEditor;
using UnityEngine;

namespace Eldoria.EditorTools
{
    /// <summary>
    /// Editor helpers for the game's data:
    ///   Keywords: every keyword asset (Data/Keywords) + the keyword library (Resources/KeywordLibrary)
    ///   Unit catalog: Resources/UnitCatalog, listing every unit template in Data/Units and every faction in Data/Factions
    ///   Factions: the game's factions (Data/Factions), created if missing (see FactionNames)
    ///   SpawnUnit: places a unit from a template in the open scene
    /// There are no units yet: add UnitTemplate assets (with their SoldierTemplates in Data/Soldiers) to Data/Units and
    /// to their factions' unit lists, then run Bellum Aethereum > Rebuild Unit Catalog so the army builder lists them.
    /// </summary>
    public static class SquadBuilder
    {
        private const string Root = "Assets/_Project";
        private const string DataDir = Root + "/Data";
        private const string MaterialDir = Root + "/Materials";

        /// <summary>The factions (Data/Factions), in the order the army builder shows them: file name, display name, colour.</summary>
        public static readonly (string file, string name, Color color)[] FactionNames =
        {
            ("Humanity", "International Space Force of Humanity", new Color(0.667f, 0.667f, 0.667f)),             // grey (#aaaaaa)
            ("DraconisImperialis", "Imperial Army of The Draconis Imperialis", new Color(0.55f, 0.09f, 0.11f)),   // imperial crimson
            ("Rask", "Most Holy Army of The Rask Divine Collective", new Color(0.66f, 0.48f, 0.18f)),             // liturgical ochre/bronze
            ("SphinxianRepublic", "Sphinxian Republic", new Color(0.45f, 0.25f, 0.62f)),                       // psionic violet
        };

        /// <summary>
        /// Creates any missing faction from <see cref="FactionNames"/> (existing ones keep their Inspector edits: units,
        /// weapon changes and names). Returns them in table order.
        /// </summary>
        public static List<Faction> EnsureFactions()
        {
            EnsureFolder(Root, "Data");
            EnsureFolder(DataDir, "Factions");
            return FactionNames.Select(f => GetOrCreate<Faction>($"{DataDir}/Factions/{f.file}.asset", a =>
            {
                a.displayName = f.name;
                a.color = f.color;
            }, a =>
            {
                // The flag (Textures/Flags/<file>.png) is assigned if the faction has none yet.
                if (a.flag == null) a.flag = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FlagDir}/{f.file}.png");
            })).ToList();
        }

        /// <summary>Where the faction flags live (one PNG per faction, named after its asset file).</summary>
        public const string FlagDir = Root + "/Textures/Flags";

        // ------------------------------------------------------------------ International Space Force of Humanity

        /// <summary>
        /// ISF Rifle Squad (Infantry, ISF): 1 ISF Rifleman Sergeant (leader) + 9 ISF Riflemen.
        ///   ISF Rifleman: Health 5, Armor 2, Accuracy 75%, Move 10 m; Biological; Frag Grenade; Assault Rifle.
        ///   ISF Rifleman Sergeant: the same, plus a Pistol.
        /// (From the original Eldoria's Trooper and Sergeant, with Armor 2.) Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureIsfRifleSquad(Faction isf, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            var pistol = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Pistol.asset");
            var grenade = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/FragGrenade.asset");
            GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/{name}.prefab");
            EnsureEquipment();
            var grenadeItem = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/FragGrenade.asset");
            var medkit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/Medkit.asset");
            var repairKit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/RepairKit.asset");

            // Each soldier carries a Frag Grenade as standard equipment (rather than as an ability of their own), which the
            // army builder lets them swap for a Medkit or a Repair Kit. Applied to older assets too, where the grenade was an
            // ability.
            void GrenadeAsEquipment(SoldierTemplate s)
            {
                s.abilities.Remove(grenade);
                if (!s.equipment.Contains(grenadeItem)) s.equipment.Add(grenadeItem);
                if (!s.equipmentSwaps.Any(o => o != null && o.equipment == grenadeItem))
                    s.equipmentSwaps.Add(new EquipmentOption { equipment = grenadeItem, alternatives = new List<Equipment> { medkit, repairKit } });
            }

            var rifleman = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IsfRifleman.asset", s =>
            {
                s.displayName = "ISF Rifleman";
                s.health = 5; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;
                s.keywords = new List<Keyword> { keywords["Biological"] };
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate> { rifle };
                s.primaryWeapon = rifle;
                s.prefab = Model("Trooper");
            }, GrenadeAsEquipment);
            var sergeant = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IsfRiflemanSergeant.asset", s =>
            {
                s.displayName = "ISF Rifleman Sergeant";
                s.health = 5; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;
                s.keywords = new List<Keyword> { keywords["Biological"] };
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate> { rifle, pistol };
                s.primaryWeapon = rifle;
                s.prefab = Model("Sergeant");
            }, GrenadeAsEquipment);
            var squad = GetOrCreate<UnitTemplate>($"{DataDir}/Units/IsfRifleSquad.asset", u =>
            {
                u.displayName = "ISF Rifle Squad";
                u.role = UnitRole.Infantry;
                u.description = "The backbone of the ISF: an ISF Rifleman Sergeant and nine ISF Riflemen (5 health, Armor Level 2, 75% accuracy). Every soldier carries an Assault Rifle (4 damage, penetration 1, 20 m), and the Sergeant a Pistol as well. Each carries a Frag Grenade, so the squad can throw one as its action, any turn (a 2.5 m blast, thrown up to 10 m; 5 damage, penetration 0, so it only hurts lightly armored soldiers). In Customize, the whole squad can swap its Frag Grenades for Medkits (heal a Biological soldier within 5 m for 5) or Repair Kits (repair a Mechanical soldier within 5 m for 10): one choice, for every soldier. Ten soldiers take a lot of killing, but at 10 m a move the squad is best at holding ground and trading fire. Infantry can be taken more than once.";
                u.leader = sergeant;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = rifleman, count = 9 } };
            }, u => u.equipmentSwapsForWholeUnit = true);   // one grenade swap for the whole squad
            if (!isf.units.Contains(squad))
            {
                isf.units.Add(squad);
                EditorUtility.SetDirty(isf);
            }
            return squad;
        }

        /// <summary>
        /// Heavy Weapons Team (Heavy Support, ISF), based on the original Eldoria's Machine Gun Team: 1 ISF Rifleman
        /// Sergeant (Pistol) + 3 ISF Riflemen (Assault Rifle, Pistol) + 1 ISF Heavy Weapons (Machine Gun: Damage 5, Shots 10,
        /// Penetration 1, 20 m, Deployed; can swap it for a Rocket Launcher: Damage 5, Shots 1, Penetration 5, 50 m, Manual
        /// Load; or a Flamethrower: Damage 10, Shots 3, no penetration value, 10 m, Incendiary, Unstable). All Health 5,
        /// Armor 2, Accuracy 75%, Move 10 m, Biological; no Frag Grenade. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureHeavyWeaponsTeam(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var pistol = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Pistol.asset");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            var mg = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/MachineGun.asset");
            var rockets = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/RocketLauncher.asset");
            var flamer = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Flamethrower.asset");
            GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/{name}.prefab");

            void Stats(SoldierTemplate s)
            {
                s.health = 5; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;
                s.keywords = new List<Keyword> { keywords["Biological"] };
                s.abilities = new List<Ability>();
            }

            var sergeant = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/HeavyWeaponsSergeant.asset", s =>
            {
                s.displayName = "ISF Rifleman Sergeant";
                Stats(s);
                s.weapons = new List<WeaponTemplate> { pistol };
                s.primaryWeapon = pistol;
                s.prefab = Model("Sergeant");
            });
            var rifleman = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/HeavyWeaponsRifleman.asset", s =>
            {
                s.displayName = "ISF Rifleman";
                Stats(s);
                s.weapons = new List<WeaponTemplate> { rifle, pistol };
                s.primaryWeapon = rifle;
                s.prefab = Model("Trooper");
            });
            var gunner = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IsfHeavyWeapons.asset", s =>
            {
                s.displayName = "ISF Heavy Weapons";
                Stats(s);
                s.weapons = new List<WeaponTemplate> { mg };
                s.primaryWeapon = mg;
                s.weaponOptions = new List<WeaponOption> { new WeaponOption { weapon = mg, alternatives = new List<WeaponTemplate> { rockets, flamer } } };
                s.prefab = Model("MachineGunner");
            });
            var team = GetOrCreate<UnitTemplate>($"{DataDir}/Units/HeavyWeaponsTeam.asset", u =>
            {
                u.displayName = "Heavy Weapons Team";
                u.role = UnitRole.HeavySupport;
                u.description = "A heavy fire base built around its ISF Heavy Weapons soldier, who carries one of three weapons. The Machine Gun (10 shots a volley, 5 damage, penetration 1, 20 m) can't fire after moving, so set the team up covering a firing lane and let it hold there. A Rocket Launcher (1 shot, 5 damage, penetration 5, 50 m, once a turn) cracks armor at long range. A Flamethrower (3 shots, 10 damage whatever the armor, 10 m) burns out living soldiers up close, but can't harm machines and may explode when its carrier dies. Three ISF Riflemen with Assault Rifles add firepower out to 20 m and protect the gunner; the ISF Rifleman Sergeant carries only a pistol. With five soldiers and no grenade, it's best covering ground rather than leading an assault. Heavy Support can be taken more than once.";
                u.leader = sergeant;
                u.members = new List<UnitTemplate.Member>
                {
                    new UnitTemplate.Member { soldier = rifleman, count = 3 },
                    new UnitTemplate.Member { soldier = gunner, count = 1 },
                };
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(team))
            {
                faction.units.Add(team);
                EditorUtility.SetDirty(faction);
            }
            return team;
        }

        /// <summary>
        /// Field Commander (Commander, ISF), recreated from the original Eldoria with Armor 2: 1 Field Commander (Health 10,
        /// Armor 2, Accuracy 75%, Move 10 m; Biological, Officer, Solo; Lead from the front; Pistol). Existing assets keep
        /// their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureFieldCommander(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var pistol = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Pistol.asset");
            var lead = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/LeadFromTheFront.asset");
            EnsureEquipment();
            var designator = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/TargetDesignator.asset");

            var commander = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/FieldCommander.asset", s =>
            {
                s.displayName = "Field Commander";
                s.health = 10; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;
                s.keywords = new List<Keyword> { keywords["Biological"], keywords["Officer"], keywords["Solo"] };
                s.abilities = new List<Ability> { lead };
                s.weapons = new List<WeaponTemplate> { pistol };
                s.primaryWeapon = pistol;
                s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/FieldCommander.prefab");
            }, s =>
            {
                // Added later: the army builder can give the Field Commander a Target Designator (once).
                if (designator != null && !s.equipmentOptions.Contains(designator)) s.equipmentOptions.Add(designator);
            });
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/FieldCommander.asset", u =>
            {
                u.displayName = "Field Commander";
                u.role = UnitRole.Commander;
                u.description = "A lone officer who makes everyone nearby shoot straighter. Lead from the front gives friendly " +
                    "soldiers within 15 m +15% accuracy (the Commander doesn't get it), so keep the Commander just behind your " +
                    "main firing line. With 10 health but only a pistol, the Commander isn't a fighter, and as a Solo unit is a " +
                    "prime target for enemy snipers. A Commander: every army needs exactly one.";
                u.leader = commander;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Mortar Launcher: the Frag Grenade weapon's stats (Damage 5, Shots 1, +0%, Explosive), but Penetration 3, Range
        /// 50 m, and Deployed and Manual Load too. A weapon fired at a soldier like any other: the grenade's 2.5 m blast comes
        /// from the Frag Grenade ability, not its weapon. Carried by the ISF Mortar Team's Mortar Specialist.
        /// </summary>
        public static WeaponTemplate EnsureMortarLauncher(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/MortarLauncher.asset", w =>
            {
                w.displayName = "Mortar Launcher";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 3;
                w.accuracyBonus = 0;
                w.range = 50f;
                w.keywords = new List<Keyword> { keywords["Deployed"], keywords["Manual Load"], keywords["Explosive"] };
            });
        }

        /// <summary>
        /// Mortar Team (Heavy Support, ISF): 1 ISF Mortar Specialist (leader; the ISF Rifleman's stats: Health 5, Armor 2,
        /// Accuracy 75%, Move 10 m, Biological; Mortar Launcher (primary) and Assault Rifle) + 1 ISF Rifleman (the ISF Rifle
        /// Squad's, but a soldier type of its own, IsfMortarRifleman: its Frag Grenade can be thrown 50 m, not 10 m, and can
        /// still be swapped for a Medkit or Repair Kit). Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureMortarTeam(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            var mortar = EnsureMortarLauncher(keywords);
            var squadRifleman = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/IsfRifleman.asset");
            EnsureEquipment();
            EnsureFolder(DataDir, "Abilities");
            // The Mortar Team's Frag Grenade: the Frag Grenade ability, but thrown up to 50 m (the team lobs it like a mortar
            // round). Given by its own piece of equipment, carried by the team's ISF Rifleman.
            var grenade = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/FragGrenade.asset");
            var longGrenade = GetOrCreate<Ability>($"{DataDir}/Abilities/MortarFragGrenade.asset", a =>
            {
                EditorUtility.CopySerialized(grenade, a);
                a.name = "MortarFragGrenade";
                a.keywords = new List<Keyword>(grenade.keywords);
                a.range = 50f;
            }, a =>
            {
                // The Mortar Team calls its long-range Frag Grenade the Anti-infantry Mortar (same stats).
                a.displayName = AntiInfantryMortar;
                a.description = "Active, no limit per battle. Fire at a spot within 50 m of the unit leader: everyone within 2.5 m takes 5 damage (penetration 0), unless terrain shields them from the blast. Firing it is the unit's action.";
            });
            var longGrenadeItem = GetOrCreate<Equipment>($"{DataDir}/Equipment/MortarFragGrenade.asset", e =>
            {
                e.abilities = new List<Ability> { longGrenade };
            }, e =>
            {
                e.displayName = AntiInfantryMortar;
                e.description = "The Mortar Team's Frag Grenade, which it calls the Anti-infantry Mortar: gives the active ability Anti-infantry Mortar, fired up to 50 m (a 2.5 m blast, fired as the unit's action, with no limit per battle).";
            });
            var medkit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/Medkit.asset");
            var repairKit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/RepairKit.asset");
            var rifleman = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IsfMortarRifleman.asset", s =>
            {
                s.displayName = "ISF Rifleman";
                s.health = squadRifleman.health; s.armorLevel = squadRifleman.armorLevel; s.accuracy = squadRifleman.accuracy;
                s.movementRange = squadRifleman.movementRange;
                s.keywords = new List<Keyword>(squadRifleman.keywords);
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate>(squadRifleman.weapons);
                s.primaryWeapon = squadRifleman.primaryWeapon;
                s.prefab = squadRifleman.prefab;
                s.radius = squadRifleman.radius;
                s.height = squadRifleman.height;
                s.equipment = new List<Equipment> { longGrenadeItem };
                s.equipmentSwaps = new List<EquipmentOption>
                {
                    new EquipmentOption { equipment = longGrenadeItem, alternatives = new List<Equipment> { medkit, repairKit } },
                };
            });
            var specialist = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IsfMortarSpecialist.asset", s =>
            {
                s.displayName = "ISF Mortar Specialist";
                s.health = 5; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;
                s.keywords = new List<Keyword> { keywords["Biological"] };
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate> { mortar, rifle };
                s.primaryWeapon = mortar;   // the Assault Rifle when the mortar can't fire (after moving, or already fired)
                s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/RocketTrooper.prefab");
            });
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/MortarTeam.asset", u =>
            {
                u.displayName = "Mortar Team";
                u.role = UnitRole.HeavySupport;
                u.description = "Two ISF soldiers with a portable mortar. The Mortar Specialist fires the Mortar Launcher (5 damage, penetration 3, 50 m, once a turn), which can't fire after moving, so set up first and shell targets from long range: penetration 3 cuts through infantry armor and still does half damage to Armor Level 4 tanks. Both soldiers carry Assault Rifles (4 damage, penetration 1, 20 m), and the ISF Rifleman can fire the Anti-infantry Mortar up to 50 m (a 2.5 m blast, 5 damage, penetration 0) as the team's action. With 5 health and Armor Level 2 each, keep them behind your lines. Heavy Support can be taken more than once.";
                u.leader = specialist;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = rifleman, count = 1 } };
                u.deploymentSpacing = 2f;
                u.supplyCostAdjustment = MortarTeamSurcharge;
            }, u =>
            {
                u.supplyCostAdjustment = MortarTeamSurcharge;
                // Older assets: the team's rifleman was the Rifle Squad's (with the 10 m grenade).
                foreach (var m in u.members) if (m.soldier == squadRifleman) m.soldier = rifleman;
                u.description = u.description.Replace("Both soldiers carry Assault Rifles (4 damage, penetration 1, 20 m), and the ISF Rifleman can throw a Frag Grenade as the team's action.", "Both soldiers carry Assault Rifles (4 damage, penetration 1, 20 m), and the ISF Rifleman can lob a Frag Grenade up to 50 m (a 2.5 m blast, 5 damage, penetration 0) as the team's action.");
                u.description = u.description.Replace("the ISF Rifleman can lob a Frag Grenade up to 50 m", "the ISF Rifleman can fire the Anti-infantry Mortar up to 50 m");
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Anti-Materiel Rifle: the Sniper Rifle's stats (Damage 10), but no penetration value ("X": always full damage,
        /// whatever the armor) and no accuracy bonus. Damage 10, Shots 1, Penetration X, +0%, Range 50 m; Deployed. The ISF
        /// Ranger can swap its Sniper Rifle for it.
        /// </summary>
        /// <summary>Shotgun: Damage 10, Shots 1, Penetration 1, Accuracy Bonus 0, Range 10 m; no keywords. The ISF Ranger can
        /// swap its Sniper Rifle for it.</summary>
        public static WeaponTemplate EnsureShotgun()
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/Shotgun.asset", w =>
            {
                w.displayName = "Shotgun";
                w.baseDamage = 10; w.shots = 1;
                w.hasPenetration = true; w.penetration = 1;
                w.accuracyBonus = 0;
                w.range = 10f;
                w.keywords = new List<Keyword>();
            });
        }

        public static WeaponTemplate EnsureAntiMaterielRifle(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/AntiMaterielRifle.asset", w =>
            {
                w.displayName = "Anti-Materiel Rifle";
                w.baseDamage = 10; w.shots = 1;
                w.hasPenetration = false; w.penetration = 0;
                w.accuracyBonus = 0;
                w.range = 50f;
                w.keywords = new List<Keyword> { keywords["Deployed"] };
            });
        }

        /// <summary>
        /// ISF Ranger (Specialist, ISF), the original Eldoria's Sniper renamed, with Armor 1: 1 ISF Ranger (Health 5, Armor 1, Accuracy
        /// 100%, Move 15 m; Biological, Sniper Precision, Solo; Sniper Rifle: Damage 10, Shots 1, Penetration 1, +50%
        /// accuracy, 50 m; can swap it for the Anti-Materiel Rifle or the Shotgun); Chromashift Textiles (passive: attacks against
        /// it take -25% accuracy). Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureIsfRanger(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/SniperRifle.asset");
            var amr = EnsureAntiMaterielRifle(keywords);
            var shotgun = EnsureShotgun();
            EnsureFolder(DataDir, "Abilities");
            var chromashift = GetOrCreate<Ability>($"{DataDir}/Abilities/ChromashiftTextiles.asset", a =>
            {
                a.displayName = "Chromashift Textiles";
                a.description = "Passive. Attacks against this soldier take −25% accuracy.";
                a.kind = AbilityKind.Passive;
                a.grantsNearby = keywords["Chromashift"];
                a.radius = 0f;               // the wearer only
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
            });
            var ranger = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IsfRanger.asset", s =>
            {
                s.displayName = "ISF Ranger";
                s.health = 5; s.armorLevel = 1; s.accuracy = 100; s.movementRange = 15f;
                s.keywords = new List<Keyword> { keywords["Biological"], keywords["Psionic"], keywords["Sniper Precision"], keywords["Solo"] };
                s.abilities = new List<Ability> { chromashift };
                s.weapons = new List<WeaponTemplate> { rifle };
                s.primaryWeapon = rifle;
                s.weaponOptions = new List<WeaponOption> { new WeaponOption { weapon = rifle, alternatives = new List<WeaponTemplate> { amr, shotgun } } };
                s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/Sniper.prefab");
            }, s =>
            {
                // Added later: the Ranger is Psionic (once).
                if (!s.keywords.Contains(keywords["Psionic"])) s.keywords.Insert(Mathf.Min(1, s.keywords.Count), keywords["Psionic"]);
                // Added later: an existing Ranger gets Chromashift Textiles too (once).
                if (!s.abilities.Contains(chromashift)) s.abilities.Add(chromashift);
                // Added later: the Shotgun as another choice for the Sniper Rifle (once).
                var option = s.weaponOptions.FirstOrDefault(o => o != null && o.weapon == rifle);
                if (option != null && !option.alternatives.Contains(shotgun)) option.alternatives.Add(shotgun);
            });
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/IsfRanger.asset", u =>
            {
                u.displayName = "ISF Ranger";
                u.role = UnitRole.Specialist;
                u.description = "A lone marksman who picks off key enemies from up to 50 m. At 150% accuracy every shot hits, with a 50% chance to crit, and you choose exactly which enemy soldier to shoot: ideal for removing sergeants and officers. Or swap the Sniper Rifle for an Anti-Materiel Rifle (10 damage that ignores armor, but without the +50% aim) or a Shotgun (10 damage up close, out to 10 m, and it can fire after moving). The Anti-Materiel Rifle can't fire after moving, and with 5 health and only light armor the Ranger must stay out of sight, though its Chromashift Textiles give anyone aiming at it -25% accuracy; moving 15 m, they can reposition quickly between shots. A Specialist and a Solo unit; you can field more than one.";
                u.leader = ranger;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Sagittarius MBT (Heavy Support, ISF), the original Eldoria's Medium Tank renamed: 1 Sagittarius MBT (Health 20,
        /// Armor 4, Accuracy 75%, Move 30 m; Mechanical (can't sprint), Tank, Unstable; Frag Grenade usable every turn;
        /// 100mm Cannon: Damage 10, Shots 1, Penetration 4, 50 m, Manual Load). A wide body (radius 1.8 m). Existing assets
        /// keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureSagittariusMbt(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var cannon = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Cannon100mm.asset");
            var grenade = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/TankFragGrenade.asset");
            var tank = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/SagittariusMbt.asset", s =>
            {
                s.displayName = "Sagittarius MBT";
                s.health = 20; s.armorLevel = 4; s.accuracy = 75; s.movementRange = 30f;
                s.keywords = new List<Keyword> { keywords["Mechanical"], keywords["Tank"], keywords["Unstable"] };
                s.abilities = new List<Ability> { grenade };
                s.weapons = new List<WeaponTemplate> { cannon };
                s.primaryWeapon = cannon;
                s.radius = 1.8f;
                s.height = 2.3f;
                s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/MediumTank.prefab");
            });
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/SagittariusMbt.asset", u =>
            {
                u.displayName = "Sagittarius MBT";
                u.role = UnitRole.HeavySupport;
                u.description = "The ISF's main battle tank and one of the hardest targets on the field: 20 health and Armor Level 4 shrug off rifles, machine guns, grenades and flamethrowers alike. Its 100mm Cannon (10 damage, penetration 4, 50 m) can crack other heavy armor, but it's Manual Load: one shot a turn. It can also throw a Frag Grenade every turn. It moves a long way (30 m) but, being Mechanical, can't sprint. When destroyed it has a 10% chance to explode (Unstable), so keep your own soldiers clear of it. Heavy Support, so you can field more than one.";
                u.leader = tank;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            GiveTankMachineGun(tank);
            DescribeTankMachineGun(unit, "It can also throw a Frag Grenade every turn, up to 50 m.");
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Olympian Mech (Heavy Support, ISF), the original Eldoria's Stahl Colossus renamed: 1 Olympian Mech (Health 15,
        /// Armor 3, Accuracy 75%, Move 15 m; Solo, Mechanical; Iron Claw (active: an aimed melee strike) and Stabilizers
        /// (passive: nullifies Deployed); Machine Gun (primary) and Iron Claw). Radius 0.7 m, 3.6 m tall. Existing assets keep
        /// their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureOlympianMech(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var mg = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/MachineGun.asset");
            var claw = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/IronClaw.asset");
            var clawStrike = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/IronClaw.asset");
            var stabilizers = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/Stabilizers.asset");
            var mech = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/OlympianMech.asset", s =>
            {
                s.displayName = "Olympian Mech";
                s.health = 15; s.armorLevel = 3; s.accuracy = 75; s.movementRange = 15f;
                s.keywords = new List<Keyword> { keywords["Solo"], keywords["Mechanical"] };
                s.abilities = new List<Ability> { clawStrike, stabilizers };
                s.weapons = new List<WeaponTemplate> { mg, claw };
                s.primaryWeapon = mg;
                s.radius = 0.7f;
                s.height = 3.6f;
                s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/StahlColossus.prefab");
            });
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/OlympianMech.asset", u =>
            {
                u.displayName = "Olympian Mech";
                u.role = UnitRole.HeavySupport;
                u.description = "The ISF's walking war machine: a humanoid mech twice a soldier's height, with 15 health and Armor Level 3 that rifles, pistols and grenades can't dent. Its Stabilizers let its Machine Gun (10 shots) fire even after moving, and when an enemy is within 2 m it can strike with its Iron Claw instead (Damage 10, +25% accuracy). Mechanical: it moves 15 m but can't sprint. Rockets and tank cannons are its bane. Heavy Support, so you can field more than one.";
                u.leader = mech;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        // ------------------------------------------------------------------ Imperial Army of The Draconis Imperialis

        /// <summary>Dragon Claw: Damage 5, Shots 1, Penetration 1, Accuracy Bonus 0, Range 2 m; Melee, Natural.</summary>
        public static WeaponTemplate EnsureDragonClaw(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/DragonClaw.asset", w =>
            {
                w.displayName = "Dragon Claw";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 1;
                w.accuracyBonus = 0;
                w.range = 2f;   // like the game's other melee weapons
                w.keywords = new List<Keyword> { keywords["Melee"], keywords["Natural"] };
            });
        }

        /// <summary>
        /// Dragon Hierarch (Commander, Draconis Imperialis): 1 Dragon Hierarch (Health 15, Armor 2, Accuracy 50%, Move 30 m;
        /// Biological, Large; Dragon Claw) + 2 Drakkin Honorguard (the Drakkin Footman's stats but Accuracy 95%: Health
        /// 10, Armor 2, Move 10 m; Biological; Dragon Glaive (Range) and Dragon Glaive (melee)). A large quadrupedal dragon with
        /// wings and golden armor. Its footprint (radius 1 m) is smaller than the model, so its 2 m claw can reach a soldier
        /// standing next to it (reach is measured between soldiers' centres). Existing assets keep their Inspector edits; the
        /// Honorguard are added to an existing unit that lacks them.
        /// </summary>
        public static UnitTemplate EnsureDragonHierarch(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var claw = EnsureDragonClaw(keywords);
            var dragon = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/DragonHierarch.asset", s =>
            {
                s.displayName = "Dragon Hierarch";
                s.health = 15; s.armorLevel = 2; s.accuracy = 50; s.movementRange = 30f;
                s.keywords = new List<Keyword> { keywords["Biological"], keywords["Large"] };
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate> { claw };
                s.primaryWeapon = claw;
                s.radius = 1.0f;
                s.height = 3.6f;
            });
            if (dragon.prefab == null)
            {
                dragon.prefab = BuildDragonPrefab("DragonHierarch", dragon);
                EditorUtility.SetDirty(dragon);
            }
            var (ranged, melee) = EnsureDragonGlaive(keywords);
            var honorguard = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/DrakkinHonorguard.asset", t =>
            {
                t.displayName = "Drakkin Honorguard";
                t.health = 10; t.armorLevel = 2; t.accuracy = 95; t.movementRange = 10f;   // the Footman's, but 95%
                t.keywords = new List<Keyword> { keywords["Biological"] };
                t.abilities = new List<Ability>();
                t.weapons = new List<WeaponTemplate> { ranged, melee };
                t.primaryWeapon = ranged;
                t.radius = 0.4f;
                t.height = 2.2f;
            });
            if (honorguard.prefab == null)
            {
                honorguard.prefab = BuildDrakkinPrefab("DrakkinHonorguard", honorguard, false, honorguard: true);
                EditorUtility.SetDirty(honorguard);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/DragonHierarch.asset", u =>
            {
                u.displayName = "Dragon Hierarch";
                u.role = UnitRole.Commander;
                u.description = "A Dragon of the Empire's ruling caste, escorted by two Drakkin Honorguard. The Hierarch is a huge winged dragon (15 health, Armor Level 2) that moves 30 m (60 m sprinting) and fights with its Dragon Claw (5 damage, penetration 1, 2 m), so it must get right up to the enemy to strike. Its Honorguard are elite Drakkin (10 health, Armor Level 2, 95% accuracy) with Dragon Glaives: a rifle out to 20 m, and a blade (5 damage, penetration 2, +25% accuracy) when an enemy is within 2 m. However far the dragon moves, the Honorguard follow it, ending within 5 m. A Commander: every army needs exactly one.";
                u.leader = dragon;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 4f;
            }, u =>
            {
                if (!u.members.Any(m => m != null && m.soldier == honorguard))
                    u.members.Add(new UnitTemplate.Member { soldier = honorguard, count = 2 });
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Crown Princess X'tara (Commander, Draconis Imperialis): 1 Crown Princess X'tara with the Dragon Hierarch's stats but
        /// Accuracy 100% (Health 15, Armor 2, Move 30 m; Biological, Large, Unique); Dragon Claw and a Flamethrower, which the
        /// Draconis call the "Imperial Igniter" and fire with 5 shots (see <see cref="EnsureImperialIgniter"/>); passive Imperial
        /// Mandate (+1 penetration for friendly Biological soldiers within 15 m). A white dragon with red eyes, a brace on the
        /// right foreleg and golden armor. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureCrownPrincessXtara(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var hierarch = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/DragonHierarch.asset");
            var claw = EnsureDragonClaw(keywords);
            var igniter = EnsureImperialIgniter(faction);
            var mandate = GetOrCreate<Ability>($"{DataDir}/Abilities/ImperialMandate.asset", a =>
            {
                a.displayName = "Imperial Mandate";
                a.description = "Passive. Friendly Biological soldiers within 15 m (not X'tara herself) are Under Imperial Mandate: +1 penetration with their weapons. Weapons with no penetration value (full damage whatever the armor) are unchanged.";
                a.kind = AbilityKind.Passive;
                a.keywords = new List<Keyword>();
                a.grantsNearby = AssetDatabase.LoadAssetAtPath<Keyword>($"{DataDir}/Keywords/UnderImperialMandate.asset");
                a.radius = 15f;
                a.auraMustHave = keywords["Biological"];
                a.affects = AuraAffects.Allies;
                a.includeSelf = false;
            });
            var princess = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/CrownPrincessXtara.asset", s =>
            {
                s.displayName = "Crown Princess X'tara";
                s.health = hierarch.health; s.armorLevel = hierarch.armorLevel; s.movementRange = hierarch.movementRange;
                s.accuracy = 100;
                s.keywords = new List<Keyword>(hierarch.keywords) { keywords["Unique"] };
                s.abilities = new List<Ability> { mandate };
                s.weapons = new List<WeaponTemplate> { igniter, claw };
                s.primaryWeapon = igniter;   // the Dragon Claw (Melee) takes over in close range
                s.radius = hierarch.radius;
                s.height = hierarch.height;
            });
            if (princess.prefab == null)
            {
                princess.prefab = BuildDragonPrefab("CrownPrincessXtara", princess, princess: true);
                EditorUtility.SetDirty(princess);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/CrownPrincessXtara.asset", u =>
            {
                u.displayName = "Crown Princess X'tara";
                u.role = UnitRole.Commander;
                u.description = "The war crazed 1st daughter of The Emperor of Draconis Imperialis who abdicated her claim on the throne to pursue a military career. A white dragon in golden armor with the Dragon Hierarch's 15 health and Armor Level 2, but 100% accuracy. Her Imperial Igniter (a Flamethrower: 5 shots of 10 damage whatever the armor, 10 m) burns out living soldiers, and her Dragon Claw (5 damage, penetration 1, 2 m) takes over when an enemy is within 2 m. Imperial Mandate: friendly Biological soldiers within 15 m get +1 penetration. She moves 30 m (60 m sprinting). Unique. A Commander: every army needs exactly one.";
                u.leader = princess;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 4f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Energy Spear: Damage 5, Shots 1, Penetration 7, +50% accuracy, Range 2 m; Melee. Carried by the Headtakers.
        /// </summary>
        public static WeaponTemplate EnsureEnergySpear(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/EnergySpear.asset", w =>
            {
                w.displayName = "Energy Spear";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 7;
                w.accuracyBonus = 50;
                w.range = 2f;
                w.keywords = new List<Keyword> { keywords["Melee"] };
            });
        }

        /// <summary>
        /// Headtakers (Heavy Support, Draconis Imperialis; only with Crown Princess X'tara): 1 Headtaker Sergeant (leader) +
        /// 4 Headtakers, with the Drakkin Footman's stats (Health 10, Armor 2, Accuracy 75%, Move 10 m; Biological), each
        /// with an Energy Spear and the passive Combat Stimulants (damage reduction 1). White Drakkin with red eyes and
        /// glowing blue spears. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureHeadtakers(Faction faction, Dictionary<string, Keyword> keywords, UnitTemplate xtara)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var footman = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/DrakkinFootman.asset");
            var spear = EnsureEnergySpear(keywords);
            var stimulants = GetOrCreate<Ability>($"{DataDir}/Abilities/CombatStimulants.asset", a =>
            {
                a.displayName = "Combat Stimulants";
                a.description = "Passive. This soldier has a damage reduction of 1: every hit it takes is 1 less after armor (not below 0).";
                a.kind = AbilityKind.Passive;
                a.keywords = new List<Keyword>();
                a.grantsNearby = keywords["Stimulated"];
                a.radius = 0f;               // the soldier itself
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
            });

            SoldierTemplate Headtaker(string file, string name, bool sergeant)
            {
                var t = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", k =>
                {
                    k.displayName = name;
                    k.health = footman.health; k.armorLevel = footman.armorLevel; k.accuracy = footman.accuracy; k.movementRange = footman.movementRange;
                    k.keywords = new List<Keyword>(footman.keywords);
                    k.abilities = new List<Ability> { stimulants };
                    k.weapons = new List<WeaponTemplate> { spear };
                    k.primaryWeapon = spear;
                    k.radius = footman.radius;
                    k.height = footman.height;
                });
                if (t.prefab == null)
                {
                    t.prefab = BuildDrakkinPrefab(file, t, sergeant, headtaker: true);
                    EditorUtility.SetDirty(t);
                }
                return t;
            }

            var leader = Headtaker("HeadtakerSergeant", "Headtaker Sergeant", true);
            var member = Headtaker("Headtaker", "Headtaker", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/Headtakers.asset", u =>
            {
                u.displayName = "Headtakers";
                u.role = UnitRole.HeavySupport;
                u.description = "These Drakkin have been custom engineered for X'tara using her DNA. Bred for aggression and cruelty this unit carries spears with energy blades capable of skewering a heavy tank. A Headtaker Sergeant and four Headtakers with the Drakkin Footman's 10 health, Armor Level 2 and 75% accuracy; their Energy Spears (5 damage, penetration 7, +50% accuracy, 2 m) do 7 damage to any tank, but only within 2 m, and at 10 m a move they have to get there first. Combat Stimulants: every hit they take is 1 less after armor. Only with Crown Princess X'tara. Heavy Support, so you can field more than one.";
                u.leader = leader;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = member, count = 4 } };
                u.deploymentSpacing = 1.6f;
            });
            if (xtara != null && !unit.onlyWithCommanders.Contains(xtara))
            {
                unit.onlyWithCommanders.Add(xtara);
                EditorUtility.SetDirty(unit);
            }
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Sharp Claws: Damage 2, Shots 4, Penetration 1, +0% accuracy, Range 2 m; Melee. The Feral Kobolds' only weapon.
        /// </summary>
        public static WeaponTemplate EnsureSharpClaws(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/SharpClaws.asset", w =>
            {
                w.displayName = "Sharp Claws";
                w.baseDamage = 2; w.shots = 4;
                w.hasPenetration = true; w.penetration = 1;
                w.accuracyBonus = 0;
                w.range = 2f;
                w.keywords = new List<Keyword> { keywords["Melee"] };
            });
        }

        /// <summary>
        /// Feral Kobolds (Infantry, Draconis Imperialis; only with Crown Princess X'tara): 1 Headtaker (leader; the
        /// Headtakers' soldier) + 9 Feral Kobolds with the Kobold Militiaman's stats but Move 25 m (Health 5, Armor 0,
        /// Accuracy 50%; Biological, Swarm), Sharp Claws and the passive Adrenal Implant (damage reduction 2). Albino kobolds
        /// without weapons. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureFeralKobolds(Faction faction, Dictionary<string, Keyword> keywords, UnitTemplate xtara)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var militiaman = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/KoboldMilitiaman.asset");
            var headtaker = EnsureFeralHeadtaker(keywords);
            var claws = EnsureSharpClaws(keywords);
            var implant = GetOrCreate<Ability>($"{DataDir}/Abilities/AdrenalImplant.asset", a =>
            {
                a.displayName = "Adrenal Implant";
                a.description = "Passive. This soldier has a damage reduction of 2: every hit it takes is 2 less after armor (not below 0).";
                a.kind = AbilityKind.Passive;
                a.keywords = new List<Keyword>();
                a.grantsNearby = keywords["Adrenalized"];
                a.radius = 0f;               // the soldier itself
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
            });
            var feral = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/FeralKobold.asset", k =>
            {
                k.displayName = "Feral Kobold";
                k.health = militiaman.health; k.armorLevel = militiaman.armorLevel; k.accuracy = militiaman.accuracy;
                k.movementRange = militiaman.movementRange + 5f;
                k.keywords = new List<Keyword>(militiaman.keywords);
                k.abilities = new List<Ability> { implant };
                k.weapons = new List<WeaponTemplate> { claws };
                k.primaryWeapon = claws;
                k.radius = militiaman.radius;
                k.height = militiaman.height;
            });
            if (feral.prefab == null)
            {
                feral.prefab = BuildKoboldPrefab("FeralKobold", feral, false, feral: true);
                EditorUtility.SetDirty(feral);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/FeralKobolds.asset", u =>
            {
                u.displayName = "Feral Kobolds";
                u.role = UnitRole.Infantry;
                u.description = "Custom ordered by Crown Princesses X'tara these kobolds are tailored for aggression further fueled by implants providing a constant stream of combat stimulants. Nine albino kobolds without weapons, led by a Headtaker: each kobold has 5 health, no armor and 50% accuracy, moves 25 m (50 m sprinting) and tears at the enemy with Sharp Claws (4 strikes of 2 damage, penetration 1, 2 m). Adrenal Implant: every hit a kobold takes is 2 less after armor, so light weapons do far less. Only with Crown Princess X'tara. Infantry can be taken more than once.";
                u.leader = headtaker;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = feral, count = 9 } };
                u.deploymentSpacing = 1.2f;
            }, u => u.leader = headtaker);   // the Headtaker with Swarm (older assets were led by the Headtakers' own)
            if (xtara != null && !unit.onlyWithCommanders.Contains(xtara))
            {
                unit.onlyWithCommanders.Add(xtara);
                EditorUtility.SetDirty(unit);
            }
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// The Headtaker who leads the Feral Kobolds: the Headtakers' Headtaker (same stats, Energy Spear, Combat Stimulants
        /// and model) plus Swarm, so the kobolds can spread up to 10 m from it. A soldier type of its own, so the Headtakers'
        /// own Headtakers don't get Swarm.
        /// </summary>
        public static SoldierTemplate EnsureFeralHeadtaker(Dictionary<string, Keyword> keywords)
        {
            var headtaker = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/Headtaker.asset");
            return GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/FeralHeadtaker.asset", k =>
            {
                k.displayName = headtaker.displayName;
                k.health = headtaker.health; k.armorLevel = headtaker.armorLevel; k.accuracy = headtaker.accuracy;
                k.movementRange = headtaker.movementRange;
                k.keywords = new List<Keyword>(headtaker.keywords) { keywords["Swarm"] };
                k.abilities = new List<Ability>(headtaker.abilities);
                k.weapons = new List<WeaponTemplate>(headtaker.weapons);
                k.primaryWeapon = headtaker.primaryWeapon;
                k.radius = headtaker.radius;
                k.height = headtaker.height;
                k.prefab = headtaker.prefab;
            });
        }

        /// <summary>
        /// The Absolution Device (Kobold Zealot): repurposed mining explosives. It gives the active ability Absolution
        /// (detonate it: 10 damage, penetration 7, to everyone within 10 m; the Zealot dies; once per battle), the passive
        /// Deadman Switch, and the keyword that sets it off when the Zealot dies (the same blast).
        /// </summary>
        public static Equipment EnsureAbsolutionDevice(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            EnsureFolder(DataDir, "Abilities");
            EnsureFolder(DataDir, "Equipment");
            var charge = GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/AbsolutionCharge.asset", w =>
            {
                w.displayName = "Absolution Charge";
                w.baseDamage = 10; w.shots = 1;
                w.hasPenetration = true; w.penetration = 7;
                w.accuracyBonus = 0;
                w.range = 10f;
                w.keywords = new List<Keyword> { keywords["Explosive"] };
            });
            var absolution = GetOrCreate<Ability>($"{DataDir}/Abilities/Absolution.asset", a =>
            {
                a.displayName = "Absolution";
                a.description = "Active, once per battle. Detonate the Absolution Device: everyone within 10 m, friend or foe, takes 10 damage (penetration 7), unless terrain shields them. The Zealot dies (and its Deadman Switch doesn't go off again).";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Self;
                a.detonatesUser = true;
                a.areaWeapon = charge;
                a.areaRadius = 10f;
                a.range = 0f;
                a.usesPerTurn = 1;
                a.usesPerBattle = 1;
            });
            var deadman = GetOrCreate<Ability>($"{DataDir}/Abilities/DeadmanSwitch.asset", a =>
            {
                a.displayName = "Deadman Switch";
                a.description = "Passive. When the Zealot dies, the Absolution Device detonates at once: everyone within 10 m, friend or foe, takes 10 damage (penetration 7), unless terrain shields them.";
                a.kind = AbilityKind.Passive;
                a.keywords = new List<Keyword>();
            });
            var trigger = GetOrCreate<Keyword>($"{DataDir}/Keywords/DeadmanSwitch.asset", k =>
            {
                k.displayName = "Deadman Switch";
                k.appliesTo = KeywordTarget.Soldier;
                k.category = KeywordCategory.Trait;
                k.description = "Carries a live Absolution Device: when this soldier dies, it explodes (10 damage, penetration 7, to everyone within 10 m).";
                k.triggers = new List<KeywordTrigger>
                {
                    new KeywordTrigger { when = TriggerEvent.Died, action = TriggerAction.Explode, chancePercent = 100, explosionWeapon = charge, explosionRadius = 10f },
                };
            });
            return GetOrCreate<Equipment>($"{DataDir}/Equipment/AbsolutionDevice.asset", e =>
            {
                e.displayName = "Absolution Device";
                e.description = "Repurposed mining explosives on a frame on the back. Gives Absolution (active: detonate it) and Deadman Switch (passive: it detonates when the carrier dies): 10 damage, penetration 7, to everyone within 10 m.";
                e.abilities = new List<Ability> { absolution, deadman };
                e.keywords = new List<Keyword> { trigger };
            });
        }

        /// <summary>
        /// Kobold Zealot (Specialist, Draconis Imperialis; only with Crown Princess X'tara): 1 Kobold Zealot with the Feral
        /// Kobold's stats (Health 5, Armor 0, Accuracy 50%, Move 25 m; Biological, Swarm), no weapon, and an Absolution
        /// Device. An albino kobold with a bulky device on its back. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureKoboldZealot(Faction faction, Dictionary<string, Keyword> keywords, UnitTemplate xtara)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var feral = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/FeralKobold.asset");
            var device = EnsureAbsolutionDevice(keywords);
            var zealot = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/KoboldZealot.asset", k =>
            {
                k.displayName = "Kobold Zealot";
                k.health = feral.health; k.armorLevel = feral.armorLevel; k.accuracy = feral.accuracy;
                k.movementRange = feral.movementRange;
                k.keywords = new List<Keyword>(feral.keywords);
                k.abilities = new List<Ability>();
                k.weapons = new List<WeaponTemplate>();   // no weapon: the device is its attack
                k.primaryWeapon = null;
                k.equipment = new List<Equipment> { device };
                k.radius = feral.radius;
                k.height = feral.height;
            });
            if (zealot.prefab == null)
            {
                zealot.prefab = BuildKoboldPrefab("KoboldZealot", zealot, false, zealot: true);
                EditorUtility.SetDirty(zealot);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/KoboldZealot.asset", u =>
            {
                u.displayName = "Kobold Zealot";
                u.role = UnitRole.Specialist;
                u.description = "The most crazed and devoted of X'tara's kobolds these suicide units carry repurposed mining explosives and charge head-first at the enemy in the name of their cruel mistress. Kill on sight! One albino kobold (5 health, no armor) that runs 25 m a turn (50 m sprinting) with an Absolution Device on its back. Absolution: detonate it, and everyone within 10 m, friend or foe, takes 10 damage at penetration 7 (enough for any tank); the Zealot dies. Deadman Switch: kill it and it goes off anyway, so don't let it get close. Only with Crown Princess X'tara. A Specialist, so you can field more than one.";
                u.leader = zealot;
                u.members = new List<UnitTemplate.Member>();
            });
            if (xtara != null && !unit.onlyWithCommanders.Contains(xtara))
            {
                unit.onlyWithCommanders.Add(xtara);
                EditorUtility.SetDirty(unit);
            }
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// The Flamethrower, which the Draconis Imperialis call the "Imperial Igniter" and fire with 2 more shots (5, not 3):
        /// a faction name and a faction change to the shots, like the Rask's Solntse Laser Rifle. Each is added once.
        /// </summary>
        public static WeaponTemplate EnsureImperialIgniter(Faction draconis)
        {
            var flamer = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Flamethrower.asset");
            if (!draconis.weaponNames.Any(n => n != null && n.weapon == flamer))
            {
                draconis.weaponNames.Add(new WeaponName { weapon = flamer, name = "Imperial Igniter" });
                EditorUtility.SetDirty(draconis);
            }
            if (!draconis.weaponAdjustments.Any(a => a != null && a.weapon == flamer))
            {
                draconis.weaponAdjustments.Add(new WeaponAdjustment { weapon = flamer, shots = 2 });
                EditorUtility.SetDirty(draconis);
            }
            return flamer;
        }

        /// <summary>
        /// A placeholder dragon built from primitives, facing +z: a quadrupedal body with a long neck and tail, four legs,
        /// two raised wings and golden armor plates. Body and wings use the primary colour material (tinted with the
        /// faction's colour when deployed); the armor is gold.
        /// </summary>
        /// <param name="princess">Crown Princess X'tara: white scales (not the faction's colour), red eyes and a brace on the
        /// right foreleg.</param>
        private static GameObject BuildDragonPrefab(string name, SoldierTemplate template, bool princess = false)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var hide = princess ? GetOrCreateMaterial("Dragon_White", new Color(0.93f, 0.93f, 0.95f))
                                : GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var horn = GetOrCreateMaterial("Dragon_Horn", new Color(0.86f, 0.82f, 0.7f));
            var eye = princess ? GetOrCreateMaterial("Dragon_Red_Eye", new Color(0.9f, 0.05f, 0.05f))
                               : GetOrCreateMaterial("Dragon_Eye", new Color(1f, 0.6f, 0.05f));
            float h = template.height;

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = false;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = h;
            col.center = new Vector3(0f, h / 2f, 0f);

            // Body: a long barrel on four legs, belly about 1.2 m up.
            Part(root, "Body", PrimitiveType.Capsule, hide, new Vector3(0f, 1.75f, 0f), new Vector3(1.5f, 1.6f, 1.5f), new Vector3(90f, 0f, 0f));
            Part(root, "Chest Plate", PrimitiveType.Cube, gold, new Vector3(0f, 1.6f, 1.1f), new Vector3(1.2f, 1.0f, 0.5f), new Vector3(-20f, 0f, 0f));
            Part(root, "Back Plate", PrimitiveType.Cube, gold, new Vector3(0f, 2.45f, -0.1f), new Vector3(1.1f, 0.18f, 2.0f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(root, "Flank Plate", PrimitiveType.Cube, gold, new Vector3(side * 0.74f, 1.85f, 0f), new Vector3(0.08f, 0.7f, 1.8f));
                foreach (float z in new[] { 0.95f, -0.95f })
                {
                    Part(root, "Leg", PrimitiveType.Cube, hide, new Vector3(side * 0.55f, 0.75f, z), new Vector3(0.4f, 1.5f, 0.45f));
                    Part(root, "Greave", PrimitiveType.Cube, gold, new Vector3(side * 0.55f, 0.95f, z + 0.24f), new Vector3(0.44f, 0.6f, 0.06f));
                    Part(root, "Foot", PrimitiveType.Cube, hide, new Vector3(side * 0.55f, 0.1f, z + 0.15f), new Vector3(0.5f, 0.2f, 0.7f));
                    foreach (float x in new[] { -0.15f, 0f, 0.15f })
                        Part(root, "Claw", PrimitiveType.Cube, horn, new Vector3(side * 0.55f + x, 0.06f, z + 0.58f), new Vector3(0.07f, 0.08f, 0.2f));
                }
                // Wings: raised and swept back from the shoulders.
                Part(root, "Wing Arm", PrimitiveType.Cube, hide, new Vector3(side * 1.1f, 2.9f, 0.3f), new Vector3(1.8f, 0.14f, 0.18f), new Vector3(0f, side * 20f, side * 35f));
                Part(root, "Wing", PrimitiveType.Cube, hide, new Vector3(side * 1.25f, 2.75f, -0.35f), new Vector3(2.0f, 0.04f, 1.5f), new Vector3(0f, side * 20f, side * 35f));
            }
            // Neck and head, with a golden crown and horns.
            Part(root, "Neck", PrimitiveType.Capsule, hide, new Vector3(0f, 2.55f, 1.7f), new Vector3(0.6f, 0.75f, 0.6f), new Vector3(35f, 0f, 0f));
            Part(root, "Neck Plate", PrimitiveType.Cube, gold, new Vector3(0f, 2.75f, 1.55f), new Vector3(0.5f, 0.1f, 0.8f), new Vector3(-55f, 0f, 0f));
            Part(root, "Head", PrimitiveType.Cube, hide, new Vector3(0f, 3.15f, 2.2f), new Vector3(0.6f, 0.5f, 0.9f));
            Part(root, "Snout", PrimitiveType.Cube, hide, new Vector3(0f, 3.02f, 2.75f), new Vector3(0.42f, 0.3f, 0.5f));
            Part(root, "Crown", PrimitiveType.Cube, gold, new Vector3(0f, 3.43f, 2.1f), new Vector3(0.66f, 0.1f, 0.5f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(root, "Horn", PrimitiveType.Cube, horn, new Vector3(side * 0.22f, 3.55f, 1.85f), new Vector3(0.08f, 0.45f, 0.08f), new Vector3(-40f, 0f, side * 12f));
                Part(root, "Eye", PrimitiveType.Cube, eye, new Vector3(side * 0.31f, 3.2f, 2.45f), new Vector3(0.03f, 0.08f, 0.14f));
            }
            if (princess)
            {
                // A brace on the right foreleg: steel bands and two splints around the leg, below the greave.
                var steel = GetOrCreateMaterial("Shield_Steel", new Color(0.6f, 0.62f, 0.66f));
                var strap = GetOrCreateMaterial("Brace_Strap", new Color(0.2f, 0.15f, 0.12f));
                var leg = new Vector3(0.55f, 0f, 0.95f);
                foreach (float y in new[] { 0.35f, 0.62f })
                    Part(root, "Leg Brace Band", PrimitiveType.Cube, strap, leg + new Vector3(0f, y, 0f), new Vector3(0.48f, 0.08f, 0.53f));
                foreach (float x in new[] { -0.23f, 0.23f })
                    Part(root, "Leg Brace", PrimitiveType.Cube, steel, leg + new Vector3(x, 0.48f, 0f), new Vector3(0.05f, 0.62f, 0.12f));
            }
            // Tail, tapering behind.
            Part(root, "Tail", PrimitiveType.Capsule, hide, new Vector3(0f, 1.5f, -2.0f), new Vector3(0.45f, 0.9f, 0.45f), new Vector3(-70f, 0f, 0f));
            Part(root, "Tail Tip", PrimitiveType.Capsule, hide, new Vector3(0f, 1.0f, -3.0f), new Vector3(0.25f, 0.6f, 0.25f), new Vector3(-80f, 0f, 0f));

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Kobold Militia (Infantry, Draconis Imperialis): 1 Kobold Sergeant (leader) + 19 Kobold Militiamen. All Health 5,
        /// Armor 0, Accuracy 50%, Move 20 m; Biological, Swarm (cohesion 10 m); Assault Rifle, which the Draconis Imperialis
        /// calls the "Fang Caster" (see <see cref="EnsureDraconisWeaponNames"/>). Kobolds are two-thirds of a human's height (1.2 m).
        /// Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureKoboldMilitia(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");

            SoldierTemplate Kobold(string file, string name, bool sergeant)
            {
                var s = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", t =>
                {
                    t.displayName = name;
                    t.health = 5; t.armorLevel = 0; t.accuracy = 50; t.movementRange = 20f;
                    t.keywords = new List<Keyword> { keywords["Biological"], keywords["Swarm"] };
                    t.abilities = new List<Ability>();
                    t.weapons = new List<WeaponTemplate> { rifle };
                    t.primaryWeapon = rifle;
                    t.radius = 0.33f;
                    t.height = 1.2f;   // two-thirds of a human's height
                });
                // (Re)build the model if it's missing or was built for another size (it's saved over the same prefab, keeping links).
                var built = s.prefab != null ? s.prefab.GetComponent<CapsuleCollider>() : null;
                if (s.prefab == null || built == null || !Mathf.Approximately(built.height, s.height))
                {
                    s.prefab = BuildKoboldPrefab(file, s, sergeant);
                    EditorUtility.SetDirty(s);
                }
                return s;
            }

            var sergeantTemplate = Kobold("KoboldSergeant", "Kobold Sergeant", true);
            var militiaman = Kobold("KoboldMilitiaman", "Kobold Militiaman", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/KoboldMilitia.asset", u =>
            {
                u.displayName = "Kobold Militia";
                u.role = UnitRole.Infantry;
                u.description = "Wingless anthropomorphic dragons standing two-thirds the height of a human, in fabric uniforms and carrying rifles: a Kobold Sergeant and 19 Kobold Militiamen. Each is fragile (5 health, no armor, 50% accuracy), but there are twenty of them, they move 20 m (40 m sprinting), and Swarm lets them spread out up to 10 m from their Sergeant. Their Fang Casters (the Draconis name for the Assault Rifle: 4 damage, penetration 1, 20 m) add up to a lot of shots. Infantry can be taken more than once.";
                u.leader = sergeantTemplate;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = militiaman, count = 19 } };
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// The Draconis Imperialis's names for weapons (same weapons and stats): the Assault Rifle is the "Fang Caster" and
        /// the Broadsword the "Ceremonial Blade". Each is added once.
        /// </summary>
        public static void EnsureDraconisWeaponNames(Faction draconis)
        {
            void Alias(string file, string name)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/{file}.asset");
                if (weapon == null || draconis.weaponNames.Any(n => n != null && n.weapon == weapon)) return;
                draconis.weaponNames.Add(new WeaponName { weapon = weapon, name = name });
                EditorUtility.SetDirty(draconis);
            }
            Alias("AssaultRifle", "Fang Caster");
            Alias("Broadsword", "Ceremonial Blade");
        }

        /// <summary>
        /// Raptor Pistol: the Twin Raptor Pistols' stats with 1 shot: Damage 4, Shots 1, Penetration 1, +0%, Range 20 m;
        /// Pistol. Carried by the Drakkin Exemplar.
        /// </summary>
        public static WeaponTemplate EnsureRaptorPistol(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/RaptorPistol.asset", w =>
            {
                w.displayName = "Raptor Pistol";
                w.baseDamage = 4; w.shots = 1;
                w.hasPenetration = true; w.penetration = 1;
                w.accuracyBonus = 0;
                w.range = 20f;
                w.keywords = new List<Keyword> { keywords["Pistol"] };
            });
        }

        /// <summary>
        /// Drakkin Exemplar (Commander, Draconis Imperialis): 1 Drakkin Exemplar with the Drakkin Footman's stats but
        /// double the health and the Solo and Officer keywords (Health 20, Armor 2, Accuracy 75%, Move 10 m; Biological, Solo,
        /// Officer); a Raptor Pistol (primary) and a Broadsword, which the Draconis call the "Ceremonial Blade"; and the
        /// passive ability Empowering Presence (other friendly soldiers within 15 m, the range of Lead from the front, get +2
        /// damage with their weapons). The Drakkin model in gold armor and a crimson cape with a tall crest, holding the
        /// blade, the pistol at the hip. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureDrakkinExemplar(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var pistol = EnsureRaptorPistol(keywords);
            var blade = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Broadsword.asset");
            var lead = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/LeadFromTheFront.asset");
            var presence = GetOrCreate<Ability>($"{DataDir}/Abilities/EmpoweringPresence.asset", a =>
            {
                a.displayName = "Empowering Presence";
                a.description = "Passive. Other friendly soldiers within 15 m gain +2 damage with their weapons. Each soldier is checked on its own.";
                a.kind = AbilityKind.Passive;
                a.keywords = new List<Keyword>();
                a.grantsNearby = keywords["Empowered"];
                a.radius = lead != null ? lead.radius : 15f;   // the same range as Lead from the front
                a.affects = AuraAffects.Allies;
                a.includeSelf = false;
            });
            var exemplar = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/DrakkinExemplar.asset", t =>
            {
                t.displayName = "Drakkin Exemplar";
                t.health = 20; t.armorLevel = 2; t.accuracy = 75; t.movementRange = 10f;   // the Footman's, double the health
                t.keywords = new List<Keyword> { keywords["Biological"], keywords["Solo"], keywords["Officer"] };
                t.abilities = new List<Ability> { presence };
                t.weapons = new List<WeaponTemplate> { pistol, blade };
                t.primaryWeapon = pistol;
                t.radius = 0.4f;
                t.height = 2.2f;
            });
            if (exemplar.prefab == null)
            {
                exemplar.prefab = BuildDrakkinPrefab("DrakkinExemplar", exemplar, true, exemplar: true);
                EditorUtility.SetDirty(exemplar);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/DrakkinExemplar.asset", u =>
            {
                u.displayName = "Drakkin Exemplar";
                u.role = UnitRole.Commander;
                u.description = "The Drakkin who lead the Empire's warriors in battle. The Exemplar has a Drakkin Footman's armor, accuracy and move but twice the health (20 health, Armor Level 2, 75% accuracy, 10 m a move). It carries a Raptor Pistol (4 damage, penetration 1, 20 m) and, for when an enemy comes within 2 m, a Ceremonial Blade (5 damage, penetration 1, melee). Its Empowering Presence gives other friendly soldiers within 15 m +2 damage with their weapons, so keep it close to your Drakkin and Kobolds. As a Solo unit it's a prime target. A Commander: every army needs exactly one.";
                u.leader = exemplar;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }


        /// <summary>
        /// A placeholder Kobold built from primitives, facing +z: a small (1.2 m) wingless, upright dragon with a snout and a
        /// tail, its scales in the primary colour (the faction's colour when deployed, like the Dragons' and Drakkin's), in a
        /// drab khaki fabric uniform (tunic and cap) holding a rifle. The Sergeant has a gold armband and cap badge.
        /// </summary>
        /// <param name="feral">A Feral Kobold: albino (white scales, not the faction's colour, and red eyes), no uniform, cap or
        /// weapon: claws on its hands and a glowing implant on its back.</param>
        private static GameObject BuildKoboldPrefab(string name, SoldierTemplate template, bool sergeant, bool mechanist = false,
            bool heartstrike = false, bool feral = false, bool zealot = false)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            // Scales in the primary colour (the faction's colour when deployed), like the Dragons' and Drakkin's; the
            // fabric uniform a drab khaki so the scales stand out. Feral Kobolds are albino and wear nothing.
            feral |= zealot;   // a Zealot is a feral kobold carrying the device
            var scales = feral ? GetOrCreateMaterial("Dragon_White", new Color(0.93f, 0.93f, 0.95f))
                               : GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var uniform = feral ? scales : GetOrCreateMaterial("Kobold_Uniform", new Color(0.4f, 0.37f, 0.28f));
            var eye = feral ? GetOrCreateMaterial("Dragon_Red_Eye", new Color(0.9f, 0.05f, 0.05f))
                            : GetOrCreateMaterial("Dragon_Eye", new Color(1f, 0.6f, 0.05f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = sergeant;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            // The parts below are laid out for a 0.9 m kobold; the model is scaled to the soldier's height.
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (template.height / 0.9f);

            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Leg", PrimitiveType.Capsule, uniform, new Vector3(side * 0.07f, 0.17f, 0f), new Vector3(0.09f, 0.16f, 0.1f));
                Part(model, "Foot", PrimitiveType.Cube, scales, new Vector3(side * 0.07f, 0.02f, 0.05f), new Vector3(0.08f, 0.04f, 0.16f));
                Part(model, "Arm", PrimitiveType.Capsule, uniform, new Vector3(side * 0.15f, 0.46f, 0.05f), new Vector3(0.06f, 0.12f, 0.06f), new Vector3(-50f, 0f, 0f));
                Part(model, "Eye", PrimitiveType.Cube, eye, new Vector3(side * 0.05f, 0.74f, 0.08f), new Vector3(0.025f, 0.02f, 0.02f));
            }
            Part(model, "Tunic", PrimitiveType.Capsule, uniform, new Vector3(0f, 0.45f, 0f), new Vector3(0.24f, 0.18f, 0.18f));
            Part(model, "Belt", PrimitiveType.Cube, metal, new Vector3(0f, 0.36f, 0f), new Vector3(0.22f, 0.03f, 0.17f));
            Part(model, "Neck", PrimitiveType.Capsule, scales, new Vector3(0f, 0.62f, 0.01f), new Vector3(0.08f, 0.06f, 0.08f));
            Part(model, "Head", PrimitiveType.Cube, scales, new Vector3(0f, 0.72f, 0.01f), new Vector3(0.13f, 0.11f, 0.14f));
            Part(model, "Snout", PrimitiveType.Cube, scales, new Vector3(0f, 0.69f, 0.11f), new Vector3(0.08f, 0.06f, 0.1f));
            if (!feral) Part(model, "Cap", PrimitiveType.Cylinder, uniform, new Vector3(0f, 0.8f, 0f), new Vector3(0.14f, 0.025f, 0.14f));
            Part(model, "Tail", PrimitiveType.Capsule, scales, new Vector3(0f, 0.22f, -0.2f), new Vector3(0.07f, 0.16f, 0.07f), new Vector3(-60f, 0f, 0f));
            if (sergeant)
            {
                Part(model, "Cap Badge", PrimitiveType.Cube, gold, new Vector3(0f, 0.81f, 0.07f), new Vector3(0.04f, 0.03f, 0.01f));
                Part(model, "Armband", PrimitiveType.Cylinder, gold, new Vector3(-0.15f, 0.5f, 0.03f), new Vector3(0.07f, 0.015f, 0.07f), new Vector3(-50f, 0f, 0f));
            }
            if (mechanist)
            {
                // The Mechanist: goggles on the cap, metal shoulder plates, a tool pack on the back and a wrench in the left hand.
                var steel = GetOrCreateMaterial("Shield_Steel", new Color(0.6f, 0.62f, 0.66f));
                var lens = GetOrCreateMaterial("Plasma_Glow", new Color(0.45f, 0.9f, 1f));
                foreach (float side in new[] { -1f, 1f })
                {
                    Part(model, "Goggle", PrimitiveType.Cylinder, gold, new Vector3(side * 0.035f, 0.8f, 0.07f), new Vector3(0.05f, 0.015f, 0.05f), new Vector3(70f, 0f, 0f));
                    Part(model, "Goggle Lens", PrimitiveType.Cylinder, lens, new Vector3(side * 0.035f, 0.8f, 0.08f), new Vector3(0.04f, 0.01f, 0.04f), new Vector3(70f, 0f, 0f));
                    Part(model, "Shoulder Plate", PrimitiveType.Cube, steel, new Vector3(side * 0.14f, 0.55f, 0f), new Vector3(0.09f, 0.03f, 0.11f), new Vector3(0f, 0f, side * -20f));
                }
                Part(model, "Tool Pack", PrimitiveType.Cube, metal, new Vector3(0f, 0.47f, -0.13f), new Vector3(0.18f, 0.2f, 0.08f));
                Part(model, "Tool Pack Lid", PrimitiveType.Cube, gold, new Vector3(0f, 0.58f, -0.13f), new Vector3(0.19f, 0.02f, 0.09f));
                Part(model, "Wrench", PrimitiveType.Cube, steel, new Vector3(-0.17f, 0.34f, 0.1f), new Vector3(0.025f, 0.2f, 0.025f), new Vector3(20f, 0f, 0f));
                Part(model, "Wrench Head", PrimitiveType.Cube, steel, new Vector3(-0.17f, 0.25f, 0.14f), new Vector3(0.06f, 0.04f, 0.025f), new Vector3(20f, 0f, 0f));
            }
            if (heartstrike)
            {
                // The Heartstrike Spear: an anti-tank mine grafted onto the end of a long rod, held in the right hand and
                // levelled forward and up. The rod runs along `dir` from the hand; the mine is a flat disc at its tip.
                var wood = GetOrCreateMaterial("Spear_Shaft", new Color(0.36f, 0.27f, 0.16f));
                var mine = GetOrCreateMaterial("Kobold_Mine", new Color(0.27f, 0.31f, 0.2f));
                var warning = GetOrCreateMaterial("Mine_Warning", new Color(0.9f, 0.72f, 0.1f));
                var tilt = new Vector3(55f, 0f, 0f);   // the rod's long axis: forward and up
                var dir = Quaternion.Euler(tilt) * Vector3.up;
                var hand = new Vector3(0.15f, 0.42f, 0.1f);
                const float length = 1.1f;
                Part(model, "Spear Shaft", PrimitiveType.Cylinder, wood, hand + dir * (length * 0.35f), new Vector3(0.025f, length / 2f, 0.025f), tilt);
                var tip = hand + dir * (length * 0.85f);
                Part(model, "Spear Binding", PrimitiveType.Cylinder, metal, tip - dir * 0.05f, new Vector3(0.045f, 0.04f, 0.045f), tilt);
                Part(model, "Anti-tank Mine", PrimitiveType.Cylinder, mine, tip + dir * 0.02f, new Vector3(0.2f, 0.035f, 0.2f), tilt);
                Part(model, "Mine Band", PrimitiveType.Cylinder, warning, tip + dir * 0.025f, new Vector3(0.205f, 0.012f, 0.205f), tilt);
                Part(model, "Mine Fuze", PrimitiveType.Cylinder, metal, tip + dir * 0.065f, new Vector3(0.05f, 0.02f, 0.05f), tilt);
            }
            else if (zealot)
            {
                // The Absolution Device: a bulky frame on its back holding repurposed mining charges, wired up, with a red
                // arming light, and the dead man's switch gripped in its right hand.
                var charge = GetOrCreateMaterial("Mining_Charge", new Color(0.85f, 0.55f, 0.12f));
                var glow = GetOrCreateMaterial("Implant_Glow", new Color(1f, 0.25f, 0.2f));
                // Wider than the kobold and up past its head, so it reads from any angle.
                Part(model, "Device Frame", PrimitiveType.Cube, metal, new Vector3(0f, 0.62f, -0.18f), new Vector3(0.4f, 0.56f, 0.16f));
                foreach (float x in new[] { -0.13f, 0f, 0.13f })
                    Part(model, "Mining Charge", PrimitiveType.Cylinder, charge, new Vector3(x, 0.66f, -0.29f), new Vector3(0.12f, 0.24f, 0.12f));
                foreach (float side in new[] { -1f, 1f })
                    Part(model, "Device Strap", PrimitiveType.Cube, metal, new Vector3(side * 0.1f, 0.58f, 0.03f), new Vector3(0.04f, 0.3f, 0.2f));
                Part(model, "Device Light", PrimitiveType.Sphere, glow, new Vector3(0f, 0.94f, -0.2f), Vector3.one * 0.08f);
                Part(model, "Deadman Switch", PrimitiveType.Cube, metal, new Vector3(0.17f, 0.38f, 0.13f), new Vector3(0.04f, 0.06f, 0.04f));
            }
            else if (feral)
            {
                // No weapon: hooked claws on both hands, and the adrenal implant glowing on its back.
                var horn = GetOrCreateMaterial("Dragon_Horn", new Color(0.86f, 0.82f, 0.7f));
                var glow = GetOrCreateMaterial("Implant_Glow", new Color(1f, 0.25f, 0.2f));
                foreach (float side in new[] { -1f, 1f })
                    foreach (float x in new[] { -0.02f, 0.02f })
                        Part(model, "Claw", PrimitiveType.Cube, horn, new Vector3(side * 0.17f + x, 0.37f, 0.15f), new Vector3(0.012f, 0.012f, 0.07f), new Vector3(30f, 0f, 0f));
                Part(model, "Implant", PrimitiveType.Cube, metal, new Vector3(0f, 0.5f, -0.1f), new Vector3(0.1f, 0.14f, 0.05f));
                Part(model, "Implant Light", PrimitiveType.Cube, glow, new Vector3(0f, 0.53f, -0.13f), new Vector3(0.05f, 0.05f, 0.01f));
            }
            else
            {
                // The rifle, held across the body.
                Part(model, "Rifle", PrimitiveType.Cube, metal, new Vector3(0.06f, 0.44f, 0.18f), new Vector3(0.04f, 0.05f, 0.42f), new Vector3(0f, -12f, 0f));
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Heartstrike Spear: an anti-tank mine on a rod. Damage 2, Shots 1, Penetration 6, +0% accuracy, Range 10 m; no
        /// keywords. Carried by the Kobold Heartstrike Spear Team.
        /// </summary>
        public static WeaponTemplate EnsureHeartstrikeSpear()
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/HeartstrikeSpear.asset", w =>
            {
                w.displayName = "Heartstrike Spear";
                w.baseDamage = 2; w.shots = 1;
                w.hasPenetration = true; w.penetration = 6;
                w.accuracyBonus = 0;
                w.range = 10f;
                w.keywords = new List<Keyword>();
            }, w =>
            {
                // Changed later: Damage 5 → 2, Range 30 → 10 m (once).
                if (w.baseDamage == 5) w.baseDamage = 2;
                if (w.range == 30f) w.range = 10f;
            });
        }

        /// <summary>
        /// Kobold Heartstrike Spear Team (Specialist, Draconis Imperialis): 1 Kobold Sergeant (leader) + 4 Kobold Riflemen, with
        /// the Kobold Militiaman's stats (Health 5, Armor 0, Accuracy 50%, Move 20 m; Biological, Swarm), each carrying only a
        /// Heartstrike Spear. The Kobold model holding an anti-tank mine on a rod. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureKoboldHeartstrikeSpearTeam(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var spear = EnsureHeartstrikeSpear();

            SoldierTemplate Kobold(string file, string name, bool sergeant)
            {
                var t = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", k =>
                {
                    k.displayName = name;
                    k.health = 5; k.armorLevel = 0; k.accuracy = 50; k.movementRange = 20f;   // the Kobold Militiaman's
                    k.keywords = new List<Keyword> { keywords["Biological"], keywords["Swarm"] };
                    k.abilities = new List<Ability>();
                    k.weapons = new List<WeaponTemplate> { spear };
                    k.primaryWeapon = spear;
                    k.radius = 0.33f;
                    k.height = 1.2f;
                });
                if (t.prefab == null || t.prefab.transform.Find("Model/Anti-tank Mine") == null)
                {
                    t.prefab = BuildKoboldPrefab(file, t, sergeant, heartstrike: true);
                    EditorUtility.SetDirty(t);
                }
                return t;
            }

            var sergeant = Kobold("KoboldSpearSergeant", "Kobold Sergeant", true);
            var rifleman = Kobold("KoboldSpearRifleman", "Kobold Rifleman", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/KoboldHeartstrikeSpearTeam.asset", u =>
            {
                u.displayName = "Kobold Heartstrike Spear Team";
                u.role = UnitRole.Specialist;
                u.description = HeartstrikeDescription;
                u.leader = sergeant;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = rifleman, count = 4 } };
                u.deploymentSpacing = 1.2f;
            }, u => { if (!u.description.Contains("Specialist") || u.description.Contains("30 m")) u.description = HeartstrikeDescription; });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        private const string HeartstrikeDescription = "An anti-tank squad of kobolds conditioned for suicidal bravery. While this team can clear almost any tank in the galaxy their frail nature makes them vulnerable to any infantry coordinating with armor. Each of the five kobolds carries a Heartstrike Spear (2 damage, penetration 6, 10 m), enough to do 3 damage to any tank, so they must get close; but with 5 health and no armor they fall to rifle fire. A Specialist, so you can field more than one.";

        /// <summary>
        /// Kobold Mechanist (Specialist, Draconis Imperialis): 1 Kobold Mechanist with the Kobold Militiaman's stats but Armor 1
        /// and the Solo keyword (Health 5, Accuracy 50%, Move 20 m; Biological, Swarm, Solo), an Assault Rifle (the Draconis
        /// "Fang Caster") and a Repair Kit carried as standard equipment. The Kobold model with goggles, shoulder plates, a
        /// tool pack and a wrench. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureKoboldMechanist(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            EnsureEquipment();
            var repairKit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/RepairKit.asset");
            var mechanist = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/KoboldMechanist.asset", t =>
            {
                t.displayName = "Kobold Mechanist";
                t.health = 5; t.armorLevel = 1; t.accuracy = 50; t.movementRange = 20f;   // the Militiaman's, but Armor 1
                t.keywords = new List<Keyword> { keywords["Biological"], keywords["Swarm"], keywords["Solo"] };
                t.abilities = new List<Ability>();
                t.weapons = new List<WeaponTemplate> { rifle };
                t.primaryWeapon = rifle;
                t.equipment = new List<Equipment> { repairKit };
                t.radius = 0.33f;
                t.height = 1.2f;
            });
            if (mechanist.prefab == null)
            {
                mechanist.prefab = BuildKoboldPrefab("KoboldMechanist", mechanist, false, mechanist: true);
                EditorUtility.SetDirty(mechanist);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/KoboldMechanist.asset", u =>
            {
                u.displayName = "Kobold Mechanist";
                u.role = UnitRole.Specialist;
                u.description = "A Kobold engineer who keeps the Empire's war machines running. The Mechanist has the Kobold Militiaman's stats but a little armor (5 health, Armor Level 1, 50% accuracy, 20 m a move) and fights alone (Solo), with a Fang Caster (the Draconis Assault Rifle: 4 damage, penetration 1, 20 m). Its Repair Kit restores 10 health to a friendly Mechanical soldier within 5 m, such as a damaged Tyrant Hover-tank, as its action; it can't be used on one at full health. Keep it close behind your machines and out of the line of fire. A Specialist, so you can field more than one.";
                u.leader = mechanist;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// The Drakkin's glaive, as two weapons:
        ///   Dragon Glaive (Range): the rifle built into its head. Damage 5, Shots 1, Penetration 1, +0, Range 20 m.
        ///   Dragon Glaive (melee): the blade. Damage 5, Shots 1, Penetration 2, +25% accuracy, Range 2 m; Melee.
        /// </summary>
        public static (WeaponTemplate ranged, WeaponTemplate melee) EnsureDragonGlaive(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            var ranged = GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/DragonGlaiveRanged.asset", w =>
            {
                w.displayName = "Dragon Glaive (Range)";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 1;
                w.accuracyBonus = 0;
                w.range = 20f;   // like the Assault Rifle
                w.keywords = new List<Keyword>();
            });
            var melee = GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/DragonGlaiveMelee.asset", w =>
            {
                w.displayName = "Dragon Glaive (melee)";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 2;
                w.accuracyBonus = 25;
                w.range = 2f;    // like the game's other melee weapons
                w.keywords = new List<Keyword> { keywords["Melee"] };
            });
            return (ranged, melee);
        }

        /// <summary>
        /// Drakkin Squad (Infantry, Draconis Imperialis): 1 Drakkin Sergeant (leader) + 4 Drakkin Footmen. All
        /// Health 10, Armor 2, Accuracy 75%, Move 10 m; Biological; Dragon Glaive (Range) (primary) and Dragon Glaive (melee),
        /// which they switch to in close range. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureDrakkinSquad(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var (ranged, melee) = EnsureDragonGlaive(keywords);

            SoldierTemplate Drakkin(string file, string name, bool sergeant)
            {
                var s = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", t =>
                {
                    t.displayName = name;
                    t.health = 10; t.armorLevel = 2; t.accuracy = 75; t.movementRange = 10f;
                    t.keywords = new List<Keyword> { keywords["Biological"] };
                    t.abilities = new List<Ability>();
                    t.weapons = new List<WeaponTemplate> { ranged, melee };
                    t.primaryWeapon = ranged;
                    t.radius = 0.4f;
                    t.height = 2.2f;   // slightly taller than a human
                });
                if (s.prefab == null)
                {
                    s.prefab = BuildDrakkinPrefab(file, s, sergeant);
                    EditorUtility.SetDirty(s);
                }
                return s;
            }

            var sergeantTemplate = Drakkin("DrakkinSergeant", "Drakkin Sergeant", true);
            var footman = Drakkin("DrakkinFootman", "Drakkin Footman", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/DrakkinSquad.asset", u =>
            {
                u.displayName = "Drakkin Squad";
                u.role = UnitRole.Infantry;
                u.description = "Five Drakkin warriors, a Sergeant and four Footmen (10 health, Armor Level 2, 75% accuracy each), armed with Dragon Glaives: polearms with a rifle built into the head. They shoot out to 20 m (5 damage, penetration 1), and when an enemy comes within 2 m they switch to the blade (5 damage, penetration 2, +25% accuracy). Tough for infantry, but slow at 10 m a move. Infantry can be taken more than once.";
                u.leader = sergeantTemplate;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = footman, count = 4 } };
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Twin Raptor Pistols: a pair of pistols fired together. Damage 4, Shots 2, Penetration 1, Accuracy Bonus 0, Range
        /// 20 m; Pistol (usable in close range). Carried by the Drakkin Skymaster Squad.
        /// </summary>
        public static WeaponTemplate EnsureTwinRaptorPistols(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/TwinRaptorPistols.asset", w =>
            {
                w.displayName = "Twin Raptor Pistols";
                w.baseDamage = 4; w.shots = 2;
                w.hasPenetration = true; w.penetration = 1;
                w.accuracyBonus = 0;
                w.range = 20f;
                w.keywords = new List<Keyword> { keywords["Pistol"] };
            });
        }

        /// <summary>
        /// Drakkin Skymaster Squad (Specialist, Draconis Imperialis): 1 Drakkin Skylord (leader) + 4 Drakkin
        /// Skymasters, with the Drakkin Footman's stats but Move 40 m and the Jump Pack keyword (climbing onto objects
        /// costs no movement): Health 10, Armor 2, Accuracy 75%; Biological, Jump Pack; Twin Raptor Pistols. Drakkin with
        /// jetpacks in place of wings, holding a pistol in each hand. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureDrakkinSkymasterSquad(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var pistols = EnsureTwinRaptorPistols(keywords);

            SoldierTemplate Skymaster(string file, string name, bool leader)
            {
                var s = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", t =>
                {
                    t.displayName = name;
                    t.health = 10; t.armorLevel = 2; t.accuracy = 75; t.movementRange = 40f;   // the Footman's, but Move 40
                    t.keywords = new List<Keyword> { keywords["Biological"], keywords["Jump Pack"] };
                    t.abilities = new List<Ability>();
                    t.weapons = new List<WeaponTemplate> { pistols };
                    t.primaryWeapon = pistols;
                    t.radius = 0.4f;
                    t.height = 2.2f;
                });
                if (s.prefab == null)
                {
                    s.prefab = BuildDrakkinPrefab(file, s, leader, skymaster: true);
                    EditorUtility.SetDirty(s);
                }
                return s;
            }

            var skylord = Skymaster("DrakkinSkylord", "Drakkin Skylord", true);
            var skymaster = Skymaster("DrakkinSkymaster", "Drakkin Skymaster", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/DrakkinSkymasterSquad.asset", u =>
            {
                u.displayName = "Drakkin Skymaster Squad";
                u.role = UnitRole.Specialist;
                u.description = "Drakkin shock troops on jetpacks: a Skylord and four Skymasters (10 health, Armor Level 2, 75% accuracy). They move 40 m (80 m sprinting), and their Jump Packs carry them onto walls, crates and anything else they can climb at no extra cost, so they can strike anywhere on the field. Each fires Twin Raptor Pistols (2 shots, 4 damage, penetration 1, 20 m), pistols they can still use in close range. A Specialist, so you can field more than one.";
                u.leader = skylord;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = skymaster, count = 4 } };
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Tyrant Railgun: Damage 5, Shots 1, Penetration 7, Accuracy Bonus 0, Range 50 m; Manual Load (fires once a turn).
        /// Mounted on the Draconis Tyrant Hover-tank.
        /// </summary>
        public static WeaponTemplate EnsureTyrantRailgun(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/TyrantRailgun.asset", w =>
            {
                w.displayName = "Tyrant Railgun";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 7;
                w.accuracyBonus = 0;
                w.range = 50f;
                w.keywords = new List<Keyword> { keywords["Manual Load"] };
            });
        }

        /// <summary>
        /// Tyrant Hover-tank (Heavy Support, Draconis Imperialis): 1 Tyrant Hover-tank (Health 15, Armor 4, Accuracy 100%, Move
        /// 30 m; Mechanical, Unstable, Hover (terrain can't reduce its movement); Tyrant Railgun). A dagger-shaped tank
        /// hovering just off the ground, a railgun turret on top and a Kobold pilot in the cockpit at the front. A wide body
        /// (radius 1.8 m, like the Sagittarius MBT). Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureTyrantHoverTank(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var railgun = EnsureTyrantRailgun(keywords);
            var tank = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/TyrantHoverTank.asset", s =>
            {
                s.displayName = "Tyrant Hover-tank";
                s.health = 15; s.armorLevel = 4; s.accuracy = 100; s.movementRange = 30f;
                s.keywords = new List<Keyword> { keywords["Mechanical"], keywords["Unstable"], keywords["Hover"] };
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate> { railgun };
                s.primaryWeapon = railgun;
                s.radius = 1.8f;
                s.height = 2.0f;
            });
            if (tank.prefab == null)
            {
                tank.prefab = BuildTyrantPrefab("TyrantHoverTank", tank);
                EditorUtility.SetDirty(tank);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/TyrantHoverTank.asset", u =>
            {
                u.displayName = "Tyrant Hover-tank";
                u.role = UnitRole.HeavySupport;
                u.description = "A dagger-shaped Draconis hover-tank flown by a Kobold pilot. Its Tyrant Railgun (5 damage, penetration 7, 50 m, once a turn) punches through any armor in the game for 150% damage, and it has 100% accuracy. It glides 30 m a move, and terrain can't slow it (Hover): hills, water and climbing onto obstacles cost it nothing extra, though it still has to go around anything that blocks its way. Being Mechanical it can't sprint. With 15 health and Armor Level 4 it shrugs off small arms, and when destroyed it has a 10% chance to explode (Unstable). Heavy Support, so you can field more than one.";
                u.leader = tank;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A placeholder Tyrant Hover-tank built from primitives, facing +z: a dagger-shaped hull (a long blade body coming to
        /// a point at the front, a raised spine, a crossguard of side fins and an engine "pommel" at the back) hovering
        /// 0.75 m off the ground on glowing lift pads, a railgun turret (twin rails with glowing coils) set back on top, and
        /// an open cockpit on the point at the front with a Kobold pilot. The hull uses the primary colour (the faction's colour when deployed)
        /// with gold trim.
        /// </summary>
        private static GameObject BuildTyrantPrefab(string name, SoldierTemplate template)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var hull = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var dark = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var glow = GetOrCreateMaterial("Plasma_Glow", new Color(0.45f, 0.9f, 1f));
            var flame = GetOrCreateMaterial("Jet_Flame", new Color(1f, 0.55f, 0.12f));
            var scales = hull;   // the Kobold pilot's scales: the faction's colour, like every Kobold's
            var eye = GetOrCreateMaterial("Dragon_Eye", new Color(1f, 0.6f, 0.05f));
            var glass = GetOrCreateMaterial("Cockpit_Glass", new Color(0.3f, 0.55f, 0.6f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);

            // The blade: a flat hull narrowing to a point at the front, with a raised spine down the middle.
            Part(model, "Hull", PrimitiveType.Cube, hull, new Vector3(0f, 1.0f, -0.5f), new Vector3(2.4f, 0.45f, 3.8f));
            Part(model, "Blade Tip", PrimitiveType.Cube, hull, new Vector3(0f, 1.0f, 1.35f), new Vector3(1.7f, 0.42f, 1.7f), new Vector3(0f, 45f, 0f));
            Part(model, "Underside", PrimitiveType.Cube, dark, new Vector3(0f, 0.8f, -0.6f), new Vector3(1.8f, 0.1f, 3.2f));
            Part(model, "Spine", PrimitiveType.Cube, gold, new Vector3(0f, 1.27f, -1.1f), new Vector3(0.14f, 0.1f, 2.6f));
            // The crossguard: swept side fins near the back.
            Part(model, "Crossguard", PrimitiveType.Cube, gold, new Vector3(0f, 1.05f, -1.5f), new Vector3(3.6f, 0.25f, 0.45f));
            foreach (float side in new[] { -1f, 1f })
                Part(model, "Fin", PrimitiveType.Cube, hull, new Vector3(side * 1.75f, 1.2f, -1.65f), new Vector3(0.18f, 0.55f, 0.8f), new Vector3(0f, side * -15f, 0f));
            // The pommel: the engine block at the back, its thrusters glowing.
            Part(model, "Engine", PrimitiveType.Cube, dark, new Vector3(0f, 1.0f, -2.6f), new Vector3(1.4f, 0.5f, 0.6f));
            foreach (float x in new[] { -0.4f, 0.4f })
                Part(model, "Thruster", PrimitiveType.Cylinder, flame, new Vector3(x, 1.0f, -2.92f), new Vector3(0.34f, 0.04f, 0.34f), new Vector3(90f, 0f, 0f));

            // Hovering: the hull floats about 0.75 m up on glowing lift pads; nothing touches the ground.
            foreach (float x in new[] { -0.75f, 0.75f })
                foreach (float z in new[] { 0.6f, -1.9f })
                    Part(model, "Lift Pad", PrimitiveType.Cylinder, glow, new Vector3(x, 0.72f, z), new Vector3(0.7f, 0.03f, 0.7f));

            // The turret, set back on top, with the railgun: twin rails and glowing coils, pointing forward over the bow.
            Part(model, "Turret Ring", PrimitiveType.Cylinder, dark, new Vector3(0f, 1.26f, -1.0f), new Vector3(1.3f, 0.05f, 1.3f));
            Part(model, "Turret", PrimitiveType.Cube, hull, new Vector3(0f, 1.52f, -1.0f), new Vector3(1.1f, 0.45f, 1.3f));
            Part(model, "Turret Trim", PrimitiveType.Cube, gold, new Vector3(0f, 1.76f, -1.0f), new Vector3(0.9f, 0.05f, 1.1f));
            foreach (float x in new[] { -0.13f, 0.13f })
                Part(model, "Rail", PrimitiveType.Cube, dark, new Vector3(x, 1.58f, 0.0f), new Vector3(0.09f, 0.14f, 2.0f));
            foreach (float z in new[] { -0.2f, 0.3f, 0.8f })
                Part(model, "Coil", PrimitiveType.Cube, glow, new Vector3(0f, 1.58f, z), new Vector3(0.42f, 0.2f, 0.06f));

            // The cockpit at the front, on the blade's point: an open tub behind a windscreen, with the Kobold pilot.
            Part(model, "Cockpit", PrimitiveType.Cube, dark, new Vector3(0f, 1.28f, 1.55f), new Vector3(0.7f, 0.16f, 0.8f));
            Part(model, "Windscreen", PrimitiveType.Cube, glass, new Vector3(0f, 1.42f, 1.98f), new Vector3(0.62f, 0.28f, 0.04f), new Vector3(-35f, 0f, 0f));
            Part(model, "Pilot", PrimitiveType.Capsule, scales, new Vector3(0f, 1.38f, 1.5f), new Vector3(0.3f, 0.18f, 0.24f));
            Part(model, "Pilot Head", PrimitiveType.Sphere, scales, new Vector3(0f, 1.62f, 1.55f), new Vector3(0.24f, 0.22f, 0.26f));
            Part(model, "Pilot Snout", PrimitiveType.Cube, scales, new Vector3(0f, 1.59f, 1.71f), new Vector3(0.12f, 0.09f, 0.16f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Pilot Eye", PrimitiveType.Sphere, eye, new Vector3(side * 0.07f, 1.66f, 1.66f), Vector3.one * 0.05f);
                Part(model, "Pilot Horn", PrimitiveType.Cube, gold, new Vector3(side * 0.07f, 1.76f, 1.49f), new Vector3(0.03f, 0.1f, 0.03f), new Vector3(-35f, 0f, 0f));
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// A placeholder Drakkin built from primitives, facing +z: an upright, anthropomorphic dragon about 2.2 m tall with
        /// a snouted head and horns, folded wings and a tail, holding a glaive whose head carries a rifle's receiver and barrel
        /// below the blade. Scales use the primary colour material (the faction's colour when deployed); the Sergeant has a
        /// gold crest and shoulder plates. The Honorguard (the Dragon Hierarch's escort) wear a gold breastplate, helm and
        /// shoulder plates, and a crimson cape. Skymasters have a jetpack (twin thrusters with glowing nozzles) in place of wings
        /// and hold a pistol in each hand instead of the glaive.
        /// </summary>
        /// <param name="headtaker">A Headtaker: white scales (not the faction's colour) and red eyes, like X'tara, holding an
        /// energy spear with a glowing blue head.</param>
        private static GameObject BuildDrakkinPrefab(string name, SoldierTemplate template, bool sergeant, bool honorguard = false, bool skymaster = false, bool exemplar = false,
            bool headtaker = false)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var scales = headtaker ? GetOrCreateMaterial("Dragon_White", new Color(0.93f, 0.93f, 0.95f))
                                   : GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var horn = GetOrCreateMaterial("Dragon_Horn", new Color(0.86f, 0.82f, 0.7f));
            var eye = headtaker ? GetOrCreateMaterial("Dragon_Red_Eye", new Color(0.9f, 0.05f, 0.05f))
                                : GetOrCreateMaterial("Dragon_Eye", new Color(1f, 0.6f, 0.05f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var blade = GetOrCreateMaterial("Sword_Blade", new Color(0.8f, 0.82f, 0.85f));
            var shaft = GetOrCreateMaterial("Wood", new Color(0.45f, 0.3f, 0.18f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = sergeant;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);

            // Legs (digitigrade feet with claws), body, head with a snout, horns and eyes.
            foreach (float side in new[] { -1f, 1f })
            {
                Part(root, "Thigh", PrimitiveType.Capsule, scales, new Vector3(side * 0.16f, 0.72f, 0f), new Vector3(0.22f, 0.3f, 0.24f));
                Part(root, "Shin", PrimitiveType.Capsule, scales, new Vector3(side * 0.16f, 0.3f, -0.05f), new Vector3(0.16f, 0.26f, 0.16f), new Vector3(-12f, 0f, 0f));
                Part(root, "Foot", PrimitiveType.Cube, scales, new Vector3(side * 0.16f, 0.05f, 0.1f), new Vector3(0.18f, 0.1f, 0.34f));
                Part(root, "Toe Claw", PrimitiveType.Cube, horn, new Vector3(side * 0.16f, 0.04f, 0.3f), new Vector3(0.12f, 0.05f, 0.08f));
                Part(root, "Arm", PrimitiveType.Capsule, scales, new Vector3(side * 0.34f, 1.42f, 0.08f), new Vector3(0.14f, 0.3f, 0.14f), new Vector3(-30f, 0f, 0f));
                Part(root, "Horn", PrimitiveType.Cube, horn, new Vector3(side * 0.09f, 2.12f, -0.08f), new Vector3(0.05f, 0.24f, 0.05f), new Vector3(-35f, 0f, side * 10f));
                Part(root, "Eye", PrimitiveType.Cube, eye, new Vector3(side * 0.1f, 1.98f, 0.13f), new Vector3(0.05f, 0.04f, 0.04f));
                // Wings, folded against the back, tips up (Skymasters wear a jetpack instead).
                if (!skymaster) Part(root, "Wing", PrimitiveType.Cube, scales, new Vector3(side * 0.22f, 1.65f, -0.24f), new Vector3(0.04f, 0.95f, 0.5f), new Vector3(-10f, side * -25f, 0f));
            }
            Part(root, "Torso", PrimitiveType.Capsule, scales, new Vector3(0f, 1.32f, 0f), new Vector3(0.48f, 0.42f, 0.36f));
            Part(root, "Belly Plates", PrimitiveType.Cube, horn, new Vector3(0f, 1.25f, 0.16f), new Vector3(0.26f, 0.5f, 0.06f));
            Part(root, "Neck", PrimitiveType.Capsule, scales, new Vector3(0f, 1.78f, 0.02f), new Vector3(0.16f, 0.14f, 0.16f));
            Part(root, "Head", PrimitiveType.Cube, scales, new Vector3(0f, 1.97f, 0.02f), new Vector3(0.24f, 0.22f, 0.26f));
            Part(root, "Snout", PrimitiveType.Cube, scales, new Vector3(0f, 1.92f, 0.2f), new Vector3(0.16f, 0.12f, 0.22f));
            // Tail, curving down behind.
            Part(root, "Tail", PrimitiveType.Capsule, scales, new Vector3(0f, 0.8f, -0.42f), new Vector3(0.16f, 0.36f, 0.16f), new Vector3(-50f, 0f, 0f));
            Part(root, "Tail Tip", PrimitiveType.Capsule, scales, new Vector3(0f, 0.35f, -0.78f), new Vector3(0.1f, 0.24f, 0.1f), new Vector3(-75f, 0f, 0f));
            if (sergeant)
            {
                Part(root, "Crest", PrimitiveType.Cube, gold, new Vector3(0f, 2.12f, 0f), new Vector3(0.05f, 0.14f, 0.3f));
                foreach (float side in new[] { -1f, 1f })
                    Part(root, "Shoulder Plate", PrimitiveType.Cube, gold, new Vector3(side * 0.3f, 1.62f, 0f), new Vector3(0.2f, 0.08f, 0.26f), new Vector3(0f, 0f, side * -18f));
            }
            if (honorguard || exemplar)
            {
                var cape = GetOrCreateMaterial("Dragon_Cape", new Color(0.55f, 0.07f, 0.09f));
                Part(root, "Breastplate", PrimitiveType.Cube, gold, new Vector3(0f, 1.36f, 0.17f), new Vector3(0.42f, 0.5f, 0.08f));
                Part(root, "Helm", PrimitiveType.Cube, gold, new Vector3(0f, 2.06f, 0.0f), new Vector3(0.27f, 0.08f, 0.3f));
                Part(root, "Helm Crest", PrimitiveType.Cube, cape, new Vector3(0f, 2.16f, -0.04f), new Vector3(0.05f, 0.12f, 0.34f));
                foreach (float side in new[] { -1f, 1f })
                    Part(root, "Shoulder Plate", PrimitiveType.Cube, gold, new Vector3(side * 0.3f, 1.62f, 0f), new Vector3(0.22f, 0.09f, 0.28f), new Vector3(0f, 0f, side * -18f));
                Part(root, "Cape", PrimitiveType.Cube, cape, new Vector3(0f, 1.12f, -0.27f), new Vector3(0.5f, 1.05f, 0.04f), new Vector3(8f, 0f, 0f));
            }

            if (exemplar)
            {
                // The Exemplar: a tall gold crest and a gold gorget over the Honorguard's armor; the Ceremonial Blade held
                // upright in the right hand, the Raptor Pistol holstered at the left hip.
                Part(root, "Exemplar Crest", PrimitiveType.Cube, gold, new Vector3(0f, 2.28f, -0.04f), new Vector3(0.05f, 0.26f, 0.3f));
                Part(root, "Gorget", PrimitiveType.Cube, gold, new Vector3(0f, 1.72f, 0.1f), new Vector3(0.3f, 0.08f, 0.1f));
                Part(root, "Blade", PrimitiveType.Cube, blade, new Vector3(0.42f, 1.75f, 0.32f), new Vector3(0.03f, 1.1f, 0.12f));
                Part(root, "Blade Guard", PrimitiveType.Cube, gold, new Vector3(0.42f, 1.18f, 0.32f), new Vector3(0.08f, 0.04f, 0.3f));
                Part(root, "Blade Grip", PrimitiveType.Cylinder, metal, new Vector3(0.42f, 1.06f, 0.32f), new Vector3(0.04f, 0.1f, 0.04f));
                Part(root, "Holster", PrimitiveType.Cube, metal, new Vector3(-0.3f, 1.0f, 0.06f), new Vector3(0.07f, 0.2f, 0.12f));
                Part(root, "Raptor Pistol", PrimitiveType.Cube, metal, new Vector3(-0.3f, 1.14f, 0.1f), new Vector3(0.06f, 0.08f, 0.2f));
            }
            else if (skymaster)
            {
                var flame = GetOrCreateMaterial("Jet_Flame", new Color(1f, 0.55f, 0.12f));
                // The jetpack: a pack on the back with a thruster on each side, nozzles glowing.
                Part(root, "Jetpack", PrimitiveType.Cube, metal, new Vector3(0f, 1.48f, -0.3f), new Vector3(0.5f, 0.56f, 0.2f));
                foreach (float side in new[] { -1f, 1f })
                {
                    Part(root, "Thruster", PrimitiveType.Cylinder, metal, new Vector3(side * 0.36f, 1.46f, -0.34f), new Vector3(0.2f, 0.38f, 0.2f));
                    Part(root, "Thruster Fin", PrimitiveType.Cube, gold, new Vector3(side * 0.48f, 1.7f, -0.34f), new Vector3(0.04f, 0.24f, 0.16f));
                    Part(root, "Nozzle", PrimitiveType.Cylinder, flame, new Vector3(side * 0.36f, 1.06f, -0.34f), new Vector3(0.15f, 0.04f, 0.15f));
                    // A pistol in each hand, aimed forward.
                    Part(root, "Pistol", PrimitiveType.Cube, metal, new Vector3(side * 0.36f, 1.2f, 0.34f), new Vector3(0.07f, 0.1f, 0.24f));
                    Part(root, "Pistol Grip", PrimitiveType.Cube, metal, new Vector3(side * 0.36f, 1.11f, 0.27f), new Vector3(0.06f, 0.12f, 0.06f), new Vector3(15f, 0f, 0f));
                    Part(root, "Pistol Muzzle", PrimitiveType.Cylinder, gold, new Vector3(side * 0.36f, 1.22f, 0.48f), new Vector3(0.04f, 0.02f, 0.04f), new Vector3(90f, 0f, 0f));
                }
            }
            else if (headtaker)
            {
                // The energy spear, held upright in the right hand: a dark metal shaft, a gold collar and a long, glowing blue
                // blade of energy for a head.
                var energy = GetOrCreateMaterial("Energy_Blade", new Color(0.35f, 0.78f, 1f));
                Part(root, "Spear Shaft", PrimitiveType.Cylinder, metal, new Vector3(0.42f, 1.3f, 0.28f), new Vector3(0.05f, 1.1f, 0.05f));
                Part(root, "Spear Collar", PrimitiveType.Cylinder, gold, new Vector3(0.42f, 2.42f, 0.28f), new Vector3(0.09f, 0.05f, 0.09f));
                Part(root, "Energy Blade", PrimitiveType.Cube, energy, new Vector3(0.42f, 2.72f, 0.28f), new Vector3(0.03f, 0.55f, 0.12f));
                Part(root, "Energy Blade Tip", PrimitiveType.Cube, energy, new Vector3(0.42f, 3.02f, 0.28f), new Vector3(0.025f, 0.09f, 0.09f), new Vector3(45f, 0f, 0f));
            }
            else
            {
                // The glaive, held upright in the right hand: a long shaft, a rifle receiver and barrel below the blade.
                Part(root, "Glaive Shaft", PrimitiveType.Cylinder, shaft, new Vector3(0.42f, 1.25f, 0.28f), new Vector3(0.05f, 1.05f, 0.05f));
                Part(root, "Glaive Receiver", PrimitiveType.Cube, metal, new Vector3(0.42f, 2.36f, 0.3f), new Vector3(0.09f, 0.2f, 0.12f));
                Part(root, "Glaive Barrel", PrimitiveType.Cylinder, metal, new Vector3(0.42f, 2.36f, 0.5f), new Vector3(0.035f, 0.16f, 0.035f), new Vector3(90f, 0f, 0f));
                Part(root, "Glaive Blade", PrimitiveType.Cube, blade, new Vector3(0.42f, 2.62f, 0.34f), new Vector3(0.02f, 0.38f, 0.14f), new Vector3(-8f, 0f, 0f));
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Most Holy Army of The Rask Divine Collective

        /// <summary>
        /// The Rask's weapons: the Assault Rifle is the "Solntse Laser Rifle" (an alias of the same stat block) with Damage +2
        /// (4 to 6) for Rask soldiers. Added once; edits made in the Inspector are kept.
        /// </summary>
        public static void EnsureRaskWeapons(Faction rask)
        {
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            if (!rask.weaponNames.Any(n => n != null && n.weapon == rifle))
            {
                rask.weaponNames.Add(new WeaponName { weapon = rifle, name = "Solntse Laser Rifle" });
                EditorUtility.SetDirty(rask);
            }
            if (!rask.weaponAdjustments.Any(a => a != null && a.weapon == rifle))
            {
                rask.weaponAdjustments.Add(new WeaponAdjustment { weapon = rifle, damage = 2 });
                EditorUtility.SetDirty(rask);
            }
        }

        /// <summary>
        /// Rask Rifle Team (Infantry, Rask): 1 Rask Superior (leader) + 19 Rask Riflemen, with the Kobold Militiaman's stats
        /// but Armor 1 and Accuracy 75% (Health 5, Armor 1, Accuracy 75%, Move 20 m; Biological, Swarm). Each carries an Assault Rifle, which the Rask call
        /// the "Solntse Laser Rifle" and which does 6 damage for them (see <see cref="EnsureRaskWeapons"/>). Anthropomorphic
        /// rats, two-thirds of a human's height, in armor. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureRaskRifleTeam(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");

            SoldierTemplate Rask(string file, string name, bool superior)
            {
                var s = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", t =>
                {
                    t.displayName = name;
                    t.health = 5; t.armorLevel = 1; t.accuracy = 75; t.movementRange = 20f;
                    t.keywords = new List<Keyword> { keywords["Biological"], keywords["Swarm"] };
                    t.abilities = new List<Ability>();
                    t.weapons = new List<WeaponTemplate> { rifle };
                    t.primaryWeapon = rifle;
                    t.radius = 0.33f;
                    t.height = 1.2f;   // two-thirds of a human's height
                });
                var built = s.prefab != null ? s.prefab.GetComponent<CapsuleCollider>() : null;
                if (s.prefab == null || built == null || !Mathf.Approximately(built.height, s.height))
                {
                    s.prefab = BuildRaskPrefab(file, s, superior);
                    EditorUtility.SetDirty(s);
                }
                return s;
            }

            var superiorTemplate = Rask("RaskSuperior", "Rask Superior", true);
            var rifleman = Rask("RaskRifleman", "Rask Rifleman", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/RaskRifleTeam.asset", u =>
            {
                u.displayName = "Rask Rifle Team";
                u.role = UnitRole.Infantry;
                u.description = "Twenty Rask riflemen, a Rask Superior and 19 Rask Riflemen: anthropomorphic rats in armor (5 health, Armor Level 1, 75% accuracy). Their Solntse Laser Rifles hit harder than other rifles (6 damage, penetration 1, 20 m). They move 20 m (40 m sprinting), and Swarm lets them spread out up to 10 m from their Superior. Infantry can be taken more than once.";
                u.leader = superiorTemplate;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = rifleman, count = 19 } };
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Rask Ultima (Commander, Rask): 1 Rask Ultima with the Rask Rifleman's stats but Health 10 and Armor 2 (Accuracy
        /// 50%, Move 20 m; Biological, Solo, Officer) and a Pistol. The Rask model with the Superior's gold crest and gorget, a
        /// purple cape and a pistol in place of the rifle. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureRaskUltima(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var pistol = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Pistol.asset");
            var ultima = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/RaskUltima.asset", t =>
            {
                t.displayName = "Rask Ultima";
                t.health = 10; t.armorLevel = 2; t.accuracy = 75; t.movementRange = 20f;   // the Rifleman's, but Health 10, Armor 2
                t.keywords = new List<Keyword> { keywords["Biological"], keywords["Solo"], keywords["Officer"] };
                t.abilities = new List<Ability>();
                t.weapons = new List<WeaponTemplate> { pistol };
                t.primaryWeapon = pistol;
                t.radius = 0.33f;
                t.height = 1.2f;
            });
            if (ultima.prefab == null)
            {
                ultima.prefab = BuildRaskPrefab("RaskUltima", ultima, true, ultima: true);
                EditorUtility.SetDirty(ultima);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/RaskUltima.asset", u =>
            {
                u.displayName = "Rask Ultima";
                u.role = UnitRole.Commander;
                u.description = "The Rask's commander: a decorated Rask officer with a gold crest and a purple cape. With 10 health and Armor Level 2 the Ultima is sturdier than the Rask it leads, but carries only a Pistol (2 damage, penetration 0, 10 m) and, as a Solo unit, is a prime target. It moves 20 m (40 m sprinting). A Commander: every army needs exactly one.";
                u.leader = ultima;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Rask Blackhand (Specialist, Rask): 1 Rask Blackhand with the Rask Ultima's stats but Armor 1 and without Officer
        /// (Health 10, Accuracy 75%, Move 20 m; Biological, Solo), an Assault Rifle (the Rask "Solntse Laser Rifle", Damage 6 for them) and a
        /// Repair Kit carried as standard equipment. The Rask model with black gauntlets, goggles, a tool pack and a wrench.
        /// Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureRaskBlackhand(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            EnsureEquipment();
            var repairKit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/RepairKit.asset");
            var blackhand = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/RaskBlackhand.asset", t =>
            {
                t.displayName = "Rask Blackhand";
                t.health = 10; t.armorLevel = 1; t.accuracy = 75; t.movementRange = 20f;   // the Rask Ultima's, but Armor 1
                t.keywords = new List<Keyword> { keywords["Biological"], keywords["Solo"] };   // no Officer
                t.abilities = new List<Ability>();
                t.weapons = new List<WeaponTemplate> { rifle };
                t.primaryWeapon = rifle;
                t.equipment = new List<Equipment> { repairKit };
                t.radius = 0.33f;
                t.height = 1.2f;
            });
            if (blackhand.prefab == null)
            {
                blackhand.prefab = BuildRaskPrefab("RaskBlackhand", blackhand, false, blackhand: true);
                EditorUtility.SetDirty(blackhand);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/RaskBlackhand.asset", u =>
            {
                u.displayName = "Rask Blackhand";
                u.role = UnitRole.Specialist;
                u.description = "A Rask combat engineer, named for the soot-black gauntlets of their trade. The Blackhand has the Rask Ultima's health, accuracy and move but lighter armor (10 health, Armor Level 1, 75% accuracy, 20 m a move) and fights alone (Solo), with a Solntse Laser Rifle (the Rask's Assault Rifle: 6 damage, penetration 1, 20 m). Its Repair Kit restores 10 health to a friendly Mechanical soldier within 5 m, such as a damaged Stinger or Intimidator, as its action; it can't be used on one at full health. A Specialist, so you can field more than one.";
                u.leader = blackhand;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Rask Redhand (Specialist, Rask): 1 Rask Redhand with the Rask Ultima's stats but Armor 1 and without Officer
        /// (Health 10, Accuracy 75%, Move 20 m; Biological, Solo), an Assault Rifle (the Rask "Solntse Laser Rifle", Damage 6
        /// for them) and a Medkit carried as standard equipment. The Rask model with red gauntlets and a medic's pack.
        /// Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureRaskRedhand(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            EnsureEquipment();
            var medkit = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/Medkit.asset");
            var redhand = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/RaskRedhand.asset", t =>
            {
                t.displayName = "Rask Redhand";
                t.health = 10; t.armorLevel = 1; t.accuracy = 75; t.movementRange = 20f;   // the Ultima's, but Armor 1
                t.keywords = new List<Keyword> { keywords["Biological"], keywords["Solo"] };   // no Officer
                t.abilities = new List<Ability>();
                t.weapons = new List<WeaponTemplate> { rifle };
                t.primaryWeapon = rifle;
                t.equipment = new List<Equipment> { medkit };
                t.radius = 0.33f;
                t.height = 1.2f;
            });
            if (redhand.prefab == null)
            {
                redhand.prefab = BuildRaskPrefab("RaskRedhand", redhand, false, redhand: true);
                EditorUtility.SetDirty(redhand);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/RaskRedhand.asset", u =>
            {
                u.displayName = "Rask Redhand";
                u.role = UnitRole.Specialist;
                u.description = "A Rask field medic, named for the red gauntlets of their trade. The Redhand has the Rask Ultima's health, accuracy and move but lighter armor (10 health, Armor Level 1, 75% accuracy, 20 m a move) and fights alone (Solo), with a Solntse Laser Rifle (the Rask's Assault Rifle: 6 damage, penetration 1, 20 m). Its Medkit restores 5 health to a friendly Biological soldier within 5 m, such as a wounded Rask rifleman or the Ultima, as its action; it can't be used on one at full health. A Specialist, so you can field more than one.";
                u.leader = redhand;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A placeholder Rask built from primitives, facing +z: an upright, anthropomorphic rat (1.2 m) with a long pointed
        /// snout, round ears and a long thin tail, in armor (breastplate and helmet in the primary colour, so the faction's
        /// colour when deployed; grey metal pauldrons and greaves), holding a rifle. Fur is grey-brown. The Superior has a gold
        /// helmet crest and gorget.
        /// </summary>
        private static GameObject BuildRaskPrefab(string name, SoldierTemplate template, bool superior, bool ultima = false, bool blackhand = false, bool redhand = false)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var armor = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var fur = GetOrCreateMaterial("Rask_Fur", new Color(0.45f, 0.4f, 0.36f));
            var skin = GetOrCreateMaterial("Rask_Skin", new Color(0.86f, 0.62f, 0.6f));
            var steel = GetOrCreateMaterial("Rask_Steel", new Color(0.52f, 0.53f, 0.56f));
            var eye = GetOrCreateMaterial("Rask_Eye", new Color(0.08f, 0.06f, 0.06f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = superior;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            // The parts below are laid out for a 1.2 m rat; the model is scaled to the soldier's height.
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (template.height / 1.2f);

            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Leg", PrimitiveType.Capsule, fur, new Vector3(side * 0.09f, 0.24f, 0f), new Vector3(0.12f, 0.22f, 0.13f));
                Part(model, "Greave", PrimitiveType.Cube, steel, new Vector3(side * 0.09f, 0.2f, 0.06f), new Vector3(0.12f, 0.2f, 0.03f));
                Part(model, "Foot", PrimitiveType.Cube, skin, new Vector3(side * 0.09f, 0.03f, 0.06f), new Vector3(0.1f, 0.05f, 0.2f));
                Part(model, "Arm", PrimitiveType.Capsule, fur, new Vector3(side * 0.2f, 0.62f, 0.07f), new Vector3(0.08f, 0.16f, 0.08f), new Vector3(-50f, 0f, 0f));
                Part(model, "Pauldron", PrimitiveType.Sphere, steel, new Vector3(side * 0.19f, 0.77f, 0f), new Vector3(0.14f, 0.09f, 0.16f));
                Part(model, "Ear", PrimitiveType.Cylinder, skin, new Vector3(side * 0.09f, 1.12f, -0.01f), new Vector3(0.09f, 0.01f, 0.09f), new Vector3(90f, 0f, side * 20f));
                Part(model, "Eye", PrimitiveType.Sphere, eye, new Vector3(side * 0.06f, 1.0f, 0.1f), Vector3.one * 0.035f);
            }
            Part(model, "Body", PrimitiveType.Capsule, fur, new Vector3(0f, 0.6f, 0f), new Vector3(0.3f, 0.24f, 0.24f));
            Part(model, "Breastplate", PrimitiveType.Cube, armor, new Vector3(0f, 0.64f, 0.09f), new Vector3(0.28f, 0.3f, 0.08f));
            Part(model, "Backplate", PrimitiveType.Cube, armor, new Vector3(0f, 0.64f, -0.09f), new Vector3(0.26f, 0.28f, 0.06f));
            Part(model, "Belt", PrimitiveType.Cube, metal, new Vector3(0f, 0.47f, 0f), new Vector3(0.28f, 0.04f, 0.22f));
            Part(model, "Head", PrimitiveType.Sphere, fur, new Vector3(0f, 0.98f, 0.02f), new Vector3(0.18f, 0.17f, 0.2f));
            Part(model, "Snout", PrimitiveType.Capsule, fur, new Vector3(0f, 0.95f, 0.15f), new Vector3(0.08f, 0.08f, 0.08f), new Vector3(90f, 0f, 0f));
            Part(model, "Nose", PrimitiveType.Sphere, skin, new Vector3(0f, 0.95f, 0.23f), Vector3.one * 0.03f);
            Part(model, "Helmet", PrimitiveType.Sphere, armor, new Vector3(0f, 1.05f, -0.01f), new Vector3(0.2f, 0.1f, 0.2f));
            // A long, thin tail curling behind.
            Part(model, "Tail", PrimitiveType.Capsule, skin, new Vector3(0f, 0.3f, -0.3f), new Vector3(0.035f, 0.25f, 0.035f), new Vector3(-65f, 0f, 0f));
            Part(model, "Tail Tip", PrimitiveType.Capsule, skin, new Vector3(0f, 0.1f, -0.58f), new Vector3(0.025f, 0.12f, 0.025f), new Vector3(-85f, 0f, 0f));
            if (superior)
            {
                Part(model, "Helmet Crest", PrimitiveType.Cube, gold, new Vector3(0f, 1.12f, 0f), new Vector3(0.03f, 0.06f, 0.2f));
                Part(model, "Gorget", PrimitiveType.Cube, gold, new Vector3(0f, 0.82f, 0.08f), new Vector3(0.16f, 0.05f, 0.04f));
            }
            if (ultima)
            {
                // The Ultima: a purple cape, gold epaulettes and a pistol in the right hand.
                var cape = GetOrCreateMaterial("Rask_Cape", new Color(0.36f, 0.12f, 0.46f));
                Part(model, "Cape", PrimitiveType.Cube, cape, new Vector3(0f, 0.55f, -0.15f), new Vector3(0.34f, 0.55f, 0.03f), new Vector3(10f, 0f, 0f));
                foreach (float side in new[] { -1f, 1f })
                    Part(model, "Epaulette", PrimitiveType.Cube, gold, new Vector3(side * 0.19f, 0.83f, 0f), new Vector3(0.14f, 0.03f, 0.14f));
                Part(model, "Pistol", PrimitiveType.Cube, metal, new Vector3(0.2f, 0.52f, 0.22f), new Vector3(0.04f, 0.06f, 0.16f));
                Part(model, "Pistol Grip", PrimitiveType.Cube, metal, new Vector3(0.2f, 0.47f, 0.17f), new Vector3(0.035f, 0.07f, 0.04f), new Vector3(15f, 0f, 0f));
            }
            else
            {
                if (redhand)
                {
                    // The Redhand: red gauntlets, a white medic's pack with a red cross on the back, and a cross on the arm.
                    var red = GetOrCreateMaterial("Redhand_Red", new Color(0.72f, 0.06f, 0.06f));
                    var white = GetOrCreateMaterial("Dish_White", new Color(0.88f, 0.89f, 0.9f));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Part(model, "Red Hand", PrimitiveType.Sphere, red, new Vector3(side * 0.2f, 0.52f, 0.17f), new Vector3(0.08f, 0.07f, 0.09f));
                        Part(model, "Gauntlet", PrimitiveType.Cylinder, red, new Vector3(side * 0.2f, 0.58f, 0.12f), new Vector3(0.075f, 0.05f, 0.075f), new Vector3(-50f, 0f, 0f));
                    }
                    Part(model, "Medic Pack", PrimitiveType.Cube, white, new Vector3(0f, 0.66f, -0.17f), new Vector3(0.22f, 0.24f, 0.09f));
                    Part(model, "Medic Cross", PrimitiveType.Cube, red, new Vector3(0f, 0.66f, -0.22f), new Vector3(0.12f, 0.035f, 0.01f));
                    Part(model, "Medic Cross", PrimitiveType.Cube, red, new Vector3(0f, 0.66f, -0.22f), new Vector3(0.035f, 0.12f, 0.01f));
                    Part(model, "Armband", PrimitiveType.Cylinder, white, new Vector3(-0.2f, 0.66f, 0.04f), new Vector3(0.085f, 0.02f, 0.085f), new Vector3(-50f, 0f, 0f));
                }
                if (blackhand)
                {
                    // The Blackhand: soot-black gauntlets, goggles on the helmet, a tool pack on the back and a wrench at the belt.
                    var black = GetOrCreateMaterial("Blackhand_Black", new Color(0.05f, 0.05f, 0.06f));
                    var lens = GetOrCreateMaterial("Plasma_Glow", new Color(0.45f, 0.9f, 1f));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Part(model, "Black Hand", PrimitiveType.Sphere, black, new Vector3(side * 0.2f, 0.52f, 0.17f), new Vector3(0.08f, 0.07f, 0.09f));
                        Part(model, "Gauntlet", PrimitiveType.Cylinder, black, new Vector3(side * 0.2f, 0.58f, 0.12f), new Vector3(0.075f, 0.05f, 0.075f), new Vector3(-50f, 0f, 0f));
                        Part(model, "Goggle", PrimitiveType.Cylinder, gold, new Vector3(side * 0.05f, 1.08f, 0.1f), new Vector3(0.06f, 0.015f, 0.06f), new Vector3(70f, 0f, 0f));
                        Part(model, "Goggle Lens", PrimitiveType.Cylinder, lens, new Vector3(side * 0.05f, 1.08f, 0.11f), new Vector3(0.045f, 0.01f, 0.045f), new Vector3(70f, 0f, 0f));
                    }
                    Part(model, "Tool Pack", PrimitiveType.Cube, metal, new Vector3(0f, 0.66f, -0.17f), new Vector3(0.22f, 0.24f, 0.09f));
                    Part(model, "Tool Pack Lid", PrimitiveType.Cube, black, new Vector3(0f, 0.79f, -0.17f), new Vector3(0.23f, 0.02f, 0.1f));
                    Part(model, "Wrench", PrimitiveType.Cube, steel, new Vector3(-0.16f, 0.42f, 0.06f), new Vector3(0.025f, 0.22f, 0.025f));
                    Part(model, "Wrench Head", PrimitiveType.Cube, steel, new Vector3(-0.16f, 0.31f, 0.06f), new Vector3(0.07f, 0.045f, 0.025f));
                }
                // The rifle, held across the body.
                Part(model, "Rifle", PrimitiveType.Cube, metal, new Vector3(0.08f, 0.58f, 0.24f), new Vector3(0.05f, 0.06f, 0.56f), new Vector3(0f, -12f, 0f));
                Part(model, "Rifle Emitter", PrimitiveType.Cylinder, gold, new Vector3(0.14f, 0.58f, 0.52f), new Vector3(0.04f, 0.02f, 0.04f), new Vector3(90f, 0f, 0f));
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Plasma Mortar: the Mortar Launcher's stats (Damage 5, Shots 1, Penetration 3, +0%, Range 50 m; Deployed, Manual
        /// Load, Explosive) as a weapon of its own. Carried by the Rask's Stinger Heavy Robot.
        /// </summary>
        public static WeaponTemplate EnsurePlasmaMortar(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/PlasmaMortar.asset", w =>
            {
                w.displayName = "Plasma Mortar";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 3;
                w.accuracyBonus = 0;
                w.range = 50f;
                w.keywords = new List<Keyword> { keywords["Deployed"], keywords["Manual Load"], keywords["Explosive"] };
            });
        }

        /// <summary>
        /// Stinger Heavy Robot (Heavy Support, Rask): 1 Stinger Heavy Robot (Health 25, Armor 5, Accuracy 75%, Move 30 m;
        /// Mechanical, Heavy, Robotic; Stabilizers (passive: nullifies Deployed); Plasma Mortar). A six-legged, beetle-like
        /// war machine (armored hull, angular legs) with a large cannon on its back angled up at 45 degrees. Footprint radius 1.6 m (smaller than the legs'
        /// spread). Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureStingerHeavyRobot(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var mortar = EnsurePlasmaMortar(keywords);
            var stabilizers = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/Stabilizers.asset");
            var blast = EnsurePlasmaMortarBlast(mortar);
            var robot = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/StingerHeavyRobot.asset", s =>
            {
                s.displayName = "Stinger Heavy Robot";
                s.health = 25; s.armorLevel = 5; s.accuracy = 75; s.movementRange = 30f;
                s.keywords = new List<Keyword> { keywords["Mechanical"], keywords["Heavy"], keywords["Robotic"], keywords["Large"] };
                s.abilities = new List<Ability> { stabilizers, blast };
                s.weapons = new List<WeaponTemplate>();
                s.primaryWeapon = null;
                s.radius = 1.6f;
                s.height = 3f;
            }, s =>
            {
                // The Plasma Mortar shells an area (the ability), rather than being fired at one soldier.
                s.weapons.Remove(mortar);
                if (s.primaryWeapon == mortar) s.primaryWeapon = null;
                if (!s.abilities.Contains(blast)) s.abilities.Add(blast);
            });
            // Rebuilt if missing, or if it's the first (beetle) version of the model.
            if (robot.prefab == null || robot.prefab.transform.Find("Model/Hull") == null)
            {
                robot.prefab = BuildStingerPrefab("StingerHeavyRobot", robot);
                EditorUtility.SetDirty(robot);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/StingerHeavyRobot.asset", u =>
            {
                u.displayName = "Stinger Heavy Robot";
                u.role = UnitRole.HeavySupport;
                u.description = StingerDescription;
                u.leader = robot;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 5f;
            }, u => { if (u.description.Contains("(5 damage, penetration 3, 50 m, once a turn) shells targets")) u.description = StingerDescription; });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        private const string StingerDescription = "The Rask's six-legged siege engine: a heavily armored war robot with 25 health and Armor Level 5, proof against almost everything but the heaviest guns. The Plasma Mortar on its back shells a spot up to 50 m away once a turn: everyone within 2.5 m takes 5 damage at penetration 3 (enough to hurt most armor), unless terrain shields them. Its Stabilizers let it fire even after moving. Mechanical: it strides 30 m but can't sprint. Large: friendly Biological soldiers within 5 m can shelter behind it (half-cover). Heavy Support, so you can field more than one.";

        /// <summary>
        /// The Stinger's Plasma Mortar as an area attack (like the Frag Grenade and the Mortar Team's Anti-infantry Mortar):
        /// active, once a turn, at a spot within 50 m: everyone within 2.5 m is hit with the Plasma Mortar's stats (Damage 5,
        /// Penetration 3), unless terrain shields them.
        /// </summary>
        public static Ability EnsurePlasmaMortarBlast(WeaponTemplate mortar)
        {
            EnsureFolder(DataDir, "Abilities");
            return GetOrCreate<Ability>($"{DataDir}/Abilities/PlasmaMortar.asset", a =>
            {
                a.displayName = "Plasma Mortar";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.affects = AuraAffects.Everyone;
                a.targets = AbilityTarget.Point;
                a.range = 50f;
                a.areaRadius = 2.5f;
                a.areaWeapon = mortar;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
                a.description = "Active, once per turn, as often as you like in a battle. Shell a spot within 50 m of the robot: everyone within 2.5 m takes 5 damage (penetration 3), unless terrain shields them from the blast. Firing it is the unit's action.";
            });
        }

        /// <summary>
        /// A placeholder Stinger built from primitives, facing +z: a hard-edged, six-legged war machine rather than an
        /// animal. A boxy armored hull with a ridged, sloped front shield; round sensor pods on its flanks (one with a red
        /// lens); six angular legs (three a side) of broad armor plates on dark joints, ending in hooked tips; and on its
        /// back a turret carrying a large cannon angled up at 45 degrees, with a glowing plasma muzzle. Armor plates use the
        /// primary colour (the faction's colour when deployed).
        /// </summary>
        private static GameObject BuildStingerPrefab(string name, SoldierTemplate template)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var shell = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var steel = GetOrCreateMaterial("Rask_Steel", new Color(0.52f, 0.53f, 0.56f));
            var dark = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var eye = GetOrCreateMaterial("Stinger_Eye", new Color(0.95f, 0.12f, 0.08f));
            var plasma = GetOrCreateMaterial("Plasma_Glow", new Color(0.45f, 0.9f, 1f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            // Laid out for a 3 m tall robot; scaled to the soldier's height.
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (template.height / 3f);

            // Hull: an armored box with a sloped, ridged front shield and a rear plate, on a dark under-frame.
            Part(model, "Frame", PrimitiveType.Cube, dark, new Vector3(0f, 1.35f, 0f), new Vector3(1.3f, 0.5f, 2.2f));
            Part(model, "Hull", PrimitiveType.Cube, shell, new Vector3(0f, 1.75f, -0.05f), new Vector3(1.5f, 0.9f, 1.9f));
            Part(model, "Hull Top", PrimitiveType.Cube, shell, new Vector3(0f, 2.22f, -0.15f), new Vector3(1.2f, 0.12f, 1.5f));
            Part(model, "Front Shield", PrimitiveType.Cube, shell, new Vector3(0f, 1.6f, 1.05f), new Vector3(1.25f, 1.5f, 0.22f), new Vector3(-18f, 0f, 0f));
            foreach (float x in new[] { -0.35f, 0f, 0.35f })
                Part(model, "Shield Ridge", PrimitiveType.Cube, shell, new Vector3(x, 1.62f, 1.2f), new Vector3(0.12f, 1.3f, 0.12f), new Vector3(-18f, 0f, 0f));
            Part(model, "Shield Trim", PrimitiveType.Cube, dark, new Vector3(0f, 0.92f, 0.85f), new Vector3(1.0f, 0.12f, 0.3f));
            Part(model, "Rear Plate", PrimitiveType.Cube, shell, new Vector3(0f, 1.65f, -1.05f), new Vector3(1.2f, 1.0f, 0.2f), new Vector3(12f, 0f, 0f));

            // Sensor pods on the flanks; the right one carries the red lens.
            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Pod", PrimitiveType.Sphere, shell, new Vector3(side * 0.95f, 1.85f, 0.35f), Vector3.one * 0.75f);
                Part(model, "Pod Ring", PrimitiveType.Cylinder, dark, new Vector3(side * 1.08f, 1.85f, 0.62f), new Vector3(0.42f, 0.05f, 0.42f), new Vector3(90f, 0f, 0f));
            }
            Part(model, "Lens", PrimitiveType.Sphere, eye, new Vector3(1.08f, 1.85f, 0.68f), new Vector3(0.24f, 0.24f, 0.12f));
            Part(model, "Lens", PrimitiveType.Sphere, plasma, new Vector3(-1.08f, 1.85f, 0.68f), new Vector3(0.18f, 0.18f, 0.08f));

            // Six angular legs, three a side: a broad armor plate rising out to a dark knee joint, a tapering lower plate
            // down to the ground, and a hooked tip turned inward.
            foreach (float side in new[] { -1f, 1f })
                foreach (float z in new[] { 1.05f, 0f, -1.05f })
                {
                    Part(model, "Hip", PrimitiveType.Cylinder, dark, new Vector3(side * 0.8f, 1.4f, z), new Vector3(0.38f, 0.12f, 0.38f), new Vector3(0f, 0f, 90f));
                    Part(model, "Upper Leg", PrimitiveType.Cube, shell, new Vector3(side * 1.3f, 1.72f, z), new Vector3(0.24f, 1.15f, 0.42f), new Vector3(0f, 0f, side * -56f));
                    Part(model, "Knee", PrimitiveType.Cylinder, dark, new Vector3(side * 1.78f, 2.02f, z), new Vector3(0.32f, 0.16f, 0.32f), new Vector3(0f, 0f, 90f));
                    Part(model, "Lower Leg", PrimitiveType.Cube, steel, new Vector3(side * 1.96f, 1.1f, z), new Vector3(0.2f, 1.85f, 0.3f), new Vector3(0f, 0f, side * 12f));
                    Part(model, "Shin Plate", PrimitiveType.Cube, shell, new Vector3(side * 2.02f, 1.35f, z), new Vector3(0.12f, 0.9f, 0.36f), new Vector3(0f, 0f, side * 12f));
                    Part(model, "Hook", PrimitiveType.Cube, dark, new Vector3(side * 2.08f, 0.14f, z), new Vector3(0.14f, 0.36f, 0.22f), new Vector3(0f, 0f, side * -45f));
                }

            // The cannon: a turret on the back and a long barrel pointing forward and up at 45 degrees.
            Part(model, "Turret", PrimitiveType.Cube, dark, new Vector3(0f, 2.45f, -0.4f), new Vector3(0.9f, 0.35f, 1.0f));
            Part(model, "Breech", PrimitiveType.Cube, steel, new Vector3(0f, 2.75f, -0.5f), new Vector3(0.6f, 0.5f, 0.7f), new Vector3(-45f, 0f, 0f));
            Part(model, "Barrel", PrimitiveType.Cylinder, dark, new Vector3(0f, 3.2f, -0.05f), new Vector3(0.34f, 0.85f, 0.34f), new Vector3(45f, 0f, 0f));
            foreach (float t in new[] { 0.35f, 0.75f })
                Part(model, "Coil", PrimitiveType.Cylinder, plasma, new Vector3(0f, 2.85f + t * 0.9f, -0.4f + t * 0.9f), new Vector3(0.42f, 0.04f, 0.42f), new Vector3(45f, 0f, 0f));
            Part(model, "Muzzle", PrimitiveType.Cylinder, plasma, new Vector3(0f, 3.8f, 0.55f), new Vector3(0.4f, 0.06f, 0.4f), new Vector3(45f, 0f, 0f));

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Twin Intimidator Machine Guns: the Machine Gun's stats (Damage 5, Penetration 1, +0%, Range 20 m; Deployed), but
        /// 10 shots. Copied from the Machine Gun when first created. Carried by the Rask's Intimidator Medium Robot.
        /// </summary>
        public static WeaponTemplate EnsureTwinIntimidatorMachineGuns()
        {
            EnsureFolder(DataDir, "Weapons");
            var mg = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/MachineGun.asset");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/TwinIntimidatorMachineGuns.asset", w =>
            {
                w.displayName = "Twin Intimidator Machine Guns";
                w.baseDamage = mg.baseDamage;
                w.hasPenetration = mg.hasPenetration; w.penetration = mg.penetration;
                w.accuracyBonus = mg.accuracyBonus;
                w.range = mg.range;
                w.keywords = new List<Keyword>(mg.keywords);
                w.shots = 10;
            });
        }

        /// <summary>
        /// Intimidator Medium Robot (Heavy Support, Rask): 1 Intimidator Medium Robot (Health 10, Armor 3, Accuracy 75%, Move
        /// 30 m; Mechanical, Robotic; Stabilizers (passive: nullifies Deployed); Twin Intimidator Machine Guns). A gorilla-like,
        /// four-legged robot that walks on its knuckles, with a machine gun on each shoulder. Radius 1 m. Existing assets keep
        /// their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureIntimidatorMediumRobot(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var guns = EnsureTwinIntimidatorMachineGuns();
            var stabilizers = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/Stabilizers.asset");
            var robot = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/IntimidatorMediumRobot.asset", s =>
            {
                s.displayName = "Intimidator Medium Robot";
                s.health = 10; s.armorLevel = 3; s.accuracy = 75; s.movementRange = 30f;
                s.keywords = new List<Keyword> { keywords["Mechanical"], keywords["Robotic"] };
                s.abilities = new List<Ability> { stabilizers };
                s.weapons = new List<WeaponTemplate> { guns };
                s.primaryWeapon = guns;
                s.radius = 1.0f;
                s.height = 2.6f;
            });
            if (robot.prefab == null)
            {
                robot.prefab = BuildIntimidatorPrefab("IntimidatorMediumRobot", robot);
                EditorUtility.SetDirty(robot);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/IntimidatorMediumRobot.asset", u =>
            {
                u.displayName = "Intimidator Medium Robot";
                u.role = UnitRole.HeavySupport;
                u.description = "A gorilla-like Rask war robot that knuckle-walks into battle with a machine gun on each shoulder. Its Twin Intimidator Machine Guns pour out 10 shots a volley (5 damage, penetration 1, 20 m), and its Stabilizers let it fire them even after moving 30 m. With 10 health and Armor Level 3 it shrugs off rifles and pistols, but anti-tank weapons will bring it down. Mechanical: it can't sprint. Heavy Support, so you can field more than one.";
                u.leader = robot;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 3f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A placeholder Intimidator built from primitives, facing +z: a gorilla-like robot on all fours. A massive armored
        /// chest and shoulders sloping down to small hips, long thick arms reaching down to the ground on big knuckle-fists,
        /// short back legs, a small head set low between the shoulders with a red visor, and a machine gun on a mount on each
        /// shoulder. Armor plates use the primary colour (the faction's colour when deployed).
        /// </summary>
        private static GameObject BuildIntimidatorPrefab(string name, SoldierTemplate template)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var armor = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var steel = GetOrCreateMaterial("Rask_Steel", new Color(0.52f, 0.53f, 0.56f));
            var dark = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var eye = GetOrCreateMaterial("Stinger_Eye", new Color(0.95f, 0.12f, 0.08f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            // Laid out for a 2.6 m tall robot; scaled to the soldier's height.
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (template.height / 2.6f);

            // Body: a huge chest and shoulders, sloping back and down to small hips.
            Part(model, "Chest", PrimitiveType.Sphere, dark, new Vector3(0f, 1.6f, 0.25f), new Vector3(1.5f, 1.15f, 1.15f));
            Part(model, "Chest Plate", PrimitiveType.Cube, armor, new Vector3(0f, 1.55f, 0.72f), new Vector3(0.95f, 0.75f, 0.2f), new Vector3(-15f, 0f, 0f));
            Part(model, "Back Plate", PrimitiveType.Cube, armor, new Vector3(0f, 2.05f, 0.05f), new Vector3(1.2f, 0.25f, 1.0f), new Vector3(-12f, 0f, 0f));
            Part(model, "Waist", PrimitiveType.Cylinder, steel, new Vector3(0f, 1.3f, -0.35f), new Vector3(0.55f, 0.3f, 0.55f), new Vector3(-60f, 0f, 0f));
            Part(model, "Hips", PrimitiveType.Sphere, dark, new Vector3(0f, 1.05f, -0.7f), new Vector3(0.9f, 0.6f, 0.65f));
            Part(model, "Hip Plate", PrimitiveType.Cube, armor, new Vector3(0f, 1.3f, -0.75f), new Vector3(0.75f, 0.12f, 0.55f));

            // Head: small, set low and forward between the shoulders, with a red visor.
            Part(model, "Head", PrimitiveType.Cube, armor, new Vector3(0f, 1.78f, 0.95f), new Vector3(0.45f, 0.38f, 0.42f));
            Part(model, "Brow", PrimitiveType.Cube, dark, new Vector3(0f, 1.94f, 1.12f), new Vector3(0.48f, 0.08f, 0.12f));
            Part(model, "Visor", PrimitiveType.Cube, eye, new Vector3(0f, 1.82f, 1.17f), new Vector3(0.34f, 0.07f, 0.04f));
            Part(model, "Jaw", PrimitiveType.Cube, steel, new Vector3(0f, 1.62f, 1.08f), new Vector3(0.38f, 0.12f, 0.24f));

            foreach (float side in new[] { -1f, 1f })
            {
                // Long, thick arms down to big knuckle-fists on the ground.
                Part(model, "Shoulder", PrimitiveType.Sphere, armor, new Vector3(side * 0.82f, 1.9f, 0.35f), Vector3.one * 0.62f);
                Part(model, "Upper Arm", PrimitiveType.Capsule, steel, new Vector3(side * 0.98f, 1.45f, 0.5f), new Vector3(0.36f, 0.45f, 0.36f), new Vector3(-18f, 0f, side * 12f));
                Part(model, "Elbow", PrimitiveType.Sphere, dark, new Vector3(side * 1.07f, 1.05f, 0.64f), Vector3.one * 0.32f);
                Part(model, "Forearm", PrimitiveType.Capsule, armor, new Vector3(side * 1.07f, 0.62f, 0.72f), new Vector3(0.44f, 0.42f, 0.44f), new Vector3(-8f, 0f, 0f));
                Part(model, "Fist", PrimitiveType.Cube, dark, new Vector3(side * 1.07f, 0.17f, 0.8f), new Vector3(0.48f, 0.34f, 0.5f));
                Part(model, "Knuckles", PrimitiveType.Cube, steel, new Vector3(side * 1.07f, 0.1f, 1.04f), new Vector3(0.44f, 0.14f, 0.1f));

                // Short back legs.
                Part(model, "Thigh", PrimitiveType.Capsule, steel, new Vector3(side * 0.5f, 0.78f, -0.78f), new Vector3(0.34f, 0.32f, 0.34f), new Vector3(25f, 0f, 0f));
                Part(model, "Shin", PrimitiveType.Capsule, armor, new Vector3(side * 0.5f, 0.34f, -0.9f), new Vector3(0.28f, 0.28f, 0.28f), new Vector3(-10f, 0f, 0f));
                Part(model, "Foot", PrimitiveType.Cube, dark, new Vector3(side * 0.5f, 0.06f, -0.78f), new Vector3(0.36f, 0.12f, 0.52f));

                // A machine gun on a mount on each shoulder, aimed forward, with an ammo box behind.
                Part(model, "Gun Mount", PrimitiveType.Cube, dark, new Vector3(side * 0.82f, 2.28f, 0.3f), new Vector3(0.3f, 0.22f, 0.4f));
                Part(model, "Machine Gun", PrimitiveType.Cube, dark, new Vector3(side * 0.82f, 2.46f, 0.55f), new Vector3(0.22f, 0.24f, 0.85f));
                Part(model, "Barrel Shroud", PrimitiveType.Cylinder, steel, new Vector3(side * 0.82f, 2.46f, 1.12f), new Vector3(0.14f, 0.2f, 0.14f), new Vector3(90f, 0f, 0f));
                Part(model, "Barrel", PrimitiveType.Cylinder, dark, new Vector3(side * 0.82f, 2.46f, 1.42f), new Vector3(0.07f, 0.16f, 0.07f), new Vector3(90f, 0f, 0f));
                Part(model, "Ammo Box", PrimitiveType.Cube, gold, new Vector3(side * 0.82f, 2.42f, 0.0f), new Vector3(0.3f, 0.28f, 0.3f));
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// ISF Boarding Team (Specialist, ISF): 1 Boarding Sergeant (leader) + 4 Boarding Specialists, with the ISF Rifleman's
        /// stats (Health 5, Armor 2, Accuracy 75%, Move 10 m; Biological), each carrying a Shotgun and, as standard equipment,
        /// a Combat Shield (+1 Armor, so Armor 3 in battle). Models: the ISF Trooper and Sergeant with a shotgun in place of
        /// the rifle and a shield on the left arm. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureIsfBoardingTeam(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var shotgun = EnsureShotgun();
            EnsureEquipment();
            var shield = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/CombatShield.asset");

            SoldierTemplate Boarder(string file, string name, bool sergeant)
            {
                var s = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", t =>
                {
                    t.displayName = name;
                    t.health = 5; t.armorLevel = 2; t.accuracy = 75; t.movementRange = 10f;   // the ISF Rifleman's
                    t.keywords = new List<Keyword> { keywords["Biological"] };
                    t.abilities = new List<Ability>();
                    t.weapons = new List<WeaponTemplate> { shotgun };
                    t.primaryWeapon = shotgun;
                    t.equipment = new List<Equipment> { shield };
                });
                if (s.prefab == null)
                {
                    s.prefab = BuildBoarderPrefab(file, s, sergeant);
                    EditorUtility.SetDirty(s);
                }
                return s;
            }

            var sergeantTemplate = Boarder("BoardingSergeant", "Boarding Sergeant", true);
            var specialist = Boarder("BoardingSpecialist", "Boarding Specialist", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/IsfBoardingTeam.asset", u =>
            {
                u.displayName = "ISF Boarding Team";
                u.role = UnitRole.Specialist;
                u.description = "Close-quarters assault troops trained to storm ships and strongpoints. Each carries a Shotgun (10 damage, penetration 1, 10 m) and a Combat Shield that raises their Armor Level to 3, so they can close the distance under fire and clear rooms and trenches at point-blank range. A Specialist, so you can field more than one.";
                u.leader = sergeantTemplate;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = specialist, count = 4 } };
                u.deploymentSpacing = 1.5f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A Boarding Team model: a copy of the ISF Trooper (or, for the Sergeant, the Sergeant) model with its rifle replaced
        /// by a short shotgun and a tall shield carried on the left arm.
        /// </summary>
        private static GameObject BuildBoarderPrefab(string name, SoldierTemplate template, bool sergeant)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/{(sergeant ? "Sergeant" : "Trooper")}.prefab");
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var shieldMat = GetOrCreateMaterial("Shield_Steel", new Color(0.6f, 0.62f, 0.66f));
            var armor = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));

            var root = Object.Instantiate(source);
            root.name = name;
            var sso = new SerializedObject(root.GetComponent<Soldier>());
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = sergeant;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var rifle = root.transform.Find("Weapon");
            if (rifle != null) Object.DestroyImmediate(rifle.gameObject);

            // The shotgun, held at the right hip: a short, wide body with a pump and a thick barrel.
            Part(root, "Shotgun", PrimitiveType.Cube, metal, new Vector3(0.18f, 1.2f, 0.24f), new Vector3(0.08f, 0.11f, 0.5f));
            Part(root, "Shotgun Barrel", PrimitiveType.Cylinder, metal, new Vector3(0.18f, 1.23f, 0.58f), new Vector3(0.06f, 0.14f, 0.06f), new Vector3(90f, 0f, 0f));
            Part(root, "Shotgun Pump", PrimitiveType.Cube, shieldMat, new Vector3(0.18f, 1.16f, 0.46f), new Vector3(0.07f, 0.06f, 0.16f));
            // The shield on the left arm, angled slightly outward, with a stripe in the faction's colour and a view slit.
            Part(root, "Shield", PrimitiveType.Cube, shieldMat, new Vector3(-0.34f, 1.05f, 0.24f), new Vector3(0.05f, 0.95f, 0.5f), new Vector3(0f, -15f, 0f));
            Part(root, "Shield Stripe", PrimitiveType.Cube, armor, new Vector3(-0.37f, 1.05f, 0.25f), new Vector3(0.02f, 0.9f, 0.12f), new Vector3(0f, -15f, 0f));
            Part(root, "Shield Slit", PrimitiveType.Cube, metal, new Vector3(-0.36f, 1.4f, 0.25f), new Vector3(0.03f, 0.04f, 0.3f), new Vector3(0f, -15f, 0f));

            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Master Sergeant Jakoby (Commander, ISF): 1 Master Sergeant Jakoby with the Field Commander's stats (Health 10,
        /// Armor 2, Accuracy 75%, Move 10 m; Biological, Officer, Solo) but without Lead from the front; a Shotgun, and two
        /// Frag Grenades carried as standard equipment (the Frag Grenade ability). The Field Commander
        /// model with a beret in place of the cap, a shotgun and two grenades on the belt. Existing assets keep their
        /// Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureMasterSergeantJakoby(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var shotgun = EnsureShotgun();
            EnsureEquipment();
            var grenade = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/FragGrenade.asset");
            var jakoby = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/MasterSergeantJakoby.asset", s =>
            {
                s.displayName = "Master Sergeant Jakoby";
                s.health = 10; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;   // the Field Commander's
                s.keywords = new List<Keyword> { keywords["Biological"], keywords["Officer"], keywords["Solo"] };
                s.abilities = new List<Ability>();   // no Lead from the front
                s.weapons = new List<WeaponTemplate> { shotgun };
                s.primaryWeapon = shotgun;
                s.equipment = new List<Equipment> { grenade, grenade };
            });
            if (jakoby.prefab == null)
            {
                jakoby.prefab = BuildJakobyPrefab("MasterSergeantJakoby", jakoby);
                EditorUtility.SetDirty(jakoby);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/MasterSergeantJakoby.asset", u =>
            {
                u.displayName = "Master Sergeant Jakoby";
                u.role = UnitRole.Commander;
                u.description = "A veteran ISF Master Sergeant who leads by example rather than from behind. Unlike the Field Commander he gives no accuracy bonus to nearby troops (no Lead from the front); instead he fights: a Shotgun (10 damage, penetration 1, 10 m) and two Frag Grenades to throw as his action. With 10 health and Armor Level 2 he can take a hit, but as a Solo unit he's a prime target. A Commander: every army needs exactly one.";
                u.leader = jakoby;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Master Sergeant Jakoby's model: a copy of the Field Commander model with the cap (and its crest) replaced by a beret
        /// worn tilted to one side with a gold badge, the pistol by a shotgun, and two grenades clipped to the sash.
        /// </summary>
        private static GameObject BuildJakobyPrefab(string name, SoldierTemplate template)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/FieldCommander.prefab");
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var steel = GetOrCreateMaterial("Shield_Steel", new Color(0.6f, 0.62f, 0.66f));
            var beret = GetOrCreateMaterial("Beret", new Color(0.45f, 0.08f, 0.12f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var olive = GetOrCreateMaterial("Grenade_Olive", new Color(0.33f, 0.38f, 0.2f));

            var root = Object.Instantiate(source);
            root.name = name;
            var sso = new SerializedObject(root.GetComponent<Soldier>());
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            foreach (var part in new[] { "Cap", "Crest", "Weapon" })
            {
                var t = root.transform.Find(part);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            // The beret: a soft, flat crown pulled down to one side, with a gold badge over the left eye.
            Part(root, "Beret", PrimitiveType.Sphere, beret, new Vector3(0.04f, 1.77f, -0.01f), new Vector3(0.34f, 0.1f, 0.31f), new Vector3(0f, 0f, -14f));
            Part(root, "Beret Band", PrimitiveType.Cylinder, beret, new Vector3(0f, 1.74f, 0f), new Vector3(0.27f, 0.015f, 0.27f));
            Part(root, "Beret Badge", PrimitiveType.Cube, gold, new Vector3(-0.07f, 1.77f, 0.13f), new Vector3(0.05f, 0.06f, 0.02f));
            // The shotgun, held at the right hip.
            Part(root, "Shotgun", PrimitiveType.Cube, metal, new Vector3(0.18f, 1.2f, 0.24f), new Vector3(0.08f, 0.11f, 0.5f));
            Part(root, "Shotgun Barrel", PrimitiveType.Cylinder, metal, new Vector3(0.18f, 1.23f, 0.58f), new Vector3(0.06f, 0.14f, 0.06f), new Vector3(90f, 0f, 0f));
            Part(root, "Shotgun Pump", PrimitiveType.Cube, steel, new Vector3(0.18f, 1.16f, 0.46f), new Vector3(0.07f, 0.06f, 0.16f));
            // Two frag grenades clipped to the sash.
            foreach (float x in new[] { -0.12f, 0.02f })
                Part(root, "Frag Grenade", PrimitiveType.Sphere, olive, new Vector3(x, 0.9f, 0.22f), Vector3.one * 0.09f);

            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Marshal Command Tank (Commander, ISF): 1 Marshal Command Tank with the Sagittarius MBT's stats (Health 20, Armor 4,
        /// Accuracy 75%, Move 30 m; Mechanical, Tank, Unstable; Frag Grenade usable every turn; 100mm Cannon) plus the Officer
        /// keyword. The Sagittarius MBT model with two antennae and a satellite dish on the turret. Existing assets keep their
        /// Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureMarshalCommandTank(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var cannon = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/Cannon100mm.asset");
            var grenade = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/TankFragGrenade.asset");
            var tank = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/MarshalCommandTank.asset", s =>
            {
                s.displayName = "Marshal Command Tank";
                s.health = 20; s.armorLevel = 4; s.accuracy = 75; s.movementRange = 30f;   // the Sagittarius MBT's
                s.keywords = new List<Keyword> { keywords["Mechanical"], keywords["Tank"], keywords["Unstable"], keywords["Officer"] };
                s.abilities = new List<Ability> { grenade };
                s.weapons = new List<WeaponTemplate> { cannon };
                s.primaryWeapon = cannon;
                s.radius = 1.8f;
                s.height = 2.3f;
            });
            if (tank.prefab == null)
            {
                tank.prefab = BuildMarshalPrefab("MarshalCommandTank", tank);
                EditorUtility.SetDirty(tank);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/MarshalCommandTank.asset", u =>
            {
                u.displayName = "Marshal Command Tank";
                u.role = UnitRole.Commander;
                u.description = "A Sagittarius main battle tank refitted as a mobile headquarters, its turret bristling with antennae and a satellite uplink. It fights like any Sagittarius: 20 health and Armor Level 4, a 100mm Cannon (10 damage, penetration 4, 50 m, once a turn) and a Frag Grenade every turn. It moves 30 m but, being Mechanical, can't sprint, and when destroyed it has a 10% chance to explode (Unstable). A Commander: every army needs exactly one.";
                u.leader = tank;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            GiveTankMachineGun(tank);
            DescribeTankMachineGun(unit, "and a Frag Grenade every turn, thrown up to 50 m.");
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// The Marshal Command Tank's model: a copy of the Sagittarius MBT (MediumTank) model with two whip antennae at the
        /// back of the turret and a satellite dish on a short mast, tilted up.
        /// </summary>
        private static GameObject BuildMarshalPrefab(string name, SoldierTemplate template)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/MediumTank.prefab");
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var steel = GetOrCreateMaterial("Shield_Steel", new Color(0.6f, 0.62f, 0.66f));
            var dish = GetOrCreateMaterial("Dish_White", new Color(0.88f, 0.89f, 0.9f));
            var light = GetOrCreateMaterial("Stinger_Eye", new Color(0.95f, 0.12f, 0.08f));

            var root = Object.Instantiate(source);
            root.name = name;
            var sso = new SerializedObject(root.GetComponent<Soldier>());
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();

            // Two whip antennae at the back of the turret (the turret top is at 2.2 m), each with a small base and tip light.
            foreach (var (x, height, lean) in new[] { (-0.6f, 1.6f, -8f), (-0.3f, 1.1f, -14f) })
            {
                Part(root, "Antenna Base", PrimitiveType.Cylinder, metal, new Vector3(x, 2.25f, -1.2f), new Vector3(0.12f, 0.05f, 0.12f));
                Part(root, "Antenna", PrimitiveType.Cylinder, steel, new Vector3(x, 2.25f + height / 2f, -1.2f - height / 2f * Mathf.Sin(-lean * Mathf.Deg2Rad)),
                    new Vector3(0.035f, height / 2f, 0.035f), new Vector3(lean, 0f, 0f));
                Part(root, "Antenna Tip", PrimitiveType.Sphere, light, new Vector3(x, 2.25f + height * Mathf.Cos(lean * Mathf.Deg2Rad), -1.2f - height * Mathf.Sin(-lean * Mathf.Deg2Rad)), Vector3.one * 0.07f);
            }
            // The satellite dish on a short mast on the right of the turret, tilted up and forward, with a feed horn.
            Part(root, "Dish Mast", PrimitiveType.Cylinder, metal, new Vector3(0.5f, 2.38f, -0.7f), new Vector3(0.09f, 0.18f, 0.09f));
            Part(root, "Satellite Dish", PrimitiveType.Sphere, dish, new Vector3(0.5f, 2.72f, -0.66f), new Vector3(0.75f, 0.12f, 0.75f), new Vector3(-40f, 0f, 0f));
            Part(root, "Dish Feed", PrimitiveType.Cylinder, metal, new Vector3(0.5f, 2.9f, -0.45f), new Vector3(0.03f, 0.16f, 0.03f), new Vector3(-40f, 0f, 0f));

            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Workhorse Transport (Transport, ISF): 1 Workhorse Transport (Health 10, Armor 3, Accuracy 75%, Move 40 m; Transport,
        /// Mechanical; Stabilizers (passive: nullifies Deployed); Machine Gun). The Transport keyword gives it Embark and
        /// Disembark: it carries one unit of Biological soldiers. A six-wheeled armored truck. Radius 1.6 m, 3 m tall.
        /// Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureWorkhorseTransport(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var mg = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/MachineGun.asset");
            var stabilizers = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/Stabilizers.asset");
            var truck = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/WorkhorseTransport.asset", s =>
            {
                s.displayName = "Workhorse Transport";
                s.health = 10; s.armorLevel = 3; s.accuracy = 75; s.movementRange = 40f;
                s.keywords = new List<Keyword> { keywords["Transport"], keywords["Mechanical"] };
                s.abilities = new List<Ability> { stabilizers };   // Embark and Disembark come from the Transport keyword
                s.weapons = new List<WeaponTemplate> { mg };
                s.primaryWeapon = mg;
                s.radius = 1.6f;
                s.height = 3f;
            });
            if (truck.prefab == null)
            {
                truck.prefab = BuildWorkhorsePrefab("WorkhorseTransport", truck);
                EditorUtility.SetDirty(truck);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/WorkhorseTransport.asset", u =>
            {
                u.displayName = "Workhorse Transport";
                u.role = UnitRole.Transport;
                u.description = "The ISF's armored troop carrier: a six-wheeled truck with an armored cargo body that can carry one unit of Biological soldiers, however many, across the battlefield. Embark takes a friendly unit within 2.5 m aboard, safe from fire; Disembark puts it out at once to make its move. It drives 40 m (it can't sprint, being Mechanical), and with 10 health and Armor Level 3 it shrugs off rifles and pistols. A roof-mounted Machine Gun (10 shots, 5 damage, penetration 1, 20 m) can fire on the move thanks to its Stabilizers. A unit aboard is lost if it's destroyed. A Transport: you can field more than one.";
                u.leader = truck;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A placeholder Workhorse built from primitives, facing +z: a six-wheeled armored truck. A gunmetal cab with a sloped
        /// hood, a heavy grille and bumper, two clusters of four round headlights and a slit windscreen; a tall armored cargo
        /// body behind it with side and roof panels in the primary colour (the faction's colour when deployed), vision slits
        /// and a rear door; six big wheels on three axles under fenders; and a machine gun on a ring mount on the cab roof.
        /// </summary>
        private static GameObject BuildWorkhorsePrefab(string name, SoldierTemplate template)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var paint = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var hull = GetOrCreateMaterial("Truck_Steel", new Color(0.32f, 0.33f, 0.36f));
            var dark = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var tire = GetOrCreateMaterial("Tire", new Color(0.08f, 0.08f, 0.09f));
            var glass = GetOrCreateMaterial("Cockpit_Glass", new Color(0.3f, 0.55f, 0.6f));
            var lamp = GetOrCreateMaterial("Headlight", new Color(1f, 0.95f, 0.8f));
            var steel = GetOrCreateMaterial("Shield_Steel", new Color(0.6f, 0.62f, 0.66f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (template.height / 3f);   // laid out for a 3 m tall truck

            // Six wheels on three axles (front, middle, rear), under dark fenders.
            foreach (float side in new[] { -1f, 1f })
                foreach (float z in new[] { 2.3f, -0.7f, -2.2f })
                {
                    Part(model, "Wheel", PrimitiveType.Cylinder, tire, new Vector3(side * 1.22f, 0.58f, z), new Vector3(1.16f, 0.24f, 1.16f), new Vector3(0f, 0f, 90f));
                    Part(model, "Hub", PrimitiveType.Cylinder, steel, new Vector3(side * 1.35f, 0.58f, z), new Vector3(0.45f, 0.03f, 0.45f), new Vector3(0f, 0f, 90f));
                    Part(model, "Fender", PrimitiveType.Cube, dark, new Vector3(side * 1.22f, 1.22f, z), new Vector3(0.42f, 0.1f, 1.35f));
                }
            Part(model, "Chassis", PrimitiveType.Cube, dark, new Vector3(0f, 0.9f, 0f), new Vector3(2.1f, 0.4f, 6.6f));

            // The cab: a sloped hood, a heavy grille and bumper, headlights and a slit windscreen.
            Part(model, "Cab", PrimitiveType.Cube, hull, new Vector3(0f, 1.75f, 1.95f), new Vector3(2.4f, 1.2f, 1.9f));
            Part(model, "Hood", PrimitiveType.Cube, hull, new Vector3(0f, 1.42f, 3.3f), new Vector3(2.3f, 0.62f, 1.2f), new Vector3(8f, 0f, 0f));
            Part(model, "Grille", PrimitiveType.Cube, dark, new Vector3(0f, 1.28f, 3.92f), new Vector3(1.3f, 0.62f, 0.08f));
            foreach (float y in new[] { 1.12f, 1.24f, 1.36f, 1.48f })
                Part(model, "Grille Bar", PrimitiveType.Cube, steel, new Vector3(0f, y, 3.97f), new Vector3(1.25f, 0.03f, 0.03f));
            Part(model, "Bumper", PrimitiveType.Cube, dark, new Vector3(0f, 0.82f, 4.0f), new Vector3(2.6f, 0.3f, 0.32f));
            foreach (float side in new[] { -1f, 1f })
                foreach (float lx in new[] { 0.78f, 1.0f })
                    foreach (float ly in new[] { 1.18f, 1.4f })
                        Part(model, "Headlight", PrimitiveType.Sphere, lamp, new Vector3(side * lx, ly, 3.95f), new Vector3(0.16f, 0.16f, 0.06f));
            Part(model, "Windscreen", PrimitiveType.Cube, glass, new Vector3(0f, 2.05f, 2.92f), new Vector3(2.0f, 0.36f, 0.05f), new Vector3(-18f, 0f, 0f));
            foreach (float side in new[] { -1f, 1f })
                Part(model, "Side Window", PrimitiveType.Cube, glass, new Vector3(side * 1.21f, 2.0f, 2.1f), new Vector3(0.04f, 0.32f, 0.8f));

            // The armored cargo body, its side and roof panels in the faction's colour.
            Part(model, "Cargo Body", PrimitiveType.Cube, hull, new Vector3(0f, 2.0f, -0.95f), new Vector3(2.5f, 1.9f, 3.9f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Side Panel", PrimitiveType.Cube, paint, new Vector3(side * 1.27f, 2.15f, -0.95f), new Vector3(0.04f, 1.15f, 3.5f));
                foreach (float z in new[] { -0.1f, -1.0f, -1.9f })
                    Part(model, "Vision Slit", PrimitiveType.Cube, dark, new Vector3(side * 1.29f, 2.55f, z), new Vector3(0.03f, 0.08f, 0.45f));
            }
            Part(model, "Roof Panel", PrimitiveType.Cube, paint, new Vector3(0f, 2.97f, -0.95f), new Vector3(2.3f, 0.06f, 3.6f));
            Part(model, "Rear Door", PrimitiveType.Cube, dark, new Vector3(0f, 1.95f, -2.92f), new Vector3(1.6f, 1.5f, 0.06f));

            // The machine gun on a ring mount on the cab roof.
            Part(model, "Gun Ring", PrimitiveType.Cylinder, dark, new Vector3(0f, 2.4f, 1.8f), new Vector3(0.7f, 0.06f, 0.7f));
            Part(model, "Machine Gun", PrimitiveType.Cube, dark, new Vector3(0f, 2.58f, 2.05f), new Vector3(0.16f, 0.18f, 0.85f));
            Part(model, "Gun Barrel", PrimitiveType.Cylinder, steel, new Vector3(0f, 2.6f, 2.65f), new Vector3(0.07f, 0.25f, 0.07f), new Vector3(90f, 0f, 0f));
            Part(model, "Gun Shield", PrimitiveType.Cube, hull, new Vector3(0f, 2.62f, 2.3f), new Vector3(0.6f, 0.36f, 0.05f));

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Rask Reliquary (Specialist, Rask): a shrine on tracks. 1 Rask Reliquary (Health 10, Armor 2, Accuracy 75%, Move
        /// 20 m; Mechanical) with no weapon, and the passive aura Sanctifying Presence: other friendly Biological soldiers within 20 m gain
        /// the status Sanctified (+2 damage and +20% accuracy when attacking). Supply Cost: the formula + 100. Radius 1.4 m, 3.2 m tall. Existing assets keep
        /// their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureRaskReliquary(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var presence = GetOrCreate<Ability>($"{DataDir}/Abilities/SanctifyingPresence.asset", a =>
            {
                a.displayName = "Sanctifying Presence";
                a.description = "Passive. Other friendly Biological soldiers within 20 m gain Sanctified: +2 damage and +20% accuracy with their weapons. Mechanical soldiers (vehicles and robots) aren't affected. Each soldier is checked on its own.";
                a.kind = AbilityKind.Passive;
                a.keywords = new List<Keyword>();
                a.grantsNearby = keywords["Sanctified"];
                a.radius = 20f;
                a.auraMustHave = keywords["Biological"];   // not vehicles or robots
                a.affects = AuraAffects.Allies;
                a.includeSelf = false;
            });
            var reliquary = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/RaskReliquary.asset", s =>
            {
                s.displayName = "Rask Reliquary";
                s.health = 10; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 20f;
                s.keywords = new List<Keyword> { keywords["Mechanical"] };
                s.abilities = new List<Ability> { presence };
                s.weapons = new List<WeaponTemplate>();   // no weapon of its own
                s.primaryWeapon = null;
                s.radius = 1.4f;
                s.height = 3.2f;
            });
            if (reliquary.prefab == null)
            {
                reliquary.prefab = BuildReliquaryPrefab("RaskReliquary", reliquary);
                EditorUtility.SetDirty(reliquary);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/RaskReliquary.asset", u =>
            {
                u.displayName = "Rask Reliquary";
                u.role = UnitRole.Specialist;
                u.description = "A shrine on tracks: a light Rask vehicle carrying a holy relic beneath a gilded canopy into battle. It has no weapon of its own, but its Sanctifying Presence gives every other friendly Biological soldier within 20 m +2 damage and +20% accuracy (not vehicles or robots), enough to turn a swarm of Rask riflemen into a killing field. With 10 health and Armor Level 2 it's fragile for a vehicle, and it moves only 20 m (it can't sprint, being Mechanical), so keep it behind your lines and in the middle of your army. A Specialist: you can field more than one. Its Supply Cost includes a +100 surcharge for the aura.";
                u.leader = reliquary;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
                u.supplyCostAdjustment = 100;   // the formula doesn't count what the aura is worth
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A placeholder Rask Reliquary built from primitives, facing +z: a shrine on tracks. A low tracked chassis with road
        /// wheels and a sloped front plate; on the deck a stone altar under a gilded, gabled canopy on four gold pillars, a
        /// glowing relic on the altar, candles at the front, and two banners at the back. Cloth and canopy panels use the
        /// primary colour (the faction's colour when deployed).
        /// </summary>
        private static GameObject BuildReliquaryPrefab(string name, SoldierTemplate template)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var cloth = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var hull = GetOrCreateMaterial("Rask_Steel", new Color(0.52f, 0.53f, 0.56f));
            var dark = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var stone = GetOrCreateMaterial("Altar_Stone", new Color(0.72f, 0.68f, 0.6f));
            var relic = GetOrCreateMaterial("Relic_Glow", new Color(1f, 0.9f, 0.6f));
            var wax = GetOrCreateMaterial("Candle_Wax", new Color(0.95f, 0.93f, 0.85f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * (template.height / 3.2f);   // laid out for a 3.2 m tall shrine

            // The tracked chassis.
            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Track", PrimitiveType.Cube, dark, new Vector3(side * 0.95f, 0.35f, 0f), new Vector3(0.5f, 0.7f, 3.3f));
                foreach (float z in new[] { 1.1f, 0f, -1.1f })
                    Part(model, "Road Wheel", PrimitiveType.Cylinder, hull, new Vector3(side * 1.21f, 0.32f, z), new Vector3(0.5f, 0.03f, 0.5f), new Vector3(0f, 0f, 90f));
            }
            Part(model, "Deck", PrimitiveType.Cube, hull, new Vector3(0f, 0.8f, 0f), new Vector3(1.5f, 0.35f, 3.1f));
            Part(model, "Front Plate", PrimitiveType.Cube, hull, new Vector3(0f, 0.75f, 1.65f), new Vector3(1.9f, 0.5f, 0.12f), new Vector3(35f, 0f, 0f));
            Part(model, "Skirt", PrimitiveType.Cube, cloth, new Vector3(0f, 0.95f, 0f), new Vector3(1.95f, 0.1f, 3.2f));

            // The shrine: a stone altar under a gilded canopy on four pillars, with the relic on the altar.
            Part(model, "Altar", PrimitiveType.Cube, stone, new Vector3(0f, 1.25f, -0.2f), new Vector3(1.1f, 0.55f, 1.3f));
            Part(model, "Altar Cloth", PrimitiveType.Cube, cloth, new Vector3(0f, 1.36f, 0.46f), new Vector3(0.7f, 0.35f, 0.02f));
            Part(model, "Relic Stand", PrimitiveType.Cylinder, gold, new Vector3(0f, 1.62f, -0.2f), new Vector3(0.22f, 0.08f, 0.22f));
            Part(model, "Relic", PrimitiveType.Sphere, relic, new Vector3(0f, 1.88f, -0.2f), Vector3.one * 0.34f);
            foreach (float x in new[] { -0.62f, 0.62f })
                foreach (float z in new[] { 0.5f, -0.9f })
                    Part(model, "Pillar", PrimitiveType.Cylinder, gold, new Vector3(x, 1.95f, z), new Vector3(0.1f, 0.72f, 0.1f));
            Part(model, "Canopy", PrimitiveType.Cube, cloth, new Vector3(0f, 2.7f, -0.2f), new Vector3(1.5f, 0.1f, 1.8f));
            foreach (float side in new[] { -1f, 1f })
                Part(model, "Roof", PrimitiveType.Cube, gold, new Vector3(side * 0.36f, 2.92f, -0.2f), new Vector3(0.85f, 0.07f, 1.9f), new Vector3(0f, 0f, side * -30f));
            Part(model, "Finial", PrimitiveType.Sphere, gold, new Vector3(0f, 3.15f, -0.2f), Vector3.one * 0.16f);

            // Candles at the front of the deck, and two banners at the back.
            foreach (float x in new[] { -0.45f, -0.15f, 0.15f, 0.45f })
            {
                Part(model, "Candle", PrimitiveType.Cylinder, wax, new Vector3(x, 1.08f, 1.15f), new Vector3(0.06f, 0.1f, 0.06f));
                Part(model, "Flame", PrimitiveType.Sphere, relic, new Vector3(x, 1.22f, 1.15f), new Vector3(0.05f, 0.08f, 0.05f));
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Banner Pole", PrimitiveType.Cylinder, dark, new Vector3(side * 0.6f, 2.0f, -1.35f), new Vector3(0.05f, 1.2f, 0.05f));
                Part(model, "Banner", PrimitiveType.Cube, cloth, new Vector3(side * 0.6f, 2.55f, -1.2f), new Vector3(0.03f, 0.85f, 0.32f));
                Part(model, "Banner Cap", PrimitiveType.Sphere, gold, new Vector3(side * 0.6f, 3.22f, -1.35f), Vector3.one * 0.1f);
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Equipment

        /// <summary>
        /// The equipment a soldier can be given in the army builder (if their soldier type lists it in Equipment Options):
        /// <list type="bullet">
        /// <item>Combat Shield: +1 Armor Level.</item>
        /// <item>Frag Grenade: gives the active ability Frag Grenade (a 2.5 m blast; no limit per battle).</item>
        /// <item>Medkit: gives the active ability Medkit (a friendly Biological soldier within 5 m restores 5 health).</item>
        /// <item>Repair Kit: gives the active ability Repair Kit (a friendly Mechanical soldier within 5 m restores 10 health).</item>
        /// </list>
        /// No soldier type offers them yet. Existing assets keep their Inspector edits.
        /// </summary>
        public static void EnsureEquipment()
        {
            EnsureFolder(DataDir, "Equipment");
            GetOrCreate<Equipment>($"{DataDir}/Equipment/CombatShield.asset", e =>
            {
                e.displayName = "Combat Shield";
                e.description = "A shield carried on the arm. Adds 1 to the soldier's Armor Level.";
                e.armorLevel = 1;
            });
            var grenade = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/FragGrenade.asset");
            GetOrCreate<Equipment>($"{DataDir}/Equipment/FragGrenade.asset", e =>
            {
                e.displayName = "Frag Grenade";
                e.description = "Gives the soldier the active ability Frag Grenade: a 2.5 m blast, thrown as the unit's action, with no limit per battle.";
                e.abilities = new List<Ability> { grenade };
            });

            // Medkit: an active ability on one friendly Biological soldier within 5 m (the user too) restoring 5 health. A
            // soldier at full health is refused (error sound, the action isn't spent), like any purely healing ability.
            EnsureFolder(DataDir, "Abilities");
            var biological = AssetDatabase.LoadAssetAtPath<Keyword>($"{DataDir}/Keywords/Biological.asset");
            var medkit = GetOrCreate<Ability>($"{DataDir}/Abilities/Medkit.asset", a =>
            {
                a.displayName = "Medkit";
                a.description = "Active. Choose a friendly Biological soldier within 5 m (this soldier too): they restore 5 health. Can't be used on a soldier at full health.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Soldier;
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
                a.range = 5f;
                a.targetMustHave = biological;
                a.heal = 5;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            GetOrCreate<Equipment>($"{DataDir}/Equipment/Medkit.asset", e =>
            {
                e.displayName = "Medkit";
                e.description = "Gives the soldier the active ability Medkit: a friendly Biological soldier within 5 m restores 5 health.";
                e.abilities = new List<Ability> { medkit };
            });

            // Target Designator: gives Target Designation. Choose an enemy unit the soldier can see, at any range: until
            // the start of the soldier's next turn, every friendly unit firing at it gets +25% accuracy.
            var designated = AssetDatabase.LoadAssetAtPath<Keyword>($"{DataDir}/Keywords/Designated.asset");
            var designation = GetOrCreate<Ability>($"{DataDir}/Abilities/TargetDesignation.asset", a =>
            {
                a.displayName = "Target Designation";
                a.description = "Active. Choose an enemy unit this soldier can see, at any range: until the start of this soldier's next turn, every friendly unit firing at it gets +25% accuracy.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Unit;
                a.affects = AuraAffects.Enemies;
                a.includeSelf = false;
                a.range = 0f;
                a.unlimitedRange = true;
                a.needsLineOfSight = true;
                a.grantsKeyword = designated;
                a.grantUntilNextTurn = true;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            GetOrCreate<Equipment>($"{DataDir}/Equipment/TargetDesignator.asset", e =>
            {
                e.displayName = "Target Designator";
                e.description = "Gives the soldier the active ability Target Designation: an enemy unit they can see, at any range, is Designated: every friendly unit firing at it gets +25% accuracy until the start of the soldier's next turn.";
                e.abilities = new List<Ability> { designation };
            });

            // Repair Kit: the Medkit for machines. One friendly Mechanical soldier within 5 m (the user too, if Mechanical)
            // restores 10 health; a soldier at full health is refused (error sound, the action isn't spent).
            var mechanical = AssetDatabase.LoadAssetAtPath<Keyword>($"{DataDir}/Keywords/Mechanical.asset");
            var repair = GetOrCreate<Ability>($"{DataDir}/Abilities/RepairKit.asset", a =>
            {
                a.displayName = "Repair Kit";
                a.description = "Active. Choose a friendly Mechanical soldier within 5 m (this soldier too, if Mechanical): they restore 10 health. Can't be used on a soldier at full health.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Soldier;
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
                a.range = 5f;
                a.targetMustHave = mechanical;
                a.heal = 10;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            EnsureTransportAbilities();
            GetOrCreate<Equipment>($"{DataDir}/Equipment/RepairKit.asset", e =>
            {
                e.displayName = "Repair Kit";
                e.description = "Gives the soldier the active ability Repair Kit: a friendly Mechanical soldier within 5 m restores 10 health.";
                e.abilities = new List<Ability> { repair };
            });
        }

        /// <summary>
        /// The transport abilities (Data/Abilities), for transport vehicles:
        /// <list type="bullet">
        /// <item>Embark (active, target: a unit): a friendly unit within 2.5 m of the transport's hull boards it.</item>
        /// <item>Disembark (active, no target): the unit aboard gets out inside the transport and moves at once, leader first.</item>
        /// </list>
        /// Soldiers get them from the Transport keyword. No unit has it yet.
        /// </summary>
        public static void EnsureTransportAbilities()
        {
            EnsureFolder(DataDir, "Abilities");
            GetOrCreate<Ability>($"{DataDir}/Abilities/Embark.asset", a =>
            {
                a.displayName = "Embark";
                a.description = "Active. Choose a friendly unit within 2.5 m of the transport: it boards the transport. A transport carries one unit, of Biological soldiers only (any number).";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Unit;
                a.affects = AuraAffects.Allies;
                a.includeSelf = false;
                a.range = 2.5f;
                a.transport = TransportAction.Embark;
            });
            GetOrCreate<Ability>($"{DataDir}/Abilities/Disembark.asset", a =>
            {
                a.displayName = "Disembark";
                a.description = "Active. The unit aboard gets out inside the transport and makes its move straight away, leader first.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Self;
                a.affects = AuraAffects.Allies;
                a.range = 0f;
                a.transport = TransportAction.Disembark;
            });
        }

        internal static void Part(GameObject parent, string name, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale,
            Vector3? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            if (rotation.HasValue) go.transform.localEulerAngles = rotation.Value;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>
        /// The Sagittarius MBT and the Marshal Command Tank carry a Machine Gun as well as the 100mm Cannon (the player picks
        /// which one fires each volley, as for every unit). Stabilizers (passive: nullifies Deployed) let the Machine Gun fire after the tank
        /// moves. Applied to new and existing assets.
        /// </summary>
        private static void GiveTankMachineGun(SoldierTemplate tank)
        {
            var mg = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/MachineGun.asset");
            var stabilizers = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/Stabilizers.asset");
            if (mg != null && !tank.weapons.Contains(mg)) tank.weapons.Add(mg);
            if (stabilizers != null && !tank.abilities.Contains(stabilizers)) tank.abilities.Add(stabilizers);
            EditorUtility.SetDirty(tank);
        }

        /// <summary>Puts the tanks' Machine Gun into a unit description, once.</summary>
        private static void DescribeTankMachineGun(UnitTemplate unit, string after)
        {
            const string mgText = " It also carries a Machine Gun (5 damage, 10 shots, penetration 1, 20 m); you pick which weapon fires each volley, and its Stabilizers let the Machine Gun fire after moving.";
            if (unit.description.Contains("It also carries a Machine Gun")) return;
            int i = unit.description.IndexOf(after, System.StringComparison.Ordinal);
            if (i < 0) return;
            unit.description = unit.description.Insert(i + after.Length, mgText);
            EditorUtility.SetDirty(unit);
        }

        /// <summary>The Mortar Team's surcharge on top of the Supply Cost formula (a design decision: +50).</summary>
        public const int MortarTeamSurcharge = 50;

        /// <summary>What the Mortar Team calls its long-range Frag Grenade.</summary>
        public const string AntiInfantryMortar = "Anti-infantry Mortar";

        /// <summary>The soldier types with the Large keyword: the big machines (and the Dragon Hierarch, who always had it).</summary>
        public static readonly string[] LargeMachines =
            { "SagittariusMbt", "MarshalCommandTank", "TyrantHoverTank", "StingerHeavyRobot", "IntimidatorMediumRobot", "RaskReliquary" };

        /// <summary>
        /// Large: soldiers with it (big creatures and machines) shelter friendly Biological soldiers near them: they give
        /// half-cover like a Half-cover object (see Terrain.NearbyKeywords). Added to <see cref="LargeMachines"/>.
        /// </summary>
        public static void EnsureLargeMachines(Dictionary<string, Keyword> keywords)
        {
            var large = keywords["Large"];
            large.description = "A very large creature or machine. Friendly Biological soldiers within 5 m of it are In half-cover: attacks against them take −25% accuracy when it's between them and the attacker.";
            EditorUtility.SetDirty(large);
            foreach (var file in LargeMachines)
            {
                var s = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset");
                if (s == null || s.keywords.Contains(large)) continue;
                s.keywords.Add(large);
                EditorUtility.SetDirty(s);
            }
        }

        /// <summary>The Machine Gun fires 10 shots a volley (it was 5); the descriptions of the units carrying it say so.</summary>
        public static void EnsureMachineGunTenShots()
        {
            var mg = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/MachineGun.asset");
            if (mg != null && mg.shots != 10)
            {
                mg.shots = 10;
                EditorUtility.SetDirty(mg);
            }
            void Describe(string file, string from, string to)
            {
                var u = AssetDatabase.LoadAssetAtPath<UnitTemplate>($"{DataDir}/Units/{file}.asset");
                if (u == null || !u.description.Contains(from)) return;
                u.description = u.description.Replace(from, to);
                EditorUtility.SetDirty(u);
            }
            Describe("HeavyWeaponsTeam", "Machine Gun (" + "5 shots a volley,", "Machine Gun (10 shots a volley,");
            Describe("OlympianMech", "Machine Gun (" + "5 shots)", "Machine Gun (10 shots)");
            Describe("WorkhorseTransport", "Machine Gun (" + "5 shots, 5 damage,", "Machine Gun (10 shots, 5 damage,");
            foreach (var file in new[] { "SagittariusMbt", "MarshalCommandTank" })
                Describe(file, "Machine Gun (5 damage, " + "5 shots,", "Machine Gun (5 damage, 10 shots,");
        }

        /// <summary>The Sagittarius' and Marshal's Frag Grenade (TankFragGrenade) is thrown up to 50 m, not 10 m.</summary>
        public static void EnsureLongTankGrenade()
        {
            var grenade = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/TankFragGrenade.asset");
            if (grenade == null) return;
            grenade.range = 50f;
            grenade.description = "Active, once per turn, as often as you like in a battle. Throw at a spot within 50 m of the unit leader: everyone within 2.5 m takes 5 damage (penetration 0), unless terrain shields them.";
            EditorUtility.SetDirty(grenade);
            void Describe(string file, string from, string to)
            {
                var u = AssetDatabase.LoadAssetAtPath<UnitTemplate>($"{DataDir}/Units/{file}.asset");
                if (u == null || u.description.Contains(to) || !u.description.Contains(from)) return;
                u.description = u.description.Replace(from, to);
                EditorUtility.SetDirty(u);
            }
            Describe("SagittariusMbt", "It can also throw a Frag Grenade every turn.", "It can also throw a Frag Grenade every turn, up to 50 m.");
            Describe("MarshalCommandTank", "and a Frag Grenade every turn.", "and a Frag Grenade every turn, thrown up to 50 m.");
            foreach (var file in new[] { "SagittariusMbt", "MarshalCommandTank" })
                Describe(file, " Heavy Support, so you can field more than one.", " Large: friendly Biological soldiers within 5 m can shelter behind it (half-cover). Heavy Support, so you can field more than one.");
            Describe("MarshalCommandTank", " A Commander: every army needs exactly one.", " Large: friendly Biological soldiers within 5 m can shelter behind it (half-cover). A Commander: every army needs exactly one.");
        }

        /// <summary>
        /// A one-soldier ISF support Specialist (the ISF Rifleman's stats: Health 5, Armor 2, Accuracy 75%, Move 10 m;
        /// Biological, Solo; Assault Rifle) carrying <paramref name="kit"/> as standard equipment: the ISF Combat Engineer
        /// (Repair Kit) and the ISF Combat Medic (Medkit). Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureIsfSupportSpecialist(Faction isf, Dictionary<string, Keyword> keywords, string file, string name,
            string kit, string description)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureEquipment();
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponTemplate>($"{DataDir}/Weapons/AssaultRifle.asset");
            var item = AssetDatabase.LoadAssetAtPath<Equipment>($"{DataDir}/Equipment/{kit}.asset");
            var soldier = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", s =>
            {
                s.displayName = name;
                s.health = 5; s.armorLevel = 2; s.accuracy = 75; s.movementRange = 10f;
                s.keywords = new List<Keyword> { keywords["Biological"], keywords["Solo"] };
                s.abilities = new List<Ability>();
                s.weapons = new List<WeaponTemplate> { rifle };
                s.primaryWeapon = rifle;
                s.equipment = new List<Equipment> { item };
                s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/Trooper.prefab");
            });
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/{file}.asset", u =>
            {
                u.displayName = name;
                u.role = UnitRole.Specialist;
                u.description = description;
                u.leader = soldier;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!isf.units.Contains(unit))
            {
                isf.units.Add(unit);
                EditorUtility.SetDirty(isf);
            }
            return unit;
        }

        /// <summary>
        /// Fist of Mars (Specialist, ISF): 1 Fist of Mars, a Sagittarius MBT with the Sagittarius' stats (Health 20, Armor 4,
        /// Move 30 m; Mechanical, Tank, Unstable, Large; 100mm Cannon; Frag Grenade every turn, 50 m) but Accuracy 125%, and
        /// the Unique keyword (only one per army). The Sagittarius model with a red Symbol of Mars on each side of the turret.
        /// Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureFistOfMars(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var mbt = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/SagittariusMbt.asset");
            var tank = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/FistOfMars.asset", s =>
            {
                s.displayName = "Fist of Mars";
                s.health = mbt.health; s.armorLevel = mbt.armorLevel; s.movementRange = mbt.movementRange;
                s.accuracy = 125;
                s.keywords = new List<Keyword>(mbt.keywords);
                s.abilities = new List<Ability>(mbt.abilities);
                s.weapons = new List<WeaponTemplate>(mbt.weapons);
                s.primaryWeapon = mbt.primaryWeapon;
                s.radius = mbt.radius;
                s.height = mbt.height;
            }, s =>
            {
                if (!s.keywords.Contains(keywords["Unique"])) s.keywords.Add(keywords["Unique"]);
            });
            if (tank.prefab == null || tank.prefab.transform.Find("Mars Ring") == null)
            {
                tank.prefab = BuildFistOfMarsPrefab("FistOfMars", tank);
                EditorUtility.SetDirty(tank);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/FistOfMars.asset", u =>
            {
                u.displayName = "Fist of Mars";
                u.role = UnitRole.Specialist;
                u.description = "A Sagittarius main battle tank crewed by the ISF's finest tank aces, the red Symbol of Mars painted on both sides of its turret. It has the Sagittarius' 20 health and Armor Level 4, its 100mm Cannon (10 damage, penetration 4, 50 m, once a turn) and a Frag Grenade thrown up to 50 m every turn, but aims at 125%: it never misses, and has a 25% chance to crit. It moves 30 m but, being Mechanical, can't sprint, and when destroyed it has a 10% chance to explode (Unstable). Large: friendly Biological soldiers within 5 m can shelter behind it (half-cover). Unique: only one per army. A Specialist.";
                u.leader = tank;
                u.members = new List<UnitTemplate.Member>();
                u.deploymentSpacing = 2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// The Fist of Mars' model: a copy of the Sagittarius MBT (MediumTank) model with a red Symbol of Mars (a ring with
        /// an arrow pointing up and forward out of it) painted on the left and right sides of the turret.
        /// </summary>
        private static GameObject BuildFistOfMarsPrefab(string name, SoldierTemplate template)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Units/MediumTank.prefab");
            var red = GetOrCreateMaterial("Mars_Red", new Color(0.78f, 0.07f, 0.05f));

            var root = Object.Instantiate(source);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.name = name;
            var sso = new SerializedObject(root.GetComponent<Soldier>());
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = true;
            sso.ApplyModifiedPropertiesWithoutUndo();

            // The turret's sides, from its own bounds (the model is scaled), and its paint (tinted with the faction's colour).
            var turret = root.GetComponentsInChildren<Renderer>().First(c => c.name == "Turret");
            var paint = turret.sharedMaterial;
            var b = turret.bounds;
            float r = b.size.y * 0.4f;   // the ring's outer radius
            foreach (float side in new[] { -1f, 1f })
            {
                float x = b.center.x + side * (b.extents.x + 0.012f);
                var centre = new Vector3(x, b.center.y - r * 0.15f, b.center.z - r * 0.35f);
                var flat = new Vector3(0f, 0f, 90f);   // cylinders lying on their side, facing out of the turret
                Part(root, "Mars Ring", PrimitiveType.Cylinder, red, centre, new Vector3(r * 2f, 0.008f, r * 2f), flat);
                Part(root, "Mars Ring Hole", PrimitiveType.Cylinder, paint, centre + new Vector3(side * 0.004f, 0f, 0f),
                    new Vector3(r * 1.3f, 0.008f, r * 1.3f), flat);
                // The arrow: up and towards the front of the turret, out of the ring at 45 degrees, with a two-stroke head.
                var dir = new Vector3(0f, 1f, 1f).normalized;
                float shaft = r * 1.1f, w = r * 0.3f;
                var start = centre + dir * r * 0.85f;
                var head = start + dir * shaft;
                Part(root, "Mars Arrow", PrimitiveType.Cube, red, start + dir * shaft / 2f, new Vector3(0.012f, w, shaft + w), new Vector3(-45f, 0f, 0f));
                Part(root, "Mars Arrowhead", PrimitiveType.Cube, red, head + new Vector3(0f, 0f, -r * 0.3f), new Vector3(0.012f, w, r * 0.75f));
                Part(root, "Mars Arrowhead", PrimitiveType.Cube, red, head + new Vector3(0f, -r * 0.3f, 0f), new Vector3(0.012f, r * 0.75f, w));
            }

            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>The Unique keyword on units that must be one per army: Master Sergeant Jakoby (and the Fist of Mars).</summary>
        public static void EnsureUniqueUnits(Dictionary<string, Keyword> keywords)
        {
            var jakoby = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/MasterSergeantJakoby.asset");
            if (jakoby != null && !jakoby.keywords.Contains(keywords["Unique"]))
            {
                jakoby.keywords.Add(keywords["Unique"]);
                EditorUtility.SetDirty(jakoby);
            }
        }

        /// <summary>
        /// Mag-grenade Launcher: Damage 5, Shots 1, Penetration 5, +0% accuracy, Range 20 m; no keywords. Wrist-mounted, carried
        /// by the Rask's Beasthunter Cavalry.
        /// </summary>
        public static WeaponTemplate EnsureMagGrenadeLauncher()
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/MagGrenadeLauncher.asset", w =>
            {
                w.displayName = "Mag-grenade Launcher";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = true; w.penetration = 5;
                w.accuracyBonus = 0;
                w.range = 20f;
                w.keywords = new List<Keyword>();
            });
        }

        /// <summary>
        /// Beasthunter Cavalry (Specialist, Rask): 1 Rask Superior Rider (leader) + 2 Rask Riders, with the Rask Rifleman's stats
        /// but Move 40 m and the Cavalry keyword (can't sprint): Health 5, Armor 1, Accuracy 75%; Biological, Swarm, Cavalry;
        /// a Mag-grenade Launcher each. Rask on motorcycles with wrist-mounted grenade launchers. Existing assets keep their
        /// Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureBeasthunterCavalry(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var launcher = EnsureMagGrenadeLauncher();
            var rifleman = AssetDatabase.LoadAssetAtPath<SoldierTemplate>($"{DataDir}/Soldiers/RaskRifleman.asset");

            SoldierTemplate Rider(string file, string name, bool superior)
            {
                var t = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", s =>
                {
                    s.displayName = name;
                    s.health = rifleman.health; s.armorLevel = rifleman.armorLevel; s.accuracy = rifleman.accuracy;
                    s.movementRange = 40f;
                    s.keywords = new List<Keyword>(rifleman.keywords) { keywords["Cavalry"] };
                    s.abilities = new List<Ability>();
                    s.weapons = new List<WeaponTemplate> { launcher };
                    s.primaryWeapon = launcher;
                    s.radius = 0.6f;    // a rat on a motorcycle
                    s.height = 1.6f;
                });
                if (t.prefab == null)
                {
                    t.prefab = BuildRaskRiderPrefab(file, t, superior);
                    EditorUtility.SetDirty(t);
                }
                return t;
            }

            var leader = Rider("RaskSuperiorRider", "Rask Superior Rider", true);
            var rider = Rider("RaskRider", "Rask Rider", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/BeasthunterCavalry.asset", u =>
            {
                u.displayName = "Beasthunter Cavalry";
                u.role = UnitRole.Specialist;
                u.description = "Using techniques originally developed for hunting megafauna this anti-tank cavalry has the firepower to crack armor and the mobility to stay alive. Three Rask on motorcycles (a Rask Superior Rider and two Rask Riders), each with a wrist-mounted Mag-grenade Launcher (5 damage, penetration 5, 20 m), which does 7 damage to an Armor 4 tank and 5 to the Stinger's Armor 5. They have the Rask Rifleman's 5 health, Armor Level 1 and 75% accuracy, but ride 40 m a turn; as Cavalry they can't sprint. A Specialist, so you can field more than one.";
                u.leader = leader;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = rider, count = 2 } };
                u.deploymentSpacing = 2.5f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A Rask on a motorcycle, facing +z: two wheels, an armored body and tank in the primary colour (the faction's colour
        /// when deployed), a seat, handlebars and a headlight; the rat leans forward on the seat, hands on the bars, with a
        /// grenade launcher strapped to its right wrist. A Superior has a gold helmet crest and gorget.
        /// </summary>
        private static GameObject BuildRaskRiderPrefab(string name, SoldierTemplate template, bool superior)
        {
            EnsureFolder(Root, "Prefabs");
            EnsureFolder($"{Root}/Prefabs", "Units");
            var armor = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var fur = GetOrCreateMaterial("Rask_Fur", new Color(0.45f, 0.4f, 0.36f));
            var skin = GetOrCreateMaterial("Rask_Skin", new Color(0.86f, 0.62f, 0.6f));
            var steel = GetOrCreateMaterial("Rask_Steel", new Color(0.52f, 0.53f, 0.56f));
            var eye = GetOrCreateMaterial("Rask_Eye", new Color(0.08f, 0.06f, 0.06f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var tire = GetOrCreateMaterial("Tire_Black", new Color(0.08f, 0.08f, 0.09f));
            var lamp = GetOrCreateMaterial("Headlight", new Color(1f, 0.95f, 0.7f));

            var root = new GameObject(name);
            var soldier = root.AddComponent<Soldier>();
            var sso = new SerializedObject(soldier);
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = superior;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = template.radius;
            col.height = template.height;
            col.center = new Vector3(0f, template.height / 2f, 0f);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);

            // The motorcycle (meters): wheels 0.64 m across, 1.5 m apart.
            var wheel = new Vector3(0f, 0f, 90f);
            foreach (float z in new[] { 0.75f, -0.7f })
            {
                Part(model, "Wheel", PrimitiveType.Cylinder, tire, new Vector3(0f, 0.32f, z), new Vector3(0.64f, 0.06f, 0.64f), wheel);
                Part(model, "Hub", PrimitiveType.Cylinder, steel, new Vector3(0f, 0.32f, z), new Vector3(0.26f, 0.08f, 0.26f), wheel);
            }
            Part(model, "Frame", PrimitiveType.Cube, metal, new Vector3(0f, 0.5f, 0f), new Vector3(0.16f, 0.16f, 1.3f));
            Part(model, "Bike Body", PrimitiveType.Cube, armor, new Vector3(0f, 0.68f, 0.05f), new Vector3(0.34f, 0.28f, 0.8f));
            Part(model, "Fuel Tank", PrimitiveType.Capsule, armor, new Vector3(0f, 0.86f, 0.25f), new Vector3(0.3f, 0.22f, 0.3f), new Vector3(90f, 0f, 0f));
            Part(model, "Seat", PrimitiveType.Cube, metal, new Vector3(0f, 0.86f, -0.25f), new Vector3(0.28f, 0.08f, 0.5f));
            Part(model, "Rear Fender", PrimitiveType.Cube, armor, new Vector3(0f, 0.7f, -0.72f), new Vector3(0.22f, 0.05f, 0.5f), new Vector3(-15f, 0f, 0f));
            foreach (float side in new[] { -1f, 1f })
                Part(model, "Fork", PrimitiveType.Cube, steel, new Vector3(side * 0.08f, 0.62f, 0.68f), new Vector3(0.04f, 0.6f, 0.04f), new Vector3(-20f, 0f, 0f));
            Part(model, "Handlebar", PrimitiveType.Cylinder, steel, new Vector3(0f, 1.0f, 0.55f), new Vector3(0.04f, 0.32f, 0.04f), wheel);
            Part(model, "Headlight", PrimitiveType.Sphere, lamp, new Vector3(0f, 0.86f, 0.78f), new Vector3(0.16f, 0.16f, 0.1f));
            Part(model, "Exhaust", PrimitiveType.Cylinder, steel, new Vector3(0.2f, 0.42f, -0.45f), new Vector3(0.08f, 0.3f, 0.08f), new Vector3(80f, 0f, 0f));

            // The rider, sitting forward on the seat.
            Part(model, "Body", PrimitiveType.Capsule, fur, new Vector3(0f, 1.12f, -0.18f), new Vector3(0.3f, 0.24f, 0.24f), new Vector3(25f, 0f, 0f));
            Part(model, "Breastplate", PrimitiveType.Cube, armor, new Vector3(0f, 1.16f, -0.07f), new Vector3(0.28f, 0.3f, 0.08f), new Vector3(25f, 0f, 0f));
            Part(model, "Head", PrimitiveType.Sphere, fur, new Vector3(0f, 1.42f, 0.02f), new Vector3(0.18f, 0.17f, 0.2f));
            Part(model, "Snout", PrimitiveType.Capsule, fur, new Vector3(0f, 1.39f, 0.15f), new Vector3(0.08f, 0.08f, 0.08f), new Vector3(90f, 0f, 0f));
            Part(model, "Nose", PrimitiveType.Sphere, skin, new Vector3(0f, 1.39f, 0.23f), Vector3.one * 0.03f);
            Part(model, "Helmet", PrimitiveType.Sphere, armor, new Vector3(0f, 1.49f, 0f), new Vector3(0.2f, 0.1f, 0.2f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(model, "Ear", PrimitiveType.Cylinder, skin, new Vector3(side * 0.09f, 1.56f, -0.01f), new Vector3(0.09f, 0.01f, 0.09f), new Vector3(90f, 0f, side * 20f));
                Part(model, "Eye", PrimitiveType.Sphere, eye, new Vector3(side * 0.06f, 1.44f, 0.1f), Vector3.one * 0.035f);
                Part(model, "Pauldron", PrimitiveType.Sphere, steel, new Vector3(side * 0.19f, 1.26f, -0.08f), new Vector3(0.14f, 0.09f, 0.16f));
                // Arms reaching forward to the handlebars.
                Part(model, "Arm", PrimitiveType.Capsule, fur, new Vector3(side * 0.22f, 1.12f, 0.22f), new Vector3(0.08f, 0.2f, 0.08f), new Vector3(70f, 0f, 0f));
                Part(model, "Hand", PrimitiveType.Sphere, skin, new Vector3(side * 0.24f, 1.02f, 0.5f), Vector3.one * 0.07f);
                // Legs along the bike, feet on the pegs.
                Part(model, "Thigh", PrimitiveType.Capsule, fur, new Vector3(side * 0.16f, 0.9f, -0.05f), new Vector3(0.11f, 0.17f, 0.11f), new Vector3(80f, 0f, 0f));
                Part(model, "Shin", PrimitiveType.Capsule, fur, new Vector3(side * 0.18f, 0.7f, 0.1f), new Vector3(0.09f, 0.14f, 0.09f), new Vector3(-20f, 0f, 0f));
                Part(model, "Foot", PrimitiveType.Cube, skin, new Vector3(side * 0.19f, 0.56f, 0.14f), new Vector3(0.09f, 0.05f, 0.18f));
            }
            // The wrist-mounted Mag-grenade Launcher on the right forearm: a drum and a short, wide barrel pointing forward.
            Part(model, "Launcher Drum", PrimitiveType.Cylinder, metal, new Vector3(0.3f, 1.1f, 0.38f), new Vector3(0.12f, 0.06f, 0.12f), wheel);
            Part(model, "Launcher Barrel", PrimitiveType.Cylinder, metal, new Vector3(0.3f, 1.1f, 0.52f), new Vector3(0.08f, 0.12f, 0.08f), new Vector3(90f, 0f, 0f));
            Part(model, "Launcher Strap", PrimitiveType.Cube, steel, new Vector3(0.27f, 1.08f, 0.4f), new Vector3(0.1f, 0.03f, 0.08f));
            // A long, thin tail trailing behind.
            Part(model, "Tail", PrimitiveType.Capsule, skin, new Vector3(0f, 0.9f, -0.62f), new Vector3(0.035f, 0.28f, 0.035f), new Vector3(-80f, 0f, 0f));
            if (superior)
            {
                Part(model, "Helmet Crest", PrimitiveType.Cube, gold, new Vector3(0f, 1.56f, 0f), new Vector3(0.03f, 0.06f, 0.2f));
                Part(model, "Gorget", PrimitiveType.Cube, gold, new Vector3(0f, 1.28f, 0.02f), new Vector3(0.16f, 0.05f, 0.04f));
            }

            Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Sphinxian Republic

        /// <summary>Gauss Rifle: Damage 2, Shots 1, Penetration 4, +0% accuracy, Range 20 m; no keywords. The Sphinxians' standard issue.</summary>
        public static WeaponTemplate EnsureGaussRifle()
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/GaussRifle.asset", w =>
            {
                w.displayName = "Gauss Rifle";
                w.baseDamage = 2; w.shots = 1;
                w.hasPenetration = true; w.penetration = 4;
                w.accuracyBonus = 0;
                w.range = 20f;
                w.keywords = new List<Keyword>();
            });
        }

        /// <summary>
        /// Sphinxian Rifle Cohort (Infantry, Sphinxian Republic): 1 Sphinxian Matron (leader) + 9 Sphinxian Riflemaidens, all
        /// Health 5, Armor 1, Accuracy 75%, Move 10 m; Biological, Psionic; a Gauss Rifle each. Sphinxians in royal purple
        /// armor (the faction's colour). Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureSphinxianRifleCohort(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var rifle = EnsureGaussRifle();

            SoldierTemplate Sphinxian(string file, string name, bool matron)
            {
                var t = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", k =>
                {
                    k.displayName = name;
                    k.health = 5; k.armorLevel = 1; k.accuracy = 75; k.movementRange = 10f;
                    k.keywords = new List<Keyword> { keywords["Biological"], keywords["Psionic"] };
                    k.abilities = new List<Ability>();
                    k.weapons = new List<WeaponTemplate> { rifle };
                    k.primaryWeapon = rifle;
                    k.radius = AllianceModels.SphinxianRadius;
                    k.height = AllianceModels.SphinxianHeight;
                });
                if (t.prefab == null)
                {
                    t.prefab = BuildSphinxianSoldierPrefab(file, t, matron);
                    EditorUtility.SetDirty(t);
                }
                return t;
            }

            var leader = Sphinxian("SphinxianMatron", "Sphinxian Matron", true);
            var member = Sphinxian("SphinxianRiflemaiden", "Sphinxian Riflemaiden", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/SphinxianRifleCohort.asset", u =>
            {
                u.displayName = "Sphinxian Rifle Cohort";
                u.role = UnitRole.Infantry;
                u.description = "Even without training a Sphinxian's psionic powers are deadly when used to power equipment such as their standard-issue gauss rifles. A Sphinxian Matron and nine Riflemaidens in royal purple armor (5 health, Armor Level 1, 75% accuracy each), moving 10 m a turn. Their Gauss Rifles hit lightly (2 damage) but at penetration 4, out to 20 m: 3 damage to anything with Armor 3 or less, and still the full 2 to Armor 4 tanks. Infantry can be taken more than once.";
                u.leader = leader;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = member, count = 9 } };
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>Gauss Pistol: Damage 1, Shots 1, Penetration 4, +0% accuracy, Range 15 m; no keywords. The Lady of War's sidearm.</summary>
        public static WeaponTemplate EnsureGaussPistol()
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/GaussPistol.asset", w =>
            {
                w.displayName = "Gauss Pistol";
                w.baseDamage = 1; w.shots = 1;
                w.hasPenetration = true; w.penetration = 4;
                w.accuracyBonus = 0;
                w.range = 15f;
                w.keywords = new List<Keyword>();
            });
        }

        /// <summary>
        /// Sphinxian Lady of War (Commander, Sphinxian Republic): 1 Sphinxian Lady of War (Health 5, Armor 1, Accuracy 75%,
        /// Move 10 m; Biological, Psionic) with a Gauss Pistol; passive Aura of Command (Lead from the front under the
        /// Sphinxians' name: other friendly soldiers within 15 m get +15% accuracy) and active Psionic Guidance (a friendly unit
        /// within 25 m is Psionically Guided: its next volley this turn always hits). A lone Sphinxian in armor holding a
        /// pistol. Existing assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureSphinxianLadyOfWar(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var pistol = EnsureGaussPistol();
            var lead = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/LeadFromTheFront.asset");
            // Lead from the front, under the Sphinxians' name: the same ability (same effect, radius and status).
            var aura = GetOrCreate<Ability>($"{DataDir}/Abilities/AuraOfCommand.asset", a =>
            {
                EditorUtility.CopySerialized(lead, a);
                a.name = "AuraOfCommand";
                a.displayName = "Aura of Command";
                a.description = lead.description + " (The Sphinxians' name for Lead from the front.)";
            });
            var guidance = GetOrCreate<Ability>($"{DataDir}/Abilities/PsionicGuidance.asset", a =>
            {
                a.displayName = "Psionic Guidance";
                a.description = "Active. Choose a friendly unit within 25 m (her own too): its soldiers are Psionically Guided, so its next shooting volley this turn is guaranteed to hit. It wears off after that volley, or at the start of her next turn.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Unit;
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
                a.range = 25f;
                a.grantsKeyword = keywords["Psionically Guided"];
                a.grantUntilNextTurn = true;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            var lady = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/SphinxianLadyOfWar.asset", k =>
            {
                k.displayName = "Sphinxian Lady of War";
                k.health = 5; k.armorLevel = 1; k.accuracy = 75; k.movementRange = 10f;
                k.keywords = new List<Keyword> { keywords["Biological"], keywords["Psionic"] };
                k.abilities = new List<Ability> { aura, guidance };
                k.weapons = new List<WeaponTemplate> { pistol };
                k.primaryWeapon = pistol;
                k.radius = AllianceModels.SphinxianRadius;
                k.height = AllianceModels.SphinxianHeight;
            });
            if (lady.prefab == null)
            {
                lady.prefab = BuildSphinxianSoldierPrefab("SphinxianLadyOfWar", lady, false, pistol: true);
                EditorUtility.SetDirty(lady);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/SphinxianLadyOfWar.asset", u =>
            {
                u.displayName = "Sphinxian Lady of War";
                u.role = UnitRole.Commander;
                u.description = "The Sphinxian field commander. the Lady of War uses her combat experience and psionic support to lead her forces to victory. A lone Sphinxian (5 health, Armor Level 1, 75% accuracy) with a Gauss Pistol (1 damage, penetration 4, 15 m). Aura of Command: other friendly soldiers within 15 m get +15% accuracy. Psionic Guidance: a friendly unit within 25 m makes its next volley this turn with every shot guaranteed to hit. A Commander: every army needs exactly one.";
                u.leader = lady;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Psionic Amplifier: Damage 5, Shots 1, no penetration value (Penetration X: full damage whatever the armor), +0%
        /// accuracy, Range 10 m; Psi Weapon (only Biological targets). The Sphinxian Adepts' weapon, worn as a backpack.
        /// </summary>
        public static WeaponTemplate EnsurePsionicAmplifier(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/PsionicAmplifier.asset", w =>
            {
                w.displayName = "Psionic Amplifier";
                w.baseDamage = 5; w.shots = 1;
                w.hasPenetration = false;   // Penetration X
                w.accuracyBonus = 0;
                w.range = 10f;
                w.keywords = new List<Keyword> { keywords["Psi Weapon"] };
            });
        }

        /// <summary>
        /// Sphinxian Adept Cohort (Infantry, Sphinxian Republic): 1 Sphinxian Instructrix (leader) + 9 Sphinxian Adepts, all
        /// Health 5, Armor 0, Accuracy 100%, Move 10 m; Biological, Psionic; a Psionic Amplifier each. Adepts bare-chested in
        /// ankle-length purple skirts; the Instructrix in a purple robe; all with an amplifier backpack. Existing assets keep
        /// their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureSphinxianAdeptCohort(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            var amp = EnsurePsionicAmplifier(keywords);

            SoldierTemplate Sphinxian(string file, string name, bool instructrix)
            {
                var t = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/{file}.asset", k =>
                {
                    k.displayName = name;
                    k.health = 5; k.armorLevel = 0; k.accuracy = 100; k.movementRange = 10f;
                    k.keywords = new List<Keyword> { keywords["Biological"], keywords["Psionic"] };
                    k.abilities = new List<Ability>();
                    k.weapons = new List<WeaponTemplate> { amp };
                    k.primaryWeapon = amp;
                    k.radius = AllianceModels.SphinxianRadius;
                    k.height = AllianceModels.SphinxianHeight;
                });
                if (t.prefab == null)
                {
                    t.prefab = BuildSphinxianAdeptPrefab(file, t, instructrix);
                    EditorUtility.SetDirty(t);
                }
                return t;
            }

            var leader = Sphinxian("SphinxianInstructrix", "Sphinxian Instructrix", true);
            var member = Sphinxian("SphinxianAdept", "Sphinxian Adept", false);
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/SphinxianAdeptCohort.asset", u =>
            {
                u.displayName = "Sphinxian Adept Cohort";
                u.role = UnitRole.Infantry;
                u.description = "Taking the first steps of psionic mastery these students of The Violet Temple are led by a master to apply their training to the republic's foes. An Instructrix and nine Adepts (5 health, no armor, but 100% accuracy), moving 10 m a turn. Their Psionic Amplifiers strike the mind: 5 damage whatever the armor, out to 10 m, but only against living (Biological) targets, so machines are beyond them. Infantry can be taken more than once.";
                u.leader = leader;
                u.members = new List<UnitTemplate.Member> { new UnitTemplate.Member { soldier = member, count = 9 } };
                u.deploymentSpacing = 1.2f;
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Sphinxian Weaver (Specialist, Sphinxian Republic): 1 Sphinxian Weaver (Health 5, Armor 0, Accuracy 100%, Move 10 m;
        /// Biological, Psionic) with a Psionic Amplifier and two active abilities: Psionic Revitalize (a friendly Biological
        /// soldier within 25 m, herself too, restores 5 health) and Psionic Shell (a friendly unit within 25 m gains +1 Armor
        /// Level until the start of her next turn, sparkling purple). A lone Sphinxian in white robes. Existing assets keep
        /// their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureSphinxianWeaver(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            var amp = EnsurePsionicAmplifier(keywords);
            // Like the Medkit, out to 25 m: a soldier at full health (or not Biological) is refused with the error sound and
            // the action isn't spent.
            var revitalize = GetOrCreate<Ability>($"{DataDir}/Abilities/PsionicRevitalize.asset", a =>
            {
                a.displayName = "Psionic Revitalize";
                a.description = "Active. Choose a friendly Biological soldier within 25 m (the Weaver herself too): they restore 5 health, not above their starting health. Can't be used on the dead or on a soldier at full health.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Soldier;
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
                a.range = 25f;
                a.targetMustHave = keywords["Biological"];
                a.heal = 5;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            var shell = GetOrCreate<Ability>($"{DataDir}/Abilities/PsionicShell.asset", a =>
            {
                a.displayName = "Psionic Shell";
                a.description = "Active. Choose a friendly unit within 25 m (measured to its closest soldier; her own too): every soldier in it gains Psionic Shell, +1 Armor Level, until the start of her next turn.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Unit;
                a.affects = AuraAffects.Allies;
                a.includeSelf = true;
                a.range = 25f;
                a.grantsKeyword = keywords["Psionic Shell"];
                a.grantUntilNextTurn = true;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            var weaver = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/SphinxianWeaver.asset", k =>
            {
                k.displayName = "Sphinxian Weaver";
                k.health = 5; k.armorLevel = 0; k.accuracy = 100; k.movementRange = 10f;
                k.keywords = new List<Keyword> { keywords["Biological"], keywords["Psionic"] };
                k.abilities = new List<Ability> { revitalize, shell };
                k.weapons = new List<WeaponTemplate> { amp };
                k.primaryWeapon = amp;
                k.radius = AllianceModels.SphinxianRadius;
                k.height = AllianceModels.SphinxianHeight;
            });
            if (weaver.prefab == null)
            {
                weaver.prefab = BuildSphinxianAdeptPrefab("SphinxianWeaver", weaver, true, whiteRobes: true);
                EditorUtility.SetDirty(weaver);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/SphinxianWeaver.asset", u =>
            {
                u.displayName = "Sphinxian Weaver";
                u.role = UnitRole.Specialist;
                u.description = "Sphinxian psionics can be used to mend wounds and project barriers to shield allies. A lone Sphinxian in white robes (5 health, no armor, 100% accuracy) with a Psionic Amplifier (5 damage whatever the armor, 10 m, living targets only). Psionic Revitalize: a friendly Biological soldier within 25 m, herself too, restores 5 health. Psionic Shell: every soldier in a friendly unit within 25 m gets +1 Armor Level until the start of her next turn. A Specialist, so you can field more than one.";
                u.leader = weaver;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// Psionic Blades: Damage 5, Shots 2, Penetration X, +0% accuracy, Range 2 m; Melee, Psi Weapon. The Distruptrix's
        /// blades of psionic force, from both wrists.
        /// </summary>
        public static WeaponTemplate EnsurePsionicBlades(Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Weapons");
            return GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/PsionicBlades.asset", w =>
            {
                w.displayName = "Psionic Blades";
                w.baseDamage = 5; w.shots = 2;
                w.hasPenetration = false;   // Penetration X
                w.accuracyBonus = 0;
                w.range = 2f;
                w.keywords = new List<Keyword> { keywords["Melee"], keywords["Psi Weapon"] };
            });
        }

        /// <summary>
        /// Sphinxian Distruptrix (Specialist, Sphinxian Republic): 1 Sphinxian Distruptrix (Health 5, Armor 0, Accuracy 100%,
        /// Move 10 m; Biological, Psionic) with a Psionic Amplifier and Psionic Blades, and three active abilities:
        /// Psionic Shock (an aimed attack on one enemy Biological soldier within 15 m: 15 damage that can't be mitigated),
        /// Psionic Disruption (an enemy unit within 15 m: 3 damage to each Biological soldier, then −50% accuracy until her
        /// next turn) and Psionic Warp (any unit within 15 m, hers too, friend or foe, moved to a valid spot anywhere). A lone
        /// Sphinxian in a purple robe with a blindfold, the amplifier backpack and glowing blades from both wrists. Existing
        /// assets keep their Inspector edits.
        /// </summary>
        public static UnitTemplate EnsureSphinxianDistruptrix(Faction faction, Dictionary<string, Keyword> keywords)
        {
            EnsureFolder(DataDir, "Soldiers");
            EnsureFolder(DataDir, "Units");
            EnsureFolder(DataDir, "Abilities");
            EnsureFolder(DataDir, "Weapons");
            var amp = EnsurePsionicAmplifier(keywords);
            var blades = EnsurePsionicBlades(keywords);
            // The abilities' weapons (not carried: used through the abilities).
            var shockWeapon = GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/PsionicShock.asset", w =>
            {
                w.displayName = "Psionic Shock";
                w.baseDamage = 15; w.shots = 1;
                w.hasPenetration = false;   // Penetration X: armor doesn't matter
                w.accuracyBonus = 0;
                w.range = 15f;
                w.keywords = new List<Keyword> { keywords["Psi Weapon"], keywords["Unmitigated"] };
            });
            var disruptionWeapon = GetOrCreate<WeaponTemplate>($"{DataDir}/Weapons/PsionicDisruption.asset", w =>
            {
                w.displayName = "Psionic Disruption";
                w.baseDamage = 3; w.shots = 1;
                w.hasPenetration = false;   // Penetration X
                w.accuracyBonus = 0;
                w.range = 15f;
                w.keywords = new List<Keyword> { keywords["Psi Weapon"] };
            });
            var shock = GetOrCreate<Ability>($"{DataDir}/Abilities/PsionicShock.asset", a =>
            {
                a.displayName = "Psionic Shock";
                a.description = "Active. An aimed attack on one enemy Biological soldier within 15 m she can see: 15 damage that can't be mitigated (armor and damage reduction don't apply). It rolls to hit like a shot.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Soldier;
                a.affects = AuraAffects.Enemies;
                a.includeSelf = false;
                a.range = 15f;
                a.attackWeapon = shockWeapon;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            var disruption = GetOrCreate<Ability>($"{DataDir}/Abilities/PsionicDisruption.asset", a =>
            {
                a.displayName = "Psionic Disruption";
                a.description = "Active. Choose an enemy unit within 15 m with Biological soldiers: each of them takes 3 damage (whatever the armor; no hit roll, no line of sight needed), and those left standing are Psionically Disrupted: −50% accuracy until the start of her next turn.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Unit;
                a.affects = AuraAffects.Enemies;
                a.includeSelf = false;
                a.range = 15f;
                a.targetMustHave = keywords["Biological"];
                a.attackWeapon = disruptionWeapon;
                a.grantsKeyword = keywords["Psionically Disrupted"];
                a.grantUntilNextTurn = true;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            var warp = GetOrCreate<Ability>($"{DataDir}/Abilities/PsionicWarp.asset", a =>
            {
                a.displayName = "Psionic Warp";
                a.description = "Active. Choose any unit within 15 m (measured to its closest soldier), friend or foe, her own too, then any spot on the battlefield: the whole unit is moved there at once, keeping its formation. Every soldier must have somewhere to stand, inside the battlefield and clear of other soldiers. It isn't a move: the warped unit's own move and action aren't affected.";
                a.kind = AbilityKind.Active;
                a.keywords = new List<Keyword>();
                a.targets = AbilityTarget.Unit;
                a.affects = AuraAffects.Everyone;
                a.includeSelf = true;
                a.range = 15f;
                a.warpsTarget = true;
                a.usesPerTurn = 1;
                a.usesPerBattle = 0;
            });
            var distruptrix = GetOrCreate<SoldierTemplate>($"{DataDir}/Soldiers/SphinxianDistruptrix.asset", k =>
            {
                k.displayName = "Sphinxian Distruptrix";
                k.health = 5; k.armorLevel = 0; k.accuracy = 100; k.movementRange = 10f;
                k.keywords = new List<Keyword> { keywords["Biological"], keywords["Psionic"] };
                k.abilities = new List<Ability> { shock, disruption, warp };
                k.weapons = new List<WeaponTemplate> { amp, blades };
                k.primaryWeapon = amp;
                k.radius = AllianceModels.SphinxianRadius;
                k.height = AllianceModels.SphinxianHeight;
            });
            if (distruptrix.prefab == null)
            {
                distruptrix.prefab = BuildSphinxianAdeptPrefab("SphinxianDistruptrix", distruptrix, true, distruptrix: true);
                EditorUtility.SetDirty(distruptrix);
            }
            var unit = GetOrCreate<UnitTemplate>($"{DataDir}/Units/SphinxianDistruptrix.asset", u =>
            {
                u.displayName = "Sphinxian Distruptrix";
                u.role = UnitRole.Specialist;
                u.description = "The Apex of Sphinxian psionics the Distruptrix is capable of incredible feats of psionic power and will not hesitate to use them. A lone blindfolded Sphinxian (5 health, no armor, 100% accuracy) with a Psionic Amplifier (5 damage whatever the armor, 10 m) and Psionic Blades for when an enemy is within 2 m (2 strikes of 5 damage whatever the armor); all of it only affects living (Biological) targets. Psionic Shock: an aimed attack on an enemy within 15 m for 15 damage that can't be mitigated. Psionic Disruption: an enemy unit within 15 m takes 3 damage per soldier and suffers −50% accuracy until her next turn. Psionic Warp: move any unit within 15 m, friend or foe, to any valid spot on the battlefield. A Specialist, so you can field more than one.";
                u.leader = distruptrix;
                u.members = new List<UnitTemplate.Member>();
            });
            if (!faction.units.Contains(unit))
            {
                faction.units.Add(unit);
                EditorUtility.SetDirty(faction);
            }
            return unit;
        }

        /// <summary>
        /// A Sphinxian Adept or Instructrix: the Sphinxian placeholder without its armor or rifle. Adepts are bare-chested,
        /// in an ankle-length skirt; the Instructrix wears a robe with sleeves and a gold collar. Cloth in the primary colour
        /// (the Republic's purple when deployed). Both carry the Psionic Amplifier as a backpack with a glowing coil.
        /// </summary>
        /// <param name="whiteRobes">The Weaver: the Instructrix's robe in white, which stays white whatever the faction's colour.</param>
        /// <param name="distruptrix">The Distruptrix: also a dark blindfold and a glowing purple blade from each wrist.</param>
        private static GameObject BuildSphinxianAdeptPrefab(string name, SoldierTemplate template, bool instructrix, bool whiteRobes = false, bool distruptrix = false)
        {
            AllianceModels.EnsureBuilt();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(AllianceModels.SphinxianPrefab);
            var cloth = whiteRobes
                ? GetOrCreateMaterial("Weaver_White", new Color(0.94f, 0.93f, 0.9f))
                : GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
            var psionic = GetOrCreateMaterial("Psionic_Glow", new Color(0.78f, 0.45f, 1f));
            var root = Object.Instantiate(source);
            root.name = name;
            var sso = new SerializedObject(root.GetComponent<Soldier>());
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = instructrix;
            sso.ApplyModifiedPropertiesWithoutUndo();
            var model = root.transform.Find("Model").gameObject;

            // No armor and no rifle.
            var remove = new HashSet<string> { "Breastplate", "Backplate", "Pauldron", "Thigh Plate", "Greave", "Faulds", "Tabard", "Tabard Sign",
                "Bracer", "Rifle", "Rifle Stock", "Rifle Sight" };
            foreach (var t in model.GetComponentsInChildren<Transform>().Where(t => remove.Contains(t.name)).ToList())
                Object.DestroyImmediate(t.gameObject);

            // An ankle-length skirt from the gold belt down, flaring slightly.
            // (Wide and deep enough to hide the legs: the thighs angle forward.)
            Part(model, "Skirt", PrimitiveType.Cylinder, cloth, new Vector3(0f, 0.8f, 0.04f), new Vector3(0.46f, 0.24f, 0.4f));
            Part(model, "Skirt Hem", PrimitiveType.Cylinder, cloth, new Vector3(0f, 0.34f, 0.05f), new Vector3(0.52f, 0.26f, 0.44f));
            if (instructrix)
            {
                // The robe: a bodice up to the shoulders, sleeves down the arms and a gold collar.
                Part(model, "Robe", PrimitiveType.Capsule, cloth, new Vector3(0f, 1.3f, 0f), new Vector3(0.36f, 0.26f, 0.26f));
                foreach (float side in new[] { -1f, 1f })
                {
                    Part(model, "Sleeve", PrimitiveType.Capsule, cloth, new Vector3(side * 0.23f, 1.3f, 0.02f), new Vector3(0.12f, 0.16f, 0.12f));
                    Part(model, "Cuff", PrimitiveType.Cylinder, cloth, new Vector3(side * 0.2f, 1.12f, 0.14f), new Vector3(0.11f, 0.08f, 0.11f), new Vector3(72f, 0f, 0f));
                }
                Part(model, "Robe Collar", PrimitiveType.Cylinder, gold, new Vector3(0f, 1.5f, 0.01f), new Vector3(0.2f, 0.02f, 0.2f));
            }
            // The Psionic Amplifier, worn as a backpack: a pack with a glowing coil on top and a glowing panel.
            Part(model, "Backpack", PrimitiveType.Cube, metal, new Vector3(0f, 1.3f, -0.2f), new Vector3(0.26f, 0.32f, 0.13f));
            Part(model, "Amplifier Panel", PrimitiveType.Cube, psionic, new Vector3(0f, 1.3f, -0.27f), new Vector3(0.14f, 0.18f, 0.01f));
            Part(model, "Amplifier Coil", PrimitiveType.Cylinder, psionic, new Vector3(0f, 1.5f, -0.2f), new Vector3(0.08f, 0.05f, 0.08f));
            foreach (float side in new[] { -1f, 1f })
                Part(model, "Backpack Strap", PrimitiveType.Cube, metal, new Vector3(side * 0.09f, 1.36f, -0.02f), new Vector3(0.035f, 0.3f, 0.25f));
            if (distruptrix)
            {
                // A blindfold over the eyes, and a psionic blade reaching forward from each wrist.
                var blindfold = GetOrCreateMaterial("Blindfold", new Color(0.08f, 0.07f, 0.1f));
                Part(model, "Blindfold", PrimitiveType.Cylinder, blindfold, new Vector3(0f, 1.73f, 0.025f), new Vector3(0.235f, 0.028f, 0.24f));
                foreach (float side in new[] { -1f, 1f })
                    Part(model, "Psionic Blade", PrimitiveType.Cube, psionic, new Vector3(side * 0.17f, 1.08f, 0.52f), new Vector3(0.018f, 0.07f, 0.5f));
            }

            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// A Sphinxian soldier's model: a copy of the Sphinxian placeholder (Alliance Models), whose fitted armor is in the
        /// primary colour, so it's the Republic's royal purple when deployed. A Matron also wears a gold crest on her circlet
        /// and gold trims on her pauldrons.
        /// </summary>
        /// <param name="pistol">Holding a pistol in the right hand instead of the rifle (the Lady of War).</param>
        private static GameObject BuildSphinxianSoldierPrefab(string name, SoldierTemplate template, bool matron, bool pistol = false)
        {
            AllianceModels.EnsureBuilt();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(AllianceModels.SphinxianPrefab);
            var gold = GetOrCreateMaterial("Dragon_Gold", new Color(0.93f, 0.71f, 0.22f));
            var root = Object.Instantiate(source);
            root.name = name;
            var sso = new SerializedObject(root.GetComponent<Soldier>());
            sso.FindProperty("template").objectReferenceValue = template;
            sso.FindProperty("isSergeant").boolValue = matron;
            sso.ApplyModifiedPropertiesWithoutUndo();
            if (pistol)
            {
                var model = root.transform.Find("Model").gameObject;
                foreach (var part in new[] { "Rifle", "Rifle Stock", "Rifle Sight" })
                {
                    var t = model.transform.Find(part);
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                }
                var metal = GetOrCreateMaterial("Weapon", new Color(0.22f, 0.22f, 0.24f));
                var psionic = GetOrCreateMaterial("Psionic_Glow", new Color(0.78f, 0.45f, 1f));
                Part(model, "Gauss Pistol", PrimitiveType.Cube, metal, new Vector3(0.16f, 1.1f, 0.36f), new Vector3(0.05f, 0.07f, 0.2f));
                Part(model, "Pistol Grip", PrimitiveType.Cube, metal, new Vector3(0.16f, 1.05f, 0.29f), new Vector3(0.04f, 0.09f, 0.05f), new Vector3(15f, 0f, 0f));
                Part(model, "Pistol Coil", PrimitiveType.Cylinder, psionic, new Vector3(0.16f, 1.1f, 0.47f), new Vector3(0.05f, 0.02f, 0.05f), new Vector3(90f, 0f, 0f));
            }
            if (matron)
            {
                var model = root.transform.Find("Model").gameObject;
                Part(model, "Matron Crest", PrimitiveType.Cube, gold, new Vector3(0f, 1.86f, 0.0f), new Vector3(0.03f, 0.1f, 0.18f));
                foreach (float side in new[] { -1f, 1f })
                    Part(model, "Pauldron Trim", PrimitiveType.Cube, gold, new Vector3(side * 0.22f, 1.52f, 0f), new Vector3(0.17f, 0.02f, 0.17f));
            }
            var prefab = SoldierAnimationSetup.SavePlaceholder(root, $"{Root}/Prefabs/Units/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        [MenuItem("Bellum Aethereum/Rebuild Unit Catalog")]
        public static void RebuildUnitCatalog()
        {
            var keywords = EnsureKeywords();
            var factions = EnsureFactions();
            EnsureFieldCommander(factions[0], keywords);
            EnsureDragonHierarch(factions[1], keywords);
            EnsureDrakkinSquad(factions[1], keywords);
            EnsureDrakkinSkymasterSquad(factions[1], keywords);
            EnsureTyrantHoverTank(factions[1], keywords);
            EnsureKoboldMechanist(factions[1], keywords);
            EnsureKoboldMilitia(factions[1], keywords);
            EnsureKoboldHeartstrikeSpearTeam(factions[1], keywords);
            EnsureDraconisWeaponNames(factions[1]);
            EnsureDrakkinExemplar(factions[1], keywords);
            EnsureRaskUltima(factions[2], keywords);
            EnsureRaskRifleTeam(factions[2], keywords);
            EnsureRaskWeapons(factions[2]);
            EnsureStingerHeavyRobot(factions[2], keywords);
            EnsureIntimidatorMediumRobot(factions[2], keywords);
            EnsureRaskBlackhand(factions[2], keywords);
            EnsureRaskRedhand(factions[2], keywords);
            EnsureRaskReliquary(factions[2], keywords);
            EnsureIsfRifleSquad(factions[0], keywords);
            EnsureHeavyWeaponsTeam(factions[0], keywords);
            EnsureIsfRanger(factions[0], keywords);
            EnsureIsfBoardingTeam(factions[0], keywords);
            EnsureMasterSergeantJakoby(factions[0], keywords);
            EnsureMarshalCommandTank(factions[0], keywords);
            EnsureWorkhorseTransport(factions[0], keywords);
            EnsureMortarTeam(factions[0], keywords);   // after the ISF Rifle Squad: it uses its ISF Rifleman
            EnsureSagittariusMbt(factions[0], keywords);
            EnsureOlympianMech(factions[0], keywords);
            EnsureIsfSupportSpecialist(factions[0], keywords, "IsfCombatEngineer", "ISF Combat Engineer", "RepairKit",
                "An ISF soldier trained to keep the army's machines fighting: 5 health, Armor Level 2, 75% accuracy and an Assault Rifle (4 damage, penetration 1, 20 m). Carries a Repair Kit: once a turn, a friendly Mechanical soldier within 5 m restores 10 health. Keep the engineer just behind your tanks, mechs and transports. A Specialist of one soldier; you can take more than one.");
            EnsureIsfSupportSpecialist(factions[0], keywords, "IsfCombatMedic", "ISF Combat Medic", "Medkit",
                "An ISF soldier trained to keep the infantry on its feet: 5 health, Armor Level 2, 75% accuracy and an Assault Rifle (4 damage, penetration 1, 20 m). Carries a Medkit: once a turn, a friendly Biological soldier within 5 m (the medic too) restores 5 health. Keep the medic close to your rifle squads. A Specialist of one soldier; you can take more than one.");
            EnsureEquipment();
            EnsureLargeMachines(keywords);
            EnsureLongTankGrenade();
            EnsureMachineGunTenShots();
            SoldierAnimationSetup.EnsureBaseController();   // the Standing/Moving/Shooting controller animated models use
            EnsureFistOfMars(factions[0], keywords);
            var xtara = EnsureCrownPrincessXtara(factions[1], keywords);
            EnsureHeadtakers(factions[1], keywords, xtara);   // only with X'tara
            EnsureFeralKobolds(factions[1], keywords, xtara);   // after the Headtakers: led by a Headtaker
            EnsureKoboldZealot(factions[1], keywords, xtara);   // after the Feral Kobolds: has the Feral Kobold's stats
            EnsureBeasthunterCavalry(factions[2], keywords);   // after the Sagittarius MBT (Large, 50 m grenade): it copies its stats
            EnsureSphinxianRifleCohort(factions[3], keywords);
            EnsureSphinxianLadyOfWar(factions[3], keywords);
            EnsureSphinxianAdeptCohort(factions[3], keywords);
            EnsureSphinxianWeaver(factions[3], keywords);
            EnsureSphinxianDistruptrix(factions[3], keywords);
            EnsureUniqueUnits(keywords);
            AssetDatabase.SaveAssets();
            var catalog = EnsureUnitCatalog();
            AllianceModels.EnsureBuilt();   // models for races with no units yet (Skael, Sphinxians)
            EnsureSupplyCosts(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Eldoria] Unit catalog: {catalog.units.Count} unit(s), {catalog.factions.Count} faction(s).");
        }

        /// <summary>
        /// Works out every unit's Supply Cost from its stats (<see cref="Eldoria.Rules.SupplyCost"/>), with the weapon names
        /// and changes of the faction that fields it, and stores it on the unit. Recalculated on every rebuild, so it follows
        /// any change to the unit's stats.
        /// </summary>
        public static void EnsureSupplyCosts(UnitCatalog catalog)
        {
            foreach (var unit in catalog.Available)
            {
                var faction = catalog.Factions.FirstOrDefault(f => f.Has(unit));
                var parts = Eldoria.Rules.SupplyCost.Breakdown(unit, faction);
                int cost = Mathf.Max(0, Eldoria.Rules.SupplyCost.Round(parts.Total + unit.supplyCostAdjustment));   // the formula, plus any surcharge, to a multiple of 5
                if (unit.supplyCost != cost)
                {
                    unit.supplyCost = cost;
                    EditorUtility.SetDirty(unit);
                }
                Debug.Log($"[Eldoria] Supply Cost: {unit.displayName}: {parts}" + (unit.supplyCostAdjustment != 0 ? $" + {unit.supplyCostAdjustment} adjustment = {cost}" : ""));
            }
        }

        /// <summary>
        /// The unit catalog for army lists (Resources/UnitCatalog): every unit in Data/Units, Commanders first, then
        /// Infantry, Heavy Support and Specialists; every faction in Data/Factions (those in FactionNames first, in that
        /// order, then any others by name); and the materials for
        /// deploying units at runtime. The demo army (the builder's starting list) is left as it is.
        /// </summary>
        public static UnitCatalog EnsureUnitCatalog()
        {
            EnsureFolder(Root, "Resources");
            var catalog = GetOrCreate<UnitCatalog>($"{Root}/Resources/{UnitCatalog.ResourcePath}.asset", c => { });
            catalog.units = AssetDatabase.FindAssets("t:UnitTemplate", new[] { $"{DataDir}/Units" })
                .Select(g => AssetDatabase.LoadAssetAtPath<UnitTemplate>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(u => u != null)
                .OrderBy(u => u.role.ListOrder()).ThenBy(u => u.displayName).ToList();
            catalog.defaultArmy = catalog.defaultArmy.Where(u => u != null && catalog.units.Contains(u)).ToList();
            catalog.factions = AssetDatabase.IsValidFolder($"{DataDir}/Factions")
                ? AssetDatabase.FindAssets("t:Faction", new[] { $"{DataDir}/Factions" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(f => f != null)
                    .OrderBy(f => FactionOrder(f)).ThenBy(f => f.displayName).ToList()
                : new List<Faction>();

            catalog.primaryColorMaterial = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
            catalog.leaderMarker = GetOrCreateMaterial("Sergeant_Gold", new Color(0.95f, 0.72f, 0.2f));
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        /// <summary>A faction's place in <see cref="FactionNames"/> (by asset file name); factions not listed come after.</summary>
        private static int FactionOrder(Faction faction)
        {
            int i = System.Array.FindIndex(FactionNames, f => f.file == faction.name);
            return i < 0 ? int.MaxValue : i;
        }

        /// <summary>
        /// Spawns a unit from an existing template asset at any spot in the open scene (keeping prefab links).
        /// AI units are recoloured red; units of more than one soldier get the floating leader marker.
        /// Soldiers are placed on the ground below them.
        /// </summary>
        public static Unit SpawnUnit(UnitTemplate template, Side side, Vector3 position, Quaternion facing, string unitName)
        {
            var unit = UnitFactory.Spawn(template, side, position, facing, unitName: unitName,
                instantiate: (prefab, parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));

            if (side == Side.AI)
            {
                var blue = GetOrCreateMaterial("Player_Armor", new Color(0.18f, 0.32f, 0.62f));
                var red = GetOrCreateMaterial("Enemy_Armor", new Color(0.62f, 0.16f, 0.14f));
                foreach (var r in unit.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial == blue) r.sharedMaterial = red;
            }

            foreach (var soldier in unit.Soldiers)
            {
                var p = soldier.transform.position;
                if (Physics.Raycast(new Vector3(p.x, 50f, p.z), Vector3.down, out var hit, 100f,
                        Eldoria.Terrain.TerrainLayers.StructureMask, QueryTriggerInteraction.Ignore))
                    soldier.transform.position = new Vector3(p.x, hit.point.y, p.z);
            }

            if (unit.Soldiers.Count > 1)
            {
                var marker = unit.gameObject.AddComponent<LeaderMarker>();
                var markerSo = new SerializedObject(marker);
                markerSo.FindProperty("material").objectReferenceValue = GetOrCreateMaterial("Sergeant_Gold", new Color(0.95f, 0.72f, 0.2f));
                markerSo.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(unit);
            return unit;
        }

        /// <summary>Creates (or loads) every keyword asset and the keyword library. Returns them by name.</summary>
        public static Dictionary<string, Keyword> EnsureKeywords()
        {
            EnsureFolder(Root, "Data");
            EnsureFolder(DataDir, "Keywords");

            Keyword Kw(string file, string name, KeywordTarget target, string description) =>
                GetOrCreate<Keyword>($"{DataDir}/Keywords/{file}.asset", k =>
                {
                    k.displayName = name;
                    k.appliesTo = target;
                    k.description = description;
                });
            Kw("Explosive", "Explosive", KeywordTarget.Weapon, "An explosive weapon. A trait for other rules to check.");
            Kw("Incendiary", "Incendiary", KeywordTarget.Weapon, "Only damages targets with the Biological keyword.");
            Kw("Robotic", "Robotic", KeywordTarget.Soldier, "A machine rather than a person. A trait for other rules to check.");
            Kw("Biological", "Biological", KeywordTarget.Soldier, "A living being. Every living soldier has this keyword.");
            GetOrCreate<Keyword>($"{DataDir}/Keywords/PsiWeapon.asset", k =>
            {
                k.displayName = "Psi Weapon";
                k.appliesTo = KeywordTarget.Weapon;
                k.description = "A psionic attack on the mind: the target of the volley must be Biological. No effect on (and can't be aimed at) a target that isn't.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        party = KeywordParty.Target, condition = KeywordCondition.Lacks, keyword = AssetDatabase.LoadAssetAtPath<Keyword>($"{DataDir}/Keywords/Biological.asset"),
                        effect = KeywordEffect.NoEffect
                    }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Toxic.asset", k =>
            {
                k.displayName = "Toxic";
                k.appliesTo = KeywordTarget.Weapon;
                k.description = "Only harms living beings: no effect on a target that isn't Biological.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        party = KeywordParty.Target, condition = KeywordCondition.Lacks, keyword = AssetDatabase.LoadAssetAtPath<Keyword>($"{DataDir}/Keywords/Biological.asset"),
                        effect = KeywordEffect.NoEffect
                    }
                };
            });

            Kw("Moved", "Moved", KeywordTarget.Soldier, "Gained by a soldier who moves; removed at the start of the next turn.");

            // Cover: a Half-cover object grants In half-cover to soldiers within 5 m; attacks on them take −25%
            // accuracy if that object is between attacker and target.
            var inHalfCover = GetOrCreate<Keyword>($"{DataDir}/Keywords/InHalfCover.asset", k =>
            {
                k.displayName = "In half-cover";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Within 5 m of half-cover. Attacks against this soldier take −25% accuracy if the cover is between them.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, condition = KeywordCondition.Always,
                        effect = KeywordEffect.AccuracyPenalty, amount = 25, onlyIfSourceIsBetween = true
                    }
                };
            });
            // Full cover: a soldier fully concealed behind the cover can't be targeted by a shooting attack.
            var inFullCover = GetOrCreate<Keyword>($"{DataDir}/Keywords/InFullCover.asset", k =>
            {
                k.displayName = "In full cover";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Fully concealed behind cover: can't be targeted by a shooting attack while the cover is between them.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, condition = KeywordCondition.Always,
                        effect = KeywordEffect.CannotBeTargeted, onlyIfSourceIsBetween = true
                    }
                };
            });
            var fullCover = GetOrCreate<Keyword>($"{DataDir}/Keywords/FullCover.asset", k =>
            {
                k.displayName = "Full-cover";
                k.appliesTo = KeywordTarget.TerrainObject;
                k.grantsNearby = inFullCover;
            });
            // Full cover works at any distance: it only has to be between the shooter and the target.
            fullCover.description = "A soldier is In full cover against any attacker this object is between, however far either is from it.";
            fullCover.grantsWhenBetween = true;
            EditorUtility.SetDirty(fullCover);
            inFullCover.description = "Fully concealed behind cover: can't be targeted by a shooting attack. Applies whenever a Full-cover object is between the attacker and the soldier.";
            EditorUtility.SetDirty(inFullCover);
            GetOrCreate<Keyword>($"{DataDir}/Keywords/IndirectFire.asset", k =>
            {
                k.displayName = "Indirect fire";
                k.appliesTo = KeywordTarget.Weapon;
                k.description = "Fires over obstacles: ignores line of sight (including cover) and all accuracy modifiers.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction { condition = KeywordCondition.Always, effect = KeywordEffect.IgnoresLineOfSight },
                    new KeywordInteraction { condition = KeywordCondition.Always, effect = KeywordEffect.IgnoresAccuracyModifiers },
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/HalfCover.asset", k =>
            {
                k.displayName = "Half-cover";
                k.appliesTo = KeywordTarget.TerrainObject;
                k.description = "Soldiers within 5 m gain In half-cover.";
                k.grantsNearby = inHalfCover;
                k.grantRadius = 5f;
            });

            Kw("Officer", "Officer", KeywordTarget.Soldier, "A commissioned officer. (Effect not designed yet.)");
            Kw("Solo", "Solo", KeywordTarget.Soldier, "Fights as a unit of one. No effect on its own; some weapons and abilities check for it.");
            Kw("Magic", "Magic", KeywordTarget.Soldier, "Wields magic. No effect on its own; some weapons and abilities check for it.");
            Kw("Spell", "Spell", KeywordTarget.Ability, "A magical ability. Can't be cast by a soldier whose unit sprinted this turn.");
            Kw("Pistol", "Pistol", KeywordTarget.Weapon, "A sidearm: no accuracy penalty in close range (other weapons take −50% there, unless Melee).");
            Kw("SniperPrecision", "Sniper Precision", KeywordTarget.Soldier,
                "When this soldier shoots, the player picks the specific enemy soldier they target instead of the closest one.");
            Kw("Deployed", "Deployed", KeywordTarget.Weapon, "This weapon can't be used in a volley if the soldier holding it has moved this turn.");
            Kw("Psionic", "Psionic", KeywordTarget.Soldier, "Innately psionic (every Sphinxian is). A trait for other rules to check.");
            Kw("Cavalry", "Cavalry", KeywordTarget.Soldier, "Mounted (e.g. on motorcycles): this unit cannot sprint.");
            Kw("Swarm", "Swarm", KeywordTarget.Soldier,
                "Expands the unit's cohesion radius to 10 m (normally 5 m): if the unit's leader has it, the rest of the unit may end a move up to 10 m from the leader.");
            Kw("Unique", "Unique", KeywordTarget.Soldier, "Only one of this unit may appear in an army list.");
            Kw("Large", "Large", KeywordTarget.Soldier, "A very large creature. No effect on its own yet; other rules can check for it.");
            Kw("JumpPack", "Jump Pack", KeywordTarget.Soldier,
                "Able to climb up objects without movement cost: climbing onto an object costs this soldier 0 m (normally 10 m).");
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Transport.asset", k =>
            {
                k.displayName = "Transport";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "A transport vehicle: has the abilities Embark and Disembark. It can carry one unit of Biological soldiers, however many there are.";
            }, k =>
            {
                EnsureTransportAbilities();
                foreach (var file in new[] { "Embark", "Disembark" })
                {
                    var ability = AssetDatabase.LoadAssetAtPath<Ability>($"{DataDir}/Abilities/{file}.asset");
                    if (ability != null && !k.grantsAbilities.Contains(ability)) k.grantsAbilities.Add(ability);
                }
            });
            Kw("Hover", "Hover", KeywordTarget.Soldier,
                "Terrain cannot reduce the movement of this soldier: a move costs only its flat distance (no climbing cost, no wading penalty, slopes cost no extra).");
            Kw("Heavy", "Heavy", KeywordTarget.Soldier, "A heavy war machine. No effect on its own yet; other rules can check for it.");
            Kw("Natural", "Natural", KeywordTarget.Weapon, "A natural weapon (claws, teeth...): can't be disabled by Disarm.");
            Kw("InCloseRange", "In close range", KeywordTarget.Soldier,
                "A Biological enemy is less than 2 m away: −50% accuracy except with Pistol or Melee weapons (blasts, spells and other abilities are unaffected).");
            GetOrCreate<Keyword>($"{DataDir}/Keywords/DivineSanctuary.asset", k =>
            {
                k.displayName = "Divine Sanctuary";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Blessed by a Battle Priest: +1 Armor Level.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, condition = KeywordCondition.Always,
                        effect = KeywordEffect.ArmorBonus, amount = 1
                    }
                };
            }, k =>
            {
                // Blessed soldiers glitter gold while the spell lasts.
                k.sparkles = true;
                k.sparkleColor = new Color(1f, 0.82f, 0.25f, 1f);
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Chromashift.asset", k =>
            {
                k.displayName = "Chromashift";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Wearing chromashift textiles (the ISF Ranger's Chromashift Textiles): attacks against this soldier take −25% accuracy.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, party = KeywordParty.Target, condition = KeywordCondition.Always,
                        effect = KeywordEffect.AccuracyPenalty, amount = 25
                    }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Stimulated.asset", k =>
            {
                k.displayName = "Stimulated";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "On combat stimulants (Combat Stimulants): damage reduction 1, so every hit this soldier takes is 1 less after armor (not below 0).";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, party = KeywordParty.Target, condition = KeywordCondition.Always,
                        effect = KeywordEffect.DamageReduction, amount = 1
                    }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Adrenalized.asset", k =>
            {
                k.displayName = "Adrenalized";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Fuelled by an adrenal implant (Adrenal Implant): damage reduction 2, so every hit this soldier takes is 2 less after armor (not below 0).";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, party = KeywordParty.Target, condition = KeywordCondition.Always,
                        effect = KeywordEffect.DamageReduction, amount = 2
                    }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/PsionicallyGuided.asset", k =>
            {
                k.displayName = "Psionically Guided";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Guided by a Lady of War's Psionic Guidance: this soldier's attacks always hit, until its unit's next attack (a shooting volley or an attack ability) this turn.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction { role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always, effect = KeywordEffect.AlwaysHits },
                };
            }, k => k.wearsOffAfterAttack = true);
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Designated.asset", k =>
            {
                k.displayName = "Designated";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Marked by a Target Designator: attacks against this soldier get +25% accuracy, until the start of the designator's next turn.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, party = KeywordParty.Target, condition = KeywordCondition.Always,
                        effect = KeywordEffect.AccuracyBonus, amount = 25
                    }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Unmitigated.asset", k =>
            {
                k.displayName = "Unmitigated";
                k.appliesTo = KeywordTarget.Weapon;
                k.description = "This attack's damage can't be mitigated: damage reduction doesn't apply (and with Penetration X, neither does armor).";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction { condition = KeywordCondition.Always, effect = KeywordEffect.IgnoresDamageReduction }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/PsionicallyDisrupted.asset", k =>
            {
                k.displayName = "Psionically Disrupted";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Reeling from a Sphinxian Distruptrix's Psionic Disruption: −50% accuracy, until the start of the Distruptrix's next turn.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction { role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always, effect = KeywordEffect.AccuracyPenalty, amount = 50 }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/PsionicShell.asset", k =>
            {
                k.displayName = "Psionic Shell";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Shielded by a Sphinxian Weaver's Psionic Shell: +1 Armor Level, until the start of the Weaver's next turn.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenDefending, condition = KeywordCondition.Always,
                        effect = KeywordEffect.ArmorBonus, amount = 1
                    }
                };
            }, k =>
            {
                // Shielded soldiers glitter purple while the shell lasts.
                k.sparkles = true;
                k.sparkleColor = new Color(0.72f, 0.35f, 1f, 1f);
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Sanctified.asset", k =>
            {
                k.displayName = "Sanctified";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Within 20 m of a friendly Rask Reliquary (Biological soldiers only, not the Reliquary itself): +2 damage and +20% accuracy with weapons.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction { role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always, effect = KeywordEffect.DamageBonus, amount = 2 },
                    new KeywordInteraction { role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always, effect = KeywordEffect.AccuracyBonus, amount = 20 },
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/UnderImperialMandate.asset", k =>
            {
                k.displayName = "Under Imperial Mandate";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Within 15 m of Crown Princess X'tara (friendly Biological soldiers, not X'tara herself): +1 penetration with weapons that have a penetration value.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction { role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always, effect = KeywordEffect.PenetrationBonus, amount = 1 },
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/Empowered.asset", k =>
            {
                k.displayName = "Empowered";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Within 15 m of a friendly Drakkin Exemplar (not the Exemplar itself): +2 damage with weapons.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always,
                        effect = KeywordEffect.DamageBonus, amount = 2
                    }
                };
            });
            GetOrCreate<Keyword>($"{DataDir}/Keywords/LedFromTheFront.asset", k =>
            {
                k.displayName = "Led from the front";
                k.appliesTo = KeywordTarget.Soldier;
                k.description = "Within 15 m of a friendly Field Commander (not the commander themself): +15% accuracy.";
                k.interactions = new List<KeywordInteraction>
                {
                    new KeywordInteraction
                    {
                        role = KeywordRole.WhenAttacking, condition = KeywordCondition.Always,
                        effect = KeywordEffect.AccuracyBonus, amount = 15
                    }
                };
            });

            // Categories: Traits are what a soldier is; Statuses come and go during play.
            var categories = new Dictionary<string, KeywordCategory>
            {
                ["Biological"] = KeywordCategory.Trait, ["Robotic"] = KeywordCategory.Trait,
                ["Officer"] = KeywordCategory.Trait, ["Solo"] = KeywordCategory.Trait, ["Magic"] = KeywordCategory.Trait,
                ["Spell"] = KeywordCategory.Trait, ["Pistol"] = KeywordCategory.Trait, ["Deployed"] = KeywordCategory.Trait,
                ["Mechanical"] = KeywordCategory.Trait, ["Tank"] = KeywordCategory.Trait, ["Manual Load"] = KeywordCategory.Trait, ["Melee"] = KeywordCategory.Trait, ["Sniper Precision"] = KeywordCategory.Trait,
                ["Large"] = KeywordCategory.Trait, ["Unique"] = KeywordCategory.Trait, ["Heavy"] = KeywordCategory.Trait, ["Jump Pack"] = KeywordCategory.Trait, ["Hover"] = KeywordCategory.Trait, ["Transport"] = KeywordCategory.Trait, ["Natural"] = KeywordCategory.Trait, ["Swarm"] = KeywordCategory.Trait, ["Cavalry"] = KeywordCategory.Trait, ["Psionic"] = KeywordCategory.Trait, ["In close range"] = KeywordCategory.Status,
                ["Divine Sanctuary"] = KeywordCategory.Status,
                ["Moved"] = KeywordCategory.Status, ["In half-cover"] = KeywordCategory.Status,
                ["In full cover"] = KeywordCategory.Status, ["Led from the front"] = KeywordCategory.Status, ["Empowered"] = KeywordCategory.Status, ["Sanctified"] = KeywordCategory.Status, ["Under Imperial Mandate"] = KeywordCategory.Status,
                ["Chromashift"] = KeywordCategory.Status, ["Stimulated"] = KeywordCategory.Status, ["Adrenalized"] = KeywordCategory.Status, ["Psionically Guided"] = KeywordCategory.Status, ["Psionic Shell"] = KeywordCategory.Status, ["Psionically Disrupted"] = KeywordCategory.Status, ["Designated"] = KeywordCategory.Status, ["Unmitigated"] = KeywordCategory.Trait,
            };
            foreach (var guid in AssetDatabase.FindAssets("t:Keyword", new[] { $"{DataDir}/Keywords" }))
            {
                var k = AssetDatabase.LoadAssetAtPath<Keyword>(AssetDatabase.GUIDToAssetPath(guid));
                if (k != null && k.category == KeywordCategory.None && categories.TryGetValue(k.displayName, out var cat))
                {
                    k.category = cat;
                    EditorUtility.SetDirty(k);
                }
            }

            // --- Keyword library (lets rules find keywords like "Moved" by name at runtime) ---
            EnsureFolder(Root, "Resources");
            var library = GetOrCreate<KeywordLibrary>($"{Root}/Resources/{KeywordLibrary.ResourcePath}.asset", l => { });
            library.keywords = AssetDatabase.FindAssets("t:Keyword", new[] { $"{DataDir}/Keywords" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Keyword>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(k => k != null).OrderBy(k => k.displayName).ToList();
            EditorUtility.SetDirty(library);

            return library.keywords.ToDictionary(k => k.displayName);
        }


        /// <summary>Loads an asset, or creates it with <paramref name="init"/>. <paramref name="upgrade"/> runs on existing assets.</summary>
        private static T GetOrCreate<T>(string path, System.Action<T> init, System.Action<T> upgrade = null) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                if (upgrade != null)
                {
                    upgrade(asset);
                    EditorUtility.SetDirty(asset);
                }
                return asset; // keep any tweaks made in the inspector
            }
            asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            upgrade?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        internal static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        internal static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
