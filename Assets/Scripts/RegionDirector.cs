using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using NavMeshPlus.Components;   // NavMeshModifier：摆设（铁桌子）占的地方标成"不能走"

// ============================================================================
// 区域导演（新地图规则，第 2 步）：营地外是永久的雾，"地图"靠区域一块一块出现。
//   · 区域 = 紧贴营地的一块随机形状（规则生长出来的「格子清单」，见 FindShape；以前是长方形）。生成时这块地的雾散开（FogManager.ClearRegion），
//     里面按种类放资源 / 敌人；过 lifetimeDays 天后雾合上，区域消失（没采完的资源、还活着的敌人一起消失）。
//   · 四种：废弃营地（资源多，没有敌人）/ 怪物巢穴（一群造物 + 矿）/ 其他人类营地（拾荒者 + 木头石头）/
//           ABA 临时指挥部（一个 ABA 清除小组 + 矿）。
//   · 资源只来自区域：旧的整张地图地形生成已经关掉（TerrainSystem.legacyTerrainGeneration）。
//   · 谁决定生成：
//       ① AI 导演（14B）：能生成时，事件类型清单里多出 region_xxx 四种，它选了就生成（AIDirector → EventExecutor → 这里）。
//          AI 只是从清单里选一种，放在哪、放什么全是这里的代码决定（符合"AI 选、代码执行"）。
//       ② 代码保底：每天开始时按 dailyChance 掷一次；连续 forceAfterDays 天没有区域就一定生成一个。
//   · 安全期内（EnemyDirector.safeDays）只出废弃营地，不出带敌人的区域。
// 【生成规则是先定的一版默认值，都在 Inspector 里能改】场景里不用摆：WorldManager 开局自动建一个；
//   想改参数就在场景里建个空物体挂上本脚本（会优先用它）。
// 测试键：F11 = 马上生成一个（Shift+F11 = 让现有的区域马上消失）。原来是 F9，和 AI 调度器调试面板撞键，改到 F11。
// ============================================================================
public enum RegionType { AbandonedCamp, MonsterNest, HumanCamp, AbaPost }

public class RegionDirector : MonoBehaviour
{
    public static RegionDirector Instance { get; private set; }

    [Header("总开关")]
    public bool regionsEnabled = true;
    [Tooltip("开 = 每天按概率自己生成区域（旧规则）。FogCycle（开雾/合雾计时器）运行时会把它关掉，改由计时器开区域")]
    public bool autoDailySpawn = true;

    [Header("什么时候生成 / 消失")]
    [Tooltip("第几天起才会有区域")]
    public int firstRegionDay = 2;
    [Tooltip("同时最多有几个区域")]
    public int maxActiveRegions = 1;
    [Tooltip("上一个区域消失后，至少隔几天才出下一个")]
    public int minGapDays = 1;
    [Tooltip("每天开始时，代码自己生成一个区域的概率（AI 导演另外也能选）")]
    [Range(0f, 1f)] public float dailyChance = 0.6f;
    [Tooltip("连续这么多天没有区域 → 一定生成一个（保底）")]
    public int forceAfterDays = 3;
    [Tooltip("区域存在几天后消失")]
    public int lifetimeDays = 2;

    [Header("各种区域：最早第几天出现 / 被抽中的权重（0 = 不出）")]
    public float abandonedCampWeight = 4f;
    public int monsterNestMinDay = 3;
    public float monsterNestWeight = 2f;
    public int humanCampMinDay = 3;
    public float humanCampWeight = 2f;
    public int abaPostMinDay = 8;
    public float abaPostWeight = 1f;
    [Tooltip("开 = 安全期内只出废弃营地（带敌人的三种要等安全期过了）")]
    public bool hostileOnlyAfterSafePeriod = true;

    [Header("大小（大格，1 大格 = 1 块地砖）")]
    public Vector2Int abandonedCampSize = new Vector2Int(8, 6);
    public Vector2Int monsterNestSize = new Vector2Int(7, 7);
    public Vector2Int humanCampSize = new Vector2Int(8, 6);
    public Vector2Int abaPostSize = new Vector2Int(6, 5);

    [Header("形状（方案卡第 11 条：规则生长，单位 = 大格 = 地砖）")]
    [Tooltip("区域面积最少几格")]
    public int minArea = 36;
    [Tooltip("区域面积最多几格")]
    public int maxArea = 100;
    [Tooltip("最窄处至少几格（区域由这么大的正方形块拼起来，所以哪里都不会比它窄）")]
    public int minWidth = 3;
    // 注意：上面「大小」那几项是旧的矩形区域用的，改成随机形状后暂时不用，先留着不删。

    [Header("测试")]
    [Tooltip("F11 马上生成一个区域；Shift+F11 让现有的区域马上消失")]
    public bool debugKeys = true;

    // 一个正在存在的区域。
    public class Region
    {
        public RegionType type;
        public RectInt cells;                 // 外框（小格）：只用来粗略定位、随机撒点时缩小范围；真正的形状看下面的格子清单
        public List<Vector2Int> tiles;        // 形状：区域占了哪些大格（地砖），按生长的先后顺序排
        public HashSet<Vector2Int> tileSet;   // 同上，查「某块地砖在不在区域里」用
        public HashSet<Vector2Int> smallCells;// 形状展开成小格（雾、摆东西都按小格算）
        public Vector2Int seedTile;           // 生长的起点（贴着领地边的那块地砖）。以后开雾涟漪从这里一圈圈往外扩
        public Texture2D groundTex;           // 底色贴图（区域消失时要一起销毁，不然占内存）
        public string side;                   // 在营地的哪一边：north / south / east / west
        public int fogId;                     // FogManager.ClearRegion 给的编号（消失时用它把雾盖回去）
        public int bornDay, endDay;           // 第几天出现、第几天消失
        public bool warned;                   // 已经提醒过"快消失了"
        public GameObject ground;             // 地面上那层淡淡的底色
        public readonly List<ResourceNode> nodes = new List<ResourceNode>();
        public readonly List<Enemy> enemies = new List<Enemy>();
        public readonly List<GameObject> decor = new List<GameObject>();          // 摆设（铁桌子之类），区域消失时一起拆
        public readonly List<RectInt> decorCells = new List<RectInt>();           // 摆设占的格子，区域消失时还回去
    }

    public readonly List<Region> Active = new List<Region>();

    int _lastDay = -1;          // 上一帧是第几天（用来发现"新的一天开始了"）
    int _lastEndDay = -999;     // 上一个区域是第几天消失的
    int _lastSpawnDay = -999;   // 上一个区域是第几天生成的

