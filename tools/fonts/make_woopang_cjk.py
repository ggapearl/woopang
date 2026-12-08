# -*- coding: utf-8 -*-
"""우팡 앱 보조 글꼴 WoopangCJK.ttf 만들기 — 앱 글꼴(AppleSDGothicNeoM)에 없는 글자만 Noto Sans SC Medium 에서 떼어 온다.

  python make_woopang_cjk.py <woopang 폴더> <빠진 글자 목록.txt>

담는 글자 = 앱 문구에서 빠진 글자 + 중국 기본 한자(GB2312) + 일본 기본 한자(JIS X 0208)
          + 라틴 악센트(스페인어 등) · 문장부호 · 가나 · 전각 기호 — 앱 글꼴에 이미 있는 것은 뺀다.
CFF(곡선 3차) → TrueType(2차)로 바꾼다 (Unity 옛 글자 칸이 가장 확실히 읽는 형식).
OFL 1.1 — 이름을 바꿔(WoopangCJK) 내고, 저작권 · 라이선스 이름표는 그대로 둔다. 앱 「오픈소스 라이센스」에 OFL 전문을 싣는다.
"""
import io, os, sys
from fontTools import subset
from fontTools.ttLib import TTFont, newTable
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.ttGlyphPen import TTGlyphPen

ROOT = sys.argv[1]
SRC = os.path.join(ROOT, 'server/maprender/assets/cjk/NotoSansSC-Medium.otf')
OUT = os.path.join(ROOT, 'Assets/Resources/Fonts/WoopangCJK.ttf')
FAMILY = 'WoopangCJK'


def double_byte(codec, lo1, hi1, lo2=0xA1, hi2=0xFE):
    out = set()
    for a in range(lo1, hi1 + 1):
        for b in range(lo2, hi2 + 1):
            try:
                ch = bytes((a, b)).decode(codec)
            except UnicodeDecodeError:
                continue
            if len(ch) == 1:
                out.add(ord(ch))
    return out


want = set()
want |= {ord(c) for c in io.open(sys.argv[2], encoding='utf-8').read()}
want |= double_byte('gb2312', 0xA1, 0xF7)          # 중국 기본 6763자 + 기호
want |= double_byte('euc_jp', 0xA1, 0xF4)          # 일본 JIS X 0208 6355자 + 기호 · 가나
for lo, hi in ((0x00A0, 0x017F), (0x0180, 0x024F), (0x2000, 0x206F), (0x20A0, 0x20CF), (0x2100, 0x214F),
               (0x2190, 0x21FF), (0x2200, 0x22FF), (0x2300, 0x23FF), (0x2460, 0x24FF), (0x25A0, 0x25FF),
               (0x3000, 0x303F), (0x3040, 0x30FF), (0x31F0, 0x31FF), (0xFF00, 0xFFEF)):
    want |= set(range(lo, hi + 1))

app = set(TTFont(os.path.join(ROOT, 'Assets/Resources/Fonts/AppleSDGothicNeoM.ttf')).getBestCmap())
src = TTFont(SRC)
have = set(src.getBestCmap())
pick = sorted((want & have) - app)
print('담을 글자', len(pick), '(원본에 없어 못 담는 것', len((want - have) - app), ')')

opt = subset.Options()
opt.layout_features = []
opt.hinting = False
opt.desubroutinize = True
opt.notdef_outline = True
opt.name_IDs = ['*']
opt.name_languages = ['*']
opt.drop_tables += ['VORG', 'vhea', 'vmtx', 'GSUB', 'GPOS', 'GDEF', 'BASE', 'DSIG', 'STAT']
sub = subset.Subsetter(opt)
sub.populate(unicodes=pick)
sub.subset(src)
f = src


# ── CFF → TrueType ─────────────────────────────────────────
def quad(glyphset, max_err=1.0):
    out = {}
    for name in glyphset.keys():
        tt = TTGlyphPen(glyphset)
        glyphset[name].draw(Cu2QuPen(tt, max_err, reverse_direction=True))
        out[name] = tt.glyph()
    return out


order = f.getGlyphOrder()
f['loca'] = newTable('loca')
f['glyf'] = glyf = newTable('glyf')
glyf.glyphOrder = order
glyf.glyphs = quad(f.getGlyphSet())
del f['CFF ']
glyf.compile(f)
hmtx = f['hmtx']
for name, g in glyf.glyphs.items():
    if hasattr(g, 'xMin'):
        hmtx[name] = (hmtx[name][0], g.xMin)
maxp = f['maxp'] = newTable('maxp')
maxp.tableVersion = 0x00010000
for k in ('maxZones', 'maxTwilightPoints', 'maxStorage', 'maxFunctionDefs', 'maxInstructionDefs',
          'maxStackElements', 'maxSizeOfInstructions', 'maxComponentElements'):
    setattr(maxp, k, 1 if k == 'maxZones' else 0)
post = f['post']
post.formatType = 3.0
f['head'].glyphDataFormat = 0
f.sfntVersion = '\x00\x01\x00\x00'

# ── 이름 (OFL: 바꾼 글꼴은 원래 이름을 쓰지 않는다) · 줄 높이는 앱 글꼴과 같게 ──
name = f['name']
for rec in list(name.names):
    if rec.nameID in (1, 3, 4, 6, 16, 17, 21, 22):
        name.removeNames(nameID=rec.nameID)
for nid, val in ((1, FAMILY), (2, 'Regular'), (3, FAMILY + ' 1.0 (from Noto Sans SC Medium 2.004)'), (4, FAMILY), (6, FAMILY)):
    name.setName(val, nid, 3, 1, 0x409)
    name.setName(val, nid, 1, 0, 0)
apple = TTFont(os.path.join(ROOT, 'Assets/Resources/Fonts/AppleSDGothicNeoM.ttf'))
f['hhea'].ascent, f['hhea'].descent, f['hhea'].lineGap = apple['hhea'].ascent, apple['hhea'].descent, apple['hhea'].lineGap
o2, a2 = f['OS/2'], apple['OS/2']
o2.sTypoAscender, o2.sTypoDescender, o2.sTypoLineGap = a2.sTypoAscender, a2.sTypoDescender, a2.sTypoLineGap
o2.usWinAscent, o2.usWinDescent = a2.usWinAscent, a2.usWinDescent

f.save(OUT)
chk = TTFont(OUT)
print('저장', OUT, round(os.path.getsize(OUT) / 1024), 'KB · 글자', len(chk.getBestCmap()), '· 이름', chk['name'].getDebugName(1),
      '· 형식', 'glyf' if 'glyf' in chk else 'CFF')
