from pathlib import Path
import re, subprocess, tempfile

root=Path(__file__).resolve().parents[1]
def block(s, marker):
    start=s.index(marker); b=s.index("{",start); n=0
    for i in range(b,len(s)):
        n+=(s[i]=="{")-(s[i]=="}")
        if not n: return s[start:i+1]
    raise AssertionError(marker)

stubs=r'''
using System;
using System.Collections.Generic;
class RichTextBuilder {}
class GameItem {
 public string identifier; public bool Durability, Feature, Throws, Roe, Group, Fert;
 public bool IsTag(string tag) { if(Throws) throw new NullReferenceException();
 return tag=="DURABILITY_TAG"?Durability:tag=="FISH_ROE_TAG"?Roe:tag=="FISH_GROUP_TAG"?Group:tag=="FISH_FERTILIZED_TAG"?Fert:false; }
 public object FindItemFeatureByID(string tag)=>Feature?new object():null;
}
class DredgeFishingMod {
 public class RoeInfo {public bool IsFry;}
 public static RoeInfo FindRoeInfo(string id)=>id=="roe"?new RoeInfo():id=="fry"?new RoeInfo{IsFry=true}:null;
 public const string RoeFertilizedTag="MOD_FERT";
}
class Mathf { public static float Max(float a,float b)=>Math.Max(a,b);
 public static float Clamp01(float f)=>Math.Clamp(f,0f,1f);
 public static float Lerp(float a,float b,float t)=>a+(b-a)*t; }
'''
for variant in ("DredgeFishing","DredgeFishing-Mobile"):
    pc=root/variant
    tooltip=(pc/"TooltipSafety.cs").read_text(encoding="utf-8-sig")
    galaxy=(pc/"GalaxyFishingUI.cs").read_text(encoding="utf-8-sig")
    tech=(pc/"TechTankAquaculture.cs").read_text(encoding="utf-8-sig")
    profiles=(pc/"Tank/TankFishProfiles.cs").read_text(encoding="utf-8-sig")
    tank=(pc/"TideRoomUI.cs").read_text(encoding="utf-8-sig")
    data=(pc/"Generated/FishData.g.cs").read_text(encoding="utf-8-sig")
    ids=re.findall(r'Id="([^"]+)"',data)
    crab=[s for s in ids if re.search(r'(?:^|_)crab(?:_ab_\d+)?$',s)]
    assert len(crab)>=16
    cs=stubs+"\nclass TechTankAquaculture {"+block(tech,"public static bool IsRoe(GameItem item)")+"}\nclass TankFishProfiles {"+block(profiles,"public static string Normalize(")+block(profiles,"public static bool IsCrab(")+"}\nclass Program {"+block(tooltip,"private static bool Prefix(RichTextBuilder builder, GameItem item)")+block(galaxy,"private static bool IsRecycleEgg(")+block(tank,"internal static float FoodRestY(")+r'''
    static void Check(bool b){ if(!b) throw new Exception("regression failed"); }
    static void Main(){
      var b=new RichTextBuilder();
      Check(!Prefix(null,new GameItem())); Check(!Prefix(b,null));
      Check(Prefix(b,new GameItem())); Check(Prefix(b,new GameItem{Durability=true,Feature=true}));
      Check(!Prefix(b,new GameItem{Durability=true})); Check(!Prefix(b,new GameItem{Throws=true}));
      Check(IsRecycleEgg(new GameItem{identifier="roe"})); Check(!IsRecycleEgg(new GameItem{identifier="fry",Roe=true,Group=true}));
      Check(IsRecycleEgg(new GameItem{identifier="native",Roe=true,Group=true}));
      Check(IsRecycleEgg(new GameItem{identifier="native",Roe=true,Group=true,Fert=true}));
      Check(!IsRecycleEgg(new GameItem{identifier="fish"})); Check(!IsRecycleEgg(new GameItem{identifier="chest"}));
      foreach(float size in new[]{5f,10f,15f,20f})for(int i=0;i<=100;i++){
         float y=840-FoodRestY(size,i/100f);Check(y>=813f&&y<=825f);
      }
'''+''.join(f'Check(TankFishProfiles.IsCrab("{s}"));\n' for s in crab)+''.join(f'Check(!TankFishProfiles.IsCrab("{s}"));\n' for s in ids if s not in crab)+r'''
      Check(!TankFishProfiles.IsCrab("dredge_lobster"));
      Console.WriteLine("PASS tooltip, fertilized/unfertilized roe, food sediment, entire fish list");
    }}
'''
    assert 'WaterY1 = 840f' in tank
    assert 'b.RestY = FoodRestY(b.Size, UnityEngine.Random.value)' in tank
    assert 'if (Swimming && !RigidBody)' in (pc/'Tank/FishGraphic.cs').read_text(encoding='utf-8-sig')
    assert 'graphic.RigidBody = TankFishProfiles.IsCrab(item.identifier)' in (pc/'Tank/FishActor.cs').read_text(encoding='utf-8-sig')
    assert 'fg.RigidBody = TankFishProfiles.IsCrab(fishKey) || TankFishProfiles.IsCrab(e.id)' in tank
    sell=block(galaxy,"private void SellPicked()")
    assert 'eligible.Contains(_sellFish[i])' in sell and 'IsRecycleEgg(fish) ? default(FishAchievements.Trophy)' in sell
    collect=block(galaxy,"private static List<GameItem> CollectRecycleFish()")
    assert 'IsInsideRecycleContainer' in collect and 'FISH_CARCASS_TAG' in collect
    for p in (pc/'EmbeddedAssets/Localization').glob('*.csv'):
        s=p.read_text(encoding='utf-8-sig')
        assert s.count('gf.recycleRoeFert,')==s.count('gf.recycleRoeUnfert,')==1,p
    with tempfile.TemporaryDirectory() as d:
        p=Path(d)
        (p/'test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
        (p/'Program.cs').write_text(cs,encoding='utf-8')
        subprocess.run(['dotnet','run','--project',str(p/'test.csproj'),'-v','q'],check=True)
    print(variant,'PASS',len(crab),'crab records, container boundary, 8 locale labels')

