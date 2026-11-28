// WebGL 版で日本語の名前を入力するための、ブラウザの入力ダイアログ（WebTextInput.cs から呼ぶ）。
// キャンセルされたら 0（C# では null）を返す。
mergeInto(LibraryManager.library, {
  Team3_Prompt: function (messagePtr, defaultPtr) {
    var message = UTF8ToString(messagePtr);
    var defaultValue = UTF8ToString(defaultPtr);
    var result = window.prompt(message, defaultValue);
    if (result === null) return 0; // C# 側では null になる
    var size = lengthBytesUTF8(result) + 1;
    var buffer = _malloc(size);
    stringToUTF8(result, buffer, size);
    return buffer;
  }
});
