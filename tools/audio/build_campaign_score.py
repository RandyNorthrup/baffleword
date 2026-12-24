# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Render the original chamber-game scores and short character cues for campaign worlds 5–12.

Each eight-bar theme has an answering eight-bar phrase. Both fight phases use the same
tempo and exact loop length. Tails wrap into the beginning of the loop.
"""
from pathlib import Path

import numpy as np

from build_audio_assets import SR, encode_verified, integrated, master_one_shot

ASSETS = Path(__file__).resolve().parents[2] / "src/Baffleword.App/Assets"
# Slug, tempo, tonic, scale, chord roots, lead phrase, answering phrase, instrument.
SCORES = [
    ("sphinx", 96, 50, [0, 1, 4, 5, 7, 8, 10], [0, 0, 3, 1, 0, 5, 1, 4], [0, 1, 4, 3, 2, 1], [4, 5, 4, 2, 1, 0], "lute"),
    ("steampunk_robot", 116, 48, [0, 2, 3, 5, 7, 9, 10], [0, 3, 1, 4, 0, 5, 3, 4], [0, 4, 2, 3, 1, 4], [6, 4, 3, 2, 4, 0], "metal"),
    ("wizard", 92, 53, [0, 2, 3, 6, 7, 8, 11], [0, 2, 5, 4, 0, 3, 1, 4], [4, 2, 5, 4, 3, 1], [0, 3, 2, 6, 4, 0], "celesta"),
    ("alien_ufo", 104, 45, [0, 2, 4, 6, 7, 9, 11], [0, 1, 3, 5, 0, 4, 1, 3], [0, 3, 5, 2, 4, 6], [4, 1, 3, 2, 1, 0], "glass"),
    ("glitch_virus", 120, 47, [0, 2, 3, 5, 7, 8, 10], [0, 5, 2, 6, 0, 3, 5, 4], [0, 4, 7, 6, 2, 5], [7, 4, 6, 2, 1, 0], "pulse"),
    ("black_panther", 108, 46, [0, 2, 3, 5, 7, 9, 10], [0, 0, 3, 4, 0, 2, 6, 3], [0, 2, 4, 1, 3, 2], [4, 6, 4, 2, 1, 0], "marimba"),
    ("giant_octopus", 88, 52, [0, 2, 3, 5, 7, 8, 10], [0, 3, 5, 2, 0, 6, 3, 4], [0, 4, 2, 5, 3, 2], [6, 3, 4, 5, 2, 0], "reed"),
    ("jester_in_the_box", 118, 55, [0, 2, 4, 5, 7, 9, 10], [0, 3, 4, 0, 5, 1, 4, 0], [0, 2, 4, 3, 6, 4], [7, 5, 2, 4, 1, 0], "organ"),
]
PARTIALS = {
    "lute": [(1, 1), (2, .51), (3, .29), (4, .12), (5, .07)],
    "metal": [(1, 1), (2.73, .30), (4.16, .18), (6.89, .08)],
    "celesta": [(1, 1), (2, .26), (3.98, .29), (7.07, .15)],
    "glass": [(1, 1), (2.002, .29), (3.006, .10), (5.01, .12)],
    "pulse": [(1, 1), (2, .38), (3, .27), (5, .13), (7, .05)],
    "marimba": [(1, 1), (4, .38), (9.9, .08)],
    "reed": [(1, 1), (3, .32), (5, .12), (7, .05)],
    "organ": [(1, 1), (2, .46), (3, .26), (4, .14), (6, .08)],
    "bass": [(1, 1), (2, .22), (3, .11)],
    "strings": [(1, 1), (2.001, .27), (3.003, .18), (4, .12)],
}


def voice(midi, duration, instrument):
    t = np.arange(max(1, round(duration * SR))) / SR
    hz = 440 * 2 ** ((midi - 69) / 12)
    sustaining = instrument in ("reed", "organ", "strings", "glass")
    attack = .07 if instrument == "strings" else .018 if sustaining else .005
    vibration = .075 * np.sin(2 * np.pi * 4.6 * t) if sustaining else 0
    angle = 2 * np.pi * hz * t + vibration
    signal = np.zeros(len(t))
    for partial, weight in PARTIALS[instrument]:
        decay = (1.8 if sustaining else 3.2) * np.sqrt(partial)
        signal += weight * np.sin(angle * partial) * np.exp(-decay * t / duration)
    return signal * np.minimum(1, t / attack) * np.minimum(1, (duration - t) / .055)


def deposit(mix, sound, start, gain, pan):
    """Mix at a sample position, wrapping any ringing notes into the following loop."""
    stereo = sound[:, None] * np.array([np.sqrt((1-pan)/2), np.sqrt((1+pan)/2)]) * gain
    at = round(start * SR) % len(mix)
    count = min(len(stereo), len(mix) - at)
    mix[at:at+count] += stereo[:count]
    if count < len(stereo):
        mix[:len(stereo)-count] += stereo[count:]


def compose(spec, phase):
    slug, bpm, root, scale, harmony, phrase, answer, lead = spec
    beat = 60 / bpm
    mix = np.zeros((round(64 * beat * SR), 2))
    def pitch(degree, octave):
        return root + 12 * (octave + degree // 7) + scale[degree % 7]
    for bar in range(16):
        base = harmony[bar % 8]
        start = bar * 4 * beat
        for degree, pan in [(base, -.35), (base+2, .28), (base+4, .46)]:
            deposit(mix, voice(pitch(degree, 1), 4.35*beat, "strings"), start, .067, pan)
        for offset, degree in [(0, base), (1.5, base+4), (2.75, base)]:
            deposit(mix, voice(pitch(degree, -1), .95*beat, "bass"), start+offset*beat, .27, -.03)
        motif = phrase if bar % 4 < 2 else answer
        rhythm = [0, .75, 1.5, 2.25, 3, 3.5] if bar % 2 == 0 else [.25, 1, 1.75, 2.5, 3.25, 3.75]
        for i, offset in enumerate(rhythm):
            if (bar + i) % 7 == 5:
                continue
            degree = base + motif[(i + (2 if bar >= 8 else 0)) % len(motif)]
            note = voice(pitch(degree, 1), (.8 if i % 3 == 0 else .55)*beat, lead)
            deposit(mix, note, start+offset*beat, .25 if i % 3 == 0 else .19, .15)
        for i in range(4 if phase == 1 else 8):
            offset = i * (1 if phase == 1 else .5)
            note = voice(pitch(base + [0, 4, 2, 4][i%4], 0), .44*beat, "marimba")
            deposit(mix, note, start+offset*beat, .09 if phase == 1 else .15, -.42)
        if phase == 2:
            for offset in [0, 1.75, 2.5, 3.5]:
                t = np.arange(round(.19 * SR)) / SR
                drum = np.sin(2*np.pi*(54*t + 1.1*(1-np.exp(-34*t)))) * np.exp(-22*t)
                deposit(mix, drum, start+offset*beat, .34, 0)
    for delay, gain in [(.083, .10), (.173, .07), (.287, .04)]:
        mix += np.roll(mix[:, ::-1], round(delay*SR), axis=0)*gain
    mix = np.tanh(mix * 1.7)
    mix *= 10 ** ((-20 - integrated(mix)) / 20)
    encode_verified(mix, ASSETS/"Music"/("boss_"+slug+("_phase2" if phase == 2 else "")+".ogg"))


def character_cues(spec):
    slug, _, root, scale, _, _, _, instrument = spec
    phrases = {"arrival": [0, 2, 4], "tell": [2, 4, 5], "hit": [4, 0], "hurt": [3, 1], "rage": [0, 1, 4, 6], "defeat": [4, 2, 1, 0]}
    for name, steps in phrases.items():
        mix = np.zeros((round((.22+.09*len(steps))*SR), 2))
        for i, degree in enumerate(steps):
            note = voice(root + scale[degree] + (12 if name in ("tell", "defeat") else 0), .21, instrument)
            deposit(mix, note, .09*i, .55, .14 * (-1)**i)
        stereo, _ = master_one_shot(mix, -15)
        encode_verified(stereo, ASSETS/"Sounds"/(slug+"_"+name+".ogg"))


if __name__ == "__main__":
    for specification in SCORES:
        compose(specification, 1)
        compose(specification, 2)
        character_cues(specification)
        print("Rendered", specification[0], flush=True)
