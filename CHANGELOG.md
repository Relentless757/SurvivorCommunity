# Unreleased

Changes since pre-release 6.

## Rescue a downed pilot (round MIL6b; sections 10 and 20)

- **A new kind of GRANITE contract.** Some boards have one: a scout helicopter came down, and the pilot is alive. The offer says
  how far it is and which way, anywhere from 300 m to 6 km from your home.
- **Find the crash site** by its marker and its smoke, which you can see from far off. The wreck is a model of its own: search it, take
  it apart with a wrench.
- **Hold off the dead** that heard the crash, or grab the pilot and run. Then bring them home, on foot or in your vehicle. They cost
  nothing, and they go down before they die, so you can revive them.
- **+20 reputation** (High Priority +30) and 20 Influence once they are inside your land claim. They leave the next morning.
- The contract can run past midnight: for 24 game hours after you took it, and as long as the pilot is with you.
- A board no longer has two hunts for the same special zombie while there is another kind to hunt.
- New settings (section 20): `MilitaryPilot`, `MilitaryPilotChance`, `MilitaryPilotMin`, `MilitaryPilotMax`, `MilitaryPilotRep`,
  `MilitaryPilotZombies`, `MilitaryPilotZombiesAlive`, `MilitaryPilotFightRange`, `MilitaryPilotHealth`, `MilitaryPilotGun`,
  `MilitaryPilotHoldHours`, `MilitaryPilotLeaveHour` and `MilitaryPilotWreckDays`.
- **Multiplayer:** the protocol is 47 now, so the server and every player need this version.
  Joined players now see the right name on a survivor who comes back near them (a runner, a stand-in at an outpost).

## The land claim is your radio, and a community starts with power (round LC3; sections 2, 10 and 11)

- **The radio stands on your land claim now.** Run a wire to the claim with a wire tool, like to a light (5 watts). With power its radio
  and its lamp light up, the lamp gives light, and **Radio** on the claim's radial opens the radio window: air drops, calls for
  survivors, scouting, barter, enclaves, allies and GRANITE. Everyone in the community can use it. An outpost's claim with power
  works the same way, and that outpost reports in by itself.
- **Starting a community needs power.** Run a wire from a running generator, battery bank or solar bank to the land claim first.
  Communities you already have go on as they are; only the radio is silent until your home's claim has power. The setting
  `StartNeedsPower` turns the rule off.
- **The Radio Station is retired.** It can't be made any more. One that stands is a decoration: pick it up, or take it apart with a
  wrench to get back what it was made of. Ham radios are decorations too.
- **GRANITE's first distress call** comes 3 days after your community started, so you can settle in first
  (`MilitaryIntroDelayDays`).
- Your home's land claim needs a wire after this update: until then the radio, and everything that goes over it, is silent.
- There is no radio before you have a community: until now a station with power could call an air drop without one.
- **Multiplayer:** the protocol is 46 now, so the server and every player need this version.

## The land claim and the packing station have models of their own (round MD1; sections 2 and 5)

- **The land claim block is a command desk now:** a steel locker full of papers, a desk with a field radio and a lamp, and
  a map board behind it, all on one wooden platform. The radio's dial and the lamp glow. It takes the same space as
  before, so claims that already stand simply take on the new look. The Outpost Claim Block looks the same.
- **The packing station is a packing bench now:** a roll of brown paper, tape, twine and a scale on a table of pallet
  wood, with wrapped parcels on the shelf under it. It looked like the game's writable crate before.
- Both have new icons.

## A clearer packing station, and Deposit bundles in the community window (round PK1; sections 5, 10 and 17)

- **The packing station has a new panel.** It says what to do in three steps: put supplies in the box, **Pack all**,
  **Deposit bundles**. The button to press next is lit. To pack only one kind, press its icon.
- **Taking supplies back** is a list now: what the stockpile has of each resource, and a **Take** button with its price in
  Influence on it. It used to be two rows of the same small buttons, with the prices hidden in their tooltips.
- **With MothUI** the panel is a low one, so all of it fits under MothUI's loot window.
- **Deposit bundles in the community window.** One press adds every bundle you carry, and every bundle in the vehicles on
  the same land claim, to the stockpile. It works on your home's land claim and at your outposts. Bundles in locked slots
  stay.
- **GRANITE's special hunts:** the Riot Cop and the Hush are no longer hunted, and the **Apex Bloodshot** can be. A hunt
  you already took runs on.
- **Killing the zombie pack's newer specials pays more Influence:** a Bloodshot 5, an Apex Bloodshot 30, a Reaper
  Harvester 50 (they paid 2, 2 and nothing).
- **Multiplayer:** the protocol is 45 now, so the host and every player need this version.

## Survivors appear without a hitch (round NB1; sections 3 and 20)

- **No more hitch when someone appears.** The game used to stop for about a tenth of a second, sometimes a quarter, each
  time a survivor or a raider came near, and for more than half a second when a home with a dozen people loaded. Their
  faces, clothes and weapons were loaded on the spot. Those load in the background now, and people come in one at a time.
- **A talk no longer leaves anyone on guard.** A survivor you had only said hello to stood guard on that spot for good.
  They go on with their day now, and so do those an older version left standing. They still wait for you once you take
  their favor on, and a radio contact still waits at the marker.
- **No more errors while a survivor draws a weapon.** Attacking in the moment before the next weapon was in hand caused a
  red error each time. They wait for the weapon now.
- **Everyone has their own face with EFTX and Vanity Vault.** With both installed, EFTX's newest version gave every
  survivor, and your own character, the same face. Hats fit Vanity Vault's skin tones now, too.
- New settings (section 20): `XnpcDressLater`, `XnpcDressMaxWait` and `XnpcFilesKeep`.

## GRANITE's patrols (round MIL6; sections 10, 13, 16 and 20)

- **Patrols.** Once GRANITE has made contact with your community, two or three of its soldiers at a time walk the roads
  from building to building, day and night. Each day there is a 50% chance of a new patrol, at most 2 on the map. Meet one
  and it shows on your map.
- **They fight** zombies, hostile animals and raiders, and help you, your people and enclaves within 50 m of them.
- **Talk to them.** They give you a contract from GRANITE's board without a radio, mark something they've seen on your
  map, spare you 50 rounds or 2 first aid bandages (from level 3), and walk with you for 4 game hours (from level 4, once
  every 3 days). They answer in their own voices.
- **Every GRANITE soldier is better now:** 6 or 7 stars in every skill, the Overwatch soldier and the stranded soldier
  too. Patrols carry tier 3 military guns and never run out of rounds. A soldier already with you when you update stays
  as they are until they leave.
- **Killing one** costs 50 reputation and closes GRANITE's channel for 3 days, once a patrol, and that patrol fights your
  community from then on. They warn you first. A dead soldier drops some ammo and first aid, never their gun or armor.
- New settings (section 20): those that start with `MilitarySoldier` and `MilitaryPatrol`, `MilitaryLevelPatrolSupplies`,
  `MilitaryLevelPatrolWalk`, `MilitaryClockPatrolWalk` and `XnpcSoldierClasses`.
- New console command: `sc mil patrol`.
- **Multiplayer:** the protocol is 44 now, so the host and every player need this version.

## Friendly people warn you before they turn on you (round FF1; sections 3, 10, 12, 13 and 20)

- **Warnings.** Survivors you meet, an enclave's people, a band of drifters and another community's people now warn you
  before they turn on you: **5 warnings in a fight, 1 otherwise**. Each says how many are left, and the last one says
  so. The next hit turns them. Until now an enclave gave one warning in all, and everyone else turned on your first hit.
- **Your hits do 99% less damage to them until the warnings are used up**, explosions and GRANITE's drone strike
  included. They never kill them, knock them down or leave them bleeding or burning, and they don't fight back. Before,
  the one you clipped went for you at once, even when it was only a warning.
- **Your turrets and traps do 99% less damage to friendly people too**, whether your warnings are used up or not, and
  never kill them, knock them down or turn them on you. They give no warnings. Mines, spikes and barbed wire hurt them
  as before.
- With **Close Quarters** installed, its shoves pass friendly people by.
- **One attack is one warning:** a swing through several people, a shotgun blast, an explosion or a held trigger.
- A warning in a fight costs no standing with an enclave; out of a fight it still costs 10.
- After 2 minutes without a hit on them the warnings start over.
- New settings (section 20): `FriendlyWarnings`, `FriendlyWarningsCombat`, `FriendlyWarnReset`, `FriendlyWarnGap` and
  `FriendlyWarnDamageCut`. They replace `EnclaveWarnWindow` and `EnclaveHitDebounce`.
- `sc trust warnings` shows the counts near you; `sc trust warnings clear` empties yours.
- **Multiplayer:** each player has their own warnings, and the server counts them. The protocol is 43 now, so the host
  and every player need this version.

## GRANITE's drone strike (rounds MIL5 and MIL5a; sections 10, 20 and 21)

- **Drone strike.** From level 4 (Honored), the Military tab's **Support** section calls a drone strike for **800
  Influence**, one per community every **3 days**. Press **Drone strike**, look at the spot and call it in: about 7
  seconds later one missile hits it with one heavy blast, **10,000 damage** or more to everything within **15 m**,
  falling from there to nothing at 20 m; blocks within 5 m take 500 at most. The kills are yours, with their experience
  and Influence.
- **It looks as big as it hits:** a fireball about 15 m in radius, bursts rolling out along the ground, a tall column of
  smoke that hangs there for several seconds, and a shaking view for anyone near.
- **Aimed by sight.** The radio closes, and two rings on the ground show where the strike would hit, the bright one its
  full damage and the faint one its reach: red where GRANITE won't strike. The attack button calls it in, the aim button
  cancels, and your weapon doesn't fire meanwhile. Under a roof the rings lie on the roof, and a line says so.
- **Where GRANITE won't strike:** more than 200 m from you or on ground your game hasn't loaded; where the blast would
  reach a community's home, an outpost, a trader or another player's land claim; within 30 m of an enclave's grounds; or
  with any player within 25 m of the spot. A refused strike costs nothing.
- **Danger close.** With your own people in the blast GRANITE asks first: calling it in again on the same spot within 5
  seconds sends it.
- GRANITE speaks at each step (the drone inbound, the weapon away, the hit, a refusal), and everyone near the spot
  hears the missile come in.
- A strike that can't go off (you leave the game or the community, the ground there unloads, the game is closed first)
  is called off, and its Influence and wait go back.
- It takes the place of the mortar on the Military tab: the mortar comes in a later update.
- New settings (section 20): `MilitaryCostDrone`, `MilitaryLevelDrone`, `MilitaryClockDrone`, `MilitaryDroneRange`,
  `MilitaryDronePlayerGap`, `MilitaryDroneEntityDamage`, `MilitaryDroneRadiusFull`, `MilitaryDroneRadiusEntities`,
  `MilitaryDroneBlockDamagePercent`, `MilitaryDroneRadiusBlocks`, `MilitaryDroneFlightSeconds`,
  `MilitaryDroneParticle` and `MilitaryDroneBlastScale`. `SharedOwnerOnly` covers the drone strike too.
- New console command: `sc mil drone`; its `show [scale]` plays the blast where you look, with no damage and nothing
  charged, to try out `MilitaryDroneBlastScale`.
- **Multiplayer:** the protocol is 43 now, so the host and every player need this version.

## GRANITE's soldiers speak in their own voices (round MILVO; sections 10, 16 and 20)

- **Soldiers' voices.** GRANITE's soldiers speak in soldiers' voices of their own, a man's and a woman's for each race,
  never a resident's, a raider's or GRANITE's radio voice. The Overwatch soldier gets the voice of their sex and race:
  order replies, greetings, goodbyes and Voice Control's own lines in soldiers' words ("Copy. On your six.").
- **A woman or a man.** Each Overwatch soldier is a woman or a man, at even odds (the new setting
  `MilitaryOverwatchFemaleChance`, 0.5), with a name to match. The gear is the same either way.
- **The loan's moments.** The Overwatch soldier reports in when they arrive, thanks you for a revive, says when their
  time is up, answers Head back, and opens a talk with a soldier's line.
- **What isn't theirs to do.** A spoken dismiss is refused (they stay until the loan ends or you pick Head back), and so
  is a spoken job order (loot, mine, repair and the like); a look at their gear gets a spoken no as well.
- **Callouts.** GRANITE's soldiers call out the fight: contact, a target down, reloading, taking cover, flanking, a hit,
  being knocked down, being badly wounded and you badly hurt (each once a fight), another of your followers going down
  near them or you dying, and the fight over; the Overwatch soldier also says a quiet word now and then while following
  you with nothing to fight. One soldier at most every 12 seconds, any two callouts 3 seconds apart. New settings
  (section 20): `SoldierCallouts`, `SoldierCalloutCooldown`, `SoldierCalloutGlobalCooldown`, `SoldierCalloutHitChance`,
  `SoldierCalloutFlankChance`, `SoldierCalloutCoverChance`, `SoldierCalloutReloadChance`, `SoldierCalloutKillChance`,
  `SoldierCalloutWoundedHealth`, `SoldierCalloutLeaderHurtHealth`, `SoldierIdleMinMinutes` and `SoldierIdleMaxMinutes`.
- **The stranded soldier** answers orders and calls out the fight in his own voice too. While his rescue runs, his own
  lines say when he goes down, is revived and the fight is over, so he never says two lines for one moment.
- Only recorded lines play: a line not recorded yet is Voice Control's to say, as before.
- The Overwatch soldier's messages no longer say "he" or "him" ("Overwatch: a sniper is on the way to ...", "... is
  GRANITE's, and so is the gear.").
- New console command: `sc voice callout <event> [id|name]`.
- **Multiplayer:** no change to the protocol (40).

## The Overwatch soldier never runs dry (round MIL4a; sections 10 and 20)

- **The sniper never runs dry.** While GRANITE's Overwatch soldier is out, their rounds are kept up: with Locked and
  Loaded installed, their magazines are refilled as they run low; without it, they always have 100 loose rounds. Nothing
  of it can be taken from them. The new setting `MilitaryOverwatchInfiniteAmmo` (on by default) turns it off.

## GRANITE's recon flyover and Overwatch soldier (round MIL4; sections 10 and 20)

- **Recon flyover.** From level 3 (Trusted), the Military tab's **Support** section calls a recon flyover for **75
  Influence**, one per community every **day**. For **10 minutes** (real time) every hostile within **150 m** of you is
  marked on your compass, your map and the screen above its head: zombies and hostile animals, raiders, and any survivor
  or group hostile to your community. The circle moves with you, and anything hostile that comes into it is marked too.
  Your community's players see the marks; a mark goes when the flyover ends or its target dies. The radio shows the time
  left.
- **Overwatch.** Also from level 3, for **150 Influence** (one every **3 days**), GRANITE lends you a sniper for **24
  game hours**. The sniper comes on foot from out of sight and follows you as a follower (taking one of your follower
  places; the call is refused when you have none free), obeys follow, stay and guard, and fights. Nobody can trade with
  the sniper, take their gear, pick them up or recruit them. The sniper carries a sniper rifle (with EFTX, one of its
  bolt-action rifles of tier 3 and up; else the game's Sniper Rifle) with 100 rounds and a melee weapon, and wears
  Ghillie armor when an armor mod adds it, else Nomad. Each time it is a different person with a different name. The
  sniper can't die: revive them when they go down, as often as it takes. Left down 3 minutes, GRANITE counts the sniper
  lost (**-5 reputation**) and the loan ends. If the sniper is killed outright all the same (torn apart by an explosion,
  say), that costs the same -5, whoever did it. When the time is up the sniper finishes the fight and walks off. A call
  that can't reach you within 5 minutes (time you're offline counts too), or whose caller leaves the community before
  the sniper comes, is called off and refunded. If the community is disbanded while the sniper is out, they are gone at
  once.
- **Head back.** Talk to the soldier and pick **Head back** to send them back early (only the player who called them has
  it, not while they are down, and it asks first). GRANITE recalls them, they walk off at once and your follower place
  is free again. No Influence comes back, and the wait for the next one is unchanged.
- GRANITE speaks at each step: the flyover called and what it found, the soldier sent, recalled or lost.
- **Armor sets.** GRANITE's soldiers' armor settings take armor mods' sets by their `ArmorGroup` and tiers separated by
  `|`: the first tier with a set installed is used (`Ghillie|Nomad`: Ghillie when installed, else Nomad). The stranded
  soldier's `MilitaryIntroArmor` is now `ArmyCombat|Commando,Nomad` (was `Commando,Nomad,Military`): Army Combat when an
  armor mod adds it, else Commando or Nomad. A soldier's helmet, gloves and boots match the outfit's weight.
- The level 3 lines and level-up message now name recon and Overwatch.
- New settings (section 20): `MilitaryCostRecon`, `MilitaryLevelRecon`, `MilitaryClockRecon`, `MilitaryReconMinutes`,
  `MilitaryReconRadius`, `MilitaryCostOverwatch`, `MilitaryLevelOverwatch`, `MilitaryClockOverwatch`,
  `MilitaryOverwatchHours`, `MilitaryOverwatchArmor`, `MilitaryOverwatchGunTag`, `MilitaryOverwatchGunTier`,
  `MilitaryOverwatchGun`, `MilitaryOverwatchMeleeTier`, `MilitaryOverwatchAmmo`, `MilitaryOverwatchDownMinutes`,
  `MilitaryOverwatchLostRep`, and `MilitarySoldierArmor` (for GRANITE's patrols in a later update).
- New console commands: `sc mil recon [start | stop]`, `sc mil overwatch [send | end | lose]`, `sc mil armor`.
- **Multiplayer:** host and players need this version together (protocol 40).

## Select Vehicle: GRANITE's vehicles on offer (round VS1; sections 10 and 20)

- **A few vehicles at a time.** GRANITE no longer offers every vehicle at once: each tier offers **2** of its vehicles,
  the same for the whole world, and they change every **7 days** (on days 8, 15, 22 and so on), working through each
  tier's vehicles in turn.
- **Select Vehicle.** On the Military tab, **Vehicle** has a **Select Vehicle** button where you used to go through the
  vehicles one by one. It opens a window over the radio with a page per tier, each vehicle turning in a live 3D view
  (drag one to turn it). The mouse wheel turns the pages (down for the next tier, up for the one before), and so do the
  arrows. Tiers your community's level hasn't opened show their vehicles locked. Click a vehicle to select it: the
  window closes and the radio shows it with its tier and cost. Then press Request. Close or Esc changes nothing.
- If the vehicles change after you select one, GRANITE says so and you select again.
- New settings (section 20): `MilitaryVehicleLineup` and `MilitaryVehicleRotationDays`.
- New console command: `sc mil lineup [next | reset]` (the vehicles on offer; `next` moves them on, for testing). `sc mil
  vehicles` now starts with the vehicles on offer and the day they change.
- **Multiplayer:** host and players need this version together (protocol 39). The host's vehicles on offer are
  everyone's: one your game doesn't have shows "Not installed here" in place of its view, and you can still select it.

## GRANITE's weapon and vehicle drops (round MIL3; sections 10 and 20)

- **Weapon drops.** The Military tab's **Weapons** has three tiers: tier 1 from level 2 (**200 Influence**), tier 2 from
  level 3 (**300**), tier 3 from level 4 (**450**). Each button shows its cost, the level it opens at, or how long until
  the next one. The crate holds one gun the game gives as a quest reward of that tier, better the higher your
  community's level, with three magazines' worth of its ammo (at least 30 rounds) and a smaller second batch; with
  Locked and Loaded, an empty magazine too. One weapon drop per community every **2 days**. If GRANITE finds no gun, the
  drop is called off and the Influence goes back.
- Every gun among a tier's quest rewards is as likely to come, other mods' guns included. A launcher's ammo is its three
  magazines' worth only (the game's rocket launcher: 3 rockets and 1 more), whatever the stack size setting.
- **Vehicle drops.** From level 3, **Vehicle** picks among your vehicle mods' vehicles: tiers 0 to 2 from level 3, tiers 3
  and 4 from level 4, for **300**, **300**, **450**, **600** and **800 Influence**. The crate holds the vehicle, ready to
  place, gas for a full tank and two repair kits. One vehicle drop per community every **7 days**. The game's own
  vehicles are never flown, so with no vehicle mod the list is empty.
