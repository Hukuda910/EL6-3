using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

namespace Team3.Game.UI
{
    /// <summary>
    /// WebGL 版で日本語（IME）入力をできるようにする。
    /// Unity の InputField は WebGL のブラウザ上で日本語の変換入力ができないため、
    /// タップされたらブラウザの入力ダイアログ（window.prompt）を出して、その結果を入れる。
    /// エディタ・Windows 版では何もしない（通常の InputField で日本語入力できる）。
    /// </summary>
    public static class WebTextInput
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string Team3_Prompt(string message, string defaultValue);
#endif

        public static void Attach(InputField field, string message)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // InputField 自体は表示専用にし、上に透明なボタンを重ねる
            field.readOnly = true;
            var cover = UIFactory.Rect("PromptButton", field.transform);
            UIFactory.Stretch(cover);
            var image = cover.gameObject.AddComponent<Image>();
            image.color = new Color(0, 0, 0, 0);
            var button = cover.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                string result = Team3_Prompt(message, field.text);
                if (result == null) return; // キャンセル
                result = result.Replace("\n", "").Replace("\r", "").Trim();
                if (field.characterLimit > 0 && result.Length > field.characterLimit)
                    result = result.Substring(0, field.characterLimit);
                field.text = result;
            });
#endif
        }
    }
}
