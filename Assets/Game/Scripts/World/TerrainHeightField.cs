using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Ground heights of the Blender meadow, baked at edit time (EndlessCrowd > Build Game Content) so the game
    /// never parses meshes or raycasts the ground at runtime. Matches the triangles of the terrain MeshCollider.
    /// </summary>
    [CreateAssetMenu(menuName = "EndlessCrowd/Terrain Height Field")]
    public sealed class TerrainHeightField : ScriptableObject
    {
        const float NormalStep = 0.35f;

        [SerializeField] float[] columns = new float[0];
        [SerializeField] int tileCount;
        [SerializeField] int tileLength = 40;
        [Tooltip("[tile][row 0..tileLength][column]")]
        [SerializeField, HideInInspector] float[] heights = new float[0];
        [Tooltip("[tile][row 0..tileLength-1][column 0..width-2]: which way each grid cell is split.")]
        [SerializeField, HideInInspector] bool[] risingDiagonal = new bool[0];

        public int TileLength => tileLength;
        public int TileCount => tileCount;

        public float Height(float x, float z)
        {
            int width = columns.Length;
            if (tileCount == 0 || width < 2) return 0f;

            int tileIndex = Mathf.FloorToInt(z / tileLength);
            int tile = (tileIndex % tileCount + tileCount) % tileCount;
            float localZ = Mathf.Clamp(z - tileIndex * tileLength, 0f, tileLength);
            int row = Mathf.Min(Mathf.FloorToInt(localZ), tileLength - 1);
            float v = localZ - row;

            int column = FindColumn(x);
            float u = Mathf.InverseLerp(columns[column], columns[column + 1], x);
            int rowStart = tile * (tileLength + 1) * width + row * width + column;
            float a = heights[rowStart], b = heights[rowStart + 1];
            float c = heights[rowStart + width], d = heights[rowStart + width + 1];
            if (risingDiagonal[tile * tileLength * (width - 1) + row * (width - 1) + column])
                return u > v ? a + (b - a) * (u - v) + (d - a) * v : a + (c - a) * (v - u) + (d - a) * u;
            return u + v < 1f ? a + (b - a) * u + (c - a) * v : d + (c - d) * (1f - u) + (b - d) * (1f - v);
        }

        public Vector3 Normal(float x, float z) => new Vector3(
            Height(x - NormalStep, z) - Height(x + NormalStep, z),
            2f * NormalStep,
            Height(x, z - NormalStep) - Height(x, z + NormalStep)).normalized;

        /// <summary>Index of the grid column at or left of x, clamped so column + 1 is valid.</summary>
        int FindColumn(float x)
        {
            int high = columns.Length - 1;
            if (x <= columns[0]) return 0;
            if (x >= columns[high]) return high - 1;
            int low = 0;
            while (high - low > 1)
            {
                int mid = (low + high) >> 1;
                if (columns[mid] <= x) low = mid;
                else high = mid;
            }
            return low;
        }

#if UNITY_EDITOR
        public void EditorSetData(float[] gridColumns, int tiles, int length, float[] gridHeights, bool[] diagonals)
        {
            columns = gridColumns;
            tileCount = tiles;
            tileLength = length;
            heights = gridHeights;
            risingDiagonal = diagonals;
        }
#endif
    }
}
