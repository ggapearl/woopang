// 효딩쓰 휴대폰 화면 — 설정 화면도 문서함·승인함처럼 오른쪽 위 X 로 닫힌다 (2026-12-19 대표님). node settings_close_test.js
// 가짜 PC(효딩쓰 창구)를 직접 띄우고 헤드리스 Edge 에 손가락 터치를 흉내 내 넣는다. 실제 대화·서버에는 아무것도 보내지 않는다.
//   SHOTS=<폴더> node settings_close_test.js   (Node 22+ · Edge 필요)
const { spawn } = require('child_process');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');

const WEB = path.resolve(__dirname, '..', 'web');
const SHOTS = process.env.SHOTS || '';
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(p => fs.existsSync(p));
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };
const sleep = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, total = 0;
const check = (label, ok, extra) => { total++; if (ok) pass++; console.log((ok ? 'PASS ' : 'FAIL ') + label + (ok ? '' : ' — ' + JSON.stringify(extra))); };

const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };
const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: 'b0', seq: 0, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: [], appr: 0 });
    if (sub === 'events') { await sleep(300); return json(res, { boot: 'b0', seq: 0, state: 'idle', events: [], quick: [], appr: 0 }); }
    if (sub === 'history') return json(res, { items: [], more: false });
    if (sub === 'office/workers') return json(res, { workers: [] });
    if (sub === 'proposals') return json(res, { items: [], counts: { pending: 0, hold: 0, approved: 0, rejected: 0, revised: 0, revising: 0 }, total: 0, bulk: { busy: false, left: 0, total: 0, last: null } });
    if (sub === 'docs') return json(res, { items: [], pinned: [], more: false });
    return json(res, { ok: true });
  }
  const rel = u.pathname.replace(/^\/AI\/desk-app\/?/, '') || 'index.html';
  const file = path.join(WEB, rel);
  if (!file.startsWith(WEB) || !fs.existsSync(file)) { res.writeHead(404); return res.end('no'); }
  res.writeHead(200, { 'Content-Type': MIME[path.extname(file)] || 'application/octet-stream', 'Cache-Control': 'no-store' });
  res.end(fs.readFileSync(file));
});

async function main() {
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const base = 'http://127.0.0.1:' + server.address().port;
  const port = 9600 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'apa-'));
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
    const view = (w, h, dark) => Promise.all([
      send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 2, mobile: true }),
      send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 }),
      send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: dark ? 'dark' : 'light' }] })]);
    const shot = async name => { if (!SHOTS) return; const r = await send('Page.captureScreenshot', { format: 'png' }); fs.mkdirSync(SHOTS, { recursive: true }); fs.writeFileSync(path.join(SHOTS, name + '.png'), Buffer.from(r.result.data, 'base64')); };
    const rectOf = sel => ev(`(() => { const e = document.querySelector(${JSON.stringify(sel)}); if (!e) return null; const r = e.getBoundingClientRect(); return { l: r.left, r: r.right, t: r.top, b: r.bottom, cx: (r.left + r.right) / 2, cy: (r.top + r.bottom) / 2, w: r.width, h: r.height }; })()`);
    const tapSel = async sel => { const r = await rectOf(sel); await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: r.cx, y: r.cy }] }); await sleep(40); await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] }); await sleep(450); };
    // 맨 위 화면(.page 중 마지막)의 위 줄 — 제목 글자 · 오른쪽 끝 단추의 글자(aria-label) · 왼쪽 끝 단추 · 오른쪽 끝 위치
    const topBar = () => ev(`(() => { const pg = [...document.querySelectorAll('.page')].pop(); if (!pg) return null; const bar = pg.querySelector('.bar.sub'), kids = [...bar.children], last = kids[kids.length - 1], first = kids[0];
      const rr = last.getBoundingClientRect(); return { title: bar.querySelector('.who b').textContent, lastLabel: last.getAttribute('aria-label') || '', firstLabel: first.getAttribute('aria-label') || '', right: Math.round(rr.right), vw: innerWidth, over: document.documentElement.scrollWidth - innerWidth, w: Math.round(rr.width), h: Math.round(rr.height) }; })()`);
    const pages = () => ev("document.querySelectorAll('.page').length");

    async function boot() {
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1400);
    }

    for (const dark of [false, true]) {
      for (const w of [422, 390, 360]) {
        const tag = (dark ? '다크' : '라이트') + w + ' ';
        await view(w, 800, dark);
        await boot();

        // 기준 — 승인함·문서함의 X 위치
        await ev("document.querySelector('.icon.appr').click(); 0"); await sleep(700);
        const ap = await topBar();
        check(tag + '승인함: 오른쪽 끝이 「닫기」', ap && ap.title === '승인함' && ap.lastLabel === '닫기', ap);
        await tapSel('.page .bar.sub button[aria-label="닫기"]');
        check(tag + '승인함 X 를 누르면 닫힌다', (await pages()) === 0);
        await ev("document.querySelector('.icon.docs').click(); 0"); await sleep(700);
        const dp = await topBar();
        check(tag + '문서함: 오른쪽 끝이 「닫기」', dp && dp.title === '문서함' && dp.lastLabel === '닫기', dp);
        await tapSel('.page .bar.sub button[aria-label="닫기"]');
        check(tag + '문서함 X 를 누르면 닫힌다', (await pages()) === 0);

        // 설정 — 같은 자리·같은 모양
        await ev("document.querySelector('.icon.settings').click(); 0"); await sleep(700);
        const sp = await topBar();
        check(tag + '설정: 오른쪽 끝이 「닫기」 · 왼쪽 끝은 뒤로 화살표가 아니다', sp && sp.title === '설정' && sp.lastLabel === '닫기' && sp.firstLabel !== '뒤로', sp);
        check(tag + '설정 X 가 승인함·문서함 X 와 같은 자리·같은 크기', sp && ap && dp && sp.right === ap.right && sp.right === dp.right && sp.w === ap.w && sp.h === ap.h, { sp, ap, dp });
        check(tag + '설정 X 가 화면 안 · 가로 넘침 0', sp && sp.right <= sp.vw && sp.over <= 0, sp);
        await shot('settings_' + tag.trim());
        await tapSel('.page .bar.sub button[aria-label="닫기"]');
        check(tag + '설정 X 를 손가락으로 누르면 닫힌다', (await pages()) === 0, await pages());
        check(tag + '닫은 뒤 첫 화면의 설정 단추가 그대로', await ev("!!document.querySelector('#main .bar button.settings')"));

        // 다시 열어도 정상 (한 번 닫은 뒤)
        await ev("document.querySelector('.icon.settings').click(); 0"); await sleep(700);
        check(tag + '다시 열면 또 열린다', (await pages()) === 1 && (await topBar()).title === '설정');
        await ev("document.querySelector('.page .bar.sub button[aria-label=\"닫기\"]').click(); 0"); await sleep(450);
        check(tag + '다시 열었다 닫아도 정상', (await pages()) === 0);
      }
    }
    check('스크립트 오류 없음', errors.length === 0, errors);
  } catch (e) {
    check('시험 중 오류', false, String(e && e.stack || e));
  } finally {
    try { ws && ws.close(); } catch (e) { /* 무시 */ }
    edge.kill();
    server.close();
  }
  console.log('\n' + (pass === total ? '모두 통과 ' : '실패 있음 ') + pass + ' / ' + total);
  process.exit(pass === total ? 0 : 1);
}
main();
