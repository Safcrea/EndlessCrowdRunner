using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Plays the low-poly bursts (dust puffs, petals) on two pre-made mesh particle systems. Emitting into a
    /// particle system reuses its particle buffer, so no GameObject is created per particle.
    /// </summary>
    public sealed class VfxPlayer : MonoBehaviour
    {
        [SerializeField] RunEvents events;
        [SerializeField] ParticleSystem dust;
        [SerializeField] ParticleSystem petals;
        [SerializeField] ParticleSystem sparkles;
        [Tooltip("Flapping bird meshes, flushed out of bushes.")]
        [SerializeField] ParticleSystem birds;
        [SerializeField] Color birdColor = new(0.27f, 0.29f, 0.38f);
        [SerializeField] Color sparkleColor = new(1f, 0.85f, 0.35f);
        [SerializeField] Color dustColor = new(0.953f, 0.890f, 0.765f);
        [SerializeField] Color petalColor = new(0.969f, 0.631f, 0.710f);
        [SerializeField] Color petalAltColor = new(1f, 0.773f, 0.604f);
        [SerializeField, Min(1)] int dustPerPuff = 6;
        [SerializeField] float dustSize = 0.45f;

        void Awake()
        {
            events.DustRequested += Puff;
            events.PuffRequested += Puff;
            events.CelebrationRequested += Petals;
            events.SparkleRequested += Sparkle;
            events.PowerupCollected += PowerupBurst;
            events.BirdsFlushed += Birds;
        }

        void OnDestroy()
        {
            events.DustRequested -= Puff;
            events.PuffRequested -= Puff;
            events.CelebrationRequested -= Petals;
            events.SparkleRequested -= Sparkle;
            events.PowerupCollected -= PowerupBurst;
            events.BirdsFlushed -= Birds;
        }

        /// <summary>A few birds burst up out of a bush, away from the coin and on ahead of it, with some leaves.</summary>
        void Birds(Vector3 position, Vector3 away)
        {
            var p = new ParticleSystem.EmitParams { startColor = birdColor };
            int count = Random.Range(3, 6);
            for (int i = 0; i < count; i++)
            {
                p.position = position + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0f, 0.3f), Random.Range(-0.3f, 0.3f));
                p.velocity = away * Random.Range(3f, 6f) + new Vector3(Random.Range(-1f, 1f), Random.Range(4f, 6.5f), Random.Range(10f, 14f));
                p.startSize = Random.Range(1f, 1.3f);
                p.startLifetime = Random.Range(2.2f, 2.8f);
                birds.Emit(p, 1);
            }
            Puff(position, new Color(0.44f, 0.64f, 0.35f), 5);
        }

        /// <summary>A ring of petals in the power-up's colours plus a fountain of glints.</summary>
        void PowerupBurst(CollectibleKind kind, Vector3 position)
        {
            Color main = kind == CollectibleKind.Magnet ? new Color(0.91f, 0.27f, 0.24f) : new Color(1f, 0.82f, 0.25f);
            Color alt = kind == CollectibleKind.Magnet ? new Color(0.9f, 0.91f, 0.93f) : new Color(0.95f, 0.55f, 0.16f);
            var p = new ParticleSystem.EmitParams { position = position };
            const int ring = 28;
            for (int i = 0; i < ring; i++)
            {
                float a = i / (float)ring * Mathf.PI * 2f;
                p.velocity = new Vector3(Mathf.Cos(a) * 7f, 2.5f + Random.Range(0f, 2f), Mathf.Sin(a) * 7f);
                p.startColor = i % 2 == 0 ? main : alt;
                p.startSize = Random.Range(0.2f, 0.32f);
                p.startLifetime = Random.Range(0.6f, 0.9f);
                p.rotation3D = Random.rotation.eulerAngles;
                petals.Emit(p, 1);
            }
            p.startColor = sparkleColor;
            for (int i = 0; i < 14; i++)
            {
                p.velocity = Random.insideUnitSphere * 3f + Vector3.up * 5f;
                p.startSize = Random.Range(0.12f, 0.2f);
                p.startLifetime = Random.Range(0.5f, 0.8f);
                p.rotation3D = Random.rotation.eulerAngles;
                sparkles.Emit(p, 1);
            }
        }

        void Puff(Vector3 position) => Puff(position, dustColor, dustPerPuff);

        void Puff(Vector3 position, Color color, int count)
        {
            var p = new ParticleSystem.EmitParams { startColor = color };
            for (int i = 0; i < count; i++)
            {
                p.position = position + Random.insideUnitSphere * 0.2f;
                p.velocity = new Vector3(Random.Range(-1f, 1f), Random.Range(0.3f, 1.2f), Random.Range(-1f, 1f)) * 1.6f;
                p.startSize = dustSize * Random.Range(0.6f, 1.2f) * 1.3f;
                p.startLifetime = Random.Range(0.35f, 0.6f);
                p.rotation3D = Random.rotation.eulerAngles;
                dust.Emit(p, 1);
            }
        }

        void Petals(Vector3 position, int count)
        {
            var p = new ParticleSystem.EmitParams { position = position };
            for (int i = 0; i < count; i++)
            {
                p.velocity = Random.insideUnitSphere * 5f + Vector3.up * 3.5f;
                p.startColor = i % 2 == 0 ? petalColor : petalAltColor;
                p.startSize = Random.Range(0.14f, 0.24f);
                p.startLifetime = Random.Range(0.7f, 1.1f);
                p.rotation3D = Random.rotation.eulerAngles;
                petals.Emit(p, 1);
            }
        }

        void Sparkle(Vector3 position)
        {
            var p = new ParticleSystem.EmitParams { position = position, startColor = sparkleColor };
            for (int i = 0; i < 5; i++)
            {
                p.velocity = Random.insideUnitSphere * 2.5f + Vector3.up * 2.2f;
                p.startSize = Random.Range(0.09f, 0.16f);
                p.startLifetime = Random.Range(0.3f, 0.45f);
                p.rotation3D = Random.rotation.eulerAngles;
                sparkles.Emit(p, 1);
            }
        }
    }
}
