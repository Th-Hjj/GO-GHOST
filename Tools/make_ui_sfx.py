"""Synthesize the interface cues loaded from Resources/UiSfx: the Relay set (Thomas, 2026-12-08).

    python Tools/make_ui_sfx.py

Contacts and solenoids, with no notes: the pitch is in the knocks. Each cue is an edge, then a body;
how much of each depends on how much the moment matters. Nothing has a tail.

UiHover    the pointer reaches a control: one dark tick with no pitch to tire of.
UiClick    a control is pressed: two contacts 11 ms apart over a falling knock.
UiSelect   an option is chosen: two light contacts, the second a little higher.
UiCommit   a rule is installed: a light contact, then the solenoid lands as the two cards meet (45 ms in).
UiRemove   a rule is removed: a falling zip and a light release.
UiCount    the countdown's 3, 2 and 1: a knock with a short ring on A.
UiCleared  a mission is cleared: two heavy latches and a low hum on A and E that dies in half a second.

All are 48 kHz mono 16-bit at the same peak. Their levels in the game are the gains printed at the end,
which bring the loudest 50 ms of each cue to TARGET_DB; copy them into DuelUI.Motion.cs and SfxSet.cs
after changing a sound. Needs numpy.
"""
import os
import wave

import numpy as np

RATE = 48000
TAU = 2 * np.pi
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', '_Game', 'Levels', 'L01_Duel',
                   'Resources', 'UiSfx')
A5 = 880.0
PEAK = .8
# Loudest 50 ms of each cue at its game gain, dB full scale. The press and the countdown keep the level of the
# cues they replace; the rule cue stays at RuleTrigger's level and the result at the old victory cue's.
TARGET_DB = {'UiHover': -32.0, 'UiClick': -17.5, 'UiSelect': -21.5, 'UiCommit': -16.0, 'UiRemove': -22.5,
             'UiCount': -18.0, 'UiCleared': -15.5}


