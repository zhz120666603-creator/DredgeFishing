import json,re
from pathlib import Path
base=Path(__file__).resolve().parents[1]
pc=base/'DredgeFishing'
mobile=base/'DredgeFishing-Mobile'
html=next((base.parent/'设计').rglob('渊骸行商造物手册.html')).read_text('utf8')
fish,recipes,info,_=json.JSONDecoder().raw_decode(html.split('const [fish,recipes,info,pics]=')[1])[0]
data=[re.findall(r'"([^"]*)"',l) for l in (pc/'generated/GuideEntries.g.cs').read_text('utf8').splitlines() if 'new []' in l]
assert fish==data[:133]
assert [r[:2] for r in recipes]==[r[:2] for r in data[133:150]]
for folder in (pc,mobile):
 s=(folder/'ForgeGuide.cs').read_text('utf8')
 for target in ('Hint(machineIds[g],245','Hint(machineIds[g],86','Art(MaterialId(r),698','Art(r[11],980','Art(recipeIds[id],1043','Hint(recipeIds[id],1043','Hint(MaterialId(r),698','Hint(MaterialId(r),x,y+2','Hint(MaterialId(r),x+9','EventTriggerType.PointerClick','EventTriggerType.PointerEnter','Step(-1)','Step(1)','page-list','void PagePicker()'):
  assert target in s,target
 z=(folder/'EmbeddedAssets/Localization/zh.csv').read_text('utf8')
 for key in ['腥潮工艺机','异骸军械台','旧日沉箱机','渊骸行商造物手册']:
  assert all(t in z for t in info[key])
entry=(mobile/'TideRoomEntry.cs').read_text('utf8')
assert 'LetterboxManager' not in entry and 'Screen.safeArea' in entry
assert 'LetterboxManager' in (pc/'TideRoomEntry.cs').read_text('utf8')
for w,h,left,right in [(2400,1080,136,0),(1920,1080,0,0),(2048,1536,0,0),(2560,1080,0,144),(1280,720,80,80)]:
 scale=min(w/1920,h/1080)
 for pos in [.03,.9368,.97]:
  x=min(min(w/2+960*scale,w-right)-70*scale,max(max(w/2-960*scale,left)+70*scale,w*pos))
  assert left+69*scale<=x<=w-right-69*scale
print('PASS: 133 HTML rows, 17 recipe IDs/inputs, 4 detail pairs, guide controls and 5 mobile viewport models')
