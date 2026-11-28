using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// レーダーチャート（項目数ぶんの多角形。5 項目なら 5 角形）。uGUI のメッシュとして描く。
    /// 値は 0〜1（外周が 1）。頂点の外側に項目名のラベルを置く。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class RadarChart : MaskableGraphic
    {
        public Color FillColor = new Color(0.32f, 0.55f, 0.98f, 0.45f);
        public Color LineColor = new Color(0.45f, 0.68f, 1f, 1f);
        public Color GridColor = new Color(1f, 1f, 1f, 0.18f);
        public float LineWidth = 4f;
        public int GridLevels = 4;

        /// <summary>ラベルを置くための、チャートの外側の余白（半径に対する割合）。</summary>
        public float LabelMargin = 0.28f;

        private float[] _values = new float[0];
        private readonly List<Text> _labels = new List<Text>();

        public static RadarChart Create(Transform parent)
        {
            var rt = UIFactory.Rect("Radar", parent);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var chart = rt.gameObject.AddComponent<RadarChart>();
            chart.raycastTarget = false;
            return chart;
        }

        /// <summary>値（0〜1）とラベルを設定する。ラベルの色は項目ごとに指定できる。</summary>
        public void SetData(IReadOnlyList<float> values, IReadOnlyList<string> labels, IReadOnlyList<Color> labelColors = null)
        {
            int n = values.Count;
            if (_values.Length != n) _values = new float[n];
            for (int i = 0; i < n; i++) _values[i] = Mathf.Clamp01(values[i]);

            while (_labels.Count < n)
            {
                var t = UIFactory.Label(transform, "", 30, TextAnchor.MiddleCenter);
                t.rectTransform.sizeDelta = new Vector2(260, 90);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                _labels.Add(t);
            }
            for (int i = 0; i < _labels.Count; i++)
            {
                bool used = i < n;
                UIFactory.SetActive(_labels[i], used);
                if (!used) continue;
                UIFactory.SetText(_labels[i], labels != null && i < labels.Count ? labels[i] : "");
                if (labelColors != null && i < labelColors.Count) _labels[i].color = labelColors[i];
            }
            PlaceLabels();
            SetVerticesDirty();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            PlaceLabels();
        }

        private float Radius
        {
            get
            {
                var r = rectTransform.rect;
                return Mathf.Min(r.width, r.height) * 0.5f / (1f + LabelMargin);
            }
        }

        private Vector2 Center => rectTransform.rect.center;

        /// <summary>i 番目の軸の向き（真上から時計回り）。</summary>
        private Vector2 Axis(int i, int n)
        {
            float angle = Mathf.PI * 0.5f - i * 2f * Mathf.PI / n;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private void PlaceLabels()
        {
            int n = _values.Length;
            if (n == 0) return;
            float radius = Radius * (1f + LabelMargin * 0.6f);
            for (int i = 0; i < n && i < _labels.Count; i++)
                _labels[i].rectTransform.anchoredPosition = Center + Axis(i, n) * radius;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int n = _values.Length;
            if (n < 3) return;

            Vector2 c = Center;
            float radius = Radius;

            // 目盛りの多角形と軸
            for (int level = 1; level <= GridLevels; level++)
            {
                float r = radius * level / GridLevels;
                for (int i = 0; i < n; i++)
                    AddLine(vh, c + Axis(i, n) * r, c + Axis((i + 1) % n, n) * r, 1.5f, GridColor);
            }
            for (int i = 0; i < n; i++) AddLine(vh, c, c + Axis(i, n) * radius, 1.5f, GridColor);

            // 値の塗り（中心からの扇形の集まり）
            var points = new Vector2[n];
            for (int i = 0; i < n; i++) points[i] = c + Axis(i, n) * radius * _values[i];

            int centerIndex = vh.currentVertCount;
            vh.AddVert(c, FillColor, Vector4.zero);
            for (int i = 0; i < n; i++) vh.AddVert(points[i], FillColor, Vector4.zero);
            for (int i = 0; i < n; i++) vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 1 + (i + 1) % n);

            // 値の外枠と頂点
            for (int i = 0; i < n; i++) AddLine(vh, points[i], points[(i + 1) % n], LineWidth, LineColor);
            for (int i = 0; i < n; i++) AddDot(vh, points[i], LineWidth * 1.6f, LineColor);
        }

        private static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 dir = b - a;
            if (dir.sqrMagnitude < 1e-6f) return;
            Vector2 nrm = new Vector2(-dir.y, dir.x).normalized * (width * 0.5f);
            int s = vh.currentVertCount;
            vh.AddVert(a - nrm, color, Vector4.zero);
            vh.AddVert(a + nrm, color, Vector4.zero);
            vh.AddVert(b + nrm, color, Vector4.zero);
            vh.AddVert(b - nrm, color, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2);
            vh.AddTriangle(s, s + 2, s + 3);
        }

        private static void AddDot(VertexHelper vh, Vector2 p, float r, Color color)
        {
            int s = vh.currentVertCount;
            vh.AddVert(p + new Vector2(-r, -r), color, Vector4.zero);
            vh.AddVert(p + new Vector2(-r, r), color, Vector4.zero);
            vh.AddVert(p + new Vector2(r, r), color, Vector4.zero);
            vh.AddVert(p + new Vector2(r, -r), color, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2);
            vh.AddTriangle(s, s + 2, s + 3);
        }
    }
}
