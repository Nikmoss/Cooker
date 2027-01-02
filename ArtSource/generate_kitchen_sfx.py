#!/usr/bin/env python3
"""Original procedural kitchen foley. No recordings, external samples, music or voices.

Render reproducibly: python ArtSource/generate_kitchen_sfx.py
Verify existing assets: python ArtSource/generate_kitchen_sfx.py --verify-only
Requirements: NumPy, SciPy (wavfile).
"""
from pathlib import Path
import math
import argparse
import uuid
import numpy as np
from scipy.io import wavfile

SR=32000
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"Assets/Assets/_Game/Resources/CookerAudio"
NAMESPACE=uuid.UUID("fbd0864a-0f38-4963-9ba0-6ba82c7ac5bf")

def rng(name):
    seed=int.from_bytes(name.encode("ascii"),"little") & 0xFFFFFFFFFFFFFFFF
    return np.random.default_rng(seed ^ 0xD078403194BF26D2)

def band(n,low,high,r):
    """Periodic soft bandpass noise; FFT filtering avoids loop filter tails."""
    f=np.fft.rfftfreq(n,1/SR)
    safe=np.maximum(f,1e-5)
    hp=(1+(low/safe)**8)**-.5 if low>0 else np.ones_like(f)
    lp=(1+(safe/high)**8)**-.5
    x=np.fft.irfft(np.fft.rfft(r.standard_normal(n))*hp*lp,n)
    x-=x.mean()
    return x/max(1e-8,np.sqrt(np.mean(x*x)))

def duration(sec): return max(3,round(sec*SR))

def env(n,attack,decay):
    t=np.arange(n)/SR
    return (1-np.exp(-t/max(attack,.00004)))*np.exp(-t/max(decay,.0001))

def noise_burst(sec,low,high,attack,decay,r):
    n=duration(sec)
    return band(n,low,high,r)*env(n,attack,decay)

def chirp_ring(sec,f0,f1,decay,attack=.0003):
    n=duration(sec);t=np.arange(n)/SR
    phase=2*np.pi*(f0*t+(f1-f0)*t*t/(2*sec))
    return np.sin(phase)*env(n,attack,decay)

def add(base,event,at,gain=1.,wrap=False):
    i=round(at*SR)
    if wrap:
        # Loops intentionally wrap the event tails across the seam.
        np.add.at(base,(np.arange(len(event))+i)%len(base),event*gain)
    else:
        start=max(0,i);end=min(len(base),i+len(event))
        if end>start:base[start:end]+=event[start-i:end-i]*gain

def glug(r,thick=False):
    sec=r.uniform(.055,.14) if not thick else r.uniform(.08,.19)
    f=r.uniform(230,540) if not thick else r.uniform(100,300)
    ring=chirp_ring(sec,f,f*r.uniform(.65,1.35),sec*.28,sec*.04)
    airy=noise_burst(sec,120 if thick else 230,1500 if thick else 2800,.003,sec*.24,r)
    return .66*ring+.32*airy

def droplet(r,low=320,high=900):
    sec=r.uniform(.017,.056);f=r.uniform(low,high)
    return .62*chirp_ring(sec,f,f*r.uniform(.65,1.7),sec*.24)+.23*noise_burst(sec,550,6800,.0007,sec*.16,r)

def periodic_base(sec,r,low,high,mod_rate=3.0):
    n=duration(sec)
    mod=np.clip(1+.12*band(n,.4,mod_rate,r),.60,1.50)
    return band(n,low,high,r)*mod

def pour(water=True):
    sec=3.4 if water else 3.8;r=rng("water-pour" if water else "oil-pour");n=duration(sec)
    if water:
        x=.50*periodic_base(sec,r,680,6800,4.0)+.20*periodic_base(sec,r,120,1100,2.4)
        for _ in range(24):add(x,glug(r),r.uniform(0,sec),r.uniform(.35,.8),True)
        for _ in range(92):add(x,droplet(r),r.uniform(0,sec),r.uniform(.08,.32),True)
    else:
        x=.46*periodic_base(sec,r,125,1550,2.1)+.14*periodic_base(sec,r,1700,4200,2.2)
        for _ in range(17):add(x,glug(r,True),r.uniform(0,sec),r.uniform(.44,1.00),True)
        for _ in range(47):add(x,droplet(r,130,450),r.uniform(0,sec),r.uniform(.05,.20),True)
    return x

def splash(hot=False):
    r=rng("splash-hot" if hot else "splash-cold");sec=.78 if hot else .57
    x=np.zeros(duration(sec))
    add(x,noise_burst(.28,100,1700,.0014,.050,r),0,.74)
    add(x,chirp_ring(.13,210,310,.026,.004),.015,.63)
    add(x,noise_burst(.22,900,9300,.0005,.045,r),.010,.42)
    for _ in range(19):
        at=r.uniform(.015,.38);add(x,droplet(r,180,1200),at,r.uniform(.065,.30)*math.exp(-at*4))
    if hot:
        add(x,noise_burst(.72,1800,10400,.003,.17,r),.024,.65)
        for _ in range(42):
            at=r.uniform(.04,.62);add(x,noise_burst(r.uniform(.009,.025),2100,11000,.0004,.005,r),at,
                                      .23*math.exp(-at*4))
    return x

