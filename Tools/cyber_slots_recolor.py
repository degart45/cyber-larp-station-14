#!/usr/bin/env python3
"""Recolor inventory slot textures into the CyberLarp palette.

The source pixels always come from the committed PNG (git HEAD), so the script
can be run again and again: it never recolors its own output.

Rules for every pixel (alpha is copied from the source):

* transparent       -> left untouched
* border pixel      -> emerald contour (a pixel that touches transparency)
* L <= DARK_MAX     -> graphite ramp (#0B0D0F .. #1A2226); keeps the dark
                       backing plate and the inner tech stripes visible
* L >= MID_MIN      -> emerald ramp; keeps the slot glyphs and highlights
* in between        -> smooth blend

Usage:
    python Tools/cyber_slots_recolor.py                    # recolor everything
    python Tools/cyber_slots_recolor.py --preview out.png  # also write a 4x sheet
"""

from __future__ import annotations

import io
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]

# ---------------------------------------------------------------- palette ----
GRAPHITE_DARK = (0x0F, 0x14, 0x16)   # inner tech stripes, darkest step (~#121619)
GRAPHITE_LIGHT = (0x28, 0x33, 0x36)  # lighter graphite step (~#1A2226 + contrast)

# Emerald is kept as hue and scaled by luminance, so the glyph keeps its shading.
EMERALD = (0x00, 0xFF, 0x9D)
EMPTY_K = (0.50, 1.00)   # empty slot glyph: #00804F .. #00FF9D
EMPTY_FRAME_K = 0.70     # empty slot frame: #00B36E
FILLED_K = (0.62, 1.00)  # occupied slot: #009E62 .. #00FF9D
FILLED_FRAME_K = 1.00    # occupied slot frame: #00FF9D

DARK_MAX = 70    # luminance <= this is graphite
MID_MIN = 78     # luminance >= this is emerald
HOT_L = 200      # brightest emerald at this luminance

# ---------------------------------------------------------------- targets ----
SLOT_DIRS = [
    "Resources/Textures/Interface/Default/Slots",
    "Resources/Textures/Interface/Ashen/Slots",
    "Resources/Textures/Interface/Minimalist/Slots",
    "Resources/Textures/Interface/Clockwork/Slots",
    "Resources/Textures/Interface/Plasmafire/Slots",
    "Resources/Textures/Interface/Retro/Slots",
    "Resources/Textures/Interface/Slimecore/Slots",
    "Resources/Textures/Interface/TrasenKnox/Slots",
]

# Slot shown while it holds an item, plus the occupied background.
FILLED = [
    "Resources/Textures/Interface/Default/template_small.png",
    "Resources/Textures/Interface/Default/SlotBackground.png",
]

# Pure state overlays: whole drawing becomes bright emerald.
TINT = [
    "Resources/Textures/Interface/Default/slot_highlight.png",
    "Resources/Textures/Interface/Inventory/hand_active.png",
    "Resources/Textures/Interface/Inventory/hand_slot_highlight.png",
]


def lerp(a, b, t: float):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def luminance(r: int, g: int, b: int) -> float:
    return 0.299 * r + 0.587 * g + 0.114 * b


def read_source(rel: str) -> Image.Image:
    """Return the committed image, so repeated runs stay clean."""
    try:
        raw = subprocess.run(
            ["git", "show", f"HEAD:{rel}"],
            cwd=ROOT,
            capture_output=True,
            check=True,
        ).stdout
        if raw:
            return Image.open(io.BytesIO(raw)).convert("RGBA")
    except (subprocess.CalledProcessError, FileNotFoundError):
        pass

    return Image.open(ROOT / rel).convert("RGBA")


def is_contour(px, w: int, h: int, x: int, y: int) -> bool:
    """True when the pixel touches transparency (outer frame line)."""
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            nx, ny = x + dx, y + dy
            if nx < 0 or ny < 0 or nx >= w or ny >= h:
                return True
            if px[nx, ny][3] < 8:
                return True
    return False


def emerald_at(k: float):
    """Scale the emerald hue by k so glyph shading survives the recolor."""
    return tuple(round(channel * k) for channel in EMERALD)


