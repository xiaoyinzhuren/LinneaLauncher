"""Process the user-supplied icon sheet and character illustration into app assets.

- Crops the 12 labelled icons from icon-sheet.jpg (labels excluded).
- Removes the near-white sheet background with border-connected flood fill and
  soft edge decontamination, keeping interior whites (eyes, highlights) opaque.
- Normalises each cutout onto a transparent square canvas.
- Builds a circular brand avatar and a multi-size Launcher.ico from character-art.jpg.

Run: python tools/process_icons.py
"""
from __future__ import annotations

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ROOT = Path(r"D:\GameStudy\yuans")
SHEET = ROOT / "source-assets" / "icon-sheet.jpg"
ART = ROOT / "source-assets" / "character-art.jpg"
MASTER_DIR = ROOT / "docs" / "icons"
SLOT_DIR = ROOT / "src" / "LinneaLauncher" / "Assets" / "Icons"
PREVIEW = ROOT / "artifacts" / "screens" / "icons-cutout-preview.png"

# Crop rectangles (left, top, right, bottom) around the 12 icons, excluding the
# printed labels underneath. Coordinates are in the 864x1152 sheet.
CROPS = {
    "app": (110, 192, 258, 340),
    "launch": (362, 192, 511, 340),
    "frame": (610, 192, 749, 340),
    "view": (92, 430, 273, 574),
    "gameplay": (348, 430, 513, 574),
    "dev": (596, 430, 756, 574),
    "start": (106, 665, 262, 805),
    "quick": (357, 665, 501, 805),
    "status": (580, 665, 778, 805),
    "browse": (111, 898, 258, 1038),
    "display": (353, 898, 509, 1038),
    "settings": (609, 898, 748, 1038),
}


def estimate_bg(arr: np.ndarray) -> np.ndarray:
    border = np.concatenate(
        [
            arr[:4].reshape(-1, 3),
            arr[-4:].reshape(-1, 3),
            arr[:, :4].reshape(-1, 3),
            arr[:, -4:].reshape(-1, 3),
        ]
    )
    # Bright pixels on the border are the paper background.
    lum = border.mean(axis=1)
    bright = border[lum >= np.percentile(lum, 55)]
    return np.median(bright, axis=0)


def cutout(rgb: Image.Image, bg_tol: float = 15.0, edge_lo: float = 4.0, edge_hi: float = 34.0) -> Image.Image:
    arr = np.asarray(rgb.convert("RGB")).astype(np.float32)
    h, w, _ = arr.shape
    bg = estimate_bg(arr)
    dist = np.sqrt(((arr - bg) ** 2).sum(axis=2))

    # Near-background pixels connected to the crop border are outside the icon.
    near = dist < bg_tol
    labeled, _ = ndimage.label(near)
    border_labels = set(labeled[0, :]) | set(labeled[-1, :]) | set(labeled[:, 0]) | set(labeled[:, -1])
    border_labels.discard(0)
    outside = np.isin(labeled, list(border_labels))
    fg = ~outside

    # Drop tiny isolated JPEG noise islands, but keep real sparkles (>= 6 px).
    fg_labels, n = ndimage.label(fg)
    if n > 0:
        sizes = ndimage.sum(fg, fg_labels, range(1, n + 1))
        keep = {i + 1 for i, s in enumerate(sizes) if s >= 6}
        fg = np.isin(fg_labels, list(keep))
        outside = ~fg

    alpha = np.where(fg, 1.0, 0.0).astype(np.float32)

    # Soft anti-aliased rim on foreground pixels bordering the removed paper.
    edge_band = ndimage.binary_dilation(outside, iterations=2) & fg
    edge_alpha = np.clip((dist - edge_lo) / (edge_hi - edge_lo), 0.0, 1.0)
    alpha[edge_band] = np.minimum(alpha[edge_band], edge_alpha[edge_band])

    # Decontaminate the semi-transparent rim by removing the old paper colour.
    out_rgb = arr.copy()
    partial = (alpha > 0.03) & (alpha < 0.985)
    a = alpha[partial][:, None]
    out_rgb[partial] = np.clip((arr[partial] - (1.0 - a) * bg) / np.maximum(a, 0.06), 0, 255)

    rgba = np.dstack([out_rgb, alpha * 255.0]).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA")


