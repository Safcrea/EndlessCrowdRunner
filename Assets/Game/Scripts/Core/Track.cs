namespace EndlessCrowd
{
    /// <summary>Fixed dimensions of the course, shared by gameplay and the editor content builder.</summary>
    public static class Track
    {
        /// <summary>Length of one streamed chunk and of one Blender terrain tile (m).</summary>
        public const float ChunkLength = 40f;

        public const float CanyonStart = 400f;
        public const float CanyonFull = CanyonStart + ChunkLength;
        public const float OrchardStart = 760f;
        public const float OrchardFull = OrchardStart + ChunkLength;
        /// <summary>The Blender meadow repeats every TileCount chunks.</summary>
        public const int TileCount = 12;
        /// <summary>Runners and the coin stay inside +-RunnerHalfWidth (m).</summary>
        public const float RunnerHalfWidth = 5.45f;
        public const float FenceX = 6f;
    }

    /// <summary>Physics layers (named in Tags and Layers by EndlessCrowd > Build Game Content).</summary>
    public static class GameLayers
    {
        public const int Obstacle = 8;
        public const int Ragdoll = 9;
        public const int Ground = 10;

        public const int ObstacleMask = 1 << Obstacle;
        public const int RunnerContactMask = (1 << Obstacle) | (1 << Ragdoll);
    }
}
