"""Cut one Gemini row into the 192x208 cells the app loads, plus a GIF to check the motion.

python art/cut_row.py idle 6 --keep 5
  6 = poses in the image; --keep 5 = use the first 5 and repeat pose 1 for the rest
  --ground = stand every pose on the ground (never for jumps)
  --height = tallest pose in pixels; lower it for poses shorter than standing (sleep, sit)
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image

W, H, GROUND = 192, 208, 204
ART = Path(__file__).parent

p = argparse.ArgumentParser()
p.add_argument("name")
p.add_argument("poses", type=int)
p.add_argument("--keep", type=int)
p.add_argument("--height", type=int, default=198)
p.add_argument("--ground", action="store_true")
p.add_argument("--ms", type=int, default=160)
a = p.parse_args()

row = Image.open(ART / "rows" / f"{a.name}.png").convert("RGBA")
solid = np.array(row)[..., 3] > 40
if solid[[0, 0, -1, -1], [0, -1, 0, -1]].any():
    raise SystemExit("The background is not transparent.")

# Poses are separated by empty columns. Much narrower pieces are specks or the Gemini sparkle.
edges = np.flatnonzero(np.diff(np.r_[0, solid.sum(0) > 2, 0]))
spans = edges.reshape(-1, 2)
widest = max(e - s for s, e in spans)
spans = [(s, e) for s, e in spans if e - s > widest / 3]
if len(spans) != a.poses:
    raise SystemExit(f"Found {len(spans)} separate shapes, expected {a.poses}. Poses may be touching.")
spans = spans[: a.keep]

rows = [np.flatnonzero(solid[:, s:e].any(1)) for s, e in spans]
top, bottom = min(r[0] for r in rows), max(r[-1] for r in rows) + 1
# One scale and one ground line for the whole row, so the otter never pops in size.
scale = min(a.height / (bottom - top), (W - 4) / max(e - s for s, e in spans))

frames = []
for (s, e), r in zip(spans, rows):
    pose = row.crop((s, top, e, r[-1] + 1 if a.ground else bottom))
    pose = pose.resize((round(pose.width * scale), round(pose.height * scale)), Image.LANCZOS)
    cell = Image.new("RGBA", (W, H))
    cell.paste(pose, ((W - pose.width) // 2, GROUND - pose.height))
    frames.append(cell)

# The app expects a fixed number of frames per pose.
frames += frames[:1] * (a.poses - len(frames))

sprites = ART.parent / "desktop" / "Remy" / "Sprites"
out = ART / "frames"
sprites.mkdir(exist_ok=True)
out.mkdir(exist_ok=True)
strip = Image.new("RGBA", (W * len(frames), H))
for i, f in enumerate(frames):
    strip.paste(f, (i * W, 0))
strip.save(sprites / f"{a.name}.png")

shown = [Image.alpha_composite(Image.new("RGBA", (W, H), "#4080c0"), f).convert("RGB") for f in frames]
shown[0].save(out / f"{a.name}-preview.gif", save_all=True, append_images=shown[1:], duration=a.ms, loop=0)
print(f"{a.name}: {len(frames)} frames, scale {scale:.3f}")
