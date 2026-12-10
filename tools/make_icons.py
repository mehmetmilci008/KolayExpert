# -*- coding: utf-8 -*-
"""
KolayExpert ribbon ikonları (resimli, düz renk "flat" stil).
Her ikon 512x512 tuvalde çizilir, 20/32/40/64/96/128 px boyutlarına küçültülür.
Grup şeritlerindeki ikon sırası SwAddin.cs içindeki komut sırasıyla aynı olmalıdır.

Kullanım:  python3 tools/make_icons.py Icons
"""
import os, sys, math
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1] if len(sys.argv) > 1 else "Icons"
os.makedirs(OUT, exist_ok=True)
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
SIZES = [20, 32, 40, 64, 96, 128]
S = 512

INK = (58, 66, 80)          # kontur
PAPER = (250, 251, 253)
BLUE = (33, 118, 199)
LBLUE = (150, 196, 240)
ORANGE = (232, 120, 30)
LORANGE = (250, 200, 140)
GREEN = (46, 160, 82)
LGREEN = (160, 220, 175)
RED = (210, 45, 45)
PURPLE = (128, 72, 180)
GREY = (150, 158, 170)
LGREY = (215, 220, 228)
YELLOW = (245, 190, 30)
TEAL = (20, 150, 160)
W = 22                       # standart çizgi kalınlığı

def font(sz): return ImageFont.truetype(FONT_B, sz)

def canvas():
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)

def doc(d, box, fill=PAPER, fold=70, outline=INK):
    x0, y0, x1, y1 = box
    pts = [(x0, y0), (x1 - fold, y0), (x1, y0 + fold), (x1, y1), (x0, y1)]
    d.polygon(pts, fill=fill)
    d.line(pts + [pts[0]], fill=outline, width=W, joint="curve")
    d.polygon([(x1 - fold, y0), (x1 - fold, y0 + fold), (x1, y0 + fold)], fill=LGREY)
    d.line([(x1 - fold, y0), (x1 - fold, y0 + fold), (x1, y0 + fold)], fill=outline, width=W, joint="curve")

def badge(d, text, cx, cy, color, w=260, h=120, fs=86):
    d.rounded_rectangle([cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2], radius=22, fill=color)
    f = font(fs)
    bb = d.textbbox((0, 0), text, font=f)
    d.text((cx - (bb[2] - bb[0]) / 2 - bb[0], cy - (bb[3] - bb[1]) / 2 - bb[1]), text, font=f, fill=(255, 255, 255))

def lines(d, x0, x1, ys, color=GREY, w=16):
    for y in ys: d.line([(x0, y), (x1, y)], fill=color, width=w)

def flat_sheet(d, ox=0, oy=0, sc=1.0, fill=LBLUE):
    """Açılmış sac (artı şekilli açınım) + kesikli büküm çizgileri."""
    def P(x, y): return (ox + x * sc, oy + y * sc)
    pts = [P(150, 60), P(330, 60), P(330, 150), P(450, 150), P(450, 330), P(330, 330),
           P(330, 450), P(150, 450), P(150, 330), P(60, 330), P(60, 150), P(150, 150)]
    d.polygon(pts, fill=fill)
    d.line(pts + [pts[0]], fill=INK, width=int(W * sc) or 1, joint="curve")
    dash = int(26 * sc)
    for (a, b) in [(P(150, 150), P(330, 150)), (P(150, 330), P(330, 330)), (P(150, 150), P(150, 330)), (P(330, 150), P(330, 330))]:
        n = int(math.dist(a, b) // (dash * 2)) + 1
        for i in range(n):
            t0, t1 = i * 2 * dash / math.dist(a, b), min(1, (i * 2 + 1) * dash / math.dist(a, b))
            d.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0), (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)],
                   fill=ORANGE, width=max(1, int(14 * sc)))

def cube(d, cx, cy, s, top=LBLUE, left=BLUE, right=(25, 90, 160)):
    h = s * 0.58
    T = [(cx, cy - s), (cx + s, cy - s + h), (cx, cy - s + 2 * h), (cx - s, cy - s + h)]
    L = [(cx - s, cy - s + h), (cx, cy - s + 2 * h), (cx, cy + s), (cx - s, cy + s - h)]
    R = [(cx + s, cy - s + h), (cx, cy - s + 2 * h), (cx, cy + s), (cx + s, cy + s - h)]
    for poly, c in [(T, top), (L, left), (R, right)]:
        d.polygon(poly, fill=c)
        d.line(poly + [poly[0]], fill=INK, width=W - 6, joint="curve")

