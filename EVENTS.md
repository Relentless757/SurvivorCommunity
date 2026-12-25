# Random events: a guide for modders

SurvivorCommunity has random events: encounters that happen to players on the road, or at the gate of their home. Your mod can add its own, change the ones
that are there, or give the survivors people meet a story to tell. Most events need no programming.

Everything is in one file, `Config/sc_events.xml`. Your mod has a file with the same name, and it works like a patch for any of
the game's own files: `<append>`, `<set>`, `<remove>`, `<conditional>`. Without SurvivorCommunity nobody reads the file, so it
can't break anything.

## A first event

A mod folder with three files:

```
Mods/MyEvents/
  ModInfo.xml
  Config/sc_events.xml
  Config/Localization.csv
```

`Config/sc_events.xml`:

```xml
<configs>
	<append xpath="/sc_events">
		<sc_event name="preacher">
			<property name="place" value="road" />
			<property name="min_day" value="5" />
			<property name="cooldown_days" value="10" />

			<person name="preacher" tier="1" />

			<statement id="start" text="preacherHello">
				<response text="preacherListen" nextstatementid="sermon" />
				<response text="preacherLeave" />
			</statement>
			<statement id="sermon" text="preacherSermon">
				<action class="GiveItem" item="drinkJarBoiledWater" count="1" />
				<response text="preacherAmen" />
			</statement>
		</sc_event>
	</append>
</configs>
```

`Config/Localization.csv`:

```
Key,File,Type,UsedInMainMenu,NoTranslate,KeepLoaded,english
preacherHello,Dialog,Statement,,,,"Do you have a minute, friend? It's about the end of the world."
preacherListen,Dialog,Response,,,,I'm listening.
preacherLeave,Dialog,Response,,,,Not today.
preacherSermon,Dialog,Statement,,,,"It came and went, and we're still here. That's all I've got. Have some water."
preacherAmen,Dialog,Response,,,,Amen to that.
```

Start the game, go outside and type `sc event start preacher here` in the console (F1).

This event comes with SurvivorCommunity as an example, together with a second one that uses rolls, a trade and zombies: copy the
folder `Examples/SC_ExampleEvent` into `Mods` and rename its `ModInfo_example.xml` to `ModInfo.xml`.

## Testing

| Console command | What it does |
|---|---|
| `sc event check` | What is wrong with the files, with the mod's name and the line. Also lists every action and requirement |
| `sc event list` | Every event and story, and why each could not come right now |
| `sc event start <name>` | Starts one on the road ahead of you. One at a vehicle starts beside your own, once you are away from it. For one at the gate you have to be at home |
| `sc event start <name> here` | Starts one a few steps from you, or at your vehicle, at once |
| `sc event start <name> here roll=value` | The same, with a roll set by hand, such as `truth=fake` |
| `sc event story <name>` | A survivor with that story appears next to you |
| `sc event gate` | Where a stranger would come to your home: which door is its gate, where they call from, and where a guest sleeps. `sc event gate again` looks again |
| `sc event` | What is going on in the event under way |
| `sc event stop` | Ends it |
| `sc event reload` | Reads all the files again, no restart needed, and ends an event under way. Changed texts (Localization) do need a restart |

A mistake in an event leaves out only that event. A mistake in an `xpath`, or in a `<conditional>` around an `<append>`, can cost the
rest of that mod's file. The log and `sc event check` say what it is.

## How an event runs

1. **Its turn.** Every day an event is due with a chance of 57% (`EventDailyChance`), never more than one a day. It waits until a
   player is traveling away from home, outside, and not in a fight. One of the events that fit is then picked by weight. If its
   hours haven't come yet, it waits for them, and if nobody travels during those hours, another one is picked.
2. **Its place.** 80 to 200 meters ahead of the player, beside a road. Its persons appear there when the player gets near and
   nobody is watching. An event at a vehicle (`place`) waits until a player has parked away from home and is busy elsewhere. If that
   doesn't happen within 8 hours of the game, another event is picked. An event at the gate of a home doesn't wait for its turn at all,
   see *At the gate of a home*.
