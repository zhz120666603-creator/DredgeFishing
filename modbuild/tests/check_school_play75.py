# Run the actual portable runtime formation and steering classes.
from pathlib import Path
import tempfile,subprocess,os
root=Path(__file__).resolve().parents[1]
code=r'''
using System;
using DredgeFishing.Tank.Core;
class Test {
 static void Main(){
 int runs=0;
 foreach(int count in new[]{3,4,5}) foreach(double size in new[]{128.0,160,192,320})
 foreach(double r in new[]{8.0,14.0,20.0}) foreach(int seed in new[]{1,2,9,18}){
  if(size*(1-.072)/2-r-3 < (r*2+3)/(2*Math.Sin(Math.PI/count)))continue;
  var t=new SchoolTerritory();t.Configure("fish",0,0,size,size,seed);
  var fish=new Swimmer[count]; for(int i=0;i<count;i++){
   double a=2*Math.PI*i/count;
   fish[i]=new Swimmer(i,size/2+Math.Cos(a)*size*.18,size/2+Math.Sin(a)*size*.18);
  }
  double speed=8*Math.Max(1,size/160), dt=1.0/60;
  int orbitFrames=0; double travel=0,last=0; bool first=true; double minGap=9999,maxError=0;
  for(int frame=0;frame<7200;frame++){
   t.Tick(dt,2);
   bool ready=true;
   for(int i=0;i<count;i++){t.PlayTarget(i,out double x,out double y,out _,out _);ready&=Math.Abs(fish[i].X-x)<2&&Math.Abs(fish[i].Y-y)<2;}
   bool was=t.Playing;
   t.PreparePlay(dt,count,r,speed,size,size,ready);
   if(was&&!t.Playing&&orbitFrames>0)break;
   if(!t.Playing)continue;
   if(!was){
     // Runtime allocates slots in angular order, with best circular offset.
     Array.Sort(fish,(a,b)=>t.PlayAngleOf(a.X,a.Y).CompareTo(t.PlayAngleOf(b.X,b.Y)));
     double cost=double.MaxValue;int offset=0;
     for(int k=0;k<count;k++){double c=0;for(int i=0;i<count;i++){t.PlayTarget((i+k)%count,out double tx,out double ty,out _,out _);c+=Math.Pow(fish[i].X-tx,2)+Math.Pow(fish[i].Y-ty,2);}if(c<cost){cost=c;offset=k;}}
     var reordered=new Swimmer[count];for(int i=0;i<count;i++)reordered[(i+offset)%count]=fish[i];fish=reordered;
   }
   for(int i=0;i<count;i++){
     t.PlayTarget(i,out double tx,out double ty,out double vx,out double vy);
     double oldX=fish[i].X,oldY=fish[i].Y;
     fish[i].StepPlay(dt,tx,ty,vx,vy,speed*1.7);
     if(Math.Sqrt(Math.Pow(fish[i].X-oldX,2)+Math.Pow(fish[i].Y-oldY,2))>speed*1.7*dt+.01)throw new Exception("teleport");
     if(t.Orbiting){
      if(fish[i].X<r || fish[i].X>size-r || fish[i].Y<r || fish[i].Y>size-r)throw new Exception("bounds");
      maxError=Math.Max(maxError,Math.Sqrt(Math.Pow(fish[i].X-tx,2)+Math.Pow(fish[i].Y-ty,2)));
     }
   }
   if(t.Orbiting){
     orbitFrames++;
     t.PlayTarget(0,out double tx,out double ty,out double vx,out double vy);
     double a=Math.Atan2(vy,vx);if(!first){double delta=a-last;travel+=Math.Atan2(Math.Sin(delta),Math.Cos(delta));}first=false;last=a;
     for(int i=0;i<count;i++)for(int j=i+1;j<count;j++)minGap=Math.Min(minGap,Math.Sqrt(Math.Pow(fish[i].X-fish[j].X,2)+Math.Pow(fish[i].Y-fish[j].Y,2)));
   }
  }
  if(orbitFrames<100 || Math.Abs(travel)<6.1 || minGap<r*2-1 || maxError>5)throw new Exception($"formation count={count} size={size} r={r} seed={seed} frames={orbitFrames} travel={travel} gap={minGap} error={maxError}");
  t.CancelPlay();if(t.Playing)throw new Exception("cancel");
  runs++;
 }
 foreach(int n in new[]{1,2,6}){var t=new SchoolTerritory();t.Configure("fish",0,0,160,160,1);for(int i=0;i<1000;i++)t.PreparePlay(.05,n,10,8,160,160,true);if(t.Playing)throw new Exception("count");}
 var small=new SchoolTerritory();small.Configure("fish",0,0,30,30,1);for(int i=0;i<1000;i++)small.PreparePlay(.05,5,20,8,30,30,true);if(small.Playing)throw new Exception("crowded");
 Console.WriteLine($"PASS {runs} formations 3/4/5 fish full circle, bounded step, spacing, direction, cancellation, crowded/invalid count");
 }
}
'''
os.environ['DOTNET_CLI_HOME']=str(root/'.build-cache')
for folder in ['DredgeFishing','DredgeFishing-Mobile']:
 pc=root/folder
 actor=(pc/'Tank/FishActor.cs').read_text('utf-8-sig');view=(pc/'Tank/TankView.cs').read_text('utf-8-sig')
 assert 'Mathf.Atan2((float)motion.VY' in actor and 'motion.StepPlay(dt' in actor
 assert 'school.Phase * 2.6' not in actor and '!graphic.RigidBody' in actor
 assert 'BiteCooldown = Mathf.Max(0f, BiteCooldown - dt)' in actor and 'private float biteCooldown' not in actor
 assert 'a.SchoolSlot * (2f * Mathf.PI' in view and 'm.SchoolCount >= 2' in view
 assert 'PrepareSchoolPlay(dt, width, height, scale)' in view and 'actor.PlayBlocked' in view
 assert view.index('if (a.Territory?.Playing == true)')>view.index('if (a.EatPause <= 0f && foods.Count')
 with tempfile.TemporaryDirectory(dir=root/'.build-cache') as d:
  d=Path(d);(d/'Test.cs').write_text(code,encoding='utf8')
  for name in ['Swimmer.cs','SchoolTerritory.cs']:(d/name).write_bytes((pc/'Tank/Core'/name).read_bytes())
  (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
  subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
