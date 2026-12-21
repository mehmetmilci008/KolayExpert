# -*- coding: utf-8 -*-
"""
KolayExpert ribbon ikonları — profesyonel düz (flat) stil.
Nesne gövdeleri nötr (beyaz kağıt / gri metal, koyu lacivert kontur, hafif degrade),
grubun vurgu rengi anahtar öğede; eylem ikonlarında sağ altta yuvarlak rozet (ok, artı, onay...).
512x512 tuvalde çizilir, 20/32/40/64/96/128 px'e küçültülür (LANCZOS = kenar yumuşatma).
Grup şeritlerindeki ikon sırası SwAddin.cs içindeki komut sırasıyla aynı olmalıdır.

Kullanım:  python3 tools/make_icons.py Icons            (tüm gruplar)
           python3 tools/make_icons.py Icons prp cut    (yalnız verilen gruplar)
"""
import os, sys, math
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1] if len(sys.argv) > 1 else "Icons"
ONLY = set(sys.argv[2:])
os.makedirs(OUT, exist_ok=True)
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
for f in ("/usr/share/fonts/opentype/inter/Inter-Black.otf", "/usr/share/fonts/opentype/inter/Inter-ExtraBold.otf"):
    if os.path.exists(f): FONT_B = f; break
if not os.path.exists(FONT_B):   # Windows
    for f in (r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf"):
        if os.path.exists(f): FONT_B = f; break
SIZES = [20, 32, 40, 64, 96, 128]
S = 512
W = 26                         # kontur kalınlığı (32 px'de ~1.6 px)
OUTL = (44, 56, 78, 255)       # kontur: koyu lacivert-gri
PAPER = ((255, 255, 255), (226, 232, 241))
METAL = ((222, 228, 236), (168, 180, 196))
WHITE = (255, 255, 255, 255)

ACC = {
    "sac": (236, 120, 30),
    "exp": (28, 118, 214),
    "prp": (30, 158, 92),
    "asm": (124, 77, 205),
    "drw": (0, 148, 160),
    "tol": (84, 98, 120),
    "cut": (200, 72, 56),
}
RED = (214, 48, 49); BLUE = (28, 118, 214); GOLD = ((255, 214, 92), (226, 158, 20)); AMBER = ((255, 205, 90), (236, 160, 40))

def rgba(c, a=255): return tuple(c[:3]) + (a,)
def mix(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def light(c, t=0.55): return mix(c, (255, 255, 255), t)
def dark(c, t=0.25): return mix(c, (0, 0, 0), t)

class Cv:
    def __init__(self):
        self.im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    # degrade dolgu: maske şekliyle dikey degrade
    def grad(self, draw_mask, c0, c1, box=(0, 0, S, S)):
        m = Image.new("L", (S, S), 0); draw_mask(ImageDraw.Draw(m))
        g = Image.new("RGBA", (S, S))
        gd = ImageDraw.Draw(g)
        y0, y1 = box[1], box[3]
        for y in range(S):
            t = 0 if y <= y0 else (1 if y >= y1 else (y - y0) / max(1, y1 - y0))
            gd.line([(0, y), (S, y)], fill=rgba(mix(c0, c1, t)))
        self.im.paste(g, (0, 0), m)

    def poly(self, pts, fill=PAPER, w=W, outline=OUTL):
        ys = [p[1] for p in pts]
        if fill is not None:
            if isinstance(fill[0], tuple): self.grad(lambda d: d.polygon(pts, fill=255), fill[0], fill[1], (0, min(ys), 0, max(ys)))
            else: self.d.polygon(pts, fill=rgba(fill))
        if w:
            self.d.line(pts + [pts[0]], fill=outline, width=w, joint="curve")
            for p in pts: self.d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=outline)

    def rect(self, x0, y0, x1, y1, fill=PAPER, r=28, w=W, outline=OUTL):
        if fill is not None:
            if isinstance(fill[0], tuple): self.grad(lambda d: d.rounded_rectangle([x0, y0, x1, y1], radius=r, fill=255), fill[0], fill[1], (0, y0, 0, y1))
            else: self.d.rounded_rectangle([x0, y0, x1, y1], radius=r, fill=rgba(fill))
        if w: self.d.rounded_rectangle([x0, y0, x1, y1], radius=r, outline=outline, width=w)

    def circle(self, cx, cy, r, fill=PAPER, w=W, outline=OUTL):
        if fill is not None:
            if isinstance(fill[0], tuple): self.grad(lambda d: d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=255), fill[0], fill[1], (0, cy - r, 0, cy + r))
            else: self.d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=rgba(fill))
        if w: self.d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=outline, width=w)

    def line(self, pts, w=W, c=OUTL, cap=True):
        self.d.line(pts, fill=rgba(c), width=w, joint="curve")
        if cap:
            for p in (pts[0], pts[-1]): self.d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=rgba(c))

    def dash(self, a, b, c, w=18, seg=30):
        L = math.dist(a, b); n = int(L // (seg * 2)) + 1
        for i in range(n):
            t0, t1 = i * 2 * seg / L, min(1, (i * 2 + 1) * seg / L)
            self.d.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0),
                         (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], fill=rgba(c), width=w)

    def text(self, t, cx, cy, size, c=WHITE):
        f = ImageFont.truetype(FONT_B, size)
        bb = self.d.textbbox((0, 0), t, font=f)
        self.d.text((cx - (bb[2] - bb[0]) / 2 - bb[0], cy - (bb[3] - bb[1]) / 2 - bb[1]), t, font=f, fill=rgba(c))

    # ------------------------------------------------------------ ortak nesneler
    def doc(self, x0=96, y0=36, x1=388, y1=476, fold=88, fill=PAPER):
        self.poly([(x0, y0), (x1 - fold, y0), (x1, y0 + fold), (x1, y1), (x0, y1)], fill=fill)
        self.poly([(x1 - fold, y0), (x1 - fold, y0 + fold), (x1, y0 + fold)], fill=(205, 213, 225))

    def band(self, x0, y0, x1, y1, color, label=None, size=96):
        self.rect(x0, y0, x1, y1, fill=(light(color, 0.12), dark(color, 0.12)), r=14, w=0)
        if label: self.text(label, (x0 + x1) / 2, (y0 + y1) / 2 + 2, size)

    def rows(self, x0, x1, ys, c=(150, 162, 180), w=22):
        for y in ys: self.line([(x0, y), (x1, y)], w=w, c=c)

    def badge(self, kind, color, cx=384, cy=384, r=104):
        # beyaz halka + vurgu rengi daire + beyaz sembol
        self.d.ellipse([cx - r - 20, cy - r - 20, cx + r + 20, cy + r + 20], fill=WHITE)
        self.circle(cx, cy, r, fill=(light(color, 0.10), dark(color, 0.18)), w=0)
        k = r / 100.0; L = lambda pts: [(cx + x * k, cy + y * k) for x, y in pts]
        if kind == "plus": self.line(L([(-48, 0), (48, 0)]), w=int(30 * k), c=WHITE); self.line(L([(0, -48), (0, 48)]), w=int(30 * k), c=WHITE)
        elif kind == "right": self.line(L([(-48, 0), (44, 0)]), w=int(28 * k), c=WHITE); self.line(L([(6, -40), (46, 0), (6, 40)]), w=int(28 * k), c=WHITE)
        elif kind == "down": self.line(L([(0, -50), (0, 42)]), w=int(28 * k), c=WHITE); self.line(L([(-40, 4), (0, 44), (40, 4)]), w=int(28 * k), c=WHITE)
        elif kind == "check": self.line(L([(-46, 2), (-14, 34), (48, -32)]), w=int(30 * k), c=WHITE)
        elif kind == "x": self.line(L([(-38, -38), (38, 38)]), w=int(30 * k), c=WHITE); self.line(L([(-38, 38), (38, -38)]), w=int(30 * k), c=WHITE)
        elif kind == "stack":
            for dy in (-30, 0, 30): self.line(L([(-42, dy), (42, dy)]), w=int(20 * k), c=WHITE)
        elif kind == "pen": self.line(L([(-40, 40), (36, -36)]), w=int(30 * k), c=WHITE); self.line(L([(-46, 46), (-30, 46)]), w=int(14 * k), c=WHITE)

    def cube(self, cx, cy, s, color, w=W):
        h = s * 0.56
        top = [(cx, cy - s), (cx + s, cy - s + h), (cx, cy - s + 2 * h), (cx - s, cy - s + h)]
        left = [(cx - s, cy - s + h), (cx, cy - s + 2 * h), (cx, cy + s), (cx - s, cy + s - h)]
        right = [(cx + s, cy - s + h), (cx, cy - s + 2 * h), (cx, cy + s), (cx + s, cy + s - h)]
        self.poly(top, fill=light(color, 0.55), w=0); self.poly(left, fill=light(color, 0.15), w=0); self.poly(right, fill=dark(color, 0.12), w=0)
        out = [(cx, cy - s), (cx + s, cy - s + h), (cx + s, cy + s - h), (cx, cy + s), (cx - s, cy + s - h), (cx - s, cy - s + h)]
        self.poly(out, fill=None, w=w)
        self.line([(cx - s, cy - s + h), (cx, cy - s + 2 * h), (cx + s, cy - s + h)], w=w)
        self.line([(cx, cy - s + 2 * h), (cx, cy + s)], w=w)

    def tag(self, cx, cy, s, color):
        pts = [(cx - s, cy - s * 0.56), (cx + s * 0.42, cy - s * 0.56), (cx + s, cy), (cx + s * 0.42, cy + s * 0.56), (cx - s, cy + s * 0.56)]
        self.poly(pts, fill=(light(color, 0.15), dark(color, 0.1)))
        self.circle(cx + s * 0.36, cy, s * 0.12, fill=WHITE, w=int(W * 0.8))

    def flat(self, ox=0, oy=0, k=1.0, accent=ACC["sac"]):
        P = lambda x, y: (ox + x * k, oy + y * k)
        pts = [P(176, 56), P(336, 56), P(336, 176), P(456, 176), P(456, 336), P(336, 336), P(336, 456),
               P(176, 456), P(176, 336), P(56, 336), P(56, 176), P(176, 176)]
        self.poly(pts, fill=METAL, w=int(W * max(k, 0.85)))
        dw = int(24 * max(k, 0.8))
        for a, b in [((176, 176), (336, 176)), ((176, 336), (336, 336)), ((176, 176), (176, 336)), ((336, 176), (336, 336))]:
            self.dash(P(*a), P(*b), accent, w=dw, seg=int(34 * max(k, 0.8)))

