using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;                 // SortingGroup：整个武器架当成一层排前后
using UnityEngine.Rendering.Universal;       // Light2D：顶灯的点光

// ============================================================================
// WeaponRack —— 武器架显示（方案卡「初始营地与军械」分派第 2 步，派单 D37）
//
// 【它做什么】给它一份「枪列表 + 物品列表」，它就按设计部提示单的节点把东西画在架子上；列表一变马上重画。
//   画的 = 真有的：架子上有几把枪、几个弹匣，就是这份列表里有几个。
// 【这次不做】谁能拿、谁能放（存取规则）、建造菜单、开局预置、占地挡路 —— 都在第 4 步或以后。
// 【图】Resources/CampArt/WeaponRack（空架子，1318 PPU，轴心在脚底正中）
//       Resources/CampArt/WeaponRack_LightOn（只有亮着的灯管，同一张画布，叠在架子上）
// 【规则（以方案卡为准）】
//   · 枪用 StaticGun.Build 拼整把（原尺寸、不缩小、不带手），枪的中心对准节点，枪口朝右。
//   · 长枪不限宽度：aba-m2 也能挂长枪位（两边各超出架子一点点，方案卡说可以接受）。
//   · 空弹匣（magazine_empty）不上架。
//   · 顶灯耗电 0：一直亮（以后要接电，调用 SetLight(false/true) 就会 0.15 秒淡入淡出）。
// 【测试】场景里建一个空物体，挂上本组件，运行后在 Inspector 里改三张清单，架子马上跟着变。
// ============================================================================
public class WeaponRack : MonoBehaviour
{
    [Header("挂的枪（填枪的 id，例如 aba-ar15、aba-m2、aba-17）")]
    [Tooltip("长枪位：最多 2 把，先挂上面那格（长枪①），再挂下面（长枪②）")]
    public List<string> longGuns = new List<string> { "aba-ar15" };
    [Tooltip("手枪位：最多 2 把，先挂左边（手枪①），再挂右边（手枪②）")]
    public List<string> pistols = new List<string> { "aba-17" };

    [Header("物品（填物品 id：rifle_mag 步枪弹匣、magazine 手枪弹匣、grenade 手雷）")]
    [Tooltip("最多 30 个。顺序不用管，会自动排成：步枪弹匣 → 手枪弹匣 → 手雷 → 其他")]
    public List<string> items = new List<string> { "rifle_mag", "rifle_mag", "rifle_mag", "magazine", "magazine", "grenade" };

    [Header("顶灯")]
    [Tooltip("顶灯亮不亮（方案卡：耗电 0，一直亮）")]
    public bool lightOn = true;

    // ---------------- 设计部提示单里的节点（相对架子轴心，单位）----------------
    static readonly Vector2[] LongNodes = { new Vector2(0f, 1.181f), new Vector2(0f, 0.885f) };        // 长枪①、长枪②
    static readonly Vector2[] PistolNodes = { new Vector2(-0.2f, 0.642f), new Vector2(0.2f, 0.642f) };  // 手枪①、手枪②
    const int SlotsPerRow = 15;              // 每层托板 15 格
    const float SlotX0 = -0.41f;             // 第 1 格的 x
    const float SlotStep = 0.0586f;          // 每格往右挪多少
    const float UpperY = 0.405f;             // 上层托板（1～15 号格）底边的 y
    const float LowerY = 0.215f;             // 下层托板（16～30 号格）底边的 y
    static readonly Vector2 LampPos = new Vector2(0f, 1.445f);   // 灯管中心（点光放这里）

    // 顶灯参数（设计部提示单第二节）
    static readonly Color LampColor = new Color(0xB8 / 255f, 0xFF / 255f, 0xC7 / 255f);   // #B8FFC7 淡绿
    const float LampIntensity = 0.35f;       // 亮度
    const float LampRadius = 0.9f;           // 照多远（单位）
    const float LampInner = 0.2f;            // 中间最亮那一圈多大
    const float LampFade = 0.15f;            // 开 / 关淡入淡出几秒

    // 物品 id（和 ItemDatabase 里一致）
    const string RifleMag = ItemDatabase.RifleMagId;   // "rifle_mag" 步枪弹匣（第 1 步新加的）
    const string PistolMag = "magazine";               // 手枪弹匣
    const string Grenade = "grenade";                  // 手雷
    const string EmptyMag = "magazine_empty";          // 空弹匣：不上架

