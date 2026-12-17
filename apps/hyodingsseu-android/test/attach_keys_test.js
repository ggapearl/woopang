// 효딩쓰 휴대폰 화면 — 「+」 첨부 메뉴: 키패드(입력칸 포커스) 유지 · 아이폰은 시트 없이 바로 선택 메뉴 (2026-12-17). node attach_keys_test.js
// 가짜 PC 를 직접 띄우고 헤드리스 Edge 로 web/ 을 연다. 실제 대화·서버에는 아무것도 보내지 않는다. (Node 22+ · Edge 필요)
// 실제 아이폰의 키패드·선택 메뉴는 여기서 못 본다 — 같은 순서(누름 → 포커스 → click)를 크로미움에서 확인하는 시험이다.
const { spawn } = require('child_process');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');

const WEB = path.resolve(__dirname, '..', 'web');
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(p => fs.existsSync(p));
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };
const sleep = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, total = 0;
const check = (label, ok, extra) => { total++; if (ok) pass++; console.log((ok ? 'PASS ' : 'FAIL ') + label + (ok ? '' : ' — ' + JSON.stringify(extra))); };
const IPHONE_UA = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1';

const WEB_VERSION = (fs.readFileSync(path.join(WEB, 'app.js'), 'utf8').match(/WEB_VERSION\s*=\s*'([^']+)'/) || [])[1];
const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };
const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: 'b0', seq: 0, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: [], quick: [], appr: 0 });
    if (sub === 'events') { await sleep(300); return json(res, { boot: 'b0', seq: 0, state: 'idle', events: [], quick: [], appr: 0 }); }
    if (sub === 'history') return json(res, { items: [], more: false });
    return json(res, { ok: true });
  }
  let rel = u.pathname.replace(/^\/AI\/desk-app\/?/, '') || 'index.html';
  if (rel === 'web_version.txt') { res.writeHead(200, { 'Content-Type': 'text/plain' }); return res.end(WEB_VERSION + '\n'); }
  const file = path.join(WEB, rel);
  if (!file.startsWith(WEB) || !fs.existsSync(file)) { res.writeHead(404); return res.end('no'); }
  res.writeHead(200, { 'Content-Type': MIME[path.extname(file)] || 'application/octet-stream', 'Cache-Control': 'no-store' });
  res.end(fs.readFileSync(file));
});

