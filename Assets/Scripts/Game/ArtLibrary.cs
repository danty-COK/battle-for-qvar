using System;
using System.Collections.Generic;
using System.Linq;
using Qvar.Core;
using Terrain = Qvar.Core.Terrain;
using UnityEngine;

namespace Qvar.Game
{
    [Serializable]
    public class AnimMeta
    {
        public string file;
        public int frames;
        public float fps;
        public bool loop;
        public int hitFrame;
    }

    [Serializable]
    public class AnimSet
    {
        public AnimMeta idle;
        public AnimMeta attack;
    }

    [Serializable]
    public class ProjectileMeta
    {
        public string file;
        public int width;
        public int height;
        public float[] pivot;
        public int spawnFrame;
    }

    [Serializable]
    public class UnitArtMeta
    {
        public string unit;
        public int frameWidth = 64;
        public int frameHeight = 64;
        public float pixelsPerUnit = 64;
        public float[] pivot;
        public AnimSet animations;
        public ProjectileMeta projectile;
    }

    /// <summary>Hotové sprity jedné jednotky.</summary>
    public class UnitArt
    {
        public Sprite[] Idle;
        public float IdleFps = 6;
        public Sprite[] Attack;
        public float AttackFps = 12;
        public int HitFrame = 3;
        public Sprite Projectile;
        public int ProjectileFrame = 3;
        public bool IsPlaceholder;
    }

    /// <summary>
    /// Načítá grafiku z Resources/Art (struktura z vizuálního vlákna, viz art README).
    /// Co chybí, nahradí vygenerovaným placeholderem, takže hra běží i bez assetů.
    /// </summary>
    public static class ArtLibrary
    {
        private const string Root = "Art/";
        private static readonly Dictionary<string, Sprite[]> TerrainCache = new Dictionary<string, Sprite[]>();
        private static readonly Dictionary<string, Sprite> OverlayCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, UnitArt> UnitCache = new Dictionary<string, UnitArt>();
        private static Sprite _white;
        private static Sprite _flag;

        // ------------------------------------------------------------------ terén

        private static readonly Dictionary<Terrain, string> TerrainKeys = new Dictionary<Terrain, string>();

        /// <summary>
        /// Dílek terénu z Terrain_v6 (hex_&lt;id&gt;_&lt;0-3&gt;.png, 96×96, rozteč 72/84).
        /// Má-li pole vlastní kresbu (budova základny, např. LA_keep_0), použije se ta.
        /// </summary>
        public static Sprite TerrainSprite(GameMap map, HexCoord h, out Color tint)
        {
            tint = Color.white;
            var t = map[h];
            string art = map.Art(h);
            if (!string.IsNullOrEmpty(art))
            {
                var special = LoadTerrainFile("hex_" + art);
                if (special != null) return special;
            }

            if (!TerrainKeys.TryGetValue(t, out var key))
            {
                key = TerrainRules.ById.FirstOrDefault(kv => kv.Value == t).Key ?? "meadow";
                if (t == Terrain.Keep) key = "castle";
                TerrainKeys[t] = key;
            }
            if (t == Terrain.Keep) tint = new Color(0.85f, 0.8f, 0.75f);
            // samostatné dílky "deep" jsou ve zdroji v6 skoro černé (řeku kreslí až ground.cjs jako souvislou vrstvu),
            // proto zatím ztmavená mělká řeka
            if (t == Terrain.Deep) { key = "shallow"; tint = new Color(0.5f, 0.62f, 0.85f); }

            if (!TerrainCache.TryGetValue(key, out var variants))
            {
                var list = new List<Sprite>();
                for (int i = 0; i <= 3; i++)
                {
                    var s = LoadTerrainFile($"hex_{key}_{i}");
                    if (s != null) list.Add(s);
                }
                if (list.Count == 0) list.Add(Placeholders.Hex(t));
                variants = list.ToArray();
                TerrainCache[key] = variants;
            }
            int v = map.Variant(h);
            int idx = v >= 0 ? v % variants.Length : Mathf.Abs(h.Col * 7 + h.Row * 13) % variants.Length;
            return variants[idx];
        }