def gear(d, cx, cy, r, color=GREY):
    teeth = 8
    pts = []
    for i in range(teeth * 2):
        a = math.pi * 2 * i / (teeth * 2)
        rr = r if i % 2 == 0 else r * 0.78
        for da in (-0.13, 0.13):
            pts.append((cx + rr * math.cos(a + da), cy + rr * math.sin(a + da)))
    d.polygon(pts, fill=color)
    d.line(pts + [pts[0]], fill=INK, width=W - 6, joint="curve")
    d.ellipse([cx - r * 0.32, cy - r * 0.32, cx + r * 0.32, cy + r * 0.32], fill=PAPER, outline=INK, width=W - 6)

def table(d, box, rows=4, cols=3, head=BLUE):
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=PAPER)
    rh = (y1 - y0) / rows
    d.rectangle([x0, y0, x1, y0 + rh], fill=head)
    for i in range(1, rows): d.line([(x0, y0 + rh * i), (x1, y0 + rh * i)], fill=INK, width=12)
    for j in range(1, cols):
        x = x0 + (x1 - x0) * j / cols
        d.line([(x, y0), (x, y1)], fill=INK, width=12)
    d.rectangle(box, outline=INK, width=W)

def qr(d, x0, y0, s):
    import random
    rnd = random.Random(7)
    n = 9; c = s / n
    d.rectangle([x0, y0, x0 + s, y0 + s], fill=PAPER, outline=INK, width=W - 8)
    for i in range(n):
        for j in range(n):
            if rnd.random() < 0.45: d.rectangle([x0 + i * c, y0 + j * c, x0 + (i + 1) * c, y0 + (j + 1) * c], fill=INK)
    for (fx, fy) in [(0, 0), (n - 3, 0), (0, n - 3)]:
        d.rectangle([x0 + fx * c, y0 + fy * c, x0 + (fx + 3) * c, y0 + (fy + 3) * c], fill=PAPER)
        d.rectangle([x0 + fx * c, y0 + fy * c, x0 + (fx + 3) * c, y0 + (fy + 3) * c], outline=INK, width=int(c * 0.55))
        d.rectangle([x0 + (fx + 1) * c, y0 + (fy + 1) * c, x0 + (fx + 2) * c, y0 + (fy + 2) * c], fill=INK)

def tag(d, cx, cy, s, color=YELLOW):
    pts = [(cx - s, cy - s * 0.6), (cx + s * 0.5, cy - s * 0.6), (cx + s, cy), (cx + s * 0.5, cy + s * 0.6), (cx - s, cy + s * 0.6)]
    d.polygon(pts, fill=color)
    d.line(pts + [pts[0]], fill=INK, width=W - 6, joint="curve")
    d.ellipse([cx + s * 0.25, cy - s * 0.12, cx + s * 0.49, cy + s * 0.12], fill=PAPER, outline=INK, width=8)

def pencil(d, x, y, s):
    pts = [(x, y), (x + s * 0.25, y - s * 0.08), (x + s, y - s * 0.83), (x + s * 0.83, y - s), (x + s * 0.08, y - s * 0.25)]
    d.polygon(pts, fill=YELLOW)
    d.line(pts + [pts[0]], fill=INK, width=W - 6, joint="curve")
    d.polygon([(x, y), (x + s * 0.25, y - s * 0.08), (x + s * 0.08, y - s * 0.25)], fill=INK)

def arrow_down(d, cx, y0, y1, color=GREEN, w=110):
    d.rectangle([cx - w * 0.28, y0, cx + w * 0.28, y1 - w * 0.6], fill=color)
    d.polygon([(cx - w * 0.75, y1 - w * 0.65), (cx + w * 0.75, y1 - w * 0.65), (cx, y1)], fill=color)

def check(d, x, y, s, color=GREEN):
    d.line([(x, y), (x + s * 0.35, y + s * 0.35), (x + s, y - s * 0.45)], fill=color, width=int(s * 0.22), joint="curve")

# ---------------------------------------------------------------- ikonlar
def i_acinim():
    im, d = canvas(); flat_sheet(d, 0, 0, 0.92); badge(d, "DXF", 330, 420, BLUE, 250, 110, 78); return im
