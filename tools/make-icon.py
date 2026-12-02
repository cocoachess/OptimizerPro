#!/usr/bin/env python3
"""Draws the OptimizerPro mark and writes the Windows icon.

The mark is a cog cut by a lightning bolt: an outlined eight-tooth gear drawn in
ink, with a paper-coloured gap around a bolt running through it, so the bolt
reads as punching through the gear at every size. Everything is rasterised from
geometry rather than scaled from artwork, so the points stay sharp.

Usage:  python3 tools/make-icon.py
Output: src/OptimizerPro.App/Assets/app.ico, docs/logo.png
"""

import math
import os
import struct
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SIZE = 1024

PAPER = (243, 241, 233)   # #F3F1E9, the warm paper of the light theme
INK = (23, 25, 27)        # #17191B, the near-black the interface prints in

GEAR_RADIUS = 0.285       # fraction of the canvas, measured on the centreline
GEAR_STROKE = 0.031       # full stroke width, same units
TEETH = 8
TOOTH_HEIGHT = 0.115      # lobe amplitude as a fraction of the radius
TOOTH_SHARP = 2.4         # how flat the teeth are: higher is squarer

# The bolt: a Z-shaped run from above the gear to below it.
BOLT = ((0.590, 0.142), (0.372, 0.548), (0.560, 0.548), (0.402, 0.858))
BOLT_WIDTH = 0.065
BOLT_GAP = 0.027          # paper gap between bolt and the gear outline


def gear_distance(px, py, limit):
    """Signed distance in pixels from a pixel to the gear's centreline.

    Points far from the outline return their plain radial difference; the slope
    correction below is only meaningful close to the band and would otherwise
    collapse to zero around the centre of the canvas."""
    dx, dy = px - 0.5 * SIZE, py - 0.5 * SIZE
    rho = math.hypot(dx, dy)
    if rho < 1e-6:
        return -GEAR_RADIUS * SIZE

    theta = math.atan2(dy, dx)
    radius = centreline(theta)
    delta = rho - radius
    if abs(delta) > limit:
        return delta

    # Slope of the centreline, so the stroke keeps an even width on the flanks.
    step = 1e-3
    slope = (centreline(theta + step) - centreline(theta - step)) / (2 * step)
    return delta / math.sqrt(1 + (slope / rho) ** 2)


def centreline(theta):
    k = math.cos(TEETH * theta)
    lobe = math.tanh(TOOTH_SHARP * k) / math.tanh(TOOTH_SHARP)
    return GEAR_RADIUS * SIZE * (1 + TOOTH_HEIGHT * lobe)


def gear_stroke(width):
    """Mask of the gear outline, `width` pixels thick."""
    mask = bytearray(SIZE * SIZE)
    half = width / 2
    limit = SIZE * 0.5
    for y in range(SIZE):
        py = y + 0.5
        row = y * SIZE
        for x in range(SIZE):
            px = x + 0.5
            if abs(px - 0.5 * SIZE) > limit or abs(py - 0.5 * SIZE) > limit:
                continue
            if abs(gear_distance(px, py, half * 4)) <= half:
                mask[row + x] = 1
    return mask


def bolt_pieces(width):
    """The bolt as simple, non-overlapping convex pieces: one quad per segment,
    a round join at each bend and a pointed cap at each end. Building it from
    separate convex shapes keeps the sharp zigzag from self-intersecting."""
    points = [(x * SIZE, y * SIZE) for x, y in BOLT]
    half = width / 2

    directions = []
    for (x0, y0), (x1, y1) in zip(points, points[1:]):
        length = math.hypot(x1 - x0, y1 - y0)
        directions.append(((x1 - x0) / length, (y1 - y0) / length))

    pieces = []
    for (x0, y0), (x1, y1), (dx, dy) in zip(points, points[1:], directions):
        nx, ny = -dy * half, dx * half
        pieces.append([(x0 + nx, y0 + ny), (x1 + nx, y1 + ny),
                       (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)])

    for index in range(1, len(points) - 1):
        px, py = points[index]
        pieces.append([(px + half * math.cos(a * math.tau / 20),
                        py + half * math.sin(a * math.tau / 20)) for a in range(20)])

    reach = half * 0.6
    for (px, py), (dx, dy), sign in ((points[0], directions[0], -1),
                                     (points[-1], directions[-1], 1)):
        nx, ny = -dy * half, dx * half
        tip = (px + sign * dx * reach, py + sign * dy * reach)
        pieces.append([(px + nx, py + ny), tip, (px - nx, py - ny)])

    return pieces


def fill(polygon):
    """Scanline fill of a polygon into a SIZE x SIZE byte mask."""
    mask = bytearray(SIZE * SIZE)
    edges = list(zip(polygon, polygon[1:] + polygon[:1]))

    for y in range(SIZE):
        scan = y + 0.5
        crossings = []
        for (x0, y0), (x1, y1) in edges:
            if y0 == y1:
                continue
            if (y0 <= scan < y1) or (y1 <= scan < y0):
                crossings.append(x0 + (scan - y0) * (x1 - x0) / (y1 - y0))

        if not crossings:
            continue

        crossings.sort()
        row = y * SIZE
        for start, end in zip(crossings[0::2], crossings[1::2]):
            x0 = max(0, int(round(start)))
            x1 = min(SIZE, int(round(end)))
            if x1 > x0:
                mask[row + x0:row + x1] = b"\x01" * (x1 - x0)

    return mask


