# -*- coding: utf-8 -*-
"""生成 v3.45.0 原版「状态」页理智值进度条所需 UI 贴图（与原版米黄/赭橙/铁锈红配色统一）。
输出目录：DredgeFishing/EmbeddedAssets/Textures/UI/
  status_sanity_panel.png    1080x196 设计尺寸 @2x (2160x392)
  status_sanity_track.png    862x30  @2x (1724x60)
  status_sanity_fill.png     854x22  @2x (1708x44) 水平渐变
  status_sanity_medallion.png 128x128 @4x (512x512)
  status_sanity_pill.png     64x36 @4x (256x144, 9-slice border 16)
  status_sanity_aura.png     160x160 @1x 柔光
  status_sanity_cursor.png   20x20 @4x (80x80) 菱形游标
"""
import os, math
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "DredgeFishing", "EmbeddedAssets", "Textures", "UI")
os.makedirs(OUT, exist_ok=True)

CREAM_TOP = (245, 232, 190)
CREAM_BOT = (231, 210, 160)
RUST = (143, 47, 43)
RUST_DARK = (92, 25, 24)
GOLD = (206, 158, 92)
GOLD_LIGHT = (239, 205, 144)


def lerp(a, b, t):
    return int(round(a + (b - a) * t))


def lerp_col(c1, c2, t):
    return tuple(lerp(c1[i], c2[i], t) for i in range(3))


def vgrad(w, h, c1, c2):
    img = Image.new("RGBA", (w, h))
    px = img.load()
    for y in range(h):
        t = y / max(1, h - 1)
        col = lerp_col(c1, c2, t) + (255,)
        for x in range(w):
            px[x, y] = col
    return img


def rounded_mask(w, h, radius, ss=1):
    if ss > 1:
        m = Image.new("L", (w * ss, h * ss), 0)
        d = ImageDraw.Draw(m)
        d.rounded_rectangle([0, 0, w * ss - 1, h * ss - 1], radius=radius * ss, fill=255)
        return m.resize((w, h), Image.LANCZOS)
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, w - 1, h - 1], radius=radius, fill=255)
    return m


def paste_masked(dst, src, mask, pos=(0, 0)):
    dst.paste(src, pos, mask)