def i_toplu_dxf():
    im, d = canvas()
    flat_sheet(d, 100, 10, 0.72, LGREY); flat_sheet(d, 55, 50, 0.72, (190, 215, 240)); flat_sheet(d, 10, 95, 0.72)
    badge(d, "DXF", 360, 430, BLUE, 230, 100, 70); return im
def i_sac_rapor():
    im, d = canvas(); doc(d, (90, 40, 420, 470)); table(d, (140, 150, 370, 400), 5, 3, ORANGE)
    flat_sheet(d, 290, 300, 0.38); return im
def i_kalinlik():
    im, d = canvas()
    for k, (c, t) in enumerate([(LGREY, 40), (LBLUE, 60), (LORANGE, 85)]):
        y = 110 + k * 120
        d.polygon([(60, y + t), (300, y + t), (400, y), (160, y)], fill=c)
        d.rectangle([60, y + t, 300, y + t + t * 0.5], fill=c)
        d.line([(60, y + t), (160, y), (400, y), (300, y + t), (60, y + t)], fill=INK, width=14, joint="curve")
        d.rectangle([60, y + t, 300, y + t + t * 0.5], outline=INK, width=14)
    d.line([(450, 90), (450, 470)], fill=RED, width=20)
    d.polygon([(420, 120), (480, 120), (450, 70)], fill=RED); d.polygon([(420, 440), (480, 440), (450, 490)], fill=RED)
    return im
def i_sac_ozellik():
    im, d = canvas(); flat_sheet(d, 0, 0, 0.8); tag(d, 360, 380, 130); return im
def i_dxf_adi():
    im, d = canvas(); doc(d, (90, 40, 400, 470))
    f = font(150); d.text((130, 150), "Aa", font=f, fill=BLUE)
    d.line([(130, 380), (360, 380)], fill=INK, width=16); d.line([(380, 320), (380, 440)], fill=ORANGE, width=18)
    return im
def i_pdf():
    im, d = canvas(); doc(d, (90, 40, 420, 470)); lines(d, 140, 330, [130, 180, 230]); badge(d, "PDF", 255, 360, RED); return im
def i_dwg():
    im, d = canvas(); doc(d, (90, 40, 420, 470))
    d.rectangle([140, 110, 300, 250], outline=INK, width=12); d.ellipse([200, 150, 260, 210], outline=INK, width=12)
    badge(d, "DWG", 255, 360, BLUE); return im
def i_step():
    im, d = canvas(); cube(d, 256, 200, 170); badge(d, "STEP", 256, 410, GREEN, 300, 120, 80); return im
def i_toplu_cizim():
    im, d = canvas()
    doc(d, (150, 20, 450, 380), LGREY, 60); doc(d, (110, 60, 410, 420), (235, 240, 248), 60); doc(d, (70, 100, 370, 470), PAPER, 60)
    lines(d, 110, 300, [170, 215, 260]); badge(d, "PDF", 230, 380, RED, 220, 100, 70); return im
def i_toplu_step():
    im, d = canvas(); cube(d, 170, 300, 110); cube(d, 350, 300, 110, LGREEN, GREEN, (30, 120, 60)); cube(d, 260, 150, 110, LORANGE, ORANGE, (190, 90, 20)); return im
def i_topla():
    im, d = canvas()
    d.polygon([(70, 200), (256, 120), (442, 200), (256, 280)], fill=(220, 180, 120))
    d.polygon([(70, 200), (256, 280), (256, 480), (70, 400)], fill=(200, 150, 90))
    d.polygon([(442, 200), (256, 280), (256, 480), (442, 400)], fill=(170, 120, 65))
    for poly in [[(70, 200), (256, 120), (442, 200), (256, 280)], [(70, 200), (256, 280), (256, 480), (70, 400)], [(442, 200), (256, 280), (256, 480), (442, 400)]]:
        d.line(poly + [poly[0]], fill=INK, width=W - 6, joint="curve")
    arrow_down(d, 256, 0, 230, GREEN, 130); return im
def i_ozellik_editor():
    im, d = canvas(); doc(d, (70, 40, 400, 470))
    for k in range(4):
        y = 140 + k * 75
        d.rectangle([120, y, 190, y + 40], fill=BLUE); d.line([(210, y + 20), (340, y + 20)], fill=GREY, width=16)
    pencil(d, 300, 470, 190); return im
def i_toplu_ozellik():
    im, d = canvas(); tag(d, 230, 150, 150, LGREY); tag(d, 260, 270, 150, LORANGE); tag(d, 290, 390, 150, YELLOW); return im
