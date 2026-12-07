using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Dresses a pooled chaser: swaps shared material assets (shirt, cap, hair) and shows one of the hair styles
    /// authored in the prefab. Nothing is created; every material is an asset shared by all chasers.
    /// </summary>
    public sealed class RunnerAppearance : MonoBehaviour
    {
        [SerializeField] Renderer[] shirtParts = new Renderer[0];
        [SerializeField] Renderer[] capParts = new Renderer[0];
        [SerializeField] Renderer[] hairParts = new Renderer[0];
        [Tooltip("Spiky, ponytail, bun, cap.")]
        [SerializeField] GameObject[] hairStyles = new GameObject[0];
        [Tooltip("Cap i is shirt i darkened, so the two arrays line up.")]
        [SerializeField] Material[] shirts = new Material[0];
        [SerializeField] Material[] caps = new Material[0];
        [SerializeField] Material[] hairColors = new Material[0];

        public int ShirtCount => shirts.Length;
        public int HairColorCount => hairColors.Length;
        public int StyleCount => hairStyles.Length;

        public void Apply(int shirt, int hairColor, int style)
        {
            Assign(shirtParts, shirts[shirt % shirts.Length]);
            Assign(capParts, caps[shirt % caps.Length]);
            Assign(hairParts, hairColors[hairColor % hairColors.Length]);
            style %= hairStyles.Length;
            for (int i = 0; i < hairStyles.Length; i++)
                if (hairStyles[i].activeSelf != (i == style)) hairStyles[i].SetActive(i == style);
        }

        static void Assign(Renderer[] renderers, Material material)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i].sharedMaterial != material) renderers[i].sharedMaterial = material;
        }
    }
}
