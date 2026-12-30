using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.35.0 畸变鱼肉专属标识：
    ///  - 宰杀畸变鱼（_ab_N 野生畸变 / _mut_N 人工畸变体）产出的每一块肉都会带上 DREDGE_ABERRANT_MEAT_TAG 标签；
    ///  - 所有带该标签的肉块，在背包 / 箱子 / 柜台 / 商店等物品格的右上角显示一枚「暗紫宝石 + 金瞳竖瞳」角标，
    ///    角标做缓慢呼吸（亮度与尺寸轻微起伏），悬停/拖拽鬼影同步显示，一眼就能认出是畸变鱼肉。
    /// </summary>
    public static class AberrantMeatFx
    {
        public const string Tag = "DREDGE_ABERRANT_MEAT_TAG";
        public const string BadgeFile = "aberrant_meat_badge.png";

        // 原版鱼片/鱼肉/肉碎 与 本模组鱼肉类 ID（只有这些物品才挂角标 runner，避免给每个物品都加组件）
        private static readonly HashSet<string> MeatIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "large_fish_fillet", "fish_fillet", "small_fish_fillet", "tiny_fish_fillet",
            "eel_fillet", "small_eel_fillet", "fish_scrap",
            "crab_meat", "shrimp_meat", "urchin_meat", "squid_meat", "snail_meat",
            "eel_meat", "fish_meat", "large_fish_meat",
            "dredge_meat_tuna", "dredge_meat_tuna_small", "dredge_meat_tuna_tiny",
            "dredge_meat_salmon", "dredge_meat_salmon_small", "dredge_meat_salmon_tiny"
        };

        public static bool IsMeatId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (MeatIds.Contains(id)) return true;
            return id.StartsWith("dredge_meat_", StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasTag(GameItem item)
        {
            if (item == null) return false;
            try { return item.IsTag(Tag); } catch { return false; }
        }

        /// <summary>给一块肉打上畸变鱼肉的标记（已有则跳过）。</summary>
        public static void Mark(GameItem meat)
        {
            if (meat == null) return;
            try { if (!meat.IsTag(Tag)) meat.EnableTag(Tag, true); } catch { }
        }

        public static void TryAttach(GameItemElement el)
        {
            try
            {
                if (el == null) return;
                if (!IsMeatId(el.identifier)) return;
                if (el.handler == null || el.handler.gameObject == null) return;
                if (el.handler.gameObject.GetComponent<AberrantMeatBadgeRunner>() != null) return;
                AberrantMeatBadgeRunner runner = el.handler.gameObject.AddComponent<AberrantMeatBadgeRunner>();
                runner.Init(el);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] aberrant meat badge attach failed: " + e.Message);
            }
        }
    }

    /// <summary>挂在 GameItemElement 的 handler 上：轮询 DREDGE_ABERRANT_MEAT_TAG，命中时在物品格右上角显示呼吸角标。</summary>
    public sealed class AberrantMeatBadgeRunner : MonoBehaviour
    {
        private GameItemElement _el;
        private bool _shown;
        private float _nextPoll;
        private float _phase;

        private Image _badge;
        private Image _halo;
        private Image _fakeBadge;
        private Image _fakeHalo;
        private bool _realBuilt;
        private bool _fakeBuilt;
        private float _lastSize = -1f;

        public void Init(GameItemElement el)
        {
            _el = el;
            _phase = ((GetInstanceID() & 1023) / 1024f) * Mathf.PI * 2f;
            _nextPoll = Time.unscaledTime + UnityEngine.Random.Range(0.02f, 0.15f);
        }

        private void LateUpdate()
        {
            if (_el == null) return;
            float now = Time.unscaledTime;
            if (now >= _nextPoll)
            {
                _nextPoll = now + 0.25f;
                bool has = false;
                try { has = _el.IsTag(AberrantMeatFx.Tag); } catch { has = false; }
                if (has != _shown) SetShown(has);
            }
            if (!_shown) return;
            if (!_realBuilt) BuildReal();
            if (_realBuilt) AnimateReal(now);
            // 拖拽鬼影：第一次被拖起时补上同款角标
            if (!_fakeBuilt && _el.fakeMiddle != null && _el.fakeMiddle.gameObject.activeInHierarchy)
            {
                BuildFake();
            }
            if (_fakeBuilt) AnimateFake(now);
        }

        private void SetShown(bool on)
        {
            _shown = on;
            if (!on)
            {
                if (_badge != null) _badge.enabled = false;
                if (_halo != null) _halo.enabled = false;
                if (_fakeBadge != null) _fakeBadge.enabled = false;
                if (_fakeHalo != null) _fakeHalo.enabled = false;
            }
        }

        private static float BadgeSizeFor(TreeNodeRender middle)
        {
            float w = middle != null ? middle.rectTransform.rect.width : 64f;
            float h = middle != null ? middle.rectTransform.rect.height : 64f;
            float m = Mathf.Min(w, h);
            if (m <= 0.5f) m = 64f;
            return Mathf.Clamp(m * 0.46f, 16f, 40f);
        }

        private static Image MakeCornerImage(RectTransform parent, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-2f, -2f);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(26f, 26f);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.maskable = true;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = new Color(1f, 1f, 1f, 1f);
            img.enabled = false;
            return img;
        }

        private void BuildReal()
        {
            _realBuilt = true;
            try
            {
                if (_el.middle == null || _el.middle.rectTransform == null) return;
                RectTransform parent = _el.middle.rectTransform;
                Sprite sp = DredgeFishingMod.LoadUiSprite(AberrantMeatFx.BadgeFile);
                if (sp == null) return;
                // 底下一层微光（同一枚角标放大 + 低透明度做紫色晕），上面是角标本体
                _halo = MakeCornerImage(parent, "AberrantMeatHalo", sp);
                _halo.color = new Color(0.72f, 0.42f, 1f, 0.22f);
                _halo.rectTransform.SetAsLastSibling();
                _badge = MakeCornerImage(parent, "AberrantMeatBadge", sp);
                _badge.rectTransform.SetAsLastSibling();
                _lastSize = -1f;
                ApplySize();
                if (_shown)
                {
                    _halo.enabled = true;
                    _badge.enabled = true;
                }
            }
            catch (Exception e)
            {
                _realBuilt = false;
                Debug.LogWarning("[DredgeFishing] aberrant meat badge build failed: " + e.Message);
            }
        }

        private void BuildFake()
        {
            _fakeBuilt = true;
            try
            {
                if (_el.fakeMiddle == null || _el.fakeMiddle.rectTransform == null) return;
                Sprite sp = DredgeFishingMod.LoadUiSprite(AberrantMeatFx.BadgeFile);
                if (sp == null) return;
                RectTransform parent = _el.fakeMiddle.rectTransform;
                _fakeHalo = MakeCornerImage(parent, "AberrantMeatFakeHalo", sp);
                _fakeHalo.color = new Color(0.72f, 0.42f, 1f, 0.22f);
                _fakeHalo.rectTransform.SetAsLastSibling();
                _fakeBadge = MakeCornerImage(parent, "AberrantMeatFakeBadge", sp);
                _fakeBadge.rectTransform.SetAsLastSibling();
                if (_shown)
                {
                    _fakeHalo.enabled = true;
                    _fakeBadge.enabled = true;
                }
            }
            catch (Exception e)
            {
                _fakeBuilt = false;
                Debug.LogWarning("[DredgeFishing] aberrant meat fake badge build failed: " + e.Message);
            }
        }

        private void ApplySize()
        {
            if (_el == null || _el.middle == null) return;
            float size = BadgeSizeFor(_el.middle);
            if (Mathf.Abs(size - _lastSize) < 0.01f) return;
            _lastSize = size;
            SetSize(_badge, size);
            SetSize(_halo, size * 1.55f);
        }

        private static void SetSize(Image img, float size)
        {
            if (img == null) return;
            RectTransform rt = img.rectTransform;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(-size * 0.42f - 1f, -size * 0.42f - 1f);
        }

        private void AnimateReal(float now)
        {
            ApplySize();
            // 呼吸：0.32Hz 周期，透明度 0.72~1.0，角标尺寸 ±5%
            float k = 0.5f + 0.5f * Mathf.Sin(now * 2f * Mathf.PI * 0.32f + _phase);
            if (_badge != null)
            {
                Color c = _badge.color; c.a = Mathf.Lerp(0.74f, 1f, k); _badge.color = c;
                float s = 1f + 0.05f * (k * 2f - 1f);
                _badge.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (_halo != null)
            {
                Color c = _halo.color; c.a = Mathf.Lerp(0.12f, 0.34f, k); _halo.color = c;
                float s = 1f + 0.10f * (k * 2f - 1f);
                _halo.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        private void AnimateFake(float now)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(now * 2f * Mathf.PI * 0.32f + _phase);
            float size = BadgeSizeFor(_el != null ? _el.middle : null);
            if (_fakeBadge != null)
            {
                SetSize(_fakeBadge, size);
                Color c = _fakeBadge.color; c.a = Mathf.Lerp(0.74f, 1f, k); _fakeBadge.color = c;
            }
            if (_fakeHalo != null)
            {
                SetSize(_fakeHalo, size * 1.55f);
                Color c = _fakeHalo.color; c.a = Mathf.Lerp(0.12f, 0.34f, k); _fakeHalo.color = c;
            }
        }
    }

    [HarmonyPatch(typeof(GameItemElement), MethodType.Constructor, new Type[] { typeof(string), typeof(string), typeof(string), typeof(PixelWindow) })]
    internal static class AberrantMeatFxCtorPatch
    {
        private static void Postfix(GameItemElement __instance)
        {
            AberrantMeatFx.TryAttach(__instance);
        }
    }
}