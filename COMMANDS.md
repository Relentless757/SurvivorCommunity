# SurvivorCommunity — console command reference

Everything lives under one command, `sc` (alias `survivorcommunity`), typed into the **F1** console.
`sc` on its own is the same as `sc status`. Every answer is also written to `Player.log` as `[SC console] …`,
so you can run a few commands, close the console and read the results afterwards.

Most commands take `<id|name>` — a member's entity id **or** their name (`sc arms Amy`). `sc members` lists both.

> **Where the log is:** `%USERPROFILE%\AppData\LocalLow\The Fun Pimps\7 Days To Die\Player.log`

---

## Start here — the ones worth memorizing

| Command | What it tells you |
|---|---|
| `sc status` | The community at a glance: stockpile, morale, home, counts |
| `sc members` | Every member, their id, status, post, skills |
| `sc dump` | Everything, for when you want to read it in the log afterwards |
| `sc xnpc [id\|name]` | The 0-XNPCCore side of one body, including whether 0-XNPCCore has marked her target "melee unreachable" (round n08), her last back-off (round k1) and her posture (round k4). Bare, it prints the global patch/counter diagnostic, the session's unreachable-mark totals and the back-off totals |
| `sc scan` | Re-scan the home zone now (beds, facilities, crops by kind - food, medicinal, other - and defenses); prints the billboard-crop pass's cost and the medicinal crops' medical a day |
| `sc day` | Simulate one day rollover, outposts included |
| `sc save` | Force a registry save |

## Making things happen fast (testing shortcuts)

| Command | Use |
|---|---|
| `sc spawn [hostile] [male\|female] [T1\|T2\|T3] [weapon] [weapon] [meleeonly] [ranged-lead\|melee-lead] [Set]` | Spawn to order. **Two** weapon tokens (one ranged, one melee) plus a trailing armor-set name; `sc weapons` lists the tokens |
| `sc give <food\|meds\|ammo\|mats\|fuel\|water\|luxury> <n>` | Fill the stockpile |
| `sc value <item>` | What one piece of an item is worth at the packing station (round pv1: the price divided by the bundle size), and before |
| `sc morale [n]` | Session-only morale override; bare prints the breakdown, `-1` clears it |
| `sc xp <id\|name> <cardio\|wits\|fighting\|shooting\|spec> <n>` | Grant skill xp |
| `sc injure <id\|name>` | **Toggles** the injured flag - run it on an injured member and it heals them |
| `sc recruit <id\|name>` | Recruit on the spot |
| `sc day` | Skip a rollover instead of waiting |
| `settime` | Vanilla. **Careful:** bare `settime day` resets the world to day 1 |

## People

- `sc relink` - re-link the registry to the loaded world
- `sc members` · `sc trust <id|name> [forgive]` · `sc trust warnings [clear]` · `sc recruit <id|name>` · `sc restore <member>` · `sc repost <member>`
- `sc arms <id|name> [melee|ranged]` — what she is holding and why (overwhelmed count, her posture - round k4 -,
  0-XNPCCore's close-melee state); force a hand (her posture may change it back after the 5 s hand clock)
- `sc loadout <id|name> [weapon] [weapon] [meleeonly] [ranged-lead|melee-lead]` — her weapon pair, the quality and
  attachments of what is in her hand, the attachments rolled for each of her two weapons, and (a member) the items she
  was handed exactly through the inventory panel (or 0-XNPCCore 3.4.05's weapon menu), each marked STALE when it is no longer worn/carried
- `sc loadout near [r]` · `sc loadout sim [n] [hostile] [T1|T2|T3] [any]` — roll statistics without spawning
- `sc skills sim [T1|T2|T3] [n]` · `sc aim [id|name]` · `sc anim <id|name>`
- `sc names [reload | reset | test [n] [male|female]]` — the streamer name pool

## Looks

- `sc look <id|name> [tone]` · `sc paint <id|name> [body <id> | face <id> | tattoo <shape>[/ink] | none | roll]`
- `sc look sim [n] [male|female]` - faces rolled without making anyone: bald shares, men's long and no-roll styles, style counts
- `sc gear <id|name> <Set|Outfit|none>` · `sc gear sim [n] [hostile] [T1|T2|T3] [any] [male|female]`
- `sc portrait <id|name|all>` · `sc portrait frame [fov dist yaw eyelift aimlift]`

## Movable windows: the talk card and the member inventory panel *(rounds n10, n11)*

- **`sc ui`** — where SC's two movable windows sit: the talk card (the survivor card while you talk) and the member
  inventory panel ("Character..." on a member). Shows their saved places ("no window moved" when both are in
  their default places), the file the places are kept in (`%APPDATA%\7DaysToDie\SurvivorCommunity\ui_layout.txt`),
  where the talk card is, and, while the panel is open, whose inventory it shows and how full her pack and bag are.
  Read-only.
- **`sc ui reset`** — forgets both saved places: each window opens in its default place again (and jumps there if it is
  open). Right-clicking a window's title bar (the talk card's name bar) does the same for that window.

## Sleeping *(round n06)*

- **`sc sleep`** — every member: whether SC holds the night lease on her, the **exact reason** when it does not,
  and her `SdcsResident` / `.SdcsRoutineWalk` / `SdcsRoutinePhase` cvars (phase 3 = asleep, 4 = waking). It also
  shows how many of the zone's beds are inside the box 0-XNPCCore searches (within `SleepZoneHeight` of the home
  block's height) — only those count. This is the first thing to run if someone will not go to bed. It is read-only.
  Its "sleep clock" line (round U3) shows 0-XNPCCore's own evening and bedtime hours and when SC's lease opens: never
  before 0-XNPCCore's own bedtime, whatever `SleepAfterDuskHours` says.

## Social life: small talk and the campfire *(round U3)*

- **`sc chat`** — the settings in one line; the clock (the hour, dusk, 0-XNPCCore's `HomeBeforeDuskHours` /
  `SleepAfterDuskHours`, whether it is the evening window now); the home's gathering window (`evening:<day>`,
  `drinks:<day>`, `console:<n>` or closed) and its campfire; the cooldowns (next exchange, next at a fire, next walk-over
  roll, the pairs still cooling); this session's counts and the last end; what is going on now (the exchange and its
  lines, a planned walk-over, everyone at a fire); then every resident and loaded enclave person: free, or exactly why not
  (on watch, on a work shift, in bed for the night, downed, posture KITE, an enemy in sight, out of earshot ...), walking,
  your distance and whether you are in earshot (10-32 m), the last window they gathered in, roaming. Read-only.
