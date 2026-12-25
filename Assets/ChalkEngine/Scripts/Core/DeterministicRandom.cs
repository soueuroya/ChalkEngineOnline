namespace ChalkEngine.Core
{
    /// <summary>SplitMix64. Same seed gives the same world on every machine, independent of the .NET runtime.</summary>
    public struct DeterministicRandom
    {
        private ulong state;

        public DeterministicRandom(int seed, int stream)
        {
            state = ((ulong)(uint)seed << 32) | (uint)stream;
            NextULong();
        }

        public ulong NextULong()
        {
            ulong z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Returns a value in [0, 1).</summary>
        public float Value() => (NextULong() >> 40) / (float)(1 << 24);

        public float Range(float min, float max) => min + (max - min) * Value();

        /// <summary>Returns an integer in [0, max).</summary>
        public int Index(int max) => (int)(NextULong() % (ulong)max);
    }
}