# ================================================================== SAC METAL
def i_acinim(a):
    c = Cv(); c.flat(accent=a); return c.im
def i_toplu_acinim(a):
    c = Cv(); c.flat(110, -10, 0.70, a); c.flat(-10, 110, 0.70, a); c.badge("stack", a); return c.im
def i_sac_rapor(a):
    c = Cv(); c.doc()
    c.band(146, 110, 338, 170, a)
    c.rows(150, 334, (230, 290, 350, 410))
    for y in (230, 290, 350, 410): c.line([(246, y - 22), (246, y + 22)], w=12, c=(190, 198, 212), cap=False)
    return c.im
def i_kalinlik(a):
    c = Cv()
    # üç levha (önden görünüş, kalınlıkları farklı) + kalınlık ölçü oku
    for (y, t) in ((70, 56), (176, 86), (310, 120)):
        c.rect(40, y, 330, y + t, fill=METAL, r=10)
    c.line([(420, 310), (420, 430)], w=26, c=a)
    c.line([(380, 346), (420, 306), (460, 346)], w=26, c=a); c.line([(380, 394), (420, 434), (460, 394)], w=26, c=a)
    c.line([(362, 300), (478, 300)], w=16, c=a); c.line([(362, 440), (478, 440)], w=16, c=a)
    return c.im