    SpriteRenderer _tube;        // 亮着的灯管图（不受光）
    Light2D _lamp;               // 顶灯的点光
    float _lamp01;               // 灯现在亮到几成（0～1，淡入淡出用）
    Transform _content;          // 枪和物品都挂在它下面（重画时整个删掉重来）
    bool _dirty = true;          // 清单变了，要重画
    bool _warnedLong, _warnedPistol, _warnedItems;   // 超出格子数的提醒只说一次

    void Awake()
    {
        // 整个武器架当成一层：按脚底（轴心）的 Y 和 NPC / 建筑排前后（越靠下越在前）
        SortingGroup sg = gameObject.AddComponent<SortingGroup>();
        sg.sortingOrder = BuildManager.YSortOrder;

        // 空架子（受光：黑暗里靠灯照）
        SpriteRenderer rack = new GameObject("Rack").AddComponent<SpriteRenderer>();
        rack.transform.SetParent(transform, false);
        rack.sprite = CampArt.Load("WeaponRack");
        rack.sortingOrder = 0;                                        // 组内最底层

        // 亮着的灯管（不受光：黑暗里也看得见）
        _tube = new GameObject("LampTube").AddComponent<SpriteRenderer>();
        _tube.transform.SetParent(transform, false);
        _tube.sprite = CampArt.Load("WeaponRack_LightOn");
        _tube.sortingOrder = 1;                                       // 在架子上面、枪下面
        RenderMats.MakeUnlit(_tube);

        // 顶灯的点光：一圈都亮（360°），让架子上的枪在黑暗里看得见
        _lamp = WorldLighting.CreatePoint("LampLight", transform, LampColor, LampIntensity, LampRadius, 360f);
        if (_lamp != null)
        {
            _lamp.transform.localPosition = LampPos;
            _lamp.pointLightInnerRadius = LampInner;
        }

        _lamp01 = lightOn ? 1f : 0f;                                  // 一开始直接是目标状态，不从暗慢慢亮
        ApplyLamp();
    }

    // Inspector 里改了任何东西都会调用这里（编辑器专用）→ 标记要重画
    void OnValidate() { _dirty = true; }

    void Update()
    {
        if (_dirty) { _dirty = false; Rebuild(); }

        // 顶灯淡入淡出：往目标亮度走，每秒走 1/0.15
        float target = lightOn ? 1f : 0f;
        if (_lamp01 != target)
        {
            _lamp01 = Mathf.MoveTowards(_lamp01, target, Time.deltaTime / LampFade);
            ApplyLamp();
        }
    }

    // ---------------- 给代码用的接口（第 4 步开局预置、以后的存取规则用）----------------

    // 一次性换掉架子上的全部内容，马上重画
    public void SetContents(IEnumerable<string> longGunIds, IEnumerable<string> pistolIds, IEnumerable<string> itemIds)
    {
        longGuns = new List<string>(longGunIds ?? new string[0]);
        pistols = new List<string>(pistolIds ?? new string[0]);
        items = new List<string>(itemIds ?? new string[0]);
        _dirty = true;
    }

    // 开 / 关顶灯（0.15 秒淡入淡出）
    public void SetLight(bool on) { lightOn = on; }

    // ---------------- 重画 ----------------
    void Rebuild()
    {
        if (_content != null) Destroy(_content.gameObject);           // 旧的整个删掉
        _content = new GameObject("Content").transform;
        _content.SetParent(transform, false);

        // 1. 长枪（最多 2 把），组内顺序 10、11
        int n = 0;
        foreach (string id in longGuns)
        {
            if (string.IsNullOrEmpty(id)) continue;                    // 空行跳过
            if (n >= LongNodes.Length) { WarnOnce(ref _warnedLong, "长枪位只有 2 个，多的不画"); break; }
            if (PlaceGun(id, LongNodes[n], 10 + n)) n++;
        }

        // 2. 手枪（最多 2 把），接着长枪往后排顺序
        int p = 0;
        foreach (string id in pistols)
        {
            if (string.IsNullOrEmpty(id)) continue;
            if (p >= PistolNodes.Length) { WarnOnce(ref _warnedPistol, "手枪位只有 2 个，多的不画"); break; }
            if (PlaceGun(id, PistolNodes[p], 12 + p)) p++;
        }

        // 3. 物品：先去掉空弹匣和空行，再按「步枪弹匣 → 手枪弹匣 → 手雷 → 其他」排好
        List<string> sorted = new List<string>();
        foreach (string id in items)
            if (!string.IsNullOrEmpty(id) && id != EmptyMag) sorted.Add(id);
        // 稳定排序（同一种的先后不变）：按种类的排位排
        List<string> ordered = new List<string>();
        for (int rank = 0; rank < 4; rank++)
            foreach (string id in sorted)
                if (Rank(id) == rank) ordered.Add(id);

        // 4. 从 1 号格开始一个挨一个放，中间不留空
        int slot = 0;            // 放到第几格了（0 = 1 号格）
        int grenadeCount = 0;    // 第几个手雷（单双号换图）
        foreach (string id in ordered)
        {
            if (slot >= SlotsPerRow * 2) { WarnOnce(ref _warnedItems, "物品格只有 30 个，多的不画"); break; }
            Sprite s = ItemSprite(id, ref grenadeCount);
            if (s == null) continue;                                     // 没有图的物品先不画（以后加新物品照规则补图）
            PlaceItem(s, slot, id);
            slot++;
        }
    }

