"""Deterministic checks and optional offline swatches for the steak sear art.

Uses the generated textures and CPU equivalents of the visual response math
in SteakFat.shader. This does not compile HLSL or run the Unity renderer.
"""
from pathlib import Path
import argparse
import importlib.util
import sys
import tempfile
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[2]
TEXTURES = ROOT / 'Assets/Assets/_Game/Resources/CookerArt/Textures'
SHADER = ROOT / 'Assets/Assets/_Game/Resources/CookerArt/SteakFat.shader'
MATERIAL = ROOT / 'Assets/Assets/_Game/Scripts/Design/KitchenPropsArt.cs'
spec = importlib.util.spec_from_file_location('generator', ROOT/'ArtSource/generate_steak_crust_maps.py')
generator = importlib.util.module_from_spec(spec); spec.loader.exec_module(generator)
checks = 0


def check(value, label):
    global checks
    if not bool(value): raise AssertionError(label)
    checks += 1
    print('PASS:', label)


def smoothstep(a,b,x):
    t=np.clip((x-a)/(b-a),0,1)
    return t*t*(3-2*t)


def lerp(a,b,t):
    return np.asarray(a)+(np.asarray(b)-np.asarray(a))*t


def hash3(p):
    p=(p*.3183099+.173)%1*17
    return (p[...,0]*p[...,1]*p[...,2]*p.sum(axis=-1))%1


def noise3(p):
    q=np.floor(p);f=p-q;f=f*f*(3-2*f)
    a=lerp(hash3(q),hash3(q+[1,0,0]),f[...,0]);b=lerp(hash3(q+[0,1,0]),hash3(q+[1,1,0]),f[...,0])
    c=lerp(hash3(q+[0,0,1]),hash3(q+[1,0,1]),f[...,0]);d=lerp(hash3(q+[0,1,1]),hash3(q+[1,1,1]),f[...,0])
    return lerp(lerp(a,b,f[...,1]),lerp(c,d,f[...,1]),f[...,2])


def stable(original):
    fine=noise3(original*np.array([17,23,19])+np.array([3.1,7.7,11.4]))
    coarse=noise3(original*np.array([6,7,5])+np.array([8.7,2.1,4.6]))
    return lerp(fine,coarse,.75)


def response(b, data, stable_noise, oil=0):
    r,g,p=data.transpose(2,0,1)
    contact=np.clip(.52*g+.48*stable_noise,0,1)
    coverage=smoothstep(.04,.64,b+(contact-.5)*.70)*smoothstep(0,.14,b)
    roast=smoothstep(.12,1.02,b+(contact-.5)*.98)
    char=smoothstep(.95,1.68,b+(p-.5)*.60)
    color=lerp([.29,.103,.035],[.052,.016,.006],roast[...,None])*lerp(.78,1.20,r)[...,None]
    pit=smoothstep(.72,.93,p)*smoothstep(.48,1.18,b)*.17
    color=lerp(color,[.021,.012,.007],np.maximum(char*lerp(.50,.98,p),pit)[...,None])
    dry=lerp(.65,.89,p)
    glint=smoothstep(.36,.78,g)*(1-smoothstep(.58,.94,p))
    sm=np.clip(1-dry+np.clip(oil,0,1)*lerp(.08,.33,glint)-.06*char,.07,.62)
    strength=.62*lerp(.55,1,smoothstep(.08,.72,b))*lerp(1,.84,oil)
    return coverage,char,color,sm,strength


def normalize3(n):
    return n/np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-8)


def load(name):
    return np.asarray(Image.open(TEXTURES/(name+'.png')).convert('RGB'),dtype=np.float64)/255


