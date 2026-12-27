using System.Collections.Generic;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Where the server saw a player in the last moments, to check a shot against what the shooter saw.</summary>
    public class PositionHistory
    {
        /// <summary>Stands for where the player is right now.</summary>
        public const double PRESENT = double.MaxValue;

        // Nobody runs this far in one frame: a teleport, and there was never anyone in between
        private const float JUMP = 3f;

        private readonly List<(double time, Vector3 position)> samples = new();

        public void Clear() => samples.Clear();

        public void Add(double time, Vector3 position, double keepSeconds)
        {
            if (samples.Count > 0 && (samples[^1].position - position).sqrMagnitude > JUMP * JUMP)
                samples.Clear();
            samples.Add((time, position));

            // One older sample stays, so that the whole time is covered
            int old = 0;
            while (old + 1 < samples.Count && samples[old + 1].time <= time - keepSeconds) old++;
            samples.RemoveRange(0, old);
        }

        /// <summary>When the player was closest to a place, not before <paramref name="oldest"/>. The newest time wins.</summary>
        public double FindTime(Vector3 place, Vector3 present, double oldest)
        {
            double best = PRESENT;
            float nearest = (present - place).sqrMagnitude;
            for (int i = samples.Count - 1; i >= 0 && samples[i].time >= oldest; i--)
            {
                Check(samples[i].time, samples[i].position);
                if (i == 0) break;

                var (time, position) = samples[i - 1];
                Vector3 way = samples[i].position - position;
                if (way.sqrMagnitude < 0.000001f) continue;

                float part = Mathf.Clamp01(Vector3.Dot(place - position, way) / way.sqrMagnitude);
                double between = time + (samples[i].time - time) * part;
                if (between >= oldest)
                    Check(between, position + way * part);
            }
            return best;

            void Check(double time, Vector3 position)
            {
                float distance = (position - place).sqrMagnitude;
                if (!(distance < nearest)) return;
                nearest = distance;
                best = time;
            }
        }

        /// <summary>False when the player was not there yet.</summary>
        public bool TryGet(double time, Vector3 present, out Vector3 position)
        {
            position = present;
            if (time == PRESENT) return true;
            if (samples.Count == 0 || time < samples[0].time) return false;

            for (int i = samples.Count - 1; i >= 0; i--)
            {
                if (samples[i].time > time) continue;
                if (i + 1 < samples.Count)
                {
                    float part = (float)((time - samples[i].time) / (samples[i + 1].time - samples[i].time));
                    position = Vector3.Lerp(samples[i].position, samples[i + 1].position, part);
                }
                else
                {
                    position = samples[i].position;
                }
                break;
            }
            return true;
        }
    }
}
