"""Cooker: deterministic, tileable organic detail maps for URP materials.

Run after the Blender model generator. Requires NumPy, SciPy and Pillow.
Usage: python generate_surface_textures.py path/to/Textures
"""
from pathlib import Path
import sys
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from PIL import Image

out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(20270102)
n = 256
y, x = np.indices((n, n), dtype=float)

def noise(sigma):
    a = gaussian_filter(rng.normal(size=(n,n)), sigma=sigma, mode="wrap")
    return (a-a.mean()) / max(a.std(),1e-8)

def png(name, a):
    a=np.clip(a,0,1)
    if a.ndim == 2: a=np.repeat(a[...,None],3,axis=-1)
    Image.fromarray(np.round(a*255).astype(np.uint8), mode="RGB").save(out/(name+".png"),optimize=True)

def normal(name, height, amount):
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*amount
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*amount
    length=np.sqrt(dx*dx+dy*dy+1)
    png(name,np.stack([.5-.5*dx/length,.5-.5*dy/length,.5+.5/length],axis=-1))

# Irregular fine tissue fibers + faint, nonperiodic marbling.
broad=noise(16); mid=noise(5); fine=noise(.8)
warp=noise(12)*3
fiber=map_coordinates(noise((1.1,5.5)), [y+warp,x],order=1, mode="wrap")
veins=np.exp(-np.abs(noise(13)+.18*noise(4))/.11)
veins *= np.clip(.55+.35*noise(18),0,1)
meat=np.clip(.83+.047*broad+.035*mid+.023*fiber+.018*fine+.10*veins,.62,1)
png("MeatGrain",meat)
normal("MeatNormal", .50*mid+.15*fiber+.12*fine+.32*veins, .105)

# Potato flesh is mildly porous, not striped.
mottle=noise(10); pores=noise(1.0); micro=noise(.5)
potato=np.clip(.90+.033*mottle+.025*pores+.012*micro-.045*np.maximum(0,pores-1.6),.74,1)
png("PotatoGrain",potato)
normal("PotatoNormal", .46*pores+.16*micro+.25*mottle, .08)

butter=np.clip(.94+.017*noise(8)+.008*noise(1),.87,1)
png("ButterGrain",butter)

# Brushed stainless steel is very subdued; directional micro-scratches
# are deliberately fine and irregular rather than thick visible stripes.
brush=noise((.8,13)); broadmetal=noise((7,25)); metalgrain=noise(.5)
steel=np.clip(.91+.022*brush+.018*broadmetal+.009*metalgrain,.81,.99)
png("BrushedMetal",steel)
normal("MetalNormal", .18*brush+.10*metalgrain,.028)

ironmid=noise(3); ironfine=noise(.65)
iron=np.clip(.79+.022*ironmid+.035*ironfine,.65,.90)
png("IronGrain",iron)
normal("IronNormal",.17*ironmid+.38*ironfine,.05)

# Long natural wood fibers, gently warped and with no repeated sinusoidal grid.
woodfiber=map_coordinates(noise((1.3,18)),[y+2*noise(15),x],order=1,mode="wrap")
wood=np.clip(.78+.055*woodfiber+.045*noise(7)+.018*noise(.9),.54,.99)
png("WoodGrain",wood)