def run():
    data,normal,height=generator.make_maps()
    same_data,same_normal,same_height=generator.make_maps()
    check(np.array_equal(data,same_data) and np.array_equal(normal,same_normal) and np.array_equal(height,same_height),'same seed reproduces exact maps and height')
    other,_,_=generator.make_maps(seed=generator.SEED+1)
    check(not np.array_equal(data,other),'different seed creates different organic pattern')
    packed=load('SteakSearedDetailMap'); nmap=load('SteakSearedDetailNormal')
    check(packed.shape==(512,512,3) and nmap.shape==packed.shape,'two 512x512 RGB detail textures')
    check(np.array_equal(generator.quantize(data),generator.quantize(packed)) and np.array_equal(generator.quantize(normal),generator.quantize(nmap)),'checked-in PNG bytes match generated values')
    for i,name in enumerate(('shade','contact','dry/char')):
        check(np.std(packed[:,:,i])>.10 and np.isfinite(packed[:,:,i]).all(),f'{name} channel has useful variation')
    for a,name in ((packed,'packed map'),(nmap,'normal map')):
        for axis in (0,1):
            boundary=np.mean(abs(np.take(a,0,axis=axis)-np.take(a,-1,axis=axis)))
            internal=np.mean(abs(np.diff(a,axis=axis)))
            check(boundary<1.6*internal,f'{name} wraps without a hard seam on axis {axis}')
    vector=nmap*2-1
    check(np.max(abs(np.linalg.norm(vector,axis=-1)-1))<.015,'quantized tangent normals have unit length')
    check(np.min(vector[:,:,2])>0.15 and np.median(vector[:,:,2])>.72,'strong microrelief remains forward-facing, not extreme grazing spikes')
    legacy=load('MeatCrustNormal')*2-1
    check(np.mean(np.linalg.norm(vector[:,:,:2],axis=-1))>np.mean(np.linalg.norm(legacy[:,:,:2],axis=-1)),'new normals are more pronounced than the old shared crust map')
    check(np.corrcoef(height.ravel(),data[:,:,0].ravel())[0,1]>.40,'raised detail correlates with shade; pores are not arbitrary painted speckles')
    y,x=np.mgrid[0:512,0:512]/511
    original=np.stack((x,np.full_like(x,.99),y),axis=-1)
    noise=stable(original)
    stages=[response(b,packed,noise) for b in (0,.18,.42,.8,1.25,1.8)]
    check(np.max(stages[0][0])==0,'unseared face never creates any crust')
    check(np.mean(stages[1][0])<.50 and np.std(stages[1][0])>.05,'early sear is uneven islands, not a fully painted face')
    check(np.std(stages[2][0])>.12,'mid-sear retains strong contact variation')
    check(all(np.all(b[0]>=a[0]-1e-12) for a,b in zip(stages,stages[1:])),'coverage progresses monotonically with actual browning')
    check(np.mean(stages[3][0])>.80 and np.mean(stages[3][1])<.20,'properly seared face has broad crust without premature char')
    check(np.mean(stages[5][1])>.85,'burnt stage genuinely blackens later')
    check(np.mean(stages[3][2][...,0])<.13 and np.mean(stages[3][2][...,0])> .045,'good-sear crust is rich brown rather than pale toast or premature black')
    check(np.std(stages[3][2][...,0])>.010,'good-sear color retains irregular contact islands')
    check(np.mean(stages[3][3])<.34 and np.std(stages[3][3])>.025,'dry crust is matte/rough and varies across pits')
    oiled=response(.8,packed,noise,oil=1)
    check(np.all(oiled[3]>=stages[3][3]-1e-12) and np.std(oiled[3]-stages[3][3])>.025,'actual oil-film adds selective glossy islands, not uniform sheen')
    check(np.max(oiled[3])<=.62 and oiled[4]>.50,'oil stays bounded and does not erase normal relief')
    check(np.array_equal(noise[80:160,100:200],stable(original[80:160,100:200])),'same original coordinates preserve pattern after slice/reload')
    check(all(np.isfinite(s[2]).all() and (s[2]>=0).all() for s in stages),'bounded finite crust color at all stages')
    for name,is_normal in [('SteakSearedDetailMap',False),('SteakSearedDetailNormal',True)]:
        meta=(TEXTURES/(name+'.png.meta')).read_text()
        check('sRGBTexture: 0' in meta and 'enableMipMap: 1' in meta and 'wrapU: 0' in meta and 'wrapV: 0' in meta and f'textureType: {int(is_normal)}' in meta,f'{name}: linear, mipmapped, repeat, correct import type')
    shader=SHADER.read_text();material=MATERIAL.read_text()
    check('half enhancedSteak=steak*step(.5,_SteakSearedDetailEnabled);' in shader and '_SteakSearedDetailEnabled("Steak sear detail A/B", Range(0,1)) = 0' in shader,'enhancement gated only to steak and default legacy fallback')
    check('float b=max(_Browning,edge*_FaceCut);' in shader and 'SteakSearResponse(b,crustData,stableContact' in shader,'shader receives actual historic face browning including real crust edge')
    check('Noise3(original*float3(17,23,19)' in shader and '_Time' not in shader,'mask anchored in original volume, no frame-time noise')
    check('crumbNormal=UnpackNormalScale(SAMPLE_TEXTURE2D(_CrustNormal,sampler_CrustNormal,i.uv)' in shader,'existing coating sampler preserved')
    check('available ? 1f : 0f' in material and 'meat || name == "ChickenFood" || name == "SalmonFood"' in material,'material opts in only with both steak assets; other proteins keep prior maps')
    print(f'Steak crust art: {checks}/{checks} checks passed')
    return packed,vector,noise