def shade(l: float, k_range: tuple[float, float]):
    t = min(1.0, max(0.0, (l - MID_MIN) / (HOT_L - MID_MIN)))
    return emerald_at(k_range[0] + (k_range[1] - k_range[0]) * t)


def recolor(im: Image.Image, mode: str) -> Image.Image:
    """mode: 'slot' (empty), 'filled' (occupied) or 'tint' (state overlay)."""
    w, h = im.size
    src = im.load()
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dst = out.load()

    k_range = EMPTY_K if mode == "slot" else FILLED_K
    frame = emerald_at(EMPTY_FRAME_K if mode == "slot" else FILLED_FRAME_K)

    for y in range(h):
        for x in range(w):
            r, g, b, a = src[x, y]
            if a < 8:
                dst[x, y] = (0, 0, 0, 0)
                continue

            l = luminance(r, g, b)

            if mode == "tint":
                dst[x, y] = (*EMERALD, a)
            elif is_contour(src, w, h, x, y):
                dst[x, y] = (*frame, a)
            elif l <= DARK_MAX:
                dst[x, y] = (*lerp(GRAPHITE_DARK, GRAPHITE_LIGHT, l / DARK_MAX), a)
            elif l >= MID_MIN:
                dst[x, y] = (*shade(l, k_range), a)
            else:
                k = (l - DARK_MAX) / (MID_MIN - DARK_MAX)
                base = lerp(GRAPHITE_LIGHT, shade(MID_MIN, k_range), k)
                dst[x, y] = (*base, a)

    return out


def classify(im: Image.Image) -> tuple[int, int, int, int]:
    """Count pixels per category for the report."""
    px = im.load()
    w, h = im.size
    contour = graphite = emerald = transparent = 0
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 8:
                transparent += 1
                continue
            if is_contour(px, w, h, x, y):
                contour += 1
            elif g > r + 8:
                emerald += 1
            else:
                graphite += 1
    return contour, graphite, emerald, transparent


def build_targets() -> list[tuple[str, str]]:
    targets: list[tuple[str, str]] = []

    for folder in SLOT_DIRS:
        for png in sorted((ROOT / folder).glob("*.png")):
            targets.append((str(png.relative_to(ROOT)).replace("\\", "/"), "slot"))

    for rel in FILLED:
        targets.append((rel, "filled"))

    for rel in TINT:
        targets.append((rel, "tint"))

    return targets


def make_preview(out_path: Path) -> None:
    names = [
        "hand_l", "hand_r", "pocket", "belt", "back", "id",
        "head", "glasses", "mask", "ears", "neck", "uniform",
        "suit", "gloves", "shoes", "toggle",
    ]
    scale, gap = 4, 4
    cell = 32 * scale
    cols = 8
    rows = (len(names) + cols - 1) // cols
    sheet = Image.new(
        "RGBA",
        (cols * (cell + gap) + gap, rows * (cell + gap) + gap),
        (0x0B, 0x0D, 0x0F, 255),
    )

    for i, name in enumerate(names):
        path = ROOT / f"Resources/Textures/Interface/Default/Slots/{name}.png"
        if not path.exists():
            continue
        tile = Image.open(path).convert("RGBA").resize((cell, cell), Image.NEAREST)
        x = gap + (i % cols) * (cell + gap)
        y = gap + (i // cols) * (cell + gap)
        sheet.alpha_composite(tile, (x, y))

    sheet.save(out_path)
    print(f"preview: {out_path}")


def main() -> int:
    args = sys.argv[1:]
    preview = None
    if "--preview" in args:
        preview = Path(args[args.index("--preview") + 1])

    targets = build_targets()
    if not targets:
        print("no slot textures found")
        return 1

    for rel, mode in targets:
        source = read_source(rel)
        result = recolor(source, mode)
        result.save(ROOT / rel)

        contour, graphite, emerald, transparent = classify(result)
        print(
            f"{rel:68s} {mode:6s} frame={contour:4d} "
            f"graphite={graphite:4d} emerald={emerald:4d} clear={transparent:4d}"
        )

    print(f"recolored: {len(targets)} files")

    if preview is not None:
        make_preview(preview)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