- **`sc chat <a> <b>`** — `a` opens a conversation with `b` now: the gap, the pair cooldown, how far apart they are and
  how far you are are all ignored, but each must be free (else the reason is printed). **`... force`** ignores that too,
  except dead, downed, asleep or in a talk with you. Prints the pair and how each line is said (`recorded, <voice>`,
  `caption only (no recording yet)` or Voice Control's).
- **`sc chat meet <a> <b>`** — `a` walks over to `b` on her next roam walk (she must be roaming by day for that walk to
  come; the plan lapses after 30 s otherwise). Watch `b` turn to her as she comes.
- **`sc chat gather`** — a gathering at the home campfire now, for 3 minutes whatever the hour: every free resident walks
  over at once. **`sc chat gather end`** sends everyone back.
- **`sc chat lines [id|name]`** — how many of the 76 small-talk lines each voice has recorded, and whether a caption can
  show for them (`VoiceBarkSubtitles`, Voice Control's subtitle mode).
- The pairs live in `Tools/smalltalk_lines.py` (`list`, `gen`, `check`); `python -I Tools/voice_lines.py check` counts
  their clips per voice as the family `smalltalk`, and `Tools/smalltalk_jobs.json` is the recording manifest.

## Gestures *(round GS1)*

- **`sc gestures`** - the gesture settings in one line; this session's plays by pool and band (`homecoming/steady 3`),
  the chatter gestures asked of 0-XNPCCore, the talk-gesture requests (and how many were refused), the hire salutes kept
  off a talk hold, any 0-XNPCCore call found missing; the refusals by pool and reason (`waver: walking 2`,
  `chatter: on watch 1`); each resident's band, the clip she is playing, when her next idle moment is due and how long
  she has stood still; each player's homecoming (open or closed, how many gestured, how many silent wavers).
  `sc voice hello back on` opens a homecoming now. Read-only.
- **`sc gesture why <id|name>`** - why she would not gesture now, per kind (silent waver, idle moment, talk opener, all
  clear, chatter): free, or the reason (on watch, walking, crouched, a clip is playing on her, in small talk ...), with
  the clips her band would pick from; then her idle moment's state, the talk gap and her last gesture. Read-only.
- **`sc gesture <id|name> <clip>`** - she plays one clip of 0-XNPCCore's `Config/SdcsAnimClips.xml` now (`nod1`,
  `handwave1`, `cheer1`, `talk_lookaway` ...), or the console prints why 0-XNPCCore refused it.

## Downed and revived *(round U2)*

- **`sc downed`** — the patch state (`ON - 5 of 5 calls swapped` or the one reason it is OFF), the settings
  (`DownedAtHome`, `ResidentMedicsRevive`, `ReviveMedic...`, `DownedTell`), 0-XNPCCore's revive items, the counters, and
  every member: DOWN with the seconds left (PAUSED when no leader is present for 0-XNPCCore and SC's swap is off), at home
  or away, the medic on the way or treating, or nobody; up: whether a killing hit downs her and by whose rule
  (0-XNPCCore's Leader/Owner link, SC's home rule, or why not), her grace and re-down window; a medic: free, or why not.
- **`sc downed <id|name>`** — one member in full (a medic's own refusal too).
- **`sc down <id|name>`** *(a test shortcut, host)* — knocks her down now through 0-XNPCCore's own `SdcsDowned.Enter`:
  its eligibility (with SC's swap), the floor health, the ragdoll, the marker, the timer, the "is down" tell. A member it
  refuses says why.
- **`sc revive <id|name>`** *(a test shortcut, host)* — 0-XNPCCore's own `SdcsDowned.Revive`: the get-up, the grace, the
  bleed cure.
- The counters (`sc downed`): downs seen, back up (by a resident medic), bled out, unloaded while down; medics sent, let
  go, treatments, fights on the way, nobody to send; held: stationings, shift/talk ticks, verbs refused, the busy flag put
  back, 0 health raised; the swaps: home eligible, home bleed ticks, tells (down, warnings to you).
- The log: `[SC] <name> is DOWN (...)` with the rule that downed her, `<medic> goes to revive <name>`, `<medic> treats
  <name> with <item>`, `<medic> stops going to <name> - <why>`, `<name> is back up after N s down`, `<name> bled out after
  N s down`; 0-XNPCCore's own `[SDCS-DOWNED]` and `[SDCS-MEDIC]` lines (verbose). At load: `downed (round U2):
  0-XNPCCore's downed state patched - ON ...` or ONE error naming what did not match.

## Team strength and postures *(rounds tm1, k3, k4)*

- **`sc team`** — the rule's numbers (matched at F >= `TeamMargin` x T, 1 - exact parity; left below `TeamLeaveMargin`
  x T, 0.8, after 2 recounts, and matched again only after 2 recounts at `TeamMargin`; melee-led from `TeamLowHealth`
  health) and the posture totals, then every loaded member's team verdict: F (her side)
  against T (the awake enemies within 15 m, or the whole defended area during a horde at the base), matched or
  OUTMATCHED, what you counted in it (round k1: "you count 2 x HpF (fighting)" or "you count 0 (not fighting)"; nothing
  when you are not in her area), and whether she is MELEE-LED or why not (on a run, on watch, Cowardly, your gun order,
  no melee weapon, hurt, raiders in the fight, outmatched) - and under it her **posture** (round k4: MELEE, KITE, HOLD,
  SHELTER, INVESTIGATE or none, how long, why, and her hand changes). Last, the **intruders** (round k4): the base's
  levels ("levels y A to B") and whether outside the zone counts, then each zombie inside the base that is after nobody,
  where it is, and its responders with their distance - or "nobody free" with why for the first few residents. A line states the player rule: you count `TeamPlayerWeight` only for
  `TeamPlayerFightingSeconds` after you hit an enemy in her area (a kill counts too; an enemy that is only after you does
  not). Read-only.
- **`sc team <id|name>`** — one member in full: the verdict and its age (STALE after 3 s), why she is or is not
  melee-led, a fresh count with every friend and enemy counted, its distance and weight and how the weight was reached
  (stars, health, weapon; tag weight, health weight; ARMED, melee-unsafe; for you "fighting (you hit zombieX 0.4 s ago)"
  or "NOT fighting (no hit of yours on an enemy in the area in the last 5 s) = 0"), her target and whether it needs the
  gun; then **her posture** and why ("posture (round k4): KITE for 4.2 s - outmatched (...); target #N at 6 m"), a switch
  the dwell holds ("waits to switch to MELEE (...): a switch needs 5 s in the stance ... and 5 s since her hand last
  changed ..."), **her hand** (what she holds, her pair, your weapon order, R2's CORNERED ON MELEE, an equip that did not
  take, 0-XNPCCore's bout, the overwhelmed count against its need - one more while melee-led) with "hand changes N (M in
  the last 3 min), SC's swaps K (J at once), MELEE/KITE switches F; next swap allowed now / in x s", every zombie she
  "cannot swing at" (0-XNPCCore refused her swing: KITE against it N s more), and, a responder, the intruder she is sent
  to. Read-only.
- **`sc team <id|name> auto`** — clears your weapon orders on her ("use your ..." by voice, or 0-XNPCCore 3.4.05's weapon menu), so
  her posture picks her weapon again. The test shortcut after a gun or melee order.
- **`sc team <id|name> hurt [share]`** *(a test shortcut, like `sc run hurt`)* — her body's health down to that share
  of her max (default 0.55, just under `TeamLowHealth`): she stops being melee-led at the next count (KITE after the
  dwell), and is again from 70%. `hurt 1` puts her back to full health.
- `sc xnpc` counts the verdict's work as `x5-team-*`: `recount`, `equip-refused` (a swap's equip did not take: the hand
  rule waits 10 s for her), `unreachable` (a path that ends short, kept 45 s), `outmatched`, `matched-again`,
  `low-health`; `sc xnpc <name>` has a one-line `team strength:` summary. Neither command recounts the attackers (the
  overwhelmed line is the last count, with its age). `sc xnpc`'s team strength line also counts the players' hits noted
  for the rule above (round k1). Round k4 retired `melee-first`, `bout-kept`, `gun-held`, `gun-needed`,
  `gun-needed-close`, `swap-held` and every `x5-team-reach-*`.
- **`sc xnpc`** (round k4) — the line "postures (round k4): now N MELEE, N KITE, ...; this session N swap(s) by SC (M at once:
  a target that needs the gun), K held by the hand clock, F MELEE/KITE switch(es), R refused swing(s)", then one line per
  loaded member: her posture, hand changes in all and in the last 3 minutes, SC's swaps, switches, refused swings, and the
  seconds she spent in each posture; and "intruders (round k4): N seen, N answered, N with nobody free, ...". The counters:
  `posture-melee`, `posture-kite`, `posture-hold`, `posture-shelter`, `posture-investigate-melee` / `-gun`, `posture-none`
  (each time she enters one), `posture-flip` (a MELEE/KITE switch), `posture-swap-to-gun`, `posture-swap-to-gun-at-once`
  (a target that needs the gun), `posture-swap-to-melee`, `posture-swap-held` (a swap the 5 s hand clock held, once per
  hold), `posture-refused` (0-XNPCCore ended her bout or refused its swap: KITE against that zombie), `posture-bout-joined`
  (her melee weapon put in 0-XNPCCore's bout), `posture-bout-exit-held` (its exit for a far or gone target held in MELEE),
  `posture-bout-closed` (the fight over: the bout closed, her melee weapon kept), `x5-kite-keep-gun` (KITE held its 3 m
  swap), `x5-cornered-noshot-melee` (R2's "no shot": 3 s cornered with the gun in hand and no round fired),
  `x5-cornered-skipped` (R2 skipped: a cop, or a zombie she cannot swing at), `x5-cornered-bout-ended` (0-XNPCCore
  ended R2's bout itself), `x5-cornered-noswing-end` (R2's melee with no swing in 2.5 s: the gun back), `investigate-seen`, `-assigned`, `-unanswered`, `-far-walk`
  (a responder run toward an intruder more than 22 m off),
  `-responder-added`, `-responder-dropped`, `-released-dead` / `-asleep` / `-left` / `-engaged` / `-off`.
- **`sc xnpc <id|name>`** — adds "posture (round k4): ...", "hand: ..." and "investigate: RESPONDER - sent to zombieX (N)
  at x m" (or "not answering an intruder").

## Back-offs *(round k1)*

- With a gun, a member backs off (0-XNPCCore's `BackupKeepDistance`) only from an enemy within `BackupKeepDistanceMax`
  (2.5 m); farther out she shoots. At home the back-off's point is SC's, inside the base (`BackOffSteps` 10, 6, 3 m on 7
  directions); with none she shoots for `BackOffNoPointSeconds`.
- **`sc xnpc`** — the line "back-offs (round k1): ..." with the totals: back-offs bounded (kept inside the base),
  shortened (a shorter step than the longest), wider than 25 degrees, with no point (the shot took over), that gained
  nothing (the Fable review: still within 2.5 m, or the gap not 1 m larger, 1.5 s in or at the end - at home or away -
  the shot took over against every enemy for `StandOffShootSeconds`), the member-wide beats handed to the shot in all
  (the wide band's beats between steps included), points not reached and not applied. The same as counters in the hook list: `backoff-bounded`, `backoff-shortened`, `backoff-wide`,
  `backoff-no-point`, `backoff-no-gain`, `backoff-unreached` (a point the path could not reach - only after a back-off
  that ended on its own - set aside 10 s), `backoff-unapplied` (should stay 0: anything else means 0-XNPCCore changed its
  back-off). `x5-cornered-reload-melee`: reloading with the shot
  holding her target's beat, 0-XNPCCore's swap to melee was let through (she swings rather than stands idle) - and she
  stays on melee until she has had room for 1 s, not before the 5 s hand clock, or until her target is dead or gone
  (`x5-cornered-melee-end`; the user's "Stay on melee until room"; `sc team <name>`'s hand line: "CORNERED ON MELEE ...").
  Round k4 adds `x5-cornered-noshot-melee` (the same after 3 s cornered the whole time, the gun in hand and not one round
  fired). The Fable review of k3+k4 (F1): never at a cop or a zombie she cannot swing at (`x5-cornered-skipped`), and it
  also ends when 0-XNPCCore ends its bout itself (`x5-cornered-bout-ended`) or with no swing in 2.5 s
  (`x5-cornered-noswing-end`) - that zombie then counts as one she cannot swing at, and R2 rests 10 s whatever the target.
  On melee, "no room" is renewed by a probe about once a second (`x5-cornered-probe-none` / `x5-cornered-probe-room`: the
  same bounded pick); a target lost for a moment (SCore's 1 s lease) with a zombie within 3 m is held 1.5 s
  (`x5-cornered-lapse-held`, once per lapse).
- **`sc xnpc <id|name>`** — the line "back-off (round k1): at home - kept inside the base" (or "away from home -
  0-XNPCCore's own, unbounded"), and her last back-off: from whom, the step, the angle and the point (or "0-XNPCCore's
  own point (unbounded)" away from home), RUNNING / ended on its own / stopped, or NO POINT with why; the points set aside;
  how long the shot has the next decision against every enemy (a back-off that gained nothing, or a beat between two wide
  steps; `BackupRanged` and `ScKiteWide` only while she reloads), and the enemies with no point to back off to from. A
  member kiting hurt shows "(KITE's wide band: ScKiteWide within 8 m)" and her last run "(ScKiteWide)"; away from home with
  you "away from home, KITE hurt - within 20 m of you".
- A hurt member's KITE (round k5, `sc retreat`): SCResident's `ScKiteWide` runs this same back-off from any zombie she sees
  within `StandOffMin` (8 m), a run kept up to `StandOffMax`; `backoff-wide-shoot` counts the shooting between two steps
  (a step that ends with the zombie still inside 8 m).

## Medical restock and healing *(rounds md1, k2)*

- **`sc meds`** — the setting and its keys (`MedsResupply...`), round k2's healing line (`MedicSafeDistance`,
  `MedicMaxWait`, `Regen...`, and the health regenerated this session), the mix as this world resolved it, the
  stockpile's Meds with the reserve kept for tonight's injured and what is left to spare, today's restocks, the `meds-*`
  counters, and one line per loaded member: her heal items (first aid kits plus first aid bandages, window and bag),
  cloth bandages, her last restock and the next one allowed at home, DUE (or DUE - an EMERGENCY) or why not, her health
  and her regeneration (RUNNING, or held and why). Read-only.
- **`sc meds <id|name>`** — one member's every check: what she carries, the thresholds and whether an emergency
  restock applies now, the cooldown with the world times, whether her window or a trade is open, the top-up she would
  get, the stockpile and its reserve, the verdict at home and before a run, her health with any wait to use an item (an
  enemy after her within `MedicSafeDistance`), round k2b's back-off to heal (whether she may back off now, BACKING OFF TO
  HEAL to a point, HEALS NOW and why, CLEAR, her last one), and her regeneration with the health it has given her.
  Read-only.
- **`sc meds <id|name> give`** *(a test shortcut)* — restocks her now for 1 Meds, ignoring the cooldown and the
  thresholds (and `MedsResupply`); the stockpile, its reserve, her open window and her pack still apply. It starts her
  cooldown like any restock.
- The counters (`sc meds`, also in `sc xnpc`): `meds-restock` (at home), `meds-restock-run`, `meds-restock-console`,
  `meds-refused-empty`, `meds-refused-reserve`, `meds-refused-full`, `meds-refused-nothing` (she already had the whole
  mix), `meds-refused-mix` (no usable item in `MedsResupplyMix`), `meds-held-window`, `meds-held-use` (sent on a run in the
  middle of a bandage), `meds-cooldown`, `meds-place-failed` (nothing went into a pack that had room). At home each
  outcome is counted once per episode, when it changes, not at every 5 s check. `sc xnpc <name>`'s `medic:` line shows
  her last and next restock (`restock (md1): ...`) and round k2's state (`k2: no wait` or `WAITING ...`, `regen ...`).
- Round k2's counters: `meds-restock-emergency` (a restock at home that ignored the cooldown: no heal item, nothing
  still healing her, under `MedsResupplyEmergencyBelow`), `meds-emergency-cooldown` (such an emergency waited for
  `MedsResupplyEmergencyCooldownHours`; once per episode), `meds-use-held-reach` (a member put off a medical use because an enemy after her was
  within `MedicSafeDistance`; once per wait), `meds-use-desperate` (she used it anyway after `MedicMaxWait` under 25%:
  `HealBackOff` false, or a stand-in),
  `meds-regen-started` (a regeneration began), `meds-regen-capped` (one stopped at `RegenCapShare`).
- Round k2b's counters (`sc meds`, also in `sc xnpc`): `heal-backoff` (she began backing off to heal; once per wait),
  `heal-backoff-clear` (she got clear; then the item), `heal-backoff-unreached` (a point she could not reach, set aside
  10 s), `heal-now-cornered` (no room to back off: at once), `heal-now-gained` (the enemy kept up with her - the gap not
  1 m larger in 2 s: at once), `heal-now-timeout` (held `MedicMaxWait` without getting clear: anyway; its line says
  whether a back-off ran at all), `heal-now-shelter` (in her shelter room: at once), `heal-now-post` (on watch or told to
  stay: at once); and in `sc xnpc` only, `x5-heal-backoff-no-swap` (a weapon swap held while she backs off). `sc xnpc` also
  prints the back-off totals.
- Round hr1 (at home): **`sc saferoom [id|name]`** — with no name the rule and the totals (tests, enclosed, safe, why not, block
  reads); with one, her verdict now (a fresh test: SAFE, ENCLOSED BUT NOT SAFE or NOT ENCLOSED, the cell count, the doors shut
  and open, the reason). `sc meds` adds the room walks, flight walks, rolls, safe-room heals, waits with no room and gap-rule
  holds. Counters: `heal-now-saferoom`, `heal-room-walk`, `heal-flight-walk`, `heal-roll`, `heal-room-safe`,
  `heal-room-not-safe`, `heal-walk-no-path`, `heal-walk-passes-enemy`, `heal-no-room-home`, `heal-gap-fights-instead`,
  `heal-gap-held`, `saferoom-*`; the last stand's `stand-start`, `stand-end`, `stand-swap-*`, `x5-stand-*`,
  `backoff-stand-no-point`; `downed-redown-cleared`. `sc team <name>` shows LAST STAND with its weapon class.

## Retreat *(rounds rt1, k5)*

- **`sc retreat`** — the setting and its keys (`RetreatHome`, `Retreat...`, `Shelter...`, `StandOff...`), how many members
  are retreating now (sheltering, kiting hurt) and this session's totals, the `retreat-*` counters and the weapon counters
  (`x5-retreat-*`), the shelter cache in one line (candidates, how many are roofed rooms, the last scan's seeds, milliseconds
  and frames, the next scan), and one line per loaded member: SHELTER or KITE with why, the threat, the clear clock, and for
  a shelter FIGHTING BACK, the spot and the fallback and how long nothing has been after her; for KITE the wide band; or
  "none" with why she may not retreat (and, after a restock or long exit, how long only an enemy after her shelters her
  again). Read-only.
- **`sc retreat <id|name>`** — one member in full: whether she may retreat here (at home, away with you, or why not), her
  health, heal items and whether she is hurt with nothing to heal with, Cowardly and hanging back, her pair's gun; the
  state (mode, region, why, age), the last threat scan (the threat, armed enemies, the clear clock), the shelter spot (its
  source, kind, walls, roof, distance), the spots she could not reach and the doors handed to ScDoors, or KITE's wide band
  with her last back-off (and away from home the "no point" verdicts in a row); the exits (round k5): whether an enemy is
  after her or for how long none has been, her heal items, where her restock from the stockpile stands, and the
  `RetreatMaxSeconds` rule with what holds it right now (armed enemies, or the threat under `ShelterMinThreatDist`); the gates as the AI reads them right now (`ScRetreating`, KITE's wide band, `ScNotRetreatHome`
  hurt / coward, `ScNotRetreating`, `ScNotHurtNoMeds`); and at home the spot she would pick now. A read: nothing is
  written.
- **`sc retreat shelters [n]`** — the shelter cache's best n candidates (20 by default): position, roofed or not, walls of
  8, what seeded it (a bed, a work station, a post, the claim block, a random zone floor), meters from you, and NOT
  STANDABLE NOW when a block changed since the scan, and "beside a door (taken last)" for one within 2.5 m of a door. **`sc retreat shelters rescan`** starts a new scan on the next frame.
- The counters: `retreat-shelter`, `retreat-kite` (`retreat-kite-away`: away from home with you), `retreat-to-shelter` /
  `retreat-to-kite` (the mode changed mid-retreat), `retreat-arrived`, `retreat-fightback`, `retreat-no-shelter` (a
  fallback, once per retreat), `retreat-fallback-upgraded`, `retreat-spot-unreachable`, `retreat-door-tracked`,
  `retreat-cornered-away`, and `retreat-ended-<why>`: `healed`, `hangs-back`, `threat-gone`, `restocked` (round k5: she can
  heal again and nothing has been after her for 5 s), `long` (round k5: `RetreatMaxSeconds`, nothing after her for 5 s, no
  armed enemy about and the threat gone or at least `ShelterMinThreatDist` off),
  `ineligible`, `no-gun-away`, `cornered-away` (no point to step back to near you twice in a row away from home: she flees as
  before for 15 s), `off`. Round k5 retired `retreat-standoff*`, `retreat-backoff*` and `retreat-cornered` with rt1's
  stand-off walk. Weapons: KITE hurt is the KITE posture - `x5-kite-keep-gun` (her gun kept up close) and
  `posture-swap-to-gun` (her gun drawn).
  `sc xnpc <name>` has a one-line
  `retreat:` summary.

## Bond, weapon perks and the party cap *(rounds U4, U5, U6 - 0-XNPCCore 3.4.06)*

- **`sc bond`** — the Bond settings, the counters (`bond-<event>`, `bond-member-gone`, `bond-off-<event>`,
  `bond-kill-capped`: a kill on her past `BondKillPerDay`, `bond-perhire-cleared`) and the hooks' (`apply-skipped-<signal>`: 0-XNPCCore's own relationship writes skipped for
  SC's people; `revived`, `downed`; `progress-mirrored`: its Progress line read from SC; `global-hire-died-skipped`;
  `gift-week-refused`, `gift-coins-refused`; `standing-shown-sc`), the followers' drink top-ups, then every member's
  Bond, mood and the Progress page's "Trust / Feels" words.
- **`sc bond <id|name>`** — one member in full: Bond and what it adds to her mood, her mood, whether she threatens to
  leave, the kills on her that gave Bond today (of `BondKillPerDay`), the Progress words with the numbers behind them,
  events still waiting, this session's Bond lines (newest
  first: a gift's points, a revive and by whom, a blood moon with you or not, a down, a kill on her, a capped change),
  0-XNPCCore's gift points today (its daily cap of 6), its own per-hire numbers on her (none: SC skips its writes and
  clears old ones within 10 s), and your global 0-XNPCCore trust and affinity (members never move them). Read-only.
- **`sc bond <id|name> add <n>`** / **`set <n>`** — change her Bond (queued like a real event: written within a second,
  capped at +-`BondCap`). A test shortcut.
- **`sc bond <id|name> event <gift [points] | revive | bloodmoon | down | kill>`** — queue the Bond a real event would
  give (a gift: 3 points unless given). A test shortcut.
- **`sc bond decay`** — one day's fade now (every member's Bond `BondDecayPerDay` toward 0).
- **`vc standing`** (Voice Control's own command) on a member - the one you look at, else your nearest follower - prints
  the same lines as `sc bond <name>`, tagged `[VC-REL]`, instead of 0-XNPCCore's numbers. Anyone else keeps its own.
- **`sc perks [id|name] [apply]`** — weapon perks from the stars (round U5): the switch, 0-XNPCCore's PerkList and rank
  cap, then per member her Shooting and Fighting stars, the ranged and melee rank they give, and the class perks raised
  on her body. `apply` forces a fresh raise for that member (it only ever raises).
- **`sc party`** — the party cap (round U6): SC's followers against `MaxFollowers`, and 0-XNPCCore's party (everyone
  following you, paid hires too) against its `PartyMaxMembers`, with the refusals this session. Read-only.
- **`sc vehicle [id|name]`** *(round VB1)* - each member following someone (or the named member): her leader and the
  vehicle with who sits where, whether she is seated or hidden (onMission, scale 0, enabled, model visible, renderers on;
  the Cloth active on her), 0-XNPCCore's boarding gates as they stand now (TryBoard's first that fails, with its values,
  and what its ride tick does with her), this ride's counts and her last `vehicle: ` log line. Read-only; the `vb1-*`
  counters are in `sc xnpc`.

## Traits and life skills *(round m1t)*

- **`sc traits`** — the trait table: each trait's keys and roll chance, what it does ("(coming later)" when it waits for a
  later feature), the excluded pairs, the counters (healed with no Meds, party-medic roles taken back, light sleepers
  woken), then every member's traits.
- **`sc traits sim [n]`** — `n` trait rolls (1000 if left out) as a new recruit gets them: each trait's share, and how many
  excluded pairs came together (always 0).
- **`sc traits <id|name>`** — her traits, their keys and what each does now (her night-watch mood, haul, aim error...).
- **`sc traits <id|name> set <trait> [trait ...] [force]`** · **`add <trait> [force]`** · **`remove <trait>`** — change a
  member's traits (a test shortcut: survivors recruited before keep the old roll). An excluded pair, or Squeamish on a
  Medicine member, is refused without `force`. Up to 5; the card shows 3. Round H1: a hidden trait given here starts
  concealed; `remove` forgets it was revealed. The table and the lists mark hidden traits `[hidden]`, `(hidden)` and
  `(revealed)`, and `sim` also runs the hidden pass (its share, and "a hidden trait in the ordinary roll: 0").
- **`sc traits hidden`** *(round H1)* — the hidden-trait settings and counters, then every member with a hidden trait:
  concealed or revealed, thefts and the items taken, the last drink day, the mood terms, join day and Bond against the
  reveals.
- **`sc traits <id|name> reveal [trait]`** · **`conceal <trait>`** · **`steal`** · **`drink`** *(round H1)* · **`outburst`**
  *(round H2)* — reveal one (or every) concealed trait of hers with the toast and the ledger line; hide a revealed one
  again; a theft now (no chance roll, wherever she is); a drink now (1 Luxury, or a withdrawal day that reveals an
  Alcoholic); an outburst now (no chance roll, any mood: at another resident at home, both -5 mood for 2 days, and the
  reveal of an Anger Issues).
- **`sc spec`** — the thirteen life skills: roll weight and chance, role, icon, what it does, then the life-skill keys
  and counters (Construction tiers raised and XP from repairs, bundles, barters, scoutings and rounds of drinks helped).
- **`sc spec sim [n]`** — `n` new T1 survivors rolled: each life skill's share, and how many squeamish ones got Medicine
  (always 0).
- **`sc spec <id|name>`** — her life skill, stars, XP and what it does now (her repair tier, the bundle share, the barter
  terms, the scouting count, the drinks bonus).
- **`sc spec <id|name> set <Specialty> [stars] [force]`** — give a member a life skill (and stars). Medicine on a squeamish
  member needs `force`, and she still won't act as a medic.

## Work, runs and mining

- `sc run <id|name> <res|mine|clay>` · `sc run <id|name> <recall|home|skip|offline>` · `sc runners`
- `sc run <id|name> clear [a|b|stop]` · `sc run <id|name> why` *(round RC1)* — start or stop a loaded runner's site clear
  now (A: a full clear, B: loot only), and every rule that decides whether she clears
- `sc run <id|name> hurt [share]` *(round r2, a test shortcut)* — a runner's health down to that share of her max
  (default 0.3); with nothing to heal with she gives the job up and heads home about 2 s later. `sc runners` shows her
  health, whether she has a way to heal, and a walk held or routed round a threat she would run from
- `sc distress <id|name>` · `sc craft [table | station [radius] | <id|name> [spec <Specialty> | end]]`
- `sc facility [list | tab]` · `sc facility level <x y z> <1-5>` · `sc drinks [on|off]`
- `sc facility pieces` · `sc facility setlevel lounge <1-3>` · `sc facility latrine dirty|clean|pits <n>` *(round FA1)* — every
  seat, powered TV and porta potty the scan recorded; the lounge's bought level, free (its room still caps it); the latrines
  dirty now (any day, day 1 too), clean from today, or the pits dug. `sc facility` ends with the lounge's and the latrines'
  lines, and how many TVs Lights out holds lit; `setlevel` gives no seats
- `sc facility setlevel kitchen <1-3>` *(round KS1)* - the kitchen's bought level, free (its stoves and fridge still cap it,
  no kit given). `sc facility` has a kitchen line (level, speed, working stoves, the hooks' counts) and `pieces` lists the
  stoves and fridges; `sc feast` counts the working stoves, and `sc craft` ends with the kitchen hooks
- `sc recreation [<game|pool|cards> <on|off>]` *(round LG1)* - what recreation sees (consoles, those beside a lit TV, pool
  tables, boxes of games), its morale and each activity's state; `on` starts one free (the winner too) and marks today,
  `off` ends it and allows another today. `sc facility pieces` lists the `console` and `pool` pieces
- `sc facility infirmary [treat [reset] | dryout <id|name> [days]]` · `sc facility setlevel infirmary <1-3>` · `sc sick
  [<id|name> [days] | roll]` *(round FA2a)* - the infirmary's care, the sick, injured and drying out, and what the level worked
  toward needs; `treat` runs Treat everyone (`reset`: again today); `dryout` starts or stops her Dry out, with days sets the
  days done (-1 stops, `DryOutDays` finishes it). `sc sick` shows the latrines missing and the chance; with a member it makes
  her sick (or well), with days sets them (0: well); `roll` rolls the morning's sickness now (one already sick keeps her days). `setlevel infirmary` gives no kit
- `sc facility infirmary patients` · `sc facility infirmary rounds [now]` *(round FA2b)* - whether patients lie down now (or
  why not), the posture's binding, the beds paused for no free floor beside them, and each sick or injured member lying,
  walking to her bed (STALE when no pass kept her for 5 s) or why not; the round now or the next one's time (`now`: one is
  due at once)
