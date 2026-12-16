using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem; // 项目用新输入系统（和 BuildModeToggle 一样）
using TMPro;

// 营地仓库面板：显示公共仓库里的物品，选中后可以"使用"在当前对话的 NPC 身上。
// 设定上：仓库由 AI 终端机管理，玩家（AI）决定稀缺物资给谁用——这是资源取舍的核心体验。
// UI 全部运行时自动生成；按 I 键、点营地集装箱（CampContainer）或调用 Toggle() 开关。
//
// 12-16（派单 D30 第 1 步，设计部「提示单_物品系统可视化」一、仓库界面 A 终端列表式）：
//   · 外观换成「ABA 监控终端」风：深色底 + 淡绿细框 + 四角框 + 左上角英文标签，旧的蓝色全部去掉。
//   · 打开动画走 UiPopup：细线从集装箱（按 I 打开时没有起点）伸到面板左上角 → 拐成上沿 → 向下展开；
//     展开完四角框 0.1 秒从中心展开。关闭：四角框收回 + 底板往上收，0.1 秒。
//   · 物品行：名字 ……… ×数量；悬停 = 淡绿框呼吸，选中 = 反色（淡绿底、深色字、名字前加「> 」）。
//   · 数量：充足 = 淡蓝；低于「不足线」（ItemData.lowThreshold，0 = 不判断）= 黄色不规则闪烁 + 行尾「!」。
//   · 物品多了列表可以用鼠标滚轮滚动。
public class StoragePanelUI : MonoBehaviour
{
    public static StoragePanelUI Instance { get; private set; }

    [Header("字体（拖入和 NpcCard 相同的中日文 TMP 字体，否则中文会变方块）")]
    public TMP_FontAsset font;

    [Header("设置")]
    public float refreshInterval = 0.3f;  // 打开时每隔多少秒刷新一次数量
    public bool startOpen = false;        // 开局是否打开

    [Header("动画（秒）")]
    public float cornerTime = 0.1f;       // 四角框展开 / 收回、关闭时底板收起

    // —— 尺寸（参考分辨率 1920×1080 下的界面单位）——
    const float W = 760f, H = 480f;       // 面板大小
    const float RowW = 330f, RowH = 36f, RowGap = 8f;   // 物品行
    const float DX = 380f, DW = 356f;     // 右侧详情区的左边位置、宽度

    // —— 运行时生成的 UI 引用 ——
    private UiPopup _popup;               // 面板本体（带打开动画的浮窗）
    private RectTransform _body;          // 面板里放内容的地方（左上角为原点）
    private RectTransform _listRoot;      // 左侧物品列表的父物体（滚动内容）
    private TMP_Text _title, _openHint, _targetText; // 标题、标题右边小字、副标题「>> 使用对象：X · N 种物品」
    private TMP_Text _detailTag;          // 右侧详情左上的英文小标签 item : xxx
    private RectTransform _detailTagBox;  // 小标签挂在它上面（没选中物品时隐藏）
    private TMP_Text _detailName, _detailDesc, _detailEffect, _feedback; // 右侧详情
    private Button _useButton;            // "使用"按钮
    private TMP_Text _useButtonText;
    private Image _useFill;               // 使用按钮的底（悬停时淡淡填一层绿）
    private readonly List<Graphic> _useLines = new List<Graphic>(); // 使用按钮的框和四个小角（不可用时变灰）
    private UiHoverZone _useHover;
    private readonly RectTransform[] _corners = new RectTransform[4]; // 面板四角框
    private readonly Vector2[] _cornerCenter = new Vector2[4];         // 四个角在"面板中心"时的位置（展开动画的起点）

