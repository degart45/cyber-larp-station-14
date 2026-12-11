#!/usr/bin/env python3
"""Generate every texture used by the CyberLarp cyberware foundation.

Outputs (all paths relative to the repository root):
  Resources/Textures/Interface/Cyber/cyberware/alert_body_{green,yellow,red}.png
  Resources/Textures/Interface/Cyber/cyberware/body_silhouette.png
  Resources/Textures/Objects/Misc/cyberware.rsi/       (meta.json, implant_civ.png, implant_mil.png)
  Resources/Textures/Structures/Machines/cyberware.rsi/(meta.json, autodoc.png, ripperdoc.png)

The humanoid silhouette is derived from the stock SS14 target doll
(Resources/Textures/Interface/target-doll.svg.192dpi.png), so the proportions
match the game. The script is idempotent: it overwrites its own output and never
touches other files.
Run: python Tools/cyberware_assets.py
"""

from __future__ import annotations

import json
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
TEX = ROOT / "Resources" / "Textures"

EMERALD = (0, 255, 157, 255)
YELLOW = (252, 238, 9, 255)
RED = (255, 59, 48, 255)

# Pixel-art palette shared by the machines and the chips.
OUTLINE = (10, 13, 15, 255)
METAL_DARK = (35, 42, 47, 255)
METAL = (51, 60, 66, 255)
METAL_LIGHT = (74, 86, 94, 255)
SCREEN_BG = (7, 16, 13, 255)
EMERALD_DIM = (11, 122, 82, 255)
RED_DIM = (122, 26, 22, 255)
GOLD = (201, 162, 39, 255)
BOARD = (20, 32, 27, 255)


def _doll_mask() -> Image.Image:
    """Alpha mask of the stock SS14 target doll, cropped to its bounds."""
    src = Image.open(TEX / "Interface" / "target-doll.svg.192dpi.png").convert("RGBA")
    alpha = src.getchannel("A").point(lambda v: 255 if v > 128 else 0)
    bbox = alpha.getbbox()
    if bbox is None:
        raise RuntimeError("target-doll.png has no opaque pixels")
    return alpha.crop(bbox)


def _fit(mask: Image.Image, height: int) -> Image.Image:
    width = max(1, round(mask.width * height / mask.height))
    return mask.resize((width, height), Image.Resampling.LANCZOS).point(
        lambda v: 255 if v > 110 else 0
    )


