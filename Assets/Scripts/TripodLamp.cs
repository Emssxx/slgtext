using UnityEngine;
using UnityEngine.Rendering;                 // SortingGroup：灯图和发光层当成一个整体排前后
using UnityEngine.Rendering.Universal;       // Light2D：锥形主光和脚下微光

// ============================================================================
// 三脚架探照灯（设计部提示单「先遣调查站素材入游戏」第三节 + 12-16 供电规则）
//   · 用电设备：不接线，占地中心在通电电线杆的 7×7 小格范围里就有电（PowerGrid 判断，这里只管样子）。
//   · 有电：换 On 图 + 不受光的发光层（灯罩、小绿灯）+ 锥形暖白主光 + 脚下一圈微光；
//     没电：换 Off 图，两盏光关掉、发光层藏起来。来电 / 断电 0.15 秒淡入淡出。
//   · 四个朝向（右、下、左、上，和机炮按 R 的顺序一样），每个朝向都有画好的图（左向图本来就是镜像画的，不翻转）。
//   · 建造：PowerBuildings 用 Create() 做模板；废弃区域预摆：RegionDirector 也用 Create()。
// ============================================================================
public class TripodLamp : MonoBehaviour
{
    const string Art = "BuildingArt/Lamp_Tripod/Lamp_Tripod_";
    static readonly string[] DirNames = { "Right", "Down", "Left", "Up" };          // 朝向 0 右、1 下、2 左、3 上
    // 灯心位置（相对轴心 = 灯脚，单位），由设计部 Anchors.csv 换算
    static readonly Vector3[] LightPos =
    {
        new Vector3(0.120f, 0.583f, 0f),   // 右
        new Vector3(0f, 0.583f, 0f),       // 下
        new Vector3(-0.120f, 0.583f, 0f),  // 左
        new Vector3(0f, 0.592f, 0f),       // 上
    };
    // 锥形光默认朝自己的「上方」照：转多少度才对准灯头方向
    static readonly float[] LightRot = { -90f, 180f, 90f, 0f };

    // —— 灯光数值（提示单）——
    static readonly Color LightColor = new Color(0xFF / 255f, 0xE2 / 255f, 0xA8 / 255f);   // #FFE2A8 暖白
    const float ConeIntensity = 0.9f, ConeRange = 5f, ConeOuter = 70f, ConeInner = 40f;     // 主光：亮度 0.9、照 5 单位、外角 70°、内角 40°
    const float FootIntensity = 0.15f, FootRadius = 0.8f;                                    // 脚下微光：亮度 0.15、半径 0.8
    const float Fade = 0.15f;                                                                // 淡入淡出秒数

    [Header("朝向（0 右、1 下、2 左、3 上）")]
    public int facing = 1;

    [Header("零件（Create 里自动填）")]
    public PowerNode node;          // 电力节点（看 powered）
    public SpriteRenderer body;     // 灯图（On / Off 换着用）
    public SpriteRenderer glow;     // 发光层（不受光）
    public Light2D cone;            // 锥形主光
    public Light2D foot;            // 脚下微光

    float _on01;                    // 0 = 全灭，1 = 全亮（淡入淡出用）
    bool _lastPowered;

    // 某个朝向的图：kind = "On" / "Off" / "Glow"
    public static Sprite LoadSprite(int f, string kind)
    {
        f = ((f % 4) + 4) % 4;
        return Resources.Load<Sprite>(Art + DirNames[f] + "_" + kind);
    }

    // 图在不在（不在就不加这个建筑）
    public static bool HasArt() => LoadSprite(1, "Off") != null;

    // 做一盏灯（建造模板和场景预摆都用这个）。灯脚 = 物体位置。
    public static GameObject Create(string name, Transform parent, int facing)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        SortingGroup sg = go.AddComponent<SortingGroup>();          // 灯图 + 发光层一起排前后（建造时 ApplyYSort 会改成和 NPC 同层）
        sg.sortingOrder = BuildManager.YSortOrder;

        SpriteRenderer body = go.AddComponent<SpriteRenderer>();
        body.sprite = LoadSprite(facing, "Off");                     // 原尺寸，不缩放
        body.spriteSortPoint = SpriteSortPoint.Pivot;
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();      // 只用来点选（不挡路）
        col.size = new Vector2(0.3f, 0.3f);

