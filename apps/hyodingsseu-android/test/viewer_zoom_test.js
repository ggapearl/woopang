// 효딩쓰 휴대폰 화면 — 대화 사진을 누르면 전체 화면 보기 · 두 손가락 확대·이동 · 바깥 누르면 닫힘 · 입력창 첨부 미리보기도 눌러 보기 (2026-12-17). node viewer_zoom_test.js
// 가짜 PC 를 직접 띄우고 헤드리스 Edge 로 web/ 을 연다. 실제 대화·서버에는 아무것도 보내지 않는다. (Node 22+ · Edge 필요)
// 두 손가락은 CDP 터치 이벤트로 흉내 낸다 — 실제 아이폰의 손가락·관성은 여기서 못 본다.
const { spawn } = require('child_process');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');
const zlib = require('zlib');

const WEB = path.resolve(__dirname, '..', 'web');
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(p => fs.existsSync(p));
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };
const sleep = ms => new Promise(r => setTimeout(r, ms));
let pass = 0, total = 0;
const check = (label, ok, extra) => { total++; if (ok) pass++; console.log((ok ? 'PASS ' : 'FAIL ') + label + (ok ? '' : ' — ' + JSON.stringify(extra))); };

// ── 시험용 PNG (색 한 가지) ─────────────────
const CRC = (() => { const t = []; for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
const crc32 = buf => { let c = 0xffffffff; for (const b of buf) c = CRC[(c ^ b) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
const chunk = (type, data) => { const len = Buffer.alloc(4); len.writeUInt32BE(data.length); const td = Buffer.concat([Buffer.from(type), data]); const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td)); return Buffer.concat([len, td, crc]); };
function png(w, h, rgb) {
  const row = Buffer.alloc(w * 3 + 1);
  for (let x = 0; x < w; x++) { row[1 + x * 3] = rgb[0]; row[2 + x * 3] = rgb[1]; row[3 + x * 3] = rgb[2]; }
  const raw = Buffer.concat(Array.from({ length: h }, () => row));
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 2;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}
const IMGS = { '/img/sq.png': png(300, 300, [200, 80, 80]), '/img/tall.png': png(200, 1200, [80, 160, 80]), '/img/wide.png': png(1200, 300, [80, 80, 200]) };
const CHIP_FILE = path.join(os.tmpdir(), 'chip_test_' + process.pid + '.png');
fs.writeFileSync(CHIP_FILE, png(240, 240, [220, 160, 40]));

const WEB_VERSION = (fs.readFileSync(path.join(WEB, 'app.js'), 'utf8').match(/WEB_VERSION\s*=\s*'([^']+)'/) || [])[1];
const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };
const T0 = 1760700000;
const EVENTS = [
  { type: 'user', text: '사진 두 장 보냅니다', origin: 'typed', images: ['/img/sq.png', '/img/tall.png'], ts: T0 + 10, mid: 'aaaaaaaaaaa1' },
  { type: 'incoming', kind: 'phone_out', from: '캡처', text: '효딩쓰가 보낸 캡처입니다', images: ['/img/wide.png'], buttons: [], ts: T0 + 20, mid: 'aaaaaaaaaaa2' },
];
const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (IMGS[u.pathname]) { res.writeHead(200, { 'Content-Type': 'image/png', 'Cache-Control': 'no-store' }); return res.end(IMGS[u.pathname]); }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: 'b0', seq: EVENTS.length, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: EVENTS, quick: [], appr: 0 });
    if (sub === 'events') { await sleep(300); return json(res, { boot: 'b0', seq: EVENTS.length, state: 'idle', events: [], quick: [], appr: 0 }); }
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
  const port = 9500 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'vwz-'));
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
    await send('Page.enable'); await send('Runtime.enable'); await send('DOM.enable');
    await send('Page.setInterceptFileChooserDialog', { enabled: true });
    await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
    const view = (w, h) => send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 2, mobile: false });

    async function openApp() {
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); localStorage.setItem('seenTs', '" + (T0 + 100) + "'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1500);
      choosers.length = 0;
    }
    const rect = sel => ev(`(() => { const e = document.querySelector(${JSON.stringify(sel)}); if (!e) return null; const r = e.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2, l: r.left, t: r.top, r: r.right, b: r.bottom, w: r.width, h: r.height }; })()`);
    const touch = (type, pts) => send('Input.dispatchTouchEvent', { type, touchPoints: pts.map((p, i) => ({ x: p.x, y: p.y, id: i + 1 })) });
    const tap = async (x, y) => { await touch('touchStart', [{ x, y }]); await sleep(40); await touch('touchEnd', []); await sleep(380); };
    const viewerOpen = () => ev("!!document.querySelector('.viewer')");
    const state = () => ev(`(() => { const v = document.querySelector('.viewer'); if (!v) return null; const cur = Array.from(v.querySelectorAll('.vw-slide'))[Math.round(v.querySelector('.vw-track').scrollLeft / v.querySelector('.vw-track').clientWidth)]; const img = cur && cur.querySelector('img');
      const m = img && getComputedStyle(img).transform; const mm = m && m !== 'none' ? m.match(/matrix\\(([^)]+)\\)/) : null; const a = mm ? mm[1].split(',').map(Number) : [1, 0, 0, 1, 0, 0];
      return { zoomed: v.classList.contains('zoomed'), trackZoomed: v.querySelector('.vw-track').classList.contains('zoomed'), scale: a[0], tx: a[4], ty: a[5], count: (v.querySelector('.vw-count') || {}).textContent, nw: img && img.naturalWidth, nh: img && img.naturalHeight, ok: img && img.complete,
        share: !!v.querySelector('[aria-label="공유"]'), vTransform: v.style.transform || '' }; })()`);
    const pinch = async (cx, cy, from, to, steps = 6) => {
      await touch('touchStart', [{ x: cx - from / 2, y: cy }, { x: cx + from / 2, y: cy }]);
      for (let i = 1; i <= steps; i++) { const d = from + (to - from) * i / steps; await touch('touchMove', [{ x: cx - d / 2, y: cy }, { x: cx + d / 2, y: cy }]); await sleep(16); }
      await touch('touchEnd', []);
      await sleep(320);
    };
    const closeBtn = async () => { const b = await rect('.viewer .vw-btn[aria-label="닫기"]'); await tap(b.x, b.y); await sleep(250); };

    // ── 1. 대화 말풍선의 사진 ──
    await view(422, 800);
    await openApp();
    const nImg = await ev("document.querySelectorAll('.att-img').length");
    check('말풍선 사진 3장(내가 보낸 2 + 효딩쓰가 보낸 1)이 그려진다', nImg === 3, nImg);
    const first = await rect('.att-img');
    await tap(first.x, first.y);
    check('내가 보낸 사진을 한 번 누르면 전체 화면 보기가 뜬다', await viewerOpen(), null);
    let st = await state();
    check('보기에 두 장 중 첫 장 · 사진이 받아졌다', st && st.count === '1 / 2' && st.ok && st.nw === 300, st);
    await closeBtn();
    check('닫기 단추로 닫힌다', !(await viewerOpen()), null);

    const third = (await ev("(() => { const e = document.querySelectorAll('.att-img')[2]; const r = e.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; })()"));
    await tap(third.x, third.y);
    st = await state();
    check('효딩쓰가 보낸 캡처를 누르면 그 사진(1200x300)이 뜬다', st && st.nw === 1200 && st.nh === 300, st);
    await closeBtn();

    // 긴 사진 — 화면 안에 맞춰 보인다
    await tap(first.x, first.y);
    await ev("document.querySelector('.vw-arrow.next').click(); 0");
    await sleep(700);
    st = await state();
    check('두 번째(긴 사진 200x1200)로 넘어간다', st && st.nh === 1200, st);
    const geo = await ev(`(() => { const v = document.querySelector('.viewer'), stage = v.querySelector('.vw-stage').getBoundingClientRect(), img = Array.from(v.querySelectorAll('.vw-slide img'))[1];
      const k = Math.min(stage.width / img.naturalWidth, stage.height / img.naturalHeight); return { drawnH: img.naturalHeight * k, drawnW: img.naturalWidth * k, stageH: stage.height, stageW: stage.width, fit: getComputedStyle(img).objectFit }; })()`);
    check('긴 사진은 화면 칸 안에 통째로 맞춰 보인다(contain)', geo.fit === 'contain' && geo.drawnH <= geo.stageH + 0.5 && geo.drawnW <= geo.stageW + 0.5, geo);

    // ── 2. 두 손가락 확대 · 이동 ──
    const sl = await rect('.vw-track');
    const cx = sl.x, cy = sl.y;
    // 장을 첫 장으로 되돌린 뒤 시험(정사각형 사진)
    await ev("document.querySelector('.vw-arrow.prev').click(); 0"); await sleep(700);
    await pinch(cx, cy, 80, 240);
    st = await state();
    check('두 손가락을 벌리면 확대된다', st.scale > 2, st);
    check('확대 중에는 보기 창·줄에 zoomed 가 달린다', st.zoomed && st.trackZoomed, st);
    const before = st;
    await touch('touchStart', [{ x: cx, y: cy }]);
    for (let i = 1; i <= 6; i++) { await touch('touchMove', [{ x: cx - i * 12, y: cy - i * 8 }]); await sleep(16); }
    await touch('touchEnd', []); await sleep(300);
    st = await state();
    check('확대한 뒤 손가락 하나로 끌면 사진이 움직인다', Math.abs(st.tx - before.tx) > 20 || Math.abs(st.ty - before.ty) > 10, { before, st });
    check('끌어도 보기 창은 그대로(안 닫히고 · 같이 안 밀림)', (await viewerOpen()) && st.vTransform === '', st);
    // 확대 중 아래로 쓸어내려도 닫히지 않는다(끌어 옮기는 것)
    await touch('touchStart', [{ x: cx, y: cy - 100 }]);
    for (let i = 1; i <= 8; i++) { await touch('touchMove', [{ x: cx, y: cy - 100 + i * 40 }]); await sleep(16); }
    await touch('touchEnd', []); await sleep(500);
    check('확대 중 아래로 끌어도 보기가 닫히지 않는다', await viewerOpen(), null);
    // 한 번 누르기(바깥)도 확대 중에는 닫지 않는다
    await tap(sl.l + 4, sl.t + 4);
    check('확대 중 바깥을 눌러도 닫히지 않는다', await viewerOpen(), null);
    await pinch(cx, cy, 240, 60);
    st = await state();
    check('다시 오므리면 맞춘 크기로 돌아온다(scale 1 · 이동 0)', st.scale === 1 && st.tx === 0 && st.ty === 0 && !st.zoomed && !st.trackZoomed, st);
    // 최대 확대 — 5배를 넘지 않는다
    await pinch(cx, cy, 40, 400);
    st = await state();
    check('아무리 벌려도 5배까지', st.scale <= 5.01 && st.scale > 3, st);
    await pinch(cx, cy, 300, 20);

    // ── 3. 바깥(검은 바탕)을 누르면 닫힌다 · 사진 위는 안 닫힌다 ──
    st = await state();
    check('(준비) 1배로 돌아와 있다', st.scale === 1, st);
    const slideBox = await ev(`(() => { const v = document.querySelector('.viewer'), s = v.querySelector('.vw-slide'), r = s.getBoundingClientRect(), img = s.querySelector('img'); const k = Math.min(r.width / img.naturalWidth, r.height / img.naturalHeight);
      const cw = img.naturalWidth * k, ch = img.naturalHeight * k; return { cx: r.left + r.width / 2, cy: r.top + r.height / 2, top: r.top, left: r.left, topGap: (r.height - ch) / 2 }; })()`);
    await tap(slideBox.cx, slideBox.cy);
    check('사진 위를 한 번 누르면 닫히지 않는다', await viewerOpen(), null);
    check('(준비) 사진 위아래에 검은 바탕이 있다', slideBox.topGap > 20, slideBox);
    await tap(slideBox.cx, slideBox.top + slideBox.topGap / 2);
    check('사진 밖 검은 바탕을 한 번 누르면 닫힌다', !(await viewerOpen()), null);

    // ── 4. 아래로 쓸어 닫기(1배)는 그대로 · 뒤로 가기(Esc) ──
    await tap(first.x, first.y);
    await touch('touchStart', [{ x: cx, y: cy - 80 }]);
    for (let i = 1; i <= 8; i++) { await touch('touchMove', [{ x: cx, y: cy - 80 + i * 40 }]); await sleep(16); }
    await touch('touchEnd', []); await sleep(600);
    check('1배에서 아래로 쓸어내리면 닫힌다(기존 동작 유지)', !(await viewerOpen()), null);
    await tap(first.x, first.y);
    await send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
    await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
    await sleep(300);
    check('뒤로 가기(Esc)로 닫힌다', !(await viewerOpen()), null);

    // ── 5. 입력창 첨부 미리보기를 누르면 크게 ──
    await ev("document.querySelector('#main textarea').focus(); 0");
    const plus = await rect('#main .plus');
    await tap(plus.x, plus.y);
    const row = await rect('.att-sheet .mrow');
    await tap(row.x, row.y);
    check('(준비) 파일 고르기 창이 뜬다', choosers.length === 1, choosers.length);
    if (choosers.length) await send('DOM.setFileInputFiles', { files: [CHIP_FILE], backendNodeId: choosers[0].backendNodeId });
    await sleep(900);
    const chip = await rect('.att-chip img');
    check('(준비) 입력창 위에 사진 미리보기가 생긴다', !!chip, null);
    await tap(chip.x, chip.y);
    st = await state();
    check('미리보기 사진을 누르면 전체 화면 보기가 뜬다', st && st.ok && st.nw === 240, st);
    check('아직 안 보낸 사진이라 저장·공유 단추는 없다', st && st.share === false, st);
    await closeBtn();
    check('닫으면 입력창 미리보기가 그대로 남는다', !!(await rect('.att-chip img')), null);

    // ── 6. 좌우 밀림(앱 빌드 가이드 6-C) — 폭 422·390·375·360, 확대 중에도 ──
    for (const w of [422, 390, 375, 360]) {
      await view(w, 800);
      await openApp();
      const f = await rect('.att-img');
      await tap(f.x, f.y);
      const t = await rect('.vw-track');
      await pinch(t.x, t.y, 80, 260);
      // 가이드 6-C — 손가락으로 끌어 밀리는 칸(overflow auto·scroll)만 본다. 확대한 사진은 overflow:hidden 칸(.vw-slide) 안에서 잘려 보이는 것이라 넘침이 아니다.
      const o = await ev(`(() => { const v = document.querySelector('.viewer'); const bad = [];
        [v, ...v.querySelectorAll('*')].forEach(e => { const cs = getComputedStyle(e); if (/(auto|scroll)/.test(cs.overflowX) && !e.classList.contains('vw-track') && e.scrollWidth - e.clientWidth > 0) bad.push(e.className + ' +' + (e.scrollWidth - e.clientWidth)); });
        const tr = v.querySelector('.vw-track'), sl = v.querySelector('.vw-slide');
        return { viewer: v.scrollWidth - v.clientWidth, page: document.documentElement.scrollWidth - innerWidth, bad, trackX: getComputedStyle(tr).overflowX, slideX: getComputedStyle(sl).overflowX,
          imgRight: Math.round(v.querySelector('.vw-slide img').getBoundingClientRect().right), vw: innerWidth }; })()`);
      check(w + 'px 확대 중에도 보기 창·페이지가 가로로 넘치지 않고, 밀리는 칸이 없다(확대 중 줄은 hidden)', o.viewer <= 0 && o.page <= 0 && o.bad.length === 0 && o.trackX === 'hidden' && o.slideX === 'hidden', o);
      await pinch(t.x, t.y, 260, 40);
      await ev("document.querySelector('.viewer .vw-btn[aria-label=\"닫기\"]').click(); 0");
      await sleep(250);
    }

    check('화면 오류 없음', errors.length === 0, errors);
  } catch (e) {
    total++; console.log('ERROR ' + (e && e.stack || e));
  }
  console.log('RESULT ' + pass + '/' + total);
  try { ws.close(); } catch (e) { /* 이미 닫힘 */ }
  edge.kill(); server.close();
  setTimeout(() => { try { fs.rmSync(prof, { recursive: true, force: true }); fs.rmSync(CHIP_FILE, { force: true }); } catch (e) { /* 임시 */ } process.exit(pass === total ? 0 : 1); }, 1500);
}
main();
