"""离线回归。抽取当前源码并使用原版 GridShape，模拟 Unity、背包和玩家状态。不启动游戏。"""
import csv, os, re, struct, subprocess, tempfile
from pathlib import Path

build = Path(__file__).resolve().parents[1]
pc = build / 'DredgeFishing'
base = build / '_decomp_all'
def read(file):
    return file.read_text(encoding='utf-8-sig')

def part(source, start, end):
    i = source.index(start)
    return source[i:source.index(end, i)]

mat = read(pc/'DredgeMaterials.cs')
machine = read(pc/'DredgeCraftMachines.cs')
tide = read(pc/'TideRoomState.cs')
loc = {p.stem: dict(line.split(',', 1) for line in read(p).splitlines()
                    if ',' in line and not line.startswith('#'))
       for p in (pc/'EmbeddedAssets'/'Localization').glob('*.csv')}
assert len(loc) == 8
for lang, table in loc.items():
    assert table.keys() == loc['zh'].keys(), lang
    for k in ('machine.status.full','machine.status.clear'):
        assert table[k] and table[k].count('{0}') == int(k.endswith('clear'))
rows = [line.split('|') for line in re.findall(r'"([^"]*\|[^"]*)"', read(pc/'DredgeMaterialData.g.cs'))]
design = list(csv.reader(read(build.parent/'设计'/'畸变鱼素材掉落表.csv').splitlines()))[1:]
assert len(rows) == len(design) == len(set(row[0] for row in rows)) == 133
for r,d in zip(design, rows):
    assert [r[1],r[4]]+[v.split('（')[0] for v in r[5:9]] == d[:2]+[loc['zh'].get('item.'+v+'.name','-').strip('"') for v in d[2:]], r[1]

