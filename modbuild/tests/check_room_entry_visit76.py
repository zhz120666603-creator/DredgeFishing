from pathlib import Path
import sys, subprocess,tempfile, re
root=Path(__file__).resolve().parents[1]
def extract(s, marker):
 start=s.index(marker);o=s.index('{',start);depth=0
 for i in range(o,len(s)):
  if s[i]=='{':depth+=1
  elif s[i]=='}':
   depth-=1
   if depth==0:return s[start:i+1]
 raise RuntimeError(marker)
for folder in (['DredgeFishing','DredgeFishing-Mobile'] if '--both' in sys.argv else ['DredgeFishing']):
 s=(root/folder/'TideRoomEntry.cs').read_text('utf-8-sig')
 body=extract(s,'private static bool ComputeCanShow()')
 vis=extract(s,'private void SetVisible(')
 repair=extract(s,'private void RepairEntryVisual(')
 code=r"""
using System;
class GameObject {public bool activeSelf=true; public bool activeInHierarchy=>activeSelf; public void SetActive(bool b)=>activeSelf=b;}
class Node {public GameObject gameObject=new();}
class Canvas {public bool enabled=true;}
class Sprite {public object texture=new();}
class Image {public GameObject gameObject=new();public bool enabled=true;public Sprite sprite;}
static class DredgeFishingMod {public static int Loads;public static Sprite LoadUiSprite(string f){Loads++;return new Sprite();}}
class CanvasGroup {public float alpha=1;public bool blocksRaycasts=true,interactable=true;}
class EmporiumEntry {public static EmporiumEntry Instance=new();public GameObject storePhysical=new(),storeInteractables=new();}
class PlayerStore {public enum PlayerLocation{IN_STORE, INVENTOR} public static PlayerStore Instance=new();public PlayerLocation playerLocation;}
class MapUIManager {public static MapUIManager Instance=new();public bool IsOutside,IsInTransit;public GameObject upgradeStoreScene=new(){activeSelf=false};}
static class TransitUI {public static bool IsOpen;} static class TideRoomUI {public static bool IsOpen;} static class FishShowcaseController {public static int ActiveCount;}
static class Mathf {public static bool Approximately(float a,float b)=>Math.Abs(a-b)<.001;}
class Test {
 Node _root=new(),_entryRoot=new(),_tooltip=new(),_hintTip=new();
 Canvas _canvas=new();CanvasGroup _canvasGroup=new();
 Image _img=new(),_shadow=new();Sprite _spEntry;float _retrySpriteAt;
 bool _visible,_pressing,_dragging,_hintActive;int _dragButton;float _hoverStart,_scale;
""" + body + '\n' + vis + '\n' + repair + r"""
 static int fail=0;
 static void Check(bool b,string name){if(!b){Console.WriteLine("FAIL "+name);fail++;}}
 static void Gate(bool want,string n)=>Check(ComputeCanShow()==want,n);
 static void Own(bool own){var e=EmporiumEntry.Instance;e.storePhysical.SetActive(own);e.storeInteractables.SetActive(own);PlayerStore.Instance.playerLocation=own?PlayerStore.PlayerLocation.IN_STORE:PlayerStore.PlayerLocation.INVENTOR;MapUIManager.Instance.upgradeStoreScene.SetActive(!own);}
 void VerifyUI(){
   SetVisible(true);Check(_root.gameObject.activeSelf&&_canvasGroup.alpha==1&&_canvasGroup.blocksRaycasts,"initial show");
   // Another UI/restore path invalidates cached visibility. Same requested visible state must repair actual nodes.
   _root.gameObject.SetActive(false);_entryRoot.gameObject.SetActive(false);_canvas.enabled=false;_canvasGroup.alpha=0;_canvasGroup.blocksRaycasts=false;
   SetVisible(true);Check(_root.gameObject.activeSelf&&_entryRoot.gameObject.activeSelf&&_canvas.enabled&&_canvasGroup.alpha==1&&_canvasGroup.blocksRaycasts,"external hidden node repaired");
   _pressing=_dragging=_hintActive=true;SetVisible(false);Check(!_root.gameObject.activeSelf&&!_canvasGroup.blocksRaycasts&&!_pressing&&!_dragging&&!_hintActive,"away hide input and hints");
   _root.gameObject.SetActive(true);_canvasGroup.alpha=1;_canvasGroup.blocksRaycasts=true;SetVisible(false);Check(!_root.gameObject.activeSelf&&_canvasGroup.alpha==0&&!_canvasGroup.blocksRaycasts,"external show while away repaired");
   SetVisible(true);Check(_root.gameObject.activeSelf&&_canvasGroup.interactable,"return restored");
   _img.gameObject.SetActive(false);_img.enabled=false;_img.sprite=new Sprite(){texture=null};
   RepairEntryVisual(10);Check(_img.gameObject.activeSelf&&_img.enabled&&_img.sprite.texture!=null&&_shadow.sprite==_img.sprite&&DredgeFishingMod.Loads==1,"destroyed texture and disabled image repaired");
   SetVisible(false);_img.sprite=null;RepairEntryVisual(15);Check(DredgeFishingMod.Loads==1,"never refresh icon on remote scene");
   SetVisible(true);RepairEntryVisual(20);Check(DredgeFishingMod.Loads==2&&_img.sprite!=null,"next save/return repairs missing sprite");
 }
 static int Main(){
 Gate(true,"own shop"); // hosting other player changes neither physical scene nor location.
 for(int i=0;i<30;i++){
   EmporiumEntry.Instance.storePhysical.SetActive(false);Gate(false,"leave physical off before location changes");
   Own(false);Gate(false,"remote shop with map IsOutside=false/IsInTransit=false");
   PlayerStore.Instance.playerLocation=PlayerStore.PlayerLocation.IN_STORE;Gate(false,"visitor location restored before visuals");
   EmporiumEntry.Instance.storePhysical.SetActive(true);Gate(false,"interactables still off");
   EmporiumEntry.Instance.storeInteractables.SetActive(true);Gate(false,"merchant backdrop still active");
   Own(true);Gate(true,"return own shop");
 }
 PlayerStore.Instance.playerLocation=PlayerStore.PlayerLocation.INVENTOR;Gate(false,"native inventor or visitor");Own(true);
 MapUIManager.Instance.IsOutside=true;Gate(false,"outside");MapUIManager.Instance.IsOutside=false;
 MapUIManager.Instance.IsInTransit=true;Gate(false,"transit");MapUIManager.Instance.IsInTransit=false;
 TransitUI.IsOpen=true;Gate(false,"destination selection");TransitUI.IsOpen=false;
 TideRoomUI.IsOpen=true;Gate(false,"room");TideRoomUI.IsOpen=false;
 FishShowcaseController.ActiveCount=1;Gate(false,"showcase");FishShowcaseController.ActiveCount=0;
 EmporiumEntry.Instance=null;Gate(false,"menu");
 new Test().VerifyUI();
 Console.WriteLine(fail==0?"PASS 30 visit/return cycles + visual/input recovery and native exclusions":$"FAILURES {fail}");return fail==0?0:1;
 }
}
"""
 with tempfile.TemporaryDirectory(prefix='room-visit-',dir=root/'.build-cache') as d:
  d=Path(d);(d/'P.cs').write_text(code,'utf8')
  (d/'P.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation><NoWarn>CS0414</NoWarn></PropertyGroup></Project>')
  subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
 assert 'HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.OnLeaveStore))' in s
 assert 'HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.OnArriveStore))' in s
 assert 'HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.RestoreStoreUIAfterReturn))' in s
 assert 'ComputeCanShow() && HitEntry(mouse)' in s
 assert 'RepairEntryVisual(now)' in s and 'if (!_img.enabled) _img.enabled = true;' in s
 assert '_instance.enabled = true;' in s and 'if (!_instance.gameObject.activeSelf) _instance.gameObject.SetActive(true);' in s
 assert 'cached != null && cached.texture != null' in (root/folder/'DredgeFishingMod.cs').read_text('utf-8-sig')
 print(folder,'PASS native lifecycle hooks and last-moment click gate')
