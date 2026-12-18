"""우기 1.0.1 스토어 스크린샷 9개 언어 — 11-20 판(store_compose · compose2)과 같은 배경 · 폰 틀, 제목 글씨만 크롬으로(caption_render.js).
12-19: 앱 화면도 9개 언어가 되어, 폰 안 화면을 언어마다 새로 찍은 것(raw_i18n\\<언어>\\422_*.png, 같은 시연 계정 · 같은 장면)으로 쓴다. 없으면 11-20 한국어 화면.
사용: python make_shots.py [언어 …]   → C:\\woopang-app\\mockups\\우기_출시자료_1118\\스토어_다국어_1219\\<언어>\\{play_1080x1920,appstore_1290x2796}\\0N.png"""
import json, os, subprocess, sys, tempfile
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
RAW = r'C:\woopang-app\mockups\우기_출시자료_1118\raw'
RAW_I18N = r'C:\woopang-app\mockups\우기_출시자료_1118\raw_i18n'
OUT = r'C:\woopang-app\mockups\우기_출시자료_1118\스토어_다국어_1219'
NAMES = ['st01_explore', 'st02_detail', 'st03_checkout', 'st04_claim_qr', 'st05_hearts', 'st07_avatar', 'st08_radius', 'st09_shop_dash']
SIZES = [('play_1080x1920', 1080, 1920), ('appstore_1290x2796', 1290, 2796)]


def gradient(w, h, c1, c2):
    base, top = Image.new('RGB', (w, h), c1), Image.new('RGB', (w, h), c2)
    return Image.composite(top, base, Image.linear_gradient('L').resize((w, h)))


def compose(lang, name, cap_png, W, H, out):
    s = W / 1080.0
    img = gradient(W, H, (255, 246, 204), (255, 217, 78))
    glow = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((W * .5 - 640 * s, H * .42 - 640 * s, W * .5 + 640 * s, H * .42 + 640 * s), fill=(255, 255, 255, 120))
    img = Image.alpha_composite(img.convert('RGBA'), glow.filter(ImageFilter.GaussianBlur(120 * s)))
    img.alpha_composite(Image.open(cap_png).convert('RGBA'), (0, 0))
    bez, pw = int(14 * s), int(W * .735)
    sw_ = pw - 2 * bez
    src = os.path.join(RAW_I18N, lang, '422_%s.png' % name)
    shot = Image.open(src if os.path.exists(src) else os.path.join(RAW, '422_%s.png' % name)).convert('RGB')
    sh_ = int(sw_ * shot.height / shot.width)
    shot = shot.resize((sw_, sh_), Image.LANCZOS)
    px, py = (W - pw) // 2, int((96 + 104 * 2) * s + 110 * s)
    ph_h = sh_ + 2 * bez
    shadow = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle((px, py + 26 * s, px + pw, py + ph_h + 26 * s), radius=int(96 * s), fill=(40, 60, 30, 110))
    img = Image.alpha_composite(img, shadow.filter(ImageFilter.GaussianBlur(30 * s)))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((px, py, px + pw, py + ph_h), radius=int(92 * s), fill=(29, 42, 34))
    mask = Image.new('L', (sw_, sh_), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, sw_, sh_), radius=int(78 * s), fill=255)
    img.paste(shot, (px + bez, py + bez), mask)
    img.convert('RGB').save(out, 'PNG', optimize=True)


def main(langs):
    C = json.load(open(os.path.join(HERE, 'copy_all.json'), encoding='utf-8'))
    langs = langs or list(C)
    tmp = tempfile.mkdtemp(prefix='woogy_cap_')
    jobs, plan = [], []
    for lang in langs:
        for tag, W, H in SIZES:
            os.makedirs(os.path.join(OUT, lang, tag), exist_ok=True)
            for i, (name, (head, sub)) in enumerate(zip(NAMES, C[lang]['shots']), 1):
                cap = os.path.join(tmp, '%s_%d_%d.png' % (lang, W, i))
                jobs.append(dict(out=cap, W=W, lang=lang, head=head, sub=sub))
                plan.append((lang, name, cap, W, H, os.path.join(OUT, lang, tag, '%02d.png' % i)))
    jf = os.path.join(tmp, 'jobs.json')
    json.dump(jobs, open(jf, 'w', encoding='utf-8'), ensure_ascii=False)
    subprocess.run(['node', os.path.join(HERE, 'caption_render.js'), jf], check=True)
    for p in plan:
        compose(*p)
    for f in os.listdir(tmp):
        os.remove(os.path.join(tmp, f))
    os.rmdir(tmp)
    print('완료', len(plan), '장 →', OUT)


if __name__ == '__main__':
    main(sys.argv[1:])
