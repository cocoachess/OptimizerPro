#!/usr/bin/env python3
"""Build docs/how-it-works.gif from the headless renders in docs/.

Every frame is a real capture of the application taken by
tests/OptimizerPro.App.Headless (one PNG per page), not a mock-up. This script
only adds the caption strip and the timing, so the demo can be regenerated
whenever the interface changes:

    dotnet run --project tests/OptimizerPro.App.Headless -- artifacts
    cp artifacts/*.png docs/          # keep the page names
    python3 tools/make-demo-gif.py

Requires Pillow, and a monospace TrueType font for the captions.
"""

from __future__ import annotations

import os
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
OUTPUT = DOCS / "how-it-works.gif"

WIDTH = 960
CAPTION_HEIGHT = 54
FRAME_MS = 1900
TITLE_MS = 2400

INK = (10, 11, 10)
PAPER = (243, 241, 233)
GREEN = (29, 107, 66)

# (file, caption) in the order a new user meets the app.
STEPS = [
    ("dashboard.png", "01  see what is actually reclaimable on this pc"),
    ("junk.png", "02  twelve categories, sized, every path named first"),
    ("debloat.png", "03  preinstalled apps by publisher and risk"),
    ("startup.png", "04  startup entries switched off, never deleted"),
    ("performance.png", "05  optional services and tasks, windows protected"),
    ("storage.png", "06  folder sizes, largest files, trim or defrag"),
    ("history.png", "07  every change journalled, undo from here"),
    ("settings.png", "08  theme, policy, restore point, shortcut"),
]

FONT_CANDIDATES = [
    os.environ.get("DEMO_FONT", ""),
    "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
    "/workspace/homes/2369f3c46b1c50f917484922/sysroot/root/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    "/System/Library/Fonts/Menlo.ttc",
    "C:/Windows/Fonts/consola.ttf",
]


def load_font(size: int) -> ImageFont.FreeTypeFont:
    for path in FONT_CANDIDATES:
        if path and Path(path).is_file():
            return ImageFont.truetype(path, size)
    sys.exit("make-demo-gif: no monospace font found; set DEMO_FONT to a .ttf path")


def frame_for(name: str, caption: str, font: ImageFont.FreeTypeFont) -> Image.Image:
    source = Image.open(DOCS / name).convert("RGB")
    height = round(source.height * WIDTH / source.width)
    page = source.resize((WIDTH, height), Image.LANCZOS)

    canvas = Image.new("RGB", (WIDTH, height + CAPTION_HEIGHT), INK)
    canvas.paste(page, (0, 0))

    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, height, WIDTH, height + CAPTION_HEIGHT], fill=INK)
    draw.rectangle([0, height, WIDTH, height + 2], fill=GREEN)
    draw.text((24, height + 17), caption, font=font, fill=PAPER)
    return canvas


def canvas_height() -> int:
    source = Image.open(DOCS / STEPS[0][0])
    return round(source.height * WIDTH / source.width) + CAPTION_HEIGHT


def title_card(font_big: ImageFont.FreeTypeFont, font_small: ImageFont.FreeTypeFont) -> Image.Image:
    height = canvas_height()
    canvas = Image.new("RGB", (WIDTH, height), INK)
    logo = Image.open(DOCS / "logo.png").convert("RGBA")
    logo.thumbnail((132, 132), Image.LANCZOS)
    canvas.paste(logo, ((WIDTH - logo.width) // 2, height // 2 - 150), logo)

    draw = ImageDraw.Draw(canvas)
    word = "OptimizerPro"
    draw.text(((WIDTH - draw.textlength(word, font=font_big)) / 2, height // 2 + 5), word, font=font_big, fill=PAPER)
    line = "how it works  -  every frame is the real app"
    draw.text(((WIDTH - draw.textlength(line, font=font_small)) / 2, height // 2 + 72), line, font=font_small, fill=GREEN)
    return canvas


def main() -> None:
    font = load_font(21)
    frames = [title_card(load_font(46), load_font(19))]
    frames += [frame_for(name, caption, font) for name, caption in STEPS]

    durations = [TITLE_MS] + [FRAME_MS] * len(STEPS)

    palette = [frame.convert("P", palette=Image.ADAPTIVE, colors=64) for frame in frames]
    palette[0].save(
        OUTPUT,
        save_all=True,
        append_images=palette[1:],
        duration=durations,
        loop=0,
        optimize=True,
        disposal=2,
    )
    size = OUTPUT.stat().st_size
    print(f"wrote {OUTPUT.relative_to(ROOT)}  {size / 1024:.0f} KB  {len(frames)} frames")


if __name__ == "__main__":
    main()