stubs = r"""
using System;
using System.Linq;
using System.Collections.Generic;
using RecipeReq = DredgeFishing.DredgeMaterials.RecipeReq;
using Recipe = DredgeFishing.DredgeMaterials.Recipe;
using static DredgeFishing.DredgeMaterials;
using static DredgeFishing.DredgeCraftMachines;
namespace UnityEngine {
    public class SerializeField : Attribute {}
    public static class Random {
        public static float value => 0.8f;
        public static int Range(int min, int max) => min;
    }
}
namespace DredgeFishing {
public class Tag {
    public string s; public int n;
    public Tag Enable()=>this;
    public void SetInt(int i)=>n=i;
    public int GetInt()=>n;
    public string GetString()=>s;
    public void SetString(string value)=>s=value;
}
public class GameItem {
    public GridShape modifiedShape;
    public string identifier, name;
    public int unitValue, health=60, hunger=1;
    public int GetCurrentValue()=>unitValue;
    public FishStage stage=FishStage.Adult;
    public object parentInventory;
    public bool destroyed;
    public void Destroy(){destroyed=true; bag.Remove(this);}
    Dictionary<string,Tag> tags=new();
    public bool IsTag(string id)=>tags.ContainsKey(id);
    public Tag GetTagReadonly(string id)=>tags[id];
    public void ModifyTag(string id, Action<Tag> change){
        if(!tags.ContainsKey(id))tags.Add(id,new Tag());
        change(tags[id]);
    }
}
public class GameItemElement:GameItem { public bool IsDestroyed()=>destroyed; }
public class GameGridInventory {
    public GridShape inventoryShape;
    public List<GameItem> childItems=new();
}
class FunctionalFish { public static bool IsAberrantId(string id)=>TryGetDrop(id,out _); }
class FishSpecies { public int[] stageStartDays=new int[6]; public float maxHealth=100; }
class AquacultureHelper {
    public static bool IsDead(GameItem f)=>false;
    public static FishSpecies GetSpecies(GameItem f)=>new();
    public static FishStage GetStage(GameItem f)=>f.stage;
    public static float GetHealth(GameItem f)=>f.health;
    public static float GetHunger(GameItem f)=>f.hunger;
}
class Debug { public static void LogWarning(string msg){} }
class ChestReward {public GameItem Item; public string Name; public long Value; public object Icon;}
class SeaChests {public static object LoadItemIcon(GameItem i)=>null;}
class ChestReveal {public static void Present(GameItem box,List<ChestReward> loot)=>OpenOldSealedBox(box);}
class Loc {public static string T(string k)=>k;}
class StoreUIManager {public static StoreUIManager Instance=new(); public void Notify(string k){}}
class AudioManager {public static AudioManager Instance=new(); public void Play3(string k){}}
class Mathf {public static int Max(int a,int b)=>Math.Max(a,b);}
class TideRoomState {
    public static int _sealedSinceRare,_sealedSinceLegend;
    static void Save(){}
"""
source = stubs + part(tide,'public static void GetSealedBoxPity','public static void AddBlessRefreshBonus') + """
}
public static partial class DredgeMaterials {
    public static int capacity=0;
    public static bool failSpawn;
    public static List<GameItem> bag=new();
    static GameItem CreateMaterial(string id)=>failSpawn ? null : new GameItem{identifier=id};
    static GameItem CreateCrafted(string id)=>new GameItem{identifier=id};
    static bool TryAddToPlayerBag(GameItem it) {
        if(bag.Count>=capacity) return false;
        bag.Add(it); it.parentInventory=bag; return true;
    }
"""
source += part(mat,'public const string MaterialTag','public static void Init()')
source += part(mat,'public static MaterialDef MaterialOf','private static GameItem NewItem')
source += part(mat,'public static void OpenOldSealedBox','private static string MaterialName')
source += part(mat,'private static bool FarmFishReady','// ------------------------------------------------------------------ 活体触须开锁器').replace('private static bool FarmFishReady','public static bool FarmFishReady').replace('private static void TickOneFarmFish','public static void TickOneFarmFish')
source += '}\npublic static class DredgeCraftMachines {\n'
source += part(machine,'public const string InputTag','private static GameGridInventory FirstGridOfPanel').replace('private static readonly','public static readonly')
source += part(machine,'private static int GridOrder','private static string ProductName').replace('private static Recipe FindMatch','public static Recipe FindMatch')
source += part(machine,'private static bool FitsOutput','public static bool ProcessNight').replace('private static bool','public static bool')
source += r"""
}
class Tests {
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static GameItem Item(string key,int index=0)=>new GameItem{identifier=key,
        modifiedShape=new GridShapeBuilder().SetData("1",1).SetPosition(index%6,index/6)};
    static int Main(){
        try { Run(); return 0; }
        catch(Exception ex){ Console.Error.WriteLine("FAIL: "+ex); return 1; }
    }
    static void Run(){
        Check(SpriteKeys().Distinct().Count()==66,"sprite count");
        foreach(string key in SpriteKeys()) {
            Check(TryGetFootprint(key,out int w,out int h,out string mask)&&mask.Length==w*h,key);
            Console.WriteLine($"ICON {key} {w} {h}");
        }
        var tank=new GameItem{identifier="dredge_anchovy_ab_1"};
        tank.stage=FishStage.Adolescent; TickOneFarmFish(tank);
        Check(!tank.IsTag(FarmProgressTag),"premature progress");
        tank.stage=FishStage.Adult; tank.hunger=0; Check(!FarmFishReady(tank),"hungry");
        tank.hunger=1; tank.health=59; Check(!FarmFishReady(tank),"sick");
        tank.health=60; TickOneFarmFish(tank);
        Check(tank.IsTag(FarmProgressTag)&&tank.GetTagReadonly(FarmProgressTag).n==1,"first adult night at 60% health");
        tank.stage=FishStage.Elder; TickOneFarmFish(tank); TickOneFarmFish(tank);
        var pending=tank.GetTagReadonly(FarmPendingTag);
        Check(pending.s=="dredge_mat_scale_1","farm output");
        for(int n=0;n<2;n++){
            List<GameItem> pieces=new(); AppendButcherDrops(tank,pieces);
            Check(pieces.Count==2&&pending.s=="dredge_mat_scale_1","failed tray retry");
            foreach(var i in pieces)i.Destroy();
        }
        TickOneFarmFish(tank); Check(pending.s!=""&&bag.Count==0,"bag full");
        capacity=1; TickOneFarmFish(tank);Check(pending.s==""&&bag.Count==1,"deliver pending");
        bag.Clear();
        int count=0;
        foreach(var pair in _recipes){
            var machine=Item(pair.Key);
            foreach(var recipe in pair.Value){
                count++;
                var list=new List<GameItem>();
                if(recipe.SharedMixFamilies){
                    for(int i=7;i>=0;i--)list.Add(Item("dredge_mat_fin_1",i));
                    Check(FindMatch(machine,list,out _)==null,"one family");
                    list.Add(Item("dredge_mat_shell_1",8));
                } else foreach(var req in recipe.Reqs){
                    string k=req.Id??SharedMaterials.First(m=>m.Family==req.Family&&m.Tier>=req.MinTier&&m.Tier<=req.MaxTier).Id;
                    for(int j=0;j<req.Count;j++)list.Add(Item(k,list.Count));
                }
                var result=FindMatch(machine,list,out var chosen);
                Check(result==recipe&&chosen.Distinct().Count()==chosen.Count,recipe.ProductId);
                if(recipe.SharedMixFamilies)
                    Check(chosen.Count==8&&chosen.Contains(list[8])&&!chosen.Contains(list[0]),"mix order");
                list.Remove(chosen.Last());
                Check(FindMatch(machine,list,out _)==null,"incomplete "+recipe.ProductId);
            }
        }
        Check(count==14,"recipes");
        var grid=new GameGridInventory();
        grid.inventoryShape=new GridShapeBuilder().SetData("011101110111",4);
        Check(FitsOutput(grid,"dredge_craft_gaze_lamp"),"rotated output");
        Check(!FitsOutput(grid,OldSealedBoxId),"fragmented space");
        grid.childItems.Add(Item("block",6));
        Check(!FitsOutput(grid,"dredge_craft_gaze_lamp"),"blocked");
        grid.childItems.Clear();
        grid.inventoryShape=new GridShapeBuilder().SetData("0000",2).SetPosition(3,2);
        Check(FitsOutput(grid,OldSealedBoxId),"offset");
        grid.inventoryShape=new GridShapeBuilder().SetData("1111",2);
        Check(!FitsOutput(grid,OldSealedBoxId),"full");
        var box=new GameItemElement{identifier=OldSealedBoxId};
        TideRoomState._sealedSinceRare=9;
        OpenOldSealedBox(box);
        Check(!box.destroyed&&bag.Count==0&&TideRoomState._sealedSinceRare==9,"partial rollback");
        capacity=20; failSpawn=true; OpenOldSealedBox(box);
        Check(!box.destroyed&&bag.Count==0&&TideRoomState._sealedSinceRare==9,"missing loot");
        failSpawn=false; OpenOldSealedBox(box); OpenOldSealedBox(box);
        Check(box.destroyed&&bag.Count==3&&TideRoomState._sealedSinceRare==0&&TideRoomState._sealedSinceLegend==1,"rare/reentrant/replay");
        TideRoomState._sealedSinceLegend=59;
        OpenOldSealedBox(new GameItemElement{identifier=OldSealedBoxId});
        Check(TideRoomState._sealedSinceLegend==0&&bag.Count==7,"legend");
        Console.WriteLine("PASS farm, butcher, 14 recipes, grid, box rollback, reentry, pity");
    }
}
}
"""
cache=build/'.build-cache'
cache.mkdir(exist_ok=True)
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT='1',
         DOTNET_NOLOGO='1',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',NuGetAudit='false')
