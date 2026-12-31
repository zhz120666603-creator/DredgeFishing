using System;

namespace DredgeFishing
{
    public static partial class FishAchievements
    {
        // Real-time periods, independent of save dates. 2027-01-01 00:00 UTC+8.
        const long Epoch=1798732800L, Period=15L*86400;
        static long serverEpoch;
        static readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
        static long UtcSeconds => (DateTime.UtcNow.Ticks-621355968000000000L)/TimeSpan.TicksPerSecond;
        internal static void SyncClock(long server) { if (server>0) { serverEpoch=server; elapsed.Restart(); } }
        internal static int PeriodAt(long seconds) => 10000+(int)Math.Floor((seconds-Epoch)/(double)Period);
        internal static int CurrentSeason => PeriodAt(serverEpoch>0 ? serverEpoch+elapsed.ElapsedMilliseconds/1000 : UtcSeconds);
        internal static string NextReset => new DateTime(2027,1,1).AddDays((CurrentSeason-9999)*15).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        static int season;
        static readonly int[] scores=new int[7];
        static Trophy legend, oldest;
        internal const string CatchDate="DREDGE_CAPTURE_DAY", StandardValue="DREDGE_STANDARD_SCORE";
        static void ClearSeason()
        {
            season=0; Array.Clear(scores,0,7); legend=oldest=default;
        }
        static void CheckSeason()
        {
            int now=CurrentSeason;
            if (season!=now) { ClearSeason(); season=now; }
        }
        static void SeasonAdd(int tab,int amount)
        {
            CheckSeason();
            if (amount>0) scores[tab]=(int)Math.Min(int.MaxValue,(long)scores[tab]+amount);
        }
        internal static int SeasonScore(int tab)
        {
            EnsureLoaded(); CheckSeason(); return scores[tab];
        }
        internal static Trophy SeasonFish(int tab)
        {
            EnsureLoaded(); CheckSeason(); return tab==3?legend:oldest;
        }
        internal static void SeasonCatch(GameItem item)
        {
            if (!DredgeFishingMod.IsTrophy(item)) return;
            EnsureLoaded(); SeasonAdd(6,1);
            int value=DredgeFishingMod.GetIntTag(item,StandardValue,0);
            if (value>scores[3])
            {
                Trophy fish=Trophy.Capture(item);
                if (fish.IsTrophy && !string.IsNullOrEmpty(fish.Id))
                { legend=fish; scores[3]=value; }
            }
            SaveIfReady();
        }
        internal static void SeasonNight(GameItem item)
        {
            if (SaveManager.IsDecoding || !TideRoomState.IsReadyForSave || !item.IsTag("DREDGE_CATCH_TAG") ||
                StoreStation.Instance==null || AquacultureHelper.IsDead(item)) return;
            int day=StoreStation.Instance.dayCounter;
            int start=DredgeFishingMod.GetIntTag(item,CatchDate,-1);
            // Legacy fish can already be adults at capture. Biological age is not time owned.
            if (start<0 || start>day) { start=day; DredgeFishingMod.SetIntTag(item,CatchDate,start); }
            EnsureLoaded(); CheckSeason();
            int nights=day-start+1;
            if (nights<=scores[4]) return;
            Trophy fish=Trophy.Capture(item);
            if (string.IsNullOrEmpty(fish.Id) || fish.Id.StartsWith("@",StringComparison.Ordinal)) return;
            oldest=fish; scores[4]=nights; RecordNights(nights); SaveIfReady();
        }
        static void WriteSeason(System.Text.StringBuilder sb)
        {
            CheckSeason(); sb.Append(';').Append(season);
            foreach(int score in scores) sb.Append(';').Append(score);
            foreach(Trophy fish in new[]{legend,oldest})
                sb.Append(';').Append(fish.Encode()).Append(';').Append(fish.Grams).Append(';').Append(fish.IsTrophy?1:0);
        }
        static void ReadSeason(string[] n)
        {
            ClearSeason();
            if (n.Length<44) return;
            season=ParseInt(n,26);
            for(int i=0;i<7;i++) scores[i]=ParseInt(n,27+i);
            legend=Trophy.Read(n,34); legend.Grams=ParseInt(n,37); legend.IsTrophy=ParseInt(n,38)==1;
            oldest=Trophy.Read(n,39); oldest.Grams=ParseInt(n,42); oldest.IsTrophy=ParseInt(n,43)==1;
            if (!legend.IsTrophy || string.IsNullOrEmpty(legend.Id)) scores[3]=0;
            if (string.IsNullOrEmpty(oldest.Id)) scores[4]=0;
        }
    }
}
