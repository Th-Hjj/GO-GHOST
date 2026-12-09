"""Audition candidates for one interface sound language. Nothing here is loaded by the game.

    python Tools/SfxAudition/make_audition.py

Writes wav/<A|B|C>/<Moment>.wav and audition.html beside this file. The page embeds every candidate and the
cues the game plays today, so it opens from disk with no server.

Three directions voice the same eight moments with the same rules:
  - a cue is built from an edge, a body and a signal, in that order; how many parts depends on how much it matters
  - the only pitches are A and E; E to A rises for gained, A to E falls for lost
  - no reverb and no tail on anything that is not light

A  Relay    contacts and solenoids. No notes: the pitch is in the knocks.
B  Carrier  the voice of RuleTrigger at a fraction of its length: a detuned pair with a slowing flutter.
C  Core     glass partials, the family of the countdown cue chosen on 2026-11-15.

All are 48 kHz mono 16-bit. Peaks are set to the level each cue would have in the game after its gain,
so the page compares them with the current cues at their real levels. Needs numpy.
"""
import base64
import json
import os
import wave

import numpy as np

RATE = 48000
TAU = 2 * np.pi
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
A3, E4, A4, E5, A5, E6, A6 = 220.0, 329.63, 440.0, 659.26, 880.0, 1318.51, 1760.0


# ---- parts ----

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


def carrier(hz, flutter=.45):
    """RuleTrigger's voice: two detuned voices with three harmonics and a flutter that slows."""
    t = np.arange(len(hz)) / RATE
    phase = np.cumsum(TAU * hz / RATE)
    voice = sum(np.sin(p) + .35 * np.sin(2 * p) + .20 * np.sin(3 * p) for p in (phase * 1.007, phase * .993)) * .5
    return voice * (1 - flutter * (.5 + .5 * np.sin(TAU * 34 * np.exp(-t / .25) * t)))


def glass(seconds, hz, tau, stretch=2.76):
    t = clock(seconds)
    partials = ((1, 1.0, tau), (stretch, .32, tau * .5), (5.40, .10, tau * .25))
    return sum(level * np.sin(TAU * hz * ratio * t) * np.exp(-t / decay) for ratio, level, decay in partials) \
        * np.minimum(1, t / .0015)


def steps(seconds, *notes):
    """Pitch that changes in steps: (start_seconds, hz), ..."""
    t = clock(seconds)
    hz = np.full(len(t), notes[0][1])
    for start, value in notes:
        hz[t >= start] = value
    return hz


def mix(seconds, *parts):
    out = np.zeros(int(seconds * RATE))
    for at, level, part in parts:
        start = int(at * RATE)
        part = part[:max(0, len(out) - start)]
        out[start:start + len(part)] += level * part
    return out


def finish(x, peak, fade=.010, drive=0.0):
    if drive:
        x = np.tanh(drive * x)
    x = high_pass(x, 110)
    n, tail = len(x), int(fade * RATE)
    x[:16] *= np.arange(16) / 16
    x[n - tail:] *= np.arange(tail, 0, -1) / tail
    return x * peak / np.max(np.abs(x))


# ---- A: Relay ----

def relay():
    hover = mix(.022, (0, 1, edge(.022, 1, tau=.0025, low=1600, high=3400)))
    press = mix(.075,
                (0, .70, edge(.03, 2)), (0, .90, knock(.075, 190, 330)),
                # The second contact closes 11 ms later: a relay is two clicks, not one.
                (.011, .32, edge(.02, 3, tau=.002)), (.011, .28, knock(.03, 260, 200, .004, .008)))
    t = clock(.05)
    zip_up = resonate(noise(.05, 4, 600, 6000), 1400 * (3300 / 1400) ** (t / .05), .985) * (t / .05) ** 1.5
    select = mix(.08, (0, .45, edge(.02, 5)), (0, .55, zip_up), (.05, .60, edge(.02, 6, tau=.002)),
                 (.05, .35, knock(.03, 240, 180, .004, .009)))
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
    t = clock(.42)
    # A falls to E as the power goes.
    phase = np.cumsum(TAU * (A3 - (A3 - 164.81) * np.minimum(1, t / .30) ** 2) / RATE)
    droop = (np.sin(phase) + .3 * np.sin(2 * phase)) * np.exp(-t / .16)
    defeat = mix(.48, (0, .60, edge(.03, 18)), (0, .90, knock(.2, 165, 200, .010, .04)), (.03, .70, droop),
                 (.40, .25, edge(.02, 19, tau=.002)))
    return {'Hover': finish(hover, .18, .004), 'Press': finish(press, .45, drive=1.4),
            'Select': finish(select, .30), 'Commit': finish(commit, .50, drive=1.4),
            'Remove': finish(remove, .30), 'Count': finish(count, .42, drive=1.2),
            'Cleared': finish(cleared, .40, .05, drive=1.3), 'Defeat': finish(defeat, .30, .03, drive=1.2)}