def normalize(icon: Image.Image, canvas_size: int = 256, fill: float = 0.92) -> Image.Image:
    alpha = np.asarray(icon.getchannel("A"))
    ys, xs = np.where(alpha > 10)
    if len(xs) == 0:
        return Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    x0, x1 = max(0, xs.min() - 2), min(icon.width, xs.max() + 3)
    y0, y1 = max(0, ys.min() - 2), min(icon.height, ys.max() + 3)
    trimmed = icon.crop((x0, y0, x1, y1))
    target = canvas_size * fill
    scale = min(target / trimmed.width, target / trimmed.height)
    new_w = max(1, int(round(trimmed.width * scale)))
    new_h = max(1, int(round(trimmed.height * scale)))
    resized = trimmed.resize((new_w, new_h), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (canvas_size, canvas_size), (0, 0, 0, 0))
    canvas.alpha_composite(resized, ((canvas_size - new_w) // 2, (canvas_size - new_h) // 2))
    return canvas


def make_avatar(art: Image.Image, size: int = 512) -> Image.Image:
    # Circular bust crop from the full illustration: face, twin tails and bow.
    w, h = art.size
    left = int(w * 0.195)
    top = int(h * 0.120)
    side = int(w * 0.585)
    crop = art.crop((left, top, left + side, top + side)).convert("RGB")
    crop = crop.resize((size, size), Image.Resampling.LANCZOS)

    # Soft pale ring + antialiased circular mask.
    mask_hi = Image.new("L", (size * 4, size * 4), 0)
    md = ImageDraw.Draw(mask_hi)
    md.ellipse((8 * 4, 8 * 4, (size - 8) * 4, (size - 8) * 4), fill=255)
    mask = mask_hi.resize((size, size), Image.Resampling.LANCZOS)

    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(crop, (0, 0), mask)

    # Thin light rim so the avatar sits cleanly on the peach sidebar.
    ring = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring)
    rd.ellipse((5, 5, size - 6, size - 6), outline=(255, 250, 246, 235), width=6)
    rd.ellipse((0, 0, size - 1, size - 1), outline=(255, 226, 222, 150), width=2)
    out = Image.alpha_composite(out, ring)
    return out


def make_heart_icon(status_icon: Image.Image, canvas_size: int = 128) -> Image.Image:
    # The status icon has a heart in the centre plus pulse-line wings. Crop the
    # centre heart so it stays readable at the 14 px footnote size.
    alpha = np.asarray(status_icon.getchannel("A"))
    ys, xs = np.where(alpha > 10)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    w, h = x1 - x0, y1 - y0
    # The status master has thin pulse wings left/right and sparkles top-right;
    # the heart itself is the central-left block (about 14%..68% of the width).
    hx0 = int(round(x0 + 0.14 * w))
    hx1 = int(round(x0 + 0.68 * w))
    hy0 = max(0, y0 - 1)
    hy1 = min(status_icon.height, y1 + 1)
    heart = status_icon.crop((hx0, hy0, hx1, hy1))
    return normalize(heart, canvas_size=canvas_size, fill=0.95)


def make_launcher_ico(art: Image.Image, path: Path) -> None:
    # Rounded-square app icon using the character art with a small crown of sparkle.
    base = 256
    w, h = art.size
    left = int(w * 0.17)
    top = int(h * 0.105)
    side = int(w * 0.66)
    crop = art.crop((left, top, left + side, top + side)).resize((base, base), Image.Resampling.LANCZOS).convert("RGB")

    mask_hi = Image.new("L", (base * 4, base * 4), 0)
    d = ImageDraw.Draw(mask_hi)
    d.rounded_rectangle((6 * 4, 6 * 4, (base - 6) * 4, (base - 6) * 4), radius=48 * 4, fill=255)
    mask = mask_hi.resize((base, base), Image.Resampling.LANCZOS)

    icon = Image.new("RGBA", (base, base), (0, 0, 0, 0))
    icon.paste(crop, (0, 0), mask)

    border = Image.new("RGBA", (base, base), (0, 0, 0, 0))
    bd = ImageDraw.Draw(border)
    bd.rounded_rectangle((4, 4, base - 5, base - 5), radius=48, outline=(255, 247, 244, 255), width=8)
    bd.rounded_rectangle((1, 1, base - 2, base - 2), radius=51, outline=(238, 150, 160, 235), width=3)
    icon = Image.alpha_composite(icon, border)
    path.parent.mkdir(parents=True, exist_ok=True)
    icon.save(path, format="ICO", sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)])
    icon.save(MASTER_DIR / "launcher-icon.png", optimize=True)


