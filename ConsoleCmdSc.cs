using System;
using System.Collections.Generic;
using UnityEngine;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// "sc" console command: status | members | day | morale N | give res N | relink | home [set] | dump | save. Round MP2: it
    /// runs on the server for every player and acts for the one who typed it (sender); the subcommands that act on the
    /// typing player's own machine (ui, portrait, voice play/stop/rescan) are also scl's (ConsoleCmdScl).
    /// </summary>
    public class ConsoleCmdSc : ConsoleCmdAbstract
    {
        public override string[] getCommands() { return new[] { "sc", "survivorcommunity" }; }
        // round TI1: traps [id|name] in the description below
        public override string getDescription() { return "SurvivorCommunity: status, members, day, morale [n | extra], give <food|meds|ammo|mats|fuel|water|luxury> <n>, value <item>, facility [list | tab | pieces] | facility level <x y z> <1-5> | facility setlevel <lounge|kitchen|infirmary|gym|range> <1-3> | facility area <lounge|kitchen|infirmary|gym|range> [show|reset] | facility latrine <dirty|clean|pits <n>> | facility infirmary [treat [reset] | dryout <id|name> [days] | patients | rounds [now]] | facility bout <id|name> | facility sparring [reset] | facility practice [<id|name> | stop [<id|name>] | reset] | facility train [stop [<id|name>]] | facility upkeep [list | pay | stop <room|water|all> | repair <room|water|all>] | facility prices, drinks [on|off], recreation [<game|pool|cards> <on|off>], lightsout [on|off], xp <id|name> <cardio|wits|fighting|shooting|spec> <n>, injure <id|name>, sick [<id|name> [days] | roll], scan, run <id|name> <res|mine|clay> | run <id|name> <recall|home|skip|offline|hurt [share]|clear [a|b|stop]|why>, runners, distress <id|name>, spawn [hostile] [male|female] [T1|T2|T3] [weapon] [weapon|meleeonly] [ranged-lead|melee-lead] [Set] (sc weapons lists them; melee|bow|firearm pick one of that family), raiders [r], weapons, loadout <id|name> [weapon] [weapon|meleeonly] [ranged-lead|melee-lead] | loadout near [r] | loadout sim [n] [hostile] [T1|T2|T3] [any], skills sim [T1|T2|T3] [n], voice [play <line> [id|name] | stop | rescan | gate | sayline [line] [seconds] | context [id|name] | who [id|name] | greet [id|name] | chatter [id|name] | taunt <event> [id|name] | callout <event> [id|name] | barks | line <words> | morale [uneasy|breaking|drop|threat] [id|name] | hello [<pool> [id|name] | back [on|off]] | opener [id|name] | bye [id|name] [say]], met [id|name] [forget | offer | away <hours>], tour, holds, spawnprobe [on | off | report], arms <id|name> [melee|ranged], look <id|name> [tone] | look sim [n] [male|female], paint <id|name> [body <id> | face <id> | tattoo <shape>[/ink] | none | roll], gear <id|name> <Set|Outfit|none> | gear sim [n] [hostile] [T1|T2|T3] [any] [male|female] | gear auto, anim <id|name>, aim [id|name], portrait <id|name|all> | portrait frame [fov dist yaw eyelift aimlift], poi [near <r> | classify <prefab> | census], outpost [list | add [row] | remove <id> | yield | pending <id> <n> | reclassify <id> | state <id> <state> | post <id> <member> | recall <member> | skip <member> | upgrade <id> | level <id> <1-3> | mode <id> <normal|quiet|push> | security <id> | attack <id> [raid] | overrun <id> | demand <id> | pay <id> | refuse <id> | repair <id>], enclave [list | info <id> | people <id> | spawn <id> | despawn <id> | standing <id> <points> | hostile <id> | kill <id> [<person id>|all] | trade <id> | release <id> | requests | request <id> [offer <resource|generator|gun|missing|infestation> [res] [size] [force] | accept | complete [points] | fail | lapse | clear | fate <alive|dead>] | siege <id> [now [force] | win | lose | clear] | refill [now] | gift <id> [give <res> [size] [force]] | barter <id> [<give> [get]] | call <id> [fighter|drop [force] [now] | cancel] | raid <id> [<outpost id> [demand|now]] | move <id> [sim|now] | join <id> [sim|now [force]] | arrivals [now] | reveal <id|all> | hide <id|all> | sim [late] | names [n] [hostile] | reseed confirm], band [list | info <id> | spawn [drifters|raiders] [trouble] | here <id> | advance <id> [hours] | kill <id> [<person id>|all] | clear <id|all> | trust <id> | roll], infest [list | info <id> | add [<x> <z>] | clear <id|all> | spread <id> | roll | reveal <id|all> | hide <id|all>], sleepers [status | scan | repair], scout <res>, barter <give> <get>, radio, restore <member>, repost <member>, stuck [list | clear | walls [meters]], route [<id|name> [x y z]], relink, vehicle [id|name], drivetest [<id|name> [meters] | stop], home [set], dump, save, sleep, downed [id|name], down <id|name>, revive <id|name>, chat [<a> <b> [force] | meet <a> <b> | gather [end] | lines [id|name]], gestures, gesture <id|name> <clip> | gesture why <id|name>, traps [id|name], craft [table | station [radius] | <id|name> [spec <Specialty> | end]], ui [reset | move], xnpc [id|name], mags [id|name [trim [confirm]]], team [id|name [auto | hurt [share]]], meds [id|name [give]], retreat [id|name | shelters [n | rescan]], saferoom [id|name], area <roam|safe> [show|reset], safe [all | clear | <id|name> [off]], trust <id|name> [forgive], recruit <id|name>, favor [pick [raiders] [1-3] | items | <id|name> roll [clear|supplies|skill|keepsake|raiders|debt|partner] [as <Specialty>] | <id|name> crew [kill|end] | keepsake [<id|name> [place|break|lose]] | debt [<id|name> [check|paid|unpaid]] | partner [<id|name> [spawn|show|tp|found|despawn|kill [her]]]], names [reload | reset | test [n] [male|female]], noise [add <n> | clear], attention <0-100>, attack [now] [size] | attack status | attack end | attack settle [held|damaged|overrun], defence [horde], siege [held|damaged|overrun], watch [list] | watch assign <post> <member> | watch relieve <post|member> | watch end <post|member> | watch rest <member> [clear] | watch place <post|member> | watch scan | watch fatigue, tower [info] | tower check [rot] | tower stamp [rot] | tower repaint [radius], bond [id|name [add <n> | set <n> | event <gift [points]|revive|bloodmoon|down|kill>] | decay], perks [id|name [apply]], stamina [id|name], party, traits [sim [n] | hidden | <id|name> [set <trait> [trait ...] [force] | add <trait> [force] | remove <trait> | reveal [trait] | conceal <trait> | steal | drink | outburst]], spec [sim [n] | <id|name> [set <Specialty> [stars] [force]]], community [list | new <name> | join <id> [player] | leave [player] | use [id] | owner <id> <player> | mode <PerPlayer|PerParty> confirm | disband <id> confirm [force]], influence [[player] <player> [add <n> | set <n>] | log [player]], mil [rep <n|+n|-n> | freeze [days|off] | clocks reset | drop <standard | supplies [resource] | weapon <1-3> | vehicle <item>> | fail | vehicles | lineup [next|reset] | voice [say <moment> [force] | contact reset] | recon [start|stop] | overwatch [send|end|lose] | armor]"; }   // round db1: disband (round db1 (review): force); round IN1: influence; round vo11: voice hello, voice opener; round LG1: recreation; round FA2a: sick, facility infirmary; round FA2b: facility infirmary patients, rounds; round FA3a: facility bout, sparring, setlevel gym|range; round FA3b: facility practice; round BX1: facility area; round AS1: facility train; round HS1: look sim; round PF1: route; round GS1: gestures, gesture; round VB1: vehicle; round RC1: run clear, run why; rounds RA1/SA1: area, safe; round FB1: facility upkeep, prices; round RD1: drivetest; round FV3: favor; round FV4: favor keepsake, favor debt; round FV5: favor pick raiders, roll raiders, crew; round FV6: favor partner; round TG1: voice bye, met, tour; round ME1: morale extra; round SP1: holds, spawnprobe; round AO1: gear auto; round MIL1: mil; round MILv: mil voice; round PT1: stuck walls; round MIL3: mil drop weapon|vehicle, mil vehicles; round VS1: mil lineup; round MIL4: mil recon, overwatch, armor; round MILVO: voice callout
        public override string getHelp() { return getDescription(); }

        /// <summary>
        /// One line of the command's answer: to whoever ran it (the F1 console, telnet, the web console), and (round 29b) into
        /// the log file, "[SC console] ...", so a result can be read from Player.log afterwards. The log copy goes through
        /// Log.WriteLine, vanilla's log-only path (the "GamePref." lines, getsandboxoptions' LogOnly): it writes the file but
        /// raises no log callback, so the F1 console - which shows every Log.Out line through Log.LogCallbacks - and a
        /// dedicated server's telnet log feed do not show the line twice.
        /// </summary>
        internal static void Output(string s)      // round MP2: internal - scl (ConsoleCmdScl) answers through it too
        {
            SingletonMonoBehaviour<SdtdConsole>.Instance.Output(s);
            ToLog(s);
        }

        internal static void ToLog(string s)
        {
            try { Log.WriteLine("[SC console] " + s); }
            catch (Exception) { }   // never let the log copy cost the answer
        }

        /// <summary>
        /// Round MP2 (multiplayer): the player who typed the command, for every player-bound subcommand (where you stand, what
        /// you are near, who acts). sc is no client command, so a client's sc runs here on the server (vanilla sends it with the
        /// client's ClientInfo) and its answer goes back to that client's console. It used to act with ScCommunity.LocalPlayer:
        /// the host's own player on a listen host, nobody on a dedicated server. Null with no player: telnet, the web console,
        /// a dedicated server's own console - the subcommands keep their old "no player" answers there. Set for one Execute
        /// (main thread).
        /// </summary>
        private static EntityPlayer sender;
        /// <summary>Round MP2: sc came from a remote client (its machine-local subcommands answer "use scl ...").</summary>
        private static bool senderRemote;
        /// <summary>Round MP2 (review radials NIT 4): the command the shared subcommands' usage lines name - "scl" while scl runs them.</summary>
        private static string cmdName = "sc";

        /// <summary>Round MP2: the sender (see sender).</summary>
        private static EntityPlayer Me { get { return sender; } }
        /// <summary>Round FV6: the sender for another file's subcommand (sc favor partner ... tp).</summary>
        internal static EntityPlayer Typing { get { return sender; } }

        /// <summary>
        /// Round MP2: the player behind a console call - a remote client's own player (its ClientInfo's entity), else this
        /// machine's (single player, the host's own console; telnet on a listen host, as before), else null.
        /// </summary>
        private static EntityPlayer ResolveSender(CommandSenderInfo info, out bool remote)
        {
            remote = false;
            try
            {
                ClientInfo ci = info.RemoteClientInfo;
                if (ci != null)
                {
                    remote = true;
                    return ScPlayers.ByEntity(ci.entityId);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("console-sender", e);
            }
            return ScCommunity.LocalPlayer;
        }

        /// <summary>
        /// Round MP2: a subcommand that acts on the typing player's own machine (its windows, its portraits, its audio) asked
        /// from a client: it would run here on the server. True (and the hint printed) when so.
        /// </summary>
        private static bool ClientLocalOnly(string what)
        {
            if (!senderRemote) return false;
            Output("[SC] sc " + what + " runs on the server, not in your game: type scl " + what + " instead (scl acts on your own game, any player may use it)");
            return true;
        }

        // ---- round MP6 (core): several communities ----

        /// <summary>Round MP6 (core): this console session's key for "sc community use": the typing player's platform id, "" with none.</summary>
        private static string ConsoleKey()
        {
            return sender != null ? ScPlayers.IdOf(sender) : "";
        }

        /// <summary>
        /// Round MP6 (core): the community a console command acts in - the one "sc community use" named for this console session
        /// (while it exists), else the sender's own, else community 0 (telnet, the web console, a dedicated server's own console).
        /// </summary>
        private static int ConsoleCommunity()
        {
            int c;
            var use = ScRegistry.WorldState.ConsoleUse;
            if (use.Count > 0 && use.TryGetValue(ConsoleKey(), out c) && ScCommunities.ById(c) != null) return c;
            return sender != null ? ScPlayers.CommunityOf(sender) : ScPlayers.SharedCommunity;
        }

        /// <summary>
        /// Round MP6 (core): "sc community" (admin-only, as all of sc): list | new &lt;name&gt; | join &lt;id&gt; [player] | leave [player] |
        /// use [id]. Membership is the server's map by platform id (saved); anyone not in it is in community 0. A player who
        /// changes community leaves their followers to the community they belong to. "use" makes this console session act in a
        /// community (until the world closes; "use" alone goes back to the sender's own).
        /// Round MP7 (core): list shows the mode (the save's and the config's) and marks personal records and retired ids; join and
        /// leave go through ScMembership.Move (a personal record merges into the community joined; leave is community 0 in Shared
        /// mode, a fresh personal record otherwise; an owner's leave is refused in PerPlayer/PerParty); owner &lt;id&gt; &lt;player&gt; hands a
        /// community over; mode &lt;PerPlayer|PerParty&gt; confirm is the one-time switch of a save from before MP7.
        /// </summary>
        private static void CommunityCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] the community data is not loaded here (sc community runs on the server)"); return; }
            string verb = p.Count > 1 ? p[1].ToLowerInvariant() : "list";
            switch (verb)
            {
                case "list":
                {
                    ScWorldState ws = ScRegistry.WorldState;
                    bool separate = ScMembership.Separate;
                    Output("[SC] " + ScCommunities.Count + " communit" + (ScCommunities.Count == 1 ? "y" : "ies") + " (" + ws.Membership.Count
                           + (separate ? " player(s) recorded; a player in none has their own relations, marked personal"
                                       : " player(s) recorded outside community 0; everyone else is in community 0")
                           + "); this command acts in " + ScRegistry.Current.Label);
                    Output("[SC] " + ScMembership.ModeLine());       // round MP7 (core)
                    // round MP7 (core review): n6 - the playerless consoles act in community 0, which is one player's in PerPlayer/PerParty
                    if (separate && sender == null && !ScRegistry.WorldState.ConsoleUse.ContainsKey(""))
                        Output("[SC] note: telnet, the web console and the server's own console act in community 0 - here a player's own; sc community use <id> picks another");
                    foreach (CommunityState cs in ScCommunities.All)
                    {
                        Community c = cs.Community;
                        var names = new List<string>();
                        foreach (EntityPlayer pl in ScPlayers.All)
                            if (pl != null && ScPlayers.CommunityOf(pl) == cs.Id) names.Add(pl.PlayerDisplayName);
                        int recorded = 0;
                        foreach (int v in ws.Membership.Values) if (v == cs.Id) recorded++;
                        Output("[SC]   " + cs.Id + ": " + (cs.Personal ? "[personal] " : "") + (string.IsNullOrEmpty(c.Name) ? "(no name)" : c.Name)
                               + " - owner " + (string.IsNullOrEmpty(c.Owner) && string.IsNullOrEmpty(c.OwnerId) ? "none" : (c.Owner.Length > 0 ? c.Owner : "?") + (c.OwnerId.Length > 0 ? " (" + c.OwnerId + ")" : ""))
                               + ", " + cs.Members.Count + " member(s), " + cs.Outposts.Count + " outpost(s), " + (c.HasHome ? "home " + c.Home : "no home")
                               + ", " + cs.Prospects.Count + " favor(s), " + cs.EncRequests.Count + " request(s)"            // round MP7 (core)
                               + ", day " + c.LastDay + (cs.Id == ScPlayers.SharedCommunity && !separate ? "" : ", " + recorded + " player(s) recorded")
                               + ", online: " + (names.Count > 0 ? string.Join(", ", names.ToArray()) : "nobody"));
                    }
                    // round MP7 (core): retired records (personal records merged into the community their player joined)
                    if (ws.Retired.Count > 0)
                    {
                        var ids = new List<string>();
                        foreach (int rid in ws.Retired) ids.Add(rid.ToString());
                        Output("[SC]   retired (merged; ids stay taken): " + string.Join(", ", ids.ToArray()));
                    }
                    if (separate) Output("[SC] founded communities: " + ScMembership.FoundedCount() + (ScConfig.MaxCommunities > 0 ? " of at most " + ScConfig.MaxCommunities : " (no limit)"));
                    if (ScRegistry.UnscopedReads > 0)
                        Output("[SC] unscoped reads of the community seen so far: " + ScRegistry.UnscopedReads + " (each distinct one is in the log, \"[MP6 scope]\")");
                    // round MP6 (core fix): a listen host's, which take the host's community (review C-m6)
                    if (ScRegistry.UnscopedHostReads > 0)
                        Output("[SC] unscoped reads on this listen host while clients were connected (the host's community assumed): " + ScRegistry.UnscopedHostReads
                               + (ScConfig.Verbose ? " (each distinct one is in the log, \"[MP6 scope]\")" : " (DebugLogging on logs where they come from)"));
                    break;
                }
                case "new":
                {
                    string name = p.Count > 2 ? string.Join(" ", p.GetRange(2, p.Count - 2).ToArray()).Trim() : "";
                    if (name.Length == 0) { Output("[SC] usage: sc community new <name> - the new community's owner is you (none from telnet)"); return; }
                    string ownerId = sender != null ? ScPlayers.IdOf(sender) : "";
                    // round MP7 (core): PerPlayer/PerParty - an owner is always in their own community: one who owns a founded community
                    // already hands that over first; else they are moved into the new one (their own relations merge)
                    bool separate = ScMembership.Separate;
                    if (separate && ownerId.Length > 0)
                    {
                        CommunityState mine = ScCommunities.ById(ScPlayers.CommunityOfId(ownerId));
                        if (mine != null && !mine.Personal && ScMembership.IsOwner(mine, ownerId, sender.PlayerDisplayName))
                        {
                            Output("[SC] refused: you own " + mine.Label + " - an owner is always in their own community. Hand it over first (sc community owner "
                                   + mine.Id + " <player>), or make the new one from telnet or the server's console (no owner)");
                            return;
                        }
                    }
                    if (separate && ScConfig.MaxCommunities > 0 && ScMembership.FoundedCount() >= ScConfig.MaxCommunities)
                        Output("[SC] note: this makes more founded communities than MaxCommunities (" + ScConfig.MaxCommunities + ") - an admin's new one is not refused");
                    CommunityState cs = ScCommunities.Create(name, ownerId, sender != null ? sender.PlayerDisplayName : "");
                    ScMembership.LockMode();                         // round MP7 (core): a community record started
                    ScRegistry.SaveAtomic();
                    ScLog.Out("community " + cs.Id + " (" + name + ") created" + (ownerId.Length > 0 ? " - owner " + sender.PlayerDisplayName : " - no owner"));
                    if (separate && ownerId.Length > 0)
                    {
                        ScMembership.MoveResult mr = ScMembership.Move(ownerId, cs.Id, ScMembership.ByAdmin, sender.PlayerDisplayName);
                        // round MP7 (core review): n8 - an owner who could not be moved in is not left owning it (an owner is always in their own)
                        if (!mr.Ok) { cs.Community.OwnerId = ""; cs.Community.Owner = ""; ScRegistry.SaveAtomic(); }
                        Output("[SC] " + cs.Label + " created, " + (mr.Ok ? "owner " + sender.PlayerDisplayName + ", who is in it now" + (mr.Merged ? " (their own relations merged into it)" : "")
                               : "with no owner - moving you in failed: " + ScActions.Localize(mr.Error)) + ". sc community join " + cs.Id + " [player] moves another player in.");
                        break;
                    }
                    Output("[SC] " + cs.Label + " created, owner " + (sender != null ? sender.PlayerDisplayName : "none")
                           + ". Nobody is in it yet: sc community join " + cs.Id + " [player] moves a player in.");
                    break;
                }
                case "join":
                case "leave":
                {
                    bool join = verb == "join";
                    int cid = ScPlayers.NoCommunity;
                    if (join && (p.Count < 3 || !int.TryParse(p[2], out cid))) { Output("[SC] usage: sc community join <id> [player] (sc community list shows the ids)"); return; }
                    if (join && ScCommunities.ById(cid) == null) { Output("[SC] there is no community " + cid + " (sc community list)"); return; }
                    string arg = join ? (p.Count > 3 ? string.Join(" ", p.GetRange(3, p.Count - 3).ToArray()) : "") : (p.Count > 2 ? string.Join(" ", p.GetRange(2, p.Count - 2).ToArray()) : "");
                    string pid, who;
                    if (!CommunityPlayer(arg, out pid, out who))
                    {
                        Output("[SC] usage: sc community " + (join ? "join <id> [player]" : "leave [player]") + " - the player: a name or entity id of someone online, or a platform id (Steam_..., EOS_...); none: you");
                        return;
                    }
                    // round MP7 (core): the one move function (ScMembership.Move): talk holds and shifts end, the old community's requests
                    // pass to another of its players online (else withdrawn), followers go home to it, a personal record merges into the
                    // community joined, leave is community 0 (Shared) or a fresh personal record (PerPlayer/PerParty)
                    // round MP7 (part AP): Move records an admin's join as such (ScJoins.Noted) - never undone by an ally or party change;
                    // an admin's leave opts the player out of the community left (the allies reconcile does not pull them back in)
                    ScMembership.MoveResult r = ScMembership.Move(pid, cid, ScMembership.ByAdmin, who);
                    if (!r.Ok) { Output("[SC] " + ScActions.Localize(r.Error)); return; }
                    CommunityState from = ScCommunities.ById(r.From), to = ScCommunities.ById(r.To);
                    Output("[SC] " + who + " is now in " + (to != null ? to.Label + (to.Personal ? " (their own relations)" : "") : "no community")
                           + " (was " + (from != null ? from.Label : (r.Merged ? "their own relations, now merged" : "in no community")) + ")"
                           + (r.Followers > 0 ? "; their " + r.Followers + " follower(s) stay members of " + (from != null ? from.Label : "it") + " and go home to it" : "")
                           + (r.HandedOver > 0 ? "; " + r.HandedOver + " enclave request(s) they had taken on passed to another player of it" : "")
                           + (r.Withdrawn > 0 ? "; " + r.Withdrawn + " enclave request(s) they had taken on withdrawn (nobody else of it online)" : "")
                           + (r.FavoursClosed > 0 ? "; " + r.FavoursClosed + " favor quest(s) closed in their journal (the favors stay " + (from != null ? from.Label : "its") + "'s)" : "")
                           + (r.Merged ? "; merged: " + r.MergeNote : "")
                           + (r.Copied ? "; " + ScMembership.CopyNote(r) : "")         // round en1: a leaver keeps a copy
                           + (r.Forgiven && to != null ? "; " + to.Label + "'s grudge against them dropped" : "")
                           + ". A client receives the new community's copy within a second.");
                    break;
                }
                case "owner":
                {
                    // round MP7 (core), decision 10: an admin hands a community over (an owner who never returns has no other fix)
                    int cid;
                    if (p.Count < 4 || !int.TryParse(p[2], out cid)) { Output("[SC] usage: sc community owner <id> <player> - the player: a name or entity id of someone online, or a platform id"); return; }
                    CommunityState cs = ScCommunities.ById(cid);
                    if (cs == null) { Output("[SC] there is no community " + cid + " (sc community list)"); return; }
                    string pid, who;
                    if (!CommunityPlayer(string.Join(" ", p.GetRange(3, p.Count - 3).ToArray()), out pid, out who)) { Output("[SC] usage: sc community owner <id> <player> - no such player"); return; }
                    bool ok;
                    Output("[SC] " + ScMembership.SetOwner(cs, pid, who, out ok));
                    break;
                }
                case "mode":
                {
                    // round MP7 (core), decision 2: the one-time switch of a save from before MP7
                    ScCommunityMode to;
                    if (p.Count < 3 || !ScMembership.TryParseMode(p[2], out to))
                    {
                        Output("[SC] " + ScMembership.ModeLine());
                        Output("[SC] usage: sc community mode <PerPlayer|PerParty> confirm - once, on a save from before MP7 (Shared): community 0 and every made community keep their owners and players; everyone else gets their own relations");
                        return;
                    }
                    if (p.Count < 4 || !p[3].Equals("confirm", StringComparison.OrdinalIgnoreCase))
                    {
                        Output("[SC] " + ScMembership.ModeLine());
                        Output("[SC] this switches the save to " + ScMembership.ModeName(to) + " for good: add confirm (sc community mode " + ScMembership.ModeName(to) + " confirm)");
                        return;
                    }
                    bool ok;
                    foreach (string line in ScMembership.SwitchMode(to, out ok)) Output("[SC] " + line);
                    break;
                }
                case "disband":
                {
                    // round db1: an admin disbands a community (its owner has the window's Disband community) - without confirm, what it does.
                    // round db1 (review): the user's decision 1 - refused while a member is away (named, with why); confirm force goes
                    // anyway, and the members away go with no body and the items they were handed are lost (listed)
                    int cid;
                    if (p.Count < 3 || !int.TryParse(p[2], out cid))
                    {
                        Output("[SC] usage: sc community disband <id> confirm [force] - its members go back to the wild, its outposts are abandoned, its stockpile is lost and its home cleared; its storage boxes keep their items and its players keep its relations. Every member must be home with her body loaded; force goes anyway (the ones away are gone with the items they were handed)");
                        return;
                    }
                    CommunityState cs = ScCommunities.ById(cid);
                    if (cs == null) { Output("[SC] there is no community " + cid + " (sc community list)"); return; }
                    bool confirm = p.Count >= 4 && p[3].Equals("confirm", StringComparison.OrdinalIgnoreCase);
                    bool force = confirm && p.Count >= 5 && p[4].Equals("force", StringComparison.OrdinalIgnoreCase);
                    string why = ScMembership.WhyNotDisband(cs, true);
                    if (why != null) { Output("[SC] refused: " + ScActions.Localize(why)); return; }
                    List<string> away = ScMembership.AwayLines(cs);
                    if (!confirm)
                    {
                        bool sep = ScMembership.Separate;
                        // round IN1: and the Influence its players hold with it (round IN1 (review): Shared 1+ players take theirs along)
                        int inflHeld = ScInfluence.Total(cs);
                        Output("[SC] " + cs.Label + " (" + ScMembership.Whose(cs) + "): " + cs.Members.Count + " member(s) go back to the wild, " + cs.Outposts.Count
                               + " outpost(s) are abandoned, its stockpile is lost and its home cleared; its storage boxes keep their items. "
                               + (inflHeld > 0 ? "Its players' " + inflHeld + " Influence with it " + (!sep && cs.Id != ScPlayers.SharedCommunity ? "goes with them into community 0. " : "is lost. ") : "")
                               + (sep ? "Each of its " + ScMembership.DisbandPlayers(cs).Count + " player(s) gets their own relations with a copy of its relations."
                                  : cs.Id == ScPlayers.SharedCommunity ? "It resets in place: its players stay in it, with its relations."
                                  : "Its players go to community 0, with its relations merged into community 0's."));
                        if (away.Count > 0)
                        {
                            Output("[SC] " + away.Count + " member(s) away - call them home first (confirm is refused until they are), or confirm force: they go with no body to meet again and the items they were handed are lost:");
                            foreach (string line in away) Output("[SC]   " + line);
                        }
                        Output("[SC] this cannot be undone: add confirm (sc community disband " + cid + " confirm" + (away.Count > 0 ? " force" : "") + ")");
                        return;
                    }
                    if (away.Count > 0 && !force)
                    {
                        Output("[SC] refused: " + away.Count + " member(s) away - call them home first, or add force (sc community disband " + cid + " confirm force): they go with no body to meet again and the items they were handed are lost:");
                        foreach (string line in away) Output("[SC]   " + line);
                        return;
                    }
                    ScMembership.DisbandResult r = ScMembership.Disband(cs, sender != null ? sender.PlayerDisplayName ?? "" : "", force);
                    if (!r.Ok)
                    {
                        Output("[SC] " + ScActions.Localize(r.Error) + (r.MembersLeft > 0 ? " (" + r.MembersLeft + " member(s) could not leave)" : "")
                               + (r.OutpostsLeft > 0 ? " (" + r.OutpostsLeft + " outpost(s) still held)" : ""));
                        return;
                    }
                    if (r.Away.Count > 0)
                    {
                        Output("[SC] forced: " + r.Away.Count + " member(s) were away - gone with no body to meet again, and the items they were handed are lost:");
                        foreach (string line in r.Away) Output("[SC]   " + line);
                    }
                    Output("[SC] " + r.Label + " disbanded (" + r.How + "): " + r.Members + " member(s) back to the wild, " + r.Outposts + " outpost(s) abandoned, "
                           + r.StockLost + " stockpile unit(s) lost; " + (r.InfluenceLost > 0 ? r.InfluenceLost + " Influence lost; " : "")     // round IN1
                           + (r.InfluenceMoved > 0 ? r.InfluenceMoved + " Influence taken into community 0 by its players; " : "")             // round IN1 (review)
                           + r.Players + " player(s)" + (r.Records > 0 ? ", " + r.Records + " given their own relations" : "")
                           + "; " + r.RequestsMoved + " request(s) and " + r.FavoursMoved + " favor(s) passed on or kept, " + (r.RequestsWithdrawn + r.RequestsClosed)
                           + " request(s) closed, " + r.FavoursDropped + " favor(s) dropped"
                           + (r.OwnerOptOuts > 0 ? "; its owner stays out of " + r.OwnerOptOuts + " ally's or party's communit" + (r.OwnerOptOuts == 1 ? "y" : "ies") : "")
                           + ". The log line has the details.");
                    if (r.Warning.Length > 0) Output("[SC] warning: " + ScActions.Localize(r.Warning));
                    break;
                }
                case "use":
                {
                    string key = ConsoleKey();
                    int cid;
                    if (p.Count < 3 || p[2].Equals("none", StringComparison.OrdinalIgnoreCase))
                    {
                        ScRegistry.WorldState.ConsoleUse.Remove(key);
                        Output("[SC] this console acts in " + (sender != null ? "your own community (" + ScCommunities.OrNone(ScPlayers.CommunityOf(sender)).Label + ")" : "community 0") + " again");
                        return;
                    }
                    if (!int.TryParse(p[2], out cid) || ScCommunities.ById(cid) == null) { Output("[SC] usage: sc community use <id> | none - there is no community " + p[2]); return; }
                    ScRegistry.WorldState.ConsoleUse[key] = cid;
                    // round MP6 (core fix): the playerless consoles share one setting (review C-n4) - said, so an admin is not surprised
                    Output("[SC] this console now acts in " + ScCommunities.ById(cid).Label + " (until the world closes; sc community use none goes back)"
                           + (key.Length == 0 ? ". Telnet, the web console and the server's own console share this setting: it applies to all three" : ""));
                    break;
                }
                default:
                    // round db1: disband
                    Output("[SC] usage: sc community [list | new <name> | join <id> [player] | leave [player] | use [id|none] | owner <id> <player> | mode <PerPlayer|PerParty> confirm | disband <id> confirm [force]]");
                    break;
            }
        }

        /// <summary>
        /// Round MP6 (core): the player "sc community join/leave" moves - "" the sender; an entity id or a name of someone online
        /// (exact, else the only one whose name contains it); else a platform id (Steam_..., EOS_...: a player offline).
        /// </summary>
        private static bool CommunityPlayer(string arg, out string pid, out string who)
        {
            pid = ""; who = "";
            arg = (arg ?? "").Trim();
            if (arg.Length == 0)
            {
                if (sender == null) return false;
                pid = ScPlayers.IdOf(sender);
                who = sender.PlayerDisplayName;
                return pid.Length > 0;
            }
            EntityPlayer found = null;
            int eid;
            if (int.TryParse(arg, out eid)) found = ScPlayers.ByEntity(eid);
            if (found == null)
            {
                EntityPlayer partial = null;
                int partials = 0;
                foreach (EntityPlayer pl in ScPlayers.All)
                {
                    if (pl == null || pl.PlayerDisplayName == null) continue;
                    if (string.Equals(pl.PlayerDisplayName, arg, StringComparison.OrdinalIgnoreCase)) { found = pl; break; }
                    if (pl.PlayerDisplayName.IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0) { partial = pl; partials++; }
                }
                if (found == null && partials == 1) found = partial;
            }
            if (found != null)
            {
                pid = ScPlayers.IdOf(found);
                who = found.PlayerDisplayName;
                return pid.Length > 0;
            }
            PlatformUserIdentifierAbs uid;
            if (arg.IndexOf('_') > 0 && PlatformUserIdentifierAbs.TryFromCombinedString(arg, out uid) && uid != null)
            {
                pid = uid.CombinedString ?? arg;
                who = pid;
                return pid.Length > 0;
            }
            return false;
        }

        // ---- round IN1: Influence ----

        /// <summary>
        /// Round IN1: "sc influence" (admin, as all of sc) - the console's community's balances (sc community use scoping, as every sc
        /// command: else the sender's own, else community 0); "sc influence [player] &lt;player&gt;" - what they spend from now and every
        /// community's entry for them; "... add &lt;n&gt;" / "set &lt;n&gt;" - change it (in the community this console uses when "sc community use"
        /// named one, else where they are; round IN1 (review): a player not in that community has only their kept entry changed, no grant,
        /// never its pool - none there: refused); "log [player]" - this session's changes. Round IN1 (review): the words are
        /// ScInfluence.ParseCommand's ("player" first addresses a player named log or list), the player ScInfluence.FindPlayer's (an exact
        /// name beats a part of one; a platform id only when the server knows it). Round IN5: "kills [class]" - ScInfluenceKills.ConsoleLines.
        /// </summary>
        private static void InfluenceCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] the community data is not loaded here (sc influence runs on the server)"); return; }
            const string usage = "[SC] usage: sc influence [list] | sc influence [player] <player> [add <n> | set <n>] | sc influence log [player] | sc influence kills [class] - the player: a name or entity id online, the name of a player with a balance, or a platform id the server knows (Steam_..., EOS_...); \"player\" first names a player called log, list or kills";
            // round IN5: "sc influence kills [class]" - what special kills pay (InfluenceKills as read, each entry's classes here), or what one
            // class pays and why ("player kills" names a player called kills)
            if (p.Count >= 2 && p[1].Equals("kills", StringComparison.OrdinalIgnoreCase) && p.Count <= 3)
            {
                foreach (string line in ScInfluenceKills.ConsoleLines(p.Count == 3 ? p[2] : null)) Output("[SC] " + line);
                return;
            }
            string verb, arg, pid, who;
            bool set;
            long n;
            if (!ScInfluence.ParseCommand(p, out verb, out arg, out set, out n)) { Output(usage); return; }
            if (verb == "list")
            {
                foreach (string line in ScInfluence.ListLines(ScRegistry.Current)) Output("[SC] " + line);
                return;
            }
            if (verb == "log")
            {
                pid = null;
                if (arg.Length > 0 && !ScInfluence.FindPlayer(arg, sender, out pid, out who)) { Output("[SC] no such player: " + arg + " (a name or entity id online, the name of a player with a balance, or a platform id the server knows)"); return; }
                foreach (string line in ScInfluence.LogLines(pid, pid == null ? ScRegistry.Current : null)) Output("[SC] " + line);
                return;
            }
            if (!ScInfluence.FindPlayer(arg, sender, out pid, out who)) { Output("[SC] no such player: " + arg); Output(usage); return; }
            if (verb == "show")
            {
                foreach (string line in ScInfluence.PlayerLines(pid)) Output("[SC] " + line);
                return;
            }
            // where: the community this console uses when "sc community use" named one (an admin's explicit scope), else where they are
            int used;
            var use = ScRegistry.WorldState.ConsoleUse;
            CommunityState cs = use.TryGetValue(ConsoleKey(), out used) && ScCommunities.ById(used) != null ? ScCommunities.ById(used) : ScInfluence.Locate(pid, true);
            if (cs == null) { Output("[SC] " + (who.Length > 0 ? who : pid) + " is in no community now - sc community use <id> picks the community whose entry to change"); return; }
            Output("[SC] " + ScInfluence.AdminChange(cs, pid, set, n));
        }

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            // round 29b: which command the [SC console] lines below answer, and when (the log-only lines carry no timestamp)
            ToLog("> sc " + (_params != null ? string.Join(" ", _params.ToArray()) : "") + " (" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + ")");
            // round MP2: resolved once - the player who typed it (see sender)
            sender = ResolveSender(_senderInfo, out senderRemote);
            if (senderRemote) ToLog("  (from " + (sender != null ? sender.PlayerDisplayName + ", entity " + sender.entityId : "a remote client with no player in the world") + ")");
            // round MP2 (review radials NIT 5): said to the admin too - the subcommands that need a player answer as on a server's own console
            if (senderRemote && sender == null) Output("[SC] (you have no player in the world yet: subcommands that act for a player answer as on the server's own console)");
            // round MP6 (core): the command acts in the sender's community - or the one "sc community use <id>" named for this console
            // (telnet, the web console and a dedicated server's own console: community 0 unless so named)
            int scope = ConsoleCommunity();
            if (ScCommunities.Count > 1) ToLog("  (in " + ScCommunities.OrNone(scope).Label + ")");     // round MP7 (core): none is not community 0
            try
            {
                using ScScope inScope = ScRegistry.Use(scope);     // round MP6 (core): ends with this block, an exception included
                string sub = _params.Count > 0 ? _params[0].ToLowerInvariant() : "status";
                switch (sub)
                {
                    case "community": case "communities": CommunityCmd(_params); break;   // round MP6 (core): list | new | join | leave | use
                    case "status": Status(); break;
                    case "members": MembersCmd(); break;
                    case "day": Day(); break;
                    case "morale": Morale(_params); break;
                    case "give": Give(_params); break;
                    case "value": ValueCmd(_params); break;            // round pv1: value <item> - its packing points a piece, old and new [READ]
                    case "facility": case "facilities": FacilityCmd(_params); break;
                    case "drinks": DrinksCmd(_params); break;
                    case "recreation": RecreationCmd(_params); break;      // round LG1
                    case "feast": FeastCmd(_params); break;            // round fd1
                    case "ration": case "rationing": RationCmd(_params); break;
                    case "farmboost": FarmBoostCmd(_params); break;    // round FB3
                    case "xp": Xp(_params); break;
                    case "injure": Injure(_params); break;
#if SC_V34
                    case "sick": SickCmd(_params); break;              // round FA2a: latrine sickness
#endif
                    case "scan": Scan(); break;
                    case "settled": SettledCmd(_params); break;      // round MP0.1 [READ]
                    case "run": Run(_params); break;
                    case "runners": RunnersCmd(); break;
                    case "distress": Distress(_params); break;
                    case "spawn": Spawn(_params); break;
                    case "recruit": RecruitCmd(_params); break;
                    // round FV3: favor [pick [1-3] | items | <id|name> roll [clear|supplies|skill] [as <Specialty>]].
                    // Round FV4: favor keepsake|debt. Round FV5: pick raiders [1-3], roll raiders, <id|name> crew
                    // [kill|end]. Round FV6: favor partner
                    case "favor": case "favors": ScFavorRoll.ConsoleCmd(_params, Output); break;
                    case "weapons":
                        // one catalogue since M10: survivors and raiders roll their pair from the same vanilla weapons
                        Output("[SC] weapons (XnpcWeapons, survivors and raiders): " + string.Join(", ", ScLoadout.Tokens().ToArray()));
                        Output("[SC] survivors: a firearm at " + (100f * ScConfig.SurvivorFirearmChance).ToString("0") + "% of ranged weapons; raiders: the ranged weapon at "
                               + (100f * ScConfig.RaiderRangedShareFor(0)).ToString("0") + "/" + (100f * ScConfig.RaiderRangedShareFor(1)).ToString("0") + "/"
                               + (100f * ScConfig.RaiderRangedShareFor(2)).ToString("0") + "% lead with it (T1/T2/T3, the rest melee-lead; all carry both), a firearm at "
                               + (100f * ScConfig.RaiderFirearmChance).ToString("0") + "%, " + ScConfig.RaiderSpawnAmmo + " rounds / " + ScConfig.RaiderSpawnArrows + " arrows, never resupplied");
                        Output("[SC] Locked & Loaded magazines: " + ScMags.State + (ScMags.Active ? " - a gun that takes magazines starts with its tier's (T1/T2/T3: "
                               + ScMags.TierMagazines(1) + "/" + ScMags.TierMagazines(2) + "/" + ScMags.TierMagazines(3) + ") instead of loose rounds" : ""));
                        break;
                    case "raiders": RaidersCmd(_params); break;
                    case "loadout": LoadoutCmd(_params); break;
                    case "skills": SkillsCmd(_params); break;
                    case "voice": VoiceCmd(_params); break;
                    case "met": MetCmd(_params); break;                       // round TG1: who has met whom (ScMet)
                    case "tour": Output("[SC] tour: " + ScTour.Status()); break;   // round TG1: the base tours (ScTour)
                    case "arms": ArmsCmd(_params); break;
                    case "look": LookCmd(_params); break;
                    case "paint": PaintCmd(_params); break;
                    case "gear": Gear(_params); break;
                    case "anim": Anim(_params); break;
                    case "aim": AimCmd(_params); break;
                    case "portrait": if (!ClientLocalOnly(string.Join(" ", _params.ToArray()))) PortraitCmd(_params); break;   // round MP2: a client's own game: scl portrait
                    case "poi": PoiCmd(_params); break;
                    case "outpost": case "outposts": OutpostCmd(_params); break;
                    case "enclave": case "enclaves": EnclaveCmd(_params); break;
                    case "band": case "bands": BandCmd(_params); break;
                    case "event": case "events": EventCmd(_params); break;       // round EV1
                    case "infest": case "infestation": case "infestations": InfestCmd(_params); break;
                    case "sleepers": case "sleeper": SleepersCmd(_params); break;
#if SC_V34
                    case "radio": if (!HandheldCmd(_params)) RadioCmd(); break;   // R2: radio [give <member> | talk <member> <moment> | attacked <member> [force] (29b) | horde <moment> [side] [member] [force] (vo4) | enc <moment> [id] [force] (m1v)]
#else
                    case "radio": RadioCmd(); break;
#endif
                    case "restore":
                    {
                        // a resident whose body is gone (or just unloaded - the console does not wait for the check)
                        Member m = _params.Count > 1 ? FindMember(_params[1]) : null;
                        if (m == null) { Output("[SC] usage: sc restore <member id|name> - respawns a resident whose entity is gone, at their post"); break; }
                        string err;
                        bool ok = ScMissing.Restore(m, Me, true, out err);   // round MP2: the sender
                        Output("[SC] " + (ok ? m.Name + " is back at the post as entity " + m.Id : "refused: " + Localization.Get(err ?? "scInternal")));
                        break;
                    }
                    case "barter":
                    {
                        Resource give, get;
                        if (_params.Count < 3 || !ScNames.TryResource(_params[1], out give) || !ScNames.TryResource(_params[2], out get)) { Output("[SC] sc barter <give> <get> (ignores the once-a-day wait)"); break; }
                        ScRegistry.Community.RadioNextBarterDay = 0;
                        string msg;
                        bool ok = ScBarter.Trade(give, get, Me, out msg);   // round MP5 (part R): the sender (ScBarter.Trade takes any player; their radio station counts)
                        Output("[SC] " + (ok ? "" : "refused: ") + msg);
                        break;
                    }
                    case "scout":
                    {
                        Resource r;
                        if (_params.Count < 2 || !ScNames.TryResource(_params[1], out r)) { Output("[SC] sc scout <food|meds|ammo|mats|fuel> (ignores the once-a-day wait)"); break; }
                        ScRegistry.Community.RadioNextScoutDay = 0;
                        string msg;
                        bool ok = ScScouting.Scout(r, Me, out msg);   // round MP5 (part R): the sender (ScScouting.Scout takes any player)
                        Output("[SC] " + (ok ? "" : "refused: ") + msg);
                        break;
                    }
                    case "noise": NoiseCmd(_params); break;
                    case "attention": AttentionCmd(_params); break;
                    case "attack": AttackCmd(_params); break;
                    case "defence":
                    case "defense": DefenceCmd(_params); break;
                    case "siege": SiegeCmd(_params); break;
                    case "watch": WatchCmd(_params); break;
                    case "lightsout": ScLightsOut.ConsoleCmd(_params, Output, Me); break;   // round m1f (BD1): lightsout [on|off]; round MP2 (review radials MINOR 3): for the sender
                    case "tower": TowerCmd(_params); break;
                    case "relink": Relink(); break;
                    case "holds": ScNpcHold.Report(Output); break;               // round SP1: holds [READ] - survivors' areas kept loaded, home holds, remote players
                    case "spawnprobe": ScSpawnProbe.ConsoleCmd(_params, Output); break;   // round SP1: spawnprobe on | off | report - entity build timing (session only)
                    case "repost": RepostCmd(_params); break;
                    case "stuck": StuckCmd(_params); break;                      // round nv1 (review): m1 - stuck [list | clear] - the remembered gaps; round PT1: walls
                    case "xnpc": XnpcCmd(_params); break;
                    case "team": TeamCmd(_params); break;                        // round tm1: team [id|name [auto | hurt [share]]] - F, T, the verdict and what was counted
                    case "meds": ScMedic.ConsoleCmd(_params, Output); break;     // round md1: meds [id|name [give]] - members' medical restock from the stockpile
                    case "retreat": ScRetreat.ConsoleCmd(_params, Output); break;   // round rt1: retreat [id|name | shelters [n | rescan]] - hurt members shelter / kite (k5)
                    case "saferoom": ScSafeRoom.ConsoleCmd(_params, Output); break;   // round hr1: saferoom [id|name] - is she in a safe room to heal (the fill, the enemies)
                    // rounds RA1/SA1: area <roam|safe> [show|reset] - the community's roam and safe boxes
                    case "area": AreaCmd(_params); break;
                    // round SA1: safe [all | clear | <id|name> [off]] - the safe area order
                    case "safe": SafeCmd(_params); break;
#if SC_V34
                    case "sleep": ScSleep.ConsoleCmd(Output); break;            // round n06: who is leased out for the night, and why not
                    // round PF1: route [<id|name> [x y z]] - her routes to a spot
                    case "route": RouteCmd(_params); break;
                    case "vehicle": ScRideWatch.ConsoleCmd(_params, Output); break;   // round VB1: vehicle [id|name] - ride states
                    // round RD1 (phase 0): drivetest [<id|name> [meters] | stop] - a resident drives a car near her N meters, no leader (host/server)
                    case "drivetest": ScDriveTest.ConsoleCmd(_params, Output, Me); break;
                    case "downed": case "down": case "revive": ScDowned.ConsoleCmd(_params, Output); break;   // round U2: downed [id|name] | down <id|name> | revive <id|name>
                    case "mags": ScMagsTrim.ConsoleCmd(_params, Output); break;   // round m1p: mags [id|name [trim [confirm]]] - magazines against the tier, the opt-in trim
                    case "chat": ScSocial.ConsoleCmd(_params, Output); break;   // round U3: chat [<a> <b> [force] | meet <a> <b> | gather [end] | lines [id|name]] - small talk, the campfire
                    // round GS1: gestures | gesture <id|name> <clip> | gesture why <id|name> - the members' gestures
                    case "gestures": case "gesture": ScGestures.ConsoleCmd(_params, Output); break;
                    case "traps": ScTrapImmunity.ConsoleCmd(_params, Output); break;   // round TI1: members immune to traps
                    case "craft": ScCraft.ConsoleCmd(_params, Output); break;   // C1: craft [table | station [radius] | <id|name> [spec <Specialty> | end]]
                    case "ui": if (!ClientLocalOnly(string.Join(" ", _params.ToArray()))) UiCmd(_params); break;   // round n10/n11: ui [reset] - where the talk card and the member inventory panel sit (round MP2: a client's own: scl ui)
                    case "bond": ScBond.ConsoleCmd(_params, Output); break;     // round U4: bond [id|name [add <n> | set <n> | event <e>] | decay]
                    case "perks": ScPerks.ConsoleCmd(_params, Output); break;   // round U5: perks [id|name [apply]] - weapon perks from the stars
                    case "stamina": ScStamina.ConsoleCmd(_params, Output, Me, FindBodyNpc); break;   // round N352: stamina [id|name] - Cardio's max, Fighting's swing cost cut, the live stat
                    case "party": Output("[SC] " + ScPartyCap.Line(Me)); break;   // round U6: 0-XNPCCore's party cap and SC's followers (round MP2: the sender's)
                    case "traits": case "trait": ScTraitConsole.TraitsCmd(_params, Output); break;     // round m1t: traits [sim [n] | <id|name> [set|add|remove ...]]; round H1: hidden, reveal, conceal, steal, drink
                    case "spec": case "specialty": ScTraitConsole.SpecCmd(_params, Output); break;    // round m1t: spec [sim [n] | <id|name> [set <Specialty> [stars]]]
#endif
                    case "trust": TrustCmd(_params); break;
                    case "influence": InfluenceCmd(_params); break;      // round IN1: influence [[player] <player> [add <n> | set <n>] | log [player]]
                    case "mil": case "military": ScMilitary.ConsoleCmd(_params, Output, Me); break;   // round MIL1: mil [rep | freeze | clocks reset | drop | fail] - GRANITE, the console community's; round MILv: mil voice
                    case "names": ScStreamerNames.ConsoleCmd(_params, Output); break;   // round 30: names [reload | reset | test [n] [male|female]]
                    case "home": Home(_params); break;
                    case "dump": Dump(); break;
                    case "save": ScRegistry.SaveAtomic(); Output("[SC] saved"); break;
                    default: Output("[SC] " + getDescription()); break;
                }
            }
            catch (Exception e)
            {
                Output("[SC] error: " + e.Message);
                Log.Exception(e);
            }
            finally
            {
                sender = null;          // round MP2: one command's sender only
                senderRemote = false;
            }
        }

        /// <summary>
        /// Round MP2: scl's subcommands (ConsoleCmdScl, run on the typing player's own machine): ui, portrait and voice play /
        /// stop / rescan - the same code as sc's, with this machine's own player as the sender. On a client they read the copy
        /// of the community only. False: not one of them.
        /// </summary>
        internal static bool ExecuteClientLocal(List<string> p)
        {
            EntityPlayer was = sender;
            bool wasRemote = senderRemote;
            string wasCmd = cmdName;
            sender = ScCommunity.LocalPlayer;
            senderRemote = false;
            cmdName = "scl";                // round MP2 (review radials NIT 4): the usage lines name the command typed
            try
            {
                string sub = p != null && p.Count > 0 ? p[0].ToLowerInvariant() : "";
                switch (sub)
                {
#if SC_V34
                    case "ui": UiCmd(p); return true;
                    case "traps": ScTrapImmunity.ConsoleCmd(p, Output); return true;   // round TI1: this machine's counts
                    case "storage": ScStoragePages.ConsoleCmd(p, Output); return true; // round LS1: stats (round LP1: cull went with the scrolling grid)
#endif
                    case "portrait": PortraitCmd(p); return true;
                    case "voice": return VoiceLocalCmd(p, true);
                    case "met": MetCmd(p); return true;          // round TG1: a client's own record of whom it has met (its greetings and openers use it)
                    case "spawnprobe": ScSpawnProbe.ConsoleCmd(p, Output); return true;   // round SP1: this game's own entity builds (a client's come from the server)
                    case "value": ValueCmd(p); return true;      // round pv1 (review): any player, this game's own items and config
                }
                return false;
            }
            catch (Exception e)
            {
                Output("[SC] error: " + e.Message);
                Log.Exception(e);
                return true;
            }
            finally
            {
                sender = was;
                senderRemote = wasRemote;
                cmdName = wasCmd;
            }
        }

