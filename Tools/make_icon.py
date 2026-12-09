"""Draw the game icon into Assets/_Game/Shared/Icon.

    python Tools/make_icon.py [output folder]

GG in the title logo's face (Barlow Condensed Black Italic) with the logo's Signal and Arms copies, over a
hazard band. Writes GoGhostIcon_<size>.png for the eight sizes Unity's Standalone player takes. 128 and
up are one drawing scaled down. From 64 down each size is drawn for its own pixel grid: whole-pixel colour
edges and a band that ends on a row; at 16 the band is a plain Signal bar because stripes cannot be drawn.
Player Settings point at the files by path, so rerunning this needs no change in Unity.
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets/_Game/Shared/Icon")
FONT = os.path.join(ROOT, "Assets/_Game/Shared/Fonts/BarlowCondensed/BarlowCondensed-BlackItalic.ttf")
INK, TEXT, SIGNAL, ARMS = (8, 8, 10), (244, 244, 240), (255, 46, 126), (53, 207, 255)

# Measures are in pixels of the finished size: type size, top of the capitals, sideways offset of the
# colour copies, band height, stripe period, tightening between the letters, stripe phase.
MASTER = dict(font=940, cap_top=110, fringe=24, band=132, period=140, track=-52, phase=0.30)
SMALL = {
    64: dict(font=58.5, cap_top=7, fringe=2, band=8, period=9, track=-3.4, phase=0.1),
    48: dict(font=44, cap_top=5, fringe=1.5, band=6, period=7, track=-2.6, phase=0.1),
    32: dict(font=29.6, cap_top=3, fringe=1, band=4, period=5, track=-1.7, phase=0.1),
    16: dict(font=14.8, cap_top=1.4, fringe=1, band=2, period=4, track=-0.8, bar=True),
}


def hazard(S, y0, period, phase):
    """55 degree Signal / Ink bands from row y0 to the bottom edge."""
    yy, xx = np.mgrid[0:S, 0:S]
    a = math.radians(55)
    on = ((xx * math.sin(a) + yy * math.cos(a)) / period + phase) % 1.0 < 0.5
    arr = np.zeros((S, S, 4), np.uint8)
    arr[..., :3] = np.where(on[..., None], SIGNAL, INK)
    arr[..., 3] = (yy >= y0) * 255
    return Image.fromarray(arr, "RGBA")


def shift(im, dx):
    return ImageChops.offset(im, int(round(dx)), 0)


def draw(size, ss, font, cap_top, fringe, band, period, track, phase=0.0, bar=False, nudge=0.0):
    """ss is the supersampling factor; nudge moves the lettering sideways."""
    S = size * ss
    f = ImageFont.truetype(FONT, int(round(font * ss)))
    l, t, r, b = f.getbbox("G", anchor="ls")
    adv = f.getlength("G") + track * ss
    x0 = (S - (adv + r - l)) / 2 - l + nudge * ss
    base = cap_top * ss - t

    def letter(i, colour):
        im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        ImageDraw.Draw(im).text((x0 + adv * i, base), "G", font=f, fill=colour + (255,), anchor="ls")
        return im

    # Each letter carries its own Signal and Arms copies, and the second letter lies over the first,
    # so its Signal edge parts the two.
    im = Image.new("RGBA", (S, S), INK + (255,))
    for i in (0, 1):
        for layer in (shift(letter(i, SIGNAL), -fringe * ss), shift(letter(i, ARMS), fringe * ss), letter(i, TEXT)):
            im = Image.alpha_composite(im, layer)
    if band and bar:
        ImageDraw.Draw(im).rectangle([0, S - band * ss, S, S], fill=SIGNAL + (255,))
    elif band:
        im = Image.alpha_composite(im, hazard(S, S - band * ss, period * ss, phase))
    return im.resize((size, size), Image.LANCZOS)


def centred(size, ss, **o):
    """Draw the lettering alone to measure it, then draw the icon with it centred between the sides."""
    probe = draw(size, ss, **{**o, "band": 0}).load()
    xs = [x for x in range(size) for y in range(size)
          if max(abs(probe[x, y][i] - INK[i]) for i in range(3)) > 40]
    return draw(size, ss, nudge=(size - 1 - (min(xs) + max(xs))) / 2.0, **o)


os.makedirs(OUT, exist_ok=True)
master = centred(1024, 2, **MASTER)
icons = {1024: master}
for s in (512, 256, 128):
    icons[s] = master.resize((s, s), Image.LANCZOS)
for s, o in SMALL.items():
    icons[s] = centred(s, 16, **o)
for s, im in icons.items():
    im.convert("RGB").save(os.path.join(OUT, f"GoGhostIcon_{s}.png"))
print("wrote", sorted(icons), "to", OUT)
