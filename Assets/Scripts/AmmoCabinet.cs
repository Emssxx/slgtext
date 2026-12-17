using UnityEngine;
using UnityEngine.Rendering;                 // SortingGroup：整个柜子当成一层排前后

// ============================================================================
// AmmoCabinet —— 机炮弹药柜显示（方案卡「初始营地与军械」分派第 2 步，派单 D37）
//
// 【它做什么】给它一个弹匣数（0～6），它就从 01 号格往后画几个机炮弹匣；数字一变马上重画。
//   画的 = 真有的：柜里画几个，就是有几个（1 个机炮弹匣 = 300 发，见 TurretAmmo）。
// 【图】Resources/CampArt/AmmoCabinet（空柜子 6 格，1000 PPU，轴心在脚底正中）
//       弹匣 = 炮台身上那张 BuildingArt/Turret_ABA61A/Turret_ABA61A_AmmoBox（原尺寸、不缩小、不翻转）
// 【这次不做】谁来拿、拿去装炮台（存取规则）、建造菜单、开局预置、占地挡路 —— 第 4 步或以后。
// 【测试】场景里建一个空物体，挂上本组件，运行后在 Inspector 里拖「Magazines」0～6。
// ============================================================================
public class AmmoCabinet : MonoBehaviour
{
    public const int Capacity = 6;           // 柜子一共 6 格

    [Tooltip("柜里有几个机炮弹匣（0～6），从 01 号格往后填")]
    [Range(0, Capacity)]
    public int magazines = 2;

    // 6 个格子的位置（弹匣图的中心，相对柜子轴心，单位；设计部提示单第三节）
    static readonly Vector2[] Slots =
    {
        new Vector2(-0.21f, 1.044f), new Vector2(0.21f, 1.044f),   // 01 上层左、02 上层右
        new Vector2(-0.21f, 0.657f), new Vector2(0.21f, 0.657f),   // 03 中层左、04 中层右
        new Vector2(-0.21f, 0.270f), new Vector2(0.21f, 0.270f),   // 05 下层左、06 下层右
    };

    // 场上所有弹药柜（补弹系统 TurretResupply 从这里找弹匣）
    public static readonly System.Collections.Generic.List<AmmoCabinet> All = new System.Collections.Generic.List<AmmoCabinet>();
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }   // 出现：登记
    void OnDisable() { All.Remove(this); }                        // 消失：除名

    // 柜子里那张机炮弹匣图（NPC 抱着走时，胸前挂的也是这张）
    public static Sprite MagazineSprite => Resources.Load<Sprite>("BuildingArt/Turret_ABA61A/Turret_ABA61A_AmmoBox");

    SpriteRenderer[] _mags = new SpriteRenderer[Capacity];   // 6 个弹匣图（先都建好，有几个就显示几个）
    int _shown = -1;                                          // 现在显示了几个（-1 = 还没画过）

    void Awake()
    {
        // 整个柜子当成一层：按脚底（轴心）的 Y 和 NPC / 建筑排前后
        SortingGroup sg = gameObject.AddComponent<SortingGroup>();
        sg.sortingOrder = BuildManager.YSortOrder;

        // 空柜子（受光）
        SpriteRenderer cab = new GameObject("Cabinet").AddComponent<SpriteRenderer>();
        cab.transform.SetParent(transform, false);
        cab.sprite = CampArt.Load("AmmoCabinet");
        cab.sortingOrder = 0;                                     // 组内最底层

        // 6 个弹匣图：中心对准格子，组内顺序 1～6（柜子上面）
        Sprite mag = Resources.Load<Sprite>("BuildingArt/Turret_ABA61A/Turret_ABA61A_AmmoBox");
        if (mag == null) Debug.LogWarning("[AmmoCabinet] 找不到机炮弹匣图 BuildingArt/Turret_ABA61A/Turret_ABA61A_AmmoBox");
        for (int i = 0; i < Capacity; i++)
        {
            SpriteRenderer sr = new GameObject("Mag_0" + (i + 1)).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = mag;
            // 图的中心对准格子（这张图轴心就在正中，保险起见还是按图的范围算中心）
            Vector3 c = mag != null ? mag.bounds.center : Vector3.zero;
            sr.transform.localPosition = new Vector3(Slots[i].x - c.x, Slots[i].y - c.y, 0f);
            sr.sortingOrder = i + 1;
            sr.enabled = false;                                   // 先藏起来，Refresh 决定显示几个
            _mags[i] = sr;
        }
        Refresh();
    }

    void Update()
    {
        if (_shown != magazines) Refresh();                       // 数字变了（Inspector 或代码改的）：重画
    }

    // 给代码用：设成几个弹匣（第 4 步开局预置、以后的存取规则用）
    public void SetCount(int n) { magazines = n; Refresh(); }

    // 有几个画几个：01 到第 n 格显示，后面的藏起来（拿走一个 = 最后一格空出来）
    void Refresh()
    {
        magazines = Mathf.Clamp(magazines, 0, Capacity);
        for (int i = 0; i < Capacity; i++)
            if (_mags[i] != null) _mags[i].enabled = i < magazines;
        _shown = magazines;
    }
}