#if SC_V34
        /// <summary>
        /// Round n10, n11: "sc ui" - where SC's movable windows sit: the talk card (its saved place, or the default one left of the
        /// spoken line) and the member inventory panel (its saved place, or the default one beside the backpack, and while it is
        /// open whose inventory it shows). "sc ui reset" forgets both saved places, so each opens (and, if open, jumps back)
        /// where it started. Right-click on a window's title bar does the same for that window.
        /// Round HM1: "sc ui move" opens the Move HUD panels mode (XUiC_ScHudMove) once the console closes; "sc ui reset" puts the
        /// two HUD panels (Home Status, the facility checklist) and the mode's own window back too, and "sc ui" says where they sit.
        /// Round AE1: and the area editor's keys panel (XUiC_ScAreaKeys), a third HUD panel the mode moves.
        /// </summary>
        private static void UiCmd(List<string> p)
        {
            bool reset = p.Count > 1 && p[1].Equals("reset", StringComparison.OrdinalIgnoreCase);
            if (p.Count > 1 && p[1].Equals("move", StringComparison.OrdinalIgnoreCase)) { UiMoveCmd(); return; }   // round HM1
            if (p.Count > 1 && !reset) { Output("[SC] usage: " + cmdName + " ui [reset | move]"); return; }     // round MP2 (review radials NIT 4)
            XUiC_ScMemberInv open = XUiC_ScMemberInvGroup.OpenPanel();
            XUiC_ScSnapshot talk = XUiC_ScSnapshot.TalkCard();
            XUiC_ScHomeStatus homePanel = XUiC_ScHomeStatus.OnHud();     // round HM1: the two HUD panels
            XUiC_ScFacilityHud facPanel = XUiC_ScFacilityHud.OnHud();
            XUiC_ScAreaKeys keysPanel = XUiC_ScAreaKeys.OnHud();          // round AE1
            XUiC_ScHudMove moveWin = XUiC_ScHudMove.Find();               // the HM1 fix round: the mode's own window moves too
            if (reset)
            {
                if (talk != null) talk.ResetPosition();
                else ScUiLayout.Clear(ScUiLayout.TalkCard);
                if (open != null) open.ResetPosition();
                else ScUiLayout.Clear(ScUiLayout.MemberInventory);
                Output("[SC] the talk card and the member inventory panel: back to their default places");
                // round HM1: and the two HUD panels and the mode's window (none on a dedicated server: only the no-HUD line below)
                if (!GameManager.IsDedicatedServer)
                {
                    if (homePanel != null) homePanel.ResetPosition();
                    else ScUiLayout.Clear(ScUiLayout.HomeStatus);
                    if (facPanel != null) facPanel.ResetPosition();
                    else ScUiLayout.Clear(ScUiLayout.FacilityHud);
                    if (moveWin != null) moveWin.ResetPosition();
                    else ScUiLayout.Clear(ScUiLayout.HudMove);
                    Output("[SC] the Home Status panel, the facility checklist and the Move HUD panels window: back to their default places"
                           + (XUiC_ScHudMove.Available ? "" : " (MothUI's layout: its Edit HUD places the HUD panels - reset them there)"));
                    // round BX1: the facility area editor's place too (an open editor re-places itself every frame, so it moves at once)
                    ScUiLayout.Clear(ScUiLayout.FacArea);
                    // round AE1: and its keys panel
                    if (keysPanel != null) keysPanel.ResetPosition();
                    else ScUiLayout.Clear(ScUiLayout.AreaKeys);
                    Output("[SC] the facility area editor and its keys panel: back to their default places");
                }
            }
            Output("[SC] places: " + ScUiLayout.Describe());
            Output("[SC] talk card at " + (talk != null ? talk.Where() : "? (no dialog window)"));
            Output("[SC] member inventory panel " + (ScConfig.MemberInventoryPanel ? "on" : "OFF (MemberInventoryPanel false: members get the looting screen)")
                   + "; open: " + (open != null ? open.Describe() : "no"));
            // round HM1
            if (GameManager.IsDedicatedServer)       // the HM1 fix round (review NIT 4): no HUD here, as sc ui move says
            {
                Output("[SC] Home Status panel, facility checklist, area editor keys panel, Move HUD panels: none on a dedicated server (no HUD) - each player types scl ui and scl ui move in their own game");
                return;
            }
            Output("[SC] Home Status panel at " + (homePanel != null ? homePanel.Where() : "? (no HUD)") + ", facility checklist at "
                   + (facPanel != null ? facPanel.Where() : "? (no HUD)") + ", area editor keys panel at " + (keysPanel != null ? keysPanel.Where() : "? (no HUD)")
                   + ", Move HUD panels window at " + (moveWin != null ? moveWin.Where() : "?")
                   + "; Move HUD panels: "
                   + (!XUiC_ScHudMove.Available ? "off (MothUI's Edit HUD moves them)" : XUiC_ScHudMove.RequestPending ? "opens when the console closes" : "type " + cmdName + " ui move"));
        }

        /// <summary>
        /// Round HM1: "sc ui move" - the Move HUD panels mode, opened once the console closes (XUiC_ScHudMove.RequestFromConsole:
        /// NGUI takes no mouse button while the console is open). Not on a dedicated server (no HUD), not with MothUI's layout.
        /// </summary>
        private static void UiMoveCmd()
        {
            if (GameManager.IsDedicatedServer) { Output("[SC] a dedicated server has no HUD: each player types scl ui move in their own game"); return; }
            if (!XUiC_ScHudMove.Available)
            {
                Output("[SC] MothUI's layout is in charge: its Edit HUD moves the Home Status panel, the facility checklist and the area editor keys panel (SC's Move HUD panels mode is off)");
                return;
            }
            if (!XUiC_ScHudMove.RequestFromConsole()) { Output("[SC] Move HUD panels: no player's screen to open it on yet"); return; }
            Output("[SC] Move HUD panels: opens when you close the console (if no other window is open then - close it first)");
        }