# ---------------------------------------------------------------- 1. 面板 1080x196 @2x
def make_panel():
    S = 2
    W, H = 1080 * S, 196 * S
    SS = 2  # 内部 2x 超采样再缩到 W,H
    w, h = W * SS, H * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))

    pad = 2 * S * SS
    # 卡片主体（暖米黄竖向渐变）
    body = vgrad(w, h, CREAM_TOP, CREAM_BOT)
    # 极轻纸纹：低频水平细线，不脏
    d = ImageDraw.Draw(body)
    for y in range(0, h, 7 * SS):
        d.line([(0, y), (w, y)], fill=(205, 178, 126, 16), width=1 * SS)
    mask_full = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask_full).rounded_rectangle([pad, pad, w - 1 - pad, h - 1 - pad], radius=17 * S * SS, fill=255)
    img.paste(body, (0, 0), mask_full)

    d = ImageDraw.Draw(img)
    # 外描边
    d.rounded_rectangle([pad, pad, w - 1 - pad, h - 1 - pad], radius=17 * S * SS, outline=RUST + (255,), width=int(2.6 * S * SS))
    # 内细线
    in1 = pad + 7 * S * SS
    d.rounded_rectangle([in1, in1, w - 1 - in1, h - 1 - in1], radius=12 * S * SS, outline=(198, 146, 96, 210), width=int(1.2 * S * SS))

    # 左侧铁锈红盾形色块（起止 x = 0..150 设计单位）
    cap_x1 = 150 * S * SS
    cap = vgrad(w, h, (163, 60, 50), (118, 33, 32))
    # 斜向细纹
    cd = ImageDraw.Draw(cap)
    for k in range(-h, cap_x1 + h, 18 * SS):
        cd.line([(k, h), (k + h, 0)], fill=(70, 16, 20, 26), width=3 * SS)
    # 左侧色块蒙版：沿用卡片圆角
    cap_mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(cap_mask).rounded_rectangle([pad, pad, cap_x1, h - 1 - pad], radius=17 * S * SS, fill=255)
    # 右侧截平
    ImageDraw.Draw(cap_mask).rectangle([cap_x1 - 20 * S * SS, 0, cap_x1, h], fill=255)
    # 重新把卡片外轮廓作为裁切，避免色块越过描边
    cap_mask = Image.composite(mask_full, Image.new("L", (w, h), 0), Image.eval(mask_full, lambda v: 255 if v > 0 else 0))
    cap_clip = Image.new("L", (w, h), 0)
    cap_clip.paste(cap_mask)
    # 只保留 x <= cap_x1
    region = Image.new("L", (w, h), 0)
    ImageDraw.Draw(region).rectangle([0, 0, cap_x1, h], fill=255)
    from PIL import ImageChops
    cap_clip = ImageChops.multiply(cap_mask, region)
    img.paste(cap, (0, 0), cap_clip)

    d = ImageDraw.Draw(img)
    # 金色竖向分隔线
    lx = cap_x1
    d.rectangle([lx, pad + 5 * S * SS, lx + 2 * S * SS, h - 1 - pad - 5 * S * SS], fill=(224, 176, 108, 255))
    d.rectangle([lx + 2 * S * SS, pad + 5 * S * SS, lx + 4 * S * SS, h - 1 - pad - 5 * S * SS], fill=(96, 26, 25, 210))
    d.line([(lx - 2 * S * SS, pad + 8 * S * SS), (lx - 2 * S * SS, h - 1 - pad - 8 * S * SS)], fill=(244, 205, 139, 140), width=1 * SS)

    # 左侧色块角饰：上下小菱形 + 细金线
    def diamond(draw, cx, cy, r, fill, outline=None):
        pts = [(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)]
        draw.polygon(pts, fill=fill)
        if outline:
            draw.line(pts + [pts[0]], fill=outline, width=int(1.2 * S * SS))

    cx = 132 * S * SS
    diamond(d, cx, (20 * S + 3) * SS, 4 * S * SS, GOLD_LIGHT + (235,), RUST_DARK + (220,))
    diamond(d, cx, (176 * S - 3) * SS, 4 * S * SS, GOLD_LIGHT + (235,), RUST_DARK + (220,))

    # 右侧角饰（右上/右下）
    for (x0, y0, sx, sy) in [
        (w - 26 * S * SS, 14 * S * SS, -1, 1),
        (w - 26 * S * SS, h - 14 * S * SS, -1, -1),
    ]:
        L = 22 * S * SS
        d.line([(x0, y0), (x0 + sx * L, y0)], fill=(156, 55, 56, 190), width=int(1.8 * S * SS))
        d.line([(x0, y0), (x0, y0 + sy * L)], fill=(156, 55, 56, 190), width=int(1.8 * S * SS))
        diamond(d, x0 + sx * 8 * S * SS, y0 + sy * 8 * S * SS, 3 * S * SS, GOLD_LIGHT + (230,), RUST + (220,))

    # 左侧色块内侧四点小铆钉
    for cy in (48, 148):
        for cxx in (18, 132):
            d.ellipse([(cxx - 1.5) * S * SS, (cy - 1.5) * S * SS, (cxx + 1.5) * S * SS, (cy + 1.5) * S * SS], fill=GOLD_LIGHT + (190,))

    img = img.resize((W, H), Image.LANCZOS)
    img.save(os.path.join(OUT, "status_sanity_panel.png"))
    return img