def shell_crack():
    r=rng("shell-crack");x=np.zeros(duration(.53))
    # Stone/wood-like tap plus brittle shell fractures, not a punch/explosion.
    add(x,noise_burst(.045,170,3400,.00035,.009,r),.012,.78)
    add(x,chirp_ring(.075,510,420,.013),.012,.32)
    for at in [.016,.032,.050,.079,.114,.136]:
        add(x,noise_burst(.030,r.uniform(900,1700),9800,.00015,.0048,r),at,r.uniform(.23,.66))
        add(x,chirp_ring(.026,r.uniform(2000,4500),r.uniform(1200,2700),.004),at,.17)
    # The actual shell opening followed by viscous albumen dropping.
    add(x,noise_burst(.23,100,2100,.003,.042,r),.14,.47)
    add(x,glug(r,True),.167,.62)
    add(x,droplet(r,160,450),.244,.20)
    return x

def peel():
    r=rng("peel");x=np.zeros(duration(.47))
    for at in [.012,.052,.083,.135,.205,.251,.316]:
        add(x,noise_burst(.041,700,8600,.00045,.008,r),at,r.uniform(.23,.57))
        add(x,noise_burst(.075,280,2800,.006,.014,r),at+.008,.12)
    return x

def whisk():
    sec=3.2;r=rng("whisk");n=duration(sec)
    x=.11*periodic_base(sec,r,230,2300,3.8)
    # Individual hand strokes, a little out of rhythm, scraping wet bowl
    # curves with short metallic whisk contacts rather than a metronome.
    for j in range(12):
        at=(j*sec/12+r.uniform(-.04,.04))%sec
        add(x,noise_burst(.19,240,4800,.019,.052,r),at,r.uniform(.42,.72),True)
        add(x,glug(r,True),at+.035,r.uniform(.10,.30),True)
        if r.random()>.24:
            f=r.uniform(900,1800)
            add(x,chirp_ring(.071,f,f*.98,.016,.0015),at+.02,.13,True)
            add(x,noise_burst(.055,1400,8000,.003,.011,r),at+.012,.14,True)
    return x

def mixer():
    sec=3.2;r=rng("mixer-motor");n=duration(sec);t=np.arange(n)/SR
    x=.42*periodic_base(sec,r,180,2200,7)+.15*periodic_base(sec,r,2200,6500,4)
    for f,a in [(83,.19),(166,.15),(249,.09),(344,.09),(713,.055),(1082,.03)]:
        f=round(f*sec)/sec # exact loop period; mechanical partials, not music
        x+=a*np.sin(2*np.pi*f*t+r.uniform(0,2*np.pi))
    x*=np.clip(1+.06*band(n,.7,4.8,r),.72,1.28)
    return x

def crumbs():
    r=rng("crumbs");x=np.zeros(duration(.49))
    add(x,noise_burst(.28,900,7800,.018,.052,r),.012,.27)
    for _ in range(45):
        at=r.uniform(.008,.37)
        add(x,noise_burst(r.uniform(.009,.035),r.uniform(1100,1900),10600,.0005,.007,r),
            at,r.uniform(.07,.28)*math.exp(-at*2.7))
    return x

def wet_dip():
    r=rng("wet-dip");x=np.zeros(duration(.48))
    add(x,noise_burst(.22,100,2200,.008,.062,r),.018,.63)
    add(x,chirp_ring(.18,145,245,.050,.004),.015,.56)
    add(x,glug(r,True),.14,.35)
    for _ in range(8):add(x,droplet(r,130,460),r.uniform(.10,.39),.11)
    return x

def room_tone():
    sec=6.4;r=rng("ventilation");n=duration(sec);t=np.arange(n)/SR
    x=.65*periodic_base(sec,r,38,260,.8)+.31*periodic_base(sec,r,180,950,1.8)
    for f,a in [(50,.09),(100,.065),(150,.025)]:
        f=round(f*sec)/sec
        x+=a*np.sin(2*np.pi*f*t+r.uniform(0,2*np.pi))
    return x

def wood():
    r=rng("wood-click");x=np.zeros(duration(.14))
    add(x,noise_burst(.06,210,3900,.0004,.010,r),.006,.67)
    for f,a in [(310,.30),(725,.22),(1440,.11)]:
        add(x,chirp_ring(.075,f,f*.89,.014),.006,a)
    return x

def serve():
    r=rng("serve-tap");x=np.zeros(duration(.37))
    add(x,noise_burst(.095,190,4200,.0008,.015,r),.012,.68)
    add(x,chirp_ring(.18,1420,1390,.034),.014,.24)
    add(x,chirp_ring(.15,2310,2280,.025),.014,.11)
    add(x,noise_burst(.072,270,2400,.001,.012,r),.092,.32)
    return x