    static WorldState World => WorldManager.Instance != null ? WorldManager.Instance.world : null;

    public static RegionDirector Ensure()
    {
        if (Instance != null) return Instance;
        RegionDirector d = FindFirstObjectByType<RegionDirector>();
        if (d != null) { Instance = d; return d; }
        return new GameObject("RegionDirector").AddComponent<RegionDirector>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ============ 每帧：只看"是不是新的一天" ============

    void Update()
    {
        WorldState w = World;
        if (w == null || OpeningDirector.Playing) return;   // 开场演出期间世界静止，不生成

        if (w.day != _lastDay)
        {
            if (_lastDay >= 0) OnNewDay(w);   // 第一次只是记下今天是第几天
            _lastDay = w.day;
        }
        if (debugKeys) DebugKeys(w);
    }

    void OnNewDay(WorldState w)
    {
        // 1. 到期的区域消失；还剩一天的提醒一句
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Region r = Active[i];
            if (w.day >= r.endDay) Expire(r, w);
            else if (!r.warned && w.day >= r.endDay - 1 && r.endDay - r.bornDay >= 2)
            {
                r.warned = true;
                AddEvent(w, LF("region_event_fading", CampZone.SideName(r.side, LanguageGuard.IsJp), Name(r.type)));
            }
        }

        // 2. 代码保底：按概率 / 太久没有 → 生成一个
        if (!autoDailySpawn || !CanSpawn(w)) return;   // 交给开雾计时器时，这里不再自己生成
        bool overdue = w.day - Mathf.Max(_lastSpawnDay, firstRegionDay - 1) >= Mathf.Max(1, forceAfterDays);
        if (overdue || Random.value < dailyChance)
            TrySpawn(PickType(w), w, true);
    }

    // ============ 能不能生成 / 生成哪种 ============

    // 现在能不能生成一个新区域。
    public bool CanSpawn(WorldState w)
    {
        if (!regionsEnabled || w == null) return false;
        if (FogManager.Instance == null || !FogManager.Instance.permanentFog) return false;   // 没开永久雾就没有区域这回事
        if (!TerrainSystem.HasMap || GridManager.Instance == null) return false;
        if (w.day < firstRegionDay) return false;
        if (Active.Count >= Mathf.Max(1, maxActiveRegions)) return false;
        if (w.day - _lastEndDay < minGapDays) return false;
        return true;
    }

    // 这种区域现在允不允许出（天数、安全期、敌人系统开没开）。
    bool Allowed(RegionType t, WorldState w)
    {
        if (Weight(t) <= 0f) return false;
        if (t == RegionType.AbandonedCamp) return true;
        if (EnemyDirector.Instance == null || !EnemyDirector.Instance.enemiesEnabled) return false;   // 敌人系统关着：不出带敌人的
        if (hostileOnlyAfterSafePeriod && EnemyDirector.IsSafePeriod) return false;
        switch (t)
        {
            case RegionType.MonsterNest: return w.day >= monsterNestMinDay;
            case RegionType.HumanCamp: return w.day >= humanCampMinDay;
            default: return w.day >= abaPostMinDay;
        }
    }

    float Weight(RegionType t)
    {
        switch (t)
        {
            case RegionType.AbandonedCamp: return abandonedCampWeight;
            case RegionType.MonsterNest: return monsterNestWeight;
            case RegionType.HumanCamp: return humanCampWeight;
            default: return abaPostWeight;
        }
    }

    Vector2Int SizeOf(RegionType t)
    {
        switch (t)
        {
            case RegionType.AbandonedCamp: return abandonedCampSize;
            case RegionType.MonsterNest: return monsterNestSize;
            case RegionType.HumanCamp: return humanCampSize;
            default: return abaPostSize;
        }
    }

    // 按权重随机挑一种现在允许出的（都不允许时退回废弃营地）。
    RegionType PickType(WorldState w)
    {
        float total = 0f;
        for (int i = 0; i < 4; i++) if (Allowed((RegionType)i, w)) total += Weight((RegionType)i);
        if (total <= 0f) return RegionType.AbandonedCamp;
        float roll = Random.value * total;
        for (int i = 0; i < 4; i++)
        {
            RegionType t = (RegionType)i;
            if (!Allowed(t, w)) continue;
            roll -= Weight(t);
            if (roll <= 0f) return t;
        }
        return RegionType.AbandonedCamp;
    }

    // ============ AI 导演那边 ============

    static string TypeId(RegionType t)
    {
        switch (t)
        {
            case RegionType.AbandonedCamp: return "region_abandoned_camp";
            case RegionType.MonsterNest: return "region_monster_nest";
            case RegionType.HumanCamp: return "region_human_camp";
            default: return "region_aba_post";
        }
    }

    // 区域的名字（当前语言）。
    public static string Name(RegionType t) => L("region_name_" + TypeId(t).Substring("region_".Length));

    // 给 AI 导演的提示词：现在能生成区域时，事件类型清单里多出这几种（不能生成时返回空串，导演就选不到）。
    public static string DirectorTypeLines(bool jp)
    {
        RegionDirector d = Instance;
        WorldState w = World;
        if (d == null || w == null || !d.autoDailySpawn || !d.CanSpawn(w)) return "";   // 开雾计时器接管时，AI 导演暂时不能开区域（MVP 先不接导演）
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        if (d.Allowed(RegionType.AbandonedCamp, w))
            sb.Append(jp ? "  region_abandoned_camp（拠点のそばの霧が晴れ、廃棄された拠点が現れる：資源が残っている）\n"
                         : "  region_abandoned_camp（营地旁的雾散开，露出一处废弃营地：里面有能用的资源）\n");
        if (d.Allowed(RegionType.MonsterNest, w))
            sb.Append(jp ? "  region_monster_nest（拠点のそばの霧が晴れ、怪物の巣が現れる：危険だが鉱石がある）\n"
                         : "  region_monster_nest（营地旁的雾散开，露出一个怪物巢穴：危险，但有矿石）\n");
        if (d.Allowed(RegionType.HumanCamp, w))
            sb.Append(jp ? "  region_human_camp（拠点のそばの霧が晴れ、他の生存者の拠点が現れる）\n"
                         : "  region_human_camp（营地旁的雾散开，露出另一伙幸存者的营地）\n");
        if (d.Allowed(RegionType.AbaPost, w))
            sb.Append(jp ? "  region_aba_post（拠点のそばの霧が晴れ、ABA の臨時指揮所が現れる：武装部隊がいる）\n"
                         : "  region_aba_post（营地旁的雾散开，露出 ABA 的临时指挥部：有武装人员）\n");
        return sb.ToString();
    }

