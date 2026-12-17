using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;   // SortingGroup：多张图拼成的建筑当成一个整体排前后

// ============================================================================
// 12-12 新建造物（方案卡「建筑素材导入与数值」第 1 步 + 设计部提示单「建造物素材导入」）
//   运行时生成，不用在 Project 里建资产（写法同 PowerBuildings）：
//     ABA61-A 机炮（防御，四朝向，放置时按 R 转）、沙墙（防御，挡路）、瞭望塔（防御）、信号稳定器（基础）
//   倒刺圈、水管：每格一座（1×1），在蓝图里拖一下拉一排，外观由 PathPiece 按邻居自动拼。
//   风力发电机、蓄电池的新图在 PowerBuildings 里换；电线的新画法在 PowerGrid（电线不是建造物，用电线工具连）。
//   【这一步只导入 + 数值 + 能放置】数值都填在 BuildableData 上（Play 时在 BuildManager 的 Buildables 列表里能看到），
//   功能（机炮打怪、耗电、沙墙挡子弹、瞭望塔射程……）第 2 步接。
//   造价先用「零件」占位（资源系统没定）。
// ============================================================================
public static class NewBuildings
{
    public const string TurretId = "turret_aba61a";
    public const string SandWallId = "sand_wall";
    public const string WatchTowerId = "watch_tower";
    public const string StabilizerId = "signal_stabilizer";
    public const string BarbedId = "barbed_coil";
    public const string PipeId = "pipe";

    const string Art = "BuildingArt/";
    static GameObject _holder;                                              // 模板的父物体（关着的，模板本身看不见）
    static readonly Dictionary<string, BuildableData> _data = new Dictionary<string, BuildableData>();

    // 把新建造物追加到建造菜单列表里（BuildManager.Awake 调用）。同 id 已经有了就不重复加。
    public static BuildableData[] AppendTo(BuildableData[] list)
    {
        List<BuildableData> result = new List<BuildableData>();
        HashSet<string> ids = new HashSet<string>();
        if (list != null)
            foreach (BuildableData b in list)
                if (b != null) { result.Add(b); ids.Add(b.id); }
        foreach (BuildableData b in Create())
            if (b != null && !ids.Contains(b.id)) result.Add(b);
        return result.ToArray();
    }

    static List<BuildableData> Create()
    {
        List<BuildableData> list = new List<BuildableData>();
        list.Add(Turret());
        list.Add(SandWall());
        list.Add(WatchTower());
        list.Add(Stabilizer());
        list.Add(BarbedCoil());
        list.Add(Pipe());
        return list;
    }

    // 通用：新建一份数据
    static BuildableData NewData(string id, string zh, string ja, BuildCategory cat, int w, int h, bool blocks, Sprite sprite)
    {
        BuildableData d = ScriptableObject.CreateInstance<BuildableData>();
        d.name = id;
        d.id = id;
        d.displayName = zh;
        d.displayNameJa = ja;
        d.sprite = sprite;
        d.autoFootprint = false;           // 占地按提示单写死（图比占地高）
        d.width = w;
        d.height = h;
        d.blocksMovement = blocks;
        d.buildTime = 2f;
        d.buildCategory = cat;
        d.requiredTier = 0;                // 先不卡终端机等级，方便测试（解锁条件方案部没定）
        d.category = BuildableCategory.Other;
        return d;
    }

    // 通用：模板物体（放在关着的父物体下面；Instantiate 出来的副本是开着的）
    static GameObject NewTemplate(string id, Vector2 colliderSize)
    {
        if (_holder == null)
        {
            _holder = new GameObject("NewBuildingTemplates");
            _holder.SetActive(false);
        }
        GameObject go = new GameObject(id);
        go.transform.SetParent(_holder.transform, false);
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = colliderSize;                                            // 挡路 / 点击范围 = 占地
        return go;
    }

    // 1 小格多大（世界单位）
    static float Cell => GridManager.Instance != null ? GridManager.Instance.cellSize : 1f / 3f;

