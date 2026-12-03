// 효딩쓰 휴대폰 화면 — 사진첩 맨 위 「폰 사진 자동 백업」 알림 줄 · 처음 한 번 자동으로 켜기 · 상태를 PC 에 알리기 (2026-12-03). node backup_bar_test.js
// 가짜 PC(효딩쓰 창구)와 가짜 앱 다리(window.Capacitor.Plugins.DeskNative)를 쓴다 — 실제 폰·서버·사진에는 아무것도 하지 않는다.
const { spawn } = require('child_process');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');

const WEB = path.resolve(__dirname, '..', 'web');
const SHOTS = process.env.SHOTS || '';
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(p => fs.existsSync(p));
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.json': 'application/json', '.webmanifest': 'application/manifest+json' };
const sleep = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, total = 0;
const check = (label, ok, extra) => { total++; if (ok) pass++; console.log((ok ? 'PASS ' : 'FAIL ') + label + (ok ? '' : ' — ' + JSON.stringify(extra).slice(0, 500))); };

// ── 가짜 PC ─────────────────────────────
const WEB_VERSION = (fs.readFileSync(path.join(WEB, 'app.js'), 'utf8').match(/WEB_VERSION\s*=\s*'([^']+)'/) || [])[1];
const desk = { boot: 'b0', log: [], webver: WEB_VERSION, reports: [], lists: 0, photos: [] };           // webver: 서버가 알려 주는 화면 버전(배포가 web_version.txt 에 적는 것)
const reset = events => { desk.boot = 'b' + Date.now(); desk.log = events.map((e, i) => ({ seq: i + 1, evt: e })); };
const emit = events => events.forEach(e => desk.log.push({ seq: desk.log.length + 1, evt: e }));
const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };

const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (u.pathname.startsWith('/__ctl/')) {
    let body = '';
    for await (const c of req) body += c;
    const d = body ? JSON.parse(body) : {};
    if (u.pathname === '/__ctl/reset') reset(d.events || []);
    if (u.pathname === '/__ctl/emit') emit(d.events || []);
    if (u.pathname === '/__ctl/webver') desk.webver = d.v;
    if (u.pathname === '/__ctl/peek') return json(res, { reports: desk.reports, lists: desk.lists });
    if (u.pathname === '/__ctl/clear') { desk.reports = []; desk.lists = 0; desk.photos = []; }
    if (u.pathname === '/__ctl/photos') desk.photos = d.items || [];
    return json(res, { ok: true, seq: desk.log.length });
  }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    const seq = desk.log.length;
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: desk.boot, seq, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: desk.log.map(x => x.evt), quick: [], appr: 0 });
    if (sub === 'events') {
      const since = parseInt(u.searchParams.get('since') || '0', 10);
      const wait = Math.min(2, parseFloat(u.searchParams.get('wait') || '0'));
      if (u.searchParams.get('boot') !== desk.boot) return json(res, { reset: true, boot: desk.boot });
      const end = Date.now() + wait * 1000;
      while (desk.log.length <= since && Date.now() < end) await sleep(80);
      const got = desk.log.filter(x => x.seq > since).map(x => Object.assign({}, x.evt, { seq: x.seq }));
      return json(res, { boot: desk.boot, seq: desk.log.length, state: 'idle', events: got, quick: [], appr: 0 });
    }
    if (sub === 'history') return json(res, { items: [], more: false });
    if (sub === 'photos/up/state') { if (u.searchParams.get('rep')) desk.reports.push(Object.fromEntries(u.searchParams)); return json(res, { count: 0, last: 0, bytes: 0 }); }
    if (sub === 'photos/timeline') return json(res, { months: desk.photos.length ? [{ m: '2026-12', n: desk.photos.length }] : [], total: desk.photos.length });
    if (sub === 'photos') { desk.lists++; return json(res, { items: u.searchParams.get('page') > 1 ? [] : desk.photos, more: false, total: desk.photos.length, stats: { photos: desk.photos.length, videos: 0 } }); }
    if (sub === 'office/workers') return json(res, { workers: [] });
    return json(res, { ok: true });
  }
  let rel = u.pathname.replace(/^\/AI\/desk-app\/?/, '') || 'index.html';
  if (rel === 'web_version.txt') {
    if (desk.webver == null) { res.writeHead(404); return res.end('no'); }
    res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-cache' });
    return res.end(desk.webver + '\n');
  }
  const file = path.join(WEB, rel);
  if (!file.startsWith(WEB) || !fs.existsSync(file)) { res.writeHead(404); return res.end('no'); }
  res.writeHead(200, { 'Content-Type': MIME[path.extname(file)] || 'application/octet-stream', 'Cache-Control': 'no-store' });
  res.end(fs.readFileSync(file));
});


