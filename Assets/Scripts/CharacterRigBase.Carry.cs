using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// 手部连接点与搬运（CharacterRigBase 的一部分，partial；npc1、npc2 和以后的角色共用）
// 方案卡「初始营地与军械」第 5.55 步（12-17 用户定）
//
// 【连接点】每个角色身上固定 3 个：左手点、右手点（挂在两只手上，跟着手动）、双手搬运点（胸前两手中间，挂在身体上）。
//           以后所有能捡起来的东西都挂到这 3 个点上。搬运点的位置每个角色自己填（carryPoint，PSD 原图坐标，Inspector 可调）。
// 【物品】物品表 CarryItems：图在哪、十字握持点（原图像素，从左上角量；null = 先用图的正中心）、单手 / 双手。
//         拿起时让物品的握持点对准连接点。物品图原尺寸，不缩小。枪不走这一套（枪还是「持枪手跟着枪走」）。
// 【收枪】要抱东西时手上有步枪：把「从背带 / 胸挂取出」的动画倒着播，播完枪回到挂载点；
//         手枪 / 其他东西没有取出动画：直接收回去。放下东西后，再拿枪会照常播取出动画。
// 【抱的动作】代码做：两只手移到物品两边抱住，物品跟着步伐上下轻晃（慢—快—慢）。以后有了画好的「双手搬运手」再换。
// 【朝向】角色只有左 / 右两个朝向（朝左 = 整个翻过去），没有背对镜头的图，所以抱着的东西一直画在身体前面。
// 对外：Carry("turret_mag") 抱起 / Carry(null) 放下；CarryingId 现在抱着什么。
// ============================================================================
public abstract partial class CharacterRigBase
{
    [Header("搬运（双手抱东西；搬运点的位置在各角色的 Carry Point 里调）")]
    public float carryBlendTime = 0.25f;                 // 两只手移到胸前 / 放回身体两边用几秒
    public float carryBob = 0.012f;                      // 物品跟着步伐上下晃多少（单位；走得越快越明显，站着不晃）
    public float carryHandInset = 0.02f;                 // 手往物品里面收多少（单位；越大手越压在物品边上）
    public float carryHandY = -0.03f;                    // 手比物品中心低多少（单位；负 = 往下）

    // —— 物品表：能抱 / 拿的东西 ——
    public class CarryItemDef
    {
        public string sprite;                            // 图（Resources 下的路径）
        public Vector2? grip;                            // 十字握持点（原图像素，从左上角量）；null = 先用图的正中心
        public bool twoHanded;                           // true = 双手（挂双手搬运点），false = 单手（挂左手点）
    }
    public static readonly Dictionary<string, CarryItemDef> CarryItems = new Dictionary<string, CarryItemDef>
    {
        // 机炮弹匣（弹药柜里放的、炮台上挂的那张）：双手。握持点：图上还没标十字线，先用正中心（12-17 用户选 A；设计部标好后填这里）
        { "turret_mag", new CarryItemDef { sprite = "BuildingArt/Turret_ABA61A/Turret_ABA61A_AmmoBox", grip = null, twoHanded = true } },
    };

    // 测试窗口（AnimTestHub）里「抱机炮弹匣」那一项的 key
    public const string CarryTestKey = "carry:turret_mag";

    // —— 角色自己填的 ——
    protected virtual Vector2 CarryChestLocal => new Vector2(0f, 0.3f);   // 双手搬运点在身体节点里的位置（各角色按 carryPoint 换算）
    protected virtual int CarryItemOrder => 25;                           // 抱着的东西画在第几层（两只手再往前一层）
    protected virtual void PutAwayHeld() { Hold(null); }                  // 把手上的东西收起来（变成空手）

    // —— 连接点 ——
    Transform _ptHandL, _ptHandR, _ptCarry;
    public Transform HandPointL { get { EnsureCarryPoints(); return _ptHandL; } }   // 左手连接点
    public Transform HandPointR { get { EnsureCarryPoints(); return _ptHandR; } }   // 右手连接点
    public Transform CarryPoint { get { EnsureCarryPoints(); return _ptCarry; } }   // 双手搬运点（胸前）

    // —— 现在的状态 ——
    string _carryWant;                     // 想抱什么（外面要求的；null = 不抱）
    string _carryId;                       // 实际已经抱在手上的（要先收完枪才抱得上）
    SpriteRenderer _carryItem;             // 抱着的那张图
    bool _carryTwoHanded;                  // 现在这件是不是双手
    Vector2 _carryGrip;                    // 握持点相对图轴心的位置（单位）
    Vector2 _carryCenterRel;               // 图的中心相对握持点的位置（单位）
    float _carryHalfW;                     // 图的一半宽（单位）
    float _carryK;                         // 两只手抱住的程度（0 = 平时，1 = 抱住）
    float _carryBobNow;                    // 这一帧物品往上晃了多少
    int _handLOrder0 = int.MinValue, _handROrder0 = int.MinValue;   // 两只手原来的层（放下后还原）

