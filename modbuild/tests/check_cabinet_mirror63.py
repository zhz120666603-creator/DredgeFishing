
from pathlib import Path
import tempfile,subprocess,re,json,os
root=Path(__file__).resolve().parents[1]
def block(s,marker):
    a=s.index(marker); b=s.index("{",a);depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        if s[i]=="}":
            depth-=1
            if not depth:return s[a:i+1]
    raise AssertionError(marker)
stub=r'''
using System;
using System.Collections.Generic;
using System.Text.Json;
struct Vector2 {
 public float x,y; public Vector2(float x,float y){this.x=x;this.y=y;}
 public static Vector2 zero=>new(0,0);
 public static Vector2 operator +(Vector2 a,Vector2 b)=>new(a.x+b.x,a.y+b.y);
 public static Vector2 operator -(Vector2 a,Vector2 b)=>new(a.x-b.x,a.y-b.y);
 public static Vector2 operator *(Vector2 a,float f)=>new(a.x*f,a.y*f);
}
struct Color32 {public byte r,g,b,a;public Color32(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;}}
struct Rect {public float x,y,width,height;public Rect(float x,float y,float w,float h){this.x=x;this.y=y;width=w;height=h;}}
class Texture {public int width=2048,height=1152;}
class Sprite {public Texture texture=new();public Rect rect=new(0,0,2048,1152);}
struct UIVertex {public Vector2 position;public Color32 color;public static UIVertex simpleVert=>new();}
class VertexHelper {
 public List<float[]> vertices=new();
 public List<int[]> triangles=new();
 public int currentVertCount=>vertices.Count;
 public void Clear(){vertices.Clear();triangles.Clear();}
 public void AddVert(Vector2 p,Color32 c,Vector2 uv)=>vertices.Add(new float[]{p.x,p.y,c.r,c.g,c.b,c.a,uv.x,uv.y});
 public void AddTriangle(int a,int b,int c)=>triangles.Add(new int[]{a,b,c});
 public void PopulateUIVertex(ref UIVertex v,int i){var a=vertices[i]; v.position=new Vector2(a[0],a[1]);v.color=new Color32((byte)a[2],(byte)a[3],(byte)a[4],(byte)a[5]);}
 public void SetUIVertex(UIVertex v,int i){var a=vertices[i];a[2]=v.color.r;a[3]=v.color.g;a[4]=v.color.b;a[5]=v.color.a;}
}
class MaskableGraphic {
 protected static Texture s_WhiteTexture=new();
 public virtual Texture mainTexture=>s_WhiteTexture;
 protected void SetVerticesDirty(){}
 protected void SetMaterialDirty(){}
 protected virtual void OnPopulateMesh(VertexHelper helper){}
 public void Populate(VertexHelper h)=>OnPopulateMesh(h);
}
'''
test=r'''
class Test {
 static void C(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Main(){
  for(int i=0;i<=20;i++)for(int j=0;j<=20;j++){
   float x=i/20f,y=j/20f;
   var p=CabinetMirrorGraphic.Point(x,y);
   // Edges in floating arithmetic are checked just inside the actual mesh.
   if(i>0&&i<20&&j>0&&j<20)C(CabinetMirrorGraphic.Contains(p),"inside");
   C(p.x+CabinetMirrorGraphic.CenterX>=166&&p.x+CabinetMirrorGraphic.CenterX<=238,"within cabinet");
  }
  foreach(var p in new[]{CabinetMirrorGraphic.Point(-.1f,.5f),CabinetMirrorGraphic.Point(1.1f,.5f),
       CabinetMirrorGraphic.Point(.5f,-.03f),CabinetMirrorGraphic.Point(.5f,1.03f)})
    C(!CabinetMirrorGraphic.Contains(p),"outside hit");
  var white=new Color32(255,255,255,128);
  var dark=CabinetMirrorGraphic.ShadowLighting(new Vector2(-36,-360),white,false);
  var light=CabinetMirrorGraphic.ShadowLighting(new Vector2(36,360),white,false);
  var glass=CabinetMirrorGraphic.ShadowLighting(new Vector2(0,0),white,true);
  C(dark.r>=120&&dark.r<145&&light.r>dark.r&&light.r<205,"dim cabinet light gradient");
  C(light.b<light.r&&dark.a==128&&light.a==128&&glass.a==128,"warm bronze, alpha preserved");
  C(glass.r<230&&glass.r>dark.r,"subdued glass");
  var output=new Dictionary<string,object>();
  foreach(CabinetMirrorGraphic.Layer mode in Enum.GetValues(typeof(CabinetMirrorGraphic.Layer))){
   var mesh=new CabinetMirrorGraphic();mesh.Bind(mode,(mode==CabinetMirrorGraphic.Layer.Glass||mode==CabinetMirrorGraphic.Layer.Metal)?new Sprite():null);
   var h=new VertexHelper();mesh.Populate(h);
   C(h.vertices.Count>0&&h.triangles.Count>0,"populated");
   foreach(var t in h.triangles)foreach(int i in t)C(i>=0&&i<h.vertices.Count,"valid triangle");
   foreach(var v in h.vertices){C(float.IsFinite(v[0])&&float.IsFinite(v[1]),"finite");C(v[4]>=0&&v[4]<=255&&v[5]>=0&&v[5]<=255,"color");}
   if(mode==CabinetMirrorGraphic.Layer.Glass||mode==CabinetMirrorGraphic.Layer.Metal)foreach(var v in h.vertices)C(v[6]>0&&v[6]<1&&v[7]>0&&v[7]<1,"authorized room UV");
   if(mode==CabinetMirrorGraphic.Layer.Outline){
    C(h.vertices.Count==48,"white feathered three rings");
    foreach(var v in h.vertices)C(v[2]==255&&v[3]==255&&v[4]==255,"only white");
   }
   output[mode.ToString()]=new{vertices=h.vertices,triangles=h.triangles};
  }
  Console.WriteLine("PASS 441 points, polygon hit, five mesh layers with textured brass, white outer outline, source UV, ambient lighting");
  Console.WriteLine(JsonSerializer.Serialize(output));
 }
}
'''
for pc in [root/"DredgeFishing",root/"DredgeFishing-Mobile"]:
    s=(pc/"TideRoomUI.cs").read_text(encoding="utf-8-sig")
    assert "CabinetMirrorGraphic.Contains(p)" in s and "SetMirrorHover(mirrorHover)" in s 
    assert 'CabinetMirrorGraphic.Layer.Metal,_spRoomBg' in s
    assert "_mirrorGlow.enabled=false" in s and "if (_mirrorGlow != null && _mirrorGlow.enabled != hover)" in s
    assert "hoverRelic == null && MirrorContains(mouse)" in s
    assert s.index("BuildWallMirror();") < s.index("BuildSlot(",s.index("BuildWallMirror();"))
    coords=[tuple(map(float,re.search(rf"{name}=new Vector2\((\d+),(\d+)\)",s).groups())) for name in ("TL","TR","BR","BL")]
    left=min(x for x,y in coords)-15;right=max(x for x,y in coords)+15
    top=min(y for x,y in coords)-15;bottom=max(y for x,y in coords)+15
    assert 145<left<180 and 245<right<260 and 200<top<220 and 930<bottom<990
    # Real cabinet side plane: near upright on right is taller; upper/lower edges diverge.
    tl,tr,br,bl=coords
    assert tr[1]<tl[1] and br[1]>bl[1] and br[1]-tr[1]>bl[1]-tl[1]
    assert max(x for x,y in coords)<244 and min(x for x,y in coords)>154
    assert bottom-top>650
    specs=re.findall(r'new SlotSpec\s*\{ Kind = "([^"]+)",.*?HitCx\s*=\s*(\d+),\s*HitCy\s*=\s*(\d+),\s*HitW\s*=\s*(\d+),\s*HitH\s*=\s*(\d+)',s)
    assert len(specs)==13
    for kind,cx,cy,w,h in specs:
        cx,cy,w,h=map(float,(cx,cy,w,h))
        assert right<cx-w/2 or left>cx+w/2 or bottom<cy-h/2 or top>cy+h/2,kind
    code=stub+block(s,"internal sealed class CabinetMirrorGraphic")+test
    with tempfile.TemporaryDirectory(prefix="mirror63-",dir=root/".build-cache") as tmp:
        t=Path(tmp); (t/"P.cs").write_text(code,encoding="utf8")
        (t/"P.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding="utf8")
        subprocess.run(["dotnet","build",str(t/"P.csproj"),"-c","Release","-v:q"],check=True)
        result=subprocess.check_output(["dotnet",str(t/"bin/Release/net10.0/P.dll")],text=True,encoding="utf-8").splitlines()
        print(pc.name,result[0])
        if pc.name=="DredgeFishing" and os.environ.get("MIRROR_PREVIEW_JSON"):
            dest=Path(os.environ["MIRROR_PREVIEW_JSON"]);dest.parent.mkdir(parents=True,exist_ok=True);dest.write_text(result[-1],encoding="utf8")
    print(pc.name,"PASS cabinet-side bounds, 13 original slots, exact hover priority")

