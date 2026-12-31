from pathlib import Path
import tempfile,subprocess,re
root=Path(__file__).resolve().parents[1]
def block(s,marker):
 i=s.index(marker);b=s.index("{",i);d=0
 for j in range(b,len(s)):
  d+=(s[j]=="{")-(s[j]=="}")
  if not d:return s[i:j+1]
 raise AssertionError(marker)
stub=r'''
using System;
class GameItem { public string shortDescription; public int Level; }
class ToolData { public class ToolDef { public string Id,MaterialId; public int MaxLevel=5; } }
class Loc { public static string T(string k,params object[] args)=>k+(args.Length==0?"":"="+string.Join(",",args));
public static string ToolName(ToolData.ToolDef d)=>d.Id; }
class SeaChests { public static int EquipmentChestBonusPercent(int l,int x)=>l*2; public static int EquipmentHighTierBonusPercent(int l)=>l; }
class Program { const string BasketId="basket",RodId="rod"; static int GetLevel(GameItem i)=>i.Level; static string EffectText(ToolData.ToolDef d,int l)=>"effect="+l;
'''
main=r'''
static void Check(bool b){if(!b)throw new Exception("regression failed");}
static void Main(){
 var k=new GameItem(); RefreshKitTooltip(k,new ToolData.ToolDef{Id="kit"});
 Check(k.shortDescription=="kit.desc\nkit.nightCarry");
 foreach(string id in new[]{RodId,BasketId}) for(int level=0;level<=5;level++){
 var item=new GameItem{Level=level};
 RefreshTooltip(item,new ToolData.ToolDef{Id=id,MaterialId=id==RodId?"scrap_metal":"metal_ingot"});
 string s=item.shortDescription;
 Check(!s.Contains("#FFFFFF")&&!s.Contains("#ffffff")&&!s.Contains("#000000"));
 Check(s.StartsWith("<color=#6FD6D6>"+id+" Lv."+level+"/5</color>\n"));
 Check(s.Contains("effect="+level)&&s.Contains("tool.effect.chest="+level*2));
 Check(s.Contains("tool.effect.chestTier")== (id==BasketId));
 Check(s.Contains("tool.global")== (id==RodId));
 Check(s.Contains("tool.tank.nestable")== (id==BasketId));
 Check(s.Contains("tool.upgradeHint"));
 }
 Console.WriteLine("PASS neutral descriptions, native theme colors, levels 0–5, chest bonuses and special colors unchanged");
}}
'''
for app in ['DredgeFishing','DredgeFishing-Mobile']:
 p=root/app
 s=(p/'FishingTools.cs').read_text(encoding='utf-8-sig')
 code=stub+block(s,'private static void RefreshKitTooltip')+block(s,'private static void RefreshTooltip(GameItem item, ToolData.ToolDef def)')+main
 for loc in (p/'EmbeddedAssets/Localization').glob('*.csv'):
  v=loc.read_text(encoding='utf-8-sig')
  for k in ['kit.desc','kit.nightCarry','tool.effect.big','tool.effect.rare','tool.effect.chest','tool.effect.chestTier','tool.global','tool.tank.nestable','tool.upgradeHint']:
   line=[x for x in v.splitlines() if x.startswith(k+',')]
   assert len(line)==1,(loc,k,len(line))
   assert not re.search(r'<color=(?:#fff(?:fff)?|white)>',line[0],re.I),(loc,k)
 with tempfile.TemporaryDirectory() as td:
  d=Path(td);(d/'t.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
  (d/'Program.cs').write_text(code,encoding='utf-8')
  subprocess.run(['dotnet','run','--project',str(d/'t.csproj'),'-v','q'],check=True)
 print(app,'PASS')