def bolt_mask(width):
    mask = bytearray(SIZE * SIZE)
    for piece in bolt_pieces(width):
        shape = fill(piece)
        for index, value in enumerate(shape):
            if value:
                mask[index] = 1
    return mask


def build(stroke_scale, bolt_scale, gap_scale=1.0):
    """Ink mask: the gear, with a paper gap and the bolt punched through it."""
    outline = gear_stroke(GEAR_STROKE * stroke_scale * SIZE)
    bolt = bolt_mask(BOLT_WIDTH * bolt_scale * SIZE)
    gap = bolt_mask((BOLT_WIDTH * bolt_scale + 2 * BOLT_GAP * gap_scale) * SIZE)

    out = bytearray(SIZE * SIZE)
    for index, value in enumerate(outline):
        if value and not gap[index]:
            out[index] = 1
    for index, value in enumerate(bolt):
        if value:
            out[index] = 1
    return out


# Compact sizes get a heavier stroke and bolt so they survive at 16 and 32 px.
FULL = build(1.0, 1.0)
COMPACT = build(1.55, 1.2, 1.1)
TINY = build(1.45, 1.35, 2.1)


def render(size, mask):
    """Downsamples a mask to `size`, returning rows of (r, g, b)."""
    step = SIZE / size
    rows = []
    for y in range(size):
        y0 = int(y * step)
        y1 = max(y0 + 1, int((y + 1) * step))
        row = []
        for x in range(size):
            x0 = int(x * step)
            x1 = max(x0 + 1, int((x + 1) * step))

            ink = 0
            for sy in range(y0, y1):
                ink += sum(mask[sy * SIZE + x0: sy * SIZE + x1])
            total = (x1 - x0) * (y1 - y0)

            if ink:
                t = min(1.0, ink / total)
                row.append(tuple(round(PAPER[i] + (INK[i] - PAPER[i]) * t) for i in range(3)))
            else:
                row.append(PAPER)
        rows.append(row)
    return rows


def render_crisp(size, mask):
    """Same downsample, but snapped to ink or paper.

    At 16 px the gear stroke is thinner than a pixel, so an averaged render
    fades to grey mush; snapping the coverage keeps the outline readable."""
    step = SIZE / size
    rows = []
    for y in range(size):
        y0 = int(y * step)
        y1 = max(y0 + 1, int((y + 1) * step))
        row = []
        for x in range(size):
            x0 = int(x * step)
            x1 = max(x0 + 1, int((x + 1) * step))
            ink = 0
            for sy in range(y0, y1):
                ink += sum(mask[sy * SIZE + x0: sy * SIZE + x1])
            total = (x1 - x0) * (y1 - y0)
            row.append(INK if ink / total >= 0.45 else PAPER)
        rows.append(row)
    return rows


def image(size):
    if size <= 16:
        return render_crisp(size, TINY)
    return render(size, COMPACT if size <= 32 else FULL)


def png_bytes(rows):
    height, width = len(rows), len(rows[0])
    raw = b"".join(b"\x00" + b"".join(bytes(px) for px in row) for row in rows)

    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    header = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n"
            + chunk(b"IHDR", header)
            + chunk(b"IDAT", zlib.compress(raw, 9))
            + chunk(b"IEND", b""))


def bmp_entry(rows):
    """A 32-bit bottom-up DIB with an all-transparent AND mask, as ICO expects."""
    height, width = len(rows), len(rows[0])
    pixels = bytearray()
    for row in reversed(rows):
        for (r, g, b) in row:
            pixels += bytes((b, g, r, 255))

    mask_row = ((width + 31) // 32) * 4
    bits = bytes(mask_row * height)

    header = struct.pack("<IiiHHIIiiII", 40, width, height * 2, 1, 32, 0, len(pixels), 0, 0, 0, 0)
    return header + bytes(pixels) + bits


def ico_bytes(entries):
    """entries: list of (size, payload)."""
    out = struct.pack("<HHH", 0, 1, len(entries))
    offset = 6 + 16 * len(entries)
    body = b""
    for size, payload in entries:
        dimension = 0 if size >= 256 else size
        out += struct.pack("<BBBBHHII", dimension, dimension, 0, 0, 1, 32, len(payload), offset)
        offset += len(payload)
        body += payload
    return out + body


def main():
    assets = os.path.join(ROOT, "src", "OptimizerPro.App", "Assets")
    docs = os.path.join(ROOT, "docs")
    os.makedirs(assets, exist_ok=True)
    os.makedirs(docs, exist_ok=True)

    entries = [(256, png_bytes(image(256)))]
    for size in (48, 32, 16):
        entries.append((size, bmp_entry(image(size))))

    ico_path = os.path.join(assets, "app.ico")
    with open(ico_path, "wb") as handle:
        handle.write(ico_bytes(entries))

    logo_path = os.path.join(docs, "logo.png")
    with open(logo_path, "wb") as handle:
        handle.write(png_bytes(image(512)))

    print(f"wrote {ico_path} ({os.path.getsize(ico_path)} bytes)")
    print(f"wrote {logo_path} ({os.path.getsize(logo_path)} bytes)")


if __name__ == "__main__":
    main()