- `sc facility area <lounge|kitchen|infirmary|gym|range> [show|reset]` *(round BX1)* - the facility's area (set by hand or
  the default square), its edit counter, the level it allows and the pieces inside and outside it; `reset` deletes the area
  set by hand (the default comes back, and an editor open on it is refused)
- `sc facility train [stop [<member>]]` *(round AS1)* - the Gym's and the Range's assignments: the counts, whether Assign
  can be used now and why not, and each member training (her piece or target, time or rounds left, XP so far, PAUSED);
  `stop` ends every session, or hers, as Assign does (paid for what was done, unused rounds back)
- `sc route [<id|name> [x y z]]` *(round PF1)* - a resident's routes to her training spot (or the block x y z): her own
  route there and back from it (the first step over the 1.51 m climb limit, the first step she has no link for), the game's
  own route without the NPC framework's rules, and her base's remembered gaps; alone: this session's counts of short routes
  dropped, waits, placements and give-ups

## Home, defense and the watch

- `sc home [set]` · `sc scan` · `sc noise [add <n> | clear]` · `sc attention <0-100>`
- `sc attack [now] [size]` · `sc attack status|end` · `sc attack settle [held|damaged|overrun]`
- `sc defence [horde]` · `sc siege [held|damaged|overrun]`
- `sc watch [list]` · `sc watch assign <post> <member>` · `sc watch relieve|end <post|member>`
- `sc watch rest <member> [clear]` · `sc watch place <post|member>` · `sc watch scan` · `sc watch fatigue`
- `sc lightsout [on|off]` *(round m1f)* — Lights out: its state, every generator in the home zone and whether it switched
  it off; `on` orders it at any hour, `off` ends it (Lights on). `sc facility tab` prints the Facilities tab as text
