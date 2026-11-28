using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// uGUI をコードで組み立てるための小さなヘルパー群。
    /// プレハブを手作業で作らなくてもスマホ縦画面・PC 横画面の両方で崩れにくいよう、
    /// レイアウトはすべて LayoutGroup で組む。
    /// </summary>
    public static class UIFactory
    {
        public static readonly Color Background = new Color(0.07f, 0.08f, 0.11f);
        public static readonly Color PanelColor = new Color(0.12f, 0.13f, 0.17f);
        public static readonly Color PanelLight = new Color(0.18f, 0.19f, 0.24f);
        public static readonly Color TextColor = new Color(0.92f, 0.93f, 0.96f);
        public static readonly Color SubTextColor = new Color(0.62f, 0.65f, 0.72f);
        public static readonly Color Up = new Color(0.30f, 0.82f, 0.48f);
        public static readonly Color Down = new Color(0.94f, 0.36f, 0.36f);
        public static readonly Color Accent = new Color(0.32f, 0.55f, 0.98f);

        private static Font _font;

        public static Font Font
        {
            get
            {
                // 日本語を表示するため同梱の Noto Sans JP を使う（WebGL では端末のフォントを使えない）
                if (_font == null) _font = Resources.Load<Font>("Fonts/NotoSansJP");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static Color ChangeColor(float change) => change > 0.00005f ? Up : change < -0.00005f ? Down : SubTextColor;

        public static string FormatMoney(double value) => value.ToString("#,0");

        public static string FormatPrice(float value) => value >= 1000 ? value.ToString("#,0.0") : value.ToString("0.00");

        public static string FormatChange(float change) => (change >= 0 ? "+" : "") + (change * 100f).ToString("0.00") + "%";

        public static string FormatTime(double seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
            return $"{s / 60:00}:{s % 60:00}";
        }

        // ---------------------------------------------------------------- root

        public static Canvas CreateCanvas(string name, Vector2 referenceResolution)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            UnityEngine.Object.DontDestroyOnLoad(go);
        }

        // ---------------------------------------------------------------- basic

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float padding = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color color)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var rt = Rect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? TextColor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string label, int fontSize, Color color, UnityAction onClick)
        {
            var image = Panel("Button", parent, color);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);

            var text = Label(image.transform, label, fontSize, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 4);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return button;
        }

        public static Text ButtonLabel(Button button) => button.GetComponentInChildren<Text>();

        public static InputField Input(Transform parent, string placeholder, int fontSize)
        {
            var image = Panel("Input", parent, PanelLight);
            var input = image.gameObject.AddComponent<InputField>();

            var text = Label(image.transform, "", fontSize);
            Stretch(text.rectTransform, 16);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;

            var ph = Label(image.transform, placeholder, fontSize, TextAnchor.MiddleLeft, SubTextColor);
            Stretch(ph.rectTransform, 16);
            ph.fontStyle = FontStyle.Italic;

            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = InputField.LineType.SingleLine;
            return input;
        }

        // ---------------------------------------------------------------- layout

        public static VerticalLayoutGroup Vertical(RectTransform rt, float spacing, int padding = 0)
        {
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(padding, padding, padding, padding);
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            return g;
        }

        public static HorizontalLayoutGroup Horizontal(RectTransform rt, float spacing, int padding = 0)
        {
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(padding, padding, padding, padding);
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = true;
            return g;
        }

        /// <summary>LayoutGroup 内での大きさ指定。負の値は指定なし。</summary>
        public static T Size<T>(T component, float height = -1, float width = -1, float flexH = -1, float flexW = -1)
            where T : Component
        {
            var le = component.GetComponent<LayoutElement>();
            if (le == null) le = component.gameObject.AddComponent<LayoutElement>(); // Unity の偽 null があるので ?? は使わない
            if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            if (flexH >= 0) le.flexibleHeight = flexH;
            if (flexW >= 0) le.flexibleWidth = flexW;
            return component;
        }

        /// <summary>縦スクロールするテキスト領域。</summary>
        public static Text ScrollText(Transform parent, int fontSize, out RectTransform root)
        {
            var bg = Panel("Scroll", parent, PanelColor);
            root = bg.rectTransform;
            var scroll = bg.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;

            var viewport = Rect("Viewport", bg.transform);
            Stretch(viewport, 8);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var layout = Vertical(content, 0);
            layout.childForceExpandHeight = false;

            var text = Label(content, "", fontSize, TextAnchor.UpperLeft);
            text.verticalOverflow = VerticalWrapMode.Overflow;

            scroll.viewport = viewport;
            scroll.content = content;
            return text;
        }

        /// <summary>QR コードの画像（周りに 4 マスの白い余白付き）。くっきり見えるよう補間しない。</summary>
        public static Texture2D QrTexture(string text)
        {
            var qr = QrCode.Encode(text, QrCode.Ecc.Medium);
            const int quiet = 4;
            int size = qr.Size + quiet * 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[size * size];
            var white = new Color32(255, 255, 255, 255);
            var black = new Color32(0, 0, 0, 255);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // テクスチャは下から上なので、QR の行を上下反転して書く
                bool dark = qr.Get(x - quiet, size - 1 - y - quiet);
                pixels[y * size + x] = dark ? black : white;
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        public static void SetActive(Component c, bool active)
        {
            if (c != null && c.gameObject.activeSelf != active) c.gameObject.SetActive(active);
        }

        public static void SetText(Text t, string value)
        {
            if (t != null && !string.Equals(t.text, value, StringComparison.Ordinal)) t.text = value;
        }
    }
}