def i_sac_ozellik(a):
    c = Cv(); c.tag(236, 236, 196, a); c.badge("pen", a); return c.im
def i_dosya_adi(a):
    c = Cv()
    c.rect(40, 150, 472, 330, fill=PAPER, r=30)
    c.text("Ab", 170, 240, 120, c=OUTL)
    c.line([(306, 186), (306, 294)], w=20, c=a)
    c.line([(286, 186), (326, 186)], w=14, c=a); c.line([(286, 294), (326, 294)], w=14, c=a)
    c.badge("pen", a, cx=392, cy=392, r=90)
    return c.im

# ================================================================== DIŞA AKTAR
def i_pdf(a):
    c = Cv(); c.doc(); c.rows(150, 334, (130, 180)); c.band(66, 250, 418, 390, RED, "PDF", 104); return c.im
def i_dwg(a):
    c = Cv(); c.doc(); c.rows(150, 334, (130, 180)); c.band(66, 250, 418, 390, BLUE, "DWG", 96); return c.im
def i_step(a):
    c = Cv(); c.cube(256, 236, 190, a); c.band(116, 400, 396, 488, dark(a, 0.15), "STEP", 70); return c.im
def i_toplu_cizim(a):
    c = Cv(); c.doc(176, 20, 440, 360, 70); c.doc(70, 110, 334, 470, 70); c.rows(116, 288, (210, 260, 310)); c.badge("stack", a); return c.im
