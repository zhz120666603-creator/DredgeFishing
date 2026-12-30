"""Static guide/locales check. No game process or save data is touched."""
from pathlib import Path
import collections
import re

p=Path(__file__).resolve().parents[1]/"DredgeFishing"
source=(p/"ForgeGuide.cs").read_text(encoding="utf-8-sig")
generated=(p/"generated/GuideEntries.g.cs").read_text(encoding="utf-8-sig")
loc=(p/"Loc.cs").read_text(encoding="utf-8-sig")
languages=("zh","en","ru","de","ja","fr","es","pl")
rows=[re.findall(r'"([^"]*)"',line) for line in generated.splitlines() if "new []" in line]
fish=rows[:133]
recipes=rows[133:150]
assert len(fish)==133 and all(len(r)>=12 for r in fish)
assert len(recipes)==17 and all(len(r)==3 for r in recipes)
assert len({r[11] for r in fish})==133
recipe_names={r[0] for r in recipes}
type_ids={r[4] for r in fish}
assert all(set(r[10].split("、"))<=recipe_names for r in fish)
for rec in recipes[:-1]:
    assert all((token.isdecimal() and 1<=int(token)<=133) or token in type_ids for token in rec[1].split())
assert generated.count("纯交易收藏品；无主动效果，不参与钓鱼。")==6
recipe_ids=re.findall(r'"([^"]+)"',re.search(r'static readonly string\[\] recipeIds=\{([^}]+)',source).group(1))
assert len(recipe_ids)==17 and len(set(recipe_ids))==17
appearance={"guide.appearance."+r[11] for r in fish}
fish_names={"fish."+r[11]+".name" for r in fish}
material_names={"item.dredge_mat_spec_"+r[11][len("dredge_"):] + ".name" for r in fish}
material_fields={name.rsplit(".",1)[0]+"."+field for name in material_names for field in ("name","desc","flavor")}
recipe_fields={"item."+i+"."+field for i in recipe_ids for field in ("name","desc","flavor")}
machine_fields={"item.dredge_mach_"+m+"."+field for m in ("curio","armory","boxpress") for field in ("name","desc","flavor")}
dismantle={"machine.rework."+k for k in ("dismantleConfirm","dismantleBlocked","dismantleReady","dismantleHint")}
guide={"guide."+key for key in re.findall(r'\bL\("([^"]+)"',source)}
guide|={"guide.tab."+i for i in ("intro","curio","armory","box","farm")}
guide|={"guide.open","guide.catalog.all","guide.merchant"}
type_keys={"machine.use."+i for i in ("observe","cut","energy","support","membrane","traction","drive","adhesive")}
book={"forgebook."+i for i in ("name","desc","story")}
required=appearance|fish_names|material_fields|recipe_fields|machine_fields|dismantle|guide|type_keys|book

def read_file(path):
    result={}
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        if not raw.strip() or raw.lstrip().startswith("#") or "," not in raw:
            continue
        key,val=raw.split(",",1)
        key=key.strip(); val=val.strip()
        if val.startswith('"') and val.endswith('"'):
            val=val[1:-1].replace('""','"')
        assert key not in result,(path.name,"duplicate key",key)
        result[key]=val
    return result

files={lang:read_file(p/"EmbeddedAssets"/"Localization"/(lang+".csv")) for lang in languages}
for lang,table in files.items():
    assert set(table)==set(files["zh"]),(lang,"key parity",sorted(set(table)^set(files["zh"])))
    assert required<=table.keys(),(lang,"missing guide data",sorted(required-table.keys()))
    assert all(table[k].strip() for k in required),(lang,"blank guide data",[k for k in required if not table[k].strip()])
    assert len({table[k] for k in material_names})==133,(lang,"non-distinct materials")
    assert len({table["item."+i+".desc"] for i in recipe_ids[:8]})==8,(lang,"non-distinct curio descriptions")
    for key in guide|dismantle:
        expected=collections.Counter(re.findall(r"\{(\d+)\}",files["zh"][key]))
        actual=collections.Counter(re.findall(r"\{(\d+)\}",table[key]))
        assert actual==expected,(lang,key,"placeholder mismatch")
for r in fish:
    assert files["zh"]["guide.appearance."+r[11]]==r[9],("Chinese appearance changed",r[11])
    assert files["zh"]["item.dredge_mat_spec_"+r[11][len("dredge_"):]+".name"]==r[2],("material ID mismatch",r[11])
for recipe,recipe_id in zip(recipes,recipe_ids):
    assert files["zh"]["item."+recipe_id+".name"]==recipe[0],("recipe ID mismatch",recipe_id)
assert not (p/"EmbeddedAssets"/"Localization"/"ko.csv").exists()
assert "ModHelper.GetLocalized" in loc and 'Loc.T("fish."+r[11]+".name")' in source
assert 'Loc.T("guide."+key,args)' in source and 'string key=id==GuideGift.Id?' in source
# Chinese strings may be present only as internal recipe selector IDs, never rendered as UI labels.
ui_source="\n".join(line for line in source.splitlines() if not line.strip().startswith("static readonly string[] types="))
assert not re.search(r"[\u4e00-\u9fff]",ui_source),"hard-coded Chinese text in guide source"
print("Guide localization: 8 matching locales, 133 distinct materials and appearances, 17 recipe IDs; every required key and placeholder verified. Korean override path preserved.")
