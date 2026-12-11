#!/usr/bin/env python3
"""
Cyber Larp Station 14 - main menu UI texture generator.

Draws every PNG the cyberpunk main menu needs, using Pillow only.
All textures are rendered at SS=4x and downsampled with LANCZOS for clean
anti-aliased edges and 1px neon lines.

Output: Resources/Textures/Interface/Cyber/
"""

from __future__ import annotations

import os
import sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SS = 4  # supersampling factor

# ---------------------------------------------------------------- palette
BG          = (11, 13, 15)       # #0B0D0F
PANEL       = (18, 22, 25)       # #121619
PANEL_HI    = (24, 32, 29)
ACCENT      = (0, 255, 157)      # #00FF9D
ACCENT_DIM  = (16, 185, 129)     # #10B981
ACCENT_DARK = (7, 61, 45)
DANGER      = (255, 59, 48)      # #FF3B30
DANGER_DARK = (61, 14, 11)
MUTED       = (58, 68, 72)       # disabled border
TEXT        = (226, 236, 233)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Resources", "Textures", "Interface", "Cyber")
FONT_DIR = os.path.join(ROOT, "Resources", "Fonts", "RobotoMono")


def canvas(w: int, h: int) -> Image.Image:
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def finish(img: Image.Image, size: tuple[int, int]) -> Image.Image:
    return img.resize(size, Image.LANCZOS)


def chamfer(w: float, h: float, c: float, inset: float = 0.0) -> list[tuple[float, float]]:
    """Chamfered rectangle outline, clockwise from top-left, inset by `inset`."""
    x0, y0, x1, y1 = inset, inset, w - inset, h - inset
    ci = max(c - inset * 0.4, 0.0)
    return [
        (x0 + ci, y0), (x1 - ci, y0),
        (x1, y0 + ci), (x1, y1 - ci),
        (x1 - ci, y1), (x0 + ci, y1),
        (x0, y1 - ci), (x0, y0 + ci),
    ]


def scale(pts, k: float):
    return [(x * k, y * k) for x, y in pts]


def frame(w, h, *, border, fill=None, fill_alpha=0, cham=10, thick=1.5,
          inner=None):
    """One chamfered frame: optional fill, 1-2px border, optional inner hairline."""
    img = canvas(w, h)
    d = ImageDraw.Draw(img)
    W, H, C, T = w * SS, h * SS, cham * SS, thick * SS

    if fill is not None:
        d.polygon(scale(chamfer(W, H, C), 1), fill=fill + (fill_alpha,))

    d.polygon(scale(chamfer(W, H, C), 1), outline=border + (255,), width=int(T))

    if inner is not None:
        d.polygon(scale(chamfer(W, H, C, 4 * SS), 1), outline=inner + (90,), width=int(0.75 * SS))

    return finish(img, (w, h))


def glow(img: Image.Image, radius: float, strength: float = 1.0) -> Image.Image:
    """Soft neon bloom around the opaque parts of an image."""
    mask = img.getchannel("A").filter(ImageFilter.GaussianBlur(radius * SS))
    bloom = Image.new("RGBA", img.size, (0, 0, 0, 0))
    solid = Image.new("RGBA", img.size, (0, 255, 157, 255))
    solid.putalpha(mask.point(lambda v: int(v * strength)))
    bloom = Image.composite(solid, bloom, solid.getchannel("A"))
    return Image.alpha_composite(bloom, img)


def save(img: Image.Image, name: str) -> None:
    path = os.path.join(OUT, name)
    img.save(path)
    print(f"  {name:<28} {img.size[0]}x{img.size[1]}  {os.path.getsize(path) / 1024:6.1f} KB")


# ---------------------------------------------------------------- panels
def gen_panels() -> None:
    # Standard framed panel: filled dark body + emerald chamfered frame.
    p = frame(64, 64, border=ACCENT_DIM, fill=PANEL, fill_alpha=235, cham=10,
              thick=1.5, inner=ACCENT_DARK)
    save(glow(p, 1.2, 0.55), "panel_frame.png")

    # Flat panel: transparent body, border only (used for HUD cards/overlays).
    save(frame(64, 64, border=ACCENT_DIM, cham=10, thick=1.25), "panel_frame_flat.png")

    # Danger panel: red frame for the quit / destructive blocks.
    save(frame(64, 64, border=DANGER, cham=10, thick=1.5, inner=DANGER_DARK),
         "panel_frame_danger.png")


