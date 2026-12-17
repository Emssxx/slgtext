using UnityEngine;

// ============================================================================
// TurretAmmo —— 机炮的弹量（方案卡「初始营地与军械」核心规则第 7 条，派单 D36）
//
// 【规则】1 个机炮弹匣 = 300 发，炮台最多装 300 发（= 1 个弹匣，数值在 BuildableData.turretAmmoBox）。
//   补弹 = 换弹匣：换完弹量 = 300；旧弹匣连同里面剩下的子弹一起作废（不退回仓库）。
// 【它管什么】只管「还剩几发」：每打出一发扣 1；把剩余比例交给动画（TurretAnim.ammo01），
//   于是黄灯闪、缺弹图标、打空后不能开火都照 TurretAnim 原来的规则走。
// 【它不管什么】谁去搬弹匣、从哪拿（弹药柜 / 仓库）—— 那是以后补弹流程的事，补弹那一步只要调用 LoadMagazine()。
// 【测试】运行中选中机炮，在 Inspector 里勾「Test Load Magazine」= 换一个弹匣；勾「Test Spend 100」= 假装打掉 100 发。
// ============================================================================
[RequireComponent(typeof(TurretAnim))]
public class TurretAmmo : MonoBehaviour
{
    [Tooltip("1 个弹匣几发 = 炮台最多装几发（建造时按 BuildableData.turretAmmoBox 填，默认 300）")]
    public int magazineSize = 300;

    [Tooltip("现在还剩几发（只读看着就行，测试时也可以直接改）")]
    public int rounds;

    [Tooltip("刚建好时是不是满的（开局缺弹的炮台以后由开局布置那一步关掉）")]
    public bool startFull = true;

    [Tooltip("开 = 子弹再少也不自动派人来补（开局右炮台的缺口用；装上一次弹匣后自动关掉，之后照常自动补）")]
    public bool holdAutoResupply;

    // 场上所有机炮（补弹系统 TurretResupply 从这里找要补的炮台）
    public static readonly System.Collections.Generic.List<TurretAmmo> All = new System.Collections.Generic.List<TurretAmmo>();
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }   // 出现：登记
    void OnDisable() { All.Remove(this); }                        // 消失 / 被拆：除名

    [Header("测试（运行中勾一下就执行，执行完自动取消勾）")]
    public bool testLoadMagazine;   // 换一个弹匣（装完 = 300）
    public bool testSpend100;       // 假装打掉 100 发（看黄灯 / 缺弹图标用）

    TurretAnim _anim;               // 同一个物体上的机炮动画

    void Awake()
    {
        _anim = GetComponent<TurretAnim>();
        if (startFull) rounds = magazineSize;          // 刚建好：满的
        _anim.OnShot += OnShot;                         // 每打出一发，扣 1
        SyncAnim();
    }

    void OnDestroy()
    {
        if (_anim != null) _anim.OnShot -= OnShot;
    }

    // 补弹 = 换弹匣：旧弹匣（剩多少都一样）直接作废，装上一个新的 → 弹量 = 一个弹匣
    public void LoadMagazine()
    {
        rounds = magazineSize;
        holdAutoResupply = false;                       // 开局缺口补上了：以后照常自动补
        SyncAnim();
    }

    // 剩余比例（0～1），给 UI / 以后的补弹判断用（例如低于 30% 派人去补）
    public float Fraction => magazineSize > 0 ? (float)rounds / magazineSize : 0f;

    // 打出一发
    void OnShot(Vector3 muzzle, Vector3 dir)
    {
        rounds = Mathf.Max(0, rounds - 1);
        SyncAnim();                                     // 马上更新：打到 0 时同一帧就停火
    }

    void Update()
    {
        if (testLoadMagazine) { testLoadMagazine = false; LoadMagazine(); }
        if (testSpend100) { testSpend100 = false; rounds = Mathf.Max(0, rounds - 100); }
        rounds = Mathf.Clamp(rounds, 0, magazineSize);  // 不会超过一个弹匣（Inspector 里手改也一样）
        SyncAnim();
    }

    // 把弹量交给动画：动画按这个比例亮黄灯、显示缺弹图标、0 发时打不出
    void SyncAnim()
    {
        if (_anim != null) _anim.ammo01 = Fraction;
    }
}
