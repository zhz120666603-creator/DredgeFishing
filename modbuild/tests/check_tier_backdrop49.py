"""Offline source-mesh regression for user-approved v3.47.49 rear motifs.
Extract the actual implementation and compile it with minimal Unity API stubs.
Not a Unity renderer or a PC/mobile in-game test.
"""
from pathlib import Path
import tempfile,subprocess,sys,re
b=Path(__file__).resolve().parents[1]
src=Path(sys.argv[1]) if len(sys.argv)>1 else b/'DredgeFishing/FishShowcase.cs'
s=src.read_text('utf-8-sig')
assert 'class TierBackdrop : MaskableGraphic' in s,'six rear motifs not implemented'
start=s.index('    public sealed class TierBackdrop : MaskableGraphic')
end=s.index('    public sealed class PrismStreamers : MaskableGraphic',start)
body=s[start:end]
build=s[s.index('private void BuildTierStage()'):s.index('private void AdoptTierRay(')]
assert build.index('AddComponent<TierBackdrop>()')<build.index('Tier orbit')
assert '_tierBackdrop.Configure(_tier)' in build
update=s[s.index('private void UpdateTierStage('):s.index('private void BuildRevealBurst()')]
assert '_tierBackdrop.Animate(age, fadeIn)' in update
prism=s[s.index('private void BuildPrismStage()'):s.index('private void AdoptRay(')]
assert 'TierBackdrop' not in prism
assert 'else if (_tier != 7) BuildTierStage();' in s
assert 't1_sweep_oct' not in s and '鎏金星门' not in s
stub=r'''
using System;
using System.Collections.Generic;
using System.Linq;
public struct Vector2 {
    public float x,y; public Vector2(float X,float Y){x=X;y=Y;} public static Vector2 zero=>new Vector2();
    public float magnitude=>MathF.Sqrt(x*x+y*y);public Vector2 normalized=>magnitude>0?this/magnitude:zero;
    public static Vector2 operator +(Vector2 a,Vector2 b)=>new Vector2(a.x+b.x,a.y+b.y);
    public static Vector2 operator -(Vector2 a,Vector2 b)=>new Vector2(a.x-b.x,a.y-b.y);
    public static Vector2 operator *(Vector2 a,float b)=>new Vector2(a.x*b,a.y*b);
    public static Vector2 operator /(Vector2 a,float b)=>new Vector2(a.x/b,a.y/b);
}
public struct Color {
 public float r,g,b,a; public Color(float R,float G,float B,float A){r=R;g=G;b=B;a=A;}
 public static Color white=>new Color(1,1,1,1);
 public static Color Lerp(Color a,Color b,float t)=>new Color(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t,a.a+(b.a-a.a)*t);
}
public struct Color32{
 public byte r,g,b,a;public Color32(byte R,byte G,byte B,byte A){r=R;g=G;b=B;a=A;}
 public static implicit operator Color(Color32 x)=>new Color(x.r/255f,x.g/255f,x.b/255f,x.a/255f);
}
public static class Mathf{
 public const float PI=MathF.PI,Deg2Rad=PI/180,Rad2Deg=180/PI;
 public static float Sin(float x)=>MathF.Sin(x);public static float Cos(float x)=>MathF.Cos(x);
 public static float Pow(float x,float p)=>MathF.Pow(x,p);public static float Max(float a,float b)=>MathF.Max(a,b);
 public static float Clamp01(float x)=>Math.Clamp(x,0,1);public static float Repeat(float x,float y)=>x-MathF.Floor(x/y)*y;
 public static int RoundToInt(float x)=>(int)MathF.Round(x);
}
public class Sprite{}
public static class ShowcaseSprites {public static Sprite TierTex(int i,string s)=>new Sprite();}
public class Transform {public void SetParent(Transform a,bool b){}}
public class RectTransform:Transform {
    public Vector2 anchorMin,anchorMax,pivot,anchoredPosition,sizeDelta; public Quaternion localRotation;
}
public struct Quaternion {public float z;public static Quaternion Euler(float x,float y,float z)=>new Quaternion{z=z};}
public class GameObject {
 public static int created;public Transform transform=new Transform();public GameObject(string n,params Type[] args){created++;}
 public T AddComponent<T>() where T:new()=>new T();
}
public class Image {public Sprite sprite;public bool preserveAspect,raycastTarget;public Color color;public RectTransform rectTransform=new RectTransform();}
public class MaskableGraphic {
 public bool raycastTarget;public Transform transform=new Transform();public int dirties;
 public void SetVerticesDirty(){dirties++;}
 protected virtual void OnPopulateMesh(VertexHelper v){}
 public void Render(VertexHelper v)=>OnPopulateMesh(v);
}
public class VertexHelper {
 public readonly List<(Vector2,Color)> vertices=new List<(Vector2,Color)>();public int triangles;
 public int currentVertCount=>vertices.Count;
 public void Clear(){vertices.Clear();triangles=0;}
 public void AddVert(Vector2 v,Color c,Vector2 uv){
  if(!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(c.a)||c.a<0||c.a>1||Math.Abs(v.x)>510||Math.Abs(v.y)>310)
     throw new Exception($"bad vertex {v.x},{v.y} alpha={c.a}");vertices.Add((v,c));
 }
 public void AddTriangle(int a,int b,int c){if(Math.Min(a,Math.Min(b,c))<0||Math.Max(a,Math.Max(b,c))>=currentVertCount)throw new Exception("triangle index");triangles++;}
 public long Signature(){long h=17;foreach(var x in vertices){h=unchecked(h*31+BitConverter.SingleToInt32Bits(x.Item1.x));h=unchecked(h*31+BitConverter.SingleToInt32Bits(x.Item1.y));}return h;}
}
'''
test=r'''
class Program {
 static void Check(bool b,string n){if(!b)throw new Exception(n);}
 static void Main(){
    int[] tiers={0,1,2,3,4,6};var signatures=new HashSet<long>();
    foreach(int t in tiers){
      var comp=new TierBackdrop();var mesh=new VertexHelper();int created=GameObject.created;
      comp.Configure(t);Check(!comp.raycastTarget,"raycast");
      Check(GameObject.created-created==(t==4?6:0),"flower allocations");
      comp.Animate(0,0);comp.Render(mesh);Check(mesh.currentVertCount==0,"fade at zero");
      int peak=0;long first=0,last=0;int count=0;
      for(int i=1;i<=240;i++){
         float age=i/12f;
         comp.Animate(age,1);comp.Render(mesh);
         Check(mesh.currentVertCount>0 && mesh.triangles>0,"empty grade "+t);
         Check(mesh.currentVertCount<=5000,"mesh cap "+t+":"+mesh.currentVertCount);
         peak=Math.Max(peak,mesh.currentVertCount);
         last=mesh.Signature();if(i==1)first=last;
         count++;
      }
      Check(first!=last,"motion "+t);Check(signatures.Add(first),"distinct motif");
      Check(GameObject.created-created==(t==4?6:0),"per-frame allocation");
      int d=comp.dirties;comp.Animate(20.005f,1);Check(comp.dirties==d,"30Hz throttle");
      Console.WriteLine($"tier {t}: {count} frames, peak {peak} vertices, moving, bounded");
    }
    foreach(int t in new[]{-1,5,7,8}){
      var comp=new TierBackdrop();var mesh=new VertexHelper();int c=GameObject.created;
      Check(!TierBackdrop.Supports(t),"unsupported grade");comp.Configure(t);comp.Animate(2,1);comp.Render(mesh);
      Check(mesh.currentVertCount==0&&GameObject.created==c,"changed prism/abyss");
    }
    Console.WriteLine("PASS six signature motifs, 1440 sampled states, original prism/abyss isolated, 30 Hz dirty cap");
 }
}
'''
cache=b/'.build-cache';cache.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=cache) as tmp:
 p=Path(tmp)
 (p/'Program.cs').write_text(stub+body+test,encoding='utf8')
 (p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','-v:q'],cwd=p,check=True)
