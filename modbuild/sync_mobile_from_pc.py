# -*- coding: utf-8 -*-
"""双端同步脚本：电脑版（DredgeFishing）→ 手机移植版（DredgeFishing-Mobile）。

背景（v3.37.1 起）：
  · 电脑版工程只保留 PC 代码，不再包含任何手机端条件编译 / 手机分支；
  · 手机移植版是独立的工程目录 DredgeFishing-Mobile，由本脚本从电脑版源码自动同步生成；
  · 以后每次更新，只需改电脑版源码，然后运行本脚本即可同步双端（默认同时编译双端）。

用法：
    python sync_mobile_from_pc.py            # 同步手机源码（不编译）
    python sync_mobile_from_pc.py --build    # 同步 + 编译双端（PC Release / Mobile Release）

手机版相对电脑版的固定差异（全部在本脚本里做确定性替换，源码变了匹配不到会立刻断言报错）：
  1. 不包含 LeaderboardService.cs / LeaderboardWindow.cs（手机端没有 Steam 排行榜）；
  2. DredgeFishingMod.cs / FishExtraRuntime.cs 里调用排行榜的语句删掉；
  3. CodexSideTabs.cs 只保留「成就」奖杯徽章（1 枚），不再生成排行榜皇冠徽章；
  4. csproj 去掉 Steamworks 引用（强制手机版 DLL 零 Steam 依赖）；
  5. manifest.xml：Name 改「深空暗涌 · 手机移植版」、<Capabilities /> 置空、Description 追加手机版说明。
"""
import io, os, re, shutil, subprocess, sys, hashlib

BASE = os.path.dirname(os.path.abspath(__file__))  # 当前工程目录（e.g. ...\深空暗涌\modbuild）
PC = os.path.join(BASE, "DredgeFishing")
MOB = os.path.join(BASE, "DredgeFishing-Mobile")
SKIP_DIRS = {"NextWatch", "bin", "obj", ".vs", ".git"}
SKIP_FILES = {"manifest.xml", "LeaderboardService.cs", "LeaderboardWindow.cs"}
LEADERBOARD_FILES = ["LeaderboardService.cs", "LeaderboardWindow.cs"]
MOBILE_TITLE = "深空暗涌 · 手机移植版"


def read_text(path):
    with io.open(path, "r", encoding="utf-8", newline="") as f:
        return f.read()


def write_text(path, text):
    with io.open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)


def rep1(text, old, new, label):
    n = text.count(old)
    assert n == 1, ("patch anchor not found / not unique: " + label, n)
    return text.replace(old, new)