# (filename, renderer, loop, desired RMS). Runtime source gains are separate.
DESIGNS={
 "WaterPour":(lambda:pour(True),True,.18),
 "OilPour":(lambda:pour(False),True,.16),
 "SplashCold":(lambda:splash(False),False,.13),
 "SplashHot":(lambda:splash(True),False,.14),
 "EggCrack":(shell_crack,False,.14),
 "EggPeel":(peel,False,.12),
 "Whisk":(whisk,True,.16),
 "MixerMotor":(mixer,True,.19),
 "Crumbs":(crumbs,False,.13),
 "WetDip":(wet_dip,False,.13),
 "RoomTone":(room_tone,True,.11),
 "WoodClick":(wood,False,.11),
 "ServeTap":(serve,False,.12),
}

def finish(x,loop,target):
    # Gentle compression rounds transient peaks and leaves dynamic contrasts.
    x=np.tanh(.75*x)
    x-=np.mean(x)
    if loop:
        # Cyclic signal already; choose a quiet smooth seam so the exact PCM
        # transition is below typical within-loop derivatives.
        diff=x-np.roll(x,1)
        slope=np.roll(diff,-1)-diff
        idx=int(np.argmin(np.abs(diff)+.30*np.abs(slope)+.02*np.abs(x)))
        x=np.roll(x,-idx)
    else:
        a=min(duration(.002),len(x)//4);b=min(duration(.035),len(x)//3)
        x[:a]*=np.linspace(0,1,a);x[-b:]*=np.linspace(1,0,b)
        # Recenter under a second endpoint fade: quiet start/end exactly zero.
        x-=x.mean();x[:a]*=np.linspace(0,1,a);x[-b:]*=np.linspace(1,0,b)
    rms=np.sqrt(np.mean(x*x))
    gain=min(target/max(rms,1e-8),.86/max(np.max(np.abs(x)),1e-8))
    return np.round(x*gain*32767).astype(np.int16)

def meta(name):
    guid=uuid.uuid5(NAMESPACE,name).hex
    return f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: {SR}
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""

def render():
    OUT.mkdir(parents=True,exist_ok=True)
    for name,(make,loop,target) in DESIGNS.items():
        wavfile.write(OUT/(name+".wav"),SR,finish(make(),loop,target))
        (OUT/(name+".wav.meta")).write_text(meta(name),encoding="utf-8")

def verify():
    checks=0
    for name,(_,loop,target) in DESIGNS.items():
        rate,pcm=wavfile.read(OUT/(name+".wav"))
        assert rate==SR and pcm.dtype==np.int16 and pcm.ndim==1,name+" format"
        checks+=1
        x=pcm.astype(float)/32767
        rms=float(np.sqrt(np.mean(x*x)));peak=float(np.max(np.abs(x)))
        assert .018<rms<.24 and .09<peak<.90,name+" level"
        checks+=1
        assert abs(float(np.mean(x)))<.003,name+" DC"
        checks+=1
        if loop:
            seam=abs(float(x[0]-x[-1]));normal=float(np.percentile(np.abs(np.diff(x)),95))
            assert seam<=max(.001,normal*.65),name+" loop seam"
            assert len(x)>2*SR,name+" loop length"
            checks+=2
            detail=f"seam {seam:.6f} (normal p95 {normal:.5f})"
        else:
            assert abs(float(x[0]))<1e-6 and abs(float(x[-1]))<1e-6,name+" endpoints"
            assert len(x)<SR,name+" one-shot length"
            checks+=2
            detail="zero endpoints"
        assert (OUT/(name+".wav.meta")).read_text()==meta(name),name+" importer"
        checks+=1
        print(f"PASS {name:11} {len(x)/SR:5.2f}s RMS {20*np.log10(rms):5.1f} dBFS peak {20*np.log10(peak):5.1f} dBFS {detail}")
    def bands(name):
        rate,pcm=wavfile.read(OUT/(name+".wav"))
        x=pcm.astype(float)
        f=np.fft.rfftfreq(len(x),1/rate)
        power=np.abs(np.fft.rfft(x))**2
        total=power.sum()
        return np.sum(f*power)/total,power[f>=2000].sum()/total,power[f<1000].sum()/total
    water,oil=bands("WaterPour"),bands("OilPour")
    cold,hot=bands("SplashCold"),bands("SplashHot")
    crack,peel=bands("EggCrack"),bands("EggPeel")
    crumbs,dip=bands("Crumbs"),bands("WetDip")
    room=bands("RoomTone")
    assert water[0]>2*oil[0] and water[1]>oil[1]+.3,"water/oil spectral distinction"
    checks+=1
    assert hot[1]>cold[1]+.3,"hot splash hiss differs from cold plop"
    checks+=1
    assert peel[1]>crack[1]+.2,"dry brittle peel differs from wet crack"
    checks+=1
    assert crumbs[1]>dip[1]+.5,"dry crumbs vs wet dip texture"
    checks+=1
    assert room[2]>.95,"room tone kept low-frequency and non-masking"
    checks+=1
    print("PASS five spectral distinction checks (water/oil, cold/hot, crack/peel, crumbs/dip, ventilation)")
    print(f"Kitchen SFX: {checks}/{checks} checks passed, {len(DESIGNS)} original sounds")

if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("--verify-only",action="store_true");args=p.parse_args()
    if not args.verify_only:render()
    verify()
