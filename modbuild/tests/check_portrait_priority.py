from pathlib import Path
import tempfile,subprocess,os
b=Path(__file__).resolve().parents[1]
p=b/'DredgeFishing/NextWatch'
src=(p/'Faces.cs').read_text('utf8')
w=(p/'Watch.cs').read_text('utf8')
assert 'Define("preferNextWatch",false' in w
def part(s,a,e):return s[s.index(a):s.index(e,s.index(a))]
code="""using System;
class Sprite{}
class GameObject{
 public Transform transform=new Transform();
 public GameObject(string name){}
 public T AddComponent<T>() where T:new()=>new T();
}
class Transform{public void SetParent(Transform t,bool b){}}
class PortraitLease{public bool enabled=true;public GameObject gameObject=new GameObject("");}
class UnityEngine{public class Object{public static void Destroy(object o){}}}
class SpriteRenderer:PortraitLease{public Sprite sprite; public Transform transform=new Transform();}
class Setting{public bool Value;}
class Watch{
 public static Setting portraits=new Setting(),priority=new Setting();
"""+part(w,'internal static bool Prefer','static readonly Dictionary')+"""
}
class Test{
"""+part(src,'static SpriteRenderer host','public static string Pick')+part(src,'public static void Restore','public static void Clear')+"""
 static void Main(){
 foreach(bool master in new[]{true,false})foreach(bool pref in new[]{true,false}){
  Watch.portraits.Value=master;Watch.priority.Value=pref;
  if(Watch.Prefer!=(master&&pref))throw new Exception();
  if(!master)continue;
  var npc=new SpriteRenderer();host=npc;original=new Sprite();replacement=new Sprite();
  Present();
  var foreign=new Sprite();npc.sprite=foreign;
  if(lease!=null)Keep(lease);
  if(npc.sprite!=(pref?replacement:foreign))throw new Exception("priority");
  Restore();if(npc.sprite!=foreign||lease!=null)throw new Exception("restore");
 }
 Console.WriteLine("PASS master/priority combinations, simulated late portrait override and restore");
 }
}"""
cache=b/'.build-cache'
with tempfile.TemporaryDirectory(dir=cache) as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(d/'Test.csproj')],check=True,env=dict(os.environ,DOTNET_CLI_HOME=str(cache),NuGetAudit='false'))
