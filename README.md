# Starship Craft

Build a spaceship out of blocks, Minecraft-style, then fly the thing you built.
Your design **is** the physics: mass, centre of mass, where you bolted the
engines and turning jets all decide how the ship handles. Outside the shipyard
is a six-world star system you can dive into (or crash into), asteroid fields,
a carrier to launch from, and NPC ships on both sides.

Two ways to play, and the first one you can share:

- **Free Flight** — an endless scored sandbox. Six planets you can land on, get out
  and walk: thirty jobs, garages, banks to rob, and the law. Bring enough gun and
  most of what you see comes down.
  **In the browser, up to four friends can fly it together**: choose *Play with
  friends*, then *Host a game*, and send them the six-character code or the link. Ships,
  hostiles, shots and wreckage are shared on every world, and so are fleet battles, guild
  contracts, and jobs that are about finding, mending or clearing raiders: help and you
  are paid too. Couriers, fares, races, chases and the story stay your own.
  The browsers connect straight to each other, so friends can see each other's internet address (share codes only with people you know), a free
  public matchmaker ([PeerJS](https://peerjs.com)) introduces them, the game
  ends for everyone when the host leaves, and a few strict networks won't connect.
- **Story Mode — The Resonant War** — a 42-mission single-player campaign in
  six acts (about 22 hours), with a cast you can talk to and choices that
  change how later missions play. Full script: [`docs/STORY.md`](docs/STORY.md).

Everything is generated at runtime from code: no prefabs, models, textures or
audio files (the only assets are a handful of small shaders and the
template materials that keep them in builds). Unity **2020.3.16f1**,
built-in render pipeline.

**[Play it in your browser](https://rueyday.github.io/StarshipCraft/)** — nothing to install.

![Titanhold and its ring](docs/media/titanhold-rings.jpg)

| | |
|---|---|
| ![Dogfight over Korrath](docs/media/dogfight.jpg) | ![Ninth Foundry, Titanhold](docs/media/titanhold-city.jpg) |
| ![Vessa](docs/media/vessa-city.jpg) | ![Lumen Vash](docs/media/lumen-vash.jpg) |
| ![The shipyard](docs/media/shipyard.jpg) | ![A home-made carrier meets a cruiser](docs/media/capital-ship.jpg) |
| ![On foot on Korrath](docs/media/on-foot.jpg) | ![A canyon race](docs/media/river-run.jpg) |

---

## Contents

1. [Quick start](#1-quick-start)
2. [How to play](#2-how-to-play)
3. [Game modes](#3-game-modes)
4. [The world](#4-the-world)
5. [Settings](#5-settings)
6. [Look and sound](#6-look-and-sound)
7. [Code layout](#7-code-layout)
8. [Building and shipping](#8-building-and-shipping) — **what you need to provide**
9. [Project notes](#9-project-notes)

---

## 1. Quick start

1. Open the project in Unity **2020.3.16f1**.
2. Open `Assets/Scenes/Main.unity` (one empty object called **GameManager**
   with the `GameManager` script on it; any empty scene with that object works).
3. Press **Play**.

---

## 2. How to play

**Menu → Free Flight / Story → Shipyard → Fly → Stranded → Rebuild → Fly …**

**Esc** (or the MENU button) opens the pause menu in the shipyard and in
flight, and from there you can reach every other screen: shipyard, story
mission select, Free Flight, settings, main menu. In menus Esc goes back.

The hard rule: **you never die.** Your Core is indestructible. When the last
engine is shot off you're *stranded*: guns and jets still answer, so you can
keep fighting from the hulk, or press **R** to respawn through the shipyard.
Score and clock carry across respawns and only reset on a new run.

### The shipyard

In a hurry? **SHIPS** has thirteen ready-made designs, four of them free from the start's
parts alone. Fly one as it is or use it as a starting point. **MY SHIPS** on the same
screen keeps up to 24 of your own by name: save, load, rename, update, delete, copy a
ship's code or add one from a code. They travel with your save code. **UPGRADES** has the
basic shield and the core. The website's ship gallery draws any ship code you paste into it.

| Input | Action |
|---|---|
| Mouse aim | A ghost shows the block, its shape and which way it will face |
| LMB, drag | Place one, or drag for a whole row or plate (the wheel makes it thicker) |
| RMB, drag | Take blocks away (anything cut off from the Core comes off too); the credits come back |
| 1 … 9 | The bar along the bottom: whatever you last put in each slot |
| E | **All parts**: every part, material and shape, with pictures, and the bench |
| R / T | Turn the shape / tip it over |
| Q or middle click | Pick up the block you point at |
| B | Build, remove, **paint** (change the material), **swap** (change the block) |
| M | Mirror: build both wings at once |
| Z / Y | Undo / redo |
| Tab | Next mark of a part: Mk I → II → III |
| G | **Balance and heading** |
| WASD or drag the sky, scroll | Look round the ship, zoom. F looks at one block, 0 shows the whole ship |
| C / V | Copy your design as a **ship code** / paste one in. Designs also save themselves |
| H | All of this, on screen |
| Enter | Launch (needs an engine and landing gear) |

All of these keys can be changed in Settings.

**Shapes.** Hull and armour come in 21 shapes: blocks, slabs, panels, wedges, long slopes,
sharp blades, corners, spikes, curves, tubes, cones, noses, domes, poles, arches and fins. Each
turns any way round, weighs what it fills, and is what you crash with.

**Materials and the bench.** A hull block can be the yard's alloy or any of 63 other
materials: metals, stone, wood, glass, ice, crystal, lamps, paints, and a few you have to
fight for. They differ in weight, in how many hits they take, and in looks. Nine are yours
from the start. The rest are made at the bench from 25 raw materials, which you find by
playing: break asteroids, blast the ground, cut plants, wreck buildings, shoot down raiders,
bring down a giant, or look for the glittering deposits on every world (fly at them with
guns, or walk up and press **E**). You make a material **once**; after that it is yours for
good, and repairs stay free. The pause menu's **MATERIALS** page shows what you carry and
where the rest is found.

**Balance and heading.** The engineering panel says whether the ship flies straight. If it
doesn't, **G** shows why: the weight, the line the engines push along, and the way the
nose points. *Line up the nose* turns the ship's heading onto the engines' line (up to 30°);
*shift the weight* moves the centre of mass instead, never outside the hull. Or do it by
hand: set the heading, slide the weight, tilt any engine up to 20° each way. Guns and
engines swing round to the heading you choose.

**Landing gear.** Every ship needs at least one set, and every mark of it is free. On a
planet, **U** brings it down: it holds the ship up against the planet's pull, and near the
ground it slows you, levels you and sets you on your feet. Folded, you fall as before but
fly about 40% faster; turbo folds it for you. Heavy ships and heavy worlds want more of them.
Older ships and codes are given a set when they load.

**Capital ships.** A design can have up to 1,200 blocks and reach 30 cells from its core.
**Turrets** aim and fire by themselves, **hangars** send out fighters of your own, and
**drives** push like a bank of thrusters
(at most 16 turrets and 4 hangars a ship). When a big ship is parked you can walk about on it.
GREYLAG, LONGHALL and MAULSTONE on the SHIPS page show what is possible.

**Blocks.** Every part comes in Mk I, II and III. Mk III isn't just a stat bump;
each unlocks an active ability.

| Block | Mk I | Mk II | Mk III |
|---|---|---|---|
| **Core** | Indestructible heart, always at the origin. Mass 2.0 | Basic shield back 1.4× as fast. **Dome** while anchored: 16 m, 6 hits | 2× as fast. Dome 28 m, 12 hits |
| **Hull** | Structure. Mass 1.0, 1 hit | Lighter alloy. Mass 0.8, 2 hits | Lattice alloy. Mass 0.7, **3 hits** |
| **Thruster** | Pushes *from where it's mounted*, and can be tilted. Mass 1.4 | 1.8× thrust. Mass 1.8 | 2.8× thrust. Mass 2.3 · **BLINK (C)**: jump 70 m forward |
| **RCS** (turning jets) | Authority scales with count and lever arm. Mass 0.8 | 1.9×. Mass 1.0 · **SIDESTEP (A or D twice)**: a quick burst to one side | 3.0×. Mass 1.3 · **FLIP (Z)**: snap 180° keeping your velocity |
| **Gun** | More guns, faster combined fire. Mass 1.1 | Twin barrels, ~1.7× rate. Mass 1.4 | 2.3× rate. Mass 1.8 · **CHARGE (hold RMB/V)**: one bolt worth 3 hits |
| **Armor** | Soaks **3 hits**. Mass 2.2 | Soaks **5**. Mass 3.0 | Soaks **8**. Mass 3.8 · **detonates when it breaks**, hitting whoever broke it |
| **Cannon** | Slow heavy mount: a bolt worth **2 hits** every 1.8 s, alongside your guns. Mass 2.4 | **3 hits**, 1.5 s. Mass 2.9 | **4 hits**, 1.2 s. Mass 3.4 |
| **Shield** | A bubble that soaks **3 hits** before the hull does, recharging when left alone. Mass 1.6 | **5 hits**. Mass 2.0 | **8 hits**. Mass 2.4 |
| **Missiles** | One homing missile every 9 s, worth **4 hits**. Mass 1.8 | Every 7.5 s, **6 hits**. Mass 2.2 | Every 6 s, **8 hits**. Mass 2.6 |
| **Reactor** | +15 s turbo pool and **+12 % thrust** for every engine aboard. Mass 2.0 | +30 s, **+25 %**. Mass 2.6 | +50 s, **+40 %**. Mass 3.2 |
| **Laser** | A cutting beam: 170 m, 3 s to a charge | 230 m, 4.5 s | 300 m, 6 s |
| **Web** | A net every 6 s | 5 s | 4 s |
| **Tether** | A hook on a rope: 130 m, holds a catch 8 s | 180 m, 12 s | 240 m, 16 s |
| **Pulse** | A shove out to 60 m, every 9 s | 85 m, 7.5 s | 110 m, 6 s |
| **Sun shield** | Mirrors against the sun's heat: holds to **2.3 km** above it. Mass 1.6 | **1 km**. Mass 1.8 | **90 m**. Mass 2.0. The best mark aboard counts; they don't add up |
| **Landing gear** | Holds the ship up on a planet. Mass 0.5 | More than twice the lift. Mass 0.7 | Seven times. Mass 0.9 |
| **Turret** | Aims and fires by itself, all round, out to 140 m. Mass 2.2 | 185 m, faster. Mass 2.8 | 230 m, each bolt worth **2 hits**. Mass 3.4 |
| **Hangar** | **One fighter** that flies out when raiders come near, and is replaced if it is lost. Mass 6 | **Two**. Mass 7 | **Three**. Mass 8 |
| **Drive** | The push of **8 thrusters**, slow to build up. Mass 10 | **14**. Mass 12 | **22**. Mass 14 |

**Basic shield.** Every ship has one, with no block to place. It soaks 2 hits, comes
back when nobody has hit you for a while, and upgrades in the shipyard or at a garage
to 3, 4 and 6 hits (120, 320 and 700 cr). The Shield *block* is the serious version and
works on top of it.

**The core.** Mk II (level 4, 400 cr) and Mk III (level 9, 1,100 cr) are bought once, on the
UPGRADES page, and fitted to every ship you fly, so ship codes don't carry them. Anchor (G)
raises the dome: hostile bolts and missiles stop at its edge, for anyone sheltering inside
too. It refills after 5 s without being hit.

**Progression.** You have one pilot profile across every mode: XP and credits
come from kills, mining and mission clears, and your **level** decides what
the shipyard will sell. Placing a part spends credits; removing it refunds
them; repairs after being stranded are free, so you can never be priced out
of flying. Mk I hull, engine, jets and gun cost nothing.

| Part | Mk I | Mk II | Mk III |
|---|---|---|---|
| Hull | free · Lv 1 | 40 cr · Lv 3 | 120 cr · Lv 7 |
| Thruster | free · Lv 1 | 60 cr · Lv 2 | 180 cr · Lv 6 |
| RCS | free · Lv 1 | 50 cr · Lv 3 | 150 cr · Lv 6 |
| Gun | free · Lv 1 | 70 cr · Lv 2 | 200 cr · Lv 7 |
| Armor | 20 cr · Lv 1 | 90 cr · Lv 4 | 240 cr · Lv 8 |
| Cannon | 150 cr · Lv 4 | 300 cr · Lv 8 | 500 cr · Lv 11 |
| Shield | 200 cr · Lv 5 | 380 cr · Lv 9 | 600 cr · Lv 12 |
| Reactor | 160 cr · Lv 5 | 320 cr · Lv 9 | 520 cr · Lv 12 |
| Missiles | 120 cr · Lv 3 | 260 cr · Lv 7 | 450 cr · Lv 10 |
| Web | 90 cr · Lv 2 | 220 cr · Lv 6 | 400 cr · Lv 10 |
| Tether | 90 cr · Lv 3 | 220 cr · Lv 7 | 400 cr · Lv 10 |
| Laser | 140 cr · Lv 4 | 300 cr · Lv 8 | 520 cr · Lv 11 |
| Pulse | 120 cr · Lv 5 | 280 cr · Lv 9 | 480 cr · Lv 12 |
| Sun shield | 180 cr · Lv 6 | 360 cr · Lv 9 | 560 cr · Lv 12 |
| Landing gear | free · Lv 1 | free · Lv 3 | free · Lv 7 |
| Turret | 160 cr · Lv 5 | 320 cr · Lv 8 | 540 cr · Lv 11 |
| Drive | 220 cr · Lv 5 | 480 cr · Lv 7 | 850 cr · Lv 10 |
| Hangar | 400 cr · Lv 6 | 750 cr · Lv 9 | 1,200 cr · Lv 12 |

In Story Mode a second gate stacks on top: Mk III is a plot unlock (mission
III-5), whatever your level. Every ship has a **power** rating (the sum of
its parts); mission cards quote a recommended power and the shipyard shows
yours against it. It's a warning, not a wall. The sky scales too: enemies fly
Mk I hardware in Acts I–II, Mk II with shields and missiles in III–IV, and Mk III
with cannons and reactors in V–VI; in Free Flight their tier follows your level
(and the skill slider can only raise it). **RESET PROFILE** in Settings wipes
XP and credits.

Upgrading from an older save: a design that carries parts above your level is
clamped to what you've unlocked the first time the game runs, and the original
is kept as a ship code under the PlayerPrefs key `ship_backup`. Paste it back
with **V** once the parts are yours.

### Flight

| Input | Action |
|---|---|
| W / S | Throttle forward / reverse (reverse at half power) |
| Mouse, or A / D | Pitch and yaw |
| Q / E | Roll |
| Shift / X | Boost / brake |
| T (hold) | **Turbo**: about 1,600 km/h under a sky, 2.7 AU a minute between worlds. Drains the engine heat bar (Mk I ≈ 4 s per engine, Mk II ≈ 10 s, Mk III ≈ 20 s); guns are offline until 1 s after you drop out |
| G | **Anchor**: freeze dead still against everything; guns still fire |
| F | **Armor mode**: your nearest plating soaks every hit until it's gone |
| Space / LMB | Fire |
| **K** | **Auto-aim** on or off: guns swing onto the hostile nearest your nose and lead it for you |
| **R** / middle mouse | Launch a missile at whatever is locked (R respawns you instead while stranded) |
| **B** | **Flares**: fool every missile after you. You carry 3 and get one back every 9 s |
| RMB / V (hold) | Charged shot (Gun Mk III) |
| A or D twice, quickly | **Sidestep** (RCS Mk II): a burst of 130 km/h to that side, every 3.5 s. Slips a missile 40 to 70 m off |
| C · Z | Blink (Thruster Mk III) · Flip (RCS Mk III) |
| E | Refit at the carrier (land on the lit pad under 20 km/h first) |
| **Tab** | **Hail** the nearest story character, post or wingman: they talk, you listen |
| **Y / N** | Answer when the channel asks you something. Silence counts as N |
| **1 · 2 · 3 · 4** | **Laser · web · tether · pulse**, if you fitted them (see below) |
| P | Chase / rear / free spectator camera |
| **Esc** | Pause menu: resume, shipyard, story, settings, main menu |
| M (or click the radar) | Map. In space, the 3D system: drag to orbit, scroll to zoom. On a planet, a full chart down to the streets: drag, scroll, click to drop a waypoint |
| **U** | **Landing gear** down or up: it holds you up against a planet's pull |
| **L** | On a planet, low and slow: land and step out |
| J | Leave a race |
| H | Controls overlay |
| R | Respawn via the shipyard (only while stranded) |

### On foot

| Input | Action |
|---|---|
| WASD, mouse | Walk and look; **Shift** runs |
| Space | Jump; hold for the **jetpack** (a few seconds of fuel, refills on the ground) |
| F | Get on or off your speeder |
| E | Talk, take a job, rob the bank, board your ship |
| LMB | Stunner |
| R | Call your ship to you |
| J | Drop the job you're on |

**Salvage.** Destroyed hostiles leave amber pods behind. Fly through one and
it bolts a lost block of your design back on, an engine first if you have
none, so a stranded hulk can be rescued by a kill (yours or a wingman's)
without going back to the yard. With the hull whole, a pod pays a few credits
instead. Pods drift toward you when you're close and show amber on the radar.

**Streaks.** Kills you had a hand in, chained within ten seconds, multiply
your score (x2 up to x5) and tip a few credits; the bar under the contacts
panel shows how long you have to extend the chain. Being stranded ends it.

The **radar** (bottom right) points your nose up: enemies red, allies green,
rocks grey, a rim blip means out of range in that direction. The nav readout
names your nearest destination. A red diamond marks where a bolt fired now
would meet the nearest hostile; aim at the diamond, not the ship.

**Missiles come both ways.** From Act III (or level 4) some hostiles carry them. The
HUD tells you when one is locking on, then flashes red with the distance and beeps faster
as it closes. Drop flares, or turn hard across its path when it's about 100 m out: it is
faster than you but can't turn as tightly. Turning early, or slowly, doesn't work.

**Breaking things.** On a planet, buildings, bridges, trees, rocks and the ground itself
can be destroyed, given enough gun:

| Weapon | Brings down |
|---|---|
| Gun Mk I–II | Trees, crates, street furniture |
| Gun Mk III, Cannon Mk I, Missile Mk I | Houses and small buildings |
| Cannon or Missile Mk II | Big buildings, railway pylons |
| Cannon or Missile Mk III, charged shot | Towers and landmarks. Leaves craters |

**Ship tools** are blocks like any other, and they are made to be mixed:

| Tool | On its own | With the others |
|---|---|---|
| **Laser** (hold 1) | A beam that cuts through whatever you keep it on, buildings too with a better mark | Sets a webbed ship alight |
| **Web** (2) | Snares a ship, or hangs in the air as a trap | Two webbed ships are hauled into each other; a missile that meets a web is a dud |
| **Tether** (3) | Hooks a rock, a ship or a building: tow it, swing from it, pull it down | Press 3 again to let go, and what you carried is thrown |
| **Pulse** (4) | Shoves everything near you away | Turns bolts and missiles back on whoever fired them |

**Phones** get touch controls automatically: left thumb steers, right rail is
the throttle, plus FIRE / TRB / ANC / ARM / MAP / BLNK / FLIP / CHG / AIM / MSL / FLR / SIDE / LEGS and ship-tool buttons, and
on-screen HAIL and Y/N. The map, garages and walking have their own. Hold the phone sideways.

---

## 3. Game modes

### Free Flight

Endless sandbox. Asteroids split when shot (Large 100 → 2 Medium 50 → 2 Small
25 points). Hostile ships hunt you (500 points; one in five is an armored
gunship worth 900). Kills and mining pay XP and credits toward your profile,
and the hostiles' hardware tier rises with your level.

**The other pilots.** Hostile fighters fly attack runs rather than parking in
front of you: they lead their shots, slash past and come back around when
they get too close, jink when you hit them, and Mk III hulls flip and blink.
Capital hulls hold range and keep their battery on you. Allies hunt hostiles
and fly formation when it's quiet; hail one with **Tab** to order it to
*engage at will* or *form on me*. Every NPC ship is built from the same
blocks and obeys the same physics: shoot their engines off. The skill slider
in Settings controls how sharply they turn and how well they aim, and past
1.3 they fly Mk II hardware.

**Fleet battles.** Some way into a sortie a Legion warship turns up with a friendly
one holding her off. Fly out, silence her turrets, destroy the shield generators,
then the reactor under its armoured lids, and she breaks in three. Fly beside the
friendly ship and she mends you. Each win brings something bigger: frigate, cruiser,
battleship. Friends in the same game share one battle.

**Giants.** Two worlds have something enormous walking about. On **Titanhold** it is
the *Indemnity*, a six-legged siege walker 130 m high: break three glowing knees,
then its heat vents, then the furnace. Under **Vessa**'s snow it is the *Hollow
Tide*, an ice wyrm a quarter of a kilometre long: burst three glowing glands so it
can't dive, then fire down its throat. A closing ring always marks where a blow will
land. They leave you alone until you come close, pay well, and are back after a
quarter of an hour. Only when you fly alone, not with friends.

**Guild contracts.** The shipyard carries a board of three generated jobs:
bounties, salvage runs, courier drops to a ground station on a named world,
patrols, hauler escorts, and from level 6 **hunts** for a Foundry capital
hull. Take one, launch, and it runs like a story mission (objective card,
waypoint, comms) and pays XP, credits and a bonus on completion; finishing or
abandoning rolls a new job into the slot.

**On the ground.** Set down anywhere level with **L** and get out.

- **Jobs**: five on each world, marked by an amber light: deliveries, passengers,
  races through the canyons, things to find or mend, thieves to run down, raiders
  to chase off. The first time pays in full, repeats a quarter, and finishing a
  world pays a bonus.
- **Races**: one course a world, marked in pink on the radar and the map near the capital.
  Fly through the ring to line up against four rivals. Bronze, silver and gold go by the
  clock, not by place; turbo is off until you finish.
- **Garages** mend your ship for free and sell upgrades for the speeder and jetpack.
- **Banks**: stand by the vault while it's cut open, then lose the law. Get far
  enough away for long enough and the money is yours; get caught and it isn't.
- Emberfall and Umbra Vash have nobody left. Old memory posts give the jobs there,
  and droids still guard the vaults.

**Saving.** Progress saves by itself, in the browser too. Leave a mission half way
and its row in the mission list goes on from the step you had reached; RESTART
beside it starts over. Settings has a save code
you can copy to move a pilot to another browser or computer.

### Story Mode — The Resonant War

Six acts, 42 missions, with act-by-act mission select and progress saved
between sessions. The complete script, cast, every line and every choice is
in [`docs/STORY.md`](docs/STORY.md). The short version: the **Vel** is a
resonance in the crust of a few worlds that answers to *shapes*, so your
blueprint is the ritual object; the **Concord** is losing a war to the
**Dominion**'s vat-grown pilots; and somebody has built an Instrument that
kills a world's voice for good.

- **It teaches the whole game.** Missions walk you through the map, jump gates, getting
  out, the speeder, jetpack, garages, a bank, flares, and what a cannon does to a jammer
  mast, a railway or the Instrument itself. Any of those steps can be skipped.
- Missions use eleven objective kinds (travel, kill, survive, escort, land,
  scan, defend, mine, retrieve, demolish, and one-off deeds) with an objective card, waypoint, radar marker
  and colour-coded comms. Scripted missions own their sky. Being stranded
  never fails a mission.
- **The cast is in the world.** Mab is on the deck, Bode and Vyrn on the
  *Ardent*, Ash at an array in Korrath's clouds, Orrin on his floor on Lumen
  Vash, and from Act V Nine flies a Legion hull on your wing. Fly close and
  **Tab** to hail them. They also volunteer lines when you lose a block, get
  stranded, enter a world, or sit too still on a dead one.
- **Six choices with teeth.** At hinges in the script, **Y / N** answers the
  channel. Each choice changes how a later mission plays (extra pilots on
  your wing, a lighter pursuit, fewer anchors to cut), and the last one picks
  one of two endings, named on the story menu once you're done.
- **Capital ships.** The Foundry battery (III-7) is a forty-block hull made of
  subsystems you can shoot off: engines to pin it, shield projectors to open it,
  guns and cannons to silence it. III-7, V-7 and VI-5 also stage a full-size
  warship: shield generators first, then the reactor. The *Ardent* herself (VI-3)
  is shot to a standstill, then boarded and walked from the bay to the bridge.
  The battery and the *Ardent* each carry a bounty on top of the mission pay.
  From Act II the Foundry's raiders fly identical Legion batch hulls.
- **Boarding.** The *Ardent* (VI-3) is a full-size warship: stop her, dock in
  her bay and walk to the bridge, past an engine room, crew cabins and a long
  hall, with a stunner against guards who mean it. Your ship waits in the bay
  the whole time, so you can always turn round and leave.

---

## 4. The world

### The physics model

The ship is one Rigidbody assembled from your blocks:

- **Mass and centre of mass** are the mass-weighted sum of every block.
- **Convex hull collider**: the combined block mesh is cooked into a convex
  hull (dynamic colliders in PhysX must be convex). Block-level detail still
  matters for damage.
- **Propulsion points**: each Thruster pushes at its own mounted position.
  Both engines on the left and the ship genuinely yaws right under throttle.
- **Steering points**: RCS blocks make torque, scaling with lever arm from the
  centre of mass, so a heavy ship needs more, better-placed pods.
- **Per-block damage**: bullets and impacts hit the nearest block; blocks
  scorch, leak sparks, then break; anything disconnected from the Core snaps
  off as debris. Lose thrusters and you slow; lose RCS and you wallow.

### The star system

No map select, no loading screens; everywhere is just coordinates. Space is
pure zero-g. Gravity uses the **cloud-layer model**:
constant below each world's cloud deck, fading to zero inside it, nothing
above. Planets are globes you fly **into**: touch the clouds and the descent
is flown for you, nose down through re-entry fire and cloud with the camera
swinging alongside your ship, until you break out under the deck diving at that
world's largest city. Climb back above ~650 m to leave.

**Jump gates** save the long hauls. A violet ring hangs outside every world,
beside every capital city and off the carrier's bow. Fly through one, pick any
world (orbit or surface) or the carrier, and you come out of the gate there.

Each surface is rolling terrain that **loops**: fly straight and you arrive
back where you started, 20–44 km per lap, with no edge or seam to find, and the
ground curves away at the horizon. Canyons, mesas and mountain ranges cross it,
with stone arches big enough to fly through. Four worlds are lived in, with a
capital and its districts, dozens of towns and villages, roads, a railway, traffic and people
in the streets. Each world is cut into named regions with their own country, plants,
animals and sites to find, and each builds in its own style. Emberfall
and Umbra Vash, silenced in the story, have the ruins. Towns show on the radar
and the map (**M**). Buildings are solid.

Distances between worlds read in **AU**; ranges under a sky, in metres. Hold
**T** for the long hauls.

**The sun** is a real place, 3.1 AU out on the side the light comes from, with a gate
of its own. From 5.2 km above it you are falling: it pulls harder the lower you
go, and the panel shows the height below which *your* engines can't climb out (turbo
still can, while the pool lasts). From 4.3 km it burns. Without a **sun shield** block a hull goes up in
seconds, outermost blocks first, and the ordinary shields do nothing. Touch it and
the ship is gone: you are back in the shipyard with your design, credits and score.
People live down there. **Parasol**, 1.7 km up, stands in the shade of one enormous
mirror, where there is neither heat nor pull. Dock (**E**) and they mend your hull; hail
them (**Tab**) for a word; the first visit pays.

| Place | Lap | Inside |
|---|---|---|
| **The Carrier** (origin, your spawn) | — | Landable deck with a lit refit pad: settle under 20 km/h and press **E** |
| **Korrath** | 32 km | Cloud banks and lightning; oceans, a tilted belt of ~70 rocks in space |
| **Vessa** | 20 km | Snow storm over frozen lakes |
| **Titanhold** | 44 km | Giant dust storm. Its four-band golden ring in space is lethal: inside it you lose a block about twice a second |
| **Emberfall** | 24 km | Ash-and-ember storm over lava pools |
| **Lumen Vash** | 26 km | The aurora. Its cloud band **inverts**: the upper half throws you up |
| **Umbra Vash** | 30 km | The Quiet: nearly twice the gravity and **no weather at all**. The absence is the point |
| **Shatter Field · The Spindle · The Graveyard** | — | Destructible asteroid clusters between the worlds, each round its own landmark: a planetoid split open on its iron heart, a 700 m needle of ice and stone, and a dreadnought broken in three with its distress beacon still blinking. |

Land under about 50 km/h for dust, not damage. Gentle bumps under 20 km/h with rocks
bounce harmlessly; a real ram smashes a block off.

---

## 5. Settings

**Settings** on the main menu, with Easy / Normal / Hard presets:

| Slider | Range | Controls |
|---|---|---|
| Asteroids | 0–30 | Rocks kept alive around you |
| Asteroid speed | 1–20 | Drift speed |
| Enemy ships / Allied ships | 0–8 / 0–4 | NPCs kept alive |
| NPC speed / skill | 0.5–2 | Turn rate, throttle, aggression; forces Mk II hardware past 1.3 and Mk III past 1.8 |
| Auto-aim | on / off | The same switch as **K** in flight |
| Mouse sensitivity | 0.2–1.5 | Plus an Invert Y toggle |
| **Keys** | | Every key can be changed, with a spare for each. If another action has the key you pick, the two swap |
| Sound | 0–1 | Guns, engines, clicks. Remembered |
| Music | 0–1 | The score; all the way down turns it off. Remembered |

---

## 6. Look and sound

All procedural, baked at startup: ten albedo + normal texture sets (panel
grids, chamfered plate, louvres, circuit traces, hazard chevrons, brushed
metal, weave, a reactor face) over meshes with UVs and tangents; distinct
block silhouettes identical in the shipyard and in flight; greebles that line
up across stacked blocks; faction-tinted emissive materials (player cyan,
ally green, enemy red); engine plumes and RCS puffs that track input; muzzle
flashes, bolt trails, impact sparks, explosions with debris; a Milky Way with
dust lanes and star clouds, 5,200 stars, other galaxies, nebulae, the odd comet;
a boiling sun with prominences and a corona; rotating globes with drifting cloud decks and night-
side city lights (Umbra Vash alone stays black); a carrier that reads as a
capital ship; per-world weather and ground dressing; damage scorch, sparks
and smoke; title cards, camera shake, FOV kick; hit confirmation, damage
direction and lead reticle on the crosshair.

The HUD and menus share one procedural skin (`HudSkin.cs`): rounded,
bordered panels with two-tone stat rows, styled buttons and sliders, a ring
crosshair, a radar, rounded turbo and ability bars, a vignette that
flushes red when you're hit, and speed streaks past the camera under turbo.

Music is composed and played by code (`Score.cs`, `Music.cs`): each world has its own
key and instruments, drums join when raiders close in, brass for a flagship. It rests
between passes and comes back with other notes. Umbra Vash has none until someone
shoots, on purpose. All of it is original: no samples, no recordings, no borrowed tunes.

Forty effects are drawn the same way (`Sounds.cs`, played by `SFX.cs`): guns,
cannons, missiles, shields, collapsing buildings, footsteps, alarms, an engine that
roars under turbo, and wind that suits each world (`Ambience.cs`). Zero audio files.

---

## 7. Code layout

All gameplay lives in `Assets/Script/`.

| File | Role |
|---|---|
| `GameManager.cs` | State machine (Menu / Settings / Story / Build / Playing), pause menu, planet entry, spawning and population control, scene swaps, follow camera, all HUD via `OnGUI` |
| `GameSettings.cs` | Static difficulty settings and presets |
| `ShipBlueprint.cs` | Block grid, adjacency rules, flood-fill pruning, per-tier stats, power rating |
| `Progression.cs` | The pilot profile: XP, level, credits, unlock levels and prices, design sanitising |
| `Shipyard.cs` / `YardBag.cs` / `Hotbar.cs` | The shipyard's screen; the inventory and the bench; the nine slots |
| `ShipBuilder.cs` / `YardEdit.cs` | The ship on the stand: aiming, ghost, camera; every change that can be made, its price, undo |
| `Shapes.cs` / `ShapeMesh.cs` | The 21 block shapes and the 24 ways to face; how each is drawn |
| `Mats.cs` / `FXMats.cs` / `Crafting.cs` | What blocks can be made of and the recipes; how each looks; what the pilot carries and knows |
| `Loot.cs` / `Gather.cs` / `Lodes.cs` / `RawModel.cs` | What everything gives when it breaks; its way into the hold; the deposits on each world; how raw materials look |
| `Trim.cs` / `LandingGear.cs` | Heading, balance and engine tilt; the legs |
| `HullSkin.cs` / `HullBoxes.cs` / `Turrets.cs` / `Wing.cs` / `BigShips.cs` | Capital ships: drawn in chunks, solid as boxes, their turrets and fighters, the ready-made ones |
| `Studio.cs` | Takes the little pictures of blocks and materials |
| `Ship.cs` | Runtime ship: visuals from a blueprint, mass/CoM/convex hull, thrust at mount points, torque, per-block damage, turbo heat, Mk III abilities |
| `PlayerController.cs` / `NPCController.cs` | Input → Ship / dogfight AI with wingman orders |
| `Bullet.cs` / `Missile.cs` | Pooled faction-aware bolts; homing missiles and flares |
| `Gear.cs` / `Net.cs` | Ship tools: laser, tether and pulse; the web |
| `FleetBattle.cs` / `Warship.cs` | Fleet battles, and the capital ships you take apart |
| `Keys.cs` | Every key, and the screen that changes them |
| `Breakage.cs` / `Blaze.cs` | What it takes to bring something down, and the collapse, smoke and fire when it goes |
| `Salvage.cs` | Pooled salvage pods dropped by destroyed hostiles: field repair or credits |
| `Targeting.cs` | Intercept math for the lead reticle, and auto-aim |
| `GravityField.cs` | Cloud-layer gravity |
| `NightSky.cs` | The baked sky: Milky Way, galaxies, nebulae, stars, comets |
| `Sun.cs` / `Parasol.cs` | The sun's pull, heat and looks; the town in the mirror's shade |
| `Planet.cs` / `Weather.cs` | Globes in space; per-world weather, fog and sky dome |
| `SurfaceWorld.cs` | Planet surfaces: periodic terrain, streamed chunks, the seamless wrap |
| `Region.cs` / `Site.cs` / `Explorer.cs` | Named regions, places to find, and what you have found |
| `Flora.cs` / `Undergrowth.cs` / `Wildlife.cs` / `Railway.cs` | Plants, ground cover, animals, and the line round each world |
| `Architecture.cs` / `Arch*.cs` / `ArchCrowns.cs` | How each of the six cultures builds; the giant towers on their skylines |
| `Settlement.cs` / `KitMesh.cs` | Cities, towns, ruins and their traffic; the mesh kit they are built from |
| `Landmark.cs` / `SurfaceMap.cs` | Arches, pillars and other big rocks; the planet map |
| `Race.cs` / `RaceCourse.cs` | A canyon race on every world: rivals, rings, medals; where each course runs |
| `Colossus.cs` / `ColossusRoute.cs` / `Forge.cs` | What the two giants share, where they go, and the plate they are built from |
| `Walker.cs` / `Leviathan.cs` | Titanhold's siege walker; the wyrm under Vessa's snow |
| `Boarding.cs` / `Interior.cs` | Going aboard the Ardent, and her decks |
| `Crew.cs` / `CrewNews.cs` / `Teamwork.cs` / `NetSession.cs` / `WebTransport.cs` | Playing with friends: what is shared, contracts together, the messages, the browser link |
| `ShipShelf.cs` / `ShipPicker.cs` / `ShipPicture.cs` | The pilot's own ships, the screen that lists them, their pictures |
| `OnFoot.cs` | Landing, walking, the jetpack, the speeder |
| `Figure.cs` / `FigureRig.cs` / `Townsfolk.cs` | How people look, how they move, and the crowd |
| `JobBook.cs` / `Jobs.cs` / `CityLife.cs` | The thirty planet jobs as data, what runs them; garages, banks and the law |
| `Gate.cs` / `EntryView.cs` | Jump gates; the ship during a descent or a jump |
| `SaveGame.cs` / `ShipPresets.cs` | The browser's second save and save codes; the ready-made ships |
| `Assets/Resources/*.shader` | `World` (curved horizon, glow mask), `Clouds` (planet cloud decks), `Glow` (rings, limb glow), `Glass` and `Mirror` (clear and shiny blocks), `Giant` (the walker and the wyrm, seen from afar), `Marker`, `Liquid` (moving water and lava), `EntryCloud` (the dive), `Gate` and `Warp` (jump gates and the tunnel inside), `SkyBake`, `Sky` and `Stars` (the night sky), `Sun*` (its face, glow, loops, and the film on a hull near it) |
| `Assets/Resources/Variants/` | One material per built-in shader variant the code uses, so builds keep them |
| `DeepSpace.cs` | The landmark in each asteroid field |
| `TouchControls.cs` / `Web.cs` | Phone controls; everything a browser does differently |
| `Carrier.cs` / `Asteroid.cs` | The carrier; rocks that split and ram |
| `MeshFactory.cs` / `BlockVisuals.cs` / `FX.cs` / `SFX.cs` | Every mesh, block shape, material, texture, particle, light and sound |
| `HudSkin.cs` | The one IMGUI skin: procedural panels, buttons, sliders, crosshair, vignette |
| `Score.cs` / `Music.cs` | The music: every theme and instrument; what plays when |
| `Sounds.cs` / `Ambience.cs` | Every sound effect; wind, footsteps, jetpack and speeder |
| `StoryData.cs` | The campaign as data: 6 acts, 42 missions, objectives, lines, choices, flags |
| `StoryNpc.cs` | The cast as presences: posts, hail topics, reactive barks; Legion batch hulls and the capital-ship blueprints |
| `StoryRig.cs` | Things the story puts on a planet: masts, tanks, the Instrument |
| `Units.cs` | Every distance and speed a pilot sees: km/h, AU a minute, g |
| `Contracts.cs` | Generated Guild contracts for Free Flight (seeded, Unity-free, validated like the story) |
| `Campaign.cs` | Story runtime: objective state machine, comms, hailing and choices, escorts, progress |
| `NetCodec.cs` | Ship codes: blueprint ↔ string (clipboard, save) |
| `Assets/Editor/BuildAll.cs` | Build menu and headless `-executeMethod` entry points |
| `Tools/headless/` | Checks that run without opening the editor (see [Project notes](#9-project-notes)) |

---

## 8. Building and shipping

`Assets/Scenes/Main.unity` is the only scene in Build Settings. Bundle id
`com.rueyday.starshipcraft`, version 0.9.0. Android and iOS use IL2CPP +
ARM64. Build from the editor's **Build** menu, or headless:

```sh
UNITY="/Applications/Unity/Hub/Editor/2020.3.16f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -quit -projectPath . -executeMethod BuildAll.Windows -logFile build.log
# BuildAll.Mac · BuildAll.Linux · BuildAll.Steam (all three) · BuildAll.Android
# BuildAll.AndroidBundle · BuildAll.IOS · BuildAll.WebGL   → outputs in builds/
```

Each target needs its Unity **build support module** (Unity Hub → Installs →
⚙ → Add modules).

### What you need to provide

Nothing in the repo is tied to an account. To ship, you supply:

| For | You need | Where it goes |
|---|---|---|
| **Steam** | A [Steamworks partner](https://partner.steamgames.com) account and an **App ID** | `steam/app_build.vdf` |
| | One **depot** per OS you ship (Windows / macOS / Linux) | `steam/app_build.vdf` |
| | A Steamworks login that can upload, with Steam Guard handy | the `steamcmd +login` step |
| | Launch options per OS set in Steamworks (App Admin → Installation) | `StarshipCraft.exe` · `StarshipCraft.app` · `StarshipCraft.x86_64` |
| **Android** | A signing keystore | Project Settings → Player → Publishing Settings |
| | A Google Play Console account for the Play Store | upload the `.aab` |
| **iOS** | A Mac with Xcode and an Apple Developer team | Xcode → Signing & Capabilities |
| **macOS outside Steam** | An Apple Developer ID for notarization (Steam builds don't need it) | `codesign` / `notarytool` |

### Steam upload

1. **Build**: Build → **Steam — all desktop depots** (or `BuildAll.Steam`).
   Outputs land in `builds/windows`, `builds/macos`, `builds/linux`.
2. **Upload**: fill in the App ID and depot ids in `steam/app_build.vdf`,
   install the [Steamworks SDK](https://partner.steamgames.com/downloads/list),
   and from its `tools/ContentBuilder/builder` directory:
   ```sh
   ./steamcmd.sh +login YOUR_ACCOUNT +run_app_build /full/path/to/steam/app_build.vdf +quit
   ```
   Then set the launch options per OS and set the branch live in Steamworks.
   The game itself uses no Steam features.

### Windows

Install the *Windows Build Support (Mono/IL2CPP)* module. `BuildAll.Windows`
→ `builds/windows/StarshipCraft.exe` plus its `_Data` folder; zip the folder
to distribute outside Steam.

### macOS

Install the *Mac Build Support* module. `BuildAll.Mac` → `builds/macos/
StarshipCraft.app`. Outside Steam, notarize with your Developer ID.

### Linux and Steam Deck

Install the *Linux Build Support* module. `BuildAll.Linux` →
`builds/linux/StarshipCraft.x86_64`. The Deck runs the Linux depot under
Steam.

### Android

1. Install the *Android Build Support* module **with** OpenJDK, SDK and NDK
   ticked (the NDK is required: IL2CPP + ARM64, which Google Play mandates).
2. Sideload / test: `BuildAll.Android` → `builds/android/StarshipCraft.apk`.
3. Play Store: create a keystore once (Project Settings → Player → Publishing
   Settings → Keystore Manager), then `BuildAll.AndroidBundle` → upload
   `StarshipCraft.aab` in the Play Console.

### iOS

1. On a Mac with Xcode, install the *iOS Build Support* module.
2. `BuildAll.IOS` → an Xcode project in `builds/ios/`.
3. Open `Unity-iPhone.xcodeproj`, set your team under *Signing &
   Capabilities*, build to device or archive for App Store Connect.

### WebGL

`BuildAll.WebGL` → `builds/webgl`. Play it locally with `Tools/web/serve.sh`
(a browser won't load it from a `file://` path).

**On the website:** the playable copy lives in `docs/play/` and runs inside
`docs/index.html`. After a new build, update it with:

```sh
rsync -a --delete builds/webgl/ docs/play/
```

Then commit and push. It is about 8 MB and works on any static host with no
special server headers.

**To build it** you need the *WebGL Build Support* module for 2020.3.16f1 (Unity
Hub → Installs → Add modules). Unity 2020.3 also needs Python 2, which current
macOS no longer ships: install one (PyPy 2.7 works) and set `EMSDK_PYTHON` to it
before starting Unity.

---

## 9. Project notes

- Legacy `.blend` files and prefabs under `Assets/` are from an earlier
  prototype and unused.
- `docs/index.html` is the project website. It stays short on purpose; details belong here.
- **Checks you can run without opening the editor** live in `Tools/headless/`
  (outside `Assets`, so Unity never compiles them):
  - `Tools/headless/run.sh` — a few seconds. Compiles every script with
    Unity's bundled compiler and validates the tables behind the story,
    progression, crafting, contracts, multiplayer messages, sound and the website's ship gallery.
  - `Tools/headless/smoke.sh` — copies the project to a scratch folder and
    runs the real Unity editor there in batch mode: compiles scripts and
    shaders, builds the world, every hull and part and all six planet
    surfaces (seam, solid ground, towns), and plays through about 3,000 checks: navigation,
    the shipyard, landing, jobs, battles, the AI and the pools. The first run imports everything (minutes);
    set `SMOKE_DIR=<dir>` to keep the import and later runs take ~30 s.
