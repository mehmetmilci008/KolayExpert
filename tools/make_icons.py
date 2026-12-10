import sys, os
from PIL import Image, ImageDraw, ImageFont
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
groups = {
 "sac": ((214, 96, 34),  ["DXF","TDX","RAP","KAL","ÖZL","ADI"]),
 "exp": ((33, 118, 199), ["PDF","DWG","STP","TÇZ","TST","TOP"]),
 "prp": ((46, 150, 82),  ["EDT","TOP","STD"]),
 "asm": ((128, 72, 180), ["BOM","RNK","SİL","GÖS","KTL","ÇİZ","RAL"]),
 "drw": ((20, 140, 150), ["QR","TQR"]),
 "tol": ((90, 98, 110),  ["KYD","KLS","AYR","?"]),
}
sizes = [20, 32, 40, 64, 96, 128]
def icon(s, color, label):
    sc = 4; S = s*sc
    im = Image.new("RGBA", (S, S), (0,0,0,0)); d = ImageDraw.Draw(im)
    m = int(S*0.06); d.rounded_rectangle([m, m, S-m-1, S-m-1], radius=int(S*0.2), fill=color+(255,))
    d.rounded_rectangle([m, m, S-m-1, int(S*0.42)], radius=int(S*0.2), fill=tuple(min(255,c+35) for c in color)+(255,))
    d.rectangle([m, int(S*0.3), S-m-1, int(S*0.42)], fill=tuple(min(255,c+35) for c in color)+(255,))
    fs = int(S*(0.42 if len(label)<=2 else 0.32))
    f = ImageFont.truetype(FONT, fs)
    bb = d.textbbox((0,0), label, font=f); w, h = bb[2]-bb[0], bb[3]-bb[1]
    d.text(((S-w)/2-bb[0], (S-h)/2-bb[1]), label, font=f, fill=(255,255,255,255))
    return im.resize((s, s), Image.LANCZOS)
for key,(color,labels) in groups.items():
    for s in sizes:
        strip = Image.new("RGBA", (s*len(labels), s), (0,0,0,0))
        for i,l in enumerate(labels): strip.paste(icon(s,color,l), (i*s,0))
        strip.save(os.path.join(out, f"{key}_{s}.png"))
for s in sizes: icon(s, (200, 40, 40), "KE").save(os.path.join(out, f"main_{s}.png"))
