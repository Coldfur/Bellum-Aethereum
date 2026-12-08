# Bellum Aethereum

> **Four factions, all playable:** the International Space Force of Humanity
> (Field Commander, Master Sergeant Jakoby, Marshal Command Tank, ISF Rifle Squad, Heavy Weapons Team, Mortar Team, Sagittarius MBT, Olympian Mech, ISF Ranger, ISF Boarding Team, ISF Combat Engineer, ISF Combat Medic, Fist of Mars, Workhorse Transport), the Imperial Army of The Draconis Imperialis (Dragon
> Hierarch, Crown Princess X'tara, Drakkin Exemplar, Drakkin Squad, Kobold Militia, Drakkin Skymaster Squad, Tyrant Hover-tank, Kobold Mechanist, Kobold Heartstrike Spear Team, Headtakers, Feral Kobolds, Kobold Zealot) and the Most Holy Army of The Rask Divine Collective (Rask Ultima, Rask Rifle Team, Stinger Heavy Robot, Intimidator Medium Robot, Rask Blackhand, Rask Redhand, Rask Reliquary, Beasthunter Cavalry) and the Sphinxian Republic (Sphinxian Lady of War, Sphinxian Adept Cohort, Sphinxian Rifle Cohort, Sphinxian Weaver, Sphinxian Distruptrix). Every game system is here (army lists and factions, movement,
> terrain and cover, shooting, keywords, abilities, the AI, multiplayer, the seven maps and the menus). The weapons,
> abilities, keywords and placeholder soldier models are kept as a starting kit for new units.

Bellum Aethereum is a space opera turn-based strategy game focused on company-level warfare across a variety of
battlefields. Its tone sits between Star Trek and Warhammer 40k. The Free Nations Alliance (humanity, the Skael, the
Chrome, the Sphinxians, and associates such as the Rask and the Hive) faces Draconis Imperialis, the empire of the
Dragons and their bred Kobold and Drakkin castes, across an uneasy cease-fire. The setting and its races are
described in [`Docs/Lore.md`](Docs/Lore.md).

The goal of this project is to offer the tactical freedom of tabletop wargames with the convenience and tactical
minutiae of a computer strategy game.

Like on a tabletop, there's no grid and no hexes: soldiers move, take cover and shoot across an open 3D battlefield,
with every distance measured in meters. The game is built in Unity and is an early proof of concept, focused on
getting the rules right.

## Play it

1. Download [`Bellum-Aethereum-Windows.zip`](Bellum-Aethereum-Windows.zip) from this repo.
2. Unzip it anywhere and run `Bellum Aethereum/BellumAethereum.exe` (Windows 64-bit).

Or build the game yourself (see **Windows build** below) and run `Builds/BellumAethereum/BellumAethereum.exe`. The main menu has **Play**,
**Multiplayer**, **Quit**, the turn timer option (off by default, 10 minutes per turn) and the **AI difficulty** (Easy, Normal
or Hard: each faction has its own battle plan at each difficulty, twelve in all; Easy plans are simple and make mistakes,
Normal plans build an army for the plan and play soundly, Hard plans add focus fire, firing angles and pressing an advantage).

After **Play**, you'll:

1. **Choose a battlefield:** the Boxed in, the Open Season, the Siege of Ft Solstice, Polar Nonsense, Leisure Cruise, Desert Surprise or Untamed.
2. **Choose your faction**, which decides which units and commanders you can take.
3. **Build your army:** units whose Supply Costs add up to no more than 1000, with exactly 1 Commander (any other unit can be taken more than once). Units whose soldiers
   have weapon or equipment options can be customized. Then press **Confirm army**. **Save army** keeps the list (units
   and loadouts) in a file under a name of your choice; **Load army** (also on the faction choice) brings a saved one
   back. Army files live in `%USERPROFILE%\AppData\LocalLow\Bellum Aethereum\Bellum Aethereum\Armies` (**Open folder**
   in the Load panel opens it) and can be shared: copy one into that folder to load it.

The seven maps:

- **Boxed in:** an 80 × 60 m city block with a central plaza, laid out with 180° symmetry so both sides start out even.
- **Open Season:** 100 × 100 m of open, rolling farmland. Hills block line of sight. A river crosses the map:
  wading it costs double movement, unless you take the stone bridge or the ford. A farmhouse, a barn, a stone shed,
  and hay bales, carts and fences give cover.
- **Siege of Ft Solstice:** 100 × 130 m of desert, asymmetrical. You attack across 42 m of open sand from the south; the AI
  defends a massive fortress: three lanes through an outer wall, a middle wall, and a keep, with wall walks and battlements
  for manning the walls. **Get a unit leader onto
  the objective in the centre of the keep to win** (or wipe out the defenders).
- **Polar Nonsense:** 100 × 100 m of snow, laid out with 180° symmetry. Snowy knolls, ridges and rises block line of
  sight; a small polar station (a relay hut in the centre, a weather station and a supply shed on each side) and
  snowbanks, fuel drums, crates, ice boulders and fuel tanks give cover.