def _tinted(mask: Image.Image, color: tuple[int, int, int, int]) -> Image.Image:
    layer = Image.new("RGBA", mask.size, color)
    alpha = mask.point(lambda v: v * color[3] // 255)
    layer.putalpha(alpha)
    return layer


def save_alert_icons() -> None:
    out = TEX / "Interface" / "Cyber" / "cyberware"
    out.mkdir(parents=True, exist_ok=True)

    mask = _fit(_doll_mask(), 30)

    for name, color in (("green", EMERALD), ("yellow", YELLOW), ("red", RED)):
        icon = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
        body = _tinted(mask, color)
        icon.alpha_composite(body, ((32 - mask.width) // 2, 1))
        icon.save(out / f"alert_body_{name}.png")


def save_silhouette() -> None:
    out = TEX / "Interface" / "Cyber" / "cyberware"
    out.mkdir(parents=True, exist_ok=True)

    size = (240, 440)
    mask = _fit(_doll_mask(), 424)
    canvas = Image.new("L", size, 0)
    canvas.paste(mask, ((size[0] - mask.width) // 2, (size[1] - mask.height) // 2))

    img = Image.new("RGBA", size, (0, 0, 0, 0))

    # Faint body fill so the figure reads as a mass, not a wire.
    img.alpha_composite(_tinted(canvas, (0, 255, 157, 30)))

    # Tech grid, clipped to the body.
    grid = Image.new("RGBA", size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(grid)
    for x in range(0, size[0], 20):
        gd.line([(x, 0), (x, size[1])], fill=(0, 255, 157, 38))
    for y in range(0, size[1], 20):
        gd.line([(0, y), (size[0], y)], fill=(0, 255, 157, 38))
    grid.putalpha(Image.composite(grid.getchannel("A"), Image.new("L", size, 0), canvas))
    img.alpha_composite(grid)

    # Scanlines.
    scan = Image.new("RGBA", size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(scan)
    for y in range(0, size[1], 4):
        sd.line([(0, y), (size[0], y)], fill=(0, 255, 157, 16))
    scan.putalpha(Image.composite(scan.getchannel("A"), Image.new("L", size, 0), canvas))
    img.alpha_composite(scan)

    # Emerald outline: the mask minus a one pixel erosion.
    inner = canvas.filter(ImageFilter.MinFilter(3))
    outline = ImageChops.subtract(canvas, inner)
    img.alpha_composite(_tinted(outline, (0, 255, 157, 235)))

    img.save(out / "body_silhouette.png")


def save_solid_panel() -> None:
    """Opaque copy of the window frame so chat and floor objects cannot show through."""
    out = TEX / "Interface" / "Cyber" / "panel_frame_solid.png"
    src = Image.open(TEX / "Interface" / "Cyber" / "panel_frame.png").convert("RGBA")
    bg = Image.new("RGBA", src.size, (11, 13, 15, 255))
    solid = Image.alpha_composite(bg, src)

    # Keep the chamfered corners transparent; make everything else fully opaque.
    corners = src.getchannel("A").point(lambda v: 255 if v < 40 else 0)
    solid.putalpha(ImageChops.subtract(Image.new("L", src.size, 255), corners))
    solid.save(out)


def draw_implant(military: bool) -> Image.Image:
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    accent = RED if military else EMERALD
    accent_dim = RED_DIM if military else EMERALD_DIM

    # Gold edge contacts.
    for y in (7, 11, 15, 19, 23):
        d.rectangle([5, y, 7, y + 1], fill=GOLD)
        d.rectangle([24, y, 26, y + 1], fill=GOLD)

    # Board.
    d.rounded_rectangle([7, 3, 24, 28], radius=2, fill=BOARD, outline=OUTLINE)

    # Traces from the core to the contacts.
    for y in (7, 11, 15, 19, 23):
        d.line([(8, y), (11, y)], fill=accent_dim)
        d.line([(20, y), (23, y)], fill=accent_dim)

    # Core die.
    d.rectangle([12, 10, 19, 21], fill=accent_dim, outline=OUTLINE)
    d.rectangle([13, 11, 18, 20], fill=accent)
    d.rectangle([15, 13, 16, 18], fill=SCREEN_BG)

    # Notch and a tier stripe.
    d.rectangle([14, 3, 17, 4], fill=OUTLINE)
    d.line([(9, 26), (22, 26)], fill=accent)

    return img


def save_implant_rsi() -> None:
    out = TEX / "Objects" / "Misc" / "cyberware.rsi"
    out.mkdir(parents=True, exist_ok=True)
    draw_implant(False).save(out / "implant_civ.png")
    draw_implant(True).save(out / "implant_mil.png")
    meta = {
        "version": 1,
        "license": "CC-BY-SA-3.0",
        "copyright": "CyberLarp",
        "size": {"x": 32, "y": 32},
        "states": [
            {"name": "implant_civ"},
            {"name": "implant_mil"},
        ],
    }
    (out / "meta.json").write_text(json.dumps(meta, indent=4) + "\n", encoding="utf-8")


def draw_machine(military: bool) -> Image.Image:
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    accent = RED if military else EMERALD
    accent_dim = RED_DIM if military else EMERALD_DIM

    # Chassis.
    d.rounded_rectangle([2, 2, 29, 29], radius=2, fill=METAL_DARK, outline=OUTLINE)
    d.rectangle([3, 3, 28, 28], fill=METAL)
    d.line([(4, 3), (27, 3)], fill=METAL_LIGHT)
    d.line([(3, 4), (3, 27)], fill=METAL_LIGHT)

    # Screen.
    d.rectangle([5, 5, 26, 12], fill=SCREEN_BG, outline=accent_dim)
    if military:
        d.line([(7, 10), (10, 7), (13, 10), (16, 7), (19, 10), (24, 8)], fill=accent)
    else:
        d.line([(7, 9), (10, 9), (12, 6), (14, 11), (16, 8), (24, 8)], fill=accent)

    # Patient cradle.
    d.rectangle([4, 15, 27, 21], fill=METAL_LIGHT, outline=OUTLINE)
    for x in range(6, 27, 4):
        d.line([(x, 17), (x, 19)], fill=METAL_DARK)

    # Lower control panel.
    d.rectangle([5, 23, 26, 28], fill=METAL_DARK, outline=OUTLINE)
    d.rectangle([7, 25, 9, 26], fill=accent)
    d.rectangle([11, 25, 13, 26], fill=accent_dim)
    for x in range(16, 26, 2):
        d.line([(x, 25), (x, 26)], fill=METAL_LIGHT)

    # Tool arm.
    if military:
        d.rectangle([23, 13, 26, 15], fill=METAL_LIGHT, outline=OUTLINE)
        d.line([(24, 15), (24, 22)], fill=METAL_LIGHT)
        d.rectangle([23, 22, 25, 23], fill=accent)
    else:
        d.rectangle([23, 13, 26, 15], fill=METAL_LIGHT, outline=OUTLINE)
        d.line([(24, 15), (24, 21)], fill=METAL_LIGHT)
        d.rectangle([23, 21, 25, 22], fill=accent)

    return img


def save_machine_rsi() -> None:
    out = TEX / "Structures" / "Machines" / "cyberware.rsi"
    out.mkdir(parents=True, exist_ok=True)
    draw_machine(False).save(out / "autodoc.png")
    draw_machine(True).save(out / "ripperdoc.png")
    meta = {
        "version": 1,
        "license": "CC-BY-SA-3.0",
        "copyright": "CyberLarp",
        "size": {"x": 32, "y": 32},
        "states": [
            {"name": "autodoc"},
            {"name": "ripperdoc"},
        ],
    }
    (out / "meta.json").write_text(json.dumps(meta, indent=4) + "\n", encoding="utf-8")


def main() -> None:
    save_alert_icons()
    save_silhouette()
    save_solid_panel()
    save_implant_rsi()
    save_machine_rsi()
    print("Cyberware textures generated.")


if __name__ == "__main__":
    main()
