#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class NoticeTests
    {
        private const string STOLEN = "${0} was stolen";
        private const string HOME = "${0} brought home";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            Panel.SetActive(false);
            Set("duration", 100f);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static FieldInfo Field(string name) => typeof(NoticeUI).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        private static void Set(string field, float value) => Field(field).SetValue(NoticeUI.Instance, value);

        private static GameObject Panel => (GameObject)Field("panel").GetValue(NoticeUI.Instance);

        private static string Shown => Panel.activeSelf ? Panel.GetComponentInChildren<TMP_Text>().text : null;

        /// <summary>Lets everything that waits follow at once, and lists it with what is shown now.</summary>
        private static IEnumerator ReadAll(List<string> lines)
        {
            Set("minDuration", 0f);
            lines.Add(Shown);
            for (int i = 0; i < 8; i++)
            {
                yield return null;
                if (Shown != lines.Last()) lines.Add(Shown);
            }
        }

        [UnityTest]
        public IEnumerator EqualMoney_IsAddedUpWhetherItIsShownOrWaits()
        {
            Set("minDuration", 100f);
            Set("togetherSeconds", 100f);
            NoticeUI.Instance.Show(STOLEN, 31);
            NoticeUI.Instance.Show(STOLEN, 41);
            Assert.That(Shown, Is.EqualTo("$72 was stolen"));

            NoticeUI.Instance.Show(HOME, 20);
            NoticeUI.Instance.Show(HOME, 5);
            var lines = new List<string>();
            yield return ReadAll(lines);
            Assert.That(lines, Is.EqualTo(new[] { "$72 was stolen", "$25 brought home" }));
        }

        [UnityTest]
        public IEnumerator EqualMoney_ThatComesLaterIsALineOfItsOwn()
        {
            Set("minDuration", 100f);
            Set("togetherSeconds", 0f);
            NoticeUI.Instance.Show(STOLEN, 31);
            yield return null;
            NoticeUI.Instance.Show(STOLEN, 41);

            var lines = new List<string>();
            yield return ReadAll(lines);
            Assert.That(lines, Is.EqualTo(new[] { "$31 was stolen", "$41 was stolen" }));
        }

        [UnityTest]
        public IEnumerator Line_StaysItsMinimumBeforeTheNextOne()
        {
            Set("minDuration", 0.5f);
            float start = Time.unscaledTime;
            NoticeUI.Instance.Show("first");
            NoticeUI.Instance.Show("second");
            Assert.That(Shown, Is.EqualTo("first"));

            yield return WaitUntil(() => Shown != "first", "the second line");
            Assert.That(Shown, Is.EqualTo("second"));
            Assert.That(Time.unscaledTime - start, Is.GreaterThanOrEqualTo(0.5f));
        }

        [UnityTest]
        public IEnumerator TooManyLines_DropTheOldestThatWaits()
        {
            Set("minDuration", 100f);
            foreach (string line in new[] { "1", "2", "3", "4", "5", "5" })
                NoticeUI.Instance.Show(line);

            var lines = new List<string>();
            yield return ReadAll(lines);
            Assert.That(lines, Is.EqualTo(new[] { "1", "3", "4", "5" }));
        }

        [UnityTest]
        public IEnumerator PhaseChange_ClearsOldLinesButNotTheOnesThatCameWithIt()
        {
            Set("minDuration", 100f);
            Set("togetherSeconds", 0f);
            NoticeUI.Instance.Show("shown");
            NoticeUI.Instance.Show("waiting");
            yield return null;
            NoticeUI.Instance.Show(HOME, 20); // the server sends it just before the phase
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            Assert.That(Shown, Is.Null);

            var lines = new List<string>();
            yield return null;
            yield return ReadAll(lines);
            Assert.That(lines, Is.EqualTo(new[] { "$20 brought home" }));
        }

        [UnityTest]
        public IEnumerator NightLine_LeavesTheMoneyAndThePromptFree()
        {
            var night = Object.FindFirstObjectByType<NightHud>(FindObjectsInactive.Include);
            RectTransform Part(string path) => (RectTransform)night.transform.Find(path);
            NoticeUI.Instance.Show("by day");
            Canvas.ForceUpdateCanvases();
            float byDay = ScreenRect((RectTransform)Panel.transform).yMin;

            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return null;
            NoticeUI.Instance.Show("at night");
            Canvas.ForceUpdateCanvases();
            Rect line = ScreenRect((RectTransform)Panel.transform);
            Assert.That(line.yMin, Is.GreaterThan(ScreenRect(Part("Panel/Loot/Bag")).yMax), "the money");
            Assert.That(line.yMax, Is.LessThan(ScreenRect(Part("Panel/Alive/Hold/Panel")).yMin), "the prompt");

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            Assert.That(ScreenRect((RectTransform)Panel.transform).yMin, Is.EqualTo(byDay).Within(0.01f), "the next day");
        }

        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
#endif
