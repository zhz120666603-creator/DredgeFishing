
from pathlib import Path
import tempfile,subprocess
root=Path(__file__).resolve().parents[1]
def method(s,marker):
    start=s.index(marker); b=s.index("{",start); depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        if s[i]=="}":
            depth-=1
            if not depth:return s[start:i+1]
    raise AssertionError(marker)
stub=r'''
using System;
using System.Numerics;
struct Rect {
 public float width,height,xMin; public Vector2 center;
 public Rect(float w,float h){width=w;height=h;xMin=-w/2;center=Vector2.Zero;}
}
class RectTransform {
 public Rect rect;
 public Vector3 localScale=Vector3.One, position;
 public Vector2 pivot,sizeDelta;
 public Vector3 TransformPoint(Vector3 p)=>position+p*localScale;
}
class Program {
'''
test=r'''
 static void C(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Main(){
  var a=new RectTransform();var t=new RectTransform();
  foreach(float w in new[]{90f,124f,216f,300f})
  foreach(float scale in new[]{.5f,1f,1.5f,2f})
  foreach(float x in new[]{300f,631f,1500f}){
   a.rect=new Rect(w,42);a.localScale=new Vector3(scale,scale,1);a.position=new Vector3(x,100,0);
   var original=a.position;
   PositionTab(a,t);
   var left=a.TransformPoint(new Vector3(-w/2,0,0)).X;
   float gap=left-t.position.X;
   C(Math.Abs(gap-w*.045f*scale)<.001f && t.position.X<left,"strictly to left");
   C(t.pivot.X==1&&t.pivot.Y==.5f,"right-edge anchor");
   C(Math.Abs(t.sizeDelta.X-w*.72f)<.001f&&t.sizeDelta.Y==42,"blue slot width");
   C(a.position==original&&t.localScale==a.localScale&&t.position.Y==a.position.Y,"only own tab");
   // Anything appended to the native row on the right has no geometric overlap.
   float thirdPartyStart=a.TransformPoint(new Vector3(w*.5f+w*2,0,0)).X;
   C(thirdPartyStart>t.position.X,"right-side mod unaffected");
   a.position.X+=50;PositionTab(a,t);C(Math.Abs(t.position.X-(left-gap+50))<.001f,"reanchor after layout");
  }
  Console.WriteLine("PASS 48 scaling/left slot/third-party isolation/reanchor scenarios");
 }
}
'''
for pc in [root/'DredgeFishing',root/'DredgeFishing-Mobile']:
    s=(pc/'StatusSanityBar.cs').read_text("utf-8-sig")
    assert "var calendar = (RectTransform)mgr.calendarButton.transform;" in s
    assert "BindTab(calendar, (RectTransform)existing);" in s
    assert "BindTab(calendar, tab.rectTransform);" in s
    assert "private void LateUpdate() => StatusSanityBar.PositionTab(calendar, tab);" in s
    assert "tab.gameObject.AddComponent<LayoutElement>().ignoreLayout = true" in s
    assert "ForceRebuildLayoutImmediate" not in s
    with tempfile.TemporaryDirectory(prefix='left-tab-',dir=root/'.build-cache') as tmp:
        t=Path(tmp)
        (t/'P.cs').write_text(stub+method(s,"internal static void PositionTab").replace("calendar.rect.center.y","calendar.rect.center.Y")+test,encoding='utf8')
        (t/'P.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding='utf8')
        subprocess.run(['dotnet','build',str(t/'P.csproj'),'-c','Release','-v:q'],check=True)
        subprocess.run(['dotnet',str(t/'bin/Release/net10.0/P.dll')],check=True)
    print(pc.name,"PASS existing/reopened tab anchors")

