// 효딩쓰 휴대폰 화면 — 승인함 메일 초안 밀기 삭제 (2026-12-12 대표님: 「메일 보내지 않은 거 우→좌 스와이프하면 삭제 버튼」). node appr_swipe_test.js
// 가짜 PC(효딩쓰 창구)를 직접 띄우고 헤드리스 Edge 에 손가락 터치를 흉내 내 넣는다. 실제 대화·서버에는 아무것도 보내지 않는다.
//   SHOTS=<폴더> node appr_swipe_test.js   (Node 22+ · Edge 필요)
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
const mail = (id, status, word, acts, extra) => Object.assign({ id, kind: 'mail', noun: '초안', ts: T0 - id.length * 100, status, status_word: word, thumb: '메일', sub: '농민.com 메일',
  title: '테스트농장 ' + id + ' — 협업 제안 메일입니다', fields: [['제목', '제목 ' + id], ['본문', '본문 ' + id]], acts, labels: { ok: '보내기', note: '의견', hold: '보류', no: '버리기' }, comments: [] }, extra || {});
let DB, desk;
const fresh = () => {
  DB = [mail('m_pending', 'pending', '대기', ['ok', 'note', 'hold', 'no']), mail('m_hold', 'hold', '보류', ['ok', 'note', 'no']),
    mail('m_sent', 'approved', '보냄', [], { done: '보냈습니다' }),
    { id: 'p_prop', ts: T0 - 5000, status: 'pending', title: 'p_prop 제안 하나', why: '이유', how: '방법', needs: '', horizon: '주간' }];
  desk = { log: [], failNext: false };
};
fresh();
const counts = () => { const c = { pending: 0, hold: 0, approved: 0, rejected: 0, revised: 0, revising: 0 }; DB.forEach(x => { c[x.status] = (c[x.status] || 0) + 1; }); return c; };
const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };

