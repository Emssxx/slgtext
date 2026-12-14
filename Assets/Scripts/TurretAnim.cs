using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;                 // SortingGroup：整台机炮当成一个整体排前后
using UnityEngine.Rendering.Universal;       // Light2D：枪火照亮周围

// ============================================================================
// TurretAnim —— ABA61-A 机炮的动画（设计部提示单「机炮开火动画」）
//
// 【它管什么】只管「看得见的」：预转 → 连射 → 停火的枪管旋转、枪火、后坐、抛壳、屏幕震动、两盏提示灯。
// 【它不管什么】瞄准、找目标、伤害、耗电、弹药扣减 —— 这些等方案部定数值后，由机炮的玩法脚本来调用本脚本。
//
// 【外面怎么用】
//   SetFiring(true / false)   开火 / 停火（会自己先预转 0.4 秒再出子弹，停火后惯性慢停 0.6 秒）
//   powered                   通电没有（断电：绿灯灭、不能开火）
//   ammo01                    弹药剩多少（0～1；低于 20% 黄灯闪，0 = 打不出）
//   facing                    朝向：右 / 下 / 左 / 上（右 = 横向原图，左 = 横向镜像，下 = 纵向原图，上 = 纵向上下翻转）
//   centerOnFootprint         放在建筑占地中心（建造用）；关掉 = 本物体就是机炮脚底（动画测试场景用）
//   OnShot                    每打出一发通知一次（枪口世界坐标、射击方向），以后接弹道用
//
// 【素材】Resources/BuildingArt/Turret_ABA61A/：按 PSD 原尺寸切的 10 张图（轴心都在左上角），
//   代码按 PSD 里的像素坐标把它们拼回去；十字线（机炮旋转点、枪口、蛋壳弹出点）的坐标也写在下面。
//   枪火暂时借用 WeaponArt/aba-m2/Flash1、Flash2；用户画好 Turret_ABA61A_Flash1/2 放进同一个文件夹就会自动换上（轴心 = 枪口青十字）。
// 【规范】挂载图不缩小：PSD 2048² 原图切出来，靠 PPU（1116）控制游戏里的大小（约 1.2 高 × 1.7 宽）。
// ============================================================================
public class TurretAnim : MonoBehaviour
{
    // ---------- PSD 坐标（像素，原点在 PSD 左上角，y 向下）----------
    const float PPU = 1116f;                                    // 每单位多少像素（横向、纵向两张 PSD 一样）

    // 每张图：名字、在 PSD 里的位置和大小（像素）、PSD 图层顺序（越大越靠前）、是不是跟着炮身动
    struct Part { public string name; public RectInt rect; public int order; public bool onGun; }

    // 一套布局 = 一张 PSD（横向 / 纵向）里的部件和十字线
    class Layout
    {
        public string prefix;          // 图片文件名前缀（横向 ""，纵向 "V_"）
        public Vector2 anchorPx;       // 这套布局的「原点」：横向 = 底座最下沿中间（脚底）；纵向 = 底座中心
        public Vector2 gunPivotPx;     // 机炮旋转点（红十字）
        public Vector2 muzzlePx;       // 枪口（青十字）
        public Vector2 ejectPx;        // 蛋壳弹出点（紫十字）
        public Vector2 forward;        // 枪口朝哪（本地方向）：横向 = 右，纵向 = 下
        public bool tilt;              // 后坐时炮身上扬（只有横向这么做；纵向从上往下看，上扬看不出来）
        public float anchorFromCenter; // 放在占地中心时，原点比中心低多少（单位）：横向 0.5（脚底在占地下沿），纵向 0
        public Part[] parts;
    }

    static readonly Layout LayoutH = new Layout
    {
        prefix = "", anchorPx = new Vector2(606f, 1871f), gunPivotPx = new Vector2(535f, 909f),
        muzzlePx = new Vector2(1966f, 795f), ejectPx = new Vector2(1052f, 1413f),
        forward = Vector2.right, tilt = true, anchorFromCenter = 0.5f,
        parts = new[]
        {
            new Part { name = "LightPower", rect = new RectInt(311, 1217, 71, 203),  order = 1,  onGun = false },  // 通电提示灯（绿）
            new Part { name = "Body",       rect = new RectInt(247, 531, 1714, 490), order = 2,  onGun = true  },  // 炮身
            new Part { name = "Barrel1",    rect = new RectInt(931, 705, 989, 163),  order = 3,  onGun = true  },  // 枪管第 1 张（枪管未开火）
            new Part { name = "Barrel2",    rect = new RectInt(931, 702, 996, 178),  order = 4,  onGun = true  },  // 枪管第 2 张（两张交替 = 在转）
            new Part { name = "LightAmmo",  rect = new RectInt(440, 1210, 70, 208),  order = 5,  onGun = false },  // 弹药提示灯（黄）
            new Part { name = "BaseInner",  rect = new RectInt(568, 1584, 389, 249), order = 6,  onGun = false },  // 底座内构造
            new Part { name = "AmmoBox",    rect = new RectInt(558, 1488, 408, 367), order = 7,  onGun = false },  // 弹药箱
            new Part { name = "Base",       rect = new RectInt(117, 731, 977, 1141), order = 8,  onGun = false },  // 底座（盖在炮身根部上面）
            new Part { name = "BaseScrew",  rect = new RectInt(436, 800, 203, 205),  order = 9,  onGun = false },  // 底座旋转螺丝
        }
    };

