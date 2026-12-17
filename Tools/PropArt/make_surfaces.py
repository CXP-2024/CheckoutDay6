"""
Tiling wear for the plain metals and paints, the cloth of the lampshades lit from inside,
and the face of 07's staff card.   python Tools/PropArt/make_surfaces.py
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Props", "surfaces"))
FONTS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "ThirdParty", "Fonts"))
N = 512
rng = np.random.default_rng(84)


def cloud(beta, stretch=(1, 1), n=N):
    """Noise that tiles, with power falling as 1 / f^beta. 0..1, median 0.5."""
    fy, fx = np.meshgrid(np.fft.fftfreq(n) * n * stretch[1], np.fft.fftfreq(n) * n * stretch[0], indexing="ij")
    f = np.hypot(fx, fy)
    f[0, 0] = 1
    spec = np.fft.fft2(rng.standard_normal((n, n))) / f ** (beta / 2)
    spec[0, 0] = 0
    v = np.real(np.fft.ifft2(spec))
    r = v.ravel().argsort().argsort().reshape(n, n) / (n * n - 1)
    return r


def step(v, lo, hi):
    t = np.clip((v - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def scratches(count, length, bright):
    big = Image.new("L", (N * 3, N * 3))
    d = ImageDraw.Draw(big)
    for _ in range(count):
        x, y = rng.uniform(0, N, 2)
        a, l = rng.normal(0.35, 0.7), rng.uniform(0.2, 1) * length
        v = int(rng.uniform(0.3, 1) * bright)
        for ox in (0, N, 2 * N):
            for oy in (0, N, 2 * N):
                d.line((x + ox, y + oy, x + ox + np.cos(a) * l, y + oy + np.sin(a) * l), fill=v)
    return np.asarray(big.crop((N, N, 2 * N, 2 * N)), np.float32) / 255


def normal(h, k):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k
    dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * k
    n = np.dstack([-dx, -dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def put(name, a):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name))


def grey(v):
    return np.dstack([v, v, v])


def metal():
    smear, spots, fine = cloud(3.2), cloud(2.6), cloud(1.2)
    tarnish = 0.45 * step(spots, 0.66, 0.98)
    s = scratches(260, 90, 200)
    base = 0.84 + 0.12 * smear - 0.34 * tarnish + 0.22 * s
    warm = np.dstack([np.ones((N, N)), 1 - 0.10 * tarnish, 1 - 0.22 * tarnish])
    put("worn_metal_base.png", grey(base) * warm)
    smooth = 0.78 - 0.30 * step(smear, 0.4, 0.9) - 0.42 * tarnish + 0.12 * (fine - 0.5) + 0.15 * s
    z = np.zeros((N, N))
    put("worn_metal_mask.png", np.dstack([0.95 - 0.55 * tarnish, 1 - 0.2 * tarnish, z, smooth]))
    put("worn_metal_normal.png", normal(0.6 * spots + 0.5 * fine - 0.8 * s, 0.8))


def paint():
    smear, spots, fine = cloud(3.4), cloud(2.3), cloud(1.4)
    chips = step(spots, 0.984, 0.990)
    halo = step(spots, 0.93, 0.985) * (1 - chips)
    film = step(smear, 0.5, 0.95)
    s = scratches(90, 60, 160)
    col = grey(0.98 - 0.05 * fine) * (1 - film[..., None] * np.array([0.10, 0.15, 0.26])) * (1 - halo[..., None] * np.array([0.15, 0.28, 0.42]))
    col = col * (1 - chips[..., None]) + chips[..., None] * np.array([0.20, 0.13, 0.09])
    put("worn_paint_base.png", col - 0.10 * s[..., None])
    put("worn_paint_mask.png", np.dstack([0.15 * chips, 1 - 0.3 * chips, np.zeros((N, N)), 0.88 - 0.32 * film - 0.6 * chips - 0.15 * s + 0.08 * (fine - 0.5)]))
    put("worn_paint_normal.png", normal(0.5 * cloud(2.0) - 2.2 * chips - 0.3 * s, 0.7))


def lampshade():
    """u runs round the shade, v from its bottom wire to its top one."""
    v = np.linspace(1, 0, N)[:, None] * np.ones((1, N))
    yy, xx = np.mgrid[0:N, 0:N]
    weave = 0.5 + 0.25 * np.sin(xx * np.pi * 2 / 4) * 0.5 + 0.25 * np.sin(yy * np.pi * 2 / 4) * 0.5 + 0.16 * (cloud(0.8, (1, 6)) - 0.5) + 0.16 * (cloud(0.8, (6, 1)) - 0.5)
    age = 0.7 * step(cloud(3.6), 0.4, 1.0)
    band = np.maximum(step(v, 0.955, 0.965), 1 - step(v, 0.040, 0.050))
    base = np.dstack([0.80 - 0.10 * age, 0.72 - 0.15 * age, 0.56 - 0.20 * age]) * (0.86 + 0.22 * weave)[..., None]
    base = base * (1 - 0.45 * band[..., None])
    put("shade_base.png", base)
    # The bulb hangs a little under the middle; cloth is brightest beside it and browner away from it.
    hot = np.exp(-((v - 0.40) / 0.34) ** 2)
    lit = 0.46 + 0.54 * hot
    glow = np.dstack([lit, lit ** 1.22, lit ** 1.7]) * (0.80 + 0.30 * weave - 0.22 * age)[..., None] * (1 - 0.82 * band[..., None])
    put("shade_glow.png", glow)


def font(size, name="SourceHanSerifCN-Regular.otf"):
    return ImageFont.truetype(os.path.join(FONTS, name), size)


def card():
    W, H = 1032, 660
    k = Image.new("RGB", (W, H), (206, 196, 168))
    d = ImageDraw.Draw(k)
    d.rectangle((0, 0, W, 148), fill=(112, 24, 20))
    d.text((W / 2, 74), "静养楼　员工证", font=font(74), fill=(226, 212, 178), anchor="mm")
    # The photograph: head and shoulders, long since scratched out.
    ph = Image.new("L", (250, 320), 150)
    p = ImageDraw.Draw(ph)
    p.ellipse((-30, 226, 280, 520), fill=52)
    p.polygon([(98, 226), (152, 226), (142, 272), (125, 292), (108, 272)], fill=196)
    p.rectangle((104, 196, 146, 244), fill=138)
    p.ellipse((72, 66, 178, 222), fill=164)
    p.pieslice((64, 46, 186, 190), 178, 362, fill=34)
    ph = ph.filter(ImageFilter.GaussianBlur(4.5))
    p = ImageDraw.Draw(ph)
    for _ in range(64):
        a = rng.normal(0.6, 0.5)
        x, y, l = rng.normal(125, 26), rng.normal(140, 34), rng.uniform(30, 92)
        p.line((x - np.cos(a) * l, y - np.sin(a) * l, x + np.cos(a) * l, y + np.sin(a) * l), fill=int(rng.uniform(205, 250)), width=int(rng.integers(1, 5)))
    sepia = Image.merge("RGB", [ph.point(lambda v: int(v * 0.96)), ph.point(lambda v: int(v * 0.87)), ph.point(lambda v: int(v * 0.72))])
    k.paste((226, 218, 196), (46, 186, 46 + 274, 186 + 344))
    k.paste(sepia, (58, 198))
    for i, (a, b) in enumerate((("姓名", ""), ("工号", "07"), ("部门", "客房　夜班"))):
        y = 238 + i * 106
        d.text((372, y), a, font=font(44), fill=(84, 66, 52), anchor="lm")
        d.line((500, y + 34, 960, y + 34), fill=(120, 98, 78), width=3)
        d.text((516, y - 4), b, font=font(88 if i == 1 else 52), fill=(112, 24, 20) if i == 1 else (46, 38, 34), anchor="lm")
    # The name has been rubbed away with something hard.
    for _ in range(70):
        x, y = rng.uniform(510, 900), 238 + rng.normal(-6, 12)
        q = rng.uniform(0.84, 1.1)
        d.line((x, y, x + rng.uniform(30, 120), y + rng.normal(0, 7)), fill=tuple(int(c * q) for c in (214, 204, 178)), width=int(rng.integers(2, 6)))
    d.text((W / 2, 604), "此证遗失不补", font=font(32), fill=(120, 98, 78), anchor="mm")
    a = np.asarray(k, np.float32) / 255
    dirt = np.asarray(Image.fromarray((cloud(2.6) * 255).astype(np.uint8)).resize((W, H)), np.float32) / 255
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy))
    worn = step(dirt, 0.55, 0.95) * 0.30 + (1 - step(edge, 0, 60)) * 0.35
    a = a * (1 - worn[..., None] * np.array([0.5, 0.65, 0.8]))
    put("staff_card.png", a)


def linen():
    """Poly Haven's rough_linen is dyed blue; this is its weave alone, for any colour of cloth."""
    src = os.path.join(FONTS, "..", "PolyHavenTextures", "rough_linen", "rough_linen_diff_1k.jpg")
    a = np.asarray(Image.open(src).convert("L")).astype(float) / 255
    a = np.clip(0.82 + (a - a.mean()) * 1.3, 0, 1)
    Image.fromarray((a * 255).astype(np.uint8)).convert("RGB").save(os.path.join(OUT, "linen_base.jpg"), quality=92)


for f in (metal, paint, lampshade, card, linen):
    f()
