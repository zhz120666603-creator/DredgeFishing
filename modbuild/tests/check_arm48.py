"""Render the production root filter with a minimal Unity Color adapter."""
from pathlib import Path
import tempfile,subprocess,sys
import numpy as np
from PIL import Image,ImageDraw
b=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(b))
import preview_tide47 as v
out=b.parent/'设计/触手34748'
out.mkdir(exist_ok=True)
method=v.src.split('private static void SoftenArmBase',1)[1].split('public static Sprite AbyssArmBand')[0]
code="""using System;
using System.IO;
using System.Runtime.InteropServices;
using Mathf=System.MathF;
record struct Color(float r,float g,float b,float a){
 public static Color clear=>default;
 public static Color operator +(Color x,Color y)=>new(x.r+y.r,x.g+y.g,x.b+y.b,x.a+y.a);
 public static Color operator -(Color x,Color y)=>new(x.r-y.r,x.g-y.g,x.b-y.b,x.a-y.a);
 public static Color Lerp(Color x,Color y,float f)=>new(x.r+(y.r-x.r)*f,x.g+(y.g-x.g)*f,x.b+(y.b-x.b)*f,x.a+(y.a-x.a)*f);
}
class Program{
 static float Smooth(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
 private static void SoftenArmBase"""+method+"""
 static void Main(){
 foreach(int h in new[]{81,72,84,60}){
 var src=MemoryMarshal.Cast<byte,Color>(File.ReadAllBytes(h+".raw").AsSpan()).ToArray();
 int seam=h-(int)Math.Round(h*.26f);
 var first=src[..(512*h)];var second=src[(512*seam)..(1024*h)];
 SoftenArmBase(first,src[..((h+h/5)*512)],512,h,0);
 SoftenArmBase(second,(Color[])src.Clone(),512,h,seam);
 for(int i=512*seam;i<first.Length;i++)if(first[i]!=second[i-512*seam])throw new Exception("joint");
 second.CopyTo(src,512*seam);first.CopyTo(src,0);
 File.WriteAllBytes(h+".out",MemoryMarshal.AsBytes(src.AsSpan()).ToArray());
 }
 }}
"""
orig=v.tex
roots={}
with tempfile.TemporaryDirectory(dir=b/'.build-cache') as tmp:
 d=Path(tmp)
 (d/'Program.cs').write_text(code)
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
 for name,h in zip('abcd',[81,72,84,60]):
    z=orig('a_arm_'+name,512,h*16,None)
    (np.asarray(z)[::-1][:2*h+h//5].astype('f')/255).tofile(d/f'{h}.raw')
 subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
 for name,h in zip('abcd',[81,72,84,60]):
    key='a_arm_'+name
    z=orig(key,512,h*16,None).copy()
    a=np.fromfile(d/f'{h}.out','f').reshape(-1,512,4)
    assert a[0,:,3].max()<.001 and a[h//3,256,3]>a[h//3,190,3] and np.isfinite(a).all()
    z.paste(Image.fromarray((np.clip(a[::-1],0,1)*255+.5).astype('uint8')),(0,z.height-len(a)))
    roots[key]=z
print("PASS 4 source textures, clear bottom, curved opacity, exact overlap")
def draw(t):
 return v.frame(7,t).crop((212,322,868,510))
before=draw(1.22)
v.tex=lambda key,*args:roots[key] if key in roots else orig(key,*args)
v.segment.cache_clear()
im=Image.new('RGB',(656,440),'#080912')
for idx,img in enumerate([before,draw(1.22)]):
 ImageDraw.Draw(im).text((15,idx*220+3),['调整前   v3.47.47','调整后   v3.47.48'][idx],font=v.font(18),fill='#dfcef7')
 im.paste(img,(0,idx*220+32))
im.save(out/'根部对比.png')
frames=[v.frame(7,.8+i/20).crop((80,65,1000,558)).resize((736,394),1) for i in range(92)]
frames[0].save(out/'柔摆.gif',save_all=True,append_images=frames[1:],duration=50,loop=0,optimize=False)
