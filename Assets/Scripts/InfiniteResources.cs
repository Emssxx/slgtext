using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// ============================================================================
// 测试用：资源无限开关（按 F3 开 / 关）
//   开着的时候，每 0.5 秒把仓库里的「建造 / 研究材料」补到 999 个：
//     木材、石头、矿石、纤维、纳米物质、异变结晶，以及所有建造物造价里用到的材料。
//   不改任何扣材料的代码（NPC 建造、蓝图、终端研究照常扣），只是扣完马上补满，
//   所以界面上的数字、各种「够不够」判断都正常工作。
//   净化水也补（仓库里的 water）；食物、药品、武器不补（会影响 NPC 生存测试）；电力也不管。
//   关掉时把这些材料恢复成打开前的数量。
//   运行时自己生成，不用改场景。
// ============================================================================
public class InfiniteResources : MonoBehaviour
{
    public static bool On { get; private set; }       // 现在开着没有
    const int FullAmount = 999;                        // 补到多少个
    const float RefillInterval = 0.5f;                 // 多久补一次（秒）

    // 一定要补的基础材料（建造物造价之外再加上这些）
    static readonly string[] BaseItems =
    {
        ResourceInfo.WoodItem, ResourceInfo.StoneItem, ResourceInfo.OreItem, ResourceInfo.FiberItem,
        "nano", "crystal",
        WaterWorks.WaterItem,   // 净化水（12-17 用户要求：测试时水也无限）
    };

    readonly Dictionary<string, int> _before = new Dictionary<string, int>();   // 打开前每种材料有几个（关掉时恢复）
    float _timer;
    GUIStyle _style;

    // 进 Play 时自动生成一个（不用往场景里拖）
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        On = false;
        GameObject go = new GameObject("InfiniteResources");
        go.AddComponent<InfiniteResources>();
        DontDestroyOnLoad(go);
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && !ChatManager.InputFocused && kb.f3Key.wasPressedThisFrame) Toggle();

        if (!On) return;
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = RefillInterval;
        Refill();
    }

    void Toggle()
    {
        WorldManager wm = WorldManager.Instance;
        if (wm == null) return;
        On = !On;
        if (On)
        {
            // 记下打开前的数量，然后马上补满
            _before.Clear();
            foreach (string id in MaterialIds()) _before[id] = ItemUseRules.GetCount(id, wm.world);
            _timer = 0f;
            Refill();
        }
        else
        {
            // 恢复成打开前的数量
            foreach (KeyValuePair<string, int> kv in _before)
                SetCount(wm, kv.Key, kv.Value);
            _before.Clear();
        }
    }

    // 把每种材料补到 999
    void Refill()
    {
        WorldManager wm = WorldManager.Instance;
        if (wm == null) return;
        foreach (string id in MaterialIds())
        {
            if (!_before.ContainsKey(id)) _before[id] = ItemUseRules.GetCount(id, wm.world);   // 中途新出现的材料也记一下
            SetCount(wm, id, FullAmount);
        }
    }

    // 把仓库里某材料的数量设成 n（多退少补）
    static void SetCount(WorldManager wm, string id, int n)
    {
        int have = ItemUseRules.GetCount(id, wm.world);
        if (have < n) wm.AddToStorage(id, n - have);
        else if (have > n) wm.ConsumeFromStorage(id, have - n);
    }

    // 要补的材料清单：基础材料 + 所有建造物造价里出现的材料
    static HashSet<string> MaterialIds()
    {
        HashSet<string> ids = new HashSet<string>(BaseItems);
        BuildManager bm = BuildManager.Instance;
        if (bm != null && bm.buildables != null)
            foreach (BuildableData d in bm.buildables)
            {
                if (d == null) continue;
                MaterialCost[] cost = NpcIntentBrain.CostOf(d);
                if (cost == null) continue;
                foreach (MaterialCost c in cost)
                    if (c != null && !string.IsNullOrEmpty(c.materialName)) ids.Add(c.materialName);
            }
        return ids;
    }

    // 开着的时候屏幕顶上中间显示一行小字，提醒现在是作弊状态
    void OnGUI()
    {
        if (!On) return;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold };
            _style.normal.textColor = new Color(1f, 0.85f, 0.3f);
        }
        string text = LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("debug_infinite_on") : "debug_infinite_on";
        GUI.Label(new Rect(Screen.width * 0.5f - 200f, 4f, 400f, 24f), text, _style);
    }
}
