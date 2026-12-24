// Browser-side helpers for Web.cs. ES5 only: this Unity's JS tools predate ES6.
mergeInto(LibraryManager.library, {
  WebCopyText: function (ptr) {
    var text = Pointer_stringify(ptr);
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text)["catch"](function () {
        window.prompt("Your ship code:", text);
      });
    } else {
      window.prompt("Your ship code:", text);
    }
  },
  WebReady: function () { if (window.onGameReady) window.onGameReady(); },
  // 0 windowed, 1 full screen, -1 the browser has none (iPhone).
  WebScreen: function () {
    if (!document.documentElement.requestFullscreen) return -1;
    return document.fullscreenElement ? 1 : 0;
  },
  WebToggleScreen: function () {
    var p = document.fullscreenElement ? document.exitFullscreen()
                                       : document.documentElement.requestFullscreen();
    if (p) p["catch"](function (e) { console.warn("Full screen refused: " + e.message); });
  },
  WebHasMouse: function () { return document.pointerLockElement ? 1 : 0; },
  // A page may not read the clipboard freely, so the player pastes into a box.
  WebAskText: function (ptr) {
    var text = window.prompt(Pointer_stringify(ptr), "") || "";
    var size = lengthBytesUTF8(text) + 1, buf = _malloc(size);
    stringToUTF8(text, buf, size);
    return buf;
  }
});
