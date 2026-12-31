"""Compile real tier/pity/count methods and verify real-cast, save/restore contracts."""
from pathlib import Path
import re,subprocess,tempfile
root=Path(__file__).resolve().parents[1]
def method(s,name):
    m=re.search(r"(?:public|internal|private) static \w+ "+name+r"\(",s);assert m,name
    b=s.index("{",m.end());depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        elif s[i]=="}":
            depth-=1
            if not depth:return s[m.start():i+1]
for folder in ["DredgeFishing","DredgeFishing-Mobile"]:
    d=root/folder
    s=(d/"SeaChests.cs").read_text("utf-8-sig")
    f=(d/"DredgeFishingMod.cs").read_text("utf-8-sig")
    t=(d/"TideRoomState.cs").read_text("utf-8-sig")
    assert "public int seaChestSinceSilver;" in t
    assert "data.seaChestSinceSilver = _seaChestSinceSilver;" in t
    assert "_seaChestSinceSilver = Mathf.Clamp(data.seaChestSinceSilver, 0, SeaChestPityLimit);" in t
    assert "_seaChestSinceSilver = 0;" in method(t,"ResetForNewGame")
    assert "if (_stateReady && chestEligible) _seaChestSinceSilver = CountSeaChestCast(_seaChestSinceSilver);" in t
    assert "TideRoomState.AddFishCastToday(chestEligible)" in f
    assert "bool silverPityDue = chestEligible && TideRoomState.SeaChestPityDue;" in f
    assert f.index("committed = true;") < f.index("TideRoomState.AddFishCastToday(chestEligible)")
    assert "if (!silverPityDue && HealthData.RollBadLuck())" in f
    assert "SeaChests.ApplySilverPity(bChest, silverPityDue)" in f
    assert "SeaChests.ApplySilverPity(cdef, silverPityDue)" in f
    assert "if (catchPlan.IsChest) TideRoomState.RecordSeaChestDelivery(catchPlan.ChestKind);" in f
    assert f.index("TideRoomState.RecordSeaChestDelivery(catchPlan.ChestKind)") > f.index("if (!accepted)",f.index("private static void ResolveCatch("))
    assert f.count("TideRoomState.RecordSeaChestDelivery(")==1
    code=r"""
using System;
using System.Text.Json;
class ChestDef {public string Kind; public int Weight;}
static class AltarSystem {
 public const int BlessChestNext=1,BlessLifeEgg=2,BlessPureWater=3,BlessRareTide=4;
 public static int mask;
 public static bool HasBlessing(int id)=>(mask&(1<<id))!=0;
}
static class SeaChests {
 public static ChestDef Find(string kind)=>new ChestDef{Kind=kind};
"""+method(s,"IsSilverOrBetter")+method(s,"ApplySilverPity")+r"""
}
class TideRoomState {
 const int SeaChestPityLimit=100;
 static int _seaChestSinceSilver;
 static bool _stateReady=true;
 static int saves;
 static void Save(){saves++;}
"""+method(t,"CountSeaChestCast")+method(t,"RecordSeaChestDelivery")+r"""
 public static int Count=>_seaChestSinceSilver;
 public static bool Due=>_seaChestSinceSilver>=SeaChestPityLimit;
 public static void Cast(){_seaChestSinceSilver=CountSeaChestCast(_seaChestSinceSilver);}
 public static void Restore(int n){_seaChestSinceSilver=Math.Clamp(n,0,SeaChestPityLimit);}
}
class Program {
"""+method(f,"IsSeaChestCastEligible")+r"""
 static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Main(){
 for(int mask=0;mask<32;mask++){
  AltarSystem.mask=mask;bool expected=(mask&2)!=0||(mask&(4|8|16))==0;
  Check(IsSeaChestCastEligible()==expected,"blessing priority");
 }
 for(int i=1;i<=99;i++){TideRoomState.Cast();Check(!TideRoomState.Due,"premature pity");}
 TideRoomState.Cast();Check(TideRoomState.Due,"100th due");
 foreach(string k in new string[]{null,"wood","stone","silver","gold","aberrant"}){
  var c=k==null?null:SeaChests.Find(k);
  var forced=SeaChests.ApplySilverPity(c,true);
  Check(SeaChests.IsSilverOrBetter(forced.Kind),"force high");
  Check(SeaChests.ApplySilverPity(c,false)==c,"natural unchanged");
 }
 // Bag full: do not acknowledge delivery; due remains capped after further casts.
 TideRoomState.Cast();Check(TideRoomState.Count==100,"saturation");
 var snapshot=JsonSerializer.Serialize(TideRoomState.Count);
 TideRoomState.Restore(0);TideRoomState.Restore(JsonSerializer.Deserialize<int>(snapshot));Check(TideRoomState.Due,"reload");
 TideRoomState.RecordSeaChestDelivery("wood");Check(TideRoomState.Due,"wood no reset");
 TideRoomState.RecordSeaChestDelivery("silver");Check(TideRoomState.Count==0,"accepted resets");
 foreach(string k in new[]{"gold","aberrant","iron"}) {TideRoomState.Restore(99);TideRoomState.RecordSeaChestDelivery(k);Check(TideRoomState.Count==0,"high resets");}
 // One million actual helper calls; deterministic no game save.
 var rnd=new Random(20270101);int[] weights={520,250,170,50,10};string[] kinds={"wood","stone","silver","gold","aberrant"};int[] counts=new int[5];int pity=0,maxGap=0,gap=0;
 for(int i=1;i<=1000000;i++){
  TideRoomState.Cast();ChestDef c=null;
  if(rnd.NextDouble()<.05){int roll=rnd.Next(1000);for(int j=0;j<5;j++){roll-=weights[j];if(roll<0){c=SeaChests.Find(kinds[j]);break;}}}
  bool forced=TideRoomState.Due&&(c==null||!SeaChests.IsSilverOrBetter(c.Kind));
  c=SeaChests.ApplySilverPity(c,TideRoomState.Due);if(forced)pity++;
  gap++;
  if(c!=null){counts[Array.IndexOf(kinds,c.Kind)]++;if(SeaChests.IsSilverOrBetter(c.Kind)){maxGap=Math.Max(maxGap,gap);gap=0;}TideRoomState.RecordSeaChestDelivery(c.Kind);}
  Check(gap<100,"no 100-cast gap");
  if(i==100)Console.WriteLine("first100="+string.Join("/",counts)+" pity="+pity);
 }
 Console.WriteLine("million="+string.Join("/",counts)+" forced="+pity+" maxGap="+maxGap);
 }
}
"""
    with tempfile.TemporaryDirectory() as td:
        p=Path(td);(p/"test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>')
        (p/"Program.cs").write_text(code)
        subprocess.run(["dotnet","run","--project",str(p/"test.csproj"),"-c","Release"],check=True)
    print(folder,"PASS actual pity helpers, save route, eligibility/accepted reset, 100-cast cap",flush=True)