3. **What happens** is up to your file: people call out, talk, give things, wait in ambush, attack, leave.
4. **Its end.** An event is over when nobody of it is left, or when every player is far away. Whoever is still there disappears
   once nobody sees them. An event nobody dealt with doesn't count, and another one comes a few hours later.

Nothing of a running event is saved. If the world closes in the middle of one, it is simply gone.

## The event

```xml
<sc_event name="my_event"> ... </sc_event>
```

The name has letters, digits, `_`, `-` and `.` only. `<property name="..." value="..." />`:

| Property | Meaning | Default |
|---|---|---|
| `place` | `road`: beside a road, or open ground if there is no road. `open`: open ground. `vehicle`: beside a vehicle a player has parked away from home. `gate`: at the gate of the community's home, see *At the gate of a home* | `road` |
| `weight` | How often it is picked compared to others. SurvivorCommunity's own have 10 | 10 |
| `min_day`, `max_day` | World days it can happen on. Never before the setting `EventMinDay` | 3, no limit |
| `cooldown_days` | Days until it can happen again | 7 |
| `once` | `world` or `community`: happens a single time | |
| `hours` | Hours of the day it can start, `from,to` | `6,21` |
| `min_gamestage`, `max_gamestage` | The player's game stage | no limit |
| `needs_home` | `true`: only for players whose community has a home | `false` |
| `distance` | How far ahead of the player, in meters (40 to 400) | `80,200` |
| `wait_minutes` | How long it goes on with nobody near its people, in real minutes. At a gate: how long they wait for somebody to open | 10 |
| `chance` | Only with `place="gate"`: how likely it is in one night, 0 to 1 | 0.25 |
| `enabled` | `false`: never happens | `true` |

A `<requirement>` directly in the event is one more condition for it to happen. It is asked every few seconds while an event is due, so
use `weight` for how often it comes, not `Random`.

**Switch off or change an event of another mod:**

```xml
<append xpath="/sc_events/sc_event[@name='stranger_in_trouble']">
	<property name="enabled" value="false" />
</append>
```

### Who is in it

An event needs at least one person, group or crate. Their names must all be different, and can't be `all`, `near`, `player`, `follower`,
`member`, `gate` or `community`.

`<person name="..." />` is somebody friendly who stands there from the start.

