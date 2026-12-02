#!/usr/bin/env python3
"""Turns the supplied logo artwork into the Windows icon, unchanged.

The artwork is used exactly as delivered: this script only finds the mark in
the image, centres it on a square of the artwork's own background colour and
resamples it. Nothing is redrawn, recoloured or re-lit. It is deliberately
dependency-free (no Pillow, no ImageMagick), so the icon can be regenerated
from the source file on any machine.

Usage:  python3 tools/logo-to-icon.py [source.png]
Source: docs/logo-source.png by default
Output: src/OptimizerPro.App/Assets/app.ico
"""

import os
import struct
import sys
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_SOURCE = os.path.join(ROOT, "docs", "logo-source.png")
ICON = os.path.join(ROOT, "src", "OptimizerPro.App", "Assets", "app.ico")

CROP_MARGIN = 0.16      # breathing room around the mark, as a share of its long side
BACKGROUND_TOLERANCE = 26


def decode_png(path):
    """Minimal PNG reader: 8-bit grey, RGB, grey+alpha, RGBA and palette."""
    data = open(path, "rb").read()
    if not data.startswith(b"\x89PNG\r\n\x1a\n"):
        raise SystemExit(f"{path} is not a PNG file")

    pos, header, idat, palette, alpha = 8, None, b"", None, None
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        tag = data[pos + 4:pos + 8]
        body = data[pos + 8:pos + 8 + length]
        pos += 12 + length

        if tag == b"IHDR":
            header = struct.unpack(">IIBBBBB", body)
        elif tag == b"IDAT":
            idat += body
        elif tag == b"PLTE":
            palette = body
        elif tag == b"tRNS":
            alpha = body
        elif tag == b"IEND":
            break

    width, height, depth, colour, compression, filtering, interlace = header
    if depth != 8 or interlace != 0 or compression != 0 or filtering != 0:
        raise SystemExit("only 8-bit, non-interlaced PNG files are supported")

    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[colour]
    raw = zlib.decompress(idat)
    stride = width * channels
    rows, previous = [], bytearray(stride)
    step = stride + 1
    for y in range(height):
        start = y * step
        method = raw[start]
        line = bytearray(raw[start + 1:start + step])
        if method == 1:
            for i in range(channels, stride):
                line[i] = (line[i] + line[i - channels]) & 0xFF
        elif method == 2:
            for i in range(stride):
                line[i] = (line[i] + previous[i]) & 0xFF
        elif method == 3:
            for i in range(stride):
                left = line[i - channels] if i >= channels else 0
                line[i] = (line[i] + ((left + previous[i]) >> 1)) & 0xFF
        elif method == 4:
            for i in range(stride):
                left = line[i - channels] if i >= channels else 0
                up = previous[i]
                corner = previous[i - channels] if i >= channels else 0
                estimate = left + up - corner
                distances = (abs(estimate - left), abs(estimate - up), abs(estimate - corner))
                predictor = (left, up, corner)[distances.index(min(distances))]
                line[i] = (line[i] + predictor) & 0xFF
        elif method != 0:
            raise SystemExit(f"unknown PNG filter {method}")

        previous = line
        rows.append(line)

    pixels = []
    for line in rows:
        out = []
        if colour == 3:
            for x in range(width):
                index = line[x] * 3
                out.append((palette[index], palette[index + 1], palette[index + 2]))
        elif colour == 0:
            out = [(value, value, value) for value in line]
        elif colour == 4:
            out = [(line[x * 2],) * 3 for x in range(width)]
        elif colour == 2:
            out = [tuple(line[x * 3:x * 3 + 3]) for x in range(width)]
        else:
            out = [tuple(line[x * 4:x * 4 + 3]) for x in range(width)]
        pixels.append(out)

    return pixels


def background(pixels):
    """The most common corner colour; the artwork sits on a flat field."""
    height, width = len(pixels), len(pixels[0])
    corners = [pixels[0][0], pixels[0][width - 1], pixels[height - 1][0], pixels[height - 1][width - 1]]
    return max(set(corners), key=corners.count)