def i_toplu_step(a):
    c = Cv(); c.cube(330, 168, 120, a, w=22); c.cube(178, 316, 120, light(a, 0.1), w=22); c.badge("stack", a); return c.im
def i_topla(a):
    c = Cv()
    box = ((214, 170, 110), (176, 128, 74))
    c.poly([(60, 230), (452, 230), (452, 466), (60, 466)], fill=box)
    c.poly([(60, 230), (120, 150), (392, 150), (452, 230)], fill=((232, 196, 140), (206, 160, 100)))
    c.rect(196, 230, 316, 300, fill=(150, 104, 58), r=6, w=0)
    c.badge("down", a, cx=256, cy=120, r=92)
    return c.im

# ================================================================== ÖZELLİKLER
def i_ozellik(a):
    c = Cv(); c.doc()
    for y in (150, 240, 330, 420):
        c.circle(160, y - 2, 18, fill=a, w=0); c.line([(204, y), (334, y)], w=22, c=(150, 162, 180))
    return c.im
def i_toplu_ozellik(a):
    c = Cv(); c.tag(300, 170, 150, light(a, 0.15)); c.tag(220, 300, 150, a); c.badge("stack", a); return c.im
def i_std_ozellik(a):
    c = Cv(); c.doc()
    c.rows(150, 334, (140, 210, 280))
    c.badge("check", a)
    return c.im

def i_stok_olcusu(a):
    c = Cv(); c.cube(236, 296, 166, a)
    c.line([(70, 64), (402, 64)], w=22, c=a)
    c.line([(70, 34), (70, 94)], w=16, c=a); c.line([(402, 34), (402, 94)], w=16, c=a)
    c.badge("pen", a)
    return c.im
def i_eksik_ozellik(a):
    c = Cv(); c.doc()
    for y in (150, 240, 330):
        c.circle(160, y - 2, 18, fill=a, w=0); c.line([(204, y), (334, y)], w=22, c=(150, 162, 180))
    c.badge("x", RED)
    return c.im