| Attribute | Meaning |
|---|---|
| `tier` | How good their gear and skills are: `0`, `1` or `2`, or `0,1` for either. Without it, the player's game stage decides |
| `sex` | `male` or `female`. Without it, either |
| `display_name` | A fixed name. Without it, they get a random one |
| `gun`, `melee` | Items they carry |
| `armor` | An armor set, such as `Raider`. `soldiers`: what GRANITE's patrols wear |
| `class` | An entity class to use instead (one that uses 0-XNPCCore's SdcsNPC body) |
| `mood` | Their mood on the talk card, 0 (miserable) to 100 (happy). Without it, somewhere in the middle |
| `voice` | The voice they speak with, see *Recorded voices* |
| `friendly` | `false`: the first hit of a player turns them. Without it they warn the player first, like any friendly survivor |

`<group name="..." kind="..." count="..." />` is several people or zombies who come when an action calls them.

| Attribute | Meaning |
|---|---|
| `kind` | `raiders`, `drifters` (survivors) or `zombies` |
| `count` | `3`, or `2,4` (the default): more come for a high game stage and for players with company. 1 to 12 |
| `tier`, `armor`, `friendly` | As for a person |
| `class` | Entity classes to pick from, with commas. Zombies without it come from the game stage |

Zombies don't wait or listen: they come at once, even with `Ambush`, and attack. `Attack`, `Leave` and `Thin` do nothing to them, and
`hit` and `died` don't run for them.

`<crate name="..." />` is a supply crate that has been there for a while: no parachute, no smoke, no mark on the map. Its contents are
rolled when somebody opens it. Until then the event goes on, and a crate nobody has opened goes when the event ends.

| Attribute | Meaning |
|---|---|
| `loot` | A loot container from `loot.xml` to fill it from. Without it, the game's own supply drop (`airDrop`) |
| `class` | An entity class to use instead. It needs a `LootList`; `loot` works only with one that extends `scEventCrate` |

### Chance: rolls and flags

A **roll** is drawn once when the event starts:

```xml
<roll name="mood" values="happy:3,sad:1" />
```

With `setting="EventFakeChance"` a roll follows the server's setting for how many strangers are bait: that is the chance of its last
value.

A **flag** is something you set yourself along the way, with the action `Flag`. Ask for both with `if`, on almost anything:

| `if="..."` | True when |
|---|---|
| `mood=sad` | the roll came to that value |
| `mood=sad\|angry` | it came to one of them |
| `mood!=sad` | it didn't |
| `helped` | the flag is set |
| `!helped` | it isn't |
| `mood=sad,!helped` | both are true |

### The talk

Pressing E on any person of the event opens it. It begins at the statement `start`. If the player closes the window and comes back, it
goes on where it stopped, or at the statement `again`, if there is one. A statement without responses of its own ends the talk for good:
from then on they only repeat it. Nobody talks after they have turned on the players.

```xml
<statement id="start" text="myHello">
	<response text="myYes" nextstatementid="more" />
	<response text="myNo" />
</statement>
```

- `text` is a key in your Localization. With several keys (`text="a,b,c"`) one is picked at random.
- A response without `nextstatementid` closes the talk. A statement without any such response gets "Stay safe." as well.
- **Several statements can have the same id.** The first one whose conditions are true is used. That is how one question gets
  different answers. If none fits, the talk ends and the log says so.
- **Nothing is given twice.** The actions of a statement or a response run only the first time, and a closing response that does
  something can be picked once. `repeat="true"` on the statement or the response lifts that, for somebody who sells things, say.
- A statement shows five responses at most. You can list more when some have conditions: the first five that are true show. Keep a
  statement under 250 characters, a response under 60 and a `why` under 40, or the letters get smaller.
- **Names in a text:** `{community}` is the name of the player's community, `{player}` the player's own, and `{vehicle}` the vehicle
  of an event at one (`place`). They work in statements and responses, not in what somebody says aloud (`Say`).
- To use a response in several statements, write it once in the event with an `id`, and name it with
  `<response_entry id="..." />`.
- A `<requirement>` in a response hides it while it isn't met. With `why="aTextKey"` it stays visible, but gray, with that text behind
  it in parentheses. A `Random` is rolled once each time the statement is said.
- `gesture="nod_yes"` on a statement plays one of 0-XNPCCore's animations (their names are in its `Config/SdcsAnimClips.xml`).

**Asking for something:**

```xml
<response text="myGiveBandage" nextstatementid="thanks">
	<give item="medicalBandage,medicalFirstAidBandage" count="1" />
</response>
```

The response is gray until the player has `count` of one single kind. If several kinds fit, they hand over the one they carry most of.
They pay only the first time they pick it, or every time with `repeat="true"`.

Instead of `item` you can use `tags="ammo"` (anything with that item tag) or `resource="Food"` (`Food`, `Water`, `Meds`, `Ammo`,
`Materials`, `Fuel`, `Luxury`). `except` leaves some out, by tag or by item name. Mind what else has a tag: arrows, nails and grenades
are `ammo` too.

### When things happen

`<action>` elements in a statement run when it is said, in a response when it is picked. Everything else goes into an `<on>`:

```xml
<on event="near" range="30">
	<action class="Say" person="stranger" text="myHail" shout="true" />
</on>
```

| `event` | Runs when |
|---|---|
| `placed` | its people have appeared |
| `arrived` | somebody has reached the spot the action `Go` sent them to. `to="inside"` limits it to one of the spots. It doesn't run when they can't get there, say because you shut a door on them |
| `near` | a player comes within `range` meters (25) of the first person, or of `who`. With a group in `who`, of whoever of them is nearest, once somebody of it is there. With groups only and no `who`, of the event's place while they hide. Not during a fight, unless you add `fight="true"` |
| `talk` | the talk window opens |
| `closed` | the talk window closes |
| `away` | after a talk, every player is more than `range` meters (25) away. Not during a fight |
| `opened` | somebody has opened a crate of the event, or broken it |
| `clock` | the clock has reached `hour="3"`, or so many hours of the game have gone by since somebody was let in: `after="1.5"` (without `Go`, since the event began). From then on its conditions are asked every second, and it runs once they are true. `until="5"`: not after that hour |
| `theft` | somebody has finished stealing, see `Steal` |
| `hit` | a player hits or kills one of its people (friendly people warn first). If no `<on event="hit">` runs, they defend themselves |
| `attack` | somebody of it attacks |
| `died` | one of its people dies |
| `won` | everybody who attacked is dead |
| `moved` | the vehicle of an event at one (`place`) was driven away or is gone. If no `<on event="moved">` runs, everybody leaves |
| `left` | every player has gone far away and the event ends. There is no player for its actions, and it is too late for a `delay` |

`who="name"` limits `near`, `arrived`, `talk`, `closed`, `opened`, `theft`, `hit` and `died` to one person, group or crate. Each `<on>` runs once. `repeat="true"` lets it run
every time.

The conditions of `near` and `away` are asked every second for as long as the player is there or gone, so a companion may catch up a little
later. A `Random` among them is rolled only once each time somebody comes or goes.

### Actions

Every action can have `if`, `<requirement>` children, and `delay="2.5"` to run that many seconds later: its
conditions are asked at that moment. An event doesn't end while something with a `delay` is still to come, unless its `if` has ruled it
out by then.

| `class` | Attributes | What it does |
|---|---|---|
| `Say` | `person`, `text`, `shout`, `gesture` | Somebody says one of the texts aloud. `shout="true"` carries twice as far, for a call from the road. `person="follower"` is the player's nearest companion, `person="member"` somebody of their community near them who is up (see `Member`) |
| `Message` | `text`, `who`, `sound`, `hour` | A message for the player, for `who="near"` or for `who="community"`. In the text, `{0}` is how many pieces the last `Steal` took. `hour="6"`: for the whole community, the next time the clock shows that hour, even if the event is over by then or the world was closed in between |
| `Radio` | `line`, `who` | GRANITE says one of its lines over the radio, such as `mil.event.crate`, once it has made contact. For players who carry a radio or stand by their land claim |
| `Flag` | `set`, `clear` | Sets and clears flags |
| `GiveItem` | `item`, `count`, `quality`, `pick` | Items for the player: `item="casinoCoin:50,medicalBandage:2"`. `pick="1"` gives one of them at random. `quality` is 2 without it |
| `DropGiven` | `who` | What the player handed over drops where `who` is or died |
| `Influence` | `amount`, `who`, `text` | Influence for the player, or for `who="near"`. In the text, `{0}` is the amount |
| `Reputation` | `amount`, `text` | Reputation with GRANITE. The text is the reason shown |
| `Reveal` | `what`, `range` | Puts the nearest unknown thing within `range` meters (1500) on the map and names it in the talk: `infestation`, `raiders`, `den`, `enclave`. Without `what`, any of the first three. If there may be nothing, ask `CanReveal` first |
| `Ambush` | `group`, `max`, `near`, `range` | A group gathers out of sight around the player and holds its fire until `Attack`. `max`: no more than this many. `near`: around this person or crate instead, or around the `gate`, `range="16,30"` meters away, and in cover where there is any |
| `Spawn` | `group`, `range`, `near`, `behind`, `rage` | A group appears now, `range="18,30"` meters around the player, or around the person in `near`, with `behind="true"` on their far side from the player. In `<on event="placed">` with a small range, drifters stand with that person from the start. Zombies go after that person, and `rage="20"` lets them run for that many seconds |
| `Attack` | `who`, `through` | They turn on the player. Without `who`, everybody does. `through="gate"`: those outside a home come in by its gate |
| `Thin` | `group`, `share` | Only this share (0.5) of a hidden group stays |
| `Leave` | `who`, `fast` | They walk away and are gone once nobody sees them. Without `who`, everybody does. `fast="true"`: they run |
| `RunTo` | `person` | They run to the player and stay with them until the event's fight is over or somebody talks to them. Where they get no farther, they stop and defend themselves. For a person, not a group |
| `Talk` | `statement` | The talk begins again at this statement (`start`), for when something has happened since. Not in a story |
| `Heal` | `person`, `share` | Gives them back this share (0.5) of their full health |
| `Recruit` | `person`, `goto` | They become an ordinary survivor and come along to see the player's home. The talk goes on at one of SurvivorCommunity's statements: `goto="scVisitGo"` is "Lead the way. I'll keep up." |
| `Buff` | `buff`, `who`, `remove` | A buff for the player or for somebody of the event |
| `Gesture` | `person`, `clips` | Plays an animation |
| `GameEvent` | `name`, `person` | Starts one of the game's own events from `gameevents.xml`, with everything those can do |
| `Ledger` | `text` | A line in the community's ledger |
| `Go`, `OpenGate`, `Steal` | | For events at a gate, see below |
| `End` | | Everybody who isn't fighting leaves |

`who`, `person` and `group` are the names from your event, `who` with commas for several, or `all`.

### Requirements

`not="true"` turns any of them around.

| `class` | Attributes | True when |
|---|---|---|
| `Random` | `chance` | by chance, 0 to 1 |
| `Follower` | `min`, `range`, `skill`, `stars`, `players` | the player has a companion (`min`: 1) within `range` meters (20), if you like with that many `stars` (1) in a `skill`: `Cardio`, `Wits`, `Fighting` or `Shooting`. `players="true"`: other players count as well (not with a `skill`) |
| `Member` | `range`, `skill`, `stars` | somebody of the community who is up and free, or on watch, is within `range` meters (20) of the player, if you like with that many `stars` in a `skill`. `person="member"` is then this one |
| `HomeQuiet` | `opens` | with `place="gate"`: a player is at home, and no attack, no fight and no blood moon is near. `opens="true"`: and somebody inside could open the gate |
| `Group` | `group`, `min`, `max`, `range` | that many of a group (or person) are there and alive. With neither `min` nor `max`: at least one. `range`: no more than that many meters away from the person the player talks to |
| `Health` | `person`, `min`, `max` | a person's health is in that range, as a share of their full health: 0 to 1 |
| `HasHome` | `named` | the player's community has a home. `named="true"`: and a name |
| `VehicleOwner` | | the vehicle of an event at one (`place`) is the player's own |
| `HomeHas` | `block` | the home has a block whose name begins like this. While everybody is too far from home to look, what was found the last time counts |
| `CanRecruit` | | the player could take somebody home right now |
| `CanReveal` | `what`, `range` | `Reveal` would find something |
| `Day`, `Gamestage` | `min`, `max` | |
| `Hour` | `from`, `to` | |
| `Biome` | `name` | the event is in one of these biomes |
| `Reputation` | `min` | GRANITE thinks at least this well of the community |
| `CVar` | `cvar`, `min`, `max`, `person` | a cvar of the player or a person is in that range. With neither `min` nor `max`: at least 1 |
| `Roll`, `Flag` | `roll`, `value`; `flag` | the same as `if`, for use with `why` and `not` |

### At the gate of a home

With `place="gate"` somebody comes to the community's home while a player is in. Such an event has a clock of its own: every night (or
whatever its `hours` are) it comes with its `chance`, whether there was an event on the road that day or not. It never comes on the day
of a blood moon or while the home is under attack.

