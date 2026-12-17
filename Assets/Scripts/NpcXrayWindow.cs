using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;   // SortingGroup：找「这张图在世界里按谁的位置排前后」

// ============================================================================
// NPC 透视窗（方案卡「1212 截图问题修正」第 1 条 + 设计部提示单「NPC 透视窗」方向 A 挖洞式 + 边缘虚化）
//
// 【它做什么】自己人（幸存者 NPC）走到建筑后面、被挡住一大块时：
//   ① 挡在前面的建筑换成「挖洞」材质（Resources/Shaders/XrayCutout.shader），在人身上挖一个边缘柔和的椭圆洞；
//   ② 边框（轻轻起伏）+ 从中间往外扩的涟漪 + 很淡的底，也由这个材质画在建筑图上，用建筑自己的颜色（12-17 用户：不用淡绿）——
//      所以窗只出现在「人和建筑重合」的那一块，空地上不画（12-17 用户要求：只挡住脚时不要冒出一整个椭圆）；
//      椭圆大小按角色实际的图框算，比角色小一点（12-17 用户：要贴合角色）；
//   ③ 被挡住的 NPC 全身压暗一点（乘 #8FA399），一眼看出「他在后面」。
//   人走出来，窗 0.12 秒收掉，建筑换回原来的材质，NPC 亮度恢复。
// 【什么时候开】每 0.1 秒查一次：NPC 排在建筑后面，且建筑的图挡住 NPC 图框 ≥ 25% 开；< 15% 关（防止在边上闪）。
// 【谁不开】敌人 / 怪物（只看 NpcView 登记的幸存者）、死人、在雾里看不见的人。
// 【算哪些建筑】和人同一层、按 Y 排前后的图（建造物、营地摆设、桌子等）；贴地的东西（水管、电线、地上废纸）不在这一层，不算。
// 运行时自己生成（WorldManager 开局调 Ensure），不用改场景。
// ============================================================================
public class NpcXrayWindow : MonoBehaviour
{
    public static NpcXrayWindow Instance { get; private set; }

    // —— 提示单的数值 ——
    const float OpenCover = 0.25f;        // 挡住 ≥ 25% 开窗
    const float CloseCover = 0.15f;       // 挡住 < 15% 关窗
    const float CheckInterval = 0.1f;     // 每 0.1 秒查一次
    const float RefreshInterval = 1f;     // 每 1 秒重新收集一次「可能挡人的图」
    // 12-17 用户：窗要贴合角色、比角色小一点 → 椭圆按角色实际的图框算（不再用固定的 0.8 × 1.2）
    const float FitScale = 0.85f;         // 椭圆半径 = 角色图框一半 × 0.85（洞完全透明的部分还要再 × 0.75，所以比人小）
    const float MaxAspect = 0.6f;         // 椭圆宽最多 = 高 × 0.6（举枪时图框会变宽，不让窗跟着变胖）
    const float ShapeFollow = 12f;        // 椭圆大小 / 位置跟上角色的速度（越大越快，防止抖）
    const float OpenTime = 0.15f, CloseTime = 0.12f;   // 开 / 关动画时长
    const float DimTime = 0.15f;          // 压暗 / 恢复的渐变时长
    const int MaxHoles = 4;               // 一座建筑最多同时开 4 个窗
    static readonly Color DimTint = new Color(0x8F / 255f, 0xA3 / 255f, 0x99 / 255f); // 压暗色 #8FA399

    // 一个 NPC 的窗
    class Win
    {
        public NpcView view;
        public bool want;                                   // 现在该不该开
        public float open;                                  // 开的进度 0（关）~ 1（全开）
        public float dim;                                   // 压暗的进度 0 ~ 1
        public bool hasShape;                               // 椭圆大小算过没有
        public Vector2 targetOffset, targetRadius;          // 每 0.1 秒按角色图框算出的：椭圆中心离脚底多远、半宽半高
        public Vector2 offset, radius;                      // 现在实际用的（慢慢跟上 target，防止抖）
        public readonly List<SpriteRenderer> occluders = new List<SpriteRenderer>();   // 挡住他的建筑图（要挖洞的）
        public readonly Dictionary<SpriteRenderer, Color> baseColors = new Dictionary<SpriteRenderer, Color>();  // NPC 每个部件压暗前的颜色
        public readonly Dictionary<SpriteRenderer, Color> applied = new Dictionary<SpriteRenderer, Color>();     // 我上次给它设的颜色
    }

