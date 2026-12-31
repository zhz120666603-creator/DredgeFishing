"""Run the original butcher methods with a bounded tray model, no Unity or Steam."""
import os, re, subprocess, tempfile
from pathlib import Path
root = Path(__file__).resolve().parents[1]
pc = root / "DredgeFishing"
native = (root / "_decomp_all/MachineAutoButcher.cs").read_text("utf-8-sig")
source = (pc / "FunctionalFish.cs").read_text("utf-8-sig")
data = (pc / "DredgeReworkData.g.cs").read_text("utf-8-sig")
ids = re.findall(r'new MaterialDef \{ Id="([^"]+)"', data)
assert len(set(ids)) == 133
assert "GeneralHelper.IsItemOwned(machine, item) && IsTrayItem(item)" in native
assert "DredgeMaterials.AppendButcherDrops(fish, __result)" in source
def block(s, signature):
    start = s.index(signature)
    pos = s.index("{", start)
    depth = 1
    while depth:
        pos += 1
        depth += (s[pos] == "{") - (s[pos] == "}")
    return s[start:pos+1]
patch = ""
if "class AutoButcherMaterialPatch" in source:
    assert '[HarmonyPatch(typeof(MachineAutoButcher), "IsTrayItem")]' in source
    patch = block(source[source.index("class AutoButcherMaterialPatch"):], "private static void Postfix")
code = """
using System;
using System.Collections.Generic;
class GameItem {
 public string identifier; public bool destroyed,owned=true;
 public GameGridInventory parentInventory;
 public int kcal; public GameItem(string id,int k=100){identifier=id;kcal=k;}
 public bool IsTag(string tag)=>(identifier=="meat"||identifier=="fish_scrap") && (tag=="MEAT_TYPE_TAG"||tag=="CALORIE_VALUE_TAG");
 public GameItem GetTagReadonly(string tag)=>this;
 public int GetInt()=>kcal;
 public void Destroy(){destroyed=true;parentInventory?.items.Remove(this);parentInventory=null;}
}
class GameItemElement:GameItem {public GameItemElement():base("fish"){} public bool IsDestroyed()=>destroyed;}
class GameGridInventory {public int limit=10;public List<GameItem> items=new();}
class Run {
 static GameItem fitCheckItem=null;
 static string[] ids={""" + ",".join('"'+i+'"' for i in ids) + """};
 static class DredgeMaterials {public static bool IsMaterial(GameItem item)=>item!=null && (Array.IndexOf(ids,item.identifier)>=0||item.identifier=="dredge_mat_scale_1");}
 static class FoodItemHelper {public static bool IsMeatFood(GameItem item)=>false;}
 static class HusbandryHelper {public static bool IsAnimalDead(GameItem item)=>false;}
 static class AquacultureHelper {
   public static bool IsCarcass(GameItem item)=>false;
   public static List<GameItem> pieces;
   public static List<GameItem> CreateFilletPieces(GameItem fish)=>pieces;
 }
 static class MachineFeedDispenser {public static int count;public static bool TryBlendItem(GameItem d,GameItem item){count++;return true;}}
 static class GraphUtils {
   public static bool CanAccept(GameGridInventory tray,GameItem item){
     bool ok=IsTrayItem(item);
     """ + ("Postfix(item, ref ok);" if patch else "") + """
     return item.owned && ok && tray.items.Count<tray.limit;
   }
   public static int TryAcceptAll(GameGridInventory tray,GameItem item){tray.items.Add(item);item.parentInventory=tray;return 0;}
   public static void EmporiumTryAdd(GameGridInventory tray,GameItem item)=>throw new Exception();
   public static void DestroyIfUnplaced(GameItem item)=>item.Destroy();
 }
""" + patch + "\n".join(block(native,s) for s in [
 "private enum Outcome","private static bool IsTrayItem(","private static Outcome TryButcherFish(",
 "private static bool IsFishMeat(","private static bool PlaceAll(","private static void DiscardAll("]) + """
 static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
 static void Main(){
  var tray=new GameGridInventory();
  Check(!GraphUtils.CanAccept(tray,new GameItem("dredge_mat_fake")),"foreign item");
  Check(!GraphUtils.CanAccept(tray,new GameItem(ids[0]){owned=false}),"ownership");
  var fish=new GameItemElement();
  AquacultureHelper.pieces=new(){new("meat")};
  Check(TryButcherFish(fish,tray,null)==Outcome.Butchered && fish.destroyed,"normal fish");
  foreach(string id in ids){
    tray=new GameGridInventory();fish=new GameItemElement();
    AquacultureHelper.pieces=new(){new("meat"),new(id)};
    var outcome=TryButcherFish(fish,tray,null);
    Check(outcome==Outcome.Butchered && fish.destroyed && tray.items.Count==2,id+" empty tray: "+outcome);
  }
  tray=new GameGridInventory{limit=2};fish=new GameItemElement();
  AquacultureHelper.pieces=new(){new("meat"),new(ids[0]),new("dredge_mat_scale_1")};
  Check(TryButcherFish(fish,tray,null)==Outcome.TrayFull && !fish.destroyed && tray.items.Count==0,"rollback");
  AquacultureHelper.pieces=new(){new("meat"),new(ids[0]),new("dredge_mat_scale_1")};
  Check(TryButcherFish(fish,tray,new GameItem("feeder"))==Outcome.Butchered && fish.destroyed && tray.items.Count==2 && MachineFeedDispenser.count==1,"feeder and pending");
  Check(TryButcherFish(fish,tray,null)==Outcome.Skipped,"duplicate");
  foreach(int stored in new[]{-1,0,39600,40000}){
    tray=new GameGridInventory();fish=new GameItemElement();
    MachineFeedDispenser.count=0;
    AquacultureHelper.pieces=new(){new("meat",400),new("fish_scrap",50)};
    var dispenser=stored<0?null:new GameItem("feeder",stored);
    Check(TryButcherFish(fish,tray,dispenser)==Outcome.Butchered,"routing");
    Check(tray.items.Count+MachineFeedDispenser.count==2,"missing item");
    if(stored==39600)Check(tray.items.Count==1&&tray.items[0].identifier=="fish_scrap","scrap only");
    if(stored<0||stored==40000)Check(tray.items.Count==2,"both to tray");
    if(stored==0)Check(tray.items.Count==0,"both to dispenser");
    Console.WriteLine("stored="+stored+" tray="+string.Join("+",tray.items.ConvertAll(x=>x.identifier))+" blended="+MachineFeedDispenser.count);
  }
  Console.WriteLine("PASS normal + 133 materials, ownership, foreign rejection, rollback, pending, feeder, duplicate");
 }
}
"""
cache=root/".build-cache"
cache.mkdir(exist_ok=True)
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_NOLOGO="1",NuGetAudit="false")
with tempfile.TemporaryDirectory(dir=cache) as d:
    p=Path(d)
    (p/"Program.cs").write_text(code,"utf8")
    (p/"Test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost></PropertyGroup></Project>')
    subprocess.run(["dotnet","build","-v:q"],cwd=p,env=env,check=True)
    subprocess.run(["dotnet",str(p/"bin/Debug/net10.0/Test.dll")],cwd=p,env=env,check=True)
