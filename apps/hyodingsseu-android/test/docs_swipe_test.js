// 효딩쓰 휴대폰 화면 — 문서함 줄 밀기 — 다운로드 단추는 없고 공유 단추만, 공유 단추 위에서 시작해도 밀리며 「고정·삭제」 (2026-12-13 대표님). node docs_swipe_test.js
// 가짜 PC(효딩쓰 창구)를 직접 띄우고 헤드리스 Edge 에 손가락 터치를 흉내 내 넣는다. 실제 대화·서버에는 아무것도 보내지 않는다.
//   SHOTS=<폴더> node docs_swipe_test.js   (Node 22+ · Edge 필요)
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

// ── 가짜 PC ─────────────────────────────
const WEB_VERSION = (fs.readFileSync(path.join(WEB, 'app.js'), 'utf8').match(/WEB_VERSION\s*=\s*'([^']+)'/) || [])[1];
const T0 = 1795260000;
const doc = (id, title) => ({ id, kind: 'doc', ts: T0 - id.length * 100, title, thumb: null, files: [{ name: id + '.html', url: '/AI/api/desk/file/' + id + '.html' }] });
let DB, PIN, desk;
const fresh = () => { DB = ['d_one', 'd_two', 'd_three'].map(id => doc(id, '시험 문서 ' + id)); PIN = [doc('d_pin', '고정 문서 d_pin')]; desk = { log: [] }; };
fresh();
const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };
const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (u.pathname.startsWith('/__ctl/')) {
    let body = ''; for await (const c of req) body += c;
    if (u.pathname === '/__ctl/reset') fresh();
    if (u.pathname === '/__ctl/log') return json(res, { log: desk.log, ids: DB.map(x => x.id).concat(PIN.map(x => x.id)), pin: PIN.map(x => x.id) });
    return json(res, { ok: true });
  }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: 'b0', seq: 0, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: [], appr: 0 });
    if (sub === 'events') { await sleep(300); return json(res, { boot: 'b0', seq: 0, state: 'idle', events: [], quick: [], appr: 0 }); }
    if (sub === 'history') return json(res, { items: [], more: false });
    if (sub === 'office/workers') return json(res, { workers: [] });
    if (sub === 'docs') return json(res, { items: DB, pinned: PIN, more: false, total: DB.length + PIN.length });
    if (sub === 'docs/delete' || sub === 'docs/pin') {
      let body = ''; for await (const c of req) body += c;
      const d = JSON.parse(body || '{}'); desk.log.push([sub, d]);
      if (sub === 'docs/delete') { DB = DB.filter(x => x.id !== d.id); PIN = PIN.filter(x => x.id !== d.id); }
      else { const it = DB.concat(PIN).find(x => x.id === d.id); if (it) { PIN = PIN.filter(x => x.id !== d.id); if (d.on) PIN.unshift(it); } }
      return json(res, { ok: true });
    }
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
  const port = 9400 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'swp-'));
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
    const ctl = (p, body) => fetch(base + '/__ctl/' + p, { method: 'POST', body: JSON.stringify(body || {}) }).then(r => r.json());
    const view = (w, h, dark) => Promise.all([
      send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 2, mobile: true }),
      send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 }),
      send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: dark ? 'dark' : 'light' }] })]);
    const shot = async name => { if (!SHOTS) return; const r = await send('Page.captureScreenshot', { format: 'png' }); fs.mkdirSync(SHOTS, { recursive: true }); fs.writeFileSync(path.join(SHOTS, name + '.png'), Buffer.from(r.result.data, 'base64')); };

    // 손가락: 시작 → 여러 번 움직임 → 뗌
    async function finger(x0, y0, x1, y1, steps = 8) {
      await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: x0, y: y0 }] });
      for (let i = 1; i <= steps; i++) { await send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: x0 + (x1 - x0) * i / steps, y: y0 + (y1 - y0) * i / steps }] }); await sleep(16); }
      await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
      await sleep(620);                                            // 손가락을 뗀 뒤 0.45초는 클릭을 받지 않는다(밀기 끝의 클릭 방지) — 사람이 다시 누르기까지의 시간
    }
    const tap = async (x, y) => { await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] }); await sleep(40); await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] }); await sleep(350); };

    const rowRect = key => ev(`(() => { const w = [...document.querySelectorAll('.drow-wrap')].find(p => p.textContent.includes(${JSON.stringify(key)})); if (!w) return null;
      const r = w.getBoundingClientRect(); const sh = w.querySelector('.dl-btn'); const sr = sh ? sh.getBoundingClientRect() : null;
      return { l: r.left, r: r.right, cy: r.top + r.height / 2, shX: sr ? sr.left + sr.width / 2 : null, shY: sr ? sr.top + sr.height / 2 : null, nBtn: w.querySelectorAll('.dl-btn').length,
        dl: !!w.querySelector('.dl-btn[aria-label="내려받기"]'), sh: !!w.querySelector('.dl-btn[aria-label="공유"]') }; })()`);
    const state = key => ev(`(() => { const w = [...document.querySelectorAll('.drow-wrap')].find(p => p.textContent.includes(${JSON.stringify(key)})); if (!w) return null;
      const head = w.querySelector('.drow2'), act = w.querySelector('.drow-act'); const m = new DOMMatrix(getComputedStyle(head).transform);
      const pin = w.querySelector('.da.pin'), del = w.querySelector('.da.del');
      return { open: w.classList.contains('open'), tx: Math.round(m.m41), actVis: getComputedStyle(act).visibility === 'visible', actW: Math.round(act.getBoundingClientRect().width),
        pinR: Math.round(pin.getBoundingClientRect().right), delR: Math.round(del.getBoundingClientRect().right), delL: Math.round(del.getBoundingClientRect().left), pinL: Math.round(pin.getBoundingClientRect().left) }; })()`);
    const over = () => ev(`(() => { const l = document.querySelector('.doc-list'); return { page: document.documentElement.scrollWidth - innerWidth, list: l ? l.scrollWidth - l.clientWidth : null }; })()`);
    async function boot() {
      await ctl('reset');
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1400);
      await ev("[...document.querySelectorAll('.icon')].find(b => /문서함/.test(b.getAttribute('aria-label') || b.title || ''))?.click(); 0");
      await sleep(1000);
    }
    for (const dark of [false, true]) {
      for (const w of [422, 360]) {
        await view(w, 800, dark);
        await boot();
        const tag = (dark ? '다크' : '라이트') + w + ' ';
        let r1 = await rowRect('d_one');
        check(tag + '문서함이 열리고 줄이 보인다', !!r1 && !!(await rowRect('d_pin')), r1);
        if (!r1) continue;
        check(tag + '줄에는 공유 단추만 있고 다운로드 단추는 없다', r1.nBtn === 1 && r1.sh && !r1.dl, r1);
        const x = r => r.l + (r.r - r.l) * 0.6;
        // 공유 단추를 끌어서 밀기
        await finger(r1.shX, r1.shY, r1.shX - 150, r1.shY);
        let s = await state('d_one');
        check(tag + '공유 단추 위에서 밀어도 열린다(고정·삭제 단추 · 144px)', s.open && s.tx === -144 && s.actVis && s.actW === 144, s);
        check(tag + '고정·삭제 두 단추가 오른쪽 끝에 나란히', s.delR >= w - 14 && s.delR <= w && s.pinR <= s.delL + 1 && s.pinL >= w - 160, s);
        const o = await over();
        check(tag + '열어도 가로 넘침 없음', o.page <= 0 && (o.list === null || o.list <= 0), o);
    
        await shot('docs_' + tag.trim() + '_open');
        // 닫기
        r1 = await rowRect('d_one');
        await finger(r1.l + 30, r1.cy, r1.l + 230, r1.cy);
        check(tag + '오른쪽으로 밀면 닫힌다', !(await state('d_one')).open, await state('d_one'));
        // 줄 가운데서 밀기도 여전히 된다
        r1 = await rowRect('d_one');
        await finger(x(r1), r1.cy, x(r1) - 150, r1.cy);
        check(tag + '줄 가운데서 밀어도 열린다', (await state('d_one')).open, await state('d_one'));
        // 삭제 단추
        s = await state('d_one');
        await tap(s.delR - 30, r1.cy); await sleep(500);
        let lg = await ctl('log');
        check(tag + '삭제 단추 → 서버에 docs/delete 한 번', lg.log.filter(l => l[0] === 'docs/delete').length === 1 && lg.log.find(l => l[0] === 'docs/delete')[1].id === 'd_one', lg);
        check(tag + '줄이 사라지고 나머지는 그대로', !(await rowRect('d_one')) && !!(await rowRect('d_two')), lg);
        // 고정 단추
        let r2 = await rowRect('d_two');
        await finger(x(r2), r2.cy, x(r2) - 150, r2.cy);
        s = await state('d_two');
        await tap(s.pinL + 30, r2.cy); await sleep(500);
        lg = await ctl('log');
        check(tag + '고정 단추 → 서버에 docs/pin 켬', lg.log.some(l => l[0] === 'docs/pin' && l[1].id === 'd_two' && l[1].on === true) && lg.pin.includes('d_two'), lg);
      }
    }
    check('화면 오류 없음', errors.length === 0, errors);
  } finally {
    try { ws && ws.close(); } catch (e) { /* 이미 닫힘 */ }
    edge.kill(); server.close();
    console.log('\n' + pass + '/' + total + (pass === total ? ' 전부 통과' : ' — 실패 있음'));
    setTimeout(() => { try { fs.rmSync(prof, { recursive: true, force: true }); } catch (e) { /* 임시 */ } process.exit(pass === total ? 0 : 1); }, 800);
  }
}
main();
