"""Original, deterministic tileable microtexture and normal maps for authored food profiles."""
from pathlib import Path
import numpy as np
from PIL import Image

SIZE=256
OUT=Path(__file__).resolve().parents[1]/'Assets/Assets/_Game/Resources/CookerArt/Ingredients/Textures'
OUT.mkdir(parents=True,exist_ok=True)
x,y=np.meshgrid(np.arange(SIZE)/SIZE,np.arange(SIZE)/SIZE)

def noise(seed):
    rng=np.random.default_rng(seed);v=np.zeros((SIZE,SIZE))
    for freq,amp in ((3,.45),(9,.27),(23,.16),(57,.08),(91,.04)):
        a=rng.uniform(0,2*np.pi,4)
        v+=amp*(np.sin(2*np.pi*(freq*x+(freq//2+1)*y)+a[0])+np.cos(2*np.pi*((freq//2+1)*x-freq*y)+a[1]))*.5
    return v

def maps(name,h,shade):
    gray=np.clip(shade,0,1)
    Image.fromarray((gray*255).astype('uint8'),'L').convert('RGB').save(OUT/(name+'Map.png'))
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*2.4;dy=(np.roll(h,-1,0)-np.roll(h,1,0))*2.4
    n=np.stack((-dx,-dy,np.ones_like(h)),axis=2);n/=np.linalg.norm(n,axis=2,keepdims=True)
    Image.fromarray(((n*.5+.5)*255).astype('uint8'),'RGB').save(OUT/(name+'Normal.png'))

n=noise(52);maps('TomatoSkin',n*.17,.56+n*.13)
n=noise(54);gel=.5+.5*np.sin(2*np.pi*(17*x+8*y)+n*2);seeds=np.power(np.maximum(0,np.cos(2*np.pi*11*x)*np.sin(2*np.pi*17*y)),16)
maps('TomatoCut',n*.14+seeds*.14,.55+n*.20+gel*.06+seeds*.35)
n=noise(61);flecks=np.power(np.maximum(n+.12,0),2)
maps('MushroomSkin',n*.25+flecks*.20,.52+n*.27-flecks*.12)
n=noise(67);fibers=.5+.5*np.sin(2*np.pi*(31*x+2*y)+n*2)
maps('MushroomCut',n*.11+fibers*.06,.58+n*.15+fibers*.1)
n=noise(72);ribs=.5+.5*np.cos(2*np.pi*9*y+n*.8)
maps('GarlicSkin',n*.13+ribs*.07,.57+n*.13+ribs*.13)
n=noise(73);maps('GarlicCut',n*.12,.63+n*.13)
n=noise(91);veins=np.power(np.maximum(0,np.cos(2*np.pi*(8*x+13*y+n*.12))),7)
maps('HerbSkin',n*.23+veins*.18,.43+n*.22+veins*.23)
n=noise(92);maps('HerbCut',n*.17,.53+n*.26)
