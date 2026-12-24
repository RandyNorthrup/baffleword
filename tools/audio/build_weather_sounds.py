# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build the five additional weather stingers from original wind, earth and glass tones."""

import numpy as np
from scipy.signal import butter, sosfilt
from build_audio_assets import SR, encode_verified, master_one_shot
from build_campaign_score import ASSETS


def sound(name, index):
    duration = [1.1, 1.0, .8, 1.35, 1.05][index]
    t = np.arange(round(SR * duration)) / SR
    noise = np.random.default_rng(3107 + index).standard_normal(len(t))
    envelope = np.minimum(1, t / .07) * np.clip((duration - t) / .24, 0, 1)
    if name == "earthquake":
        low = sosfilt(butter(3, 210, fs=SR, output="sos"), noise)
        waveform = low * (0.6 + 0.4 * np.cos(2*np.pi*9*t)) + .24 * np.sin(2*np.pi*(68*t-11*t*t)) * np.exp(-3*t)
    elif name == "tornado":
        band = sosfilt(butter(2, [260, 2100], btype="bandpass", fs=SR, output="sos"), noise)
        waveform = band * (.6 + .35*np.sin(2*np.pi*(3*t+2*t*t))) + .09*np.sin(2*np.pi*(310*t+105*t*t))
    elif name == "heatwave":
        band = sosfilt(butter(2, [1100, 4400], btype="bandpass", fs=SR, output="sos"), noise)
        waveform = .35*band + .16*np.sin(2*np.pi*160*t + .5*np.sin(2*np.pi*5*t))
    else:
        waveform = np.zeros_like(t)
        notes = [66, 73, 78] if name == "aurora" else [62, 66, 69, 74, 78]
        for step, midi in enumerate(notes):
            age = np.maximum(t-step*.10, 0)
            hz = 440*2**((midi-69)/12)
            attack = np.minimum(1, age / (.15 if name == "aurora" else .015))
            waveform += attack*np.exp(-3.2*age)*(np.sin(2*np.pi*hz*age)+.19*np.sin(2*np.pi*hz*2.01*age))
    mix = waveform*envelope
    stereo = np.column_stack([mix, .90*mix + .10*np.roll(mix, round(.007*SR))])
    mastered, _ = master_one_shot(stereo, -12 if name in ("aurora", "rainbow") else -15)
    encode_verified(mastered, ASSETS / "Sounds" / ("sky_" + name + ".ogg"))


if __name__ == "__main__":
    for i, kind in enumerate(("earthquake", "tornado", "heatwave", "aurora", "rainbow")):
        sound(kind, i)
