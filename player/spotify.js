// VinylPlayer <-> Spotify. The app (main.swift) runs nowplaying.sh (osascript) on an adaptive interval and calls
// window.update(raw); commands go back through the "cmd" message handler, which runs
// osascript: playpause / next track / previous track / set player position / set sound volume.
window.VP_SPOTIFY = (function () {
  const num = (s) => { const n = parseFloat(String(s || "").replace(",", ".")); return isFinite(n) ? n : 0; };
  let player = "spotify";
  function parse(raw) {
    const f = String(raw || "").trim().split("\u001f");
    player = f[0] && f[0] !== "none" ? f[0] : "spotify";
    return { player: f[0] || "none", state: f[1] || "stopped", title: f[2] || "", artist: f[3] || "", album: f[4] || "",
             art: f[5] || "", pos: num(f[6]), dur: num(f[7]), vol: f[8] === undefined || f[8] === "" ? null : num(f[8]) };
  }
  function send(cmd, value, value2) {
    if (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.cmd)
      window.webkit.messageHandlers.cmd.postMessage({ app: player, cmd, value: value || 0, value2: value2 || 0 });
  }
  return {
    parse,
    playpause: () => send("playpause"), next: () => send("next"), previous: () => send("prev"),
    seek: (seconds) => send("seek", seconds), volume: (v) => send("volume", Math.round(v)),
    editEngraving: () => send("engrave"),
    menu: () => send("menu"),                              // the app shows its own right-click menu
    moveBy: (dx, dy) => send("moveby", dx, dy), moveEnd: () => send("moveend"),   // the app shows its own text box and calls window.setEngraving()
  };
})();
