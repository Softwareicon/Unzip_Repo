"""
Generates the ZIPMASTER brand assets:
  - src/ZipMaster.App/Assets/ZIPMASTER.ico          application icon (16..256 px)
  - src/ZipMaster.App/Assets/ZIPMASTER-Archive.ico  icon for associated archive files
  - src/ZipMaster.App/Assets/Logo.png               256 px logo (splash, about page)
  - src/ZipMaster.App/Assets/LogoMark.png           64 px logo (sidebar)
  - installer/assets/WizardImage*.bmp / WizardSmall*.bmp  Inno Setup wizard artwork

Requires: pip install cairocffi pillow
Usage:    python build/generate_assets.py
"""
import io
import math
import os
import struct

import cairocffi as cairo
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "src", "ZipMaster.App", "Assets")
INSTALLER_ASSETS = os.path.join(ROOT, "installer", "assets")

# Brand palette
GRAD_START = (0x4F / 255, 0x6B / 255, 0xFF / 255)   # electric blue
GRAD_END = (0x7C / 255, 0x3A / 255, 0xED / 255)     # violet
DEEP = (0x1E / 255, 0x1B / 255, 0x4B / 255)          # deep indigo (dark backgrounds)


def rounded_rect(ctx, x, y, w, h, r):
    ctx.new_sub_path()
    ctx.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    ctx.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    ctx.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    ctx.arc(x + r, y + r, r, math.pi, 3 * math.pi / 2)
    ctx.close_path()


def brand_gradient(x0, y0, x1, y1):
    g = cairo.LinearGradient(x0, y0, x1, y1)
    g.add_color_stop_rgb(0, *GRAD_START)
    g.add_color_stop_rgb(1, *GRAD_END)
    return g


def z_path(ctx, s, ox=0.0, oy=0.0):
    """Bold geometric 'Z' occupying the centre of a square of size s."""
    left, right = ox + 0.265 * s, ox + 0.735 * s
    top, bottom = oy + 0.255 * s, oy + 0.745 * s
    bar = 0.125 * s
    ctx.move_to(left, top)
    ctx.line_to(right, top)
    ctx.line_to(right, top + bar)
    ctx.line_to(left + bar * 1.35, bottom - bar)
    ctx.line_to(right, bottom - bar)
    ctx.line_to(right, bottom)
    ctx.line_to(left, bottom)
    ctx.line_to(left, bottom - bar)
    ctx.line_to(right - bar * 1.35, top + bar)
    ctx.line_to(left, top + bar)
    ctx.close_path()


def draw_app_icon(ctx, s, detailed=False, ox=0.0, oy=0.0):
    pad = 0.04 * s if s >= 32 else 0.02 * s
    size = s - 2 * pad
    radius = 0.23 * size
    x, y = ox + pad, oy + pad

    # Base tile with brand gradient
    rounded_rect(ctx, x, y, size, size, radius)
    ctx.set_source(brand_gradient(x, y, x + size, y + size))
    ctx.fill()

    # Soft top highlight for depth
    rounded_rect(ctx, x, y, size, size, radius)
    hl = cairo.LinearGradient(0, y, 0, y + size)
    hl.add_color_stop_rgba(0, 1, 1, 1, 0.18)
    hl.add_color_stop_rgba(0.55, 1, 1, 1, 0.0)
    ctx.set_source(hl)
    ctx.fill()

    # White Z monogram
    z_path(ctx, size, x, y)
    ctx.set_source_rgb(1, 1, 1)
    ctx.fill()

    if detailed:
        # Zipper teeth along the diagonal stroke
        x0, y0 = x + 0.735 * size - 0.125 * size * 0.675, y + 0.255 * size + 0.125 * size
        x1, y1 = x + 0.265 * size + 0.125 * size * 0.675, y + 0.745 * size - 0.125 * size
        teeth = 6
        dx, dy = (x1 - x0), (y1 - y0)
        length = math.hypot(dx, dy)
        nx, ny = -dy / length, dx / length
        tooth_w = 0.034 * size
        tooth_l = 0.05 * size
        for i in range(teeth):
            t = (i + 0.5) / teeth
            cx, cy = x0 + dx * t, y0 + dy * t
            side = 1 if i % 2 == 0 else -1
            ctx.save()
            ctx.translate(cx + nx * side * tooth_l * 0.35, cy + ny * side * tooth_l * 0.35)
            ctx.rotate(math.atan2(dy, dx))
            rounded_rect(ctx, -tooth_w / 2, -tooth_l / 2, tooth_w, tooth_l, tooth_w * 0.3)
            ctx.set_source(brand_gradient(-size / 2, -size / 2, size / 2, size / 2))
            ctx.fill()
            ctx.restore()

        # Zipper pull tab hanging from the top bar
        tab_w, tab_h = 0.085 * size, 0.15 * size
        tx, ty = x + 0.735 * size - tab_w - 0.02 * size, y + 0.255 * size + 0.125 * size - 0.01 * size
        rounded_rect(ctx, tx, ty, tab_w, tab_h, tab_w * 0.45)
        ctx.set_source_rgb(1, 1, 1)
        ctx.fill()
        rounded_rect(ctx, tx + tab_w * 0.3, ty + tab_h * 0.45, tab_w * 0.4, tab_h * 0.38, tab_w * 0.2)
        ctx.set_source(brand_gradient(x, y, x + size, y + size))
        ctx.fill()


