using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round SP1 (2026-12-15): "sc spawnprobe on | off | report" - times every entity build while on, for the hitch a survivor's
    /// build makes. Off (the default, at every game start and once the world closes) nothing is patched and it costs nothing. "on" patches each
    /// target below with its own Harmony id (a prefix at Priority.First, a void finalizer at Priority.Last, so other mods'
    /// prefixes and postfixes on a target are inside its time); "off" takes every one of them back (UnpatchSelf). Each target is
    /// patched in its own try; one that is missing or fails is listed and skipped. Main thread only: a call on any other thread
    /// is not counted.
    ///
    /// A build is the outermost of EntityAsyncManager.EntityCreateHandle.TryComplete (once its assets are loaded) or
    /// WaitForComplete (the forced build), EntityFactory.CreateEntityOperation.CompleteEntity (the synchronous
    /// EntityFactory.CreateEntity path) and World.SpawnEntityInWorld; two builds of one entity in one frame are added together.
    /// A build of 30 ms or more logs one line: the class, the name, the id, the total, the frame's whole time (the next frame's
    /// delta) and every stage it went through with its time and calls. Stage times are inclusive (a stage includes the
    /// stages it calls), and a stage called inside itself is timed once. "report" sums the builds by class and the stages.
    /// </summary>
    public static class ScSpawnProbe
    {
        private const string HarmonyId = "SurvivorCommunity.SpawnProbe";
        private const double LogMs = 30.0;

        private sealed class Stage
        {
            public string Name;
            public int Depth;
            public long Start;
            public long RecTicks;
            public int RecCalls;
            public bool Touched;
            public long BuildTicks;
            public int BuildCalls;
            public long OutTicks;
            public int OutCalls;
        }

        private struct Tally
        {
            public Stage Stage;
            public long Ticks;
            public int Calls;
        }

        private sealed class Record
        {
            public int Id = -1;
            public Entity Body;
            public EntityFactory.CreateEntityOperation Op;
            public int Frame;
            public long Ticks;
            public int Builds;
            public string Nested;
            public readonly List<Tally> Tallies = new List<Tally>();
        }

        private sealed class ClassStat
        {
            public int Count;
            public int Over;
            public double TotalMs;
            public double MaxMs;
        }

        private static HarmonyLib.Harmony harmony;
        private static volatile bool active;
        private static int mainThread = -1;
        private static float since;
        private static readonly Dictionary<MethodBase, Stage> byMethod = new Dictionary<MethodBase, Stage>();
        private static readonly List<Stage> stages = new List<Stage>();
        private static readonly List<Stage> touched = new List<Stage>();
        private static readonly List<string> found = new List<string>();
        private static readonly List<string> missing = new List<string>();
        private static readonly List<bool> opened = new List<bool>();
        private static readonly List<Record> pending = new List<Record>();
        private static readonly Dictionary<string, ClassStat> byClass = new Dictionary<string, ClassStat>();
        private static Record current;
        private static int bracketDepth;
        private static int builds, over;
        private static double sumBuildMs;

        private static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        // ------------------------------------------------------------------ the console ----

        /// <summary>sc spawnprobe on | off | report (and scl spawnprobe, on a client's own game).</summary>
        internal static void ConsoleCmd(List<string> p, Action<string> output)
        {
            string arg = p != null && p.Count > 1 ? p[1].ToLowerInvariant() : "report";
            switch (arg)
            {
                case "on": On(output); break;
                case "off": Off(output); break;
                case "report": Report(output); break;
                default: output("[SC] usage: spawnprobe on | off | report"); break;
            }
        }

        private static void On(Action<string> output)
        {
            if (active) { output("[SC] spawn probe: already on (" + found.Count + " target(s) patched) - spawnprobe report, or spawnprobe off"); return; }
            mainThread = ThreadManager.MainThreadId != 0 ? ThreadManager.MainThreadId : Thread.CurrentThread.ManagedThreadId;
            byMethod.Clear();
            stages.Clear();
            found.Clear();
            missing.Clear();
            ResetCounts();
            harmony = new HarmonyLib.Harmony(HarmonyId);
            Stopwatch sw = Stopwatch.StartNew();
            try { Targets(); }
            catch (Exception e) { missing.Add("the target list stopped early (" + e.Message + ")"); }
            sw.Stop();
            active = true;
            since = Time.unscaledTime;
            string line = "spawn probe: on - " + found.Count + " target(s) patched in " + sw.ElapsedMilliseconds + " ms, "
                          + missing.Count + " missing" + (missing.Count > 0 ? " (" + string.Join("; ", missing.ToArray()) + ")" : "")
                          + "; builds of " + LogMs.ToString("0", CultureInfo.InvariantCulture) + " ms or more are logged";
            ScLog.Out(line);
            output("[SC] " + line);
        }

        private static void Off(Action<string> output)
        {
            if (!active && harmony == null) { output("[SC] spawn probe: already off"); return; }
            Stop("", output);
        }

        /// <summary>Unpatches everything and writes the builds not yet written (without their frame's time); output may be null.</summary>
        private static void Stop(string why, Action<string> output)
        {
            active = false;
            try { if (harmony != null) harmony.UnpatchSelf(); }
            catch (Exception e) { ScLog.Err("spawn probe: unpatching failed: " + e.Message); }
            harmony = null;
            int n = found.Count;
            byMethod.Clear();
            for (int i = 0; i < pending.Count; i++) Finish(pending[i], -1.0);     // the last frame's builds, without its time
            pending.Clear();
            current = null;
            bracketDepth = 0;
            opened.Clear();
            string line = "spawn probe: off" + why + " - " + n + " target(s) unpatched; " + builds + " build(s) timed (spawnprobe report still shows them)";
            ScLog.Out(line);
            if (output != null) output("[SC] " + line);
        }

        private static void ResetCounts()
        {
            pending.Clear();
            byClass.Clear();
            touched.Clear();
            opened.Clear();
            current = null;
            bracketDepth = 0;
            builds = over = 0;
            sumBuildMs = 0;
        }

        private static void Report(Action<string> output)
        {
            output("[SC] " + ScDress.Line());             // round NB1
            if (!active && found.Count == 0) { output("[SC] spawn probe: off, never on this session - spawnprobe on"); return; }
            output("[SC] spawn probe: " + (active ? "on for " + (int)(Time.unscaledTime - since) + " s, " + found.Count + " target(s) patched"
                                           : "off (" + found.Count + " target(s) were patched)")
                   + (missing.Count > 0 ? ", missing: " + string.Join("; ", missing.ToArray()) : ""));
            output("  " + builds + " build(s), " + over + " of " + LogMs.ToString("0", CultureInfo.InvariantCulture) + " ms or more, "
                   + sumBuildMs.ToString("0", CultureInfo.InvariantCulture) + " ms in all");
            var classes = new List<KeyValuePair<string, ClassStat>>(byClass);
            classes.Sort((a, b) => b.Value.TotalMs.CompareTo(a.Value.TotalMs));
            for (int i = 0; i < classes.Count; i++)
            {
                ClassStat c = classes[i].Value;
                output("  " + classes[i].Key + ": " + c.Count + " build(s), avg " + (c.TotalMs / Math.Max(1, c.Count)).ToString("0.0", CultureInfo.InvariantCulture)
                       + " ms, max " + c.MaxMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms, " + c.Over + " over");
            }
            var list = new List<Stage>(stages);
            list.Sort((a, b) => b.BuildTicks.CompareTo(a.BuildTicks));
            var sb = new StringBuilder("  top stages in builds (inclusive):");
            int shown = 0;
            for (int i = 0; i < list.Count && shown < 15; i++)
            {
                if (list[i].BuildCalls == 0) continue;
                sb.Append(shown == 0 ? " " : ", ").Append(list[i].Name).Append(' ').Append(Ms(list[i].BuildTicks).ToString("0.0", CultureInfo.InvariantCulture))
                  .Append(" ms x").Append(list[i].BuildCalls);
                shown++;
            }
            output(shown > 0 ? sb.ToString() : "  no stage ran inside a build yet");
            list.Sort((a, b) => b.OutTicks.CompareTo(a.OutTicks));
            sb.Length = 0;
            sb.Append("  the same outside builds:");
            shown = 0;
            for (int i = 0; i < list.Count && shown < 8; i++)
            {
                if (list[i].OutCalls == 0) continue;
                sb.Append(shown == 0 ? " " : ", ").Append(list[i].Name).Append(' ').Append(Ms(list[i].OutTicks).ToString("0.0", CultureInfo.InvariantCulture))
                  .Append(" ms x").Append(list[i].OutCalls);
                shown++;
            }
            if (shown > 0) output(sb.ToString());
        }

        // ------------------------------------------------------------------ the targets ----

        private enum Kind { Stage, Handle, Op, Spawn }

        private static void Targets()
        {
            // the builds' brackets (TryComplete and WaitForComplete time the whole build; CompleteEntity and SpawnEntityInWorld are
            // stages too)
            Type handle = typeof(EntityAsyncManager.EntityCreateHandle);
            Type op = typeof(EntityFactory.CreateEntityOperation);
            Add(Kind.Handle, null, handle, "TryComplete", Type.EmptyTypes);
            Add(Kind.Handle, null, handle, "WaitForComplete", Type.EmptyTypes);
            Add(Kind.Op, "CompleteEntity", op, "CompleteEntity", Type.EmptyTypes);
            Add(Kind.Spawn, "SpawnEntityInWorld", typeof(World), "SpawnEntityInWorld", new[] { typeof(Entity) });
            // the vanilla stages
            Add(Kind.Stage, "WaitForLoadingComplete (sync assets)", op, "WaitForLoadingComplete", Type.EmptyTypes);
            Add(Kind.Stage, "ApplyToEntity (Read)", typeof(EntityCreationData), "ApplyToEntity", null);
            Add(Kind.Stage, "InitEModel (model)", typeof(Entity), "InitEModel", null);
            Add(Kind.Stage, "EntityAlive.PostInit", typeof(EntityAlive), "PostInit", Type.EmptyTypes);
            Add(Kind.Stage, "EntityTrader.PostInit", typeof(EntityTrader), "PostInit", Type.EmptyTypes);
            Add(Kind.Stage, "EntityAlive.InitInventory", typeof(EntityAlive), "InitInventory", Type.EmptyTypes);
            Add(Kind.Stage, "EModelSDCS.Init", typeof(EModelSDCS), "Init", null);
            Add(Kind.Stage, "EModelSDCS.createModel", typeof(EModelSDCS), "createModel", null);
            Add(Kind.Stage, "EModelSDCS.GenerateMeshes", typeof(EModelSDCS), "GenerateMeshes", null);
            Add(Kind.Stage, "EModelSDCS.SetVisible", typeof(EModelSDCS), "SetVisible", null);
            Add(Kind.Stage, "SDCSUtils.CreateVizTP", typeof(SDCSUtils), "CreateVizTP", null);
            Add(Kind.Stage, "SDCSUtils.Stitch", typeof(SDCSUtils), "Stitch", null);
            Add(Kind.Stage, "SDCSUtils.setupEquipment", typeof(SDCSUtils), "setupEquipment", null);
            Add(Kind.Stage, "SDCSUtils.setupHairObjects", typeof(SDCSUtils), "setupHairObjects", null);
            Add(Kind.Stage, "SDCSUtils.setupHair", typeof(SDCSUtils), "setupHair", null);
            Add(Kind.Stage, "SDCSUtils.ApplySwatchToGameObject", typeof(SDCSUtils), "ApplySwatchToGameObject", null);
            // 0-XNPCCore's model class (by name)
            Type npcModel = ScTypes.Find("EModelSdcsNpc");
            Add(Kind.Stage, "EModelSdcsNpc.Init", npcModel, "Init", null, "EModelSdcsNpc");
            Add(Kind.Stage, "EModelSdcsNpc.createModel", npcModel, "createModel", null, "EModelSdcsNpc");
            Add(Kind.Stage, "EModelSdcsNpc.GenerateMeshes", npcModel, "GenerateMeshes", null, "EModelSdcsNpc");
            Add(Kind.Stage, "EModelSdcsNpc.PostInit", npcModel, "PostInit", null, "EModelSdcsNpc");
            Add(Kind.Stage, "EModelSdcsNpc.UpdateEquipment", npcModel, "UpdateEquipment", null, "EModelSdcsNpc");
            // SCore's two NPC classes
            foreach (Type t in ScNpc.Classes())
            {
                string tag = t == typeof(EntityAliveSDXV4) ? "V4 " : "SDX ";
                bool v4 = t == typeof(EntityAliveSDXV4);
                Add(Kind.Stage, tag + "Read", t, "Read", null, null, v4);
                Add(Kind.Stage, tag + "CopyPropertiesFromEntityClass", t, "CopyPropertiesFromEntityClass", null, null, v4);
                Add(Kind.Stage, tag + "PostInit", t, "PostInit", Type.EmptyTypes, null, v4);
                Add(Kind.Stage, tag + "PostInitBody", t, "PostInitBody", null, null, v4);
                Add(Kind.Stage, tag + "SetupStartingItems", t, "SetupStartingItems", null, null, v4);
                Add(Kind.Stage, tag + "SetupHarvestItems", t, "SetupHarvestItems", null, null, v4);
                Add(Kind.Stage, tag + "UpdateWeapon", t, "UpdateWeapon", null, null, v4);
                Add(Kind.Stage, tag + "FindWeapon", t, "FindWeapon", null, null, v4);
                Add(Kind.Stage, tag + "SetModelLayer", t, "SetModelLayer", null, null, v4);
                Add(Kind.Stage, tag + "OnAddedToWorld", t, "OnAddedToWorld", null, null, v4);
            }
            Add(Kind.Stage, "SCore UpdateHandItem", typeof(EntityUtilities), "UpdateHandItem", null);
            Add(Kind.Stage, "SCore HarvestManager.GetOrCreate", typeof(HarvestManager), "GetOrCreate", null);
            // other mods, found by type and method name only (absent mods are listed as missing)
            Add(Kind.Stage, "Vanity Vault TryLoadHair", ScTypes.Find("Sonja.VanityVault.CustomLoader"), "TryLoadHair", null, "Vanity Vault");
            Add(Kind.Stage, "L&L NpcMagazines.Arm", ScTypes.Find("REInvMags.NpcMagazines"), "Arm", null, "Locked and Loaded");
            Add(Kind.Stage, "VC NPCChatComponent.Initialize", ScTypes.Find("XNPCVoiceControl.NPCChatComponent"), "Initialize", null, "Voice Control");
            Add(Kind.Stage, "VC NPCFaceLipSync.Initialize", ScTypes.Find("XNPCVoiceControl.TTS.NPCFaceLipSync"), "Initialize", null, "Voice Control");
            Add(Kind.Stage, "VC ChatComponentManager.GetOrCreate", ScTypes.Find("XNPCVoiceControl.Core.ChatComponentManager"), "GetOrCreate", null, "Voice Control");
            // synchronous loads and clones (Unity's non-generic overloads: never a generic method, and Instantiate<T>(T) clones
            // natively without one of these, so it is not counted)
            Add(Kind.Stage, "AssetBundle.LoadAsset", ScTypes.Find("UnityEngine.AssetBundle"), "LoadAsset", new[] { typeof(string), typeof(Type) });
            Add(Kind.Stage, "Resources.Load", typeof(Resources), "Load", new[] { typeof(string), typeof(Type) });
            Add(Kind.Stage, "Object.Instantiate", typeof(UnityEngine.Object), "Instantiate", null);
            // SC's own patch bodies on every target above, each timed by itself
            AddScPatches();
        }

        /// <summary>
        /// Patches every method t itself declares named name (args null: every non-generic overload; else that one), as one stage
        /// (stage null: a bracket only); private methods too. modName: the target belongs to another mod - its absence is listed by
        /// that name. mustExist false: a method the class may well not declare (the legacy SDX class lacks some of V4's) is skipped
        /// without a line.
        /// </summary>
        private static void Add(Kind kind, string stage, Type t, string name, Type[] args, string modName = null, bool mustExist = true)
        {
            string label = stage ?? (t != null ? t.Name + "." + name : name);
            try
            {
                if (t == null) { missing.Add(label + " (" + (modName ?? "type") + " not loaded)"); return; }
                var list = new List<MethodInfo>();
                foreach (MethodInfo m in t.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                {
                    if (m.Name != name || m.IsAbstract || m.IsGenericMethodDefinition || m.ContainsGenericParameters) continue;
                    if (args != null && !SameArgs(m, args)) continue;
                    list.Add(m);
                }
                if (list.Count == 0)
                {
                    if (mustExist || modName != null) missing.Add(label + " (not declared)");
                    return;
                }
                for (int i = 0; i < list.Count; i++) PatchOne(kind, label, stage, list[i]);
            }
            catch (Exception e)
            {
                missing.Add(label + " (" + e.GetType().Name + ": " + e.Message + ")");
            }
        }

        private static bool SameArgs(MethodInfo m, Type[] args)
        {
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length != args.Length) return false;
            for (int i = 0; i < ps.Length; i++) if (ps[i].ParameterType != args[i]) return false;
            return true;
        }

        private static void PatchOne(Kind kind, string label, string stage, MethodBase m)
        {
            if (byMethod.ContainsKey(m)) return;
            Stage s = null;
            if (stage != null)
            {
                for (int i = 0; i < stages.Count; i++) if (stages[i].Name == stage) { s = stages[i]; break; }
                if (s == null) { s = new Stage { Name = stage }; stages.Add(s); }
            }
            string pre;
            switch (kind)
            {
                case Kind.Handle: pre = "HandlePre"; break;
                case Kind.Op: pre = "OpPre"; break;
                case Kind.Spawn: pre = "SpawnPre"; break;
                default: pre = "StagePre"; break;
            }
            string fin = kind == Kind.Stage ? "StageFin" : "BracketFin";
            try
            {
                if (s != null) byMethod[m] = s;
                else byMethod[m] = null;
                var hp = new HarmonyMethod(AccessTools.DeclaredMethod(typeof(ScSpawnProbe), pre)) { priority = Priority.First };
                var hf = new HarmonyMethod(AccessTools.DeclaredMethod(typeof(ScSpawnProbe), fin)) { priority = Priority.Last };
                harmony.Patch(m, prefix: hp, finalizer: hf);
                found.Add(label);
            }
            catch (Exception e)
            {
                byMethod.Remove(m);
                // HarmonyX adds the patch to the method's info before it builds the replacement and keeps it there if the build
                // throws: take it back, or the next patch of the method by anyone would build it again
                try { harmony.Unpatch(m, HarmonyPatchType.All, HarmonyId); } catch (Exception) { }
                missing.Add(label + " (patch failed: " + e.Message + ")");
            }
        }

        /// <summary>SC's own prefixes, postfixes and finalizers on every target patched above, each its own stage "SC Class.Method".</summary>
        private static void AddScPatches()
        {
            var targets = new List<MethodBase>(byMethod.Keys);
            for (int i = 0; i < targets.Count; i++)
            {
                try
                {
                    HarmonyLib.Patches info = HarmonyLib.Harmony.GetPatchInfo(targets[i]);
                    if (info == null) continue;
                    AddScPatchList(info.Prefixes);
                    AddScPatchList(info.Postfixes);
                    AddScPatchList(info.Finalizers);
                }
                catch (Exception e)
                {
                    missing.Add("SC patches on " + targets[i].Name + " (" + e.Message + ")");
                }
            }
        }

        private static void AddScPatchList(IEnumerable<HarmonyLib.Patch> list)
        {
            if (list == null) return;
            foreach (HarmonyLib.Patch p in list)
            {
                if (p == null || p.owner != SurvivorCommunityModApi.HarmonyId || p.PatchMethod == null) continue;
                MethodInfo m = p.PatchMethod;
                if (m.IsGenericMethodDefinition || m.ContainsGenericParameters) continue;
                string label = "SC " + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + "." + m.Name;
                PatchOne(Kind.Stage, label, label, m);
            }
        }

        // ------------------------------------------------------------------ the patches ----

        private static bool OnMain() { return Thread.CurrentThread.ManagedThreadId == mainThread; }

        public static void StagePre(MethodBase __originalMethod)
        {
            try
            {
                if (!active || !OnMain()) return;
                Stage s;
                if (!byMethod.TryGetValue(__originalMethod, out s) || s == null) return;
                if (s.Depth++ == 0) s.Start = Stopwatch.GetTimestamp();
            }
            catch (Exception) { }
        }

        public static void StageFin(MethodBase __originalMethod)
        {
            try
            {
                if (!active || !OnMain()) return;
                Stage s;
                if (!byMethod.TryGetValue(__originalMethod, out s) || s == null || s.Depth == 0) return;
                if (--s.Depth != 0) return;
                long dt = Stopwatch.GetTimestamp() - s.Start;
                if (current != null)
                {
                    s.RecTicks += dt;
                    s.RecCalls++;
                    if (!s.Touched) { s.Touched = true; touched.Add(s); }
                }
                else
                {
                    s.OutTicks += dt;
                    s.OutCalls++;
                }
            }
            catch (Exception) { }
        }

        // each bracket prefix pushes one entry on opened (true: it opened or joined a build) whatever happens, and BracketFin pops
        // it: both test the same two things first, so they always pair

        public static void HandlePre(EntityAsyncManager.EntityCreateHandle __instance, MethodBase __originalMethod)
        {
            if (!active || !OnMain()) return;
            bool open = false;
            int id = -1;
            EntityFactory.CreateEntityOperation op = null;
            try
            {
                // TryComplete runs every frame for a build still loading: only the call that builds opens a bracket
                open = __instance != null && !__instance.IsCompleted && __instance.op != null
                       && (__originalMethod.Name == "WaitForComplete" || __instance.op.IsLoadingComplete);
                if (open) { op = __instance.op; id = op.EntityId; }
            }
            catch (Exception) { open = false; }
            Open(open, id, op, null);
        }

        public static void OpPre(EntityFactory.CreateEntityOperation __instance, MethodBase __originalMethod)
        {
            if (!active || !OnMain()) return;
            StagePre(__originalMethod);
            int id = -1;
            try { if (__instance != null) id = __instance.EntityId; } catch (Exception) { }
            Open(__instance != null, id, __instance, null);
        }

        public static void SpawnPre(Entity _entity, MethodBase __originalMethod)
        {
            if (!active || !OnMain()) return;
            StagePre(__originalMethod);
            Open(_entity != null, _entity != null ? _entity.entityId : -1, null, _entity);
        }

        public static void BracketFin(MethodBase __originalMethod)
        {
            try
            {
                if (!active || !OnMain()) return;
                StageFin(__originalMethod);
                if (opened.Count == 0) return;
                bool was = opened[opened.Count - 1];
                opened.RemoveAt(opened.Count - 1);
                if (was && bracketDepth > 0 && --bracketDepth == 0) Close();
            }
            catch (Exception) { }
        }

        private static void Open(bool open, int id, EntityFactory.CreateEntityOperation op, Entity body)
        {
            opened.Add(open);
            if (!open) return;
            try { OpenRecord(id, op, body); }
            catch (Exception e) { ScLog.Once("spawnprobe-open", e); }
        }

        private static void OpenRecord(int id, EntityFactory.CreateEntityOperation op, Entity body)
        {
            if (bracketDepth++ == 0)
            {
                current = new Record { Id = id, Op = op, Body = body, Ticks = -Stopwatch.GetTimestamp(), Builds = 1 };
                for (int i = 0; i < touched.Count; i++) { touched[i].Touched = false; touched[i].RecTicks = 0; touched[i].RecCalls = 0; }
                touched.Clear();
                return;
            }
            if (current == null) return;
            if (current.Id < 0) current.Id = id;
            else if (id >= 0 && id != current.Id)
                current.Nested = (current.Nested == null ? "" : current.Nested + ",") + id.ToString(CultureInfo.InvariantCulture);
            if (current.Op == null && op != null) current.Op = op;
            if (current.Body == null && body != null) current.Body = body;
        }

        private static void Close()
        {
            Record r = current;
            current = null;
            if (r == null) return;
            r.Ticks += Stopwatch.GetTimestamp();
            r.Frame = Time.frameCount;
            for (int i = 0; i < touched.Count; i++)
            {
                Stage s = touched[i];
                r.Tallies.Add(new Tally { Stage = s, Ticks = s.RecTicks, Calls = s.RecCalls });
                s.BuildTicks += s.RecTicks;
                s.BuildCalls += s.RecCalls;
                s.Touched = false;
                s.RecTicks = 0;
                s.RecCalls = 0;
            }
            touched.Clear();
            if (r.Body == null && r.Op != null) r.Body = r.Op.entity;
            // the same entity built twice in one frame (the synchronous CreateEntity, then SpawnEntityInWorld): one record
            for (int i = 0; i < pending.Count; i++)
            {
                Record o = pending[i];
                if (o.Frame != r.Frame || o.Id != r.Id || r.Id < 0) continue;
                o.Ticks += r.Ticks;
                o.Builds += r.Builds;
                if (o.Body == null) o.Body = r.Body;
                if (r.Nested != null) o.Nested = o.Nested == null ? r.Nested : o.Nested + "," + r.Nested;
                for (int k = 0; k < r.Tallies.Count; k++)
                {
                    int at = -1;
                    for (int j = 0; j < o.Tallies.Count; j++) if (o.Tallies[j].Stage == r.Tallies[k].Stage) { at = j; break; }
                    if (at < 0) o.Tallies.Add(r.Tallies[k]);
                    else o.Tallies[at] = new Tally { Stage = o.Tallies[at].Stage, Ticks = o.Tallies[at].Ticks + r.Tallies[k].Ticks, Calls = o.Tallies[at].Calls + r.Tallies[k].Calls };
                }
                return;
            }
            pending.Add(r);
        }

        // ------------------------------------------------------------------ the next frame ----

        /// <summary>ModEvents.GameUpdate, every frame: the last frame's builds, with that frame's whole time, into the log and the sums.</summary>
        public static void Update()
        {
            if (!active || pending.Count == 0) return;
            try
            {
                int frame = Time.frameCount;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    Record r = pending[i];
                    if (r.Frame >= frame) continue;
                    pending.RemoveAt(i);
                    Finish(r, r.Frame == frame - 1 ? Time.unscaledDeltaTime * 1000.0 : -1.0);
                }
            }
            catch (Exception e)
            {
                ScLog.Once("spawnprobe-update", e);
            }
        }

        /// <summary>
        /// A world going down (ModEvents.WorldShuttingDown) or a game starting (GameStarting, in case a world closed without the
        /// first): a probe still on is switched off, so nothing stays patched through the menu or into the next world. Its counts
        /// stay for spawnprobe report.
        /// </summary>
        public static void WorldShuttingDown()
        {
            if (active || harmony != null) { Stop(" (the world closed)", null); return; }
            pending.Clear();
            current = null;
            bracketDepth = 0;
            opened.Clear();
        }

        /// <summary>GameStarting: as WorldShuttingDown, in case a world closed without it.</summary>
        public static void GameStarting() { WorldShuttingDown(); }

        private static void Finish(Record r, double frameMs)
        {
            double ms = Ms(r.Ticks);
            string cls = ClassOf(r);
            builds++;
            sumBuildMs += ms;
            ClassStat c;
            if (!byClass.TryGetValue(cls, out c)) { c = new ClassStat(); byClass[cls] = c; }
            c.Count++;
            c.TotalMs += ms;
            if (ms > c.MaxMs) c.MaxMs = ms;
            if (ms < LogMs) return;
            over++;
            c.Over++;
            r.Tallies.Sort((a, b) => b.Ticks.CompareTo(a.Ticks));
            var sb = new StringBuilder(256);
            sb.Append("spawn probe: ").Append(cls).Append(" \"").Append(NameOf(r)).Append("\" (").Append(r.Id).Append(") ")
              .Append(ms.ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms");
            if (r.Builds > 1) sb.Append(" in ").Append(r.Builds).Append(" brackets");
            sb.Append(", frame ").Append(frameMs >= 0 ? frameMs.ToString("0", CultureInfo.InvariantCulture) + " ms" : "?");
            if (r.Nested != null) sb.Append(", with nested build(s) of ").Append(r.Nested);
            sb.Append(':');
            int shown = 0;
            for (int i = 0; i < r.Tallies.Count; i++)
            {
                double t = Ms(r.Tallies[i].Ticks);
                if (t < 0.1 && shown >= 6) continue;
                sb.Append(shown == 0 ? " " : ", ").Append(r.Tallies[i].Stage.Name).Append(' ').Append(t.ToString("0.0", CultureInfo.InvariantCulture))
                  .Append(" x").Append(r.Tallies[i].Calls);
                shown++;
            }
            ScLog.Out(sb.ToString());
        }

        private static string ClassOf(Record r)
        {
            try
            {
                if (r.Body != null && EntityClass.list.ContainsKey(r.Body.entityClass)) return EntityClass.list[r.Body.entityClass].entityClassName;
                if (r.Op != null && r.Op.ec != null) return r.Op.ec.entityClassName;
            }
            catch (Exception) { }
            return "?";
        }

        private static string NameOf(Record r)
        {
            try
            {
                EntityAlive a = r.Body as EntityAlive;
                if (a == null) return r.Body != null ? r.Body.GetType().Name : "?";
                return ScNpc.IsFramework(a) ? ScCommunity.DisplayName(a) : a.EntityName;
            }
            catch (Exception) { return "?"; }
        }
    }
}
