using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 开雾 / 合雾周期（方案卡「开雾与圈地」MVP 第 1 项）
//   · 两个阶段轮流：合雾（closedSeconds）→ 开雾（openSeconds）→ 合雾 → ……
//   · 开雾：叫 RegionDirector 在当前领地（现在 = 营地）外缘开一块区域，雾散开。
//           MVP 先用固定模板：废弃营地（资源 + 铁桌子，没有敌人），不接 AI 导演。
//   · 合雾：区域消失，雾盖回去（没采完的资源一起消失）。
//   · 合雾期间进雾掉理智：由 NpcHealth 负责（雾里每 10 秒 −1，离营地越远越快）。
//   · 计时用游戏时间（Time.deltaTime）：开场演出期间不走；建造模式不暂停（12-04 决定），倒计时照常走。
//   · 屏幕顶部有一行小倒计时。
// 场景里不用摆：WorldManager 开局自动建一个。想改时长就在场景里建个空物体挂上本脚本。
// 测试键：F12 = 马上跳到下一阶段（不用干等 10 分钟）。
// ============================================================================
public class FogCycle : MonoBehaviour
{
    public static FogCycle Instance { get; private set; }

    [Header("时长（秒，游戏时间）")]
    [Tooltip("开雾持续多久（方案卡初稿 6 分钟）")]
    public float openSeconds = 360f;
    [Tooltip("合雾持续多久，也就是两次开雾的间隔（方案卡初稿 10 分钟）。开局先合雾这么久")]
    public float closedSeconds = 600f;
    [Tooltip("合雾前多少秒提醒一次「雾快要合上了」")]
    public float warnBeforeClose = 60f;

    [Header("测试")]
    [Tooltip("F12 马上跳到下一阶段")]
    public bool debugKeys = true;

    public bool IsOpen { get; private set; }          // 现在是不是开雾阶段
    public float TimeLeft => _left;                   // 这个阶段还剩几秒

    float _left;                                      // 这个阶段剩下的秒数
    bool _warned;                                     // 这次开雾已经提醒过快合了
    bool _failNotified;                               // 这次开雾已经提示过「找不到地方放区域」
    float _retry;                                     // 开雾时没找到地方放区域 → 过一会儿再试
    RegionDirector.Region _region;                    // 这次开雾开出来的区域
    TextMeshProUGUI _hud;                             // 顶部那行倒计时

    static WorldState World => WorldManager.Instance != null ? WorldManager.Instance.world : null;

    public static FogCycle Ensure()
    {
        if (Instance != null) return Instance;
        FogCycle c = FindFirstObjectByType<FogCycle>();
        if (c != null) { Instance = c; return c; }
        return new GameObject("FogCycle").AddComponent<FogCycle>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        IsOpen = false;
        _left = closedSeconds;                        // 开局先合雾 10 分钟
        RegionDirector d = RegionDirector.Ensure();
        d.autoDailySpawn = false;                     // 区域改由计时器开，关掉旧的「每天随机生成」
        BuildHud();
    }

    void Update()
    {
        if (World == null || OpeningDirector.Playing) { RefreshHud(); return; }   // 开场演出期间计时器不走

        if (debugKeys) DebugKeys();

        float dt = Time.deltaTime;                    // 游戏时间：暂停时是 0
        RegionDirector rd = RegionDirector.Instance;
        if (IsOpen && (_region == null || rd == null || !rd.Active.Contains(_region)))   // 开雾了但区域没开出来 / 被弄丢了 → 隔几秒再试
        {
            _retry -= dt;
            if (_retry <= 0f) TryOpenRegion();
        }

        _left -= dt;
        if (IsOpen && !_warned && _left <= warnBeforeClose)   // 快合雾了：提醒一次
        {
            _warned = true;
            if (HudToasts.Instance != null) HudToasts.Instance.Show("fog : closing", L("fogcycle_toast_closing"), Mathf.CeilToInt(_left) + "s");
            AddEvent(LF("fogcycle_event_closing", Mathf.CeilToInt(_left)));
        }
        if (_left <= 0f) NextPhase();
        RefreshHud();
    }

    // 切换到下一阶段。
    void NextPhase()
    {
        if (IsOpen) Close();
        else Open();
    }

