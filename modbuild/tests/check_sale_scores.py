from pathlib import Path
import tempfile,subprocess,os,re
b=Path(__file__).resolve().parents[1]
pc=b/'DredgeFishing'
def read(f):return (pc/(f+'.cs')).read_text('utf-8-sig')
a=read('FishAchievements');l=read('LeaderboardService')
def seg(s,x,y):
 i=s.index(x);return s[i:s.index(y,i)]
assert len(re.findall('DF_Deepsea_',seg(l,'string[] BoardKeys','string[] BoardTitleKeys')))==7 and "TrophyCatches_v1" in l
assert "DF_Deepsea_Rare_v1" not in l and "FishSacrificed_v1" in l and "SeaChests_v1" in l
ids=re.findall('new FishRecord { Id="([^"]+)"',read('generated/FishData.g'))
assert len(ids)==237 and all(len(i)<=60 and i.isascii() for i in ids)
assert 'RunStats.OnItemSold(item, num' in (b/'_decomp_all/PlayerStore.cs').read_text('utf8')
assert 'RecordSale(saleIncome,bestPaid,bestFish)' in read('GalaxyFishingUI')
code="""
using System;
using System.Globalization;
class StoreStation {public static StoreStation Instance=new();public int dayCounter=7;}
class GameItem {public int day=-1;public bool IsTag(string k)=>true;public bool medal;public string identifier="fish";}
class FishSpecies {public string speciesID="eel";public string GetDisplayName()=>speciesID; public static System.Collections.Generic.Dictionary<string,FishSpecies> All=new();}
class AquacultureHelper{public static bool IsDead(GameItem f)=>false;public static int GetWeightGrams(GameItem f)=>1250;public static bool IsFish(GameItem f)=>true;public static bool IsGroup(GameItem f)=>false;public static FishSpecies GetSpecies(GameItem f)=>new FishSpecies();}
class DredgeFishingMod {public static int GetIntTag(GameItem f,string t,int d)=>t=="DREDGE_CAPTURE_DAY"?f.day:250;public static void SetIntTag(GameItem f,string t,int n)=>f.day=n;public static bool IsTrophy(GameItem f)=>f.medal;public static string FindFishRecord(string id)=>id=="fish"?id:null;public static int GradeForItem(GameItem f)=>5;public static float GetFloatTag(GameItem f,string s,float d)=>12.25f;}
class Mathf {public static int RoundToInt(float f)=>(int)Math.Round(f); public static int Max(int a,int b)=>Math.Max(a,b);}
class Debug {public static void LogWarning(string s)=>throw new Exception(s);}
class Loc {public static string T(string k)=>k;public static string FishName(string s)=>s;public static string GradeName(int n)=>"G"+n;}
class FishExtraUi {public static string SizeText(float f)=>f.ToString(CultureInfo.InvariantCulture);}
class FishPricing {public static int PricePercent=100;}
class FishAchievements {
"""+seg(read("FishingSeason"),"        const long Epoch=","\n    }\n}")+"""
static void RecordModernChestKind(string kind){} static void Evaluate(bool silent){} static void RecordNights(int n){} static void EnsureLoaded(){} static void SaveIfReady(){}
static int _rare,_sacrifices=0; class SaveManager{ public static bool IsDecoding=false;} class TideRoomState{public static bool IsReadyForSave=true;}
static void Catch(GameItem f,int grade,float cm){
"""+seg(a,'if (grade >= 5)\n            {\n                _rare++;','if (!f.Aberration && grade >= 6)').replace('f.Id','f.identifier')+'}'+seg(a,'internal struct Trophy','[HarmonyLib.HarmonyPatch(typeof(RunStats)')+seg(a,'private static int ParseInt','        /// <summary>')+seg(l,'internal static bool HasFish','public static int CurrentTab')+"""
static void Check(bool b){if(!b)throw new Exception();}
static void Main(){
 var f=new GameItem(); Catch(f,4,70); Catch(f,5,100); Catch(f,6,11); Catch(f,6,13); Catch(f,6,12);
 Check(_rare==4 && RareExample.Grade==6 && RareExample.Hundredths==1300);
 var fish=Trophy.Capture(f); RecordSale(100,100,fish);RecordSale(300,170,fish);RecordSale(0,0,fish);RecordSale(20,20,default);
 Check(Sales==400 && BestPrice==170);
 Check(Trophy.Read(fish.Encode().Split(';'),0).Hundredths==1225 && Trophy.Read(new string[15],17).Id==null);
 SaveManager.IsDecoding=true;CountSeaChest();SaveManager.IsDecoding=false;CountSeaChest();Check(OpenedSeaChests==1 && Details(1).Length==0 && Details(5).Length==0);SeasonCatch(f);Check(SeasonScore(6)==0);SeasonNight(f);Check(SeasonScore(4)==1);var r=Details(4);Check(FishLabel(r,0)=="—" && FishLabel(r,65)=="—");
 Check(Details(4)[2]==1225 && Details(4)[3]==1250 && FishLabel(Details(4),8).Contains("1.25 kg") && Details(3).Length==0);
 Check(r[0]==2 && Details(6).Length==0);
 f.medal=true;RecordSale(200,200,Trophy.Capture(f));
 SeasonCatch(f);SeasonCatch(f);Check(SeasonScore(6)==2 && SeasonScore(3)==250);
 StoreStation.Instance.dayCounter+=6;SeasonNight(f);Check(SeasonScore(4)==7);
 var sb=new System.Text.StringBuilder(new string(';',25));WriteSeason(sb);ClearSeason();ReadSeason(sb.ToString().Split(';'));
 Check(SeasonScore(6)==2 && SeasonScore(4)==7 && Details(4)[0]==3);
 Check(Details(3)[0]==3 && FishLabel(Details(3),8).StartsWith("[gf.trophy] fish") && Sales==600);
 RecordSale(220,220,fish);Check(Details(4)[0]==3 && Sales==820);
 Check(PeriodAt(Epoch-1)+1==PeriodAt(Epoch) && PeriodAt(Epoch)==PeriodAt(Epoch+1295999));
 SyncClock(UtcSeconds+1296000);for(int i=0;i<7;i++)Check(SeasonScore(i)==0);
 Check(Details(3).Length==0 && Details(4).Length==0);
 ReadSeason(new string[26]); Check(SeasonScore(6)==0);
 FishPricing.PricePercent=500;RecordSale(500,500,fish);Check(Sales==920 && BestPrice==220);
 Console.WriteLine("PASS 15-day rollover, trophies, farming, rare ordering, 237 IDs, sales, best individual vs batch, save compatibility, Steam detail encoding");
}}
"""
with tempfile.TemporaryDirectory(dir=b/'.build-cache') as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost></PropertyGroup></Project>')
 os.environ['DOTNET_CLI_HOME']=str(b/'.build-cache')
 subprocess.run(['dotnet','build','-v:q'],cwd=d,check=True)
 subprocess.run(['dotnet','bin/Debug/net10.0/Test.dll'],cwd=d,check=True)
