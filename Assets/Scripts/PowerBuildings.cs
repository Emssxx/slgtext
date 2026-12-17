using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;   // SortingGroup：风力发电机的塔和叶片当成一个整体排序（始终在 NPC 下面）

// 电力 / 气温 / 水源相关的建筑（运行时生成，不用在 Project 里建资产）：
//   风力发电机（电力类，不需要终端机）、蓄电池（电力类，需要终端机 Lv1）、营地加温器、营地降温器（生活类，需要终端机 Lv1）、
//   雨水收集器、水源净化器（生产类，不需要终端机；净化器要接电）。
// 图片是代码画的像素图；以后有美术素材时，建同名的 BuildableData 资产拖进 BuildManager.buildables 即可
// （id 相同的资产优先，这里就不再重复添加）。
// 风力发电机已经有美术图：Resources/BuildingArt/WindTurbine_*.png（找不到时自动退回像素图）。
public static class PowerBuildings
{
    public const string TurbineId = "wind_turbine";
    public const string BatteryId = "power_battery";
    public const string HeaterId = "camp_heater";
    public const string CoolerId = "camp_cooler";
    public const string CollectorId = "rain_collector";
    public const string PurifierId = "water_purifier";
    public const string PoleId = "power_pole";             // 电线杆（12-16，v3 图）
    public const string LampId = "tripod_lamp";            // 三脚架探照灯（12-16，v5 图）

    // 三脚灯的数值（提示单；demo 先不考虑消费，造价填 0，以后改这里）
    public static int LampCostParts = 0;                   // 造价（初稿 2 零件）
    public static float LampMaxHp = 40f;                   // 耐久

    // 电线杆的图（v3，PPU 1003.81，轴心在杆脚，高 2.10 单位，原尺寸不缩小）
    const string ArtPole = "BuildingArt/PowerPole";
    static readonly Vector3 PoleLampPos = new Vector3(0.077f, 2.049f, 0f);          // 状态灯小窗（相对杆脚）
    static readonly Color PoleLampColor = new Color(0x9F / 255f, 0xE8 / 255f, 0xC0 / 255f);   // #9FE8C0 淡绿
    static readonly Color PoleCoverColor = new Color(0x3A / 255f, 0x3C / 255f, 0x42 / 255f);  // #3A3C42 没电时的暗块

    // 风力发电机的美术图（Resources 里的路径）
    const string ArtTurbineBase = "BuildingArt/WindTurbine_Base";      // 塔身（轴心 = 底座占地的正中）
    const string ArtTurbineBlades = "BuildingArt/WindTurbine_Blades";  // 叶片 + 中间的钉子（轴心 = 钉子中心，绕它转）
    const string ArtTurbineIcon = "BuildingArt/WindTurbine_Icon";      // 整台风机（建造菜单图标 / 摆放预览）
    static readonly Vector3 TurbineHub = new Vector3(-0.0183f, 1.5053f, 0f);  // 钉子相对底座中心的位置（单位）。12-12 换成新风机图（风力发电机 2.PSD）后重新量的
    // 蓄电池的美术图（12-12 新图：蓄电池.PSD；轴心 = 占地 2×2 的中心）。找不到就用下面的像素图
    const string ArtBattery = "BuildingArt/Battery";
    static readonly Vector3 BatteryGlowPos = new Vector3(0.164f, -0.010f, 0f);   // 电池罐中心（蓝色电流）相对占地中心的位置

    static GameObject _holder;   // 模板的父物体（关着的，所以模板不会出现在场景里）
    static Sprite _outline;
    static readonly Dictionary<string, BuildableData> _data = new Dictionary<string, BuildableData>();

    // 12-13（方案卡「12-12 截图问题修正」第 2 条）：风力发电机周围 1 小格内不能再建发电机（免得叠成一团）。
    // 要放的是发电机时：和已有的发电机（建好的 + 施工中的）、以及这份蓝图里已经画的发电机，中间至少空 1 小格。
    // data 不是发电机 → 不限制。bp 可以是 null（不看蓝图）。
    public static bool TurbineTooClose(BuildableData data, Vector2Int origin, Vector2Int size, Blueprint bp)
    {
        if (data == null || data.id != TurbineId) return false;
        foreach (BuildingFootprint fp in BuildingFootprint.All)
        {
            if (fp == null) continue;
            PowerNode n = fp.GetComponent<PowerNode>();
            if (n == null || n.kind != PowerNodeKind.Turbine) continue;
            if (Near(origin, size, fp.origin, fp.size)) return true;
        }
        if (bp != null)
            foreach (BlueprintItem it in bp.items)
                if (it != null && it.buildId == TurbineId && Near(origin, size, it.origin, it.size)) return true;
        return false;
    }