- `sc tower [info]` · `sc tower check|stamp [rot]` · `sc tower repaint [radius]`

## Outposts

`sc outpost list | add [row] | remove <id> | yield | pending <id> <n> | reclassify <id> | state <id> <state> |
post <id> <member> | recall <member> | upgrade <id> | level <id> <1-3> | mode <id> <normal|quiet|push> |
security <id> | attack <id> [raid] | demand <id> | pay <id> | refuse <id> | repair <id>`

## Enclaves

`sc enclave list | info <id> | people <id> | spawn <id> | despawn <id> | standing <id> <points> | hostile <id> |
kill <id> [<person id>|all] | trade <id> | release <id>`

Requests, sieges and diplomacy:
`sc enclave requests | request <id> [offer … | accept | complete [points] | fail | lapse | clear | fate <alive|dead>] |
siege <id> [now [force] | win | lose | clear] | refill [now] | gift <id> [give <res> [size] [force]] |
barter <id> [<give> [get]] | call <id> [fighter|drop [force] [now] | cancel] | raid <id> [<outpost id> [demand|now]] |
move <id> [sim|now] | join <id> [sim|now [force]] | arrivals [now] | reveal|hide <id|all> | sim [late] |
names [n] [hostile] | reseed confirm`

## Random events (round EV1)

- `sc event` · `sc event list` · `sc event check` · `sc event reload`
- `sc event start <name> [here] [roll=value ...]` · `sc event story <name>` · `sc event stop`
- `sc event due` · `sc event reset [name]`

`sc event start stranger_in_trouble here truth=fake story=hungry` puts one of the bait strangers a few steps from you. The rolls of
that event: `story` hurt, hungry, empty_gun; `truth` real, fake; `thanks` gift, tip, join.

## Bands and infestations

- `sc band list | info <id> | spawn [drifters|raiders] [trouble] | here <id> | advance <id> [hours] | kill <id> [<person id>|all] | clear <id|all> | trust <id> | roll`
- `sc infest list | info <id> | add [<x> <z>] | clear <id|all> | spread <id> | roll | reveal|hide <id|all>`

## Radio and scouting

- `sc radio` · `sc radio give <member>` · `sc radio talk <member> <moment>` · `sc radio attacked <member> [force]`
- `sc radio horde <gather|spotted|clear|call|arrived|held|damaged|overrun> [side] [member] [force]`
- `sc radio enc <offer|siege|hurry|fighter|drop|fail|hello|demand|paid|refused|move|movelost|movenest|join|joinfollow|thanks|bandjoin> [id] [force]`
- `sc scout <res>` · `sc barter <give> <get>`

## Voice

`sc voice play <line> [id|name] | stop | rescan | gate | sayline [line] [seconds] | context [id|name] |
who [id|name] | greet [id|name] | chatter [id|name] | taunt <event> [id|name] | barks | line <words> |
morale [uneasy|breaking|drop|threat] [id|name] | hello [<pool> [id|name] | back [on|off]] | opener [id|name] |
activity [<gym|range|latrine> <phase> [id|name]]`

## POIs and sleepers

- `sc poi [near <r> | classify <prefab> | census]`
- `sc sleepers [status | scan | repair]`

## Raiders

- `sc raiders [r]` · `sc weapons` · `sc spawn hostile …` (see above)

## Magazines on the draw *(round lr1)*

- **`sc xnpc <id|name>`** — the line "put away (round lr1): magIGPSCARHDrum 60 for the IZYgunT4BattleRifleSCARH (bag)":
  the magazine Locked & Loaded gave back when that gun was put away, marked to go back in, seated, when the gun comes out
  again ("none" when nothing waits). `sc arms <id|name> melee|ranged` swaps her by hand.
- **`sc xnpc`** — the line "magazines put away and seated again on the draw (round lr1): on - ..." with the counters
  `mag-putaway-marked` (a magazine given back on a swap was marked), `mag-putaway-empty` (it was empty: nothing to put
  back, the draw reloads), `mag-putaway-untracked` (in neither her bag nor her toolbelt), `mag-reseat-on-draw` (put back
  in, no reload), `mag-reseat-missing` (gone from her stores by the draw), `mag-reseat-skip-loaded` (the gun came out
  loaded already), `mag-reseat-skip-table` (0-XNPCCore still banks rounds for that gun), `mag-reseat-skip-saved` (the
  gun saved with her body goes back in instead), `mag-reseat-empty` (emptied since), `mag-reseat-not-its-gun`,
  `mag-reseat-not-taken` (the magazine's slot could not be emptied: it stays, the gun reloads), `mag-reseat-failed` (the
  seat threw: the gun is emptied, the magazine goes back to her bag unless it never left, and the seat is off until the next
  game) and `mag-reseat-off` (a Locked & Loaded call of the seat threw: only the seat is off, X18 and the rest stay on).
  Round U1: `mag-reseat-skip-ammo` (the magazine holds another ammo type than the one chosen for the gun, and she has rounds
  of the chosen one: the draw reloads with it).
  Round LL1: with Locked & Loaded 1.10 or later the line says `on (rounds by name)`, and `mag-reseat-not-its-ammo` counts a
  magazine whose round the gun does not take (it stays in her bag and the draw reloads).

## Magazines against the tier, and the trim *(round m1p)*

- **`sc mags`** — every member whose body is loaded: her Locked & Loaded magazines for her gun (K, the one in the gun
  included, as `sc xnpc <name>` counts them) against her tier's count (N: Locked & Loaded's `<npcs>` table, T1 2, T2 3,
  T3 4 by default), and "K - N over" for anyone inflated before round n07's duplication fix.
- **`sc mags <id|name>`** — her magazines one per line (in the gun, bag slot, toolbelt slot; rounds; "marked to go back in
  on the draw" for round lr1's), each marked `keep` or `TRIM`. Kept: the one in the gun, the marked one, then the fullest.
- **`sc mags <id|name> trim`** — the same list and what a trim would destroy (magazines and rounds). Changes nothing.
- **`sc mags <id|name> trim confirm`** — removes the TRIM ones from her bag and toolbelt (destroyed with their rounds:
  they are the duplicates; magazines you handed her count the same, so read the list first), writes her record again and
  saves. Refused while her inventory is open, when her body is not loaded, and whenever SC's count and Locked & Loaded's
  differ. The log gets one `mags trim (round m1p): ...` line.

## Equipment window, ammo type and the work kit *(round U1, 0-XNPCCore 3.4.06)*

- **`sc xnpc`** — counters `equip-window-to-panel` (0-XNPCCore's equipment window opened as SC's member inventory panel:
  the Character... row (Equipment... before 0-XNPCCore 3.5.00) or the hold-E ring's Equipment), `admin-remove-refused` (the debug Admin page's
  Remove refused for one of SC's people), `equip-window-refused-away` (the equipment window asked for a runner on the road
  or a stand-in), `ammo-choice` (an ammo type picked in the panel), `ammo-choice-voice` (Voice Control's own ammo pick on a
  member, taken as her choice), `ammo-choice-again-try` (a switch back to the chosen type once she could load it again -
  with Locked & Loaded, a magazine of it; the next try waits 60 s), `ammo-choice-again` (a later check found the switch
  held) and `mag-reseat-skip-ammo` (above). `ring-entry-hidden-calls`
  (was `ring-pickup-entry-hidden-calls`) counts the hold-E ring updates that hid "Pick me up" or, on a member whose
  Equipment opens the panel, "Inventory".
- **`sc xnpc <id|name>`** — the resupply line ends with "ammo type chosen (round U1): ammo9mmBulletHP in the gunPistol" (or
  "-" for none). The record keeps it as `ammopick=`.
- The work kit's tools and the pair weapons SC rolled for a member keep one quality each per member (1-6, the same every
  session); a weapon or tool she was handed keeps its own. `sc loadout` and the panel show it.

