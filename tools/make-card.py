#!/usr/bin/env python3
"""Draws the 1280x640 link-preview card GitHub shows on every share.

Same paper-and-ink palette as the icon, so a link to the repo looks like the
product. Run: python3 tools/make-card.py  ->  docs/social-preview.png
Requires Pillow and a DejaVu font (both present on the build box).
"""

import os
import textwrap

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOGO = os.path.join(ROOT, "docs", "logo.png")
OUT = os.path.join(ROOT, "docs", "social-preview.png")

FONT_DIR = "/workspace/homes/2369f3c46b1c50f917484922/sysroot/root/usr/share/fonts/truetype/dejavu"
FALLBACK = "/usr/share/fonts/truetype/dejavu"

PAPER = (243, 241, 233)
INK = (23, 25, 27)
MUTED = (150, 148, 140)

WIDTH, HEIGHT = 1280, 640


def font(name, size):
    for directory in (FONT_DIR, FALLBACK):
        path = os.path.join(directory, name)
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def main():
    card = Image.new("RGB", (WIDTH, HEIGHT), INK)
    draw = ImageDraw.Draw(card)

    # Paper tile holding the mark, flush with the card's own palette.
    tile = 296
    tile_x, tile_y = 88, (HEIGHT - tile) // 2
    radius = 26
    draw.rounded_rectangle(
        [tile_x - 14, tile_y - 14, tile_x + tile + 14, tile_y + tile + 14],
        radius=radius, fill=PAPER,
    )
    logo = Image.open(LOGO).convert("RGB").resize((tile, tile), Image.LANCZOS)
    card.paste(logo, (tile_x, tile_y))

    text_x = tile_x + tile + 92
    draw.text((text_x, 150), "OptimizerPro", font=font("DejaVuSans-Bold.ttf", 92), fill=PAPER)

    draw.text((text_x + 4, 268), "A Windows 11 optimiser you can audit.",
              font=font("DejaVuSans.ttf", 36), fill=(214, 211, 202))

    body = textwrap.wrap(
        "It shows exactly what it will clean, disable or remove before it "
        "touches anything — and can undo it.",
        width=52,
    )
    draw.multiline_text((text_x + 4, 336), "\n".join(body), font=font("DejaVuSans.ttf", 28),
                        fill=MUTED, spacing=14)

    draw.line([(text_x + 6, 448), (text_x + 70, 448)], fill=PAPER, width=3)
    draw.text((text_x + 4, 470), "reversible  ·  no telemetry  ·  single file",
              font=font("DejaVuSans.ttf", 26), fill=(190, 187, 178))

    draw.text((text_x + 4, 524), "github.com/cocoachess/OptimizerPro",
              font=font("DejaVuSans-Bold.ttf", 26), fill=PAPER)

    card.save(OUT, optimize=True)
    print(f"wrote {OUT} ({os.path.getsize(OUT)} bytes)")


if __name__ == "__main__":
    main()