# ---- B: Carrier ----

def voice(seconds, tau, *notes, flutter=.45, attack=.003, top=4200):
    t = clock(seconds)
    return low_pass(carrier(steps(seconds, *notes), flutter), top) * np.exp(-t / tau) * np.minimum(1, t / attack)


def echo(x, *taps):
    out = x.copy()
    for seconds, level in taps:
        n = int(seconds * RATE)
        out[n:] += level * x[:len(x) - n]
    return out


def carrier_set():
    hover = mix(.03, (0, .30, edge(.02, 21, tau=.002)), (0, .9, voice(.03, .007, (0, E6), flutter=0, attack=.001)))
    press = mix(.09, (0, .55, edge(.03, 22)), (0, .75, knock(.075, 190, 330)),
                (.012, .50, voice(.07, .020, (0, A5), flutter=0)))
    select = mix(.10, (0, .30, edge(.02, 23, tau=.002)),
                 (0, .9, voice(.10, .030, (0, E6), (.028, A6), flutter=0, attack=.001)))
    t = clock(.03)
    intake = (np.sin(np.cumsum(TAU * 330 * 2 ** (t / .03) / RATE)) * .5 + noise(.03, 24, 3000, 6000) * .35) * (t / .03) ** 3
    body = mix(.30, (0, .55, edge(.03, 25)), (0, .80, knock(.12, 110, 300, .010, .035)),
               (.004, .75, voice(.29, .085, (0, E5), (.045, A5))))
    commit = mix(.34, (0, .5, intake), (.03, 1, echo(body, (.072, .30))))
    remove = mix(.12, (0, .30, edge(.02, 26, tau=.002)), (0, .9, voice(.12, .035, (0, A5), (.028, E5), flutter=.2)))
    count = mix(.14, (0, .45, edge(.03, 27)), (0, .35, knock(.06, 220, 260, .005, .012)),
                (.002, .85, voice(.135, .040, (0, A5))))
    low = voice(.74, .21, (0, E4), (.06, A4), top=3200)
    high = voice(.74, .16, (0, E5), (.06, A5), top=3200)
    body = mix(.76, (0, .55, edge(.04, 28, tau=.004)), (0, .90, knock(.2, 110, 280, .012, .05)),
               (.004, .70, low), (.004, .45, high))
    cleared = echo(body, (.072, .30), (.144, .13))
    t = clock(.5)
    # The signal is lost: the second note sags and its flutter slows to a stop.
    sag = np.where(t < .09, A4, E4 * (1 - .06 * (1 - np.exp(-np.maximum(0, t - .09) / .18))))
    lost = low_pass(carrier(sag, .6), 2600) * np.exp(-np.maximum(0, t - .09) / .15) * np.minimum(1, t / .003)
    defeat = mix(.52, (0, .40, edge(.03, 29)), (0, .60, knock(.12, 165, 200, .010, .04)), (.004, .85, lost))
    return {'Hover': finish(hover, .16, .004), 'Press': finish(press, .45, drive=1.3),
            'Select': finish(select, .28), 'Commit': finish(commit, .50, .03, drive=1.2),
            'Remove': finish(remove, .28), 'Count': finish(count, .42),
            'Cleared': finish(cleared, .40, .06, drive=1.2), 'Defeat': finish(defeat, .30, .04)}


# ---- C: Core ----