    // 一个窗交给着色器的数据
    struct Hole
    {
        public Vector4 shape;   // 中心 x、y，半宽，半高
        public float alpha;     // 开 / 关动画的透明度
    }

    // 一张被换成挖洞材质的建筑图
    class Swap
    {
        public Material original;   // 原来的材质（关窗时换回去）
        public Material xray;       // 挖洞材质（这张图专用）
    }

    readonly Dictionary<NpcView, Win> _wins = new Dictionary<NpcView, Win>();
    readonly Dictionary<SpriteRenderer, Swap> _swaps = new Dictionary<SpriteRenderer, Swap>();
    readonly List<SpriteRenderer> _candidates = new List<SpriteRenderer>();     // 可能挡人的图
    readonly Dictionary<SpriteRenderer, List<Hole>> _holeMap = new Dictionary<SpriteRenderer, List<Hole>>();  // 每帧：哪张图要开哪几个窗
    float _checkTimer, _refreshTimer;
    Shader _xrayShader;

    // WorldManager 开局调一次：没有就建一个
    public static void Ensure()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("NpcXrayWindow");
        go.AddComponent<NpcXrayWindow>();
    }

    void Awake()
    {
        Instance = this;
        _xrayShader = Shader.Find("SLG/XrayCutout");
        if (_xrayShader == null) Debug.LogWarning("[NpcXrayWindow] 找不到 SLG/XrayCutout 着色器：透视窗不挖洞，只压暗 NPC。");
    }

    void OnDestroy()
    {
        // 关掉时把所有建筑换回原材质
        foreach (KeyValuePair<SpriteRenderer, Swap> kv in _swaps) Restore(kv.Key, kv.Value);
        _swaps.Clear();
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------ 每帧
    void Update()
    {
        // 1) 每 1 秒重新收集「可能挡人的图」（新建的建筑、拆掉的建筑都会更新）
        _refreshTimer -= Time.unscaledDeltaTime;
        if (_refreshTimer <= 0f) { _refreshTimer = RefreshInterval; RefreshCandidates(); }

        // 2) 每 0.1 秒判断一次每个 NPC 该不该开窗
        _checkTimer -= Time.unscaledDeltaTime;
        if (_checkTimer <= 0f) { _checkTimer = CheckInterval; CheckAll(); }
    }

    // 动画放在 LateUpdate：NPC 这一帧已经走完、部件颜色已经设完，再来改
    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        _holeMap.Clear();
        List<NpcView> gone = null;

        foreach (KeyValuePair<NpcView, Win> kv in _wins)
        {
            Win w = kv.Value;
            if (w.view == null) { (gone ??= new List<NpcView>()).Add(kv.Key); continue; }   // NPC 没了

            // 开 / 关进度、压暗进度往目标走
            w.open = Mathf.MoveTowards(w.open, w.want ? 1f : 0f, dt / (w.want ? OpenTime : CloseTime));
            w.dim = Mathf.MoveTowards(w.dim, w.want ? 1f : 0f, dt / DimTime);

            ApplyDim(w);

            // 窗还开着（或正在收）：登记要开的窗
            if (w.open > 0f && _xrayShader != null)
            {
                float k = 1f - (1f - w.open) * (1f - w.open);          // 先快后慢
                float s = Mathf.Lerp(0.6f, 1f, k);                      // 0.6 倍 → 1 倍
                // 椭圆慢慢跟上角色图框的大小和位置
                float follow = 1f - Mathf.Exp(-ShapeFollow * dt);
                w.offset = Vector2.Lerp(w.offset, w.targetOffset, follow);
                w.radius = Vector2.Lerp(w.radius, w.targetRadius, follow);
                Vector2 c = (Vector2)w.view.transform.position + w.offset;
                Hole hole = new Hole { shape = new Vector4(c.x, c.y, w.radius.x * s, w.radius.y * s), alpha = k };
                foreach (SpriteRenderer sr in w.occluders)
                {
                    if (sr == null) continue;
                    if (!_holeMap.TryGetValue(sr, out List<Hole> list)) { list = new List<Hole>(); _holeMap[sr] = list; }
                    if (list.Count < MaxHoles) list.Add(hole);         // 超过 4 个的不开
                }
            }
        }

        if (gone != null) foreach (NpcView v in gone) _wins.Remove(v);

        ApplyHoles();
    }

    // ------------------------------------------------------------------ 判断谁被挡住
    void CheckAll()
    {
        WorldManager wm = WorldManager.Instance;
        foreach (NpcView view in NpcView.GetAllViews())
        {
            if (view == null || !view.isActiveAndEnabled) continue;
            if (!_wins.TryGetValue(view, out Win w)) { w = new Win { view = view }; _wins[view] = w; }

            // 不开窗的情况：死了、在雾里
            NpcData data = wm != null ? wm.GetNpcById(view.npcId) : null;
            bool allowed = (data == null || !data.IsDead) && !FogManager.InFog(view.transform.position);
            if (!allowed) { w.want = false; continue; }

            float cover = Coverage(view, w);
            if (!w.want && cover >= OpenCover) w.want = true;           // 挡住 ≥ 25%：开
            else if (w.want && cover < CloseCover) w.want = false;      // 挡住 < 15%：关
        }
    }

    // 算 NPC 被挡住了多少（0~1），顺便记下要挖洞的建筑图
    float Coverage(NpcView view, Win w)
    {
        w.occluders.Clear();
        if (!NpcBounds(view, out Bounds nb)) return 0f;
        float area = nb.size.x * nb.size.y;
        if (area < 0.0001f) return 0f;

        // NPC 排序看的是自己的 SortingGroup（脚底）
        SortingGroup npcGroup = view.GetComponent<SortingGroup>();
        int npcLayer = npcGroup != null ? npcGroup.sortingLayerID : 0;
        float npcY = view.transform.position.y;

        // 按角色图框算椭圆：中心 = 图框中心，半高 = 图框半高 × 0.85，半宽不超过半高 × 0.6
        float rh = nb.extents.y * FitScale;
        float rw = Mathf.Min(nb.extents.x * FitScale, rh * MaxAspect);
        w.targetOffset = (Vector2)nb.center - (Vector2)view.transform.position;
        w.targetRadius = new Vector2(rw, rh);
        if (!w.hasShape) { w.offset = w.targetOffset; w.radius = w.targetRadius; w.hasShape = true; }   // 第一次直接用

        // 窗的范围：碰到它的建筑图都要换材质，这样洞边完整
        Vector2 c = nb.center;
        Bounds winBox = new Bounds(new Vector3(c.x, c.y, 0f), new Vector3(rw * 2f, rh * 2f, 10f));

        float best = 0f;
        foreach (SpriteRenderer sr in _candidates)
        {
            if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
            SortKey(sr, out Transform sortT, out int layer, out _);
            if (layer != npcLayer) continue;
            if (sortT.position.y >= npcY) continue;                    // 它在人后面（Y 更大）：挡不住人
            Bounds b = sr.bounds;
            b.extents = new Vector3(b.extents.x, b.extents.y, 10f);    // 只比 XY

            // 挡住 NPC 图框的比例（取挡得最多的那张图）
            float ox = Mathf.Min(b.max.x, nb.max.x) - Mathf.Max(b.min.x, nb.min.x);
            float oy = Mathf.Min(b.max.y, nb.max.y) - Mathf.Max(b.min.y, nb.min.y);
            if (ox > 0f && oy > 0f) best = Mathf.Max(best, ox * oy / area);

            if (b.Intersects(winBox)) w.occluders.Add(sr);
        }
        return Mathf.Clamp01(best);
    }

    // NPC 所有看得见的图合起来的框
    static bool NpcBounds(NpcView view, out Bounds result)
    {
        result = default;
        bool any = false;
        foreach (SpriteRenderer sr in view.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sr.enabled || sr.sprite == null || sr.color.a < 0.05f) continue;
            if (IsUnlit(sr.sharedMaterial)) continue;                  // 发光点、枪火这些不算人身体
            if (!any) { result = sr.bounds; any = true; } else result.Encapsulate(sr.bounds);
        }
        return any;
    }

    // 每 1 秒：收集所有「和人同一层、按 Y 排前后」的图
    void RefreshCandidates()
    {
        _candidates.Clear();
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>())
        {
            if (sr.sprite == null) continue;
            SortKey(sr, out _, out _, out int order);
            if (order != BuildManager.YSortOrder) continue;            // 不是人 / 建筑那一层（地面、子弹、UI……）
            if (sr.GetComponentInParent<NpcView>() != null) continue;  // 人自己
            if (sr.GetComponentInParent<CharacterRigBase>() != null) continue;   // 敌人 / 别的角色
            if (sr.GetComponentInParent<Enemy>() != null) continue;
            Vector3 size = sr.bounds.size;
            if (size.x * size.y < 0.05f) continue;                     // 太小的碎片（掉在地上的东西）挡不住人
            _candidates.Add(sr);
        }
    }

    // 这张图在世界里按谁排前后：最外层的 SortingGroup（没有就是它自己）
    static void SortKey(SpriteRenderer sr, out Transform sortT, out int layer, out int order)
    {
        sortT = sr.transform; layer = sr.sortingLayerID; order = sr.sortingOrder;
        Transform t = sr.transform;
        while (t != null)
        {
            SortingGroup g = t.GetComponent<SortingGroup>();
            if (g != null && g.enabled) { sortT = t; layer = g.sortingLayerID; order = g.sortingOrder; }   // 一直往上，留下最外层的
            t = t.parent;
        }
    }

    static bool IsUnlit(Material m) => m != null && m.shader != null && m.shader.name.Contains("Unlit");

    // ------------------------------------------------------------------ 挖洞 + 画窗（换材质）
    void ApplyHoles()
    {
        // 要开窗的：换成挖洞材质并写入每个窗的位置和透明度
        foreach (KeyValuePair<SpriteRenderer, List<Hole>> kv in _holeMap)
        {
            SpriteRenderer sr = kv.Key;
            if (!_swaps.TryGetValue(sr, out Swap sw))
            {
                if (!CanSwap(sr.sharedMaterial)) continue;              // 特殊材质的图不动
                sw = new Swap { original = sr.sharedMaterial, xray = new Material(_xrayShader) { name = "XrayCutout (NpcXrayWindow)" } };
                sw.xray.SetFloat("_Unlit", IsUnlit(sw.original) || sw.original.shader.name == "Sprites/Default" ? 1f : 0f);
                _swaps[sr] = sw;
                sr.sharedMaterial = sw.xray;
            }
            List<Hole> holes = kv.Value;
            Vector4 alphas = Vector4.zero;
            for (int i = 0; i < MaxHoles; i++)
            {
                bool has = i < holes.Count;
                sw.xray.SetVector("_Hole" + i, has ? holes[i].shape : Vector4.zero);
                alphas[i] = has ? holes[i].alpha : 0f;
            }
            sw.xray.SetVector("_HoleAlpha", alphas);
            sw.xray.SetFloat("_HoleCount", holes.Count);
        }

        // 不用再开窗的：换回原来的材质
        List<SpriteRenderer> done = null;
        foreach (KeyValuePair<SpriteRenderer, Swap> kv in _swaps)
            if (kv.Key == null || !_holeMap.ContainsKey(kv.Key)) (done ??= new List<SpriteRenderer>()).Add(kv.Key);
        if (done != null)
            foreach (SpriteRenderer sr in done) { Restore(sr, _swaps[sr]); _swaps.Remove(sr); }
    }

    // 只换 URP 自带的普通精灵材质（受光 / 不受光 / 旧版默认）
    static bool CanSwap(Material m)
    {
        if (m == null || m.shader == null) return false;
        string n = m.shader.name;
        return n.Contains("Sprite-Lit-Default") || n.Contains("Sprite-Unlit-Default") || n == "Sprites/Default";
    }

    static void Restore(SpriteRenderer sr, Swap sw)
    {
        if (sr != null && sr.sharedMaterial == sw.xray) sr.sharedMaterial = sw.original;   // 期间被别的代码换过材质就不管
        if (sw.xray != null) Destroy(sw.xray);
    }

    // ------------------------------------------------------------------ NPC 压暗
    void ApplyDim(Win w)
    {
        if (w.dim <= 0f && w.baseColors.Count == 0) return;            // 没压暗过，不用管
        Color tint = Color.Lerp(Color.white, DimTint, w.dim);
        foreach (SpriteRenderer sr in w.view.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (IsUnlit(sr.sharedMaterial)) continue;                  // 发光的部件（灯、枪火）不压暗
            Color now = sr.color;
            // 第一次碰到，或者别的代码改过它的颜色：以现在的颜色为准
            if (!w.baseColors.TryGetValue(sr, out Color baseC) || !w.applied.TryGetValue(sr, out Color last) || !SameRgb(now, last))
            { baseC = now; w.baseColors[sr] = now; }
            Color c = new Color(baseC.r * tint.r, baseC.g * tint.g, baseC.b * tint.b, now.a);   // 透明度保持别人设的
            sr.color = c;
            w.applied[sr] = c;
        }
        if (w.dim <= 0f) { w.baseColors.Clear(); w.applied.Clear(); }  // 完全恢复了：不再接管颜色
    }

    static bool SameRgb(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f;
}
