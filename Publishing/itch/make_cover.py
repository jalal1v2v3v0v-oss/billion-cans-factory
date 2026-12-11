#!/usr/bin/env python3
"""itch.io cover (630x500, 315:250) for Billion Cans Factory 3D.

Recomposes the store feature-graphic art (golden 1B can + glass
monument + factory silhouette) for itch.io's cover ratio, with the
title large enough to read at browse-thumbnail size.
Requires Pillow with libraqm for Arabic shaping.
"""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                "..", "store-assets"))
from generate_assets import (  # noqa: E402
    FONT_AR, FONT_EN, GOLD, GREEN, NAVY_TOP, SS, TEAL_BOT,
    draw_can, draw_coin, draw_factory, draw_monument, glow, vgradient,
)
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

OUT = os.path.dirname(os.path.abspath(__file__))


def make_cover():
    w, h = 630 * SS, 500 * SS
    img = vgradient(w, h, NAVY_TOP, TEAL_BOT).convert("RGBA")
    glow(img, w * 0.78, h * 0.42, w * 0.34, (64, 170, 190), alpha=90)
    d = ImageDraw.Draw(img)
    ground = h * 0.965
    draw_factory(d, w, h, ground)
    d.rectangle([0, ground, w, h], fill=(8, 14, 24))

    # monument (right) + hero can (centre-right) + coin
    draw_monument(d, w * 0.875, ground, w * 0.145, h * 0.60)
    draw_can(d, w * 0.685, h * 0.34, w * 0.20, h * 0.60, band=GREEN)
    draw_coin(d, w * 0.80, h * 0.16, w * 0.045)

    # title block (left), sized for thumbnail legibility
    x = w * 0.045
    t1 = ImageFont.truetype(FONT_EN, int(h * 0.148))
    d.text((x, h * 0.055), "BILLION", font=t1, fill=(255, 255, 255),
           stroke_width=int(h * 0.008), stroke_fill=(10, 20, 36))
    d.text((x, h * 0.215), "CANS", font=t1, fill=(255, 255, 255),
           stroke_width=int(h * 0.008), stroke_fill=(10, 20, 36))
    t2 = ImageFont.truetype(FONT_EN, int(h * 0.118))
    d.text((x, h * 0.385), "FACTORY 3D", font=t2, fill=GOLD,
           stroke_width=int(h * 0.007), stroke_fill=(10, 20, 36))
    ar = ImageFont.truetype(FONT_AR, int(h * 0.070))
    # Arabic is RTL: shift right so the line's end is not clipped
    d.text((x + w * 0.075, h * 0.535), "مصنع المليار علبة", font=ar,
           fill=(255, 240, 200))
    sub = ImageFont.truetype(FONT_EN, int(h * 0.047))
    d.text((x, h * 0.655), "Collect • Sort • Crush • Sell", font=sub,
           fill=(210, 228, 240))

    # Android / free badge
    badge = ImageFont.truetype(FONT_EN, int(h * 0.052))
    label = "ANDROID  •  FREE"
    tw = d.textlength(label, font=badge)
    bx, by = x, h * 0.775
    pad_x, pad_y = w * 0.022, h * 0.018
    d.rounded_rectangle([bx, by, bx + tw + pad_x * 2,
                         by + h * 0.052 + pad_y * 2],
                        radius=h * 0.045, fill=GREEN)
    d.text((bx + pad_x, by + pad_y), label, font=badge,
           fill=(255, 255, 255))

    img = img.convert("RGB").resize((630, 500), Image.LANCZOS)
    path = os.path.join(OUT, "cover-630x500.png")
    img.save(path, optimize=True)
    print(path, img.size, os.path.getsize(path))


if __name__ == "__main__":
    make_cover()