# ================================================================== MONTAJ
def i_bom(a):
    c = Cv()
    c.rect(48, 72, 464, 440, fill=PAPER, r=26)
    c.rect(48, 72, 464, 170, fill=(light(a, 0.1), dark(a, 0.12)), r=26, w=0)
    c.d.rectangle([48, 140, 464, 170], fill=rgba(dark(a, 0.12)))
    c.rect(48, 72, 464, 440, fill=None, r=26)
    for y in (250, 340): c.line([(62, y), (450, y)], w=14, c=(190, 198, 212), cap=False)
    c.line([(170, 170), (170, 426)], w=14, c=(190, 198, 212), cap=False)
    for y in (210, 296, 384): c.circle(110, y, 22, fill=light(a, 0.35), w=0)
    return c.im
def i_renklendir(a):
    c = Cv()
    c.cube(170, 300, 120, (230, 80, 70), w=22); c.cube(340, 300, 120, (40, 150, 230), w=22); c.cube(255, 150, 120, (250, 190, 40), w=22)
    return c.im
def i_renk_sil(a):
    c = Cv()
    c.poly([(70, 330), (260, 140), (420, 300), (230, 490)], fill=((248, 160, 170), (226, 110, 125)))
    c.poly([(70, 330), (160, 240), (320, 400), (230, 490)], fill=((230, 236, 244), (190, 200, 214)))
    c.line([(300, 470), (470, 470)], w=22, c=(150, 162, 180))
    return c.im
def i_goster(a):
    c = Cv()
    c.d.chord([30, 120, 482, 500], 200, 340, fill=WHITE); c.d.chord([30, 12, 482, 392], 20, 160, fill=WHITE)
    c.d.arc([30, 120, 482, 500], 200, 340, fill=OUTL, width=W); c.d.arc([30, 12, 482, 392], 20, 160, fill=OUTL, width=W)
    c.circle(256, 256, 96, fill=(light(a, 0.1), dark(a, 0.2)), w=W)
    c.circle(256, 256, 40, fill=(30, 36, 50), w=0); c.circle(228, 228, 18, fill=WHITE, w=0)
    return c.im
def i_kutle(a):
    c = Cv()
    c.circle(256, 110, 56, fill=None, w=28)
    c.poly([(90, 460), (422, 460), (370, 176), (142, 176)], fill=((96, 108, 128), (52, 62, 80)))
    c.text("kg", 256, 330, 124, c=WHITE)
    return c.im
def i_resim_ac(a):
    c = Cv()
    c.rect(40, 60, 420, 420, fill=PAPER, r=16)
    c.rect(76, 96, 384, 384, fill=None, r=4, w=12, outline=rgba((150, 162, 180)))
    c.d.rectangle([236, 320, 384, 384], outline=rgba((150, 162, 180)), width=12)
    c.line([(110, 260), (200, 160), (290, 260)], w=16, c=a); c.line([(110, 260), (290, 260)], w=16, c=a)
    c.badge("right", a)
    return c.im
def i_renk_katalog(a):
    c = Cv()
    cols = [(232, 76, 61), (243, 156, 18), (39, 174, 96), (41, 128, 185)]
    for k, ang in enumerate((-48, -16, 16, 48)):
        r = math.radians(ang); cx, cy, w, h = 256, 452, 104, 380
        pts = [(-w / 2, 0), (w / 2, 0), (w / 2, -h), (-w / 2, -h)]
        P = [(cx + x * math.cos(r) - y * math.sin(r), cy + x * math.sin(r) + y * math.cos(r)) for x, y in pts]
        c.poly(P, fill=(light(cols[k], 0.1), dark(cols[k], 0.1)), w=22)
    c.circle(256, 420, 22, fill=WHITE, w=14)
    return c.im
def i_maliyet(a):
    c = Cv()
    for y in (380, 320, 260):
        c.d.ellipse([60, y - 40, 300, y + 60], fill=rgba(GOLD[1]), outline=OUTL, width=22)
        c.d.ellipse([60, y - 60, 300, y + 40], fill=rgba(GOLD[0]), outline=OUTL, width=22)
    c.circle(340, 196, 140, fill=GOLD, w=W)
    c.circle(340, 196, 104, fill=None, w=12, outline=rgba(dark(GOLD[1], 0.25)))
    c.text("₺", 340, 200, 168, c=dark(GOLD[1], 0.45))
    return c.im

