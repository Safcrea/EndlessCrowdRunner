using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// The shop: power-up upgrades bought with gold coins. Opened from the start screen; its full-screen backdrop
    /// is a button too, so taps inside the shop never start a run.
    /// </summary>
    public sealed class ShopView : MonoBehaviour
    {
        [System.Serializable]
        public struct Row
        {
            public UpgradeKind Kind;
            public Text Level;
            public Text Price;
            public ScreenButton Buy;
            public Image BuyImage;
        }

        [SerializeField] RunEvents events;
        [SerializeField] Progression progression;
        [SerializeField] GameObject panel;
        [SerializeField] ScreenButton openButton;
        [SerializeField] ScreenButton closeButton;
        [SerializeField] Text coinsText;
        [SerializeField] Row[] rows = new Row[0];
        [SerializeField] Color buyColor = new(0.95f, 0.55f, 0.16f);
        [SerializeField] Color lockedColor = new(0.6f, 0.6f, 0.6f);

        void Awake()
        {
            openButton.Clicked += Open;
            closeButton.Clicked += Close;
            progression.Changed += Refresh;
            events.StateChanged += OnStateChanged;
            for (int i = 0; i < rows.Length; i++)
            {
                var kind = rows[i].Kind;
                rows[i].Buy.Clicked += () => Buy(kind);
            }
            panel.SetActive(false);
        }

        void OnDestroy()
        {
            openButton.Clicked -= Open;
            closeButton.Clicked -= Close;
            progression.Changed -= Refresh;
            events.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(GameState state)
        {
            if (state != GameState.Ready) Close();
        }

        void Open()
        {
            Refresh();
            panel.SetActive(true);
        }

        void Close()
        {
            if (panel.activeSelf) panel.SetActive(false);
        }

        void Buy(UpgradeKind kind)
        {
            if (!progression.TryBuy(kind)) events.RaisePopup("Not enough coins");
        }

        void Refresh()
        {
            if (!panel.activeSelf && !openButton.Visible) return;
            coinsText.text = $"{progression.Coins} coins";
            var meta = progression.Meta;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                int level = progression.Level(row.Kind);
                int cost = progression.NextCost(row.Kind);
                float per = row.Kind == UpgradeKind.SpeedBoost ? meta.BoostMetersPerLevel : meta.MagnetMetersPerLevel;
                row.Level.text = $"Level {level}/{meta.MaxUpgradeLevel}   +{level * per:0} m";
                row.Price.text = cost < 0 ? "MAX" : cost.ToString();
                row.BuyImage.color = cost >= 0 && progression.Coins >= cost ? buyColor : lockedColor;
            }
        }
    }
}
