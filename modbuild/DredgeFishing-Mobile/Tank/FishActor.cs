using System;
using System.Runtime.CompilerServices;
using DredgeFishing.Tank.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

internal sealed class FishActor
{
    private readonly GameItemElement item;
    private readonly GameGridInventory grid;
    private readonly TreeNodeRender node;
    private readonly FishGraphic graphic;
    private readonly Swimmer motion;
    private readonly float baseSpeed;
    private readonly bool middleActive;
    private readonly int family;

    // v3.12.0 生态：食性 / 生命值 / 受伤与逃跑状态。
    private readonly bool herbivore;
    private readonly bool carnivore;
    private readonly float maxHealth;

    private readonly AnimationClock animation = new AnimationClock();
    private readonly BodyPose pose = new BodyPose();

    private Sprite source;
    private float facing = 1f;
    private float turn;
    private bool disposed;

    private float drawnX;
    private float drawnY;
    private float drawnWidth;
    private float drawnHeight;
    private float lastTilt;

    private SchoolTerritory school;
    private int schoolSlot;
    private int schoolCount;
    private bool playActive;
    internal int PlaySlot;
    internal bool PlayBlocked => overrideMove || IsCorpse;
    internal bool CanJoinPlay => schoolCount >= 3 && schoolCount <= 5 && !graphic.RigidBody && !IsCorpse;
    internal SchoolTerritory Territory => school;
    internal double PlayX => motion.X;
    internal double PlayY => motion.Y;
    internal double PlaySpeed(float scale) => baseSpeed*scale;
    internal bool AtPlaySlot()
    {
        if (school == null || !school.Playing) return false;
        school.PlayTarget(PlaySlot, out double x, out double y, out _, out _);
        return Math.Abs(motion.X-x)<2.0 && Math.Abs(motion.Y-y)<2.0;
    }

    // 外部指令（追食 / 啃草 / 围攻 / 逃跑）：优先级高于鱼群巡游。
    private bool overrideMove;
    private float overrideX;
    private float overrideY;
    private float overrideSpeed;

    // 进食后的短暂停顿，让抢食看起来有节奏（不会一瞬间吞掉整把）。
    private float eatPause;
    // 咬击/啃草冷却；受伤红闪。
    private float hurtFlash;

    // 死亡：沉底、翻肚、静止。
    private bool dead;
    private float deadT;
    private bool deadInit;
    private float deadFromX;
    private float deadFromY;
    private float deadFromTilt;
    private float deadTargetX;
    private float deadTargetY;
    private float deadFacing = 1f;
    private float deadTilt;

    internal string SchoolKey { get; }
    internal int SeedForOrder { get; }
    internal GameItem Item => item;
    internal int SchoolCount => schoolCount;
    internal int SchoolSlot => schoolSlot;

    internal Vector2 Position => new Vector2(drawnX, drawnY);

    internal bool Alive => !disposed;

    internal float VisualWidth => drawnWidth;

    // v3.12.0 生态查询接口。
    internal float HalfWidth => drawnWidth * 0.5f;
    internal float HalfHeight => drawnHeight * 0.5f;
    internal float MaxHealth => maxHealth;
    internal bool IsHerbivore => herbivore;
    internal bool CanGraze => !carnivore;
    internal bool IsCorpse => dead || SafeIsDead(item);

    internal float FleeTimer;
    internal float BiteCooldown;
    internal float EatPause => eatPause;

    internal float HealthFraction
    {
        get
        {
            float hp;
            try { hp = AquacultureHelper.GetHealth(item); }
            catch { hp = maxHealth; }
            return Mathf.Clamp01(hp / Mathf.Max(1f, maxHealth));
        }
    }

    private static bool SafeIsDead(GameItem it)
    {
        try { return AquacultureHelper.IsDead(it); }
        catch { return false; }
    }

    internal void SetSchool(SchoolTerritory territory, int slot, int count)
    {
        if (school != territory || schoolCount != count) { school?.CancelPlay(); territory?.CancelPlay(); }
        school = territory;
        schoolSlot = slot;
        schoolCount = count;
    }