def i_std_ozellik():
    im, d = canvas(); doc(d, (90, 40, 420, 470))
    for k in range(4):
        y = 150 + k * 75
        check(d, 130, y + 10, 60); d.line([(220, y + 10), (370, y + 10)], fill=GREY, width=16)
    return im
def i_bom():
    im, d = canvas(); table(d, (50, 80, 462, 440), 5, 3, BLUE)
    for k in range(1, 5):
        y = 80 + (360 / 5) * k + 14
        d.rectangle([70, y, 70 + 100, y + 44], fill=LORANGE)
    return im
def i_renklendir():
    im, d = canvas()
    d.ellipse([50, 70, 460, 450], fill=(240, 225, 200)); d.ellipse([50, 70, 460, 450], outline=INK, width=W)
    d.ellipse([300, 300, 380, 380], fill=(0, 0, 0, 0)); d.ellipse([300, 300, 380, 380], fill=PAPER, outline=INK, width=14)
    for (x, y, c) in [(140, 160, RED), (240, 120, YELLOW), (340, 170, GREEN), (130, 280, BLUE), (220, 350, PURPLE)]:
        d.ellipse([x - 42, y - 42, x + 42, y + 42], fill=c, outline=INK, width=10)
    return im
def i_renk_sil():
    im, d = canvas()
    d.polygon([(110, 330), (290, 150), (420, 280), (240, 460)], fill=(240, 120, 150))
    d.polygon([(110, 330), (190, 250), (320, 380), (240, 460)], fill=PAPER)
    d.line([(110, 330), (290, 150), (420, 280), (240, 460), (110, 330)], fill=INK, width=W, joint="curve")
    d.line([(190, 250), (320, 380)], fill=INK, width=16)
    d.line([(60, 470), (460, 470)], fill=GREY, width=16); return im
def i_goster():
    im, d = canvas()
    d.chord([40, 130, 472, 470], 180, 360, fill=PAPER); d.chord([40, 50, 472, 390], 0, 180, fill=PAPER)
    d.arc([40, 130, 472, 470], 200, 340, fill=INK, width=W); d.arc([40, 50, 472, 390], 20, 160, fill=INK, width=W)
    d.ellipse([170, 170, 342, 342], fill=BLUE, outline=INK, width=W); d.ellipse([225, 225, 287, 287], fill=INK)
    d.ellipse([270, 205, 300, 235], fill=PAPER); return im
def i_kutle():
    im, d = canvas()
    d.polygon([(110, 470), (402, 470), (350, 170), (162, 170)], fill=GREY)
    d.line([(110, 470), (402, 470), (350, 170), (162, 170), (110, 470)], fill=INK, width=W, joint="curve")
    d.ellipse([196, 50, 316, 170], outline=INK, width=W)
    f = font(120); bb = d.textbbox((0, 0), "kg", font=f); d.text((256 - (bb[2] - bb[0]) / 2 - bb[0], 260), "kg", font=f, fill=PAPER)
    return im
def i_cizim_ac():
    im, d = canvas(); doc(d, (60, 40, 390, 470))
    d.rectangle([110, 110, 250, 230], outline=INK, width=12); d.rectangle([110, 260, 250, 380], outline=INK, width=12)
    d.ellipse([280, 120, 340, 180], outline=INK, width=12)
    d.rectangle([250, 330, 470, 400], fill=GREEN); d.polygon([(400, 280), (490, 365), (400, 450)], fill=GREEN)
    return im
def i_renk_katalog():
    im, d = canvas()
    cols = [RED, ORANGE, YELLOW, GREEN, BLUE, PURPLE]
    for k, c in enumerate(cols):
        ang = -60 + k * 22
        a = math.radians(ang)
        cx, cy = 140, 430
        pts = []
        for (r, da) in [(0, 0), (360, -7), (360, 7)]:
            pts.append((cx + r * math.cos(a + math.radians(da) - math.pi / 2 + 0.6), cy + r * math.sin(a + math.radians(da) - math.pi / 2 + 0.6)))
        x0, y0 = cx, cy
        w = 70
        corners = [(-w / 2, 0), (w / 2, 0), (w / 2, -360), (-w / 2, -360)]
        rot = [(x0 + px * math.cos(a) - py * math.sin(a), y0 + px * math.sin(a) + py * math.cos(a)) for px, py in corners]
        d.polygon(rot, fill=c); d.line(rot + [rot[0]], fill=INK, width=10, joint="curve")
    d.ellipse([115, 405, 165, 455], fill=PAPER, outline=INK, width=10); return im
