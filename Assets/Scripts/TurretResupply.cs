using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// TurretResupply —— 机炮补弹流程（方案卡「初始营地与军械」第 5.5 步 + 外出规则第 11 条，12-17 用户定）
//
// 【流程】触发 → 一个 NPC 走到弹药柜 → 拿 1 个机炮弹匣（柜子少 1 个）→ 抱在胸前走到机炮旁 ≤1 小格
//         → 装填 3 秒 → 机炮 = 300 发（旧弹匣连剩下的子弹一起作废，TurretAmmo.LoadMagazine）。
// 【触发】① 自动：某台机炮子弹低于 30%，代码派最近的空闲 NPC 去（每秒查一次）；
//         ② 玩家在 chat 里叫某个人去补（NpcCommands 认出「补弹」→ 任务 reload_turret）。
//         （领导者下令补弹：12-17 用户定以后再加，这次不接进领导者的选项清单）
// 【不派人】弹药柜里没有弹匣；开局右炮台的缺口（TurretAmmo.holdAutoResupply，玩家叫人装上一次后解除）。
// 【拿着弹匣时】胸前挂一张机炮弹匣图（不动角色骨架代码，手不会真的握住）；不能开枪（NpcCombat 让他不参加战斗）；移速 −30%。
// 【半路出事】拿着弹匣的人倒下、被新指令打断、走不到炮台 → 弹匣退回弹药柜（12-17 临时规则：
//         「掉在原地、可以捡」下一次再做，到时候改这里的 EndTrip）。
// 【分工】本脚本管「派谁、拿放弹匣、胸前的图、出事收拾」；走路和等待在 NpcTaskRunner.DoReloadTurret 里。
// 运行时自己生成（WorldManager 开局调 Ensure），不用改场景。纯规则，不走 LLM。
// ============================================================================
public class TurretResupply : MonoBehaviour
{
    public static TurretResupply Instance { get; private set; }

    // —— 方案卡的数值 ——
    public const float AutoLine = 0.3f;        // 低于 30% 自动派人
    public const float LoadSeconds = 3f;       // 装填 3 秒
    public const float CarrySpeed = 0.7f;      // 抱着弹匣：移速 −30%
    public const float ReachCells = 1f;        // 走到炮台旁 ≤1 小格才能装

    // 一趟补弹的记录（npcId → 这一趟）
    class Trip
    {
        public string npcId;
        public TurretAmmo turret;              // 给哪台炮台补
        public AmmoCabinet cabinet;            // 从哪个柜子拿的（拿到以后才有）
        public GameObject visual;              // 胸前那张弹匣图
        public NpcMover mover;                 // 这个人的移动组件（调速度用）
        public bool hasMag => cabinet != null; // 弹匣在不在他手上
    }
    static readonly Dictionary<string, Trip> _trips = new Dictionary<string, Trip>();

    float _autoTimer;                          // 自动派人：每秒查一次

