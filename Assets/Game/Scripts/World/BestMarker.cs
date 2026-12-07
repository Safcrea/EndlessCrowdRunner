using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// A glowing line across the course with a flag on each fence, placed at the player's best distance,
    /// so beating the record is a visible goal you run toward instead of a number on the result screen.
    /// The pieces are authored in the scene; this only moves them onto the ground at the right distance.
    /// </summary>
    public sealed class BestMarker : MonoBehaviour
    {
        const float LineHeight = 0.025f;
        const float FlagHeight = 1.95f;

        [SerializeField] TerrainHeightField terrain;
        [Tooltip("Strip pieces left to right; each follows the ground at its own x.")]
        [SerializeField] Transform[] linePieces = new Transform[0];
        [SerializeField] Transform postLeft, postRight, flagLeft, flagRight;

        float wave;

        public void Show(float worldZ)
        {
            for (int i = 0; i < linePieces.Length; i++) Seat(linePieces[i], worldZ, LineHeight);
            Seat(postLeft, worldZ, 0f);
            Seat(postRight, worldZ, 0f);
            Seat(flagLeft, worldZ, FlagHeight);
            Seat(flagRight, worldZ, FlagHeight);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        void Seat(Transform piece, float z, float lift)
        {
            var p = piece.position;
            piece.position = new Vector3(p.x, terrain.Height(p.x, z) + lift, z);
        }

        void Update()
        {
            wave += Time.deltaTime * 5f;
            flagLeft.localScale = new Vector3(1f, 1f + Mathf.Sin(wave) * 0.06f, 1f + Mathf.Sin(wave * 1.3f) * 0.12f);
            flagRight.localScale = new Vector3(1f, 1f + Mathf.Sin(wave + 1f) * 0.06f, 1f + Mathf.Sin(wave * 1.3f + 1f) * 0.12f);
        }
    }
}