- **Leisure Cruise:** the cluttered inside of a ship, 50 × 150 m with 180° symmetry. Deploy in the hangar bays at
  either end; fight down a 6 m spine corridor (wide enough for vehicles), narrow side corridors along the hull and
  sixteen compartments between them, through a cargo hold in the middle. Crates, drums, debris, consoles, bunks,
  lockers and cargo containers everywhere.
- **Desert Surprise:** 140 × 140 m of open salt flat with 180° symmetry, built for tanks and long-range guns: long
  sightlines, a few low dunes for hull-down positions, and sparse cover (rock outcrops and wrecks, scrub and cairns).
  The surprise: a dry wadi on each side, a sunken channel from near each deployment strip to the centre, out of sight
  of the flat.
- **Untamed:** 100 × 100 m of dense alien jungle with 180° symmetry. Thickets of undergrowth block sight and
  movement, so the fighting happens at close range along 7 m trails (three from each side to a central clearing with
  an ancient shrine, linked through two glades). Boulders and the shrine give full cover; fallen trees and ferns, half.

The AI picks a random faction and builds its own random army under the same rules. You go first. Wipe out the enemy to
win (or, on Ft Solstice, take the objective). Once the battle is decided, the game goes back to the main menu after 10
seconds (or press **Main menu**, or **Restart**).

The frame rate is capped at about 60 fps (vsync waits 1 screen refresh per frame at 60 Hz, 2 at 120-144 Hz, 4 at
240 Hz) so the game doesn't run the GPU flat out.

### Multiplayer

Two players can play each other over a network. On the main menu, pick **Multiplayer**. There are two ways to connect.

**On Steam** (recommended: no IP addresses, port forwarding or firewall rules). Both players need Steam running and
signed in, each on their own computer and Steam account:

- **Quick Connect** joins the best open game (the same version, lowest ping first). If there isn't one, it hosts a
  game and waits, and the next player to press Quick Connect joins it. So two players can both press Quick Connect.
  Quick Connect battles have a **10-minute turn timer** for both players.
- **Host on Steam** opens a game that other players see in the server browser, and **Invite a friend** opens the Steam
  overlay to invite a Steam friend.
- **Server browser** lists the games being hosted, best first, with the host's name, region, an estimated ping and how
  long they've been waiting, and a **Join** button for each. It refreshes itself every few seconds (or press
  **Refresh**), and **Host a game** hosts from there.
