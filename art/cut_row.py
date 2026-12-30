"""Cut one Gemini row into the 192x208 cells the app loads, plus a GIF to check the motion.

python art/cut_row.py idle 6 --order 1,2,3,4,5,1 --height 201 --ground
  6 = poses in the image; --order = poses to play, to skip or repeat some
  --feet   = line poses up by their feet, for rows where an arm sticks out
  --paws   = line poses up by the paws at the top, for hanging
  --wide   = 256 px cells, for poses too long for 192 at the same head size
  --ground = stand every pose on the ground (also for jumps: the app moves the otter up itself)
  --height = tallest pose in pixels; lower it for poses shorter than standing (sleep, sit)
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

W, H, GROUND = 192, 208, 204
FEET_X = 84  # where the feet are in the idle frames; the tail fills the right side
ART = Path(__file__).parent

p = argparse.ArgumentParser()
p.add_argument("name")
p.add_argument("poses", type=int)
p.add_argument("--order")
p.add_argument("--height", type=int, default=198)
p.add_argument("--feet", action="store_true")
p.add_argument("--paws", action="store_true")
p.add_argument("--wide", action="store_true")
p.add_argument("--ground", action="store_true")
p.add_argument("--ms", type=int, default=160)
a = p.parse_args()
if a.wide:
    FEET_X += (256 - W) // 2
    W = 256

row = np.array(Image.open(ART / "rows" / f"{a.name}.png").convert("RGBA"))
solid = row[..., 3] > 40
if solid[[0, 0, -1, -1], [0, -1, 0, -1]].any():
    raise SystemExit("The background is not transparent.")

# Each otter is one connected shape. Loose pieces close to one (a pebble) belong to it;
# the rest are specks or the Gemini sparkle. The 1 px growth keeps soft edges with their shape.
labels, _ = ndimage.label(ndimage.binary_dilation(solid, iterations=1))
boxes = ndimage.find_objects(labels)
sizes = np.bincount(labels.ravel())[1:]
otters = sorted((i for i in range(len(boxes)) if sizes[i] > sizes.max() / 3), key=lambda i: boxes[i][1].start)
if len(otters) != a.poses:
    raise SystemExit(f"Found {len(otters)} separate otters, expected {a.poses}. Some may be touching.")
groups = {i: [i + 1] for i in otters}
for i in set(range(len(boxes))) - set(otters):
    x = boxes[i][1]
    gap = {o: max(boxes[o][1].start - x.stop, x.start - boxes[o][1].stop) for o in otters}
    nearest = min(gap, key=gap.get)
    if gap[nearest] < 60:
        groups[nearest].append(i + 1)

poses = []
for ids in groups.values():
    mine = np.isin(labels, ids)
    ys, xs = np.flatnonzero((mine & solid).any(1)), np.flatnonzero((mine & solid).any(0))
    # Only this otter's pixels, so a neighbour's paw cannot leak in.
    poses.append((np.where(mine[..., None], row, 0).astype(np.uint8), ys[0], ys[-1] + 1, xs[0], xs[-1] + 1))

top, bottom = min(q[1] for q in poses), max(q[2] for q in poses)
# One scale and one ground line for the whole row, so the otter never pops in size.
scale = a.height / (bottom - top)
if a.order:
    poses = [poses[int(n) - 1] for n in a.order.split(",")]
if not (a.feet or a.paws):
    scale = min(scale, (W - 4) / max(q[4] - q[3] for q in poses))

frames = []
for pixels, high, low, left, right in poses:
    pose = Image.fromarray(pixels[top : low if a.ground else bottom, left:right])
    pose = pose.resize((round(pose.width * scale), round(pose.height * scale)), Image.LANCZOS)
    x = (W - pose.width) // 2
    if a.feet:
        feet = np.flatnonzero((pixels[low - (bottom - top) // 33 : low, left:right, 3] > 40).any(0))
        x = round(FEET_X - (feet[0] + feet[-1]) / 2 * scale)
    if a.paws:
        paws = np.flatnonzero((pixels[high : high + (bottom - top) // 33, left:right, 3] > 40).any(0))
        x = round(W / 2 - (paws[0] + paws[-1]) / 2 * scale)
    if x < 0 or x + pose.width > W:
        raise SystemExit(f"Frame {len(frames) + 1} does not fit in the cell. Try a smaller --height.")
    cell = Image.new("RGBA", (W, H))
    cell.paste(pose, (x, GROUND - pose.height))
    frames.append(cell)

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
