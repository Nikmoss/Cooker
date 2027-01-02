"""Original, periodic steak-only sear detail for Cooker.

Reproduce with Python + NumPy/SciPy/Pillow. No photograph or external texture.
RGB packed data (linear): local shade, preferential pan contact, dry/char
propensity. The signed tangent normal is derived from the same pitted, raised
height field, so darker pores are also small cavities rather than painted dots.
Existing shared MeatCrust maps remain unchanged for poultry, fish and coating.
"""
from pathlib import Path
import argparse
import re
import uuid
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
from PIL import Image

SIZE = 512
SEED = 20270103
ROOT = Path(__file__).resolve().parents[1]
DEFAULT_OUT = ROOT / "Assets/Assets/_Game/Resources/CookerArt/Textures"


def normalize(x):
    lo, hi = np.percentile(x, (2, 98))
    return np.clip((x - lo) / max(hi - lo, 1e-8), 0, 1)


def make_maps(n=SIZE, seed=SEED):
    """Return packed RGB, tangent normal RGB and the correlated height field."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:n, 0:n].astype(np.float64)
    scale = n / SIZE

    def field(sy, sx=None):
        sx = sy if sx is None else sx
        return normalize(gaussian_filter(rng.normal(size=(n, n)), (sy*scale, sx*scale), mode="wrap"))

    def warped(a, amount):
        return map_coordinates(a, [y + amount*scale*(field(14)-.5),
                                   x + amount*scale*(field(14)-.5)], order=1, mode="grid-wrap")

    # Multi-scale meat contact follows irregular tissue; no regular grid or
    # repeating grill marks. Wrinkled fibers are broken up by broad patches.
    contact = normalize(.46*field(22) + .36*field(7.5) + .18*field(42))
    ridges = warped(field(4.0, 1.35), 16)
    wrinkles = normalize(.60*ridges + .25*field(1.7, .8) + .15*field(9, 3.2))
    grain = field(.8)
    micro = field(1.5)

    # Periodic irregular cavities with varied radii and a narrow raised rim.
    # Nearest center/radius is deterministic; toroidal tree removes hard seams.
    points = rng.uniform(0, n, size=(1150, 2))
    radii = rng.uniform(1.1, 3.9, len(points))*scale
    coords = np.stack((y.ravel(), x.ravel()), axis=1)
    distances, neighbors = cKDTree(points, boxsize=n).query(coords, k=1)
    d = (distances / radii[neighbors]).reshape(n, n)
    pore = np.exp(-2.8*d*d)
    rim = np.exp(-((d-1.10)/.35)**2) * (1-pore)
    # Less frequent, larger shallow blisters/pits survive the pulled-back
    # gameplay camera and combine with the tiny pores at close range.
    large_points = rng.uniform(0, n, size=(240, 2))
    large_radii = rng.uniform(4.0, 9.0, len(large_points))*scale
    ds, nearest = cKDTree(large_points, boxsize=n).query(coords, k=1)
    dl = (ds/large_radii[nearest]).reshape(n,n)
    large_pore = .70*np.exp(-2.2*dl*dl)
    large_rim = .75*np.exp(-((dl-1.04)/.28)**2)*(1-large_pore)
    pore = np.maximum(pore,large_pore)
    rim = np.maximum(rim,large_rim)
    blister = np.clip((field(5.5)-.38)*1.85,0,1)
    # Coarse fissures are softly warped sparse ridges, not hard vector lines.
    fissure = np.clip((warped(field(3.2, 1.5), 14)-.68)*2.65, 0, 1)
    islands = np.clip((contact-.35)*1.65, 0, 1)

    height = normalize(.29*islands + .23*wrinkles + .09*micro + .06*grain
                       + .19*blister + .18*rim - .38*pore - .14*fissure)
    shade = np.clip(.46 + .30*contact + .18*wrinkles + .06*grain
                    + .12*blister + .08*rim - .39*pore - .16*fissure, 0, 1)
    dry = normalize(.36*pore + .27*contact + .17*fissure + .13*micro + .07*grain)
    packed = np.stack((shade, contact, dry), axis=-1)

    # Unit tangent normals, convention matches generate_food_maps.py.
    # Keep microgeometry in shading: no mesh/collider displacement.
    strength = 4.8*scale
    dx = (np.roll(height, -1, axis=1)-np.roll(height, 1, axis=1))*strength
    dy = (np.roll(height, -1, axis=0)-np.roll(height, 1, axis=0))*strength
    length = np.sqrt(dx*dx+dy*dy+1)
    normal = np.stack((.5-.5*dx/length, .5-.5*dy/length, .5+.5/length), axis=-1)
    return packed, normal, height


def quantize(a):
    return np.rint(np.clip(a, 0, 1)*255).astype(np.uint8)


def save_texture(out, name, array, normal=False):
    out.mkdir(parents=True, exist_ok=True)
    path = out / (name+".png")
    Image.fromarray(quantize(array), 'RGB').save(path, optimize=True)
    meta = path.with_suffix('.png.meta')
    if meta.exists():
        content = meta.read_text()
    else:
        template = DEFAULT_OUT / ('MeatCrustNormal.png.meta' if normal else 'MeatCrustMap.png.meta')
        content = re.sub(r'^guid: [0-9a-f]{32}', 'guid: '+uuid.uuid4().hex,
                         template.read_text(), count=1, flags=re.M)
    content = re.sub(r'(?m)^    sRGBTexture: [01]$', '    sRGBTexture: 0', content)
    content = re.sub(r'(?m)^  textureType: [01]$', '  textureType: '+str(int(normal)), content)
    content = '\n'.join(line.rstrip() for line in content.splitlines())+'\n'
    meta.write_text(content)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out', type=Path, default=DEFAULT_OUT)
    args = parser.parse_args()
    packed, normal, _ = make_maps()
    save_texture(args.out, 'SteakSearedDetailMap', packed)
    save_texture(args.out, 'SteakSearedDetailNormal', normal, normal=True)
    print('Generated deterministic steak-only sear detail and normal maps:', args.out)


if __name__ == '__main__':
    main()
