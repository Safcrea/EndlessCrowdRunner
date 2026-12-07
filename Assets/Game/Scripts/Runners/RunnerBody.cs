using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace EndlessCrowd
{
    public enum RunnerPose { Idle, Run, Jump, Dive, Celebrate, Reach, Windup }

    /// <summary>
    /// Placeholder blocky low-poly runner (characters will be replaced by real models later), authored in the
    /// Chaser prefab: five kinematic rigidbody parts joined by CharacterJoints. Procedural run/crouch animation,
    /// and the parts become a physics ragdoll for tumbles and dives. Faces +Z.
    /// </summary>
    public sealed class RunnerBody : MonoBehaviour
    {
        [Serializable]
        public sealed class Part
        {
            public Transform Bone;
            public Rigidbody Body;
            [Tooltip("Ragdoll colliders, enabled only while the part is a ragdoll.")]
            public Collider[] Colliders = new Collider[0];
        }

        [SerializeField] Part torso = new(), armLeft = new(), armRight = new(), legLeft = new(), legRight = new();
        [Tooltip("Hand position in the arm bone's local space (the catch reach test).")]
        [SerializeField] Vector3 handOffset = new(0f, -0.53f, 0f);

        Part[] parts;
        Part[] catchParts;
        Vector3[] restPositions;
        Rigidbody[] bodies;
        float phase;

        public bool IsRagdoll { get; private set; }
        public Transform Pelvis => torso.Bone;
        public Rigidbody PelvisBody => torso.Body;

        /// <summary>The rigidbodies of every part (for <see cref="ColliderLookup"/>).</summary>
        public Rigidbody[] Bodies
        {
            get
            {
                EnsureInitialized();
                return bodies;
            }
        }

        void Awake()
        {
            EnsureInitialized();
            SetRagdoll(false, Vector3.zero);
        }

        // Pooled chasers start inactive, so other systems may need the part tables before Awake has run.
        void EnsureInitialized()
        {
            if (parts != null) return;
            parts = new[] { torso, armLeft, armRight, legLeft, legRight };
            catchParts = new[] { torso, armLeft, armRight };
            restPositions = new Vector3[parts.Length];
            bodies = new Rigidbody[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                restPositions[i] = parts[i].Bone.localPosition;
                bodies[i] = parts[i].Body;
            }
        }

        public bool Touches(Vector3 center, float radius)
        {
            var left = armLeft.Bone.TransformPoint(handOffset);
            var right = armRight.Bone.TransformPoint(handOffset);
            float reachSquared = (radius + 0.08f) * (radius + 0.08f);
            return (center - left).sqrMagnitude <= reachSquared || (center - right).sqrMagnitude <= reachSquared;
        }

        /// <summary>Catch test for a dive: any hand, arm, head or torso box touching the coin. Legs don't count.</summary>
        public bool TouchesAny(Vector3 center, float radius)
        {
            EnsureInitialized();
            float r2 = radius * radius;
            for (int p = 0; p < catchParts.Length; p++)
            {
                var colliders = catchParts[p].Colliders;
                for (int i = 0; i < colliders.Length; i++)
                {
                    var c = colliders[i];
                    if (c.enabled && (c.ClosestPoint(center) - center).sqrMagnitude <= r2) return true;
                }
            }
            return Touches(center, radius);
        }

        /// <summary>Turns the body toward <paramref name="yawDegrees"/> (the root keeps facing +Z).</summary>
        public void Face(float yawDegrees, float dt) =>
            transform.localRotation = Quaternion.Slerp(transform.localRotation,
                Quaternion.Euler(0f, yawDegrees, 0f), 1f - Mathf.Exp(-10f * dt));

        public void SetRagdoll(bool on, Vector3 velocity) => SetRagdoll(on, velocity, 1f);

        /// <param name="spin">Scales the random tumble spin (dives fly straighter than trips).</param>
        public void SetRagdoll(bool on, Vector3 velocity, float spin)
        {
            EnsureInitialized();
            IsRagdoll = on;
            for (int p = 0; p < parts.Length; p++)
            {
                var part = parts[p];
                var colliders = part.Colliders;
                if (on)
                {
                    for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = true;
                    part.Body.isKinematic = false;
                    part.Body.interpolation = RigidbodyInterpolation.Interpolate;
                    part.Body.linearVelocity = velocity;
                    part.Body.angularVelocity = Random.insideUnitSphere * 3f * spin;
                }
                else
                {
                    part.Body.isKinematic = true;
                    part.Body.interpolation = RigidbodyInterpolation.None;
                    for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
                    part.Bone.SetLocalPositionAndRotation(restPositions[p], Quaternion.identity);
                }
            }
            if (on)
                torso.Body.AddTorque(new Vector3(Random.Range(6f, 11f), Random.Range(-4f, 4f), Random.Range(-6f, 6f)) * spin, ForceMode.VelocityChange);
        }

        public void Animate(RunnerPose pose, float speed, float dt)
        {
            if (IsRagdoll || parts == null) return;
            float k = 1f - Mathf.Exp(-18f * dt);
            var bodyPos = restPositions[0];
            Quaternion bodyRot, aL, aR, lL, lR;

            switch (pose)
            {
                case RunnerPose.Run:
                {
                    phase += dt * Mathf.Max(4f, speed) * 1.45f;
                    float s = Mathf.Sin(phase);
                    bodyPos += Vector3.up * Mathf.Abs(Mathf.Cos(phase)) * 0.07f;
                    bodyRot = Quaternion.Euler(12f, s * 5f, 0f);
                    lL = Quaternion.Euler(s * 50f, 0f, 0f);
                    lR = Quaternion.Euler(-s * 50f, 0f, 0f);
                    aL = Quaternion.Euler(-s * 60f, 0f, -6f);
                    aR = Quaternion.Euler(s * 60f, 0f, 6f);
                    break;
                }
                case RunnerPose.Jump:
                    bodyRot = Quaternion.Euler(-4f, 0f, 0f);
                    lL = Quaternion.Euler(-70f, 0f, 0f);
                    lR = Quaternion.Euler(30f, 0f, 0f);
                    aL = Quaternion.Euler(-150f, 0f, -20f);
                    aR = Quaternion.Euler(-150f, 0f, 20f);
                    break;
                case RunnerPose.Dive:
                    bodyPos += new Vector3(0f, -0.35f, 0.3f);
                    bodyRot = Quaternion.Euler(78f, 0f, 0f);
                    lL = Quaternion.Euler(15f, 0f, 0f);
                    lR = Quaternion.Euler(25f, 0f, 0f);
                    aL = Quaternion.Euler(-175f, 0f, -10f);
                    aR = Quaternion.Euler(-175f, 0f, 10f);
                    break;
                case RunnerPose.Reach:
                    bodyRot = Quaternion.Euler(17f, 0f, 0f);
                    aL = Quaternion.Euler(-75f, 12f, 0f);
                    aR = Quaternion.Euler(-75f, -12f, 0f);
                    phase += dt * Mathf.Max(4f, speed) * 1.45f;
                    lL = Quaternion.Euler(Mathf.Sin(phase) * 37f, 0f, 0f);
                    lR = Quaternion.Euler(-Mathf.Sin(phase) * 37f, 0f, 0f);
                    break;
                case RunnerPose.Windup:
                    // Crouch and load the arms: the 0.2 s tell before a dive.
                    bodyPos += new Vector3(0f, -0.22f, -0.05f);
                    bodyRot = Quaternion.Euler(34f, 0f, 0f);
                    aL = Quaternion.Euler(40f, 0f, -25f);
                    aR = Quaternion.Euler(40f, 0f, 25f);
                    lL = Quaternion.Euler(-45f, 0f, 0f);
                    lR = Quaternion.Euler(-20f, 0f, 0f);
                    break;
                case RunnerPose.Celebrate:
                {
                    phase += dt * 10f;
                    float s = Mathf.Sin(phase);
                    bodyPos += Vector3.up * Mathf.Abs(s) * 0.12f;
                    bodyRot = Quaternion.Euler(-6f, 0f, 0f);
                    lL = lR = Quaternion.identity;
                    aL = Quaternion.Euler(-160f, 0f, -30f + s * 10f);
                    aR = Quaternion.Euler(-160f, 0f, 30f - s * 10f);
                    break;
                }
                default: // Idle
                    phase += dt * 2f;
                    bodyPos += Vector3.up * Mathf.Sin(phase) * 0.02f;
                    bodyRot = Quaternion.Euler(2f, 0f, 0f);
                    lL = lR = Quaternion.identity;
                    aL = Quaternion.Euler(0f, 0f, -8f);
                    aR = Quaternion.Euler(0f, 0f, 8f);
                    break;
            }

            var pelvis = torso.Bone;
            pelvis.SetLocalPositionAndRotation(Vector3.Lerp(pelvis.localPosition, bodyPos, k),
                Quaternion.Slerp(pelvis.localRotation, bodyRot, k));
            armLeft.Bone.localRotation = Quaternion.Slerp(armLeft.Bone.localRotation, aL, k);
            armRight.Bone.localRotation = Quaternion.Slerp(armRight.Bone.localRotation, aR, k);
            legLeft.Bone.localRotation = Quaternion.Slerp(legLeft.Bone.localRotation, lL, k);
            legRight.Bone.localRotation = Quaternion.Slerp(legRight.Bone.localRotation, lR, k);
        }
    }
}