def i_nerede(a):
    c = Cv()
    c.rect(36, 40, 196, 150, fill=(light(a, 0.1), dark(a, 0.15)), r=18)
    c.line([(116, 150), (116, 404)], w=22); c.line([(116, 274), (214, 274)], w=22); c.line([(116, 404), (214, 404)], w=22)
    c.rect(214, 234, 330, 314, fill=PAPER, r=12); c.rect(214, 364, 330, 444, fill=PAPER, r=12)
    c.circle(364, 150, 92, fill=(light(BLUE, 0.78), light(BLUE, 0.55)), w=W)
    c.line([(430, 216), (486, 278)], w=44, c=OUTL)
    return c.im

# ================================================================== KESİM
def i_profil_kesim(a):
    c = Cv()
    seg = (light(a, 0.1), dark(a, 0.12))
    c.rect(28, 160, 484, 352, fill=METAL, r=10, w=0)
    c.rect(28, 160, 196, 352, fill=seg, r=10, w=0)
    c.rect(218, 160, 338, 352, fill=seg, r=0, w=0)
    c.rect(360, 160, 430, 352, fill=seg, r=0, w=0)
    c.rect(28, 160, 484, 352, fill=None, r=10)
    c.dash((207, 60), (207, 452), RED, w=24, seg=30)
    c.dash((349, 60), (349, 452), RED, w=24, seg=30)
    return c.im
def i_sac_yerlesim(a):
    c = Cv()
    part = (light(a, 0.1), dark(a, 0.12)); part2 = (light(BLUE, 0.1), dark(BLUE, 0.15))
    c.rect(32, 72, 480, 440, fill=METAL, r=14)
    c.rect(72, 112, 268, 250, fill=part, r=8, w=14)
    c.rect(72, 282, 196, 400, fill=part, r=8, w=14)
    c.rect(222, 282, 268, 400, fill=part, r=6, w=14)
    c.rect(300, 112, 440, 400, fill=part2, r=8, w=14)
    return c.im

# ================================================================== TEKNİK RESİM
def _qr(c, x0, y0, s, col=(30, 36, 50)):
    u = s / 21.0
    def blk(i, j, n=1): c.d.rectangle([x0 + i * u, y0 + j * u, x0 + (i + n) * u - 1, y0 + (j + n) * u - 1], fill=rgba(col))
    for (i, j) in [(0, 0), (14, 0), (0, 14)]:
        c.d.rectangle([x0 + i * u, y0 + j * u, x0 + (i + 7) * u, y0 + (j + 7) * u], fill=rgba(col))
        c.d.rectangle([x0 + (i + 1) * u, y0 + (j + 1) * u, x0 + (i + 6) * u, y0 + (j + 6) * u], fill=WHITE)
        c.d.rectangle([x0 + (i + 2) * u, y0 + (j + 2) * u, x0 + (i + 5) * u, y0 + (j + 5) * u], fill=rgba(col))
    pat = [(9, 1), (11, 3), (9, 5), (10, 9), (8, 11), (12, 12), (15, 9), (18, 10), (9, 15), (11, 17), (14, 14), (16, 16), (19, 15), (15, 19), (18, 18), (12, 8), (3, 9), (5, 11), (1, 10)]
    for (i, j) in pat: blk(i, j, 2)
def i_qr(a):
    c = Cv(); c.rect(48, 48, 464, 464, fill=WHITE, r=30); _qr(c, 96, 96, 320); return c.im
def i_toplu_qr(a):
    c = Cv(); c.rect(150, 30, 482, 362, fill=PAPER, r=26); c.rect(30, 150, 362, 482, fill=WHITE, r=26); _qr(c, 70, 190, 252); c.badge("stack", a, cx=400, cy=110, r=84); return c.im