#endif

        private static void Status()
        {
            Community c = ScRegistry.Community;
            Output("[SC] host=" + ScCommunity.IsHost + " loaded=" + ScRegistry.Loaded + " dir=" + (ScRegistry.SaveDir ?? "<none>")
                   + " degraded=" + ScRegistry.Degraded + " lcbu=" + ScZone.LcbuAvailable
                   + (ScRegistry.SaveBlocked ? " SAVE BLOCKED (a save file could not be read - this session is not saved; see the log)" : ""));   // round MP6 (core re-check): R-n2
            Output("[SC] home=" + (c.HasHome ? c.Home.ToString() : "<none>") + " owner=" + c.Owner + " day=" + ScCommunity.Today
                   + " lastday=" + c.LastDay + " morale=" + c.Morale + " lowMoraleDays=" + c.LowMoraleDays + " hungry=" + c.Hungry + " thirsty=" + c.Thirsty
                   + " beds=" + c.Beds + (ScEncAllies.ExtraBeds() > 0 ? "+" + ScEncAllies.ExtraBeds() + "(allies)" : "") + " facilities=" + c.Facilities + " crops=" + c.Crops + " medcrops=" + c.MedCrops + " othercrops=" + c.OtherCrops + " water/day=" + c.HomeWater
                   + (ScActivities.DrinksActive ? " drinks=" + ScActivities.TimeLeft() : ""));
            var sb = new StringBuilder("[SC] stock:");
            for (int i = 0; i < ScNames.ResourceCount; i++) sb.Append(' ').Append(ScNames.ResourceKeys[i]).Append('=').Append(c.Stock[i]);
            Output(sb.ToString());
            if (ScRegistry.Loaded) Output("[SC] " + ScEconomy.NeedsLine());     // round ie1: the next rollover's whole-number needs and costs
            if (ScRegistry.Loaded) Output("[SC] " + ScStockpile.CoverLine());   // round HC1: hunger and thirst against a day's cover
            int arriving = ScRegistry.CountStatus(MemberStatus.Arriving);      // E12: a whole enclave's, still on the way
            int transit = ScRegistry.CountStatus(MemberStatus.Transit);        // round op1: on the road to or from an outpost
            Output("[SC] members=" + ScRegistry.Members.Count + " (residents " + ScRegistry.CountStatus(MemberStatus.Resident)
                   + ", following " + ScRegistry.FollowerCount + ", on run " + ScRegistry.CountStatus(MemberStatus.OnRun)
                   + (arriving > 0 ? ", on the way " + arriving : "") + (transit > 0 ? ", to/from outposts " + transit : "") + ") prospects=" + ScRegistry.Prospects.Count);
            Output("[SC] " + ScFollowers.Line(Me));     // round MP7 (part F): MaxFollowers is per player - the sender's own followers
            Output("[SC] " + ScFightMarkers.StatusLine());   // round PT2: the fight zombies' markers
            if (c.HasHome)
            {
                int xMin, xMax, zMin, zMax;
                ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
                Output("[SC] zone bounds x " + xMin + ".." + xMax + " z " + zMin + ".." + zMax + " loaded=" + ScZone.HomeLoaded);
            }
            for (int i = 0; i < c.Ledger.Count; i++) Output("[SC] ledger: " + c.Ledger[i]);
        }

        private static void MembersCmd()
        {
            World w = ScCommunity.World;
            foreach (var m in ScRegistry.Members.Values)
            {
                EntityAlive npc = ScCommunity.FindNpc(m.Id);
                string held = ScOrders.StateWord(m);
                string live = npc == null ? (ScRunners.IsPhysical(m) && m.Offline ? "virtual at " + World.worldToBlockPos(ScRunners.Where(m))
                                             : m.Status == MemberStatus.Arriving ? ScEncJoin.WhenText(m) : "unloaded") : ("at " + npc.GetBlockPosition() + " " + ScOrders.Describe(npc)
                    + (held.Length > 0 ? " [" + held + "]" : "")
                    + " leader " + (EntityUtilities.GetLeaderOrOwner(m.Id) != null ? "yes" : "no") + " spawner " + npc.GetSpawnerSource()
                    + " pkgs [" + string.Join(",", npc.AIPackages.ToArray()) + "] sc_member=" + npc.Buffs.GetCustomVar("sc_member")
                    + " persist=" + npc.Buffs.HasCustomVar("Persist"));
                Output("[SC] " + m.Id + " " + m.Name + " (" + m.Class + ") " + m.Status + " post " + m.Post + " mood " + m.Mood
                       + (m.Injured ? " INJURED" : "") + (m.Ranged ? " ranged" : " melee") + " missing " + m.MissingDays
                       + (ScRunners.IsPhysical(m) ? (m.Status == MemberStatus.Transit ? " journey " : " run ") + m.RunLeg + (m.Offline ? " offline" : " online") : "")
                       + (ScGarrison.Parked(m) ? " (body parked at home" + (m.Status == MemberStatus.Transit ? ", " + m.RunLeg : "") + ")" : "")   // round op1
                       + " - " + live);
                Output("[SC]    skills " + string.Join(" ", new[] {
                    "cardio " + m.Skill(Skill.Cardio).Level + "(" + m.Skill(Skill.Cardio).Xp + "xp)", "wits " + m.Skill(Skill.Wits).Level + "(" + m.Skill(Skill.Wits).Xp + "xp)",
                    "fighting " + m.Skill(Skill.Fighting).Level + "(" + m.Skill(Skill.Fighting).Xp + "xp)", "shooting " + m.Skill(Skill.Shooting).Level + "(" + m.Skill(Skill.Shooting).Xp + "xp)" })
                       + " spec " + m.Specialty + " " + m.SpecLevel + "(" + m.SpecXp + "xp) traits [" + ScTraits.Marked(m) + "]"     // round H1: hidden ones marked
                       + (npc != null ? " | melee+" + npc.Buffs.GetCustomVar("sc_dmgmelee") + " ranged+" + npc.Buffs.GetCustomVar("sc_dmgranged") + " speed+" + npc.Buffs.GetCustomVar("sc_speed") + " hp+" + npc.Buffs.GetCustomVar("sc_hp") + " maxhp " + npc.Stats.Health.Max + " buffs " + (npc.Buffs.HasBuff(ScSkills.BuffName) ? "skills " : "") + (npc.Buffs.HasBuff(ScSkills.HungryBuff) ? "hungry " : "") + (npc.Buffs.HasBuff(ScSkills.ThirstyBuff) ? "thirsty " : "") + (npc.Buffs.HasBuff(ScSkills.InjuredBuff) ? "injured " : "") + (npc.Buffs.GetCustomVar("$Timid") >= 1f ? "timid" : "") : ""));
            }
            foreach (var p in ScRegistry.Prospects.Values)
            {
                // round FV3: the building's tier, the skill ask's items, "FV3 rules", "cleared together"
                Output("[SC] prospect " + p.Id + " " + p.Name + " (" + p.Class + ") favor " + p.Favour
                       // round FV5: a raider crew's building, and its band once taken on.
                       + (p.Favour == FavourKind.Poi || p.Favour == FavourKind.Raiders ? " " + p.PoiName + " at " + p.PoiPos + (p.PoiTier > 0 ? " tier " + p.PoiTier : "")
                          + (p.RaidBand > 0 ? " band " + p.RaidBand : "")
                          : p.Favour == FavourKind.Supplies ? " " + p.ItemCount + " " + p.ItemCategory : p.Favour == FavourKind.Skill ? " " + p.SkillItems
                          : ScFavorFv4.IsFv4(p) ? " " + ScFavorFv4.ConsoleText(p)      // round FV4
                          : p.Favour == FavourKind.Partner || ScFavorPartner.IsPartner(p) ? " " + ScFavorPartner.ConsoleText(p) : "")      // round FV6
                       + (ScFavorRoll.IsNew(p) ? " (FV3 rules)" : "") + (p.ClearedTogether ? " cleared together" : "")
                       + (p.Started ? " taken on" : " not taken on") + (p.Done ? " DONE" : "")
                       + " | visit " + ScVisit.StageWord(p.Stage) + (p.Tier > 0 ? " tier " + p.Tier : "") + (p.Desperate ? " desperate" : "") + (p.Held ? " held" : "")
                       + (p.Stage == VisitStage.Refused && p.RefusedUntil > 0UL ? " until day " + GameUtils.WorldTimeToDays(p.RefusedUntil) : ""));
            }
            if (ScRegistry.Prospects.Count > 0) Output("[SC] " + ScVisit.Line());      // round FV2
            if (ScRegistry.Prospects.Count > 0) Output("[SC] " + ScFavorRoll.Line());  // round FV3
            if (ScRegistry.Members.Count == 0 && ScRegistry.Prospects.Count == 0) Output("[SC] no members or prospects");
        }

        private static void Day()
        {
            EntityPlayer p = Me;                     // round MP2: the sender (the rollover's player: gamestage, tells)
            if (!ScCommunity.IsHost || p == null) { Output("[SC] host only"); return; }
            Community c = ScRegistry.Community;
            // round MP6 (core fix): a community that never ticked (a new one, from "sc community use") starts from the world's day,
            // as the ticker's baseline does - not from day 0, which would leave it 50 days behind to catch up (review C-m4)
            if (c.LastDay < 0 && ScCommunity.World != null)
            {
                int today = GameUtils.WorldTimeToDays(ScCommunity.World.worldTime);
                c.LastDay = today;
                if (ScRegistry.WorldState.LastDay < 0) ScRegistry.WorldState.LastDay = today;
            }
            c.LastDay++;
            ScTicker.SimulatedDay = c.LastDay;     // the ticker's resync back to the world's day is then ours, not a fault
            ScTicker.SimulatedCommunity = ScRegistry.CurrentId;   // round MP6 (core): the community whose day it is (the console's scope)
            ScTicker.SimulatedFromDay = ScCommunity.World != null ? GameUtils.WorldTimeToDays(ScCommunity.World.worldTime) : -1;
            ScDaily.Run(c.LastDay, p);
            Output("[SC] simulated day " + c.LastDay + " - morale " + c.Morale);
            Status();
        }

        private static void Morale(List<string> p)
        {
            // round ME1: sc morale extra [READ] - other mods' morale (the sc_morale_extra cvars) and sc_in_home, by player
            if (p.Count >= 2 && p[1].Equals("extra", StringComparison.OrdinalIgnoreCase))
            {
                foreach (string line in ScMoraleExtra.Report().Split('\n')) Output("[SC] " + line);
                return;
            }
            int v;
            if (p.Count >= 2 && int.TryParse(p[1], out v))
            {
                ScMorale.Override = v < 0 ? -1 : Math.Min(100, v);
                Output("[SC] morale override " + (ScMorale.Override < 0 ? "cleared" : ScMorale.Override.ToString()) + " (session only; -1 clears)");
            }
            ScMorale.Recompute();
            foreach (string line in ScMorale.Breakdown().Split('\n')) Output("[SC] " + line);
            Community c = ScRegistry.Community;
            Output("[SC] lowMoraleDays=" + c.LowMoraleDays + " threat=" + c.ThreatMemberId + " deathPenalty=" + c.DeathPenalty
                   + " enclaveLoss=" + c.EnclaveLoss + " allies=" + ScEncAllies.AlliedCount() + " allyBeds=" + ScEncAllies.ExtraBeds()   // E6
                   + " nestsNearHome=" + ScInfestations.NearHome().Count);                                                            // I3
        }

        /// <summary>sc noise [add &lt;n&gt; | clear] - the base's noise and attention (base defence D1).</summary>
        private static void NoiseCmd(List<string> p)
        {
            Community c = ScRegistry.Community;
            string verb = p.Count >= 2 ? p[1].ToLowerInvariant() : "";
            float v;
            if (verb == "add" && p.Count >= 3 && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
            {
                c.NoiseEvents = Math.Max(0f, c.NoiseEvents + v);
                ScRegistry.SaveAtomic();
                Output("[SC] event noise " + c.NoiseEvents.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " (it fades like any event)");
            }
            else if (verb == "clear")
            {
                c.NoiseEvents = 0f;
                ScRegistry.SaveAtomic();
                Output("[SC] event noise cleared");
            }
            else if (verb.Length > 0) { Output("[SC] noise [add <n> | clear]"); return; }
            if (!c.HasHome) Output("[SC] no community home yet - nothing is counted");
            foreach (string line in ScNoise.Breakdown().Split('\n')) Output("[SC] " + line);
            World w = ScCommunity.World;
            if (c.HasHome && w != null) foreach (string line in ScBaseAttack.StatusText(w, Me).Split('\n')) Output("[SC] " + line);   // round MP2: the sender
        }

        /// <summary>
        /// sc attack [now] [size] - calls a horde on the home base (base defence D2) whatever the attention, the gap after the
        /// last attack and the blood moon: it arrives the usual 1-2 game hours later, or with "now" at once, with the usual
        /// size unless one is given. Within BaseAttackJoinRange of the claim it is fought live; farther off the defenders
        /// fight it alone (D4; a console call forgets this absence's earlier fight). sc attack status - the open attack and
        /// what the next call waits for. sc attack end - despawns the attackers and closes the attack (nothing won). sc attack
        /// settle [held|damaged|overrun] - ends it now as a fight without the player: settled on the rating, or as given.
        /// </summary>
        private static void AttackCmd(List<string> p) { AttackCmdBody(p); }

        /// <summary>
        /// Round MP0.1 [READ]: `sc settled [x z]` - whether SC's "chunks settled" test passes at a spot (default: the anchor
        /// player's), and why not: what holds enclave people, bands and runners back there.
        /// </summary>
        private static void SettledCmd(List<string> p)
        {
            World w = ScCommunity.World;
            if (w == null) { Output("[SC] no world"); return; }
            Vector3 at;
            int x, z;
            if (p.Count >= 3 && int.TryParse(p[1], out x) && int.TryParse(p[2], out z)) at = new Vector3(x + 0.5f, 0f, z + 0.5f);
            else
            {
                EntityPlayer a = Me ?? ScPlayers.Anchor();     // round MP2: the sender's spot (telnet: the anchor's)
                if (a == null) { Output("[SC] settled <x> <z> (no player online for the default spot)"); return; }
                at = a.position;
            }
            string why = ScRunners.SettledWhy(w, at);
            Output("[SC] settled at " + Mathf.FloorToInt(at.x) + ", " + Mathf.FloorToInt(at.z) + ": " + (why ?? "yes")
                   + (ScRunners.ServerRule(at) ? " (a remote player is near: the server rule - colliders come with a body)" : " (the host's rule: colliders required)"));
        }

        private static void AttackCmdBody(List<string> p)
        {
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: the sender
            if (w == null || player == null) { Output("[SC] no world / player"); return; }
            string verb = p.Count >= 2 ? p[1].ToLowerInvariant() : "";
            if (verb == "status")
            {
                foreach (string line in ScBaseAttack.StatusText(w, player).Split('\n')) Output("[SC] " + line);
                return;
            }
            if (verb == "end")
            {
                if (!ScBaseAttack.Open) { Output("[SC] no attack is open"); return; }
                ScBaseAttack.Abort(w, "the console");
                Output("[SC] the attack is over (nothing won; attention starts again from where it is, 0 since the call)");
                return;
            }
            if (verb == "settle")
            {
                int forced = p.Count >= 3 ? ScDefence.ParseResult(p[2]) : -1;
                if (p.Count >= 3 && forced < 0) { Output("[SC] attack settle [held|damaged|overrun]"); return; }
                if (!ScBaseAttack.SettleNow(w, player, forced)) { Output("[SC] no attack is open"); return; }
                Output("[SC] settled as a fight without the player (the log line 'base attack without the player' has the roll and every death chance)");
                return;
            }
            bool now = verb == "now";
            int size = 0;
            string sizeArg = now ? (p.Count >= 3 ? p[2] : null) : (verb.Length > 0 ? verb : null);
            if (sizeArg != null && (!int.TryParse(sizeArg, out size) || size < 1))
            {
                Output("[SC] attack [now] [size] | attack status | attack end | attack settle [held|damaged|overrun]");
                return;
            }
            string why = ScBaseAttack.WhyNoCall(w, player, true);
            if (why != null) { Output("[SC] no attack: " + why); return; }
            if (ScRegistry.Community.AttackAwayUsed)
            {
                ScRegistry.Community.AttackAwayUsed = false;     // a test call may be fought without the player again
                Output("[SC] this absence's earlier fight forgotten for the console call");
            }
            ScBaseAttack.Call(w, player, size, now, "the console");
            foreach (string line in ScBaseAttack.StatusText(w, player).Split('\n')) Output("[SC] " + line);
        }

        /// <summary>
        /// sc defence [horde] - the defence rating term by term against the open attack's horde (or 'horde', or the next
        /// one's usual size), the odds of a fight without the player and the highest death risk (base defence D4).
        /// </summary>
        private static void DefenceCmd(List<string> p)
        {
            EntityPlayer player = Me;                // round MP2: the sender
            Community c = ScRegistry.Community;
            int horde;
            if (p.Count >= 2)
            {
                if (!int.TryParse(p[1], out horde) || horde < 1) { Output("[SC] defence [horde]"); return; }
            }
            else if (ScBaseAttack.Away) horde = Math.Max(1, c.AttackSize - c.AttackAwayBase);      // what the defenders' fight is rated against
            else horde = ScBaseAttack.Open ? Math.Max(1, c.AttackSize - c.AttackKilled) : ScBaseAttack.Size(player);
            foreach (string line in ScDefence.Breakdown(horde).Split('\n')) Output("[SC] " + line);
        }

        /// <summary>
        /// sc siege [held|damaged|overrun] - the blood-moon siege now, as if a blood moon had passed with the player away
        /// (base defence D4): settled on the rating less BaseSiegePenalty, or as given.
        /// </summary>
        private static void SiegeCmd(List<string> p)
        {
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: the sender
            if (!ScCommunity.IsHost || w == null || player == null) { Output("[SC] host only, in a world"); return; }
            if (!ScRegistry.Community.HasHome) { Output("[SC] no community home"); return; }
            int forced = p.Count >= 2 ? ScDefence.ParseResult(p[1]) : -1;
            if (p.Count >= 2 && forced < 0) { Output("[SC] siege [held|damaged|overrun]"); return; }
            ScSiege.Besiege(w, player, forced, "the console");
            Output("[SC] siege settled (the log line 'base SIEGE' has the roll and every death chance)");
        }

        /// <summary>
        /// sc watch [list] - the Watch posts, their guards and hours left, who rests, the attention cut and the call-outs
        /// (base defence D3). assign &lt;post&gt; &lt;member&gt; - a shift, with every rule the radial has (ammo, rest, room).
        /// relieve &lt;post|member&gt; - ends it early (no rest). end &lt;post|member&gt; - ends it now as if its hours had run
        /// (the rest applies). rest &lt;member&gt; [clear] - the rest left, or cleared. place &lt;post|member&gt; - the guard
        /// onto the post now, looked at or not. scan - the zone's loaded chunks against the post list now. A post is its
        /// number in the list or x,y,z. Host only.
        /// </summary>
        private static void WatchCmd(List<string> p)
        {
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: the sender (ScWatch's verbs take EntityPlayer)
            if (!ScCommunity.IsHost || w == null) { Output("[SC] host only, in a world"); return; }
            string verb = p.Count >= 2 ? p[1].ToLowerInvariant() : "list";
            string usage = "watch [list] | watch assign <post> <member> | watch relieve <post|member> | watch end <post|member> | watch rest <member> [clear] | watch place <post|member> | watch scan | watch fatigue (a post: its number or x,y,z)";
            switch (verb)
            {
                case "list":
                    break;
                case "fatigue":                          // round m1f (BD1): each guard's watch fatigue mood term
                    foreach (string line in ScWatchFatigue.ConsoleText().Split('\n')) Output("[SC] " + line);
                    return;
                case "scan":
                    ScWatch.Scan(w);
                    break;
                case "assign":
                {
                    Vector3i post = p.Count >= 3 ? ScWatch.ParsePost(p[2]) : Vector3i.zero;
                    Member m = p.Count >= 4 ? FindMember(p[3]) : null;
                    if (post == Vector3i.zero || m == null) { Output("[SC] " + usage); return; }
                    string err;
                    bool ok = ScWatch.Assign(post, m, player, out err);
                    Output("[SC] " + (ok ? m.Name + " is on watch at " + ScWatch.Label(post) : "refused: " + ScWatch.ErrorText(err, m, post)));
                    break;
                }
                case "relieve":
                case "end":
                case "place":
                {
                    Member m = p.Count >= 3 ? WatchMember(p[2]) : null;
                    if (m == null) { Output("[SC] nobody on watch there - " + usage); return; }
                    bool ok = verb == "relieve" ? ScWatch.Relieve(m, player, "the console")
                            : verb == "end" ? ScWatch.EndShiftNow(m, player)
                            : ScWatch.PlaceNow(m);
                    Output("[SC] " + m.Name + ": " + (ok ? verb + " done" : verb + " failed (not loaded, or the post's chunk is not)"));
                    break;
                }
                case "rest":
                {
                    Member m = p.Count >= 3 ? FindMember(p[2]) : null;
                    if (m == null) { Output("[SC] " + usage); return; }
                    if (p.Count >= 4 && p[3].Equals("clear", StringComparison.OrdinalIgnoreCase)) { m.WatchRestUntil = 0UL; ScRegistry.SaveAtomic(); Output("[SC] " + m.Name + " may take a watch at once"); return; }
                    Output("[SC] " + m.Name + (m.WatchRestUntil > w.worldTime ? " rests until " + ScBaseAttack.Clock(m.WatchRestUntil) : " is not resting"));
                    return;
                }
                default:
                    Output("[SC] " + usage);
                    return;
            }
            foreach (string line in ScWatch.ListText(w).Split('\n')) Output("[SC] " + line);
        }

        /// <summary>
        /// sc tower [info] - the Guard Tower prefab: size, anchor, Watch post, blocks. check [rot] - would it fit with the
        /// kit on the block you look at (as the kit would land there; rot 0-3, default: as placed from where you stand).
        /// stamp [rot] - the same, then built at once (no kit used). Host only for stamp. repaint [radius] - towers stamped
        /// before round tw1 get their "old wood" paint back (blocks within radius of you, default 16, at most 64). Host only.
        /// </summary>
        private static void TowerCmd(List<string> p)
        {
            string verb = p.Count >= 2 ? p[1].ToLowerInvariant() : "info";
            string usage = "tower [info] | tower check [rot] | tower stamp [rot] (rot 0-3; default: as the kit would face, placed from where you stand) | tower repaint [radius]";
            if (verb == "info")
            {
                foreach (string line in ScTower.InfoText().Split('\n')) Output("[SC] " + line);
                return;
            }
            if (verb != "check" && verb != "stamp" && verb != "repaint") { Output("[SC] " + usage); return; }
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: the sender
            if (w == null || player == null) { Output("[SC] in a world, as the local player"); return; }
            if ((verb == "stamp" || verb == "repaint") && !ScCommunity.IsHost) { Output("[SC] host only"); return; }
            if (verb == "repaint")
            {
                int radius = 16;
                if (p.Count >= 3 && (!int.TryParse(p[2], out radius) || radius < 1 || radius > 64)) { Output("[SC] tower repaint [radius 1-64, default 16]"); return; }
                Vector3i at = World.worldToBlockPos(player.position);
                int loaded, columns;
                int n = ScTower.Repaint(w, at, radius, player.entityId, out loaded, out columns);
                Output("[SC] " + (n > 0 ? n + " block(s) repainted to old wood" : "no tower blocks with the old paint")
                       + " within " + radius + " of " + ScTower.P(at)
                       + (loaded < columns ? " (" + (columns - loaded) + " of " + columns + " block columns aren't loaded: go closer to check them)" : ""));
                return;
            }
            // round MP2: check and stamp read the block you look at - only the host's own player's aim is on this machine
            EntityPlayerLocal looker = player as EntityPlayerLocal;
            if (looker == null) { Output("[SC] tower check / stamp read the block you look at, which only the host's own game knows - run them there (sc tower repaint works for anyone)"); return; }
            WorldRayHitInfo hit = looker.HitInfo;
            if (hit == null || !hit.bHitValid || !GameUtils.IsBlockOrTerrain(hit.tag)) { Output("[SC] look at the ground where the tower should stand"); return; }
            Vector3i kit = hit.lastBlockPos;
            int rot = ScTower.PlacerRotation(looker.position, kit);
            if (p.Count >= 3 && (!int.TryParse(p[2], out rot) || rot < 0 || rot > 3)) { Output("[SC] " + usage); return; }
            var plan = new ScTower.Plan();
            string arg;
            string key = ScTower.Check(w, kit, rot, GameManager.Instance.persistentLocalPlayer, ScTower.Owner(looker.entityId), plan, out arg);
            if (key != null) { Output("[SC] kit at " + ScTower.P(kit) + " rotation " + rot + ": refused - " + ScTower.Text(key, arg)); return; }
            Output("[SC] kit at " + ScTower.P(kit) + " rotation " + rot + " (tower turned " + plan.Turns * 90 + " deg): fits - " + ScTower.Counts(plan));
            if (verb != "stamp") return;
            ScTower.Stamp(w, plan);
            Output("[SC] built (" + plan.Changes.Count + " block change(s))");
        }

        /// <summary>The guard of a post (its number or x,y,z), or a member on watch by id or name.</summary>
        private static Member WatchMember(string key)
        {
            Vector3i post = ScWatch.ParsePost(key);
            Member g = post != Vector3i.zero ? ScWatch.GuardOf(post) : null;
            if (g != null) return g;
            Member m = FindMember(key);
            return ScWatch.OnWatch(m) ? m : null;
        }

        /// <summary>sc attention &lt;0-100&gt; - sets the dead's attention (at 100 a horde is called once the player is home).</summary>
        private static void AttentionCmd(List<string> p)
        {
            float v;
            if (p.Count < 2 || !float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
            {
                Output("[SC] attention <0-100>");
                return;
            }
            ScRegistry.Community.Attention = Math.Max(0f, Math.Min(100f, v));
            ScRegistry.SaveAtomic();
            Output("[SC] attention " + ScRegistry.Community.Attention.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%");
        }

        private static void Give(List<string> p)
        {
            Resource r; int n;
            if (p.Count < 3 || !ScNames.TryResource(p[1], out r) || !int.TryParse(p[2], out n)) { Output("[SC] give <food|meds|ammo|mats|fuel|water|luxury> <n> (negative takes)"); return; }
            ScRegistry.Community.Add(r, n);
            ScRegistry.SaveAtomic();
            Output("[SC] " + r + " = " + ScRegistry.Community.Get(r));
        }

        /// <summary>Rounds RA1/SA1: sc area &lt;roam|safe&gt; [show|reset] (the server's registry).</summary>
        private static void AreaCmd(List<string> p)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { Output("[SC] host only, in a world"); return; }
            foreach (string line in ScBaseAreas.ConsoleCmd(p.Count > 1 ? p[1] : "", p.Count > 2 ? p[2] : "show")) Output("[SC] " + line);
        }

        /// <summary>
        /// Round SA1: sc safe [all | clear | &lt;id|name&gt; [off]] - the safe area order without the window (the server).
        /// </summary>
        private static void SafeCmd(List<string> p)
        {
            if (!ScCommunity.IsHost || !ScRegistry.Loaded) { Output("[SC] host only, in a world"); return; }
            foreach (string line in ScSafeArea.ConsoleCmd(p.GetRange(1, p.Count - 1))) Output("[SC] " + line);
        }

        /// <summary>
        /// sc facility [list]: every well and dew collector in the loaded chunks of the home zone, with its level and water a
        /// day, and the scan's total; sc facility level x y z n: set one's level (a well becomes that model, free).
        /// Round FA1: the list ends with the new facilities (each one's level, site, pieces in and out of it, and the latrines);
        /// sc facility pieces lists every piece the scan recorded; sc facility setlevel lounge|kitchen n sets the bought level (free);
        /// sc facility latrine dirty|clean|pits n sets the clean clock (dirty now, clean from today) or the pits dug.
        /// Round FA3a: setlevel takes gym and range too; sc facility bout id|name notes a practice bout for that member today (what round FA3b's
        /// live practice will do), so the next rollover pays the Range's XP; sc facility sparring shows who would spar and why not,
        /// sparring reset clears today's Sparring day.
        /// </summary>
        private static void FacilityCmd(List<string> p)
        {
            World w = ScCommunity.World;
            Community c = ScRegistry.Community;
            if (w == null || !ScRegistry.Loaded) { Output("[SC] no world"); return; }
            ScFacilities.EnsureTable();
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "list";
            if (sub == "tab")
            {
                // round m1f: the community window's Facilities tab as text
                foreach (string line in ScFacilityTab.ConsoleText().Split('\n')) Output("[SC] " + line);
                return;
            }
            // round FA1: the new facilities - every piece the scan recorded, a bought level set free, the latrines' clock and pits
            if (sub == "pieces")
            {
                foreach (string line in ScFacilityKinds.ConsoleLines(true)) Output("[SC] " + line);
                return;
            }
            // round BX1: a facility's area - show it (set by hand or the default square, its edit counter, what counts) or reset it
            if (sub == "area")
            {
                foreach (string line in ScFacilityArea.ConsoleCmd(p.Count > 2 ? p[2] : "", p.Count > 3 ? p[3] : "show")) Output("[SC] " + line);
                return;
            }
            // round FB1: upkeep (who pays what, who is stopped; stop / repair by hand, pay now) and the actions' Influence prices
            if (sub == "upkeep")
            {
                if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
                foreach (string line in ScUpkeep.ConsoleCmd(p.GetRange(2, Math.Max(0, p.Count - 2)))) Output("[SC] " + line);
                return;
            }
            if (sub == "prices")
            {
                foreach (string line in ScFacilityCosts.ConsoleLines()) Output("[SC] " + line);
                return;
            }
            if (sub == "setlevel")
            {
                int lv;
                FacDef d = p.Count > 2 ? ScFacilityKinds.Def(p[2].ToLowerInvariant()) : null;
                if (d == null || !d.Levels || p.Count < 4 || !int.TryParse(p[3], out lv))
                { Output("[SC] usage: sc facility setlevel <lounge|kitchen|infirmary|gym|range> <1-" + ScFacilityKinds.Top(ScFacilityKinds.Lounge) + "> (the bought level, free; the site still caps it)"); return; }   // round KS1: the kitchen too; FA2a: the infirmary; round FA3a: gym, range
                lv = Math.Max(1, Math.Min(lv, ScFacilityKinds.Top(d.Id)));
                if (lv > 1) c.FacLevels[d.Id] = lv; else c.FacLevels.Remove(d.Id);
                ScRegistry.SaveAtomic();
                ScMorale.Recompute();
                ScKitchen.AfterLevelChange(d.Id);                     // round KS1 (review fix minor 1): the stoves get it now
                Output("[SC] " + d.Id + ": bought level set to " + lv + " - works at " + ScFacilityKinds.Effective(d.Id) + " (the site allows " + ScFacilityKinds.State(d.Id).Allowed + ")");
                return;
            }
            // round FA3a: a practice bout noted by hand (FA3b's live practice notes them), and the Sparring day's state
            if (sub == "bout")
            {
                Member bm = p.Count > 2 ? FindMember(p[2]) : null;
                if (bm == null) { Output("[SC] usage: sc facility bout <id|name> (notes a practice bout for that member today: the next rollover pays the Range's Shooting XP)"); return; }
                ScRange.NoteBout(bm, ScCommunity.Today);
                ScRegistry.SaveAtomic();                               // round FA3b: the record is saved (facday=bout.<id>)
                Output("[SC] " + bm.Name + ": a practice bout noted for day " + ScCommunity.Today + " (saved) - the range is level " + ScRange.Level()
                       + (ScGym.AtHome(bm) ? "" : "; not at home, so the rollover skips " + bm.Name));
                return;
            }
#if SC_V34
            // round FA3b: live target practice - the state and the live bouts, a bout now for one member, stop, clear today's call
            if (sub == "practice")
            {
                ScRangePractice.ConsoleCmd(p, FindMember, Output);
                return;
            }
            // round AS1: assigned gym sessions and range assignments - the sessions now, stop one or all
            if (sub == "train")
            {
                ScTraining.ConsoleCmd(p, FindMember, Output);
                return;
            }
#endif
            if (sub == "sparring")
            {
                if (p.Count > 2 && p[2].ToLowerInvariant() == "reset") { c.FacDays.Remove(ScGym.Id); ScRegistry.SaveAtomic(); Output("[SC] today's Sparring day cleared"); }
                var who = new List<string>();
                foreach (Member sm in ScGym.Sparrers()) who.Add(sm.Name + " (Fighting " + sm.Skill(Skill.Fighting).Level + ", " + sm.Skill(Skill.Fighting).Xp + " xp)");
                string why = ScGym.WhyNotSparring();
                Output("[SC] Sparring day: " + (why == null ? "ready" : why) + "; would spar: " + (who.Count > 0 ? string.Join(", ", who.ToArray()) : "nobody")
                       + "; held on day " + (c.FacDays.ContainsKey(ScGym.Id) ? c.FacDays[ScGym.Id].ToString() : "never") + " (today " + ScCommunity.Today + ")");
                return;
            }
            if (sub == "latrine")
            {
                int n = 0;
                string what = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                if (what == "pits" && (p.Count < 4 || !int.TryParse(p[3], out n))) what = "";
                Output("[SC] " + ScLatrine.ConsoleSet(what, n));
                return;
            }
#if SC_V34
            if (sub == "infirmary") { InfirmaryCmd(p); return; }      // round FA2a: the Infirmary's care, Treat everyone, Dry out
#endif
            if (sub == "level")
            {
                int x, y, z, lv;
                if (p.Count < 6 || !int.TryParse(p[2], out x) || !int.TryParse(p[3], out y) || !int.TryParse(p[4], out z) || !int.TryParse(p[5], out lv))
                { Output("[SC] usage: sc facility level <x> <y> <z> <level> (the parent block's position, as sc facility lists it)"); return; }
                var at = new Vector3i(x, y, z);
                BlockValue bv = w.GetBlock(at);
                if (!ScFacilities.IsFacility(bv.type) || bv.ischild) { Output("[SC] no well or dew collector parent block at " + at); return; }
                lv = Math.Max(1, Math.Min(lv, ScFacilities.MaxLevel(bv.type)));
                if (ScFacilities.WellLevel(bv.type) > 0)
                {
                    Block b = Block.GetBlockByName(ScConfig.WellBlocks[lv - 1], true);
                    if (b == null) { Output("[SC] " + ScConfig.WellBlocks[lv - 1] + " is not a block"); return; }
                    BlockValue nv = b.ToBlockValue();
                    nv.rotation = bv.rotation;
                    w.SetBlockRPC(at, nv);
                }
                else if (lv > 1) c.DewLevels[at] = lv;
                else c.DewLevels.Remove(at);
                ScRegistry.SaveAtomic();
                Output("[SC] " + ScFacilities.NameOf(bv) + " at " + at + " set to level " + lv + " (the scan picks it up within seconds; sc scan to count now)");
                return;
            }
            Output("[SC] facilities: " + ScFacilities.WellTypes + " well level(s), " + ScFacilities.DewTypes + " dew collector block(s); upgrades "
                   + string.Join("/", Array.ConvertAll(ScConfig.FacilityUpgradeCost, v => v.ToString())) + " materials; water a day "
                   + ScConfig.WellWaterPerLevel + " per well level, " + ScConfig.DewWaterPerLevel + " per dew level; the zone's last count " + c.HomeWater + "/day");
            if (!c.HasHome) { Output("[SC] no home"); return; }
            int xMin, xMax, zMin, zMax, shown = 0;
            ScZone.Bounds(out xMin, out xMax, out zMin, out zMax);
            for (int cx = World.toChunkXZ(xMin); cx <= World.toChunkXZ(xMax); cx++)
            {
                for (int cz = World.toChunkXZ(zMin); cz <= World.toChunkXZ(zMax); cz++)
                {
                    Chunk ch = w.GetChunkSync(cx, cz) as Chunk;
                    if (ch == null || ch.blockEntityStubs == null) continue;
                    foreach (BlockEntityData d in ch.blockEntityStubs.list)
                    {
                        if (d == null || d.blockValue.ischild || !ScFacilities.IsFacility(d.blockValue.type)) continue;
                        bool inZone = ScZone.Contains(d.pos);
                        Output("[SC]   " + ScFacilities.NameOf(d.blockValue) + " at " + d.pos.x + " " + d.pos.y + " " + d.pos.z + ": level "
                               + ScFacilities.LevelAt(d.pos, d.blockValue) + "/" + ScFacilities.MaxLevel(d.blockValue.type)
                               + (inZone ? ", " + ScFacilities.WaterAt(d.pos, d.blockValue) + " water a day" : " - outside the zone, nothing"));
                        shown++;
                    }
                }
            }
            if (shown == 0) Output("[SC]   none in the loaded chunks of the home zone");
            if (c.DewLevels.Count > 0)
            {
                var parts = new List<string>();
                foreach (var kv in c.DewLevels) parts.Add(kv.Key + ":" + kv.Value);
                Output("[SC]   upgraded dew collectors on record: " + string.Join(", ", parts.ToArray()));
            }
            foreach (string line in ScFacilityKinds.ConsoleLines(false)) Output("[SC] " + line);     // round FA1: the Lounge and the Latrine
        }

        /// <summary>
        /// Round LG1: sc recreation - the consoles, pool tables and game boxes recreation sees, its morale and each activity's state;
        /// sc recreation &lt;game|pool|cards&gt; on starts one free of every rule (marks today), off ends it and allows another today.
        /// </summary>
        private static void RecreationCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] no registry"); return; }
            string id = p.Count > 1 ? p[1].ToLowerInvariant() : "", sub = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            if (id.Length > 0)
            {
                if (sub != "on" && sub != "off") { Output("[SC] usage: " + cmdName + " recreation [<game|pool|cards> <on|off>]"); return; }
                Output("[SC] recreation: " + ScRecreation.ConsoleSet(id, sub == "on"));
            }
            Output("[SC] recreation: " + ScRecreation.ConsoleLine() + "; morale " + ScRegistry.Community.Morale);
        }

        /// <summary>sc drinks: the round's state; on = pour one free (and mark today), off = end it and allow another today.</summary>
        private static void DrinksCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] no registry"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (sub == "on" || sub == "off") ScActivities.ConsoleSet(sub == "on");
            Community c = ScRegistry.Community;
            string why = ScActivities.WhyNotDrinks();
            Output("[SC] drinks: " + (ScActivities.DrinksActive ? "running, " + ScActivities.TimeLeft() + " left (+" + ScActivities.MoraleBonus() + " morale)" : "not running")
                   + ", last poured day " + c.DrinksDay + " (today " + ScCommunity.Today + "); cost " + ScConfig.DrinksLuxury + " luxury + " + ScConfig.DrinksFood
                   + " food (stock " + c.Get(Resource.Luxury) + " / " + c.Get(Resource.Food) + "); " + (why == null ? "can pour now" : "cannot: " + why)
                   + "; morale " + c.Morale);
        }

        /// <summary>
        /// Round pv1: sc value &lt;item&gt; - what one piece of an item is worth at the packing station: vanilla's price and bundle
        /// size, the points a piece now (EconomicValue / EconomicBundleSize, ScCategories.MilliEach) and before round pv1
        /// (max(1, EconomicValue)), what it packs as and how many make one unit of it. Read only; works without a registry.
        /// Round pv1 (review): also "scl value" for any player (this machine's own item classes and config copy).
        /// </summary>
        private static void ValueCmd(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] usage: " + cmdName + " value <item name>"); return; }
            string name = p[1];
            ItemClass ic = ItemClass.GetItemClass(name, true);
            if (ic == null) { Output("[SC] value: no item named '" + name + "'"); return; }
            ScConfig.EnsureParsed();
            float price;
            int size;
            ScCategories.PriceOf(ic, out price, out size);
            int overridden;
            bool over = ScConfig.ValueOverrides.TryGetValue(ic.Name ?? "", out overridden);
            long milli = ScCategories.MilliEach(ic);
            int old = ScCategories.PointsEachBeforePv1(ic);
            Resource r;
            bool packs = ScCategories.Classify(ic, out r);
            var sb = new System.Text.StringBuilder();
            sb.Append("[SC] value of ").Append(ic.Name).Append(": price ").Append(price.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
              .Append(" for ").Append(size).Append(size == 1 ? " piece" : " pieces").Append(" (EconomicBundleSize ").Append(size).Append(ic.IsBlock() ? ", the block's" : "").Append(')');
            sb.Append(" - ").Append(ScCategories.PointsText(milli)).Append(" point(s) a piece now, ").Append(old).Append(" before round pv1");
            if (milli > 0 && old > 0 && milli != (long)old * ScCategories.MilliPerPoint)
                sb.Append(" (the old value was ").Append(((double)old * ScCategories.MilliPerPoint / milli).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append("x the new)");
            if (over) sb.Append("; ValueOverrides sets it to ").Append(overridden).Append(" a piece (no bundle size)");
            if (!packs) sb.Append("; it packs as no resource");
            else
            {
                int unit = ScConfig.PointsPerBundle[(int)r];
                sb.Append("; packs as ").Append(r).Append(": one unit (").Append(unit).Append(" points, before Craftsmanship) takes ");   // round pv1 (review): craftsmen lower it
                if (milli <= 0) sb.Append("- it is worth 0, the station leaves it in the box");
                else sb.Append((((long)unit * ScCategories.MilliPerPoint + milli - 1) / milli).ToString(System.Globalization.CultureInfo.InvariantCulture))
                       .Append(" (at the old per-piece price: ").Append(old > 0 ? ((unit + old - 1) / old).ToString(System.Globalization.CultureInfo.InvariantCulture) : "-").Append(')');
            }
            sb.Append(BundleValueText(ic.Name));        // round BS1: a bundle item's units, by this world's sizes
            Output(sb.ToString());
        }

        /// <summary>
        /// Round BS1: for an SC bundle item, "; a medium Food bundle: 5 unit(s) (BundleUnitsFood 3,5,7, the default), packed from
        /// 5 x 400 points before Craftsmanship; a Take hands out one small bundle, 3 unit(s), for 30 Influence" - "" for any other
        /// item. The units are this world's settings (the server's, on every machine); round DF1: ", the default" is that
        /// resource's own default (3,5,7; Luxury 2,3,4: ScConfig.BundleUnitsDefault), no longer 1,2,3.
        /// </summary>
        internal static string BundleValueText(string itemName)
        {
            Resource r;
            BundleSize size;
            if (!ScNames.TryBundle(itemName, out r, out size)) return "";
            ScConfig.EnsureParsed();
            int units = ScConfig.BundleUnits(r, size), take = ScStockpile.TakeUnits(r);
            var sb = new System.Text.StringBuilder();
            sb.Append("; ")
              .Append(size == BundleSize.Legacy ? "an old one-size (counts as small)" : "a " + size.ToString().ToLowerInvariant())
              .Append(' ').Append(r).Append(" bundle: ").Append(units).Append(" unit(s) (")
              .Append(ScConfig.BundleUnitsKey(r)).Append(' ')
              .Append(ScConfig.BundleUnits(r, BundleSize.Small)).Append(',')
              .Append(ScConfig.BundleUnits(r, BundleSize.Medium)).Append(',')
              .Append(ScConfig.BundleUnits(r, BundleSize.Large))
              .Append(ScConfig.BundleUnitsDefault(r) ? ", the default" : "").Append(")")
              .Append(", packed from ").Append(units).Append(" x ").Append(ScConfig.PointsPerBundle[(int)r])
              .Append(" points before Craftsmanship")
              .Append("; a Take hands out one small bundle, ").Append(take).Append(" unit(s)");
            if (ScInfluence.On) sb.Append(", for ").Append(ScInfluenceSpend.TakeBundleCost(r)).Append(" Influence");
            return sb.ToString();
        }

        /// <summary>Round fd1: sc feast [on|off] - the feast's state; on = start one free (the cook's level), off = end it.</summary>
        private static void FeastCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] no registry"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (sub == "on" || sub == "off") ScActivities.ConsoleFeast(sub == "on");
            Community c = ScRegistry.Community;
            Member cook;
            int level = ScSkills.BestSpecialist(Specialty.Cooking, out cook);
            string why = ScActivities.WhyNotFeast();
            Output("[SC] feast: " + (ScActivities.FeastActive ? "running, " + ScActivities.FeastTimeLeft() + " left (+" + c.FeastMorale + " morale, +" + c.FeastStamina + " max stamina)" : "not running")
                   + ", last held day " + c.FeastDay + " (today " + ScCommunity.Today + "); cook " + (cook != null ? cook.Name + " level " + level : "none at home")
                   + ", campfires " + ScFacilityTab.CampfireCount() + ", working stoves " + ScKitchen.WorkingStoves() + ", cost " + ScConfig.FeastFood + " food (stock " + c.Get(Resource.Food) + "); "
                   + (why == null ? "can hold one now" : "cannot: " + why) + "; morale " + c.Morale);
        }

        /// <summary>
        /// Round FB3: sc farmboost [on|off] - Boost Yields' state, tonight's yields with it, and why the console's player cannot
        /// press it; on = boost today (free: no fertilizer, no Influence), off = forget the boost (it can be pressed again today).
        /// </summary>
        private static void FarmBoostCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] no registry"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (sub == "on" || sub == "off") ScFarmBoost.ConsoleSet(sub == "on");
            else if (sub.Length > 0) { Output("[SC] usage: " + cmdName + " farmboost [on|off]"); return; }
            foreach (string line in ScFarmBoost.ConsoleLines(Me)) Output("[SC] " + line);
        }

        /// <summary>Round fd1: sc ration [on|off] - rationing's state; on = enact it for today (free), off = lift it.</summary>
        private static void RationCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] no registry"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (sub == "on" || sub == "off") ScActivities.ConsoleRation(sub == "on");
            Community c = ScRegistry.Community;
            int raw, saved, cut;
            Member cook;
            int eaten = ScEconomy.FoodEaten(ScCommunity.Today + 1, out raw, out saved, out cook, out cut);
            string why = ScActivities.WhyNotRation();
            Output("[SC] rationing: enacted day " + c.RationDay + " (today " + ScCommunity.Today + ")"
                   + (ScActivities.RationActive ? ", penalty " + ScActivities.RationTimeLeft() + " left (-" + ScConfig.RationMorale + " morale, -" + ScConfig.RationStamina + " max stamina)" : ", no penalty running")
                   + "; the next rollover eats " + eaten + " food" + (cut > 0 ? " (rationed from " + (eaten + cut) + ")" : "") + "; "
                   + (why == null ? "can enact now" : "cannot: " + why) + "; morale " + c.Morale);
        }

        /// <summary>
        /// sc spawn [hostile] [male|female] [T1|T2|T3] [weapon] [weapon|meleeonly] [ranged-lead|melee-lead] [Set] - an NPC on
        /// 0-XNPCCore's player body, in front of the player: one of the community's survivors, or with "hostile" (or
        /// "raider") one of SC's raiders (M10). The class is the one of its sex at the given band tier, else at the
        /// gamestage tier. Each weapon given fixes that kind of its pair (an item, its short name, or melee / bow / firearm
        /// for one of that family); the kind not given is rolled at the class's tier cap. A raider's lead is rolled
        /// (RaiderRangedShare) unless ranged-lead / melee-lead fixes it. Saved with the world (Persist, StaticSpawner).
        /// 3.4 with 0-XNPCCore's bandits (round R1): a raider carries ONE weapon from its class's list, which must hold the
        /// one named (a family word picks one of that family from the list), and no lead (BanditWeapon).
        /// </summary>
        private static void Spawn(List<string> p)
        {
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: in front of the sender
            if (w == null || player == null) { Output("[SC] no world / player"); return; }
            bool hostile = false;
            for (int i = 1; i < p.Count; i++)
            {
                string a = p[i].ToLowerInvariant();
                if (a == "hostile" || a == "raider") hostile = true;
            }
            SpawnXnpc(p, w, player, hostile);
        }

        /// <summary>A raider's lead from a console word: Loadout.LeadRanged for "ranged-lead", LeadMelee for "melee-lead", else LeadNone.</summary>
        private static int LeadWord(string a)
        {
            a = a.ToLowerInvariant().Replace("_", "-");
            if (a == "ranged-lead" || a == "rangedlead") return Loadout.LeadRanged;
            if (a == "melee-lead" || a == "meleelead") return Loadout.LeadMelee;
            return Loadout.LeadNone;
        }

        /// <summary>
        /// The spawn itself (see Spawn): the class of the side, sex and tier, a rolled look (a raider's clothes from
        /// RaiderGearSets), and the fixed weapons handed to ScLoadout as Pending; ScLoadout rolls the rest and gives the
        /// gun its starting ammo.
        /// </summary>
        private static void SpawnXnpc(List<string> p, World w, EntityPlayer player, bool hostile)     // round MP2: any player (was EntityPlayerLocal)
        {
            GameRandom rnd = w.GetGameRandom();
            string sex = null, set = null;
            int tier = -1;
            var fix = new Loadout();
            for (int i = 1; i < p.Count; i++)
            {
                string a = p[i].ToLowerInvariant();
                if (a == "male" || a == "female") { sex = a; continue; }
                if (a == "hostile" || a == "raider") continue;
                if (a.Length == 2 && a[0] == 't' && a[1] >= '1' && a[1] <= '3') { tier = a[1] - '1'; continue; }
                if (a == "meleeonly" || a == "melee-only")
                {
                    if (fix.Ranged != null) { Output("[SC] " + fix.Ranged + " is a ranged weapon - a melee-only NPC carries none"); return; }
                    fix.Ranged = Loadout.NoRanged;
                    continue;
                }
                int lead = LeadWord(a);
                if (lead != Loadout.LeadNone)
                {
                    if (!hostile) { Output("[SC] only a raider has a lead weapon (sc spawn hostile ... " + a + ")"); return; }
                    fix.Lead = lead;
                    continue;
                }
                string why;
                string tok = IsArmorSet(p[i]) && !ScLoadout.Knows(p[i]) ? null : ScLoadout.MatchToken(p[i], rnd, out why);
                if (tok == null) { set = p[i]; continue; }                // "Primitive" is a set, not the primitive bow
                bool ranged = ScLoadout.IsRangedToken(tok);
                if (ranged && fix.Ranged == Loadout.NoRanged) { Output("[SC] " + tok + " is a ranged weapon - a melee-only NPC carries none"); return; }
                if (fix.Of(ranged) != null) { Output("[SC] " + tok + " and " + fix.Of(ranged) + " are both " + (ranged ? "ranged" : "melee") + " - an NPC carries one of each"); return; }
                fix.Set(ranged, tok);
            }
            bool male = sex != null ? sex == "male" : rnd.RandomFloat < 0.5f;
            int band = tier >= 0 ? tier : ScLooks.MaxTierFor(player.gameStage);
            string cls = hostile ? ScXnpc.RaiderClassFor(male, band) : ScXnpc.ClassFor(male, band);
            if (cls == null)
            {
                Output(hostile ? "[SC] no raider class of that sex is loaded (XnpcRaiderClasses in Config/blocks.xml, Config/entityclasses.xml)"
                               : "[SC] no 0-XNPCCore survivor class of that sex is loaded (XnpcSurvivorClasses in Config/blocks.xml)");
                return;
            }
#if SC_V34
            // round R1: a raider on 0-XNPCCore's bandits carries one weapon from its class's list (0-XNPCCore's roll when none
            // is named), and its kit melee; no lead
            if (hostile && ScXnpc.IsBanditRaiderClass(EntityClass.FromString(cls)) && !BanditWeapon(p, cls, rnd, ref fix)) return;
#endif
            Vector3 fwd = player.GetForwardVector(); fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            // a raider a little further out: it is hostile from its first frame
            Vector3 at = player.position + fwd * (hostile ? 6f : 3f);
            Vector3 pos = ScRadio.SpotNear(w, new Vector3i(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y), Mathf.RoundToInt(at.z)), 3);
            int cap = ScLoadout.TierCap(cls);
            Look look = ScLooks.Roll(male, rnd, true, hostile, cap);   // clothes at the weapons' tier cap
            if (set != null && !ScClassic.Uniform(look, set, 5) && !ScLooks.WearSet(look, set, rnd, cap)) { Output("[SC] no weapon, armor set or outfit '" + set + "' for a " + (male ? "man" : "woman") + " (sc weapons lists the weapons, sc gear the sets and outfits)"); return; }
            Loadout pending = fix.Ranged != null || fix.Melee != null || fix.Lead != Loadout.LeadNone ? fix : null;
            EntityAlive npc = ScSpawn.Create(EntityClass.FromString(cls), pos, Vector3.zero, look, pending, kind: hostile ? "sc spawn hostile" : "sc spawn");
            if (npc == null) { Output("[SC] " + cls + " did not spawn as an SCore NPC"); return; }
            w.SpawnEntityInWorld(npc);
            npc.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
            npc.Buffs.SetCustomVar("Persist", 1f);
            Loadout pair = ScLoadout.Current(npc);
            Output("[SC] spawned " + (hostile ? "raider " : "") + cls + " (" + (pair != null ? pair.ToString() : "no pair") + ", tier " + ScLoadout.TierCap(cls) + ") id " + npc.entityId
                   + " '" + ScCommunity.DisplayName(npc) + "': " + ScLooks.Describe(look));
        }

