using UnityEngine;
using UnityEngine.Rendering;                 // SortingGroup：整把枪当成一层排前后

// ============================================================================
// StaticGun —— 静态枪（方案卡「初始营地与军械」核心规则第 3 条，派单 D36）
//
// 【它是什么】照 WeaponDef 用枪自己的部件拼出一把「不动的整枪」：
//   原尺寸、不缩小（和 NPC 手上拿的一样大）、不带持枪手、不带动画、枪口朝右，原点 = 枪的中心（WeaponDef.mountCenter）。
//   不导出成一张整图，每次都是用部件现拼（以后改了枪的部件，这里自动跟着变）。
// 【谁在用】
//   · NPC 身上挂着的枪（枪套、胸挂、背带）：CharacterRigBase.BuildGunPicture 现在直接调用这里的 Build()。
//   · 以后：武器架、地面掉落、战利品展示。
// 【两种用法】
//   1. 代码里：StaticGun.Build(枪的数据, 挂在谁下面, 照着谁的排序/材质, 名字) → 返回拼好的整枪（Transform）。
//   2. 场景里：空物体上挂本组件，Weapon Id 填枪的 id（例如 aba-ar15、aba-m2），运行后自己拼出来；
//      运行中改 Weapon Id 也会马上换。
// ============================================================================
public class StaticGun : MonoBehaviour
{
    [Tooltip("枪的 id（WeaponDef），例如 aba-ar15、aba-m2、aba-17、aba-p225")]
    public string weaponId = "aba-ar15";

    [Tooltip("整把枪的前后顺序（和建筑 / NPC 一样默认 1）")]
    public int sortingOrder = 1;

    Transform _pic;          // 现在拼好的那把枪
    string _builtId;         // 拼的是哪把（weaponId 变了就重拼）

    void Start() { Rebuild(); }

    void Update()
    {
        if (_builtId != weaponId) Rebuild();   // 运行中改了枪：重拼
    }

    // 换一把枪（代码里调用；武器架以后用它）
    public void SetWeapon(string id)
    {
        weaponId = id;
        Rebuild();
    }

    // 拆掉旧的，按 weaponId 重新拼一把
    void Rebuild()
    {
        _builtId = weaponId;
        if (_pic != null) { Destroy(_pic.gameObject); _pic = null; }
        WeaponDef d = WeaponDef.Get(weaponId);
        if (d == null) { Debug.LogWarning("[StaticGun] 没有这把枪：" + weaponId); return; }
        _pic = Build(d, transform, null, "Gun_" + d.id);
        _pic.GetComponent<SortingGroup>().sortingOrder = sortingOrder;   // 场景里单独放：用自己的前后顺序
    }

    // ---------------- 拼枪（通用，NPC 身上挂的枪也用这个）----------------
    // d      = 枪的数据（部件图、每个部件的位置、枪的中心）
    // parent = 拼好的枪挂在谁下面
    // like   = 照着它的排序层 / 前后顺序 / 材质（null = 用默认：受光）
    // name   = 拼出来的物体叫什么
    public static Transform Build(WeaponDef d, Transform parent, SpriteRenderer like, string name)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        SortingGroup sg = root.AddComponent<SortingGroup>();                  // 整把枪当一层（部件之间按枪自己的前后顺序）
        if (like != null) { sg.sortingLayerID = like.sortingLayerID; sg.sortingOrder = like.sortingOrder; }
        Vector2 center = d.mountCenter != Vector2.zero ? d.mountCenter : d.grip;   // 枪的中心（没填就用握把）
        foreach (WeaponPart p in d.parts)
        {
            if (p == null || p.hand || string.IsNullOrEmpty(p.path)) continue;   // 持枪手 / 没有图的锚点不要
            Sprite s = Resources.Load<Sprite>(d.artFolder + "/" + p.path);
            if (s == null) { Debug.LogWarning("[StaticGun] 找不到素材：" + d.artFolder + "/" + p.path); continue; }
            SpriteRenderer sr = new GameObject(p.name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root.transform, false);
            sr.transform.localPosition = CanvasToLocal(p.pivot - center);      // 部件相对枪中心的位置（和拿在手上一样）
            sr.sprite = s;
            sr.sortingOrder = p.order;                                          // 部件之间的前后（枪自己定）
            if (like != null) sr.sharedMaterial = like.sharedMaterial;         // 和身上其他部件一样受光
        }
        return root.transform;
    }

    // 原图像素坐标 → 本地坐标（单位）。用的比例和角色一模一样，所以枪的大小和 NPC 手上的一致
    static Vector3 CanvasToLocal(Vector2 px)
    {
        return new Vector3(px.x / CharacterRigBase.PPU_FULL, -px.y / CharacterRigBase.PPU_FULL, 0f);
    }
}
