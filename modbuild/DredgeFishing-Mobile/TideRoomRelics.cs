using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.14.0 潮汐收藏室遗物自由摆放：
    /// - 顶部「放入遗物」按钮打开宝箱大格子弹窗（只列出已持有且未摆放的遗物）；
    /// - 房间里的遗物可左键选中（出现缩放/翻转方框）、长按左键拖动、拖四角等比缩放、点方框右上角翻转；
    /// - 右键点击已摆放遗物弹出小确认框，确认后收回背包；
    /// - 位置 / 缩放 / 翻转按遗物种类持久化进 TideRoomState（旧档没有布局数据时落在原固定展位）。
    /// </summary>
    public sealed partial class TideRoomUI
    {
        private const float RelicMinScale = 0.5f;
        private const float RelicMaxScale = 2.4f;
        private const float RelicLongPress = 0.32f;
        private const float RelicRoomLeft = 22f, RelicRoomRight = DesignW - 22f;
        private const float RelicRoomTop = 150f, RelicRoomBottom = DesignH - 16f;
        private const int RelicChestCols = 5;
        private const int RelicChestRows = 2;
        private const int RelicChestPerPage = RelicChestCols * RelicChestRows;
        private const float RelicChestPanelW = 1300f;
        private const float RelicChestPanelH = 975f;

        private Sprite _spChestOpen;

        // 顶部「放入遗物」按钮
        private RectTransform _putRelicRect;
        private Image _putRelicBg;
        private bool _putRelicHover;

        // 选中方框与四角缩放手柄 / 翻转按钮
        private RectTransform _selFrame;
        private readonly RectTransform[] _selHandles = new RectTransform[4];
        private readonly Image[] _selHandleBgs = new Image[4];
        private RectTransform _selFlipRect;
        private Image _selFlipBg;
        private Text _selFlipLabel;
        private string _selectedRelicKind;

        // 长按拖动 / 缩放状态
        private bool _relicPressing;
        private string _relicPressKind;
        private float _relicPressTime;
        private Vector2 _relicPressDesign;
        private float _relicPressCx, _relicPressCy;
        private bool _relicDragging;

        private bool _relicResizing;
        private string _relicResizeKind;
        private int _relicResizeCorner;
        private float _relicResizeFixedX, _relicResizeFixedY;
        private float _relicResizeDirX, _relicResizeDirY;

        // 宝箱弹窗
        private bool _relicChestOpen;
        private RectTransform _relicChestRoot;
        private int _relicChestPage;
        private readonly List<RelicCellView> _relicCells = new List<RelicCellView>();

        private sealed class RelicCellView
        {
            public string Kind;
            public RectTransform Rect;
            public Image Hover;
        }

        // 右键收回确认框
        private RectTransform _confirmRoot;
        private string _confirmKind;
        private readonly List<HitButton> _confirmButtons = new List<HitButton>();

        // ------------------------------------------------------------------ build

        private void BuildRelicSelectionFrame()
        {
            _selFrame = Node(_roomRoot, "RelicSelectionFrame", 1024f, 576f, 120f, 120f);
            Image outline = _selFrame.gameObject.AddComponent<Image>();
            outline.sprite = _spSlotHl;
            outline.type = Image.Type.Sliced;
            outline.color = new Color(1f, 0.93f, 0.70f, 1f);
            outline.raycastTarget = false;

            // 四角手柄：TL / TR / BL / BR + 左上、右上、左下、右下
            Vector2[] anchors =
            {
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f)
            };
            string[] names = { "HandleTL", "HandleTR", "HandleBL", "HandleBR" };
            for (int i = 0; i < 4; i++)
            {
                RectTransform h = Node(_selFrame, names[i], DesignW * 0.5f, DesignH * 0.5f, 26f, 26f);
                h.anchorMin = h.anchorMax = anchors[i];
                h.pivot = new Vector2(0.5f, 0.5f);
                h.anchoredPosition = Vector2.zero;
                Image hb = h.gameObject.AddComponent<Image>();
                hb.sprite = _spBtn;
                hb.type = Image.Type.Sliced;
                hb.color = new Color(1f, 0.97f, 0.88f, 1f);
                hb.raycastTarget = false;
                _selHandles[i] = h;
                _selHandleBgs[i] = hb;
            }

            // 翻转按钮：贴在选中方框右上角上方（不遮挡遗物本体；靠近顶栏时向下留出安全区）
            _selFlipRect = Node(_selFrame, "FlipButton", DesignW * 0.5f, DesignH * 0.5f, 84f, 34f);
            _selFlipRect.anchorMin = _selFlipRect.anchorMax = new Vector2(1f, 1f);
            _selFlipRect.pivot = new Vector2(1f, 0f);
            _selFlipRect.anchoredPosition = new Vector2(0f, 4f);
            _selFlipBg = _selFlipRect.gameObject.AddComponent<Image>();
            _selFlipBg.sprite = _spBtn;
            _selFlipBg.type = Image.Type.Sliced;
            _selFlipBg.color = Color.white;
            _selFlipBg.raycastTarget = false;
            _selFlipLabel = MakeText(_selFlipRect, "T", Loc.T("room.relic.flip"), 0f, 0f, 78f, 28f, 18,
                new Color(1f, 0.95f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            MakeBestFit(_selFlipLabel, 11, 18);

            _selFrame.gameObject.SetActive(false);
        }

        private void BuildPutRelicButton()
        {
            _putRelicRect = Node(_roomRoot, "PutRelicButton", 516f, 61f, 238f, 52f);
            _putRelicBg = _putRelicRect.gameObject.AddComponent<Image>();
            _putRelicBg.sprite = _spBtn;
            _putRelicBg.type = Image.Type.Sliced;
            _putRelicBg.raycastTarget = false;
            Text label = MakeText(_putRelicRect, "T", Loc.T("room.putRelic"), 0f, 0f, 228f, 40f, 25,
                new Color(1f, 0.95f, 0.84f, 1f), TextAnchor.MiddleCenter, true, true);
            AddShadow(label, new Color(0f, 0f, 0f, 0.8f), new Vector2(2f, -2f));
            MakeBestFit(label, 15, 25);
        }

        private void UpdatePutRelicHover(Vector2 mouse)
        {
            bool hover = _putRelicRect != null && RectTransformUtility.RectangleContainsScreenPoint(_putRelicRect, mouse, null);
            if (hover != _putRelicHover && _putRelicBg != null)
            {
                _putRelicHover = hover;
                _putRelicBg.sprite = hover ? _spBtnHover : _spBtn;
            }
        }

        // ------------------------------------------------------------------ slot layout

        private SlotView FindRelicSlot(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i] != null && _slots[i].Spec != null && _slots[i].Spec.Kind == kind) return _slots[i];
            }
            return null;
        }

        private void ApplyRelicSlotLayout(SlotView v)
        {
            if (v == null || v.Spec == null) return;
            float w = v.Spec.W * v.Scale;
            float h = v.Spec.H * v.Scale;
            Vector2 pos = new Vector2(v.Cx - DesignW * 0.5f, DesignH * 0.5f - v.Cy);

            if (v.Img != null)
            {
                RectTransform rt = v.Img.rectTransform;
                rt.anchoredPosition = pos;
                rt.sizeDelta = new Vector2(w, h);
                rt.localScale = new Vector3(v.Flip ? -1f : 1f, 1f, 1f);
            }
            if (v.Shadow != null)
            {
                RectTransform rt = v.Shadow.rectTransform;
                if (v.Spec.WallHung)
                {
                    rt.anchoredPosition = pos + new Vector2(4f * v.Scale, -5f * v.Scale);
                    rt.sizeDelta = new Vector2(w, h);
                    rt.localScale = new Vector3(v.Flip ? -1f : 1f, 1f, 1f);
                }
                else
                {
                    float sw = w * 0.96f;
                    float sh = Mathf.Max(14f * Mathf.Max(0.75f, v.Scale), h * 0.20f);
                    float baseY = v.Cy + h * 0.5f - 2f * v.Scale;
                    float shadowCy = baseY - sh * 0.36f;
                    rt.anchoredPosition = new Vector2(v.Cx - DesignW * 0.5f, DesignH * 0.5f - shadowCy);
                    rt.sizeDelta = new Vector2(sw, sh);
                    rt.localScale = Vector3.one;
                }
            }
            if (v.Hit != null)
            {
                RectTransform rt = v.Hit;
                rt.anchoredPosition = pos;
                rt.sizeDelta = new Vector2(v.Spec.HitW * v.Scale, v.Spec.HitH * v.Scale);
            }
        }

        private static void ClampRelicCenter(SlotView v)
        {
            if (v == null || v.Spec == null) return;
            float w = v.Spec.W * v.Scale;
            float h = v.Spec.H * v.Scale;
            float minX = RelicRoomLeft + w * 0.5f;
            float maxX = RelicRoomRight - w * 0.5f;
            float minY = RelicRoomTop + h * 0.5f;
            float maxY = RelicRoomBottom - h * 0.5f;
            if (maxX < minX) { minX = maxX = DesignW * 0.5f; }
            if (maxY < minY) { minY = maxY = DesignH * 0.5f; }
            v.Cx = Mathf.Clamp(v.Cx, minX, maxX);
            v.Cy = Mathf.Clamp(v.Cy, minY, maxY);
        }

        private void PersistRelicLayout(SlotView v)
        {
            if (v == null || v.Spec == null) return;
            TideRoomState.SetRelicLayout(v.Spec.Kind, v.Cx, v.Cy, v.Scale, v.Flip);
            RequestRoomAutosave();
        }

        // ------------------------------------------------------------------ selection frame / input

        private void SelectRelic(SlotView v)
        {
            if (v == null) return;
            _selectedRelicKind = v.Spec.Kind;
            UpdateRelicFrameGeometry();
            UpdateRoomHoverClear();
        }

        private void ClearRelicSelection()
        {
            _selectedRelicKind = null;
            _relicPressing = false;
            _relicDragging = false;
            _relicResizing = false;
            if (_selFrame != null) _selFrame.gameObject.SetActive(false);
            for (int i = 0; i < _selHandleBgs.Length; i++)
                if (_selHandleBgs[i] != null) _selHandleBgs[i].sprite = _spBtn;
            if (_selFlipBg != null) _selFlipBg.sprite = _spBtn;
        }

        private void UpdateRelicFrameGeometry()
        {
            if (_selFrame == null) return;
            SlotView v = FindRelicSlot(_selectedRelicKind);
            if (v == null || !TideRoomState.IsPlaced(v.Spec.Kind))
            {
                if (_selFrame.gameObject.activeSelf) _selFrame.gameObject.SetActive(false);
                _selectedRelicKind = null;
                return;
            }
            float w = v.Spec.W * v.Scale + 16f;
            float h = v.Spec.H * v.Scale + 16f;
            _selFrame.sizeDelta = new Vector2(w, h);
            _selFrame.anchoredPosition = new Vector2(v.Cx - DesignW * 0.5f, DesignH * 0.5f - v.Cy);
            if (!_selFrame.gameObject.activeSelf) _selFrame.gameObject.SetActive(true);
        }

        private bool UpdateRelicFrameHover(Vector2 mouse, out int handleHover, out bool flipHover)
        {
            handleHover = -1;
            flipHover = false;
            if (_selFrame == null || !_selFrame.gameObject.activeSelf) return false;
            for (int i = 0; i < 4; i++)
            {
                bool h = _selHandles[i] != null && RectTransformUtility.RectangleContainsScreenPoint(_selHandles[i], mouse, null);
                if (_selHandleBgs[i] != null) _selHandleBgs[i].sprite = h ? _spBtnHover : _spBtn;
                if (h) handleHover = i;
            }
            flipHover = _selFlipRect != null && RectTransformUtility.RectangleContainsScreenPoint(_selFlipRect, mouse, null);
            if (_selFlipBg != null) _selFlipBg.sprite = flipHover ? _spBtnHover : _spBtn;
            return handleHover >= 0 || flipHover;
        }

        private void UpdateRoomHoverClear()
        {
            if (_tooltipRoot != null && _tooltipRoot.gameObject.activeSelf) _tooltipRoot.gameObject.SetActive(false);
            if (_slotHl != null && _slotHl.gameObject.activeSelf) _slotHl.gameObject.SetActive(false);
        }

        private static Vector2 ScreenToRoomDesign(Vector2 mouse)
        {
            // 转换到 2048×1152 的左上原点设计坐标
            float x = mouse.x / Mathf.Max(1f, Screen.width) * DesignW;
            float y = (1f - mouse.y / Mathf.Max(1f, Screen.height)) * DesignH;
            return new Vector2(x, y);
        }

        private Vector2 ScreenToRoomDesignExact(Vector2 mouse)
        {
            Vector2 lp;
            if (_roomRoot != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(_roomRoot, mouse, null, out lp))
                return new Vector2(lp.x + DesignW * 0.5f, DesignH * 0.5f - lp.y);
            return ScreenToRoomDesign(mouse);
        }

        private SlotView FindPlacedRelicAt(Vector2 mouse)
        {
            // 后建的在上层，重叠时优先选中最上面的那件
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                SlotView v = _slots[i];
                if (v == null || v.Hit == null || !v.Hit.gameObject.activeSelf) continue;
                if (!TideRoomState.IsPlaced(v.Spec.Kind)) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(v.Hit, mouse, null)) return v;
            }
            return null;
        }

        private void BeginRelicPress(SlotView v, Vector2 mouse, float now)
        {
            if (v == null) return;
            SelectRelic(v);
            _relicPressing = true;
            _relicDragging = false;
            _relicPressKind = v.Spec.Kind;
            _relicPressTime = now;
            _relicPressDesign = ScreenToRoomDesignExact(mouse);
            _relicPressCx = v.Cx;
            _relicPressCy = v.Cy;
            _putRelicHover = false;
            UpdateRoomHoverClear();
        }

        private void FlipSelectedRelic()
        {
            SlotView v = FindRelicSlot(_selectedRelicKind);
            if (v == null || !TideRoomState.IsPlaced(v.Spec.Kind)) return;
            v.Flip = !v.Flip;
            ApplyRelicSlotLayout(v);
            UpdateRelicFrameGeometry();
            PersistRelicLayout(v);
            PlayClick();
        }

        private void BeginRelicResize(int corner, Vector2 mouse)
        {
            SlotView v = FindRelicSlot(_selectedRelicKind);
            if (v == null) return;
            // corner: 0=TL, 1=TR, 2=BL, 3=BR
            float halfW = v.Spec.W * v.Scale * 0.5f;
            float halfH = v.Spec.H * v.Scale * 0.5f;
            float left = v.Cx - halfW, right = v.Cx + halfW;
            float top = v.Cy - halfH, bottom = v.Cy + halfH;
            float dirX = (corner == 1 || corner == 3) ? 1f : -1f; // dragged corner relative to fixed
            float dirY = (corner == 2 || corner == 3) ? 1f : -1f;
            _relicResizeFixedX = dirX > 0 ? left : right;
            _relicResizeFixedY = dirY > 0 ? top : bottom;
            _relicResizeDirX = dirX;
            _relicResizeDirY = dirY;
            _relicResizeCorner = corner;
            _relicResizeKind = v.Spec.Kind;
            _relicResizing = true;
            UpdateRoomHoverClear();
        }

        /// <summary>每帧处理长按拖动 / 持续缩放 / 松开保存；只要当前有按下或缩放状态就返回 true 拦截其它输入。</summary>
        private bool HandleRelicDragOrResize(Vector2 mouse, bool held, bool up, float now)
        {
            if (_relicResizing)
            {
                SlotView v = FindRelicSlot(_relicResizeKind);
                if (v == null || !TideRoomState.IsPlaced(v.Spec.Kind))
                {
                    _relicResizing = false;
                    return true;
                }
                if (held && !up)
                {
                    Vector2 cur = ScreenToRoomDesignExact(mouse);
                    float vx = cur.x - _relicResizeFixedX;
                    float vy = cur.y - _relicResizeFixedY;
                    float ux = _relicResizeDirX * v.Spec.W;
                    float uy = _relicResizeDirY * v.Spec.H;
                    float denom = ux * ux + uy * uy;
                    float s = denom > 0.001f ? (vx * ux + vy * uy) / denom : v.Scale;
                    // 让被拖的角不越过房间边界（固定角不动）
                    float maxByRoom = RelicMaxScale;
                    if (_relicResizeDirX > 0f)
                        maxByRoom = Mathf.Min(maxByRoom, (RelicRoomRight - _relicResizeFixedX) / Mathf.Max(1f, v.Spec.W));
                    else
                        maxByRoom = Mathf.Min(maxByRoom, (_relicResizeFixedX - RelicRoomLeft) / Mathf.Max(1f, v.Spec.W));
                    if (_relicResizeDirY > 0f)
                        maxByRoom = Mathf.Min(maxByRoom, (RelicRoomBottom - _relicResizeFixedY) / Mathf.Max(1f, v.Spec.H));
                    else
                        maxByRoom = Mathf.Min(maxByRoom, (_relicResizeFixedY - RelicRoomTop) / Mathf.Max(1f, v.Spec.H));
                    float minScale = Mathf.Min(RelicMinScale, maxByRoom);
                    s = Mathf.Clamp(s, minScale, Mathf.Max(minScale, maxByRoom));
                    v.Scale = s;
                    v.Cx = _relicResizeFixedX + _relicResizeDirX * v.Spec.W * s * 0.5f;
                    v.Cy = _relicResizeFixedY + _relicResizeDirY * v.Spec.H * s * 0.5f;
                    ClampRelicCenter(v);
                    ApplyRelicSlotLayout(v);
                    UpdateRelicFrameGeometry();
                    return true;
                }
                _relicResizing = false;
                PersistRelicLayout(v);
                return true;
            }

            if (_relicPressing)
            {
                SlotView v = FindRelicSlot(_relicPressKind);
                if (v == null || !TideRoomState.IsPlaced(v.Spec.Kind))
                {
                    _relicPressing = false;
                    _relicDragging = false;
                    return true;
                }
                if (held && !up)
                {
                    if (!_relicDragging && now - _relicPressTime >= RelicLongPress)
                    {
                        _relicDragging = true;
                        UpdateRoomHoverClear();
                    }
                    if (_relicDragging)
                    {
                        Vector2 cur = ScreenToRoomDesignExact(mouse);
                        v.Cx = _relicPressCx + (cur.x - _relicPressDesign.x);
                        v.Cy = _relicPressCy + (cur.y - _relicPressDesign.y);
                        ClampRelicCenter(v);
                        ApplyRelicSlotLayout(v);
                        UpdateRelicFrameGeometry();
                    }
                    return true;
                }
                bool wasDrag = _relicDragging;
                _relicPressing = false;
                _relicDragging = false;
                if (wasDrag) PersistRelicLayout(v);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ chest modal

        private void OpenRelicChest()
        {
            ClearRelicSelection();
            CloseRetrieveConfirm();
            if (_tooltipRoot != null) _tooltipRoot.gameObject.SetActive(false);
            if (_slotHl != null) _slotHl.gameObject.SetActive(false);
            _relicChestOpen = true;
            _modalOpen = true;
            _relicChestPage = 0;
            BuildRelicChestModal();
        }

        private void CloseRelicChestModal()
        {
            _relicChestOpen = false;
            _modalOpen = false;
            _modalButtons.Clear();
            _relicCells.Clear();
            if (_relicChestRoot != null)
            {
                try { Destroy(_relicChestRoot.gameObject); } catch { }
            }
            _relicChestRoot = null;
            RefreshRelicViews();
            RefreshStatus();
        }

        private static List<TreasureDef> CollectPlaceableRelics()
        {
            List<TreasureDef> list = new List<TreasureDef>();
            for (int i = 0; i < SpecialTreasures.All.Length; i++)
            {
                TreasureDef def = SpecialTreasures.All[i];
                if (def == null) continue;
                if (TideRoomState.IsPlaced(def.Kind)) continue;
                if (!TideRoomState.OwnsTreasure(def.Kind)) continue;
                list.Add(def);
            }
            return list;
        }

        private void BuildRelicChestModal()
        {
            if (_relicChestRoot != null) { try { Destroy(_relicChestRoot.gameObject); } catch { } }
            _modalButtons.Clear();
            _relicCells.Clear();

            List<TreasureDef> available = CollectPlaceableRelics();
            int pages = Mathf.Max(1, (available.Count + RelicChestPerPage - 1) / RelicChestPerPage);
            _relicChestPage = Mathf.Clamp(_relicChestPage, 0, pages - 1);

            _relicChestRoot = Node(_roomRoot, "RelicChestModal", 1024f, 576f, DesignW, DesignH);
            _relicChestRoot.SetAsLastSibling();

            Image dim = MakeImage(_relicChestRoot, "Dim", 1024f, 576f, DesignW, DesignH, null, new Color(0f, 0f, 0f, 0.66f));
            dim.raycastTarget = true;

            // 标题牌 + 关闭按钮（放在宝箱上方，不遮挡箱盖宝石）
            Image titleBg = MakeImage(_relicChestRoot, "TitleBg", 1024f, 46f, 560f, 54f, _spPanel, Color.white);
            titleBg.type = Image.Type.Sliced;
            Text title = MakeText(_relicChestRoot, "Title", Loc.T("room.putRelicTitle", available.Count),
                1024f, 45f, 520f, 42f, 30, new Color(1f, 0.92f, 0.72f, 1f), TextAnchor.MiddleCenter, true);
            AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(2f, -2f));

            RectTransform closeRt = Node(_relicChestRoot, "Close", 1354f, 46f, 52f, 52f);
            Image closeBg = closeRt.gameObject.AddComponent<Image>();
            closeBg.sprite = _spBtn; closeBg.type = Image.Type.Sliced; closeBg.raycastTarget = false;
            Text closeT = MakeText(closeRt, "X", "×", 0f, 1f, 48f, 44f, 34, new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            AddHitButton(closeRt, closeBg, _spBtn, _spBtnHover, closeT, () => { PlayClick(); CloseRelicChestModal(); });

            // 临时恢复用户确认的原版大型遗物宝箱，使用现有高清原画。
            if (_spChestOpen == null || _spChestOpen.texture == null)
                _spChestOpen = DredgeFishingMod.LoadUiSprite("room_chest_open.png");
            if (_spChestOpen != null)
            {
                Image chest = MakeImage(_relicChestRoot, "ChestBg", 1024f, 576f, RelicChestPanelW, RelicChestPanelH, _spChestOpen, Color.white);
                chest.preserveAspect = true;
            }
            else
            {
                Image fallback = MakeImage(_relicChestRoot, "ChestBg", 1024f, 576f, RelicChestPanelW, RelicChestPanelH, _spPanel, Color.white);
                fallback.type = Image.Type.Sliced;
            }

            // 宝箱内腔的大格子区域（5 列 × 2 行 = 每页 10 个）
            float panelLeft = 1024f - RelicChestPanelW * 0.5f;
            float panelTop = 576f - RelicChestPanelH * 0.5f;
            float gridX0 = panelLeft + RelicChestPanelW * 0.175f;
            float gridY0 = panelTop + RelicChestPanelH * 0.395f;
            float gridW = RelicChestPanelW * 0.65f;
            float gridH = RelicChestPanelH * 0.255f;
            float gapX = 12f, gapY = 10f;
            float cellW = (gridW - gapX * (RelicChestCols - 1)) / RelicChestCols;
            float cellH = (gridH - gapY * (RelicChestRows - 1)) / RelicChestRows;

            if (available.Count == 0)
            {
                Image emptyBg = MakeImage(_relicChestRoot, "EmptyBg", 1024f, gridY0 + gridH * 0.5f, 700f, 86f, _spPanelDark, Color.white);
                emptyBg.type = Image.Type.Sliced;
                MakeText(_relicChestRoot, "Empty", Loc.T("room.chestEmpty"), 1024f, gridY0 + gridH * 0.5f,
                    660f, 50f, 27, new Color(0.82f, 0.88f, 0.95f, 1f), TextAnchor.MiddleCenter, false);
            }
            else
            {
                int start = _relicChestPage * RelicChestPerPage;
                for (int i = 0; i < RelicChestPerPage; i++)
                {
                    int idx = start + i;
                    if (idx >= available.Count) break;
                    int col = i % RelicChestCols;
                    int row = i / RelicChestCols;
                    float cx = gridX0 + cellW * 0.5f + col * (cellW + gapX);
                    float cy = gridY0 + cellH * 0.5f + row * (cellH + gapY);
                    BuildRelicChestCell(available[idx], cx, cy, cellW, cellH);
                }
            }

            if (pages > 1)
            {
                RectTransform prev = Node(_relicChestRoot, "Prev", 838f, 1092f, 160f, 42f);
                Image prevBg = prev.gameObject.AddComponent<Image>();
                prevBg.sprite = _relicChestPage > 0 ? _spBtn : _spBtnDisabled; prevBg.type = Image.Type.Sliced; prevBg.raycastTarget = false;
                Text prevT = MakeText(prev, "T", Loc.T("room.prevPage"), 0f, 0f, 152f, 34f, 21,
                    _relicChestPage > 0 ? new Color(1f, 0.94f, 0.82f, 1f) : new Color(0.52f, 0.56f, 0.62f, 1f), TextAnchor.MiddleCenter, false, true);
                HitButton pb = AddHitButton(prev, prevBg, _spBtn, _spBtnHover, prevT, () =>
                {
                    if (_relicChestPage > 0) { PlayClick(); _relicChestPage--; BuildRelicChestModal(); }
                });
                pb.Enabled = _relicChestPage > 0;

                RectTransform next = Node(_relicChestRoot, "Next", 1210f, 1092f, 160f, 42f);
                Image nextBg = next.gameObject.AddComponent<Image>();
                nextBg.sprite = _relicChestPage < pages - 1 ? _spBtn : _spBtnDisabled; nextBg.type = Image.Type.Sliced; nextBg.raycastTarget = false;
                Text nextT = MakeText(next, "T", Loc.T("room.nextPage"), 0f, 0f, 152f, 34f, 21,
                    _relicChestPage < pages - 1 ? new Color(1f, 0.94f, 0.82f, 1f) : new Color(0.52f, 0.56f, 0.62f, 1f), TextAnchor.MiddleCenter, false, true);
                HitButton nb = AddHitButton(next, nextBg, _spBtn, _spBtnHover, nextT, () =>
                {
                    if (_relicChestPage < pages - 1) { PlayClick(); _relicChestPage++; BuildRelicChestModal(); }
                });
                nb.Enabled = _relicChestPage < pages - 1;

                MakeText(_relicChestRoot, "Page", Loc.T("room.page", _relicChestPage + 1, pages),
                    1024f, 1092f, 180f, 36f, 22, new Color(0.92f, 0.94f, 0.98f, 1f), TextAnchor.MiddleCenter, false);
            }
        }

        private void BuildRelicChestCell(TreasureDef def, float cx, float cy, float w, float h)
        {
            RectTransform cell = Node(_relicChestRoot, "RelicCell_" + def.Kind, cx, cy, w, h);
            Image bg = cell.gameObject.AddComponent<Image>();
            bg.sprite = _spRow;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.20f, 0.26f, 0.34f, 0.94f);
            bg.raycastTarget = false;

            Sprite icon = SpecialTreasures.Icon(def);
            if (icon != null)
            {
                float aspect = icon.rect.height > 0.1f ? icon.rect.width / icon.rect.height : 1f;
                float ih = h - 46f;
                float iw = ih * aspect;
                if (iw > w - 26f) { iw = w - 26f; ih = iw / Mathf.Max(0.2f, aspect); }
                Image ic = MakeImage(cell, "Icon", DesignW * 0.5f, DesignH * 0.5f, iw, ih, icon, Color.white);
                ic.preserveAspect = true;
                ic.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            }

            Text name = MakeText(cell, "Name", def.Name, 0f, 0f, w - 12f, 26f, 18,
                new Color(1f, 0.95f, 0.84f, 1f), TextAnchor.MiddleCenter, true, true);
            name.rectTransform.anchoredPosition = new Vector2(0f, -h * 0.5f + 18f);
            AddShadow(name, new Color(0f, 0f, 0f, 0.8f), new Vector2(1.5f, -1.5f));
            MakeBestFit(name, 12, 18);

            Image hover = MakeImage(cell, "Hover", DesignW * 0.5f, DesignH * 0.5f, w + 4f, h + 4f, _spSlotHl, Color.white);
            hover.type = Image.Type.Sliced;
            hover.rectTransform.anchoredPosition = Vector2.zero;
            hover.gameObject.SetActive(false);

            RelicCellView cv = new RelicCellView();
            cv.Kind = def.Kind;
            cv.Rect = cell;
            cv.Hover = hover;
            _relicCells.Add(cv);
        }

        private void UpdateRelicChestModal(Vector2 mouse, bool down)
        {
            bool anyHover = false;
            for (int i = 0; i < _modalButtons.Count; i++)
            {
                HitButton b = _modalButtons[i];
                bool hover = b.Enabled && b.Rect != null && RectTransformUtility.RectangleContainsScreenPoint(b.Rect, mouse, null);
                if (hover != b.Hover)
                {
                    b.Hover = hover;
                    if (b.Bg != null)
                    {
                        if (!b.Enabled) b.Bg.sprite = _spBtnDisabled;
                        else b.Bg.sprite = hover ? b.HoverSprite : b.NormalSprite;
                    }
                    if (b.Label != null)
                    {
                        if (!b.Enabled) b.Label.color = new Color(0.52f, 0.56f, 0.62f, 1f);
                        else b.Label.color = hover ? b.LabelHover : b.LabelNormal;
                    }
                }
                if (hover) anyHover = true;
            }

            int hoverCell = -1;
            for (int i = 0; i < _relicCells.Count; i++)
            {
                RelicCellView c = _relicCells[i];
                bool h = c.Rect != null && RectTransformUtility.RectangleContainsScreenPoint(c.Rect, mouse, null);
                if (c.Hover != null && c.Hover.gameObject.activeSelf != h) c.Hover.gameObject.SetActive(h);
                if (h) { hoverCell = i; anyHover = true; }
            }

            if (down)
            {
                for (int i = 0; i < _modalButtons.Count; i++)
                {
                    HitButton b = _modalButtons[i];
                    if (b.Enabled && b.Hover && b.Click != null)
                    {
                        b.Click();
                        return;
                    }
                }
                if (hoverCell >= 0)
                {
                    PlaceRelicFromChest(_relicCells[hoverCell].Kind);
                    return;
                }
                float panelLeft = 1024f - RelicChestPanelW * 0.5f;
                float panelTop = 576f - RelicChestPanelH * 0.5f;
                Vector2 dm = ScreenToRoomDesignExact(mouse);
                bool inPanel = dm.x >= panelLeft && dm.x <= panelLeft + RelicChestPanelW
                    && dm.y >= panelTop && dm.y <= panelTop + RelicChestPanelH;
                if (!anyHover && !inPanel)
                {
                    PlayClick();
                    CloseRelicChestModal();
                }
            }
        }

        private void PlaceRelicFromChest(string kind)
        {
            TreasureDef def = SpecialTreasures.Find(kind);
            if (def == null) return;
            string reason;
            if (TideRoomState.TryPlaceTreasure(kind, out reason))
            {
                PlayClick();
                string effect = Loc.T("room.effect." + kind);
                CloseRelicChestModal();
                ShowToast(Loc.T("room.toast.placed", def.Name, effect));
                RequestRoomAutosave();
            }
            else
            {
                if (reason == "bagFull") ShowToast(Loc.T("room.toast.bagFull"));
                BuildRelicChestModal();
            }
        }

        // ------------------------------------------------------------------ retrieve confirm

        private void OpenRetrieveConfirm(string kind)
        {
            TreasureDef def = SpecialTreasures.Find(kind);
            if (def == null || !TideRoomState.IsPlaced(kind)) return;
            CloseRetrieveConfirm();
            SlotView v = FindRelicSlot(kind);
            if (v != null) SelectRelic(v);
            _confirmKind = kind;

            _confirmRoot = Node(_roomRoot, "RetrieveConfirm", 1024f, 576f, DesignW, DesignH);
            _confirmRoot.SetAsLastSibling();
            Image dim = MakeImage(_confirmRoot, "Dim", 1024f, 576f, DesignW, DesignH, null, new Color(0f, 0f, 0f, 0.38f));
            dim.raycastTarget = true;

            RectTransform panel = Node(_confirmRoot, "Panel", 1024f, 576f, 560f, 236f);
            Image pbg = panel.gameObject.AddComponent<Image>();
            pbg.sprite = _spPanel; pbg.type = Image.Type.Sliced; pbg.raycastTarget = false;

            Text title = MakeText(panel, "Title", Loc.T("room.confirm.title"), 0f, 0f, 500f, 40f, 28,
                new Color(1f, 0.90f, 0.68f, 1f), TextAnchor.MiddleCenter, true, true);
            title.rectTransform.anchoredPosition = new Vector2(0f, 70f);
            AddShadow(title, new Color(0f, 0f, 0f, 0.8f), new Vector2(2f, -2f));

            Text body = MakeText(panel, "Body", Loc.T("room.confirm.retrieve", def.Name), 0f, 0f, 480f, 70f, 22,
                new Color(0.93f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter, false, true);
            body.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            MakeBestFit(body, 15, 22);

            RectTransform yes = Node(panel, "Yes", 0f, 0f, 168f, 48f);
            yes.anchoredPosition = new Vector2(-98f, -72f);
            Image yesBg = yes.gameObject.AddComponent<Image>();
            yesBg.sprite = _spBtn; yesBg.type = Image.Type.Sliced; yesBg.raycastTarget = false;
            Text yesT = MakeText(yes, "T", Loc.T("room.confirm.yes"), 0f, 0f, 158f, 36f, 22,
                new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            AddConfirmButton(yes, yesBg, yesT, () =>
            {
                string target = _confirmKind;
                CloseRetrieveConfirm();
                if (!string.IsNullOrEmpty(target)) ConfirmRetrieveRelic(target);
            });

            RectTransform no = Node(panel, "No", 0f, 0f, 168f, 48f);
            no.anchoredPosition = new Vector2(98f, -72f);
            Image noBg = no.gameObject.AddComponent<Image>();
            noBg.sprite = _spBtn; noBg.type = Image.Type.Sliced; noBg.raycastTarget = false;
            Text noT = MakeText(no, "T", Loc.T("room.confirm.no"), 0f, 0f, 158f, 36f, 22,
                new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            AddConfirmButton(no, noBg, noT, () => { PlayClick(); CloseRetrieveConfirm(); });
        }

        private void AddConfirmButton(RectTransform rt, Image bg, Text label, Action click)
        {
            HitButton b = new HitButton();
            b.Rect = rt;
            b.Bg = bg;
            b.NormalSprite = _spBtn;
            b.HoverSprite = _spBtnHover;
            b.Label = label;
            b.LabelNormal = label.color;
            b.LabelHover = new Color(1f, 0.94f, 0.76f, 1f);
            b.Click = click;
            _confirmButtons.Add(b);
        }

        private void UpdateRetrieveConfirm(Vector2 mouse, bool down)
        {
            bool anyHover = false;
            for (int i = 0; i < _confirmButtons.Count; i++)
            {
                HitButton b = _confirmButtons[i];
                bool hover = b.Rect != null && RectTransformUtility.RectangleContainsScreenPoint(b.Rect, mouse, null);
                if (hover != b.Hover)
                {
                    b.Hover = hover;
                    if (b.Bg != null) b.Bg.sprite = hover ? b.HoverSprite : b.NormalSprite;
                    if (b.Label != null) b.Label.color = hover ? b.LabelHover : b.LabelNormal;
                }
                if (hover) anyHover = true;
            }
            if (down)
            {
                for (int i = 0; i < _confirmButtons.Count; i++)
                {
                    HitButton b = _confirmButtons[i];
                    if (b.Hover && b.Click != null)
                    {
                        b.Click();
                        return;
                    }
                }
                if (!anyHover)
                {
                    // 点击框外视为取消，防止误触
                    PlayClick();
                    CloseRetrieveConfirm();
                }
            }
        }

        private void CloseRetrieveConfirm()
        {
            _confirmButtons.Clear();
            _confirmKind = null;
            if (_confirmRoot != null)
            {
                try { Destroy(_confirmRoot.gameObject); } catch { }
            }
            _confirmRoot = null;
        }

        private void ConfirmRetrieveRelic(string kind)
        {
            TreasureDef def = SpecialTreasures.Find(kind);
            string reason;
            if (TideRoomState.TryRetrieveTreasure(kind, out reason))
            {
                PlayClick();
                ClearRelicSelection();
                RefreshRelicViews();
                RefreshStatus();
                ShowToast(Loc.T("room.toast.retrieved", def != null ? def.Name : kind));
                RequestRoomAutosave();
            }
            else if (reason == "bagFull")
            {
                ShowToast(Loc.T("room.toast.bagFull"));
            }
        }
    }
}