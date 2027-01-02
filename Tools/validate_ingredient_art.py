"""Static authored-asset checks; Unity scene tests are intentionally separate."""
from pathlib import Path
import math,re,sys
import yaml
ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/'Assets/Assets/_Game'; directory=ASSETS/'Resources/CookerArt/Ingredients'
checks=0
def check(value,label):
 global checks
 if not value: raise AssertionError(label)
 checks+=1

def yaml_asset(p):return yaml.safe_load('\n'.join(p.read_text().splitlines()[3:]))['MonoBehaviour']
def asset_guid(p):return re.search(r'guid: ([0-9a-f]{32})',p.read_text()).group(1)
guids={asset_guid(m):Path(str(m)[:-5]) for m in ASSETS.rglob('*.meta') if re.search(r'guid: ([0-9a-f]{32})',m.read_text(errors='ignore'))}
profiles={};ids=set()
for file in sorted(directory.glob('*Data.asset')):
 d=yaml_asset(file);p=d['physicalProfile'];sid=p['stableId'];ref=d['appearanceProfile']['guid']
 check(p['enabled']==1 and p['version']==1 and sid not in ids and d['displayName'],f'{sid}: enabled unique authored identity');ids.add(sid)
 check(ref in guids and guids[ref].exists(),f'{sid}: authored appearance resolves');a=yaml_asset(guids[ref]);profiles[asset_guid(Path(str(file)+'.meta'))]=(d,a)
 check(d['appearance']==0 and len(a['shape'])>=1 and 13<=a['gridResolution']<=41,f'{sid}: generic shape not legacy ingredient enum')
 check(sum(d[k] for k in ('water','fat','protein','starch','sugar'))<=1.01,f'{sid}: physical composition bounded')
 dim=p['referenceDimensions'];mass=p['referenceMassGrams'];estimated=dim['x']*dim['y']*dim['z']*1000*p['densityGramsPerLiter']*p['geometryFillFraction']
 check(abs(estimated-mass)/mass<.10,f'{sid}: mass/density/proxy dimensions agree')
 check(all(l['power']>=1.2 and all(r>0 for r in l['radius'].values()) for l in a['shape']),f'{sid}: valid shaped lobes')
 for field in ('skinMap','skinNormal','cutMap','cutNormal','crustMap','crustNormal'):
  texture=guids.get(a[field]['guid']);check(texture is not None and texture.exists(),f'{sid}: {field} resolved')
  if 'Normal' in field:check('textureType: 1' in Path(str(texture)+'.meta').read_text(),f'{sid}: {field} imported as normal map')
 check(p['softeningFullTemperature']>p['softeningStartTemperature'] and p['burnStartTemperature']>p['browningStartTemperature'],f'{sid}: valid thermal ranges')
 check(p['aromaticReleaseRate']>=0,f'{sid}: authored aromatics input for future sauce')
cat=yaml_asset(directory/'FreeCookingCatalog.asset');footprints=[];count=0
for entry in cat['entries']:
 d,_=profiles[entry['ingredient']['guid']];size=d['physicalProfile']['referenceDimensions'];slot=entry['firstSlot'];spacing=entry['spacing']
 for i in range(entry['count']):
  x,z=slot['x']+i*spacing['x'],slot['y']+i*spacing['y'];w,h=size['x']/2,size['z']/2
  check(abs(x)+w<cat['counterSize']['x']/2 and abs(z)+h<cat['counterSize']['z']/2,'physical supply lies inside actual worktop')
  check(not any(abs(x-ox)<w+ow and abs(z-oz)<h+oh for ox,oz,ow,oh in footprints),'finite slots have nonoverlapping physical footprints')
  footprints.append((x,z,w,h));count+=1
check(count==7 and len(ids)==4,'four data-authored types, seven finite solid supplies')
blends=0
for entry in cat.get('blends',[]):
 blend=guids.get(entry['blend']['guid']);check(blend is not None and blend.exists(),'data-authored liquid blend resolves')
 d=yaml_asset(blend);parts=d['constituents'];check(d['stableId'] and d['supplyGrams']>0 and d['gramsPerSecond']>0,'finite liquid blend supply')
 check(abs(sum(part['fraction'] for part in parts)-1)<.01 and all(0<=part['ingredient']<=14 and part['fraction']>=0 for part in parts),'valid compositional constituent fractions')
 check(any(part['ingredient']==14 and part['fraction']>0 for part in parts),'stock has actual nonvolatile soluble mass')
 for i in range(entry['count']):
  slot,spacing=entry['firstSlot'],entry['spacing'];x,z=slot['x']+i*spacing['x'],slot['y']+i*spacing['y'];w=h=.075/2
  check(abs(x)+w<cat['counterSize']['x']/2 and abs(z)+h<cat['counterSize']['z']/2,'finite blend jar lies inside actual worktop')
  check(not any(abs(x-ox)<w+ow and abs(z-oz)<h+oh for ox,oz,ow,oh in footprints),"blend jar does not overlap produce supply")
  footprints.append((x,z,w,h));blends+=1
check(blends==1,'one finite authored stock jar')
calibration=yaml_asset(ASSETS/'Resources/CookerArt/TasteCalibration.asset');check(any(row['ingredient']==14 and all(v==0 for v in row['coefficients'].values()) for row in calibration['ingredients']),'generic soluble carrier explicit neutral base calibration')
print(f'Ingredient art assets: {checks}/{checks} checks passed; {len(ids)} unique profiles, {count} solid supplies, {blends} blend supply.')