#if SC_V34
        /// <summary>
        /// Round R1, sc spawn hostile on a bandit-raider class: the weapon named (an item, its short name, or a family word -
        /// melee, bow, firearm/gun - for a random one of that family from the class's list; meleeonly alone: a random melee
        /// entry) must be in the class's SdcsWeapons list; at most one weapon; no lead words. fix becomes that one weapon
        /// (ScBandits.BeforePostInit sets it as the index). False, with the reason printed, when it cannot be.
        /// </summary>
        private static bool BanditWeapon(List<string> p, string cls, GameRandom rnd, ref Loadout fix)
        {
            int cid = EntityClass.FromString(cls);
            if (fix.Lead != Loadout.LeadNone) { Output("[SC] " + cls + " is one of 0-XNPCCore's bandits' children: it carries one weapon, no lead (leave out ranged-lead / melee-lead)"); return false; }
            if (fix.HasRanged && fix.Melee != null) { Output("[SC] " + cls + " carries one weapon (and its kit melee): name one of " + fix.Ranged + " and " + fix.Melee); return false; }
            string family = null;
            foreach (string a in p)
            {
                string k = a.ToLowerInvariant();
                if (k == "melee" || k == "bow" || k == "firearm" || k == "gun") family = k == "gun" ? "firearm" : k;
            }
            string item = fix.HasRanged ? fix.Ranged : fix.Melee;
            if (family != null) item = ScBandits.RandomOf(cid, family, rnd);
            else if (item == null && Loadout.IsNoRanged(fix.Ranged)) item = ScBandits.RandomOf(cid, "melee", rnd);
            if (item == null && (family != null || fix.Ranged != null || fix.Melee != null))
            {
                Output("[SC] " + cls + "'s weapon list has no " + (family ?? "melee") + " weapon");
                return false;
            }
            if (item == null) { fix = new Loadout(); return true; }                   // nothing named: 0-XNPCCore rolls
            if (ScBandits.IndexOf(cid, item) <= 0)
            {
                Output("[SC] " + item + " is not in " + cls + "'s weapon list (sc loadout sim raider counts the lists; another tier, T1/T2/T3, may carry it)");
                return false;
            }
            bool ranged = ScAmmo.RangedAction(ItemClass.GetItemClass(item, true)) != null;
            fix = ranged ? new Loadout(item, null) : new Loadout(Loadout.NoRanged, item);
            return true;
        }
