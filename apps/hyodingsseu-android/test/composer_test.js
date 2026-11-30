// 효딩쓰 휴대폰 화면 — 입력칸: 한 줄이면 버튼 사이, 두 줄이 되면 버튼 폭까지 넓어지고 버튼은 아랫줄 (2026-11-30). node composer_test.js
// 가짜 PC(효딩쓰 창구)를 직접 띄우고 헤드리스 Edge 로 web/ 을 연다. 실제 대화·서버에는 아무것도 보내지 않는다.
//   node unread_test.js            (Node 22+ · Edge 필요)
const { spawn } = require('child_process');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');

const WEB = path.resolve('C:/tmp/webedit/apps/hyodingsseu-android/web');
const SHOTS = process.env.SHOTS || '';
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(p => fs.existsSync(p));
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };
const sleep = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, total = 0;
const check = (label, ok, extra) => { total++; if (ok) pass++; console.log((ok ? 'PASS ' : 'FAIL ') + label + (ok ? '' : ' — ' + JSON.stringify(extra))); };

// ── 가짜 PC ─────────────────────────────
const WEB_VERSION = (fs.readFileSync(path.join(WEB, 'app.js'), 'utf8').match(/WEB_VERSION\s*=\s*'([^']+)'/) || [])[1];
const desk = { boot: 'b0', log: [], webver: WEB_VERSION };           // webver: 서버가 알려 주는 화면 버전(배포가 web_version.txt 에 적는 것)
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

// ── 말 만들기 ───────────────────────────
const T0 = 1760700000;
let midN = 0;
const mid = () => ('000000000000' + (++midN).toString(16)).slice(-12);
const longText = tag => tag + '\n' + Array.from({ length: 14 }, (_, i) => '줄 ' + (i + 1) + ' — 알림 내용이 이어집니다. 자세한 설명이 한 줄씩 들어갑니다.').join('\n');
const E = {
  user: (ts, text) => ({ type: 'user', text, origin: 'typed', ts, mid: mid() }),
  ai: (ts, text) => ({ type: 'text', text, ts, mid: mid() }),
  inc: (ts, text, extra) => Object.assign({ type: 'incoming', kind: 'phone_out', from: '제휴 제안', text, buttons: [], ts, mid: mid() }, extra || {}),
};
const READ = [];
for (let i = 1; i <= 16; i++) READ.push(i % 3 === 0 ? E.inc(T0 + i * 10, 'R' + i + ' 지난 알림') : i % 2 ? E.user(T0 + i * 10, 'R' + i + ' 내가 한 말') : E.ai(T0 + i * 10, 'R' + i + ' 효딩쓰 답'));
const LAST_READ = T0 + 160;
const UNREAD = [E.inc(T0 + 1010, longText('U1 제휴 제안'), { buttons: [['승인', 'prop:abc123:ok'], ['보류', 'prop:abc123:hold']] }),
  E.ai(T0 + 1020, longText('U2 효딩쓰 답')), E.inc(T0 + 1030, 'U3 짧은 알림'), E.inc(T0 + 1040, longText('U4 깃허브 추천')),
  E.ai(T0 + 1050, 'U5 짧은 답'), E.inc(T0 + 1060, longText('U6 마지막 알림'))];
const LAST_TS = T0 + 1060;