    // AI 导演选了一种区域（EventExecutor 调）。代码照样检查一遍：现在不能生成 / 这种不允许，就不生成（只留下导演那句描述）。
    public bool TriggerFromDirector(string typeId)
    {
        WorldState w = World;
        if (w == null || !autoDailySpawn || !CanSpawn(w)) return false;
        for (int i = 0; i < 4; i++)
        {
            RegionType t = (RegionType)i;
            if (TypeId(t) != typeId) continue;
            if (!Allowed(t, w)) return false;
            return TrySpawn(t, w, false);   // 事件编年史由 EventExecutor 统一记，这里不重复记
        }
        return false;
    }

    // ============ 生成 ============

    // 生成一个区域。record = 自己记进事件编年史（从 EventExecutor 来的由它记）。找不到地方放就返回 false。
    public bool TrySpawn(RegionType type, WorldState w, bool record)
    {
        if (w == null || FogManager.Instance == null || GridManager.Instance == null) return false;
        if (!FindShape(out List<Vector2Int> tiles, out Vector2Int seedTile, out string side)) return false;

        Region r = new Region { type = type, side = side, bornDay = w.day, endDay = w.day + Mathf.Max(1, lifetimeDays) };
        SetShape(r, tiles, seedTile);                                // 记下形状：大格清单、小格清单、外框
        r.fogId = FogManager.Instance.ClearCells(r.smallCells);     // 按格子清单让雾散开
        r.ground = MakeGround(r);
        Populate(r, w);
        Active.Add(r);
        _lastSpawnDay = w.day;

        string text = LF("region_event_appear", CampZone.SideName(side, LanguageGuard.IsJp), Name(type));
        AddEvent(w, text);
        if (HudToasts.Instance != null) HudToasts.Instance.Show("region : " + TypeId(type).Substring("region_".Length), L("region_toast_appear"), Name(type));
        if (record) EventChronicle.Record("other", text, null);
        if (type != RegionType.AbandonedCamp) NpcSecurity.NotifyDanger(8f);   // 旁边冒出危险的地方：大家心里不踏实
        Debug.Log("[Region] 生成 " + type + "，" + r.tiles.Count + " 格，外框 " + r.cells + "（营地" + side + "），第 " + r.endDay + " 天消失");
        return true;
    }

    // ============ 形状：规则生长（方案卡第 11 条）============
    // 全部按「大格」（1 块地砖）算：
    //   1. 随机挑营地的一条边，在边外贴着放一个 minWidth×minWidth 的「种子块」。
    //   2. 反复从已经长出来的某一块旁边，再盖一个同样大的块（必须和那一块挨得够紧），直到面积到随机目标。
    //      整个区域都由这种正方形块拼成，所以哪里都至少 minWidth 格宽：不会长出细触手，也不会只靠一个角连着。
    //   3. 补洞：被区域包住的雾格（包括夹在区域和营地中间的）全部填进区域。
    //   4. 碰到地图边、营地、墙、水、别的区域就换个位置；整轮长不够 minArea 就换一条边重来。

    // 找一个形状。tiles = 区域的大格清单，seedTile = 起点，side = 在营地哪一边。找不到返回 false。
    bool FindShape(out List<Vector2Int> tiles, out Vector2Int seedTile, out string side)
    {
        tiles = null;
        seedTile = default;
        side = "east";
        RectInt camp = FogManager.Instance.CampRect;
        if (camp.width <= 0 || camp.height <= 0) return false;      // 营地范围还没算出来
        int sub = Mathf.Max(1, GridManager.Subdivision);
        // 营地范围换算成大格（只要沾到一点就算营地）
        int cx0 = FloorDiv(camp.xMin, sub), cy0 = FloorDiv(camp.yMin, sub);
        int cx1 = FloorDiv(camp.xMax - 1, sub) + 1, cy1 = FloorDiv(camp.yMax - 1, sub) + 1;
        RectInt campT = new RectInt(cx0, cy0, cx1 - cx0, cy1 - cy0);

        int B = Mathf.Max(2, minWidth);                              // 一块的边长
        int lo = Mathf.Max(B * B, minArea), hi = Mathf.Max(lo, maxArea);

        string[] sides = { "north", "south", "east", "west" };
        for (int i = sides.Length - 1; i > 0; i--)                   // 四条边随机排个顺序
        {
            int j = Random.Range(0, i + 1);
            string tmp = sides[i]; sides[i] = sides[j]; sides[j] = tmp;
        }

        for (int attempt = 0; attempt < 16; attempt++)
        {
            string s = sides[attempt % 4];
            int target = Random.Range(lo, hi + 1);                   // 这次想长多大

            // ① 种子块：贴着营地这条边的外面，沿着边随机错开（但至少有一格和营地挨着）
            Vector2Int o;
            if (s == "east") o = new Vector2Int(campT.xMax, Random.Range(campT.yMin - B + 1, campT.yMax));
            else if (s == "west") o = new Vector2Int(campT.xMin - B, Random.Range(campT.yMin - B + 1, campT.yMax));
            else if (s == "north") o = new Vector2Int(Random.Range(campT.xMin - B + 1, campT.xMax), campT.yMax);
            else o = new Vector2Int(Random.Range(campT.xMin - B + 1, campT.xMax), campT.yMin - B);
            if (!BlockFree(o, B, campT)) continue;

            HashSet<Vector2Int> set = new HashSet<Vector2Int>();
            List<Vector2Int> order = new List<Vector2Int>();         // 按长出来的先后记下每一格
            List<Vector2Int> blocks = new List<Vector2Int> { o };    // 已经盖下的块（左下角）
            AddBlock(set, order, o, B);

            // ② 一块一块往外长
            for (int tries = 0; set.Count < target && tries < 600; tries++)
            {
                Vector2Int n = blocks[Random.Range(0, blocks.Count)] + RandomOffset(B);
                if (!BlockFree(n, B, campT)) continue;
                int add = 0;
                for (int x = 0; x < B; x++) for (int y = 0; y < B; y++) if (!set.Contains(new Vector2Int(n.x + x, n.y + y))) add++;
                if (add == 0 || set.Count + add > hi) continue;      // 没长出新地方 / 会超过最大面积
                AddBlock(set, order, n, B);
                blocks.Add(n);
            }
            if (set.Count < lo) continue;                            // 长不够：换条边重来

            // ③ 补洞（洞里有墙 / 水就放弃这个形状）
            if (!FillHoles(set, order, campT)) continue;

            tiles = order;
            // 起点 = 种子块贴着营地那条边的中间一格
            if (s == "east") seedTile = new Vector2Int(o.x, Mathf.Clamp(o.y + B / 2, campT.yMin, campT.yMax - 1));
            else if (s == "west") seedTile = new Vector2Int(o.x + B - 1, Mathf.Clamp(o.y + B / 2, campT.yMin, campT.yMax - 1));
            else if (s == "north") seedTile = new Vector2Int(Mathf.Clamp(o.x + B / 2, campT.xMin, campT.xMax - 1), o.y);
            else seedTile = new Vector2Int(Mathf.Clamp(o.x + B / 2, campT.xMin, campT.xMax - 1), o.y + B - 1);
            side = s;
            return true;
        }
        return false;
    }

