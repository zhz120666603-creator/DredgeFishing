"""Offline smoke tests of real method bodies with a small inventory model. No Unity startup."""
import os, subprocess, tempfile, math
from pathlib import Path
base=Path(__file__).resolve().parents[1]
pc=base/'DredgeFishing'
def get(name):
 return (pc/(name+'.cs')).read_text(encoding='utf-8-sig')
def method(name,sig):
 s=get(name); i=s.index(sig); j=s.index('{',i); d=1
 while d:
  j+=1
  d+=(s[j]=='{')-(s[j]=='}')
 return s[i:j+1]
cs=r'''
using System;
using System.Collections.Generic;
using System.Linq;
using static DredgeFishing.GuideEntries;
class GameItem {public List<GameItem> inner=new();
 public string identifier="fish"; public bool owned=true,locked,generated,destroyed,behind;
 public GameInventory parentInventory; public GameInventory contentWindow;
 public bool IsTag(string k)=>k=="ready"?generated:k=="ITEM_BEHIND_LOCK_TAG"&&behind;
 public void EnableTag(string k){if(k=="ready")generated=true;}
 public void Destroy(){destroyed=true;parentInventory?.childItems.Remove(this);parentInventory=null;}
}
class GameInventory{
 public GameItem owner; public bool isLocked; public List<GameItem> childItems=new();public int slots=99;
 public GameItem GetParentItem()=>owner;public bool IsTag(string t)=>false;
 public Func<GameItem,GameInventory,bool> mayInventoryAddItemFunc;
}
class GameGridInventory:GameInventory{}
class Debug { public static void Log(string x){} public static void LogWarning(string x){} }
class PlayerStore {
 public static PlayerStore Instance=new(); public bool owned;
 public bool IsPlayerOwnThisItem(string id){if(id=="tank")throw new Exception("ownership gate");return owned;}
}
class EmporiumEntry {public static EmporiumEntry Instance=new(); public GameGridInventory frontInvinvElement=new(),invElement=new(); public List<GameItem> GetAllOwnedItems()=>invElement.childItems;}
class GeneralHelper {public static void SetItemOwned(GameItem item,bool owned)=>item.owned=owned;public static bool IsItemOwned(GameItem i)=>i.owned;}
class SeaChests {
 public const string KeyId="key",GeneratedTag="ready";
 public static bool IsSeaChest(GameItem o)=>o.identifier=="sea";
}
class LockHelper {public static bool IsCurrentlyLocked(GameItem i)=>i.locked;}
class AquacultureHelper {public static bool IsInTank(GameInventory i)=>false;public static bool IsFish(GameItem i)=>i.identifier=="fish";public static bool IsGroup(GameItem i)=>false;}
class FishingTools {public const string BasketId="tank",KitId="kit";public const string TankGridTag="tank";}
class Loc {public static string T(string s)=>s;public static string ToolName(string s)=>s;}
class ToolData {public const string Rod="rod",Kit="kit",Basket="tank";}
class DredgeFishingMod {public static class Config {public static bool enableFarmerShop=true;}}
class NightLoadoutScope {public static int Depth;}
class GraphUtils {
 public static List<T> FindAllChildrenType<T>(GameItem root,Func<T,bool> pred) =>
 root.inner.SelectMany(i=>new[]{i}.Concat(FindAllChildrenType<GameItem>(i,_=>true))).OfType<T>().Where(pred).ToList();
 public static int TryAcceptAll(GameInventory t,GameItem i){
 if(t.childItems.Count>=t.slots)return 1;
 t.childItems.Add(i);i.parentInventory=t;return 0;}
}
class SaveManager {public static bool IsDecoding;}
class TideRoomState {public static int GuideGiftState;public static bool IsReadyForSave=true;public static void SetGuideGiftState(int v)=>GuideGiftState=v;}
class DredgeMerchant {public static bool unlocked;public static bool IsUnlocked()=>unlocked;}
class DirectoryMaster {public static GameItem Item(string id)=>new(){identifier=id};}
class ForgeGuide {public static int opens;public static void Open()=>opens++;}
class Test {
 const int Pending=1,Delivered=2;
 const string Id="dredge_forge_guide";
 static bool delivering;
 static void Notify(string key){}
 const string RodId="rod",KitId="kit",BasketId="tank",GeneratedTag="ready";
 static GameItem CreateFishBones()=>new(){identifier="bone"};
 static GameGridInventory panel=>EmporiumEntry.Instance.frontInvinvElement;
 static void OfferToCounter(string id,string name)=>GraphUtils.TryAcceptAll(panel,new GameItem{identifier=id,owned=false});
 static bool IsSeaChest(GameItem g)=>SeaChests.IsSeaChest(g);
 class ChestDef {public string Kind="sea";}
 static ChestDef KindOf(GameItem item)=>new();
 static GameInventory GetInnerInventory(GameItem item)=>item.contentWindow;
 static int rolls;
 static void FillChest(GameItem item,ChestDef def){rolls++;GraphUtils.TryAcceptAll(item.contentWindow,new GameItem());}
 static void TestCase(bool ok,string name){if(!ok)throw new Exception(name);}
'''
for entry in [('FishingTools','private static bool CanTake(GameItem bag)'),('FishingTools','private static void Postfix(string __0, ref List<GameItem> __result)'),('GuideGift','internal static void OnStocked('),('GuideGift','internal static void Shortcut('),('GuideGift','private static void TryDeliver('),('FishingTools','private static void OfferToolsOnDialogueEnd('),('FishingTools','private static bool FrontHas('),('AltarUI','private static bool CanOfferFish('),('AltarSystem','internal static bool TrySacrificeOnTable('),('SeaChests','public static void EnsureContentsOnOpen('),('ChestReveal','internal static void Prefix(GameItem item, bool force, out bool __state)')]:
 cs+='\n'+method(*entry)
