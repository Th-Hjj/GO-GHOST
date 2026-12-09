"""Master a dry 24 kHz mono PCM16 Heart take as Happy's approved v0.8 stereo voice."""
import argparse
from pathlib import Path
import wave

import numpy as np


RATE = 24000
TAIL = 15600


def rms(signal):
    return np.sqrt(np.mean(signal * signal))


def match_level(signal, reference):
    peak = np.max(np.abs(signal))
    if peak == 0:
        return signal
    return signal * min(rms(reference) / rms(signal), .91 / peak)


def electronic_layer(dry):
    size, hop = 1024, 128
    padded = np.pad(dry, size)
    output = np.zeros_like(padded)
    weights = np.zeros_like(padded)
    window = np.sqrt(np.hanning(size))
    frequency = np.fft.rfftfreq(size, 1 / RATE)
    edges = np.geomspace(85, 10500, 26)
    filters = np.stack([np.maximum(0, np.minimum((frequency-l)/(m-l), (h-frequency)/(h-m)))
                        for l, m, h in zip(edges, edges[1:], edges[2:])])
    time = np.arange(len(padded)) / RATE
    carrier = sum(np.sin(2*np.pi*k*182*time + .15*k*k)/k**.38 for k in range(1, 57))
    treble = np.clip((frequency - 3300) / 1700, 0, 1)
    band_sum = np.maximum(filters.sum(axis=0), .02)
    for start in range(0, len(padded) - size + 1, hop):
        frame = slice(start, start + size)
        speech = np.fft.rfft(padded[frame] * window)
        excitation = np.fft.rfft(carrier[frame] * window)
        envelope = np.sqrt((filters @ np.abs(speech)**2) /
                           (filters @ np.abs(excitation)**2 + 1e-7))
        voiced = excitation * (envelope @ filters) / band_sum
        spectrum = (1 - treble)*voiced + treble*speech
        output[frame] += window * np.fft.irfft(spectrum)
        weights[frame] += window * window
    region = slice(size, size + len(dry))
    return output[region] / np.maximum(weights[region], 1e-6)


def diffuse(signal, seed, near, memory=False):
    length = round(1.31 * RATE) if memory else (1536 if near else 16384)
    time = np.arange(length) / RATE
    noise = np.random.default_rng(seed).normal(size=length)
    freq = np.fft.rfftfreq(length, 1 / RATE)
    high_pass, low_pass = (370, 3600) if memory else (700, 4900)
    shape = (1 - np.exp(-(freq/high_pass)**2)) * np.exp(-(freq/low_pass)**4)
    impulse = np.fft.irfft(np.fft.rfft(noise) * shape)
    delay, attack, decay = (.0015, .002, .009) if near else (.009, .022, .108)
    if memory:
        delay, attack, decay = .065, .072, .245
    onset = np.maximum(time - delay, 0)
    impulse *= (1 - np.exp(-onset/attack)) * np.exp(-onset/decay)
    impulse *= np.clip((time[-1] - time) / .012, 0, 1)
    size = 1 << (len(signal) + length - 2).bit_length()
    return np.fft.irfft(np.fft.rfft(signal, size) * np.fft.rfft(impulse, size), size)[:len(signal)]


def master(dry, electronic=.15, near_db=0, space_db=0, memory=False):
    tail = round(1.31 * RATE) if memory else TAIL
    if not np.any(dry):
        return np.zeros((len(dry) + tail, 2), dtype='<i2')
    vocoded = match_level(electronic_layer(dry), dry)
    full_b = match_level(.40*dry + .65*vocoded, dry)
    # The audition used a PCM16 B stem and the RMS of its v0.4 listening master.
    full_b = np.rint(full_b * 32767) / 32768
    previous = .65*full_b + .35*dry
    target = rms(np.rint(previous * (rms(full_b)/rms(previous)) * 32768) / 32768)
    direct = electronic*full_b + (1-electronic)*dry
    direct = np.pad(direct * (target/rms(direct)), (0, tail))
    direct_level = rms(direct)

    # Ease the long return back under words, then let it bloom in the gaps.
    room_gain = 1.
    if memory:
        step = RATE // 50
        blocks = np.pad(direct, (0, -len(direct) % step)).reshape(-1, step)
        envelope = np.sqrt(np.mean(blocks**2, axis=1))
        centres = (np.arange(len(blocks)) + .5) * step
        room_gain = 1. - .38 * np.interp(np.arange(len(direct)), centres, np.clip(envelope/direct_level, 0, 1))

    def reflection(seed, near, db):
        signal = diffuse(direct, seed, near, memory=memory and not near)
        signal = signal * direct_level / max(rms(signal), 1e-15) * 10**(db/20)
        return signal * room_gain if memory and not near else signal

    mid = direct + reflection(501, False, -12.5+space_db)
    side = reflection(502, False, -13+space_db)
    mid += reflection(801, True, -9+near_db)
    side += reflection(802, True, -6.5+near_db)
    stereo = np.column_stack((mid + side, mid - side))
    stereo *= min(target/rms(stereo[:len(dry)]), .98/np.max(np.abs(stereo)))
    return np.rint(stereo * 32767).astype('<i2')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('dry', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    if args.dry.resolve() == args.output.resolve():
        parser.error('Choose a separate output file to preserve the dry take.')
    with wave.open(str(args.dry)) as source:
        if (source.getframerate(), source.getnchannels(), source.getsampwidth()) != (RATE, 1, 2):
            parser.error('Input must be a dry mono 24 kHz PCM16 WAV.')
        samples = np.frombuffer(source.readframes(source.getnframes()), dtype='<i2')
    if not len(samples):
        parser.error('Empty input.')
    stereo = master(samples.astype(float) / 32768)
    with wave.open(str(args.output), 'wb') as dest:
        dest.setparams((2, 2, RATE, 0, 'NONE', 'not compressed'))
        dest.writeframes(stereo.tobytes())


if __name__ == '__main__':
    main()