# ================================================================== ARAÇLAR
def i_kaydet(a):
    c = Cv()
    c.poly([(60, 60), (380, 60), (452, 132), (452, 452), (60, 452)], fill=((70, 110, 190), (40, 72, 140)))
    c.rect(140, 60, 352, 190, fill=(225, 232, 242), r=8, w=0); c.rect(286, 84, 330, 168, fill=(70, 110, 190), r=6, w=0)
    c.rect(124, 280, 388, 452, fill=WHITE, r=10, w=0)
    c.rows(160, 352, (334, 394), c=(170, 180, 196), w=18)
    c.poly([(60, 60), (380, 60), (452, 132), (452, 452), (60, 452)], fill=None)
    return c.im
def i_klasor(a):
    c = Cv()
    c.poly([(40, 100), (200, 100), (244, 150), (472, 150), (472, 430), (40, 430)], fill=((240, 180, 60), (214, 140, 24)))
    c.poly([(40, 200), (472, 200), (472, 430), (40, 430)], fill=AMBER)
    return c.im
def i_ayarlar(a):
    c = Cv(); teeth = 8; pts = []
    for i in range(teeth * 2):
        ang = math.pi * 2 * i / (teeth * 2); rr = 222 if i % 2 == 0 else 172
        for da in (-0.15, 0.15): pts.append((256 + rr * math.cos(ang + da), 256 + rr * math.sin(ang + da)))
    c.poly(pts, fill=((150, 162, 182), (92, 106, 130)))
    c.circle(256, 256, 70, fill=WHITE, w=W)
    return c.im
def i_hakkinda(a):
    c = Cv(); c.circle(256, 256, 210, fill=(light(BLUE, 0.1), dark(BLUE, 0.2)), w=0)
    c.circle(256, 150, 34, fill=WHITE, w=0); c.line([(256, 240), (256, 380)], w=60, c=(255, 255, 255))
    return c.im
def i_main(a):
    c = Cv(); c.rect(24, 24, 488, 488, fill=((60, 120, 220), (24, 72, 160)), r=96, w=0)
    c.text("K", 256, 262, 330, c=WHITE)
    return c.im

GROUPS = {
    "sac": [i_acinim, i_toplu_acinim, i_sac_rapor, i_kalinlik, i_sac_ozellik, i_dosya_adi],
    "exp": [i_pdf, i_dwg, i_step, i_toplu_cizim, i_toplu_step, i_topla],
    "prp": [i_ozellik, i_toplu_ozellik, i_std_ozellik, i_stok_olcusu, i_eksik_ozellik],
    "asm": [i_bom, i_renklendir, i_renk_sil, i_goster, i_kutle, i_resim_ac, i_renk_katalog, i_maliyet, i_nerede],
    "cut": [i_profil_kesim, i_sac_yerlesim],
    "drw": [i_qr, i_toplu_qr],
    "tol": [i_kaydet, i_klasor, i_ayarlar, i_hakkinda],
}

def scaled(im, s):
    pad = max(1, s // 20)
    inner = im.resize((s - 2 * pad, s - 2 * pad), Image.LANCZOS)
    out = Image.new("RGBA", (s, s), (0, 0, 0, 0)); out.paste(inner, (pad, pad), inner)
    return out

if __name__ == "__main__":
    cache = {}
    for key, funcs in GROUPS.items():
        if ONLY and key not in ONLY: continue
        big = [cache.setdefault(f.__name__, f(ACC[key])) for f in funcs]
        for s in SIZES:
            strip = Image.new("RGBA", (s * len(big), s), (0, 0, 0, 0))
            for i, im in enumerate(big): strip.paste(scaled(im, s), (i * s, 0))
            strip.save(os.path.join(OUT, "%s_%d.png" % (key, s)))
    m = i_main(None)
    for s in ([] if ONLY else SIZES): scaled(m, s).save(os.path.join(OUT, "main_%d.png" % s))
    print("ok")
