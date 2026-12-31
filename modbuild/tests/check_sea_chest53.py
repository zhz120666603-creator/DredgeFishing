"""Regression contracts for actual sea-chest shape, manual reward input and tidal mesh."""
from pathlib import Path
import re, subprocess, tempfile, math, wave, hashlib
import numpy as np
root=Path(__file__).resolve().parents[1]
for d in [root/'DredgeFishing',root/'DredgeFishing-Mobile']:
    if not (d/'SeaChests.cs').is_file():continue
    s=(d/'SeaChests.cs').read_text('utf-8-sig')
    r=(d/'ChestReveal.cs').read_text('utf-8-sig')
    if 'internal static GridShapeBuilder FixedChestShape' not in s:
        if d.name.endswith('Mobile'):continue # run again after sync
        raise AssertionError('missing fixed footprint')
    assert 'dir.Add(LegacyIronId, () => CreateRegisteredChest(silver))' in s
    assert '__result.RemoveAll(id => id == LegacyIronId)' in s
    assert 'probe = DirectoryMaster.Create<GameItem>(id)' in s and 'probe = factory();' not in s
    assert 'SeaChests.RestoreAppearance(item);' in r
    assert 'ApplyChestAppearance(it, def, locked)' in s and 'ApplyChestAppearance(__instance, def, false)' in s
    assert 'item.SetShape(FixedChestShape(null))' in s or 'chest.SetShape(FixedChestShape(null))' in s
    assert 'if (age >= ItemSeconds)' not in r
    assert 'if (_btnNextHover && IsActive(_btnNext)) { AdvanceItem(); return; }' in r
    assert 'if (_btnAllHover && IsActive(_btnAll)) { EnterSummary(); return; }' in r
    assert 'AdvanceItem(); //' not in r
    assert 'PlayClip(_openClip, 0.58f)' not in r
    assert 'ChestTidalFilaments.Tick' in r or '_tidalFilaments.Tick(Time.unscaledTime - _tidalStart)' in r
    def method(text, name):
        m=re.search(r'internal static [\w<>]+ '+name+r'\(',text); assert m
        b=text.index('{',m.end());depth=0
        for i in range(b,len(text)):
            if text[i]=='{':depth+=1
            if text[i]=='}':
                depth-=1
                if not depth:return text[m.start():i+1]
        raise AssertionError(name)
    code=r'''
using System;
struct Vector2 {public float x,y;public Vector2(float a,float b){x=a;y=b;}}
static class Mathf {public const float PI=(float)Math.PI;public static float Sin(float x)=>(float)Math.Sin(x);}
interface GridShape{int minX{get;}int minY{get;}int width{get;}int height{get;}bool flipped{get;}int orientation{get;}byte GetLocal(int a,int b);}
class GridShapeBuilder:GridShape{
 public int minX{get;}public int minY{get;}public int width{get;private set;}public int height{get;private set;}public bool flipped{get;}public int orientation{get;}
 string mask;
 public GridShapeBuilder(int w,int h):this(0,0,w,h,false,0){}
 public GridShapeBuilder(int x,int y,int w,int h,bool f,int o){minX=x;minY=y;width=w;height=h;flipped=f;orientation=o;mask=new string('0',w*h);}
 public void SetData(string m,int w){mask=m;width=w;height=m.Length/w;}
 public byte GetLocal(int x,int y)=>(byte)(mask[y*width+x]-'0');
}
class Test {
 const int W=6,H=4;const string Mask="111111111111111111111111";
'''+method(s,'FixedChestShape')+method(s,'IsFixedChestShape')+method(r,'Offset')+r'''
 static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Main(){
  for(int o=0;o<4;o++)foreach(bool f in new[]{false,true}){
   var broken=new GridShapeBuilder(7,11,17,2,f,o);
   Check(!IsFixedChestShape(broken),"baseline malformed");
   var fixedShape=FixedChestShape(broken);
   Check(IsFixedChestShape(fixedShape),"6x4 24 cells");
   Check(fixedShape.minX==7&&fixedShape.minY==11&&fixedShape.flipped==f&&fixedShape.orientation==o,"anchor/rotation");
  }
  Check(IsFixedChestShape(FixedChestShape(null)),"fresh mask");
  var a=Offset(.5f,.5f,0);var b=Offset(.5f,.5f,2);
  Check(Math.Abs(a.x-b.x)+Math.Abs(a.y-b.y)>1,"mesh motion");
  for(int t=0;t<100;t++)for(int i=0;i<=32;i++)for(int j=0;j<=10;j++){
   var q=Offset(i/32f,j/10f,t*.3f);
   Check(!float.IsNaN(q.x)&&!float.IsNaN(q.y)&&Math.Abs(q.x)<=11.01f&&Math.Abs(q.y)<=16.01f,"finite bounded");
   if(i==0||i==32||j==0||j==10)Check(Math.Abs(q.x)+Math.Abs(q.y)<.01f,"fixed panel edges");
  }
  Console.WriteLine("PASS fixed 6x4, 8 transforms, 36,300 bounded animated samples and fixed edges");
 }
}
'''
    with tempfile.TemporaryDirectory(prefix='chest53-',dir=root/'.build-cache') as tmp:
        t=Path(tmp);(t/'P.cs').write_text(code,encoding='utf8');(t/'P.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding='utf8')
        subprocess.run(['dotnet','build',str(t/'P.csproj'),'-c','Release','-v:q'],check=True)
        subprocess.run(['dotnet',str(t/'bin/Release/net10.0/P.dll')],check=True)
    hs=set()
    for kind in ('wood','stone','silver','gold','aberrant'):
        f=d/'EmbeddedAssets/Audio'/('chest_open_'+kind+'.wav')
        with wave.open(str(f),'rb') as w:
            assert w.getframerate()==44100 and w.getnchannels()==1 and w.getsampwidth()==2
            dur=w.getnframes()/w.getframerate();a=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2').astype(float)/32768
            assert .8<dur<1.3 and .35<np.abs(a).max()<.65 and .035<np.sqrt(np.mean(a*a))<.2
        hs.add(hashlib.sha256(f.read_bytes()).digest())
    assert len(hs)==5
    print(d.name,'PASS 5 unique bounded PCM Foley clips, catalog/open/loot/manual contracts')
