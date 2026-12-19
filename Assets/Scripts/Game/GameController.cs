using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Qvar.Core;
using Terrain = Qvar.Core.Terrain;
using UnityEngine;

namespace Qvar.Game
{
    /// <summary>
    /// Hlavní řídicí skript prototypu: postaví mapu a jednotky z GameState, zpracuje vstup hráče,
    /// přehraje animace, pustí AI a vykreslí jednoduché rozhraní (IMGUI).
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public int Seed = 0;  // 0 = náhodné

        private GameState _state;
        private SimpleAI _ai;
        private Camera _cam;
        private CameraController _camCtl;
        private Transform _mapRoot, _overlayRoot, _unitRoot;

        private readonly Dictionary<Unit, UnitView> _views = new Dictionary<Unit, UnitView>();
        private readonly Dictionary<HexCoord, SpriteRenderer> _flags = new Dictionary<HexCoord, SpriteRenderer>();
        private readonly List<GameObject> _highlights = new List<GameObject>();
        private readonly List<string> _log = new List<string>();
        private readonly List<FloatingText> _floating = new List<FloatingText>();

        private Unit _selected;
        private Dictionary<HexCoord, Pathfinder.Node> _reach;
        private HexCoord? _hoverHex;
        private bool _busy;

        // potvrzovací okno útoku
        private Unit _attackTarget;
        private HexCoord _attackFrom;

        private static readonly Dictionary<string, Color> FactionColors = new Dictionary<string, Color>
        {
            { "les", new Color(0.42f, 0.55f, 0.25f) },      // mech
            { "koruna", new Color(0.78f, 0.62f, 0.32f) },   // zašlé zlato
            { "zvirata", new Color(0.72f, 0.38f, 0.16f) },  // rezavá srst
            { "folklor", new Color(0.55f, 0.5f, 0.72f) }    // bledá fialová
        };

        // výběr frakcí v úvodní nabídce
        private int _playerFactionIdx = 1;
        private int _aiFactionIdx = 0;
        private int _scenarioIdx = 0;
        private static readonly string[] ScenarioNames = { "Černá voda", "Zkušební údolí" };

        private ScenarioDef BuildScenario()
        {
            if (_scenarioIdx == 0)
            {
                var json = Resources.Load<TextAsset>("Data/cerna_voda");
                if (json != null) return Scenarios.BlackWater(json.text);
                Debug.LogWarning("Chybí Resources/Data/cerna_voda.json, hraju Zkušební údolí.");
            }
            return Scenarios.Valley();
        }
        private bool _inMenu = true;

        private Color SideColor(int side)
        {
            var f = _state?.Sides[side].FactionId;
            if (f != null && FactionColors.TryGetValue(f, out var c))
            {
                // stejná frakce na obou stranách: AI dostane tmavší odstín
                if (side > 0 && _state.Sides[0].FactionId == f) c *= 0.6f;
                c.a = 1f;
                return c;
            }
            return side == 0 ? Color.white : Color.red;
        }

        private class FloatingText
        {
            public string Text;
            public Vector3 World;
            public Color Color;
            public float Age;
        }

        // ================================================================== start

