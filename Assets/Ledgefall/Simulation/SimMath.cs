using System;

namespace Ledgefall.Simulation
{
    /// <summary>
    /// Integer-only maths. The simulation never touches floating point, so every PC and the
    /// server compute bit-identical results. Distances are in milli-units (1000 = 1 world unit),
    /// speeds in milli-units per frame, angles in whole degrees, at a fixed 60 frames per second.
    /// </summary>
    public static class SimMath
    {
        public const int TrigScale = 10000;

        private static readonly int[] SinTable =
        {
            0,175,349,523,698,872,1045,1219,1392,1564,1736,1908,2079,2250,2419,2588,2756,2924,3090,3256,3420,3584,3746,
            3907,4067,4226,4384,4540,4695,4848,5000,5150,5299,5446,5592,5736,5878,6018,6157,6293,6428,6561,6691,6820,
            6947,7071,7193,7314,7431,7547,7660,7771,7880,7986,8090,8192,8290,8387,8480,8572,8660,8746,8829,8910,8988,
            9063,9135,9205,9272,9336,9397,9455,9511,9563,9613,9659,9703,9744,9781,9816,9848,9877,9903,9925,9945,9962,
            9976,9986,9994,9998,10000
        };

        public static int Sin(int degrees)
        {
            degrees %= 360;
            if (degrees < 0) degrees += 360;
            if (degrees <= 90) return SinTable[degrees];
            if (degrees <= 180) return SinTable[180 - degrees];
            if (degrees <= 270) return -SinTable[degrees - 180];
            return -SinTable[360 - degrees];
        }

        public static int Cos(int degrees) => Sin(degrees + 90);

        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        public static int Approach(int value, int target, int step)
        {
            if (value < target) return Math.Min(value + step, target);
            return Math.Max(value - step, target);
        }

        public static int Sign(int v) => v > 0 ? 1 : v < 0 ? -1 : 0;
    }
}