    // 每一行物品：按钮 + 名字 + 点线 + 数量 + 边框 + 不足的「!」。
    private class Row
    {
        public string id;
        public Image bg;                  // 行底（选中时填满淡绿）
        public Image frame;               // 行的细边框
        public TMP_Text name, dots, count, warn;
        public UiHoverZone hover;
        public bool low;                  // 现在是不是"不足"
        public float flickerTimer;        // 不足闪烁：离下一次切换还有多久
        public bool flickerDim;           // 不足闪烁：现在是不是暗的那一下
    }
    private readonly List<Row> _rows = new List<Row>();
    private string _selectedId;           // 当前选中的物品 id
    private float _timer;
    private NpcAgent _agent;              // 用来知道"当前对话目标"是谁

    // —— 开关状态 ——
    private bool _open;                   // 现在算不算开着（关闭动画播放时算关）
    private bool _closing;                // 正在播关闭动画
    private float _closeT;                // 关闭动画进行了多久
    private float _cornerT;               // 四角框展开进行了多久（打开动画播完才开始算）

    // 颜色（全部来自 UiStyle，ABA 终端风）
    static readonly Color RowLine = new Color(0.235f, 0.282f, 0.251f, 1f);   // #3C4840 行的暗框

    void Awake()
    {
        if (Instance == null) Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        BuildUI();
        if (startOpen) OpenFrom(null);
    }

    void Update()
    {
        // 输入栏聚焦时不响应快捷键（和建造模式 B 键同样的处理）
        Keyboard kb = Keyboard.current;
        if (!ChatManager.InputFocused && kb != null)
        {
            if (kb.iKey.wasPressedThisFrame) Toggle();
            else if (_open && kb.escapeKey.wasPressedThisFrame) Close();   // Esc 也能关
        }

        if (_popup == null) return;
        float dt = Time.unscaledDeltaTime;   // 用不受暂停影响的时间（建造模式会暂停游戏）
        if (_closing) { AnimateClose(dt); return; }
        if (!_open) return;

        // 打开动画（UiPopup 那三段）播完之后，四角框从中心展开
        if (_popup.Animating) SetCorners(-1f);
        else { _cornerT += dt; SetCorners(EaseOut(_cornerT / Mathf.Max(0.0001f, cornerTime))); }

        _timer += dt;
        if (_timer >= refreshInterval) { _timer = 0f; Refresh(); }
        AnimateRows(dt);
        AnimateUseButton();
    }

    // ================= 开 / 关 =================

    // 开/关面板（I 键、也可以绑到 UI 按钮的 OnClick 上）。
    public void Toggle()
    {
        if (_open) Close();
        else OpenFrom(null);
    }

    // 点集装箱用：开着就关，关着就从集装箱的屏幕位置打开（细线从那里伸出来）。
    public void ToggleFrom(Vector2? originScreen)
    {
        if (_open) Close();
        else OpenFrom(originScreen);
    }

    public bool IsOpen => _open;

    // 打开。originScreen = 细线的起点（屏幕坐标）；null = 没有起点（按 I 打开），直接从上沿开始。
    public void OpenFrom(Vector2? originScreen)
    {
        if (_popup == null) return;
        _open = true;
        _closing = false;
        _cornerT = 0f;
        _feedback.text = "";
        Refresh();

        // 面板放在屏幕正中：算出它左上角在画布上的位置（画布左下角为原点）
        Vector2 cs = _popup.CanvasSize;
        Vector2 topLeft = new Vector2((cs.x - W) * 0.5f, (cs.y + H) * 0.5f);
        if (originScreen.HasValue) _popup.OpenCanvas(_popup.ToCanvas(originScreen.Value), topLeft, new Vector2(W, H), true);
        else _popup.OpenCanvas(topLeft, topLeft, new Vector2(W, H), false);
        SetCorners(-1f);
    }

    // 关闭：四个角收回中心、底板往上收（cornerTime 秒），然后真正关掉。
    public void Close()
    {
        if (!_open) return;
        _open = false;
        if (_popup.Animating) { _popup.Close(); return; }   // 打开动画还没播完：直接关
        _closing = true;
        _closeT = 0f;
    }