async function main() {
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const base = 'http://127.0.0.1:' + server.address().port;
  const port = 9400 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'att-'));
  const edge = spawn(EDGE, ['--headless=new', '--remote-debugging-port=' + port, '--user-data-dir=' + prof, '--no-first-run', 'about:blank'], { stdio: 'ignore' });
  let ws, id = 0;
  const pending = {}, errors = [], choosers = [];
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
      if (d.method === 'Page.fileChooserOpened') choosers.push(d.params);
    });
    const send = (method, params = {}) => new Promise(r => { const i = ++id; pending[i] = r; ws.send(JSON.stringify({ id: i, method, params })); });
    const ev = async expr => { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); if (r.result.exceptionDetails) throw new Error(JSON.stringify(r.result.exceptionDetails).slice(0, 300)); return r.result.result.value; };
    await send('Page.enable'); await send('Runtime.enable');
    await send('Page.setInterceptFileChooserDialog', { enabled: true });
    await send('Emulation.setDeviceMetricsOverride', { width: 422, height: 800, deviceScaleFactor: 2, mobile: false });

    async function openApp(ua) {
      await send('Emulation.setUserAgentOverride', { userAgent: ua || 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36' });
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1300);
      choosers.length = 0;
    }
    const center = sel => ev(`(() => { const e = document.querySelector(${JSON.stringify(sel)}); if (!e) return null; const r = e.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; })()`);
    const mouseTap = async pt => {
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: pt.x, y: pt.y });
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: pt.x, y: pt.y, button: 'left', clickCount: 1 });
      await sleep(40);
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: pt.x, y: pt.y, button: 'left', clickCount: 1 });
      await sleep(350);
    };
    const touchTap = async pt => {
      await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: pt.x, y: pt.y }] });
      await sleep(50);
      await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
      await sleep(350);
    };
    const focusTa = () => ev("document.querySelector('#main textarea').focus(); document.activeElement === document.querySelector('#main textarea')");
    const taFocused = () => ev("document.activeElement === document.querySelector('#main textarea')");

    // ── 시험대가 민감한지: 우리 처리가 없는 보통 단추는 누르면 입력칸이 포커스를 잃는다(아이폰이 키패드를 내리는 것과 같은 일) ──
    await openApp();
    await focusTa();
    await ev("(() => { const b = document.createElement('button'); b.id = 'plainbtn'; b.textContent = 'x'; b.style.cssText = 'position:fixed;left:150px;top:150px;width:60px;height:40px;z-index:99'; document.body.append(b); })()");
    await mouseTap(await center('#plainbtn'));
    check('대조: 처리 없는 보통 단추는 누르면 입력칸 포커스가 풀린다', (await taFocused()) === false, null);

    // ── 컴퓨터·안드로이드(시트 있는 쪽) ──
    for (const kind of ['mouse', 'touch']) {
      const tap = kind === 'mouse' ? mouseTap : touchTap;
      await openApp();
      if (kind === 'touch') await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 });
      check(kind + ' 시트: 처음에 입력칸에 포커스를 줄 수 있다', await focusTa(), null);
      await tap(await center('#main .plus'));
      check(kind + ' 시트: + 를 눌러도 입력칸 포커스 유지', await taFocused(), null);
      check(kind + ' 시트: + 를 누르면 아래 시트가 뜬다', await ev("!!document.querySelector('.sheet-scrim .att-sheet')"), null);
      check(kind + ' 시트: 아이폰이 아니니 바로 파일창은 안 뜬다', choosers.length === 0, choosers);
      await tap(await center('.att-sheet .mrow'));        // 첫 줄 = 사진 보관함
      check(kind + ' 시트: 사진 보관함을 눌러도 입력칸 포커스 유지', await taFocused(), null);
      check(kind + ' 시트: 사진 보관함을 누르면 파일창이 바로 뜬다', choosers.length === 1, choosers);
      const acc = await ev("(() => { const i = document.querySelector('body > input[type=file]'); return i ? { accept: i.getAttribute('accept'), multiple: i.multiple } : null; })()");
      check(kind + ' 시트: 사진·동영상 여러 장 고르기(accept image/*,video/* · multiple)', acc && acc.accept === 'image/*,video/*' && acc.multiple === true, acc);
      check(kind + ' 시트: 시트는 닫힌다', await ev("new Promise(r => setTimeout(() => r(!document.querySelector('.sheet-scrim:not(.out)')), 450))"), null);
      if (kind === 'touch') await send('Emulation.setTouchEmulationEnabled', { enabled: false });
    }

    // 시트의 「닫기」·바깥을 눌러도 입력칸 포커스 유지
    await openApp();
    await focusTa();
    await mouseTap(await center('#main .plus'));
    await mouseTap(await center('.att-sheet .btn.ghost'));
    check('시트 닫기 단추를 눌러도 입력칸 포커스 유지', await taFocused(), null);
    check('시트 닫기 단추로 시트가 닫힌다', await ev("new Promise(r => setTimeout(() => r(!document.querySelector('.sheet-scrim:not(.out)')), 450))"), null);

    // 입력칸에 쓰던 글이 그대로
    await openApp();
    await focusTa();
    await send('Input.insertText', { text: '쓰던 글입니다' });
    await mouseTap(await center('#main .plus'));
    await mouseTap(await center('.att-sheet .mrow'));
    check('쓰던 글이 그대로 남는다', (await ev("document.querySelector('#main textarea').value")) === '쓰던 글입니다', null);

    // ── 아이폰(우리 시트 없이 바로 선택 메뉴) ──
    for (const kind of ['mouse', 'touch']) {
      const tap = kind === 'mouse' ? mouseTap : touchTap;
      await openApp(IPHONE_UA);
      if (kind === 'touch') await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 });
      await focusTa();
      await tap(await center('#main .plus'));
      check('아이폰 ' + kind + ': + 를 누르면 시트 없이 바로 선택 메뉴(파일창)', choosers.length === 1 && !(await ev("!!document.querySelector('.att-sheet')")), { n: choosers.length });
      check('아이폰 ' + kind + ': + 를 눌러도 입력칸 포커스 유지', await taFocused(), null);
      const acc = await ev("(() => { const i = document.querySelector('body > input[type=file]'); return i ? { accept: i.getAttribute('accept'), multiple: i.multiple, capture: i.getAttribute('capture') } : null; })()");
      check('아이폰 ' + kind + ': accept 없음(사진·동영상·모든 파일) · 여러 장 · 카메라 고정 아님', acc && acc.accept === null && acc.multiple === true && acc.capture === null, acc);
      if (kind === 'touch') await send('Emulation.setTouchEmulationEnabled', { enabled: false });
    }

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
