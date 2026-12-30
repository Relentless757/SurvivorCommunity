# Survivor Community: console commands for testing

The console commands of Survivor Community (SC) for 7 Days to Die 3.5 and of the bundled LandClaimUpgrade (LCBU). Many of them change your save (they give resources, force events or kill people), so test on a save you don't mind breaking. For what the mod does, see [README.md](README.md) (`README.txt` in the mod folder).

## How to use the console

- Press **F1** to open the console. Commands are built for single player (you are the host).
- **Multiplayer:** `sc` runs on the server, whoever types it, and only admins may use it (vanilla's permission level 0). It acts for the player who typed it: `sc spawn` spawns in front of you, `sc poi` describes the POI you stand in, `sc home set` makes your claim the home. Typed on a dedicated server's own console (telnet, the web console) it has no player, and the subcommands that need one say so. Not yet for a client (a later round): `sc barter`, `sc scout`, `sc infest add`, `sc outpost pay|refuse` and `sc enclave refill now` work on the community but not for the client who typed them - they run with no player (`sc enclave refill now`: with the host's own, none on a dedicated server), so nobody is told or attacked, and `sc infest add` needs `x z`. A few subcommands act on your own game rather than the server: on a client, use `scl` for them (section 16).
- SC has one command, `sc` (long name `survivorcommunity`). Type `sc` alone for the same output as `sc status`. An unknown subcommand prints the full one-line syntax list.
- Every `sc` answer is also written to the log, each line starting `[SC console]`, with a `> sc <what you typed> (time)` line before it. The log is `%USERPROFILE%\AppData\LocalLow\The Fun Pimps\7 Days To Die\Player.log`. Send that file with a bug report. (`lcbu` output goes to the console; do not count on it being in the log.)
- Words are not case sensitive. Aliases work: `facility`/`facilities`, `outpost`/`outposts`, `enclave`/`enclaves`, `band`/`bands`, `infest`/`infestation`/`infestations`, `sleepers`/`sleeper`, `defense`/`defence`.
- Resource words: `food`, `meds`, `ammo`, `mats`, `fuel`, `water`, `luxury` (also accepted: `medical`, `medicine`, `materials`, `material`, `luxuries`, `lux`, `alcohol`).
- Skill words: `cardio`, `wits`, `fighting`, `shooting`. Specialties: `Medicine`, `Cooking`, `Mechanics`, `Gardening`, `Chemistry`, `Craftsmanship`, `Construction`, `Logistics`, `Bartering`, `Recon`, `Fitness`, `FirearmsInstructor`, `Entertainment`.
- Tier words `T1`, `T2`, `T3` are the three survivor/raider class tiers.

### Naming a person: `<id|name>` and `<member>`

- A number is an id. For a community **member** it is the member id, which is also the NPC's entity id. `sc members` lists every member with its id. Raiders, strangers and enclave people are not members: get their entity id from `sc raiders`, `sc loadout near`, the output of `sc spawn`, or the vanilla `le` command.
- A name is matched as a **case-insensitive substring** of the member's name, and the **first** member that matches wins. `sc xp ana wits 50` can hit "Hannah" before "Ana". Use the id when names overlap.
- Names with spaces: the console splits on spaces, so type a single word that is part of the name (a first name is enough, because of the substring match).
- Commands that act on a body in the world (`look`, `paint`, `gear`, `anim`, `aim`, `recruit`) first try a member name, then an entity id, then a display-name substring among survivors within about 200 m. The NPC must be loaded (near you).
- `<member>` means the same thing but wants a registered community member.
- Enclave, outpost, band and infestation ids are plain numbers shown by their `list` subcommand (`sc enclave list`, `sc outpost list`, `sc band list`, `sc infest list`).

### Warning labels used below

- **[READ]** read-only diagnostic.
- **[CHEAT]** changes the save: gives or takes resources, sets standing, forces an event, moves people.
- **[DESTRUCTIVE]** hard or impossible to undo. Make a backup of the save first.
- **[HOST]** host only (single player counts as host).

---

## Most useful for testing

| Command | What it is for |
|---|---|
| `sc status` | Home position, day, morale, hungry/thirsty, beds, stock of every resource, the next rollover's needs and costs, member counts, the fight zombies' markers, ledger. |
| `sc members` | Every member and prospect with id, status, post, skills, buffs. Where you find ids. |
| `sc dump` | `status` plus `members` plus a config line. Paste this into bug reports. |
| `sc day` | Simulates one day rollover (upkeep, morale, outposts, runs). [CHEAT] |
| `sc give <res> <n>` | Add to the stockpile (`sc give mats 10`; negative takes). [CHEAT] |
| `sc value <item>` | What one piece is worth at the packing station, now and before round pv1; for a bundle, its units. [READ] |
| `sc morale [n]` | Morale breakdown; `n` overrides it for the session (`-1` clears). |
| `sc morale extra` | Morale from other mods: the cvars each online player gives, the total and its cap, and each player's `sc_in_home`. [READ] |
| `sc spawn [hostile] [male\|female] [T1\|T2\|T3] [weapon]` | A survivor stranger, or a raider, in front of you. [CHEAT] |
| `sc recruit <id\|name>` | Join a loaded survivor to the community without the favor. [CHEAT] |
| `sc favor [pick [raiders] \| items \| <id\|name> roll [kind] [as <Specialty>] \| <id\|name> crew [kill\|end] \| keepsake ... \| debt ... \| partner ...]` | Prospects' favors; the building each tier would be sent to (or a raider crew would hold); the skill asks' items; roll a favor again; a survivor's raider crew; a keepsake's box, a debt's state and a partner's. [`roll`, `crew kill`, `crew end`, `keepsake ... place\|break\|lose`, `debt ... check\|paid\|unpaid`, `partner ... spawn\|tp\|found\|despawn\|kill`: CHEAT] |
| `sc names` / `sc names test` | Streamer names: the list file, names given and left; the next names in line. [READ] |
| `sc xnpc [id\|name]` | Counters for all NPC hooks, or one NPC in full detail (AI, weapons, orders). Main bug-report probe. [READ] |
| `sc holds` | The survivors' areas kept loaded near the edge of a player's view distance (round SP1), the home holds, and survivors kept in a remote player's game past 80 m. [READ] |
| `sc spawnprobe on\|off\|report` | Times every entity build while on (a debugging tool: off by default and when the world closes, nothing saved): one log line per build of 30 ms or more, with its stages. [READ] |
| `sc team [id\|name]` | Team strength: each member's side against the enemies, matched or not, melee-led or why not; one member with everything counted. [READ] |
| `sc meds [id\|name]` | Medical restock and healing: the setting, the stockpile's spare Meds, the counters and each member's heal items, next restock, health and regeneration; one member's every check. [READ] |
| `sc meds <id\|name> give` | Restock her medical supplies now for 1 Meds (the cooldown ignored). [CHEAT] |
| `sc retreat [id\|name]` | Badly hurt members: who is sheltering or kiting and why, or why not; one member in full. [READ] |
| `sc bond [id\|name]` | Members' Bond with you: every member's Bond, mood and Progress words; one member in full, with this session's Bond events. [READ] |
| `sc bond <id\|name> event <gift\|revive\|bloodmoon\|down\|kill>` | Give her the Bond a real event would. [CHEAT] |
| `sc perks [id\|name]` | Weapon perks from Shooting and Fighting stars: each member's ranks and the perks on her body. [READ] |
| `sc stamina [id\|name]` | Stamina from Cardio and Fighting stars (0-XNPCCore 3.5.02): the settings, then each loaded member and SC's survivors and raiders near you, or one in full. [READ] |
| `sc party` | Your followers against `MaxFollowers` and 0-XNPCCore's party (paid companions too) against its cap of 8. [READ] |
| `sc vehicle [id\|name]` | Followers and your vehicle: seated or hidden, and 0-XNPCCore's boarding gates now. [READ] |
| `sc drivetest <id\|name> [meters]` | A resident drives a car or truck near her that far, with nobody aboard; the log's `[drivetest]` lines follow her. `sc drivetest stop` ends it. [HOST] [CHEAT] |
| `sc traits [sim [n] \| id\|name]` | Traits: the table and the clashing pairs, a roll test, or one member's traits and what they do. [READ] |
| `sc traits <id\|name> set <trait> [trait ...]` | Give a member these traits (`add`/`remove` one). [CHEAT] |
| `sc traits hidden` | Every member's hidden traits: learned or not, and how close each is to showing. [READ] |
| `sc traits <id\|name> reveal [trait]` | Reveal a member's hidden trait now (`conceal <trait>` hides it again; `steal` / `drink` / `outburst` make its daily behavior happen now). [CHEAT] |
| `sc spec [sim [n] \| id\|name]` | Life skills: the thirteen and how often they roll, a roll test, or one member's and what it does now. [READ] |
| `sc spec <id\|name> set <Specialty> [stars]` | Give a member a life skill (and stars). [CHEAT] |
| `sc sleep` | Sleeping at night: who is in bed, why not for the rest, and the beds that count. [READ] |
| `sc downed [id\|name]` | Downed members: who is down, the seconds left, which medic is on the way; for everyone else whether a killing hit downs them, and why each medic can or can't go. [READ] |
| `sc down <id\|name>` / `sc revive <id\|name>` | Knock a member down now, or revive a downed one (0-XNPCCore's own). [CHEAT] |
| `sc chat` | Small talk and the campfire: the clock, the cooldowns, what is going on, and who could talk now or why not. [READ] |
| `sc chat <a> <b> [force]` / `sc chat gather` | Start a conversation between two members now; start a gathering at the home campfire. [CHEAT] |
| `sc gestures` | Members' gestures: what played this session, and what was refused and why. [READ] |
| `sc gesture why <id\|name>` | Why one member would not gesture now. [READ] |
| `sc gesture <id\|name> <clip>` | A member plays one of 0-XNPCCore's clips now. [CHEAT] |
| `sc traps [id\|name]` | Traps and members: the setting and the trap hits refused this session; whether a body counts. [READ] |
| `sc craft [<name>]` | Crafting/work-shift status for the community or one member. [READ] |
| `sc craft station` | The nearest workstation: its queue (whose crafts), output, unpaid crafts and your own craft counters. [READ] |
| `sc enclave list` / `reveal all` | List enclaves (settlements of other survivors); reveal them on the map. |
| `sc enclave standing <id> <points>` | Set an enclave's standing (75 or more is Allied). [CHEAT] |
| `sc enclave info <id>` | One enclave in detail. [READ] |
| `sc attack [now] [size]` | Call a horde on your home base. [CHEAT] |
| `sc attack status` / `end` | Show the open attack; end it. |
| `sc noise` / `sc attention <0-100>` | Base noise breakdown; set the attention that triggers hordes. |
| `sc defense [horde]` | Defense rating against a horde, term by term. [READ] |
| `sc watch` | Watch posts, guards, hours left. |
| `sc lightsout [on\|off]` | Lights out: its state and the home generators; order it now (any hour) or end it. [CHEAT for on] |
| `sc facility tab` | The community window's Facilities tab as text. [READ] |
| `sc facility area <id> [show\|reset]` | A facility's area (set by hand or the default) and what counts in it; reset it. [CHEAT for reset] |
| `sc area <roam\|safe> [show\|reset]` | The roam area or the safe area: set or not, its size, the edit counter and the caps; reset removes it. [HOST] [CHEAT for reset] |
| `sc safe [all \| clear \| <id\|name> [off]]` | The safe area order: who is under it and why not, each member's retreat; give it to everyone or one member, or All clear. [HOST] [CHEAT unless alone] |
| `sc facility train [stop [<member>]]` | The Gym's and the Range's assignments: who trains where and how far along; stop them. [CHEAT for stop] |
| `sc facility upkeep [list\|pay\|stop <x>\|repair <x>]` | Facility upkeep: each room's and water source's upkeep a day, or STOPPED; run it now, or stop or repair (free) one (`<x>`: kitchen, infirmary, lounge, gym, range, water, all). [HOST] [CHEAT for pay, stop and repair] |
| `sc facility prices` | Every Facilities tab button's Influence price now, and the price table. [READ] |
| `sc farmboost [on\|off]` | Boost Yields: the setting, the boost's state, tonight's yields with it, the gardener and the price; boost today for free, or forget the boost. [READ; on and off: CHEAT] |
| `sc run <member> <res>` / `sc runners` | Send a supply run; list who is out. |
| `sc run <member> mine` / `clay` | Send a mining run (Mine, Dig clay). [CHEAT] |
| `sc radio` | The land claims' radios and their power, handheld radio state, runner talk. [READ] |
| `sc radio give <member>` | Put a handheld radio in a member's inventory. [CHEAT] |
| `sc radio horde <moment>` | Hear a horde warning now (gather, spotted, clear, call, arrived, held, damaged, overrun). [CHEAT] |
| `sc radio enc <moment> [id]` | Hear an enclave's or a drifter band's line now, by the radio rule (fighter, drop, demand, join, thanks, hurry ...). [CHEAT] |
| `sc mil` / `sc mil rep <n>` | GRANITE (the military): your community's level and reputation, freeze, clocks, drops on their way and the day's contracts; set the reputation. [HOST] [READ; rep: CHEAT] |
| `sc mil drop <standard\|supplies [res]\|weapon <1-3>\|vehicle <item>>` / `sc mil clocks reset` | A free aimed GRANITE drop by you now, at any level; make the air drop and GRANITE's drops ready again. [HOST] [CHEAT] |
| `sc mil vehicles` | The vehicles on offer now and the day they change, then every vehicle item and what GRANITE makes of it: flown (its tier, where the tier came from, its price and level) or not, and why. [HOST] [READ] |
| `sc mil lineup [next\|reset]` | The vehicles on offer now, by tier, and the day they change; `next` moves them on a period (until the world is left), `reset` puts them back. [HOST] [READ; next, reset: CHEAT] |
| `sc mil voice` / `sc mil voice say <moment> [force]` | GRANITE's voice: the switches, its clips, first contact; hear a moment's line now. [HOST] [READ; say: CHEAT] |
| `sc mil contract [list\|roll [pilot]\|done <slot>\|fail <slot>\|spawn <slot> [here]\|pilot [meters]]` | GRANITE's contract board: list it, post a new one now (with a downed pilot on it), finish or fail a taken contract, make a hunt's zombie now, put a pilot's rescue on it now. [HOST] [READ; the rest: CHEAT] |
| `sc mil recon [start\|stop\|status]` | GRANITE's recon flyover for your community: whether one is up, its time left and marks; start a free one round you now; end it now. [HOST] [READ; start, stop: CHEAT] |
| `sc mil overwatch [send\|end\|lose\|status]` | GRANITE's Overwatch soldier for your community: the loan and the rifles the soldier can carry; send one to you now (free); end the soldier's time now; have GRANITE count the soldier lost now. [HOST] [READ; the rest: CHEAT] |
| `sc mil drone [status\|check [x z]\|strike [x z] [force]\|show [scale] [x z]]` | GRANITE's drone strike for your community: the one in the air and the blast's numbers; whether the spot you look at (or that column) can be struck now; a free strike on it; only the look and sound of one there, with no damage. [HOST] [READ; strike: CHEAT] |
| `sc mil patrol [status\|spawn [ghillie]\|roll\|here [id]\|go [id] [hours]\|walk [id]\|back [id]\|end [id\|all]\|reset\|gear]` | GRANITE's patrols: where they are and what they carry; send one past you now; the day's roll; bring one to you, move it on, have it walk with you (free) or send it back; take it off the map; let your community ask again; the guns, blades and armor they can have. [HOST] [READ; the rest but gear: CHEAT] |
| `sc mil armor` | The armor sets GRANITE's soldiers wear in this game: each setting's tiers, what is installed and its pieces. [HOST] [READ] |
| `sc mil intro [start [here]\|skip\|reset\|granite]` | GRANITE's first contact, the stranded soldier: where your community is; send the distress call now (`here`: the building you are in); skip it; start it over; GRANITE's call now. [HOST] [READ; the rest: CHEAT] |
| `sc outpost list` / `yield` | Outposts and tonight's yield, staff and who is on the way. [READ] |
| `sc outpost post <id> <member>` / `recall <member>` | Post someone (they walk there); recall or turn them back. |
| `sc outpost skip <member>` | End the current leg of a walk to or from an outpost now. [CHEAT] |
| `sc outpost overrun <id>` | Overrun an outpost now: staff walk home hurt, anyone on the way turns back. [CHEAT] |
| `sc poi` / `sc poi near [r]` | The POI you stand in; outpost candidates nearby. [READ] |
| `sc event [list\|check\|gate [again]\|start <name> [here] [roll=value]\|story <name>\|stop\|due\|reset [name]\|reload]` | Random events: the one under way and when the next is due; every event and why it can't come now; mistakes in the files; start one, end it. [HOST] [READ; start, story, stop, due, reset, reload: CHEAT] |
| `sc band spawn [drifters\|raiders]` | Put a band on the road, walking at you. [CHEAT] |
| `sc infest add` | Infest the POI you stand in. [CHEAT] |
| `sc sleepers [scan\|repair]` | Zombie-cap fix status and repair. |
| `sc voice` / `sc voice who` | Voice system status; who the nearest NPC is and which voice lines it can say. [READ] |
| `scl ui` / `scl portrait all` / `scl voice play <line>` | Multiplayer: the same as `sc ui`, `sc portrait` and `sc voice play`, in your own game. Any player may use it. |
| `sc restore <member>` | Respawn a resident whose body is gone. [CHEAT] |
| `sc relink` | Re-link NPC bodies to the registry. Try this before reporting a "lost" member. |
| `sc save` | Force-write the SC registry. |
| `lcbu list` / `lcbu verify` | Land claims and their upgrade records; consistency check. [READ] |

---

# Full reference

Syntax conventions: `<x>` required, `[x]` optional, `a|b` choose one. `sc` first, then the subcommand.

## 1. Community and members

### `sc status` (also bare `sc`) [READ]
Prints host/registry state, home position, owner, day, morale, hungry/thirsty flags, beds, facilities, crops, daily water, stock of all seven resources, the next rollover's whole-number needs (food eaten with the cook's saving, the garden, water, members still on the way who eat nothing yet) and the outposts' upkeep and haulage, member counts, zone bounds and the recent ledger.
A `fight markers:` line (round PT2) counts the zombies of SC's fights marked and unmarked for the compass and map this session (on the host) and those shown on this machine now: `fight markers: N marked, N unmarked (host); N shown here`.
Example: `sc status`

### `sc members` [READ]
One line per member (id, name, class, status, post, mood, injured, ranged/melee, run leg, where they are, order state, leader, AI packages) and a skills line (stars/XP, specialty, traits, damage/speed/HP bonuses, buffs). Prospects (people not yet recruited) are listed after.
Each prospect's line ends with their home visit: `visit` and the stage (`met`, `visiting`, `seen`, `refused`, `guest`, or `legacy` for a favor from before the visit came), their tier, `desperate`, `held` (a favor done before the player had a community) and, after a no, the day they leave. A last line counts this session's visits: `home visits (round FV2): escorts now N, looking N, leaving N; this session: started N, seen N, yes N, no N, left N, escorts ended N, leftovers cleaned N, old prospects converted N`.
A favor rolled by round FV3's rules adds `(FV3 rules)`, the building's `tier N` or a skill ask's items (`name:count,...`), and `cleared together` once the survivor was at your side when their building was cleared. A raider crew's favor shows its building and tier, and `band N` once taken on. Another last line counts this session's favor rolls: `favors (round FV3): rolled N (clear N, supplies N, skill N), rolled again at a talk's open N, no building N, no skill items N`.
Example: `sc members`

### `sc dump` [READ]
Runs `status`, then `members`, then prints a config summary line.

### `sc home [set]` [`set`: CHEAT]
`sc home` prints the community home and whether its land claim still stands, or `<none>` when no community has been
started (it starts none: the home is opt-in). `sc home set` (or `start`) makes the land claim of yours you are standing in
the home, or your first land claim that is not an outpost's when you stand in none: what the claim's radial **Start a
community here** / **Set as community home** does.
Example: `sc home`, then `sc home set`

### `sc day` [HOST] [CHEAT]
Advances the community by one simulated day (runs the whole daily routine, outposts included), then prints status. Cannot be undone; it does not move the world clock. Do not run it repeatedly unless you mean to.
Example: `sc day`

### `sc morale [n]` [CHEAT when `n` is given]
Without `n`: recomputes and prints the morale breakdown plus low-morale days, threat, death penalty, enclave loss, allies and nests near home. With `n` (0-100): sets a session-only override; `-1` clears it.
Example: `sc morale 20`, then `sc morale -1`

### `sc morale extra` [READ]
Morale from other mods (README section 4, For mod authors: adding morale from your mod). Prints `MoraleExtraMax`, your
community's total from other mods and how it sits in its morale (the line "From other mods" beside the round of
drinks), the last reading's cvar names with the highest value of each and the player who has it, the sum and the cap,
then every online player: their community (or none, or no home), their `sc_in_home` and whether they are inside the
home now, and their `sc_morale_extra` cvars as the server sees them. The server reads the cvars every 2 seconds; a
cvar set in a client's own game shows here usually within
about 6 seconds, rarely up to about 20.
Example: `cvar set sc_morale_extra_test 10`, then a few seconds later `sc morale extra`; `cvar set sc_morale_extra_test 0` ends it

### `sc xp <id|name> <cardio|wits|fighting|shooting|spec> <n>` [CHEAT]
Adds `n` skill XP (or specialty XP with `spec`) to a member, re-applies their bonuses and prints their stars.
Example: `sc xp Dana spec 60`

### `sc injure <id|name>` [CHEAT]
Toggles a member's Injured flag (run it twice to undo).
Example: `sc injure 17`

### `sc restore <member>` [CHEAT]
Respawns a resident whose body is gone (or merely unloaded) at their post. Refuses with a reason if it cannot.
Example: `sc restore Dana`

### `sc repost <member>` [HOST] [CHEAT]
Gives a loaded resident a new post (they walk there). Cure for a resident who is stuck. Refuses if they are not a resident, are on watch (relieve first) or are not loaded.
Example: `sc repost 17`

### `sc relink`
Re-links NPC bodies and the registry now. Safe.

### `sc recruit <id|name>` [CHEAT]
Makes a loaded survivor join the community without doing their favor. All other rules still apply (a home must exist, room on the roster, hireable, not someone else's hire).
Refused for either of a partner favor's two (round FV6): they join together, in her talk.
Example: `sc recruit 4521`

### `sc favor [pick [raiders] [1-3] | items | <id|name> roll [clear|supplies|skill|keepsake|raiders|debt|partner] [as <Specialty>] | <id|name> crew [kill|end]]` (also `favors`) [`roll`, `crew kill`, `crew end`: CHEAT]
Runs on the server. Bare: each prospect's favor (id, name, visit stage, tier, the favor, `(FV3 rules)`, taken on, done, `cleared together`), this session's counts (raider crews made, destroyed, withdrawn and holed up now too; the partner favors' too) and the favor settings. `pick`: for each tier (or the one given), the building a clear favor would name now (its name, prefab, tier, sleeper volumes, position, distance from home and the search ring it fell in), or why there is none (the buildings near home skipped for their tier, no sleepers, another task, an outpost or enclave, already cleared); nothing changes. `items`: each specialty's `SkillFavors` list as this game has it (`MISSING` for a name it does not know). `<id|name> roll`: rolls a survivor's favor again by round FV3's rules once they have seen your home - optionally of one kind, and `as <Specialty>` for the list a skill ask reads (`None`: no list); refused for a favor taken on, done, held, of the old flow, an enclave person's or a partner's own record. `sc favor keepsake`, `sc favor debt` and `sc favor partner`: below. `pick raiders`: for each tier (or the one given), the building a raider crew would be holed up in now (at least `BandDespawnRange` from home; a building with sleepers or already cleared is fine), or why there is none (bands off, the buildings skipped for their tier, too near home, another task, an outpost or enclave, infested, claimed or a band's end); nothing changes. `<id|name> crew`: her raider crew (once the favor is taken on): its band, building, people made, alive, dead and in the world; `crew kill` kills every living one of them (or destroys a crew nobody went near yet), which completes the favor; `crew end` ends the crew without destroying it, which withdraws the favor (her next talk rolls another).
Example: `sc favor pick`, then `sc favor Dana roll skill as Medicine`; `sc favor Dana roll raiders`, then after "I'll handle it myself." `sc favor Dana crew`

### `sc favor keepsake [<id|name> [place|break|lose]]` and `sc favor debt [<id|name> [check|paid|unpaid]]` (round FV4) [steps: CHEAT]
Runs on the server. Bare: the community's open keepsakes or debts (id, name, the favor, taken on or not, done), the usage and this session's round FV4 counts (keepsakes rolled, no building or item, boxes placed, put back, moved, taken, handed over, swept, back in the box; debts rolled, no enclave, paid, settled, withdrawn). With a survivor: her favor - a keepsake's item, building, box (`box at x, y, z` or `no box yet`), who holds the item (`held by <name>`, `(offline)` when they are not online) and where she was met; a debt's units, resource, enclave (`(HOSTILE)`, `(lost)`, `(gone)`), paid or not, and the enclave's leader and building (`not known: sc enclave reveal <id>` when you do not know it). `place`: puts the box now if its building is loaded and the favor is taken on and the item in nobody's hands. `break`: removes the box (it comes back within a second while the favor is open). `lose`: the item is in nobody's hands now, so its box comes back (a player still carrying a copy claims it again). `check`: runs the enclave check now (a hostile or gone enclave withdraws the debt and she rolls another favor). `paid` / `unpaid`: marks her debt paid or not, which shows or hides "Your debt's settled.". `sc favor <id|name> roll keepsake` or `roll debt` gives her one of these (with no building or enclave: supplies).
Example: `sc favor Mara roll keepsake`, then `sc favor keepsake Mara`; `sc enclave reveal all`, then `sc favor Mara roll debt` and `sc favor debt Mara check`

### `sc favor partner [<id|name> [spawn|show|tp|found|despawn|kill [her]]]` (round FV6) [`spawn`, `tp`, `found`, `despawn`, `kill`: CHEAT]
Runs on the server. Bare: the community's partner favors and partners (id, name, the favor or `partner of <name>`, taken on or not, done), the usage and this session's round FV6 counts (partners rolled, no room for two, no class, no building, made, made again, found, home, joined, failed (a death or a split), released). With a survivor (her, or her partner): her favor - the partner's name and class, the building, `made: entity N` with `not found yet`, `found` or `home`, or `not made yet`; where she was met; then the partner's own line (`partner of <name> (<id>), waiting to be found|found|home, last at x, y, z`). `spawn`: makes the partner in the building now, without waiting for a player nearby or the chunks to settle (the building's chunks must be loaded; refused while the favor is not taken on or is done). `show`: vanilla `teleport` lines for the building and the partner. `tp`: brings the loaded partner beside you (your own console; not the server's). `found`: marks the partner found, as "Your partner sent me." does, without the escort ("Change of plans - come with me." then takes them along). `despawn`: removes the partner's body without a death while nobody leads them (the record stays: with a player within 30 m of where they waited, they are made again there about 30 s later). `kill`: kills the partner for the death steps (one led by a player may go down first, 0-XNPCCore's downed state); `kill her`: kills the survivor who asked. `sc favor <id|name> roll partner` gives her this favor (with no room for two or no building: supplies).
Example: `sc favor Mara roll partner`, take it on, then `sc favor partner Mara spawn` and `sc favor partner Mara show`

### `sc trust <id|name> [forgive]`
Without `forgive`: where the survivor stands with you (trust level, hostile to anyone, whether you can melee them, whether they are your enemy). With `forgive`: clears a grudge so they are neutral again [CHEAT]. With no name: usage and a summary.
Example: `sc trust 4521 forgive`

### `sc trust warnings [clear]` [HOST] (round FF1)
The warnings friendly people give you before they turn on you: the settings; then each group within 60 m of you (an
enclave, a band, another community, a lone survivor) with how many warnings of yours are given and of how many, the
seconds until the count is empty, and whether you would be in combat now and why; then your other counts, farther off;
then this session's counters (warnings, counts used up, hits cut and how many of them a turret's or a trap's, harmful
buffs and knockdowns refused, outcomes sent to joined players). `clear`: your counts are empty, so everyone starts from
the first warning. It does not make anyone who has turned on you friendly again (`sc trust <id|name> forgive` does, for a
survivor).
Example: `sc trust warnings`, `sc trust warnings clear`

### `sc save`
Writes the SC registry to disk now.

### `sc facility [list]` and `sc facility level <x> <y> <z> <level>` (alias `facilities`)
`list` [READ]: every well and dew collector in the loaded chunks of the home zone, with level and water per day. `level` [CHEAT]: sets one's level (a well is replaced by that level's block, free; the level is clamped to the block's maximum). Use the parent block's coordinates exactly as `list` prints them.
Example: `sc facility level 812 60 -144 3`

### `sc facility pieces`, `sc facility setlevel lounge <level>` and `sc facility latrine dirty|clean|pits <n>` (round FA1)
`sc facility` (list) [READ] ends with a line per new facility: the lounge's level bought and working, its room (the anchor seat, the radius) with the pieces in it, the ones too far away and the TVs not lit; and the latrines' porta potties, pits, need, cleaning day (kept, and frozen, while none are left), usable count and morale; while Lights out holds TVs lit (or, after dawn, until a scan sees them again), a line says how many. `pieces` [READ]: every seat, powered TV and porta potty the scan recorded, with its position and, for a TV, whether it is lit (powered and switched on). `setlevel` [CHEAT]: sets the lounge's bought level (1-3) free, with no seats given; the room still caps what works. `latrine dirty` [CHEAT] makes the latrines dirty now (on any day, day 1 too), `clean` clean from today, `pits <n>` sets the pit latrines dug.
Example: `sc facility setlevel lounge 3`

### `sc facility setlevel kitchen <level>` and the kitchen line (round KS1)
`sc facility` (list) [READ] has a line for the kitchen: the level that works and how much faster it cooks at its working stoves, the working stoves in the zone, and the stove and plug hooks' counts (stoves waiting with no power, gas stoves gone out, players' faster crafts, fuel refused, open windows halted, and the members' hooks). `pieces` lists the `stove` and `fridge` pieces too, `(lit)` for a working one (gas, or plugged and powered). `setlevel kitchen` [CHEAT]: sets the kitchen's bought level (1-3) free, with no kit given; its stoves and fridge still cap what works. `sc feast` [READ] counts the working stoves beside the campfires (a feast needs one or the other), and `sc craft` [READ] ends with the kitchen hooks (a stove read as a campfire by a member, gas fetched for one, an unpowered one skipped, her items' and her backpack cooking's speed).
Example: `sc facility setlevel kitchen 2`

### `sc facility infirmary`, `sc facility setlevel infirmary <level>` and `sc sick` (round FA2a)
`sc facility` (list) [READ] has lines for the infirmary and the sickness, and `sc facility infirmary` [READ] prints them alone: the level that works, how many it treats for free at the rollover, how many heals a medical unit gives (the medic's stars and the infirmary's extra), the sick, injured and drying out (days done of `DryOutDays`), whether Treat everyone was used today, the medical the next rollover needs, and what the level worked toward still needs. `sc facility infirmary treat` [CHEAT] runs Treat everyone for you (the same rules: at home, once a day); `treat reset` [CHEAT] allows it again today. `sc facility infirmary dryout <id|name>` [CHEAT] starts or stops her Dry out as the tab's button does (the same refusals); `dryout <id|name> <days>` [CHEAT] sets her days done (-1: not drying out; `DryOutDays` or more: dried out now). `setlevel infirmary` [CHEAT]: sets the infirmary's bought level (1-3) free, with no kit given; its pieces still cap what works. `pieces` lists the `pillcase`, `infbed`, `iv`, `sink`, `xray` (`(lit)` while powered and switched on) and `curtain` pieces.
`sc sick` [READ]: latrine sickness on or off, who is sick and for how many days, the latrines needed, usable and missing, and a resident's chance at the rollover. `sc sick <id|name>` [CHEAT] makes her sick for `LatrineSickDays` days, or well if she is sick; `sc sick <id|name> <days>` sets her days (0: well; a member on a work shift comes off it). `sc sick roll` [CHEAT] rolls the rollover's sickness now, with the latrines as they are; one already sick isn't rolled again (she keeps her days).
Example: `sc facility infirmary dryout Mara`, `sc sick roll`

### `sc facility infirmary patients` and `sc facility infirmary rounds [now]` (round FA2b)
`sc facility infirmary patients` [READ]: whether patients lie down now, or why nobody does (`InfirmaryPatients` off, 0-XNPCCore's sleep posture missing, no home, no working infirmary, night, a base attack), the Infirmary beds in the site and this session's counts (lay down, let go, left-over postures stood up); the posture's line (bound or what is missing, the check clip, lie-downs, rises, clears, refusals, checks); the beds paused because there is no free floor beside them (2 minutes each); then every sick or injured member: LYING or walking with her bed (a curtain and its mood, waiting for Treat everyone's medic, the posture running or not, STALE when no pass has kept her for 5 s), or why she isn't a patient now (the first refusal: on watch, in a talk, not at home, healing herself, ...; asked again in N s; waiting for a free bed). Nothing is changed.
`sc facility infirmary rounds` [READ]: `InfirmaryRoundHours`, the round now (the medic, Treat everyone's or her own, the beds left, checking now) or when the next is due, the last "no medic" reason, and this session's rounds and bedside visits. `rounds now` [CHEAT] ends a round running and makes the next due at once: it starts at the next pass if someone lies in a bed and a medic is free.
Example: `sc facility infirmary patients`, `sc facility infirmary rounds now`

### `sc facility setlevel gym|range <level>`, `sc facility bout <member>`, `sc facility sparring [reset]` and the gym and range lines (round FA3a)
`sc facility` (list) [READ] has a line each for the gym and the range: the level that works and its XP a day (the range's only to a resident who fired a practice bout that day, with the bouts noted and not yet paid), the trainer's or instructor's multiplier, Sparring day's state (ready, held today or not now), the lanes read this session (and how many could not be read and kept their last), and this session's training and sparring days; the range's lane-less targets are listed as "no clear lane". `pieces` lists the gym's `gymgear` (weights), `gymcardio` (treadmills) and `gymbag` (punching bags, none ship yet) pieces and the range's `target` pieces too, each target with its lane ("counts: lane 7 block(s) in front, a spot to stand 3 away", "behind (two-sided)" for a shooting range target shot from the back, or "no clear lane"). `setlevel gym` / `setlevel range` [CHEAT]: sets the bought level (1-3) free, with no kit given; the equipment or the targets with a lane still cap what works. `bout <member>` [CHEAT]: notes a practice bout for that member today (target practice notes them itself), so the next rollover (`sc day`) pays the range's Shooting XP; it is saved. `sparring` [READ]: who would spar now (the residents at home with the lowest Fighting) and why Sparring day can't be held, if it can't; `sparring reset` [CHEAT] clears today's Sparring day.
Example: `sc facility bout Ana`

### `sc facility practice [<member> | stop [<member>] | reset]` and the practice line (round FA3b)
`sc facility` (list) [READ] has a `practice:` line under the range's: on or off, the live bouts, today's bouts fired, the automatic bouts used of the day's (2 a target), whether Target practice was called today, and this session's counts (bouts started, fired and unfired, rounds, trigger pulls, block hits guarded, hits on anything but an enemy skipped, shots held for someone in the line and for her aim, lines blocked, bursts stopped and stale bursts cleared, rounds of her own burst guarded after a fight started, the gun wear put back, swaps back to her melee weapon made, dropped and waiting, the visits to the target after an assigned string (and how many found no spot), the rounds counted on target, for bow strings (round AR1) the draws and draws let down, the arrows registered, the landings guarded (and how many on target), the arrows collected, despawned, picked up by a player and out in the world now, a warning when the no-damage guard is not on `ItemActionAttack.Hit`, and why bouts ended). `practice` [READ] [HOST]: those lines, each live bout (who, why it started, the target, her spot and how far out, walking, at the spot or at the target after her string, rounds fired, and for a string of an assignment the rounds on target), who would practice next (the lowest Shooting first; one whose bout ended unfired today goes last and is marked so) and why each other resident can't, and whether Target practice can be called. `practice <member>` [CHEAT] [HOST]: a bout for her now at the first free target, her free test and the day's automatic bouts skipped (the target, her spot and her leash still count). `practice stop [<member>]` [CHEAT] [HOST]: ends every live bout, or hers (one that fired still pays; a string of a range assignment ends too, and her assignment sends her again: `sc facility train stop` ends it). `practice reset` [CHEAT] [HOST]: clears today's Target practice, so the button works again.
Example: `sc facility practice Ana`

### `sc facility area <lounge|kitchen|infirmary|gym|range> [show|reset]` (round BX1)
`show` (the default) [READ]: the facility's area - set by hand (its corners, its size) or the default square (the radius and how far up or down of the best anchor) - its edit counter and the caps (`FacilityAreaMaxSide` across, `FacilityAreaMaxHeight` tall); then the area that applies now, the level it allows (or "no anchor inside, so level 0" for an area set by hand with no seat, working stove, medical cabinet, gym equipment or target in it), the pieces inside, and the ones outside ("outside its area" for an area set by hand, "too far" for the square). `reset` [CHEAT]: deletes the area set by hand, as the editor's Reset does (the default square comes back; the edit counter goes up, so an editor open on it is refused), saves, and shows it. The latrine and recreation have no area (recreation uses the lounge's). `sc facility` (list) says "area set by hand" on a facility's line when it has one, and "outside its area" for its pieces outside it.
Example: `sc facility area lounge`, `sc facility area kitchen reset`

### `sc area <roam|safe> [show|reset]` [HOST] (rounds RA1 and SA1)
`show` (the default) [READ]: the area set by hand (its corners and size) or `none set` (the roam area: roaming uses the whole zone), its edit counter, the kind's caps (the roam area: the zone's longer side across and 32 tall; the safe area: 32 across and 12 tall) and the zone's rectangle; for the safe area, how many members are under the safe area order. `reset` [CHEAT]: removes the area as the editor's Reset does (one more edit, so an editor open elsewhere is refused) and saves; for the safe area it also gives All clear to everyone under the order. On a client it says `host only, in a world`.
Example: `sc area roam`, `sc area safe reset`

### `sc safe [all | clear | <id|name> [off]]` [HOST] (round SA1)
Alone [READ]: the safe area (its corners and size, or `none set`), how many are under the order, and each member: `ORDERED`, `not taken (why)` (a guard on watch, anyone not at home) or `not ordered`, with her line from `sc retreat` or `not loaded`. `all` [CHEAT]: Everyone to the safe area, as the Members tab's button (refused with no safe area, or with nobody at home to send); `clear` [CHEAT]: All clear for everyone; `<id|name>` [CHEAT]: the order for that member, `off` her All clear. The listing follows.
Example: `sc safe`, `sc safe all`, `sc safe Ana off`, `sc safe clear`

### `sc facility train [stop [<member>]]` (round AS1)
`facility train` [READ] [HOST]: this session's counts (sessions started, done, stopped and ended early, strings fired, rounds refunded, for bow sessions (round AR1) the arrows handed out, taken back at the end and not back, the points taken off refunds for them and the points refunded, the gym's clips played and not, swings at a bag, whether the clips are bound, and why sessions ended), whether the Gym's and the Range's Assign can be used now and why not, the daily cap, and each member training: at the gym what she trains, the piece and where, the time trained of the session's (round FT2: real milliseconds of play, where they were world ticks), the minutes left, the time toward its deadline (twice its length), the XP so far, at the piece or not and PAUSED (danger); at the range the target, the rounds fired, bought and handed out, the strings (and the seconds since the last: the stall's clock), the last string's hits, the ammo and its price, and whether a string is live; with a bow or a crossbow (round AR1) the target, the time trained of the session's (real ms), the minutes left and the time of the string on now (it counts at its end, by its arrows fired), the seconds since her last string, the arrows fired, handed out, lost at the target, picked up by a player, out (and how many more the session can hand out), owed to her, the strings, the last string's hits, the arrow, the points paid and the unused share now (less the worth of the arrows out she no longer has at the end), the XP so far, her arrows in the world, whether a string is live and PAUSED (danger); each with her `train=` value. `facility train stop [<member>]` [CHEAT] [HOST]: stops every session, or hers, as the tab's Assign does (paid for what was done; a range assignment's rounds never handed out go back to the open bundle; a bow session's unused share goes back less the worth of its arrows she no longer has).
Example: `sc facility train`, `sc facility train stop Ana`

### `sc route [<id|name> [x y z]]` [READ] [HOST] (round PF1)
`route` alone: this session's counts (her route requests watched, short routes dropped, waits, placed, given up, routes diagnosed, routes off the path grid and not judged, walks toward a piece dropped, stale waits dropped, waiting now). `route <id|name> [x y z]`: the routes between a loaded member and a spot - the block `x y z` (where she would stand: the block above its floor), or with no coordinates her training spot now (her gym spot, or her range spot, or the spot at her target during a string's visit, or a cleaner's spot at her latrine, or a walking patient's floor beside her infirmary bed). Three routes are planned at once, as the game would plan them for her: her own route there (complete, partial or none, its length, where it ends against the spot - "reaches the spot" or how far short and where - and its waypoints: the cells where it turns or changes height, `^1.0` / `v2.0` marking a step up or down); her own route back from the spot to her (the same, plus the first step on it higher than the game's climb limit of 1.51 m, and, walked her way, the first step she has no usable link for: no link that way, only a link back, a blocked face, a tag she may not use, a thin barrier the NPC framework refuses, or a remembered gap of her base); and the game's own route there without the NPC framework's path rules and SC's remembered gaps. Last, her base's remembered gaps (as `sc stuck`) and whether she and the spot lie on one path graph: the game builds its path grid about 76 m across around each player, and a route off it ends at the grid's edge, so it is not judged (she walks it as before). Hers short with the game's own reaching the spot points at those rules; both short with the way back complete points at a missing link on her way (0-XNPCCore's own `sdcspath x y z [r]` dumps the links around a cell). When a training walk's route stops short, or a patient gives up her walk to her bed, the log gets one `route:` line with the way back and the game's own route (see README section 4, Training on assignment).
Example: `sc route`, `sc route Ana`, `sc route Ana 120 34 -56`

### `sc facility upkeep [list | pay | stop <x> | repair <x>]` [HOST] and `sc facility prices` [READ] (round FB1)
`upkeep` (or `upkeep list`) [READ]: the settings (`FacilityUpkeep`, `WaterUpkeep`, the Materials a repair takes), the
stockpile's Materials and the order of payment; each room (kitchen, infirmary, lounge, gym, range) with its pieces level
(the level its pieces give, powered or not, up to the level bought: its upkeep's level), the level that works now and its
upkeep a day, or `STOPPED (owes nothing; only Repair starts it)`; each well and dew collector the
scan lists, by position, with its level, its water and its upkeep a day, or `STOPPED (no water, owes nothing)`; and the
totals: the rooms' and the water sources' upkeep a day, how many are stopped, and the water made a day.
`upkeep pay` [CHEAT]: runs the day's upkeep now, as the rollover does (it pays what the stockpile can, stops the rest and
tells the community; it does not check whether today's upkeep was paid already), and prints what it did. To test a stop,
empty the stockpile's Materials first: `sc give mats -9999`. `upkeep stop <x>` [CHEAT]: stops a room (`kitchen`,
`infirmary`, `lounge`, `gym`, `range`; one that owes no upkeep, at level 1 or taken down, says so and is not stopped),
every well and dew collector that pays upkeep (`water`) or all of them (`all`), with no message; `upkeep repair <x>`
[CHEAT]: repairs them, free. Each prints the listing after it. On a client it says `host only`.
`prices` [READ]: whether Influence is on (off: everything is free), the price table (`FacilityActionInfluence`), then
every button on the Facilities tab now: its row, its id, the price id it pays (`free` for Repair) and its price; then
(fix F1) the Members tab's Call to work and a Watch Post's Assign guard with the price they pay (End work and Relieve
free), the well radial's Upgrade (free), and that a pick that stops someone is free; (fix F2) and that a craft order
given in a talk, which starts a work shift, is free.
Example: `sc give mats -9999`, `sc facility upkeep pay`, `sc facility upkeep`, `sc facility upkeep repair all`

### `sc farmboost [on | off]` [READ; `on` and `off`: CHEAT] (round FB3)
Boost Yields on the Farm plots row. Bare: the settings (`Boost Yields x2 for 35 Influence and 5 scFertilizer, once a day
with a gardener at home`, or `off`), the boosted day with `(never)`, `(pending)`, `(paid out)` or `(missed)` (a paused
community skipped the day's end that would have paid it) and today's day, tonight's rollover with the multiplier it pays
(food and medical before and after; "no medic at home" when the medical gets none), the gardener at home with her level,
the price, and whether the button is ready for you or why not (the bags are counted only for a player on this machine).
`on` [CHEAT]: boosts today for free (no fertilizer, no Influence, even with nothing to harvest), so tonight's rollover
pays it; `off` [CHEAT]: forgets the boost (pending, paid or missed). Both save and write a `farm: console` line to the
log. The rollover's own log line is `farm: Boost Yields of day D pays out at the rollover into day D+1: x2 -
food a -> b, medical c -> d`.
Example: `sc farmboost on`, `sc status` (its garden part says "(Boost Yields x2)"), `sc day`, `sc farmboost` (paid out)

### `sc facility tab` [READ]
The community window's Facilities tab as text: every entry in order with its status, its facts and its buttons (a dim one could not act now; "picks a resident" opens the member pick).
Round FB1: a button's label has its Influence price ("Prepare a feast (50)"), and a stopped room's row says Stopped with
Repair in its Upgrade's place.

### `sc value <item>` [READ]
What one piece of an item is worth at the packing station (round pv1): the game's price and bundle size, the points a
piece now (the price divided by the bundle size: wood is priced 25 for 50, so 0.5) and before round pv1 (the whole price),
any `ValueOverrides` entry, what it packs as and how many pieces make one unit (before Craftsmanship lowers it). The item
name is not case sensitive. Any player can use `scl value <item>` (section 16), which reads their own game.
Round BS1: for an SC bundle item it also says its size and resource, the units it holds by this world's sizes (its
`BundleUnits<Resource>` value, and whether that is the default: 3,5,7, luxuries 2,3,4),
the points packing that many units takes (before
Craftsmanship), and what a Take hands out: one small bundle, its units and (with Influence on) its cost.
Examples: `sc value resourceClayLump`, `sc value scBundleFoodMedium`

### `sc drinks [on|off]`
Prints the round-of-drinks state (cost, morale, whether you can pour now). `on` pours one free and marks today; `off` ends it and allows another today. [CHEAT for on/off]
Example: `sc drinks on`

### `sc recreation [<game|pool|cards> <on|off>]` (round LG1)
Prints what recreation sees: the consoles in the lounge's room and how many are beside a lit TV, the pool tables, the containers in the base holding Cards and Board Games (or "not looked yet"), its morale against the cap, and each activity's state (round FT2: on, with the real minutes and seconds it has left of its length; ready; or why not), whether the real clock runs or is paused, and each member's real-time mood term (the pool winner's) with its time left. `on` starts that activity free of every rule (the pool's winner too) and marks today; `off` ends it and allows another today (round FT2: `pool off` also ends the winner's mood term). `sc facility` has the same counts under the recreation facility, and `sc facility pieces` lists the `console` and `pool` pieces. [READ; CHEAT for on/off]
Example: `sc recreation pool on`

### `sc sleep` [READ]
Sleeping at night (README section 4): whether `SleepAtNight` is on and whether it is bedtime now, or why not (daytime, too soon after dusk, a blood moon night, 0-XNPCCore's own routine switched off in its settings); this session's counts (put to bed, taken back, refused) with the last refusal; the home zone's beds and how many of them are within `SleepZoneHeight` of the land claim block in loaded chunks (only those count; with none, nobody at home goes to bed); then one line per member: `ASLEEP/leased` (in bed, or on the way to it) or `SC's own routine`, the reason when not (not a resident at home, on watch, on a work shift, following you, busy with you, not inside the home zone, not enough beds), and 0-XNPCCore's three routine values for a bug report. Members who are not loaded are listed as such; enclave people are not listed. Nothing is changed.
Example: `sc sleep`

### `sc downed [id|name]` [READ]
Downed members (0-XNPCCore 3.4.06's downed state): whether SC's part is on, the settings, the counters, and every member:
down, with the seconds left and the medic on the way (or nobody), or up, with whether a killing hit downs them and why; for
a medic, whether she can go. With a name: that member in full.

Example: `sc downed Kim`

### `sc down <id|name>` and `sc revive <id|name>` [HOST] [CHEAT]
Knocks a member down now, through 0-XNPCCore's own rules (a member it refuses says why), or revives a downed one. For
testing the timer, the marker, the messages and the medics.

Example: `sc down Kim`

### `sc chat` [READ]
Small talk and the evening campfire (README section 4, "Social life at home"): the settings; the clock (the hour, dusk, 0-XNPCCore's own evening and bedtime hours, and whether it is the evening now); the home's gathering window and its campfire; when the next conversation, the next one at a fire and the next walk-over roll may come, and the pairs who talked lately; this session's counts; what is happening now; then every resident and loaded enclave person: free, or why not, your distance, and whether you are in earshot (they talk only while you are 10 to 32 m away). Nothing is changed.
Example: `sc chat`

### `sc chat <a> <b> [force]` [CHEAT]
`<a>` says one of the small-talk lines to `<b>` now and `<b>` answers; both are a member's id or name (or an enclave person's name). The time between conversations, the pair's 10 minutes, how far apart they stand and how far you are are ignored, but both must be free (the reason is printed when one is not). `force` ignores that too, unless one is dead, downed, asleep or in a talk with you. The answer prints how each line is said: recorded, caption only, or Voice Control's.
Example: `sc chat Amy Dan`

### `sc chat meet <a> <b>` [CHEAT]
`<a>` walks over to `<b>` on her next walk about the base, and they talk when she gets there. She has to be roaming (by day) for the walk to come; the plan is dropped after 30 seconds otherwise.
Example: `sc chat meet Amy Dan`

### `sc chat gather [end]` [CHEAT]
A gathering at the home campfire now, for 3 minutes whatever the hour: every free resident walks to it. Needs a campfire inside the home zone. `end` sends everyone back to their routine.
Example: `sc chat gather`

### `sc chat lines [id|name]` [READ]
How many of the small-talk lines each member's voice has recorded (76 lines), and whether a caption can show for them.
Example: `sc chat lines Amy`

### `sc gestures` [READ]
Members' gestures (README section 16, "Gestures"): the settings; what played this session by kind and mood band, the
chatter gestures, the talk-gesture requests and the salutes kept off a talk; what was refused, by kind and reason; each
resident's band, the clip she is playing, when her next idle moment is due and how long she has stood still; each
player's homecoming, open or closed. `sc voice hello back on` opens a homecoming for you now. Nothing is changed.
Example: `sc gestures`

### `sc gesture why <id|name>` [READ]
Why a member would not gesture now, for a silent wave, an idle moment, a talk opener, the all clear and a chatter line:
free, or the reason, with the clips her mood would pick from; then her idle moment, the talk gap and her last gesture.
Example: `sc gesture why Amy`

### `sc gesture <id|name> <clip>` [CHEAT]
The member plays one clip of 0-XNPCCore's `Config/SdcsAnimClips.xml` now (`nod1`, `handwave1`, `cheer1`, ...), or the
answer says why 0-XNPCCore refused it.
Example: `sc gesture Amy handwave1`

### `sc traps [id|name]` [READ]
Members and traps (README section 3, Trust; `MemberTrapImmunity`): the setting; the trap hits refused on members this
session, by trap (spikes, barbed wire, blade trap, electric fence, dart trap, turret, land mine, other trap; at most one
per member and trap a second); how often a turret passed a member by and a member stepped on a mine without setting it
off; whether the dart and mine blast paths are wired (a game update can leave them vanilla, with an error in the log);
then each member a trap spared, with the last trap and when. With a body (an id or a name), whether it counts as a
member and why. It counts what this machine decided: on a client, `scl traps` shows the electric fences and darts that
client decided, and finds a name in the client's copy of the community. Nothing is changed.
Example: `sc traps Amy`

### `sc perks [id|name] [apply]` [READ; `apply`: CHEAT]
Weapon perks from the stars (README section 4): whether `MemberWeaponPerks` is on, 0-XNPCCore's perk list and rank cap,
then per member her Shooting and Fighting stars, the rank they give (1 at 3-4 stars, 2 at 5-6, 3 at 7) and the weapon
perks raised on her body (`not loaded` when she is not near). `apply` raises them again for that member now; ranks only
ever go up. Open her **Your progress** page (hold-E ring) to see them in game: "Pistols: Gunslinger 2".
Example: `sc perks Amy`

### `sc stamina [id|name]` [READ] (round N352)
Stamina from the stars (README section 4, with 0-XNPCCore 3.5.02): Cardio's max stamina a star (`StaminaMaxPerStar`), Fighting's
swing cost cut a star and its most (`MeleeStaminaCutPerStar`, `MeleeStaminaCutMax`), the raiders' Fighting and Cardio stars
by tier, and this session's counts (stamps, max changes, raiders rolled, and the times a cornered member's no-swing clock
waited for her breath instead of calling a fence). Then each loaded member, and every survivor or raider of SC's within
60 m of you, one line each; with an id or a name, that one only. A line shows her Fighting and Cardio stars and where they
come from (`member`, `stamped` for a stand-in, an enclave's or a band's person, `profile` for a stranger, `raider`), her
stamina now and its max (with the base max and SCore's first max), whether `buffSCStamina` is on, the max it adds, the
cut against its target, each melee class perk she has with its own cut and what SC adds over it (for the normal swing and
for the power swing, which the perk cuts twice), and the melee weapon in her hand with what a swing and a power swing
cost now and bare (no perk, no buff) - `WINDED` when she has less than a swing costs, and a note when a swing costs more
than her whole bar. On a client the server
answers (stamina is the server's).
Example: `sc stamina Amy`

### `sc party` [READ]
The party cap (README section 7): your members following you (and enlisted enclave people) against `MaxFollowers`, and
0-XNPCCore's party - everyone following you, companions you hired and pay as well as members - against its party cap
(8), with how many times "Come with me." was refused for it this session.
Example: `sc party`

### `sc traits [sim [n] | <id|name>]` [READ]
Traits (README section 4). Alone: every trait with its keys, the share of new survivors who get it and what it does
("(coming later)" when it waits for a facility not built yet), the pairs that never come together, the hidden-trait
settings, the counters, and each member's traits. A hidden trait is marked `[hidden]` in the table and `(hidden)` or
`(revealed)` in the lists - this console shows them, so using it spoils the surprise. `sim [n]`: rolls `n` trait sets (1000
if left out) as new survivors get them, with the hidden pass at the join, and counts any clashing pair (it should always say
0). With a member: her traits and what each does for her now, and her hidden traits' state.
Example: `sc traits sim 5000`

### `sc traits <id|name> set <trait> [trait ...] [force]` [CHEAT]
Replaces a member's traits, for testing the new ones on someone you already have (survivors keep the traits they were
recruited with). `add <trait>` and `remove <trait>` change one. A clashing pair, or Squeamish on a Medicine member, is
refused unless you add `force`. Up to 5 traits; the card shows the first 3. Trait names as in `sc traits`
(`SteadyHands`, `NightOwl`...).
Example: `sc traits Amy set SteadyHands Haggler`

### `sc traits hidden` [READ]
Hidden traits (README section 4): the settings, the counters, and every member who has one - whether it is learned yet,
her join day and Bond against the days and Bond that reveal it, and what her hidden trait has done so far. Spoils the
surprise.
Example: `sc traits hidden`

### `sc traits <id|name> reveal [trait]` [CHEAT]
Reveals a member's hidden trait now (all of hers without a name), with the message and the line in the recent days, as if
she had given it away. `conceal <trait>` hides a learned one again, for testing. `steal`, `drink` and `outburst` make her
hidden trait's daily behavior happen at once, whatever the chance, the day or her mood (an outburst needs another resident
at home). A hidden trait given with `add` starts unlearned.
Example: `sc traits Amy reveal`

### `sc spec [sim [n] | <id|name>]` [READ]
Life skills (README section 4). Alone: all thirteen with their roll weight, the share of new survivors who get it, the
title and what it does, then the settings and counters. `sim [n]`: rolls `n` new survivors and shows each life skill's
share, and how many squeamish ones got Medicine (always 0). With a member: her life skill, stars and what it does now -
her repair tier, the bundle share, the barter terms, the number of scouting sites or the drinks bonus.
Example: `sc spec Amy`

### `sc spec <id|name> set <Specialty> [stars] [force]` [CHEAT]
Gives a member a life skill, and with a number 1-7 also that many stars. Medicine on a squeamish member is refused unless
you add `force` (she still won't act as a medic).
Example: `sc spec Amy set Construction 5`

### `sc scan` [READ]
Re-counts beds, facilities and crops in the home zone now and prints the timing.

### `sc settled [x z]` [READ]
Whether the area around a spot (default: the player SC reasons from) counts as loaded and settled - what holds enclave
people, bands on the road, sieges and supply runners back - and if not, why, naming the chunk. It also says which rule
applies: near the host's own player colliders are required, near a player on another machine (a dedicated server, or a
client on a listen host) they are not.

## 2. Resources and morale

### `sc give <food|meds|ammo|mats|fuel|water|luxury> <n>` [CHEAT]
Adds `n` to that resource (negative takes). Prints the new value.
Example: `sc give water 20`

### `sc barter <give> <get>` [CHEAT]
Does the radio barter trade once and ignores the once-a-day wait.
Example: `sc barter food ammo`

### `sc scout <food|meds|ammo|mats|fuel>` [CHEAT]
Does the radio scouting once and ignores the once-a-day wait.
Example: `sc scout meds`

### `sc meds` [READ]
Members' medical restock (round md1) and healing (rounds k2, k2b): the setting and its keys (`MedsResupply...`), the healing line (`MedicSafeDistance`, `MedicMaxWait`, `HealBackOff`, `Regen...`, the health regenerated this session), the mix as this world resolved it, the stockpile's Meds with the reserve kept for tonight's injured and what is left to spare, today's restocks, the `meds-*` counters, and one line per loaded member: her heal items (first aid kits plus first aid bandages, window and bag), cloth bandages, her last restock and the next one allowed at home, DUE (or DUE - an EMERGENCY) or why not, her health and her regeneration; then round k2b's back-off-to-heal totals and its `heal-*` counters.

### `sc meds <id|name>` [READ]
One member's every check: what she carries, the thresholds and whether an emergency restock applies now, the cooldown with the world times, whether her window or a trade is open, the top-up she would get, the stockpile and its reserve, the verdict at home and before a run, her health with any wait to use an item, round k2b's back-off to heal (whether she may back off, BACKING OFF TO HEAL to a point, HEALS NOW and why, CLEAR, her last one), and her regeneration.
Example: `sc meds Gina`

### `sc meds <id|name> give` [CHEAT]
A test shortcut: restocks her now for 1 Meds, ignoring the cooldown, the thresholds and `MedsResupply`. The stockpile, its reserve, her open window and her pack still apply, and it starts her cooldown like any restock. Counters (in `sc meds` and `sc xnpc`): `meds-restock`, `meds-restock-run`, `meds-restock-console`, `meds-refused-empty`, `meds-refused-reserve`, `meds-refused-full`, `meds-refused-nothing`, `meds-refused-mix`, `meds-held-window`, `meds-held-use`, `meds-cooldown`, `meds-place-failed`; at home each outcome is counted once per episode, not at every 5 s check. Round k2 adds `meds-restock-emergency`, `meds-emergency-cooldown`, `meds-use-held-reach`, `meds-use-desperate`, `meds-regen-started` and `meds-regen-capped`. Round k2b adds `heal-backoff` (she began backing off to heal), `heal-backoff-clear` (she got clear), `heal-backoff-unreached` (a point she could not reach), `heal-now-cornered` (no room to back off), `heal-now-gained` (the enemy kept up with her), `heal-now-timeout` (held `MedicMaxWait` without getting clear), `heal-now-shelter` and `heal-now-post` (in her shelter room, or on watch or told to stay: at once), and in `sc xnpc` `x5-heal-backoff-no-swap` (a weapon swap held while she backs off).
Example: `sc meds Gina give`

### `sc bond` [READ]
Members' Bond (README section 4): the settings, the counters, the followers' drink top-ups, then one line per member: her
Bond, her mood and the "Trust / Feels" words 0-XNPCCore's Progress page shows for her.

### `sc bond <id|name>` [READ]
One member in full: her Bond and what it adds to her mood, the kills on her that gave Bond today (3 a day at most), her
mood, whether she threatens to leave, the Progress
words with the numbers behind them, events still waiting, this session's Bond events (newest first), the gift points
0-XNPCCore counted for her today (6 at most), and your own 0-XNPCCore trust and affinity, which members never move.
Voice Control's `vc standing` shows the same lines for a member.
Example: `sc bond Amy`

### `sc bond <id|name> add <n>`, `set <n>` and `event <gift [points]|revive|bloodmoon|down|kill>` [CHEAT]
Change her Bond, or give her what a real event would (a gift: 3 points unless you give a number). It is written within a
second and never goes past +-15.
Example: `sc bond Amy event revive`

### `sc bond decay` [CHEAT]
One day's fade now: every member's Bond 1 toward 0.

### `sc influence` [READ]
Influence (players earn it and spend it; README section 5): the balances of the community this console acts in
(`sc community use <id>` picks one; else your own, else community 0). It shows whether Influence is on, the starting grant (once
per player per world: how many have had it), what the spends cost, and the shared pool if `InfluenceShared` has one. Then one line per player with an entry: the balance, whether the starting grant was
given, and whether they are in the community now (a leaver's balance is kept there). Its players with no entry yet (the owner,
the players it lists and those online in it) are listed too, with whether their starting grant is still due or was given in this
world before. Also `sc influence list`.

### `sc influence [player] <player>` [READ]
What the player spends from now (their own balance, or the community's shared pool), and their balance in every community that
holds one: admins see them all. The player is a name or entity id of someone online, the name of a player who has a balance, or a
platform id (`Steam_...`, `EOS_...`) the server knows; an exact name beats a part of one. Put `player` first for a player named
`log` or `list` (`sc influence player log`).
Example: `sc influence Amy`

### `sc influence [player] <player> add <n>` and `set <n>` [CHEAT]
Changes the player's balance in the community this console uses when `sc community use` named one, else the one they are in. In
their own community: what they spend from, their starting grant settled first, so `set` is final. In a community they are not in:
only the balance kept there for them changes (no starting grant, never the shared pool); with none kept there it is refused. A
balance never goes below 0: an `add` that would take more than is there is refused (it says how much is missing), and `set 0`
empties it. A balance never passes 1,000,000,000.
Example: `sc influence Amy add 25`

### `sc influence log [player]` [READ]
This session's changes (at most `InfluenceHistory` per player): one player's, in every community, or every player's in the
console's community. Each line has the day, the community, the change, the reason and the balance after. Round IN2: each earn
is a line with its reason (a request, a favor, a rescue, the stipend's day; the Leadership bonus and anything
past `InfluenceDailyCap` are noted in it). Round IN3: each spend too (a bundle taken, a refund, a radio call, a member's gear
change with her score before and after and what she joined with). Round IN5: each special kill too ("killed a Screamer
(zombieScreamerFeral)", or "their follower Mia killed ...").

### `sc influence kills [class]` [READ]
Round IN5: what killing special zombies pays (README section 5). Bare: `InfluenceKills` as the server reads it (how many
entries, the range, any entry it skipped, whether a follower's kill pays the player, round IN5b's window for one that blows itself
up), this session's counts (listed kills seen, credited - how many through the fatal hit with no killer named and how many blew
themselves up - paid, and how many hurt specials are tracked), then one line per entry with its amount and the entity classes of this game it pays for (variants and children
through their extends lines), or that this game has none (another mod's zombie, not installed). With a class: what a kill of it
pays, the entry that decides, its extends chain, and how the kill reads in a player's history. Put `player` first for a player
named `kills` (`sc influence player kills`).
Example: `sc influence kills zombieScreamerRadiated`

(`sc morale`, `sc drinks` and `sc day` are in section 1.)

## 3. Recruiting and trust

See `sc recruit`, `sc trust`, `sc spawn` (strangers to recruit) and `sc look`, all above or in section 13.

### `sc names` [READ]

Streamer names (README section 3: your viewers' names from a text file for the new survivors SC makes). Prints whether
the feature is on (`StreamerNames`) and for whom (`StreamerNamesFor`), the names file's full path, how many names it holds
(for a woman, for a man, for anyone, and the lines skipped or cut), how many were given in this save and how many are
left, this session's counts (given; returned to the list because their NPC left the world without being met; on NPCs in
the world now; kept their own name because they were loaded from the save or known to SC; placed back from an item; not
for this setting; no fitting name left) and the last names given or returned, with the NPC's class, kind and entity id.
With 0-XNPCCore 3.4.07 a last line counts the new survivors whose first name was checked against the names in use, how many
were renamed off a taken name (with the last few: `old -> new`), and the creator-face names left alone because taken.
Not to be confused with `sc enclave names` (sample enclave group names).

### `sc names reload` [READ]

Reads the names file again now and prints its summary. You rarely need it: SC reads the file again by itself whenever it
has changed, the next time a name is needed.

### `sc names test [n] [male|female]` [READ]

The next `n` names (default 5, at most 100) a woman and a man would get, in order, without giving them out. `male` or
`female` shows one side only. Works with the feature off too, to check a list before a stream.

### `sc names reset` [HOST] [CHEAT]

Clears the save's record of the names given out, so every name on the list can be given again in this save (for
testing). NPCs that already have a name from the list keep it, and their names no longer go back on the list when they
leave the world.

## 4. Runs and runners

### `sc run <id|name> <food|water|meds|ammo|mats|fuel>` [CHEAT]
Sends a member on a supply run for that resource. Prints the destination and expected yield, or why it was refused.
Example: `sc run Dana ammo`

### `sc run <id|name> mine|clay` [CHEAT]
Sends a member on a **mining run** (round 33c, 3.4): `mine` for stone and ore, `clay` to dig clay (aliases: `mining`, `ore`,
`dig`). They need a mining tool (a pickaxe, the stone axe, an auger) or a shovel. Prints the tool they take (item, tier,
and where it is: toolbelt, bag, inventory or work kit), the natural spot and its distance (or "on a hidden run"), and what
a whole run would bring, item by item. Refused: the reason key and its line, and the tool it found, if any.
Example: `sc run Dana mine`

### `sc run <id|name> recall|home|skip|offline|hurt [share]` [CHEAT]
Drives a **physical** run (tests): `recall` turns them home; `home` forces them to the gate now (the run's dice may kill them); `skip` ends the current leg now; `offline` takes the body offline; `hurt [share]` (round r2) sets their body's health to that share of its max (0.01-1, default 0.3; their body must be in the world) and says what follows - with nothing to heal with, at or below `RunHomeBelowHealth` on the way out or at the site, they give the job up and head home about 2 s later. On someone walking to or from an outpost (they are driven like a runner when their body walks): `recall` turns them back, `skip` and `offline` work, `home` brings in only one waiting at the edge of the base (on the way it points you to `sc outpost skip`), and `hurt` says they keep walking.
Example: `sc run Dana skip`, `sc run Dana hurt 0.25`

### `sc run <id|name> clear [a|b|stop]` and `sc run <id|name> why` [CHEAT] / [READ]
Round RC1 (3.4). `clear` starts a runner's site clear now (her body must be at her site in the world): the route the rules
pick (A: 0-XNPCCore's building clear with her as her own anchor; B: its loot-here mode, loot only), or the one given (`a`,
`b`); she first walks inside the POI's box if she stands outside it. `clear stop` ends it for this visit. `why` prints every
rule now: whether she would start and why not (a player's quest for the POI, a trader area, an enclave's or a band's POI,
one of your outposts, pinned, hurt, Route A off, ...), her site state (clearing or looting with rooms, kills and the value
looted so far), whether Route A is patched, her loot ledger and the feature's counters.
Example: `sc run Dana clear`, `sc run Dana clear b`, `sc run Dana why`

### `sc runners` [READ]
Lists who is out, their leg and distance, and the physical-run settings. A mining runner's line adds the job, the tool and
its tier factor, the spot's biome and sub-biome, and the haul they carry. Round r2: a runner in the world also shows her
health, whether she has a way to heal ("NOTHING TO HEAL WITH"), the share she gives the job up at, "would flee" (a coward,
or badly hurt with nothing to heal with), how long she has been too hurt for the job, a run she gave up hurt ("GAVE THE JOB
UP HURT"), and a walk held by ("WALK HELD by") or routed round ("going round") a threat she would run from. Then: every haul still waiting to be put away
(whose, and what), and the mining runs' counters (sent, refused for no tool, hauls to the crates and to inventories).
Round RC1: a supply runner at her site also shows her site state (`site: CLEARING (route A, rooms 2/5, kills 3, looted 40
points ...)`, `LOOTING (route B ...)`, `not clearing (a trader area)`, ...) and the loot she carries; then every member's site
loot still to put away, and the site clear's settings, Route A's patch state and its counters.
Round RD2: a runner with a lent car adds the car's state (`car Driving (...)`: walking to it, driving, parked by the site,
off the world with the runner, being put back beside them, or on its way home), where it is with its fuel and health, and
what SC holds while it is off the world. Then a `run cars` line: the settings, whether 0-XNPCCore's drive is bound, this
session's counts (offered, fuel refusals, drives, arrivals, faults, wrecks, checkouts, placed, saved, deduped, adopted)
and the latest `[rd2]` lines.

### `sc distress <id|name>` [CHEAT]
Forces a radio distress call from a member on a run (a physical run must be at the site). Refuses if there is no POI in range or no radio online.
Example: `sc distress Dana`

## 5. Jobs, work and crafting

There is no `jobs` or `work` subcommand. Crafting and work shifts are under `craft`; stuck-NPC counters are in `sc xnpc`; the cure for a stuck resident is `sc repost`. `sc stuck [list | clear]` (round nv1, host only) lists the low gaps residents are kept out of (and the spots noted once), or drops them all so a passage closed by mistake opens at once; `sc stuck walls [meters]` (round PT1, host only) shows the walls in each community's home zone - the store-window frames and the shut doors its members may not open, which their routes go round - and lists the wall cells within that many meters of you (8 by default), nearest first; `sc route` (section 1) shows a resident's routes to her training spot.

### `sc craft` [READ]
Crafting on/off, work shifts on/off, hook counters, XP saves, work and book summaries.

### `sc craft table` [READ]
Crafting levels by star count for every specialty.

### `sc craft station [radius]` [READ]
The nearest workstation within 8 m (or the radius): its queue (whose craft each is, and whether the next one has room in the output), its output, the finished crafts not yet paid (whose, and who pays them), what a member has waiting in your open window for a full output, and your own craft counters (vanilla's items crafted and `_craftCount_`, and any craft counters or craft XP another mod keeps), which a member's crafts never move.
Example: `sc craft station`

### `sc craft <id|name>` [READ]
One member: specialty, stars, XP, which progression skills they have against what their stars want, which recipes they can make, their roles, their work shift and this session's craft counts.
Example: `sc craft Dana`

### `sc craft <id|name> spec <Specialty>` [CHEAT]
Changes the member's specialty (Medicine, Cooking, Mechanics, Gardening, Chemistry, Craftsmanship). Test aid.
Example: `sc craft Dana spec Cooking`

### `sc craft <id|name> end`
Ends the member's work shift now.

## 6. Defense: base attacks, sieges, noise, watch, towers

### `sc noise [add <n> | clear]`
Prints the base noise and attention breakdown and the attack state. `add` adds event noise (it fades); `clear` zeroes event noise. [CHEAT for add/clear]
Example: `sc noise add 20`

### `sc attention <0-100>` [CHEAT]
Sets the dead's attention. At 100 a horde is called once you are home.
Example: `sc attention 100`

### `sc attack [now] [size]` [CHEAT]
Calls a horde on the home base regardless of attention, gap or blood moon. It arrives 1-2 game hours later; `now` brings it at once; `size` sets the horde size. If you are far from the claim the defenders fight it without you.
Example: `sc attack now 12`

### `sc attack status` [READ]
The open attack and what the next call waits for.

### `sc attack end` [DESTRUCTIVE]
Despawns the attackers and closes the attack with no result recorded.

### `sc attack settle [held|damaged|overrun]` [CHEAT]
Ends the open attack now as a fight without the player: on the defense rating, or forced to the outcome you name. Members can die (the log line "base attack without the player" has the rolls).

### `sc defense [horde]` (alias `defence`) [READ]
The defense rating term by term against the open attack's horde (or the number you give, or the next one's usual size), the odds of a fight without you and the highest death risk.
Example: `sc defense 15`

### `sc siege [held|damaged|overrun]` [HOST] [CHEAT]
Runs the blood-moon siege now as if a blood moon passed with you away. Settled on the defense rating, or forced to the outcome you name. Members can die.
Example: `sc siege overrun`

### `sc watch [list]` [HOST] [READ]
Lists Watch posts (by number), guards, hours left, who is resting.

### `sc watch assign <post> <member>` [HOST] [CHEAT]
Puts a member on a shift at a post, with the same rules as the radial menu (ammo, rest, room). A post is its list number or `x,y,z` (no spaces).
Example: `sc watch assign 1 Dana`

### `sc watch relieve <post|member>`, `sc watch end <post|member>`, `sc watch place <post|member>` [HOST]
`relieve`: ends the shift early, no rest. `end`: ends it as if its hours ran out (rest applies). `place`: puts the guard on the post now. Needs the guard loaded.

### `sc watch rest <member> [clear]` [HOST]
Shows the member's rest left; `clear` lets them take a watch at once.

### `sc watch scan` [HOST]
Re-scans the zone's loaded chunks against the post list, then prints the list.

### `sc watch fatigue` [HOST] [READ]
Watch fatigue: for each guard, each member resting after a watch and each night person, the hours on watch and the mood term (tired, or enjoying a night watch), and whether it is dark now.

### `sc lightsout [on|off]` [HOST]
Prints Lights out's state, whether it can be ordered now and why not, dusk and dawn, and every generator in the home zone (on or off, its fuel, whether Lights out switched it off). `on` orders it now at any hour (until the next dawn) [CHEAT]; `off` ends it now, as the window's Lights on does.
Example: `sc lightsout on`

### `sc tower [info]` [READ]
Describes the Guard Tower prefab (size, anchor, Watch post, blocks).

### `sc tower check [rot]` [READ]
Look at the ground where the tower should stand; says whether the kit would fit there. `rot` is 0-3 (default: facing as if placed from where you stand).

### `sc tower stamp [rot]` [HOST] [DESTRUCTIVE]
Same as `check`, then **builds the tower at once** (no kit used). Overwrites blocks in the footprint. Back up first.

### `sc tower repaint [radius]` [HOST]
Gives towers built before the paint fix (2026-11-18) their old wood paint back: every block within `radius` of you
(default 16, 1-64) that still carries the old tower paint. Faces you painted yourself keep your paint. Blocks in
chunks that aren't loaded are skipped.
Example: `sc tower repaint`

## 7. Radio

### `sc radio` [READ]
The radios of the community you act for (its home's land claim and its outposts'), each with its power and what it is wired to, the handheld radio state, each runner's radio talk, queue and counters, how the horde warnings would be heard now (who is on watch, in person or on the radio), and whether an enclave's message would be heard aloud now (and who speaks for the nearest group).

### `sc radio give <member>` [CHEAT]
Puts a handheld radio in the member's inventory.
Example: `sc radio give Dana`

### `sc radio talk <member> <out|arrived|found|empty|trouble|home|near|recall>` [CHEAT]
Makes the member say that radio moment now (as a runner would).
Example: `sc radio talk Dana trouble`

### `sc radio attacked <member> [force]` [CHEAT]
The member's call for help as if a zombie had just hurt them. `force` ignores the rules.

### `sc radio horde <gather|spotted|clear|call|arrived|held|damaged|overrun> [side] [member] [force]` [CHEAT]
Says a horde warning now, in the speaker's own voice, the way the moment would (no horde needed, and the attack's once-only marks are left alone). `gather`, `spotted` and `clear` are the guard on watch at home: in person within 30 m, else on the radio if you carry a handheld and the guard has one or the home's land claim has power; they also show their message. `call`, `arrived`, `held`, `damaged` and `overrun` are the radio from home: they need power on the home's land claim and your handheld, and only speak (their messages carry the attack's numbers). `side` is north, northeast ... northwest (or n, ne ...; default the open attack's side, else a random one). `member` defaults to the one the rules pick: at home the guard on watch, away the guard on watch, else someone at home. `force` ignores HordeVoiceLines, your handheld, the guard's radio and the power at home.
Example: `sc radio horde gather northeast`, `sc radio horde held Dana force`

### `sc radio enc <moment> [id] [force]` [CHEAT]
Shows the message an enclave or a drifter band would give you, and says its line now the way the real moment would:
in person when the speaker stands within 30 m of you, else on the radio only while you carry a handheld radio or stand
within 30 m of your home's or an outpost's land claim with power. Then it tells you what happened, and
why when nothing was heard.
Nothing else happens (no request, siege, move or join).
- `<moment>`: `fighter`, `drop` and `fail` (an ally's answers to a radio call), `hello` (their fighter's hello: the one
  of theirs with you, else their speaker), `demand`, `paid` and `refused` (a raider enclave), `move`, `movelost` and
  `movenest` (a group moving), `join` and `joinfollow` (a leader as their whole group joins), `thanks` and `bandjoin`
  (drifters), and `offer`, `siege` and `hurry` (the siege's call again at half time).
- `[id]`: the enclave (for `thanks` and `bandjoin`, the band). Default: the nearest group with somebody to speak (a
  hostile one for `demand`, `paid` and `refused`), the nearest drifter band.
- `force` ignores `EnclaveVoiceLines` and the radio rule.
`sc radio` shows whether you would hear the radio right now and who speaks for the nearest group.
Example: `sc radio enc fighter`, `sc radio enc demand 7 force`

### `sc mil` (also `sc military`, `sc mil status`) [READ] [HOST] (round MIL1)
GRANITE, the military unit on the radio's Military tab, for the community you act for (`sc community use` picks another):
whether `Military` is on, the level (round MIL2: `level 2 (Recognized)`) and the reputation, the points the next level
starts at (or "the top"), "the start value" while the community has never gained any, and the levels setting
(`levels from 100,300,500`); today's passive gains against the daily cap, the freeze (the hours left while the channel is
closed), the clocks (the air drop and supply drops: ready, or the hours left), each drop on its way (what, for whom, when
it is due or how long it has been looking for open ground, the Influence charged and in which community), the counters
(`drops`: aimed crates landed; round MIL2: `contractsdone`, `contractsfailed`, `contractsabandoned`) and the settings.
Round MILv adds a `voice:` line: on or off, and whether GRANITE has made first contact with the community. Round MIL2
adds the contract board, as `sc mil contract list` shows it.
Round MIL1p: a drop whose plane is in the air says so, with the plane's entity and about how many seconds until it is
over the spot; the settings end with `plane=on` or `plane=off` (`MilitaryDropPlane`).
Round MILi adds an `intro` line: the military intro's stage for the community and whether GRANITE's contact is made (`sc
mil intro` for more); the settings end with `intro=on` or `intro=OFF` (`MilitaryIntro`).
Round MIL3: the clocks line adds the weapons and vehicles clocks; a weapon or vehicle drop on its way says its tier (and
the vehicle's item); the settings end with the weapon and vehicle drops' prices, levels, clocks, the ammo rule, the
default vehicle tier and the two exclude lists.
Round MIL4: the clocks line adds the recon and Overwatch clocks; the recon and Overwatch lines of `sc mil recon` and `sc
mil overwatch` follow; the settings end with recon's and Overwatch's prices, levels, clocks, minutes, radius, hours and
the Overwatch soldier's armor, rifle, melee, rounds and down rule.
Round MIL5: the clocks line adds the drone strike's; the lines of `sc mil drone` follow; the counters add `strikes`
(drone strikes gone off); the settings end with the drone strike's price, level, clock, range, player gap, damage,
radii, flight, particle and look.

### `sc mil rep <n | +n | -n>` [CHEAT] [HOST]
Sets the reputation (0 to the last `MilitaryLevels` number, 500 by default), or raises or lowers it, through the same
path as a real gain: the ledger line, the message to your community ("GRANITE: +5 reputation for an admin's command. Now
105." or the level change), the log and a save. It skips the daily cap of passive gains. The answer gives the points and
the level now.
Example: `sc mil rep 100` (level 2, Recognized, at the default levels), `sc mil rep +30`, `sc mil rep -50` (a level can
drop)

### `sc mil freeze [days | off]` [CHEAT] [HOST]
Closes GRANITE's channel to your community for `days` (1-30; default `MilitaryFreezeDays`, 3): every military request
is refused, the air drop too, and the tab shows "closed". `off` (or `0`) opens it again. Nothing else closes it in this
version.

### `sc mil clocks reset` [CHEAT] [HOST]
Makes the air drop and GRANITE's supply, weapon and vehicle drops ready again for your community (it clears `radiodrop=`
and `milclock=`). Round MIL4: recon and Overwatch too.
Round MIL5: the drone strike too.

### `sc mil drop <standard | supplies [food|water|meds|ammo|mats|fuel|luxury] | weapon <1-3> | vehicle <item>>` [CHEAT] [HOST]
A forced aimed drop to you: free, no clock set, at any level (Military must be on). It is due at once and comes down 20
to 50 m from you as soon as there is open ground there, from GRANITE's plane while `MilitaryDropPlane` is on (a supply
crate holds two Large bundles of the resource; `supplies` alone is food). If none is found in 5 real minutes it fails
like a real call (nothing to give back). Needs you in the world: not from a dedicated server's own console.
Round MIL3: `weapon <1-3>` - a weapon drop of that tier (one gun rolled as it lands, with its ammo; the quality by your
community's level); `vehicle <item>` - a vehicle drop of that vehicle item (its placeable's item name, as `sc mil
vehicles` lists it; only a vehicle GRANITE flies), with gas and two repair kits. The answer names the crate's class.
Example: `sc mil drop supplies ammo`, `sc mil drop weapon 3`, `sc mil drop vehicle vehicleHumveeplaceable` (a vehicle
mod's Humvee; the name is not case-sensitive)

### `sc mil vehicles` [READ] [HOST] (round MIL3)
Every vehicle item this machine knows (an item that places a vehicle) and what GRANITE makes of it, by the rule in the
README (section 20): first the vehicles GRANITE flies, by tier, each with its tier and where the tier came from (an
`scMilTier` tag, the item's own `T` tag, or `MilitaryVehicleDefaultTier`), its price and the level it opens at, its
vehicle and mod, why it is in (an engine part, or the `scMilDrop` tag) and its fuel tank; then the rest, each with why
not: `vanilla` (one of the game's own), `no engine part in vehicles.xml`, `tagged out (scMilNoDrop)`, `excluded by
item` or `excluded by mod <name>` (the two settings), or a missing vehicle or `vehicles.xml` entry. It lists the
server's vehicles, which decide what is flown (each player's tab builds the same list from the same mods). Run it after
installing a vehicle mod to see where its vehicles landed. The game's log also says once per game how many vehicles GRANITE can fly, and names any vehicle item
tagged `vengine` whose vehicle has no engine part. Round VS1: it starts with the vehicles on offer now (`sc mil
lineup`'s lines).
Example: `sc mil vehicles`

### `sc mil lineup [next | reset]` [READ; next, reset: CHEAT] [HOST] (round VS1)
The vehicles GRANITE offers now (README section 20: `MilitaryVehicleLineup` of each tier's, new every
`MilitaryVehicleRotationDays` days, the same for the whole world): a line with the settings, the period (the game day
less one, divided by the days), the test offset and the day they change, then a line per tier with its level, its
price, how many of its vehicles GRANITE flies and the ones on offer (item names). `next` moves the offer on one period
now, as if the days had passed (the offset lasts until the world is left; the clocks and the day are untouched), and
`reset` takes the offset away. Each player's radio shows the server's offer. A player whose vehicle is no longer on
offer is refused with "GRANITE's vehicle lineup has changed. Select a vehicle again." and their pick is dropped. `sc mil
drop vehicle <item>` ignores the offer.
Example: `sc mil lineup`, `sc mil lineup next`

### `sc mil fail` [CHEAT] [HOST]
Every drop on its way for your community fails now, as when no ground is found: the Influence goes back to whoever paid
and each clock goes back to what it was (unless it was changed since). Use it to test the refund.

### `sc mil recon` (also `sc mil recon status`) [READ] [HOST] (round MIL4)
GRANITE's recon flyover for the community you act for: whether one is up, round whom, the time left, how many hostiles
the first scan found (or the seconds until it) and how many it has marked; then the counters (flyovers called, bodies
marked and stale marks swept on the host, markers shown on this machine, flyovers in the world). The recon clock is in
`sc mil`.

### `sc mil recon start` / `sc mil recon stop` [CHEAT] [HOST]
`start`: a flyover round you now - free, no clock set, at any level, with no line from GRANITE (Military must be on). A
flyover already up for your community ends first. The first scan comes after 15 seconds, as in play, and the marks last
`MilitaryReconMinutes`. `stop`: your community's flyover ends now and its marks go. Needs you in the world.
Example: `sc mil recon start`

### `sc mil overwatch` (also `sc mil ow`, `sc mil overwatch status`) [READ] [HOST] (round MIL4)
GRANITE's Overwatch soldier for the community you act for: the loan's stage (on the way, with the caller, leaving), the
soldier's name and entity, who called them and the Influence paid, when their time is up, "lost" once GRANITE counted
them lost, how long they have been down, "(forced)" for one sent from the console; or "no loan" and the last soldier's
name (the next one never has it). Then the rifles the rule finds in this game (`MilitaryOverwatchGunTag` at
`MilitaryOverwatchGunTier` and up, from the NPC weapons list), or the fallback rifle; round MIL4a: the ammo line (the
soldier's rounds kept up or not - `MilitaryOverwatchInfiniteAmmo` - with the refills and the rounds they put in this
session); and the counters (called, came, lost, refunded, real deaths, sent back early with Head back, ended with their
community by a disband, stray marked bodies removed). Round MILVO: `sc mil`'s settings line adds `women=`
(`MilitaryOverwatchFemaleChance`).

### `sc mil overwatch send` / `end` / `lose` [CHEAT] [HOST]
`send`: a soldier comes to you now - free, no clock set, at any level, your followers not counted, from a spot out of
sight 40 to 90 m away (`EnclaveCallSpawnMin`/`Max`); refused while a loan is under way. `end`: a soldier on the way is
called off (with a refund if one was paid); a soldier with you has their time up now and leaves when their fight is
over; a soldier leaving is gone now. `lose`: GRANITE counts the soldier with you lost now, the reputation and line as in
play, and the soldier leaves. Needs you in the world for `send`. Round MILVO: a woman or a man by
`MilitaryOverwatchFemaleChance`, as in play.
Example: `sc mil overwatch send`, `sc mil overwatch end`

### `sc mil drone` (also `sc mil drone status`) [READ] [HOST] (round MIL5)
GRANITE's drone strike for the community you act for: the strike in the air (its spot, who called it, the Influence paid
or "(forced)", and the seconds to the missile's release or to the blast) or "none in the air"; the blast's numbers as
the settings make them (its damage within the full radius, at the center and to blocks, the radii, the explosion shown
and how big it looks, the box around the target that the refusals look at, how clear it stays of enclaves and players);
and the counters (strikes sent, blasts, targets refused, danger-close questions, strikes called off, missile sounds
played here and sent to clients, blasts shown here with the last one's size, particles and slowest frame).

### `sc mil drone check [x z]` [READ] / `sc mil drone strike [x z] [force]` [CHEAT] [HOST]
`check`: what GRANITE would answer now for the spot you look at, or for the column `x z`, with nothing sent or charged:
whether the call is open (level, channel, wait), whether the target can be struck and why not, and how many of your
community's own people are in the blast. `strike`: a drone strike there now - free, no clock set, at any level (Military
must be on), with GRANITE's lines, the missile and the blast as in play. The target's refusals hold, but nobody asks
about danger close; `force` skips every refusal but the ground's (it must be loaded). Needs you in the world: the kills
are yours. The server doesn't know where a joined player looks, so an admin who joined types the column.
Example: `sc mil drone check`, `sc mil drone strike`, `sc mil drone strike 1204 -380 force`

### `sc mil drone show [scale] [x z]` [READ] [HOST] (round MIL5a)
The missile and then the whole blast where you look, or on the column `x z`, seen, heard and felt by everyone near as a
strike's is: no damage to anything, nothing charged, no clock, no refusal but ground that isn't loaded, and GRANITE need
not even be on. It waits until you close the console, so you don't miss it. `scale` (0 to 10) is how big it looks this
once, `MilitaryDroneBlastScale` when left out: 5 is about 15 m in radius, 1 or less the game's own explosion alone. Try
a few, then set the one you like. A line in the log gives the particles and the slowest frame. An admin who joined types
the column, and it comes at once.
Example: `sc mil drone show`, `sc mil drone show 7`, `sc mil drone show 5 1204 -380`

### `sc event [list | check | gate [again]]` [READ] [HOST] (round EV1)
Nothing after it: the settings, how many events and stories are known, the last one, when the next is due and what it is waiting
for, then the event under way with its rolls, flags, people, hidden groups and where the talk stands. `list`: every event and
story with the mod it comes from, the day it last came and why it could not come now. `check`: every mistake in the
`sc_events.xml` files, with the mod and the line, and the names of all actions and requirements. `gate` (round EV3): where a stranger
would come to your home - the door that is its gate and how many of the ways in lead through it, where they call from and where a
guest sleeps, or why nobody can come. The first time it looks for it, which takes a few seconds: ask once more then. `gate again`
looks again.
Example: `sc event`, `sc event list`, `sc event check`, `sc event gate`

### `sc event <start | story | stop | due | reset | reload>` [CHEAT] [HOST] (round EV1)
`start <name>` puts an event on the road ahead of you, `start <name> here` a few steps in front of you. One at a vehicle starts beside
the vehicle of yours that is nearest to you, once you are away from it; with `here`, at once. For one at the gate of your home you have to
be in; they walk up from outside, or with `here` stand before the gate at once. Rolls can be set by hand:
`truth=fake`. An event of the community you act for that is still going on ends first. `story <name>` makes a survivor with that story
next to you; ask them to join. `stop` ends what is under way. `due` lets the next event come as soon as you travel. `reset [name]`
forgets when one event, or every event, last came. `reload` reads the files again and ends what is under way; new or changed texts need
a restart.
Example: `sc event start stranger_in_trouble here truth=fake`, `sc event story valcron`, `sc event reload`

### `sc mil armor` [READ] [HOST] (round MIL4)
What the three armor-set settings (`MilitaryIntroArmor`, `MilitaryOverwatchArmor`, `MilitarySoldierArmor`) give in this
game: each setting, the sets it picks from now (the first tier with an installed set) or "none installed (the rolled
gear)", then every set by tier, installed or not, with its pieces per slot and each piece's weight (light, medium,
heavy).
Example: `sc mil armor`

### `sc mil patrol [status | gear]` [READ] [HOST] (round MIL6)
`status` (or nothing): the patrols on the map with their route, where they are from you and what they are doing, how each
stands with the community you act for (at peace or against it, asked, supplied, one killed), every soldier's stars,
weapons, armor and health, this session's counts, the wait for the next walk and the settings. `gear`: the guns they can
have in this game by kind, the sniper rifles of the one in Ghillie, their melee weapons and armor sets.
Example: `sc mil patrol`, `sc mil patrol gear`

### `sc mil patrol <spawn | roll | here | go | walk | back | end | reset>` [CHEAT] [HOST] (round MIL6)
`spawn` sets a new patrol on the road 140 m from you, walking through you (`spawn ghillie`: one of them in Ghillie, when
an armor mod adds it). `roll` makes the day's roll for a new one now, without the chance. The rest take a patrol's id, or
the one nearest you without it: `here [id]` puts it 140 m from you, `go [id] [hours]` moves it along its route (1 hour),
`walk [id]` has it walk with you (free, any level, no wait), `back [id]` ends that, `end [id|all]` takes it off the map.
`reset` lets the community you act for ask every patrol again, be given supplies again and have one walk with it now.
At night a patrol camps where you put it.
Example: `sc mil patrol spawn`, `sc mil patrol spawn ghillie`, `sc mil patrol walk`, `sc mil patrol end all`

### `sc mil voice` [READ] [HOST] (round MILv)
GRANITE's voice: whether it speaks (`VoiceLines`, `Military` and `MilitaryVoice` all on) with the radio's volume and
effect, its folder (`Resources/MilitaryVoices/male_White_Granite`) and the clips found, how many lines of the moments the
game plays are recorded (round MIL2: `moments hooked (MIL1, MIL2): 25, recorded 53 of 53 lines (firstcontact 3/3,
dropplane 2/2, ...)`), first contact with the
community (`made` or `not yet`), and this session's counters (moments said, lines unheard on this machine, moments with
no recording, refusals not repeated).

### `sc mil voice say <moment> [force]` [CHEAT] [HOST]
Says one of the moment's lines to you now, from its shuffle bag, through your radio queue as GRANITE would (first
contact first while it is not made). Moments: `firstcontact`, `dropplane`, `dropaimed`, `dropsupplies`, `landed`,
`calledoff`, `refusewait`, `refuseband`, `refuseclosed`, `refuseinfluence`, `repgain`, `bandup.recognized`,
`bandup.trusted`, `bandup.honored`, `banddown`, `closed`, `reopened`; round MIL2's `offer.infestation`, `offer.kills`,
`offer.special`, `accepted`, `targetsighted`, `done`, `failed`, `abandoned`; round MIL3's `dropweapons`, `dropvehicle`;
round MIL4's `recon`, `reconresult`, `overwatchsent`, `overwatchend`, `soldierlost`; round MIL5's `drone.inbound`,
`drone.danger`, `drone.away`, `drone.impact`, `drone.refuse`. (Round MIL2 turned the bands into levels; the moments keep
MIL1's names: `refuseband` is a refusal for the level, `bandup.recognized` is level 2 reached, `bandup.trusted` level 3,
`bandup.honored` level 4, `banddown` a level lost.) Without `force` it follows the radio's rule (a handheld, or a
land claim of yours with power within 30 m) and needs GRANITE's voice on; `force` plays it anyway. `say firstcontact` plays one without
spending first contact. Not said when it has no recording or a line of the same moment still waits.
Round MILi: `firstcontact.intro` is GRANITE's intro call (the military intro's first contact); without `force`, GRANITE
says nothing to a community before its first contact (`sc mil intro`).

Example: `sc mil voice say landed force`

### `sc mil voice contact reset` [CHEAT] [HOST]
Forgets GRANITE's first contact with your community (`milcontact=` in the save): the next line GRANITE says to it starts
with a first-contact line.

### `sc mil contract` (also `sc mil contracts`, `sc mil contract list`) [READ] [HOST] (round MIL2)
GRANITE's contract board for the community you act for: whether contracts are on, the day the board was posted for (and
the community's day), the next contract id, the hours to midnight; then one line per slot: its id, what it asks (`kill 27
zombies`, `clear infestation #4 at <place> <position>`, `hunt a charger (zombieChargerFeral) in desert at <position>`),
`[HIGH PRIORITY]`, the reputation it pays, its state (offered, taken, done, failed, abandoned, withdrawn) and who took it
(name and platform id), a kill contract's count (`12/27`), and whether a hunt's zombie is in the world (its entity id) or
not made yet; and the counts of contracts done, failed and abandoned. A personal record gets no board.

### `sc mil contract roll [pilot]` [CHEAT] [HOST]
Posts a new board now, for today: every open contract of the old one is withdrawn at no cost (a taken one's quest closes
and a hunt's zombie is removed), then the board is rolled as at midnight (the community's level, the highest game stage
online, the biomes this map has) and listed. `pilot`: with a downed pilot on it, whatever `MilitaryPilotChance` says
(none when the map has no place for one: the list's note says why).

### `sc mil contract pilot [meters]` [CHEAT] [HOST] (round MIL6b)
Slot 1 of the board becomes a downed pilot's rescue, offered as at midnight. With a number, its crash site is that many
meters in front of you (for a test: accept it on the Military tab, then walk there); without one, a place as the board
picks it, `MilitaryPilotMin` to `MilitaryPilotMax` meters from home. A pilot's contract somebody has taken has to end first.
`sc mil` then shows the pilot: how far the rescue is, their body, health and place, who they follow, the zombies killed, and
where the wreck lies and until which day.
Example: `sc mil contract pilot 150`

### `sc mil contract done <slot>` / `sc mil contract fail <slot>` [CHEAT] [HOST]
Finishes or fails the taken contract in slot 1-4 now, as in play: done pays the reputation (High Priority's too) and the
taker's Influence and completes their quest; fail costs `MilitaryContractFailRep` and closes the quest. A slot with no
taken contract says what it holds.
Example: `sc mil contract done 2`

### `sc mil contract spawn <slot> [here]` [CHEAT] [HOST]
Makes a taken hunt's zombie now at its spot, if that spot's chunk is loaded. `here` moves the spot 12 m in front of you
and makes it there (needs you in the world). Its zombie is in the world already, a slot that is no hunt, or a spot not
loaded each say so.
Example: `sc mil contract spawn 3 here`

### `sc mil intro` (also `sc mil intro status`) [READ] [HOST] (round MILi)
The military intro for the community you act for (GRANITE's first contact through the stranded soldier): its stage
(`none`, `scheduled`, `calling`, `fighting`, `cleared`, `thanked`, `departing`, `granite due`, `done`; "contacted before
MILi" for a saved game that had GRANITE's state already), whether the contact is made, then what fits the stage: the
building (its name, position and distance from home), when the call comes, the day the call repeats, the fight (zombies
dead of the total, alive now), the soldier (his entity, class, position, DOWN, who he follows, his talk phase, his gun and
rounds), when GRANITE calls, whether he left unthanked; this session's counts (soldiers made, found again, zombies
spawned, buildings picked again because he could not be made in one, real deaths) and the intro's settings. A personal
record has no intro.

### `sc mil intro start [here]` [CHEAT] [HOST]
Ends an intro under way (its soldier removed, its zombies left to the world) and sends the distress call now: a building
picked as in play (300-1200 m from home, by `MilitaryIntroMin` / `MilitaryIntroMax`), or with `here` the building you
stand in (or the nearest one within 40 m), whatever its state. The message, the marker and his radio line come at once;
GRANITE is locked until its call. Needs a home (without `here`) and, with `here`, you in the world.
Example: `sc mil intro start here`

### `sc mil intro skip` [CHEAT] [HOST]
Ends the intro now as done: the soldier is removed and the Military tab opens. GRANITE's first contact is not made by it:
the first time GRANITE speaks to the community it introduces itself as before round MILi (unless it already had).

### `sc mil intro reset` [CHEAT] [HOST]
Starts the intro over (the soldier removed): the distress call is scheduled again the next time the home's land claim
has power, and GRANITE is locked until its call. GRANITE's reputation and first contact are not touched.

### `sc mil intro granite` [CHEAT] [HOST]
GRANITE's intro call now (its message, and its line by the radio rule): first contact made, the intro done, the Military
tab open. A soldier still out is removed.

(`sc scout`, `sc barter` and `sc distress` are radio features too; see sections 2 and 4.)

## 8. Outposts

An outpost is a POI you hold with a land claim. Establishing one needs you inside the POI with a claim of yours there.

### `sc outpost list` (default) [READ]
Slots used, radio state, the network's upkeep and haulage (RUN-DOWN / ON FOOT when the last rollover could not pay them), one line per outpost (id, type, level, mode, state, staff, who is on the way there with the hours left, yield, distance), then everyone walking home from an outpost. "body at home" / "parked": the member's body waits at home and they travel out of sight until you next come home; "offline" / "ONLINE": they walk the road like a runner.

### `sc outpost yield` [READ]
Each outpost's whole-number steps (level, tier, staff, match, built, mode, a late check-in, depletion), what it makes on the next rollover after the duplicates and the network's run-down / on foot, and its upkeep; then the network's total, upkeep and haulage. A damaged, contested or idle outpost makes nothing and pays no upkeep.

### `sc outpost security <id>` [READ]
Security breakdown and attack chance for one outpost.

### `sc outpost add [row|scavenge]` [HOST] [CHEAT]
Stand in the POI where you placed a claim. Makes it an outpost; the optional word forces the outpost type (a POI-type id from SC's table, or `scavenge`; an unknown word keeps the type it was given). Test aid. It skips the checks, the slot limit included, but an outpost over the limit goes idle within about 10 s, as any does.

### `sc outpost remove <id>` (alias `disband`) [DESTRUCTIVE]
Disbands the outpost.

### `sc outpost pending <id> <n>` [CHEAT]
Sets the waiting (undelivered) yield of the outpost's main resource.

### `sc outpost reclassify <id>`
Re-reads the POI and re-sets the type and tier.

### `sc outpost state <id> <Active|Idle|Contested|Lost>` [CHEAT]
Forces the state. Within about 10 s the slot limit puts Active and Idle back where they belong: an outpost within the limit works, one over it idles. A contested one stays contested, within the limit or over it, until its building reads clear; then it is retaken (message, ledger line, Leadership credit) and, over the limit, goes idle right after.

### `sc outpost level <id> <1-3>` [CHEAT]
Sets the level (free).

### `sc outpost mode <id> <normal|quiet|push>` [CHEAT]
Sets the outpost's work mode.

### `sc outpost post <id> <member>` and `sc outpost recall <member>`
Posts a member at home to an outpost's garrison from anywhere: they set off on foot and become staff when they reach the claim (the answer says whether their body walks or waits parked at home, and the hours to go). A body that is not loaded is loaded for a moment and taken on the road (the log says "loading the 9 chunks round ..." and then "they walk the road now"); if that fails they travel parked. Posting journeys walk whatever `PhysicalRuns` says. `recall` starts a posted member's walk home, or turns back one still on the way there; they are a resident again when they walk in.

### `sc outpost skip <member>` [CHEAT]
Ends the current leg of a member's walk to or from an outpost now, for tests: on the way out they arrive at the outpost on the next tick; walking home they reach the edge of the base (and walk in once you are home). A walker in the world is taken out of it first.

### `sc outpost upgrade <id>`
Does the paid upgrade (costs stock).

### `sc outpost attack <id> [raid]` [CHEAT]
Starts an attack on the outpost (`raid` for a raid rather than a plain attack).

### `sc outpost overrun <id>` [CHEAT]
Overruns the outpost now, as an unattended attack can: its sleepers are back (contested), its staff walk home hurt and anyone on the way there turns back. Like a real overrun, only an outpost with a room an overrun can bring back: one with no sleeper rooms, or trigger rooms only, answers "not overrun" and why (an unattended attack there ends "damaged").

### `sc outpost demand <id>`, `pay <id>`, `refuse <id>`, `repair <id>` [CHEAT]
`demand`: raiders demand ammo and food now. `pay` / `refuse`: answers the demand (as on the radio). `repair`: repairs a damaged outpost.

### `sc poi` [READ]
Describes the POI you stand in: tier, sleepers, outpost type and why, what it would make a day at levels 1-3 unstaffed, cleared or not, distance from home, enclave or infestation there.

### `sc poi near [r]` [READ]
Outpost candidates within `r` meters (default 500, 20-5000), nearest 25.
Example: `sc poi near 500`

### `sc poi classify <prefab>` [READ]
What a prefab would produce as an outpost.

### `sc poi census` [READ]
Counts real POIs in the world by the resource they would supply.

## 9. Enclaves (other survivor settlements)

All enclave subcommands except `names` are host only. `<id>` is the enclave id from `list`. If enclaves are off in the config, some print that and stop.

### Overview and map
- `sc enclave list` (default) [READ]: every enclave, id, state; with 0-XNPCCore 3.4.07 also how often its loot jobs
  were refused an enclave's container (in their scan and at the take), all enclaves together.
- `sc enclave info <id>` [READ]: one enclave in detail (kind, standing, gifts, barter, calls).
- `sc enclave reveal <id|all>` and `sc enclave hide <id|all>`: marks enclaves as found (with map markers) or hides them again.
- `sc enclave sim [late]` [READ]: plans a fresh seeding as a dry run (new-save rules, or `late`). Changes nothing.
- `sc enclave names [n] [hostile]` [READ]: sample generated names (default 10, 1-200). Works anywhere.

### People
- `sc enclave people <id>` [READ]: their people with `p<id>`.
- `sc enclave spawn <id>` [CHEAT]: spawns their people now (makes them first if needed). Their chunks must be loaded.
- `sc enclave despawn <id>`: removes their bodies for a short time.
- `sc enclave kill <id> [<person id>|all]` [DESTRUCTIVE]: kills the leader (no argument), one person (`p3` or `3`) or all. Killing everyone makes the enclave fall for good.
- `sc enclave trade <id>` [READ]: the leader's trade list, stock and prices.
- `sc enclave release <id>`: sends an enlisted person home.

### Standing
- `sc enclave standing <id> <points>` [CHEAT]: sets standing (the usage line shows the minimum; the maximum is 100). 75 or more is Allied.
- `sc enclave hostile <id>` [DESTRUCTIVE]: turns the enclave hostile **for good**. Only `reseed confirm` undoes it.
- `sc enclave reseed confirm` [DESTRUCTIVE]: drops **every** enclave and seeds the world again. Testing only. Without `confirm` it prints a warning and does nothing.

### Requests
- `sc enclave requests` [READ]: all open requests.
- `sc enclave request <id>` [READ]: this enclave's request and why it can or cannot get one.
- `sc enclave request <id> offer <resource|generator|gun|missing|infestation> [food|meds|ammo|mats|fuel] [small|medium|large|<units>] [force]` [CHEAT]: makes the enclave ask now. `force` goes past the open-request and per-day limits.
  The amount (`small`, `medium`, `large`) asks what that size of the resource's bundle holds (3, 5 or 7 units at the
  default sizes), or give the units themselves (`1` to `100`); `sc enclave requests` shows it as `resource: 5 food unit(s)
  (amount: medium)`.
- `sc enclave request <id> accept`, `complete [points]`, `fail`, `lapse`, `clear`, `fate <alive|dead>` [CHEAT]: moves the request along. `complete` pays the standing reward (for a gun request, `points` sets it). `fail` and `lapse` cost standing. `clear` withdraws it with no change and resets the cooldown. `fate` fixes whether a missing survivor is found alive or dead. A siege request is handled by `siege` instead.
Example: `sc enclave request 3 offer resource meds medium`

### Siege
- `sc enclave siege <id>` [READ]: state and what its horde would be.
- `sc enclave siege <id> now [force]` [CHEAT]: calls a siege on the enclave. `force` skips the radio, range, discovery and blood moon rules.
- `sc enclave siege <id> win` [CHEAT]; `sc enclave siege <id> lose` [DESTRUCTIVE: the enclave can fall]; `sc enclave siege <id> clear` (withdraws it, attackers despawned).

### Allies and trade
- `sc enclave refill [now]`: lists the refills owed after a lost enclave. `now` moves a new group in at once (one anyway if none is owed). [CHEAT for now]
- `sc enclave gift <id>` [READ]; `sc enclave gift <id> give <res> [small|medium|large] [force]` [CHEAT]: gives a gift as if handed over (+3 standing, once a day; `force` ignores the wait). Resources include `water` and `luxury`.
- `sc enclave barter <id>` [READ]; `sc enclave barter <id> <give> [get]` [CHEAT]: ally barter trade now (ignores the once-a-day wait).
- `sc enclave call <id>` [READ]; `sc enclave call <id> fighter|drop [force] [now]` [CHEAT]; `sc enclave call <id> cancel`: radio calls to an ally. `force` ignores the cooldown and the Allied rule; `now` brings them at once.

### Raids, moves, joins
- `sc enclave raid <id>` [READ]: a hostile enclave's raids and each outpost's distance. `sc enclave raid <id> <outpost id> demand` makes their demand now; `... now` makes it and refuses it at once, which calls the raid. [CHEAT]
- `sc enclave move <id>` [READ]; `... sim` [READ] shows where it would go today; `... now` [CHEAT] moves the group at once.
- `sc enclave join <id>` [READ]; `... sim` [READ]; `... now [force]` [CHEAT]: the whole group joins you. `force` ignores the Allied and standing rule.
- `sc enclave arrivals [now]`: lists everyone on the way to you; `now` makes them due at once (they still only turn up while you are home). [CHEAT for now]

Aliases accepted: `gifts`, `calls`, `raids`, `moves`.

## 10. Bands and wild raiders

All `band` subcommands are host only.

- `sc band [list]` [READ]: bands on the road.
- `sc band info <id>` [READ]: route, position, people.
- `sc band spawn [drifters|raiders] [trouble]` [CHEAT]: a new band about 140 m from you, walking through you.
- `sc band here <id>` [CHEAT]: brings the band to you.
- `sc band advance <id> [hours]` [CHEAT]: moves them on (0-240 h, default 1).
- Both refuse a raider crew holed up for a survivor's favor: it travels nowhere (`sc favor <id|name> crew` handles it).
- `sc band trust <id>` [CHEAT]: drifters trust you. Refused for raiders or bands that are against you.
- `sc band kill <id> [<person id>|all]` [DESTRUCTIVE]
- `sc band clear <id|all>` [DESTRUCTIVE]: ends bands and removes them from the map.
- `sc band roll` [CHEAT]: the daily band roll now.

### `sc raiders [r]` [READ]
Every living raider within `r` meters (default 40, 2-400): id, class, weapons, rounds, level, targets, health, speed, kill XP, marker. Ends with a count and a one-line wild-raider summary.
Example: `sc raiders 100`

### `sc raiders wild` [READ]
Counters for SC's wild raider spawn entries.

## 11. Infestations

All host only.

- `sc infest [list]` [READ]
- `sc infest info <id>` [READ]
- `sc infest add [<x> <z>]` [CHEAT]: infests the POI you stand in (or the one at x z). No roll, no distance or tier rules.
- `sc infest clear <id|all>` [DESTRUCTIVE]: ends the infestation record and markers only; rooms are left as they are.
- `sc infest spread <id>` [CHEAT]: spreads now.
- `sc infest roll` [CHEAT]: the daily roll now.
- `sc infest reveal <id|all>` and `sc infest hide <id|all>`: marks as known (with markers) or hides.

## 12. Sleepers (zombie-cap fix)

All host only.

- `sc sleepers [status]` [READ]
- `sc sleepers scan` [READ]: lists sleeper rooms that were closed empty by the enemy cap.
- `sc sleepers repair` [CHEAT]: makes those rooms due, so they spawn when a player comes near.

## 13. NPC looks, gear, weapons, animation and voice

### `sc spawn [hostile|raider] [male|female] [T1|T2|T3] [weapon] [weapon|meleeonly] [ranged-lead|melee-lead] [Set]` [CHEAT]
Spawns an NPC in front of you: a survivor stranger (3 m away), or with `hostile` a raider (6 m away). Each weapon word fixes that kind of its pair: an item name, its short name, or `melee` / `bow` / `firearm` for one of that family. `meleeonly` carries no ranged weapon. The lead words only apply to raiders. `Set` is an armor set or outfit name (round AO1: an automatic outfit's too, see `sc gear auto`). It is saved with the world. `sc weapons` lists weapon words.
Note: a raider of the 0-XNPCCore bandit classes carries one weapon from its class list and no lead; leave out `ranged-lead` / `melee-lead` and name at most one weapon.
Example: `sc spawn hostile male T2 Rifle`

### `sc weapons` [READ]
Weapon words, the firearm chances, ammo amounts and the magazine state.

With Weapons of the Apocalypse installed, its melee weapons are on the list too, each with a short name starting with `W` (`bwpCrowbar (WCrowbar)`).

With EFTX's guns on the roll list (README section 15), they are on the list too, each with its item name without `gun`
as its short name (`gunmp5 (mp5)`); eight that would clash with another weapon's short name start with `eft`
(`gunm1911 (eftm1911)`).

### `sc loadout <id|name>` [READ] and `sc loadout <id|name> [weapon] [weapon|meleeonly] [ranged-lead|melee-lead]` [CHEAT]
Shows an NPC's two weapons, or gives it new ones (one weapon replaces the one of its kind). For a community member it also lists the items she was handed exactly (the member inventory panel's slots, or 0-XNPCCore 3.4.05's weapon menu, round n12): her weapons and armor pieces with their quality, wear and attachments, each marked STALE when her pair or her clothes have since moved on (it then goes into her pack on the next panel change of that slot). Its last two lines list her item list and her toolbelt with each item's quality (`stoneAxe(q3)`): a work-kit tool's quality, and a weapon's SC gave her, stays the same for her through weapon swaps and loads.

### `sc loadout near [r]` [READ]
Pairs of survivors and raiders within `r` m (default 40).

### `sc loadout sim [n] [hostile] [T1|T2|T3] [any]` [READ]
Rolls `n` loadouts (default 1000) without creating anyone. Round GE1: a survivor sim ends with this session's Town/Wild Day
picks raised to a higher tier by the gamestage (picks, not spawns: the game can pick up to 3 times for one) and the quality
6 items capped at 5 (with 0-XNPCCore's bandits, `hostile` counts the raider classes' weapon lists instead).

With Weapons of the Apocalypse installed, the line also counts the melee weapons rolled from it, their share of all melee
weapons and how many of each of that mod's own tiers (`sc loadout sim 1000 T3`: `Weapons of the Apocalypse melee 402 (40.2%
of the melee weapons), by its own tier T0/T1/T2/T3: 0/0/359/43`). Its item names carry no tier, so the name-tier counts
before it leave them out.

With EFTX's guns on the roll list, the line also counts the guns rolled from it, their share of all firearms and how
many of each of EFTX's trader tiers (`sc loadout sim 1000 T3`: `EFTX guns 726 (85.4% of the firearms), by EFTX's trader
tier 0/1/2/3/4/5: 0/0/0/371/316/39`). With EFTX's No Vanilla Ammo option it also says how many guns are left out of the
rolls because their ammo cannot be had (`; N gun(s) left out of the rolls: Z5_EFTX_No_Vanilla_Ammo takes their ammo`).

With 0-XNPCCore's bandits, `sc loadout sim hostile` prints a line per raider class: its list's entries, the melee, bow
and firearm shares, and how many of the entries come from IZY Classic, EFTX and Weapons of the Apocalypse (0 for a mod
that is not installed). With EFTX and Weapons of the Apocalypse but not IZY Classic: `scRaiderMaleT3: 379 entries,
melee 50.1% bow 7.4% firearm 42.5%, IZY 0, EFTX 134, WotA 78`.

### `sc arms <id|name> [melee|ranged]` [CHEAT when a word is given]
Shows the NPC's weapons; with the word, puts that one in its hand.

### `sc mags` [HOST] [READ]
Locked & Loaded magazines: every member whose body is loaded, with how many magazines they carry for their gun (the one in the gun included) against their tier's count (T1 2, T2 3, T3 4 by default), and how many over. Members who got extra magazines before the duplication fix show up here.

### `sc mags <id|name>` [HOST] [READ]
That member's magazines, one per line (in the gun, bag slot or toolbelt slot, and the rounds in each), each marked `keep` or `TRIM`. The one in the gun is always kept, then the one marked to go back into the gun on the draw, then the fullest.

### `sc mags <id|name> trim` [HOST] [READ] and `sc mags <id|name> trim confirm` [HOST] [DESTRUCTIVE]
`trim` shows what a trim would remove and changes nothing. `trim confirm` removes the `TRIM` magazines from the member's bag and toolbelt; they are destroyed with their rounds, not given to you. Magazines you handed the member yourself count the same, so read the list first. Needs the member's body loaded near you and their inventory closed; refused when SC's count and Locked & Loaded's differ.

### `sc team` [READ]
Team strength (round tm1): every loaded member's F (her side: her stars, health and weapon, the members near her, you at double weight while you fight) against T (the awake enemies within 15 m; during a horde at the base, the whole defended area), MATCHED or OUTMATCHED, what you counted ("you count 0 (not fighting)" or "you count 2 x HpF (fighting)"), and MELEE-LED or why not (on a run, on watch, Cowardly, your gun order, no melee weapon, hurt, raiders in the fight, outmatched); matched at F >= 1 T (exact parity; left below 0.8 T, matched again after 2 recounts), melee-led from 60% health. Under each member her posture (round k4: MELEE, KITE, HOLD, SHELTER, INVESTIGATE or none, why, and her hand changes), and at the end the intruders (zombies inside the base and on its levels that are after nobody) and who goes to each. Round k1: you count only for `TeamPlayerFightingSeconds` (5 s) after you hit an enemy in her area (a kill counts too; an enemy that is only after you does not); standing by, you count 0.

### `sc team <id|name>` [READ]
One member in full: the verdict and its age, why she is or is not melee-led, a fresh count listing every friend and enemy with its distance, weight and how the weight was reached (ARMED and melee-unsafe enemies are marked; you as "fighting (...)" or "NOT fighting ... = 0"), her target and whether it needs the gun, her posture and why (and a MELEE/KITE switch the dwell holds), and her hand (what she holds, your weapon order, R2's cornered melee, 0-XNPCCore's bout, the overwhelmed count; hand changes in all and in the last 3 minutes, SC's swaps, and when the next swap is allowed), the zombies she cannot swing at, and the intruder she is sent to.
Example: `sc team Gina`

### `sc team <id|name> auto` [CHEAT]
Clears your weapon orders on her ("use your ..." by voice, or 0-XNPCCore 3.4.05's weapon menu), so she picks her weapon by the rules again.

### `sc team <id|name> hurt [share]` [CHEAT]
A test shortcut, like `sc run hurt`: her body's health down to that share of her max (default 0.55, just under `TeamLowHealth`). She stops being melee-led at the next count and is again from 70%; `hurt 1` puts her back to full health.

### `sc retreat` [READ]
Badly hurt members (README section 4, "When they are badly hurt"): the setting and its keys (`RetreatHome`, `Retreat...`, `Shelter...`, `StandOff...`), how many members are retreating now (sheltering, kiting hurt) and this session's totals, the `retreat-*` counters and the weapon counters (`x5-retreat-*`), the shelter spots found in the base in one line (how many, how many are roofed rooms, when the base was last searched), and one line per loaded member: `SHELTER` or `KITE` with why, the threat and how long it has been clear; for a shelter, the spot, `FIGHTING BACK` while they fight what reached them, and how long nothing has been after them; for `KITE`, how far they back off; or `none` with why they may not retreat (and, after they came out, how long only an enemy after them sends them back in).

### `sc retreat <id|name>` [READ]
One member in full: whether they may retreat here (at home, away with you, or why not), their health and heal items and whether they are hurt with nothing to heal with, Cowardly and hanging back, their gun with rounds; the retreat (shelter or kite, why, how long), the threat and the clear clock, the shelter spot (what it is, its walls and roof, how far), the spots they could not reach and the doors they shut, or for kite their last back-off; what ends a shelter (whether an enemy is after them, their heal items and the stockpile restock, and the `RetreatMaxSeconds` rule with what holds it now); and at home the spot they would pick now. Nothing is changed.
Example: `sc retreat Gina`

### `sc retreat shelters [n]` [READ] and `sc retreat shelters rescan`
The `n` best shelter spots in the base (20 by default): position, roofed or not, walls out of 8, what the spot was found from (a bed, a work station, a post, the land claim block, a random floor in the zone), meters from you, `NOT STANDABLE NOW` when a block there changed since the search, and "beside a door (taken last)". `rescan` searches the base again on the next frame (nothing in the save changes).
Example: `sc retreat shelters 10`

### `sc skills sim [T1|T2|T3] [n]` [READ]
Starting-skill statistics for `n` new survivors per tier.

### `sc look <id|name>` [CHEAT]
Re-rolls the face of a loaded survivor (same sex and clothes). Saved. The hair color fits the new skin tone (README section 15); with Vanity Vault the new face comes first and its skin tone suits it.

### `sc look <id|name> tone` [CHEAT]
With Vanity Vault: keeps the survivor's face and gives them a skin tone that suits it (one of the face race's tones in `SurvivorTonesByFace`), for an older survivor whose tone does not fit their face (a Black face with very light skin, a White or Asian face with very dark skin). A tone that already suits the face is kept (`... already suits its face ... - unchanged`); otherwise the pick is always the same for that survivor. The natural hair color follows the new tone (the log's `looks: ... hair color ...` line), the body is rebuilt, and the look is saved to their record (member, prospect, enclave or band person; a stranger keeps it only for this session). Prints the look before and after, and logs `looks: <name> (<id>) re-toned by sc look tone: <old> -> <new> (face <n> <race>)`. Refused for a face from 0-XNPCCore's character creator, a look with one of the four vanilla races, a face number outside 1-16, or without Vanity Vault. Never happens by itself.
Example: `sc look Jack tone`

### `sc look sim [n] [male|female]` [READ]
Rolls `n` new faces (1000 by default, at most 20000) of each sex, or only of the one given, the way a new survivor's face is rolled, without making anyone, and prints one line per sex: how many came out bald against `SurvivorBaldChance` (men) or `SurvivorBaldChanceFemale` (women); for men, how many of those with hair have a long style (`SurvivorLongHairsMale`, README section 20) against `MaleLongHairChance`, and how many a style a new man never gets (`SurvivorNoRollHairsMale`: 0 expected, with those styles in the game named); and every hairstyle's count, most common first (`*` marks a long one for men). The rolls use a random generator of their own, so nothing in the world or the save changes.
Example: `sc look sim 2000`

### `sc paint <id|name> [body <id> | face <id> | tattoo <shape>[/ink] | none | roll]`
Name alone: shows their paints and what the lists offer [READ]. Otherwise sets, clears (`none`) or re-rolls (`roll`) the paints and rebuilds the body [CHEAT]. Paint names may contain spaces; the tattoo ink follows a `/`. Needs Sonja's Vanity Vault 3.3 (the paints come from it); without it, it says Vanity Vault is not loaded.
Example: `sc paint Dana tattoo Maori 03/Royal Lapis`

### `sc gear <id|name> <Set|Outfit|none>` [CHEAT]
Dresses a loaded survivor in a whole armor set or outfit, or strips them. `sc gear` with too few arguments lists the sets and outfits. An automatic outfit (see `sc gear auto`) works too, by its set name (`groupX`) or that name without `group`; a slot with several variants gets one of them. With the Classic Clothing System: `new` (another outfit from its list), `none`, or a uniform of `ClassicUniforms`; `sc gear` alone says whether SC's people wear its clothes, and names the uniforms.

### `sc gear sim [n] [hostile] [T1|T2|T3] [any] [male|female]` [READ]
Clothes roll statistics. Round GE1: the mod outfits by armor class (light/medium/heavy/untagged) and the quality 6 items capped
this session. Round AO1: how many of the mod outfits were automatic ones, and how many automatic outfits there are.

### `sc gear auto` [READ]
The automatic outfits: the armor packs 0-XNPCCore dresses its own NPCs in that SC has no outfit entry for. Shows the settings (`AutoOutfits`, `AutoOutfitPackWeight`, `AutoOutfitPackWeights`, `AutoOutfitExclude`), how many sets 0-XNPCCore's armor pool has and how many were left out (base game sets, sets SC names already, excluded ones), then each pack with its weight, what each of its sets gets, and the chance a new survivor or raider wears one of its sets at T1, T2 and T3 (man/woman), then each set with its armor class, the sex it fits and how many variants each slot has. Last, the chance of any automatic outfit and of SC's listed outfits. The chances are worked out from the settings, not rolled; `sc gear sim` rolls them.

### `sc anim <id|name>` [READ]
Animator diagnostics for a survivor (controller, clips, parameters).

### `sc aim [id|name]` [READ]
Aim-pose counters and every NPC in a ranged fight, or one NPC in detail. A number also finds raiders. With 0-XNPCCore
3.4.07 the ADS line: `SurvivorAds` on or off, how often the game's aiming flag answered "aimed" for SC's NPCs, and how many
of 0-XNPCCore's aiming writes were kept off SC's pose (with whether its two calls were rerouted).

### `sc portrait <id|name|all>`
Re-shoots portraits for the community window. `sc portrait frame [fov dist yaw eyelift aimlift]` shows or sets the camera framing for this session. On a client in multiplayer use `scl portrait ...` (section 16): `sc portrait` would shoot them on the server.

### `sc ui` [READ], `sc ui reset` and `sc ui move`
Where SC's two movable windows sit: the talk card (the survivor card shown while you talk) and the member inventory panel ("Character..." on a member). It shows their saved places, where the talk card is, whether the panel is switched on (`MemberInventoryPanel`) and, while the panel is open, whose inventory it shows and how full her pack and bag are. `sc ui reset` forgets both saved places, so the talk card opens left of the spoken line again and the panel left of your backpack (each jumps there if it is open). Right-clicking a window's title bar (the talk card's name bar) does the same for that window. The places are kept in `%APPDATA%\7DaysToDie\SurvivorCommunity\ui_layout.txt`. On a client in multiplayer use `scl ui [reset]` (section 16): `sc ui` would look at the server's windows.

The two HUD panels move too: `sc ui move` opens the **Move HUD panels** mode as soon as you close the console (NGUI takes no
clicks while the console is open). If another window is open when the console closes (your backpack, a trader, the ESC
menu...), the mode does not open and a line says so: close that window and type it again. In the mode the Home Status panel and the facility
checklist show framed in gold: drag one to move it, right-click it to put it back, Done or Esc to finish; drag the mode's own
window by its title bar to move it out of the way. `sc ui` also says where the panels and that window sit, and `sc ui reset`
puts all three back as well (`homestatus=`, `facilityhud=` and `hudmove=` in the same file), and (round BX1) the facility
area editor's window too (`facarea=`). Round AE1: the area editor's keys panel (shown while you edit an area with the
numpad) is a third HUD panel: it shows in the mode too, `sc ui` says where it sits and `sc ui reset` puts it back
(`areakeys=`); with MothUI's layout its Edit HUD places it ("Area editor keys"). With MothUI's layout (MothUI
loaded, Ashfall UI not) its Edit HUD places the panels, and `sc ui move` says so. On a dedicated server's own console
`sc ui move` and `sc ui` say there is no HUD there.

### `sc voice` [READ]
Voice switches, player in use, voices found, and the voice gate. Round vo13: also the paused game - paused now or not, the pauses this session and how long, SC's lines paused and resumed, its lines on Voice Control's player stopped, the lines not started while paused, and Voice Control's answers to you held for the resume (and how many were made then).

Round RV1: the raider voices (`Resources/RaiderVoices`, one for each race and sex) are listed apart, after the survivors' voices: `raider voices: female_Asian_Sneer (112 lines), ...`, or `none (Resources/RaiderVoices has no voice folder) - raiders do not taunt`.

Other voice subcommands:

- `sc voice play <line> [id|name]`: a survivor (that one, or the nearest with a voice within 20 m) says a clip now.
- `sc voice stop`, `sc voice rescan` (re-reads the voice folders without a restart; round RV1: the raider voices' too, listed apart in its answer), `sc voice gate` [READ] (also which of
  Voice Control's callbacks SC ran per sink - `onDropped` or `onComplete` - and how many of SC's lines Voice Control cut).
- `sc voice where [id|name]`: round vo12's test aid for where a voice comes from. That NPC, or the nearest survivor with a voice within 20 m or raider within the taunt's range (`TauntMaxDistance`; round vo13: by default the voice's own `VoiceMaxDistance`, 40 m) (whichever is nearer), says a line now (a raider a taunt, a survivor a greeting); the answer says how far away they are and in which direction (compass and ahead, behind, left or right of you), which path plays it (Voice Control's player with lip sync, or SC's own source at the mouth), how far it carries and about how loud it is where you stand, then a line of the 3D voice's settings. As the line starts the log prints the source's own settings (spatial blend, rolloff, distances, mixer group). On a client it is `scl voice where`.
- On a client in multiplayer, `play`, `stop`, `rescan` and `where` are `scl voice ...` (section 16): they are your own game's sound. `sayline`, `greet`, `chatter` and `taunt` typed by a client still play on the server's machine (nothing on a dedicated server) until SC's voices reach clients.
- `sc voice sayline [line] [seconds]`: the nearest survivor is given a say-line through Voice Control after a delay (default `ammo.dry`, 5 s). A line with an argument works too (`book.recipe:forgedIron`, `basekeep.need:resourceForgedIron`).
- `sc voice context [id|name]` [READ]: the paragraph Voice Control's chat is given for an enclave person.
- `sc voice who [id|name]` [READ]: race, sex, origin, voice chain and which lines the NPC can say. With Vanity Vault it also shows the skin tone, the face and the rule that chose the voice race: `skin Porcelain, face 10 Black -> Black (VoiceRaceByFace)`; `skin Umber, face 3 White, a dark tone for a man -> Black (VoiceRaceByFace, VoiceDarkTonesMale)`; for a face number outside 1-16 (or with `VoiceRaceByFace` false, which adds `; VoiceRaceByFace off`) the tone's race from `VoiceRaceBySkin` (`skin Espresso, face 20 (no face race) -> Black (VoiceRaceBySkin)`), or that the tone is not in it (any voice of their sex). Round RV1: for a raider the chain is its raider voices (`raider voice: male_White_Jacob`, then the other raider voices of its sex), or `no raider voice of their sex in Resources/RaiderVoices - silent`; its taunt families are all fifteen moments.
- `sc voice greet [id|name]`, `sc voice chatter [id|name]`: make a greeting or chatter line play now. The greeting's answer names who they are to you and, with `GreetMoodLines`, the pool it came from: a member's greeting band with her mood and community morale, your homecoming window, an enclave's standing, and how many lines the pool has.
- `sc voice taunt <event> [id|name]`: the nearest raider (40 m) taunts now. The events: `spot`, `search`, `lost`, `hit`, `killed`, `idle`, `dying`, `retreat`, and round RV1's `flank`, `cover`, `stagger`, `reload`, `allydown`, `hurt` and `truce`.

- `sc voice callout <event> [id|name]` (round MILVO): the nearest GRANITE soldier (40 m: the Overwatch soldier or the stranded soldier), or the one named, calls it out now, the pacing and the range aside. The events: `spot`, `targetdown`, `reload`, `cover`, `flank`, `hit`, `stagger`, `wounded`, `leaderhurt`, `allydown`, `clear` and `idle`. Says which line it picked and in which voice, or that the line is not recorded in that voice yet (silent; `VoiceBarkDebug` shows a silent one). `sc voice barks` adds the soldiers' callouts said this session by event; `sc voice who` on a soldier names their kind ("GRANITE's Overwatch soldier (the soldiers' voices only)") and counts the soldiers' lines their voice has recorded, by group. Server only.
- `sc voice morale` [READ]: the low-morale lines' counts this session, community morale's band and its drop tracker, the chatter gap and each member's mood, band and talk cooldown.
- `sc voice morale <uneasy|breaking|drop|threat> [id|name]`: that member (a community member only), or the nearest free one near a player, says such a line now (a chatter line of that family, the drop line of morale's band, the threat line), the pacing ignored; a recording is still needed (`VoiceBarkDebug` shows a silent one).
- `sc voice hello` [READ]: the greetings and talk openers by mood: the switches (`GreetMoodLines` and its settings), your homecoming window (open with the seconds left, or closed), how many lines each pool has (a member's at Steady and Uneasy, at home and away, the strangers', prospects', visitors', a trusted band's, a guest's (any guest / her favor open / refused) and each enclave standing's), each member's greeting band with her mood and community morale, and this machine's talk openers this session (member, stranger, prospect, visitor, quiet re-talks, the stock line kept by chance, no recording).
- `sc voice hello <steady|uneasy|away|opener|stranger|recruit|known|visitor|band|guest|neutral|friendly|allied> [id|name]`: that survivor (or the nearest with a voice within 20 m) says a line of that pool to you now, whoever they are to you and whatever the pacing (`uneasy` rolls its subdued half; `away` and `opener` use her own greeting band; `guest` a guest's lines for where she stands now: her favor still open, refused, or any guest; `known` the lines of someone who knows you, the ones about an offer included); a recording is still needed (`VoiceBarkDebug` shows a silent one).
- `sc voice hello back [on|off]`: your homecoming window opens now (`on`, the default: the "you came back" lines may play for `ScGreetBackSeconds`) or closes (`off`). Host only.
- `sc voice opener [id|name]` [READ]: what that survivor's (or the nearest one's) next talk with you would open with: a quiet re-talk's line, the low-morale opener's chance or why it is held, the pool of lines with its chance, how many are recorded and in which voice, and an example. Nothing is played. A client's own talks are decided on its own machine.
- `sc voice bye [id|name] [say]` [READ without `say`]: the goodbyes as a talk closes: `TalkGoodbyes`, this session's goodbyes and skips by reason, the last one, and which goodbye that survivor (or the nearest with a voice within 20 m) would say to you now, or why none (who she is to you, the minute between two, a line she just said). `say` says it now, the minute and the answered rule left out. Decided on the server.
- `sc met [id|name] [forget | offer | away <hours>]` [READ without a word]: the record of whom you have met. Nobody named and nobody near: how many records there are and this session's counts. For that survivor (or the nearest with a voice within 20 m): never met, met lately or back after a while, the last talk, the last time you were together, and whether you made an offer. `forget` drops the record (never met), `offer` marks an offer made, `away <hours>` moves your last time together that many in-game hours back (`away 4` brings the back-after-a-while lines). This is the server's record; on a client your game keeps its own copy for your greetings and openers (`scl met`), and `forget`, `offer` and `away` here change that copy too.
- `scl met [id|name] [forget | offer | away <hours>]`: the same, on your own game's copy (any player).
- `sc tour` [READ]: the base tours: `VisitTour`, each tour now (who, the stop she is at or walking to, her stops), each survivor whose tour waits to start (why, and for how long) and this session's counts (started, done, stopped, ended with the escort, stops out of reach, homes with nothing to tour, lines, gestures).
- `sc voice activity` [READ]: round vo13's activity lines (a member at the gym, at the range, and later cleaning the latrines): the switch and its pacing (`ActivityVoice`, `ActivityVoiceGapSeconds`, `ActivityVoiceChance`), how many members are in an activity and how many lines wait, the moments marked (a string's score, a reload, arrows gathered) and how many were too old when seen, how many lines the chance skipped, were dropped because the member could not speak in time, or were not said because none of her voices has a recording of them, and the lines said this session by phase. `sc voice barks` shows the same line. Server only.
- `sc voice activity <gym|range|latrine> <phase> [id|name]`: that survivor (or the nearest with a voice within 20 m) says a line of that phase now (gym: `start`, `during`, `end`; range: `start`, `good`, `ok`, `bad`, `reload`, `arrows`, `end`; latrine: `start`, `during`, `end`), heard by everyone in earshot - the gap, the chance and the one-speaker rule ignored; the game's pause, sleep and a downed survivor still stop it, and a recording is needed (`VoiceBarkDebug` shows a silent one).
- `sc voice barks` [READ]: bark switches and counters (with `GreetMoodLines` also `talk opener.member`, `talk greet.stranger`, `talk greet.recruit`, `talk quiet` and `talk stock ...`, and a line of this machine's talk openers), the voice routes (the order wheel's replies, one line at a time, spoken refusals and greetings: their switches and this session's counts), and SC's loaded clips: how many, about how many MB, the limits (`VoiceClipCache`, `VoiceClipCacheMB`, `VoiceClipIdleMinutes`) and how many were dropped.
- `sc voice line <words>` [READ]: the clip key a phrase maps to (case, punctuation and any `*emote*` aside) and whether the nearest survivor has it.

## 14. Diagnostics

### `sc xnpc` [READ]
Counters for the NPC hooks (voice control, body hooks, stuck rescue, ammo, weapons, team strength, back-offs, melee, shooting skill, get-ups, relaxed pose) and a count of loaded members, hire contracts, raiders and other NPCs. The team strength rule's counters start `x5-team-` (melee-first swaps, bouts kept on melee, gun first held back, swaps held, fights turned outmatched). The back-off counters (round k1) start `backoff-`: `bounded` (a member at home backed off to a point inside the base), `shortened` (a shorter step than the longest), `wide` (more than 25 degrees off straight back), `no-point` (no point: she shot instead), `unreached` (a point the path could not reach), `unapplied` (should stay 0). With 0-XNPCCore 3.4.07 (round nc4) also: the hire arrows (runners shown now, or "runners' OFF" without 0-XNPCCore's nav class; placed, removed; residents' arrows kept off, counted once per hide, and how many are now), the straight walks (`StraightWalks`; started per walk - roam, gather, walk-back, runner - walking now, arrived, line blocked, stalled, routes asked, lines refused across a remembered gap or through water, interrupted lines dropped), the shooting line's guards on watch (`WatchEngageMax`, reach past the stars asked, far targets added), and the counters `x18-aim-spread-ads-held` and `x17-creator-name-taken-kept-own`. Round FV1 adds the resident arrows (`ResidentMapArrows` and its nav class, with a note if the class is missing; shown now, placed, removed, class changes).

### `sc xnpc <id|name>` [READ]
One NPC in full: class, hostility, AI action and the foe's visibility, navigation, post, record, look, worn armor, weapons, ammo, levels, orders, movement, medic state, and (round k1) her back-off: kept inside the base at home or not, and the last one (step, angle, point, or NO POINT with why). This is the main probe for "why does this NPC do X".
Example: `sc xnpc Dana`

### `sc dump`, `sc status`, `sc members`, `sc scan`
See section 1.

### `sc vehicle [id|name]` [READ] (round VB1)
Why a member following you is hidden instead of riding along in your vehicle (a diagnostic; it changes nothing). The first
line: whether 0-XNPCCore's `TryBoard` was found, its board range and this session's `vb1-*` counters (also in `sc xnpc`).
Then one line per member following someone (or the named member): her leader and the vehicle with who sits in which seat,
what she is attached to, whether she is hidden (onMission, scale 0, enabled, model visible, renderers on under her model)
and the Cloth still active on her, 0-XNPCCore's boarding gates as they stand now (`TryBoard`'s first that refuses her, with
the values: the seats, her distance against the board range, her vehicle order, SCore order and loot mode, whether she
rides gunner-first, and (round N35, 0-XNPCCore 3.5.00) her Driver role, whether the leader lets survivors drive and the
drivers waiting - a `driver-seat` gate means she has no Driver role and leaves the last free seats to the Drivers
waiting to board; then its 1 s ride tick: whether it tries to seat her and whether it keeps her hidden), this ride's
counts (tries, refusals, seats, hide asks, attaches, detaches) and her last `vehicle: ` log line. DEVELOPER.md (Vehicle
boarding diagnostic) explains the log's `vehicle: ` lines.
Example: `sc vehicle`, `sc vehicle Ana`

### `sc drivetest [<id|name> [meters] | stop]` [HOST] [CHEAT] (round RD1)
A test for residents driving with 0-XNPCCore 3.5.00 (supply runs drive lent vehicles the same way).
`sc drivetest <id|name> [meters]` seats a resident of yours at the wheel of a car or truck within 30 m of them and has them drive it `meters` (200 unless
given, 20 to 1000) straight ahead along the vehicle's nose, with nobody aboard. They must be at home and loaded, and not on
a work shift, in a talk, on watch, down or already seated. A vehicle lent to your community (hold E > Lend to supply runs)
is picked first, else the nearest one with 4 or more wheels, alive and with the driver's seat free; the console says which
one and why, and warns about an empty tank or low health (0-XNPCCore refuels or repairs first only if they carry gas cans
or repair kits). Then the log's `[drivetest]` lines follow them: the start or 0-XNPCCore's refusal (its words and key), the
trip's state, the arrival, them getting out on their own or a fault, the vehicle or their body gone, and a progress line every
10 seconds, each with the nearest player's distance. If they arrive but are still seated after 0-XNPCCore's hold, SC puts
them out and says so (`RISK 7`). The test ends after 10 minutes at most, with an `OVER` line, and their Driver role comes off.
`sc drivetest` alone shows whether the 0-XNPCCore members it uses were found, this session's counts and the last lines;
`sc drivetest stop` ends the running test. One test at a time. Test by day with an idle resident: a shift, a meal or
bedtime can call them away. The vehicle stays at the goal and the resident walks home; if you leave before they are
back, their chunk can unload with them in it - they are not counted missing for up to two in-game days; their body waits
there until that area loads again.
Example: `sc drivetest Ana`, `sc drivetest 4127 300`, `sc drivetest stop`

## 15. LandClaimUpgrade (`lcbu`, long name `landclaimupgrade`)

`lcbu` alone prints its help. It runs on the server for any admin, whether typed in the server's console or in a
player's game (a client's line goes to the server). `[x y z]` omitted means the claim nearest the player who typed it; a
dedicated server's own console or telnet has no player, so give `x y z` there.

| Syntax | What it does |
|---|---|
| `lcbu list` [READ] | Every land claim: owner, level, zone, record, tile entity, LPBlocks. |
| `lcbu at <x> <y> <z>` [READ] | Claim info at an exact block, with every zone piece. |
| `lcbu near [n]` [READ] | The `n` nearest claims to you (default 5). |
| `lcbu set <level> [x y z]` [CHEAT] | Rebuilds the claim's zone from its base with `level` growth steps (0-255). It records the steps that actually applied; when that is not `level`, its answer says to append `force` to record `level` anyway. |
| `lcbu setradius <r> [x y z]` [CHEAT] | Forces a square zone of half-extent `r`; `0` resets to the base zone. Clamped between the vanilla size and the cap. |
| `lcbu poi <x> <z> <r>` [READ] | Dumps every POI around that point and what a square of half-extent `r` would add. |
| `lcbu triggers <x> <z>` [READ] | What sets off the sleeper areas still to clear in the POI at (x, z): the secure quest's hints. |
| `lcbu quests` [READ] | Every remote player's secure quests on record (what keeps their POI from re-arming). |
| `lcbu net [reset]` [READ] | The server's LandClaimUpgrade network traffic per stream (packages, bytes), the players on its protocol and its re-checks of claim placements (`RevertIllegalPlacement`); `reset` starts the counters from 0. |
| `lcbu prune` [DESTRUCTIVE] | Drops registry records that have no matching claim. |
| `lcbu save` | Force-writes the upgrade file, `lcb_upgrades.txt` (on the server). |
| `lcbu load` [CHEAT] | Reloads the upgrade file from the current save, discarding unsaved changes. |
| `lcbu config` [READ] | The parsed config, the wilderness ladder and per-level costs. |
| `lcbu verify` [READ] | Cross-checks the registry, the vanilla claim map and loaded tile entities. Ends in PASS or FAIL. |

### `lcbuc`: your own game's side

`lcbuc` (long name `landclaimupgradeclient`) runs in the game of whoever types it, for any player, admin or not: it only
reads that game's own LandClaimUpgrade state, so a client sees its own copy of the zones.

| Syntax | What it does |
|---|---|
| `lcbuc` [READ] | This game's LandClaimUpgrade network state: the protocol and build, the server's answer (on a client), the zone mirror (zones held, packages received), the config digest and the Claim Menu's requests; on a server, the clients that said hello, what the mirror sent them and the Claim Menu requests it served. |
| `lcbuc net` [READ] | This game's LandClaimUpgrade network traffic per stream (packages and bytes, sent and received). |

Examples: `lcbu near 3`, `lcbu set 2`, `lcbu verify`, `lcbu net`, `lcbuc`

### `sc holds` [READ] (round SP1)
The survivors' areas kept loaded (`NpcKeepLoaded`, `NpcKeepLoadedMargin`, `NpcKeepLoadedMax`). A survivor body (any of
SCore's NPC classes on the player-like body: strangers, prospects, members away from home, guests, enclave people,
raiders, 0-XNPCCore's own) inside a player's loaded area and near its edge gets a 7 x 7 chunk area loaded around it,
kept until that player is more than `NpcKeepLoadedMargin` chunks farther away, so it is not unloaded and built again each
time that player crosses a chunk line. The area stays put while the survivor walks about in its middle 3 x 3 chunks and
moves only when the survivor leaves them; another survivor standing in those chunks shares it. Survivors in a vehicle
(0-XNPCCore holds a lone driver's area itself) and hired ones 0-XNPCCore keeps a job area loaded for get none. The first
lines: the settings,
how many areas are held now, and since the world started how many were made (and of those, moved with their survivor to
a new chunk), let go, and the survivors the last pass left without one at the cap. Then one line per held area: its chunk
(and the block at its corner), the survivors in it with their ids, how far it is past (or inside) the edge of the nearest
player's loaded area, visual or collision meshes, and how long it has been held. Then each home hold (`HomeKeepLoaded`)
with its core: survivors in it need no area of their own. Last, on the server: every survivor kept in a remote player's
game past vanilla's 80 m (with the distance) and how many times a survivor stayed in a player's game past it since the
game started (once per survivor and player each time the player goes past the 80 m). A client's own list is empty: the
server holds the areas. The log says `npc hold: keeping the area around <name> (<id>) loaded ...` when
an area starts and `npc hold: let go of chunk ...` when it ends (moves with a walking survivor are only in the verbose
log).
Example: `sc holds`

### `sc spawnprobe [on | off | report]` [READ] (round SP1)
Times every entity build, for the hitch when a survivor (or anything else) appears. A debugging tool: off by default, at
every game start and once the world closes (quitting to the menu switches it off; its counts stay for `report`); nothing
is saved. `on` patches the build path (about 60 methods, several of them called often, with SC's own patches on them; a
short hitch once; it says how many): the game rebuilds each of those methods, so other mods' patches that rewrite them
run again, and every call costs a little more. Leave it off in normal play. `off` takes every one of those patches back.
While on, each build of 30 ms or more logs one line:

`spawn probe: <class> "<name>" (<id>) <total> ms, frame <ms> ms: <stage> <ms> x<calls>, ...`

The frame is that frame's whole time (the next frame's delta). The stages, largest first, include the build's brackets
(`CompleteEntity`, `SpawnEntityInWorld`), `WaitForLoadingComplete (sync assets)` (a forced build loading its assets in the
frame), `ApplyToEntity (Read)`, `InitEModel (model)`, `EntityAlive.PostInit`, `EModelSDCS.*` and `EModelSdcsNpc.*`
(the model, its meshes), `SDCSUtils.*` (CreateVizTP, Stitch, setupEquipment, the hair, ApplySwatchToGameObject with every
mod's patches on it), SCore's `V4 Read`, `V4 PostInit`, `V4 PostInitBody`, `V4 UpdateWeapon`, `V4 SetupHarvestItems` and
the like, `SCore UpdateHandItem`, Vanity Vault's hair (`Vanity Vault TryLoadHair`), Locked and Loaded's arming (`L&L
NpcMagazines.Arm`), Voice Control's per-body setup (`VC ...`), `AssetBundle.LoadAsset`, `Resources.Load`,
`Object.Instantiate` (the non-generic ones: a generic `Instantiate<T>(original)` clones without them and is not counted),
and each of SC's own patch bodies on those methods as `SC <Class>.<Method>`. Times are inclusive (a stage includes the
stages it calls), so they add up to more than the total. `report` (also bare `sc spawnprobe`): the builds by class
(count, average, max, how many over 30 ms), the top stages inside builds, the same stages outside builds, and the targets
that were missing (a mod that is not installed). Its first line, on or off: how many bodies came as a skeleton and were
dressed later, how long they waited, and the files loaded ahead and held (`XnpcDressLater`, round NB1). `sc spawnprobe` runs
on the server (in single player, in your game);
`scl spawnprobe` probes your own game, where a client builds each body the server sends.
Example: `sc spawnprobe on`, then walk about, then `sc spawnprobe report` and `sc spawnprobe off`

## 16. Your own game in multiplayer: `scl` (long name `survivorcommunitylocal`)

`sc` always runs on the server, so the subcommands that act on your own game (your windows, your portraits, your sound) would act on the server's machine there. `scl` runs them in the game of whoever types it. Any player may use it, admin or not: it changes nothing but your own game. On a client it reads your game's copy of the community. In single player and for the host it does exactly what the `sc` twin does. `scl` alone prints its usage.

| Syntax | What it does |
|---|---|
| `scl ui` [READ], `scl ui reset` and `scl ui move` | As `sc ui`: where your talk card, member inventory panel and HUD panels (three since round AE1) sit; `reset` puts them all back to their default places; `move` opens the Move HUD panels mode in your game. |
| `scl portrait <id\|name\|all>` | As `sc portrait`: re-shoots portraits in your own community window. |
| `scl portrait frame [fov dist yaw eyelift aimlift]` | As `sc portrait frame`: shows or sets your camera framing for this session. |
| `scl voice` [READ] | Your game's voice switches, the voices found (round RV1: the raider voices listed apart) and the voice gate. |
| `scl voice play <line> [id\|name]` | A survivor (that one, or the nearest with a voice within 20 m) says a clip now, in your game only. |
| `scl voice stop`, `scl voice rescan` | Stops the line playing; re-reads your voice folder without a restart. |
| `scl voice where [id\|name]` | As `sc voice where`: that NPC (or the nearest survivor or raider) says a line now in your game, and where it comes from. |
| `scl value <item>` [READ] | As `sc value`: what one piece of an item is worth at the packing station, from your own game. |
| `scl traps [id\|name]` [READ] | As `sc traps`: the trap hits on members your game decided (a client decides the fences). |
| `scl spawnprobe [on\|off\|report]` [READ] | As `sc spawnprobe`, for your own game: on a client, the bodies your game builds as the server sends them (round SP1). |

`scl storage` has no `sc` twin: the linked storage window you have open is always your own game's.

- `scl storage stats` [READ]: while linked storage is open, the page you see and how many there are, the page's size
  (columns x rows) and what draws it (SC's window, vanilla's looting window or RE Inventory's grid), the page's stacks
  and empty cells (and with RE Inventory the cells it draws), the cells of all the pages, whether a search is on, with
  AshfallUI the loot tab in use and how many stacks it hides, whether AshfallUI's loot tabs were found, and the NGUI
  widgets and draw calls of the panel the grid draws in.

On a client, `sc ui`, `sc portrait` and `sc voice play|stop|rescan|where` answer "type scl ... instead" and change nothing. On a dedicated server's own console `scl` only says that it belongs in a player's game.

---

## Handy vanilla commands while testing

These are the game's own commands (`help <command>` shows the full usage of any of them, including `help sc` and `help lcbu`).

- `dm` (`debugmenu`): debug mode on/off. Needed for F6 spawning and for `buff god`.
- `cm` (`creativemenu`): the creative menu on/off.
- `giveself <item> [quality] [count] [putInInventory] [spawnWithMods]`: gives you an item (quality defaults to 6, count to 1). SC examples: `giveself scHandheldRadio` (the handheld radio), `giveself scBundleMedsMedium 1 1 true` (one medium meds bundle straight into your bag). Bundle names follow `scBundle<Food|Meds|Ammo|Materials|Fuel|Water|Luxury><Small|Medium|Large>`.
- `buff god` / `debuff god`: god mode on/off (turn on `dm` first). Handy when raiders are hostile.
- `cvar set <name> <value>`, `cvar get <name>`, `cvar list <part of a name>`:
  your own player's cvars (`cvar list sc_` lists SC's). `cvar set sc_morale_extra_test 10` stands in for a mod that gives morale (`sc morale extra`),
  and `cvar get sc_in_home` shows whether SC counts you as at home. In multiplayer it runs in your own game, so a value
  you set reaches the server with the game's buff sync, a few seconds later.
- `settime <day> <hour> <minute>` (alias `st`): moves the clock, for example `settime 5 8 0` for day 5, 8:00. Careful: `settime day` and `settime night` jump to day 1 (noon) and day 2 (midnight), which can undo days of progress; `settime <time>` takes ticks (1000 = one hour).
- `sg <pref> <value>` (`setgamepref`): changes a game setting for this session, for example `sg MaxSpawnedZombies 64`.
- `le` (`listents`): lists all entities with their ids.
- `killall`: kills all enemies (never players). `killall alive` kills **every** living thing except players, your community included.
- `se <playerId> <entity#> [count]` (`spawnentity`): spawns an entity by its number around a player (0 for yourself); `se` alone lists the numbers.
- `tp <x> <y> <z>` or `tp <x> <z>` (`teleport`): moves you; `tp <player name or entity id>` takes you to them.
