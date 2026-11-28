using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// 価格の折れ線グラフ。uGUI のメッシュとして描くので WebGL・スマホでも軽い。
    /// 履歴が容量に満たない間は左から伸び、満ちたら右へスクロールしていく。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class LineChart : MaskableGraphic
    {
        public Color LineColor = Color.white;
        public float Thickness = 4f;
        public float FillAlpha = 0.15f;
        public Color BaselineColor = new Color(1, 1, 1, 0.25f);

        private IReadOnlyList<float> _data;
        private int _capacity = 600;
        private float _baseline = float.NaN;

        /// <summary>表示中の最小値・最大値（余白込み）。ラベル表示用。</summary>
        public float Min { get; private set; }
        public float Max { get; private set; }

        public void SetData(IReadOnlyList<float> data, int capacity, float baseline)
        {
            _data = data;
            _capacity = Mathf.Max(2, capacity);
            _baseline = baseline;
            ComputeRange();
            SetVerticesDirty();
        }

        private void ComputeRange()
        {
            if (_data == null || _data.Count == 0)
            {
                Min = 0;
                Max = 1;
                return;
            }

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < _data.Count; i++)
            {
                float v = _data[i];
                if (v < min) min = v;
                if (v > max) max = v;
            }
            if (!float.IsNaN(_baseline) && _baseline > 0)
            {
                min = Mathf.Min(min, _baseline);
                max = Mathf.Max(max, _baseline);
            }

            // 変動が小さいときに拡大しすぎないよう、最低でも中央値の ±2% は見せる
            float mid = (min + max) * 0.5f;
            float half = Mathf.Max((max - min) * 0.5f * 1.1f, Mathf.Abs(mid) * 0.02f, 0.01f);
            Min = mid - half;
            Max = mid + half;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_data == null || _data.Count < 2) return;

            var r = GetPixelAdjustedRect();
            float range = Max - Min;
            if (range <= 0 || r.width <= 0 || r.height <= 0) return;

            int count = _data.Count;
            float step = r.width / (_capacity - 1);

            Vector2 Point(int i) => new Vector2(
                r.xMin + i * step,
                r.yMin + (_data[i] - Min) / range * r.height);

            // 基準線（取引開始時の価格）
            if (!float.IsNaN(_baseline) && _baseline > 0)
            {
                float y = r.yMin + (_baseline - Min) / range * r.height;
                AddQuad(vh, new Vector2(r.xMin, y - 1), new Vector2(r.xMax, y - 1), new Vector2(r.xMax, y + 1), new Vector2(r.xMin, y + 1), BaselineColor);
            }

            var fill = new Color(LineColor.r, LineColor.g, LineColor.b, FillAlpha);
            var fillBottom = new Color(LineColor.r, LineColor.g, LineColor.b, 0f);
            float half = Thickness * 0.5f;

            Vector2 prev = Point(0);
            for (int i = 1; i < count; i++)
            {
                Vector2 cur = Point(i);

                // 塗り（線から下へグラデーション）
                int start = vh.currentVertCount;
                vh.AddVert(new Vector3(prev.x, r.yMin), fillBottom, Vector4.zero);
                vh.AddVert(new Vector3(prev.x, prev.y), fill, Vector4.zero);
                vh.AddVert(new Vector3(cur.x, cur.y), fill, Vector4.zero);
                vh.AddVert(new Vector3(cur.x, r.yMin), fillBottom, Vector4.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);

                // 線
                Vector2 dir = cur - prev;
                if (dir.sqrMagnitude > 1e-6f)
                {
                    Vector2 n = new Vector2(-dir.y, dir.x).normalized * half;
                    AddQuad(vh, prev - n, prev + n, cur + n, cur - n, LineColor);
                }
                prev = cur;
            }

            // 最新値の点
            Vector2 last = Point(count - 1);
            float d = Thickness * 1.5f;
            AddQuad(vh, last + new Vector2(-d, -d), last + new Vector2(-d, d), last + new Vector2(d, d), last + new Vector2(d, -d), LineColor);
        }

        private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int start = vh.currentVertCount;
            vh.AddVert(a, color, Vector4.zero);
            vh.AddVert(b, color, Vector4.zero);
            vh.AddVert(c, color, Vector4.zero);
            vh.AddVert(d, color, Vector4.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
