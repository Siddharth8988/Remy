# Remy character guide

Main reference: [reference/otter-sheet.png](reference/otter-sheet.png) (368x640). It is a guide for new art. It is too small and too cropped to cut animation frames from.

## Identity

Every frame must keep these:

- Round, chubby body; the head is about half the height. No visible neck.
- Warm brown fur, with a cream muzzle, lower face and belly.
- Small round ears set low on the sides of the head.
- Short, stubby arms with rounded brown paws; paler pads on the feet.
- Thick, short, tapered tail in the same brown.
- Two or three small darker tufts on top of the head.
- Small, round, dark-brown eyes set wide apart. When happy, they become `> <`; when asleep, soft downward curves.
- Tiny dark nose with a small "w" mouth.
- Soft pink blush under each eye.
- Dark-brown outline, slightly uneven, never black. Flat colour with very light shading.

| Part | Colour sampled from the reference |
|---|---|
| Fur | `#cba692` |
| Paws and shaded fur | `#b59380` |
| Cream face and belly | `#fef2e6` |
| Outline and eyes | `#654f4a` |
| Open mouth | `#fec0bc` |
| Fish and water accents | `#a9caf4` |
| Star accent | `#ffecc8` |

## What the reference covers

| Pose in the reference | Use |
|---|---|
| Asleep on a striped ring | Sleep and floating ring |
| Winking on its back, holding a fish | Fishing, playing |
| Peeking over water, eyes open | Neutral face, peeking from behind a window |
| Happy, leaning on a rock | Sitting on a window edge |
| Arms up, mouth open | Greeting, celebrating |

**Not shown:** a full standing body, side and back views, walking, and the thinking pose the spec mentions. The base image must settle the standing body first. If you have the thinking illustration, save it as `reference/thinking.png`.

## Making the art with Gemini

Decided 2026-12-29: Gemini makes all images and animation frames. `base.png` is its
first base otter. The Gemini sparkle in the corner lies outside the character and is
left out when frames are cut.

Attach `base.png` every time and ask for **one animation per image**:

```text
Use the attached otter as the exact character reference. Keep the same face, colours,
proportions, outline and level of detail.

Make one image: a single horizontal row of [NUMBER] separate full-body poses, in order,
for this animation: [ANIMATION]

Every pose is the same size, stands on the same ground line and has clear empty space
around it. Nothing touches or is cropped. Leave the right-hand tenth of the image
completely empty. Transparent background. No text, numbers,
borders, shadows, scenery or motion lines.
```

| File in `art/rows/` | Poses | Animation text |
|---|---|---|
| `idle.png` (**done**) | 6 | calm breathing with one blink; pose 6 is a copy of pose 1 because the sparkle covers its tail |
| `run-right.png` | 8 | running to the right, side view, legs alternating (run-left is mirrored) |
| `wave.png` | 4 | raises one paw, waves, lowers it |
| `jump.png` | 5 | crouch, take off, highest point, coming down, landing |
| `sleep.png` (**done**: `sleep 6 --height 112`) | 6 | curled up asleep, breathing slowly |
| `wake.png` (**done**: `wake 8 --height 200 --ground`) | 8 | opens eyes, rubs them, stretches, yawns, looks at the viewer |
| `think.png` | 6 | eyes closed, front paws folded together, one foot tapping |
| `speak.png` (**done**: `speak 6 --height 196`) | 6 | facing the viewer: mouth closed, half open, open, round, smile, blink |
| `confused.png` | 6 | tilts head, looks puzzled, small shrug |
| `ask.png` | 6 | looks up hopefully, paws together, waiting for an answer |
| `focus.png` | 6 | concentrating, busy with its paws |
| `curious.png` | 6 | leans forward and looks closely |
| `sit.png` | 6 | sitting on an edge, legs swinging gently |
| `climb.png` | 6 | seen from behind, pulling itself upward |
| `hang.png` | 4 | holding an edge above with both paws, swaying |
| `groom.png` | 8 | rubs cheeks, then cleans one ear |
| `pebbles.png` | 8 | admires, polishes and tosses one small blue pebble |

The empty right side keeps Gemini's sparkle off the otter. Cut a row into 192x208 cells with
`python art/cut_row.py idle 6 --keep 5`; the app loads the result from
`desktop/Remy/Sprites/` and a preview GIF goes to `art/frames/`. The 16 look directions from the pet
skill are dropped for now: they are the hardest poses to keep consistent.