    // ---------------- ABA61-A 机炮 ----------------
    static BuildableData Turret()
    {
        if (_data.TryGetValue(TurretId, out BuildableData c) && c != null && c.prefab != null) return c;
        BuildableData d = NewData(TurretId, "ABA61-A 机炮", "ABA61-A 機関砲", BuildCategory.Defense, 3, 3, true,
                                  Resources.Load<Sprite>(Art + "Turret_ABA61A/Turret_ABA61A_IconH"));
        d.spriteVertical = Resources.Load<Sprite>(Art + "Turret_ABA61A/Turret_ABA61A_IconV");
        d.rotatable = true;                                                 // 放置时按 R 转：右 → 下 → 左 → 上
        d.costParts = 10; d.maxHp = 200f;
        d.powerIdle = -0.5f; d.powerActive = -2f;                           // 待机 / 开火耗电
        d.turretDamage = 18f; d.turretRpm = 900f; d.turretRangeCells = 12f; d.turretSpinUp = 0.4f;
        d.turretAmmoBox = 300; d.turretArc = 90f; d.turretTurnSpeed = 120f;
        d.category = BuildableCategory.Defense;

        GameObject go = NewTemplate(TurretId, new Vector2(3, 3) * Cell);
        TurretAnim t = go.AddComponent<TurretAnim>();                        // 动画自己拼图（横向 / 纵向两套，按朝向切换）
        t.centerOnFootprint = true;                                         // 本物体在占地中心
        t.spinUpTime = d.turretSpinUp;
        t.fireRate = d.turretRpm / 60f;
        TurretAmmo ammo = go.AddComponent<TurretAmmo>();                     // 弹量：1 个弹匣 = 300 发，补弹 = 换弹匣（D36）
        ammo.magazineSize = d.turretAmmoBox;
        ammo.rounds = d.turretAmmoBox;                                      // 刚建好是满的
        PowerNode pn = go.AddComponent<PowerNode>();                         // 12-16：机炮靠电线杆供电（不接线，在通电杆的范围里就有电）
        pn.kind = PowerNodeKind.Turret;
        pn.turret = t;                                                      // 有电 / 没电交给机炮动画（没电不能开火）
        d.prefab = go;
        _data[TurretId] = d;
        return d;
    }

    // ---------------- 沙墙（挡路，也挡射击线）----------------
    static BuildableData SandWall()
    {
        if (_data.TryGetValue(SandWallId, out BuildableData c) && c != null && c.prefab != null) return c;
        Sprite sp = Resources.Load<Sprite>(Art + "SandWall");
        BuildableData d = NewData(SandWallId, "沙墙", "土嚢壁", BuildCategory.Defense, 3, 1, true, sp);
        d.costParts = 2; d.maxHp = 300f; d.blocksShots = true;
        d.category = BuildableCategory.Defense;
        GameObject go = NewTemplate(SandWallId, new Vector2(3f * Cell, Cell));
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();             // 图的轴心 = 占地中心
        sr.sprite = sp;
        d.prefab = go;
        _data[SandWallId] = d;
        return d;
    }

    // ---------------- 瞭望塔（按 PSD 图层拼：墙、梯子、护栏前后、地板，以后人能站在护栏中间）----------------
    const float TowerPpu = 1019.643f;
    static readonly Vector2 TowerGroundPx = new Vector2(1028.5f, 2915f);    // 塔脚底中心（PSD 像素）
    struct TowerPart { public string name; public RectInt rect; public int order; }
    static readonly TowerPart[] TowerParts =
    {
        new TowerPart { name = "Wall",       rect = new RectInt(443, 656, 1171, 2113), order = 0 },   // 墙体
        new TowerPart { name = "LadderBack", rect = new RectInt(783, 534, 409, 2363),  order = 1 },   // 后面的梯子（虚一点那张）
        new TowerPart { name = "RailBack",   rect = new RectInt(360, 74, 1347, 422),   order = 2 },   // 护栏（后）
        new TowerPart { name = "Floor",      rect = new RectInt(345, 427, 1369, 623),  order = 3 },   // 地板
        new TowerPart { name = "RailFront",  rect = new RectInt(343, 60, 1370, 1000),  order = 4 },   // 护栏（前）
        new TowerPart { name = "Ladder",     rect = new RectInt(792, 478, 440, 2437),  order = 5 },   // 前面的梯子
    };

