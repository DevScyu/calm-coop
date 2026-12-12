using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SRMultiplayer
{
    /// <summary>
    /// Test automation for running two game instances on one PC. Only active when launched with
    /// these command-line options (normal players never see it):
    ///   -srmp-user NAME           use this username for this run (not saved)
    ///   -srmp-uuid GUID           use this player UUID for this run (not saved), to test several guests
    ///   -srmp-host PORT|auto      at the main menu, load -srmp-save (or Continue), then host on PORT
    ///                             (auto: the first free port from 16500, as the Host button does)
    ///   -srmp-save GAMENAME       which save to load when hosting
    ///   -srmp-join IP[:PORT]      at the main menu, join this server (without a port, find it on 16500-16509)
    ///   -srmp-cmdfile PATH        poll PATH for test commands (one per line; the file is consumed)
    /// Results are written to the log with the prefix [AUTOTEST].
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        private string m_HostPort, m_Save, m_Join, m_CmdFile;
        private bool m_Acted;
        private float m_MenuSince = -1, m_GameSince = -1, m_NextPoll;

        public static bool Active { get; private set; }

        /// <summary>
        /// Test builds only (compiled with DEBUG): simulate a real internet link with -srmp-lag MS
        /// (one-way, plus up to half again at random) and -srmp-loss FRACTION.
        /// </summary>
        static string DroneDiag(Drone d)
        {
            var rb = d.movement.rigidbody;
            var rm = d.GetComponent<MonomiPark.SlimeRancher.Regions.RegionMember>();
            Patches.DroneSubbehaviourPlexer_RegistryFixedUpdate.Ticks.TryGetValue(d.plexer.GetInstanceID(), out var ticks);
            return $"plexerOn={d.plexer.enabled} active={d.gameObject.activeInHierarchy} kin={rb.isKinematic} sleep={rb.IsSleeping()} vel={rb.velocity.magnitude:0.0} hib={(rm == null ? "?" : rm.hibernating.ToString())} noclip={d.noClip.enabled} ticks={ticks}";
        }

        public static void ApplyLag(Lidgren.Network.NetPeerConfiguration config)
        {
#if DEBUG
            var args = Environment.GetCommandLineArgs();
            var lag = Arg(args, "-srmp-lag");
            var loss = Arg(args, "-srmp-loss");
            if (lag != null)
            {
                config.SimulatedMinimumLatency = float.Parse(lag) / 1000f;
                config.SimulatedRandomLatency = float.Parse(lag) / 2000f;
            }
            if (loss != null) config.SimulatedLoss = float.Parse(loss, System.Globalization.CultureInfo.InvariantCulture);
            if (lag != null || loss != null) SRMP.Log($"Simulating lag {lag}ms loss {loss}", "AUTOTEST");
#endif
        }

        private static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private void Awake()
        {
            var args = Environment.GetCommandLineArgs();
#if DEBUG
            var protocol = Arg(args, "-srmp-protocol");
            if (protocol != null) Globals.ProtocolNumber = int.Parse(protocol);
#endif
            m_HostPort = Arg(args, "-srmp-host");
            m_Save = Arg(args, "-srmp-save");
            m_Join = Arg(args, "-srmp-join");
            m_CmdFile = Arg(args, "-srmp-cmdfile");
            var user = Arg(args, "-srmp-user");
            Active = m_HostPort != null || m_Join != null || m_CmdFile != null || user != null;
            if (user != null) Globals.Username = user;
            var uuid = Arg(args, "-srmp-uuid");
            if (uuid != null) Globals.UserData.UUID = new Guid(uuid);
            if (!Active) { enabled = false; return; }
            SceneManager.activeSceneChanged += (from, to) =>
            {
                Out($"scene {from.buildIndex} -> {to.buildIndex} ({to.name})");
                m_MenuSince = to.buildIndex == 2 ? Time.realtimeSinceStartup : -1;
                m_GameSince = to.buildIndex == 3 ? Time.realtimeSinceStartup : -1;
            };
            var cur = SceneManager.GetActiveScene();
            if (cur.buildIndex == 2) m_MenuSince = Time.realtimeSinceStartup;
            Out($"current scene {cur.buildIndex} ({cur.name})");
            Out($"active host={m_HostPort} save={m_Save} join={m_Join} cmdfile={m_CmdFile} user={user}");
        }

        internal static void Out(string msg) => SRMP.Log(msg, "AUTOTEST");

#if DEBUG
        private float m_SpinYaw, m_SpinAim, m_WalkSpeed, m_Yaw, m_AimPhase;

        private void LateUpdate()
        {
            if (m_SpinYaw != 0 || m_SpinAim != 0 || m_WalkSpeed != 0)
            {
                var player = SRSingleton<SceneContext>.Instance.Player;
                m_Yaw = Mathf.Repeat(m_Yaw + m_SpinYaw * Time.deltaTime, 360f);
                m_AimPhase += m_SpinAim * Time.deltaTime * Mathf.Deg2Rad;
                // the camera owns yaw and pitch, so set them there: aim swings 45 degrees either side of level, crossing 0 and 360 in the vacpack's own angle
                player.GetComponent<vp_FPPlayerEventHandler>().Rotation.Set(new Vector2(45f * Mathf.Sin(m_AimPhase), m_Yaw));
                player.transform.position += Quaternion.Euler(0, m_Yaw, 0) * Vector3.forward * m_WalkSpeed * Time.deltaTime;
            }
            Debugging.ActorProbe.Tick();
        }
#endif

        private void Update()
        {
            float now = Time.realtimeSinceStartup;

            // Main menu: start the scripted host or join after the menu has settled.
            if (!m_Acted && m_MenuSince > 0 && now - m_MenuSince > 4f)
            {
                m_Acted = m_HostPort != null || m_Join != null;
                try
                {
                    if (m_HostPort != null) LoadForHost();
                    else if (m_Join != null)
                    {
                        Out("joining " + m_Join);
                        SRSingleton<NetworkClient>.Instance.Join(m_Join);
                    }
                }
                catch (Exception e) { Out("menu action failed: " + e); }
            }

            // In game as host: start the server once the world has loaded.
            if (m_HostPort != null && m_GameSince > 0 && now - m_GameSince > 3f && !Globals.IsServer && !Globals.IsClient)
            {
                m_GameSince = -1;
                int.TryParse(m_HostPort, out int port);
                bool started = NetworkServer.Instance.StartServer(port);
                Out(started ? "hosting on " + NetworkServer.Instance.Port : "hosting failed: no free port");
            }

            if (m_CmdFile != null && now >= m_NextPoll)
            {
                m_NextPoll = now + 0.5f;
                PollCommands();
            }
        }

        /// <summary>
        /// Puts the game's input module in controller mode, as a d-pad press does. If nothing was selected,
        /// selects what the module would (InitSelected.Current) and reports it instead of acting, like a first press.
        /// </summary>
        private static bool PadMode()
        {
            if (EventSystem.current.currentInputModule is SRStandaloneInputModule module) module.lastNavigatedViaButtons = true;
            if (EventSystem.current.currentSelectedGameObject != null) return true;
            EventSystem.current.SetSelectedGameObject(InitSelected.Current?.gameObject);
            Out("selected " + Path(EventSystem.current.currentSelectedGameObject?.transform));
            return false;
        }

        private static string Path(Transform t) => t == null ? "none" : t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        private static string Label(Component c)
        {
            var tmp = c.GetComponentInChildren<TMPro.TMP_Text>();
            if (tmp != null) return tmp.text;
            return c.GetComponentInChildren<Text>()?.text ?? c.name;
        }

        private static void Dump(Transform t, int level, int max)
        {
            var comps = t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name);
            var tmp = t.GetComponent<TMPro.TMP_Text>();
            Out($"tree {new string(' ', level * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{string.Join(",", comps)}]{(tmp != null ? " \"" + tmp.text + "\"" : "")}");
            if (level < max) foreach (Transform c in t) Dump(c, level + 1, max);
        }

        private void LoadForHost()
        {
            var dir = SRSingleton<GameContext>.Instance.AutoSaveDirector;
            GameData.Summary pick = null;
            if (m_Save != null && dir.AvailableGamesByGameName().TryGetValue(m_Save, out var list))
                pick = list.FirstOrDefault();
            if (pick == null) pick = dir.GetSaveToContinue();
            if (pick == null) { Out("no save to load"); return; }
            Out($"loading save {pick.name}/{pick.saveName}");
            dir.BeginLoad(pick.name, pick.saveName, () => Out("load failed"));
        }

        private void PollCommands()
        {
            try
            {
                if (!File.Exists(m_CmdFile)) return;
                var lines = File.ReadAllLines(m_CmdFile);
                File.Delete(m_CmdFile);
                foreach (var line in lines.Where(l => !string.IsNullOrWhiteSpace(l)))
                {
                    Out("> " + line);
                    try { Run(line.Trim().Split(' ')); }
                    catch (Exception e) { Out("command failed: " + e); }
                }
            }
            catch (IOException) { /* file still being written; retry next poll */ }
        }

        private static Vector3 V(string[] a, int i) =>
            new Vector3(float.Parse(a[i]), float.Parse(a[i + 1]), float.Parse(a[i + 2]));

        private static Identifiable.Id Id(string s) => (Identifiable.Id)Enum.Parse(typeof(Identifiable.Id), s.ToUpper());

        private static void SetEmotion(NetworkActor slime, SlimeEmotions.Emotion emotion, bool high)
        {
            var emotions = slime.GetComponent<SlimeEmotions>();
            emotions.Adjust(emotion, (high ? 0.95f : 0f) - emotions.GetCurr(emotion));
        }

        private void Run(string[] a)
        {
            var scene = SRSingleton<SceneContext>.Instance;
            switch (a[0].ToLower())
            {
                case "pos":
                    {
                        var p = scene.Player.transform.position;
                        Out($"pos {p.x:0.0} {p.y:0.0} {p.z:0.0} region={scene.GameModel.player.currRegionSetId} localId={Globals.LocalID} server={Globals.IsServer} client={Globals.IsClient}");
                        break;
                    }
                case "tp": // tp x y z
                    scene.Player.transform.position = V(a, 1);
                    break;
                case "look": // look yaw
                    scene.Player.transform.rotation = Quaternion.Euler(0, float.Parse(a[1]), 0);
                    break;
                case "spawn": // spawn ID count [x y z]  (default: 4m in front of the player, 3m up)
                    {
                        var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Id(a[1]));
                        int n = int.Parse(a[2]);
                        var t = scene.Player.transform;
                        var at = a.Length >= 6 ? V(a, 3) : t.position + t.forward * 4f + Vector3.up * 3f;
                        for (int i = 0; i < n; i++)
                            SRBehaviour.InstantiateActor(prefab, scene.GameModel.player.currRegionSetId,
                                at + new Vector3((i % 3) * 0.6f, i * 0.4f, (i / 3) * 0.6f), Quaternion.identity, false);
                        Out($"spawned {n} {a[1]} at {at}");
                        break;
                    }
                case "feed": // feed SLIME_ID FOOD_ID n  -> drop food right on top of the nearest slime of that type
                    {
                        var slimeId = Id(a[1]);
                        var p = scene.Player.transform.position;
                        var slime = UnityEngine.Object.FindObjectsOfType<Identifiable>()
                            .Where(x => x.id == slimeId)
                            .OrderBy(x => (x.transform.position - p).sqrMagnitude).FirstOrDefault();
                        if (slime == null) { Out("feed: no " + slimeId + " found"); break; }
                        var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetPrefab(Id(a[2]));
                        int n = int.Parse(a[3]);
                        for (int i = 0; i < n; i++)
                            SRBehaviour.InstantiateActor(prefab, scene.GameModel.player.currRegionSetId,
                                slime.transform.position + Vector3.up * (1.2f + i * 0.8f), Quaternion.identity, false);
                        Out($"fed {n} {a[2]} to {slimeId} {Debugging.EatTrace.Who(slime.gameObject)} at {slime.transform.position}");
                        break;
                    }
                case "upgrade": // upgrade NAME [silent]  -> buy a personal upgrade; "silent" simulates a lost packet
                    {
                        var up = (PlayerState.Upgrade)Enum.Parse(typeof(PlayerState.Upgrade), a[1].ToUpper());
                        bool silent = a.Length > 2 && a[2] == "silent";
                        bool was = Globals.HandlePacket;
                        if (silent) Globals.HandlePacket = true;
                        try { scene.PlayerState.AddUpgrade(up, true); } finally { Globals.HandlePacket = was; }
                        Out($"added upgrade {up}{(silent ? " (not announced)" : "")}");
                        break;
                    }
                case "upgrades":
                    {
                        var m = scene.PlayerState.model;
                        Out("upgrades owned=[" + string.Join(",", m.upgrades.Select(u => u.ToString()).OrderBy(x => x)) + "] avail=[" + string.Join(",", m.availUpgrades.Select(u => u.ToString()).OrderBy(x => x)) + "]");
                        break;
                    }
                case "plots":
                    Out("plots " + string.Join(" | ", scene.GameModel.AllLandPlots().Select(kv =>
                        kv.Key + ":" + kv.Value.typeId + "[" + string.Join(",", kv.Value.upgrades.Select(u => u.ToString()).OrderBy(x => x)) + "]")));
                    break;
                case "gordos": // gordos [r]: eaten/target of gordos near the player
                    {
                        float r = a.Length > 1 ? float.Parse(a[1]) : 40f;
                        var me = SRSingleton<SceneContext>.Instance.Player.transform.position;
                        Out("gordos " + string.Join(" | ", UnityEngine.Object.FindObjectsOfType<GordoEat>()
                            .Where(g => (g.transform.position - me).magnitude <= r)
                            .Select(g => $"{g.name}@{g.transform.position} eaten={g.GetEatenCount()}/{g.GetTargetCount()}")));
                    }
                    break;
                case "gordofeed": // gordofeed [r]: offer every food item within r of the nearest gordo to it, as its mouth trigger would
                    {
                        float r = a.Length > 1 ? float.Parse(a[1]) : 12f;
                        var me = SRSingleton<SceneContext>.Instance.Player.transform.position;
                        var g = UnityEngine.Object.FindObjectsOfType<GordoEat>().OrderBy(x => (x.transform.position - me).sqrMagnitude).First();
                        int offered = 0, ate = 0;
                        foreach (var id in UnityEngine.Object.FindObjectsOfType<Identifiable>().Where(i => (i.transform.position - g.transform.position).magnitude <= r && Identifiable.IsFood(i.id)).ToList())
                        {
                            offered++;
                            if (g.MaybeEat(id.GetComponent<Collider>())) ate++;
                        }
                        Out($"gordofeed {g.name} offered={offered} ate={ate} eaten={g.GetEatenCount()}/{g.GetTargetCount()}");
                    }
                    break;
                case "collect": // collect PLOT_ID: press the plort collector's button
                    scene.GameModel.AllLandPlots()[a[1]].gameObj.GetComponentInChildren<PlortCollector>().StartCollection();
                    Out("started collection on " + a[1]);
                    break;
                case "collector": // collector PLOT_ID: what the plot's storage holds and how many plorts are being pulled
                    {
                        var plot = scene.GameModel.AllLandPlots()[a[1]].gameObj;
                        var c = plot.GetComponentInChildren<PlortCollector>();
                        var st = plot.GetComponentInChildren<SiloStorage>();
                        var ammo = st?.GetRelevantAmmo();
                        Out($"collector {a[1]} plotOwner={(plot.GetComponent<NetworkLandplot>()?.IsLocal == true ? "me" : "other")} at {plot.transform.position} collector={(c != null)} pulling={(c == null ? 0 : c.joints.Count)} storage=" +
                            (ammo == null ? "none" : string.Join(",", Enumerable.Range(0, ammo.GetUsableSlotCount()).Where(i => ammo.GetSlotCount(i) > 0).Select(i => ammo.GetSlotName(i) + "x" + ammo.GetSlotCount(i)))));
                    }
                    break;
                case "plotupgrade": // plotupgrade PLOT_ID UPGRADE [silent]
                    {
                        var model = scene.GameModel.AllLandPlots()[a[1]];
                        var up = (LandPlot.Upgrade)Enum.Parse(typeof(LandPlot.Upgrade), a[2].ToUpper());
                        bool silent = a.Length > 3 && a[3] == "silent";
                        bool was = Globals.HandlePacket;
                        if (silent) Globals.HandlePacket = true;
                        try { model.gameObj.GetComponentInChildren<LandPlot>(true).AddUpgrade(up); } finally { Globals.HandlePacket = was; }
                        Out($"added plot upgrade {up} to {a[1]}{(silent ? " (not announced)" : "")}");
                        break;
                    }
                case "sites": // sites [radius] -> gadget sites near the player
                    {
                        float r = a.Length > 1 ? float.Parse(a[1]) : 60f;
                        var p = scene.Player.transform.position;
                        Out("sites " + string.Join(" | ", scene.GameModel.AllGadgetSites()
                            .Where(kv => kv.Value.transform != null && (kv.Value.transform.position - p).magnitude <= r)
                            .Select(kv => $"{kv.Key}@{kv.Value.transform.position}:{(kv.Value.HasAttached() ? kv.Value.attached.ident.ToString() : "empty")}")));
                        break;
                    }
                case "placedrone": // placedrone SITE_ID
                    {
                        var site = scene.GameModel.AllGadgetSites()[a[1]];
                        var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition(Gadget.Id.DRONE).prefab;
                        scene.GameModel.InstantiateGadget(prefab, site);
                        if (Globals.IsMultiplayer) // what PlaceGadgetUI_Place announces when a player places one
                            new Packets.PacketGadgetSpawn() { ID = a[1], Ident = (ushort)Gadget.Id.DRONE, Rotation = site.attached.transform.eulerAngles.y }.Send();
                        Out("placed drone on " + a[1]);
                        break;
                    }
                case "placeturret": // placeturret SITE_ID: a hydro turret, which turns towards tarr slimes in range
                    {
                        var site = scene.GameModel.AllGadgetSites()[a[1]];
                        var prefab = SRSingleton<GameContext>.Instance.LookupDirector.GetGadgetDefinition(Gadget.Id.HYDRO_TURRET).prefab;
                        scene.GameModel.InstantiateGadget(prefab, site);
                        site.attached.waitForChargeupTime = 0; // skip the two game hours a new gadget spends installing
                        if (Globals.IsMultiplayer)
                            new Packets.PacketGadgetSpawn() { ID = a[1], Ident = (ushort)Gadget.Id.HYDRO_TURRET, Rotation = site.attached.transform.eulerAngles.y }.Send();
                        Out("placed hydro turret on " + a[1]);
                        break;
                    }
                case "turrets": // each hydro turret: its site's region owner, tarrs in range, charge-up, when it may shoot, and where it points
                    foreach (var t in UnityEngine.Object.FindObjectsOfType<HydroTurret>())
                    {
                        var ns = t.GetComponentInParent<NetworkGadgetSite>();
                        Out($"turret site={ns?.Site.id} owner={(ns == null ? "?" : ns.IsLocal ? "me" : "R" + ns.Region.Owner)} inRange={t.tracker.CurrColliders().Count} waiting={t.waiter.IsWaiting()} ready={t.timeDir.HasReached(t.nextShootTime)} yaw={t.toRotate.eulerAngles.y:0}");
                    }
                    break;
                case "droneids":
                    {
                        var g = UnityEngine.Object.FindObjectsOfType<DroneGadget>().FirstOrDefault();
                        if (g == null) { Out("droneids: no drone"); break; }
                        var md = g.metadata;
                        Out("targets: " + string.Join(" ", md.targets.Select(t => t.id)));
                        Out("sources: " + string.Join(" ", md.sources.Select(t => t.id)));
                        Out("destinations: " + string.Join(" ", md.destinations.Select(t => t.id)));
                        break;
                    }
                case "droneprog": // droneprog SITE_ID TARGET SOURCE DESTINATION  (program slot 0)
                    {
                        var site = scene.GameModel.AllGadgetSites()[a[1]];
                        var g = site.attached.transform.GetComponent<DroneGadget>();
                        var data = g.droneModel.programs.ToArray();
                        data[0] = new MonomiPark.SlimeRancher.DataModel.DroneModel.ProgramData { target = a[2], source = a[3], destination = a[4] };
                        g.SetPrograms(g.ProgramsFromData(data));
                        Out("programmed drone on " + a[1]);
                        break;
                    }
                case "dronewater": // refill every drone station battery (a drone with an empty battery just rests)
                    foreach (var g in UnityEngine.Object.FindObjectsOfType<DroneGadget>())
                        g.drone.station.battery.AddLiquid(Identifiable.Id.WATER_LIQUID, 1f);
                    Out("refilled drone batteries");
                    break;
                case "drones":
                    foreach (var g in UnityEngine.Object.FindObjectsOfType<DroneGadget>())
                    {
                        var d = g.drone;
                        var b = d.plexer.currBehaviour;
                        string st = b is DroneProgram dp ? dp.state.ToString() : b is DroneSubbehaviourDumpAmmo da ? da.state.ToString() : "";
                        var nd = d.GetComponent<NetworkDrone>();
                        Out($"drone {g.droneModel.siteId} owner={(nd != null && nd.Region != null ? (nd.IsLocal ? "me" : "other") : "?")} behaviour={(b == null ? "none" : b.GetType().Name)} {st} battery={d.station.battery.percentage:0.00} ammo={(d.ammo.IsEmpty() ? "empty" : d.ammo.GetSlotName(0) + "x" + d.ammo.GetSlotCount(0))} pos={d.transform.position} {DroneDiag(d)}");
                    }
                    break;
                case "discover": // what the menu's "Games in the same Network: Refresh" button does
                    SRSingleton<NetworkClient>.Instance.SendDiscoverMessage();
                    Out("sent LAN discovery");
                    break;
                case "join": // join IP[:PORT], as the menu's Connect button does
                    SRSingleton<NetworkClient>.Instance.Join(a[1]);
                    Out("joining " + a[1]);
                    break;
                case "upnp":
                    Out($"upnp {NetworkServer.Instance.PortMapping} port={NetworkServer.Instance.Port} public={NetworkServer.Instance.PublicAddress} enabled={NetworkServer.UPnPEnabled}");
                    break;
                case "lan":
                    Out("lan " + SRSingleton<NetworkClient>.Instance.LocalGames.Count + " found: " +
                        string.Join(" | ", SRSingleton<NetworkClient>.Instance.LocalGames.Select(g => $"{g.Name} @ {g.IP}:{g.Port}")));
                    break;
                case "landmarks": // gordo positions, for teleporting to other zones in tests
                    Out("landmarks " + string.Join(" | ", Resources.FindObjectsOfTypeAll<GordoEat>().Where(g => g.gameObject.scene.IsValid())
                        .Select(g => g.name + "@" + g.transform.position + " " + g.GetComponentInParent<MonomiPark.SlimeRancher.Regions.Region>()?.setId)));
                    break;
                case "stats":
                    Debugging.EatTrace.Log("STATS");
                    break;
                case "count": // count [radius]  -> counts every identifiable type near the player, with owners
                    {
                        float r = a.Length > 1 ? float.Parse(a[1]) : 40f;
                        var p = scene.Player.transform.position;
                        var groups = UnityEngine.Object.FindObjectsOfType<Identifiable>()
                            .Where(x => x.id != Identifiable.Id.PLAYER && (x.transform.position - p).magnitude <= r)
                            .GroupBy(x => x.id)
                            .Select(g => g.Key + "=" + g.Count() + "(" + string.Join(",", g.Select(x =>
                            {
                                var na = x.GetComponent<NetworkActor>();
                                return na == null ? "-" : na.IsLocal ? "L" : "R" + na.Owner;
                            }).GroupBy(o => o).Select(o => o.Key + o.Count())) + ")");
                        Out("count r=" + r + ": " + string.Join(" ", groups));
                        break;
                    }
                case "where": // where ID [radius]  -> actor id, owner and position of every actor of that type near the player
                    {
                        float r = a.Length > 2 ? float.Parse(a[2]) : 40f;
                        var p = scene.Player.transform.position;
                        foreach (var x in UnityEngine.Object.FindObjectsOfType<Identifiable>().Where(x => x.id.ToString() == a[1] && (x.transform.position - p).magnitude <= r))
                        {
                            var na = x.GetComponent<NetworkActor>();
                            var q = x.transform.position;
                            Out($"where {x.id}#{na?.ID} owner={(na == null ? "-" : na.IsLocal ? "L" : "R" + na.Owner)} pos=({q.x:0.00} {q.y:0.00} {q.z:0.00})");
                        }
                        break;
                    }
                case "ai": // ai [radius]  -> each slime or chicken near the player: owner, current behaviour, chicken animator bools
                    {
                        float r = a.Length > 1 ? float.Parse(a[1]) : 40f;
                        var p = scene.Player.transform.position;
                        foreach (var plexer in UnityEngine.Object.FindObjectsOfType<SlimeSubbehaviourPlexer>().Where(x => (x.transform.position - p).magnitude <= r))
                        {
                            var na = plexer.GetComponent<NetworkActor>();
                            var chicken = plexer.GetComponent<ChickenRandomMove>();
                            var anim = chicken == null ? "" : $" grounded={chicken.animator.GetBool(chicken.animGroundedId)} walk={chicken.animator.GetBool(chicken.animWalkId)} peck={chicken.animator.GetBool(chicken.animPeckId)}";
                            Out($"ai {plexer.GetComponent<Identifiable>()?.id}#{na?.ID} owner={(na == null ? "-" : na.IsLocal ? "L" : "R" + na.Owner)} behaviour={plexer.currBehavior?.GetType().Name ?? "none"} ground={plexer.IsGrounded()}{anim}");
                        }
                        break;
                    }
                case "own": // own ACTOR_ID  -> take the actor's ownership, as vacuuming it up does
                    Globals.Actors[int.Parse(a[1])].TakeOwnership();
                    break;
                case "fling": // fling ACTOR_ID vx vy vz -> set the velocity of an actor this game owns, as shooting it from the vacpack does
                    Globals.Actors[int.Parse(a[1])].GetComponentInChildren<Rigidbody>().velocity = V(a, 2);
                    break;
#if DEBUG
                case "hitch": // hitch SECONDS: freeze the main thread, like a real frame hitch
                    Out("hitch start");
                    System.Threading.Thread.Sleep((int)(float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) * 1000));
                    Out("hitch end");
                    break;
                case "tpplayer": // tpplayer NAME x y z: send the teleport message the console's tp sends (the console isn't attached on the Mac)
                    {
                        var target = Globals.Players.Values.First(p => p.Username.Equals(a[1], StringComparison.OrdinalIgnoreCase));
                        var teleport = new PacketPlayerTeleport() { ID = target.ID, Position = V(a, 2), Rotation = 90f, WeaponY = target.GetWeaponLocation(), RegionSet = (byte)scene.GameModel.player.currRegionSetId };
                        if (Globals.IsServer && !target.IsLocal) teleport.Send(target);
                        else teleport.Send();
                        break;
                    }
                case "spin": // spin YAW_DEG_PER_S [AIM_DEG_PER_S [WALK_M_PER_S]]: turn, swing the vacpack aim up and down (the rate is its angular speed) and walk the way the player faces, every frame; spin 0 stops
                    m_SpinYaw = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
                    m_SpinAim = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                    m_WalkSpeed = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                    var walking = m_WalkSpeed != 0; // walking floats the player through the world, so terrain can't stop it or pull it down
                    scene.Player.GetComponent<Rigidbody>().isKinematic = walking;
                    foreach (var collider in scene.Player.GetComponentsInChildren<Collider>()) collider.enabled = !walking;
                    break;
                case "actorprobe": // actorprobe [RADIUS|off]: once a second, speed and update bursts of other players' actors
                    Debugging.ActorProbe.Toggle(a);
                    break;
                case "netstats": // round-trip time, clock offset and Lidgren's statistics per connection
                    Debugging.ActorProbe.NetStats();
                    break;