// ── 브라우저 ────────────────────────────
async function main() {
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const base = 'http://127.0.0.1:' + server.address().port;
  const port = 9300 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'comp-'));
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
    async function openApp(events) {
      await ctl('reset', { events });
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); localStorage.setItem('seenTs', '" + LAST_READ + "'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1300);
    }
    const geo = () => ev(`(() => { const R = s => { const e = document.querySelector(s); if (!e) return null; const r = e.getBoundingClientRect(); return { l: Math.round(r.left), r: Math.round(r.right), t: Math.round(r.top), b: Math.round(r.bottom), w: Math.round(r.width), h: Math.round(r.height) }; };
      const ta = document.querySelector('.row.twoable textarea'), row = document.querySelector('.row.twoable');
      return { ta: R('.row.twoable textarea'), plus: R('.row.twoable .plus'), mic: R('.row.twoable .mic'), send: R('.row.twoable .send'), comp: R('.composer'),
        wide: row.classList.contains('wide'), focused: document.activeElement === ta, ov: getComputedStyle(ta).overflowY, val: ta.value.length,
        sw: document.documentElement.scrollWidth, vw: innerWidth }; })()`);
    const type = async text => { await send('Input.insertText', { text }); await sleep(120); };
    const setVal = async v => { await ev("(() => { const ta = document.querySelector('.row.twoable textarea'); ta.value = " + JSON.stringify(v) + "; ta.dispatchEvent(new Event('input', { bubbles: true })); })()"); await sleep(120); };

    for (const dark of [false, true]) {
      for (const w of [422, 360, 320]) {
        await view(w, 800, dark);
        await openApp(READ.slice(0, 6));
        const tag = (dark ? 'dark' : 'light') + '_' + w;
        let g = await geo();
        check(tag + ' 처음엔 한 줄 모양(버튼 사이 입력칸)', g.ta && !g.wide && g.ta.l >= g.plus.r && g.ta.r <= g.mic.l && Math.abs(g.ta.b - g.send.b) <= 1 && g.ta.h === 44, g);
        const baseline = { plusL: g.plus.l, sendR: g.send.r, micL: g.mic.l, sendB: g.send.b };
        await ev("document.querySelector('.row.twoable textarea').focus(); 0");
        await type('안녕');
        g = await geo();
        check(tag + ' 짧은 글은 그대로 한 줄 모양', !g.wide && g.ta.h <= 46 && g.ta.l >= g.plus.r, g);
        await type('하세요 대표님 오늘은 날씨가 정말 좋네요 그래서 긴 글을 써 봅니다 두 줄이 넘어가면 어떻게 되나요');
        g = await geo();
        check(tag + ' 두 줄이 되면 넓은 모양(.wide)', g.wide, g);
        check(tag + ' 입력칸이 버튼 폭까지(양쪽 끝 14px 안쪽)', g.ta.l <= 14 && g.ta.r >= g.vw - 14, g);
        check(tag + ' 버튼은 입력칸 아랫줄에', g.plus.t >= g.ta.b && g.mic.t >= g.ta.b && g.send.t >= g.ta.b, g);
        check(tag + ' 버튼 자리·바닥 위치는 그대로', g.plus.l === baseline.plusL && g.send.r === baseline.sendR && g.mic.l === baseline.micL && g.send.b === baseline.sendB, { g, baseline });
        check(tag + ' 모양이 바뀌어도 입력 중(포커스 유지)', g.focused, g);
        check(tag + ' 가로 넘침 없음', g.sw <= g.vw, g);
        await shot('comp_wide_' + tag);
        await type('\n둘째 줄\n셋째 줄\n넷째 줄\n다섯째 줄\n여섯째 줄\n일곱째 줄');
        g = await geo();
        check(tag + ' 여러 줄 — 최대 135px 안에서 안쪽 스크롤', g.ta.h <= 135 && g.ov === 'auto', g);
        check(tag + ' 여러 줄 — 여전히 넓은 모양·버튼 맨 아래', g.wide && g.send.b === baseline.sendB && g.plus.t >= g.ta.b, g);
        await setVal('가');
        g = await geo();
        check(tag + ' 한 글자 남아도 넓은 모양 유지(오락가락 방지)', g.wide && g.val === 1, g);
        await setVal('');
        g = await geo();
        check(tag + ' 다 지우면 한 줄 모양으로 복귀', !g.wide && g.ta.h <= 46 && g.ta.l >= g.plus.r && g.ta.r <= g.mic.l, g);
        await type('다시 긴 글을 써서 넓은 모양으로 만들어 봅니다 아주아주 길게 길게 길게 이어서 씁니다 두 줄 이상');
        g = await ev(`(() => { const row = document.querySelector('.row.twoable'); row.classList.add('vox'); const s = row.querySelector('.rec-strip'); s.hidden = false; row.querySelector('textarea').hidden = true;
          const R = q => { const r = row.querySelector(q).getBoundingClientRect(); return { l: Math.round(r.left), r: Math.round(r.right), t: Math.round(r.top), b: Math.round(r.bottom) }; };
          const out = { strip: R('.rec-strip'), plus: R('.plus'), mic: R('.mic'), send: R('.send') }; return out; })()`);
        check(tag + ' 녹음 띠가 뜨면 + · 띠 · 마이크 · 보내기가 한 줄', g.strip.l >= g.plus.r && g.strip.r <= g.mic.l && Math.abs(g.strip.t - g.plus.t) <= 1, g);
        await shot('comp_vox_' + tag);
      }
    }
    await view(422, 800, false);
    check('화면 오류 없음', errors.length === 0, errors);
  } catch (e) {
    total++; console.log('ERROR ' + (e && e.stack || e));
  }
  console.log('RESULT ' + pass + '/' + total);
  try { ws.close(); } catch (e) { /* 이미 닫힘 */ }
  edge.kill(); server.close();
  setTimeout(() => { try { fs.rmSync(prof, { recursive: true, force: true }); } catch (e) { /* 임시 */ } process.exit(pass === total ? 0 : 1); }, 1500);
}
main();