def build_preview(masters: dict[str, Image.Image], bg: Image.Image | None = None) -> Image.Image:
    names = list(masters.keys())
    cell = 190
    cols = 4
    rows = math.ceil(len(names) / cols)
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (255, 255, 255, 255))
    # alternating pink/cream cells make halos and transparency issues obvious
    d = ImageDraw.Draw(sheet)
    for idx, name in enumerate(names):
        cx, cy = (idx % cols) * cell, (idx // cols) * cell
        d.rectangle((cx, cy, cx + cell - 1, cy + cell - 1), fill=(255, 236, 229, 255) if (idx // cols + idx % cols) % 2 == 0 else (255, 251, 246, 255))
        icon = masters[name].resize((150, 150), Image.Resampling.LANCZOS)
        sheet.alpha_composite(icon, (cx + 20, cy + 10))
        d.text((cx + 8, cy + 166), name, fill=(80, 60, 60, 255))
    return sheet.convert("RGB")


def main() -> None:
    MASTER_DIR.mkdir(parents=True, exist_ok=True)
    SLOT_DIR.mkdir(parents=True, exist_ok=True)
    (MASTER_DIR / "library").mkdir(parents=True, exist_ok=True)

    sheet = Image.open(SHEET).convert("RGB")
    art = Image.open(ART).convert("RGB")

    masters: dict[str, Image.Image] = {}
    for name, box in CROPS.items():
        cut = cutout(sheet.crop(box))
        master = normalize(cut, 256, 0.92)
        masters[name] = master
        master.save(MASTER_DIR / "library" / f"{name}.png", optimize=True)

    # Slot assets (auto-discovered by IconSlot via Assets/Icons/<slot-id>.png)
    slot_map = {
        "nav.launch": "launch",
        "nav.frame": "frame",
        "nav.view": "view",
        "nav.gameplay": "gameplay",
        "nav.dev": "dev",
        "page.launch": "launch",
        "card.start": "start",
        "card.quick": "quick",
    }
    for slot, source in slot_map.items():
        masters[source].save(SLOT_DIR / f"{slot}.png", optimize=True)

    avatar = make_avatar(art, 448)
    avatar.save(MASTER_DIR / "avatar.png", optimize=True)
    avatar.save(SLOT_DIR / "brand.avatar.png", optimize=True)

    heart = make_heart_icon(masters["status"], 192)
    heart.save(MASTER_DIR / "heart.png", optimize=True)
    heart.save(SLOT_DIR / "note.heart.png", optimize=True)
    heart.save(SLOT_DIR / "status.mini.png", optimize=True)

    make_launcher_ico(art, ROOT / "src" / "LinneaLauncher" / "Assets" / "Launcher.ico")

    # Preview for quick QA
    preview_icons = dict(masters)
    preview_icons["avatar"] = avatar.resize((256, 256), Image.Resampling.LANCZOS)
    preview_icons["heart"] = heart.resize((256, 256), Image.Resampling.LANCZOS)
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    build_preview(preview_icons).save(PREVIEW, optimize=True)
    print("masters:", sorted(masters))
    print("preview:", PREVIEW)


if __name__ == "__main__":
    main()