    void AnimateClose(float dt)
    {
        _closeT += dt;
        float k = 1f - Mathf.Clamp01(_closeT / Mathf.Max(0.0001f, cornerTime)); // 1 → 0
        SetCorners(k);
        _popup.Window.sizeDelta = new Vector2(W, H * k);    // 底板从下往上收
        if (_closeT >= cornerTime)
        {
            _closing = false;
            _popup.Close();
        }
    }

    // 四角框的位置：k = 0 在面板中心，1 在四个角；k < 0 = 隐藏。
    void SetCorners(float k)
    {
        for (int i = 0; i < 4; i++)
        {
            RectTransform c = _corners[i];
            if (c == null) continue;
            bool on = k >= 0f;
            if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
            if (on) c.anchoredPosition = Vector2.Lerp(_cornerCenter[i], Vector2.zero, Mathf.Clamp01(k));
        }
    }

    // ================= 刷新显示 =================
    void Refresh()
    {
        if (WorldManager.Instance == null || ItemDatabase.Instance == null) return;
        WorldState world = WorldManager.Instance.world;

        _title.text = L("storage_title");
        _openHint.text = L("storage_open_hint");

        // 收集"数量>0"的物品 id（顺序跟仓库一致）。
        List<string> ids = new List<string>();
        foreach (ItemStack s in world.sharedStorage)
            if (s.count > 0) ids.Add(s.itemName);

        // 当前使用对象 = 当前对话目标 NPC。副标题：>> 使用对象：林 · 6 种物品
        NpcData target = GetTarget();
        string targetName = target != null ? target.npcName : L("storage_no_target");
        _targetText.text = ">> " + L("storage_target") + targetName + " · " + LF("storage_kinds", ids.Count);

        // 物品种类变了才重建列表，否则只改数字（避免按钮一直被销毁重建）。
        if (!SameIds(ids)) RebuildRows(ids);
        foreach (Row r in _rows)
        {
            int count = ItemUseRules.GetCount(r.id, world);
            ItemData item = ItemDatabase.Instance.Get(r.id);
            r.low = item != null && item.lowThreshold > 0 && count < item.lowThreshold; // 低于不足线 = 不足
            bool sel = r.id == _selectedId;
            r.name.text = (sel ? "> " : "") + ItemDatabase.Instance.GetName(r.id);
            r.count.text = "×" + count;
            r.warn.gameObject.SetActive(r.low);
            FitRowText(r);
        }

        // 选中的物品没了 → 取消选中。
        if (_selectedId != null && !ids.Contains(_selectedId)) _selectedId = null;
        RefreshDetail(target, world);
    }

    // 右侧详情区：名字、说明、效果、使用按钮是否可点。
    void RefreshDetail(NpcData target, WorldState world)
    {
        if (_selectedId == null)
        {
            _detailTagBox.gameObject.SetActive(false);
            _detailName.text = "";
            _detailDesc.text = L(_rows.Count == 0 ? "storage_empty" : "storage_pick_hint");
            _detailEffect.text = "";
            _useButton.gameObject.SetActive(false);
            return;
        }

        ItemData item = ItemDatabase.Instance.Get(_selectedId);
        _detailTagBox.gameObject.SetActive(true);
        UiStyle.SetTag(_detailTag, "item : " + _selectedId, UiStyle.Green);   // 英文小标签不翻译
        UiStyle.FitTag(_detailTag);
        _detailName.text = ItemDatabase.Instance.GetName(_selectedId);
        _detailDesc.text = ItemDatabase.Instance.GetDesc(_selectedId);
        _detailEffect.text = item != null ? DescribeEffect(item) : "";

        // 只有"可使用"的物品才显示使用按钮；不满足条件时按钮变灰。
        bool usable = item != null && item.IsUsable;
        _useButton.gameObject.SetActive(usable);
        if (usable)
        {
            _useButton.interactable = ItemUseRules.CanUse(target, _selectedId, world, out _);
            _useButtonText.text = target != null
                ? LF("storage_give_btn", target.npcName)
                : L("storage_use_btn");
        }
    }