- **Any vehicle mod works.** GRANITE finds the vehicles itself: an item that places a vehicle that isn't one of the
  game's own and has an engine. Tags on a vehicle's item steer it: `scMilDrop` (always on the list), `scMilNoDrop`
  (never), `scMilTier0` to `scMilTier4` (its tier; else the item's own tier, else tier 2). New console command `sc mil
  vehicles` lists every vehicle and why it is in or out.
- With Bdub's Vehicles installed, SC sets its vehicles' tiers (helicopters and armored vehicles at the top) and leaves its
  remakes of the game's own vehicles off the list.
- Both drops come like a supply drop: aimed, by GRANITE's plane, refunded if they can't come, with GRANITE's voice.
- The level lines and level-up messages now say what each level opens.
- New settings (section 20): `MilitaryCostWeapons`, `MilitaryLevelWeapons`, `MilitaryClockWeapons`,
  `MilitaryWeaponMagazines`, `MilitaryWeaponRoundsMin`, `MilitaryCostVehicles`, `MilitaryLevelVehicles`,
  `MilitaryClockVehicles`, `MilitaryVehicleExclude`, `MilitaryVehicleExcludeMods` and `MilitaryVehicleDefaultTier`.
- New console commands: `sc mil drop weapon <1-3>`, `sc mil drop vehicle <item>`, `sc mil vehicles`.
- **Multiplayer:** host and players need this version together (protocol 38). A weapon or vehicle drop on its way is lost
  (its Influence too) if the game is loaded by an older version.

## Play-test fixes, part 2 (sections 3, 4, 8, 9, 10, 11, 12, 16 and 20)

- **SC's messages go to the chat window.** Your community's news, replies, refusals and the radio's captions now show
  as pale yellow lines in the chat window, each with its sound, instead of the tooltip above the toolbelt, where long ones
  ran off the screen. While a menu covers the chat (the backpack, a trader), the tooltip shows them too. `MessagesInChat`
  false brings the tooltip back. In multiplayer the host's setting is
  everyone's.
- **Fight zombies and raiders on your compass and map.** The zombies of a siege on your base, of the stranded soldier's
  fight, of an attack on an outpost, of an enclave's siege and around a runner calling for rescue show as red zombie
  heads, the game's own zombie marker, and the raiders of an attack on an outpost (an enclave's raid included) as red
  enemy dots, to your community's players only, until they die or the fight ends. GRANITE's contract targets aren't
  marked.
- **The stranded soldier no longer gets stuck at a door.** When the dead found him before you did, he tried to walk out
  of the building and got stuck at its front door. Now he holds his ground and fights where he stands until you
  come, waits in a spot with room to stand and never right beside a door, and opens unlocked doors (double doors too)
  on his way. A favor's partner does the same, and new home spots for enclave people skip spots beside a door or too
  tight for a body.
- **Members' routes keep their walls more often.** Since the last play-test fixes, a route that couldn't reach its end
  dropped the window-frame and door walls for two minutes even when they weren't in the way. Now it drops them only when
  one of those walls lies nearer where the member is going than the spot the route reaches, or when the route stops
  short of the same spot three times in a row.
- New setting (section 20): `MessagesInChat`.
- **Multiplayer:** host and players need this version together (protocol 37).

## GRANITE's first contact: the stranded soldier (round MILi; sections 10 and 20)

- **GRANITE doesn't answer a community it doesn't know.** Until first contact the Military tab says "No contact. Nobody
  answers on the military channel yet.": no level, no reputation, no contracts, every GRANITE request refused. The air
  drop by plane works as before.
- **A distress call.** 1 to 3 game hours after your community's radio station first has power, a soldier calls for help
  over the radio: he is trapped in a building 300 to 1200 m from home with the dead closing in. The message names the
  building and the distance, and the map and compass mark it as "Distress call". Never during a blood moon, and he calls
  again each morning until someone comes.
- **Hold the building.** When one of your community reaches him, he follows that player and 15 zombies of your game
  stage come at the building. He can't die: when he goes down, revive him with a first aid bandage or kit, as often as it
  takes. He never joins your community.
- **His thanks.** When the last zombie is dead, talk to him: he thanks you, says goodbye and heads home.
- **GRANITE calls the next morning:** one of its scouts put in a good word for your community. That is first contact,
  and the Military tab opens at reputation 0. Once per community.
- **A game saved before** whose community already has anything of GRANITE's (reputation, a contract, a drop, first
  contact) counts as contacted. Saving and quitting is safe at every step.
- **His voice:** a voice only he uses, on the radio for his calls and in person for the rest, with captions.
- New settings (section 20, "The military"): `MilitaryIntro` (true; false: GRANITE answers from the start, as before),
  `MilitaryIntroZombies`, `MilitaryIntroZombiesAlive`, `MilitaryIntroMin`, `MilitaryIntroMax`, `MilitaryIntroDelayHours`,
  `MilitaryIntroMorningHour`, `MilitaryIntroGun`, `MilitaryIntroArmor`, `MilitaryIntroAmmo`, `MilitaryIntroLeaveHours`
  and `MilitaryIntroFollowRange`. With EFTX installed he carries its M4A1.
- New console command: `sc mil intro` (`start [here]`, `skip`, `reset`, `granite`).
- **Multiplayer:** the host runs it for each community. Host and players need this version together (protocol 36).

## Play-test fixes (sections 3, 4, 15, 16 and 20)

- **Members take the door, not the broken store window beside it.** A storefront's window frame (a store window, broken
  or not) looked passable to the game's route planner, and a door, even an open one, looked costly, so members inside
  the base kept pushing at the window gap next to an open glass door. Inside the home zone their routes now treat window
  frames a body can't pass, and shut doors they may not open, as walls. If a route can't reach its end that way, they
  try without those walls for two minutes (logged once) (`NavWalls`). New console command: `sc stuck walls [meters]`.
- **Doors along the way open more reliably.** A member who is blocked now also checks the doors right beside her route
  (within about 1.5 m), not only the ones on it.
- **Spots where members got stuck on the way to an enemy are learned.** A walk to investigate an intruder or to defend
  the base now teaches the stuck rescue where it got stuck, as other walks did, and so does a move back that waited
  while you looked (melee chases still don't count). The walk to investigate an intruder plans again only when the
  enemy has moved 2 m or the route has run out, aims at a spot the member can stand on, and gives up at once when its
  route can't reach the enemy.
- **"Come with me. I'll show you." inside your claim starts the tour.** A survivor you asked inside the land claim
  used to stay where she stood and only look around. Now she comes with you, as from outside, so the tour starts
  right away. With your party full she still looks around where she stands.
- **No "hello" right after joining.** A survivor who just joined your community greeted you as if you had just met.
  The join now counts as today's meeting with every player, and for 10 minutes the new member greets nobody, Voice
  Control's greeting included (`GreetJoinQuietSeconds`).
- **No heavy armor on Tier 1 survivors.** Each armor class now has a lowest tier (`OutfitClassMinTier`, default
  `light:1,medium:1,heavy:2`), for the vanilla sets, a piece swapped in from another set, the listed armor packs and
  the other packs alike. `OutfitTierWeights` are real odds now too: an outfit picked for a new survivor is kept with
  its weight over the heaviest weight in that tier's row, else she wears vanilla armor, so a Tier 1 survivor wears a
  medium outfit about half as often. New survivors and raiders only: people who already exist keep their clothes.
- New settings (section 20): `NavWalls`, `GreetJoinQuietSeconds` and `OutfitClassMinTier`.

## GRANITE's contracts and reputation levels (sections 5, 10 and 20)

- **Reputation has levels now,** in place of the four bands below: **Level 1 Unknown** (0-99), **Level 2 Recognized**
  (100-299), **Level 3 Trusted** (300-499) and **Level 4 Honored** (500, the top). They open what the bands opened. The
  tab's header shows "Level 2 - Recognized", the reputation against the next level ("140 / 300") and a bar. A loss can
  drop a level, never below 0. A game saved before keeps its reputation as it was, so it may be a lower level now (100
  is level 2). The setting `MilitaryBands` is replaced by `MilitaryLevels` ("100,300,500"; another number adds a level).
- **GRANITE's daily contracts.** Each midnight GRANITE posts **4 contracts** for each community on the Military tab's
  new **Contracts** section. One is **High Priority** (a gold star) and pays 1.5 times the reputation: **+23** instead
  of **+15**. Every contract can be taken, each by one player, with **Accept**; it becomes a quest in their journal.
  - **Kill zombies:** 20-30 at level 1, more at each level. Every zombie a player of your community kills counts.
    Kills by spikes, barbed wire and other damaging blocks don't count; kills by turrets and powered traps (a blade
    trap, a dart trap) count for their owner; a vehicle kill counts for its driver.
  - **Clear an infestation** near your home: one already there, or a building the dead take over when you accept
    (if a trader's quest, a supply run or a favor has taken that building since, the offer is withdrawn at no cost).
  - **Hunt a special zombie** of **Elisk's Zombie Pack** (only with it installed): "Hunt a Charger in the Desert". New
    biomes open with your community's game stage, and the zombie's variant (feral, radiated, charged, infernal) follows
    the game stage of the player who takes it. GRANITE marks a spot in the part of that biome nearest your home, and the
    zombie appears there when you come near.
  - **Done:** **+15** reputation (+23 High Priority) for the community and **+20 Influence** for the player who took
    it. **At midnight** the offers nobody took go away and a taken contract not yet finished **fails** (-2 reputation).
    **Abandon** (on the tab, or removing the quest in your journal) costs 1. A taken contract due before midnight shows
    in the alert strip under 6 game hours before.
- **GRANITE's voice** speaks the contracts too: the day's board, a contract taken, a hunt's target sighted, and a
  contract done, failed or abandoned.
- Turning `MilitaryContracts` (or `Military`) off ends the contracts already taken at no cost.
- New settings (section 20, "The military"): `MilitaryLevels`, `MilitaryContracts`, `MilitaryContractsPerDay`,
  `MilitaryContractRep`, `MilitaryHighPriorityMult`, `MilitaryContractInfluence`, `MilitaryContractFailRep`,
  `MilitaryContractAbandonRep`, `MilitaryKillTargets`, `MilitarySpecialBiomeGS` and `MilitarySpecialTierGS`.
- New console command: `sc mil contract` (`list`, `roll`, `done <slot>`, `fail <slot>`, `spawn <slot> [here]`); `sc mil`
  shows the level and the board.
- **Multiplayer:** the host keeps the boards, and a contract's quest goes to the player who took it. Host and players
  need this version together (protocol 35).

## GRANITE's plane (sections 10 and 20)

- **GRANITE's drops come by plane.** An aimed air drop or a supply drop no longer appears out of an empty sky: when it
  is due, the game's own supply plane flies over the spot from a random direction, at the height the game's air drops
  fly, and the crate falls by parachute from under it as it passes. GRANITE tells you it is down when it touches the
  ground.
- **Saving or quitting while the plane is in the air is safe:** when you load, the drop comes again with a new plane.
  No crate is lost or doubled.
- An ally enclave's supply drop is unchanged: it has no plane.
- New setting (section 20, "The military"): `MilitaryDropPlane` (true). false: the crate appears in the sky above the
  spot with no plane, as before.
- **Multiplayer:** every player near the drop sees the plane, as with the game's own air drop. No network data of its
  own.

## GRANITE's voice (sections 10, 16 and 20)

- **GRANITE speaks on the radio,** in a voice of its own: designed for GRANITE and used by nobody else, so no survivor
  or raider ever speaks in it. It speaks when you call a drop (the air drop by plane, an aimed air drop or a supply
  drop), when your crate comes down or is called off, when it refuses your request (the wait, your band, a closed
  channel, not enough Influence), and when your community gains reputation, reaches or loses a band, or its channel is
  closed or opened again. Most of these have two or three lines, and GRANITE says each of them once before it repeats
  one.
- **First contact.** The first time GRANITE speaks to your community, it introduces itself before the rest. Once per
  community, kept in the save.
- **Heard like every radio voice:** with a handheld radio, or within 30 m of one of your radio stations with power,
  through the radio's filter and volume (`RunnerRadioEffect`, `RunnerRadioVolume`). The words show as a caption
  ("GRANITE on the radio: ..."). The text messages stay as they were, and the Station tab's **On the air** keeps the
  message without listing the spoken line too. A refusal is spoken at most once every 10 seconds, however often you
  press Request.
- **Who hears what:** the drops and the refusals go to the player who called; the reputation, band and channel lines go
  to every player of the community who is online, the same players who get those messages.
- New setting (section 20, "The military"): `MilitaryVoice` (true). false keeps GRANITE to the text messages;
  `VoiceLines` false silences it too.
- New console command: `sc mil voice` (status, `say <moment> [force]`, `contact reset`).
- **Multiplayer:** the host picks each line and sends it to the players it is for, and each player's own radio decides
  whether they hear it. No network data of its own.

## GRANITE, the military: reputation and drops (sections 5, 10 and 20)

- **Meet GRANITE.** The radio's **Military** tab now belongs to GRANITE, what is left of an army airlift unit flying
  from somewhere off the map: the people who flew the supply crates all along. They never turn hostile and never trade.
  The tab has three parts: **Reputation**, **Drops** and **Support**.
- **Reputation, per community.** 0 to 100 in four bands: **Unknown** (0-19), **Recognized** (20-49), **Trusted**
  (50-79) and **Honored** (80-100). Every community starts at 0, a game saved before this version too. The tab shows
  the band, the number, a bar and what the next band opens. For now it grows by itself: **+3** for an infestation
  cleared with one of your players near it, **+3** for a raider band wiped out by or near one of you, **+3** for an
  enclave's siege beaten and **+2** for a base attack held, at most **+6 a day**. Contracts come in a later update.
  Each gain is a message ("GRANITE: +3 reputation for an infestation cleared. Now 23.") and a line in the community
  ledger, and reaching a new band says what it opens.
- **The air drop moved into Drops** as the **Standard** category. While your community is Unknown to GRANITE it works
  as before: 100 Influence, the sandbox's air drop frequency as its wait, vanilla's plane. **From Recognized it is
  aimed:** GRANITE's crate, with the air drop's own loot, lands 20 to 50 m from the player who called it, 20 to 40 game
  minutes after the call ("GRANITE: copy - the air drop lands by you in about 27 minutes (100 Influence)."), and the
  next one can be called a day sooner (two days at Honored).
- **Supply drops, from Recognized.** A crate with **two Large bundles** of Food, Water, Medical, Ammo, Materials, Fuel or
  Luxury for your stockpile: **250 Influence**, Medical and Ammo **300**. One a day per community, whichever resource.
  The bundles are put in the crate when it spawns, so the sandbox's loot abundance does not shrink them. **Weapons**
  and **Vehicle** show as "not on GRANITE's list yet", and the **Support** section shows a recon flyover, Overwatch and
  a mortar locked: they come in later updates.
- **A crate that can't come is refunded.** If the caller dies or leaves, or no open ground is near them within 5
  minutes after it is due, GRANITE calls the drop off: the Influence goes back to the caller and the wait is undone.
  A drop on its way is kept in the save.
- **Fixed: an air drop with the sandbox's loot turned off.** With loot abundance 0 the radio took 100 Influence and
  started the wait, but no crate came. It now refuses: "No air drops: loot is turned off in this game's settings." So do
  GRANITE's drops and an ally enclave's supply drop (it used to charge and send an empty crate).
- **The Military tab's note** shows your band from Recognized up, "ready" before that while the air drop can be called,
  and "closed" in red while GRANITE's channel is closed to your community (for now only an admin's `sc mil freeze`).
- New settings (section 20, "The military"): `Military`, `MilitaryRepStart`, `MilitaryBands`, `MilitaryPassiveCap`,
  `MilitaryGainInfestation`, `MilitaryGainRaiders`, `MilitaryGainSiege`, `MilitaryGainBaseHeld`, `MilitaryFreezeDays`,
  `MilitarySoonerDays`, `MilitaryCostSupplies`, `MilitaryCostSuppliesValuable`, `MilitaryCostSuppliesLuxury`,
  `MilitaryClockSupplies`, `MilitaryDropMinutes`, `MilitaryDropsFollowSandboxOff`.
- New console command: `sc mil` (status, `rep`, `freeze`, `clocks reset`, `drop`, `fail`).
- GRANITE also speaks its messages on the radio: see "GRANITE's voice" above.
- **Multiplayer:** the protocol is now 34; the server and every client need this version. The host keeps reputation,
  clocks and drops on their way; a client sees them on the tab, and an aimed crate lands by the player who called it.
  The save gains new keys only; an older version of SC ignores them.

## 0-XNPCCore 3.5.02: stamina, Standard, no paid hire (sections 3, 4, 7, 13 and 16)

- **Stamina from Cardio and Fighting.** 0-XNPCCore 3.5.02 makes a survivor's melee swings cost stamina, and one who is out
  of breath stops swinging until she gets it back. Cardio now gives **10 more max stamina per star** above the first (100
  at 1 star, 160 at 7); it does not change how fast stamina comes back. Fighting makes each swing **5% cheaper per star**
  above the first, at most 30%: a melee weapon perk she already has counts toward that, never on top of it. It works for
  your members and outpost stand-ins, an enclave's and a band's people, strangers (the stars on their card) and raiders,
  who now roll Fighting and Cardio stars by tier as they roll Shooting (`RaiderFightingStars`, `RaiderCardioStars`). New
  settings: `StaminaMaxPerStar`, `MeleeStaminaCutPerStar`, `MeleeStaminaCutMax` (section 4).
- **The talk card shows real stamina.** In single player and on the host it shows the survivor's stamina now and her full
  bar; a multiplayer client still sees the full bar her Cardio gives.
- **Fixed: the feast's and rationing's max stamina now count for your members**, not just for you.
- **A cornered member who is out of breath is no longer taken for one blocked by a fence.** She waits for her breath and
  swings again, instead of switching back to her gun.
- **Raiders taunt when they hear gunfire.** A raider that goes to look where it heard shots calls out as it sets off, and
  again when it gives up looking. A raider band on the road may still leave its walk to check out a fight nearby.
- **"Standard" stance.** 0-XNPCCore 3.5.02 calls its Hunting stance **Standard** now, and so does SC: a member picking it
  says "Standard.", "Back to standard." or "Fighting as usual." (before: "Hunting mode.", "On the hunt.", "Stalking
  them."). A member, or an enclave person you enlist, who follows you for the first time with no stance starts on
  Standard, the stance 0-XNPCCore gives a new hire; anyone with a stance keeps it (section 7). A member you set to
  Defensive before this version is on Standard after her next follow: set her to Defensive once more and it stays.
- **SC's survivors are not for hire.** 0-XNPCCore's paid **Hire** row no longer shows on SC's strangers, and a spoken
  "hire" gets "I don't work for pay. Earn my trust, and maybe I'll join you." They join only through SC's own talk
  (section 3). Trade still works. `HideXnpcHireOnStrangers` = false brings the paid hire back.
- **Fixed: stationing a member ends 0-XNPCCore's new snipe order,** so she no longer keeps shooting at an old mark from
  her post.
- New console command: `sc stamina [id|name]`.
- **Multiplayer:** no save change. The protocol goes up to 33: the server and every client need this version (a player
  on an older one sees the version mismatch message).

## The radio window: five tabs and an alert strip (section 10)

- **The radio window has tabs.** It is one column now, about half as wide as before, with five tabs: **Station** (the
  call for survivors, the survivors heard, and what was on the air), **Our people** (supply runs, outposts, scout and
  barter), **Enclaves** (the enclaves you know, their requests and siege calls), **Allies** (ally barter, Send a fighter
  and Supply drop) and **Military** (the air drop, for now). Each tab shows a short note under its name ("2 heard", "3
  out", "5 known", "1 allied", "ready"), in red ("SOS", "Siege") while it has an alert. With enclaves off, the Enclaves
  and Allies tabs are hidden. The window opens on the tab you used last in this game session.
- **An alert strip on every tab.** Up to two things that need you now, the most urgent first: a siege call (**On our
  way**, **We can't come**), a raider demand on an outpost (**Pay**, **Refuse**), a siege in progress, a runner calling
  for help ("+N more" past two). The buttons moved here from the siege and demand sections. **We can't come** still takes
  two presses, and the second press now only counts for the same siege: if the call ended in between, it says so instead.
- **On the air.** The Station tab lists the last 8 radio messages you heard this session, newest first, with the game
  time each came in (and the day, for an earlier day's).
- **More rows.** The Enclaves tab lists 11 enclaves (8 before) and 4 requests (3 before), and Our people lists 8
  outposts (6 before).
- **Your reply at the bottom.** The answer to your last button shows at the bottom of the window, on every tab.
- New lines in the window: the tab names, the notes under them, "Nothing urgent on the air.", "+N more", "Told them"
  (On our way, once answered), "Answer their call in the alert strip at the top.", "On the air", "Nothing heard on the
  radio yet." and "Day N, HH:MM".
- **Multiplayer:** no server or save change; the protocol stays 32.

## Recruiting and voices (sections 3 and 16)

- **A tour of your home.** A survivor you bring home to see your place now takes a short tour before their verdict:
  they walk to four places your base has (a facility, the crops, the beds, the storage, a guard on watch), say what
  they think of each, doubtful while your morale is below what they need, and come back to you, about two minutes in
  all (`VisitTour`; section 3).
- **Fixed: a survivor you just talked to no longer greets you as an old friend.** A wild survivor, a prospect or a
  drifter band that trusts you greets you as someone who knows you only after 3 in-game hours apart
  (`ScMetAwayHours`). Back sooner, they don't greet you again as you walk up, and a talk opens with a short
  "Something else?". Someone you have never talked to greets you as a stranger, and "Still thinking about that offer?"
  comes only after you have made one (section 16).
- **Goodbyes.** Close a talk and the survivor says goodbye with a nod or a wave, in a line that fits who they are to
  you (`TalkGoodbyes`; section 16).
- **Multiplayer:** the server and every client need this version (the protocol is now 32).

## Smoother play near survivors (section 20)

- **Fewer hitches from survivors at the edge of your view distance.** A
  survivor standing near the edge of the area your game keeps loaded was unloaded and built again each time you crossed
  that edge, a short hitch every time. The ground around them now stays loaded until they are more than a couple of
  chunks (about 32 m) outside the area your game keeps loaded (`NpcKeepLoaded`, `NpcKeepLoadedMargin`, `NpcKeepLoadedMax`). In
  multiplayer a survivor also stays in a player's
  game a little past the usual 80 m, so walking back and forth at that distance no longer rebuilds them either.

## Clothes from other armor packs (sections 15 and 20)

- **Survivors and raiders wear your other armor packs.** With
  SurvivorCommunity on, survivors and raiders used to dress only in vanilla sets and the packs SC lists by name, so a
  Visible Clothing style pack that 0-XNPCCore's NPCs wear never showed up on them. Now every set 0-XNPCCore would dress
  its NPCs in that comes from a mod SC does not list joins SC's outfits: rolled like the listed ones, for both sides and
  every tier, for the sex its meshes fit, by its armor class (light, medium or heavy). Each pack weighs the same however
  many sets it has (before the tier and sex factors), so one big pack does not crowd out the rest (`AutoOutfits`,
  `AutoOutfitPackWeight`, `AutoOutfitPackWeights`, `AutoOutfitExclude`). New survivors and raiders only: people who
  already exist keep their clothes. `sc gear auto` lists the packs, their sets and the odds. As with SC's listed
  outfits, worn armor is never dropped when they die.

## Morale from other mods (sections 4 and 20)

- **Other mods can add morale.** A mod that sets the cvar `sc_morale_extra`, or one named `sc_morale_extra_<its name>`,
  on a player adds that much morale to the player's community, on top of the round of drinks: for each name the highest
  value among the community's online players, the names added up, at most `MoraleExtraMax` (25). Morale still never
  goes above 100. The community window lists it as its own line, and `sc morale extra` shows who gives what. For mod
  authors: section 4, For mod authors: adding morale from your mod, with an example buff.
- **`sc_in_home`.** Every online player now carries this cvar, also in their own game: 1 inside their own community's
  home, else 0. Other mods may read it, for example to give their bonus only at home.

# Survivor Community 0.1.0 pre-release 6

Everything that changed since pre-release 5. This is the first build for 7 Days to Die 3.5, and for 3.5 only
(pre-release 5 was for 3.4); section numbers refer to the included `README.txt`. The newest favors have been tested in
play, but most of the rest has had only limited play-testing so far, multiplayer above all, so please report what you
find.

## Highlights
- **For 7 Days to Die 3.5.** This build needs game 3.5, 0-SCore 3.5.8.1508 or newer and 0-XNPCCore 3.5.00 with its Voice
  Control 3.5.00. SC's people live on the stockpile alone, followers can drive your vehicles, and a resident's home jobs
  open from SC's own **Jobs...** row.
- **Recruiting starts with a home visit.** Every survivor you ask first comes to see your home, and says yes or no by
  your community's morale: an ordinary survivor at 50 or more, a skilled one at 80 or more, a desperate one at any
  morale (section 3).
- **Favors by who asks, and four new ones.** An ordinary survivor asks you to secure the nearest building of the right
  difficulty or to bring supplies, a skilled one to secure a building or bring gear that fits their specialty. Any of
  them may instead ask you to deal with a raider crew holed up near your home, find a keepsake, settle a debt with an
  enclave or find their missing partner, who then joins too. For most favors "Come with me." brings the survivor along,
  and they join with +4 Bond if they were at your side (section 3).
- **New facilities at home.** A lounge with game night, the pool tournament and card night; a kitchen of working stoves
  where food cooks faster; an infirmary that treats members for free each morning, where patients lie in bed and a medic
  does her rounds; and latrines, which a community of 4 or more needs and a resident cleans (section 4).
- **The gym and the range.** Weight bars, bench presses, treadmills and a punching bag make a gym, and targets with a
  clear lane make a range. Your residents train there each day, and **Assign** sends one to train now. While the gym and
  the range work, they also give your members and every player in the community more XP (the gym more health too;
  section 4).
- **Facilities cost to run.** The Facilities tab's buttons cost the player who presses one Influence, with the price on
  each button (Repair and Edit area are free). From level 2, the kitchen, the infirmary, the lounge, the gym, the range,
  the wells and the dew collectors each take 1 Materials a day in upkeep, and one the stockpile can't pay stops until
  you **Repair** it (section 4).
- **Areas you set.** **Edit area** sets which blocks count as a facility, where your residents roam by day and the safe
  area where they take cover; **Everyone to the safe area** sends every resident at home there until **All clear**. You
  set an area with the numpad while you walk around (section 4).
- **Farming.** Only the crops you grow count, medicinal crops give medical while a medic is at home, and **Boost
  Yields** doubles a day's harvest while a gardener is at home, for 5 Bags of Fertilizer (made at the new Compost Bin)
  and 35 Influence (section 4).
- **Bigger bundles by default.** A Small, Medium and Large bundle hold 3, 5 and 7 units (luxuries 2, 3 and 4), each
  resource can have its own sizes, and depositing earns 2 Influence a unit (4 for medical, ammo and luxuries;
  section 5).
- **Linked storage shows pages,** a screen's worth at a time, so the game no longer draws every slot at once. The
  search, Sort, Take All and the stash buttons still work on the whole storage, and so do AshfallUI's loot tabs
  (section 5).
- **Supply runs in a lent vehicle.** With 0-XNPCCore 3.5.00, lend a car or truck to supply runs, and a supply or mining
  runner drives it to the site and back, up to 1500 m away, for up to twice the loot. A runner near you now clears her
  site room by room and brings home what she loots (section 8).
- **Voices and gestures.** Raiders have eight voices of their own, with 112 taunts in each, and a taunt fades with
  distance like any voice, so you can tell where a raider is. Members talk while they train or clean, gesture with what
  they say, and in single player pausing the game pauses the voices. 884 recorded lines in each of the 16 survivor
  voices (776 in pre-release 5; section 16).
- **NPC gear by tier.** An NPC's weapons follow their tier in quality, and no NPC spawns with a quality 6 item; daytime
  spawns follow your gamestage, and early raiders carry guns more often. With Weapons of the Apocalypse survivors and
  raiders also carry its melee weapons and with EFTX its guns, and an EFTX automatic set to full auto fires short bursts
  (section 15).
- **Your members.** Each resident shows on your map and compass with their name, no trap hurts your members, Cowardly
  members shelter only when something is after them, and about one new recruit in three joins with a hidden trait you
  learn in time (section 4).

## Requirements and updating

- **7 Days to Die 3.5 only.** This is the first SC build for game 3.5; the build for 3.4 is no longer updated.
- **0-SCore and 0-XNPCCore.** 0-SCore 3.5.8.1508 or newer, and 0-XNPCCore 3.5.00 with its Voice Control 3.5.00 (the
  Voice Control DLL is included in the 0-XNPCCore folder). Easy Anti-Cheat must be off (SC is a Harmony mod).
- **Multiplayer: every player needs this same build.** SC's network protocol is now 31 (13 in pre-release 5). A player
  on another SC build is told the versions differ when they join, and SC's windows stay empty for them until they
  update.
- **LandClaimUpgrade 1.6.2.** The bundled LandClaimUpgrade is now 1.6.2 (1.6.0 in pre-release 5). 1.6.1 fixed a cleared
  POI that a despawned ambush sleeper still blocked, and 1.6.2 is its build for game 3.5, which changed how buffs are
  added: the "Your Land Claim" buff works there. Its own network protocol is still 4. In multiplayer put 1.6.2 on the
  server and in every player's game; a player without LandClaimUpgrade can't join. In single player it stays optional
  (section 19).
- **The server's settings count.** The game sends the server's `Config/blocks.xml` to every player, so the limits, the
  prices and the bundle sizes are the server's (section 21).
- **Your edited settings.** Many defaults changed (the bundle sizes, the Influence a deposited unit earns, how far
  raiders' taunts carry) and many settings are new. If you changed settings, make the same changes in this build's
  `Config/blocks.xml`; `GameNightHours`, `PoolHours` and `CardNightHours` are now `GameNightMinutes`, `PoolMinutes` and
  `CardNightMinutes`.
- **Saves.** Start a new game (section 1). Pre-release 5 was a build for game 3.4.
- **Updating.** Coming from an earlier pre-release, delete the old `Mods\SurvivorCommunity` and `Mods\LandClaimUpgrade`
  folders before you extract the zip, so no old files are left behind.

## Game 3.5, 0-SCore 3.5.8.1508 and 0-XNPCCore 3.5.00

- **For 7 Days to Die 3.5:** this build needs game 3.5, 0-SCore 3.5.8.1508 or newer and 0-XNPCCore 3.5.00 with its Voice
  Control 3.5.00; the build for 3.4 is no longer updated. What 3.5 broke is fixed: buffs SC gives or blocks (the game's
  buff call changed), gifts to SC's people (0-XNPCCore's gift call changed), and the talk's hide rows for "Jobs and
  orders", a row 0-XNPCCore 3.5.00 no longer has (they logged a failed patch).
- **SC's people live on the stockpile alone (with 0-XNPCCore 3.5.00):** members, outpost stand-ins and the enclave people
  you enlisted get no hunger or thirst from SCore, no needs warning from Voice Control and never leave you over neglect,
  and 0-XNPCCore never takes food or drink from your chests for them; the community's stockpile feeds them, as before. A
  companion you hired and pay keeps 0-XNPCCore's needs.
- **Food and drink as gifts are refused:** given to a member or a stand-in, they come back with "Dana eats from the
  community's stockpile: pack food and drink at a packing station instead.", as coins are refused. 0-XNPCCore 3.5.00
  takes food and drink as gifts from nobody, so an enclave person you enlisted refuses them with its own line. Setting:
  `MemberRefuseFood` (true); false: members and stand-ins answer with 0-XNPCCore's line too.
- **For 0-XNPCCore's public 3.5.00:** a member you lead says a line when you put things into or take things out of
  their pack in the member panel (0-XNPCCore's backpack reply), on the host too; a supply runner no longer says "I've got
  no gas cans or repair kits." before setting off and after parking; and the log's `voice capture:` lines name each line
  Voice Control speaks for SC's people that has no recording in SC's voices yet (once per line).
- **SC's raiders keep their aim and armor as before:** 0-XNPCCore 3.5.00's bandit aim roll (a shot missed on purpose) is
  off for SC's raiders (wild, in raider bands and in raider enclaves) while their Shooting stars aim them (`ShootingSkill`),
  and its flat tier armor bonus is off for all of SC's people: only the armor they wear protects them
  (`RaiderArmorResist`, `SurvivorArmorResist`). Their aim delay and their tier's damage stay.
- **No footwork while holding ground:** a member on watch, one told to stay, or one sheltering doesn't sidestep or roll
  away in a melee fight (0-XNPCCore 3.5.00's footwork); she fights where she stands.
- **The talk's Jobs... row:** 0-XNPCCore 3.5.00 dropped "Jobs and orders", a resident's way to her home jobs. SC's own
  **Jobs...** row on a resident of yours at home opens 0-XNPCCore's order wheel on her Jobs page once the talk closes: wood,
  plants, crops, Butcher, Base Repair and Combat Repair. Followers keep the Jobs page on the hold-E ring.
- **A Character button in the member panel:** the figure beside the panel's close button opens 0-XNPCCore 3.5.00's
  character sheet for that member (vitals, armor, stance, trust and progress). The sheet only shows their gear: change
  it in the panel. **Character...** in the talk still opens
  SC's panel, and 0-XNPCCore's new **Open backpack** row doesn't show on members, stand-ins, enclave or band people (it
  would open the same panel).
- **Smaller fixes for 0-XNPCCore 3.5.00:** the Read page's magazine rows keep the read count 0-XNPCCore shows on them; a
  member and a player no longer greet each other while either rides a vehicle (the greeting waits for the ride's end);
  `sc xnpc` counts all of the above. The guide, the README and the console help name 0-XNPCCore 3.5.00's rows
  (Character..., Radial menu, Jobs...). Nothing new is saved, and the multiplayer protocol stays 25.

## Recruiting and favors (section 3)

- **Recruiting starts with a home visit:** every survivor you ask first wants to see your home. "Come with me. I'll show
  you." and they come with you (on foot or in your vehicle, free, toward the party size of 8 and not toward your
  followers); "Wait here. I'll handle it myself." and "Change of plans - come with me." send them to wait and pick them up
  again, and they wait where they stand if they lose you. After about 20 seconds inside your land claim with you, they
  have seen enough, and "So, what do you think?" gets their verdict on your community's morale: an ordinary survivor says
  yes at 50 or more, a skilled one at 80 or more, a desperate one at any morale, and nobody with a full roster. A yes makes
  them a guest at your home who asks their favor in the same talk; a no makes them a guest for 2 days ("Things are better
  now. Take another look." asks again), then they leave. At most 3 survivors visit or wait at once. The talk card shows the
  morale they need. A favor taken on before this update keeps the old way. New settings: `VisitMoraleT1` (50),
  `VisitMoraleSkilled` (80), `DesperateChance` (70% / 15% / 10% by tier), `VisitLookSeconds` (20), `VisitRefusedDays`
  (2), `MaxGuests` (3), `EscortLeashMeters` (150) and `EscortLeashSeconds` (60). The favor texts now say "favor".
  Multiplayer: the server and every client need this version (the protocol is now 28).
- **The favor after the yes depends on who asks:** an ordinary survivor asks you to secure a building or bring supplies,
  a skilled one (tier 2 or 3) to secure a building or bring two or three items that fit their specialty (a medic asks
  for antibiotics or first aid kits, a cook for a cooking pot or honey; "Here's the gear you asked for. Come join my
  community." hands them over). The building is now the nearest one around your home of the right difficulty (tier 1-2,
  3-4 or 4-5 by the survivor's tier), looked for within 300 m, then 600 m, then 1,000 m. "Mark it. Come with me." and
  they come along to clear it with you, on foot or in your vehicle, and join on the spot with +4 Bond if they were at
  your side when it was cleared ("We did it. Come join my community."); "Mark it. I'll handle it myself." and they wait
  at your home. Each specialty asks for its gear in its own words, and the gear is taken the lowest quality first; of
  equal quality, the backpack before the toolbelt; the item in your hand only when nothing else will do: plain items
  only (no mods, no cosmetics). Guests waiting at your home now and then say something as you pass by. A favor asked
  before this update stays as it was; one not asked yet is asked again by these rules. New settings:
  `FavorKindWeights`, `FavorPoiTiers` (1-2 / 3-4 / 4-5), `PoiFavorMaxRange` (1000), `EscortBondBonus` (4) and
  `SkillFavors` (the items by specialty). Multiplayer: the server and every client need this version (the protocol is
  now 29).
- **A new favor: raider trouble.** After their yes, a survivor may ask you to deal with a raider crew holed up in a
  building around your home (3, 4 or 5 raiders by the survivor's tier, at least 180 m from your home and from any
  other community's). "Come with me." and they come along to fight beside you; "I'll handle it myself." and they wait
  at your home. Either way the crew is marked on your map in red from then on. The raiders shoot on sight and hold
  their building: they give up the chase about 100 m from it and go back, and they don't come into any community's
  home. Saving and loading keeps them, and the ones you killed stay dead. Once the last of them is dead, "Those
  raiders won't bother anyone again." and the survivor joins, with +4 Bond if they were at your side. If the crew is
  gone some other way (an admin's console command, or bands turned off), you are told and the survivor asks for
  another favor; if the survivor dies, the crew is gone once no player is looking its way, never in front of you. New
  setting: `RaiderTroubleSize` (3 / 4 / 5). Multiplayer: the server and every client need this version (the protocol
  is now 30).
- **Two more favors: a keepsake and a debt.** A survivor may now ask you to find a keepsake they left behind (one of
  thirteen, each with its own icon: a faded photograph, a wedding ring, a pocket watch, a teddy bear and more) in a
  building near where you met them: "Come with me." and they come along, or "I'll handle it myself." and they wait at
  your home. Once you have taken it on, a small box waits in a room of the building, with a marker once you are inside;
  search it, bring the item back ("I found this in your old place.") and they join, with +4 Bond if they were at your
  side when you found it. If the item leaves everyone's hands for half a minute, it goes back in its box. Or they owe a
  known enclave near your home a bundle of one resource: pay it to the enclave's leader ("I'm here to settle <name>'s
  debt."; the enclave's standing does not change), tell them "Your debt's settled." and they join. If that enclave turns
  hostile to you or is gone first, they ask another favor instead. Favors no longer send you to a building inside
  anyone's land claim (a building to secure included). New settings: `DebtEnclaveRange` (3000) and `KeepsakeItems`.
- **A new favor: find their partner.** A survivor may now tell you their partner went into a building near where you
  met them and never came back. "Come with me." and they come along to look, or "I'll handle it myself." and they
  wait at your home. Once you have taken it on, the partner waits inside the building, with a marker once you are
  inside: "Your partner sent me. Let's get you out of here." and they come with you. Bring them into your home's land
  claim, then tell the survivor "You're both home. Come join my community." and both join (+4 Bond if the survivor came
  along); a partner who wandered off follows you again with "Change of plans - come with me.". If the partner dies or
  can no longer join with them, the favor fails and the survivor leaves; if the survivor dies, the partner leaves. Asked
  only when your community has room for two more. Multiplayer: the server and every client need this version (the
  protocol is now 31).
- **Fixed: one community's favor no longer ends another's.** With several communities, a favor that ends in one
  community no longer closes another community's journal quest for the same survivor; theirs goes on.
- **Fixed: the quest tracker clears when a favor is done.** The quest tracker on the HUD no longer keeps showing a
  favor's objectives after the favor is done in a talk.

## The lounge and recreation (section 4)

- **The lounge:** seats and powered TVs in one room of the base make a lounge, which lifts morale (+2, +4 or +6 by its
  level, more with an entertainer at home). Couches, sectional sofas and armchairs, office chairs, bar stools, benches,
  pews, camp and folding chairs count; a TV counts while it is powered and switched on. Two pieces make level 1 (free), four
  level 2 and eight level 3, which you buy with 6 and 12 materials on the Facilities tab - before the room is ready too.
  Buying a level gives you the seats it adds: two Ugly Chairs for level 2, four sectional sofa pieces for level 3, each in
  the style you pick when you place it. Only the best room counts, and the tab names the pieces too far away (section 4).
- **A checklist while you stand in the lounge:** a small panel at the right of the screen names the lounge, its level and
  what its next level still needs ("Seats and TVs for level 3: 5 / 8", "TVs switched on: 1 / 2"), ticking off each part.
  It goes away when you leave the room. FacilityHud turns it off.
- **Powered TVs:** craft them at a workbench (the game's 11 TV models, picked with Shape). Wire one up and switch it on: its
  screen lights up and it counts toward the lounge (section 18).
- **Lights out doesn't empty the lounge:** a TV that was on when you ordered Lights out still counts while its generator is
  off for the night, and at dawn until the base has seen it on again.
- **The round of drinks needs a lounge now:** Pour a round has moved from the Campfire to the Lounge on the Facilities tab,
  and it needs at least two seats or powered TVs together in one room. A drinker's round still counts as her drink.
- **Entertainment** now also lifts the lounge's morale, a tenth more per star; its card no longer says "coming later".
- **Recreation:** a new Recreation row on the Facilities tab, right below the Lounge, starts three activities, each once a
  day and free: **game night** (+10 morale for 60 real minutes) with a Video Game Console within 2 blocks of a powered TV
  that is switched on, both in the lounge; **the pool tournament** (+6 for 60 real minutes) with a pool table in the
  lounge and 2 residents at home who aren't down, won by one of them (+5 mood for as long); and **card night** (+4 for 60
  real minutes, started from 18:00 to midnight) with Cards and Board Games in any container in the base and a lounge of
  level 1. An entertainer at home makes each more. Together they give at most +15, on top of the facilities' +20 (section
  4, Recreation).
- **New:** the Video Game Console (workbench: 6 electrical parts, 6 polymer scrap, 1 forged iron), its own model and icon,
  set on a table beside a TV; Cards and Board Games (backpack: 8 paper, 2 wood, 2 cloth), with its own icon too; and the
  game's pool table can be crafted at a workbench (40 wood, 10 cloth, 4 forged iron, 10 nails). Consoles and pool tables
  don't count toward the lounge's level.
- **Facility boosts and sessions last in real time:** game night, the pool tournament and card night now each last **60 real
  minutes of play** (`GameNightMinutes`, `PoolMinutes`, `CardNightMinutes`, 1 to 1440), and the pool winner's mood lasts as
  long as the tournament's boost instead of the rest of the day. Their time runs only while you play: the pause menu stops
  it, and a community with none of its players online keeps the time it has left. The Recreation row shows the minutes left
  (a player in multiplayer sees the same), and a save and a reload keep them. A gym session, a bow session at the range and
  a latrine job count real minutes of play the same way, and so does the range's check for a stalled session: the pause
  menu, a community with none of its players online or a change of the game's time no longer moves them. Each activity is
  still once a game day, and the latrines' 3 days, the dry-out's 5 days and the watch's fatigue still count game days.
  `GameNightHours`, `PoolHours` and `CardNightHours` are no longer read: the log names the new setting if your config still
  has one. A game night or tournament running in an older save keeps what it had left (at your day length, at most 60
  minutes). A bow session at the range now waits for its own length (`RangeBowSessionMinutes`), not the gym's, before it
  counts as stalled.
- **Facilities, the lounge and the latrines give at most +20 morale together;** what they cost you is never capped.

## The kitchen and working stoves (section 4)

- **Working stoves:** craft a Working Stove at a workbench and pick one of 8 models: three gas ranges, two electric stoves and
  three wall ovens. Each cooks everything a campfire cooks, with the same tools. Gas stoves burn gas cans (nothing else goes in
  their fuel slot), one can for 10 seconds of cooking (the game's own value is 2 seconds; setting `StoveGasSecondsPerCan`),
  and go out by themselves once the food is done. Electric stoves and wall ovens need power: set an Appliance Plug against
  one and wire it up like a light. Without power their cooking waits, and a member cooking at one gives it up after 10
  seconds. A stove shows flames or a glow only while it cooks, and like a campfire its heat draws zombies (section 4, The
  kitchen).
- **Repair a stove you find:** hold E on a gas range, an electric stove or a wall oven in a building and pick Repair into a
  working stove (5 forged iron, 2 mechanical parts, 2 electrical parts and a metal pipe). It has to be empty and searched,
  and only where you could build.
- **The kitchen:** working stoves make the community's kitchen, on the Facilities tab where the Campfire was. One, two or
  three working stoves within 5 blocks of one make levels 1, 2 and 3; from level 2 it also needs a fridge with a powered
  plug. Levels 2 and 3 cost 6 and 12 materials and come with the stove (and at level 2 the fridge and plug) they add. Food made
  at the kitchen's stoves takes 10%, 20% or 30% less time, for you and the members alike, and a cook at home cooks 2% faster
  per Cooking level wherever she cooks. The checklist panel shows in the kitchen too. Lights out doesn't keep an electric
  stove counting: it counts only while it has power.
- **The feast and rationing moved to the Kitchen,** and a feast can be cooked at a working stove or a campfire. Each working
  stove counts toward the Facilities morale like a campfire.
- **Members cook at the stoves:** a resident crafting at a working stove uses it like a campfire and fetches gas cans for it
  (about one for every 10 seconds of cooking), never wood. An electric stove with no power isn't offered.
- **Fridges hum only with power:** the game's fridges are quiet until a powered Appliance Plug touches them.

## Latrines (section 4)

- **Cleaning the latrines is a resident's job:** **Clean the latrines** on the Latrines row now asks you to pick a resident
  instead of cleaning them at once. The water (1 per latrine) leaves the stockpile when she starts, and she cleans for **5
  real minutes** at the nearest porta potty, facing it (beside the land claim block when the base has only the pit), mopping
  and wiping by turns with empty hands; when she is done they are all clean for another 3 days. The button works once they
  are dirty and there is the water. While she cleans she is as busy as a trainee: no runs, outposts, watch, work or other
  jobs, and a fight or an enemy near pauses her. Go far enough away that she unloads and she keeps cleaning, so the job can
  be done by the time you're back. One resident cleans at a time; pick her again to stop her. **Stopping her, or anything
  else that ends the job early** (hurt, sick, no latrine she can get to, not done within twice its length), **gives no water
  back** and leaves them dirty. The row's notes and her card say how long she has left, and every player near her sees her
  clean. The new setting `LatrineCleanMinutes` (default 5) sets how long it takes (section 4, Latrines).
- **The latrine cleaner cleans at a latrine:** she now looks for a spot all around a porta potty - in front of its door
  first, then beside it, behind it, or a step further out where she can still see it - and grass, a flat tire or a low
  pile next to it no longer keep her away. She tries every porta potty before the land claim block, gives up a spot she
  can't get to quickly, and the log says which latrine she cleans at and why she left one. With only a pit latrine she
  still cleans beside the land claim block (a pit has no block of its own). **New:** when the job ends before she has
  cleaned at all (you stop her on her way, or there is no latrine she can get to), the water comes back.
- **Latrines:** a community of 4 or more needs one latrine for every 6 members. Enough of them lift morale a little; each
  one short costs 2. Porta potties anywhere in the base count (craft them at a workbench in any color, or claim a building
  that has some), and you can dig one pit latrine for 2 materials. Toilets don't count yet: there's no running water.
  Latrines nobody has cleaned for 3 days are dirty and count as missing; a resident cleans them for 1 water each once they
  are dirty (above). With no latrine in the base their days stand still: one put back is as clean, or as dirty, as they were
  when the last went (section 4).
- **Latrine sickness:** while a community of 4 or more is short of clean latrines, each member at home may fall sick in the
  morning, 5% for each latrine missing. A sick member loses 10 mood, goes on no supply runs, watch, work shifts or outpost posts and doesn't
  count toward the defense rating, for 2 days or until the infirmary or a medical unit treats her the next morning. Her
  card says "Sick (2 days)". `LatrineSickness` turns it off.
- **Iron Stomach** never gets sick from the latrines; its card no longer says "coming later".

## The infirmary (section 4)

- **The infirmary:** a medical cabinet in the base with a hospital bed or gurney near it makes the community's infirmary, a
  new row on the Facilities tab. Open or closed, both count (a closed one you empty and close turns into the open one), and
  one in a building you've claimed counts too; a bathroom medicine cabinet doesn't. Beds, IV stands, sinks and X-ray
  viewers within 6 blocks of the cabinet (2 up or down) count:
  level 1 needs one bed, level 2 two beds, an IV stand and a sink, level 3 three beds and a powered X-ray viewer. Levels 2 and
  3 cost 6 and 12 materials and come with what they add. Curtains around the beds are welcome but never needed. Hospital
  beds still count as beds to sleep in. The tab and the checklist panel name what a level still needs and what is too far
  away - a bed or an IV stand only within 12 blocks of a medical cabinet, never a sink (section 4, The infirmary).
- **Infirmary Furniture and the X-ray Viewer:** craft both at a workbench. Infirmary Furniture places a hospital bed, a gurney,
  a medical cabinet (closed or open) or an IV stand; its closed medical cabinet holds 12 slots of storage and starts empty,
  never with loot. The X-ray Viewer lights up while it has power (5) and its wire is switched
  on, and only then counts.
- **Free care:** every morning the infirmary treats 1, 2 or 3 members at home for free, by its level, the sick before the
  injured; with a medic at home every medical unit heals one more. **Treat everyone** on its row treats every sick or
  injured member at home at once, at the usual price in medical units, once a day.
- **Patients:** by day the sick and injured at home lie in the infirmary's beds until they are well, the most hurt first,
  one to a bed. A fight near them, a base attack, a talk, an order or a job gets them up, and at dusk they go to bed as usual.
  A badly hurt member who carries a bandage or a first aid kit uses it first and lies down after.
  They lie in 0-XNPCCore's sleep posture; without it nobody lies down and the rest of the infirmary works. `InfirmaryPatients`
  turns it off.
- **A medic's rounds:** every 3 game hours (`InfirmaryRoundHours`) a medic at home walks to each patient's bed and checks on
  her. After Treat everyone a medic sees each treated patient in bed, using a medical item of her own on her when she has one
  and the patient is missing health (nothing is used on a patient at full health).
- **Curtains:** a patient lying with a clean curtain within 2 blocks of her bed gets +5 mood (`InfirmaryCurtainMood`).
- **Dry out:** a member you know drinks can dry out in the infirmary: pick her with Dry out on its row. After 5 days at home
  with a medic there (someone else) she never drinks again; the days wait while she is away or there is no medic or
  infirmary, and the morning's summary says why. Pick her again to stop.
- **Patients keep going to their bed:** a Voice Control chat with a patient on her way to her infirmary bed no longer
  sends her off to wander. She stops and turns to you, and walks on to her bed as soon as the chat is over; a patient
  lying in bed, or a medic on her rounds, goes on the same way. The pause menu no longer counts against her walk. When
  she has no way to her bed (one upstairs she can't get to), she no longer walks to the floor under it: she waits and is
  put beside her bed while nobody is looking, then lies down (as a trainee is put at the gym, `TrainingPlaceUnseen`).
  If she gives up a walk, the log now says where she stopped and the first step she couldn't take.

## The gym and the range (section 4)

- **The gym:** weight bars, bench presses and treadmills in the base make a gym, a new row of the Facilities tab. One, two
  or three pieces within 5 blocks of one make levels 1, 2 and 3; levels 2 and 3 cost 6 and 12 materials and come with the
  piece they add. Every resident at home gains 2, 4 or 6 XP a day, split by the equipment: weight bars and bench presses
  train Fighting, treadmills train Cardio (a weight bar, a bench press and a treadmill at level 3: 4 Fighting and 2
  Cardio). A Fitness trainer at home raises both; a Brawler learns Fighting faster. Craft Gym Equipment at a workbench
  and pick the model as you place it (section 4, The gym).
- **Punching bag:** the gym's third kind of equipment is here - a red bag on a steel stand, the mod's own model, one block
  wide and three blocks tall. Pick it with **Gym Equipment** (hold Reload, Shape) after the weight bar, the bench press and
  the treadmill; it faces you when placed. It trains **Fighting and Cardio, half and half**, both in the gym's daily XP and
  on **Assign** (Both). A resident assigned to it stands right in front of the bag, across it from the post, square to it
  (beside it only when that spot is taken, a block lower than the bag, or she can't get there; behind the post only when
  no other side is free), and hits it with her melee weapon or bare hands without damaging it; your own hits damage it like
  any block. A resident who holds a gun swaps it for her melee weapon (or bare hands) at the bag and gets her gun back when
  the session ends - finished, stopped or cut short, even across a save and reload. She keeps what she holds instead when
  something else changed her hand in between (a fight, you, or the NPC framework's night torch) or the gun would not go
  back after three tries; if you changed her weapon pair meanwhile, she gets the pair's gun, and nothing when the pair has
  none. The bag **sways on its chains** when anyone hits it (a few degrees, away from the hit), and every player near it
  sees the same. Pick it up to move it.
- **Punching bag, taller and new materials:** the bag now stands **three blocks tall** - the post is longer and the bag
  hangs about half a block higher (from about 0.8 to 1.9 m), so you punch it at chest height. The stand is matte steel with
  no shine, the bag looks like woven fabric up close, the tape round its middle has a slight sheen and the straps are
  leather. **A bag placed with an earlier build** (two blocks tall) keeps its two blocks: it still works and counts, its
  top just pokes about a third of a block into the cell above. To make it three blocks tall, **pick it up and place it
  again** (repair it first: a damaged block can't be picked up) where it has three free blocks of height: under a ceiling
  only two blocks high it now pokes into the ceiling and can't be placed there again. **Never place a new bag straight on top of an old one** -
  the game now refuses that spot, because picking the old one up later would take the new one's bottom block with it and
  leave its top behind. If two of your old bags already stand one on the other, **pick up the top one first**.
- **Sparring day:** once a day, for 2 food, the four residents at home with the lowest Fighting spar for +10 Fighting XP
  each. It needs a gym.
- **The range:** shooting range targets and target posters in the base make a range, each with a clear lane: 3 or more
  blocks in front of it that a bullet passes, and a spot to stand 3 or more blocks back. One, two or three targets with a
  lane make levels 1, 2 and 3. Craft Range Targets in your backpack; they face you when placed and turn only in quarter
  turns (the game's shooting range target and target posters now always do). The range's Shooting XP goes
  to residents who fired a practice bout that day (`RangeXpNeedsBout` false gives it to everyone at home each day) (section 4,
  The range).
- **Target practice:** by day, residents with a firearm and 8 rounds walk to a spot in a target's lane and fire 8 real rounds
  at it, one shooter to a target; the better the shot, the farther back they stand (up to 3 blocks plus 2 for each Shooting
  star). The residents with the lowest Shooting go on their own, 2 bouts a day for each target, and the Range row's **Target
  practice** button (once a day) sends someone to every free target now. A resident who fired a bout gets the range's
  Shooting XP at the next day's start, once. Practice shots never damage blocks and hit nothing but enemies (zombies,
  hostile animals, raiders and hostile survivors), a burst gun's whole burst included, even one a fight interrupts (it stops
  there); they spend real rounds but don't wear the gun, and a resident
  who took her gun out over her melee weapon puts it back once she is free. An enemy near, a fight or nightfall ends a bout
  at once; a resident whose bout ended before she fired goes after the others for the rest of the day (section 4, Target
  practice).
- **Assign at the gym and the range:** a new Assign button on the Gym and Range rows sends a resident to train now. At the
  gym, pick Fighting or Cardio (her weaker skill first): she trains beside a free piece for 15 real minutes for 8, 12 or 15
  XP by the gym's level. If she gets stuck on her way to it (20 seconds without getting anywhere, or not there a minute
  after she got close), she tries another side; a long walk there doesn't count as stuck, and two trainees never share a
  spot. At the range, 2 Ammo units become rounds of her gun's ammo; she fires them in strings of 30, walks up to the
  target after each and reacts to how many hit it, and all the rounds pay 45, 70 or 90 Shooting XP by the range's level. A
  trainee takes no orders until she is done or you stop her (pick her again). She trains by day and by night; a fight or
  an enemy near pauses her, and getting hurt or sick ends it, paid for what was done. Rounds never handed to her go back
  to the stockpile (section 4, Training on assignment).
- **Gym sessions pay more:** a gym session now pays **20, 40 or 60 XP** at gym levels 1, 2 and 3 (`GymSessionXp`, was
  `8,12,15`).
- **Bows and crossbows at the range:** Assign on the Range row now takes a resident with a bow or a crossbow and plain
  arrows or bolts (still not a launcher). 1 Ammo unit pays for a 15-minute session; she is handed 10 arrows from it,
  fires them as a string, walks up to the target, gathers her arrows, reacts to her score and walks back for the next.
  Lost or broken arrows are replaced free and any she leaves lying despawn (you can pick one up while it lies, but its worth
  comes off her refund). The whole session pays the same 45, 70 or 90 Shooting XP as the firearm assignment; a string
  counts by the arrows it fired, so one that fires nothing trains nothing. Stopping her early pays for the minutes trained
  and gives back the unused share of its ammo, less the worth of the session's arrows she no longer has (the ones in her
  bag are taken back first), so a quick stop never leaves you extra arrows. Automatic daily bouts stay firearms only
  (section 4, Training on assignment).
- **A trainee no longer ends up under her spot:** when a resident training at the gym or the range (assigned, or at
  automatic target practice) has no way to walk to her spot (a raised deck she can only reach through the house, say), the
  game's route used to take her as close as it could - often the ground right under the spot - and she stood there. Now
  she never walks such a route. She stops, and as soon as nobody is looking at her or at her spot she is simply put on it
  and trains (in multiplayer, no player may be looking). If someone keeps looking for a minute, she gives that spot up: at
  the gym she tries another side of her piece; at the range that string ends and its target is left out of her strings for
  the rest of the session (with every target left out, the session ends, as when she can't get to her gym piece); an
  automatic bout just ends. A resident cleaning the latrines walks to her latrine the same way: a spot given up there, she
  tries another side of it, then the next latrine. This works while a player is within about 25 m of her and her spot;
  farther off she walks as before, and it takes over once someone comes near. The new settings `TrainingPlaceUnseen` (on)
  and `TrainingPlaceWaitSeconds` (60) change this (sections 4 and 20). A trainee who finds nowhere to stand beside her
  gym piece (walled in, or on a pillar) gives up after about 20 seconds and the session ends; before, she stood there
  until the session ran out.
- **Console:** `sc route <id|name> [x y z]` shows a resident's route to her training spot, or to any block: whether it gets
  there, where it stops and which way it goes, her way back from the spot and the first step on it she can't take, and the
  game's own route without the NPC framework's rules; `sc route` alone counts what happened this session.
- **Fitness and Firearms Instructor** now roll for new survivors like Construction or Recon, and they work: a trainer or an
  instructor at home makes the gym's or the range's training a tenth more per star. **Brawler** and **Gun Nut** no longer say
  "coming later" (Firearms Instructor and Gun Nut say it again only if `RangePractice` is switched off while
  `RangeXpNeedsBout` is on, when the range gives no XP).
- The checklist panel shows at the gym and the range too.
- **The gym and the range give bonuses:** while the range works (level 1 or more, not stopped) your members gain 25%
  more Shooting XP and 15% more Wits XP, and every player in the community 25% more XP for kills with a gun, a bow or a
  crossbow and 15% more for looting. While the gym works the members gain 25% more Fighting XP and 20 more max health,
  and every player 25% more XP for kills with a melee weapon, a tool or bare hands and 5 more max health. From gym
  level 2 the members also gain 25% more Cardio XP, and injuries come a fifth less often: a member escapes one in five
  on supply runs, at outposts and in base fights (there before the Meds, so she needs none; the news counts those who
  shook it off), and a hit gives a player a sprain, a laceration, an abrasion, a stun or bleeding 20% less often. Extra
  max health fills as you heal, and goes again without hurting anyone. A stopped gym or range gives none of it. The Gym
  and Range rows on the Facilities tab list the bonuses, dim until they apply, and the guide's The gym and range tab
  tells them. Each number is a setting (`RangeShootingXpBonus`, `GymMemberHealth`, `GymInjuryCut` and the rest, 0 turns
  one off); four more are values offered to mods with skill XP of their own. Nothing new is saved, and the multiplayer
  protocol stays 24.

## Farming, food and water (section 4)

- **Farm plots count only what you grow:** wild crops near your base, and the ripe crops already standing in a
  building's garden, no longer count. Every crop you grow from a seed does, at every stage; harvest a wild one and plant a
  seed in its place, and it counts. After the update, the base's crops are counted anew the first time you are home
  (section 4).
- **Medicinal crops give medical:** aloe, goldenrod and chrysanthemum no longer count as food. They give 1 medical a day
  per 5 plants, but only while a survivor with the Medicine specialty is at home, and a good medic makes it 1 per 4 or
  1 per 3. Goldenrod and chrysanthemum count now too. Cotton and hops give nothing yet; coffee is food (section 4).
- **The Farm plots facility** lists the food, medicinal and other crops apart, with what each gives a day, and the new
  settings `CropsPerMeds`, `MedicCropsPerMeds`, `MedicinalCrops` and `OtherCrops` sort and tune them, other mods' crops too
  (sections 17 and 20).
- **Boost Yields, the Bag of Fertilizer and the Compost Bin:** the Facilities tab's Farm plots row has a new button,
  **Boost yields (35)**. Once a day, while a resident with the Gardening specialty is at home, it takes 5 Bags of
  Fertilizer from your bag or toolbelt and 35 Influence, and the harvest at the end of that day is doubled: the food
  crops, and the medicinal crops if a medic is at home then. Crops left over are dropped first, so 5 food crops give 2
  food. The button is dim with "No gardener at home", "Already boosted today", "Nothing to harvest yet" or "Needs 5 Bags
  of Fertilizer", and the row's notes say "Boosted today: tomorrow's harvest x2" until the day ends. A refusal gives the
  bags back, and the Influence history lists the payment. The **Bag of Fertilizer** is crafted at the new **Compost
  Bin** from 2 rotting flesh and 4 plant fibers (5 minutes), and found in farm trucks, produce baskets, pig troughs and
  now and then in the trash. The Compost Bin is a crafting station with its own model, a green rolling bin made into a
  composter, two blocks tall, crafted at a workbench from 20 polymer scrap and 2 forged iron and taken back when empty
  and in your land claim. Settings: `BoostYieldsInfluence` 35, `BoostYieldsFertilizer` 5, `BoostYieldsMult` 2 (1 or
  less: no button) and `FertilizerItem` (another mod's item can stand in). The guide's Facilities topic has a Farm tab.
  A boost is saved with the community, and the multiplayer protocol is 25: the server and every player need this
  version.
- **The morale's Food line counts the crops:** it goes by the same days of food as the community window shows under
  the food, so what the garden, the outposts and the allies bring in each day counts; before, it went by the stock
  alone. The days show beside it now, "Food (4 days left)". 17 food at 10 a day, with a garden making 6 of them, lasts 4
  days: +8, where it was 1 day and -4. When what comes in feeds everyone, Food is +20. Neither rationing nor a Boost
  Yields night makes the days look better (the window's days under the food leave a boosted harvest out too), and
  hunger is -20 as before, with no days beside it.
- **Restocking ends hunger and thirst the same day:** once the stockpile holds enough food for everyone for tonight
  (what your garden adds counts, and so does rationing you enacted today), the community stops being hungry a few seconds
  later, with a message: the morale and mood penalties go and your survivors are no longer slower and weaker. It used to
  last until the next day. On a day that began hungry, the hunger comes back if the stockpile drops below that again
  (taken out, a feast, a round of drinks) or tonight's meal grows (the cook or gardener away on a run, a new member
  moving in, rationing called off), with a message too; a day that began fed never turns hungry. Water works the
  same way, with your wells and dew collectors counting. Each new day still checks again (section 4).

## Facility costs and upkeep (section 4)

- **The Facilities tab's buttons cost Influence:** every button on the Facilities tab now costs the player who presses
  it Influence, and its price is on the button: "Prepare a feast (50)". By default Upgrade and Prepare a feast cost 50;
  Dig a pit latrine, Dry out and Treat everyone 40; Assign, Assign guard, Sparring day and Target practice 35; every
  other button 30 (`FacilityActionInfluence`, each 0 to 1000). You pay only when the button does what it says, never
  when it is refused, and a button you can't afford is dim and says what it costs and what you have. A button that has
  you pick a resident costs its price for each one it starts on something; picking one to stop her (her shift, her
  cleaning, her drying out, her training) is free, also when you are short of Influence. The Influence history lists
  each payment with its facility ("Facility: Prepare a feast (Kitchen)"). Repair and Edit area are free, and with
  `Influence` false every button is free as before. **Call to work** on the Members tab and **Assign guard** at a Watch
  Post cost the same as on the tab (the Members tab's button shows the price and dims when you can't pay; End work and
  Relieve guard are free). Two things stay free: a well's or dew collector's Upgrade by holding **E**, and a craft order
  given to a resident in a talk, which starts her work shift too.
- **Facilities pay upkeep, and stop until repaired when they can't:** at the day's end, right after the outposts'
  upkeep, the kitchen, the infirmary, the lounge, the gym and the range each take **1 Materials a day** from the
  stockpile at levels 2 and 3, and each well and dew collector 1 a day from level 2 (`FacilityUpkeep`, `WaterUpkeep`);
  level 1 and the latrines pay nothing. A room pays by the level its pieces give, powered or not, up to the level
  bought: switching things off, losing power or blocking a range lane doesn't lower its upkeep. They pay in that order,
  each in full while the stockpile lasts, and one it can't pay **stops**: a stopped room gives none of its effects (no
  morale, free care, faster cooking, XP or training) and nothing new starts from its buttons (game night, the pool
  tournament and card night wait in a stopped lounge, a feast in a stopped kitchen), and a stopped well or dew collector
  adds no water. **Enact rationing** still works in a stopped kitchen, and a pick that stops a resident still works
  anywhere. A stopped facility owes no upkeep. Its row says **Stopped** in red, and **Repair** in Upgrade's place (2
  Materials, `FacilityRepairCost`, no Influence) makes it work again at once; **Repair all** fixes every stopped well
  and dew collector, only when the stockpile can pay for all of them. A stopped room stays stopped until it is repaired,
  even if it loses power or is taken down and rebuilt; a stopped well or dew collector too, even if it is taken down and
  put back in the same spot with its level (one that starts over at level 1, its upgrades lost, works again without a
  Repair). The community is told when a facility stops or is repaired, and the day's end message lists the upkeep paid.
  A room's level line shows its upkeep, and the Water row has an Upkeep line. New console commands: `sc facility upkeep`
  (the list, `pay`, `stop`, `repair`) and `sc facility prices`. In multiplayer every player needs this build (protocol
  24).

## Facility areas, the roam area and the safe area (section 4)

- **Edit a facility's area:** the Lounge, Kitchen, Infirmary, Gym and Range rows of the Facilities tab have a small **Edit
  area** button. Standing in your home zone, press it to set which blocks count as that facility: a window with - and + for
  each side (shift-click: 5) shows the area's size and what it would count, and an outline in the world, seen through walls
  and only by you, shows where it is. Done saves it, Cancel drops it, Reset brings back the default square, and Look around
  lets you walk around the outline before you save. Only the pieces inside count, and the tab and the checklist say "outside
  its area" instead of "too far away". An area is at most 32 blocks across and 12 tall (`FacilityAreaMaxSide`,
  `FacilityAreaMaxHeight`) and stays inside the home zone. Recreation uses the lounge's area; latrines have none. An area
  with no seat, working stove, medical cabinet, gym equipment or target inside stays at level 0, and the tab and the
  checklist name what it needs (a lounge area with no seat is no lounge for game night or the pool tournament). Until you
  set an area, nothing changes. If someone else changed the area while your window was open, your save is refused, so their
  change is never overwritten. In PerPlayer and PerParty, setting an area is one of the owner's orders: for other players
  the button is dim. Moving the home deletes the areas (section 4, A facility's area).
- **Console:** `sc facility area <lounge|kitchen|infirmary|gym|range> [show|reset]` shows an area (set by hand or the default)
  and what counts in it, or resets it.
- **A roam area:** a new **Roam area** row on the Facilities tab, right below Defense, sets where your residents walk
  about by day. **Edit area** on it opens the area editor (as for a facility's area) over the whole home zone, from 3
  blocks below the land claim block to 12 above it: shrink it to the rooms and the yard you want, up to 32 blocks tall.
  Every stroll then goes to a floor inside it, on every level of it (the floors above and a basement too, never a roof),
  and members who walk over to chat meet inside it. The editor's tint shows every floor they can roam to, and its panel
  counts them. A spot they can't get to (their route stops short of it) is dropped and another picked at once.
  **Reset** removes the area: they roam the whole zone again. Posts, watch, beds, work, runs and fights are not limited
  by it. Setting it is one of the owner's orders.
- **A safe area:** a new **Safe area** row, below the Roam area, sets where your people take cover (**Edit area**: up to
  32 blocks across and 12 tall, starting 9 by 9 around you). A member who retreats inside, hurt or Cowardly, runs to a
  spot of her own in it first, about 3 m from the others and away from the enemy. **Everyone to the safe area** on the
  Members tab sends every resident at home there: work shifts end, training stops, sleepers wake up and patients get out
  of their infirmary beds; guards on watch stay on watch. They stay there, day and night, until **All clear**, and at
  night they stay up there instead of going to bed. **To the safe area** and **All clear** in a member's panel do the
  same for one member. The order lasts over a reload, and any player of the community may give it. Removing the safe
  area, or moving the home, gives All clear. In multiplayer every player needs this build (protocol 23).
- **Console:** `sc area <roam|safe> [show|reset]` shows an area or removes it; `sc safe [all | clear | <id|name> [off]]`
  lists who is under the safe area order and gives it or All clear.
- **Edit areas with the numpad while you walk:** **Edit area** now closes the community window and you set the area with
  the numpad while you walk and look around. Keypad 8, 2, 4 and 6 move the side ahead of you, behind you, to your left and
  to your right out by 1 block, Keypad 9 raises the top and Keypad 3 lowers the bottom; Right Ctrl with the same key moves
  that side in, and holding a key repeats it. A new panel at the left of the screen shows the facility, the size ("9 x 3
  x 7 blocks": east-west, north-south, tall), what the area would count, its warnings and which key moves which side as you
  turn. Keypad 5 opens the editor window (the -/+ buttons, Done, Reset and Cancel, as before); Keypad 5, Esc or **Back to
  keys** (was Look around) goes back to the keys with your changes kept, and only Cancel drops them. Without a numpad,
  Edit area on the same facility opens the window. The outline is easier to read: its edges are solid where you can see
  them and faint where blocks hide them, and a faint tint marks every spot in the area with a floor and room to stand.
  Unsaved changes are now dropped only when you go more than 16 blocks outside the home zone, so you can step outside the
  walls to look. NumLock must be on. The panel moves with Move HUD panels, and `sc ui reset` puts it back. Nothing new is
  sent in multiplayer.

## Your members at home (section 4)

- **Residents on your map and compass:** each resident of your community shows as a pale-blue arrow with their name (the
  runners' arrow) while near enough to be loaded: on your map at any distance, and on your compass within 150 m. Members
  following a player, runners (who keep their own) and outpost stand-ins get none; a downed resident keeps only the map
  arrow (0-XNPCCore's red marker shows on the compass). In multiplayer each player sees only their own community's
  residents. New setting: `ResidentMapArrows` (`Both`; `Map` for the map only, `Off` for none).
- **Hidden traits:** about one new recruit in three joins with a trait you don't know yet. It isn't on their card until
  something gives it away, they confide in you, or they've been with you for 10 days (section 4).
- **Five more hidden traits, good and bad** (seven in all). One can make a member refuse your orders while their mood is
  low; the refusal gives it away, and the new `HiddenTraitRefusals` setting turns it off (sections 4 and 20).
- **Cowardly members shelter only when something is after them:** a Cowardly member at home ran inside to shelter as soon
  as a zombie within 15 m could see her, even one busy chasing you - off a raised deck, out of her gym session. Now she
  shelters only when an enemy is **after her**: a zombie, an animal or a raider that has her as its target, or one she hit.
  A zombie that only sees her, or is after you or someone else, no longer sends her running, and once nothing has been
  after her for 20 seconds (`RetreatClearSeconds`) she comes out, even with a zombie still in sight. A badly hurt member
  with nothing to heal with still shelters from any enemy that sees her, as before (a hurt Cowardly one too). An enemy
  within 15 m still pauses a gym or range session, as before. New setting `RetreatCowardsOnSight` (default false): true
  brings back the old behavior. `sc retreat <name>` shows which rule she is on.
- **Taking cover after a revive stays inside the base:** a member revived at home takes cover only inside the home zone
  and its roam margin, and stays where she is when her cover would be outside it; a guard revived on watch stays at her
  post.
- **Investigations end:** a resident sent to an idle zombie inside the base who gets no closer to it and sees nobody hit
  it for a minute gives up and goes back to her routine, and isn't sent to that zombie again for two minutes; the next
  free resident goes instead. Once two residents have given up on the same zombie, it is left to the base defense for as
  long (it's still fought once it goes after someone, or by a resident within 5 m of it). `InvestigateGiveUpSeconds` and `InvestigateRetrySeconds` tune it.
- **Stuck on furniture in a fight:** a resident on top of a dew collector, workbench or other large piece of furniture
  hops down off it instead of standing there. One who can't get down and can't get at the zombie counts as stuck after
  20 seconds and is moved back to her post (`StuckOnModelSeconds`). Her "finds no open ground" log line comes once, with
  a summary when it's over, instead of every 5 seconds.
- **The posture line** says how far off a zombie is instead of "in her reach" when it is more than 3 m away.
- **Traps spare your members:** no trap hurts your members anymore, nor your outposts' stand-ins. Spikes, barbed and
  razor wire, blade traps, electric fences (no shock either), dart traps and turrets leave them alone: a turret does not
  aim at a member, and a member who steps on a land mine does not set it off, nor is she hurt when another mine goes off
  next to her. Zombies, raiders, strangers, recruits, enclave people and hired companions are hurt as always, and the
  traps wear down on them as always. `MemberTrapImmunity` (section 20, true by default) turns it off for vanilla traps.

## Supply runs and vehicles (sections 7 and 8)

- **Supply runs drive lent vehicles (with 0-XNPCCore 3.5.00):** a supply or mining runner sent out while a lent car or
  truck is parked within 80 m of home (at least half its health, nobody in it) drives it to the site and back. The tank
  comes first; the stockpile's Fuel tops it up for the round trip, and with too little fuel the runner walks. A run in a
  vehicle may go up to 1500 m and brings back up to twice the loot. Near you the runner really drives (real damage, real
  fuel), parks by the site and searches on foot; far from you the vehicle travels with the runner out of the world and
  appears beside them when they come back near you (a runner who was driving comes back already driving), and goes back
  to where it stood at home after the run. A vehicle that gets stuck, can't be entered, is too damaged or too low on
  fuel is left where it stopped, the runner walks, and its owner is told where it is. No vehicle sets off during a blood
  moon. The Lent cars row shows whose run a vehicle is on, and a vehicle can't be lent or unlent while someone sits in
  the driver's seat. Settings: `RunCarMaxDist` (1500), `RunCarMps` (6), `RunCarHaulMult` (2); `ResidentDrivers` false
  turns lending and driving off. Multiplayer: the protocol is now 27, so the server and every client need this version.
  Before going back to an older version, let every run in a lent vehicle finish (`sc runners` shows no `car Out`).
- **Lend a vehicle to supply runs:** hold E on a car or truck of yours (4 or more wheels) and pick **Lend to supply runs**;
  the entry reads **Stop lending** on a lent one. Only the owner sees it, and only while in a community; bikes, the
  gyrocopter and other aircraft are refused with a line that says why. The mark stays on the vehicle through saves and
  when you pick it up and place it again. The Outposts tab's network summary has a new **Lent cars** row (hover it for each
  vehicle, loaded or not, and roughly where). Supply runs drive the lent vehicles (above). Setting: `ResidentDrivers`
  (true); false: no lending.
- **Runners clear their site:** a supply runner near you no longer just walks around the ground floor of her building. She
  goes in and clears it room by room with 0-XNPCCore's Clear building, fighting the sleepers and looting the containers,
  and leaves as soon as it is cleared (up to 1 game hour past her search hours while she is still getting somewhere). What
  she loots comes home with her and goes into your home crates at the edge of the base: worth at most 3000 points at the
  trader's prices (`RunLootCapPoints`), the most valuable things first, halved by a bad roll. Her stockpile units now come
  only for the part of her search she did not spend clearing. A Timid runner only loots, without opening doors or going after the
  sleepers. She leaves alone a building a player has an active quest for, an enclave's or a band's building, your
  outposts and a trader's area: there she looks around outside at spots she can walk to (no more walking into walls), and
  her radio says "Starting the search" instead of "Going in to look around". Out of your range she searches the old way.
- **Fixed: runners' arrows for multiplayer clients.** A runner's arrow on the map and compass showed only for the host
  (or a single player); every player of the runner's community now sees it. Also, a runner's arrow could stay on the map
  where they went out of range until another survivor or raider came near you; it now goes within a second or two.
- **Followers can drive:** a member who follows you, or an enclave person you enlisted, can take 0-XNPCCore 3.5.00's
  Driver role (hold E > Roles) and drive or fly your vehicles. Residents, outpost stand-ins, and enclave and band people
  refuse it ("No, I'm not driving."; a resident at home says to take them along). At the wheel with you aboard, or driving
  on with your order, she stays at the wheel, and "Go back home." waits until she is out of the driver's seat. Setting:
  `MemberDrivers` (true); false: none of SC's people drives, and a follower who has the role loses it once she is out of
  the driver's seat. `sc vehicle` shows the driver's seat rule too.
- **Vehicle boarding diagnostic:** when a member following you vanishes instead of riding along in your vehicle, the
  log now says why (`vehicle: ` lines), and `sc vehicle` shows each follower's ride state. Nothing changes in play.
- **`sc drivetest` (host or server console):** `sc drivetest <id|name> [meters]` seats a resident of yours at the wheel of a
  car or truck within 30 m of them (one lent to the community first) and has them drive it that far (200 m unless given) with
  nobody aboard, through 0-XNPCCore 3.5.00's own driving; the log's `[drivetest]` lines follow them (the arrival, them getting
  out, a fault, the nearest player's distance). `sc drivetest` shows the last lines, `sc drivetest stop` ends it. The
  vehicle stays at the goal and they walk home; the console says so. Supply runs drive the same way. A Driver role a
  resident still has from an earlier session comes off when they load.
- **A resident whose body unloaded away from home is not counted missing right away:** a resident whose chunk unloaded with them in it away
  from their post (after `sc drivetest`, or walking home from somewhere) is no longer counted missing for up to two
  in-game days while that area is not loaded; after that, or once it is loaded again and they are not there, the usual
  missing check goes on.

## Guards on watch (section 9)

- **Fixed: guards on watch take their gun out.** A guard who had their melee weapon in hand when their shift started
  (say, after their gun ran dry) kept it all shift, even once the stockpile refilled the gun: they didn't shoot at
  zombies in range, and on a raised post couldn't hit one below them either. Now they take the gun out as soon as it has
  rounds, unless you told them to use their melee weapon.
- **Fixed: a guard on watch takes their weapon out right after a talk.** Talking to a member, or opening their member
  panel, puts their weapon away until 20 s after it closes. A guard on watch now takes theirs back out as soon as the
  talk or panel is closed, instead of standing bare-handed through the wait. An order to put the weapon away still
  stands.
- **Guards on watch: their ammo is accounted for.** Each resupply now notes in the log what happened to the previous one
  (rounds fired, reloaded, lost). A guard whose resupplied ammo keeps vanishing without being fired gets no more of it
  for that gun for the rest of the shift, so the shift's ammo isn't drained (once anyone, you included, has fired that
  kind of gun this session).

## Bundles, the stockpile and Influence (section 5)

- **Bigger bundles by default, and less Influence for each unit deposited:** a Small, Medium and Large bundle now hold
  **3, 5 and 7** units by default, luxuries **2, 3 and 4** (were 1, 2 and 3 for every resource), and depositing earns
  **2** Influence a unit (`InfluenceDeposit`, was 3; still 4 for medical, ammo and luxuries). These are the values
  tested in play. What grows with them: every bundle from loot, a store crate (about 3.5 units on average, was about
  1.2), an air drop, a quest reward or a threatened enclave is worth more units, and opening one gives that much more; a
  Small food bundle now earns 6 Influence (was 3), a Small medical bundle 12 (was 4). A gift to an enclave (any bundle,
  +3 standing) now costs at least 3 units (2 of luxuries) instead of 1, and an ally's supply drop brings a Medium bundle
  of 5 units (was 2). A Take hands out 3 units (2 of luxuries) for 30 Influence (45 for medical and ammo, 40 for
  luxuries) and needs that many in the stockpile. Packing a bundle needs at least a Small bundle's worth of goods (3
  units, 2 of luxuries; a Large food bundle 7); units too few for a Small bundle (at most 2, 1 of luxuries) stay in the
  box as goods, so a box worth 4 units packs a Small bundle and keeps 1. Everything else still counts units: what the
  community eats and drinks, runs, outposts, barters and enclave requests.
  The settings are read from `Config/blocks.xml` and are not saved with the world: a fresh copy of the mod brings the
  new values to new and existing games alike, and an install that keeps its own edited `blocks.xml` keeps its values.
  The stockpile's stock does not change. Bundles already in boxes and bags count at the new sizes when you open or
  deposit them (a Large food bundle packed before now deposits 7 units). To keep the old values, set the seven
  `BundleUnits*` to `1,2,3` and `InfluenceDeposit` to `3`. Bundle descriptions and the packing station's text name the
  new units. Nothing new is sent in multiplayer.
- **Bundle sizes per resource:** seven new settings, `BundleUnitsFood`, `BundleUnitsWater`, `BundleUnitsMeds`,
  `BundleUnitsAmmo`, `BundleUnitsMaterials`, `BundleUnitsFuel` and `BundleUnitsLuxury`, set how many units a Small, Medium
  and Large bundle of that resource hold (`Small,Medium,Large`; for their defaults see the first entry
  above).
  The packing station packs as many units as the sizes can hold, in the fewest bundles, the biggest first: with food at
  `2,5,10`, 17 units make a Large, a Medium and a Small bundle, and 8 units four Small ones. A Take hands out one Small
  bundle and its 2 units leave the stockpile, for twice the Take's Influence; a deposited Large food bundle adds 10
  units. Everything else still counts units: what the community eats and drinks, runs, outposts, barters, enclave
  requests and every cost. Units too few for a Small bundle are never lost: at the packing station their goods stay in
  the box (the message says so); in the stockpile they wait for more (a Take says how many there are and what a Small
  bundle holds); an outpost's stash sends them home to the stockpile. Bundles from loot, rewards, gifts and air drops
  keep their size and are worth that size's units; an old one-size bundle counts as a Small one. A bundle's description
  names its units, and `sc value <bundle>` shows them. The messages that count units (a run's haul, an outpost's cache,
  the range's Ammo) now say units, not bundles. In multiplayer the server's sizes count for everyone, and every player
  needs this build (see Multiplayer, below). Changing them in a running game re-values the bundles already around.
  A value that is not three growing whole numbers (Large at most 100) is a warning in the log, and that resource
  keeps its default.
- **Units, not bundles, where the stockpile counts:** the texts that count what the stockpile holds, takes or adds now
  say units: what a supply run brings and the extra from Wits, a specialty, high morale, a rescue, a motor pool or a
  trait; what an outpost sends home and what waits there for the radio; a barter's price and the Bartering cut; the
  watch post's, the range's and a base fight's ammo; the medical units the injured and the infirmary use. A bundle is
  still the item you pack, carry and open, worth 3, 5 or 7 units by default (2, 3 or 4 of luxuries). Only the words
  changed: every number is as it was.
- **Enclave requests ask for whole bundles again:** a Small, Medium or Large supply request now asks for what that bundle
  of the resource holds (3, 5 or 7 units by default, following the world's bundle sizes) instead of 1, 2 or 3 units, so
  the leader asks for "a medium bundle of food" again and a bundle of that size pays it exactly. A request already open
  keeps the amount it asked for. The standing it earns is unchanged.
- **A threat takes Small bundles:** a robbed enclave leader now hands over 2 to 4 Small bundles (6 to 12 units by
  default) instead of Medium ones (10 to 20). The line it leaves in the community's ledger names them as bundles too
  ("3 small bundles of food", where it said "3 food").
- **Influence for special zombie kills:** killing a Spider pays 2, a Cop 5, a Screamer 8, a Rancher 10, a Chuck, Mutated or
  Dire Wolf 15, a Demolition zombie or Zombie Bear 20 and Grace 50, with every variant alike (and Elisk's Zombie Pack's Hush,
  Mole, Reaper, Conductor and Charger); a kill by a member following you counts as yours, burning and bleeding kills count,
  and a Cop or Demolition zombie that blows itself up pays the last player who hurt it in the 10 seconds before. The new
  `InfluenceKills` setting holds the list, so other mods' zombies can be added (section 5).

## Linked storage (section 5)

- **AshfallUI's loot tabs work across every page of linked storage:** with AshfallUI, picking a loot tab in linked
  storage now shows the matching items from all the boxes, from page 1, and Prev and Next go through them, as the
  search does; before, a tab only filtered the page you saw. A tab and a search together show what matches both, and
  back on All items with no search you return to the page you were on. The tab is the same in every container, so
  linked storage opened with a tab on shows that tab's items from the start. Take All and the buttons that fill up the
  stacks you carry still take from everything, including what the tab hides (during a search, everything that matches
  it), and after Take All the window still closes only once the whole storage is empty. Something you put in that the
  tab hides is stored as usual, with the message "Stored, but this loot tab hides it. Pick All items to see it."
  `scl storage stats` shows the tab. Without AshfallUI linked storage shows every stack as before, and with or without
  it, a Refresh during a search now keeps the page that clearing the search goes back to. Nothing new is saved, and the
  multiplayer protocol stays 25.
- **Linked storage shows pages:** linked storage now shows one page at a time, a screen's worth with nothing to
  scroll: 9 x 10 slots in its own window (8 x 7 with AshfallUI), and with RE Inventory as many rows of 9 as its grid
  shows on your screen. Before, its own window held 360 slots and the game drew them all, or with RE Inventory up to
  252, so the frame rate fell while it was open; now only a page is drawn (a quarter of that or less in its own
  window). **Prev** and **Next** under the grid, with "Page 2 of 6" between them, turn the page, and so does the mouse
  wheel over the grid (with RE Inventory, a page its grid still has to scroll scrolls first, and the wheel turns the
  page at the top or the bottom of it). With a controller, Prev or Next stays selected as the pages turn. It opens on
  page 1, and Refresh stays on your page. Everything else works on the whole storage: shift-click and the stash buttons
  find room on any page and say where items went when it is not the page you see ("Stored on pages 3 and 5."); the
  search box and the categories show the matches from every page, from page 1, once you press Enter or click away from
  the search box, and clearing the search goes back to your page; Sort sorts the whole storage; Take All and the
  buttons that fill up the stacks you carry take from every page, and during a search only the stacks that match (Take
  All with R or the left stick too); after Take All the window closes only once the whole storage is empty. An item
  held on the cursor stays there when the page turns. With AshfallUI, its loot tabs filter every page (above).
  `scl storage stats` in the console shows the page. Nothing new is saved, and the multiplayer protocol stays 24.

## The community window, the guide and the HUD (section 17)

- **The guide's Facilities topic shows its text again:** it had grown too long for the game to draw (the log said "Too
  many vertices on one panel") and stayed blank. It is now three topics: **Your base's facilities**, **The gym and
  range** and **Facility, roam and safe areas**. A topic too long to draw now loses its outline, or is cut short with
  "...", instead of showing nothing.
- **Guide topics with sub-tabs:** a guide topic can hold sub-tabs now. Press it (it has an arrow) and they open as
  indented rows right under it, with the first one shown; press it again and they close. One topic is open at a time,
  and a topic is never split from its open sub-tabs across two pages. **Your base's facilities** holds four: Overview
  (its text as it was), The gym and range and Facility, roam and safe areas (topics of their own until now, word for
  word) and the new Upkeep and costs. The list has 17 topics now, on two pages.
- **The guide on prices and upkeep:** the new **Upkeep and costs** sub-tab tells what each Facilities button costs, the
  upkeep, and a stopped facility and its Repair. The Overview's Recreation line no longer calls game night, the pool
  tournament and card night free, and the Morale and Influence topics say that the Facilities buttons cost Influence.
- **The mouse wheel turns the pages of the lists:** over the Members list, the Outposts list, the Enclaves list (on its
  tab, and on the page you see before you have a community, with that page's Favors and Requests), the Players list and
  the guide's topics, each notch of the wheel turns one page, as the arrows do, and it stops at the first and the last
  page. The guide's text still scrolls with the wheel.
- **Move the HUD panels:** the Home Status panel and the facility checklist move like the talk card. Press **Move HUD
  panels** at the bottom of the community window, or type `sc ui move` in the console (`scl ui move` on a client): both
  panels show, with sample values when they have nothing to show, even one turned off in the settings. Drag a panel to move
  it, right-click it to put it back, then press Done (or Esc). The mode's own small window moves by its title bar too, so
  it never hides a panel. Your places are kept across worlds and saves, and `sc ui reset` puts both panels (and the mode's
  window) back too. Where a UI mod places a panel stays its default. With MothUI (and not Ashfall UI), MothUI's Edit HUD
  moves them instead and the button is hidden.
- **HUD panels stay on screen:** the Home Status panel and the facility checklist are now always kept fully on screen, in
  their default places too, so a narrow screen or a large UI scale no longer pushes one past the edge (not with MothUI's
  layout, where MothUI places them).

## Voices and gestures (section 16)

- **Raiders have voices of their own, and more to say:** eight new raider voices, one for each race and sex, say every
  raider taunt; raiders no longer speak in the survivors' voices, and survivors never speak in a raider's. The taunts
  are all new (112 lines per voice), with seven new moments: a raider swinging wide to flank you, getting into cover,
  knocked to a knee or flat by a big hit (said instead of the hit line), reloading in a fight, seeing another raider near
  them die (once that raider's last words are over), the player they fight dropping under 30% health (once a fight),
  and the bag truce sending them away from where you died (one raider of the band says it). New settings:
  `RaiderTauntFlankChance` (0.6), `RaiderTauntCoverChance` (0.4), `RaiderTauntReloadChance` (0.5) and
  `RaiderTauntHurtHealth` (0.3). `sc voice` and `sc voice rescan` list the raider voices apart from the survivors', and
  `sc voice taunt` takes the new moments (`flank`, `cover`, `stagger`, `reload`, `allydown`, `hurt`, `truce`).
  Multiplayer: the server and every client need this version for the raider voices (a client with an older copy has no
  raider voice folder: it hears no taunts, at most their caption); the protocol is unchanged.
- **Raiders are heard from where they stand:** a raider's taunt now carries like a survivor's voice - full volume only up
  close, quieter with distance and from the raider's direction, silent beyond 40 m - so you can tell which way a raider
  is and roughly how far. Before, taunts stayed loud out to 10 m and half as loud at 20 m, so a raider 20 m off sounded
  right beside you. The same on every player's game in multiplayer. `TauntMinDistance` and `TauntMaxDistance` now
  default to 0 (the voice's own distances); set them to make taunts carry farther (section 20). Raiders now taunt only
  with a player within 30 m (three quarters of the taunt's range, where it starts to fade out), so they don't use up
  their taunts where you would barely hear them.
- **Activity lines:** members assigned to the gym or the range talk while they train - as they start, now and then
  (at the range: after a string by how it went, now and then after a reload, while gathering arrows), and as the session
  ends; a resident cleaning the latrines talks too, as she starts cleaning, now and then while she cleans, and when she is
  done or you stop her. A few lines per session, never in a fight, while the game is paused, or over someone else's line.
  All 96 lines are recorded in all 16 voices (section 16, Activity lines). `ActivityVoice`, `ActivityVoiceGapSeconds` and
  `ActivityVoiceChance` (section 20).
- **Console:** `sc voice activity [<gym|range|latrine> <phase> [id|name]]` shows the activity lines' state or says one now;
  `sc voice` also shows the paused game's counts, Voice Control's answers kept for the resume included.
- **Pausing the game pauses the voices:** in single player (or hosting with nobody connected), opening the pause menu no
  longer leaves survivors talking. A line that was playing pauses with the game's own sounds and goes on where it stopped
  when you resume, and no new line (a greeting, chatter, small talk, a raider's taunt, the radio) starts while the game
  is paused. An answer to something you asked through Voice Control that arrives while paused is kept and spoken when
  you resume; Voice Control's other lines (on anyone) are skipped while paused. A line SC handed to Voice Control's player
  stops instead of pausing. The radio's next line, a horde warning in person and a small-talk answer wait for the resume,
  and greeting and chatter gaps don't run down while paused.
- **Members gesture:** your people now move with what they say. Come home after at least 5 minutes away and the member
  who greets you gestures by her mood: a wave (now and then a cheer when she is thriving), a nod or a short
  acknowledgment when she is uneasy, and a slow nod, a look away or a thoughtful head shake at her lowest. Up to two more
  residents near you who can see you wave too, one after the other, without a word (a worried one nods; one whose mood
  is Breaking does nothing). With a torch in hand they only nod, and a member on watch nods from her post. Other
  greetings come with a nod about half the time; an enclave's people wave when they are friendly or allied and nod when
  they are neutral. In a talk she gestures with her opening line by her mood, nods when she agrees to an order, shakes
  her head when she refuses one, and talks with her hands through a progress report (at most one gesture every 4
  seconds). At home, residents standing still near you now and then stretch, look around, shift their weight, or yawn
  at night, by their mood and at most two at a time, and a resident's chatter line comes with a talk gesture. When a
  base attack ends with the base held, up to three residents near you cheer or bump fists (a worried one gives a hard
  nod). Never while they are busy, and never in place of an animation they are already playing. Everyone sees them in
  multiplayer. `MemberGestures` (section 20) turns them all off; the `Gesture...` settings beside it set each part.
- **No salute when a talk starts:** a member no longer salutes you each time you start talking with her (0-XNPCCore
  took the talk for a hire). A member you tell to follow you in a talk nods instead of saluting. Hired companions and
  members who start following you outside a talk still salute.
- **A new member greets you in the community's mood:** a survivor who has just joined no longer greets you with a
  gloomy line ("Everyone's running on fumes") while your community's morale is high. Her mood is set from the
  community's the moment she joins, not a few seconds later.

## NPC weapons, gear and looks (section 15)

- **Weapon quality by tier:** the quality of an NPC's weapons now follows their tier, as their armor already did: quality
  1-2 on early (T1) survivors and raiders, 2-4 in the middle tier, 3-5 late (`WeaponQualityByTier`). The attachments on
  those weapons follow the same ranges. Each person keeps theirs: a survivor you meet again, or a raider after you reload,
  carries the same quality. Their attachments stay the same too, from the first time you meet them, and a person who
  joins you keeps the ones you saw. Before, an NPC's weapons came at a random quality from 1 to 6, new each time.
- **No NPC spawns with a quality 6 item:** the weapons, attachments, armor and mod outfits SC gives an NPC come at quality
  5 at most, whatever the settings say. Someone who joins your community from now on brings their weapons at quality 5 at
  most. Your members keep the qualities their weapons already have, a 6 included; only their work-kit tools are never 6
  (one that was is now 5). A weapon you hand an NPC keeps its own quality.
- **Every weapon has its own odds:** within a tier each weapon now counts on its own instead of a whole group of weapons
  sharing one chance, so a tier's weapons are no longer rarer just because there are many of them. For example, an early
  survivor's primitive bow is less dominant (about 44% of their bows, was 61%), and a late survivor's stun baton and steel
  axe no longer take a quarter of the melee weapons each.
- **More guns among raiders early on:** about 1 early raider in 10 carries a gun (was 1 in 20 to 25) and about 1 in 7 in the
  middle tier (was 1 in 18 to 20). Late raiders are unchanged.
- **Daytime spawns follow your gamestage:** survivors and raiders who turn up by day in a town come in at the middle tier
  from gamestage 50 and at the late tier from 100; in the wilderness from 60 and 120 (`DaySpawnsByGamestage`,
  `TownDayT2Gamestage`, `TownDayT3Gamestage`, `WildDayT2Gamestage`, `WildDayT3Gamestage`); in multiplayer, the gamestage
  of the player nearest the spawn. Before, daytime spawns were always early-tier. Night and city spawns are unchanged.
- **Mod outfits by tier:** with LittleRedSonja's armor packs, light outfits are likelier early and rarer late, as vanilla's
  light armor sets are: a late survivor in a mod outfit wears a light one about 1 time in 6 (was about 1 in 3;
  `OutfitTierWeights`). Early raiders in a mod outfit now wear one of three (Coyote, Casual Guy or Daryl) instead of
  always Coyote.
- **Weapons of the Apocalypse:** with it installed, survivors also spawn with its melee weapons: about 4 in 10 of their
  melee weapons at every tier come from it, each at that mod's own tier (its strongest only on late-game survivors, and
  rarely), its rarer weapons a quarter as often as its common ones. Its job tools (the pickaxes, the shovel, the wrench
  and the claw hammer) and its one-of-a-kind weapons are never on an NPC. The vanilla weapons keep their odds among
  themselves, and members you already have keep theirs. Raiders carry its weapons too: about 4 in 10 of the melee
  weapons they roll come from it, by the same rules (the melee weapon each raider keeps for close range stays a vanilla
  one), and a raider can drop one when killed. The axes among them can now be handed to a member, as the fire axe can.
  `sc weapons` lists its weapons (short names starting with `W`, such as `WCrowbar`), and `sc loadout sim` counts them
  by that mod's tier. Without the mod nothing changes.
- **EFTX's guns:** with EFTX (its Standard or Slow Progress edition) and Stallionsden's NPC Core + KF Fixes installed,
  survivors also spawn with EFTX's guns, 105 of them (108 with its Removed Guns add-on), each at EFTX's own trader tier:
  early survivors carry its tier 0-2 guns, middle ones tier 1-3, late ones tier 3-5. About 85% of the survivors' guns
  then come from EFTX (without IZY Classic), and the vanilla guns keep their odds among themselves; with EFTX's No
  Vanilla Ammo option, a vanilla gun that takes no EFTX ammo is left out of the survivors' rolls. Its launchers and its
  guns with an underbarrel grenade launcher are left out, and members you already have keep theirs. Raiders carry its
  guns too, the same share of their guns as of the survivors' (never the three of its Removed Guns add-on, and their
  vanilla guns stay in even with No Vanilla Ammo), and a raider can drop one when killed. An EFTX gun counts by the tier
  it spawns at when Influence weighs a member's weapon change and when an enclave asks you for a gun (its tier 0 like a
  vanilla tier 0 gun, 1-2 like tier 1, 3 like tier 2, 4 like tier 3, and 5 above tier 3). `sc weapons` lists them, and
  `sc loadout sim` counts them by EFTX's trader tier. Without EFTX nothing changes.
- **EFTX automatics fire bursts.** Survivors (members, strangers, enclave people) and raiders with an EFTX gun set to
  full auto (an MP5, an HK416) now fire short bursts instead of one round at a time. Semi-auto and burst modes, and
  other guns, fire as before.
- **Fixed: raiders hold the weapon they carry.** A raider whose weapon had attachments could end up with its
  starting club, bat or machete instead: after fighting up close it never drew its gun again, and a raider band you
  meet again, a raider loaded from a save or one spawned with `sc spawn hostile` naming a weapon could hold its
  starting weapon from the start.
- **Fixed: a reload no longer throws rounds away.** If a member's gun left their hand partway through a reload (swapped
  for their melee weapon, or put away for a talk), the reload could finish into whatever was then in that slot, and the
  rounds were lost. Now that reload stops and the rounds stay in their bag.
- **Weapons come down when it is calm:** with IZY Classic or Combat Sandbox installed, your members kept their weapons
  up all the time, even with no zombie anywhere near: both mods give guns a kick (Combat Sandbox gives bows, melee
  weapons and tools one too), and SC took each of them for a torch. Now only torches and flashlights count as lights, as
  in the NPC framework. Members, strangers and raiders lower their arms and put their weapon out of sight again once
  nothing is around, except while the light or laser on their gun is on (the NPC framework switches it on in the dark),
  so its light never shines from a hidden gun; a weapon you put on a member's Ranged or Melee slot after dark stays in
  her hand for the rest of the night instead of being swapped for the torch; and a weapon survivors never spawn with (a
  katana, a candy club) is kept when you hand it over instead of being refused as a tool.
- **A survivor's gun flashlight follows its switch:** the light on a survivor's or raider's gun no longer stays lit by day.
  With IZY Classic's attachments, the light on an NPC's gun ignored its on/off switch and kept whatever the gun's model
  started with, so a survivor could stand in broad daylight inside a big glow. Now it is lit only while it is switched on
  (0-XNPCCore lights it in the dark for an NPC it counts as hired) and goes out when it is switched off. A gun you handed
  a member keeps that on/off too: before, SC switched it back every second. The glow around a lit NPC gun light is
  0-XNPCCore's own: set `<GunLightGlow>` to false in the `<Light>` section of its `Config/Settings.xml` for the beam
  without the glow.
- **Fewer long-haired men:** a new male survivor or raider never gets Vanity Vault's ponytail, side ponytail or pigtails
  (`SurvivorNoRollHairsMale`), and only about 1 in 20 of the men with hair gets a long cut (`MaleLongHairChance`, 0.05;
  0 = never, 1 = always). Vanity Vault offers its long and tied styles to men as well, so about a third of the men with
  hair wore one. Which styles count as long is `SurvivorLongHairsMale` (Config/blocks.xml). People you already met keep
  their hair, a ponytail or pigtails included.
- **Fewer bald women:** about 1 new woman in 50 is bald (`SurvivorBaldChanceFemale`, 0.02); it was about 1 in 7, as for
  men (`SurvivorBaldChance`, still 0.15 for men). Women you already met keep their look.
- **Console:** `sc look sim [n] [male|female]` rolls n new faces of each sex (or of the one given) without making anyone
  and shows how many are bald, the men's share with a long style, that none has a ponytail or pigtails, and each
  hairstyle's count.

## The radio (section 10)

- **The radio station looks and sounds powered:** without power its dials are dark and it is silent; with power they light
  up and it hums quietly (a stand-in sound until SC has its own radio static). What it does hasn't changed, and every
  player sees the same (section 10).
- **Ham radios:** the ham radios in buildings can be picked up (not in a trader's compound, with the default trader-area setting, or another player's land claim)
  and turned into a Radio Station in your backpack with 2 electrical parts and 2 duct tape. The workbench recipe stays, and
  a wrench still takes a ham radio apart for parts (sections 10 and 18).

## Multiplayer (section 21)

- **Multiplayer: every player needs this same build.** SC's network protocol is now 23. A player on another SC build is
  told the versions differ when they join, and SC's windows stay empty for them until they update.
- **Refused clicks sound only for you:** in multiplayer, the sound of a refused click in the Community window, the radio or
  the area editor now plays only for the player who clicked; players nearby heard it too.

## Other changes

- **Log:** the startup no longer warns "patched an unlisted method: Quest::HandleUnlockPOI".


# Survivor Community 0.1.0 pre-release 5

Everything that changed since pre-release 4 of this 7 Days to Die 3.4 test build; section numbers refer to the included
`README.txt`. Most of it has had only limited play-testing so far, multiplayer above all, so please report what you find.

## Highlights
- **Multiplayer.** SC runs on a dedicated server and in a game hosted by a player. Every player of a community uses the
  community window, the radio, the packing station, linked storage, members' orders and gear, and talks with enclaves;
  everyone sees the same survivors, map markers and quests and hears the same voices (section 21). The server and every
  player need this same build and the bundled LandClaimUpgrade.
- **Several communities on one server.** The server's `CommunityMode` picks **Shared** (everyone in one community, the
  default), **PerPlayer** (each player starts their own, and their land claim allies join it) or **PerParty** (joining a
  party brings you in). The community window's **Players** lists the community's players, with **Leave community** and the
  owner's **Disband community**.
- **Influence**, what your community thinks of you: you earn it by depositing bundles, finishing enclave requests and
  favors, defending the home and the outposts, and with a daily stipend at good morale; you spend it on taking bundles
  from the stockpile, on radio calls and on changing a member's own gear for something worse (section 5).
- **The Community Guide:** **GUIDE** in the community window's header explains SC in 16 topics, in the game.
- **The Enclaves tab** lists the enclaves you know, with your standing with each as a bar.
- **0-XNPCCore 3.4.07 and 0-SCore 3.4.31.916.** Built for both; 0-XNPCCore 3.4.06 (final) still runs, without the new
  parts.
- **Fighting at home:** members pick melee by their own skill, an empty gun is no gun, back-offs run far and hold, a hurt
  member runs to heal in a safe room, and there's a last stand when no room is left.
- **Voices:** members speak when morale is low, greet you by their mood and open talks in their own words, and every voice
  comes from where the speaker stands. 776 recorded lines per voice (709 in pre-release 4).
- **Only an Allied enclave** lets one of its people join you.
- **Packing counts each piece at its real value,** so bulk goods (stone, wood, clay, gas) pack for far less than before.
- **LandClaimUpgrade 1.6.0** (bundled; 1.2.1 in pre-release 4) works for every player in multiplayer.


## Requirements and updating

- **0-XNPCCore 3.4.07 and 0-SCore 3.4.31.916.** This build is made for both. 0-XNPCCore 3.4.06 (final) still runs,
  without what this build adds for 3.4.07 (below); 0-SCore 3.4.25.925 still works.
- **Multiplayer: every player needs this same build.** SC's network protocol is now 13. A player on another SC build is
  told the versions differ when they join, and SC's windows stay empty for them until they update. The bundled
  LandClaimUpgrade 1.6.0 has its own (protocol 4): a player without it, or with an older version, can't join.
- **The server's settings count:** the game sends the server's `Config/blocks.xml` to every player, so the limits and
  prices are the server's.
- **Saves:** a pre-release 4 save loads. Its first load moves the community into a new file in the save
  (`survivor_communities.txt`) and leaves the old file as it was, so an older build loaded afterwards finds the community
  as it was before that first load, and everything since is missing there.
- A save from before Influence gives every current player their starting 50 Influence once (section 5).
- Coming from an earlier pre-release, delete the old `Mods\SurvivorCommunity` and `Mods\LandClaimUpgrade` folders before
  you extract the zip, so no old files are left behind.

## Multiplayer (section 21)

- **SC runs on a dedicated server and in a hosted game.** The server keeps every community and decides everything. Each
  player's game gets a copy of its own community (members, stockpile, outposts, enclaves), kept up to date, so the
  community window, the Home Status panel, the Facilities tab and the talk card show what the host sees. Before this, a
  player who wasn't the host saw an empty community.
- **Every button works for every player of the community:** the community window's tabs, a Watch post's Assign guard and
  Relieve, a well's or dew collector's Upgrade, and the land claim's radial (Start a community here, Set as community
  home, Establish outpost). An Outpost Claim Block establishes itself whoever places it. The server checks each press
  against the community as it is now; a press that no longer fits is answered "That changed in the meantime. Look again
  and try once more."
- **Talking:** every player gives members their orders, recruits survivors and does their favors, takes a band in, and
  talks with enclave people (trade, enlist, gifts, requests, the threat). A resident you talk to is linked to you,
  whichever player you are, so her **Craft...**, **Jobs and orders** and **Equipment...** work and her craft window lists
  her recipes.
- **Items:** the packing station (Pack, Deposit bundles, Take), opening bundles, linked storage, a member's weapons, armor,
  tools and ammo type, and crafting beside a member at a station work for every player. The server checks linked storage
  change by change, so two players (or a player and a resident's job) on the same boxes never lose or double an item; a
  box someone opens by hand leaves the others' views, and a view nobody touches for 5 minutes closes while other players
  are in the game. A member's **bag** shows only on the host's screen: the game does not send it to other players.
- **The radio** works for every player at a powered radio station or over a handheld radio. An air drop, an ally's
  fighter or an ally's supply drop comes to the player who called it, and horde warnings reach every player's handheld
  radio.
- **Everyone sees the same survivors:** the same faces, clothes and Vanity Vault paints on every player's screen (other
  players used to see their own random look, without clothes).
- **Map markers** reach every player of the community: enclaves, radio contacts, infestations, bands on the road,
  outposts and their attacks, scouted sites, a runner's call for help and the Watch posts' horde marker.
- **Quests:** a runner's rescue quest goes into the journal of every community player online (the first to finish it
  closes it for everyone, and a player who comes online while it is open gets it then). An enclave request's quest goes
  to the player who accepted it.
- **Voices:** every player within earshot hears SC's lines, in the same voice, and radio lines reach every community
  player.
- **Messages** reach every player with their sound, in each player's own language where SC has a translation (it ships
  English only for now). The day's summary and a member's death are told to the whole community.
- **The world around every player:** whoever comes near finds an enclave or an infestation (the whole community learns of
  it and the finder is told); bands meet, bring trouble to and attack whichever community player is near; the home's horde
  and a siege are sized by the strongest player involved; any player can search a missing survivor's remains.
- **Runners** stay in the world while any player is near them and come back near whichever player walks up to them.
- **Outposts:** an attack is fought by the players at it and sized by them, and everyone there gets its messages, so an
  attack with a player standing right there no longer settles as unanswered. A player can no longer place a land claim in
  an enclave's building or past the claim limit.
- **Followers are per player:** each player leads up to `MaxFollowers` (2) of their own, in every mode (it was the whole
  community's limit). `MaxMembers` stays per community.
- **A downed member** bleeds out only while a player of her own community is online, and its warnings go to that
  community.
- **Console:** `sc` runs on the server, for admins, and acts for the player who typed it (`sc spawn` spawns in front of
  you). The new `scl` runs `ui`, `portrait`, `voice` and `value` in your own game, for any player (CONSOLE_COMMANDS.txt
  section 16).

## Communities: modes, joining, leaving and disbanding (section 21)

- **`CommunityMode`** (the server's setting): **Shared** (the default) puts everyone in one community. In **PerPlayer**
  each player starts their own with **Start a community here** on their own land claim, and the owner's **land claim
  allies** join it (removing the ally takes them out). **PerParty** works the same, and joining the **party** of one of a
  community's players brings you in while you have no community; leaving the party, or being kicked, takes you out (never
  the founder). `MaxCommunities` caps how many communities players may start (0: no cap).
- **The mode is fixed into the save** when its first community starts. A save from an older build stays Shared unless an
  admin switches it once (`sc community mode PerPlayer confirm`, or `PerParty`).
- **Before you have a community** (PerPlayer and PerParty) you keep your own relations: talking, trading, survivors'
  favors (ask a survivor "Is there anything I can do for you?"), enclave requests and standing, and map markers. The
  community window shows a page for players with no community. All of it carries over when you start or join one.
- **Each community has its own relations:** its standing, requests and favors with each enclave, and the bands' trust and
  hostility. An enclave you attack turns hostile to your community only, and attacking another community's member makes
  her people fight you.
- **Another community's things aren't yours:** you can talk to its members (they greet you as a visitor) but not order
  them, and you can't use its stations, storage or radio, or put a home or an outpost on its ground. Its boxes, and any box
  locked against you, never count for your crafting, upgrades or repairs. Anyone can revive another community's downed
  member.
- **A community with nobody online pauses:** its attackers leave, its noise doesn't count the hours away, and a called
  horde or a fight picks up where it stood when its players come back.
- **Players**, in the community window's header, lists the community's players and who is online (in pages, so everyone
  can be seen).
- **Leave community** (under Players, two presses within 5 seconds) takes you out. You keep a copy of what the community
  knew about the enclaves, and your Influence waits with the community in case you come back. The owner can't leave, and
  in Shared mode nobody leaves the shared community.
- **Disband community** is the owner's (also under Players, also two presses). Call everyone home first; it is refused
  during a blood moon, a siege or a base attack. The members go back to the wild; the outposts, the stockpile and the
  Influence held with the community are lost; storage boxes keep their items; every player keeps the community's relations
  with the enclaves. In single player **Players** shows only you and **Disband community**.
- **The owner's orders:** in PerPlayer and PerParty only the owner and the server's admins dismiss members, disband
  outposts, move the home and order rationing (in PerParty also the leader of a party holding one of the community's
  players, while the owner is offline). In Shared mode every player may, unless `SharedOwnerOnly` is true. Moving the home
  never changes the owner.
- **Admins** manage communities from the console: `sc community list`, `join`, `leave`, `owner` and `disband`.

## Influence (section 5)

- **New: Influence**, what your community thinks of **you**. Each player has their own balance with each community
  (`InfluenceShared` gives each community one shared balance instead). You get **50** the first time you are part of a
  community, once per world.
- **Earning:** depositing bundles at a packing station or an outpost's claim box (3 a unit, 4 for medical, ammo and
  luxuries); a finished enclave request you accepted (its standing gain, 3 to 30; a siege also pays each player at the
  fight); a survivor's favor done (15); a runner's distress call answered, an outpost held or the home held (20 to each
  player there); a contested outpost cleared again (10); and each day at morale 60 or more, 5 (10 at 75 or more) to each
  player of the community who played that day. Threatening an enclave costs you 25.
- **Spending:** **Take** at a packing station or an outpost's claim box costs 10 a unit (15 for medical and ammo, 20 for
  luxuries), and a bundle that can't go into the box goes back with its Influence. The radio's air drop costs 100,
  scouting 25, an ally's fighter or supply drop 50, charged only when the call goes through (scouting that marks nothing
  is free, and an ally's call that falls through before it arrives is given back).
- **A member's own gear:** what a member wore and carried when they joined (weapons and armor, not tools) is theirs.
  Swapping it for something as good or better is free; a change that leaves them worse equipped costs twice what their
  gear score drops. In the member inventory panel the first click says the cost and a second click within 5 seconds pays;
  telling them by voice to use a worse weapon from their pack pays at once.
- **Free:** linked storage, crafting from storage, an outpost's own stash, opening bundles, and everything the community
  spends for itself (meals, upkeep, facilities, barter, the raiders' demands).
- **Where you see it:** in the community window's header (press it for your last changes, the prices, how to earn it and
  tomorrow's stipend), on the Home Status panel, on the packing station's strip and its Take tooltips, and as a gold mark
  on a member's weapon or armor slot where a change costs Influence. Every earn and every spend is also a message.
- A balance never goes below 0: a spend you can't cover is refused, and the message says how much is missing. The owner
  pays like everyone else. Leaving a community leaves your balance there; a disband loses it.
- With a leadership-skill mod that publishes your Leadership level, every earn grows with it, up to x1.5.
- **Settings** (section 20): `Influence` false turns it off (nothing earned or charged), every price and earning has its
  own setting, and `InfluenceDailyCap` caps what one player can earn in a day (worth setting on a public server).
  `sc influence` in the console shows the balances.

## The community window (section 17)

- **GUIDE**, right of the community name, opens the **Community Guide** over the window: 16 topics from getting started
  to the settings, each on a page that scrolls. It is there before you have a community too. Press it again (it reads
  CLOSE GUIDE then), Players or your Influence to go back.
- **The Enclaves tab** (the window's fourth tab) lists the enclaves you know, with your standing with each as a bar.
- The header holds the close button, **Open storage**, **Players**, your **Influence** and **GUIDE**.

## Enclaves (section 12)

- **Only an Allied enclave lets one of its people join you** (*"Would you join us?"*). Below Allied they turn you down,
  aloud: *"We look after our own. When your people and mine stand together, maybe."* Each join still costs 10 standing,
  so a recruit can take a group from Allied back to Friendly (`EnclaveRecruitStanding`, `EnclaveRecruitMinLeft`,
  `EnclaveRecruitCooldownDays`). A favor you took on from one of a group that isn't Allied is dropped, with a message.
- **No NPC clears or loots a living enclave's building** (with 0-XNPCCore 3.4.07). Its **Clear building** is refused
  there (*"This is <name>'s place. I won't clear out their home."*; in a raider group's building: *"<name> hold this
  place. A raider nest is a fight, not a room-by-room sweep."*), and loot jobs leave its containers alone. Once the group
  has fallen, it works there.
- **A building your followers cleared** with 0-XNPCCore's **Clear building** counts as cleared by you, for an outpost and
  for a survivor's "clear that building" favor.

## 0-XNPCCore 3.4.07 and 0-SCore 3.4.31.916

- **Built for both** (3.4.06 final still runs, without the new parts).
- **Members' crafting skills and perk books work again** with 3.4.07, which switched them off on every NPC: a crafter's
  level-gated recipes and the quality she makes follow her stars again, and a perk book she reads gives its bonus.
- **Voice Control's lines and SC's stay apart and in sync as before:** SC's lines play with lip sync, and Voice Control's
  captions don't cover SC's line panel.
- **"Jobs and gear" is now 0-XNPCCore's "Jobs and orders".** Its new **Orders** (and the hold-E ring's) are for followers
  only, and **Clear building** is refused for residents: *"That's work for out there, not at home. Take me along, and
  I'll do it."* A follower clearing a building has her melee weapon back for the next sleeper after a fight.
- **A follower's new mark and assist walks** follow her posture and stop at a range she will shoot from, instead of at
  her rifle's range, standing silent. Hurt with nothing to heal with, or told to Stay, she doesn't go.
- **Aiming down the sights:** at range, survivors count as aiming down the sights by 0-XNPCCore's rule (aimed critical
  hits and stagger, less kickback, aim-only perks) while they keep SC's aim pose and their stars' accuracy
  (`SurvivorAds`). Up close they fire from the hip.
- **Guards on watch fire out to their gun's range, up to 80 m** (`WatchEngageMax`). Their Shooting stars still decide
  where the shots land, so far shots mostly miss and use the stockpile's ammo.
- **Straight walks:** residents, enclave people and runners walk straight across open ground and take a route only where
  something is in the way or water lies across their line (`StraightWalks`). Fights always take routes.
- **Runners on your map:** a runner (or a member walking to an outpost) near you shows on your map and compass as a
  pale-blue arrow with her name (`RunnerMapArrows`). A resident on a work shift or in a talk no longer gets one.
- **Unique first names:** a new survivor never gets a first name that someone near you, a member of a community, a
  survivor you have met or an enclave's person already has. Women draw from a longer list of names (37, was 22), men
  from 44. People already in your world keep their names.
- **Crafting at the base reads the base's boxes** even when 0-SCore's own crafting-from-storage setting is off
  (`CraftFromBaseStorage`), so an 0-SCore update that ships it off doesn't switch it off.
- **Fixes:** raiders with a modded gun no longer get their spawn ammo twice; residents stop walking back and forth under
  an enemy on another floor that they cannot reach; residents no longer shoot across a vehicle you sit in.
- The log warns at start when 0-XNPCCore is older than 3.4.06 (final).

## Fighting at home (section 15)

- **Melee by her own skill.** In a fight her side can win, a member with at least as many Fighting stars as Shooting
  stars takes her melee weapon at once, however far off the zombie is, and walks to it; with more Shooting stars she
  shoots until it is within 4 m, then switches (`TeamShooterMargin`, `PostureMeleeDist`). When a fight turns winnable
  again, she switches at once.
- **Good fighters count for more:** with a melee weapon, each Fighting star above 2 makes a member count a quarter more
  for her side (Fighting 4: one and a half times), so a good fighter alone is a match for two walkers (`TeamStarBonus`).
- **A zombie inside the base within 5 m of a resident**, awake and on her floor, is fought even when it is after nobody
  (`EngageWanderersWithin`). Farther ones are still left to the residents sent to intruders.
- **An empty gun is no gun:** with no rounds in her gun or her pack, a member takes her melee weapon at once and never
  backs away to shoot. When she runs dry and the stockpile has no ammo, a message says so once: pack ammo at the packing
  station so the stockpile can resupply.
- **Hurt, by her skill:** a member hurt below 60% takes her gun, and goes back to melee from 65% (it was 70%, exactly where
  regeneration stopped, so after one hit she stayed on the gun). Each Fighting star above 2 lowers both by 5 points
  (Fighting 5: 45% and 50%; `MeleeHurtPerStar`, `MeleeHurtFloor`, `TeamLowHealthBack`). Regeneration out of combat now
  goes up to 70% of her health (`RegenCapShare`), so it always brings her back to melee.
- **Back-offs run, go far and hold.** At home a member with a gun that has rounds backs off at a run, about 8 m plus 2 m
  per Shooting star (10 m at 1 star, 22 m at 7), on a real path inside the base. After a back-off, a reload or a heal she
  holds that spot and shoots from there for up to 8 seconds instead of running straight back at the zombies, unless one
  comes close (`BackOffBaseMeters`, `BackOffPerShootingStar`, `BackOffHoldSeconds`).
- **No bow at point blank:** cornered with a slow gun (a bow, a crossbow, a pipe gun, a hunting rifle, a double barrel)
  that has just fired, and a zombie after her within 2.5 m, she swings her melee weapon until she has room again.
- **No corners, no vehicles:** grass, flowers and low crops count as open ground for a back-off. A sheltering member whose
  way is blocked tries the next spot instead of freezing; furniture, containers and wrecks no longer count as a shelter's
  walls; SC never sends or holds a member on top of a bed, a table or a truck's bed or inside a wreck, and when her swing
  is blocked in a last stand she steps to open floor first.
- **Run to heal:** a hurt member at home heals at once in a **safe room** (closed in by walls, glass, bars and shut
  doors, with no enemy inside or close by). Otherwise she steps back, then runs into a room she can close within 30 m, or
  to a spot 8 to 20 m off inside the base. She heals only in a gap: never with an enemy that sees her within 2.5 m while
  she can fight.
- **Last stand:** with two or more zombies on her and no room at all, she stops trying to back off and fights. A gun with
  a magazine of 5 or more keeps shooting; a slow gun fires its round, then she fights in melee.
- **Cornered and hurt with a gun ready,** she keeps shooting a zombie she can see within 2.5 m instead of bandaging (the
  bandage would be cut short), for at most 10 seconds, then heals as before.
- **The healing animation plays again:** a first aid kit or bandage is used with its whole animation, also right after a
  revive or a talk, and no item is used up while she is down, getting up or in a vehicle.
- **Stuck at a gap in a wall:** a member who walks into a low hole at the foot of a wall instead of the door beside it
  marks it, and the base's survivors go round by the door for 20 minutes.

## Voices (section 16)

- **Members speak when morale is low.** A member whose mood is Uneasy or Breaking now and then grumbles in place of her
  chatter line ("Every day feels longer than the one before."), may open a talk with it, and says a line when community
  morale drops into Uneasy or Breaking. The member who threatens to leave says so aloud. At Breaking, members at home stop
  greeting you (`MoraleVoiceLines`).
- **Greetings follow the mood.** Members greet you from 28 lines picked by the worse of their own mood and the
  community's morale: upbeat while both are 50 or more, half tired or worried below that. "Welcome home, boss." and the
  other "you came back" lines come only in the first 5 minutes after you come home from at least 5 minutes away, or join
  the game.
- **Talks open in the survivor's own words** instead of "Hello friend, how can I help you?": your members always, wild
  survivors warily about 3 talks in 4, prospects in a friendly way. A new talk with the same survivor within 2 minutes
  shows the same line without saying it again.
- **More greetings for everyone else:** wild survivors and prospects have more, another community's member greets you as
  a visitor, an enclave's people greet you by their standing, and a drifter band that trusts you greets you as friends.
  `GreetMoodLines` false brings back pre-release 4's greetings and talk openers.
- **Voices come from where the speaker stands:** full volume up close, quieter with distance and from their direction,
  silent beyond 40 m. A raider's taunt carries to 80 m, so you can tell where a raider is (`VoiceMinDistance`,
  `VoiceMaxDistance`, `TauntMinDistance`, `TauntMaxDistance`). Being underwater, stunned or deafened muffles them as it
  does the traders' voices (`VoiceGameMixer`). The radio sounds the same wherever you turn.
- **776 recorded lines per voice** (709 in pre-release 4), in all 16 voices: the low-morale lines, the greetings by mood,
  the talk openers, the strangers', visitors', enclaves' and bands' greetings, an enclave's refusal to let one of its
  people go below Allied, and the talk lines about a favor for a player with no home yet.

## Packing and the stockpile (section 5)

- **Each piece packs at its real value.** The game prices bulk goods by the bundle (wood 25 for 50, clay 6 for 150), but
  the packing station counted every piece at the whole price: 20 small stones made a Materials unit while it took 84
  forged iron. Now one piece is worth the price divided by the bundle size, fractions included: one Materials unit is
  about 1000 small stones, 2000 wood, 400 concrete mix or 84 forged iron. The same goes for opening bundles, the ammo
  refills and the followers' drinks.
- **Fuel:** one unit is now 60 points, about 200 gas (`PointsPerBundleFuel`), and a Small Fuel bundle opens into about 150
  gas cans (it was 15). An opened Small Ammo bundle holds about 5 times as many arrows and bolts as before.
- Whatever is short of a whole unit stays in the box, and the message says what the box was worth. An item with no trade
  value is never packed: it stays in the box and the message names it. `scl value <item>` in the console shows what one
  piece of anything is worth.
- Your stockpile keeps its numbers; bundles made before this build open at the new values.

## Crafting and storage (section 5)

- **Crafting finds every linked storage box in the base** while you stand inside the home zone, wherever the box stands
  (`CraftFromBaseStorage`); 0-SCore alone looks only within 10 m.
- **Upgrades and repairs use the base's boxes too** (`UpgradeRepairFromStorage`, on by default: 0-SCore ships its own
  switch off).
- A box locked against you never counts for crafting, upgrades or repairs, and neither does another community's box.
- **Linked storage with RE Inventory** keeps every box to its grid on a swap and on a batch of deposits too (a box could
  grow past its grid).
- **Open storage from too far away** (the community window) now says you are too far from the land claim, instead of a
  window that flashes and closes, and an item carrying a lot of data is shown in linked storage (it was hidden).

## Survivors and their gear

- **A recruit's weapon keeps its quality.** A hire's quality 6 crossbow came back quality 1 at the first load after he
  joined. Now the weapons a member joins with, and any you hand her, keep their own quality on every copy she uses, with
  their rolled stats. Members already in a save keep the quality they have now.
- **The member inventory panel** stays open while she stands with you, and closes with "<name> had to go." when she
  leaves for a fight or to look at an intruder.
- **Looks are kept across reloads** for survivors the world saves without SC's own record (a companion you hired the
  normal way, a survivor made with the console): they used to get a new face and new clothes at every load.
- **Falling trees spare friendly survivors:** members, stand-ins, recruits, enclave people who aren't hostile and hired
  companions. `FallingTreesHurtSurvivors` true brings back the vanilla crush. Raiders, bandits and strangers nobody hired
  are still hit.

## LandClaimUpgrade 1.6.0 (section 19)

- **The bundled LandClaimUpgrade is now 1.6.0** (1.2.1 in pre-release 4). Its zones and their protection across the whole
  claim, the Claim Menu, the secured check marks, the "Secure <POI>" quests and the red placement preview work for every
  player in multiplayer (since 1.3.0 to 1.5.0).
- 1.6.0 adds texts in each player's own language, and the server takes back a land claim block placed where the rules
  forbid it, into that player's bag (`RevertIllegalPlacement`, default true).
- **In multiplayer every player needs the server's LandClaimUpgrade version** (its network protocol is 4): a player
  without it, or with an older version, can't join. In single player it stays optional.
- New setting `AllyCanClaim` (default false): a claim owner's allies may use its Claim Menu, paying themselves.
- The placement preview turns red as you aim into a POI that isn't cleared.

## Console (CONSOLE_COMMANDS.txt)

- **`scl`** (any player, your own game): `scl ui`, `scl portrait`, `scl voice` and `scl value <item>`.
- New for admins: `sc community` (list, join, leave, owner, disband, mode), `sc influence` (balances, `add`, `set`,
  `log`), `sc value <item>`, `sc settled`, `sc voice where`, `sc voice morale`, `sc voice hello` and `sc voice opener`.
- LandClaimUpgrade: `lcbu` runs on the server for any admin, wherever it is typed; new `lcbu triggers`, `lcbu quests`,
  `lcbu net`, and `lcbuc` (any player's own game).


# Survivor Community 0.1.0 pre-release 4

Everything that changed since pre-release 3 of this 7 Days to Die 3.4 test build; section numbers refer to the included
`README.txt`.

## Highlights
- **0-XNPCCore 3.4.06 and 0-SCore 3.4.25.925.** Needs both now. Members go down instead of dying, and a medic or you can
  revive them; Bond, gifts, weapon perks and the new equipment window work for members; the combat wheel's Melee/Ranged
  toggle is a weapon order.
- **Food and the stockpile.** Every daily change to the stockpile is a whole number. The garden gives 1 food per 5 crops
  (per 4 or 3 with a good gardener), and the Campfire hosts **Prepare a feast** and **Enact rationing**. The community
  window shows each resource's daily net (+N / -N) beside its count, and the days left count what comes in.
- **Members walk to their outposts** and home again, and you can post one from anywhere.
- **The Facilities tab** replaces Activities: defense, beds, water, farm plots, workshop, campfire, radio, watch posts and
  towers, each with what it does and its buttons.
- **Base defense:** Lights out, watch fatigue and salvage after a held attack.
- **Enclaves speak:** on the radio and in person.
- **Twelve new traits and seven new life skills.**
- **Social life:** small talk between members, chats and the evening campfire.
- **Fighting:** residents finish the fight in front of them and keep shooting zombies that chase you out of the base;
  a cornered member fights on rather than bandaging; marksmen switch to melee up close; armor protects survivors and
  raiders fully (a setting).
- **UI mods:** CATUI, Steelshot UI Hybrid, SteelUI and MothUI are supported.
- **LandClaimUpgrade 1.2.1** (bundled; 1.0.0 in pre-release 3): trying to place a claim inside a POI that isn't cleared
  starts a "Secure <POI>" quest, which marks the switches that wake its last trigger-only rooms, and zombies wandering
  into a cleared POI no longer un-secure it.


## 0-XNPCCore 3.4.06 (final) and 0-SCore 3.4.25.925

- **Now needs 0-SCore 3.4.25.925 or newer**, with 0-XNPCCore 3.4.06 (final) and its Voice Control. 0-SCore 3.4.25 sees
  enemies twice as far out as before for "is an enemy near?", so SC's own distances for it are halved: residents stop
  roaming, chatting and gathering and go back to their posts for an enemy at the same distance as before. With an older
  0-SCore they would carry on until an enemy was half as far away.
- **No more doubled rounds after a save.** Since 0-XNPCCore 3.4.06 final, the rounds in a member's gun were kept twice
  every time the game was saved or her area unloaded behind you: in the gun, and again in 0-XNPCCore's own record. Taking
  her gun away then gave you the loaded gun plus the same rounds loose in her bag; she found extra rounds on a later
  draw; with Locked & Loaded she gained a magazine; and she reloaded every time she drew her gun. SC alone keeps those
  rounds again, and a save made since the update is cleaned up the first time it loads.
- **Down stays down.** A downed member whose area unloads (you walked away) is still down when you come back, as
  0-XNPCCore now keeps her. You no longer get a second "is down" message for the same fall, and her Bond no longer drops
  twice for it.
- **A dismembering killing hit kills outright.** A killing hit that dismembers a member (a headshot that takes her head
  off) or blows her apart now kills her instead of knocking her down: that is 0-XNPCCore's rule now.
- **The re-down warning.** Going down again within 10 minutes of a revive is a real death (0-XNPCCore's window, its
  `RedownWindowSeconds`). The "back on their feet" message now says so, with the minutes left, and the community window
  shows "Fragile N min" on the member's row until it runs out. `sc members` and `sc xnpc <id>` show it too.
- **Cornered, she keeps fighting.** A member with no room to back off to heal used to bandage at once, with the zombie on
  her, every time - one member did it 12 times in one fight, and each bandage stops her attacking for a few seconds. Now
  she keeps fighting while her health is above 35% and bandages at once only below it. With room to back off nothing
  changes: she backs off, then heals. `CorneredHealBelow` in `Config/blocks.xml` sets the 35%.
- **The weapon toggle is an order.** 0-XNPCCore's new "Melee -> Ranged" / "Ranged -> Melee" toggle on the order wheel now
  works like telling her "use your gun" or "use your melee weapon": she keeps that weapon until you order the other one
  (or `sc team <id> auto`). Before, the toggle and SC's own weapon choice fought over her hand. A gun order still gives way
  when the gun has no ammo, a badly hurt member still keeps her distance, and cornered while reloading she still swings
  her melee weapon until she has room (on a Stay or a run, when the zombie is right on her, until it steps back).
  Ordering her weapon by talking sets the toggle too.
- **Residents fight what is in reach.** A resident at home sometimes walked off from the zombie in front of him toward
  one 25 m away, outside the base. Residents now finish the fight at hand first. They keep shooting a zombie that is
  after you or a member when it leaves the base (following you out, say), as far as their gun reaches. They don't chase
  one farther than their leash (a few meters past the base edge), and a zombie wandering by is still left alone.
- **Quiet kills.** Telling a member to take an enemy out quietly while she holds a torch no longer keeps her on her melee
  weapon for good afterwards, and SC no longer swaps her weapon in the middle of the stalk. A member sent home no longer
  carries on stalking an enemy from before. The console shows the new hunting stance as "hunting".
- After a load SC's restored gun is no longer swapped out again when her weapon preference is ranged.
- A member's fight posture no longer flickers to "no fight" and back for a moment when her target is lost for a tick.

## Survivors

- **No more life skills that do nothing.** New survivors no longer roll Fitness or Firearms Instructor: both wait for
  the gym and the range, which aren't in the game yet. Survivors who already have one keep it. (`SpecialtyWeights` in
  `Config/blocks.xml` brings them back with a weight above 0.)
- **Marksmen use their melee weapon up close.** A member whose best skill is Shooting used to keep her gun against
  everything, even a single zombie at arm's length. She still shoots at range, but against a lone zombie, or in a fight
  she isn't losing, she switches to her melee weapon once it is within 4 m (`PostureMeleeDist`), like everyone else,
  and back to the gun once it is past 5 m. Hurt, swarmed or facing raiders she keeps the gun.

## Community window

- **The day's net beside each resource.** The stockpile across the top of the community window shows, next to each
  count, what the next day's end will add or take: +N in green, -N in red. Six members and nothing growing shows -6 by
  the food; an outpost sending 2 food makes it -4. It counts the outposts (deliveries, upkeep, haulage, workshops),
  allies' bundles, the garden, wells and dew collectors, what your people eat and drink, and the Meds the injured need.
- **Days left count what comes in.** The "N days remaining" under the food and the water now subtract the outposts'
  deliveries, allies' bundles, the garden and the wells from what is used; covered entirely, it reads "+N a day spare".
- **Farm plots** are a facility now: the living crops, the food a day, the crops a food takes (and your gardener), and
  how many more crops make the next food.
- The Facilities list scrolls with the mouse wheel, a row at a time.
- A feast and rationing never run at once: no feast while the community is on rations, no rationing during a feast.
- Quieter log: the one-line-per-patch list only appears with `DebugLogging` on, at world load (the start-up summary
  line stays).

## Food

- **The garden is easier.** It makes 1 food a day per **5** crops instead of 10, and no longer needs a gardener at all.
  A good gardener at home still helps: from level 4 it is 1 food per 4 crops, from level 7 1 per 3. Only your best
  gardener counts, and there is no cap any more (it was 1 food per gardener star). `CropsPerFood` and the new
  `GardenerCropsPerFood` in `Config/blocks.xml` set it.
- **Prepare a feast.** With a cook at home and a campfire in the base, the Campfire on the Facilities tab has a new
  action: for 3 food, every member and you get +10 morale and +10 max stamina for an hour of play, +1 morale and +2
  max stamina more for each level of your cook above the first. Once a game day.
- **Enact rationing.** Also at the Campfire: at the end of the day the community eats half its food (rounded up), for
  -15 morale and -15 max stamina for an hour. Once a game day.
- The Gardening and Cooking descriptions say so, the morale breakdown lists the feast and rationing, and the day's
  report says how much food rationing spared.

## Armor

- **Armor now protects survivors and raiders fully.** SC used to halve what worn armor gave them. Two new settings in
  `Config/blocks.xml` set it instead, `SurvivorArmorResist` for SC's survivors and `RaiderArmorResist` for its raiders:
  0 (the default and the most) is the protection the same armor gives you, -0.5 the old half, -1 none. A
  survivor or raider takes a changed value the next time it spawns or the game loads. Other packs' survivors keep their
  own armor, as before.

## UI mods

- **SC works with CATUI, Steelshot UI Hybrid, SteelUI and MothUI.** Each UI mod gets a few small fixes so SC's tabs, the Home
  Status panel and SC's windows stay reachable and readable:
  - **CATUI:** the Home Status panel moves below CATUI's compass clock and enemy alert bar.
  - **Steelshot UI Hybrid:** the Community and Radio tabs move to the screen's top-left corner, between Steelshot's tab
    bar and its party list (it pushed them off the screen). The member inventory and linked storage draw over Steelshot's backdrop instead of
    under it. Steelshot's backdrop goes behind SC's two pages, the Home Status panel moves below its compass onto its
    glass plate, and the Community button in the ESC menu takes Steelshot's look.
  - **SteelUI:** SteelUI rebuilds the player menu's tab bar after SC has added its tabs, which removed them (and with
    them the only way into the radio from a handheld radio). A new small folder in the zip,
    `zzzz_SteelUI_SurvivorCommunity`, loads after SteelUI and adds them back in SteelUI's style. The member inventory
    keeps its own slot size (SteelUI's slots overlapped), and the Home Status panel moves under SteelUI's location row.
  - **MothUI:**
    - The Community and Radio tabs sit at the end of MothUI's page bar at its spacing (they landed left of their
      slots), and the pages are titled COMMUNITY and RADIO (they read SCCOMMUNITY and SCRADIO).
    - Talking to a survivor: the talk card moves to the right of MothUI's dialog card (it covered the line and the
      replies), and SC's separate line box stays hidden because MothUI's card shows the line. Enclave lines show
      their names there instead of `{enc}` and `{leader}`, and the replies page by 6 to fit the card.
    - The Home Status panel is a MothUI HUD widget: top right by default, and Edit HUD can move, resize or hide it.
    - The Community and Radio pages shrink to fit between MothUI's top bar and footer on screens too short for them.
    - The packing station and linked storage strips are glass cards of their own under MothUI's loot card, so its key
      hints stay visible.
    - SC's own windows keep their vanilla look on MothUI's glass for now.
- **MinimalistHUD + PhysicalPDA** has its own support for SC built in; SC leaves that to its author.
- Use one UI overhaul at a time: none of these runs together with another (Ashfall UI included).

## Members walk to their outposts
- **You can post a member to an outpost from anywhere.** They no longer have to be near you: they set off from home on
  foot, the way a runner leaves on a supply run, and take up the post when they reach the outpost's claim. Near you they
  walk out of the base and you can follow them; out of sight they travel on, and you can meet them on the road.
- **The journey is safe:** no dice, no distress calls, no radio calls, and they keep going even when hurt. If something
  attacks them while you are near, they fight.
- **On the way** they already hold their post, so you can't assign more people than an outpost has posts, but they add
  nothing until they arrive. The Outposts tab shows them in the garrison as "on the way to (outpost), about N h", and the
  Members tab says "On the way to (outpost)". They can't be sent on a run, posted elsewhere, put on watch or asked to
  follow until they get there.
- **They walk home too.** Recall a posted member (the x on their post, or Recall home) and they leave the claim on foot;
  recall one still on the way and they turn back. When an outpost is lost, disbanded or overrun, its staff walk home
  the same way (hurt after an overrun) and anyone heading there turns back. They are residents again only when they walk
  in at home.
- A walker who reaches the claim while you are there becomes the stand-in on the spot; recalled while you are there, the
  stand-in steps aside and the member walks off from the same place.
- **Someone posted while you are away from home** sets out for real too. SC loads the few chunks around their body for a
  moment and takes them on the road. Anyone else standing in those chunks loads for that moment as well, so a crowded
  base can cause a short hitch. Recalled from the outpost the same way, their stand-in keeps its spot until the member
  steps in there. If that fails, they travel out of sight until you next come home (logged). If their body is gone from
  home, a new posting is called off and you are told to use Call back.
- People posted by an older build are taken on the road the first time you are home, or when you recall them.
- Posting journeys always walk, whatever `PhysicalRuns` says.
- **Console:** `sc outpost post` works from anywhere and says how long the walk is; `sc outpost recall` also turns back
  someone on the way; new `sc outpost skip <member>` ends the current leg of the walk now, and `sc outpost overrun <id>`
  overruns an outpost now (only one with a room an overrun can bring back, as a real one). `sc outpost list` shows who is
  on the way and who is walking home.
- **Saves:** a save made mid-journey carries on from where they were. A posted member's record carries their body, kept
  compressed (about 4.5 K characters each, a third of a runner's).
- **Going back to an older build costs your outposts' people their bodies.** The first time you are home, this build takes
  the body of everyone posted at an outpost, including people posted by an older build, into its own record. An older
  build shows them, and everyone on the road, as missing residents. Call back brings each one home with a new body: what
  was in their bag, their current health and their buffs are lost.

## Whole-number economy
- **Every daily change to the stockpile is a whole number now.** Nothing is carried over in hidden fractions and nothing
  is owed: what the windows show ("+2 food a day") is what arrives, every day, instead of 1, 1, 1, 1, 2.
- **Food use doubles: each member eats 1 food a day** (it was half a bundle). On the first day after the update your food
  stock lasts **half as long** as it did, so the days of food left and the food part of morale drop at once, and a
  community with little food can go hungry on the first rollover. Top up the food, or send a food run, when you load.
- Water is still 1 a day per member. **Members still on their way to the base** (a whole group that joined you) eat and
  drink nothing until they arrive. Members posted at an outpost or out on a run eat and drink as before.
- **Bottomless Stomach** eats 2 food a day. **Eats Like a Bird** eats 1 like everyone, but going hungry does not lower
  their mood.
- **The cook** at home saves 1 food a day per 2 stars, rounded up (1 at 1 or 2 stars, 4 at 7), never more than half of
  what the community eats. The days of food left in the morale breakdown and the community window now count the cook.
- **The garden** makes 1 food a day per 10 living crops, at most 1 per star of all your gardeners at home.
- **Outposts make 1, 2 or 3 bundles a day by level**, whatever they make (medical and ammo too). Then: +1 for a tier 4 or
  5 building, +1 per member posted, +1 once when a posted member's specialty fits (gardeners now fit water outposts too),
  +1 built up (2 beds and 1 facility you built inside; a food outpost may count 10 crops for the facility), quiet -1 (it
  can make nothing) and push +1. Every outpost of the same kind after the best makes 1 less (never below 1). Once an
  outpost makes 2 or more, 1 of them is its second resource: a fire station at level 2 sends 1 medical and 1 fuel. There
  is no daily cap any more.
- **Upkeep is 1 building material a day per outpost at level 1 and 2, and 2 at level 3** (a level 1 outpost cost almost
  nothing before). An outpost that is damaged or has its sleepers back makes nothing and now pays nothing that day.
  **Hauling** costs 1 fuel per 5 bundles delivered that day.
- **No outpost debt.** A day the stockpile cannot pay the whole upkeep, the outposts are run-down: each makes 1 less a
  day until a day the upkeep is paid in full. A day it cannot pay the hauling, they carry on foot: at most 2 a day each.
- **Supply runs** bring whole bundles: 2, +1 at 3 Wits stars and +2 at 6, the same again for the matching specialty, +1
  while morale is above 75, +1 with a fuel outpost's motor pool, and +1 when you rescue the runner. **Hoarder** +1 (now on
  a 2-bundle run too), **Tinkerer** +1 on materials and fuel runs, **Scavenger** +1 on a run that finds 4 or more (no
  dice roll any more). A hurt runner brings half, rounded down. Mining runs are unchanged.
- **Salvage yard:** 1 building material less on every outpost fee, upgrade and repair (never below 1). Establishing an
  outpost then costs 1 material and 1 fuel, and a repair 1 (before, it lowered neither).
- **Every number in the windows is whole:** an outpost's row and its yield, a staffer's "+1 a day", "Level 2 - 2 a day",
  "(+1 built up)", the network's costs ("2 building material, 1 fuel a day", no more "about 0.29 fuel"), the water
  facility's "drunk a day" and the days left in the morale breakdown. `sc status` now shows the next rollover's food,
  water, upkeep and hauling; `sc outpost yield` shows each outpost's steps.
- **Settings:** the old fractional settings have new whole-number names (`MemberFoodPerDay`, `CookStarsPerFood`,
  `CropsPerFood`, `OutpostLevelYield`, `OutpostUpkeepByLevel`, `OutpostHaulPerFuel` and more; README section 20). A
  config that still sets an old one loads without errors, and the log says it is ignored.
- **Saves** load as they are. The hidden fractions they carried (less than one bundle each) and any outpost debt are
  dropped.

## Fixes
- **A contested outpost is yours again as soon as you clear it.** It was only checked again at the next day's rollover,
  so after you cleared it the tab kept saying contested. Now it turns active within seconds of the last sleeper, with a
  message. The selected outpost's Produces line (and `sc outpost list`) says what is still left: rooms you haven't walked
  into yet (their sleepers only wake when you do) or sleepers alive.
- **An overrun or squatters no longer re-arm rooms only a door or switch wakes.** Such a room's trigger fires once, so a
  re-armed one kept the outpost contested for good; one already stuck that way no longer counts.
- **No more "sdcs-release threw NullReferenceException" when you quit.** Freeing a survivor's body as the world unloaded
  hit a mesh Unity had already destroyed, and stopped before releasing the rest.
- **Zombies that wander into a cleared building no longer stop you making it an outpost.** A zombie or animal walking
  in after you cleared it doesn't count any more; the building's own sleepers, raiders and hostile survivors still do.
  The same goes for a favor's "clear this building" (setting `PoiClearIgnoresWanderers`).
- **Shooting levels up a third as fast.** Guns kill far more often than melee, so Shooting raced ahead: it now needs
  three times the XP of the other skills for each star (`ShootingXpMult`). Stars your people already have stay, and
  their progress toward the next one stays where it was.
- **A survivor you're recruiting no longer says "I keep hearing good things about your place."** They had no way to
  know, and it played at any morale.
- **You can see which way a guard will look.** An arrow on a Watch post points the way its guard will face: on the
  post's ghost while you place it, over the Guard Tower kit's post, and on a placed post you look at. The post's
  tooltip says it too ("... - faces east"). Setting `WatchPostArrow`.
- **The Guard Tower's paint is old wood again, as it was in 3.2.** The tower was saved in a game that had
  OcbCustomTextures installed, which stores paint in its own wider format. Without that mod the game read the paint as
  a mix of other paints, one of them missing ("Missing paint ID XML entry: 196" in the log). New towers come out
  right. For a tower you already built, stand next to it and run `sc tower repaint` in the console (F1); faces you
  painted yourself keep your paint.
- **A survivor who once walked through a trader's compound can be talked to again at night.** SCore's NPCs run the
  game's trader code, so the first time one stood inside a trader compound it took that trader's opening hours on for
  good: from closing time it refused every talk ("Failed to lock EntityAliveSDXV4 ... Target refused to be locked on
  server"). It also greeted you as the trader, despawned itself when another NPC of the same kind stood within 10 m,
  and (with 0-XNPCCore's always-open stock id) kept re-opening the compound at night. SCore's NPCs - survivors,
  members, enclave people, 0-XNPCCore hires - now never take a trader compound on; the real traders are unchanged.
- **When your community can hold fewer outposts, the newest one goes idle at once.** It used to wait for the day's
  rollover. Until then, after a member died (or Leadership dropped), the community window, the Home Status panel and
  `sc outpost yield` still counted it, and the rollover delivered and charged less than they said. Now it goes idle
  within seconds, with a message, and works again within seconds, with a message, when there is room again. An idle
  outpost that gets its slot back is checked for sleepers at once and turns contested if they came back. An outpost
  overrun by sleepers stays contested even over the limit, so clearing it still gives the "clear again" message, the
  ledger line and the Leadership credit; then it goes idle if there is no room for it.
- **An outpost's row lists everything it sends home** ("+2 meds, +1 fuel/day"); it showed only the biggest.
- **The member detail says how far along a journey or run is.** Under the mood it now reads, for example, "On the way to
  (outpost) - about 1 h, 312 m from home", "Walking home from (outpost) - ...", or where a supply runner is. The line was
  made but never shown.
- **`sc run` gives the reason it refused in words** ("They are on the road to or from an outpost."), not as a
  localization key.
- **`sc tower repaint` finds the towers built before the paint fix.** It looked for a mark in the old paint that the
  game drops as soon as a block is built (the world keeps the paint of six faces per block), so it never found one. It
  now recognizes the old paint mix on the faces themselves. Faces you painted yourself still keep your paint.
- **Survivors no longer get Vanity Vault's anime hairstyle** (Sonja_Med_02, the men's and the women's). One who already
  has it gets another style the next time the game loads them (not one wearing a face made in 0-XNPCCore's character
  creator: that stays as it was made). Any hairstyle on `SurvivorExcludeHairs`
  (Config/blocks.xml) is now swapped on survivors you already met too, not only kept from new ones.

## Enclaves speak on the radio
- **You hear enclaves now.** When an enclave contacts you, the message still shows, and now its leader's own voice says
  their words over the radio, crackle and all: an ally answering **Send a fighter** or **Supply drop** (or that their
  call couldn't get through), a raider group's demand on an outpost and its answer when you pay or refuse, a Friendly or
  Allied group moving away. The leader sounds the same as when you talk to them.
- **In person when they're near.** An ally's fighter says hello as they reach you, a leader answers aloud as their whole
  group joins you, and drifters thank you after you help them fight off the dead, and the one you talked to answers as
  their band joins you: from where they stand within 30 m, over the radio when farther.
- **Only with a radio.** You hear the radio aloud while you carry a handheld radio, or within 30 m of one of your radio
  stations that has power (at home or at an outpost). Otherwise you get the message alone, as before. Someone who walked
  out of earshot before their turn to speak comes over the radio instead, or not at all.
- **Someone always answers:** if the leader is dead or away, the next of their people speaks. A group you have never met
  gives you the message alone.
- **The radio takes turns:** a siege call goes first, then the base's horde warnings, then your runners, then the other
  enclave lines. When too many wait, the least urgent one is dropped.
- **A siege calls again halfway.** If you are not there by half of the siege's time, they radio once more: "Where are you?
  We're losing the wall! Hurry!"
- New setting `EnclaveVoiceLines` (README section 20); `sc radio enc <moment>` plays one now.

## Traits and life skills
- **Twelve new traits:** Night Owl (happier on a night watch), Light Sleeper (up at once for a horde; +1 base defense),
  Scavenger (1 more bundle from a supply run that finds 4 or more), Haggler (radio barter at 3 for 2), Fast Healer (heals an injury without medical
  supplies half the time), Bookworm (+50% from magazines), Squeamish (never the medic), Clumsy (the tools she chops, mines
  and digs with wear 50% faster) and
  Steady Hands (a fifth less aim error), each with its own icon. Iron Stomach, Gun Nut and Brawler wait for the latrine,
  range and gym, and say "(coming later)" on the card.
- **Clashing traits never come together:** Optimist and Pessimist, Cheerful and Pessimist, Hardy and Pessimist, Loner and
  People Person, Eats Like a Bird and Bottomless Stomach, Veteran and Cowardly, Brawler and Cowardly, Medic Training and
  Squeamish, Clumsy and Steady Hands.
- **Seven new life skills:** Construction (repairs stronger blocks on a Base repair duty), Logistics (opened bundles give
  more back), Bartering (cheaper radio and ally barters), Recon (scouting marks 5 sites), Entertainment (a round of drinks
  lifts morale more), and Fitness and Firearms Instructor, which wait for the gym and range. Point at the specialty row on
  a member's card to read what it does.
- Survivors you already have keep their traits and life skill; new survivors roll from the new lists. `sc traits` and
  `sc spec` show and test them all.
- Known limitation: a save loaded in an older build afterwards loses the newer life skills (those members have none).
- New settings: the trait keys in the Traits table, `SpecialtyWeights`, `LogisticsShareTop`, `BarteringCutByStars`,
  `ReconScoutCount`, `ConstructionRepairTiers`, `EntertainmentDrinksPerStar` and their XP keys (README section 20).

## The Facilities tab
- **The community window's Activities tab is now the Facilities tab.** The base's facilities are on the left; pick one
  and its details and buttons show on the right, as on the Members and Outposts tabs.
- **Defense:** the defense rating against the next horde, the noise, the dead's attention and how fast it is growing,
  and the last attack's result. **Lights out** is ordered here (below).
- **Beds** against members and the morale they give, with which beds count; **Water** made against water drunk;
  the **Workshop** (workbenches, forges, chemistry stations, cement mixers) with **Call to work**, which picks a
  resident; the **Campfire**, now home to the round of drinks and **Pour a round**; the **Radio station** and its power;
  **Watch posts** with their guards and **Assign guard**; the **Guard Tower**; and **every well and dew collector** with
  its level, its water and **Upgrade**.
- Nothing was lost from the Activities tab: the round of drinks works as before, from the campfire's entry (no campfire
  needed). The tab reads from what was counted at home, so it shows the same from anywhere.

## Base defense: Lights out, watch fatigue and salvage
- **Lights out:** an order for a quiet night, from 2 hours before dusk until dawn. Your people's noise is halved, and
  every running generator in the base is switched off until dawn (and with it whatever it powers: lights, traps,
  turrets, a radio station on it). At dawn they go back on. **Lights on** ends it early.
- **Watch fatigue:** a watch of 8 hours or more costs the guard 5 mood until they have rested after a full shift.
  Insomniacs enjoy a night watch: +3 mood while it is dark, and no tiredness. A Night Owl keeps her own +6 on a night
  watch and doesn't tire then either (the two never add up).
- **Salvage:** a held attack's corpse pile gives the stockpile 1 material per 5 dead; a fight or siege held without you
  gives the same for the horde your people faced.
- New settings `LightsOut...`, `WatchFatigue...`, `WatchNightTraits`, `WatchNightMood` and `SalvageKillsPerMaterial`
  (README section 20). `sc lightsout`, `sc watch fatigue` and `sc facility tab` in the console.

## Downed, not dead
- **A killing hit downs a member instead of killing her** (0-XNPCCore 3.4.06): she lies there unhurt with a 60-second
  countdown, and you revive her with **E** and a first aid bandage or kit. If nobody does, she bleeds out, and only then
  is it a death. This now covers **residents at home and guards on watch** too, not only followers; runners on a run
  still die at once. `DownedAtHome` false turns the home part off.
- **Medics revive at home.** A resident with the Medicine specialty runs to a downed member at home, even mid-fight, and
  gets her back up with a first aid bandage or kit from her own pack. The nearest free medic goes, one per downed member;
  a medic who is badly hurt herself, on watch or talking to you doesn't. `ResidentMedicsRevive` turns it off.
- **You're told** when a member goes down, which medic is coming or why nobody can, when she's back up and if she bleeds
  out; the community window shows "Down - 42 s" on her row.
- **Nothing undoes a downed member:** a work shift or a talk with her stays on while she is down (her countdown never
  stops), and she can't be sent home, on a run, to an outpost or a watch, or leave until she's up. She doesn't count as a
  fighter for the others, isn't sent after intruders and says nothing.
- `sc downed`, `sc down <name>` and `sc revive <name>` in the console.

## Social life
- **Small talk.** Two residents standing near each other now and then stop for a quick exchange about life at the base -
  the stockpile, the weather, the walls, the nights, food, you - and turn to each other and gesture as they talk. What
  they say fits their traits and mood. 38 pairs, spoken in all 16 survivor voices, with captions in Voice Control's
  subtitle bar.
- **You overhear them** only from 10 to 32 m away; walk up and they stop. One conversation at a time in the base, about
  every minute and a half, and the same two at most once every 10 minutes.
- **Walking over to chat.** Now and then a resident on her walk about the base heads over to a neighbor to talk; the
  neighbor waits for her.
- **The evening campfire.** With a campfire inside the base, free residents gather around it once each evening (from about
  an hour before dusk until bedtime) and during a round of drinks, for 30 to 60 seconds each, and talk. The fire shows lit
  while they are there (flames only: no fuel, no change to the block).
- **Enclaves too:** their people talk with each other and gather at a campfire in their own building.
- **Never** for anyone asleep, on watch, on a work shift, following you, away, downed, hurt and sheltering, fighting or
  with an enemy in sight, or in a talk with you; nothing during a base attack or on a blood moon night.
- **Strangers greet a group once:** when one wild survivor greets you, the others around them no longer greet you one
  after another.
- **Bedtime follows 0-XNPCCore.** SC now reads 0-XNPCCore's own `SleepAfterDuskHours` and never puts anyone to bed
  before it, so raising it there can no longer send leased members to the campfire.
- New settings `ResidentSmallTalk`, `SmallTalk...`, `CampfireGathering`, `Campfire...` and `ScGreetOnePerGroup` (README
  section 20); `SmallTalkTtsFallback` (off) lets a survivor without recordings use Voice Control's own small talk with its
  text-to-speech. `sc chat` shows and tests it all.

## 0-XNPCCore 3.4.06
- **Equipment... opens the member's inventory panel.** 0-XNPCCore 3.4.06's new equipment window (the "Equipment..." talk
  row, the hold-E ring's Equipment and Jobs and gear's Equipment) opens SC's Survivor Inventory panel for members. Hired
  strangers keep 0-XNPCCore's window. The ring no longer shows a second "Inventory" entry on members.
- **Every member has the Equipment... row again**, a guard on watch and a resident you are not linked to included. With
  3.4.06 SC's "Show me your inventory" row for them had disappeared.
- **Choose your member's ammo type.** For a gun that takes more than one kind of ammo, the line beside Ranged in the
  inventory panel shows the kind they use and their rounds of it; click for the next kind they have, right-click for the
  one before. They reload with it and the stockpile refills that kind. When it runs out they use what they have and
  switch back once they have it again. With Locked & Loaded the chosen kind goes into their magazines once one is empty;
  until then the line shows it as "loose". Picking it through 0-XNPCCore's order wheel or by voice counts too.
- **"Use the weapons I gave you." is gone.** 3.4.06 removed the weapon menu it lived in; drop the weapon on the panel's
  Ranged or Melee slot instead.
- **No debug Remove on members.** 0-XNPCCore's debug Admin page no longer offers "Remove (debug)..." on SC's people: it
  deleted the body without a death and left a member with no body behind.
- **Fixed:** with 3.4.06 every load logged two errors about a missing "What are you carrying?" patch; it is now skipped
  quietly.
- **Fixed:** closing the member panel could make 0-XNPCCore's equipment window pop up the next time you closed a chest.
- **Fixed:** a resident you were talking to could lose the talk link while 0-XNPCCore's equipment or gift window was open.
- **Fixed:** with 3.4.06 two more of SC's patches were off, each with an error at every load: a member who read a
  crafting magazine as training shook her head and said "I already know what that one teaches." (her XP was still
  paid), and a resident given Follow + loot, Loot here, Mine or Dig clay took the job instead of refusing it. Both
  work again.

## 0-XNPCCore 3.4.06: Bond, gifts, weapon perks and the party
- **Bond.** Each member now has a Bond with you, from -15 to +15, that adds to their mood: a gift raises it by its points
  (0-XNPCCore's count, at most 6 a day), being revived +3 (by anyone), a blood moon survived with you +4 (with you when it
  starts and when it ends), going down -2, an enemy on them that you kill +1 (at most 3 such kills a day). It fades 1 a
  day. A down and its revive count once each, with or without Voice Control. It shows on the talk card under their
  mood and in the community window beside their mood word.
- **SC owns their standing.** 0-XNPCCore no longer keeps its own trust and affinity for your members, and their events and
  deaths no longer change your trust with it, so they never change what your paid companions cost. Its **Your progress**
  page reads "Trust: ... Feels: ..." from the member's Bond and mood, and Voice Control's `vc standing` on a member shows
  the same.
- **Gifts.** Members take 0-XNPCCore's gifts: first aid kits and bandages (used when hurt, and counted before a medical
  restock), painkillers (used as a last resort, for 40 health), drinks (a follower puts out fire with one), and ammo for
  their gun (loose rounds, loaded into Locked & Loaded magazines). They refuse coins: members are never paid (enclave
  people you enlisted refuse them too).
- **Followers carry drinks.** At home a follower with no drink left is given 2 boiled water from the Water stockpile, at
  most every 12 in-game hours, so they can put out fire on themselves.
- **Weapon perks from the stars.** Shooting stars give 0-XNPCCore's gun and bow perks and Fighting stars its melee perks:
  rank 1 at 3-4 stars, 2 at 5-6, 3 at 7, on top of the damage per star. They show on the Your progress page; perk books
  still add their own bonuses. Every member now keeps a Progression for it, crafting on or off (with both
  `MemberWeaponPerks` and `CraftSkillsEnabled` off, none, as before).
- **The party cap.** "Come with me." (talk, voice, window) is refused while 0-XNPCCore's party of 8 is full, paid
  companions included: "Your party is full (8/8)." `MaxFollowers` (2) still comes first.
- New settings: `MemberBond`, `BondCap`, `BondDecayPerDay`, `BondGiftPerPoint`, `BondRevive`, `BondBloodMoon`,
  `BondDowned`, `BondKillOnHer`, `BondKillPerDay`, `BondLoyalAt`, `MemberRefuseCoins`, `MedicPainkillers`, `PainkillerHeal`, `MemberDrinks`,
  `MemberDrinksBelow`, `MemberDrinkItem`, `MemberDrinksCooldownHours`, `MemberWeaponPerks`, `SharePartyCap`.
- New console commands: `sc bond [name]`, `sc bond <name> add|set <n>`, `sc bond <name> event <gift|revive|bloodmoon|down|kill>`,
  `sc bond decay`, `sc perks [name] [apply]`, `sc party`.

## Members' gear
- **Fixed: a member's tools and weapons no longer change quality.** Taking or swapping a member's gun or melee weapon,
  or loading the game, re-rolled the quality of every tool they carry, and of the weapons SC gave them. Their work-kit
  tools and those weapons now keep one quality each, and every other item they carry keeps its own when you swap their
  weapons. Weapons and tools you hand over keep exactly the quality they had.

## Loot
- **Store crates always hold a resource bundle.** Shamway (food or water), Pop-N-Pills (medical), Shotgun Messiah and
  Savage Country (ammo), Pass-N-Gas (fuel), and construction, Working Stiffs and Mo' Power (materials) crates each
  hold one bundle of their store's resource: Small 80% of the time, Medium 17%, Large 3%. Savage Country, Working
  Stiffs and Mo' Power crates had none before; the others had one only 6-32% of the time.
- **Air drops always hold at least one bundle:** a Medium food, medical, ammo, materials or fuel bundle, on top of the
  usual chances.

## Polish
- **The member inventory panel closes when that member takes a hit,** and a message says why. Your own fight, a hit on
  someone else, or their bleeding leave it open.
- **Linked storage says when the base has no storage boxes** at all, instead of "No box has room for that." An outpost's
  storage with no boxes, and a base only partly loaded, get their own message.
- **Spoken "dismiss", "pick up" and "hire":** when one of SC's people answers with their own line, the subtitle now shows
  that line too, not Voice Control's own reply.
- **The Watch Post's description names the numbers your settings use:** how many posts, the shift's hours, how much
  farther the guard sees, the ammo bundles a shift takes and how much each manned post slows the dead's attention.
- **Voice clips use less memory:** SC keeps at most 24 MB of its voice clips loaded (`VoiceClipCacheMB`) besides the
  48-clip limit, and drops a clip nobody has needed for 10 minutes (`VoiceClipIdleMinutes`). A line that is playing is
  never cut.
- **`sc mags`** in the console lists members' Locked & Loaded magazines against their tier's count. A member who got
  extra magazines before the duplication fix keeps them; `sc mags <name> trim` shows which ones a trim would remove, and
  `sc mags <name> trim confirm` removes them.

## Voices
- **The order wheel answers in their own voice.** Picking an order on 0-XNPCCore's order wheel no longer has the survivor
  say the slot's name ("Close", "Far", "Jump down", "Aggressive", "Loot here"): she gives that order's reply in her
  recorded voice ("I'll stay close.", "Weapons free."). "Come here" leaves her "On my way." alone, and "Whatever" on the
  Emotes page is done without a word. Roles, emotes and dances answer this way too. An
  order she does not carry out (your party is full, or you are not her leader) keeps the slot's name.
  `VoiceWheelAcks` turns it off.
- **One line at a time.** When one order makes two lines at once (Come here's "On my way." and then "Coming right
  back.", a gift's thanks and then its reply), the second no longer cuts off the first; anything else, a call for help
  when she goes down included, is always heard. `VoiceOneLineSeconds`.
- **SC greets all of its people.** Voice Control no longer greets a runner you meet on the road or one on the way to the
  base (they greet you with a member's line that fits away from home, never "Welcome home, boss."), nor an outpost
  stand-in, a member out of sight on a posting or a run, or someone hostile to you (they say nothing). Where a voice has no recording
  of the greeting, Voice Control greets as before. `ScGreetingsOwnAll`.
- **Refusals said aloud.** A resident refusing a field job, a member refusing to fight with her work kit, and "Come with
  me." when your party has no room are spoken too, when she is within 30 m and neither asleep nor down,
  and Voice Control's "yes" to the refused order is neither said nor shown. `VoiceSpokenRefusals`. A
  spoken "follow me" with no room in the party now answers "You've already got a full crew with you. Ask me again when
  there's room." instead of "I can't right now.".
- **Lines that name an item play a recording too:** "Now I know how to make Forged Iron." plays "Now I know how to make
  something new.", and the caption still names the item.
- **105 more lines per voice, recorded in all 16 voices** (709 in all): 0-XNPCCore 3.4.06's gift, downed, crafting,
  patrol, ammo and book lines (with three ways to say thanks for a gift and three to call out when going down), the role
  and emote replies, Voice Control's go-there refusals, SC's own answers that Voice Control spoke in its voice (dismiss,
  hire, pick-up, follow, trade, the training line), a mining runner's radio lines, and an enclave's siege calls, its
  half-time call and its request announcements on the radio.
- **Fixed:** "I need fuel for that." no longer plays the recording of "I need more materials for that.".
- **Fixed:** Voice Control 3.4.06's "I'm in your way - point past me." and "I'm not hired yet - what have you got to
  offer?" play their recordings again: punctuation no longer decides whether a line matches.
- `sc voice barks` shows the new switches and this session's counts.

# Survivor Community 0.1.0 pre-release 3

Everything that changed since pre-release 2 of this 7 Days to Die 3.4 test build; section numbers refer to the included `README.txt`.

## Highlights
- **Members fight as a team.** Each member weighs their side against the enemies around them: in a fight their side can win they use their melee weapon, otherwise they keep their distance and shoot. At home, backing off never takes them out of the base.
- **Hurt members look after themselves.** They restock first aid from the stockpile's Meds, back away before bandaging and slowly regain health out of combat. Badly hurt at home with nothing to heal with, they shelter indoors or kite with their gun.
- **A real inventory panel for members.** "Show me your inventory" opens a Survivor Inventory panel where you equip a member's gun, melee weapon, armor and job tools by dropping items on slots.
- **Mining runs.** Send a resident out to mine stone and ore or dig clay; the haul lands in your home crates as real items.
- **Bundles can be opened** into an assortment of goods, so supplies can come back out of the stockpile.
- **Members sleep at night** in the base's beds, through 0-XNPCCore 3.4.05's routine.
- **Starting a community is your choice**, from a land claim's radial, and the land claim block has a new desk-and-locker model.
- **Fixed a bug that stopped your player data from saving** while an enclave request quest was in your journal.

## Combat
- **Team strength.** Once a second each member counts their side within 15 m (their Fighting stars, health and weapon, the other members, and you) against the awake enemies there; during a horde at the base, the whole defended area counts. A healthy member alone against one walker is a matched fight; alone against a feral, or two members against four walkers, is not.
- **You count only while you fight.** You count double, but only for 5 seconds after you hit an enemy near the member; standing by, or only being chased, you count for nothing.
- **One posture per member** decides their weapon and moves (section 15). They change weapons at most once every 5 seconds, unless they can't swing at the zombie.
  - **Melee:** a matched fight, at least 60% health (70% to go back to it), not swarmed. They fight with their melee weapon and don't back away; holding a gun, they shoot until the zombie is within 4 m, then switch once. A member whose best skill is Shooting stays on the gun while it has ammo.
  - **Kite:** any other fight with a gun that has ammo: outmatched, swarmed, hurt, raiders or anyone armed, a cop or a demolition zombie, or your gun order. They shoot, back off from anything within 2.5 m and don't switch to melee up close.
  - **Hold:** on watch or on a Stay order they keep their post and their gun. **Shelter:** badly hurt (see below).
- **A swing they can't take means the gun.** When a wall, a fence post or bars block the swing, the gun comes out at once and they kite that zombie for 45 seconds (90, then 180 if it happens again).
- **Backing off stays inside the base.** A member with a gun backs off from an enemy within 2.5 m and shoots from 2.5 to 4 m. At home each step back (10, 6 or 3 m) ends on a floor inside the home zone, clear of obstacles and out of every zombie's reach.
- With no such spot, or when a zombie keeps pace, they stop after about 1.5 seconds and shoot. Away from home they back off the way 0-XNPCCore does.
- **Cornered.** Cornered and reloading, or cornered for 3 seconds without a shot, a member swings their melee weapon until there is room again, never at a cop, an armed enemy or a zombie they can't hit. If no swing lands in 2.5 seconds, the gun comes back.
- **Your weapon orders stick.** Ordering a member's gun (the weapon menu, or by voice) keeps them on it until you order their melee weapon, and the other way round.
- **Cowardly members** hang back with their gun and run only from a fight going badly; at home they retreat inside rather than leaving the base.
- **Intruders.** A zombie inside the base that is after nobody now gets the two nearest free residents sent to fight it. One wandering past outside, or more than 6 m above or below the base's levels, is left alone.
- **Who residents go after.** At home, residents fight only an enemy that is after a member or you (plus the intruders above). During a base attack they still defend the whole base, and guards on watch keep shooting from their posts.
- `sc team <name>` shows a member's count, posture and the reason for it.

## Healing and getting hurt
- **Restock from the stockpile.** A member at home who runs out of first aid bandages and kits takes 1 medical unit from the stockpile and is topped up to 1 first aid kit, 2 first aid bandages and 2 cloth bandages (only what they lack), even mid-fight, at most once a day.
- **Before a supply or mining run** they restock the same way if they carry fewer than 2 first aid bandages and kits. The medical units tonight's injured need are never taken, and nothing is given when their pack is full.
- **Emergency restock.** A member at home with no first aid bandage or kit, nothing still healing them and under half health is restocked at once, even if they were restocked earlier that day (at most once an in-game hour).
- `MedsResupply` false lets you manage their supplies by hand. `sc meds` shows who was restocked and why not, and the day's summary lists restocks separately.
- **No bandaging with a zombie on them.** While an enemy after them is within 3 m, a member first backs away (10, 6 or 3 m; inside the base at home, near you when following) until nothing is within 4 m, then uses the item.
- With no room to back off, in a shelter, on watch or told to stay, or when the zombie keeps up, they use it at once, and after 6 seconds anyway. Under half health they use a first aid kit before a bandage.
- **Slow recovery out of combat.** Members regain 0.2 health a second, up to 60% of their health, while nothing threatens them: no zombie within 30 m that is after them or sees them, and none at all within 12 m.
- **Badly hurt with nothing to heal with** (below 35% health), a member stops fighting. At home they no longer run out of the base:
  - with a gun or bow that has ammo they **kite**: they back away from any zombie within 8 m, a step at a time inside the base, out to about 15 m, shooting between steps;
  - without one, or with raiders or bandits about, they **retreat inside**: they run to a roofed room away from the enemy, shut the doors they passed behind them and hold there, fighting only what reaches them.
- **Nobody shelters for good.** Sheltering ends at 45% health or after 20 seconds with no enemy about. A member restocked while sheltering comes out to bandage once nothing has been after them for 5 seconds; with no medicine they come out after 2 minutes once it is safe.
- While that hurt, a member is never walked to a fight, at home or away. (Until now, a member who wasn't Cowardly fought on at any health.)
- **Away from home** a badly hurt follower with a gun kites within 20 m of you instead of running off; without one they run as before. Guards on watch hold their post.

## Members' gear and the inventory panel
- **The Survivor Inventory panel.** "Show me your inventory" on a member now opens SC's own panel on the left instead of the looting screen. It shows the member's card, Weapons (Ranged, Melee), Armor (Head, Chest, Hands, Feet), Job tools (their best tool for Chop, Mine, Dig, Butcher and Repair), their Pack and their Bag (ammo and magazines).
- **Weapons:** drop a gun or bow on Ranged, or a melee weapon on Melee, and they use it; the one it replaces comes back to you. Take the gun out of Ranged and they fight melee only; Melee only swaps, since a member always keeps a melee weapon.
- **Armor:** drop a piece on its slot and they wear it, and their old piece comes back to you; drag one off and they go without.
- **Job tools** you drop go into their pack, and they use the best one for each job. You can take back tools you gave them; the work kit stays.
- **What you hand over comes back exactly.** A weapon or armor piece keeps its quality, mods and wear (it doesn't wear down while they have it), and no loaded round or seated magazine is lost in a swap.
- Items you handed over drop in their backpack if they die, and go into their pack if they leave the community.
- When a slot refuses an item, a message says why (a launcher, dual pistols, an unfinished test item, a tool in a weapon slot, armor for another slot).
- **The panel moves.** Drag its title bar and it stays where you put it; right-click the bar or type `sc ui reset` to put it back. `MemberInventoryPanel` false brings back the looting screen.
- **Weapons from any mod** can be handed over: anything 0-XNPCCore accepts as a weapon, except launchers, dual pistols and tools. Items a mod marks as unfinished test items (such as Combat Sandbox's unfinished IZY Classic guns) are refused.
- **"Use the weapons I gave you."** This row is back in 0-XNPCCore's weapon menu, so a member takes a gun you handed over even when it is unloaded.
- **Wardrobe.** 0-XNPCCore 3.4.05's Wardrobe ("Dress your hires") now really dresses SC's people: members, recruits, enclave and band people. Its picks and the panel's armor slots work together without duplicating items, and raiders are never dressed by you.

## Guns and magazines
- **Guns come out loaded (Locked & Loaded).** The magazine a member takes out when putting their gun away goes straight back in the next time they draw that gun, so it comes out ready to fire, with no magazine duplicated or lost.
- **Weapon attachments.** Survivors' and raiders' weapons can now carry attachments, as loot weapons do (`SurvivorWeaponModChance`, `RaiderWeaponModChance`, `WeaponModTags`). They stay on when the member switches weapons or the area reloads, and the gun you loot from a body has the same ones.
- A survivor's gun with a flashlight lets 0-XNPCCore 3.4.05 turn the light on in the dark.

## Home, land claims and enclaves
- **The community home is opt-in.** No land claim becomes home by itself any more: hold E on a land claim block you own and pick **Start a community here**. **Set as community home** on another claim moves it later, and **Linked storage** shows on the radial once you have a home.
- A save that already has a home keeps it, and `AutoHomeFirstClaim` true brings back the old way.
- Until you have a home, a survivor you ask to join says, in their own voice, that you need a home for your people first, and a message tells you how to start one. If you pick up the home's land claim block, nobody new joins until you set another claim as home or put one back on the same spot.
- **New land claim block.** It is now a desk with a lit lamp and the claim ledger beside a tall steel locker, built from the game's own furniture and lit like the blocks around it. It takes a 3 x 2 x 1 space, turns to face you as you place it, and can be turned but not tipped over.
- **Outpost Claim Block.** The Outpost Flag is now called the Outpost Claim Block. It shares the new model and has an icon you can read.
- **Linked storage past 90 slots.** Without RE Inventory, linked storage opens in its own scrolling window with room for 360 slots, so every stack and free slot shows (9 columns, or 8 with AshfallUI so it fits the screen). With RE Inventory, its grid shows linked storage as before.
- With AshfallUI, the linked storage strip sits under the grid, so AshfallUI's filter tabs can be clicked.
- **Enclave doors.** Every locked door of a living enclave's building, raiders' too, is unlocked as you come near, so you can walk in and find them. The doors aren't opened and don't become yours, and their containers stay theirs (`EnclaveDoorsUnlocked`).

## Runs, jobs and crafting
- **Mining runs.** **Mine** and **Dig clay** now sit beside the resources in the supply-run list (the talk row and the community window). A resident with a mining tool (any pickaxe, an auger or the work kit's stone axe) or a shovel walks to a natural spot 150 to 700 m from home, works it for 6 game hours and walks back.
- A mining run has a supply run's risk, escort, distress calls and radio. Without a tool, the resident refuses and says why.
- The haul is real items: for a whole run with an iron tool, about 180 stone and 90 ore from a vein, or about 240 clay. A stone tool brings 60% of that, steel 140%, an auger 180%, and Wits, traits and morale add to it.
- The haul goes into the home crates, onto matching stacks first. What doesn't fit stays in their inventory, and if you are away it waits until you are home; they won't go again while the last haul is still waiting.
- Asked to Mine or Dig clay as a home job, a resident now points you to a mining run. `sc run <name> mine` or `clay` sends one for testing.
- **Hurt runners turn back.** A runner below 35% health with nothing to heal with gives up the job and heads home as if recalled, bringing what they found so far and telling you so. They come home injured unless patched up on the way (`RunHomeBelowHealth`).
- If a distress call has them pinned down, the rescue still counts when you are within 70 m of where they called from; otherwise the call ends.
- **Runners go around trouble.** A runner who would run from a fight (Cowardly, or badly hurt with nothing to heal with) no longer runs from a zombie and then walks straight back into it: they step around a threat in their way or hold back and shoot, and after 30 seconds of waiting they move on.
- **The work kit stays put.** A zombie lingering out of reach no longer makes a member swap between their weapon and the axe at every tree.
- **Work shifts.** What a resident makes at a crafting station on a work shift now goes into the home crates like the rest, instead of sometimes staying in their inventory.

## Openable bundles
- Hold a bundle and click, or pick **Open** on it, and one bundle of the stack becomes a random assortment of its resource's everyday goods (section 5). The goods go into your inventory, and anything that doesn't fit drops at your feet.
- An opened bundle is worth about three quarters of what packing it took (`BundleOpenValueShare` 0.75), never more than 10% over, with at least one item and each item one stack at most. With three or more craftsman stars in the community it holds a little less, so opening never gives back what packing took.
- A bundle you **Take** at the packing station opens the same way, which is how supplies come back out of the stockpile. The lists are settings (`BundleOpenFood` and the rest), and `BundleOpen` false turns opening off.

## Looks, names and voices
- **Streamer names** (off by default). List your viewers in `%APPDATA%\7DaysToDie\SurvivorCommunity\StreamerNames.txt`, set `StreamerNames` to true, and the new survivors SC makes take those names in order, matched to their sex (`Sarah, female`). Details in section 3.
- Each name is given once per save, except that the name of an NPC you never met who leaves the area goes back on the list. Nobody already in your world is renamed, `StreamerNamesFor` can give names to raiders too, SC rereads the file when it changes, and `sc names` shows the list.
- **With Vanity Vault, the face comes first and the skin tone suits it.** New survivors and raiders get their face first, then a skin tone that fits it.
- **Voices follow the face.** Each survivor speaks with the voices of their face's race, and a White or Asian face with a dark skin tone speaks with Black voices. Survivors you already know switch to a fitting voice the next time they load.
- **Hair color suits the skin and face**, with or without Vanity Vault: medium skin tones never get natural blond or red, and dark tones not light brown either. Gray and white hair stay at about 1 in 5 on everyone, and dyed colors still turn up on anyone.
- **People you already know** get a fitting natural hair color the next time they load (always the same one, and never gray in place of a young color). Their face and skin tone are never changed on their own; `sc look <name> tone` gives one survivor a tone that suits their face, only when you ask.
- A survivor whose look needs assets your game no longer has is shown with a stand-in look, but their saved look is kept.
- **All 16 voices are complete.** The two Native women's voices are recorded, so nobody borrows another voice any more.
- **Horde warnings are voiced.** At home, the guard on watch says the horde is gathering, says when they first see it and calls a new all clear, in person within 30 m or over your handheld radio. While you are away, the radio from home speaks the call, the arrival and the result while you carry a handheld.
- `HordeVoiceLines` false keeps the messages only, and `sc radio horde` plays one to test. The "you need a home first" reply is voiced too; a mining runner's radio lines and a few of the newest refusals are text only for now.

## Sleep and routine
- **Members sleep at night.** About an hour after dusk, residents at home go to bed in the base's beds through 0-XNPCCore 3.4.05's resident routine, and they get up at dawn. The day stays SC's: no station work or strolling.
- Only as many sleep as there are beds, and the same members get them each night; with no bed in the base, everyone keeps SC's own night routine. Guards on watch, members on a work shift and anyone you are talking to stay up, and nobody goes to bed on a blood moon night.
- A fight or running from danger still comes first, and sleeping members no longer talk in their sleep.
- Enclave people sleep the same way in their own building; a hostile enclave's never do.
- `SleepAtNight` false keeps everyone on SC's own night routine; `sc sleep` shows who is in bed and why not.

## 0-XNPCCore and Voice Control 3.4.05
- SC works with 0-XNPCCore and Voice Control 3.4.05: the subtitles of SC's voice lines show, and members' power attacks work with melee weapons from weapon packs that use the game's plain melee action.
- **Torches.** Members carry a torch again, so 0-XNPCCore's night torch and left-hand torch pose work for the community. A member holding a torch no longer ends up treating it as their weapon.
- 0-XNPCCore's own bandits, pickpockets and custom NPCs keep their torch while SC is installed.
- **"Follow me" by voice.** Saying it through Voice Control to a member at home now works: they nod and follow, or say why they can't.
- Wardrobe, gun lights and sleeping at night (above) also come with 3.4.05.

## Windows and UI
- **The game's own look without AshfallUI.** The community window, the radio window, the survivor card and the Home Status panel use the game's own look when AshfallUI isn't installed, and AshfallUI's look when it is.
- **Packing and linked storage strips** line up with the box's grid and fit both the game's grid and RE Inventory's narrower one. The buttons have short labels (Food, Water, Meds, Ammo, Mats, Fuel, Lux) with the full text on hover, and the stock line wraps.
- **Morale colors.** The community window's morale bars, the Home Status dot, the survivor card's mood word and the morale buff icon are green from 50, amber below 50 and red below 25.
- **The talk card moves.** If your UI mod puts the survivor card over the responses, drag it by its name bar; it remembers its place (right-click the bar or `sc ui reset` to put it back).
- On the survivor card, a long name no longer runs under the portrait.

## Fixes
- **Player saves.** While an enclave request quest (a siege included) was in your journal, every autosave of your player data failed, so your inventory, XP, position and quests stopped saving. Fixed, and SC now also stops any other mod's quest from breaking the player save this way.
- A save hit by that bug saves normally again once loaded with this version; what happened after its last good save isn't recovered.
- **Duplicate magazines (Locked & Loaded).** Members no longer gain an extra magazine every time they change weapons or the world loads. Magazines a member already picked up this way are not taken away.
- **Station crafting.** A member crafting at a station you have open no longer sends the output into your inventory or counts it as your crafting (no crafting XP for you). Their crafts wait at the station while its output is full, and count for the member once per item.
- **Members walking out of the base.** In a base built inside a POI, a member at home no longer walks out of the base when a zombie comes for them and wanders back later.
- **Escorted members** walk to their post instead of vanishing from beside you as you step into the base.
- **Swinging in reach.** A resident defending the base swings at a zombie already in reach instead of walking into it.
- Closing a runner's rescue quest no longer throws an error.

## New and changed settings
All in `Mods\SurvivorCommunity\Config\blocks.xml` (section 20). Restart the game after a change.

| Setting | Default | What it does |
|---|---|---|
| `AutoHomeFirstClaim` | false | true: your first land claim becomes the home by itself, as before |
| `EnclaveDoorsUnlocked` | true | Enclaves' locked doors are unlocked as you come near |
| `StationWalkIn` / `StationWalkInMetres` | true / 30 | A member you escort home within this many meters walks to their post |
| `OutpostAttacks` | true | Outpost risk (attacks, blood moon rolls, squatters, raider demands). Already true in pre-release 2's file, though its notes said off; now the notes and the built-in default agree |
| `StreamerNames` / `StreamerNamesFile` / `StreamerNamesFor` | false / StreamerNames.txt / survivors | Viewers' names for new survivors; the names file; who gets them (`survivors`, `raiders` or `all`) |
| `BundleOpen` / `BundleOpenValueShare` | true / 0.75 | Bundles can be opened; what an opened bundle is worth, as a share of its packing value (at most 0.85) |
| `BundleOpenFood` (and `...Water`, `...Meds`, `...Ammo`, `...Materials`, `...Fuel`, `...Luxury`) | everyday supplies | What each kind opens into, as `item:weight` lists |
| `RunHomeBelowHealth` | 0.35 | A runner this hurt with nothing to heal with heads home (0: never) |
| `MiningRuns` / `MiningRunSiteHours` | true / 0 | Offer Mine and Dig clay as runs; game hours at the spot (0: same as `RunSiteHours`) |
| `MiningStonePerHour` / `MiningOrePerHour` / `DigClayPerHour` | 30 / 15 / 40 | Haul per site hour with an iron tool and 1 Wits star |
| `MiningToolTierMults` | 0.6,1,1.4,1.8 | The haul by the tool's tier |
| `HordeVoiceLines` | true | Horde warnings are spoken as well as shown |
| `TeamMelee` / `TeamRadius` | true / 15 | Team strength decides melee or kite; how far around a member it counts (m) |
| `TeamMargin` / `TeamLeaveMargin` | 1 / 0.8 | A fight is matched at this many times the enemies, and stops being matched below the second |
| `TeamLowHealth` / `TeamLowHealthBack` | 0.6 / 0.7 | Below this share of health the gun again; melee again from the second |
| `TeamPlayerWeight` / `TeamPlayerFightingSeconds` | 2 / 5 | How much you count while fighting, and for how long after your hit |
| `TeamSwapHoldSeconds` / `PostureDwellSeconds` / `PostureMeleeDist` | 5 / 5 / 4 | Time between weapon changes; time before a melee/kite switch; how close a zombie gets before a matched member switches to melee (m) |
| `TeamThreatTags` | walker:1, feral:2, radiated:3 ... | How much each kind of enemy counts |
| `InvestigateIntruders` / `InvestigateResponders` / `InvestigateRadius` | true / 2 / 0 | Residents go after idle zombies in the base; how many go; from how far (0: anywhere in the zone) |
| `InvestigateEnterMargin` / `InvestigateHeight` | 0 / 6 | How far outside the zone, and how far above or below the base's levels, an idle zombie still counts (m) |
| `BackOffHome` / `BackOffSteps` | true / 10,6,3 | At home, back-offs end inside the base; the steps tried (m) |
| `BackupKeepDistanceMax` / `BackOffNoPointSeconds` / `StandOffShootSeconds` | 2.5 / 1 / 1.5 | Back off from an enemy this close (m); shoot this long with no spot; shoot this long after a step that gained nothing |
| `FleeBelowHealth` | 0.35 | Below this share of health with nothing to heal with, a member stops fighting (0: off) |
| `RetreatHome` / `RetreatCowards` | true / true | Badly hurt members kite or shelter inside instead of running off; Cowardly members at home shelter too |
| `RetreatHealedAt` / `RetreatClearSeconds` / `RetreatMaxSeconds` | 0.45 / 20 / 120 | A retreat ends at this health share or after this long with no enemy about; a shelter also ends after the third once it is safe (0: never by time) |
| `RetreatFightBackRange` / `ShelterMinThreatDist` | 2.5 / 12 | A sheltering member fights back only at an enemy this close (m); how far the threat must be before a long shelter ends (m) |
| `StandOffMin` / `StandOffMax` / `StandOffFollowerLeash` | 8 / 15 / 20 | A badly hurt member kites from a zombie within the first, out to about the second; a hurt follower kites within the third of you (m) |
| `MedsResupply` | true | Members restock their medical supplies from the stockpile (false: you manage them by hand) |
| `MedsResupplyBelow` / `MedsResupplyRunBelow` | 1 / 2 | Restock at home below this many first aid bandages and kits; before a run, below the second |
| `MedsResupplyMix` | medicalFirstAidKit:1, medicalFirstAidBandage:2, medicalBandage:2 | What 1 medical unit tops them up to |
| `MedsResupplyCooldownHours` / `MedsResupplyKeepForInjured` | 24 / true | In-game hours between restocks at home; never take the units tonight's injured need |
| `MedsResupplyEmergencyBelow` / `MedsResupplyEmergencyCooldownHours` | 0.5 / 1 | Under this health share with no heal item, restock inside the cooldown; at most once per this many hours |
| `MedicSafeDistance` / `MedicMaxWait` / `HealBackOff` | 3 / 6 / true | No bandaging with an enemy this close (m); bandage anyway after this many seconds; back off first |
| `RegenOutOfCombat` / `RegenRatePerSecond` / `RegenCapShare` | true / 0.2 / 0.6 | Slow health regeneration out of combat, per second, up to this share of health |
| `RegenEnemyRadius` / `RegenNearRadius` | 30 / 12 | A threat within the first that is after them or sees them, or any enemy within the second, holds it (m) |
| `SleepAtNight` / `SleepAfterDuskHours` / `SleepZoneHeight` | true / 1 / 15 | Sleep in beds at night; hours after dusk before bed; how far above and below the claim block beds count (m) |
| `MemberInventoryPanel` | true | The Survivor Inventory panel (false: the looting screen) |
| `SurvivorWeaponModChance` / `RaiderWeaponModChance` | 0.5 / 0.5 | Chance of a weapon's first attachment; each further one is half as likely (0: none) |
| `WeaponModTags` | sideAttachment, scope, ... | Which kinds of attachment can roll |
| `VoiceRaceByFace` / `VoiceDarkTonesMale` / `VoiceDarkTonesFemale` | true / Bronze, Umber, Espresso / Chestnut, Umber, Espresso | With Vanity Vault, voices follow the face; tones that give a White or Asian face Black voices |
| `VoiceRaceBySkin` | Vanity Vault's 15 natural tones | Each skin tone's voice race, used when the face gives none |
| `SurvivorTonesByFace` / `HairGroupByFace` | the tones that suit each face / true | The skin tones a new face can get; the face narrows natural hair colors too |
| `SurvivorMidSkinsMale` / `...Female`, `SurvivorDarkSkinsMale` / `...Female` | see blocks.xml | Medium and dark skin tones for men and for women |
| `SurvivorMidSkinHairColors` / `SurvivorDarkSkinHairColors` / `SurvivorGrayHairColors` | 03 LightBrown to 08 White / 04 Brown to 08 White / 07 Gray, 08 White | Natural hair colors for medium and dark skins; the colors that read as age |

## Known issues and not yet tested
- The new combat and healing behavior (team strength, postures, back-offs, sheltering, backing off to heal and the magazine re-seat on draw) has had only limited play-testing. If a member stands still, flips weapons or won't heal, `sc team <name>`, `sc retreat <name>` and `sc meds <name>` say why; please add their output to your report.
- Sleeping at night, mining runs, openable bundles and streamer names have had little play-testing so far.
- A badly hurt member who still has a melee weapon in hand when a zombie comes gets no step back until their gun comes out.
- Cornered with no room, no clear shot and a zombie they can't swing at, a member keeps their gun and waits for an opening.

## Updating from pre-release 2
- Delete the old `Mods\SurvivorCommunity` folder before extracting the new one. A new save made for testing is still best.
- An existing save keeps its community home.
- Land claim blocks placed before the update take on the new model where they stand. It is wider than the old block, so it may overlap something built right beside it.
- Bug reports: [open an issue](https://github.com/Relentless757/SurvivorCommunity/issues) with what happened and your log, `%USERPROFILE%\AppData\LocalLow\The Fun Pimps\7 Days To Die\Player.log`.
