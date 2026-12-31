from pathlib import Path
from PIL import Image
import re
root=Path(__file__).resolve().parents[1]
old=root.parent/'备份/v3.47.72-relic-vault-chest-art-before'
def block(s,m):
 start=s.index(m);i=s.index('{',start);n=0
 for j in range(i,len(s)):
  n+=(s[j]=='{')-(s[j]=='}')
  if not n:return s[start:j+1]
 raise AssertionError(m)
def rect(x,y,w,h):return (x-w/2,y-h/2,x+w/2,y+h/2)
def overlap(a,b):return max(a[0],b[0])<min(a[2],b[2]) and max(a[1],b[1])<min(a[3],b[3])
def inside(a,b):return b[0]<=a[0]<=a[2]<=b[2] and b[1]<=a[1]<=a[3]<=b[3]
def bounds(im,k):return im.getchannel('A').point(lambda x:255 if x>=k else 0).getbbox()
for variant in ('DredgeFishing','DredgeFishing-Mobile'):
 pc=root/variant
 s=(pc/'TideRoomRelics.cs').read_text(encoding='utf-8-sig')
 oldsrc=(old/'TideRoomRelics.cs').read_text(encoding='utf-8-sig')
 build=block(s,'private void BuildRelicChestModal()')
 for func in ('private static List<TreasureDef> CollectPlaceableRelics()', 'private void UpdateRelicChestModal(', 'private void PlaceRelicFromChest(', 'private void CloseRelicChestModal()'):
  assert block(s,func).replace('RelicChestPanelCY - RelicChestPanelH','576f - RelicChestPanelH')==block(oldsrc,func),func
 # v3.47.78: the player requested the exact v3.47.72 chest appearance back, temporarily.
 assert 'RelicChestPanelW = 1300f' in s and 'RelicChestPanelH = 975f' in s
 assert 'room_chest_open.png' in build and 'room_relic_vault.png' not in build and 'altar_panel.png' not in build
 assert not (pc/'EmbeddedAssets/Textures/UI/room_relic_vault.png').exists()
 asset=pc/'EmbeddedAssets/Textures/UI/room_chest_open.png'
 assert Image.open(asset).size==(1773,1330) and Image.open(asset).mode=='RGBA'
 import hashlib
 blob=asset.read_bytes()
 assert hashlib.sha1(b'blob '+str(len(blob)).encode()+b'\x00'+blob).hexdigest()=='9232e7686d3e88da1247cc8f9136b4d0325e8c5d'
 assert 'RelicChestCols = 5' in s and 'RelicChestRows = 2' in s
 assert 'float gridX0 = panelLeft + RelicChestPanelW * 0.175f;' in build
 assert 'float gridY0 = panelTop + RelicChestPanelH * 0.395f;' in build
 assert 'float gridW = RelicChestPanelW * 0.65f;' in build and 'float gridH = RelicChestPanelH * 0.255f;' in build
 assert 'if (pages > 1)' in build and 'EmptyDiamond' not in build and 'VaultHint' not in build
 # The existing click/placement, selection visuals, and modal toggle are restored exactly.
 assert block(s,'private void BuildRelicChestCell(')==block(oldsrc,'private void BuildRelicChestCell(')
 assert block(s,'private void OpenRelicChest()')==block(oldsrc,'private void OpenRelicChest()')
 outer=rect(1024,576,1300,975);canvas=(0,0,2048,1152)
 items=[rect(1024,46,560,54),rect(1354,46,52,52)]
 gx=outer[0]+1300*.175;gy=outer[1]+975*.395;gw=1300*.65;gh=975*.255
 grid=[];w=(gw-12*4)/5;h=(gh-10)/2
 for row in range(2):
  for col in range(5):
   cell=rect(gx+w/2+col*(w+12),gy+h/2+row*(h+10),w,h)
   assert inside(cell,outer);grid.append(cell)
 for n in range(14):
  pages=max(1,(n+9)//10)
  for page in range(pages):
   expected=list(range(page*10,min(n,(page+1)*10)))
   assert len(expected)<=10
   chosen=grid[:len(expected)]
   if n==0:chosen=[rect(1024,gy+gh*.5,700,86)]
   for cell in chosen:assert inside(cell,outer)
   if pages>1:chosen=chosen+[rect(838,1092,160,42),rect(1210,1092,160,42),rect(1024,1092,180,36)]
   a=items+chosen
   for i,x in enumerate(a):
    assert inside(x,canvas),x
    for y in a[i+1:]:assert not overlap(x,y),(n,page,x,y)
 for f in (pc/'EmbeddedAssets/Localization').glob('*.csv'):
  d=dict(l.split(',',1) for l in f.read_text(encoding='utf-8-sig').splitlines() if ',' in l)
  assert d['room.relicVaultHint'] and d['room.relicVaultEmptyNote']
 for key in ['wood','stone','silver','gold','aberrant']:
  for suffix in ['','_u']:
   rel=f'EmbeddedAssets/Textures/Items/chest_{key}{suffix}.png'
   a=Image.open(old/rel).convert('RGBA');b=Image.open(pc/rel).convert('RGBA')
   assert a.size==b.size==(486,324)
   o,n=bounds(a,4),bounds(b,4);ow,oh=o[2]-o[0],o[3]-o[1];nw,nh=n[2]-n[0],n[3]-n[1]
   assert nw>=ow and nh>=oh and max(nw/486,nh/324)>.94 and abs((nw/nh)/(ow/oh)-1)<.025
   assert n[0]>=3 and n[1]>=3 and n[2]<=483 and n[3]<=321
   assert 315<=n[3]<=321
   if variant.endswith('Mobile'):assert (pc/rel).read_bytes()==(root/'DredgeFishing'/rel).read_bytes()
 print(variant,'PASS restored original chest art 0–13 items and unchanged ownership/placement; 10 chest sprites preserve grid and aspect')