    internal void ClearMoveOverride()
    {
        overrideMove = false;
    }

    /// <summary>本帧让鱼优先游向 (tx, ty)：追鱼食、啃水草、围攻入侵者、逃跑都走这里。</summary>
    internal void SteerTo(float tx, float ty, float speedMul)
    {
        overrideMove = true;
        overrideX = tx;
        overrideY = ty;
        overrideSpeed = speedMul <= 0.05f ? 1f : speedMul;
    }

    internal void SetEatPause(float seconds)
    {
        if (seconds > eatPause) eatPause = seconds;
    }

    internal void OnBitten()
    {
        hurtFlash = 0.5f;
        if (FleeTimer < 2.8f) FleeTimer = 2.8f;
    }

    internal void MarkDead()
    {
        if (dead) return;
        dead = true;
        deadT = 0f;
        deadInit = false;
    }

    private static string NormalizeSpeciesKey(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        int ab = id.LastIndexOf("_ab_", StringComparison.Ordinal);
        if (ab > 0 && ab + 4 < id.Length)
        {
            bool digits = true;
            for (int i = ab + 4; i < id.Length; i++)
            {
                if (id[i] < '0' || id[i] > '9') { digits = false; break; }
            }
            if (digits) return id.Substring(0, ab);
        }
        return id;
    }

    internal FishActor(GameItemElement value, GameGridInventory inventory)
    {
        item = value;
        grid = inventory;
        FishSpecies species = AquacultureHelper.GetSpecies(item);
        herbivore = species != null && species.diet == FishDiet.Herbivore;
        carnivore = species != null && species.diet == FishDiet.Carnivore;
        maxHealth = species != null ? Mathf.Max(1f, species.maxHealth) : 100f;
        family = (species == FishSpecies.Eel || species == FishSpecies.ElectricEel) ? 1
            : (species == FishSpecies.Sturgeon) ? 2 : 0;
        middleActive = item.middle.gameObject.activeSelf;
        source = item.background.image.sprite;

        node = TreeNodeRender.Instantiate(item, "Aquarium fish").SetParent(grid.inner).InitEventHandler();
        node.image.sprite = RenderHandler.current.white;
        node.image.enabled = true;
        node.image.canvasRenderer.cullTransparentMesh = false;
        node.image.color = new Color(1f, 1f, 1f, 0.01f);
        node.image.raycastTarget = false;
        node.image.alphaHitTestMinimumThreshold = 0f;

        GameObject body = new GameObject("Swimming body", typeof(RectTransform), typeof(CanvasRenderer), typeof(FishGraphic));
        body.transform.SetParent(node.transform, false);
        graphic = body.GetComponent<FishGraphic>();
        graphic.raycastTarget = false;
        graphic.Family = family;
        graphic.RigidBody = TankFishProfiles.IsCrab(item.identifier);
        graphic.SourceHeadFacesRight = false;
        graphic.Source = source;

        int seed = item.uniqueId != 0 ? item.uniqueId : RuntimeHelpers.GetHashCode(item);
        SeedForOrder = seed;
        SchoolKey = NormalizeSpeciesKey(item.identifier);
        uint rnd = (uint)(seed * -1640531535);
        motion = new Swimmer(seed,
            (double)grid.widthPixels * (0.15 + (double)(rnd % 701) / 1000.0),
            (double)grid.heightPixels * (0.15 + (double)((rnd >> 10) % 701) / 1000.0));
        baseSpeed = family == 1 ? 7 : family == 2 ? 6 : 8;
        motion.Speed = baseSpeed;
        facing = motion.VX < 0.0 ? -1 : 1;
        graphic.Seed = (float)(seed % 991) * 0.071f;

        // 读档/开箱时已经死掉的鱼：直接以“沉底翻肚”的静态尸体形象出现在缸底。
        if (SafeIsDead(item))
        {
            dead = true;
            deadT = 1f;
            deadInit = false;
        }
        if (dead)
        {
            deadFacing = (seed & 1) == 0 ? 1f : -1f;
        }

        item.middle.gameObject.SetActive(false);
    }