    // 纵向（ABA61-A机炮（纵向）.PSD，12-12）：从上往下看，枪口朝下；没有提示灯
    static readonly Layout LayoutV = new Layout
    {
        prefix = "V_", anchorPx = new Vector2(1151.5f, 632.5f), gunPivotPx = new Vector2(1161f, 280f),
        muzzlePx = new Vector2(1142f, 1756f), ejectPx = new Vector2(1156f, 871f),
        forward = Vector2.down, tilt = false, anchorFromCenter = 0f,
        parts = new[]
        {
            new Part { name = "AmmoBox", rect = new RectInt(950, 102, 408, 367),  order = 0, onGun = false },  // 弹药箱
            new Part { name = "Base",    rect = new RectInt(753, 37, 797, 1191),  order = 1, onGun = false },  // 底座
            new Part { name = "Body",    rect = new RectInt(916, 42, 489, 1715),  order = 2, onGun = true  },  // 炮身
            new Part { name = "Barrel1", rect = new RectInt(1073, 724, 163, 989), order = 3, onGun = true  },  // 枪管未开火
            new Part { name = "Barrel2", rect = new RectInt(1056, 728, 179, 997), order = 4, onGun = true  },  // 枪管开火（交替用）
            new Part { name = "Deck",    rect = new RectInt(829, 3, 663, 570),    order = 5, onGun = false },  // 旋转甲板
        }
    };

    // 一套布局拼出来之后的东西
    class Rig
    {
        public Layout layout;
        public Transform root, gun, muzzle, eject;
        public Vector3 gunRestPos;
        public Transform deck;                 // 纵向的旋转甲板（朝上时要跟着枪一起绕旋转点翻）
        public Vector3 deckRestPos, ejectRestPos;
        public SpriteRenderer barrel1, barrel2, lightPower, lightAmmo, flash;
        public Light2D flashLight;
    }
    Rig _rigH, _rigV, _rig;                // 横向、纵向、现在用的那套

    static readonly RectInt ShellRect = new RectInt(1271, 1309, 148, 45);   // 蛋壳图（尖头朝右）

    // ---------- 动画参数（设计部提示单的值，Inspector 里能调）----------
    [Header("状态（外面的玩法脚本 / 测试面板改这些）")]
    public bool powered = true;                    // 通电
    [Range(0f, 1f)] public float ammo01 = 1f;      // 弹药剩多少
    public enum Facing { Right = 0, Down = 1, Left = 2, Up = 3 }   // 按 R 转向的顺序
    public Facing facing = Facing.Right;           // 朝向
    [Tooltip("开 = 本物体在建筑占地中心（建造时用）；关 = 本物体就是机炮脚底（动画测试场景）")]
    public bool centerOnFootprint = false;
    public bool faceLeft { get => facing == Facing.Left; set => facing = value ? Facing.Left : (facing == Facing.Left ? Facing.Right : facing); }   // 旧接口：朝左

    [Header("开火节奏")]
    public float spinUpTime = 0.4f;                // 预转多久才出子弹
    public float spinDownTime = 0.6f;              // 停火后枪管惯性转多久
    public float fireRate = 15f;                   // 每秒几发
    public float barrelSlowInterval = 0.08f;       // 枪管刚开始 / 快停时，两张图换一次的间隔
    public float barrelFastInterval = 0.02f;       // 全速时的间隔

    [Header("枪火")]
    public float flashTime = 0.04f;                // 每发枪火亮多久
    public float flashSize = 5f;                   // 枪火放大倍数（借用的 aba-m2 枪火比较小；12-04 用户要求再大 1 倍：2.5 → 5）
    public float flashLightIntensity = 2.2f;       // 枪火照亮周围的亮度
    public float flashLightRadius = 2.2f;          // 照亮的范围

    [Header("后坐")]
    // 12-04 用户：建筑机炮固定在地上，后坐要很小（威力感以后靠镜头抖动来做）
    public float recoilDistance = 0.008f;          // 每发往后退多少单位（原 0.05）
    public float recoilAngle = 0.25f;              // 每发往上扬多少度（原 1.5）
    public float recoilReturn = 0.05f;             // 多久回正

    [Header("抛壳")]
    public float shellSpeedMin = 1.5f, shellSpeedMax = 2.5f;   // 飞出速度
    public float shellSpread = 20f;                // 方向随机 ±多少度（基准：向前上方 45°）
    public float shellLife = 4f;                   // 落地后多久淡出
    public int maxShells = 80;                     // 地上最多留几个（太多就把最早的删掉）

    [Header("屏幕震动（只在镜头里能看到机炮时）")]
    public float shakeStrength = 0.02f;
    public float shakeEvery = 0.2f;

    [Header("子弹（复用 ABA-M2 狙击枪的子弹图）")]
    [Tooltip("子弹图（Resources 路径）。以后接弹道（Ballistics）时也用这张")]
    public string bulletSprite = "WeaponArt/aba-m2/Bullet";
    [Tooltip("自己画一颗飞出去的子弹（只是看的，不判定命中）。动画测试场景里开着；接上弹道系统后关掉，由弹道画")]
    public bool showVisualBullets = false;
    public float visualBulletSpeed = 45f;          // 看得见的速度（真弹道 260 太快，肉眼看不清）
    public float visualBulletRange = 9f;           // 飞多远消失

    [Header("烟（代码画的圆形烟团）")]
    [Range(0f, 1f)] public float smokePerShot = 0.45f;   // 每发出一缕烟的概率
    public float smokeLife = 0.9f;                 // 一团烟多久散掉
    public float smokeStartSize = 0.06f, smokeEndSize = 0.32f;   // 从多大长到多大（单位）
    [Range(0f, 1f)] public float smokeAlpha = 0.32f;     // 一开始多浓
    public float afterSmokeTime = 1.4f;            // 停火后枪口还冒烟多久
    public int maxSmoke = 70;                      // 同时最多几团