def i_qr():
    im, d = canvas(); doc(d, (60, 40, 420, 470), PAPER, 60); qr(d, 150, 170, 220); return im
def i_toplu_qr():
    im, d = canvas()
    doc(d, (140, 20, 460, 400), LGREY, 50); doc(d, (100, 60, 420, 440), (235, 240, 248), 50); doc(d, (60, 100, 380, 480), PAPER, 50)
    qr(d, 120, 200, 200); return im
def i_toplu_kaydet():
    im, d = canvas()
    def disk(x, y, s, c):
        d.rounded_rectangle([x, y, x + s, y + s], radius=s * 0.08, fill=c, outline=INK, width=W - 6)
        d.rectangle([x + s * 0.22, y, x + s * 0.72, y + s * 0.32], fill=LGREY, outline=INK, width=12)
        d.rectangle([x + s * 0.55, y + s * 0.05, x + s * 0.66, y + s * 0.27], fill=INK)
        d.rectangle([x + s * 0.18, y + s * 0.52, x + s * 0.82, y + s * 0.95], fill=PAPER, outline=INK, width=12)
    disk(150, 30, 300, (100, 140, 190)); disk(60, 170, 300, BLUE); return im
def i_klasor():
    im, d = canvas()
    d.polygon([(50, 110), (200, 110), (240, 160), (460, 160), (460, 440), (50, 440)], fill=(230, 170, 50))
    d.polygon([(50, 220), (470, 220), (440, 440), (50, 440)], fill=YELLOW)
    d.line([(50, 110), (200, 110), (240, 160), (460, 160), (460, 440), (50, 440), (50, 110)], fill=INK, width=W, joint="curve")
    d.line([(50, 220), (460, 220)], fill=INK, width=16); return im
def i_ayarlar():
    im, d = canvas(); gear(d, 256, 256, 210, (120, 130, 145)); return im
def i_hakkinda():
    im, d = canvas()
    d.ellipse([50, 50, 462, 462], fill=BLUE, outline=INK, width=W)
    d.ellipse([226, 110, 286, 170], fill=PAPER); d.rounded_rectangle([222, 210, 290, 400], radius=20, fill=PAPER); return im
def i_main():
    im, d = canvas()
    d.rounded_rectangle([20, 20, 492, 492], radius=90, fill=(200, 40, 40))
    flat_sheet(d, 60, 60, 0.76, (255, 255, 255)); return im

GROUPS = {
    "sac": [i_acinim, i_toplu_dxf, i_sac_rapor, i_kalinlik, i_sac_ozellik, i_dxf_adi],
    "exp": [i_pdf, i_dwg, i_step, i_toplu_cizim, i_toplu_step, i_topla],
    "prp": [i_ozellik_editor, i_toplu_ozellik, i_std_ozellik],
    "asm": [i_bom, i_renklendir, i_renk_sil, i_goster, i_kutle, i_cizim_ac, i_renk_katalog],
    "drw": [i_qr, i_toplu_qr],
    "tol": [i_toplu_kaydet, i_klasor, i_ayarlar, i_hakkinda],
}

def scaled(im, s):
    return im.resize((s, s), Image.LANCZOS)

if __name__ == "__main__":
    cache = {}
    for key, funcs in GROUPS.items():
        big = [cache.setdefault(f.__name__, f()) for f in funcs]
        for s in SIZES:
            strip = Image.new("RGBA", (s * len(big), s), (0, 0, 0, 0))
            for i, im in enumerate(big): strip.paste(scaled(im, s), (i * s, 0))
            strip.save(os.path.join(OUT, "%s_%d.png" % (key, s)))
    m = i_main()
    for s in SIZES: scaled(m, s).save(os.path.join(OUT, "main_%d.png" % s))
    # önizleme sayfası
    names = [f for fs in GROUPS.values() for f in fs]
    prev = Image.new("RGB", (len(names) * 70 + 20, 200), (240, 240, 240))
    for i, f in enumerate(names):
        prev.paste(scaled(cache[f.__name__], 64), (10 + i * 70, 10), scaled(cache[f.__name__], 64))
        prev.paste(scaled(cache[f.__name__], 32), (26 + i * 70, 90), scaled(cache[f.__name__], 32))
        prev.paste(scaled(cache[f.__name__], 20), (32 + i * 70, 140), scaled(cache[f.__name__], 20))
    prev.save("/tmp/ikon_onizleme.png")
    print("ok")
