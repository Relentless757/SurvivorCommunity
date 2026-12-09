"""Turn the user's picked concepts (2026-12-08: fertilizer 1, compost bin 1, toolkit 3) into 160x160 item icons.

- alpha < 16 -> 0 (Nano Banana leaves faint specks over the background);
- every pixel that is not fully opaque takes the color of the nearest opaque pixel (no light fringe from the RGB the
  generator left under the soft edge);
- cropped to the object, resized premultiplied, fitted with a 4 px margin (the other SC icons fill about 152 of 160);
- a check sheet at 2x over dark, slot gray and light backgrounds.
usage: python -I fb_icons_final.py <fb_icons folder>
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

folder = sys.argv[1]
PICKS = [('fertilizer_concept_1.png', 'scFertilizer.png'),
         ('compostbin_concept_1.png', 'scCompostBin.png'),
         ('gardentoolkit_concept_3.png', 'scGardenToolkit.png')]
SIZE, MARGIN = 160, 4
out_dir = os.path.join(folder, 'final')
os.makedirs(out_dir, exist_ok=True)


def clean(im):
    a = np.asarray(im.convert('RGBA')).copy()
    alpha = a[..., 3]
    alpha[alpha < 16] = 0
    solid = alpha >= 250
    _, (iy, ix) = ndimage.distance_transform_edt(~solid, return_indices=True)
    soft = ~solid
    a[soft, :3] = a[iy[soft], ix[soft], :3]
    return Image.fromarray(a, 'RGBA')


def fit(im):
    box = im.getchannel('A').getbbox()
    im = im.crop(box)
    room = SIZE - 2 * MARGIN
    s = min(room / im.width, room / im.height)
    small = im.convert('RGBa').resize((max(1, round(im.width * s)), max(1, round(im.height * s))),
                                      Image.LANCZOS).convert('RGBA')
    out = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    out.paste(small, ((SIZE - small.width) // 2, (SIZE - small.height) // 2))
    return out


icons = []
for src, dst in PICKS:
    icon = fit(clean(Image.open(os.path.join(folder, src))))
    icon.save(os.path.join(out_dir, dst))
    b = icon.getchannel('A').getbbox()
    print(dst, icon.size, 'object', (b[2] - b[0], b[3] - b[1]))
    icons.append(icon)

BGS = [(20, 20, 20), (92, 92, 92), (200, 200, 200)]
cell = SIZE * 2
sheet = Image.new('RGB', (cell * len(icons), cell * len(BGS)))
for r, bg in enumerate(BGS):
    for c, icon in enumerate(icons):
        tile = Image.new('RGBA', (SIZE, SIZE), bg + (255,))
        tile.alpha_composite(icon)
        sheet.paste(tile.convert('RGB').resize((cell, cell), Image.NEAREST), (c * cell, r * cell))
sheet.save(os.path.join(out_dir, 'final_check_2x.png'))
print('check sheet', sheet.size)
