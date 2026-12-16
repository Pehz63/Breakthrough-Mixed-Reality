using System.Collections.Generic;

namespace BreakthroughGame
{
    /// <summary>
    /// What a pointer or hand was on over the last moments. A press or release acts on the value that held the most
    /// time, so the twitch of working a button cannot change the result.
    /// </summary>
    public sealed class VoteWindow<T>
    {
        struct Vote
        {
            public float time, weight;
            public T value;
        }

        readonly List<Vote> votes = new List<Vote>();
        readonly List<T> counted = new List<T>();

        public void Clear() => votes.Clear();

        /// <summary>
        /// Forgets samples older than <paramref name="window"/> seconds. The newest is always kept, so a slow frame
        /// still leaves something to go on.
        /// </summary>
        public void Trim(float now, float window)
        {
            int old = 0;
            while (old < votes.Count - 1 && now - votes[old].time > window) old++;
            votes.RemoveRange(0, old);
        }

        /// <param name="weight">How long the frame lasted.</param>
        public void Add(float now, float weight, T value) => votes.Add(new Vote { time = now, weight = weight, value = value });

        /// <summary>The value with the most time. Ties go to the most recent. False when there are no samples.</summary>
        public bool TryWinner(out T winner)
        {
            var same = EqualityComparer<T>.Default;
            winner = default;
            float best = 0f;
            counted.Clear();
            // Newest first, so a tie keeps the newer value. Each value is summed once, so a long window stays cheap.
            for (int i = votes.Count - 1; i >= 0; i--)
            {
                T value = votes[i].value;
                if (counted.Contains(value)) continue;
                counted.Add(value);
                float sum = 0f;
                foreach (var v in votes)
                    if (same.Equals(v.value, value)) sum += v.weight;
                if (sum > best + 1e-6f)
                {
                    best = sum;
                    winner = value;
                }
            }
            return votes.Count > 0;
        }
    }
}
