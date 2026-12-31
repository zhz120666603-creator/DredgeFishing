using System;
using UnityEngine;

namespace DredgeFishing
{
    // v6: separate wild catch eligibility from static rarity pricing; smoothly reward extreme lengths.
    public static class FishPricing
    {
        public const int Version = 6;
        public const string VerTag = "DREDGE_VALUE_VER_TAG";
        public const string QualityTag = "DREDGE_QF_TAG";
        public const string VarianceTag = "DREDGE_VAR_TAG";
        public const string LuckyTag = "DREDGE_LUCKY_TAG";
        public const string RelicTag = "DREDGE_RELIC_TAG";

        public static bool IsArtificialFish(FishRecord f)
        {
            return f != null && !string.IsNullOrEmpty(f.Id)
                && f.Id.IndexOf("_mut_", StringComparison.Ordinal) >= 0;
        }

        // Artificial mutagen fish stay registered for the mutagen chain, old saves,
        // codex and material drops, but are not a natural wild catch.
        public static int PoolWeight(FishRecord f)
        {
            return IsArtificialFish(f) ? 0 : RarityWeight(f);
        }

        // Historical price/rareness calibration deliberately ignores wild eligibility.
        // Removing artificial fish from the wild pool must not inflate their existing price.
        private static int RarityWeight(FishRecord f)
        {
            if (f == null || f.Weight <= 0) return 0;
            // Preserve explicit exclusions and weight overrides. Rarer variants get less exposure.
            float w = Mathf.Min(f.Weight, 10000);
            float scale = f.Aberration
                ? Mathf.Clamp(Mathf.Sqrt(90f / Mathf.Max(1f, f.Value)), .45f, 1.25f) * .68f
                : Mathf.Clamp(Mathf.Pow(55f / w, .16f), .86f, 1.38f);
            return Mathf.Max(1, Mathf.RoundToInt(w * 10f * scale));
        }

        public static float MeatBase(MeatKind kind)
        {
            switch (kind)
            {
                case MeatKind.Crab: return .50f;
                case MeatKind.Shrimp: return .48f;
                case MeatKind.Urchin: return .54f;
                case MeatKind.Snail: return .58f;
                case MeatKind.Squid: return .72f;
                case MeatKind.Eel: return .70f;
                case MeatKind.Tuna: return .64f;
                case MeatKind.Salmon: return .74f;
                default: return .76f;
            }
        }
        internal static int PricePercent = 100;
        internal static int MeatPercent = 100;
        internal static int RarePoints = 3;
        internal static int HighGradeOdds = 550; // basis points, before blessings

        // Re-map one 0..9999 roll. Preserve the original sequence at defaults.
        internal static int GradeFromRoll(int roll, int[] weights)
        {
            return GradeFromRoll(roll,weights,HighGradeOdds);
        }
        internal static int GradeFromRoll(int roll, int[] weights, int odds)
        {
            int split = 10000 - odds;
            int high = weights[4] + weights[5] + weights[6];
            int low = 10000 - high;
            int i = roll < split ? 0 : 4;
            int offset = i == 0 ? roll * low / split : (roll - split) * high / odds;
            for (; i < weights.Length; i++)
            {
                if (offset < weights[i]) return i;
                offset -= weights[i];
            }
            return 6;
        }

        private static readonly int[] MeatBonus = { 0, 2, 5, 8, 11, 14, 18, 10 };
        internal const int MaxManualConversion = 500;
        internal static int BaseConversion; // 0 uses species rates, including legacy defaults.
        public static int ConversionPercent(float baseline, int grade)
        {
            grade = Mathf.Clamp(grade, 0, 7);
            int manual = Mathf.Clamp(BaseConversion, 0, MaxManualConversion);
            int basis = manual == 0 ? Mathf.RoundToInt(100f * baseline) : manual;
            int bonus = MeatBonus[grade] + (grade >= 4 ? RarePoints : 0);
            return Mathf.Clamp(basis + bonus, 1, manual == 0 ? 95 : MaxManualConversion);
        }

        internal static float YieldFactor(float baseline, int grade) =>
            ConversionPercent(baseline,grade) * MeatPercent / 10000f;

        public static int YieldPercent(float baseline, int grade) =>
            Mathf.RoundToInt(ConversionPercent(baseline,grade) * MeatPercent / 100f);

