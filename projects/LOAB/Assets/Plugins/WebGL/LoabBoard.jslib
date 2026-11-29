// LOAB's bridge to the Orion Arcade leaderboards (window.OrionArcade, see site/assets/saves.js).
// Requests are asynchronous in the page; Unity polls for the JSON result by request id.
mergeInto(LibraryManager.library, {
  LoabBoard_Request: function (kind, board, score, detail) {
    var w = window;
    w.__loabBoard = w.__loabBoard || { next: 1, results: {} };
    var st = w.__loabBoard, id = st.next++;
    var k = UTF8ToString(kind), b = UTF8ToString(board), d = UTF8ToString(detail);
    var done = function (obj) { st.results[id] = JSON.stringify(obj); };
    var A = w.OrionArcade;
    if (!A || !A.topScores) { done({ error: "Leaderboards need the Orion Arcade page." }); return id; }
    var top = function () { return A.topScores(b, 10); };
    var p = k === "submit"
      ? A.submitScore(b, score, d).then(function (r) { return top().then(function (t) { return { best: r.best, top: t }; }); })
      : top().then(function (t) { return { best: -1, top: t }; });
    p.then(done, function (e) { done({ error: String((e && e.message) || e) }); });
    return id;
  },

  LoabBoard_Poll: function (id) {
    var st = window.__loabBoard;
    if (!st || !(id in st.results)) return 0;
    var json = st.results[id];
    delete st.results[id];
    var size = lengthBytesUTF8(json) + 1;
    var buffer = _malloc(size);
    stringToUTF8(json, buffer, size);
    return buffer;
  },

  LoabBoard_SignedIn: function () {
    return window.OrionArcade && window.OrionArcade.isSignedIn() ? 1 : 0;
  },

  LoabBoard_SignIn: function () {
    if (window.OrionArcade && window.OrionArcade.signIn) window.OrionArcade.signIn();
  },
});
