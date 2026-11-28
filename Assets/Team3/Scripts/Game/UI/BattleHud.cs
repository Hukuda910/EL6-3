using System;
using System.Collections.Generic;
using System.Text;
using Team3.Battle;
using Team3.Game.Network;
using Team3.Market;
using UnityEngine;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// 戦闘中の HUD と、終了後の結果ランキング。戦闘画面（BattleView）の上に重ねる UI。
    /// プレイヤー端末: 自機の HP・Kill 数、ミニマップ。進行役 PC: 現在の順位と進行ボタン。
    /// </summary>
    public class BattleHud : MonoBehaviour
    {
        private const int FeedLines = 6;
        private const float FeedSeconds = 6f;

        public event Action NewRoundRequested;
        public event Action QuitRequested;

        private bool _isHost;

        private Text _title;
        private Text _countdown;
        private Text _status;
        private Text _feed;
        private Text _board;
        private Image _boardPanel;
        private Text _catchingUp;

        private RectTransform _minimap;
        private Image _minimapZone;
        private readonly List<Image> _dots = new List<Image>();

        private Image _results;
        private Text _resultsTitle;
        private Text _resultsBody;
        private GameObject _hostButtons;
        private Text _resultsFooter;

        private BattleSimulation _bound;
        private int _eventCursor;
        private readonly List<(string text, float time)> _feedItems = new List<(string, float)>();
        private float _boardTimer;

        public static BattleHud Create(Transform parent)
        {
            var root = UIFactory.Rect("BattleHud", parent);
            UIFactory.Stretch(root);
            var hud = root.gameObject.AddComponent<BattleHud>();
            hud.Build(root);
            return hud;
        }

        public void Bind(bool isHost)
        {
            _isHost = isHost;
            UIFactory.SetActive(_boardPanel, isHost);
            UIFactory.SetActive(_minimap, !isHost);
            _hostButtons.SetActive(isHost);
            _bound = null;
        }

        // ---------------------------------------------------------------- build

        private void Build(RectTransform root)
        {
            var shadow = new Color(0, 0, 0, 0.35f);

            var top = UIFactory.Panel("Top", root, shadow);
            top.rectTransform.anchorMin = new Vector2(0, 1);
            top.rectTransform.anchorMax = new Vector2(1, 1);
            top.rectTransform.pivot = new Vector2(0.5f, 1);
            top.rectTransform.sizeDelta = new Vector2(0, 90);
            _title = UIFactory.Label(top.transform, "", 40, TextAnchor.MiddleCenter);
            UIFactory.Stretch(_title.rectTransform);

            _countdown = UIFactory.Label(root, "", 220, TextAnchor.MiddleCenter, Color.white);
            UIFactory.Stretch(_countdown.rectTransform);
            _countdown.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4, -4);

            _catchingUp = UIFactory.Label(root, "Syncing battle...", 36, TextAnchor.MiddleCenter, Color.white);
            _catchingUp.rectTransform.anchorMin = new Vector2(0, 0.5f);
            _catchingUp.rectTransform.anchorMax = new Vector2(1, 0.5f);
            _catchingUp.rectTransform.sizeDelta = new Vector2(0, 80);
            _catchingUp.rectTransform.anchoredPosition = new Vector2(0, -160);
            _catchingUp.gameObject.AddComponent<Outline>();

            _feed = UIFactory.Label(root, "", 28, TextAnchor.UpperLeft, Color.white);
            _feed.rectTransform.anchorMin = new Vector2(0, 1);
            _feed.rectTransform.anchorMax = new Vector2(0, 1);
            _feed.rectTransform.pivot = new Vector2(0, 1);
            _feed.rectTransform.sizeDelta = new Vector2(700, 300);
            _feed.rectTransform.anchoredPosition = new Vector2(20, -100);
            _feed.verticalOverflow = VerticalWrapMode.Overflow;
            _feed.gameObject.AddComponent<Outline>();

            var bottom = UIFactory.Panel("Bottom", root, shadow);
            bottom.rectTransform.anchorMin = new Vector2(0, 0);
            bottom.rectTransform.anchorMax = new Vector2(1, 0);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0);
            bottom.rectTransform.sizeDelta = new Vector2(0, 100);
            _status = UIFactory.Label(bottom.transform, "", 40, TextAnchor.MiddleCenter);
            UIFactory.Stretch(_status.rectTransform);

            // 進行役: 現在の順位
            _boardPanel = UIFactory.Panel("Board", root, new Color(0, 0, 0, 0.45f));
            _boardPanel.rectTransform.anchorMin = new Vector2(1, 1);
            _boardPanel.rectTransform.anchorMax = new Vector2(1, 1);
            _boardPanel.rectTransform.pivot = new Vector2(1, 1);
            _boardPanel.rectTransform.sizeDelta = new Vector2(440, 620);
            _boardPanel.rectTransform.anchoredPosition = new Vector2(-16, -106);
            _board = UIFactory.Label(_boardPanel.transform, "", 26, TextAnchor.UpperLeft);
            UIFactory.Stretch(_board.rectTransform, 14);
            _board.verticalOverflow = VerticalWrapMode.Overflow;

            // プレイヤー: ミニマップ
            var map = UIFactory.Panel("Minimap", root, new Color(0.55f, 0.55f, 0.55f, 0.75f));
            _minimap = map.rectTransform;
            _minimap.anchorMin = new Vector2(1, 0);
            _minimap.anchorMax = new Vector2(1, 0);
            _minimap.pivot = new Vector2(1, 0);
            _minimap.sizeDelta = new Vector2(260, 260);
            _minimap.anchoredPosition = new Vector2(-16, 116);
            _minimap.gameObject.AddComponent<Outline>().effectColor = new Color(0.3f, 0.3f, 0.3f);
            _minimapZone = UIFactory.Panel("Zone", _minimap, new Color(0.85f, 0.86f, 0.87f, 0.9f));

            // 結果
            _results = UIFactory.Panel("Results", root, new Color(0.05f, 0.06f, 0.08f, 0.9f));
            UIFactory.Stretch(_results.rectTransform);
            UIFactory.Vertical(_results.rectTransform, 16, 40);
            _resultsTitle = UIFactory.Size(UIFactory.Label(_results.transform, "", 60, TextAnchor.MiddleCenter), height: 120);
            _resultsBody = UIFactory.ScrollText(_results.transform, 32, out var scrollRoot);
            UIFactory.Size(scrollRoot, flexH: 1);
            _resultsFooter = UIFactory.Size(UIFactory.Label(_results.transform, "", 30, TextAnchor.MiddleCenter, UIFactory.SubTextColor), height: 60);

            var buttons = UIFactory.Rect("HostButtons", _results.transform);
            UIFactory.Size(buttons, height: 100);
            UIFactory.Horizontal(buttons, 20).childForceExpandWidth = true;
            UIFactory.Size(UIFactory.Button(buttons, "NEW ROUND", 34, UIFactory.Accent, () => NewRoundRequested?.Invoke()), flexW: 1);
            UIFactory.Size(UIFactory.Button(buttons, "QUIT", 34, UIFactory.PanelLight, () => QuitRequested?.Invoke()), flexW: 1);
            _hostButtons = buttons.gameObject;
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            var session = BattleSession.Instance;
            var market = MarketSession.Instance;
            var sim = session != null ? session.Simulation : null;
            if (sim == null || market == null || !market.IsSpawned) return;

            if (sim != _bound)
            {
                _bound = sim;
                _eventCursor = 0;
                _feedItems.Clear();
            }

            var phase = market.Phase.Value;
            bool showResults = phase == GamePhase.BattleResult && session.Results != null;
            UIFactory.SetActive(_results, showResults);
            if (showResults)
            {
                RefreshResults(session, sim.Setup.Rule, market.LocalPlayerId);
                return;
            }

            int rate = sim.Setup.TickRate;
            UpdateTitle(sim, rate);

            double countdown = session.CountdownRemaining;
            UIFactory.SetText(_countdown, countdown > 0 ? Math.Ceiling(countdown).ToString("0") : "");
            UIFactory.SetActive(_catchingUp, countdown <= 0 && !session.IsCaughtUp);

            UpdateFeed(sim);
            UpdateStatus(sim, session.LocalTankIndex, rate);
            if (_isHost) UpdateBoard(sim);
            else UpdateMinimap(sim, session.LocalTankIndex);
        }

        private void UpdateTitle(BattleSimulation sim, int rate)
        {
            string time = UIFactory.FormatTime(sim.TicksRemaining / (double)rate);
            string text = sim.Setup.Rule == BattleRule.BattleRoyale
                ? $"BATTLE ROYALE   Alive {sim.AliveCount} / {sim.Tanks.Count}   {time}"
                : $"DEATHMATCH   {time}";
            if (sim.Setup.Rule == BattleRule.BattleRoyale && sim.Tick >= sim.Setup.ShrinkStartTick && sim.ZoneHalfSize < sim.Setup.ArenaHalfSize)
                text += "   <color=#ffcc66>ZONE SHRINKING</color>";
            UIFactory.SetText(_title, text);
        }

        private void UpdateFeed(BattleSimulation sim)
        {
            var events = sim.Events;
            for (; _eventCursor < events.Count; _eventCursor++)
            {
                var e = events[_eventCursor];
                if (e.Type != BattleEventType.Kill) continue;
                string victim = sim.Tanks[e.Victim].Player.Name;
                string text = e.Killer >= 0 && e.Killer != e.Victim
                    ? $"{sim.Tanks[e.Killer].Player.Name} <color=#ff8888>x</color> {victim}"
                    : $"{victim} was eliminated";
                _feedItems.Add((text, Time.unscaledTime));
            }

            // 早送り中に大量に溜まったものは捨てる
            float now = Time.unscaledTime;
            _feedItems.RemoveAll(f => now - f.time > FeedSeconds);
            if (_feedItems.Count > FeedLines) _feedItems.RemoveRange(0, _feedItems.Count - FeedLines);

            var sb = new StringBuilder();
            foreach (var f in _feedItems) sb.AppendLine(f.text);
            UIFactory.SetText(_feed, sb.ToString());
        }

        private void UpdateStatus(BattleSimulation sim, int local, int rate)
        {
            if (local < 0 || local >= sim.Tanks.Count)
            {
                UIFactory.SetText(_status, _isHost ? $"Bullets {sim.BulletCount}" : "Spectating");
                return;
            }

            var t = sim.Tanks[local];
            string stats = $"Kills {t.Kills}" + (sim.Setup.Rule == BattleRule.Deathmatch ? $"   Deaths {t.Deaths}" : "");
            if (t.Alive)
            {
                UIFactory.SetText(_status, $"HP {Mathf.CeilToInt(t.Hp.ToFloat())} / {Mathf.CeilToInt(t.MaxHp.ToFloat())}   {stats}");
            }
            else if (sim.Setup.Rule == BattleRule.Deathmatch)
            {
                float wait = Mathf.Max(0, (t.RespawnTick - sim.Tick) / (float)rate);
                UIFactory.SetText(_status, $"<color=#ff8888>Respawning in {wait:0.0}s</color>   {stats}");
            }
            else
            {
                UIFactory.SetText(_status, $"<color=#ff8888>ELIMINATED</color>  - spectating   {stats}");
            }
        }

        private void UpdateBoard(BattleSimulation sim)
        {
            _boardTimer -= Time.unscaledDeltaTime;
            if (_boardTimer > 0) return;
            _boardTimer = 0.5f;

            var ranking = sim.GetRanking();
            var sb = new StringBuilder("<b>STANDINGS</b>\n");
            for (int i = 0; i < ranking.Count && i < 15; i++)
            {
                var r = ranking[i];
                string extra = sim.Setup.Rule == BattleRule.Deathmatch
                    ? $"K{r.Kills} D{r.Deaths}"
                    : (r.Survived ? $"K{r.Kills}" : $"<color=#999999>out  K{r.Kills}</color>");
                sb.AppendLine($"{r.Rank,2}. {r.Name}  {extra}");
            }
            UIFactory.SetText(_board, sb.ToString());
        }

        private void UpdateMinimap(BattleSimulation sim, int local)
        {
            float arena = sim.Setup.ArenaHalfSize.ToFloat();
            if (arena <= 0) return;
            float size = _minimap.rect.width;
            float scale = size * 0.5f / arena;

            float z = sim.ZoneHalfSize.ToFloat() * scale * 2f;
            _minimapZone.rectTransform.sizeDelta = new Vector2(z, z);

            while (_dots.Count < sim.Tanks.Count)
            {
                var dot = UIFactory.Panel("Dot", _minimap, Color.white);
                dot.raycastTarget = false;
                _dots.Add(dot);
            }
            for (int i = 0; i < _dots.Count; i++)
            {
                bool visible = i < sim.Tanks.Count && sim.Tanks[i].Alive;
                UIFactory.SetActive(_dots[i], visible);
                if (!visible) continue;
                var t = sim.Tanks[i];
                bool me = i == local;
                var rt = _dots[i].rectTransform;
                rt.sizeDelta = me ? new Vector2(16, 16) : new Vector2(9, 9);
                rt.anchoredPosition = new Vector2(t.Position.X.ToFloat() * scale, t.Position.Y.ToFloat() * scale);
                _dots[i].color = me ? new Color(0.0f, 0.7f, 0.88f) : new Color(0.94f, 0.33f, 0.36f);
                if (me) rt.SetAsLastSibling();
            }
        }

        private void RefreshResults(BattleSession session, BattleRule rule, int localPlayerId)
        {
            var results = session.Results;
            int myRank = 0;
            var sb = new StringBuilder();
            foreach (var r in results)
            {
                bool me = r.PlayerId == localPlayerId && !_isHost;
                if (me) myRank = r.Rank;
                string detail = rule == BattleRule.Deathmatch
                    ? $"Kills {r.Kills}  Deaths {r.Deaths}  DMG {r.Damage}"
                    : $"Kills {r.Kills}  DMG {r.Damage}" + (r.Survived ? "  <color=#ffd54a>WINNER</color>" : "");
                string line = $"{r.Rank,3}. {r.Name}    {detail}";
                sb.AppendLine(me ? $"<color={UIFactory.Hex(UIFactory.Accent)}><b>{line}  (YOU)</b></color>" : line);
            }

            string ruleName = rule == BattleRule.Deathmatch ? "DEATHMATCH" : "BATTLE ROYALE";
            UIFactory.SetText(_resultsTitle, myRank > 0 ? $"{ruleName}  RESULT  #{myRank}" : $"{ruleName}  RESULT");
            UIFactory.SetText(_resultsBody, sb.ToString());
            UIFactory.SetText(_resultsFooter, _isHost ? "" : "Waiting for the game master...");
        }
    }
}
