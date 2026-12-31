"""Offline regression for coexisting portrait providers, merchant retries and pricing."""
from pathlib import Path
import os,tempfile,subprocess,re
base=Path(__file__).resolve().parents[1]; pc=base/'DredgeFishing'
def src(n):return (pc/(n+'.cs')).read_text(encoding='utf-8-sig')
def body(n,sign):
 s=src(n);i=s.index(sign);j=s.index('{',i);bal=1
 while bal:
  j+=1;bal+=(s[j]=='{')-(s[j]=='}')
 return s[i:j+1]
s=src('DredgeNpcs')
keys=re.findall('public const string [A-Za-z]+ = "(dredge_npc_[^"]+)";',s)
assert len(keys)==19 and all((pc/'EmbeddedAssets/Textures/UI'/(k+'.png')).is_file() for k in keys)
assert 'PickSafeFallback' not in s and 'SpriteDict missing key' not in s
assert 'if (!' not in src('GameLoadRescue').split('class SpriteDictProcessEntriesSafePatch')[1].split('SaveManager.DecodeNodes')[0]
assert re.findall(r'Slug = "(?:armory|curio|boxpress)", Value = (\d+)',src('DredgeMaterials'))==['600','350','450']
assert 'ExtractorPrice = 500;' in src('DredgeMutagen')
assert 'machine.unitValue = ExtractorPrice;' in src('DredgeMutagen')
assert 'machine.unitValue = definition.Value;' in src('DredgeCraftMachines')
assert 'DredgeMaterials.MachineOf(machineIds[i]).Value' in src('ForgeGuide')
for p in (base.parent/'设计/畸变素材重制').glob('*.html'):
 assert '[350,600,450]' in p.read_text(encoding='utf-8')
cs='''using System;
using System.Linq;
using System.Collections.Generic;
using DredgeFishing;
class Sprite {}
class SpriteDict { public Dictionary<string,Sprite> spriteDictionary; public class SpriteEntry {} }
class GeneralHelper {public static bool IsItemOwned(GameItem i)=>i.owned;}
class GameItem {
 public long unitValue; public string identifier; public bool owned;
 HashSet<string> tags=new();
 public bool IsTag(string n)=>tags.Contains(n);
 public void EnableTag(string n)=>tags.Add(n);
}
class FishingTools {
 public const string KitId="dredge_angler_kit",KitTankGivenTag="embedded",RodId="dredge_rod",RepricedTag="adjusted";
'''+body('FishingTools','internal static void MigrateRodPrice(')+'''
}
class NpcSprites {
 public static string[] AllKeys={'''+','.join('"'+v+'"' for v in keys)+'''};
 static Sprite Load(string key)=>new();
'''+body('DredgeNpcs','public static Sprite Get(string key)')+'''
}
class PlayerStore {public Dictionary<string,int> networkUpgrade=new();}
class NetworkUpgradeList {public static Dictionary<string,Action> UnlockActions=new();}
class DredgeFishingMod {public const string ModId="dredge_fishing";}
class Loc {public static string T(string s)=>s;}
class Debug {public static void Log(string s){}}
class ModHelper {
 public static int count;
 public static void AddNetworkUpgrade(string mod,string id,int cost,string label,Func<string> title,Func<string> desc,Action unlock,string tab,string icon,string[] deps,int cd,Func<string> sub,Func<string> bought,bool recommended){
 if(++count==1) throw new InvalidOperationException();
 NetworkUpgradeList.UnlockActions[id]=unlock;
 }
}
class Test{
 static bool _nodeRegistered;
 static string NodeId="vendor";static int NodeCost=600;
 static void OnNodeUnlocked(){}
'''+body('DredgeMerchant','private static void RegisterNode(')+body('FishingTools','private static void Prefix(GameItem __instance, ref bool withChild)')+body('DredgeNpcs','private static bool Prefix(string key, ref Sprite __result)')+body('GameLoadRescue','private static void Prefix(SpriteDict __instance, ref List<SpriteDict.SpriteEntry> __0)')+'''
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void Main(){
 var store=new PlayerStore();
 try{RegisterNode(store);}catch(InvalidOperationException){}
 Check(!_nodeRegistered,"early registration");
 RegisterNode(store);store.networkUpgrade["vendor"]=600;RegisterNode(store);Check(_nodeRegistered&&ModHelper.count==2,"network retry");
 NetworkUpgradeList.UnlockActions.Clear();RegisterNode(store);Check(ModHelper.count==3,"network rebuilt");
 Sprite foreign=new();Sprite result=foreign;
 foreach(var k in new string[]{null,"other.author.npc","dredge_npc_unknown","native"})Check(Prefix(k,ref result)&&result==foreign,"foreign lookup intercepted");
 foreach(var k in NpcSprites.AllKeys)Check(!Prefix(k,ref result)&&result!=foreign,"own lookup");
 var dict=new SpriteDict();var original=new List<SpriteDict.SpriteEntry>{new(),null,new()};var filtered=original;
 Prefix(dict,ref filtered);Check(original.Count==3&&filtered.Count==2&&filtered[1]==original[2],"dict");
 var healthy=filtered;Prefix(dict,ref healthy);Check(healthy==filtered,"healthy list");
 var rod=new GameItem{identifier="dredge_rod",unitValue=558};FishingTools.MigrateRodPrice(rod);FishingTools.MigrateRodPrice(rod);
 Check(rod.unitValue==178,"upgrade cost retained");
 Check(ToolData.Rod.Price==120&&ToolData.Kit.Price==350&&ToolData.Basket.Price==800,"prices");
 var kit=new GameItem{identifier=FishingTools.KitId};bool child=true;
 Prefix(kit,ref child);Check(child,"unbundled");kit.EnableTag(FishingTools.KitTankGivenTag);
 Prefix(kit,ref child);Check(!child,"farm bundle");child=true;kit.owned=true;Prefix(kit,ref child);Check(child,"player gear");
 kit.identifier="foreign";kit.owned=false;Prefix(kit,ref child);Check(child,"other gear");
 Console.WriteLine("PASS delayed network registration, 19 own portraits, third-party pass-through, dict repair, 6 prices, rod migration, kit ownership");
 }
}
'''
cache=base/'.build-cache'
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',NuGetAudit='false')
with tempfile.TemporaryDirectory(dir=cache) as tmp:
 d=Path(tmp)
 (d/'Program.cs').write_text(cs,encoding='utf8')
 (d/'ToolData.cs').write_text(src('generated/ToolData.g'),encoding='utf8')
 (d/'Regression.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 subprocess.run(['dotnet','build',str(d/'Regression.csproj'),'-v:q'],env=env,check=True)
 raise SystemExit(subprocess.run(['dotnet',str(d/'bin/Debug/net10.0/Regression.dll')],env=env).returncode)