    // 新块相对于某个旧块挪多少：正着挪最多 B 格（刚好贴边，接触面 = 整条边），
    // 斜着挪时另一个方向最多 B-2 格（保证两块的接触面至少 2 格宽，连接处不会变成细脖子）。
    static Vector2Int RandomOffset(int B)
    {
        while (true)
        {
            int dx = Random.Range(-B, B + 1), dy = Random.Range(-B, B + 1);
            int ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
            int big = Mathf.Max(ax, ay), small = Mathf.Min(ax, ay);
            if (big == 0) continue;                                  // 原地不动
            if (big == B && small != 0) continue;                    // 贴边时不能再斜着错开
            if (small > B - 2) continue;                             // 斜着错开太多
            return new Vector2Int(dx, dy);
        }
    }

    // 把一块（左下角 o，边长 B）加进形状。
    static void AddBlock(HashSet<Vector2Int> set, List<Vector2Int> order, Vector2Int o, int B)
    {
        for (int y = 0; y < B; y++)
            for (int x = 0; x < B; x++)
            {
                Vector2Int t = new Vector2Int(o.x + x, o.y + y);
                if (set.Add(t)) order.Add(t);
            }
    }

    // 这一块的每一格都能放区域吗（不在营地里、TileFree）。
    bool BlockFree(Vector2Int o, int B, RectInt campT)
    {
        for (int y = 0; y < B; y++)
            for (int x = 0; x < B; x++)
            {
                Vector2Int t = new Vector2Int(o.x + x, o.y + y);
                if (campT.Contains(t) || !TileFree(t)) return false;
            }
        return true;
    }

    // 这块地砖能不能放进区域：整块在地图里（离边留 1 小格）、不和别的区域重叠、里面没有墙和水（NPC 要能走到每一格）。
    bool TileFree(Vector2Int t)
    {
        GridManager g = GridManager.Instance;
        int sub = Mathf.Max(1, GridManager.Subdivision);
        int x0 = t.x * sub, y0 = t.y * sub;
        if (x0 < 1 || y0 < 1 || x0 + sub > g.gridWidth - 1 || y0 + sub > g.gridHeight - 1) return false;
        foreach (Region o in Active) if (o.tileSet != null && o.tileSet.Contains(t)) return false;
        for (int y = y0; y < y0 + sub; y++)
            for (int x = x0; x < x0 + sub; x++)
            {
                Vector2Int c = new Vector2Int(x, y);
                if (TerrainSystem.IsWall(c) || TerrainSystem.TypeAt(c) == TerrainType.Water) return false;
            }
        return true;
    }

    // 补洞：从外框外面一圈往里灌水（营地和区域都挡水），灌不到的雾格就是洞，全部填进区域。
    // 洞里有放不进区域的地砖（墙、水、别的区域）就返回 false，这个形状不要了。
    bool FillHoles(HashSet<Vector2Int> set, List<Vector2Int> order, RectInt campT)
    {
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        foreach (Vector2Int t in set) { x0 = Mathf.Min(x0, t.x); y0 = Mathf.Min(y0, t.y); x1 = Mathf.Max(x1, t.x); y1 = Mathf.Max(y1, t.y); }
        x0--; y0--; x1++; y1++;                                      // 外框往外多一圈，保证外面是连着的
        int w = x1 - x0 + 1, h = y1 - y0 + 1;
        bool[,] outside = new bool[w, h];
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
            {
                if (x != 0 && y != 0 && x != w - 1 && y != h - 1) continue;   // 只从最外一圈开始灌
                Vector2Int t = new Vector2Int(x0 + x, y0 + y);
                if (set.Contains(t) || campT.Contains(t)) continue;
                outside[x, y] = true;
                q.Enqueue(t);
            }
        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        while (q.Count > 0)
        {
            Vector2Int t = q.Dequeue();
            foreach (Vector2Int d in dirs)
            {
                Vector2Int n = t + d;
                int ix = n.x - x0, iy = n.y - y0;
                if (ix < 0 || iy < 0 || ix >= w || iy >= h || outside[ix, iy]) continue;
                if (set.Contains(n) || campT.Contains(n)) continue;
                outside[ix, iy] = true;
                q.Enqueue(n);
            }
        }
        List<Vector2Int> holes = new List<Vector2Int>();
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
            {
                Vector2Int t = new Vector2Int(x0 + x, y0 + y);
                if (outside[x, y] || set.Contains(t) || campT.Contains(t)) continue;
                if (!TileFree(t)) return false;                      // 洞里是墙 / 水：这个形状不要
                holes.Add(t);
            }
        foreach (Vector2Int t in holes) if (set.Add(t)) order.Add(t);
        return true;
    }

    // 把大格清单存进区域，并展开成小格清单、算出外框。
    static void SetShape(Region r, List<Vector2Int> tiles, Vector2Int seedTile)
    {
        int sub = Mathf.Max(1, GridManager.Subdivision);
        r.tiles = tiles;
        r.tileSet = new HashSet<Vector2Int>(tiles);
        r.seedTile = seedTile;
        r.smallCells = new HashSet<Vector2Int>();
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        foreach (Vector2Int t in tiles)
        {
            for (int y = 0; y < sub; y++)
                for (int x = 0; x < sub; x++)
                    r.smallCells.Add(new Vector2Int(t.x * sub + x, t.y * sub + y));   // 1 块地砖 = sub×sub 个小格
            x0 = Mathf.Min(x0, t.x); y0 = Mathf.Min(y0, t.y); x1 = Mathf.Max(x1, t.x); y1 = Mathf.Max(y1, t.y);
        }
        r.cells = new RectInt(x0 * sub, y0 * sub, (x1 - x0 + 1) * sub, (y1 - y0 + 1) * sub);
    }

