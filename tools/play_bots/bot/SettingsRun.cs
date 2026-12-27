using System.Collections;
using System.Linq;
using RistoranteRumble;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RRPlay
{
    /// <summary>MODE=settings: STEP=1 changes everything in the menu's settings screen and quits, 2 looks after the restart
    /// and changes again before a crash, 3 looks once more and clears the preferences of this test app.</summary>
    public class SettingsRun
    {
        public IEnumerator Go()
        {
            int step = Args.I("STEP", 1);
            Log.Open(System.IO.Path.Combine(Session.Out, $"settings{step}.jsonl"));
            if (step == 1) PlayerPrefs.DeleteAll();
            yield return null;
            State("before the menu");
            SceneManager.LoadScene("MainMenu");
            yield return new WaitForSecondsRealtime(2f);
            State("menu");
            Log.Event("mouse", "\"beforeOpening\":" + J.F(GameSettings.LookSensitivity));
            var menu = Object.FindAnyObjectByType<MainMenuUI>();
            var ui = R.Get(menu, "settings");
            if (ui == null) { Log.Event("over"); Session.Quit(0); yield break; }
            ((Button)R.Get(menu, "settingsButton")).onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.4f);
            Shown(ui, "opened");
            var window = (TMP_Dropdown)R.Get(ui, "windowDropdown");
            var size = (TMP_Dropdown)R.Get(ui, "resolutionDropdown");
            var quality = (TMP_Dropdown)R.Get(ui, "qualityDropdown");
            var vsync = (Toggle)R.Get(ui, "vSyncToggle");
            var volume = (Slider)R.Get(ui, "musicSlider");
            if (step == 1)
            {
                Log.Event("sizes", "\"n\":" + size.options.Count + ",\"all\":" + J.Q(string.Join(", ", size.options.Select(o => o.text))));
                window.value = 1;
                yield return new WaitForSecondsRealtime(1.5f);
                State("window");
                int i = size.options.FindIndex(o => o.text != size.options[size.value].text && int.Parse(o.text.Split('x')[0]) is > 900 and < 1600);
                if (i >= 0) { size.value = i; yield return new WaitForSecondsRealtime(1.5f); State("size " + size.options[i].text); }
                foreach (int q in new[] { 0, 1, 2 })
                {
                    quality.value = q;
                    yield return new WaitForSecondsRealtime(0.7f);
                    State("quality " + quality.options[q].text);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Session.Out, $"quality{q}.png"));
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                vsync.isOn = false;
                yield return Speed("vsync off");
                vsync.isOn = true;
                yield return Speed("vsync on");
                vsync.isOn = false;
                quality.value = 1;
                volume.value = 0.3f;
                yield return new WaitForSecondsRealtime(0.5f);
                State("chosen");
                Shown(ui, "chosen");
                ((Button)R.Get(ui, "closeButton")).onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);
                Log.Event("over");
                Log.Close();
                ((Button)R.Get(menu, "quitButton")).onClick.Invoke(); // the way a player quits
                yield break;
            }
            if (step == 2)
            {
                quality.value = 0;
                vsync.isOn = true;
                if (Args.I("FULLSCREEN") == 1)
                {
                    window.value = 0;
                    yield return new WaitForSecondsRealtime(2.5f);
                    State("full screen");
                    Shown(ui, "full screen");
                    window.value = 1;
                    yield return new WaitForSecondsRealtime(2.5f);
                    State("window again");
                }
                Keys.I.Tap(UnityEngine.InputSystem.Key.Escape);
                yield return new WaitForSecondsRealtime(0.5f);
                State("chosen");
                Shown(ui, "chosen");
                Session.Die();
            }
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Log.Event("over");
            Session.Quit(0);
        }

        private static void State(string when) => Log.Event("display", "\"when\":" + J.Q(when) + $",\"v\":\"{Screen.width}x{Screen.height} {Screen.fullScreenMode} vsync {QualitySettings.vSyncCount} pipeline {(QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "-")}\"");

        private static void Shown(object ui, string when)
        {
            string D(string f) { var d = (TMP_Dropdown)R.Get(ui, f); return d.value >= 0 && d.options.Count > 0 ? d.options[d.value].text : "?"; }
            Log.Event("shown", "\"when\":" + J.Q(when) + ",\"v\":" + J.Q($"{D("resolutionDropdown")} {D("windowDropdown")} {D("qualityDropdown")} vsync {((Toggle)R.Get(ui, "vSyncToggle")).isOn} music {((TMP_Text)R.Get(ui, "musicValue")).text} mouse {((TMP_Text)R.Get(ui, "sensitivityValue")).text}/{GameSettings.LookSensitivity} open {R.Bool(R.Get(ui, "IsOpen"))}"));
        }

        private static IEnumerator Speed(string when)
        {
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(0.5f);
            int n = Time.frameCount;
            float t = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(1f);
            State(when);
            Log.Event("speed", "\"when\":" + J.Q(when) + ",\"fps\":" + J.F((Time.frameCount - n) / (Time.realtimeSinceStartup - t)));
        }
    }
}