def draw_archive_icon(ctx, s):
    pad = 0.08 * s
    w, h = s * 0.72, s - 2 * pad
    x, y = (s - w) / 2, pad
    fold = w * 0.28
    # Page
    ctx.move_to(x + 0.06 * w, y)
    ctx.line_to(x + w - fold, y)
    ctx.line_to(x + w, y + fold)
    ctx.line_to(x + w, y + h - 0.06 * w)
    ctx.curve_to(x + w, y + h, x + w, y + h, x + w - 0.06 * w, y + h)
    ctx.line_to(x + 0.06 * w, y + h)
    ctx.curve_to(x, y + h, x, y + h, x, y + h - 0.06 * w)
    ctx.line_to(x, y + 0.06 * w)
    ctx.curve_to(x, y, x, y, x + 0.06 * w, y)
    ctx.close_path()
    ctx.set_source_rgb(1, 1, 1)
    ctx.fill_preserve()
    ctx.set_line_width(max(1.0, s / 64))
    ctx.set_source_rgb(0.78, 0.80, 0.86)
    ctx.stroke()
    # Folded corner
    ctx.move_to(x + w - fold, y)
    ctx.line_to(x + w - fold, y + fold * 0.85)
    ctx.curve_to(x + w - fold, y + fold, x + w - fold, y + fold, x + w - fold * 0.85, y + fold)
    ctx.line_to(x + w, y + fold)
    ctx.close_path()
    ctx.set_source_rgb(0.89, 0.90, 0.95)
    ctx.fill()
    # Zipper stripe
    zx = x + w * 0.42
    stripe_w = w * 0.16
    teeth = 7 if s >= 48 else 4
    for i in range(teeth):
        ty = y + h * 0.06 + i * (h * 0.055)
        offset = 0 if i % 2 == 0 else stripe_w / 2
        ctx.rectangle(zx + offset, ty, stripe_w / 2, h * 0.045)
        ctx.set_source(brand_gradient(x, y, x + w, y + h))
        ctx.fill()
    # Brand badge
    badge = s * 0.46
    bx, by = s - badge - s * 0.04, s - badge - s * 0.04
    ctx.save()
    ctx.translate(bx, by)
    draw_app_icon(ctx, badge, detailed=False)
    ctx.restore()


def render(draw, s, **kw):
    surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, s, s)
    ctx = cairo.Context(surface)
    ctx.set_antialias(cairo.ANTIALIAS_BEST)
    draw(ctx, s, **kw)
    surface.flush()
    buf = surface.get_data()
    img = Image.frombuffer("RGBA", (s, s), bytes(buf), "raw", "BGRa", 0, 1)
    return img


