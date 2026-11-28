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
    /// プレイヤー（スマホ・PC ブラウザ）の取引画面。縦画面を基本にしたレイアウト。
    /// </summary>
    public class PlayerScreen : MonoBehaviour
    {
        private static readonly int[] QuantityPresets = { 1, 10, 50, 100 };

        private MarketSession _session;
        private ClientMarketState _state;

        private Text _nameText;
        private Text _timerText;
        private Text _rankText;
        private RectTransform _tabsRow;
        private readonly List<Button> _tabs = new List<Button>();
        private ChartView _chart;
        private Text _holdingText;
        private readonly List<Button> _qtyButtons = new List<Button>();
        private Button _buy;
        private Button _sell;
        private Button _buyMax;
        private Button _sellAll;
        private Text _statusText;
        private Text _cashText;

        private Image _overlay;
        private Text _overlayTitle;
        private Text _overlayBody;
        private RadarChart _radar;
        private Button _overlayClose;
        private bool _resultsDismissed;

        private int _selectedAsset;
        private int _quantity = 10;
        private bool _pricesDirty = true;
        private bool _tabsDirty = true;
        private float _statusUntil;

        public static PlayerScreen Create(Transform parent)
        {
            var root = UIFactory.Rect("PlayerScreen", parent);
            UIFactory.Stretch(root);
            var screen = root.gameObject.AddComponent<PlayerScreen>();
            screen.Build(root);
            return screen;
        }

        public void Bind(MarketSession session)
        {
            Unbind();
            _session = session;
            _state = session.LocalState;
            _state.MarketInfoChanged += OnMarketInfoChanged;
            _state.PricesChanged += OnPricesChanged;
            _state.PortfolioChanged += OnPricesChanged;
            _state.OrderCompleted += OnOrderCompleted;
            _state.NewsAdded += OnNews;
            _state.FinalResultsReceived += OnFinalResults;
            _selectedAsset = 0;
            _resultsDismissed = false;
            _tabsDirty = true;
            _pricesDirty = true;
            SetStatus("", 0);
        }

        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (_state == null) return;
            _state.MarketInfoChanged -= OnMarketInfoChanged;
            _state.PricesChanged -= OnPricesChanged;
            _state.PortfolioChanged -= OnPricesChanged;
            _state.OrderCompleted -= OnOrderCompleted;
            _state.NewsAdded -= OnNews;
            _state.FinalResultsReceived -= OnFinalResults;
            _state = null;
            _session = null;
        }

        // ---------------------------------------------------------------- build

        private void Build(RectTransform root)
        {
            var main = UIFactory.Rect("Main", root);
            UIFactory.Stretch(main);
            UIFactory.Vertical(main, 14, 24);

            var top = UIFactory.Rect("Top", main);
            UIFactory.Size(top, height: 70);
            UIFactory.Horizontal(top, 12).childForceExpandWidth = true;
            _nameText = UIFactory.Size(UIFactory.Label(top, "", 34), flexW: 1);
            _timerText = UIFactory.Size(UIFactory.Label(top, "", 40, TextAnchor.MiddleCenter), flexW: 1);
            _rankText = UIFactory.Size(UIFactory.Label(top, "", 34, TextAnchor.MiddleRight), flexW: 1);

            _tabsRow = UIFactory.Rect("Tabs", main);
            UIFactory.Size(_tabsRow, height: 150);
            UIFactory.Horizontal(_tabsRow, 8).childForceExpandWidth = true;

            _chart = UIFactory.Size(ChartView.Create(main, 36, 48), flexH: 1);

            _holdingText = UIFactory.Size(UIFactory.Label(main, "", 30, TextAnchor.MiddleLeft), height: 150);
            _holdingText.verticalOverflow = VerticalWrapMode.Overflow;

            var qtyRow = UIFactory.Rect("Quantity", main);
            UIFactory.Size(qtyRow, height: 100);
            UIFactory.Horizontal(qtyRow, 10).childForceExpandWidth = true;
            UIFactory.Size(UIFactory.Label(qtyRow, "数量", 30, TextAnchor.MiddleCenter, UIFactory.SubTextColor), width: 90);
            foreach (int q in QuantityPresets)
            {
                int qty = q;
                var b = UIFactory.Size(UIFactory.Button(qtyRow, q.ToString(), 38, UIFactory.PanelLight, () => SelectQuantity(qty)), flexW: 1);
                _qtyButtons.Add(b);
            }

            var tradeRow = UIFactory.Rect("Trade", main);
            UIFactory.Size(tradeRow, height: 160);
            UIFactory.Horizontal(tradeRow, 16).childForceExpandWidth = true;
            _buy = UIFactory.Size(UIFactory.Button(tradeRow, "買う", 44, Color.Lerp(UIFactory.Up, Color.black, 0.25f), () => Order(+1)), flexW: 1);
            _sell = UIFactory.Size(UIFactory.Button(tradeRow, "売る", 44, Color.Lerp(UIFactory.Down, Color.black, 0.25f), () => Order(-1)), flexW: 1);

            var maxRow = UIFactory.Rect("Max", main);
            UIFactory.Size(maxRow, height: 90);
            UIFactory.Horizontal(maxRow, 16).childForceExpandWidth = true;
            _buyMax = UIFactory.Size(UIFactory.Button(maxRow, "買えるだけ買う", 32, UIFactory.PanelLight, BuyMax), flexW: 1);
            _sellAll = UIFactory.Size(UIFactory.Button(maxRow, "全部売る", 32, UIFactory.PanelLight, SellAll), flexW: 1);

            _statusText = UIFactory.Size(UIFactory.Label(main, "", 30, TextAnchor.MiddleCenter, UIFactory.SubTextColor), height: 56);
            _cashText = UIFactory.Size(UIFactory.Label(main, "", 36, TextAnchor.MiddleCenter), height: 70);

            // 接続中・結果表示用のオーバーレイ
            _overlay = UIFactory.Panel("Overlay", root, new Color(0, 0, 0, 0.88f));
            UIFactory.Stretch(_overlay.rectTransform);
            UIFactory.Vertical(_overlay.rectTransform, 20, 48);
            _overlayTitle = UIFactory.Size(UIFactory.Label(_overlay.transform, "", 56, TextAnchor.MiddleCenter), height: 120);
            _radar = UIFactory.Size(RadarChart.Create(_overlay.transform), height: 640);
            _overlayBody = UIFactory.ScrollText(_overlay.transform, 34, out var scrollRoot);
            UIFactory.Size(scrollRoot, flexH: 1);
            _overlayClose = UIFactory.Size(UIFactory.Button(_overlay.transform, "グラフを見る", 36, UIFactory.PanelLight, () => _resultsDismissed = true), height: 110);

            SelectQuantity(_quantity);
        }

        private void RebuildTabs()
        {
            foreach (var t in _tabs) Destroy(t.gameObject);
            _tabs.Clear();
            if (_state == null || !_state.HasMarketInfo) return;

            for (int i = 0; i < _state.AssetCount; i++)
            {
                int index = i;
                var b = UIFactory.Size(UIFactory.Button(_tabsRow, "", 26, UIFactory.PanelLight, () => SelectAsset(index)), flexW: 1);
                _tabs.Add(b);
            }
            if (_selectedAsset >= _state.AssetCount) _selectedAsset = 0;
            SelectAsset(_selectedAsset);
        }

        // ---------------------------------------------------------------- events

        private void OnMarketInfoChanged()
        {
            _tabsDirty = true;
            _pricesDirty = true;
            _resultsDismissed = false;
        }

        private void OnPricesChanged() => _pricesDirty = true;

        private void OnOrderCompleted(TradeReceiptData r)
        {
            if (r.Result == TradeResult.Success)
            {
                string verb = r.Quantity > 0 ? "購入" : "売却";
                Color c = r.Quantity > 0 ? UIFactory.Up : UIFactory.Down;
                SetStatus($"<color={UIFactory.Hex(c)}>{_state.GetAssetName(r.AssetIndex)} を {Mathf.Abs(r.Quantity)} 個{verb}（単価 {UIFactory.FormatPrice((float)r.UnitPrice)}）</color>", 4f);
            }
            else
            {
                SetStatus($"<color={UIFactory.Hex(UIFactory.Down)}>{ClientMarketState.DescribeResult(r.Result)}</color>", 4f);
            }
        }

        private void OnNews(string text)
        {
            if (Time.unscaledTime >= _statusUntil) SetStatus(text, 3f);
        }

        private void OnFinalResults() => _resultsDismissed = false;

        // ---------------------------------------------------------------- actions

        private void SelectAsset(int index)
        {
            _selectedAsset = index;
            if (_state != null && _session != null)
                _chart.Bind(index, _session.Config != null ? _session.Config.GetAssetColor(index) : Color.white);
            _pricesDirty = true;
        }

        private void SelectQuantity(int qty)
        {
            _quantity = qty;
            for (int i = 0; i < _qtyButtons.Count; i++)
                _qtyButtons[i].image.color = QuantityPresets[i] == qty ? UIFactory.Accent : UIFactory.PanelLight;
        }

        private void Order(int sign)
        {
            if (_session == null) return;
            _session.SubmitOrder(_selectedAsset, sign * _quantity);
        }

        private void BuyMax()
        {
            if (_session == null || !_state.HasMarketInfo) return;
            _session.SubmitOrder(_selectedAsset, Mathf.Max(1, _state.Info.MaxOrderQuantity), clampToAvailable: true);
        }

        private void SellAll()
        {
            if (_session == null) return;
            int holding = _state.GetHolding(_selectedAsset);
            if (holding <= 0)
            {
                SetStatus("売れる保有がありません", 2f);
                return;
            }
            _session.SubmitOrder(_selectedAsset, -holding, clampToAvailable: true);
        }

        private void SetStatus(string text, float seconds)
        {
            UIFactory.SetText(_statusText, text);
            _statusUntil = Time.unscaledTime + seconds;
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            if (_state == null || _session == null) return;

            bool ready = _state.HasMarketInfo && _state.HasPortfolio;
            var phase = _session.IsSpawned ? _session.Phase.Value : GamePhase.Lobby;

            if (_tabsDirty && _state.HasMarketInfo)
            {
                _tabsDirty = false;
                RebuildTabs();
            }

            UpdateOverlay(ready, phase);
            if (!ready) return;

            if (_pricesDirty)
            {
                _pricesDirty = false;
                _chart.Refresh(_state);
                // 各パラメーターのタブ: 名前・騰落率・保有数（常に表示）
                for (int i = 0; i < _tabs.Count; i++)
                {
                    float change = _state.GetChange(i);
                    var label = UIFactory.ButtonLabel(_tabs[i]);
                    UIFactory.SetText(label,
                        $"<b>{_state.GetAssetName(i)}</b>\n<color={UIFactory.Hex(UIFactory.ChangeColor(change))}>{UIFactory.FormatChange(change)}</color>\n保有 {_state.GetHolding(i)}");
                    _tabs[i].image.color = i == _selectedAsset ? UIFactory.Accent : UIFactory.PanelLight;
                }
                var cfg = _session.Config;
                _chart.SetSubtitle((cfg != null ? HostScreen.StatNames(cfg.Battle, _selectedAsset) : "") +
                                   $"    保有 {_state.GetHolding(_selectedAsset)} 個");
            }

            var p = _state.Portfolio;
            UIFactory.SetText(_nameText, p.DisplayName);
            UIFactory.SetText(_rankText, $"参加 {_session.ConnectedPlayers.Value} 人");
            switch (phase)
            {
                case GamePhase.Lobby: UIFactory.SetText(_timerText, "待機中"); break;
                case GamePhase.Trading: UIFactory.SetText(_timerText, "残り " + UIFactory.FormatTime(_session.RemainingSeconds)); break;
                default: UIFactory.SetText(_timerText, "取引終了"); break;
            }

            float price = _state.GetPrice(_selectedAsset);
            int holding = _state.GetHolding(_selectedAsset);
            float avg = p.AverageCosts != null && _selectedAsset < p.AverageCosts.Length ? p.AverageCosts[_selectedAsset] : 0;
            string pl = "";
            if (holding > 0 && avg > 0)
            {
                float plRate = price / avg - 1f;
                pl = $"  <color={UIFactory.Hex(UIFactory.ChangeColor(plRate))}>{UIFactory.FormatChange(plRate)}</color>";
            }
            UIFactory.SetText(_holdingText,
                $"保有 {holding} 個   平均取得 {(holding > 0 ? UIFactory.FormatPrice(avg) : "-")}{pl}   評価額 {UIFactory.FormatMoney(holding * (double)price)}\n" +
                StatPreview(_selectedAsset));

            float spread = _state.Info.SpreadRate;
            UIFactory.SetText(UIFactory.ButtonLabel(_buy), $"{_quantity} 個買う\n<size=28>約 {UIFactory.FormatMoney(_quantity * price * (1 + spread))}</size>");
            UIFactory.SetText(UIFactory.ButtonLabel(_sell), $"{_quantity} 個売る\n<size=28>約 {UIFactory.FormatMoney(_quantity * price * (1 - spread))}</size>");

            bool trading = phase == GamePhase.Trading;
            _buy.interactable = trading;
            _sell.interactable = trading && holding > 0;
            _buyMax.interactable = trading;
            _sellAll.interactable = trading && holding > 0;

            UIFactory.SetText(_cashText,
                $"現金 {UIFactory.FormatMoney(p.Cash)}   <color={UIFactory.Hex(UIFactory.Accent)}>総資産 {UIFactory.FormatMoney(_state.GetNetWorth())}</color>");

            // 一時的なメッセージが切れたら、状況に応じた案内に戻す
            if (Time.unscaledTime >= _statusUntil)
                UIFactory.SetText(_statusText, phase == GamePhase.Lobby ? "進行役が取引を開始するのを待っています…"
                    : phase == GamePhase.Finished ? "取引終了！まもなくバトルが始まります" : "");
        }

        /// <summary>選択中の銘柄の保有数で、戦闘の能力値がいくつになるか。</summary>
        private string StatPreview(int asset)
        {
            var config = _session.Config;
            if (config == null) return "";
            var values = config.Battle.EvaluateStats(_state.Portfolio.Holdings);
            var sb = new StringBuilder("<color=#9aa0aa>戦闘時:</color> ");
            bool first = true;
            foreach (var g in config.Battle.Stats)
            {
                if (g.AssetIndex != asset) continue;
                if (!first) sb.Append("   ");
                first = false;
                sb.Append($"{BattleSettings.StatLabel(g.Stat)} <b>{FormatStat(g.Stat, values[(int)g.Stat])}</b>");
                sb.Append($"<size=22><color=#9aa0aa> (1個で+{FormatStat(g.Stat, g.PerUnit)})</color></size>");
            }
            return sb.ToString();
        }

        public static string FormatStat(StatType stat, double value)
        {
            switch (stat)
            {
                case StatType.KnockbackResist: return (value * 100).ToString("0.#") + "%";
                case StatType.FireRate: return value.ToString("0.##") + "/s";
                default: return value >= 100 ? value.ToString("0") : value.ToString("0.##");
            }
        }

        /// <summary>
        /// 5 つのパラメーターの保有数をレーダーチャートにする。外周は 100 個
        /// （初期資金で 1 銘柄を全力で買える量）か、それを超えていれば最も多い保有数。
        /// </summary>
        private void UpdateRadar()
        {
            int n = _state.AssetCount;
            int max = 100;
            for (int i = 0; i < n; i++) max = Mathf.Max(max, _state.GetHolding(i));

            var values = new float[n];
            var labels = new string[n];
            var colors = new Color[n];
            var config = _session.Config;
            for (int i = 0; i < n; i++)
            {
                int h = _state.GetHolding(i);
                values[i] = h / (float)max;
                labels[i] = $"<b>{_state.GetAssetName(i)}</b>\n{h} 個";
                colors[i] = config != null ? config.GetAssetColor(i) : Color.white;
            }
            _radar.SetData(values, labels, colors);
        }

        /// <summary>取引終了時に表示する、自分の戦闘能力値の一覧。</summary>
        private string StatSummary()
        {
            var config = _session.Config;
            if (config == null) return "";
            var values = config.Battle.EvaluateStats(_state.Portfolio.Holdings);
            var sb = new StringBuilder();
            for (int a = 0; a < _state.AssetCount; a++)
            {
                Color color = config.GetAssetColor(a);
                sb.AppendLine($"<color={UIFactory.Hex(color)}><b>{_state.GetAssetName(a)}</b></color>  保有 {_state.GetHolding(a)} 個");
                foreach (var g in config.Battle.Stats)
                {
                    if (g.AssetIndex != a) continue;
                    sb.AppendLine($"    {BattleSettings.StatLabel(g.Stat)}  <b>{FormatStat(g.Stat, values[(int)g.Stat])}</b>");
                }
            }
            return sb.ToString();
        }

        private void UpdateOverlay(bool ready, GamePhase phase)
        {
            if (!ready)
            {
                UIFactory.SetActive(_overlay, true);
                UIFactory.SetText(_overlayTitle, "接続中…");
                UIFactory.SetActive(_radar, false);
                UIFactory.SetText(_overlayBody, "");
                UIFactory.SetActive(_overlayClose, false);
                return;
            }

            bool showSummary = phase == GamePhase.Finished && !_resultsDismissed;
            UIFactory.SetActive(_overlay, showSummary);
            if (!showSummary) return;

            UIFactory.SetActive(_overlayClose, true);
            UIFactory.SetActive(_radar, true);
            UpdateRadar();
            UIFactory.SetText(_overlayTitle, "取引終了  あなたのステータス");
            UIFactory.SetText(_overlayBody, StatSummary() + "\nバトル開始を待っています…");
        }
    }
}
