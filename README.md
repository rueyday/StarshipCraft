# Starship Craft

Build a spaceship out of blocks, Minecraft-style, then fly the thing you built.
Your design **is** the physics: mass, centre of mass, where you bolted the
engines and turning jets all decide how the ship handles. Outside the shipyard
is a six-world star system you can dive into (or crash into), asteroid fields,
a carrier to launch from, and NPC ships on both sides.

Three ways to play:

- **Free Flight** — an endless scored sandbox.
- **Story Mode — The Resonant War** — a 42-mission single-player campaign in
  six acts (about 22 hours), with a cast you can talk to and choices that
  change how later missions play. Full script: [`docs/STORY.md`](docs/STORY.md).
- **Co-op** — up to four players in one sky, over **Steam** (internet, friend
  invites, public lobbies) or **LAN**. Player-hosted; there are no servers to run.

Everything is generated at runtime from code: no prefabs, models, textures or
audio files. Unity **2020.3.16f1**, built-in render pipeline.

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

The first time you open the project, Unity resolves the
[Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) package from its
git URL (listed in `Packages/manifest.json`), which needs **git on your PATH**.
If that fails, everything still works except the Steam section of the co-op
menu, which says so. See [Steam setup](#steam-setup).

---

## 2. How to play

**Menu → Free Flight / Story / Co-op → Shipyard → Fly → Stranded → Rebuild → Fly …**

The hard rule: **you never die.** Your Core is indestructible. When the last
engine is shot off you're *stranded*: guns and jets still answer, so you can
keep fighting from the hulk, or press **R** to respawn through the shipyard.
Score and clock carry across respawns and only reset on a new run.

### The shipyard

| Input | Action |
|---|---|
| Mouse aim | Highlight a block face (a ghost shows where the block will go) |
| LMB / RMB | Place the selected block / remove the aimed block (anything cut off from the Core breaks off too) |
| 1 … 8 | Select Hull / Thruster / RCS / Gun / Armor / Cannon / Shield / Reactor (locked parts say which level opens them) |
| Same number, or Tab | Step the selected block's tier: Mk I → II → III → I |
| C / V | Copy your design to the clipboard as a **ship code** / paste one in. Designs also auto-save between sessions |
| WASD or middle-drag, scroll | Orbit and zoom the camera |
| Enter | Launch (needs at least one Thruster) |

The engineering panel shows mass, acceleration, turn rate, turbo pool, and two
markers: centre of mass and thrust centroid. Line them up or the ship veers.

**Blocks.** Every part comes in Mk I, II and III. Mk III isn't just a stat bump;
each unlocks an active ability.

| Block | Mk I | Mk II | Mk III |
|---|---|---|---|
| **Core** | Indestructible heart, always at the origin. Mass 2.0 | — | — |
| **Hull** | Structure. Mass 1.0, 1 hit | Lighter alloy. Mass 0.8, 2 hits | Lattice alloy. Mass 0.7, **3 hits** |
| **Thruster** | Pushes *from where it's mounted*. Mass 1.4 | 1.8× thrust. Mass 1.8 | 2.8× thrust. Mass 2.3 · **BLINK (C)**: jump 70 m forward |
| **RCS** (turning jets) | Authority scales with count and lever arm. Mass 0.8 | 1.9×. Mass 1.0 | 3.0×. Mass 1.3 · **FLIP (Z)**: snap 180° keeping your velocity |
| **Gun** | More guns, faster combined fire. Mass 1.1 | Twin barrels, ~1.7× rate. Mass 1.4 | 2.3× rate. Mass 1.8 · **CHARGE (hold RMB/V)**: one bolt worth 3 hits |
| **Armor** | Soaks **3 hits**. Mass 2.2 | Soaks **5**. Mass 3.0 | Soaks **8**. Mass 3.8 · **detonates when it breaks**, hitting whoever broke it |
| **Cannon** | Slow heavy mount: a bolt worth **2 hits** every 1.8 s, alongside your guns. Mass 2.4 | **3 hits**, 1.5 s. Mass 2.9 | **4 hits**, 1.2 s. Mass 3.4 |
| **Shield** | A bubble that soaks **3 hits** before the hull does, recharging when left alone. Mass 1.6 | **5 hits**. Mass 2.0 | **8 hits**. Mass 2.4 |
| **Reactor** | +15 s turbo pool and **+12 % thrust** for every engine aboard. Mass 2.0 | +30 s, **+25 %**. Mass 2.6 | +50 s, **+40 %**. Mass 3.2 |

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

In Story Mode a second gate stacks on top: Mk III is a plot unlock (mission
III-5), whatever your level. Every ship has a **power** rating (the sum of
its parts); mission cards quote a recommended power and the shipyard shows
yours against it. It's a warning, not a wall. The sky scales too: enemies fly
Mk I hardware in Acts I–II, Mk II with shields in III–IV, and Mk III with
cannons and reactors in V–VI; in Free Flight their tier follows your level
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
| T (hold) | **Turbo**: ~450 m/s for travel. Drains the engine heat bar (Mk I ≈ 4 s per engine, Mk II ≈ 10 s, Mk III ≈ 20 s); guns are offline until 1 s after you drop out |
| G | **Anchor**: freeze dead still against everything; guns still fire |
| F | **Armor mode**: your nearest plating soaks every hit until it's gone |
| Space / LMB | Fire |
| RMB / V (hold) | Charged shot (Gun Mk III) |
| C · Z | Blink (Thruster Mk III) · Flip (RCS Mk III) |
| E | Refit at the carrier (land on the lit pad under 6 m/s first) |
| **Tab** | **Hail** the nearest story character, post or wingman: they talk, you listen |
| **Y / N** | Answer when the channel asks you something. Silence counts as N |
| 1 / 2 / 3 | Chase / rear / free spectator camera |
| M (or click the radar) | 3D system map: drag to orbit, scroll to zoom |
| H | Controls overlay |
| R | Respawn via the shipyard (only while stranded) |

The **radar** (bottom right) points your nose up: enemies red, allies green,
rocks grey, a rim blip means out of range in that direction. The nav readout
names your nearest destination. A red diamond marks where a bolt fired now
would meet the nearest hostile; aim at the diamond, not the ship.

**Phones** get touch controls automatically: left thumb steers, right rail is
the throttle, plus FIRE / TRB / ANC / ARM / MAP / BLNK / FLIP / CHG buttons and
on-screen HAIL and Y/N buttons.

---

## 3. Game modes

### Free Flight

Endless sandbox. Asteroids split when shot (Large 100 → 2 Medium 50 → 2 Small
25 points). Hostile ships hunt you (500 points; one in five is an armored
gunship worth 900). Kills and mining pay XP and credits toward your profile,
and the hostiles' hardware tier rises with your level.

**Guild contracts.** The shipyard carries a board of three generated jobs:
bounties, salvage runs, courier drops to a ground station on a named world,
patrols, hauler escorts, and from level 6 **hunts** for a Foundry capital
hull. Take one, launch, and it runs like a story mission (objective card,
waypoint, comms) and pays XP, credits and a bonus on completion; finishing or
abandoning rolls a new job into the slot. In co-op the contract is the
taker's: its objectives and markers show only on their machine. Allies hunt hostiles and fly formation when it's quiet;
hail one with **Tab** to order it to *engage at will* or *form on me*. NPC
ships are built from the same blocks and obey the same physics: shoot their
engines off. Past skill 1.3 on the settings slider they fly Mk II hardware.

### Story Mode — The Resonant War

Six acts, 42 missions, with act-by-act mission select and progress saved
between sessions. The complete script, cast, every line and every choice is
in [`docs/STORY.md`](docs/STORY.md). The short version: the **Vel** is a
resonance in the crust of a few worlds that answers to *shapes*, so your
blueprint is the ritual object; the **Concord** is losing a war to the
**Dominion**'s vat-grown pilots; and somebody has built an Instrument that
kills a world's voice for good.

- Missions use nine objective kinds (travel, kill, survive, escort, land,
  scan, defend, mine, retrieve) with an objective card, waypoint, radar marker
  and colour-coded comms. Scripted missions own their sky. Being stranded
  never fails a mission.
- **The cast is in the world.** Mab is on the deck, Bode and Vyrn on the
  *Ardent*, Ash at an array in Korrath's clouds, Orrin on his floor on Lumen
  Vash, and from Act V Nine flies a Legion hull on your wing. Fly close and
  **Tab** to hail them. They also volunteer lines when you lose a block, get
  stranded, enter a world, or sit too still on a dead one.
- **Five choices with teeth.** At hinges in the script, **Y / N** answers the
  channel. Each choice changes how a later mission plays (extra pilots on
  your wing, a lighter pursuit, fewer anchors to cut), and the last one picks
  one of two endings, named on the story menu once you're done.
- **Capital ships.** The finales are fought against forty-block hulls made of
  subsystems you can actually shoot off: engines to pin them, shield
  projectors to open them, guns and cannons to silence them. The Foundry
  battery (III-7), the *Ardent* herself (VI-3) and Kast's flagship (VI-5)
  each carry a bounty on top of the mission pay; a boss bar tracks their hull.
  From Act II the Foundry's raiders fly identical Legion batch hulls.

### Co-op (Steam or LAN)

**CO-OP** on the menu. One player hosts; their machine is the server. Up to
four players share one sky. Choose how to connect:

| | Steam | LAN |
|---|---|---|
| Who | Anyone on the internet, via a lobby | Same network |
| How to join | Friends click **Join Game** on your Steam profile, accept an invite from the overlay, or pick your lobby from **Find Public Games** | Type the host's IP (port 7777/TCP) |
| Routing | Valve's relay network: works through home routers, no port forwarding | Direct TCP |
| Needs | The Steam client running, and Steamworks.NET in the project (see [Steam setup](#steam-setup)) | Nothing |

What is shared:

- **Presence and designs.** Everyone sees everyone's actual ship, including
  the blocks they've lost.
- **The host's sky.** The host owns the hostiles and allies. Crewmates in the
  host's zone see the same NPCs, shoot them, and get the points for their
  kills. The host's NPCs shoot back at everyone.
- **Shots and damage.** Every shot is mirrored. Damage is applied by whoever
  owns the target, in that ship's own frame, so hits land on the right block
  regardless of lag. "Never die, only stranded" holds per pilot.

What stays local: asteroids (belt dressing and mining), story mode (single
player only), and hostiles in any zone the host is **not** in — fly off alone
through a cloud shell and your machine spawns its own sky again until you
rejoin the host. If the host leaves, the session ends and everyone's local
sky comes back.

Steam Deck works as a Linux build. Phones can play LAN co-op with desktops
(iOS asks for local-network permission once).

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

No maps, no loading screens; everywhere is just coordinates. Space, some
35 km across, is pure zero-g. Gravity uses the **cloud-layer model**:
constant below each world's cloud deck, fading to zero inside it, nothing
above. Planets are globes you fly **into**: punch through the translucent
cloud shell and the game swaps you into that world's own flat surface scene
under its weather; surfaces **loop** (fly straight and you arrive back where
you started, 4–9 km per lap); climb back above ~650 m and you pop out beside
the globe. Hold **T** for the long hauls.

| Place | Lap | Inside |
|---|---|---|
| **The Carrier** (origin, your spawn) | — | Landable deck with a lit refit pad: settle under 6 m/s and press **E** |
| **Korrath** | 6 km | Cloud banks and lightning; oceans, a tilted belt of ~70 rocks in space |
| **Vessa** | 4 km | Snow storm over frozen lakes |
| **Titanhold** | 9 km | Giant dust storm. Its four-band golden ring in space is lethal: inside it you lose a block about twice a second |
| **Emberfall** | 5 km | Ash-and-ember storm over lava pools |
| **Lumen Vash** | 5.5 km | The aurora. Its cloud band **inverts**: the upper half throws you up |
| **Umbra Vash** | 7 km | The Quiet: nearly twice the gravity and **no weather at all**. The absence is the point |
| **Shatter Field · The Spindle · The Graveyard** | — | Destructible asteroid clusters between the worlds. The Graveyard hides a wrecked capital ship with a blinking beacon |

Land under ~14 m/s for dust, not damage. Gentle bumps under 6 m/s with rocks
bounce harmlessly; a real ram smashes a block off.

---

## 5. Settings

**Settings** on the main menu, with Easy / Normal / Hard presets:

| Slider | Range | Controls |
|---|---|---|
| Asteroids | 0–30 | Rocks kept alive around you |
| Asteroid speed | 1–20 | Drift speed |
| Enemy ships / Allied ships | 0–8 / 0–4 | NPCs kept alive (the host's settings rule in co-op) |
| NPC speed / skill | 0.5–2 | Turn rate, throttle, aggression; forces Mk II hardware past 1.3 and Mk III past 1.8 |
| Mouse sensitivity | 0.2–1.5 | Plus an Invert Y toggle |
| Sound volume | 0–1 | Master volume |

---

## 6. Look and sound

All procedural, baked at startup: ten albedo + normal texture sets (panel
grids, chamfered plate, louvres, circuit traces, hazard chevrons, brushed
metal, weave, a reactor face) over meshes with UVs and tangents; distinct
block silhouettes identical in the shipyard and in flight; greebles that line
up across stacked blocks; faction-tinted emissive materials (player cyan,
ally green, enemy red); engine plumes and RCS puffs that track input; muzzle
flashes, bolt trails, impact sparks, explosions with debris; a 1,200-star
field, a blazing sun, rotating globes with drifting cloud shells and night-
side city lights (Umbra Vash alone stays black); a carrier that reads as a
capital ship; per-world weather and ground dressing; damage scorch, sparks
and smoke; title cards, camera shake, FOV kick; hit confirmation, damage
direction and lead reticle on the crosshair.

The HUD and menus share one procedural skin (`HudSkin.cs`): rounded,
bordered panels with two-tone stat rows, styled buttons and sliders, a ring
crosshair, a sweeping radar, rounded turbo and ability bars, a vignette that
flushes red when you're hit, and speed streaks past the camera under turbo.

Sound is synthesized at first use (`SFX.cs`): lasers, impacts, explosions,
the engine hum that howls under turbo, warp transitions, UI clicks. Zero
audio files.

---

## 7. Code layout

All gameplay lives in `Assets/Script/`.

| File | Role |
|---|---|
| `GameManager.cs` | State machine (Menu / Settings / Co-op / Story / Build / Playing), spawning and population control, scene swaps, follow camera, all HUD via `OnGUI` |
| `GameSettings.cs` | Static difficulty settings and presets |
| `ShipBlueprint.cs` | Block grid, adjacency rules, flood-fill pruning, per-tier stats, power rating |
| `Progression.cs` | The pilot profile: XP, level, credits, unlock levels and prices, design sanitising |
| `ShipBuilder.cs` | The shipyard: face raycasting, ghost preview, orbit camera |
| `Ship.cs` | Runtime ship: visuals from a blueprint, mass/CoM/convex hull, thrust at mount points, torque, per-block damage, turbo heat, Mk III abilities |
| `PlayerController.cs` / `NPCController.cs` | Input → Ship / dogfight AI with wingman orders |
| `Bullet.cs` | Pooled faction-aware bolts; mirrored "cosmetic" bolts in co-op |
| `Targeting.cs` | Intercept math for the lead reticle |
| `GravityField.cs` | Cloud-layer gravity |
| `Planet.cs` / `SurfaceWorld.cs` / `Weather.cs` | Globes in space; flat looping surface scenes; per-world weather |
| `Carrier.cs` / `Asteroid.cs` | The carrier; rocks that split and ram |
| `MeshFactory.cs` / `BlockVisuals.cs` / `FX.cs` / `SFX.cs` | Every mesh, block shape, material, texture, particle, light and sound |
| `HudSkin.cs` | The one IMGUI skin: procedural panels, buttons, sliders, crosshair, vignette |
| `StoryData.cs` | The campaign as data: 6 acts, 42 missions, objectives, lines, choices, flags |
| `StoryNpc.cs` | The cast as presences: posts, hail topics, reactive barks; Legion batch hulls and the capital-ship blueprints |
| `Contracts.cs` | Generated Guild contracts for Free Flight (seeded, Unity-free, validated like the story) |
| `Campaign.cs` | Story runtime: objective state machine, comms, hailing and choices, escorts, progress |
| `NetCodec.cs` | Ship codes: blueprint ↔ string (clipboard, save, network) |
| `NetSession.cs` | The co-op protocol (Unity-free, loopback-testable) and the LAN TCP transport |
| `SteamNet.cs` | Steam: lobbies, invites, relayed P2P transport (compiles to a stub without Steamworks.NET) |
| `NetLink.cs` | Scene bridge: avatars, host NPC streaming, damage routing, session control |
| `Assets/Editor/BuildAll.cs` | Build menu and headless `-executeMethod` entry points |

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
| **Steam** | A [Steamworks partner](https://partner.steamgames.com) account and an **App ID** | `SteamNet.AppId` in `Assets/Script/SteamNet.cs`, and `steam_appid.txt` in the project root (dev only) |
| | One **depot** per OS you ship (Windows / macOS / Linux) | `steam/app_build.vdf` |
| | A Steamworks login that can upload, with Steam Guard handy | the `steamcmd +login` step |
| | Launch options per OS set in Steamworks (App Admin → Installation) | `StarshipCraft.exe` · `StarshipCraft.app` · `StarshipCraft.x86_64` |
| | The **Steam client running** on every machine that tests or plays co-op | — |
| **Android** | A signing keystore | Project Settings → Player → Publishing Settings |
| | A Google Play Console account for the Play Store | upload the `.aab` |
| **iOS** | A Mac with Xcode and an Apple Developer team | Xcode → Signing & Capabilities |
| **macOS outside Steam** | An Apple Developer ID for notarization (Steam builds don't need it) | `codesign` / `notarytool` |

Until you have an App ID, **App ID 480** (Valve's public test app) is already
set, so Steam lobbies, invites and relayed co-op can be tested today by anyone
with the Steam client running. Replace it before you upload anything.

### Steam setup

1. **Steamworks.NET** is a dependency in `Packages/manifest.json` (git URL,
   pinned to `2025.164.1`). Unity installs it when the project opens; it needs
   git on your PATH. If you'd rather not use git, clone
   [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET), remove the
   manifest line, and add `com.rlabrecque.steamworks.net` with *Add package
   from disk*.
2. The package adds the `STEAMWORKS_NET` scripting define **for the
   Standalone build target only**. With the editor set to Android or iOS the
   Steam code compiles to a stub and the co-op menu says Steam is unavailable;
   switch to Windows/Mac/Linux (File → Build Settings → Switch Platform).
3. The package writes `steam_appid.txt` (containing `480`) to the project
   root. Put your App ID in it, and in `SteamNet.AppId`. The file lets Play
   mode and loose builds find Steam; **never ship it**. The build script
   deletes it from build output.
4. Run the **Steam client** and sign in. Press Play → **CO-OP** → the Steam
   section shows your persona name. **Host — Friends** creates a friends-only
   lobby (then **Invite Friends** opens the overlay); **Host — Public** lists
   it under **Find Public Games**. Friends can also right-click you → **Join
   Game**. A friend accepting an invite while the game is closed launches it
   with `+connect_lobby`, which the game handles.
5. In Steamworks, no special networking configuration is required: the game
   uses Steam Networking Messages over Valve's relay. Set the launch options
   per OS and publish the Steamworks settings.
6. **Build**: Build → **Steam — all desktop depots** (or `BuildAll.Steam`).
   Outputs land in `builds/windows`, `builds/macos`, `builds/linux`.
7. **Upload**: fill in the App ID and depot ids in `steam/app_build.vdf`,
   install the [Steamworks SDK](https://partner.steamgames.com/downloads/list),
   and from its `tools/ContentBuilder/builder` directory:
   ```sh
   ./steamcmd.sh +login YOUR_ACCOUNT +run_app_build /full/path/to/steam/app_build.vdf +quit
   ```
   Then set the branch live in Steamworks. Achievements and the rest of the
   Steamworks feature set are optional and not used.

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
Steam; LAN co-op with the Deck needs port 7777 open on the host.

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
   Capabilities*, build to device or archive for App Store Connect. The
   local-network usage description (needed for LAN co-op on iOS 14+) is
   injected into Info.plist by the build script.

### WebGL

`BuildAll.WebGL` → `builds/webgl`. Single player only: browsers have no raw
sockets, so co-op (LAN and Steam) is unavailable there.

### LAN co-op on every platform

Port **7777/TCP** must be reachable between machines: allow it through the
Windows firewall prompt on first host; on iOS accept the local-network dialog.
Desktop, Android and iOS crews can all join each other.

---

## 9. Project notes

- Legacy `.blend` files and prefabs under `Assets/` are from an earlier
  prototype and unused.
- `docs/index.html` is the project website.
- The campaign tables (`StoryData.cs`, `StoryNpc.cs`) and the co-op protocol
  (`NetSession.cs`) have no Unity dependencies, so they can be validated and
  loopback-tested headless under mono without opening the editor.
