using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EndlessCrowd
{
    /// <summary>
    /// Floating analog stick (touch or mouse) with WASD/arrows for desktop testing. Writes the coin's steering
    /// and reports taps, pause presses and the stick's position as events; it knows nothing about game flow or UI.
    /// </summary>
    public sealed class PlayerInputDriver : MonoBehaviour
    {
        [SerializeField] RollingCoin coin;
        [Tooltip("Presses inside this rect toggle pause instead of starting the stick.")]
        [SerializeField] RectTransform pauseButton;
        [Tooltip("Menu buttons (shop, revive...). A press on a visible one goes to it and starts nothing else.")]
        [SerializeField] ScreenButton[] buttons = new ScreenButton[0];
        [Tooltip("Drag distance for full steering, in pixels on a 1080-wide screen. Short, so the thumb barely moves.")]
        [SerializeField] float stickRadius = 100f;

        bool pressing, stickShown;
        Vector2 origin, shownKnob;

        /// <summary>A press that starts or restarts a run (screen press or Space).</summary>
        public event Action Tapped;
        public event Action PauseRequested;
        /// <summary>A menu button took a press.</summary>
        public event Action ButtonPressed;
        /// <summary>(visible, ring centre, knob centre) in screen pixels; raised only on change.</summary>
        public event Action<bool, Vector2, Vector2> StickChanged;

        public bool SteeringEnabled { get; set; }
        /// <summary>While paused, presses only reach the pause button.</summary>
        public bool Paused { get; set; }

        void Update()
        {
            Vector2 steer = Vector2.zero;
            bool tapped = false;
            var pointer = Pointer.current;
            if (pointer != null)
            {
                var position = pointer.position.ReadValue();
                if (pointer.press.wasPressedThisFrame)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(pauseButton, position, null)) PauseRequested?.Invoke();
                    else if (PressButton(position)) { }
                    else if (!Paused)
                    {
                        pressing = true;
                        origin = position;
                        tapped = true;
                    }
                }

                if (pressing && pointer.press.isPressed && !Paused)
                {
                    float radius = Mathf.Max(18f, Screen.width * stickRadius / 1080f);
                    var displacement = Vector2.ClampMagnitude(position - origin, radius);
                    steer = displacement / radius;
                    ShowStick(true, origin + displacement);
                }
                else if (pressing)
                {
                    pressing = false;
                    ShowStick(false, Vector2.zero);
                }
            }

            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.escapeKey.wasPressedThisFrame) PauseRequested?.Invoke();
                tapped |= keys.spaceKey.wasPressedThisFrame && !Paused;
                float x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f)
                    - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f);
                float y = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1f : 0f)
                    - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1f : 0f);
                if (x != 0f || y != 0f) steer = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
            }

            if (tapped) Tapped?.Invoke();
            coin.Steering = SteeringEnabled && !Paused ? steer : Vector2.zero;
        }

        bool PressButton(Vector2 position)
        {
            // Last first: later buttons are drawn on top.
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                var button = buttons[i];
                if (!button.Visible || !button.Contains(position)) continue;
                button.Press();
                ButtonPressed?.Invoke();
                return true;
            }
            return false;
        }

        void OnDisable()
        {
            pressing = false;
            ShowStick(false, Vector2.zero);
        }

        void ShowStick(bool visible, Vector2 knob)
        {
            if (visible == stickShown && knob == shownKnob) return;
            stickShown = visible;
            shownKnob = knob;
            StickChanged?.Invoke(visible, origin, knob);
        }
    }
}
