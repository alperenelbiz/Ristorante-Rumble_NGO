using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using RistoranteRumble;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RRPlay
{
    /// <summary>Command line: everything after -play as NAME=value.</summary>
    public static class Args
    {
        public static readonly Dictionary<string, string> All = new();
        static Args()
        {
            bool on = false;
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (a == "-play") { on = true; continue; }
                int i = a.IndexOf('=');
                if (on && i > 0) All[a.Substring(0, i)] = a.Substring(i + 1);
            }
        }
        public static string S(string k, string d = "") => All.TryGetValue(k, out var v) ? v : d;
        public static int I(string k, int d = 0) => int.Parse(S(k, d.ToString()));
        public static float F(string k, float d) => float.Parse(S(k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    }

    /// <summary>Starts host or client the way NetworkTestSession does, and ends the run.</summary>
    public class Session : MonoBehaviour
    {
        public static Session I;
        public static string Id => Args.S("ID", "p0");
        public static string Out => Match == 1 ? Args.S("OUT", ".") : Path.Combine(Args.S("OUT", "."), "m" + Match);
        public static bool Host => Args.S("ROLE", "host") == "host";
        public static int Rounds => Args.I("ROUNDS", 2);
        public static bool Graphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        public static bool Ending;
        /// <summary>HUMAN=1: a person plays in this window with the real keyboard, mouse and sound.</summary>
        public static bool Human => Args.I("HUMAN") == 1;

        private Boot boot;
        public static int Match = 1;
        private Bot bot;

        public void Begin(Boot from)
        {
            I = this;
            boot = from;
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Application.runInBackground = true;
            if (!Human) Application.targetFrameRate = Graphics ? Args.I("GFX_FPS", -1) : Args.I("HEADLESS_FPS", 60);
            if (!Human) AudioListener.volume = 0f;
            UnityEngine.Random.InitState(Args.I("SEED", 1) * 1000 + Id.Sum(c => (int)c));
            Settings();
            // Awake has run, Start not yet: nothing may sign in to Unity's servers. The rest of the menu stays real.
            SceneManager.sceneLoaded += (scene, _) =>
            {
                foreach (var lobby in FindObjectsByType<LobbyManager>(FindObjectsInactive.Include)) lobby.enabled = false;
            };
            if (!Human) gameObject.AddComponent<Keys>();
            gameObject.AddComponent<Watcher>();
            if (!Human) bot = gameObject.AddComponent<Bot>();
            StartCoroutine(Args.S("MODE") == "settings" ? new SettingsRun().Go() : Run());
        }

        // Set.<Asset>.<field>=value, for every process the same
        private void Settings()
        {
            foreach (var kv in Args.All.Where(a => a.Key.StartsWith("Set.")))
            {
                var parts = kv.Key.Split('.');
                var asset = boot.settings.FirstOrDefault(s => s.name == parts[1]);
                var field = asset != null ? asset.GetType().GetField(parts[2], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
                if (field == null) { missing.Add(kv.Key); continue; }
                field.SetValue(asset, field.FieldType == typeof(bool) ? kv.Value == "1" || kv.Value.ToLower() == "true" : Convert.ChangeType(kv.Value, field.FieldType, CultureInfo.InvariantCulture));
            }
        }
        private readonly List<string> missing = new();

        private IEnumerator Run()
        {
            for (Match = 1; Match <= Args.I("MATCHES", 1); Match++)
            {
                Directory.CreateDirectory(Out);
                Log.Open(Path.Combine(Out, Id + ".jsonl"));
                Log.Event("boot", "\"role\":" + J.Q(Args.S("ROLE", "host")) + ",\"gfx\":" + J.B(Graphics) + ",\"vsync\":" + QualitySettings.vSyncCount);
                foreach (var key in missing) Log.Event("nosetting", "\"key\":" + J.Q(key));
                foreach (var s in boot.settings.Where(s => s.GetType().Name.EndsWith("SettingsSO")))
                    Log.Event("settings", "\"asset\":" + J.Q(s.name) + ",\"v\":" + JsonUtility.ToJson(s));
                ended = leaving = false;
                yield return OneMatch();
                Log.Event("over");
                Log.Close();
            }
            Quit(0);
        }

        private static bool InMenu => SceneManager.GetActiveScene().name == "MainMenu";
        private bool ended, leaving;

        private IEnumerator OneMatch()
        {
            // Netcode registers its message types after the first scene has loaded
            yield return null;
            if (!InMenu) SceneManager.LoadScene("MainMenu");
            yield return null;
            while (!InMenu || NetworkManager.Singleton == null) yield return null;
            yield return null;

            // A client can only come in when the host has loaded the game, as with the relay code.
            // JOIN=1-DayPhase:12 waits for that phase on the host and 12 s more
            if (!Host)
            {
                var p = (Match == 1 ? Args.S("JOIN", "1-WaitingForPlayers:0.5") : "1-WaitingForPlayers:0.5").Split(':');
                yield return After(p[0], float.Parse(p[1]));
            }

            // What LobbyManager.StartGame and JoinGame do, without lobby and relay
            var nm = NetworkManager.Singleton;
            var transport = nm.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", (ushort)Args.I("PORT", 17900), "127.0.0.1");
            nm.OnClientConnectedCallback += id => { Log.Event("connected", "\"client\":" + id); Packets(transport); };
            // RelayManager sets the packet size when the menu starts, but the version that goes with it only with a relay
            if (R.Get(R.Get(R.Single("RelayManager"), "settings"), "maxPacketSize") is int size) nm.NetworkConfig.ProtocolVersion = (ushort)size;
            nm.OnClientDisconnectCallback += id => Log.Event("disconnected", "\"client\":" + id + ",\"reason\":" + J.Q(nm.DisconnectReason));

            Log.Event("start");
            if (!(Host ? nm.StartHost() : nm.StartClient())) { Log.Event("problem", "\"what\":\"did not start\""); Quit(2); yield break; }
            SceneController.Instance.SubscribeToSessionEvents();
            if (Host) SceneController.Instance.LoadGameScene();
            string leave = Match == 1 ? Args.S("LEAVE") : "";
            if (leave.StartsWith("loading:")) // LEAVE=loading:quit goes away as soon as the game scene starts to load
                nm.SceneManager.OnSceneEvent += e => { if (e.SceneEventType == SceneEventType.Load) { Log.Event("leaver", "\"how\":\"" + leave + "\",\"client\":" + nm.LocalClientId + ",\"loot\":0,\"item\":0"); if (leave.EndsWith("kill")) Die(); else StartCoroutine(Leave()); } };

            float limit = Time.realtimeSinceStartup + 60f;
            while (Bot.Player == null || GameManager.Instance == null || !GameManager.Instance.IsSpawned)
            {
                if (ended) yield break;
                if (Time.realtimeSinceStartup > limit) { Log.Event("problem", "\"what\":\"no player object after 60 s\""); Quit(2); yield break; }
                yield return null;
            }
            Log.Event("playing", "\"client\":" + nm.LocalClientId + ",\"state\":" + J.Q(GameManager.Instance.CurrentState.Value.ToString()));
            if (!Human) StartCoroutine(bot.Play());
            else Log.Event("human", "\"volume\":" + J.F(AudioListener.volume) + ",\"keyboard\":" + J.B(UnityEngine.InputSystem.Keyboard.current?.enabled == true)
                + ",\"mouse\":" + J.B(UnityEngine.InputSystem.Mouse.current?.enabled == true) + ",\"controls\":" + J.B(UnityEngine.InputSystem.InputSystem.actions.FindActionMap("Player").enabled));

            float over = 0f;
            while (!ended)
            {
                if (InMenu && !leaving) { yield return Menu(); yield break; }
                var g = GameManager.Instance;
                if (g != null && g.IsSpawned)
                {
                    if (g.CurrentRound.Value > Rounds && g.CurrentState.Value == GameState.DayPhase)
                    {
                        // Clients leave first, so that nobody sees the host go away
                        Log.Event("finished", "\"round\":" + g.CurrentRound.Value + ",\"state\":\"DayPhase\"");
                        yield return new WaitForSecondsRealtime(Host ? 7f : 4f);
                        yield return Leave();
                        yield break;
                    }
                    if (g.CurrentState.Value == GameState.GameOver)
                    {
                        if (over == 0f) { over = Time.realtimeSinceStartup; Log.Event("finished", "\"round\":" + g.CurrentRound.Value + ",\"state\":\"GameOver\""); }
                        if (Time.realtimeSinceStartup > over + 60f) { Log.Event("problem", "\"what\":\"no menu 60 s after the end\""); Quit(4); }
                    }
                }
                yield return null;
            }
        }

        // What the running connection really sends at most
        private static void Packets(UnityTransport transport)
        {
            ref var driver = ref transport.GetNetworkDriver();
            for (ulong v = 1; v < 9; v++) for (ulong i = 0; i < 4; i++)
            {
                ulong id = (v << 32) | i;
                var c = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.As<ulong, Unity.Networking.Transport.NetworkConnection>(ref id);
                if (driver.GetConnectionState(c) != Unity.Networking.Transport.NetworkConnection.State.Connected) continue;
                Log.Event("packets", $"\"max\":{driver.GetMaxSupportedMessageSize(c)},\"driver\":{J.Q(UnityTransport.s_DriverConstructor?.GetType().Name ?? "default")},\"version\":{NetworkManager.Singleton.NetworkConfig.ProtocolVersion}");
                return;
            }
        }

        public static IEnumerator After(string phase, float seconds)
        {
            string marker = Path.Combine(Out, "phase-" + phase);
            while (!File.Exists(marker)) yield return new WaitForSecondsRealtime(0.1f);
            yield return new WaitForSecondsRealtime(seconds);
        }

        // What the player reads after the session
        private IEnumerator Menu()
        {
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            var ui = FindAnyObjectByType<MainMenuUI>();
            Log.Event("menu", "\"text\":" + J.Q((R.Get(ui, "statusText") as TMPro.TMP_Text)?.text) + ",\"network\":" + J.B(NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                + ",\"track\":" + J.Q(R.Get(R.Single("AudioManager"), "Track")?.ToString()) + ",\"loops\":" + Loops() + ",\"controls\":" + J.B(UnityEngine.InputSystem.InputSystem.actions.FindActionMap("Player").enabled)
                + ",\"cursor\":\"" + Cursor.lockState + "\",\"managers\":" + FindObjectsByType<NetworkManager>(FindObjectsInactive.Include).Length);
            FindAnyObjectByType<Watcher>().Shoot("menu");
            yield return new WaitForSecondsRealtime(0.7f);
        }

        /// <summary>Kitchen loops that sound now, -1 without an AudioManager.</summary>
        public static int Loops() => R.Single("AudioManager") is { } a ? R.Int(R.Call(a, "CountPlaying", Enum.Parse(R.Type("SoundId"), "CookingLoop"))) : -1;

        /// <summary>The way out the game offers: back to the menu.</summary>
        public IEnumerator Leave()
        {
            if (leaving) yield break;
            leaving = true;
            Log.Event("leaving");
            var pause = R.FindAll("PauseMenuUI").FirstOrDefault();
            if (pause != null)
            {
                Keys.I.Tap(UnityEngine.InputSystem.Key.Escape);
                yield return new WaitForSecondsRealtime(0.5f);
                if (!((GameObject)R.Get(pause, "panel")).activeSelf) { Keys.I.Tap(UnityEngine.InputSystem.Key.Escape); yield return new WaitForSecondsRealtime(0.5f); } // the first one closed the recipes
                if (((GameObject)R.Get(pause, "panel")).activeSelf) { Log.Event("leavebutton", "\"warning\":" + J.B(((Component)R.Get(pause, "hostWarning")).gameObject.activeSelf)); ((UnityEngine.UI.Button)R.Get(pause, "leaveButton")).onClick.Invoke(); }
                else { Log.Event("problem", "\"what\":\"pause menu does not open for leaving\""); SceneController.Instance.ReturnToMenu(); }
            }
            else SceneController.Instance.ReturnToMenu();
            float limit = Time.realtimeSinceStartup + 8f;
            while (!InMenu && Time.realtimeSinceStartup < limit) yield return null;
            if (InMenu) yield return Menu();
            else Log.Event("problem", "\"what\":\"not in the menu 8 s after leaving\"");
            ended = true;
        }

        public static void Die()
        {
            Log.Event("killed");
            Log.Close();
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        public static void Quit(int code)
        {
            Ending = true;
            Log.Close();
            Application.Quit(code);
        }
    }
}