const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (u.pathname.startsWith('/__ctl/')) {
    let body = ''; for await (const c of req) body += c;
    const d = body ? JSON.parse(body) : {};
    if (u.pathname === '/__ctl/reset') fresh();
    if (u.pathname === '/__ctl/failnext') desk.failNext = true;
    if (u.pathname === '/__ctl/log') return json(res, { log: desk.log, db: DB.map(x => [x.id, x.status]) });
    return json(res, { ok: true });
  }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: 'b0', seq: 0, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: [], appr: 2 });
    if (sub === 'events') { await sleep(300); return json(res, { boot: 'b0', seq: 0, state: 'idle', events: [], quick: [], appr: 2 }); }
    if (sub === 'history') return json(res, { items: [], more: false });
    if (sub === 'office/workers') return json(res, { workers: [] });
    if (sub === 'proposals') {
      const st = u.searchParams.get('status') || 'pending';
      const items = DB.filter(x => st === 'all' || x.status === st);
      const c = counts();
      return json(res, { items, counts: c, total: DB.length });
    }
    if (sub === 'proposals/decide') {
      let body = ''; for await (const c of req) body += c;
      const d = JSON.parse(body || '{}');
      desk.log.push(['decide', d]);
      if (desk.failNext) { desk.failNext = false; return json(res, { error: '초안을 찾지 못했어요 — 승인함을 새로 열어 주세요' }, 404); }
      const it = DB.find(x => x.id === d.id);
      if (!it) return json(res, { error: '없음' }, 404);
      if (d.dec === 'no') { it.status = 'rejected'; it.status_word = '버림'; it.acts = []; it.done = '버렸습니다'; }
      return json(res, { status: it.status, mail: 'dropped', ok: true, msg: '버렸습니다: ' + it.title, counts: counts() });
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

    const rowRect = id => ev(`(() => { const w = [...document.querySelectorAll('.pitem')].find(p => p.textContent.includes(${JSON.stringify(id)})); if (!w) return null;
      const t = w.querySelector('.drow-wrap') || w.querySelector('.drow2'); const r = t.getBoundingClientRect(); return { l: r.left, r: r.right, t: r.top, b: r.bottom, cy: r.top + r.height / 2, sw: !!w.querySelector('.drow-wrap.one') }; })()`);
    const state = id => ev(`(() => { const w = [...document.querySelectorAll('.pitem')].find(p => p.textContent.includes(${JSON.stringify(id)})); if (!w) return null;
      const wrap = w.querySelector('.drow-wrap'), head = w.querySelector('.drow2'), del = w.querySelector('.da.del');
      const m = new DOMMatrix(getComputedStyle(head).transform); const dr = del ? del.getBoundingClientRect() : null;
      return { open: !!wrap && wrap.classList.contains('open'), tx: Math.round(m.m41), expanded: head.getAttribute('aria-expanded') === 'true', cls: w.className,
        delVis: !!dr && getComputedStyle(del.parentElement).visibility === 'visible', delR: dr ? Math.round(dr.right) : null, delW: dr ? Math.round(dr.width) : null }; })()`);
    const over = () => ev(`(() => { const out = { page: document.documentElement.scrollWidth - innerWidth }; const l = document.querySelector('.doc-list'); out.list = l ? l.scrollWidth - l.clientWidth : null;
      const c = document.querySelector('.doc-content'); out.content = c ? c.scrollWidth - c.clientWidth : null; return out; })()`);
    const openAppr = async () => { await ev("document.querySelector('.icon.appr').click(); 0"); await sleep(900); };
    async function boot(tab) {
      await ctl('reset');
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1400);
      await openAppr();
      if (tab === 'all') { await ev("[...document.querySelectorAll('.dchip')].find(b => b.textContent.startsWith('전체')).click(); 0"); await sleep(700); }
    }

    for (const w of [422, 360]) {
      await view(w, 800, false);
      await boot('all');
      const tag = w + 'px ';
      let rp = await rowRect('m_pending'), rh = await rowRect('m_hold'), rs = await rowRect('m_sent'), rz = await rowRect('p_prop');
      check(tag + '승인함이 열리고 네 줄이 보인다', rp && rh && rs && rz, { rp, rh, rs, rz });
      check(tag + '보내지 않은 메일(대기·보류)만 밀 수 있다', rp.sw && rh.sw && !rs.sw && !rz.sw, { rp: rp.sw, rh: rh.sw, rs: rs.sw, rz: rz.sw });
      await shot('swipe_' + w + '_0list');

      // 조금만 밀면 되돌아온다
      await finger(rp.l + rp.r * 0.0 + (rp.r - rp.l) * 0.8, rp.cy, rp.l + (rp.r - rp.l) * 0.8 - 30, rp.cy);
      let s = await state('m_pending');
      check(tag + '30px 만 밀면 열리지 않는다(되돌아옴)', !s.open && s.tx === 0, s);

      // 세로로 끌면 스크롤 — 열리지 않는다
      await finger(rp.l + (rp.r - rp.l) * 0.8, rp.cy, rp.l + (rp.r - rp.l) * 0.8 - 6, rp.cy + 60);
      s = await state('m_pending');
      check(tag + '아래로 끌면 열리지 않는다', !s.open && s.tx === 0, s);

      // 오른쪽→왼쪽으로 밀기
      await finger(rp.l + (rp.r - rp.l) * 0.8, rp.cy, rp.l + (rp.r - rp.l) * 0.8 - 110, rp.cy);
      s = await state('m_pending');
      check(tag + '밀면 열린다(삭제 단추 보임, 카드가 76px 왼쪽으로)', s.open && s.tx === -76 && s.delVis && s.delW === 76, s);
      check(tag + '밀어도 카드가 펼쳐지지는 않는다(손가락 뗄 때 클릭이 새지 않음)', !s.expanded, s);
      check(tag + '삭제 단추가 화면 오른쪽 끝에 붙는다', s.delR >= w - 18 - 2 && s.delR <= w, s);
      let o = await over();
      check(tag + '열어도 가로 넘침 없음', o.page <= 0 && (o.list === null || o.list <= 0) && (o.content === null || o.content <= 0), o);
      await shot('swipe_' + w + '_1open');

      // 다른 줄을 밀면 먼저 연 줄은 닫힌다
      rh = await rowRect('m_hold');
      await finger(rh.l + (rh.r - rh.l) * 0.8, rh.cy, rh.l + (rh.r - rh.l) * 0.8 - 110, rh.cy);
      let sp = await state('m_pending'), sh = await state('m_hold');
      check(tag + '다른 줄을 밀면 앞서 연 줄은 닫힌다', !sp.open && sh.open, { sp, sh });

      // 열린 줄을 누르면(펼치지 않고) 닫기만
      rh = await rowRect('m_hold');
      await tap(rh.l + 40, rh.cy);
      sh = await state('m_hold');
      check(tag + '열린 줄을 누르면 닫히기만 한다(펼쳐지지 않음)', !sh.open && !sh.expanded, sh);

      // 그냥 누르면 예전처럼 펼쳐진다
      await tap(rh.l + 40, rh.cy);
      sh = await state('m_hold');
      check(tag + '그냥 누르면 예전처럼 펼쳐진다', sh.expanded, sh);
      await tap(rh.l + 40, rh.cy);                                  // 다시 접는다

      // 열린 줄을 오른쪽으로 밀어 닫아도 화면(승인함)은 닫히지 않는다
      rp = await rowRect('m_pending');
      await finger(rp.l + (rp.r - rp.l) * 0.8, rp.cy, rp.l + (rp.r - rp.l) * 0.8 - 110, rp.cy);
      await finger(rp.l + 30, rp.cy, rp.l + 200, rp.cy);
      s = await state('m_pending');
      const still = await ev("!!document.querySelector('.doc-list')");
      check(tag + '열린 줄을 오른쪽으로 밀면 닫히고 승인함은 그대로', !s.open && still, { s, still });

      // 삭제 — 진짜 쓰는 「대기」 칸에서. 실패하면 되돌린다
      await boot();
      rp = await rowRect('m_pending');
      await finger(rp.l + (rp.r - rp.l) * 0.8, rp.cy, rp.l + (rp.r - rp.l) * 0.8 - 110, rp.cy);
      await ctl('failnext');
      s = await state('m_pending');
      await tap(s.delR - 30, rp.cy);
      await sleep(600);
      let lg = await ctl('log');
      check(tag + '삭제 단추 → 서버에 「버리기(no)·mail」 한 번', lg.log.length === 1 && lg.log[0][1].dec === 'no' && lg.log[0][1].kind === 'mail' && lg.log[0][1].id === 'm_pending', lg);
      sp = await state('m_pending');
      check(tag + '서버가 못 찾았다고 하면 줄이 도로 나온다', !!sp, sp);
      await ctl('reset');
      await boot();

      // 삭제 — 성공
      rp = await rowRect('m_pending');
      await finger(rp.l + (rp.r - rp.l) * 0.8, rp.cy, rp.l + (rp.r - rp.l) * 0.8 - 110, rp.cy);
      s = await state('m_pending');
      await tap(s.delR - 30, rp.cy);
      await sleep(700);
      lg = await ctl('log');
      const gone = await state('m_pending');
      check(tag + '삭제하면 대기 목록에서 사라진다', gone === null, gone);
      check(tag + '서버 기록은 버림(rejected)', lg.db.some(x => x[0] === 'm_pending' && x[1] === 'rejected'), lg);
      check(tag + '다른 줄은 그대로(제안 · 보류 메일은 서버에 그대로)', (await state('p_prop')) && lg.db.some(x => x[0] === 'm_hold' && x[1] === 'hold'), lg);
      await shot('swipe_' + w + '_2deleted');

      // 왼쪽→오른쪽으로 밀면 예전처럼 화면이 닫힌다
      const rz2 = await rowRect('p_prop');
      await finger(rz2.l + 20, rz2.cy, rz2.l + 240, rz2.cy);
      await sleep(400);
      const closed = await ev("!document.querySelector('.doc-list')");
      check(tag + '왼쪽→오른쪽으로 밀면 예전처럼 승인함이 닫힌다', closed, { closed });
    }

    // 다크 모드 모양
    await view(422, 800, true);
    await boot();
    const rd = await rowRect('m_pending');
    await finger(rd.l + (rd.r - rd.l) * 0.8, rd.cy, rd.l + (rd.r - rd.l) * 0.8 - 110, rd.cy);
    await shot('swipe_dark_open');
    // 펼친 카드에서도 밀 수 있고, 밀려도 모양이 깨지지 않는다
    await finger(rd.l + (rd.r - rd.l) * 0.8, rd.cy, rd.l + (rd.r - rd.l) * 0.8 + 100, rd.cy);
    await tap(rd.l + 40, rd.cy);
    const rr = await rowRect('m_pending');
    await finger(rr.l + (rr.r - rr.l) * 0.8, rr.cy, rr.l + (rr.r - rr.l) * 0.8 - 110, rr.cy);
    const so = await state('m_pending');
    const ov2 = await over();
    check('펼친 카드에서도 머리를 밀면 삭제 단추가 나온다(가로 넘침 없음)', so.open && so.expanded && ov2.page <= 0 && ov2.list <= 0, { so, ov2 });
    await shot('swipe_dark_expanded_open');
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