    static BuildableData WatchTower()
    {
        if (_data.TryGetValue(WatchTowerId, out BuildableData c) && c != null && c.prefab != null) return c;
        BuildableData d = NewData(WatchTowerId, "瞭望塔", "見張り塔", BuildCategory.Defense, 4, 3, true,
                                  Resources.Load<Sprite>(Art + "WatchTower/WatchTower_Icon"));
        d.costParts = 6; d.maxHp = 250f;
        d.standCapacity = 1; d.rangeMultiplier = 1.5f; d.shootOverWalls = true;
        d.category = BuildableCategory.Defense;
        GameObject go = NewTemplate(WatchTowerId, new Vector2(4f * Cell, 3f * Cell));
        go.AddComponent<SortingGroup>();                                    // 几张图一起和别的东西排前后
        float groundY = -1.5f * Cell;                                       // 脚底 = 占地下沿（占地 3 小格深）
        foreach (TowerPart p in TowerParts)
        {
            Sprite sp = Resources.Load<Sprite>(Art + "WatchTower/WatchTower_" + p.name);
            if (sp == null) continue;
            GameObject part = new GameObject(p.name);
            part.transform.SetParent(go.transform, false);
            // 图的轴心在左上角：放在它在 PSD 里的左上角位置
            part.transform.localPosition = new Vector3((p.rect.x - TowerGroundPx.x) / TowerPpu, -(p.rect.y - TowerGroundPx.y) / TowerPpu + groundY, 0f);
            SpriteRenderer sr = part.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = p.order;
        }
        d.prefab = go;
        _data[WatchTowerId] = d;
        return d;
    }

    // ---------------- 信号稳定器（圈地功能在开雾第 3 步做；这次只导入 + 数值）----------------
    static BuildableData Stabilizer()
    {
        if (_data.TryGetValue(StabilizerId, out BuildableData c) && c != null && c.prefab != null) return c;
        Sprite sp = Resources.Load<Sprite>(Art + "SignalStabilizer");
        BuildableData d = NewData(StabilizerId, "信号稳定器", "信号安定器", BuildCategory.Basic, 3, 2, true, sp);
        d.costParts = 8; d.maxHp = 150f; d.powerActive = -1f;              // 持续耗电 −1
        GameObject go = NewTemplate(StabilizerId, new Vector2(3f * Cell, 2f * Cell));
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();             // 图的轴心 = 占地中心
        sr.sprite = sp;
        d.prefab = go;
        _data[StabilizerId] = d;
        return d;
    }

    // ---------------- 倒刺圈（每格一座，拖一下拉一排；不挡路，减速 + 伤害第 2 步接）----------------
    static BuildableData BarbedCoil()
    {
        if (_data.TryGetValue(BarbedId, out BuildableData c) && c != null && c.prefab != null) return c;
        BuildableData d = NewData(BarbedId, "倒刺圈", "有刺鉄線", BuildCategory.Defense, 1, 1, false,
                                  Resources.Load<Sprite>(Art + "BarbedCoil"));
        d.costParts = 1; d.maxHp = 50f;                                     // 价格 / 耐久都是「每一段」
        d.slowPercent = 0.5f; d.damagePerSecond = 2f;
        d.category = BuildableCategory.Defense;
        GameObject go = NewTemplate(BarbedId, new Vector2(Cell, Cell));
        go.AddComponent<PathPiece>().kind = PathPiece.Kind.Barbed;          // 外观按左右上下邻居自动拼
        d.prefab = go;
        _data[BarbedId] = d;
        return d;
    }

    // ---------------- 水管（每格一节，自动挑直管 / L / T / 十字接口；装饰）----------------
    static BuildableData Pipe()
    {
        if (_data.TryGetValue(PipeId, out BuildableData c) && c != null && c.prefab != null) return c;
        BuildableData d = NewData(PipeId, "水管", "水道管", BuildCategory.Basic, 1, 1, false,
                                  Resources.Load<Sprite>(Art + "Pipe/Pipe_L"));
        d.costParts = 0;
        d.buildTime = 1f;
        d.category = BuildableCategory.Decoration;
        GameObject go = NewTemplate(PipeId, new Vector2(Cell, Cell));
        go.AddComponent<PathPiece>().kind = PathPiece.Kind.Pipe;
        d.prefab = go;
        _data[PipeId] = d;
        return d;
    }
}