    // 开雾：进入开雾阶段，开一块区域。
    void Open()
    {
        IsOpen = true;
        _left = openSeconds;
        _warned = false;
        _failNotified = false;                        // 这次开雾还没提示过「放不下」
        _region = null;
        TryOpenRegion();
        Debug.Log("[FogCycle] 开雾，持续 " + openSeconds + " 秒");
    }

    // 合雾：区域消失，回到合雾阶段。
    void Close()
    {
        IsOpen = false;
        _left = closedSeconds;
        if (_region != null && RegionDirector.Instance != null) RegionDirector.Instance.ExpireNow(_region);   // 雾合上、区域消失（提示和事件由 RegionDirector 发）
        _region = null;
        Debug.Log("[FogCycle] 合雾，" + closedSeconds + " 秒后再开");
    }

    // 叫 RegionDirector 在领地外缘开一块固定模板的区域（废弃营地）。
    void TryOpenRegion()
    {
        _retry = 5f;                                  // 失败的话 5 秒后再试
        _region = null;
        RegionDirector d = RegionDirector.Instance;
        WorldState w = World;
        if (d == null || w == null || !TerrainSystem.HasMap) return;
        if (!d.regionsEnabled) return;                                             // 区域总开关关着：不开
        if (FogManager.Instance == null || !FogManager.Instance.permanentFog) return;   // 没开永久雾：没有区域这回事
        if (!d.TrySpawn(RegionType.AbandonedCamp, w, true))
        {
            // 放不下（营地四周被墙 / 水 / 建筑堵住等）：这次开雾只提示一次，之后每 5 秒悄悄再试
            if (!_failNotified)
            {
                _failNotified = true;
                Debug.LogWarning("[FogCycle] 开雾了，但找不到地方放区域，5 秒后再试");
                if (HudToasts.Instance != null) HudToasts.Instance.Show("fog : blocked", L("fogcycle_toast_blocked"), "");
                AddEvent(L("fogcycle_event_blocked"));
            }
            return;
        }
        _region = d.Active[d.Active.Count - 1];      // 刚生成的就在列表最后
        _region.endDay = int.MaxValue;               // 不让「按天到期」的旧规则把它提前关掉，由计时器决定
        _region.warned = true;                       // 也不要旧规则那句「快消失了」
    }

    // ============ 顶部倒计时 ============

    void BuildHud()
    {
        GameObject cv = new GameObject("FogCycleHud");
        cv.transform.SetParent(transform, false);
        Canvas canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;                    // 在提示（72）下面
        CanvasScaler sc = cv.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);

        GameObject t = new GameObject("Text");
        t.transform.SetParent(cv.transform, false);
        RectTransform rt = t.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);   // 顶部居中
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -112f);          // 放在天数下面（原来 -78 和「DAY」字样叠在一起，12-04 往下挪）
        rt.sizeDelta = new Vector2(600f, 32f);
        _hud = t.AddComponent<TextMeshProUGUI>();
        _hud.font = UiStyle.Mono;
        _hud.fontSize = 20f;
        _hud.alignment = TextAlignmentOptions.Center;
        _hud.raycastTarget = false;                  // 不挡鼠标点击
    }

    void RefreshHud()
    {
        if (_hud == null) return;
        int s = Mathf.Max(0, Mathf.CeilToInt(_left));
        string time = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");   // 秒 → 分:秒
        _hud.text = LF(IsOpen ? "fogcycle_hud_open" : "fogcycle_hud_closed", time);
        _hud.color = IsOpen ? (_warned ? UiStyle.Yellow : UiStyle.Green) : UiStyle.Gray;   // 开雾绿色、快合时黄色、合雾灰色
    }

    // ============ 测试键 ============

    void DebugKeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || ChatManager.InputFocused || !kb.f12Key.wasPressedThisFrame) return;
        NextPhase();                                  // F12：马上跳到下一阶段
    }

    // ============ 小工具 ============

    static void AddEvent(string text)
    {
        WorldState w = World;
        if (w == null || string.IsNullOrEmpty(text)) return;
        if (EventLogManager.Instance != null) EventLogManager.Instance.AddEvent(w.day, text);
        w.eventLog.Add(new MemoryEntry { day = w.day, content = text });   // NPC 聊天时"最近发生的事"里也会有
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] a) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, a) : key;
}