        GameObject g = new GameObject("Glow");
        g.transform.SetParent(go.transform, false);
        SpriteRenderer gsr = g.AddComponent<SpriteRenderer>();
        gsr.sortingOrder = 5;                                       // 组内：叠在灯图上面
        RenderMats.MakeUnlit(gsr);                                  // 不受光：黑暗里灯罩也是亮的
        gsr.enabled = false;

        PowerNode node = go.AddComponent<PowerNode>();
        node.kind = PowerNodeKind.Lamp;

        TripodLamp lamp = go.AddComponent<TripodLamp>();
        lamp.facing = ((facing % 4) + 4) % 4;
        lamp.node = node;
        lamp.body = body;
        lamp.glow = gsr;
        lamp.cone = WorldLighting.CreatePoint("ConeLight", go.transform, LightColor, ConeIntensity, ConeRange, ConeOuter);
        if (lamp.cone != null) { lamp.cone.pointLightInnerAngle = ConeInner; lamp.cone.enabled = false; }
        lamp.foot = WorldLighting.CreatePoint("FootLight", go.transform, LightColor, FootIntensity, FootRadius, 360f);
        if (lamp.foot != null) lamp.foot.enabled = false;
        lamp.ApplyFacing();
        return go;
    }

    void Start()
    {
        if (cone != null) WorldLighting.EnableShadows(cone, LightPos[facing].y);   // 和 NPC 手电筒一样投影子（每个副本自己登记）
        ApplyFacing();
    }

    // 建造系统放下时告诉朝向（BuildManager.PlaceBlueprint 发的消息，和机炮一样）
    public void SetBuildFacing(int f)
    {
        facing = ((f % 4) + 4) % 4;
        ApplyFacing();
    }

    // 按朝向换图、摆灯心、转光的方向
    void ApplyFacing()
    {
        bool on = node != null && node.powered;
        if (body != null) body.sprite = LoadSprite(facing, on ? "On" : "Off");
        if (glow != null) glow.sprite = LoadSprite(facing, "Glow");
        if (cone != null)
        {
            cone.transform.localPosition = LightPos[facing];
            cone.transform.localRotation = Quaternion.Euler(0f, 0f, LightRot[facing]);
        }
        _lastPowered = on;
    }

    void Update()
    {
        bool on = node != null && node.powered;
        if (on != _lastPowered)                                     // 来电 / 断电：马上换图，光和发光层再慢慢淡
        {
            _lastPowered = on;
            if (body != null) body.sprite = LoadSprite(facing, on ? "On" : "Off");
        }
        _on01 = Mathf.MoveTowards(_on01, on ? 1f : 0f, Time.deltaTime / Fade);
        bool visible = _on01 > 0f;
        if (cone != null) { cone.enabled = visible; cone.intensity = ConeIntensity * _on01; }
        if (foot != null) { foot.enabled = visible; foot.intensity = FootIntensity * _on01; }
        if (glow != null) { glow.enabled = visible; glow.color = new Color(1f, 1f, 1f, _on01); }
    }
}

// ============================================================================
// 便携电脑的屏幕（废弃区域桌上那台，提示单第二节）：
//   有电 = Laptop_On + 不受光的屏幕发光层；没电 = Laptop_Off、发光层藏起来。直接切，两张图同底线，机身不会跳。
//   电脑不接线：按桌子的占地中心判断在不在电线杆范围里（RegionDirector 摆的时候设好 PowerNode.powerCenter）。
// ============================================================================
public class LaptopScreen : MonoBehaviour
{
    public PowerNode node;          // 电力节点
    public SpriteRenderer body;     // 电脑图
    public SpriteRenderer glow;     // 屏幕发光层（可空）
    public Sprite onSprite, offSprite;

    bool _lastPowered;
    bool _init;

    void Update()
    {
        bool on = node != null && node.powered;
        if (_init && on == _lastPowered) return;                    // 没变化就不动
        _init = true;
        _lastPowered = on;
        if (body != null)
        {
            Sprite s = on ? onSprite : offSprite;
            if (s != null) body.sprite = s;
        }
        if (glow != null) glow.enabled = on;
    }
}