# ---------------------------------------------------------------- buttons
def button(size, *, fill, border, cham=7, thick=1.5, accent_bar=True,
           bar_color=None, top_line=None):
    w, h = size
    img = canvas(w, h)
    d = ImageDraw.Draw(img)
    W, H, C, T = w * SS, h * SS, cham * SS, thick * SS

    d.polygon(chamfer(W, H, C), fill=fill[0] + (fill[1],))
    d.polygon(chamfer(W, H, C), outline=border + (255,), width=int(T))

    if accent_bar:
        bc = bar_color or border
        x = 3 * SS
        d.line([(x, 7 * SS), (x, H - 7 * SS)], fill=bc + (255,), width=int(2 * SS))

    if top_line is not None:
        d.line([(cham * SS + 2 * SS, SS), (W - cham * SS - 2 * SS, SS)],
               fill=top_line + (70,), width=int(SS))

    return finish(img, size)


def gen_buttons() -> None:
    S = (96, 40)
    save(glow(button(S, fill=(PANEL, 225), border=ACCENT_DIM), 0.8, 0.35), "btn_normal.png")
    save(glow(button(S, fill=(PANEL_HI, 240), border=ACCENT, top_line=ACCENT), 1.3, 0.6),
         "btn_hover.png")
    save(glow(button(S, fill=(ACCENT_DARK, 235), border=ACCENT, bar_color=ACCENT), 1.0, 0.45),
         "btn_pressed.png")
    save(button(S, fill=((14, 17, 19), 200), border=MUTED, accent_bar=False), "btn_disabled.png")
    save(glow(button(S, fill=(PANEL, 225), border=DANGER, bar_color=DANGER), 0.8, 0.35),
         "btn_danger_normal.png")
    save(glow(button(S, fill=(DANGER_DARK, 240), border=DANGER, bar_color=DANGER,
                     top_line=DANGER), 1.3, 0.6), "btn_danger_hover.png")


# ---------------------------------------------------------------- misc
def gen_separator() -> None:
    w, h = 32, 8
    img = canvas(w, h)
    d = ImageDraw.Draw(img)
    W, H = w * SS, h * SS
    mid = H // 2

    # Faded hairline across the middle: bright in the 9-patch corner regions.
    for x in range(W):
        t = min(x, W - 1 - x) / (10 * SS)
        t = min(t, 1.0)
        a = int(30 + 200 * t)
        d.line([(x, mid), (x, mid)], fill=ACCENT + (a,))

    # Corner ticks.
    for cx in (0, W - 6 * SS):
        d.rectangle([cx, mid - 3 * SS, cx + 6 * SS, mid + 3 * SS], fill=None)
        d.line([(cx + SS // 2, mid - 3 * SS), (cx + SS // 2, mid + 3 * SS)],
               fill=ACCENT + (255,), width=int(SS))

    save(finish(img, (w, h)), "separator.png")


def gen_dots() -> None:
    for name, color, inner in (("dot_online.png", ACCENT, (200, 255, 235)),
                               ("dot_offline.png", DANGER, (255, 190, 185))):
        s = 8
        img = canvas(s, s)
        d = ImageDraw.Draw(img)
        S = s * SS
        d.ellipse([S * 0.18, S * 0.18, S * 0.82, S * 0.82], outline=color + (255,),
                  width=int(SS))
        d.ellipse([S * 0.36, S * 0.36, S * 0.64, S * 0.64], fill=inner + (255,))
        save(glow(finish(img, (s, s)), 0.9, 0.8), name)


def gen_scanlines() -> None:
    # A 64x64 tile keeps the tiled quad count low (~600 at 1080p).
    s = 64
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for y in range(0, s, 4):
        d.line([(0, y), (s - 1, y)], fill=(255, 255, 255, 40))
        d.line([(0, y + 2), (s - 1, y + 2)], fill=(255, 255, 255, 14))
    save(img, "scanlines.png")


def gen_grid() -> None:
    """16x16 tileable micro-grid for dashboard backdrops."""
    img = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (15, 0)], fill=(16, 185, 129, 26))
    d.line([(0, 0), (0, 15)], fill=(16, 185, 129, 26))
    d.point([(8, 8)], fill=(0, 255, 157, 34))
    save(img, "grid_tile.png")