    [Header("灯")]
    public Color ammoLowColor = new Color32(0xE8, 0xD2, 0x7A, 0xFF);   // 弹药快没时闪的黄
    public float ammoBlinkPeriod = 0.5f;

    [Header("缺电 / 缺弹状态图标（基础版，设计部提示单；以后 UI 改版再换）")]
    public bool showStatusIcon = true;
    public float iconSize = 0.35f;                 // 图标边长（单位）
    public float iconGap = 0.3f;                   // 离炮台图边缘多远（朝上：底座下面；其他：图顶上面）
    public Color iconWarnColor = new Color32(0xE8, 0xD2, 0x7A, 0xFF);   // 缺电 / 缺弹：警告黄
    public Color iconLowColor = new Color32(0x9F, 0xE8, 0xC0, 0xFF);    // 弹药低：淡绿（只是提示）

    public System.Action<Vector3, Vector3> OnShot;  // 每发一枪：枪口世界坐标、射击方向（世界）

    // 现在在干什么
    public enum State { Idle, SpinUp, Firing, SpinDown }
    public State Current { get; private set; } = State.Idle;

    // ---------- 运行时 ----------
    bool _wantFire;                        // 外面要不要开火
    float _stateTime;                      // 进入现在这个状态多久了
    float _barrelTimer;                    // 枪管换图倒计时
    bool _barrelAlt;                       // 现在显示第 2 张枪管
    float _shotTimer;                      // 下一发倒计时
    float _flashLeft;                      // 枪火还亮多久
    bool _flashAlt;                        // 枪火两帧交替
    float _recoil;                         // 后坐量（1 = 刚开一枪，0 = 回正）
    float _shakeTimer;
    bool _built;

    Sprite _flash1, _flash2, _shellSprite;
    bool _ownFlash;                        // 用的是用户手绘的专用枪火
    readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>();

    class Shell { public Transform t; public SpriteRenderer sr; public Vector2 vel; public float spin, groundY, life; public bool landed; }
    readonly List<Shell> _shells = new List<Shell>();

    // PSD 像素坐标 → 这套布局的本地坐标（单位）。y 向下变成向上。
    static Vector3 Local(Layout L, Vector2 px) => new Vector3((px.x - L.anchorPx.x) / PPU, -(px.y - L.anchorPx.y) / PPU, 0f);

    void Awake() { Build(); }

    // ============ 拼装（按 PSD 坐标把切图摆回去）============
    void Build()
    {
        if (_built) return;
        _built = true;
        SortingGroup sg = GetComponent<SortingGroup>();
        if (sg == null) sg = gameObject.AddComponent<SortingGroup>();   // 整台机炮作为一个整体和别的东西排前后

        // 枪火：先找用户手绘的专用枪火，没有就借 aba-m2 的
        _flash1 = Resources.Load<Sprite>("BuildingArt/Turret_ABA61A/Turret_ABA61A_Flash1");
        _flash2 = Resources.Load<Sprite>("BuildingArt/Turret_ABA61A/Turret_ABA61A_Flash2");
        _ownFlash = _flash1 != null;
        if (!_ownFlash)
        {
            _flash1 = Resources.Load<Sprite>("WeaponArt/aba-m2/Flash1");
            _flash2 = Resources.Load<Sprite>("WeaponArt/aba-m2/Flash2");
        }
        if (_flash2 == null) _flash2 = _flash1;
        _shellSprite = Resources.Load<Sprite>("BuildingArt/Turret_ABA61A/Turret_ABA61A_Shell");

        _rigH = BuildRig(LayoutH, "Rig_H");
        _rigV = BuildRig(LayoutV, "Rig_V");
        ApplyFacing();
    }

    // 拼一套布局（横向或纵向）
    Rig BuildRig(Layout L, string name)
    {
        Rig r = new Rig { layout = L };
        r.root = new GameObject(name).transform;
        r.root.SetParent(transform, false);

        r.gun = new GameObject("GunPivot").transform;                      // 炮身的旋转轴 = 机炮旋转点
        r.gun.SetParent(r.root, false);
        r.gunRestPos = Local(L, L.gunPivotPx);
        r.gun.localPosition = r.gunRestPos;

        foreach (Part p in L.parts)
        {
            Sprite sp = Resources.Load<Sprite>("BuildingArt/Turret_ABA61A/Turret_ABA61A_" + L.prefix + p.name);
            if (sp == null) { Debug.LogWarning("[TurretAnim] 缺图：" + L.prefix + p.name); continue; }
            GameObject go = new GameObject(p.name);
            go.transform.SetParent(p.onGun ? r.gun : r.root, false);
            Vector3 topLeft = Local(L, new Vector2(p.rect.x, p.rect.y));    // 图的左上角在哪（图片轴心就在左上角）
            go.transform.localPosition = p.onGun ? topLeft - r.gunRestPos : topLeft;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = p.order;                                      // PSD 图层顺序
            _renderers.Add(sr);
            switch (p.name)
            {
                case "Barrel1": r.barrel1 = sr; break;
                case "Barrel2": r.barrel2 = sr; sr.enabled = false; break;  // 第 2 张先藏起来（PSD 里也是隐藏的）
                case "LightPower": r.lightPower = sr; RenderMats.MakeUnlit(sr); break;   // 灯自己发光：暗处也看得见
                case "LightAmmo": r.lightAmmo = sr; RenderMats.MakeUnlit(sr); break;
                case "Deck": r.deck = go.transform; r.deckRestPos = go.transform.localPosition; break;   // 旋转甲板
            }
        }

        r.muzzle = new GameObject("Muzzle").transform;                     // 枪口（跟着炮身后坐）
        r.muzzle.SetParent(r.gun, false);
        r.muzzle.localPosition = Local(L, L.muzzlePx) - r.gunRestPos;
        r.eject = new GameObject("ShellEject").transform;                  // 蛋壳弹出点
        r.eject.SetParent(r.root, false);
        r.eject.localPosition = Local(L, L.ejectPx);
        r.ejectRestPos = r.eject.localPosition;

        GameObject f = new GameObject("Flash");
        f.transform.SetParent(r.muzzle, false);
        f.transform.localScale = Vector3.one * (_ownFlash ? 1f : flashSize);   // 专用枪火按原尺寸；借来的放大
        f.transform.localRotation = Quaternion.FromToRotation(Vector3.right, L.forward);   // 枪火图朝右画的：纵向时转成朝下
        r.flash = f.AddComponent<SpriteRenderer>();
        r.flash.sortingOrder = 50;                                         // 在最前面
        r.flash.enabled = false;
        RenderMats.MakeUnlit(r.flash);                                     // 枪火自己发光
        r.flashLight = WorldLighting.CreatePoint("FlashLight", r.muzzle, new Color(1f, 0.85f, 0.55f), 0f, flashLightRadius, 360f);
        return r;
    }