#endif

        private static bool IsArmorSet(string name)
        {
            for (int slot = 0; slot < 4; slot++) if (ScLooks.SetItem(name, slot).Length > 0) return true;
            return ScLooks.FindOutfit(name) != null;
        }

        /// <summary>
        /// Round TG1: sc met [id|name] [forget | offer | away &lt;hours&gt;] - the record of the sender and that survivor (the
        /// nearest within 20 m with none named; with none near, the counts): the server's with sc, a client's own copy with scl.
        /// </summary>
        private static void MetCmd(List<string> p)
        {
            EntityPlayer lp = Me;
            string verb = "", arg = "";
            EntityAlive npc = null;
            int i = 1;
            if (p.Count > i)
            {
                string w = p[i].ToLowerInvariant();
                if (w != "forget" && w != "offer" && w != "away")
                {
                    npc = FindBodyNpc(p[i]);
                    if (npc == null) { Output("[SC] met: no NPC matches " + p[i]); return; }
                    i++;
                }
            }
            if (p.Count > i) verb = p[i++].ToLowerInvariant();
            if (p.Count > i) arg = p[i];
            if (verb.Length > 0 && verb != "forget" && verb != "offer" && verb != "away") { Output("[SC] " + cmdName + " met [id|name] [forget | offer | away <hours>]"); return; }
            if (npc == null && lp != null) npc = ScVoice.Nearest(lp.position, 20f);
            if (npc == null && verb.Length > 0) { Output("[SC] met: no survivor with a voice within 20 m"); return; }
            Output("[SC] met: " + ScMet.Console(npc, lp, verb, arg));
            // the TG1 review's NIT: forget / offer / away here reach his game's copy too (ScMet.SendOne says so)
            if (senderRemote && verb.Length == 0) Output("[SC] met: the server's record - your game keeps its own copy for your greetings and openers (scl met shows it)");
        }

        /// <summary>A loaded player-body survivor or raider by member id/name, entity id, or display-name substring (within 200 m).</summary>
        private static EntityAlive FindBodyNpc(string key)
        {
            int id;
            if (int.TryParse(key, out id) && ScCommunity.World != null) return ScCommunity.World.GetEntity(id) as EntityAlive;
            // SC's raiders are EntityAliveSDXV4 since M10 (no longer EntityNPCBandit), so FindSurvivor's scan of SCore's
            // EntityTrader-based classes finds them by name too
            return FindSurvivor(key);
        }

        /// <summary>
        /// sc voice - the dialog line and voice switches, the player in use and the voices found. sc voice play &lt;line&gt;
        /// [id|name] - a survivor (that one, or the nearest with a voice within 20 m) says a line now; the line is a clip's
        /// name (scFavourPoi, SdcsNPC.start). sc voice stop. sc voice rescan - read Resources/Voices (round RV1: and
        /// Resources/RaiderVoices) again, so new or replaced clips play without a restart. V1: sc voice gate - whom the voice
        /// gate holds Voice Control on, the answer pass, and how many of Voice Control's lines it kept quiet this session (also the second line of plain sc voice); sc voice
        /// sayline [line] [seconds] - the nearest survivor (20 m) is given 0-XNPCCore's say-line (ammo.dry, 5 s by default)
        /// through Voice Control after that delay, to watch the gate with a talk open. E8: sc voice context [id|name] - the
        /// paragraph Voice Control's chat is given for one of an enclave's people (that one, or the nearest within 20 m).
        /// V2: sc voice who [id|name] - race, sex, where they came from, the voice chain (their voice, the other of their race
        /// and sex, the borrowed ones) and which greeting / chatter / taunt families and XNPCCore lines they can say (the
        /// nearest survivor within 20 m or raider within 40 m); sc voice greet [id|name] - the nearest survivor greets you now;
        /// sc voice chatter [id|name] - a resident at home says a chatter line now; sc voice taunt &lt;event&gt; [id|name] - the
        /// nearest raider (40 m) taunts now (spot, search, lost, hit, killed, idle, dying, retreat; round RV1: flank, cover,
        /// stagger, reload, allydown, hurt, truce), pacing aside; sc voice
        /// barks - the V2 switches and this session's counters; sc voice line &lt;words&gt; - the key Voice Control's words map to
        /// and whether the nearest survivor has its clip. Round vo10: sc voice morale - the low-morale lines' counts, community
        /// morale's band and drop tracker, the chatter gap and each member's band; sc voice morale &lt;uneasy|breaking|drop|threat&gt;
        /// [id|name] - that member (or the nearest free one) says such a line now (ScMoraleVoice.ForceNow). Round vo11: sc voice
        /// hello - the greetings by mood: the switches, the sender's homecoming window, the pools and each member's greeting
        /// band, and this machine's talk openers; sc voice hello &lt;steady|uneasy|away|opener|stranger|recruit|visitor|band|
        /// neutral|friendly|allied&gt; [id|name] - a line of that pool on that survivor (or the nearest within 20 m) now, to the
        /// sender (ScGreetings.ForceNow); sc voice hello back [on|off] - the sender's homecoming window opens or closes now; sc
        /// voice opener [id|name] - what that survivor's next talk would open with (ScOpeners.Preview), nothing played. Round
        /// vo12: sc voice where [id|name] - that NPC (or the nearest survivor within 20 m or raider within TauntMaxDistance) says
        /// a line now on this machine (scl on a client), with where they stand from you, the path and the 3D voice's ranges; the
        /// source's settings follow in the log as the line starts (ScVoice.Where).
        /// </summary>
        private static void VoiceCmd(List<string> p)
        {
            string a = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (a == "") { Output("[SC] voice: " + ScVoice.Status()); Output("[SC] voice gate: " + ScVoice.GateStatus()); return; }
            if (VoiceV2Cmd(a, p)) return;
            if (a == "gate") { Output("[SC] voice gate: " + ScVoice.GateStatus()); return; }
            if (a == "sayline")
            {
                // V1 test aid: the nearest survivor is given one of 0-XNPCCore's say-lines through Voice Control after a delay
                string line = p.Count > 2 ? p[2] : "ammo.dry";
                float secs = 5f;
                if (p.Count > 3 && !float.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs)) secs = 5f;
                secs = Mathf.Clamp(secs, 0f, 60f);
                EntityPlayer lp = Me;                                // round MP2: the sender's nearest
                EntityAlive near = lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                if (near == null) { Output("[SC] voice: no survivor with a voice within 20 m"); return; }
                Output("[SC] voice: " + ScVoice.SayLineLater(near, line, secs));
                // round MP4: it is said on the server; Voice Control sends a say-line to the players within 32 m of her itself, and
                // a line SC says in its place there without one reaches them too (ScBarks.RelayVc) - so the sender hears it on their
                // own machine
                if (senderRemote) Output("[SC] voice: said on the server - you hear it on your machine (Voice Control's say-line, or SC's clip in her voice); your own game's voice gate decides there");
                return;
            }
            if (a == "context")
            {
                // E8: what Voice Control's chat is told about one of an enclave's people (that one, or the nearest within 20 m)
                EntityAlive npc = p.Count > 2 ? FindBodyNpc(p[2]) : NearestEnclaveBody(20f);
                if (npc == null) { Output("[SC] voice context: " + (p.Count > 2 ? "no NPC matches " + p[2] : "none of an enclave's people within 20 m")); return; }
                string what;
                string text = ScVoiceContext.For(npc, out what);
                string who = ScCommunity.DisplayName(npc) + " (" + npc.entityId + ")";
                if (text == null) { Output("[SC] voice context: " + who + " is not one of an enclave's people - Voice Control's chat gets nothing from SC"); return; }
                Output("[SC] voice context: " + who + ", " + what + ", " + text.Length + " characters" + (ScConfig.VoiceEnclaveContext ? "" : " (VoiceEnclaveContext is off: not sent)") + ":");
                Output(text);
                return;
            }
            // round MP2: stop, rescan and play are this machine's audio - a client's sc would play them on the server: scl voice.
            // Round vo12: where too (it plays a line here and reads this machine's sources)
            if (a == "stop" || a == "rescan" || a == "where" || (a == "play" && p.Count > 2))
            {
                if (ClientLocalOnly(string.Join(" ", p.ToArray()))) return;
                VoiceLocalCmd(p, false);
                return;
            }
            Output("[SC] voice [play <line> [id|name] | stop | rescan | where [id|name] | gate | sayline [line] [seconds] | context [id|name] | who [id|name] | greet [id|name] | chatter [id|name] | taunt <event> [id|name] | callout <event> [id|name] | barks | line <words> | morale [uneasy|breaking|drop|threat] [id|name]"
                   + " | hello [" + string.Join("|", ScGreetings.HelloPools) + "] [id|name] | hello back [on|off] | opener [id|name]"
                   // round vo10: morale; vo11: hello, opener; vo12: where; vo13: activity
                   + " | activity [<gym|range|latrine> <phase> [id|name]]]");
        }

        /// <summary>
        /// Round MP2: sc voice's machine-local part - stop, rescan, play &lt;line&gt; [id|name] - shared with scl voice (scl: plain
        /// "scl voice" is the status, and anything else its usage). False: not one of them (sc only).
        /// </summary>
        private static bool VoiceLocalCmd(List<string> p, bool scl)
        {
            string a = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (scl && a == "")
            {
                Output("[SC] voice: " + ScVoice.Status());
                Output("[SC] voice gate: " + ScVoice.GateStatus());
                Output("[SC] voice: " + ScVoice.NetStatus());                // round MP4: the lines this game heard from the server
                return true;
            }
            if (a == "stop") { ScVoice.Stop(); Output("[SC] voice: stopped"); return true; }
            if (a == "rescan") { Output("[SC] voice: " + ScVoice.Rescan()); return true; }
            if (a == "play" && p.Count > 2)
            {
                EntityAlive npc = null;
                if (p.Count > 3) npc = FindBodyNpc(p[3]);
                else
                {
                    EntityPlayer player = Me;                        // round MP2: the sender (scl: this machine's own player)
                    if (player != null) npc = ScVoice.Nearest(player.position, 20f);
                }
                if (npc == null) { Output("[SC] voice: no survivor with a voice " + (p.Count > 3 ? "matches " + p[3] : "within 20 m")); return true; }
                Output("[SC] voice: " + ScVoice.PlayLine(npc, p[2]));
                return true;
            }
            if (a == "where")
            {
                // round vo12: the 3D voice's test aid - that NPC (or the nearest survivor with a voice within 20 m, or raider within
                // TauntMaxMeters - round vo13: the voice's range by default - whichever is nearer) says a line now on this
                // machine, and where it comes from is printed
                EntityPlayer player = Me;                            // the sender (scl: this machine's own player)
                EntityAlive npc = p.Count > 2 ? FindBodyNpc(p[2]) : null;
                if (npc == null && p.Count <= 2 && player != null)
                {
                    EntityAlive s = ScVoice.Nearest(player.position, 20f), r = ScTaunts.NearestRaider(player.position, ScConfig.TauntMaxMeters);
                    npc = s == null ? r : r == null ? s : (s.position - player.position).sqrMagnitude <= (r.position - player.position).sqrMagnitude ? s : r;
                }
                if (npc == null)
                {
                    Output("[SC] voice where: " + (p.Count > 2 ? "no NPC matches " + p[2] : "no survivor with a voice within 20 m and no raider within "
                           + ScConfig.TauntMaxMeters.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m"));
                    return true;
                }
                Output("[SC] voice where: " + ScVoice.Where(npc, player));
                Output("[SC] voice where: " + ScVoice.Status3D());
                return true;
            }
            if (!scl) return false;
            Output("[SC] scl voice [play <line> [id|name] | stop | rescan | where [id|name]]");
            return true;
        }

        /// <summary>
        /// V2's sc voice subcommands (who, greet, chatter, taunt, barks, line; round vo10: morale; round vo11: hello, opener;
        /// round vo13: activity); false when a is none of them.
        /// </summary>
        private static bool VoiceV2Cmd(string a, List<string> p)
        {
            EntityPlayer lp = Me;                                    // round MP2: the sender's surroundings
            switch (a)
            {
                case "who":
                {
                    EntityAlive npc = p.Count > 2 ? FindBodyNpc(p[2]) : null;
                    if (npc == null && p.Count <= 2 && lp != null)
                    {
                        EntityAlive s = ScVoice.Nearest(lp.position, 20f), r = ScTaunts.NearestRaider(lp.position, 40f);
                        npc = s == null ? r : r == null ? s : (s.position - lp.position).sqrMagnitude <= (r.position - lp.position).sqrMagnitude ? s : r;
                    }
                    if (npc == null) { Output("[SC] voice who: " + (p.Count > 2 ? "no NPC matches " + p[2] : "no survivor within 20 m and no raider within 40 m")); return true; }
                    foreach (string line in ScVoice.Who(npc)) Output("[SC] voice who: " + line);
                    return true;
                }
                case "greet":
                {
                    EntityAlive npc = p.Count > 2 ? FindBodyNpc(p[2]) : lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                    if (npc == null) { Output("[SC] voice greet: " + (p.Count > 2 ? "no NPC matches " + p[2] : "no survivor with a voice within 20 m")); return true; }
                    Output("[SC] voice greet: " + ScGreetings.GreetNow(npc, lp));   // round MP4: the sender is greeted (a remote one on their machine)
                    return true;
                }
                case "chatter":
                {
                    EntityAlive npc = p.Count > 2 ? FindBodyNpc(p[2]) : null;
                    if (p.Count > 2 && npc == null) { Output("[SC] voice chatter: no NPC matches " + p[2]); return true; }
                    Output("[SC] voice chatter: " + ScGreetings.ChatterNow(npc, lp));   // round MP4: one near the sender; heard by everyone in earshot
                    return true;
                }
                case "taunt":
                {
                    string ev = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    if (Array.IndexOf(ScTaunts.Events, ev) < 0) { Output("[SC] voice taunt <" + string.Join("|", ScTaunts.Events) + "> [id|name]"); return true; }
                    EntityAlive raider = p.Count > 3 ? FindBodyNpc(p[3]) : lp != null ? ScTaunts.NearestRaider(lp.position, 40f) : null;
                    if (raider == null) { Output("[SC] voice taunt: " + (p.Count > 3 ? "no NPC matches " + p[3] : "no raider within 40 m (sc spawn hostile)")); return true; }
                    Output("[SC] voice taunt: " + ScTaunts.TauntNow(raider, ev));
                    return true;
                }
                case "callout":
                {
                    // round MILVO: one of GRANITE's soldiers calls it out now (the nearest within 40 m, or the one named)
                    string ev = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    if (Array.IndexOf(ScTaunts.SoldierEvents, ev) < 0) { Output("[SC] voice callout <" + string.Join("|", ScTaunts.SoldierEvents) + "> [id|name]"); return true; }
                    EntityAlive soldier = p.Count > 3 ? FindBodyNpc(p[3]) : lp != null ? ScTaunts.NearestSoldier(lp.position, 40f) : null;
                    if (soldier == null) { Output("[SC] voice callout: " + (p.Count > 3 ? "no NPC matches " + p[3] : "no GRANITE soldier within 40 m (sc mil overwatch send)")); return true; }
                    Output("[SC] voice callout: " + ScTaunts.CalloutNow(soldier, ev));
                    return true;
                }
                case "barks":
                    Output("[SC] voice barks: VoiceByRace=" + ScConfig.VoiceByRace + " ScBarks=" + ScConfig.ScBarks + " VoiceBarkSubtitles=" + ScConfig.VoiceBarkSubtitles
                           + " VoiceBarkDebug=" + ScConfig.VoiceBarkDebug + "; " + ScGreetings.Status() + "; " + ScTaunts.Status());
                    Output("[SC] voice barks: said / matched this session: " + ScBarks.Counters());
                    Output("[SC] voice barks: " + ScMoraleVoice.Status(false));      // round vo10: the low-morale lines
                    Output("[SC] voice barks: " + ScOpeners.Status());           // round vo11: the talk openers on this machine
                    Output("[SC] voice barks: " + ScActivityVoice.Status());     // round vo13: the activity lines
                    Output("[SC] voice barks: " + ScVoiceRoutes.Status());       // round m1w
                    Output("[SC] voice barks: " + ScClipCache.Describe());
                    Output("[SC] voice barks: " + ScVoice.NetStatus());          // round MP4: the server's sends (a client's own: scl voice)
                    return true;
                case "morale":
                {
                    // round vo10: the low-morale lines - their state, or one said now (a test aid)
                    string what = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    if (what == "") { Output("[SC] voice morale: " + ScMoraleVoice.Status(true)); return true; }
                    EntityAlive npc = p.Count > 3 ? FindBodyNpc(p[3]) : null;
                    if (p.Count > 3 && npc == null) { Output("[SC] voice morale: no NPC matches " + p[3]); return true; }
                    string said = ScMoraleVoice.ForceNow(what, npc);
                    Output("[SC] voice morale: " + (said ?? "sc voice morale [uneasy|breaking|drop|threat] [id|name]"));
                    return true;
                }
                case "hello":
                {
                    // round vo11: the greetings and openers by mood - their state, the homecoming window, or a pool's line now (a test aid)
                    string what = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    if (what == "")
                    {
                        Output("[SC] voice hello: " + ScGreetings.HelloStatus(lp));
                        Output("[SC] voice hello: " + ScOpeners.Status() + (senderRemote ? " (the server's own talks; your openers are your game's: scl has none)" : ""));
                        return true;
                    }
                    if (what == "back")
                    {
                        string arg = p.Count > 3 ? p[3].ToLowerInvariant() : "on";
                        if (arg != "on" && arg != "off") { Output("[SC] voice hello back [on|off]"); return true; }
                        Output("[SC] voice hello back: " + ScGreetings.SetBack(lp, arg == "on"));
                        return true;
                    }
                    if (Array.IndexOf(ScGreetings.HelloPools, what) < 0) { Output("[SC] voice hello [" + string.Join("|", ScGreetings.HelloPools) + "] [id|name] | hello back [on|off]"); return true; }
                    EntityAlive npc = p.Count > 3 ? FindBodyNpc(p[3]) : lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                    if (npc == null) { Output("[SC] voice hello: " + (p.Count > 3 ? "no NPC matches " + p[3] : "no survivor with a voice within 20 m")); return true; }
                    Output("[SC] voice hello: " + ScGreetings.ForceNow(what, npc, lp));   // the sender hears it (a remote one on their machine)
                    return true;
                }
                case "bye":
                {
                    // round TG1: the goodbyes - their state, or a survivor's goodbye to the sender now (a preview; "say" says it)
                    bool say = p.Count > 2 && p[p.Count - 1].ToLowerInvariant() == "say";
                    int named = p.Count - (say ? 1 : 0);
                    EntityAlive npc = named > 2 ? FindBodyNpc(p[2]) : lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                    Output("[SC] voice bye: " + ScGoodbyes.Status());
                    if (npc == null) { Output("[SC] voice bye: " + (named > 2 ? "no NPC matches " + p[2] : "no survivor with a voice within 20 m")); return true; }
                    Output("[SC] voice bye: " + ScGoodbyes.Preview(npc, lp, say));
                    return true;
                }
                case "opener":
                {
                    // round vo11: a preview of a survivor's next talk opener - nothing is played, rolled or noted
                    EntityAlive npc = p.Count > 2 ? FindBodyNpc(p[2]) : lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                    if (npc == null) { Output("[SC] voice opener: " + (p.Count > 2 ? "no NPC matches " + p[2] : "no survivor with a voice within 20 m")); return true; }
                    Output("[SC] voice opener: " + ScOpeners.Preview(npc, lp));
                    if (senderRemote) Output("[SC] voice opener: seen from the server - your own talks are decided by your game (its copy of the registry), the quiet window too");
                    return true;
                }
                case "activity":
                {
                    // round vo13: the activity lines - their state, or a phase's line now (a test aid: no gap, chance, quiet)
                    string act = p.Count > 2 ? p[2].ToLowerInvariant() : "";
                    if (act == "") { Output("[SC] voice activity: " + ScActivityVoice.Status()); return true; }
                    string ph = p.Count > 3 ? p[3].ToLowerInvariant() : "";
                    if (ScBarks.KeysOf(ScActivityVoice.Family(act, ph)).Count == 0)
                    {
                        Output("[SC] voice activity [gym <start|during|end> | range <start|good|ok|bad|reload|arrows|end> | latrine <start|during|end>] [id|name]");
                        return true;
                    }
                    EntityAlive npc = p.Count > 4 ? FindBodyNpc(p[4]) : lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                    if (npc == null) { Output("[SC] voice activity: " + (p.Count > 4 ? "no NPC matches " + p[4] : "no survivor with a voice within 20 m")); return true; }
                    Output("[SC] voice activity: " + ScActivityVoice.ForceNow(act, ph, npc));   // heard by everyone in earshot
                    return true;
                }
                case "line":
                {
                    if (p.Count < 3) { Output("[SC] voice line <Voice Control's words>"); return true; }
                    string words = string.Join(" ", p.GetRange(2, p.Count - 2).ToArray());
                    EntityAlive npc = lp != null ? ScVoice.Nearest(lp.position, 20f) : null;
                    Output("[SC] voice line: " + ScBarks.Match(npc, words));
                    return true;
                }
            }
            return false;
        }

        /// <summary>E8: the nearest living body of an enclave's people within r metres of the local player, or null. Round MP2: the sender.</summary>
        private static EntityAlive NearestEnclaveBody(float r)
        {
            World w = ScCommunity.World;
            EntityPlayer lp = Me;
            if (w == null || lp == null) return null;
            EntityAlive best = null;
            float bestSq = r * r;
            List<Entity> list = w.Entities.list;
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive e = list[i] as EntityAlive;
                if (e == null || e.IsDead() || ScEnclavePeople.PersonOf(e) == null) continue;
                float sq = (e.position - lp.position).sqrMagnitude;
                if (sq < bestSq) { best = e; bestSq = sq; }
            }
            return best;
        }

        /// <summary>sc skills sim [T1|T2|T3] [n] - n new survivors' starting skills per class tier (all three without a tier).</summary>
        private static void SkillsCmd(List<string> p)
        {
            if (p.Count < 2 || !p[1].Equals("sim", StringComparison.OrdinalIgnoreCase)) { Output("[SC] skills sim [T1|T2|T3] [n]"); return; }
            int n = 1000, tier = -1;
            for (int i = 2; i < p.Count; i++)
            {
                int v;
                string k = p[i].ToLowerInvariant();
                if (k.Length == 2 && k[0] == 't' && k[1] >= '1' && k[1] <= '3') tier = k[1] - '1';
                else if (int.TryParse(k, out v)) n = v;
            }
            n = Math.Max(1, Math.Min(100000, n));
            for (int t = 0; t < 3; t++) if (tier < 0 || tier == t) Output(ScSkills.SimulateStart(t, n));
        }

        /// <summary>
        /// sc loadout <id|name> [weapon] [weapon] [ranged-lead|melee-lead] - an NPC's two weapons, or give it new ones (one
        /// ranged, one melee; a single weapon replaces the one of its kind; a raider's lead may be changed, which puts that
        /// weapon in its hand). sc loadout near [r] - the pairs around the player, with the firearm share. sc loadout sim
        /// [n] [hostile] [T1|T2|T3] [any] - n rolls without making anyone (a class tier; any = ignore the gamestage cap).
        /// </summary>
        private static void LoadoutCmd(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] loadout <id|name> [weapon] [weapon|meleeonly] [ranged-lead|melee-lead] | loadout near [r] | loadout sim [n] [hostile] [T1|T2|T3] [any]"); return; }
            string a = p[1].ToLowerInvariant();
            if (a == "sim")
            {
                int n = 1000, classTier = -1;
                bool hostile = false, anyStage = false;
                for (int i = 2; i < p.Count; i++)
                {
                    int v;
                    string k = p[i].ToLowerInvariant();
                    if (k == "hostile" || k == "raider") hostile = true;
                    else if (k == "any") anyStage = true;
                    else if (k.Length == 2 && k[0] == 't' && k[1] >= '1' && k[1] <= '3') classTier = k[1] - '1';
                    else if (int.TryParse(k, out v)) n = v;
                }
                Output(ScLoadout.Simulate(Math.Max(1, Math.Min(100000, n)), hostile, classTier, anyStage));
                return;
            }
            if (a == "near")
            {
                float r = 40f;
                if (p.Count >= 3) float.TryParse(p[2], out r);
                LoadoutNear(Mathf.Clamp(r, 2f, 400f));
                return;
            }
            EntityAlive e = FindBodyNpc(p[1]);
            if (e == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            if (p.Count >= 3)
            {
                // one catalogue for both sides since M10; only a raider has a lead
                bool raider = ScXnpc.IsRaiderClass(ScCommunity.ClassName(e));
                var change = new Loadout();
                for (int i = 2; i < p.Count; i++)
                {
                    int lead = LeadWord(p[i]);
                    if (lead != Loadout.LeadNone)
                    {
                        if (!raider) { Output("[SC] only a raider has a lead weapon"); return; }
                        change.Lead = lead;
                        continue;
                    }
                    string k = p[i].ToLowerInvariant();
                    if (k == "meleeonly" || k == "melee-only") { change.Ranged = Loadout.NoRanged; continue; }
                    string bad;
                    string tok = ScLoadout.MatchToken(p[i], null, out bad);
                    if (tok == null) { Output("[SC] " + bad); return; }
                    change.Set(ScLoadout.IsRangedToken(tok), tok);
                }
                string why;
                if (!ScLoadout.Set(e, change, out why)) { Output("[SC] " + why); return; }
                if (why != null) Output("[SC] pair set, but re-arming failed: " + why);
            }
            Output(ScLoadout.Describe(e));
        }

        private static void LoadoutNear(float r)
        {
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: around the sender
            if (w == null || player == null) { Output("[SC] no world / player"); return; }
            var list = new List<Entity>();
            w.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(player.position, new Vector3(2f * r, 2f * r, 2f * r)), list);
            int n = 0, fire = 0, none = 0;
            foreach (Entity en in list)
            {
                EntityAlive e = en as EntityAlive;
                if (e == null || e is EntityPlayer || e.IsDead() || (e.position - player.position).magnitude > r) continue;
                string cls = ScCommunity.ClassName(e);
                if (!ScLoadout.IsBodyClass(cls)) continue;
                Loadout l = ScLoadout.Current(e);
                n++;
                if (l == null) none++;
                else if (ScLoadout.IsFirearm(l.Ranged)) fire++;
                ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
                Output("[SC] " + e.entityId + " " + ScCommunity.DisplayName(e) + " (" + cls + ") " + (l != null ? l.ToString() : "no pair")
                       + " - holding " + (held != null && !held.IsEmpty() && held.ItemClass != null ? held.ItemClass.GetItemName() : "nothing"));
            }
            Output("[SC] " + n + " survivor(s)/raider(s) carrying a pair within " + r + " m, " + fire + " with a firearm ("
                   + (n - none > 0 ? (100.0 * fire / (n - none)).ToString("0.0") : "0") + "%; configured, of those with a ranged weapon: survivors "
                   + (100f * ScConfig.SurvivorFirearmChance).ToString("0.0") + "%, raiders " + (100f * ScConfig.RaiderFirearmChance).ToString("0.0") + "%)"
                   + (none > 0 ? ", " + none + " without a pair" : ""));
        }

        /// <summary>sc arms <id|name> [melee|ranged] - put one of the NPC's two weapons in its hand (debug; W4 automates it).</summary>
        private static void ArmsCmd(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] arms <id|name> [melee|ranged]"); return; }
            EntityAlive e = FindBodyNpc(p[1]);
            if (e == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            if (p.Count >= 3)
            {
                string k = p[2].ToLowerInvariant();
                if (k != "melee" && k != "ranged") { Output("[SC] arms <id|name> [melee|ranged]"); return; }
                string why;
                if (!ScLoadout.Arm(e, k == "ranged", out why)) { Output("[SC] " + why); return; }
            }
            Output(ScLoadout.Describe(e));
        }

        /// <summary>A loaded NPC by member id/name, entity id, or display-name substring (any survivor within 200 m).</summary>
        /// <summary>
        /// Test helper: joins a survivor without the favour (the same ScCommunity.Join the dialog ends in, with every
        /// other check intact - a home, room on the roster, hireable, not someone else's hire).
        /// </summary>
        private static void RecruitCmd(List<string> p)
        {
            EntityAlive npc = p.Count > 1 ? FindSurvivor(p[1]) : null;
            EntityPlayer lp = Me;                    // round MP2: the sender recruits
            if (npc == null || lp == null) { Output("[SC] usage: sc recruit <id|name> - joins a loaded survivor without the favour (testing)"); return; }
            // round FV6 (the review of 68f2de84, SF3): a partner favor's two join together, in her talk - never one
            // alone here.
            if (ScFavorPartner.InPairAnywhere(npc.entityId))
            {
                Output("[SC] refused: " + ScCommunity.DisplayName(npc) + " is one of a partner favor's two - they join together (\"You're both home."
                       + " Come join my community.\" in her talk; sc favor partner lists them)");
                return;
            }
            string error;
            bool ok = ScCommunity.Join(npc, lp, out error);   // round MP2: the sender
            Output("[SC] " + (ok ? ScCommunity.DisplayName(npc) + " joined the community (entity " + npc.entityId + ")"
                                 : "refused: " + Localization.Get(error ?? "scInternal")));
        }

        private static EntityAlive FindSurvivor(string key)
        {
            Member m = FindMember(key);
            if (m != null) { EntityAlive e = ScCommunity.FindNpc(m.Id); if (e != null) return e; }
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: around the sender
            if (w == null || player == null) return null;
            int id;
            if (int.TryParse(key, out id)) return ScNpc.As(w.GetEntity(id));
            var list = new List<Entity>();
            // both framework classes derive from EntityTrader; the filter below keeps only them (vanilla traders are not survivors)
            w.GetEntitiesInBounds(typeof(EntityTrader), new Bounds(player.position, new Vector3(400f, 400f, 400f)), list);
            for (int i = 0; i < list.Count; i++)
            {
                EntityAlive s = ScNpc.As(list[i]);
                if (s != null && !s.IsDead() && ScCommunity.DisplayName(s).IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return s;
            }
            return null;
        }

        /// <summary>
        /// sc look <id|name> - a new face (same sex, same clothes) for a loaded survivor wearing the player's body.
        /// sc look <id|name> tone (round 32c) - keeps the face and gives a Vanity Vault survivor a tone that suits it (LookTone).
        /// </summary>
        private static void LookCmd(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] look <id|name> [tone] | look sim [n] [male|female]"); return; }
            if (p[1].Equals("sim", StringComparison.OrdinalIgnoreCase))
            {
                // round HS1: n new faces of each sex rolled without making anyone (both unless male or female is given) - the
                // bald shares, the men's long-hair share and their no-roll styles (none expected)
                int n = 1000, v;
                bool men = true, women = true;
                for (int i = 2; i < p.Count; i++)
                {
                    if (p[i].Equals("female", StringComparison.OrdinalIgnoreCase)) { men = false; women = true; }
                    else if (p[i].Equals("male", StringComparison.OrdinalIgnoreCase)) { men = true; women = false; }
                    else if (int.TryParse(p[i], out v)) n = v;
                }
                foreach (string line in ScLooks.SimulateHair(Math.Max(1, Math.Min(20000, n)), men, women)) Output(line);
                return;
            }
            EntityAlive npc = FindSurvivor(p[1]);
            if (npc == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            if (!ScLooks.IsSurvivor(npc)) { Output("[SC] " + ScCommunity.DisplayName(npc) + " does not wear the player's body"); return; }
            if (p.Count > 2)
            {
                if (p[2].Equals("tone", StringComparison.OrdinalIgnoreCase)) LookTone(npc);
                else Output("[SC] look <id|name> [tone] | look sim [n] [male|female]");
                return;
            }
            Look old = ScLooks.Get(npc);
            Look look = ScLooks.Roll(old != null ? old.Male : npc.IsMale, ScCommunity.World.GetGameRandom(), false,
                                     ScXnpc.IsRaiderClass(ScCommunity.ClassName(npc)));   // a raider's paints from the raider lists
            if (old != null) { look.Classic = old.Classic; for (int i = 0; i < Look.Places; i++) { look.Gear[i] = old.Gear[i]; look.Quality[i] = old.Quality[i]; } }
            Member m = ScRegistry.GetMember(npc.entityId);
            if (m != null) m.Look = look;
            Prospect pr = ScRegistry.GetProspect(npc.entityId);
            if (pr != null) pr.Look = look;
            ScLooks.Apply(npc, look);
            ScRegistry.SaveAtomic();
            Output("[SC] " + ScCommunity.DisplayName(npc) + ": " + ScLooks.Describe(look));
        }

        /// <summary>
        /// Round 32c, sc look <id|name> tone: the opt-in aid for one already-met Vanity Vault survivor whose tone does not suit
        /// their face (a Black face with light skin, a White or Asian face with dark skin). The face stays; the tone becomes one
        /// of the face race's SurvivorTonesByFace set (ScLooks.SuitedTone: kept when it already is one, else a stable pick by
        /// the look), the natural hair color follows it (Validate's fix, its looks: line), and the look goes into whichever
        /// record holds this survivor - a member, a prospect, an enclave's or a band's person - and is saved; the body is
        /// rebuilt as sc look does (the portrait follows the look's new key). Refused for a creator face, a vanilla race, a
        /// variant outside 1-16, or without Vanity Vault's tones. Never run by itself.
        /// </summary>
        private static void LookTone(EntityAlive npc)
        {
            string name = ScCommunity.DisplayName(npc);
            Look old = ScLooks.Get(npc);
            if (old == null) { Output("[SC] " + name + " has no look of SC's"); return; }
            List<string> tones = null;
            try { tones = SDCSDataUtils.GetRaceList(old.Male); }
            catch (Exception e) { ScLog.Once("look-tone-list", e); }
            if (!ScLooks.HasTone(tones)) { Output("[SC] the game's skins are not Vanity Vault's tones (is Vanity Vault installed?) - nothing to do"); return; }
            string why;
            string tone = ScLooks.SuitedTone(old, tones, out why);
            string before = ScLooks.Describe(old);
            if (tone == null) { Output("[SC] " + name + ": " + why + " - not re-toned (" + before + ")"); return; }
            if (string.Equals(tone, (old.Race ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) { Output("[SC] " + name + ": skin " + old.Race + " " + why + " (face " + old.Variant + " " + ScLooks.FaceRace(old.Variant) + ") - unchanged"); return; }
            Look look = old.Clone();
            look.Race = tone;
            look.Validated = false;     // Apply validates it again: the natural hair color for the new tone (and face)
            int records = 0;
            Member m = ScRegistry.GetMember(npc.entityId);
            if (m != null) { m.Look = look; records++; }
            Prospect pr = ScRegistry.GetProspect(npc.entityId);
            if (pr != null) { pr.Look = look; records++; }
            EncPerson ep = ScEnclavePeople.PersonOf(npc);
            if (ep != null && ep.Who != null) { ep.Who.Look = look; records++; }
            BandPerson bp = ScBands.PersonOf(npc);
            if (bp != null && bp.Who != null) { bp.Who.Look = look; records++; }
            ScLooks.Apply(npc, look);
            ScRegistry.SaveAtomic();
            ScLog.Out("looks: " + name + " (" + npc.entityId + ") re-toned by sc look tone: " + old.Race + " -> " + look.Race + " (face " + look.Variant + " "
                      + ScLooks.FaceRace(look.Variant) + ")" + (records == 0 ? ", no record (kept with the save while the world saves the body)" : ""));   // round lk1 (review): ScLookKeep
            Output("[SC] " + name + " before: " + before);
            // round lk1 (review): a record-less body's look is kept with the save (ScLookKeep) while the world saves the body
            Output("[SC] " + name + " after:  " + ScLooks.Describe(look) + (records == 0 ? " (no record: kept with the save while the world saves the body)" : " (saved)"));
        }

        /// <summary>
        /// sc paint <id|name> [body <id> | face <id> | tattoo <shape>[/ink] | none | roll] - a loaded survivor's Vanity
        /// Vault paints (ScVanity): with the name alone, theirs and what the lists offer; otherwise set (a body paint brings
        /// its set's face paint), clear or re-roll them (roll uses the chances, so often nothing) and rebuild the body.
        /// Names may have spaces; a tattoo's ink follows a '/': sc paint Ana tattoo Maori 03/Royal Lapis.
        /// </summary>
        private static void PaintCmd(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] paint <id|name> [body <id> | face <id> | tattoo <shape>[/ink] | none | roll]"); return; }
            EntityAlive npc = FindSurvivor(p[1]);
            if (npc == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            Look look = ScLooks.IsSurvivor(npc) ? ScLooks.Get(npc) : null;
            if (look == null) { Output("[SC] " + ScCommunity.DisplayName(npc) + " does not wear the player's body"); return; }
            if (p.Count == 2)
            {
                Output("[SC] " + ScCommunity.DisplayName(npc) + ": " + ScLooks.DescribePaints(look));
                Output("[SC] " + ScVanity.Report(look.Male));
                return;
            }
            if (!ScVanity.Ready) { Output("[SC] Vanity Vault is not loaded - no paints"); return; }
            string arg = p.Count > 3 ? string.Join(" ", p.GetRange(3, p.Count - 3).ToArray()).Trim() : "";
            switch (p[2].ToLowerInvariant())
            {
                case "none":
                    look.BodyPaint = look.FacePaint = look.Tattoo = "";
                    break;
                case "roll":
                    ScVanity.Roll(look, ScCommunity.World.GetGameRandom(), ScXnpc.IsRaiderClass(ScCommunity.ClassName(npc)));
                    break;
                case "body":
                    string body = ScVanity.BodyKey(arg);
                    if (body == null) { Output("[SC] Vanity Vault has no body paint '" + arg + "'"); return; }
                    if (!ScVanity.BodyFits(body, look.Male)) { Output("[SC] " + body + " has no " + (look.Male ? "male" : "female") + " version"); return; }
                    look.BodyPaint = body;
                    look.FacePaint = ScVanity.FaceFor(body) ?? "";   // the set's face paint; none for a body outside the lists
                    if (look.FacePaint.Length == 0 && !ScVanity.ListedAlone(body)) Output("[SC] note: " + body + " goes on without a face paint");
                    break;
                case "face":
                    string face = ScVanity.FaceKey(arg);
                    if (face == null) { Output("[SC] Vanity Vault has no face paint '" + arg + "'"); return; }
                    if (!ScVanity.FaceFits(face, look.Male)) { Output("[SC] " + face + " has no " + (look.Male ? "male" : "female") + " version"); return; }
                    look.FacePaint = face;
                    break;
                case "tattoo":
                    int slash = arg.IndexOf('/');
                    string shape = slash >= 0 ? arg.Substring(0, slash).Trim() : arg;
                    List<string> inks = ScXnpc.IsRaiderClass(ScCommunity.ClassName(npc)) ? ScConfig.RaiderTattooInks : ScConfig.SurvivorTattooInks;
                    string ink = slash >= 0 ? arg.Substring(slash + 1).Trim() : (inks.Count > 0 ? inks[0] : "No Color");
                    string tattoo = ScVanity.TattooId(shape, ink, ScConfig.TattooMode);
                    if (tattoo == null) { Output("[SC] Vanity Vault has no tattoo '" + shape + "'"); return; }
                    look.Tattoo = tattoo;
                    break;
                default:
                    Output("[SC] paint <id|name> [body <id> | face <id> | tattoo <shape>[/ink] | none | roll]");
                    return;
            }
            // the record takes this look (right after a respawn the body's look is still a copy of it), as sc look does
            Member m = ScRegistry.GetMember(npc.entityId);
            if (m != null) m.Look = look;
            Prospect pr = ScRegistry.GetProspect(npc.entityId);
            if (pr != null) pr.Look = look;
            ScLooks.Rebuild(npc);
            ScRegistry.SaveAtomic();
            Output("[SC] " + ScCommunity.DisplayName(npc) + ": " + ScLooks.DescribePaints(look) + " (body rebuilt)");
        }

        /// <summary>
        /// sc gear <id|name> <Set|Outfit|none> - dress a loaded survivor in a whole vanilla armor set or mod outfit (or strip
        /// them). sc gear sim [n] [hostile] [T1|T2|T3] [any] [male|female] - n clothes rolls without making anyone. Round AO1:
        /// sc gear auto - the automatic outfits (ScAutoOutfits.Report). Dressing takes three words, so "auto" alone is never a name.
        /// </summary>
        private static void Gear(List<string> p)
        {
            if (p.Count == 2 && p[1].Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                foreach (string line in ScAutoOutfits.Report()) Output(line);
                return;
            }
            if (p.Count >= 2 && p[1].Equals("sim", StringComparison.OrdinalIgnoreCase))
            {
                int n = 1000, classTier = -1, sex = 0;
                bool hostile = false, anyStage = false;
                for (int i = 2; i < p.Count; i++)
                {
                    int v;
                    string k = p[i].ToLowerInvariant();
                    if (k == "hostile" || k == "raider") hostile = true;
                    else if (k == "any") anyStage = true;
                    else if (k == "male") sex = 1;
                    else if (k == "female") sex = 2;
                    else if (k.Length == 2 && k[0] == 't' && k[1] >= '1' && k[1] <= '3') classTier = k[1] - '1';
                    else if (int.TryParse(k, out v)) n = v;
                }
                // a class tier rolls as that class (ScLoadout.TierCap); without one, a T3 class spawned now, which the
                // gamestage brings down (Patch_ClassByGamestage) unless any
                int band = classTier >= 0 ? classTier : anyStage ? 2 : ScLoadout.GamestageTier();
                Output(ScLooks.SimulateGear(Math.Max(1, Math.Min(100000, n)), hostile, band, sex));
                return;
            }
            if (p.Count < 3)
            {
                Output("[SC] " + ScClassic.Line());      // round CC1
                Output("[SC] gear <id|name> <Set|Outfit|none> | gear sim [n] [hostile] [T1|T2|T3] [any] [male|female] | gear auto   sets: " + string.Join(",", ScConfig.SurvivorGearSets.ToArray())
                       + "   outfits: " + string.Join(",", ScLooks.InstalledOutfits(false).ToArray())
                       + "   automatic (sc gear auto): " + string.Join(",", ScAutoOutfits.All.ConvertAll(o => o.Id).ToArray()));   // round AO1
                return;
            }
            EntityAlive npc = FindSurvivor(p[1]);
            if (npc == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            Look look = ScLooks.Get(npc);
            if (look == null) { Output("[SC] " + ScCommunity.DisplayName(npc) + " does not wear the player's body"); return; }
            if (ScClassic.On && (p[2].Equals("new", StringComparison.OrdinalIgnoreCase) || ScClassic.HasUniform(p[2])))      // round CC1: another outfit of garments, or a uniform
            {
                string cls = ScCommunity.ClassName(npc);
                bool was = look.Classic;
                look.Classic = false;
                if (!(ScClassic.HasUniform(p[2]) ? ScClassic.Uniform(look, p[2], 5) : ScClassic.Give(look, cls, ScXnpc.IsRaiderClass(cls), ScCommunity.World.GetGameRandom().RandomRange(int.MaxValue))))
                {
                    look.Classic = was;
                    Output("[SC] the Classic Clothing System has no outfit for " + ScCommunity.DisplayName(npc));
                    return;
                }
            }
            else if (ScClassic.Wears(look) && !p[2].Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                Output("[SC] " + ScCommunity.DisplayName(npc) + " wears the Classic Clothing System's clothes: sc gear " + p[1] + " new | none | a uniform (sc gear names them)");
                return;
            }
            else if (!ScLooks.WearSet(look, p[2], ScCommunity.World.GetGameRandom())) { Output("[SC] no armor set or installed outfit '" + p[2] + "' for a " + (look.Male ? "man" : "woman") + " (sc gear lists them)"); return; }
#if SC_V34
            ScWardrobe.ClearWorn(ScRegistry.GetMember(npc.entityId));   // round n12 review: no slot is a Wardrobe copy any more
#endif
            ScLooks.SyncGear(npc, look);
            ScRegistry.SaveAtomic();
            Output("[SC] " + ScCommunity.DisplayName(npc) + " wears [" + look.EncodeGear() + "]");
        }

        /// <summary>sc aim [id|name]: the aim pose's hook counters and every NPC in a ranged fight, or one NPC in detail.
        /// An id also finds raiders, which are not framework NPCs (ScNpc).</summary>
        private static void AimCmd(List<string> p)
        {
            EntityAlive e = null;
            if (p.Count >= 2)
            {
                int id;
                if (int.TryParse(p[1], out id)) e = ScCommunity.World != null ? ScCommunity.World.GetEntity(id) as EntityAlive : null;
                else e = FindSurvivor(p[1]);
                if (e == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            }
            Output(ScAim.Describe(e));
        }

        /// <summary>sc anim <id|name> - what drives a survivor's animator (diagnostic).</summary>
        private static void Anim(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] anim <id|name>"); return; }
            EntityAlive npc = FindSurvivor(p[1]);
            if (npc == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            var sb = new StringBuilder();
            EModelBase em = npc.emodel;
            EModelSDCS sdcs = em as EModelSDCS;
            sb.Append("[SC] ").Append(ScCommunity.DisplayName(npc)).Append(" id ").Append(npc.entityId).Append(" class ").Append(ScCommunity.ClassName(npc))
              .Append(" alive=").Append(npc.IsAlive()).Append(" hp=").Append(npc.Health).Append(" rootMotion=").Append(npc.RootMotion).Append(" remote=").Append(npc.isEntityRemote)
              .Append(" speedFwd=").Append(npc.speedForward.ToString("0.00")).Append(" isMale=").Append(npc.IsMale).Append('\n');
            sb.Append(" emodel=").Append(em != null ? em.GetType().Name : "null").Append(" visible=").Append(em != null && em.visible).Append(" fpv=").Append(em != null && em.IsFPV)
              .Append(" modelName=").Append(em != null ? (em.modelName ?? "-") : "-").Append(" playerModel=").Append(sdcs != null && sdcs.playerEntity != null)
              .Append(" rig=").Append(sdcs != null && sdcs.baseRig != null ? sdcs.baseRig.name + (sdcs.baseRig.activeInHierarchy ? " active" : " INACTIVE") : "null").Append('\n');
            AvatarController ac = em != null ? em.avatarController : null;
            LegacyAvatarController lac = ac as LegacyAvatarController;
            sb.Append(" controller=").Append(ac != null ? ac.GetType().Name : "null").Append(" enabled=").Append(ac != null && ac.enabled).Append(" visibleFlag=").Append(lac != null && lac.m_bVisible)
              .Append(" biped=").Append(lac != null && lac.bipedTransform != null ? lac.bipedTransform.name + (lac.bipedTransform.gameObject.activeInHierarchy ? " active" : " INACTIVE") : "null").Append('\n');
            Animator a = ac != null ? ac.anim : null;
            if (a == null) sb.Append(" animator=null");
            else
            {
                sb.Append(" animator on '").Append(a.gameObject.name).Append("' enabled=").Append(a.enabled).Append(" activeAndEnabled=").Append(a.isActiveAndEnabled).Append(" speed=").Append(a.speed)
                  .Append(" controller=").Append(a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "NULL")
                  .Append(" avatar=").Append(a.avatar != null ? a.avatar.name + (a.avatar.isValid ? " valid" : " INVALID") : "NULL")
                  .Append(" layers=").Append(a.layerCount).Append(" culling=").Append(a.cullingMode).Append('\n');
                if (sdcs != null && sdcs.baseRig != null)
                {
                    Animator ra = sdcs.baseRig.GetComponent<Animator>();
                    sb.Append(" rig root animator=").Append(ra == null ? "none" : (ra == a ? "same" : "DIFFERENT (" + ra.gameObject.name + ")")).Append('\n');
                }
                try
                {
                    if (a.isActiveAndEnabled && a.layerCount > 0)
                    {
                        sb.Append(" layer0 clips:");
                        foreach (AnimatorClipInfo c in a.GetCurrentAnimatorClipInfo(0)) sb.Append(' ').Append(c.clip != null ? c.clip.name : "?").Append('(').Append(c.weight.ToString("0.00")).Append(')');
                        sb.Append('\n');
                    }
                    int n = 0;
                    foreach (AnimatorControllerParameter prm in a.parameters)
                    {
                        if (n++ >= 40) { sb.Append(" ..."); break; }
                        sb.Append(' ').Append(prm.name).Append('=');
                        switch (prm.type)
                        {
                            case AnimatorControllerParameterType.Bool: sb.Append(a.GetBool(prm.nameHash)); break;
                            case AnimatorControllerParameterType.Int: sb.Append(a.GetInteger(prm.nameHash)); break;
                            case AnimatorControllerParameterType.Float: sb.Append(a.GetFloat(prm.nameHash).ToString("0.00")); break;
                            default: sb.Append('T'); break;
                        }
                    }
                }
                catch (Exception e) { sb.Append(" (param read failed: ").Append(e.Message).Append(')'); }
            }
            foreach (string line in sb.ToString().Split('\n')) Output(line);
        }

        private static Member FindMember(string key)
        {
            int id;
            if (int.TryParse(key, out id)) return ScRegistry.GetMember(id);
            foreach (var m in ScRegistry.Members.Values)
                if (m.Name != null && m.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return m;
            return null;
        }

        private static void Xp(List<string> p)
        {
            int n;
            if (p.Count < 4 || !int.TryParse(p[3], out n)) { Output("[SC] xp <id|name> <cardio|wits|fighting|shooting|spec> <n>"); return; }
            Member m = FindMember(p[1]);
            if (m == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            Skill s;
            if (p[2].Equals("spec", StringComparison.OrdinalIgnoreCase)) ScSkills.AddSpecialtyXp(m, n);
            else if (ScNames.TrySkill(p[2], out s)) ScSkills.AddXp(m, s, n);
            else { Output("[SC] unknown skill '" + p[2] + "'"); return; }
            EntityAlive npc = ScCommunity.FindNpc(m.Id);      // never whatever holds an offline runner's id
            if (npc != null) ScSkills.StampCvars(m, npc);
            ScRegistry.SaveAtomic();
            Output("[SC] " + m.Name + ": cardio " + m.Stars(Skill.Cardio) + " wits " + m.Stars(Skill.Wits) + " fighting " + m.Stars(Skill.Fighting)
                   + " shooting " + m.Stars(Skill.Shooting) + " " + m.Specialty + " " + m.SpecLevel
                   + (npc != null ? " | cvars melee+" + npc.Buffs.GetCustomVar("sc_dmgmelee") + " ranged+" + npc.Buffs.GetCustomVar("sc_dmgranged") + " speed+" + npc.Buffs.GetCustomVar("sc_speed") + " hp+" + npc.Buffs.GetCustomVar("sc_hp") + " maxhp " + npc.Stats.Health.Max : " | not loaded"));
        }

        private static void Injure(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] injure <id|name>"); return; }
            Member m = FindMember(p[1]);
            if (m == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            m.Injured = !m.Injured;
            ScRegistry.SaveAtomic();
            Output("[SC] " + m.Name + " injured = " + m.Injured);
        }

#if SC_V34
        // ------------------------------------------------------------------ round FA2a: the Infirmary and latrine sickness ----

        /// <summary>
        /// sc sick: the community's sick and the roll's figures; sc sick &lt;id|name&gt; makes her sick (LatrineSickDays) or well; sc sick
        /// &lt;id|name&gt; &lt;days&gt; sets her days (0: well); sc sick roll rolls the rollover's sickness now (the latrines as they are).
        /// </summary>
        private static void SickCmd(List<string> p)
        {
            if (!ScRegistry.Loaded) { Output("[SC] no registry"); return; }
            if (p.Count < 2) { Output("[SC] " + ScSickness.ConsoleLine()); return; }
            if (p[1].Equals("roll", StringComparison.OrdinalIgnoreCase))
            {
                var lines = new System.Text.StringBuilder();
                World w = ScCommunity.World;
                int n = ScSickness.Roll(ScCommunity.Today, lines, null, w != null ? w.GetGameRandom() : null);
                ScMorale.Recompute();
                ScRegistry.SaveAtomic();
                Output("[SC] sickness roll: " + n + " fell sick" + (lines.Length > 0 ? " - " + lines : "") + (ScConfig.LatrineSickness ? "" : " (LatrineSickness is off)"));
                Output("[SC] " + ScSickness.ConsoleLine());
                return;
            }
            Member m = FindMember(p[1]);
            if (m == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            int days;
            if (p.Count > 2) { if (!int.TryParse(p[2], out days)) { Output("[SC] sick <id|name> [days] (0: well) | sick roll"); return; } }
            else days = m.Sick > 0 ? 0 : Math.Max(1, ScConfig.LatrineSickDays);
            m.Sick = Math.Max(0, Math.Min(days, 365));
            if (m.Sick > 0 && ScWork.OnWorkShift(m.Id)) ScWork.End(m, ScCommunity.FindNpc(m.Id), "sick", true);   // FA2a re-check: a talk keeps its link
            ScMorale.Recompute();
            ScRegistry.SaveAtomic();
            Output("[SC] " + m.Name + (m.Sick > 0 ? " is sick for " + m.Sick + " day(s)" : " is well") + (ScConfig.LatrineSickness ? "" : " (LatrineSickness is off: nobody counts as sick)")
                   + "; mood " + m.Mood);
        }

        /// <summary>
        /// sc facility infirmary: the care now, the sick and Dry out; ... treat runs Treat everyone for you (once a day); ... treat
        /// reset allows it again today; ... dryout &lt;id|name&gt; starts or stops her Dry out as the tab does; ... dryout &lt;id|name&gt;
        /// &lt;days&gt; sets her days done (-1: not drying out; DryOutDays or more: done now). Round FA2b: ... patients lists the patients
        /// (walking or lying, the bed, the curtain) and why each sick or injured member is not one; ... rounds shows the medic's rounds,
        /// ... rounds now makes one due at once.
        /// </summary>
        private static void InfirmaryCmd(List<string> p)
        {
            string what = p.Count > 2 ? p[2].ToLowerInvariant() : "";
            if (what == "treat")
            {
                if (p.Count > 3 && p[3].Equals("reset", StringComparison.OrdinalIgnoreCase))
                {
                    ScRegistry.Community.FacDays.Remove(ScInfirmary.Id);
                    ScRegistry.SaveAtomic();
                    Output("[SC] Treat everyone may be used again today");
                    return;
                }
                string msg;
                bool ok = ScInfirmary.Treat(Me, out msg);
                Output("[SC] Treat everyone: " + (ok ? "" : "refused - ") + msg);
                return;
            }
            // round FA2b: the patients and the medic's rounds
            if (what == "patients") { ScPatients.ConsolePatients(Output); return; }
            if (what == "rounds") { ScPatients.ConsoleRounds(p.Count > 3 && p[3].Equals("now", StringComparison.OrdinalIgnoreCase), Output); return; }
            if (what == "dryout")
            {
                Member m = p.Count > 3 ? FindMember(p[3]) : null;
                if (m == null) { Output("[SC] usage: sc facility infirmary dryout <id|name> [days done, -1 to stop]"); return; }
                int days;
                if (p.Count > 4 && int.TryParse(p[4], out days))
                {
                    if (days < 0) { m.DryOut = -1; m.DrankDay = ScCommunity.Today; Output("[SC] " + m.Name + " is not drying out"); }
                    else if (ScConfig.DryOutDays > 0 && days >= ScConfig.DryOutDays) { string t = ScInfirmary.Done(m); Output("[SC] " + m.Name + " dried out: " + (t.Length > 0 ? t + " gone" : "she had no known drinker trait")); }
                    else { m.DryOut = days; Output("[SC] " + m.Name + " has dried out " + days + " of " + ScConfig.DryOutDays + " day(s)"); }
                    ScRegistry.SaveAtomic();
                    return;
                }
                string msg;
                bool ok = ScInfirmary.StartOrStop(m, Me, out msg);
                Output("[SC] Dry out: " + (ok ? "" : "refused - ") + msg);
                return;
            }
            Output("[SC] " + ScInfirmary.ConsoleLine());
            Output("[SC] " + ScSickness.ConsoleLine());
            FacState s = ScFacilityKinds.State(ScInfirmary.Id);
            string needs = ScInfirmary.NeedsText(s, ScFacilityKinds.Bought(ScInfirmary.Id), ScFacilityKinds.Top(ScInfirmary.Id));
            if (needs.Length > 0) Output("[SC] " + needs);
            Output("[SC] usage: sc facility infirmary [treat [reset] | dryout <id|name> [days] | patients | rounds [now]] - sc facility setlevel infirmary <n>, sc sick");
        }
#endif

        private static void RunnersCmd()
        {
            // round MP5 (part N): the sender - a client's own player too (ScRunners.Describe takes any player: the distance, ring and
            // view distance are theirs, from the observer the server keeps for them; each line also says who keeps the runner)
            EntityPlayer player = Me;
            int n = 0;
            foreach (var m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.OnRun) continue;
                n++;
                if (ScRunners.IsPhysical(m)) Output("[SC] " + ScRunners.Describe(m, player));
#if SC_V34
                else if (ScMining.IsDig(m)) Output("[SC] " + m.Name + " [" + m.Id + "] hidden " + ScMining.Key(m.RunJob) + " run, resolves on day " + m.RunEndDay + ScMining.DescribeRun(m));
#endif
                else Output("[SC] " + m.Name + " [" + m.Id + "] hidden (legacy) run for " + m.RunKind + ", resolves on day " + m.RunEndDay);
            }
            Output("[SC] " + n + " runner(s) out; physical runs " + (ScConfig.PhysicalRuns ? "on" : "OFF") + ", offline pace " + ScConfig.RunWalkMps + " m/s, "
                   + ScConfig.RunMinDist + "-" + ScConfig.RunMaxDist + " m, " + ScConfig.RunSiteHours + " h at the site");
            ScRunCars.Report(line => Output(line));          // round RD2: the run cars' settings, counters and latest steps
#if SC_V34
            // round 33c (M33): hauls still to be put away, and the mining counters
            foreach (var m in ScRegistry.Members.Values)
                if (!string.IsNullOrEmpty(m.RunHaul) && !(m.Status == MemberStatus.OnRun && m.RunLeg != RunLeg.Back))
                    Output("[SC] " + m.Name + " [" + m.Id + "] has a haul to put away (" + m.Status + "): " + m.RunHaul);
            Output("[SC] mining runs " + (ScConfig.MiningRuns ? "on" : "OFF") + ", " + ScMining.SiteHours() + " h at the spot; counters: " + ScMining.Counters());
            // round RC1: loot still to put away, and the site clear's state and counters
            foreach (var m in ScRegistry.Members.Values)
                if (!string.IsNullOrEmpty(m.RunLoot) && !(m.Status == MemberStatus.OnRun && m.RunLeg != RunLeg.Back))
                    Output("[SC] " + m.Name + " [" + m.Id + "] has site loot to put away (" + m.Status + "): " + m.RunLoot);
            Output("[SC] site clear " + (ScConfig.RunSiteClear ? "on" : "OFF") + ", Route A " + Patches_SiteClear.State + ", loot cap "
                   + (ScConfig.RunLootCapPoints > 0 ? ScConfig.RunLootCapPoints + " points" : "none") + "; counters: " + ScSiteClear.Counters()
                   + " (sc run <name> why: every rule for one runner)");
#endif
        }

        /// <summary>
        /// sc run &lt;member&gt; recall | home | skip | offline | hurt [share] - drive a physical run (tests). Round RC1:
        /// clear [a|b|stop] starts her site clear now (the route the rules pick, or the one given) or stops it; why says every
        /// rule.
        /// </summary>
        private static void RunControl(Member m, string sub, string arg)
        {
            EntityPlayer player = Me;                // round MP2: the sender
            World w = ScCommunity.World;
            if (!ScRunners.IsPhysical(m) || w == null) { Output("[SC] " + m.Name + " is not on a physical run"); return; }
            EntityAlive npc = m.Offline ? null : ScNpc.As(w.GetEntity(m.Id));
            switch (sub)
            {
#if SC_V34
                case "clear":
                    // round RC1: start (or stop) her site clear now - her body must be at her site in the world
                    if (m.RunLeg != RunLeg.AtSite) { Output("[SC] " + m.Name + " is not at her site (" + m.RunLeg + ")"); break; }
                    Output("[SC] " + ScSiteClear.ConsoleStart(m, arg));
                    break;
                case "why":
                    Output("[SC] " + m.Name + " (" + m.RunLeg + (m.Offline ? ", offline" : "") + ") - " + ScSiteClear.Why(m));
                    break;
#endif
                case "recall":
                {
                    string err;
                    bool ok = ScRunners.Recall(m, player, out err);
                    Output("[SC] " + (ok ? m.Name + " turns for home carrying " + m.RunCarry : "refused: " + Localization.Get(err ?? "scInternal")));
                    break;
                }
                case "home":
                    // the op1 review's NIT: ForceHome only ever brings in a posting traveler waiting at the gate
                    if (m.Status == MemberStatus.Transit && m.RunLeg != RunLeg.Back) { Output("[SC] " + m.Name + " is on a posting journey (" + m.RunLeg + ") - sc outpost skip " + m.Name + " ends its leg instead"); break; }
                    if (npc != null && !ScRunners.GoOffline(w, m, npc, "console home", false)) { Output("[SC] could not take " + m.Name + " offline"); break; }
                    ScRunners.ForceHome(m, player);
                    Output("[SC] " + (ScRegistry.GetMember(m.Id) == m ? m.Name + " is at the gate (" + m.RunLeg + ")" : m.Name + " did not make it (the run's dice)"));
                    break;
                case "offline":
                    if (npc == null) { Output("[SC] " + m.Name + " is already offline"); break; }
                    Output("[SC] " + (ScRunners.GoOffline(w, m, npc, "console", false) ? m.Name + " went offline" : "could not capture " + m.Name));
                    break;
                case "skip":
                    if (npc != null && !ScRunners.GoOffline(w, m, npc, "console skip", false)) { Output("[SC] could not take " + m.Name + " offline"); break; }
                    if (m.RunLeg == RunLeg.Back) { Output("[SC] " + m.Name + " waits at the gate - they walk in once you are home"); break; }
                    m.LegEnd = w.worldTime;                   // the next tick moves them on to the next leg
                    ScRegistry.SaveAtomic();
                    Output("[SC] " + m.Name + ": " + m.RunLeg + " ends now");
                    break;
                case "hurt":
                {
                    // round r2 (a test shortcut): her body's health down to a share of her max (default 0.3), nothing else touched
                    if (npc == null || npc.IsDead()) { Output("[SC] " + m.Name + " is offline - come near enough for their body to be in the world"); break; }
                    float share = 0.3f;
                    if (!string.IsNullOrEmpty(arg) && !float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out share))
                    {
                        Output("[SC] sc run <id|name> hurt [share of max health, 0.01-1, default 0.3]");
                        break;
                    }
                    int max = npc.GetMaxHealth();
                    npc.Health = Mathf.Max(1, Mathf.RoundToInt(max * Mathf.Clamp(share, 0.01f, 1f)));
                    bool heal = ScMedic.CanTreatSelf(npc);
                    Output("[SC] " + m.Name + " is at " + npc.Health + "/" + max + " hp (" + m.RunLeg + ") - "
                           + (m.Status == MemberStatus.Transit ? "a posting journey: they keep walking (round op1: never given up hurt)"
                              : npc.Health > max * ScConfig.RunHomeBelowHealth ? "above RunHomeBelowHealth (" + ScConfig.RunHomeBelowHealth + "): she stays on the job"
                              : heal ? "she has a way to heal: she bandages first and stays on the job"
                              : m.RunHurt || (m.RunLeg != RunLeg.Outbound && m.RunLeg != RunLeg.AtSite) ? "already on her way home"
                              : "nothing to heal with: she gives the job up in about 2 s (sc runners)"));
                    break;
                }
            }
        }

        private static void Run(List<string> p)
        {
            if (p.Count >= 3)
            {
                string rsub = p[2].ToLowerInvariant();
                if (rsub == "recall" || rsub == "home" || rsub == "skip" || rsub == "offline" || rsub == "hurt" || rsub == "clear" || rsub == "why")
                {
                    Member rm = FindMember(p[1]);
                    if (rm == null) { Output("[SC] no member '" + p[1] + "'"); return; }
                    RunControl(rm, rsub, p.Count >= 4 ? p[3] : null);
                    return;
                }
            }
#if SC_V34
            RunJob job;
            if (p.Count >= 3 && ScMining.TryJob(p[2], out job))
            {
                // round 33c (M33): a mining run - the tool they would take, then the send
                Member dm = FindMember(p[1]);
                if (dm == null) { Output("[SC] no member '" + p[1] + "'"); return; }
                EntityAlive dnpc = ScCommunity.FindNpc(dm.Id);
                string tool, where, derr;
                int tier;
                bool has = ScMining.BestTool(dnpc, job, out tool, out tier, out where);
                bool sent = ScMining.Send(dm, dnpc, job, Me, out derr);      // round MP2: the sender
                Output("[SC] " + (sent ? dm.Name + " sent to " + ScMining.Key(job) + " with " + tool + " (T" + tier + ", " + where + ")"
                                         + (ScRunners.IsPhysical(dm) ? " on foot to " + dm.RunDestName + " " + dm.RunDest : " on a hidden run") + ", back around day " + dm.RunEndDay
                                         + " (a whole run would bring " + ScMining.Expected(dm) + ")"
                                       : "refused: " + derr + " - " + Localization.Get(derr ?? "scInternal") + (has ? " (tool " + tool + " T" + tier + ", " + where + ")" : " (no " + ScMining.Key(job) + " tool)")));
                return;
            }
#endif
            Resource r;
            if (p.Count < 3 || !ScNames.TryResource(p[2], out r)) { Output("[SC] run <id|name> <food|water|meds|ammo|mats|fuel|mine|clay>"); return; }
            Member m = FindMember(p[1]);
            if (m == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            string err;
            bool ok = ScRuns.Send(m, ScCommunity.FindNpc(m.Id), r, Me, out err);      // round MP2: the sender
            // round fx2: the refusal is a localization key (it printed "refused: scOpOnTheWay"); the text, as sc outpost post prints it
            Output("[SC] " + (ok ? m.Name + " sent for " + r + (ScRunners.IsPhysical(m) ? " on foot to " + m.RunDestName + " " + m.RunDest : "") + ", back around day " + m.RunEndDay + " (expected " + ScRuns.Yield(m, r) + ")" : "refused: " + Localization.Get(err ?? "scInternal")));
        }

        /// <summary>sc portrait &lt;id|name|all&gt; re-shoots; sc portrait frame [fov dist yaw eyelift aimlift] shows or tunes the framing.</summary>
        private static void PortraitCmd(List<string> p)
        {
            if (p.Count >= 2 && p[1].Equals("frame", StringComparison.OrdinalIgnoreCase))
            {
                float[] v = { ScPortraits.Fov, ScPortraits.Distance, ScPortraits.Yaw, ScPortraits.EyeLift, ScPortraits.AimLift };
                for (int i = 0; i < v.Length && i + 2 < p.Count; i++)
                {
                    float f;
                    if (float.TryParse(p[i + 2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) v[i] = f;
                }
                ScPortraits.Fov = Mathf.Clamp(v[0], 5f, 90f);
                ScPortraits.Distance = Mathf.Clamp(v[1], 0.3f, 6f);
                ScPortraits.Yaw = Mathf.Clamp(v[2], -90f, 90f);
                ScPortraits.EyeLift = Mathf.Clamp(v[3], -1f, 1f);
                ScPortraits.AimLift = Mathf.Clamp(v[4], -1f, 1f);
                Output("[SC] portrait framing: fov " + ScPortraits.Fov + ", distance " + ScPortraits.Distance + ", yaw " + ScPortraits.Yaw
                       + ", eyelift " + ScPortraits.EyeLift + ", aimlift " + ScPortraits.AimLift + " (this session; 'sc portrait all' re-shoots)");
                return;
            }
            if (p.Count < 2) { Output("[SC] usage: " + cmdName + " portrait <id|name|all> | " + cmdName + " portrait frame [fov dist yaw eyelift aimlift]"); return; }   // round MP2 (review radials NIT 4)
            if (p[1].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                var ids = new List<int>(ScRegistry.Members.Keys);
                foreach (int id in ids) ScPortraits.Invalidate(id);
                foreach (int id in ids) { Member m = ScRegistry.GetMember(id); if (m != null) ScPortraits.Request(m); }
                Output("[SC] re-shooting " + ids.Count + " portrait(s)");
                return;
            }
            Member one = FindMember(p[1]);
            if (one == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            ScPortraits.Invalidate(one.Id);
            ScPortraits.Request(one, true);
            Output("[SC] re-shooting " + one.Name + (one.Look != null ? " (from their look)" : " (live: they must be loaded, within 40 m and in view)"));
        }

        // ---------------------------------------------------------------- outposts: POI probes (milestone 1)

        /// <summary>sc poi | sc poi near [r] | sc poi classify &lt;prefab&gt; | sc poi census</summary>
        private static void PoiCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            World w = ScCommunity.World;
            EntityPlayer pl = Me;                    // round MP2: where the sender stands
            if (sub == "classify")
            {
                if (p.Count < 3) { Output("[SC] usage: sc poi classify <prefab name>"); return; }
                PrefabInstance placed = FindPlaced(p[2]);
                if (placed != null) { DescribePoi(placed, w, pl); return; }
                PoiClass c = ScPoiTypes.ClassifyName(p[2]);
                Output("[SC] " + p[2] + " is not placed in this world - by name only (tier and sleepers unknown):");
                Output("[SC]   outpost type: " + c.Label + " (rule " + c.Rule + ": " + c.Why + ") - at T2 " + ScPoiTypes.YieldText(c));
                return;
            }
            if (sub == "census") { PoiCensus(); return; }
            if (w == null || pl == null) { Output("[SC] no world / player"); return; }
            if (sub == "near")
            {
                int r = 500;
                if (p.Count > 2) int.TryParse(p[2], out r);
                r = Mathf.Clamp(r, 20, 5000);
                PoiNear(w, pl, r);
                return;
            }
            PrefabInstance pi = ScSecurity.PoiAt(pl.GetBlockPosition());
            if (pi == null) { Output("[SC] you are not standing in a POI (sc poi near [radius] lists the ones around you)"); return; }
            DescribePoi(pi, w, pl);
        }

        private static PrefabInstance FindPlaced(string prefab)
        {
            DynamicPrefabDecorator dec = GameManager.Instance != null ? GameManager.Instance.GetDynamicPrefabDecorator() : null;
            if (dec == null || dec.allPrefabs == null) return null;
            foreach (PrefabInstance pi in dec.allPrefabs)
                if (pi != null && pi.prefab != null && string.Equals(pi.prefab.PrefabName, prefab, StringComparison.OrdinalIgnoreCase)) return pi;
            return null;
        }

        private static float DistanceToHome(PrefabInstance pi)
        {
            if (!ScZone.HasHome) return -1f;
            Vector3i a = pi.boundingBoxPosition, s = pi.boundingBoxSize, h = ScZone.Home;
            float cx = a.x + s.x * 0.5f, cz = a.z + s.z * 0.5f;
            return Mathf.Sqrt((cx - h.x) * (cx - h.x) + (cz - h.z) * (cz - h.z));
        }

        private static void DescribePoi(PrefabInstance pi, World w, EntityPlayer pl)     // round MP2: any player
        {
            Prefab pf = pi.prefab;
            PoiClass c = ScPoiTypes.Classify(pi);
            Output("[SC] " + c.Display + " (" + pf.PrefabName + ") tier " + pf.DifficultyTier + ", " + c.SleeperVolumes + " sleeper volume(s), "
                   + pi.boundingBoxSize.x + "x" + pi.boundingBoxSize.z + " at " + pi.boundingBoxPosition);
            Output("[SC]   tags: " + pf.Tags + " | theme: " + pf.ThemeTags + " | zoning: " + string.Join(",", pf.allowedZones.ToArray()));
            Output("[SC]   outpost type: " + c.Label + " (rule " + c.Rule + ": " + c.Why + ") - " + ScPoiTypes.YieldText(c));
            if (w != null)
            {
                string why;
                bool cleared = ScSecurity.IsCleared(w, pi, out why);
                float d = DistanceToHome(pi);
                Output("[SC]   cleared: " + (cleared ? "yes" : "no - " + why)
                       + " | home: " + (d < 0f ? "none" : Mathf.RoundToInt(d) + " m (outposts need " + ScConfig.OutpostMinDistance + ")")
                       + (ScSecurity.OverlapsHome(pi) ? " | touches the home zone" : ""));
            }
            Enclave en = ScEnclaves.Holding(pi);
            if (en != null)
                Output("[SC]   enclave #" + en.Id + ": " + en.Name + " (" + ScEnclaves.StandingWord(en) + (en.Known ? "" : ", not found yet")
                       + ") - no sleepers, claims, outposts or trader quests here (sc enclave info " + en.Id + ")");
            string infested = ScInfestations.PoiLine(pi);
            if (infested != null) Output("[SC]   " + infested);
        }

        private static void PoiNear(World w, EntityPlayer pl, int r)     // round MP2: any player
        {
            DynamicPrefabDecorator dec = GameManager.Instance.GetDynamicPrefabDecorator();
            if (dec == null) { Output("[SC] no prefab decorator"); return; }
            var list = new List<PrefabInstance>();
            Vector3 at = pl.position;
            dec.GetPrefabsAtXZ((int)at.x - r, (int)at.x + r, (int)at.z - r, (int)at.z + r, list);
            var rows = new List<KeyValuePair<float, string>>();
            var seen = new HashSet<int>();
            foreach (PrefabInstance pi in list)
            {
                if (!ScSecurity.IsRealPoi(pi) || !seen.Add(pi.id)) continue;
                Vector3i a = pi.boundingBoxPosition, s = pi.boundingBoxSize;
                float cx = a.x + s.x * 0.5f, cz = a.z + s.z * 0.5f;
                float d = Mathf.Sqrt((cx - at.x) * (cx - at.x) + (cz - at.z) * (cz - at.z));
                if (d > r) continue;
                PoiClass c = ScPoiTypes.Classify(pi);
                if (c.Kind == "none" || c.Kind == "ineligible") continue;
                string why;
                bool cleared = ScSecurity.IsCleared(w, pi, out why);
                rows.Add(new KeyValuePair<float, string>(d, Mathf.RoundToInt(d) + " m  " + c.Display + " (" + pi.prefab.PrefabName + ", T" + pi.prefab.DifficultyTier + ")  "
                         + c.Label + "  " + ScPoiTypes.YieldText(c) + (cleared ? "  [cleared]" : "")));
            }
            rows.Sort((x, y) => x.Key.CompareTo(y.Key));
            Output("[SC] " + rows.Count + " outpost candidate(s) within " + r + " m" + (rows.Count > 25 ? " (nearest 25)" : "") + ":");
            for (int i = 0; i < rows.Count && i < 25; i++) Output("[SC]   " + rows[i].Value);
        }

        private static void PoiCensus()
        {
            DynamicPrefabDecorator dec = GameManager.Instance != null ? GameManager.Instance.GetDynamicPrefabDecorator() : null;
            if (dec == null || dec.allPrefabs == null) { Output("[SC] no world"); return; }
            var byRes = new Dictionary<string, Dictionary<string, int>>();
            int real = 0;
            foreach (PrefabInstance pi in dec.allPrefabs)
            {
                if (!ScSecurity.IsRealPoi(pi)) continue;
                real++;
                PoiClass c = ScPoiTypes.Classify(pi);
                string key = c.Kind == "row" && c.Row != null ? ScNames.ResourceKeys[(int)c.Row.Primary] : c.Kind;
                Dictionary<string, int> names;
                if (!byRes.TryGetValue(key, out names)) byRes[key] = names = new Dictionary<string, int>();
                string n = c.Display + (c.Kind == "row" ? "" : "");
                int k; names.TryGetValue(n, out k); names[n] = k + 1;
            }
            Output("[SC] outpost census of this world: " + real + " real POIs placed");
            foreach (string res in new[] { "food", "meds", "ammo", "mats", "fuel", "water", "scavenge", "none", "ineligible" })
            {
                Dictionary<string, int> names;
                byRes.TryGetValue(res, out names);
                int total = 0; if (names != null) foreach (var kv in names) total += kv.Value;
                string sample = "";
                if (names != null && res != "scavenge" && res != "ineligible" && res != "none")
                {
                    var parts = new List<string>();
                    foreach (var kv in names) parts.Add(kv.Key + (kv.Value > 1 ? " x" + kv.Value : ""));
                    parts.Sort(StringComparer.OrdinalIgnoreCase);
                    sample = "  " + string.Join(", ", parts.GetRange(0, Math.Min(12, parts.Count)).ToArray()) + (parts.Count > 12 ? ", ..." : "");
                }
                Output("[SC]   " + res.PadRight(10) + total.ToString().PadLeft(4) + sample);
                if (total == 0 && res != "none" && res != "ineligible" && res != "scavenge")
                    Output("[SC]     no " + res + " site in this world - a scavenge outpost will cover it");
            }
        }

        // ---------------------------------------------------------------- enclaves (E1)

        /// <summary>
        /// sc enclave [list | info &lt;id&gt; | people &lt;id&gt; | spawn &lt;id&gt; | despawn &lt;id&gt; | standing &lt;id&gt; &lt;points&gt; |
        /// hostile &lt;id&gt; | kill &lt;id&gt; [&lt;person id&gt;|all] | trade &lt;id&gt; | release &lt;id&gt; | requests | request &lt;id&gt;
        /// [offer &lt;kind&gt; [res] [size] [force] | accept | complete [points] | fail | lapse | clear] | reveal &lt;id|all&gt; |
        /// hide &lt;id|all&gt; | sim [late] | names [n] [hostile] | reseed confirm] (people to kill: E2; trade, release: E3;
        /// requests: E4; siege: E5; refill [now]: E6)
        /// </summary>
        private static void EnclaveCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "list";
            var lines = new List<string>();
            if (sub == "names")
            {
                // the generator only: works anywhere
                int n = 10;
                bool hostile = false;
                for (int i = 2; i < p.Count; i++)
                {
                    int v;
                    if (int.TryParse(p[i], out v)) n = Mathf.Clamp(v, 1, 200);
                    else if (p[i].Equals("hostile", StringComparison.OrdinalIgnoreCase)) hostile = true;
                }
                Output("[SC] " + n + " sample " + (hostile ? "raider" : "survivor") + " enclave name(s):");
                ScEnclaves.SampleNames(n, hostile, lines);
                foreach (string l in lines) Output("[SC] " + l);
                return;
            }
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            switch (sub)
            {
                case "list":
                    ScEnclaves.ListLines(lines);
#if SC_V34
                    lines.Add(Patches_Enclaves.LootGuardReport() + " (round nc4)");
#endif
                    break;
                case "info":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    ScEnclaves.InfoLines(e, lines);
                    break;
                }
                case "reveal":
                case "hide":
                {
                    bool all = p.Count > 2 && p[2].Equals("all", StringComparison.OrdinalIgnoreCase);
                    Enclave e = all ? null : EnclaveArg(p);
                    if (!all && e == null) return;
                    int n = ScEnclaves.SetKnown(e, sub == "reveal", Me);      // round MP2: the sender
                    lines.Add(n + " enclave(s) " + (sub == "reveal" ? "revealed, with their markers" : "hidden again, markers off"));
                    break;
                }
                case "sim": ScEnclaves.Simulate(p.Count > 2 && p[2].Equals("late", StringComparison.OrdinalIgnoreCase), lines); break;
                // E2: the people
                case "people":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    ScEnclavePeople.PeopleLines(e, lines);
                    break;
                }
                case "spawn":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    lines.Add(ScEnclavePeople.SpawnNow(e));
                    break;
                }
                case "despawn":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    lines.Add(ScEnclavePeople.DespawnNow(e));
                    break;
                }
                case "kill":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    lines.Add(ScEnclavePeople.Kill(e, p.Count > 3 ? p[3] : null));
                    break;
                }
                // E3: the leader's trade (id, stock, restock, prices); the enlisted person sent home
                case "trade":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    ScEnclaveDeals.TradeLines(e, lines);
                    break;
                }
                case "release":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    lines.Add(ScEnclaveDeals.ReleaseNow(e));
                    break;
                }
                // E4: the requests - every open one; one enclave's made or moved (testing)
                case "requests": ScEncRequests.ListLines(lines); break;
                case "request":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (!ScConfig.Enclaves || !ScEnclaves.Ready) { Output("[SC] enclaves are off in the config, or the world is still starting"); return; }
                    ScEncRequests.Command(e, p, lines, Me);      // round MP5 (part E): an accepted request is the sender's
                    break;
                }
                // E5: the siege - its state, a call now (the pace ignored; the rules kept unless "force"), settled for testing
                case "siege":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (!ScConfig.Enclaves || !ScEnclaves.Ready) { Output("[SC] enclaves are off in the config, or the world is still starting"); return; }
                    ScEncSiege.Command(e, p, lines);
                    break;
                }
                case "standing":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    int points;
                    if (p.Count < 4 || !int.TryParse(p[3], out points)) { Output("[SC] sc enclave standing <id> <points> (" + ScConfig.EnclaveStandingMin + "..100)"); return; }
                    ScEnclaves.AddStanding(e, points - e.Standing, "the console");
                    lines.Add(e.Name + ": standing " + e.Standing + " (" + ScEnclaves.StandingWord(e) + ")");
                    break;
                }
                case "hostile":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (e.IsHostile) { lines.Add(e.Name + " is hostile already" + (e.Hostile ? " (raiders)" : " (since day " + e.HostileDay + ")")); break; }
                    ScEnclaves.TurnHostile(e, "the console");
                    lines.Add(e.Name + " is hostile for good now (only sc enclave reseed undoes it)");
                    break;
                }
                case "reseed":
                    if (p.Count < 3 || !p[2].Equals("confirm", StringComparison.OrdinalIgnoreCase))
                    {
                        Output("[SC] sc enclave reseed confirm - drops EVERY enclave and seeds again with the late-seed rules (testing only)");
                        return;
                    }
                    lines.Add(ScEnclaves.Reseed(Me));      // round MP2: the sender
                    break;
                // E6: the refills owed for lost enclaves; "now" moves them in at once (one anyway with none owed)
                case "refill": ScEncAllies.RefillCommand(p, lines); break;
                // E7: a gift's state, or one as if handed over; the ally barter's state, or one trade (the day's wait ignored)
                case "gift":
                case "gifts":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    ScEncGifts.Command(e, p, lines, Me);         // round MP5 (part E): the sender's row
                    break;
                }
                case "barter":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    ScEncBarter.Command(e, p, lines);
                    break;
                }
                // E9: the radio calls' state and who would go; a call as from the radio window (force: the cooldown and the Allied
                // rule ignored; now: it comes at once); a pending call off
                case "call":
                case "calls":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (!ScEnclaves.Ready) { Output("[SC] the world is still starting"); return; }
                    ScEncCalls.Command(e, p, lines);
                    break;
                }
                // E10: a hostile group's raids - their state and each outpost's distance; one outpost's; a demand made now (the
                // day's roll and their rest ignored), or made and refused at once (the raid called)
                case "raid":
                case "raids":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (!ScEnclaves.Ready) { Output("[SC] the world is still starting"); return; }
                    ScEncRaids.Command(e, p, lines, Me);     // round MP5 (part W): the sender
                    break;
                }
                // E11: a group's move - its reasons, what holds it, the chance; sim: where it would go today (nothing changes);
                // now: it moves at once (the reasons and the chance ignored, what holds it kept)
                case "move":
                case "moves":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (!ScEnclaves.Ready) { Output("[SC] the world is still starting"); return; }
                    ScEncMoves.Command(e, p, lines, Me);     // round MP5 (part W): the sender
                    break;
                }
                // E12: whether the whole group would join you and why not; sim: who would come and what they'd bring (nothing
                // changes); now [force]: they join at once (force: the Allied and standing rule ignored, the rest kept)
                case "join":
                {
                    Enclave e = EnclaveArg(p);
                    if (e == null) return;
                    if (!ScEnclaves.Ready) { Output("[SC] the world is still starting"); return; }
                    ScEncJoin.Command(e, p, lines, Me);          // round MP5 (part E): they join the sender
                    break;
                }
                // E12: everyone on the way to you from a group that joined; now: each may turn up at once (you still need to be home)
                case "arrivals":
                    ScEncJoin.ArrivalsCommand(p, lines);
                    break;
                default:
                    Output("[SC] sc enclave [list | info <id> | people <id> | spawn <id> | despawn <id> | standing <id> <points> | hostile <id> | kill <id> [<person id>|all] | trade <id> | release <id> | requests | request <id> [offer <resource|generator|gun|missing|infestation> [res] [size] [force] | accept | complete [points] | fail | lapse | clear | fate <alive|dead>] | siege <id> [now [force] | win | lose | clear] | refill [now] | gift <id> [give <res> [size] [force]] | barter <id> [<give> [get]] | call <id> [fighter|drop [force] [now] | cancel] | raid <id> [<outpost id> [demand|now]] | move <id> [sim|now] | join <id> [sim|now [force]] | arrivals [now] | reveal <id|all> | hide <id|all> | sim [late] | names [n] [hostile] | reseed confirm]");
                    return;
            }
            foreach (string l in lines) Output("[SC] " + l);
        }

        // ---------------------------------------------------------------- random events (round EV1)

        /// <summary>sc event [list | start &lt;name&gt; [here] [roll=value ...] | story &lt;name&gt; | stop | due | reset [name] | reload | check] (ScEvents.Command).</summary>
        private static void EventCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            var lines = new List<string>();
            ScEvents.Command(p, lines, Me);
            foreach (string l in lines) Output("[SC] " + l);
        }

        // ---------------------------------------------------------------- bands on the road (E13a)

        /// <summary>
        /// sc band [list | info &lt;id&gt; | spawn [drifters|raiders] [trouble] | here &lt;id&gt; | advance &lt;id&gt; [hours] | kill &lt;id&gt;
        /// [&lt;person id&gt;|all] | clear &lt;id|all&gt; | trust &lt;id&gt; | roll] (ScBands.Command): the bands, a new one walking past
        /// you, one brought to you, moved on, killed, cleared, trusting you, the day's roll now.
        /// </summary>
        private static void BandCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            if (!ScRegistry.Loaded) { Output("[SC] the registry is not loaded"); return; }
            var lines = new List<string>();
            ScBands.Command(p, lines, Me);       // round MP5 (part W): the sender (a client's sc band acts round the client)
            foreach (string l in lines) Output("[SC] " + l);
        }

        private static Enclave EnclaveArg(List<string> p)
        {
            int id;
            if (p.Count < 3 || !int.TryParse(p[2], out id)) { Output("[SC] give an enclave id (sc enclave list)"); return null; }
            Enclave e = ScEnclaves.ById(id);
            if (e == null) Output("[SC] no enclave " + id);
            return e;
        }

        // ---------------------------------------------------------------- infestations (I1)

        /// <summary>sc infest [list | info &lt;id&gt; | add [&lt;x&gt; &lt;z&gt;] | clear &lt;id|all&gt; | spread &lt;id&gt; | roll | reveal &lt;id|all&gt; | hide &lt;id|all&gt;]</summary>
        private static void InfestCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "list";
            var lines = new List<string>();
            switch (sub)
            {
                case "list": ScInfestations.ListLines(lines); break;
                case "info":
                {
                    Infestation inf = InfestArg(p);
                    if (inf == null) return;
                    ScInfestations.InfoLines(inf, lines);
                    break;
                }
                case "add":
                {
                    int x = 0, z = 0;
                    bool at = p.Count > 3 && int.TryParse(p[2], out x) && int.TryParse(p[3], out z);
                    if (p.Count > 2 && !at) { Output("[SC] sc infest add [<x> <z>] - the POI you stand in, or the one at x z"); return; }
                    lines.Add(ScInfestations.ConsoleAdd(at, x, z, Me));   // round MP5 (part W): the sender (a client's sc infest add: the POI it stands in)
                    break;
                }
                case "clear":
                {
                    bool all = p.Count > 2 && p[2].Equals("all", StringComparison.OrdinalIgnoreCase);
                    Infestation inf = all ? null : InfestArg(p);
                    if (!all && inf == null) return;
                    int n = ScInfestations.ConsoleClear(inf, Me);   // round MP5 (part W): the sender
                    lines.Add(n + " infestation(s) ended - records and markers only, the rooms are left as they are");
                    break;
                }
                case "spread":
                {
                    Infestation inf = InfestArg(p);
                    if (inf == null) return;
                    lines.Add(ScInfestations.ConsoleSpread(inf, Me));   // round MP5 (part W): the sender
                    break;
                }
                case "roll": lines.Add(ScInfestations.ConsoleRoll(Me)); break;   // round MP5 (part W): the sender
                case "reveal":
                case "hide":
                {
                    bool all = p.Count > 2 && p[2].Equals("all", StringComparison.OrdinalIgnoreCase);
                    Infestation inf = all ? null : InfestArg(p);
                    if (!all && inf == null) return;
                    int n = ScInfestations.SetKnown(inf, sub == "reveal", Me);      // round MP2: the sender
                    lines.Add(n + " infestation(s) " + (sub == "reveal" ? "revealed, with their markers" : "hidden again, markers off"));
                    break;
                }
                default:
                    Output("[SC] sc infest [list | info <id> | add [<x> <z>] | clear <id|all> | spread <id> | roll | reveal <id|all> | hide <id|all>]");
                    return;
            }
            foreach (string l in lines) Output("[SC] " + l);
        }

        private static Infestation InfestArg(List<string> p)
        {
            int id;
            if (p.Count < 3 || !int.TryParse(p[2], out id)) { Output("[SC] give an infestation id (sc infest list)"); return null; }
            Infestation inf = ScInfestations.ById(id);
            if (inf == null) Output("[SC] no infestation " + id);
            return inf;
        }

        // ---------------------------------------------------------------- the zombie-cap fix (I2)

        /// <summary>sc sleepers [status | scan | repair]</summary>
        private static void SleepersCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "status";
            var lines = new List<string>();
            switch (sub)
            {
                case "status": ScSleeperCap.StatusLines(lines); break;
                case "scan": ScSleeperCap.ScanLines(lines); break;
                case "repair": ScSleeperCap.RepairLines(lines); break;
                default:
                    Output("[SC] sc sleepers [status | scan | repair]");
                    return;
            }
            foreach (string l in lines) Output("[SC] " + l);
        }

        // ---------------------------------------------------------------- outposts (milestone 2)

        private static void OutpostCmd(List<string> p)
        {
            ScConfig.EnsureParsed();
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "list";
            EntityPlayer pl = Me;                    // round MP2: the sender
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            switch (sub)
            {
                case "list": OutpostList(); return;
                case "yield": OutpostYield(); return;
                case "who": OutpostWho(); return;       // round MP5 (part O): who counts as at each outpost, and its stand-ins
                case "add":
                {
                    if (pl == null) { Output("[SC] no player"); return; }
                    PrefabInstance pi = ScSecurity.PoiAt(pl.GetBlockPosition());
                    if (pi == null) { Output("[SC] stand inside the POI (sc poi near lists them)"); return; }
                    Vector3i claim;
                    if (!OwnClaimIn(pi, pl, out claim)) { Output("[SC] no land claim of yours inside " + ScSecurity.DisplayName(pi) + " - place one there first"); return; }
                    string msg;
                    Outpost o = ScOutposts.Establish(claim, pl, true, out msg);
                    if (o != null) ScOutposts.HostMarkersFollow(pl);      // round MP2: a client's outpost on the listen host's own map
                    if (o != null && p.Count > 2)
                    {
                        PoiRow row = ScPoiTypes.FindRow(p[2]);
                        if (row != null) ScOutposts.SetType(o, new PoiClass { Kind = "row", Row = row });
                        else if (p[2].Equals(ScOutposts.ScavengeRow, StringComparison.OrdinalIgnoreCase)) ScOutposts.SetType(o, null);
                        else Output("[SC] no row '" + p[2] + "' - kept the classified type");
                        ScOutposts.RefreshMarkers(pl);
                        ScOutposts.HostMarkersFollow(pl);      // round MP2: the listen host's own map, when a client typed it
                        ScRegistry.SaveAtomic();
                    }
                    Output("[SC] " + (o != null ? "outpost " + o.Id + ": " + OutpostLine(o) : "refused: " + msg));
                    return;
                }
                case "remove":
                case "disband":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    ScOutposts.Disband(o, pl);
                    Output("[SC] outpost " + o.Id + " at " + o.Name + " disbanded");
                    return;
                }
                case "pending":
                {
                    Outpost o = OutpostArg(p);
                    int n;
                    if (o == null) return;
                    if (p.Count < 4 || !int.TryParse(p[3], out n)) { Output("[SC] usage: sc outpost pending <id> <n>"); return; }
                    o.Pending[(int)ScOutposts.PrimaryToday(o)] = Math.Max(0, n);
                    ScRegistry.SaveAtomic();
                    Output("[SC] " + OutpostLine(o));
                    return;
                }
                case "reclassify":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    PrefabInstance pi = ScSecurity.PoiByKey(o.Poi);
                    if (pi == null) { Output("[SC] the POI at " + o.Poi + " is not in the world any more"); return; }
                    string before = o.Row;
                    ScOutposts.SetType(o, ScPoiTypes.Classify(pi));
                    o.Tier = Math.Max(0, (int)pi.prefab.DifficultyTier);
                    ScOutposts.RefreshMarkers(pl);
                    ScOutposts.HostMarkersFollow(pl);      // round MP2: the listen host's own map, when a client typed it
                    ScRegistry.SaveAtomic();
                    Output("[SC] outpost " + o.Id + " reclassified: " + before + " -> " + o.Row);
                    return;
                }
                case "state":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    OutpostState st;
                    try { st = (OutpostState)Enum.Parse(typeof(OutpostState), p.Count > 3 ? p[3] : "", true); }
                    catch (Exception) { Output("[SC] states: Active, Idle, Contested, Lost"); return; }
                    o.State = st;
                    if (st == OutpostState.Lost) o.LostDay = ScCommunity.Today;
                    ScOutposts.Rebuild();
                    ScOutposts.RefreshMarkers(pl);
                    ScOutposts.HostMarkersFollow(pl);      // round MP2: the listen host's own map, when a client typed it
                    ScRegistry.SaveAtomic();
                    Output("[SC] " + OutpostLine(o));
                    return;
                }
                case "post":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    Member m = p.Count > 3 ? FindMember(p[3]) : null;
                    if (m == null) { Output("[SC] usage: sc outpost post <id> <member id|name>"); return; }
                    string err;
                    bool ok = ScGarrison.Post(m, ScCommunity.FindNpc(m.Id), o, pl, out err);
                    // round op1: posting works from anywhere - they set off on foot (embodied: the body walks; parked: it waits home)
                    Output("[SC] " + (ok ? m.Name + " sets off for " + o.Name + " (" + (ScGarrison.Parked(m) ? "parked: their body is not loaded, it waits at home" : "on foot from where they stood")
                                           + ", about " + ScGarrison.EtaHours(m) + " h)" : "refused: " + Localization.Get(err ?? "scInternal")));
                    return;
                }
                case "recall":
                {
                    // round op1: a posted member walks home; one on the way to an outpost turns round
                    Member m = p.Count > 2 ? FindMember(p[2]) : null;
                    if (m == null || (m.Status != MemberStatus.Garrison && !ScGarrison.HeadingOut(m)))
                    {
                        Output("[SC] usage: sc outpost recall <member id|name> (a posted member, or one on the way to an outpost)");
                        return;
                    }
                    bool wasOut = ScGarrison.HeadingOut(m);
                    ScGarrison.Recall(m, pl, wasOut ? "scOpTurnedBack" : "scOpRecalled");
                    ScRegistry.SaveAtomic();
                    Output("[SC] " + m.Name + (wasOut ? " turns back for home" : " walks home") + " (" + m.Status + ", " + m.RunLeg + ", about " + ScGarrison.EtaHours(m) + " h to the gate)");
                    return;
                }
                case "skip":
                    OutpostSkip(p.Count > 2 ? FindMember(p[2]) : null, pl);
                    return;
                case "upgrade":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    string msg;
                    bool ok = ScOutpostPerks.Upgrade(o, pl, out msg);   // round MP2: the sender
                    Output("[SC] " + (ok ? "" : "refused: ") + msg);
                    return;
                }
                case "overrun":
                {
                    // round op1 (tests): overrun now - its staff walk home hurt, anyone on the way turns back
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    string why;
                    bool ok = ScOutpostRisk.ForceOverrun(o, pl, out why);
                    Output("[SC] " + (ok ? o.Name + " overrun - " + ScOutposts.StateLabel(o) : "not overrun: " + why));
                    return;
                }
                case "attack":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    ScOutpostRisk.StartAttack(o, p.Count > 3 && p[3].StartsWith("raid", StringComparison.OrdinalIgnoreCase), pl, true);   // heard: the console is the radio
                    Output("[SC] attack started on " + o.Name + " - security " + ScOutpostRisk.SecurityText(o));
                    return;
                }
                case "demand":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    o.DemandUntil = ScCommunity.Today; o.DemandAmmo = ScConfig.OutpostDemandAmmo; o.DemandFood = ScConfig.OutpostDemandFood;
                    ScEncRaids.Unstamp(o);      // E10: a nameless demand (sc enclave raid <id> <outpost id> demand makes an enclave's)
                    ScRegistry.SaveAtomic();
                    Output("[SC] raiders demand " + o.DemandAmmo + " ammo + " + o.DemandFood + " food for " + o.Name + " (answer on the radio, or sc outpost pay|refuse " + o.Id + ")");
                    return;
                }
                case "pay":
                case "refuse":
                case "repair":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    string msg;
                    // round MP2: Repair takes the sender. Round MP5 (part O): PayDemand / RefuseDemand take any player now - the sender too
                    bool ok = sub == "pay" ? ScOutpostRisk.PayDemand(o, pl, out msg) : sub == "refuse" ? ScOutpostRisk.RefuseDemand(o, pl, out msg) : ScOutpostRisk.Repair(o, pl, out msg);
                    Output("[SC] " + (ok ? "" : "refused: ") + msg);
                    return;
                }
                case "security":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    Output("[SC] " + o.Name + ": security " + ScOutpostRisk.SecurityText(o) + (ScConfig.OutpostAttacks ? "" : " (OutpostAttacks is off: no attacks roll)"));
                    return;
                }
                case "mode":
                {
                    Outpost o = OutpostArg(p);
                    if (o == null) return;
                    string want = p.Count > 3 ? p[3].ToLowerInvariant() : "";
                    int mode = want == "quiet" ? 1 : want == "push" ? 2 : want == "normal" ? 0 : -1;
                    if (mode < 0) { Output("[SC] usage: sc outpost mode <id> <normal|quiet|push>"); return; }
                    o.Mode = mode;
                    ScRegistry.SaveAtomic();
                    Output("[SC] " + OutpostLine(o));
                    return;
                }
                case "level":
                {
                    Outpost o = OutpostArg(p);
                    int n;
                    if (o == null) return;
                    if (p.Count < 4 || !int.TryParse(p[3], out n)) { Output("[SC] usage: sc outpost level <id> <1-3> (debug, free)"); return; }
                    o.Level = Mathf.Clamp(n, 1, 3);
                    o.LevelDay = ScCommunity.Today;
                    ScOutposts.RefreshMarkers(pl);
                    ScOutposts.HostMarkersFollow(pl);      // round MP2: the listen host's own map, when a client typed it
                    ScRegistry.SaveAtomic();
                    Output("[SC] " + OutpostLine(o));
                    return;
                }
                default:
                    Output("[SC] sc outpost list | who | add [row|scavenge] | remove <id> | yield | pending <id> <n> | reclassify <id> | state <id> <state> | post <id> <member> | recall <member> | skip <member> | upgrade <id> | level <id> <1-3> | overrun <id>");
                    return;
            }
        }

        /// <summary>
        /// sc outpost who (round MP5, part O): for each held outpost, every community player online and their distance to its
        /// footprint, with what that distance counts for - "here" (OutpostStandInRange: visit, stand-ins, blood-moon vigil),
        /// "keeps" (1.8x: stand-ins stay), "fight" (RescueTriggerRange: an open attack comes; twice that: it is judged) - then each
        /// staffer's stand-in, and an open attack's state and the gamestage it is sized by. A read; changes nothing.
        /// </summary>
        private static void OutpostWho()
        {
            World w = ScCommunity.World;
            List<EntityPlayer> all = ScPlayers.All;
            Output("[SC] " + all.Count + " player(s) online; ranges: here " + ScConfig.OutpostStandInRange + " m, keeps " + Mathf.RoundToInt(ScConfig.OutpostStandInRange * 1.8f)
                   + " m, fight " + ScConfig.RescueTriggerRange + " m (judged within " + ScConfig.RescueTriggerRange * 2 + " m)");
            foreach (Outpost o in ScOutposts.All)
            {
                if (!o.Holding) continue;
                var who = new List<string>();
                for (int i = 0; i < all.Count; i++)
                {
                    EntityPlayer p = all[i];
                    if (p == null || !ScPlayers.InCommunity(p)) continue;
                    float d = ScOutposts.DistanceToBox(o, p.position);
                    string tag = d <= ScConfig.OutpostStandInRange ? "here" : d <= ScConfig.OutpostStandInRange * 1.8f ? "keeps" : d <= ScConfig.RescueTriggerRange * 2 ? "fight" : "away";
                    who.Add((p.PlayerDisplayName ?? "?") + (p is EntityPlayerLocal ? " (host)" : "") + (p.IsDead() ? " (dead)" : "") + " " + Mathf.RoundToInt(d) + " m " + tag);
                }
                var standIns = new List<string>();
                foreach (Member m in ScGarrison.Staff(o))
                {
                    EntityAlive s = m.StandInId >= 0 && w != null ? w.GetEntity(m.StandInId) as EntityAlive : null;
                    standIns.Add(m.Name + ": " + (m.StandInId < 0 ? "no stand-in" : s == null ? "stand-in " + m.StandInId + " (not loaded or being built)" : "stand-in " + m.StandInId + (s.IsDead() ? " (dead)" : "")));
                }
                Output("[SC]   #" + o.Id + " " + o.Name + (ScZone.IsLoaded(o.Flag) ? "" : " (claim not loaded here)") + ": " + (who.Count > 0 ? string.Join(", ", who.ToArray()) : "nobody online")
                       + (standIns.Count > 0 ? " | " + string.Join("; ", standIns.ToArray()) : " | no staff")
                       + (ScOutpostRisk.UnderAttack(o) ? " | attack open, " + ScOutpostRisk.HoursLeft(o) + " h left, sized at gamestage " + ScOutpostRisk.GameStageAt(o, ScPlayers.Anchor()) : ""));
            }
        }

        private static Outpost OutpostArg(List<string> p)
        {
            int id;
            if (p.Count < 3 || !int.TryParse(p[2], out id)) { Output("[SC] give an outpost id (sc outpost list)"); return null; }
            Outpost o = ScOutposts.ById(id);
            if (o == null) Output("[SC] no outpost " + id);
            return o;
        }

        private static bool OwnClaimIn(PrefabInstance pi, EntityPlayer pl, out Vector3i claim)     // round MP2: any player
        {
            claim = Vector3i.zero;
            var pp = GameManager.Instance.persistentPlayers;
            PersistentPlayerData ppd = pp != null ? pp.GetPlayerDataFromEntityID(pl.entityId) : null;
            if (ppd == null || ppd.LPBlocks == null) return false;
            foreach (Vector3i lp in ppd.LPBlocks)
            {
                if (!ScSecurity.FootprintContains(pi, lp)) continue;
                if (ScZone.HasHome && ScZone.Home == lp) continue;
                claim = lp;
                return true;
            }
            return false;
        }

        /// <summary>
        /// sc outpost skip &lt;member&gt; (round op1, tests): the current leg of a posting journey ends now - an embodied traveler in the
        /// world is taken offline first, then the next tick moves them on (to the post, or to the gate). One at the gate walks in
        /// once you are home.
        /// </summary>
        private static void OutpostSkip(Member m, EntityPlayer pl)     // round MP2: any player
        {
            World w = ScCommunity.World;
            if (m == null || m.Status != MemberStatus.Transit || w == null) { Output("[SC] usage: sc outpost skip <member id|name> (one on the road to or from an outpost)"); return; }
            if (m.RunLeg == RunLeg.Back) { Output("[SC] " + m.Name + " waits at the gate - they walk in once you are home"); return; }
            EntityAlive npc = ScRunners.IsPhysical(m) && !m.Offline ? ScNpc.As(w.GetEntity(m.Id)) : null;
            if (npc != null && !ScRunners.GoOffline(w, m, npc, "console skip", false)) { Output("[SC] could not take " + m.Name + " offline"); return; }
            m.LegEnd = w.worldTime;                                                       // the next tick moves them on to the next leg
            ScRegistry.SaveAtomic();
            Output("[SC] " + m.Name + ": " + m.RunLeg + " ends now (" + (ScGarrison.Parked(m) ? "parked" : "embodied") + ")");
        }

        private static string OutpostLine(Outpost o)
        {
            var staff = ScGarrison.Staff(o);
            var names = new List<string>();
            foreach (Member sm in staff) names.Add(sm.Name + (ScGarrison.Parked(sm) ? " (body at home)" : ""));
            var coming = new List<string>();                                              // round op1: on the way there
            foreach (Member tm in ScGarrison.OnTheWay(o)) coming.Add(tm.Name + " ~" + ScGarrison.EtaHours(tm) + " h" + (ScGarrison.Parked(tm) ? " parked" : tm.Offline ? " offline" : " ONLINE"));
            return o.Name + " (" + o.Prefab + ", T" + o.Tier + ", L" + o.Level + ", " + ScOutposts.TypeLabel(o) + ", " + ScOutpostPerks.ModeLabel(o) + ") " + ScOutposts.StateLabel(o)
                   + (ScOutposts.RelayOnline(o) ? " [relay]" : "")
                   + " built[" + ScOutpostPerks.InvestText(o) + "]" + (o.StashTotal > 0 ? " stash " + o.StashTotal : "")
                   + (names.Count > 0 ? " [staff: " + string.Join(", ", names.ToArray()) + "]" : "")
                   + (coming.Count > 0 ? " [on the way: " + string.Join(", ", coming.ToArray()) + "]" : "")
                   + " - " + ScOutposts.YieldText(ScOutposts.Estimate(o))
                   + (o.PendingTotal > 0 ? ", " + o.PendingTotal + " waiting" : "")
                   + " | flag " + o.Flag + ", " + Mathf.RoundToInt(ScOutposts.DistanceToHome(o.Poi, o.Size)) + " m from home, since day " + o.Day
                   + (o.State == OutpostState.Lost ? ", lost day " + o.LostDay : "");
        }

        private static void OutpostList()
        {
            Community c = ScRegistry.Community;
            Output("[SC] " + ScOutposts.HeldCount() + " of " + ScOutposts.Slots() + " outpost slot(s) (max " + ScConfig.OutpostMax + "); radio "
                   + (ScOutposts.RadioOnlineAnywhere() ? "ONLINE" : "silent") + " (last reported day " + c.RadioOnlineDay + ", today " + ScCommunity.Today + ")"
                   + "; upkeep " + ScEconomy.Upkeep(ScCommunity.Today + 1) + " mats a day" + (c.OutpostRunDown ? " RUN-DOWN" : "")      // round ie1: no debt
                   + ", haulage " + ScEconomy.Haulage(ScOutposts.ProjectedDelivery(ScCommunity.Today + 1)) + " fuel tonight" + (c.OutpostOnFoot ? " ON FOOT" : "")
                   + (c.OutpostLoss > 0f ? ", loss penalty " + c.OutpostLoss.ToString("0.#") : ""));
            foreach (Outpost o in ScOutposts.All)
            {
                Output("[SC]   #" + o.Id + " " + OutpostLine(o));
                string left = ScOutposts.ContestedWhy(o);   // round oc1: what keeps a contested one from being retaken
                if (left.Length > 0) Output("[SC]      contested: " + left);
            }
            // round op1: everyone walking home from an outpost
            foreach (var m in ScRegistry.Members.Values)
                if (m.Status == MemberStatus.Transit && !ScGarrison.HeadingOut(m))
                    Output("[SC]   " + m.Name + " [" + m.Id + "] " + ScGarrison.TransitLine(m) + (ScGarrison.Parked(m) ? " (parked)" : m.Offline ? " (offline)" : " (ONLINE)"));
        }

        /// <summary>
        /// sc outpost yield (round ie1): each outpost's own whole-unit steps and what it makes on the next rollover (after the
        /// duplicates and the network's run-down / on foot), then the network's total and costs - ScEconomy's numbers, the ones
        /// the rollover settles.
        /// </summary>
        private static void OutpostYield()
        {
            Community c = ScRegistry.Community;
            int day = ScCommunity.Today + 1;
            Dictionary<int, int[]> yields = ScEconomy.NetworkYields(day);
            int[] total = new int[ScNames.ResourceCount];
            foreach (Outpost o in ScOutposts.All)
            {
                if (!o.Holding) continue;
                int[] est;
                if (!yields.TryGetValue(o.Id, out est)) est = new int[ScNames.ResourceCount];
                for (int i = 0; i < ScNames.ResourceCount; i++) total[i] += est[i];
                bool producing = ScEconomy.Produces(o, day);
                Output("[SC]   #" + o.Id + " " + o.Name + " [" + o.State + (ScOutpostRisk.IsDamaged(o, day) ? ", damaged" : "") + "] "
                       + (producing ? ScEconomy.StepsText(o) + " -> tonight " + ScOutposts.YieldText(est) : "makes nothing and pays no upkeep")
                       + (o.Scavenge ? " (scavenge: shortest is " + ScOutposts.Shortest() + ")" : "")
                       + (producing ? ", upkeep " + ScEconomy.UpkeepFor(o) : ""));
            }
            int delivered = ScOutposts.ProjectedDelivery(day);
            Output("[SC] network tonight: " + ScOutposts.YieldText(total) + (c.OutpostRunDown ? " (run-down: -" + ScConfig.OutpostRunDownLess + " each)" : "")
                   + (c.OutpostOnFoot ? " (on foot: at most " + ScConfig.OutpostOnFootMax + " each)" : "")
                   + "; upkeep " + ScEconomy.Upkeep(day) + " mats, haulage " + ScEconomy.Haulage(delivered) + " fuel for " + delivered + " delivered"
                   + " (stock " + c.Get(Resource.Materials) + " mats, " + c.Get(Resource.Fuel) + " fuel)"
                   + (ScOutposts.RadioOnlineAnywhere() ? "" : "; the radio is silent - deliveries will wait"));
        }

        private static void RadioCmd()
        {
            Community c = ScRegistry.Community;
            Output("[SC] radio: the home's " + (ScOutposts.RadioOnlineAnywhere() ? "has power" : "has NO power") + ", last reported day " + c.RadioOnlineDay
                   + " (today " + ScCommunity.Today + ")");
            var claims = new List<Vector3i>();
            ScClaimPower.Stations(claims);
            foreach (Vector3i v in claims)
            {
                Outpost at = ScOutposts.AtClaim(v);
                PowerItem item = PowerManager.HasInstance ? PowerManager.Instance.GetPowerItemByWorldPos(ScClaimPower.CellOf(v)) : null;
                Output("[SC]   land claim " + v + (at != null ? ", outpost " + at.Id + " (" + at.Name + ")" : ", the home") + ", "
                       + (item == null ? "no power connection yet" : (item.IsPowered ? "POWERED" : "no power") + ", " + item.RequiredPower + " W, "
                          + (item.Parent != null ? "wired to the block at " + item.Parent.Position : "not wired"))
                       + (ScZone.IsLoaded(v) ? ", loaded" : ", unloaded"));
            }
            if (claims.Count == 0) Output("[SC]   no home and no outpost: no radio");
#if SC_V34
            // R2: the handheld radio - yours, the tab, every runner's radio and moments said, the queue, this session's counters
            EntityPlayer pl = Me;                    // round MP2: the sender's (the Radio tab is the host's own window only)
            EntityPlayerLocal lpl = pl as EntityPlayerLocal;
            Output("[SC] handheld radio: item " + (ScHandheld.Item() != null ? ScHandheld.ItemName : "MISSING (items.xml did not apply)") + "; you carry one: "
                   + ScHandheld.Carries(pl) + "; Radio tab " + (lpl == null ? "? (your own game's window)" : XUiC_ScRadioTab.Wanted(lpl.PlayerUI != null ? lpl.PlayerUI.xui : null) ? "shown" : "hidden")
                   + " (HandheldRadioTab=" + ScConfig.HandheldRadioTab + "); the radio at home " + (ScRadio.Online() ? "has power" : "has NO power")
                   + "; DistressNeedsRadio=" + ScConfig.DistressNeedsRadio + ", RunnerRadioTalk=" + ScConfig.RunnerRadioTalk);
            int outCount = 0;
            foreach (Member m in ScRegistry.Members.Values)
            {
                if (m.Status != MemberStatus.OnRun) continue;
                outCount++;
                Output("[SC]   runner " + m.Id + " " + m.Name + " (" + (ScRunners.IsPhysical(m) ? m.RunLeg + (m.Offline ? " offline" : " online") : "hidden run") + "): "
                       + ScRadioTalk.Describe(m));
            }
            if (outCount == 0) Output("[SC]   no runner out");
            Output("[SC] radio talk: " + ScRadioTalk.QueueState() + "; counters: " + ScHandheld.Counters());
            Output("[SC] runners' " + ScRunnerCall.Describe());      // round 29b
            Output("[SC] " + ScHordeVoice.Describe(lpl));             // vo4 (MP4, voices: ScHordeVoice.Describe takes the host's own player)
            Output("[SC] " + ScEncRadio.Describe(pl));                // round m1v
            Output("[SC] sc radio give <member> (a handheld radio into their inventory) | sc radio talk <member> <out|arrived|found|empty|trouble|home|near|recall|hurt> (says it now)"
                   + " | sc radio attacked <member> [force] (their call for help as if a zombie hurt them now; force: whatever the rules)"
                   + " | sc radio horde <gather|spotted|clear|call|arrived|held|damaged|overrun> [side] [member] [force] (a horde warning said now; force: whatever the rules)"
                   + " | sc radio enc <moment> [id] [force] (an enclave's or a band's line now, by the hearing rule; force: whatever the rules)");   // round m1v
#endif
        }
