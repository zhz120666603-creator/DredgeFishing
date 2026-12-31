using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DredgeFishing
{
    [Serializable]
    public class RoomUiPrefs
    {
        // v3.11.5：默认位置改到当铺右墙「Eat more Nutrifruit」海报右侧、线缆旁的墙面空白处，
        // 这是玩家反馈中指定的位置；旧默认位（0.29,0.70 / 0.075,0.60）读档时一次性迁移。
        public const float DefaultEntryX = 0.9368f;
        public const float DefaultEntryY = 0.7056f;
        public const int CurrentLayoutRev = 2;
        public float entryX = DefaultEntryX;
        public float entryY = DefaultEntryY;
        // 布局版本：0 / 缺失 = 最初默认位，1 = 左侧墙默认位，2 = 右墙默认位。
        public int layoutRev = CurrentLayoutRev;
        // 是否已展示过「金枪鱼就是收藏室入口」的首次引导提示。
        public bool hintSeen = false;
    }

    /// <summary>
    /// 当铺屋内墙上的「潮汐收藏室」入口：一条竖版小黑鳍金枪鱼（黄铜挂环，无背板）。
    /// 点击进入收藏室；长按（或按住拖动）可拖到屏幕任意位置，位置写到 ModData/room_ui.json，
    /// 这样不会和别的模组界面固定冲突。只在当铺主界面显示，进入夜间 / 钓鱼 / 展示 / 看书时自动隐藏。
    /// </summary>
    public sealed class TideRoomEntry : MonoBehaviour
    {
        private const float RefW = 1920f;
        private const float RefH = 1080f;
        private const float EntryW = 72f;
        private const float EntryH = 150f;
        private const float LongPressSeconds = 0.35f;
        private const float DragThreshold = 14f;
        // 右墙是斜视角：金枪鱼顺时针倾斜 10° 并略微横向压扁，挂上去更贴合墙体透视
        // （与旁边橙色/黑色垂线缆的倾斜方向一致）。
        private const float EntryAngleZ = -10f;
        private const float EntryWidthScale = 0.92f;

        private static TideRoomEntry _instance;
        private static bool _prefsLoaded;
        private static RoomUiPrefs _prefs = new RoomUiPrefs();

        private Canvas _canvas;
        // v3.11.7：提示框单独放在一个高排序的嵌套 Canvas（30000）里——入口本体仍在所有游戏 UI 之下、
        // 被窗口自然遮挡；但鼠标悬停提示必须压过当铺墙上的电子屏等装饰元素（之前那个橙色“3”就叠在提示文字上）。
        private Canvas _tipCanvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _root;
        private RectTransform _entryRoot;
        private Image _img;
        private Image _shadow;
        private RectTransform _tooltip;
        private Text _tipTitle;
        private Text _tipHint;
        private RectTransform _hintTip;
        private Text _hintTitle;
        private Text _hintBody;
        private float _hintRemaining;
        private bool _hintActive;
        private bool _hintDismissed;
        private Sprite _spEntry;
        private Sprite _spPanelDark;

        private float _nx = RoomUiPrefs.DefaultEntryX;
        private float _ny = RoomUiPrefs.DefaultEntryY;
        private bool _pressing;
        private bool _dragging;
        private int _dragButton;
        private bool _blockedAtPress;
        private float _pressTime;
        private Vector2 _pressMouse;
        private Vector2 _pressLocal;
        private bool _visible;
        private float _hoverStart = -1f;
        private float _retrySpriteAt;
        private float _scale = 1f;
        private bool _canShow;
        private float _appliedCanvasW;
        private float _appliedCanvasH;
        private CanvasScaler _scaler;
        private float _dbgNext;
        private string _dbgLast = "";

        private readonly List<RaycastResult> _rayResults = new List<RaycastResult>();

        // ------------------------------------------------------------------ create

        public static void EnsureCreated()
        {
            if (_instance != null && _instance._root != null && _instance._img != null)
            {
                // Load/new-game runs even while the shop is not yet ready. Wake the controller
                // first, with the icon hidden, so it can detect the actual own store next frame.
                _instance.SetVisible(false, true);
                if (!_instance.gameObject.activeSelf) _instance.gameObject.SetActive(true);
                _instance.enabled = true;
                RefreshVisibilityImmediate();
                return;
            }
            if (_instance != null) UnityEngine.Object.Destroy(_instance.gameObject);
            _instance = null;
            GameObject go = null;
            try
            {
                LoadPrefs();
                EnsureEventSystem();
                go = new GameObject("DredgeFishing Tide Room Entry", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(go);
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                // 排在所有游戏界面之下（背包、机器、书本、纸页等 UGUI 窗口都会自然盖住它），
                // 但仍高于摄像机渲染的当铺背景与墙面；这样点开任何界面时鱼入口不会浮在窗口上面。
                canvas.sortingOrder = -1000;
                CanvasScaler scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(RefW, RefH);
                float screenAspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
                scaler.matchWidthOrHeight = screenAspect >= (RefW / RefH) ? 1f : 0f;
                go.AddComponent<GraphicRaycaster>();
                CanvasGroup group = go.AddComponent<CanvasGroup>();
                group.alpha = 1f;
                group.blocksRaycasts = true;
                group.interactable = true;

                TideRoomEntry e = go.AddComponent<TideRoomEntry>();
                e._canvas = canvas;
                e._scaler = scaler;
                e._canvasGroup = group;
                e.Build();
                _instance = e;
            }
            catch (Exception ex)
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                Debug.LogWarning("[DredgeFishing] tide room entry create failed: " + ex.Message);
                _instance = null;
            }
        }

        private static void EnsureEventSystem()
        {
            try
            {
                if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            catch { }
        }

        private static void LoadPrefs()
        {
            if (_prefsLoaded) return;
            _prefsLoaded = true;
            bool changed = false;
            try
            {
                string text = ModHelper.ReadModDataFileText(DredgeFishingMod.ModId, "room_ui.json");
                if (!string.IsNullOrEmpty(text))
                {
                    RoomUiPrefs p = JsonUtility.FromJson<RoomUiPrefs>(text);
                    if (p != null)
                    {
                        _prefs.hintSeen = p.hintSeen;
                        // JsonUtility 对缺失字段会保留字段初始值（layoutRev=2），所以旧文件必须看原文判断。
                        bool hasLayoutRev = text.Contains("\"layoutRev\"");
                        bool atOldDefault = (Mathf.Abs(p.entryX - 0.29f) < 0.015f && Mathf.Abs(p.entryY - 0.70f) < 0.015f)
                                         || (Mathf.Abs(p.entryX - 0.075f) < 0.015f && Mathf.Abs(p.entryY - 0.60f) < 0.015f);
                        bool valid = p.entryX >= 0.03f && p.entryX <= 0.97f && p.entryY >= 0.06f && p.entryY <= 0.94f;
                        if (!hasLayoutRev || p.layoutRev < 2)
                        {
                            // 旧版默认位置（0.29,0.70 / 0.075,0.60）读档时迁移到新右墙默认位；
                            // 已经自己拖到别处的保留原位，避免把玩家的摆放冲掉。
                            if (valid && !atOldDefault)
                            {
                                _prefs.entryX = p.entryX;
                                _prefs.entryY = p.entryY;
                            }
                            _prefs.layoutRev = 2;
                            changed = true;
                        }
                        else
                        {
                            if (valid)
                            {
                                _prefs.entryX = p.entryX;
                                _prefs.entryY = p.entryY;
                            }
                            if (p.layoutRev != _prefs.layoutRev) { _prefs.layoutRev = p.layoutRev; changed = true; }
                        }
                    }
                }
                if (changed) SavePrefs();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] room ui prefs load failed: " + e.Message);
            }
        }

        private static bool SavePrefs()
        {
            try
            {
                ModHelper.WriteModDataFileText(DredgeFishingMod.ModId, "room_ui.json", JsonUtility.ToJson(_prefs, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] room ui prefs save failed: " + e.Message);
                return false;
            }
        }

        // Explicit, independent action: never called on ordinary game/config load.
        // Keep the hint flag and every other setting intact; write before moving the live icon.
        internal static bool ResetEntryPosition()
        {
            LoadPrefs();
            float previousX = _prefs.entryX, previousY = _prefs.entryY;
            int previousRev = _prefs.layoutRev;
            _prefs.entryX = RoomUiPrefs.DefaultEntryX;
            _prefs.entryY = RoomUiPrefs.DefaultEntryY;
            _prefs.layoutRev = RoomUiPrefs.CurrentLayoutRev;
            if (!SavePrefs())
            {
                _prefs.entryX = previousX;
                _prefs.entryY = previousY;
                _prefs.layoutRev = previousRev;
                return false;
            }
            if (_instance != null)
            {
                _instance._nx = _prefs.entryX;
                _instance._ny = _prefs.entryY;
                _instance._pressing = _instance._dragging = false;
                _instance._dragButton = 0;
                _instance._blockedAtPress = false;
                _instance._hoverStart = -1f;
                _instance.SetTooltip(false);
                _instance.ApplyPosition();
                RefreshVisibilityImmediate(); // never force an entrance into another player's shop or an outside scene
            }
            return true;
        }

        // Add a genuine native button, not a config value. The game will neither
        // Apply nor ResetWidgets this action, and repeated presses always work.
        internal static void AddResetSetting(CustomUIWindow window, string anchorId = "label_fishPrice")
        {
            if (window == null || !window.IsAlive || CustomUIManager.Instance == null) return;
            var anchor = window.Get(anchorId);
            var container = anchor?.Rect?.parent?.parent as RectTransform;
            if (container == null || container.Find("DredgeRoomEntryTools") != null) return;

            var builder = new CustomUIBuilder(CustomUIManager.Instance, window, container);
            builder.BeginColumn(8f, TextAnchor.MiddleLeft);
            var section = builder.CurrentContainer;
            section.name = "DredgeRoomEntryTools";
            section.SetAsFirstSibling(); // accessible before the economy options, in their native scroll content
            builder.AddHeader(Loc.T("mod.name") + " · " + Loc.T("room.entry.reset.section"));
            builder.AddSeparator(null, 2);
            builder.BeginRow(8f, TextAnchor.MiddleCenter);
            builder.AddFlexibleSpace();
            CustomUIElement status = null;
            builder.AddButton(Loc.T("room.entry.reset.button"), () =>
            {
                bool ok = ResetEntryPosition();
                status?.SetText(Loc.T(ok ? "room.entry.reset.success" : "room.entry.reset.failure"));
            }, "df_room_entry_reset_button");
            builder.Last.SetFixedWidth(360f);
            FitResetLabel(builder.Last);
            builder.AddFlexibleSpace();
            builder.End();
            builder.BeginRow(0f, TextAnchor.MiddleCenter);
            builder.AddFlexibleSpace();
            builder.AddLabel(Loc.T("room.entry.reset.hint"), "df_room_entry_reset_status");
            status = builder.Last;
            status.SetFixedWidth(360f).SetPreferredSize(360f, 64f);
            FitResetLabel(status);
            builder.AddFlexibleSpace();
            builder.End();
            builder.AddSpace(12f);
            builder.End();
            CustomUIBuilder.RebuildLayout(container);
        }

        private static void FitResetLabel(CustomUIElement control)
        {
            var text = control?.text;
            if (text == null) return;
            float size = text.fontSize;
            text.enableWordWrapping = true;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Min(15f, size);
            text.fontSizeMax = size;
            text.alignment = TMPro.TextAlignmentOptions.Center;
        }

        // ESC > Settings opens GameOptionUIManager.OpenUI. Use its actual native
        // window and the existing first vanilla option row as a scroll anchor.
        // Do not register a GameOptionRegistry entry: the native Apply must not
        // alter our button or fire the reset action.
        [HarmonyLib.HarmonyPatch(typeof(GameOptionUIManager), nameof(GameOptionUIManager.OpenUI))]
        private static class InSaveRoomEntryReset
        {
            private static void Postfix(GameOptionUIManager __instance, CustomUIWindow ___window)
            {
                if (StoreUIManager.Instance == null || !__instance.IsOpen) return;
                try { AddResetSetting(___window, "label_auto_call_next"); }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] in-save room entry reset setting failed: " + e.Message); }
            }
        }

        private void Build()
        {
            _spEntry = DredgeFishingMod.LoadUiSprite("tide_entry.png");
            _spPanelDark = DredgeFishingMod.LoadUiSprite("room_panel_dark.png", new Vector4(20, 20, 20, 20));

            _nx = _prefs.entryX;
            _ny = _prefs.entryY;

            _root = Node(transform, "Root", 0f, 0f, EntryW, EntryH);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0.5f, 0.5f);
            _entryRoot = Node(_root, "Entry", 0f, 0f, EntryW, EntryH);
            _entryRoot.anchorMin = _entryRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _entryRoot.pivot = new Vector2(0.5f, 0.5f);
            _entryRoot.anchoredPosition = Vector2.zero;
            _entryRoot.localEulerAngles = new Vector3(0f, 0f, EntryAngleZ);
            _entryRoot.localScale = new Vector3(_scale * EntryWidthScale, _scale, 1f);

            RectTransform sh = Node(_entryRoot, "Shadow", 3f, -4f, EntryW, EntryH);
            _shadow = sh.gameObject.AddComponent<Image>();
            _shadow.sprite = _spEntry;
            _shadow.color = new Color(0f, 0f, 0f, 0.26f);
            _shadow.raycastTarget = false;
            _shadow.preserveAspect = true;

            RectTransform ir = Node(_entryRoot, "Tuna", 0f, 0f, EntryW, EntryH);
            _img = ir.gameObject.AddComponent<Image>();
            _img.sprite = _spEntry;
            _img.color = Color.white;
            _img.preserveAspect = true;
            _img.raycastTarget = true;

            // 悬浮提示（不参与拖动缩放）
            GameObject tipLayerGo = new GameObject("EntryTipLayer", typeof(RectTransform));
            tipLayerGo.transform.SetParent(transform, false);
            RectTransform tipLayerRt = tipLayerGo.GetComponent<RectTransform>();
            tipLayerRt.anchorMin = Vector2.zero; tipLayerRt.anchorMax = Vector2.one;
            tipLayerRt.offsetMin = Vector2.zero; tipLayerRt.offsetMax = Vector2.zero;
            _tipCanvas = tipLayerGo.AddComponent<Canvas>();
            _tipCanvas.overrideSorting = true;
            _tipCanvas.sortingOrder = 30000; // 高于所有原版/模组普通 UI，低于鱼获展示(32000)
            Transform tipParent = tipLayerGo.transform;

            _tooltip = Node(tipParent, "EntryTip", 0f, 0f, 420f, 90f);
            _tooltip.pivot = new Vector2(0f, 1f);
            Image tipBg = _tooltip.gameObject.AddComponent<Image>();
            tipBg.sprite = _spPanelDark;
            tipBg.type = Image.Type.Sliced;
            tipBg.raycastTarget = false;

            _tipTitle = MakeTipText(_tooltip, "Title", Loc.T("room.entryTitle"), 22f, -12f, 376f, 32f, 24, new Color(1f, 0.89f, 0.63f, 1f), true);
            _tipHint = MakeTipText(_tooltip, "Hint", Loc.T("room.entryHint"), 22f, -47f, 380f, 30f, 18, new Color(0.83f, 0.89f, 0.95f, 1f), false);
            // 其它语言（俄语等）提示较长：自动缩字，避免溢出提示框
            _tipHint.resizeTextForBestFit = true;
            _tipHint.resizeTextMinSize = 12;
            _tipHint.resizeTextMaxSize = 18;
            _tipHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tipHint.verticalOverflow = VerticalWrapMode.Truncate;
            _tooltip.gameObject.SetActive(false);

            // 首次进入当铺时的一次性引导提示（v3.11.4）：很多玩家找不到墙上的金枪鱼入口。
            _hintTip = Node(tipParent, "EntryHintTip", 0f, 0f, 480f, 88f);
            _hintTip.pivot = new Vector2(0f, 1f);
            Image hintBg = _hintTip.gameObject.AddComponent<Image>();
            hintBg.sprite = _spPanelDark;
            hintBg.type = Image.Type.Sliced;
            hintBg.raycastTarget = false;
            _hintTitle = MakeTipText(_hintTip, "Title", Loc.T("room.entryTipTitle"), 20f, -8f, 440f, 30f, 22, new Color(1f, 0.89f, 0.63f, 1f), true);
            _hintBody = MakeTipText(_hintTip, "Body", Loc.T("room.entryTip"), 20f, -40f, 440f, 42f, 16, new Color(0.90f, 0.94f, 0.98f, 1f), false);
            _hintBody.resizeTextForBestFit = true;
            _hintBody.resizeTextMinSize = 11;
            _hintBody.resizeTextMaxSize = 16;
            _hintBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hintBody.verticalOverflow = VerticalWrapMode.Truncate;
            _hintTip.gameObject.SetActive(false);

            ApplyPosition();
            SetVisible(false, true);
        }

        private static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static Text MakeTipText(Transform parent, string name, string content, float x, float y, float w, float h, int size, Color color, bool bold)
        {
            RectTransform rt = Node(parent, name, 0f, 0f, w, h);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            Text t = rt.gameObject.AddComponent<Text>();
            t.text = content;
            t.font = Loc.UiFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        private float CanvasW
        {
            get
            {
                RectTransform rt = transform as RectTransform;
                return rt != null && rt.rect.width > 10f ? rt.rect.width : RefW;
            }
        }

        // Letterbox（非 16:9 屏幕）下画布切到 ScreenSpaceCamera，所有 RectTransformUtility 命中/坐标换算
        // 都必须带这个相机；以前传 null 会让整条鱼完全点不中、拖不动（v3.11.4 修复）。
        private Camera UiCam
        {
            get
            {
                if (_canvas == null) return null;
                return _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null;
            }
        }

        private float CanvasH
        {
            get
            {
                RectTransform rt = transform as RectTransform;
                return rt != null && rt.rect.height > 10f ? rt.rect.height : RefH;
            }
        }

        private void ApplyPosition()
        {
            if (_root == null) return;
            float cw = CanvasW, ch = CanvasH;
            _appliedCanvasW = cw;
            _appliedCanvasH = ch;
            float x = _nx * cw - cw * 0.5f;
            float y = _ny * ch - ch * 0.5f;
            FitEntry(cw,ch,ref x,ref y);
            _root.anchoredPosition = new Vector2(x, y);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        // ------------------------------------------------------------------ visibility

        private static bool ComputeCanShow()
        {
            try
            {
                EmporiumEntry shop = EmporiumEntry.Instance;
                PlayerStore player = PlayerStore.Instance;
                if (shop == null || player == null) return false;
                // Native ownership/scene, not merely singleton existence. Multiplayer VisitShop.Show
                // calls OnLeaveStore, enables the merchant backdrop and sets playerLocation=INVENTOR
                // without changing MapUIManager.Current. Hosting a guest leaves our own shop active.
                if (player.playerLocation != PlayerStore.PlayerLocation.IN_STORE) return false;
                if (shop.storePhysical == null || !shop.storePhysical.activeInHierarchy ||
                    shop.storeInteractables == null || !shop.storeInteractables.activeInHierarchy) return false;
                // v3.11.20：鱼入口只挂在当铺店内墙上。外出（银河钓场等夜间地点）或正在出门/返回的转场期间，
                // 当铺的 EmporiumEntry / PlayerStore 依然存在，必须按 MapUIManager 的外出状态一并隐藏。
                MapUIManager map = MapUIManager.Instance;
                if (map != null && (map.IsOutside || map.IsInTransit)) return false;
                if (map != null && map.upgradeStoreScene != null && map.upgradeStoreScene.activeInHierarchy) return false;
                // Destination selection is neither outside nor in transit yet.
                if (TransitUI.IsOpen) return false;
                // v3.11.7：不再因为「打开了某个界面」就把入口 SetActive(false)。
                // 入口 Canvas 的 sortingOrder 是 -1000（在所有界面之下），其它界面打开时只会自然盖住它；
                // 只要窗口没有压到鱼的位置，鱼就继续显示在原处，窗口挪开/关闭后也一直在原位。
                // 只有真正切离当铺场景（去钓鱼 / 展示等全屏界面）时才隐藏。
                if (TideRoomUI.IsOpen) return false;
                if (FishShowcaseController.ActiveCount > 0) return false;
                return true;
            }
            catch { return false; }
        }

        // 到达夜间地点 / 离开夜间地点后立即刷新显隐，避免入口在场景切换时闪现。
        public static void RefreshVisibilityImmediate()
        {
            try
            {
                bool show = ComputeCanShow();
                if (_instance == null || _instance._root == null || _instance._img == null)
                {
                    if (!show) return;
                    EnsureCreated();
                }
                if (_instance == null) return;
                // The native restore or another UI may have disabled our persistent host object.
                // Re-enable only in the player's own store; away scenes remain hidden and noninteractive.
                if (show && !_instance.gameObject.activeSelf) _instance.gameObject.SetActive(true);
                if (show && !_instance.enabled) _instance.enabled = true;
                _instance._canShow = show;
                _instance.SetVisible(show, true);
                if (show)
                {
                    _instance.SyncCanvasMode();
                    _instance.ApplyPosition();
                    _instance.RepairEntryVisual(Time.unscaledTime);
                }
            }
            catch { }
        }

        // Every native shop departure/arrival, including Probably Multiplayer and other compatible
        // mods using the ordinary lifecycle; no dependency/reflection into third-party assemblies.
        [HarmonyLib.HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.OnLeaveStore))]
        private static class OwnStoreEntryLeave
        {
            private static void Prefix()
            {
                try
                {
                    if (_instance == null) return;
                    _instance._canShow = false;
                    _instance.SetVisible(false, true);
                }
                catch { } // Never interfere with native or multiplayer departure.
            }
            private static void Postfix() => RefreshVisibilityImmediate();
        }

        [HarmonyLib.HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.OnArriveStore))]
        private static class OwnStoreEntryArrive
        {
            private static void Postfix() => RefreshVisibilityImmediate();
        }

        [HarmonyLib.HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.RestoreStoreUIAfterReturn))]
        private static class OwnStoreEntryRestore
        {
            private static void Postfix() => RefreshVisibilityImmediate();
        }

        // TransitUI.Open runs inside the native asynchronous blackscreen callback.
        // Hide during that exact opening frame; do not depend on the polling delay.
        [HarmonyLib.HarmonyPatch(typeof(TransitUI), nameof(TransitUI.Open))]
        private static class TransitRoomEntryOpen
        {
            private static void Postfix() => RefreshVisibilityImmediate();
        }

        // The native shop return finishes before this postfix, so restore only if
        // the ordinary visibility gate permits it (not outside/in transit/showcase).
        [HarmonyLib.HarmonyPatch(typeof(MapUIManager), nameof(MapUIManager.CloseUI))]
        private static class TransitRoomEntryClose
        {
            private static void Postfix() => RefreshVisibilityImmediate();
        }

        // Letterbox 模式（非 16:9 屏幕出现黑边）下，游戏会把所有 UI 画布切到 UICamera 的
        // ScreenSpaceCamera；入口画布也要跟着切，才能在同一个排序体系里继续被所有界面盖住。

        private Rect _lastSafe;
        private void SyncCanvasMode()
        {
            if (_canvas == null) return;
            if (!_canvas.enabled) _canvas.enabled = true;
            if (_canvas.renderMode != RenderMode.ScreenSpaceOverlay || _canvas.worldCamera != null) {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.worldCamera = null;
                _appliedCanvasW = -1f;
            }
            if (_canvas.sortingOrder != -1) _canvas.sortingOrder = -1;
            float match = Screen.width * RefH >= Screen.height * RefW ? 1f : 0f;
            if (_scaler != null && _scaler.matchWidthOrHeight != match) _scaler.matchWidthOrHeight = match;
            if (_lastSafe != Screen.safeArea) {
                _lastSafe = Screen.safeArea;
                _appliedCanvasW = -1f;
            }
        }

        // Keep the whole tilted fish inside both the usable screen and the centered shop viewport.
        private static float LimitCenter(float pos,float size,float lo,float hi,float margin)
        {
            float min = Mathf.Max(-size*.5f,lo) + margin;
            float max = Mathf.Min(size*.5f,hi) - margin;
            return min<=max ? Mathf.Clamp(pos,min,max) : (min+max)*.5f;
        }

        private void FitEntry(float cw,float ch,ref float x,ref float y)
        {
            Rect safe = Screen.safeArea;
            if(safe.width<=0 || safe.height<=0 || Screen.width<=0 || Screen.height<=0) return;
            float w = Mathf.Min(cw,ch*RefW/RefH), h = Mathf.Min(ch,cw*RefH/RefW);
            x = LimitCenter(x,w,(safe.xMin/Screen.width-.5f)*cw,(safe.xMax/Screen.width-.5f)*cw,70f);
            y = LimitCenter(y,h,(safe.yMin/Screen.height-.5f)*ch,(safe.yMax/Screen.height-.5f)*ch,102f);
        }

        private void SetVisible(bool show, bool force = false)
        {
            // Cached desired state alone is not proof that Unity's actual node is still visible.
            // Native or third-party UI restoration can turn nodes off/on independently.
            bool rootMatches = _root != null && _root.gameObject.activeSelf == show;
            bool entryMatches = !show || (_entryRoot != null && _entryRoot.gameObject.activeSelf &&
                _canvas != null && _canvas.enabled);
            bool groupMatches = _canvasGroup != null &&
                Mathf.Approximately(_canvasGroup.alpha, show ? 1f : 0f) &&
                _canvasGroup.blocksRaycasts == show && _canvasGroup.interactable == show;
            if (!force && show == _visible && rootMatches && entryMatches && groupMatches)
            {
                if (!show && _tooltip != null && _tooltip.gameObject.activeSelf) _tooltip.gameObject.SetActive(false);
                return;
            }
            _visible = show;
            if (show)
            {
                if (_canvas != null) _canvas.enabled = true;
                if (_entryRoot != null) _entryRoot.gameObject.SetActive(true);
            }
            if (_root != null) _root.gameObject.SetActive(show);
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = show ? 1f : 0f;
                _canvasGroup.blocksRaycasts = show;
                _canvasGroup.interactable = show;
            }
            if (!show)
            {
                if (_tooltip != null) _tooltip.gameObject.SetActive(false);
                if (_hintTip != null) _hintTip.gameObject.SetActive(false);
                _pressing = false;
                _dragging = false;
                _dragButton = 0;
                _hintActive = false;
                _hoverStart = -1f;
                _scale = 1f;
            }
        }

        // Reload an invalid Unity texture after scene changes; also repair an independently
        // disabled Image object, rather than trusting the controller's cached visible flag.
        private void RepairEntryVisual(float now)
        {
            if (!_visible || _img == null) return;
            if (!_img.gameObject.activeSelf) _img.gameObject.SetActive(true);
            if (!_img.enabled) _img.enabled = true;
            if ((_img.sprite == null || _img.sprite.texture == null) && now >= _retrySpriteAt)
            {
                _retrySpriteAt = now + 2f;
                _spEntry = DredgeFishingMod.LoadUiSprite("tide_entry.png");
                if (_spEntry != null && _spEntry.texture != null)
                {
                    _img.sprite = _spEntry;
                    if (_shadow != null) _shadow.sprite = _spEntry;
                }
            }
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            try
            {
                SyncCanvasMode();
                float now = Time.unscaledTime;
                if (TideRoomUI.IsOpen || TransitUI.IsOpen)
                {
                    _canShow = false;
                    SetVisible(false);
                    return;
                }
                // Cheap native flags each frame; no stale 150ms window on scene switches.
                _canShow = ComputeCanShow();
                SetVisible(_canShow);
                RepairEntryVisual(now);

                if (_visible && (Mathf.Abs(CanvasW - _appliedCanvasW) > 1f || Mathf.Abs(CanvasH - _appliedCanvasH) > 1f))
                    ApplyPosition();

                // 只记录布局变化，避免定时复制整张纹理到托管内存。
                if (now >= _dbgNext && EmporiumEntry.Instance != null)
                {
                    _dbgNext = now + 2f;
                    try
                    {
                        Texture2D tex = _spEntry != null ? _spEntry.texture : null;
                        string texInfo = tex != null ? tex.name + " " + tex.width + "x" + tex.height : "null";
                        Vector2 center = _root != null ? RectTransformUtility.WorldToScreenPoint(UiCam, _root.position) : Vector2.zero;
                        string state = "vis=" + _visible + " can=" + _canShow
                            + " rootActive=" + (_root != null && _root.gameObject.activeInHierarchy)
                            + " img=" + (_img != null && _img.enabled)
                            + " rgba=" + (_img != null ? _img.color.r.ToString("F2") : "-")
                            + " alpha=" + (_canvasGroup != null ? _canvasGroup.alpha.ToString("F2") : "-")
                            + " canvas=" + (_canvas != null ? _canvas.renderMode + "/" + _canvas.sortingOrder + "/" + _canvas.sortingLayerName + "/cam=" + (_canvas.worldCamera != null ? _canvas.worldCamera.name : "null") : "null")
                            + " canvasRect=" + (_canvas != null ? ((RectTransform)_canvas.transform).rect.width.ToString("F0") + "x" + ((RectTransform)_canvas.transform).rect.height.ToString("F0") : "-")
                            + " rootAnch=" + (_root != null ? _root.anchoredPosition.ToString("F1") : "-")
                            + " scale=" + (_root != null ? _root.lossyScale.ToString("F3") : "-")
                            + " center=" + center.ToString("F1")
                            + " viewport=" + (UiCam != null ? UiCam.pixelRect.ToString() : "overlay")
                            + " screen=" + (Screen.width + "x" + Screen.height)
                            + " tex=" + texInfo;
                        if (state != _dbgLast)
                        {
                            _dbgLast = state;
                            Debug.Log("[TideRoomEntry] " + state);
                        }
                    }
                    catch (Exception de)
                    {
                        Debug.LogWarning("[TideRoomEntry] dbg: " + de.Message);
                    }
                }

                if (!_visible) return;


                bool touch=Input.touchCount==1;
                Touch finger=touch?Input.GetTouch(0):default(Touch);
                if(Input.touchCount>1 || (touch && finger.phase==TouchPhase.Canceled)){
                    _pressing=_dragging=false;
                    return;
                }
                Vector2 mouse=touch?finger.position:(Vector2)Input.mousePosition;
                bool hover = HitEntry(mouse);
                // v3.11.7：入口在所有 UI 之下，只有当指针位置没有被别的可见界面盖住时才算真正悬停/可点。
                // 被窗口压住时：不显示提示、不响应点击/拖动；窗口移开或关闭后入口立刻在原位恢复可交互。
                bool covered = hover && !TopHitIsOurs(mouse);
                bool canHover = hover && !covered;

                // 首次引导提示：只在入口真实可见时倒计时，避免被界面挡住时白白耗完。
                UpdateFirstHint(canHover, now);

                bool downLeft = touch ? finger.phase==TouchPhase.Began : Input.GetMouseButtonDown(0);
                bool downRight = Input.GetMouseButtonDown(1);
                if ((downLeft || downRight) && canHover)
                {
                    _pressing = true;
                    _dragging = false;
                    _dragButton = downRight && !downLeft ? 1 : 0;
                    _pressTime = now;
                    _pressMouse = mouse;
                    _pressNormX = .5f + _root.anchoredPosition.x / CanvasW;
                    _pressNormY = .5f + _root.anchoredPosition.y / CanvasH;
                    _blockedAtPress = false;
                    Vector2 lp;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root.parent as RectTransform, mouse, UiCam, out lp))
                        lp = Vector2.zero;
                    _pressLocal = lp;
                    _hoverStart = -1f;
                    SetTooltip(false);
                    SetHint(false);
                }

                if (_pressing)
                {
                    bool held = touch ? finger.phase!=TouchPhase.Ended : _dragButton == 0 ? Input.GetMouseButton(0) : Input.GetMouseButton(1);
                    if (held)
                    {
                        if (!_dragging)
                        {
                            bool moved = Vector2.Distance(mouse, _pressMouse) > DragThreshold;
                            // 被其它 UI 盖住时不靠纯长按触发拖动（避免和上面的按钮长按冲突），必须真的拖动；
                            // 右键按住可直接进入拖动。
                            bool longPress = now - _pressTime >= LongPressSeconds && (_dragButton == 1 || !_blockedAtPress);
                            if (moved || longPress)
                            {
                                _dragging = true;
                                PlayClick();
                                MarkHintSeen();
                            }
                        }
                        if (_dragging)
                        {
                            Vector2 cur;
                            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_root.parent as RectTransform, mouse, UiCam, out cur))
                            {
                                float dx = (cur.x - _pressLocal.x) / CanvasW;
                                float dy = (cur.y - _pressLocal.y) / CanvasH;
                                _nx = Mathf.Clamp(_pressNormX + dx, 0.045f, 0.955f);
                                _ny = Mathf.Clamp(_pressNormY + dy, 0.085f, 0.915f);
                                ApplyPosition();
                            }
                        }
                    }

                    int upButton = _dragButton == 0 ? 0 : 1;
                    if (!held || (!touch && Input.GetMouseButtonUp(upButton)))
                    {
                        bool wasDrag = _dragging;
                        int btn = _dragButton;
                        bool blocked = _blockedAtPress;
                        _pressing = false;
                        _dragging = false;
                        _dragButton = 0;
                        _blockedAtPress = false;
                        if (wasDrag)
                        {
                            _prefs.entryX = _nx;
                            _prefs.entryY = _ny;
                            SavePrefs();
                            SetTooltip(false);
                        }
                        else if (btn == 0 && !blocked && ComputeCanShow() && HitEntry(mouse) && TopHitIsOurs(mouse))
                        {
                            PlayClick();
                            MarkHintSeen();
                            TideRoomUI.Open();
                        }
                    }
                }
                else if (!downLeft && !downRight)
                {
                    if (canHover)
                    {
                        if (_hoverStart < 0f) _hoverStart = now;
                        if (now - _hoverStart >= 0.12f)
                        {
                            SetTooltip(true);
                            PositionTooltip();
                        }
                    }
                    else
                    {
                        _hoverStart = -1f;
                        SetTooltip(false);
                    }
                }

                // 按压缩放 / 悬停微放大
                float target = _dragging ? 1.09f : (_pressing ? 1.03f : (canHover ? 1.045f : 1f));
                _scale = Mathf.Lerp(_scale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                if (_entryRoot != null) _entryRoot.localScale = new Vector3(_scale * EntryWidthScale, _scale, 1f);
                if (_shadow != null)
                {
                    Color sc = _shadow.color;
                    sc.a = _dragging ? 0.38f : 0.25f;
                    _shadow.color = sc;
                }
                if (_dragging) { SetTooltip(false); SetHint(false); }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room entry update failed: " + e.Message);
            }
        }

        private float _pressNormX;
        private float _pressNormY;

        /// <summary>屏幕坐标是否落在金枪鱼（含少量抓取余量）上。自己算矩形，不依赖 EventSystem 顶层命中，
