// 효딩쓰 PC 창 안의 사진첩(?embed=photos) — ☰ 메뉴 없이 문서함처럼 위쪽 칩 줄로 분류를 고른다 (2026-12-15 대표님). node embed_photos_test.js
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
const desk = { boot: 'b0', log: [], webver: WEB_VERSION, reports: [], lists: 0, photos: [], skips: [], already: [], checks: [] };           // webver: 서버가 알려 주는 화면 버전(배포가 web_version.txt 에 적는 것)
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
    if (u.pathname === '/__ctl/tts') desk.ttsMode = d.mode || '';
    if (u.pathname === '/__ctl/peek') return json(res, { tts: desk.tts || 0, reports: desk.reports, lists: desk.lists, checks: desk.checks, skips: desk.skips });
    if (u.pathname === '/__ctl/clear') { desk.reports = []; desk.lists = 0; desk.photos = []; desk.skips = []; desk.already = []; desk.checks = []; }
    if (u.pathname === '/__ctl/skips') { desk.skips = d.skips || []; desk.already = d.already || []; }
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
    if (sub === 'photos/up/check') {                              // 올리지 않음(skip · unskip · all) — photo_backup.check 와 같은 답
      let body = '';
      for await (const c of req) body += c;
      const d = body ? JSON.parse(body) : {};
      desk.checks.push(d);
      const out = { done: [] };
      if (d.skip) { out.skipped = []; out.already = []; d.skip.forEach(r => { const lid = r.lid || r; if (desk.already.includes(lid)) out.already.push(lid); else { out.skipped.push(lid); if (!desk.skips.includes(lid)) desk.skips.push(lid); } }); }
      if (d.unskip) { desk.skips = desk.skips.filter(l => !d.unskip.includes(l)); out.unskipped = d.unskip; }
      if (d.all) out.skips = desk.skips.slice();
      return json(res, out);
    }
    if (sub === 'photos/timeline') return json(res, { months: desk.photos.length ? [{ m: '2026-12', n: desk.photos.length }] : [], total: desk.photos.length });
    if (sub === 'photos') { desk.lists++; return json(res, { items: u.searchParams.get('page') > 1 ? [] : desk.photos, more: false, total: desk.photos.length, stats: { photos: desk.photos.length, videos: 0 } }); }
    if (sub === 'tts') {
      desk.tts = (desk.tts || 0) + 1;
      let body = ''; for await (const c of req) body += c;
      const d = body ? JSON.parse(body) : {};
      if (desk.ttsMode === 'err') return json(res, { error: '목소리를 만들지 못했습니다' }, 503);     // 합성이 실패했다
      if (desk.ttsMode === 'warm') { if (d.parts) return json(res, { id: 'w1', n: 2, warming: true }); return; }   // 목소리 서버를 막 켰다 — 계획은 주고 소리는 아직
      return;                                                                         // PC 가 늦다 — 끝내 답하지 않는다
    }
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