def write_ico(path, images):
    """Writes a Windows .ico: 32-bit DIB entries up to 64 px, PNG entries above."""
    entries = []
    for img in images:
        s = img.size[0]
        if s >= 128:
            data = io.BytesIO()
            img.save(data, "PNG")
            payload = data.getvalue()
        else:
            bgra = img.convert("RGBA").tobytes("raw", "BGRA")
            row = s * 4
            pixels = b"".join(bgra[(s - 1 - r) * row:(s - r) * row] for r in range(s))  # bottom-up
            mask_row = ((s + 31) // 32) * 4
            mask = b"\x00" * (mask_row * s)
            header = struct.pack("<IiiHHIIiiII", 40, s, s * 2, 1, 32, 0, len(pixels) + len(mask), 0, 0, 0, 0)
            payload = header + pixels + mask
        entries.append((s, payload))

    offset = 6 + 16 * len(entries)
    out = struct.pack("<HHH", 0, 1, len(entries))
    blobs = b""
    for s, payload in entries:
        dim = 0 if s >= 256 else s
        out += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(payload), offset)
        offset += len(payload)
        blobs += payload
    with open(path, "wb") as f:
        f.write(out + blobs)


def wizard_image(w, h):
    surface = cairo.ImageSurface(cairo.FORMAT_RGB24, w, h)
    ctx = cairo.Context(surface)
    g = cairo.LinearGradient(0, 0, w, h)
    g.add_color_stop_rgb(0, *GRAD_START)
    g.add_color_stop_rgb(1, *GRAD_END)
    ctx.set_source(g)
    ctx.paint()
    # Decorative circles
    for (cx, cy, r, a) in [(0.9, 0.12, 0.55, 0.08), (0.1, 0.95, 0.7, 0.07), (0.5, 0.55, 0.35, 0.05)]:
        ctx.arc(cx * w, cy * h, r * w, 0, 2 * math.pi)
        ctx.set_source_rgba(1, 1, 1, a)
        ctx.fill()
    icon = w * 0.52
    ctx.save()
    ctx.translate((w - icon) / 2, h * 0.24)
    # White tile behind the mark for contrast
    rounded_rect(ctx, 0, 0, icon, icon, icon * 0.23)
    ctx.set_source_rgba(1, 1, 1, 0.16)
    ctx.fill()
    draw_app_icon(ctx, icon)
    ctx.restore()
    ctx.select_font_face("Inter", cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD)
    ctx.set_font_size(w * 0.135)
    text = "ZIPMASTER"
    x_bearing, _, width, _, _, _ = ctx.text_extents(text)
    ctx.move_to((w - width) / 2 - x_bearing, h * 0.68)
    ctx.set_source_rgb(1, 1, 1)
    ctx.show_text(text)
    ctx.select_font_face("Inter", cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_NORMAL)
    ctx.set_font_size(w * 0.06)
    sub = "Compress. Extract. Organize."
    x_bearing, _, width, _, _, _ = ctx.text_extents(sub)
    ctx.move_to((w - width) / 2 - x_bearing, h * 0.68 + w * 0.13)
    ctx.set_source_rgba(1, 1, 1, 0.85)
    ctx.show_text(sub)
    surface.flush()
    img = Image.frombuffer("RGBA", (w, h), bytes(surface.get_data()), "raw", "BGRa", 0, 1).convert("RGB")
    return img


def main():
    os.makedirs(ASSETS, exist_ok=True)
    os.makedirs(INSTALLER_ASSETS, exist_ok=True)

    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    app_images = [render(draw_app_icon, s) for s in sizes]
    write_ico(os.path.join(ASSETS, "ZIPMASTER.ico"), app_images)
    app_images[-1].save(os.path.join(ASSETS, "Logo.png"))
    render(draw_app_icon, 128).save(os.path.join(ASSETS, "LogoMark.png"))
    render(draw_app_icon, 1024).save(os.path.join(ROOT, "docs", "ZIPMASTER-logo.png"))

    archive_images = [render(draw_archive_icon, s) for s in [16, 24, 32, 48, 64, 128, 256]]
    write_ico(os.path.join(ASSETS, "ZIPMASTER-Archive.ico"), archive_images)

    for scale, name in [(1.0, "WizardImage100.bmp"), (1.5, "WizardImage150.bmp"), (2.0, "WizardImage200.bmp")]:
        wizard_image(int(164 * scale), int(314 * scale)).save(os.path.join(INSTALLER_ASSETS, name))
    for size, name in [(55, "WizardSmall100.bmp"), (83, "WizardSmall150.bmp"), (110, "WizardSmall200.bmp")]:
        tile = Image.new("RGB", (size, size), (255, 255, 255))
        icon = render(draw_app_icon, size)
        tile.paste(icon, (0, 0), icon)
        tile.save(os.path.join(INSTALLER_ASSETS, name))
    print("Assets generated.")


if __name__ == "__main__":
    main()
