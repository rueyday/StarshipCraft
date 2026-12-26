# STARSHIP CRAFT — THE RESONANT WAR
### Single-player story mode · full script and mission bible

> **What this document is.** The complete campaign script: the world, the cast,
> and all **42 missions** across **6 acts**, with objectives and the comms
> dialogue as delivered in-game. `Assets/Script/StoryData.cs` is this document
> compiled into data — every mission and every line below is in the shipped
> data table, and `Assets/Script/Campaign.cs` runs it. If you change a mission
> here, change it there.
>
> **Length target:** ~22 hours. The per-mission minute estimates are design
> targets (time to complete at Normal difficulty, first attempt, including the
> shipyard visit before launch), not measurements. That is their sum.
>
> **Sections.** The campaign is played in acts; each act is a save-point group
> and a self-contained escalation. A player can stop after any mission — the
> act structure is the "multiple sections to complete" the campaign needs.

---

## 1. THE PREMISE

There are no wizards in this war. No one lifts a ship with their mind.

What there **is** is the **Vel** — a standing resonance in the crust of a
handful of worlds, discovered so long ago that the discovery is now liturgy.
The Vel is not a power a person can hold. It is a property of *places*, and it
answers to *shapes*. A hull of the right geometry, flown at the right
attitude through a Vel-bearing sky, rings like a struck bell — and a world
that is ringing does impossible, documented, unexplained things: gravity
that lets go, storms that organise, metal that remembers.

The **Hollow Choir** are the people who learned to listen. They are monks with
instruments, not sorcerers. They read the Vel the way a shipwright reads a
weld, and they insist — infuriatingly, correctly — that the only interface to
the sacred is **engineering**.

That is the spine of this story: **your ship design is the mysticism.** Not a
skill tree. The blueprint in your shipyard is the ritual object.

Then a war arrives that has no use for listening.

The **Concord**, the old union of the Kessaran Reach, is losing. The
**Dominion of the Ninth Foundry**, the industrial combine that used to build
the Concord's fleets, now builds its own — and crews them with **Vat-Legion**:
pilots grown to order, twelve to a batch, serial numbers instead of names, no
families to write to. The Concord cannot match the Foundry's output. So the
Concord starts looking for a weapon instead, and the Dominion, further along
the same thought, has already found one: an **Instrument** that does not
harness the Vel. It **kills** it. Permanently. A world that has been played by
the Instrument goes **Quiet** — no resonance, no weather, no voice, forever.

Emberfall went Quiet four years ago. Nobody noticed but the Choir.

You are a salvager who is about to notice.

---

## 2. CAST

| Name | Pronouns | Who they are |
|---|---|---|
| **WRENCH** (the player) | — | A Shipwrights' Guild salvager out of the Graveyard. Never speaks on comms; the ship answers for you. Everyone else talks *at* you, which is how you know what they want. The only things you can do with a channel are open it or not — and that is what every choice in this story is (see §6). |
| **MAB TORRENS** | she/her | Your yard partner. Thirty years of welds, no patience, no illusions. Stays on the carrier; runs your logistics and your conscience. The campaign's constant voice. |
| **COMMANDER HALE VYRN** | he/him | Commands the Concord carrier *Ardent*. Conscripts you in Act I. Competent, decent, and by Act IV willing to silence a world to save a fleet. Not a villain until he is. |
| **DECKMASTER BODE** | he/him | Runs the *Ardent*'s flight deck. Teaches you the rules. Calls every ship "it" and every pilot "you", in that order of respect. |
| **LISTENER SEVEN-OF-ASH ("ASH")** | they/them | Hollow Choir. Survived Emberfall's silencing by being in orbit when it happened. Carries the recording. Your way into the Choir. |
| **FIRST VOICE ORRIN KELL** | he/him | Leads the Choir on Lumen Vash. Old, exact, and completely uninterested in which fleet wins. Wants a hull built to a shape he can't build himself. |
| **LEGION-4109 ("NINE")** | he/him | Vat-Legion pilot, Batch 41. Flies beautifully, has never chosen anything. Defects in Act V because you let him hear Lumen Vash on an open channel. |
| **CHIEF ENGINEER SAVAN IRETH** | she/her | Dominion. Designed the Instrument. Believes she ended a war early. Discovers in Act V what she actually built, and comes to you because no one else will take her. |
| **ADMIRAL DOMINE KAST** | he/him | Commands the Ninth Foundry at Titanhold. Treats pilots as inventory because, for him, they are. The war's engine, not its mind. |

---

## 3. THE REACH — locations as the game already has them

| World | Weather inside | Story role |
|---|---|---|
| **The Carrier** (origin) | — | Home. Act I it's your salvage berth; from Act II it's the Concord carrier *Ardent*; from Act V it's a stolen deck you're hiding on. |
| **The Graveyard** | — | Your yard. A dead capital ship with a beacon that turns out not to be a distress call. Act I opens and Act V returns here. |
| **Shatter Field / The Spindle** | — | Rock cover. Training ground, then ambush country. |
| **Korrath** — 32 km lap | cloud banks, lightning | The Concord's breadbasket. Where you meet the Choir and lose your yard. |
| **Vessa** — 20 km lap | snow storm | Concord shipyard world. The Foundry's saboteurs are under the frozen lakes. |
| **Titanhold** — 44 km lap, lethal ring | giant dust storm | The **Ninth Foundry**. The ring is the wall; the dust is the door. |
| **Emberfall** — 24 km lap | ash & ember storm | A Choir world, silenced four years ago. Looks like weather. Isn't. It's a corpse still cooling. |
| **LUMEN VASH** — 26 km lap | **aurora** | The singing world. In its cloud band **gravity inverts** — climb and it throws you up. The Choir's home and the campaign's heart. |
| **UMBRA VASH** — 30 km lap | **none — the Quiet** | Lumen Vash's dead twin. Heavy gravity, black sky, no fog, no storm, no sound but your own hull. The Instrument is here. The absence *is* the set piece. |

---

## 4. STRUCTURE AT A GLANCE

| Act | Title | Missions | Est. | Turn |
|---|---|---|---|---|
| I | **Salvage Rights** | 1–7 | ~3h 25m | You are a civilian. The war takes your yard and your name. |
| II | **The Ardent** | 8–14 | ~3h 30m | You are a Concord pilot. You learn the fleet, and find the vats. |
| III | **The Vat Legion** | 15–21 | ~3h 45m | Industrial war. You steal the future (**Mk III unlock**). |
| IV | **The Hollow Choir** | 22–28 | ~3h 45m | Mysticism. You build a hull that sings — then refuse an order. |
| V | **The Quiet** | 29–35 | ~3h 55m | Hunted by both fleets. You walk on a dead world. |
| VI | **Resonance** | 36–42 | ~4h 10m | The Instrument, the two fleets, and one world that still sings. |

---

# ACT I — SALVAGE RIGHTS

*Cold open. No fleet, no rank, no war — just a yard, a partner, and rocks
worth money. The act's job is to teach every system the game has while the
player still thinks this is a job.*

---

### I-1 · CUT LINE — *25 min*
**Zone:** Space (Shatter Field) · **Objectives:** open the chart → mine 6 asteroids → return to the carrier → make a new plate at the bench

> **MAB:** Hull's yours, Wrench. Don't get attached, we're selling it in a
> month. Take it out to the Shatter Field and bring me back six rocks' worth
> of nickel-iron.
> **MAB:** And balance the engines this time. Last one you built flew like a
> dropped hammer.

*(On first kill)*
> **MAB:** There. That's money. Five more and we eat this month.

*(On completion)*
> **MAB:** Deck's clear, bring it in. Slow. Under twenty kilometres an hour or you
> buy the pad.

*(On the pad: the bench)*
> **MAB:** That dust in your hold is iron. There's a bench in the yard. Put it
> in and riveted steel comes out.
> **MAB:** Make a thing once and you know it for good. Everything out there is
> good for something, Wrench. Bring me one of each.

**Design note:** teaches shipyard, launch, throttle, guns, radar, carrier
landing, and making a material (the iron comes from the six rocks; if the hold
is somehow empty Mab lends it). The only mission with no hostiles.

*(Look at the chart)*
> **MAB:** Chart first. Know where the rocks are before you're in them.

---

### I-2 · THE GRAVEYARD SHIFT — *30 min*
**Zone:** Space (The Graveyard) · **Objectives:** fly to the Graveyard → scan the capital wreck → return

> **MAB:** Big one. There's a dreadnought hull out in the Graveyard that's
> been dead longer than you've been alive, and the Guild finally sold us the
> cutting rights.
> **MAB:** Fly out, get close enough to read its spine, and tell me if there's
> a data core still warm in there. If there is, we're rich. If there isn't,
> we're scrappers.

