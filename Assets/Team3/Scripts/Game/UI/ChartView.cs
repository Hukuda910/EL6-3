using Team3.Game.Client;
using UnityEngine;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// 1 銘柄分のグラフパネル（銘柄名・現在値・騰落率・補足行・高値安値ラベル付き）。
    /// </summary>
    public class ChartView : MonoBehaviour
    {
        private LineChart _chart;
        private Text _title;
        private Text _price;
        private Text _subtitle;
        private Text _max;
        private Text _min;
        private int _asset = -1;

        public static ChartView Create(Transform parent, int titleSize, int priceSize)
        {
            var bg = UIFactory.Panel("Chart", parent, UIFactory.PanelColor);
            var view = bg.gameObject.AddComponent<ChartView>();
            var root = bg.rectTransform;
            UIFactory.Vertical(root, 4, 12);

            var header = UIFactory.Rect("Header", root);
            UIFactory.Size(header, height: priceSize + 12);
            UIFactory.Horizontal(header, 12);
            view._title = UIFactory.Label(header, "", titleSize, TextAnchor.MiddleLeft);
            UIFactory.Size(view._title, flexW: 1);
            view._price = UIFactory.Label(header, "", priceSize, TextAnchor.MiddleRight);
            UIFactory.Size(view._price, flexW: 2);

            // 補足行（対応する能力値・保有数・売買の傾向など）
            int subSize = Mathf.Max(16, titleSize * 3 / 4);
            view._subtitle = UIFactory.Size(UIFactory.Label(root, "", subSize, TextAnchor.MiddleLeft, UIFactory.SubTextColor), height: subSize + 10);
            view._subtitle.horizontalOverflow = HorizontalWrapMode.Overflow;

            var body = UIFactory.Rect("Body", root);
            UIFactory.Size(body, flexH: 1);
            body.gameObject.AddComponent<RectMask2D>();

            var chartRt = UIFactory.Rect("Line", body);
            UIFactory.Stretch(chartRt);
            chartRt.offsetMax = new Vector2(-titleSize * 4, 0); // 右側に高値・安値ラベルの余白
            chartRt.gameObject.AddComponent<CanvasRenderer>();
            view._chart = chartRt.gameObject.AddComponent<LineChart>();
            view._chart.raycastTarget = false;
            view._chart.Thickness = Mathf.Max(2f, titleSize / 8f);

            int labelSize = Mathf.Max(14, titleSize * 2 / 3);
            view._max = UIFactory.Label(body, "", labelSize, TextAnchor.UpperRight, UIFactory.SubTextColor);
            UIFactory.Stretch(view._max.rectTransform);
            view._min = UIFactory.Label(body, "", labelSize, TextAnchor.LowerRight, UIFactory.SubTextColor);
            UIFactory.Stretch(view._min.rectTransform);
            return view;
        }

        public int Asset => _asset;

        public void Bind(int asset, Color color)
        {
            _asset = asset;
            _chart.LineColor = color;
            _title.color = color;
        }

        public void SetSubtitle(string text) => UIFactory.SetText(_subtitle, text ?? "");

        public void Refresh(ClientMarketState state)
        {
            if (_asset < 0 || _asset >= state.AssetCount) return;

            float price = state.GetPrice(_asset);
            float change = state.GetChange(_asset);
            UIFactory.SetText(_title, state.GetAssetName(_asset));
            UIFactory.SetText(_price,
                $"{UIFactory.FormatPrice(price)}  <color={UIFactory.Hex(UIFactory.ChangeColor(change))}>{UIFactory.FormatChange(change)}</color>");

            _chart.SetData(state.GetHistory(_asset), state.HistoryCapacity, state.GetOpenPrice(_asset));
            UIFactory.SetText(_max, UIFactory.FormatPrice(_chart.Max));
            UIFactory.SetText(_min, UIFactory.FormatPrice(_chart.Min));
        }
    }
}