- Accepting a Steam invite joins straight away (even if the game wasn't running).

**Direct, by IP address:**

1. One player presses **Host by IP**. The game shows their IP address and the port (**7777**).
2. The other player presses **Join by IP**, types in the host's IP address, and presses **Connect**.

Then, either way:

1. The host chooses the battlefield. Then both players choose a faction and build an army, and the battle starts once
   both have confirmed. Each player rolls a die: the highest roll deploys at the south edge and moves first for the
   whole battle (ties roll again).
4. Both players place their units in their deployment zones at the same time, without seeing each other's armies,
   and press Ready. The battle begins when both are ready.

Your multiplayer wins, losses and draws are kept on your own computer and shown only to you, on the Multiplayer page.

Steam testing: until the game has its own Steam App ID it runs as Valve's public test app, **Spacewar (480)**, set by
`steam_appid.txt` next to the exe (and in the project folder for the editor). Steam shows players as *playing
Spacewar*. Steam allows one signed-in account per computer, so a Steam game needs two computers (a second, free Steam
account works).

Things to check (direct connection):

- **Firewall:** the first time you host, Windows asks whether to let Bellum Aethereum through the firewall. Allow it, at least on
  private networks.
- **Same network (LAN):** use the address the host's game shows (usually `192.168.x.x` or `10.x.x.x`).
- **Over the internet:** the host's router must forward **TCP port 7777** to the host's computer, and the other player
  joins the host's *public* IP address. A virtual LAN tool, such as a VPN shared by both players, also works and avoids
  port forwarding.
- Both players need the same version of the game.

## Controls

**Camera**

| Input | Action |
|---|---|
| W A S D / arrow keys | Pan |
| Middle mouse drag | Pan |
| Right mouse drag | Rotate (sideways) and tilt (up / down) |
| Q / E | Rotate in steps |
| Z / X | Tilt up towards the horizon / down towards the ground (hold) |
| Mouse wheel | Zoom |

Zoom runs from the whole battlefield down to a soldier's eye level. The camera angle follows the zoom (steep from far
out, lower up close), and your tilt is added on top. Zoom right in and tilt up to look a soldier in the face. Up close, the
camera looks at head height and follows the ground over hills and high ground. Further out it follows the lie of the land
round the point it looks at, so panning over a wall, rock, wreck or thicket doesn't bob the view. It never goes below the
ground or inside a wall, and up close (over a soldier's shoulder) it stops in front of any wall between it and the
soldier.

During deployment, **Esc**, clicking the picked unit again, or **Put it down (Esc)** puts the picked unit down, and
**R** / **Shift+R** (gamepad: D-pad up / down, or the HUD's **Turn right** / **Turn left**) turns it 45° where it stands.

**Commanding a unit**

| Input | Action |
|---|---|
| Click a unit / Tab | Select a unit (Tab cycles through them) |
| Click the ground | Move the unit leader, then the rest of the unit |
| H | Leader holds position |
| G | Gather the rest of the unit around the leader |
| Enter | End the move |
| Backspace | Undo the move |
| 1 – 9 | Pick that weapon to fire (only the soldiers carrying it shoot), then click an enemy soldier |
| F | Pick the first weapon that can fire (again: the next one) |
| Esc | Back out: stop aiming, or deselect a unit that hasn't moved |
| N | End your turn |
| Space | Skip ahead while the AI is playing |
| R | Play again once the battle is over |

There's no single Shoot button: the HUD has one button per weapon the unit's soldiers carry, and only the soldiers
carrying the picked weapon fire (e.g. the Heavy Weapons Team's Machine Gun, or its Riflemen's Assault Rifles, not both).
Abilities (grenades, spells and so on) have buttons on the HUD when the selected unit has them.

**Gamepad** (Xbox layout; any gamepad Unity recognises works)

The left stick moves the mouse pointer and **A** clicks, so everything you can click (menus, the army builder, HUD
buttons, units and the ground) works with a gamepad. Pointer speed rises the further the stick is pushed, for fine
aiming near the centre. The other buttons are shortcuts:

| Gamepad | Action | Keyboard |
|---|---|---|
| Left stick / A | Move the pointer / click (hold A to hold the button) | Mouse |
| Right stick | Pan the camera (in menus: scroll) | W A S D |
| Right stick click (R3) | Switch the right stick between panning and turning / tilting the camera | Right mouse drag |
| LB / RB | Rotate the camera in steps | Q / E |
| LT / RT | Zoom out / in | Mouse wheel |
| Y | Select the next unit | Tab |
| X | Pick the first weapon that can fire (again: the next one) | F |
| B | Back out | Esc |
| D-pad up / down | Hold / Gather | H / G |
| D-pad right | End the move (deploying: ready; confirms ending the turn) | Enter |
| D-pad left | Undo the move | Backspace |
| Start (Menu) | End your turn (and confirm it); skip ahead while the AI plays | N / Space |
| Back (View) | Play again once the battle is over | R |

Typing (an army's name when saving) still needs the keyboard; the suggested name can be saved with A. The gamepad's
clicks are real mouse clicks, sent through Windows.

## The rules

All the game rules live in [`Docs/Rules.md`](Docs/Rules.md): movement and cohesion, terrain and cover, line of sight,
accuracy and crits, armor penetration, keywords, abilities, spells, turns and winning. Each section says whether it's
implemented.

At a glance:

- **Units, not individual soldiers.** A unit's leader moves first (normal move, or sprint for double), and everyone else
  must end within 5 m of them (10 m for units with the Swarm keyword). If the leader dies, another soldier *in the same unit* takes over.
- **Shooting is the unit's action** and ends its turn. Soldiers spread their fire across the target unit: each picks
  an enemy nobody else is aiming at if it can (the closest first), and only doubles up once every target is covered. The dead are removed when the volley ends.
- **Cover matters.** Half-cover costs the shooter 25% accuracy. A Full-cover object between shooter and target blocks the
  shot entirely.
- **Armor:** a weapon whose Penetration is 2 or more below the target's armor only does 25% of its damage (at least 1),
  so small arms can chip at a tank but only just.
- **Keywords drive the interactions**, such as Biological, Toxic, Incendiary, Deployed, Solo, Spell and Sniper Precision.
- **Temporary health** can sit on top of a soldier's health ("5/5 +3"): damage takes it first, healing doesn't restore
  it, it doesn't stack, and it lasts until used up or until the user's next turn. Abilities can give it to a soldier or a
  whole unit (no unit uses it yet).
- **Damage reduction** (a keyword effect, which an ability can give) takes a fixed amount off each hit after the
  armor/penetration test, not below 0, before a crit doubles it (the Headtakers' Combat Stimulants give 1, the Feral Kobolds' Adrenal Implant 2).

### Factions

| Faction | Race | Colour | Flag |
|---|---|---|---|
| **International Space Force of Humanity** | Humanity (Free Nations Alliance) | grey (#aaaaaa) | navy over steel grey, a silver-rimmed shield bearing Terra in orbit under the Alliance star (humanity, the Shield Bearer) |
| **Imperial Army of The Draconis Imperialis** | Dragons, Drakkin and Kobolds | imperial crimson | crimson with a gold border, black dragon wings spread around a gold crown and lozenge |
| **Most Holy Army of The Rask Divine Collective** | Rask (Alliance associate) | ochre/bronze | ochre with a brown hoist of three diamonds, a radiant halo around a gear, hammer and chisel (God the Craftsman) |
| **Sphinxian Republic** | Sphinxians (Free Nations Alliance) | psionic violet | violet with a gold hoist, a green cat's eye ringed by psionic waves |

A **faction** (Data/Factions) has a name, a colour, a flag, the units it can take and optional weapon changes. The three are
created by **Bellum Aethereum > Rebuild Unit Catalog** (`SquadBuilder.FactionNames`), which keeps any edits made to them in the
Inspector. Flags are 600 × 400 PNGs in `Textures/Flags`, named after the faction's asset (e.g. `Rask.png`); the rebuild
assigns one to any faction without a flag, and `FlagTextureImporter` keeps them at their own size. The army builder shows
each faction's flag (a square of its colour if it has none). Flags for the planned factions are ready too, for when
their assets exist: `Chrome.png` (polished chrome with teal arcs, a teal roundel bearing a white equilateral triangle) and `Hive.png` (Iron-Chitin honeycomb, six amber warrior-caste cells joined by psionic
threads to the brain caste's eye).

### Units

| Unit | Faction | Role | Made of |
|---|---|---|---|
| **Field Commander** | International Space Force of Humanity | Commander | Field Commander (Health 10, Armor 2, Pistol, Lead from the front; can take a Target Designator: Target Designation marks an enemy unit in sight at any range, +25% accuracy for friendly units firing at it until the Commander's next turn) |
| **Marshal Command Tank** | International Space Force of Humanity | Commander | Marshal Command Tank (the Sagittarius MBT's stats plus Officer: Health 20, Armor 4, Move 30; 100mm Cannon or Machine Gun, you pick each volley; Stabilizers; Frag Grenade every turn, thrown up to 50 m; Large; the Sagittarius model with antennae and a satellite dish) |
| **Master Sergeant Jakoby** | International Space Force of Humanity | Commander | Master Sergeant Jakoby (Unique; the Field Commander's stats without Lead from the front; Shotgun; two Frag Grenades as standard; wears a beret) |
| **Mortar Team** | International Space Force of Humanity | Heavy Support | ISF Mortar Specialist (Mortar Launcher, Assault Rifle) + ISF Rifleman (Assault Rifle; Anti-infantry Mortar: the Frag Grenade fired up to 50 m); Armor 2; Supply Cost 105, the formula + 50 |
| **Sagittarius MBT** | International Space Force of Humanity | Heavy Support | Sagittarius MBT (Health 20, Armor 4, 100mm Cannon or Machine Gun, you pick each volley; Stabilizers; Frag Grenade every turn, thrown up to 50 m; Large; Supply Cost 260) |
| **Olympian Mech** | International Space Force of Humanity | Heavy Support | Olympian Mech (Health 15, Armor 3, Machine Gun, Iron Claw, Stabilizers) |
| **Workhorse Transport** | International Space Force of Humanity | Transport | Workhorse Transport (a six-wheeled armored truck: Health 10, Armor 3, Move 40; Transport: carries one unit of Biological soldiers; Mechanical; Stabilizers; Machine Gun) |
| **ISF Boarding Team** | International Space Force of Humanity | Specialist | Boarding Sergeant + 4 Boarding Specialists (the ISF Rifleman's stats; Shotgun; a Combat Shield carried as standard, so Armor 3) |
| **ISF Ranger** | International Space Force of Humanity | Specialist | ISF Ranger (Armor 1, Accuracy 100%, Psionic, Sniper Rifle, Anti-Materiel Rifle or Shotgun, Sniper Precision; Chromashift Textiles: −25% to anyone aiming at it) |
| **ISF Combat Engineer** | International Space Force of Humanity | Specialist | ISF Combat Engineer (the ISF Rifleman's stats; Solo; Assault Rifle; Repair Kit: repairs a friendly Mechanical soldier within 5 m for 10) |
| **ISF Combat Medic** | International Space Force of Humanity | Specialist | ISF Combat Medic (the ISF Rifleman's stats; Solo; Assault Rifle; Medkit: heals a friendly Biological soldier within 5 m for 5) |
| **Fist of Mars** | International Space Force of Humanity | Specialist | Fist of Mars (the Sagittarius MBT's stats with Accuracy 125% and Unique: only one per army; the Sagittarius model with a red Symbol of Mars on both sides of the turret) |
| **Dragon Hierarch** | Imperial Army of The Draconis Imperialis | Commander | Dragon Hierarch (Health 15, Armor 2, Accuracy 50%, Move 30 m, Large; Dragon Claw, a 2 m melee weapon) + 2 Drakkin Honorguard (the Drakkin Footman's stats with 95% accuracy) |
| **Crown Princess X'tara** | Imperial Army of The Draconis Imperialis | Commander | Crown Princess X'tara (a white dragon with red eyes, golden armor and a braced right foreleg; the Dragon Hierarch's stats with Accuracy 100% and Unique; Imperial Igniter: the Flamethrower with 5 shots; Dragon Claw; Imperial Mandate: +1 penetration for friendly Biological soldiers within 15 m) |
| **Headtakers** | Imperial Army of The Draconis Imperialis | Heavy Support | Headtaker Sergeant + 4 Headtakers, only with Crown Princess X'tara (white Drakkin with red eyes; the Drakkin Footman's stats; Energy Spear: Damage 5, Penetration 7, +50%, 2 m, Melee; Combat Stimulants: damage reduction 1) |
| **Feral Kobolds** | Imperial Army of The Draconis Imperialis | Infantry | 1 Headtaker (with Swarm) + 9 Feral Kobolds, only with Crown Princess X'tara (albino kobolds without weapons; the Kobold Militiaman's stats with Move 25 m; Sharp Claws: Damage 2, Shots 4, Penetration 1, 2 m, Melee; Adrenal Implant: damage reduction 2) |
| **Kobold Zealot** | Imperial Army of The Draconis Imperialis | Specialist | Kobold Zealot, only with Crown Princess X'tara (an albino kobold with a bulky device on its back; the Feral Kobold's stats, no weapon; Absolution Device: Absolution, detonate it for 10 damage at penetration 7 to everyone within 10 m, and the Zealot dies; Deadman Switch, the same blast when it's killed) |
| **Rask Ultima** | Most Holy Army of The Rask Divine Collective | Commander | Rask Ultima (the Rask Rifleman's stats with Health 10 and Armor 2; Biological, Solo, Officer; Pistol) |
| **Rask Blackhand** | Most Holy Army of The Rask Divine Collective | Specialist | Rask Blackhand (the Rask Ultima's stats with Armor 1 and no Officer; Solntse Laser Rifle; a Repair Kit as standard) |
| **Rask Redhand** | Most Holy Army of The Rask Divine Collective | Specialist | Rask Redhand (the Rask Ultima's stats with Armor 1 and no Officer; Solntse Laser Rifle; a Medkit as standard) |
| **Rask Reliquary** | Most Holy Army of The Rask Divine Collective | Specialist | Rask Reliquary (a shrine on tracks: Health 10, Armor 2, Move 20; Mechanical, Large; no weapon; Sanctifying Presence: other friendly Biological soldiers within 20 m get +2 damage and +20% accuracy; Supply Cost 120, the formula + 100) |
| **Beasthunter Cavalry** | Most Holy Army of The Rask Divine Collective | Specialist | Rask Superior Rider + 2 Rask Riders on motorcycles (the Rask Rifleman's stats but Move 40 m and Cavalry: can't sprint; wrist-mounted Mag-grenade Launcher: Damage 5, Penetration 5, 20 m) |
| **Sphinxian Lady of War** | Sphinxian Republic | Commander | Sphinxian Lady of War (a lone Sphinxian in armor with a pistol: Health 5, Armor 1, Accuracy 75%, Move 10; Biological, Psionic; Gauss Pistol: Damage 1, Penetration 4, 15 m; Aura of Command: Lead from the front by another name; Psionic Guidance: a friendly unit within 25 m makes its next volley this turn with every shot hitting) |
| **Sphinxian Adept Cohort** | Sphinxian Republic | Infantry | Sphinxian Instructrix + 9 Sphinxian Adepts (Health 5, Armor 0, Accuracy 100%, Move 10; Biological, Psionic; Psionic Amplifier: Damage 5, Penetration X, 10 m, Psi Weapon: only Biological targets) |
| **Sphinxian Rifle Cohort** | Sphinxian Republic | Infantry | Sphinxian Matron + 9 Sphinxian Riflemaidens in royal purple armor (Health 5, Armor 1, Accuracy 75%, Move 10; Biological, Psionic; Gauss Rifle: Damage 2, Penetration 4, 20 m) |
| **Sphinxian Weaver** | Sphinxian Republic | Specialist | Sphinxian Weaver (a lone Sphinxian in white robes: Health 5, Armor 0, Accuracy 100%, Move 10; Biological, Psionic; Psionic Amplifier; Psionic Revitalize: a friendly Biological soldier within 25 m, herself too, restores 5 health; Psionic Shell: a friendly unit within 25 m gets +1 Armor Level until her next turn, sparkling purple) |
| **Sphinxian Distruptrix** | Sphinxian Republic | Specialist | Sphinxian Distruptrix (a lone blindfolded Sphinxian in a purple robe with glowing wrist blades: Health 5, Armor 0, Accuracy 100%, Move 10; Biological, Psionic; Psionic Amplifier; Psionic Blades: Damage 5, Shots 2, Penetration X, 2 m, Melee, Psi Weapon; Psionic Shock: aimed, 15 unmitigated damage to an enemy Biological soldier within 15 m; Psionic Disruption: 3 damage to each Biological soldier of an enemy unit within 15 m and −50% accuracy until her next turn; Psionic Warp: any unit within 15 m, friend or foe, moved to any valid spot) |
| **Rask Rifle Team** | Most Holy Army of The Rask Divine Collective | Infantry | Rask Superior + 19 Rask Riflemen (the Kobold Militiaman's stats with Armor 1 and 75% accuracy; Solntse Laser Rifles: the Rask name for the Assault Rifle, Damage 6) |
| **Intimidator Medium Robot** | Most Holy Army of The Rask Divine Collective | Heavy Support | Intimidator Medium Robot (a gorilla-like four-legged robot: Health 10, Armor 3, Accuracy 75%, Move 30; Mechanical, Robotic, Large; Stabilizers; Twin Intimidator Machine Guns: the Machine Gun with 10 shots, one on each shoulder) |
| **Stinger Heavy Robot** | Most Holy Army of The Rask Divine Collective | Heavy Support | Stinger Heavy Robot (a six-legged beetle robot: Health 25, Armor 5, Accuracy 75%, Move 30; Mechanical, Heavy, Robotic, Large; Stabilizers; Plasma Mortar: an area attack once a turn, a 2.5 m blast up to 50 m away with the Mortar Launcher's stats) |
| **Kobold Militia** | Imperial Army of The Draconis Imperialis | Infantry | Kobold Sergeant + 19 Kobold Militiamen (Health 5, Armor 0, Accuracy 50%, Move 20 m, Swarm; Fang Casters, the Draconis name for the Assault Rifle) |
| **Drakkin Exemplar** | Imperial Army of The Draconis Imperialis | Commander | Drakkin Exemplar (the Drakkin Footman's stats with double the health, Solo and Officer; Raptor Pistol and Ceremonial Blade, the Draconis Broadsword; Empowering Presence: other friendly soldiers within 15 m get +2 damage) |
| **Drakkin Skymaster Squad** | Imperial Army of The Draconis Imperialis | Specialist | Drakkin Skylord + 4 Drakkin Skymasters (the Drakkin Footman's stats with Move 40 and Jump Pack: climbing costs no movement; Twin Raptor Pistols: Damage 4, 2 shots, Penetration 1, 20 m, Pistol) |
| **Kobold Mechanist** | Imperial Army of The Draconis Imperialis | Specialist | Kobold Mechanist (the Kobold Militiaman's stats with Armor 1 and Solo; Fang Caster; a Repair Kit as standard) |
| **Kobold Heartstrike Spear Team** | Imperial Army of The Draconis Imperialis | Specialist | Kobold Sergeant + 4 Kobold Riflemen (the Kobold Militiaman's stats; anti-tank mines on rods; Heartstrike Spear: Damage 2, Penetration 6, 10 m) |
| **Tyrant Hover-tank** | Imperial Army of The Draconis Imperialis | Heavy Support | Tyrant Hover-tank (a dagger-shaped hover-tank with a Kobold pilot: Health 15, Armor 4, Accuracy 100%, Move 30; Mechanical, Unstable, Large, Hover: terrain can't reduce its movement; Tyrant Railgun: Damage 5, Penetration 7, 50 m, Manual Load) |
| **Drakkin Squad** | Imperial Army of The Draconis Imperialis | Infantry | Drakkin Sergeant + 4 Drakkin Footmen (Health 10, Armor 2; Dragon Glaive: a 20 m rifle and a 2 m Melee blade) |
| **ISF Rifle Squad** | International Space Force of Humanity | Infantry | ISF Rifleman Sergeant + 9 ISF Riflemen (Armor 2, Assault Rifles, Frag Grenades, each swappable for a Medkit or Repair Kit) |
| **Heavy Weapons Team** | International Space Force of Humanity | Heavy Support | ISF Rifleman Sergeant (Pistol) + 3 ISF Riflemen (Assault Rifles) + ISF Heavy Weapons (Machine Gun, Rocket Launcher or Flamethrower); Armor 2 |

A **unit** (Data/Units) is a leader soldier plus other soldiers; each **soldier** (Data/Soldiers) has stats, keywords,
weapons, abilities and a model. After adding them, run **Bellum Aethereum > Rebuild Unit Catalog** so the army builder lists
them (and add each unit to its faction's unit list). They're created in code
(`SquadBuilder.EnsureFieldCommander`, `EnsureIsfRifleSquad`, `EnsureHeavyWeaponsTeam`, `EnsureIsfRanger`, `EnsureIsfBoardingTeam`, `EnsureMasterSergeantJakoby`, `EnsureMarshalCommandTank`, `EnsureWorkhorseTransport`, `EnsureMortarTeam`, `EnsureSagittariusMbt`, `EnsureOlympianMech`, `EnsureDragonHierarch`,
`EnsureDrakkinSquad`, `EnsureDrakkinSkymasterSquad`, `EnsureDrakkinExemplar`, `EnsureTyrantHoverTank`, `EnsureKoboldMechanist`, `EnsureKoboldMilitia`, `EnsureRaskUltima`, `EnsureRaskRifleTeam`, `EnsureStingerHeavyRobot`, `EnsureIntimidatorMediumRobot`, `EnsureRaskBlackhand`, `EnsureRaskRedhand`, `EnsureRaskReliquary`; the dragon and Drakkin placeholder models are built from primitives the first time), keeping any Inspector edits. Every unit has a role: Commander, Infantry, Heavy Support,
Specialist or Transport. A unit can also be set to come only with a particular Commander (`onlyWithCommanders` on the
unit): the army builder hides it until one of those Commanders is in the list.

Kept as a starting kit: weapons (Assault Rifle, Pistol, SMG, Machine Gun, Flamethrower, Sniper Rifle, 100mm Cannon,
Rocket Launcher, Broadsword, Iron Claw, the new Anti-Materiel Rifle: Damage 10, Penetration X, 50 m, Deployed; and the new Mortar Launcher:
Damage 5, Penetration 3, 50 m, Deployed, Manual Load, Explosive; and the new Shotgun: Damage 10, Penetration 1, 10 m; and the new Plasma Mortar: the Mortar Launcher's stats), equipment (Combat Shield: +1 Armor, carried as standard by the ISF Boarding Team; Frag Grenade: gives the Frag Grenade ability; Medkit: gives the Medkit ability, healing a friendly Biological soldier within 5 m for 5; Repair Kit: gives the Repair Kit ability, repairing a friendly Mechanical soldier within 5 m for 10; Target Designator: gives Target Designation, marking an enemy unit in sight at any range so friendly units firing at it get +25% accuracy), with soldier types able to carry equipment as standard, abilities (Frag Grenade, Lead from the front, Divine Healing, Divine Sanctuary,
Fireball, Firestorm, Rocket Launcher, Iron Claw, Stabilizers), every keyword, and the placeholder soldier models in
Prefabs/Units.

## Working on the project

**Requirements:** Unity **6000.3.1f1** (Unity 6.3) with the Universal Render Pipeline and the Input System package. Open
the repo folder in Unity Hub.

**Layout**

```
Assets/_Project/
  Scripts/
    Rules/        the rules engine: shooting, attacks, keywords, abilities, turns, victory
    Units/        templates (units, soldiers, weapons, keywords, abilities) and runtime soldiers/units
    Terrain/      terrain objects, cover, line of sight, movement measuring
    AI/           the AI planner
    Gameplay/     player input, HUD, AI turns, audio, menus
    CameraControl/
    Core/         battlefield scale and the shared random number generator
  Data/           ScriptableObject assets: Weapons, Keywords, Abilities, Factions, Units, Soldiers
  Editor/         builders for data, maps, scenes and the Windows build
  Textures/Flags/ the faction flags
  Scenes/         MainMenu, UrbanDemo, Countryside, FortSolstice, Polar, Ship, Desert, Jungle, CubeRoom (test room)
  Tests/          EditMode and PlayMode tests
Docs/Rules.md     the rules
```

**Editor menu (Bellum Aethereum):** Build Boxed in, Build Open Season, Build Ft Solstice, Build Polar Nonsense, Build Leisure Cruise, Build Desert Surprise, Build Untamed, Build Alliance Models (the Skael and Sphinxian soldier models; the Sphinxian one is the base of the Republic's soldiers), Build Main Menu, Build Cube Room, Rebuild Unit Catalog, Build Game (Windows).
`SquadBuilder` keeps the keyword library and the unit catalog (Resources/UnitCatalog) in step with the assets in Data.

**Tests** build their units from test-made ScriptableObjects (`Tests/PlayMode/TestArmies.cs`: stand-ins for an infantry
squad, a commander, a priest and a few others, using the kept weapons, abilities and models), and place them on the maps
where the tests need armies.

**Tests:** run them in Unity's Test Runner, or from the command line:

```bash
Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults edit.xml
```

```bash
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults play.xml
```

**Windows build:** use **Bellum Aethereum > Build Game (Windows)**, or run it in batch mode:

```bash
Unity.exe -batchmode -quit -projectPath . -executeMethod Eldoria.EditorTools.GameBuilder.BuildWindows
```

The game is written to `Builds/BellumAethereum/`. Run `BellumAethereum.exe -smokeTest` to have it build an ISF army, start a battle on the
Open Season, play a few AI turns on its own and report whether everything loaded.

To test multiplayer, run two copies on one computer, starting the host first. They connect over `127.0.0.1` and the
host's map choice reaches the other game; they play three turns against each other and check that both games agree on
the battle after every order:

```bash
BellumAethereum.exe -batchmode -nographics -mpSmoke host -logFile host.log
```

```bash
BellumAethereum.exe -batchmode -nographics -mpSmoke join -logFile join.log
```

To check the Steam side on one computer (Steam running and signed in), run the Steam self-check. It starts Steam as the
test app, sends 200 orders and a 60 KB message through a Steam connection and checks they arrive in order and
unchanged, hosts a lobby, finds it in the server browser with a ping and waiting time, checks that Quick Connect would
pick it, and checks that joining your own game is refused:

```bash
BellumAethereum.exe -batchmode -nographics -steamCheck -logFile steam.log
```

A real Steam game needs two computers. To test a bad connection, start either game (or the self-check) with
`-netlag <ms>` and `-netloss <percent>`: Steam's networking then delays everything that game sends by that much and
drops that share of its packets, e.g. `BellumAethereum.exe -netlag 150 -netloss 5`. The orders still arrive, late,
and both games should stay in step.

## Status

Four factions are playable (the ISF, the Draconis
Imperialis, the Rask and the Sphinxian Republic). **In progress: the Sphinxian Republic**: frail soldiers carrying powerful
weapons, who manipulate the flow of battle with psionic abilities. So far it has the Sphinxian Lady of War (its Commander),
the Sphinxian Adept Cohort, the Sphinxian Rifle Cohort, the Sphinxian Weaver and the Sphinxian Distruptrix. Every faction now has a dedicated anti-tank unit (the ISF's Rocket Launcher and tanks, the Draconis' Kobold Heartstrike
Spear Team, the Rask's Beasthunter Cavalry). **Planned: the fourth faction, The Chrome Techno-democracy** (on hold: its models are too complex for placeholder
models, so it waits until an artist is contracted). Every Chrome unit is
unique and purpose built, with no shared soldier template; they share a common look of smooth lines and insectoid shapes,
and like the game's other machines they lean towards high Armor over large Health pools. **Planned after that: the
Hive** (also on hold until an artist is contracted), the Chrome's inverse: light Armor and large Health pools, relying on their hivemind and insectoid
adaptations (Iron-Chitin armor rather than carbon-ceramic) instead of technology, with a commanding brain caste and a
warrior caste in the combat roles.

**Art (planned):** today's soldiers are placeholder models built from primitives, with their weapons and gear modelled
into each soldier. In the full build, soldiers will be **animated models**, and their **equipment will be separate
models attached at equip points** (so a weapon or kit swap in the army builder changes what the soldier visibly carries).

**Animated models (ready to drop in):** the game is ready for animated soldiers with three looping animations,
**Standing**, **Moving** and **Shooting**. Every soldier has a `SoldierAnimation` component that does nothing for today's
placeholder models (they have no Animator) and drives an animated model's Animator when there is one:

- **Moving** plays while the soldier walks or sprints along a move (sprinting plays it faster, through `MoveSpeed`).
- **Shooting** plays for 1.5 s whenever the soldier fires in a volley or uses an attack ability (a weapon attack or a
  blast), and the soldier turns to face their target. Only the soldiers who actually fired play it.
- **Standing** plays otherwise. Moving wins over Shooting.
- Animation is presentation only: the rules, the AI and multiplayer never read it, and root motion is turned off (the
  game moves soldiers itself). Off-screen models stop updating their bones, to stay cheap on low-end PCs.

**Animation events:** a clip can call `Footstep` (a foot lands, on the Moving loop), `ShotFired` (the muzzle flash
frame, on the Shooting loop) or `AnimEvent(string)` (anything else). They are passed on as C# events, per soldier
(`soldier.Animation.Footstep`, `.ShotFired`, `.AnimationEvent`) and for every soldier (`SoldierAnimation.AnyAnimationEvent`,
`AnyPoseChanged`), ready for footstep sounds, muzzle flashes and so on.

**Swapping a model in** (menu **Bellum Aethereum > Animation**):

1. `Assets/_Project/Animation/SoldierBase.controller` (made by Rebuild Unit Catalog, or **Create Soldier Base
   Controller**) has the three states, the parameters the game sets (`Moving`, `Shooting`, `MoveSpeed`, `Shoot`
   trigger) and placeholder clips that already carry the events (Footstep twice a Moving loop, ShotFired at the start
   of a Shooting loop).
2. Put the model (FBX) in `Assets/_Project/Models/Soldiers`. Clips named for a pose (Stand/Idle, Move/Walk/Run,
   Shoot/Fire) are set to loop and given the default events on import, unless the artist already added events.
3. Select the model and use **Create Override Controller**: an Animator Override Controller of SoldierBase using the
   model's clips, saved next to it.
4. Select the soldier prefab (`Assets/_Project/Prefabs/Units`) and the model together and use **Replace Soldier
   Model**: the placeholder `Model` child becomes the animated model, with its Animator. The prefab's root (Soldier,
   collider, size) stays, so nothing about the unit's rules changes. A soldier template can also name an Animator
   Controller, used if the model's Animator has none.
5. **Check Soldier Models** lists which soldiers are animated and anything an animated one is missing.

Once a prefab has an Animator, Rebuild Unit Catalog no longer rebuilds it as a placeholder.

**Art direction (first priority):** the visual style starts with **reference art** for the **ISF Rifleman**, the
**Drakkin Footman** and the **Rask Rifleman**, plus the **game logo** and the **studio logo**. All of it is made by a
**freelance artist**: no art for the game may be AI generated. Once each faction's most basic unit and its equipment are
firmly established, the rest of the faction is fleshed out in the same design language by artists on longer contracts
(long-term contractors or hired staff).

## Audience and business model

Bellum Aethereum is aimed at players aged 16 to 40, mostly male, who play strategy games competitively. The pitch to them:
*"With this game you can play more matches of our strategy game in a night than you could play physically in a year."*

There are three planned revenue streams:

1. **New commanders and factions.** Commanders bring exclusive units, and new factions are released periodically to
   refresh the competitive environment.
   *Demonstration:* **Crown Princess X'tara** and the units only she can bring (the **Headtakers**, the **Feral
   Kobolds** and the **Kobold Zealot**) show what such a paid extra would look like: a new Commander plus units exclusive
   to her, built on the army builder's "only with this Commander" setting.
2. **Cosmetic items**, so players can customize their army to their liking.
3. **Seasonal battle passes** containing customization items.