    public string CarryingId => _carryId;                                  // 现在抱着什么（null = 没抱）
    protected bool CarryWanted => _carryWant != null;                      // 要抱东西了（角色选「手上拿什么」时：这时候空手）
    protected bool GunStowing => _drawT >= 0f && _drawRev;                 // 正在倒着播取出动画（把枪收回挂载点）

    // 抱起 / 放下。itemId = 物品表里的 id；null = 放下
    public void Carry(string itemId)
    {
        if (itemId != null && !CarryItems.ContainsKey(itemId))
        {
            Debug.LogWarning("[CharacterRigBase] 物品表里没有这件东西：" + itemId);
            itemId = null;
        }
        _carryWant = itemId;
        if (itemId != null && _built && !_dead) BeginPutAway();          // 马上开始收枪（不等下一帧，免得别的逻辑抢先把枪直接藏掉）
    }

    // 测试窗口用：key 是「抱 xxx」就抱起来返回 true；选了别的东西就先放下、返回 false
    protected bool TestCarry(string key)
    {
        if (key != null && key.StartsWith("carry:")) { Carry(key.Substring(6)); return true; }
        Carry(null);
        return false;
    }

    // 手上有东西：收起来（步枪倒着播取出动画；正在取出 = 直接倒回去；其他东西直接收）
    void BeginPutAway()
    {
        if (_held == null || GunStowing) return;                         // 已经空手 / 正在收
        if (_drawT >= 0f) { _drawRev = true; return; }                   // 取到一半：从这里倒回去
        if (!StartGunStow()) PutAwayHeld();                              // 不是能倒着播的步枪：直接收
    }

    // 建 3 个连接点（第一次用到时建；角色拼好以后才有手和身体）
    void EnsureCarryPoints()
    {
        if (_ptCarry != null || _body == null) return;
        _ptHandL = new GameObject("PointHandL").transform;               // 左手连接点：就在左手的手腕（手的轴心）上
        _ptHandL.SetParent(_handL, false);
        _ptHandR = new GameObject("PointHandR").transform;               // 右手连接点
        _ptHandR.SetParent(_handR, false);
        _ptCarry = new GameObject("PointCarry").transform;               // 双手搬运点：胸前，跟着身体颠动 / 摇摆 / 翻身
        _ptCarry.SetParent(_body, false);
        _ptCarry.localPosition = CarryChestLocal;
        _carryItem = new GameObject("CarriedItem").AddComponent<SpriteRenderer>();
        _carryItem.transform.SetParent(_ptCarry, false);
        _carryItem.enabled = false;
    }

    // 每帧（手上的动作之前）：收枪 → 抱上；放下
    void UpdateCarry(float dt)
    {
        if (_dead)                                                       // 倒下了：怀里的东西不画了（游戏里补弹系统会处理弹匣）
        {
            if (_carryId != null) ShowCarry(null);
            _carryK = 0f;
            return;
        }
        if (_carryWant != null)
        {
            if (_held != null) BeginPutAway();                           // 手上还有东西：先收（正在收就等着）
            else if (_carryId != _carryWant) ShowCarry(_carryWant);      // 手空了：抱上
        }
        else if (_carryId != null) ShowCarry(null);                      // 不抱了：放下

        float want = _carryId != null && _carryTwoHanded ? 1f : 0f;      // 双手抱着 = 两只手移到胸前
        _carryK = Mathf.MoveTowards(_carryK, want, dt / Mathf.Max(0.01f, carryBlendTime));
        if (_carryK <= 0f) RestoreHandOrders();                          // 手完全放回去了：层也还原
    }

