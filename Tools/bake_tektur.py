"""Bake compact static Tektur instances (wdth=85) for RobustToolbox/FreeType.

Usage:
    py -3 Tools/bake_tektur.py <path-to-Tektur[wght,wdth].ttf>

Writes Resources/Fonts/Cyber/Tektur-Medium.ttf (wght 500) and
Resources/Fonts/Cyber/Tektur-Bold.ttf (wght 700).
"""

import os
import sys

from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Resources", "Fonts", "Cyber")

TARGETS = [
    ("Tektur-Medium.ttf", 500),
    ("Tektur-Bold.ttf", 700),
]


def set_names(font: TTFont, family: str, style: str, weight: int) -> None:
    full = f"{family} {style}"
    ps = f"{family}-{style}"
    values = {1: family, 2: style, 4: full, 6: ps, 16: family, 17: style}
    table = font["name"]
    for name_id, value in values.items():
        table.setName(value, name_id, 3, 1, 0x409)
        table.setName(value, name_id, 1, 0, 0)
    font["OS/2"].usWeightClass = weight


def main() -> int:
    if len(sys.argv) < 2:
        print("usage: bake_tektur.py <variable font>")
        return 2

    src = sys.argv[1]
    font = TTFont(src)
    print("axes:", {a.axisTag: (a.minValue, a.defaultValue, a.maxValue) for a in font["fvar"].axes})

    cmap = font.getBestCmap()
    missing = [c for c in (0x410, 0x44F, 0x451, 0x416) if c not in cmap]
    print("cyrillic glyphs missing:", missing or "none")

    os.makedirs(OUT, exist_ok=True)

    for name, weight in TARGETS:
        # The STAT table has no wdth=85 entry, so renaming is done by hand below.
        instance = instantiateVariableFont(
            TTFont(src),
            {"wdth": 85, "wght": weight},
            updateFontNames=False,
        )
        set_names(instance, "Tektur", "Medium" if weight == 500 else "Bold", weight)
        path = os.path.join(OUT, name)
        instance.save(path)
        print("wrote", path, os.path.getsize(path), "bytes")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