    // 两块地之间有没有隔着至少 1 小格（把 b 往外扩 1 格，看和 a 重不重叠）
    static bool Near(Vector2Int ao, Vector2Int asz, Vector2Int bo, Vector2Int bsz)
    {
        return ao.x < bo.x + bsz.x + 1 && bo.x - 1 < ao.x + asz.x && ao.y < bo.y + bsz.y + 1 && bo.y - 1 < ao.y + asz.y;
    }

    // 把这些建筑追加到建造菜单列表里（BuildManager.Awake 调用）。
    public static BuildableData[] AppendTo(BuildableData[] list)
    {
        List<BuildableData> result = new List<BuildableData>();
        HashSet<string> ids = new HashSet<string>();
        if (list != null)
            foreach (BuildableData b in list)
                if (b != null) { result.Add(b); ids.Add(b.id); }
        foreach (BuildableData b in Create())
            if (!ids.Contains(b.id)) result.Add(b);
        return result.ToArray();
    }

    static List<BuildableData> Create()
    {
        List<BuildableData> list = new List<BuildableData>();
        list.Add(Get(TurbineId, "风力发电机", "風力発電機", PowerNodeKind.Turbine, BuildCategory.Power, 0, TurbineSprite()));
        list.Add(Get(BatteryId, "蓄电池", "蓄電池", PowerNodeKind.Battery, BuildCategory.Power, 1, BatterySprite()));
        // 方案卡「建筑素材导入与数值」的数值（12-12）。这一步只记数字，发电量 / 储电量的实际结算还用 PowerGrid 原来的值，第 2 步再接
        BuildableData t = _data[TurbineId];
        t.costParts = 5; t.maxHp = 100f; t.powerByWind = new float[] { 0.1f, 3f, 6f, 10f };   // 微风 / 中风 / 大风 / 亚空间风暴
        BuildableData b = _data[BatteryId];
        b.costParts = 4; b.maxHp = 120f; b.powerStorage = 50f;
        if (Resources.Load<Sprite>(ArtPole) != null) list.Add(Pole());   // 电线杆（图在才加）
        if (TripodLamp.HasArt()) list.Add(Lamp());                       // 三脚架探照灯（图在才加）
        list.Add(Get(HeaterId, "营地加温器", "拠点ヒーター", PowerNodeKind.Heater, BuildCategory.Living, 1, BoxSprite(true)));
        list.Add(Get(CoolerId, "营地降温器", "拠点クーラー", PowerNodeKind.Cooler, BuildCategory.Living, 1, BoxSprite(false)));
        list.Add(Get(CollectorId, "雨水收集器", "雨水タンク", null, BuildCategory.Production, 0, CollectorSprite()));
        list.Add(Get(PurifierId, "水源净化器", "浄水器", PowerNodeKind.Purifier, BuildCategory.Production, 0, PurifierSprite()));
        return list;
    }

    static BuildableData Get(string id, string zh, string ja, PowerNodeKind? kind, BuildCategory cat, int tier, Sprite sprite)
    {
        if (_data.TryGetValue(id, out BuildableData cached) && cached != null && cached.prefab != null) return cached;
        BuildableData d = ScriptableObject.CreateInstance<BuildableData>();
        d.id = id;
        d.displayName = zh;
        d.displayNameJa = ja;
        d.sprite = sprite;
        d.blocksMovement = true;
        d.buildTime = 2f;
        d.buildCategory = cat;
        d.requiredTier = tier;
        d.category = BuildableCategory.Other;
        if (id == TurbineId && HasTurbineArt())                         // 风力发电机有美术图时：
        {
            d.autoFootprint = false;                                    // 占地不按图片大小算（图很高，只算底座）
            d.width = 1;                                                // 占 1 小格宽
            d.height = 1;                                               // 占 1 小格高
            Sprite icon = Resources.Load<Sprite>(ArtTurbineIcon);       // 整台风机的图
            if (icon != null) d.sprite = icon;                          // 菜单图标和摆放预览用它（带叶片）
        }
        if (id == BatteryId && Resources.Load<Sprite>(ArtBattery) != null)   // 蓄电池有美术图时：占 2×2 小格（提示单）
        {
            d.autoFootprint = false;
            d.width = 2;
            d.height = 2;
        }
        d.prefab = MakeTemplate(id, kind, sprite);
        _data[id] = d;
        return d;
    }

