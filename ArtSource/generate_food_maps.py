"""Generate original seamless PBR detail maps for Cooker.
Run with Python, NumPy, SciPy, Pillow. No source photography is embedded.
Albedo/detail RGB maps carry independent microstructure controls; normal maps
use the same height fields so crust/pores correlate with the color variation.
"""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
from PIL import Image
import re, uuid

OUT = Path(__file__).resolve().parents[1] / "Assets/Assets/_Game/Resources/CookerArt/Textures"
N=256
rng=np.random.default_rng(20270102)
yy,xx=np.mgrid[0:N,0:N].astype(float)

def normalize(a):
    lo, hi=np.percentile(a,[2,98])
    return np.clip((a-lo)/max(1e-8,hi-lo),0,1)
def field(sy,sx=None):
    if sx is None:sx=sy
    return normalize(gaussian_filter(rng.normal(size=(N,N)), (sy,sx),mode='wrap'))
def warp(a,amt):
    return map_coordinates(a,[yy+amt*(field(10)-.5),xx+amt*(field(10)-.5)],order=1,mode='grid-wrap')
def grains(sy,sx,density=.08):
    return normalize(gaussian_filter((rng.random((N,N))<density).astype(float),(sy,sx),mode='wrap'))
def rgb(a):
    return np.broadcast_to(a[...,None],(N,N,3))
def write(name,data,normal=False,linear=False):
    data=np.clip(data,0,1)
    if data.ndim==2:data=rgb(data)
    path=OUT/(name+'.png')
    Image.fromarray(np.round(data*255).astype('uint8'),'RGB').save(path,optimize=True)
    mp=path.with_suffix('.png.meta')
    # Preserve GUIDs for prior art files. The checked-in metas for new maps
    # are reused on regeneration; all maps are tiled/mipmapped.
    if mp.exists():meta=mp.read_text()
    else:
        template=OUT/('MeatNormal.png.meta' if normal else 'MeatGrain.png.meta')
        meta=re.sub(r'^guid: [0-9a-f]{32}', 'guid: '+uuid.uuid4().hex,template.read_text(),count=1,flags=re.M)
        meta="\n".join(line.rstrip() for line in meta.splitlines())+"\n"
    meta=re.sub(r'(?m)^    sRGBTexture: [01]$', '    sRGBTexture: '+str(0 if normal or linear else 1),meta)
    meta=re.sub(r'(?m)^  textureType: [01]$', '  textureType: '+str(1 if normal else 0),meta)
    # Richer grain detail at grazing angles; these are tiny 256² maps.
    meta=meta.replace('aniso: 1','aniso: 4')
    mp.write_text(meta)
def normal(name,height,strength):
    dx=(np.roll(height,-1,axis=1)-np.roll(height,1,axis=1))*strength
    dy=(np.roll(height,-1,axis=0)-np.roll(height,1,axis=0))*strength
    norm=np.sqrt(dx*dx+dy*dy+1)
    write(name,np.stack((.5-.5*dx/norm,.5-.5*dy/norm,.5+.5/norm),axis=-1),normal=True)

# Raw muscle: bundled fibers, dark clefts and wet tiny striation detail.
broad=field(17); muscle=warp(field(11,2.4),20); fibers=warp(field(4.5,.65),8)
fibrils=field(1.7,.45); pores=grains(.7,.5,.035)
height=.42*muscle+.29*fibers+.11*fibrils-.12*pores
shade=.62+.20*muscle+.12*fibers+.05*broad-.10*pores+.04*fibrils
red=shade
green=shade*(.93+.055*broad)
blue=shade*(.90+.08*broad)
write('MeatGrain',np.stack((red,green,blue),axis=-1))
normal('MeatNormal',height,2.25)

# Seared beef: heterogeneous contact islands, pores, wrinkled raised fibers,
# and scattered darker pits. R=albedo variation, G=contact threshold,
# B=char/roughness propensity. All are data, not sRGB color.
contact=normalize(.55*field(11)+.28*field(4)+.17*field(22))
wrinkle=warp(field(2.5,1.1),9); micro=field(.75)
pits=np.clip((field(1.5)-.68)*3.2,0,1)
islands=np.clip((contact-.42)*2.1,0,1)
crusth=.40*islands+.30*wrinkle+.13*micro-.28*pits
crustshade=np.clip(.48+.33*contact+.18*wrinkle-.25*pits+.08*micro,0,1)
write('MeatCrustMap',np.stack((crustshade,contact,normalize(.45*pits+.32*micro+.23*(1-contact))),axis=-1),linear=True)
normal('MeatCrustNormal',crusth,3.8)

