using System;
using static DredgeFishing.FishingRiskRules;
class Program
{
    static void Check(bool ok, string test) { if (!ok) throw new Exception(test); }
    static void Main()
    {
        try
        {
            Check(CastCost(0,false)==20 && CastCost(4,false)==20, "First five");
            Check(CastCost(5,false)==40 && CastCost(9,false)==40, "Six to ten");
            Check(CastCost(10,false)==60 && CastCost(14,false)==60 && CastCost(100,false)==60, "Eleven onward");
            Check(CastCost(0,true)==10 && CastCost(5,true)==30 && CastCost(10,true)==50, "Helmet");
            Check(DangerTier("dredge_anchovy",1,false)==0, "Small calm");
            Check(DangerTier("dredge_crab",1,false)==1, "Crab not calm");
            Check(DangerTier("dredge_hammerhead_shark",9,false)==2, "Predator");
            Check(DangerTier("dredge_sea_scorpion",2,false)==2, "Dangerous small animal");
            Check(DangerTier("dredge_anchovy_ab_1",1,true)==3, "Aberrant fish");
            float a,b;
            Chances(0,1,out a,out b); Check(a==2f && b==0f,"Calm base");
            Chances(1,5,out a,out b); Check(a==4f && b==1f,"Ordinary base");
            Chances(2,5,out a,out b); Check(a==7f && b==2f,"Predator base");
            Chances(3,5,out a,out b); Check(a==10f && b==3f,"Aberrant base");
            Chances(2,6,out a,out b); Check(a==8f && b==2.25f,"Escalation");
            Chances(3,50,out a,out b); Check(a==20f && b==5f,"Caps");
            Chances(0,50,out a,out b); Check(a==20f && b==0f,"No major on calm type");
            Check(Roll(1,1,0f)==Injury.Major,"Major range");
            Check(Roll(1,1,0.02f)==Injury.Minor,"Minor range");
            Check(Roll(1,1,0.06f)==Injury.None,"No injury range");
            Check(Roll(0,1,0f)==Injury.Minor,"Calm can't major");
            Check(SanityFreeCasts==15,"Sanity threshold");
            for(int tier=0;tier<4;tier++){
                int minor=0,major=0;
                for(int i=0;i<10000;i++){
                    var hit=Roll(tier,1,(i+.5f)/10000f,true);
                    if(hit==Injury.Minor) minor++;
                    if(hit==Injury.Major) major++;
                }
                Check(minor==new[]{600,1000,1500,2000}[tier] && major==new[]{0,100,200,300}[tier],"First miss");
                Check(Roll(tier,100,.251f,true)==Injury.None,"Miss cap");
            }
            Console.WriteLine("PASS: cast tiers + 4 danger tiers + mutually exclusive attacks + escalation + caps");
        }
        catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
    }
}