def sha16(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()[:16].upper()


# ------------------------------------------------------------------ 1. 清理旧手机源码并复制 PC 源码
os.makedirs(MOB, exist_ok=True)
for name in os.listdir(MOB):
    if name in ("bin", "obj"):
        continue
    p = os.path.join(MOB, name)
    if os.path.isdir(p):
        shutil.rmtree(p)
    else:
        os.remove(p)

copied = 0
for root, dirs, files in os.walk(PC):
    dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
    rel_root = os.path.relpath(root, PC)
    dst_root = MOB if rel_root == "." else os.path.join(MOB, rel_root)
    os.makedirs(dst_root, exist_ok=True)
    for fn in files:
        if fn in SKIP_FILES or fn.endswith(".user"):
            continue
        shutil.copy2(os.path.join(root, fn), os.path.join(dst_root, fn))
        copied += 1
print("copied", copied, "files ->", MOB)

# ------------------------------------------------------------------ 2. csproj：排除排行榜 + 去掉 Steamworks 引用
p = os.path.join(MOB, "DredgeFishing.csproj")
t = read_text(p)
for lf in LEADERBOARD_FILES:
    lines = t.split("\n")
    kept = [ln for ln in lines if ('<Compile Include="%s"' % lf) not in ln]
    assert len(kept) == len(lines) - 1, ("csproj compile line", lf)
    t = "\n".join(kept)
steam_block = (
    "    <Reference Include=\"com.rlabrecque.steamworks.net\">\n"
    "      <HintPath>$(GameManaged)\\com.rlabrecque.steamworks.net.dll</HintPath>\n"
    "      <Private>false</Private>\n"
    "    </Reference>\n"
)
t = rep1(t, steam_block, "", "csproj steamworks reference")
t = rep1(t,
         "<Project Sdk=\"Microsoft.NET.Sdk\">\n",
         "<Project Sdk=\"Microsoft.NET.Sdk\">\n\n"
         "  <!-- 【手机移植版 · 自动生成，不要手改】由 ../sync_mobile_from_pc.py 从 ../DredgeFishing 同步生成。\n"
         "       改代码请改 PC 工程，再运行同步脚本（带 build 参数会同时编译双端）。 -->\n", "csproj header comment")
for bad in ("Leaderboard", "steamworks"):
    assert bad not in t, ("csproj still has", bad)
write_text(p, t)
print("patched csproj: leaderboard + steamworks removed")

# ------------------------------------------------------------------ 3. CodexSideTabs.cs：只保留奖杯徽章
p = os.path.join(MOB, "CodexSideTabs.cs")
t = read_text(p)
t = rep1(t,
         "    /// v3.20.0：图鉴右侧的「成就 / 排行榜」标签改为纯图标像素徽章（不再直接写字）。\n"
         "    /// 两枚标签复用成就系统同套像素图标（奖杯 / 冠冕），悬停时放大提亮并在右侧弹出提示小框。\n",
         "    /// v3.20.0：图鉴右侧的「成就」标签改为纯图标像素徽章（不再直接写字）。\n"
         "    /// 手机移植版没有 Steam 排行榜：只保留奖杯「成就」徽章，不生成排行榜皇冠徽章。\n", "CodexSideTabs doc")
t = rep1(t, "            root.sizeDelta = new Vector2(TabW, TabH * 2f + TabGap);",
         "            root.sizeDelta = new Vector2(TabW, TabH);", "CodexSideTabs sizeDelta")
t = rep1(t,
         "            BuildTab(root, 0, \"ach_trophy\", \"ach.tab.side.ach.tip\", () => AchievementWindow.Open());\n"
         "            BuildTab(root, 1, \"ach_crown\", \"ach.tab.side.lb.tip\", () => LeaderboardWindow.Open());\n",
         "            BuildTab(root, 0, \"ach_trophy\", \"ach.tab.side.ach.tip\", () => AchievementWindow.Open());\n",
         "CodexSideTabs leaderboard tab")
t = rep1(t, "existing.childCount < 2", "existing.childCount < 1", "CodexSideTabs childCount")
assert "Leaderboard" not in t, "CodexSideTabs still references Leaderboard"
write_text(p, t)
print("patched CodexSideTabs.cs: single trophy tab")

# ------------------------------------------------------------------ 4. 删掉排行榜调用语句
LB_STMTS = {
    "if (LeaderboardWindow.IsOpen) return true;",
    "if (LeaderboardWindow.IsOpen) { if (esc) LeaderboardWindow.Close(); else LeaderboardService.Scroll(step); return; }",
    "try { LeaderboardService.CancelPending(); } catch { }",
    "try { LeaderboardWindow.Close(); } catch { }",
    "try { LeaderboardService.Tick(); } catch { }",
    "try { LeaderboardWindow.Tick(dt); } catch { }",
}
for fn, expect in [("DredgeFishingMod.cs", 6), ("FishExtraRuntime.cs", 4)]:
    p = os.path.join(MOB, fn)
    t = read_text(p)
    lines = t.split("\n")
    kept = [ln for ln in lines if ln.strip() not in LB_STMTS]
    removed = len(lines) - len(kept)
    assert removed == expect, (fn, "expected", expect, "removed", removed)
    t = "\n".join(kept)
    assert "Leaderboard" not in t, (fn, "still references Leaderboard")
    write_text(p, t)
    print("patched %s: removed %d leaderboard call lines" % (fn, removed))

# ------------------------------------------------------------------ 4.5 手机端贴图/本地化兼容补丁
# 玩家 APK（Android 移植版）的 ModLoader 是 AOT 实现，启动时自己会加载散装：
#   Textures/Items/*.png  -> loaded.Sprites（PPU=100）
#   Textures/Paper/*.png  -> loaded.PaperSprites + loaded.Textures["Paper/<key>"]
#   Textures/*.png        -> loaded.Textures
#   Localization/*.csv    -> loaded.Localization
# 而在 HybridCLR 解释执行的热更 DLL 里自建 Texture2D + 2 参 LoadImage 的内嵌贴图路线在
# 玩家实机上不可靠（图标全部没进 loaded.Sprites，界面显示原版缺图「?」）。
# 手机版因此改成：散装贴图/本地化随包分发，由移植版 AOT ModLoader 负责解码注册；
# 我们自己只剩 UI/Scene 等内嵌贴图，统一改走 3 参 InternalCall ImageConversion.LoadImage。
p = os.path.join(MOB, "EmbeddedAssets.cs")
t = read_text(p)
t = rep1(t,
"""            if (!_spritesDone)
            {
                if (RegisterSprites(loaded)) _spritesDone = true;
            }
""",
"""            if (!_spritesDone)
            {
                // [mobile] 移植版 ModLoader 已从散装 Textures/ 载入贴图时，保留它用 AOT 创建的
                // Sprite / Texture，不再用内嵌贴图覆盖（解释执行下自建 Sprite 在玩家 APK 上会显示成「?」）。
                bool looseLoaded = (loaded.Sprites != null && loaded.Sprites.Count > 0)
                    || (loaded.PaperSprites != null && loaded.PaperSprites.Count > 0)
                    || (loaded.Textures != null && loaded.Textures.Count > 0);
                if (looseLoaded || RegisterSprites(loaded)) _spritesDone = true;
            }
""", "mobile EmbeddedAssets loose skip")
write_text(p, t)

import glob
total_li = 0
for path in sorted(glob.glob(os.path.join(MOB, "*.cs"))):
    t = read_text(path)
    t2, n = re.subn(r"([A-Za-z_][A-Za-z0-9_]*)\.LoadImage\(([^,()]+)\)",
                    r"ImageConversion.LoadImage(\1, \2, false)", t)
    if n:
        write_text(path, t2)
        total_li += n
        print("patched 2-arg LoadImage -> ImageConversion.LoadImage(tex, data, false):", os.path.basename(path), n)
assert total_li == 14, ("phone LoadImage patches count", total_li)

p = os.path.join(MOB, "DredgeFishingMod.cs")
t = read_text(p)
t = rep1(t,
         "            EmbeddedAssets.EnsureLoaded();\n"
         "            EmbeddedAssets.InstallWatcher();\n",
         "            EmbeddedAssets.EnsureLoaded();\n"
         "            // [mobile] 散装贴图由移植版 AOT ModLoader 自己加载；HybridCLR 下热更 MonoBehaviour watcher 不可靠，不挂。\n",
         "mobile skip InstallWatcher")
t = rep1(t,
         "                _ppuAppliedGrid = grid;\n",
         "                if (done > 0) _ppuAppliedGrid = grid; // [mobile] 一个都没缩放成功时保留重试机会\n",
         "mobile EnsureSpritePPU guard")
t = rep1(t,
         "            loaded.Sprites[key] = fresh;\n"
         "            return true;\n",
         "            if (fresh == null) return false; // [mobile] Sprite.Create 失败时不要把已有图标覆盖成 null\n"
         "            loaded.Sprites[key] = fresh;\n"
         "            return true;\n",
         "mobile TryRescaleSprite null guard")
t = rep1(t,
         "                    loaded.Sprites[BgTextureKey] = sprite;\n",
         "                    if (sprite != null) loaded.Sprites[BgTextureKey] = sprite; // [mobile] null 保护\n",
         "mobile background sprite null guard")
write_text(p, t)
print("patched DredgeFishingMod.cs: mobile watcher/ppu/null guards")

# Mobile ports can omit the desktop letterbox camera. Avoid even resolving that type.
for hook in ("OnGameLoadedLate()", "OnNewGameStarted(string scenarioId)"):
    head = "        private void " + hook + "\n        {\n"
    t = rep1(t, head, head + "            TideRoomEntry.EnsureCreated();\n", "early entry " + hook)
write_text(p,t)
p = os.path.join(MOB,"TideRoomEntry.cs")
t = read_text(p)
start = t.index("        private void SyncCanvasMode()")
end = t.index("        private void SetVisible(",start)
t = t[:start] + """
        private Rect _lastSafe;
        private float _retrySpriteAt;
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

""" + t[end:]
assert "LetterboxManager" not in t
t = rep1(t, "            _root.anchoredPosition = new Vector2(x, y);",
         "            FitEntry(cw,ch,ref x,ref y);\n            _root.anchoredPosition = new Vector2(x, y);","fit mobile entry")
t = rep1(t, "            if (!force && show == _visible)", "            if (!force && show == _visible && _root != null && _root.gameObject.activeSelf == show && (!show || _canvasGroup.alpha > .99f))","restore mobile root")
t = rep1(t, "                SetVisible(_canShow);", """                SetVisible(_canShow);
                if (_visible && (_img.sprite == null || _img.sprite.texture == null) && now >= _retrySpriteAt) {
                    _retrySpriteAt = now + 2f;
                    _spEntry = DredgeFishingMod.LoadUiSprite("tide_entry.png");
                    if (_spEntry != null) _img.sprite = _shadow.sprite = _spEntry;
                }""", "retry mobile entry texture")
t = rep1(t, "            if (_instance != null) return;\n            try", """            if (_instance != null && _instance._root != null) {
                _instance.gameObject.SetActive(true);
                _instance.enabled = true;
                RefreshVisibilityImmediate();
                return;
            }
            if (_instance != null) UnityEngine.Object.Destroy(_instance.gameObject);
            GameObject go = null;
            try""", "restore mobile entry")
t = rep1(t, 'GameObject go = new GameObject("DredgeFishing Tide Room Entry");','go = new GameObject("DredgeFishing Tide Room Entry", typeof(RectTransform));',"entry root")
t = rep1(t,'Debug.LogWarning("[DredgeFishing] tide room entry create failed:', 'if (go != null) UnityEngine.Object.Destroy(go);\n                Debug.LogWarning("[DredgeFishing] tide room entry create failed:',"entry cleanup")
t = rep1(t,"_pressNormX = _nx;\n                    _pressNormY = _ny;", "_pressNormX = .5f + _root.anchoredPosition.x / CanvasW;\n                    _pressNormY = .5f + _root.anchoredPosition.y / CanvasH;", "drag from visible mobile position")
t = rep1(t,"Vector2 mouse = Input.mousePosition;", """bool touch=Input.touchCount==1;
                Touch finger=touch?Input.GetTouch(0):default(Touch);
                if(Input.touchCount>1 || (touch && finger.phase==TouchPhase.Canceled)){
                    _pressing=_dragging=false;
                    return;
                }
                Vector2 mouse=touch?finger.position:(Vector2)Input.mousePosition;""","touch position")
t = rep1(t,"bool downLeft = Input.GetMouseButtonDown(0);","bool downLeft = touch ? finger.phase==TouchPhase.Began : Input.GetMouseButtonDown(0);","touch begin")
t = rep1(t,"bool held = _dragButton","bool held = touch ? finger.phase!=TouchPhase.Ended : _dragButton","touch hold")
t = rep1(t,"if (Input.GetMouseButtonUp(upButton) || !held)","if (!held || (!touch && Input.GetMouseButtonUp(upButton)))","touch release")
write_text(p,t)

# ------------------------------------------------------------------ 5. manifest.xml：手机版专用
man = read_text(os.path.join(PC, "manifest.xml"))
ver = re.search(r"<ModVersion>([^<]+)</ModVersion>", man).group(1)
man = rep1(man, "<Name>深空暗涌</Name>", "<Name>%s</Name>" % MOBILE_TITLE, "manifest name")
man2, ncap = re.subn(r"<Capabilities>\s*<Capability>steam</Capability>\s*</Capabilities>",
                     "<Capabilities />", man, count=1)
assert ncap == 1, "manifest capabilities block"
man = man2
assert "【Android 手机移植版 · 独立工坊条目】" not in man, "PC manifest already has mobile note? clean it first"
note = (" 【Android 手机移植版 · 独立工坊条目】本版本为手机移植版单独发布的创意工坊条目："
        "已彻底移除 Steam 全球排行榜（图鉴右侧只保留奖杯「成就」徽章，没有皇冠排行榜徽章与排行榜窗口，"
        "手机版不编入排行榜代码），不需要 Steam 功能授权；其余内容、存档与电脑版 v" + ver + " 一致。")
assert man.count("</Description>") == 1
man = man.replace("</Description>", note + "</Description>", 1)
assert "<Capability>" not in man
write_text(os.path.join(MOB, "manifest.xml"), man)
print("generated mobile manifest.xml: name=%s version=%s capabilities=<Capabilities />" % (MOBILE_TITLE, ver))

# ------------------------------------------------------------------ 6. 终检
for root, dirs, files in os.walk(MOB):
    dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
    for fn in files:
        if fn.endswith((".cs", ".csproj")):
            txt = read_text(os.path.join(root, fn))
            for bad in ("MOBILE_PORT", "MobilePort", "Leaderboard"):
                assert bad not in txt, (os.path.relpath(os.path.join(root, fn), MOB), bad)
print("sync done: 0 MOBILE_PORT / 0 Leaderboard in mobile cs/csproj")

# ------------------------------------------------------------------ 7. 可选：编译双端
if "--build" in sys.argv:
    for label, proj in [("PC", PC), ("Mobile", MOB)]:
        print("== dotnet build %s ==" % label)
        r = subprocess.run(["dotnet", "build", os.path.join(proj, "DredgeFishing.csproj"), "-c", "Release", "--no-incremental"],
                           capture_output=True, text=True, encoding="utf-8", errors="replace")
        tail = [ln for ln in (r.stdout + r.stderr).splitlines() if ln.strip()][-6:]
        print("\n".join(tail))
        assert r.returncode == 0, ("build failed", label)
        dll = os.path.join(proj, "bin", "Release", "DredgeFishing.dll")
        print("%-6s DLL %d bytes  SHA256[:16]=%s" % (label, os.path.getsize(dll), sha16(dll)))

# ------------------------------------------------------------------ 8. 可选：打包手机完整交付包（含散装贴图/本地化）
if "--pack" in sys.argv:
    import zipfile
    ROOT = os.path.dirname(BASE)  # ...\深空暗涌
    OUT_ROOT = os.path.join(ROOT, "成品")
    delivery_root = os.path.join(OUT_ROOT, "深空暗涌-手机版", "DredgeFishing")
    staging_root = os.path.join(OUT_ROOT, "工坊上传-深空暗涌", "staging_mobile_v" + ver.replace(".", ""))
    zip_path = os.path.join(OUT_ROOT, "深空暗涌-手机版", "深空暗涌-手机版-v%s.zip" % ver)
    os.makedirs(os.path.dirname(delivery_root), exist_ok=True)
    os.makedirs(os.path.dirname(staging_root), exist_ok=True)

    def fill_pack(dst):
        if os.path.isdir(dst):
            shutil.rmtree(dst)
        os.makedirs(dst)
        shutil.copy2(os.path.join(MOB, "bin", "Release", "DredgeFishing.dll"), os.path.join(dst, "DredgeFishing.dll"))
        shutil.copy2(os.path.join(MOB, "manifest.xml"), os.path.join(dst, "manifest.xml"))
        shutil.copy2(os.path.join(MOB, "preview.png"), os.path.join(dst, "preview.png"))
        tex_src = os.path.join(PC, "EmbeddedAssets", "Textures")
        for rel_dir, pattern in [("Items", "*.png"), ("Paper", "*.png")]:
            sd = os.path.join(tex_src, rel_dir)
            dd = os.path.join(dst, "Textures", rel_dir)
            os.makedirs(dd)
            for fn in sorted(os.listdir(sd)):
                if fn.lower().endswith(".png"):
                    shutil.copy2(os.path.join(sd, fn), os.path.join(dd, fn))
        shutil.copy2(os.path.join(tex_src, "galaxy_fishing_bg.png"), os.path.join(dst, "Textures", "galaxy_fishing_bg.png"))
        loc_src = os.path.join(PC, "EmbeddedAssets", "Localization")
        loc_dst = os.path.join(dst, "Localization")
        os.makedirs(loc_dst)
        for fn in sorted(os.listdir(loc_src)):
            if fn.lower().endswith(".csv"):
                shutil.copy2(os.path.join(loc_src, fn), os.path.join(loc_dst, fn))
        n_items = len([f for f in os.listdir(os.path.join(dst, "Textures", "Items")) if f.lower().endswith(".png")])
        n_paper = len([f for f in os.listdir(os.path.join(dst, "Textures", "Paper")) if f.lower().endswith(".png")])
        n_loc = len([f for f in os.listdir(loc_dst) if f.lower().endswith(".csv")])
        print("packed %s: dll=%d items=%d paper=%d root=1 loc=%d" % (
            dst, os.path.getsize(os.path.join(dst, "DredgeFishing.dll")), n_items, n_paper, n_loc))

    fill_pack(delivery_root)
    fill_pack(staging_root)
    if os.path.exists(zip_path):
        os.remove(zip_path)
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_STORED) as zf:
        for dp, dn, fn in os.walk(delivery_root):
            for f in sorted(fn):
                full = os.path.join(dp, f)
                arc = os.path.join("DredgeFishing", os.path.relpath(full, delivery_root)).replace("\\", "/")
                zf.write(full, arc)
    print("zip -> %s (%d bytes)" % (zip_path, os.path.getsize(zip_path)))