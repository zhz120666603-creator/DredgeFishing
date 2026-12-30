using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.4：把银河钓场的 CustomUI 窗口锁在屏幕范围内。
    /// 原因：原版 UIDragHandler 的 ClampToWindow 允许窗口拖到只剩 25% 可见（3/4 出屏），
    /// 标题栏一旦被拖出屏幕就再也拖不回来；其它窗口布局 / 拖拽 mod 也可能把这块面板挪到奇怪的位置。
    /// 这个组件在窗口打开时把它放回默认位置（中心 + (620, 260)，与原版 MapUIManager.panelPosition 一致），
    /// 并在之后每帧把整块面板限制在视口内（含被其它 mod 改位置的情况）。
    /// </summary>
    public sealed class GalaxyPanelGuard : MonoBehaviour
    {
        private const float OffsetX = 620f;
        private const float OffsetY = 260f;
        private const float Margin = 8f;

        private static readonly Vector3[] ParentCorners = new Vector3[4];
        private static readonly Vector3[] SelfCorners = new Vector3[4];

        private RectTransform _rt;
        private RectTransform _parent;
        private bool _placed;
        private float _nextClamp;
        private float _nextPlaceAttempt;

        private void LateUpdate()
        {
            try
            {
                if (_rt == null)
                {
                    _rt = transform as RectTransform;
                    _parent = _rt != null ? _rt.parent as RectTransform : null;
                }
                if (_rt == null || _parent == null) return;

                if (!_placed)
                {
                    float now = Time.unscaledTime;
                    if (now < _nextPlaceAttempt) return;
                    _nextPlaceAttempt = now + 0.05f;
                    PlaceHome();
                    return;
                }

                if (Time.unscaledTime < _nextClamp) return;
                _nextClamp = Time.unscaledTime + 0.05f;
                ClampInside();
            }
            catch { }
        }

        /// <summary>首次显示：把窗口中心放到原版默认位置（画布中心右上 (620,260)），并确保完整在屏内。</summary>
        private void PlaceHome()
        {
            if (_rt.rect.width < 10f || _rt.rect.height < 10f) return;
            if (_parent.rect.width < 10f || _parent.rect.height < 10f) return;

            _placed = true;

            Vector3 centerWorld = _rt.TransformPoint(_rt.rect.center);
            Vector3 centerLocal = _parent.InverseTransformPoint(centerWorld);
            Rect pr = _parent.rect;
            float halfW = _rt.rect.width * 0.5f;
            float halfH = _rt.rect.height * 0.5f;

            float targetX = pr.center.x + OffsetX;
            float targetY = pr.center.y + OffsetY;
            // 面板比画布还大时优先保证左/上边可见。
            float minX = pr.xMin + halfW + Margin;
            float maxX = pr.xMax - halfW - Margin;
            float minY = pr.yMin + halfH + Margin;
            float maxY = pr.yMax - halfH - Margin;
            targetX = minX <= maxX ? Mathf.Clamp(targetX, minX, maxX) : pr.center.x;
            targetY = minY <= maxY ? Mathf.Clamp(targetY, minY, maxY) : pr.center.y;

            // 通过 anchoredPosition 做父级局部坐标平移（父节点是画布根，无旋转、无缩放）。
            _rt.anchoredPosition += new Vector2(targetX - centerLocal.x, targetY - centerLocal.y);
            ClampInside();
        }

        /// <summary>把窗口的四条边都夹在父画布范围内（世界坐标比较，兼容 Letterbox 的屏幕缩放）。</summary>
        private void ClampInside()
        {
            if (_rt == null || _parent == null) return;
            if (_rt.rect.width < 10f || _rt.rect.height < 10f) return;

            _parent.GetWorldCorners(ParentCorners);
            _rt.GetWorldCorners(SelfCorners);

            float dx = 0f, dy = 0f;
            float pMinX = ParentCorners[0].x, pMaxX = ParentCorners[2].x;
            float pMinY = ParentCorners[0].y, pMaxY = ParentCorners[1].y;
            if (SelfCorners[0].x < pMinX + Margin) dx = (pMinX + Margin) - SelfCorners[0].x;
            else if (SelfCorners[2].x > pMaxX - Margin) dx = (pMaxX - Margin) - SelfCorners[2].x;
            if (SelfCorners[0].y < pMinY + Margin) dy = (pMinY + Margin) - SelfCorners[0].y;
            else if (SelfCorners[1].y > pMaxY - Margin) dy = (pMaxY - Margin) - SelfCorners[1].y;

            if (dx != 0f || dy != 0f)
                _rt.position += new Vector3(dx, dy, 0f);
        }
    }

    /// <summary>
    /// v3.11.5：银河钓场窗口被右上角 X 关掉时，原版 MapUIManager 的 locationPanel 引用仍指着一个已销毁的窗口，
    /// 玩家会卡在外出场景里回不了商店。窗口 onClose 时挂一个临时观察器，延迟一帧确认：
    /// 正常点「返回」时 Current 会在同一帧被 MapUIManager.OnReturning 清空；
    /// 若此时 Current 仍是本钓场，说明是关窗而非返回，自动调用 MapUIManager.Return() 回商店。
    /// </summary>
    public sealed class GalaxyCloseReturnGuard : MonoBehaviour
    {
        private int _frames;

        public static void Schedule()
        {
            try
            {
                GameObject go = new GameObject("DredgeFishing Galaxy Close Return Guard");
                DontDestroyOnLoad(go);
                go.AddComponent<GalaxyCloseReturnGuard>();
            }
            catch { }
        }

        private void Update()
        {
            _frames++;
            if (_frames < 2) return;
            try
            {
                MapUIManager map = MapUIManager.Instance;
                if (map != null && map.Current != null && map.Current.Id == DredgeFishingMod.LocationId)
                    map.Return();
            }
            catch { }
            Destroy(gameObject);
        }
    }
}