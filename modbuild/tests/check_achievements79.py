from pathlib import Path
import re,csv,tempfile,subprocess
root=Path(__file__).resolve().parents[1];old=root.parent/'备份/v3.47.78-成就扩展前'
code=r'''
using System;
using System.Collections.Generic;
using System.Text;
namespace DredgeFishing {
class AchDef {public string Id,Cat,Stat,IconKey;public int Target,Points,Order;}
class SaveManager {public static bool IsDecoding;}
class TideRoomState {public static bool IsReadyForSave=true;}
class DredgeMaterials {
 public const string OldSealedBoxId="sealed";
 public static object CraftedOf(string s)=>s!=null&&s.StartsWith("craft_")?new object():null;
}
class FishingTools {
 public const string RodId="rod",BasketId="tank";
 public static int Rod,Tank;
 public static int GetOwnedLevel(string id)=>id==RodId?Rod:Tank;
}
public static partial class FishAchievements {
 private sealed class ExtraDef {
  public string Id,Stat,Icon;public int Target,Points;
  public ExtraDef(string id,string stat,int target,int points,string icon){Id=id;Stat=stat;Target=target;Points=points;Icon=icon;}
 }
 public const string CatMile="mile";
 private static List<AchDef> defs=new List<AchDef>();
 private static void AddDef(AchDef d)=>defs.Add(d);
 private static int saves,evals;
 static void EnsureLoaded(){}
 static void Evaluate(bool silent){evals++;}
 static void SaveIfReady(){saves++;}
 static int ParseInt(string[] a,int i)=>i>=a.Length?0:int.TryParse(a[i],out int n)?Math.Max(0,n):0;
 static void Check(bool b,string n){if(!b)throw new Exception(n);}
 static void Main(){
  int o=400;AppendModernDefs(ref o);Check(defs.Count==18&&o==418,"catalog");
  var keys=new HashSet<string>();
  foreach(var d in defs)Check(keys.Add(d.Id)&&d.Target>0&&d.Points>0,"new id");
  ResetModern();Check(!ModernHasData,"old save/empty");
  SaveManager.IsDecoding=true;OnModernCraft("craft_1");OnModernUpgrade("rod",5);OnModernEggsRecycled(1);OnModernSchoolCompleted();OnModernSanityRestored(10,80);Check(!ModernHasData&&saves==0,"decode");
  SaveManager.IsDecoding=false;TideRoomState.IsReadyForSave=false;OnModernCraft("craft_1");Check(!ModernHasData,"load not ready");
  TideRoomState.IsReadyForSave=true;
  for(int i=0;i<50;i++)OnModernCraft("craft_"+(i%12));
  for(int i=0;i<10;i++)OnModernCraft("sealed");
  OnModernCraft("invalid");Check(ModernStat("modernCraft")==50&&ModernStat("modernCraftVariety")==12&&ModernStat("modernSealed")==10,"real products, unique, separate seal");
  OnModernUpgrade("rod",5);OnModernUpgrade("rod",3);OnModernUpgrade("tank",7);Check(ModernStat("modernBothMax")==1,"tool max clamp");
  foreach(var kind in new[]{"wood","stone","silver","gold","aberrant","aberrant","bad"})RecordModernChestKind(kind);
  Check(ModernStat("modernChestTypes")==5&&ModernStat("modernGold")==1&&ModernStat("modernAberrant")==1,"distinct chest lock opens");
  OnModernEggsRecycled(10);OnModernEggsRecycled(-1);Check(ModernStat("modernEggRecycle")==10,"only committed eggs");
  int prior=saves;OnModernSchoolCompleted();OnModernSchoolCompleted();Check(saves==prior+1&&ModernStat("modernSchool")==1,"one-time school");
  prior=saves;OnModernSanityRestored(25,90);OnModernSanityRestored(10,59);Check(saves==prior,"sanity thresholds");
  OnModernSanityRestored(24,60);OnModernSanityRestored(0,70);Check(saves==prior+1&&ModernStat("modernSanity")==1,"one-time recovery");
  var sb=new StringBuilder();WriteModern(sb);string encoded=sb.ToString();Check(encoded[0]=='|',"append segment");
  ResetModern();ReadModern(encoded.Substring(1));var restored=new StringBuilder();WriteModern(restored);Check(encoded==restored.ToString(),"roundtrip");
  ResetModern();ReadModern("bad;1;99;-3;1023;0;10;-1;craft_1,craft_1,fake");Check(ModernStat("modernCraft")==0&&ModernStat("modernRodLevel")==5&&ModernStat("modernTankLevel")==0&&ModernStat("modernChestTypes")==5&&ModernStat("modernSchool")==1&&ModernStat("modernCraftVariety")==1,"malformed/backward compatibility");
  ResetModern();FishingTools.Rod=5;FishingTools.Tank=4;prior=saves;Check(BackfillModernTools()&&ModernStat("modernRodLevel")==5&&ModernStat("modernTankLevel")==4&&saves==prior&&!BackfillModernTools(),"silent evidence-only backfill");
  ResetModern();Check(!ModernHasData,"save switch clear");
  Console.WriteLine("PASS 18 unique achievements, idempotent events, guard, distinct products/types, capped max/one-time, save roundtrip and silent legacy backfill");
 }
}
}
'''
for variant in ['DredgeFishing','DredgeFishing-Mobile']:
 pc=root/variant;s=(pc/'FishAchievements.cs').read_text('utf-8-sig')
 modern=(pc/'FishAchievements.Modern.cs').read_text('utf-8-sig')
 prior=(old/'FishAchievements.cs').read_text('utf-8-sig')
 rx=r'new ExtraDef\("([^"]+)",\s*"([^"]+)",\s*([^,]+),\s*(\d+),\s*"([^"]+)"\)'
 assert re.findall(rx,prior)==re.findall(rx,s),'old achievement IDs, thresholds, points unchanged'
 entries=re.findall(rx,modern);assert len(entries)==18 and sum(int(e[3]) for e in entries)==715
 names={e[0] for e in entries};assert len(names)==18
 assert 'AppendModernDefs(ref order);' in s and 'return ModernStat(stat);' in s and s.count('ResetModern();')==2
 assert "if (p.Length > 8) ReadModern(p[8]);" in s and 'WriteModern(sb);' in s
 assert 'if (BackfillModernTools()) changed = true;' in s and 'if (Evaluate(true)) changed = true;' in s
 assert 'if (!silent) SeasonAdd(2,d.Points);' in s and 'RecordModernChestKind(kind);' in s
 for e in entries:
  k=e[4]
  if k.startswith('item:'):assert (pc/'EmbeddedAssets/Textures/Items'/(k[5:]+'.png')).is_file(),k
  elif not k.startswith('ach_openings_'):assert (pc/'EmbeddedAssets/Textures/Achievements'/(k+'.png')).is_file(),k
 for lang in 'zh en ja de fr es ru pl'.split():
  with (pc/'EmbeddedAssets/Localization'/(lang+'.csv')).open(encoding='utf-8-sig') as f:
   rows=[r for r in csv.reader(f) if r]
  keys=['ach.tab.craft']+['ach.'+n+'.'+typ for n in names for typ in ('title','desc')]
  for k in keys:assert sum(r[0]==k for r in rows)==1 and next(r[1] for r in rows if r[0]==k).strip(),(lang,k)
 # Verify actual game entry points after state commit, not UI display/probe.
 craft=(pc/'DredgeCraftMachines.cs').read_text('utf8');assert craft.index('if (!placed) return false;')<craft.index('FishAchievements.OnModernCraft(recipe.ProductId)')
 assert 'if (allConsumed) try' in craft
 sea=(pc/'SeaChests.cs').read_text('utf8');assert 'if (placed > 0) FishAchievements.CountSeaChest(def.Kind);' in sea
 fish=(pc/'GalaxyFishingUI.cs').read_text('utf8');assert fish.index('fish.Destroy();',fish.index('private void SellPicked()'))<fish.index('FishAchievements.OnModernEggsRecycled(recycledEggs)')
 assert 'if (isEgg && paid > 0) recycledEggs++;' in fish
 assert 'StartingPerkContent.ConsumeUpgradeMaterial(material);\n            try { FishAchievements.OnModernUpgrade' in (pc/'FishingTools.cs').read_text('utf8')
 assert 'if (playTravel >= Math.PI*2.0) { CompletedOrbit = true; CancelPlay(); }' in (pc/'Tank/Core/SchoolTerritory.cs').read_text('utf8')
 assert 'if (t.CompletedOrbit) try { FishAchievements.OnModernSchoolCompleted(); }' in (pc/'Tank/TankView.cs').read_text('utf8')
 assert 'FishAchievements.OnModernSanityRestored(before, now)' in (pc/'SanitySystem.cs').read_text('utf8')
 before=re.search(r'Gates=\{([^}]+)',(old/'AchievementRewards.cs').read_text('utf8')).group(1)
 gates=re.search(r'Gates=\{([^}]+)',(pc/'AchievementRewards.cs').read_text('utf8')).group(1)
 assert gates==before+',9000,9500'
 with tempfile.TemporaryDirectory(dir=root/'.build-cache') as d:
  d=Path(d);(d/'Actual.cs').write_text(modern,encoding='utf8');(d/'Test.cs').write_text(code,encoding='utf8')
  (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
  subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
 print(variant,'PASS unchanged legacy definitions, 18 additions, 8 locale sets, icon paths, reward gates, actual hook order')