    private void RefreshSource()
    {
        graphic.Source = source;
        graphic.ElongatedEel = false;
    }

    internal Vector2 BodySize(float width, float height)
    {
        float footprintW = item.widthPixels;
        float footprintH = item.heightPixels;
        float sourceW = source != null ? source.rect.width : 20f;
        float sourceH = source != null ? source.rect.height : 10f;
        BodyDimensions dim = BodySizing.Calculate(sourceW, sourceH, footprintW, footprintH, width, height);
        return new Vector2((float)dim.Width, (float)dim.Height);
    }

    private bool OutsideTerritory(float x, float y)
    {
        if (school == null) return false;
        float hx = Mathf.Min((float)school.Width * 0.5f, x * 0.5f + 4f);
        float hy = Mathf.Min((float)school.Height * 0.5f, y * 0.5f + 4f);
        float cx = (float)motion.X;
        float cy = (float)motion.Y;
        return cx < school.X0 + hx - 1.5f || cx > school.X1 - hx + 1.5f
            || cy < school.Y0 + hy - 1.5f || cy > school.Y1 - hy + 1.5f;
    }

    // 自由转向（可越出自己领地，但仍限制在缸壁与沙面之上）。
    private void SteerFree(float dt, float width, float depth, float bodyW, float bodyH, float tx, float ty, float speedMul)
    {
        float halfW = Mathf.Min(width * 0.5f, bodyW * 0.5f);
        float halfH = Mathf.Min(depth * 0.5f, bodyH * 0.5f);
        float minX = halfW + 0.5f;
        float maxX = width - minX;
        float ground = depth * (11.5f / 160f);
        float minY = Mathf.Max(halfH, ground + halfH * 0.45f);
        float maxY = depth - Mathf.Max(halfH, 2f);
        if (maxY < minY) maxY = minY;

        float dx = tx - (float)motion.X;
        float dy = ty - (float)motion.Y;
        float dist = Mathf.Sqrt(dx * dx + dy * dy);
        float sp = (float)motion.Speed * Mathf.Max(0.2f, speedMul);
        float wantVX = dist > 0.5f ? dx / dist * sp : 0f;
        float wantVY = dist > 0.5f ? dy / dist * sp : 0f;
        float k = 1f - Mathf.Exp(-3.4f * dt);
        motion.VX += (wantVX - motion.VX) * k;
        motion.VY += (wantVY - motion.VY) * k;

        double nx = motion.X + motion.VX * dt;
        double ny = motion.Y + motion.VY * dt;
        if (nx < minX) { nx = minX; if (motion.VX < 0.0) motion.VX = 0.0; }
        else if (nx > maxX) { nx = maxX; if (motion.VX > 0.0) motion.VX = 0.0; }
        if (ny < minY) { ny = minY; if (motion.VY < 0.0) motion.VY = 0.0; }
        else if (ny > maxY) { ny = maxY; if (motion.VY > 0.0) motion.VY = 0.0; }
        motion.X = nx;
        motion.Y = ny;
    }

