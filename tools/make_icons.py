# -*- coding: utf-8 -*-
"""
KolayExpert ribbon ikonları — sade çizgi stili.
Her grup tek renk, kalın kontur, hafif dolgu; küçük yazı yok (yalnız PDF/DWG/STEP gibi format harfleri).
512x512 tuvalde çizilir, 20/32/40/64/96/128 px'e küçültülür.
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
SW = 38  # kontur kalınlığı

COLORS = {
    "sac": (222, 110, 28),
    "exp": (33, 110, 190),
    "prp": (40, 150, 80),
    "asm": (120, 70, 175),
    "drw": (20, 140, 150),
    "tol": (90, 100, 115),
}

def tint(c, k=0.82):
    return tuple(int(v + (255 - v) * k) for v in c) + (255,)

class Pen:
    def __init__(self, color):
        self.im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)
        self.c = color + (255,)
        self.f = tint(color)

    def poly(self, pts, fill=True, w=SW):
        if fill: self.d.polygon(pts, fill=self.f)
        self.d.line(pts + [pts[0]], fill=self.c, width=w, joint="curve")
        for p in pts: self.d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=self.c)

    def rect(self, x0, y0, x1, y1, fill=True, r=36, w=SW):
        self.d.rounded_rectangle([x0, y0, x1, y1], radius=r, fill=self.f if fill else None, outline=self.c, width=w)

    def line(self, pts, w=SW):
        self.d.line(pts, fill=self.c, width=w, joint="curve")
        for p in (pts[0], pts[-1]): self.d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=self.c)

    def circle(self, cx, cy, r, fill=True, w=SW, solid=False):
        self.d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=self.c if solid else (self.f if fill else None),
                       outline=self.c, width=w)

    def dash(self, a, b, w=22, seg=34):
        L = math.dist(a, b); n = int(L // (seg * 2)) + 1
        for i in range(n):
            t0, t1 = i * 2 * seg / L, min(1, (i * 2 + 1) * seg / L)
            self.d.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0),
                         (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], fill=self.c, width=w)

    def text(self, t, cx, cy, size):
        f = ImageFont.truetype(FONT_B, size)
        bb = self.d.textbbox((0, 0), t, font=f)
        self.d.text((cx - (bb[2] - bb[0]) / 2 - bb[0], cy - (bb[3] - bb[1]) / 2 - bb[1]), t, font=f, fill=self.c)

    def doc(self, x0=110, y0=50, x1=402, y1=462, fold=90):
        self.poly([(x0, y0), (x1 - fold, y0), (x1, y0 + fold), (x1, y1), (x0, y1)])
        self.line([(x1 - fold, y0), (x1 - fold, y0 + fold), (x1, y0 + fold)])

# ---------------------------------------------------------------- yardımcı şekiller
def plus_sheet(p, ox=0, oy=0, k=1.0, dashed=True):
    P = lambda x, y: (ox + x * k, oy + y * k)
    p.poly([P(170, 70), P(342, 70), P(342, 170), P(442, 170), P(442, 342), P(342, 342), P(342, 442),
            P(170, 442), P(170, 342), P(70, 342), P(70, 170), P(170, 170)], w=int(SW * max(k, 0.8)))
    if dashed:
        p.dash(P(170, 170), P(342, 170), w=int(20 * k)); p.dash(P(170, 342), P(342, 342), w=int(20 * k))
        p.dash(P(170, 170), P(170, 342), w=int(20 * k)); p.dash(P(342, 170), P(342, 342), w=int(20 * k))

def cube(p, cx, cy, s, w=SW):
    h = s * 0.55
    top = [(cx, cy - s), (cx + s, cy - s + h), (cx, cy - s + 2 * h), (cx - s, cy - s + h)]
    p.poly([(cx, cy - s), (cx + s, cy - s + h), (cx + s, cy + s - h), (cx, cy + s), (cx - s, cy + s - h), (cx - s, cy - s + h)], w=w)
    p.line([(cx - s, cy - s + h), (cx, cy - s + 2 * h), (cx + s, cy - s + h)], w=w)
    p.line([(cx, cy - s + 2 * h), (cx, cy + s)], w=w)

def tag(p, cx, cy, s):
    p.poly([(cx - s, cy - s * 0.55), (cx + s * 0.45, cy - s * 0.55), (cx + s, cy), (cx + s * 0.45, cy + s * 0.55), (cx - s, cy + s * 0.55)])
    p.circle(cx + s * 0.38, cy, s * 0.11, fill=False, w=24)

def arrow_right(p, x0, x1, y):
    p.line([(x0, y), (x1, y)]); p.line([(x1 - 70, y - 70), (x1, y), (x1 - 70, y + 70)])

def arrow_down(p, x, y0, y1):
    p.line([(x, y0), (x, y1)]); p.line([(x - 70, y1 - 70), (x, y1), (x + 70, y1 - 70)])

# ---------------------------------------------------------------- ikonlar
def i_acinim(c): p = Pen(c); plus_sheet(p); return p.im
def i_toplu_acinim(c):
    p = Pen(c); plus_sheet(p, 130, 0, 0.72, False); plus_sheet(p, 0, 130, 0.72); return p.im
def i_sac_rapor(c):
    p = Pen(c); p.doc()
    for y in (190, 270, 350): p.line([(180, y), (330, y)], w=30)
    return p.im
def i_kalinlik(c):
    p = Pen(c)
    p.rect(60, 90, 360, 170, r=20); p.rect(60, 340, 360, 420, r=20)
    p.line([(440, 80), (440, 430)], w=30)
    p.line([(395, 130), (440, 80), (485, 130)], w=30); p.line([(395, 380), (440, 430), (485, 380)], w=30)
    return p.im
def i_sac_ozellik(c): p = Pen(c); tag(p, 256, 256, 200); return p.im
def i_dosya_adi(c):
    p = Pen(c); p.rect(50, 170, 462, 342, r=40)
    p.line([(130, 256), (300, 256)], w=34); p.line([(370, 200), (370, 312)], w=30)
    return p.im

def i_pdf(c): p = Pen(c); p.doc(); p.text("PDF", 256, 320, 120); return p.im
def i_dwg(c): p = Pen(c); p.doc(); p.text("DWG", 256, 320, 108); return p.im
def i_step(c): p = Pen(c); cube(p, 256, 256, 200); return p.im
def i_toplu_cizim(c):
    p = Pen(c); p.doc(170, 20, 450, 400, 70); p.doc(70, 110, 350, 490, 70); return p.im
def i_toplu_step(c):
    p = Pen(c); cube(p, 340, 170, 130, 32); cube(p, 170, 340, 130, 32); return p.im
def i_topla(c):
    p = Pen(c)
    p.poly([(70, 230), (442, 230), (442, 460), (70, 460)])
    p.line([(70, 230), (140, 150), (372, 150), (442, 230)])
    arrow_down(p, 256, 40, 330)
    return p.im

def i_ozellik(c):
    p = Pen(c); p.doc()
    for y in (180, 260, 340):
        p.circle(190, y, 18, solid=True, w=8); p.line([(240, y), (330, y)], w=28)
    return p.im
def i_toplu_ozellik(c):
    p = Pen(c); tag(p, 300, 190, 150); tag(p, 220, 330, 150); return p.im
def i_std_ozellik(c):
    p = Pen(c); p.doc()
    for y in (190, 290):
        p.line([(170, y), (205, y + 35), (265, y - 35)], w=30); p.line([(290, y), (340, y)], w=28)
    p.line([(170, 380), (340, 380)], w=28)
    return p.im

def i_bom(c):
    p = Pen(c); p.rect(60, 90, 452, 422, r=30)
    p.line([(60, 190), (452, 190)], w=30); p.line([(60, 300), (452, 300)], w=26)
    p.line([(190, 90), (190, 422)], w=26)
    return p.im
def i_renklendir(c):
    p = Pen(c); p.circle(256, 256, 200)
    for (x, y) in [(180, 170), (300, 150), (360, 250), (170, 290)]: p.circle(x, y, 34, solid=True, w=6)
    return p.im
def i_renk_sil(c):
    p = Pen(c)
    p.poly([(100, 330), (290, 140), (420, 270), (230, 460)])
    p.line([(180, 250), (310, 380)], w=30)
    return p.im
def i_goster(c):
    p = Pen(c)
    p.d.chord([40, 130, 472, 470], 200, 340, fill=p.f); p.d.chord([40, 50, 472, 390], 20, 160, fill=p.f)
    p.d.arc([40, 130, 472, 470], 200, 340, fill=p.c, width=SW); p.d.arc([40, 50, 472, 390], 20, 160, fill=p.c, width=SW)
    p.circle(256, 256, 70, solid=True, w=10)
    return p.im
def i_kutle(c):
    p = Pen(c)
    p.poly([(100, 450), (412, 450), (360, 190), (152, 190)])
    p.circle(256, 120, 60, fill=False)
    p.text("kg", 256, 335, 120)
    return p.im
def i_resim_ac(c):
    p = Pen(c); p.doc(60, 50, 330, 462, 80); arrow_right(p, 250, 470, 330); return p.im
def i_renk_katalog(c):
    p = Pen(c)
    for k, ang in enumerate((-35, 0, 35)):
        a = math.radians(ang); cx, cy, w, h = 256, 440, 110, 360
        pts = [(-w / 2, 0), (w / 2, 0), (w / 2, -h), (-w / 2, -h)]
        p.poly([(cx + x * math.cos(a) - y * math.sin(a), cy + x * math.sin(a) + y * math.cos(a)) for x, y in pts], w=30)
    p.circle(256, 400, 18, solid=True, w=6)
    return p.im

def i_maliyet(c):
    p = Pen(c)
    p.circle(200, 300, 150)
    p.circle(330, 190, 130)
    p.text("₺", 330, 195, 170)
    return p.im

def i_qr(c):
    p = Pen(c)
    for (x, y) in [(70, 70), (302, 70), (70, 302)]:
        p.rect(x, y, x + 140, y + 140, r=20, fill=False, w=34); p.d.rectangle([x + 48, y + 48, x + 92, y + 92], fill=p.c)
    for (x, y) in [(310, 310), (390, 310), (310, 390), (390, 390), (350, 350)]:
        p.d.rectangle([x, y, x + 50, y + 50], fill=p.c)
    return p.im
def i_toplu_qr(c):
    p = Pen(c); p.rect(150, 40, 470, 360, r=30)
    q = Pen(c); qi = i_qr(c).resize((300, 300), Image.LANCZOS)
    p.rect(40, 150, 360, 470, r=30); p.im.alpha_composite(qi, (50, 160))
    return p.im

def i_kaydet(c):
    p = Pen(c); p.rect(70, 70, 442, 442, r=40)
    p.rect(150, 70, 362, 190, r=10, fill=False, w=30); p.rect(140, 290, 372, 442, r=10, fill=False, w=30)
    return p.im
def i_klasor(c):
    p = Pen(c)
    p.poly([(50, 120), (200, 120), (240, 170), (462, 170), (462, 420), (50, 420)])
    p.line([(50, 230), (462, 230)], w=30)
    return p.im
def i_ayarlar(c):
    p = Pen(c); teeth = 8; pts = []
    for i in range(teeth * 2):
        a = math.pi * 2 * i / (teeth * 2); rr = 210 if i % 2 == 0 else 165
        for da in (-0.14, 0.14): pts.append((256 + rr * math.cos(a + da), 256 + rr * math.sin(a + da)))
    p.poly(pts, w=30); p.circle(256, 256, 65, fill=False, w=34)
    return p.im
def i_hakkinda(c):
    p = Pen(c); p.circle(256, 256, 200)
    p.circle(256, 160, 26, solid=True, w=4); p.line([(256, 240), (256, 370)], w=46)
    return p.im
def i_main(c):
    p = Pen(c); plus_sheet(p); return p.im

GROUPS = {
    "sac": [i_acinim, i_toplu_acinim, i_sac_rapor, i_kalinlik, i_sac_ozellik, i_dosya_adi],
    "exp": [i_pdf, i_dwg, i_step, i_toplu_cizim, i_toplu_step, i_topla],
    "prp": [i_ozellik, i_toplu_ozellik, i_std_ozellik],
    "asm": [i_bom, i_renklendir, i_renk_sil, i_goster, i_kutle, i_resim_ac, i_renk_katalog, i_maliyet],
    "drw": [i_qr, i_toplu_qr],
    "tol": [i_kaydet, i_klasor, i_ayarlar, i_hakkinda],
}

def scaled(im, s):
    # küçük boyutlarda kenar boşluğu bırakıp keskinleştir
    pad = max(1, s // 16)
    inner = im.resize((s - 2 * pad, s - 2 * pad), Image.LANCZOS)
    out = Image.new("RGBA", (s, s), (0, 0, 0, 0)); out.paste(inner, (pad, pad), inner)
    return out

if __name__ == "__main__":
    cache = {}
    for key, funcs in GROUPS.items():
        big = [cache.setdefault(f.__name__, f(COLORS[key])) for f in funcs]
        for s in SIZES:
            strip = Image.new("RGBA", (s * len(big), s), (0, 0, 0, 0))
            for i, im in enumerate(big): strip.paste(scaled(im, s), (i * s, 0))
            strip.save(os.path.join(OUT, "%s_%d.png" % (key, s)))
    m = i_main((200, 40, 40))
    for s in SIZES: scaled(m, s).save(os.path.join(OUT, "main_%d.png" % s))
    print("ok")