## Needs, driving and the 3.5 fight rules *(round N35, 0-XNPCCore 3.5.00)*

- **`sc xnpc`** — the line "needs (round N35, ScNpcNeeds): needs: restock skipped N frames, neglect checks skipped N;
  driving (round N35, ScDrivers): Driver role refused N, taken off N, stations deferred at the wheel N (passes), order
  repairs kept off while driving N" (and "(MemberDrivers off)"). Counters: `n35-score-needs-refused` (SCore asked whether
  one of SC's people has needs: no), `n35-neglect-quit-refused` (Voice Control's quit over neglect refused),
  `n35-neglect-marks-stripped` (Voice Control's neglect or contract marks taken off a member), `n35-driver-role-refused`,
  `n35-character-sheet-opened` (the panel's Character button), `n35-character-sheet-pick-refused` (a gear pick on
  the sheet refused for a member: view-only),
  `x28-bandit-aim-roll-skipped`, `x29-flat-resist-skipped`, `x29-armor-resist-cleared`,
  `x30-two-on-one-roll-held`,
  `x30-footwork-held-frames=N`, `x31-revive-hide-held-at-post`, `x31-revive-hide-held-in-base` and
  `x31-revive-hide-late-path-cleared`.
- **`sc bond`** — the hooks' counters add `gift-food-refused` (food or drink given to a member or a stand-in,
  `MemberRefuseFood`).
- **`sc craft`** — the jobs counters end with `jobs-row-opened=N` (the talk's Jobs... row opened her Jobs page).
- The log names the hold-E ring entry the Jobs... row opens, once, at its first use: "Voice Control's hold-E ring (round
  N35, the Jobs... row): ... the row opens <command id>".

## Resident driving: the drive test and lent vehicles *(round RD1, 0-XNPCCore 3.5.00)*

- **`sc drivetest <id|name> [meters]`** [HOST] - a resident of yours (at home, loaded, not on a shift, in a talk, on watch
  or down, and not already seated) takes the wheel of a car or truck within 30 m of her (a vehicle lent to this
  community first, else the nearest that qualifies: 4+ wheels, alive, driver's seat free) and drives it the given meters
  (200 unless given; 20 to 1000) along its nose, with nobody aboard, through 0-XNPCCore 3.5.00's own `DriveTo`. The
  console says which vehicle it picked and why, and notes an empty tank or low health (0-XNPCCore refuels or repairs first
  only with gas cans or repair kits in her bag). The log's `[drivetest]` lines then follow her: STARTED or REFUSED (with
  0-XNPCCore's own words and key), the trip state as it changes, a pre-trip service, ARRIVED (the vehicle's arrival count
  went up), her getting out (by herself, or a FAULT with no arrival), RISK 7 (arrived but still seated after 0-XNPCCore's
  hold: SC puts her out), the vehicle or her body gone, a timeout after 10 minutes, and a progress line every 10 s. Each
  line carries her position and distance to the goal, the nearest player and how far, her seat, the trip, the arrival
  count, whether her model is visible and her avatar enabled (the 90 m question), her AI action and task, and the
  vehicle's speed, fuel and health. At the end an `OVER` line sums it up, and her Driver role comes off.
- **`sc drivetest`** [READ] - whether the 0-XNPCCore members the test uses are bound, the roles given and swept this
  session, the tests, arrivals and faults, the running test's line, and its last lines.
- **`sc drivetest stop`** [HOST] - ends the running test: the trip stopped, she is put out of the vehicle and her Driver
  role comes off.
- The log: "... is a Driver for sc drivetest (round RD1)" and "... is no longer a Driver (...) - round N35" bracket every
  test; "... is no longer a Driver (left over from an earlier session ... (round RD1 load sweep)) - round N35" when a
  resident loads with a role an earlier session left on her (a quit mid-test). "round RD1: every 0-XNPCCore drive member
  bound (...)" at the first use; a missing one is an error naming it.
- **Lent vehicles** - no command: "<player> lent <vehicle class> (entity N) to community C - round RD1" and "<player>
  stopped lending ..." in the server's log. The Outposts tab's Lent cars row shows them.

## Resident driving: supply runs in lent vehicles *(round RD2, 0-XNPCCore 3.5.00)*

- **`sc runners`** [READ] - a runner with a car adds `car <phase> (<guid start>)`: the phase (`ToCar` walking to it,
  `Driving`, `Parked` by the site, `Out` with the runner off the world, `Placing` being put back beside them, `None` on its
  way home), the vehicle's name, block position, fuel and health while it is in the world, `SC holds it (N chars, F fuel
  prepaid)` while it is off the world with them, `placed, waiting for a vehicle save` / `the vehicle save is running`, its
  home spot and the runner's pace on paper. After the runners: `run cars (round RD2): on|OFF (ResidentDrivers), up to
  1500 m, 6 m/s on paper, haul x2, <0-XNPCCore bind>; this session: offered, fuel refusals, drives, arrivals, faults,
  wrecks, checkouts, placed, saved, deduped, adopted`, then the latest 12 `[rd2]` lines with their times.
- **`sc run <id|name> offline`** - takes a runner off the world as the range check would; with a car, its checkout
  (the `CHECKOUT` line) comes with it.
- **`sc drivetest`** - the start reply and the `OVER` line add that the vehicle stays at the goal and the resident walks
  home (their chunk may unload with them in it if you leave; they are not counted missing for up to two in-game days;
  their body waits there until that area loads again).
- The log's `[rd2]` lines follow every car step: `takes <vehicle> ... - walking to it`, `topped up ... from the
  stockpile: N Fuel`, `drives <vehicle> N m to <site|home>`, `ARRIVED: ArrivalCount a -> b`, `got out by herself` /
  `still seated ... - put out`, `is parked by <site>`, `heads back to <vehicle>`, `is back near home`, `CHECKOUT (<why>)`,
  `PLACED ... into VehicleManager's list`, `a vehicle save holds the car - SC's copy goes`, `fuel settled on ...`,
  `ADOPTED the unloaded car`, `DEDUPE ...`, `FAULT: <why> ... stays at x,y,z; she walks`, `WRECK: ...`, `told the owner
  <name> (<key>)` / `the owner is not online`, and `no car for this run - <why> - she walks` when lent cars are near but
  none fits. A send's own line says `set off to drive <vehicle> to <site>` instead of `set off on foot for`.
  Round RD2b adds: `back in the world already driving <vehicle> (N m from the nearest player, ...)` when a runner
  caught up with mid-drive comes back at the wheel, or `comes back on foot, not driving: <why>` when they can't;
  `her re-create did not follow the car put ahead of it in N s - the car goes back onto paper with her`;
  `gets in from N m (...)`; `no closer to <vehicle> for N s (...)` when a runner walking to the car makes no
  progress; and the `CHECKOUT` line says `she was at the wheel until the capture put her out` or
  `she was OUT of the seat for N s`.
  Round RD3 (no car goes home mid-run for want of room) adds: a failed spot search's tally, `no spot for the car within
  30 m of x, z (N spots, slope a, blocked b, roofed c, water d, no ground e, no chunk f, vehicle near g, player near h,
  no colliders i, budget j, K columns read)` (only the reasons that refused a spot; `33-60 m from x, z` for the wider
  search); a found spot in the `PLACED` line, `(... , N m from her, D degrees right|left of ahead, spot K tried)`;
  `HOLD: her re-create waits, <tally> - she stays on paper and drives on ...`, then `HOLD over after N s (K searches): a
  spot for the car ... - she comes back driving` or `HOLD released after N s (K searches): a player within 24 m of her for
  N s and still <tally> - she comes back on foot ...` (or `HOLD ends - comes back on foot, not driving: <why>`);
  `NO SPOT for the car near her re-create at x, z: <tally>; <tally> - it stays on paper with her while she walks on ...`,
  then every 30 s at most `her car stays on paper with her: <tally> - looked for again in N s, or once she has walked
  10 m (K searches in a row found none)`, and `PLACED ... (near her again after it waited on paper, ...)` once a spot is
  found. The review's follow-up adds: the tally's `in view` (a spot a player sees, skipped for up to 20 s; after that
  the `PLACED` line says `a player may see it (the view rule given up ...)`) and `way not clear` (33-60 m: a steep step or
  water on the straight line; such a spot is taken only when none has a clear way, `..., its way not clear (...)`);
  `the car waits on paper with her: the colliders around her re-create at x, z are not in yet - put near her once they
  are`, and `her car waits on paper with her: the colliders around her at x, z are not in yet` (a server); `comes back on
  foot, not driving: the colliders around her spot are not in yet (...)`; `HOLD released ...: a player within 50 m of her
  for N s ...` (the second release); a car put out beside her that is not made in 30 s goes back onto paper with her,
  most often (VehicleManager's list still holds it) as `ADOPTED the unloaded car (the car put out beside her was not made
  in 30 s, N m from her) onto paper with her - its fuel settles when it is back in the world`; less likely `the car put
  back beside her had not appeared - taken back onto paper with her` then `the car put out beside her was not made in 30
  s (its spot's colliders not in?) - on paper with her again, ...` (SC's copy taken back out of the list), or `the car
  put back beside her is in no vehicle list and never appeared (the car put out beside her was not made in 30 s) - SC
  keeps its copy, onto paper with her` (round RD3b: these were listed the other way round);
  `an error (<type>) with her car <phase> - SC keeps its copy and the link, tried again later`; and `could not reach the
  car in 120 s (N m off, SC put it there for her)`, after which the owner is told.

## Voice capture and the public 0-XNPCCore 3.5.00 *(round N35p)*