**The gate** is found, not set: it is the door that most ways into the home lead through. A home without a door has its gate where one
walks in. If nobody can walk in, because there is only a ladder, say, the event doesn't come. `sc event gate` shows what was found.

The persons come up to the gate and stop outside, and `<on event="arrived" to="gate">` runs.

| Action | Attributes | What it does |
|---|---|---|
| `Go` | `person`, `to`, `fast` | They walk `to="inside"`, their place for the night, to the `door` from inside, or to the `gate` from outside. Once let in, they are the community's guest: the gate opens for them, and any door without a lock on, and its traps spare them |
| `OpenGate` | `seconds` | The gate swings open and stays open that long (25), if it is a door the community's people may open. A player who stands by it can shut it |
| `Steal` | `person`, `food`, `money` | When nobody looks, they go to a box in the home they can walk up to and take up to so many pieces of food, or up to so many dukes: one or the other. Never from a box with a lock on, and never weapons, tools or armor. It sets the flags `stolen` and `took_food` or `took_money`, or `caught` when a player or one of the community saw them at it, or `nothing`. Then `<on event="theft">` runs. `DropGiven` drops what they took |

Only players of the home's own community can talk to somebody at its gate. `Leave` takes a guest out by the gate first. Raiders who come in
and find nobody to fight for two minutes give it up. An event goes on for as long as a `clock` can still run, even when nobody of it is
left. A note that is found in the morning doesn't need that: see `hour` in the action `Message`.

