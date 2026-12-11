using UnityEngine;
using UnityEngine.UI;

namespace EndlessCrowd
{
    /// <summary>
    /// Little reactions over the chasers' heads: a "!" while one crouches to dive (the warning, made readable),
    /// a grawlix bubble ("#@!") when one trips, and dizzy stars circling while it's down. One pre-built slot per
    /// chaser slot, drawn on its own screen-space canvas; runs after the camera so the bubbles stick to the heads.
    /// Active only during a run and the catch.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class ChaserReactionsView : MonoBehaviour
    {
        const float CurseSeconds = 1.05f;

        [SerializeField] RunEvents events;
        [SerializeField] ChaserPack pack;
        [SerializeField] Camera worldCamera;
        [SerializeField] RectTransform canvasRect;
        [Tooltip("Per chaser slot (same index as the pack).")]
        [SerializeField] RectTransform[] alerts = new RectTransform[0];
        [SerializeField] RectTransform[] curses = new RectTransform[0];
        [SerializeField] Text[] curseTexts = new Text[0];
        [Tooltip("Per chaser slot: a holder whose children are the circling stars.")]
        [SerializeField] RectTransform[] stars = new RectTransform[0];
        [SerializeField] string[] grawlixes = { "#@!", "$%&!", "@#*!", "Oof!", "Argh!", "&%#!" };
        [Tooltip("Size at this camera distance (m); nearer is bigger, further smaller.")]
        [SerializeField] float referenceDepth = 21f;

        float[] alertAge, curseAge;
        int nextWord;
        bool showing;

        void Awake()
        {
            alertAge = new float[alerts.Length];
            curseAge = new float[curses.Length];
            for (int i = 0; i < curseAge.Length; i++) curseAge[i] = CurseSeconds;
            HideAll();
            pack.ChaserTumbled += OnTumbled;
            events.StateChanged += OnStateChanged;
            enabled = false;
        }

        void OnDestroy()
        {
            pack.ChaserTumbled -= OnTumbled;
            events.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(GameState state)
        {
            showing = state == GameState.Running || state == GameState.Catching;
            if (showing) enabled = true;
            else
            {
                HideAll();
                enabled = false;
            }
        }

        void OnTumbled(Runner runner)
        {
            for (int i = 0; i < pack.ActiveCount && i < curseAge.Length; i++)
            {
                if (pack[i] != runner) continue;
                curseAge[i] = 0f;
                curseTexts[i].text = grawlixes[nextWord++ % grawlixes.Length];
                return;
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            float time = Time.time;
            for (int i = 0; i < alerts.Length; i++)
            {
                if (i >= pack.ActiveCount)
                {
                    Show(alerts[i], false);
                    Show(curses[i], false);
                    Show(stars[i], false);
                    continue;
                }
                var runner = pack[i];
                Vector3 feet = runner.transform.position;
                Vector3 pelvis = runner.Body.Pelvis.position;

                // "!" over the head during the dive crouch, popping in.
                bool alert = runner.Windup;
                alertAge[i] = alert ? alertAge[i] + Time.unscaledDeltaTime : 0f;
                if (Place(alerts[i], alert, feet + Vector3.up * 2.2f, out float scale))
                {
                    float pop = alertAge[i] < 0.12f ? Mathf.Lerp(0.3f, 1.35f, alertAge[i] / 0.12f)
                        : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((alertAge[i] - 0.12f) / 0.1f));
                    float s = scale * pop;
                    alerts[i].localScale = new Vector3(s, s, 1f);
                }

                // Grawlix bubble when it trips, rising and fading.
                curseAge[i] += dt;
                float k = curseAge[i] / CurseSeconds;
                bool cursing = k < 1f && runner.State == RunnerState.Tumbling;
                if (Place(curses[i], cursing, pelvis + Vector3.up * (1.25f + 0.5f * Mathf.Sqrt(k)), out scale))
                {
                    float pop = k < 0.1f ? Mathf.Lerp(0.4f, 1.2f, k / 0.1f) : Mathf.Lerp(1.2f, 1f, Mathf.Clamp01((k - 0.1f) * 6f));
                    float s = scale * pop * (k > 0.8f ? 1f - (k - 0.8f) * 2.5f : 1f);
                    curses[i].localScale = new Vector3(s, s, 1f);
                }

                // Dizzy stars while it's down (after a trip, or once a missed dive has landed).
                bool dizzy = runner.State == RunnerState.Tumbling && (!runner.IsDiving || runner.DiveAge > 0.6f);
                if (Place(stars[i], dizzy, pelvis + Vector3.up * 0.75f, out scale))
                {
                    stars[i].localScale = new Vector3(scale, scale, 1f);
                    int count = stars[i].childCount;
                    for (int c = 0; c < count; c++)
                    {
                        float a = time * 5.5f + c * Mathf.PI * 2f / count;
                        var star = (RectTransform)stars[i].GetChild(c);
                        star.anchoredPosition = new Vector2(Mathf.Cos(a) * 46f, Mathf.Sin(a) * 14f);
                        float depth = 0.8f + 0.25f * Mathf.Sin(a); // the far side of the circle is smaller
                        star.localScale = new Vector3(depth, depth, 1f);
                    }
                }
            }
        }

        /// <summary>Shows and positions one element over a world point; false when it is hidden or off screen.</summary>
        bool Place(RectTransform element, bool visible, Vector3 world, out float scale)
        {
            scale = 1f;
            if (!visible)
            {
                Show(element, false);
                return false;
            }
            var screen = worldCamera.WorldToScreenPoint(world);
            if (screen.z <= 0.5f)
            {
                Show(element, false);
                return false;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
            element.anchoredPosition = local;
            scale = Mathf.Clamp(referenceDepth / screen.z, 0.55f, 1.3f);
            Show(element, true);
            return true;
        }

        static void Show(RectTransform element, bool on)
        {
            if (element.gameObject.activeSelf != on) element.gameObject.SetActive(on);
        }

        void HideAll()
        {
            for (int i = 0; i < alerts.Length; i++)
            {
                Show(alerts[i], false);
                Show(curses[i], false);
                Show(stars[i], false);
            }
        }
    }
}
