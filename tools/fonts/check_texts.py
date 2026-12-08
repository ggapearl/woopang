# -*- coding: utf-8 -*-
"""언어 점검 시험(lang_xx)이 모은 화면 글자(texts.tsv)를 앱 글꼴들만으로 그릴 수 있는지 본다 — 기기 시스템 글꼴에 기대지 않고.
  python check_texts.py <woopang 폴더> <texts.tsv> [...]
"""
import collections, io, os, sys, unicodedata
from fontTools.ttLib import TTFont

ROOT = sys.argv[1]
have = set()
for n in ('AppleSDGothicNeoM', 'WoopangEmoji', 'WoopangCJK'):
    have |= set(TTFont(os.path.join(ROOT, 'Assets/Resources/Fonts/%s.ttf' % n)).getBestCmap())
bad_all = 0
for tsv in sys.argv[2:]:
    miss = collections.Counter()
    lines = io.open(tsv, encoding='utf-8').read().splitlines()
    for ln in lines:
        text = ln.split('\t')[-1]
        for ch in text:
            o = ord(ch)
            if o < 0x20 or o in have or unicodedata.category(ch).startswith('C') or 0xFE00 <= o <= 0xFE0F:
                continue
            miss[ch] += 1
    bad_all += len(miss)
    print('%s · 줄 %d · 못 그리는 글자 %d %s' % (tsv, len(lines), len(miss),
          ' '.join('%s(U+%04X)x%d' % (c, ord(c), n) for c, n in miss.most_common(30))))
sys.exit(1 if bad_all else 0)