## Stories

A story is not an encounter. It belongs to an ordinary survivor the player meets in the wild. When asked to join, they tell it first.

```xml
<sc_story name="my_story">
	<property name="chance" value="0.34" />
	<property name="attitude" value="desperate" />
	<property name="once" value="world" />

	<statement id="start" text="myStory1">
		<response text="myStoryAsk" nextstatementid="show_me" />
	</statement>
	<statement id="show_me" text="myStory2" goto="scVisitAsk" />

	<tour stop="trapSpikes" text="mySpikes" else="myNoSpikes" />
	<line statement="scVerdictYes" text="myYes" />
	<remark text="myRemark1,myRemark2" home_has="trapSpikes" />
</sc_story>
```

- `chance`: how many of the survivors players get to know have it (0.25). `attitude="desperate"`: only those who would take any home.
  `once="world"`: told a single time. `min_day`, `max_day`, `needs_home` and `enabled` work here too.
- The talk works as in an event, with rolls, flags and actions, but one that is broken off starts over the next time. A story has no
  `<person>`, `<group>` or `<on>`, and no `delay`.
- The last statement needs `goto="scVisitAsk"`. That is SurvivorCommunity's own "Show me your place first.", said in your words,
  and the ordinary talk goes on from there.
- `<line>` replaces the words of one of SurvivorCommunity's statements for this survivor, once the story is told and until they join. The
  ids are in its `Config/dialogs.xml`.
