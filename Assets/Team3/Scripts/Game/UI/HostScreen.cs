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
    /// グラフとニュースを大きく表示する。ボタンは「次に進める」ものだけを、必要なときにだけ出す。
    /// 各グラフの補足行に、対応する能力値・直近の売買の傾向・全員の保有数合計を出す。
    /// </summary>
    public class HostScreen : MonoBehaviour
    {
        public event Action StartBattleRequested;

        private MarketSession _session;
        private ClientMarketState _state;

        private Text _codeText;
        private Text _urlText;
        private Text _playersText;
        private Text _phaseText;
        private Button _action;
        private Text _actionLabel;
        private RectTransform _grid;
        private readonly List<ChartView> _charts = new List<ChartView>();
        private Text _news;

        private bool _pricesDirty = true;
        private bool _chartsDirty = true;
        private bool _newsDirty = true;
        private float _trendTimer;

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
            _state.NewsAdded += OnNews;
            _codeText.text = joinCode;
            _urlText.text = string.IsNullOrEmpty(playerUrl)
                ? "<color=#888888>Web 版を配信していません（Team3 > Build で作成）</color>"
                : $"スマホで開く:  <color={UIFactory.Hex(UIFactory.Accent)}>{playerUrl}</color>";
            _chartsDirty = true;
            _pricesDirty = true;
            _newsDirty = true;
        }

        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (_state == null) return;
            _state.MarketInfoChanged -= OnMarketInfo;
            _state.PricesChanged -= OnPrices;
            _state.NewsAdded -= OnNews;
            _state = null;
            _session = null;
        }

        private void OnMarketInfo() { _chartsDirty = true; _pricesDirty = true; }
        private void OnPrices() => _pricesDirty = true;
        private void OnNews(string _) => _newsDirty = true;

        // ---------------------------------------------------------------- build

        private void Build(RectTransform root)
        {
            var column = UIFactory.Rect("Column", root);
            UIFactory.Stretch(column);
            UIFactory.Vertical(column, 12, 20);

            // ヘッダー: 参加コード・URL・人数・状態・進行ボタン
            var header = UIFactory.Rect("Header", column);
            UIFactory.Size(header, height: 96);
            UIFactory.Horizontal(header, 24);
            UIFactory.Size(UIFactory.Label(header, "参加コード", 28, TextAnchor.MiddleLeft, UIFactory.SubTextColor), width: 160);
            _codeText = UIFactory.Size(UIFactory.Label(header, "", 72, TextAnchor.MiddleLeft, UIFactory.Accent), width: 340);
            _codeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _urlText = UIFactory.Size(UIFactory.Label(header, "", 30, TextAnchor.MiddleLeft), flexW: 1);
            _playersText = UIFactory.Size(UIFactory.Label(header, "", 36, TextAnchor.MiddleRight), width: 220);
            _phaseText = UIFactory.Size(UIFactory.Label(header, "", 44, TextAnchor.MiddleRight), width: 380);
            _action = UIFactory.Size(UIFactory.Button(header, "", 36, UIFactory.Accent, OnAction), width: 300);
            _actionLabel = UIFactory.ButtonLabel(_action);

            // 本体: グラフ（左）とニュース（右）
            var body = UIFactory.Rect("Body", column);
            UIFactory.Size(body, flexH: 1);
            UIFactory.Horizontal(body, 16);

            _grid = UIFactory.Rect("Charts", body);
            UIFactory.Size(_grid, flexW: 1);
            UIFactory.Vertical(_grid, 14).childForceExpandHeight = true;

            var right = UIFactory.Rect("News", body);
            UIFactory.Size(right, width: 600);
            UIFactory.Vertical(right, 8);
            UIFactory.Size(UIFactory.Label(right, "ニュース", 36, TextAnchor.MiddleLeft, UIFactory.SubTextColor), height: 56);
            _news = UIFactory.ScrollText(right, 32, out var newsRoot);
            UIFactory.Size(newsRoot, flexH: 1);
            _news.lineSpacing = 1.15f;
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
                    var chart = UIFactory.Size(ChartView.Create(rowRt, 34, 44), flexW: 1);
                    chart.Bind(index, _session.Config != null ? _session.Config.GetAssetColor(index) : Color.white);
                    _charts.Add(chart);
                }
            }
            _trendTimer = 0;
        }

        // ---------------------------------------------------------------- actions

        /// <summary>今のフェーズで次に進めるボタン（取引開始 / バトル開始）。</summary>
        private void OnAction()
        {
            if (_session == null) return;
            switch (_session.Phase.Value)
            {
                case GamePhase.Lobby:
                    _session.StartTrading(_session.Config != null ? _session.Config.DefaultTradingSeconds : 180f);
                    break;
                case GamePhase.Finished:
                    StartBattleRequested?.Invoke();
                    break;
            }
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
            }

            var phase = _session.Phase.Value;
            UIFactory.SetText(_playersText, $"参加 {_session.ConnectedPlayers.Value} 人");
            switch (phase)
            {
                case GamePhase.Lobby: UIFactory.SetText(_phaseText, "参加受付中"); break;
                case GamePhase.Trading: UIFactory.SetText(_phaseText, "取引中  " + UIFactory.FormatTime(_session.RemainingSeconds)); break;
                case GamePhase.Finished: UIFactory.SetText(_phaseText, "取引終了"); break;
                default: UIFactory.SetText(_phaseText, "バトル"); break;
            }

            bool showAction = phase == GamePhase.Lobby || phase == GamePhase.Finished;
            UIFactory.SetActive(_action, showAction);
            if (showAction) UIFactory.SetText(_actionLabel, phase == GamePhase.Lobby ? "取引開始" : "バトル開始");

            _trendTimer -= Time.unscaledDeltaTime;
            if (_trendTimer <= 0)
            {
                _trendTimer = 1f;
                RefreshTrends();
            }

            if (_newsDirty)
            {
                _newsDirty = false;
                var sb = new StringBuilder();
                foreach (var n in _state.News) sb.AppendLine(n);
                UIFactory.SetText(_news, sb.ToString());
            }
        }

        /// <summary>各グラフの補足行: 対応する能力値・直近の売買の傾向・全員の保有数合計。</summary>
        private void RefreshTrends()
        {
            var exchange = _session.ServerExchange;
            var config = _session.Config;
            if (exchange == null) return;

            foreach (var chart in _charts)
            {
                int i = chart.Asset;
                if (i < 0 || i >= exchange.AssetCount) continue;

                long total = 0;
                foreach (var p in exchange.Players) total += p.GetHolding(i);
                long flow = exchange.GetRecentNetFlow(i);
                string trend = flow > 0 ? $"<color={UIFactory.Hex(UIFactory.Up)}>▲ 買い優勢 +{flow:#,0}</color>"
                    : flow < 0 ? $"<color={UIFactory.Hex(UIFactory.Down)}>▼ 売り優勢 {flow:#,0}</color>"
                    : "― 様子見";
                string stats = config != null ? StatNames(config.Battle, i) : "";
                chart.SetSubtitle($"{stats}    {trend}    全員の保有 {total:#,0}");
            }
        }

        public static string StatNames(BattleSettings battle, int assetIndex)
        {
            var names = new List<string>();
            foreach (var g in battle.Stats)
                if (g.AssetIndex == assetIndex) names.Add(BattleSettings.StatLabel(g.Stat));
            return string.Join("・", names);
        }
    }
}
