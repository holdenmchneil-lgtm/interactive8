using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using Interactive8.Game;

namespace Interactive8.Overlay;

/// <summary>
/// Tiny local web server. Add http://localhost:PORT/ as an OBS Browser Source (vertical about 420x520; horizontal about 1100x170)
/// to show gil, party HP, the active encounter effect and the latest viewer actions.
/// </summary>
public sealed class OverlayServer
{
    private readonly Ff8Game _game;
    private readonly EventFeed _feed;
    private readonly ChatLog _chat;
    private readonly Settings _settings;
    private readonly int _port;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public OverlayServer(Ff8Game game, EventFeed feed, ChatLog chat, Settings settings)
    {
        _game = game;
        _feed = feed;
        _chat = chat;
        _settings = settings;
        _port = settings.OverlayPort;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{_port}/");
        try
        {
            listener.Start();
        }
        catch (HttpListenerException ex)
        {
            AppLog.Write($"[overlay] couldn't listen on port {_port}: {ex.Message}");
            return;
        }

        AppLog.Write($"[overlay] OBS browser source: http://localhost:{_port}/");
        using var reg = ct.Register(() => { try { listener.Stop(); } catch { } });

        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try { ctx = await listener.GetContextAsync(); }
            catch { break; }
            _ = Task.Run(() => Handle(ctx));
        }
    }

    private void Handle(HttpListenerContext ctx)
    {
        try
        {
            var path = ctx.Request.Url?.AbsolutePath ?? "/";
            if (path.StartsWith("/img/", StringComparison.Ordinal))
            {
                ServeImage(ctx, path[5..]);
                return;
            }

            string body, type = "text/html; charset=utf-8";
            if (path == "/state")
            {
                var snap = _game.Snapshot();
                var state = new
                {
                    game = snap,
                    area = GameAssets.AreaName(snap.AreaId) ?? "",
                    feed = _feed.Recent(6),
                    chat = _chat.Recent(40),
                    layout = _settings.OverlayLayout,
                    color = ColorPresets.ThemeFor(_settings),
                };
                body = JsonSerializer.Serialize(state, Json);
                type = "application/json";
            }
            else if (path == "/chat" && _settings.ChatBoxEnabled) body = Assemble(ChatPage);
            else if (path == "/blank" && _settings.BlankSourceEnabled) body = Assemble(BlankPage);
            else if (path == "/") body = Assemble(Page);
            else
            {
                ctx.Response.StatusCode = 404;
                body = "Not found (is this source enabled on the Overlay tab?)";
                type = "text/plain; charset=utf-8";
            }

            var bytes = Encoding.UTF8.GetBytes(body);
            ctx.Response.ContentType = type;
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        }
        catch { /* client went away */ }
        finally
        {
            try { ctx.Response.Close(); } catch { }
        }
    }

    private static string Assemble(string page) => page.Replace("/*COMMON_CSS*/", CommonCss).Replace("/*COMMON_JS*/", CommonJs);

    private static readonly string[] IconDirs = { GameAssets.IconDir };

    /// <summary>Serves the portraits (face-0.png ... face-7.png) the app extracted from the player's own game files.</summary>
    private static void ServeImage(HttpListenerContext ctx, string name)
    {
        try
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^face-[0-7]\.png$"))
            {
                foreach (var dir in IconDirs)
                {
                    var file = Path.Combine(dir, name);
                    if (!File.Exists(file)) continue;
                    var data = File.ReadAllBytes(file);
                    ctx.Response.ContentType = "image/png";
                    ctx.Response.Headers["Cache-Control"] = "max-age=60";
                    ctx.Response.ContentLength64 = data.Length;
                    ctx.Response.OutputStream.Write(data, 0, data.Length);
                    return;
                }
            }
            ctx.Response.StatusCode = 404;
        }
        catch { }
        finally { try { ctx.Response.Close(); } catch { } }
    }

    private const string CommonCss = """
  :root { --bg: linear-gradient(to right, #000050, #000020); --bg-top: linear-gradient(to right, #0000b0, #000080);
          --border: rgba(225,230,255,.85); --text: #fff; --sub: rgba(0,0,40,.4); --tag: rgba(0,0,40,.5); }
  body { color: var(--text); }
  .panel, .win { position: relative; isolation: isolate; border: 2px solid var(--border); border-radius: 8px;
                 background: var(--bg); text-shadow: 1px 1px 2px #000; }
  .panel::before, .win::before { content: ""; position: absolute; inset: 0; z-index: -1; border-radius: 6px;
                 background: var(--bg-top);
                 -webkit-mask-image: linear-gradient(to bottom, #000, transparent);
                 mask-image: linear-gradient(to bottom, #000, transparent); }
""";

    private const string CommonJs = """
  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined) e.textContent = text;
    return e;
  }
  function applyColor(t) {
    if (!t || !t.bg) return;
    var r = document.documentElement.style;
    r.setProperty('--bg', t.bg); r.setProperty('--bg-top', t.bgTop); r.setProperty('--border', t.border);
    r.setProperty('--text', t.text); r.setProperty('--sub', t.sub); r.setProperty('--tag', t.tag);
  }
  var nameColors = ['#ff7f7f','#ffb347','#ffe066','#8fe88f','#7fe0e0','#8fb8ff','#c9a0ff','#ff9fd0'];
  function nameColor(n) { var h = 0; for (var i = 0; i < n.length; i++) h = (h * 31 + n.charCodeAt(i)) >>> 0; return nameColors[h % nameColors.length]; }
  function startPolling(render) {
    function poll() {
      fetch('/state').then(function (r) { return r.json(); })
        .then(function (s) { applyColor(s.color); render(s); }).catch(function () {})
        .finally(function () { setTimeout(poll, 1000); });
    }
    poll();
  }
""";

    private const string BlankPage = """
<!doctype html>
<html>
<head>
<meta charset="utf-8">
<title>Interactive8 blank window</title>
<style>
  html, body { margin: 0; height: 100%; background: transparent; }
  * { box-sizing: border-box; }
  /*COMMON_CSS*/
  .win { position: absolute; inset: 4px; }
</style>
</head>
<body>
<div class="win"></div>
<script>
/*COMMON_JS*/
  startPolling(function () {});
</script>
</body>
</html>
""";

    private const string ChatPage = """
<!doctype html>
<html>
<head>
<meta charset="utf-8">
<title>Interactive8 chat</title>
<style>
  html, body { margin: 0; height: 100%; overflow: hidden; background: transparent;
               font-family: "Segoe UI", Arial, sans-serif; color: #fff; }
  * { box-sizing: border-box; }
  /*COMMON_CSS*/
  /* Fixed-size box: it always fills the browser source, and messages scroll up out of the top. */
  .win { position: absolute; inset: 4px; overflow: hidden; display: flex; flex-direction: column; justify-content: flex-end;
         padding: 8px 12px; font-size: 18px; line-height: 1.3; }
  .msg { padding: 2px 0; overflow-wrap: anywhere; }
  .msg b { font-weight: 600; }
</style>
</head>
<body>
<div class="win" id="box"></div>
<script>
/*COMMON_JS*/
  var size = parseInt(new URLSearchParams(location.search).get('font'), 10);
  if (size > 6) document.getElementById('box').style.fontSize = size + 'px';
  var last = '';
  startPolling(function (state) {
    var key = JSON.stringify(state.chat);
    if (key === last) return;
    last = key;
    var box = document.getElementById('box');
    box.replaceChildren();
    state.chat.forEach(function (m) {
      var line = el('div', 'msg');
      var u = el('b', '', m.user);
      u.style.color = nameColor(m.user);
      line.appendChild(u);
      line.appendChild(document.createTextNode(': ' + m.text));
      box.appendChild(line);
    });
  });
</script>
</body>
</html>
""";

    private const string Page = """
<!doctype html>
<html>
<head>
<meta charset="utf-8">
<title>Interactive8 overlay</title>
<style>
  html, body { margin: 0; background: transparent; font-family: "Segoe UI", Arial, sans-serif; color: #fff; overflow: hidden; }
  * { box-sizing: border-box; }
  /*COMMON_CSS*/
  /* Everything has a fixed size so the overlay never jumps when values change. */
  .bar { height: 6px; background: rgba(255,255,255,.2); border-radius: 3px; overflow: hidden; }
  .bar > div { height: 100%; width: 0; background: #6fe86f; }
  .bar > div.low { background: #f0c040; }
  .bar > div.crit { background: #f05050; }
  .card { display: flex; align-items: center; min-width: 0; overflow: hidden; }
  .card.empty > * { visibility: hidden; }
  .face { flex: none; background-size: 100% 100%; background-repeat: no-repeat; image-rendering: pixelated;
          border-radius: 3px; background-color: var(--sub); }
  .info { flex: 1; min-width: 0; }
  .top { display: flex; justify-content: space-between; align-items: baseline; gap: 6px; }
  .name { font-weight: 600; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .lv { color: #4fd8d8; margin-left: 6px; font-weight: 400; }
  .hp { white-space: nowrap; flex: none; }
  .hp b { color: #4fd8d8; font-weight: 600; }
  .gilbox { display: flex; flex-direction: column; justify-content: center; align-items: center; }
  .gil { white-space: nowrap; }
  .effect { color: #ffd966; font-weight: 600; font-size: 12px; height: 16px; line-height: 16px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 100%; }
  .strip { display: flex; align-items: center; justify-content: space-between; gap: 10px; height: 36px; padding: 0 10px; }
  .strip .tag { background: var(--tag); padding: 2px 10px; border-radius: 3px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .strip #area { max-width: 70%; }

  /* ---------- vertical ---------- */
  body.vertical .wrap { width: 420px; padding: 8px; }
  body.vertical #main { padding: 8px 12px; }
  body.vertical .cards { height: 186px; }
  body.vertical .card { height: 62px; gap: 8px; }
  body.vertical .face { width: 36px; height: 54px; }
  body.vertical .name { font-size: 16px; }
  body.vertical .hp { font-size: 14px; }
  body.vertical .bar { margin-top: 5px; }
  body.vertical .gilbox { height: 52px; border-top: 1px solid rgba(160,170,255,.3); font-size: 18px; }
  body.vertical .strip { margin-top: 8px; font-size: 14px; }

  /* ---------- horizontal (Interactive Seven style bar) ---------- */
  body.horizontal .wrap { width: 1100px; padding: 6px; }
  body.horizontal #main { display: flex; gap: 6px; padding: 6px; height: 110px; }
  body.horizontal .cards { display: flex; gap: 6px; flex: 1; min-width: 0; }
  body.horizontal .card { flex: 1 1 0; min-width: 0; gap: 10px; padding: 8px 10px; height: 98px;
                          background: var(--sub); border: 1px solid rgba(160,170,255,.35); border-radius: 4px; }
  body.horizontal .card.empty { opacity: .45; }
  body.horizontal .face { width: 48px; height: 72px; }
  body.horizontal .name { font-size: 18px; }
  body.horizontal .hp { font-size: 14px; }
  body.horizontal .bar { margin-top: 8px; }
  body.horizontal .gilbox { width: 150px; flex: none; background: var(--sub); border-radius: 4px; font-size: 20px; }
  body.horizontal .strip { margin-top: 6px; font-size: 15px; }
</style>
</head>
<body class="vertical">
<div class="wrap">
  <div class="panel" id="main">
    <div class="cards" id="party"></div>
    <div class="gilbox"><div class="gil" id="gil">-</div><div class="effect" id="effect"></div></div>
  </div>
  <div class="panel strip">
    <span class="tag" id="area"></span>
    <span class="tag" id="time"></span>
  </div>
</div>
<script>
/*COMMON_JS*/
  var forced = new URLSearchParams(location.search).get('layout');
  var cards = [];
  var party = document.getElementById('party');
  for (var i = 0; i < 3; i++) {
    var card = el('div', 'card empty');
    var face = el('div', 'face');
    var info = el('div', 'info');
    var topRow = el('div', 'top');
    var nm = el('span', 'name');
    var lv = el('span', 'lv');
    nm.appendChild(document.createTextNode('')); nm.appendChild(lv);
    var hp = el('span', 'hp');
    var hpb = el('b', '', 'HP ');
    var hpt = document.createTextNode('');
    hp.appendChild(hpb); hp.appendChild(hpt);
    topRow.appendChild(nm); topRow.appendChild(hp);
    var bar = el('div', 'bar'); var fill = el('div'); bar.appendChild(fill);
    info.appendChild(topRow); info.appendChild(bar);
    card.appendChild(face); card.appendChild(info);
    party.appendChild(card);
    cards.push({ card: card, face: face, nm: nm, lv: lv, hpt: hpt, fill: fill, faceId: -1 });
  }

  function pad(n) { return (n < 10 ? '0' : '') + n; }
  function clock(sec) { sec = Math.max(0, sec | 0); return pad(Math.floor(sec / 3600)) + ':' + pad(Math.floor(sec / 60) % 60) + ':' + pad(sec % 60); }

  function setFace(c, id) {
    if (c.faceId === id) return;
    c.faceId = id;
    c.face.style.backgroundImage = 'none';
    var img = new Image();
    img.onload = function () { if (c.faceId === id) c.face.style.backgroundImage = 'url(' + img.src + ')'; };
    img.src = '/img/face-' + id + '.png';
  }

  var lastKey = '';
  function render(state) {
    var key = JSON.stringify(state);
    if (key === lastKey) return;
    lastKey = key;

    var layout = (forced || state.layout || 'vertical').toLowerCase();
    var cls = layout === 'horizontal' ? 'horizontal' : 'vertical';
    if (document.body.className !== cls) document.body.className = cls;

    var g = state.game;
    document.getElementById('gil').textContent = g.attached
      ? Number(g.gil).toLocaleString() + ' Gil' : 'FF8 not running';

    // Tiles are tied to party slots: a lone character in the bottom slot shows in the last tile.
    var bySlot = [null, null, null];
    g.party.forEach(function (m) { if (m.slot >= 0 && m.slot < 3) bySlot[m.slot] = m; });
    cards.forEach(function (c, i) {
      var m = bySlot[i];
      c.card.classList.toggle('empty', !m);
      if (!m) return;
      setFace(c, m.id);
      c.nm.firstChild.nodeValue = m.name;
      c.lv.textContent = m.level > 0 ? 'LV ' + m.level : '';
      c.hpt.nodeValue = m.maxHp > 0 ? m.hp + ' / ' + m.maxHp : String(m.hp);
      var pct = m.maxHp > 0 ? Math.max(0, Math.min(100, 100 * m.hp / m.maxHp)) : 100;
      c.fill.style.width = pct + '%';
      c.fill.className = pct < 15 ? 'crit' : pct < 40 ? 'low' : '';
    });

    document.getElementById('effect').textContent = g.effect ? g.effect + ' ' + g.effectSecondsLeft + 's' : '';
    document.getElementById('area').textContent = g.attached ? (state.area || '') : '';
    document.getElementById('time').textContent = g.attached ? clock(g.playTimeSeconds) : '';
  }
  startPolling(render);
</script>
</body>
</html>
""";
}