        internal static int MeatKcal(float feed, float baseline, int grade)
        {
            // Preserve the two-stage flooring of ordinary conversions, and avoid
            // overflowing int before multiplying the configured output rate.
            if (float.IsNaN(feed) || feed <= 0f) return 0;
            double normal = Math.Floor(feed * ConversionPercent(baseline, grade) / 100f);
            double output = Math.Floor(normal * Mathf.Clamp(MeatPercent, 25, 200) / 100d);
            return (int)Math.Min(int.MaxValue, output);
        }

        // 品质倍率（8 档）：普通 / 良好 / 精良 / 珍稀 / 稀有 / 棱彩 / 传说 / 畸变
        public static readonly float[] GradeFactor =
        {
            1.00f, 1.22f, 1.51f, 1.88f, 2.38f, 3.10f, 4.20f, 2.05f
        };

        // v3.11.46 品质成长体系：同一种鱼，品质越高 → 长得越快、最终体型越大、出肉越多；
        // 最高档（畸变）也只比普通大 26% / 快 28%，不会练成怪物。
        //   GradeSizeMul ：体重倍率，出肉单独按净热量计算；
        //   GradeSpeedMul：每晚成长速度倍率（乘到原版 GetGrowthSpeed 上，吃得好时更快长大）；
        //   SizeQuantile ：同种鱼共享完整体长区间。品质只改变分布。
        public static readonly float[] GradeSizeMul =
        {
            0.94f, 0.98f, 1.02f, 1.06f, 1.10f, 1.15f, 1.20f, 1.26f
        };

        public static readonly float[] GradeSpeedMul =
        {
            1.00f, 1.03f, 1.06f, 1.10f, 1.14f, 1.18f, 1.23f, 1.28f
        };

        public static float SizeMul(int grade)
        {
            return GradeSizeMul[Mathf.Clamp(grade, 0, 7)];
        }

        public static float SpeedMul(int grade)
        {
            return GradeSpeedMul[Mathf.Clamp(grade, 0, 7)];
        }

        // Monotone across the full interval, including both endpoints at every grade.
        private static readonly float[] SizeBias = { -.72f, -.48f, -.22f, 0f, .25f, .52f, .82f, .38f };
        internal static int CatchGrade(int grade,bool trophy,bool lucky)
            => Math.Max(grade,lucky ? 4 : trophy ? 2 : 0);
        internal static float TrophySize(float p) => .90f+.10f*Mathf.Clamp01(p);
        // Separate chest distribution, conditional on a non-aberrant fish.
        internal static int ChestGrade(int roll) => roll<4300?0:roll<7100?1:roll<8800?2:
            roll<9600?3:roll<9900?4:roll<9980?5:6;
        internal static bool ChestAberrant(int roll) => roll<600;

        public static float SizeQuantile(int grade, float roll)
        {
            float u = Mathf.Clamp01(roll);
            return u + SizeBias[Mathf.Clamp(grade,0,7)] * u * (1f-u);
        }

        public static bool IsLobster(FishRecord f)
        {
            return f != null && f.Id != null && f.Id.IndexOf("lobster", StringComparison.Ordinal) >= 0;
        }

        public static float SeniorChance(FishRecord f) => IsLobster(f) ? .005f : .002f;
        public static float SeniorBonus(FishRecord f, int age)
        {
            int elder = GrowthDays(f, out int old)[5];
            if (age <= elder) return 0f;
            float progress = Mathf.InverseLerp(elder,old-1,age);
            float limit = IsLobster(f) ? .50f : Cells(f) >= 9 ? .08f : .15f;
            return limit * progress * progress;
        }

        public static float LengthAt(FishRecord f, float t, int age)
        {
            float p = Mathf.Clamp01(t);
            return CmFromProgress(f,p) + CmMax(f) * SeniorBonus(f,age) * p;
        }

        // Wild outliers persist in DREDGE_CM_TAG. Feeding never rerolls them.
        public static float WildLength(FishRecord f, int grade, float cm, float roll)
        {
            if (grade < 4) return cm;
            float limit = IsLobster(f) ? 5f : Cells(f) >= 9 ? 1.6f : 3f;
            float fraction = grade == 4 ? .12f : grade == 5 ? .45f : 1f;
            float u = Mathf.Clamp01(roll);
            float cube = u*u*u;
            float hi = CmMax(f);
            return Mathf.Max(cm, hi * (1f + (limit-1f)*fraction*cube*cube));
        }

