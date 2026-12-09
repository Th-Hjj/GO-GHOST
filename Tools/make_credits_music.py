"""Render the credits variation from Efe Inan's title recording, using the Voice Studio venv."""
from pathlib import Path
import subprocess
import wave

import imageio_ffmpeg
import numpy as np


MUSIC = Path(__file__).resolve().parents[1] / "Assets/_Game/Levels/L01_Duel/Audio/Music/Resources"
RATE = 48000


def soften_attacks(samples):
    # Follow sustained notes in each frequency band. Apply one stereo mask to preserve the image.
    size, hop = 2048, 512
    window = np.hanning(size)
    padded = np.pad(samples, ((size, size), (0, 0)))
    offsets = range(0, len(padded) - size + 1, hop)
    spectra = np.array([np.fft.rfft(padded[i:i+size] * window[:, None], axis=0) for i in offsets])
    energy = np.mean(abs(spectra), axis=2)
    neighbourhood = np.lib.stride_tricks.sliding_window_view(np.pad(energy, ((8, 8), (0, 0)), mode="edge"), 17, axis=0)
    sustain = np.median(neighbourhood, axis=-1)
    mask = .22 + .78 * np.minimum(1, sustain / np.maximum(energy, 1e-8))
    result = np.zeros_like(padded)
    for i, spectrum, weights in zip(offsets, spectra, mask):
        result[i:i+size] += np.fft.irfft(spectrum * weights[:, None], axis=0) * window[:, None]
    return result[size:size+len(samples)] / 1.5


if __name__ == "__main__":
    # Begin inside the theme so the logo can still land on its familiar first note.
    command = [imageio_ffmpeg.get_ffmpeg_exe(), "-v", "error", "-nostdin", "-ss", "18",
               "-i", str(MUSIC / "mx_title.wav"), "-t", "32", "-af",
               "atempo=0.78,highpass=f=85,lowpass=f=3300", "-ar", str(RATE), "-ac", "2", "-f", "f32le", "-"]
    decoded = np.frombuffer(subprocess.check_output(command), dtype="<f4").reshape(-1, 2)
    bed = soften_attacks(decoded)
    bed *= min(.20 / np.sqrt(np.mean(bed**2)), .91 / np.max(abs(bed)))
    bed[:RATE] *= np.linspace(0, 1, RATE)[:, None]
    bed[-RATE:] *= np.linspace(1, 0, RATE)[:, None]
    with wave.open(str(MUSIC / "mx_credits_memory.wav"), "wb") as wav:
        wav.setparams((2, 2, RATE, 0, "NONE", "NONE"))
        wav.writeframes(np.rint(bed * 32767).astype("<i2").tobytes())