    // ---------------- 电线杆（12-16 供电规则 + 设计部提示单「先遣调查站素材入游戏」第四节）----------------
    //   占 1 小格、不挡路（NPC 能从旁边走过）、造价 1 零件、耐久 100（PowerGrid.PoleMaxHp）；
    //   不发电不存电：一是中继（把线架起来拉远），二是给周围 7×7 小格里的用电设备供电（PowerGrid 里算）。
    //   杆顶状态灯：有电 = 小窗原色 + 淡绿小光；没电 = 盖一块暗色小方块、关光。
    static BuildableData Pole()
    {
        if (_data.TryGetValue(PoleId, out BuildableData cached) && cached != null && cached.prefab != null) return cached;
        Sprite art = Resources.Load<Sprite>(ArtPole);
        BuildableData d = ScriptableObject.CreateInstance<BuildableData>();
        d.name = PoleId;
        d.id = PoleId;
        d.displayName = "电线杆";
        d.displayNameJa = "電柱";
        d.sprite = art;
        d.autoFootprint = false;                 // 图很高，占地只算杆脚那 1 小格
        d.width = 1;
        d.height = 1;
        d.blocksMovement = false;                // 不挡路（不烘进导航障碍，子弹也能飞过去）
        d.buildTime = 1f;
        d.buildCategory = BuildCategory.Power;
        d.requiredTier = 0;
        d.category = BuildableCategory.Other;
        d.costParts = 1;
        d.maxHp = PowerGrid.PoleMaxHp;

        if (_holder == null) { _holder = new GameObject("PowerBuildingTemplates"); _holder.SetActive(false); }
        GameObject go = new GameObject(PoleId);
        go.transform.SetParent(_holder.transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = art;                         // 原尺寸，不缩放
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();   // 只用来点选（不挡路，因为 blocksMovement = false）
        col.size = new Vector2(0.3f, 0.3f);
        PowerNode node = go.AddComponent<PowerNode>();
        node.kind = PowerNodeKind.Pole;

        // 没电时的暗块：盖在小窗上（0.030 × 0.026 单位，顺时针约 20° 跟小窗斜度对齐）
        GameObject cover = new GameObject("StatusOff");
        cover.transform.SetParent(go.transform, false);
        cover.transform.localPosition = PoleLampPos;
        cover.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        cover.transform.localScale = new Vector3(0.030f, 0.026f, 1f);
        SpriteRenderer csr = cover.AddComponent<SpriteRenderer>();
        csr.sprite = WhiteSprite();
        csr.color = PoleCoverColor;
        csr.sortingOrder = 5;                    // 在杆图上面（建好后整根杆在一个 SortingGroup 里，这里只管杆内部的前后）
        node.offCover = cover;

        // 有电时的小光（#9FE8C0，亮度 0.5，半径 0.15）。不是 URP 时没有灯，就只靠暗块显示
        UnityEngine.Rendering.Universal.Light2D lamp = WorldLighting.CreatePoint("StatusLight", go.transform, PoleLampColor, 0.5f, 0.15f, 360f);
        if (lamp != null)
        {
            lamp.transform.localPosition = PoleLampPos;
            lamp.enabled = false;                // 一开始没电
            node.onLight = lamp;
        }

        d.prefab = go;
        _data[PoleId] = d;
        return d;
    }

    // ---------------- 三脚架探照灯（12-16，提示单第三节）----------------
    //   占 1 小格、不挡路、能按 R 转朝向（右 → 下 → 左 → 上）；有电就亮、没电就灭（样子和灯光见 TripodLamp）。
    static BuildableData Lamp()
    {
        if (_data.TryGetValue(LampId, out BuildableData cached) && cached != null && cached.prefab != null) return cached;
        BuildableData d = ScriptableObject.CreateInstance<BuildableData>();
        d.name = LampId;
        d.id = LampId;
        d.displayName = "三脚架探照灯";
        d.displayNameJa = "三脚架投光器";
        d.sprite = TripodLamp.LoadSprite(1, "Off");      // 菜单图标：朝下那张
        d.autoFootprint = false;                         // 占地只算灯脚 1 小格
        d.width = 1;
        d.height = 1;
        d.blocksMovement = false;                        // 不挡路
        d.rotatable = true;                              // 放的时候按 R 转朝向
        d.facingSprites = new Sprite[4];                 // 放置影子：每个朝向用自己那张图，不翻转
        for (int f = 0; f < 4; f++) d.facingSprites[f] = TripodLamp.LoadSprite(f, "Off");
        d.buildTime = 1f;
        d.buildCategory = BuildCategory.Power;
        d.requiredTier = 0;
        d.category = BuildableCategory.Other;
        d.costParts = LampCostParts;
        d.maxHp = LampMaxHp;

        if (_holder == null) { _holder = new GameObject("PowerBuildingTemplates"); _holder.SetActive(false); }
        d.prefab = TripodLamp.Create(LampId, _holder.transform, 1);
        _data[LampId] = d;
        return d;
    }

    // 1×1 单位的白色方块（代码画的小色块用，缩放成需要的大小再染色）
    static Sprite _white;
    static Sprite WhiteSprite()
    {
        if (_white != null) return _white;
        Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        t.SetPixels(px);
        t.Apply();
        _white = Sprite.Create(t, new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);   // 4 像素 = 1 单位
        return _white;
    }

    // 模板：放在一个关着的父物体下面（自己是开着的），这样 Instantiate 出来的副本是开着的，模板本身却看不见。
    static GameObject MakeTemplate(string id, PowerNodeKind? kind, Sprite sprite)
    {
        if (_holder == null)
        {
            _holder = new GameObject("PowerBuildingTemplates");
            _holder.SetActive(false);
        }
        GameObject go = new GameObject(id);
        go.transform.SetParent(_holder.transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 0;
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.9f, 0.9f);
        bool turbineArt = kind == PowerNodeKind.Turbine && HasTurbineArt(); // 风力发电机用美术图
        if (turbineArt)
        {
            col.size = new Vector2(0.3f, 0.3f);                         // 挡路范围 = 底座那 1 小格（1 小格 = 1/3 单位）
            go.AddComponent<SortingGroup>();                            // 塔和叶片一起排序，整体在 NPC（顺序 1）下面
        }
        PowerNode node = null;
        if (kind.HasValue)
        {
            node = go.AddComponent<PowerNode>();
            node.kind = kind.Value;
            if (kind.Value == PowerNodeKind.Purifier) node.level = 1; // 净化器建好就开 1 档
        }

        if (kind == PowerNodeKind.Battery && Resources.Load<Sprite>(ArtBattery) != null)
        {
            // 美术图：不要像素电量条，改成电池罐里一团会呼吸的蓝光（亮度跟电量挂钩，见 BatteryGlow）
            col.size = new Vector2(0.6f, 0.6f);                           // 挡路范围 = 2×2 小格
            GameObject glow = new GameObject("Glow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = BatteryGlowPos;
            BatteryGlow bg = glow.AddComponent<BatteryGlow>();
            bg.node = node;
        }
        else if (kind == PowerNodeKind.Battery)
        {
            // 电量条：底边对齐的绿色方块，按存电量拉高
            GameObject g = new GameObject("Gauge");
            g.transform.SetParent(go.transform, false);
            SpriteRenderer gsr = g.AddComponent<SpriteRenderer>();
            gsr.sprite = GaugeSprite();
            gsr.sortingOrder = 1;
            gsr.enabled = false;
            node.gauge = gsr;
        }

        if (id == CollectorId)
        {
            // 水箱里的水位：底边对齐的蓝色方块，按存水量拉高
            GameObject water = new GameObject("WaterLevel");
            water.transform.SetParent(go.transform, false);
            SpriteRenderer wsr = water.AddComponent<SpriteRenderer>();
            wsr.sprite = WaterSprite();
            wsr.sortingOrder = 1;
            wsr.enabled = false;
            RainCollector rc = go.AddComponent<RainCollector>();
            rc.waterLevel = wsr;
        }

        if (kind == PowerNodeKind.Turbine)
        {
            GameObject blades = new GameObject("Blades");
            blades.transform.SetParent(go.transform, false);
            blades.transform.localPosition = turbineArt ? TurbineHub : new Vector3(0f, 0.19f, 0f);  // 美术图：叶片中心对准钉子
            SpriteRenderer bsr = blades.AddComponent<SpriteRenderer>();
            bsr.sprite = BladeSprite();
            bsr.sortingOrder = 1;
            TurbineSpinner spin = blades.AddComponent<TurbineSpinner>();
            spin.node = node;
        }
        return go;
    }

    // ============ 像素图（32×32，1 格 = 1 单位）============

    static Texture2D NewTex()
    {
        Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        Color clear = new Color(0f, 0f, 0f, 0f);
        for (int x = 0; x < 32; x++) for (int y = 0; y < 32; y++) t.SetPixel(x, y, clear);
        return t;
    }

    static void Rect(Texture2D t, int x0, int y0, int x1, int y1, Color c)
    {
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
            if (x >= 0 && x < 32 && y >= 0 && y < 32) t.SetPixel(x, y, c);
    }

    static Sprite Make(Texture2D t, Vector2 pivot)
    {
        t.Apply();
        return Sprite.Create(t, new UnityEngine.Rect(0, 0, 32, 32), pivot, 32f);
    }

    // 风力发电机的美术图在不在（不在就用下面的像素图）
    static bool HasTurbineArt()
    {
        return Resources.Load<Sprite>(ArtTurbineBase) != null && Resources.Load<Sprite>(ArtTurbineBlades) != null;
    }

    // 风力发电机：底座 + 塔杆 + 机舱（叶片单独一张图，会转）
    static Sprite TurbineSprite()
    {
        Sprite art = Resources.Load<Sprite>(ArtTurbineBase);           // 先找美术图
        if (art != null) return art;                                    // 有就直接用
        Texture2D t = NewTex();
        Color dark = new Color(0.25f, 0.27f, 0.3f), mid = new Color(0.55f, 0.58f, 0.62f), light = new Color(0.8f, 0.82f, 0.85f);
        Rect(t, 9, 1, 22, 4, dark);        // 底座
        Rect(t, 14, 5, 17, 21, mid);       // 塔杆
        Rect(t, 14, 5, 14, 21, light);
        Rect(t, 12, 20, 19, 24, dark);     // 机舱
        return Make(t, new Vector2(0.5f, 0.5f));
    }

    static Sprite BladeSprite()
    {
        Sprite art = Resources.Load<Sprite>(ArtTurbineBlades);         // 先找美术图（叶片 + 钉子）
        if (art != null) return art;                                    // 有就直接用
        Texture2D t = NewTex();
        Color c = new Color(0.92f, 0.94f, 0.96f);
        // 三片叶子：从中心向 90°、210°、330° 画线
        float[] angles = { 90f, 210f, 330f };
        foreach (float a in angles)
        {
            float rad = a * Mathf.Deg2Rad;
            for (int r = 2; r <= 14; r++)
            {
                int x = Mathf.RoundToInt(15.5f + Mathf.Cos(rad) * r);
                int y = Mathf.RoundToInt(15.5f + Mathf.Sin(rad) * r);
                Rect(t, x, y, x, y, c);
                if (r < 10) Rect(t, x + 1, y, x + 1, y, c);
            }
        }
        Rect(t, 14, 14, 17, 17, new Color(0.3f, 0.32f, 0.35f)); // 轴心
        return Make(t, new Vector2(0.5f, 0.5f));
    }

    // 加温器（橙红 + 发热条） / 降温器（蓝 + 雪花）
    static Sprite BoxSprite(bool heater)
    {
        Texture2D t = NewTex();
        Color body = heater ? new Color(0.72f, 0.3f, 0.16f) : new Color(0.18f, 0.42f, 0.72f);
        Color edge = heater ? new Color(0.45f, 0.17f, 0.08f) : new Color(0.1f, 0.25f, 0.45f);
        Color mark = heater ? new Color(1f, 0.72f, 0.38f) : new Color(0.88f, 0.96f, 1f);
        Rect(t, 5, 3, 26, 26, edge);
        Rect(t, 7, 5, 24, 24, body);
        Rect(t, 12, 27, 19, 29, edge); // 顶部管子
        if (heater)
        {
            for (int i = 0; i < 3; i++) Rect(t, 10 + i * 5, 8, 11 + i * 5, 21, mark); // 三根发热条
        }
        else
        {
            Rect(t, 15, 8, 16, 21, mark);   // 竖
            Rect(t, 9, 14, 22, 15, mark);   // 横
            for (int i = 0; i < 5; i++) { Rect(t, 11 + i, 10 + i, 11 + i, 10 + i, mark); Rect(t, 20 - i, 10 + i, 20 - i, 10 + i, mark); } // 斜
            for (int i = 0; i < 5; i++) { Rect(t, 11 + i, 19 - i, 11 + i, 19 - i, mark); Rect(t, 20 - i, 19 - i, 20 - i, 19 - i, mark); }
        }
        return Make(t, new Vector2(0.5f, 0.5f));
    }

    // 蓄电池：深色电池外壳 + 正极帽（电量条单独一张图）
    static Sprite BatterySprite()
    {
        Sprite art = Resources.Load<Sprite>(ArtBattery);               // 先找美术图
        if (art != null) return art;
        Texture2D t = NewTex();
        Color edge = new Color(0.16f, 0.18f, 0.2f), body = new Color(0.1f, 0.11f, 0.13f), cap = new Color(0.75f, 0.62f, 0.2f);
        Rect(t, 8, 2, 23, 25, edge);      // 外壳
        Rect(t, 10, 4, 21, 23, body);     // 内部（空的部分）
        Rect(t, 13, 26, 18, 28, cap);     // 正极帽
        Rect(t, 10, 9, 21, 9, edge);      // 刻度线
        Rect(t, 10, 14, 21, 14, edge);
        Rect(t, 10, 19, 21, 19, edge);
        return Make(t, new Vector2(0.5f, 0.5f));
    }

    // 电量条：只画电池内部，轴心放在底部，缩放 Y 时从下往上涨
    static Sprite GaugeSprite()
    {
        Texture2D t = NewTex();
        Rect(t, 11, 4, 20, 22, new Color(0.35f, 0.9f, 0.45f, 0.85f));
        return Make(t, new Vector2(0.5f, 4f / 32f));
    }

    // 雨水收集器：上面一个漏斗，下面一个桶（水位单独一张图）
    static Sprite CollectorSprite()
    {
        Texture2D t = NewTex();
        Color edge = new Color(0.22f, 0.26f, 0.3f), body = new Color(0.42f, 0.48f, 0.54f), inner = new Color(0.16f, 0.19f, 0.23f);
        Color funnel = new Color(0.58f, 0.64f, 0.7f);
        Rect(t, 8, 2, 23, 20, edge);      // 桶
        Rect(t, 10, 4, 21, 18, inner);    // 桶内（空的部分）
        Rect(t, 8, 10, 23, 10, body);     // 桶箍
        for (int i = 0; i < 6; i++) Rect(t, 4 + i, 27 - i, 27 - i, 27 - i, funnel); // 漏斗（倒梯形）
        Rect(t, 14, 21, 17, 22, funnel);  // 漏斗口
        Rect(t, 10, 4, 10, 18, body);     // 桶内左边的高光边
        return Make(t, new Vector2(0.5f, 0.5f));
    }

    // 水位：只画桶内那一块，轴心放在桶底，这样缩放 Y 时水面从底部往上涨
    static Sprite WaterSprite()
    {
        Texture2D t = NewTex();
        Rect(t, 11, 4, 21, 18, new Color(0.3f, 0.62f, 0.95f, 0.9f));
        Rect(t, 11, 18, 21, 18, new Color(0.65f, 0.85f, 1f, 0.95f)); // 水面亮线
        return Make(t, new Vector2(0.5f, 4f / 32f));
    }

    // 水源净化器：机箱 + 水滴 + 过滤层
    static Sprite PurifierSprite()
    {
        Texture2D t = NewTex();
        Color edge = new Color(0.12f, 0.3f, 0.36f), body = new Color(0.2f, 0.55f, 0.6f), drop = new Color(0.75f, 0.95f, 1f);
        Color filter = new Color(0.9f, 0.9f, 0.82f);
        Rect(t, 5, 3, 26, 26, edge);
        Rect(t, 7, 5, 24, 24, body);
        Rect(t, 9, 7, 22, 9, filter);     // 过滤层
        Rect(t, 9, 11, 22, 11, filter);
        // 水滴
        Rect(t, 15, 21, 16, 22, drop);
        Rect(t, 14, 18, 17, 20, drop);
        Rect(t, 13, 14, 18, 17, drop);
        Rect(t, 14, 13, 17, 13, drop);
        Rect(t, 3, 14, 4, 16, edge);      // 进水管
        Rect(t, 27, 8, 28, 10, edge);     // 出水管
        return Make(t, new Vector2(0.5f, 0.5f));
    }

    // 电线工具选中时的方框
    public static Sprite OutlineSprite()
    {
        if (_outline != null) return _outline;
        Texture2D t = NewTex();
        Color c = Color.white;
        Rect(t, 0, 0, 31, 1, c); Rect(t, 0, 30, 31, 31, c); Rect(t, 0, 0, 1, 31, c); Rect(t, 30, 0, 31, 31, c);
        _outline = Make(t, new Vector2(0.5f, 0.5f));
        return _outline;
    }
}
