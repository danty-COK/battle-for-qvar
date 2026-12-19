using System;
using System.Collections;
using System.Collections.Generic;
using Qvar.Core;
using Terrain = Qvar.Core.Terrain;
using UnityEngine;

namespace Qvar.Game
{
    /// <summary>Zobrazení jedné jednotky: animace, otočení, ukazatel zdraví, pohyb a smrt.</summary>
    public class UnitView : MonoBehaviour
    {
        public Unit Unit { get; private set; }
        public int DisplayHp;   // HP, které právě ukazujeme (během animace souboje se liší od skutečných)

        private UnitArt _art;
        private SpriteRenderer _sr;
        private SpriteRenderer _barBg, _barFill, _sideMark;
        private Sprite[] _anim;
        private float _fps;
        private float _frameTime;
        private int _frame;
        private bool _looping = true;
        private int _hitFrame = -1;
        private Action _onHit, _onDone;
        private Color _baseTint = Color.white;
        private float _flash;

        private const float BarWidth = 0.6f;

        public static UnitView Create(Unit unit, Transform parent, Color sideColor)
        {
            var go = new GameObject($"Unit {unit.Name} #{unit.Id}");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<UnitView>();
            v.Init(unit, sideColor);
            return v;
        }

        private void Init(Unit unit, Color sideColor)
        {
            Unit = unit;
            DisplayHp = unit.Hp;
            _art = ArtLibrary.Unit(unit.Type, unit.Side);
            transform.localScale = Vector3.one * unit.Type.Scale;
            _sr = gameObject.AddComponent<SpriteRenderer>();
            if (_art.IsPlaceholder) _baseTint = Color.white;
            _sr.color = _baseTint;

            // AI stojí vpravo, dívá se doleva
            _sr.flipX = unit.Side != 0;

            _barBg = MakeBarPart("HpBg", new Color(0.05f, 0.04f, 0.04f, 0.9f));
            _barFill = MakeBarPart("HpFill", Color.green);
            _sideMark = MakeBarPart("Side", sideColor);
            _barBg.transform.localPosition = new Vector3(-BarWidth / 2f - 0.02f, 0.98f, 0f);
            _barBg.transform.localScale = new Vector3(BarWidth + 0.04f, 0.1f, 1f);
            _barFill.transform.localPosition = new Vector3(-BarWidth / 2f, 0.98f, 0f);
            _sideMark.transform.localPosition = new Vector3(-BarWidth / 2f - 0.02f, 0.915f, 0f);
            _sideMark.transform.localScale = new Vector3(BarWidth + 0.04f, unit.IsLeader ? 0.05f : 0.03f, 1f);

            PlayIdle();
            SnapTo(unit.Position);
            RefreshBar();
        }

        private SpriteRenderer MakeBarPart(string name, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLibrary.White;
            sr.color = c;
            return sr;
        }

        public void SnapTo(HexCoord h)
        {
            transform.position = HexLayout.UnitPosition(h);
            UpdateSorting();
        }

        private void UpdateSorting()
        {
            int order = HexLayout.SortingOrderForY(transform.position.y);
            _sr.sortingOrder = order;
            _barBg.sortingOrder = order + 1000;
            _barFill.sortingOrder = order + 1001;
            _sideMark.sortingOrder = order + 1001;
        }

        public void RefreshBar()
        {
            float pct = Mathf.Clamp01(DisplayHp / (float)Unit.Type.MaxHp);
            _barFill.transform.localScale = new Vector3(BarWidth * pct, 0.06f, 1f);
            _barFill.color = Color.Lerp(new Color(0.7f, 0.12f, 0.08f), new Color(0.35f, 0.65f, 0.25f), pct);
        }

        public void SetDimmed(bool dimmed)
        {
            _baseTint = dimmed ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;
        }

        public void Face(Vector3 targetWorld)
        {
            float dx = targetWorld.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.01f) _sr.flipX = dx < 0;
        }

        // ------------------------------------------------------------------ animace

        private void PlayIdle()
        {
            _anim = _art.Idle;
            _fps = _art.IdleFps;
            _looping = true;
            _hitFrame = -1;
            _frame = UnityEngine.Random.Range(0, _anim.Length); // ať nedýchají všichni naráz
            _frameTime = 0f;
            _sr.sprite = _anim[_frame];
        }

        /// <summary>Přehraje útok; onHit zazní na hitFrame (nebo na začátku střely), onDone na konci.</summary>
        public void PlayAttack(bool ranged, Action onHit, Action onDone)
        {
            _anim = _art.Attack;
            _fps = _art.AttackFps;
            _looping = false;
            _hitFrame = ranged && _art.Projectile != null ? _art.ProjectileFrame : _art.HitFrame;
            _onHit = onHit;
            _onDone = onDone;
            _frame = 0;
            _frameTime = 0f;
            _sr.sprite = _anim[0];
            if (_hitFrame == 0) FireHit();
        }

        public Sprite ProjectileSprite => _art.Projectile;

        private void FireHit()
        {
            var cb = _onHit;
            _onHit = null;
            cb?.Invoke();
        }

        public void Flash() => _flash = 0.25f;

        private void Update()
        {
            if (_anim == null || _anim.Length == 0) return;
            _frameTime += Time.deltaTime;
            float step = 1f / Mathf.Max(1f, _fps);
            while (_frameTime >= step)
            {
                _frameTime -= step;
                _frame++;
                if (_frame >= _anim.Length)
                {
                    if (_looping) _frame = 0;
                    else
                    {
                        FireHit();
                        var done = _onDone;
                        _onDone = null;
                        PlayIdle();
                        done?.Invoke();
                        return;
                    }
                }
                _sr.sprite = _anim[_frame];
                if (!_looping && _frame == _hitFrame) FireHit();
            }

            if (_flash > 0f)
            {
                _flash -= Time.deltaTime;
                _sr.color = Color.Lerp(_baseTint, new Color(1f, 0.3f, 0.25f), Mathf.Clamp01(_flash * 4f));
            }
            else _sr.color = _baseTint;
        }

        // ------------------------------------------------------------------ pohyb a smrt

        public IEnumerator MoveAlong(List<HexCoord> path, float secondsPerHex = 0.14f)
        {
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 from = HexLayout.UnitPosition(path[i - 1]);
                Vector3 to = HexLayout.UnitPosition(path[i]);
                Face(to);
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / secondsPerHex;
                    transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t));
                    UpdateSorting();
                    yield return null;
                }
            }
            if (path.Count > 0) SnapTo(path[path.Count - 1]);
        }

        public IEnumerator Lunge(Vector3 target, float distance = 0.18f)
        {
            Vector3 start = transform.position;
            Vector3 dir = (target - start).normalized * distance;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.18f;
                transform.position = start + dir * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                yield return null;
            }
            transform.position = start;
        }

        public IEnumerator Die()
        {
            float t = 0f;
            var parts = GetComponentsInChildren<SpriteRenderer>();
            while (t < 1f)
            {
                t += Time.deltaTime / 0.6f;
                foreach (var p in parts)
                {
                    var c = p.color;
                    c.a = 1f - t;
                    p.color = c;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
