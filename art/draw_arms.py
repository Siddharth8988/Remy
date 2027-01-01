"""Make Sprites/lean.png, over.png and tap.png from finished rows, with other arms.

python art/draw_arms.py
  over = the same otter without arms, for looking over a window: the app adds the two paws on its edge
  lean = the same, with both arms reaching left to a window's edge, the cheek against it
  tap  = lies down on its stomach, reaches over the edge and pats a taskbar icon, then gets up; from land.png.
         The ground is 38 px higher than usual, to make room for the arm
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

W, H, S = 192, 208, 8  # S: drawn this much larger, for smooth lines
SPRITES = Path(__file__).parent.parent / "desktop" / "Remy" / "Sprites"
FUR, CREAM, LINE = (210, 162, 139), (255, 242, 226), (90, 58, 52)
ORDER = [1, 2, 1, 4]  # smiles, wonders, smiles, giggles; these three share one body

row = Image.open(SPRITES / "peek.png").convert("RGBA")


def mask(draw, width=W):
    big = Image.new("L", (width * S, H * S))
    draw(ImageDraw.Draw(big))
    return big.resize((width, H), Image.LANCZOS)


def up(points):
    return [(x * S, y * S) for x, y in points]


def paint(image, color, where):
    image.paste(Image.new("RGBA", image.size, (*color, 255)), (0, 0), where)


def curve(a, b, c, steps=300):
    return [tuple((1 - t) ** 2 * p + 2 * t * (1 - t) * q + t * t * r for p, q, r in zip(a, b, c)) for t in np.linspace(0, 1, steps)]


def stroke(points, width):
    r = width * S / 2
    return lambda d: [d.ellipse((x - r, y - r, x + r, y + r), fill=255) for x, y in up(points)]


def without_arms(cell, frame):
    fill = cell.copy()
    # Fur where the arms were, then the chest between them.
    arms = [(41, 108), (52, 103), (60, 101), (76, 100), (92, 97), (98, 90), (104, 86), (113, 102), (119, 118), (121, 126), (110, 130), (70, 142), (41, 140)]
    chest = curve((60, 100), (58, 118), (52, 142)) + [(115, 142)] + curve((115, 142), (111, 118), (95, 96))
    paint(fill, FUR, mask(lambda d: d.polygon(up(arms), fill=255)))
    paint(fill, CREAM, mask(lambda d: d.polygon(up(chest), fill=255)))
    if frame == 2:  # The head is higher here, and leaves a bit of the paw showing.
        paint(fill, CREAM, mask(lambda d: d.polygon(up([(81, 94), (97, 92), (97, 98), (81, 99)]), fill=255)))
    fill.putalpha(cell.getchannel("A"))
    return fill


def arm(image, points, joins):
    """An outlined arm; near the shoulder it has no line, so it grows out of the body."""
    paint(image, LINE, mask(stroke(points, 23)))
    paint(image, FUR, mask(stroke(points, 18.5)))
    paint(image, FUR, mask(stroke(points[:joins], 24.5)))


over, lean = (Image.new("RGBA", (W * len(ORDER), H)) for _ in range(2))
for i, frame in enumerate(ORDER):
    cell = without_arms(row.crop((frame * W, 0, frame * W + W, H)), frame)
    over.paste(cell, (i * W, 0))
    head = cell.copy()
    arm(cell, curve((104, 114), (78, 146), (0, 143)), 25)
    arm(cell, curve((52, 113), (34, 115), (0, 114)), 30)
    # The head stays in front of the arms.
    chin = mask(lambda d: d.polygon(up([(0, 0), (192, 0), (192, 60), (110, 72), (103, 88), (84, 99), (60, 102), (42, 101), (28, 94), (18, 84), (0, 70)]), fill=255))
    cell.paste(head, (0, 0), chin)
    lean.paste(cell, (i * W, 0))
over.save(SPRITES / "over.png")
lean.save(SPRITES / "lean.png")

WIDE, DROP = 256, 38
SHADE = (181, 143, 125)
land = Image.open(SPRITES / "land.png").convert("RGBA")
crouch, lying = (land.crop((i * WIDE, 0, (i + 1) * WIDE, H)) for i in (0, 1))
FLAT = 5  # Lower than in the row, so that the belly lies on the taskbar.
# The far front paw makes room for the arm.
bare = lying.copy()
bare.putalpha(Image.fromarray(np.minimum(np.array(bare.getchannel("A")),
    255 - np.array(mask(lambda d: d.polygon(up([(167, 192.6), (172, 191.2), (179, 188.6), (187, 184.6), (193, 181), (198, 178.4), (212, 184), (210, 205), (167, 205)]), fill=255), WIDE)))))


def happy(image):
    """Closes the eyes in a smile."""
    image = image.copy()
    for x, y, w, h in [(186, 143, 6.8, 8), (221.6, 141, 5, 7.2)]:
        paint(image, image.getpixel((x, y - 11))[:3], mask(lambda d: d.ellipse([(x - w) * S, (y - h) * S, (x + w) * S, (y + h - 0.6) * S], fill=255), WIDE))
        paint(image, LINE, mask(stroke(curve((x - w + 1, y + 2), (x, y - 7), (x + w - 1, y + 2)), 2.4), WIDE))
    return image


def limb(points, grow):
    """A short arm, a little thinner at the wrist, with a round paw."""
    def draw(d):
        for n, (x, y) in enumerate(points):
            t = n / (len(points) - 1)
            r = (11.5 - 2.6 * min(t, 0.72) / 0.72 + (1.9 * (t - 0.72) / 0.28 if t > 0.72 else 0) + grow) * S
            d.ellipse((x * S - r, y * S - r, x * S + r, y * S + r), fill=255)
    return draw


def reach(elbow, wrist, lean, closed=False):
    """Lies with one arm behind the chest and over the edge, the whole body tipped a little towards the icon."""
    tall = Image.new("RGBA", (WIDE, H + DROP))
    body = Image.new("RGBA", tall.size)
    body.paste(happy(bare) if closed else bare, (0, 0))
    body = body.rotate(-lean, Image.BICUBIC, center=(95, 200), translate=(0, FLAT))
    points = curve((180, 180 + FLAT), elbow, wrist)

    def big(draw):
        shape = Image.new("L", (WIDE * S, (H + DROP) * S))
        draw(ImageDraw.Draw(shape))
        return shape.resize(tall.size, Image.LANCZOS)

    paint(tall, LINE, big(limb(points, 0)))
    inside = big(limb(points, -2.4))
    paint(tall, FUR, inside)
    # Only the last part is darker, as on the other legs.
    x, y = points[-1]
    near = big(lambda d: d.ellipse([(x - 15) * S, (y - 15) * S, (x + 15) * S, (y + 15) * S], fill=255))
    paint(tall, SHADE, Image.fromarray(np.minimum(np.array(inside), np.array(near))))
    (px, py) = points[-40]
    length = np.hypot(x - px, y - py)
    ahead, side = np.array([(x - px) / length, (y - py) / length]), np.array([-(y - py) / length, (x - px) / length])
    for s in (-3.3, 3.3):
        a, b = np.array([x, y]) + side * s + ahead * 3, np.array([x, y]) + side * s * 1.15 + ahead * 8
        paint(tall, LINE, big(stroke(curve(tuple(a), tuple((a + b) / 2), tuple(b)), 2)))
    tall.alpha_composite(body)
    return tall.crop((0, DROP, WIDE, H + DROP))


def still(cell, lower=FLAT):
    tall = Image.new("RGBA", (WIDE, H + DROP))
    tall.paste(cell, (0, lower))
    return tall.crop((0, DROP, WIDE, H + DROP))


over_edge, above, on = ((206, 180), (207, 205), 2), ((212, 184), (215, 216), 3.5), ((211, 190), (216, 230), 4.5)
frames = [still(crouch, 0), still(lying), still(happy(lying)), still(lying), reach(*over_edge), reach(*above), reach(*on), reach(*above), reach(*on),
    reach(*above), reach(*on, closed=True), reach(*over_edge), still(lying), still(crouch, 0)]
tap = Image.new("RGBA", (len(frames) * WIDE, H))
for i, cell in enumerate(frames):
    tap.paste(cell, (i * WIDE, 0))
tap.save(SPRITES / "tap.png")
