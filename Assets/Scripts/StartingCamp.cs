using System.Collections.Generic;
using UnityEngine;
using NavMeshPlus.Components;   // NavMeshModifier：把桌子、武器架、弹药柜占的地方标成"不能走"
using UnityEngine.Rendering;    // SortingGroup：桌子 + 纸 + 电脑当成一组排前后

// ============================================================================
// StartingCamp —— 开局预置营地（方案卡「初始营地与军械」分派第 4 步）
//
// 【它做什么】开局等营地范围（CampZone）算好以后，一次性把「先遣调查站」整套摆好：
//   ① 一圈铁丝网（只空出南边正中的大门），范围马上锁定；
//   ② 建造物（都是「已经建好」的状态，和玩家自己建的一模一样，可以点、可以拆）：
//      AI 终端机、风力发电机 ×2、蓄电池、电线杆 ×3、机炮 ×2（都朝下）、三脚灯 ×3；
//   ③ 电线：风机①② → 蓄电池（双股）、蓄电池 → P1、蓄电池 → P3、P1 → P2（单股）；
//   ④ 摆设（不是建造物）：集装箱、武器架、机炮弹药柜、横 / 竖两张铁桌（桌上的电脑和纸是固定的）、地上 4 张废纸；
//   ⑤ 开局内容：蓄电池 50% 电、弹药柜 2 个机炮弹匣、武器架 AR15 + aba-17 + 3 步枪弹匣 + 2 手枪弹匣 + 1 手雷、
//      左炮台 300 发、右炮台 0 发（开局的缺口）。
// 【坐标】照设计部「提示单_初始基地布局」C 节：从营地左下角量（单位），写的是图的脚底 / 轴心。
//   游戏里铁丝网的东西两边是一排细柱子，立在墙位那一格的正中，所以营地范围横向放宽到 9 格：
//   这样东西两排柱子正好在布局的 x = 0 和 x = 8，南北两边和布局一样（南边网脚 y = 0、北边网脚 y = 5）。
// 【对齐网格】建造物按布局位置放；那一格放不下（被墙或别的东西占了）就往旁边找最近的空位（最多 3 小格）。
//   摆设只占还空着的格子（压到铁丝网的那几格仍算铁丝网，营地照样算围死）。
// 【不做】补弹流程（谁去弹药柜拿弹匣装炮台）——工程里还没有这个流程，见汇报。
// 由 WorldManager 开局自动建（StartingCamp.Ensure）。Inspector 里关掉 presetCamp = 回到原来的开局（自己建营地）。
// ============================================================================
public class StartingCamp : MonoBehaviour
{
    public static StartingCamp Instance { get; private set; }

    // 别的脚本问：开局营地是不是由我来摆（是的话，CampProps 就不再自己摆集装箱）
    public static bool Handles => Instance != null && Instance.presetCamp;

    [Header("开关")]
    [Tooltip("开 = 开局直接给整套先遣调查站营地；关 = 原来的开局（空地，营地自己建）")]
    public bool presetCamp = true;

    [Header("营地范围")]
    [Tooltip("营地范围多大（单位）。9 × 6：东西两排铁丝网柱子正好落在布局的 x = 0 / 8")]
    public Vector2 campSize = new Vector2(9f, 6f);
    [Tooltip("布局的 (0,0) 离营地范围左下角多远（单位）")]
    public Vector2 layoutOffset = new Vector2(0.5f, 0f);

    [Header("开局内容（方案卡数值表）")]
    [Range(0f, 1f)] public float batteryStart = 0.5f;          // 蓄电池开局电量（50%）
    [Range(0, AmmoCabinet.Capacity)] public int cabinetMagazines = 2;   // 弹药柜里几个机炮弹匣
    public int leftTurretRounds = 300;                          // 左炮台开局几发
    public int rightTurretRounds = 0;                           // 右炮台开局几发（0 = 开局的缺口）
    public List<string> rackLongGuns = new List<string> { "aba-ar15" };
    public List<string> rackPistols = new List<string> { "aba-17" };
    public List<string> rackItems = new List<string> { "rifle_mag", "rifle_mag", "rifle_mag", "magazine", "magazine", "grenade" };

