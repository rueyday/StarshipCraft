// Play with friends: one browser hosts, the others connect straight to it
// (WebRTC, through PeerJS). Its free public server only introduces two browsers
// that know the same code; the game itself never passes through it, except on
// networks that refuse a direct link. The game reads window.StarNet through
// Plugins/WebGL/Web.jslib. peerjs.min.js loads the first time it is needed.
(function () {
  "use strict";
  var PREFIX = "scx28-", LETTERS = "23456789ABCDEFGHJKMNPQRSTUVWXYZ"; // nothing that reads like something else
  var MOST = 3, QUIET = 25000, PATIENCE = 25000;
  var NOBODY = "Couldn't reach the matchmaker. Check your connection.";
  var LONGEST = 25000, BACKLOG = 20000; // characters in a message; messages the game hasn't looked at yet

  var events = [], peers = {}, broker = null, hosting = false, code = "";
  var status = "", beat = 0, retry = 0, giveUp = 0;

  function random(n) {
    var a = new Uint32Array(n), s = "";
    crypto.getRandomValues(a);
    for (var i = 0; i < n; i++) s += LETTERS[a[i] % LETTERS.length];
    return s;
  }
  function emit(kind, peer, msg) { events.push(kind + "\x1f" + (peer || "") + "\x1f" + (msg || "")); }
  function fail(why) { stop(); status = why; emit("F", "", why); }

  // ── Finding each other ─────────────────────────────────────────────────────
  // The library's own server and settings, relay for awkward networks included.
  function open(id, ready) {
    if (!window.Peer) { // a second of downloading that solo players never pay for
      var want = code, tag = document.createElement("script");
      tag.src = "peerjs.min.js";
      tag.onload = function () { if (code === want) open(id, ready); };
      tag.onerror = function () { if (code === want) fail("Couldn't load what's needed to connect. Reload and try again."); };
      document.head.appendChild(tag);
      return;
    }
    var mine = broker = new Peer(id, { debug: 0 });
    mine.on("open", function () { if (broker === mine) { retry = 0; ready(); } });
    mine.on("connection", function (c) { if (broker === mine && hosting) greet(c); });
    // Connected friends don't need the server; new ones do, so a host calls back.
    mine.on("disconnected", function () {
      if (broker !== mine || mine.destroyed) return;
      if (hosting) setTimeout(function () { if (broker === mine && mine.disconnected && !mine.destroyed) mine.reconnect(); }, Math.min(30000, 1500 * Math.pow(2, retry++)));
    });
    mine.on("error", function (e) {
      if (broker !== mine) return;
      if (e.type === "unavailable-id" && hosting && !live()) { code = random(6); close(mine); open(PREFIX + code, ready); }
      else if (live()) return; // already playing: it can wait
      else if (e.type === "peer-unavailable") { if (!hosting) fail("No game found with that code. Check it, and that you both have the newest page."); }
      else if (e.type === "browser-incompatible") fail("This browser can't connect to friends.");
      else if (!hosting || status !== "ready") fail(NOBODY);
    });
  }
  function close(b) { try { b.destroy(); } catch (e) {} }
  function live() { for (var k in peers) if (peers[k].open) return true; return false; }

  // ── One friend ─────────────────────────────────────────────────────────────
  // Two lanes on one connection: "sure" arrives, in order; "fast" may be dropped.
  function wire(id, c, ready) {
    var p = { id: id, sure: c, fast: null, open: false, heard: Date.now(), born: Date.now() };
    c.on("open", function () {
      p.fast = c.peerConnection.createDataChannel("fast", { ordered: false, maxRetransmits: 0, negotiated: true, id: 100 });
      p.fast.onmessage = function (e) { hear(e.data); };
      p.open = true;
      p.heard = Date.now();
      ready(p);
    });
    c.on("data", hear);
    c.on("close", function () { gone(p); });
    c.on("error", function () { gone(p); });
    function hear(d) {
      if (peers[id] !== p) return;
      p.heard = Date.now();
      if (d === "!") return;                // still here
      if (d === "!bye") gone(p);
      else if (d === "!full") { if (!hosting) fail("That game is full."); }
      // The marks between events must not come from outside, nor a zero, which would end the lot.
      else if (typeof d !== "string" || d.length > LONGEST || /[\x00\x1e\x1f]/.test(d)) return;
      else if (events.length < BACKLOG) emit("M", id, d);
      else gone(p);                         // nobody talks this much: something is wrong at the other end
    }
    return p;
  }
  function greet(c) {
    var n = 0; for (var k in peers) n++;
    if (n >= MOST || peers[c.peer]) {
      c.on("open", function () { c.send("!full"); setTimeout(function () { c.close(); }, 1000); });
      return;
    }
    peers[c.peer] = wire(c.peer, c, function (p) { emit("C", p.id); });
  }
  function gone(p, why) {
    if (peers[p.id] !== p) return;
    delete peers[p.id];
    try { p.sure.close(); } catch (e) {}
    if (p.open) emit("D", p.id);
    else if (!hosting) fail(why || "Couldn't connect. One of the networks may be blocking direct play.");
  }

  // ── What the game calls ────────────────────────────────────────────────────
  function host() {
    stop();
    hosting = true; code = random(6); status = "Getting a code";
    begin();
    giveUp = setTimeout(function () { if (status !== "ready") fail(NOBODY); }, PATIENCE); // one that never answers looks like one still thinking
    open(PREFIX + code, function () { status = "ready"; });
  }
  function join(typed) {
    stop();
    code = String(typed || "").toUpperCase().replace(/[^0-9A-Z]/g, "");
    if (code.length !== 6) { fail("A code has six letters and numbers."); return; }
    status = "Connecting";
    begin();
    giveUp = setTimeout(function () { if (!live()) fail("Couldn't connect. One of the networks may be blocking direct play."); }, PATIENCE);
    var to = PREFIX + code;
    open(undefined, function () {
      if (peers[to]) return;
      peers[to] = wire(to, broker.connect(to, { reliable: true, serialization: "raw" }), function (p) { clearTimeout(giveUp); status = "ready"; emit("C", p.id); });
    });
  }
  function send(id, msg, sure) {
    var p = peers[id];
    if (!p || !p.open) return;
    // Late news is no news: the fast lane skips a beat rather than queue.
    if (!sure && (p.fast.readyState !== "open" || p.fast.bufferedAmount > 65536)) return;
    try { (sure ? p.sure : p.fast).send(msg); } catch (e) {}
  }
  function stop() {
    clearTimeout(giveUp);
    var old = peers, b = broker;
    peers = {}; broker = null;
    for (var k in old) if (old[k].open) try { old[k].sure.send("!bye"); } catch (e) {}
    if (b) setTimeout(function () { close(b); }, 200); // let the goodbye out
    hosting = false; code = ""; status = ""; events = [];
    end();
  }
  function pulse() {
    var now = Date.now();
    if (now - beat < 2000) return;
    // If this page itself froze (a world being built, a busy computer), the
    // silence was ours: what friends said meanwhile is still in the queue.
    if (now - beat > 5000) for (var f in peers) { peers[f].born += now - beat; peers[f].heard = now; }
    beat = now;
    for (var k in peers) {
      var p = peers[k];
      if (p.open) { send(k, "!", true); if (now - p.heard > QUIET) gone(p); }
      else if (now - p.born > PATIENCE) gone(p);
    }
  }
  window.addEventListener("pagehide", function () { if (hosting || live()) stop(); });

  // ── Awake in the background ────────────────────────────────────────────────
  // A browser stops drawing a tab nobody is looking at, which would freeze the
  // host's world for everyone. While friends are aboard a worker's clock, which
  // is not slowed down, runs the frames instead.
  var real = window.requestAnimationFrame.bind(window), unreal = window.cancelAnimationFrame.bind(window);
  var waiting = {}, frame = 0, worker = null;
  window.requestAnimationFrame = function (cb) {
    var id = ++frame;
    waiting[id] = { cb: cb, id: real(function (t) { if (waiting[id]) { delete waiting[id]; cb(t); } }) };
    return id;
  };
  window.cancelAnimationFrame = function (id) { if (waiting[id]) { unreal(waiting[id].id); delete waiting[id]; } };
  function begin() {
    beat = Date.now();
    if (worker) return;
    try {
      worker = new Worker(URL.createObjectURL(new Blob(["setInterval(function(){postMessage(0)},33)"], { type: "text/javascript" })));
      worker.onmessage = function () {
        pulse();
        if (!document.hidden) return;
        var now = waiting; waiting = {};
        for (var k in now) { unreal(now[k].id); now[k].cb(performance.now()); }
      };
    } catch (e) { worker = { t: setInterval(pulse, 1000), terminate: function () { clearInterval(this.t); } }; }
  }
  function end() { if (worker) worker.terminate(); worker = null; }

  window.StarNet = {
    host: host, join: join, stop: stop, send: send,
    code: function () { return code; }, status: function () { return status; },
    invited: function () { var m = /[?&]join=([0-9A-Za-z-]+)/.exec(location.search); return m ? m[1] : ""; },
    link: function () { return location.origin + location.pathname + "?join=" + code; },
    poll: function () { if (!events.length) return ""; var all = events.join("\x1e"); events = []; return all; }
  };
})();
