from pathlib import Path
import csv,re
p=Path(__file__).resolve().parents[1]/"DredgeFishing"
defs=(p/"DredgeReworkData.g.cs").read_text(encoding="utf-8-sig")
tools=(p/"DredgeReworkTools.cs").read_text(encoding="utf-8-sig")
materials=(p/"DredgeMaterials.cs").read_text(encoding="utf-8-sig")
guide=(p/"generated/GuideEntries.g.cs").read_text(encoding="utf-8-sig")
for slug in ["octomouth_bow","twin_spear","eye_probe"]:
 line=next(l for l in defs.splitlines() if 'Id="dredge_craft_v2_'+slug+'"' in l)
 assert 'BaseType="LUXURY_ITEM"' in line and 'IsWeaponOrTool=false' in line and 'Uses=0' in line
 assert 'dredge_craft_v2_'+slug in materials
 for lang in ["zh","en","de","es","fr","ja","pl","ru"]:
  rows=dict(row[:2] for row in csv.reader((p/"EmbeddedAssets/Localization"/(lang+".csv")).open(encoding="utf-8-sig")) if len(row)>=2)
  assert "item.dredge_craft_v2_"+slug+".desc" in rows
for slug,uses in [("frost_sprayer",3),("resonant_saw",3),("living_lockpick",5)]:
 line=next(l for l in defs.splitlines() if 'Id="dredge_craft_v2_'+slug+'"' in l)
 assert 'BaseType="TOOL"' in line and f'Uses={uses}' in line
assert "UseProbe" not in tools and "CanProbe" not in tools
assert "ApplyFishingCollectible(item)" in materials and "item.onActivateSlotItemFunc = null;" in materials
assert "!GalaxyFishingUI.IsAtGalaxyLocation() && Owned(tool)" in tools
assert "pick.identifier == ReworkLockpickId && GalaxyFishingUI.IsAtGalaxyLocation()" in materials
assert guide.count("纯交易收藏品；无主动效果，不参与钓鱼。")==6
print("three collection items non-usable; three retained tools restricted outside fishing; guide and eight locales verified")