    bool _done;
    float _timer;
    Vector3 _o;          // 布局 (0,0) 在世界里的位置
    GridManager _g;

    public static StartingCamp Ensure()
    {
        if (Instance != null) return Instance;
        StartingCamp s = FindFirstObjectByType<StartingCamp>();
        if (s != null) { Instance = s; return s; }
        return new GameObject("StartingCamp").AddComponent<StartingCamp>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update()
    {
        if (_done) return;
        _timer -= Time.unscaledDeltaTime;               // 开场演出时世界是停着的，所以用不受暂停影响的时间
        if (_timer > 0f) return;
        _timer = 0.25f;                                 // 营地范围、地形、建造系统都准备好才开始；没好就 0.25 秒后再看
        if (!presetCamp) { _done = true; return; }
        TryBuild();
    }

    // ===================================================================
    // 一次性摆好整个营地
    // ===================================================================
    void TryBuild()
    {
        CampZone z = CampZone.Instance;
        _g = GridManager.Instance;
        BuildManager bm = BuildManager.Instance;
        if (z == null || !z.Ready || _g == null || bm == null || !TerrainSystem.HasMap) return;   // 还没准备好
        if (Find("wall") == null || Find("terminal") == null) return;                              // 建造数据还没加载

        _done = true;                                   // 不管下面成不成功，都只摆这一次

        // 1. 营地范围：9 × 6，大门固定在南边，马上重划
        z.size = campSize;
        z.fixedGateSide = "south";
        z.RebuildNow();
        if (!z.Ready) { Debug.LogWarning("[StartingCamp] 营地范围没划出来，不摆营地"); return; }

        // 布局的 (0,0) = 营地范围左下角 + 偏移
        Vector3 zoneMin = _g.CellToWorld(z.Origin) - new Vector3(_g.cellSize * 0.5f, _g.cellSize * 0.5f, 0f);
        _o = zoneMin + new Vector3(layoutOffset.x, layoutOffset.y, 0f);

        // 2. 一圈铁丝网（大门那一段不修），然后锁定范围（之后放终端机，范围也不会跟着挪）
        BuildWalls(z);
        z.Lock();

        // 3. 建造物（布局 C 第 2、3、7、10、11、12 项）
        GameObject terminal = PlaceBuilding("terminal", 4.04f, 2.79f, 0);
        GameObject turbine1 = PlaceBuilding(PowerBuildings.TurbineId, 5.35f, 5.00f, 0);
        GameObject turbine2 = PlaceBuilding(PowerBuildings.TurbineId, 7.05f, 5.40f, 0);
        GameObject battery = PlaceBuilding(PowerBuildings.BatteryId, 6.44f, 4.15f, 0);
        GameObject p1 = PlaceBuilding(PowerBuildings.PoleId, 4.00f, 4.20f, 0);
        GameObject p2 = PlaceBuilding(PowerBuildings.PoleId, 1.93f, 2.70f, 0);
        GameObject p3 = PlaceBuilding(PowerBuildings.PoleId, 6.14f, 1.65f, 0);
        // 用电设备多传一个「靠哪根杆供电」：万一原位被占、要往旁边挪，也只挪到这根杆的 7×7 范围里面（审查 1217 第 1 条）
        GameObject turretL = PlaceBuilding(NewBuildings.TurretId, 1.04f, 1.49f, 1, p2);   // 朝向 1 = 朝下（朝外）；P2 供电
        GameObject turretR = PlaceBuilding(NewBuildings.TurretId, 7.00f, 1.49f, 1, p3);   // P3 供电
        GameObject lamp1 = PlaceBuilding(PowerBuildings.LampId, 3.22f, 3.70f, 1, p1);   // 三脚灯①：朝下；P1 供电
        GameObject lamp2 = PlaceBuilding(PowerBuildings.LampId, 2.50f, 2.50f, 0, p2);   // 三脚灯②：朝右（照横桌）；P2 供电
        GameObject lamp3 = PlaceBuilding(PowerBuildings.LampId, 5.66f, 1.60f, 2, p3);   // 三脚灯③：朝左（照地上的废纸）；P3 供电
        if (terminal == null) Debug.LogWarning("[StartingCamp] 终端机没放下");

        // 4. 电线（布局 C 的电线表）
        Link(turbine1, battery);
        Link(turbine2, battery);
        Link(battery, p1);
        Link(battery, p3);
        Link(p1, p2);

        // 5. 开局内容：蓄电池半满、左炮台满、右炮台空（缺口）
        PowerNode bat = battery != null ? battery.GetComponent<PowerNode>() : null;
        if (bat != null) bat.charge = PowerGrid.BatteryCapacity * batteryStart;
        SetRounds(turretL, leftTurretRounds);
        SetRounds(turretR, rightTurretRounds);
        PowerGrid.MarkDirty();                          // 电线、电池都变了：马上重算一次谁有电
        CheckPowered(turretL, turretR, lamp1, lamp2, lamp3);   // 最后核对一遍：开局用电设备都要有电，没电就在控制台报警告

        // 6. 摆设（只占还空着的格子）
        if (CampProps.Instance != null) CampProps.Instance.PlaceAtFoot(W(1.90f, 4.85f));   // 集装箱：左后角，横放
        PlaceRack(0.57f, 3.09f);
        PlaceCabinet(1.57f, 3.11f);
        PlaceTable(false, 2.85f, 2.60f);                // 横铁桌：电脑 + 2 张纸
        PlaceTable(true, 5.32f, 2.79f);                 // 竖铁桌：3 张纸
        FloorPaper("Paper_Report", 4.72f, 2.40f, 20f);  // 地上的废纸 ×4（贴地，在人和建筑下面）
        FloorPaper("Paper_Photo", 4.62f, 2.12f, -35f);
        FloorPaper("Paper_Torn", 5.02f, 2.22f, 65f);
        FloorPaper("Paper_Report_Blood", 4.95f, 1.95f, -10f);

        if (TerrainSystem.Instance != null) TerrainSystem.Instance.RequestRebake();   // 多了挡路的东西：重新烘焙导航
        Debug.Log("[StartingCamp] 开局营地已摆好（布局 C）");
    }

    // ===================================================================
    // 工具
    // ===================================================================

    // 布局坐标（从营地左下角量，单位）→ 世界坐标
    Vector3 W(float x, float y) => _o + new Vector3(x, y, 0f);

    // 按 id 找建造数据
    static BuildableData Find(string id)
    {
        BuildManager bm = BuildManager.Instance;
        if (bm == null || bm.buildables == null) return null;
        foreach (BuildableData d in bm.buildables) if (d != null && d.id == id) return d;
        return null;
    }

    // 一圈铁丝网：每段不是大门的墙位都放一面墙，马上建成
    void BuildWalls(CampZone z)
    {
        BuildableData wall = Find("wall");
        ConstructionManager cm = ConstructionManager.Ensure();
        int n = 0;
        foreach (CampZone.Slot s in z.Slots)
        {
            if (s.gate) continue;
            ConstructionSite site = BuildManager.Instance.PlaceBlueprint(wall, s.center);
            if (site == null) { Debug.LogWarning("[StartingCamp] 这段墙位放不下铁丝网：" + s.side + " #" + s.index); continue; }
            cm.CompleteNow(site);
            n++;
        }
        Debug.Log("[StartingCamp] 铁丝网 " + n + " 段");
    }

    // 放一座建造物并马上建成。(x, y) = 布局里的脚底；facing = 朝向（0 右、1 下、2 左、3 上）。
    // 那一格放不下就往旁边找最近的空位（最多 3 小格）。返回建好的物体（没放下返回 null）。
    // feedPole = 这台设备靠哪根电线杆供电（不填 = 不管）：填了的话，只放在这根杆的供电范围里面。
    GameObject PlaceBuilding(string id, float x, float y, int facing, GameObject feedPole = null)
    {
        BuildableData d = Find(id);
        if (d == null) { Debug.LogWarning("[StartingCamp] 找不到建造数据：" + id); return null; }
        Vector2Int size = d.FootprintSize(_g.cellSize, facing);
        Vector3 center = W(x, y) + new Vector3(0f, size.y * _g.cellSize * 0.5f, 0f);   // 脚底往上半个占地 = 占地中心
        Vector2Int want = _g.WorldToCell(center);

        // 从近到远试周围的格子
        List<Vector2Int> tries = new List<Vector2Int>();
        for (int dx = -3; dx <= 3; dx++)
            for (int dy = -3; dy <= 3; dy++)
                tries.Add(new Vector2Int(dx, dy));
        tries.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
        foreach (Vector2Int off in tries)
        {
            Vector2Int cell = want + off;
            if (feedPole != null)                                                            // 要靠这根杆供电
            {
                Vector3 c = _g.AreaCenter(_g.FootprintOrigin(cell, size), size);             // 放在这里时的占地中心（供电就按它算）
                if (!PowerGrid.PoleCovers(feedPole.transform.position, c)) continue;         // 出了杆的范围 = 会没电，这格不要
            }
            ConstructionSite site = BuildManager.Instance.PlaceBlueprint(d, cell, facing);   // 放不下会返回 null
            if (site == null) continue;
            GameObject go = site.gameObject;
            ConstructionManager.Ensure().CompleteNow(site);                                  // 马上建成
            if (off != Vector2Int.zero) Debug.Log("[StartingCamp] " + d.displayName + " 挪了 (" + off.x + "," + off.y + ") 小格才放下");
            return go;
        }
        Debug.LogWarning("[StartingCamp] " + d.displayName + " 附近 3 小格内都放不下");
        return null;
    }

    // 两个建造物之间接一根线
    static void Link(GameObject a, GameObject b)
    {
        if (a == null || b == null) return;
        PowerGrid.AddLinkDirect(a.GetComponent<PowerNode>(), b.GetComponent<PowerNode>());
    }

    // 核对开局的用电设备：每台都要有一根通着电的电线杆罩着；没有就报警告（说明布局或挪位出了问题）
    static void CheckPowered(params GameObject[] devices)
    {
        foreach (GameObject go in devices)
        {
            PowerNode n = go != null ? go.GetComponent<PowerNode>() : null;   // 这台设备的电力部件
            if (n == null || !n.IsConsumer) continue;                          // 没放下 / 不是靠杆供电的设备：跳过
            PowerGrid.FeederAt(PowerGrid.CenterOf(n), out bool live);          // 按占地中心找供电的杆，live = 有没有电
            if (!live) Debug.LogWarning("[StartingCamp] 开局设备没电（不在通电电线杆的范围里）：" + go.name + " @ " + PowerGrid.CenterOf(n));
        }
    }

    // 设机炮开局的子弹数
    static void SetRounds(GameObject turret, int rounds)
    {
        TurretAmmo ammo = turret != null ? turret.GetComponent<TurretAmmo>() : null;
        if (ammo == null) return;
        ammo.rounds = Mathf.Clamp(rounds, 0, ammo.magazineSize);
        // 开局就低于自动补弹线（= 右炮台的缺口）：这一次不自动派人，等玩家叫人（装上一次以后照常自动补）
        if (ammo.rounds < ammo.magazineSize * TurretResupply.AutoLine) ammo.holdAutoResupply = true;
    }

    // 摆设占地：脚底那一排往上 depthCells 排、宽 widthUnits 单位；只记还空着的格子。
    // 返回占地中心（世界坐标），给挡路方块用。
    Vector3 OccupyFree(Vector3 foot, float widthUnits, int depthCells, string what, out Vector2 boxSize)
    {
        int w = Mathf.Max(1, Mathf.RoundToInt(widthUnits / _g.cellSize));
        Vector2Int footCell = _g.WorldToCell(foot);
        Vector2Int origin = new Vector2Int(footCell.x - (w - 1) / 2, footCell.y);
        Vector2Int size = new Vector2Int(w, Mathf.Max(1, depthCells));
        for (int x = origin.x; x < origin.x + size.x; x++)
            for (int y = origin.y; y < origin.y + size.y; y++)
                if (_g.IsBuildable(x, y)) _g.SetOccupied(x, y, what);   // 铁丝网 / 建筑占着的格子不改
        TerrainSystem.ClearGrass(origin, size);
        boxSize = new Vector2(size.x * _g.cellSize, size.y * _g.cellSize);
        return _g.AreaCenter(origin, size);
    }

    // 看不见的挡路方块（和集装箱、废弃区域的桌子一样的做法）
    static void Block(Transform parent, Vector3 center, Vector2 size)
    {
        GameObject nav = new GameObject("PropNav");
        nav.layer = 2;                                  // Ignore Raycast：不挡鼠标点击
        nav.transform.SetParent(parent, false);
        nav.transform.position = center;
        BoxCollider2D box = nav.AddComponent<BoxCollider2D>();
        box.isTrigger = true;                           // 触发器：不会把人弹开
        box.size = size;
        NavMeshModifier mod = nav.AddComponent<NavMeshModifier>();
        mod.overrideArea = true;
        mod.area = 1;                                   // 1 = Not Walkable
    }

    // ---------------- 武器架 / 弹药柜（布局 C 第 4、5 项）----------------
    void PlaceRack(float x, float y)
    {
        if (CampArt.Load("WeaponRack") == null) return;
        Vector3 foot = W(x, y);
        GameObject go = new GameObject("WeaponRack");
        go.transform.SetParent(transform, false);
        go.transform.position = foot;                   // 图的轴心在脚底正中
        WeaponRack rack = go.AddComponent<WeaponRack>();
        rack.SetContents(rackLongGuns, rackPistols, rackItems);
        rack.SetLight(true);                            // 顶灯耗电 0，一直亮
        Vector3 c = OccupyFree(foot, 1.0f, 2, "武器架", out Vector2 box);
        Block(go.transform, c, box);
    }

    void PlaceCabinet(float x, float y)
    {
        if (CampArt.Load("AmmoCabinet") == null) return;
        Vector3 foot = W(x, y);
        GameObject go = new GameObject("AmmoCabinet");
        go.transform.SetParent(transform, false);
        go.transform.position = foot;
        AmmoCabinet cab = go.AddComponent<AmmoCabinet>();
        cab.SetCount(cabinetMagazines);
        Vector3 c = OccupyFree(foot, 0.88f, 2, "机炮弹药柜", out Vector2 box);
        Block(go.transform, c, box);
    }

    // ---------------- 铁桌（布局 C 第 6、8 项；桌上的东西是固定的，不随机）----------------
    void PlaceTable(bool vertical, float x, float y)
    {
        Sprite sprite = CampArt.Load(vertical ? "Camp_Table_V" : "Camp_Table");
        if (sprite == null) return;
        Vector3 foot = W(x, y);
        // 占地深度和废弃区域的桌子一样：横放 0.6 单位、竖放 = 图高 − 0.6
        float depthUnits = vertical ? Mathf.Max(0.6f, sprite.bounds.size.y - 0.6f) : 0.6f;
        int depthCells = Mathf.Max(1, Mathf.RoundToInt(depthUnits / _g.cellSize));

        GameObject go = new GameObject(sprite.name);
        go.transform.SetParent(transform, false);
        go.transform.position = foot;                   // 图的轴心在桌脚
        SortingGroup group = go.AddComponent<SortingGroup>();
        group.sortingOrder = BuildManager.YSortOrder;   // 桌子 + 纸 + 电脑一组，按桌脚的 Y 和 NPC 比前后
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 0;                            // 组内：桌子最底层
        sr.spriteSortPoint = SpriteSortPoint.Pivot;

        Vector3 c = OccupyFree(foot, sprite.bounds.size.x, depthCells, "铁桌子", out Vector2 box);
        Block(go.transform, c, box);

        if (!vertical)
        {
            AddLaptop(go.transform, new Vector2(-0.184f, 0.616f), c);          // 电脑：标准位置，按桌子占地中心取电（P2 罩着 → 亮屏）
            TablePaper(go.transform, "Paper_Report", 0.28f, 0.66f, 18f, 0.36f, 1);
            TablePaper(go.transform, "Paper_Chart", 0.50f, 0.65f, -22f, 0.36f, 2);
        }
        else
        {
            TablePaper(go.transform, "Paper_Stack", -0.08f, 1.12f, 12f, 0.85f, 1);
            TablePaper(go.transform, "Paper_Photo", 0.12f, 0.98f, -20f, 0.85f, 2);
            TablePaper(go.transform, "Paper_Diagram", -0.05f, 0.75f, 8f, 0.85f, 3);
        }
    }

    // 桌上的一张纸。结构和废弃区域一样：父物体管位置和压扁，子物体管旋转和大小（先转再压扁，才像平躺在桌上）
    static void TablePaper(Transform table, string file, float x, float y, float angle, float squash, int order)
    {
        Sprite s = CampArt.Load(file);
        if (s == null) return;
        Transform holder = new GameObject("Paper_" + file).transform;
        holder.SetParent(table, false);
        holder.localPosition = new Vector3(x, y, 0f);
        holder.localScale = new Vector3(1f, squash, 1f);          // 压扁
        SpriteRenderer sr = new GameObject(file).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(holder, false);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        sr.transform.localScale = new Vector3(1.1f, 1.1f, 1f);    // 缩放 1.1（设计部定）
        sr.sprite = s;
        sr.sortingOrder = order;                                  // 组内：桌子 0 之上
    }

    // 桌上的电脑：用电设备，不接线；按桌子的占地中心判断在不在通电电线杆的范围里（LaptopScreen 管亮屏 / 黑屏）
    static void AddLaptop(Transform table, Vector2 pos, Vector3 tableCenter)
    {
        Sprite off = CampArt.Load("Laptop_Off");
        if (off == null) return;
        SpriteRenderer lap = new GameObject("Laptop").AddComponent<SpriteRenderer>();
        lap.transform.SetParent(table, false);
        lap.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        lap.sprite = off;                                         // 先黑屏，通上电 LaptopScreen 会换成亮屏
        lap.sortingOrder = 10;                                    // 组内：在纸上面
        SpriteRenderer glow = null;
        Sprite glowArt = CampArt.Load("Laptop_Glow");
        if (glowArt != null)
        {
            glow = new GameObject("Laptop_Glow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(lap.transform, false);
            glow.sprite = glowArt;
            glow.sortingOrder = 11;
            RenderMats.MakeUnlit(glow);                           // 不受光：黑暗里屏幕也是亮的
            glow.enabled = false;
        }
        PowerNode pn = lap.gameObject.AddComponent<PowerNode>();
        pn.kind = PowerNodeKind.Laptop;
        pn.hasPowerCenter = true;
        pn.powerCenter = tableCenter;
        LaptopScreen screen = lap.gameObject.AddComponent<LaptopScreen>();
        screen.node = pn;
        screen.body = lap;
        screen.glow = glow;
        screen.offSprite = off;
        screen.onSprite = CampArt.Load("Laptop_On");
    }

    // 地上的废纸：直接贴地（压扁 0.8、缩放 1.1、纸中心 = 坐标），排在地面层（地砖之上、人和建筑之下），没有碰撞，不挡路
    void FloorPaper(string file, float x, float y, float angle)
    {
        Sprite s = CampArt.Load(file);
        if (s == null) return;
        Transform holder = new GameObject("FloorPaper_" + file).transform;
        holder.SetParent(transform, false);
        holder.position = W(x, y);
        holder.localScale = new Vector3(1f, 0.8f, 1f);           // 压扁
        SpriteRenderer sr = new GameObject(file).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(holder, false);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        sr.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        sr.sprite = s;
        sr.sortingOrder = 0;                                      // 地面层：地砖 -1 之上，人和建筑 1 之下
    }
}