        private static readonly Dictionary<string, Sprite> FileCache = new Dictionary<string, Sprite>();

        private static Sprite LoadTerrainFile(string name)
        {
            if (FileCache.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>($"{Root}Terrain_v6/{name}");
            s = tex != null ? MakeSprite(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
            FileCache[name] = s;
            return s;
        }

        /// <summary>Overlay: grid, select, move, attack, fog.</summary>
        public static Sprite Overlay(string name)
        {
            if (OverlayCache.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>($"{Root}Terrain/hex_overlay_{name}");
            s = tex != null
                ? MakeSprite(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f))
                : Placeholders.HexOverlay(name);
            OverlayCache[name] = s;
            return s;
        }

        // ------------------------------------------------------------------ jednotky

        public static UnitArt Unit(UnitType type, int side)
        {
            string key = type.ArtId + "#" + side;
            if (UnitCache.TryGetValue(key, out var art)) return art;

            art = LoadUnit(type.ArtId) ?? Placeholders.Unit(type, side);
            UnitCache[key] = art;
            return art;
        }

        private static UnitArt LoadUnit(string id)
        {
            string dir = $"{Root}Units/{id}/";
            var json = Resources.Load<TextAsset>(dir + id);
            UnitArtMeta meta = json != null ? JsonUtility.FromJson<UnitArtMeta>(json.text) : null;

            var idleTex = Resources.Load<Texture2D>(dir + id + "_idle");
            if (idleTex == null) return null;
            var attackTex = Resources.Load<Texture2D>(dir + id + "_attack");

            int fw = meta?.frameWidth > 0 ? meta.frameWidth : 64;
            int fh = meta?.frameHeight > 0 ? meta.frameHeight : 64;
            var pivot = meta?.pivot != null && meta.pivot.Length == 2
                ? new Vector2(meta.pivot[0], meta.pivot[1])
                : new Vector2(0.5f, 0.125f);

            var art = new UnitArt
            {
                Idle = Slice(idleTex, fw, fh, pivot),
                Attack = attackTex != null ? Slice(attackTex, fw, fh, pivot) : null
            };
            if (meta?.animations?.idle != null && meta.animations.idle.fps > 0) art.IdleFps = meta.animations.idle.fps;
            if (meta?.animations?.attack != null)
            {
                if (meta.animations.attack.fps > 0) art.AttackFps = meta.animations.attack.fps;
                art.HitFrame = meta.animations.attack.hitFrame;
            }
            if (art.Attack == null) art.Attack = art.Idle;
            art.HitFrame = Mathf.Clamp(art.HitFrame, 0, art.Attack.Length - 1);

            if (meta?.projectile != null && !string.IsNullOrEmpty(meta.projectile.file))
            {
                var ptex = Resources.Load<Texture2D>(dir + System.IO.Path.GetFileNameWithoutExtension(meta.projectile.file));
                if (ptex != null)
                {
                    art.Projectile = MakeSprite(ptex, new Rect(0, 0, ptex.width, ptex.height), new Vector2(0.5f, 0.5f));
                    art.ProjectileFrame = meta.projectile.spawnFrame;
                }
            }
            return art;
        }

        private static Sprite[] Slice(Texture2D tex, int fw, int fh, Vector2 pivot)
        {
            int count = Mathf.Max(1, tex.width / fw);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                frames[i] = MakeSprite(tex, new Rect(i * fw, 0, fw, fh), pivot);
            return frames;
        }

        public static Sprite MakeSprite(Texture2D tex, Rect rect, Vector2 pivot)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, rect, pivot, HexLayout.PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        // ------------------------------------------------------------------ drobnosti

        /// <summary>Bílý 1×1 px sprite pro ukazatele zdraví apod.</summary>
        public static Sprite White
        {
            get
            {
                if (_white != null) return _white;
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
                return _white;
            }
        }

        /// <summary>Praporek vlastníka vesnice (barví se podle strany).</summary>
        public static Sprite Flag
        {
            get
            {
                if (_flag == null) _flag = Placeholders.Flag();
                return _flag;
            }
        }
    }
}
