"""Paints what the drug does onto the guests' own faces.

    python Tools/CharacterArt/make_infected_heads.py

Reads the Rocketbox head textures (Microsoft Rocketbox, MIT) and writes Assets/Art/Characters/
<guest>_infected_head.png: the same face drained of colour, sunk round the eyes, veins up from
the neck, blood dried round the mouth, the iris gone pale. Every Rocketbox head is unwrapped
the same way, so the landmarks below (in 800ths of the sheet) hold for both. Needs numpy,
scipy, Pillow.
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
AVATARS = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Rocketbox', 'Avatars')
OUT = os.path.join(ROOT, 'Assets', 'Art', 'Characters')
N = 1024
U = N / 800.0
EYES, MOUTH, IRIS = ((343, 226), (456, 226)), (400, 325), (210, 745)


def blob(cx, cy, rx, ry, soft=1.0):
    y, x = np.mgrid[0:N, 0:N] / U
    d = np.sqrt(((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)
    return np.clip((1.25 - d) / soft, 0, 1) ** 1.3


def noise(rng, scale):
    n = gaussian_filter(rng.standard_normal((N, N)), scale * U)
    n -= n.min()
    return n / n.max()


def veins(rng, starts):
    """Branching lines that wander the way they are sent and thin out as they go."""
    im = Image.new('L', (N, N), 0)
    d = ImageDraw.Draw(im)

    def grow(x, y, a, w, steps):
        for _ in range(steps):
            a += rng.normal(0, 0.32)
            nx, ny = x + np.cos(a) * 5, y + np.sin(a) * 5
            d.line([x * U, y * U, nx * U, ny * U], fill=int(min(255, 90 + w * 70)), width=max(1, round(w * U)))
            x, y, w = nx, ny, w * 0.965
            if w > 0.8 and rng.random() < 0.13:
                grow(x, y, a + rng.choice((-1, 1)) * rng.uniform(0.5, 1.0), w * 0.7, steps // 2)
    for x, y, a, w, n in starts:
        grow(x, y, a, w, n)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(0.7)), float) / 255


def paint(avatar, sheet, name, seed, bloody):
    rng = np.random.default_rng(seed)
    src = Image.open(os.path.join(AVATARS, avatar, 'Textures', sheet)).convert('RGB').resize((N, N), Image.LANCZOS)
    c = np.asarray(src, float) / 255
    luma = c @ np.array([0.3, 0.59, 0.11])
    # Skin, as against hair and cloth: warm and not dark. Only that loses its colour.
    warm = np.clip((c[..., 0] - c[..., 2] - 0.12) * 6, 0, 1) * np.clip((luma - 0.28) * 5, 0, 1)
    warm = gaussian_filter(warm, 2) * (np.mgrid[0:N, 0:N][0] / U < 640)
    grey = luma[..., None] * np.array([0.86, 0.9, 0.84])
    mottle = 0.72 + 0.34 * noise(rng, 14)[..., None]
    out = c * (1 - warm[..., None]) + (c * 0.24 + grey * 0.76) * mottle * warm[..., None]

    def mix(colour, amount):
        nonlocal out
        a = np.clip(amount, 0, 1)[..., None]
        out = out * (1 - a) + np.array(colour) * a

    def stain(colour, amount):
        nonlocal out
        a = np.clip(amount, 0, 1)[..., None]
        out = out * (1 - a + np.array(colour) * a)

    for ex, ey in EYES:
        stain((0.34, 0.2, 0.26), blob(ex, ey + 5, 34, 25, 0.85) * 0.95)
        stain((0.45, 0.3, 0.36), blob(ex, ey + 26, 26, 18, 1.0) * 0.6)
    stain((0.55, 0.5, 0.55), (blob(318, 300, 30, 46, 1.1) + blob(482, 300, 30, 46, 1.1)) * 0.6)

    starts = [(ex + rng.uniform(-20, 20), ey + rng.uniform(-8, 22), rng.uniform(0, 6.28), 1.1, 16) for ex, ey in EYES for _ in range(6)]
    starts += [(rng.uniform(270, 350), rng.uniform(430, 480), rng.uniform(-1.9, -1.1), 2.3, 34) for _ in range(5)]
    starts += [(rng.uniform(450, 530), rng.uniform(430, 480), rng.uniform(-2.0, -1.2), 2.3, 34) for _ in range(5)]
    stain((0.4, 0.34, 0.55), veins(rng, starts) * warm * 0.95)

    # Blood: round the mouth, run down the chin, gone brown at the edges.
    n = noise(rng, 5)
    mouth = np.clip(blob(MOUTH[0], MOUTH[1] + 8, 44 * bloody, 28 * bloody, 0.8) * 1.5 - n * 0.9, 0, 1)
    im = Image.new('L', (N, N), 0)
    d = ImageDraw.Draw(im)
    for _ in range(int(9 * bloody)):
        x, y, w = MOUTH[0] + rng.normal(0, 17), MOUTH[1] + 6, rng.uniform(1.6, 4.2)
        for _ in range(int(rng.uniform(6, 26))):
            nx, ny = x + rng.normal(0, 0.7), y + 4
            d.line([x * U, y * U, nx * U, ny * U], fill=230, width=max(1, round(w * U)))
            x, y, w = nx, ny, w * 0.975
    runs = np.asarray(im.filter(ImageFilter.GaussianBlur(1.1)), float) / 255
    blood = np.clip(np.maximum(mouth, runs), 0, 1)
    mix((0.17, 0.016, 0.014), blood * 0.93)
    mix((0.05, 0.008, 0.008), blob(MOUTH[0], MOUTH[1], 36, 5, 0.7) * 0.9)

    # The eye: white gone red from the rim in, iris under milk, the pupil nearly shut.
    y, x = np.mgrid[0:N, 0:N] / U
    r = np.hypot(x - IRIS[0], y - IRIS[1])
    ang = np.arctan2(y - IRIS[1], x - IRIS[0])
    inside = np.clip((46 - r) / 4, 0, 1)
    threads = np.clip(np.sin(ang * 23 + np.sin(r * 0.3) * 2) * 2 - 0.7, 0, 1) * np.clip((r - 15) / 18, 0, 1)
    stain((0.8, 0.2, 0.17), inside * (0.35 * np.clip((r - 14) / 22, 0, 1) + 0.6 * threads))
    mix((0.62, 0.66, 0.62), np.clip((14.5 - r) / 2, 0, 1) * 0.8)
    mix((0.03, 0.03, 0.03), np.clip((2.6 - r) / 1.0, 0, 1))

    path = os.path.join(OUT, name + '_infected_head.png')
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(path, optimize=True)
    print(path, os.path.getsize(path) // 1024, 'KB')


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    paint('Female_Adult_14', 'f017_head_color.tga', 'lin', 8, 0.75)
    paint('Male_Adult_13', 'm010_head_color.tga', 'guest_b', 21, 1.25)
