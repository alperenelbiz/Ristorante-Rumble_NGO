using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace RistoranteRumble.Tests
{
    /// <summary>A sound without a clip is silent and gives no error, so nobody would notice.</summary>
    public class AudioLibraryTests
    {
        [Test]
        public void EverySoundAndMusicHasAClip()
        {
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrarySO>("Assets/Data/Settings/AudioLibrary.asset");

            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                Assert.That(library.sounds.Count(s => s.id == id), Is.EqualTo(1), $"entries for {id}");
                Assert.That(library.Get(id).clips, Is.Not.Empty.And.All.Not.Null, id.ToString());
            }
            Assert.That(new[] { library.menuMusic, library.dayMusic, library.nightMusic }, Is.All.Not.Null);
        }

        [Test]
        public void EveryHintHasAText()
        {
            var hints = AssetDatabase.LoadAssetAtPath<HintSettingsSO>("Assets/Data/Settings/HintSettings.asset");

            foreach (HintId id in Enum.GetValues(typeof(HintId)))
                Assert.That(hints.TextOf(id), Is.Not.Empty, id.ToString());
        }

        [Test]
        public void EveryQualityHasAPipeline()
        {
            var options = AssetDatabase.LoadAssetAtPath<GameOptionsSO>("Assets/Data/Settings/GameOptions.asset");

            Assert.That(options.qualities.Select(q => q.pipeline), Is.Not.Empty.And.All.Not.Null);
            Assert.That(options.quality, Is.LessThan(options.qualities.Length));
        }
    }
}
