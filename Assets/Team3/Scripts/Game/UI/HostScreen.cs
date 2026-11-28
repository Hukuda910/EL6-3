using System;
using System.Collections.Generic;
using System.Text;
using Team3.Battle;
using Team3.Game.Client;
using Team3.Game.Network;
using Team3.Market;
using UnityEngine;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// 進行役 PC の画面（横画面・大画面への投影を想定）。
    /// 参加コード・全銘柄のグラフ・各パラメーターの売買傾向・ニュースを表示し、取引と戦闘の開始を操作する。
    /// </summary>
    public class HostScreen : MonoBehaviour
    {
        private static readonly int[] DurationMinutes = { 3, 5, 10, 15 };

        private const float TrendWindowSeconds = 30f;

        public event Action StopRequested;
        public event Action StartBattleRequested;

        private MarketSession _session;
        private ClientMarketState _state;

        private Text _codeText;
        private Text _urlText;
        private Text _playersText;
        private Text _phaseText;
        private readonly List<Button> _durationButtons = new List<Button>();
        private Button _start;
        private Button _addTime;
        private Button _end;
        private Button _newRound;
        private Button _battle;
        private RectTransform _grid;
        private readonly List<ChartView> _charts = new List<ChartView>();
        private Text _trendTitle;
        private Text _trends;
        private float _trendTimer;

        // 売買の勢いを出すための、1 秒ごとの累計出来高の記録（買い − 売り）
        private readonly Queue<(float time, long[] net)> _flowSamples = new Queue<(float, long[])>();
        private Text _news;

        private float _durationSeconds = 600;
        private bool _pricesDirty = true;
        private bool _chartsDirty = true;
        private bool _textDirty = true;

        public static HostScreen Create(Transform parent)
        {
            var root = UIFactory.Rect("HostScreen", parent);
            UIFactory.Stretch(root);
            var screen = root.gameObject.AddComponent<HostScreen>();
            screen.Build(root);
            return screen;
        }

        /// <param name="playerUrl">スマホで開く URL。配信していなければ null。</param>
        public void Bind(MarketSession session, string joinCode, string playerUrl)
        {
            Unbind();
            _session = session;
            _state = session.LocalState;
            _state.MarketInfoChanged += OnMarketInfo;
            _state.PricesChanged += OnPrices;
            _state.LeaderboardChanged += OnText;
            _state.NewsAdded += OnNews;
            _state.FinalResultsReceived += OnText;
            _codeText.text = joinCode;
            _urlText.text = string.IsNullOrEmpty(playerUrl)
                ? "<color=#888888>Web version is not being served (build it with Team3 > Build)</color>"
                : $"Open on phone:  <color={UIFactory.Hex(UIFactory.Accent)}>{playerUrl}</color>";
            if (session.Config != null) SelectDuration(session.Config.DefaultTradingSeconds);
            _chartsDirty = true;
            _pricesDirty = true;
            _textDirty = true;
        }

        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (_state == null) return;
            _state.MarketInfoChanged -= OnMarketInfo;
            _state.PricesChanged -= OnPrices;
            _state.LeaderboardChanged -= OnText;
            _state.NewsAdded -= OnNews;
            _state.FinalResultsReceived -= OnText;
            _state = null;
            _session = null;
        }

        private void OnMarketInfo() { _chartsDirty = true; _pricesDirty = true; }
        private void OnPrices() => _pricesDirty = true;
        private void OnText() => _textDirty = true;
        private void OnNews(string _) => _textDirty = true;

        // ---------------------------------------------------------------- build

        private void Build(RectTransform root)
        {
            var row = UIFactory.Rect("Row", root);
            UIFactory.Stretch(row);
            UIFactory.Horizontal(row, 20, 20);

            // 左：ヘッダー・操作・グラフ
            var left = UIFactory.Rect("Left", row);
            UIFactory.Size(left, flexW: 1);
            UIFactory.Vertical(left, 14);

            var header = UIFactory.Rect("Header", left);
            UIFactory.Size(header, height: 100);
            UIFactory.Horizontal(header, 20);
            UIFactory.Size(UIFactory.Label(header, "JOIN CODE", 28, TextAnchor.MiddleLeft, UIFactory.SubTextColor), width: 170);
            _codeText = UIFactory.Size(UIFactory.Label(header, "", 72, TextAnchor.MiddleLeft, UIFactory.Accent), flexW: 1);
            _codeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _playersText = UIFactory.Size(UIFactory.Label(header, "", 36, TextAnchor.MiddleRight), width: 280);
            _phaseText = UIFactory.Size(UIFactory.Label(header, "", 44, TextAnchor.MiddleRight), width: 360);

            _urlText = UIFactory.Size(UIFactory.Label(left, "", 34, TextAnchor.MiddleLeft), height: 50);
            _urlText.horizontalOverflow = HorizontalWrapMode.Overflow;

            var controls = UIFactory.Rect("Controls", left);
            UIFactory.Size(controls, height: 80);
            UIFactory.Horizontal(controls, 10);
            foreach (int m in DurationMinutes)
            {
                float seconds = m * 60f;
                _durationButtons.Add(UIFactory.Size(UIFactory.Button(controls, m + " min", 28, UIFactory.PanelLight, () => SelectDuration(seconds)), width: 120));
            }
            UIFactory.Size(UIFactory.Rect("Gap", controls), flexW: 1);
            _start = UIFactory.Size(UIFactory.Button(controls, "START", 32, Color.Lerp(UIFactory.Up, Color.black, 0.25f), OnStart), width: 180);
            _addTime = UIFactory.Size(UIFactory.Button(controls, "+1 min", 28, UIFactory.PanelLight, () => _session?.AddTime(60)), width: 140);
            _end = UIFactory.Size(UIFactory.Button(controls, "END", 32, Color.Lerp(UIFactory.Down, Color.black, 0.25f), () => _session?.EndTrading()), width: 160);
            _battle = UIFactory.Size(UIFactory.Button(controls, "START BATTLE", 28, UIFactory.Accent, () => StartBattleRequested?.Invoke()), width: 230);
            _newRound = UIFactory.Size(UIFactory.Button(controls, "NEW ROUND", 28, UIFactory.PanelLight, () => _session?.ResetRound()), width: 200);
            UIFactory.Size(UIFactory.Button(controls, "QUIT", 28, UIFactory.PanelLight, () => StopRequested?.Invoke()), width: 120);

            _grid = UIFactory.Rect("Charts", left);
            UIFactory.Size(_grid, flexH: 1);
            UIFactory.Vertical(_grid, 14).childForceExpandHeight = true;

            // 右：パラメーターの売買傾向・ニュース
            var right = UIFactory.Rect("Right", row);
            UIFactory.Size(right, width: 520);
            UIFactory.Vertical(right, 10);
            _trendTitle = UIFactory.Size(UIFactory.Label(right, "PARAMETER TRENDS", 32, TextAnchor.MiddleLeft, UIFactory.SubTextColor), height: 50);
            _trends = UIFactory.ScrollText(right, 26, out var trendRoot);
            UIFactory.Size(trendRoot, flexH: 3);
            UIFactory.Size(UIFactory.Label(right, "NEWS", 32, TextAnchor.MiddleLeft, UIFactory.SubTextColor), height: 50);
            _news = UIFactory.ScrollText(right, 24, out var newsRoot);
            UIFactory.Size(newsRoot, flexH: 2);
        }

        private void RebuildCharts()
        {
            foreach (Transform child in _grid) Destroy(child.gameObject);
            _charts.Clear();
            if (_state == null || !_state.HasMarketInfo) return;

            int count = _state.AssetCount;
            int columns = count <= 4 ? 2 : 3;
            int rows = Mathf.CeilToInt(count / (float)columns);
            for (int r = 0; r < rows; r++)
            {
                var rowRt = UIFactory.Rect("Row" + r, _grid);
                UIFactory.Size(rowRt, flexH: 1);
                UIFactory.Horizontal(rowRt, 14).childForceExpandWidth = true;
                for (int c = 0; c < columns; c++)
                {
                    int index = r * columns + c;
                    if (index >= count)
                    {
                        UIFactory.Size(UIFactory.Rect("Empty", rowRt), flexW: 1);
                        continue;
                    }
                    var chart = UIFactory.Size(ChartView.Create(rowRt, 30, 40), flexW: 1);
                    chart.Bind(index, _session.Config != null ? _session.Config.GetAssetColor(index) : Color.white);
                    _charts.Add(chart);
                }
            }
        }

        // ---------------------------------------------------------------- actions

        private void SelectDuration(float seconds)
        {
            _durationSeconds = seconds;
            for (int i = 0; i < _durationButtons.Count; i++)
                _durationButtons[i].image.color = Mathf.Approximately(DurationMinutes[i] * 60f, seconds) ? UIFactory.Accent : UIFactory.PanelLight;
        }

        private void OnStart()
        {
            _session?.StartTrading(_durationSeconds);
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            if (_session == null || _state == null || !_session.IsSpawned) return;

            if (_chartsDirty && _state.HasMarketInfo)
            {
                _chartsDirty = false;
                RebuildCharts();
            }
            if (_pricesDirty)
            {
                _pricesDirty = false;
                foreach (var c in _charts) c.Refresh(_state);
                _textDirty = true; // 資産額はティックごとに変わる
            }

            var phase = _session.Phase.Value;
            UIFactory.SetText(_playersText, $"Players {_session.ConnectedPlayers.Value}");
            switch (phase)
            {
                case GamePhase.Lobby: UIFactory.SetText(_phaseText, "LOBBY"); break;
                case GamePhase.Trading: UIFactory.SetText(_phaseText, "TRADING " + UIFactory.FormatTime(_session.RemainingSeconds)); break;
                case GamePhase.Finished: UIFactory.SetText(_phaseText, "TRADING CLOSED"); break;
                default: UIFactory.SetText(_phaseText, "BATTLE"); break;
            }

            _start.interactable = phase == GamePhase.Lobby;
            _addTime.interactable = phase == GamePhase.Trading;
            _end.interactable = phase == GamePhase.Trading;
            _battle.interactable = phase == GamePhase.Finished;
            _newRound.interactable = phase != GamePhase.Trading;
            foreach (var b in _durationButtons) b.interactable = phase == GamePhase.Lobby;

            _trendTimer -= Time.unscaledDeltaTime;
            if (_trendTimer <= 0)
            {
                _trendTimer = 1f;
                SampleFlow(phase);
                RefreshTrends();
            }

            if (_textDirty)
            {
                _textDirty = false;
                RefreshNews();
            }
        }

        private void SampleFlow(GamePhase phase)
        {
            var exchange = _session.ServerExchange;
            if (exchange == null) return;
            if (phase != GamePhase.Trading)
            {
                if (phase == GamePhase.Lobby) _flowSamples.Clear();
                return;
            }

            var net = new long[exchange.AssetCount];
            for (int i = 0; i < net.Length; i++)
            {
                var a = exchange.GetAsset(i);
                net[i] = a.VolumeBought - a.VolumeSold;
            }
            float now = Time.unscaledTime;
            _flowSamples.Enqueue((now, net));
            while (_flowSamples.Count > 1 && now - _flowSamples.Peek().time > TrendWindowSeconds) _flowSamples.Dequeue();
        }

        /// <summary>銘柄（パラメーター）ごとの価格・直近の売買の勢い・全員の保有数合計を表示する。</summary>
        private void RefreshTrends()
        {
            var exchange = _session.ServerExchange;
            if (exchange == null || !_state.HasMarketInfo) return;
            var config = _session.Config;

            long[] oldest = _flowSamples.Count > 0 ? _flowSamples.Peek().net : null;
            var sb = new StringBuilder();
            for (int i = 0; i < exchange.AssetCount; i++)
            {
                var asset = exchange.GetAsset(i);
                long total = 0;
                foreach (var p in exchange.Players) total += p.GetHolding(i);
                long flow = oldest != null && i < oldest.Length ? (asset.VolumeBought - asset.VolumeSold) - oldest[i] : 0;

                float change = _state.GetChange(i);
                Color color = config != null ? config.GetAssetColor(i) : Color.white;
                string arrow = flow > 0 ? $"<color={UIFactory.Hex(UIFactory.Up)}>▲ BUY +{flow}</color>"
                    : flow < 0 ? $"<color={UIFactory.Hex(UIFactory.Down)}>▼ SELL {flow}</color>"
                    : "<color=#888888>- flat</color>";

                sb.Append($"<color={UIFactory.Hex(color)}><b>{asset.Name}</b></color>  {UIFactory.FormatPrice((float)asset.Price)}  ");
                sb.AppendLine($"<color={UIFactory.Hex(UIFactory.ChangeColor(change))}>{UIFactory.FormatChange(change)}</color>");
                if (config != null) sb.AppendLine($"<size=22><color=#9aa0aa>{StatNames(config.Battle, i)}</color></size>");
                sb.AppendLine($"  {arrow}<size=22><color=#9aa0aa> /{TrendWindowSeconds:0}s</color></size>   Held {total:#,0}");
                sb.AppendLine();
            }
            UIFactory.SetText(_trends, sb.ToString());
        }

        private static string StatNames(BattleSettings battle, int assetIndex)
        {
            var names = new List<string>();
            foreach (var g in battle.Stats)
                if (g.AssetIndex == assetIndex) names.Add(BattleSettings.StatLabel(g.Stat));
            return string.Join(" / ", names);
        }

        private void RefreshNews()
        {
            var sb = new StringBuilder();
            foreach (var n in _state.News) sb.AppendLine(n);
            UIFactory.SetText(_news, sb.ToString());
        }
    }
}
