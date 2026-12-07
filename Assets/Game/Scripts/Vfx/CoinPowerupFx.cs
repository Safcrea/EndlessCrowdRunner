using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Power-up feedback on the coin itself. On a grab it flashes white a few times and pops from its normal size
    /// up a little and back. While the magnet runs a spinning aura ring circles it; while boosting the trail turns
    /// fire-coloured (its size never changes). Driven by events; Update runs only while animating.
    /// </summary>
    public sealed class CoinPowerupFx : MonoBehaviour
    {
        const float FlashTime = 0.42f;

        [SerializeField] RunEvents events;
        [SerializeField] TrailRenderer trail;
        [SerializeField] Transform magnetAura;
        [SerializeField] Transform visual;
        [SerializeField] Renderer visualRenderer;
        [SerializeField] Material flashMaterial;
        [SerializeField] float auraSpin = 240f;
        [Tooltip("Pop on a power-up grab: from the coin's scale (1.85) up to this and back (real seconds).")]
        [SerializeField] float popScale = 2f;
        [SerializeField] float popTime = 0.35f;
        [SerializeField] Gradient boostTrailColors;

        Gradient normalColors;
        Material[] normalMaterials, flashMaterials;
        float baseScale, age = float.PositiveInfinity;
        bool boosting, magnet;

        void Awake()
        {
            normalColors = trail.colorGradient;
            normalMaterials = visualRenderer.sharedMaterials;
            flashMaterials = new Material[normalMaterials.Length];
            for (int i = 0; i < flashMaterials.Length; i++) flashMaterials[i] = flashMaterial;
            baseScale = visual.localScale.x;
            events.PowerupChanged += OnPowerupChanged;
            events.PowerupCollected += OnPowerupCollected;
            events.StateChanged += OnStateChanged;
            magnetAura.gameObject.SetActive(false);
            enabled = false;
        }

        void OnDestroy()
        {
            events.PowerupChanged -= OnPowerupChanged;
            events.PowerupCollected -= OnPowerupCollected;
            events.StateChanged -= OnStateChanged;
        }

        void OnPowerupCollected(CollectibleKind kind, Vector3 position)
        {
            age = 0f;
            enabled = true;
        }

        void OnPowerupChanged(CollectibleKind kind, bool active, float left)
        {
            if (kind == CollectibleKind.Magnet)
            {
                magnet = active;
                if (magnetAura.gameObject.activeSelf != active) magnetAura.gameObject.SetActive(active);
                if (active) enabled = true;
                return;
            }
            if (active == boosting) return;
            boosting = active;
            trail.colorGradient = active ? boostTrailColors : normalColors;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Ready) return;
            age = float.PositiveInfinity;
            Restore();
        }

        void Update()
        {
            bool animating = age < Mathf.Max(FlashTime, popTime);
            if (animating)
            {
                age += Time.unscaledDeltaTime;
                // Three quick white blinks.
                bool white = age < FlashTime && Mathf.FloorToInt(age / (FlashTime / 5f)) % 2 == 0;
                var materials = white ? flashMaterials : normalMaterials;
                if (visualRenderer.sharedMaterial != materials[0]) visualRenderer.sharedMaterials = materials;
                // 1.85 -> 2 -> 1.85
                float k = Mathf.Clamp01(age / popTime);
                float s = Mathf.Lerp(baseScale, popScale, Mathf.Sin(k * Mathf.PI));
                visual.localScale = new Vector3(s, s, s);
                if (age >= Mathf.Max(FlashTime, popTime)) Restore();
            }
            if (magnet)
            {
                float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 9f);
                magnetAura.SetPositionAndRotation(magnetAura.position, Quaternion.Euler(0f, Time.time * auraSpin, 0f));
                magnetAura.localScale = new Vector3(pulse, 1f, pulse);
            }
            if (!magnet && age >= Mathf.Max(FlashTime, popTime)) enabled = false;
        }

        void Restore()
        {
            visualRenderer.sharedMaterials = normalMaterials;
            visual.localScale = new Vector3(baseScale, baseScale, baseScale);
        }
    }
}