    // 朝上：纵向图只把枪（炮身、枪管、甲板）绕机炮旋转点上下翻，底座不翻（设计部 #039）
    bool GunFlippedUp => _rig != null && _rig == _rigV && facing == Facing.Up;

    // 枪口朝哪（这套布局的本地方向）：朝上时枪掉了个头
    Vector3 ForwardLocal => _rig == null ? Vector3.right : GunFlippedUp ? -(Vector3)_rig.layout.forward : (Vector3)_rig.layout.forward;

    // 现在枪口朝哪（世界方向）
    Vector3 ForwardWorld => _rig != null ? _rig.root.TransformDirection(ForwardLocal).normalized : Vector3.right;

    // 本地坐标绕机炮旋转点那条水平线上下镜像（朝上时用）
    Vector3 MirrorAtGun(Vector3 p) => new Vector3(p.x, 2f * _rig.gunRestPos.y - p.y, p.z);

    // 建造时设置朝向（BuildManager 放蓝图时发消息）：0 右、1 下、2 左、3 上
    public void SetBuildFacing(int f)
    {
        facing = (Facing)(((f % 4) + 4) % 4);
        centerOnFootprint = true;
        ApplyFacing();
    }

    // ============ 对外接口 ============

    // 开火 / 停火。
    public void SetFiring(bool on) { _wantFire = on; }

    // 现在能不能开火（通电、有弹药）
    public bool CanFire => powered && ammo01 > 0f;

    // ============ 每帧 ============
    void Update()
    {
        if (!_built) Build();
        float dt = Time.deltaTime;
        ApplyFacing();
        UpdateState(dt);
        UpdateBarrel(dt);
        UpdateFlashAndRecoil(dt);
        UpdateLights();
        UpdateStatusIcon(dt);
        UpdateShells(dt);
        UpdateBullets(dt);
        UpdateSmoke(dt);
    }

    // 按朝向选横向 / 纵向那一套，并镜像：右 = 横向原图、左 = 横向左右翻转、下 = 纵向原图、
    // 上 = 纵向图只翻枪（12-13 设计部 #039：底座 V_Base、弹药箱 V_AmmoBox 和朝下一模一样；
    //      炮身 V_Body、枪管 V_Barrel1/2、甲板 V_Deck、枪口、抛壳点绕「机炮旋转点」上下翻）
    void ApplyFacing()
    {
        if (_rigH == null || _rigV == null) return;
        bool vertical = facing == Facing.Down || facing == Facing.Up;
        Rig want = vertical ? _rigV : _rigH;
        if (_rig != want)
        {
            if (_rig != null) ResetRig(_rig);
            _rig = want;
            _rigH.root.gameObject.SetActive(!vertical);
            _rigV.root.gameObject.SetActive(vertical);
        }
        _rig.root.localScale = new Vector3(facing == Facing.Left ? -1f : 1f, 1f, 1f);   // 整套只会左右翻（朝左）
        if (vertical)
        {
            bool up = facing == Facing.Up;
            // 枪（炮身、枪管、枪口都挂在 GunPivot 下面，GunPivot 就在旋转点上）：上下翻
            _rigV.gun.localScale = new Vector3(1f, up ? -1f : 1f, 1f);
            // 甲板和抛壳点不在 GunPivot 下面：按旋转点镜像位置（甲板的图再上下翻）
            if (_rigV.deck != null)
            {
                _rigV.deck.localPosition = up ? MirrorAtGun(_rigV.deckRestPos) : _rigV.deckRestPos;
                _rigV.deck.localScale = new Vector3(1f, up ? -1f : 1f, 1f);
            }
            if (_rigV.eject != null) _rigV.eject.localPosition = up ? MirrorAtGun(_rigV.ejectRestPos) : _rigV.ejectRestPos;
        }
        // 原点：建造时放在占地中心（横向脚底比中心低 0.5；朝上翻转后纵向不用挪）；测试场景本物体就是脚底
        float down = centerOnFootprint ? _rig.layout.anchorFromCenter : (vertical ? -0.55f : 0f);
        _rig.root.localPosition = new Vector3(0f, -down, 0f);
    }

