"""Split the idle frames so the app can make the eyes and nose follow the cursor. Run after recutting idle.

python art/cut_face.py
  idle-blank.png    = the frames without eyes, nose and mouth
  idle-features.png = only those, on a transparent background; empty for the blink frames
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

W, H = 192, 208
OPEN = [0, 1, 5]  # frames with open eyes
FACE = (slice(50, 92), slice(48, 124))  # around the eyes, nose and mouth, inside the head's outline
SPRITES = Path(__file__).parent.parent / "desktop" / "Remy" / "Sprites"

row = np.array(Image.open(SPRITES / "idle.png").convert("RGBA")).astype(float)
features = np.zeros_like(row)
for f in OPEN:
    cell = row[:, f * W : (f + 1) * W]
    face = cell[FACE]
    light = face[..., :3].mean(-1)
    ink = light < 135
    # The white glints inside the eyes belong to them.
    core = ndimage.binary_fill_holes(ink)
    around = ndimage.binary_dilation(core, iterations=3)

    # Fill the hole with the nearest fur, then soften the seams.
    ys, xs = ndimage.distance_transform_edt(around, return_distances=False, return_indices=True)
    bare = face[ys, xs, :3]
    soft = np.stack([ndimage.gaussian_filter(bare[..., c], 1.2) for c in range(3)], -1)
    bare[around] = soft[around]

    dark = np.median(face[ink][:, :3], axis=0)
    alpha = np.clip((bare.mean(-1) - light) / (bare.mean(-1) - dark.mean()), 0, 1) * around
    alpha[core] = np.maximum(alpha[core], np.where(ink, alpha, 1)[core])
    colour = np.where((core & ~ink)[..., None], face[..., :3], dark)
    features[:, f * W : (f + 1) * W][FACE] = np.dstack([colour, alpha * 255])
    face[..., :3] = bare

Image.fromarray(row.round().astype(np.uint8)).save(SPRITES / "idle-blank.png")
Image.fromarray(features.round().astype(np.uint8)).save(SPRITES / "idle-features.png")