with tempfile.TemporaryDirectory(dir=cache) as tmp:
    out=Path(tmp)
    for name in ('GridShape.cs','GridShapeBuilder.cs','FishStage.cs'):
        (out/name).write_bytes((base/name).read_bytes())
    (out/'Drops.cs').write_bytes((pc/'DredgeMaterialData.g.cs').read_bytes())
    (out/'Tests.cs').write_text(source,encoding='utf-8')
    (out/'Tests.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>')
    subprocess.run(['dotnet','build',str(out/'Tests.csproj'),'-c','Release','-v:q'],env=env,check=True)
    assert not (out/'bin'/'Release'/'net10.0'/'Tests.exe').exists()
    run=subprocess.run(['dotnet',str(out/'bin'/'Release'/'net10.0'/'Tests.dll')],env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    lines=run.stdout.decode('utf-8','replace').splitlines()
    for line in lines:
        if line.startswith('ICON '):
            _,key,w,h=line.split()
            image=pc/'EmbeddedAssets'/'Textures'/'Items'/(key+'.png')
            assert struct.unpack('>II',image.read_bytes()[16:24])==(int(w)*64,int(h)*64),key
        else:
            print(line)
    if run.returncode: raise SystemExit(run.returncode)
print('PASS 133 drops, 66 icon dimensions, 8 locale key sets')