#if SC_V34

        /// <summary>R2: sc radio give &lt;member&gt; | sc radio talk &lt;member&gt; &lt;moment&gt; | (round 29b) sc radio attacked &lt;member&gt; [force]
        /// | (vo4) sc radio horde &lt;moment&gt; [side] [member] [force] | (m1v) sc radio enc &lt;moment&gt; [id] [force]. False: not one of
        /// these (the radio status prints).</summary>
        private static bool HandheldCmd(List<string> p)
        {
            string verb = p.Count >= 2 ? p[1].ToLowerInvariant() : "";
            if (verb == "horde") { HordeVoiceCmd(p); return true; }      // vo4
            if (verb == "enc") { ScEncRadio.Command(p, Output); return true; }   // round m1v: an enclave's or a band's line through the whole path
            if (verb != "give" && verb != "talk" && verb != "attacked") return false;
            Member m = p.Count >= 3 ? FindMember(p[2]) : null;
            if (m == null) { Output("[SC] sc radio " + verb + " <member id|name>" + (verb == "talk" ? " <out|arrived|found|empty|trouble|home|near|recall|hurt>" : verb == "attacked" ? " [force]" : "")); return true; }
            if (verb == "give")
            {
                string err = ScHandheld.GiveTo(m);
                Output("[SC] " + (err == null ? m.Name + " has a handheld radio in their inventory now" : "refused: " + err));
                return true;
            }
            if (verb == "attacked")
            {
                // round 29b: the runner's call for help as a zombie's hit would bring it (force: whatever the rules)
                bool force = p.Count >= 4 && p[3].Equals("force", StringComparison.OrdinalIgnoreCase);
                string why = ScRunnerCall.Test(m, force);
                Output("[SC] " + (why == null ? m.Name + " radios for help (the message, the marker" + (force ? ", the line said again" : "") + ") - sc radio shows the call" : "no call: " + why));
                return true;
            }
            RadioTalk ev;
            if (p.Count < 4 || !ScRadioTalk.TryEvent(p[3], out ev)) { Output("[SC] sc radio talk <member> <out|arrived|found|empty|trouble|home|near|recall|hurt>"); return true; }
            string said = ScRadioTalk.Say(m, ev, Me, true);      // round MP2: the sender
            ScRegistry.SaveAtomic();
            Output("[SC] " + m.Name + " " + ev + ": " + said);
            return true;
        }

        /// <summary>
        /// vo4: sc radio horde &lt;gather|spotted|clear|call|arrived|held|damaged|overrun&gt; [side] [member] [force] - a horde warning
        /// said now, as the moment would say it, without a horde and without touching the attack's once-only marks. side: one of
        /// the eight (north, northeast ... or n, ne ...; default the open attack's side, else a random one). member: default the
        /// one the rules pick (at home the guard on watch with a body; away the guard on watch, else a resident at random). The
        /// at-home moments also show their message (the guard's name, the side); the away ones only speak (their messages
        /// carry the attack's numbers). force: HordeVoiceLines, your handheld, the guard's radio and the station ignored.
        /// </summary>
        private static void HordeVoiceCmd(List<string> p)
        {
            const string usage = "[SC] sc radio horde <gather|spotted|clear|call|arrived|held|damaged|overrun> [side] [member] [force]";
            HordeMoment mo;
            if (p.Count < 3 || !ScHordeVoice.TryMoment(p[2], out mo)) { Output(usage); return; }
            string side = null;
            Member m = null;
            bool force = false;
            for (int i = 3; i < p.Count; i++)
            {
                string a = p[i];
                if (a.Equals("force", StringComparison.OrdinalIgnoreCase)) { force = true; continue; }
                string sk = side == null ? ScHordeVoice.SideKey(a) : null;
                if (sk != null) { side = sk; continue; }
                Member f = FindMember(a);
                if (f == null) { Output("[SC] no member or side '" + a + "'"); Output(usage); return; }
                m = f;
            }
            if (ScHordeVoice.HasSide(mo) && side == null)
                side = ScBaseAttack.Open ? ScHordeVoice.SideKey(ScBaseAttack.Side(ScRegistry.Community.AttackBearing))
                                         : ScHordeVoice.Sides[UnityEngine.Random.Range(0, ScHordeVoice.Sides.Length)];
            EntityPlayer pl = Me;                    // round MP2: the sender (told the at-home warning)
            // round t107: SayAtHome and SayAway take the sender - they decide for the host's own player as before, and a forced line
            // typed by a remote player goes to that player alone
            string what = mo.ToString().ToLowerInvariant() + (ScHordeVoice.HasSide(mo) ? " (" + side + ")" : "") + (force ? ", forced" : "");
            if (ScHordeVoice.AtHome(mo))
            {
                EntityAlive body;
                if (m == null) m = ScHordeVoice.HomeGuard(out body);
                else body = ScCommunity.FindNpc(m.Id);
                if (m == null) { Output("[SC] no guard on watch with a body in the world - name a member (sc radio horde " + mo.ToString().ToLowerInvariant() + " [side] <member>)"); return; }
                if (body == null || body.IsDead()) { Output("[SC] " + m.Name + "'s body is not in the world: an at-home warning is said from the guard's body"); return; }
                string text = mo == HordeMoment.Gather ? string.Format(Localization.Get("scWatchGathering"), m.Name, side)
                            : mo == HordeMoment.Spotted ? string.Format(Localization.Get("scWatchSpotted"), m.Name, side)
                            : string.Format(Localization.Get("scWatchClear"), m.Name);
                ScCommunity.Tell(pl, text, mo == HordeMoment.Clear ? "" : "ui_denied");
                Output("[SC] " + m.Name + " " + what + ": " + ScHordeVoice.SayAtHome(mo, m, body, side, pl, force));
                return;
            }
            Output("[SC] the radio from home, " + what + ": " + ScHordeVoice.SayAway(mo, side, m, pl, force)
                   + " (the message itself carries the attack's numbers: see it with sc attack while away)");
        }
