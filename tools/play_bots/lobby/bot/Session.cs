using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using RistoranteRumble;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RRPlay
{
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

    /// <summary>Uses the real menu. Commands come in as lines of cmd-ID, what this computer shows goes out to state-ID.</summary>
    public class Session : MonoBehaviour
    {
        public static Session I;
        public static string Id => Args.S("ID", "h");
        public static string Out => Args.S("OUT", ".");
        public static bool Host => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        public static bool Graphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        public static bool Ending;
        public static int Match = 1;

        private Boot boot;
        private Bot bot;
        private int done;
        private float nextState;
        private int served;
        private Component playing;
        private bool botOn = true;

        public void Begin(Boot from)
        {
            I = this;
            boot = from;
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            AudioListener.volume = 0f;
            Log.Open(Path.Combine(Out, Id + ".jsonl"));
            foreach (var kv in Args.All.Where(a => a.Key.StartsWith("Set.")))
            {
                var parts = kv.Key.Split('.');
                var asset = boot.settings.First(s => s.name == parts[1]);
                var field = asset.GetType().GetField(parts[2], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                field.SetValue(asset, Convert.ChangeType(kv.Value, field.FieldType, CultureInfo.InvariantCulture));
            }
            GameEvents.OnOrderCompleted += (_, _) => served++;
            gameObject.AddComponent<Keys>();
            gameObject.AddComponent<Watcher>();
            gameObject.AddComponent<NetProbe>();
            bot = gameObject.AddComponent<Bot>();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            SceneManager.LoadScene("MainMenu");
            while (true)
            {
                string file = Path.Combine(Out, "cmd-" + Id);
                string[] lines = File.Exists(file) ? File.ReadAllText(file).Split('\n') : new string[0];
                // the last piece has no line end yet
                while (done < lines.Length - 1) Do(lines[done++]);
                if (bot != null && botOn && Bot.Player != null && Bot.Player != playing)
                {
                    playing = Bot.Player;
                    StartCoroutine(bot.Play());
                }
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null)
                {
                    nm.LogLevel = Unity.Netcode.LogLevel.Developer;
                    if (dropJoins > 0 && nm.IsListening && !nm.IsServer) { dropJoins--; Debug.Log("[Bot] drops the connection"); nm.Shutdown(true); }
                }
                if (Time.realtimeSinceStartup > nextState) { nextState = Time.realtimeSinceStartup + 0.2f; State(); }
                yield return null;
            }
        }

        private int dropJoins;

        private void Do(string line)
        {
            var p = line.Split(' ', 2);
            string rest = p.Length > 1 ? p[1] : "";
            string answer = "ok";
            try
            {
                switch (p[0])
                {
                    case "click": answer = Click((Button)Field(rest)); break;
                    case "clickitem": answer = Click(FindItem(rest)); break;
                    case "type": var t = rest.Split(' ', 2); ((TMP_InputField)Field(t[0])).text = t[1]; break;
                    case "typecode": ((TMP_InputField)Field("LobbyBrowserUI.joinCodeInput")).text = File.ReadAllText(Path.Combine(Out, "code")); break;
                    case "slider": var s = rest.Split(' ', 2); ((Slider)Field(s[0])).value = float.Parse(s[1]); break;
                    case "bot": botOn = rest == "on"; break;
                    case "key": Keys.I.Tap(Enum.Parse<UnityEngine.InputSystem.Key>(rest)); break;
                    case "savecode": File.WriteAllText(Path.Combine(Out, "code"), LobbyManager.Instance.JoinedLobby.LobbyCode); break;
                    case "endsession": SceneController.Instance.ReturnToMenu(rest == "" ? null : rest); break;
                    case "dropjoin": dropJoins = int.Parse(rest); break;
                    case "endmatch": typeof(GameManager).GetMethod("EndMatch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(GameManager.Instance, new object[] { null }); break;
                    case "probe": Probe(); break;
                    case "leaveall": LeaveAll(); break;
                    case "quit": Application.Quit(); break;
                    case "die": Die(); break;
                    default: answer = "unknown"; break;
                }
            }
            catch (Exception e) { answer = e.GetType().Name + " " + e.Message; }
            Log.Event("cmd", "\"line\":" + J.Q(line) + ",\"n\":" + done + ",\"answer\":" + J.Q(answer));
        }

        private static object Field(string path)
        {
            var p = path.Split('.');
            var on = R.FindAll(p[0]).FirstOrDefault() ?? throw new Exception(p[0] + " is not on screen");
            return R.Get(on, p[1]) ?? throw new Exception(path + " missing");
        }

        private static Button FindItem(string lobby) => (Button)R.Get(R.FindAll("LobbyItemUI")
            .First(i => ((TMP_Text)R.Get(i, "lobbyNameText")).text == lobby), "joinButton");

        // Only what a person could click, and through the event system like a mouse
        private static string Click(Button b)
        {
            if (!b.gameObject.activeInHierarchy) return "hidden";
            if (!b.IsInteractable()) return "grey";
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            var canvas = b.GetComponentInParent<Canvas>().rootCanvas;
            data.position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, ((RectTransform)b.transform).TransformPoint(((RectTransform)b.transform).rect.center));
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            string cover = hits.Count == 0 ? " (no raycast)" : hits[0].gameObject.transform.IsChildOf(b.transform) ? "" : " (covered by " + hits[0].gameObject.name + ")";
            ExecuteEvents.Execute(b.gameObject, data, ExecuteEvents.pointerClickHandler);
            return "ok" + cover;
        }

        private static string Active(params string[] types) => string.Join(",", types.Where(t => R.FindAll(t).Length > 0));

        private void State()
        {
            var lm = LobbyManager.Instance;
            var menu = R.FindAll("MainMenuUI").FirstOrDefault();
            var g = GameManager.Instance;
            var nm = NetworkManager.Singleton;
            var room = R.FindAll("LobbyRoomUI").FirstOrDefault();
            var load = R.Get(R.Single("LoadingScreenUI"), "loadingPanel") as GameObject;
            var s = "{\"w\":" + Log.Wall.ToString("0.0") + ",\"done\":" + done + ",\"scene\":" + J.Q(SceneManager.GetActiveScene().name)
                + ",\"signedIn\":" + J.B(SignedIn()) + ",\"ui\":" + J.Q(Active("LobbyBrowserUI", "CreateLobbyUI", "LobbyRoomUI", "MatchEndScreen"))
                + ",\"mainPanel\":" + J.B((R.Get(menu, "mainMenuPanel") as GameObject)?.activeInHierarchy ?? false)
                + ",\"status\":" + J.Q((R.Get(menu, "statusText") as TMP_Text)?.text) + ",\"menuOn\":" + J.B((R.Get(menu, "canvasGroup") as CanvasGroup)?.interactable ?? false)
                + ",\"loading\":" + J.B(load != null && load.activeInHierarchy)
                + ",\"lobby\":" + J.Q(lm?.JoinedLobby?.Name) + ",\"members\":" + (lm?.JoinedLobby?.Players.Count ?? 0) + ",\"host\":" + J.B(lm != null && lm.IsHost)
                + ",\"allReady\":" + J.B(lm != null && lm.AreAllPlayersReady()) + ",\"canStart\":" + J.B(room != null && ((Button)R.Get(room, "startGameButton")).IsInteractable() && ((Button)R.Get(room, "startGameButton")).gameObject.activeInHierarchy)
                + ",\"list\":" + J.Q(string.Join("|", R.FindAll("LobbyItemUI").Select(i => ((TMP_Text)R.Get(i, "lobbyNameText")).text).Where(n => n.StartsWith("TEST")))) + ",\"others\":" + R.FindAll("LobbyItemUI").Count(i => !((TMP_Text)R.Get(i, "lobbyNameText")).text.StartsWith("TEST"))
                + ",\"net\":" + J.B(nm != null && nm.IsListening) + ",\"connected\":" + (nm != null && nm.IsServer ? nm.ConnectedClientsIds.Count : nm != null && nm.IsConnectedClient ? 1 : 0)
                + ",\"managers\":" + FindObjectsByType<NetworkManager>(FindObjectsInactive.Include).Length
                + ",\"rtt\":" + (nm != null && nm.IsConnectedClient && !nm.IsServer ? nm.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId) : 0)
                + ",\"game\":" + J.Q(g != null && g.IsSpawned ? g.CurrentState.Value.ToString() : "") + ",\"round\":" + (g != null && g.IsSpawned ? g.CurrentRound.Value : 0)
                + ",\"values\":" + J.Q(Values()) + ",\"team\":" + (Bot.Player != null && TeamManager.Instance != null && nm != null ? TeamManager.Instance.GetPlayerTeam(nm.LocalClientId) : -1)
                + ",\"rows\":" + J.Q(string.Join("|", R.FindAll("PlayerItemUI").Select(i => ((TMP_Text)R.Get(i, "playerNameText")).text + ": " + ((TMP_Text)R.Get(i, "readyText")).text)))
                + ",\"canReady\":" + J.B(room != null && ((Button)R.Get(room, "readyButton")).IsInteractable())
                + ",\"notice\":" + J.Q(NoticeUI.Instance != null && ((GameObject)R.Get(NoticeUI.Instance, "panel")).activeInHierarchy ? ((TMP_Text)R.Get(NoticeUI.Instance, "text")).text : "")
                + ",\"x\":" + (Bot.Player != null ? Bot.Player.transform.position.x.ToString("0.0", CultureInfo.InvariantCulture) : "0")
                + ",\"looks\":" + J.Q(string.Join("|", FindObjectsByType<PlayerLook>(FindObjectsInactive.Exclude).OrderBy(p => p.OwnerClientId).Select(p => p.OwnerClientId + ":" + p.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.name + "@" + p.transform.position.x.ToString("0", CultureInfo.InvariantCulture))))
                + ",\"cam\":" + (Camera.main != null ? Camera.main.transform.position.x.ToString("0.0", CultureInfo.InvariantCulture) : "0")
                + ",\"shownTeam\":" + (R.FindAll("MatchHud").Select(m => (int)R.Get(m, "shownTeam")).DefaultIfEmpty(-1).First())
                + ",\"player\":" + J.B(Bot.Player != null) + ",\"served\":" + served + ",\"cursor\":" + J.Q(Cursor.lockState.ToString()) + "}";
            string file = Path.Combine(Out, "state-" + Id);
            File.WriteAllText(file + ".new", s);
            File.Delete(file);
            File.Move(file + ".new", file);
        }

        private static string Values()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsSpawned || EconomyManager.Instance == null || StockManager.Instance == null) return "";
            string stock = "";
            for (int team = 0; team < 2; team++) for (int i = 0; i < RecipeDatabase.Instance.IngredientCount; i++) stock += " " + StockManager.Instance.GetStock(team, i);
            return "money " + EconomyManager.Instance.GetMoney(0) + "/" + EconomyManager.Instance.GetMoney(1) + " earned " + EconomyManager.Instance.GetEarnedByDay(0) + "/" + EconomyManager.Instance.GetEarnedByDay(1)
                + " reputation " + ReputationManager.Instance.GetReputation(0) + "/" + ReputationManager.Instance.GetReputation(1) + " stock" + stock + " boosts " + ShopManager.Instance.IsBought(0, NightBoost.ExtraHealth) + ShopManager.Instance.IsBought(1, NightBoost.ExtraHealth);
        }

        private static bool SignedIn()
        {
            try { return Unity.Services.Core.UnityServices.State == Unity.Services.Core.ServicesInitializationState.Initialized && Unity.Services.Authentication.AuthenticationService.Instance.IsSignedIn; }
            catch { return false; }
        }

        private void OnApplicationQuit() { Log.Event("quitting"); }

        public static int Loops() => -1;
        public static IEnumerator After(string phase, float seconds) { yield return new WaitForSecondsRealtime(seconds); }
        public IEnumerator Leave() { SceneController.Instance.ReturnToMenu(); yield break; }
        // Removes what a crashed run left at the service
        static async void LeaveAll()
        {
            var ids = await Unity.Services.Lobbies.LobbyService.Instance.GetJoinedLobbiesAsync();
            foreach (var id in ids)
                await Unity.Services.Lobbies.LobbyService.Instance.RemovePlayerAsync(id, LobbyManager.Instance.PlayerId);
            Debug.Log("[Bot] was in " + ids.Count + " lobbies");
            await System.Threading.Tasks.Task.Delay(35000);
            var left = await Unity.Services.Lobbies.LobbyService.Instance.GetJoinedLobbiesAsync();
            Debug.Log("[Bot] left " + ids.Count + " lobbies, still in " + left.Count);
        }
        // What a member can see of the host's heartbeat
        static async void Probe()
        {
            var api = Unity.Services.Lobbies.LobbyService.Instance;
            string id = LobbyManager.Instance.JoinedLobby.Id;
            async System.Threading.Tasks.Task Look(string what) { await System.Threading.Tasks.Task.Delay(1500); var l = await api.GetLobbyAsync(id); Debug.Log("[Bot] probe " + what + ": version " + l.Version + " updated " + l.LastUpdated.ToString("HH:mm:ss.fff")); }
            await Look("start"); await Look("again");
            await api.SendHeartbeatPingAsync(id); await Look("after heartbeat");
            await api.UpdatePlayerAsync(id, LobbyManager.Instance.PlayerId, new Unity.Services.Lobbies.UpdatePlayerOptions { Data = new Dictionary<string, Unity.Services.Lobbies.Models.PlayerDataObject> { { "x", new(Unity.Services.Lobbies.Models.PlayerDataObject.VisibilityOptions.Member, "1") } } });
            await Look("after player data");
            await api.UpdatePlayerAsync(id, LobbyManager.Instance.PlayerId, new Unity.Services.Lobbies.UpdatePlayerOptions { Data = new Dictionary<string, Unity.Services.Lobbies.Models.PlayerDataObject> { { "y", new(Unity.Services.Lobbies.Models.PlayerDataObject.VisibilityOptions.Member, "2") } } });
            var last = await api.GetLobbyAsync(id); Debug.Log("[Bot] probe keys " + string.Join(",", last.Players[0].Data.Keys));
        }

        public static void Die() { Log.Event("killed"); System.Diagnostics.Process.GetCurrentProcess().Kill(); }
    }
}
