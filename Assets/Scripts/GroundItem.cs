using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;                 // SortingGroup：整个物品当成一层排前后

// ============================================================================
// GroundItem —— 通用的「地上物品」（方案卡「初始营地与军械」第 5.6 步，12-17 用户定）
//
// 【它是什么】掉在地上、可以被 NPC 捡起来的一件东西。给它一个物品 id 和位置，它就把这件东西的图画在地上。
//   这次只接「机炮弹匣」（turret_mag：抱弹匣的人倒下 / 被打断时掉的）。
//   以后外出规则第 9 条「背包掉落」也用它（到时候只要往 CharacterRigBase.CarryItems 物品表里加图）。
// 【图】用 CharacterRigBase.CarryItems 物品表里的图（和抱在手上的是同一张）：原图原尺寸，不缩小。
//   图的底边贴在掉下的位置（脚底），按脚底的上下和 NPC / 建筑排前后。
// 【会不会消失】掉的那一刻在营地范围里（CampZone）= 一直留着；在营地外 = 下一次合雾时消失
//   （RegionDirector 区域消失时调 ClearOutsideCamp，和外出规则第 9 条一样）。
// 【认领】某个 NPC 决定去捡它时记下名字（reservedBy），别人就不会再被派去捡同一个。
// 运行时由代码生成（Spawn），不用改场景。纯规则，不走 LLM。
// ============================================================================
public class GroundItem : MonoBehaviour
{
    // 场上所有地上物品（补弹系统从这里找地上的机炮弹匣）
    public static readonly List<GroundItem> All = new List<GroundItem>();

    public string itemId;                    // 这是什么东西（物品表里的 id，例如 "turret_mag"）
    public bool inCamp;                      // 掉的时候在不在营地里（在 = 合雾也不消失）
    public string reservedBy;                // 已经有谁要来捡（NPC id；null = 没人认领）

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }   // 出现：登记
    void OnDisable() { All.Remove(this); }                        // 消失：除名

    // 在 pos（脚底位置）放一件 itemId。找不到图也照样生成（只是看不见），返回这个物品。
    public static GroundItem Spawn(string itemId, Vector3 pos)
    {
        GameObject go = new GameObject("GroundItem_" + itemId);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);    // 2D：z 归零
        GroundItem gi = go.AddComponent<GroundItem>();
        gi.itemId = itemId;
        gi.inCamp = CampZone.Contains(pos);                      // 掉在营地里还是营地外（决定合雾时消不消失）

        // 整个物品当成一层：按脚底（物体位置）的 Y 和 NPC / 建筑排前后（同 AmmoCabinet）
        SortingGroup sg = go.AddComponent<SortingGroup>();
        sg.sortingOrder = BuildManager.YSortOrder;

        // 物品图：底边贴在脚底，左右居中（原图原尺寸）
        Sprite s = null;
        if (CharacterRigBase.CarryItems.TryGetValue(itemId, out CharacterRigBase.CarryItemDef d)) s = Resources.Load<Sprite>(d.sprite);
        if (s == null) Debug.LogWarning("[GroundItem] 找不到物品图：" + itemId);
        else
        {
            SpriteRenderer sr = new GameObject("Art").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(go.transform, false);
            sr.sprite = s;
            Bounds b = s.bounds;                                  // 图的范围（相对图的轴心）
            sr.transform.localPosition = new Vector3(-b.center.x, -b.min.y, 0f);   // 往上挪：底边 = 脚底；往左右挪：中线 = 脚底
            sr.sortingOrder = 0;
        }
        return gi;
    }

    // 最近的、没人认领的某种地上物品（from 量距离）。没有返回 null。
    public static GroundItem Nearest(string itemId, Vector3 from)
    {
        GroundItem best = null;
        float bestDist = float.MaxValue;
        foreach (GroundItem g in All)
        {
            if (g == null || g.itemId != itemId || !string.IsNullOrEmpty(g.reservedBy)) continue;
            float d = (g.transform.position - from).sqrMagnitude;
            if (d < bestDist) { best = g; bestDist = d; }
        }
        return best;
    }

    // 地上有几个没人认领的某种物品
    public static int CountFree(string itemId)
    {
        int n = 0;
        foreach (GroundItem g in All) if (g != null && g.itemId == itemId && string.IsNullOrEmpty(g.reservedBy)) n++;
        return n;
    }

    // 合雾（区域消失）时调：营地外的地上物品全部消失；营地里的留着
    public static void ClearOutsideCamp()
    {
        for (int i = All.Count - 1; i >= 0; i--)                  // 倒着删（删的时候 All 会变短）
        {
            GroundItem g = All[i];
            if (g == null || g.inCamp) continue;
            Destroy(g.gameObject);
        }
    }

    // 被捡起：从地上拿掉
    public void PickUp() { Destroy(gameObject); }
}