    // 向下取整的整数除法（负数也对：-1 / 3 = -1，而不是 0）。
    static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    // 小格范围 [o, o+size) 往外再扩 inset 格，是不是整个都在区域形状里（摆东西时用：离区域的边留余量）。
    static bool InsideShape(Region r, Vector2Int o, Vector2Int size, int inset)
    {
        for (int y = o.y - inset; y < o.y + size.y + inset; y++)
            for (int x = o.x - inset; x < o.x + size.x + inset; x++)
                if (!r.smallCells.Contains(new Vector2Int(x, y))) return false;
        return true;
    }

    // 区域里离边最远的那一小格（摆敌人、ABA 小组的「家」用；形状不规则时外框中心可能在区域外面）。
    static Vector2Int InnerCell(Region r)
    {
        Vector2 sum = Vector2.zero;
        foreach (Vector2Int c in r.smallCells) sum += c;
        Vector2 mid = sum / Mathf.Max(1, r.smallCells.Count);       // 形状的重心
        Vector2Int best = r.cells.position;
        float bestScore = float.MinValue;
        foreach (Vector2Int c in r.smallCells)
        {
            int inset = 0;                                          // 往外几圈还都在区域里（最多看 4 圈，省时间）
            while (inset < 4 && InsideShape(r, c, Vector2Int.one, inset + 1)) inset++;
            float score = inset * 100f - (c - mid).sqrMagnitude;     // 先看离边远不远，再看离重心近不近
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    // 地面上铺一层很淡的底色，跟着区域形状走（一块地砖一个像素的贴图，放大铺满）。以后换成正式的地面美术。
    GameObject MakeGround(Region r)
    {
        GridManager g = GridManager.Instance;
        int sub = Mathf.Max(1, GridManager.Subdivision);
        int tw = r.cells.width / sub, th = r.cells.height / sub;    // 外框有几块地砖宽 / 高
        int tx0 = r.cells.xMin / sub, ty0 = r.cells.yMin / sub;
        Texture2D tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;                           // 不模糊：一格就是一格
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[tw * th];
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
                px[y * tw + x] = r.tileSet.Contains(new Vector2Int(tx0 + x, ty0 + y)) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);   // 区域里白色、外面透明
        tex.SetPixels32(px);
        tex.Apply();
        r.groundTex = tex;

        GameObject go = new GameObject("Region_" + r.type);
        go.transform.SetParent(transform, false);
        go.transform.position = g.AreaCenter(r.cells.position, r.cells.size);
        float tile = sub * g.cellSize;                               // 一块地砖在世界里多大
        go.transform.localScale = new Vector3(tile, tile, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), 1f);   // 1 像素 = 1 单位，再按地砖大小放大
        sr.sortingOrder = -2;                    // 地形贴图（-3）上面、营地地砖和草（-1）下面
        switch (r.type)
        {
            case RegionType.AbandonedCamp: sr.color = new Color(0.62f, 0.58f, 0.48f, 0.22f); break;   // 灰黄：旧水泥地
            case RegionType.MonsterNest: sr.color = new Color(0.50f, 0.22f, 0.42f, 0.26f); break;     // 紫红：巢穴
            case RegionType.HumanCamp: sr.color = new Color(0.55f, 0.42f, 0.26f, 0.22f); break;       // 棕：踩实的土
            default: sr.color = new Color(0.30f, 0.42f, 0.55f, 0.24f); break;                         // 蓝灰：ABA
        }
        return go;
    }

    // 按种类往区域里放东西。
    void Populate(Region r, WorldState w)
    {
        GridManager g = GridManager.Instance;
        Vector3 center = g.CellToWorld(InnerCell(r));   // 形状不规则：用区域里离边最远的那一格当中心（外框中心可能在区域外面）
        switch (r.type)
        {
            case RegionType.AbandonedCamp:
                // 废弃营地：资源最多，没有敌人；留着几张溅了干血的铁桌子（先摆桌子，资源再往空地上撒）
                PlaceTables(r, Random.Range(2, 4));
                Scatter(r, ResourceKind.Tree, 3, 1, 2);
                Scatter(r, ResourceKind.Stone, 3, 1, 2);
                Scatter(r, ResourceKind.Ore, 2, 1, 2);
                Scatter(r, ResourceKind.Grass, 6, 1, 1);
                break;

            case RegionType.MonsterNest:
                // 怪物巢穴：一群造物守着矿
                Scatter(r, ResourceKind.Ore, 4, 1, 2);
                Scatter(r, ResourceKind.Stone, 2, 1, 2);
                int creatures = Random.Range(3, 6);
                for (int i = 0; i < creatures; i++)
                {
                    float roll = Random.value;
                    string id = w.day >= 4 && roll < 0.3f ? "infected" : w.day >= 5 && roll < 0.65f ? "stalker" : "shade";
                    SpawnEnemy(r, id, center);
                }
                break;

            case RegionType.HumanCamp:
                // 其他人类的营地：几个拾荒者（后期带一个拿枪的），周围有木头石头
                Scatter(r, ResourceKind.Tree, 3, 1, 2);
                Scatter(r, ResourceKind.Stone, 2, 1, 2);
                int people = Random.Range(2, 4);
                for (int i = 0; i < people; i++) SpawnEnemy(r, "scavenger", center);
                if (w.day >= 15) SpawnEnemy(r, "raider", center);
                break;

            default:
                // ABA 临时指挥部：一个清除小组（人数用 AbaForce 的 Squad Size），有矿
                Scatter(r, ResourceKind.Ore, 2, 1, 2);
                Scatter(r, ResourceKind.Stone, 2, 1, 1);
                if (NpcNav.Sample(center, 3f, out Vector3 p)) AbaForce.Deploy(p);
                break;
        }
    }