# ---------------------------------------------------------------- 2. 进度槽 862x30 @2x
def make_track():
    S = 2
    W, H = 862 * S, 30 * S
    SS = 4
    w, h = W * SS, H * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=15 * S * SS, fill=255)
    # 深酒红渐变底
    base = vgrad(w, h, (73, 31, 37), (36, 15, 20))
    img.paste(base, (0, 0), mask)
    d = ImageDraw.Draw(img)
    # 外框
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=15 * S * SS, outline=(126, 43, 38, 255), width=int(2.2 * S * SS))
    # 内暗边（凹槽感）
    inset = 4 * S * SS
    d.rounded_rectangle([inset, inset, w - 1 - inset, h - 1 - inset], radius=11 * S * SS, outline=(20, 8, 11, 180), width=int(1.6 * S * SS))
    # 底部暖色反光
    d.arc([inset + 2 * S * SS, inset, w - 1 - inset - 2 * S * SS, h - 1 - inset], 20, 160, fill=(212, 146, 102, 90), width=int(1.2 * S * SS))
    # 两端小铜钉
    for cx in (11 * S * SS, w - 11 * S * SS):
        d.ellipse([cx - 2 * S * SS, h // 2 - 2 * S * SS, cx + 2 * S * SS, h // 2 + 2 * S * SS], fill=(214, 168, 104, 220))
        d.ellipse([cx - 0.6 * S * SS, h // 2 - 0.6 * S * SS, cx + 0.6 * S * SS, h // 2 + 0.6 * S * SS], fill=(90, 34, 28, 220))
    img = img.resize((W, H), Image.LANCZOS)
    img.save(os.path.join(OUT, "status_sanity_track.png"))
    return img


# ---------------------------------------------------------------- 3. 渐变填充条 854x22 @2x
def make_fill():
    S = 2
    W, H = 854 * S, 22 * S
    stops = [
        (0.00, (122, 25, 40)),
        (0.09, (170, 39, 46)),
        (0.24, (202, 70, 43)),
        (0.40, (224, 126, 47)),
        (0.57, (236, 184, 82)),
        (0.66, (181, 205, 148)),
        (0.81, (124, 194, 168)),
        (1.00, (96, 188, 176)),
    ]
    src = Image.new("RGBA", (W, H))
    px = src.load()
    for x in range(W):
        t = x / (W - 1)
        for i in range(len(stops) - 1):
            if stops[i][0] <= t <= stops[i + 1][0]:
                k = (t - stops[i][0]) / max(1e-6, stops[i + 1][0] - stops[i][0])
                col = lerp_col(stops[i][1], stops[i + 1][1], k)
                break
        else:
            col = stops[-1][1]
        for y in range(H):
            # 顶部高光 + 底部压暗
            yy = y / (H - 1)
            if yy < 0.42:
                a = (0.42 - yy) / 0.42 * 0.28
                c = lerp_col(col, (255, 250, 225), a)
            elif yy > 0.72:
                a = (yy - 0.72) / 0.28 * 0.22
                c = lerp_col(col, (40, 12, 18), a)
            else:
                c = col
            px[x, y] = c + (255,)
    # 斜向细纹（很淡的光泽纹理）
    ov = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    od = ImageDraw.Draw(ov)
    for k in range(-H, W + H, 22 * S):
        od.polygon([(k, H), (k + 6 * S, H), (k + H + 6 * S, 0), (k + H, 0)], fill=(255, 244, 214, 16))
    src = Image.alpha_composite(src, ov)
    # 圆角裁切
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, W - 1, H - 1], radius=11 * S, fill=255)
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    out.paste(src, (0, 0), mask)
    out.save(os.path.join(OUT, "status_sanity_fill.png"))
    return out


# ---------------------------------------------------------------- 4. 眼球徽章 128x128 @4x
def make_medallion():
    S = 4
    W = H = 128 * S
    SS = 2
    w = h = W * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    cx = cy = w // 2
    R = 62 * S * SS

    # 外投影
    sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([cx - R - 1 * S * SS, cy - R - 1 * S * SS + 2 * S * SS, cx + R + 1 * S * SS, cy + R + 1 * S * SS + 2 * S * SS], fill=(30, 12, 15, 110))
    sh = sh.filter(ImageFilter.GaussianBlur(2 * S * SS))
    img = Image.alpha_composite(img, sh)

    # 暗紫内盘（径向渐变）
    disc = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dpx = disc.load()
    r_in = 50 * S * SS
    for y in range(cy - r_in, cy + r_in + 1):
        for x in range(cx - r_in, cx + r_in + 1):
            dx = (x - cx) / r_in; dy = (y - cy) / r_in
            rr = math.sqrt(dx * dx + dy * dy)
            if rr <= 1.0:
                t = rr ** 1.35
                col = lerp_col((62, 30, 66), (18, 8, 22), t)
                dpx[x, y] = col + (255,)
    img = Image.alpha_composite(img, disc)

    # 嵌入邪眼贴图并裁进内圆
    eye_p = os.path.join(OUT, "sanity_eye_0.png")
    eye = Image.open(eye_p).convert("RGBA")
    ew = int(108 * S * SS)
    eh = int(round(ew * eye.height / eye.width))
    eye = eye.resize((ew, eh), Image.LANCZOS)
    eye_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ex = cx - ew // 2
    ey = cy - eh // 2 + int(2 * S * SS)
    eye_layer.alpha_composite(eye, (ex, ey))
    clip = Image.new("L", (w, h), 0)
    ImageDraw.Draw(clip).ellipse([cx - r_in, cy - r_in, cx + r_in, cy + r_in], fill=255)
    eye_clipped = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    eye_clipped.paste(eye_layer, (0, 0), clip)
    img = Image.alpha_composite(img, eye_clipped)

    # 内圈暗角
    vig = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    vd = ImageDraw.Draw(vig)
    vd.ellipse([cx - r_in, cy - r_in, cx + r_in, cy + r_in], outline=(10, 5, 12, 220), width=int(3 * S * SS))
    vd.ellipse([cx - r_in + 3 * S * SS, cy - r_in + 3 * S * SS, cx + r_in - 3 * S * SS, cy + r_in - 3 * S * SS], outline=(0, 0, 0, 90), width=int(3 * S * SS))
    img = Image.alpha_composite(img, vig)

    # 金属环（圆环用多边绘制，逐圈着色实现上下渐变）
    ring = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    rpx = ring.load()
    r_out = 63 * S * SS
    r_ring_in = 50 * S * SS
    for y in range(cy - r_out, cy + r_out + 1):
        for x in range(cx - r_out, cx + r_out + 1):
            dx = x - cx; dy = y - cy
            rr = math.sqrt(dx * dx + dy * dy)
            if r_ring_in <= rr <= r_out:
                t = (dy / r_out + 1) / 2  # 上亮下暗
                base = lerp_col((224, 166, 94), (104, 53, 34), t)
                # 环外侧压暗、内沿提亮
                edge = min(rr - r_ring_in, r_out - rr)
                if edge < 2.2 * S * SS:
                    base = lerp_col(base, (46, 18, 18), 0.72)
                elif edge < 4.2 * S * SS:
                    base = lerp_col(base, (247, 208, 140), 0.35 if t < 0.55 else 0.12)
                rpx[x, y] = base + (255,)
    img = Image.alpha_composite(img, ring)

    # 环上刻度（星盘感）
    eng = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ed = ImageDraw.Draw(eng)
    for i in range(40):
        ang = i * (2 * math.pi / 40)
        long_tick = (i % 5 == 0)
        r1 = r_ring_in + (4.5 if long_tick else 6.0) * S * SS
        r2 = r_out - (4.0 if long_tick else 5.5) * S * SS
        x1 = cx + math.cos(ang) * r1; y1 = cy + math.sin(ang) * r1
        x2 = cx + math.cos(ang) * r2; y2 = cy + math.sin(ang) * r2
        ed.line([(x1, y1), (x2, y2)], fill=(58, 25, 23, 165), width=int((1.5 if long_tick else 1.0) * S * SS))
        if long_tick:
            x1h = cx + math.cos(ang) * (r1 + 1.2 * S * SS); y1h = cy + math.sin(ang) * (r1 + 1.2 * S * SS)
            ed.line([(x1h, y1h), (x2, y2)], fill=(250, 220, 158, 90), width=1 * S * SS)
    # 上下左右四颗小菱形铜钉
    for ang in (0, math.pi / 2, math.pi, 3 * math.pi / 2):
        mx = cx + math.cos(ang) * 56.5 * S * SS
        my = cy + math.sin(ang) * 56.5 * S * SS
        rr = 2.6 * S * SS
        pts = [(mx, my - rr), (mx + rr, my), (mx, my + rr), (mx - rr, my)]
        ed.polygon(pts, fill=(250, 220, 160, 235), outline=(58, 25, 23, 220))
    img = Image.alpha_composite(img, eng)

    # 最外描边
    d = ImageDraw.Draw(img)
    d.ellipse([cx - r_out, cy - r_out, cx + r_out, cy + r_out], outline=(52, 20, 20, 240), width=int(2.0 * S * SS))

    img = img.resize((W, H), Image.LANCZOS)
    img.save(os.path.join(OUT, "status_sanity_medallion.png"))
    return img


# ---------------------------------------------------------------- 5. 状态胶囊（白底，代码里着色）64x36
def make_pill():
    S = 4
    W, H = 64 * S, 36 * S
    SS = 2
    w, h = W * SS, H * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=18 * S * SS, fill=255)
    base = vgrad(w, h, (255, 255, 255), (222, 222, 222))
    img.paste(base, (0, 0), mask)
    d = ImageDraw.Draw(img)
    # 深色描边与高光
    d.rounded_rectangle([0, 0, w - 1, h - 1], radius=18 * S * SS, outline=(92, 34, 30, 190), width=int(1.6 * S * SS))
    inset = 3 * S * SS
    d.rounded_rectangle([inset, inset, w - 1 - inset, h - 1 - inset], radius=15 * S * SS, outline=(255, 250, 230, 95), width=int(1.0 * S * SS))
    img = img.resize((W, H), Image.LANCZOS)
    # 9-slice border 用 1x 设计单位（16）；sprite 实际 4x，所以边框按 1x 用会在 4x 下偏大，改存 1x 设计图
    out = img.resize((64, 36), Image.LANCZOS)
    out.save(os.path.join(OUT, "status_sanity_pill.png"))
    return out


# ---------------------------------------------------------------- 6. 柔光 160x160
def make_aura():
    W = H = 160
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    cx = cy = 79.5
    for y in range(H):
        for x in range(W):
            rr = math.sqrt((x - cx) ** 2 + (y - cy) ** 2) / 80.0
            a = max(0.0, 1.0 - rr) ** 2.2
            px[x, y] = (255, 255, 255, int(a * 210))
    img.save(os.path.join(OUT, "status_sanity_aura.png"))


# ---------------------------------------------------------------- 7. 游标菱形 20x20
def make_cursor():
    S = 4
    W = H = 20 * S
    SS = 4
    w = h = W * SS
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = w // 2
    r = 8 * S * SS
    pts = [(c, c - r), (c + r, c), (c, c + r), (c - r, c)]
    d.polygon(pts, fill=(255, 244, 214, 255))
    d.line(pts + [pts[0]], fill=(48, 20, 20, 255), width=int(1.8 * S * SS))
    # 内高光小菱形
    r2 = 3.2 * S * SS
    pts2 = [(c, c - r2), (c + r2, c), (c, c + r2), (c - r2, c)]
    d.polygon(pts2, fill=(255, 255, 255, 220))
    img = img.resize((W, H), Image.LANCZOS)
    img.save(os.path.join(OUT, "status_sanity_cursor.png"))
    return img


if __name__ == "__main__":
    make_panel()
    make_track()
    make_fill()
    make_medallion()
    make_pill()
    make_aura()
    make_cursor()
    print("assets written to", OUT)
