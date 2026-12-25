// Browser-side helpers for Web.cs. ES5 only: this Unity's JS tools predate ES6.
mergeInto(LibraryManager.library, {
  WebCopyText: function (ptr, labelPtr) {
    var text = Pointer_stringify(ptr), label = Pointer_stringify(labelPtr);
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text)["catch"](function () {
        window.prompt(label, text);
      });
    } else {
      window.prompt(label, text);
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
  // Straight away, inside the click: Unity would ask on the next one.
  WebGrabMouse: function () {
    var c = Module["canvas"];
    if (!c || !c.requestPointerLock || document.pointerLockElement) return;
    var p = c.requestPointerLock();
    if (p && p["catch"]) p["catch"](function () {}); // refused: "click to steer" covers it
  },
  WebHasMouse: function () { return document.pointerLockElement ? 1 : 0; },
  // A page may not read the clipboard freely, so the player pastes into a box.
  WebAskText: function (ptr) {
    var text = window.prompt(Pointer_stringify(ptr), "") || "";
    var size = lengthBytesUTF8(text) + 1, buf = _malloc(size);
    stringToUTF8(text, buf, size);
    return buf;
  },

  // The save's second copy. Private windows and full disks make localStorage
  // throw; the game then simply runs on PlayerPrefs alone.
  $SaveMirror: {
    key: "starshipcraft.save",
    pending: null, timer: 0, bound: false, warned: false,
    flush: function () {
      if (SaveMirror.pending === null) return;
      try {
        window.localStorage.setItem(SaveMirror.key, SaveMirror.pending);
        SaveMirror.pending = null;
      } catch (e) {
        if (!SaveMirror.warned) console.warn("No backup save in this browser: " + e.message);
        SaveMirror.warned = true;
      }
    }
  },
  // Written at once, then at most once a second; leaving the page writes the rest.
  WebSaveMirror__deps: ["$SaveMirror"],
  WebSaveMirror: function (ptr) {
    SaveMirror.pending = Pointer_stringify(ptr);
    if (!SaveMirror.bound) {
      SaveMirror.bound = true;
      window.addEventListener("pagehide", SaveMirror.flush);
      document.addEventListener("visibilitychange", function () {
        if (document.visibilityState === "hidden") SaveMirror.flush();
      });
    }
    if (SaveMirror.timer) return;
    SaveMirror.flush();
    SaveMirror.timer = setTimeout(function () { SaveMirror.timer = 0; SaveMirror.flush(); }, 1000);
  },
  WebLoadMirror__deps: ["$SaveMirror"],
  WebLoadMirror: function () {
    var text = "";
    try { text = window.localStorage.getItem(SaveMirror.key) || ""; } catch (e) {}
    var size = lengthBytesUTF8(text) + 1, buf = _malloc(size);
    stringToUTF8(text, buf, size);
    return buf;
  },
  // Ask the browser not to clear our storage when the disk runs low. Chrome
  // decides by itself; Firefox asks the player, so there only once ever.
  WebKeepStorage: function () {
    try {
      var s = navigator.storage;
      if (!s || !s.persist || !s.persisted) return;
      s.persisted().then(function (kept) {
        if (kept) return;
        if (/Firefox/.test(navigator.userAgent)) {
          if (window.localStorage.getItem("starshipcraft.asked")) return;
          window.localStorage.setItem("starshipcraft.asked", "1");
        }
        return s.persist();
      })["catch"](function () {});
    } catch (e) {}
  },

  // Play with friends: the page's net.js does the work (window.StarNet).
  $NetText: function (text) {
    var size = lengthBytesUTF8(text) + 1, buf = _malloc(size);
    stringToUTF8(text, buf, size);
    return buf;
  },
  NetCan: function () { return window.StarNet ? 1 : 0; },
  NetHost: function () { window.StarNet.host(); },
  NetJoin: function (code) { window.StarNet.join(Pointer_stringify(code)); },
  NetStop: function () { if (window.StarNet) window.StarNet.stop(); },
  NetSend: function (peer, msg, sure) { window.StarNet.send(Pointer_stringify(peer), Pointer_stringify(msg), !!sure); },
  NetPoll__deps: ["$NetText"],
  NetPoll: function () { return NetText(window.StarNet.poll()); },
  NetCode__deps: ["$NetText"],
  NetCode: function () { return NetText(window.StarNet.code()); },
  NetStatus__deps: ["$NetText"],
  NetStatus: function () { return NetText(window.StarNet.status()); },
  NetInvited__deps: ["$NetText"],
  NetInvited: function () { return NetText(window.StarNet ? window.StarNet.invited() : ""); },
  NetLink__deps: ["$NetText"],
  NetLink: function () { return NetText(window.StarNet.link()); }
});
