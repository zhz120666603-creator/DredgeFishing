from pathlib import Path
import subprocess,os
base=Path(__file__).resolve().parents[1]
out=base/'.build-cache'/'reel-check'
out.mkdir(exist_ok=True,parents=True)
src=(base/'DredgeFishing/ReelGame.cs').read_text('utf8')
mob=(base/'DredgeFishing-Mobile/ReelGame.cs').read_text('utf8')
assert 'if(Application.isMobilePlatform || fish==null' in mob
assert 'touch.phase==TouchPhase.Began' in mob
assert 'if(Input.touchCount!=1)' in mob
step=src[src.index('bool strike=started'):src.index('hook.anchoredPosition')]
assert step in mob
green=src[src.index('const int TrophyOdds'):src.index('internal static void Begin')]
(out/'test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost></PropertyGroup></Project>')
(out/'Program.cs').write_text("""using System;
class Mathf {
 public static float Min(float a,float b)=>Math.Min(a,b);
 public static float Abs(float a)=>Math.Abs(a);
 public static float Clamp01(float a)=>Math.Clamp(a,0,1);
 public static float Repeat(float a,float b)=>a%b;
 public static float DeltaAngle(float a,float b)=>(a-b+540)%360-180;
}
class Test {
 float depth,angle,lockout,feedback;bool started,hit,done;
 Action<bool,bool> complete; void Finish(bool ok){done=ok;complete?.Invoke(ok,trophy);}
 void DrawRing(){} void Cue(int id){}
 """+green+"""
 void Step(float dt,bool pressed) {
 feedback-=dt;lockout-=dt;
 """+step.replace('if(strike) Cue(Green(angle)?2:3);','').replace('status.text=Loc.T(hit?"gf.reelHit":"gf.reelMiss");','').replace('needle.localRotation=Quaternion.Euler(0,0,-angle);','')+"""
 }
 float Trial(int fps,int mode){
 for(int i=0;i<fps*25;i++){
 Step(1f/fps,mode==1?Green(angle):mode==2 && i<fps*4 && !Green(angle));
 if(done)return (i+1f)/fps;
 }
 return -1;
 }
 static int Main(){
 if(!TrophyOdds.Equals(20))return 7;
 int checks=0,callbacks=0;
 var attack=new Test{angle=0,depth=.8f,started=true,onFirstMiss=()=>{checks++;return true;},complete=(a,b)=>callbacks++};
 attack.Step(.01f,true);if(checks!=1 || callbacks!=0 || attack.complete!=null)return 8;
 var safe=new Test{angle=0,depth=.8f,started=true,onFirstMiss=()=>{checks++;return false;}};
 safe.Step(.01f,true);safe.angle=0;safe.Step(1.1f,true);if(checks!=2)return 9;
 foreach(int c in centers){
 foreach(float d in new[]{-8f,-4.01f,4.01f,8f}){
 var edge=new Test{gold=c,angle=c+d,started=true,depth=.7f,onFirstMiss=()=>throw new Exception()};
 edge.Step(.01f,true);if(edge.trophy || !edge.hit || edge.done)return 10;
 }
 foreach(int delta in new[]{-4,0,4}){
 var t=new Test{gold=c,angle=c+delta,depth=.9f,started=true};
 t.Step(.01f,true);if(!t.trophy || !t.done)return 2;
 }
 var miss=new Test{gold=c,angle=c+10,depth=.7f,started=true};
 miss.Step(.01f,true);if(miss.gold!=-1 || miss.done || miss.trophy)return 3;
 miss.angle=c;miss.Step(1.1f,true);if(miss.trophy)return 4;
 var pass=new Test{gold=c,angle=c,depth=.9f,started=true};
 pass.Step(.01f,false);if(pass.trophy || pass.gold!=c)return 5;
 pass.angle=c==84?164:84;pass.Step(.01f,true);if(pass.gold!=c || pass.trophy)return 6;
 }
 Console.WriteLine("PASS: four trophy arcs / boundaries / miss / pass / green");

 foreach(int fps in new[]{30,60,144}){
 float idle=new Test().Trial(fps,0),good=new Test().Trial(fps,1),bad=new Test().Trial(fps,2);
 Console.WriteLine($"{fps} fps idle={idle} hit={good} miss={bad}");
 if(!(good>0 && good<idle && idle>12 && idle<13 && idle<bad))return 1;
 }
 return 0;
 }
}""")
subprocess.run(['dotnet','run','--project',str(out/'test.csproj')],env=dict(os.environ,DOTNET_CLI_HOME=str(out.parent),NuGetAudit='false'),check=True)