- The log's `voice capture:` lines name each line Voice Control speaks for one of SC's people that has no recording in
  SC's voices, once per distinct words per game session (at most 400): `ack` or `speech`, the exact words, then
  `| id <line id>` (0-XNPCCore's say-line id), `| as <what SC took it for>` (`ack ack.<family>`, `wheel label ...`),
  `| subtitle "<its subtitle>"` when that differs, why (`SC has no line with this id or these words`, or `SC's <family>
  has no recording in this voice yet`), and who said it. A play session with `ScBarks` on collects Voice Control's exact
  words for the lines SC has not recorded.
- The `[rd2]` line `0-XNPCCore's "no gas cans or repair kits" line silenced - a run's tank holds the trip's fuel (round
  N35p)` when a runner on a supply run would have said it (`sc runners` lists it among the latest lines).
- "round RD1: every 0-XNPCCore drive member bound (..., SdcsDriveRunner.KindOf)" at the first use: the vehicle kind
  comes from 0-XNPCCore's own check now.

## Raider voices and taunts *(round RV1)*

- **`sc voice`** and **`sc voice rescan`** list the raider voices (`Resources/RaiderVoices`, one for each race and sex)
  apart from the survivors': `raider voices: female_Asian_Sneer (112 lines), ...`; the log says the same the first time a
  raider voice is needed in a world (`voice: raider voices: ...`). `scl voice` does the same in your own game.
- **`sc voice who [id|name]`** on a raider names its `raider voice:` and the other raider voices of its sex (or `no raider
  voice of their sex in Resources/RaiderVoices - silent`), and lists all fifteen taunt moments.
- **`sc voice taunt <event> [id|name]`** takes the new moments `flank`, `cover`, `stagger`, `reload`, `allydown`, `hurt`
  and `truce` besides `spot`, `search`, `lost`, `hit`, `killed`, `idle`, `dying` and `retreat`; **`sc voice barks`**
  counts them too.
- The log's `config: voices ...` line shows the new settings: `flank 0.6, cover 0.4, reload 0.5, hurt below 0.3`.

## Resident arrows and the runners' arrows for clients *(round FV1)*

- **`sc xnpc`** has a line after the hire arrows: `resident arrows (round FV1): Both (sc_resident), shown now N, placed
  N, removed N, class changes N` (`Map (sc_resident_map)`, or `Off` with no class). With the class missing from the
  game's nav classes it says `(sc_resident: missing from Config/nav_objects.xml, none shown)`. `sc` runs on the server,
  so these are the host's own arrows (single player, a listen host); a dedicated server draws none and shows 0.
- A client's own arrows show in its own log, once a world each: `resident arrows (round FV1): the first one here - <name>
  (<id>), sc_resident, from this client's copy of the registry` and `hire arrows (round FV1): the first runner arrow here
  - <name> (<id>), from this client's copy of the registry` (`from the registry` on the host or in single player).
- The log's config line has `residentArrows=Both|Map|Off`; a wrong value warns `config: ResidentMapArrows '<value>' is not
  Both, Map or Off - Both kept`. A missing nav class warns once a world: `resident arrows (round FV1): the nav class
  sc_resident is not loaded (an older Config/nav_objects.xml?) - no resident arrows`; for `sc_resident_map` it ends `- no
  map-only arrows (with Map none at all, with Both none for a downed resident)`.
- The review's follow-up: a downed resident's arrow turns into the map-only class and back when she is up (each swap
  counts in `class changes`); with `Both` and `sc_resident_map` missing, the line adds `(sc_resident_map missing: no map
  arrow for a downed resident)` (and the warning names `sc_resident_map` the first time one is downed). `placed` also
  counts members of other classes (a hired character-pack companion who joined), placed by the once-a-second walk over
  the community's residents. `ResidentMapArrows` takes `true` (Both) and `false` (Off) too.

## The home visit *(round FV2)*

- **`sc members`** ends each prospect's line with `| visit <stage> tier N [desperate] [held] [until day D]` and adds a
  last line, `home visits (round FV2): escorts now N, looking N, leaving N; this session: started N, seen N, yes N, no N,
  left N, escorts ended N, leftovers cleaned N, old prospects converted N`. `sc morale <n>` sets the morale a verdict
  reads (it is read once, at the question).
- The config line: `config: home visit FV2 bars T1 50 / skilled 80, desperate 70%/15%/10%, look 20 s, refused 2 d,
  guests 3, leash 150 m for 60 s`; a bad `DesperateChance` part warns `config DesperateChance: cannot parse '<part>'
  (tier:chance, tier 1 to 3)`.
- The log, in order of a visit:
  - first talk: `<name> wants to see the home before joining (round FV2: tier N[, desperate], met at x, y, z)`; for a
    player with no community yet (multiplayer) `<name> asks for a favor: <favor> (round FV2: held for a player with no
    community yet, tier N)`, or on a prospect met before: `<name> asks <player> (no community yet) for a favor:
    <favor> - held: she still comes to see the home later and says yes (round FV2, D38)`;
  - a save from before this round, at its load: `<name>'s favor was never taken on (a save from before the home visit) -
    she asks to see the home first now (round FV2, D17)` (a favor already taken on keeps the old way, no line);
  - "Come with me.": `<name> comes with <player> to see the home (round FV2: tier N...)`, `<name> is shown <community>'s
    home by <player> - inside the claim already, she looks around (round FV2)`, `<name> would come with <player> to see
    the home, but 0-XNPCCore's party is full - she waits where she stands (round FV2)`, or for the player's own paid
    companion `<name> comes along to see the home as <player>'s hired companion already (no escort; round FV2)`;
    "Change of plans": `<name> comes with <player> again (round FV2)`;
  - the escort's end: `<name> no longer comes with <player> (<why>) - she waits at x, y, z (round FV2)`, the why one of
    `<player> asked her to wait` (the row), `<player> sent her to wait (by voice or the companion window)` (Voice
    Control's dismiss, SCore's companion window's Dismiss), `her verdict`, `more than 150 m from her leader for 60 s`
    (the player is told `<name> lost you and is waiting where they stopped.`), `her body was not loaded for 60 s`, `the
    player who led her left the game 60 s ago`, `the follow was dropped through a side door (no Leader)`, `she leaves`,
    `her record left the community that courted her in a merge or a disband`, `the world is saved and shut down`; a
    partner of round FV6 whose body is not loaded ends with `- not loaded, last seen at x, y, z` instead (where their
    escort last saw them; the delta review's NIT 2); a body still marked after a crash: `<name> still carried a home
    visit's escort with no escort this session (a crash, or it ended while she was not loaded) - cleaned, she waits at
    x, y, z (round FV2)`;
  - while she is down the leash and her leader's disconnect wait, once per down: `<name> is down - her escort is kept
    while she is down (<why>): with no player leader 0-XNPCCore would pause her bleed-out for good (round FV2)`, the why
    `more than 150 m from her leader`, `her leader is dead` or `the player who led her left the game`;
  - a merge or a disband that moves her record to another community: `<name>'s home visit follows her record from
    community N to <community> (a merge or a disband; round FV2)`;
  - the look: `<name> has had a look around <community>'s home (20 s with <player>) - her verdict is next; today's favor:
    <favor> (round FV2)`;
  - the verdict: `<name> says yes to <community> (<yes|yesskilled|yesdesperate>: morale M, tier T...) - a guest at your
    home until her favor is done: <favor> (round FV2)` or `<name> says no to <community> (<nolow|noskilled|noroom>: morale
    M, tier T, roster R/12) - a guest until day D, then she leaves (round FV2)`;
  - leaving: `<name> decided <community> isn't for her and leaves - she walks off and goes once nobody sees her (round
    FV2)` (with `DebugLogging`, `<name> is out of sight - the body goes (round FV2)` when she is removed), or, when another
    community still courts her, `... is no longer its prospect - another community still courts her, so her body stays
    (round FV2)`;
  - a death on the way: `<name> died while she came with <player> to see the home (round FV2)`.
- `sc xnpc`'s counters: `dismiss-escort-wait` (Voice Control's dismiss sent a survivor coming with you to wait),
  `companion-dismiss-escort-wait` (SCore's companion window's Dismiss did), and the existing `contract-refused` and
  billing counters also count escorts (they are never billed).
- With `DebugLogging`, a client's talk facts line adds `, visit <Stage> tier N [desperate] [held] [in zone] [escort
  <id>] [verdict <word>] [guests full] [party full] [hired]`.

## The favors after the yes *(round FV3)*

- **`sc favor`** (server): one line per prospect, `<id> <name> - <stage> tier N: <favor> (FV3 rules|older rules)[, taken
  on][, done][, held][, cleared together]`, the favor `clear <building> at x, y, z (tier N)`, `supplies N <Resource>`,
  `skill name:count,...` or `none yet`; then `favors (round FV3): rolled N (clear N, supplies N, skill N), rolled again
  at a talk's open N, no building N, no skill items N` and the config line. `sc members` adds the same marks to each
  prospect's line and the same count line.
- **`sc favor pick [1-3]`**: `tier T (buildings A-B): <building> (<prefab>, tier N, S sleeper volumes) at x, y, z, D m
  from home - the R m ring`, or `clear: no building of tiers A-B within M m (K near: a other tiers, b no sleepers, c
  taken, d excluded, e cleared)` (also `no home`, `no POI index`).
- **`sc favor items`**: `<Specialty>: H of N here (T2 needs 2, T3 3) - name xC (<localized name>), ...` (`(MISSING)` for
  a name this game does not have), or `<Specialty>: no row - the supplies favor instead`.
- **`sc favor <id|name> roll [clear|supplies|skill] [as <Specialty>]`**: `<name>: tier T - <how>` and her new line;
  refusals: `<name>'s favor stays as it is (the old flow|held|done|taken on|an enclave person's)`, `<name> has not seen
  your home yet - her favor is rolled when she has (<stage>)`, `no prospect '<key>' in this community - sc favor lists
  them`, the usage line.
- The config line: `config: favors FV3 T1 clear=35,supplies=25,keepsake=20(later),... buildings 1-2 | T2 ... buildings
  3-4 | T3 ... buildings 4-5; search 300/600/1000 m; together Bond +4; skill rows 13`; warnings `config
  FavorKindWeights: cannot parse '<part>' ...`, `config FavorPoiTiers: cannot parse '<part>' (tier:min-max, tier 1 to
  3)`, `config SkillFavors: '<name>' is no specialty (...)`, `config SkillFavors <Specialty>: cannot parse '<part>'
  (item:count)`.
- The log, in order of a favor (`<how>` is `tier T - ` and what was rolled: `clear: <building> (tier N, D m from home,
  the R m ring)`, `supplies: N <Resource>`, `(<Specialty>) skill: name:count,...`, after any kind that was not possible
  here, e.g. `clear: no building of tiers ...; ` or `skill: no SkillFavors row for <Specialty>; `):
  - the look: FV2's line ends `today's favor: <favor> (round FV3's roll: <how>) (round FV2)`; at the yes, when none was
    rolled: `<name>'s favor at her yes: <how> (round FV3)`;
  - a talk's open: `<name>'s favor rolled again at a talk's open (<why>, was: <favor>): <how> (round FV3)`, the why
    `another task took her building`, `her building is an outpost's, an enclave's or by a home now` or `her building
    reads cleared since her look`; the FV3 review's fixes add `a favor of the older rules nobody has heard yet (the FV3
    review's N9)` and, with no `was:`, `no favor at all - an older build dropped it (the FV3 review's N6)`. A guest's
    heard clear rolled again also tells the talker `<name> can't send you to <building> anymore - they have another
    favor in mind.` (N5);
  - a skill ask with names this game lacks, once per specialty: `favors: SkillFavors <Specialty> names item(s) this game
    does not have: <names> (round FV3)`;
  - "Mark it. Come with me.": `<name> comes with <player> to clear <building> (tier N) for her favor (round FV3)`, or
    `<name> would come with <player> to <building>, but 0-XNPCCore's party is full - she waits (round FV3)`, or for the
    player's own paid companion `<name> comes along to <building> as <player>'s hired companion already (no escort;
    round FV3)`; "Change of plans": `<name> comes with <player> again (for her favor, <building>; round FV3)`;
  - the escort's end adds the why `her favor's quest has not been in <player>'s journal for 15 s` (the player is told
    `<name> stopped coming with you - their favor is no longer in your journal.`), and while she is down `... is down -
    her escort is kept while she is down (her favor's quest left her leader's journal) ...`;
  - the clear (her leader's distance, whoever reported it - the FV3 review's N2): `<name> cleared <building> together
    with <leader> (D m apart[; <reporter>'s report marked it done]) - she joins with +4 Bond (round FV3, D30)`, or
    `<name>'s clear was done (<reporter>) with her D m from <leader> (more than 60 m) - not together (round FV3)`, or
    `<name>'s clear was done (<reporter>) - not with her at her leader's side (her body is not loaded|her leader is not
    here; round FV3)`. "Actually, I've already cleared that." logs none of these (N1: never together); a clear taken
    on while its building already read cleared logs `<name>'s clear was done (<reporter>) - <building> already read
    clear when her favor was taken on, so it was not done together (the FV3 delta review's NIT3)` instead;
  - the done tell's log: `favour done: <building> is clear - <name> cleared it together with <leader> and will join`
    (the player is told `<building> is clear - <name> will join you now.`), else as before;
  - the join: `<name>'s Bond: cleared <building> together with <leader> before she joined +4: 0 -> +4` (N3: the leader
    she cleared it with); a body still coming along as an escort: `<name> was coming along with <leader> as an escort,
    not a hire - joining ends the escort (round FV3)` (N4; a real hire keeps `... was your hired companion - joining
    ends the paid hire ...`);
  - a skill ask: `skill favor quest started: name:count,... for <name> (round FV3)`, `<name> received the gear she asked
    for: name:count,... (N item(s); round FV3)`; Verbose, the take (S1): `skill favor: took N item(s) from M slot(s):
    <item> xK (bag|toolbelt I[, held][, quality Q]), ... (the FV3 review's S1)`; a take that stopped: the warning
    `skill favor: the hand-over stopped - <why>; what left goes back|nothing left (round FV3)` (`<why>`: `short of N
    <item>`, `the bag|toolbelt slot I changed`, `the ... slot I gave K of N`, `an error (<type>)`), then `skill favor:
    the hand-over stopped - N item(s) given back` and the player is told `You are not carrying enough of what they asked
    for.` (N8);
  - a `SkillFavors` row naming an item twice (N7): `config SkillFavors <Specialty>: '<item>' is named twice - one item,
    its counts summed (N)`.
- A guest's lines (option H3): with `Verbose` or `VoiceBarkDebug`, a guest at your home greeting you logs `voice bark:
  <name> meet|walk-up greeting (guest) ...: greet.recruit.N in <voice>` (`voice bark (silent, no recording): ...` until
  recorded; N is 9 to 13); `sc voice greet [id|name]` says her greeting now; `sc voice hello guest [id|name]` says one
  of a guest's lines now, and `sc voice hello` adds `, guest/favor/refused N/N/N` to its pools.
- `sc members`' home-visit count line ends `; favor escorts (round FV3) started N, cleared together N, ended with the
  quest gone N`.

## The keepsake and the enclave debt *(round FV4)*

- **`sc favor <id|name> roll keepsake|debt`**: `<name>: tier T - keepsake: <item> in <building> (tier N, D m from where
  she was met|your home (no place she was met on record), the R m ring)` or `debt: N <resource> unit(s) to <enclave>
  (enclave E, D m from home; K candidate(s))`; when the kind has no target here, its reason and then `supplies: ...`:
  `keepsake: no place she was met and no home; `, `keepsake: none of KeepsakeItems is in this game; `, the clear's
  `keepsake: no building of tiers ...`, `debt: no home; `, `debt: no known enclave that is not hostile within M m of
  home; `.
- **`sc favor`**: a keepsake's favor reads `keepsake <item> in <building> at x, y, z (tier N), box at x, y, z|no box
  yet[, taken (held by <name>|<id> (offline))]`, a debt's `debt N <resource> unit(s) to enclave E '<name>'[ (HOSTILE)][
  (lost)]|(gone), paid|not paid`; then `round FV4: keepsakes rolled N (no building N, no item N), boxes placed N, put
  back N, moved N, taken N, handed over N, swept N, back in the box N; debts rolled N (no enclave N), paid N, settled N,
  withdrawn N`; the config line ends `; debt within 3000 m; keepsakes 13`. `sc members` shows the same favor text.
- **`sc favor keepsake|debt`**: one line per open one (`<id> <name>: <favor> - taken on|not taken on[ - DONE]`) or `no
  keepsake|debt favor in this community - sc favor <id|name> roll keepsake|debt gives one`, the usage, the counts line.
- **`sc favor keepsake <id|name> [place|break|lose]`**: her line, ending `| met at x, y, z` or `| no place she was met
  on record`; `place`: `box at x, y, z`, `no box yet - its building's chunks must be loaded (go there)` or `no box while
  the favor is done|not taken on|in someone's hands (sc favor keepsake <id> lose)`; `break`: `the box at x, y, z is gone
  - it comes back within a second while the favor is open and nobody holds the item` or `no box to break here (not
  placed, or its chunk is not loaded)`; `lose`: `<name>'s keepsake is in nobody's hands now - its box comes back (a copy
  a player still carries claims it again)`. Not a keepsake: `<name>'s favor is no keepsake (<kind>) - sc favor <id> roll
  keepsake`.
- **`sc favor debt <id|name> [check|paid|unpaid]`**: her line, ending `| its leader: <name>|none at x, y, z[ (not known:
  sc enclave reveal <id>)]`; `paid|unpaid`: `<name>'s debt marked paid|unpaid (her row "Your debt's settled." shows once
  it is taken on|is gone)`; `check`: `the enclave check ran: the debt stands` or `the enclave check ran: the debt was
  withdrawn - she now has: <favor>`.
- The log, in order of a keepsake:
  - taken on (on the machine of the player who took it): `keepsake favor quest started for <name>: <favor> (round FV4)`;
  - the box (server): `<name>'s keepsake box placed|put back|put in place at x, y, z in <building> (<item>; round FV4)`;
    a new spot: `<name>'s keepsake box: the spot x, y, z is taken by <block>|<why> - now x, y, z (round FV4)`; none in
    the building, once: `<name>'s keepsake: no spot for the box in <building> (round FV4)`; the block missing, once:
    `the block scKeepsakeBox is not loaded (Config/blocks.xml) - no keepsake box can be placed (round FV4)`; the
    building in a player's land claim now (the review's A2), once: `<name>'s keepsake: <building> overlaps a player's
    land claim now - no box is placed there while it does (round FV4)`;
  - the find: `<player> found <name>'s keepsake (<item>) at x, y, z in <building>[ - together with her] (round FV4)`,
    after FV3's together line (`<name> cleared <building> together with <leader> ...` or `<name>'s clear was done ... -
    not together`; the wording is FV3's);
  - who holds it: `<player> carries <name>'s keepsake (<item>) - its box goes|passed on (round FV4)`, `<player> has not
    carried <name>'s keepsake for 30 s - in nobody's hands now, its box comes back (round FV4)` (the community is told
    `Nobody is carrying <name>'s <item> - search the box in <building> again.`);
  - a keeper who left her community (rounds FV4 and FV5 together, the merge review's S1: `sc community leave`, an
    admin's mode switch, a disband that hands her favor to another player's record, or any other way): `<name>'s
    keepsake (<item>) is in nobody's hands now: <player> left <community>|is of another community after the mode
    switch|is not of the community her favor was handed to (a disband)|is of another community now - its box comes
    back while her favor is taken on (rounds FV4, FV5)` (an offline keeper's name is their key and ` (offline)`); her
    community is told to search the box again (`scKeepsakeBack`) while her favor is taken on;
  - boxes no favor owns: `keepsake box at x, y, z taken away - no open favor's item is in it now (round FV4)`, `keepsake
    box at x, y, z searched by <player> - no open favor owns it: taken away (round FV4)` (the player is told `The box is
    empty.`);
  - the hand-over: `<name> has her keepsake back (<item>, from <player>)[ - found together] (round FV4)`; the join's
    Bond note: `found her keepsake in <building> together with <leader> before she joined +4`; with SC's verbose log,
    the slot it left (the review's A3): `keepsake: <item> taken from the bag|toolbelt slot N for the hand-over (round
    FV4)`.
- The log, in order of a debt:
  - taken on: `debt favor quest started for <name>: <favor> (round FV4)`;
  - the payment (server): `<player> paid <name>'s debt to <enclave>: N <resource> unit(s) for N[ (the rest a gift)] - no
    standing change (round FV4, D34)`; a refusal is the leader's line only (`You don't seem to have it on you.`, `Never
    mind that now. It's settled.`); a leader who is no enclave's person any more: `<player>'s debt payment: the leader
    is no enclave's person now - nothing taken (round FV4)`;
  - told: `<name>'s debt to <enclave> is settled (told by <player>) - she may join (round FV4)`;
  - withdrawn: `<name>'s debt withdrawn (the enclave turned hostile|the enclave is gone[, it was taken on: the community
    is told]): <how> (round FV4)` (the community is told `<name> can't settle their debt with <enclave> anymore - they
    have another favor in mind.`).
- A quest whose favor changed while its player was away (every machine, after 60 s): `<player>'s debt|keepsake quest for
  <name> removed - her favor is another now (it changed while this player was away; round FV4)`.
- FV3's reroll at a talk's open names a land claim too (the review's A2; a clear's or a keepsake's building not taken
  on yet): `... (her building is an outpost's, an enclave's, by a home or in a player's land claim now, was: ...)`.

## Raider trouble *(round FV5)*

- **`sc favor`**: a raider crew's favor reads `raiders at <building> x, y, z (tier N)[, band N]` (the band once taken
  on); the count line adds `raiders N` to the rolls and `, no raider building N; raider crews (round FV5): made N,
  destroyed N, withdrawn N, holed up now N`. `sc members` adds the building, its tier and `band N` to the prospect's
  line.
- **`sc favor pick raiders [1-3]`**: `raiders, tier T (buildings A-B, a crew of N): <building> (<prefab>, tier N) at x,
  y, z, D m from home - the R m ring`, or `raiders: no building of tiers A-B from M to R m (K near: a other tiers, b too
  near a home, c taken, d excluded, e infested, claimed or a band's)` (also `raiders: bands are off (Bands=false)`,
  `raiders: no home`, `raiders: no POI index`); "too near a home" counts every community's home.
- **`sc favor <id|name> roll raiders`**: as FV3's `roll`; with no building, the fallback to supplies. **`sc favor
  <id|name> crew`**: `band N (<name>) holed up at <building> x, y, z (center x, y, z): N people, all made|N made so far,
  N alive, N dead, N in the world[, marked for community C][ (Bands=false: no bodies)]`, or before or after it: `<name>:
  no crew yet - it is made when her favor is taken on ("Come with me." or "I'll handle it myself."); its building: ...`,
  `<name>: her crew was destroyed - her favor is done`, `<name>: her crew is gone (<why>) - her next talk rolls another
  favor`, `<name>'s favor is no raider crew (<kind>) - sc favor <id> roll raiders asks one`. **`crew kill`**: `N marked
  dead - band N is gone` (`sc band kill`'s line), or `band N destroyed (none of its people were alive or made yet)`;
  **`crew end`**: `band N ended without being destroyed - <name>'s favor is withdrawn; her next talk rolls another`.
- **`sc band here|advance <id>`** on a crew: `refused: band N is holed up at <building> for a favor - it travels nowhere
  (sc favor <id|name> crew [kill|end])`. `sc band list` and `sc band info`: the crew's state `holed up at <building> for
  a favor`, or for a crew whose favor is gone and that waits to go `at <building>, its favor gone - they go once nobody
  sees them` (`sc favor`'s `holed up now` does not count that one).
- The config line ends `; raider crews 3/4/5`; a bad `RaiderTroubleSize` part warns `config RaiderTroubleSize: cannot
  parse '<part>' (tier:size, tier 1 to 3, size 1 to 8)`.
- The log, in order of a favor:
  - the roll: `<how>` gains `raiders: a crew of N at <building> (tier N, D m from home, the R m ring)`, or before
    another kind `raiders: no building of tiers ...; ` (also `raiders: bands are off (Bands=false); `);
  - taken on: `band N (raiders, N people) holed up at <building> x, y, z for <name>'s favor (community C, round FV5) -
    known to her community, its people made when a player comes within 100 m`, then `<name>'s raider favor taken on by
    <player>: band N, N raiders holed up at <building> (tier N) (round FV5)`; with "Come with me." also `<name> comes
    with <player> to the raiders at <building> (tier N) for her favor (round FV5)` (or FV3's party-full and
    hired-companion lines); refused: `<name>'s raider favor could not be taken on: bands are off (Bands=false)|her
    building <building> x, y, z is not in the world (round FV5)`, or (a land claim placed since the roll) `<name>'s
    raider favor could not be taken on: her building <building> x, y, z overlaps a player's land claim now (rounds FV4,
    FV5)`; taken on again with her crew still standing (an
    older admin switch freed the favor): `<name>'s raider favor taken on again by <player>: her crew (band N at
    <building>) still stands (round FV5)`; her favor moved to another community's record: `<name>'s raider crew (band
    N at <building>) goes with her favor from community A to community B (a merge|a disband's hand-over|community 0
    reset in place) (round FV5)`;
  - with `Verbose`, the crew's spots: `band N (holed up at <building>): N spot(s) of M found, K of them sleeper spawn
    points`; its people come and go with the bands' own lines;
  - a land claim placed over its building after it was taken on: `band N (holed up at <building>): its building
    overlaps a player's land claim now - none of its people is made there while it does (rounds FV4, FV5)` (once,
    until the building is clear again; those out stay);
  - the leash: `band N (raiders, <name>): <player> is off the leash of their building <building> (D m from its center[,
    in a home zone]) - they let them go`; with `Verbose`, `band N (holed up at <building>): <person> is off the leash at
    x, y, z (D m from its center) - sent back to their spot`;
  - done: `<name> destroyed the raiders at <building> together with <leader> (D m apart...) - she joins with +4 Bond
    ...` (or FV3's "not together" lines), `<name>'s favor is done: her raider crew at <building> (band N) is destroyed[,
    the last killed by <player>] - <player> earns it|nobody of her community earns it[, done together with <leader>]
    (round FV5)`, then the bands' `band N (...) destroyed ...`; a crew destroyed whose favor may not count (an enclave
    person's): `<name>'s raider crew (band N) is destroyed, but her favor may not count (round FV5)`; at the join
    `<name>'s Bond: destroyed the raiders at <building> together with <leader> before she joined +4: 0 -> +4`;
  - withdrawn: `<name>'s raider crew (band N at <building>) ended without being destroyed (<cause>) - her favor is
    withdrawn, her next talk rolls another (round FV5)`; her escort's end `... her raider crew is gone - her favor is
    withdrawn (round FV5)`; at her next talk `<name>'s raider favor is withdrawn (<why>) - she asks another (round FV5)`
    and FV3's `<name>'s favor rolled again at a talk's open (<why>, was: ...)`, the why `her raider crew ended some
    other way than destroyed`, `bands are off (Bands=false) - her crew cannot be fought` or `her raider crew's record is
    gone`; before it is taken on, a building that can no longer hide a crew is rolled again as FV3's clear is, the why
    (FV3's, or) `bands are off (Bands=false)`, `her building is an outpost's, an enclave's, by a home or in a player's
    land claim now` (FV4's words for every building favor),
    `her building is infested`, `a player claimed her building`, `a band
    heads for her building` or `her building is D m from community N (<name>)'s home (180 m at least)`;
  - a crew whose favor no longer holds it (she joined, left or died, her favor was rolled again, an older build's save)
    ends quietly: with no body out at once, the bands' end line with `its favor is gone (...) (round FV5)` or `its favor
    no longer holds it (rolled again or withdrawn) (round FV5)`; with bodies out first `band N (raiders, <name>) at
    <building>: <that why> - its bodies out go once nobody sees them`, then (once nobody sees them) `band N (raiders,
    <name>): N body(ies) went (its favor is gone, out of sight) at x, y, z` and the end line `... is gone: its favor is
    gone and nobody sees them (round FV5)`;
  - `sc favor <id> crew kill` on a crew nobody went near: `band N (raiders, <name>): destroyed by the console with none
    of its people alive (0 of N made)`.

## Find my partner *(round FV6)*

- **`sc favor <id|name> roll partner`**: `<name>: tier T - partner: <partner> (<class>) in <building> (tier N, D m from
  where she was met|your home (no place she was met on record), the R m ring)`; with no partner possible here, its
  reason and then `supplies: ...`: `partner: no room for two in the roster (N of M); `, `partner: no place she was met
  and no home; `, `partner: no survivor class in this game; `, `partner: no first-name list for <class>; `, or the
  clear's `partner: no building of tiers ...`.
- **`sc favor`** and `sc members`: her favor reads `partner <partner> (<class>) in <building> at x, y, z (tier N), made:
  entity N, not found yet|found|home` or `..., not made yet`; the partner's own record reads `partner of <name> (<id>),
  waiting to be found|found|home, last at x, y, z`.
- **`sc favor partner`**: one line per partner favor or partner (`<id> <name>: <favor> - taken on|not taken on[ -
  DONE]`), or `no partner favor in this community - sc favor <id|name> roll partner gives one`; the usage; `round FV6:
  partners rolled N (no room for two N, no class N, no building N), made N, made again N, found N, home N, joined N,
  failed (a death or a split) N, released N` (the review of 68f2de84: a split counts as a failure too).
- **`sc favor partner <id|name> [spawn|show|tp|found|despawn|kill [her]]`** (her id or the partner's): her line, ending
  `| met at x, y, z` or `| no place she was met on record`, then the partner's line. `spawn`: `made <partner> (entity N)
  at x, y, z`, `<partner> is made already (entity N)`, `not made: <why> - go near <building>` or `no partner is made
  while the favor is done|not taken on`; `show`: `<building>: teleport x -1 z` and `<partner> (entity N, loaded|not
  loaded): teleport x y z` (or `no partner made yet`); `tp`: `<partner> stands beside you now`, `tp needs a player (your
  own console, not the server's)` or `no partner body loaded - sc favor partner <id> show`; `found`: `<partner> is found
  - "Change of plans - come with me." on them takes them along`; `despawn`: `<partner>'s body is gone (no death) - with
  a player within 30 m of x, y, z, they are made again there in about 30 s` or `<partner> is led by a player - "Wait
  here." first`; `kill`: `<partner> is dead (D36)` or `... is not dead - down (0-XNPCCore's downed state while led: send
  them to wait first)`; `kill her`: the same for her. Not a partner favor: `<name>'s favor is no partner favor (<kind>)
  - sc favor <id> roll partner`.
- The log, in order:
  - before her yes, a roster that filled: `<name>'s favor rolled again at a talk's open (a partner favor with no room
    for two in the roster any more (round FV6), was: ...): <how> (round FV3)`;
  - taken on (on the machine of the player who took it): `partner favor quest started for <name>: <favor> (round FV6)`;
  - made (server, a player within 150 m of the building and its chunks settled for 3 s): `<name>'s partner <partner>
    (<class>, entity N, tier T) waits in <building> at x, y, z[ (the console)] (round FV6)`;
  - found: `<player> found <name>'s partner <partner> in <building> (round FV6)`, then FV2's `<partner> comes with
    <player> again (home, as the partner a survivor asked for; round FV6)`;
  - home: FV3's together line for her when she came along (`<name> cleared <building> together with <player> ...`; its
    wording is FV3's), then `<partner> is home safe with <player> - <name>'s favor is done[, brought home together
    (+Bond at the join)]; both join in her talk (round FV6)` (the community is told `<partner> is home safe. Talk to
    <name>.`);
  - the join: `<name> and her partner <partner> joined <community> together (<player>; round FV6)`, or `<name> joined,
    but her partner <partner> could not (<why>) - a guest of the community from now on (round FV6)`, after FV2's
    `<partner> no longer comes with <player> (her partner's join failed after hers - a guest of the community now) ...
    (round FV2)` (no tell; the review of 68f2de84, N3); her Bond note: `brought <partner> home together with <player>
    before she joined +4`;
  - a death (D36): `<partner>, <name>'s partner, died - her favor fails and she leaves <community> (round FV6, D36)` or
    `<partner> (entity N) is no longer anyone's partner here and leaves - <name> died (D36) (round FV6)` (the community
    is told `<dead> didn't make it. <who left> has left.`); every community's record of the body is checked (the review
    of 68f2de84, SF4);
  - the pair split (the review of 68f2de84, SF3: the partner's record gone while a member or another record holds them,
    their body alive and not ours, or after the arrival; a player's stray hit is forgiven, SF1): `<name>'s partner
    <partner> (entity N): <a member of a community now|another record holds them now|their record is gone and their body
    is not ours any more|their record is gone after the arrival> - her favor fails and she leaves <community> (round
    FV6, the review's SF3)` (the community is told `<partner> won't be joining you now. <name> has left.`), after
    `<name>'s partner <partner> (entity N) is nobody's now and leaves (round FV6, the delta review's NIT 1)` when nobody
    holds them any more (the last two whys);
  - a partner left behind: `<partner> (entity N) is no longer anyone's partner here and leaves - the survivor who asked
    for them is no longer waiting for them (round FV6)`, `... - <name>'s favor was rolled again (round FV6)`, `... -
    the community's own record of the survivor who asked for them was kept at a merge (round FV6)` or, at a disband
    whose favors nobody took (the delta review's NIT 1), `... - their community was disbanded and nobody took the favor
    (round FV6)` or `... - their community was disbanded and nobody took their record (round FV6)`;
  - a body gone: `<name>'s partner <partner> was made again at x, y, z (entity A -> B; no body where they waited for 30
    s with a player near) (round FV6)`; a record gone (nobody holds the id, no live body of it here): `<name>'s partner
    (entity N) has no record any more - made again in <building> (round FV6)`;
  - a land claim placed since (with rounds FV4 and FV5's rule), once until it goes: `<name>'s partner: <building>
    overlaps a player's land claim now - nobody is made there while it does (round FV6)` (no partner made; `spawn`
    says `not made: <building> overlaps a player's land claim now - go near <building>`) or `<name>'s partner
    <partner>: the spot they waited at x, y, z overlaps ...` (a lost body not made again; never at her community's
    own home).
- **`sc recruit <id>`** on either of a partner favor's two (the review of 68f2de84, SF3): `refused: <name> is one of a
  partner favor's two - they join together ("You're both home. Come join my community." in her talk; sc favor partner
  lists them)`.

---

## Not SC, but useful alongside it

| Command | Use |
|---|---|
| `dm` (alias `debugmenu`) | One toggle, two names. Debug mode - this is what gives you the UAI overlay below |
| the UAI overlay | With `dm` on, shows each NPC's **Active Action / Task / Target** above their head (the overlay in your screenshots) - how to see which utility-AI action is winning |
| `settime <day> <hour> <minute>` | Jump to dusk/night to test sleeping. Also takes `day`, `night` or a raw tick count - but **not** `hh:mm` |
| `spawnentity` | Vanilla spawner |
| `creativemenu` | Items |

### Reading the AI overlay

`Active Action` is the utility-AI action that won this scoring pass. For SC's people the ones worth recognizing:

- `ScAtPost` / `ScRoam` / `ScNightIdle` — SC's own idle behavior at home
- `ScDefendBase` / `ScDefendHold` — SC's base defense (outranks almost everything)
- `ScReturn` / `ScTravel` / `ScFlee` — walking home, traveling, fleeing
- `RoutineWalk` — **0-XNPCCore's resident routine**, which is what sleeping runs on
- `HarvestSdcsHere` / `LootSdcs*` / `BaseKeepSdcs*` — 0-XNPCCore's work actions
- `MeleeAttack` / `RangedMeleeAttack` / `ClearShot` / `BackupRanged` / `BackupKeepDistance` — 0-XNPCCore's combat (round
  k1: for a member at home the two back-offs walk to a point SC picks inside the base; `BackupKeepDistance` only within
  2.5 m of the enemy)
- `ScFleeHurt` / `ScEncFleeHurt` — badly hurt with nothing to heal with, running

If someone is doing the wrong thing, the overlay's action name plus `sc xnpc <name>` is usually enough to say which
mod owns the behavior.