// ── 가짜 앱 다리 — 화면이 뜨기 전에 심는다. 시나리오는 localStorage.__scn ─────────────
const MOCK = `(() => {
  if (location.pathname.indexOf('/AI/desk-app') !== 0) return;
  let scn = null; try { scn = JSON.parse(localStorage.getItem('__scn') || 'null'); } catch (e) {}
  if (!scn) return;
  const L = {}, calls = window.__ncalls = [];
  let st = scn.st || null, list = scn.list || [];
  window.__bkEmit = (s, l) => { st = s; if (l) list = l; (L.backup || []).slice().forEach(f => f(s)); };
  const pic = lid => 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="60" height="60"><rect width="60" height="60" fill="hsl(' + (lid.charCodeAt(lid.length - 1) * 47 % 360) + ',55%,55%)"/></svg>');
  const ok = async () => ({});
  const N = { haptic: ok, deviceName: async () => ({ name: '시험폰' }), speak: ok, stop: ok, setBars: ok, pushRegister: async () => ({ granted: false, platform: 'ios' }), pushOpened: ok, saveToPhotos: ok,
    openExternal: async a => { calls.push(['openExternal', a.url]); return {}; },
    addListener: (e, cb) => { (L[e] = L[e] || []).push(cb); return Promise.resolve({ remove() { L[e] = (L[e] || []).filter(f => f !== cb); } }); } };
  if (scn.backup) Object.assign(N, {
    backupStatus: async () => st, backupConfigure: async a => { calls.push(['configure', a.base, a.token]); return st; },
    backupEnable: async a => { calls.push(['enable', a.base, a.token]); st = Object.assign({}, st, scn.afterEnable || {}); return st; },
    backupDisable: async () => { st = Object.assign({}, st, { enabled: false }); return st; }, backupRun: async () => st,
    backupList: async a => { calls.push(['list', a.before]); const all = list.filter(i => !a.before || i.ts < a.before); return { items: all.slice(0, a.limit), more: all.length > a.limit }; },
    backupThumb: async a => ({ data: pic(a.lid) }),
    backupCleanupPlan: async () => ({ video: { n: 0, bytes: 0 }, image: { n: 0, bytes: 0 } }), backupCleanup: async () => ({ video: 0, image: 0, pending: 0, skipped: 0, cancelled: false }) });
  window.Capacitor = { isNativePlatform: () => true, getPlatform: () => 'ios', Plugins: { DeskNative: N } };
})();`;

