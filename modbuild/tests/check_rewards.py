from pathlib import Path
import csv, subprocess
b=Path(__file__).resolve().parents[1]
p=b/'DredgeFishing'
d=b/'.build-cache/rewards44';d.mkdir(parents=True,exist_ok=True)
for f in (p/'EmbeddedAssets/Localization').glob('*.csv'):
 rows=[r for r in csv.reader(f.open(encoding="utf-8-sig")) if r and r[0].startswith(("ach.reward.","ach.m_medals","ach.m_openings","ach.m_rearing"))]
 assert len(rows)==24 and all(len(r)==2 and r[1] for r in rows)
(d/'t.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
(d/'Program.cs').write_text((p/'AchievementRewards.cs').read_text()+"""
namespace DredgeFishing {
class SaveManager{public static bool IsDecoding=false;}
class TideRoomState{public static bool IsReadyForSave=true;}
class PlayerStore{public static bool HasInstance=true;}
class GameItem{public object parentInventory;public string Kind="gold"; public void Destroy(){destroyed++;}public static int destroyed;}
class SeaChests{public static GameItem PickKind(int n)=>new GameItem();public static GameItem CreateFilledChest(GameItem g)=>g;}
class DredgeMaterials{public static bool full=true;public static void TryAddToPlayerBag(GameItem g){if(!full)g.parentInventory=g;}}
class Loc{public static string T(string key,params object[] a)=>key;}
public static partial class FishAchievements{
 static int TotalPoints=99,saved;
 static void EnsureLoaded(){} static void Evaluate(bool s){} static void SaveIfReady(){saved++;}
 static void Main(){
 if(ClaimChest()!=""||claimed!=0)throw new Exception();
 TotalPoints=100;
 if(ClaimChest()!="ach.reward.space"||claimed!=0||GameItem.destroyed!=1)throw new Exception();
 DredgeMaterials.full=false;ClaimChest();ClaimChest();if(saved!=1)throw new Exception();
 TotalPoints=10000;for(int i=0;i<20;i++)ClaimChest();
 if(saved!=16||NextGate!=0||claimed!=16||TotalPoints!=10000)throw new Exception();
 Console.WriteLine("PASS 8 locales, locked, full, retry, duplicate, 16 gates, no point cost");
 }
}}
""",encoding="utf8")
subprocess.run(["dotnet","run","--project",str(d)],check=True)
