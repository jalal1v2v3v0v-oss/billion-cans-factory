#!/usr/bin/env python3
"""Procedural store assets for Billion Cans Factory 3D.

Generates icon-512.png (512x512) and feature-graphic-1024x500.png
next to this script, supersampled 3x for clean edges. Golden can +
glass monument tower motif, matching the in-game art direction.
Requires Pillow with libraqm for Arabic shaping in the feature graphic.
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = os.path.dirname(os.path.abspath(__file__))
SS = 3
FONT_EN = "/usr/share/fonts/truetype/noto/NotoSans-Black.ttf"
FONT_AR = "/usr/share/fonts/truetype/noto/NotoSansArabic-Bold.ttf"

NAVY_TOP = (16, 34, 64)
TEAL_BOT = (18, 92, 96)
GOLD = (245, 178, 32)
GOLD_LIGHT = (255, 214, 96)
GOLD_DARK = (196, 128, 16)
SILVER = (214, 222, 230)
SILVER_DARK = (150, 162, 176)
GREEN = (46, 160, 84)
RED = (214, 64, 52)


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def vgradient(w, h, top, bottom):
    img = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        d.line([(0, y), (w, y)], fill=lerp(top, bottom, y / max(h - 1, 1)))
    return img


def glow(base, cx, cy, r, color, alpha=120):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=color + (alpha,))
    layer = layer.filter(ImageFilter.GaussianBlur(r * 0.55))
    base.alpha_composite(layer)


def draw_can(d, cx, top, w, h, body=GOLD, band=RED, label="1B"):
    """A chunky drinks can centred at cx, top edge at `top`."""
    x0, x1 = cx - w / 2, cx + w / 2
    rim_h = w * 0.16
    # body with horizontal shading
    for i in range(int(w)):
        t = i / w
        shade = 0.72 + 0.5 * math.exp(-((t - 0.34) ** 2) / 0.02) \
            - 0.28 * max(0.0, t - 0.75) * 4
        col = tuple(min(255, int(c * shade)) for c in body)
        d.line([(x0 + i, top + rim_h / 2), (x0 + i, top + h - rim_h / 2)],
               fill=col)
    # label band
    band_y0, band_y1 = top + h * 0.38, top + h * 0.68
    for i in range(int(w)):
        t = i / w
        shade = 0.72 + 0.5 * math.exp(-((t - 0.34) ** 2) / 0.02) \
            - 0.28 * max(0.0, t - 0.75) * 4
        col = tuple(min(255, int(c * shade)) for c in band)
        d.line([(x0 + i, band_y0), (x0 + i, band_y1)], fill=col)
    d.line([(x0, band_y0), (x1, band_y0)], fill=(255, 255, 255), width=max(2, int(w * 0.02)))
    d.line([(x0, band_y1), (x1, band_y1)], fill=(255, 255, 255), width=max(2, int(w * 0.02)))
    # top rim + lid
    d.ellipse([x0, top, x1, top + rim_h], fill=SILVER)
    d.ellipse([x0 + w * 0.10, top + rim_h * 0.18,
               x1 - w * 0.10, top + rim_h * 0.82], fill=SILVER_DARK)
    d.ellipse([x0 + w * 0.20, top + rim_h * 0.30,
               x1 - w * 0.20, top + rim_h * 0.70], fill=SILVER)
    d.ellipse([cx - w * 0.07, top + rim_h * 0.36,
               cx + w * 0.07, top + rim_h * 0.64], fill=SILVER_DARK)
    # bottom rim shadow line
    d.line([(x0, top + h - rim_h / 2), (x1, top + h - rim_h / 2)],
           fill=GOLD_DARK, width=max(3, int(w * 0.02)))
    if label:
        font = ImageFont.truetype(FONT_EN, int(w * 0.34))
        d.text((cx, (band_y0 + band_y1) / 2), label, font=font,
               fill=(255, 255, 255), anchor="mm",
               stroke_width=max(2, int(w * 0.02)),
               stroke_fill=(120, 30, 20))


def draw_coin(d, cx, cy, r):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=GOLD_DARK)
    d.ellipse([cx - r * 0.86, cy - r * 0.86, cx + r * 0.86, cy + r * 0.86],
              fill=GOLD)
    d.ellipse([cx - r * 0.62, cy - r * 0.62, cx + r * 0.62, cy + r * 0.62],
              outline=GOLD_LIGHT, width=max(2, int(r * 0.10)))
    font = ImageFont.truetype(FONT_EN, int(r * 1.05))
    d.text((cx, cy), "$", font=font, fill=GOLD_DARK, anchor="mm")


def draw_factory(d, w, h, ground_y):
    sil = (10, 18, 30)
    # main block + roof + chimney + smoke
    d.rectangle([w * 0.02, ground_y - h * 0.16, w * 0.40, ground_y], fill=sil)
    d.rectangle([w * 0.00, ground_y - h * 0.185, w * 0.42, ground_y - h * 0.155],
                fill=sil)
    d.rectangle([w * 0.07, ground_y - h * 0.30, w * 0.13, ground_y - h * 0.16],
                fill=sil)
    for i, (sx, sy, sr) in enumerate([(0.10, 0.335, 0.028), (0.13, 0.385, 0.04)]):
        d.ellipse([w * (sx - sr), ground_y - h * (sy + sr),
                   w * (sx + sr), ground_y - h * (sy - sr)],
                  fill=(200, 214, 228, 90))
    for i in range(4):
        wx = w * (0.06 + i * 0.085)
        d.rectangle([wx, ground_y - h * 0.115, wx + w * 0.045,
                     ground_y - h * 0.045], fill=(255, 196, 84))
    # pile mound right
    d.pieslice([w * 0.60, ground_y - h * 0.20, w * 1.02, ground_y + h * 0.20],
               180, 360, fill=sil)


def scatter_cans(d, w, h, ground_y, seed=7, count=26):
    rng = random.Random(seed)
    palette = [(196, 205, 214), (52, 120, 200), (46, 160, 84),
               (200, 60, 170), (245, 178, 32), (120, 90, 60)]
    for _ in range(count):
        cx = rng.uniform(w * 0.62, w * 0.98)
        cy = ground_y - rng.uniform(0, h * 0.10) \
            + abs(cx - w * 0.81) * 0.18
        cw, ch = w * rng.uniform(0.018, 0.03), h * rng.uniform(0.05, 0.085)
        col = rng.choice(palette)
        d.rounded_rectangle([cx - cw / 2, cy - ch, cx + cw / 2, cy],
                            radius=cw * 0.3, fill=col)
        d.ellipse([cx - cw / 2, cy - ch - cw * 0.22,
                   cx + cw / 2, cy - ch + cw * 0.22], fill=SILVER)


def make_icon():
    w = h = 512 * SS
    img = vgradient(w, h, NAVY_TOP, TEAL_BOT).convert("RGBA")
    glow(img, w * 0.5, h * 0.42, w * 0.42, (255, 196, 84), 110)
    d = ImageDraw.Draw(img, "RGBA")
    ground_y = h * 0.94
    draw_factory(d, w, h, ground_y)
    d.rectangle([0, ground_y, w, h], fill=(8, 14, 24))
    scatter_cans(d, w, h, ground_y, count=10)
    # hero can with soft shadow
    shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.ellipse([w * 0.30, h * 0.86, w * 0.70, h * 0.95], fill=(0, 0, 0, 130))
    img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(18 * SS // 3)))
    d = ImageDraw.Draw(img, "RGBA")
    draw_can(d, w * 0.5, h * 0.13, w * 0.42, h * 0.74)
    draw_coin(d, w * 0.80, h * 0.20, w * 0.105)
    draw_coin(d, w * 0.17, h * 0.66, w * 0.075)
    img = img.convert("RGB").resize((512, 512), Image.LANCZOS)
    img.save(os.path.join(OUT, "icon-512.png"))
    print("icon-512.png", img.size)


def draw_monument(d, cx, ground_y, tower_w, tower_h):
    # base
    d.ellipse([cx - tower_w * 0.95, ground_y - tower_h * 0.05,
               cx + tower_w * 0.95, ground_y + tower_h * 0.05],
              fill=(52, 58, 66))
    d.rectangle([cx - tower_w * 0.95, ground_y - tower_h * 0.075,
                 cx + tower_w * 0.95, ground_y], fill=(66, 73, 82))
    # glass tower
    x0, x1 = cx - tower_w / 2, cx + tower_w / 2
    y0 = ground_y - tower_h
    d.rectangle([x0, y0, x1, ground_y - tower_h * 0.05],
                fill=(110, 190, 230, 92))
    # coloured progress cubes inside, lower half filled
    palette = [(217, 77, 56), (51, 140, 217), (64, 191, 102),
               (250, 194, 56), (166, 102, 217), (242, 140, 51)]
    rng = random.Random(11)
    cols, rows = 3, 6
    cw = tower_w / cols
    ch = tower_h * 0.92 / 12
    for r in range(rows):
        for c in range(cols):
            col = palette[rng.randrange(len(palette))]
            d.rectangle([x0 + c * cw + 3, ground_y - tower_h * 0.06 - (r + 1) * ch,
                         x0 + (c + 1) * cw - 3,
                         ground_y - tower_h * 0.06 - r * ch - 3], fill=col)
    # posts, cap, gold orb
    for px in (x0, x1):
        d.rectangle([px - tower_w * 0.035, y0, px + tower_w * 0.035,
                     ground_y - tower_h * 0.04], fill=(140, 148, 158))
    d.rectangle([x0 - tower_w * 0.12, y0 - tower_h * 0.045,
                 x1 + tower_w * 0.12, y0], fill=(140, 148, 158))
    orb_r = tower_w * 0.20
    d.ellipse([cx - orb_r, y0 - tower_h * 0.045 - orb_r * 2,
               cx + orb_r, y0 - tower_h * 0.045], fill=GOLD)
    d.ellipse([cx - orb_r * 0.55, y0 - tower_h * 0.045 - orb_r * 1.8,
               cx - orb_r * 0.05, y0 - tower_h * 0.045 - orb_r * 1.3],
              fill=GOLD_LIGHT)


def make_feature():
    w, h = 1024 * SS, 500 * SS
    img = vgradient(w, h, NAVY_TOP, TEAL_BOT).convert("RGBA")
    glow(img, w * 0.82, h * 0.45, w * 0.30, (120, 200, 240), 80)
    glow(img, w * 0.30, h * 0.40, w * 0.34, (255, 196, 84), 70)
    d = ImageDraw.Draw(img, "RGBA")
    ground_y = h * 0.93
    draw_factory(d, w, h, ground_y)
    d.rectangle([0, ground_y, w, h], fill=(8, 14, 24))
    scatter_cans(d, w, h, ground_y, count=16)
    draw_monument(d, w * 0.845, ground_y, w * 0.115, h * 0.72)
    draw_can(d, w * 0.665, h * 0.30, w * 0.105, h * 0.60, band=GREEN,
             label="1B")
    draw_coin(d, w * 0.565, h * 0.18, w * 0.034)
    # title block (left)
    title_font = ImageFont.truetype(FONT_EN, int(h * 0.145))
    d.text((w * 0.045, h * 0.16), "BILLION CANS", font=title_font,
           fill=(255, 255, 255), stroke_width=3 * SS,
           stroke_fill=(8, 20, 38))
    d.text((w * 0.045, h * 0.335), "FACTORY 3D", font=title_font,
           fill=GOLD_LIGHT, stroke_width=3 * SS, stroke_fill=(8, 20, 38))
    ar_font = ImageFont.truetype(FONT_AR, int(h * 0.085))
    d.text((w * 0.045, h * 0.565), "مصنع المليار علبة", font=ar_font,
           fill=(255, 240, 205), direction="rtl", language="ar")
    sub_font = ImageFont.truetype(FONT_EN, int(h * 0.052))
    d.text((w * 0.045, h * 0.70), "Collect • Sort • Wash • Crush • Pack • Sell",
           font=sub_font, fill=(210, 228, 240))
    img = img.convert("RGB").resize((1024, 500), Image.LANCZOS)
    img.save(os.path.join(OUT, "feature-graphic-1024x500.png"))
    print("feature-graphic-1024x500.png", img.size)


if __name__ == "__main__":
    make_icon()
    make_feature()