    // 把效果数值写成一行文字，如"饥饿 -30　体力 +10"。
    string DescribeEffect(ItemData item)
    {
        if (!item.IsUsable) return "<color=#8E9490>" + L("item_cat_" + item.category.ToString().ToLower()) + "</color>";
        string s = "";
        s += Part("stat_hunger", -item.hungerDelta, false); // 饥饿值（100 = 不饿）：增加是好事
        if (item.id == WaterWorks.WaterItem && NpcHealth.Instance != null) s += Part("stat_water", NpcHealth.Instance.waterPerDrink, false); // 净化水补水分
        s += Part("stat_energy", item.energyDelta, false);
        s += Part("stat_sanity", item.sanityDelta, false);
        s += Part("stat_health", item.healthDelta, false);
        return s;
    }

    // 一个数值的显示片段：好的变化绿色，坏的变化红色。
    string Part(string statKey, float delta, bool lowerIsBetter)
    {
        if (Mathf.Approximately(delta, 0f)) return "";
        bool good = lowerIsBetter ? delta < 0 : delta > 0;
        string color = good ? "#5FD69A" : "#FF6B6B";
        string sign = delta > 0 ? "+" : "";
        return $"{L(statKey)} <color={color}>{sign}{delta:0}</color>　";
    }

    // ================= 每帧的小动画 =================

