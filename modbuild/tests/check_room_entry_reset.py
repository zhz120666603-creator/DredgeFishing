"""Offline regression for the two visible native reset actions and position-only persistence.
Extracts actual production C# methods; no game launch or real save/config files.
Pass --both after regenerating mobile.
"""
from pathlib import Path
import os, subprocess, sys, tempfile

root=Path(__file__).resolve().parents[1]
def block(s,marker):
    a=s.index(marker); b=s.index("{",a); depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        elif s[i]=="}":
            depth-=1
            if depth==0:return s[a:i+1]
    raise AssertionError(marker)

def read(f):return f.read_text(encoding="utf-8-sig")
def native_checks():
    native=root/"_decomp_all"
    menu=read(native/"EscapeUIManager.cs")
    opts=read(native/"GameOptionUIManager.cs")
    mod=read(native/"ModConfigWindow.cs")
    registry=read(native/"GameOptionRegistry.cs")
    builder=read(native/"CustomUIBuilder.cs")
    assert "gameOptionUIManager.OpenUI();" in block(menu,"public void OnOption()")
    assert "private CustomUIWindow window;" in opts
    assert "window = customUIBuilder.Show();" in block(opts,"public void OpenUI()")
    assert 'orAddSection.entries.Add(Toggle("auto_call_next"' in registry
    assert 'builder.AddLabel(text, "label_" + entry.id);' in opts
    assert "GameOptionRegistry.Sections" in block(opts,"public void OnApplySetting()")
    assert "foreach (ConfigEntry entry in config.Entries)" in block(mod,"private static void Apply(")
    assert "foreach (ConfigEntry entry in config.Entries)" in block(mod,"private static void ResetWidgets(")
    assert 'b.AddLabel(text, "label_" + entry.Key);' in mod
    assert "public CustomUIBuilder(CustomUIManager manager, CustomUIWindow window, RectTransform container)" in builder
    for api in ("BeginColumn(", "BeginRow(", "AddHeader(", "AddButton(", "RebuildLayout("):
        assert api in builder