*(On scan complete)*
> **MAB:** …That's warm. That's *very* warm. Wrench, that core has been
> powered for four years in a ship with no crew.
> **MAB:** Bring it home. Quietly.

---

### I-3 · BEACON DISCIPLINE — *25 min*
**Zone:** Space (The Graveyard) · **Objectives:** survive 3 min → destroy 5 hostiles

> **MAB:** Wrench, the beacon on that wreck. I pulled its log. It's not
> transmitting a distress pattern.
> **MAB:** It's transmitting a *position*. Ours. Every ninety seconds. For
> four years.

*(Hostiles arrive)*
> **MAB:** Company. Foundry colours, no markings, no hail. Those aren't
> pirates, those are somebody's.
> **MAB:** Fight in the rocks. Let the rocks do the work.

*(On completion)*
> **MAB:** They weren't here for salvage. They were here for whoever finally
> came to read that core.

---

### I-4 · SALVOR'S RIGHTS — *30 min*
**Zone:** Space · **Objectives:** meet the *Patience* at the Graveyard → escort her to the carrier

> **MAB:** Tug's loaded. Everything we own that isn't welded down is on the
> *Patience*, including the core. She does nine metres a second flat out and
> she has the manoeuvrability of a church.
> **MAB:** So you're the escort. Anything comes at her, you be somewhere else
> than where I am.

*(Mid-run)*
> **MAB:** Two contacts closing from the belt line. Wrench — the tug has no
> guns, no armour, and my entire life in her hold. Work.

*(On completion)*
> **MAB:** She's docked. Nothing lost. You're better at this than at welding,
> and I've seen your welds.

**Design note:** first escort. The tug is mission-critical and survives scene
transitions; if it dies, the mission restarts at the last objective.

---

### I-5 · KORRATH RUN — *30 min*
**Zone:** Korrath (surface) · **Objectives:** descend into Korrath → **try the landing gear** → find the listening array → **land and step out** → carry the core to the array on foot → climb back aboard

> **MAB:** The core's encrypted in something the Guild's never seen, and I
> found exactly one person willing to look at it. A Choir listener. On
> Korrath. In the weather.
> **MAB:** Fly into the cloud shell and it'll put you on the surface. Watch
> your altitude — the clouds are where the gravity comes back.

*(Entering the cloud band)*
> **MAB:** Feel that? That's weight. You've been weightless your whole life,
> Wrench. Down there, if you stop flying, you land whether you meant to or
> not.

*(Try the landing gear: fold it, bring it down again)*
> **MAB:** Gear's down. It'll hold you up with the engines off, and it'll catch
> you if you drop.
> **MAB:** Fold it when you want to go fast. Put it back before you want to
> stop.

*(At the array — first Choir contact)*
> **ASH:** You brought it *inside* the cloud deck. On a hull with a thrust
> centroid that far off the mass line. Do you know what that sounds like from
> the ground?
> **ASH:** Like a hammer in a chapel. Set it down. I'm Seven-of-Ash. Ash is
> fine.

*(Set down by the array and step out)*
> **ASH:** You brought it inside the cloud deck. Do you know what that
> sounds like from the ground?
> **ASH:** Like a hammer in a chapel. Set it down. Walk the rest.

*(Carry the core to the array on foot)*
> **MAB:** You've got legs, Wrench. I've seen them. Use them.

*(Walk back and climb aboard)*
> **ASH:** I'm Seven-of-Ash. Ash is fine. It's warm. Why is it warm?

---

### I-6 · THE LISTENER — *30 min*
**Zone:** Korrath (surface) · **Objectives:** defend the array 3 min → **knock down 3 jamming masts** → destroy 6 hostiles

> **ASH:** The core is a flight recorder. Not from the dreadnought — the
> dreadnought was only *carrying* it. It recorded a world.
> **ASH:** Four years ago. Emberfall. It recorded Emberfall going quiet, from
> forty kilometres up, and the recording is nine minutes long and at the end
> of it there is nothing to hear at all.

*(Hostiles arrive)*
> **ASH:** They followed the core. Of course they followed the core. Keep them
> off the array — it's not armed, it's a *harp*.

*(On completion)*
> **ASH:** The array has it now. Whatever happens to me, the recording exists
> in three places.
> **ASH:** You should go. And Wrench — that hull of yours. It rang. Badly, but
> it rang. Remember that someone told you that.

