// The watch at a tandem nav console: Torchship and Able Spacer as built, together. Both mods' hooks are fitted by the real
// Harmony to the game's own Interaction.Triggered and Interaction.Teleport, and Able Spacer's own hand-out of the watch
// (Duties.TryWatch, Queue and Track) runs for real. Stood in for: people, ships and consoles are bare objects, whose places
// are kept here in place of Unity's; the game's other tests of an action pass; nobody walks (they are put where they would
// arrive); dressing and books are only noted. Run by tools/torchship-tests.sh.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

internal static class WatchTests
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Tandem = "IsTsStationNavTandem", Using = "GUINavStationAllow", Left = "GUITsStationNavTandemLeft";
    private static int passed, failed;
    private static Assembly torch, able;
    private static Type duties;

    private static void Check(string what, bool ok, string why = null)
    {
        if (ok) passed++; else failed++;
        Console.WriteLine((ok ? "  pass  " : "  FAIL  ") + what + (ok || why == null ? "" : ": " + why));
    }

    // ---------------------------------------------------------------- the engine's part

    [DllImport("__Internal")] internal static extern void mono_add_internal_call(string name, IntPtr method);
    private delegate int IntFn();
    private delegate float FloatFn();
    private delegate void VecFn(IntPtr self, IntPtr v);
    private static readonly IntFn Zero = () => 0;
    private static float clock = 100f;
    private static readonly FloatFn Clock = () => clock;
    // Each bare object is given 64 bytes: its number at 0, its place at 16, its turn at 32.
    private static void Copy(IntPtr from, IntPtr to, int n) { float[] f = new float[n]; Marshal.Copy(from, f, 0, n); Marshal.Copy(f, 0, to, n); }
    private static readonly VecFn GetPos = (s, v) => Copy(s + 16, v, 3), SetPos = (s, v) => Copy(v, s + 16, 3), GetRot = (s, v) => Copy(s + 32, v, 4), SetRot = (s, v) => Copy(v, s + 32, 4);
    private static readonly VecFn ToEuler = (q, v) => { float[] f = new float[4]; Marshal.Copy(q, f, 0, 4); Marshal.Copy(new[] { 0f, 0f, 2f * (float)Math.Atan2(f[2], f[3]) }, 0, v, 3); };
    private static readonly VecFn FromEuler = (e, v) => { float[] f = new float[3]; Marshal.Copy(e, f, 0, 3); Marshal.Copy(new[] { 0f, 0f, (float)Math.Sin(f[2] / 2), (float)Math.Cos(f[2] / 2) }, 0, v, 4); };
    private static readonly FieldInfo Ptr = typeof(UnityEngine.Object).GetField("m_CachedPtr", Any);
    private static int ids;

    private static T Bare<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }
    internal static T Alive<T>()
    {
        T o = Bare<T>();
        IntPtr p = Marshal.AllocHGlobal(64);
        Marshal.Copy(new float[16], 0, p, 16);
        Marshal.Copy(new[] { 0f, 0f, 0f, 1f }, 0, p + 32, 4);
        Marshal.WriteInt32(p, ++ids);
        Ptr.SetValue(o, p);
        return o;
    }
    internal static void Set(object o, string field, object v)
    {
        FieldInfo f = null;
        for (Type t = o.GetType(); t != null && f == null; t = t.BaseType) f = t.GetField(field, Any | BindingFlags.DeclaredOnly);
        if (f == null) throw new Exception("no field " + field + " on " + o.GetType().Name);
        f.SetValue(o, v);
    }

    // ---------------------------------------------------------------- stand-ins

    private static readonly List<CondOwner> People = new List<CondOwner>(), Navs = new List<CondOwner>();
    private static readonly List<string> Said = new List<string>(), Ready = new List<string>();
    private static int screens;
    private static CondOwner playing;

    private static class Stubs
    {
        internal static bool Yes(ref bool __result) { __result = true; return false; }
        internal static bool Crowd(ref List<CondOwner> __result) { __result = new List<CondOwner>(People); return false; }
        internal static bool Consoles(ref List<CondOwner> __result) { __result = new List<CondOwner>(Navs); return false; }
        internal static bool Trigger(ref CondTrigger __result) { __result = null; return false; }
        internal static bool Get(string __0, ref Interaction __result) { __result = Act(__0); return false; }
        internal static bool Queue(CondOwner __instance, CondOwner __0, Interaction __1, ref bool __result) { __1.objUs = __instance; __1.objThem = __0; __instance.aQueue.Add(__1); __result = true; return false; }
        internal static bool Log(CondOwner __instance, string strMsg) { Said.Add(__instance.strName + ": " + strMsg); return false; }
        internal static bool Cancel(CondOwner __instance) { __instance.aQueue[0].bCancel = true; return false; }
        internal static bool NoFinder(ref Pathfinder __result) { __result = null; return false; }
        internal static bool Screen() { screens++; return false; }
        internal static bool Playing(ref CondOwner __result) { __result = playing; return false; }
        internal static bool CancelAll(CondOwner __instance) { foreach (Interaction i in __instance.aQueue) i.bCancel = true; return false; }
        internal static bool Skip() { return false; }
        internal static bool Dress(CondOwner __0, ref bool __result) { Ready.Add(__0.strName); __result = false; return false; }
        internal static bool No(ref bool __result) { __result = false; return false; }
        internal static bool Name(CondOwner __instance, ref string __result) { __result = __instance.strName; return false; }
    }
    private static void Stub(Harmony h, MethodBase m, string name)
    {
        if (m == null) throw new Exception("no such routine for " + name);
        h.Patch(m, new HarmonyMethod(typeof(Stubs).GetMethod(name, Any)) { priority = Priority.Last });
    }

    private static Interaction Act(string name, CondOwner who = null, CondOwner nav = null)
    {
        Interaction ia = Bare<Interaction>();
        ia.strName = name; ia.objUs = who; ia.objThem = nav; ia.strActionGroup = "Use";
        if (name == "BWStandWatch" || name == "ACTNavStationCheck") { ia.strTargetPoint = "use"; ia.strTeleport = "sit"; ia.strAnim = "Sitting"; }
        if (name == "GUINAVSitCancel" || name == "DoneUsing") ia.strTeleport = "use";
        if (name == Left + "Sit") ia.strTeleport = "sit";
        return ia;
    }

    private static Ship ship;
    private static CondOwner Thing(string name, params string[] conds)
    {
        CondOwner c = Alive<CondOwner>();
        c.strName = name; Set(c, "_strID", name); Set(c, "_objShip", ship);
        c.mapConds = new Dictionary<string, Condition>();
        foreach (string n in conds) { Condition k = Bare<Condition>(); k.strName = n; k.fCount = 1.0; c.mapConds[n] = k; }
        c.tf = Alive<Transform>();
        c.aQueue = new List<Interaction>();
        c.mapPoints = new Dictionary<string, Vector2>();
        return c;
    }
    private static CondOwner Console_(string name, bool two, float x, int quarter)
    {
        CondOwner n = two ? Thing(name, "IsNavStation", "IsInstalled", Tandem) : Thing(name, "IsNavStation", "IsInstalled");
        float dx = two ? -16f : 0f;
        n.mapPoints["use"] = new Vector2(dx, -32f); n.mapPoints["sit"] = new Vector2(dx, -10f);
        if (two) { n.mapPoints["use2"] = new Vector2(16f, -32f); n.mapPoints["sit2"] = new Vector2(16f, -10f); }
        n.tf.position = new Vector3(x, 3f, 0f);
        n.tf.rotation = new Quaternion(0f, 0f, (float)Math.Sin(quarter * Math.PI / 4), (float)Math.Cos(quarter * Math.PI / 4));
        Navs.Add(n);
        return n;
    }

    private const float Height = -0.1f;      // to see that it is kept
    private static CondOwner keeper, pilot, gunner;
    private static CondOwner nav;

    private static void Put(CondOwner who, CondOwner at, string point) { Vector2 p = at.GetPos(point); who.tf.position = new Vector3(p.x, p.y, Height); }
    private static bool At(CondOwner who, CondOwner at, string point) { return Vector2.Distance(who.tf.position, at.GetPos(point)) < 1e-3f; }
    private static bool Faces(CondOwner who, CondOwner at) { return Math.Abs(Quaternion.Dot(who.tf.rotation, at.tf.rotation)) > 0.9999f; }
    private static Interaction Uses(CondOwner who, CondOwner at, string seat) { Put(who, at, seat); Interaction ia = Act(Using, who, at); ia.bRaisedUI = true; ia.fDuration = 88.5; who.aQueue.Clear(); who.aQueue.Add(ia); return ia; }

    private static object Field(string name) { return duties.GetField(name, Any).GetValue(null); }
    private static bool Offer(CondOwner who) { return (bool)duties.GetMethod("TryWatch", Any).Invoke(null, new object[] { who }); }

    /// <summary>A ship with one tandem console, three people elsewhere aboard, and nothing remembered.</summary>
    private static void Fresh(int quarter)
    {
        People.Clear(); Navs.Clear(); Said.Clear(); Ready.Clear(); screens = 0;
        foreach (string f in new[] { "Handed", "Backs", "Avoid", "Posts", "Watchers", "Given", "Rose", "Said" }) ((IDictionary)Field(f)).Clear();
        ((HashSet<CondOwner>)Field("Sat")).Clear();
        keeper = Thing("Keeper", "IsHuman"); pilot = Thing("Pilot", "IsHuman"); gunner = Thing("Gunner", "IsHuman");
        int i = 0;
        foreach (CondOwner p in new[] { keeper, pilot, gunner }) { p.tf.position = new Vector3(-20f + 2 * i++, -20f, Height); People.Add(p); }
        nav = Console_("Tandem", true, 5f, quarter);
    }
    private static Interaction Now(CondOwner who) { return who.aQueue.Count == 0 ? null : who.aQueue[0]; }
    private static bool OnTheirWay(CondOwner to) { Interaction w = Now(keeper); return w != null && w.strName == "BWStandWatch" && w.objThem == to; }
    /// <summary>The game's own step that places them, with every hook on it.</summary>
    private static void SitDown() { if (!At(keeper, nav, "sit")) Put(keeper, nav, "use"); Now(keeper).Teleport(null); }
    private static bool Unremembered() { return ((IDictionary)Field("Backs")).Count == 0 && ((IDictionary)Field("Avoid")).Count == 0; }

    /// <summary>The few calls into the engine that these tests need, answered here.</summary>
    internal static void Engine()
    {
        var calls = new Dictionary<string, Delegate>
        {
            { "Object::GetOffsetOfInstanceIDInCPlusPlusObject", Zero }, { "Time::get_unscaledTime", Clock }, { "Time::get_frameCount", Zero },
            { "Transform::get_position_Injected", GetPos }, { "Transform::set_position_Injected", SetPos }, { "Transform::get_rotation_Injected", GetRot }, { "Transform::set_rotation_Injected", SetRot },
            { "Quaternion::Internal_ToEulerRad_Injected", ToEuler }, { "Quaternion::Internal_FromEulerRad_Injected", FromEuler },
        };
        foreach (var c in calls) mono_add_internal_call("UnityEngine." + c.Key, Marshal.GetFunctionPointerForDelegate(c.Value));
    }

    /// <summary>A folder for BepInEx to call its own, which its list of mods asks for.</summary>
    internal static string Home(string name)
    {
        string home = System.IO.Path.Combine(System.IO.Path.GetTempPath(), name);
        System.IO.Directory.CreateDirectory(home);
        foreach (string f in new[] { "BepInExConfigPath", "BepInExRootPath" }) AccessTools.Property(typeof(BepInEx.Paths), f).GetSetMethod(true).Invoke(null, new object[] { f == "BepInExRootPath" ? home : System.IO.Path.Combine(home, "BepInEx.cfg") });
        return home;
    }

    private static int Main(string[] args)
    {
        torch = Assembly.LoadFrom(args[0]); able = Assembly.LoadFrom(args[1]);
        duties = able.GetType("AbleSpacer.Duties", true);
        Console.WriteLine("The watch at a tandem console: Torchship and Able Spacer " + able.GetType("AbleSpacer.Plugin").GetField("Version", Any).GetRawConstantValue() + " together");
        Engine();
        string home = Home("ts-watch-tests");
        var file = new BepInEx.Configuration.ConfigFile(System.IO.Path.Combine(home, "ablespacer.cfg"), false) { SaveOnConfigSet = false };
        Type plugin = able.GetType("AbleSpacer.Plugin", true);
        foreach (string s in new[] { "Enabled", "Watch", "WatchSeated" }) plugin.GetField(s, Any).SetValue(null, file.Bind("Test", s, true));
        List<string> notes = new List<string>();
        foreach (Assembly a in new[] { torch, able })
        {
            ManualLogSource log = new ManualLogSource(a.GetName().Name);
            log.LogEvent += (o, e) => { if (e.Level == LogLevel.Error) Check("nothing goes wrong inside a hook", false, Convert.ToString(e.Data)); else notes.Add(Convert.ToString(e.Data)); };
            a.GetType(a.GetName().Name + ".Plugin", true).GetField("Log", Any).SetValue(null, log);
        }
        ship = Bare<Ship>(); Set(ship, "strRegID", "O-MINE");

        Harmony mods = new Harmony("test.mods"), stubs = new Harmony("test.stubs");
        Type seatWatch = torch.GetType("Torchship.SeatWatch", true);
        Check("without Able Spacer the hook on its watch is left out", !(bool)seatWatch.GetMethod("Prepare", Any).Invoke(null, null));
        BepInEx.Bootstrap.Chainloader.PluginInfos["com.badmojo.ostranauts.ablespacer"] = Bare<BepInEx.PluginInfo>();
        foreach (string t in new[] { "Torchship.SeatStand", "Torchship.SeatTaken", "Torchship.SeatAgain", "Torchship.SeatWatch", "AbleSpacer.WatchSettles" })
        {
            string why = null;
            int n = 0;
            try { n = mods.CreateClassProcessor((t[0] == 'T' ? torch : able).GetType(t, true)).Patch().Count; } catch (Exception e) { why = (e.InnerException ?? e).Message; }
            Check("Harmony fits " + t + " to its routine", why == null && n == 1, why);
        }
        Stub(stubs, AccessTools.Method(typeof(Interaction), "TriggeredInternal"), "Yes");
        Stub(stubs, AccessTools.Method(typeof(Ship), "GetPeople", new[] { typeof(bool) }), "Crowd");
        Stub(stubs, AccessTools.Method(typeof(Ship), "GetCOs", new[] { typeof(CondTrigger), typeof(bool), typeof(bool), typeof(bool) }), "Consoles");
        Stub(stubs, typeof(DataHandler).GetMethods(Any).Single(m => m.Name == "GetCondTrigger" && m.GetParameters().Length == 1), "Trigger");
        Stub(stubs, AccessTools.Method(typeof(DataHandler), "GetInteraction"), "Get");
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "QueueInteraction"), "Queue");
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "LogMessage"), "Log");
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "AICancelCurrent"), "Cancel");
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "RefreshAnim"), "Skip");
        Stub(stubs, AccessTools.PropertyGetter(typeof(CondOwner), "Pathfinder"), "NoFinder");
        Stub(stubs, AccessTools.PropertyGetter(typeof(CondOwner), "FriendlyName"), "Name");
        Stub(stubs, AccessTools.Method(typeof(CrewSim), "RaiseUI"), "Screen");
        Stub(stubs, AccessTools.Method(typeof(CrewSim), "LowerUI"), "Screen");
        Stub(stubs, AccessTools.Method(typeof(CrewSim), "GetSelectedCrew"), "Playing");
        Stub(stubs, AccessTools.Method(typeof(CondOwner), "AICancelAll"), "CancelAll");
        Stub(stubs, AccessTools.Method(typeof(Debug), "Log", new[] { typeof(object) }), "Skip");
        Stub(stubs, AccessTools.Method(able.GetType("AbleSpacer.Routine", true), "Stands"), "Yes");
        Stub(stubs, AccessTools.Method(able.GetType("AbleSpacer.Uniform", true), "BurnDress"), "No");
        Stub(stubs, AccessTools.Method(able.GetType("AbleSpacer.Uniform", true), "DressFor"), "Dress");
        Stub(stubs, AccessTools.Method(able.GetType("AbleSpacer.Reading", true), "FetchFirst"), "No");

        for (int q = 0; q < 4; q++)
        {
            string with = "turned " + q * 90 + ": ";
            Fresh(q);
            Check(with + "both seats free: the watch is taken here", Offer(keeper) && OnTheirWay(nav));
            SitDown();
            Check(with + "and kept in the left seat, facing the desk", At(keeper, nav, "sit") && Faces(keeper, nav) && Said.Count == 0);

            Fresh(q);
            Interaction flying = Uses(pilot, nav, "sit");
            Check(with + "left in use, right free: the watch is taken, and nobody moves while the watchkeeper is on the way", Offer(keeper) && OnTheirWay(nav) && At(pilot, nav, "sit"));
            SitDown();
            Check(with + "as they sit down, the one using the console moves over to the right seat, facing the desk", At(keeper, nav, "sit") && At(pilot, nav, "sit2") && Faces(pilot, nav) && pilot.tf.position.z == Height);
            Check(with + "and goes on using it: the same action, not cancelled or begun again, and the screen not touched", Now(pilot) == flying && pilot.aQueue.Count == 1 && flying.strName == Using && !flying.bCancel && flying.bRaisedUI && flying.fDuration == 88.5 && screens == 0);
            Check(with + "the crew log says so once", Said.Count == 1 && Said[0].StartsWith("Pilot: ") && Said[0].Contains("right seat"), string.Join("|", Said.ToArray()));
            Now(keeper).bLogged = true; Now(keeper).Teleport(null);
            Check(with + "the rest of the stint moves nobody", At(keeper, nav, "sit") && At(pilot, nav, "sit2") && Said.Count == 1);
            pilot.aQueue.Clear();
            Act("GUINAVSitCancel", pilot, nav).Teleport(null, true);
            Check(with + "leaving, they stand up behind the right seat", At(pilot, nav, "use2") && At(keeper, nav, "sit"));
            keeper.aQueue.Clear();
            Check(with + "and the watchkeeper is given the next stint where they sit", Offer(keeper) && OnTheirWay(nav));
        }

        string right = Left.Replace("Left", "Right");
        Func<CondOwner, string, CondOwner, bool> order = (who, what, at) =>
        {
            who.bAlive = true; who.mapConds["IsPlayer"] = who.mapConds["IsHuman"];     // or the game has them refuse, now and then
            return who.AIIssueOrder(at, Act(what, who, at), true, null);
        };
        for (int q = 0; q < 4; q++)
            foreach (bool isLeft in new[] { true, false })
            {
                string own = isLeft ? Left : right, across = isLeft ? right : Left, sit = isLeft ? "sit" : "sit2";
                string with = "turned " + q * 90 + ", in the " + (isLeft ? "left" : "right") + " seat: ";
                Fresh(q);
                Interaction using_ = Uses(pilot, nav, sit);
                playing = pilot;
                Check(with + "choosing it again leaves them sitting there, goes on with the same action, and brings the screen back", order(pilot, own, nav) && Now(pilot) == using_ && pilot.aQueue.Count == 1 && !using_.bCancel && using_.fDuration == 88.5 && At(pilot, nav, sit) && screens == 1, "screens " + screens);
                playing = gunner; screens = 0;
                Check(with + "... and opens no screen when they are not the one being played", order(pilot, own, nav) && !using_.bCancel && screens == 0);
                playing = pilot;
                Check(with + "choosing the other gets them up, as before", order(pilot, across, nav) && using_.bCancel && pilot.aQueue.Count == 2 && pilot.aQueue[1].strName == across && screens == 0);
                screens = 0;
                Check(with + "once they are getting up, their own seat is an order like any other", order(pilot, own, nav) && pilot.aQueue.Count == 3 && screens == 0);
            }
        Fresh(0);
        playing = pilot;
        CondOwner twin = Console_("Twin", true, 40f, 0);
        Interaction here = Uses(pilot, nav, "sit");
        here.strRaiseUIThem = "Panel A";
        Check("the same seat of another tandem console is an order like any other", order(pilot, Left, twin) && here.bCancel && pilot.aQueue.Count == 2 && screens == 0);
        Fresh(0);
        Put(pilot, nav, "sit"); pilot.aQueue.Add(Act("BWStandWatch", pilot, nav));
        Check("and so is the seat they stand watch in: the watch ends and they use the console", order(pilot, Left, nav) && pilot.aQueue[0].bCancel && pilot.aQueue.Count == 2 && screens == 0);
        Fresh(0);
        Put(pilot, nav, "use");
        Check("and the seat they only stand behind", order(pilot, Left, nav) && Now(pilot).strName == Left && screens == 0);
        Fresh(0); Navs.Clear(); CondOwner stock = Console_("Stock", false, 40f, 0);
        here = Uses(pilot, stock, "sit");
        Check("a stock console is left to the game", order(pilot, "GUINavStation", stock) && here.bCancel && pilot.aQueue.Count == 2 && screens == 0);
        playing = null;

        foreach (string how in new[] { "both seats in use", "someone unconscious in the left", "someone in the left seat doing something else there", "someone in the left seat using another console" })
        {
            Fresh(0);
            Uses(pilot, nav, "sit");
            if (how.StartsWith("both")) Uses(gunner, nav, "sit2");
            else if (how.Contains("unconscious")) pilot.aQueue.Clear();
            else if (how.EndsWith("there")) { pilot.aQueue.Clear(); pilot.aQueue.Add(Act("ACTStudySkillX", pilot, nav)); }
            else Now(pilot).objThem = Thing("Other");
            notes.Clear();
            bool any = false;
            for (int i = 0; i < 50; i++) { clock += 1f; any |= Offer(keeper); }
            Check(how + ": no watch, asked fifty times over", !any && keeper.aQueue.Count == 0);
            Check("... nobody is moved, neither log has a line, and nobody dresses for it", At(pilot, nav, "sit") && (!how.StartsWith("both") || At(gunner, nav, "sit2")) && Said.Count == 0 && notes.Count == 0 && Ready.Count == 0, string.Join("|", Said.Concat(notes).Concat(Ready).ToArray()));
            Check("... and Able Spacer neither holds them back nor avoids the console", Unremembered());
            CondOwner second = Console_("Stock", false, 40f, 0);
            Check("... with another console aboard, the watch is kept there", Offer(keeper) && OnTheirWay(second));
            keeper.aQueue.Clear(); Navs.Remove(second); ((IDictionary)Field("Posts")).Clear();
            pilot.tf.position = new Vector3(-9f, -9f, Height); pilot.aQueue.Clear();
            Check("... and once the left seat is free it is taken here again, at once", Offer(keeper) && OnTheirWay(nav));
        }

        foreach (bool early in new[] { false, true })
        {
            Fresh(0);
            Uses(pilot, nav, "sit");
            Offer(keeper);
            Interaction watch = Now(keeper);
            Uses(gunner, nav, "sit2");
            Put(keeper, nav, early ? "sit" : "use");
            Console.WriteLine(early ? "  Both fill up on the way, and Able Spacer has put them in the chair before the game does" : "  Both fill up on the way");
            SitDown();
            Check("the watchkeeper stands behind the seat, nobody is moved, and the watch is called off", At(keeper, nav, "use") && At(pilot, nav, "sit") && At(gunner, nav, "sit2") && watch.bCancel);
            Check("said once, and not that they keep the watch", Said.Count == 1 && Said[0] == "Keeper: Both seats are taken." && watch.bLogged, string.Join("|", Said.ToArray()));
            watch.Teleport(null);
            Check("another step before it is cleared away does not sit them down", At(keeper, nav, "use") && Said.Count == 1);
            keeper.aQueue.Clear();
            MethodInfo track = duties.GetMethod("Track", Any);
            for (int i = 0; i < 4; i++) { clock += 2f; track.Invoke(null, null); }
            Check("Able Spacer does not count it as a failure, so nothing keeps them from the next one", Unremembered() && ((IDictionary)Field("Handed")).Count == 0);
            Check("which they are not offered while both are taken", !Offer(keeper));
            gunner.aQueue.Clear(); gunner.tf.position = new Vector3(-9f, -9f, Height);
            Check("and are as soon as one is free", Offer(keeper) && OnTheirWay(nav));
        }

        Fresh(0);
        Uses(pilot, nav, "sit"); Offer(keeper); Uses(gunner, nav, "sit2");
        Interaction going = Now(keeper);
        going.bVerboseTrigger = true;
        Check("the game's own test on the way there refuses it too, with the reason", !going.Triggered(keeper, nav) && going.FailReasons(false, false, false).Contains("Both seats are taken."));

        Fresh(0);
        Interaction sitting = Act(Left + "Sit", pilot, nav);
        Put(pilot, nav, "sit"); pilot.aQueue.Add(sitting); Offer(keeper); SitDown();
        sitting.Teleport(null);
        Check("someone still sitting down to use the left seat moves over too, and finishes in the right", At(pilot, nav, "sit2") && At(keeper, nav, "sit"));

        Fresh(0);
        Interaction check = Act("ACTNavStationCheck", keeper, nav);
        Uses(pilot, nav, "sit"); keeper.aQueue.Add(check); SitDown();
        Check("the game's own check follows the same rule: the user moves over", At(keeper, nav, "sit") && At(pilot, nav, "sit2"));
        Fresh(0);
        check = Act("ACTNavStationCheck", keeper, nav);
        Uses(pilot, nav, "sit"); Uses(gunner, nav, "sit2");
        Check("and with both taken it is refused", !check.Triggered(keeper, nav));
        Task2 job = Bare<Task2>(), other = Bare<Task2>();
        job.strInteraction = "ACTNavStationCheck"; other.strInteraction = "ACTOther"; job.strTargetCOID = other.strTargetCOID = nav.strID;
        DataHandler.mapCOs = new Dictionary<string, CondOwner> { { nav.strID, nav } };
        Func<string> list = () => { var l = new List<Task2> { job, other }; torch.GetType("Torchship.SeatCheck", true).GetMethod("Postfix", Any).Invoke(null, new object[] { keeper, l }); return string.Join(",", l.Select(t => t.strInteraction).ToArray()); };
        Check("its job is not offered meanwhile, and other jobs are", list() == "ACTOther", list());
        gunner.aQueue.Clear(); gunner.tf.position = new Vector3(-9f, -9f, Height);
        Check("and is again when there is a seat", list() == "ACTNavStationCheck,ACTOther", list());

        Fresh(0);
        Navs.Clear();
        nav = Console_("Stock", false, 5f, 0);
        Uses(pilot, nav, "sit");
        Check("at a stock console all of it is as it was: the watch is taken over someone's head, and nobody moves", Offer(keeper) && OnTheirWay(nav));
        SitDown();
        Check("... and sits where they sit", At(keeper, nav, "sit") && At(pilot, nav, "sit") && Said.Count == 0);

        Console.WriteLine(failed == 0 ? "All " + passed + " watch checks passed." : failed + " of " + (passed + failed) + " watch checks FAILED.");
        return failed == 0 ? 0 : 1;
    }
}
