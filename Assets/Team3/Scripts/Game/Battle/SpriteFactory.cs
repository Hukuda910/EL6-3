using UnityEngine;

namespace Team3.Game.Battle
{
    /// <summary>
    /// 戦闘画面のスプライトを実行時に作る（画像アセット不要）。
    /// 中は白、縁は灰色で描くので、SpriteRenderer.color で色を付けると縁はその色の暗い版になる。
    /// どのスプライトも 1 単位 = 1 ワールド単位の大きさ（スケールで実寸にする）。
    /// </summary>
    public static class SpriteFactory
    {
        private static readonly Color Edge = new Color(0.55f, 0.55f, 0.55f, 1f);

        /// <summary>縁取り付きの円（直径 1）。</summary>
        public static Sprite Circle(int size, float borderRatio)
        {
            var tex = NewTexture(size, size);
            var pixels = new Color[size * size];
            float r = size * 0.5f;
            float border = r * borderRatio * 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);            // 外周のアンチエイリアス
                    float inner = Mathf.Clamp01(r - border - d);
                    var c = Color.Lerp(Edge, Color.white, inner);
                    c.a = a;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>
        /// 縁取り付きの四角。幅が 1 単位（高さは height/width）。pivot で回転の中心を指定（砲身は左端中央）。
        /// 縁の太さが均一になるよう、表示したい縦横比のテクスチャを作って等倍で拡大して使う。
        /// </summary>
        public static Sprite Box(int width, int height, int borderPixels, Vector2 pivot)
        {
            var tex = NewTexture(width, height);
            var pixels = new Color[width * height];
            int b = Mathf.Max(1, borderPixels);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                bool edge = x < b || y < b || x >= width - b || y >= height - b;
                pixels[y * width + x] = edge ? Edge : Color.white;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), pivot, width);
        }

        /// <summary>真っ白な 1×1。</summary>
        public static Sprite Pixel()
        {
            var tex = NewTexture(4, 4);
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        }

        /// <summary>床のグリッド。1 マス cellWorldSize 単位。SpriteDrawMode.Tiled で敷き詰める。</summary>
        public static Sprite Grid(int size, float cellWorldSize, Color floor, Color line)
        {
            var tex = NewTexture(size, size);
            tex.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = x == 0 || y == 0 ? line : floor;
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / cellWorldSize, 0,
                SpriteMeshType.FullRect);
        }

        private static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
        }
    }
}