*(Knock down the raiders' jamming masts)*
> **ASH:** They have put up masts. Three. They are shouting over my harp.
> **MAB:** Then take them down. Things fall over if you shoot them enough,
> Wrench. It's most of what I know.

---

### I-7 · CONSCRIPTION NOTICE — *35 min*
**Zone:** Korrath (sky, then town) → Space · **Objectives:** destroy 8 raiders → **get mended at the town garage** → climb out → land at the carrier

> **MAB:** Wrench. Get back to the boat. Now.
> **MAB:** The Concord's here. Not asking. There's a carrier sitting on our
> berth and a commander on our deck reading me a requisition order with my own
> name spelled wrong.

*(Combat)*
> **VYRN:** Salvager, this is Commander Hale Vyrn, Concord carrier *Ardent*.
> There are eight Foundry raiders in your sky and one of you. Clear them and
> we'll talk about what I'm taking.
> **VYRN:** Yes. *Taking.* I'd rather lie to you after you've landed.

*(On completion)*
> **VYRN:** Good flying. Genuinely. Here's the order: your yard is
> nationalised, your hull is Concord property, and you are a Concord pilot as
> of nine minutes ago.
> **MAB:** Say nothing, Wrench. There's nothing to say to a man holding your
> ship.
> **VYRN:** Deckmaster Bode will get you a berth. Welcome to the war. I'm
> sorry it's the only thing I have to offer.

**ACT I ENDS.**

*(Get patched up at the town garage)*
> **MAB:** He can wait. There's a garage in town and they mend hulls for
> nothing. Go and be mended.
> **MAB:** They'll sell you a better shield too, if you're flush.

---

# ACT II — THE ARDENT

*You have a fleet now, which means you have a deck, a rank, and orders. The
act teaches fleet combat, surface warfare on two worlds, and ends by showing
the player what the Dominion actually crews its ships with.*

---

### II-1 · DECK OFFICER — *25 min*
**Zone:** Space (carrier) · **Objectives:** land on the pad → destroy 5 target drones → **drop a set of flares** → land on the pad

> **BODE:** Deckmaster Bode. I don't care where you learned to fly. On my deck
> there are three rules: under twenty kilometres an hour, nose to the chevrons, and
> when I say abort you abort.
> **BODE:** Refit pad's the lit one. Put it down, and I'll tell you what your
> ship is actually allowed to be.

*(After refit)*
> **BODE:** Better. Now: five drones off the bow. Kill them and come home. And
> pilot — you build your own hull here. Concord doesn't issue airframes to
> salvagers, it issues *materials*. Make something that doesn't embarrass me.

*(Drop a set of flares)*
> **BODE:** Now flares. One day a red light comes on and something's behind
> you that doesn't miss.
> **BODE:** Drop them early, or turn hard across it late. Do neither and
> I'll be hosing out your cockpit.

---

### II-2 · WOLFPACK — *30 min*
**Zone:** Space · **Objectives:** destroy 12 hostiles with the wing

> **VYRN:** First fleet action. You'll fly with two of mine. They're better
> than you and they'll say so.
> **VYRN:** Foundry pushes in packs and they don't break off — you'll never
> see one run. Note that. It matters later and I'd rather you worked it out
> yourself.

*(Halfway)*
> **MAB:** Wrench, I'm on the *Ardent*'s deck with a toolbox and no authority
> whatsoever. Your starboard engine's running eleven percent hot. Fly like
> you've got one less than you've got.

---

### II-3 · THE SPINDLE AMBUSH — *30 min*
**Zone:** Space (The Spindle) · **Objectives:** enter the Spindle → **try a ship tool on the rocks** → destroy 10 hostiles inside the cluster

> **VYRN:** They're using the Spindle as a shot trap. Rocks kill more of my
> pilots than guns do.
> **VYRN:** So we take the trap. In close, where their numbers stop being an
> advantage and start being a collision risk.

*(Try a ship tool on the rocks)*
> **MAB:** I put tools on the parts list. Beam, web, tether, pulse. Grab a rock
> and throw it, if you want to know what I was thinking.
> **MAB:** If you left the yard without one, that's a lesson too. Fly on.

*(On completion)*
> **MAB:** Sixteen hulls in those rocks now and eleven of them were theirs.
> I counted. Somebody should.

---

### II-4 · COLD YARD — *30 min*
**Zone:** Vessa (surface) · **Objectives:** **take the jump gate to Vessa** → **ask someone in town** → scan the lake site → destroy 8 saboteurs

> **BODE:** Vessa builds our hulls. Vessa's output is down forty percent and
> nobody can say why, so you're going to go and look with your own eyes.
> **BODE:** Snow storm all the way down. Visibility's a joke. Fly on
> instruments and don't trust the horizon.

*(At the site)*
> **MAB:** That's not subsidence. That's a cut. Somebody's been under the ice
> with charges for a month.
> **MAB:** Company on the surface — Wrench, they're *under* you, using the
> storm. Get low.

*(Take the jump gate off the bow to Vessa)*
> **BODE:** Violet ring off the bow. Fly into it, tell it Vessa. Beats an
> hour of looking at nothing.

*(Ask someone in town what they've heard)*
> **BODE:** Yard managers lie to me. Get out and talk to somebody who
> carries things for a living.

*(Back aboard)*
> **MAB:** Knocking, under the lake, at night. That's what they're all
> saying. Go and look.

---

### II-5 · ICE RUN — *30 min*
**Zone:** Vessa (surface) · **Objectives:** land → **ride the speeder to the beacon** → call the ship → escort the hauler *Grindstone* → survive 3 min

> **BODE:** Ore hauler *Grindstone*, full load, no escort until you. Get her
> out of the storm belt.
> **MAB:** Slow, fat and loud. Reminds me of the *Patience*. Try to keep this
> one too.

*(Set down and step out)*
> **GRINDSTONE:** Our beacon's iced over. Somebody has to go and kick it.
> There's no room to land by it.

*(Ride the speeder out to the beacon)*
> **MAB:** There's a speeder folded in your hold. I built it. It pulls left.

*(Call the ship and climb aboard)*
> **GRINDSTONE:** Beacon's lit. We see it. Coming to you, pilot.

---

### II-6 · SERIAL NUMBERS — *30 min*
**Zone:** Space · **Objectives:** destroy 6 hostiles → scan the wreckage

> **VYRN:** A Foundry flight went down intact enough to read. I want you to go
> and read it.

*(After the scan)*
> **VYRN:** …Pilot. Say nothing on an open channel. Come home.
> **MAB:** I've got the scan on my slate and I'm going to say it since he
> won't. There were bodies in those cockpits and they were the *same body*.
> Twelve of them. Same face, same hands, different wear on the gloves.
> **MAB:** Grown. They're growing pilots, Wrench.

**▶ CHOICE — the recording is in your hull. Vyrn wants it off the fleet channel.**
*Y — Put it on the fleet channel (sets `TOLD_FLEET`) · N — Keep Vyrn's silence*
> *(Y)* **VYRN:** …That's every cockpit in the fleet, pilot. Every one of them
> just heard what we're fighting. I'd have court-martialled anyone else. I'm
> going to need you too badly.
> *(Y)* **MAB:** Four pilots have asked to fly with you by name. I said you'd
> think about it.
> *(N)* **VYRN:** Thank you. I know what it costs to leave a thing like that
> alone.
> *(N)* **MAB:** He'll remember you kept it. Whether that's good depends on
> who he turns into.

*Consequence: III-2 flies with two more Concord pilots on your wing if you told
the fleet, and Vyrn brings up the batch numbers when you hail him afterwards.*

---

### II-7 · RING OF GOLD — *35 min*
**Zone:** Space (Titanhold ring) · **Objectives:** plant the listening post → survive 2 min → withdraw

> **VYRN:** Titanhold. The Ninth Foundry itself, behind four hundred
> kilometres of spinning gold that will take your ship apart a block at a
> time. We can't get a fleet in. We can get one pilot in.
> **VYRN:** Cross the band fast, plant the post, and cross back out. Anything
> longer than a few seconds inside the ring and you'll come home in pieces —
> if you come home.

*(In the ring)*
> **BODE:** You're in the band. Ship's shedding blocks. Go, go, go.

*(On completion)*
> **VYRN:** Post is live. We can hear the Foundry now.
> **VYRN:** Pilot — what we're hearing is a production schedule. Hulls and
> crews on the same line, same units, same lead time. They're not recruiting
> and they're not going to stop. Get some sleep.

**ACT II ENDS.**

---

# ACT III — THE VAT LEGION

*Industrial war. The act's job is escalation and reward: it ends with the
player stealing Mk III drive coils, which unlocks the third hardware tier and
its four active abilities for the rest of the campaign.*

---

### III-1 · FOUNDRY LIGHT — *30 min*
**Zone:** Titanhold (surface) · **Objectives:** **cut the supply railway** → **burn 5 fuel tanks** → destroy 10 supply hulls in the dust storm

> **VYRN:** Under the ring, in the storm, the Foundry runs its surface line.
> The dust is the only reason a strike is possible — they can't see you
> either.
> **BODE:** Sand'll scour your emitters. Come back with something to fix and
> I'll fix it. Come back with nothing to fix and I'll worry.

*(Cut the supply railway)*
> **VYRN:** Everything they build goes out by rail. Drop a pylon and the
> span goes with it.
> **MAB:** I've loaded you breaching rounds. Any gun you've got will do it.
> **BODE:** And they carry missiles down here. You'll hear the lock. Flares,
> then turn.

*(Burn the fuel depot)*
> **BODE:** Five tanks. Don't be close to the fifth.

---

### III-2 · BATCH 41 — *30 min*
**Zone:** Space (Korrath orbit) · **Objectives:** survive 4 min → destroy 14 hostiles

> **VYRN:** Korrath is the breadbasket. If Korrath burns, the Reach starves by
> winter, so this is the one we do not lose.
> **VYRN:** They've sent a full batch. Fourteen hulls, one batch number,
> Batch 41. They will not break off. They will not surrender. They will come
> at you until there are none of them left, because that is what they are
> *for*.

*(Late in the fight)*
> **MAB:** Wrench. One of them's broadcasting. No encryption, just… a number,
> over and over. Four-one-zero-nine.
> **MAB:** I don't think he's calling for help. I think that's all he's got to
> say.

*(If `TOLD_FLEET`, at the start of the fight)*
> **VYRN:** The four who asked for you are on your wing. They heard the
> recording. They know what they're shooting.

**▶ CHOICE — 4109 is broadcasting his number in the clear, on a channel you can open.**
*Y — Open the channel and answer him (sets `ANSWERED_NINE`) · N — Stay dark*
> *(Y)* **MAB:** …He stopped counting. He's still shooting at us. But he
> stopped counting.
> *(N)* **MAB:** Right. Dark. He'll run out of numbers eventually.

*Consequence: nothing changes in this fight — he keeps shooting. It changes who
turns up in V-1, and what Nine says to you for the rest of the war.*

---

### III-3 · THE QUIET CONTRACT — *30 min*
**Zone:** Emberfall (surface) · **Objectives:** scan three ember sites → survive 3 min

> **ASH:** Wrench. You gave me the recording and I've spent a year with it, so
> now I'm going to spend your fuel.
> **ASH:** Go to Emberfall. Fly low over the ash and *listen*. Not with
> instruments. With the hull. If your ship rings anywhere down there, I'm
> wrong about everything and we can all go home.

*(After the third site)*
> **ASH:** Nothing. Three sites, nothing, not one harmonic.
> **ASH:** Emberfall is not a burned world, Wrench. Burned worlds still sing —
> Emberfall *used to have a voice* and now there is a hole where it was, and
> holes do not occur naturally.
> **ASH:** Somebody played this world until it stopped.

---

### III-4 · ASHFALL — *30 min*
**Zone:** Emberfall (surface) · **Objectives:** reach the last shrine → **cross the hot ground by jetpack** → fetch Sixth of Cinder on foot → escort Ash to the cloud top

> **ASH:** There was a listener who wouldn't leave. Sixth of Cinder. He's been
> down there four years in a shrine with an oxygen plant and a harp.
> **ASH:** I'm flying in with you. Don't argue, my hull is worse than yours
> and I'm going anyway.

*(At the shrine)*
> **ASH:** …He's here. He's been transcribing the silence. Four years of
> notation and every page is empty staves, dated.
> **ASH:** Get us up. Both of us. Please.

*(Land, step out and try the jetpack)*
> **ASH:** The ground here burns through boots. There's a pack on your suit.
> Go over it, not across it.

*(Bring him back to the ship)*
> **ASH:** He's been transcribing the silence. Four years of notation and
> every page is empty staves, dated.

---

### III-5 · THE COIL YARDS — *35 min*
**Zone:** Space (Titanhold approach) · **Objectives:** destroy 8 escorts → retrieve the coil pallet → return to the carrier
**REWARD: Mk III hardware unlocked**

> **MAB:** Right. My turn to have an idea, and it's a theft.
> **MAB:** The Foundry ships its own drive coils out past the ring on
> unarmoured pallets. Third-generation coils, Wrench. The stuff they put in
> the hulls that keep beating us.
> **MAB:** You take the escorts off, I'll cut the pallet loose, and tonight I
> retool our whole line.

*(On retrieval)*
> **MAB:** Got it. Got it, got it — Bode, clear me a bay, I'm going to be
> unbearable for about six hours.

*(On landing)*
> **MAB:** Listen to me carefully, because this is the good part. Mark three
> isn't a bigger number. It's *different hardware*.
> **MAB:** Third-gen engines have blink coils: you can jump the hull seventy
> metres forward, instantly, out of a gun line. Third-gen jets have a crossed
> gyro — you can flip the nose one-eighty and keep every bit of your velocity.
> Third-gen guns hold a charge, so you can sit on the trigger and throw one
> bolt worth three. Third-gen plate detonates when it finally breaks, and
> takes whoever broke it with it.
> **MAB:** It's all in the shipyard now. Go build something frightening.

**Design note:** from here the shipyard offers Mk III on every block, the
palette shows the tier, and `Campaign` raises the tier cap permanently in the
save file. The next mission is the tutorial for it.

---

### III-6 · BLINK TRIALS — *25 min*
**Zone:** Space (Shatter Field) · **Objectives:** fly the gate course → destroy 8 drones

> **BODE:** Nobody flies new hardware into a war without breaking it in on my
> range first. That's rule four. I've added a rule four.
> **BODE:** Course is laid through the rocks. Use the coils — blink the gaps
> instead of turning into them. And pilot: a blink puts you where your nose
> was pointing. Point it somewhere survivable.

*(On completion)*
> **BODE:** Huh. You're going to live longer than I thought.

---

### III-7 · NINTH FOUNDRY — *40 min*
**Zone:** Space (Titanhold ring) → Titanhold (surface) · **Objectives:** cross the ring → destroy 12 hostiles → break the cruiser ***Tithe*** (a warship: two generators, then the reactor; the frigate *Steadfast* trades fire with her and patches you up) → descend → destroy the **Foundry battery** (a capital hull: engines, shields, plate, cannons, all shootable) under its guard → **bring down the 4 stacks**

> *(At the cruiser)* **VYRN:** That cruiser holds the hole shut. Steadfast is
> alongside her and losing. Two generators first, then her back opens up.
> **VYRN:** You take hits, tuck in under Steadfast. Her crews will patch you. Go.

> *(At the battery)* **BODE:** That's not a gun line, that's a ship that forgot
> to leave. Engines first, then the plate, then the battery.

> **VYRN:** Everything we have, one hole in the band, one pass. If it works we
> set the Foundry's output back a year. If it doesn't, we've lost the fleet
> for nothing and I will have earned that.
> **KAST:** *(open channel)* Concord hulls in my ring. Admiral Domine Kast.
> You have brought forty ships to a factory, which is a category error.
> **KAST:** I will replace every unit you destroy today inside a fortnight.
> Can you say the same about your pilots? No? Then we are not fighting the
> same war, and mine is the one that ends.

*(On completion)*
> **VYRN:** Installation's gone. We did it. Nineteen of ours didn't come back.
> **VYRN:** And pilot — he's right, that's the thing. He's *right*. We can't
> out-build them. So the Concord is going to stop trying, and start looking
> for something else, and I want you to remember that I told you it made me
> sick.

**ACT III ENDS.**

*(Bring down the Foundry's stacks)*
> **VYRN:** The guns are out. Now the furnaces. Four stacks. Put them on the
> ground.

---

# ACT IV — THE HOLLOW CHOIR

*The mystical act. Lumen Vash, the singing world, whose cloud band inverts
gravity — climb into it and it throws you upward. The act's job is wonder,
then the moral break: the Concord's "something else" is silence, and you are
ordered to help.*

---

### IV-1 · A SOUND LIKE WEATHER — *30 min*
**Zone:** Space → Lumen Vash · **Objectives:** reach Lumen Vash → descend through the aurora band

> **ASH:** There's one left. One world the Choir still has, and I'm going to
> break every oath I have and take you into it, because you've seen the
> recording and I need someone with a *gun* who has seen the recording.
> **ASH:** Lumen Vash. When you hit the band, your hull will stop falling.
> Don't fight it. Fighting it is how the Choir loses pilots.

*(In the band — gravity inverts)*
> **ASH:** There. Feel it? Below the deck the world pulls you down like any
> honest planet. *Inside* the deck it pushes you **up**.
> **ASH:** Nobody knows why. Four hundred years of instruments and the best
> paper on it is titled "Observations". That is what the sacred actually
> looks like, Wrench: a thing that is definitely happening and nobody can
> tell you why.

---

### IV-2 · THE SINGING FLOOR — *30 min*
**Zone:** Lumen Vash (surface) · **Objectives:** scan four resonance nodes in sequence → land and stand on the floor

> **ORRIN:** I am Orrin Kell, First Voice. You are the salvager with the loud
> hull. Ash has told me things about you that are not in your file, which is
> how I know she likes you.
> **ORRIN:** Fly my floor. Four nodes, in order. Slowly. You are not
> collecting data; the floor is *reading your ship*.

*(On completion)*
> **ORRIN:** Your hull is honest. Badly balanced, thrust off the mass line,
> and honest. The floor heard a shipwright, not a soldier.
> **ORRIN:** Good. A soldier would be no use to me at all.

*(Land, and stand on the floor yourself)*
> **ORRIN:** Now without the ship. Put your feet on it. It will not mind the
> boots.

---

### IV-3 · WHAT THE CHOIR WANTS — *30 min*
**Zone:** Lumen Vash (surface) · **Objectives:** defend the tuning array 4 min

> **ORRIN:** There are Concord ships in my sky today. Inspectors. They have
> not asked permission and they are carrying survey instruments I recognise,
> because I helped design them, forty years ago, for a peaceful purpose.
> **ORRIN:** They are measuring my world's fundamental. There is exactly one
> reason to measure a fundamental you do not intend to play.
> **ASH:** Wrench. Your own fleet. I know. Decide fast.

*(On completion)*
> **VYRN:** *(private)* Pilot, I'm going to log that as a navigation error
> and you're going to let me. Once.

---

### IV-4 · THE SHAPE OF A SHIP — *30 min*
**Zone:** Lumen Vash (surface) · **Objectives:** *(shipyard gate: a resonant hull)* fly the resonance run → survive 3 min
**Gate:** launch with at least 3 Mk III blocks and a thrust line within 0.25 of the mass line

> **ORRIN:** Now I ask for the thing I cannot do. I need a hull built to a
> shape, and I have no yard, no coils, and no pilots left who can weld.
> **ORRIN:** Third-generation hardware, at least three pieces. Thrust centroid
> on the mass line — *on* it, not near it. The shipyard will show you both
> markers; put one inside the other.
> **MAB:** He's describing a ship that flies straight, Wrench. Which is what
> I've been telling you to build since you were nineteen. Vindication tastes
> like nothing at all, it turns out.

*(On the resonance run)*
> **ORRIN:** Listen — that's the world answering a *shape*. Not you. Never
> you. This is not a gift for the worthy, it is an interface, and you have
> finally built a plug that fits it.

---

### IV-5 · VEL TIDE — *30 min*
**Zone:** Lumen Vash (surface) · **Objectives:** survive the tide 4 min → climb above the band

> **ORRIN:** Tide's coming. When the fundamental peaks, the band stops being
> polite about which way is up.
> **ORRIN:** Stay under the deck or above it. In the middle you are a coin in
> a jar.

---

### IV-6 · THE SECOND VOICE — *35 min*
**Zone:** Space · **Objectives:** reach the far marker → scan the Quiet → return to Lumen Vash

> **ORRIN:** There is a thing the Choir does not teach outsiders and I am
> about to, because the alternative is dying with it.
> **ORRIN:** Lumen Vash has a twin. **Umbra Vash.** Same mass, same crust,
> same fundamental — and it has been Quiet since before the Choir had a name.
> We assumed it was born that way.
> **ORRIN:** Since Ash played me Emberfall, I have stopped assuming.

*(On the scan)*
> **ASH:** Confirmed. Umbra Vash reads exactly like Emberfall. Identical
> hole, identical shape, four hundred years older.
> **ORRIN:** Then someone did this before. And the Dominion did not invent
> the Instrument. They *found* it.

---

### IV-7 · SILENCE DOCTRINE — *35 min*
**Zone:** Lumen Vash · **Objectives:** descend, and choose.
*If you refuse:* get between them and the Choir → destroy 10 Concord hostiles → escape to space.
*If you fly it:* hold the sky 75 s while the Instrument plays, against the Foundry → listen → escape to space

> **VYRN:** Pilot. Orders, and I'm going to read them to you myself because
> you deserve to hear them in a voice you know.
> **VYRN:** The Concord has located the Dominion's Instrument. We cannot take
> it. We *can* use its principle. Lumen Vash's fundamental has been measured
> and modelled, and command has authorised a demonstration.
> **VYRN:** We are going to silence the Choir's world. Once. To show Kast we
> can do it to his.
> **VYRN:** You're assigned to the escort. I need you to say yes so that I can
> stop thinking about it.

**▶ CHOICE — the silencing flight is forming up. Vyrn needs you on its wing.**
*Y — Fly the escort (sets `FLEW_ESCORT`) · N — Break off. Not this one.*
> *(Y)* **VYRN:** …Thank you. I wanted you to say no. I want that on a record
> somewhere.
> *(Y)* **ASH:** Wrench? You're on the wrong side of them. Wrench, you're
> flying the wrong way.
> *(N)* **MAB:** That's not the heading they gave you. Good.

*(If you flew it)*
> **KAST:** You have built one of mine. I should like it back, Commander.
> **ORRIN:** Shipwright. I can hear your engine from the floor. Everyone down
> here knows whose it is.
> **ORRIN:** …The south floor has stopped.
> **VYRN:** Cut it. That's enough. All stations, cut it, I can hear it from
> here. CUT IT.
> **VYRN:** Ninety seconds. A quarter of a world. Command wants a name on the
> log and it won't be a commander's. It's yours. I signed it.
> **VYRN:** They'll be coming for the salvager who did it. So will Kast. Run,
> Wrench. That's the only decent order I've given you.

**▶ CHOICE — (only if you broke off) how do you refuse?**
*Y — Tell him no, on his own channel (sets `REFUSED_OPENLY`) · N — Say nothing. Go dark.*
> *(Y)* **VYRN:** …No. Right. No. Then I'm going to do my job, pilot, and I'd
> like you to be very good at yours.
> *(Y)* **MAB:** He heard you. Whatever happens next, he heard you say it.
> *(N)* **VYRN:** Nothing? …Fine. I'll take nothing. Nothing means yes on a
> warship.
> *(N)* **MAB:** You're going to break his heart from the inside. I'd have
> done the same. Doesn't make it kind.

*Both roads end with the Concord hunting you: for refusing, or as the name on
the log. Going along costs Lumen Vash its south floor, and the Choir remembers
in V-2, VI-6 (two hulls fewer on your side) and VI-7. If you refused, Vyrn's
wing remembers how in V-1 and VI-3.*

*(The player fights)*
> **VYRN:** …Ah.
> **VYRN:** All stations, the salvager has gone rogue over Lumen Vash. Engage.
> **VYRN:** *(private)* I hope you're faster than my wing. I trained them
> badly on purpose. Don't come back here, Wrench.
> **MAB:** I'm off the *Ardent* with two crates and your spare coils. Bode
> looked the other way so hard he sprained something.
> **MAB:** Where are we going?

**ACT IV ENDS.**

---

# ACT V — THE QUIET

*Hunted by both fleets. The act's job is dread and the walk on a dead world:
Umbra Vash has heavy gravity, a black sky, and **no weather at all** — after
four acts of storms, the absence is the set piece.*

---

### V-1 · DESERTER — *30 min*
**Zone:** Space · **Objectives:** survive 4 min → reach the Graveyard

> **MAB:** Two fleets want us and neither one will take a prisoner, which at
> least simplifies the day.
> **MAB:** Run for the Graveyard. It's the only sky in the Reach where I know
> every rock by name.

*(Mid-flight — if `REFUSED_OPENLY`)*
> **MAB:** Vyrn's wing is behind us and they are not closing as fast as they
> could be. I'm going to remember that about him. It won't be enough.

*(Mid-flight — if `FLEW_ESCORT`; one more gunship in the pursuit)*
> **MAB:** You did what he asked and he's still behind us. Next time somebody
> tells you an order will keep you safe, remember the view.

*(Mid-flight — if you went dark; one more gunship in the pursuit)*
> **MAB:** Vyrn's wing is behind us and they are closing like they mean it.
> You went dark on him. He's taken it to heart. I'd have liked the other
> version.

*(If `ANSWERED_NINE` — two Legion hulls appear on your side, months early)*
> **NINE:** This is four-one-zero-nine. I am not supposed to be here. Two of
> us are not supposed to be here.
> **MAB:** …The one that was counting. He remembered the channel.

---

### V-2 · UMBRA VASH — *30 min*
**Zone:** Umbra Vash (surface) · **Objectives:** descend to the surface → reach the first marker → land → **walk to the standing stone** → climb back aboard

*(If `FLEW_ESCORT`)*
> **ORRIN:** You held the sky while a quarter of my world stopped. I am
> speaking to you because you are the only ship I have. Go and stand in the
> rest of it.

> **ORRIN:** You will feel it before your instruments say anything. Umbra Vash
> is heavy — nearly twice Lumen's pull — and it has no weather.
> **ORRIN:** Understand what that means. Weather is a world *doing* something.
> Down there nothing is being done. The sky is black at noon and the air does
> not move and your hull will be the loudest object on the planet.

*(On landing)*
> **MAB:** …Wrench, say something. Anything. Key the mic so I know the
> channel's live.
> **MAB:** Right. Right. It's just quiet. It's just a quiet planet.

*(Walk to the standing stone)*
> **ORRIN:** Out of the ship. There is a stone. Every First Voice has walked
> to it, and none of us has said a word there.

*(Back aboard)*
> **MAB:** I could hear your boots. That's all there was. Just your boots.

---

### V-3 · THE INSTRUMENT — *35 min*
**Zone:** Umbra Vash (surface) · **Objectives:** scan three sites → **blast the ground open** → destroy 8 guards → withdraw

> **ORRIN:** Find it. It will not look like a weapon. It will look like a
> instrument, because that is what it is — the Dominion only supplied the
> power.

*(On the third site)*
> **ORRIN:** There. That is not Dominion work. That is not anyone's work that
> I have a word for.
> **ORRIN:** It has been on this world for four hundred years, and it is still
> playing. That is why Umbra Vash never came back. It was never switched off.

*(Blast it out of the ground)*
> **MAB:** Most of it's buried. You've got guns. Dig.

---

### V-4 · GROWN, NOT BORN — *30 min*
**Zone:** Space · **Objectives:** make the rendezvous at The Spindle → escort the defector flight home → destroy 8 pursuers

> **NINE:** This is — this is Legion four-one-zero-nine. Batch forty-one. I am
> transmitting in the clear because I do not know how to do it any other way.
> *(if `ANSWERED_NINE`)* **NINE:** You answered me over Korrath. I have
> thought about it for seven months, which is the longest I have thought about
> anything.
> **NINE:** You put a world on an open channel. Over Lumen Vash. Fourteen of
> us heard it in our cockpits and eleven of us are still flying and we are
> *leaving*.
> *(otherwise)* **MAB:** Four-one-zero-nine. That's the one that was counting.
> *(if `ANSWERED_NINE`)* **MAB:** Four-one-zero-nine. He came back for the
> Graveyard run and I never said thank you. Tell him. No — you can't. I'll
> tell him.
> **NINE:** They are shooting at us now. I did not know they would do that. I
> assumed we would simply be recalled.

*(On completion)*
> **NINE:** Six of us. Six out of fourteen. I have never had to decide
> anything before and my first decision cost eight lives.
> **MAB:** Yeah. Welcome to it, kid. That's the whole job.

---

### V-5 · OLD WRENCH — *30 min*
**Zone:** Space (The Graveyard) · **Objectives:** **rob the Korrath bank of the yard's own money** and lose the law → retrieve the yard tools → survive 3 min → return

> **MAB:** If we're going to build a fleet out of scrap, I need my own tools,
> and my own tools are in a locker on a dreadnought with a beacon that has
> been telling the Foundry where we are for four years.
> **MAB:** So this is going to be loud.

*(Take the yard's money back from the bank)*
> **MAB:** Walk in, crack it, walk out. Then lose whoever comes. I never
> thought I'd say that to you.

*(Back aboard)*
> **MAB:** Thirty years of invoices, paid. Don't tell Ash.

---

### V-6 · THE FOUNDRY'S DAUGHTER — *35 min*
**Zone:** Space (Titanhold approach) · **Objectives:** reach the rendezvous → escort Ireth out → destroy 10 pursuers

> **IRETH:** My name is Savan Ireth. I am the chief engineer of the Instrument
> programme. I am transmitting on a Choir frequency because I no longer have
> anyone else to transmit to.
> **IRETH:** I was told it was a deterrent. I wrote the power curves. I ended
> a war two years early and I have the citation.
> **IRETH:** Last month I read the Emberfall survey. There are four hundred
> thousand people living on a world that will never have weather again, and
> their children are being born into a silence I *calculated*.
> **IRETH:** Kast has ordered the Instrument moved to Lumen Vash. I can tell
> you how to break it. Come and get me.

*(On completion)*
> **ASH:** You built the thing that killed Emberfall.
> **IRETH:** Yes.
> **ASH:** …Sit down, engineer. There's tea. We're going to be very polite to
> each other and it's going to be unbearable and then we're going to work.

**▶ CHOICE — Ireth knows the Instrument. Ash wants her nowhere near the Choir's work.**
*Y — Give Ireth the bridge (sets `IRETH_TRUSTED`) · N — Keep her in the shipyard, under Mab (sets `IRETH_CONFINED`)*
> *(Y)* **ASH:** …Fine. Fine. If she lies to us I'll know, and I'll be
> unbearable about it.
> *(Y)* **IRETH:** I won't lie. I'm too tired to be clever any more. Give me
> the anchor telemetry.
> *(N)* **IRETH:** The shipyard. Yes. That's fair. I'd have put me somewhere
> with fewer tools.
> *(N)* **MAB:** She can hold a welder, I'll say that. Doesn't talk. Suits me.

*Consequence: trusted, Ireth pulls two anchors' load off the Instrument before
VI-5 (four to destroy instead of six). Confined, she welds chorus hulls in VI-1
and Mab says so.*

---

### V-7 · TWO FLEETS, ONE SKY — *40 min*
**Zone:** Space (carrier) · **Objectives:** survive 5 min → destroy 12 hostiles, half of them Concord → break the Foundry cruiser ***Verdict***, who has been trading broadsides with the Concord's *Constancy* since you launched → hold the deck

> **MAB:** Both of them. At once. Concord from the star side, Foundry off the
> belt line, and this rusted deck in the middle with everything we own on it.
> **KAST:** Shipwright. Domine Kast. You have my engineer and a Concord
> warrant, and I am going to solve both problems with the same ordnance.
> **VYRN:** Kast, this is *Ardent*. Stand off. That deck is mine to burn.
> **KAST:** Then we agree on something at last, Commander, which is that it
> burns.
> **MAB:** They're shooting at each other. They're actually shooting at each
> other. Wrench — *fly*.

*(At the cruiser)*
> **MAB:** The Concord's pulling its fighters. That Foundry cruiser isn't
> pulling anything. Generators, then the reactor.
> **BODE:** This is Bode, on Constancy. I've got a deck and a welder. I don't
> have opinions. Fly slow alongside and you'll get fixed.

*(On completion)*
> **NINE:** Both fleets are withdrawing. I have never seen a withdrawal. I did
> not know ships could be *told* to stop.
> **ORRIN:** They have stopped because they have both worked out where the
> Instrument is going, and neither of them intends to be second to it.
> **ORRIN:** Which means we have about a week. Build, shipwright.

**ACT V ENDS.**

---

# ACT VI — RESONANCE

*The finale. Four set pieces, then the two-part ending: break the Instrument
on a dead world, then hold a sky over a living one long enough for the Choir
to do the thing nobody has ever done — put a voice back.*

---

### VI-1 · THE CHORUS FLEET — *35 min*
**Zone:** Space · **Objectives:** escort the chorus hulls → destroy 12 hostiles

> **MAB:** Nine hulls. Built in eleven days out of a dreadnought's bones, my
> tools, stolen coils and a monk's geometry. They're the ugliest ships in the
> Reach and every one of them rings.
> **IRETH:** They will also all fail structurally within forty flight hours.
> I want that on the record.
> *(if `IRETH_CONFINED`)* **MAB:** She welded four of them herself. Doesn't
> talk. Best hands I've had in the bay since mine.
> **MAB:** Noted, engineer. Get in one.

---

### VI-2 · TITANHOLD FALLS — *40 min*
**Zone:** Titanhold (ring → surface) · **Objectives:** cross the ring → destroy 15 hostiles → **bring down the 8 vats**

> **IRETH:** The vats are on the surface line, under the storm. If we destroy
> the line, no more batches. Ever.
> **NINE:** …
> **NINE:** There are eleven thousand in the tanks. None of them have been
> woken. None of them have been named.
> **IRETH:** Yes.
> **NINE:** Then do it while they are still nothing. Do not make them choose
> anything. I would not wish the choosing on them.
> **MAB:** Kid —
> **NINE:** I am flying the strike. I have thought about it for the whole
> approach, which is longer than anyone thought about making me.

*(Bring down the vat line)*
> **NINE:** That is where I am from. Eight tanks. Please be quick.

---

### VI-3 · ARDENT — *40 min*
**Zone:** Space · **Objectives:** destroy 14 escorts (10 if `REFUSED_OPENLY`) → **disable the Ardent** herself (a warship at full size: a shield generator on each flank, then three engines; five turrets) → **dock with her** → on foot: throw the couplings in the engine room and the crew cabins → through the long hall and up to the bridge, to Vyrn

**Aboard** (`Interior.cs`): docking bay, aft corridor, junction (engine room to port, cabins to starboard), a bulkhead that stays shut without power, forward corridor, the long hall, the stair, the bridge. Eight guards with stunners, six if `REFUSED_OPENLY`. Nobody dies: two stuns put a guard down, five put you back beside your ship.

> *(As the Ardent comes about)* **VYRN:** She's coming about. Take the engines,
> shipwright. I'd rather she drifted than burned.
> **MAB:** Shield generators, two of them, one each flank. Pop those and the
> engines are just engines.

> **VYRN:** You're coming for my ship.
> **VYRN:** Of course you are. I took yours.
> **VYRN:** I'm not going to make a speech. I ran the numbers eleven ways and
> the war is lost in all of them unless the Reach stops out-building each
> other's dead, and I could not find a way to say that in an order.
> **VYRN:** Come aboard. I'll be on the bridge. My wing will fight you and
> they will mean it — they're good people and I lied to them.

*(As the fight opens — if `REFUSED_OPENLY`, ten escorts instead of fourteen)*
> **VYRN:** Four of my wing have stood down. I told them what you told me
> over Lumen Vash. They believed you before they believed me. I'm not sure
> what that makes me.

*(If `FLEW_ESCORT`)*
> **VYRN:** My whole wing is up. They think you silenced a quarter of Lumen
> Vash. I signed the paper that says so.

*(Otherwise)*
> **VYRN:** My whole wing is up. I told them you went dark on me, and they
> took it personally. So did I. For about a week. Then I ran the numbers
> again.

*(Dock with the Ardent)*
> **VYRN:** My bay is open. Follow the lights. I have sent the deck crew home.
> **MAB:** You're walking in there? Fine. Stunner only. They're Concord, not
> batch.

*(Throw both couplings)*
> **VYRN:** I told my marines to stand down. Some of them think you are making
> me say it.
> **MAB:** Forward bulkhead's dead without power. Two couplings, engine room
> and cabins, either side of the junction.

*(Reach the bridge)*
> **MAB:** That's the bulkhead. Straight on, through the hall, up the stair.

*(If `REFUSED_OPENLY`)*
> **VYRN:** Half the hall guard has walked off post. They heard about Lumen
> Vash too.

*(Otherwise)*
> **VYRN:** The hall guard is still at its post. I trained them. I'm sorry.

*(On the bridge, in person)*
> **VYRN:** No one on this deck will shoot. I gave that order twice, so they
> would believe it.

*(On completion, face to face)*
> **VYRN:** You came in on foot. Good. I would have hated to say this to a
> hull.
> **VYRN:** Deck's yours. The *Ardent* is yours, technically, since I'm under
> arrest by my own hand.
> **VYRN:** One condition, shipwright, and it isn't binding: when you break
> that Instrument, break it in a way that can't be rebuilt. Not for the Choir.
> For the next commander who gets handed the same arithmetic I was.

---

### VI-4 · THE LONG DESCENT — *35 min*
**Zone:** Umbra Vash (surface) · **Objectives:** descend under fire → reach the Instrument → survive 4 min

> **IRETH:** Full power on the Instrument and it is *loud* in every register
> your hull can feel. Your blocks will resonate. Some of them will fail.
> **ORRIN:** Fly it anyway. Four hundred years, shipwright. Four hundred years
> of a world screaming at a frequency nobody could hear, and every one of my
> order walked past it calling it a natural silence.
> **ORRIN:** We were wrong for four centuries. Today is the correction.

---

### VI-5 · THE QUIET MADE LOUD — *40 min*
**Zone:** Umbra Vash (surface) · **Objectives:** destroy the Instrument's anchors (4 if `IRETH_TRUSTED`, else 6) → destroy 8 guards → **bring down Kast's flagship**, the battleship ***Inventory*** (three generators, then the reactor on her back; the chorus hull *Chorus Three* holds beside her and mends you) → destroy the Instrument

> *(The flagship)* **KAST:** My flagship, shipwright. The Inventory. Three
> generators, one reactor, and a crew I will not have to replace.
> **NINE:** He is wrong about the crew. I have seen the manifest. Take the
> generators and the reactor has nothing over it.
> **MAB:** Chorus Three's holding beside her. She's mostly weld. Tuck in close
> and they'll weld you too.

> **KAST:** Shipwright. I am on the surface. I do not usually come down.
> **KAST:** You have cost me a foundry, a fleet and eleven thousand units, and
> I want you to understand that I am not angry, because anger is for people
> who have run out of inventory.
> **KAST:** I have one instrument left. It will silence this world's twin
> before you can stop it, and the Choir will end, and I will go back to
> building.

*(At the anchors — if `IRETH_TRUSTED`, four anchors instead of six)*
> **IRETH:** I pulled two anchors' worth of load off its spine last night,
> from the bridge. Four left. I said I'd be useful.

*(Otherwise)*
> **IRETH:** Six anchors. I could have told you where to cut two of them from
> the bridge. You put me in a shipyard. Six.

*(On the final anchor)*
> **IRETH:** Anchors are down — Wrench, the Instrument is *unsupported*, it's
> holding its own note by force. Hit it now and it tears itself apart.
> **IRETH:** And for the record: I built the power curve. You're about to
> destroy the only copy. Thank you.

*(On completion)*
> **ORRIN:** …Listen.
> **ORRIN:** That's Umbra Vash. That's a fundamental where there was a hole.
> It is two notes and they are badly out of tune and it is the first sound
> this world has made since before my order existed.
> **ASH:** It's going to take a century to come back properly. Weather first,
> then the tide.
> **ASH:** I'll be dead. That's fine. That's the *point* — you don't listen to
> a world for your own lifetime.

---

### VI-6 · ONE WORLD SINGS — *40 min*
**Zone:** Lumen Vash · **Objectives:** hold the sky 6 min → destroy 14 hostiles → survive the tide

> **ORRIN:** Kast's last instrument is over Lumen Vash and it is already
> playing. The Choir is going to try to re-tune a world while it is being
> silenced, which has never been attempted because it is obviously insane.
> **ORRIN:** We need six minutes. Give me a sky for six minutes, shipwright.
> *(if `FLEW_ESCORT`)* **ORRIN:** Two hulls fewer than I promised. Their crews
> were from the south floor. You will understand if I do not explain it to you.
> **NINE:** Four-one-zero-nine, forming on your wing. I have decided this one
> too.
> **MAB:** Everything we ever built is up here, Wrench. Every hull, every
> weld, thirty years of my hands and about nine months of yours.
> **MAB:** Fly it like the whole thing depends on your engine placement.
> Because — and I cannot stress this enough — it does.

**▶ CHOICE — the ending. Kast's last Instrument is intact in the band. Ireth
says the Choir could play it to heal a world. Vyrn asked you to break it for good.**
*Y — Keep it. Give it to the Choir. (sets `KEPT_INSTRUMENT`) · N — Break it so it
can't be rebuilt. (sets `BROKE_INSTRUMENT`)*
> *(Y)* **ORRIN:** …You are handing a monastery a weapon. I want you to
> understand that I understand that.
> *(Y)* **IRETH:** It's not a weapon in the band. In the band it's a tuning
> fork the size of a city. Emberfall first. Then the twin.
> *(Y)* **VYRN:** Noted, shipwright. I asked. You decided. That's the right
> order.
> *(N)* **IRETH:** …All right. All right. There's a power curve in my head and
> nowhere left to put it. Good.
> *(N)* **ORRIN:** A century of weather, then. The slow way. The Choir has
> always been good at slow.
> *(N)* **VYRN:** Thank you. The next commander will never know what you did
> for him. That's how you'll know it worked.

*(On completion)*
> **ORRIN:** Tide's holding. Tide's *holding*. The world is answering with a
> voice that is not its own and it does not appear to mind.
> **ORRIN:** Stand down, shipwright. Lumen Vash sings.

---

### VI-7 · SHIPWRIGHT — *20 min*
**Zone:** Space · **Objectives:** swing past the yard → fly home → land at the carrier

> **MAB:** No contacts. Anywhere. I've had the scope on full for an hour and
> there is nothing in this sky that wants to kill us, and I don't know what to
> do with my hands.
> **MAB:** Swing past the Graveyard first. I want to see it with nobody
> shooting at it.

*(On the way home — the ending you chose)*
> *(`KEPT_INSTRUMENT` — THE TUNING FORK)* **ASH:** Emberfall's first cloud came
> up this morning. Nobody's told the ash it isn't weather yet.
> *(`KEPT_INSTRUMENT`)* **ORRIN:** The Choir has an Instrument and a rule about
> it, written last night, in a hand that was shaking. The rule is one word.
> "Never."
> *(`BROKE_INSTRUMENT` — THE LONG WEATHER)* **ASH:** Emberfall's still quiet.
> It'll be quiet when I die. I've put that in writing so the next listener
> doesn't have to make peace with it alone.
> *(`BROKE_INSTRUMENT`)* **VYRN:** The arithmetic's different now, shipwright.
> Nobody can silence a world. They'll have to out-build each other the old
> way, and they'll hate it.
> *(`FLEW_ESCORT`)* **ORRIN:** The south floor came back last night, a semitone
> flat. We are leaving it that way. So that it is remembered.
> *(`ANSWERED_NINE`)* **NINE:** Mab has offered me a bunk at the yard. I asked
> what a bunk was for and she said sleeping, and I said I knew that, and she
> said then why ask.
> *(otherwise)* **NINE:** I am going back to the Spindle. Five of us. We are
> going to find out what a batch does when nobody is shooting at it.

> **MAB:** Come home. Slow. Under twenty an hour.
> **MAB:** Then we're going to open the yard back up, and this time it's
> going to have both our names on it, spelled right.
> *(`KEPT_INSTRUMENT`)* **MAB:** And a third line under them, small, for the day
> Emberfall rains. Ash says a century. I say the sign can wait.
> *(`IRETH_TRUSTED`)* **IRETH:** I'm staying. If that's allowed. I'd like to
> build something that doesn't do anything to anyone.
> **MAB:** What do you want to build?

**END OF CAMPAIGN.** The story menu names the ending you chose.

---

## 5. THEMES, AND WHAT THE MECHANICS ARE SAYING

- **Your blueprint is the ritual.** The Choir's gate mission (IV-4) is the
  thesis: the sacred is reachable only through good engineering, and the
  balance markers the shipyard has always drawn are the liturgy. No character
  ever gains a power. The *ship* does.
- **Industry versus people.** Kast can replace every unit he loses; Vyrn
  cannot. The Vat-Legion is the argument made flesh, and Nine is the argument
  losing. The game never lets you save the eleven thousand in the tanks —
  VI-2 is deliberately the ugliest thing the player does, and Nine is the one
  who insists on it.
- **"You never die, only stranded"** is the story's ethic, not just a rule.
  The Core doesn't break. You lose engines, plating, guns, and you keep
  flying. Both fleets are built on people who *are* expendable; the player
  character is the one thing in the Reach that can't be written off.
- **Silence as the horror.** The game spends four acts teaching the player
  that every world has weather. Umbra Vash has none. The set piece is that
  nothing happens.

---

## 6. INTERACTIVE CAST & CHOICES

The cast are *presences*, not just voices. Each named character has a post in
the world, and you can key the channel to them with **Tab** (a HAIL button on
phones) from within about 170 m. Wrench never speaks, so a hail is a nudge:
they talk, you listen. Each has a handful of optional topics per act — lore the
missions don't stop to deliver — heard once each, then a short brush-off. They
also volunteer lines in reaction to what you just did: losing a block, being
stranded, dropping into a world, sitting still on Umbra Vash, your fifth kill.
Once per mission each, so the channel never nags.

| Who | Where to find them |
|---|---|
| **Mab** | The carrier deck, every mission. In I-4 she *is* the *Patience* — hail the tug. |
| **Bode** | The *Ardent*'s deck, Acts II–IV. |
| **Vyrn** | The *Ardent*'s deck, Acts II–IV. |
| **Ash** | Their listening array in Korrath's clouds (I-5, I-6; a lit beacon marks it), then the carrier. Flies with you in III-4 — hail the ship. |
| **Orrin** | His floor on Lumen Vash, from IV-2 on. He never comes up. |
| **Nine** | A Legion hull on your wing from V-5 to the end — he follows you through cloud shells. The defector flight in V-4 is him too. Nine's hull is the batch hull: every Legion ship is the same shape. |
| **Ireth** | The escort in V-6, then the carrier from V-7. In VI-1 she is in chorus three. |
| **Grindstone** | The hauler in II-5. One line, because that's who she is. |

Any ordinary wingman can be hailed too, in story or Free Flight: they answer
with a callsign (*Ardent Two*, *Chorus Four*, *Wing One*) and take an order —
**engage at will**, or **form on me** (hold formation, fire only at what comes
close).

**Choices.** Six hinges, each a thing you *do* with a channel, never a line
you say — Y opens it, N doesn't, and silence counts as N, which is in
character. Every choice sets a flag that a later mission reads, and every flag
changes the *play* of something, not just a line: extra pilots on your wing,
a weaker pursuit, four anchors instead of six. There are no false choices
(a flag nothing reads would fail the validator).

| Mission | The decision | What it changes |
|---|---|---|
| II-6 | Put the vat recording on the fleet channel, or keep Vyrn's silence | `TOLD_FLEET`: +2 allies through III-2; Vyrn's hail topic |
| III-2 | Answer 4109 in the clear, or stay dark | `ANSWERED_NINE`: two Legion hulls defect to your side in V-1; Nine's lines in V-4, VI-7 and when hailed |
| IV-7 | Fly the escort that silences Lumen Vash, or break off | `FLEW_ESCORT`: a different mission from there on; V-1's pursuit at full strength; two Choir hulls fewer in VI-6; Orrin's lines in V-2 and VI-7 |
| IV-7 | If you broke off: refuse Vyrn to his face, or go dark | `REFUSED_OPENLY`: V-1's pursuit is one gunship lighter; VI-3 has 10 escorts instead of 14 |
| V-6 | Give Ireth the bridge, or keep her in the shipyard | `IRETH_TRUSTED` / `IRETH_CONFINED`: VI-5 has 4 anchors instead of 6; VI-1 and VI-7 lines |
| VI-6 | Keep Kast's Instrument for the Choir, or break it for good | `KEPT_INSTRUMENT` / `BROKE_INSTRUMENT`: **the ending** — *The Tuning Fork* (Emberfall will sing again) or *The Long Weather* (a century, the slow way) |

Flags and heard topics persist in PlayerPrefs (`campaign_flags`); RESET STORY
clears them with everything else.

---

## 7. IMPLEMENTATION STATUS

| Piece | Status |
|---|---|
| All 6 acts / 42 missions, 165 objectives, 381 comms lines (incl. hail topics and barks) | **Implemented as data** — `StoryData.cs`, `StoryNpc.cs` |
| Interactive cast: hail posts, companion ship (Nine), 26 hail topics, 15 reactive barks, wingman orders | **Implemented** — `StoryNpc.cs` data, `Campaign.cs` runtime |
| Six choices with gameplay consequences (`IfFlag` deltas, `Only` steps, `?FLAG:`/`!FLAG:` lines, which can be chained) | **Implemented** — see §6 |
| Progression: mission pay (XP + credits), enemy hardware tier by act (I–II Mk I, III–IV Mk II + shields, V–VI Mk III + cannons/reactors), recommended power per mission | **Implemented** — `Progression.cs`, `StoryData.RecommendedPower`, `Campaign.EnemyTier`. The validator proves mission pay alone unlocks Mk III before III-5 and every recommended power is reachable |
| Mission runner: objective state machine, comms queue, HUD, markers | **Implemented** — `Campaign.cs` |
| Objective kinds: Goto, Kill, Survive, Escort, Land, Scan, Defend, Mine, Retrieve, **Raze** (bring down a `StoryRig`), **Do** (one thing done by hand) | **Implemented** |
| Every feature met inside the story: chart, auto-aim, basic shield, landing gear, landing, walking, garage, flares, jump gate, townsfolk, speeder, jetpack, cutting the railway, demolition, digging, the bank, ship tools | **Implemented** — `StoryData.Deeds`, `Campaign.Doing`; any step can be skipped after half a minute |
| Missiles: the Legion carries them from Act III; flares are taught in II-1 | **Implemented** — `Missile.cs`, `NPCController.Missiles` |
| Menu → STORY → act/mission select, per-act save, resume | **Implemented** — PlayerPrefs key `campaign` |
| Mk III tier + 4 active abilities (blink / flip / charge / reactive) | **Implemented**; unlocked by mission III-5 |
| Lumen Vash (aurora weather, inverting cloud band) | **Implemented** |
| Umbra Vash (the Quiet: no weather, heavy gravity) | **Implemented** |
| Shipyard gate for IV-4 (Mk III count + thrust/mass alignment) | **Implemented** |
| Per-mission population control (scripted spawns, generic spawner off) | **Implemented** |
| Named story ships (*Patience*, *Grindstone*, Ash, Nine, Ireth) as escort targets | **Implemented** as tagged escort ships; they survive scene swaps |
| Music | **Implemented** — a theme per world with fight and boss layers, synthesised (`Score.cs`, `Music.cs`); Umbra Vash stays silent until a fight |
| Mission checkpoints | **Implemented** — leaving a mission keeps its step (`AT:<code>:<step>` flag); the mission list resumes or restarts |
| Voice acting, cutscenes | **Not started** — comms are text-over-HUD by design (the game has no audio files at all) |
| Capital-ship bosses with destructible subsystems (III-7 Foundry battery) | **Implemented** — `Objective.Boss(key)`, `NpcData.BossBlueprint`, boss bar in `Campaign.DrawHud`; the validator builds every boss at every mark |
| Warships in the story (III-7 *Tithe*, V-7 *Verdict*, VI-5 *Inventory*) | **Implemented** — `Objective.Capital`, `Campaign.TickCapital`, `FleetBattle.Stage`. She is there from the start and can be hurt once her step comes; damage lasts if you go back for a new hull, and the friendly ship mends you, and a small gun bites harder on her than in free flight, so any ship can finish |
| Faction-specific enemy hulls | **Implemented** — from Act II hostile waves fly `NpcData.LegionBlueprint` / `LegionHeavyBlueprint` at the act's tier; Concord wings, for you in Acts II–IV and after you in IV-7, V-1, V-7 and VI-3, fly `NpcData.ConcordBlueprint` |
| Boarding as a walkable interior (VI-3) | **Implemented** — the *Ardent* is a full-size warship to disable, dock with and walk from bay to bridge (`Boarding.cs`, `Interior.cs`) |
| Branching endings | **Two endings** chosen in VI-6, named on the story menu; VI-7 plays differently for each. The order in IV-7 can be refused or obeyed |

### Authoring invariants (enforced by the headless validator)
The campaign tables are checked by a validator that runs in seconds without
Unity: `Tools/headless/run.sh` (the rules live in `Tools/headless/Validate.cs`). It exists because three real bugs shipped past a reading of the script:
1. **Every objective needs a completion condition that can't already be true.**
   The player launches *at* the carrier, so a mission opening with "fly to the
   carrier" completes before they touch the stick (this is what VI-7 did), and
   an escort whose destination is within its own radius of where the stage
   begins finishes on the first frame the escort exists (I-4 and V-4 both did).
2. **A `Retrieve`/`Scan`/`Defend`/`Survive` objective needs a non-zero time**,
   or it resolves on a 1-second fallback instead of a deliberate hold.
3. **Surface markers must stay within a quarter of the world's loop length**, or
   the marker can sit across the toroidal seam from the player.
4. **Every flag a line or `IfFlag` reads must be set by some choice, and every
   flag a choice sets must be read somewhere.** The second half is the
   false-choice guard.
5. **A flag delta can't take a Kill/Mine count below one** across any
   combination of flags, and can't push a population negative.
6. **The two Mk III gates agree.** Mission pay alone (no kills) must reach
   the profile level that sells Mk III hull/engine/jets/gun/armor by the
   mission after III-5, every mission's recommended power must be reachable
   with parts unlocked by then, and unlock levels and prices rise with mark.
7. **Everything a `Do` can ask for is used, and possible where it is asked**:
   nothing on foot in space or with hostiles about, and no flying objective
   straight after one on foot without a "back aboard" between them.
8. **A `Raze` names a rig that breaks.** During one, any gun will do it (Mab's
   breaching rounds), so an under-armed ship can't get stuck.
9. **A step kept for one side of a choice (`Only`) follows the choice**, has a
   twin for the other side, and never opens or ends a mission.
10. **A `Capital` stage names both ships, stands somewhere, and is a Kill of
    one.** No warship is met twice.

Also note that "climb out to open space" objectives have the same shape as "fly
to planet X" — zone `SPACE`, anchor = a planet — so `Campaign` only treats being
*inside* the anchor as arrival when the previous stage was in space. And the
opening objective's own `.Says()` lines play at launch (they used to be
skipped, since `NextStage` never runs for stage 0).

### Next session, if you want to go further
1. **A warship for VI-2's vat line**, as the other finales have.
2. **Static batching / culling pass on the space scene** — six globes, a
   belt, a ring and three asteroid fields are all live at once.
