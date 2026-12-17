using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;   // SortingGroup：框和标签各自当成一个整体排序

// ============================================================================
// 电线杆供电范围的显示（12-16 供电规则 + 设计部提示单「电线连接点与电线杆」·范围怎么显示）
//   · 什么时候显示：
//       ① 建造模式里放电线杆：框跟着预览走；
//       ② 选中一根电线杆（点它弹出信息浮窗，或电线模式里点了它）：显示它的框；
//       ③ 放用电设备（机炮、加温器……）：所有电线杆的框都淡淡显示，预览落进哪根杆（离得最近、通着电的那根），那根的框亮回来；
//          预览图上方 0.3 单位标「有电 / 没电」。
//   · 样子：淡绿 #9FE8C0 四角框（角长 0.35、线宽 0.04、85%）+ 同色填充 8%；③ 里没被选中的框 45% / 5%；
//          没电的杆框变灰 #707070；淡入 0.15 秒、淡出 0.1 秒；画在地面上（地砖之上、建筑和人之下），不受光照影响。
//   · 运行时自己生成，不用改场景。只负责显示，有没有电全部由 PowerGrid 判断。
// ============================================================================
public class PowerRangeView : MonoBehaviour
{
    static PowerRangeView _inst;

    // —— 样子（提示单的值）——
    const float CornerLen = 0.35f;        // 每个角两条边各长多少（单位）
    const float LineWidth = 0.04f;        // 线宽（单位）
    const float BrightCorner = 0.85f, BrightFill = 0.08f;   // 正常 / 被选中：四角 85%、填充 8%
    const float DimCorner = 0.45f, DimFill = 0.05f;         // 放设备时其他杆：四角 45%、填充 5%
    const float FadeIn = 0.15f, FadeOut = 0.1f;             // 淡入 / 淡出秒数
    const float LabelGap = 0.3f;                            // 「有电 / 没电」标签离预览图顶边多远
    static readonly Color Green = new Color(0x9F / 255f, 0xE8 / 255f, 0xC0 / 255f);   // #9FE8C0 有电
    static readonly Color Gray = new Color(0x70 / 255f, 0x70 / 255f, 0x70 / 255f);    // #707070 没电的杆
    static readonly Color Warn = new Color(0xE8 / 255f, 0xD2 / 255f, 0x7A / 255f);    // 缺电黄（和机炮缺电图标同色）

    // 一个范围框：一块填充 + 8 根短线（4 个角 × 2 条边）
    class Frame
    {
        public GameObject go;
        public SpriteRenderer fill;
        public readonly SpriteRenderer[] bars = new SpriteRenderer[8];
        public float fade;                 // 0 = 完全看不见，1 = 完全显示（淡入淡出用）
        public bool want;                  // 这一帧要不要显示
        public bool bright;                // 亮（85%）还是淡（45%）
        public Color color;                // 绿（有电）还是灰（没电）
        public float side = -1f;           // 当前画的边长（范围参数改了就重新摆）
    }

    readonly Dictionary<Object, Frame> _frames = new Dictionary<Object, Frame>();   // 一根杆一个框（放杆时的预览也算一个）
    readonly List<Object> _drop = new List<Object>();
    Sprite _white, _bolt;

