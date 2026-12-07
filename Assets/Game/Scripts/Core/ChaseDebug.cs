using UnityEngine;
using UnityEngine.InputSystem;

namespace EndlessCrowd
{
    /// <summary>
    /// Chase telemetry overlay (F3) and pressure history graph (F4). Compiled into the Editor and development
    /// builds only; in release builds the component switches itself off and costs nothing.
    /// </summary>
    public sealed class ChaseDebug : MonoBehaviour
    {
        [SerializeField] ChaseTuning tuning;
        [SerializeField] RunController run;
        [SerializeField] ChasePressureMonitor pressure;
        [SerializeField] ChaserPack pack;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        const int Capacity = 180;
        const float Period = 0.15f;
        readonly ChaseMetrics[] history = new ChaseMetrics[Capacity];
        bool shown, graph;
        int count, next;
        float lastSample = -1f;
        string readout = "Waiting for the run";

        void Awake()
        {
            shown = tuning.ShowDebug;
            graph = tuning.ShowHistory;
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.f3Key.wasPressedThisFrame)
            {
                shown = !shown;
                if (shown && lastSample > 0f) SetReadout(pressure.Metrics);
            }
            if (keys != null && keys.f4Key.wasPressedThisFrame) graph = !graph;
        }

        void LateUpdate()
        {
            var m = pressure.Metrics;
            if (m.Survival <= 0f || (run.State == GameState.Running && m.Survival - lastSample < Period)) return;
            if (lastSample == m.Survival) return;
            history[next] = m;
            next = (next + 1) % Capacity;
            count = Mathf.Min(count + 1, Capacity);
            lastSample = m.Survival;
            if (shown) SetReadout(m);
        }

        void SetReadout(ChaseMetrics m)
        {
            readout =
                $"Coin {m.PlayerSpeed:F1} m/s    Input {m.Throttle:+0.00;-0.00;0.00}\n" +
                $"Fastest {m.FastestSpeed:F1} m/s    Average {m.AverageSpeed:F1} m/s\n" +
                $"Closest {Format(m.NearestGap, "m")}    Mean gap {Format(m.AverageGap, "m")}\n" +
                $"Leader closing {m.ClosingSpeed:+0.0;-0.0;0.0} m/s    ETA {Format(m.TimeToReach, "s")}\n" +
                $"Pace {m.Pace:F3}x    {m.Pressure} pressure\n" +
                $"Active {m.Active}    Disabled {m.Disabled}    Wave {pack.ActiveCount}\n" +
                $"Coin contacts {m.RecentImpacts}    Nearby falls {m.RecentFalls}    Last hit {Format(m.SecondsSinceImpact, "s")}\n" +
                $"{m.Distance:F0} m    {m.Survival:F1} s survived";
        }

        static string Format(float value, string units) => float.IsInfinity(value) ? "-" : $"{value:F1} {units}";

        void OnGUI()
        {
            if (!shown) return;
            float scale = Mathf.Clamp(Screen.width / 415f, 0.70f, 1.35f);
            var old = GUI.matrix;
            var area = Screen.safeArea;
            GUI.matrix = Matrix4x4.TRS(new Vector3(area.xMin + 8f, Screen.height - area.yMax + 8f),
                Quaternion.identity, Vector3.one * scale);
            GUI.Box(new Rect(0, 0, 380, graph ? 292 : 192), GUIContent.none);
            GUI.Label(new Rect(10, 7, 360, 24), "Chase debug   F3 overlay   F4 history");
            GUI.Label(new Rect(10, 31, 360, 160), readout);
            if (graph && Event.current.type == EventType.Repaint)
                DrawGraph(new Rect(12, 210, 356, 68));
            GUI.matrix = old;
        }

        void DrawGraph(Rect area)
        {
            GUI.Box(area, GUIContent.none);
            GUI.Label(new Rect(area.x, area.y - 19, area.width, 19), "Gap 0-30 m (cyan)    Pressure (amber)    Last 27 s");
            var gapColor = new Color(0.3f, 0.9f, 1f);
            var pressureColor = new Color(1f, 0.73f, 0.25f);
            int first = (next - count + Capacity) % Capacity;
            for (int i = 1; i < count; i++)
            {
                var previous = history[(first + i - 1) % Capacity];
                var current = history[(first + i) % Capacity];
                float x0 = area.xMax - (lastSample - previous.Survival) * area.width / (Period * Capacity);
                float x1 = area.xMax - (lastSample - current.Survival) * area.width / (Period * Capacity);
                if (x0 < area.xMin) continue;
                if (!float.IsInfinity(previous.NearestGap) && !float.IsInfinity(current.NearestGap))
                    Line(x0, x1, previous.NearestGap / 30f, current.NearestGap / 30f, area, gapColor);
                Line(x0, x1, (int)previous.Pressure / 3f, (int)current.Pressure / 3f, area, pressureColor);
            }
        }

        static void Line(float x0, float x1, float value0, float value1, Rect area, Color color)
        {
            var point = new Vector2(x0, Mathf.Lerp(area.yMax - 1f, area.yMin + 1f, Mathf.Clamp01(value0)));
            float dy = Mathf.Lerp(area.yMax - 1f, area.yMin + 1f, Mathf.Clamp01(value1)) - point.y;
            float dx = x1 - x0;
            var previousMatrix = GUI.matrix;
            var previousColor = GUI.color;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, point);
            GUI.DrawTexture(new Rect(point.x, point.y, Mathf.Sqrt(dx * dx + dy * dy), 1.5f), Texture2D.whiteTexture);
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }
#else
        void Awake() => enabled = false;
#endif
    }
}
