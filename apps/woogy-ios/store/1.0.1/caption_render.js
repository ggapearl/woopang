// 스토어 스크린샷 위쪽 제목 글씨 — 크롬으로 그린다(힌디어 · 태국어처럼 글자를 이어 붙이는 언어를 PIL 이 못 그려서). 바탕은 투명.
// 사용: node caption_render.js jobs.json   (jobs = [{out, W, lang, head, sub}])
const fs = require('fs'), path = require('path');
function loadPlaywright() {
  const npx = path.join(process.env.LOCALAPPDATA || '', 'npm-cache', '_npx');
  const tries = ['playwright'];
  if (fs.existsSync(npx)) for (const d of fs.readdirSync(npx)) tries.push(path.join(npx, d, 'node_modules', 'playwright'));
  for (const t of tries) { try { return require(t); } catch (e) {} }
  throw new Error('playwright 없음');
}
const FONT = {
  ko: ['"Noto Sans KR"', 900, 700], ja: ['"Noto Sans CJK JP"', 900, 700], 'zh-Hans': ['"Noto Sans CJK SC"', 900, 700],
  'zh-Hant': ['"Noto Sans CJK TC"', 900, 700], en: ['"Segoe UI"', 900, 700], es: ['"Segoe UI"', 900, 700], vi: ['"Segoe UI"', 900, 700],
  th: ['"Leelawadee"', 700, 700], hi: ['"Nirmala UI"', 700, 700],
};
const esc = t => t.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/&lt;(\/?)em&gt;/g, '<$1em>');
(async () => {
  const jobs = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
  const { chromium } = loadPlaywright();
  const b = await chromium.launch({ channel: 'chrome' });
  const pages = {};
  for (const j of jobs) {
    const s = j.W / 1080, H = Math.round(414 * s), [ff, hw, sw] = FONT[j.lang];
    if (!pages[j.W]) pages[j.W] = await b.newPage({ viewport: { width: j.W, height: H } });
    const pg = pages[j.W];
    const lines = j.head.split('<br>');
    const html = `<!doctype html><html lang="${j.lang}"><head><meta charset="utf-8"><style>
      html,body{margin:0;background:transparent;width:${j.W}px;height:${H}px;overflow:hidden}
      .l{position:absolute;left:0;right:0;text-align:center;white-space:nowrap;font-family:${ff};color:#1F5233;font-weight:${hw};letter-spacing:-0.01em}
      .h{font-size:${80 * s}px;line-height:1}
      .s{font-size:${38 * s}px;font-weight:${sw};color:#2D5A3D;line-height:1}
      em{font-style:normal;padding:0 ${8 * s}px;margin:0 -${8 * s}px;border-radius:${10 * s}px;
         background:linear-gradient(to bottom,transparent 54%,#8FE3AE 54%,#8FE3AE 88%,transparent 88%);-webkit-box-decoration-break:clone}
    </style></head><body>
      ${lines.map((t, i) => `<div class="l h" style="top:${(96 + 104 * i) * s}px"><span>${esc(t)}</span></div>`).join('')}
      <div class="l s" style="top:${(96 + 104 * lines.length + 14) * s}px"><span>${esc(j.sub)}</span></div>
    </body></html>`;
    await pg.setContent(html);
    await pg.evaluate(async () => { await document.fonts.ready; });
    // 넘치면 줄인다 — 제목 두 줄은 같은 크기로, 설명 한 줄은 따로 (폭의 90%)
    const fit = await pg.evaluate((W) => {
      const max = W * 0.9, hs = [...document.querySelectorAll('.h span')], sub = document.querySelector('.s span');
      const hw = Math.max(...hs.map(e => e.getBoundingClientRect().width)), out = { h: 1, s: 1 };
      if (hw > max) { out.h = max / hw; hs.forEach(e => e.parentNode.style.fontSize = (parseFloat(getComputedStyle(e.parentNode).fontSize) * out.h) + 'px'); }
      const sw = sub.getBoundingClientRect().width;
      if (sw > W * 0.92) { out.s = W * 0.92 / sw; sub.parentNode.style.fontSize = (parseFloat(getComputedStyle(sub.parentNode).fontSize) * out.s) + 'px'; }
      return out;
    }, j.W);
    if (fit.h < 1 || fit.s < 1) console.log('줄임', j.lang, path.basename(j.out), fit.h.toFixed(2), fit.s.toFixed(2));
    await pg.screenshot({ path: j.out, omitBackground: true });
  }
  await b.close();
  console.log('글씨', jobs.length, '장');
})().catch(e => { console.log('오류', e.message.split('\n')[0]); process.exit(1); });
