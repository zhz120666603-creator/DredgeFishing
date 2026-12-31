using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// 成就弹窗 / 成就窗口 / 排行榜请求的常驻驱动：
    /// 这些界面都挂在 CustomUIManager 的 overlay 层，本身没有 Update；由这个常驻宿主每帧统一驱动，
    /// 使用 unscaledDeltaTime，所以暂停游戏、打开图鉴时也照常动画与计时。
    /// </summary>
    public sealed class FishExtraRuntime : MonoBehaviour
    {
        private static FishExtraRuntime _host;
        private static AudioSource _audio;

        public static FishExtraRuntime Ensure()
        {
            if (_host != null) return _host;
            GameObject go = new GameObject("DredgeFishingExtraRuntime");
            DontDestroyOnLoad(go);
            _host = go.AddComponent<FishExtraRuntime>();
            _audio = go.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.volume = 1f;
            _audio.ignoreListenerPause = true;
            return _host;
        }

        public static void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null) return;
            Ensure();
            if (_audio != null) _audio.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private static int backFrame = -1;
        internal static bool BackConsumed => backFrame == Time.frameCount;
        internal static void ConsumeBack() => backFrame = Time.frameCount;
        private static PaperUI VisibleBook()
        {
            var book = PaperBookRegistry.Get(CodexBook.FullId)?.open;
            return book != null && book.IsAlive && book.Root.activeInHierarchy ? book : null;
        }
        private static bool HasOverlay()
        {
            if (ReelGame.Blocks || AltarUI.BlocksGalaxy || ForgeGuide.Visible || AchievementWindow.IsOpen || TideRoomUI.IsOpen) return true;
            if (LeaderboardWindow.IsOpen) return true;
            return VisibleBook() != null;
        }

        [HarmonyLib.HarmonyPatch(typeof(KeyBindHelper), "GetBackDown")]
        internal static class BookBackPatch
        {
            private static bool Prefix(ref bool __result)
            {
                if (!Input.GetKeyDown(KeyCode.Escape)) return true;
                if (backFrame != Time.frameCount && !HasOverlay()) return true;
                __result = false;
                return false;
            }
        }

        // Native GetBackDown can be inlined in the game's Update; ResolveEscape is
        // the authoritative dispatcher and must honor the same-frame overlay claim.
        [HarmonyLib.HarmonyPatch(typeof(StoreUIManager), nameof(StoreUIManager.ResolveEscape))]
        internal static class NativeEscapeDispatchPatch
        {
            private static bool Prefix(ref bool __result)
            {
                if (BackConsumed || (Input.GetKeyDown(KeyCode.Escape) && HasOverlay()))
                {
                    __result = true;
                    return false;
                }
                var calendar = AdvCalendarUIManager.Instance;
                if (calendar != null && calendar.UIPanel != null && calendar.UIPanel.activeInHierarchy)
                {
                    ConsumeBack();
                    calendar.CloseUI();
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        // Also defend the actual menu opener against paths that bypass the dispatcher.
        [HarmonyLib.HarmonyPatch(typeof(EscapeUIManager), nameof(EscapeUIManager.OpenEscapeMenu))]
        internal static class NativeEscapeMenuPatch
        {
            private static bool Prefix()
            {
                if (!Input.GetKeyDown(KeyCode.Escape)) return true;
                if (BackConsumed || HasOverlay()) return false;
                var calendar = AdvCalendarUIManager.Instance;
                if (calendar == null || calendar.UIPanel == null || !calendar.UIPanel.activeInHierarchy)
                    return true;
                ConsumeBack();
                calendar.CloseUI();
                return false;
            }
        }

        private static void BookInput()
        {
            if (ReelGame.Blocks || AltarUI.BlocksGalaxy || BackConsumed || TideRoomUI.IsOpen) return;
            bool esc = Input.GetKeyDown(KeyCode.Escape);
            float wheel = Input.mouseScrollDelta.y;
            if (!esc && Mathf.Abs(wheel) < .01f) return;
            if (backFrame == Time.frameCount || ForgeGuide.Visible || !HasOverlay()) return;
            if (esc) ConsumeBack();
            int step = wheel > 0 ? -1 : 1;
            if (LeaderboardWindow.IsOpen) { if (esc) LeaderboardWindow.Close(); else LeaderboardService.Scroll(step); return; }
            if (AchievementWindow.IsOpen)
            {
                if (esc) AchievementWindow.Close(); else AchievementWindow.Scroll(step);
                return;
            }
            var book = VisibleBook();
            if (book == null) return;
            if (esc) book.Close(); else book.FlipTo(book.CurrentPage + step);
        }

        private void Update()
        {
            BookInput();
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            try { AchievementToast.Tick(dt); } catch { }
            try { AchievementWindow.Tick(dt); } catch { }
            try { LeaderboardService.Tick(); } catch { }
            try { LeaderboardWindow.Tick(dt); } catch { }
            try { SanitySystem.Tick(dt); } catch { }
        }
    }
}