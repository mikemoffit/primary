#!/usr/bin/env python3
"""Draw the app icon and write it as app/Contents/Resources/AppIcon.icns.

The .icns is just a list of PNGs with type tags, so no Mac tools are needed.
Run: python3 scripts/make-icon.py   (needs Pillow)
"""
import io
import pathlib
import struct

from PIL import Image, ImageDraw

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "DeX Display.app" / "Contents" / "Resources" / "AppIcon.icns"


def draw(size: int) -> Image.Image:
    s = size / 1024
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Rounded-square background, deep blue gradient.
    bg = Image.new("RGBA", (size, size))
    for y in range(size):
        t = y / size
        r, g, b = int(20 + 10 * t), int(40 + 60 * t), int(120 + 100 * t)
        ImageDraw.Draw(bg).line([(0, y), (size, y)], fill=(r, g, b, 255))
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        [100 * s, 100 * s, 924 * s, 924 * s], radius=185 * s, fill=255
    )
    img.paste(bg, (0, 0), mask)

    # Monitor showing a desktop with a taskbar.
    d.rounded_rectangle([210 * s, 260 * s, 814 * s, 650 * s], radius=36 * s, fill=(235, 242, 255, 255))
    d.rounded_rectangle([240 * s, 290 * s, 784 * s, 620 * s], radius=18 * s, fill=(40, 90, 200, 255))
    d.rectangle([240 * s, 575 * s, 784 * s, 620 * s], fill=(25, 50, 120, 255))
    for i, x in enumerate((270, 320, 370)):
        d.ellipse([x * s, 585 * s, (x + 26) * s, 611 * s], fill=(200, 220, 255, 255))
    # Two app windows.
    d.rounded_rectangle([280 * s, 320 * s, 520 * s, 500 * s], radius=10 * s, fill=(245, 248, 255, 255))
    d.rounded_rectangle([470 * s, 380 * s, 740 * s, 550 * s], radius=10 * s, fill=(255, 255, 255, 255))
    d.rectangle([280 * s, 320 * s, 520 * s, 345 * s], fill=(120, 170, 255, 255))
    d.rectangle([470 * s, 380 * s, 740 * s, 405 * s], fill=(120, 170, 255, 255))
    # Stand.
    d.polygon([(470 * s, 650 * s), (554 * s, 650 * s), (580 * s, 740 * s), (444 * s, 740 * s)], fill=(235, 242, 255, 255))
    d.rounded_rectangle([370 * s, 730 * s, 654 * s, 770 * s], radius=20 * s, fill=(235, 242, 255, 255))

    # Phone, bottom right.
    d.rounded_rectangle([650 * s, 520 * s, 830 * s, 860 * s], radius=34 * s, fill=(15, 20, 35, 255))
    d.rounded_rectangle([666 * s, 548 * s, 814 * s, 832 * s], radius=20 * s, fill=(90, 150, 255, 255))
    d.ellipse([732 * s, 530 * s, 748 * s, 546 * s], fill=(60, 60, 80, 255))
    return img


def png_bytes(img: Image.Image) -> bytes:
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def main() -> None:
    big = draw(1024)
    entries = [("ic10", 1024), ("ic09", 512), ("ic08", 256), ("ic07", 128), ("ic14", 512), ("ic13", 256)]
    chunks = b""
    for tag, size in entries:
        data = png_bytes(big.resize((size, size), Image.LANCZOS))
        chunks += tag.encode() + struct.pack(">I", len(data) + 8) + data
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_bytes(b"icns" + struct.pack(">I", len(chunks) + 8) + chunks)
    big.resize((256, 256), Image.LANCZOS).save(ROOT / "docs" / "icon.png") if (ROOT / "docs").is_dir() else None
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