    // 换朝向时把旧的那套收拾干净（枪火灭、枪管复位、炮身回正）
    void ResetRig(Rig r)
    {
        if (r.flash != null) r.flash.enabled = false;
        if (r.flashLight != null) r.flashLight.intensity = 0f;
        if (r.barrel1 != null) r.barrel1.enabled = true;
        if (r.barrel2 != null) r.barrel2.enabled = false;
        if (r.gun != null) { r.gun.localPosition = r.gunRestPos; r.gun.localRotation = Quaternion.identity; }
    }

    // 状态机：Idle →（开火）SpinUp →（转满 0.4 秒）Firing →（停火 / 断电 / 没弹）SpinDown →（0.6 秒）Idle
    void UpdateState(float dt)
    {
        bool fire = _wantFire && CanFire;
        _stateTime += dt;
        switch (Current)
        {
            case State.Idle:
                if (fire) Enter(State.SpinUp);
                break;
            case State.SpinUp:
                if (!fire) Enter(State.SpinDown);
                else if (_stateTime >= spinUpTime) { Enter(State.Firing); _shotTimer = 0f; }
                break;
            case State.Firing:
                if (!fire) { Enter(State.SpinDown); break; }
                _shotTimer -= dt;
                while (_shotTimer <= 0f)                                    // 每 1/15 秒一发（帧率低时一帧可能补几发）
                {
                    Shoot();
                    _shotTimer += 1f / Mathf.Max(1f, fireRate);
                }
                _shakeTimer -= dt;
                if (_shakeTimer <= 0f) { _shakeTimer = shakeEvery; Shake(); }
                break;
            case State.SpinDown:
                if (fire) Enter(State.SpinUp, Mathf.Clamp01(1f - _stateTime / spinDownTime) * spinUpTime);   // 还没停稳又开火：接着当前转速往上加
                else if (_stateTime >= spinDownTime) Enter(State.Idle);
                break;
        }
    }

    void Enter(State s, float startTime = 0f)
    {
        Current = s;
        _stateTime = startTime;
        if (s == State.Idle) ResetBarrel();                             // 停稳了：枪管回到「枪管未开火」那张图
    }

    // 枪管显示回 PSD 里默认显示的那张「枪管未开火」（Barrel1），另一张藏起来
    void ResetBarrel()
    {
        _barrelAlt = false;
        _barrelTimer = 0f;
        if (_rig == null) return;
        if (_rig.barrel1 != null) _rig.barrel1.enabled = true;
        if (_rig.barrel2 != null) _rig.barrel2.enabled = false;
    }

    // 枪管两张图交替：转得越快换得越勤
    void UpdateBarrel(float dt)
    {
        float interval;
        switch (Current)
        {
            case State.SpinUp: interval = Mathf.Lerp(barrelSlowInterval, barrelFastInterval, _stateTime / spinUpTime); break;   // 加速
            case State.Firing: interval = barrelFastInterval; break;                                                            // 全速
            case State.SpinDown: interval = Mathf.Lerp(barrelFastInterval, barrelSlowInterval * 1.5f, _stateTime / spinDownTime); break;   // 减速
            default: return;                                                                                                    // 不转
        }
        _barrelTimer -= dt;
        if (_barrelTimer > 0f) return;
        _barrelTimer = interval;
        _barrelAlt = !_barrelAlt;
        if (_rig == null) return;
        if (_rig.barrel1 != null) _rig.barrel1.enabled = !_barrelAlt;
        if (_rig.barrel2 != null) _rig.barrel2.enabled = _barrelAlt;
    }

    // 打一发：枪火、后坐、抛壳，通知外面
    void Shoot()
    {
        _flashAlt = !_flashAlt;
        if (_rig != null && _rig.flash != null) { _rig.flash.sprite = _flashAlt ? _flash2 : _flash1; _rig.flash.enabled = true; }
        _flashLeft = flashTime;
        _recoil = 1f;
        SpawnShell();
        if (showVisualBullets) SpawnBullet();
        if (Random.value < smokePerShot) SpawnSmoke(1f);                 // 枪口一缕烟
        _afterSmoke = afterSmokeTime;                                     // 停火后接着冒一会儿
        if (OnShot != null && _rig != null)
            OnShot(_rig.muzzle.position, ForwardWorld);
    }

    void UpdateFlashAndRecoil(float dt)
    {
        _flashLeft -= dt;
        bool lit = _flashLeft > 0f;
        if (_rig == null) return;
        if (_rig.flash != null && !lit) _rig.flash.enabled = false;
        if (_rig.flashLight != null) _rig.flashLight.intensity = lit ? flashLightIntensity : 0f;

        _recoil = Mathf.MoveTowards(_recoil, 0f, dt / Mathf.Max(0.001f, recoilReturn));   // 慢慢回正
        if (_rig.gun != null)
        {
            Vector3 back = -ForwardLocal;                                                      // 往枪口的反方向退（朝上时枪掉了头，照样是往后）
            _rig.gun.localPosition = _rig.gunRestPos + back * recoilDistance * _recoil;
            _rig.gun.localRotation = Quaternion.Euler(0f, 0f, _rig.layout.tilt ? recoilAngle * _recoil : 0f);   // 横向：枪口往上扬
        }
    }

    // 灯：断电 → 绿灯灭；弹药 < 20% → 黄灯闪；弹药 0 → 黄灯灭
    void UpdateLights()
    {
        Color off = new Color(0.22f, 0.22f, 0.22f, 1f);
        if (_rig == null) return;                                            // 纵向那张图没有提示灯
        if (_rig.lightPower != null) SetLight(_rig.lightPower, powered ? Color.white : off);
        if (_rig.lightAmmo != null)
        {
            if (!powered || ammo01 <= 0f) SetLight(_rig.lightAmmo, off);
            else if (ammo01 < 0.2f) SetLight(_rig.lightAmmo, (Time.time % ammoBlinkPeriod) < ammoBlinkPeriod * 0.5f ? ammoLowColor : off);
            else SetLight(_rig.lightAmmo, Color.white);
        }
    }

