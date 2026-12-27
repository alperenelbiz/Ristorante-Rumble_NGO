using NUnit.Framework;
using UnityEngine;

namespace RistoranteRumble.Tests
{
    public class PositionHistoryTests
    {
        private const double KEEP = 0.3d;

        // One metre along x in each tenth of a second, up to time 1
        private static PositionHistory Runner()
        {
            var history = new PositionHistory();
            for (int i = 0; i <= 10; i++)
                history.Add(i * 0.1d, Vector3.right * i, KEEP);
            return history;
        }

        private static readonly Vector3 present = Vector3.right * 10f;

        [Test]
        public void FindTime_LooksBetweenTheFramesAndNotTooFarBack()
        {
            var history = Runner();
            Assert.That(history.FindTime(new Vector3(8.5f, 0f, 0.2f), present, 0.7d), Is.EqualTo(0.85d).Within(0.001d));
            Assert.That(history.FindTime(Vector3.zero, present, 0.7d), Is.InRange(0.699d, 0.8d), "too long ago");
            Assert.That(history.FindTime(Vector3.right * 20f, present, 0.7d), Is.EqualTo(PositionHistory.PRESENT), "ahead");
            Assert.That(history.FindTime(Vector3.right * float.NaN, present, 0.7d), Is.EqualTo(PositionHistory.PRESENT), "no number");
        }

        [Test]
        public void TryGet_KnowsOnlyTheTimeItKeeps()
        {
            var history = Runner();
            Assert.That(history.TryGet(0.85d, present, out Vector3 position));
            Assert.That(position.x, Is.EqualTo(8.5f).Within(0.001f));
            Assert.That(history.TryGet(0.2d, present, out _), Is.False, "older");
            Assert.That(history.TryGet(PositionHistory.PRESENT, Vector3.up, out position));
            Assert.That(position, Is.EqualTo(Vector3.up));
        }

        [Test]
        public void Teleport_LeavesNobodyOnTheWay()
        {
            var history = Runner();
            history.Add(1.1d, Vector3.right * 50f, KEEP);
            Assert.That(history.FindTime(Vector3.right * 30f, Vector3.right * 50f, 0.8d), Is.EqualTo(PositionHistory.PRESENT));
            Assert.That(history.TryGet(1.05d, Vector3.right * 50f, out _), Is.False);
        }
    }
}