#endif

        private static void Distress(List<string> p)
        {
            if (p.Count < 2) { Output("[SC] distress <id|name> - forces a radio distress call on a survivor who is out on a run"); return; }
            Member m = FindMember(p[1]);
            if (m == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            if (m.Status != MemberStatus.OnRun) { Output("[SC] " + m.Name + " is not on a supply run - send them first"); return; }
            if (m.RunDistress) { Output("[SC] " + m.Name + " already called for help from " + m.RunPoiName); return; }
            World w = ScCommunity.World;
            if (ScRunners.IsPhysical(m) && m.RunLeg != RunLeg.AtSite) { Output("[SC] " + m.Name + " is on a physical run and calls for help only at the site (" + m.RunLeg + " now; sc run " + m.Name + " skip)"); return; }
            bool ok = ScRadio.ForceDistress(m, Me, w != null ? w.GetGameRandom() : null);      // round MP2: the sender
            if (ok && ScRunners.IsPhysical(m) && w != null) ScRunners.BeginLeg(m, RunLeg.AtSite, ScRunners.C(m.RunSite), ScRunners.C(m.RunSite), w.worldTime);   // held for RunDistressHours
            if (ok) ScRegistry.SaveAtomic();
            Output("[SC] " + (ok ? m.Name + " radios for help from " + m.RunPoiName + " " + m.RunPoi : "no POI in range or no radio online (the home's radio: " + (ScRadio.Online() ? "power" : "no power") + ")"));
        }

        private static void Scan()
        {
            bool ok = ScScan.Run(true);
            Community c = ScRegistry.Community;
            Output("[SC] scan " + (ok ? "done" : "skipped (no home / world)") + ": beds " + c.Beds + ", facilities " + c.Facilities + ", crops " + c.Crops + " food, "
                   + c.MedCrops + " medicinal, " + c.OtherCrops + " other (grown from a seed; wild crops never count)");
            if (ok)
            {
                Output("[SC]   " + ScScan.LastChunks + " zone chunk(s), " + ScScan.LastLoaded + " loaded now, " + ScScan.LastMissing + " never counted, "
                       + ScScan.LastMs.ToString("0.00") + " ms; block types: " + ScScan.BedTypes + " bed, " + ScScan.FacilityTypes + " facility, " + ScScan.CropTypes + " crop ("
                       + (ScScan.CropTypes - ScScan.MedCropTypes - ScScan.OtherCropTypes) + " food, " + ScScan.MedCropTypes + " medicinal, " + ScScan.OtherCropTypes + " other; "
                       + ScScan.WildCropTypes + " wild never count)");
                // round FP1: the pass over the block layers for the crops that are not model blocks (forced here: every loaded chunk)
                Output("[SC]   billboard crops: " + ScScan.VoxelCropTypes + " type(s), " + (ScScan.VoxelActive ? "pass on: " + ScScan.LastVoxelChunks + " chunk(s), "
                       + ScScan.LastVoxelLayers + " layer(s) read, " + ScScan.LastVoxelMs.ToString("0.00") + " ms" : "pass off (no food or medicinal type needs it, or it failed - see the log)"));
                Member medic;
                int medPer;
                int herbs = ScEconomy.HerbalMeds(out medic, out medPer);
                Output("[SC]   medicinal crops: +" + herbs + " medical a day (" + (medPer <= 0 ? "off: CropsPerMeds 0" : medic == null ? "no resident with the Medicine specialty at home"
                       : "1 per " + medPer + " with " + medic.Name + " level " + medic.SpecLevel) + "); MedicinalCrops=" + string.Join(",", ScConfig.MedicinalCrops.ToArray())
                       + " OtherCrops=" + string.Join(",", ScConfig.OtherCrops.ToArray()));
            }
        }

        /// <summary>0-XNPCCore 3.2 checks: the billing guard's counters, and the body hooks that met one of its own NPCs.</summary>
        /// <summary>
        /// sc xnpc: the billing guard's counters, the body hooks that stepped aside for a player-body NPC that is not one of
        /// ours (0-XNPCCore's own classes: since M10 round 2 SC's own bodies never show up there), the
        /// Patches_Xnpc hit counters, the ammo resupply and swap-return counters (ScAmmo, ScArms) and the loaded members
        /// with a hire contract. sc xnpc &lt;id|name&gt;: one NPC in detail - the migration's main probe, since DevLink's
        /// cvar command only reads the player's cvars.
        /// </summary>
        /// <summary>
        /// sc trust &lt;id|name&gt; [forgive]: where a survivor stands with you (ScTrust); forgive clears a grudge (testing). Round FF1: sc
        /// trust warnings [clear] - the friendly NPCs' warnings (ScFriendlyFire).
        /// </summary>
        private static void TrustCmd(List<string> p)
        {
            EntityPlayer lp = Me;                    // round MP2: the sender's standing
            if (lp == null) { Output("[SC] no local player"); return; }
            if (p.Count < 2) { Output("[SC] usage: sc trust <id|name> [forgive] | sc trust warnings [clear] - " + ScTrust.Report()); return; }
            if (p[1].Equals("warnings", StringComparison.OrdinalIgnoreCase)) { ScFriendlyFire.ConsoleCmd(p, Output, lp); return; }    // round FF1
            EntityAlive e = FindBodyNpc(p[1]);
            if (e == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
            // round MP6 (part relations): a member or stand-in of another community - her community's grudge against you (forgive: off)
            int theirs = ScRelations.MemberSideCid(e);
            if (theirs >= 0 && ScRelations.Several && theirs != ScPlayers.CommunityOf(lp))
            {
                if (p.Count >= 3 && p[2].Equals("forgive", StringComparison.OrdinalIgnoreCase))
                    Output("[SC] " + (ScRelations.Forgive(theirs, ScPlayers.IdOf(lp)) ? "community " + theirs + "'s people forgive you" : "community " + theirs + "'s people held no grudge against you"));
                else Output("[SC] " + e.EntityName + " (" + e.entityId + ") is of community " + theirs + ": " + (ScRelations.HoldsGrudge(theirs, lp) ? "its people hold a grudge against you" : "no grudge against you"));
                return;
            }
            if (!ScTrust.Subject(e)) { Output("[SC] " + e.EntityName + " (" + e.entityId + ") has no trust: a member, stand-in, hired companion, raider, trader or not a survivor"); return; }
            if (p.Count >= 3 && p[2].Equals("forgive", StringComparison.OrdinalIgnoreCase))
            {
                Output("[SC] " + (ScTrust.Forgive(e, lp) ? e.EntityName + " forgives you (neutral again)" : e.EntityName + " held no grudge"));
                return;
            }
            Output("[SC] " + e.EntityName + " (" + e.entityId + "): " + ScTrust.Level(e, lp) + ", hostile to anyone " + ScTrust.IsHostileToAny(e)
                   + ", you can melee " + EntityTargetingUtilities.CanDamage(lp, e) + ", enemy of you " + EntityTargetingUtilities.IsEnemy(e, lp));
        }

        /// <summary>
        /// Round tm1: sc team - every loaded member's team verdict (F, T, matched, melee-led or why not); sc team &lt;id|name&gt;
        /// - one member's verdict and its reasons, a fresh count with every entity counted and its weight, her target and
        /// whether it needs the gun, and her hand (holds, clocks, overwhelmed); sc team &lt;id|name&gt; auto - clears the player's
        /// weapon orders on her (sc_order_melee, sc_order_ranged), so she picks her weapon by the rules again; sc team
        /// &lt;id|name&gt; hurt [share] - a test shortcut, as sc run hurt: her body's health to that share of her max (default
        /// just under her own hurt line, ScTeam.HurtLines - round wp2), so the low-health rule can be watched at home.
        /// </summary>
        private static void TeamCmd(List<string> p)
        {
            var lines = new List<string>();
            if (p.Count < 2) ScTeam.ListLines(lines);
            else
            {
                EntityAlive e = FindBodyNpc(p[1]);
                if (e == null) { Output("[SC] no loaded NPC '" + p[1] + "' - sc team [id|name [auto | hurt [share]]]"); return; }
                if (p.Count >= 3 && p[2].Equals("auto", StringComparison.OrdinalIgnoreCase)) lines.Add("[SC] " + ScTeam.ClearOrders(e));
                else if (p.Count >= 3 && p[2].Equals("hurt", StringComparison.OrdinalIgnoreCase))
                {
                    // a test shortcut (as sc run hurt): her body's health to a share of her max, default just under her own hurt line
                    // (round wp2: ScTeam.HurtLines - lower for a strong fighter)
                    float hurtOff, hurtOn;
                    ScTeam.HurtLines(ScTeam.MemberOf(e), out hurtOff, out hurtOn);
                    float share = Mathf.Max(0.01f, hurtOff - 0.05f);
                    if (p.Count >= 4 && !float.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out share))
                    {
                        Output("[SC] sc team <id|name> hurt [share of max health, 0.01-1]");
                        return;
                    }
                    if (!ScXnpc.IsBody(e) || e.IsDead()) { Output("[SC] " + ScCommunity.DisplayName(e) + " is not a living one of the community's survivors"); return; }
                    int max = e.GetMaxHealth();
                    e.Health = Mathf.Max(1, Mathf.RoundToInt(max * Mathf.Clamp(share, 0.01f, 1f)));
                    lines.Add("[SC] " + ScCommunity.DisplayName(e) + " is at " + e.Health + "/" + max + " hp - "
                              + ((float)e.Health / max < hurtOff ? "below " + ScRetreat.Her(e) + " hurt line (" + hurtOff.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                                    + "): not melee-led from the next count, again from " + hurtOn.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                                 : "not below " + ScRetreat.Her(e) + " hurt line (" + hurtOff.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")")
                              // round wp2 (review WP2-n5): a strong fighter's line can sit under FleeBelowHealth - then the retreat acts first
                              + ((float)e.Health / max < ScConfig.FleeBelowHealth ? "; also below FleeBelowHealth (" + ScConfig.FleeBelowHealth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                                    + "): the retreat rule acts first" : ""));
                }
                else if (p.Count >= 3) { Output("[SC] sc team [id|name [auto | hurt [share]]]"); return; }
                ScTeam.Describe(e, lines);
            }
            foreach (string s in lines) Output(s);
        }

        private static void XnpcCmd(List<string> p)
        {
            if (p.Count >= 2)
            {
                EntityAlive e = FindBodyNpc(p[1]);
                if (e == null) { Output("[SC] no loaded NPC '" + p[1] + "'"); return; }
                Output(XnpcDescribe(e));
                return;
            }
            Output("[SC] voice control: " + (Patches_VoiceControl.ChatType != null ? "loaded" : "not loaded") + " - intercepted: " + Patches_VoiceControl.Report());
            Output("[SC] body hooks that met another player-body NPC (0-XNPCCore's own classes) and stepped aside: " + Patches_Sdcs.ForeignReport());
            Output("[SC] 0-XNPCCore survivor hooks (Patches_Xnpc): " + Patches_Xnpc.Report());
            Output("[SC] needs (round N35, ScNpcNeeds): " + ScNpcNeeds.Report() + "; driving (round N35, ScDrivers): " + ScDrivers.Report());
            Output("[SC] " + ScDialogPager.Report());           // round 28 (X3): the talk page's pager
            Output("[SC] stuck rescue (round 29b): " + ScStuck.Counters());
            Output("[SC] gaps walked round (round nv1): " + ScStuck.GapReport());
            if (ScRegistry.Loaded) Output("[SC] ammo (D3): " + ScAmmo.Report());
#if SC_V34
            Output("[SC] magazines put away and seated again on the draw (round lr1): " + ScMags.ReseatState + " - " + Patches_Xnpc.ReportPrefix("mag-"));
            Output("[SC] vehicle boarding (round VB1): " + Patches_Xnpc.ReportPrefix("vb1-") + " - sc vehicle shows them");
#endif
            Output("[SC] weapons: " + ScArms.Report());
            Output("[SC] team strength (round tm1): " + (ScConfig.TeamMelee ? "on" : "OFF (TeamMelee=false)") + "; " + ScTeam.Report());
            // round k4: the postures now and this session, and per member body her posture, hand changes and SC's swaps
            Output("[SC] postures (round k4): " + ScPosture.Report());
            var postureLines = new List<string>();
            ScPosture.ListLines(postureLines);
            foreach (string s in postureLines) Output(s);
            Output("[SC] intruders (round k4): " + (ScConfig.InvestigateIntruders ? ScInvestigate.Report() + " - sc team lists them" : "off (InvestigateIntruders false)"));
            Output("[SC] back-offs (round k1): " + ScBackOff.Report());
            Output("[SC] back off, then heal (round k2b): " + ScHealBackOff.Report() + " - counters heal-* in the hook list above");
            Output("[SC] melee: " + ScMelee.Report());
#if SC_V34
            Output("[SC] melee-unreachable (0-XNPCCore): " + ScReach.Report());
            Output("[SC] " + ScHireArrows.Report());
            Output("[SC] " + ScResidentArrows.Report());          // round FV1
            Output("[SC] " + ScStraightWalk.Report());
            Output("[SC] leave-area armed at home and disarmed (round hl1): " + UAI.UAIConsiderationScNotHomeMember.Disarmed + " time(s)");
#endif
            Output("[SC] shooting skill: " + ScShooting.Report());
            Output("[SC] get-ups: " + Patches_Sdcs.GetUp.Report());
            Output("[SC] relaxed (arms down, weapon hidden): " + ScRelax.Report());
#if SC_V34
            Output("[SC] 0-XNPCCore's HoldEngaged on SC's home bodies (H1, intruders only): " + UAI.UAIConsiderationScHoldEngagedHome.Report());
#endif
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w == null) return;
            int ours = 0, contracts = 0, theirs = 0, managed = 0, raiders = 0;
            for (int i = 0; i < w.Entities.list.Count; i++)
            {
                EntityAlive a = w.Entities.list[i] as EntityAlive;
                if (a == null || a.Buffs == null || a is EntityPlayer) continue;
                if (a.emodel is EModelSDCS) { if (ScXnpc.IsRaider(a)) raiders++; else if (ScXnpc.IsBody(a)) managed++; else theirs++; }
                if (!Patches_VoiceControl.IsCommunityNpc(a)) continue;
                ours++;
                if (!a.Buffs.HasCustomVar("RetainerNextDueDay") && !a.Buffs.HasCustomVar("RetainerWeek")) continue;
                contracts++;
                Output("[SC]   hire contract on " + a.EntityName + " (" + a.entityId + ") - stripped at the next relink");
            }
            Output("[SC] loaded: " + ours + " member(s)/stand-in(s), " + contracts + " with a hire contract; " + managed
                   + " 0-XNPCCore survivor(s) of the community's classes, " + raiders + " raider(s) (sc raiders), " + theirs + " other player-body NPC(s) (0-XNPCCore's other classes)");
        }

        private static readonly string[] XnpcLevelCvars = { "SdcsNpcLevel", "SdcsLevelHealth", "SdcsLevelDamage", "SdcsLevelSpread", "SdcsLevelRegen" };
        private static readonly string[] XnpcBuffs = { "SdcsNpcLevelBonus", "SdcsNoWear", "SdcsStatusCheck", "SdcsIsHealing", "IsHealing" };
        private static readonly string[] XnpcOrderCvars = { "CurrentOrder", "Guarding", "Leader", "Owner", "vcEngage", "vcFollowMin", "vcFormationDist", "vcFormationAngle", "CrouchOverride" };

        /// <summary>One NPC as the XNPCCore migration sees it (design section 1.4).</summary>
        private static string XnpcDescribe(EntityAlive e)
        {
            var sb = new StringBuilder();
            string cls = ScCommunity.ClassName(e);
            Member m = ScRegistry.Loaded ? ScRegistry.GetMember(e.entityId) : null;
            Prospect pr = ScRegistry.Loaded ? ScRegistry.GetProspect(e.entityId) : null;
            sb.Append("[SC] ").Append(ScCommunity.DisplayName(e)).Append(" id ").Append(e.entityId).Append(' ').Append(e.GetType().Name)
              .Append(" class ").Append(cls).Append(" managed=").Append(ScXnpc.IsManagedClass(e.entityClass)).Append(" xnpcBody=").Append(ScXnpc.IsBody(e))
              .Append(" side=").Append(ScXnpc.IsRaiderClass(e.entityClass) ? "raider" : ScXnpc.IsSurvivorClass(e.entityClass) ? "survivor" : "-")
              .Append(" model=").Append(e.emodel != null ? e.emodel.GetType().Name : "null");
            // round ar1: the worn armor share (SurvivorArmorResist / RaiderArmorResist) and the rating a hit uses
            // (Equipment.GetTotalPhysicalArmorRating: the core damage resist tag and armor durability included)
            if (e.Buffs != null && e.equipment != null)
                sb.Append("\n  armor: ").Append(ScLoadout.ArmorResistCvar).Append('=').Append(e.Buffs.GetCustomVar(ScLoadout.ArmorResistCvar).ToString("0.##"))
                  .Append(" rating ").Append(e.equipment.GetTotalPhysicalArmorRating(null, null).ToString("0.#")).Append('%');
            sb.Append("\n  hostility: ").Append(Hostility(e));
            sb.Append("\n  uai: ").Append(UaiProbe(e));
            // the M11 fix 2 (STUCK_DIAG 5c): the move helper, the path and the path finder; and a member's post
            sb.Append("\n  nav: ").Append(ScCommunity.NavLine(e));
            if (m != null && m.Post != Vector3i.zero) sb.Append("\n  post: ").Append(ScCommunity.PostReport(m, e));
            sb.Append("\n  record: ").Append(m != null ? "member " + m.Name + " (" + m.Status + ", class " + m.Class + ")" : (pr != null ? "prospect (class " + pr.Class + ")" : "none"))
              .Append(" community=").Append(ScXnpc.IsCommunity(e));
            // looks and names
            EModelSDCS em = e.emodel as EModelSDCS;
            Archetype arch = em != null ? em.Archetype : null;
            sb.Append("\n  look: source=").Append(ScLooks.SourceOf(e.entityId)).Append(" archetype=").Append(arch != null ? arch.Name + " (" + arch.Sex + ")" : "-")
              .Append(" isMale=").Append(e.IsMale).Append(" - ").Append(ScLooks.Describe(ScLooks.Get(e)));
            sb.Append("\n  worn:");
            for (int slot = 0; slot < (ScClassic.Wears(ScLooks.Get(e)) ? ScClassic.FirstSlot + ScClassic.Count : 4); slot++)
            {
                if (slot == 0 && ScClassic.Wears(ScLooks.Get(e))) slot = ScClassic.FirstSlot;      // round CC1: the ten garments
                ItemValue iv = e.equipment != null && slot < e.equipment.GetSlotCount() ? e.equipment.GetSlotItem(slot) : null;
                // name:quality, then the wear (UseTimes of MaxUseTimes) so armor damage can be watched
                sb.Append(' ').Append(iv != null && !iv.IsEmpty() && iv.ItemClass != null
                    ? iv.ItemClass.GetItemName() + ":" + iv.Quality + " (" + iv.UseTimes.ToString("0.#") + "/" + iv.MaxUseTimesBase + ")" : "-");
            }
            EntityAliveSDXV4 v4 = e as EntityAliveSDXV4;
            sb.Append("\n  name: FirstName=").Append(v4 != null ? v4.FirstName : "-").Append(" display=").Append(ScCommunity.DisplayName(e))
              .Append(" registry=").Append(m != null ? m.Name : "-");
            // weapons
            var enter = new List<string>();
            if (e.itemsOnEnterGame != null)
                foreach (ItemStack st in e.itemsOnEnterGame)
                    if (st != null && !st.IsEmpty() && st.itemValue.ItemClass != null) enter.Add(st.itemValue.ItemClass.GetItemName() + "x" + st.count);
            ItemClass held = e.inventory != null ? e.inventory.holdingItem : null;
            sb.Append("\n  weapons: itemsOnEnterGame=[").Append(string.Join(", ", enter.ToArray())).Append("] held=").Append(held != null ? held.GetItemName() : "-")
              .Append(held != null && e.inventory.holdingItemItemValue.MaxUseTimes > 0 ? " (" + e.inventory.holdingItemItemValue.UseTimes.ToString("0.#") + "/" + e.inventory.holdingItemItemValue.MaxUseTimes + ")" : "")
              .Append(" _currentWeapon=").Append(ScNpc.CurrentWeapon(e) ?? "-").Append(" _defaultWeapon=").Append(ScNpc.DefaultWeapon(e) ?? "-");
            if (e.Buffs != null)
            {
                Loadout pair = ScLoadout.Current(e);
                sb.Append(" sc_loadout_r/m=").Append(e.Buffs.GetCustomVar(ScLoadout.RangedCvar)).Append('/').Append(e.Buffs.GetCustomVar(ScLoadout.MeleeCvar))
                  .Append(" pair=").Append(pair != null ? pair.ToString() : "-")
                  .Append(" record=").Append(m != null && m.Loadout != null ? m.Loadout.ToString() : "-")
                  .Append(" ammoSeeded=").Append(e.Buffs.GetCustomVar(ScLoadout.AmmoSeededCvar) > 0f)
                  .Append(" CurrentWeaponClass=").Append(e.Buffs.HasCustomVar("CurrentWeaponClass") ? e.Buffs.GetCustomVar("CurrentWeaponClass").ToString() : "-")
                  .Append(" SdcsReloading=").Append(e.Buffs.GetCustomVar("SdcsReloading"))
                  .Append(" SdcsLastMelee=").Append(e.Buffs.HasCustomVar("SdcsLastMelee") ? ItemName((int)e.Buffs.GetCustomVar("SdcsLastMelee")) : "-");
#if SC_V34
                // round R1: a raider on 0-XNPCCore's bandits - its rolled entry, kit, index guard, window and pre-marks
                if (ScXnpc.IsBanditRaider(e)) sb.Append("\n  ").Append(ScBandits.Describe(e));
#endif
            }
            sb.Append("\n  ammo: ").Append(XnpcAmmo(e, held));
#if SC_V34
            // round lr1: the magazine a gun was put away with, waiting in her stores to go back in on the draw
            if (ScMags.Active) sb.Append("\n  put away (round lr1): ").Append(ScMags.DescribePutAway(e));
#endif
            if (ScRegistry.Loaded) sb.Append("\n  resupply: ").Append(ScAmmo.Describe(e));
            sb.Append("\n  overwhelmed: ").Append(ScArms.Describe(e));
            sb.Append("\n  ").Append(ScTeam.Line(e));             // round tm1
            sb.Append("\n  ").Append(ScPosture.Line(e));          // round k4
            sb.Append("\n  hand: ").Append(ScArms.HandState(e));  // round k4
            sb.Append("\n  ").Append(ScInvestigate.Line(e));      // round k4
            sb.Append("\n  ").Append(ScRetreat.Line(e));         // round rt1
            sb.Append("\n  ").Append(ScBackOff.Line(e));         // round k1
#if SC_V34
            sb.Append("\n  ").Append(ScReach.Describe(e));
#endif
            sb.Append("\n  ").Append(ScRelax.Describe(e));
            // XNPC kill levels and buffs
            if (e.Buffs != null)
            {
                sb.Append("\n  levels:");
                foreach (string c in XnpcLevelCvars) sb.Append(' ').Append(c).Append('=').Append(e.Buffs.HasCustomVar(c) ? e.Buffs.GetCustomVar(c).ToString("0.###") : "-");
                sb.Append(" Progression=").Append(e.Progression != null ? "level " + e.Progression.Level : "null");
#if SC_V34
                // round X1 (0-XNPCCore 3.4.02): the hip-spread cvars XNPC's aim ticks write (X18/X19 hold them on our bodies)
                // and the hip spread multiplier the game reads for the held item now (0 = the gun adds no spread)
                ItemValue hiv = e.inventory != null ? e.inventory.holdingItemItemValue : null;
                sb.Append("\n  aim spread: ").Append(Patches_Xnpc.AimSpreadCvar).Append('=')
                  .Append(e.Buffs.HasCustomVar(Patches_Xnpc.AimSpreadCvar) ? e.Buffs.GetCustomVar(Patches_Xnpc.AimSpreadCvar).ToString("0.###") : "-")
                  .Append(' ').Append(Patches_Xnpc.BanditSpreadCvar).Append('=')
                  .Append(e.Buffs.HasCustomVar(Patches_Xnpc.BanditSpreadCvar) ? e.Buffs.GetCustomVar(Patches_Xnpc.BanditSpreadCvar).ToString("0.###") : "-")
                  .Append(" hipSpreadMult=").Append(hiv != null && !hiv.IsEmpty() ? EffectManager.GetValue(PassiveEffects.SpreadMultiplierHip, hiv, 1f, e).ToString("0.###") : "-")
                  .Append(" (SC holds ").Append(ScConfig.XnpcAimSpread.ToString("0.###")).Append(" on its bodies)");
                // round X1: 0-XNPCCore 3.4.02's Charismatic Nature on a hire (SdcsLeadershipTick: needs the Owner cvar and the
                // leader in the world; SC leaves it to 0-XNPCCore)
                sb.Append("\n  leadership: SdcsNpcLeadership=").Append(e.Buffs.HasBuff("SdcsNpcLeadership"))
                  .Append(" SdcsLeadRegen=").Append(e.Buffs.GetCustomVar("SdcsLeadRegen").ToString("0.###"))
                  .Append(" SdcsLeadDamage=").Append(e.Buffs.GetCustomVar("SdcsLeadDamage").ToString("0.###"))
                  .Append(" SdcsLeadResist=").Append(e.Buffs.GetCustomVar("SdcsLeadResist").ToString("0.###"))
                  .Append(" Owner=").Append(e.Buffs.GetCustomVar("Owner").ToString("0"))
                  .Append(" byScAsResident=").Append(e.Buffs.HasCustomVar(Patches_Xnpc.LeadMarkCvar));
#endif
                sb.Append("\n  buffs:");
                foreach (string b in XnpcBuffs) sb.Append(' ').Append(b).Append('=').Append(e.Buffs.HasBuff(b));
                sb.Append("\n  orders:");
                foreach (string c in XnpcOrderCvars) sb.Append(' ').Append(c).Append('=').Append(e.Buffs.HasCustomVar(c) ? e.Buffs.GetCustomVar(c).ToString("0.##") : "-");
                bool retainer = false;
                foreach (string c in Patches_VoiceControl.ContractCvars) if (e.Buffs.HasCustomVar(c)) retainer = true;
                sb.Append(" Retainer*=").Append(retainer ? "yes" : "none");
                // migration M2: how the community reads the order (a follower's voice order is a member state)
                sb.Append("\n  member state: ").Append(ScOrders.Describe(e));
                if (m != null)
                {
                    string word = ScOrders.StateWord(m);
                    sb.Append(" status=").Append(m.Status).Append(" heldOrder=").Append(m.HeldOrder).Append(word.Length > 0 ? " (" + word + ")" : "")
                      .Append(" followPending=").Append(m.FollowIssued > 0f);
                }
                sb.Append(" hiredBy=").Append(ScCommunity.HiredBy(e)).Append(" dynamicFollow=").Append(ScXnpc.HasDynamicFollow(e))
                  .Append(" ourDoorOpener=").Append(ScDoors.UsesOurOpener(e));
            }
            sb.Append("\n  move: onMission=").Append(ScNpc.IsOnMission(e)).Append(" moveSpeed=").Append(e.moveSpeed.ToString("0.##"))
              .Append(" moveSpeedPanic=").Append(e.moveSpeedPanic.ToString("0.##")).Append(" GetMoveSpeedPanic()=").Append(e.GetMoveSpeedPanic().ToString("0.##"))
              .Append(" passiveSpeedMod=").Append(e.GetPassiveEffectSpeedModifier().ToString("0.##")).Append(" running=").Append(e.MovementRunning);
            if (ScNpc.IsV4(e))   // migration M4.1: what a runner hands FindPath for RunnerRunMps / RunnerWalkMps
                sb.Append(" runnerPath run/walk=").Append(ScXnpc.PathSpeed(ScConfig.RunnerRunMps, true).ToString("0.##"))
                  .Append('/').Append(ScXnpc.PathSpeed(ScConfig.RunnerWalkMps, false).ToString("0.##"));
            sb.Append("\n  medic: ").Append(ScMedic.Describe(e));
            sb.Append("\n  hooks: ").Append(Patches_Xnpc.Report());
            return sb.ToString();
        }

        /// <summary>
        /// One NPC's side of a fight, for sc xnpc &lt;id&gt; (M10 probe P1): its faction, the class's enemy flag, whether
        /// SCore's targeting makes it an enemy of the local player and lets the player hurt it, its attack and revenge
        /// targets, whether it may be hired, its vanilla door flag, the no_voice tag and its AI packages.
        /// </summary>
        private static string Hostility(EntityAlive e)
        {
            var sb = new StringBuilder();
            try
            {
                Faction f = FactionManager.Instance != null ? FactionManager.Instance.GetFaction(e.factionId) : null;
                EntityClass ec;
                bool enemyEntity = EntityClass.list.TryGetValue(e.entityClass, out ec) && ec != null && ec.bIsEnemyEntity;
                sb.Append("faction=").Append(f != null ? f.Name : e.factionId.ToString()).Append(" IsEnemyEntity=").Append(enemyEntity);
                EntityPlayer p = Me;                 // round MP2: the sender
                if (p != null)
                    sb.Append(" enemyOfYou=").Append(EntityTargetingUtilities.IsEnemy(e, p))
                      .Append(" youCanHurt=").Append(EntityTargetingUtilities.CanTakeDamage(e, p))
                      .Append(" youCanMelee=").Append(EntityTargetingUtilities.CanDamage(p, e))
                      .Append(" trust=").Append(ScTrust.Subject(e) ? ScTrust.Level(e, p).ToString() : "n/a");
                sb.Append(" target=").Append(Who(e.GetAttackTarget())).Append(" revenge=").Append(Who(e.GetRevengeTarget()))
                  .Append(" hirable=").Append(ScNpc.IsHirable(e)).Append(" canOpenDoors=").Append(e.moveHelper != null && e.moveHelper.CanOpenDoors)
                  .Append(" lead=").Append(e.Buffs != null ? Loadout.LeadName((int)e.Buffs.GetCustomVar(ScLoadout.LeadCvar)) : "-")
                  .Append(" (").Append(ScArms.LeadState(e)).Append(')')
                  .Append(" no_voice=").Append(e.HasAnyTags(FastTags<TagGroup.Global>.Parse("no_voice")))
                  .Append(" pkgs=[").Append(e.AIPackages != null ? string.Join(",", e.AIPackages.ToArray()) : "").Append(']');
            }
            catch (Exception ex)
            {
                ScLog.Once("console-hostility", ex);
                sb.Append(" (failed: ").Append(ex.Message).Append(')');
            }
            return sb.ToString();
        }

        /// <summary>
        /// sc xnpc &lt;id&gt;'s uai: line (M11 fix; GUARD_DIAG cause 3, a resident that never fired): what SCore's utility AI
        /// runs now - the action, its task and its target - and, for the foe (that target when it is an enemy, else the
        /// attack or revenge target, else the nearest enemy within the see distance), whether it is in the AI's candidate
        /// box at all, and the two questions the ranged attack asks: CanSeeTarget (SCoreUtils.CanSee) and InWeaponRange
        /// (the weapon's range and SCoreUtils.CanShoot, the clear-shot ray). Then what each of those two rays hits first
        /// and how far the local player stands from the line - a player in the line fails CanSee while CanShoot passes -
        /// and the base defence's verdict on that foe (UAIConsiderationScIntruder.Why), what it would do about it (ScEngage:
        /// approach, hold, or hand over to the pack's attack, and why) and the resident's own distance from its post
        /// against the stray limit. Main thread. Read-only but for what SCore's CanSee itself does on success: it puts the
        /// foe in the NPC's see cache, as the AI's own CanSeeTarget does with the same answer every 0.2 s.
        /// </summary>
        private static string UaiProbe(EntityAlive e)
        {
            var sb = new StringBuilder();
            try
            {
                UAI.Context ctx = e.utilityAIContext;
                if (ctx == null) return "no utility AI context";
                UAI.UAIAction act = ctx.ActionData.Action;
                UAI.UAITaskBase task = ctx.ActionData.CurrentTask;
                object target = ctx.ActionData.Target;
                EntityAlive ta = target as EntityAlive;
                sb.Append("action=").Append(act != null ? act.Name : "-").Append(" task=").Append(task != null ? task.GetType().Name : "-")
                  .Append(ctx.ActionData.Started ? " started" : "").Append(ctx.ActionData.Executing ? " executing" : "").Append(" target=");
                if (ta != null) sb.Append(ta == e ? "self" : Who(ta) + " at " + e.GetDistance(ta).ToString("0.#") + " m");
                else if (target is Vector3) sb.Append(((Vector3)target).ToString("0.#"));
                else sb.Append('-');

                string from;
                EntityAlive foe = ProbeFoe(e, ta, out from);
                if (foe == null)
                {
                    sb.Append("; no foe (no enemy target and none within ").Append(e.GetSeeDistance().ToString("0")).Append(" m)");
                    return sb.ToString();
                }
                float dist = e.GetDistance(foe);
                // SCore's candidate box (UAIBase_considerAction): the NPC's bounds grown by its see distance - Bounds.Expand
                // adds half on each side - tested against the other entity's bounds, as World.GetEntitiesInBounds does
                Bounds box = e.boundingBox;
                box.Expand(e.GetSeeDistance());
                sb.Append("; foe ").Append(Who(foe)).Append(' ').Append(foe.EntityName).Append(" (").Append(from).Append(") at ")
                  .Append(dist.ToString("0.#")).Append(" m").Append(box.Intersects(foe.boundingBox) ? "" : " OUTSIDE the AI's search box")
                  .Append(": CanSee=").Append(UAI.SCoreUtils.CanSee(e, foe));
                // InWeaponRange as SCore computes it for action 0 (fire on a player gun, the swing on a melee weapon)
                ItemClass held = e.inventory != null ? e.inventory.holdingItem : null;
                ItemAction a0 = held != null && held.Actions != null && held.Actions.Length > 0 ? held.Actions[0] : null;
                ItemActionRanged ranged = a0 as ItemActionRanged;
                ItemInventoryData hd = e.inventory != null ? e.inventory.holdingItemData : null;
                ItemActionRanged.ItemActionDataRanged rd = ranged != null && hd != null && hd.actionData != null && hd.actionData.Count > 0
                    ? hd.actionData[0] as ItemActionRanged.ItemActionDataRanged : null;
                if (ranged != null && rd != null)
                {
                    float range = ranged.GetRange(rd);
                    float engage = ScShooting.CapRange(e, range, foe);
                    bool clear = UAI.SCoreUtils.CanShoot(e, foe, range);
                    sb.Append(" clearShot=").Append(clear).Append(" range=").Append(range.ToString("0.#"))
                      .Append(engage < range ? " engage=" + engage.ToString("0.#") : ScShooting.ReturnsFire(e, foe) ? " (returning fire)" : "")
                      .Append(" InWeaponRange=").Append(clear && dist <= engage)
                      .Append(" shotRay=").Append(FirstHit(e, foe, range, -1)).Append(" (").Append(ScShooting.Describe(e)).Append(')');
                }
                else
                {
                    // the reach SCore reads (the action's Range field, 1.5 m when 0) and the one SC gives it (ScMelee, the M11 fix 2)
                    float scoreReach = a0 != null && a0.Range != 0f ? a0.Range : ScMelee.SCoreFallbackReach;
                    sb.Append(' ').Append(ScMelee.Describe(e, dist, scoreReach));
                }
                sb.Append(" seeRay=").Append(FirstHit(e, foe, e.GetSeeDistance(), UAI.SCoreUtils.GetHitMaskByWeaponBuff(e)));
                EntityPlayer p = Me;                 // round MP2: the sender
                if (p != null) sb.Append(" player ").Append(PlayerFromLine(e, foe, p));
                string why = UAI.UAIConsiderationScIntruder.Why(e, foe);
                float rest = UAI.ScDefendState.RestLeft(e.entityId);
                float fromPost = UAI.UAIConsiderationScIntruder.FromPost(e);
                string engageWhy;
                UAI.ScEngage.Verdict verdict = UAI.ScEngage.Classify(e, foe, out engageWhy);
                sb.Append("; defend (radius ").Append(ScConfig.DefendBaseRadius).Append(" m): ").Append(why ?? "intruder")
                  .Append(rest > 0f ? " (rests " + rest.ToString("0") + " s more)" : "")
                  .Append(", engage=").Append(verdict == UAI.ScEngage.Verdict.Approach ? "approach (ScDefendBase)"
                                              : verdict == UAI.ScEngage.Verdict.Hold ? "hold (ScDefendHold)" : "hand over (the pack's attack)")
                  .Append(" - ").Append(engageWhy);
#if SC_V34
                // H1: whether 0-XNPCCore's HoldEngaged may stand and face this foe
                sb.Append("; HoldEngaged (H1): ").Append(UAI.UAIConsiderationScHoldEngagedHome.Describe(e, foe));
#endif
                if (fromPost >= 0f)
                {
                    sb.Append("; ").Append(fromPost.ToString("0.#")).Append(" m from its post");
                    if (UAI.UAIConsiderationScIntruder.Roams(ScRegistry.GetMember(e.entityId)))
                    {
                        // zone roaming (round hz): the stray limit is the zone + ResidentRoamZoneMargin - StrayMarginInside
                        float lim = Math.Max(0f, ScConfig.ResidentRoamZoneMargin - UAI.UAIConsiderationScIntruder.StrayMarginInside);
                        float outside = ScZone.DistanceOutside(e.position);
                        sb.Append(outside > lim ? " - BEYOND the stray limit, the zone + " + lim.ToString("0") + " m (the defence pauses)"
                                                : " (zone roaming: the stray limit is the zone + " + lim.ToString("0") + " m)");
                    }
                    else sb.Append(fromPost > UAI.UAIConsiderationScIntruder.StrayLimit ? " - BEYOND the " + UAI.UAIConsiderationScIntruder.StrayLimit.ToString("0") + " m stray limit (the defence pauses)" : "");
                }
            }
            catch (Exception ex)
            {
                ScLog.Once("console-uai", ex);
                sb.Append(" (failed: ").Append(ex.Message).Append(')');
            }
            return sb.ToString();
        }

        /// <summary>The probe's foe: the UAI target if it is an enemy, else the attack target, else the revenge target, else the nearest enemy in sight range.</summary>
        private static EntityAlive ProbeFoe(EntityAlive e, EntityAlive uaiTarget, out string from)
        {
            from = "uai target";
            if (uaiTarget != null && uaiTarget != e && !uaiTarget.IsDead() && EntityTargetingUtilities.IsEnemy(e, uaiTarget)) return uaiTarget;
            from = "attack target";
            EntityAlive t = e.GetAttackTarget();
            if (t != null && !t.IsDead()) return t;
            from = "revenge target";
            t = e.GetRevengeTarget();
            if (t != null && !t.IsDead()) return t;
            from = "nearest enemy";
            float see = e.GetSeeDistance(), best = float.MaxValue;
            EntityAlive found = null;
            var list = new List<Entity>();
            e.world.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(e.position, new Vector3(2f * see, 2f * see, 2f * see)), list);
            foreach (Entity en in list)
            {
                EntityAlive a = en as EntityAlive;
                if (a == null || a == e || a.IsDead() || !EntityTargetingUtilities.IsEnemy(e, a)) continue;
                float d = (a.position - e.position).sqrMagnitude;
                if (d < best) { best = d; found = a; }
            }
            return found;
        }

        /// <summary>
        /// What a ray from e's head to t's head hits first, cast as SCore casts it: hitMask -1 = CanShoot's ray
        /// (Voxel.Raycast with transparent and non-collidable blocks: glass, cobwebs and plants stop it), otherwise
        /// CanSee's ray with that hit mask (it passes those). "target" is what both want; a block, the player or another
        /// entity in front of it fails the test (CanShoot passes on any entity, CanSee only on the target).
        /// </summary>
        private static string FirstHit(EntityAlive e, EntityAlive t, float length, int hitMask)
        {
            Vector3 from = e.getHeadPosition();
            Vector3 dir = t.getHeadPosition() - from;
            Ray ray = new Ray(from, dir);
            ray.origin += dir.normalized * 0.2f;
            bool hit = hitMask < 0 ? Voxel.Raycast(e.world, ray, length, true, true) : Voxel.Raycast(e.world, ray, length, hitMask, 0f);
            WorldRayHitInfo info = Voxel.voxelRayHitInfo;
            if (!hit || info == null) return "nothing";
            if (GameUtils.IsBlockOrTerrain(info.tag))
            {
                BlockValue bv = e.world.GetBlock(info.hit.blockPos);
                return "block " + (bv.Block != null ? bv.Block.GetBlockName() : "?") + " at " + info.hit.blockPos;
            }
            Transform root = info.transform != null ? GameUtils.GetHitRootTransform(info.tag, info.transform) : null;
            EntityAlive who = root != null ? root.GetComponent<EntityAlive>() : null;
            if (who == null) return "other (" + info.tag + ")";
            if (who == t) return "target";
            if (who == e) return "self";
            return (who is EntityPlayer ? "PLAYER " : "entity ") + who.entityId;
        }

        /// <summary>How far the player's chest is from the head-to-head line between e and t, and whether it is between them.</summary>
        private static string PlayerFromLine(EntityAlive e, EntityAlive t, EntityPlayer p)
        {
            Vector3 a = e.getHeadPosition(), b = t.getHeadPosition(), c = p.getChestPosition();
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float k = len2 > 0.0001f ? Vector3.Dot(c - a, ab) / len2 : 0f;
            if (k <= 0f || k >= 1f) return "not between them";
            float off = (a + ab * k - c).magnitude;
            return off.ToString("0.0") + " m from the line, between them" + (off < 0.6f ? " (IN THE LINE)" : "");
        }

        /// <summary>A target for the console: "-", an entity id, or "player &lt;id&gt;".</summary>
        private static string Who(EntityAlive a)
        {
            return a == null ? "-" : (a is EntityPlayer ? "player " : "") + a.entityId;
        }

        /// <summary>
        /// sc raiders [r] - every living raider (SC's raider classes on XNPC's body, M10) within r metres (40): id, name,
        /// class, its pair and lead, the rounds left for its gun (bag plus magazine, and with Locked &amp; Loaded its magazines
        /// and how many, M11; never resupplied), its XNPC level, its
        /// attack and revenge targets, vanilla's door flag, what it holds, the lead rule's state, its health, distance and
        /// speed, what killing it pays (kill XP from the pair, round 3) and its map marker (sleeper or not). The M10 probes
        /// read this line. 3.4 (W2): then one line on SC's wild raider entries while another mod has the game's enemy biome
        /// spawns off; sc raiders wild prints every W2 counter instead (ScWildRaiders.Lines).
        /// </summary>
        private static void RaidersCmd(List<string> p)
        {
#if SC_V34
            // W2: sc raiders wild - SC's wild raider entries while another mod has the game's enemy biome spawns off
            if (p.Count >= 2 && p[1].Equals("wild", StringComparison.OrdinalIgnoreCase))
            {
                var wild = new List<string>();
                ScWildRaiders.Lines(wild);
                foreach (string l in wild) Output("[SC] " + l);
                return;
            }
#endif
            World w = ScCommunity.World;
            EntityPlayer player = Me;                // round MP2: around the sender
            if (w == null || player == null) { Output("[SC] no world / player"); return; }
            float r = 40f;
            if (p.Count >= 2) float.TryParse(p[1], out r);
            r = Mathf.Clamp(r, 2f, 400f);
            var list = new List<Entity>();
            // both of SCore's NPC classes derive from EntityTrader; IsRaider keeps only ours
            w.GetEntitiesInBounds(typeof(EntityTrader), new Bounds(player.position, new Vector3(2f * r, 2f * r, 2f * r)), list);
            int n = 0, dead = 0;
            foreach (Entity en in list)
            {
                EntityAlive e = en as EntityAlive;
                if (e == null || !ScXnpc.IsRaider(e)) continue;
                float dist = (e.position - player.position).magnitude;
                if (dist > r) continue;
                if (e.IsDead()) { dead++; continue; }
                n++;
                Loadout l = ScLoadout.Current(e);
                ItemClass gun = ScAmmo.PairGun(e);
                ItemValue held = e.inventory != null ? e.inventory.holdingItemItemValue : null;
                string level = e.Buffs != null && e.Buffs.HasCustomVar("SdcsNpcLevel") ? e.Buffs.GetCustomVar("SdcsNpcLevel").ToString("0") : "-";
                string mags = gun != null ? ScMags.Describe(e, gun) : "";
                Output("[SC] " + e.entityId + " " + ScCommunity.DisplayName(e) + " (" + ScCommunity.ClassName(e) + ") "
                       + (l != null ? l.ToString() : "no pair")
                       + " rounds " + (gun != null ? ScAmmo.Rounds(e, gun).ToString() : "-") + (mags.Length > 0 ? " (" + mags + ")" : "")
                       + " level " + level + " target " + Who(e.GetAttackTarget()) + " revenge " + Who(e.GetRevengeTarget())
                       + " canOpenDoors " + (e.moveHelper != null && e.moveHelper.CanOpenDoors)
                       + " holding " + (held != null && !held.IsEmpty() && held.ItemClass != null ? held.ItemClass.GetItemName() : "nothing")
                       + " " + ScArms.LeadState(e) + " hp " + e.Health + "/" + e.GetMaxHealth() + " at " + dist.ToString("0.#") + " m speed " + e.GetVelocityPerSecond().magnitude.ToString("0.0") + " m/s"
                       + " killXp " + ScLoadout.KillXp(e) + " (" + ScLoadout.RaiderXpCvar + " " + (e.Buffs != null ? e.Buffs.GetCustomVar(ScLoadout.RaiderXpCvar).ToString("0.##") : "-") + ")"
                       + " marker " + (e.NavObject != null ? "on" : "off") + (e.IsSleeper ? " (sleeper)" : "")
#if SC_V34
                       + (ScXnpc.IsBanditRaider(e) ? " - " + ScBandits.Describe(e) : "")
#endif
                       );
            }
            Output("[SC] " + n + " raider(s) within " + r + " m" + (dead > 0 ? " (" + dead + " dead)" : ""));
#if SC_V34
            Output("[SC] " + ScWildRaiders.Summary());
#endif
        }

        /// <summary>An item type id as its name (XNPC keeps SdcsLastMelee as one), or the number when it is no item.</summary>
        private static string ItemName(int type)
        {
            ItemClass ic = type > 0 ? ItemClass.GetForId(type) : null;
            return ic != null ? ic.GetItemName() : type.ToString();
        }

        /// <summary>
        /// For the held ranged weapon: the magazine, Locked &amp; Loaded's magazines for it (M11: how many, and their rounds
        /// with the gun's own - NpcMagazines.Rounds), and the reserve of each of its ammo types in every store.
        /// </summary>
        private static string XnpcAmmo(EntityAlive e, ItemClass held)
        {
            ItemActionRanged ranged = null;
            if (held != null && held.Actions != null)
                foreach (ItemAction a in held.Actions) { ranged = a as ItemActionRanged; if (ranged != null) break; }
            if (ranged == null || ranged.MagazineItemNames == null) return "not holding a ranged weapon";
            var sb = new StringBuilder();
            ItemValue hv = e.inventory.holdingItemItemValue;
            sb.Append("magazine ").Append(hv != null ? hv.Meta : 0);
#if SC_V34
            // round nc1 (X26): 0-XNPCCore's banked rounds for this gun (its magazine table) - none after a load or an unload now
            string rc = NPCSdcsCharacters.Pure.GivenWeaponRules.TableRoundsCVar(held.Id);
            sb.Append("; 0-XNPCCore's table ").Append(e.Buffs != null && e.Buffs.HasCustomVar(rc) ? e.Buffs.GetCustomVar(rc).ToString("0") : "none");
#endif
            if (ScMags.Active)
            {
                string mags = ScMags.Describe(e, held);
                sb.Append("; Locked & Loaded: ").Append(mags.Length > 0 ? mags + " with the gun's own" : "no magazines (reloads from loose rounds)");
            }
            ItemStack[] window = HarvestManager.Has(e.entityId) ? ScNpc.Items(e) : null;
#if SC_V34
            // 3.4: the bag's and the toolbelt's grids (read only)
            ItemStack[] bag = e.bag != null ? e.bag.ItemGrid.items : null;
            ItemStack[] belt = e.inventory != null ? e.inventory.ItemGrid.items : null;
#else
            ItemStack[] bag = e.bag != null ? e.bag.GetSlots() : null;
            ItemStack[] belt = e.inventory != null ? e.inventory.GetSlots() : null;
#endif
            foreach (string name in ranged.MagazineItemNames)
            {
                ItemValue ammo = ItemClass.GetItem(name, true);
                if (ammo == null || ammo.IsEmpty()) continue;
                sb.Append("; ").Append(name).Append(": window ").Append(CountOf(window, ammo.type)).Append(" bag ").Append(CountOf(bag, ammo.type))
                  .Append(" toolbelt ").Append(CountOf(belt, ammo.type));
            }
            return sb.ToString();
        }

        private static int CountOf(ItemStack[] slots, int type)
        {
            if (slots == null) return 0;
            int n = 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && !slots[i].IsEmpty() && slots[i].itemValue.type == type) n += slots[i].count;
            return n;
        }

        private static void Relink()
        {
            World w = ScCommunity.World;
            EntityPlayer p = Me;                     // round MP2: the sender
            if (w == null || p == null) { Output("[SC] no world / player"); return; }
            ScTicker.Relink(w, p);
            Output("[SC] relinked");
        }

        /// <summary>
        /// sc repost &lt;member&gt; (the M11 fix 2): a loaded resident gets a new post, as the stuck watchdog's loop protection
        /// gives one (ScCommunity.Repost: the old post is not given back this session, no teleport - it walks there). For
        /// testing and as a manual cure for a post that does not work. Host only.
        /// </summary>
        private static void RepostCmd(List<string> p)
        {
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            Member m = p.Count > 1 ? FindMember(p[1]) : null;
            if (m == null) { Output("[SC] usage: sc repost <member id|name> - gives a resident a new post"); return; }
            if (m.Status != MemberStatus.Resident) { Output("[SC] " + m.Name + " is " + m.Status + ", not a resident at a post"); return; }
            if (ScWatch.OnWatch(m)) { Output("[SC] " + m.Name + " is on watch at " + ScWatch.Label(m.WatchPost) + " - sc watch relieve first"); return; }
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            if (npc == null) { Output("[SC] " + m.Name + " is not loaded"); return; }
            Vector3i old = m.Post;
            bool moved = ScCommunity.Repost(m, npc, "sc repost", ScCommunity.StuckDiag(m, npc), false);
            Output("[SC] " + m.Name + (moved ? ": post " + old + " -> " + m.Post + " (" + ScCommunity.PostLine(m, npc) + ")" : " keeps the post " + old + ": no other spot with a real floor within PostRadius"));
        }

        /// <summary>
        /// Round nv1 (review): m1 - sc stuck [list] lists the remembered gaps (and the spots noted once); sc stuck clear drops them all,
        /// so a passage the second-end rule closed by mistake opens at once. Host only (the gaps live on the server); admin, as all of sc.
        /// Round PT1: sc stuck walls [r] - the home zones' walls (ScWalls) and the wall cells within r meters of you (8 by default).
        /// </summary>
        private static void StuckCmd(List<string> p)
        {
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "list";
            if (sub == "clear")
            {
                int n = ScStuck.GapClear();
                Output("[SC] gaps cleared: " + n + " avoided gap(s) and every spot noted once - walks may use them again");
                return;
            }
            if (sub == "walls")
            {
                float r = 8f;
                if (p.Count > 2 && (!float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r) || r <= 0f)) r = 8f;
                var wl = new List<string>();
                if (Me != null) ScWalls.ListNear(Me.position, Mathf.Min(r, 64f), 40, wl);
                else wl.Add("walls (round PT1): " + ScWalls.Report());
                Output("[SC] " + wl[0]);
                for (int i = 1; i < wl.Count; i++) Output("  " + wl[i]);
                return;
            }
            if (sub != "list") { Output("[SC] usage: sc stuck [list | clear | walls [meters]]"); return; }
            var lines = new List<string>();
            ScStuck.GapList(lines);
            Output("[SC] gaps walked round (round nv1): " + ScStuck.GapReport());
            foreach (string s in lines) Output("  " + s);
        }