stub=r"""
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
class Mathf {public static float Abs(float f)=>Math.Abs(f);public static float Min(float a,float b)=>Math.Min(a,b);}
class Debug {public static void LogWarning(string text){}}
class DredgeFishingMod {public const string ModId="dredge_fishing";}
class Loc {public static string T(string key)=>key;}
class ModHelper {
 public static string data; public static int attempts,writes;public static bool fail;
 public static string ReadModDataFileText(string id,string name){if(id!="dredge_fishing"||name!="room_ui.json")throw new Exception("wrong file");return data;}
 public static void WriteModDataFileText(string id,string name,string text){
  if(id!="dredge_fishing"||name!="room_ui.json")throw new Exception("wrong file");
  attempts++;if(fail)throw new Exception("write failed");data=text;writes++;
 }
}
class JsonUtility {
 static JsonSerializerOptions o=new(){IncludeFields=true};
 public static T FromJson<T>(string s)=>JsonSerializer.Deserialize<T>(s,o);
 public static string ToJson(object obj,bool pretty)=>JsonSerializer.Serialize(obj,o);
}
enum TextAnchor{MiddleLeft,MiddleCenter}
namespace TMPro { public enum TextAlignmentOptions {Center} }
class FakeText {public float fontSize=24,fontSizeMin,fontSizeMax;public bool enableWordWrapping,enableAutoSizing;public TMPro.TextAlignmentOptions alignment;}
class RectTransform {
 public string name;public RectTransform parent;public List<RectTransform> children=new();
 public RectTransform(string n,RectTransform p=null){name=n;parent=p;p?.children.Add(this);}
 public RectTransform Find(string n)=>children.FirstOrDefault(c=>c.name==n);
 public void SetAsFirstSibling(){parent.children.Remove(this);parent.children.Insert(0,this);}
}
class CustomUIElement {
 public RectTransform Rect;public FakeText text=new();public Action click;public string value;
 public CustomUIElement SetText(string t){value=t;return this;}
 public CustomUIElement SetFixedWidth(float w)=>this;public CustomUIElement SetPreferredSize(float w,float h)=>this;
}
class CustomUIWindow {
 public bool IsAlive=true;public Dictionary<string,CustomUIElement> controls=new();
 public RectTransform scroll=new("scroll");
 public CustomUIWindow(string anchor){var row=new RectTransform("native_row",scroll);controls[anchor]=new(){Rect=new RectTransform("label",row)};}
 public CustomUIElement Get(string id)=>controls.TryGetValue(id,out var e)?e:null;
}
class CustomUIManager {public static CustomUIManager Instance=new();}
class CustomUIBuilder {
 CustomUIWindow window;Stack<RectTransform> stack=new(); public CustomUIElement Last;
 public RectTransform CurrentContainer=>stack.Peek();
 public CustomUIBuilder(CustomUIManager m,CustomUIWindow w,RectTransform p){window=w;stack.Push(p);}
 public void BeginColumn(float gap,TextAnchor align)=>stack.Push(new RectTransform("column",CurrentContainer));
 public void BeginRow(float gap,TextAnchor align)=>stack.Push(new RectTransform("row",CurrentContainer));
 public void End()=>stack.Pop();
 public void AddHeader(string s){new RectTransform("header",CurrentContainer);}
 public void AddSeparator(object s,int n){new RectTransform("separator",CurrentContainer);}
 public void AddFlexibleSpace(){new RectTransform("space",CurrentContainer);}
 public void AddSpace(float n){new RectTransform("space",CurrentContainer);}
 public void AddLabel(string text,string id){Last=window.controls[id]=new(){Rect=new RectTransform("label",CurrentContainer),value=text};}
 public void AddButton(string text,Action click,string id){Last=window.controls[id]=new(){Rect=new RectTransform("button",CurrentContainer),value=text,click=click};}
 public static void RebuildLayout(RectTransform p){}
}
class StoreUIManager {public static StoreUIManager Instance;}
class GameOptionUIManager {public bool IsOpen;}
"""
test=r"""
 static void C(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static bool Eq(float a,float b)=>Math.Abs(a-b)<.0001f;
 static RoomUiPrefs Decode()=>JsonUtility.FromJson<RoomUiPrefs>(ModHelper.data);
 static void Move(float x,float y){_prefs.entryX=x;_prefs.entryY=y;_instance._nx=x;_instance._ny=y;SavePrefs();}
 static void Main(){
  ModHelper.data=JsonUtility.ToJson(new RoomUiPrefs{entryX=.68f,entryY=.25f,layoutRev=2,hintSeen=true},true);
  LoadPrefs(); C(ModHelper.attempts==0&&Eq(_prefs.entryX,.68f)&&Eq(_prefs.entryY,.25f),"ordinary load preserves manual position");
  var mod=new CustomUIWindow("label_fishPrice");
  AddResetSetting(mod);AddResetSetting(mod);
  C(mod.scroll.children.Count==2&&mod.scroll.children[0].name=="DredgeRoomEntryTools","one native top section");
  var click=mod.Get("df_room_entry_reset_button");
  C(click!=null&&click.click!=null&&ModHelper.attempts==0,"real independent button; opening settings does not reset");
  _instance=new TideRoomEntry{_nx=.68f,_ny=.25f,_pressing=true,_dragging=true,_dragButton=1,_blockedAtPress=true,_hoverStart=10f,visible=true};
  sceneVisible=false; click.click();
  C(ModHelper.writes==1&&Decode().hintSeen&&Eq(Decode().entryX,RoomUiPrefs.DefaultEntryX)&&Eq(Decode().entryY,RoomUiPrefs.DefaultEntryY),"preserve hint and write default coords");
  C(Eq(_instance._nx,RoomUiPrefs.DefaultEntryX)&&Eq(_instance._ny,RoomUiPrefs.DefaultEntryY)&&!_instance._dragging&&!_instance._pressing&&_instance._dragButton==0&&!_instance._blockedAtPress&&Eq(_instance._hoverStart,-1f),"live icon relocated, no stale drag");
  C(_instance.moves==1&&!_instance.visible&&_instance.refreshes==1,"outside scene remains hidden");
  C(mod.Get("df_room_entry_reset_status").value=="room.entry.reset.success","feedback");
  Move(.42f,.52f);sceneVisible=true;click.click();
  C(ModHelper.writes==3&&_instance.moves==2&&_instance.visible,"repeat reset after intentional drag");
  Move(.31f,.41f);int moves=_instance.moves;ModHelper.fail=true;click.click();
  C(Eq(_prefs.entryX,.31f)&&Eq(_prefs.entryY,.41f)&&Eq(_instance._nx,.31f)&&_instance.moves==moves,"failed write rolls back prefs and live position");
  C(mod.Get("df_room_entry_reset_status").value=="room.entry.reset.failure","failure feedback");
  ModHelper.fail=false;
  // Native in-save ESC settings only; no fake config entry and no Apply dependency.
  var game=new CustomUIWindow("label_auto_call_next");
  var gm=new GameOptionUIManager{IsOpen=true};
  InSaveRoomEntryReset.Postfix(gm,game);
  C(game.controls.Count==1,"no in-save action in main menu");
  StoreUIManager.Instance=new();gm.IsOpen=false;InSaveRoomEntryReset.Postfix(gm,game);
  C(game.controls.Count==1,"no injection into unopened settings");
  gm.IsOpen=true;InSaveRoomEntryReset.Postfix(gm,game);InSaveRoomEntryReset.Postfix(gm,game);
  C(game.scroll.children.Count==2&&game.controls.Count==3,"one native in-save button section");
  game.Get("df_room_entry_reset_button").click();
  C(Eq(Decode().entryX,RoomUiPrefs.DefaultEntryX)&&Decode().hintSeen,"native ESC button uses same persistent reset");
  _instance=null;_prefsLoaded=false;_prefs=new RoomUiPrefs();
  ModHelper.data=JsonUtility.ToJson(new RoomUiPrefs{entryX=.7f,entryY=.2f,layoutRev=2,hintSeen=true},true);
  click.click();
  C(_instance==null&&Eq(Decode().entryX,RoomUiPrefs.DefaultEntryX)&&Decode().hintSeen,"main menu reset persists without creating a scene object");
  Console.WriteLine("PASS manual drag retention, real repeatable buttons, in-save guard, failed-save rollback, preserved hint, outside hidden, main-menu reset");
 }
}
"""
def check(pc):
    source=read(pc/"TideRoomEntry.cs");mod=read(pc/"DredgeFishingMod.cs")
    assert 'TideRoomEntry.AddResetSetting(__result)' in mod
    assert 'if (__result == null || __0?.Manifest?.ID != ModId) return;' in mod
    assert 'HarmonyPatch(typeof(GameOptionUIManager), nameof(GameOptionUIManager.OpenUI))' in source
    reset=block(source,"internal static bool ResetEntryPosition()")
    assert source.count("ResetEntryPosition()")==2
    assert "RefreshVisibilityImmediate();" in reset and "ApplyPosition();" in reset
    assert "ComputeCanShow()" in block(source,"public static void RefreshVisibilityImmediate()")
    assert "__result.Get(\"reset\")" in mod and "cfg.Define(\"resetRoomEntry" not in mod
    assert "GameOptionRegistry." not in block(source,"private static class InSaveRoomEntryReset")
    loc=pc/"EmbeddedAssets/Localization"
    for lang in ("zh","en","ru","de","ja","fr","es","pl"):
        lines=read(loc/(lang+".csv")).splitlines()
        for key in ("section","button","hint","success","failure"):
            assert sum(l.startswith("room.entry.reset."+key+",") and l.split(",",1)[1].strip(' "')!="" for l in lines)==1,(lang,key)
    assert not (loc/"ko.csv").exists()
    real=block(source,"public class RoomUiPrefs")
    methods="\n".join(block(source,m) for m in ("private static void LoadPrefs()","private static bool SavePrefs()",
      "internal static bool ResetEntryPosition()","internal static void AddResetSetting(","private static void FitResetLabel(",
      "private static class InSaveRoomEntryReset"))
    methods=methods.replace("private static void Postfix(GameOptionUIManager","public static void Postfix(GameOptionUIManager")
    fixture=r"""
class TideRoomEntry {
 static bool _prefsLoaded,sceneVisible;static RoomUiPrefs _prefs=new();static TideRoomEntry _instance;
 float _nx,_ny,_hoverStart;bool _pressing,_dragging,_blockedAtPress,visible;int _dragButton,moves,refreshes;
 void SetTooltip(bool show){}
 void ApplyPosition(){moves++;}
 static void RefreshVisibilityImmediate(){if(_instance!=null){_instance.visible=sceneVisible;_instance.refreshes++;}}
"""
    cache=root/".build-cache";cache.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="room-entry-reset-",dir=cache) as temp:
        t=Path(temp)
        (t/"Test.cs").write_text(stub+real+fixture+methods+test,encoding="utf-8")
        (t/"Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding="utf-8")
        env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_NOLOGO="1",DOTNET_CLI_TELEMETRY_OPTOUT="1")
        subprocess.run(["dotnet","build",str(t/"Test.csproj"),"-c","Release","-v:q"],env=env,check=True)
        subprocess.run(["dotnet",str(t/"bin/Release/net10.0/Test.dll")],env=env,check=True)
    print(pc.name,"PASS exact native API, five keys/eight locales, isolated position-reset behavior")

native_checks()
check(root/"DredgeFishing")
if "--both" in sys.argv:check(root/"DredgeFishing-Mobile")
