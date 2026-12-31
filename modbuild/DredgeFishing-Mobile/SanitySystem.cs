using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.33.0 理智值系统（Sanity）：
    ///  - 0~100，新档 100。理智越低，畸变鱼在钓获池里的权重越高（AberrationMul）。
    ///  - 降低：右键饮用畸变药剂（−25）；当天钓场抛竿超过 15 次后每次再 −1；吸食/注射原版梦尘、梦魇尘、麻醉/违禁类药品。
    ///  - 恢复：每晚睡觉 +2；原版免疫宁注射器（large_purple_injector）治疗后大幅恢复。
    ///  - < 25：屏幕四周出现黑暗阴影，黑暗中不断出现黄瞳竖瞳眼睛（左右看、眨眼、出现又消失）。
    ///  - < 10：疯狂（debuff）：次日起床被治安部稽查带走强制戒毒，跳过一天经营并恢复部分理智。
    /// </summary>
    public static class SanitySystem
    {
        public const int MaxSanity = 100;
        public const int T_Unease = 60;   // 开始不安：畸变鱼权重 ×1.5
        public const int T_Distort = 40;  // 认知扭曲：×2.5
        public const int T_Deep = 25;     // 深渊凝视：×4 + 四周黑暗与眼睛特效
        public const int T_Mad = 10;      // 疯狂：×6 + 治安部稽查强制戒毒

        public const int CastFreeLimit = 15;       // 当天钓场前 15 竿不扣理智
        public const int DrinkMutagenCost = 25;    // 饮用畸变药剂
        public const int CastOverCost = 1;         // 超过 15 竿后每竿
        public const int NightlyRecover = 2;       // 每晚自然恢复
        public const int ImmunivaxRestore = 70;    // 免疫宁注射器
        public const int RehabRestore = 45;        // 戒毒所出来后
        public const int RehabSetTo = 50;          // 戒毒后理智不低于该值

        public static int Value { get { return TideRoomState.Sanity; } }

        /// <summary>畸变鱼在钓获池里的权重倍率（理智越低越高）。</summary>
        public static float AberrationMul
        {
            get
            {
                int s = Value;
                if (s < T_Mad) return 6f;
                if (s < T_Deep) return 4f;
                if (s < T_Distort) return 2.5f;
                if (s < T_Unease) return 1.5f;
                return 1f;
            }
        }

        /// <summary>黑暗程度 0..1（只有理智 < T_Deep 时 > 0）。</summary>
        public static float Darkness
        {
            get { return Mathf.Clamp01((T_Deep - Value) / (float)T_Deep); }
        }

        public static bool IsMad { get { return Value < T_Mad; } }

        private static int Today()
        {
            try { if (StoreStation.Instance != null) return StoreStation.Instance.dayCounter; } catch { }
            return 0;
        }

        public static void Notify(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            try { StoreUIManager.Instance.Notify(msg); } catch { }
        }

        // ------------------------------------------------------------------ 理智变化入口

        public static int Add(int delta, string toast = null)
        {
            int before = Value;
            int now = TideRoomState.AddSanity(delta);
            if (delta != 0 && now != before && !string.IsNullOrEmpty(toast)) Notify(toast);
            if (now < T_Deep && before >= T_Deep) Notify(Loc.T("sanity.enterDeep"));
            else if (now < T_Mad && before >= T_Mad) Notify(Loc.T("sanity.enterMad"));
            return now;
        }

        /// <summary>钓场抛竿一次（在 Cast() 成功扣费并记数后调用）：当天超过 15 竿后每竿 −1 理智。</summary>
        public static void OnSpotCast()
        {
            try
            {
                int day = Today();
                int count = (TideRoomState.SanityFishDay == day) ? TideRoomState.SanityFishCount + 1 : 1;
                TideRoomState.SetSanityCast(day, count);
                if (count > CastFreeLimit)
                {
                    Add(-CastOverCost, Loc.T("sanity.castOver", count));
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] sanity cast hook failed: " + e.Message); }
        }

        /// <summary>右键饮用畸变药剂：大幅掉理智（−25），消耗一次药剂使用次数。</summary>
        public static bool DrinkMutagen(GameItem mutagen)
        {
            if (mutagen == null) return false;
            try
            {
                int uses = DredgeMutagen.UsesOf(mutagen);
                if (uses <= 0) { Notify(Loc.T("mutagen.empty")); return false; }
                uses--;
                if (uses <= 0) { try { mutagen.Destroy(); } catch { } }
                else
                {
                    try { mutagen.ModifyTag(DredgeMutagen.MutagenUsesTag, s => { s.Enable().SetInt(uses); }); } catch { }
                    try { DredgeMutagen.RefreshMutagenText(mutagen); } catch { }
                }
                try { AudioManager.Instance.Play2("click_vintage"); } catch { }
                Add(-DrinkMutagenCost, Loc.T("sanity.drinkMutagen"));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] drink mutagen failed: " + e.Message);
                return false;
            }
        }

        /// <summary>吸食/注射原版药品后的理智变化（按物品 id 表）。</summary>
        public static void OnDrugConsumed(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            int delta;
            string toastKey;
            switch (itemId)
            {
                case "nightmare_dust": delta = -20; toastKey = "sanity.drug.nightmare"; break;
                case "dream_dust": delta = -12; toastKey = "sanity.drug.dream"; break;
                case "black_injector": delta = -15; toastKey = "sanity.drug.blackInjector"; break;
                case "pure_white_injector": delta = -12; toastKey = "sanity.drug.whiteInjector"; break;
                case "pink_injector":
                case "pink_alt_injector": delta = -6; toastKey = "sanity.drug.pinkInjector"; break;
                case "fanta_pill": delta = -8; toastKey = "sanity.drug.fanta"; break;
                case "zyanide_pill": delta = -12; toastKey = "sanity.drug.zyanide"; break;
                case "rubbing_alcohol": delta = -5; toastKey = "sanity.drug.alcohol"; break;
                default: return;
            }
            Add(delta, Loc.T(toastKey));
        }

        /// <summary>免疫宁注射器：治疗，大幅恢复理智。</summary>
        public static void OnImmunivax()
        {
            try
            {
                int before = Value;
                int now = Add(ImmunivaxRestore, null);
                try { FishAchievements.OnModernSanityRestored(before, now); } catch { }
                Notify(Loc.T("sanity.immunivax", now));
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] immunivax sanity failed: " + e.Message); }
        }

        /// <summary>新的一天开始（StoreStation.StartDay）：自然恢复 / 疯狂状态被治安部带走戒毒并跳过一天经营。</summary>
        public static void OnDayStart()
        {
            try
            {
                if (TideRoomState.IsSanityUninitialized) { TideRoomState.AddSanity(0); return; }
                int day = Today();
                if (IsMad && TideRoomState.SanityMadDay != day)
                {
                    TideRoomState.SanityMadDay = day;
                    // 治安部稽查：强制戒毒，跳过一天经营。
                    int restored = Mathf.Max(Value + RehabRestore, RehabSetTo);
                    TideRoomState.SetSanity(restored);
                    try { StoreStation.Instance.dayCounter += 1; } catch { }
                    try { PlayerStore.Instance.AddNightLog(Loc.T("sanity.rehabLog"), "9c3738"); } catch { }
                    Notify(Loc.T("sanity.rehabToast"));
                    Debug.Log("[DredgeFishing] sanity mad -> rehab, skipped a day, sanity=" + restored);
                    return;
                }
                if (Value < MaxSanity)
                {
                    int before = Value;
                    TideRoomState.AddSanity(NightlyRecover);
                    Debug.Log("[DredgeFishing] sanity nightly recover " + before + " -> " + Value);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] sanity day start failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ 每帧驱动
        public static void Tick(float dt)
        {
            // v3.45.0：左上角常驻理智 HUD 已移除，理智值只在原版「状态」页查看；低理智全屏眼睛遮罩保留。
            SanityOverlay.Ensure().Tick(dt);
        }
    }

    /// <summary>理智极低时的全屏遮罩：四周黑暗 + 黑暗中不断出现/消失的黄瞳竖瞳眼睛（左右看、眨眼）。不拦截任何点击。</summary>
    public sealed class SanityOverlay : MonoBehaviour
    {
        private static SanityOverlay _inst;
        private Canvas _canvas;
        private RectTransform _root;
        private Image _vignette;
        private Sprite[] _frames;
        private float _vignetteA;
        private float _spawnTimer;
        private bool _active;

        private sealed class Eye
        {
            public RectTransform rt;
            public Image img;
            public float t;
            public float life;
            public float gazeTimer;
            public float blinkAt;
            public float baseScale;
            public float alpha;
        }
        private readonly List<Eye> _eyes = new List<Eye>();

        public static SanityOverlay Ensure()
        {
            if (_inst != null) return _inst;
            try
            {
                float sr;
                Canvas canvas = DredgeUI.CreateCanvas("DredgeFishingSanityOverlay", 30500, out sr);
                DontDestroyOnLoad(canvas.gameObject);
                try { UnityEngine.Object.Destroy(canvas.GetComponent<GraphicRaycaster>()); } catch { }
                SanityOverlay ov = canvas.gameObject.AddComponent<SanityOverlay>();
                ov._canvas = canvas;
                ov._root = canvas.GetComponent<RectTransform>();
                ov._frames = new[]
                {
                    DredgeFishingMod.LoadUiSprite("sanity_eye_0.png"),
                    DredgeFishingMod.LoadUiSprite("sanity_eye_1.png"),
                    DredgeFishingMod.LoadUiSprite("sanity_eye_2.png"),
                    DredgeFishingMod.LoadUiSprite("sanity_eye_3.png"),
                    DredgeFishingMod.LoadUiSprite("sanity_eye_4.png"),
                };
                Sprite vg = DredgeFishingMod.LoadUiSprite("sanity_vignette.png");
                GameObject vgo = new GameObject("Vignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                vgo.transform.SetParent(canvas.transform, false);
                RectTransform vrt = vgo.GetComponent<RectTransform>();
                vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;
                Image vi = vgo.GetComponent<Image>();
                vi.sprite = vg; vi.type = Image.Type.Simple; vi.raycastTarget = false; vi.preserveAspect = false;
                vi.color = new Color(1f, 1f, 1f, 0f);
                vi.enabled = false;
                ov._vignette = vi;
                canvas.enabled = false;
                _inst = ov;
                Debug.Log("[DredgeFishing] sanity overlay created");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] sanity overlay create failed: " + e.Message);
            }
            return _inst;
        }

        public void Tick(float dt)
        {
            if (_canvas == null) return;
            float dark = SanitySystem.Darkness;
            bool need = dark > 0.001f;
            if (need && !_active) { _active = true; _canvas.enabled = true; }
            if (!need && _active && _eyes.Count == 0 && _vignetteA <= 0.002f)
            {
                _active = false; _canvas.enabled = false;
                return;
            }

            // 暗角透明度
            float target = need ? Mathf.Min(0.97f, 0.30f + dark * 0.68f) : 0f;
            _vignetteA = Mathf.MoveTowards(_vignetteA, target, dt * (need ? 1.6f : 0.8f));
            if (_vignette != null)
            {
                Color c = _vignette.color; c.a = _vignetteA; _vignette.color = c;
                _vignette.enabled = _vignetteA > 0.002f;
            }

            // 眼睛生成
            if (need)
            {
                _spawnTimer -= dt;
                int maxEyes = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(3f, 14f, dark)), 3, 14);
                if (_spawnTimer <= 0f && _eyes.Count < maxEyes)
                {
                    SpawnEye(dark);
                    _spawnTimer = Mathf.Lerp(1.35f, 0.28f, dark) * UnityEngine.Random.Range(0.65f, 1.35f);
                }
            }

            // 眼睛动画
            for (int i = _eyes.Count - 1; i >= 0; i--)
            {
                Eye e = _eyes[i];
                e.t += dt;
                if (e.t >= e.life) { Destroy(e.rt.gameObject); _eyes.RemoveAt(i); continue; }

                // 淡入 / 淡出
                float fadeIn = Mathf.Clamp01(e.t / 0.22f);
                float fadeOut = Mathf.Clamp01((e.life - e.t) / 0.38f);
                e.alpha = Mathf.Min(fadeIn, fadeOut);
                Color c = e.img.color; c.a = e.alpha * 0.92f; e.img.color = c;

                // 眨眼
                int frame;
                if (e.t >= e.blinkAt && e.t < e.blinkAt + 0.22f)
                {
                    float bt = (e.t - e.blinkAt) / 0.22f;
                    frame = (bt < 0.30f) ? 3 : (bt < 0.70f ? 4 : 3);
                }
                else
                {
                    e.gazeTimer -= dt;
                    if (e.gazeTimer <= 0f)
                    {
                        int g = UnityEngine.Random.Range(0, 5);
                        e.gazeTimer = UnityEngine.Random.Range(0.30f, 0.85f);
                        e.img.sprite = _frames[g == 0 ? 0 : (g == 1 || g == 2 ? 1 : (g == 3 || g == 4 ? 2 : 0))];
                    }
                    frame = -1;
                    if (frame >= 0) e.img.sprite = _frames[frame];
                }
                if (e.t >= e.blinkAt && e.t < e.blinkAt + 0.22f) e.img.sprite = _frames[frame];

                // 轻微呼吸缩放
                float s = e.baseScale * (1f + 0.04f * Mathf.Sin(e.t * 3.1f + e.blinkAt * 10f));
                e.rt.localScale = new Vector3(s, s, 1f);
            }
        }

        private void SpawnEye(float dark)
        {
            if (_frames == null || _frames[0] == null) return;
            int side = UnityEngine.Random.Range(0, 4);
            float x, y;
            if (side == 0) { x = UnityEngine.Random.Range(0.03f, 0.15f); y = UnityEngine.Random.Range(0.06f, 0.94f); }
            else if (side == 1) { x = UnityEngine.Random.Range(0.85f, 0.97f); y = UnityEngine.Random.Range(0.06f, 0.94f); }
            else if (side == 2) { y = UnityEngine.Random.Range(0.85f, 0.94f); x = UnityEngine.Random.Range(0.10f, 0.90f); }
            else { y = UnityEngine.Random.Range(0.06f, 0.15f); x = UnityEngine.Random.Range(0.10f, 0.90f); }

            GameObject go = new GameObject("Eye", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(_canvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(x, y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(256f, 144f);
            Image img = go.GetComponent<Image>();
            img.sprite = _frames[0];
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.color = new Color(1f, 1f, 1f, 0f);

            Eye e = new Eye();
            e.rt = rt; e.img = img;
            e.t = 0f;
            e.life = UnityEngine.Random.Range(1.5f, 3.4f);
            e.gazeTimer = UnityEngine.Random.Range(0.05f, 0.4f);
            e.blinkAt = e.life * UnityEngine.Random.Range(0.35f, 0.7f);
            e.baseScale = UnityEngine.Random.Range(0.42f, 0.95f) * (1f + dark * 0.30f);
            rt.localScale = new Vector3(e.baseScale, e.baseScale, 1f);
            _eyes.Add(e);
        }
    }

    // ---------------------------------------------------------------------- Harmony 钩子

    /// <summary>原版吸食/注射麻醉、违禁类药品 → 掉理智。</summary>
    [HarmonyPatch(typeof(HealthData), "ConsumeNarcotic", new[] { typeof(GameItem) })]
    internal static class SanityNarcoticPatch
    {
        private static void Postfix(GameItem item)
        {
            try { if (item != null) SanitySystem.OnDrugConsumed(item.identifier); } catch { }
        }
    }

    // 原版物品仍检查所有权并负责消耗。满理智时保留原版治疗资格。
    [HarmonyPatch(typeof(HealthData), "CanUseImmunivax")]
    internal static class SanityImmunivaxEligibilityPatch
    {
        static void Postfix(ref bool __result)
        {
            if (!__result && SanitySystem.Value < SanitySystem.MaxSanity)
                __result = true;
        }
    }

    /// <summary>原版免疫宁注射器 → 大幅恢复理智（治疗手段）。</summary>
    [HarmonyPatch(typeof(HealthData), "ConsumeImmunivax")]
    internal static class SanityImmunivaxPatch
    {
        // 普通角色跳过原版特性计时，Harmony 仍执行下方恢复理智的 Postfix。
        static bool Prefix() => HealthData.IsSentinel();

        private static void Postfix()
        {
            try { SanitySystem.OnImmunivax(); } catch { }
        }
    }

    /// <summary>新的一天：自然恢复理智；疯狂状态被治安部带走强制戒毒并跳过一天经营。</summary>
    [HarmonyPatch(typeof(StoreStation), "StartDay")]
    internal static class SanityDayStartPatch
    {
        private static void Postfix()
        {
            try { SanitySystem.OnDayStart(); } catch { }
        }
    }
}