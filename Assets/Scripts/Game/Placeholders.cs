using Qvar.Core;
using Terrain = Qvar.Core.Terrain;
using UnityEngine;

namespace Qvar.Game
{
    /// <summary>Generované náhradní sprity pro terény a jednotky, ke kterým zatím chybí grafika.</summary>
    public static class Placeholders
    {
        private const int HexW = 96, HexH = 84;

        // tmavá paleta ve stylu Darkest Dungeon
        private static readonly Color Outline = new Color32(14, 11, 12, 255);

        private static bool InsideHex(int x, int y, float inset = 0f)
        {
            // flat-top hex 96×84: vrcholy (0,42) (24,0) (72,0) (96,42) (72,84) (24,84)
            float cx = HexW / 2f, cy = HexH / 2f;
            float dx = Mathf.Abs(x + 0.5f - cx), dy = Mathf.Abs(y + 0.5f - cy);
            float halfW = HexW / 2f - inset, halfH = HexH / 2f - inset;
            if (dy > halfH) return false;
            // šikmá hrana: z (24,0) do (0,42) → dx ≤ halfW - (dy/halfH)*24
            return dx <= halfW - dy / halfH * 24f;
        }

        private static Color TerrainColor(Terrain t)
        {
            switch (t)
            {
                case Terrain.Woods: return new Color32(46, 60, 36, 255);
                case Terrain.Pine: return new Color32(30, 46, 36, 255);
                case Terrain.Forest: return new Color32(24, 36, 26, 255);
                case Terrain.Hills: return new Color32(78, 68, 48, 255);
                case Terrain.Mountains: return new Color32(70, 68, 72, 255);
                case Terrain.Swamp: return new Color32(44, 56, 40, 255);
                case Terrain.Shallow: case Terrain.Ford: return new Color32(34, 52, 66, 255);
                case Terrain.Deep: return new Color32(20, 30, 48, 255);
                case Terrain.Bridge: return new Color32(84, 64, 44, 255);
                case Terrain.Village: return new Color32(90, 66, 44, 255);
                case Terrain.Castle: return new Color32(74, 70, 66, 255);
                case Terrain.Keep: return new Color32(58, 54, 52, 255);
                case Terrain.Ruins: return new Color32(66, 66, 60, 255);
                case Terrain.Cave: return new Color32(30, 26, 26, 255);
                case Terrain.Road: return new Color32(92, 78, 56, 255);
                case Terrain.Steppe: return new Color32(110, 92, 52, 255);
                default: return new Color32(58, 70, 42, 255);
            }
        }

        public static Sprite Hex(Terrain t)
        {
            var tex = NewTex(HexW, HexH);
            var baseCol = TerrainColor(t);
            var rnd = new System.Random((int)t * 31 + 7);
            for (int y = 0; y < HexH; y++)
                for (int x = 0; x < HexW; x++)
                {
                    if (!InsideHex(x, y)) { tex.SetPixel(x, y, Color.clear); continue; }
                    float n = (float)rnd.NextDouble() * 0.08f - 0.04f;
                    var c = new Color(baseCol.r + n, baseCol.g + n, baseCol.b + n, 1f);
                    if ((t == Terrain.Castle || t == Terrain.Keep) && (y % 8 == 0 || (x + (y / 8 % 2) * 6) % 12 == 0))
                        c *= 0.7f; // zdivo
                    if (!InsideHex(x, y, 2f)) c = Outline;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return ArtLibrary.MakeSprite(tex, new Rect(0, 0, HexW, HexH), new Vector2(0.5f, 0.5f));
        }

        public static Sprite HexOverlay(string name)
        {
            Color c;
            bool fill;
            switch (name)
            {
                case "select": c = new Color(0.95f, 0.8f, 0.45f, 0.9f); fill = false; break;
                case "move": c = new Color(0.9f, 0.85f, 0.7f, 0.22f); fill = true; break;
                case "attack": c = new Color(0.75f, 0.12f, 0.1f, 0.45f); fill = true; break;
                case "fog": c = new Color(0f, 0f, 0f, 0.5f); fill = true; break;
                default: c = new Color(0f, 0f, 0f, 0.25f); fill = false; break;
            }
            var tex = NewTex(HexW, HexH);
            for (int y = 0; y < HexH; y++)
                for (int x = 0; x < HexW; x++)
                {
                    bool inside = InsideHex(x, y);
                    bool edge = inside && !InsideHex(x, y, 2f);
                    tex.SetPixel(x, y, inside && (fill || edge) ? c : Color.clear);
                }
            tex.Apply();
            return ArtLibrary.MakeSprite(tex, new Rect(0, 0, HexW, HexH), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Jednoduchá postava 64×64 v barvě strany: 4 snímky idle, 6 snímků útoku.</summary>
        public static UnitArt Unit(UnitType type, int side)
        {
            Color body = side == 0 ? new Color32(70, 82, 110, 255) : new Color32(110, 52, 44, 255);
            Color skin = new Color32(176, 150, 120, 255);
            Color steel = new Color32(150, 150, 158, 255);
            var idle = new Sprite[4];
            for (int i = 0; i < 4; i++) idle[i] = Figure(body, skin, steel, i == 1 || i == 2 ? 1 : 0, 0);
            var attack = new Sprite[6];
            int[] lunge = { 0, -2, 4, 8, 4, 0 };
            for (int i = 0; i < 6; i++) attack[i] = Figure(body, skin, steel, 0, lunge[i]);
            return new UnitArt { Idle = idle, Attack = attack, HitFrame = 3, IsPlaceholder = true };
        }

        private static Sprite Figure(Color body, Color skin, Color steel, int bob, int lunge)
        {
            var tex = NewTex(64, 64);
            Clear(tex);
            int ox = 32 + lunge;
            // nohy (pivot je v y = 8)
            Rect(tex, ox - 6, 8, 4, 12, Outline);
            Rect(tex, ox + 2, 8, 4, 12, Outline);
            // tělo
            Rect(tex, ox - 9, 20 - bob, 18, 18, Outline);
            Rect(tex, ox - 8, 21 - bob, 16, 16, body);
            // hlava
            Rect(tex, ox - 5, 38 - bob, 10, 10, Outline);
            Rect(tex, ox - 4, 39 - bob, 8, 8, skin);
            // zbraň
            Rect(tex, ox + 9, 24 - bob, 3, 22, steel);
            tex.Apply();
            return ArtLibrary.MakeSprite(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.125f));
        }

        public static Sprite Flag()
        {
            var tex = NewTex(12, 18);
            Clear(tex);
            Rect(tex, 0, 0, 2, 18, new Color32(40, 30, 24, 255));     // žerď
            Rect(tex, 2, 9, 10, 8, Color.white);                     // látka (barví se tintem)
            Rect(tex, 2, 9, 10, 1, new Color(0.8f, 0.8f, 0.8f, 1f));
            tex.Apply();
            return ArtLibrary.MakeSprite(tex, new Rect(0, 0, 12, 18), new Vector2(0.1f, 0f));
        }

        private static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };

        private static void Clear(Texture2D tex)
        {
            var px = new Color[tex.width * tex.height];
            tex.SetPixels(px);
        }

        private static void Rect(Texture2D tex, int x, int y, int w, int h, Color c)
        {
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                    if (xx >= 0 && yy >= 0 && xx < tex.width && yy < tex.height) tex.SetPixel(xx, yy, c);
        }
    }
}
