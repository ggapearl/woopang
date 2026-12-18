// 효딩쓰 휴대폰 화면 — 승인함 [전체승인] (2026-12-18 대표님 「2개 이상이면 전체승인(보내기 포함) · 데스크탑·모바일 둘 다 · 버튼 아랫줄로 내려가지 않게」). node appr_all_test.js
// 가짜 PC(효딩쓰 창구)를 직접 띄우고 헤드리스 Edge 에 손가락 터치를 흉내 내 넣는다. 실제 대화·서버에는 아무것도 보내지 않는다.
//   SHOTS=<폴더> node appr_all_test.js   (Node 22+ · Edge 필요)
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
const T0 = 1795260000;
const mail = (id, status, word, acts, extra) => Object.assign({ id, kind: 'mail', noun: '초안', ts: T0 - id.length * 100, status, status_word: word, thumb: '메일', sub: '우팡 메일',
  title: '테스트농장 ' + id + ' — 협업 제안 메일입니다', fields: [['제목', '제목 ' + id], ['본문', '본문 ' + id]], acts, labels: { ok: '보내기', note: '의견', hold: '보류', no: '버리기' }, comments: [], bulk: true, later: false }, extra || {});
let DB, desk;
const fresh = () => {
  DB = [mail('m_now', 'pending', '대기', ['ok', 'note', 'hold', 'no']), mail('m_later', 'pending', '대기', ['ok', 'note', 'hold', 'no'], { later: true }),
    mail('m_failed', 'pending', '보내지 못함', ['ok', 'note', 'hold', 'no'], { bulk: false }), mail('m_hold', 'hold', '보류', ['ok', 'note', 'no'], { bulk: false }),
    { id: 'p_prop', ts: T0 - 5000, status: 'pending', title: 'p_prop 제안 하나', why: '이유', how: '방법', needs: '', horizon: '주간' }];
  desk = { log: [], busy: 0, hide: [], last: null, done: null };
};
fresh();
const counts = () => { const c = { pending: 0, hold: 0, approved: 0, rejected: 0, revised: 0, revising: 0 }; DB.forEach(x => { c[x.status] = (c[x.status] || 0) + 1; }); return c; };
const json = (res, obj, code) => { res.writeHead(code || 200, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' }); res.end(JSON.stringify(obj)); };

const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x');
  if (u.pathname === '/blank') { res.writeHead(200, { 'Content-Type': 'text/html' }); return res.end('<!doctype html><title>b</title>'); }
  if (u.pathname.startsWith('/__ctl/')) {
    let body = ''; for await (const c of req) body += c;
    if (u.pathname === '/__ctl/reset') fresh();
    if (u.pathname === '/__ctl/log') return json(res, { log: desk.log, db: DB.map(x => [x.id, x.status]) });
    return json(res, { ok: true });
  }
  if (u.pathname.startsWith('/AI/api/desk/')) {
    const sub = u.pathname.slice('/AI/api/desk/'.length);
    if (sub === 'state') return json(res, { name: '효딩쓰', host: 'gui', boot: 'b0', seq: 0, state: 'idle', model: 'normal', models: [{ key: 'normal', label: '보통' }], speed: 1.2, office: [], events: [], appr: 3 });
    if (sub === 'events') { await sleep(300); return json(res, { boot: 'b0', seq: 0, state: 'idle', events: [], quick: [], appr: 3 }); }
    if (sub === 'history') return json(res, { items: [], more: false });
    if (sub === 'office/workers') return json(res, { workers: [] });
    if (sub === 'proposals') {
      const st = u.searchParams.get('status') || 'pending';
      const bulk = desk.busy > 0 ? { busy: true, left: desk.busy, total: 3, last: null } : { busy: false, left: 0, total: 0, last: desk.last };
      if (desk.busy > 0) { desk.busy--; if (desk.busy === 0 && desk.done) { desk.done(); desk.done = null; } }
      const items = DB.filter(x => (st === 'all' || x.status === st) && !desk.hide.includes(x.id));
      return json(res, { items, counts: counts(), total: DB.length, bulk });
    }
    if (sub === 'proposals/decide_all') {
      let body = ''; for await (const c of req) body += c;
      const d = JSON.parse(body || '{}');
      desk.log.push(['decide_all', d]);
      const ids = (d.items || []).map(x => x[1]);
      desk.hide = ids; desk.busy = 2;
      desk.done = () => { desk.hide = []; DB.forEach(x => { if (ids.includes(x.id)) x.status = 'approved'; });
        desk.last = { msg: '전체승인 결과(휴대폰 앱 승인함): 제안 1건 승인(할 일 보드에 올림) · 메일 1통 보냄 · 메일 1통 예약', ts: Date.now() / 1000, ok: true }; };
      return json(res, { ok: true, started: ids.length, counts: counts(), msg: '전체승인을 시작했어요 — 제안 1건 · 메일 2통, 끝나면 결과를 알려 드려요' });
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
  const port = 9500 + Math.floor(Math.random() * 90);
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
    const until = async (expr, ms = 4000) => { const t0 = Date.now(); while (Date.now() - t0 < ms) { if (await ev(expr)) return true; await sleep(80); } return false; };
    await send('Page.enable'); await send('Runtime.enable');
    const ctl = (p, body) => fetch(base + '/__ctl/' + p, { method: 'POST', body: JSON.stringify(body || {}) }).then(r => r.json());
    const view = (w, h, dark) => Promise.all([
      send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 2, mobile: true }),
      send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 }),
      send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: dark ? 'dark' : 'light' }] })]);
    const shot = async name => { if (!SHOTS) return; const r = await send('Page.captureScreenshot', { format: 'png' }); fs.mkdirSync(SHOTS, { recursive: true }); fs.writeFileSync(path.join(SHOTS, name + '.png'), Buffer.from(r.result.data, 'base64')); };
    const rectOf = sel => ev(`(() => { const e = document.querySelector(${JSON.stringify(sel)}); if (!e) return null; const r = e.getBoundingClientRect(); return { l: r.left, r: r.right, t: r.top, b: r.bottom, cx: (r.left + r.right) / 2, cy: (r.top + r.bottom) / 2, w: r.width, h: r.height }; })()`);
    const tapSel = async sel => { const r = await rectOf(sel); await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: r.cx, y: r.cy }] }); await sleep(40); await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] }); await sleep(350); };
    const geo = () => ev(`(() => { const b = document.querySelector('.appr-all'), i = document.querySelector('.appr-q input'); if (!b) return null;
      const rb = b.getBoundingClientRect(), ri = i.getBoundingClientRect(), c = document.querySelector('.doc-content'), l = document.querySelector('.doc-list');
      return { hidden: b.hidden || getComputedStyle(b).display === 'none', txt: b.textContent, bh: Math.round(rb.height), sameRow: Math.abs((rb.top + rb.height / 2) - (ri.top + ri.height / 2)) < 4,
        inW: Math.round(ri.width), right: Math.round(rb.right), vw: innerWidth, page: document.documentElement.scrollWidth - innerWidth, content: c.scrollWidth - c.clientWidth, list: l.scrollWidth - l.clientWidth,
        ws: getComputedStyle(b).whiteSpace }; })()`);
    const toastText = () => ev("(() => { const t = document.querySelector('#toast'); return t.classList.contains('on') ? t.textContent : ''; })()");

    async function boot() {
      await ctl('reset');
      await send('Page.navigate', { url: base + '/blank' }); await sleep(250);
      await ev("localStorage.clear(); localStorage.setItem('desk-token', 'mock'); sessionStorage.clear();");
      await send('Page.navigate', { url: base + '/AI/desk-app/' });
      await sleep(1400);
      await ev("document.querySelector('.icon.appr').click(); 0"); await sleep(1000);
    }

    for (const dark of [false, true]) {
      for (const w of [422, 390, 360]) {
        const tag = (dark ? '다크' : '라이트') + w + ' ';
        await view(w, 800, dark);
        await boot();
        let g = await geo();
        check(tag + '대기 탭에 대상 3건이면 단추가 보인다(보류·보내지 못함 메일은 뺀다)', g && !g.hidden && g.txt.replace(/\s/g, '') === '전체승인3', g);
        check(tag + '단추가 검색칸과 같은 줄 · 한 줄 높이 · 줄바꿈 없음', g.sameRow && g.bh <= 44 && g.ws === 'nowrap', g);
        check(tag + '단추가 화면 안 · 가로 넘침 0 (페이지·승인함·목록)', g.right <= g.vw && g.page <= 0 && g.content <= 0 && g.list <= 0 && g.inW >= 110, g);
        await shot('all_' + tag.trim());

        // 보류 탭 — 없다
        await ev("[...document.querySelectorAll('.dchip')].find(b => b.textContent.startsWith('보류')).click(); 0"); await sleep(600);
        g = await geo();
        check(tag + '보류 탭에서는 단추가 없다', g.hidden, g);
        await ev("[...document.querySelectorAll('.dchip')].find(b => b.textContent.startsWith('대기')).click(); 0"); await sleep(600);

        // 누르면 확인 시트
        await tapSel('.appr-all');
        const sh = await ev(`(() => { const s = document.querySelector('.sheet[aria-label="전체승인 확인"]'); if (!s) return null; const r = s.getBoundingClientRect();
          return { txt: s.querySelector('p').textContent, w: Math.round(r.width), over: s.scrollWidth - s.clientWidth, page: document.documentElement.scrollWidth - innerWidth, btns: [...s.querySelectorAll('button')].map(b => b.textContent) }; })()`);
        check(tag + '확인 시트: 제안 1건 · 메일 2통 · 1통은 바로, 1통은 예약', sh && sh.txt.includes('제안 1건 · 메일 2통') && sh.txt.includes('1통이 바로 나가고') && sh.txt.includes('1통은 정한 시각'), sh);
        check(tag + '확인 시트 단추 [모두 승인][취소] · 가로 넘침 0', sh && sh.btns.join('|') === '모두 승인|취소' && sh.over <= 0 && sh.page <= 0, sh);
        await shot('all_sheet_' + tag.trim());
        await tapSel('.sheet[aria-label="전체승인 확인"] .btn.ghost'); await sleep(400);
        check(tag + '취소하면 시트가 닫히고 서버를 부르지 않는다', !(await ev("!!document.querySelector('.sheet[aria-label=\"전체승인 확인\"]')")) && !(await ctl('log')).log.length);

        // 실행
        await tapSel('.appr-all'); await sleep(300);
        await tapSel('.sheet[aria-label="전체승인 확인"] .btn.wide:not(.ghost)'); await sleep(250);
        const lg = await ctl('log');
        const got = lg.log[0] ? JSON.stringify(lg.log[0][1].items.map(x => x.join(':')).sort()) : '';
        check(tag + '실행: 대상 3건만 서버로(보류·실패 메일은 안 보냄)', got === JSON.stringify(['mail:m_later', 'mail:m_now', 'prop:p_prop']), lg);
        const mid = await ev("({ total: document.querySelector('.doc-total').textContent, btnHid: getComputedStyle(document.querySelector('.appr-all')).display === 'none', list: document.querySelector('.doc-list').textContent })");
        check(tag + '처리 중: 머리말에 처리 중 · 단추 숨김 · 보내지 못한 메일만 남음', /전체승인 처리 중/.test(mid.total) && mid.btnHid && mid.list.includes('m_failed') && !mid.list.includes('m_now'), mid);
        await shot('all_busy_' + tag.trim());
        check(tag + '끝나면 결과 알림', await until("(() => { const t = document.querySelector('#toast'); return t.classList.contains('on') && /전체승인 끝/.test(t.textContent) && /메일 1통 보냄/.test(t.textContent); })()", 9000), await toastText());
        check(tag + '끝난 뒤 머리말이 원래대로', !/처리 중/.test(await ev("document.querySelector('.doc-total').textContent")));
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
