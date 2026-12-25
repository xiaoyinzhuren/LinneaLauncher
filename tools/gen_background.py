"""Generate the soft warm wallpaper used behind the Linnea Launcher UI.

This does not copy pixels from the reference screenshot. It reconstructs the
background from sampled gradients and blurred rounded blocks so the app ships
its own clean, text-free 2x asset.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H, S = 1309, 871, 2
OUT = Path(r"D:\GameStudy\yuans\src\LinneaLauncher\Assets\Background\launcher-bg.png")


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


w, h = W * S, H * S
base = np.array([254, 249, 243], dtype=np.float32)
canvas = np.tile(base, (h, w, 1))

# --- left blush panel: vertical multi-stop gradient, horizontal soft mask ---
stops = [
    (24, (255, 248, 243)),
    (78, (255, 240, 233)),
    (160, (255, 240, 233)),
    (240, (254, 238, 232)),
    (600, (254, 235, 228)),
    (660, (254, 234, 227)),
    (830, (255, 232, 226)),
    (871, (255, 232, 226)),
]
ys = np.arange(h, dtype=np.float32) / S
xs = np.arange(w, dtype=np.float32) / S
col = np.zeros((h, 3), dtype=np.float32)
for i in range(len(stops) - 1):
    y0, c0 = stops[i]
    y1, c1 = stops[i + 1]
    t = np.clip((ys - y0) / (y1 - y0), 0.0, 1.0)[:, None]
    col[(ys >= y0) & (ys <= y1)] = (
        np.array(c0, dtype=np.float32) * (1 - t) + np.array(c1, dtype=np.float32) * t
    )[(ys >= y0) & (ys <= y1)]
col[ys < stops[0][0]] = stops[0][1]
col[ys > stops[-1][0]] = stops[-1][1]

alpha_x = 1.0 - smoothstep((xs - 280.0) / (322.0 - 280.0))
alpha_y = smoothstep((ys - 14.0) / (52.0 - 14.0))
alpha = alpha_y[:, None] * alpha_x[None, :]
canvas = canvas * (1 - alpha[..., None]) + col[:, None, :] * alpha[..., None]

canvas_img = Image.fromarray(np.clip(canvas, 0, 255).astype(np.uint8), "RGB").convert("RGBA")

# --- top-right peach block (soft edge) ---
# Blur only an alpha mask and tint it afterwards; blurring an RGBA layer directly
# mixes transparent black into the color channel and leaves a gray fringe.
top_mask = Image.new("L", (w, h), 0)
d = ImageDraw.Draw(top_mask)
d.rounded_rectangle(
    (958 * S, 50 * S, (W + 60) * S, (50 + 175) * S),
    radius=56 * S,
    fill=255,
)
top_mask = top_mask.filter(ImageFilter.GaussianBlur(6 * S))
top = Image.new("RGBA", (w, h), (255, 240, 233, 0))
top.putalpha(top_mask)
canvas_img = Image.alpha_composite(canvas_img, top)

# --- bottom-right cream block (soft edge) ---
bot_mask = Image.new("L", (w, h), 0)
d = ImageDraw.Draw(bot_mask)
d.rounded_rectangle(
    (1062 * S, 768 * S, (W + 60) * S, (H + 60) * S),
    radius=60 * S,
    fill=255,
)
bot_mask = bot_mask.filter(ImageFilter.GaussianBlur(4 * S))
bot = Image.new("RGBA", (w, h), (255, 245, 225, 0))
bot.putalpha(bot_mask)
canvas_img = Image.alpha_composite(canvas_img, bot)

canvas_img = canvas_img.convert("RGB").resize((W, H), Image.Resampling.LANCZOS)
OUT.parent.mkdir(parents=True, exist_ok=True)
canvas_img.save(OUT, optimize=True)
print(f"saved {OUT} ({OUT.stat().st_size} bytes)")
