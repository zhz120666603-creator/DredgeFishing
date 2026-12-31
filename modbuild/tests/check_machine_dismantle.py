"""Extract actual machine evacuation code and execute it against original GridShape geometry
with model inventories. Does not run Unity, the game, or an executable AppHost."""
from pathlib import Path
import os,subprocess,tempfile
build=Path(__file__).resolve().parents[1]
orig=build/"_decomp_all"
src=(build/"DredgeFishing/DredgeCraftMachines.cs").read_text(encoding="utf-8-sig")
assert 'if (!DredgeCraftMachines.EvacuateForDismantle(machine))' in src
assert 'RuinedMachineHelper.Dismantle(machine, tool);' in src
assert 'typeof(GameItemElement)' not in src and 'typeof(GameItem), nameof(GameItem.Destroy)' not in src
body=src[src.index("        internal static bool IsProtectedMachine("):src.index("        private static string SelectedRequirements(")]
migration=src[src.index("        private const string GridVersion"):src.index("        private static string Selection")]
migration=migration.replace('        [HarmonyPatch(typeof(SaveManager), "DecodeNodesInternal")]','').replace("private static void Prefix","public static void Prefix")
stubs=r"""
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine { public class SerializeField : Attribute {} }
public static class Debug { public static void LogWarning(string x) { Console.WriteLine(x); } }
public class GameItem {
 public string identifier;
 public GameInventory parentInventory;
 public GridShape modifiedShape;
 public int unitCount=1;
 public bool locked,pinned,owned=true,removable=true;
 public List<GameInventory> Stores=new();
 public bool IsID(string id)=>identifier==id;
 public int MaxNumRemove()=>removable?unitCount:0;
 public bool MayRemove()=>removable&&parentInventory!=null;
}
public class GameInventory {
 public GameItem Owner;
 public List<GameItem> childItems=new();
 public virtual bool UncheckedAccept(GameItem i) {
   if(i.parentInventory!=null)return false;
   childItems.Add(i); i.parentInventory=this; return true;
 }
 public virtual bool Expel(GameItem i) {
   if(i.parentInventory!=this||!childItems.Remove(i))return false;
   i.parentInventory=null;return true;
 }
}
public class GameGridInventory:GameInventory {
 public GridShape inventoryShape;
 public bool FailNextAccept;
 public override bool UncheckedAccept(GameItem i) {
   if(FailNextAccept){FailNextAccept=false;return false;}
   return base.UncheckedAccept(i);
 }
 public SlotMarker TryInventorySlot(GameItem i,int count,GridShape shape) {
   var s=new SlotMarker{item=i,inventory=this,itemGridShape=shape};
   if(shape.FullyIntersects(inventoryShape,(cell,slot)=>cell!=1||slot==0) &&
      childItems.All(x=>x==i||!shape.Intersects(x.modifiedShape)))
         s.numTransfer=Math.Min(count,i.MaxNumRemove());
   return s;
 }
}
public class TagSystem {
 public bool migrated;
 public bool IsTag(string key)=>migrated;
 public void EnableTag(string key)=>migrated=true;
}
public class SaveItemNode {
 public string identifier;
 public long uuid;
 public TagSystem itemState=new();
 public List<long> childItems=new();
 public List<int> childItemInventoryNode=new();
 public GridShapeBuilder itemShape=new(4,4),itemModifiedShape=new(4,4);
}
public class SlotMarker {
 public GameItem item,targetItem; public GameInventory inventory;public GridShape itemGridShape;public int numTransfer;
 public bool IsValid()=>numTransfer>0;
 public int TryAcceptOnce(int count) {
   if(count>numTransfer||!item.parentInventory.Expel(item))return 0;
   item.modifiedShape=new GridShapeBuilder(itemGridShape).Clone();
   return inventory.UncheckedAccept(item)?count:0;
 }
}
public static class GeneralHelper {
 public static bool IsItemOwned(GameItem a)=>a.owned;
 public static bool IsItemOwned(GameItem a,GameItem b)=>a.owned&&b.owned;
 public static bool IsItemLocked(GameItem a)=>a.locked;
}
public static class ItemPinHelper {public static bool IsPinned(GameItem a)=>a.pinned;}
public class EmporiumEntry {
 public static EmporiumEntry Instance=new();
 public GameGridInventory invElement,backInvinvElement;
 public List<GameItem> owned=new();
 public List<GameItem> GetAllOwnedItems()=>owned;
}
public static class GraphUtils {
 public static T FindParentType<T>(object x) where T:class => x is GameInventory i?i.Owner as T: x is GameItem item?item.parentInventory?.Owner as T:null;
 public static List<T> FindChildrenType<T>(GameItem item) where T:class=>item.Stores.OfType<T>().ToList();
}
public static class DredgeMaterials {
 public const string ArmoryMachineId="a",CurioMachineId="c",BoxPressMachineId="b";
 public static bool TryAddToPlayerBag(GameItem item)=>false;
}
public static class DredgeCraftMachines {
 private static HashSet<GameItem> _processing=new();
 private static bool FindGrids(GameItem machine,out GameGridInventory input,out GameGridInventory output){
   input=machine.Stores.OfType<GameGridInventory>().FirstOrDefault();
   output=machine.Stores.OfType<GameGridInventory>().Skip(1).FirstOrDefault();
   return input!=null&&output!=null;
 }
 private static List<GameGridInventory> StockSlots(GameItem machine)=>machine.Stores.OfType<GameGridInventory>().Skip(2).ToList();
 private static void RefreshStatus(GameItem machine){}
"""
tests=r"""
}
public class Tests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static GridShape Shape(string s="1",int w=1,int x=0,int y=0)=>new GridShapeBuilder().SetData(s,w).SetPosition(x,y);
 static GameGridInventory Bag(int w,int h)=>new(){inventoryShape=Shape(new string('0',w*h),w)};
 static GameItem Item(GameInventory inv,string id="material",string s="1",int w=1,int x=0,int y=0){
    var i=new GameItem{identifier=id,modifiedShape=Shape(s,w,x,y)};
    Check(inv.UncheckedAccept(i),"test setup");return i;
 }
 static (GameItem machine,GameItem tool,GameGridInventory input,GameGridInventory output,GameGridInventory stock) Setup(int main,int back){
    EmporiumEntry.Instance=new(){invElement=Bag(main,1),backInvinvElement=Bag(back,1)};
    var work=Bag(9,4);
    var machine=Item(work,DredgeMaterials.BoxPressMachineId);
    var tool=Item(work,"welder",x:1);
    var input=Bag(6,4);var output=Bag(6,4);var stock=Bag(16,8);
    machine.Stores.AddRange(new GameInventory[]{input,output,stock});
    foreach(var inv in machine.Stores)inv.Owner=machine;
    EmporiumEntry.Instance.owned.AddRange(new[]{machine,tool});
    return(machine,tool,input,output,stock);
 }
 static int Main(){try{
    var press=new SaveItemNode{identifier="b"};
    var nodes=new List<SaveItemNode>{press};
    for(int n=1;n<=10;n++){
      press.childItems.Add(n);press.childItemInventoryNode.Add(n+1);
      nodes.Add(new SaveItemNode{uuid=n});
    }
    DredgeCraftMachines.StockMigration.Prefix(nodes);
    Check(press.childItemInventoryNode.SequenceEqual(new[]{2,3,4,4,4,4,4,4,4,4}),"inventory mapping");
    var cells=new HashSet<int>();
    foreach(var node in nodes.Skip(3)){
      var shape=node.itemModifiedShape.Build();
      Check(shape.minX==node.itemShape.minX && shape.minY==node.itemShape.minY,"shape agreement");
      for(int x=shape.minX;x<shape.minX+4;x++)for(int y=shape.minY;y<shape.minY+4;y++)
        Check(x>=0&&x<16&&y>=0&&y<8&&cells.Add(x+16*y),"stock overlap");
    }
    nodes[3].itemModifiedShape.SetPosition(7,2);
    DredgeCraftMachines.StockMigration.Prefix(nodes);
    Check(nodes[3].itemModifiedShape.minX==7 && cells.Count==128,"reload preserves custom position");
    Console.WriteLine("PASS: eight full slots migrated, repeat decode preserves grid");
    var (m,t,i,o,s)=Setup(2,1);
    GameItem a=Item(i), b=Item(o,"product"), c=Item(s,"stored");
    Check(DredgeCraftMachines.CanDismantle(t,m),"welder valid");
    Check(DredgeCraftMachines.EvacuateForDismantle(m),"all three storage types evacuated");
    Check(i.childItems.Count+o.childItems.Count+s.childItems.Count==0,"machine empty");
    Check(EmporiumEntry.Instance.invElement.childItems.Count+EmporiumEntry.Instance.backInvinvElement.childItems.Count==3,"three exact items in bags");
    Check(new[]{a,b,c}.All(x=>x.parentInventory!=null),"identity retained");
    (m,t,i,o,s)=Setup(1,1);a=Item(i);b=Item(o);c=Item(s);
    Check(!DredgeCraftMachines.EvacuateForDismantle(m),"full bag blocks");
    Check(a.parentInventory==i&&b.parentInventory==o&&c.parentInventory==s,"preflight never moves originals");
    Check(EmporiumEntry.Instance.invElement.childItems.Count==0,"no partially evacuated items on full");
    (m,t,i,o,s)=Setup(3,1);a=Item(i);b=Item(o);b.locked=true;c=Item(s);
    Check(!DredgeCraftMachines.EvacuateForDismantle(m),"locked content blocks");
    Check(a.parentInventory==i&&b.parentInventory==o&&c.parentInventory==s,"locked case intact");
    (m,t,i,o,s)=Setup(1,1);a=Item(i,x:3);b=Item(o,x:2);
    EmporiumEntry.Instance.backInvinvElement.FailNextAccept=true;
    Check(!DredgeCraftMachines.EvacuateForDismantle(m),"injected late accept failure blocks");
    Check(a.parentInventory==i&&b.parentInventory==o&&a.modifiedShape.minX==3&&b.modifiedShape.minX==2,"rollback restores exact shape and source");
    Check(EmporiumEntry.Instance.invElement.childItems.Count==0&&EmporiumEntry.Instance.backInvinvElement.childItems.Count==0,"rollback no duplicate");
    (m,t,i,o,s)=Setup(3,1);a=Item(i);m.pinned=true;
    Check(!DredgeCraftMachines.CanDismantle(t,m),"pinned machine blocks");
    Console.WriteLine("PASS: exact input/output/stock evacuation, full/locked bag preflight, late rollback, pinned machine");
    return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
"""
cache=build/".build-cache"
cache.mkdir(exist_ok=True)
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_NOLOGO="1",NuGetAudit="false")
with tempfile.TemporaryDirectory(dir=cache) as tmp:
 out=Path(tmp)
 for name in ("GridShape.cs","GridShapeBuilder.cs"):
  (out/name).write_bytes((orig/name).read_bytes())
 (out/"Tests.cs").write_text(stubs+migration+body+tests,encoding="utf-8")
 (out/"Tests.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>')
 subprocess.run(["dotnet","build",str(out/"Tests.csproj"),"-c","Release","-v:q"],env=env,check=True)
 assert not (out/"bin/Release/net10.0/Tests.exe").exists()
 subprocess.run(["dotnet",str(out/"bin/Release/net10.0/Tests.dll")],env=env,check=True)
