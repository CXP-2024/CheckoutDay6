"""Generates the few masks the interface needs besides its painted art.

    python Tools/UiArt/make_ui_art.py

The painted pieces (title lettering, torn paper, the checkout stamp, the brush stroke, the
key and the bandage) are in Assets/Art/UI/CodexPack and are used as they are. This script
only makes what has to be a mask or a tile: film grain, a black fog, and the small red
seal cut out of the title lettering so it can be struck on other pages. Everything is seeded, so the files come out the same every time.
"""
import os
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "UI")
PACK = os.path.join(OUT, "CodexPack")


def noise(n, beta, seed):
    """Tileable 1/f^beta noise, n x n, 0..1."""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(n)
    fx, fy = np.meshgrid(f, f)
    rad = np.sqrt(fx * fx + fy * fy)
    rad[0, 0] = 1.0
    spec = (r.normal(size=(n, n)) + 1j * r.normal(size=(n, n))) / rad ** beta
    spec[0, 0] = 0
    img = np.real(np.fft.ifft2(spec))
    return (img - img.min()) / (img.max() - img.min())


def ranked(a):
    """Same picture with a flat histogram: a threshold t then removes the share t of it."""
    flat = a.ravel()
    order = np.argsort(flat)
    out = np.empty_like(flat)
    out[order] = np.linspace(0.0, 1.0, flat.size)
    return out.reshape(a.shape)


def fit(a, w, h):
    """A w x h window of a square tileable field (tiled if it is too small)."""
    n = a.shape[0]
    reps = (h // n + 1, w // n + 1)
    return np.tile(a, reps)[:h, :w]


def smooth(lo, hi, x):
    t = np.clip((x - lo) / (hi - lo), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def blur(a, radius):
    im = Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255), "L").filter(ImageFilter.GaussianBlur(radius))
    return np.asarray(im, dtype=np.float32) / 255.0


def save_l(a, name):
    Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255), "L").save(os.path.join(OUT, name))


def save_rgba(rgb, alpha, name, size=None):
    h, w = alpha.shape
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[..., :3] = np.uint8(np.clip(rgb, 0, 1) * 255)
    out[..., 3] = np.uint8(np.clip(alpha, 0, 1) * 255)
    im = Image.fromarray(out, "RGBA")
    if size:
        im = im.resize(size, Image.LANCZOS)
    im.save(os.path.join(OUT, name))


# ---------------------------------------------------------------- grain and fog

def grain():
    # Film grain: nearly white noise, a touch clumped.
    g = ranked(noise(256, 0.35, 11))
    save_l(g, "grain.png")


def fog():
    N = 512
    yy, xx = np.mgrid[0:N, 0:N]
    u, v = xx / N - 0.5, yy / N - 0.5
    n = noise(N, 2.4, 71)
    r = np.sqrt(u * u + v * v) * 2.0
    alpha = smooth(0.38, 1.28, r + 0.22 * (n - 0.5)) ** 1.25
    rgb = np.zeros((N, N, 3), dtype=np.float32)
    save_rgba(rgb, alpha, "fog.png")



# ---------------------------------------------------------------- cut from the painted art

def seal():
    """The small carved seal beside the title lettering, on its own."""
    im = Image.open(os.path.join(PACK, "title_logo_day6.png")).convert("RGBA")
    a = np.asarray(im).astype(np.int32)
    red = (a[..., 0] > 120) & (a[..., 1] < 45) & (a[..., 2] < 45) & (a[..., 3] > 80)
    red[:, :700] = False
    ys, xs = np.where(red)
    box = (xs.min() - 6, ys.min() - 6, xs.max() + 7, ys.max() + 7)
    cut = np.asarray(im.crop(box)).copy()
    # Keep only the red of the seal: the lettering's pale strokes pass close by.
    r, g, b = (cut[..., i].astype(np.int32) for i in range(3))
    keep = (r - np.maximum(g, b)) > 40
    cut[..., 3] = np.where(keep, cut[..., 3], 0)
    Image.fromarray(cut, "RGBA").save(os.path.join(OUT, "seal_small.png"))
    print("seal", box)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    grain()
    fog()
    seal()
    print("ui art written to", OUT)