    // 在区域里摆 count 张带干血渍的铁桌子（横放 / 竖放随机）。图在 Resources/CampArt/Camp_Table_Blood、Camp_Table_V_Blood，没有图就不摆。
    // 桌子挡路（NPC 和敌人绕着走），占的格子别的东西放不上来；不挡子弹。离区域的边留 2 格，桌子之间留 2 格。
    void PlaceTables(Region r, int count)
    {
        GridManager g = GridManager.Instance;
        const int Inset = 2, Gap = 2;
        bool placed = false;
        List<RectInt> tables = new List<RectInt>();   // 这个区域摆下的桌子（占了哪些小格）
        for (int i = 0; i < count; i++)
        {
            bool vertical = Random.value < 0.5f;
            Sprite sprite = CampArt.Load(vertical ? "Camp_Table_V_Blood" : "Camp_Table_Blood");
            if (sprite == null) continue;
            // 占地（小格）：宽 = 图的宽；深 = 横放 0.6 格、竖放 = 图的高减去桌子自己的高（约 0.6 格）
            float depthUnits = vertical ? Mathf.Max(0.6f, sprite.bounds.size.y - 0.6f) : 0.6f;
            Vector2Int size = new Vector2Int(
                Mathf.Max(1, Mathf.RoundToInt(sprite.bounds.size.x / g.cellSize)),
                Mathf.Max(1, Mathf.RoundToInt(depthUnits / g.cellSize)));
            for (int attempt = 0; attempt < 48; attempt++)
            {
                Vector2Int o = new Vector2Int(
                    Random.Range(r.cells.xMin + Inset, r.cells.xMax - Inset - size.x + 1),
                    Random.Range(r.cells.yMin + Inset, r.cells.yMax - Inset - size.y + 1));
                if (!InsideShape(r, o, size, Inset)) continue;   // 整张桌子（连同离边的余量）要在区域形状里
                // 连同四周 Gap 格都要是空的（没有建筑、没有别的桌子、不是墙和水）
                if (!g.IsAreaBuildable(new Vector2Int(o.x - Gap, o.y - Gap), new Vector2Int(size.x + Gap * 2, size.y + Gap * 2))) continue;

                g.SetAreaOccupied(o, size, "铁桌子");
                r.decorCells.Add(new RectInt(o.x, o.y, size.x, size.y));
                Vector3 c = g.AreaCenter(o, size);
                float depth = size.y * g.cellSize;
                GameObject go = new GameObject(sprite.name);
                go.transform.SetParent(transform, false);
                go.transform.position = c + new Vector3(0f, -depth * 0.5f, 0f);   // 图的轴心在桌脚：放在占地的下沿
                // 12-16 先遣调查站：桌子、纸、电脑合成一组（SortingGroup），整组按桌脚的 Y 和 NPC 比前后，纸不会浮到人前面
                UnityEngine.Rendering.SortingGroup group = go.AddComponent<UnityEngine.Rendering.SortingGroup>();
                group.sortingOrder = BuildManager.YSortOrder;                     // 12-13：和 NPC / 建筑同层，按 Y 前后遮挡
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = 0;                                              // 组内：桌子最底层（纸 1~3、电脑 10、屏幕光 11）
                sr.spriteSortPoint = SpriteSortPoint.Pivot;                       // 按桌脚（轴心）比前后，不按图片中心
                DecorateTable(go.transform, vertical, c);                         // 12-16：桌上随机摆废纸、横桌 50% 放一台黑屏电脑（c = 桌子占地中心，电脑按它取电）
                tables.Add(new RectInt(o.x, o.y, size.x, size.y));                // 记下来：后面在某张桌子旁边摆三脚灯
                GameObject nav = new GameObject("TableNav");                      // 看不见的方块：这块地不能走
                nav.layer = 2;
                nav.transform.SetParent(go.transform, false);
                nav.transform.position = c;
                BoxCollider2D box = nav.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(size.x * g.cellSize, depth);
                NavMeshModifier mod = nav.AddComponent<NavMeshModifier>();
                mod.overrideArea = true;
                mod.area = 1;                                                     // 1 = Not Walkable
                r.decor.Add(go);
                placed = true;
                break;
            }
        }
        // 12-16：摆了桌子的区域，50% 几率在某张桌子旁 2 格内摆 1 盏三脚灯（朝向随机，区域没电所以开局灭着）
        if (tables.Count > 0 && Random.value < 0.5f) PlaceLampNear(r, tables[Random.Range(0, tables.Count)]);
        if (placed && TerrainSystem.Instance != null) TerrainSystem.Instance.RequestRebake();   // 多了挡路的东西：重新烘焙导航
    }

