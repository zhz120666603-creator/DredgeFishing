from pathlib import Path
import re,subprocess,tempfile
root=Path(__file__).resolve().parents[1]
def block(s,marker):
 i=s.index(marker);b=s.index('{',i);n=0
 for j in range(b,len(s)):
  n+=(s[j]=='{')-(s[j]=='}')
  if not n:return s[i:j+1]
 raise AssertionError(marker)
stub=r'''
using System;
using System.Collections.Generic;
class Mathf {public const float PI=(float)Math.PI,Deg2Rad=(float)(Math.PI/180);public static float Sign(float x)=>Math.Sign(x);public static float Sin(float x)=>MathF.Sin(x);}
class ShowcaseSprites{ public const int AbyssArmBands=16;}
class AbyssArm {public bool Far,Flip;public int Kind,Arch;public float X,Y,K,Rot,Sway,Freq,Ph,Alpha,Delay;}
class Program {
 static void Check(bool b,string why){if(!b)throw new Exception(why);}
 static List<AbyssArm> arms=new();
 static void AddAbyssArm(bool far,int kind,float x,float y,float k,float rot,bool flip,float sway,float freq,float ph,float alpha,float tr,float tg,float tb,float delay,int arch){
 arms.Add(new AbyssArm{Far=far,Kind=kind,X=x,Y=-84+(y+84)*.5f-1,K=k,Rot=rot,Flip=flip,Sway=sway,Freq=freq,Ph=ph,Alpha=alpha,Delay=delay,Arch=arch});
 }
'''
body=r'''
 static (float x,float y)[] Points(AbyssArm a,float t){
 var p=new (float x,float y)[17];p[0]=(a.X,a.Y);
 float len=new[]{1296,1152,1344,960}[a.Kind]/16f*a.K;
 for(int i=0;i<16;i++){float th=AbyssBandAngle(a,t,i);p[i+1]=(p[i].x-MathF.Sin(th)*len,p[i].y+MathF.Cos(th)*len);Check(float.IsFinite(p[i+1].x)&&float.IsFinite(p[i+1].y),"finite");}
 return p;}
 static float Cross((float x,float y)a,(float x,float y)b,(float x,float y)c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
 static bool Intersects((float x,float y)[] a,(float x,float y)[] b){
  for(int i=0;i<16;i++) for(int j=0;j<16;j++)
   if(Cross(a[i],a[i+1],b[j])*Cross(a[i],a[i+1],b[j+1])<0 && Cross(b[j],b[j+1],a[i])*Cross(b[j],b[j+1],a[i+1])<0)return true;
  return false;
 }
 static void Test(){
 Check(arms.Count==8,"eight arms");
 int left=0,right=0,far=0;foreach(var a in arms){if(a.X<0)left++;else right++;if(a.Far)far++;Check(Math.Abs(a.X)<=140,"root spread");}
 Check(left==4&&right==4&&far==4,"balanced composition");
 int crossL=0,crossR=0;
 for(int k=0;k<250;k++){
  var p=new (float x,float y)[8][];for(int i=0;i<8;i++)p[i]=Points(arms[i],k*.02f);
  bool l=false,r=false;
  foreach(int f in new[]{0,1})foreach(int n in new[]{4,5})l|=Intersects(p[f],p[n]);
  foreach(int f in new[]{2,3})foreach(int n in new[]{6,7})r|=Intersects(p[f],p[n]);
  if(l)crossL++;if(r)crossR++;
 }
 Check(crossL>50 && crossR>50,"visible cross layering");
 Console.WriteLine($"PASS 8 arms, root span 269px, 4000 finite joint steps, cross frames L {crossL}/250 R {crossR}/250");
 }
'''
for variant in ['DredgeFishing','DredgeFishing-Mobile']:
 s=(root/variant/'FishShowcase.cs').read_text(encoding='utf-8-sig')
 build=block(s,'private void BuildAbyss()')
 calls=re.findall(r'AddAbyssArm\([^\n]+\);',build)
 assert len(calls)==8
 assert 'int ai = AbyssFarArmCount + j % AbyssNearArmCount;' in s
 assert 'AbyssFarArmCount = 4, AbyssNearArmCount = 4' in s
 code=stub+block(s,'private static float AbyssBandAngle(')+body+'static void Main(){\n'+'\n'.join(calls)+'\nTest();}}'
 with tempfile.TemporaryDirectory() as d:
  p=Path(d);(p/'t.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
  (p/'Program.cs').write_text(code,encoding='utf-8');subprocess.run(['dotnet','run','--project',str(p/'t.csproj'),'-v','q'],check=True)
 print(variant,'PASS')
