# 앱 문구에서 글꼴로 못 그리는 글자 찾기
#   python glyph_scan.py <woopang 폴더> [추가 글꼴.ttf ...]
import collections, glob, io, os, re, sys, unicodedata
from fontTools.ttLib import TTFont

ROOT = sys.argv[1]
fonts = [os.path.join(ROOT, 'Assets/Resources/Fonts/AppleSDGothicNeoM.ttf'),
         os.path.join(ROOT, 'Assets/Resources/Fonts/WoopangEmoji.ttf')] + sys.argv[2:]
have = set()
for f in fonts:
    have |= set(TTFont(f, fontNumber=0).getBestCmap())

def norm(p):
    return p.replace(os.sep, '/')

files = [p for p in glob.glob(os.path.join(ROOT, 'Assets/**/*.cs'), recursive=True)
         if '/TextMesh Pro/' not in norm(p) and '/_Recovery/' not in norm(p)]
files += glob.glob(os.path.join(ROOT, 'Assets/Redesign0926/Text/*.txt'))
files += glob.glob(os.path.join(ROOT, 'Assets/Resources/**/*.txt'), recursive=True)
files += glob.glob(os.path.join(ROOT, 'Assets/Resources/**/*.json'), recursive=True)

miss = collections.Counter()
where = collections.defaultdict(set)


def scan(text, src):
    for ch in text:
        o = ord(ch)
        if o < 0x80 or o in have:
            continue
        cat = unicodedata.category(ch)
        if cat.startswith('C') or (cat == 'Zs' and o != 0x3000):
            continue
        if 0xFE00 <= o <= 0xFE0F or o >= 0x1F000 or 0x2600 <= o <= 0x27BF or o in (0x200D, 0x20E3):
            continue   # 이모지는 이모지 글꼴 몫
        miss[ch] += 1
        where[ch].add(src)


for p in files:
    try:
        t = io.open(p, encoding='utf-8-sig').read()
    except Exception:
        continue
    scan(t, os.path.basename(p))
s = io.open(os.path.join(ROOT, 'Assets/Scenes/woopang_0926.unity'), encoding='utf-8').read()
s = re.sub(r'\\u([0-9a-fA-F]{4})', lambda m: chr(int(m.group(1), 16)), s)
scan(s, 'woopang_0926.unity')


def kind(ch):
    o = ord(ch)
    if 0x4E00 <= o <= 0x9FFF or 0x3400 <= o <= 0x4DBF:
        return 'CJK'
    if 0x3040 <= o <= 0x30FF:
        return 'kana'
    if 0x80 <= o <= 0x24F:
        return 'latin'
    return 'symbol'


by = collections.defaultdict(list)
for ch, n in miss.most_common():
    by[kind(ch)].append(ch)
for k, v in by.items():
    print(k, len(v), ''.join(v[:600]))
print('total missing', len(miss), '· files', len({f for w in where.values() for f in w}))
for ch in by.get('symbol', [])[:40]:
    print('  U+%04X %s %s' % (ord(ch), unicodedata.name(ch, '?'), sorted(where[ch])[:3]))
io.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'missing_chars.txt'), 'w', encoding='utf-8').write(''.join(miss))