    // 在桌子旁 2 小格内找一个空格摆三脚灯（不挡路，但占住这一格，免得别的东西叠上来）。找不到就不摆。
    void PlaceLampNear(Region r, RectInt table)
    {
        if (!TripodLamp.HasArt()) return;
        GridManager g = GridManager.Instance;
        const int Reach = 2;                                                   // 离桌子最多几小格
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2Int cell = new Vector2Int(
                Random.Range(table.xMin - Reach, table.xMax + Reach),
                Random.Range(table.yMin - Reach, table.yMax + Reach));
            if (table.Contains(cell)) continue;                                // 不能放在桌子上
            if (!g.IsBuildable(cell.x, cell.y)) continue;                      // 要是空地
            if (!InsideShape(r, cell, Vector2Int.one, 0)) continue;           // 要在区域里面

            g.SetOccupied(cell.x, cell.y, "三脚灯");
            r.decorCells.Add(new RectInt(cell.x, cell.y, 1, 1));
            GameObject lamp = TripodLamp.Create("Lamp_Tripod", transform, Random.Range(0, 4));   // 朝向随机
            lamp.transform.position = g.CellToWorld(cell);                     // 灯脚放在格子中心
            r.decor.Add(lamp);
            return;
        }
    }

    // ---------------- 12-16 先遣调查站：桌上的废纸和电脑（设计部「提示单_先遣调查站素材入游戏」第二节）----------------
    // 纸一共 6 种，其中 4 种有带血版（文件名后面加 _Blood）。同一张桌子上每种最多 1 张，所以「一叠」也最多 1 份。
    static readonly string[] PaperKinds = { "Paper_Chart", "Paper_Diagram", "Paper_Photo", "Paper_Report", "Paper_Stack", "Paper_Torn" };
    static readonly HashSet<string> PaperHasBlood = new HashSet<string> { "Paper_Photo", "Paper_Report", "Paper_Stack", "Paper_Torn" };
    const float PaperMinGap = 0.12f;          // 两张纸的中心至少隔多远（单位）

    // 给一张桌子摆东西。table = 桌子物体（轴心在桌脚中点），vertical = 是不是竖桌。
    // 用的是和区域生成同一个随机数（UnityEngine.Random），所以同一个存档每次摆法一样。
    void DecorateTable(Transform table, bool vertical, Vector3 tableCenter)
    {
        bool bloodTable = table.name.EndsWith("_Blood");        // 桌子是带血版吗（物体名 = 图名）

        // 桌面范围（从桌脚中点量起，单位）：纸的四个角都要在这里面
        float xMin = vertical ? -0.30f : -0.63f;
        float xMax = vertical ? 0.30f : 0.63f;
        float yMin = 0.594f;
        float yMax = vertical ? 1.292f : 0.728f;
        float squash = vertical ? 0.85f : 0.36f;                 // 纸面压扁多少（看起来像平躺在桌面上）

        // 1. 电脑：只有横桌放，50% 几率放 1 台
        bool hasLaptop = false;
        if (!vertical && Random.value < 0.5f)
        {
            Sprite off = CampArt.Load("Laptop_Off");
            if (off != null)
            {
                SpriteRenderer lap = new GameObject("Laptop").AddComponent<SpriteRenderer>();
                lap.transform.SetParent(table, false);
                lap.transform.localPosition = new Vector3(-0.184f, 0.616f, 0f);   // 底座落在桌面左半边；不压扁、不旋转
                lap.sprite = off;                                                // 废弃区域没电：开局一律黑屏
                lap.sortingOrder = 10;                                           // 组内：在纸上面

                // 屏幕发光层（不受光，有电时才显示）：先建好藏起来，以后接电时打开
                Sprite glow = CampArt.Load("Laptop_Glow");
                if (glow != null)
                {
                    SpriteRenderer g = new GameObject("Laptop_Glow").AddComponent<SpriteRenderer>();
                    g.transform.SetParent(lap.transform, false);                 // 和电脑同一个位置（同画布、同轴心）
                    g.sprite = glow;
                    g.sortingOrder = 11;                                         // 叠在电脑上面
                    RenderMats.MakeUnlit(g);                                     // 不受光：黑暗里屏幕也是亮的
                    g.enabled = false;                                           // 现在没电：藏起来
                }
                // 12-16 供电：电脑是用电设备，不接线；按桌子的占地中心判断在不在通电电线杆的范围里
                PowerNode pn = lap.gameObject.AddComponent<PowerNode>();
                pn.kind = PowerNodeKind.Laptop;
                pn.hasPowerCenter = true;
                pn.powerCenter = tableCenter;
                LaptopScreen screen = lap.gameObject.AddComponent<LaptopScreen>();   // 有电亮屏、没电黑屏
                screen.node = pn;
                screen.body = lap;
                screen.glow = lap.transform.Find("Laptop_Glow") != null ? lap.transform.Find("Laptop_Glow").GetComponent<SpriteRenderer>() : null;
                screen.offSprite = off;
                screen.onSprite = CampArt.Load("Laptop_On");
                hasLaptop = true;
                xMin = 0.10f; xMax = 0.60f;                                      // 有电脑：纸只能放右半边
            }
        }

        // 2. 这张桌放几张纸（设计部定的几率）
        int count = PickPaperCount(vertical, hasLaptop);
        if (count <= 0) return;

        // 3. 把 6 种纸打乱顺序，从前往后取（这样同一张桌不会重复）
        List<string> kinds = new List<string>(PaperKinds);
        for (int i = kinds.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            string t = kinds[i]; kinds[i] = kinds[j]; kinds[j] = t;
        }

        List<Vector2> used = new List<Vector2>();                // 已经放下的纸的中心
        int placed = 0;
        foreach (string kind in kinds)
        {
            if (placed >= count) break;
            // 桌子带血时，有带血版的纸 50% 换成带血版
            string file = bloodTable && PaperHasBlood.Contains(kind) && Random.value < 0.5f ? kind + "_Blood" : kind;
            Sprite s = CampArt.Load(file);
            if (s == null) continue;                              // 没有这张图：换下一种
            if (TryPlacePaper(table, s, placed + 1, xMin, xMax, yMin, yMax, squash, used)) placed++;
            else count--;                                         // 随机 10 次还放不下：这张桌就少放一张
        }
    }

    // 按几率表决定放几张纸
    static int PickPaperCount(bool vertical, bool hasLaptop)
    {
        float r = Random.value;                                   // 0~1 的随机数，落在哪一段就是几张
        if (vertical) return r < 0.10f ? 0 : r < 0.55f ? 1 : 2;                            // 竖桌：0 张 10% / 1 张 45% / 2 张 45%
        if (hasLaptop) return r < 0.15f ? 0 : r < 0.70f ? 1 : 2;                           // 横桌有电脑：0 张 15% / 1 张 55% / 2 张 30%
        return r < 0.10f ? 0 : r < 0.45f ? 1 : r < 0.85f ? 2 : 3;                           // 横桌没电脑：0 张 10% / 1 张 35% / 2 张 40% / 3 张 15%
    }

    // 试着在桌面上放一张纸，最多随机 10 次。放下了返回 true。
    // 结构：「Paper_xxx」父物体负责位置和压扁，下面的子物体负责旋转和大小（先转再压扁，才像平躺在桌上）。
    static bool TryPlacePaper(Transform table, Sprite s, int order, float xMin, float xMax, float yMin, float yMax, float squash, List<Vector2> used)
    {
        Vector2 half = s.bounds.extents;                          // 纸的一半宽、一半高（单位，没缩放之前）
        for (int attempt = 0; attempt < 10; attempt++)
        {
            float angle = Random.Range(-25f, 25f);                // 随手扔的角度
            float scale = Random.Range(0.95f, 1.30f);             // 随机大小
            float cos = Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad));
            float sin = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad));
            // 转过、缩放、压扁之后，这张纸实际占的半宽 / 半高
            float ex = (half.x * cos + half.y * sin) * scale;
            float ey = (half.x * sin + half.y * cos) * scale * squash;
            if (ex * 2f > xMax - xMin || ey * 2f > yMax - yMin) continue;   // 这个角度 / 大小放不进桌面：重抽

            // 中心随机，但四个角都要在桌面里
            Vector2 p = new Vector2(Random.Range(xMin + ex, xMax - ex), Random.Range(yMin + ey, yMax - ey));
            bool tooClose = false;
            foreach (Vector2 q in used)
                if (Vector2.Distance(p, q) < PaperMinGap) { tooClose = true; break; }
            if (tooClose) continue;                               // 和别的纸挨太近：重抽
            used.Add(p);

            Transform holder = new GameObject("Paper_" + s.name).transform;
            holder.SetParent(table, false);
            holder.localPosition = p;                             // 位置（从桌脚中点量）
            holder.localScale = new Vector3(1f, squash, 1f);      // 压扁

            SpriteRenderer sr = new GameObject(s.name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(holder, false);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);   // 旋转（在压扁之前）
            sr.transform.localScale = new Vector3(scale, scale, 1f);        // 随机大小
            sr.sprite = s;                                        // 纸的图轴心居中，所以中心就在 p
            sr.sortingOrder = order;                              // 组内：桌子 0 之上，第几张就是几
            return true;
        }
        return false;
    }

    // 在区域里随机撒 count 个资源（边长 sizeMin~sizeMax 小格）。
    // 离区域的边留 2 格、挡路的资源之间留 3 格空地，保证 NPC 走得进去、绕得过去。
    void Scatter(Region r, ResourceKind kind, int count, int sizeMin, int sizeMax)
    {
        const int Inset = 2;
        for (int i = 0; i < count; i++)
        {
            int size = Random.Range(sizeMin, sizeMax + 1);
            for (int attempt = 0; attempt < 48; attempt++)
            {
                int x = Random.Range(r.cells.xMin + Inset, r.cells.xMax - Inset - size + 1);
                int y = Random.Range(r.cells.yMin + Inset, r.cells.yMax - Inset - size + 1);
                Vector2Int o = new Vector2Int(x, y);
                if (!InsideShape(r, o, new Vector2Int(size, size), Inset)) continue;   // 外框里随机，但必须落在区域形状里
                int gap = ResourceInfo.Blocks(kind, size) ? TerrainGenerator.BlockGap : 0;
                if (!AreaFree(o, size, gap)) continue;
                ResourceNode n = TerrainSystem.AddResource(kind, size, o, Random.Range(0, 1024));
                if (n == null) continue;
                r.nodes.Add(n);
                break;
            }
        }
    }

    // 这块地（往外多看 gap 格）上有没有别的挡路资源。草不算。
    static bool AreaFree(Vector2Int origin, int size, int gap)
    {
        for (int y = origin.y - gap; y < origin.y + size + gap; y++)
            for (int x = origin.x - gap; x < origin.x + size + gap; x++)
            {
                ResourceNode other = TerrainSystem.ResourceAt(new Vector2Int(x, y));
                if (other == null) continue;
                bool inside = x >= origin.x && x < origin.x + size && y >= origin.y && y < origin.y + size;
                if (inside || other.Blocks) return false;   // 占地里不能有任何资源；外圈只在意挡路的
            }
        return true;
    }

    // 在区域中心附近放一个敌人（在这一带游荡，以区域中心为家）。
    void SpawnEnemy(Region r, string defId, Vector3 center)
    {
        EnemyDef def = EnemyDefs.Get(defId);
        if (def == null) return;
        GridManager g = GridManager.Instance;
        Vector3 pos = center;                                           // 找不到合适的格子就放在中心
        for (int attempt = 0; attempt < 24; attempt++)                  // 在区域形状里随机挑一格（离边至少 3 小格）
        {
            Vector2Int c = new Vector2Int(Random.Range(r.cells.xMin, r.cells.xMax), Random.Range(r.cells.yMin, r.cells.yMax));
            if (!InsideShape(r, c, Vector2Int.one, 3)) continue;
            pos = g.CellToWorld(c);
            break;
        }
        Enemy e = Enemy.Spawn(def, pos, Enemy.Goal.Wander, center);
        if (e != null) r.enemies.Add(e);
    }

    // ============ 消失 ============

    // 给别的脚本用（FogCycle 合雾时调）：让这个区域马上消失。已经消失了就什么都不做。
    public void ExpireNow(Region r)
    {
        if (r == null || !Active.Contains(r)) return;
        Expire(r, World);
    }

    void Expire(Region r, WorldState w)
    {
        Active.Remove(r);
        _lastEndDay = w != null ? w.day : _lastEndDay;
        if (FogManager.Instance != null) FogManager.Instance.CoverRegion(r.fogId);   // 雾合上

        foreach (ResourceNode n in r.nodes)
            if (n != null && !n.depleted) n.Deplete();        // 没采完的资源一起消失（Deplete 会清占地、重新烘焙导航）
        foreach (Enemy e in r.enemies)
        {
            if (e == null || !e.Alive) continue;              // 死了的自己会淡出
            Enemy.All.Remove(e);                              // 还活着的：跟着区域一起消失
            Destroy(e.gameObject);
        }
        if (r.ground != null)
        {
            SpriteRenderer gsr = r.ground.GetComponent<SpriteRenderer>();
            if (gsr != null && gsr.sprite != null) Destroy(gsr.sprite);   // 运行时做的底色图片也要销毁
            Destroy(r.ground);
        }
        if (r.groundTex != null) Destroy(r.groundTex);       // 底色贴图也销毁
        if (r.decor.Count > 0)                                // 摆设：拆掉、把格子还回去、重新烘焙导航
        {
            foreach (GameObject go in r.decor) if (go != null) Destroy(go);
            if (GridManager.Instance != null)
                foreach (RectInt c in r.decorCells) GridManager.Instance.ClearArea(c.position, c.size);
            if (TerrainSystem.Instance != null) TerrainSystem.Instance.RequestRebake();
        }
        // ABA 小组不跟着消失：他们是来清除一切的，放出来就留在世界里。
        GroundItem.ClearOutsideCamp();                        // 掉在营地外的地上物品（例如机炮弹匣）跟着合雾消失；营地里的留着（5.6 步）

        if (w != null) AddEvent(w, LF("region_event_gone", CampZone.SideName(r.side, LanguageGuard.IsJp), Name(r.type)));
        if (HudToasts.Instance != null) HudToasts.Instance.Show("region : closed", L("region_toast_gone"), Name(r.type));
        Debug.Log("[Region] 消失 " + r.type + " @ " + r.cells);
    }

    // ============ 测试键 ============

    void DebugKeys(WorldState w)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || ChatManager.InputFocused || !kb.f11Key.wasPressedThisFrame) return;   // 按下 F11 才往下走（F9 留给 AI 调度器面板）
        if (FogCycle.Instance != null)                                // 开雾计时器管着区域时，F11 不再生成 / 删除，免得叠出两块或弄丢计时器的区域
        {
            Debug.Log("[Region] 开雾计时器正在管理区域：F11 不生效，请用 F12 切换开雾 / 合雾");
            if (HudToasts.Instance != null) HudToasts.Instance.Show("region : f11", L("region_toast_f11_cycle"), "F12");
            return;
        }
        if (kb.shiftKey.isPressed)
        {
            for (int i = Active.Count - 1; i >= 0; i--) Expire(Active[i], w);   // Shift+F11：现有的区域马上消失
            return;
        }
        // F11：不管天数和间隔，马上生成一个（已经有 maxActiveRegions 个时先让最早的那个消失）
        if (Active.Count >= Mathf.Max(1, maxActiveRegions)) Expire(Active[0], w);
        if (!TrySpawn(PickType(w), w, true)) Debug.LogWarning("[Region] 找不到地方放区域（营地四周都放不下？）");
    }

    // ============ 小工具 ============

    static void AddEvent(WorldState w, string text)
    {
        if (w == null || string.IsNullOrEmpty(text)) return;
        if (EventLogManager.Instance != null) EventLogManager.Instance.AddEvent(w.day, text);
        w.eventLog.Add(new MemoryEntry { day = w.day, content = text });   // NPC 聊天时"最近发生的事"里也会有
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] a) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, a) : key;
}