def core():
    hover = mix(.04, (0, 1, glass(.04, E6, .008)))
    press = mix(.11, (0, .28, edge(.02, 31, tau=.002)), (0, .40, knock(.06, 190, 300)),
                (.002, .85, glass(.108, A5, .028)))
    select = mix(.13, (0, .80, glass(.13, E6, .026)), (.032, .80, glass(.098, A6, .026)))
    commit = mix(.42, (0, .30, edge(.03, 32)), (0, .60, knock(.12, 110, 280, .010, .035)),
                 (.004, .70, glass(.41, E5, .11)), (.022, .75, glass(.39, A5, .11)), (.022, .12, glass(.30, A6, .06)))
    remove = mix(.10, (0, .9, glass(.10, E5, .032) * np.minimum(1, (.10 - clock(.10)) / .04)))
    count = mix(.30, (0, .15, edge(.02, 33, tau=.002)), (0, .9, glass(.30, A5, .075)))
    bed = np.sin(TAU * A3 * clock(.9)) * np.minimum(1, clock(.9) / .02) * np.exp(-clock(.9) / .30)
    cleared = mix(.92, (0, .35, knock(.15, 110, 240, .012, .05)), (0, .22, bed),
                  (0, .75, glass(.9, E5, .24)), (.11, .85, glass(.8, A5, .24)), (.22, .35, glass(.7, E6, .16)))
    # A darker glass: the second partial sits flat, and the top is taken off.
    defeat = low_pass(mix(.62, (0, .30, knock(.12, 165, 200, .010, .04)),
                          (0, .85, glass(.62, A4, .17, stretch=2.6)), (.14, .85, glass(.48, E4, .17, stretch=2.6))), 3000)
    return {'Hover': finish(hover, .16, .006), 'Press': finish(press, .42), 'Select': finish(select, .28),
            'Commit': finish(commit, .48, .04), 'Remove': finish(remove, .28), 'Count': finish(count, .42, .04),
            'Cleared': finish(cleared, .40, .08), 'Defeat': finish(defeat, .30, .05)}


# ---- output ----

def save(path, samples):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, 'wb') as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes((np.clip(samples, -1, 1) * 32767).astype('<i2').tobytes())


def measure(samples):
    spectrum = np.abs(np.fft.rfft(samples))
    centre = np.sum(spectrum * np.fft.rfftfreq(len(samples), 1 / RATE)) / np.sum(spectrum)
    return {'ms': round(1000 * len(samples) / RATE), 'peak': round(float(np.max(np.abs(samples))), 2),
            'rms_db': round(float(20 * np.log10(np.sqrt(np.mean(samples ** 2)))), 1), 'centre_hz': round(float(centre))}


def uri(path, kind):
    with open(path, 'rb') as source:
        return 'data:audio/%s;base64,%s' % (kind, base64.b64encode(source.read()).decode())


def current():
    """The cues the game plays for the same moments today, with the gain the game applies."""
    ui = os.path.join(ROOT, 'Assets', '_Game', 'Levels', 'L01_Duel', 'Resources', 'UiSfx')
    shared = os.path.join(ROOT, 'Assets', '_Game', 'Shared', 'Audio')
    # SfxSet.CreateDefeatCue: two fixed sine tones.
    t = clock(.32)
    first = t < .12
    local = np.where(first, t, t - .14)
    length = np.where(first, .12, .18)
    smooth = lambda v: np.clip(v, 0, 1) ** 2 * (3 - 2 * np.clip(v, 0, 1))
    tones = .65 * smooth(local / .008) * smooth((length - local) / .045) * np.sin(TAU * np.where(first, 220, 165) * local)
    tones[local < 0] = 0
    save(os.path.join(HERE, 'wav', 'Current', 'Defeat.wav'), tones)
    click = {'src': uri(os.path.join(ui, 'UiClick.wav'), 'wav'), 'gain': .55}
    return {'Hover': {'src': uri(os.path.join(ui, 'UiHover.wav'), 'wav'), 'gain': .32},
            'Press': click, 'Select': click, 'Commit': click, 'Remove': click,
            'Count': {'src': uri(os.path.join(ui, 'UiCount.ogg'), 'ogg'), 'gain': .55},
            'Cleared': {'src': uri(os.path.join(shared, 'confirmation_001.ogg'), 'ogg'), 'gain': .35},
            'Defeat': {'src': uri(os.path.join(HERE, 'wav', 'Current', 'Defeat.wav'), 'wav'), 'gain': .40}}


def main():
    data = {'Current': current()}
    for key, cues in (('A', relay()), ('B', carrier_set()), ('C', core())):
        data[key] = {}
        for name, samples in cues.items():
            path = os.path.join(HERE, 'wav', key, name + '.wav')
            save(path, samples)
            data[key][name] = {'src': uri(path, 'wav'), 'gain': 1}
            print(key, name.ljust(8), measure(samples))
    with open(os.path.join(HERE, 'audition.template.html'), encoding='utf-8') as source:
        page = source.read().replace('/*DATA*/', json.dumps(data))
    with open(os.path.join(HERE, 'audition.html'), 'w', encoding='utf-8') as out:
        out.write(page)
    print('audition.html', round(len(page) / 1024), 'KB')


if __name__ == '__main__':
    main()