# Raw cut potato: matte creamy starch, tiny pores and soft mottling.
flesh=field(9); starch=field(1.35); fine=field(.5); pinholes=grains(.6,.6,.018)
fleshshade=.83+.10*flesh+.045*starch+.018*fine-.045*pinholes
write('PotatoGrain',np.stack((fleshshade,fleshshade*.985,fleshshade*.95),axis=-1))
normal('PotatoNormal',.56*flesh+.28*starch+.10*fine-.16*pinholes,1.55)

# Russet peel: natural warm mottling, shallow eyes and a corky rough surface.
russet=normalize(.58*field(15)+.25*field(5)+.17*field(32))
# Retain the RNG sequence for the subsequent existing fry/ceramic maps
# while authoring a less exaggerated cork texture with visible russet eyes.
old_freckles=grains(.8,.85,.045)
small=field(.9); scurf=warp(field(2.6,.9),9)
eyes=np.zeros((N,N));halo=np.zeros((N,N))
for i in range(13):
    px,py=rng.uniform(0,N,2)
    dx=np.minimum(abs(xx-px),N-abs(xx-px));dy=np.minimum(abs(yy-py),N-abs(yy-py))
    rx,ry=rng.uniform(2,5),rng.uniform(1.5,3)
    if i<8:
        scar=(dx/(rx*2.15))**2+(dy/(ry*1.65))**2
        core=np.exp(-scar*2.5)
        eyes=np.maximum(eyes,core)
        halo=np.maximum(halo,np.exp(-scar*.78)-core)
freckles=np.clip((old_freckles-.35)*1.5,0,1)
skinshade=np.clip(.52+.28*russet+.08*scurf+.035*small-.18*freckles-.48*eyes+.045*halo,0,1)
write('PotatoSkinMap',np.stack((skinshade,skinshade*(.91+.06*russet),skinshade*(.81+.10*russet)),axis=-1))
normal('PotatoSkinNormal',.40*russet+.20*scurf+.075*small-.14*freckles-.52*eyes,2.1)

# Fried starch: uneven amber patches, porous crisp shell and blistered edges.
gold=normalize(.48*field(9)+.32*field(3.2)+.20*field(19))
bubbles=field(1.7); hollows=np.clip((bubbles-.57)*2.5,0,1)
crisps=field(.8); pits=grains(.65,.65,.045)
fryh=.39*gold+.25*bubbles+.18*crisps-.25*hollows-.13*pits
fryshade=np.clip(.46+.36*gold+.14*crisps-.16*pits-.12*hollows,0,1)
write('PotatoCrustMap',np.stack((fryshade,gold,normalize(.52*hollows+.25*crisps+.23*pits)),axis=-1),linear=True)
normal('PotatoCrustNormal',fryh,3.1)
# Cut muscle cross section: smaller tissue bundles and connective boundaries,
# distinct from the elongated exterior striations. Tiny, low-contrast detail
# prevents the pink meat from looking like a wooden board.
pts=rng.uniform(0,N,(145,2))
d,_=cKDTree(pts,boxsize=N).query(np.stack((yy.ravel(),xx.ravel()),axis=1),k=2)
edges=np.exp(-((d[:,1]-d[:,0]).reshape(N,N)/1.7)**2)
bundles=warp(field(5,2.7),6); crossgrain=field(1.3,1.0); micro=field(.56)
cutshade=np.clip(.64+.20*bundles+.115*crossgrain+.055*micro-.10*edges,0,1)
write('MeatInteriorMap',np.stack((cutshade,cutshade*.965,cutshade*.955),axis=-1))
normal('MeatInteriorNormal',.44*bundles+.28*crossgrain+.085*micro-.10*edges,1.25)

# Matte dark stoneware, faint grain without obvious repeating grooves.
ceramic=field(.9); cloudy=field(9)
ceramicshade=.86+.06*cloudy+.055*ceramic
write('CeramicGrain',ceramicshade)
normal('CeramicNormal',.25*cloudy+.75*ceramic,.75)
print('Generated original food and ceramic detail textures:',OUT)