def clock(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def low_pass(x, cutoff):
    a = (1 / RATE) / (1 / (TAU * cutoff) + 1 / RATE)
    out, prev = np.empty(len(x)), 0.0
    for i, v in enumerate(x):
        prev += a * (v - prev)
        out[i] = prev
    return out


def high_pass(x, cutoff):
    return x - low_pass(x, cutoff)


def noise(seconds, seed, low, high):
    raw = np.random.default_rng(seed).uniform(-1, 1, int(seconds * RATE))
    # Two passes: one pole leaves most of the top in, and the top is what reads as sharp.
    return low_pass(low_pass(high_pass(raw, low), high), high)


def resonate(x, hz, r):
    """Two-pole resonator. hz may change over the cue."""
    hz = np.broadcast_to(hz, x.shape)
    out, y1, y2 = np.empty(len(x)), 0.0, 0.0
    for i, v in enumerate(x):
        y = v + 2 * r * np.cos(TAU * hz[i] / RATE) * y1 - r * r * y2
        out[i], y2, y1 = y, y1, y
    return out / (np.max(np.abs(out)) or 1)


def edge(seconds, seed, tau=.003, low=2000, high=5200):
    # Kept under about 5 kHz: sharper tops were turned down on the title (2026-11-14).
    return noise(seconds, seed, low, high) * np.exp(-clock(seconds) / tau)


def knock(seconds, lands, falls, pitch_tau=.007, tau=.016):
    t = clock(seconds)
    phase = np.cumsum(TAU * (lands + falls * np.exp(-t / pitch_tau)) / RATE)
    return np.sin(phase) * np.exp(-t / tau)


def mix(seconds, *parts):
    out = np.zeros(int(seconds * RATE))
    for at, level, part in parts:
        start = int(at * RATE)
        part = part[:max(0, len(out) - start)]
        out[start:start + len(part)] += level * part
    return out


def finish(x, fade=.010, drive=0.0):
    if drive:
        x = np.tanh(drive * x)
    x = high_pass(x, 110)
    n, tail = len(x), int(fade * RATE)
    x[:16] *= np.arange(16) / 16
    x[n - tail:] *= np.arange(tail, 0, -1) / tail
    return x * PEAK / np.max(np.abs(x))


def relay():
    hover = mix(.022, (0, 1, edge(.022, 1, tau=.0025, low=1600, high=3400)))
    press = mix(.075,
                # The contacts sit under about 3.8 kHz: halfway between the first version (5.2 kHz) and a darker
                # one (2.6 kHz) that Thomas asked to bring part of the way back (2026-12-08).
                (0, .55, edge(.03, 2, low=1400, high=3800)), (0, .90, knock(.075, 185, 300)),
                # The second contact closes 11 ms later: a relay is two clicks, not one.
                (.011, .26, edge(.02, 3, tau=.002, low=1400, high=3800)), (.011, .28, knock(.03, 250, 180, .004, .008)))
    # Two light contacts, the second a little higher. A rising resonant zip was here first and was unpleasant
    # to hear on every choice (Thomas, 2026-12-08).
    select = mix(.07,
                 (0, .30, edge(.02, 5, tau=.002, low=900, high=2400)), (0, .80, knock(.05, 300, 220, .004, .010)),
                 (.026, .20, edge(.02, 6, tau=.002, low=900, high=2400)), (.026, .50, knock(.04, 380, 160, .004, .009)))
    clunk = resonate(noise(.12, 7, 300, 3000) * np.exp(-clock(.12) / .004), 660, .996) * np.exp(-clock(.12) / .05)
    commit = mix(.27,
                 (0, .35, edge(.02, 8, tau=.002)),
                 (.045, .80, edge(.04, 9, tau=.004)), (.045, 1.0, knock(.2, 110, 300, .012, .045)),
                 (.062, .40, edge(.02, 10, tau=.002)), (.062, .22, clunk))
    t = clock(.045)
    zip_down = resonate(noise(.045, 11, 600, 6000), 3000 * (1200 / 3000) ** (t / .045), .985) * (1 - t / .045)
    remove = mix(.095, (0, .50, edge(.02, 12, tau=.002)), (.004, .35, zip_down),
                 (.05, .45, edge(.02, 13)), (.05, .55, knock(.045, 150, 240, .005, .012)))
    tick = resonate(edge(.12, 14, tau=.002, low=400), A5, .9992) * np.exp(-clock(.12) / .05)
    count = mix(.13, (0, .60, edge(.03, 15)), (0, .80, knock(.1, 220, 300, .006, .020)), (0, .40, tick))
    t = clock(.66)
    hum = (np.sin(TAU * 110 * t) + .8 * np.sin(TAU * 110.9 * t) + .5 * np.sin(TAU * 165 * t)
           + .18 * np.sin(TAU * 220.6 * t)) * np.minimum(1, t / .03) * np.exp(-t / .19)
    cleared = mix(.76,
                  (0, .70, edge(.04, 16, tau=.004)), (0, 1.0, knock(.25, 82.4, 260, .012, .06)),
                  (.09, .55, edge(.04, 17, tau=.004)), (.09, .90, knock(.25, 110, 240, .010, .05)),
                  (.10, .42, hum))
    return {'UiHover': finish(hover, .004), 'UiClick': finish(press, drive=1.25), 'UiSelect': finish(select),
            'UiCommit': finish(commit, drive=1.4), 'UiRemove': finish(remove), 'UiCount': finish(count, drive=1.2),
            'UiCleared': finish(cleared, .05, drive=1.3)}


def loudest(samples, seconds=.05):
    n = int(seconds * RATE)
    if len(samples) <= n:
        return 10 * np.log10(np.mean(samples ** 2))
    return 10 * np.log10(np.max(np.convolve(samples ** 2, np.ones(n) / n, 'valid')))


def save(name, samples):
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes((np.clip(samples, -1, 1) * 32767).astype('<i2').tobytes())
    gain = 10 ** ((TARGET_DB[name] - loudest(samples)) / 20)
    print('%-10s %4d ms   gain %.2f' % (name, round(1000 * len(samples) / RATE), gain))


if __name__ == '__main__':
    for cue, data in relay().items():
        save(cue, data)