    public static TurretResupply Ensure()
    {
        if (Instance != null) return Instance;
        TurretResupply r = FindFirstObjectByType<TurretResupply>();
        if (r != null) { Instance = r; return r; }
        return new GameObject("TurretResupply").AddComponent<TurretResupply>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        _trips.Clear();                        // 新开一局：清掉上一局残留
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ===================================================================
    // 给别的脚本问的
    // ===================================================================

    // 这个 NPC 现在是不是抱着弹匣（NpcCombat 用：抱着就不参加战斗、不开枪）
    public static bool IsCarrying(string npcId) => !string.IsNullOrEmpty(npcId) && _trips.TryGetValue(npcId, out Trip t) && t.hasMag;

    // 这台炮台是不是已经有人在去补的路上
    static bool Taken(TurretAmmo turret)
    {
        foreach (Trip t in _trips.Values) if (t.turret == turret) return true;
        return false;
    }

    // 炮台建好了没有（还在施工的工地不算）
    static bool Built(TurretAmmo t) => t != null && t.GetComponent<ConstructionSite>() == null;

    // 柜子里一共还有几个弹匣，减去「已经有人出发、还没拿到」的趟数 = 还能再派几趟
    public static int MagazinesFree()
    {
        int n = 0;
        foreach (AmmoCabinet c in AmmoCabinet.All) if (c != null) n += c.magazines;
        foreach (Trip t in _trips.Values) if (!t.hasMag) n--;   // 这些人到了柜子会拿走一个
        return n;
    }

    // 挑一台要补的炮台：建好了、没满、没人在补；子弹最少的优先，一样少就挑近的。没有返回 null。
    public static TurretAmmo PickTurret(Vector3 from)
    {
        TurretAmmo best = null;
        float bestFrac = 2f, bestDist = float.MaxValue;
        foreach (TurretAmmo t in TurretAmmo.All)
        {
            if (!Built(t) || t.rounds >= t.magazineSize || Taken(t)) continue;
            float f = t.Fraction;
            float d = (t.transform.position - from).sqrMagnitude;
            if (f < bestFrac - 0.001f || (Mathf.Abs(f - bestFrac) <= 0.001f && d < bestDist)) { best = t; bestFrac = f; bestDist = d; }
        }
        return best;
    }

    // 按编号找炮台（自动派人时，任务里记的是炮台的编号）
    public static TurretAmmo FindTurret(string key)
    {
        if (string.IsNullOrEmpty(key) || !int.TryParse(key, out int id)) return null;
        foreach (TurretAmmo t in TurretAmmo.All) if (t != null && t.GetInstanceID() == id) return t;
        return null;
    }

    // 最近的、里面还有弹匣的弹药柜。没有返回 null。
    public static AmmoCabinet PickCabinet(Vector3 from)
    {
        AmmoCabinet best = null;
        float bestDist = float.MaxValue;
        foreach (AmmoCabinet c in AmmoCabinet.All)
        {
            if (c == null || c.magazines <= 0) continue;
            float d = (c.transform.position - from).sqrMagnitude;
            if (d < bestDist) { best = c; bestDist = d; }
        }
        return best;
    }

    // ===================================================================
    // 站位
    // ===================================================================

    static float Cell => GridManager.Instance != null && GridManager.Instance.cellSize > 0f ? GridManager.Instance.cellSize : 1f / 3f;

    // 拿弹匣时站哪：柜子脚底（轴心）正前方一点（柜子占的格子不能走）
    public static Vector3 CabinetStand(AmmoCabinet c)
    {
        Vector3 p = c.transform.position + new Vector3(0f, -0.3f, 0f);
        return NpcNav.Sample(p, 0.6f, out Vector3 s) ? s : p;
    }

    // 到柜子跟前了没有
    public static bool NearCabinet(Vector3 pos, AmmoCabinet c)
    {
        return c != null && Vector2.Distance(pos, CabinetStand(c)) <= 0.6f;
    }

    // 炮台占地的一半宽（单位）：3×3 小格的机炮 = 0.5
    static Vector2 HalfSize(TurretAmmo t)
    {
        BuildingFootprint fp = t.GetComponent<BuildingFootprint>();
        Vector2Int s = fp != null ? fp.size : new Vector2Int(3, 3);
        return new Vector2(s.x, s.y) * Cell * 0.5f;
    }

    // 装填时站哪：炮台下 / 左 / 右 / 上四边外面一点，挑能走到、离 from 最近的那边
    public static Vector3 TurretStand(TurretAmmo t, Vector3 from)
    {
        Vector3 c = t.transform.position;      // 机炮的物体就在占地中心（TurretAnim.centerOnFootprint）
        Vector2 h = HalfSize(t);
        float gap = Cell * 0.6f;               // 离占地边 0.6 小格（≤1 小格的要求里留点余量）
        Vector3[] sides =
        {
            c + new Vector3(0f, -(h.y + gap), 0f), c + new Vector3(-(h.x + gap), 0f, 0f),
            c + new Vector3(h.x + gap, 0f, 0f),    c + new Vector3(0f, h.y + gap, 0f),
        };
        Vector3 best = sides[0];
        float bestDist = float.MaxValue;
        foreach (Vector3 p in sides)
        {
            if (!NpcNav.Sample(p, gap * 0.8f, out Vector3 s)) continue;   // 这一边站不了人（墙 / 别的建筑）
            float d = (s - from).sqrMagnitude;
            if (d < bestDist) { best = s; bestDist = d; }
        }
        return best;
    }

    // 到炮台旁 ≤1 小格了没有（离占地边的距离）
    public static bool NearTurret(Vector3 pos, TurretAmmo t)
    {
        if (t == null) return false;
        Vector2 h = HalfSize(t);
        Vector3 c = t.transform.position;
        float dx = Mathf.Max(0f, Mathf.Abs(pos.x - c.x) - h.x);   // 横向离占地边多远（在占地范围内 = 0）
        float dy = Mathf.Max(0f, Mathf.Abs(pos.y - c.y) - h.y);   // 竖向离占地边多远
        return Mathf.Max(dx, dy) <= ReachCells * Cell + 0.08f;    // 多给一点点，压线也算
    }

    // ===================================================================
    // 一趟补弹的开始 / 拿弹匣 / 结束（NpcTaskRunner.DoReloadTurret 调）
    // ===================================================================

    // 出发：占住这台炮台，别人不会再被派去补同一台
    public static void BeginTrip(string npcId, TurretAmmo turret, NpcMover mover)
    {
        Ensure();
        EndTrip(npcId, false);                 // 万一上一趟没收拾干净
        _trips[npcId] = new Trip { npcId = npcId, turret = turret, mover = mover };
    }

    // 在柜子前拿 1 个弹匣：柜子少 1 个，胸前挂上弹匣图，开始减速。柜子空了返回 false。
    public static bool TakeMagazine(string npcId, AmmoCabinet cab, Transform npcRoot)
    {
        if (!_trips.TryGetValue(npcId, out Trip t) || cab == null || cab.magazines <= 0) return false;
        cab.SetCount(cab.magazines - 1);       // 柜子里少 1 个（画面上最后一格空出来）
        t.cabinet = cab;                       // 记下从哪拿的（出事时退回这里）
        t.visual = MakeChestMagazine(npcRoot);
        if (t.mover != null) t.mover.SetSpeedMultiplier(CarrySpeed);
        return true;
    }

    // 结束一趟。loaded = true：弹匣已经装进炮台；false：没送到 → 弹匣（如果拿到了）退回原来的柜子。
    // 返回 true = 这一趟确实把弹匣退回了柜子（给日志用）。
    public static bool EndTrip(string npcId, bool loaded)
    {
        if (string.IsNullOrEmpty(npcId) || !_trips.TryGetValue(npcId, out Trip t)) return false;
        _trips.Remove(npcId);
        bool returned = false;
        if (!loaded && t.cabinet != null && t.cabinet.magazines < AmmoCabinet.Capacity)
        {
            t.cabinet.SetCount(t.cabinet.magazines + 1);   // 12-17 临时规则：没送到就退回柜子（以后改成掉在原地、可以捡）
            returned = true;
        }
        if (t.visual != null) Destroy(t.visual);           // 胸前的弹匣图拿掉
        if (t.mover != null) t.mover.SetSpeedMultiplier(1f);   // 速度恢复
        return returned;
    }

    // ===================================================================
    // 胸前的弹匣图（不改角色骨架代码：只是往身体节点下面挂一张图）
    // ===================================================================
    static GameObject MakeChestMagazine(Transform npcRoot)
    {
        Sprite mag = AmmoCabinet.MagazineSprite;
        if (mag == null || npcRoot == null) return null;

        // 找角色的身体节点（NpcRig 拼的层级：Rig → Body），挂在它下面就会跟着走路颠动、朝左时一起翻过去
        Transform body = null;
        foreach (Transform c in npcRoot.GetComponentsInChildren<Transform>(true))
            if (c.name == "Body" && c.parent != null && c.parent.name == "Rig") { body = c; break; }
        SpriteRenderer torso = body != null ? body.Find("Torso")?.GetComponent<SpriteRenderer>() : null;

        GameObject go = new GameObject("CarriedMagazine");
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = mag;                                   // 原图原尺寸，不缩小
        if (body != null && torso != null)
        {
            go.transform.SetParent(body, false);
            // 躯干图的范围（身体节点里的坐标）→ 弹匣中心放在胸口：横向躯干中间偏前一点、竖向躯干 60% 高
            Bounds b = torso.sprite.bounds;
            Vector3 tl = torso.transform.localPosition;
            Vector3 chest = tl + new Vector3(b.center.x + b.extents.x * 0.25f, b.min.y + b.size.y * 0.6f, 0f);
            go.transform.localPosition = chest - mag.bounds.center;   // 图的中心对准胸口
            sr.sortingLayerID = torso.sortingLayerID;      // 和身体同一层
            sr.sharedMaterial = torso.sharedMaterial;      // 和身体一样受光
            sr.sortingOrder = 25;                          // 画在身体、前手、面罩最前面（像抱在胸前）
        }
        else
        {
            // 找不到身体（别的角色骨架）：挂在人身上，大约胸口的高度
            go.transform.SetParent(npcRoot, false);
            go.transform.localPosition = new Vector3(0f, 0.5f, 0f) - mag.bounds.center;
            sr.sortingOrder = 25;
        }
        return go;
    }

    // ===================================================================
    // 每帧：收拾出事的趟 + 自动派人
    // ===================================================================
    void Update()
    {
        WatchTrips();

        _autoTimer -= Time.deltaTime;          // 世界暂停（开场演出等）时不走
        if (_autoTimer > 0f) return;
        _autoTimer = 1f;
        AutoDispatch();
    }

    static readonly List<string> _ended = new List<string>();

    // 每一趟都看一眼：人死了 / 任务被取消或换成别的 → 这一趟作废，弹匣退回柜子
    void WatchTrips()
    {
        if (_trips.Count == 0) return;
        _ended.Clear();
        foreach (Trip t in _trips.Values)
        {
            NpcData n = WorldManager.Instance != null ? WorldManager.Instance.GetNpcById(t.npcId) : null;
            NpcTaskRunner r = t.mover != null ? t.mover.GetComponent<NpcTaskRunner>() : null;
            bool alive = n != null && !n.IsDead;
            bool stillOnIt = r != null && r.IsBusy && r.CurrentAction == "reload_turret";
            if (!alive || !stillOnIt) _ended.Add(t.npcId);
            else if (t.hasMag && t.mover != null) t.mover.SetSpeedMultiplier(CarrySpeed);   // 别的系统改过速度：抱着弹匣时一直是 −30%
        }
        foreach (string id in _ended)
        {
            NpcData n = WorldManager.Instance != null ? WorldManager.Instance.GetNpcById(id) : null;
            if (EndTrip(id, false) && n != null) Log(n, LF("reload_log_back", n.npcName));
        }
    }

    // 子弹低于 30% 的炮台：派最近的空闲 NPC 去补（柜子空了就不派）
    void AutoDispatch()
    {
        if (WorldManager.Instance == null || WorldManager.Instance.world == null) return;
        foreach (TurretAmmo t in TurretAmmo.All)
        {
            if (!Built(t) || t.holdAutoResupply || t.Fraction >= AutoLine || Taken(t)) continue;
            if (MagazinesFree() <= 0) return;                   // 柜子空了：不派人，炮台照旧显示缺弹
            AmmoCabinet cab = PickCabinet(t.transform.position);
            if (cab == null) return;
            NpcData who = PickWorker(cab.transform.position);
            if (who == null) return;                            // 现在没人能去：过一秒再看
            NpcMover mover = NpcView.GetMover(who.id);
            NpcTaskRunner runner = mover != null ? mover.GetComponent<NpcTaskRunner>() : null;
            if (runner == null) continue;
            runner.CancelAll();                                 // 手上的活先放下（只会挑空闲的、或者在干领导者 / 自己安排的活的人）
            runner.RunTasks(new List<NpcTask> { new NpcTask { action = "reload_turret", target = t.GetInstanceID().ToString() } });
            Log(who, LF("reload_log_auto", who.npcName));
        }
    }

    // 挑人：活着、能干活、没在打仗、没被玩家刚下过指令、没在施工 / 吃饭睡觉。
    // 完全空闲的人优先；没有的话，正在干领导者 / 自己安排的活的人也可以叫来。都挑离柜子近的，营地外的人尽量不叫。
    static NpcData PickWorker(Vector3 cabinetPos)
    {
        NpcData best = null;
        float bestScore = float.MaxValue;
        foreach (NpcData n in WorldManager.Instance.world.npcs)
        {
            if (n == null || n.IsDead || n.isBroken || !NpcHealth.CanWork(n)) continue;
            if (_trips.ContainsKey(n.id) || NpcCombat.IsFighting(n.id)) continue;
            if (NpcBusy.IsHeldBy(n.id, NpcBusy.Build) || NpcBusy.IsHeldBy(n.id, NpcBusy.Need) || NpcBusy.IsHeldBy(n.id, NpcBusy.Combat)) continue;
            NpcMover m = NpcView.GetMover(n.id);
            NpcTaskRunner r = m != null ? m.GetComponent<NpcTaskRunner>() : null;
            if (r == null) continue;
            if (r.IsBusy && NpcCombat.PlayerOrderActiveFor(n.id, r)) continue;   // 玩家刚交代的事不打断
            float score = Vector2.Distance(m.transform.position, cabinetPos);
            if (r.IsBusy || NpcBusy.IsBusy(n.id)) score += 100f;                   // 手上有活的排在完全空闲的后面
            if (!CampZone.Contains(m.transform.position)) score += 1000f;          // 在营地外的排最后
            if (score < bestScore) { best = n; bestScore = score; }
        }
        return best;
    }

    // ===================================================================
    // 小工具
    // ===================================================================
    static void Log(NpcData n, string text)
    {
        if (n != null && LogManager.Instance != null) LogManager.Instance.AddLog(n.npcName, text, n.id);
    }

    static string LF(string key, params object[] args) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, args) : key;
}