    // ============ 缺电 / 缺弹状态图标 ============
    // 四个朝向共用一个图标，不跟着炮身转、不翻转：
    //   位置：炮台图顶边往上 0.3（朝上时枪管往上伸会挡住 → 改放到底座底边往下 0.3）、水平居中；大小 0.35；
    //   缺电 = 闪电（黄）；缺弹 = 子弹（黄）；弹药 < 20% = 子弹（淡绿）；同时缺电缺弹只显示缺电；
    //   出现时 0.15 秒从 0 放大到 1；缺电 / 缺弹时 1 秒一次闪烁（透明度 1 ↔ 0.4）。
    Transform _icon;
    SpriteRenderer _iconBg, _iconSym;
    int _iconState;                        // 0 不显示、1 缺电、2 缺弹、3 弹药低
    float _iconPop, _iconTime;
    Facing _iconFacing = (Facing)(-1);     // 上次按哪个朝向摆的位置（朝向变了才重新量）
    static Sprite _iconBgSprite, _iconBolt, _iconBullet;

    void UpdateStatusIcon(float dt)
    {
        int want = !showStatusIcon ? 0 : !powered ? 1 : ammo01 <= 0f ? 2 : ammo01 < 0.2f ? 3 : 0;
        if (want == 0)
        {
            if (_icon != null && _icon.gameObject.activeSelf) _icon.gameObject.SetActive(false);
            _iconState = 0;
            return;
        }
        if (_icon == null) BuildStatusIcon();
        if (!_icon.gameObject.activeSelf) _icon.gameObject.SetActive(true);
        if (_iconState == 0) _iconPop = 0f;                                   // 刚出现：从 0 放大
        if (want != _iconState) _iconSym.sprite = want == 1 ? _iconBolt : _iconBullet;
        _iconState = want;
        if (_iconFacing != facing) { PlaceStatusIcon(); _iconFacing = facing; }

        _iconPop = Mathf.Min(1f, _iconPop + dt / 0.15f);
        _icon.localScale = Vector3.one * _iconPop;
        _iconTime += dt;
        float a = want == 3 ? 1f : Mathf.Lerp(0.4f, 1f, 0.5f + 0.5f * Mathf.Cos(_iconTime * Mathf.PI * 2f));   // 1 秒一个来回
        Color c = want == 3 ? iconLowColor : iconWarnColor;
        _iconSym.color = new Color(c.r, c.g, c.b, a);
        _iconBg.color = new Color(1f, 1f, 1f, a);
    }

    void BuildStatusIcon()
    {
        MakeIconSprites();
        GameObject go = new GameObject("StatusIcon");
        go.transform.SetParent(transform, false);                             // 挂在机炮本体上：不在横 / 纵那两套里，所以不跟着翻
        SortingGroup sg = go.AddComponent<SortingGroup>();
        sg.sortAtRoot = true;                                                 // 不跟机炮一起排：永远盖在人和建筑上面（像头顶的提示）
        sg.sortingOrder = 56;
        _icon = go.transform;
        _iconBg = NewIconPart("Frame", _iconBgSprite, 0);
        _iconSym = NewIconPart("Symbol", _iconBolt, 1);
    }

