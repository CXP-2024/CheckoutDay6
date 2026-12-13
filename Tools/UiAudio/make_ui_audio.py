"""Cuts the interface's sounds out of recordings the game already has.

    python Tools/UiAudio/make_ui_audio.py

Nothing here is synthesised. Each file is a stretch of one of the CC0 recordings in
Assets/ThirdParty/Audio/OpenGameArt_CC0/doors_and_props, trimmed so it starts on the
sound itself (a menu tick that arrives 70 ms late feels broken) and faded at both ends:

    menu_tick      the click of the light switch going on        moving along a menu, turning a setting
    menu_confirm   the switch going off, click and its ring      choosing a line
    menu_latch     the bolt of the door lock going home          a choice that cannot be taken back
    paper_out      the whole page turn                           the slip coming out as the game is paused
    paper_flick    only the flick that ends the page turn        putting it away, turning to the settings

The results are committed (Assets/Art/Audio/UI); run this again only to change a cut.
"""
import os
import wave

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Assets", "ThirdParty", "Audio", "OpenGameArt_CC0", "doors_and_props")
OUT = os.path.join(ROOT, "Assets", "Art", "Audio", "UI")


def load(name):
    with wave.open(os.path.join(SRC, name)) as w:
        assert w.getsampwidth() == 2 and w.getnchannels() == 1, name
        rate = w.getframerate()
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
    return data, rate


def onset(data, rate, share=0.05):
    """Where the sound starts: the first sample over a share of the peak, less a millisecond."""
    first = int(np.argmax(np.abs(data) > np.abs(data).max() * share))
    return max(0, first - rate // 1000)


def cut(data, rate, start, length, fade_in, fade_out):
    a = int(start * rate) if isinstance(start, float) else start
    piece = data[a:a + int(length * rate)].copy()
    n_in, n_out = max(1, int(fade_in * rate)), max(1, int(fade_out * rate))
    piece[:n_in] *= 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, n_in))
    piece[-n_out:] *= 0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, n_out))
    return piece


def save(piece, rate, name):
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(np.int16(np.clip(piece, -1.0, 1.0) * 32767.0).tobytes())
    print("%-18s %4d ms  peak %.2f" % (name, round(1000 * len(piece) / rate), np.abs(piece).max()))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)

    on, rate = load("switch_on.wav")
    save(cut(on, rate, onset(on, rate), 0.060, 0.0005, 0.030), rate, "menu_tick.wav")

    off, rate = load("switch_off.wav")
    save(cut(off, rate, onset(off, rate), 0.130, 0.0005, 0.045), rate, "menu_confirm.wav")

    lock, rate = load("lock.wav")
    save(cut(lock, rate, 0.31, 0.38, 0.005, 0.060), rate, "menu_latch.wav")

    page, rate = load("turn_page.wav")
    save(cut(page, rate, 0.10, 0.70, 0.015, 0.070), rate, "paper_out.wav")
    save(cut(page, rate, 0.50, 0.30, 0.020, 0.070), rate, "paper_flick.wav")
    print("interface sounds written to", OUT)