    // 挂一把枪：用静态枪拼整把，枪的中心对准节点。成功返回 true
    bool PlaceGun(string id, Vector2 node, int order)
    {
        WeaponDef d = WeaponDef.Get(id);
        if (d == null) { Debug.LogWarning("[WeaponRack] 没有这把枪：" + id); return false; }
        Transform gun = StaticGun.Build(d, _content, null, "Gun_" + id);   // 原尺寸、不带手、枪口朝右
        gun.localPosition = node;                                           // 枪的中心 = 节点
        gun.GetComponent<SortingGroup>().sortingOrder = order;             // 整把枪在架子和灯管上面
        return true;
    }

    // 放一个物品：图的可见部分底边中点对准格子（按图的边界算，不用图自带的轴心）
    void PlaceItem(Sprite s, int slot, string id)
    {
        int row = slot / SlotsPerRow;                     // 0 = 上层，1 = 下层
        int col = slot % SlotsPerRow;                     // 这一层的第几格
        float x = SlotX0 + col * SlotStep;
        float y = row == 0 ? UpperY : LowerY;

        SpriteRenderer sr = new GameObject("Item_" + (slot + 1) + "_" + id).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(_content, false);
        sr.sprite = s;
        Bounds b = s.bounds;                              // 图在自己坐标里的范围（相对轴心）
        // 把「图的底边中点」挪到格子上：格子位置 − 图底边中点相对轴心的偏移
        sr.transform.localPosition = new Vector3(x - b.center.x, y - b.min.y, 0f);
        sr.sortingOrder = 20 + slot + 1;                  // 20 + 格子编号：编号大的盖在编号小的上面
    }

    // 物品排第几类：0 步枪弹匣、1 手枪弹匣、2 手雷、3 其他
    static int Rank(string id)
    {
        if (id == RifleMag) return 0;
        if (id == PistolMag) return 1;
        if (id == Grenade) return 2;
        return 3;
    }

    // 物品 → 图（设计部提示单第二节的表）
    static Sprite ItemSprite(string id, ref int grenadeCount)
    {
        if (id == RifleMag) return Resources.Load<Sprite>("WeaponArt/aba-ar15/Mag");   // 步枪弹匣：AR15 的弹匣图
        if (id == PistolMag) return Resources.Load<Sprite>("WeaponArt/aba-17/Mag");    // 手枪弹匣：aba-17 的弹匣图
        if (id == Grenade)
        {
            grenadeCount++;                                                              // 单号用 1，双号用 2，两种交替
            return Resources.Load<Sprite>(grenadeCount % 2 == 1 ? "NpcArt2/Grenade1" : "NpcArt2/Grenade2");
        }
        Debug.LogWarning("[WeaponRack] 这个物品还没有架子上的图，先不画：" + id);
        return null;
    }

    // 把灯现在的亮度（_lamp01）用到灯管图和点光上
    void ApplyLamp()
    {
        if (_tube != null)
        {
            Color c = _tube.color;
            c.a = _lamp01;                                 // 灯管图透明度跟着亮度
            _tube.color = c;
            _tube.enabled = _lamp01 > 0f;                  // 完全关了就隐藏（露出底图上暗绿的「关」灯管）
        }
        if (_lamp != null)
        {
            _lamp.intensity = LampIntensity * _lamp01;     // 光的亮度跟着一起淡
            _lamp.enabled = _lamp01 > 0f;
        }
    }

    static void WarnOnce(ref bool flag, string msg)
    {
        if (flag) return;
        flag = true;
        Debug.LogWarning("[WeaponRack] " + msg);
    }
}
