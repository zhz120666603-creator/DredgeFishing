from pathlib import Path
import tempfile,subprocess
b=Path(__file__).resolve().parents[1]
for pc in [b/'DredgeFishing',b/'DredgeFishing-Mobile']:
 def read(n):return (pc/(n+'.cs')).read_text('utf-8-sig')
 room=read('TideRoomState')
 assert all(term not in room for term in ['ReadBackupCandidates','WriteBackup','room_backup_', 'ModDataFileText'])
 assert 'best = snapshot; bestSrc = SrcModData' in room and 'WriteModDataCopy(json)' in room
 g=read('GalaxyFishingUI')
 assert g.count('AltarUI.BlocksGalaxy')==2 and 'panel.rect.center' in g
 assert 'sortingOrder = 27300' in read('AltarUI') and 'AltarUI.BlocksGalaxy' in read('FishExtraRuntime')
 s=read('SeaChests')
 assert 'DisableTag(GeneratedTag)' not in s and 'if (chest.IsTag(GeneratedTag)) return;' in s
 assert 'if (PlayerStore.HasInstance) LootSeed(chest, def);' in s
code="""using System;
using System.Collections.Generic;
namespace UnityEngine {static class Random {public static int state; public static void InitState(int k)=>state=k;}}
class GameInventory {public List<int> childItems=new(); public Func<GameItem,GameInventory,bool> mayInventoryAddItemFunc;}
class GameItem {
 public int id=5,seed; public bool ready,isLocked;
 public GameItem contentWindow=>this; public GameInventory inv=new();
 public int GetUniqueID()=>id; public bool IsTag(string t)=>ready;
 public void EnableTag(string t)=>ready=true;
 public void ModifyTag(string t,Action<GameItem> a)=>a(this);
 public GameItem Enable()=>this; public void SetInt(int x)=>seed=x;
}
class ChestDef {public string Id="wood",Kind="wood";}
class PlayerStore {public static PlayerStore Instance=new();public string runID="test";}
class SaveManager {public static bool IsDecoding=false;}
class LockHelper {public static bool IsCurrentlyLocked(GameItem c)=>c.isLocked;}
class GeneralHelper {public static bool IsItemOwned(GameItem c)=>true;}
class FishAchievements {public static int count; public static void CountSeaChest(string kind=null)=>count++;}
class Debug {public static void Log(string s){} public static void LogWarning(string s)=>Console.Error.WriteLine(s);}
class DredgeFishingMod {public static int GetIntTag(GameItem c,string t,int d)=>c.seed;}
class Test {
 const string GeneratedTag="ready";
 static bool IsSeaChest(GameItem c)=>true;
 static ChestDef KindOf(GameItem c)=>new();
 static GameInventory GetInnerInventory(GameItem c)=>c.inv;
 static void FillChest(GameItem c,ChestDef d){c.inv.childItems.Add(UnityEngine.Random.state++);}
"""+s[s.index('private const string LootSeedTag'):s.index('public const string GeneratedTag')]+s[s.index('public static void EnsureContentsOnOpen'):s.index('private static void ClearLockedChest')]+"""
 static int Main(){
 try{
 var c=new GameItem{isLocked=true};EnsureContentsOnOpen(c);if(c.ready)return 1;
 c.isLocked=false;int seed=LootSeed(c,KindOf(c));
 for(int i=0;i<1000;i++){
 UnityEngine.Random.state=i;
 var a=new GameItem{seed=i%2==0?seed:0};
 EnsureContentsOnOpen(a);
 if(a.inv.childItems.Count!=1||a.inv.childItems[0]!=seed||UnityEngine.Random.state!=i)return 2;
 a.inv.childItems.Clear();EnsureContentsOnOpen(a);if(a.inv.childItems.Count!=0)return 3;
 }
 if(FishAchievements.count!=1000||seed==StableLootSeed("test","wood",6))return 4;
 Console.WriteLine("PASS 1000 opens, saved seed / legacy ID, lock, empty reopen, RNG restoration; UI and room guards static");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 5;}
 }}
"""
with tempfile.TemporaryDirectory(dir=b/'.build-cache') as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
