# Survivor Community

**Version 0.1.0-pre.9, for 7 Days to Die 3.5.** Download it from the
[Releases page](https://github.com/Relentless757/SurvivorCommunity/releases). Console commands for testing are in
[CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md).

Survivor Community (SC) is a community-building mod in the spirit of State of Decay. The survivors you recruit live in your
land claim. They have skills, traits and a specialty, and they share a morale that depends on how well the base is
supplied. You can station them at home, take them along, send them on supply runs, put them on watch or set them to
craft and work. Out in the world there are survivor and raider enclaves, raider bands and drifters on the roads,
infested buildings, outposts you can set up, and radio contacts to trade with.

This is a test build. Expect bugs, and please play it on a new save made for testing, not one you care about.

---

## Contents

1. [Before you start](#1-before-you-start)
2. [Getting started: your community home](#2-getting-started-your-community-home)
3. [Recruiting survivors](#3-recruiting-survivors)
4. [Your members](#4-your-members)
5. [The stockpile, bundles and the packing station](#5-the-stockpile-bundles-and-the-packing-station)
6. [Talking to members](#6-talking-to-members)
7. [Orders: following, home, crafting and jobs](#7-orders-following-home-crafting-and-jobs)
8. [Supply runs and runners](#8-supply-runs-and-runners)
9. [Defending the base](#9-defending-the-base)
10. [The radio and the handheld radio](#10-the-radio-and-the-handheld-radio)
11. [Outposts](#11-outposts)
12. [Enclaves](#12-enclaves)
13. [Bands on the road, random events and wild raiders](#13-bands-on-the-road-random-events-and-wild-raiders)
14. [Infestations](#14-infestations)
15. [NPC weapons, gear and looks](#15-npc-weapons-gear-and-looks)
16. [Voices and subtitles](#16-voices-and-subtitles)
17. [The community window](#17-the-community-window)
18. [Blocks and items SC adds](#18-blocks-and-items-sc-adds)
19. [Included: Upgradable Land Claim Block](#19-included-upgradable-land-claim-block)
20. [Settings](#20-settings)
21. [Multiplayer](#21-multiplayer)
22. [Known limitations](#22-known-limitations)
23. [Credits](#23-credits)

---

## 1. Before you start

### Requirements

- 7 Days to Die **3.5** (this build is for 3.5 only).
- **0-SCore** 3.5.11.1859 or newer.
- **0-XNPCCore** 3.5.02 with its **Voice Control** (the Voice Control DLL is included in the 0-XNPCCore folder).
- **Easy Anti-Cheat off** (SC is a Harmony mod).
- **Multiplayer:** the server and every player need this same build and its bundled LandClaimUpgrade 1.6.2
  (sections 19 and 21).

### Installing

1. Install 0-SCore and 0-XNPCCore first.
2. Extract the zip into your 7 Days to Die `Mods` folder, so you end up with `Mods\SurvivorCommunity\ModInfo.xml`,
   `Mods\LandClaimUpgrade\ModInfo.xml` and `Mods\zzzz_SteelUI_SurvivorCommunity\ModInfo.xml` (that last one only matters
   with SteelUI, and does nothing without it).
3. Start a **new game**.

### Works with (optional)

- **Locked & Loaded:** survivors and raiders use magazines.
- **Sonja's Vanity Vault 3.3:** body paints, face paints and tattoos on survivors and raiders; its skin tones get matching
  voices and hair colors (sections 15 and 16).
- **Classic Clothing System:** survivors, raiders and GRANITE's soldiers wear its clothes, and the member window shows its ten
  slots (section 15).
- **WalkerSim2:** wild raiders still spawn while WalkerSim2 handles the zombies.
- **IZY Classic** (with its Combat Sandbox): its guns show up in NPC weapon rolls.
- **Weapons of the Apocalypse:** with it installed, survivors and raiders also spawn with its melee weapons, about 4 in
  10 of them, from scrap clubs to military machetes, and a raider can drop one when killed. Its one-of-a-kind weapons
  stay yours to find.
- **EFTX** (the EFT Extraction Pack, its Standard or Slow Progress edition, with Stallionsden's NPC Core + KF Fixes):
  survivors and raiders also spawn with its guns, each at EFTX's own tier, and most of their guns then come from it; the
  vanilla guns stay in the mix. A raider can drop one when killed (section 15).
- **Elisk's Zombie Pack:** GRANITE's contracts also send you after its special zombies (section 10).
- **Vehicle mods:** GRANITE can fly in their vehicles (section 10).
- **UI mods** (one at a time; none of them runs alongside another UI overhaul):
  - **Ashfall UI:** SC's windows, tabs and Home Status panel take its look.
  - **CATUI:** the Home Status panel sits below CATUI's compass clock and alert bar.
  - **Steelshot UI Hybrid:** SC's Community and Radio tabs sit in the top-left corner under its tab bar, its glass
    backdrop sits behind SC's pages, and the Home Status panel sits below its compass.
  - **MothUI:** SC's Community and Radio tabs join its page bar with their own titles, the talk card sits beside its
    dialog card (which shows SC's filled lines), and the Home Status panel is one of its HUD widgets (Edit HUD moves,
    resizes or hides it). The Community and Radio pages shrink to fit between its top bar and footer when needed.
  - **SteelUI:** SteelUI rebuilds the tab bar after SC loads, so the `zzzz_SteelUI_SurvivorCommunity` folder from the zip
    puts SC's Community and Radio tabs back into it. Keep that folder installed with SteelUI.
  - **MinimalistHUD + PhysicalPDA** brings its own support for SC, kept up to date by its author.

### Two rules for your save

- **Use a new save.** SC sets up enclaves, spawns and other world records when a save first starts.
- **Do not remove the mod from a save that used it.** SC adds blocks (guard tower, watch post, packing station,
  the Outpost Claim Block), and loading that save without the mod can damage the chunks those blocks are in.

---

## 2. Getting started: your community home

Your community lives inside your land claim. That area is the **home zone**: the claim's normal square, or the whole
grown claim if you use the included Upgradable Land Claim Block (section 19).

The community window's **GUIDE** (section 17) explains all of this in the game, before you have a community too.

- **Starting a community is up to you, and it takes power.** With a **wire tool**, run a wire from a running
  generator, battery bank or solar bank to a land claim block you own, as you would to a light: click the power source
  first, then the claim (5 watts). When its lamp and radio light up, hold **E** on it and pick **Start a community
  here**. That claim is the home from then on. (`StartNeedsPower`, section 20, turns the power rule off.) You can move
  home later: hold **E** on another land claim block you own and pick **Set as community home**. (The old way, where
  your first land claim became home on its own, is the setting `AutoHomeFirstClaim`, section 20.)
- The land claim's radial menu (hold **E** on the block) gets these entries:
  - **Community:** opens the community window. It does not start a community.
  - **Radio:** on the home's claim and on an outpost's, for everyone in the community: opens the radio window while the
    claim has power (section 10).
  - **Start a community here:** only while you have no home yet. Makes this claim the home.
  - **Set as community home:** on your other claims once you have a home (never on the home's own claim). Moves the
    home here.
  - **Linked storage:** one window showing every storage box in the base (section 5). Only once you have a home.
- **When the claim loses its power** the community goes on. Its lamp and its radio go dark, and nobody hears you on the air
  until the power is back.
- Nobody will agree to join until you have a home. Until then, a survivor you ask says you need a home for your people
  first, and a message tells you to start a community from a land claim's radial. The radio's survivor calls, outposts,
  watch posts and the Guard Tower wait for a home too.
- If the home's land claim block is removed or destroyed, the community keeps its home there but nobody new joins until you
  place a claim on the same spot or pick **Set as community home** on another claim of yours.
- **The land claim block has a look of its own:** a command desk. A steel locker full of papers, a desk with a field radio
  and a lamp, and a map board behind it, all on one wooden platform. It takes a space 3 blocks wide, 2 high and 1 deep,
  turns to face you as you place it (as the game's chemistry station does), and can be turned but not tipped over. The
  **Outpost Claim Block** (section 11) looks the same. A land claim block from a game without this mod takes on the look
  where it stands, so it may overlap something built right beside it.

**A good start:**

1. Place a land claim where you want to live, run a wire to it from a generator, battery bank or solar bank (wire tool), hold
   **E** on it and pick **Start a community here**. You can make a generator with Electrician at 25, or buy one from a trader. A
   wire tool takes 9 forged steel at a workbench; traders sell it now and then, and it turns up in construction crates and
   toolboxes.
2. Craft a **Packing Station** (from your backpack) and put it inside the claim: it packs supplies into bundles.
3. Put a few beds (bedrolls count) inside the claim, one per future member.
4. Find a survivor, ask them to join, and do their favor.
5. Pack some food and water into bundles and deposit them, so your people have something to eat.
6. Hold **E** on the land claim and pick **Radio**: call for survivors who are looking for a home.

The **community window** opens from the **ESC menu** (Community), from the land claim radial, from a member's talk
(*"Let's talk about the community."*) and from the **Community tab**, which sits on its own small plate just left of the
player menu's tab bar (Crafting, Character, Map and so on). See section 17.

---

## 3. Recruiting survivors

### Where you meet survivors

- **In the wild:** SC's own survivors spawn in every biome, in the wilderness, in towns and in city centers, by day and by
  night. While SC is installed, they (and SC's raiders) are the only wild NPCs that turn up; character packs' NPCs that
  are already in your world stay as they are.
- **Radio contacts:** the land claim's radio can call for survivors looking for a home while it has power (section 10).
- **Enclaves:** groups living in buildings. Once a group is your ally, you can recruit some of their people (section 12).
- **Drifters on the road:** whole bands can come to live with you (section 13).
- **Hired companions:** someone you hired the normal way can be asked to join too. Joining ends the paid hire; members
  are never billed. SC's own survivors are not for hire: their talk has no **Hire** row (and a spoken "hire" is turned
  down), so they join only by the steps below. Trading with them still works. `HideXnpcHireOnStrangers` = false brings
  the paid hire back; another pack's survivors always keep it.

### Asking someone to join

Talk to a survivor and pick **"I could use someone like you in my community."** Nobody joins a place they haven't seen:
every survivor first wants to **see your home** (you need one: section 2). A message and the talk card show what they
will need: morale 50 or more, morale 80 or more (a skilled survivor), or nothing (a desperate one).

1. **Show them your place.** Pick **"Come with me. I'll show you."** Outside your land claim they come with you, on foot or
   in your vehicle, for free (they count toward the party size of 8, not toward your followers). Inside your claim they
   come with you too, so the tour (step 2) starts right away; if your party is full, they look around where they stand.
   **"Not right now."** leaves it for later.
   - **"Wait here. I'll handle it myself."** has them wait where they stand, and **"Change of plans - come with me."**
     picks them up again. They also stop and wait if they lose you (more than 150 m away for a minute), if you leave
     the game, or when the game is saved and closed.
   - If your party is already full, they wait where they are. Make room and ask them again.
2. **They look around.** A survivor you brought yourself takes a short tour: a few seconds after you are both inside
   your land claim they ask "Mind if I have a look around?" and walk to four places your base has (a facility, the
   crops, the beds, the storage, a guard on watch), with a word and a gesture at each. Then they come back to you, say
   they've seen enough and follow you again, about two minutes in all. While your morale is below what they will need,
   their words sound doubtful (a desperate survivor's never do). A fight, an enemy in sight, a talk with them or you
   leaving the claim stops the tour: they follow you again and carry on once things are calm, skipping the places they
   already saw. An order you give them stops it too, and they do as you said: the tour waits until they follow you
   again. After three stopped tours, or a minute and a half without the chance, they just look around instead. Your
   hired companion, a survivor who was already inside your claim when you asked, and a base with none of those places
   keep the plain look around: after about 20 seconds inside your land claim with you there, they have seen enough.
   `VisitTour` (section 20) turns the tour off.
3. **Their verdict.** Ask **"So, what do you think?"** They judge your community's **morale** right then:
   - an ordinary survivor (tier 1) says yes at morale **50** or more;
   - a skilled survivor (tier 2 or 3) needs **80** or more;
   - a **desperate** survivor says yes at any morale (most tier 1 survivors are, few skilled ones);
   - with a **full roster** they say no.
4. **A no.** They stay at your home as a guest for **2 days**. Once things are better, **"Things are better now. Take
   another look."** asks again, as often as you like. After 2 days they leave for good.
5. **A yes.** They stay at your home as a guest and ask one **favor** in the same talk ("One thing first, though." -
   **"Go on."**).

At most **3 survivors** can visit or wait at your home at once; a fourth one's "Come with me" is grayed out. Survivors
whose favor you had already taken on before this update keep the old way: no visit, and they wait where you left them.
In multiplayer, a survivor whose favor you did before you had a community (section 21) still comes to see your home
first, and always says yes.

The favor is rolled when they have seen your home, and depends on who they are: an ordinary survivor (tier 1) asks you
to secure a building or bring supplies, a skilled one (tier 2 or 3) to secure a building or bring the gear they need.

Any of them may also ask you to find a keepsake they left behind, to settle a debt they owe an enclave, to deal with
a raider crew, or to find their partner, who went missing in a building near where you met them. A favor never
sends you to a building inside anyone's land claim.

- **Secure a building.** They name a building full of zombies **around your home**: the nearest one of the right
  difficulty, tier 1 or 2 for an ordinary survivor, tier 3 or 4 for a tier 2 survivor, tier 4 or 5 for a tier 3
  survivor. They look within about 300 m first, then 600 m, then 1,000 m. The message names the building and its tier.
  - **"Mark it. Come with me."** puts a journal quest on the building, and they come with you, on foot or in your
    vehicle, and fight beside you; their kills count. As on the way home, they wait where they are if you ask them to,
    if they lose you, or if you drop the quest; **"Change of plans - come with me."** picks them up again.
  - **"Mark it. I'll handle it myself."** puts the quest in your journal, and they wait at your home.
  - If you already cleared it, pick **"Actually, I've already cleared that."**
  - When the building is clear, talk to them, wherever they are: **"That place is clear now. Come join my
    community."** If they were with you when it was cleared, it is **"We did it. Come join my community."** instead,
    and they join with **+4 Bond** (section 4).
  - If someone else's task takes their building before you take the favor on, they pick another favor and tell you
    so when you next talk to them.
  - The favor only counts through its own quest. Clearing the building without the quest does nothing.
  - The quest has no rally point, so nothing you build there is ever reset.
- **Bring supplies** (ordinary survivors). One of: **15 food items**, **5 medical items** or **60 rounds of ammo**.
  **"Sure, I'll see what I can find."** puts a quest in your journal with a marker on the survivor. **"Here are the
  supplies you asked for."** shows whenever you carry enough (right away, if you already have it when they ask).
- **Bring the gear they need** (skilled survivors). Two items (tier 2) or three (tier 3) that fit their specialty, such
  as antibiotics and first aid kits for a medic or a cooking pot and honey for a cook. The message and the quest list
  them, and each specialty asks for it in its own words. **"Sure, I'll see what I can find."** puts the quest in your
  journal; **"Here's the gear you asked for. Come join my community."** shows when you carry all of it. A specialty
  with no list asks for supplies instead.
  - The gear is taken the lowest quality first; of equal quality, the backpack before the toolbelt; the item in your
    hand only when nothing else will do. Only plain items count: no mods and no cosmetics.
- **Find a keepsake.** Something they left behind when their old place was overrun - a faded photograph, a wedding
  ring, dog tags, a crayon drawing, a pocket watch, a wristwatch, a silver locket, a teddy bear, a harmonica, a bundle
  of letters, a rosary, a baby shoe or a brass lighter - in a building of their tier **near where you met them** (around
  your home if SC does not know where you met them). The message names the item and the building.
  - **"Come with me."** puts a journal quest on the building, and they come with you as for a building to secure;
    **"I'll handle it myself."** puts the quest in your journal, and they wait at your home.
  - Once you have taken it on, a small box waits in a room of the building, and a marker shows it once you are inside.
    **Search** it for the item. If the item leaves everyone's hands (in a chest, dropped, lost) for half a minute, it
    goes back in its box, and your community is told.
  - Back with them, **"I found this in your old place."** hands it over and they join. If they were with you when you
    found it, they join with **+4 Bond**, as for a building cleared together.
  - The item is worth nothing to anyone else: no trader buys it and it cannot be scrapped.
- **Settle a debt.** They owe a known enclave that is not hostile to you, within 3,000 m of your home, bundles of
  food, medicine, ammo, building materials or fuel worth a small, medium or large bundle (by their tier). **"I'll handle
  it myself."** puts the quest in your journal, with a marker on the enclave; they wait at your home.
  - Pack the bundles at your packing station and talk to the enclave's leader: **"I'm here to settle <name>'s debt."**
    hands them over. The enclave's standing toward you does not change.
  - Back with them, **"Your debt's settled."** and they join.
  - If the enclave turns hostile to you or is gone before the debt is settled, they tell you they have another favor in
    mind, and the quest leaves your journal.
- **Deal with a raider crew.** A crew of raiders is holed up in a building **around your home**: one of the same tiers
  as a building to secure, at least 180 m from your home and from any other community's. The message names the
  building.
  - **"Come with me."** and they come with you and fight beside you, as for a building; **"I'll handle it myself."**
    and they wait at your home. Either way the crew is there from then on: 3, 4 or 5 raiders by the survivor's tier,
    marked on your map in red. They shoot on sight and hold their building: they give up the chase about 100 m from
    it (farther for a big building) and go back to their spots, and they don't come into any community's home.
  - When the last of them is dead, whoever killed them, talk to the survivor: **"Those raiders won't bother anyone
    again."** and they join. If they were with you when the last one died, they join with **+4 Bond** (section 4).
  - Saving and loading keeps the crew; the ones you killed stay dead.
  - If the crew is gone some other way (an admin's console command, or bands turned off with `Bands`, section 20), the
    favor is withdrawn: you are told, and the survivor asks you for another favor the next time you talk.
  - If the survivor dies or leaves while the crew stands, the crew is nobody's favor any more: it stays until no
    player is looking its way, so it never vanishes in front of you, then it is gone.
- **Find their partner.** They did not come out here alone: their partner went into a building to scavenge and never
  came back - a building of their tier **near where you met them** (around your home if SC does not know where you
  met them). The message names the partner and the building. They only ask this when your community has room for
  both of them.
  - **"Come with me."** puts a journal quest on the building, and they come with you to look; **"I'll handle it
    myself."** puts the quest in your journal, and they wait at your home.
  - Once you have taken it on, the partner waits somewhere inside the building (they are there by the time you
    arrive), in a spot with room to stand and never right beside a door, and a marker shows them once you are inside.
    If the dead find them first, they fight where they stand rather than run for a door, and they open unlocked doors
    (double doors too) on the way out. **"Your partner sent me. Let's get you out of here."** and
    they come with you, on foot or in your vehicle. If your party is full, they wait where they are; if they lose you
    or you ask them to wait, **"Change of plans - come with me."** picks them up again, even after you are home,
    until they join.
  - Bring the partner **into your home's land claim** with you and the favor is done; your community is told. Then
    talk to the survivor who asked: **"You're both home. Come join my community."** and both join, when the partner
    is near and your community has room for both. If the survivor came with you, they join with **+4 Bond**.
  - If the partner dies or can no longer join with them, the favor fails and the survivor leaves; if the survivor
    dies, the partner leaves.

While they wait at your home, guests now and then say something to you (or another player of your community) as you
pass by.

A favor they asked you before this update stays as it was. One they have not asked you yet (they have seen your home
but not said yes) is asked again by these rules.

Once the favor is done they **join for free**:

- If they join **inside your base**, they settle at a post near your land claim block.
- If they join **elsewhere**, they follow you until you walk into the base, then they settle.

Your community holds up to **12 members**. When it is full, nobody else can join.

### Trust

A survivor who is not in your community is **Neutral** toward you, and **Friendly** once their favor is done.

- **Keep hurting them and they are Hostile for good.** They warn you first (see Warnings, below). Any hit of yours
  counts: melee, a shot, a thrown weapon, an explosion, running them over. Your turrets and traps never count and barely
  hurt them, and a molotov's fire does not count either.
- A hostile survivor attacks you on sight, cannot be talked to, drops any favor they offered and will never join you.
- Your own members cannot be hurt by you (unless you turn on `CommunityFriendlyFire`), nor can hired companions, so a
  stray shot cannot turn them. Traders keep their protection.
- A partner a survivor asked you to find (section 3) forgives every hit: it barely hurts them, and they do not turn
  hostile.
- A falling tree does not hurt your members, stand-ins, recruits, enclave people who aren't hostile or anyone's hired
  companion (turn on `FallingTreesHurtSurvivors` for the vanilla crush). Raiders, bandits and strangers nobody hired are
  still hit.
- No trap hurts your members, your outposts' stand-ins or a pilot you rescue (section 10): spikes, barbed and razor
  wire, blade traps, electric fences (no shock either), dart traps, turrets (they do not aim at a member, and a turret a
  player is manning does not hurt her either) and land mines (a member does not set one off). Turn off
  `MemberTrapImmunity` for vanilla traps. Raiders, zombies and anyone who is against you are hurt as always; for other
  friendly people, see Warnings, below.

### Warnings

Friendly people warn you before they turn on you: survivors you meet, an enclave's people, a band of drifters, and
another community's people.

- **In a fight you get 5 warnings, otherwise 1.** Each names the one you hit and says how many are left ("Marcus: Watch
  it! 4 warnings left."), and the last one says so ("Marcus: Last warning! One more hit and you're an enemy."). The next
  hit turns them on you.
- **What counts as a fight:** an enemy within 25 m of you or of the one you hit (a sleeping one within 8 m), or one
  farther off that is after either of you; the 10 seconds after your last blow, or theirs; a blood moon; and a siege, or
  an attack on a base or an outpost, right there. When the fight ends, the warnings it gave still count toward 5.
- **One attack is one warning:** a swing through several people, a shotgun blast, an explosion or a held trigger, and
  anything within 2 seconds of a warning.
- **The count is yours and that group's.** Hitting three people of one enclave is three warnings from that enclave.
  After 2 minutes without a hit it starts over.
- **Until the warnings are used up, your hits do 99% less damage to them.** They never kill, knock down or stun them, or
  leave them bleeding or burning, and they don't fight back.
- **Your turrets and traps do 99% less damage to friendly people too**, whether your warnings are used up or not. They
  never kill them, knock them down or turn them on you, and they give no warnings, because you didn't aim. That covers
  auto turrets, robotic turrets, sledges and drones, blade traps, dart traps and electric fences (no shock at all).
  Mines, spikes and barbed wire hurt them as always, because the game doesn't record whose they are; so does any turret
  or trap whose owner is not in the game.
- In multiplayer each player has their own warnings, and the server counts them.

### The snapshot card

While you talk to a survivor, a card on the left of the screen shows who they are: name and role, portrait, health,
stamina, mood (a face and a word), their traits, the four skills and their specialty as stars. A stranger's profile is
rolled the first time you talk to them and they bring exactly that profile when they join. Their traits read **????**
until their favor is done. Until they have given their verdict,
the card also shows the morale they need (**Morale 50+**, **Morale 80+**) or **Desperate**.

If a UI mod lays out the talk window so that the card covers your responses, drag the card by its name bar: it stays
where you put it, also in later talks. Right-click the name bar, or type `sc ui reset` in the console, to put it back.

### Names

With 0-XNPCCore 3.4.07, a new survivor never gets a first name that someone near you, a member of a community, a
survivor you have met or an enclave's person already has (women draw from 37 names, men from 44). People already in
your world keep their names, also when two of them share one.

### Streamer names

For streamers: put your viewers' names in a text file and SC gives them to the new survivors it makes, so your viewers
turn up in the game as people you can meet and recruit. It is off by default.

- **Switch it on:** set `StreamerNames` to `true` in SC's settings (section 20) and restart the game.
- **The file:** `%APPDATA%\7DaysToDie\SurvivorCommunity\StreamerNames.txt`, outside the mod folder, so it survives mod
  updates. SC makes it, with a short explanation at the top, the first time you load a world with the switch on.
  `StreamerNamesFile` can name another file (a full path such as `C:\Stream\viewers.txt`).
- **The format:** one name per line. Add the sex after a comma when it matters: `Sarah, female` or `Mike, male` (`f`
  and `m` work too). A name without one can go to anyone. Lines starting with `#` are notes, and blank lines are skipped.
  A name keeps letters, digits, spaces and `_ - . '` (anything else is dropped) and is cut at 32 characters; the same
  name twice counts once.
- **Who gets them:** each new survivor SC makes takes the next unused name in the file's order (put your favorites first)
  that fits their sex: wild survivors, radio contacts, enclave people (leaders too) and drifter bands. With
  `StreamerNamesFor` you choose `survivors` (the default), `raiders` (SC's wild raiders, raider enclaves and bands, and
  outpost raids; they show as "Name the Raider") or `all`.
- **Once per save:** a name given out is recorded in your save and never given again there, even after that survivor
  dies. The exception: the game keeps only the NPCs you have met, so when an NPC you never met disappears (you leave its
  area, or it despawns), its name goes back on the list for a later survivor. When no fitting name is left, new
  survivors get their normal names.
- **Nobody is renamed:** people already in your world keep their names, and a viewer you recruit keeps the name for life,
  through saves, reloads and the area unloading.
- **Mid-stream edits:** SC reads the file again when it changes, so names you add while you play go to the next new
  survivor. `sc names` in the console (F1) shows the list and how many names are used and left, `sc names test` the next
  names in line.

---

## 4. Your members

### Skills

Every survivor has four core skills, each **1 to 7 stars**:

| Skill | What it does | How it grows |
|---|---|---|
| **Cardio** | +4% speed, +8% max health and +10 max stamina per star above the first | Time spent following you |
| **Wits** | +1 supply run unit at 3 stars, +2 at 6 (mining runs: +15% per star above the first) | Every day lived, and every supply run |
| **Fighting** | +10% melee damage per star above the first, and melee swings that cost 5% less stamina per star above the first (at most 30%) | Kills with a melee weapon |
| **Shooting** | +10% ranged damage per star above the first, and better aim (section 15) | Kills with a ranged weapon |

- Stars need 25, 60, 120, 220, 360 and 550 XP for stars 2 to 7. **Shooting needs three times as much** (75, 180, 360,
  660, 1,080 and 1,650): guns kill far more often than melee.
- New survivors start better the later in the game you meet them: early survivors start every skill at 1 star, middle
  ones at 2, late ones at 3, with one random skill a star higher. Traits add on top. Starting skills are capped at 4
  stars, except for a rare **standout** (4 to 8% of survivors) who has one skill at 5, 6 or 7 stars.
- When community morale is above **75**, everyone earns XP half again as fast.
- **Weapon perks (with 0-XNPCCore 3.4.06).** Shooting stars also give a member 0-XNPCCore's gun and bow perks
  (Gunslinger, Dead Eye, Machine Gunner, Boomstick, Archery) and Fighting stars its melee perks (Deep Cuts, Pummel Pete,
  Skull Crusher, Brawler, Javelin Master, Electrocutioner): **rank 1 at 3-4 stars, rank 2 at 5-6, rank 3 at 7**. They add
  to the +10% per star above (a 7-star shooter with a pistol does 1.9x its damage instead of 1.6x) and show on her
  **Your progress** page. Perk books still add their own bonuses on top. Ranks only ever go up. `MemberWeaponPerks`
  turns it off.
- **Stamina (with 0-XNPCCore 3.5.02).** 0-XNPCCore makes a survivor's melee swings cost stamina, and a survivor who is
  out of breath stops swinging until she gets it back. Cardio gives her more of it: **100 at 1 star, 160 at 7**. It does
  not change how fast it comes back. Fighting makes each swing cheaper: **5% less per star above the first, 30% less at 7
  stars**. A melee weapon perk she already has (above) counts toward that 30%; the two never add up past it. This works
  for everyone SC brings into the game: your members and outpost stand-ins, an enclave's and a band's people, strangers
  (from the stars on their card) and raiders (stars rolled by how tough they are: `RaiderFightingStars`,
  `RaiderCardioStars`). The talk card shows a survivor's stamina now and her full bar (in multiplayer, a client sees
  the full bar only). `StaminaMaxPerStar`, `MeleeStaminaCutPerStar` and `MeleeStaminaCutMax` set the numbers;
  `sc stamina` shows them on anyone.

### Specialty

Each survivor has one **specialty**, from 1 to 7 stars. New survivors start with any number of them, whatever their tier
(`SpecialtyStartStars`, section 20), and it grows with use. Their role shows as their title.

| Specialty | Title | At home, each day | Supply runs | Crafting skills |
|---|---|---|---|---|
| **Medicine** | Medic | Your best medic stretches medical units: one unit heals 1 + (stars x 0.5, rounded down) injuries. Only while a medic is at home do the base's medicinal crops give medical (1 a day per 5 crops), and your best medic makes it 1 per 4 from level 4 and 1 per 3 from level 7. With a working **infirmary** at home every unit heals 1 more (section 4, The infirmary) | | Medical |
| **Cooking** | Cook | Your best cook saves food: 1 a day per 2 stars, rounded up (1 at 1 and 2 stars, 4 at 7), never more than half of what the community eats. A cook at home can **prepare a feast** (section 4, The feast) | Better food runs | Food |
| **Gardening** | Gardener | The garden needs no gardener (1 food a day per 5 food crops), but your best gardener at home makes it 1 per 4 crops from level 4 and 1 per 3 from level 7. Only that one counts | Better water runs | Seeds |
| **Mechanics** | Mechanic | | Better materials and fuel runs | Workstations, vehicles, traps, robotics |
| **Chemistry** | Chemist | | Better medicine runs | Explosives, medical, electrician |
| **Craftsmanship** | Craftsman | Craftsmen pack more efficiently: the packing station needs 4% fewer points per unit per star of all your craftsmen (never below 60%) | | Armor, backpacks, every weapon kind, tools |
| **Construction** | Builder | On a **Base repair** duty she can repair stronger blocks: cobblestone from 1 star, concrete from 3, steel from 5. Building the wall faster is *coming later* | | |
| **Logistics** | Quartermaster | Opened bundles give more back: up to half again as much at 7 stars | | |
| **Bartering** | Trader | Radio and ally barters cost one unit less, two less from 5 stars (never better than one for one) | | |
| **Recon** | Scout | Radio scouting marks 5 sites instead of 3 | | |
| **Fitness** | Trainer | Your best trainer at home makes the **gym's** training a tenth more per star (x1.7 at 7 stars), Sparring day's too | | |
| **Firearms Instructor** | Instructor | Your best instructor at home makes the **range's** training a tenth more per star (x1.7 at 7 stars) | | |
| **Entertainment** | Entertainer | A round of drinks lifts morale 1 more per 2 stars (rounded up: +1 at 1 star, +4 at 7), and the **lounge's** morale is a tenth higher per star (+6 becomes +10 with a 7-star entertainer), and so are game night, the pool tournament and card night | | |

- **Thirteen life skills.** New survivors roll one of them: the first six are the most common, Construction, Logistics,
  Bartering, Recon, Entertainment, Fitness and Firearms Instructor a little rarer.
  Survivors you already have keep theirs. Point at the specialty row on a member's card to read what it does; a part that
  needs a feature not built yet says "(coming later)".
- The new life skills work when they are used, with the best of them at home: a barter, a scouting, an opened bundle, a
  round of drinks, a repair duty. Each of those earns her specialty XP (Construction from the repairs she makes).
- The daily specialty bonuses only count members who are **stationed at home** (not following you, not on a run).
- A matching specialty adds **+1 unit at 3 stars, +2 at 6** to that kind of supply run (section 8).
- Doing the job (cooking, healing, gardening, packing, a matching run, crafting) earns specialty XP.
- How crafting uses the specialty is in section 7.

### Traits

Each survivor has **2 traits**. Their effects show on the NPC as buffs with a description, and on the member's card.
Survivors you already have keep their traits; only new survivors roll from the full list below.

| Trait | Effect |
|---|---|
| Eats Like a Bird | Eats 1 food a day like everyone, but going hungry does not lower their mood |
| Bottomless Stomach | Eats 2 food a day |
| Optimist | Community morale +3, own mood +5 |
| Pessimist | Community morale -3, own mood -5 |
| Loner | Own mood -5 |
| People Person | Community morale +2 |
| Veteran | Starts with 2 extra Fighting stars |
| Sharpshooter | Starts with 2 extra Shooting stars |
| Marathon Runner | Starts with 2 extra Cardio stars |
| Quick Study | Earns XP half again as fast |
| Cowardly | Runs from enemies instead of fighting (at home: retreats inside from one that is after her; in a fight your side can win, hangs back with the gun instead); own mood -5 |
| Hardy | Own mood +3 |
| Medic Training | Specialty is Medicine |
| Homesteader | Specialty is Gardening |
| Tinkerer | Specialty is Mechanics; materials and fuel supply runs bring back 1 more unit |
| Hoarder | Supply runs bring back 1 more unit; own mood -2 |
| Cheerful | Community morale +2, own mood +3 |
| Insomniac | Own mood -3 |
| Night Owl | Own mood +6 while on a watch at night |
| Light Sleeper | Up at once when a horde is on its way to the base or attacking it (out of bed, ready to fight; not while one is held back); base defense rating +1 |
| Scavenger | A supply run that finds 4 units or more brings back 1 more |
| Haggler | While at home, radio barters bring one more back (3 for 2) |
| Fast Healer | An injury heals without a medical unit half of the time |
| Iron Stomach | Never gets sick from the latrines (section 4, Latrines) |
| Bookworm | Learns half again as much from magazines |
| Gun Nut | Trains Shooting faster at the range (x1.5) |
| Brawler | Trains Fighting faster at the gym (x1.5), on Sparring day too |
| Squeamish | Never takes the medic role: never Medicine, never revives anyone, never the party medic |
| Clumsy | Wears out the tools she chops, mines and digs with half again as fast (not on a Base repair duty, and not knives) |
| Steady Hands | A fifth less aim error with any gun or bow |

- **Traits that clash never come together.** Optimist and Pessimist, Cheerful and Pessimist, Hardy and Pessimist, Loner
  and People Person, Eats Like a Bird and Bottomless Stomach, Veteran and Cowardly, Brawler and Cowardly, Medic Training
  and Squeamish, Clumsy and Steady Hands.
- A trait marked *coming later* waits for a facility that isn't built yet; its card line says "(coming later)" until then.

### Hidden traits

About **one new survivor in three** joins with a **hidden trait**: something about them you don't know yet. It isn't on
their card, in the community window or among their buff icons, but it is part of who they are from their first day.

- **You learn it in time.** Something they do may give it away. They confide in you once your **Bond** (below) reaches +8.
  And after **10 days** as a member it comes out anyway.
- **Not all of them are bad.** Some get in the way, some help - from the first day, without telling you why.
- When it does, you get a message ("You've learned something about Mara: ..."), a line in the community's recent days,
  and the trait joins their card and buff icons like any other trait.
- There is never an empty row for a trait you haven't learned: a survivor shows only what you know.
- Only survivors who join from now on can have one. The members you already have stay as you know them, and someone who
  left and comes back brings only what you had learned about them.
- In multiplayer the server keeps them: no player sees a hidden trait before it is revealed, and every player of the
  community gets the message when it is.
- The `HiddenTraits` settings (section 20) change how many recruits have one and when they show, or turn them off.
- Going back to an older build shows hidden traits openly, and forgets which ones you had learned.

### Morale and mood

**Morale** (0 to 100) is the community's shared spirit. A morale icon with the number sits in your buff bar while you
have members, and the community window lists everything helping and hurting it. The icon, the morale bars in the
community window and the Home Status dot are **green** from 50, **amber** below 50 and **red** below 25 (the window's
bars: below `LowMoraleThreshold`, 25 by default), the same steps as the words beside them. It starts at **50** and adds:

| Part | Value |
|---|---|
| Food | From -8 to +20 by the days the food lasts, the days shown under the food in the community window and beside the Food line: what the garden, the outposts and the allies bring in each day counts; a Boost Yields night doesn't (about +4 per day beyond two days; +20 when what comes in feeds everyone); **-20 while hungry** |
| Water | **-20 while thirsty** |
| Medicine | +5 with medical units in stock; **-10** with an injured member and none in stock |
| Beds | **+10** when everyone has a bed; **-5 per missing bed** (at most -15) |
| Facilities | +3 each (campfire, working stove, workbench, forge, chemistry station, cement mixer), up to +15 |
| Lounge | +2, +4 or +6 by the lounge's level, more with an entertainer at home (section 4, The lounge) |
| Latrines | +2 when there are enough clean latrines; **-2 per latrine short** (section 4, Latrines) |
| Ammo, materials, fuel | +2 each when there is any in stock |
| Traits | The members' trait offsets |
| Recent deaths | **-15 per death**, fading 5 a day (gone after three days) |
| Territory | +2 per producing outpost (up to +6); a lost outpost costs 5, fading a point a day |
| Defended the base | +4 per base attack held (up to +10), fading a point a day; losses from fights you missed |
| A round of drinks | +15 while it lasts (section 4, The round of drinks) |
| From other mods | Up to +25 from other mods that support it, while they give it (section 4, For mod authors: adding morale from your mod) |
| A feast | +10 while it lasts, +1 per level of the cook above the first (section 4, The feast) |
| Rationing | **-15** while its penalty lasts (section 4, Rationing) |
| Recreation | Game night, the pool tournament and card night: **+10**, **+6** and **+4** while each lasts, more with an entertainer at home; **at most +15** together (section 4, Recreation) |
| Allies, enclaves | See section 12 |
| Infestations near home | See section 14 |

Facilities, the lounge and the latrines give **at most +20 morale together**; what is over comes off Facilities first.
What they cost you (short of latrines) is never capped.
Recreation is not part of that +20: it has its own limit, +15.

Each member's **mood** is the community's morale plus their own trait offset, **-15 while injured**, **-10 while the
community is hungry** (not for Eats Like a Bird) and **-10 while it is thirsty**, plus their **Bond** with you (below), and a guard's **watch
fatigue** (section 9, Watch posts). Moods read happy, content, uneasy or miserable.

What morale does:

- **Above 75:** everyone earns XP half again as fast, and supply runs bring back 1 more unit.
- **Below 25 for 2 days in a row:** the unhappiest member threatens to leave. Sort out food, beds and medicine: if morale
  is not back above 25 by the next day's rollover, they leave. The threat is withdrawn the moment morale climbs back.
- **Members never refuse an order because of their mood** (by default) - except someone whose hidden trait makes them
  refuse while their mood is under 25. Their first refusal gives it away (`HiddenTraitRefusals`, section 20, turns that off).
  A death's morale hit fades in about three days.

### Bond

Each member has a **Bond** with you, from -15 to +15, that adds to their mood. It comes from what happens between you
(with 0-XNPCCore 3.4.06):

| What happens | Bond |
|---|---|
| You give them a gift (section 6) | +1 per gift point (0-XNPCCore counts a gift's points by its value, at most 6 a day per member) |
| They are revived when downed, by anyone | +3 |
| They survive a blood moon with you: following you, or at home while you are home, both when it starts and when it ends | +4 |
| They go down | -2 |
| You kill an enemy that was on them | +1, for at most 3 such kills a day |
| You cleared their favor's building, found their keepsake, destroyed their favor's raider crew, or brought their partner home, together before they joined (section 3) | +4, once |

- Bond fades **1 a day** toward 0.
- It shows on the talk card under their mood ("Bond +4") and in the community window beside their mood word.
- 0-XNPCCore's **Your progress** page shows "Trust: ... Feels: ..." from it: **Feels** follows their mood (warm while
  happy, cold while miserable, neutral otherwise) and **Trust** their Bond (loyal from +8, wary from -8 or while they
  threaten to leave, steady otherwise).
- Your members don't change 0-XNPCCore's trust and affinity with you, so they never raise or lower the price of the
  companions you hire and pay. A member's death costs morale (above), not that trust.
- `MemberBond` and the `Bond...` settings (section 20) change it or turn it off. `sc bond` shows it.

### Daily needs

At each day rollover (whether or not the base is loaded) the community uses supplies from the stockpile. Every amount is
a whole number of units: nothing is carried over to the next day, and nothing is owed.

- **Food:** 1 unit per member a day (Bottomless Stomach eats 2), less what your best cook at home saves, and
  half of that (rounded up) at the end of a day you enacted rationing (section 4, Rationing). The garden's harvest goes
  into the stockpile first.
- **Water:** 1 unit per member a day, minus what your dew collectors and wells make.
- Members posted at an outpost, on the road to or from one, or out on a run eat and drink as well. Members still on their
  way to the base (a group that joined you) eat and drink nothing until they arrive.
- **Medical:** one medical unit per injured member, which heals them (a good medic heals several with one). What the
  medicinal crops give (below) goes into the stockpile first.
- **Ammo** has no daily upkeep. It is spent only when a member's gun is refilled at home or at an outpost (section 15).
- **The stockpile is all they live on (with 0-XNPCCore 3.5.00).** Your members, your outpost stand-ins and the enclave
  people you enlisted get no hunger or thirst from SCore, no needs warning from Voice Control, and never leave you over
  neglect; 0-XNPCCore never takes food or drink from your chests for them. A companion you hired and pay keeps
  0-XNPCCore's needs.

If the stockpile runs out:

- **Hungry:** morale -20, every mood -10, and every member is 10% slower and does 10% less damage until the stockpile
  holds enough food for everyone for tonight (what your garden adds counts, and so does rationing enacted today).
  Restocking ends it a few seconds later, with a message. On a day that began hungry it comes back, with a message, if
  the stockpile drops below that again (food taken out or eaten at a feast, or tonight's meal grows: the cook or gardener
  away on a run, a new member moving in, rationing called off); a day that began fed never turns hungry. Each rollover decides afresh.
- **Thirsty:** the same again on top of hunger (morale -20, mood -10, 10% slower and weaker), until the stockpile holds
  tonight's water (your wells and dew collectors count).
- **Injured** members (hurt on a supply run, at an outpost, or in a base fight you missed) are 15% slower and do 20% less
  damage until a medical unit is spent on them or the infirmary treats them (section 4, The infirmary).
- **Sick** members (latrine sickness, section 4, Latrines) lose 10 mood and stay home: no supply runs, watch, work shifts or
  outpost posts.

The day's summary shows as a message and is kept in the community window's **Recent days** list.

### Beds, facilities and crops

SC counts what you build inside the home zone every few seconds:

- **Beds:** every bedroll, bed and bunk bed (and bed mods that work like them), plus bare-frame beds, mattresses and
  hospital beds. A bunk frame with no mattress and a rolled-up mattress do not count. One bed per member.
- **Facilities:** campfire, working stove (while it works: an electric one with power), workbench, forge, chemistry station
  and cement mixer.
- **Crops:** crops you grow from a seed: every stage from the seedling to the ripe plant counts, one per farm plot. Wild
  crops never count: the ripe plants that grow in the wild or stand in a building's garden when you find it. Harvest
  one and plant a seed in its place, and the new plant counts. Mushrooms you plant count anywhere, as they grow off
  farmland too.
  - **Food crops** (corn, potatoes, pumpkins, blueberries, mushrooms, yucca, super corn and coffee): the garden turns
    them into food every day (1 per 5 crops; 1 per 4 or 3 with a good gardener at home, see the Gardening specialty).
  - **Medicinal crops** (aloe, goldenrod and chrysanthemum) give medical instead of food: 1 a day per 5 of them, but
    only while a survivor with the Medicine specialty is at home (1 per 4 or 3 with a good medic, see the Medicine
    specialty). With no medic home, they give nothing that day.
  - **Other crops** (cotton and hops) give nothing yet; the Facilities tab lists them.
  - `MedicinalCrops` and `OtherCrops` (section 20) sort other mods' crops.
- A part of the claim that is not loaded keeps its last count, so walking away does not lose your beds.
- **Seats, powered TVs and porta potties** count for the lounge and the latrines, and **medical cabinets, hospital beds,
  gurneys, IV stands, sinks, X-ray viewers and curtains** for the infirmary (below).
- **Gym equipment and range targets** count for the gym and the range (below).
- The community window's **Facilities** tab lists them with what each one does (section 17).

### Boost Yields and the Compost Bin

**Boost Yields** is a button on the Facilities tab's Farm plots row (section 17), "Boost yields (35)". Once a day, while a
resident with the Gardening specialty is at home (not on a run), it takes **5 Bags of Fertilizer** from your bag or
toolbelt and **35 Influence**, and the harvest at the end of that day is **doubled**: the food the food crops give, and the
medical the medicinal crops give if a medic is at home then. Crops left over are dropped before the doubling: with 1 food
per 5 crops, 5 crops give 2 food, and so do 8.

- The gardener need not still be home at the day's end, but the crops are counted then: picked or lost before it, they
  give less, and a day the garden gives nothing, the boost gives nothing either.
- The button is dim with "No gardener at home", "Already boosted today", "Nothing to harvest yet" (the crops would give
  nothing tonight as they stand: too few, or only medicinal ones with no medic at home) or "Needs 5 Bags of Fertilizer",
  and with too little Influence it says what it costs (Costs and upkeep, below). Until that day ends, the row's notes
  start with "Boosted today: tomorrow's harvest x2", and the Home Status panel's need counts the boosted harvest.
- If the server refuses it (another player boosted first, or the day ended as you pressed), your bags come back; any that
  no longer fit drop at your feet. You pay only when it goes through, and the Influence history lists it.
- It pays once: the day's end that closes the boosted day doubles that harvest, and a repeated day's end, a save and load
  or several days passing at once never pay it twice. In multiplayer with more than one community, a community whose
  players are all offline stands still and its days' ends do not run, so a boost whose day ends then pays nothing, as
  that day's harvest doesn't come either.
- The farm plots have no upkeep and never stop.
- `BoostYieldsInfluence`, `BoostYieldsFertilizer`, `BoostYieldsMult` and `FertilizerItem` (section 20) set the price, the
  bags, the multiplier and the item; with `BoostYieldsMult` 1 or less there is no button.

**The Bag of Fertilizer** (a resource, 10 to a stack) is crafted at the **Compost Bin** from 2 rotting flesh and 4 plant
fibers (5 minutes), and found in farm trucks, produce baskets and pig troughs, and now and then in the trash. **The Compost
Bin** is a crafting station, a green rolling bin made into a composter with its lid propped open (its own model, two blocks
tall): craft it at a workbench from 20 polymer scrap and 2 forged iron (no schematic), place it anywhere (its front faces
you), and take it back (hold **E**) when it is empty and in your land claim. It is not part of a facility, and only the
fertilizer is crafted there.

### Water facilities

Inside the home zone, these give the stockpile water every day:

- **Dew collectors** (vanilla): **1 water a day per level**, levels 1 to 5. They still fill their jars as usual.
- **Wells** from a supported well mod (if installed; the `WellBlocks` setting lists them): **2 water a day per level**,
  levels 1 to 5.

Look at one inside your community and press **E** to **Check** it (its level, water a day and the next level's cost).
Hold **E** and pick **Upgrade** to raise its level with stockpile materials: **4, 8, 12 and 16 materials** for levels 2
to 5. The community window's **Facilities** tab lists every well and dew collector with its level and water, and its
**Upgrade** button does the same while you are at the base.

From level 2 each one costs **1 Materials a day** in upkeep, and one the stockpile can't pay stops adding water until it
is repaired, even if it is taken down and put back in the same spot with its level. The Facilities tab's Upgrade also
costs Influence; holding **E** costs none (Costs and upkeep, below).

### The lounge

Seats and powered TVs in one room of the base make a **lounge**, a place to unwind:

- **Seats:** couches and sofas (each section of a sectional sofa is a seat, and so are the sectional armchairs), armchairs,
  office chairs, bar stools, wooden chairs, park benches, church pews, camp chairs and folding chairs (unfolded). A broken chair or a pile of pews doesn't count. Camp and folding chairs can't be crafted;
  they count when you find them in a building.
- **Powered TVs:** craft **Powered TVs** at a workbench, wire one to a generator, battery bank or solar bank and switch it
  on. A TV counts only while it is powered and switched on. The game's ordinary TVs don't count. A TV that was on when you
  ordered **Lights out** keeps counting through the night, though its generator is off, and at dawn until the base sees it
  on again - while nobody is near to see it, it keeps counting.
- **One room:** the pieces within 6 blocks of a seat (sideways, a square) and 2 blocks up or down count together. Only the
  best room counts; the Facilities tab names the pieces that are too far away ("1 seat too far away") and the TVs with no
  power. **Edit area** sets the room by hand (A facility's area, below): then the pieces inside it count, and the tab names
  the ones outside it.
- **Levels:** 2 pieces make level 1, 4 pieces level 2, 8 pieces level 3. Level 1 is free; levels 2 and 3 cost **6 and 12
  materials**, bought with **Upgrade** on the Lounge's row - any time, before the room is ready too. What works is the lower
  of the level you bought and the level the room allows, so losing a couch lowers the effect, not what you paid for.
- **The seats come with the level:** buying level 2 gives you **2 Ugly Chairs** and level 3 **4 sectional sofa pieces**
  (the seats each level adds), in your bag or at your feet when it is full. They are the game's placement helpers, so you pick
  the color or the piece when you place them. `LoungeKit2` and `LoungeKit3` set what each level gives.
- **The checklist:** while you stand in the lounge's room, a small panel at the right of the screen names it, says its level
  (and the one bought) and ticks off what the next level still needs: "Seats and TVs for level 2: 3 / 4", buying it, "TVs
  switched on: 1 / 2", and the pieces too far away (or outside its area). If the level you bought isn't working yet, it shows
  that level's needs first. It goes away when you leave the room, and `FacilityHud` turns it off.
- **Morale:** +2, +4 or +6 at levels 1, 2 and 3. An entertainer at home makes it a tenth more per star (rounded).
- A part of the base that is not loaded keeps its last count.

### The round of drinks

On the community window's **Facilities** tab, the **Lounge** hosts **Pour a round** (**Prepare a round of drinks**):

- **Needs a lounge** (level 1 or more: at least 2 seats or powered TVs together in one room).
- Costs **4 luxuries + 1 food** from the stockpile.
- Gives **+15 morale for 15 minutes** of real play time (the clock stops while the game is paused).
- Once per game day. It is meant for the days after a death.
- Free residents still gather around a campfire while it lasts.

### For mod authors: adding morale from your mod

Another mod can lift a community's morale with no code of its own: it sets a cvar on the player, and SC counts it like
the round of drinks. The names below are a supported interface and will not change.

- **The cvar:** `sc_morale_extra`, or one with your mod's own name: any cvar whose name starts with `sc_morale_extra_`,
  such as `sc_morale_extra_guitar`. The value is in **morale points**. 0, a negative value or no cvar gives nothing.
- **How it adds up:** per community, over its players who are online. For each cvar name the highest value any of them
  has counts (two players giving the same one count once). The names are then added up and rounded to a whole point, to
  at most `MoraleExtraMax` (25 by default, section 20; 0 turns this off). That adds to the round of drinks, with no
  shared limit, and morale never goes above 100.
- **Who counts:** a player in a community that has a home. A player in no community, or in one without a home, counts
  toward nothing.
- **Set it on the player, without a leading dot.** The server reads the cvars every 2 seconds. A buff runs on the server's copy of the player too, so a value your buff sets
  counts within a few seconds. A value set only in the player's own game, such as with the console's `cvar set`, reaches
  the server with the game's buff sync: usually within about 6 seconds, rarely up to about 20. A name that starts with a dot
  (`.sc_morale_extra_mymod`) never leaves the player's game, so the server never sees it.
- **Base the value on what the server can see.** Since
  your buff also runs on the server's copy of the player, give its requirements something both copies know, such as
  `sc_in_home` or the player's buffs. A requirement on a cvar that starts with a dot, or on anything only the player's
  own game knows, makes the two copies disagree and the bonus flicker.
- **To end it, set it back to 0** with `ModifyCVar`, or
  use `RemoveCVar`, which sets 0 too. It doesn't count while the player is offline, but **the game saves a player's
  cvars**, so a value left above 0 counts again when they come back (SC itself saves nothing). Drive it from a buff with
  a duration and set 0 when the buff is removed, as the example below does.
- **`sc_in_home`:** SC keeps this cvar on every online player, in that player's own game too: **1** while they are inside
  their own community's home (the land claim area around it), else **0** (no community, no home, or outside it). It
  follows within about a second. Read it; don't set it.
- The community window's morale list shows the total on a line of its own, and the console command `sc morale extra`
  shows what each player gives.

An example: a buff that gives your community +10 morale while it lasts, and only while you are at home.

```xml
<buff name="buffMyModMorale" hidden="true">
  <duration value="300"/>
  <stack_type value="replace"/>
  <effect_group>
    <triggered_effect trigger="onSelfBuffUpdate" action="ModifyCVar" cvar="sc_morale_extra_mymod" operation="set" value="10">
      <requirement name="CVarCompare" cvar="sc_in_home" operation="Equals" value="1"/>
    </triggered_effect>
    <triggered_effect trigger="onSelfBuffUpdate" action="ModifyCVar" cvar="sc_morale_extra_mymod" operation="set" value="0">
      <requirement name="CVarCompare" cvar="sc_in_home" operation="NotEquals" value="1"/>
    </triggered_effect>
    <triggered_effect trigger="onSelfBuffRemove" action="ModifyCVar" cvar="sc_morale_extra_mymod" operation="set" value="0"/>
  </effect_group>
</buff>
```

Without SC nothing reads the cvar, so the buff does no harm when SC isn't installed.

### Recreation

The **Recreation** row of the **Facilities** tab, right below the Lounge, starts three activities. Each runs once a game
day, costs nothing and lifts morale for **60 real minutes** of play: like a round of drinks, the time only runs while you
play (a paused game, or a multiplayer community with none of its players online, stands still). An entertainer at home
makes each a tenth more per star (rounded), as in the lounge. They add up, to **at most +15**, on top of the +20 the
facilities, the lounge and the latrines can give.

- **Game night** (+10 for 60 minutes): a **Video Game Console** (craft it at a workbench) within **2 blocks** of a TV that has
  power and is switched on, both in the lounge's room. Set it on a table beside the TV: it faces you as you place it. A TV
  that Lights out switched off doesn't count. Needs a resident at home.
- **The pool tournament** (+6 for 60 minutes): a **pool table** in the lounge's room (the game's own, now crafted at a
  workbench) and **2 residents at home** who aren't down (asleep ones count). One of them, picked at random, wins it:
  her mood is **+5 for as long as the tournament's boost** (60 minutes of play), and the reply names her.
- **Card night** (+4 for 60 minutes): **Cards and Board Games** (craft it in your backpack) in any container in the base, a
  lounge of **level 1** or more, and the evening: it can start from **18:00 to midnight**. Needs a resident at home.
- A dim button says why it can't start yet; the row shows how many minutes a running one has left. When a boost ends, the
  whole community is told. A boost carries over a save and load with the time it had left; one from a save made before
  this version keeps what was left of its game time, as real time at your day length (at most 60 minutes).
- Consoles and pool tables don't count toward the lounge's level.
- With an area set for the lounge (A facility's area, below), "the lounge's room" is that area.

### Latrines

A community of **4 or more** needs **1 latrine for every 6 members** (rounded up: 2 for 7 to 12 members):

- **Porta potties** anywhere in the base count, including the ones in a building you claimed. Craft **Porta Potties** at a
  workbench (any color). Toilets don't count: there's no running water yet.
- **Dig a pit latrine** on the Latrines row: 2 materials for a latrine with no block. The base can have 1.
- **Morale:** +2 with enough of them; **-2 for each one short**.
- **Cleaning:** latrines nobody has cleaned for **3 days** are dirty and count as missing. They share one cleaning day: a
  new latrine is due with the others. While the base has none their days stand still, so one put back is as clean, or as
  dirty, as they were when the last went.
  Moving the community's home starts over: no pit, no cleaning day. The day's summary tells you when they need it.
- **A resident cleans them:** once they are dirty, **Clean the latrines** on the Latrines row asks you to pick a resident
  (the same residents the gym's Assign takes, section 4, Training on assignment; cleaning doesn't count toward
  `TrainSessionsPerDay`). Until they are dirty, or while the stockpile is short of the water, the button stays dim and says
  why. **1 water per latrine** leaves the stockpile when she starts, and she cleans for **5 real minutes** at the nearest
  porta potty she can get to, facing it: in front of its door when she can, else beside it, behind it, or a step further
  out where she can still see it (grass, a flat tire or a low pile next to it is no obstacle). With only the pit she
  cleans beside the land claim block, which stands in for the pit. Either way she is mopping and wiping with empty
  hands: there is no mop in the game, so whatever she holds is put away meanwhile. When she is done they are all clean and their
  days start again. One resident cleans at a time: pick her again to stop her. The row's notes say "Cleaning now: <name>
  (3 min left)." and her card says "Cleaning the latrines (3 min left)".
- **While she cleans** she is as busy as a trainee: no runs, outposts, watch, work, following you or Voice Control jobs,
  each refused with "They're cleaning the latrines - stop them with Assign on the Latrines row first." A fight, an enemy
  near or a base attack pauses her; she goes back to it after. If her porta potty goes, or she can't get to it (no spot
  around it she can reach), she cleans at the next one, then by the land claim block (the pit's place, or the last
  resort when no porta potty is in reach); with none she can get to, the job ends. If you go far enough away that she
  unloads, she keeps cleaning: the minutes run on (a base attack still pauses them), so the job can be done by the time
  you come back. She talks as she starts cleaning, now and then while she cleans, and when she is done or you stop her
  (section 16, Activity lines).
- **Stopping her gives nothing back once she has started cleaning,** and neither does anything else that ends the job
  early: she is hurt, sick, down or away from home, no latrine is left or none she can get to, or she hasn't finished
  within twice its length (10 minutes). The water is spent and the latrines stay dirty. Before she has cleaned at all
  (stopped on her way, or no latrine she can get to) the water comes back. The community is told how it went.
- **Sickness:** while the community is short of latrines (dirty ones count as missing), each member at home may fall sick
  in the morning: **5% for each latrine missing** (Iron Stomach never does). A sick member loses **10 mood**, goes on no
  supply runs, watch, work shifts or outpost posts and doesn't count toward the defense rating, for **2 days**; the next
  morning the infirmary's free care or a medical unit cures her (section 4, The infirmary). Her card says
  "Sick (2 days)".
  `LatrineSickness` (section 20) turns it off.

### The kitchen

SC's **working stoves** cook everything a campfire cooks, with the same tools (cooking pot, grill, beaker) and the same
recipe tabs:

- **Gas stoves** (three gas ranges) burn **gas cans**; nothing else goes in their fuel slot. One can cooks for **10
  seconds** (`StoveGasSecondsPerCan`; the game's own value is 2), so a 25-second meal takes 3 cans, and the window's burn time
  counts it that way. While nobody has it open, a gas stove goes out by itself about 10 seconds after its last item is done;
  the gas left stays in the slot.
- **Electric stoves and wall ovens** (two stoves, three wall ovens) have no fuel slot: they cook while a powered **Appliance
  Plug** touches them. Without power their cooking waits (no time passes for it), and the window says so. A member cooking at
  one when the power goes gives it up after 10 seconds, and what she had not made yet goes back.
- **The Appliance Plug:** craft it in your backpack, set it against the stove (beside, above or below it, not diagonally) and
  wire it to a generator, battery bank or solar bank like a light (10 power). One plug powers every electric stove, wall oven
  and fridge it touches.
- A stove shows flames (gas) or a glow (electric) only while it cooks. Like a campfire, its heat while cooking draws zombies;
  it gives no warmth.
- **Getting one:** craft a **Working Stove** at a workbench and pick the model as you place it, or **repair** one you find:
  hold **E** on a gas range, an electric stove or a wall oven and pick **Repair into a working stove** (5 forged iron, 2
  mechanical parts, 2 electrical parts and 1 metal pipe from your bag and toolbelt). It must be empty (a stove with loot is
  searched first), and only where you could build (not in a trader's compound or another player's land claim). It keeps its
  model and facing, and you can pick it up in your land claim. The wood-burning stove stays decoration.
- **Fridges** hum only while a powered plug touches them, so the fridges in buildings are quiet.

Working stoves make the community's **kitchen**, the **Kitchen** row of the Facilities tab (where the Campfire row was):

- **The kitchen's reach:** the stoves and fridges within **5 blocks** of a working stove (sideways, a square) and **2 blocks**
  up or down count together. A gas stove always works; an electric stove or wall oven, and a fridge, only while a powered plug
  touches it. Only the best kitchen counts; the tab names the stoves too far away and the ones without power. **Lights out**
  keeps a powered fridge counting through the night, like a lounge's TV, but never an electric stove: it counts only while
  it has power. **Edit area** sets the kitchen's reach by hand (A facility's area, below); a plug may sit outside it.
- **Levels:** 1, 2 and 3 working stoves make levels 1, 2 and 3, and from level 2 on the kitchen also needs a **powered
  fridge** (a closed retro or stainless steel fridge with a plug against it). Level 1 is free; levels 2 and 3 cost **6 and 12
  materials**, bought with **Upgrade** on the Kitchen's row, before the kitchen is ready too. Buying level 2 gives you a
  Working Stove, the game's Appliances placement helper (for the fridge) and an Appliance Plug; level 3 a Working Stove.
- **Faster cooking:** everything made at the kitchen's own working stoves takes **10%, 20% or 30% less time** at levels 1, 2
  and 3, for you, another player cooking there and the members alike; a stove's window says the speed it cooks at. A **cook**
  at home (a member whose specialty is Cooking) also cooks **2% faster per Cooking level** wherever she cooks: at a stove, a
  campfire or from her backpack. The two add up: a level-3 kitchen and a 7-star cook cut 44%. A campfire with no cook cooks
  at the game's speed.
- **Morale:** each working stove counts in Facilities like a campfire (+3 each, within that +15).
- **The checklist:** standing in the kitchen shows the checklist panel, as in the lounge: the working stoves and the powered
  fridge the next level needs, buying it, and the stoves and fridges without power.
- **Members cook there:** a member crafting at a working stove uses it like a campfire. At a gas stove she puts in gas cans
  from her bag or the home crates, about one for every 10 seconds of cooking, never wood; an electric stove with no power
  isn't offered to her.

### The feast

The **Kitchen** on the **Facilities** tab hosts **Prepare a feast**:

- Needs a **cook at home** (a member whose specialty is Cooking, not out on a run) and a **working stove or a campfire
  inside the base**.
- Costs **3 food** from the stockpile.
- Gives **+10 morale** and **+10 max stamina** to every member and to you for **an hour** of real play time (the clock
  stops while the game is paused). Each level of your best cook above the first adds **+1 morale and +2 max stamina**:
  a level-7 cook's feast is +16 morale and +22 max stamina.
- Once per game day, and not while one is still going (a feast held late in the evening runs on past midnight).
  The cook earns specialty XP from it.
- Not while the community is on rations (rationing enacted today, or its penalty still running).
- In multiplayer the max stamina reaches the members and the host's own character; other players get the morale only.

### Rationing

The **Kitchen** also hosts **Enact rationing**:

- At the end of that day the community eats **half its food** (rounded up: 7 becomes 4). Your cook's savings come off
  first, then the rest is halved.
- Hungry people grumble: **-15 morale** and **-15 max stamina** for every member and you for **an hour** of real play
  time.
- Once per game day. It costs nothing and needs no cook, stove or campfire, but it can't be enacted when it would save no
  food (one member eating 1 food a day), or while a feast is going on.
- The Food line of morale and the days of food left go by an ordinary day's food, so rationing doesn't make them
  look better.

### The infirmary

A **medical cabinet** in the base makes the community's **infirmary**, the **Infirmary** row of the Facilities tab. A
bathroom medicine cabinet doesn't count.

- **Its reach:** hospital beds, gurneys, IV stands, sinks and X-ray viewers within **6 blocks** of the medical cabinet
  (sideways, a square) and **2 blocks** up or down count. A medical cabinet in a building you've claimed counts too, the
  looted ones included. Open or closed, both count: a closed medical cabinet you empty and close turns into the open, empty
  one. Only the best infirmary counts; the tab and the checklist panel name what a level still needs, and the beds, IV
  stands and X-ray viewers too far away. A bed or an IV stand is named only within 12 blocks of a medical cabinet, so a
  dormitory's hospital beds across the base aren't; sinks never are. **Edit area** sets the reach by hand (A facility's
  area, below): then a bed or an IV stand outside it is named within 6 blocks of it, and patients lie only in the beds
  inside it.
- **Levels:** level 1 is the medical cabinet and **1 bed** (a hospital bed or a gurney); level 2 needs **2 beds, an IV stand and a
  sink** (the commercial counter sink); level 3 **3 beds and a powered X-ray viewer**, with level 2's IV stand and sink. Level
  1 is free; levels 2 and 3 cost **6 and 12 materials**, bought with **Upgrade** on the row, before the infirmary is ready
  too. Level 2 gives you two Infirmary Furniture and a sink; level 3 one Infirmary Furniture and an X-ray Viewer.
- **Curtains** (the clean drapes) around the beds are welcome: no level needs them, but a patient lying beside one is happier
  (below).
- **Infirmary Furniture** (a workbench) places a hospital bed, a gurney, a medical cabinet (closed or open) or an IV stand:
  pick one as you place it. Hospital beds still count as beds to sleep in; a gurney doesn't. The closed medical cabinet has
  12 slots of storage and starts empty (never with loot); closed empty, it turns into the open one, which still counts. The
  open one has no storage. A medical cabinet can't be picked up again, only broken.
- **The X-ray Viewer** (a workbench) is a light box: wire it to a generator, battery bank or solar bank (5 power). It lights up
  while it has power and its wire is switched on (put a switch in the wire to turn it off), and only a lit one counts.
  **Lights out** keeps it counting through the night, like a lounge's TV.
- **Free care:** every morning the infirmary treats **1, 2 or 3** members at home for free (levels 1, 2 and 3), the sick
  before the injured; the rest use medical units as usual. With a **medic** at home, every medical unit heals **1 more**.
- **Treat everyone** (on the row, once a day): every sick or injured member at home is treated now, with medical units at
  the usual rate (a member who is both takes two). A downed member waits.
- **Dry out:** a member you know drinks can dry out. Press **Dry out** and pick her: she spends **5 days** in the infirmary
  while a medic (someone else) is at home, drinks nothing meanwhile, and never drinks again after. The days wait while she
  is away or there is no infirmary or medic at home, and the morning's summary says why. Pick her again to stop. No more members dry out at once than the
  infirmary has beds.
- **Patients:** by day, a sick or injured member at home with nothing else to do lies down in an infirmary bed until she is
  well, the most hurt first, one to a bed (one much more hurt takes a less hurt one's bed). She gets up for a fight near her,
  a base attack, a talk, an order or a job (watch, a work shift, a run), or when her bed is broken or picked up; at dusk
  everyone gets up and goes to bed as usual, and the next day she lies down again. A Voice Control chat only pauses her:
  she stops and turns to you, and goes on to her bed, or lies on, once it is over. With no way to her bed (one upstairs
  she can't get to) she waits and is put beside it while nobody is looking, then lies down; watched for a minute, she
  gives up and tries again 5 minutes later. Drying out alone doesn't put her in a bed.
  A badly hurt member who carries a bandage or a first aid kit uses it first and lies down after.
  She lies the way residents sleep at night, so this needs 0-XNPCCore 3.4 (without its sleep posture nobody lies down and the
  rest of the infirmary works). `InfirmaryPatients` turns it off.
- **Rounds:** every **3 game hours** a medic at home walks to each patient's bed, faces her and checks on her (a Voice
  Control chat only pauses her round). After **Treat
  everyone** a medic sees each treated patient while she stays in bed, using a medical item of her own on her when she has
  one and the patient is missing health (a patient only sick, at full health, gets the check and nothing is used).
- **Comfort:** a patient whose bed has a **clean curtain** within 2 blocks is happier (+5 mood) while she lies there.

### The gym

Weight bars, bench presses, treadmills and punching bags in the base make a **gym**, the **Gym** row of the Facilities tab.
Weight bars and bench presses train **Fighting**; treadmills train **Cardio**; punching bags train **both**, half and half:

- **Gym Equipment:** craft it at a workbench (8 forged iron, 4 metal pipes, 4 springs) and pick a weight bar, a bench press,
  a treadmill or a punching bag as you place it. The ones you find in a building count too, once the building is inside the
  base.
- **The punching bag** is the mod's own: a red fabric bag, taped round the middle, on a matte steel stand, one block wide
  and three blocks tall (it needs three free cells; the bag hangs from about 0.8 to 1.9 m). It faces you when placed and
  turns a quarter turn at a time. A bag placed with an earlier build stays two blocks tall (its top pokes a little into the
  cell above, which stays free, or into a ceiling right above it): pick it up (repair it first) and place it again where it
  has three free blocks of height to make it three tall (a room only two blocks high refuses it), and never place a new
  bag straight on top of an old one (the game refuses that spot; see the changelog). A resident training at it never
  damages it; your hits (and zombies') do, as on any block. It **sways on its chains** when hit - your punches and swings,
  a resident's, and a little for bullets and arrows - a few degrees away from the hit, still again in about two seconds;
  every player nearby sees it. Pick it up to move it.
- **The gym's reach:** the equipment within **5 blocks** of a piece (sideways, a square) and **2 blocks** up or down counts
  together. Only the best gym counts; the tab names the pieces too far away. **Edit area** sets it by hand (A facility's
  area, below).
- **Levels:** 1, 2 and 3 pieces (of any kind) make levels 1, 2 and 3. Level 1 is free; levels 2 and 3 cost **6 and 12 materials**, bought
  with **Upgrade** on the Gym's row (before the gym is ready too), and each gives you a Gym Equipment.
- **Training:** at each day's start every resident at home (not out on a run, not following you) gains **2, 4 or 6 XP** at
  levels 1, 2 and 3, split between Fighting and Cardio by the gym's equipment, in whole numbers: a weight bar, a bench press
  and a treadmill give **4 Fighting and 2 Cardio** at level 3, a bench press and a treadmill 2 and 2 at level 2, a gym of
  treadmills only Cardio; a punching bag counts half to each. Your best **trainer** at home (a member whose specialty is Fitness) makes both a tenth more per
  star (x1.7 at 7 stars) and earns specialty XP from it; a **Brawler** gains half as much Fighting again. The usual XP
  bonuses (high morale, traits) count too. The day's summary says how many trained and what each gained.
- **The checklist:** standing at the gym shows the checklist panel, as in the lounge: the equipment the next level needs,
  buying it, the pieces too far away, and what each piece trains.
- **Bonuses:** while the gym works (level 1 or more, not stopped), your members gain **25% more Fighting XP** from
  everything that gives it and have **20 more max health**, and every player in the community gains **25% more XP for
  kills** with a melee weapon, a tool or bare hands and **5 more max health**, wherever they are. From **level 2** the
  members also gain **25% more Cardio XP**, and injuries come **a fifth less often**: a member who would be injured on a
  supply run, on a runner's way home, when her call for help goes unanswered, defending the base or when her outpost
  is overrun escapes it one time in five (in a fight at the base before the Meds are handed out, so she needs none:
  the news says how many shook it off), and a hit gives a player a sprain, a laceration, an abrasion, a stun or bleeding
  20% less often (infection is not changed). The extra max health is not handed out at once: it fills as you heal, and
  when the bonus ends the max goes back down without hurting anyone. A stopped gym gives none of it.
  These are the defaults (`GymFightingXpBonus` and the rest, section 20); the Gym row lists the bonuses, dim until
  they apply.

### Sparring day

The **Gym** row also hosts **Sparring day**:

- Needs a **gym** (level 1 or more) and costs **2 food** from the stockpile.
- The **4 residents at home with the lowest Fighting** spar: **+10 Fighting XP** each, more with a trainer at home or for a
  Brawler. A member with 7 Fighting stars has nothing left to learn there and sits it out.
- Once per game day. The trainer earns specialty XP from it.

### The range

Shooting range targets and target posters in the base make a **range**, the **Range** row of the Facilities tab:

- **Range Targets:** craft them in your backpack (8 wood, 4 paper) and pick a shooting range target or one of two target
  posters as you place it. A target placed this way faces you, square to the blocks around it, and turns only in quarter
  turns (SC gives the game's shooting range target that rule; the posters share it).
- **Each target needs a lane:** at least **3 blocks** in front of it that a bullet passes, at the target's height and the
  block above (up to 20 are checked), and in that lane a **spot to stand** at least **3 blocks** back: two free blocks over
  solid, dry ground, level with the target's floor or a block down. Anything that stops a bullet ends the lane, another
  target too. A **poster** counts only from its front; the **shooting range target** can be shot from either side, and the
  better of its two lanes counts. A target turned at an angle has no lane.
- **The range's reach:** the targets with a lane within **8 blocks** of one another (sideways) and **2 blocks** up or down
  count together. The tab names the targets with no clear lane and the ones too far away. **Edit area** sets it by hand (A
  facility's area, below): it picks the targets only, and their lanes and the spots to stand may reach past it.
- **Levels:** 1, 2 and 3 targets with a lane make levels 1, 2 and 3; levels 2 and 3 cost **6 and 12 materials**, and each
  gives you a Range Targets.
- **Training:** a resident at home who **fired a practice bout** that day gains **6, 12 or 18 Shooting XP** at the next day's
  start (Shooting needs three times the XP of the other skills per star). Your best **Firearms Instructor** at home makes it
  a tenth more per star; a **Gun Nut** gains half as much again. Residents fire their bouts at **target practice** (below).
  With `RangeXpNeedsBout` false every resident at home trains there every day, like at the gym.
- **The checklist:** standing at the range shows the checklist panel: the targets with a lane the next level needs, buying
  it, the targets without a clear lane with what a lane needs, and the ones too far away.
- **Bonuses:** while the range works (level 1 or more, not stopped), your members gain **25% more Shooting XP** and
  **15% more Wits XP** from everything that gives it, and every player in the community gains **25% more XP for kills**
  with a gun, a bow or a crossbow and **15% more XP for looting**, wherever they are. A stopped range gives none of it.
  These are the defaults (`RangeShootingXpBonus` and the rest, section 20); the Range row lists the bonuses, dim until
  they apply.
- The lanes are read with the rest of the base; a part of the base that is not loaded keeps its last count.

### Target practice

Residents train at the range by firing **practice bouts** at its targets:

- **A bout:** by day, a resident at home with a firearm (not a bow, a crossbow or a launcher) and at least **8 rounds** for it
  walks to a spot in a target's lane, turns to the target, takes out her gun and fires **8 real rounds** at it, about one a
  second (a burst gun fires its bursts, waiting for each to finish). The better a shot she is, the farther back she stands: up
  to **3 blocks plus 2 for each Shooting star**, never past the lane and never outside the base. Her Shooting stars decide how
  well she groups her shots. One shooter to a target. If she took her gun out over her melee weapon, she puts the melee weapon
  back in her hand once the bout is over and she is free (not during a fight, and not on watch).
- **Who goes:** every day the residents with the **lowest Shooting** go on their own, **2 bouts a day for each target** with a
  lane, a minute or so apart. **Target practice** on the Range row (once a day) sends someone to every free target now, on top
  of those. A resident who already fired a bout today, has 7 Shooting stars, or is on watch, on a work shift, training (Assign,
  below), following you, asleep, in a talk or told to stay sits it out. One whose bout ended before she fired goes after everyone else for the
  rest of the day.
- **It stops** at once when an enemy comes near or a fight starts, at nightfall, or when a block gets in her line. Someone
  standing in her line makes her hold her fire until they move.
- **Safe:** practice shots never damage blocks (the targets included), and they hit nothing but enemies (zombies, hostile
  animals, raiders and hostile survivors): not you, other players, friendly survivors, traders, animals, vehicles, drones or
  turrets. Every round she fires while she stands at her spot is covered, a burst gun's whole burst included, even when a
  fight starts in the middle of it (the burst stops there); after that her shots are her own again. They are real gunfire, as loud as any, and the rounds come out of her ammo (she is topped up at home as usual), but
  practice does not wear her gun.
- **The XP:** a resident who fired at least one round in a bout gets the range's Shooting XP at the next day's start, once.
  The bout is saved, so one fired before you quit still counts.
- The Range row's notes say how it works, how many bouts were fired today and whether Target practice was called.
  `RangePractice` false switches it off (with `RangeXpNeedsBout` the range then gives no XP).

### Training on assignment (Assign)

**Assign** on the Gym row and on the Range row sends one resident to train there now, on top of the daily training. Pick a
resident at home; pick one who is training (on either row) to stop her.

- **Who can go:** a resident at home who is not on watch, on a work shift, following you, reviving someone, down, hurt or
  sick, and who does not refuse orders over her mood.
- **At the gym:** after the resident, the row's buttons become what she can train there: **Fighting** (a weight bar or a
  bench press), **Cardio** (a treadmill) or **Both** (a punching bag, half and half), her weaker skill
  first. Only a skill she can still learn on a free piece is offered, and each piece takes one trainee. She walks to the
  piece and trains beside it for **15 real minutes**, warming up or stretching now and then. The session pays **20, 40 or 60
  XP** at gym levels 1, 2 and 3 for the time she spent at her piece: all of it for the whole session, what she had earned
  (in whole XP) for an early end. If she can't get to her piece (20 seconds without getting anywhere, or a minute
  after she got close), she tries another side of it; a long walk there doesn't count as stuck. A Fitness trainer at home
  raises it; a Brawler learns Fighting faster. At a **punching bag** she stands right in front of the bag, across it from the
  post, square to it (beside it only when that spot is taken, a block lower than the bag, or she can't get there; behind
  the post only when no other side is free) and hits it every second and a half while nobody else is within a few steps of it.
  If she holds a gun or a bow, she puts it away at the bag and swings with her melee weapon (bare hands if she has none),
  and when the session ends - finished, stopped, or cut short - her pair's gun goes back in her hand, even after a save and
  reload (not if something else changed her hand in between, such as a fight or the NPC framework's night torch: then she
  keeps what she holds). At the weights and the treadmill her weapon stays out of sight unless something puts her on
  guard (an enemy in sight, a reload), and at the range her gun is up.
- **At the range:** she needs a firearm with ammo (or a bow or a crossbow, below; not a launcher) and a free target with a
  lane. With a firearm, **2 Ammo units** leave the stockpile at once and become rounds of her gun's ammo at its value
  (444 rounds of 9mm Ammo, 400 of .44 Magnum Ammo); the points left over go to the stockpile's open unit. She fires
  them in **strings of 30**, by day
  or by night, each from a spot in the target's lane as in target practice, with the same safety rules. After each string
  she walks up to the target, looks at it and shows how it went: pleased with **70%** or more of the string on the target, a
  nod with 40% or more, annoyed below that. Then the next string, from a new spot. When every round is fired she gains **45,
  70 or 90 Shooting XP** at range levels 1, 2 and 3 (an instructor at home and Gun Nut raise it); an early end pays for the
  rounds she fired, and the rounds never handed to her go back to the stockpile (as whole units, the rest to the open
  unit). Her strings count as practice bouts for the range's daily XP too. While she has rounds left, the ordinary ammo
  top-up passes her by; if she runs low in a fight she is topped up from her own rounds (rounds fired in a fight don't count
  toward her total, and once all of hers are handed out, the ordinary top-up covers the rest). One shooter to a target.
- **With a bow or a crossbow** she trains by time instead of by rounds, with plain arrows or bolts (stone, iron or steel;
  a bow with an exploding or flaming one on its string is refused, and one loaded in a fight ends her session after it).
  **1 Ammo unit** leaves the stockpile for a session of
  **15 real minutes** of strings: a string's time (walking to her spot, shooting, visiting the target, not a fight's pause)
  counts when it ends, by the arrows it fired - all of it for a full string, half for half of one, none for a string that
  fired nothing. She is handed **10 arrows** from the session, never from the stockpile, once a target is free for her, and
  fires them as a string from a spot in the target's lane: a bow is drawn for about a second before each arrow, a crossbow
  fires on the pull and is reloaded. Then she walks up to the target, gathers her arrows of that string lying within
  **3 m** of it, reacts to how many hit it as with a firearm, and walks to a new spot for the next string. Arrows that broke
  or that she couldn't find are replaced free before the next string; any she leaves lying despawn (they never drop as
  items). While one lies stuck, you can pick it up like any stuck arrow (the host or a single player; on a client her
  arrows never stick): it is replaced for her too, but its worth comes off the session's refund. Her arrows never damage
  the targets or the base, even one still in the air when her string ends. A whole session pays **45, 70 or 90 Shooting XP**
  at range levels 1, 2 and 3 (an instructor at home and Gun Nut raise it); an early end pays for the minutes she trained
  and gives back the unused share of its ammo (as whole units, the rest to the open unit), and so does her death
  or leaving, unpaid. The session's arrows still out come back out of her bag first; the worth of any she no longer has
  (fired in a fight, the one on her bow's string, picked up by you) comes off that refund, so stopping a session never
  leaves you more ammo than you had. In a fight she is topped up with arrows from her session, as the ordinary top-up
  would, never more than its ammo buys.
- **A spot she can't walk to:** some spots have no way there for her, such as a raised deck she could only reach through
  the house. The game's route then stops wherever it gets closest - often the ground right under the spot - so she never
  walks it. She stops where she is, and as soon as nobody is looking at her or at her spot (turn your back; in multiplayer,
  no player may be looking) she is put on it, facing her piece or target, and goes on as if she had walked there. If
  someone keeps looking for a minute, she gives the spot up: at the gym she tries another side of her piece; at the range
  that string ends and its target is left out of her strings for the rest of the session (once every target is left out,
  the session ends, as when she can't get to her gym piece). Automatic target practice bouts work the same way, except that
  a bout given up just ends. This works while a player is within about 25 m of her and her spot (the game plans routes only
  around players); farther off she walks as before, and it takes over once someone comes near. A resident cleaning the
  latrines walks to her latrine by the same rule: a spot given up there, she tries another side of it, then the next
  latrine. `TrainingPlaceUnseen` and `TrainingPlaceWaitSeconds` change this (section 20).
- **While she trains** she takes no orders: no runs, outposts, watch, work, following you or Voice Control jobs, each
  refused with "They're training - stop them with Assign on the Gym or Range row first." She trains by day and by night
  (she goes to bed once it is over), and small talk, the campfire, target practice, the infirmary's beds and
  investigations leave her be. A fight, an enemy near or a base attack pauses her session; she defends herself and goes
  back to it after. She talks now and then while she trains, once her voice has those lines (section 16, Activity lines).
- **It ends** when it is done, when you stop her, when she is hurt, sick, down or away from home, when her piece or the
  range stops counting, when her gun or its ammo changes, when she can't get to her piece at all, or when she has nothing
  left to learn there; she is paid for what she did. A gym session not over within twice its length ends too. If she dies or
  leaves, nothing is paid, but the rounds never handed to her still come back. The community is told how each session went.
- Her card says "Training Cardio (12 min left)", "At the range (380 rounds left, last string: 24 of 30 on target)" or, with
  a bow, "At the range (12 min left, last string: 7 of 10 on target)", and
  the row's notes name who trains there now. `TrainSessionsPerDay` limits the sessions one member can start in a day (0,
  the default: no limit).

### Costs and upkeep

**Every button on the Facilities tab costs Influence** (section 5), and its price is on the button: "Prepare a feast
(50)". By default (`FacilityActionInfluence`, section 20):

| Button | Influence |
|---|---|
| Upgrade (the five rooms, each well and dew collector), Prepare a feast | 50 |
| Dig a pit latrine, Dry out, Treat everyone | 40 |
| Assign (the gym and the range), Assign guard, Sparring day, Target practice | 35 |
| Boost Yields (its own setting, `BoostYieldsInfluence`; it also takes 5 Bags of Fertilizer) | 35 |
| Lights out, Lights on, Call to work, Enact rationing, Clean the latrines, Pour a round, Game night, Pool tournament, Card night | 30 |
| Repair, Repair all, Edit area, and any pick that stops a resident | free |

- You pay when the button does what it says, never when it is refused (for its own reason, or too little Influence). A
  button you can't afford is dim, and pressing it says what it costs and what you have.
- A button that has you pick a resident (Call to work, Clean the latrines, Dry out, Assign, Assign guard) charges for each
  resident it starts on something: three residents picked are three presses. **Stopping is free:** picking one to end her
  shift, her cleaning, her drying out or her training costs nothing, also when you are short of Influence and in a stopped
  room. Short of the price, the button still opens the list to stop someone, and picking one to start is refused.
- The player who pressed pays, from their own balance (the shared one with `InfluenceShared`), on top of what the action
  takes from the stockpile (Upgrade's Materials, the feast's food). With `Influence` false every button is free.
- The same thing done another way costs the same: **Call to work** on the Members tab costs the Call to work price (its
  button shows it, "Call to work (30)", and is dim when you can't pay; End work is free), and **Assign guard** at a Watch
  Post costs the Assign guard price (Relieve guard is free). Two things stay free: a well's or dew collector's
  **Upgrade** by holding **E**, and a **craft order** you give a resident in a talk, which starts her work shift as Call
  to work does (section 7).

**Upkeep:** at the day's end, right after the outposts' upkeep, the facilities pay their upkeep in Materials from the
stockpile (`FacilityUpkeep` and `WaterUpkeep`, section 20):

- The kitchen, the infirmary, the lounge, the gym and the range: **1 Materials a day** at levels 2 and 3 and nothing at
  level 1, by the level its pieces give, **powered or not**, up to the level bought. Switching its stoves, TVs or X-ray
  viewers off, losing power or blocking a range lane doesn't lower its upkeep; a level bought before the room is ready
  pays nothing yet, and a room with no pieces left pays nothing. Its row says so when it pays for a level that doesn't
  work now.
- Each well and dew collector: **1 Materials a day** from level 2.
- Latrines pay nothing, and nor does anything else.
- They pay in that order (the rooms in the tab's order, then the wells and dew collectors), each in full while the
  stockpile lasts. One the stockpile can't pay **stops**; the ones after it still pay if they can.

**A stopped facility** gives none of its effects until it is repaired: no morale, game night, pool tournament or card night
(the lounge), no free care or treatment (the infirmary), no faster cooking or feast (the kitchen), no XP, Sparring day,
target practice or training (the gym and the range: a session there ends), and a stopped well or dew collector adds no
water to the stockpile (a dew collector still fills its jars, as in the game). Its row says **Stopped** in red, nothing
new starts from its buttons, **Repair** takes Upgrade's place, and it owes no upkeep while stopped. Its checklist panel
says it has stopped. Two things still work: **Enact rationing** in a stopped kitchen, and a pick that stops a resident
(ending a drying-out course, for one), which is free.

**A stopped room stays stopped until it is repaired**, even if it loses power or is taken down and rebuilt; its row
shows Stopped and Repair whatever its level now. A stopped well or dew collector stays stopped too, even if it is taken
down and put back in the same spot with its level. One that starts over at level 1, its upgrades lost (a new well kit,
or a dew collector put back after the base saw it gone), works again without a Repair.

- **Repair** (on its row) takes **2 Materials** from the stockpile (`FacilityRepairCost`) and no Influence. It works again
  at once and pays its upkeep at the next day's end as before. Whoever may press Upgrade may press Repair.
- **Repair all** (on the Water row, and on a stopped well's or dew collector's row) repairs every stopped well and dew
  collector at once, 2 Materials each, and is refused (saying the total) while the stockpile can't pay for all of them.
- A message tells the community when a facility stops ("The gym has stopped: no Materials for its upkeep. Repair it on
  the Facilities tab (2 Materials).") and when it is repaired; the wells and dew collectors that stop on one day share a
  message. The day's end message lists the upkeep paid and what stopped.
- In multiplayer each community pays for its own facilities from its own stockpile. The server charges, collects the
  upkeep and repairs; every player sees the prices, the stopped rows and Repair.

### A facility's area

The lounge, the kitchen, the infirmary, the gym and the range each count the pieces in one **area**:

- **The default area** is the square in each one's section above (the lounge's 6 blocks around a seat, the kitchen's 5
  around a working stove, and so on, 2 blocks up or down), around the spot that makes the best room. Until you set an area,
  nothing changes.
- **Edit area:** pick one of the five on the Facilities tab and press the small **Edit area** button above its buttons. You
  must stand in your home zone. Setting an area is one of the owner's orders (section 21): for a player who may not give
  them the button is dim and says why.
  The community window closes and you set the area with the **numpad** while you walk and look around. The area shows in
  the world as an outline, and a panel at the left of the screen shows the facility, the size ("9 x 3 x 7 blocks":
  east-west, north-south, tall), what the area would count, its warnings and which key moves which side. Only you see them.
  - **Keypad 8, 2, 4 and 6** move the side ahead of you, behind you, to your left and to your right **out** by 1 block;
    **Keypad 9** raises the top and **Keypad 3** lowers the bottom. **Right Ctrl** with the same key moves that side
    **in**. Hold a key to repeat it. Ahead is whichever of north, east, south and west you face most, so the panel's keys
    change as you turn. NumLock must be on: with it off the keypad sends other keys, and the panel says so when you press
    Keypad 5.
  - The outline's edges are solid where you can see them and faint where blocks hide them; the side you moved last is
    amber, and a faint tint marks every spot in the area with a floor and room to stand.
  - **Keypad 5** opens the editor window: **-** and **+** beside North, South, East, West, Up and Down move that side in or
    out by 1 block (shift-click: 5). Without a numpad, press **Edit area** on the same facility again: it opens the window
    too. **Back to keys**, Keypad 5 or Esc closes the window, and you go on with the keys.
  - The window shows the size ("8 by 6 blocks, 4 tall") and what the area would count: its level, the pieces inside and
    the ones outside.
  - It warns when no seat, working stove, medical cabinet, piece of gym equipment or range target (the piece the
    facility is built around) is inside: without one the facility stays at level 0, and its checklist says so.
  - **Done** saves the area. **Cancel** drops your changes. **Reset** deletes the saved area at once, and the default
    comes back.
  - Changes you haven't saved are dropped when you go more than 16 blocks outside the home zone (stepping outside the
    walls to look is fine), after 10 minutes without a change while the window is closed, when you die and when you
    leave the world.
- **The limits:** at most **32 blocks** across each way and **12 tall** (`FacilityAreaMaxSide` and
  `FacilityAreaMaxHeight`, section 20), at least 1 block each way, and never outside the home zone. A default area bigger
  than that (with larger reaches in the settings) opens cut to the limits around its middle, and the window says
  "Changed".
- **Only pieces inside count.** The tab, its notes and the checklist say "outside its area" instead of "too far away", and
  the notes give the area's size. The checklist shows while you stand in the area. Where two areas overlap and one of them
  is set by hand, the smaller one's checklist shows; where two default areas overlap, it is the one whose seat, stove or
  other main piece is nearest to you, as before.
- **What it covers:** the kitchen's Appliance Plugs may sit outside its area, and the range's lanes and spots to stand may
  reach past it. Recreation uses the lounge's area. Latrines have no area: porta potties anywhere in the base count.
- **Two people at once:** if someone else saves or resets the area while your window is open, your Done is refused
  ("Someone changed this area. Open it again.") so you don't overwrite their change.
- Moving the community's home deletes the areas (a window open at the time can't save).

### The roam area and the safe area

Two more areas are set with the same editor as a facility's area (above), each one box, from their own rows of the
Facilities tab, right below Defense.

- **The roam area** is where your residents walk about by day. Without one they roam the whole home zone, as before.
  With one, every stroll goes to a floor inside it, on every level of it: the ground floor, the floors above, a basement
  or the yard, wherever there is room to stand on a solid floor. A roof (the top of a building, or a deck over open
  ground) is never picked, as before. A resident outside the area walks into it on her next stroll, and members who
  walk over to chat meet inside it.
  - **Edit area** on the **Roam area** row starts from the whole home zone, from 3 blocks below the land claim block to
    12 above it. The area may cover the whole zone and is at most **32 blocks tall**. The faint tint marks every floor
    your people can roam to, and the panel counts them ("412 floor blocks your people can roam to here, on 3 levels").
  - **Reset** removes it: they roam the whole zone again. The row shows the area's size, or "Whole zone".
  - A spot she can't get to (her route stops short of it) is dropped and she picks another at once, up to 3 times;
    then she rests before the next stroll. A dropped spot isn't picked again for a while (`RoamUnreachableMinutes`).
  - It holds only the daytime strolls: posts, guards on watch, beds, work, runs and fights are not limited by it. With
    `ResidentRoamZone` false (section 20) residents stay near their posts and the roam area isn't used.
- **The safe area** is where your people take cover.
  - **By themselves:** a member at home who retreats inside (When they are badly hurt, below) runs to a spot in the
    safe area first, away from the enemy as anywhere she takes cover (never a spot near it, past it on the way or with
    an enemy beside it), then holds there and comes out as before. If she can't get there (no way in, stuck, too long
    on the way) or an enemy that sees her comes within 8 m of her spot, she takes cover where she would have before and
    tries the safe area again a minute later; holding any other spot, she looks for a free one in the safe area every
    10 seconds.
  - **Everyone to the safe area** (the Members tab, under the list) sends every resident at home there: a work shift
    ends, training at the gym or the range stops, anyone asleep wakes up, and a patient gets out of her infirmary bed
    (she lies down again after All clear). Guards on watch stay on watch; followers, runners and members at an outpost
    or on the road aren't at home and are left out. **To the safe area**, beside ORDERS in a member's panel, sends just
    her.
  - They stay there, day and night, until **All clear** (beside Everyone to the safe area; **All clear** in a member's
    panel lets just her go). At night they stay up there instead of going to bed. They hold their spot and fight only
    what comes for them, as when they shelter; they don't stroll, work or train, and Call to work and Assign refuse them
    ("They're in the safe area until All clear."). The Members tab counts them ("3 in the safe area"), and their status
    reads "In the safe area".
  - The order lasts over a save and a reload. It ends for a member who leaves home (Follow me, a run, an outpost) or is
    put on watch.
  - Each takes a spot of her own with room to stand, away from the enemy while such a spot is free, as far from the
    others as the area allows (about 3 m apart), then the nearest to her. When the area is full, the rest take cover
    where they would have before and keep looking for a free spot.
  - **Edit area** on the **Safe area** row starts from 9 by 9 blocks around your feet, from 1 block below them to 3
    above. The area is at most **32 blocks** across each way and **12 tall**. The tint marks every spot to stand on
    ("38 spots to stand on here, on one level"). The row shows the area's size, or "Not set", and how many are there.
  - **Reset** removes it and gives All clear. Without a safe area, Everyone to the safe area is dim and says why.
- Setting either area is one of the owner's orders, like a facility's area (section 21). Any player of the community
  may send members to the safe area or give All clear, as with any order to a member. Moving the community's home
  deletes both areas and gives All clear.

### Staying home, roaming and defending

- Members at home are **residents**. By day they walk about the whole base, stopping 10 to 20 seconds at each spot. At
  night, or with an enemy they can see within about 15 m, they go back to their post; at bedtime, if the base has beds,
  those off duty go to bed instead (below). With 0-XNPCCore 3.4.07 they walk straight across open ground instead of
  following a planned route, and take a route again where something is in the way (`StraightWalks`).
- With a **roam area** set (The roam area and the safe area, above) they walk about inside it instead, on every level of
  it.

- **On your map and compass:** each resident shows as a pale-blue **arrow with their name** (the runners' arrow) while
  they are near enough to be loaded: on your map at any distance, and on your compass within **150 m**
  (`ResidentMapArrows`: `Both`, `Map` for the map only, or `Off`). Members following a player, runners (who have their
  own) and outpost stand-ins get none. A downed resident keeps the arrow on your map only, while 0-XNPCCore's red
  marker shows on your compass. In multiplayer each player sees only their own community's residents.
- Residents **defend the base:** they go after any awake enemy inside the home zone within **22 m** of their post (or of
  themselves while roaming) that is after a member or you, even one they cannot see from there, fight it and walk back.
  Sleepers in a base built in a POI are left asleep, and Cowardly members stay put.
- **They fight what is in reach.** A resident in a fight finishes the zombie in front of her instead of walking off
  toward one farther out. She keeps shooting a zombie that is after you or a member even once it leaves the base (one
  chasing you out, say), as far as her gun reaches, but doesn't run out after it past her leash. Guards on watch still
  shoot whatever comes.
- **Intruders:** a zombie inside the base that is after nobody - lurking in a corner, wandering the yard - gets **two**
  residents sent to it: the nearest who are free (not on watch, on a work shift, asleep, hurt below 60%, Cowardly or in
  another fight; a resident who stays near her post only within 22 m of it). They walk to it, seen or not, and fight it;
  everyone else keeps their routine. "Inside" means inside the home zone and on the base's levels: a zombie wandering
  past outside the base, or down in a cellar or mine (or up on a roof) more than 6 m below or above the base's posts, is
  still left alone. A resident who gets no closer to it and sees nobody hit it for **a minute** gives up and goes back to
  her routine, and isn't sent to that zombie again for two minutes; once two residents have given up on it, it is left to the
  base defense for that long (it's still fought once it goes after someone, or by anyone within 5 m of it).
  `InvestigateIntruders`, `InvestigateResponders`, `InvestigateRadius`, `InvestigateEnterMargin`, `InvestigateHeight`,
  `InvestigateGiveUpSeconds` and `InvestigateRetrySeconds` (section 20) tune it; `sc team` lists the intruders, who goes
  and who gave up.
- **A zombie inside the base within 5 m of a resident**, awake and on her floor, is fought by her whether or not it is
  after anyone (`EngageWanderersWithin`, section 20).
- **No footwork while holding ground (with 0-XNPCCore 3.5.00).** A member on watch, one you told to stay, or one
  sheltering (hurt with no usable gun, or Cowardly) doesn't sidestep or roll away in a melee fight: she fights where she
  stands. Others use 0-XNPCCore's footwork as before.
- Residents keep a leash: they will not chase an enemy far outside the base.
- While you are within **250 m** of the base, the whole home zone stays loaded, so your people are not unloaded and rebuilt
  as you walk around the edge of your view distance.
- **Getting unstuck:** a resident wedged in furniture, a doorway or against a vehicle wreck is moved back to their post.
  It never happens while you are looking at them or their post: they first try another path, and the move waits until
  you look away (at most 60 seconds). A resident who keeps getting stuck is given a new post. Posts and roaming spots are
  always on a real floor, and never in or right beside a wreck. A resident who ends up on top of furniture in a fight (a
  dew collector, a workbench) hops down off it; one who can't, and can't get at the zombie either, counts as stuck after
  **20 seconds** and is moved back the same way (`StuckOnModelSeconds`).
- **Windows and locked doors:** inside the home zone, your members' routes treat store-window frames (broken or not) and
  shut doors they may not open as walls, so they take the door beside a broken store window
  instead of pushing at the gap. If one of those walls is what keeps them from getting somewhere (it lies nearer where
  they are going than the spot their route reaches), or their route stops short of the same spot three times in a row,
  they try without those walls for two minutes (`NavWalls`). A spot where they got stuck on a walk to an enemy is remembered and avoided too.

### Sleeping at night

With 0-XNPCCore's resident routine, your residents sleep in the base's beds:

- About an hour after dusk, residents at home who are off duty go to bed, and they get up at dawn. The day stays as
  above: no station work and no strolling.
- Only as many go to bed as there are beds inside the home zone and within 15 m above or below the land claim block.
  Anyone already asleep keeps their bed, and the same members get the beds each night; the rest keep to their posts.
  With no bed in the base, nobody goes to bed.
- Guards on watch, members on a work shift or following you, and anyone you are talking to stay up. Nobody goes to bed
  on a blood moon night.
- Members sent to the safe area stay up there until All clear (The roam area and the safe area, above).
- A fight or running from danger still comes first. Members asleep in bed don't greet you or chatter, are not sent after
  intruders and don't count in their side's team strength (section 15).
- Enclave people sleep the same way in their own building; a hostile enclave's people never do.
- 0-XNPCCore picks beds from its own list of bed blocks: a bed from a mod that only SC counts can leave a member lying
  down on the floor.
- `SleepAtNight` false (section 20) keeps everyone on SC's own night routine, and so does switching 0-XNPCCore's own
  routine off in its settings. `sc sleep` in the console shows who is in bed, and why not for the rest.

### Social life at home

Between their jobs your residents have a life of their own.

- **Small talk.** Two residents standing near each other now and then stop for a quick exchange: one says something about
  life at the base (the stockpile, the weather, the walls, the nights, food, you) and the other answers. They turn to
  each other and gesture as they talk. What they say fits who they are: a Pessimist worries, an Optimist or a Cheerful
  one looks on the bright side, a Homesteader talks about the garden, a Tinkerer about the generator.
- **You overhear them.** They talk only while you are between 10 and 32 m away. Walk up closer and they stop - the answer
  never comes; they would rather talk to you. One conversation at a time in the whole base, about every minute and a
  half, and the same two people at most once every 10 minutes.
- **Walking over.** Now and then a resident on her walk about the base heads over to a neighbor to talk. The neighbor
  waits for her, turned her way.
- **The evening campfire.** With a campfire inside the base, each free resident walks over to it once in the evening (from
  about an hour before dusk until bedtime) and stands around it for 30 to 60 seconds, and two at the fire talk now and
  then. The fire shows lit while anyone is there: only the flames, so it uses no fuel and the block does not change. A
  round of drinks (section 4) gathers them around the fire as well. Then they go back to what they were doing, and at
  bedtime to bed.
- **Voices.** Each line plays in the speaker's own voice (all 16 voices have every line), with a caption in Voice
  Control's subtitle bar where Voice Control shows that survivor's text.
  With `SmallTalkTtsFallback` on (section 20), a survivor whose voice has none of the lines yet says one of Voice
  Control's own small-talk lines with its text-to-speech instead.
- **Who never joins in:** anyone asleep or on the way to bed, on watch, on a work shift, following you, away on a run,
  downed, badly hurt and sheltering, fighting or with an enemy in sight, or in a talk with you; nobody during a base
  attack, and nobody gathers on a blood moon night.
- Enclave people do the same in their own building, at a campfire there if it has one; their leader stays at their spot.
- `ResidentSmallTalk`, `CampfireGathering` and the other settings in section 20 tune it or turn it off. `sc chat` in the
  console shows who could talk now and why not; `sc chat <name> <name>` starts a conversation and `sc chat gather` a
  gathering at the fire.

### When they are badly hurt

- A member below 35% health who has **nothing to heal with** (no first aid bandage or kit in her pack or bag) stops
  fighting. Away from home she runs from the enemy. **At home she does not leave the base:**
  - **With a gun or bow that has ammo** she **kites**: she keeps her gun and backs away from any zombie she sees within
    8 m - a step of 10, 6 or 3 m at a time, inside the base and out of every zombie's reach - and keeps going to about
    15 m from it (never farther than she can shoot). Between two short steps she shoots for 1.5 seconds; a step that
    does not get her away (a fast zombie keeps pace) gives way to the shot too. With no room at all she stands and
    shoots, and tries again a second later.
  - **Without one** (or against raiders and bandits within 30 m, who shoot back) she **retreats inside**: she runs to a
    room with a roof and walls - beside a bed, a work station, a post, not right beside a door - away from the enemy,
    shuts the doors she passed behind her, and holds there, fighting only what reaches her (not a zombie pounding on the
    door). A base with no roofed room: a walled corner, else the far side of the yard beside another member or you.
  - **With a safe area set** (The roam area and the safe area, above) she runs to a spot in it first, if one away
    from the enemy is free.
  - It ends once she is back above 45% health or no enemy has been about for 20 seconds. **She never shelters for
    good:** with medical units in the stockpile she is restocked while she shelters, and once nothing has been after
    her for 5 seconds she comes out, bandages and goes back to her routine; with none, she comes out after 2 minutes
    once nothing has been after her for 5 seconds, no raider or bandit is about and no zombie that sees her is within
    12 m. For 20 seconds after that only a zombie that is after her sends her back in. Hand her a bandage and she uses it
    there.
- While she is that hurt she is never walked to a fight, at home or away: the base defense and the melee chase leave her
  be. That stops the old run off / walk back / run off again.
- **Cowardly** members at home retreat inside the same way instead of running from the base (in a fight your side can win, one with a
  gun still hangs back and shoots), but only when something is after her: a zombie, an animal or a raider that has her as
  its target, or one she hit. A zombie that only sees her, or is after you or someone else, no longer sends her inside, and
  once nothing has been after her for 20 seconds she comes out, even with a zombie still in sight (`RetreatCowardsOnSight`
  true: one that sees her is enough, as before). **Followers** away from home with a gun kite within 20 m of you instead
  of running (with nowhere to step back to near you twice in a row, they run as before for a moment); without one they run
  as before. Runners on a job still give it up and come home (section 8). Guards on watch hold their post.
- With medical units in the stockpile this rarely happens at home: she restocks the moment she runs out (section 15).
  `RetreatHome` and the other `Retreat...`, `Shelter...` and `StandOff...` settings (section 20) tune or turn it off;
  `sc retreat <name>` shows why she is or is not retreating. One fix from the same update stays on even with
  `RetreatHome` false: a member running from a fight no longer counts as fighting for the "stuck" rescue.

### Downed, not dead

A killing hit no longer kills a member outright: she goes **down** (0-XNPCCore 3.4.06's downed state).

- She lies on the ground and nothing can hurt her. A red marker above her counts down **60 seconds**; the community
  window shows the seconds left too (section 17).
- **Revive her** before it runs out: look at her and press **E** with a first aid bandage or a first aid kit in your
  pack, or use one on her. The item is used up. She gets up with little health, and for a minute nothing can hurt her.
- **Fragile after a revive.** Going down again within 10 minutes of a revive is a real death (0-XNPCCore's
  `RedownWindowSeconds`, read from its settings). The "back on their feet" message says so, with the minutes, and the
  community window shows "Fragile N min" on her row (and in her details) until it runs out; `sc members` and
  `sc xnpc <id>` show the seconds left.
- If nobody revives her, she **bleeds out** and dies for real. Only then does it count as a death (morale, Recent days).
- A killing hit that **dismembers** her (a headshot that takes her head off) or blows her apart kills her outright: she
  does not go down (0-XNPCCore's rule).
- **Who goes down:** members at home, guards on watch, residents on a work shift or talking to you, and followers.
  Members away on a supply or mining run still die at once. Set `DownedAtHome` (section 20) to false and residents at
  home and guards on watch die at once again, as before.
- **Medics revive at home.** A resident with the **Medicine** specialty runs to a downed member at home and gets her back
  on her feet with a first aid bandage or kit from her own pack. She goes even in the middle of a fight, and fights back
  at anything that reaches her on the way. The nearest free medic goes, one for each downed member. A medic doesn't go if
  she's badly hurt herself (sheltering, or under 35% health), on watch or talking to you; one who can't get there gives up
  and the next one goes. With no medic who can come, you're told why, and it's up to you. Medics restock first aid from
  the stockpile's medical supplies like everyone else (section 15), so keep some there.
- **Messages:** one line when a member goes down ("X is down! 60 s to revive them - Dana is on the way", or why nobody
  can come), a line if a medic is sent later or the one sent gives up with nobody else to come, one when she's back on
  her feet, and one if she bleeds out. 0-XNPCCore also warns you at 30 and 10 seconds.
- **While she is down** everything waits: a work shift or a talk with her stays on, and she can't be sent home, on a run,
  to an outpost or onto a watch, or leave the community. Ask again once she's up. She doesn't count as a fighter for the
  others and says nothing.
- If her body unloads while she's down (you walked far away), she is still down when you come back, with the seconds she
  had left - one fall, one message. After quitting and loading the game she is standing again.
- **Taking cover after a revive (with 0-XNPCCore 3.5.00).** A revived member may run for cover while she is still weak.
  At home she takes cover only inside the base (the home zone and its roam margin): one whose cover would be outside it
  stays where she is. A guard revived on watch stays at her post.
- `sc downed` in the console shows who is down, the seconds left, which medic is on the way and why each medic can or
  can't go. `sc down <name>` knocks a member down and `sc revive <name>` revives her, for testing.

### Doors

- Members open closed doors on their way (roaming, following, going home, supply runs) and shut them again behind them.
  Double doors and gates work from either side.
- **Locked doors:** a member opens one only if it is your lock (you own it or are on its list). Locked doors in POIs, and
  anyone else's, stay shut.
- **Drawbridges and hatches** are opened and shut again too, so a base whose only way out is a hatch or a bridge does not
  trap its people.
- **A member retreating inside** also shuts the ordinary doors she ran through that you had left open - never a drawbridge
  or a hatch she did not open herself, and never one right beside you.

### Missing members, leaving and death

- **Missing:** a member whose body has gone from the world shows as **Missing - Call back** in the community window. Pick
  them and press **Call back** to bring them back to their post. A member nobody has seen for 30 days while the base is
  loaded is written off.
- **Asking someone to leave:** the talk row *"It is time for you to leave the community."* (then *"Yes. Goodbye."*), or
  **Ask to leave** in the community window (press it twice within five seconds). They leave for good.
- **Death is permanent.** It costs morale (section above) and shows in the window's Recent days. What a member carried in
  their inventory drops as a backpack where they die.

---

## 5. The stockpile, bundles and the packing station

The community lives off a shared **stockpile** of seven resources: **food, water, medical, ammo, materials, fuel and
luxuries**. You fill it with **bundles**.

### Bundles

- Every resource comes in **Small, Medium and
  Large** bundles, worth **3, 5 and 7** stockpile units by default, luxuries **2, 3 and 4**. The settings can give each
  resource its own sizes (`BundleUnitsFood` and the rest, section 20): with food at 2, 5 and 10, a Small food bundle holds
  2 units, a Medium 5 and a Large 10. A bundle's description says how many units it holds.
- Only what a bundle is worth changes with the sizes: the stockpile, what the community eats and drinks, runs, outposts,
  barters, requests and every cost still count **units**, and packing one unit still takes its points. A bundle from
  loot, a reward, a gift or an air drop keeps its size and is worth that size's units; an old one-size bundle counts as a
  Small one. Changing the sizes in a running game re-values every bundle already in a box or a bag. Elsewhere in this
  README, what a run brings home, an outpost makes or stashes, a cost asks or the community uses up is counted in units.
- Bundles stack to 10 and weigh nothing. They cannot be sold or scrapped. You can **open** one to get goods back
  (below).
- You deposit bundles at a **packing station**, or all at once with **Deposit bundles** in the community window (both
  below). You can also carry them to hand to enclaves (section 12).

### The packing station

Craft a **Packing Station** from your backpack (30 wood, 5 forged iron, 2 duct tape). It is a packing bench with
a lockable 8x4 box. Open it and a panel appears under the grid, in two halves, with the last action's message at the bottom.

**Add supplies** is three steps, and the button to press next is lit:

1. **Put supplies in the box.**
2. **Pack all** turns everything in the box into bundles. To pack only one kind, press its icon beside it (the same icons
   as in the list below); an icon is dim while the box has too little of that kind for a bundle.
3. **Deposit bundles** moves every bundle in the box into the stockpile, and earns you Influence. The button says how many
   there are.

**Take supplies** lists the seven resources with what the stockpile has of each. **Take** puts one Small bundle of it in the
box. The number on the button, beside the star, is its price in **Influence** (below): 10, or 15 for medical and ammo, 20
for luxuries, for each unit the Small bundle holds (3 by default, 2 for luxuries: 30, 45 and 40 Influence). A button is dim
while you can't take one: press it anyway and the message says why.

- **How much a pack makes:** as many units as the bundles can hold, in the fewest bundles, the biggest first.
  At the default sizes (3, 5 and 7) 17 units make two Large bundles and a Small one, 11 units a Medium and two Small
  ones, and 4 units a Small one with a unit left over; with food at 2, 5 and 10 (section 20), 17 units make a Large, a
  Medium and a Small bundle, and 8 units four Small ones. The most valuable stacks go first, and anything short of a
  Small bundle stays in the box: part of a unit, and with a Small bundle above one unit the units too few for one (the
  message says so).

**Without walking to the station:** the community window (section 17) has a **Deposit bundles** button too, at the right end
of the stockpile's numbers. One press puts every bundle you carry (backpack and toolbelt) into the stockpile, and every
bundle in the vehicles parked on the same land claim.

- It works while you stand on your home's land claim, or at one of your outposts. The line under the button says how many
  bundles you carry and how many are in vehicles there. For a player who joined it counts only what they carry; a press
  takes the bundles in the vehicles too.
- It empties vehicles you could open yourself: your own, one you have the code to, or a community mate's that is not locked.
  A vehicle somebody has open is skipped, and the message says so.
- A bundle in a locked slot stays where it is, in your backpack and in a vehicle.
- It earns the same Influence as a deposit at the station.

What goes into each resource:

| Resource | What packs into it | Points per unit |
|---|---|---|
| Food | Anything tagged as food or drink that is not water or alcohol | 400 |
| Water | Drinks that hydrate and are not alcohol (river and boiled water, tea, coffee, juice, Mega Crush, smoothies) | 200 (about five boiled waters) |
| Medical | Medical items | 300 |
| Ammo | Ammunition | 2000 |
| Materials | Resources (wood and coal count here, even though they burn; empty jars too) | 1000 |
| Fuel | Gasoline | 60 (about 200 gas) |
| Luxuries | Beer and Grandpa's moonshine, Awesome Sauce and Learning Elixir | 300 (about three beers) |

Points are the items' trade value **per piece**. The game prices bulk goods by the bundle (wood 25 for 50, clay 6 for 150,
scrap iron 10 for 10), so one wood is worth 0.5 points and one clay 0.04, and the fractions add up. One Materials unit is
about 1000 small stones, 2000 wood, 400 concrete mix or 84 forged iron; one Fuel unit is about 200 gas. Whatever is short
of a whole unit stays in the box, and the message says what the box was worth. An item with no trade value at all is never
packed: it stays in the box and the message names it. Type `scl value <item>` in the console (any player; admins can also use
`sc value`) to see what one piece of anything is worth. Craftsmen in the community lower the points needed (section 4).

**Luxuries** are never used up by the day; they pay for the **round of drinks** at the campfire (section 4). Stews and
canned soups hydrate but count as food.

### Opening a bundle

Hold a bundle and click, or pick **Open** on it in your backpack, toolbelt or a box, and **one** bundle of the stack becomes
an assortment of its resource's goods, the way the game's own bundles open: the goods go into your inventory (the game's
list of collected items shows them) and anything that does not fit lands at your feet.

- What comes out is random, but it is worth a part of what packing the bundle took, by the same trade value the station counts.
  Each kind has its own part: **a tenth** for food, medical, ammo and materials, **a quarter** for water, **two fifths** for
  fuel and **half** for luxuries (`BundleOpenShareFood` and the rest, section 20). It is never more than 10% above that, but
  at least **3 items** (`BundleOpenMinItems`; an old one-unit luxury bundle holds 2). Packing goods and opening the bundle again always loses some.
- A **Logistics** member at home adds to it with each star, up to half again as much at 7 stars (section 4): 15% instead of 10%,
  for example.
- A bundle you **Take** from the stockpile at the packing station opens the same way: that is how you get supplies back
  out of the stockpile.
- Each kind opens into everyday supplies of its own resource, each item as one stack at most:

| Bundle | Opens into |
|---|---|
| Food | Canned food (chili most often, beef, chicken, pasta, soup, peas, pears, tuna, sham and more) and cooked meals (grilled and boiled meat, stews, corn bread, baked potatoes, boiled eggs, bacon and eggs) |
| Water | Boiled water most often, red and goldenrod tea, coffee, yucca juice, mineral water, Mega Crush |
| Medical | Bandages and first aid bandages most often, aloe cream, splints, painkillers, vitamins, herbal and regular antibiotics, first aid kits |
| Ammo | 9 mm most often, 7.62 mm, shotgun shells, .44 rounds, stone and iron arrows and crossbow bolts |
| Materials | Wood and forged iron most often, scrap iron, cloth, duct tape, mechanical and electrical parts, glue, springs, leather, metal pipes |
| Fuel | Gas cans (80 a unit, so 240 in a Small bundle at the default sizes) |
| Luxuries | Beer most often, Grandpa's Awesome Sauce, Learning Elixir and Moonshine |

- For scale, a Small bundle at the default sizes opens into 3 to 5 food items, 3 or 4 drinks, a handful of bandages and other
  medicine, about 100 rounds and arrows of a few kinds, or 240 gas. A Large one holds a little more than twice that.
- A Small luxury bundle holds 3 bottles, a Medium one Grandpa's Learning Elixir and two more, a Large one about 5 or 6. The
  Moonshine only fits in with a Logistics member at home.
- The lists are settings (`BundleOpenFood` and the rest, section 20). An item there that does not pack into that resource,
  or that your game does not have, is left out with a line in the log.
- Craftsmen make packing cheaper (section 4). With many of them (counted home or away), an opened bundle never holds more than
  it would still lose you to pack it again. At the default settings only luxury bundles come near that, and fuel with a
  good Logistics member at home.
- `BundleOpen` false (section 20) turns opening off: the bundles are then only for the stockpile, as before.

### Where else bundles come from

- **Store crates always hold one bundle** of their store's resource: **Shamway** food or water (half each; the only
  place water bundles are found in loot), **Pop-N-Pills** medical, **Shotgun Messiah** and **Savage Country** ammo,
  **Pass-N-Gas** fuel, and **construction**, **Working Stiffs** and **Mo' Power** materials (Working Stiffs' and Mo'
  Power's delivery trucks too). It is a Small one 80% of the time, a Medium 17% and a Large 3%. Like all loot it
  follows the Loot Abundance setting: exactly one at the default 100%.
- **Other loot,** now and then, in the containers they belong in: food piles and cupboards; medical piles, medicine
  cabinets and medical coolers; ammo piles, military footlockers and ammo displays; toolboxes (materials); liquor piles
  and beer coolers (luxuries). A pile drops a bundle of its own size.
- **Air drops** (from the radio) always hold at least one Medium food, medical, ammo, materials or fuel bundle, and on
  top of it each of the five rolls a Medium of its own about 1 in 4.
- **Trader quest rewards:** food, medical and ammo rewards can be a bundle (Small at tier 1, Medium at tier 2, Large at
  tier 3); resource rewards can be a materials or fuel bundle.
- **Supply runs, outposts, allied enclaves and the radio's barter** (sections 8, 10, 11, 12).

### Linked storage

**Linked storage** (on the land claim radial, and the **Open storage** button in the community window) opens one loot
window showing every stack in every storage box you placed inside the home zone, as one grid.

- It is a real view, not a copy: taking, splitting, swapping or merging in a cell changes the real box behind it.
- Anything you drop on an empty cell, or shift-click in from your backpack, goes into the **first box with room** for it.
  If no box has room it comes back to you, and a message says why: no box has room for it, or the base has no storage
  boxes at all (place one, then open linked storage again).
- The strip under the grid shows the box count, stacks and free room, and has a **Refresh** button.
- Linked storage shows **one page at a time**, a screen's worth with nothing to scroll: 9 x 10 slots without RE
  Inventory (8 x 7 with AshfallUI), and with RE Inventory as many rows of 9 as its grid shows on your screen. **Prev**
  and **Next** in the strip, with "Page 2 of 6" between them, turn the page, and so does the mouse wheel over the grid.
  It opens on page 1; Refresh stays on your page. The last page also shows the boxes' free room, or it gets a page of
  its own when the last page is full.
- Shift-click and the stash buttons find room on any page, not only the one you see: when items land on other pages, a
  message says which ("Stored on page 3.", or "Stored on pages 3 and 5." when they went to more than one).
- The search box and the categories search every page: once you press Enter or click away from the search box, the
  matches from all the boxes show from page 1 (while you type, the page you see narrows down as in any loot window).
  Clear the search to go back to the page you were on. **Sort** sorts the whole storage from page 1.
- The take buttons work on the whole storage too: **Take All** takes from every page what fits in your inventory, and
  the buttons that fill up the stacks you carry (a second click also takes more of what you already carry) take from
  every page. During a search they take only the stacks that match, from every page, and nothing else - Take All with R
  or the left stick too. After Take All the window closes only once the whole storage is empty.
- With RE Inventory, a page its grid still has to scroll (rotated or oddly shaped items) scrolls with the mouse wheel,
  and at the top or the bottom of that scroll the next turn of the wheel turns the page. With a controller, Prev or Next
  stays selected while you turn the pages.
- An item you hold on the cursor stays there when the page turns.
- With AshfallUI, its loot tabs filter the whole storage, as the search does: pick a tab and the matching items from all
  the boxes show from page 1, and Prev and Next go through them. A tab and a search together show what matches both.
  Back on All items with no search, you return to the page you were on. The tab you pick is the same in every container,
  so linked storage opened with a tab on shows that tab's items from the start. Take All and the buttons that fill up the
  stacks you carry still take from everything, including what the tab hides (during a search, everything that matches
  it). Something you put in that the tab hides, by shift-click, a stash button or a drop on an empty slot, is stored as
  usual, and a message says so ("Stored, but this loot tab hides it. Pick All items to see it.").
- The packing station and the land claim block's own storage are not part of it. Boxes in chunks that are not loaded are
  out of reach (the strip says how many chunks were skipped).
- **Crafting and block upgrades use these boxes too** while you stand in the home (`CraftFromBaseStorage`,
  `UpgradeRepairFromStorage`). SC turns 0-SCore's crafting and upgrading from storage on for this itself, so an 0-SCore
  update that ships them off does not switch it off.

### Influence

**Influence** is what your community thinks of **you**: you earn it by working for the community and spend it when you
take from the community for yourself. Each player has their own balance with each community (the `InfluenceShared`
setting gives each community one shared balance instead). Every earn and every spend also shows as a message ("Deposited
6 bundles: +36 Influence."), and a refusal says how much you are short.
Admins can see every balance with `sc influence` in the console.

**Where you see it:**

- **The community window's header,** left of the Players button: the Influence icon (a star in a ring) and your balance.
  Press it and the morale panel shows your Influence instead: your last 8 changes this session and what each was for,
  the prices, how to earn it, and what tomorrow's stipend pays at today's morale. Press it again, or Players, to go
  back.
- **With no community yet,** the same place says your Influence is held: it is added to your balance when you start or
  join one, and the Influence view takes the favors panel's place.
- **The Home Status panel** (section 9), beside the member count.
- **The packing station:** your Influence is at the top of **Take supplies**, the price of a bundle is on each Take
  button, and the message at the bottom says what a Take cost, what a refund gave back and what a deposit earned.
- **The member inventory panel** (section 15): a gold Influence mark in the corner of a weapon or armor slot where
  taking it off, or swapping it for something worse, costs Influence.
- In multiplayer you see your own balance and changes only: the server never sends anyone another player's.

**Starting out:** you get **50** the first time you are part of a community, whether you start it or join it. That is once
per world: starting a new community after a disband, joining another one or rejoining gives nothing more. A save from
before Influence gives every current player their 50 once.

**Earning:**

| How | Influence |
|---|---|
| Depositing bundles (a packing station, an outpost's claim box or the community window) | 2 a unit (4 for medical, ammo and luxuries) |
| An enclave request you accepted, finished | Its standing gain, 3 to 30 (a gun request pays its points, from 3; a missing survivor reported dead pays 8); a siege also pays each player at the fight |
| A survivor's favor, done | 15 |
| A runner's distress call answered, an outpost held, the home held | 20 to each community player there |
| A contested outpost cleared again | 10 |
| Each day, while morale is 60 or more (75 or more) | 5 (10) to each player of the community who played that day |
| Killing a special zombie | 2 to 50, by type (below) |
| Threatening an enclave | It costs you 25 |

With a leadership-skill mod that publishes your Leadership level, every earn grows with it, up to x1.5.

**Special zombie kills:** each of these you kill pays you Influence. Every variant pays the same as its type: feral,
radiated, charged and infernal ones, and other mods' zombies built on one of them.

| Zombie | Influence |
|---|---|
| Spider | 2 |
| Cop | 5 |
| Screamer | 8 |
| Rancher | 10 |
| Chuck | 15 |
| Mutated | 15 |
| Dire Wolf | 15 |
| Demolition zombie | 20 |
| Zombie Bear | 20 |
| Grace | 50 |
| With Elisk's Zombie Pack: Hush | 5 |
| Bloodshot | 5 |
| Mole | 15 |
| Reaper | 25 |
| Apex Bloodshot | 30 |
| Conductor | 35 |
| Charger | 50 |
| Reaper Harvester | 50 |

- **Your kill:** the killing blow is yours, whether from a gun, a bow, melee, a thrown weapon or explosive, a vehicle you
  drive, or your own turret, dart trap, blade trap or electric fence (its shock). A kill by a member who is following you
  counts as yours too.
- **Burning and bleeding count:** one that burns or bleeds to death from a fire or a wound you gave it is your kill, and
  so is one your shot kills while it is still burning from a campfire or another fire block.
- **One that blows itself up** (a Cop that vomits and explodes, a Demolition zombie) pays the last player who hurt it in the
  10 seconds before (the `InfluenceKillsLastHitSeconds` setting).
- **One kill pays once,** to whoever made it, however many players hurt it; the one who lands the killing blow comes first.
- **Nothing** for a zombie that dies on spikes, falls to its death, or is killed by another zombie or by an admin's `kill`
  command.
- Several kills close together show as one message ("5 special kills: +27 Influence."); each one is its own line in your
  recent changes.
- The server's `InfluenceKills` setting holds the list, so it can change the amounts or add other mods' zombies.

**Spending:**

- **Taking from the stockpile** (Take at a packing station or an outpost's claim box): **10** a unit of food, water,
  materials or fuel, **15** of medical or ammo, **20** of luxuries. A bundle that could not go into the box goes back to the
  stockpile, and its Influence back to you. Taking a bundle and depositing it again always loses Influence. A bundle that
  never reaches you (in multiplayer, you disconnect before it lands in the box) is lost with its Influence.
- **Radio calls:** an air drop **100**, scouting **25**, an ally's fighter **50**, an ally's supply drop **50**, a
  GRANITE supply drop **250** (Medical or Ammo **300**; section 10), a GRANITE weapon drop **200** to **450** by tier,
  a vehicle drop **300** to **800** by the vehicle's tier. A GRANITE contract you took and finished **earns**
  you **20** (section 10). You pay only when the call goes through (a GRANITE
  drop that can't come is given back), and scouting that finds nothing to mark is free (it still uses the day's scouting). An ally's
  call is charged when the ally answers and given back if it falls through before it arrives (it is canceled, or their
  fighter or crate can't reach you). A call still waiting for its time says so, as before.
- **A member's own gear** (section 15): what a member wore and carried when they joined (weapons and armor, not tools) is
  theirs. Swapping it for something as good or better is free, and so is anything on a slot they joined without. A change
  that leaves them worse equipped than when they joined costs twice what their gear score drops (a weapon scores its tier
  x 10 + its quality; an armor piece 3 x its quality, plus 4 for medium armor or 8 for heavy). In the member inventory panel
  the first click on such a change says what it costs, and a second click within 5 seconds pays. Paying makes the new item
  theirs, so the same drop is never charged twice. A player on an older copy of SurvivorCommunity can still make free
  changes but is told to update for one that costs Influence.
- **The Facilities tab's buttons:** 30 to 50 each, shown on the button, paid only when the action goes through, and the
  same price for **Call to work** on the Members tab and **Assign guard** at a Watch Post (section 4, Costs and upkeep).
  Stopping a resident is free.
- **A weapon 0-XNPCCore's AnyWeapon equips on its own** is never charged, because nothing says who handed it over: when
  keeping it would cost Influence they keep their own, and the leader is told to drop it on their Ranged or Melee slot.
- **Free:** linked storage, crafting from storage, an outpost's own stash, opening bundles, a facility's Repair, a well's
  or dew collector's Upgrade by holding **E**, a craft order given in a talk (it starts a work shift), End work, Relieve
  guard, any pick that stops a resident, and everything the community spends for itself (meals, the outposts' and the
  facilities' upkeep, barter, the raiders' demands).

**The rules:**

- A balance never goes below 0: a spend you can't cover is refused, and the message says how much is missing. The owner
  pays like everyone else.
- A player with no community yet earns from favors, enclave requests and special zombie kills and keeps it until they
  start or join one (it is added there), but can't take from a stockpile.
- Leaving a community leaves your balance with it, waiting for you if you come back. A disband loses it (in Shared mode, an
  extra community's players keep theirs: it folds into the shared community with them).
- In multiplayer the server keeps every balance and checks and charges each spend itself.

---

## 6. Talking to members

### The talk rows

What you see when you talk to a member depends on where they are and what they are doing. With 0-XNPCCore the rows
are:

| Member | Rows |
|---|---|
| **Resident at home** (you both inside the base) | Let's talk about the community. / Come with me. / I need you to go find supplies. / Character... / Craft... / Jobs... / It is time for you to leave the community. / Nevermind. |
| **Resident, but you or they are outside the base** | Let's talk about the community. / Come with me. / I need you to go find supplies. / Character... / It is time for you to leave the community. / Nevermind. |
| **Resident on a work shift** | Let's talk about the community. / Come with me. / That's all for now. / Character... / Craft... / Jobs... / Nevermind. |
| **Guard on watch** | As a resident outside the base (orders are refused until you relieve them at their post) |
| **Follower** | Let's talk about the community. / Go back home. / Character... / Craft... / Radial menu / It is time for you to leave the community. / Nevermind. |
| **Runner met on the road** | Let's talk about the community. / Head home now. / It is time for you to leave the community. / Nevermind. |
| **Outpost stand-in** | Nevermind. |

- **Jobs...** (a resident of yours who is not following you) opens 0-XNPCCore's order wheel on their **Jobs** page,
  locked on them, once the talk closes: wood, plants, crops, Butcher, Base Repair and Combat Repair (section 7, Home
  jobs). 0-XNPCCore 3.5.00 has no "Jobs and orders" row any more; a follower has their Jobs, Orders, Roles and Emotes on
  the hold-E ring. **Orders** (Crouch, Scout, Guard and return, the patrol and Clear building) is for followers: a member
  who is not following does not get it on the hold-E ring.
- **Character...** opens the member inventory panel, where you also change their weapons, armor, job tools and the ammo
  type of their gun (section 15). The hold-E ring's **Equipment** opens the same panel, so the ring shows no separate
  **Inventory** on members, and the talk shows no **Open backpack** on members, stand-ins, enclave or band people. The
  panel's **Character** button (the figure beside its close button) opens 0-XNPCCore's character sheet for them, to view
  only: their gear changes in the panel. With
  0-XNPCCore 3.4.06 and 3.4.07 the row was called "Equipment...", with 3.4.05 "Show me your inventory".
- A runner has no "Character..." row: items put in their inventory on the road could be lost.

### The talk link

When you talk to a **resident at home** (both of you inside the base, and they are not on watch), they are linked to you
while the talk or anything you open from it is open: the craft window, their inventory, the order wheel or their hold-E
ring. That is what lets 0-XNPCCore's **Craft...** and **Character...**, and SC's **Jobs...**, work for a resident.

- Give them a craft order or a job, and the link becomes a **work shift** (section 7).
- Otherwise the link ends quietly **2 seconds** after the last of those windows closes, and they walk back to their post.

### Long talk pages

A talk page with more rows than the dialog window shows (10) splits into pages instead of losing its last rows. This works
for every dialog in the game, not only SC's.

- Roll the **mouse wheel** over the rows, push the gamepad's **right stick**, or click the **arrows** beside the "1/2" at
  the top right of the window.
- **"Nevermind."** stays the last row of every page.
- A page that fits is unchanged.

### What members will not do

- **No trading:** members and stand-ins never offer Trade (by talk, radial or voice). Ask to see their inventory instead.
- **No "Pick me up":** SC's people cannot be picked up as an item from 0-XNPCCore's hold-E ring.
- **Spoken orders:** a spoken "pick up" or "hire" to a member is refused, and a spoken "dismiss" sends a follower home.
  The subtitle shows the answer they actually give, as they say it.
- **No debug Remove:** 0-XNPCCore's debug Admin page shows no "Remove (debug)..." on members. It deletes the body without
  a death, which would leave the community's record of them with no body.
- **No pay:** members are never on a Voice Control contract and are never billed. They refuse coins as a gift too, and
  food and drink (below).

### Gifts

With 0-XNPCCore 3.4.06 you can give a follower, or a resident while you talk to them at home, a gift: **Pay / Gift... >
Give a gift...** in the talk (only the gift row shows: members are never billed), or **Gift** on the hold-E ring while
you hold the item. A gift goes into their bag, which 0-XNPCCore fills only so far ("I can't carry any more of that."),
and raises their Bond (section 4).

- **First aid kits and first aid bandages:** they use them when hurt. They count for the medical restock too, so a
  member who was given some is not restocked from the stockpile until they run out.
- **Painkillers:** used when they have no first aid kit or bandage left, for 40 health (section 15).
- **Food and drink are refused (with 0-XNPCCore 3.5.00):** "Dana eats from the community's stockpile: pack food and drink
  at a packing station instead." Members and stand-ins eat and drink from the stockpile. A follower still carries drinks
  to put out fire on themselves: followers at home are kept at 2 drinks from the Water stockpile (section 15). 0-XNPCCore
  takes food and drink as gifts from nobody, so an enclave person you enlisted refuses them with its own line ("I've no
  use for that."). `MemberRefuseFood` false: members and stand-ins answer with that line too.
- **Ammo for their gun:** lands as loose rounds; with Locked & Loaded they load them into their magazines. It counts
  toward the ammo they carry, so the stockpile refill simply comes later.
- **Coins:** refused ("I've no use for that."): members are never paid. An enclave person you enlisted refuses them too.

---

## 7. Orders: following, home, crafting and jobs

### Follow me and go home

- **"Come with me."** (or **Follow me** in the community window) makes a member follow you like a hired companion. At
  most **2 members** follow you at once (enlisted enclave people count toward that).
- **The party cap (with 0-XNPCCore 3.4.06).** "Come with me." (talk, voice or window) is also refused while your party
  is full: 0-XNPCCore's party of 8 counts everyone following you, companions you hired and pay as well as members. You
  are told "Your party is full (8/8)." A member already following you is never refused (`SharePartyCap`).
- Followers use 0-XNPCCore's own following, its formations and stances. The **order wheel** and Voice Control's spoken
  orders work on them (stay, guard, guard and return, wander, patrol, crouch, formations, stances). They keep holding
  that order while still counting as your follower, until you call them back. A spoken "dismiss" sends them home.
- **Their first stance (with 0-XNPCCore 3.5.02).** The first time someone of the community follows you (a member, or an
  enclave person you enlisted) and has no stance yet, they start on **Standard**, the stance 0-XNPCCore gives a new hire
  (its "Hunting" before 3.5.02). Anyone who already has a stance keeps it, and a companion you hired keeps hers when she
  joins. Change it with the order wheel as before; after that first time, SC leaves it alone. (A member set to
  Defensive before SC's update for 0-XNPCCore 3.5.02 starts on Standard at her next follow; set Defensive again and it
  stays.)
- **By voice:** saying "follow me" through Voice Control to a member at home works like **"Come with me."**, with the
  same rules (not on watch, not away on a run or at an outpost, at most 2 followers). They nod and follow; if they can't,
  they say so and a message tells you why.
- **"Go back home."** (or **Go home** in the window) stations them at home. They must be inside the base or near their
  post, or you must be standing inside the base (then they are moved to their post). Otherwise you are told to bring them
  to the base first.
- **Driving (with 0-XNPCCore 3.5.00).** A follower, or an enclave person you enlisted, can take 0-XNPCCore's **Driver** role
  (hold E > Roles) and drive or fly your vehicles; the order wheel's switch picks who drives. Residents, outpost
  stand-ins, and enclave and band people refuse the role ("No, I'm not driving."; a resident at home says to take them
  along). At the wheel with you aboard, or driving on with your order, she stays at the wheel: "Go back home." waits
  until she is out of the driver's seat. `MemberDrivers` false: none of SC's people takes the role, and a follower who
  has it loses it once she is out of the driver's seat.
- A follower who carries a grenade, pipe bomb or molotov can throw it in a fight.
- Members get the bonuses of your **Charismatic Nature** perk, at home as well as while following.

### Crafting

Members craft through 0-XNPCCore's own crafting (**Craft...** in their talk), and their **specialty stars decide their
crafting skills**:

- Each skill of their specialty is set to the skill's top level x stars / 7. A 7-star cook has Food at the top level, a
  3-star cook about 43%, a 1-star cook about 14%.
- Every other crafting skill is at level 1 (the recipes a fresh player has).
- Schematics teach them recipes the normal 0-XNPCCore way.
- Each craft of a recipe from their specialty's skills earns **0.5 specialty XP**.
- 0-XNPCCore's own learning-by-crafting and its NPC XP are off for members; they grow only through SC's skills.

| Specialty | Crafting skills | Starting roles |
|---|---|---|
| Cooking | Food | Cook |
| Medicine | Medical | Cook, Chemist |
| Gardening | Seeds | none |
| Chemistry | Explosives, Medical, Electrician | Chemist, Crafter |
| Mechanics | Workstations, Vehicles, Traps, Robotics | Blacksmith, Crafter, Chemist |
| Craftsmanship | Armor, Backpacks, Blades, Bows, Clubs, Handguns, Harvesting tools, Knuckles, Machine guns, Repair tools, Rifles, Salvage tools, Shotguns, Sledgehammers, Spears | Crafter |

The seven newer life skills (Construction to Entertainment) have no crafting skills or roles of their own, so crafting
magazines don't train them.

**Roles** (Cook, Blacksmith, Chemist, Crafter) decide which stations a member may use. A member starts with their
specialty's roles; after that, your changes on the order wheel's Roles page, by voice, or in the community window's
**Work and roles** row are kept.

**Crafting magazines are training.** A crafting magazine for one of their specialty's skills gives **10 specialty XP per
level** it would have granted (so 55 magazines take a member from 1 to 7 stars, before bonuses). Magazines for other
skills, and all magazines once their specialty has 7 stars, show as "won't help her" on their Read page and are never
used up. A member who follows you reads from **Read** on their hold-E ring.

### Work shifts (residents crafting at home)

A resident can craft at home on a **work shift**:

- **From the talk:** talk to them inside the base (stand at the station you want them to use) and pick **Craft...**.
  The station tabs list the stations within 5 m of you, or their usual home station within 60 m of them. A craft order
  starts the shift, and costs no Influence.
- **From the community window:** select them, open **Work and roles**, and press **Call to work**. They walk over to you.
  The call costs Influence, its price on the button (section 4, Costs and upkeep); **End work** is free.
- What they make on a shift moves from their inventory into the **home crates** as they work. When the crates are full,
  it stays in their inventory and you are told.
- The shift ends **90 seconds** after their last job (at once at night), **3 minutes** after a call with no order, when
  you say **"That's all for now."**, or when you press **End work**. They walk back to their post.
- The craft window's Cancel cancels the job, not the whole shift.
- **A full station output.** What they still have queued waits at the station until there is room, also while you
  have the station open; take some out and they carry on. Their crafts never go into your inventory and never count
  as yours (no crafting XP); they are paid to the member once per item.
- On a shift a resident still counts as at home: they keep their daily specialty bonuses and still defend the base.

### Home jobs and the work kit

Residents also do 0-XNPCCore's **home jobs**, picked from **Jobs...** (the order wheel's Jobs page) during the talk:

- **Allowed for residents:** harvesting wood, picking plants and crops, Butcher, Base Repair, Combat Repair, and Craft.
- **Followers only:** Mine (and clay), Loot here, Follow + loot, and 0-XNPCCore's **Clear building**. A resident asked to
  do one of these says to take them along instead. For Mine and Dig clay, a resident points you to a **mining run** (see [Mining runs](#mining-runs)),
  which brings real ore, stone or clay into the home crates.

How home jobs work:

- **The work kit.** Every member carries a stone axe, a stone shovel and a bone knife beside their weapons, so the jobs
  always find a tool. **They never fight with the kit.** If a zombie reaches them mid-job, their weapon goes back in their
  hand. A better tool you hand over through **Character...** is used first. Each kit tool keeps one quality per member:
  it no longer changes when you swap their weapons or load the game. The same holds for the weapons SC gave them; a
  weapon or tool you hand over keeps its own.
- **Output into the crates.** What a resident gathers (wood, crops, meat and so on) moves into the home crates as they
  work. When their pack fills, it is emptied into the crates and they carry on.
- **Replanting.** A member who picks a ripe crop on your farm replants the plot with a seed of the same crop, from their
  inventory or the home crates. With no seed, the plot stays empty.
- **Repair duties.** Base Repair and Combat Repair need a repair tool (stone axe, claw hammer or nail gun) and the
  materials in an unlocked chest nearby or in their inventory. When the duty starts they tell you what is missing. A duty
  ends after **5 minutes** with nothing they can repair. Base Repair also ends at night; Combat Repair never ends at night
  and keeps going while a foe is near.

**Squad orders never reach residents:** the order wheel's roster and spoken squad orders only move followers.

---

## 8. Supply runs and runners

### Sending someone out

Pick a resource from the talk row **"I need you to go find supplies."** or from **Send on supply run** in the community
window: **Food, Water, Medical, Ammo, Materials or Fuel**. (Nobody goes out just for liquor.)

- Only a resident at home who is not injured and not on watch can go, and they must be loaded (be near the base).
- At most **3 runners** are out at once.
- Followers are not offered a supply run.

### Physical runs

Runners do not vanish: they **walk out of the base** to a real building that has what they were sent for, search it, and
walk back.

- **The destination** is **150 to 700 m** from home: a site the radio scouted for that resource first, then a building
  whose type produces it, then any scavenging site. Never an outpost, an enclave's building, or a building another task
  already uses. A runner in a lent vehicle may go up to **1500 m** (see "Runs in a lent vehicle" below).
- **The trip:** they run there, spend **6 game hours** searching the site, run home and walk the last stretch to their
  post. The community window shows each leg ("Walking to...", "Searching...", "On the way home...", "At the gate").
- **Near you** they are a real NPC: you can follow them, escort them, talk to them (**"Head home now."**) or watch them
  fight. **Far away** they are carried along their route on the game clock, and come back as the same person when you get
  near. While they are near enough to be a real NPC, a pale-blue **arrow with their name** shows them on your map and
  compass (0-XNPCCore 3.4.07's hire arrow; `RunnerMapArrows`), for every player of their community. Residents at home
  show the same arrow (section 4, "Staying home, roaming and defending"; `ResidentMapArrows`).
- **Getting past trouble:** a runner who would run from a fight (Cowardly, or badly hurt with nothing to heal with) does
  not run from a zombie only to walk straight back into it. While something that is after them or can see them stands in
  their way, they step around it, or hold back and shoot. After 30 seconds of waiting on one leg of the trip they move
  on: in your sight they stop waiting for it, out of your sight they carry on along their route.
- **The haul** counts the moment they reach the edge of the base.
- With no building in range, a runner goes on an old-style **hidden run**: gone for a day, back at the next rollover.

### Clearing the site

While a supply runner is near enough to you to be a real NPC at her site, she **goes in and clears the building**: room
by room with 0-XNPCCore's **Clear building**, fighting the sleepers she finds and looting the containers on her way
(`RunSiteClear`).

- **She leaves as soon as it is cleared**, with the whole haul. If her search hours run out while she is still getting
  somewhere (rooms, kills or loot), she stays up to **1 more game hour** (`RunClearExtendHours`); if she stops getting
  anywhere for 3 minutes, she gives the clear up and looks around outside instead.
- **A Timid runner does not fight her way through:** she only loots what she can get to in the building, without opening
  doors or going after the sleepers (0-XNPCCore's **Loot here**).
- **She leaves some buildings alone:** a building a player has an active quest for, an enclave's or a band's building,
  one of your outposts, and a trader's area. There, and when she has given up, she looks around **outside** the building,
  at spots she can walk to, and her radio says "Starting the search" instead of "Going in to look around".
- **What she loots comes home with her** and goes into your home crates when she reaches the edge of the base, with the
  usual message (the same way a mining run's haul does). It is worth at most **3000 points** at the trader's prices
  (`RunLootCapPoints`): she keeps the most valuable things and leaves the rest at the site. A bad roll halves it.
  Medicine and ammo she picks up for herself go into her own bag and stay hers.
- **Her stockpile units** now come only for the part of her search time she did not spend clearing: a runner who cleared
  for the whole visit brings her loot and no units; a runner out of your range searches the old way and brings units as
  before.

### What they bring back

Every step is a whole unit:

- **2 units** to start with.
- **+1 at 3 Wits stars, +2 at 6.**
- **+1 at 3 specialty stars, +2 at 6** for the matching job: Mechanics for materials and fuel, Chemistry for medical,
  Cooking for food, Gardening for water.
- **+1** when morale is above 75, and **+1** with a fuel outpost's motor pool (section 11).
- Traits: **Hoarder +1**, **Tinkerer +1** on materials and fuel runs, **Scavenger +1** on a haul of 4 or more.
- A bad roll halves the haul (rounded down); a runner called home early brings the share of the search done (rounded
  down).
- A runner who cleared her site brings what she looted instead of units for the time she spent clearing (above).

### Risk

- A run's dice are rolled only while the runner is **out of your sight**. Escort them, and real zombies decide instead.
- The base risk is **15%**, minus 2% per Fighting and Shooting star above the first.
- A bad roll means they come back **injured with half the haul**, or (a quarter of bad rolls) **never come back**: a
  death like any other.
- A runner who dies out of sight loses what was in their inventory, and you are told what was lost.
- Runs earn Wits XP, and specialty XP for the matching job.
- **A badly hurt runner turns back.** A runner on the way out or at the site whose health drops to 35%
  (`RunHomeBelowHealth`) with nothing to heal with (no first aid bandage or kit in their pack or bag, and nothing healing
  them) gives up the job and heads home, as if you had recalled them. A message says so, and they tell you themselves in
  person, or over the radio when you both carry one. They bring what they found at the site so far (nothing if they had
  not got there), and come home injured unless they were patched up on the way. A runner who carries a first aid
  bandage or kit uses it and stays on the job.
  - Pinned down by a distress call (below), a runner that hurt ends the call first: with you within 70 m of where they
    called from it counts as a rescue; otherwise the call ends unanswered.
  - While you have their inventory or a talk with them open, they wait: you may be handing them the bandage they need.

### Mining runs

Residents don't do the Mine or Dig clay jobs at home. Instead, **Mine** and **Dig clay** sit beside the resources in the
same list ("I need you to go find supplies." and **Send on supply run** in the community window). They work like a supply
run, but the haul is **real items in your home crates**, not stockpile units.

- **A tool.** For Mine they need a mining tool (any pickaxe, an auger, or the work kit's stone axe); for Dig clay a shovel
  (the kit's stone shovel counts). It can be in their toolbelt, bag or inventory. Without one they refuse and say why. The
  best tool they carry sets the haul: a stone axe or stone shovel brings 60%, an iron pickaxe or shovel 100%, steel 140%,
  an auger 180%.
- **Where they go.** A natural spot **150 to 700 m** from home: away from buildings, water, land claims, bedrolls,
  outposts and enclaves. For Mine they look for one of the biome's ore veins first; for Dig clay, ground with clay in it.
  The community window and the messages name it: "an outcrop of Iron Ore (Pine Forest)", "rocky ground (Desert)", "a clay
  bank (Forest)".
- **The trip** is a supply run's: they walk there, work the spot for **6 game hours**, and walk back. The same risk,
  escort, distress calls and radio apply. A mining runner with a radio has a few lines of their own.
- **What they bring** for a whole run with an iron tool and 1 Wits star:
  - **Mine on a vein:** about 180 stone and 90 ore, mostly the vein's own ore (iron, coal, lead, nitrate, or oil shale in
    the desert), a little of the biome's others.
  - **Mine off a vein:** the same stone, and less than half the ore.
  - **Dig clay:** about 240 clay. In the desert the ground gives half sand.
  - **+15% per Wits star** above the first, trait bonuses, and **x1.25** when morale is above 75. A bad roll halves it.
  - That is a small share of what you would dig yourself in the same hours: a helper, not a mining machine.
- **Delivery.** At the edge of the base the items go **into the home crates**, onto stacks of the same item first. If the
  crates are full, the rest stays in **their inventory** (Character...), and they tell you. If you are away from
  home when they get back, the haul waits until you are home and then goes in.
- With no spot in range (or `PhysicalRuns` off) they go on a **hidden run** and come back at the next rollover with the
  home biome's stone and ore (or clay).
- They will not go mining or digging again while their last haul is still waiting to be put away. Make room in the crates
  first. (Supply runs are not held up by it.)

### Runners with a handheld radio

Put a **Handheld Radio** (section 10) in a member's inventory before a run, and:

- **They talk to you on the way:** setting out, arriving, a good or a poor haul, trouble, heading back, almost home. Each
  line plays once a run, in their own voice through a radio filter, with the words as a message. You hear them only while
  you carry a handheld radio yourself, and not while you are within 30 m of them (then they would just talk).
- **They call when attacked:** a runner who is hurt by a raider or a zombie radios for help once a run. You get a message
  saying where they are, and a map marker follows them until the fight is over. Nothing spawns: you can go and help.
- **Distress calls:** when they reach the site, a runner may be pinned down there (35%), radioing for help. A journal
  quest marks the building. Get within **70 m** and zombies close in on them (more for a veteran: about 4 plus a share of
  your gamestage, at most 24); they show on your compass and map as red zombie heads, to your community's players only.
  Clear them and the run comes home with **1 more unit**. Leave them for 12 game hours and the
  run ends the way bad runs do.
  - A runner rolls for distress only while carrying a radio, and the call is heard only while you carry a handheld or
    your home's land claim has power.
  - A runner you are escorting (within 70 m on arrival) does not roll for distress.
- **Calling them home:** you can turn a runner around with
  **Call home** in the Supply runs section of the radio window's **Our people** tab, or with **Recall home** in the
  community window. Both need the runner to carry a radio (or you to be with them). Called over the radio, they answer
  "Copy that." A runner turned around mid-search brings home a share of what they found.

### Lending a vehicle

You can lend a vehicle of yours to your community's supply runs. A runner sent out while it is parked near home drives
it to the site and back (next section).

- **Hold E on the vehicle > Lend to supply runs.** Only its owner sees the entry, and only while in a community. On a
  lent vehicle the entry reads **Stop lending**. Neither works while someone sits in the driver's seat.
- **Only cars and trucks with 4 or more wheels** can be lent (the 4x4 and modded cars). Bikes need a rider, and the
  gyrocopter and other aircraft are left out; you are told why.
- **The vehicle stays yours.** You can still drive it, lock it, or pick it up; the mark stays on it when you pick it up
  and place it again, and across saves.
- The **Outposts** tab's network summary lists the lent vehicles (**Lent cars**): hover it for each one, whether it is
  loaded, roughly where it is, and whose supply run it is on.
- `ResidentDrivers` false turns lending and driving off (section 20).

### Runs in a lent vehicle

A supply or mining runner whose run gets a lent vehicle drives instead of walking (with 0-XNPCCore 3.5.00).

- **Which vehicle:** a lent car or truck parked within **80 m** of home, with at least **half its health**, an engine and
  nobody in it. The runner takes the nearest one. None sets off during a blood moon.
- **Fuel:** the tank first. If the round trip needs more, the stockpile's Fuel tops the tank up (one Fuel unit is about
  200 gas cans). If the tank and the stockpile together are short, the runner walks.
- **Farther, and more loot:** a runner in a vehicle may go up to **1500 m** from home (`RunCarMaxDist`) and brings back up
  to **twice** the loot (`RunCarHaulMult`).
- **Near you** the runner walks to the vehicle, gets in and drives off. At the site they park, search on foot, then walk
  back to the vehicle and drive home. The vehicle takes real damage and burns real fuel.

- **Far from you** the vehicle travels with the runner out of the world, at a car's pace (`RunCarMps`). The fuel for the
  rest of the run is taken from the tank then. When the runner comes back into the world near you, the vehicle appears
  beside them, or up to about 60 m away (on their way, where it can) when there is no room for it beside them, and they
  walk to it; the fuel for the part not driven is put back. With no room for it anywhere near (thick forest, water,
  buildings), it stays out of the world while the runner walks on, and appears near them as soon as there is room: it
  never goes home before the run is over. A runner who was driving when they left comes back already at the wheel and
  drives on. In multiplayer, away from the host (always on a dedicated server), they mostly come back on foot and walk
  to it instead, because the server only readies the ground close to players and creatures. With no room for the
  vehicle near them yet, they stay out of the world a little longer and drive on; if you stay close by for about 15
  seconds, they come back on foot instead and walk to the
  vehicle. After the run the vehicle is put back where it stood at home.
- **When something goes wrong** (it gets stuck, the runner can't get in, it is too damaged to set off, or it is too low on
  fuel to get home), the runner leaves it where it stopped and walks. If that is away from home, its owner is told where
  (when online).
- **You can still take it.** Drive it away or pick it up, even while it is parked at a site: the runner walks instead. If
  the runner dies on the way, its owner (when online) is told where the vehicle is.
- `ResidentDrivers` false: runners always walk.

---

## 9. Defending the base

### The Home Status panel

While you stand inside the home zone, a **Home Status** panel shows at the top of the screen, right of the compass:

- morale as a colored dot and a word (happy, content, uneasy, miserable): green while content or happy, amber while
  uneasy, red while miserable;
- food, water, medical, ammo, materials and fuel in the stockpile, each **red when it is below what the next day's rollover
  needs**;
- the member count;
- your **Influence** (the star in a ring);
- the base's **noise**.

It hides while a menu is open, and with the HUD (F7).

**Moving it:** press **Move HUD panels** at the bottom of the community window (section 17), or type `sc ui move` in the
console. The Home Status panel and the facility checklist both show, framed in gold, with sample values when they have
nothing to show (also when you turned one off in the settings), and so does the area editor's keys panel (section 4): drag a panel
where you want it, right-click a panel to
put it back, and press **Done** or Esc. The mode's small window moves too: drag its title bar if it is in the way. They stay there
across worlds and saves, and always fully on screen; `sc ui reset` puts them back. With MothUI (and not Ashfall UI) its Edit
HUD moves them instead, and the button is hidden.

### Noise and attention

Your base makes **noise**, and noise draws the dead's **attention**.

- **Steady noise:** 2 per member living at home, 6 per running generator in the zone, 1 per workstation.
- **Event noise** that halves every game hour: anything that makes heat inside the zone (a burning forge or campfire,
  crafting, torches, your gunfire, explosions, broken blocks) and your people's gunfire. Bows are silent.
- Levels: **Quiet**, **Noticeable** from 15, **Loud** from 30, **Very loud** from 50.
- **Attention** (0 to 100%) grows each game hour with noise above 15 and fades 2 an hour. It gains nothing during a blood
  moon or while an attack is open. The panel shows it once it is above 0: "Noise: Loud (42%)".
- Each **manned watch post** cuts attention gain by 15% (at most 45%). Infestations near home add attention (section 14).
- The community window's **Facilities** tab, **Defense**, shows the defense rating, the noise, the attention and how
  fast it grows, and the last attack's result.

### Lights out

**Lights out** is an order for a quiet night, on the community window's Facilities tab under **Defense**.

- You can give it from **2 hours before dusk** until dawn (`LightsOutBeforeDuskHours`), and it lasts **until dawn**.
- Your people keep it down: the noise they make by living at home is **halved**.
- Every **running generator inside the base is switched off**, and with it whatever it powers: lights, but also
  electric traps and turrets, and the land claim's radio (it can't warn you of an attack while you are away).
  Solar panels and batteries are left alone.
- At dawn the generators it switched off go back on, unless they ran dry, lost their engines, have water beside them or
  were replaced. One you switch back on yourself in the night stays on.
- **Lights on** on the same button ends it at once, and so does moving the community home.

### Base attacks

When attention reaches **100%** while you are home, a **horde is called**.

- **No warning by itself:** only a guard on watch sees it coming (below).
- It arrives **1 to 2 game hours** later, from one side, spawning one zombie a second 25 to 50 m outside the zone, never
  within 30 m of you.
- **On your compass and map** each attacker shows as a red zombie head, the game's own zombie marker, to your
  community's players only, until it dies or the fight ends.
- **Size:** about 8 zombies early, 14 at gamestage 50, 22 at gamestage 100 (at most 40), plus 5% per resident. The mix is
  vanilla's screamer-horde list for your gamestage, so ferals and radiated come when they would there.
- **Never** within 2 days of the last attack's end, from 10:00 on blood moon day until the blood moon ends at dawn, or
  while an outpost attack is being fought. A full meter waits at 100% until a horde can be called.
- **Your residents defend the whole base** during an attack: any enemy in the zone or up to 10 m outside it. Cowardly
  members hang back with their gun while the fight is going your way; when it goes against you, against raiders, or
  without a gun, they retreat inside the base (section 4) instead of running from it.
- **Held** (every attacker dead): a message with what the fight cost the stockpile, and **+4 morale** ("Defended the base",
  at most +10, fading a point a day).
- **Salvage:** after a held attack your people strip the corpse pile: **1 material per 5 dead** goes to the stockpile
  (`SalvageKillsPerMaterial`). A fight held without you, or a siege held, gives the same for the horde they faced.
  Damaged and overrun fights give nothing.
- **Leaving mid-fight** (more than 150 m from the zone) hands the rest of the fight to your people (see "Attacks while
  you are away" below). A reload mid-fight brings back only the attackers still standing.
- A fight that stalls (4 game hours in, with no zombie killed or arriving in the last hour) ends, and the stragglers
  become ordinary zombies. It counts as held if your side killed at least one; if none was killed it simply ends, with no
  morale gain.
- Base attacks do not damage your blocks beyond what the zombies themselves break.

### Attacks while you are away

A horde can also be called while you are away (one per absence).

- **Within 100 m** of the claim when it arrives, you fight it live.
- **Farther away,** your people fight it alone for 2 game hours plus 1 per 10 zombies. Come within 100 m before it ends
  and the zombies they have not dealt with yet are at the walls. Leave a live fight and your people fight the rest alone.
- **The result** of a fight you missed is a roll against the **defense rating**: **held**, **damaged** or **overrun**.
  - It uses ammo units (1 per 10 zombies, half again when overrun).
  - Damaged: 1 or 2 residents hurt. Overrun: about two thirds hurt. Each hurt resident uses a medical unit at once, or
    stays injured.
  - **Anyone at home can die:** about 8% for someone hurt against an average horde, more against big hordes or for novice
    fighters, less for veterans, at most 50%. Rarely, even an unhurt resident.
  - Morale **+2** held, **-5** damaged, **-12** overrun (fading a point a day), plus any death's penalty.
  - "Damaged" and "overrun" cost ammo, medicine, people and morale only, not blocks.
- **With a powered radio** you are told when the horde is called, when it hits and how it ended. Without one, you hear
  when you get home. Carry a **handheld radio** and you also hear it said: the guard on watch, or someone at home,
  speaks on the radio in their own voice.
- **Blood moon siege:** a blood moon that passes while you were never within 100 m of the claim is settled the same way,
  15 below the defense rating.

**The defense rating** starts at **20**, and adds: +4 per fit resident; +1 per Fighting and Shooting star above 2; **+10
per manned watch post** (at most +30, only with ammo in stock); +1 per trap or turret in the zone (at most +20); +1 per fit
Light Sleeper (section 4). It loses 15 with no ammo, gains or loses 5 for morale above 75 or below 25, and loses 1 per attacker over 20 (at most -15).

### Watch posts

A **Watch Post** is a block a guard stands on. The numbers below are the defaults (section 20); the post's item
description shows the ones your settings use.

- **Craft** it from your backpack: 10 wood and 4 nails. It comes in every shape (hold Reload on it for the shape menu) and
  can be painted to match your floor. The guard stands **on top** of it, so use the cube, or a plate or catwalk turned
  upside down in a deck. Other shapes register but say a guard cannot stand on them.
- **Place it inside the home zone**, up to **4** posts, with two blocks of air above it. A tower top is best. It faces the
  way you look when you place it. **An arrow shows that way:** on the post's ghost while you place it, over the Guard
  Tower kit's post, and on a placed post you look at, lying where the guard will stand. The post's tooltip says it too
  ("... - faces east").
- **Assign a guard:** hold **E** on the post and pick **Assign guard**. The community window opens on your residents; pick
  one. It costs Influence, the Facilities tab's Assign guard price (section 4, Costs and upkeep). **Relieve guard** ends
  the watch early, free.
- **A shift** lasts **12 game hours** and takes **3 ammo units** from the stockpile at its start (no shift with fewer).
  That ammo pays for the guard's refills first. After a full shift the guard **rests 12 hours**.
- **On watch** the guard stays on the post: no roaming, no chasing, no fleeing, weapon always up. They face the post's
  way, **see 50% farther**, and shoot whatever comes into range: out to their gun's own range, up to **80 m**
  (`WatchEngageMax`), not only as far as their Shooting stars reach. Their stars still decide where the shots land, so far
  shots mostly miss and use the stockpile's ammo. If they have not reached the post about 30 seconds after setting off,
  they are placed on it while you are not looking.
- **Call-outs:** while you are at the base, a guard on watch calls out a horde when it is called ("a horde is gathering to
  the north!") and when they first see it, and an orange skull marker shows its side on the compass and map. When the
  attack is held they call the all clear, unless it was a stalled fight that ended with zombies still standing (then the
  base's "held" message comes without it). They say each of these out loud in their own voice: in person within 30 m,
  farther away over your handheld radio, when they carry one too or the land claim at home has power
  (`HordeVoiceLines`).
- A guard on watch cannot follow you, go on a supply run or be posted to an outpost until relieved. A guard who is hurt
  with no medicine comes down. Picking up, breaking or building over a manned post ends the watch.
- **Watch fatigue:** a watch of **8 hours** or more tires the guard: **-5 mood**, until they have rested after a full
  shift. **Insomniacs** enjoy a night watch: **+3 mood** while it is dark, and no tiredness then. A **Night Owl** has her own
  **+6** on a night watch (her trait) and doesn't tire then either; a member with both gets the +6 only. The community window
  shows it after their mood word ("tired", "enjoys the night watch").
- The community window's **Facilities** tab lists the posts with their guards, and its **Assign guard** picks a guard
  for the first empty post.

### Guard Tower

The **Guard Tower** kit puts up a wooden watch tower with a Watch Post on its deck in one go.

- **Craft** it from your backpack: **782 wood and 4 nails** (the tower's blocks' worth).
- **Placing:** hold the kit and aim at the ground. A ghost of the whole tower follows your aim; **R** turns it. The ladder
  comes toward you and the guard looks the way you are looking, so stand inside the base facing out. The ghost turns red
  where the tower cannot go, and pressing tells you why.
- **Where:** wholly inside the home zone, with room for one more watch post, on fairly level ground, clear of anything
  built, crops, trees, rocks, water and people. Its legs reach down up to 3 blocks over a dip, and terrain up to 2 layers
  inside it is cut away.
- Once up it is ordinary blocks: repair, upgrade or break them like anything you built. Hold **E** on its Watch Post to
  assign a guard.
- If the spot stopped fitting by the time the tower goes up, the kit comes back to your inventory with the reason.
- A tower built before 2026-11-18 shows a mix of paints instead of old wood: stand next to it and run
  `sc tower repaint` in the console (F1).

---

## 10. The radio and the handheld radio

### The land claim's radio

The radio stands on the desk of your **land claim block**. The claim is a powered block: **wire it like a light** (5
watts). With a wire tool, click the power source, then any part of the claim. Without power its radio, its lamp and
the light on its switch box are dark. With power they light up, the lamp gives light, and it hums quietly (a stand-in
sound for now). Then hold **E** on the claim and pick **Radio**.

- An **outpost's claim** is a radio too: with power of its own it opens the same window, and the outpost reports in without
  the home's radio (section 11).
- **Before you have a community** there is no radio: a claim is one as a home or an outpost only. With this mod air drops come
  only when called, so none come until then (`RadioOnlyAirdrops`, section 20).
- **A claim that takes no wire** was placed before its block had this shape (in a game without this mod, or with its
  pre-releases 1 and 2). At home, remove it (hold **E**) and place a new one in the same spot; a grown claim (section 19)
  starts small again. Leave an outpost's claim alone: the outpost is lost with it, and the radio at home covers it.
- **On a server** every player of the community can use the radio. Wiring a claim is for its owner and their allies, as with
  everything in a land claim.
- **Radio Stations from before this version** are decorations now: using one tells you where the radio is. They can't be made
  any more. Pick one up, or take it apart with a wrench to get back what it was made of.
- **Ham radios** still sit in many buildings: press **E** on one to pick it up as a decoration. You can't take one from a
  trader's compound (with the game's default trader-area setting) or from another player's land claim.

The radio window has **five tabs** and an
**alert strip** above them:

- **The alert strip** shows on every tab: up to two things that need you now, the most urgent first. A **siege call**
  comes with **On our way** and **We can't come** (press it twice: they fall without you), **raider demands** on your
  outposts with **Pay** and **Refuse** (section 11), then a **siege in progress**, a **runner calling for help** and a
  **GRANITE contract due** (one your community took and has not finished, under 6 game hours before midnight). More
  than two show as "+N more". Your reply to the last button shows at the bottom of the window, on every tab.
- **Each tab** shows a short note under its name: how many survivors were heard, how many runners are out, how many
  enclaves you know, how many allies, or your level with GRANITE (or whether an air drop is ready). **SOS** or **Siege**
  in red means that tab has an alert (**due** in red on Military: a contract is due).
- The window opens on the tab you used last in this game session, and on **Station** the first time.

**Station**

- **Call for survivors.** One call every **2 days**. A survivor looking for a home answers from a real building **300 to
  1500 m** from home and is marked on your map. They wait **7 days**, and at most 3 contacts are out at once. When you
  get near, they are standing in the building with a favor to ask, like any recruit.
- **Survivors heard** on the radio, and how long each one waits.
- **On the air:** the last 8 radio messages you heard this session, newest first, with the time they came in.

**Our people**

- **Supply runs on the radio.** Each runner, where they are, and **Call home** (section 8). Distress calls are listed under
  it.
- **Outposts reporting in.** Every outpost and what it sends (section 11).
- **Scout.** Once a day, listen for chatter about a resource (food, medical, ammo, materials or fuel): the **3 nearest
  sites** within 1500 m are marked on your map for 3 days, and supply runners go there first. With a **Recon** member at
  home, the 5 nearest (section 4).
- **Barter.** Once a day, trade **3 units of one resource for 1 of another** from the stockpile (food, water, medical,
  ammo, materials, fuel; not luxuries). A **Bartering** member at home cuts the price and a **Haggler** gets one more back
  (section 4); the buttons show the terms.

**Enclaves** (only while enclaves are on): the enclaves you know, nearest first, with their standing, ally benefit and
where they are; their open requests and when they are due; and **Siege calls** with their countdown (answer them in the
alert strip; section 12).

**Allies** (only while enclaves are on): the **Allies** panel: ally barter, **Send a fighter** and **Supply drop**
(section 12).

**Military: GRANITE**

**GRANITE** is what is left of an army airlift unit, flying from somewhere off the map: the people who flew the supply
crates all along. They never turn hostile, never trade, and you reach them only on this tab. With enclaves off, this
tab is the third one.

- **First contact: the stranded soldier.** GRANITE doesn't answer a community it doesn't know. Until it does, the tab
  says **"No contact. Nobody answers on the military channel yet."**: no level, no reputation, no contracts, and every
  GRANITE request is refused. The air drop by plane works as before (it is the game's own), and reputation does not grow.
  - **The call.** **3 days** after your community started (and 1 to 3 game hours more), a **distress call** comes
    over the radio: a soldier is trapped in a building **300 to 1200 m from home**, with the dead closing in. The
    message names the building and how far it is, and the building is marked on your map and compass as **"Distress
    call"**. Never during a blood moon (it waits until after), and only while your home's land claim has power. The
    building is one nobody has cleared, not a trader's and not locked by a trader's quest. If nobody comes, he calls again
    every morning (from 7:00). He waits in a spot with room to stand, never right beside a door. Should he find no place
    to stand in it, he calls from another building, with a new marker.
  - **The fight.** He is inside when one of your community gets near. When you come within 20 m of him (or into the
    building with him), he follows you and **15 zombies** of your game stage come at the building, at most 8 at a time.
    The zombies show on your compass and map as red zombie heads, to your community's players only. If the dead find him
    before you do, he fights where he stands rather than run for a door, and he opens unlocked doors (double doors too)
    on his way. He has a rifle with few rounds and a melee weapon, and wears a set of armor (Army Combat when an armor
    mod adds it, else Commando or Nomad: `MilitaryIntroArmor`, section 20). **He can't die**: when he goes down, revive
    him with a first aid bandage or kit, as often as it takes; he never bleeds out. (Killed outright all the same - an
    explosion that tears him apart, say - he drops nothing and is back near the building.) He never joins your
    community, never counts as a member, never eats or drinks, and costs nothing; he follows you even with your party
    full. With enemy spawning switched off in the world's options, no zombies come and the fight counts as won.
  - **The thanks.** When the last zombie is dead, talk to him. He thanks you; either answer ends the talk with his
    goodbye, and he heads home on foot (he leaves out of sight). If nobody talks to him within 4 game hours, he leaves
    all the same.
  - **GRANITE calls.** The next morning (from 7:00, with power on your home's land claim) GRANITE calls your community:
    one of its scouts put in a good word for you. That is first contact: the Military tab opens at reputation 0
    (level 1, Unknown), and from then on everything below works.
  - It happens once per community. A game saved before this version whose community already has anything of GRANITE's
    (reputation, a contract, a drop, GRANITE's first contact) counts as contacted and never sees it. Saving and quitting
    is safe at every step: a fight you load again brings back the zombies still to kill and the soldier near the building.
  - Multiplayer: the host runs it for each community; the soldier follows the first player of that community to reach
    him, and another of them if that player leaves. His lines play on the radio (the calls) or from him in person, each in
    a voice only he uses, with captions.
  - `MilitaryIntro` false (section 20) skips it: GRANITE answers from the start, as before this version. Switching it off
    is one-way: a community whose intro it ended keeps GRANITE's contact when you switch it on again, and `sc mil intro
    reset` brings the intro back. The console's
    `sc mil intro` shows where your community is, and starts, skips or resets it ([CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)).

- **Reputation and levels.** Each community has its own reputation with GRANITE, starting at 0 (a game saved before
  this version too), and its **level** from it:

  | Level | Reputation | What it opens |
  |---|---|---|
  | 1 Unknown | 0-99 | The air drop as before (vanilla's plane) |
  | 2 Recognized | 100-299 | The aimed air drop, a day sooner; supply drops; tier 1 weapons |
  | 3 Trusted | 300-499 | Tier 2 weapons; vehicles up to tier 2; the recon flyover; the Overwatch soldier |
  | 4 Honored | 500 | The aimed air drop two days sooner; tier 3 weapons; tier 3 and 4 vehicles; the drone strike |

  The tab's header shows the level ("Level 2 - Recognized"), the reputation against the next level ("140 / 300"), a bar,
  and under it what the next level opens. Reputation stops at 500. A loss can drop a level, but never below 0.
- **How it grows:** mostly by **contracts** (below). Besides them: **+3** when an infestation is cleared with one of your
  community's players near it, **+3** when a raider band is wiped out by or near one of you, **+3** for an enclave's
  siege beaten, **+2** for a base attack held. At most **+6 a day** for each community from these four.
  Reputation drops only for a failed or abandoned contract, a lost Overwatch soldier, and a patrol's soldier you kill
  or lose (below); and GRANITE never turns on you. When two communities merge, the one
  that stays keeps its own standing with GRANITE; the other's reputation, clocks, contracts and closed channel go with
  it (its drops on their way are refunded, its taken contracts end at no cost).
- **Drops.** Pick a category, then press **Request**. The line under it says what the drop is and when it lands, or why
  it can't be called now; under that, when each drop can be called again and the drops on their way.
  - **Standard: the air drop.** **With SC installed, vanilla's scheduled air drops never come**: the radio requests one
    instead. The sandbox **air drop frequency** is its cooldown; turn that setting off and the air drop is off. It costs
    the player who calls it **100 Influence** (section 5). While your community is **Unknown** to GRANITE it comes as
    before: vanilla's plane flies over and drops it somewhere near you. From **level 2 (Recognized)** it is **aimed**:
    GRANITE's crate, with the same loot, lands **20 to 50 m from you**, **20 to 40 game minutes** after the call, and the
    next one can be called **a day sooner** than the sandbox frequency gives (**two days** sooner from level 4, Honored;
    never under a day).
  - **Supplies** (from level 2): a crate with **two Large bundles** of one resource for your stockpile. Press the
    pick to go through Food, Water, Medical, Ammo, Materials, Fuel and Luxury. Food, Water, Materials, Fuel and Luxury
    cost **250 Influence**, Medical and Ammo **300**. One supply drop per community a day, whichever resource. It lands
    like the aimed air drop. Off while the sandbox's air drops are off.
  - **By plane.** When an aimed air drop or a supply, weapon or vehicle drop is due, the game's own supply plane flies
    over the spot from a random direction, at the height the game's air drops fly, and the crate falls by parachute from
    under it as it passes. GRANITE tells you it is down when it touches the ground. Saving or quitting while the plane is
    in the air is safe: when you load, the drop comes again with a new plane. `MilitaryDropPlane` false (section 20): the
    crate appears in the sky above the spot with no plane. An ally enclave's supply drop has no plane.
  - **Weapons** (tier 1 from level 2, tier 2 from level 3, tier 3 from level 4): a crate with one gun and its ammo.
    Pick a tier with its button; each button shows what it costs (**200**, **300** or **450 Influence**), the level it
    opens at while it is locked, or how long until the next weapon drop. The gun is one the game gives as a quest
    reward of that tier (other mods' guns too, when they add theirs to those rewards), and the higher your community's
    level, the better its quality. Its ammo: three magazines' worth (at least 30 rounds; a launcher gets only a few
    rockets) and a smaller second batch. With Locked and Loaded installed, an empty magazine for the gun comes too. If
    GRANITE finds no gun for the tier, the drop is called off and the Influence goes back. One weapon drop per
    community every **2 days**, whichever tier.
  - **Vehicle** (from level 3): a crate with a vehicle from one of your vehicle mods, ready to place like any vehicle
    you craft, with a full tank of gas and two vehicle repair kits. Tiers 0 and 1 cost **300 Influence**, tier 2
    **450** (from level 3), tier 3 **600** and tier 4 **800** (from level 4). One vehicle drop per community every
    **7 days**. The game's own vehicles are never on GRANITE's list, so with no vehicle mod installed the list is empty.
  - **Select Vehicle.** GRANITE doesn't offer every vehicle at once: each tier offers **2** of its vehicles, the same
    for the whole world, and they change every **7 days** (on days 8, 15, 22 and so on), working through each tier's
    vehicles in turn. Press **Select Vehicle** to see them: a window over the radio with a page per tier, each vehicle
    turning in a live 3D view (drag one to turn it). The mouse wheel turns the pages (down for the next tier, up for the
    one before), and so do the arrows at the bottom. A tier your community's level hasn't opened shows its vehicles
    locked, with the level that opens it. Click a vehicle to select it: the window closes and the radio shows it beside
    the button, with its tier and cost. Then press **Request**. Close or Esc closes the window and changes nothing. If
    the vehicles change before you call, GRANITE says so and you select again. In multiplayer the host's vehicles are
    everyone's: one your game doesn't have shows "Not installed here" in place of its view, and you can still select it.
  - **Vehicle mods.** GRANITE finds the vehicles of any vehicle mod by itself: an item that places a vehicle, the
    vehicle not one of the game's own, with an engine (no bicycles, carts or trailers). A vehicle mod, or you, can
    decide with tags on the vehicle's item: `scMilDrop` puts it on the list, engine or not; `scMilNoDrop` keeps it off;
    `scMilTier0` to `scMilTier4` set its tier. Section 20 has the whole rule and an example. The console's
    `sc mil vehicles` lists what GRANITE makes of each vehicle, and why, after the vehicles on offer now.
  - **When a crate can't come.** If the player who called it dies or leaves the game, or no open ground is found near
    them in 5 minutes after it is due, GRANITE calls the drop off: the Influence goes back to that player and the wait
    is undone, so it can be called again. Once GRANITE's plane is on its way, the crate comes down at the spot even if
    the player who called it leaves or dies.
  - **With the sandbox's loot turned off** (loot abundance 0) the radio refuses the air drop and GRANITE's drops. Before
    this version it took the Influence and started the wait, but no crate came.
- **Support.** From level 3 (Trusted) GRANITE lends a hand in the field: press **Recon flyover** or **Overwatch**, and
  from level 4 (Honored) **Drone strike**. The three lines under the buttons say, for each, what it does and costs, what
  is under way, or why it can't be called now (the level, the wait, a radio without power).
  - **Recon flyover (75 Influence).** GRANITE flies over you, too high to see or hear. For **10 minutes** (real time)
    every hostile within **150 m of you** is marked: zombies and hostile animals, raiders, and any survivor or group
    hostile to your community. The circle moves with you, and anything hostile that comes into it is marked too (a
    sleeper once it wakes: the flyover can't see into buildings). The marks show on your compass and map and on the
    screen above their heads, for your community's players only: a red zombie head on a zombie, a red enemy dot on a
    raider or an enemy survivor, a red animal track on an animal (an enemy survivor your community's fight already marks
    keeps that one marker). A mark stays until the flyover ends or its target dies or unloads. About 15 seconds after
    the call GRANITE says what it found; the radio's line shows the time left. One flyover per community at a time, and
    one every **day**. A flyover's marks end when the game is saved and quit (its wait does not), and a paused
    single-player game pauses its clock.

  - **Overwatch (150 Influence).** GRANITE lends you a **sniper** for **24 game hours**. The sniper comes on foot from
    out of sight, 40 to 90 m away, and follows you as a follower: they take one of your follower places (the call is
    refused, with nothing charged, when you have none free), obey follow, stay and guard like any follower, and fight.
    The sniper is GRANITE's: nobody can trade with them, take their gear, pick them up, recruit them or invite them into
    the community, and they never eat, drink or count as a member. Each time it is a different person with a different
    name: a woman or a man, at even odds (`MilitaryOverwatchFemaleChance`), who speaks in a soldier's voice of that sex
    and race (section 16). The sniper carries a sniper rifle (with EFTX installed, one of its bolt-action rifles of tier
    3 and up, at random; else the game's Sniper Rifle) and a melee weapon, and wears Ghillie armor when an armor mod adds
    it, else Nomad armor. **The sniper never runs out of rounds** while out: with Locked and Loaded installed, their
    magazines are refilled as they run low; without it, they always have 100 loose rounds. **The sniper can't die**: when
    they go down, anybody can revive them with a first aid bandage or kit, as often as it takes. Left down **3
    minutes**, GRANITE counts the sniper lost: **5 reputation** off, and the loan ends (killed outright all the same - an
    explosion that tears them apart, say - the sniper is lost too, the same 5 reputation, whoever did it). When the time
    is up GRANITE recalls the sniper over the radio; they finish the fight they are in (3 minutes at most) and walk off.
    To send the sniper back early, talk to them and pick **Head back** (only the player who called them has it, not while
    they are down, and it asks first): GRANITE recalls them, they walk off at once and your follower place is free
    again. No Influence comes back, and the wait for the next one is unchanged. If no spot out of sight is found near you
    within 5 minutes of the call (time you are offline counts too), or you leave the community before the sniper comes,
    the call is called off and the Influence and the wait go back. If the community is disbanded while the sniper is
    out, they are gone at once. One soldier per community at a time, and one every **3 days**. Saving and quitting is
    safe: the sniper is back with you when you load.
  - **Drone strike (800 Influence, from level 4).** GRANITE puts one missile on the spot you look at. Press **Drone
    strike**: the radio closes, and two rings on the ground show where the strike would hit as you look around: the
    bright one is its full damage, the faint one how far the blast reaches at all. The attack button (left mouse) calls
    it in, the aim button (right mouse) cancels, and what you hold doesn't fire or swing meanwhile. About **7 seconds**
    later it hits, with one heavy blast on whatever is highest there, a roof or the ground: **10,000 damage** or more to
    everything within **15 m**, falling from there to nothing at **20 m**, enough to kill any of the game's own zombies
    within about 18 m. Blocks within **5 m** take **500** at most. Walls and the ground shield what is behind them. It
    looks as big as it hits: a fireball about 15 m in radius, bursts rolling out along the ground, a tall column of
    smoke that hangs there for several seconds, and a view that shakes when you are near. The kills are yours, their
    experience and their Influence (section 5) too. The drone flies too high to see or hear; anyone near the spot hears
    the missile come in. One strike per community every **3 days**.
    - **Aiming.** Three lines under the crosshair give the distance, why a spot is refused, and the two buttons. The
      rings lie where the missile would really hit: look into a house and they are on the roof, and a line says so. Look
      at a zombie and they are on the ground under it. No rings mean there is nothing to hit there (the sky, or ground
      your game hasn't loaded). Nothing is charged until you call the strike in, and aiming ends by itself, free, after
      30 seconds, when any window opens (Esc, chat, your backpack), when you get into a vehicle, or when you are knocked
      down or die. The radio must still be in reach when you call it in: carry a handheld radio, or stay within 10 m of
      the land claim.
    - **Where GRANITE won't strike** (the rings are red, and nothing is charged): more than **200 m** from you; where
      the blast would reach a community's home, an outpost, a trader or another player's land claim; within **30 m** of
      an enclave's grounds; or with you or another player within **25 m** of the spot.
    - **Danger close.** With your community's members, followers or Overwatch soldier in the blast, GRANITE asks first:
      call the strike in again on the same spot within 5 seconds to send it anyway. SC's own rules still hold: your
      blast doesn't hurt your community's members unless `CommunityFriendlyFire` is on, nor your followers or your
      Overwatch soldier.
      Friendly people it reaches take it as one of your warnings (section 3) and are barely hurt; with every warning
      used up they take it in full, and turn on you.
    - **Called off.** If you leave the game or the community before it hits, or the ground there unloads, the
      strike is called off, and the Influence and the wait go back. Closing the game in those seconds does the same:
      they are back when you load.
    - Multiplayer: every player near the spot hears the missile and sees the blast; only you see your rings. In Shared
      mode, `SharedOwnerOnly` keeps the drone strike to the owner and admins; in PerPlayer and PerParty it is one of the
      owner's orders.
    - `sc mil drone` shows and tests it ([CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)); its price, wait, damage, reach and
      the rest are settings (section 20).
  - Multiplayer: the host runs recon and Overwatch. A flyover's marks are its community's players' only, wherever they
    are; the soldier follows the player who called them (back to that player when they rejoin) and leaves when the time
    is up, with or without that player.
  - `sc mil recon` and `sc mil overwatch` show and test them ([CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)); their prices,
    waits, levels and the rest are settings (section 20).
- **Patrols.** Once GRANITE has made contact with your community, its soldiers walk the roads: **2 or 3** of them in
  file, from one building to another, on a route that passes within 600 m of your home and never through anybody's.
  Each day there is a **50%** chance a new patrol sets out, while fewer than **2** are on the map. They walk day
  and night. You are told when you meet one, and a green rifle on your map follows it.
  - **The soldiers.** Women and men, each with **6 or 7 stars** in every skill, which is up to 60% more damage, 48% more
    health and 24% more speed than a survivor with 1 star, and shots that hit within 30 to 35 m (section 4). The
    Overwatch soldier and the stranded soldier have them too from this version on. They wear Army Combat armor when an
    armor mod adds it, else Commando or Nomad. In half the patrols one soldier wears Ghillie armor (with an armor mod that
    adds it) and carries a sniper rifle. The others carry an assault rifle, a machine gun, a submachine gun or a combat
    shotgun of tier 3 or higher (EFTX's too when it is installed, and always the game's Tactical Assault Rifle), and
    each a blade or a stun baton. They never run out of rounds.
  - **They fight** zombies, hostile animals and raiders, and take on whatever is after you, your people or an enclave's
    within 50 m of them, an enclave's siege included.
  - **Talk to any of them** and the patrol halts. They answer in their own voices.
    - **"Got any work for us?"** The contracts on your community's board (below), one at a time, the High Priority one
      first. Taking one works as on the radio, with the same limits, and needs no radio.
    - **"What have you seen out there?"** The nearest infestation, raider band or enclave within 1 km of them that you
      don't know goes on your map. Once a patrol for each community.
    - **"Can you spare some ammo for this?"** / **"... some first aid?"** (from level 3, Trusted) **50 rounds** for the
      gun in your hands, or **2 first aid bandages**: one of the two, free, once a patrol for each community. They have
      nothing for bows, crossbows and launchers.
    - **"Walk with us."** (from level 4, Honored) The patrol follows you for **4 game hours**, then goes back to its
      route; **"Head back. We'll manage from here."** sends it back sooner. Free, once every **3 days** for each
      community. They follow and fight but take no other orders, are not among your followers (0-XNPCCore still counts
      them in its party of 8 when you hire somebody for pay meanwhile), and can be revived when they go down. One who
      dies on the way costs **5 reputation**. A soldier left far behind comes back to you out of sight. If you leave
      the game for 5 minutes, or your community, the walk ends.
    - While GRANITE's channel is closed to your community they have no contracts, supplies or walk for you.
  - **Don't shoot them.** They warn you first (section 3). After their last warning, or a kill, that patrol fights your
    community for good; other patrols and GRANITE itself don't. The first soldier you kill in a patrol costs **50
    reputation** and closes the channel for **3 days**. One killed by anything else costs nothing.
  - **A dead soldier** drops a backpack with 20 rounds for their gun and 2 first aid bandages, whoever killed them.
    Their gun and armor are never yours: not from the backpack or the body, and nobody can trade with them or open their
    gear.
  - Multiplayer: the host runs the patrols. Each community meets them, asks them and falls out with them for itself; a
    patrol walks with one player at a time.
  - `sc mil patrol` shows and tests them ([CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)); `MilitaryPatrols` false (section
    20) keeps them off the roads.
- **Contracts.** GRANITE posts a board of **4 contracts** for each community at the start of every day (midnight), on
  the tab's **Contracts** section. One of them is **High Priority** (a gold star): it pays **1.5 times** the reputation,
  **+23** instead of **+15**. No more than two are of one kind.
  - **Accept** takes one: it becomes **yours**, a quest in your journal (an infestation or a hunt marked on your map),
    and the whole community hears who took it. Every contract on the board can be taken, each by one player; a player
    can take more than one. The row shows who took it and how far it is.
  - **Done:** your community gains the contract's reputation, and the player who took it gains **20 Influence** (with
    the leadership bonus and the daily cap, like every earn; paid even while they are offline, without the bonus).
  - **At midnight** the offers nobody took go away at no cost, and every contract taken but not finished **fails**: your
    community loses **2** reputation (a pilot's rescue can run on, below). Under 6 game hours before midnight, a taken contract shows in the alert strip.
  - **Abandon** (on your own contract's row, or removing its quest in your journal) costs **1** reputation.
  - **Kill zombies:** a number of zombies (more at each level: 20-30 at level 1, up to 50-60 at level 4). Every zombie
    killed by a player of your community counts, not just the one who took it (no animals, raiders or survivors). Kills
    by spikes, barbed wire and other damaging blocks don't count; kills by turrets and powered traps (a blade trap, a
    dart trap) count for their owner; a vehicle kill counts for its driver.
  - **Clear an infestation** near your home: one already there, or a building near home that the dead take over when
    the contract is taken (section 12; with `Infestations` off there are none of these). It is done when the
    infestation is cleared with one of your community's players near it, as for the reputation gain above. If it ends
    any other way, GRANITE withdraws the contract at no cost. If the building can no longer be taken over when you
    accept (a trader's quest has locked it since, or a supply run or a favor uses it), GRANITE withdraws the offer at no
    cost.
  - **Hunt a special zombie** (only with **Elisk's Zombie Pack** installed): "Hunt a Charger in the Desert". The kinds:
    Charger, Mole, Conductor, Reaper, Reaper Harvester and Apex Bloodshot. The biome opens with the highest game stage
    of your community's players online when the board is posted: the pine forest from the start, the burnt forest from 25,
    the desert from 40, the snow from 70, the wasteland from 120 (only the biomes this map has). The zombie's variant
    follows the game stage of the player who takes it: feral from 60, radiated from 120, charged from 200, infernal from
    300 (a kind without that variant gets the nearest one it has; a radiated Reaper is a Shadow Reaper). GRANITE marks
    a spot on open ground in the part of that biome nearest your home (away from buildings, traders and claims), and
    the zombie appears there when one of your community comes near. Whoever kills it, the contract is done. If GRANITE
    finds no open ground in that biome, the contract stays on the board for another try.
  - **Rescue a downed pilot:** "Rescue a downed pilot, 2.4 km northeast of home". About every other board has one, never two. A
    GRANITE scout helicopter came down on open ground, 300 m to 6 km from your home (as far as the map goes), in a biome
    open to your community as for the hunts. It pays **+20** reputation (High Priority: +30).
    - **The crash site** is marked on your map and compass, and dark smoke stands over it that you can see from far
      off. The pilot, a man or a woman in GRANITE's gear, waits beside the wreck: hurt (40% health), with a pistol.
    - **The fight:** once one of you is within 40 m, 12 zombies of your game stage come, at most 6 at a time. When they
      are dead, the pilot follows whoever of your community is near. In a hurry? Talk to them (as with every survivor, not
      with a zombie within 10 m) and pick **"Come with me. We're leaving."**: they come at once, and 70 m from the wreck no
      more zombies come after you. With none of you there the fight waits: the zombies leave, and those still missing come
      again when one of you is back.
    - **The way home:** they walk with you or ride in your vehicle (with no free seat they come along out of sight, as any
      follower does). They cost nothing and are not one of your followers.
      **"Wait here. I'll be right back."** leaves them on the spot until you ask them along again. If the player they
      follow dies, they stay there until one of you is near again. Inside your home's land claim, out of the vehicle, the
      contract is done.
    - They go **down** before they die, and anyone can revive them like a companion. If they bleed out, the contract
      fails.
    - **Time:** this contract doesn't end at midnight while the pilot is with one of you, nor in the first 24 game hours
      after you took it.
    - **Afterward** the pilot stays at your home until the morning and leaves from 7:00. The wreck can be searched once
      (some ammo, medicine, food) and taken apart with a wrench; two days after the contract ended it is gone.
  - Removing a contract's quest from your journal abandons it; a finished, failed or withdrawn contract closes its quest
    on its own. Your community's level when the board is posted sets the kill counts.
- **The tab's note** shows your level's name from level 2 up ("Recognized"), "ready" while the air drop can be called
  before that, **due** in red while a contract your community took is due before midnight, and **closed** in red while
  GRANITE's channel is closed to your community (an admin's `sc mil freeze` for now). A closed channel refuses every
  military request, the air drop and the contracts too.
- **GRANITE's voice.** GRANITE speaks on the radio in a voice of its own, which no survivor or raider ever uses. It
  speaks when you call a drop (the air drop by plane, an aimed air drop, a supply drop), when your crate comes down or is
  called off, when it refuses your request (the wait, your level, a closed channel, not enough Influence), and when your
  community gains reputation (not when it loses some), reaches a level, drops a level, or its channel is closed or
  opened again. For the contracts: when the day's board is posted (a High Priority line), when one is taken, when a
  hunt's target is sighted, when a pilot's crash site is marked, and when one is done, failed or abandoned. Most of these have two or three lines, and
  GRANITE says each of them once before it repeats one. The first time it speaks to a community it introduces itself
  first, once per community (kept in the save); with the stranded soldier (above), its call the morning after is that
  introduction, and it says nothing to your community before it.
  - You hear it like every radio voice: with a handheld radio, or within 30 m of your home's or an outpost's land claim with power,
    through the radio's filter (`RunnerRadioEffect`, `RunnerRadioVolume`), with its words as a caption ("GRANITE on the
    radio: ..."). Out of range you still get the text message.
  - The text messages stay as they were; the voice comes beside them. **On the air** keeps the message and does not list
    the spoken line too; a line with no message of its own (first contact, a refusal) is listed as said.
  - The drops and the refusals are said to the player who called; the reputation, level and channel lines to every
    player of the community who is online. A contract taken, sighted or abandoned is said to the player who took it; the
    board, done and failed lines to the whole community. A refusal is spoken at most once every 10 seconds, however
    often you press Request.
  - `MilitaryVoice` false (section 20) keeps GRANITE to the text messages; so does `VoiceLines` false.
- **Multiplayer:** the host keeps every community's reputation, clocks, drops and contract boards; an aimed crate lands
  by the player who called it, and every player near it sees GRANITE's plane fly over, as with the game's own air drop;
  a contract's quest goes to the player who took it. The host picks GRANITE's lines, and each player's own radio
  decides whether they hear them.

### The handheld radio

The **Handheld Radio** works by being carried anywhere in your backpack or toolbelt. It has no use action.

- **How to get one:** craft it at a **workbench** (3 electrical parts, 2 mechanical parts, 5 polymer scrap, 2 duct tape),
  find one now and then in electrical loot (Working Stiffs crates, garages, Mo' Power shelves and crates, construction
  crates), buy one when a trader stocks it, or take one from a dead raider (they rarely carry one).
- **The Radio tab:** while you carry one, a **Radio** tab shows left of the Community tab. It opens the radio
  window from anywhere, **relayed through the radio on your home's land claim, which must have power**. Without power the
  window opens, says the radio at home can't relay, and grays out its controls. The lists stay readable, and runners who carry a
  radio can still be called home (radio to radio).
- **For runners:** see section 8.
- **Enclaves and drifters:** while you carry one, their messages to you are spoken aloud too (section 12, "Their voices
  on the radio").

---

## 11. Outposts

Hold cleared buildings away from home and they send supplies to the community every day. Outposts keep working while
both the outpost and your home are unloaded.

### Establishing an outpost

1. Clear a building at least **150 m** from home. Zombies or animals that wander in after you cleared it don't count; its
   own sleepers, raiders and hostile survivors do. A building your followers cleared for you (0-XNPCCore's **Clear
   building**) counts as cleared too, for outposts and for a survivor's "clear that building" favor.
2. Place a land claim inside it and pick **Establish outpost** on the claim's radial, or place an **Outpost Claim Block**, which
   establishes itself when placed.
3. It needs **power on your home's land claim** (or on the claim in the building itself), and a fee of **2 materials
   and 1 fuel** from the stockpile.

You can hold **1 outpost, plus 1 per 4 members**, at most **4**. Outposts over the limit go idle; nothing is destroyed. One overrun by sleepers stays contested until you clear it, then idles.
Your home and outposts are never switched off by the land claim limit; to place another claim, disband an outpost.

### What an outpost makes

What it makes depends on the building:

| Building | Sends home |
|---|---|
| Groceries, diners, farms | Food |
| Clinics, hospitals, pharmacies | Medical |
| Army sites, gun stores, police | Ammo |
| Fire stations | Medical and fuel |
| Hardware stores, industry, junkyards | Materials |
| Gas stations, refineries | Fuel |
| Water works and water towers | Water |
| Anything else | Scavenging: whatever you are shortest of, 1 a day less than the level gives (at least 1) |

**Every rollover** each outpost sends home whole units, step by step:

| Step | Units a day |
|---|---|
| Its level | **1 / 2 / 3** at level 1 / 2 / 3, whatever it makes (medical and ammo too) |
| A big building (tier 4 or 5) | +1 |
| Each member posted there | +1 |
| A posted member whose specialty fits (any stars) | +1, once |
| Built up: 2 beds and 1 facility you built inside (a food outpost may count 10 crops you planted for the facility; wild crops never count) | +1 |
| Mode | quiet -1 (it can make nothing), push +1 |
| Every outpost of the same kind after the best | -1 (never below 1) |

- Once an outpost makes 2 or more, 1 of them is its second resource: a fire station at level 2 sends 1 medical and 1
  fuel, an army site 1 ammo and 1 medical. There is no daily cap.
- **Upkeep:** 1 building material a day for a level 1 or 2 outpost, 2 for level 3. An outpost that is damaged or has
  sleepers back (contested) makes nothing and pays nothing that day; idle ones neither.
- **Hauling:** 1 fuel per 5 units delivered that day (the rest are free).
- Nothing is owed: the stockpile pays what it can. A day it cannot pay the whole upkeep, the network is **run-down**:
  each outpost makes 1 less (it can make nothing) until a day the upkeep is paid in full. A day it cannot pay the
  hauling, the outposts go **on foot**: each makes at most 2 until the hauling is paid in full.
- Without power on the home's land claim, supplies wait at the outpost (up to 3 days' worth) and arrive once it reports in. An
  outpost whose own claim has power reports in by itself.

### At the outpost (the claim's radial)

- **Outpost** opens the community window on the Outposts tab.
- **Linked storage** radios home and opens the home storage right there.
- **Outpost storage** links that building's own boxes.
- The claim's box has the packing station's panel (section 5).
- **Disband outpost** needs two presses. The claim stays yours.

### People, levels and perks

- **Post members** at an outpost from the Outposts tab (**Assign**): one post, and a second at level 2. You can post
  anyone at home from anywhere: they **walk there from home**, the way a runner goes on a supply run.
  - If you are near them, they leave their post on foot and you can follow or escort them; otherwise they set off out of
    sight. Like a runner, they appear on the road when you come near them and you can meet them there.
  - If you are away from home, their body is not loaded. SC loads the few chunks around it for a moment (the body's
    chunk and its 8 neighbors, no graphics), takes them on the road and lets the chunks go again, usually within a few
    seconds. Anyone else standing in those chunks loads for that moment too, so a crowded base can cause a short
    hitch.
  - The journey is safe: no dice, no distress calls, no radio calls. If something attacks them while you are near, they
    fight, and they keep going even when hurt.
  - **On the way** they already hold the post (you can't assign more people than it has posts), but they add nothing
    until they arrive. The outpost's garrison shows them as "on the way to (outpost), about N h"; the Members tab says
    "On the way to (outpost)". Meanwhile they can't be sent on a run, posted elsewhere, put on watch or asked to follow.
  - **Once there**, they take up the post: 1 unit a day each, plus 1 more once when one's specialty fits (cooks and
    gardeners for food, medics and chemists for medical, good shots for ammo, craftsmen for materials, mechanics for
    fuel, gardeners for water). Posted members are away from home like runners and still eat and drink. While you visit,
    their stand-ins guard the claim. If a stand-in dies there, that member died. A walker who reaches the claim while you
    are there turns into the stand-in on the spot.
- **Recall** (the **x** on a garrison post, **Recall home** in the Members tab, or `sc outpost recall`) turns someone on
  the way back, or starts a posted member's **walk home** from the claim. Recalled while you are at the outpost, the
  stand-in steps aside and the member walks off from there (when their body was at home, the stand-in keeps its spot for
  the moment it takes to load it). Walking home they are not residents yet: they become residents when they walk in. Out
  of sight, one who reached the edge of the base waits there until you are home.
- **Sent home by the game:** when an outpost is lost or disbanded its staff walk home the same way, and when it is overrun
  they walk home hurt. Anyone on the way to it turns back.
- If their body can't be loaded or taken (after 30 seconds at most), they travel out of sight instead, and set out for
  real the next time you are home; the log says so. If their body is gone from home altogether, a new posting is called
  off and the message tells you to use **Call back** first. Members posted by an older build are taken on the road the
  first time you are home (or when you recall them).
- Posting journeys always walk, whatever `PhysicalRuns` says (that setting is for supply runs).
- **Levels:** level 2 costs 4 materials and 2 fuel (held 3 days first), level 3 costs 8 materials and 4 fuel (held 7
  days, and someone must be posted there). Each level makes 1 more a day; level 3 costs 1 more upkeep.
- **Modes:** quiet makes 1 less a day at half the risk; push makes 1 more at a higher risk.
- **Perks,** one per kind of producing outpost:
  - **Canteen** (food): hunger hurts morale less.
  - **Field clinic** (medical): one injury healed free each day.
  - **Armed escort** (ammo): supply runs are safer.
  - **Salvage yard** (materials): outpost fees, upgrades and repairs cost 1 building material less (never below 1).
    Establishing then costs 1 material and 1 fuel, level 2 3 materials and 2 fuel, level 3 7 and 4, a repair 1.
  - **Motor pool** (fuel): supply runs bring back 1 more unit.
  - **Cistern** (water): thirst hurts morale less.
- **Workshops:** posted crafters and chemists turn surplus materials and fuel into ammo and medical.
- Staffed outposts sometimes draw survivors in, and runners in distress sometimes hole up at an outpost.
- **Track on map** puts the outpost on your compass.

### Protection

- Sleepers never respawn in an outpost's building, and trader quests and rally resets pass it by.
- If its land claim goes, the outpost is **lost**, with a morale penalty that fades.

### Risk (on in this build)

- Each outpost has a **security** rating from its staff, its tier, your visits, ammo in stock, the defenses you built there
  (spikes, wire, traps, turrets, mines) and fights won.
- **Attack calls** give you **10 game hours** to get there and fight. An attack you do not attend is settled on security:
  **held**, **damaged** (no yield for 2 days, or repair it for materials) or **overrun** (the sleepers are back and the
  staff walk home hurt; nobody dies in a fight you did not attend). The attackers show on your compass and map, to your
  community's players only: zombies as red zombie heads, raiders as red enemy dots.
- **Blood moons** roll every outpost you were not standing at.
- **Neglected** outposts get squatters: something moves into the back rooms, and you must clear it again.
- **Retaking a contested outpost:** go back and clear the building. Its sleepers only wake once you walk into each part
  of it, so walk through every room. The selected outpost's Produces line says what is left ("Retake: 1 room not
  entered, 2 sleepers alive", "1 room to revisit"), and the outpost is yours again within seconds of the last one, with
  a message. Rooms that only a door or switch wakes are never brought back by an overrun or squatters.
- **Raider demands:** past gamestage 30, the nearest hostile enclave within 2 km may demand **2 ammo and 2 food** for an
  outpost by the next day. **Pay** on the radio and they leave it alone for a few days. **Refuse** (or ignore it) and they
  raid it with their own people (section 12).
- **Good news:** now and then an outpost finds a cache too big to carry, and bundles wait in the claim's box.

---

## 12. Enclaves

You are not the only survivors. Other groups have holed up in buildings across the map: families, drifters, preppers and
raiders. Each group is an **enclave** with a name and a building of its own.

### Finding them

- There are about **0.3 enclaves per square kilometer** (at least 4, at most 36), about a quarter of them **raiders**.
  Up to 2 friendly ones may be close to where you start.
- Come within **150 m** of one to find it: "You've found The X, holed up at Y (Neutral)."
- A **powered radio** picks one up every 3 days (the nearest unknown within 2 km), and allies tell you of others.
- **Markers:** a gray fortress for a neutral enclave, green for Friendly, blue for Allied (also on the compass within 600
  m), a red skull for raiders and hostile groups (on the compass within 300 m).
- **Their building is theirs:** no zombies, no land claims, no outposts, no trader quests there. Its loot containers
  belong to them ("That belongs to <name>."), and no NPC loots them: not your followers on a loot job, not anyone's.
  0-XNPCCore's **Clear building** is refused there too ("This is <name>'s place. I won't clear out their home."; in a
  raider group's building: "<name> hold this place. A raider nest is a fight, not a room-by-room sweep.").
- **Their doors are open to visitors:** every locked door of their building (doors, double doors, gates, hatches, garage
  and vault doors) is unlocked when you come near, raiders' too, so you can walk in and find them. The doors are not
  opened and do not become yours (you cannot lock them), and they stay unlocked if the group falls or moves. Their
  containers stay theirs. `EnclaveDoorsUnlocked` (section 20) turns this off.
- SC's own picks (radio contacts, favors, supply runs, scouting) never send anyone there.

### Their people

- A **leader** and 3 to 5 others (3 to 6 for raiders), made the first time you come near and kept from then on: the same
  faces, names, weapons and skills on every visit.
- They appear within about 150 m of their building and go when nobody is near. The leader stays at their spot all day, so
  you always know where to find them.
- They defend their building and its grounds.
- They talk with each other, and in the evening gather around a campfire in their building if it has one (section 4,
  "Social life at home").
- Deaths are real. When the leader dies, the strongest of the rest takes over. When the last of them dies, the enclave is
  gone and its building is free again.
- **Each group has a kind** from its building: growers (farms), medics (clinics), militia (military, police, gun stores),
  builders (industry, hardware), a road crew (gas stations, refineries), or scavengers.

### Standing

Standing goes from -30 to 100: **Neutral** below 30, **Friendly** from 30, **Allied** from 70. It moves with how you
answer their requests, with gifts, and with how you treat their people.

- **Hitting one of them** gets you a warning ("Watch it!"): 1 out of combat, which costs 10 standing, or 5 in a fight,
  which cost nothing (section 3, Warnings).
- **A hit after the last warning, or a death** (by you or your companion) turns the **whole enclave hostile for good**.
- **Threats:** ask the leader **"Hand over your supplies."** and confirm with **"I'm not asking."** They hand over 2 to 4
  small bundles of what they live on, then turn hostile for good a few seconds later. **"Forget it."** takes it back.
- A **hostile enclave** shoots you on sight and will not talk. Your residents, followers and turrets fight its people.
- **Raider enclaves** attack on sight, have nothing to say, and stay home (except to raid your outposts).

### Talking to them

**The leader:** *"What do you need?"* (their requests), *"I brought you something."* (gifts), *"Let's see what you have to
trade."*, *"Tell me about this place."*, *"Would your people join ours?"* (Allied, see below) and *"Hand over your
supplies."*

**The others:** *"Where's your leader?"*, *"Can you come with me?"* (enlist) and *"Would you join us?"* (recruit).

### Trade

The leader of a group that is not hostile is a real trader (the talk row, or Trade on their radial). What they sell
depends on their kind: growers food and seeds, medics medicine, militia guns and ammo, builders tools and materials, a
road crew fuel and vehicle parts, scavengers a bit of everything. Each enclave keeps its own stock, restocked every 3 days.

| Standing | Prices |
|---|---|
| Neutral | Normal |
| Friendly | They pay you 20% more for what you sell |
| Allied | They charge you 20% less and pay 35% more |

### Enlist and recruit

- **Enlist** (*"Can you come with me?"*): they follow and fight for **2 days**, for **500 dukes** at Neutral, **250** at
  Friendly, **free** at Allied. One per enclave at a time, and they count toward your 2 followers. **"Go home now."** sends
  them back. If they die with you, standing drops by 5.
- **Recruit** (*"Would you join us?"*): only a group that is **Allied** with your community lets one of its people join
  you. Below Allied they turn you down: *"We look after our own. When your people and mine stand together, maybe."* Each
  join costs **10 standing**, so a recruit can take a group from Allied back to Friendly (raise it to 70 again before the
  next). An enclave always keeps at least 2 people and lets one go every 7 days. They join with the same face, name,
  weapons and skills.

### Requests

At each day's rollover, enclaves you have found may ask for help (35% at Neutral, 45% at Friendly, 20% at Allied). At most
**3 requests are open** across the map, and at most **3 new calls for help come in a day**. With a powered radio you hear
"The radio crackles: The X is asking for help."

What they ask for, and what it is worth:

| Request | You have | Standing gained |
|---|---|---|
| **Supplies:** a Small, Medium or Large bundle (3, 5 or 7 units at the default sizes) of a resource they do not make (packed bundles, any sizes that add up; more is a gift) | 4 days once you agree | +10 |
| **A gun:** any firearm or launcher (not a bow or crossbow). The better the gun, the more it is worth | 4 days | +3 to +30 |
| **A generator** (from day 10): any item that places a generator | 4 days | +15 |
| **A missing survivor:** one of theirs went out and never came back | 3 days | +15 brought home alive, +8 if you report them dead |
| **An infestation** near them to clear | 3 days | +15 |
| **A siege** (separate, about once a week; needs a powered radio) | 15 minutes | +25 |

- An offer waits **3 days** for your answer. **"Leave it with me."** agrees and adds a journal quest with a marker.
  **"I have it right here."** hands it over on the spot. **"Take one of these."** picks a gun to give. **"No, I can't help
  with that."** declines. **"Let me think about it."** leaves the offer open.
- **Letting them down** costs standing: declining (-5 / -5 / -12 at Neutral / Friendly / Allied), agreeing then failing
  (-8 / -8 / -15), or never answering (0 / -3 / -15). Letting a group down never makes it hostile, but an Allied group let
  down drops back to Friendly.
- **A missing survivor:** they tell you who and where. The first time you get near, it is decided whether they are still
  alive (80% on the day you agree, less each day after). Alive: they hide inside; talk to them (*"Your people sent me.
  Let's get you home."*) and lead them home. Dead: search their remains, then tell the leader.
- **An infestation** is done the moment it is cleared, wherever you are.
- **A siege:** "They're coming over the walls! Please, hurry!" You have **15 minutes** to get within 70 m (halfway
  through, if you are not there yet, they call once more: "Where are you? We're losing the wall! Hurry!"). Then the horde
  comes over their walls from the far side, and their people fight beside you. Kill every one to win. The attackers show
  on your compass and map as red zombie heads, to your community's players only. Too late, or all of
  their people dead, and the enclave falls: its building becomes an infestation. In the radio window's
  alert strip, **On our way** tells them you are coming, and **We can't come** (press twice) gives them up.

### Gifts

**"I brought you something."** lists up to four bundles you carry. Pick one and they get it: **+3 standing**, once per
enclave a day. Gifts can win a group up to Friendly (standing 69) but not to Allied: an alliance still takes their
requests.

### Allies

An enclave at **standing 70 or more** is **Allied**, and does something for your community every day:

| Kind | Benefit |
|---|---|
| Growers | **Share of the Harvest:** +1 food a day |
| Medics | **Open Pharmacy:** +1 medicine a day |
| Militia | **Munitions Manufacture:** +1 ammo a day |
| Builders | **Construction Partners:** +1 building materials a day |
| Road crew | **Filtration Service:** +1 fuel a day |
| Scavengers (one of these, rolled once) | **Comfort in Numbers** (+5 morale), **Overflow Barracks** (+3 beds), **Fight Club**, **Gun Safety Club**, **Jogging Buddies** or **Scavenging Partners** (double Fighting, Shooting, Cardio or Wits XP), **Training and Advice** (half again as much XP in everything), or **Neighborhood Watch** (no new infestations within 500 m of them, and nearby ones spread half as often) |

- Allies also lift morale: **+2 per ally** (at most +6). Losing a Friendly or Allied enclave costs **5 morale**, fading a
  point a day.
- Allies tell you about the enclave nearest to them that you do not know, when you become allies and every 7 days after.
- Only an ally lets one of its people join your community (*"Would you join us?"*, see Enlist and recruit above).
- **Ally barter** (radio window, Allies tab): pick an ally, **Give** what you send from the stockpile, **Get** what they
  make, and **Trade** swaps **2 of yours for 1 of theirs**, once a day per ally (1 for 1 with a Bartering member at home).
- **Radio calls** (Allies tab), each ally once every 3 days:
  - **Send a fighter:** about half a game hour later, one of their best people turns up near you and follows and fights
    with you for **12 game hours**, then heads home.
  - **Supply drop:** about 20 game minutes later, a crate falls by parachute 20 to 50 m from you, holding what they make
    and a medium bundle of their resource.

### Raider enclaves raid your outposts

The raiders who demand supplies for an outpost are a real hostile enclave within 2 km of it. Refuse, and **their own
people** come to the outpost when you arrive (at most 4). Those you kill stay dead, and a group that runs out of people
stops raiding. Your home is never raided by them. While they raid, they show on your compass and map as red enemy dots,
to your community's players only.

### Enclaves move

A group that has **lost half its people**, or has had an **infestation next door** for days, may move to another building
300 to 1500 m away. A Friendly or Allied group tells you where they went over the radio; anyone else just drops off your
map until you find them again. Their old building is free again. A new group moves into the area **5 days after** any
group is lost.

### A whole enclave joins

The leader of an **Allied** group at **standing 90 or more** asks **"Would your people join ours?"** when your community
has room for all of them (counting the 12-member limit). Say **"Welcome to the community."** and:

- Everyone joins with the same faces, weapons and skills, and each brings **2 units** of the group's resource.
- They make their own way to you. Each turns up at home from **6 game hours** later, while you are there. Until then the
  community window lists them as **On the way**: they already eat and need a bed, but take no orders.
- Their building is free: claim it for an outpost before the dead return.

### Their voices on the radio

When an enclave or a band of drifters contacts you, you still get the message, and now you also hear the speaker say
their words in their own voice: the same voice you hear when you talk to them.

- **What is spoken:** an ally's answer to **Send a fighter** or **Supply drop** (or "We couldn't get through to you" when
  a call fails), the fighter's hello when they reach you, a raider enclave's demand on an outpost and its answer when
  you **Pay** or **Refuse**, a Friendly or Allied group telling you it is moving away, a leader's answer as their whole
  group joins you, and drifters thanking you for your help and answering as they join you.
- **Over the radio** you hear it, with the radio's crackle, only while you **carry a handheld radio** or stand **within
  30 m of a land claim of yours that has power** (your home's or an outpost's). Otherwise you get the message alone, as
  before.
- **In person:** when the speaker is within 30 m of you, they say it out loud where they stand. No radio needed. If they
  are farther away by the time it is their turn to speak, you hear it over the radio instead (by the rule above), or not
  at all.
- **Drifters joining you:** the one you talked to gives their answer.
- **Who speaks:** the group's leader. If the leader is dead or away, the next of their people speaks. A group whose
  people you have never met (raiders who send a demand before you ever went near them, for example) gives you the
  message alone.
- **One voice at a time:** a siege call goes first, then the base's horde warnings, then your runners, then the other
  enclave lines. When too many are waiting, the least urgent one is dropped.
- The request announcement ("The radio crackles: ...") and the siege call (and its call again halfway through) are
  spoken too, by the same rule.
- `EnclaveVoiceLines` (section 20) turns these voices off; `VoiceLines` off silences them too.

---

## 13. Bands on the road, random events and wild raiders

### Bands on the road

Now and then a few people walk past your part of the map: **drifters** looking for somewhere to live, or a **raider**
crew.

- Each day there is a 50% chance a new band sets out, while fewer than 3 are on the road. About a third are raiders. A band
  is **2 to 4 people** walking between two real buildings, on a route that passes within 600 m of your home (never
  through it). They walk by day and camp at night (22:00 to 06:00).
- You are told when you meet them ("Drifters on the road, heading for Miller Farmhouse." or "Raiders on the road... they
  shoot on sight!"), and a map marker follows them: gray for drifters, red for raiders.
- **Drifters** talk: *"Where are you headed?"*, *"Stay safe."*, and **"Come to our place."** when you have a home with room
  for all of them. A band that trusts you says yes; one that does not yet says yes 60% of the time (one roll per band).
  Those who join make their own way to your home, like a joining enclave.
- **Trouble:** about a third of drifter bands have zombies on them when you meet them. Kill one of those zombies and the
  band trusts you.
- **Keep hurting one of a drifter band** after their warnings (section 3), or kill one, and the whole band turns on you
  for good.
- **Raider bands** attack on sight: once one sees you within 60 m, the whole crew comes for you until you are 180 m away.
  They never go for your outposts or your home.
- Deaths are real: a dead band member stays dead, with their loot.
- GRANITE's **patrols** (section 10) walk the same way, with a count and a chance of their own.

### Random events

Sometimes the road has a surprise for you. From day 3, while you travel away from home, about four days in seven bring one
event, never more than one a day.

- **A stranger in trouble** calls out to you from the side of the road. They need a bandage, something to eat or a few
  rounds. Help them, ask them what happened, or tell them no.
- **Most of them mean it.** Helping one earns you 15 Influence, and they may have something for you: a gift, a tip, or a
  question of their own.
- **Some of them don't.** Beat an ambush and you earn 20 Influence. What you handed over drops where the stranger falls.
- **Not everybody needs help.** Some want to be paid for the road, some run to you with the dead behind them, and some aren't who
  they say they are. Keep an eye on the vehicle you parked, too.
- **Not everything is what it looks like.** A crate by the road may have been put there for you, and anybody can wear a uniform.
- **Somebody may knock at night.** Now and then, between 21:00 and 1:00, a stranger comes to the gate of your home and asks for a
  floor until the morning. Let them in or send them away. Most are grateful. On such a night a guard on watch is worth having, and
  so is a lock on your boxes: nobody takes anything from a locked one. The gate is the door most ways into your home lead
  through. If nobody can walk in, because there is only a ladder, say, nobody knocks.
- **A companion with sharp eyes helps.** Somebody walking with you who has 4 Wits stars or more may notice that something is
  wrong, and tell you.
- **No map marker shows an event.** Listen for a voice.
- **None come** during a blood moon or while you fight, and on the road none near a home, an outpost, an enclave or a trader.
- **Some survivors have a story.** Ask one to join you, and they may want to tell you something first.

You can make events rarer or more frequent, change how many strangers are bait, or switch events off (section 20). Other mods
can add their own events: `EVENTS.txt` in the mod folder explains how.

### Wild raiders

SC's **raiders** spawn in the wild in every biome, as SC's survivors do, and also make up raider enclaves and raider bands.

- They are hostile to you, your members and zombies, attack on sight, and cannot be talked to or recruited.
- They are built on 0-XNPCCore's bandits: each carries one weapon rolled by tier (early, middle, late), a melee weapon
  for close range, and sometimes a throwable (a molotov early; pipe bombs and grenades later). About 1 early raider in 10
  carries a gun, 1 in 7 in the middle tier and about 2 in 5 late; the rest carry a melee weapon, a bow or a crossbow.
- **Aim and armor (with 0-XNPCCore 3.5.00).** They don't get 0-XNPCCore's bandit aim roll (a bandit's shot that misses
  on purpose) while their Shooting stars aim them (`ShootingSkill`); their aim delay and their tier's damage stay. Nor do
  they get its flat tier armor bonus: only the armor they wear protects them (`RaiderArmorResist`, section 15).
- **Fighting and Cardio (with 0-XNPCCore 3.5.02).** Each raider also has Fighting and Cardio stars, rolled by tier as
  their Shooting stars are (`RaiderFightingStars`, `RaiderCardioStars`; 1-2 early, 2-4 in the middle, 4-6 late): Cardio
  gives them more stamina, Fighting cheaper melee swings (section 4, Skills). A late raider with a club tires later than
  an early one.
- **Hearing gunfire (with 0-XNPCCore 3.5.02).** Raiders go to look where they heard shots, a raider band on the road too:
  it may leave its walk to check out a fight nearby.
- They open unlocked doors; locked doors stop them.
- **Your turrets shoot them:** the powered auto turret with "target zombies" on, and the junk turret and junk sledge with
  "target enemies" on. A motion sensor set to "target zombies" trips on them.
- A dead raider drops a loot bag by tier, and now and then a handheld radio in a backpack of its own.
- Killing one pays more XP the better their weapon.
- **With EFTX or Weapons of the Apocalypse:** their guns and melee weapons are in the raiders' rolls too, each about as
  common among the raiders' weapons as among the survivors' (never EFTX's Removed Guns or that mod's one-of-a-kind
  weapons), and a raider can drop one when killed. A raider's EFTX automatic set to full auto fires short bursts, as a
  survivor's does (section 15).
- **With WalkerSim2:** wild raiders still spawn while WalkerSim2 handles the zombies.

---

## 14. Infestations

Some buildings get overrun. An **infested** building holds about **twice the zombies**, more of them **feral**, and
**something worse** in one of its rooms, until you clear it.

- **When:** each day there is a 40% chance one more building becomes infested (at most about 0.2 per square kilometer at
  once). Buildings 300 to 2500 m from home are far likelier.
- **Getting worse:** the tier rises with the days (tier 1-2 in the first week, up to 3-5 from day 29). An infestation 3
  days old or more may **spread** to the nearest building within 300 m.
- **Inside:** about twice the zombies (1.5 times in tier 4-5 buildings), 35% of them feral at any gamestage, and one
  special: a radiated zombie early on, later a charged or infernal one. A building you already cleared becomes dangerous
  again: its rooms respawn the next time you come near them.
- **Finding them:** come within 150 m ("Infested: X. More of them, ferals, and something worse."), or a powered radio
  reports new ones within 2 km of home. Known infestations show as a purple marker on the map and the compass.
- **Clearing:** clear every sleeper room and the infestation ends: "You've cleared the infestation at X."
- **Near home:** an infestation within **500 m** of your land claim block is spotted by your people at once. Each one costs
  morale by distance (5 within 150 m, 3 to 300 m, 2 to 500 m; at most 15 in all) and draws the dead's attention to your
  base (+1 an hour each). Clear it and both go.
- An ally's **Neighborhood Watch** keeps new infestations away from them. A building lost to a siege becomes infested.

### Sleeper rooms and the zombie cap

In any building, a sleeper room that spawned nothing because too many zombies were already about (the game's zombie cap)
is no longer marked cleared for good: it is due again about a game hour later and spawns the next time you come near.

---

## 15. NPC weapons, gear and looks

SC's survivors and raiders wear the **player's body**: random faces, hair and eye colors from the game's character
catalog, and real armor pieces in their equipment slots.

### Weapons

- **Survivors carry two weapons:** one melee and one ranged. About 15% carry only a melee weapon. Ranged weapons are
  mostly bows and crossbows; firearms are rarer early and common late.
- **Better gear later:** the time and place a survivor turns up, and your gamestage, decide their tier. Weapons and armor
  follow that tier.
- **EFTX's guns:** with EFTX (its Standard or Slow Progress edition) and Stallionsden's NPC Core + KF Fixes installed,
  survivors also spawn with EFTX's guns, 105 of them (108 with its Removed Guns add-on), each at EFTX's own trader tier:
  early survivors carry its tier 0-2 guns, middle ones tier 1-3, late ones tier 3-5 (tier 5 rarely). About 85% of the
  survivors' guns then come from EFTX (without IZY Classic); the vanilla guns keep their odds among themselves, and
  survivors carry a gun as often as before (mostly late ones). With EFTX's No Vanilla Ammo option, a vanilla gun that
  takes no EFTX ammo is left out of the survivors' rolls. Left out as well: EFTX's launchers and its guns with an
  underbarrel grenade launcher. Members you already have keep their guns. Raiders carry EFTX's guns too, the same share
  of their guns as of the survivors' (never the three of its Removed Guns add-on, and their vanilla guns stay in even
  with No Vanilla Ammo), and can drop them when killed. An EFTX automatic set to full auto fires short bursts, a
  survivor's or a raider's. An EFTX gun counts by the tier it spawns at when Influence weighs a member's weapon change
  and when an enclave asks you for a gun (its tier 0 like a vanilla tier 0 gun, 1-2 like tier 1, 3 like tier 2, 4 like
  tier 3, and 5 above tier 3). Its gun models are large, so each one loads the first time an NPC holds that gun rather
  than at the start.
- **Quality by tier:** a weapon's quality follows the tier as armor's does: 1-2 early (T1), 2-4 in the middle (T2), 3-5
  late (T3), and the attachments on it the same (`WeaponQualityByTier`, `GearQualityByTier`, section 20). Each survivor
  and raider keeps theirs: the same person carries the same quality every time you meet them. **No NPC turns up with a
  quality 6 item** - weapon, attachment, armor or outfit. Someone who joins you brings their weapons at quality 5 at most;
  members who joined before this version keep what they have, a 6 included (their work-kit tools excepted: never 6). A
  weapon you hand an NPC keeps its own quality.
- **Daytime spawns follow your gamestage:** by day a survivor or raider in a town comes in at the middle tier from
  gamestage 50 and at the late tier from 100; in the wilderness from 60 and 120 (`DaySpawnsByGamestage` and the
  `...DayT2Gamestage` / `...DayT3Gamestage` settings, section 20). In multiplayer the gamestage of the player nearest the
  spawn counts. Night and city spawns are as before.
- **Attachments:** their weapons can come with attachments, as weapons found in loot do: the first with a 50% chance,
  each further one half as likely, up to the slots the weapon's quality gives (`SurvivorWeaponModChance`,
  `RaiderWeaponModChance` and `WeaponModTags`, section 20). A survivor keeps the same attachments on that weapon from then
  on, and the gun you loot from them has them too. A weapon you hand over keeps its own.
- **Gun lights:** with 0-XNPCCore, a survivor's gun that has a flashlight attachment lights up in the dark. 0-XNPCCore
  decides when (in the dark, for an NPC it counts as hired); the light on the gun follows that switch and is out the rest
  of the time, by day too - also with IZY Classic's attachments, and on a gun you handed a member. The glow around a lit
  gun light is 0-XNPCCore's own: `<GunLightGlow>` false in the `<Light>` section of its `Config/Settings.xml` leaves the
  beam without it.
- **Torch:** SC's survivors carry a torch. In the dark 0-XNPCCore lights it, and with a one-handed weapon they hold it in
  their left hand. A torch in their hand is never taken for their weapon.
- Strangers and enclave people use the gun while it has ammo and switch to melee up close; **when several enemies are on
  them** they keep the gun. Your members follow one **posture** instead (below).
- **Keeping their distance:** with a gun in hand, your members back away from an enemy within 2.5 m and shoot anything
  farther off. **At home they never back out of the base:** the step back (10, 6 or 3 m) always ends inside the home zone,
  on a floor with nothing in the way and out of every zombie's reach; with no such spot they shoot. A back-off that does
  not get them away - the zombie keeps pace, or several do - stops after about 1.5 seconds and they shoot instead, at
  home and away. Grass, flowers and the low billboard crops count as open ground for the step back (never a trap, barbed
  wire or a model). Cornered and reloading (or cornered for 3 seconds straight without one shot at the zombie, or with a
  slow gun - a bow, a crossbow, a pipe gun, a hunting rifle, a double barrel - fired and a zombie after them within
  2.5 m), they swing their melee weapon and stay on it until they have room again - never at a cop, an armed enemy or a zombie they
  cannot swing at; if no swing lands in 2.5 seconds (a fence or bars in the way) the gun comes back and they leave that
  rule alone for 10 seconds. After a back-off, a reload or a heal they hold their spot only with no zombie after them
  within 4.5 m. A badly hurt member with nothing to heal with keeps her distance from 8 m (section 4). Away from home they back off as the NPC framework does.
  `BackOffHome` and the other `BackOff...` settings (section 20) tune it.
- **Team strength** (your members): each one weighs her side - her Fighting stars, health and weapon, the other members
  near her, and you (you count double, but only while you are fighting: you hit a zombie near her in the last 5 seconds -
  a kill counts too; a zombie that is only after you does not) - against the awake enemies within 15 m (during a horde at
  the base, the whole defended area). The fight is **matched** when her side is at least as strong as the enemies
  (a healthy member alone against one walker is; alone against a feral, or two members against four walkers, is not).
  Once matched it stays matched until her side drops below 80% of the enemies; once outmatched it takes two counts in a
  row (about 2 seconds) to be matched again. With a melee weapon, each Fighting star above 2 makes a member count a
  quarter more (Fighting 4: one and a half times), so a good fighter alone is a match for two walkers.
- **One posture per member** decides her weapon and her moves, and her weapon changes **at most once every 5 seconds**:
  - **Melee**: a matched fight, at least 60% health (melee again from 65%; a strong fighter stays in longer: each
    Fighting star above 2 lowers both by 5 points, down to 35% / 40% - Fighting 5 is 45% / 50% - and regeneration out
    of combat always brings her back), a zombie she can swing at, not swarmed. She
    fights with her melee weapon and never backs away. **Her own skill decides how:** with at least as many Fighting
    stars as Shooting stars she takes her melee weapon at once, however far off the zombie is, and walks to it; with
    more Shooting stars she keeps her gun until the zombie is within 4 m, then switches once (and draws it again once
    the zombie is past 5 m). A strong fighter beside her can make the fight matched, but never sends her in. A member
    whose best skill is Shooting fights a lone zombie this way even when the count calls it one too many for her. When a
    fight turns matched again, her switch to melee comes at once.
  - **An empty gun is no gun:** with no rounds left in her gun or her pack she takes her melee weapon at once, fights
    like a melee member and never backs away to shoot.
  - **Kite**: any other fight with a gun that has ammo - more than her side can take, swarmed, hurt, raiders or anyone
    armed, a cop or a demolition zombie, a zombie past a resident's leash, your gun order. She shoots, backs off within
    2.5 m and never switches to melee up close (but see "cornered" above).
  - **A swing she cannot take is the gun:** when the framework will not let her swing (a wall, a fence post or bars in the
    way, a zombie it cannot reach), her gun comes out at once and she kites that zombie for 45 seconds (90, then 180).
  - **Hold** (on watch, or a Stay order): she keeps her post and her gun. **Shelter**: badly hurt (section 4).
  - A Cowardly member hangs back with her gun and runs only from a fight going badly (with no gun she runs, as before).
    **Ordering her gun** ("use your ..." by voice, or 0-XNPCCore's "Melee -> Ranged" toggle on the order wheel) keeps her on
    it until you order her melee weapon ("Ranged -> Melee", or by voice); ordering her melee weapon keeps her on that. The
    toggle and the spoken order are the same order: each sets the other, and `sc team <name> auto` clears both. A gun order
    still gives way when the gun is out of ammo, and cornered while reloading she still swings her melee weapon until she
    has room. Followers count too, away from home.
  `TeamMelee` and the other `Team...` and `Posture...` settings (section 20) tune it; `sc team <name>` shows her count,
  her posture and why, and her weapon's clock; `sc xnpc` counts every member's weapon changes.
- **Shooting skill aims the gun:** they hit nearly every shot within 5 m per Shooting star (5 m at 1 star, 35 m at 7),
  fewer beyond, and aim at the chest.
- **Aiming down the sights (with 0-XNPCCore 3.4.07):** at a zombie 15 m or more away (half the time from 10 m) they count as
  aiming down the sights, as 0-XNPCCore decides it: aimed shots get the critical hit and stagger a player's would, the gun
  kicks less and aim-only perks count. Up close they fire from the hip. They still shoulder the gun as before, and their
  Shooting stars still decide where the shots land (`SurvivorAds`).
- They swing melee weapons as fast as the weapon allows, at the weapon's real reach.
- **Your people hold fire** while you or another friendly is in their line of fire at close range.
- **Out of danger** they lower their arms and put their weapon out of sight.

### Ammo

- A new survivor starts with **30 rounds** of their gun's basic ammo (or **20 arrows or bolts**). What they shoot is gone.
- **Refills come from the stockpile, only at home or at an outpost:** a member whose gun is down to fewer than **10
  rounds** while inside the base or at one of your outposts gets **30 rounds** (or 20 arrows), at most once a minute. The
  stockpile pays in packing points (one ammo unit is about 220 9 mm rounds or 830 stone arrows).
- Out in the world nobody refills them: once dry they fight with their melee weapon until you bring them home or hand them
  ammo through **Character...**.
- **Ammo type.** For a gun that takes more than one kind of ammo (9 mm, HP and AP rounds; shells, slugs and breaching
  slugs; stone, iron and flaming arrows), the line beside **Ranged** in their inventory panel shows the kind they use and
  how many rounds of it they have. Click it for the next kind they have rounds of; right-click for the one before. They
  reload with that kind first, and the stockpile refills that kind (and counts only it as running low). When it runs
  out they load what they have, and switch back once they have it again. **With Locked & Loaded** they load only from
  magazines: rounds of the chosen kind go into a magazine once one is empty (a refill, or loose rounds you hand them), so
  until then the line says "loose" and they keep firing what their magazines hold. The choice belongs to that gun:
  another gun starts from its own first kind. Picking their ammo through
  0-XNPCCore's order wheel or by voice counts as the choice too. With `MemberInventoryPanel` false (section 20) SC
  leaves their ammo kind alone, and 0-XNPCCore's equipment window picks it.
- Members never take ammo from your chests.
- A gun put away for melee keeps its rounds, and a gun in hand is saved loaded.
- **With Locked & Loaded,** survivors and raiders whose gun takes magazines start with loaded magazines for their tier and
  reload like you. Refills go into their magazines.
- **Too many magazines from an older save:** a member who picked up extra magazines before the duplication fix keeps
  them. In the console, `sc mags` lists the members carrying more than their tier's count, and `sc mags <name> trim`
  shows which ones a trim would remove; nothing goes until you add `confirm` ([CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)).

### The member inventory panel

**Character...** on a member (the talk row, or the hold-E ring's Equipment) opens SC's **Survivor Inventory** panel
beside your backpack, instead of 0-XNPCCore's character sheet or the looting screen (strangers, recruits, raiders and
enclave people still get those). Its **Character** button, beside the close button, opens 0-XNPCCore's
character sheet for them (vitals, armor, stance, trust and progress); the panel closes. The sheet is view-only for
members: change their gear here, where the Influence price for their own gear applies (section 5). It holds:

- **their card,** as on the talk card;
- **Weapons:** Ranged and Melee, the two weapons they fight with, and the ammo type of their gun (Ammo, above);
- **Armor:** Head, Chest, Hands and Feet; with the Classic Clothing System its ten slots instead, from headgear to footwear (an
  empty slot tells its name when you point at it);
- **Job tools:** their best tool for Chop, Mine, Dig, Butcher and Repair (a tool that serves several jobs shows as
  "shared");
- **Pack:** their inventory, where you hand things over and take them back; and **Bag:** where they keep ammo and
  magazines. In multiplayer the bag shows only on the host's screen: the game does not send a survivor's bag to other
  players.

You change their gear by dropping items on the slots (in multiplayer, any player of the community can):

- **Weapons:** drop a gun or bow on Ranged, or a melee weapon on Melee, and it becomes the weapon they fight with; the
  one it replaces comes back to you. Take the gun off Ranged and they fight with their melee weapon only. Melee only
  swaps: a member always keeps a melee weapon.
- **Armor:** drop a piece on its slot and they wear it, and their old piece comes back to you; take one off and they go
  without there. A piece made for men only or women only is refused for the other. With the Classic Clothing System they
  wear that mod's clothes, and what can't be worn together is refused, such as glasses under a closed helmet.
- **Job tools:** a tool dropped on a job slot goes into their pack, and they use the best one for each job. You can take
  back a tool you gave them; the work kit stays with them, each tool at its own fixed quality.
- **Exactly as you gave it:** a weapon or armor piece you hand over keeps its quality, attachments and wear (it doesn't
  wear down while they carry it) and comes back exactly so. Their own weapons and armor don't wear out either. No loaded
  round or seated magazine is lost in a swap.
- **Their own gear costs Influence** (section 5): what they joined with is theirs. Taking it, or swapping it for
  something worse, costs twice what their gear score drops; a better item you hand over theirs stands in for it, so
  taking that off costs too. A gold Influence mark in the corner of a weapon or armor slot shows where taking it off, or
  swapping it for something worse, costs Influence. The first click says the cost, a second click within 5 seconds pays
  it. Something as good or better, anything on a slot they joined without, and job tools are free.
- If they die, what you handed over drops with their backpack; if they leave the community, it goes into their pack.
- A refused item stays on your cursor and a message says why: a launcher or explosive, dual pistols, an item a mod marks
  as unfinished, a tool on a weapon slot, armor for another slot. Slots take one item at a time.
- Changing an armor slot here replaces a Wardrobe pick in that slot (Looks, below).
- **It closes when they are hit:** if the member whose inventory is open takes a hit, the panel closes and a message says
  so. Your own fight, or a hit on anyone else, leaves it open, and so does bleeding: you can still hand over a bandage.
- **Moving it:** drag the title bar and the panel stays where you put it. Right-click the title bar, or type
  `sc ui reset` in the console, to put it back. `MemberInventoryPanel` false (section 20) brings back 0-XNPCCore's
  equipment window and the looting screen.

### Giving a member a better weapon

- **Drop it on the Ranged or Melee slot** of their inventory panel (above), even an unloaded gun. The one it replaces
  comes back to you. (0-XNPCCore 3.4.06 has no weapon menu on survivors, so SC's old "Use the weapons I gave you." row is
  gone.)
- **Weapons from any mod** can be handed over: any gun, bow or melee weapon 0-XNPCCore lets an NPC use. Not launchers or
  explosives, dual pistols, tools, or items a mod marks as unfinished (such as Combat Sandbox's unfinished IZY Classic
  guns).
- They keep it in place of their weapon of that kind, and at home the stockpile refills its ammo (Ammo, above).
- Telling them to use a weapon you put in their pack ("use ..." by voice) works the same way: free when it is as good as
  their own or better; when it is worse than what they joined with, it costs Influence (section 5) and you pay at once.
  If you can't pay, they keep their own weapon and a message says why.

### Healing and armor

- SC's people **heal only with items:** they carry a couple of bandages and sometimes a first aid kit, and use one at or
  below 60% health, with the bandage animation. Hand them more medical items and they use those.
- **Painkillers are a last resort.** A member with no first aid kit or first aid bandage left takes painkillers (a gift,
  or ones you put in her pack) at the same point, for 40 health. They count as something to heal with, so a hurt member
  who has them doesn't shelter for lack of medicine (`MedicPainkillers`).
- **Followers carry drinks for putting out fire.** 0-XNPCCore's companions put out fire on themselves with a drink. At
  home a follower with no drink left is given boiled water up to 2, paid from the Water stockpile at its packing value
  (never the water tonight's needs), at most every 12 in-game hours (`MemberDrinks`). Residents don't need one.
- **They restock from the stockpile.** A member at home who runs out of first aid bandages and kits takes **1 medical**
  unit from the stockpile and is topped up to a first aid kit, 2 first aid bandages and 2 cloth bandages (she gets only
  what she lacks), at once, even mid-fight, at most once a day. Before a supply or mining run she does the same if she has
  fewer than 2 first aid bandages and kits. The medical units tonight's injured need are never taken, and nothing is given
  if her pack is full. `MedsResupply` (section 20) turns it off: then you manage their supplies by hand. `sc meds` shows
  who was restocked and why not.
- **In an emergency the daily limit does not apply.** A member at home with no first aid bandage or kit left, nothing
  still healing her and under half her health is restocked at once, even if she was restocked earlier that day
  (`MedsResupplyEmergencyBelow`), at most once an in-game hour (`MedsResupplyEmergencyCooldownHours`). The other rules
  above still hold: a medical unit to spare, room in her pack.
- **They don't bandage with a zombie on them - they back off first.** While an enemy that is after her is within 3 m, a
  member backs away from it (10, 6 or 3 m, inside the base at home, near you when she follows you) until nothing after
  her is within 4 m, then uses the item. With no room to back off, in her shelter room, on watch or told to stay, she
  uses it at once; as soon as the zombie keeps up with her (2 s without gaining 1 m) she uses it too, and after 6 s held
  without getting clear, anyway (`HealBackOff`, `MedicSafeDistance`, `MedicMaxWait`). **Cornered** - no room to back off at
  all - she keeps fighting while her health is above 35% and uses it at once only below that (a bandage stops her attacking
  for a few seconds); every 4 s she looks for room again (`CorneredHealBelow`). With `HealBackOff` false she keeps her weapon and fights instead, and uses it
  only once the zombie is dead, gone or farther off - or after 6 s under a quarter of her health. Under half her health
  she uses a first aid kit before a first aid bandage.
- **They recover slowly out of combat.** While nothing threatens her a member regains 0.2 health a second, up to 70% of
  her health; above that only medical items heal (`RegenOutOfCombat` and the `Regen...` settings). Only a threat to her
  holds it: a zombie within 30 m that is after her or can see her, or any zombie within 12 m - so it also helps in a lull,
  with zombies behind walls or chasing someone else farther off. Raiders, enclave people and strangers don't.
- Their armor protects them as well as it would protect you. It doesn't wear out. `SurvivorArmorResist` and
  `RaiderArmorResist` in `Config/blocks.xml` lower that: -0.5 is half (how it was before 2026-11-21), -1 none. They
  can't go above 0: more than your protection would make a well-armored NPC immune.

### Looks

- Clothes come from vanilla's armor sets by tier (light sets likelier early, heavy ones later), or now and then a whole
  outfit from a supported armor pack, if installed. Outfits follow the tier the same way: light ones likelier early and
  rarer late (`OutfitTierWeights`, section 20). Tier 1 survivors never wear heavy armor, whether a vanilla set, a piece
  of one or an outfit (`OutfitClassMinTier`).
- **Other armor packs too.** An armor pack that 0-XNPCCore dresses its
  own NPCs in (a Visible Clothing style pack) now dresses SC's survivors and raiders as well, even when SC has no entry
  for it: each of its sets becomes one more outfit, rolled the same way, for the sex its meshes fit. A pack counts once
  however many sets it has (before the tier and sex factors), so a big pack does not crowd out the rest
  (`AutoOutfitPackWeight`, section 20). `sc gear auto` lists what was found. People who already exist keep their
  clothes. After adding or removing an armor mod, or changing 0-XNPCCore's armor settings, restart the game, not just
  the world.
- **A look is kept.** Members, recruits, enclave and band people keep theirs in their records. A survivor the world saves
  without one - a companion you hired the normal way, a survivor made with the console - keeps the face and clothes it
  was given too, saved with the community's file. (Earlier builds gave such a survivor a new look at every load.)
- **With the Classic Clothing System** installed, survivors, enclave and band people, raiders and GRANITE's soldiers wear its
  clothes instead of the game's armor. Most are dressed piece by piece, any shirt with any pants, shoes, jacket, hat and
  glasses that can be worn together, so hardly two look alike; about one in four wears a whole outfit, such as a
  firefighter's or a police officer's. Armor goes by tier and isn't guaranteed: now and then a piece of cloth, leather or
  hide at tier 1, more often one of scrap, mining or football gear at tier 2, and mostly iron, military, SWAT or steel at
  tier 3. Raiders have rougher clothes and armor of their own (`ClassicMix`, section 20). GRANITE wears its military
  clothes, or Army Combat and Ghillie with the add-on that has them. Everybody is about as sturdy as without that mod
  (`ClassicResist`, section 20). People in an existing save change when they load; armor you had given a member goes into their
  pack. Without that mod, everybody wears the game's armor again. The clothes are more detailed than the game's armor: with a
  crowd around you, `ClassicClothes` = false gives a higher frame rate.
- **Wardrobe:** with 0-XNPCCore's Wardrobe ("Dress your hires") you can dress SC's people - members, recruits, enclave
  and band people, never raiders - in armor they carry. The pick is saved with them. "Back to my own" puts back what
  they wore before, until you reload the world; after a reload the piece they wear counts as their own.
- **With Vanity Vault:** a few survivors have a body paint (1%), a face paint (2%) or a tattoo (15%); raiders far more often,
  from wilder designs.
- **With Vanity Vault, the face comes first and the skin tone suits it.** Vanity Vault splits a look in two: the skin tone
  (Alabaster to Espresso) sets how light or dark the skin is, and the face (16 faces: 4 each with White, Native, Black and
  Asian features) sets the features. A new survivor or raider gets their face first, then a tone that fits it: a Black face
  never comes with very light skin, and a White or Asian face never with very dark skin. The tones each face can get are the
  setting `SurvivorTonesByFace` (section 20). Without Vanity Vault nothing changes.
- **Hair color follows the skin tone and the face.** Medium skin tones never get natural blond or red hair; dark tones also
  never get light brown; light tones can have any natural color. Which tones count as medium or dark differs a little
  between men and women (the same tone looks lighter on one than on the other). With Vanity Vault the face counts too: an
  Asian or Native face is treated as at least medium and a Black face as dark, so a Black face with light skin gets dark
  hair. Without Vanity Vault: Asian and Native as medium, Black as dark, White any color. Gray and white hair stay as common
  as before on every skin, about 1 in 5. Dyed colors (pink, blue, green and so on) still turn up now and then on anyone.
- **Long hair on men is rare.** A new man never gets Vanity Vault's ponytail, side ponytail or pigtails
  (`SurvivorNoRollHairsMale`, section 20), and about 1 in 20 of the men with hair (`MaleLongHairChance`) gets one of the
  long cuts; the others get the shorter styles. Vanity Vault offers its long and tied styles to men as well, so before
  this about a third of the men wore one. Which styles count as long is `SurvivorLongHairsMale`. Men you already know keep
  their hair, a ponytail or pigtails too. `sc look sim` shows the shares ([CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)).
- **Bald women are rare.** About 1 new woman in 50 is bald (`SurvivorBaldChanceFemale`, section 20), against about 1 man
  in 7 (`SurvivorBaldChance`); women used to be bald as often as men. Women you already know keep their hair, or the lack
  of it.
- **People you already know are fixed too.** A survivor whose natural hair color does not fit their skin and face gets a
  fitting one the next time they load (always the same one for that person, and never gray or white in place of a
  young-looking color); the rest of their look stays: **their face and skin tone are never changed by themselves.** If an
  older survivor's skin tone does not suit their face, `sc look <name> tone` gives that one survivor a tone that does (only
  when you ask; [CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md)). Dyed hair is left alone, and so is a face that came from 0-XNPCCore's character
  creator (one taken on with this version or later: a creator face a survivor took on before it is not recognized, and its
  hair color can be changed like anyone else's).

---

## 16. Voices and subtitles

### The NPC's line

When you talk to a survivor, **their line shows in a panel above your responses**, so you always see what they said.

### Where messages show

SC's messages (your community's news, the replies to what you ask, refusals, the radio's captions) show as **pale yellow
lines in the chat window** at the top left, each with its sound, so a long one no longer runs off the screen.

- **With a menu open** (the backpack, a trader, SC's windows), which covers the chat, each message also shows as the
  tooltip above your toolbelt; the chat still gets the line.
- **The same message twice within a second** shows once.
- With `MessagesInChat` false (section 20) they show as the tooltip above your toolbelt, as before.
- Words a survivor says aloud near you keep showing in Voice Control's subtitles.

### Recorded voices

- Survivors speak their talk lines in **recorded voices** (generated with ElevenLabs). There are **16 voices**, two for each
  race (White, Black, Asian, Native) and sex. Each survivor keeps one voice of their race and sex.
- **All 16 voices are recorded.**
- **Raiders have voices of their own:** eight raider voices, one for each race and sex, say the raiders' taunts. A raider
  speaks only in a raider voice, the one of their race and sex (another raider voice of their sex if that one is
  missing), and survivors never speak in a raider voice.
- **GRANITE has a voice of its own** for its radio lines (section 10), used by nobody else: no survivor or raider ever
  speaks in it.
- **With Vanity Vault, voices follow the face.** Vanity Vault replaces the four races with skin tones, and the features a
  player reads as White, Native, Black or Asian come from the face (section 15). So each survivor speaks with the voices
  of their face's race, with one exception: a White or Asian face with a dark skin tone (for men Bronze, Umber and
  Espresso; for women Chestnut, Umber and Espresso) speaks with Black voices. Survivors you have already met switch to a
  voice that fits their face the next time they load. The settings are `VoiceRaceByFace` and `VoiceDarkTonesMale` /
  `VoiceDarkTonesFemale` (section 20); with `VoiceRaceByFace` off, the skin tone alone decides (`VoiceRaceBySkin`), as in
  the previous version.
- Lines with a name or a number in them say only the part without it; the panel shows the whole line.
- **Every line has its recording** in all 16 voices (1,010 each): with the greetings by mood, the talk openers, the strangers'
  and enclaves' greetings, the low-morale lines, an enclave's refusal to let
  one of its people go below Allied, the talk lines about favors for players with no home, the training line after reading
  a magazine, the
  refusals about the work kit, field jobs, trading and a full party, a mining runner's radio lines, an enclave's request
  announcements and siege calls on the radio, 0-XNPCCore 3.4.06's newer lines (thanks for a gift, going down, crafting,
  ammo and books) and the role and emote replies, and the **activity lines** (below) for the gym, the range and the latrines.
- Voices play through Voice Control's player with **lip sync** when Voice Control is set up on that NPC.
- **Voices come from where the speaker is:** full volume up close, quieter with distance and from their direction, and
  silent beyond 40 m. A shout, like a stranger's call from the road, carries twice as far. A raider's taunt carries the same
  way as a survivor's voice, so you hear which way a raider is and roughly how far (`VoiceMinDistance`, `VoiceMaxDistance`;
  `TauntMinDistance` and `TauntMaxDistance` can still make taunts carry farther, section 20). In multiplayer every player hears
  it from where the speaker stands. The radio is the
  exception: it sounds the same wherever you turn.
- **Pausing the game pauses the voices:** in single player (or hosting with nobody connected), the pause menu stops SC's
  voices like the game's own sounds. A line that was playing goes on where it stopped when you resume, and no new line (a
  greeting, chatter, small talk, a taunt, the radio, an activity line) starts while the game is paused. An answer to
  something you asked a survivor through Voice Control that arrives while paused is kept and spoken, in order, when you
  resume; Voice Control's other lines, on anyone, are skipped while paused. A line SC handed to Voice Control's player
  stops instead of pausing. The radio's next line, a horde warning said in person and a small-talk answer wait for the
  resume, and the gaps between greetings and chatter don't run down while paused. A multiplayer game with a player
  connected never pauses.

### Greetings, chatter and taunts

- **Greetings:** survivors greet you in a line that fits who they are to you (a stranger, a recruit, a member at home, a
  follower, one of an enclave's people) and, for members, their mood (below), the first time each day you see them
  within 12 m, and when you walk up to them. A survivor who just joined your community doesn't greet anyone for
  10 minutes, so you don't get a "hello" right after "Join us" (`GreetJoinQuietSeconds`).
  Strangers in a group greet you once: when one of them greets you, the others around them do not greet you one after
  another (walking up to one and looking at them still gets you their greeting).
- **Small talk:** residents and enclave people talk with each other where you can overhear them (section 4), in their
  own voices.
- **Chatter:** every minute and a half or so, a resident at home near you says something to nobody in particular.
- **Activity lines:** a member assigned to the gym or the range talks while she trains, in her own voice, heard by
  everyone near (section 4, Training on assignment). At the gym: as she starts at her piece ("Alright, time to put in
  some work."), now and then while she trains, and as the session ends. At the range: as she starts, after a string by
  how it went ("Now that's a tight group." or "Okay, nobody saw that."), now and then after a reload, while she gathers
  her arrows, and as the session ends. The end line comes when it is done, when you stop her, or when she has nothing left
  to learn, not when she is hurt or the range is gone. Not every moment gets a line: at most one now-and-then line every
  two and a half minutes per member, at even odds (a 15-minute gym session with you nearby: about four lines); a reload
  line is rarer (half the odds) and never takes the place of the line after the string. Never in a fight,
  with an enemy near, during a base attack, while the game is paused, or over someone else's line, and only within 15 m
  of a player of her community. A resident cleaning the latrines talks too (section 4, Latrines): as she starts cleaning
  ("Gloves on. Let's get this over with."), now and then while she cleans, and when she is done or you stop her. These
  lines are recorded in all 16 voices. `ActivityVoice` (section 20) turns them off.
- **When morale is low, members say so.** A member whose mood is Uneasy or Breaking (the community window's words) now
  and then grumbles in place of her chatter line ("Every day feels longer than the one before."), with no more lines than
  before. Talk to one and she may open with it instead of "Hello friend, how can I help you?": about one talk in three at
  Uneasy, two in three at Breaking, the same member at most every 10 minutes; the menu is unchanged. When community
  morale drops into Uneasy or Breaking (the morale icon turns amber or red) and stays there a minute, the nearest member
  says one line, once per band per day. The member who threatens to leave says "If things don't change soon, I'm
  leaving." when she is near you, and opens her talks with it. At Breaking, members at home stop greeting you. Each
  member speaks for her own mood; the one threatening to leave counts as Breaking. `MoraleVoiceLines` (section 20)
  turns it off.
- **Greetings follow the mood.** Members greet you from 28 lines, picked by the worse of their own mood and the
  community's morale: while both are 50 or more (the morale icon green) they can sound upbeat ("Look who's back! We were
  starting to wonder."); while either is lower, half of what they say is tired or worried ("Hey, boss. Everyone's running
  on fumes.") and the cheerful lines, "Welcome home, boss." and "There's coffee. Well, there's hot water." included, are
  gone. A member whose own mood is Breaking doesn't greet you, at home or following you; community morale alone never
  silences her. The "you came back" lines ("Welcome home, boss.", "Any luck out there?") come only in the first 5 minutes
  after you come home from at least 5 minutes away, or after you join the game. A member you meet away from home never
  says a line about home.
- **Talks open in the survivor's own words.** Your members open a talk with one of their own lines instead of "Hello
  friend, how can I help you?" ("Hey. What do you need?"; at low morale "Sorry, miles away. What did you need?"), after
  the low-morale opener above, which keeps its own chance. Wild survivors open about 3 talks in 4 warily ("Hold it there.
  What do you want?") and prospects in a friendly way ("I remember you. What's the word?"); the rest keep "Hello friend".
  Talk to the same survivor again within 2 minutes and the same line shows without being said again.
- **They remember you after a while.** A wild survivor, a prospect or a drifter band that trusts you greets you and
  opens a talk as someone who knows you ("Oh, it's you. Come on over.") only once you have been apart for 3 in-game
  hours or more. Come back to them sooner and they say nothing as you walk up, and a talk opens with a short "Something
  else?" or "Forget something?". Someone you have never talked to greets you as a stranger, and the lines about your
  offer ("You again. Still thinking about that offer?") come only after you have asked them to join. Each player has
  their own record of whom they have met. `ScMetAwayHours` (section 20) sets the time; 0 brings back the greetings of
  the previous version.
- **Goodbyes.** When you close a talk, the survivor says goodbye with a nod or a wave, in a line that fits who they are
  to you: your member ("See you around, boss.", or "Try to come back in one piece." when morale is low), someone
  following you ("Lead the way."), a stranger, a prospect or a guest ("Don't be a stranger."), or an enclave's people
  by their standing. At most one goodbye a minute from each survivor, and none when their last words in the talk were
  an answer. `TalkGoodbyes` (section 20) turns them off.
- **Strangers, visitors, enclaves and bands.** Wild survivors and prospects have more greetings. On a server with several
  communities, another community's member greets you as a visitor ("Didn't expect company. What brings you by?") instead
  of with a member's line. An enclave's people greet you by their standing: the guarded lines only while it is Neutral,
  the warm ones only once it is Friendly or Allied. A drifter band that trusts you greets you as friends. `GreetMoodLines`
  (section 20) turns all of this off and brings back the greetings and openers of the previous version.
- **SC greets all of its people itself** wherever it has a recording of their greeting (Voice Control greets the rest as
  before): a runner you meet on the road and one on the way to the base greet you with a member's line that fits away
  from home ("Quiet day. I'll take it.", never "Welcome home, boss."), and an outpost stand-in, a member out of sight on
  a posting or a run, or anyone hostile to you says nothing.
- **0-XNPCCore's lines:** where Voice Control would speak one of 0-XNPCCore's job lines or order replies ("I'm out of
  ammo.", "Right behind you."), SC plays its recording in the survivor's own voice. A line that names an item or a number
  ("Now I know how to make Forged Iron.") plays a recording without the name; the caption still shows it.
- **The order wheel:** a survivor no longer answers 0-XNPCCore's order wheel by saying the slot's name ("Close", "Jump
  down", "Loot here"). She gives that order's own reply in her voice ("I'll stay close."; the roles, emotes and dances
  too). "Come here" leaves her "On my way." alone, and "Whatever" on the Emotes page is
  done without a word. An order she does not carry out (your party is full, or you are not her leader) keeps the slot's
  name, as before.
- **One line at a time:** when an order makes two lines at once (Come here's "On my way." and then "Coming right
  back."), the second no longer cuts off the first. Anything else, a call for help when she goes down included, is always
  heard.
- **Refusals said aloud:** a resident refusing a field job, a member refusing to fight with her work kit, and "Come with
  me." when your party has no room are spoken too, not only shown, when she is within 30 m of you and
  awake, not down and not already speaking. A spoken "follow me" with no room in the party gets the same answer.
- **Raider taunts:** raiders call out when they spot you, hunt you (also when they go to where they heard gunfire), lose
  you (also when they give up looking where the shots came from), are hit, kill you, die, or fall back, and
  now and then mutter when nobody is about. They also call out when they swing wide to flank you or get into cover, when
  a big hit knocks them to a knee or flat (instead of the hit line), when they reload in a fight, when another raider near
  them dies (once that raider's last words are over), when the player they fight drops under 30% health (once a
  fight), and when the bag truce sends them away from where you died (one raider of the band says it). In the raiders' own
  voices (above). One raider at most every 15 seconds, so a band does not all shout at once. Only with a player within
  30 m: three quarters of the taunt's range, where the voice starts to fade out (`RaiderTauntRange`, 40, can only lower
  it). Settings: `RaiderTauntFlankChance` (0.6), `RaiderTauntCoverChance` (0.4), `RaiderTauntReloadChance` (0.5),
  `RaiderTauntHurtHealth` (0.3).

- **GRANITE's soldiers' voices:** GRANITE's soldiers speak in soldiers' voices of their own, a man's and a woman's for
  each race, never a resident's, a raider's or GRANITE's radio voice.
  A patrol's soldiers (section 10) greet you, answer what you ask and say goodbye in them, and call out their fights. The
  Overwatch soldier (section 10) gets the voice of
  their sex and race, and answers orders, greets you, opens a talk and says goodbye in soldiers' words ("Copy. On your
  six."). They report in when they arrive, thank you for a revive, say when their time is up and answer Head back. They
  say no aloud to what is not theirs to do: a spoken dismiss (they stay until the loan ends or you pick Head back), a
  spoken job order (loot, mine, repair and the like) and a look at their gear. They call out the fight: contact, a target
  down, reloading, taking cover, flanking, a hit, being knocked down (instead of the hit line), being badly wounded and
  you badly hurt (each once a fight), another of your followers going down near them or you dying, and the fight over;
  and now and then a quiet word while following you with nothing to fight. One soldier at most every 12 seconds, any
  two callouts 3 seconds apart, only with a player within 30 m (as the raiders' taunts). The stranded soldier (section
  10) answers orders and calls out the fight in his own voice too; while his rescue runs, his own lines say when he goes
  down, is revived and the fight is over. Only recorded lines play: a line not recorded yet is Voice Control's to say,
  as before. Settings: `SoldierCallouts` and its pacing (section 20); `sc voice callout <event>` tests one.
- **Runners on the radio** speak through a radio filter (section 8).

### Gestures

Members move with what they say, using 0-XNPCCore's own animations. They never gesture while they are busy (working,
training, asleep, in a fight, on a run, seated, crouched, in small talk or at the campfire) and never in place of an
animation they are already playing; a gesture meant for you comes once she has turned to you.

- **Coming home:** come home after at least 5 minutes away (the same time away as the "you came back" lines, but unlike
  those, joining the game does not count) and the member who greets you gestures by the mood her line came from: a wave
  when she is Steady, a wave or now and then a cheer when she is thriving (her mood and the community's morale both 75
  or more), a nod or a short acknowledgment when she is Uneasy, and a slow nod, a look away or a thoughtful head shake
  at Breaking. Then up to two more residents within 20 m who can see you wave too, one after the other, without a word;
  an Uneasy one nods, and one whose mood is Breaking does nothing. Each member gestures once per homecoming. With a
  torch in hand they only nod; a member on watch nods from her post.
- **Other greetings:** about half the time a greeting comes with a nod (an Uneasy or Breaking member: her own low-key
  gesture), at most once every 2 minutes per person. An enclave's people wave when the enclave is Friendly or Allied and
  nod when it is Neutral; a drifter band that trusts you waves.
- **In a talk:** her opening line comes with a gesture by her mood (a happy talk gesture or a wave when she is thriving,
  a look away when she is at Breaking), she nods when she agrees to follow you, go home or head out on a run, shakes
  her head when she refuses, and talks with her hands through a progress report. At most one gesture every 4 seconds,
  and none while Voice Control is saying something of its own on her. A talk reopened within 2 minutes (the same opening
  line, unvoiced) gets no opening gesture.
- **At home:** a resident who has stood still for 20 seconds with you within 40 m now and then (every 1 to 2 minutes)
  stretches, looks around, shifts her weight or does a short idle by her mood (an Uneasy one looks around nervously, one
  at Breaking looks bored or yawns), and yawns at night too. At most two at a time in a community. A resident's chatter
  line comes with a talk gesture (not a grumbling one).
- **After a base attack:** when the base is held (not when the last attackers were let go after a timeout), up to three
  residents within 30 m of you cheer or bump fists 3 seconds later; an Uneasy one gives a hard nod, one at Breaking
  does nothing.
- **No salute in a talk:** 0-XNPCCore took a talk for a hire and had a member salute you each time you started talking
  with her. She no longer does. A member you tell to follow you in a talk nods instead of saluting; hired companions and
  members who start following you outside a talk still salute.
- In multiplayer every player sees the gestures. A client's own talk gestures need a server on this version of SC.
  `MemberGestures` (section 20) turns them all off; the `Gesture...` settings beside it set each part.

### Voice Control during a talk

- While you talk to one of SC's survivors, Voice Control stays quiet on them, so it does not talk over SC's line. You can
  still speak to them through Voice Control during the talk.
- **Voice Control's chat knows the enclave:** talk to one of an enclave's people through Voice Control's chat and they know
  their group, its standing with you and its open request. They send you to the talk menu for any deal.

---

## 17. The community window

**How to open it:** the **Community tab** left of the player menu's tab bar, the **ESC menu** (Community), the land claim
radial (**Community**), a member's talk (*"Let's talk about the community."*), a watch post's **Assign guard**, or an
outpost's **Outpost** radial. With the tab bar showing, the gamepad bumpers page to it like any other tab.

The window has four tabs: **Members**, **Outposts**, **Facilities** and **Enclaves** (the enclaves you know, with your
standing with each as a bar). Across the header, right to left: the close button, **Open storage**, **Players** (the
community's players, Leave community and the owner's Disband community, section 21; in single player only you and
Disband community), your **Influence** and **GUIDE** (both below).

The lists with pages - the members, the outposts, the enclaves (on their tab, and on the page you see before you have
a community, with that page's Favors and Requests), the **Players** list and the guide's topics - turn one page for
each notch of the mouse wheel over them, as their arrows do, and stop at the first and the last page. The Facilities
list scrolls a row at a time instead (below).

Across the top is the stockpile, with **Deposit bundles** at its right end (section 5): each resource's count, and beside it what the next day's end will add or take,
**+N** in green, **-N** in red, **±0** when it adds and takes as much. It counts everything that happens every day: the
outposts' deliveries (an ordinary day's: units that piled up while the radio was down are a one-off and not
counted), upkeep, haulage and workshops, your allies' supplies, the garden, the wells and dew collectors,
what your people eat (with the cook and tonight's rationing) and drink, and the Meds the injured need. Runs, trades,
crafting, the activities and ammo (spent only by shooting and as watch shifts start) are not counted.

Under the food and the water, the days left count what comes in too: the stock lasts as many days as it covers what
is used beyond the outposts, allies, garden or wells (an ordinary day, without tonight's rationing). When what comes in
covers it all, the line reads "+N a day spare" or "Covered by what comes in".
The morale's Food line goes by the same days of food and shows them beside it, "Food (4 days left)". A Boost Yields night
doesn't count in them: the garden's doubled harvest is a one-off (the strip's +N above still counts it: that is tonight's).

**Your Influence** is in the header, left of the Players button: the star in a ring and your balance. Press it and the
morale panel shows the Influence view (section 5): your last changes, the prices, how to earn it and tomorrow's stipend.
Press it again, or Players, to go back to morale.

**GUIDE**, right of the community name, opens the **Community Guide** over the window: its topics on the left, from
getting started to the settings, and the picked topic's text on the right, which scrolls with the mouse wheel or its
scroll bar. It is there before you have a community too. Press it again (it reads CLOSE GUIDE then), Players or your
Influence to go back.

A topic with an arrow (Your base's facilities) holds sub-tabs: press it and they open as indented rows right under it,
with the first one shown; press it again and they close. One topic is open at a time. The row shown is lit, and its
topic stays marked while one of its sub-tabs is shown. The list holds 16 rows a page, counting the open sub-tabs, and a
topic is never split from its sub-tabs across two pages; "Showing N of M" counts the topics.

**Move HUD panels**, at the bottom of the window, closes it and lets you drag the Home Status panel and the facility checklist
where you want them on the screen (section 9). The area editor's
keys panel (section 4) moves there too. It is hidden with MothUI's layout, whose Edit HUD moves them.

### Members

- **Left:** one row per member with their status, mood, skills and specialty. Injured rows are red. A **filter** (All
  members, At base, Following, On a run, Injured, At outposts) and a **search** box narrow the list.
- **Pages:** the arrows under the list turn its pages, and so does the mouse wheel over the list: a page a notch.
- **The selected member:** their health, mood, skills, specialty, traits and status (at home, following, on a run, on
  watch, holding an outpost, on the road to or from an outpost with the hours left, missing, on the way, down). A downed member's row shows "Down - 42 s", the seconds left to
  revive her; selected, also which medic is coming or that nobody can. After a revive the row adds "Fragile N min" until
  a second down would no longer be a real death.
- **Orders:**
  - **Follow me / Go home** for a member at home or following.
  - **Recall home** for a runner (needs their radio, or you with them), a member posted at an outpost (they walk home),
    or one on the way to an outpost (they turn back; no radio needed).
  - **Call back** for a missing member.
  - **Ask to leave** (press twice).
  - **Send on supply run**, then pick Food, Water, Medical, Ammo, Materials or Fuel.
  - **Work and roles:** toggle the **Cook, Smith, Chemist** and **Crafter** roles, and **Call to work / End work** (section 7).
  - **Everyone to the safe area** and **All clear** under the list, with how many are there, and **To the safe area /
    All clear** for the selected member (section 4, The roam area and the safe area).
- **Community morale:** the number and what is helping and hurting it, part by part, the beds count, the stockpile and
  the recent days.
- **Open storage** opens linked storage.

### Outposts

Your outposts with their status, what each sends home, distance and what is waiting there; the network summary (slots,
radio, deliveries, costs, and the vehicles lent to supply runs with whose run each one is on (section 8)); perks in force; and the buttons **Track on map**, **Assign** (post a member: they walk
there), **Upgrade**, **Mode** and **Disband**. The garrison lists the staff and anyone on the way, each with an **x** to
recall them.

### Facilities

The base's facilities on the left, the one you pick on the right with what it does and its buttons. A facility's buttons
are where its activities live. The mouse wheel over the list scrolls it a row at a time; the arrows turn a page.

- **Defense:** the defense rating against the next horde, the noise, the dead's attention and how fast it grows, and the
  last attack's result (with any salvage). **Lights out / Lights on** (section 9).
- **Roam area** and **Safe area:** each one's size (or Whole zone, Not set) and what it does; the Safe area row also says
  how many are there. **Edit area** sets them (section 4, The roam area and the safe area).
- **Beds:** beds against members, the morale they give, and which beds count.
- **Water:** what the wells and dew collectors make against what your people drink.
- **Farm plots:** the crops you grow in the base by kind: the food crops and the food they give a day, the medicinal
  crops and the medical they give (or that they need a medic at home), the other crops, and how many crops a unit
  takes. Its notes name the gardener and the medic who lower that, and how many more crops make the next unit.
  **Boost yields** doubles the harvest at the end of the day for Bags of Fertilizer (section 4, Boost Yields and the
  Compost Bin); its notes start with "Boosted today: tomorrow's harvest x2" while a boost waits, and end with the rule.
- **Workshop:** workbenches, forges, chemistry stations and cement mixers. **Call to work** shows your residents: pick
  one, and they come to you for a work shift (pick someone already on one to end it).
- **Kitchen:** its level and how much faster it cooks, its working stoves (and the ones too far away or without power), your
  best cook's speed, the campfires in the base, and the state of the feast and rationing with what each costs and gives;
  **Upgrade**, **Prepare a feast** and **Enact rationing**. Its notes say what the level you bought still needs, and what the
  next level costs, needs and gives (section 4, The kitchen).
- **Latrines:** how many (porta potties and the pit), how many the community needs, their morale, when they need cleaning
  and who cleans them now; **Clean the latrines** (pick a resident to clean them, or the one cleaning to stop her) and
  **Dig a pit latrine** (section 4, Latrines).
- **Lounge:** its level, the pieces in it (and the ones too far away), its morale and the round of drinks; **Upgrade** and
  **Pour a round**. Its notes say what the level you bought still needs, and what the next level costs, needs and gives
  (section 4, The lounge). Upgrade works before the room is ready, and the seats the level adds go to the one who pressed it.
- **Recreation:** its morale and the state of game night, the pool tournament and card night (on with the minutes left,
  held today, ready or not), with what each needs and the consoles, pool tables and boxes of games the base has; **Game night**,
  **Pool tournament** and **Card night** (section 4, Recreation).
- **Infirmary:** its level and how many it treats for free each morning, its beds (and the ones too far away), the free care
  with your medic's extra, and the sick, injured and drying out; **Upgrade**, **Treat everyone** and **Dry out** (pick a
  member; pick one drying out to stop). Its notes say what each level is made of, what the level you bought still needs and
  what the next one costs (section 4, The infirmary).
- **Gym:** its level and XP a day (Fighting and Cardio), its equipment (and the pieces too far away), your best trainer at home and Sparring
  day; **Upgrade**, **Sparring day** and **Assign** (pick a resident, then what she trains; pick one training to stop her).
  Its notes say who trains there now, what the level you bought still needs, and what the next level costs, needs and
  gives (section 4, The gym and Training on assignment).
- **Range:** its level and lanes, its targets with a lane (and the ones without one or too far away), the Shooting XP a day
  and your best instructor at home; **Upgrade**, **Target practice** and **Assign** (pick a resident with a firearm, a bow or a
  crossbow; pick one training to stop her). Its notes say what a lane needs, what the next level costs, needs and gives, how target practice
  works, the bouts fired today and who shoots there now (section 4, The range, Target practice and Training on assignment).
- **Edit area** (a small button above the buttons of the Kitchen, Lounge, Infirmary, Gym and Range) sets which blocks count as
  that facility; with an area set, the notes give its size and the pieces outside it (section 4, A facility's area).
  It closes this window: you set the area with the numpad while
  you walk around, and Keypad 5 (or Edit area again) opens the editor window.
- **Radio:** whether the land claim has power, how many outposts have power of their own (not shown to joined players), and
  when the next air drop can be called.
- **Watch posts:** each post and its guard, who is resting, and **Assign guard** for the first empty post.
- **Guard Tower:** towers built and whether there is room for one more.
- **Each well and dew collector:** its level, water a day and the next level's cost, and **Upgrade** (while you are at
  the base).

Each button shows its price in Influence, "Pour a round (30)", and one you can't afford is dim (section 4, Costs and
upkeep); one that picks a resident still opens the list, to stop someone for free. A room's level line adds its upkeep
("2 of 3, upkeep 1 Materials a day"), the Water row and each well's row have an Upkeep line, and a facility stopped for
want of upkeep says **Stopped** in red, with **Repair** in Upgrade's place (**Repair all** for the wells and dew
collectors).

The Gym's and the Range's text starts with their bonuses (section 4, The gym and The range): bright green while they
apply, dim while they don't yet (no gym, or below the level a bonus needs), and gray and marked "off while stopped" while
the facility is stopped. A bonus set to 0 is not listed.

Everything is shown from what was counted when you were last home, so the tab reads the same from anywhere.

---

## 18. Blocks and items SC adds

| Name | What it is | How to get it |
|---|---|---|
| **Packing Station** | Packing bench with a lockable box: packs goods into bundles and deposits them | Backpack: 30 wood, 5 forged iron, 2 duct tape |
| **Old Radio Station** | A decoration from earlier versions: the radio is the land claim's now (section 10) | Can't be made any more; a wrench gives its parts back |
| **Ham Radio** (the game's own) | Now picked up from buildings (not in a trader's compound or another player's land claim), as a decoration | Found in buildings |
| **Handheld Radio** | Opens the radio window from anywhere (with home power); lets runners talk to you | Workbench: 3 electrical parts, 2 mechanical parts, 5 polymer scrap, 2 duct tape; rare electrical loot; traders now and then; rare raider drop |
| **Watch Post** (any shape) | A post for a guard on watch | Backpack: 10 wood, 4 nails |
| **Powered TVs** | The game's TVs that need power (11 models: pick one with Shape); a TV that is powered and switched on counts toward the lounge | Workbench: 8 polymer scrap, 12 electrical parts, 1 glass |
| **Porta Potties** | The game's porta potty in any color (pick one with Shape); counts as a latrine | Workbench: 20 polymer scrap, 2 metal pipes, 1 mechanical part |
| **Working Stove** (8 models: 3 gas ranges, 2 electric stoves, 3 wall ovens; pick one as you place it) | A cooking station with the campfire's recipes and tools: a gas stove burns gas cans, an electric one needs a powered Appliance Plug; working stoves make the kitchen | Workbench: 10 forged iron, 4 mechanical parts, 4 electrical parts, 2 metal pipes; or repair a stove you find (hold E: 5 forged iron, 2 mechanical parts, 2 electrical parts, 1 metal pipe) |
| **Appliance Plug** | Wired to power (10), it powers every electric stove, wall oven and fridge it touches; a fuse box stands in for its model | Backpack: 2 electrical parts, 4 scrap iron |
| **Video Game Console** | A games console with its gamepad; beside a lit TV in the lounge it hosts game night (section 4, Recreation) | Workbench: 6 electrical parts, 6 polymer scrap, 1 forged iron |
| **Pool Table** (the game's own) | Now craftable; one in the lounge's room hosts the pool tournament | Workbench: 40 wood, 10 cloth, 4 forged iron, 10 nails |
| **Cards and Board Games** | A box of cards and games; one in any container in the base makes card night possible | Backpack: 8 paper, 2 wood, 2 cloth |
| **Infirmary Furniture** (a hospital bed, a gurney, a medical cabinet, closed or open, or an IV stand; pick one as you place it) | The game's hospital furniture; a medical cabinet with beds near it makes the infirmary | Workbench: 40 cloth, 10 springs, 8 metal pipes, 10 polymer scrap, 1 first aid kit |
| **X-ray Viewer** | The game's X-ray light box, wired to power (5); lit (powered and switched on) it gives the infirmary its level 3 | Workbench: 4 forged iron, 6 electrical parts, 1 headlight, 1 glass block, 4 polymer scrap |
| **Gym Equipment** (a weight bar, a bench press, a treadmill or a punching bag; pick one as you place it) | The game's gym equipment and the mod's punching bag; it counts toward the gym | Workbench: 8 forged iron, 4 metal pipes, 4 springs |
| **Range Targets** (a shooting range target or one of two target posters; pick one as you place it) | The game's targets, placed facing you; one with a clear lane counts toward the range | Backpack: 8 wood, 4 paper |
| **Compost Bin** | A crafting station, a green rolling bin made into a composter (its own model, two blocks tall); it makes Bags of Fertilizer; take it back when empty, in your land claim | Workbench: 20 polymer scrap, 2 forged iron |
| **Bag of Fertilizer** | What Boost Yields takes (section 4, Boost Yields and the Compost Bin); 10 to a stack | Compost Bin: 2 rotting flesh, 4 plant fibers (5 minutes); farm trucks, produce baskets, pig troughs, now and then the trash |
| **Guard Tower** | Kit that puts up a watch tower with a Watch Post | Backpack: 782 wood, 4 nails |
| **Land Claim Block** (the game's own, new look) | Your land claim, now a command desk with a locker, a radio and a map board (3 x 2 x 1); with power it starts your community and is its radio (sections 2 and 10) | As in the game |
| **Outpost Claim Block** | A land claim that becomes an outpost when placed in a cleared building away from home; it looks like the land claim block | Backpack: 5 small stones, 5 cloth, 5 scrap iron |
| **Small / Medium / Large bundles** (food, water, medical, ammo, materials, fuel, luxury) | 3 / 5 / 7 stockpile units by default, luxuries 2 / 3 / 4 (`BundleUnits*`, section 20); open one for an assortment of goods | Packing station, loot, air drops, trader quest rewards, allied supply drops |
| **Allied Supply Crate** | Supply drop from an allied enclave | Radio: an ally's Supply drop |
| **Remains** | A missing survivor's body (Search the body) | Placed by an enclave's missing-survivor request |
| **Crashed Helicopter** | A GRANITE scout helicopter after a hard landing (its own model): search it once, take it apart with a wrench | Lies at the crash site of a downed pilot's contract (section 10); developer blocks in the creative menu |
| **Watch Post (old cube)** | The older cube post; still works where it stands, no longer crafted | Older saves only |

---

## 19. Included: Upgradable Land Claim Block

The zip has a second mod folder, **LandClaimUpgrade** (version 1.6.2), made to pair with Survivor Community: your
community lives inside your land claim, and this lets the claim grow to take in the buildings around it. With it
installed, SC's home zone is the whole grown claim.

- **Claim Menu:** hold **E** on your own land claim block and pick **Claim Menu**. It lists the POIs next to your claim
  (within about 40 blocks of its edge) with their state: Ready, Not secured, Quest active, Need materials, Blocked or Out
  of range.
- **Claiming a POI:** clear a POI of its sleepers, then **Claim this POI**. It takes the POI's footprint and the street
  between it and your land. The price scales with its size: 25 forged iron and 50 concrete mix, plus 10 forged steel and
  100 concrete mix per 1000 blocks of footprint. A claim can reach up to 200 blocks from its block.
- **Start secure quest** adds an optional journal quest that marks what is left inside. It never resets the POI.
- **Expand into open ground** grows the claim 1.5x when no POI is in reach (up to level 5; each step costs more forged
  iron or steel and concrete mix).
- **Placing a claim inside a POI:** you cannot place one inside a POI until that POI is cleared; the placement preview
  turns red as you aim into one. Placed in a cleared POI, the claim covers the whole POI from the start.
- **Locked doors inside your claim become yours** when you try them. Cleared POIs get a **green check mark** on the map.
- You get a "Your Land Claim" buff while standing inside your own claim.
- Settings are in `Mods\LandClaimUpgrade\Config\blocks.xml`.

**In multiplayer** (a dedicated server or a hosted game) it works for every player: the zones and their protection
across the whole claim, the Claim Menu, the green check marks, the secure quests and the red placement preview, with its
texts in each player's own language. The server checks every land claim block another player places against the claim
spacing rules and takes one placed where they forbid it back into that player's bag, saying why (its setting
`RevertIllegalPlacement`, default true). **Every player needs the server's LandClaimUpgrade version** (it has its own
network protocol): a player without it, or with an older version, cannot join, and one with a newer version is kicked,
or only warned when the server's `KickProtocolMismatch` is false.

In single player it is optional: delete the `LandClaimUpgrade` folder before you start the game if you do not want it.
Taken out of a save later, its claims shrink back to the usual 41x41. In multiplayer keep it on the server and in every
player's game.

---

## 20. Settings

SC's settings are in **`Mods\SurvivorCommunity\Config\blocks.xml`**, in the block named `ConfigSurvivorCommunity`. Each
setting is a line like `<property name="MaxFollowers" value="2" />`, with a comment above it explaining it. Edit the value,
save the file, and **restart the game** for the change to take effect.

These are the ones you are most likely to change. The file has many more.

### Community

| Setting | Default | What it does |
|---|---|---|
| `MaxMembers` | 12 | Most members the community can hold |
| `MaxFollowers` | 2 | Most members following you at once |
| `SharePartyCap` | true | "Come with me." also respects 0-XNPCCore's party cap (8, paid companions included); false: only `MaxFollowers` |
| `VisitMoraleT1` / `VisitMoraleSkilled` | 50 / 80 | The morale an ordinary (tier 1) survivor and a skilled (tier 2 or 3) survivor need to say yes after seeing your home (section 3) |
| `DesperateChance` | 70% / 15% / 10% | The chance a survivor is desperate and says yes at any morale, for tiers 1, 2 and 3 (rolled once, when you first ask; written `1:0.70` and so on, the tiers split by a vertical bar) |
| `VisitLookSeconds` | 20 | Seconds a survivor spends inside your land claim, with you there, before they have seen your home |
| `VisitTour` | true | A survivor you bring home yourself tours your base (four places, about two minutes) before they have seen your home (section 3); false: they look around beside you for `VisitLookSeconds` |
| `VisitRefusedDays` | 2 | Game days a survivor who said no stays at your home before leaving for good |
| `MaxGuests` | 3 | Most survivors visiting or waiting at your home at once (0: no cap) |
| `EscortLeashMeters` / `EscortLeashSeconds` | 150 / 60 | A survivor coming with you stops and waits where they stand when farther than this from you for this many seconds |
| `FavorKindWeights` | clear 35, supplies 25, keepsake 20, raiders 10, partner 5, debt 5 / clear 30, skill 25, keepsake 15, raiders 15, partner 10, debt 5 (tiers 2 and 3) | How likely each kind of favor is, for tiers 1, 2 and 3 (section 3). Written `1:clear=35,supplies=25,...` with the tiers split by a vertical bar |
| `FavorPoiTiers` | 1-2 / 3-4 / 4-5 | The building tiers a tier 1, 2 and 3 survivor sends you to clear |
| `PoiFavorMaxRange` | 1000 | How far from your home a favor's building may be, in meters (the search starts at `PoiFavourRange`, 300, then twice that) |
| `EscortBondBonus` | 4 | Bond a survivor joins with after you cleared their building, or destroyed their raider crew, together |
| `RaiderTroubleSize` | 3 / 4 / 5 | How many raiders a tier 1, 2 and 3 survivor's raider crew has (written `1:3`, `2:4` and `3:5` with the tiers split by a vertical bar; 1 to 8 each) |
| `SkillFavors` | (a list per specialty) | The items a skilled survivor may ask for, by specialty: vanilla item names with a count. A specialty left out asks for supplies |
| `DebtEnclaveRange` | 3000 | How far from your home, in meters, the enclave a survivor owes a debt to may be |
| `KeepsakeItems` | the thirteen keepsakes | The items a keepsake may be, item names split by commas |
| `PostRadius` | 8 | Residents' posts are within this many blocks of the land claim block |
| `ResidentRoamZone` | true | Residents walk about the whole base by day (false: they stay near their post) |
| `ResidentMapArrows` | Both | Your residents show as a pale-blue arrow with their name while near enough to be loaded: `Both` on your map and on your compass within 150 m, `Map` on your map only, `Off` none. In multiplayer the server's value applies to every player |
| `StraightWalks` | true | With 0-XNPCCore 3.4.07: residents, enclave people and runners walk straight across open ground (their roam, the walk to the campfire, the walk back to their post, a run's legs); false: every walk takes a planned route. Fights always take routes |
| `HomeKeepLoaded` / `HomeKeepLoadedRange` | true / 250 | Keep the home zone loaded while you are within this many meters |
| `NpcKeepLoaded` / `NpcKeepLoadedMargin` / `NpcKeepLoadedMax` | true / 2 / 8 | Keep the ground around a survivor near the edge of your view distance loaded, so walking along that edge does not rebuild them over and over (a short hitch each time). They are let go once you are more than the margin in chunks (16 m each) farther away, and at most this many areas are kept at once, those already kept first. In multiplayer the margin also keeps a survivor in a player's game that much past the game's 80 m (0: no extra distance) |
| `AutoHomeFirstClaim` | false | true: your first land claim becomes the home by itself, as before, once it has power (false: you start a community from a claim's radial) |
| `StartNeedsPower` | true | A community starts only at a land claim with power (section 2). false: any land claim of yours will do. Moving the home needs no power either way |
| `CommunityFriendlyFire` | false | true lets your shots hurt your own members |
| `FriendlyWarnings` / `FriendlyWarningsCombat` | 1 / 5 | How many warnings friendly people give you before the next hit turns them on you, out of combat and in a fight (0-100 each; section 3, Warnings). In a fight it is never fewer than out of combat; 0 and 0: the first hit turns them |
| `FriendlyWarnReset` | 120 | Seconds without a hit on them after which the warnings start over (10-3600) |
| `FriendlyWarnGap` | 2 | Hits within this many seconds of a warning are still the same attack (0-30) |
| `FriendlyWarnDamageCut` | 0.99 | The share taken off your damage to them until the warnings are used up, and off your turrets' and traps' damage to them always (0-1): 0.99 leaves 1%. Whatever it is, those hits never kill them or knock them down |
| `FallingTreesHurtSurvivors` | false | true lets a falling tree hurt friendly survivors (members, stand-ins, recruits, enclave people who aren't hostile, hired companions) as in the vanilla game |
| `MemberTrapImmunity` | true | No trap hurts members, stand-ins or a rescued pilot (section 3) |
| `DefendBaseRadius` | 22 | Residents attack enemies inside the base within this many meters of their post (0: only what they see); beyond it a resident leaves an enemy alone unless it comes at her |
| `MembersOpenOwnerLockedDoors` | true | Members open your locked doors |
| `MembersOpenHatches` | true | Members open hatches and drawbridges |
| `SleepAtNight` | true | Residents at home, and friendly enclave people, sleep in beds at night through 0-XNPCCore's routine (section 4); false: SC's own night routine |
| `SleepAfterDuskHours` / `SleepZoneHeight` | 1 / 15 | Hours after dusk before bedtime (SC waits for the later of this and 0-XNPCCore's own setting, which it reads); how far above and below the land claim block beds count (meters) |
| `ResidentSmallTalk` | true | Residents (and enclave people in their building) talk with each other now and then (section 4); false: never |
| `SmallTalkGapSeconds` / `SmallTalkPairMinutes` | 90 / 10 | Seconds between two conversations anywhere (a quarter either way), and minutes before the same two people talk again |
| `SmallTalkRange` / `SmallTalkHearMin` / `SmallTalkHearMax` | 4 / 10 / 32 | Two people talk within this many meters of each other, only while you are farther from them than the second and within the third |
| `SmallTalkMeetChance` / `SmallTalkMeetRange` | 0.3 / 25 | The chance (every 20 seconds) that a resident on her walk heads over to a neighbor within this many meters to talk |
| `SmallTalkTtsFallback` | false | true: a survivor whose voice has none of the lines recorded says one of Voice Control's own small-talk lines with its text-to-speech |
| `SmallTalkEnclaves` | true | Enclave people talk and gather in their own building too |
| `CampfireGathering` | true | In the evening and during a round of drinks, free residents gather around a campfire inside the base |
| `CampfireMinSeconds` / `CampfireMaxSeconds` | 30 / 60 | How long each one stays at the fire |
| `CampfireMaxPeople` / `CampfireTalkGapSeconds` | 8 / 20 | Most people at one fire at a time, and seconds between two conversations there |
| `CampfireBlocks` / `CampfireLit` | campfire / true | The blocks that count as a campfire (names, or a prefix ending in `*`); the fire shows lit while they sit at it (no fuel used) |
| `StreamerNames` | false | Give your viewers' names from a text file to the new survivors SC makes (section 3) |
| `StreamerNamesFile` | StreamerNames.txt | The names file, in `%APPDATA%\7DaysToDie\SurvivorCommunity\` (or a full path) |
| `StreamerNamesFor` | survivors | Who gets the names: `survivors`, `raiders` or `all` |
| `MessagesInChat` | true | SC's messages (news, replies, refusals, radio captions) show as pale yellow lines in the chat window, with their sound, and also as the tooltip while a menu is open (section 16); false: as the tooltip above the toolbelt, as before. In multiplayer the host's setting is everyone's |
| `DebugLogging` | false | More detail in the log for bug reports |
| `CommunityMode` | Shared | Multiplayer: how players get communities, Shared, PerPlayer or PerParty (section 21) |
| `MaxCommunities` | 0 | PerPlayer and PerParty: the most communities players may start (0: no limit) |
| `SharedOwnerOnly` | false | Shared mode: true lets only the owner and admins dismiss members, disband outposts, move the home, order rationing and call GRANITE's drone strike |
| `Influence` / `InfluenceStart` / `InfluenceShared` | true / 50 / false | Influence, the community's opinion of each player: a currency you earn and spend (section 5). Each player starts with 50, once per world: the first community they are ever in gives it. `InfluenceShared` true gives each community one shared balance instead. `Influence` false: nothing is earned or charged (balances are kept) |
| `InfluenceDeposit` / `InfluenceDepositValuable` | 2 / 4 | Influence earned per unit you deposit at a packing station or an outpost's claim box (a small bundle is 3 units, a medium 5, a large 7 by default, luxuries 2, 3 and 4); the second for Meds, Ammo and Luxury. Always less than taking that unit costs: a higher value is lowered (the log says so), so taking and depositing again always loses |
| `InfluenceRequestPercent` | 100 | A finished enclave request pays this percent of its standing gain to the player who accepted it; a siege also pays each player at the fight |
| `InfluenceFavor` / `InfluenceRescue` | 15 / 20 | Influence for a survivor's favor done (to the player who finished it) and a runner's distress call answered (to each community player at the call) |
| `InfluenceOutpostHeld` / `InfluenceBaseHeld` / `InfluenceOutpostRetaken` | 20 / 20 / 10 | Influence for an outpost held against an attack (each player at the fight), the home held (each player near it), a contested outpost cleared again (the player nearest it) |
| `InfluenceStipend` / `InfluenceStipendHigh` / `InfluenceStipendMorale` | 5 / 10 / 60 | Influence each day, to each player of the community seen online that day: the first at this morale or more, the second at `HighMoraleThreshold` (75) or more. None below it, or with no members |
| `InfluenceThreat` | 25 | Threatening an enclave costs the threatener this much Influence (never below 0) |
| `InfluenceLeadership` | 0.005 | With a leadership-skill mod that publishes your Leadership level, every Influence earn is multiplied by 1 + this times your own level (x1.05 at level 10, x1.5 at level 100). Without one, nothing changes. 0 = no bonus |
| `InfluenceDailyCap` | 0 | The most Influence one player can earn in a game day; anything past it is not earned. 0 = no cap. The server trusts what each player's game reports (a deposit's bundles, a favor's quest), so on a public dedicated server set a cap, such as 150 |
| `InfluenceTake` / `InfluenceTakeValuable` / `InfluenceTakeLuxury` | 10 / 15 / 20 | Influence for taking one unit from the stockpile: food, water, materials and fuel; medical and ammo; luxuries. A Take hands out one small bundle and costs this for each of its units (3 by default, 2 for luxuries). 0 = free |
| `InfluenceRadio` | true | The radio's air drop, scouting and an ally's fighter or supply drop cost Influence (the next four), and so do GRANITE's supply, weapon and vehicle drops (`MilitaryCostSupplies*`, `MilitaryCostWeapons`, `MilitaryCostVehicles`). false: all free |
| `InfluenceRadioDrop` / `InfluenceRadioScout` / `InfluenceRadioFighter` / `InfluenceRadioAllyDrop` | 100 / 25 / 50 / 50 | What each radio call costs the player who makes it, charged only when it goes through: scouting only when it marks a site, an ally's call when the ally answers (given back if it falls through before it arrives). 0 = that one free |
| `InfluenceGearFactor` | 2 | A member's own gear: a change that leaves a weapon or armor slot below what they joined with costs this many times the drop in gear score (section 5). 0 = free |
| `InfluenceKills` | the table in section 5 | What killing a special zombie pays: `class:amount` entries separated by commas, each class an entity class name as the game writes it (`zombieScreamer:8,zombieChuck:15,...`). A class's variants and the classes that extend it pay the same; the nearest class listed decides, so a type listed on its own keeps its own amount, and `0` stops it (that class and its children pay nothing). `name*:5` matches every class whose name starts with `name`. A class not listed pays nothing, and an empty value turns kill Influence off. `sc influence kills` lists what each entry pays for in your game |
| `InfluenceKillsByFollowers` | true | A kill by a member who is following you pays you. false: only your own kills pay |
| `InfluenceKillsLastHitSeconds` | 10 | A listed zombie that blows itself up (a Cop, a Demolition zombie) pays the last player who hurt it within this many seconds. A Cop explodes about 6.5 seconds after the hit that primes it (a Demolition zombie about 2.6), so a value under 7 stops a Cop's paying (the log warns). 0 = it pays nobody |

### Needs and morale

| Setting | Default | What it does |
|---|---|---|
| `MemberFoodPerDay` | 1 | Food units each member eats a day (a whole number) |
| `MemberWaterPerDay` | 1 | Water units each member drinks a day (a whole number) |
| `CookStarsPerFood` / `CropsPerFood` | 2 / 5 | The cook saves 1 food a day per this many stars (rounded up); the garden makes 1 food per this many crops |
| `GardenerCropsPerFood` | 4:4,7:3 | `level:crops` pairs: from that level, the best gardener at home lowers the crops one food takes to that many (empty: no gardener bonus) |
| `CropsPerMeds` | 5 | Medicinal crops give 1 medical a day per this many, only while a survivor with the Medicine specialty is at home (0: they give nothing) |
| `MedicCropsPerMeds` | 4:4,7:3 | `level:crops` pairs, as `GardenerCropsPerFood`, for the best medic at home |
| `MedicinalCrops` | Aloe,Goldenrod,Chrysanthemum | Crop families that give medical instead of food. A crop's family is its block name after `planted`, without the stage (`plantedAloe3HarvestPlayer` is `Aloe`); add another mod's crops here |
| `OtherCrops` | Cotton,Hop,Snowberry | Crop families that give nothing yet. Every crop in neither list is food |
| `BoostYieldsInfluence` / `BoostYieldsFertilizer` | 35 / 5 | Boost Yields on the Farm plots row: its Influence price (0 to 1000, 0: free; not part of `FacilityActionInfluence`), and the items it takes from the presser's bag and toolbelt (0 to 99, 0: none) |
| `BoostYieldsMult` | 2 | What Boost Yields multiplies the harvest at the end of that day by, food and medical, after the crops left over are dropped (a whole number up to 10; 1 or less: no button) |
| `FertilizerItem` | scFertilizer | The item Boost Yields takes (the Bag of Fertilizer); another mod's item can stand in, by its name. A Localization row `<name>Plural` names several of it, else its own name does |
| `PointsPerBundleFood` (and `...Water`, `...Meds`, `...Ammo`, `...Materials`, `...Fuel`, `...Luxury`) | 400 (200, 300, 2000, 1000, 60, 300) | Trade value that makes one unit (each piece counts the game's price divided by its bundle size: one wood is 0.5) |
| `BundleUnitsFood` (and `...Meds`, `...Ammo`, `...Materials`, `...Fuel`, `...Water`, `...Luxury`) | 3,5,7 (`...Luxury` 2,3,4) | The units a Small, Medium and Large bundle of that resource hold: whole numbers, Small 1 or more, each size bigger than the one before, Large at most 100 (anything else: a warning in the log and that resource's default). Units too few for a Small bundle stay in the box when packing and in the stockpile (a Take then says how many there are); an outpost's stash sends them home to the stockpile |
| `LuxuryItems` | beer, Grandpa's drinks | Items that pack as luxuries |
| `BundleOpen` | true | Bundles can be opened into goods (false: they cannot, as before) |
| `BundleOpenShareFood`, `...Meds`, `...Ammo`, `...Materials` / `...Water` / `...Fuel` / `...Luxury` | 0.10 / 0.25 / 0.40 / 0.50 | What an opened bundle of each kind is worth, as a part of what packing it took (at most 0.85) |
| `BundleOpenMinItems` | 3 | An opened bundle holds at least this many items (fewer where opening would pay) |
| `BundleOpenFood` (and `...Water`, `...Meds`, `...Ammo`, `...Materials`, `...Fuel`, `...Luxury`) | everyday supplies | What each kind opens into: `item:weight` lists, only items that pack into that resource (empty: those bundles cannot be opened) |
| `DeathPenalty` / `DeathDecayPerDay` | 15 / 5 | Morale lost per death, and how fast it fades |
| `RefuseOrdersBelowMood` | 0 | Members refuse orders below this mood (0: never) |
| `LowMoraleThreshold` / `LowMoraleDays` | 25 / 2 | Below this morale for this many days, someone threatens to leave |
| `HighMoraleThreshold` | 75 | Above this morale, faster XP and bigger runs |
| `ShootingXpMult` | 3 | Shooting needs this many times the XP of the other skills for each star (1: the same) |
| `MemberBond` | true | Members' Bond (section 4) adds to their mood; false: no Bond |
| `BondCap` / `BondDecayPerDay` | 15 / 1 | Bond's limit either way, and how much it fades a day |
| `BondGiftPerPoint` / `BondRevive` / `BondBloodMoon` / `BondDowned` / `BondKillOnHer` | 1 / 3 / 4 / -2 / 1 | Bond per gift point and per event |
| `BondKillPerDay` | 3 | At most this many kills on a member give her Bond in a day (0: kills give none) |
| `BondLoyalAt` | 8 | The Progress page says "Trust: loyal" from this Bond ("wary" from minus this) |
| `DrinksLuxury` / `DrinksFood` / `DrinksMorale` / `DrinksMinutes` | 4 / 1 / 15 / 15 | The round of drinks |
| `MoraleExtraMax` | 25 | The most morale other mods may add to a community (section 4, For mod authors: adding morale from your mod), on top of the round of drinks; 0 turns it off (0 to 100) |
| `FeastFood` / `FeastMorale` / `FeastMoralePerLevel` / `FeastStamina` / `FeastStaminaPerLevel` / `FeastMinutes` | 3 / 10 / 1 / 10 / 2 / 60 | The feast: its food cost, morale and max stamina at a level-1 cook, what each level above adds, and how long it lasts |
| `RationShare` / `RationMorale` / `RationStamina` / `RationMinutes` | 0.5 / 15 / 15 / 60 | Rationing: the share of the day's food eaten (rounded up), and its morale and max stamina penalty and how long that lasts |
| `FacilityLevelCost` | 6,12 | Materials for levels 2 and 3 of the lounge, the kitchen, the infirmary, the gym and the range |
| `FacilitySpan` | 2 | A lounge's room, a kitchen, an infirmary, a gym and a range reach this many blocks up or down |
| `FacilityMoraleCap` | 20 | Facilities, the lounge and the latrines give at most this much morale together (0: no cap) |
| `FacilityHud` | true | Standing in the lounge's room, the kitchen, the infirmary, the gym or the range shows its checklist panel at the right of the screen (false: never) |
| `FacilityAreaMaxSide` / `FacilityAreaMaxHeight` | 32 / 12 | An area set with Edit area is at most this many blocks across each way, and this many tall (section 4, A facility's area) |
| `FacilityActionInfluence` | Default:40, Upgrade:50, Feast:50, DigPit:40, DryOut:40, TreatEveryone:40, Assign:35, Guard:35, Sparring:35, TargetPractice:35, the rest 30 | What each Facilities tab button costs the player who presses it, in Influence: a default (`Default:N`, or a bare number) and `Action:price` pairs, 0 to 1000, 0 free. The actions: `Upgrade`, `DigPit`, `Lights`, `CallToWork`, `Ration`, `Clean`, `DryOut`, `Assign`, `Guard`, `Drinks`, `GameNight`, `Pool`, `CardNight`, `Sparring`, `TargetPractice`, `TreatEveryone`, `Feast`; one not named costs the default. A pick costs the price for each resident it starts (stopping one is free); `CallToWork` is also the Members tab's Call to work and `Guard` a Watch Post's Assign guard; Repair is always free; `Influence` false: all free (section 4, Costs and upkeep) |
| `FacilityUpkeep` / `WaterUpkeep` | 0,1,1 / 0,1,1,1,1 | Materials a day from the stockpile for each of the five rooms by the level its pieces give, powered or not, up to the level bought (1 to 3), and for each well and dew collector by its level (1 to 5); the last number counts for any level above, 0 none. Unpaid, it stops until repaired |
| `FacilityRepairCost` | 2 | Materials to repair one stopped room, well or dew collector (0: free); never Influence |
| `LoungeBlocks` / `LoungeBlocksExclude` | couches, chairs, stools, benches, pews / broken chairs, pew piles | The lounge's seats: block name beginnings, minus the excluded ones; add another mod's seats here |
| `LoungeTvBlocks` | scTv | The powered TVs: they count only while powered and switched on |
| `LoungeRadius` / `LoungeLevelPieces` / `LoungeMorale` | 6 / 2,4,8 / 2,4,6 | The lounge's room (blocks from a seat), the pieces for levels 1 to 3, and their morale |
| `LoungeKit2` / `LoungeKit3` | couchUglySingleBlockVariantHelper:2 / sectionalLeatherCouchSofaBlockVariantHelper:4 | What buying level 2 / 3 gives the player who bought it (item:count, a comma between; `none`: nothing) |
| `LatrineBlocks` / `LatrineBlocksExclude` | portaPotty / its loose parts and damaged ones | What counts as a latrine; add `cntToilet` once a water system mod is installed |
| `LatrineMembersPer` / `LatrineFromMembers` | 6 / 4 | One latrine per this many members, once the community has this many |
| `LatrineMorale` / `LatrineShortMorale` | 2 / 2 | Morale with enough latrines, and lost per latrine short |
| `LatrineDirtyDays` / `LatrineCleanWater` | 3 / 1 | Latrines are dirty after this many days without cleaning (0: never); cleaning takes this much water per latrine |
| `LatrineCleanMinutes` | 5 | How long a resident cleans the latrines, in real minutes (1 to 60) |
| `LatrinePitMaterials` / `LatrinePitsMax` | 2 / 1 | A pit latrine's materials, and how many the base can have |
| `KitchenStoveBlocks` | scStove,scWallOven | The working stoves that make the kitchen (block name beginnings) |
| `KitchenFridgeBlocks` / `KitchenFridgeBlocksExclude` | the closed retro and stainless steel fridges / the open stainless one | The kitchen's fridges: block name beginnings, minus the excluded ones |
| `KitchenRadius` / `KitchenLevelStoves` / `KitchenFridgeFromLevel` | 5 / 1,2,3 / 2 | The kitchen's reach (blocks from a working stove), the working stoves for levels 1 to 3, and the level from which it also needs a powered fridge (0: never) |
| `KitchenSpeed` | 10,20,30 | Percent less time for what is made at the kitchen's working stoves, at levels 1 to 3 |
| `CookSpeedPerLevel` / `CookSpeedMaxCut` | 2 / 90 | A cook at home cooks this many percent faster per Cooking level, anywhere; the kitchen's and the cook's parts add up to at most this many percent |
| `KitchenKit2` / `KitchenKit3` | scStoveHelper:1,appliancesVariantHelper:1,scAppliancePlug:1 / scStoveHelper:1 | What buying level 2 / 3 gives the player who bought it (item:count, a comma between; `none`: nothing) |
| `StoveGasOutWhenDone` / `StoveGasOutSeconds` | true / 10 | A gas stove goes out this many seconds after its last item while nobody has it open (false: it burns on, like a campfire) |
| `StoveGasSecondsPerCan` | 10 | Seconds of cooking one gas can gives a gas stove (0: the game's value, 2 seconds for a gas can). The stove window's burn time and the cans members fetch follow it; campfires, forges, generators and vehicles don't change |
| `StoveRepair` / `StoveRepairCost` | true / 5 forged iron, 2 mechanical parts, 2 electrical parts, 1 metal pipe | Repair into a working stove on the game's stoves, gas ranges and wall ovens, and what it takes |
| `StoveRepairMap` | the game's 18 gas ranges, electric stoves and wall ovens | `game:sc` pairs (exact block names): which block repairs into which working stove; add another mod's stoves here |
| `StoveRepairNeedsSearch` | true | A stove with loot must have been searched before it can be repaired |
| `FridgeHumNeedsPower` / `FridgeHumBlocks` | true / cntRetroFridge,cntFridgeStainlessSteel | These fridges (block name beginnings) hum only while a powered plug touches them (false: they hum as in the game) |
| `RecreationMoraleCap` / `RecreationMinResidents` | 15 / 1 | Recreation's boosts give at most this much morale together (0: no cap), outside `FacilityMoraleCap`; game night and card night need this many residents at home (0: none) |
| `GameConsoleBlocks` / `GameNightMorale` / `GameNightMinutes` / `GameNightTvDistance` | scGameConsole / 10 / 60 / 2 | The consoles (block name beginnings), game night's morale and its real minutes of play (1 to 1440), and how close (blocks, sideways and up or down) a console must be to a lit TV |
| `PoolTableBlocks` / `PoolMorale` / `PoolMinutes` / `PoolMinResidents` / `PoolWinnerMood` | decoPoolTable / 6 / 60 / 2 / 5 | The pool tables (block name beginnings), the tournament's morale, real minutes of play (1 to 1440) and residents at home (not down), and the winner's mood for as long (0: none) |
| `CardNightItems` / `CardNightMorale` / `CardNightMinutes` | scGameBox / 4 / 60 | What a container in the base must hold (exact item names), and card night's morale and real minutes of play (1 to 1440) |
| `CardNightFromHour` / `CardNightToHour` / `CardNightLoungeLevel` | 18 / 24 / 1 | Card night starts from the first hour up to (not at) the second (24: midnight), with a lounge of this level or more (0: none) |
| `InfirmaryCabinetBlocks` | cntPillCase | The infirmary's medical cabinets (block name beginnings: cntPillCase is the closed and the open one): its reach is measured from one |
| `InfirmaryBlocks` | hospitalBed,gurneyBed | The infirmary's beds (block name beginnings); `BedBlocks` decides which are also beds to sleep in |
| `InfirmaryIvBlocks` / `InfirmarySinkBlocks` / `InfirmaryXRayBlocks` | standIV / counterMountedSinkCommercial / scXRayViewer | Its IV stands, sinks and X-ray viewers (block name beginnings); an X-ray viewer counts only while it has power and its wire is switched on |
| `InfirmaryCurtainBlocks` / `InfirmaryCurtainBlocksExclude` | curtainDrapes / the dirty drapes and the bare rod | Curtains around the beds: counted, never needed for a level |
| `InfirmaryRadius` / `InfirmaryLevelBeds` | 6 / 1,2,3 | The infirmary's reach (blocks from the medical cabinet, sideways), and its beds for levels 1 to 3 |
| `InfirmaryIvFromLevel` / `InfirmarySinkFromLevel` / `InfirmaryXRayFromLevel` | 2 / 2 / 3 | The level from which it also needs an IV stand, a sink, a powered X-ray viewer (0: never) |
| `InfirmaryFreeCare` / `InfirmaryMedicBundleHeals` | 1,2,3 / 1 | Members at home it treats for free each morning at levels 1 to 3, and the extra heals of every medical unit with a medic at home |
| `InfirmaryKit2` / `InfirmaryKit3` | scInfirmaryBedHelper:2,counterMountedSinkCommercial:1 / scInfirmaryBedHelper:1,scXRayViewer:1 | What buying level 2 / 3 gives the player who bought it (item:count, a comma between; `none`: nothing) |
| `LatrineSickness` | true | Latrine sickness on or off (off: nobody is sick, and Iron Stomach's card says "coming later") |
| `LatrineSickChance` / `LatrineSickDays` / `LatrineSickMood` | 0.05 / 2 / 10 | A member's chance each morning for each latrine missing (times her traits': Iron Stomach 0), the days she stays sick untreated, and the mood she loses meanwhile |
| `DryOutDays` | 5 | Days a member who drinks spends drying out in the infirmary (0: no Dry out; one drying out stops the next morning, with no withdrawal, and the morning's summary says so) |
| `InfirmaryPatients` | true | By day the sick and injured at home lie in the infirmary's beds until they are well (needs 0-XNPCCore 3.4's sleep posture) |
| `InfirmaryRoundHours` | 3 | Game hours between a medic's rounds of the patients (0: no rounds; Treat everyone still sends its medic) |
| `InfirmaryCurtainMood` | 5 | Mood a patient gets while she lies with a clean curtain within 2 blocks of her bed (0: none) |
| `GymBlocks` / `GymCardioBlocks` | decoWeightBar,decoBenchPress / decoTreadmill | The gym's equipment that trains Fighting, and the equipment that trains Cardio: block name beginnings; add another mod's gym equipment here |
| `GymBagBlocks` / `GymBlocksExclude` | scPunchingBag / none | Punching bags (train both, half and half; the mod's own), and the block name beginnings left out of every kind |
| `GymRadius` / `GymLevelPieces` / `GymFightingXp` | 5 / 1,2,3 / 2,4,6 | The gym's reach (blocks from a piece), the pieces of any kind for levels 1 to 3, and the XP each resident at home gains a day at each, split between Fighting and Cardio by the equipment |
| `GymKit2` / `GymKit3` | scGymEquipmentHelper:1 / scGymEquipmentHelper:1 | What buying level 2 / 3 gives the player who bought it (item:count, a comma between; `none`: nothing) |
| `FitnessGymPerStar` | 0.1 | The gym's XP (and Sparring day's) rises this much per star of the best trainer at home |
| `SparringFood` / `SparringXp` / `SparringMembers` / `SparringNeedsGym` | 2 / 10 / 4 / true | Sparring day: its food, the Fighting XP each, how many residents spar (the lowest Fighting first), and whether it needs a gym |
| `RangeBlocks` / `RangeBlocksExclude` | shootingRangeTarget,targetPoster / none | The range's targets: block name beginnings, minus the excluded ones |
| `RangeTwoSidedBlocks` | shootingRangeTarget | Targets that can be shot from either side (the better lane counts); the rest count only from the front |
| `RangeRadius` / `RangeLevelTargets` / `RangeShootingXp` | 8 / 1,2,3 / 6,12,18 | The range's reach (blocks from a target with a lane), the targets with a lane for levels 1 to 3, and the Shooting XP a day at each |
| `RangeLaneMin` / `RangeLaneMax` / `RangeStandMin` | 3 / 20 / 3 | A lane counts with at least this many clear blocks in front of the target, checked up to this many (at most 31), and a spot to stand at least this many blocks back |
| `RangeXpNeedsBout` | true | The range's XP only for residents who fired a practice bout that day (at target practice; false: every resident at home, every day) |
| `RangeKit2` / `RangeKit3` | scRangeTargetHelper:1 / scRangeTargetHelper:1 | What buying level 2 / 3 gives the player who bought it |
| `FirearmsRangePerStar` | 0.1 | The range's XP rises this much per star of the best Firearms Instructor at home |
| `RangePractice` | true | Residents fire practice bouts at the range's targets (false: none; with `RangeXpNeedsBout` the range then gives no XP) |
| `RangeBoutRounds` / `RangeBoutMinRounds` / `RangeShotSeconds` | 8 / 8 / 1.2 | The rounds a bout fires, the rounds a resident needs for her gun to start one, and the fewest seconds between two shots |
| `RangeDistBase` / `RangeDistPerStar` | 3 / 2 | Her spot is at most this many blocks out, plus this many for each Shooting star (never nearer than `RangeStandMin`, never past the lane) |
| `RangeWalkSeconds` / `RangeBoutSeconds` / `RangeDrawSeconds` | 45 / 60 / 8 | A bout ends if she has not reached her spot in this many seconds (counted again each time she leaves it), this many seconds after she first got there, or with no firearm in her hand this many seconds after she got there |
| `RangeAutoBouts` / `RangeAutoGapSeconds` | 2 / 60 | Bouts a day for each target with a lane that start on their own (the lowest Shooting first; 0: only Target practice), and the fewest seconds between two starting |
| `GymSessionMinutes` / `GymSessionXp` | 15 / 20,40,60 | Assign at the gym: a session's length in real minutes, and the XP a whole session pays at gym levels 1 to 3 |
| `RangeAssignBundles` / `RangeAssignStringRounds` / `RangeAssignXp` | 2 / 30 / 45,70,90 | Assign at the range: the Ammo units it takes, the rounds of a string, and the Shooting XP all its rounds (or a whole bow session) pay at range levels 1 to 3 |
| `RangeBowSessionMinutes` / `RangeBowBundles` / `RangeAssignStringArrows` | 15 / 1 / 10 | Assign at the range with a bow or a crossbow: a session's length in real minutes, the Ammo units it takes, and the arrows of a string |
| `RangeBowDrawSeconds` / `RangeBowCollectMeters` | 1 / 3 | How long she holds a bow drawn before she lets go (0: at once; a crossbow fires on the pull), and how near the target's middle her arrows must lie for her to collect them |
| `RangeScoreGood` / `RangeScoreOk` | 0.7 / 0.4 | The share of a string's rounds on the target that makes it a good string, and an OK one (how she reacts after it) |
| `TrainSessionsPerDay` | 0 | Assigned sessions one member may start in a day (0: no limit) |
| `TrainingPlaceUnseen` | true | A trainee whose route can't reach her spot is put on it once nobody looks (false: spot given up) |
| `TrainingPlaceWaitSeconds` | 60 | How long she waits for that while someone looks, before she gives the spot up (0 to 600) |
| `RangeShootingXpBonus` / `RangeWitsXpBonus` | 0.25 / 0.15 | While the range works (level 1 or more, not stopped): the share more Shooting and Wits XP the members gain (0 to 10, 0 none) |
| `RangeKillXpBonus` / `RangeLootXpBonus` | 0.25 / 0.15 | While the range works: the share more XP every player in the community gains for kills with a gun, a bow or a crossbow, and for looting (0 to 10) |
| `RangeSkillXpBonus` / `RangeLootSkillXpBonus` | 0.15 / 0.15 | While the range works: values offered to other mods that give skill XP of their own, for guns and for looting, as cvars; SC does nothing else with them (0 to 10) |
| `GymFightingXpBonus` / `GymMemberHealth` | 0.25 / 20 | While the gym works (level 1 or more, not stopped): the share more Fighting XP the members gain (0 to 10), and the max health they gain (0 to 1000) |
| `GymKillXpBonus` / `GymPlayerHealth` | 0.25 / 5 | While the gym works: the share more XP every player in the community gains for kills with a melee weapon, a tool or bare hands (0 to 10), and the max health they gain (0 to 1000) |
| `GymSkillXpBonus` | 0.15 | While the gym works: a value offered to other mods, for melee (0 to 10) |
| `GymBonusLevel2` | 2 | The gym level from which the next three apply (1 to 10; above the top level, never) |
| `GymCardioXpBonus` / `GymInjuryCut` / `GymBodyXpBonus` | 0.25 / 0.2 / 0.15 | From that level, while the gym works: the share more Cardio XP the members gain (0 to 10), the share of injuries the members and the players escape (0 to 0.9), and a value offered to other mods, for the body (0 to 10) |

### Traits and life skills

| Setting | Default | What it does |
|---|---|---|
| `TraitsPerRecruit` | 2 | Traits a new survivor rolls |
| The `Traits` list | 30 traits, and the hidden ones | Each trait's weight and effects; `excludes=A/B` keeps clashing traits apart (one row is enough, it works both ways); `hidden=` marks a hidden trait |
| `HiddenTraits` | true | Hidden traits on or off (section 4); off, no new recruit gets one and the ones members have do nothing |
| `HiddenTraitChance` | 0.33 | The share of new recruits who join with a hidden trait (0: none) |
| `HiddenRevealBond` / `HiddenRevealDays` | 8 / 10 | A hidden trait shows once the member's Bond reaches this, or after this many days as a member (0: never) |
| `HiddenTraitRefusals` | true | A hidden trait can make a member refuse orders while their mood is low (false: never) |
| `SpecialtyWeights` | 3 each for the first six, 2 for Construction, Logistics, Bartering, Recon, Entertainment, Fitness and Firearms Instructor | How often new survivors roll each life skill (left out: never) |
| `SpecialtyStartStars` | 1-7 | The specialty stars a new survivor starts with: any number between the two, whatever the tier |
| `LogisticsOpenBonus` | 0.5 | How much more an opened bundle holds with a 7-star Logistics member at home, as a part of what it holds anyway (0.5: half again as much; a seventh of it per star) |
| `BarteringCutByStars` | 1,1,1,1,2,2,2 | Units fewer a radio or ally barter costs, by the Bartering member's stars 1 to 7 |
| `ReconScoutCount` | 5 | Sites the radio's scouting marks with a Recon member at home |
| `ConstructionRepairTiers` | 1,1,2,2,3,3,3 | By the Construction member's stars 1 to 7, the strongest blocks she repairs: 1 cobblestone, 2 concrete, 3 steel |
| `EntertainmentDrinksPerStar` | 0.5 | Extra morale from a round of drinks per star of the entertainer at home (rounded up) |
| `EntertainmentLoungePerStar` | 0.1 | The lounge's morale and recreation's boosts are multiplied by 1 + this per star of the entertainer at home (rounded) |
| `LogisticsXpPerBundle` / `ConstructionXpPerRepairXp` / `LifeSkillUseXp` | 1 / 0.25 / 3 | Specialty XP for an opened bundle, for each point of 0-XNPCCore repair XP, and for a barter, a scouting or a round of drinks |

### Supply runs and radio

| Setting | Default | What it does |
|---|---|---|
| `PhysicalRuns` | true | Runners walk to a real building (false: hidden one-day runs). Posting journeys always walk |
| `RunnerMapArrows` | true | With 0-XNPCCore 3.4.07: a runner (or a member walking to an outpost) shows on your map and compass while near you |
| `MaxRunners` | 3 | Most runners out at once |
| `RunMinDist` / `RunMaxDist` | 150 / 700 | How far runners go (meters) |
| `RunCarMaxDist` | 1500 | How far a runner in a lent vehicle may go (meters; never less than `RunMaxDist`) |
| `RunCarMps` | 6 | A runner's pace in a lent vehicle while far from you (meters per second, in a straight line) |
| `RunCarHaulMult` | 2 | A runner in a lent vehicle may bring back this many times `RunLootCapPoints` in loot |
| `RunSiteHours` | 6 | Game hours spent searching the site |
| `RunHomeBelowHealth` | 0.35 | A runner this hurt (share of her max health) with nothing to heal with gives the job up and comes home (0: never) |
| `RunYieldBase` / `RunRiskBase` | 2 / 0.15 | Base haul in units, and base risk |
| `RunSiteClear` | true | A runner near you clears her site building (a Timid one only loots it; false: she looks around outside) |
| `RunLootCapPoints` | 3000 | The most what she loots on one run may be worth, in trader-price points (0: no cap) |
| `RunClearExtendHours` | 1 | Game hours a clear still getting somewhere may run past her search hours |
| `RunClearStallSeconds` / `RunClearRestarts` | 180 / 3 | Real seconds getting nowhere before she gives up; restarts per visit |
| `RunWitsStarsPerBundle` / `RunSpecialistStarsPerBundle` | 3 / 3 | A run brings 1 more unit per this many Wits stars, and per this many stars of the matching specialty |
| `HighMoraleRunBundles` / `RescueBundles` | 1 / 1 | Units more from a run while morale is high, and from a run you rescued |
| `RadioOnlyAirdrops` | true | Air drops only come when the radio requests them (false: vanilla's scheduled drops) |
| `RadioCallDays` | 2 | Days between calls for survivors |
| `RadioDistressChance` | 0.35 | Chance a runner gets pinned down at the site |
| `HandheldRadioTab` | true | Show the Radio tab while you carry a handheld radio |
| `RunnerRadioTalk` / `RunnerRadioVolume` / `RunnerRadioEffect` | true / 0.8 / true | Runners talk on the radio; its volume; the radio filter |
| `DistressNeedsRadio` | true | Only runners with a radio can get pinned down and call for help |
| `WindowRecallNeedsRadio` | true | The community window's Recall home needs the runner's radio |
| `RunnerCallsWhenAttacked` | true | Runners with a radio call when attacked |
| `HordeVoiceLines` | true | Horde warnings are spoken too: the guard on watch at home, the radio from home while you're away |
| `EnclaveVoiceLines` | true | Enclaves and drifters speak their messages to you: in person within 30 m, else on the radio while you carry a handheld or stand within 30 m of your home's or an outpost's land claim with power |

### The military (GRANITE)

| Setting | Default | What it does |
|---|---|---|
| `Military` | true | GRANITE answers on the radio's Military tab: reputation, the aimed air drop, supply, weapon and vehicle drops, contracts. false: the air drop works as before (vanilla's plane) and reputation stands still |
| `MilitaryRepStart` | 0 | The reputation a community starts with, a game saved before this version too (0 to the top of `MilitaryLevels`) |
| `MilitaryLevels` | 100,300,500 | Where each level after the first begins (rising numbers): levels 2 Recognized, 3 Trusted and 4 Honored; under the first is level 1, Unknown. Reputation stops at the last number. Another number adds a level (shown as "Level 5"). |
| `MilitaryPassiveCap` | 6 | The most reputation the four gains below add in one day, per community (0: none) |
| `MilitaryGainInfestation` / `MilitaryGainRaiders` / `MilitaryGainSiege` / `MilitaryGainBaseHeld` | 3 / 3 / 3 / 2 | Reputation for an infestation cleared with a community player near it, a raider band wiped out by or near one, an enclave's siege beaten, a base attack held |
| `MilitaryFreezeDays` | 3 | How long a closed channel lasts (1-30): every military request is refused until it ends. For now only `sc mil freeze` closes it |
| `MilitarySoonerDays` | 1,2 | The aimed air drop can be called this many days sooner than the sandbox's air drop frequency gives: the first at levels 2 and 3, the second from level 4. Never under a day |
| `MilitaryCostSupplies` / `MilitaryCostSuppliesValuable` / `MilitaryCostSuppliesLuxury` | 250 / 300 / 250 | Influence for a supply drop: Food, Water, Materials or Fuel; Medical or Ammo; Luxury. 0 = free (`InfluenceRadio` false: all free) |
| `MilitaryClockSupplies` | 1 | Days between supply drops, per community (every resource shares the wait; 1-30) |
| `MilitaryDropMinutes` | 20,40 | An aimed crate lands this many game minutes after the call (rolled each time), 20 to 50 m from the caller like an ally's supply drop (`EnclaveDropRangeMin` / `EnclaveDropRangeMax`) |
| `MilitaryDropsFollowSandboxOff` | true | With the sandbox's air drop frequency off, supply, weapon and vehicle drops are off too (the air drop is off then either way) |
| `MilitaryDropPlane` | true | An aimed air drop or a supply drop comes by the game's own supply plane: it flies over the spot and the crate falls from under it. false: the crate appears in the sky above the spot with no plane |
| `MilitaryVoice` | true | GRANITE also speaks on the radio, in its own voice, beside its text messages (section 10). Its volume and filter are the radio's (`RunnerRadioVolume`, `RunnerRadioEffect`); `VoiceLines` false silences it too. false: the text messages alone |
| `MilitaryContracts` | true | GRANITE posts a board of daily contracts for each community (section 10). false: none, and contracts already taken end at no cost (so does `Military` false) |
| `MilitaryContractsPerDay` | 4 | Contracts on each day's board (1-4); one of them is High Priority |
| `MilitaryContractRep` | 15 | Reputation a done contract gives its community (0-1000) |
| `MilitaryHighPriorityMult` | 1.5 | The High Priority contract's reputation is `MilitaryContractRep` times this, rounded (1-10; 15 x 1.5 = 23) |
| `MilitaryContractInfluence` | 20 | Influence a done contract pays the player who took it (with the leadership bonus and `InfluenceDailyCap`) |
| `MilitaryContractFailRep` / `MilitaryContractAbandonRep` | 2 / 1 | Reputation lost for a taken contract unfinished at midnight, and for one abandoned (0-1000) |
| `MilitaryKillTargets` | 20-30,30-40,40-50,50-60 | How many zombies a kill contract asks, a "low-high" range per level in order (a level past the list uses the last) |
| `MilitaryPilot` / `MilitaryPilotChance` | true / 0.5 | GRANITE's boards may have a downed pilot to bring home (section 10), and the share of the boards that do (0-1; never two on one board). false: none |
| `MilitaryPilotMin` / `MilitaryPilotMax` | 300 / 6000 | The crash site lies this many meters from home, in a straight line (50-20000; as far as the map goes) |
| `MilitaryPilotRep` | 20 | Reputation for a pilot brought home (0-1000; the High Priority one times `MilitaryHighPriorityMult`). The Influence is `MilitaryContractInfluence` |
| `MilitaryPilotZombies` / `MilitaryPilotZombiesAlive` | 12 / 6 | The zombies that come at the wreck in all (1-100), and at most this many at once (1-30) |
| `MilitaryPilotFightRange` | 40 | They come once one of the community is this near the pilot, in meters (5-100) |
| `MilitaryPilotHealth` / `MilitaryPilotGun` | 40 / gunHandgunT1Pistol | The pilot's health when found, in percent (1-100), and their sidearm (item names, the first one the game has) |
| `MilitaryPilotHoldHours` | 24 | The contract never fails sooner than this many game hours after it was taken (0-240) |
| `MilitaryPilotLeaveHour` / `MilitaryPilotWreckDays` | 7 / 2 | Brought home, the pilot leaves from this hour (0-23); the wreck goes this many days after the contract ended (0-60) |
| `MilitarySpecialBiomeGS` | pine_forest:0,burnt_forest:25,desert:40,snow:70,wasteland:120 | Which biomes a hunt can be in: a biome (its name in biomes.xml) opens at this highest game stage of the community's players online. A biome the map does not have is never offered |
| `MilitarySpecialTierGS` | 0,60,120,200,300 | The game stage of the player who takes a hunt at which its zombie's variant starts: base, feral, radiated, charged, infernal |
| `MilitaryIntro` | true | GRANITE's first contact comes through the stranded soldier (section 10): until he is home, GRANITE does not answer. false: GRANITE answers from the start. One-way: a community whose intro false ended keeps GRANITE's contact when it is true again; `sc mil intro reset` brings the intro back |
| `MilitaryIntroZombies` / `MilitaryIntroZombiesAlive` | 15 / 8 | The zombies of the soldier's fight in all (1-100), and at most this many at once (1-30) |
| `MilitaryIntroMin` / `MilitaryIntroMax` | 300 / 1200 | The soldier's building lies this many meters from home (50-5000) |
| `MilitaryIntroDelayDays` | 3 | The distress call comes this many days after your community started, plus the hours below (0-60). A community from before this version waits the hours alone |
| `MilitaryIntroDelayHours` | 1,3 | And this many game hours more, at least that long after your land claim first has power ("low,high", 0-48) |
| `MilitaryIntroMorningHour` | 7 | The hour the call repeats each morning, and GRANITE's call the morning after (0-23) |
| `MilitaryIntroGun` | gunMGT2TacticalAR | The soldier's gun (an item name). With EFTX installed (and its NPC fix) it is EFTX's M4A1; a gun that does not exist falls back to the Tactical Assault Rifle |
| `MilitaryIntroArmor` | ArmyCombat\|Commando,Nomad | The armor sets he wears one of: Army Combat when an armor mod adds it, else Commando or Nomad at random (the armor-set rule below the table) |
| `MilitaryIntroAmmo` | 20 | His rounds for the gun (0-1000). With Locked and Loaded's magazines installed he keeps what he spawns with |
| `MilitaryIntroLeaveHours` | 4 | After the fight, if nobody talks to him within this many game hours, he leaves anyway (1-48) |
| `MilitaryIntroFollowRange` | 20 | He follows a player of the community who comes this close, in meters (5-100), or who comes into the building with him |
| `MilitaryCostWeapons` | 200,300,450 | Influence for a weapon drop of tier 1, 2 and 3. 0 = free (`InfluenceRadio` false: all free) |
| `MilitaryLevelWeapons` | 2,3,4 | The level each weapon tier opens at (1-21) |
| `MilitaryClockWeapons` | 2 | Days between weapon drops, per community (every tier shares the wait; 1-30) |
| `MilitaryWeaponMagazines` / `MilitaryWeaponRoundsMin` | 3 / 30 | A weapon drop's ammo: this many magazines' worth of the gun's first ammo (1-20), at least this many rounds (0-1000; a launcher's few rockets stay few), plus a second stack of half as many |
| `MilitaryCostVehicles` | 300,300,450,600,800 | Influence for a vehicle drop of tier 0, 1, 2, 3 and 4 |
| `MilitaryLevelVehicles` | 3,3,3,4,4 | The level each vehicle tier opens at (1-21) |
| `MilitaryClockVehicles` | 7 | Days between vehicle drops, per community (1-30) |
| `MilitaryVehicleExclude` | (none) | Vehicle items GRANITE never flies, by item name, separated by commas |
| `MilitaryVehicleExcludeMods` | (none) | Mods whose vehicles GRANITE never flies, separated by commas: a mod's name (its ModInfo.xml `Name`) or its folder's name, not case-sensitive. Vehicle Additions' TFP module (the game's roadside cars made drivable) counts as a vehicle mod: add `VehicleAdditionsTFP` here to leave its vehicles out |
| `MilitaryVehicleDefaultTier` | 2 | The tier of a vehicle that says none (0-4) |
| `MilitaryVehicleLineup` | 2 | How many vehicles each tier offers at a time (1-6). A tier with that many or fewer offers them all |
| `MilitaryVehicleRotationDays` | 7 | The vehicles on offer change every this many days, the same for the whole world (1-30) |
| `MilitaryCostRecon` / `MilitaryLevelRecon` / `MilitaryClockRecon` | 75 / 3 / 1 | The recon flyover's Influence, the level it opens at (1-21) and the days between flyovers, per community (1-30) |
| `MilitaryReconMinutes` / `MilitaryReconRadius` | 10 / 150 | How long a flyover's marks last, in real minutes (1-60), and how far from the caller it marks, in meters (25-500) |
| `MilitaryCostOverwatch` / `MilitaryLevelOverwatch` / `MilitaryClockOverwatch` | 150 / 3 / 3 | The Overwatch soldier's Influence, the level the soldier opens at (1-21) and the days between loans, per community (1-30) |
| `MilitaryOverwatchHours` | 24 | How long the soldier follows the player who called them, in game hours (1-168) |
| `MilitaryOverwatchFemaleChance` | 0.5 | The share of loans that are a woman (0-1): 0 always a man, 1 always a woman. The gear is the same either way; the voice is a soldier's of that sex and race |
| `MilitaryOverwatchArmor` | Ghillie\|Nomad | The soldier's armor sets: Ghillie when an armor mod adds it, else Nomad (the armor-set rule below the table) |
| `MilitaryOverwatchGunTag` / `MilitaryOverwatchGunTier` | eftBoltAction / 3 | The soldier's rifle: one of the NPC weapons list's guns with this tag whose trader tier is this or higher (0-6), at random each loan (EFTX's bolt-action rifles of tier 3 and up). With none of them installed: `MilitaryOverwatchGun` |
| `MilitaryOverwatchGun` | gunRifleT3SniperRifle | The soldier's rifle when the tag finds none (an item name) |
| `MilitaryOverwatchMeleeTier` | 1 | The soldier's melee weapon: one of the list's melee weapons of this tier or higher (0-6) |
| `MilitaryOverwatchAmmo` | 100 | The soldier's loose rounds for the rifle (0-1000): what they spawn with is cut or topped up to this, and kept there while `MilitaryOverwatchInfiniteAmmo` is on. With Locked and Loaded's magazines installed they keep the magazines they spawn with |
| `MilitaryOverwatchInfiniteAmmo` | true | The soldier never runs out while out: their Locked and Loaded magazines are refilled as they run low (once about half their rounds are gone), else their loose rounds are kept at `MilitaryOverwatchAmmo`. Nothing of it can be taken from them. `false`: only what they spawn with |
| `MilitaryOverwatchDownMinutes` / `MilitaryOverwatchLostRep` | 3 / 5 | Left down this many minutes (1-60), GRANITE counts the soldier lost: this much reputation off (0-1000), and the loan ends |
| `MilitarySoldierArmor` | ArmyCombat,Ghillie\|Commando,Nomad | The armor sets of GRANITE's patrols: Army Combat and Ghillie when an armor mod adds them, else Commando or Nomad (the armor-set rule below the table). Ghillie is for one soldier of a patrol at most |
| `MilitarySoldierStars` | 6 | The least stars every GRANITE soldier has in each skill (1-7): this or one more, never above 7. The Overwatch and the stranded soldier too |
| `MilitarySoldierGhillieChance` / `MilitarySoldierFemaleChance` | 0.5 / 0.5 | The chance one soldier of a patrol wears Ghillie armor and carries a sniper rifle, and the chance each patrol soldier is a woman (0-1) |
| `MilitarySoldierGunTags` / `MilitarySoldierGunTier` | perkMachineGunner,9mmGun,perkBoomstick / 3 | A patrol soldier's gun: one of the NPC weapons list's guns with one of these tags, of this tier or higher (0-6: its trader tier or the T number in its name, the higher) |
| `MilitarySoldierGuns` / `MilitarySoldierGunExclude` | gunMGT2TacticalAR / guntoz106 | Guns they may carry whatever their tier, and guns they never carry (item names, separated by commas) |
| `MilitarySoldierMeleeTags` / `MilitarySoldierMeleeTier` | perkDeepCuts,perkElectrocutioner / 2 | Their melee weapon: one of the list's with one of these tags (blades, batons), of this tier or higher (0-6) |
| `MilitarySoldierAmmo` / `MilitarySoldierInfiniteAmmo` | 120 / true | Their loose rounds (0-1000), kept there so they never run out; with Locked and Loaded their magazines are refilled instead. `false`: only what they spawn with |
| `MilitarySoldierDropAmmo` / `MilitarySoldierDropBandages` | 20 / 2 | What a dead patrol soldier's backpack holds: rounds for their gun (0-1000) and first aid bandages (0-100) |
| `MilitaryPatrols` | true | GRANITE's patrols on the roads. `false`: none, and those on the map stay away until it is on again |
| `MilitaryPatrolMax` / `MilitaryPatrolDailyChance` | 2 / 0.5 | At most this many patrols on the map (0-10), and the chance of a new one each day (0-1) |
| `MilitaryPatrolSizeMin` / `MilitaryPatrolSizeMax` | 2 / 3 | How many soldiers a patrol has (1-6) |
| `MilitaryPatrolHelpRange` | 50 | They take on whatever is after you or other friendly people this near them, in meters (0-100; 0: they fight only for themselves) |
| `MilitaryPatrolKillRep` | 50 | The reputation the first soldier of a patrol you kill costs (0-1000). The channel closes for `MilitaryFreezeDays` days too |
| `MilitaryPatrolSeenRange` | 1000 | How far from them what they have seen may be, in meters (50-20000) |
| `MilitaryLevelPatrolSupplies` / `MilitaryPatrolSuppliesAmmo` / `MilitaryPatrolSuppliesBandages` | 3 / 50 / 2 | The level their supplies open at (1-21), the rounds for the gun you hold (0-1000) and the first aid bandages (0-100) |
| `MilitaryLevelPatrolWalk` / `MilitaryPatrolWalkHours` / `MilitaryClockPatrolWalk` / `MilitaryPatrolLostRep` | 4 / 4 / 3 / 5 | "Walk with us.": the level it opens at (1-21), the game hours (1-48), the days between walks for a community (1-30), and the reputation a soldier who dies on the way costs (0-1000) |
| `MilitaryCostDrone` / `MilitaryLevelDrone` / `MilitaryClockDrone` | 800 / 4 / 3 | The drone strike's Influence, the level it opens at (1-21) and the days between strikes, per community (1-30) |
| `MilitaryDroneRange` | 200 | How far from the caller the strike may hit, in meters (50-10000). The ground there must be loaded too, and the game loads about 190 m around a player at most |
| `MilitaryDronePlayerGap` | 25 | No strike with any player this near the spot, the caller included, in meters (0-200). Less than the blast's reach (`MilitaryDroneRadiusEntities`), and a strike can hurt them |
| `MilitaryDroneEntityDamage` / `MilitaryDroneRadiusFull` / `MilitaryDroneRadiusEntities` | 10000 / 15 / 20 | The blast's damage (0-1000000), how far out everything takes at least that much, in meters (0-39; nearer the center it is more), and how far the blast reaches, in meters (1-40, more than the second): from the second to the third the damage falls to nothing |
| `MilitaryDroneBlockDamagePercent` / `MilitaryDroneRadiusBlocks` | 5 / 5 | The blast's damage to blocks, as a percent of the entity damage (0-100; 5 is 500), and how far it reaches them, in meters (0-15) |
| `MilitaryDroneFlightSeconds` | 5 | From the call to the missile's release, in seconds (0-120); it hits about 2 seconds after that |
| `MilitaryDroneParticle` | 19 | Which of the game's explosions goes off, with its sound, light and push (1-99): 19 is four fuel barrels at once, 5 the rocket's |
| `MilitaryDroneBlastScale` | 5 | How big the blast looks, next to that explosion's own look of about 3 m in radius (0-10): 5 is about 15 m. 1 or less: the game's explosion alone. It changes no damage |

**Which vehicles GRANITE flies.** Each machine works it out by itself, from the vehicle mods it has installed, when a
game starts: there is no list to keep. A vehicle item is on GRANITE's list when:

1. it places a vehicle (its action is the game's `SpawnVehicle`, as every placeable vehicle's is);
2. the vehicle is not one of the game's own (the bicycle, minibike, motorcycle, 4x4, gyrocopter, helicopter and blimp,
   and any other vehicle whose model comes from the game's own files);
3. the vehicle has an engine (its `vehicles.xml` entry has an `engine` part), so bicycles, carts and trailers are out.

Tags on the vehicle's item decide before rule 3: **`scMilDrop`** puts it on the list even without an engine (rules 1
and 2 still hold); **`scMilNoDrop`** keeps it off. `MilitaryVehicleExclude` and `MilitaryVehicleExcludeMods` win over
every tag. A vehicle's **tier** (its price and the level that opens it) is its **`scMilTier0`** to **`scMilTier4`** tag,
else the item's own tier tag (`T0` to `T5`, as on the game's vehicles; `T5` counts as tier 4), else
`MilitaryVehicleDefaultTier`. To add a tag, a mod (or a small modlet of your own) appends it to the item's `Tags`:

```xml
<append xpath="/items/item[@name='X']/property[@name='Tags']/@value">,scMilDrop</append>
```

(`X` is the vehicle's item name. An item with no `Tags` line takes the tags of the item it extends, and a `Tags` line
added to it replaces them, so copy that item's `Tags` value and add the tag: `<append
xpath="/items/item[@name='X']"><property name="Tags" value="<that item's tags>,scMilDrop"/></append>`.) In multiplayer
the host's list decides: GRANITE checks each request against it.

SC sets the tiers of Bdub's Vehicles itself while that mod is installed, and keeps its remakes of the game's own
minibike, motorcycle, 4x4 and gyrocopter off the list.

**Which vehicles are on offer.** Of the vehicles on GRANITE's list, each tier offers `MilitaryVehicleLineup` at a time,
the same for every community, and they change every `MilitaryVehicleRotationDays` days (at 7: on days 8, 15, 22 and so
on), working through each tier's vehicles in turn; a tier with that many vehicles or fewer offers them all. The radio's
**Select Vehicle** window shows them (section 10). In multiplayer the host's vehicles on offer decide: GRANITE checks
each request against them. The console's `sc mil vehicles` shows the vehicles on offer and the day they change, and
`sc mil lineup next` moves them on, for testing.

**The armor sets GRANITE's soldiers wear** (`MilitaryIntroArmor`, `MilitaryOverwatchArmor`, `MilitarySoldierArmor`). A
setting lists armor sets by name, separated by commas, in tiers separated by `|`: the first tier with a set installed is
used, one of its sets at random, so `Ghillie|Nomad` means Ghillie when installed, else Nomad. A value without `|` is one
tier, as before. A set `X` is every armor piece whose `ArmorGroup` property names `groupX` (how armor mods group their
sets) and the game's own `armorXHelmet`, `armorXOutfit`, `armorXGloves` and `armorXBoots`. A soldier wears one piece per
slot: the outfit at random among the set's outfits, then a helmet, gloves and boots of the same weight (light, medium or
heavy) where the set has them. A set counts as installed when it has an outfit; with none installed the soldier wears
what a survivor rolls. The console's `sc mil armor` shows what each setting picks from in your game. With the Classic
Clothing System a set named in `ClassicUniforms` is that uniform, and counts as installed when all its clothes are.

### Mining runs

| Setting | Default | What it does |
|---|---|---|
| `MiningRuns` | true | Offer Mine and Dig clay as runs (false: not offered) |
| `MiningRunSiteHours` | 0 | Game hours they work the spot (0: the same as `RunSiteHours`) |
| `MiningStonePerHour` / `MiningOrePerHour` | 30 / 15 | Stone and ore a Mine run brings per site hour (iron tool, 1 Wits star, on a vein) |
| `MiningNoVeinOreShare` | 0.4 | The share of the ore a spot off any vein gives |
| `MiningVeinWeight` | 3 | How much the vein's own ore outweighs the biome's other ores |
| `DigClayPerHour` | 40 | Clay a Dig clay run brings per site hour (iron shovel, 1 Wits star) |
| `MiningToolTags` / `DigToolTags` | miningTool / shovel | Item tags that make a mining tool and a digging tool |
| `MiningToolTierMults` | 0.6,1,1.4,1.8 | The haul by the tool's tier (T0, T1, T2, T3) |
| `MiningStoneItem` | resourceRockSmall | The stone they bring |
| `MiningOreMix` | (empty) | Empty: the ores come from each biome's veins in biomes.xml. Or a fixed list like `resourceScrapIron:2,resourceCoal:1` |
| `DigClayItems` | resourceClayLump, resourceCrushedSand | What Dig clay can bring, as the ground's layers give it |

### Crafting and work

| Setting | Default | What it does |
|---|---|---|
| `CraftSkillsEnabled` | true | Specialty stars set members' crafting skills |
| `WorkShiftsEnabled` | true | Residents can craft and work at home |
| `TalkHold` | true | The talk link for residents at home |
| `WorkIdleSeconds` / `WorkCallSeconds` | 90 / 180 | When a work shift ends |
| `WorkDepositOutput` | true | Work output goes into the home crates |
| `MemberWorkKit` | stone axe, stone shovel, bone knife | The work kit (empty or `none`: no kit) |
| `RepairDutyIdleMinutes` | 5 | A repair duty ends after this long with nothing to repair |
| `ReplantCrops` | true | Members replant crops they pick |
| `CraftSpecXpPerMagazineLevel` | 10 | Specialty XP per crafting magazine level (0: magazines do not help) |

### Defense

| Setting | Default | What it does |
|---|---|---|
| `HomeStatusHud` | true | The Home Status panel |
| `BaseNoise` | true | The noise meter and attention |
| `BaseAttacks` | true | Hordes attack the base when attention is full |
| `BaseAttacksAway` | true | Hordes can attack while you are away |
| `BaseSiege` | true | A blood moon you spend away is settled as a siege |
| `BaseAttackGapDays` | 2 | Days between base attacks at least |
| `WatchPosts` / `WatchMaxPosts` | true / 4 | Watch posts on, and how many |
| `WatchPostArrow` | true | An arrow shows the way a Watch post's guard will look |
| `WatchShiftHours` / `WatchRestHours` / `WatchShiftAmmo` | 12 / 12 / 3 | A guard's shift, rest, and ammo units per shift |
| `WatchEngageMax` | 80 | A guard on watch fires out to their gun's range, up to this many meters (0: the Shooting-star range, as off watch) |
| `LightsOut` | true | The Defense entry offers Lights out (section 9) |
| `LightsOutPeopleNoise` / `LightsOutBeforeDuskHours` | 0.5 / 2 | The people's noise during lights out (0.5: halved); how many hours before dusk it can be ordered (24: any time) |
| `LightsOutGenerators` | true | Lights out switches the base's running generators off until dawn (false: only the people's noise) |
| `WatchFatigue` / `WatchFatigueHours` / `WatchFatigueMood` | true / 8 / 5 | A watch this many hours long costs the guard this much mood, until they have rested (false: no fatigue) |
| `WatchNightTraits` / `WatchNightMood` | Insomniac / 3 | Traits that enjoy a night watch, and the mood they gain on watch while it is dark |
| `SalvageKillsPerMaterial` | 5 | After a held attack, 1 material per this many dead (0: no salvage) |
| `GuardTowerGhost` | glow | How the tower preview looks: glow, solid, plain or off |
| `StuckSeenWaitSeconds` | 60 | A stuck resident waits this long while you look before being moved (0: at once) |
| `StuckOnModelSeconds` | 20 | A resident on top of furniture in a fight, with no way down and no progress on the zombie, counts as stuck after this many seconds (0: off) |
| `NavWalls` | true | Inside the home zone, members' routes go around store-window frames and shut doors they may not open, as around a wall; a route that one of them keeps from its end (one nearer its end than where the route stops), or the third in a row that stops short of the same spot, plans without them for two minutes. `sc stuck walls` lists them (false: routes as before) |

### NPCs and voices

| Setting | Default | What it does |
|---|---|---|
| `XnpcResupply` / `XnpcResupplyBelow` | true / 10 | Stockpile refills at home and outposts, below this many rounds |
| `XnpcDressLater` | true | A survivor's or raider's face, clothes and weapons load in the background and are put on a moment after they appear, so the game doesn't stop for it; false: all at once, as before |
| `XnpcDressMaxWait` / `XnpcFilesKeep` | 6 / 120 | The longest they wait for that, in seconds (up to 15 for the Classic Clothing System's clothes), and how many seconds a loaded face, outfit or weapon is kept for the next person who wears it |
| `ClassicClothes` | true | With the Classic Clothing System installed, SC's people wear its clothes (section 15); false: the game's armor |
| `ClassicMix` | 0.75 | The share of people dressed piece by piece; the others get a whole outfit of that mod's list (its `Config/NpcOutfits.xml`) |
| `ClassicArmorChance` | 0.15,0.45,0.75 | The chance of a piece of armor at each of head, chest, hands, legs and feet, at T1, T2 and T3 |
| `ClassicClothing` / `ClassicArmor` | lists | What survivors' mixed clothes are made of: clothing, and armor for T1\|T2\|T3. `Config/blocks.xml` explains how to write them |
| `ClassicRaiderClothing` / `ClassicRaiderArmor` | lists | The same for raiders |
| `ClassicResist` / `ClassicResistMax` | 28,32,28 / 85 | Protection on top of those clothes at T1, T2 and T3, which makes them about as sturdy as in the game's armor; the bonus never takes the whole protection above the second |
| `ClassicSoldierResist` | 68 | A GRANITE soldier's protection in all in those clothes, whatever the uniform |
| `ClassicUniforms` | Army Combat, Ghillie, Commando, Nomad | What the armor sets of GRANITE's soldiers are in those clothes: `set:piece,piece;set:...`, `A/B/-` one of these at random (`-` is nothing) |
| `MemberInventoryPanel` | true | "Character..." on a member opens the member inventory panel (section 15); false: 0-XNPCCore's character sheet, and the looting screen for their inventory |
| `SurvivorWeaponModChance` / `RaiderWeaponModChance` | 0.5 / 0.5 | The chance of a rolled weapon's first attachment; each further one is half as likely, up to the slots its quality gives (0: none) |
| `WeaponModTags` | sideAttachment, scope, ... | Which kinds of attachment can roll (keep `sideAttachment` for gun lights) |
| `WeaponQualityByTier` | 1-2,2-4,3-5 | NPC weapons' and attachments' quality range for T1, T2 and T3; never above 5 |
| `OutfitTierWeights` | 1/0.5/0.25,0.6/1/0.6,0.3/0.7/1 | How likely a light / medium / heavy mod outfit is, for T1, T2 and T3; an outfit picked is kept with its weight over the heaviest in its tier's row, else the NPC wears vanilla armor |
| `OutfitClassMinTier` | light:1,medium:1,heavy:2 | The lowest tier that wears each armor class, for every outfit and vanilla set SC rolls (the default: no heavy armor at T1) |
| `AutoOutfits` | true | Also dress survivors and raiders in the armor packs 0-XNPCCore uses that SC has no outfit entry for (section 15); false: only SC's own outfit list |
| `AutoOutfitPackWeight` / `AutoOutfitPackWeights` | 2 / (empty) | One such pack's weight among the outfits, shared by all its sets (SC's listed packs weigh 0.5 to 3 for each side counting every tier, most of them 2 to 3; fewer fit at T1); the second gives a pack its own, `pack:weight,...` (0: never) |
| `AutoOutfitExclude` | (empty) | Packs, sets (their ArmorGroup) or items never worn, comma-separated; a trailing `*` matches the start of a name |
| `MedsResupply` | true | Members restock their own medical supplies from the stockpile, 1 medical at a time; false: you manage them by hand |
| `MedsResupplyBelow` / `MedsResupplyRunBelow` | 1 / 2 | Restock at home below this many first aid bandages and kits; before a run, below the second (0: never) |
| `MedsResupplyMix` | medicalFirstAidKit:1, medicalFirstAidBandage:2, medicalBandage:2 | What 1 medical tops her up to (she gets what she lacks of each) |
| `MedsResupplyCooldownHours` | 24 | In-game hours between two restocks of one member at home (saved; a restock before a run ignores it) |
| `MedsResupplyKeepForInjured` | true | Never take the medical units tonight's injured need |
| `MedsResupplyEmergencyBelow` | 0.5 | At home, a member with no first aid bandage or kit under this share of her health is restocked even inside the cooldown (0: never) |
| `MedsResupplyEmergencyCooldownHours` | 1 | An emergency restock needs this many in-game hours since her last restock (0: no limit) |
| `MedicSafeDistance` / `MedicMaxWait` | 3 / 6 | No bandaging while an enemy after her is within this many meters (0: off); she backs off first and, if that does not get her clear in the second (seconds), bandages anyway |
| `HealBackOff` | true | A member held from bandaging backs off, then bandages; false: she fights on and bandages after the wait only under 25% health |
| `CorneredHealBelow` | 0.35 | With `HealBackOff`, a member with no room to back off keeps fighting above this share of her health and bandages at once only at or below it (1: at once whenever cornered; 0: never while cornered) |
| `MedicPainkillers` / `PainkillerHeal` | true / 40 | Members use painkillers when nothing else is left, for this much health |
| `MemberDrinks` / `MemberDrinksBelow` | 2 / 1 | Followers at home are topped up to this many drinks when they carry fewer than the second (0: never) |
| `MemberDrinkItem` / `MemberDrinksCooldownHours` | drinkJarBoiledWater / 12 | The drink they are given, and the in-game hours between two top-ups of one follower |
| `MemberRefuseCoins` | true | Members (and enclave people you enlisted) refuse coins as a gift |
| `MemberRefuseFood` | true | With 0-XNPCCore 3.5.00: members and stand-ins refuse food and drink as a gift (they eat from the stockpile); false: they take them |
| `MemberDrivers` | true | With 0-XNPCCore 3.5.00: a follower, or an enclave person you enlisted, may take the Driver role and drive your vehicles (residents, stand-ins, enclave and band people never do); false: none of SC's people drives |
| `ResidentDrivers` | true | A vehicle's owner may lend a car or truck with 4 or more wheels to the community's supply runs, and runners drive the lent vehicles (section 8); false: no lending, and runners walk |
| `MemberWeaponPerks` | true | Shooting and Fighting stars give 0-XNPCCore's weapon perks (section 4) |
| `StaminaMaxPerStar` | 10 | With 0-XNPCCore 3.5.02: max stamina for each Cardio star above the first (100 at 1 star, 160 at 7), for everyone SC brings into the game (section 4); 0: Cardio leaves stamina alone |
| `MeleeStaminaCutPerStar` / `MeleeStaminaCutMax` | 0.05 / 0.30 | A melee swing costs this share less stamina for each Fighting star above the first, at most the second in all, a melee weapon perk's own cut counted in (never both); 0: off |
| `RaiderFightingStars` / `RaiderCardioStars` | 1-2,2-4,4-6 | A raider's Fighting and Cardio stars, rolled when it spawns for its tier (early, middle, late as low-high), as their Shooting stars are (`RaiderShootingStars`) |
| `HideXnpcHireOnStrangers` | true | 0-XNPCCore's paid Hire row (and a spoken "hire") is hidden on SC's own survivors, who join only through SC's talk; false: the paid hire is back on them. Trade stays |
| `RegenOutOfCombat` | true | Members regain health slowly with no enemy near; false: only items heal |
| `RegenRatePerSecond` / `RegenCapShare` / `RegenEnemyRadius` | 0.2 / 0.7 / 30 | Health per second, the share of her health it stops at, and how far (meters) an awake enemy that is after her or sees her holds it |
| `RegenNearRadius` | 12 | Any awake enemy this close (meters) holds it too, after her or not; 0: only the ones after her or seeing her |
| `DownedAtHome` | true | Residents at home and guards on watch go down at a killing hit instead of dying (section 4); false: they die at once, as before |
| `ResidentMedicsRevive` | true | A resident with the Medicine specialty runs to a downed member at home and revives her from her own pack; false: you revive them yourself |
| `ReviveMedicMinHealth` / `ReviveMedicRange` / `ReviveNoGainSeconds` | 0.35 / 60 / 12 | A medic under this share of her health doesn't go, nor one farther off than this many meters; one who gets no closer in this many seconds gives up and the next one goes |
| `DownedTell` | true | Messages when a member goes down, which medic is coming (or why nobody can), when she's back up, and if she bleeds out; false: only 0-XNPCCore's own "is down!" and its warnings |
| `ShootingSkill` | true | Shooting stars decide NPC accuracy |
| `SurvivorAds` | true | With 0-XNPCCore 3.4.07: survivors count as aiming down the sights at range by its rule (aimed critical hits and stagger, less kickback, aim-only perks); their stars still decide where shots land |
| `Overwhelmed` | true | NPCs keep shooting when several enemies are on them |
| `TeamMelee` | true | Members fight with their melee weapon in a fight their side can win (section 15); false: never - every fight with a gun is "kite" |
| `TeamRadius` | 15 | How far around a member her side and the enemies are counted (meters) |
| `TeamMargin` / `TeamLeaveMargin` | 1 / 0.8 | A fight is matched when her side is this many times the enemies; it stops being matched below the second |
| `TeamLowHealth` / `TeamLowHealthBack` | 0.6 / 0.65 | Below this share of her health a member uses the gun again; melee again from the second (never above `RegenCapShare` - 0.05, so regeneration brings her back) |
| `MeleeHurtPerStar` / `MeleeHurtFloor` | 0.05 / 0.35 | Each Fighting star above `TeamStarBonusFrom` lowers both lines by this much, the first never below the floor (Fighting 5: 45% / 50%); 0: everyone at the base lines |
| `TeamSwapHoldSeconds` | 5 | After any change of weapon, no other change for this many seconds (unless she cannot swing at the zombie) |
| `PostureDwellSeconds` | 5 | A switch between melee and kite waits this long (a cop or a zombie she cannot reach: at once) |
| `PostureMeleeDist` | 4 | In a matched fight a member with more Shooting than Fighting stars shoots until the zombie is this close (meters), then switches to melee once; the others switch at once |
| `TeamShooterMargin` | 0 | A member takes her melee weapon at any distance in a matched fight when her Fighting stars are at least her Shooting stars minus this; 1: one star less is enough |
| `TeamStarBonus` / `TeamStarBonusFrom` | 0.25 / 2 | With a melee weapon, each Fighting star above the second number makes a member count this much more for her side (Fighting 4: 1.5 times); 0: off |
| `EngageWanderersWithin` | 5 | At home a resident fights a zombie inside the base this close to her (meters) even when it is after nobody; 0: left alone (only the intruder responders go) |
| `InvestigateIntruders` | true | A zombie inside the base that is after nobody gets residents sent to it; false: left alone |
| `InvestigateResponders` / `InvestigateRadius` | 2 / 0 | How many residents go to each one, and from how far (meters; 0: anywhere in the home zone) |
| `InvestigateEnterMargin` | 0 | How far outside the home zone (meters) an idle zombie still counts as inside; 0: inside only |
| `InvestigateHeight` | 6 | An idle zombie counts only within this many meters below the lowest and above the highest of the claim block and the residents' posts |
| `InvestigateGiveUpSeconds` | 60 | A resident sent to an idle zombie who gets no meter closer to it and sees no hit on it for this many seconds gives up (0: never) |
| `InvestigateRetrySeconds` | 120 | After giving up she isn't sent to that zombie again for this many seconds, and a zombie `InvestigateResponders` residents gave up on is left to the base defense as long (0: no wait) |
| `TeamPlayerWeight` | 2 | How much you count for your side while you fight (a 1-star member counts 1) |
| `TeamPlayerFightingSeconds` | 5 | You count only for this many seconds after you hit a zombie near the member (a kill too); standing by, or only targeted, you count 0 |
| `BackOffHome` | true | At home a member with a gun backs off only to a spot inside the base; false: as the NPC framework does |
| `BackOffSteps` | 10, 6, 3 | The steps back tried (meters), longest first |
| `BackupKeepDistanceMax` | 2.5 | A member with a gun backs off from an enemy this close; farther off she shoots (the framework's own is 4) |
| `BackOffNoPointSeconds` | 1 | With no spot to back off to she shoots this long, then tries again |
| `StandOffShootSeconds` | 1.5 | A badly hurt member kiting shoots this long between two short steps back; a member whose back-off gained nothing shoots this long too |
| `BackOffBaseMeters` / `BackOffPerShootingStar` | 8 / 2 | At home a member with a gun that has rounds backs off about the first plus the second per Shooting star (10 m at 1 star, 22 m at 7), running, on a real path inside the base; 0: the steps above only |
| `BackOffHoldSeconds` | 8 | After a back-off, a heal or a reload at home she holds that spot this long and shoots from there, until a zombie comes within 3 m, her gun runs dry or she has nothing in sight for 2 s (a reload renews it, up to 1.5 times this, once per back-off); 0: no hold |
| `RetreatHome` | true | Badly hurt members with nothing to heal with stay in the base: they kite with a gun or shelter inside; false: they run as before |
| `RetreatCowardsOnSight` | false | A Cowardly member at home shelters only from an enemy after her; true: one that sees her too |
| `RetreatHealedAt` / `RetreatClearSeconds` / `RetreatMaxSeconds` | 0.45 / 20 / 120 | A retreat ends at this share of her health, or after this many seconds with no enemy about (a Cowardly member who is not hurt: nothing after her); a shelter also ends after the third once nothing has been after her for 5 s, no raider or bandit is about and no zombie that sees her is within 12 m (0: never by time; not a Cowardly member who is not hurt) |
| `StandOffMin` / `StandOffMax` | 8 / 15 | A badly hurt member with a gun backs off from a zombie within the first (meters), and keeps a step going to about the second |
| `StandOffFollowerLeash` | 20 | Away from home a badly hurt follower with a gun kites within this many meters of you; 0: she runs as before |
| `TeamThreatTags` | walker:1, feral:2, radiated:3 ... | How much each kind of enemy counts (the comment in blocks.xml lists all of the `Team...` settings) |
| `DialogLine` | true | Show the NPC's line above your responses |
| `DialogPager` | true | Split long talk pages |
| `VoiceLines` | true | Play recorded voice lines |
| `ScGreetings` / `ScChatter` | true / true | Greetings and residents' chatter |
| `GreetJoinQuietSeconds` | 600 | A survivor who just joined greets nobody for this many real seconds, Voice Control's greeting included; the join counts as today's meeting (0: off) |
| `MoraleVoiceLines` | true | Members speak when morale is low (section 16): grumbling in their chatter, a low-morale line opening a talk, a line when morale drops, the threat to leave said aloud, and no greeting at Breaking; the `Morale...` settings beside it in blocks.xml set the shares, the chances and the waits |
| `GreetMoodLines` | true | Greetings and talk openers follow the mood (section 16): members' greetings by mood, the "you came back" rule, the survivors' own talk openers, visitors', enclaves' and trusted bands' greetings; false: the greetings and openers of the previous version |
| `GreetBandByCommunity` | true | The worse of a member's own mood and community morale picks her greetings and openers (community morale alone never silences her); false: her own mood alone |
| `GreetLowShare` | 0.5 | At Uneasy, the share of a member's greetings and openers that are tired or worried |
| `ScGreetBackRule` / `ScGreetAwaySeconds` / `ScGreetBackSeconds` | true / 300 / 300 | The "you came back" lines only within the third (seconds) of coming home after at least the second away, or of joining the game |
| `MemberOpeners` / `MemberOpenerChance` | true / 1 | Your members open a talk with one of their own lines, with this chance; "Hello friend, how can I help you?" stays only where none of their lines is recorded |
| `StrangerOpeners` / `StrangerOpenerChance` | true / 0.75 | Wild survivors and prospects open a talk with a line of their own, with this chance; the rest keep "Hello friend, how can I help you?" |
| `OpenerQuietSeconds` | 120 | A new talk with the same survivor within this many seconds of their last opener shows that line again without saying it; 0: off |
| `ScGreetVisitors` | true | On a server with several communities, another community's members greet an outsider with a visitor's line; false: they say nothing |
| `ScGreetColdFollowers` | true | Your member following you does not greet you at Breaking, as at home; hires and enlisted allies still do |
| `ScMetAwayHours` | 3 | In-game hours apart before a wild survivor, a prospect or a drifter band that trusts you greets you as someone who knows you (section 16); back sooner, no greeting and a short "Something else?"; 0: off |
| `TalkGoodbyes` | true | A survivor says goodbye with a nod or a wave when you close a talk (section 16); false: no goodbyes |
| `ActivityVoice` | true | Members talk at the gym and the range (section 16, Activity lines); false: they train in silence |
| `ActivityVoiceGapSeconds` / `ActivityVoiceChance` | 150 / 0.5 | A member's now-and-then activity lines (while she trains, after a string, a reload, her arrows) at least this many seconds apart (20 to 3600), each with this chance when due (a reload line half of it, and never in place of the score line); her start and end lines always try |
| `ScGreetOnePerGroup` / `ScGreetGroupRange` | true / 30 | One stranger greets you for the group around them (within this many meters) |
| `MemberGestures` | true | Members gesture (section 16, Gestures); false: SC starts none |
| `GestureHomecoming` | true | Coming home: the greeting member's gesture and the silent wavers |
| `GestureSilentWavers` / `GestureWaverRange` | 2 / 20 | Up to this many silent wavers (0 to 5), within this many meters |
| `GestureCheerChance` | 0.15 | A thriving member greeting you at a homecoming cheers this share of the time |
| `GestureGreetChance` | 0.5 | Other greetings come with a gesture this share of the time |
| `GestureTalk` / `GestureTalkGapSeconds` | true / 4 | Gestures in a talk, at most one per this many seconds |
| `GestureIdle` | true | Idle moments for residents standing still near a player |
| `GestureIdleMinSeconds` / `GestureIdleMaxSeconds` | 60 / 120 | Each resident's next idle moment comes between these (seconds) |
| `GestureIdleMaxAtOnce` / `GestureIdleRange` | 2 / 40 | At most this many at once per community; a player within this range (m) |
| `GestureChatter` | true | A resident's chatter line comes with a talk gesture |
| `GestureAllClear` | true | A base attack held: residents near a player cheer (or nod) |
| `GestureAllClearCount` / `GestureAllClearRange` | 3 / 30 | Up to this many residents, within this many meters of a player |
| `RaiderTaunts` | true | Raider taunts |
| `SoldierCallouts` | true | GRANITE's soldiers call out their fight (section 16); false: no callouts (their order replies, greetings and the loan's moments stay) |
| `SoldierCalloutCooldown` / `SoldierCalloutGlobalCooldown` | 12 / 3 | One soldier calls out at most every this many seconds (2-300); any two callouts at least this many seconds apart (0-60) |
| `SoldierCalloutHitChance` / `SoldierCalloutFlankChance` / `SoldierCalloutCoverChance` / `SoldierCalloutReloadChance` / `SoldierCalloutKillChance` | 0.4 / 0.6 / 0.4 / 0.5 / 0.5 | The share of an enemy's hits, flanks, moves into cover, reloads in a fight and kills that a soldier calls out (0-1) |
| `SoldierCalloutWoundedHealth` / `SoldierCalloutLeaderHurtHealth` | 0.3 / 0.3 | Once a fight: a soldier left under this share of their health by a hit says so; the player they follow dropping under this share of theirs is called out (0-0.9) |
| `SoldierIdleMinMinutes` / `SoldierIdleMaxMinutes` | 5 / 8 | The Overwatch soldier's quiet word while following you with nothing to fight comes every this many minutes, between the two (real time, 1-120) |
| `VoiceMinDistance` / `VoiceMaxDistance` | 3 / 40 | Voice lines come from where the speaker is: full volume within the first (meters), then quieter with distance, silent from the second (in multiplayer, also how far a line is sent). For a shout, twice both |
| `TauntMinDistance` / `TauntMaxDistance` | 0 / 0 | 0: a raider's taunt carries as any voice (`VoiceMinDistance` / `VoiceMaxDistance`), so you hear where a raider is; set them (1 to 40 / 20 to 300 meters) to make taunts carry farther |
| `VoiceGameMixer` | true | Voice lines go through the game's voice mixer, so being underwater, stunned or deafened muffles them as it does the traders' voices |
| `ScGreetingsOwnAll` | true | SC greets all of its people itself where it has their greeting recorded, and keeps stand-ins, members out of sight on a posting or a run, and anyone hostile to you silent; false: Voice Control greets the ones SC has no greeting for (a runner, a stand-in, someone hostile to you) |
| `VoiceWheelAcks` | true | The order wheel's slot names become the order's spoken reply (not for an order Voice Control did not carry out); false: survivors say the slot's name, as before |
| `VoiceOneLineSeconds` | 0.4 | The second line of the same order (the wheel's label, a spoken order's reply) right after SC's line, within this many seconds, is skipped; 0: off |
| `VoiceSpokenRefusals` | true | SC's refusals (a field job, the work kit as a weapon, a full party) are said aloud too, within 30 m of you, unless she is asleep or down |
| `MuteVcInTalk` | true | Voice Control stays quiet during SC's talks |
| `VoiceRaceByFace` | true | With Vanity Vault, survivors speak with the voices of their face's race; false: the skin tone decides (`VoiceRaceBySkin`) |
| `VoiceDarkTonesMale` / `VoiceDarkTonesFemale` | Bronze, Umber, Espresso / Chestnut, Umber, Espresso | Skin tones that make a White or Asian face speak with Black voices |
| `VoiceRaceBySkin` | Vanity Vault's 15 natural tones | Which race's voices each skin tone speaks in, as `Tone:Race` (`Honey:Asian`); a tone may name two races. Used only when the face gives no race, or with `VoiceRaceByFace` false |
| `SurvivorTonesByFace` | the tones that suit each face (section 15) | With Vanity Vault, the skin tones a new face of each race can get, one list per race (the comment in blocks.xml shows the format); empty: face and tone rolled apart |
| `HairGroupByFace` | true | With Vanity Vault, the face narrows the natural hair colors too (Asian and Native faces medium, Black faces dark); false: the skin tone alone |
| `SurvivorMidSkinsMale` / `SurvivorMidSkinsFemale` | Warm Ivory ... Chestnut, Asian, Native / Cool Beige ... Bronze, Asian, Native | Medium skin tones for men and for women |
| `SurvivorDarkSkinsMale` / `SurvivorDarkSkinsFemale` | Bronze, Umber, Espresso, Black / Chestnut, Umber, Espresso, Black | Dark skin tones for men and for women |
| `SurvivorMidSkinHairColors` / `SurvivorDarkSkinHairColors` | 03 LightBrown to 08 White / 04 Brown to 08 White | The natural hair colors medium and dark skins can have |
| `SurvivorGrayHairColors` | 07 Gray, 08 White | Hair colors that read as age: they stay at their usual share (1 in 5) on every skin |
| `SurvivorBaldChance` / `SurvivorBaldChanceFemale` | 0.15 / 0.02 | The share of new men and of new women with no hair; 0: never, 1: always. People already met keep their hair |
| `MaleLongHairChance` | 0.05 | The share of new men with hair who get one of the long styles (`SurvivorLongHairsMale`); 0: never, 1: always |
| `SurvivorLongHairsMale` | Vanity Vault's long, side-swept and loose cuts; vanilla's `ponytail`, `midpart_long`, `sidepart_long` | The styles `MaleLongHairChance` covers; a trailing `*` matches the start of a name. Men already met keep their hair |
| `SurvivorNoRollHairsMale` | Vanity Vault's ponytail, side ponytail and pigtails | Styles a new man never gets; a trailing `*` matches the start of a name. Unlike an excluded style, a man already met who wears one keeps it |

### Raiders, outposts and the world

| Setting | Default | What it does |
|---|---|---|
| `WildRaidersDespiteMods` | true | Wild raiders spawn even when another mod turns enemy spawns off |
| `DaySpawnsByGamestage` | true | Daytime survivors and raiders come in at a higher tier as your gamestage rises |
| `TownDayT2Gamestage` / `TownDayT3Gamestage` | 50 / 100 | By day in a town, the gamestage from which they are T2, and T3 |
| `WildDayT2Gamestage` / `WildDayT3Gamestage` | 60 / 120 | The same in the wilderness |
| `RaiderTurretsAsEnemies` | true | Turrets and motion sensors treat raiders as enemies |
| `RaiderRadioChance` | 0.04 | Chance a dead raider drops a handheld radio |
| `OutpostMinDistance` / `OutpostMax` | 150 / 4 | Outposts' distance from home, and the most you can hold |
| `OutpostLevelYield` / `OutpostUpkeepByLevel` | 1,2,3 / 1,1,2 | What an outpost makes a day, and its upkeep in building material, by level |
| `OutpostHaulPerFuel` | 5 | Units delivered for each fuel unit paid for hauling |
| `PoiClearIgnoresWanderers` | true | A cleared building stays clear when zombies or animals wander in (its sleepers, raiders and hostile survivors still count); false: anything hostile inside counts |
| `OutpostAttacks` | true | Outpost risk: attacks, sieges, squatters, raider demands |
| `OutpostGoodNews` | true | Outposts sometimes find caches |
| `Enclaves` | true | Enclaves on the map |
| `EnclavesPerKm2` | 0.3 | How many enclaves |
| `EnclaveDoorsUnlocked` | true | Enclaves' locked doors are unlocked when you come near (false: they stay as they are) |
| `EnclaveRecruitStanding` / `EnclaveRecruitMinLeft` / `EnclaveRecruitCooldownDays` | 10 / 2 / 7 | Recruiting one of an Allied group's people: the standing each join costs (it can drop them to Friendly; 0: free), how many always stay, and the days between two |
| `EnclaveRequestMaxOpen` / `EnclaveRequestMaxPerDay` | 3 / 3 | Open requests, and new calls for help a day |
| `EnclaveRaids` / `EnclaveMoves` / `EnclaveJoin` | true / true / true | Raider enclaves raid outposts; enclaves move; whole enclaves join |
| `EnclaveGifts` / `EnclaveBarter` / `EnclaveCalls` | true / true / true | Gifts, ally barter, ally radio calls |
| `Bands` / `BandDailyChance` / `BandRaiderShare` | true / 0.5 / 0.35 | Bands on the road, how often, how many are raiders |
| `Infestations` / `InfestDailyChance` / `InfestPerKm2` | true / 0.4 / 0.2 | Infestations, how often, how many |
| `Events` / `EventDailyChance` / `EventMinDay` | true / 0.57 / 3 | Random events, the chance of one on the road each day, and the first day they can come (section 13) |
| `EventFakeChance` | 0.3 | How many of the strangers who ask you for something don't mean it (0 to 1) |
| `EventsOff` | (none) | Events and stories that never come, by name, split by commas (`sc event list` shows the names) |
| `SleeperCapFix` | true | Sleeper rooms skipped by the zombie cap spawn again later |

For console commands (testing and fixing), see [CONSOLE_COMMANDS.md](CONSOLE_COMMANDS.md).

---

## 21. Multiplayer

SC runs on a dedicated server and in a game hosted by a player. The server keeps every community and decides everything;
each player's game shows what concerns them.

### Setting it up

- **The same build everywhere:** the server and every player need this same SC build and its LandClaimUpgrade (section
  19), with 0-SCore and 0-XNPCCore, and Easy Anti-Cheat off. A player on another SC build is told the versions differ
  when they join, and SC's windows stay empty for them until they update.
- **The server's settings count:** the game sends the server's `Config/blocks.xml` to every player, so the limits and
  prices are the server's (section 20), and so are the bundle sizes: every player counts a bundle's units as the server
  does. A player on a build from before the bundle sizes is told the versions differ.

### How players get communities

The server's `CommunityMode` setting picks one of three:

- **Shared** (the default): everyone on the server belongs to one community.
- **PerPlayer:** each player starts their own with **Start a community here** on their own land claim (section 2). To
  join someone's, ask its owner to add you as a **land claim ally**; removing the ally takes you out.
- **PerParty:** the same, and joining the **party** of one of a community's players brings you in while you have no
  community. Leaving the party, or being kicked from it, takes you out (never the founder).

`MaxCommunities` caps how many communities players may start (0, the default: no cap). The mode is fixed into the save
when its first community starts. A save from an older SC build stays Shared unless an admin switches it once with
`sc community mode PerPlayer confirm` (or `PerParty`).

### Before you have a community

In PerPlayer and PerParty you keep your **own relations** until you start or join one: talking, trading, survivors'
favors (ask a survivor "Is there anything I can do for you?"), enclave requests and standing, and map markers. The
community window shows its no-community page, and your Influence is held (section 5). All of it carries over when you
start or join a community. A survivor whose favor you did then
still wants to see your community's home before joining, and always says yes (section 3).

### In a community

- **Players**, in the community window's header, lists the community's players and who is online. Press it again for
  morale.
- **Leave community**, under the list, takes you out: press it twice within 5 seconds. You keep a copy of what the
  community knew about the enclaves, and your Influence with it waits there in case you come back. The owner cannot
  leave (they disband, or an admin hands the community over), and in Shared mode nobody can leave the shared community.
- **Disband community** is the owner's, also under Players, and also takes two presses. Call everyone home first; it is
  refused during a blood moon, a siege or a base attack. Members go back to the wild; the outposts, the stockpile and
  the Influence held with the community are lost (its players online are told how much); storage boxes keep their items,
  and every player keeps the community's relations with the enclaves.
- **The owner's orders:** in PerPlayer and PerParty only the owner and the server's admins dismiss members, disband
  outposts, move the home, order rationing, call GRANITE's drone strike and edit a facility's area, the roam area or the
  safe area. In PerParty the leader of a party holding one of the community's players may too while the owner is
  offline. In Shared mode every player may, unless `SharedOwnerOnly` is true (then only the owner, the player who
  started it, and admins). Moving the home never changes the owner.
- **Admins** manage communities from the console: `sc community list` lists them; `sc community join <id> <player>` and
  `sc community leave <player>` move a player in or out (a player an admin moved in is never taken out by an ally or
  party change); `sc community owner <id> <player>` hands a community over; `sc community disband <id> confirm` disbands
  one.
- **Followers:** each player leads their own, up to `MaxFollowers` (2) each.
- **Voices:** every player hears SC's lines from where the speaker stands, raiders' taunts and the members' activity lines
  included (section 16). A multiplayer game with a player connected never pauses, so neither do the voices.
- **Influence** is each player's own with each community (or one shared balance with `InfluenceShared`), and your game
  only ever gets your own (section 5).
- Every player of the community gives orders, changes members' gear and uses the packing station, the radio and linked
  storage as in single player. A member's **bag** shows only on the host's screen: the game does not send it to other
  players.

### Random events

- Each community has events of its own, and everybody near one can take part. What somebody gives you for your help is yours,
  whoever they called out to first. The server decides what happens.
- Events that other mods add only need to be installed on the server, unless they bring recorded voices or items of their own.

### In single player

There is always one community, whatever the mode. **Players** shows only you and your **Disband community**.

---

## 22. Known limitations

- **Game 3.5 only.** This build does not run on 3.4 or earlier.
- **Pausing and Voice Control:** a line SC handed to Voice Control's player (with lip sync) stops when you pause the game
  instead of going on after it, since only Voice Control can pause its own player. Speech of Voice Control's own that had
  already started when you paused (its replies, its text-to-speech) is out of SC's reach and may go on. Of Voice Control's
  lines that would start while paused, only answers to you are kept for the resume; the rest are skipped.
- **Do not remove the mod from a save that used it.** Loading that save without SC can damage the chunks its blocks are in.
- **Going back to an older build** drops the newer life skills (Construction to Entertainment): those members are left with
  none.
- **Going back to an older build loses the facility areas** set with Edit area: each facility counts its default area again.
- **Going back to an older build loses the roam area and the safe area**, and ends the safe area order: residents roam
  the whole zone again.
- **Going back to an older build costs your outposts' people their bodies.** This build takes the body of everyone posted
  at an outpost into its own record the first time you are home, including people posted by an older build, and removes
  it from the world. It does the same for everyone on the road to or from an outpost. An older build can't read that
  record, so it shows all of them as missing residents. **Call back** brings each one home, but with a new body: what was
  in their bag is lost, and so are their current health and buffs. Their look, handed gear and ammo come back.
- **Mining and digging clay are not resident jobs.** Residents do home jobs only; send them on a mining run instead, or
  take a member along for Mine, Loot here or Follow + loot.
- **Breaking an enclave's containers open is not stopped,** only opening them.
- **"Damaged" and "overrun" base results do not damage blocks.** A fight without you is a simulation: residents in sight
  just stand about.
- **A move is a jump:** an enclave that moves is not seen walking.
- **No holstering yet:** survivors keep a weapon in hand (lowered and hidden when out of danger). No dismemberment for SC's
  survivors and raiders.
- **Crafted items left at a station:** what a resident makes at a crafting station on a work shift goes into the home
  crates once it has moved into their inventory. Anything that never gets there (output still in the station after
  their craft order is done, for example) is not moved to the crates: take it from the station.
- **Squad orders:** a spoken squad order's answer can come from a resident, though only followers act on it.
- **Existing saves and the handheld radio:** with `DistressNeedsRadio` on, runners get no distress calls until you give
  them radios.
- **Enlisted enclave people** do not show in SCore's companion window.
- **Wild NPC spawns:** spawns kept away from an enclave's grounds can make wild NPCs a little rarer around it.
- **If you ever uninstall** despite the warning above, load the save once with `Enclaves=false` first, or the rooms the
  enclaves kept clear stay empty until something resets those buildings.

---

## 23. Credits

- **sphereii** for 0-SCore and **Dave Taylor** for 0-XNPCCore, which this mod is built on.
- Survivor voices were generated with **ElevenLabs**.
- Made by **Elisk**.

---

Developers: the design and implementation notes are in [DEVELOPER.md](DEVELOPER.md).