# ---------------------------------------------------------------- logo
def find_font(size: int, bold: bool = True):
    names = (["RobotoMono-Bold.ttf", "RobotoMono-SemiBold.ttf", "RobotoMono-Regular.ttf"]
             if bold else ["RobotoMono-Regular.ttf", "RobotoMono-Bold.ttf"])
    for n in names:
        p = os.path.join(FONT_DIR, n)
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    for n in ("arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(n, size)
        except OSError:
            continue
    return ImageFont.load_default()


def gen_logo() -> None:
    W, H = 512, 128
    big = find_font(int(54 * SS))
    small = find_font(int(12 * SS), bold=False)

    img = canvas(W, H)
    d = ImageDraw.Draw(img)
    S = SS

    # Backdrop plate with chamfered corners.
    d.polygon(scale(chamfer(W * S, H * S, 18 * S), 1), fill=PANEL + (200,))
    d.polygon(scale(chamfer(W * S, H * S, 18 * S), 1),
              outline=ACCENT_DIM + (255,), width=int(1.5 * S))

    # Left accent rail.
    d.rectangle([12 * S, 26 * S, 14 * S, (H - 26) * S], fill=ACCENT + (255,))

    x = 34 * S
    base_y = 24 * S

    # "CYBER" - light, with a chromatic ghost behind it.
    d.text((x + 2 * S, base_y), "CYBER", font=big, fill=ACCENT + (70,))
    d.text((x - 2 * S, base_y), "CYBER", font=big, fill=(80, 200, 190, 45))
    d.text((x, base_y), "CYBER", font=big, fill=TEXT + (255,))

    # "LARP" - neon emerald, offset to the right.
    off = d.textlength("CYBER", font=big)
    lx = x + off + 6 * S
    d.text((lx, base_y), "LARP", font=big, fill=ACCENT + (90,))
    d.text((lx, base_y), "LARP", font=big, fill=ACCENT + (255,))

    # Subtitle + tagline (kept clear of the wordmark's baseline).
    d.text((36 * S, 98 * S), "STATION 14  //  NEURAL LINK READY", font=small,
           fill=ACCENT_DIM + (255,))

    # Right side: corner brackets.
    bx = (W - 42) * S
    d.line([(bx, 30 * S), (bx + 12 * S, 30 * S)], fill=ACCENT + (255,), width=int(2 * S))
    d.line([(bx + 12 * S, 30 * S), (bx + 12 * S, 42 * S)], fill=ACCENT + (255,), width=int(2 * S))
    d.line([(bx, 98 * S), (bx + 12 * S, 98 * S)], fill=ACCENT_DIM + (255,), width=int(2 * S))
    d.line([(bx + 12 * S, 86 * S), (bx + 12 * S, 98 * S)], fill=ACCENT_DIM + (255,), width=int(2 * S))

    out = finish(img, (W, H))
    out = glow(out, 3.0, 0.55)

    # Subtle horizontal glitch band.
    band = out.crop((0, 63, W, 66))
    out.paste(Image.blend(band, Image.new("RGBA", band.size, ACCENT + (140,)), 0.3), (2, 63))

    save(out, "cyberlarp_logo.png")


def main() -> int:
    os.makedirs(OUT, exist_ok=True)
    print(f"Rendering into {OUT}")
    gen_panels()
    gen_buttons()
    gen_separator()
    gen_dots()
    gen_scanlines()
    gen_grid()
    gen_logo()
    print("Done.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
