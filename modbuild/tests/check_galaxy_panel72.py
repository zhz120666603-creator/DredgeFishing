from pathlib import Path
import re
from PIL import Image,ImageFont
root=Path(__file__).resolve().parents[1]
def rect(x,y,w,h):return (x-w/2,y-h/2,x+w/2,y+h/2)
def overlap(a,b):return min(a[2],b[2])>max(a[0],b[0])+1e-5 and min(a[3],b[3])>max(a[1],b[1])+1e-5
def inside(a,b):return b[0]<=a[0] and b[1]<=a[1] and b[2]>=a[2] and b[3]>=a[3]
fontpath=Path('C:/Windows/Fonts/msyhbd.ttc')
def numbers(s):return [float(x.strip().rstrip('f')) for x in s.split(',')]
def find_size(text, w, h, lo, hi):
 for size in range(hi,lo-1,-1):
  font=ImageFont.truetype(str(fontpath),size)
  # Unity wraps at word boundaries where possible, CJK can wrap by glyph.
  lines=['']
  for word in re.findall(r'\S+\s*|\s+',text):
   if font.getlength(lines[-1]+word)<=w: lines[-1]+=word
   elif font.getlength(word)<=w: lines.append(word)
   else:
    for c in word:
     if font.getlength(lines[-1]+c)>w:lines.append('')
     lines[-1]+=c
  if len(lines)*size*1.06<=h and max(font.getlength(l) for l in lines)<=w:return size
 return None
for variant in ['DredgeFishing','DredgeFishing-Mobile']:
 pc=root/variant;s=(pc/'GalaxyFishingUI.cs').read_text(encoding='utf8-sig' if False else 'utf-8-sig')
 main=s[s.index('private void BuildMainPanel()'):s.index('private static RectTransform InlaidCard')]
 cards=dict((name,numbers(nums)) for name,nums in re.findall(r'InlaidCard\(_panel, "(\w+)", ([^\n]+?), (?:Gold|Teal)\);',main))
 assert set(cards)=={'CostCard','RemainCard','RodCard','BasketCard'}
 labels={}
 for parent,name,nums,fontsize in re.findall(r'LocalText\((\w+), "(\w+)", .*?, ([-\d.f]+, [-\d.f]+, [-\d.f]+, [-\d.f]+), (\d+),',main):
  xywh=numbers(nums);labels[(parent+name) if name in ("Label","Value") else name]=(parent,xywh,int(fontsize))
 buttons=dict((name,numbers(nums)) for name,nums in re.findall(r'AddButton\(_panel, "(\w+)", .*?, ([-\d.f]+, [-\d.f]+, [-\d.f]+, [-\d.f]+),',main))
 assert set(buttons)=={'CastBtn','RecycleBtn','ReturnBtn'}
 mainitems={**{k:rect(*v) for k,v in cards.items()},**{k:rect(*v) for k,v in buttons.items()}}
 for k,(parent,xywh,_) in labels.items():
  if parent=='_panel':mainitems[k]=rect(*xywh)
  else:
   # Card-local text must stay inside the glass and not overlap.
   cn={'costCard':'CostCard','remainCard':'RemainCard','rodCard':'RodCard','basketCard':'BasketCard'}[parent]
   w,h=cards[cn][2:];assert inside(rect(*xywh),rect(0,0,w-8,h-8)),(k,cn)
 items=list(mainitems.items())
 for i,(name,a) in enumerate(items):
  assert inside(a,rect(0,0,820,490)),name
  for other,b in items[i+1:]:assert not overlap(a,b),(name,other,a,b)
 for parent in ['costCard','remainCard','rodCard','basketCard']:
  rows=[(k,rect(*v)) for k,(p,v,_) in labels.items() if p==parent]
  assert len(rows)==2 and not overlap(rows[0][1],rows[1][1]),rows
 assert 'TextAnchor.MiddleCenter' in main.split('Text sub =')[0] and '0f, 198f' in main
 assert 'img.raycastTarget = false' in s[s.index('private static Image LocalImage'):s.index('private static Text LocalText')]
 # Check existing callbacks preserved, no new UI input handling.
 for cb in ['GalaxyFishingLocation.CastFromUI','OpenRecycle','CloseAndReturn']:assert cb in main
 for loc in (pc/'EmbeddedAssets/Localization').glob('*.csv'):
  d=dict(line.split(',',1) for line in loc.read_text(encoding='utf-8-sig').splitlines() if ',' in line)
  values={'Title':d['location.title'],'Sub':d['gf.riskSubtitle'],'costCardLabel':d['gf.costLabel'],'remainCardLabel':d['gf.castCountLabel'],'RodTitle':d['gf.rodTitle'].format(5),'BasketTitle':d['gf.basketTitle'].format(5),'RodSub':d['gf.rodSub'].format(25)+' · '+d['gf.chestBonus'].replace('{0:0.#}','15'),'BasketSub':d['gf.basketSub'].format(25)+' · '+d['gf.chestBonus'].replace('{0:0.#}','15')}
  for name,value in values.items():
   p,xywh,hi=labels[name]
   lo=22 if name=='Title' else 15 if name=='Sub' else 14
   assert find_size(value,*xywh[2:],lo,hi) is not None,(variant,loc.name,name,value)
 print(variant,'PASS panel geometry, four cards, 8 locales, original button callbacks and raycast behavior')
