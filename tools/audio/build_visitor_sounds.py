# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Synthesize each visitor's arrival, movement and departure. No external recordings are used."""

from pathlib import Path
import hashlib
import numpy as np
from scipy.signal import butter, sosfilt
from build_audio_assets import SR, master_one_shot, encode_verified


SOUNDS = Path(__file__).resolve().parents[2] / "src/Baffleword.App/Assets/Sounds"
# Fundamental, glide ratio, breath/noise mix, flutter Hz, number of syllables.
VOICES = {
    "dragon": (110, .58, .72, 25, 2), "frost-dragon": (210, .70, .52, 32, 2),
    "storm-drake": (156, 1.60, .76, 35, 3), "bone-wyrm": (126, .57, .58, 13, 3),
    "void-dragon": (95, .65, .35, 9, 2), "mole": (225, .60, .74, 16, 3),
    "panther": (135, .67, .85, 21, 2), "spider": (830, 1.20, .22, 5, 3),
    "sloth": (173, .79, .55, 8, 2), "monkey": (610, .68, .30, 13, 4),
    "toucan": (940, 1.36, .12, 9, 3), "snake": (400, .74, .93, 52, 3),
    "ants": (680, .81, .86, 35, 4), "raccoon": (530, .69, .47, 18, 3),
    "yeti": (140, .57, .63, 15, 2), "sandworm": (115, .51, .82, 17, 2),
    "golem": (100, .65, .80, 28, 2), "bats": (1600, .62, .31, 21, 4),
    "ufo": (490, 1.91, .10, 12, 2), "phoenix": (810, 1.55, .29, 7, 3),
    "fairy": (1240, 1.23, .06, 3, 4), "owl": (310, .81, .15, 6, 2),
}


def synth(creature, action):
    frequency, glide, breath, flutter, count = VOICES[creature]
    rng = np.random.default_rng(int.from_bytes(hashlib.sha256((creature + action).encode()).digest()[:8], "little"))
    duration = {"arrive": .64, "act": .43, "leave": .59}[action]
    mix = np.zeros((round((duration + .14) * SR), 2))
    for i in range(count):
        start = round((i / count) * duration * .72 * SR)
        length = round((duration / count) * 1.10 * SR)
        t = np.arange(length) / SR
        u = np.arange(length) / length
        pitch = frequency * (1 + (i * .07)) * {"arrive": 1.0, "act": 1.15, "leave": .92}[action]
        hz = pitch * (1 + ((glide - 1) * u)) * (1 + .035 * np.sin(2*np.pi*flutter*t))
        phase = 2*np.pi*np.cumsum(hz)/SR
        voiced = np.sin(phase) + .24*np.sin(2*phase + .45) + .11*np.sin(3*phase)
        noise = rng.standard_normal(length)
        center = np.clip(frequency * (3.1 if breath > .6 else 2), 200, 5000)
        filtered = sosfilt(butter(2, [max(80, center*.48), min(15000, center*2.5)], fs=SR, btype="bandpass", output="sos"), noise)
        envelope = np.minimum(1, t/.012) * (1-u)**1.55 * (.77 + .23*np.sin(2*np.pi*flutter*t)**2)
        sound = ((1-breath)*voiced + breath*filtered) * envelope
        pan = (i/(max(1,count-1))-.5)*.46
        mix[start:start+length] += sound[:,None] * [np.sqrt((1-pan)/2), np.sqrt((1+pan)/2)]
    stereo, _ = master_one_shot(mix, -15)
    encode_verified(stereo, SOUNDS / ("visit_" + creature.replace("-", "_") + "_" + action + ".ogg"))


if __name__ == "__main__":
    for character in VOICES:
        for moment in ("arrive", "act", "leave"):
            synth(character, moment)