    internal void Tick(float dt, float width, float height, float fill)
    {
        if (disposed || node == null || item.IsDestroyed() || item.parentInventory != grid)
        {
            Dispose();
            return;
        }
        item.middle.gameObject.SetActive(false);

        Sprite val = item.background.image.sprite;
        if (val != source)
        {
            source = val;
            RefreshSource();
        }

        Vector2 size = BodySize(width, height);
        float x = size.x;
        float y = size.y;
        drawnWidth = x;
        drawnHeight = y;
        float depth = height * fill;

        if (dead || SafeIsDead(item))
        {
            DeadTick(dt, width, height, x, y);
            return;
        }

        BiteCooldown = Mathf.Max(0f, BiteCooldown - dt);
        eatPause = Mathf.Max(0f, eatPause - dt);
        hurtFlash = Mathf.Max(0f, hurtFlash - dt * 2.2f);

        // v3.11.62：鱼箱扩容后按缸尺寸等比提速（基准 160=10×10），大鱼缸里保持同样的相对游速。
        float scale = Mathf.Max(1f, width / 160f);
        motion.Speed = baseSpeed * scale;
        playActive = false;

        if (overrideMove)
        {
            SteerFree(dt, width, depth, x + 8f, y + 8f, overrideX, overrideY, overrideSpeed);
        }
        else if (school != null && schoolCount > 0)
        {
            playActive = CanJoinPlay && school.Playing;
            // v3.13.2：无论是否处于嬉戏阶段，只要追食/啃草/逃跑后游出了领地，
            // 都必须走平滑返航（SteerFree），不能直接进 StepTerritory（它会瞬移钳回领地边界）。
            if (playActive)
            {
                school.PlayTarget(PlaySlot, out double tx, out double ty, out double vx, out double vy);
                motion.StepPlay(dt, tx, ty, vx, vy, motion.Speed*1.7);
            }
            else if (OutsideTerritory(x, y))
            {
                float hx = Mathf.Min((float)school.Width * 0.5f, x * 0.5f + 4f);
                float hy = Mathf.Min((float)school.Height * 0.5f, y * 0.5f + 4f);
                float gx = Mathf.Clamp((float)motion.X, (float)school.X0 + hx, (float)school.X1 - hx);
                float gy = Mathf.Clamp((float)motion.Y, (float)school.Y0 + hy, (float)school.Y1 - hy);
                SteerFree(dt, width, depth, x + 8f, y + 8f, gx, gy, 1.05f);
            }
            else
            {
                school.TargetFor(schoolSlot, schoolCount, out double tx, out double ty);
                motion.StepTerritory(dt, width, depth, x + 8f, y + 8f,
                    school.X0, school.Y0, school.X1, school.Y1,
                    tx, ty, school.AnchorVX, school.AnchorVY);
            }
        }
        else
        {
            motion.Step(dt, width, depth, x + 8f, y + 8f);
        }

        float dir = motion.VX < 0.0 ? -1 : motion.VX > 0.0 ? 1 : facing;
        if (dir != facing)
        {
            facing = dir;
            turn = 1f;
        }
        turn = Mathf.Max(0f, turn - dt * 1.6f);
        pose.Step(dt, false);

        // 追逐时鱼头朝实际游动切线，而不是水平贴图沿圈移动。
        float pitch = playActive
            ? Mathf.Atan2((float)motion.VY, Mathf.Max(0.001f, (float)Math.Abs(motion.VX))) * Mathf.Rad2Deg * facing
            : Mathf.MoveTowards(lastTilt, Mathf.Clamp((float)motion.VY * 0.5f, -4f, 4f) * facing, dt*130f);
        float tilt = (float)VisualRules.FitAngle(width, height, x, y, pitch, 2.0);
        lastTilt = tilt;
        float num10 = (Mathf.Abs(Mathf.Sin(tilt * Mathf.PI / 180f)) * x + Mathf.Abs(Mathf.Cos(tilt * Mathf.PI / 180f)) * y) * 0.5f + 2f;
        float num11 = (Mathf.Abs(Mathf.Cos(tilt * Mathf.PI / 180f)) * x + Mathf.Abs(Mathf.Sin(tilt * Mathf.PI / 180f)) * y) * 0.5f + 2f;

        float targetY = Math.Max(y + 4f, Math.Min(height, depth));
        drawnY = Mathf.Clamp((float)motion.Y, num10, Math.Max(num10, targetY - num10));
        drawnX = Mathf.Clamp((float)motion.X, Mathf.Min(width * 0.5f, num11), Math.Max(width * 0.5f, width - num11));

        TankView.Place(node.rectTransform, new Vector2(drawnX, 0f - height + drawnY), new Vector2(num11 * 2f + 6f, num10 * 2f + 6f), center: true);
        RectTransform rt = graphic.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(x, y);
        rt.localScale = new Vector3(facing, 1f, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, tilt);

        graphic.Swimming = true;
        graphic.Turn = turn;
        graphic.Activity = Mathf.Clamp01((float)Math.Abs(motion.VX) / 10f);
        animation.Advance(dt, family == 1 ? 3.8 : family == 2 ? 2.8 : 4.0 + graphic.Activity * 1.4 + turn * 3f + (playActive ? 1.4f : 0f));
        graphic.Phase = (float)animation.Phase;
        graphic.color = hurtFlash > 0f
            ? Color.Lerp(Color.white, new Color(1f, 0.42f, 0.38f, 1f), Mathf.Clamp01(hurtFlash * 1.8f))
            : Color.white;
        graphic.SetVerticesDirty();
    }

