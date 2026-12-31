from pathlib import Path
import re,subprocess,tempfile,sys
root=Path(__file__).resolve().parents[1]
source=Path(sys.argv[1]) if len(sys.argv)>1 else root/'DredgeFishing/TideRoomEntry.cs'
s=source.read_text(encoding='utf-8-sig')
def body(name):
 m=re.search(r'private static bool\s+'+name+r'\s*\(\)',s)
 start=s.index('{',m.end())
 depth=0
 for i in range(start,len(s)):
  if s[i]=='{': depth+=1
  elif s[i]=='}':
   depth-=1
   if not depth:return s[m.start():i+1]
 raise AssertionError(name)
code=r'''
using System;
class GameObject {public bool activeInHierarchy=true;}
class EmporiumEntry {public static EmporiumEntry Instance=new(); public GameObject storePhysical=new(),storeInteractables=new();}
class PlayerStore {public enum PlayerLocation {IN_STORE, INVENTOR} public static PlayerStore Instance=new(); public PlayerLocation playerLocation=PlayerLocation.IN_STORE;}
class MapUIManager {public static MapUIManager Instance=new(); public bool IsOutside,IsInTransit; public GameObject upgradeStoreScene=new(){activeInHierarchy=false};}
static class TransitUI {public static bool IsOpen;}
static class TideRoomUI {public static bool IsOpen;}
static class FishShowcaseController {public static int ActiveCount;}
static class Program {
''' + body('ComputeCanShow') + r'''
 static int fail;
 static void Check(bool expect,string s){if(ComputeCanShow()!=expect){Console.WriteLine("FAIL "+s);fail++;}}
 static int Main(){
  Check(true,"shop entry");
  TransitUI.IsOpen=true;Check(false,"destination selection, outside=false/transit=false");
  TransitUI.IsOpen=false;Check(true,"map closed, restore");
  MapUIManager.Instance.IsInTransit=true;Check(false,"travel");
  MapUIManager.Instance.IsInTransit=false;MapUIManager.Instance.IsOutside=true;Check(false,"outside");
  MapUIManager.Instance.IsOutside=false;
  TideRoomUI.IsOpen=true;Check(false,"room open");TideRoomUI.IsOpen=false;
  FishShowcaseController.ActiveCount=1;Check(false,"showcase");FishShowcaseController.ActiveCount=0;
  PlayerStore.Instance=null;Check(false,"no store");PlayerStore.Instance=new();Check(true,"return shop");
  Console.WriteLine(fail==0?"PASS transit entry visibility":$"FAILURES {fail}");return fail==0?0:1;
 }
}
'''
cache=root/'.build-cache';cache.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(prefix='room-transit-',dir=cache) as d:
 d=Path(d);(d/'P.cs').write_text(code,encoding='utf8')
 (d/'P.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding='utf8')
 subprocess.run(['dotnet','build',str(d/'P.csproj'),'-c','Release','-v:q'],check=True)
 subprocess.run(['dotnet',str(d/'bin/Release/net10.0/P.dll')],check=True)
# The native transit Open postfix hides the icon in the opening frame; the frame-level guard
# runs before the ordinary 0.15-second visibility polling and prevents pointer handling.
assert 'if (TideRoomUI.IsOpen || TransitUI.IsOpen)' in s
assert 'HarmonyPatch(typeof(TransitUI), nameof(TransitUI.Open))' in s
assert 'private static void Postfix() => RefreshVisibilityImmediate();' in s
