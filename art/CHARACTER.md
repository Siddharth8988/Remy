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
| `run-right.png` (**done**: `run-right 8 --height 190`) | 8 | running to the right, side view, legs alternating (run-left is mirrored) |
| `wave.png` (**done**: `wave 4 --height 195 --feet`) | 4 | raises one paw, waves, lowers it |
| `all-fours.png` (**done**: `all-fours 9 --wide --height 308 --ground --order 1,2,3,4,5,6,7,8`) | 8 | walking to the right on all four legs, side view, body low and level, tail out behind, legs alternating in a smooth loop (walking left is mirrored) |
| `jump.png` (**done**: `jump 5 --height 210 --ground --order 1,2,3,4,1`; the app adds the height) | 5 | crouch, take off, highest point, coming down, landing |
| `sleep.png` (**done**: `sleep 6 --height 112`) | 6 | curled up asleep, breathing slowly |
| `wake.png` (**done**: `wake 8 --height 200 --ground`) | 8 | opens eyes, rubs them, stretches, yawns, looks at the viewer |
| `think.png` (**done**: `think 6 --height 188 --feet --order 1,2,3,4,5,4`) | 6 | eyes closed, front paws folded together, one foot tapping |
| `speak.png` (**done**: `speak 6 --height 196`) | 6 | facing the viewer: mouth closed, half open, open, round, smile, blink |
| `confused.png` (**done**: `confused 6 --feet`, height as large as fits) | 6 | tilts head, looks puzzled, small shrug |
| no row; `Sprites/giggle.png` is poses 2, 5 and 6 of `peek` | 3 | tickled: paws up, laughing with squeezed eyes, calming down |
| `ask.png` (**done**: `ask 7 --height 196 --feet --order 1,2,3,4,5,6`; pose 7 is a spare for the sparkle) | 6 | looks up hopefully, paws together, waiting for an answer |
| `focus.png` (**done**: `focus 6 --height 195 --feet --order 1,2,4,5,4,6`) | 6 | concentrating, busy with its paws |
| `curious.png` (**done**: `curious 6 --height 195 --feet --order 1,2,3,3,2,1`) | 6 | leans forward and looks closely |
| `sit.png` (**done**: `sit 6 --height 204 --order 2,3,4,5,6,1`, so it can start at the look, the blink or the still pose) | 6 | sitting on an edge, legs swinging gently |
| `climb.png` (**done**: `climb 6 --height 202`) | 6 | seen from behind, pulling itself upward |
| `hang.png` (**done**: `hang 4 --wide --height 198 --paws --order 1,2,3,2`; `hang-old.png` is the first try, not used) | 4 | holding an edge above with both paws, swaying |
| `touch.png` (**done**: `touch 6 --height 195 --ground --order 1,2,3,4,5,1`) | 6 | facing right: leans, reaches out one paw, taps something, pulls back surprised, smiles |
| `peek.png` (**done**: `peek 6 --height 196 --feet`) | 6 | leans in from the right and peeks, giggles |
| no row; `python art/draw_arms.py` makes `lean`, `over` and `tap` in `Sprites/` | 4 each | from `peek`: cheek on a window's left edge with both arms reaching for it, and without arms for looking over the top; from `land`: lying on its stomach, one arm reaching over the edge to pat a taskbar icon (`tap` has 14) |
| `hold.png` (**done**: `hold 4 --wide --height 200 --paws`) | 4 | holding on to one small point above its head with both paws together, body swinging, surprised but happy |
| `scruff.png` (**done**: `scruff 4 --wide --height 200 --paws`) | 4 | lifted by the loose skin at the back of its neck like a kitten, front view, paws and legs dangling limp, puzzled face |
| `land.png` (**done**: `land 4 --wide --height 200 --ground`) | 4 | side view facing right: lands on all four paws, squashes down, springs back, looks proud |
| `ouch.png` (**done**: `ouch 6 --height 178 --ground`) | 6 | sitting, both paws on top of its head, one tear, pouting stubbornly, looks away with puffed cheeks |
| `groom.png` (**done**: `groom 8 --height 195 --feet --order 1,2,3,4,5,4,5,8`) | 8 | rubs cheeks, then cleans one ear |
| `pebbles.png` (**done**: `pebbles 8 --height 197 --feet --ground --order 7,2,3,4,3,2,6,7`) | 8 | admires, polishes and tosses one small blue pebble |

The empty right side keeps Gemini's sparkle off the otter. Cut a row into 192x208 cells (256x208 with `--wide`) with
`python art/cut_row.py idle 6 --order 1,2,3,4,5,1 --height 201 --ground`; the app loads the result from
`desktop/Remy/Sprites/` (after `idle`, also run `python art/cut_face.py`; after `peek` or `land`, `python art/draw_arms.py`) and a preview GIF goes to `art/frames/`. The 16 look directions from the pet
skill are dropped for now: they are the hardest poses to keep consistent.
