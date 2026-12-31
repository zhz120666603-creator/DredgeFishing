"""Use actual icon crop/warp code and atlas pixels; verify container integration contracts."""
from pathlib import Path
import re,subprocess,tempfile,csv
from PIL import Image
root=Path(__file__).resolve().parents[1]
def method(s,name):
    m=re.search(r"(?:public|internal|private) static [\w\[\]]+ "+name+r"\(",s);assert m,name
    b=s.index("{",m.end());depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        elif s[i]=="}":
            depth-=1
            if depth==0:return s[m.start():i+1]
    raise AssertionError(name)
for folder in ["DredgeFishing","DredgeFishing-Mobile"]:
    d=root/folder;s=(d/"DecorativeAquariums.cs").read_text("utf-8-sig");t=(d/"FishingTools.cs").read_text("utf-8-sig")
    f=(d/"DredgeFishingMod.cs").read_text("utf-8-sig")
    a=(d/"TechTankAquaculture.cs").read_text("utf-8-sig")
    assert re.findall(r'new Definition\("(\w+)", (\d+), (\d+), (\d+), (\d+)\)',s)==[("coral","2","8","300","0"),("mechanical","3","12","700","1"),("jade","4","16","1500","2")]
    assert "DecorativeAquariums.Register(dir);" in t
    assert "FishingTools.BuildTankWindow(item, def.Capacity, def.Name);" in s
    assert "FishingTools.ReloadTankState(loaded);" in s and "AttachIcon(element, def)" in s
    assert "BuildTankWindow(item, TankCols, Loc.ToolName(def))" in t
    assert "new GameGridInventory(capacity, capacity)" in t
    assert "aquarium != null ? aquarium.Capacity : TankSizeForLevel(level)" in t
    assert "TankView.Attach(grid)" in t and "TankView.Attach(tankGrid)" in t
    assert "TechTankAquaculture.BindNightCycle(item)" in t and "ContainerHelper.InitContainerItem(inv, item, TankAllowedTags, null)" in t
    assert "AquacultureHelper.TickTank(basket, grid" in a
    assert "DecorativeAquariums.IsAquariumId(bag.identifier)" in t
    assert "foreach (var aquarium in DecorativeAquariums.All)" in t
    assert "if (item.identifier == BasketId) item.EnableTag(\"NESTABLE_DEVICE_TAG\"); else item.DisableTag" in t
    assert "GetOwnedLevel(BasketId)" in t and "GetOwnedLevel(RodId)" in t
    assert "DecorativeAquariums.EnsureSprites(loaded, grid)" in f
    assert "var aquarium = DecorativeAquariums.Find(spriteKey)" in f
    for lang in "zh en ja de fr es ru pl".split():
        with (d/"EmbeddedAssets/Localization"/(lang+".csv")).open(encoding="utf-8-sig",newline="") as file:
            rows=[r for r in csv.reader(file) if r and r[0].startswith("aquarium.")]
        assert len(rows)==4 and all(r[1].strip() for r in rows)
    # Read original asset (no modification), convert to raw pixel input using Unity bottom-left row order.
    src=Image.open(d/"EmbeddedAssets/Textures/Achievements/ach_ocean.png").convert("RGBA")
    w,h=src.size; assert w>=1263 and h>=1245
    raw=src.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes()
    state=s[s.index("private sealed class FishLayer"):s.index("private static readonly IconArt[]")]
    motion=s[s.index("private static int[][] FishPolygons"):s.rindex("\n    }\n    public sealed class AquariumIconTicker")]
    code=r"""
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
struct Color32 {public byte r,g,b,a; public Color32(byte R,byte G,byte B,byte A){r=R;g=G;b=B;a=A;}}
struct Vector2 {public float x,y;public Vector2(float X,float Y){x=X;y=Y;}}
enum TextureFormat{RGBA32}
enum FilterMode{Bilinear,Trilinear}
enum TextureWrapMode{Clamp}
class Texture2D {
 public int width,height;public string name;public FilterMode filterMode;public TextureWrapMode wrapMode;
 Color32[] p;public int updates;
 public Texture2D(int w,int h,TextureFormat f,bool mip){width=w;height=h;p=new Color32[w*h];}
 public void SetPixels32(Color32[] a){p=(Color32[])a.Clone();}
 public Color32[] GetPixels32()=>(Color32[])p.Clone();
 public void Apply(bool x,bool y){updates++;}
}
class Sprite {public Texture2D texture;}
class CanvasRenderer{public bool cull;}
class Image{public bool isActiveAndEnabled=true;public CanvasRenderer canvasRenderer=new();public Sprite sprite;}
static class Time{public static float unscaledTime;}
static class Mathf{
 public static float Max(float a,float b)=>Math.Max(a,b);
 public static int Max(int a,int b)=>Math.Max(a,b);
 public static float Clamp01(float x)=>Math.Clamp(x,0,1);
 public static int Clamp(int x,int a,int b)=>Math.Clamp(x,a,b);
 public static float Sin(float x)=>MathF.Sin(x);
 public static float Cos(float x)=>MathF.Cos(x);
 public static float Abs(float x)=>MathF.Abs(x);
 public static int RoundToInt(float x)=>(int)MathF.Round(x);
}
class Test {
 const int IconSize=486;
"""+state+r"""
 static IconArt[] Arts=new IconArt[3];
"""+method(s,"Crop")+method(s,"Mask")+motion+r"""
 static void Check(bool b,string m){if(!b)throw new Exception(m);}
 static bool Same(Color32 a,Color32 b)=>a.r==b.r&&a.g==b.g&&a.b==b.b&&a.a==b.a;
 static void Main(string[] args){
  byte[] raw=File.ReadAllBytes(args[0]);int w=int.Parse(args[1]),h=int.Parse(args[2]);
  var pixels=new Color32[w*h];for(int i=0;i<pixels.Length;i++)pixels[i]=new(raw[i*4],raw[i*4+1],raw[i*4+2],raw[i*4+3]);
  var atlas=new Texture2D(w,h,TextureFormat.RGBA32,false);atlas.SetPixels32(pixels);
  for(int col=0;col<3;col++){
   var art=BuildArt(atlas,col);Check(art!=null,"crop");
   Arts[col]=art;var image=new Image{sprite=new Sprite{texture=art.Texture}};
   int maxChanged=0,maxFish=0,maxFlow=0,maxPlant=0;int originalOpaque=art.Base.Count(x=>x.a>=245);
   Check(art.Fish.Length==(col==2?2:1),"fish count");
   foreach(var f in art.Fish)Check(f.Pixels.Count(x=>x.a>64)>500 && f.AmpX>=20,"separated fish layer");
   var first=art.Texture.GetPixels32();
   for(int t=1;t<=60;t++){
    Time.unscaledTime=t*.13f;int before=art.Texture.updates;
    Tick(col,image);Check(art.Texture.updates==before+1,"tick");
    Tick(col,image);Check(art.Texture.updates==before+1,"shared throttle");
    var frame=art.Texture.GetPixels32();int changed=0,fc=0,wc=0,pc=0;
    string exportDir=Environment.GetEnvironmentVariable("AQUARIUM_PREVIEW_DIR");
    if(!string.IsNullOrEmpty(exportDir)){
     byte[] rgba=new byte[frame.Length*4];
     for(int j=0;j<frame.Length;j++){rgba[j*4]=frame[j].r;rgba[j*4+1]=frame[j].g;rgba[j*4+2]=frame[j].b;rgba[j*4+3]=frame[j].a;}
     File.WriteAllBytes(Path.Combine(exportDir,$"tier{col}_{t:D2}.rgba"),rgba);
    }
    for(int i=0;i<frame.Length;i++){
     Check(art.Base[i].a==frame[i].a,"silhouette changed");
     if(!Same(frame[i],first[i])){
      changed++;var c=frame[i];if(c.r>c.b*1.1f&&c.r>130)fc++;
      if(art.Water[i]>.2f)wc++;if(art.Plant[i]>.05f)pc++;
     }
    }
    maxChanged=Math.Max(maxChanged,changed);maxFish=Math.Max(maxFish,fc);maxFlow=Math.Max(maxFlow,wc);maxPlant=Math.Max(maxPlant,pc);
   }
   Check(originalOpaque>20000&&maxChanged>2500&&maxFish>500&&maxFlow>100&&maxPlant>10,"too little motion");
   image.canvasRenderer.cull=true;int updates=art.Texture.updates;Time.unscaledTime+=1;Tick(col,image);Check(art.Texture.updates==updates,"hidden paused");
   Console.WriteLine($"tier {col}: opaque={originalOpaque} changed={maxChanged} fish={maxFish} water={maxFlow} plant={maxPlant}");
  }
 }
}
"""
    with tempfile.TemporaryDirectory() as td:
        p=Path(td);(p/"test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>')
        (p/"Program.cs").write_text(code,encoding="utf-8")
        (p/"atlas.rgba").write_bytes(raw)
        subprocess.run(["dotnet","run","--project",str(p/"test.csproj"),"-c","Release","--",str(p/"atlas.rgba"),str(w),str(h)],check=True)
    print(folder,"PASS 3 real atlas crops, 180 sampled animation frames, shared throttle, native resolution, true fish layer motion, exact alpha, tank integration and locales",flush=True)
