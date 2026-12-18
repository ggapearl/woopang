# -*- coding: utf-8 -*-
"""Play 대표 그래픽 영어판 1024×500 — 외국어 등록정보(en-US 등 10개)용. 한국어판(make_icons.py)과 같은 배치 · 색, 글만 영어.
2026-12-18 우기 스토어 9개 언어(대표님) — 한글이 든 대표 그림은 외국어 페이지에 영어판을 따로 넣는다(피움컷과 같게).
  python make_feature_en.py   → store/feature_1024x500_en.png
글꼴: 동글(Dongle Bold, SIL OFL) 의 우기 웹 글꼴판(server/static/fonts/Dongle-Wordmark.ttf — 영문 · 숫자가 다 들어 있다)."""
from fontTools.ttLib import TTFont
from PIL import Image, ImageDraw, ImageFilter, ImageFont

import make_icons as M

FONT = r'C:\woogy-app\server\static\fonts\Dongle-Wordmark.ttf'


def line(text, color, width=None, height=None):
    cmap = TTFont(FONT).getBestCmap()
    missing = ''.join(sorted({c for c in text if ord(c) not in cmap}))
    if missing:
        raise SystemExit('글꼴에 없는 글자: %s' % missing)
    font = ImageFont.truetype(FONT, 400)
    left, top, right, bottom = font.getbbox(text)
    im = Image.new('RGBA', (right - left + 40, bottom - top + 40), (0, 0, 0, 0))
    ImageDraw.Draw(im).text((20 - left, 20 - top), text, font=font, fill=color)
    im = im.crop(im.getchannel('A').getbbox())
    k = width / im.width if width else height / im.height
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def main():
    icon, _ = M.base_icon()
    W, H = 1024, 500
    bg = Image.new('RGB', (W, H), '#FFE98A')
    px = bg.load()
    for y in range(H):
        for x in range(W):
            t = (x / W * 0.6 + y / H * 0.4)
            px[x, y] = (255, int(243 - 22 * t), int(191 - 95 * t))
    f = bg.convert('RGBA')
    ic = M.rounded(icon.resize((300, 300), Image.LANCZOS), 0.22)
    sh = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    sh.paste((60, 90, 40, 90), (86 + 6, 100 + 12, 86 + 306, 100 + 312), M.rounded(Image.new('RGB', (300, 300)), 0.22).split()[3])
    f.alpha_composite(sh.filter(ImageFilter.GaussianBlur(14)))
    f.alpha_composite(ic, (80, 100))
    rows = [line('Neighborhood Angels', '#1B5E39', width=508), line('woogy', '#2A6B42', width=330),
            line('Help your neighbors through local shops', '#3F5247', width=508)]
    gaps = [28, 36]
    top = 250 - (sum(r.height for r in rows) + sum(gaps)) // 2
    for r, gap in zip(rows, gaps + [0]):
        f.alpha_composite(r, (444, top))
        top += r.height + gap
    out = M.STORE / 'feature_1024x500_en.png'
    f.convert('RGB').save(out, optimize=True)
    print('done', out)


if __name__ == '__main__':
    main()