async function main() {
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const base = 'http://127.0.0.1:' + server.address().port;
  const port = 9500 + Math.floor(Math.random() * 90);
  const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'embph-'));
  const edge = spawn(EDGE, ['--headless=new', '--remote-debugging-port=' + port, '--user-data-dir=' + prof, '--no-first-run', 'about:blank'], { stdio: 'ignore' });
  let ws, id = 0;
  const pending = {}, errors = [];
  try {
    for (let i = 0; i < 80 && !ws; i++) {
      try { const pg = (await (await fetch('http://127.0.0.1:' + port + '/json')).json()).find(t => t.type === 'page'); if (pg) ws = new WebSocket(pg.webSocketDebuggerUrl); } catch (e) { /* 아직 */ }
      await sleep(250);
    }
    if (ws.readyState !== 1) await new Promise(r => ws.addEventListener('open', r));
    ws.addEventListener('message', m => { const d = JSON.parse(m.data); if (d.id && pending[d.id]) { pending[d.id](d); delete pending[d.id]; } });
    const send = (method, params = {}) => new Promise(r => { const i = ++id; pending[i] = r; ws.send(JSON.stringify({ id: i, method, params })); });
    const ev = async expr => { const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true }); if (r.result.exceptionDetails) throw new Error(JSON.stringify(r.result.exceptionDetails)); return r.result.result.value; };
    await send('Page.enable'); await send('Runtime.enable');
    const ctl = (p, body) => fetch(base + '/__ctl/' + p, { method: 'POST', body: JSON.stringify(body || {}) });
    await send('Emulation.setDeviceMetricsOverride', { width: 520, height: 700, deviceScaleFactor: 1, mobile: false });
    await send('Page.navigate', { url: base + '/blank' }); await sleep(500);
    await ev(`(() => { const f = document.createElement('iframe'); f.id = 'f'; f.style.cssText = 'position:fixed;inset:0;width:100%;height:100%;border:0'; f.src = '${base}/AI/desk-app/index.html?embed=photos#tk=T'; document.body.append(f); return 1; })()`);
    const inF = expr => ev(`(() => { const d = document.getElementById('f').contentDocument; return ${expr}; })()`);
    for (let i = 0; i < 40 && !(await inF(`!!d.querySelector('.ph-content')`)); i++) await sleep(150);
    check('사진첩 화면이 뜬다', await inF(`!!d.querySelector('.ph-content')`));
    const shot = async name => { if (!process.env.SHOTS) return; const r = await send('Page.captureScreenshot', { format: 'png' }); fs.mkdirSync(process.env.SHOTS, { recursive: true }); fs.writeFileSync(path.join(process.env.SHOTS, name + '.png'), Buffer.from(r.result.data, 'base64')); };
    await sleep(600); await shot('embed_520');
    check('왼쪽 ☰ 메뉴 단추가 없다', await inF(`![...d.querySelectorAll('.bar.sub button')].some(b => b.getAttribute('aria-label') === '메뉴')`));
    check('위쪽에 분류 칩 줄이 있다', await inF(`d.querySelectorAll('.ph-content .doc-chips .dchip').length >= 8`), await inF(`d.querySelectorAll('.dchip').length`));
    check('「전체」가 눌려 있다', await inF(`(d.querySelector('.ph-content .doc-chips .dchip.on') || {}).textContent`) === '전체');
    check('「휴지통」 칩도 있다', await inF(`[...d.querySelectorAll('.ph-content .doc-chips .dchip')].some(b => b.textContent === '휴지통')`));
    await inF(`[...d.querySelectorAll('.ph-content .doc-chips .dchip')].find(b => b.textContent === '동영상').click()`); await sleep(500);
    check('칩을 누르면 그 분류가 눌린다', await inF(`(d.querySelector('.ph-content .doc-chips .dchip.on') || {}).textContent`) === '동영상', await inF(`(d.querySelector('.ph-content .doc-chips .dchip.on') || {}).textContent`));
    check('칩 줄이 있어 「지금 분류」 칩은 따로 안 뜬다', await inF(`d.querySelector('.ph-filt').hidden`));
    check('제목은 왼쪽 · X 는 오른쪽 · 어두운 제목줄 없음', await inF(`(() => { const b = d.querySelector('.bar.sub'), w = b.querySelector('.who').getBoundingClientRect(), x = b.querySelector('button.icon').getBoundingClientRect(); return w.left < 60 && x.right > d.defaultView.innerWidth - 20 && getComputedStyle(b).backgroundImage === 'none'; })()`), await inF(`getComputedStyle(d.querySelector('.bar.sub')).backgroundImage`));
    check('검색창이 「사진첩」 바로 옆(같은 줄)이고 X 는 오른쪽 끝', await inF(`(() => { const b = d.querySelector('.bar.sub'), w = b.querySelector('.who').getBoundingClientRect(), q = b.querySelector('input[type=search]').getBoundingClientRect(), x = b.querySelector('button.icon').getBoundingClientRect(); return q.left >= w.right - 2 && q.left - w.right < 40 && Math.abs((q.top + q.bottom) / 2 - (w.top + w.bottom) / 2) < 14 && q.right <= x.left + 2 && x.right > d.defaultView.innerWidth - 20; })()`), await inF(`(() => { const b = d.querySelector('.bar.sub'); return [...b.children].map(c => c.className + ':' + Math.round(c.getBoundingClientRect().left) + '-' + Math.round(c.getBoundingClientRect().right)); })()`));
    check('「사진」·「최근 추가」 칩은 없다', await inF(`![...d.querySelectorAll('.ph-content .doc-chips .dchip')].some(b => b.textContent === '사진' || b.textContent === '최근 추가')`));
    check('필요한 칩은 남아 있다(전체·동영상·보관함·휴지통)', await inF(`['전체','동영상','보관함','휴지통'].every(t => [...d.querySelectorAll('.ph-content .doc-chips .dchip')].some(b => b.textContent === t))`));
    check('이름·날짜 검색창은 문서함 머리가 따로 안 남는다', await inF(`!d.querySelector('.ph-content .doc-head')`));
    check('분류 칩이 한 줄로 잘리지 않고 줄바꿈으로 다 보인다', await inF(`(() => { const c = d.querySelector('.ph-content .doc-chips'), w = d.defaultView.innerWidth; return c.scrollWidth <= c.clientWidth && [...c.children].every(k => { const r = k.getBoundingClientRect(); return r.left >= 0 && r.right <= w; }); })()`));
    check('안쪽 화면이 오른쪽에서 밀려 오지 않는다(움직임 없음)', await inF(`getComputedStyle(d.querySelector('.screen.page')).transitionDuration === '0s'`));
    check('가로로 밀리는 곳 외엔 좌우 넘침이 없다', await inF(`d.documentElement.scrollWidth - d.defaultView.innerWidth <= 0`));
    // 뒤로가기(마우스 뒤로 단추) — 하얀 빈 화면으로 가지 않는다
    const href0 = await ev(`document.getElementById('f').contentWindow.location.href`);
    const hl0 = await ev(`history.length`);
    await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: 200, y: 300, button: 'forward', buttons: 16, clickCount: 1 }); await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: 200, y: 300, button: 'forward', buttons: 0, clickCount: 1 }); await sleep(400);
    check('앞으로 단추를 눌러도 아무 일이 없다', await ev(`document.getElementById('f').contentWindow.location.href`) === href0 && await inF(`!!d.querySelector('.ph-content')`));
    check('사진첩 안쪽 이동 기록이 쌓이지 않는다', hl0 <= 2, hl0);
    await ev(`window.__msgs = []; window.addEventListener('message', e => window.__msgs.push(e.data)); 0`);
    await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: 200, y: 300, button: 'back', buttons: 8, clickCount: 1 }); await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: 200, y: 300, button: 'back', buttons: 0, clickCount: 1 }); await sleep(500);
    check('뒤로 단추 = 사진첩을 닫는다고 PC 창에 알린다(기록으로 가지 않음)', JSON.stringify(await ev(`window.__msgs`)).includes('photos-close') && await ev(`document.getElementById('f').contentWindow.location.href`) === href0, await ev(`window.__msgs`));
    // 폰 앱(embed 아님)은 ☰ 그대로
    await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(400);
    await ev(`localStorage.setItem('desk-token','T'); 0`);
    await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1500);
    await ev(`(() => { const b = [...document.querySelectorAll('button.icon.photos')][0]; if (b) b.click(); return 1; })()`); await sleep(900);
    check('폰 앱(PC 창 아님)의 사진첩은 ☰ 메뉴가 그대로 있다', await ev(`[...document.querySelectorAll('.bar.sub button')].some(b => b.getAttribute('aria-label') === '메뉴')`));
    check('폰 앱 사진첩에는 칩 줄을 추가하지 않았다', await ev(`!document.querySelector('.ph-content .doc-chips')`));
    // 폰 앱 오른쪽 위에 설정 단추
    for (const w of [422, 390, 360]) {
      await send('Emulation.setDeviceMetricsOverride', { width: w, height: 760, deviceScaleFactor: 1, mobile: true });
      await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1500);
      const g = await ev(`(() => { const bar = document.querySelector('#main .bar'), b = bar.querySelector('button.settings'); if (!b) return null; const r = b.getBoundingClientRect(), who = bar.querySelector('.who').getBoundingClientRect(), last = [...bar.children].pop().getBoundingClientRect(); return { right: Math.round(r.right), vw: innerWidth, who: Math.round(who.width), lastIsGear: last.left === r.left, over: document.documentElement.scrollWidth - innerWidth, ics: [...bar.querySelectorAll('button.icon')].map(x => Math.round(x.getBoundingClientRect().right)).every(x => x <= innerWidth) }; })()`);
      check('폰 앱 ' + w + 'px — 오른쪽 맨 끝에 설정 단추, 화면 안에 다 들어온다', !!g && g.lastIsGear && g.ics && g.over <= 0 && g.who >= 90, g);
    }
    await ev(`document.querySelector('#main .bar button.settings').click(); 0`); await sleep(500);
    check('설정 단추를 누르면 설정 화면이 열린다', await ev(`!![...document.querySelectorAll('.page .bar.sub .who b')].find(b => b.textContent === '설정')`));
    await send('Emulation.setDeviceMetricsOverride', { width: 520, height: 700, deviceScaleFactor: 1, mobile: false });
    // 읽기 단추 — 알림 카드에도 · 한 번 누르면 · 스피너 · 이모지는 선 아이콘
    await send('Emulation.setDeviceMetricsOverride', { width: 422, height: 760, deviceScaleFactor: 1, mobile: true });
    await ctl('reset', { events: [{ type: 'text', text: '첫 번째 답입니다. ✅ 끝났어요.', ts: Math.floor(Date.now() / 1000) - 30, mid: 'aaaaaaaaaa01' }, { type: 'incoming', kind: 'channel', text: '알림 글입니다. ⚠️ 확인 📱', source: '채널', ts: Math.floor(Date.now() / 1000) - 20, mid: 'aaaaaaaaaa02' }] });
    await ev(`localStorage.clear(); localStorage.setItem('desk-token','T'); localStorage.setItem('voiceEngine','pc'); 0`);
    await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1800);
    const reads = () => ev(`[...document.querySelectorAll('#main .read')].map(b => b.dataset.st || '')`);
    check('답 카드와 알림 카드 모두 읽기 단추가 있다', (await reads()).length === 2, await reads());
    await ev(`document.querySelectorAll('#main .read')[1].click(); 0`); await sleep(300);
    check('한 번 누르면 바로 스피너(준비)', JSON.stringify(await reads()) === JSON.stringify(['', 'load']) && await ev(`!!document.querySelectorAll('#main .read')[1].querySelector('.spinner')`), await reads());
    await ev(`document.querySelectorAll('#main .read')[0].click(); 0`); await sleep(300);
    check('읽는 중 다른 카드를 한 번 누르면 이 카드로 바로 옮겨 간다', JSON.stringify(await reads()) === JSON.stringify(['load', '']), await reads());
    await ev(`document.querySelectorAll('#main .read')[0].click(); 0`); await sleep(300);
    check('같은 카드를 다시 누르면 멈춘다', JSON.stringify(await reads()) === JSON.stringify(['', '']), await reads());
    check('글 속 이모지(✅ ⚠️ 📱)가 선 아이콘으로 바뀐다', await ev(`(() => { const t = document.querySelector('#main .items').textContent; return !/[✅⚠📱]/.test(t) && document.querySelectorAll('#main .items svg.ico[data-e]').length >= 3; })()`), await ev(`document.querySelector('#main .items').textContent`));
    await ev(`document.querySelectorAll('#main .read')[1].click(); 0`); await sleep(300); await shot('mobile_cards');
    await ev(`document.querySelectorAll('#main .read')[1].click(); 0`);
    // 목소리 — 기본은 자연스러운 PC 목소리 · 예전 선택은 한 번만 이 기본으로 · 늦으면 폰 목소리로 바로
    await ev(`localStorage.clear(); localStorage.setItem('desk-token','T'); localStorage.setItem('voiceEngine','phone'); 0`);
    await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1200);
    check('예전에 폰 목소리로 두었던 폰도 자연스러운 PC 목소리(기본)로 한 번 바뀐다', await ev(`localStorage.getItem('voiceEngine')`) === 'pc', await ev(`localStorage.getItem('voiceEngine')`));
    await ev(`localStorage.setItem('voiceEngine','phone'); 0`);
    await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1200);
    check('그 뒤 다시 폰 목소리로 고르면 그대로 둔다', await ev(`localStorage.getItem('voiceEngine')`) === 'phone');
    // PC 목소리가 8초 안에 소리를 못 내면 폰 목소리로 바로 읽는다
    await ev(`localStorage.setItem('voiceEngine','pc'); 0`);
    await ctl('reset', { events: [{ type: 'text', text: '안녕하세요. 시험입니다.', ts: Math.floor(Date.now() / 1000), mid: 'aaaaaaaaaa01' }] });
    await send('Page.addScriptToEvaluateOnNewDocument', { source: `(() => { window.__spoke = []; try { const SU = function (t) { this.text = t; }; window.SpeechSynthesisUtterance = SU; Object.defineProperty(window, 'speechSynthesis', { configurable: true, value: { cancel() {}, speak(u) { window.__spoke.push(u.text); }, getVoices() { return []; } } }); } catch (e) {} })();` });
    await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1800);
    await ev(`(document.querySelector('.read') || {click(){}}).click(); 0`); await sleep(1500);
    check('PC 목소리를 먼저 부른다', ((await (await fetch(base + '/__ctl/peek', { method: 'POST', body: '{}' })).json()).tts || 0) >= 1);
    check('아직(1.5초)은 폰 목소리로 가지 않는다 — PC 소리를 기다린다', (await ev(`(window.__spoke || []).length`)) === 0);
    await sleep(8000);
    check('8초 안에 PC 소리가 없으면 폰 목소리로 바로 읽는다', (await ev(`(window.__spoke || []).length`)) >= 1, await ev(`window.__spoke`));
    const toastText = () => ev(`(document.querySelector('#toast') || {}).textContent || ''`);
    const reload1 = async () => { await ctl('reset', { events: [{ type: 'text', text: '안녕하세요. 시험입니다.', ts: Math.floor(Date.now() / 1000), mid: 'aaaaaaaaaa01' }] }); await send('Page.navigate', { url: base + '/AI/desk-app/index.html' }); await sleep(1800); await ev(`window.__spoke = []; 0`); };
    // 합성 실패 — 「늦어요」가 아니라 「쓸 수 없어」로 알리고 폰 목소리로 바로
    await ctl('tts', { mode: 'err' }); await ev(`localStorage.setItem('voiceEngine','pc'); 0`); await reload1();
    await ev(`(document.querySelector('#main .read') || {click(){}}).click(); 0`); await sleep(1500);
    check('PC 합성이 실패하면 기다리지 않고 폰 목소리로 읽는다', (await ev(`(window.__spoke || []).length`)) >= 1, await ev(`window.__spoke`));
    check('실패는 「늦어요」가 아니라 「쓸 수 없어」로 알린다', /쓸 수 없어/.test(await toastText()) && !/늦어/.test(await toastText()), await toastText());
    // PC 목소리 서버를 막 켜서 준비 중 — 8초에 포기하지 않고 더 기다린다
    await ctl('tts', { mode: 'warm' }); await reload1();
    await ev(`(document.querySelector('#main .read') || {click(){}}).click(); 0`); await sleep(10500);
    check('PC 가 「준비 중」이라 알리면 8초가 넘어도 폰 목소리로 서둘러 넘어가지 않는다', (await ev(`(window.__spoke || []).length`)) === 0 && /준비/.test(await ev(`(document.querySelector('#main .read') || {}).textContent || ''`)), await ev(`window.__spoke`));
    await ctl('tts', { mode: '' });
  } finally {
    try { ws && ws.close(); } catch (e) { /* 이미 닫힘 */ }
    edge.kill(); server.close();
    console.log('\n' + pass + '/' + total + (pass === total ? ' 전부 통과' : ' — 실패 있음'));
    setTimeout(() => { try { fs.rmSync(prof, { recursive: true, force: true }); } catch (e) { /* 임시 */ } process.exit(pass === total ? 0 : 1); }, 800);
  }
}
main();
