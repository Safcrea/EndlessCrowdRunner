using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Runs the power-ups, measured in metres travelled:
    /// Speed boost (70-90 m): the coin outruns and smashes through props while the pack, with no catch-up boost and
    /// no respawns, falls behind; when it ends, stragglers respawn just off-screen and the chase is back on.
    /// Magnet (60 m): gold coins near the coin fly into it.
    /// Shop upgrades add metres to both. The revive's golden shield is a speed boost too.
    /// </summary>
    public sealed class PowerupController : MonoBehaviour
    {
        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunEvents events;
        [SerializeField] RollingCoin coin;
        [SerializeField] ChaserPack pack;
        [SerializeField] CollectibleField field;
        [SerializeField] ChaseCamera cameraRig;
        [SerializeField] Progression progression;

        float distance, boostStart = -1f, boostLength, magnetStart = -1f, magnetLength, sentBoost = -1f, sentMagnet = -1f;

        public bool Boosting => boostStart >= 0f;

        void OnEnable() => field.PickedUp += OnPickedUp;

        void OnDisable() => field.PickedUp -= OnPickedUp;

        public void ResetRun()
        {
            distance = 0f;
            if (Boosting) EndBoost(announce: false);
            if (magnetStart >= 0f) EndMagnet();
            boostStart = magnetStart = -1f;
            events.RaisePowerupChanged(CollectibleKind.SpeedBoost, false, 0f);
            events.RaisePowerupChanged(CollectibleKind.Magnet, false, 0f);
        }

        /// <summary>Called by the run every frame while running, with the distance run so far.</summary>
        public void Tick(float meters)
        {
            distance = meters;
            if (Boosting)
            {
                float left = 1f - (distance - boostStart) / Mathf.Max(1f, boostLength);
                if (left <= 0f) EndBoost(announce: true);
                else Send(CollectibleKind.SpeedBoost, left, ref sentBoost);
            }
            if (magnetStart >= 0f)
            {
                float left = 1f - (distance - magnetStart) / Mathf.Max(1f, magnetLength);
                if (left <= 0f) EndMagnet();
                else Send(CollectibleKind.Magnet, left, ref sentMagnet);
            }
        }

        /// <summary>The catch ends every power-up (the pack must be allowed to finish the dive).</summary>
        public void OnCatch() => ResetRun();

        void OnPickedUp(CollectibleKind kind)
        {
            switch (kind)
            {
                case CollectibleKind.SpeedBoost: StartBoost(); break;
                case CollectibleKind.Magnet: StartMagnet(); break;
            }
        }

        void StartBoost()
        {
            // A second bolt while boosting restarts the distance.
            BeginBoost(ChaseTuning.Sample(tuning.BoostDistance, Random.value) + progression.BonusMeters(UpgradeKind.SpeedBoost));
            events.RaisePopup("Speed boost!");
        }

        /// <summary>The revive's golden shield: a speed boost of the given length (no pick-up, no popup).</summary>
        public void StartShield(float meters) => BeginBoost(meters);

        void BeginBoost(float meters)
        {
            boostStart = distance;
            boostLength = meters;
            coin.SetBoost(tuning.BoostSpeedMultiplier, tuning.BoostSmashesProps);
            pack.SetSuspended(true);
            cameraRig.SetBoost(true);
            sentBoost = -1f;
            Send(CollectibleKind.SpeedBoost, 1f, ref sentBoost);
        }

        void EndBoost(bool announce)
        {
            boostStart = -1f;
            coin.SetBoost(1f, false);
            pack.SetSuspended(false);
            cameraRig.SetBoost(false);
            events.RaisePowerupChanged(CollectibleKind.SpeedBoost, false, 0f);
            if (announce) events.RaisePopup("Here they come!");
        }

        void StartMagnet()
        {
            magnetStart = distance;
            magnetLength = tuning.MagnetDistance + progression.BonusMeters(UpgradeKind.Magnet);
            field.SetMagnet(true);
            events.RaisePopup("Magnet!");
            sentMagnet = -1f;
            Send(CollectibleKind.Magnet, 1f, ref sentMagnet);
        }

        void EndMagnet()
        {
            magnetStart = -1f;
            field.SetMagnet(false);
            events.RaisePowerupChanged(CollectibleKind.Magnet, false, 0f);
        }

        void Send(CollectibleKind kind, float left, ref float sent)
        {
            if (Mathf.Abs(left - sent) < 0.01f) return;
            sent = left;
            events.RaisePowerupChanged(kind, true, left);
        }
    }
}