    // 「有电 / 没电」标签
    GameObject _label;
    TextMeshPro _labelText;
    SpriteRenderer _labelBolt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (_inst == null) new GameObject("PowerRangeView").AddComponent<PowerRangeView>();
    }

    void Awake()
    {
        if (_inst != null && _inst != this) { Destroy(gameObject); return; }
        _inst = this;
    }

    void OnDestroy() { if (_inst == this) _inst = null; }

    void Update()
    {
        foreach (Frame f in _frames.Values) f.want = false;   // 先当作都不显示，下面按情况打开
        bool showLabel = false, labelLive = false;
        Vector3 labelPos = Vector3.zero;

        // ①③ 建造模式里放东西
        BuildManager bm = BuildManager.Instance;
        BuildableData data = bm != null ? bm.SelectedData : null;
        GameObject ghost = bm != null ? bm.GhostObject : null;
        PowerNode tpl = data != null && data.prefab != null ? data.prefab.GetComponent<PowerNode>() : null;   // 模板上的电力节点（看它是哪一种）
        if (ghost != null && tpl != null)
        {
            if (tpl.kind == PowerNodeKind.Pole)
            {
                Want(ghost, ghost.transform.position, true, Green);       // ① 放电线杆：框跟着预览走
            }
            else if (tpl.IsConsumer)
            {
                // ③ 放用电设备：预览中心从哪根杆取电（和建好以后的判断完全一样）
                Vector3 c = ghost.transform.position;
                PowerNode feeder = PowerGrid.FeederAt(c, out labelLive);
                foreach (PowerNode p in PowerNode.All)
                {
                    if (p == null || p.kind != PowerNodeKind.Pole) continue;
                    bool lit = p == feeder;                                // 落进的那根亮回来，其他淡淡的
                    Want(p, p.transform.position, lit, p.powered ? Green : Gray);
                }
                showLabel = true;
                SpriteRenderer gsr = ghost.GetComponent<SpriteRenderer>();
                float top = gsr != null && gsr.sprite != null ? gsr.bounds.max.y : c.y;
                labelPos = new Vector3(c.x, top + LabelGap, 0f);
            }
        }

        // ② 选中的电线杆（电线模式里点中的 / 点开信息浮窗的）
        ShowSelected(WireTool.Selected);
        GameObject shown = WorldClickRouter.Instance != null ? WorldClickRouter.Instance.ShownObject : null;
        if (shown != null) ShowSelected(shown.GetComponentInChildren<PowerNode>());

        // 每个框淡入淡出、按现在的范围参数摆好
        float dt = Time.unscaledDeltaTime;
        _drop.Clear();
        foreach (KeyValuePair<Object, Frame> kv in _frames)
        {
            Frame f = kv.Value;
            if (kv.Key == null) { if (f.go != null) Destroy(f.go); _drop.Add(kv.Key); continue; }   // 杆拆掉了：框也删掉
            f.fade = f.want ? Mathf.Min(1f, f.fade + dt / FadeIn) : Mathf.Max(0f, f.fade - dt / FadeOut);
            bool visible = f.fade > 0f;
            if (f.go.activeSelf != visible) f.go.SetActive(visible);
            if (!visible) continue;
            Layout(f);
            float ca = (f.bright ? BrightCorner : DimCorner) * f.fade;
            float fa = (f.bright ? BrightFill : DimFill) * f.fade;
            f.fill.color = new Color(f.color.r, f.color.g, f.color.b, fa);
            foreach (SpriteRenderer b in f.bars) b.color = new Color(f.color.r, f.color.g, f.color.b, ca);
        }
        foreach (Object k in _drop) _frames.Remove(k);

        UpdateLabel(showLabel, labelLive, labelPos);
    }

    // 选中的是电线杆就显示它的框（亮）
    void ShowSelected(PowerNode n)
    {
        if (n == null || n.kind != PowerNodeKind.Pole) return;
        Want(n, n.transform.position, true, n.powered ? Green : Gray);
    }

    // 这一帧要显示某个框
    void Want(Object key, Vector3 pos, bool bright, Color color)
    {
        if (!_frames.TryGetValue(key, out Frame f)) { f = NewFrame(); _frames[key] = f; }
        if (f.want && f.bright) return;           // 同一根杆被两种情况同时要求：亮的优先
        f.want = true;
        f.bright = bright;
        f.color = color;
        f.go.transform.position = new Vector3(pos.x, pos.y, 0f);
    }

    // ============ 画框 ============

    Frame NewFrame()
    {
        Frame f = new Frame();
        f.go = new GameObject("PowerRange");
        f.go.transform.SetParent(transform, false);
        SortingGroup sg = f.go.AddComponent<SortingGroup>();
        sg.sortingOrder = 0;                      // 地面上：地砖 / 草（-1）之上，建筑和人（1）之下，雾（100）之下
        f.fill = NewPart(f.go.transform, "Fill", 0);
        for (int i = 0; i < 8; i++) f.bars[i] = NewPart(f.go.transform, "Corner" + i, 1);   // 四角线压在填充上面
        f.go.SetActive(false);
        return f;
    }

    SpriteRenderer NewPart(Transform parent, string name, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = WhiteSprite();
        sr.sortingOrder = order;
        RenderMats.MakeUnlit(sr);                 // 不受光照影响：世界再暗也看得见
        return sr;
    }

    // 按现在的范围参数（PowerGrid.PoleRangeCells）摆填充和四个角
    void Layout(Frame f)
    {
        float cell = GridManager.Instance != null && GridManager.Instance.cellSize > 0f ? GridManager.Instance.cellSize : 1f / 3f;
        float side = PowerGrid.PoleRangeCells * cell;           // 正方形边长（7 小格 ≈ 2.33 单位）
        if (Mathf.Approximately(side, f.side)) return;          // 没变就不用重摆
        f.side = side;
        float h = side * 0.5f;
        f.fill.transform.localScale = new Vector3(side, side, 1f);
        int i = 0;
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                // 横的一条：贴着上 / 下边，从角往里伸 CornerLen
                Place(f.bars[i++], new Vector3(sx * (h - CornerLen * 0.5f), sy * (h - LineWidth * 0.5f), 0f), CornerLen, LineWidth);
                // 竖的一条：贴着左 / 右边
                Place(f.bars[i++], new Vector3(sx * (h - LineWidth * 0.5f), sy * (h - CornerLen * 0.5f), 0f), LineWidth, CornerLen);
            }
    }

    static void Place(SpriteRenderer sr, Vector3 pos, float w, float h)
    {
        sr.transform.localPosition = pos;
        sr.transform.localScale = new Vector3(w, h, 1f);
    }

    // ============ 「有电 / 没电」标签 ============

    void UpdateLabel(bool show, bool live, Vector3 pos)
    {
        if (!show) { if (_label != null && _label.activeSelf) _label.SetActive(false); return; }
        if (_label == null) BuildLabel();
        if (!_label.activeSelf) _label.SetActive(true);
        _label.transform.position = pos;
        LocalizationManager loc = LocalizationManager.Instance;
        _labelText.text = loc != null ? loc.Get(live ? "power_preview_on" : "power_preview_off") : (live ? "有电" : "没电");
        _labelText.color = live ? Green : Warn;
        _labelBolt.enabled = !live;               // 没电：前面加一个黄色闪电（和建好后的缺电图标同一个符号）
        _labelBolt.color = Warn;
        // 闪电放在文字左边
        float w = _labelText.preferredWidth;
        _labelBolt.transform.localPosition = new Vector3(-w * 0.5f - 0.1f, 0f, 0f);
    }

    void BuildLabel()
    {
        _label = new GameObject("PowerPreviewLabel");
        _label.transform.SetParent(transform, false);
        SortingGroup sg = _label.AddComponent<SortingGroup>();
        sg.sortingOrder = 56;                     // 和机炮缺电图标一样：盖在人和建筑上面

        GameObject t = new GameObject("Text");
        t.transform.SetParent(_label.transform, false);
        _labelText = t.AddComponent<TextMeshPro>();
        TMP_FontAsset font = GameFonts.Find();    // 能显示中日文的字体
        if (font != null) _labelText.font = font;
        _labelText.fontSize = 1.6f;
        _labelText.alignment = TextAlignmentOptions.Center;
        _labelText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelText.richText = false;
        MeshRenderer mr = t.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 1;

        GameObject b = new GameObject("Bolt");
        b.transform.SetParent(_label.transform, false);
        _labelBolt = b.AddComponent<SpriteRenderer>();
        _labelBolt.sprite = BoltSprite();
        _labelBolt.sortingOrder = 1;
        RenderMats.MakeUnlit(_labelBolt);
    }

    // ============ 代码画的小图 ============

    // 白色方块（4 像素 = 1 单位），缩放 + 染色后当填充 / 线条
    Sprite WhiteSprite()
    {
        if (_white != null) return _white;
        Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        t.SetPixels(px);
        t.Apply();
        _white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return _white;
    }

    // 闪电（和机炮缺电图标同一个形状），白色，用颜色染黄；边长 0.22 单位
    Sprite BoltSprite()
    {
        if (_bolt != null) return _bolt;
        const int N = 64;
        Vector2[] poly = { new Vector2(38, 60), new Vector2(16, 30), new Vector2(30, 30), new Vector2(24, 4), new Vector2(48, 36), new Vector2(34, 36), new Vector2(44, 60) };
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Color clear = new Color(1f, 1f, 1f, 0f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                t.SetPixel(x, y, InPoly(poly, x + 0.5f, y + 0.5f) ? Color.white : clear);
        t.Apply();
        _bolt = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N / 0.22f);
        return _bolt;
    }

    // 点在不在多边形里（射线法）
    static bool InPoly(Vector2[] p, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
        return inside;
    }
}