def ink_bounds(pixels, field):
    height, width = len(pixels), len(pixels[0])
    left, top, right, bottom = width, height, -1, -1
    for y in range(height):
        row = pixels[y]
        for x in range(width):
            r, g, b = row[x]
            if (abs(r - field[0]) > BACKGROUND_TOLERANCE
                    or abs(g - field[1]) > BACKGROUND_TOLERANCE
                    or abs(b - field[2]) > BACKGROUND_TOLERANCE):
                left, right = min(left, x), max(right, x)
                top, bottom = min(top, y), max(bottom, y)
    if right < 0:
        raise SystemExit("no mark found in the artwork: every pixel matches the background")
    return left, top, right + 1, bottom + 1


def square_crop(pixels, field, bounds):
    """The mark, centred on a square of the artwork's own colour."""
    left, top, right, bottom = bounds
    size = max(right - left, bottom - top)
    size += int(size * CROP_MARGIN)
    centre_x, centre_y = (left + right) / 2, (top + bottom) / 2
    x0 = int(round(centre_x - size / 2))
    y0 = int(round(centre_y - size / 2))

    height, width = len(pixels), len(pixels[0])
    return [[pixels[y][x] if 0 <= y < height and 0 <= x < width else field
             for x in range(x0, x0 + size)] for y in range(y0, y0 + size)]


def resample(pixels, size):
    """Area-average resample: each output pixel is the mean of the source it covers."""
    source = len(pixels)
    scale = source / size
    out = []
    for y in range(size):
        y0, y1 = y * scale, (y + 1) * scale
        rows = range(int(y0), max(int(y0) + 1, int(y1 + 0.999)))
        row = []
        for x in range(size):
            x0, x1 = x * scale, (x + 1) * scale
            columns = range(int(x0), max(int(x0) + 1, int(x1 + 0.999)))
            total = done = 0
            red = green = blue = 0
            for sy in rows:
                for sx in columns:
                    if sy >= source or sx >= source:
                        continue
                    r, g, b = pixels[sy][sx]
                    red += r
                    green += g
                    blue += b
                    done += 1
            row.append((red // done, green // done, blue // done) if done else (0, 0, 0))
            total += done
        out.append(row)
    return out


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
    height, width = len(rows), len(rows[0])
    pixels = bytearray()
    for row in reversed(rows):
        for (r, g, b) in row:
            pixels += bytes((b, g, r, 255))

    mask_row = ((width + 31) // 32) * 4
    header = struct.pack("<IiiHHIIiiII", 40, width, height * 2, 1, 32, 0, len(pixels), 0, 0, 0, 0)
    return header + bytes(pixels) + bytes(mask_row * height)


def ico_bytes(entries):
    out = struct.pack("<HHH", 0, 1, len(entries))
    offset = 6 + 16 * len(entries)
    body = b""
    for size, payload in entries:
        dimension = 0 if size >= 256 else size
        out += struct.pack("<BBBBHHII", dimension, dimension, 0, 0, 1, 32, len(payload), offset)
        offset += len(payload)
        body += payload
    return out + body


def main(argv):
    source = argv[1] if len(argv) > 1 else DEFAULT_SOURCE
    if not os.path.exists(source):
        raise SystemExit(f"logo artwork not found: {source}\n"
                         "Save the supplied PNG there (or pass its path) and run this again.")

    pixels = decode_png(source)
    field = background(pixels)
    bounds = ink_bounds(pixels, field)
    square = square_crop(pixels, field, bounds)
    print(f"{source}: {len(pixels[0])}x{len(pixels)} px, mark {bounds[2] - bounds[0]}x{bounds[3] - bounds[1]} px")

    entries = [(256, png_bytes(resample(square, 256)))]
    for size in (48, 32, 16):
        entries.append((size, bmp_entry(resample(square, size))))

    os.makedirs(os.path.dirname(ICON), exist_ok=True)
    with open(ICON, "wb") as handle:
        handle.write(ico_bytes(entries))
    print(f"wrote {ICON} ({os.path.getsize(ICON)} bytes)")


if __name__ == "__main__":
    main(sys.argv)