/// 这样即使被其它 mod 的透明层盖住也还能按住把它拖走。</summary>
        private bool HitEntry(Vector2 mouse)
        {
            if (_entryRoot == null || !_entryRoot.gameObject.activeInHierarchy) return false;
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_entryRoot, mouse, UiCam, out lp)) return false;
            return Mathf.Abs(lp.x) <= EntryW * 0.5f + 10f && Mathf.Abs(lp.y) <= EntryH * 0.5f + 12f;
        }

        /// <summary>v3.11.7：当前指针下最顶层的可见 UI 是否还是我们的入口（= 没有被别的可见界面遮挡）。
        /// 透明射线阻挡层（alpha≈0）不算遮挡；只要上面压着一块可见 UI 图形，就认为入口被自然遮住。</summary>
        private bool TopHitIsOurs(Vector2 mouse)
        {
            if (_root == null || _img == null) return false;
            EventSystem es = EventSystem.current;
            if (es == null) return true;
            try
            {
                PointerEventData ped = new PointerEventData(es);
                ped.position = mouse;
                _rayResults.Clear();
                es.RaycastAll(ped, _rayResults);
                if (_rayResults.Count == 0) return true;
                for (int i = 0; i < _rayResults.Count; i++)
                {
                    GameObject go = _rayResults[i].gameObject;
                    if (go == null) continue;
                    if (go == _img.gameObject || go == _root.gameObject || go.transform.IsChildOf(_root)) return true;
                    Graphic g = go.GetComponent<Graphic>();
                    if (g != null)
                    {
                        if (!g.enabled || g.color.a <= 0.02f) continue;
                        return false;
                    }
                    return false;
                }
                return true;
            }
            catch { return true; }
        }

        private void UpdateFirstHint(bool hover, float now)
        {
            if (_prefs.hintSeen || _hintDismissed || _hintTip == null)
            {
                if (_hintActive) { _hintActive = false; SetHint(false); }
                return;
            }
            if (!_visible || _pressing || _dragging)
            {
                if (_hintActive) SetHint(false);
                if (!_pressing && !_dragging) _hintActive = false;
                return;
            }
            if (!_hintActive)
            {
                _hintActive = true;
                _hintRemaining = 10f;
            }
            _hintRemaining -= Time.unscaledDeltaTime;
            if (_hintRemaining <= 0f)
            {
                MarkHintSeen();
                return;
            }
            SetHint(true);
            PositionHint();
        }

        private void MarkHintSeen()
        {
            _hintDismissed = true;
            _hintActive = false;
            SetHint(false);
            if (!_prefs.hintSeen)
            {
                _prefs.hintSeen = true;
                SavePrefs();
            }
        }

        private void SetHint(bool show)
        {
            if (_hintTip == null) return;
            if (_hintTip.gameObject.activeSelf != show) _hintTip.gameObject.SetActive(show);
            if (show)
            {
                string title = Loc.T("room.entryTipTitle");
                string body = Loc.T("room.entryTip");
                if (_hintTitle != null && _hintTitle.text != title) _hintTitle.text = title;
                if (_hintBody != null && _hintBody.text != body) _hintBody.text = body;
            }
        }

        private void PositionHint()
        {
            if (_hintTip == null || _entryRoot == null) return;
            RectTransform parent = _hintTip.parent as RectTransform;
            if (parent == null) return;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(UiCam, _entryRoot.TransformPoint(Vector3.zero));
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, UiCam, out lp)) return;
            float cw = CanvasW, ch = CanvasH;
            float px = lp.x + cw * 0.5f;
            float py = ch * 0.5f - lp.y;
            float tw = 480f, th = 88f;
            float left = px + EntryW * 0.5f + 16f;
            if (left + tw > cw - 12f) left = px - EntryW * 0.5f - 16f - tw;
            left = Mathf.Clamp(left, 12f, Mathf.Max(12f, cw - tw - 12f));
            float top = Mathf.Clamp(py - th * 0.5f, 12f, Mathf.Max(12f, ch - th - 12f));
            _hintTip.anchoredPosition = new Vector2(left - cw * 0.5f, ch * 0.5f - top);
        }

        private void SetTooltip(bool show)
        {
            if (_tooltip == null) return;
            if (_tooltip.gameObject.activeSelf != show) _tooltip.gameObject.SetActive(show);
            if (show)
            {
                string title = Loc.T("room.entryTitle");
                string hint = Loc.T("room.entryHint");
                if (_tipTitle != null && _tipTitle.text != title) _tipTitle.text = title;
                if (_tipHint != null && _tipHint.text != hint) _tipHint.text = hint;
            }
        }

        private void PositionTooltip()
        {
            if (_tooltip == null || _root == null) return;
            Vector2 lp;
            RectTransform parent = _tooltip.parent as RectTransform;
            if (parent == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Input.mousePosition, UiCam, out lp)) return;
            // 鼠标坐标 → 画布局部坐标（左上原点）
            float cw = CanvasW, ch = CanvasH;
            float px = lp.x + cw * 0.5f;
            float py = ch * 0.5f - lp.y;
            float tw = 420f, th = 90f;
            float left = px + 44f;
            if (left + tw > cw - 12f) left = px - 44f - tw;
            left = Mathf.Clamp(left, 12f, Mathf.Max(12f, cw - tw - 12f));
            float top = py - 46f;
            top = Mathf.Clamp(top, 12f, Mathf.Max(12f, ch - th - 12f));
            _tooltip.anchoredPosition = new Vector2(left - cw * 0.5f, ch * 0.5f - top);
        }

        private static void PlayClick()
        {
            try { if (AudioManager.Instance != null) AudioManager.Instance.Play2("click_vintage"); } catch { }
        }
    }
}