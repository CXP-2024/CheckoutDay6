"""Generates the few masks the interface needs besides its painted art.

    python Tools/UiArt/make_ui_art.py

The painted pieces (title lettering, torn paper, the brush stroke, the
key and the bandage) are in Assets/Art/UI/CodexPack and are used as they are. This script
only makes what has to be a mask: a black fog, and the small red
seal cut out of the title lettering so it can be struck on other pages; and the one line of
lettering that is not set in type: the death page's heading, written in blood.
Everything is seeded, so the files come out the same every time.

Needs numpy, Pillow and scipy, and the fonts under Assets/ThirdParty/Fonts.
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy import ndimage as ndi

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


# ---------------------------------------------------------------- fog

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


# ---------------------------------------------------------------- the death page's heading

DEATH_LINE = "你没能撑过这一夜"
DEATH_FONT = os.path.join(ROOT, "Assets", "ThirdParty", "Fonts", "LongCang-Regular.ttf")
DEATH_EM = 300          # the size it is painted at
DEATH_KEPT = 0.75       # and the share of that it is saved at (4K shows it one to one)


def _written(seed):
    """The line put down one character at a time, each a little off the last.

    Returns the mask and, for every character, the columns it stands in."""
    r = np.random.default_rng(seed)
    em = DEATH_EM
    font = ImageFont.truetype(DEATH_FONT, em)
    cells = []
    for c in DEATH_LINE:
        cell = Image.new("L", (em * 2, em * 2), 0)
        ImageDraw.Draw(cell).text((em // 2, em // 2), c, font=font, fill=255)
        cell = cell.rotate(r.normal(0, 1.6), resample=Image.BICUBIC)
        s = 1 + r.normal(0, 0.03)
        cell = cell.resize((int(cell.width * s), int(cell.height * s)), Image.BICUBIC)
        box = cell.getbbox()
        cells.append((c, cell, box, r.normal(0, em * 0.02)))
    # Set by the ink, not by the font's own widths: a hand leaves the same gap after every character.
    gap = int(em * 0.13)
    pad_x, pad_top, pad_bottom = int(em * 0.3), int(em * 0.3), int(em * 0.95)
    width = sum(b[2] - b[0] for _, _, b, _ in cells) + gap * (len(cells) - 1) + pad_x * 2
    canvas = Image.new("L", (width, pad_top + int(em * 1.25) + pad_bottom), 0)
    x, spans = pad_x, []
    for c, cell, box, dy in cells:
        canvas.paste(cell, (x - box[0], int(pad_top - em // 2 + dy)), cell)
        spans.append((c, x - gap // 2, x + box[2] - box[0] + gap // 2))
        x += box[2] - box[0] + gap
    return np.asarray(canvas, dtype=np.float32) / 255.0, spans


def _runs(body, seed, count, longest, keep_off):
    """Where the line was loaded heaviest it runs: a thread that thins on the way down and ends in a bead."""
    r = np.random.default_rng(seed)
    em = DEATH_EM
    h, w = body.shape
    solid = body > 0.5
    half = ndi.distance_transform_edt(solid)                          # half the stroke's width here
    lower = solid & ~np.roll(solid, -1, axis=0)                       # a stroke's lower edge
    # Not where more lettering is close underneath: the run would only join it.
    clear = ~ndi.maximum_filter(np.roll(solid, -int(em * 0.2), axis=0), size=(int(em * 0.34), 3))
    for x1, x2 in keep_off:
        clear[:, max(0, x1):x2] = False
    ys, xs = np.where(lower & clear)
    load = np.array([half[max(0, y - 6):y, x].max() if y > 6 else 0.0 for y, x in zip(ys, xs)])
    out = np.zeros_like(body)
    taken = []
    for i in np.argsort(-(load + r.normal(0, em * 0.012, load.size))):
        if len(taken) >= count:
            break
        x0, y0, t = xs[i], ys[i], load[i]
        if t < em * 0.012 or any(abs(x0 - tx) < em * 0.16 for tx in taken):
            continue
        taken.append(x0)
        # Most stop short; the first few, from the heaviest strokes, go a long way.
        far = 0.6 + 0.4 * r.random() if len(taken) % 3 == 1 else 0.12 + 0.4 * r.random() ** 2
        n = int(longest * em * far * min(1.0, t / (em * 0.03)))
        wide = np.clip(t * 0.5, em * 0.009, em * 0.019) * (0.8 + 0.4 * r.random())
        drift = np.cumsum(r.normal(0, 0.05, n))
        drift -= np.linspace(0, drift[-1] * 0.6, n)
        for k in range(n):
            f = k / max(1, n - 1)
            wid = wide * (1.0 - 0.62 * f ** 0.6)
            if f > 0.9:
                wid = wide * (0.38 + 0.55 * np.sin((f - 0.9) / 0.1 * np.pi) ** 0.8)     # the bead
            wid += wide * 1.6 * np.exp(-k / (em * 0.018))             # leaves the stroke through a fillet
            yy, xx = y0 - 4 + k, x0 + drift[k]
            if yy >= h - 2:
                break
            x1, x2 = int(xx - wid - 2), int(xx + wid + 3)
            out[yy, x1:x2] = np.maximum(out[yy, x1:x2], np.clip(wid + 0.5 - np.abs(np.arange(x1, x2) - xx), 0, 1))
    return ndi.gaussian_filter(out, 0.9)


def _flecks(wet, seed, count):
    """A few drops flicked off the hand, close to the line."""
    r = np.random.default_rng(seed)
    em = DEATH_EM
    out = np.zeros_like(wet)
    near = ndi.gaussian_filter((wet > 0.5).astype(np.float32), em * 0.16) > 0.02
    ys, xs = np.where(near & (wet < 0.05))
    for i in r.choice(ys.size, count, replace=False):
        rad = em * 0.004 + em * 0.016 * r.random() ** 3.5
        stretch = 1 + 0.9 * r.random()
        y0, x0, reach = ys[i], xs[i], int(rad * 3) + 2
        ya, xa = max(0, y0 - reach), max(0, x0 - reach)
        yy, xx = np.mgrid[ya:y0 + reach, xa:x0 + reach]
        d = np.sqrt(((yy - y0) / stretch) ** 2 + (xx - x0) ** 2)
        part = out[ya:y0 + reach, xa:x0 + reach]
        np.maximum(part, np.clip(rad + 0.5 - d, 0, 1)[:part.shape[0], :part.shape[1]], out=part)
    return out


def death_head(seed=3):
    """The death page's heading, written with a finger in blood.

    The hand is Long Cang (the notes' handwriting), fattened to the width of a fingertip.
    Blood is not ink: it stands thick and dark where the finger stopped, dries darkest along
    its rim, thins where the finger was running dry, and runs down the page where there was
    too much of it. Nothing runs from the character for "one": a stroke hung under it
    would turn it into another character.
    """
    em = DEATH_EM
    mask, spans = _written(seed + 4)
    h, w = mask.shape
    body = np.clip(ndi.gaussian_filter(ndi.grey_dilation(mask, size=int(em * 0.02)), em * 0.006), 0, 1)
    run = _runs(body, seed + 2, 9, 0.8, [(a, b) for c, a, b in spans if c == "一"])
    wet = np.maximum(body, run)

    grain = fit(noise(1024, 0.9, seed + 1), w, h)
    cloud = fit(noise(1024, 1.6, seed), w, h)
    edge = smooth(0.42, 0.58, ndi.gaussian_filter(wet, em * 0.006) + (grain - 0.5) * 0.22)   # a wet edge is not a clean one
    edge = np.maximum(edge, smooth(0.4, 0.6, run))

    # Running dry: in some patches the ridges of the fingertip show. Thinned, never cut
    # through, or the line stops being readable.
    r = np.random.default_rng(seed + 5)
    ridge = ndi.gaussian_filter(r.random((h, w)).astype(np.float32), (em * 0.0035, em * 0.09))
    ridge = ranked(ndi.rotate(np.pad(ridge, 40, mode="wrap"), -14, reshape=False, mode="wrap", order=1)[40:-40, 40:-40])
    starved = smooth(0.66, 0.84, ranked(fit(noise(1024, 2.4, seed + 6), w, h)))
    took = 1.0 - 0.34 * starved * (1.0 - smooth(0.3, 0.62, ridge * 0.75 + grain * 0.25))

    alpha = edge * took
    alpha = np.where(run > 0.3, np.maximum(alpha, edge), alpha)       # a run is wet through
    alpha = np.maximum(alpha, _flecks(wet, seed + 8, 22))

    depth = np.clip(ndi.distance_transform_edt(alpha > 0.5) / (em * 0.03), 0, 1)
    rim = (1 - smooth(0.0, 0.3, depth))[..., None]
    thin, thick, dried = np.array([0.74, 0.085, 0.06]), np.array([0.5, 0.018, 0.022]), np.array([0.3, 0.008, 0.012])
    k = np.clip(depth * 0.75 + smooth(0.25, 0.75, cloud) * 0.45 - 0.1, 0, 1)[..., None]
    rgb = thin * (1 - k) + thick * k
    rgb = rgb * (1 - 0.55 * rim) + dried * 0.55 * rim
    rgb *= (0.9 + 0.2 * grain)[..., None]

    # Cut to the ink, and say where the characters stand in what is left: the page hangs the
    # picture by the foot of the characters, not by the end of the longest run.
    margin = 24
    ys, xs = np.where(alpha > 0.02)
    y0, y1, x0, x1 = max(0, ys.min() - margin), ys.max() + margin, max(0, xs.min() - margin), xs.max() + margin
    by, bx = np.where(body > 0.5)
    size = (int((x1 - x0) * DEATH_KEPT), int((y1 - y0) * DEATH_KEPT))
    save_rgba(rgb[y0:y1, x0:x1], alpha[y0:y1, x0:x1], "death_head_red.png", size)
    print("death head %dx%d; one em is %.0f px; characters: left %.0f, top %.0f, foot %.0f px" % (
        size[0], size[1], em * DEATH_KEPT, (bx.min() - x0) * DEATH_KEPT, (by.min() - y0) * DEATH_KEPT,
        (by.max() - y0) * DEATH_KEPT))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    fog()
    seal()
    death_head()
    print("ui art written to", OUT)
