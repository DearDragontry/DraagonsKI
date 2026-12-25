"""Makes the sounds of the game with earshot (https://github.com/Leonxlnx/earshot) into Assets/Resources/Sounds.

    pip install "earshot @ git+https://github.com/Leonxlnx/earshot@613c86743cc912c1dbbbf7a8c54ac472184b5b05"
    python Tools/sound/make_sounds.py [name ...]

Files are called <name>_<take>.ogg; the game picks a take at random. Loudness is the momentary LUFS of the
sounds the game had before, so the volumes in the code stay right.
"""
import sys
from pathlib import Path

import numpy as np
from earshot.gallery import lufs_max
from earshot.recipe import render as cook
from earshot.sounds import render as design
from earshot.synth import master

RATE = 48000
OUT = Path(__file__).resolve().parents[2] / "Assets/Resources/Sounds"


def mix(*layers):
    return lambda seed: cook({"name": "x", "layers": [{**l, "seed": seed} for l in layers]}, seed=seed)[0]


def take(sound, start=0, end=None, **asked):
    def make(seed):
        y = design(sound, seed=seed, **asked)[0]
        return y[int(start * RATE):None if end is None else int(end * RATE)]
    return make


# name: (number of takes or their seeds, loudness, how it is made)
SOUNDS = {
    # work and menu
    "chop": (4, -17, mix({"sound": "land/wood", "cut": [0, .35]}, {"sound": "hammer/nail", "pitch": -3, "cut": [0, .25], "gain": -3})),
    "cut": (4, -24, take("twigs/snap", 0, .6)),
    "wood": (4, -20, mix({"sound": "land/wood", "pitch": 2, "cut": [0, .35]}, {"sound": "knock/hollow", "pitch": -4, "gain": -4})),
    "soft": (4, -20, mix({"sound": "step/mud", "cut": [0, .4]}, {"sound": "drop/sack", "gain": -5})),
    "step": (6, -28, mix({"sound": "step/leaves", "cut": [0, .6]}, {"sound": "land/grass", "gain": -6})),
    "creak": ([1], -15, mix({"sound": "floor/creak", "pitch": -4, "cut": [0, 1]}, {"sound": "twigs/snap", "pitch": -4, "cut": [0, .6], "at": .5, "gain": -3})),
    "fall": (2, -13, take("tree/fall", 1.55, 4.2)),
    "buy": (3, -21, mix({"sound": "dice/throw", "pitch": 4}, {"sound": "tick/glass", "pitch": -5, "at": .04, "gain": -12})),
    "done": (1, -16, take("win/fanfare", voice="marimba")),
    "horn": (1, -14, mix({"sound": "brass/low", "cut": [0, 1.1], "fade_out": .15}, {"sound": "brass/low", "pitch": 7, "at": 1.1})),
    # animals
    "bird": (3, -13, take("chirp/robin")),
    "owl": (2, -13, take("owl/hoot")),
    "goat": (3, -15, take("goat/bleat")),
    "flap": (2, -20, take("wings/flap", 0, 1.3)),
    "quack": (2, -17, take("duck/quack")),
    "grunt": (2, -16, mix({"sound": "pig/oink", "pitch": -4})),
    "bark": (2, -17, mix({"sound": "dog/bark"}, {"sound": "dog/bark", "pitch": 1, "at": .42})),
    "throw": (2, -22, take("whoosh/stick")),
    "caw": (2, -17, take("crow/caw")),
    "frog": (2, -19, take("frog/croak")),
    "rooster": (1, -16, take("rooster/crow")),
    "leaves": (2, -21, mix({"sound": "step/leaves"}, {"sound": "step/leaves", "pitch": 2, "at": .22}, {"sound": "step/leaves", "pitch": -1, "at": .45})),
    "splash": (3, -24, take("step/puddle")),
    # endless
    "fire": (1, -23, take("fire/camp")),
    "wind": (1, -17, take("wind/trees")),
    "water": (1, -21, take("waves/sand")),
    "rain": (1, -19, mix({"sound": "rain/leaves"}, {"sound": "rain/roof", "gain": -9})),
    "cricket": (1, -21, take("night/crickets")),
    # instruments: pluck on A3, stone on A5, the drum has no pitch
    "pluck": (1, -12, take("note/harp", 0, 3, pitch="A3")),
    "drum": (1, -15, take("frame_drum/deep")),
    "stone": (1, -17, take("note/marimba", 0, 2, pitch="A5")),
}
ENDLESS = {"fire", "wind", "water", "rain", "cricket"}


def main(names):
    OUT.mkdir(parents=True, exist_ok=True)
    for name in names or SOUNDS:
        takes, loud, make = SOUNDS[name]
        for old in OUT.glob(f"{name}_*.ogg"):
            old.unlink()
        for i, seed in enumerate(range(takes) if isinstance(takes, int) else takes, 1):
            y = np.asarray(make(seed), float)
            y = y.mean(1) if y.ndim == 2 else y
            if name not in ENDLESS:
                n = min(len(y) // 4, RATE // 20)
                y[-n:] *= np.linspace(1, 0, n)
            y *= 10 ** ((loud - lufs_max(np.stack([y, y], 1))) / 20)
            y *= min(1, .95 / np.abs(y).max())
            assert np.isfinite(y).all() and np.abs(y).max() > .02, name
            master.write(str(OUT / f"{name}_{i}.ogg"), np.stack([y, y], 1), mono=True)
            print(f"{name}_{i}: {len(y) / RATE:.2f} s, peak {np.abs(y).max():.2f}, {lufs_max(np.stack([y, y], 1)):.1f} LUFS")


if __name__ == "__main__":
    main(sys.argv[1:])