    // v3.12.0：鱼死了会慢慢沉到缸底、翻身肚皮朝上（翻肚 180°）并静止躺在沙面上。
    private void DeadTick(float dt, float width, float height, float x, float y)
    {
        if (!dead) MarkDead();
        float scale = Mathf.Max(1f, width / 160f);
        float ground = height * (11.5f / 160f);
        if (!deadInit)
        {
            deadInit = true;
            deadFromX = (float)motion.X;
            deadFromY = (float)motion.Y;
            deadFromTilt = lastTilt;
            deadFacing = facing == 0f ? 1f : facing;
            deadTargetX = Mathf.Clamp(deadFromX, Mathf.Min(width * 0.5f, x * 0.5f) + 4f * scale, Mathf.Max(width * 0.5f, width - x * 0.5f - 4f * scale));
            deadTargetY = Mathf.Max(y * 0.5f + 2f, ground + y * 0.42f);
        }

        deadT = Mathf.Min(1f, deadT + dt * 0.55f);
        float e = deadT * deadT * (3f - 2f * deadT);
        float px = Mathf.Lerp(deadFromX, deadTargetX, e);
        float py = Mathf.Lerp(deadFromY, deadTargetY, e);
        float wob;
        if (deadT >= 1f)
        {
            // 落底后极轻地随水流晃动。
            float t = Time.unscaledTime;
            py = deadTargetY + Mathf.Sin(t * 1.15f + (SeedForOrder & 63) * 0.31f) * 0.6f * scale;
            wob = Mathf.Sin(t * 0.85f + (SeedForOrder & 31) * 0.27f) * 1.6f;
        }
        else
        {
            wob = Mathf.Sin(deadT * Mathf.PI) * 10f * deadFacing;
        }
        deadTilt = Mathf.Lerp(deadFromTilt, 180f, e) + wob * (deadT >= 1f ? 1f : 0.4f);

        float tiltRad = deadTilt * Mathf.PI / 180f;
        float halfH = (Mathf.Abs(Mathf.Sin(tiltRad)) * x + Mathf.Abs(Mathf.Cos(tiltRad)) * y) * 0.5f + 2f;
        float halfW = (Mathf.Abs(Mathf.Cos(tiltRad)) * x + Mathf.Abs(Mathf.Sin(tiltRad)) * y) * 0.5f + 2f;
        drawnX = Mathf.Clamp(px, Mathf.Min(width * 0.5f, halfW), Mathf.Max(width * 0.5f, width - halfW));
        drawnY = Mathf.Clamp(py, halfH, Mathf.Max(halfH, height - halfH));

        TankView.Place(node.rectTransform, new Vector2(drawnX, 0f - height + drawnY), new Vector2(halfW * 2f + 6f, halfH * 2f + 6f), center: true);
        RectTransform rt = graphic.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(x, y);
        rt.localScale = new Vector3(deadFacing, 1f, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, deadTilt);

        graphic.Swimming = false;
        graphic.Turn = 0f;
        graphic.Activity = 0f;
        graphic.Phase = 0f;
        graphic.color = new Color(0.84f, 0.88f, 0.92f, 1f);
        graphic.SetVerticesDirty();
    }

    internal void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (!item.IsDestroyed() && item.middle != null)
        {
            item.middle.gameObject.SetActive(middleActive);
        }
        if (node != null)
        {
            node.image.raycastTarget = false;
            node.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(node.gameObject);
        }
    }
}