def swatches(out,data,normals,noise):
    # Simple offline directional swatch (no Unity lights, tone mapper or pbr
    # implementation). Makes the relative mask/normal/roughness change visible.
    raw=load('MeatGrain')
    raw=np.array(Image.fromarray(generator.quantize(raw)).resize((512,512)),dtype=float)/255
    raw=raw*np.array([.56,.19,.16])
    light=normalize3(np.array([-.45,-.35,.82]));view=np.array([0.,0.,1.]);half=normalize3(light+view)
    bg=Image.new('RGB',(1260,610),(26,32,31));d=ImageDraw.Draw(bg)
    try:
        title=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',23)
        font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',15)
    except OSError: title=font=ImageFont.load_default()
    d.text((24,12),'COOKER  •  STEAK SEAR MATERIAL STUDY',font=title,fill=(245,238,222))
    d.text((24,45),'Offline texture swatches — not a Unity screenshot',font=font,fill=(188,201,191))
    stages=[('Raw / b=0',0,0),('Early contact / b=.18',.18,0),('Mid sear / b=.42',.42,0),('Good sear / b=.8 (dry)',.8,0),('Good sear / b=.8 (butter)',.8,1),('Burnt / b=1.8',1.8,0)]
    for i,(label,b,oil) in enumerate(stages):
        cov,char,col,sm,strength=response(b,data,noise,oil)
        normal=normalize3(lerp(np.array([0,0,1]),normalize3(normals*np.array([strength,strength,1])),cov[...,None]))
        albedo=lerp(raw,col,cov[...,None]);ndotl=np.clip(normal@light,0,1)
        spec=np.power(np.clip(normal@half,0,1),lerp(12,75,sm)+1)*lerp(.025,.16,sm)*cov
        linear=np.clip(albedo*(.48+.65*ndotl[...,None])+spec[...,None],0,1)
        display=np.power(linear,1/2.2)
        # Narrow roughness preview stripe at bottom of each material patch.
        patch=Image.fromarray(generator.quantize(display)).resize((385,220),Image.Resampling.LANCZOS)
        x=24+(i%3)*410;y=78+(i//3)*260
        bg.paste(patch,(x,y));d.text((x,y+225),label,font=font,fill=(248,240,225))
    bg.save(out)

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--preview',type=Path);args=parser.parse_args()
    data,normal,noise=run()
    if args.preview:swatches(args.preview,data,normal,noise);print('Wrote offline preview:',args.preview)