    SpriteRenderer NewIconPart(string name, Sprite s, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(_icon, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        RenderMats.MakeUnlit(sr);                                             // 自己发光：天黑也看得见
        return sr;
    }

    // 按现在这套图的外框摆图标：朝上 = 底座下面，其他 = 图顶上面
    void PlaceStatusIcon()
    {
        if (_rig == null || _icon == null) return;
        bool any = false;
        Bounds b = default(Bounds);
        foreach (SpriteRenderer sr in _rig.root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null || sr.sprite == null || !sr.enabled || sr == _rig.flash) continue;   // 枪火、藏起来的图不算
            Bounds wb = sr.bounds;
            Vector3 lo = transform.InverseTransformPoint(wb.min), hi = transform.InverseTransformPoint(wb.max);
            Bounds lb = new Bounds((lo + hi) * 0.5f, new Vector3(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y), 0f));
            if (!any) { b = lb; any = true; } else b.Encapsulate(lb);
        }
        if (!any) return;
        float half = iconSize * 0.5f;
        float y = facing == Facing.Up ? b.min.y - iconGap - half : b.max.y + iconGap + half;
        _icon.localPosition = new Vector3(b.center.x, y, 0f);
    }

    // 代码画三张图（64×64）：深底 + 四角框、闪电、子弹。符号画成白色，用颜色染成黄 / 绿。
    void MakeIconSprites()
    {
        if (_iconBgSprite != null) return;
        const int N = 64;
        float ppu = N / Mathf.Max(0.05f, iconSize);                           // 64 像素 = 0.35 单位
        Color clear = new Color(1f, 1f, 1f, 0f);
        Color bg = new Color32(0x0B, 0x14, 0x10, 0xCC);                       // #0B1410，alpha 0.8
        Color corner = new Color32(0x9F, 0xE8, 0xC0, 0xFF);                   // 四角框：终端绿
        Texture2D tb = NewIconTex(N), tl = NewIconTex(N), tu = NewIconTex(N);
        // 闪电（多边形，坐标原点左下）
        Vector2[] bolt = { new Vector2(38, 60), new Vector2(16, 30), new Vector2(30, 30), new Vector2(24, 4), new Vector2(48, 36), new Vector2(34, 36), new Vector2(44, 60) };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                // 深底 + 四角框（每个角一个 L 形：长 16、粗 4）
                bool edgeX = x < 4 || x >= N - 4, edgeY = y < 4 || y >= N - 4;
                bool nearX = x < 16 || x >= N - 16, nearY = y < 16 || y >= N - 16;
                bool isCorner = (edgeX && nearY) || (edgeY && nearX);
                tb.SetPixel(x, y, isCorner ? corner : bg);
                // 闪电
                tl.SetPixel(x, y, InPoly(bolt, x + 0.5f, y + 0.5f) ? Color.white : clear);
                // 子弹：弹头（上面圆尖）+ 弹身 + 底缘
                bool body = x >= 24 && x < 40 && y >= 12 && y < 38;
                float t = (y - 38f) / 16f;
                bool tip = y >= 38 && y < 54 && Mathf.Abs(x + 0.5f - 32f) <= 8f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
                bool rim = x >= 22 && x < 42 && y >= 7 && y < 12;
                tu.SetPixel(x, y, body || tip || rim ? Color.white : clear);
            }
        tb.Apply(); tl.Apply(); tu.Apply();
        Rect r = new Rect(0, 0, N, N);
        Vector2 mid = new Vector2(0.5f, 0.5f);
        _iconBgSprite = Sprite.Create(tb, r, mid, ppu);
        _iconBolt = Sprite.Create(tl, r, mid, ppu);
        _iconBullet = Sprite.Create(tu, r, mid, ppu);
    }

    static Texture2D NewIconTex(int n)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        return t;
    }

    // 点在不在多边形里（射线法）
    static bool InPoly(Vector2[] p, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
        return inside;
    }

    // 换灯的颜色，但保留原来的透明度（建造蓝图是半透明的）
    static void SetLight(SpriteRenderer sr, Color c)
    {
        c.a = sr.color.a;
        sr.color = c;
    }

    // 只在镜头里看得见机炮时才震屏
    void Shake()
    {
        if (ScreenEffectManager.Instance == null) return;
        foreach (SpriteRenderer r in _renderers) if (r != null && r.isVisible) { ScreenEffectManager.Instance.Shake(shakeStrength, shakeEvery * 0.6f); return; }
    }

    // ============ 抛壳 ============
    void SpawnShell()
    {
        if (_shellSprite == null || _rig == null || _rig.eject == null) return;
        if (_shells.Count >= maxShells) { Destroy(_shells[0].t.gameObject); _shells.RemoveAt(0); }   // 太多了：删最早的
        GameObject go = new GameObject("Shell");
        go.transform.position = _rig.eject.position;
        go.transform.localScale = new Vector3(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), 1f);
        GameObject pic = new GameObject("Pic");                                   // 图的轴心在左上角：挪一下让壳绕中心转
        pic.transform.SetParent(go.transform, false);
        pic.transform.localPosition = new Vector3(-ShellRect.width * 0.5f / PPU, ShellRect.height * 0.5f / PPU, 0f);
        SpriteRenderer sr = pic.AddComponent<SpriteRenderer>();
        sr.sprite = _shellSprite;
        sr.sortingOrder = 1;                                                      // 在机炮（整体 0）前面
        // 横向：向前上方（12-04 用户要求：壳往枪口那边抛；朝右时往右上飞）；纵向：从炮身往右边甩出去
        float baseAngle = facing == Facing.Left ? 135f : facing == Facing.Right ? 45f : 30f;
        float a = (baseAngle + Random.Range(-shellSpread, shellSpread)) * Mathf.Deg2Rad;
        float speed = Random.Range(shellSpeedMin, shellSpeedMax);
        _shells.Add(new Shell
        {
            t = go.transform, sr = sr,
            vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed,
            spin = Random.Range(-900f, 900f),                                     // 一边飞一边转
            groundY = (_rig.layout.tilt ? _rig.root.position.y : _rig.eject.position.y - 0.25f) + Random.Range(-0.15f, 0.05f),   // 落在机炮脚边附近（俯视角的「地面」）
        });
    }

    void UpdateShells(float dt)
    {
        for (int i = _shells.Count - 1; i >= 0; i--)
        {
            Shell s = _shells[i];
            if (s.t == null) { _shells.RemoveAt(i); continue; }
            if (!s.landed)
            {
                s.vel.y -= 9f * dt;                                               // 重力
                s.t.position += (Vector3)(s.vel * dt);
                s.t.Rotate(0f, 0f, s.spin * dt);
                if (s.vel.y < 0f && s.t.position.y <= s.groundY)                  // 落地：停住
                {
                    s.t.position = new Vector3(s.t.position.x, s.groundY, s.t.position.z);
                    s.landed = true;
                }
                continue;
            }
            s.life += dt;                                                         // 落地后过 shellLife 秒淡出
            float fade = Mathf.Clamp01((shellLife - s.life) / 0.8f);
            if (s.sr != null) s.sr.color = new Color(1f, 1f, 1f, fade);
            if (s.life >= shellLife) { Destroy(s.t.gameObject); _shells.RemoveAt(i); }
        }
    }

    // ============ 看得见的子弹（只是画面，不判定命中）============
    class Bullet { public Transform t; public Vector3 dir; public float left; }
    readonly List<Bullet> _bullets = new List<Bullet>();
    Sprite _bulletSp;

    void SpawnBullet()
    {
        if (_rig == null) return;
        if (_bulletSp == null) _bulletSp = Resources.Load<Sprite>(bulletSprite);
        if (_bulletSp == null) return;
        Vector3 dir = ForwardWorld;                                            // 枪口朝哪就往哪飞
        dir = Quaternion.Euler(0f, 0f, Random.Range(-1.2f, 1.2f)) * dir;      // 一点点散布
        GameObject go = new GameObject("Bullet");
        go.transform.position = _rig.muzzle.position;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.right, dir);   // 子弹图的尖头朝右
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _bulletSp;
        sr.sortingOrder = 3;
        RenderMats.MakeUnlit(sr);                                              // 曳光：暗处也看得见
        _bullets.Add(new Bullet { t = go.transform, dir = dir, left = visualBulletRange / Mathf.Max(1f, visualBulletSpeed) });
    }

    void UpdateBullets(float dt)
    {
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            Bullet b = _bullets[i];
            b.left -= dt;
            if (b.t == null || b.left <= 0f) { if (b.t != null) Destroy(b.t.gameObject); _bullets.RemoveAt(i); continue; }
            b.t.position += b.dir * visualBulletSpeed * dt;
        }
    }

    // ============ 烟：代码画的软边圆，慢慢变大、往上飘、变淡 ============
    class Smoke { public Transform t; public SpriteRenderer sr; public Vector3 vel; public float age, life, size0, size1, alpha; }
    readonly List<Smoke> _smoke = new List<Smoke>();
    float _afterSmoke;                     // 停火后还要冒烟多久
    float _wispTimer;                      // 停火冒烟的间隔
    static Sprite _puff;                   // 共用的软边圆（第一次用时生成）

    // 生成一张 64×64 的白色软边圆：中间不透明、边缘慢慢透明
    static Sprite PuffSprite()
    {
        if (_puff != null) return _puff;
        const int S = 64;
        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);                    // 离中心多远（0～1）
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);                                  // 平滑一点的边
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        _puff = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);   // 1 单位大小，靠缩放控制
        return _puff;
    }

    // 在枪口放一团烟。strength 1 = 开火时的烟，小于 1 = 停火后细细的一缕
    void SpawnSmoke(float strength)
    {
        if (_rig == null) return;
        if (_smoke.Count >= maxSmoke) { if (_smoke[0].t != null) Destroy(_smoke[0].t.gameObject); _smoke.RemoveAt(0); }
        Vector3 fwd = ForwardWorld;                                         // 枪口方向
        GameObject go = new GameObject("Smoke");
        go.transform.position = _rig.muzzle.position + fwd * Random.Range(0f, 0.05f) + new Vector3(0f, Random.Range(-0.02f, 0.02f), 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PuffSprite();
        sr.sortingOrder = 2;
        float g = Random.Range(0.62f, 0.78f);                               // 灰色深浅随机一点
        sr.color = new Color(g, g, g, 0f);
        _smoke.Add(new Smoke
        {
            t = go.transform, sr = sr,
            vel = fwd * Random.Range(0.05f, 0.25f) * strength + new Vector3(0f, Random.Range(0.12f, 0.3f), 0f),   // 往前一点、往上飘
            life = smokeLife * Random.Range(0.8f, 1.25f) * (strength < 1f ? 1.4f : 1f),
            size0 = smokeStartSize * strength,
            size1 = smokeEndSize * Mathf.Lerp(0.6f, 1f, strength),
            alpha = smokeAlpha * Mathf.Lerp(0.5f, 1f, strength),
        });
    }

    void UpdateSmoke(float dt)
    {
        // 停火后：枪口细细地冒一会儿烟（越来越稀）
        if (Current != State.Firing && _afterSmoke > 0f)
        {
            _afterSmoke -= dt;
            _wispTimer -= dt;
            if (_wispTimer <= 0f)
            {
                float k = Mathf.Clamp01(_afterSmoke / Mathf.Max(0.01f, afterSmokeTime));   // 1 → 0
                _wispTimer = Mathf.Lerp(0.25f, 0.08f, k);
                SpawnSmoke(0.45f * k + 0.15f);
            }
        }
        for (int i = _smoke.Count - 1; i >= 0; i--)
        {
            Smoke m = _smoke[i];
            m.age += dt;
            if (m.t == null || m.age >= m.life) { if (m.t != null) Destroy(m.t.gameObject); _smoke.RemoveAt(i); continue; }
            float u = m.age / m.life;                                       // 0 → 1
            m.t.position += m.vel * dt;
            m.vel *= 1f - 1.5f * dt;                                        // 越飘越慢
            m.t.localScale = Vector3.one * Mathf.Lerp(m.size0, m.size1, 1f - (1f - u) * (1f - u));   // 一开始长得快
            float a = u < 0.15f ? m.alpha * (u / 0.15f) : m.alpha * (1f - (u - 0.15f) / 0.85f);    // 先浓起来，再慢慢淡掉
            Color c = m.sr.color; c.a = a; m.sr.color = c;
        }
    }

    // 清掉地上所有弹壳（测试面板用）
    public void ClearShells()
    {
        ClearShellsOnly();
        foreach (Bullet b in _bullets) if (b.t != null) Destroy(b.t.gameObject);
        _bullets.Clear();
        foreach (Smoke m in _smoke) if (m.t != null) Destroy(m.t.gameObject);
        _smoke.Clear();
    }

    void ClearShellsOnly()
    {
        foreach (Shell s in _shells) if (s.t != null) Destroy(s.t.gameObject);
        _shells.Clear();
    }

    void OnDisable()
    {
        _wantFire = false;
        Current = State.Idle;
        ResetBarrel();                                                  // 隐藏 / 关掉时也回到不开火的枪管
        if (_rigH != null) ResetRig(_rigH);
        if (_rigV != null) ResetRig(_rigV);
        ClearShells();
    }
}