cs+='''
static void Main(){
 var loose=new GameItem{identifier="tank"};var empty=new GameItem{identifier="kit"};var equipped=new GameItem{identifier="kit",inner={loose}};
 var other=new GameItem{identifier="native"};var nestedPack=new GameItem{identifier="pack",inner={new GameItem{inner={loose}}}};
 var bags=new List<GameItem>{loose,empty,equipped,other,nestedPack};
 var menu=bags;Postfix("BACKPACK_TAG",ref menu);TestCase(menu==bags,"daytime");
 NightLoadoutScope.Depth=1;Postfix("OTHER",ref menu);TestCase(menu==bags,"non-backpack");
 Postfix("BACKPACK_TAG",ref menu);
 TestCase(menu.SequenceEqual(new[]{empty,equipped,other})&&bags.Count==5&&equipped.inner.Single()==loose,"night options");
 Console.WriteLine("PASS day storage, loose tank, empty and equipped kit, normal and nested backpacks");
 var inventory=EmporiumEntry.Instance.invElement;
 OnStocked();Shortcut();TestCase(inventory.childItems.Count==0&&ForgeGuide.opens==0,"locked");
 DredgeMerchant.unlocked=true;Shortcut();TestCase(ForgeGuide.opens==0,"not visited");
 SaveManager.IsDecoding=true;OnStocked();TestCase(inventory.childItems.Count==0,"loading");
 SaveManager.IsDecoding=false;OnStocked();OnStocked();Shortcut();
 TestCase(inventory.childItems.Count==1&&inventory.childItems.Single().identifier==Id&&ForgeGuide.opens==1,"gift and shortcut");
 TideRoomState.GuideGiftState=0;OnStocked();TestCase(TideRoomState.GuideGiftState==2&&inventory.childItems.Count==1,"imported save");
 inventory.childItems.Clear();OnStocked();TestCase(inventory.childItems.Count==0,"no duplicate after moving");
 TideRoomState.GuideGiftState=0;inventory.slots=0;OnStocked();TestCase(TideRoomState.GuideGiftState==1,"no room");
 inventory.slots=1;Shortcut();TestCase(TideRoomState.GuideGiftState==2&&inventory.childItems.Count==1,"claim later");
 inventory.childItems.Clear();TideRoomState.GuideGiftState=1;OnStocked();TestCase(inventory.childItems.Count==1,"next visit");
 Console.WriteLine("PASS book unlock, arrival, import, inventory, pending, claim and repeat visits");
 for(int visit=0;visit<6;visit++){
  panel.childItems.Clear();PlayerStore.Instance.owned=visit>0;
  if(visit>=3)panel.childItems.Add(new(){identifier="tank"});
  OfferToolsOnDialogueEnd();OfferToolsOnDialogueEnd();
  var stock=panel.childItems.Where(x=>!x.owned).ToArray();
  TestCase(stock[0].identifier=="tank"&&stock.Count(x=>x.identifier=="tank")==1,"tank restock");
  TestCase(stock.Any(x=>x.identifier=="kit")== (visit==0),"kit gate");
 }
 Console.WriteLine("PASS 6 visits, first purchase, repeat visits, owned tank on table, duplicate dialogue");
 panel.childItems.Clear();panel.slots=1;
 var bag=new GameInventory();var first=new GameItem();var second=new GameItem();
 GraphUtils.TryAcceptAll(bag,first);GraphUtils.TryAcceptAll(bag,second);
 TestCase(CanOfferFish(first)&&TrySacrificeOnTable(first)&&first.destroyed&&panel.childItems.Single().identifier=="bone","upper table");
 TestCase(!TrySacrificeOnTable(second)&&!second.destroyed&&second.parentInventory==bag,"no lost fish");
 var chest=new GameItem{identifier="sea",locked=true,parentInventory=panel};
 chest.contentWindow=new GameInventory{owner=chest};
 var nested=new GameItem{parentInventory=chest.contentWindow};
 bag.owner=nested;
 TestCase(!CanOfferFish(second),"nested lock");
 chest.identifier="other";TestCase(!CanOfferFish(second),"vanilla lock");
 chest.locked=false;second.behind=true;TestCase(!CanOfferFish(second),"behind lock");
 second.behind=false;chest.contentWindow.isLocked=true;TestCase(!CanOfferFish(second),"locked window");
 chest.contentWindow.isLocked=false;chest.identifier="sea";TestCase(!CanOfferFish(second),"not generated");
 chest.locked=true;Prefix(chest,true,out bool state);TestCase(!state,"forced load");
 EnsureContentsOnOpen(chest);TestCase(rolls==0,"before unlock");
 SaveManager.IsDecoding=true;Prefix(chest,false,out state);TestCase(!state,"decode");
 SaveManager.IsDecoding=false;Prefix(chest,false,out state);TestCase(state,"real unlock");
 chest.locked=false;EnsureContentsOnOpen(chest);TestCase(rolls==1&&CanOfferFish(second),"open");
 Prefix(chest,false,out state);TestCase(!state,"second call");chest.contentWindow.childItems.Clear();EnsureContentsOnOpen(chest);
 TestCase(rolls==1,"empty no reroll");
 Console.WriteLine("PASS reward destination, full table, nested locks, forced load, first open, no reroll");
 TestCase(Fish.Length==133&&Recipes.Length==17&&Details.Count==154,"manual");
 foreach(var f in Fish){
  TestCase(Details.ContainsKey(f[2])&&f[10].Split('、').All(x=>Recipes.Any(r=>r[0]==x)),"backlink");
 }
 TestCase(Fish.Count(x=>x[5]!="")==16,"farm");
 TestCase(Recipes.All(r=>Details.ContainsKey(r[0]))&&Details.Values.All(s=>s.Split((char)10).Length==2),"tooltips");
 Console.WriteLine("PASS manual links, 133 fish, 16 farm entries, 17 products, 154 tooltips");
}
}
'''
cache=base/'.build-cache';cache.mkdir(exist_ok=True)
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',NuGetAudit='false')
with tempfile.TemporaryDirectory(dir=cache) as tmp:
 p=Path(tmp)
 (p/'GuideEntries.cs').write_bytes((pc/'generated/GuideEntries.g.cs').read_bytes())
 (p/'Program.cs').write_text(cs,encoding='utf8')
 (p/'Regression.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 subprocess.run(['dotnet','build',str(p/'Regression.csproj'),'-v:q'],env=env,check=True)
 subprocess.run(['dotnet',str(p/'bin/Debug/net10.0/Regression.dll')],env=env,check=True)
for i in range(12000):
 now=i*.05
 phase=now*.52
 x=math.sin(phase)*92
 y=17+128*(.81*math.sin(now*.32+.8)+.14*math.sin(phase*2))
 assert abs(x)+math.hypot(46,31)<160 and abs(y)+math.hypot(46,31)<249
print('PASS 12000 spirit positions within glass, including turns')