        public static int SeniorAge(FishRecord f, float roll)
        {
            int elder = GrowthDays(f, out int old)[5];
            // Leave at least four fed nights before vanilla age mortality begins.
            return Mathf.RoundToInt(Mathf.Lerp(elder+1,old-4,.55f+.45f*Mathf.Clamp01(roll)));
        }

        // 体重/体长/年龄/生长周期系数参数（预览与测试脚本按同一套数值模拟）。
        public const float WeightBase = 0.80f;
        public const float WeightGain = 0.40f;
        public const float WeightCap = 1.25f;
        public const float LengthBase = 0.92f;
        public const float LengthGain = 0.20f;
        public const float AgeBase = 0.88f;
        public const float AgeGain = 0.24f;
        public const float GrowthExponent = 0.22f;
        public const float ReferenceGrowthDays = 13f;

        // 原版 FishSpecies.cs 的四种生长节奏：罗非鱼 / 沟渠罗非鱼 / 鳗鱼 / 鲟鱼。
        // v3.11.45：给每一档都留出「鱼卵 2 晚 → 鱼苗 → 成鱼」的养殖阶段（days[1]=破卵、days[2]=鱼苗长成幼鱼/成鱼）。
        // 只调整 1、2 号阶段起点；days[3]/days[5]（成熟/老年，也是售价的生长周期倍率）保持不变。
        internal static readonly int[] DaysSmall = { 0, 2, 4, 5, 8, 13 };
        internal static readonly int[] DaysMedium = { 0, 2, 4, 6, 10, 16 };
        internal static readonly int[] DaysLarge = { 0, 2, 4, 5, 10, 18 };
        internal static readonly int[] DaysGiant = { 0, 2, 5, 10, 18, 34 };
        public const int OldAgeSmall = 27;
        public const int OldAgeMedium = 33;
        public const int OldAgeLarge = 36;
        public const int OldAgeGiant = 80;

        public static int Cells(FishRecord f)
        {
            if (f == null) return 0;
            int c = f.SizeCells;
            if (c <= 0 && !string.IsNullOrEmpty(f.Mask))
                foreach (char ch in f.Mask) if (ch == '1') c++;
            return c;
        }

        public static bool EelLike(FishRecord f)
        {
            return f != null && f.W >= 3 && f.H <= 1;
        }

        /// <summary>
        /// 按体型档位分配原版生长天数（0=鱼卵/1=鱼苗/2=幼体/3=青年/4=成体/5=老年）与寿限：
        ///   ≤3 格 → 罗非鱼 13 天；4~6 格 → 沟渠罗非鱼 16 天；
        ///   7~8 格（或长鳗形 ≥4 格）→ 鳗鱼 18 天；≥9 格 → 鲟鱼 34 天。
        /// </summary>
        public static int[] GrowthDays(FishRecord f, out int oldAgeDays)
        {
            int c = Cells(f);
            if (c >= 9) { oldAgeDays = OldAgeGiant; return DaysGiant; }
            if (c >= 7 || (EelLike(f) && c >= 4)) { oldAgeDays = OldAgeLarge; return DaysLarge; }
            if (c >= 4) { oldAgeDays = OldAgeMedium; return DaysMedium; }
            oldAgeDays = OldAgeSmall; return DaysSmall;
        }

        /// <summary>与 DredgeFishingMod.SizeTier 一致的克重档位：幼体 / 少年 / 成体 / 老年。</summary>
        public static void WeightStages(FishRecord f, out int juv, out int adol, out int adult, out int elder)
        {
            int cells = Cells(f);
            if (cells <= 2)
            {
                juv = 40; adol = 150; adult = 350; elder = 500;
            }
            else if (cells <= 5)
            {
                juv = 80; adol = 300; adult = 700; elder = 1000;
            }
            else if (EelLike(f))
            {
                juv = 150; adol = 600; adult = 1400; elder = 2400;
            }
            else
            {
                juv = 120; adol = 450; adult = 1000; elder = 1800;
            }
        }

