# Source-extracted implementation, driven by the verified DirectoryMaster cleanup order.
from pathlib import Path
import sys,tempfile,subprocess,re
root=Path(__file__).resolve().parents[1]
def extract(s,marker):
 i=s.index(marker);start=s.index('{',i);n=0
 for j in range(start,len(s)):
  if s[j]=='{':n+=1
  elif s[j]=='}':
   n-=1
   if not n:return s[i:j+1]
 raise ValueError(marker)
for variant in (['DredgeFishing','DredgeFishing-Mobile'] if '--both' in sys.argv else ['DredgeFishing']):
 s=(root/variant/'FishingTools.cs').read_text('utf-8-sig')
 factory=extract(s,'public static GameItem CreateAnglerKit(')
 helper='\n'.join(extract(s,mark) for mark in ['private static bool HasKitTankGiven(', 'private static void MarkKitTankGiven(', 'public static void LockTankInKit(', 'public static void EnsureKitTankEmbedded('])
 slot=extract(s,'private static void ApplyKitBasketSlot(')
 price=extract(s,'private static void Prefix(GameItem __instance, ref bool withChild)').replace('FishingTools.','')
 apply='ApplyKitBasketSlot(kit,kit.slot)' if 'ApplyKitBasketSlot(GameItem kit,' in slot else 'ApplyKitBasketSlot(kit.slot)'
 creation='EnsureKitTankEmbedded(kit);' if 'EnsureKitTankEmbedded(item)' in factory else ''
 hooks=''
 dm=spawn=''
 for name,alias in [('FishingKitAfterDirectoryCreate','DirectoryPostfix'),('FishingKitAfterSpawnerCreate','SpawnerPostfix')]:
  if 'class '+name in s:
   c=extract(s,'internal static class '+name)
   hook=extract(c,'private static void Postfix(').replace('void Postfix(','void '+alias+'(').replace('FishingTools.','')
   hooks+='\n'+hook
   if alias=='DirectoryPostfix':dm=alias+'(KitId,kit);'
   else:spawn=alias+'(KitId,kit);'
 code=r'''
using System;
using System.Collections.Generic;
class GameItem {
 public string identifier;
 public GameGridInventory slot=new();
 public GameInventory parentInventory;
 public bool destroyed;
 HashSet<string> tags=new();
 public Action<GameItem> onLoaded;
 public Func<GameItem,GameInventory,bool> mayInventoryRemoveItemFunc;
 public GameItem(string id){identifier=id;}
 public bool IsTag(string key)=>tags.Contains(key);
 public void EnableTag(string key)=>tags.Add(key);
 public void DisableTag(string key)=>tags.Remove(key);
 public void Destroy(){if(parentInventory!=null)parentInventory.childItems.Remove(this);parentInventory=null;destroyed=true;}
}
class GameInventory {public List<GameItem> childItems=new();public Func<GameItem,GameInventory,bool> mayInventoryAddItemFunc,mayInventoryRemoveItemFunc;public void EnableTag(string s){}}
class GameGridInventory:GameInventory {public bool reject;}
static class SaveManager{public static bool IsDecoding;}
static class Debug{public static void Log(string s){}public static void LogWarning(string s){}}
static class GeneralHelper{
 public static void SetItemOwned(GameItem i,bool own){if(own)i.EnableTag("IS_OWNED_TAG");else i.DisableTag("IS_OWNED_TAG");}
 public static bool IsItemOwned(GameItem i)=>i.IsTag("IS_OWNED_TAG");
 public static bool IsItemEffectivelyOwned(GameItem i)=>IsItemOwned(i);
}
static class ItemSpawner{public static int TankSpawns; public static GameItem Spawn(string s){TankSpawns++;return new GameItem(s);}}
static class GraphUtils{
 public static void TryAcceptAll(GameInventory inv,GameItem it){if(inv is GameGridInventory grid&&(grid.reject||inv.childItems.Count>0))return;inv.childItems.Add(it);it.parentInventory=inv;}
 public static void DestroyIfUnplaced(GameItem item,string reason){if(item.parentInventory==null)item.Destroy();}
}
class Test{
 const string KitId="dredge_angler_kit", BasketId="dredge_basket", KitTankGivenTag="given",KitBasketSlotTag="slot";
 static GameGridInventory FindKitBasketSlot(GameItem kit)=>kit.slot;
''' + helper + '\n' + slot + '\n' + hooks + '\n' + price + r'''
 static int removedByNative,fail;
 static GameItem Factory(bool rejected=false){
 var kit=new GameItem(KitId);
 GeneralHelper.SetItemOwned(kit,true);kit.slot.reject=rejected;
 '''+apply+''';
 '''+creation+'''
 return kit;
 }
 static GameItem Directory(bool rejected=false){
 var kit=Factory(rejected);
 // Actual DirectoryMaster.Item destroys ALL existing child GameItems before assigning ownership/ID and returning.
 foreach(var child in kit.slot.childItems.ToArray()){child.Destroy();removedByNative++;}
 '''+dm+'''
 return kit;
 }
 static GameItem Spawn(bool rejected=false){
 var kit=Directory(rejected);
 '''+spawn+'''
 return kit;
 }
 static void Check(bool x,string n){if(!x){Console.WriteLine("FAIL "+n);fail++;}}
 static bool HasTank(GameItem i)=>i.slot.childItems.Count==1&&i.slot.childItems[0].identifier==BasketId&&!i.slot.childItems[0].destroyed;
 static void Main(){
 for(int j=0;j<40;j++){
  var k=Spawn();
  Check(HasTank(k)&&HasKitTankGiven(k),"new bundle includes exactly one tank after native cleanup");
  int count=ItemSpawner.TankSpawns;
  EnsureKitTankEmbedded(k);EnsureKitTankEmbedded(k);
  Check(ItemSpawner.TankSpawns==count&&HasTank(k),"repeated callbacks no extra tank");
  GeneralHelper.SetItemOwned(k,false);
  Check(k.slot.mayInventoryRemoveItemFunc!=null&&!k.slot.mayInventoryRemoveItemFunc(k.slot.childItems.Count>0?k.slot.childItems[0]:null,k.slot),"cannot remove before purchase");
  bool withChild=true;Prefix(k,ref withChild);Check(!withChild,"merchant bundle excludes child price");
  GeneralHelper.SetItemOwned(k,true);
  Check(k.slot.mayInventoryRemoveItemFunc!=null&&k.slot.mayInventoryRemoveItemFunc(k.slot.childItems.Count>0?k.slot.childItems[0]:null,k.slot),"can remove after purchase");
  withChild=true;Prefix(k,ref withChild);Check(withChild,"owned kit child valuation preserved");
  if(HasTank(k)){var t=k.slot.childItems[0];k.slot.childItems.Clear();t.parentInventory=null;}
  EnsureKitTankEmbedded(k);Check(k.slot.childItems.Count==0&&HasKitTankGiven(k)&&ItemSpawner.TankSpawns==count,"taken tank never reissued");
 }
 Check(removedByNative==0,"native cleanup must not remove bundled tanks");
 var direct=Directory();Check(HasTank(direct)&&HasKitTankGiven(direct),"directory without spawner still includes tank");
 SaveManager.IsDecoding=true;int before=ItemSpawner.TankSpawns;
 var old=Directory();Check(old.slot.childItems.Count==0&&!HasKitTankGiven(old)&&ItemSpawner.TankSpawns==before,"decoding never spawns or marks");
 var existing=new GameItem(BasketId);GraphUtils.TryAcceptAll(old.slot,existing);SaveManager.IsDecoding=false;
 EnsureKitTankEmbedded(old);Check(HasTank(old)&&HasKitTankGiven(old)&&ItemSpawner.TankSpawns==before,"loaded existing tank preserved and marked");
 var marked=Factory();marked.EnableTag(KitTankGivenTag);EnsureKitTankEmbedded(marked);Check(marked.slot.childItems.Count==0&&ItemSpawner.TankSpawns==before,"old marked empty save not reissued");
 var rejected=Spawn(true);Check(!HasKitTankGiven(rejected)&&rejected.slot.childItems.Count==0,"failed placement not marked");
 rejected.slot.reject=false;EnsureKitTankEmbedded(rejected);Check(HasTank(rejected)&&HasKitTankGiven(rejected),"retry after placement failure");
 Console.WriteLine(fail==0?"PASS 40 kit creations, native cleanup, ownership gate, decode, existing/removed/failed placement and retries":$"FAILURES {fail}");Environment.Exit(fail==0?0:1);
 }
}
'''
 with tempfile.TemporaryDirectory(prefix='kit-bundle-',dir=root/'.build-cache') as d:
  d=Path(d);(d/'Test.cs').write_text(code,'utf8')
  (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit><NoWarn>CS0649</NoWarn></PropertyGroup></Project>')
  subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
 assert 'EnsureKitTankEmbedded(item)' not in factory
 assert 'HarmonyPatch(typeof(DirectoryMaster), "Item", new Type[] { typeof(string), typeof(bool) })' in s
 assert 'HarmonyPatch(typeof(ItemSpawner), nameof(ItemSpawner.Spawn))' in s
 assert 'GeneralHelper.IsItemEffectivelyOwned(kit)' in slot
 assert 'farmer skipped incomplete angler kit' in s and 'tank.parentInventory != slot' in helper
 print(variant,'PASS exact native string overload and spawn fallback')
