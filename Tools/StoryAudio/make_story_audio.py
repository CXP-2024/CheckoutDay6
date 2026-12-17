"""Cuts the sounds of day five and night five out of the staged recordings.

    python Tools/ThirdPartyAssets/fetch_third_party.py staging_manifest.json
    python Tools/StoryAudio/make_story_audio.py

The recordings (Assets/ThirdParty/Audio/Source~) are minutes long and are not in git; the
second or two that is used goes to Assets/Art/Audio/Story, which is. WAV sources are trimmed,
brought to one level and saved as 16-bit mono; OGG sources that are short enough already are
copied as they are. Needs numpy and scipy.
"""
import io, os, shutil, zipfile
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, resample_poly

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
SRC = os.path.join(ROOT, 'Assets', 'ThirdParty', 'Audio', 'Source~')
OUT = os.path.join(ROOT, 'Assets', 'Art', 'Audio', 'Story')
RATE = 44100


def load(*path, inside=None):
    p = os.path.join(SRC, *path)
    if inside:
        with zipfile.ZipFile(p) as z:
            p = io.BytesIO(z.read(inside))
    rate, d = wavfile.read(p)
    x = d.astype(np.float64)
    if x.ndim > 1:
        x = x.mean(axis=1)
    x /= np.abs(x).max() or 1.0
    if rate != RATE:
        g = np.gcd(rate, RATE)
        x = resample_poly(x, RATE // g, rate // g)
    return x


def cut(x, start, end, fade_in=0.004, fade_out=0.05):
    y = x[max(0, int(start * RATE)):int(end * RATE)].copy()
    a, b = max(1, int(fade_in * RATE)), max(1, int(fade_out * RATE))
    y[:a] *= np.linspace(0, 1, a)
    y[-b:] *= np.linspace(1, 0, b) ** 1.5
    return y


def band(x, low=None, high=None):
    if low:
        x = sosfilt(butter(2, low, 'high', fs=RATE, output='sos'), x)
    if high:
        x = sosfilt(butter(2, high, 'low', fs=RATE, output='sos'), x)
    return x


def loop(x, seconds, cross=2.0):
    """A stretch whose end runs into its own beginning."""
    n, c = int(seconds * RATE), int(cross * RATE)
    y = x[:n + c].copy()
    k = np.sqrt(np.linspace(0, 1, c))
    y[:c] = y[:c] * k + y[n:n + c] * k[::-1]
    return y[:n]


def onsets(x, gate=0.08, gap=0.25):
    """Where separate sounds begin: the level climbs through the gate after a quiet spell."""
    n = int(0.01 * RATE)
    env = np.sqrt(np.add.reduceat(x * x, np.arange(0, len(x), n)) / n)
    out, last = [], -9.0
    for i in range(1, len(env)):
        if env[i] > gate and env[i - 1] <= gate and i * 0.01 - last > gap:
            out.append(i * 0.01)
            last = i * 0.01
    return out


def save(name, x, peak=0.89):
    x = x / (np.abs(x).max() or 1.0) * peak
    wavfile.write(os.path.join(OUT, name + '.wav'), RATE, (x * 32767).astype(np.int16))
    print(f'{name}.wav  {len(x) / RATE:.2f} s')


def main():
    os.makedirs(OUT, exist_ok=True)
    bsb, oga = 'BigSoundBank', 'OpenGameArt'

    x = load(bsb, 'knock-on-a-light-door-s0374.wav')
    t = onsets(x)[0]
    save('knock', cut(x, t - 0.01, t + 0.24))

    x = load(bsb, 'cloth-s0013.wav')
    n = int(0.6 * RATE)
    energy = [np.abs(x[i:i + n]).sum() for i in range(0, len(x) - n, n // 4)]
    s = int(np.argmax(energy)) * (n // 4) / RATE
    save('cloth', cut(x, s, s + 0.6, 0.08, 0.2), 0.7)

    x = load(bsb, 'small-plate-set-on-table-s1190.wav')
    loud = sorted(onsets(x, 0.1, 1.2), key=lambda t: -np.abs(x[int(t * RATE):int((t + 0.4) * RATE)]).max())[:2]
    for i, t in enumerate(sorted(loud)):
        save(f'tray_{i}', cut(x, t - 0.02, t + 0.7, 0.004, 0.25))

    x = load(bsb, 'flashing-light-bulb-4-s2146.wav')
    save('bulb', cut(x, 0.3, 0.62, 0.004, 0.12), 0.7)

    x = band(load(bsb, 'footsteps-barefoot-on-wooden-stairs-s0181.wav'), 60, 5000)
    steps = onsets(x / np.abs(x).max(), 0.05, 0.35)[:5]
    for i, t in enumerate(steps):
        save(f'bare_step_{i}', cut(x, t - 0.015, t + 0.3, 0.004, 0.12))

    save('body_fall', cut(load(bsb, 'body-fall-1-s2452.wav'), 0.1, 1.3, 0.01, 0.4))

    x = load(oga, 'sfx-circuit-breaker', 'Circuit Breaker.zip', inside='switch off.wav')
    save('breaker', cut(x, 0.4, 0.92, 0.004, 0.1))

    # Water coming to the boil: a pour, dulled, and swelling until the line gives out.
    x = band(load(bsb, 'hot-water-in-mug-s1155.wav'), 120, 2600)[int(0.6 * RATE):]
    x = loop(x, 4.4, 0.8)
    save('kettle', x * np.linspace(0.12, 1.0, len(x)) ** 1.4 * np.r_[np.ones(len(x) - 2000), np.linspace(1, 0, 2000)], 0.75)

    # The building by day: the wind outside the panes and the hum of every lamp being on.
    wind = band(load(bsb, 'wind-from-inside-1-s1714.wav'), 40, 1800)
    hum = band(load(bsb, 'neon-or-transformer-1-s2118.wav'), 60, 900)
    hum = np.tile(loop(hum, 7.0, 1.5), 8)
    bed = loop(wind[int(14 * RATE):], 42, 4)
    bed = bed / np.abs(bed).max() + 0.16 * hum[:len(bed)] / np.abs(hum).max()
    save('day_ambience', bed, 0.6)

    x = load(bsb, 'cutlery-manipulations-on-plate-s1193.wav')
    save('cutlery', loop(x[int(5 * RATE):], 34, 1.5), 0.7)

    clank = load(oga, 'mechanical-sounds', 'clank1.wav')
    rungs = np.zeros(int(1.5 * RATE))
    for i in range(4):
        a = int((0.05 + 0.31 * i) * RATE)
        piece = clank[:len(rungs) - a] * (0.55 + 0.15 * (i % 2))
        rungs[a:a + len(piece)] += piece
    save('ladder', band(rungs, None, 3200), 0.7)

    pack = os.path.join(SRC, oga, 'zombies-sound-pack', 'zombies.zip')
    for kind, picks in (('moan', (16, 17, 18, 21, 1)), ('hunt', (9, 10, 12, 15, 19, 20))):
        for i, n in enumerate(picks):
            with zipfile.ZipFile(pack) as z:
                rate, d = wavfile.read(io.BytesIO(z.read(f'zombies/zombie-{n}.wav')))
            y = d.astype(np.float64)
            y = y.mean(axis=1) if y.ndim > 1 else y
            save(f'{kind}_{i}', y / np.abs(y).max())

    # The cry they give on seeing someone: two throats at once, one of them too high.
    def voice(n, speed):
        with zipfile.ZipFile(pack) as z:
            rate, d = wavfile.read(io.BytesIO(z.read(f'zombies/zombie-{n}.wav')))
        y = d.astype(np.float64)
        y = y.mean(axis=1) if y.ndim > 1 else y
        y /= np.abs(y).max()
        return np.interp(np.arange(0, len(y), speed), np.arange(len(y)), y)
    for i, (a, sa, b, sb) in enumerate(((17, 1.32, 16, 0.94), (20, 1.1, 17, 0.8))):
        p, q = voice(a, sa), voice(b, sb)
        y = np.zeros(max(len(p), len(q)) + 900)
        y[:len(p)] += p
        y[900:900 + len(q)] += q * 0.6
        save(f'scream_{i}', np.tanh(y * 1.6))

    # Short enough as they are.
    with zipfile.ZipFile(os.path.join(SRC, oga, '100-cc0-metal-and-wood-sfx', '100-CC0-wood-metal-SFX.zip')) as z:
        for n in ('metal_hit_01', 'metal_hit_02', 'metal_hit_04', 'wood_breaking_01', 'wood_breaking_02'):
            with open(os.path.join(OUT, n + '.ogg'), 'wb') as f:
                f.write(z.read(n + '.ogg'))
    for src, dst in (((oga, 'machine-shutting-down', 'MachinePowerOff.ogg'), 'power_off.ogg'),
                     ((oga, 'cutlery-sounds', 'cup_on_table_01.ogg'), 'cup.ogg'),
                     (('WikimediaCommons', 'Woman_crying.ogg'), 'weeping.ogg'),
                     (('WikimediaCommons', 'Homesick_Ted_Lewis_and_his_Band.ogg'), 'gramophone.ogg')):
        shutil.copyfile(os.path.join(SRC, *src), os.path.join(OUT, dst))
        print(dst)


if __name__ == '__main__':
    main()