#if SC_V34
        /// <summary>
        /// Round PF1: sc route - ScRoute's counters. sc route &lt;id|name&gt; [x y z] - her routes between her and a spot (block
        /// coordinates; none: her training spot - the gym spot, or the range spot or target of her string; round FX10: or a
        /// cleaner's spot at her latrine; round PL1: or a patient's floor beside her Infirmary bed): her own planner
        /// forward (its state, length, end against the spot, the waypoints) and back from the spot (the first step over the climb
        /// limit, and walked her way the first step she has no link for), the game's own rules forward, and her base's remembered
        /// gaps. Host only (the path finder and the AI run there); the routes are planned at once.
        /// </summary>
        private static void RouteCmd(List<string> p)
        {
            if (!ScCommunity.IsHost) { Output("[SC] host only"); return; }
            if (p.Count < 2) { Output("[SC] route: " + ScRoute.Report() + " - usage: sc route <id|name> [x y z]"); return; }
            Member m = FindMember(p[1]);
            if (m == null) { Output("[SC] no member '" + p[1] + "'"); return; }
            EntityAlive npc = ScCommunity.FindNpc(m.Id);
            if (npc == null) { Output("[SC] " + m.Name + " is not loaded"); return; }
            Vector3 spot;
            if (p.Count >= 5)
            {
                int x, y, z;
                if (!int.TryParse(p[2], out x) || !int.TryParse(p[3], out y) || !int.TryParse(p[4], out z))
                {
                    Output("[SC] usage: sc route <id|name> [x y z] (block coordinates)");
                    return;
                }
                spot = new Vector3(x + 0.5f, y, z + 0.5f);
            }
            else
            {
                // round FX10 (review): a cleaner's spot at her latrine too (LatrineOf: GymStand's spot, as a trainee's)
                ScTraining.Session s = ScTraining.GymOf(m.Id) ?? ScTraining.LatrineOf(m.Id);
                ScRangePractice.Bout b = ScRangePractice.BoutOf(m.Id);
                Vector3 bedFloor;
                bool handsOff;
                if (s != null && s.StandKnown) spot = s.Stand;
                else if (b != null) spot = b.Phase == ScRangePractice.PhaseVisit ? b.VisitStand : b.Stand;
                // round PL1: a patient's bed's floor
                else if (ScPatients.WalkSpot(npc, out bedFloor, out handsOff)) spot = bedFloor;
                else
                {
                    Output("[SC] " + m.Name + " has no training or cleaning spot now, nor a walk to an Infirmary bed"
                           + " - give one: sc route <id|name> x y z");
                    return;
                }
            }
            var lines = new List<string>();
            try
            {
                ScRoute.Explain(npc, spot, lines);
            }
            catch (Exception e)
            {
                lines.Add("failed: " + e.Message);
            }
            Output("[SC] route: " + (lines.Count > 0 ? lines[0] : ""));
            for (int i = 1; i < lines.Count; i++) Output(lines[i]);
        }
#endif

        /// <summary>
        /// sc home - the community home and whether its land claim still stands (round 32a: read-only; it adopts no claim,
        /// as nothing does unless AutoHomeFirstClaim). sc home set (or start) - a test aid: makes the land claim of yours you
        /// are standing in the home, else your first land claim that is not an outpost's, as the radial's "Start a community
        /// here" / "Set as community home" would.
        /// </summary>
        private static void Home(List<string> p)
        {
            EntityPlayer pl = Me;                    // round MP2: the sender - their claim, and the community's owner by their platform id
            string sub = p.Count > 1 ? p[1].ToLowerInvariant() : "";
            if (sub == "set" || sub == "start")
            {
                if (!ScCommunity.IsHost || pl == null) { Output("[SC] host only, in a game"); return; }
                Vector3i claim;
                bool here = ScZone.OwnClaimAt(pl, pl.GetBlockPosition(), out claim);
                if (!here && !ScZone.FirstOwnClaim(pl, out claim)) { Output("[SC] refused: you have no land claim that could be the home (an outpost's never is) - place one first"); return; }
                // round MP7 (core): your own relations (PerPlayer/PerParty) become a community only as Start a community here does it
                // (ScMembership.Start: MaxCommunities, the record turned into the community)
                CommunityState own = ScCommunities.ById(ScPlayers.CommunityOf(pl));
                if (ScMembership.Separate && own != null && own.Personal)
                {
                    string msg;
                    bool founded = ScMembership.Start(pl, claim, out msg);
                    Output("[SC] " + (founded ? "community started: home " + claim + " - your own relations are " + own.Label + " now" : "refused: " + ScActions.Localize(msg)));
                    return;
                }
                bool started = !ScZone.HasHome;
                Vector3i old = ScZone.Home;
                if (!started && old == claim) { Output("[SC] the land claim at " + claim + " is already the home"); return; }
                // round MP6 (fix G-m2): never on another community's home or outpost ground (home.set's own refusal)
                int otherCid = ScGates.OtherCommunityInClaim(claim, ScRegistry.CurrentId);
                if (otherCid >= 0) { Output("[SC] refused: the land claim at " + claim + " is on " + ScCommunities.ById(otherCid).Label + "'s ground"); return; }
                ScZone.SetHome(claim, pl);
                ScRegistry.SaveAtomic();
                ScLog.Out((started ? "community started: home set to " : "community home set to ") + claim + " by sc home set");
                Output("[SC] " + (started ? "community started: home " : "home moved from " + old + " to ") + claim
                       + (here ? " (the claim you stand in)" : " (your first land claim - you stand in none of yours)"));
                return;
            }
            if (sub != "") { Output("[SC] usage: sc home [set] - shows the home; set makes the claim you stand in (else your first) the home"); return; }
            bool live = ScZone.EnsureHome(pl);
            if (!ScZone.HasHome) Output("[SC] home <none> - start a community from a land claim's radial (Start a community here), or sc home set");
            else Output("[SC] home " + ScZone.Home + (live ? "" : " - its land claim is gone: pick Set as community home on another claim, or sc home set"));
        }

        private static void Dump()
        {
            Status();
            MembersCmd();
            Output("[SC] config: MaxMembers=" + ScConfig.MaxMembers + " MaxFollowers=" + ScConfig.MaxFollowers + " traits=" + ScConfig.Traits.Count
                   + " streamerNames=" + (ScConfig.StreamerNames ? ScConfig.NamesForText() : "off")
                   + " parsed=" + ScConfig.Parsed + " questAvailable=" + ScQuests.Available
                   + " residentPackage=" + UAI.UAIBase.AIPackages.ContainsKey(ScCommunity.ResidentPackage));
        }
    }
}
