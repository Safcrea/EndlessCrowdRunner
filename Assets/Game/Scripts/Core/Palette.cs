using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Colours sampled from the low-poly pastel sunset key art.</summary>
    public static class Palette
    {
        // Sky and atmosphere
        public static readonly Color SkyTop = Hex("F79098");
        public static readonly Color SkyHorizon = Hex("FDAA8E");
        public static readonly Color SkyBottom = Hex("E7A3B0");
        public static readonly Color Sun = Hex("FDE9A3");
        public static readonly Color Fog = Hex("EBA8AE");
        public static readonly Color MountainNear = Hex("8466A6");
        public static readonly Color MountainMid = Hex("9C7CB6");
        public static readonly Color MountainFar = Hex("B796C4");
        public static readonly Color Cloud = Hex("FFD2AE");

        // Ground
        public static readonly Color GrassB = Hex("64A088");

        // Props
        public static readonly Color Fence = Hex("A97252");
        public static readonly Color Bark = Hex("82574D");
        public static readonly Color CutFace = Hex("E89056");
        public static readonly Color Hay = Hex("EC9E4D");
        public static readonly Color HayRing = Hex("F6B562");
        public static readonly Color HayCore = Hex("D98A3F");
        public static readonly Color Boulder = Hex("9882A0");
        public static readonly Color Flower = Hex("F48594");
        public static readonly Color Leaf = Hex("6FA35A");
        public static readonly Color Bush = Hex("5E9A5C");

        // The coin
        public static readonly Color CoinFace = Hex("F4A638");
        public static readonly Color CoinRim = Hex("E99032");
        public static readonly Color CoinStar = Hex("FFF0B0");

        // Runners
        public static readonly Color Skin = Hex("F2B98E");
        public static readonly Color Pants = Hex("3B3A4A");
        public static readonly Color Shoe = Hex("ECE6DC");
        public static readonly Color[] Hair = { Hex("7A4A30"), Hex("3A2A22"), Hex("C98A3E") };
        public static readonly Color[] Shirts =
        {
            Hex("3A6ABE"), // player blue
            Hex("D9473F"), // red
            Hex("5FA03A"), // green
            Hex("F2C12E"), // yellow
            Hex("8A4FC0"), // purple
            Hex("2E2E36"), // black
        };

        // VFX and HUD
        public static readonly Color Dust = Hex("F3E3C3");
        public static readonly Color Petal = Hex("F7A1B5");
        public static readonly Color PetalPeach = Hex("FFC59A");
        public static readonly Color HudText = Hex("104651");
        public static readonly Color HudButton = Hex("144A53");
        public static readonly Color HudAccent = Hex("F27A2E");

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }
    }
}