    // 物品行：普通 / 悬停（淡绿框呼吸）/ 选中（反色）；不足的数量黄色不规则闪烁。
    void AnimateRows(float dt)
    {
        // 呼吸光：alpha 在 0.5 ↔ 1 之间，1.6 秒一个来回
        float breath = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.6f);
        foreach (Row r in _rows)
        {
            bool sel = r.id == _selectedId;
            bool hov = r.hover != null && r.hover.Hovered;

            // 行底：选中 = 淡绿填满；否则透明（透明也照样能点）
            r.bg.color = sel ? UiStyle.Green : new Color(0f, 0f, 0f, 0f);
            // 边框：选中不用框；悬停 = 淡绿呼吸；普通 = 暗框
            if (sel) r.frame.color = new Color(0f, 0f, 0f, 0f);
            else if (hov) r.frame.color = new Color(UiStyle.Green.r, UiStyle.Green.g, UiStyle.Green.b, breath);
            else r.frame.color = RowLine;

            // 文字颜色：选中时全部用深色字（反色）
            r.name.color = sel ? UiStyle.Ink : UiStyle.TextMain;
            r.dots.color = sel ? new Color(UiStyle.Ink.r, UiStyle.Ink.g, UiStyle.Ink.b, 0.4f)
                               : new Color(UiStyle.Gray.r, UiStyle.Gray.g, UiStyle.Gray.b, 0.4f);

            // 数量：不足 = 黄色，间隔随机 0.08～0.4 秒在亮 / 暗（alpha 0.35）之间切换；充足 = 淡蓝
            float a = 1f;
            if (r.low)
            {
                r.flickerTimer -= dt;
                if (r.flickerTimer <= 0f)
                {
                    r.flickerDim = !r.flickerDim;
                    r.flickerTimer = Random.Range(0.08f, 0.4f);
                }
                a = r.flickerDim ? 0.35f : 1f;
            }
            Color numCol = sel ? UiStyle.Ink : (r.low ? UiStyle.Yellow : UiStyle.Blue);
            r.count.color = new Color(numCol.r, numCol.g, numCol.b, a);
            Color warnCol = sel ? UiStyle.Ink : UiStyle.Yellow;
            r.warn.color = new Color(warnCol.r, warnCol.g, warnCol.b, a);
        }
    }

    // 使用按钮：悬停填一层淡绿（alpha 0.15）；不可用时框和字都变灰、不响应悬停。
    void AnimateUseButton()
    {
        if (_useButton == null || !_useButton.gameObject.activeSelf) return;
        bool can = _useButton.interactable;
        Color line = can ? UiStyle.Green : UiStyle.Gray;
        foreach (Graphic g in _useLines) g.color = line;
        _useButtonText.color = line;
        bool hov = can && _useHover != null && _useHover.Hovered;
        _useFill.color = new Color(UiStyle.Green.r, UiStyle.Green.g, UiStyle.Green.b, hov ? 0.15f : 0f);
    }

    // ================= 按钮事件 =================
    void OnClickRow(string id)
    {
        _selectedId = id;
        _feedback.text = "";
        Refresh();
    }

    void OnClickUse()
    {
        if (_selectedId == null) return;
        WorldState world = WorldManager.Instance.world;
        NpcData target = GetTarget();

        if (ItemUseRules.CanUse(target, _selectedId, world, out string failKey))
        {
            string itemName = ItemDatabase.Instance.GetName(_selectedId);
            ItemUseRules.Use(target, _selectedId, world);
            _feedback.text = "<color=#5FD69A>>> " + LF("log_use_item", target.npcName, itemName) + "</color>";
        }
        else
        {
            _feedback.text = "<color=#FF6B6B>>> " + L(failKey) + "</color>";
        }
        Refresh();
    }

    // 当前使用对象（当前对话目标）。
    NpcData GetTarget()
    {
        if (_agent == null) _agent = FindFirstObjectByType<NpcAgent>();
        if (_agent == null || WorldManager.Instance == null) return null;
        return WorldManager.Instance.GetNpcById(_agent.npcId);
    }

    bool SameIds(List<string> ids)
    {
        if (ids.Count != _rows.Count) return false;
        for (int i = 0; i < ids.Count; i++) if (ids[i] != _rows[i].id) return false;
        return true;
    }

    // ================= 搭建 UI =================
    void BuildUI()
    {
        if (font == null) font = GameFonts.Find();   // 场景里没拖字体：借游戏的中日文字体

        // 面板本体：用 UiPopup（自带深色底、淡绿细框、左上角标签和打开动画）。层级 400：盖在普通 UI 上面，但低于事件横幅 / GameOver
        _popup = UiPopup.Create("StoragePopup", 400);
        _popup.transform.SetParent(transform, false);
        _popup.Interactable = true;        // 面板挡鼠标：点面板不会穿透到地图格子，里面的按钮能点
        _popup.KeepTether = false;         // 打开后那条细线收掉
        _popup.SetTag("storage : camp_container");
        Transform frame = _popup.Window.Find("Frame");   // UiPopup 自带的细框：按提示单调成 alpha 0.45
        if (frame != null) frame.GetComponent<Image>().color = WithA(UiStyle.Green, 0.45f);
        _body = _popup.Body;
        _body.sizeDelta = new Vector2(W, H);

        // 四角框：淡绿，角长 16、线宽 2
        Vector2[] anchors = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
        for (int i = 0; i < 4; i++)
        {
            _corners[i] = MakeCorner(_body, anchors[i], 16f, 2f, UiStyle.Green, null);
            // 这个角在"面板中心"时离自己锚点有多远（展开动画从这里出发）
            Vector2 dir = new Vector2(anchors[i].x == 0 ? 1f : -1f, anchors[i].y == 1 ? -1f : 1f);
            _cornerCenter[i] = new Vector2(dir.x * W * 0.5f, dir.y * H * 0.5f);
            _corners[i].gameObject.SetActive(false);
        }

        // 标题「营地仓库」26 号粗体淡绿 + 淡发光；右边小字「[I] · 点集装箱打开」14 号灰
        _title = NewText(_body, "Title", "", 26, UiStyle.Green, TextAlignmentOptions.Left);
        _title.fontStyle = FontStyles.Bold;
        AddGlow(_title);
        Place(_title.rectTransform, 24, 28, 360, 34);
        _openHint = NewText(_body, "OpenHint", "", 14, UiStyle.Gray, TextAlignmentOptions.Right);
        Place(_openHint.rectTransform, 380, 38, W - 380 - 60, 22);

        // 副标题「>> 使用对象：林 · 6 种物品」15 号
        _targetText = NewText(_body, "Target", "", 15, UiStyle.TextSub, TextAlignmentOptions.Left);
        Place(_targetText.rectTransform, 24, 66, 600, 22);

        // 分隔线：淡绿 alpha 0.35 的虚线（4 实 4 空）
        Image dash = NewImage(_body, "Divider", WithA(UiStyle.Green, 0.35f));
        dash.sprite = DashSprite();
        dash.type = Image.Type.Tiled;
        Place(dash.rectTransform, 24, 96, W - 48, 1);

        // 关闭按钮：右上 28×28 空心淡绿框 +「×」
        Button close = NewFrameButton(_body, "Close", out TMP_Text closeText, out _);
        Place((RectTransform)close.transform, W - 28 - 16, 16, 28, 28);
        closeText.text = "×"; closeText.fontSize = 20; closeText.color = UiStyle.Green;
        close.onClick.AddListener(Close);

        // 左侧列表区（可滚动）：视口挡住超出的行，鼠标滚轮上下滚
        GameObject viewport = new GameObject("ListViewport", typeof(RectTransform));
        viewport.transform.SetParent(_body, false);
        RectTransform vrt = (RectTransform)viewport.transform;
        Place(vrt, 24, 110, RowW, 328);
        Image vImg = viewport.AddComponent<Image>();
        vImg.color = new Color(0f, 0f, 0f, 0f);       // 透明，但要有它滚轮才收得到
        viewport.AddComponent<RectMask2D>();
        GameObject list = new GameObject("List", typeof(RectTransform));
        list.transform.SetParent(vrt, false);
        _listRoot = (RectTransform)list.transform;
        _listRoot.anchorMin = _listRoot.anchorMax = _listRoot.pivot = new Vector2(0, 1);
        _listRoot.anchoredPosition = Vector2.zero;
        _listRoot.sizeDelta = new Vector2(RowW, 0f);
        ScrollRect sr = viewport.AddComponent<ScrollRect>();
        sr.content = _listRoot;
        sr.viewport = vrt;
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 30f;

        // 右侧详情区：英文小标签 → 名字 → 说明 → 效果 → 使用按钮 → 反馈行
        _detailTagBox = NewRect(_body, "DetailTagBox");
        Place(_detailTagBox, DX, 110, DW, UiStyle.TagH);
        _detailTag = UiStyle.Tag(_detailTagBox, "item", UiStyle.Green);

        _detailName = NewText(_body, "DetailName", "", 24, UiStyle.TextMain, TextAlignmentOptions.Left);
        _detailName.fontStyle = FontStyles.Bold;
        Place(_detailName.rectTransform, DX, 138, DW, 34);
        _detailDesc = NewText(_body, "DetailDesc", "", 16, UiStyle.TextSub, TextAlignmentOptions.TopLeft);
        _detailDesc.textWrappingMode = TextWrappingModes.Normal;   // 说明自动换行
        Place(_detailDesc.rectTransform, DX, 178, DW, 110);
        _detailEffect = NewText(_body, "DetailEffect", "", 16, UiStyle.TextMain, TextAlignmentOptions.TopLeft);
        _detailEffect.textWrappingMode = TextWrappingModes.Normal;
        Place(_detailEffect.rectTransform, DX, 292, DW, 50);

        // 使用按钮：340×44 空心，2 像素淡绿框 + 四个小角（角长 8）
        _useButton = NewFrameButton(_body, "UseButton", out _useButtonText, out Image useFrame);
        Place((RectTransform)_useButton.transform, DX, 350, 340, 44);
        _useButtonText.fontSize = 18;
        _useFill = _useButton.GetComponent<Image>();
        _useLines.Add(useFrame);
        Vector2[] ua = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
        foreach (Vector2 a in ua)
        {
            RectTransform c = MakeCorner((RectTransform)_useButton.transform, a, 8f, 2f, UiStyle.Green, _useLines);
            c.anchoredPosition = new Vector2(a.x == 0 ? -3f : 3f, a.y == 1 ? 3f : -3f);   // 小角往外让 3，和框分开
        }
        _useHover = _useButton.gameObject.AddComponent<UiHoverZone>();
        _useButton.onClick.AddListener(OnClickUse);

        _feedback = NewText(_body, "Feedback", "", 16, UiStyle.TextMain, TextAlignmentOptions.TopLeft);
        _feedback.textWrappingMode = TextWrappingModes.Normal;
        Place(_feedback.rectTransform, DX, 402, DW, 40);

        // 底部提示「>> Esc / I 关闭」13 号灰
        TMP_Text bottom = NewText(_body, "BottomHint", "", 13, UiStyle.Gray, TextAlignmentOptions.Left);
        Place(bottom.rectTransform, 24, H - 32, 400, 20);
        bottom.text = L("storage_close_hint");
    }

    // 按物品 id 列表重建左侧的行。
    void RebuildRows(List<string> ids)
    {
        foreach (Row r in _rows) Destroy(r.bg.gameObject);
        _rows.Clear();

        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i]; // 闭包要用局部变量，不能直接用 ids[i]
            GameObject go = new GameObject("Row_" + id, typeof(RectTransform));
            go.transform.SetParent(_listRoot, false);
            Place((RectTransform)go.transform, 0, i * (RowH + RowGap), RowW, RowH);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            Button b = go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;   // 颜色由 AnimateRows 自己管
            Image frame = UiStyle.Frame((RectTransform)go.transform, RowLine, 1f);

            // 名字（左）17 号
            TMP_Text nameText = NewText(go.transform, "Name", "", 17, UiStyle.TextMain, TextAlignmentOptions.Left);
            Stretch(nameText.rectTransform, 12f, 0f);
            // 数量（右）等宽 18 号；右边给「!」留位置
            TMP_Text countText = NewText(go.transform, "Count", "", 18, UiStyle.Blue, TextAlignmentOptions.Right);
            countText.font = UiStyle.Mono;
            Stretch(countText.rectTransform, 0f, 26f);
            // 不足时行尾的黄色「!」
            TMP_Text warn = NewText(go.transform, "Warn", "!", 18, UiStyle.Yellow, TextAlignmentOptions.Right);
            warn.fontStyle = FontStyles.Bold;
            Stretch(warn.rectTransform, 0f, 10f);
            warn.gameObject.SetActive(false);
            // 名字和数量之间的一串点（放不下的点自动截掉）
            TMP_Text dots = NewText(go.transform, "Dots", new string('.', 120), 17, UiStyle.Gray, TextAlignmentOptions.Left);
            dots.overflowMode = TextOverflowModes.Truncate;

            b.onClick.AddListener(() => OnClickRow(id));
            Row row = new Row
            {
                id = id, bg = bg, frame = frame, name = nameText, dots = dots, count = countText, warn = warn,
                hover = go.AddComponent<UiHoverZone>(),
                flickerTimer = Random.Range(0.08f, 0.4f)
            };
            _rows.Add(row);
        }
        // 滚动内容的高度 = 所有行加起来
        _listRoot.sizeDelta = new Vector2(RowW, Mathf.Max(0f, ids.Count * (RowH + RowGap) - RowGap));
    }

    // 点线的范围：从名字结尾到数量开头（两边各留 8）。
    void FitRowText(Row r)
    {
        float nameW = r.name.GetPreferredValues(r.name.text).x;
        float countW = r.count.GetPreferredValues(r.count.text).x;
        float left = 12f + nameW + 8f;
        float right = 26f + countW + 8f;
        Stretch(r.dots.rectTransform, left, right);
    }

    // —— 小工具 ——

    // 以"面板左上角"为原点摆放（x 向右、y 向下），比算锚点直观。
    void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // 撑满父物体，左右各留一点边。
    static void Stretch(RectTransform rt, float left, float right)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, 0f); rt.offsetMax = new Vector2(-right, 0f);
    }

    static RectTransform NewRect(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image NewImage(Transform parent, string name, Color c)
    {
        Image img = NewRect(parent, name).gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;   // 装饰用，不挡鼠标
        return img;
    }

    TMP_Text NewText(Transform parent, string name, string content, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = content; t.fontSize = size; t.color = color; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false; t.richText = true;
        if (font != null) t.font = font;
        return t;
    }

    // 空心按钮：透明底（能点）+ 2 像素淡绿框 + 居中文字。frame 返回那圈框，之后可以改颜色。
    Button NewFrameButton(Transform parent, string name, out TMP_Text label, out Image frame)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        Button b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        frame = UiStyle.Frame((RectTransform)go.transform, UiStyle.Green, 2f);
        label = NewText(go.transform, "Label", "", 18, UiStyle.Green, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 0f, 0f);
        return b;
    }

    // 一个 L 形的角：贴在父物体的某个角上（anchor = 那个角），两条线长 arm、宽 thick。
    // lines 不为空时，把两条线加进去（之后统一改颜色）。
    static RectTransform MakeCorner(RectTransform parent, Vector2 anchor, float arm, float thick, Color c, List<Graphic> lines)
    {
        RectTransform rt = NewRect(parent, "Corner");
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.sizeDelta = new Vector2(arm, arm);
        rt.anchoredPosition = Vector2.zero;
        for (int k = 0; k < 2; k++)
        {
            Image bar = NewImage(rt, k == 0 ? "H" : "V", c);
            RectTransform br = bar.rectTransform;
            br.anchorMin = br.anchorMax = br.pivot = anchor;
            br.anchoredPosition = Vector2.zero;
            br.sizeDelta = k == 0 ? new Vector2(arm, thick) : new Vector2(thick, arm);   // 横一条、竖一条
            if (lines != null) lines.Add(bar);
        }
        return rt;
    }

    // 文字淡发光：TMP 的 Underlay（柔和的同色阴影，不偏移），和 HoverInfo 的 NPC 锁定框同一种做法。
    static void AddGlow(TMP_Text t)
    {
        Material m = t.fontMaterial;
        if (m == null) return;
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(HudGlow.GreenGlow.r, HudGlow.GreenGlow.g, HudGlow.GreenGlow.b, 0.4f));
        m.SetFloat("_UnderlayOffsetX", 0f);
        m.SetFloat("_UnderlayOffsetY", 0f);
        m.SetFloat("_UnderlayDilate", 0f);
        m.SetFloat("_UnderlaySoftness", 0.45f);
        t.extraPadding = true;
        t.UpdateMeshPadding();
    }

    // 虚线贴图：8×1 像素，前 4 个实、后 4 个空，平铺成虚线。
    static Sprite _dash;
    static Sprite DashSprite()
    {
        if (_dash != null) return _dash;
        Texture2D t = new Texture2D(8, 1, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Point;
        for (int x = 0; x < 8; x++) t.SetPixel(x, 0, new Color(1f, 1f, 1f, x < 4 ? 1f : 0f));
        t.Apply();
        _dash = Sprite.Create(t, new UnityEngine.Rect(0, 0, 8, 1), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);   // 平铺要用 FullRect
        return _dash;
    }

    static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);
    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] a) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, a) : key;
}
