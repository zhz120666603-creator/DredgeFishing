from pathlib import Path
import csv,re,collections
root=Path(__file__).resolve().parents[2] if "__file__" in globals() else Path.cwd().parent
p=root/"modbuild/DredgeFishing"
rows=list(csv.DictReader((root/"设计/畸变素材重制/逐鱼掉落表.csv").open(encoding="utf-8-sig")))
data=(p/"DredgeReworkData.g.cs").read_text(encoding="utf-8-sig")
def fields(line):return dict((k,v.strip('"')) for k,v in re.findall(r'(\w+)=("[^"]*"|[^, }]+)',line))
mats={d["FishId"]:d for d in map(fields,filter(lambda l:l.startswith("new MaterialDef"),data.splitlines()))}
crafted={d["Id"]:d for d in map(fields,filter(lambda l:l.startswith("new CraftedDef"),data.splitlines()))}
assert len(mats)==len(rows)==133 and len(crafted)==16
group={"观测":"observe","切割":"cut","供能":"energy","支撑":"support","覆膜":"membrane","牵引":"traction","传动":"drive","黏合":"adhesive"}
for r in rows:
 d=mats[r["鱼ID"]];w,h=map(int,r["宽高"].split("×"));mask=r["占格掩码（逐行）"].replace("/","")
 assert (d["W"],d["H"],d["Mask"],d["Value"],d["FarmNights"],d["UseGroup"])==(str(w),str(h),mask,r["基础价"],r["每件养殖夜数"] or "0",group[r["工艺用途"]])
 assert len(mask)==w*h and mask.count("1")==int(r["格数"])
 assert d["Id"]=="dredge_mat_spec_"+r["鱼ID"].removeprefix("dredge_")
 assert (p/"EmbeddedAssets/Textures/Items"/(d["FallbackSprite"]+".png")).is_file(),d
assert sum(int(d["FarmNights"])>0 for d in mats.values())==16
src=(p/"DredgeCraftMachines.cs").read_text(encoding="utf-8-sig")
recipes={}
for line in src.splitlines():
 if 'ProductId = "dredge_craft_v2_' not in line:continue
 name=re.search(r'ProductId = "([^"]+)"',line)[1]
 recipe=re.findall(r'Spec\("([^"]+)", 1\)',line) or re.findall(r'Purpose\("([^"]+)"\)',line)
 assert recipe
 recipes[name]=recipe
assert recipes.keys()==crafted.keys()
byid={d["Id"]:d for d in mats.values()}
def orientations(d):
 w,h=int(d["W"]),int(d["H"])
 cells={(i%w,i//w) for i,x in enumerate(d["Mask"]) if x=="1"}
 found=set()
 for _ in range(4):
  cells={(x-min(x for x,y in cells),y-min(y for x,y in cells)) for x,y in cells}
  found.add(tuple(sorted(cells)))
  cells={(-y,x) for x,y in cells}
 return found
def fits(ids,W=9,H=4):
 choices=[]
 for id in ids:
  ps=set()
  for cells in orientations(byid[id]):
   for dx in range(W-max(x for x,y in cells)):
    for dy in range(H-max(y for x,y in cells)):
     ps.add(sum(1<<((y+dy)*W+x+dx) for x,y in cells))
  choices.append(ps)
 choices.sort(key=len)
 def rec(i,used):
  if i==len(choices):return True
  return any(not x&used and rec(i+1,x|used) for x in choices[i])
 return rec(0,0)
for name,rec in recipes.items():
 if len(rec)==3:
  assert all(id in byid for id in rec),(name,rec)
  assert fits(rec),(name,"requires more than 9x4")
 else:
  assert len(rec)==2 and all(g in group.values() for g in rec)
  for g in rec:assert any(d["UseGroup"]==g and 12<=int(d["Value"])<=39 for d in mats.values()),(name,g)
for lo,hi,min_count in [(12,39,6),(40,79,5),(50,146,5)]:
 pool=[d for d in mats.values() if lo<=int(d["Value"])<=hi];assert len(pool)>=min_count and len({d["UseGroup"] for d in pool})>=2
assert all(sum(1 for d in mats.values() if d["UseGroup"]==g and int(d["Value"])<=50)>0 for g in group.values())
keys={f"item.{d['Id']}.{suffix}" for d in [*mats.values(),*crafted.values()] for suffix in ["name","desc","flavor"]}
keys|={"machine.rework.withdraw","machine.rework.withdrawHint","machine.rework.withdrawResult","rework.tool.uses","rework.tool.frosted","rework.tool.sawed","rework.tool.bagfull","rework.tool.probed"}
for lang in ("zh","en","de","es","fr","ja","pl","ru"):
 loc=list(csv.reader((p/"EmbeddedAssets/Localization"/f"{lang}.csv").open(encoding="utf-8-sig")))
 counts=collections.Counter(row[0] for row in loc if row)
 assert all(counts[k]==1 for k in keys),(lang,[k for k in keys if counts[k]!=1])
from PIL import Image
from hashlib import sha256
seen=set()
thin=[]
for d in [*mats.values(),*crafted.values()]:
    key=d["Id"]
    w,h=int(d["W"]),int(d["H"])
    mask=d.get("Mask","1"*(w*h))
    for folder,name in [("Items",key),("UI","guide_"+key)]:
        path=p/"EmbeddedAssets/Textures"/folder/(name+".png")
        with Image.open(path) as img:
            assert img.mode=="RGBA" and img.getchannel("A").getextrema()==(0,255),key
            if folder=="UI":continue
            assert img.size==(w*64,h*64),key
            digest=sha256(img.tobytes()).digest()
            assert digest not in seen,key
            seen.add(digest)
            for j,c in enumerate(mask):
                x=j%w*64;y=j//w*64
                coverage=4096-img.getchannel("A").crop((x,y,x+64,y+64)).histogram()[0]
                assert (coverage>=100 if c=="1" else coverage==0),(key,j,coverage)
                if c=="1" and coverage<250:thin.append((key,j,coverage))
print("PASS 133 materials, 16 products, 149 guide plates, unique textures and exact masks",thin)