        public static float SpeciesBase(FishRecord f)
        {
            if (f == null) return 0f;
            // Static rarity only: a temporary tide cannot retroactively devalue a fish.
            float typical = f.Aberration ? 20f : 550f;
            float rarity = Mathf.Clamp(Mathf.Pow(typical / Mathf.Max(1,RarityWeight(f)),.28f),.80f,1.65f);
            float value = Mathf.Max(1f, f.Value);
            return Mathf.Pow(value, .78f) * (f.Aberration ? 2.1f : 2.25f) * rarity;
        }

        public static float CmMin(FishRecord f)
        {
            return (f != null && f.MinSize > 0f) ? f.MinSize : 10f;
        }

        public static float CmMax(FishRecord f)
        {
            float lo = CmMin(f);
            float hi = (f != null && f.MaxSize > 0f) ? f.MaxSize : lo * 2f;
            return hi > lo ? hi : lo + 1f;
        }

        /// <summary>实际体重相对物种 [幼体, 老年] 区间的分位（可超过 1，用于养肥的鱼）。</summary>
        public static float WeightProgress(FishRecord f, int grams)
        {
            WeightStages(f, out int wJuv, out _, out _, out int wElder);
            int span = wElder - wJuv;
            if (span <= 0) return 0.5f;
            return (grams - wJuv) / (float)span;
        }

        public static float CmFromProgress(FishRecord f, float t)
        {
            return Mathf.Lerp(CmMin(f), CmMax(f), Mathf.Clamp01(t));
        }

        public static int AgeFromProgress(FishRecord f, float t)
        {
            int[] days = GrowthDays(f, out _);
            return Mathf.RoundToInt(Mathf.Lerp(days[3], days[5] - 1, Mathf.Clamp01(t)));
        }

        // Keep the original curve through 1.5 × the usual maximum.
        // Beyond that, a smooth diminishing bonus rises toward +0.24, so even
        // 5 × lobster outliers stay economically bounded rather than multiplying price.
        public static float LengthValueFactor(FishRecord f, float cm)
        {
            float cmMin = CmMin(f), cmMax = CmMax(f);
            float lt = Mathf.Clamp01(Mathf.InverseLerp(cmMin, cmMax, cm));
            float oversized = Mathf.Max(0f, cm / cmMax - 1f);
            float tail = Mathf.Max(0f, oversized - .50f);
            float tailBonus = .24f * (1f - 1f / (1f + tail));
            return LengthBase + LengthGain * lt + Mathf.Clamp(oversized, 0f, .50f) * .60f + tailBonus;
        }

        /// <summary>核心售价公式。grade：0..7；age：当前年龄（游戏日）。</summary>
        public static long Compute(FishRecord f, int grade, float cm, int grams, int age,
            float qualityFactor, float variance, float luckyBonus, float relicMul, bool standard=false)
        {
            if (f == null) return 1L;
            grade = Mathf.Clamp(grade, 0, 7);

            int[] days = GrowthDays(f, out _);
            WeightStages(f, out int wJuv, out _, out _, out int wElder);

            float wt = WeightProgress(f, grams);
            wt = Mathf.Clamp(wt, 0f, WeightCap);

            float weightFactor = WeightBase + WeightGain * wt;
            float lengthFactor = LengthValueFactor(f, cm);

            int growDays = days[5] > 0 ? days[5] : (int)ReferenceGrowthDays;
            float growthFactor = Mathf.Pow(growDays / ReferenceGrowthDays, GrowthExponent);

            float ageRatio = growDays > 0 ? Mathf.Clamp01(age / (float)growDays) : 1f;
            float ageFactor = AgeBase + AgeGain * ageRatio;

            if (qualityFactor <= 0f) qualityFactor = 1f;
            if (variance <= 0f) variance = 1f;
            if (luckyBonus <= 0f) luckyBonus = 1f;
            if (relicMul <= 0f) relicMul = 1f;

            float price = SpeciesBase(f) * GradeFactor[grade]
                          * weightFactor * lengthFactor * growthFactor * ageFactor
                          * qualityFactor * variance * luckyBonus * relicMul;


            long original = Math.Max(1L, (long)Math.Round(price));
            return standard || PricePercent == 100 ? original : Math.Max(1L, (long)Math.Round(original * (PricePercent / 100d)));
        }
    }
}