- `<tour>` is what they say on their tour of the home at a block whose name begins with `stop`. If the home has none, they say
  `else` as the tour starts.
- `<remark>` is small talk later on, once they are a member. With `home_has`, only while the home has such a block.

## Recorded voices

A recording is an `.ogg` file with the name of the text's key. Without one, the words are only shown. Put it here:

```
Mods/MyEvents/Resources/SCVoices/<voice>/<text key>.ogg
```

- **One voice for one person:** choose a name for the voice, for example `OldPreacher`, and write `voice="OldPreacher"` on the
  `<person>`. Add `sex` as well, so the voice fits.
- **For anybody:** use the names of SurvivorCommunity's voices (the folders in its `Resources/Voices`). Survivors speak with the
  voice that fits them, so each line needs a recording in every voice.

Everybody who should hear a recording needs your mod. Others see the words. A text with a name in it, such as `{community}`, is recorded
in words that do without the name.

## Your own actions and requirements in C#

Reference `SurvivorCommunity.dll` and extend `ScEventAction` or `ScEventRequirement`. The class name needs that prefix:

```csharp
using SurvivorCommunity;

public class ScEventActionDance : ScEventAction
{
    protected override string Init() { return Get("person").Length == 0 ? "person= is needed" : null; }

    public override void Perform(ScEventContext context)
    {
        foreach (EntityAlive who in context.People(Get("person"))) { /* ... */ }
    }
}
```

```xml
<action class="Dance, MyMod" person="preacher" />
```

`MyMod` is the name of your DLL. `Get`, `GetNumber` and `GetWords` read the attributes. `who`, `person` and `group` always mean people of
the event, and a name that is nobody's is reported. The context knows the player, the person they talk to, the place, the vehicle, rolls and flags,
and has `Say`, `Tell`, `Give` and `AddNote`. An error in your code is logged once and the event goes on. Code runs on the server only.

## Multiplayer

What an event gives goes to the player who earned it and to their community, whoever it came to.

The server decides everything. Players who join get the texts from the server, so **an event made of XML only has to be installed
on the server**. Recordings, and items or entities of your own, need to be on every machine as usual.