#endif
                case "face": // face ACTOR_ID [TRIGGER] -> raise a face trigger on the actor (as being shot or scared does), then show its face and body flags
                    {
                        var slime = Globals.Actors[int.Parse(a[1])];
                        var face = slime.GetComponent<SlimeFaceAnimator>();
                        if (a.Length > 2) face.SetTrigger(a[2]);
                        var chomper = slime.GetComponent<Chomper>();
                        var eat = slime.GetComponent<SlimeEat>();
                        Out($"face #{a[1]} owner={(slime.IsLocal ? "L" : "R" + slime.Owner)} state={face.currState} pending=[{string.Join(",", face.triggers.ToArray())}] bite={chomper.bodyAnim.GetBool(chomper.animBiteId)} quick={chomper.bodyAnim.GetBool(chomper.animQuickBiteId)} digesting={eat.bodyAnim.GetBool(eat.animDigestingId)}");
                        break;
                    }
                case "mood": // mood ACTOR_ID [seek|stealth|rock|wiggle|feral|hungry|agitated on|off [silent]] -> switch a slime state the way its behaviour does (the owner sends it), then show the state and body flags
                    {
                        var slime = Globals.Actors[int.Parse(a[1])];
                        var face = slime.GetComponent<SlimeFaceAnimator>();
                        var stealth = slime.GetComponent<SlimeStealth>();
                        var feral = slime.GetComponent<SlimeFeral>();
                        var body = slime.GetComponentInChildren<Animator>();
                        if (a.Length > 3)
                        {
                            bool on = a[3] == "on";
                            switch (a[2])
                            {
                                case "seek": face.SetSeekingFood(on); break;
                                case "stealth": stealth.SetStealth(on); break;
                                case "rock":
                                    var roll = slime.GetComponent<RockSlimeRoll>();
                                    if (on) roll.Selected(); else roll.Deselected();
                                    break;
                                case "wiggle": slime.GetComponent<StalkConsumable>().SetMode(on ? StalkConsumable.Mode.PREP : StalkConsumable.Mode.NONE); break;
                                case "feral":
                                    // silent: this game goes feral without telling anyone, as when both games reach it on their own
                                    bool was = Globals.HandlePacket;
                                    if (a.Length > 4) Globals.HandlePacket = true;
                                    try { if (on) feral.SetFeral(); else feral.ClearFeral(); } finally { Globals.HandlePacket = was; }
                                    break;
                                case "hungry": SetEmotion(slime, SlimeEmotions.Emotion.HUNGER, on); break;
                                case "agitated": SetEmotion(slime, SlimeEmotions.Emotion.AGITATION, on); break;
                            }
                        }
                        int auras = feral == null || feral.auraPrefab == null ? 0 : slime.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith(feral.auraPrefab.name));
                        Out($"mood #{a[1]} owner={(slime.IsLocal ? "L" : "R" + slime.Owner)} hunger={slime.GetComponent<SlimeEmotions>().GetCurr(SlimeEmotions.Emotion.HUNGER):0.00} agitation={slime.GetComponent<SlimeEmotions>().GetCurr(SlimeEmotions.Emotion.AGITATION):0.00} seeking={face.seekingFood} face={face.currState} opacity={(stealth == null ? -1 : stealth.currentOpacity):0.00}->{(stealth == null ? -1 : stealth.targetOpacity):0.00} rock={body.GetBool("RockMode")} wiggle={body.GetBool("ButtWiggle")} feral={(feral == null ? "none" : feral.model.isFeral.ToString())} auras={auras}");
                        break;
                    }
                case "effect": // effect ACTOR_ID|nearest boom|rad|stomp|spikes|dervish [off|whirlwind]|tentacle|vine TARGET_ACTOR_ID|TARGET_TYPE -> start the slime's effect as its behaviour does (the owner sends it)
                    {
                        Func<NetworkActor, bool> hasEffect = x => a[2] == "boom" ? x.GetComponent<BoomSlimeExplode>() != null : a[2] == "rad" ? x.GetComponent<RadSlimeExpand>() != null
                            : a[2] == "spikes" ? x.GetComponent<CrystalSlimeLaunch>() != null : a[2] == "dervish" ? x.GetComponent<DervishSlimeSpin>() != null
                            : a[2] == "tentacle" ? x.GetComponentInChildren<TentacleGrapple>() != null : a[2] == "vine" ? x.GetComponentInChildren<GroundVine>() != null : x.GetComponent<FeralSlimeButtstomp>() != null;
                        var slime = a[1] == "nearest"
                            ? UnityEngine.Object.FindObjectsOfType<NetworkActor>().Where(hasEffect).OrderBy(x => (x.transform.position - scene.Player.transform.position).sqrMagnitude).First()
                            : Globals.Actors[int.Parse(a[1])];
                        switch (a[2])
                        {
                            case "boom": slime.GetComponent<BoomSlimeExplode>().Selected(); break;
                            case "rad": slime.GetComponent<RadSlimeExpand>().Selected(); break;
                            case "stomp": slime.GetComponent<FeralSlimeButtstomp>().StompingAction(); break;
                            case "spikes": var crystal = slime.GetComponent<CrystalSlimeLaunch>(); crystal.StartCoroutine(crystal.CreateSpikes()); break;
                            case "dervish":
                                var dervish = slime.GetComponent<DervishSlimeSpin>();
                                if (a.Length > 3 && a[3] == "off") dervish.Deselected();
                                else
                                {
                                    if (a.Length > 3 && a[3] == "whirlwind") dervish.emotions.Adjust(SlimeEmotions.Emotion.AGITATION, 1f);
                                    dervish.Selected();
                                }
                                break;
                            case "tentacle":
                            case "vine":
                                var target = (int.TryParse(a[3], out var targetId) ? Globals.Actors[targetId] : UnityEngine.Object.FindObjectsOfType<NetworkActor>()
                                    .Where(x => x.GetComponent<Identifiable>().id.ToString() == a[3]).OrderBy(x => (x.transform.position - slime.transform.position).sqrMagnitude).First()).gameObject;
                                if (a[2] == "vine")
                                {
                                    var vine = slime.GetComponentInChildren<GroundVine>();
                                    vine.target = target;
                                    vine.Selected();
                                    Out($"effect vine phase={vine.phase} target #{target.GetComponent<NetworkActor>().ID}");
                                }
                                else
                                {
                                    var grapple = slime.GetComponentInChildren<TentacleGrapple>();
                                    grapple.target = target;
                                    grapple.Selected();
                                    Out($"effect tentacle grappling={grapple.grappling} target #{target.GetComponent<NetworkActor>().ID}");
                                }
                                break;
                        }
                        Out($"effect #{slime.ID} {a[2]} owner={(slime.IsLocal ? "L" : "R" + slime.Owner)}");
                        break;
                    }
                case "forge": // forge ACTOR_ID boom|rad|stomp|grab TARGET_ACTOR_ID -> send the effect's packet for an actor whether or not this game owns it
                    {
                        var type = a[2] == "boom" ? PacketActorFX.FXType.BoomStart : a[2] == "rad" ? PacketActorFX.FXType.RadExpand : a[2] == "grab" ? PacketActorFX.FXType.TargetGrab : PacketActorFX.FXType.Buttstomp;
                        new PacketActorFX() { ID = int.Parse(a[1]), Type = (byte)type, Count = a[2] == "grab" ? int.Parse(a[3]) : 1 }.Send();
                        Out($"forge #{a[1]} {a[2]}");
                        break;
                    }
                case "prefabs": // prefabs COMPONENT_TYPE_NAME -> the ids whose prefab has that component
                    {
                        var lookup = SRSingleton<GameContext>.Instance.LookupDirector;
                        var found = Enum.GetValues(typeof(Identifiable.Id)).Cast<Identifiable.Id>().Where(id => { var prefab = lookup.GetPrefab(id); return prefab != null && prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m != null && m.GetType().Name == a[1]); });
                        Out($"prefabs {a[1]}: {string.Join(" ", found.Select(id => id.ToString()))}");
                        break;
                    }
                case "scan": // scan [radius] -> crystal spikes, tentacles and whirlwind catches near the player
                    {
                        float r = a.Length > 1 ? float.Parse(a[1]) : 40f;
                        var p = scene.Player.transform.position;
                        Func<Component, string> at = c => $"({c.transform.position.x:0.00} {c.transform.position.y:0.00} {c.transform.position.z:0.00})";
                        foreach (var s in UnityEngine.Object.FindObjectsOfType<CrystalSpikesLifecycle>().Where(x => (x.transform.position - p).magnitude <= r))
                            Out($"scan spike {s.name} at {at(s)}");
                        foreach (var h in UnityEngine.Object.FindObjectsOfType<TentacleHook>())
                            Out($"scan tentacle target={(h.target == null ? "-" : h.target.GetComponent<NetworkActor>()?.ID.ToString())} targetOwner={(h.target == null ? "-" : h.target.GetComponent<NetworkActor>()?.Owner.ToString())} maxDistance={(h.parentJoint == null ? -1 : h.parentJoint.maxDistance):0.00} paused={h.pauseRetract} snapping={h.snapping}");
                        foreach (var g in UnityEngine.Object.FindObjectsOfType<GroundVine>().Where(x => x.phase != GroundVine.Phase.IDLE))
                            Out($"scan vine phase={g.phase} target={(g.target == null ? "-" : g.target.GetComponent<NetworkActor>()?.ID.ToString())} targetOwner={(g.target == null ? "-" : g.target.GetComponent<NetworkActor>()?.Owner.ToString())} targetAt={(g.target == null ? "-" : g.target.transform.position.ToString("0.00"))}");
                        foreach (var v in UnityEngine.Object.FindObjectsOfType<ActorVortexer>())
                            Out($"scan vortexer {v.name} at {at(v)} caught={string.Join(",", v.actors.Select(x => x.gameObject == null ? "-" : x.gameObject.GetComponent<NetworkActor>()?.ID.ToString()))}");
                        break;
                    }
                case "vitals": // vitals [ACTOR_ID] -> the player's health, rads and position, and the actor's position and rad aura scales
                    {
                        var p = scene.Player.transform.position;
                        string actor = "";
                        if (a.Length > 1)
                        {
                            var slime = Globals.Actors[int.Parse(a[1])];
                            var p2 = slime.transform.position;
                            var aura = slime.GetComponentsInChildren<RadExpandMarker>().Select(m => m.transform.localScale.x.ToString("0.00") + (m.GetComponent<RadSource>() != null ? " radsource" : ""));
                            actor = $" actor=({p2.x:0.00} {p2.y:0.00} {p2.z:0.00}) aura=[{string.Join(",", aura)}]";
                        }
                        Out($"vitals health={scene.PlayerState.GetCurrHealth()} rads={scene.PlayerState.GetCurrRad()} pos=({p.x:0.00} {p.y:0.00} {p.z:0.00}){actor}");
                        break;
                    }
                case "disown": // disown ACTOR_ID -> this game forgets the actor's owner (sends nothing), so the host simulates it as unowned
                    Globals.Actors[int.Parse(a[1])].Owner = 0;
                    break;
                case "currency":
                    Out("currency " + scene.PlayerState.GetCurrency());
                    break;
                case "console": // pass through to the SRMP console (cheat money 100, sleep 2, ...)
                    GetComponent<SRMPConsole>().RunCommand(string.Join(" ", a.Skip(1)));
                    break;
                case "vac": // the vacpack's slots, both modes
                    foreach (var mode in scene.PlayerState.model.ammoDict)
                        Out($"vac {mode.Key} " + string.Join(" ", mode.Value.slots.Select(s => s == null ? "-" : $"{s.id}x{s.count}")));
                    break;
                case "vacset": // vacset SLOT ID COUNT: put COUNT of ID in a DEFAULT-mode slot
                    scene.PlayerState.model.ammoDict[PlayerState.AmmoMode.DEFAULT].slots[int.Parse(a[1])] = new Ammo.Slot(Id(a[2]), int.Parse(a[3]));
                    Out("vacset done");
                    break;
                case "save":
                    SRSingleton<GameContext>.Instance.AutoSaveDirector.SaveAllNow();
                    Out("saved");
                    break;
                case "ui": // the selected object and every visible, clickable selectable
                    {
                        var sel = EventSystem.current?.currentSelectedGameObject;
                        Out("ui selected=" + (sel == null ? "none" : Path(sel.transform)));
                        foreach (var x in UnityEngine.Object.FindObjectsOfType<Selectable>().Where(x => x.IsActive()))
                            Out($"ui   {Label(x)} | {x.GetType().Name} interactable={x.interactable} path={Path(x.transform)}");
                        break;
                    }
                case "tree": // tree main|pause|options|newgame|error|PATH [depth]: dump a menu or prefab hierarchy
                    {
                        int depth = a.Length > 2 ? int.Parse(a[2]) : 4;
                        GameObject root;
                        switch (a[1])
                        {
                            case "main": root = UnityEngine.Object.FindObjectOfType<MainMenuUI>()?.gameObject; break;
                            case "pause": root = SRSingleton<PauseMenu>.Instance?.gameObject; break;
                            case "options": root = (UnityEngine.Object.FindObjectOfType<MainMenuUI>()?.optionsUI) ?? SRSingleton<PauseMenu>.Instance?.optionsUI; break;
                            case "newgame": root = UnityEngine.Object.FindObjectOfType<MainMenuUI>()?.newGameUI; break;
                            case "load": root = UnityEngine.Object.FindObjectOfType<MainMenuUI>()?.loadGameUI; break;
                            case "error": root = SRSingleton<GameContext>.Instance.UITemplates.errorDialogPrefab; break;
                            default: root = GameObject.Find(a[1]); break;
                        }
                        if (root == null) { Out("tree: not found " + a[1]); break; }
                        if (a.Length > 3) root = root.transform.Find(a[3])?.gameObject; // tree NAME DEPTH CHILD/PATH
                        if (root == null) { Out("tree: no child " + a[3]); break; }
                        Dump(root.transform, 0, depth);
                        break;
                    }
                case "nav": // nav up|down|left|right: the move event a d-pad press sends
                    {
                        if (!PadMode()) break;
                        var dir = (MoveDirection)Enum.Parse(typeof(MoveDirection), a[1], true);
                        var ev = new AxisEventData(EventSystem.current) { moveDir = dir };
                        ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, ev, ExecuteEvents.moveHandler);
                        Out("selected " + Path(EventSystem.current.currentSelectedGameObject?.transform));
                        break;
                    }
                case "submit": // what A does
                    if (!PadMode()) break;
                    ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                    break;
                case "cancel": // what B does on a screen: BaseUI closes the top one
                    {
                        var top = UnityEngine.Object.FindObjectsOfType<BaseUI>().LastOrDefault(b => b.isActiveAndEnabled);
                        Out("cancel " + (top == null ? "nothing open" : top.name));
                        top?.OnCancelPressed();
                        break;
                    }
                case "press": // press LABEL: click the visible button with that label
                    {
                        var label = string.Join(" ", a.Skip(1));
                        var b = UnityEngine.Object.FindObjectsOfType<Button>().FirstOrDefault(x => x.IsActive() && Label(x) == label);
                        if (b == null) Out("press: no button " + label); else b.onClick.Invoke();
                        break;
                    }
                case "confirm": // finish the open confirm dialog, as holding its OK button does
                    {
                        var dialog = UnityEngine.Object.FindObjectOfType<ConfirmUI>();
                        if (dialog == null) Out("confirm: no dialog"); else dialog.OK();
                        break;
                    }
                case "pause": // open the pause menu, as pressing Esc does
                    SRSingleton<PauseMenu>.Instance.PauseGame();
                    break;
                case "menu": // leave to the main menu like PauseMenu.Quit does (without the save step)
                    SRSingleton<SceneContext>.Instance.OnSessionEnded();
                    SceneManager.LoadScene("MainMenu");
                    break;
                case "disconnect":
                    SRSingleton<NetworkClient>.Instance.Disconnect();
                    break;
                case "quit":
                    Application.Quit();
                    break;
                default:
                    Out("unknown command " + a[0]);
                    break;
            }
        }
    }
}
