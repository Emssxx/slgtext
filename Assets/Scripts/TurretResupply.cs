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
// 【拿着弹匣时】角色双手抱在胸前（CharacterRigBase.Carry：双手搬运点 + 收枪 + 跟着步伐晃，5.55 步）；不能开枪（NpcCombat 让他不参加战斗）；移速 −30%。
// 【半路出事】（5.6 步，12-17 用户定）拿着弹匣的人倒下、被新指令打断、走不到 → 弹匣掉在脚下（GroundItem），
//         弹药柜不退回（弹匣一离开柜子柜子就少 1 个，捡回来放进柜子才 +1）。有人在补弹途中倒下 → 自动补弹暂停 20 秒。
// 【地上的弹匣】自动派人 / chat 叫人补弹时，在「弹药柜」和「地上的机炮弹匣」里挑离这个人最近的去拿；
//         chat 也能专门叫人去捡（任务 reload_turret，target = "@ground"）：捡起后有炮台低于 30% 就去装，
//         没有就送回弹药柜（柜子都满 6 个就不捡，留在地上）。
// 【分工】本脚本管「派谁、拿放弹匣、出事收拾」；走路和等待在 NpcTaskRunner.DoReloadTurret 里。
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
    public const float DownPauseSeconds = 20f; // 有人在补弹途中倒下：自动补弹暂停 20 秒（5.6 步）
    public const string MagId = "turret_mag";  // 机炮弹匣在物品表（CharacterRigBase.CarryItems）里的 id
    public const string GroundKey = "@ground"; // 任务 target 写这个 = 专门去捡地上的弹匣（chat「捡弹匣」）

    // 一趟补弹的记录（npcId → 这一趟）
    class Trip
    {
        public string npcId;
        public TurretAmmo turret;              // 给哪台炮台补（专门去捡、还没定去哪台 = null）
        public GroundItem ground;              // 要去捡的地上弹匣（去柜子拿 = null）；出发时就认领了
        public CharacterRigBase rig;           // 这个人的角色外观（抱着弹匣的样子由它画）
        public NpcMover mover;                 // 这个人的移动组件（调速度用）
        public bool hasMag;                    // 弹匣在不在他手上
        public Vector3 lastPos;                // 最后一次看到他在哪（万一人物体没了，弹匣掉在这里）
    }
    static readonly Dictionary<string, Trip> _trips = new Dictionary<string, Trip>();

    float _autoTimer;                          // 自动派人：每秒查一次
    static float _pauseLeft;                   // 自动补弹还要暂停几秒（有人在补弹途中倒下时设成 20）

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
        _pauseLeft = 0f;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ===================================================================
    // 给别的脚本问的
    // ===================================================================

    // 这个 NPC 现在是不是抱着弹匣（NpcCombat 用：抱着就不参加战斗、不开枪）
    public static bool IsCarrying(string npcId) => !string.IsNullOrEmpty(npcId) && _trips.TryGetValue(npcId, out Trip t) && t.hasMag;

    // 这一趟还算数吗（D49 修①）：人倒下 / 被打断时 WatchTrips 已经把这一趟作废了（弹匣掉地、日志也打了），
    // NpcTaskRunner 每次等待（走路、拿弹匣、装填）回来都要先问一句，不算数了就马上停，不能再装炮台、不能再打日志。
    public static bool OnTrip(string npcId) => !string.IsNullOrEmpty(npcId) && _trips.ContainsKey(npcId);

    // 弹药柜一共还能放几个（各个柜子的空格加起来；都满 6 个 = 0）
    public static int CabinetSpace()
    {
        int n = 0;
        foreach (AmmoCabinet c in AmmoCabinet.All) if (c != null) n += Mathf.Max(0, AmmoCabinet.Capacity - c.magazines);
        return n;
    }

    // 弹药柜一共有几个弹匣 / 一共能放几个（给提示文字和 NPC 回话用，让他说的是真实数量）
    public static void CabinetTotals(out int mags, out int cap)
    {
        mags = 0; cap = 0;
        foreach (AmmoCabinet c in AmmoCabinet.All) if (c != null) { mags += c.magazines; cap += AmmoCabinet.Capacity; }
    }

    // NPC 脚底的位置（D49 修④）：NPC 物体的位置在脚底上方 0.453（NavMeshAgent 的 baseOffset），弹匣要掉在真正的脚底
    public static Vector3 FeetOf(Transform npc) => npc.TransformPoint(new Vector3(0f, Grenade.FEET_Y, 0f));

    // 这台炮台是不是已经有人在去补的路上
    static bool Taken(TurretAmmo turret)
    {
        foreach (Trip t in _trips.Values) if (t.turret == turret) return true;
        return false;
    }

    // 炮台建好了没有（还在施工的工地不算）
    static bool Built(TurretAmmo t) => t != null && t.GetComponent<ConstructionSite>() == null;

    // 柜子里一共还有几个弹匣，减去「已经有人出发去柜子、还没拿到」的趟数，再加上地上没人认领的弹匣 = 还能再派几趟
    public static int MagazinesFree()
    {
        int n = 0;
        foreach (AmmoCabinet c in AmmoCabinet.All) if (c != null) n += c.magazines;
        foreach (Trip t in _trips.Values) if (!t.hasMag && t.ground == null) n--;   // 这些人到了柜子会拿走一个
        n += GroundItem.CountFree(MagId);                                           // 地上没人认领的弹匣也能拿
        return n;
    }

    // 挑一台「低于 30%」要补的炮台（捡起地上弹匣后用：有就直接去装）。没有返回 null。
    public static TurretAmmo PickLowTurret(Vector3 from)
    {
        TurretAmmo t = PickTurret(from);                           // 子弹最少的那台
        return t != null && t.Fraction < AutoLine ? t : null;
    }

    // 最近的、还有空格的弹药柜（把捡回来的弹匣送回去用）。都满 6 个了返回 null。
    public static AmmoCabinet PickCabinetWithSpace(Vector3 from)
    {
        AmmoCabinet best = null;
        float bestDist = float.MaxValue;
        foreach (AmmoCabinet c in AmmoCabinet.All)
        {
            if (c == null || c.magazines >= AmmoCabinet.Capacity) continue;
            float d = (c.transform.position - from).sqrMagnitude;
            if (d < bestDist) { best = c; bestDist = d; }
        }
        return best;
    }

    // 去哪拿弹匣：在「有弹匣的弹药柜」和「地上没人认领的机炮弹匣」里挑离 from 最近的那个（规则③）。
    // 挑到柜子 → cab 有值；挑到地上的 → ground 有值。两样都没有返回 false。
    public static bool PickSource(Vector3 from, out AmmoCabinet cab, out GroundItem ground)
    {
        cab = PickCabinet(from);
        ground = GroundItem.Nearest(MagId, from);
        if (cab != null && ground != null)                        // 两样都有：比谁近
        {
            float dc = (cab.transform.position - from).sqrMagnitude;
            float dg = (ground.transform.position - from).sqrMagnitude;
            if (dg < dc) cab = null; else ground = null;
        }
        return cab != null || ground != null;
    }

    // 捡起来没地方用吗：没有炮台低于 30%，并且每个弹药柜都满 6 个（按柜子里实际有几个算）
    public static bool NowhereToPut(Vector3 from) => PickLowTurret(from) == null && CabinetSpace() <= 0;

    // 「柜子满了，留在地上」的提示（带上柜子的真实数量）
    public static string FullText()
    {
        CabinetTotals(out int mags, out int cap);
        return LF("fail_pickup_full", mags, cap);
    }

    // 专门去捡（chat「捡弹匣」）现在能不能去：地上有没人认领的弹匣，并且捡起来有地方用（有炮台低于 30%，或者柜子有空格）。
    // 不能去时 failText = 已经翻译好的原因（「柜子满了」会带上柜子的真实数量，D49 修③）。
    public static bool CanPickUp(Vector3 from, out string failText)
    {
        failText = null;
        if (GroundItem.Nearest(MagId, from) == null) { failText = LF("fail_pickup_none"); return false; }
        if (NowhereToPut(from)) { failText = FullText(); return false; }   // 按柜子里实际有几个算：每个柜子都满 6 个才算满
        return true;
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

    // 出发：占住这台炮台（turret 可以是 null = 专门去捡、捡起来再定），别人不会再被派去补同一台；
    // ground 有值 = 去捡这个地上弹匣：先认领，别人不会再去捡同一个
    public static void BeginTrip(string npcId, TurretAmmo turret, NpcMover mover, GroundItem ground = null)
    {
        Ensure();
        EndTrip(npcId, false);                 // 万一上一趟没收拾干净
        if (ground != null) ground.reservedBy = npcId;
        _trips[npcId] = new Trip { npcId = npcId, turret = turret, mover = mover, ground = ground };
    }

    // 捡起弹匣以后才定下给哪台补（专门去捡的那种趟）
    public static void SetTripTurret(string npcId, TurretAmmo turret)
    {
        if (_trips.TryGetValue(npcId, out Trip t)) t.turret = turret;
    }

    // 在柜子前拿 1 个弹匣：柜子少 1 个（规则②：离开柜子就少，不会再退回），角色双手抱起弹匣，开始减速。柜子空了返回 false。
    public static bool TakeMagazine(string npcId, AmmoCabinet cab, Transform npcRoot)
    {
        if (!_trips.TryGetValue(npcId, out Trip t) || cab == null || cab.magazines <= 0) return false;
        cab.SetCount(cab.magazines - 1);       // 柜子里少 1 个（画面上最后一格空出来）
        StartCarrying(t, npcRoot);
        return true;
    }

    // 从地上捡起认领的那个弹匣：地上的拿掉，角色双手抱起。弹匣已经不在了（合雾消失）返回 false。
    public static bool TakeGround(string npcId, Transform npcRoot)
    {
        if (!_trips.TryGetValue(npcId, out Trip t) || t.ground == null) return false;   // ground == null：被雾带走了（Unity 里销毁的物体等于 null）
        t.ground.PickUp();                     // 地上的弹匣拿掉
        t.ground = null;
        StartCarrying(t, npcRoot);
        return true;
    }

    // 拿到弹匣：抱起来 + 减速
    static void StartCarrying(Trip t, Transform npcRoot)
    {
        t.hasMag = true;
        t.rig = npcRoot != null ? npcRoot.GetComponentInChildren<CharacterRigBase>() : null;   // 角色外观（npc1 / npc2 都行）
        if (t.rig != null) t.rig.Carry(MagId);                                       // 双手抱起机炮弹匣（手上有枪会先收回挂载点）
        if (t.mover != null) t.mover.SetSpeedMultiplier(CarrySpeed);
    }

    // 把抱着的弹匣放进弹药柜（捡回来的送回去）：柜子 +1。柜子满了返回 false（弹匣还在手上）。
    public static bool StoreMagazine(string npcId, AmmoCabinet cab)
    {
        if (!_trips.TryGetValue(npcId, out Trip t) || !t.hasMag || cab == null || cab.magazines >= AmmoCabinet.Capacity) return false;
        cab.SetCount(cab.magazines + 1);
        t.hasMag = false;                      // 手上没有了（接着 EndTrip 不会再掉到地上）
        return true;
    }

    // 结束一趟。delivered = true：弹匣已经装进炮台 / 放进柜子；false：没送到 → 手上的弹匣掉在脚下（规则①）。
    // 返回 true = 这一趟确实把弹匣掉在了地上（给日志用）。
    public static bool EndTrip(string npcId, bool delivered)
    {
        if (string.IsNullOrEmpty(npcId) || !_trips.TryGetValue(npcId, out Trip t)) return false;
        _trips.Remove(npcId);
        if (t.ground != null && t.ground.reservedBy == npcId) t.ground.reservedBy = null;   // 还没捡到：认领取消，别人可以去捡
        bool dropped = false;
        if (!delivered && t.hasMag)
        {
            Vector3 feet = t.mover != null ? FeetOf(t.mover.transform) : t.lastPos;       // 掉在脚底（不是物体中心）
            GroundItem.Spawn(MagId, feet);
            dropped = true;
        }
        if (t.rig != null) t.rig.Carry(null);              // 角色放下弹匣（手回到身体两边）
        if (t.mover != null) t.mover.SetSpeedMultiplier(1f);   // 速度恢复
        return dropped;
    }

    // ===================================================================
    // 每帧：收拾出事的趟 + 自动派人
    // ===================================================================
    void Update()
    {
        WatchTrips();

        if (_pauseLeft > 0f) { _pauseLeft -= Time.deltaTime; return; }   // 有人在补弹途中倒下：自动补弹暂停（玩家 chat 叫人照样可以）
        _autoTimer -= Time.deltaTime;          // 世界暂停（开场演出等）时不走
        if (_autoTimer > 0f) return;
        _autoTimer = 1f;
        AutoDispatch();
    }

    static readonly List<string> _ended = new List<string>();

    // 每一趟都看一眼：人倒下 / 任务被取消或换成别的 → 这一趟作废，手上的弹匣掉在脚下（规则①）
    void WatchTrips()
    {
        if (_trips.Count == 0) return;
        _ended.Clear();
        foreach (Trip t in _trips.Values)
        {
            NpcData n = WorldManager.Instance != null ? WorldManager.Instance.GetNpcById(t.npcId) : null;
            NpcTaskRunner r = t.mover != null ? t.mover.GetComponent<NpcTaskRunner>() : null;
            if (t.mover != null) t.lastPos = FeetOf(t.mover.transform);    // 记下他的脚底在哪
            bool alive = n != null && !n.IsDead;
            bool stillOnIt = r != null && r.IsBusy && r.CurrentAction == "reload_turret";
            if (!alive)
            {
                _ended.Add(t.npcId);
                _pauseLeft = DownPauseSeconds;                 // 规则④：补弹途中有人倒下 → 自动补弹暂停 20 秒
            }
            else if (!stillOnIt) _ended.Add(t.npcId);          // 被打断（受惊逃跑、被改派、被叫走）
            else if (t.hasMag && t.mover != null) t.mover.SetSpeedMultiplier(CarrySpeed);   // 别的系统改过速度：抱着弹匣时一直是 −30%
        }
        foreach (string id in _ended)
        {
            NpcData n = WorldManager.Instance != null ? WorldManager.Instance.GetNpcById(id) : null;
            if (EndTrip(id, false) && n != null) Log(n, LF("reload_log_drop", n.npcName));
        }
    }

    // 子弹低于 30% 的炮台：派最近的空闲 NPC 去补（柜子和地上都没有弹匣就不派）
    void AutoDispatch()
    {
        if (WorldManager.Instance == null || WorldManager.Instance.world == null) return;
        foreach (TurretAmmo t in TurretAmmo.All)
        {
            if (!Built(t) || t.holdAutoResupply || t.Fraction >= AutoLine || Taken(t)) continue;
            if (MagazinesFree() <= 0) return;                   // 柜子空了、地上也没有：不派人，炮台照旧显示缺弹
            // 先按离炮台最近的弹匣（柜子或地上）挑人；这个人出发时再在柜子和地上之间挑离他自己最近的（规则③，NpcTaskRunner）
            if (!PickSource(t.transform.position, out AmmoCabinet cab, out GroundItem g)) return;
            Vector3 src = cab != null ? cab.transform.position : g.transform.position;
            NpcData who = PickWorker(src);
            if (who == null) return;                            // 现在没人能去：过一秒再看
            NpcMover mover = NpcView.GetMover(who.id);
            NpcTaskRunner runner = mover != null ? mover.GetComponent<NpcTaskRunner>() : null;
            if (runner == null) continue;
            // 日志写他真正要去的地方（D49 修⑤）：和 NpcTaskRunner 一样，从他现在的位置挑最近的（柜子 / 地上）
            bool toGround = PickSource(mover.transform.position, out AmmoCabinet _, out GroundItem g2) && g2 != null;
            runner.CancelAll();                                 // 手上的活先放下（只会挑空闲的、或者在干领导者 / 自己安排的活的人）
            runner.RunTasks(new List<NpcTask> { new NpcTask { action = "reload_turret", target = t.GetInstanceID().ToString() } });
            Log(who, LF(toGround ? "reload_log_auto_ground" : "reload_log_auto", who.npcName));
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