    // 把这件东西拿到连接点上（null = 拿掉）
    void ShowCarry(string id)
    {
        _carryId = id;
        EnsureCarryPoints();
        if (_carryItem == null) return;
        if (id == null) { _carryItem.enabled = false; return; }

        CarryItemDef d = CarryItems[id];
        Sprite s = Resources.Load<Sprite>(d.sprite);
        if (s == null) { Debug.LogWarning("[CharacterRigBase] 找不到物品图：" + d.sprite); _carryId = null; _carryItem.enabled = false; return; }

        // 握持点（原图像素，从左上角量）→ 相对图轴心的位置（单位）
        float ppu = s.pixelsPerUnit;
        Vector2 gp = d.grip ?? new Vector2(s.rect.width * 0.5f, s.rect.height * 0.5f);   // 没标十字线：图的正中心
        _carryGrip = new Vector2((gp.x - s.pivot.x) / ppu, (s.rect.height - gp.y - s.pivot.y) / ppu);
        _carryCenterRel = (Vector2)s.bounds.center - _carryGrip;        // 图的中心离握持点多远（手按图的两边抱）
        _carryHalfW = s.bounds.extents.x;
        _carryTwoHanded = d.twoHanded;

        _carryItem.sprite = s;                                           // 原图原尺寸，不缩小
        _carryItem.transform.SetParent(d.twoHanded ? _ptCarry : _ptHandL, false);   // 双手 → 胸前搬运点；单手 → 左手点
        _carryItem.transform.localPosition = -(Vector3)_carryGrip;       // 图往回挪：握持点正好落在连接点上
        _carryItem.transform.localRotation = Quaternion.identity;
        _carryItem.transform.localScale = Vector3.one;

        SpriteRenderer refSr = _handL != null ? _handL.GetComponent<SpriteRenderer>() : null;
        if (refSr != null)
        {
            _carryItem.sortingLayerID = refSr.sortingLayerID;            // 和身体同一个排序层
            _carryItem.sharedMaterial = refSr.sharedMaterial;            // 和身体一样受光
        }
        _carryItem.sortingOrder = CarryItemOrder;                        // 在身体、挂件、面罩前面（抱在身前）
        _carryItem.enabled = true;
        if (d.twoHanded) RaiseHandOrders();                              // 两只手画在物品上面（抱住它）
    }

    // 两只手提到物品前面一层（记下原来的层）
    void RaiseHandOrders()
    {
        SpriteRenderer l = _handL != null ? _handL.GetComponent<SpriteRenderer>() : null;
        SpriteRenderer r = _handR != null ? _handR.GetComponent<SpriteRenderer>() : null;
        if (l != null) { if (_handLOrder0 == int.MinValue) _handLOrder0 = l.sortingOrder; l.sortingOrder = CarryItemOrder + 1; }
        if (r != null) { if (_handROrder0 == int.MinValue) _handROrder0 = r.sortingOrder; r.sortingOrder = CarryItemOrder + 1; }
    }

    // 两只手的层还原
    void RestoreHandOrders()
    {
        if (_handLOrder0 != int.MinValue && _handL != null) _handL.GetComponent<SpriteRenderer>().sortingOrder = _handLOrder0;
        if (_handROrder0 != int.MinValue && _handR != null) _handR.GetComponent<SpriteRenderer>().sortingOrder = _handROrder0;
        _handLOrder0 = _handROrder0 = int.MinValue;
    }

    // 每帧（走路摆好手之后）：物品跟着步伐晃；两只手移到物品两边
    void PoseCarry()
    {
        if (_ptCarry == null) return;
        _ptCarry.localPosition = CarryChestLocal;                        // 搬运点（Inspector 里调了马上生效）

        // 物品上下晃：跟着步伐摆动（_sv 在两头停得久、中间快 = 慢—快—慢），站着不晃
        _carryBobNow = carryBob * _sv * _move;
        if (_carryItem != null && _carryItem.enabled)
            _carryItem.transform.localPosition = -(Vector3)_carryGrip + new Vector3(0f, _carryBobNow, 0f);

        if (_carryK <= 0f || _dead) return;                              // 没在抱：手照走路的样子
        float e = Ease(_carryK);
        Vector2 cp = (Vector2)_ptCarry.localPosition + _carryCenterRel + new Vector2(0f, _carryBobNow);   // 物品中心（身体节点坐标）
        float sideL = _handLBase.x < cp.x ? -1f : 1f;                    // 左手原来在物品哪一边，就抱哪一边
        float w = Mathf.Max(0f, _carryHalfW - carryHandInset);
        PoseHandTo(_handL, cp + new Vector2(sideL * w, carryHandY), e);
        PoseHandTo(_handR, cp + new Vector2(-sideL * w, carryHandY), e);
    }

    // 手从走路的位置移到 target（e = 0 原地，1 到位），手转正
    static void PoseHandTo(Transform hand, Vector2 target, float e)
    {
        if (hand == null) return;
        Vector3 p = hand.localPosition;
        hand.localPosition = Vector3.Lerp(p, new Vector3(target.x, target.y, p.z), e);
        hand.localRotation = Quaternion.Slerp(hand.localRotation, Quaternion.identity, e);
    }
}
