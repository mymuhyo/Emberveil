using UnityEngine;

namespace Emberveil
{
    /// <summary>
    /// The game's colours. Style: painted sky-isles at golden hour, soft light bands, glowing ember magic.
    /// Mood: low warm sun, cool violet shadows, and a lilac cloud sea below.
    /// </summary>
    public static class Palette
    {
        // World
        public static readonly Color Grass = Hex(0x639B4F), GrassDeep = Hex(0x2F6A57), Path = Hex(0xA08069), PathEdge = Hex(0x6B5148);
        public static readonly Color Stone = Hex(0x8C84A6), Cliff = Hex(0x6B5A7E), CliffDeep = Hex(0x3A3157), Plaza = Hex(0xA39ABB);
        public static readonly Color CloudLight = Hex(0xF0BFB4), CloudMiddle = Hex(0xA685BC), CloudDark = Hex(0x6C5CA3), CloudDeep = Hex(0x322A66), SkyTop = Hex(0x5B5FA8), SkyHorizon = Hex(0xF6C9A4);
        public static readonly Color Sun = Hex(0xFFE2B0), Shade = Hex(0x5F56A0), Rim = Hex(0xFFF0D0);

        // Teams
        public static readonly Color Dawn = Hex(0x35B6E8), Dusk = Hex(0xF0553F), Neutral = Hex(0xE8B64C);

        // Magic and feedback
        public static readonly Color Ember = Hex(0xFF9A3C), Frost = Hex(0x6FD6FF), Bell = Hex(0xFFC93D), Shadow = Hex(0xA45CFF), Gale = Hex(0x52E08F), Cinder = Hex(0xFF5B2E), Night = Hex(0x3B2470);
        public static readonly Color Heal = Hex(0x7BE07A), Gold = Hex(0xFFD35A), Mana = Hex(0x4F8DF5), Danger = Hex(0xFF4B4B);

        // Interface
        public static readonly Color Ink = Hex(0x1D1733), Panel = Hex(0x2C2450), PanelLight = Hex(0x453A78), Text = Hex(0xFBF3E4), TextDim = Hex(0xB9AED6);

        public static Color Team(int team) => team == 0 ? Dawn : team == 1 ? Dusk : Neutral;
        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
}