        private void Start()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                _cam = camGo.AddComponent<Camera>();
            }
            _cam.orthographic = true;
            _cam.orthographicSize = 6f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.045f, 0.035f, 0.04f);
            _cam.transform.position = new Vector3(0, 0, -10);
            _camCtl = _cam.GetComponent<CameraController>() ?? _cam.gameObject.AddComponent<CameraController>();

            _inMenu = true;
        }

        private void NewGame()
        {
            Cleanup();
            InitGame();
        }

        private void Cleanup()
        {
            StopAllCoroutines();
            if (_mapRoot != null) Destroy(_mapRoot.gameObject);
            if (_overlayRoot != null) Destroy(_overlayRoot.gameObject);
            if (_unitRoot != null) Destroy(_unitRoot.gameObject);
            _views.Clear();
            _flags.Clear();
            _highlights.Clear();
            _log.Clear();
            _floating.Clear();
            _selected = null;
            _reach = null;
            _attackTarget = null;
            _busy = false;
            _state = null;
        }

        private void InitGame()
        {
            int seed = Seed != 0 ? Seed : Random.Range(1, int.MaxValue);
            var factions = UnitDatabase.Factions;
            _state = PrototypeScenario.Create(seed, factions[_playerFactionIdx].Id, factions[_aiFactionIdx].Id, BuildScenario());
            _inMenu = false;
            _state.Log += AddLog;
            _ai = new SimpleAI(_state, 1);
            AddLog($"{_state.Sides[0].Name} proti {_state.Sides[1].Name}. Zabij nepřátelského vůdce, svého ochraň.");
            AddLog("Vůdce v pevnosti může najímat na volná pole hradu.");

            BuildMap();
            BuildUnits();

            _camCtl.Limits = HexLayout.MapBounds(_state.Map);
            var leader = _state.UnitsOf(0).FirstOrDefault(u => u.IsLeader);
            if (leader != null) _camCtl.CenterOn(HexLayout.HexToWorld(leader.Position));
        }

        private void BuildMap()
        {
            _mapRoot = new GameObject("Map").transform;
            _overlayRoot = new GameObject("Overlays").transform;
            var grid = ArtLibrary.Overlay("grid");

            foreach (var h in _state.Map.AllHexes())
            {
                var go = new GameObject($"Hex {h.Col},{h.Row}");
                go.transform.SetParent(_mapRoot, false);
                go.transform.position = HexLayout.HexToWorld(h);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLibrary.TerrainSprite(_state.Map, h, out var tint);
                sr.color = tint;
                // hexy dole překrývají ty nahoře (přesahy stromů, střech)
                sr.sortingOrder = -1000 + Mathf.RoundToInt(-go.transform.position.y * 4f);

                var g = new GameObject("Grid");
                g.transform.SetParent(go.transform, false);
                var gsr = g.AddComponent<SpriteRenderer>();
                gsr.sprite = grid;
                gsr.sortingOrder = 0;

                if (TerrainRules.IsVillage(_state.Map[h]))
                {
                    var f = new GameObject("Flag");
                    f.transform.SetParent(go.transform, false);
                    f.transform.localPosition = new Vector3(0.38f, 0.12f, 0f);
                    var fsr = f.AddComponent<SpriteRenderer>();
                    fsr.sprite = ArtLibrary.Flag;
                    fsr.sortingOrder = 50;
                    _flags[h] = fsr;
                }
            }
            RefreshFlags();
        }

        private void BuildUnits()
        {
            _unitRoot = new GameObject("Units").transform;
            foreach (var u in _state.Units.Where(u => u.IsAlive))
                _views[u] = UnitView.Create(u, _unitRoot, SideColor(u.Side));
        }

        private void RefreshFlags()
        {
            foreach (var kv in _flags)
            {
                int owner = _state.Map.VillageOwner(kv.Key);
                kv.Value.enabled = owner >= 0;
                if (owner >= 0) kv.Value.color = SideColor(owner);
            }
        }

        private void AddLog(string msg)
        {
            _log.Add(msg);
            if (_log.Count > 7) _log.RemoveAt(0);
        }

        // ================================================================== vstup

        private void Update()
        {
            if (_inMenu || _state == null) return;
            UpdateFloating();

            Vector3 mouseWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
            mouseWorld.z = 0;
            _hoverHex = !MouseOverUi() && HexLayout.WorldToHex(_state.Map, mouseWorld, out var hh) ? hh : (HexCoord?)null;

            if (_busy || _state.Outcome != GameOutcome.InProgress) return;
            if (_state.Current.IsAi) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_attackTarget != null) _attackTarget = null;
                else Deselect();
            }
            if (_attackTarget != null) return; // otevřený dialog útoku

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) EndPlayerTurn();
            if (Input.GetKeyDown(KeyCode.N)) SelectNextUnit();

            if (Input.GetMouseButtonDown(0) && _hoverHex.HasValue) OnClickHex(_hoverHex.Value);
        }

        private void OnClickHex(HexCoord h)
        {
            var clicked = _state.UnitAt(h);

            // výběr vlastní jednotky
            if (clicked != null && clicked.Side == _state.CurrentSide)
            {
                Select(clicked == _selected ? null : clicked);
                return;
            }

            if (_selected == null)
            {
                if (clicked != null) Select(null); // jen info o nepříteli (panel ukazuje hover)
                return;
            }

            // útok na nepřítele
            if (clicked != null && clicked.Side != _selected.Side)
            {
                if (_selected.HasAttacked) return;
                var from = ChooseAttackHex(_selected, clicked);
                if (from.HasValue)
                {
                    _attackTarget = clicked;
                    _attackFrom = from.Value;
                }
                return;
            }

            // pohyb
            if (clicked == null && _reach != null && _reach.ContainsKey(h) && h != _selected.Position)
            {
                StartCoroutine(DoMove(_selected, h));
                return;
            }

            Deselect();
        }

        /// <summary>Hex, ze kterého jednotka zaútočí: aktuální pozice, nebo nejbližší dosažitelný soused cíle k myši.</summary>
        private HexCoord? ChooseAttackHex(Unit attacker, Unit target)
        {
            if (attacker.Position.IsAdjacentTo(target.Position)) return attacker.Position;
            if (_reach == null) return null;

            Vector3 mouse = _cam.ScreenToWorldPoint(Input.mousePosition);
            mouse.z = 0;
            HexCoord? best = null;
            float bestScore = float.MaxValue;
            foreach (var n in target.Position.Neighbors())
            {
                if (!_reach.ContainsKey(n) || _state.UnitAt(n) != null) continue;
                // preferuj hex na straně, kde je myš, pak lepší obranu
                float d = (HexLayout.HexToWorld(n) - mouse).sqrMagnitude;
                float def = TerrainRules.Get(attacker.Type.MoveType, _state.Map[n]).Defense;
                float score = d - def * 0.01f;
                if (score < bestScore) { bestScore = score; best = n; }
            }
            return best;
        }

        private void Select(Unit u)
        {
            _selected = u;
            _reach = u != null ? _state.Reachable(u) : null;
            _attackTarget = null;
            RefreshHighlights();
        }

        private void Deselect() => Select(null);

        private void SelectNextUnit()
        {
            var list = _state.UnitsOf(_state.CurrentSide).Where(u => u.MovesLeft > 0 || !u.HasAttacked).ToList();
            if (list.Count == 0) return;
            int i = _selected != null ? list.IndexOf(_selected) : -1;
            var next = list[(i + 1) % list.Count];
            Select(next);
            _camCtl.CenterOn(HexLayout.HexToWorld(next.Position));
        }

        // ================================================================== zvýraznění

        private void ClearHighlights()
        {
            foreach (var go in _highlights) Destroy(go);
            _highlights.Clear();
        }

        private void AddHighlight(HexCoord h, string overlay, int order)
        {
            var go = new GameObject($"HL {overlay}");
            go.transform.SetParent(_overlayRoot, false);
            go.transform.position = HexLayout.HexToWorld(h);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLibrary.Overlay(overlay);
            sr.sortingOrder = order;
            _highlights.Add(go);
        }

        private void RefreshHighlights()
        {
            ClearHighlights();
            foreach (var kv in _views) kv.Value.SetDimmed(kv.Key.Side == _state.CurrentSide && !_state.Current.IsAi && !kv.Key.CanAct);

            if (_selected == null || !_selected.IsAlive) return;
            AddHighlight(_selected.Position, "select", 20);

            if (_reach != null)
                foreach (var kv in _reach)
                    if (kv.Key != _selected.Position && _state.UnitAt(kv.Key) == null)
                        AddHighlight(kv.Key, "move", 10);

            if (!_selected.HasAttacked)
            {
                foreach (var e in _state.Units.Where(e => e.IsAlive && e.Side != _selected.Side))
                {
                    bool canReach = _selected.Position.IsAdjacentTo(e.Position) ||
                                    (_reach != null && e.Position.Neighbors().Any(n => _reach.ContainsKey(n) && _state.UnitAt(n) == null));
                    if (canReach) AddHighlight(e.Position, "attack", 15);
                }
            }
        }

        // ================================================================== akce

        private IEnumerator DoMove(Unit u, HexCoord target)
        {
            _busy = true;
            ClearHighlights();
            var path = _state.MoveUnit(u, target);
            if (path != null) yield return _views[u].MoveAlong(path);
            RefreshFlags();
            _busy = false;
            if (u.Side == _state.CurrentSide && !_state.Current.IsAi) Select(u.CanAct ? u : null);
        }

        private IEnumerator DoAttack(Unit attacker, Unit defender, HexCoord from, int weapon)
        {
            _busy = true;
            _attackTarget = null;
            ClearHighlights();

            if (from != attacker.Position)
            {
                var path = _state.MoveUnit(attacker, from);
                if (path != null) yield return _views[attacker].MoveAlong(path);
                RefreshFlags();
            }

            var av = _views[attacker];
            var dv = _views[defender];
            av.DisplayHp = attacker.Hp;
            dv.DisplayHp = defender.Hp;

            var result = _state.Attack(attacker, defender, weapon);
            if (result != null) yield return PlayCombat(result, av, dv);

            _busy = false;
            if (_state.Outcome == GameOutcome.InProgress && !_state.Current.IsAi) Select(null);
            else ClearHighlights();
        }

        private IEnumerator PlayCombat(CombatResult r, UnitView av, UnitView dv)
        {
            av.Face(dv.transform.position);
            dv.Face(av.transform.position);
            bool ranged = r.AttackerWeapon.Range == AttackRange.Ranged;

            foreach (var s in r.Strikes)
            {
                var striker = s.ByAttacker ? av : dv;
                var victim = s.ByAttacker ? dv : av;
                bool hitFired = false, done = false;

                striker.PlayAttack(ranged, () => hitFired = true, () => done = true);
                if (!ranged) StartCoroutine(striker.Lunge(victim.transform.position));

                while (!hitFired) yield return null;

                if (ranged && striker.ProjectileSprite != null)
                    yield return FlyProjectile(striker.ProjectileSprite, striker.transform.position, victim.transform.position);

                if (s.Hit)
                {
                    victim.DisplayHp -= s.Damage;
                    victim.RefreshBar();
                    victim.Flash();
                    Float($"-{s.Damage}", victim.transform.position, new Color(0.9f, 0.25f, 0.2f));
                }
                else Float("minul", victim.transform.position, new Color(0.7f, 0.7f, 0.65f));

                while (!done) yield return null;
                yield return new WaitForSeconds(0.08f);
                if (s.Killed) break;
            }

            foreach (var v in new[] { av, dv })
            {
                if (!v.Unit.IsAlive)
                {
                    _views.Remove(v.Unit);
                    yield return v.Die();
                }
                else
                {
                    v.DisplayHp = v.Unit.Hp;
                    v.RefreshBar();
                }
            }
        }

        private IEnumerator FlyProjectile(Sprite sprite, Vector3 from, Vector3 to)
        {
            var go = new GameObject("Projectile");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 5000;
            Vector3 a = from + new Vector3(0, 0.45f, 0), b = to + new Vector3(0, 0.45f, 0);
            sr.flipX = b.x < a.x;
            float angle = Mathf.Atan2(b.y - a.y, Mathf.Abs(b.x - a.x)) * Mathf.Rad2Deg * (sr.flipX ? -1f : 1f);
            go.transform.rotation = Quaternion.Euler(0, 0, angle);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.16f;
                go.transform.position = Vector3.Lerp(a, b, t);
                yield return null;
            }
            Destroy(go);
        }

        private void Float(string text, Vector3 world, Color c) =>
            _floating.Add(new FloatingText { Text = text, World = world + new Vector3(0, 1.1f, 0), Color = c });

        private void UpdateFloating()
        {
            for (int i = _floating.Count - 1; i >= 0; i--)
            {
                _floating[i].Age += Time.deltaTime;
                _floating[i].World += new Vector3(0, Time.deltaTime * 0.6f, 0);
                if (_floating[i].Age > 1.1f) _floating.RemoveAt(i);
            }
        }

        // ================================================================== tahy a AI

        private void EndPlayerTurn()
        {
            if (_busy) return;
            Deselect();
            _state.EndTurn();
            RefreshFlags();
            RefreshViewsAfterTurnChange();
            if (_state.Current.IsAi) StartCoroutine(RunAiTurn());
        }

        private void RefreshViewsAfterTurnChange()
        {
            foreach (var kv in _views)
            {
                kv.Value.DisplayHp = kv.Key.Hp; // léčení na začátku tahu
                kv.Value.RefreshBar();
            }
            RefreshHighlights();
        }

        private IEnumerator RunAiTurn()
        {
            _busy = true;
            yield return new WaitForSeconds(0.4f);

            int guard = 0;
            while (_state.Outcome == GameOutcome.InProgress && _state.Current.IsAi && guard++ < 200)
            {
                var action = _ai.NextAction();
                if (action == null)
                {
                    _state.EndTurn();
                    RefreshFlags();
                    RefreshViewsAfterTurnChange();
                    continue;
                }

                if (action.Recruited != null)
                {
                    _views[action.Recruited] = UnitView.Create(action.Recruited, _unitRoot, SideColor(action.Recruited.Side));
                    yield return new WaitForSeconds(0.25f);
                    continue;
                }

                var u = action.Unit;
                UnitView uv;
                if (_views.TryGetValue(u, out uv) && u.IsAlive)
                {
                    if (action.Target != null)
                    {
                        _busy = false; // DoAttack si busy nastaví sám
                        yield return DoAttack(u, action.Target, action.MoveTo, action.WeaponIndex);
                        _busy = true;
                    }
                    else if (action.MoveTo != u.Position)
                    {
                        var path = _state.MoveUnit(u, action.MoveTo);
                        if (path != null) yield return uv.MoveAlong(path, 0.11f);
                        RefreshFlags();
                    }
                    else u.MovesLeft = 0;
                }
                yield return new WaitForSeconds(0.15f);
            }
            _busy = false;
            RefreshHighlights();
        }

        // ================================================================== rozhraní (IMGUI)

        private GUIStyle _panel, _label, _title, _button, _small, _floatStyle;
        private readonly List<Rect> _uiRects = new List<Rect>();
        private float _uiScale = 1f;

        private void InitStyles()
        {
            if (_panel != null) return;
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.07f, 0.055f, 0.055f, 0.92f));
            bg.Apply();
            var btn = new Texture2D(1, 1);
            btn.SetPixel(0, 0, new Color(0.22f, 0.16f, 0.12f, 1f));
            btn.Apply();
            var btnHover = new Texture2D(1, 1);
            btnHover.SetPixel(0, 0, new Color(0.36f, 0.25f, 0.15f, 1f));
            btnHover.Apply();

            Color bone = new Color(0.86f, 0.8f, 0.68f);
            _panel = new GUIStyle(GUI.skin.box) { normal = { background = bg }, padding = new RectOffset(10, 10, 8, 8) };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = bone }, wordWrap = true, richText = true };
            _small = new GUIStyle(_label) { fontSize = 13 };
            _title = new GUIStyle(_label) { fontSize = 19, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.95f, 0.78f, 0.45f) } };
            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                normal = { background = btn, textColor = bone },
                hover = { background = btnHover, textColor = Color.white },
                active = { background = btnHover, textColor = Color.white }
            };
            _floatStyle = new GUIStyle(_label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        private bool MouseOverUi()
        {
            Vector2 m = Input.mousePosition;
            m.y = Screen.height - m.y;
            m /= _uiScale;
            foreach (var r in _uiRects) if (r.Contains(m)) return true;
            return false;
        }

        private void OnGUI()
        {
            InitStyles();
            _uiScale = Mathf.Max(0.75f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_uiScale, _uiScale, 1f));
            float w = Screen.width / _uiScale, h = Screen.height / _uiScale;
            if (Event.current.type == EventType.Layout) _uiRects.Clear();
            if (_inMenu || _state == null)
            {
                DrawMenu(w, h);
                return;
            }

            DrawFloating();
            DrawTopBar(w);
            DrawUnitPanel(h);
            DrawLog(w, h);
            DrawRecruitPanel(w);
            if (_attackTarget != null && _selected != null) DrawAttackDialog(w, h);
            if (_state.Outcome != GameOutcome.InProgress) DrawEndScreen(w, h);
        }

        private Rect Ui(Rect r)
        {
            if (Event.current.type == EventType.Layout) _uiRects.Add(r);
            return r;
        }

        private void DrawFloating()
        {
            foreach (var f in _floating)
            {
                Vector3 sp = _cam.WorldToScreenPoint(f.World);
                var pos = new Vector2(sp.x, Screen.height - sp.y) / _uiScale;
                var c = f.Color;
                c.a = Mathf.Clamp01(1.4f - f.Age);
                _floatStyle.normal.textColor = new Color(0, 0, 0, c.a);
                GUI.Label(new Rect(pos.x - 59, pos.y - 14, 120, 30), f.Text, _floatStyle);
                _floatStyle.normal.textColor = c;
                GUI.Label(new Rect(pos.x - 60, pos.y - 15, 120, 30), f.Text, _floatStyle);
            }
        }

        private void DrawTopBar(float w)
        {
            var r = Ui(new Rect(0, 0, w, 44));
            GUI.Box(r, GUIContent.none, _panel);
            var side = _state.Current;
            var player = _state.Sides[0];
            string who = side.IsAi ? $"<color=#c0392b>{side.Name}</color> táhnou…" : $"Na tahu: <b>{side.Name}</b>";
            GUI.Label(new Rect(14, 10, 900, 28),
                $"Kolo <b>{_state.Turn}</b>/{GameState.TurnLimit}     {who}     " +
                $"Zlato: <b>{player.Gold}</b> (+{_state.Income(0)})     Vesnice: <b>{_state.Map.VillageCount(0)}</b>/{_state.Map.Villages.Count()}",
                _label);

            GUI.enabled = !_busy && !side.IsAi && _state.Outcome == GameOutcome.InProgress;
            if (GUI.Button(Ui(new Rect(w - 190, 6, 180, 32)), "Ukončit tah (Enter)", _button)) EndPlayerTurn();
            GUI.enabled = true;
        }

        private void DrawUnitPanel(float h)
        {
            Unit u = null;
            if (_hoverHex.HasValue) u = _state.UnitAt(_hoverHex.Value);
            if (u == null) u = _selected;

            var r = Ui(new Rect(10, h - 240, 380, 230));
            GUI.Box(r, GUIContent.none, _panel);
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 8, r.width - 24, r.height - 16));

            if (u != null)
            {
                var terrain = _state.Map[u.Position];
                int def = TerrainRules.Get(u.Type.MoveType, terrain).Defense;
                GUILayout.Label(u.Name + (u.IsLeader ? "  (vůdce)" : ""), _title);
                if (u.Name != u.Type.Name) GUILayout.Label($"{u.Type.Name}, úroveň {u.Type.Level}", _small);
                else GUILayout.Label($"Úroveň {u.Type.Level}", _small);
                GUILayout.Label($"HP <b>{u.Hp}</b>/{u.Type.MaxHp}    XP {u.Xp}/{u.Type.MaxXp}    Pohyb {u.MovesLeft}/{u.Type.Moves}", _label);
                GUILayout.Label($"{TerrainRules.DisplayName(terrain)}: obrana {def} %", _small);
                foreach (var a in u.Type.Attacks) GUILayout.Label("• " + a, _small);
                if (u.Type.Abilities != Ability.None) GUILayout.Label("Schopnosti: " + UnitType.AbilityNames(u.Type.Abilities), _small);
                GUILayout.Label($"Odolnost: sečné {u.Type.Resistance(DamageType.Blade)} %, bodné {u.Type.Resistance(DamageType.Pierce)} %, drtivé {u.Type.Resistance(DamageType.Impact)} %", _small);
            }
            else if (_hoverHex.HasValue)
            {
                var t = _state.Map[_hoverHex.Value];
                GUILayout.Label(TerrainRules.DisplayName(t), _title);
                GUILayout.Label($"Pěchota {Stat(MoveType.Foot, t)}   Jízda {Stat(MoveType.Mounted, t)}   Lehcí {Stat(MoveType.Light, t)}", _small);
                GUILayout.Label($"Letci {Stat(MoveType.Flyer, t)}   Obři {Stat(MoveType.Large, t)}   Zvířata {Stat(MoveType.Beast, t)}", _small);
                if (TerrainRules.Vision(t) != 0 || TerrainRules.Conceals(t))
                    GUILayout.Label((TerrainRules.Vision(t) != 0 ? $"Dohled {TerrainRules.Vision(t):+0;-0}. " : "") +
                                    (TerrainRules.Conceals(t) ? "Maskování (připravuje se)." : ""), _small);
                if (TerrainRules.IsVillage(t))
                {
                    int owner = _state.Map.VillageOwner(_hoverHex.Value);
                    GUILayout.Label("+2 zlata za kolo, léčí 8 HP. " +
                                    (owner < 0 ? "Nikomu nepatří." : $"Patří: {_state.Sides[owner].Name}."), _small);
                }
            }
            else
            {
                GUILayout.Label("Battle for Qvar – prototyp", _title);
                GUILayout.Label("Levé tlačítko: výběr, pohyb, útok\nPravé/prostřední tlačítko nebo WASD: posun mapy\nKolečko: zoom   N: další jednotka   Esc: zrušit", _small);
            }
            GUILayout.EndArea();
        }

        private static string Stat(MoveType m, Terrain t)
        {
            var st = TerrainRules.Get(m, t);
            return st.MoveCost >= TerrainStats.Impassable ? "–" : $"{st.MoveCost}/{st.Defense} %";
        }

        private void DrawLog(float w, float h)
        {
            var r = Ui(new Rect(w - 470, h - 180, 460, 170));
            GUI.Box(r, GUIContent.none, _panel);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12));
            foreach (var line in _log) GUILayout.Label(line, _small);
            GUILayout.EndArea();
        }

        private void DrawAttackDialog(float w, float h)
        {
            var a = _selected;
            var d = _attackTarget;
            int n = a.Type.Attacks.Count;
            var r = Ui(new Rect(w / 2 - 300, h / 2 - 90 - n * 40, 600, 150 + n * 80));
            GUI.Box(r, GUIContent.none, _panel);
            GUILayout.BeginArea(new Rect(r.x + 16, r.y + 10, r.width - 32, r.height - 20));
            GUILayout.Label($"{a.Name}  vs  {d.Name}", _title);

            for (int i = 0; i < n; i++)
            {
                var p = Combat.Preview(_state, a, d, i, _attackFrom);
                string counter = p.DefenderWeapon != null
                    ? $"{p.DefenderWeapon.Name} {p.DefenderDamagePerHit}×{p.DefenderWeapon.Strikes}, zásah {p.DefenderHitChance} %"
                    : "<i>bez odvety</i>";
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                GUILayout.Label($"<b>{p.AttackerWeapon.Name}</b> {p.AttackerDamagePerHit}×{p.AttackerWeapon.Strikes}, zásah {p.AttackerHitChance} %   vs   {counter}", _label);
                GUILayout.Label($"Očekávané HP: ty {p.ExpectedAttackerHp:0} ({p.AttackerDeathChance:P0} smrt), nepřítel {p.ExpectedDefenderHp:0} ({p.DefenderDeathChance:P0} smrt)", _small);
                GUILayout.EndVertical();
                if (GUILayout.Button("Útok", _button, GUILayout.Width(90), GUILayout.Height(44)))
                    StartCoroutine(DoAttack(a, d, _attackFrom, i));
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Zrušit (Esc)", _button, GUILayout.Height(32))) _attackTarget = null;
            GUILayout.EndArea();
        }

        private void DrawMenu(float w, float h)
        {
            var r = new Rect(w / 2 - 430, h / 2 - 320, 860, 640);
            GUI.Box(r, GUIContent.none, _panel);
            GUILayout.BeginArea(new Rect(r.x + 24, r.y + 16, r.width - 48, r.height - 32));
            GUILayout.Label("Battle for Qvar", _title);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            _playerFactionIdx = FactionColumn("Tvoje frakce", _playerFactionIdx);
            GUILayout.Space(24);
            _aiFactionIdx = FactionColumn("Nepřítel (AI)", _aiFactionIdx);
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mapa:", _label, GUILayout.Width(70));
            for (int i = 0; i < ScenarioNames.Length; i++)
                if (GUILayout.Button((i == _scenarioIdx ? "» " : "   ") + ScenarioNames[i], _button, GUILayout.Height(34)))
                    _scenarioIdx = i;
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            if (GUILayout.Button("Do boje", _button, GUILayout.Height(44))) NewGame();
            GUILayout.EndArea();
        }

        private int FactionColumn(string title, int selected)
        {
            var factions = UnitDatabase.Factions;
            GUILayout.BeginVertical(GUILayout.Width(390));
            GUILayout.Label(title, _label);
            for (int i = 0; i < factions.Count; i++)
            {
                var f = factions[i];
                string mark = i == selected ? "» " : "   ";
                if (GUILayout.Button(mark + f.Name, _button, GUILayout.Height(34))) selected = i;
            }
            var sel = factions[selected];
            GUILayout.Space(6);
            GUILayout.Label(sel.Description, _small);
            GUILayout.Label("Vůdce: " + UnitDatabase.Get(sel.LeaderId).Name, _small);
            GUILayout.Label("Rekruti: " + string.Join(", ", sel.Recruits.Select(id =>
                $"{UnitDatabase.Get(id).Name} ({UnitDatabase.Get(id).Cost})")), _small);
            GUILayout.EndVertical();
            return selected;
        }

        private void DrawRecruitPanel(float w)
        {
            var side = _state.Current;
            if (side.IsAi || _busy || _state.Outcome != GameOutcome.InProgress) return;
            if (_state.CastleArea(side.Index).Count == 0) return; // vůdce není v pevnosti

            var recruits = side.Faction.Recruits;
            var r = Ui(new Rect(w - 310, 54, 300, 52 + recruits.Count * 46));
            GUI.Box(r, GUIContent.none, _panel);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16));
            GUILayout.Label($"Najmout (volná pole: {_state.FreeRecruitHexes(side.Index).Count})", _label);
            foreach (var id in recruits)
            {
                var t = UnitDatabase.Get(id);
                GUI.enabled = _state.CanRecruit(side.Index, id);
                if (GUILayout.Button($"{t.Name} – {t.Cost} zl.", _button, GUILayout.Height(38)))
                {
                    var u = _state.Recruit(side.Index, id, PreferredRecruitHex(side.Index));
                    if (u != null)
                    {
                        _views[u] = UnitView.Create(u, _unitRoot, SideColor(u.Side));
                        RefreshHighlights();
                    }
                }
                GUI.enabled = true;
            }
            GUILayout.EndArea();
        }

        /// <summary>Volné pole hradu pod myší, jinak nejbližší k nepříteli.</summary>
        private HexCoord? PreferredRecruitHex(int side)
        {
            var free = _state.FreeRecruitHexes(side);
            if (free.Count == 0) return null;
            var enemies = _state.Units.Where(e => e.IsAlive && e.Side != side).Select(e => e.Position).ToList();
            return free.OrderBy(h => enemies.Count == 0 ? 0 : enemies.Min(e => e.DistanceTo(h))).First();
        }

        private void DrawEndScreen(float w, float h)
        {
            var r = Ui(new Rect(w / 2 - 220, h / 2 - 90, 440, 180));
            GUI.Box(r, GUIContent.none, _panel);
            bool win = _state.Outcome == GameOutcome.Victory;
            GUI.Label(new Rect(r.x + 20, r.y + 20, r.width - 40, 40), win ? "Vítězství" : "Porážka", _title);
            GUI.Label(new Rect(r.x + 20, r.y + 60, r.width - 40, 50),
                win ? $"{_state.Sides[1].Name} ztratili vůdce. Pole patří tobě."
                    : $"Tvůj vůdce padl. {_state.Sides[0].Name} ztrácí velení.", _label);
            if (GUI.Button(new Rect(r.x + 20, r.y + 120, (r.width - 50) / 2, 40), "Znovu", _button)) NewGame();
            if (GUI.Button(new Rect(r.x + 30 + (r.width - 50) / 2, r.y + 120, (r.width - 50) / 2, 40), "Volba frakcí", _button))
            {
                Cleanup();
                _inMenu = true;
            }
        }
    }
}
