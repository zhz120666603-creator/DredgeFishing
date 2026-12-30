using System;
using System.Collections.Generic;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.0 夜间灵鱼：拉下卷帘门后、且收藏室已放入幽灵提灯时，每天 35% 概率出现 1 条（每天最多 1 条）。
    /// 在收藏室点击收集 → 鱼缸获得 2 天灵鱼特效 → 到期随机给缸内一条「稀有及以下」的鱼附魔一项属性。
    /// </summary>
    public static class SpiritFish
    {
        public const float SpawnChance = 0.35f;

        public static int CurrentDay()
        {
            return TideEvents.CurrentDay();
        }

        public static bool HasPresentToday
        {
            get
            {
                int d = CurrentDay();
                return d > 0 && TideRoomState._spiritPresentDay == d;
            }
        }

        public static bool IsBuffActive
        {
            get
            {
                int d = CurrentDay();
                return TideRoomState._spiritBuffEndDay > 0 && d > 0 && d < TideRoomState._spiritBuffEndDay;
            }
        }

        public static int BuffDaysLeft
        {
            get
            {
                int d = CurrentDay();
                if (TideRoomState._spiritBuffEndDay <= 0 || d <= 0) return 0;
                return Mathf.Max(0, TideRoomState._spiritBuffEndDay - d);
            }
        }

        public static bool IsShutterClosed()
        {
            try { return PlayerStore.Instance != null && PlayerStore.Instance.storeState == PlayerStore.StoreState.CLOSED; }
            catch { return false; }
        }

        /// <summary>拉下卷帘门后调用：若提灯已入位，则掷当天的 35% 灵鱼出现概率（每天只掷一次）。</summary>
        public static void OnShutterClosedLate()
        {
            EnsureRolled();
        }

        public static void EnsureRolled()
        {
            try
            {
                if (!IsShutterClosed()) return;
                if (!TideRoomState.IsActive("lantern")) return;
                int day = CurrentDay();
                if (day <= 0) return;
                if (TideRoomState._spiritRollDay == day) return;
                TideRoomState._spiritRollDay = day;
                if (UnityEngine.Random.value < SpawnChance)
                {
                    TideRoomState._spiritPresentDay = day;
                    TideRoomState.Save();
                    Debug.Log("[DredgeFishing] spirit fish appeared for day " + day);
                    try { StoreUIManager.Instance.Notify(Loc.T("spirit.appear")); } catch { }
                }
                else
                {
                    TideRoomState.Save();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] spirit fish roll failed: " + e.Message);
            }
        }

        /// <summary>点击收藏室里的灵鱼：收入鱼缸，开始 2 天灵光倒计时。</summary>
        public static bool Collect()
        {
            try
            {
                int day = CurrentDay();
                if (day <= 0 || TideRoomState._spiritPresentDay != day) return false;
                TideRoomState._spiritPresentDay = -1;
                TideRoomState._spiritCaught = Mathf.Max(0, TideRoomState._spiritCaught) + 1;
                int end = day + 2;
                if (end > TideRoomState._spiritBuffEndDay) TideRoomState._spiritBuffEndDay = end;
                TideRoomState.Save();
                Debug.Log("[DredgeFishing] spirit fish collected, buff until day " + TideRoomState._spiritBuffEndDay);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] spirit fish collect failed: " + e.Message);
                return false;
            }
        }

        public static bool IsEligible(TankFishEntry e)
        {
            if (e == null) return false;
            int grade = e.grade;
            if (grade < 0)
            {
                FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
                grade = (rec != null && rec.Aberration) ? 7 : 0;
            }
            return grade <= 4; // 稀有及以下（普通/良好/精良/珍稀/稀有）
        }

        public static int GradeOf(TankFishEntry e)
        {
            if (e == null) return 0;
            if (e.grade >= 0) return e.grade;
            FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
            return (rec != null && rec.Aberration) ? 7 : 0;
        }

        /// <summary>到期结算：随机给一条稀有及以下的缸中鱼附魔。返回 true 表示本次完成了附魔。</summary>
        public static bool ProcessExpiry(out TankFishEntry target, out int boost)
        {
            target = null; boost = 0;
            try
            {
                int day = CurrentDay();
                int end = TideRoomState._spiritBuffEndDay;
                if (end <= 0 || day <= 0 || day < end) return false;
                List<TankFishEntry> pool = new List<TankFishEntry>();
                IReadOnlyList<TankFishEntry> tank = TideRoomState.TankFish;
                for (int i = 0; i < tank.Count; i++)
                    if (IsEligible(tank[i])) pool.Add(tank[i]);
                if (pool.Count == 0)
                {
                    // 缸里没有稀有及以下的鱼：先把灵光留着，等有合适的鱼再结算。
                    return false;
                }
                TankFishEntry e = pool[UnityEngine.Random.Range(0, pool.Count)];
                int grade = GradeOf(e);
                List<int> boosts = new List<int>();
                if (grade < 4) boosts.Add(1);          // 品质 +1（不超过稀有）
                if (e.weightG > 0) boosts.Add(2);       // 体重 +20%
                if (e.cm > 0f) boosts.Add(3);           // 体长 +12%
                if (e.value > 0L) boosts.Add(4);        // 价值 +25%
                if (boosts.Count == 0) boosts.Add(4);
                boost = boosts[UnityEngine.Random.Range(0, boosts.Count)];
                switch (boost)
                {
                    case 1:
                        e.grade = Mathf.Min(4, Mathf.Max(0, grade) + 1);
                        break;
                    case 2:
                        e.weightG = Mathf.Max(1, (int)Mathf.Round(e.weightG * 1.20f));
                        break;
                    case 3:
                        e.cm = e.cm * 1.12f;
                        break;
                    case 4:
                        e.value = Math.Max(1L, (long)Math.Round(e.value * 1.25));
                        break;
                }
                e.enchant = boost;
                target = e;
                TideRoomState._spiritBuffEndDay = -1;
                TideRoomState.Save();
                Debug.Log("[DredgeFishing] spirit fish enchant: " + TideRoomState.FishDisplayName(e) + " boost=" + boost);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DredgeFishing] spirit fish expiry failed: " + ex.Message);
                return false;
            }
        }

        public static string BoostName(int boost)
        {
            return Loc.T("spirit.boost." + Mathf.Clamp(boost, 1, 4));
        }
    }

    // Dedicated overlay, so closing the room or a second toast cannot hide the reward early.
    public sealed class SpiritNotice : MonoBehaviour
    {
        private static SpiritNotice current;
        private CanvasGroup group;
        private float born;
        public static void Show(Sprite sprite)
        {
            if (current != null) Destroy(current.gameObject);
            Canvas canvas = DredgeUI.CreateCanvas("Dredge.SpiritNotice", 30950, out _);
            Destroy(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>());
            current = canvas.gameObject.AddComponent<SpiritNotice>();
            current.born = Time.unscaledTime;
            current.group = canvas.gameObject.AddComponent<CanvasGroup>();
            current.group.blocksRaycasts = false;
            current.group.interactable = false;
            RectTransform card = DredgeUI.Local(canvas.transform, "Spirit catch", -346, -214, 630, 188);
            card.anchorMin = card.anchorMax = Vector2.one;
            DredgeUI.ImgLocal(card, "Border", 0, 0, 630, 188, null, new Color32(222,184,107,255));
            DredgeUI.ImgLocal(card, "Panel", 0, 0, 624, 182, null, new Color32(12,34,46,249));
            DredgeUI.ImgLocal(card, "Fish", -243, 0, 115, 96, sprite, Color.white, true);
            var header = DredgeUI.TxtLocal(card, "Title", Loc.T("spirit.received"), 59, 53, 458, 54, 34,
                new Color32(255,213,129,255), TextAnchor.MiddleLeft,true);
            DredgeUI.BestFit(header,21,34);
            var body = DredgeUI.TxtLocal(card, "Effect", Loc.T("spirit.collected"), 59,-23,458,100,26,
                new Color32(215,247,240,255),TextAnchor.MiddleLeft,false,true);
            DredgeUI.BestFit(body,17,26);
        }

        private void Update()
        {
            float elapsed = Time.unscaledTime - born;
            if (elapsed >= 9f) { Destroy(gameObject); return; }
            group.alpha = Mathf.Clamp01(Mathf.Min(elapsed / .18f,(9f - elapsed) / .55f));
        }
    }
}
