using System;
namespace DredgeFishing
{
    public static partial class FishAchievements
    {
        // Append only: saves store the count of consecutive claimed milestones.
        static readonly int[] Gates={100,250,500,750,1000,1500,2000,2500,3000,4000,5000,6000,7000,8000,9000,9500};
        static int claimed, longest;
        static bool granting;
        internal static int NextGate => claimed<Gates.Length ? Gates[claimed] : 0;
        internal static int BestNights => longest;
        static void RecordNights(int nights)
        {
            if (nights<=longest) return;
            longest=nights;
            Evaluate(false);
        }
        internal static string ClaimChest()
        {
            if (granting || SaveManager.IsDecoding || !TideRoomState.IsReadyForSave || !PlayerStore.HasInstance)
                return Loc.T("ach.reward.wait");
            EnsureLoaded();
            int gate=NextGate;
            if (gate==0 || TotalPoints<gate) return "";
            granting=true;
            GameItem chest=null;
            try
            {
                var def=SeaChests.PickKind(0);
                chest=SeaChests.CreateFilledChest(def);
                if (chest==null) return Loc.T("ach.reward.wait");
                DredgeMaterials.TryAddToPlayerBag(chest);
                if (chest.parentInventory==null) return Loc.T("ach.reward.space");
                claimed++;
                SaveIfReady();
                return Loc.T("ach.reward.got",Loc.T("chest."+def.Kind+".name"));
            }
            finally
            {
                granting=false;
                if (chest!=null && chest.parentInventory==null) chest.Destroy();
            }
        }
    }
}