// ── 브라우저 ────────────────────────────
async function main() {
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const base = 'http://127.0.0.1:' + server.address().port;
  const port = 9300 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'bkbar-'));
  const edge = spawn(EDGE, ['--headless=new', '--remote-debugging-port=' + port, '--user-data-dir=' + prof, '--no-first-run', 'about:blank'], { stdio: 'ignore' });
  let ws, id = 0;
  const pending = {}, errors = [];
  try {
    for (let i = 0; i < 80 && !ws; i++) {
      try { const pg = (await (await fetch('http://127.0.0.1:' + port + '/json')).json()).find(t => t.type === 'page'); if (pg) ws = new WebSocket(pg.webSocketDebuggerUrl); } catch (e) { /* 아직 */ }
      await sleep(250);
    }
    if (ws.readyState !== 1) await new Promise(r => ws.addEventListener('open', r));
    ws.addEventListener('message', m => {
      const d = JSON.parse(m.data);
      if (d.id && pending[d.id]) { pending[d.id](d); delete pending[d.id]; }
      if (d.method === 'Runtime.exceptionThrown') { const x = d.params.exceptionDetails; errors.push(((x.exception || {}).description || x.text || '').split('\n')[0].slice(0, 200)); }
    });
    const send = (method, params = {}) => new Promise(r => { const i = ++id; pending[i] = r; ws.send(JSON.stringify({ id: i, method, params })); });
    const ev = async expr => { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); if (r.result.exceptionDetails) throw new Error(JSON.stringify(r.result.exceptionDetails).slice(0, 300)); return r.result.result.value; };
    await send('Page.enable'); await send('Runtime.enable');
    const ctl = (p, body) => fetch(base + '/__ctl/' + p, { method: 'POST', body: JSON.stringify(body || {}) });
    const view = (w, h, dark) => Promise.all([
      send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 2, mobile: false }),
      send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: dark ? 'dark' : 'light' }] })]);
    const shot = async name => { if (!SHOTS) return; const r = await send('Page.captureScreenshot', { format: 'png' }); fs.mkdirSync(SHOTS, { recursive: true }); fs.writeFileSync(path.join(SHOTS, name + '.png'), Buffer.from(r.result.data, 'base64')); };
    const peek = async () => (await fetch(base + '/__ctl/peek', { method: 'POST', body: '{}' })).json();
    await send('Emulation.setUserAgentOverride', { userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148' });
    await send('Page.addScriptToEvaluateOnNewDocument', { source: MOCK });
    /** scn = null(그냥 브라우저) | {backup:false}(옛 앱) | {backup:true, st:{…}, afterEnable:{…}} · keep = 저장소에 미리 넣어 둘 것 */
    async function openApp(scn, keep) {
      await ctl('reset', { events: [] }); await ctl('clear');
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); sessionStorage.clear(); localStorage.setItem('desk-token', 'mock');" + (scn ? "localStorage.setItem('__scn', " + JSON.stringify(JSON.stringify(scn)) + ");" : '')
        + Object.keys(keep || {}).map(k => "localStorage.setItem(" + JSON.stringify(k) + ", " + JSON.stringify(keep[k]) + ");").join(''));
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1300);
    }
    const openPhotos = async () => { await ev("document.querySelector('.icon.photos').click(); 0"); await sleep(900); };
    const bar = () => ev(`(() => { const b = document.querySelector('.ph-bk'); if (!b) return null; const r = b.getBoundingClientRect(); const go = b.querySelector('.go');
      const tiles = [...b.querySelectorAll('.ph-tile')]; const ring = b.querySelector('.ph-ring'); const hd = b.querySelector('.ph-bk-h');
      return { hidden: b.hidden, warn: b.classList.contains('warn'), live: b.classList.contains('live'), text: (b.querySelector('.tx') || {}).textContent || '', btn: go ? go.textContent : '', w: Math.round(r.width), h: Math.round(r.height),
        head: hd ? hd.querySelector('b').textContent : '', count: hd ? hd.querySelector('small').textContent : '', lids: tiles.map(t => t.dataset.lid), now: tiles.filter(t => t.classList.contains('now')).map(t => t.dataset.lid),
        loaded: tiles.filter(t => { const i = t.querySelector('img'); return i && i.complete && i.naturalWidth > 0; }).length, ringP: ring ? ring.style.getPropertyValue('--p') : null,
        ringIn: ring ? ring.parentElement.dataset.lid : '', plus: (b.querySelector('.ph-plus') || {}).textContent || '', tileW: tiles[0] ? Math.round(tiles[0].getBoundingClientRect().width) : 0,
        sw: document.documentElement.scrollWidth, vw: innerWidth, calls: window.__ncalls || [], auto: localStorage.getItem('bk-auto'), toast: (document.querySelector('.toast') || {}).textContent || '' }; })()`);
    const tapGo = async () => { await ev("document.querySelector('.ph-bk .go').click(); 0"); await sleep(400); };
    const emitBk = async (st, list) => { await ev('window.__bkEmit(' + JSON.stringify(st) + (list ? ', ' + JSON.stringify(list) : '') + '); 0'); await sleep(350); };

    const SINCE = 1795705200;                                   // 2026-11-27 0시(KST)
    const base0 = { enabled: false, since: 0, auth: 'undetermined', done: 0, pending: 0, uploading: null, wifiOnly: false, error: '' };
    const on = o => Object.assign({}, base0, { enabled: true, since: SINCE, auth: 'granted' }, o || {});

    for (const [w, dark] of [[422, false], [360, true]]) {
      const tag = w + (dark ? '다크 ' : ' ');
      await view(w, 820, dark);

      // 1. 옛 앱(백업 기능 없음) — 업데이트 안내, PC 에는 native=0 으로 알림
      await openApp({ backup: false });
      let p = await peek();
      check(tag + '옛 앱: 켜지자마자 PC 에 「백업 기능 없는 앱」이라고 알린다', p.reports.length >= 1 && p.reports[0].native === '0' && p.reports[0].web === WEB_VERSION, p.reports);
      await openPhotos();
      let b = await bar();
      check(tag + '옛 앱: 사진첩 맨 위에 업데이트 안내', b && !b.hidden && b.warn && b.text.includes('TestFlight') && !b.btn, b);
      check(tag + '옛 앱: 가로 넘침 없음', b.sw <= b.vw, b);
      await shot('old_' + tag.trim());

      // 2. 한 번도 켠 적 없음 — 사진첩을 처음 열면 스스로 켠다(한 번만)
      const P = (lid, n, up, kind) => ({ lid, kind: kind || 'image', ts: SINCE + 90000 - n * 60, dur: kind ? 12 : 0, name: lid + (kind ? '.MOV' : '.HEIC'), up: !!up });
      const L3 = [P('a', 0), P('z1', 1, true), P('b', 2), P('z2', 3, true), P('c', 4, 0, 'video')];
      await openApp({ backup: true, st: base0, afterEnable: { enabled: true, since: SINCE, auth: 'granted', pending: 3 }, list: L3 });
      p = await peek();
      check(tag + '처음: 켜질 때 PC 에 「꺼짐」으로 알린다', p.reports.some(r => r.native === '1' && r.en === '0' && r.auth === 'undetermined'), p.reports);
      await openPhotos();
      b = await bar(); p = await peek();
      check(tag + '처음: 자동으로 켠다(주소·열쇠와 함께)', b.calls.filter(c => c[0] === 'enable').length === 1 && b.calls.find(c => c[0] === 'enable')[2] === 'mock' && /\/AI\/api\/desk$/.test(b.calls.find(c => c[0] === 'enable')[1]), b.calls);
      check(tag + '처음: 켠 뒤 「폰 사진 올리는 중 · 3장 남음」 — 단추 없이 그 자리에 사진들', !b.hidden && !b.warn && b.live && b.head === '폰 사진 올리는 중' && b.count === '3장 남음' && !b.btn, b);
      check(tag + '올리는 중: 아직 안 올라간 사진만(올라간 것은 빼고) 그림까지 뜬다', b.lids.join() === 'a,b,c' && b.loaded === 3 && !b.plus, b);
      check(tag + '올리는 중: 사진첩 칸과 같은 크기(4칸) · 가로 넘침 없음', Math.abs(b.tileW - (b.vw - 10) / 4) < 2 && b.sw <= b.vw, b);
      check(tag + '처음: 「켰어요」 알림과 한 번만 시도 표시', b.auto === '1' && b.toast.includes('자동 백업을 켰어요') && b.toast.includes('11월 27일'), b);
      check(tag + '처음: PC 에 「켜짐·권한 있음·3장 대기」로 알린다', p.reports.some(r => r.en === '1' && r.auth === 'granted' && r.pending === '3'), p.reports);
      const lists0 = p.lists;
      await emitBk(on({ pending: 3, uploading: { lid: 'b', name: 'b.HEIC', sent: 50, total: 100 } }));
      b = await bar();
      check(tag + '올리는 중: 지금 올리는 사진이 맨 앞 · 도는 고리(50%)', b.lids.join() === 'b,a,c' && b.now.join() === 'b' && b.ringIn === 'b' && b.ringP === '50', b);
      const nList = b.calls.filter(c => c[0] === 'list').length;
      await emitBk(on({ pending: 3, uploading: { lid: 'b', name: 'b.HEIC', sent: 90, total: 100 } }));
      b = await bar();
      check(tag + '올리는 중: 진행만 바뀌면 고리만 고친다(목록·그림은 그대로)', b.ringP === '90' && b.loaded === 3 && b.calls.filter(c => c[0] === 'list').length === nList, b);
      await shot('uploading_' + tag.trim());
      await emitBk(on({ done: 1, pending: 2 }), [P('a', 0), P('z1', 1, true), P('b', 2, true), P('z2', 3, true), P('c', 4, 0, 'video')]);
      await sleep(300);
      b = await bar();
      check(tag + '올라간 사진은 줄에서 빠진다 · 남은 장수가 준다', b.lids.join() === 'a,c' && b.count === '2장 남음' && !b.now.length, b);
      await emitBk(on({ done: 3, pending: 0 }));
      b = await bar();
      check(tag + '다 올리면 알림 줄이 사라진다', b.hidden, b);
      await sleep(3800);
      p = await peek();
      check(tag + '다 올린 뒤 사진 목록을 스스로 새로 받는다', p.lists > lists0, { lists0, now: p.lists });
      check(tag + '다 올린 것도 PC 에 알린다(대기 0)', p.reports.some(r => r.en === '1' && r.pending === '0' && r.done === '3'), p.reports);

      // 2-2. 많이 밀렸을 때 — 두 줄(8칸)까지만, 마지막 칸에 「+N」 · 아래 사진첩의 올림 표시
      const many = []; for (let i = 0; i < 70; i++) many.push(P('m' + i, i, i % 3 === 0));
      await openApp({ backup: true, st: on({ done: 24, pending: 46, uploading: { lid: 'm1', name: 'm1.HEIC', sent: 1, total: 4 } }), list: many });
      const tn = c => 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="80" height="80"><rect width="80" height="80" fill="' + c + '"/></svg>');
      await ctl('photos', { items: ['#c9d6f2', '#3b4a7a', '#f2e3c9', '#222', '#9fc7a8', '#e8eef9'].map((c, i) => ({ id: 'p' + i, kind: i === 3 ? 'video' : 'image', name: 'IMG_' + i + '.HEIC', day: '2026-12-03', time: '14:0' + i,
        ts: 1796274000 - i * 60, w: 80, h: 80, dur: i === 3 ? 12 : 0, city: '', country: '', up: i !== 4, fav: false, doc: false, thumb: tn(c), view: tn(c), orig: tn(c) })) });
      await openPhotos();
      b = await bar();
      check(tag + '많이 밀림: 8칸까지만 · 마지막 칸에 「+38」 · 지금 올리는 것이 맨 앞', b.live && b.lids.length === 8 && b.lids[0] === 'm1' && b.plus === '+38' && b.count === '46장 남음' && b.ringP === '25', b);
      check(tag + '많이 밀림: 목록은 필요한 만큼만 읽는다(한 번)', b.calls.filter(c => c[0] === 'list').length === 1 && b.sw <= b.vw, b.calls);
      const mark = await ev(`(() => { const t = [...document.querySelectorAll('.ph-body .ph-tile')]; const m = t.map(x => x.querySelector('.ph-up')); const one = m.find(Boolean); if (!one) return { n: t.length };
        const cs = getComputedStyle(one), r = one.getBoundingClientRect(), tr = one.parentElement.getBoundingClientRect();
        return { n: t.length, marks: m.filter(Boolean).length, bg: cs.backgroundColor, w: Math.round(r.width), svg: !!one.querySelector('svg path.c') && !!one.querySelector('svg path.k'), right: Math.round(tr.right - r.right), bottom: Math.round(tr.bottom - r.bottom) }; })()`);
      check(tag + '올림 표시: 폰에서 올린 사진에만 · 초록 동그라미 없이 흰 구름+체크 · 오른쪽 아래', mark.n === 6 && mark.marks === 5 && mark.bg === 'rgba(0, 0, 0, 0)' && mark.svg && mark.w === 18 && mark.right <= 6 && mark.bottom <= 6, mark);
      await shot('many_' + tag.trim());

      // 3. 예전에 켰다가 끈 적이 있으면(since 있음) 스스로 켜지 않는다 — 「켜기」 단추
      await openApp({ backup: true, st: Object.assign({}, base0, { since: SINCE, auth: 'granted' }), afterEnable: { enabled: true, since: SINCE + 86400 } });
      await openPhotos();
      b = await bar();
      check(tag + '끈 적 있음: 스스로 켜지 않고 「꺼져 있어요」 + 켜기', !b.calls.some(c => c[0] === 'enable') && !b.hidden && b.warn && b.text.includes('꺼져 있어요') && b.btn === '켜기' && b.auto === null, b);
      check(tag + '끈 적 있음: 가로 넘침 없음·한 줄에 단추까지', b.sw <= b.vw && b.w <= b.vw, b);
      await shot('off_' + tag.trim());
      await tapGo();
      b = await bar();
      check(tag + '「켜기」를 누르면 켜지고 알림 줄이 사라진다', b.calls.filter(c => c[0] === 'enable').length === 1 && b.hidden && b.toast.includes('자동 백업을 켰어요'), b);

      // 4. 사진 접근이 막힘 — 스스로 켜지 않고 「설정 열기」
      await openApp({ backup: true, st: Object.assign({}, base0, { auth: 'denied' }) });
      await openPhotos();
      b = await bar();
      check(tag + '막힘: 「사진 접근이 막혀」 + 설정 열기(자동 켜기 없음)', !b.calls.some(c => c[0] === 'enable') && b.warn && b.text.includes('사진 접근이 막혀') && b.btn === '설정 열기', b);
      await tapGo();
      b = await bar();
      check(tag + '막힘: 「설정 열기」가 폰 설정을 연다', b.calls.some(c => c[0] === 'openExternal' && c[1] === 'app-settings:'), b.calls);

      // 5. 일부 사진만 허용 · 6. 오류 글 · 7. 모두 올림
      await openApp({ backup: true, st: on({ auth: 'limited', done: 2 }) });
      await openPhotos();
      b = await bar();
      check(tag + '일부만 허용: 경고 + 설정 열기', b.warn && b.text.includes('일부 사진만') && b.btn === '설정 열기', b);
      await openApp({ backup: true, st: on({ pending: 4, error: 'PC 와 연결이 끊겼어요 — 효딩쓰를 다시 연결해 주세요' }) });
      await openPhotos();
      b = await bar(); p = await peek();
      check(tag + '오류: 앱이 준 오류 글 + 자세히', b.warn && b.text.includes('PC 와 연결이 끊겼어요') && b.btn === '자세히', b);
      check(tag + '오류: PC 에 오류 글을 알린다', p.reports.some(r => (r.err || '').includes('PC 와 연결이 끊겼어요')), p.reports);
      await tapGo();
      check(tag + '오류: 「자세히」가 폰 사진 백업 화면을 연다', await ev("[...document.querySelectorAll('.bar.sub .who b')].some(x => x.textContent === '폰 사진 백업')"));
      await openApp({ backup: true, st: on({ done: 12 }) });
      await openPhotos();
      b = await bar();
      check(tag + '모두 올림: 알림 줄 없음', b && b.hidden && !b.calls.some(c => c[0] === 'enable'), b);

      // 8. 한 번 시도한 뒤(bk-auto) 여전히 꺼져 있으면 다시 스스로 켜지 않는다
      await openApp({ backup: true, st: base0, afterEnable: { enabled: true, since: SINCE } }, { 'bk-auto': '1' });
      await openPhotos();
      b = await bar();
      check(tag + '이미 한 번 시도함: 다시 스스로 켜지 않고 「켜기」만', !b.calls.some(c => c[0] === 'enable') && b.btn === '켜기', b);

      // 9. 앱이 아닌 그냥 브라우저 — 알림 줄도, PC 알림도 없다
      await openApp(null);
      await openPhotos();
      b = await bar(); p = await peek();
      check(tag + '브라우저: 알림 줄 없음 · PC 에 알리지 않음', b && b.hidden && p.reports.length === 0, { b, r: p.reports });
    }
    check('잡히지 않은 자바스크립트 오류 없음', errors.length === 0, errors);
  } catch (e) { total++; console.log('ERROR ' + (e && e.stack || e)); }
  console.log('RESULT ' + pass + '/' + total);
  try { ws.close(); } catch (e) { /* 이미 닫힘 */ }
  edge.kill();
  server.close();
  setTimeout(() => { try { fs.rmSync(prof, { recursive: true, force: true }); } catch (e) { /* 임시 */ } process.exit(pass === total ? 0 : 1); }, 1500);
}
main();
