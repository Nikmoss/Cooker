"""Generate original tileable kitchen material textures (never sampled from photographs).

Usage: python ArtSource/generate_kitchen_surfaces.py
Dependencies: numpy, scipy, Pillow. Marble's alpha is polished-surface smoothness
(URP/Lit Smoothness Source = Albedo Alpha); it does not represent transparency.
"""
from pathlib import Path
import numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter
from PIL import Image

OUT = Path(__file__).resolve().parents[1] / "Assets/Assets/_Game/Art/Environment/Textures"
N = 768
rng = np.random.default_rng(20270102)
y, x = np.mgrid[:N, :N].astype(np.float32) / N


def noise(nx, ny=None):
    """Periodic bicubic lattice noise, with matching seam derivatives."""
    ny = nx if ny is None else ny
    lattice = rng.uniform(-1, 1, (ny, nx)).astype(np.float32)
    return map_coordinates(lattice, [y * ny, x * nx], order=3,
                           mode="grid-wrap", prefilter=True)


def fractal():
    return .58 * noise(4) + .28 * noise(9) + .10 * noise(21) + .04 * noise(67)


# Marble is mineral clouding plus distorted fracture seams. A periodic cellular
# field avoids visible tiling breaks; multiscale warping breaks up straight lines
# and makes interlocking broad veins and finer mineral threads.
cl = fractal()
distort_x = .16 * noise(4) + .048 * noise(12) + .014 * noise(34) + .006 * noise(79)
distort_y = .16 * noise(4) + .048 * noise(12) + .014 * noise(34) + .006 * noise(79)
wx, wy = x + distort_x, y + distort_y
distance1 = np.full((N, N), np.inf, np.float32)
distance2 = distance1.copy()
for i in range(18):
    cx, cy = rng.uniform(0, 1, 2)
    dx = (wx - cx + .5) % 1 - .5
    dy = (wy - cy + .5) % 1 - .5
    d = dx**2 + dy**2
    distance2 = np.minimum(distance2, np.maximum(distance1, d))
    distance1 = np.minimum(distance1, d)
gap = np.sqrt(distance2) - np.sqrt(distance1)
width = .023 + .009 * (.5 + .5 * noise(9))
vein_cloud = np.exp(-(gap / width) ** 1.25)
vein_dark = np.exp(-(gap / (.0038 + .0021 * (noise(12) + 1))) ** 1.05)
narrow_thread = np.exp(-(np.abs(gap - .011) / .004) ** 1.5)
ripple = np.abs(np.sin(np.pi * (3 * x + 2 * y + 2.8 * noise(4) + .55 * noise(14))))
secondary = np.exp(-(ripple / .045)**2) * np.clip(.45 + noise(7), 0, 1)

# Warm-white calcite and taupe mineral impurities; lighting adds the amber cast.
base = np.array([233., 228., 216.], np.float32)
color = np.broadcast_to(base, (N, N, 3)).copy()
color += (cl * 22 + noise(23) * 3.8 + noise(91) * 1.2)[..., None]
tint = np.array([56., 55., 51.], np.float32)
dark = (.57 * vein_cloud + .28 * vein_dark + .10 * narrow_thread + .12 * secondary)
dark *= .76 + .24 * (.5 + .5 * noise(8))
color -= dark[..., None] * tint
# Fine mottled crystals: subtle, not a speckled granite look.
mineral_speckle = gaussian_filter(rng.normal(0, .9, (N, N)).astype(np.float32), .5, mode="wrap")
color += mineral_speckle[..., None]
smoothness = np.clip(.77 - .11 * vein_cloud - .035 * vein_dark + .025 * noise(15), .58, .81)
rgba = np.concatenate((np.clip(color, 0, 255), smoothness[..., None] * 255), axis=2)
Image.fromarray(np.rint(rgba).astype(np.uint8)).save(OUT / "IvoryMarble.png", optimize=True)

# Subtle anisotropic brushing, narrower and less contrasty than macro grooves.
n = 512
strips = gaussian_filter(rng.normal(0, 1, n), .45, mode="wrap")
wide = gaussian_filter(rng.normal(0, 1, n), 4, mode="wrap")
streak = gaussian_filter(rng.normal(0, 1, (n, n)), (13, .52), mode="wrap")
brushed = np.clip(226 + strips[None, :] * 2.8 + wide[None, :] * 4 + streak * 8, 205, 244)
Image.fromarray(np.rint(brushed).astype(np.uint8), mode="L").convert("RGB").save(
    OUT / "BrushedSteel.png", optimize=True)

# Oiled maple, warmer than stone but less saturated than yellow pine. Flowing
# long grain and narrower fibres remain visible on both boards under different
# lighting. Original procedural grain with a truly periodic cross-board seam.
flow = .024 * noise(5, 3) + .008 * noise(13, 5) + .002 * noise(35, 7)
grain_phase = 26 * (x + flow) + .25 * noise(9, 3)
growth_rings = (.5 + .5 * np.sin(2 * np.pi * grain_phase)) ** 9
broad_fibres = noise(32, 4)
fine_fibres = noise(140, 11)
grain = (noise(8, 3) * 7.5 + broad_fibres * 7 + fine_fibres * 3.2 -
         growth_rings * (.6 + .4 * (.5 + .5 * noise(18, 8))) * 13)
wood = np.array([202., 172., 138.], np.float32) + grain[..., None]
wood_img = Image.fromarray(np.rint(np.clip(wood, 0, 255)).astype(np.uint8))
wood_img.resize((512, 512), Image.Resampling.LANCZOS).save(OUT / "OiledMaple.png", optimize=True)
