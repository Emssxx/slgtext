# 潜識空間 · UI 代码合集（只读快照）
生成日期：2026-12-15 ｜ 对应提交：9b8506f ｜ 说明见同目录 UI代码地图.md

> 这是给美术协作方看的源码副本，**不要在这里改代码**。真正的代码在 Unity 工程 Assets/Scripts/。

---

## UiStyle.cs
路径：`Assets/Scripts/UiStyle.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 界面统一样式（"ABA 监控终端"风格，和企划书同一套）：
//   · 识别框：深色半透明底 + 细边框（Outline），直角；
//   · 标签：贴在框左上角的实心色块，里面是等宽字体的小写文字，如「event_log : day_12」；
//   · 颜色：绿 = 常态 / 在线，红 = 异常 / 警告，黄 = 注意，灰 = 中性；系统行用「>> 」开头。
// 等宽字体：Resources/Fonts/CourierPrime-Regular.ttf（SIL OFL 开源协议，可随游戏发布），
//           运行时生成 TMP 字体；中日文字符自动回退到游戏现有的中日文字体。
// 对话窗口、悬停浮窗、坐标浮窗、事件 / 日志抽屉、事件横幅都用这里的颜色和 Tag()。
// ============================================================================
public static class UiStyle
{
    public static readonly Color Green = new Color(0.72f, 1f, 0.78f, 1f);      // #B8FFC7 和天数数字同色
    public static readonly Color Red = new Color(0.91f, 0.2f, 0.17f, 1f);       // #E8322B 标签 / 边框用
    public static readonly Color RedText = new Color(1f, 0.42f, 0.38f, 1f);     // 红色文字（深底上更好读）
    public static readonly Color Yellow = new Color(1f, 0.89f, 0.42f, 1f);
    public static readonly Color Gray = new Color(0.56f, 0.58f, 0.56f, 1f);     // #8E9490
    public static readonly Color Ink = new Color(0.043f, 0.047f, 0.055f, 1f);   // 标签上的深色字
    public static readonly Color Panel = new Color(0.04f, 0.045f, 0.05f, 0.9f); // 框的底色
    public static readonly Color TextMain = new Color(0.9f, 0.91f, 0.89f, 1f);
    public static readonly Color TextSub = new Color(0.76f, 0.79f, 0.77f, 1f);

    public const float TagFont = 13f;
    public const float TagH = 20f;     // 标签高度（字号 13 时）

    static TMP_FontAsset _mono;
    static bool _monoTried;

    // 等宽字体（找不到就用游戏的中日文字体，样式照样成立，只是不是等宽）。
    public static TMP_FontAsset Mono
    {
        get
        {
            if (!_monoTried)
            {
                _monoTried = true;
                Font f = Resources.Load<Font>("Fonts/CourierPrime-Regular");
                if (f != null)
                {
                    try { _mono = TMP_FontAsset.CreateFontAsset(f); }
                    catch (System.Exception e) { Debug.LogWarning("[UiStyle] 等宽字体生成失败，改用默认字体：" + e.Message); _mono = null; }
                }
                if (_mono != null)
                {
                    _mono.name = "CourierPrime (runtime)";
                    TMP_FontAsset jp = GameFonts.Find();
                    if (jp != null)
                    {
                        if (_mono.fallbackFontAssetTable == null) _mono.fallbackFontAssetTable = new List<TMP_FontAsset>();
                        _mono.fallbackFontAssetTable.Add(jp);   // 中日文、符号回退到原来的字体
                    }
                }
            }
            return _mono != null ? _mono : GameFonts.Find();
        }
    }

    // 空心方框：贴满 box 的一圈细线（9 宫格图，中间不画）。半透明的框用这个描边——
    // Outline 会在底下多画几份整块图，半透明底会被染上边框色。返回这圈线，之后可以改颜色 / 透明度。
    public static Image Frame(RectTransform box, Color c, float width = 1.5f)
    {
        GameObject go = new GameObject("Frame", typeof(RectTransform));
        go.transform.SetParent(box, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image img = go.AddComponent<Image>();
        img.sprite = FrameSprite();
        img.type = Image.Type.Sliced;
        img.fillCenter = false;
        img.pixelsPerUnitMultiplier = FrameLine / Mathf.Max(0.5f, width); // 线宽 = width 个界面单位
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    const int FrameLine = 4;   // 贴图里线条的像素宽
    static Sprite _frameSprite;

    static Sprite FrameSprite()
    {
        if (_frameSprite != null) return _frameSprite;
        const int N = FrameLine * 3;
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                bool edge = x < FrameLine || y < FrameLine || x >= N - FrameLine || y >= N - FrameLine;
                px[y * N + x] = new Color32(255, 255, 255, (byte)(edge ? 255 : 0));
            }
        t.SetPixels32(px);
        t.Apply();
        _frameSprite = Sprite.Create(t, new UnityEngine.Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0,
                                     SpriteMeshType.FullRect, new Vector4(FrameLine, FrameLine, FrameLine, FrameLine));
        return _frameSprite;
    }

    // 给一个 Image 加细边框（Outline），返回它，之后可以改颜色。只用在不透明的底上。
    public static Outline Border(Graphic g, Color c, float width = 1.5f)
    {
        Outline o = g.gameObject.AddComponent<Outline>();
        o.effectColor = c;
        o.effectDistance = new Vector2(width, -width);
        return o;
    }

    // 在框的左上角贴一个标签（实心色块 + 等宽小字），宽度跟着文字走。返回标签上的文字。
    public static TextMeshProUGUI Tag(RectTransform box, string text, Color fill, float size = TagFont)
    {
        GameObject go = new GameObject("Tag", typeof(RectTransform));
        go.transform.SetParent(box, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(60f, size + 7f);
        Image img = go.AddComponent<Image>();
        img.color = fill;
        img.raycastTarget = false;

        GameObject tgo = new GameObject("Text", typeof(RectTransform));
        tgo.transform.SetParent(rt, false);
        TextMeshProUGUI t = tgo.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = Mono;
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = Ink;
        t.alignment = TextAlignmentOptions.Left;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = false;
        t.raycastTarget = false;
        RectTransform tr = t.rectTransform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(6f, 0f);
        tr.offsetMax = new Vector2(-4f, 0f);
        SetTag(t, text, fill);
        return t;
    }

    // 改标签的文字（宽度跟着变）和底色。
    public static void SetTag(TMP_Text t, string text, Color fill)
    {
        if (t == null) return;
        RectTransform rt = t.transform.parent as RectTransform;
        if (t.text != text)
        {
            t.text = text;
            if (rt != null) rt.sizeDelta = new Vector2(Mathf.Ceil(t.GetPreferredValues(text).x) + 12f, rt.sizeDelta.y);
        }
        Image img = rt != null ? rt.GetComponent<Image>() : null;
        if (img != null) img.color = fill;
    }

    // 重新量一次标签宽度：标签建在没激活的物体下面时，第一次量出来是 0（只露出第一个字母），激活之后要再量。
    public static void FitTag(TMP_Text t)
    {
        if (t == null) return;
        RectTransform rt = t.transform.parent as RectTransform;
        if (rt == null) return;
        t.ForceMeshUpdate();
        float w = Mathf.Ceil(t.GetPreferredValues(t.text).x) + 12f;
        if (w > 13f) rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
    }

    // 标签现在有多宽（框的最小宽度要比它大）。
    public static float TagWidth(TMP_Text t)
    {
        RectTransform rt = t != null ? t.transform.parent as RectTransform : null;
        return rt != null ? rt.sizeDelta.x : 0f;
    }
}

```

---

## UiPopup.cs
路径：`Assets/Scripts/UiPopup.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 弹出浮窗（识别框样式：深色底 + 淡绿细框 + 左上角标签），打开动画：
//   ① 一条细线从"起点"（点的那个图标 / 按钮）伸到浮窗【左上角】
//   ② 到了左上角拐成水平，往右伸到右上角，变成浮窗上沿
//   ③ 浮窗从上沿往下展开（内容不动，被窗口边缘逐渐露出来）
//   KeepTether = true：打开后那条线一直连着起点和浮窗左上角；false：打开后线就收掉（底部任务栏那一排用）。
// 用法：
//   UiPopup p = UiPopup.Create("名字", 层级);  p.SetTag("power");
//   往 p.Body 里放内容（Body 固定为完整大小，左上角对齐）；
//   p.Open(起点, 浮窗左上角, 大小)（屏幕坐标）或 p.OpenCanvas(...)（画布坐标：1920×1080 参考分辨率下的界面单位，左下角为原点）；
//   内容变高了 p.Resize(新大小)；挪位置 p.PlaceCanvas(左上角)；不用了 p.Close()。
// 资源详细数据（ResourceHud）、底部任务栏那一排浮窗（HudDock）、建筑完成提示（HudToasts）都用它。
// ============================================================================
public class UiPopup : MonoBehaviour
{
    [Header("打开动画（秒）")]
    public float lineTime = 0.16f;
    public float edgeTime = 0.16f;
    public float unfoldTime = 0.2f;

    public RectTransform Body { get; private set; }
    public RectTransform Window => _window;
    public bool IsOpen => _window != null && _window.gameObject.activeSelf;
    public bool Animating => _animating;
    public bool Interactable { get; set; }        // true：浮窗挡鼠标（里面有能点 / 能滚的东西）；false：鼠标穿过去
    public bool KeepTether { get; set; } = true;  // 打开后连线留着
    public Vector2 Size => _size;
    public Vector2 CanvasSize => _canvasRt != null ? _canvasRt.rect.size : new Vector2(1920f, 1080f);

    static readonly Color Green = UiStyle.Green;
    const float LineWidth = 1f;   // 动画里那条线的粗细（和窗口边框差不多细）

    RectTransform _canvasRt, _window, _segLine, _segEdge;
    CanvasGroup _group;
    TextMeshProUGUI _tag;
    bool _animating, _hasOrigin;
    float _t, _alpha = 1f;
    Vector2 _origin, _tl, _size;   // 画布左下角为原点

    public static UiPopup Create(string name, int sortingOrder)
    {
        GameObject go = new GameObject(name);
        UiPopup p = go.AddComponent<UiPopup>();
        p.Build(sortingOrder);
        return p;
    }

    void Build(int sortingOrder)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        _canvasRt = (RectTransform)transform;

        _window = NewRect("Window", transform);
        _window.anchorMin = _window.anchorMax = Vector2.zero;   // 锚点在画布左下角
        _window.pivot = new Vector2(0f, 1f);                     // 轴心在窗口左上角
        Image bg = _window.gameObject.AddComponent<Image>();
        bg.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.92f);
        _window.gameObject.AddComponent<RectMask2D>();
        _group = _window.gameObject.AddComponent<CanvasGroup>();

        Body = NewRect("Body", _window);
        Body.anchorMin = Body.anchorMax = Body.pivot = new Vector2(0f, 1f);
        Body.anchoredPosition = Vector2.zero;

        UiStyle.Frame(_window, new Color(Green.r, Green.g, Green.b, 0.8f));
        _tag = UiStyle.Tag(_window, "info", Green);
        _tag.transform.parent.SetAsLastSibling();   // 标签压在内容上面

        _segLine = NewSegment("Tether", transform);
        _segEdge = NewSegment("OpenEdge", transform);
        _window.gameObject.SetActive(false);
    }

    public void SetTag(string text)
    {
        UiStyle.SetTag(_tag, text, Green);
        if (IsOpen) UiStyle.FitTag(_tag);
    }
    public float TagWidth => UiStyle.TagWidth(_tag);

    // 打开（重新打开会重放动画）。origin / topLeft：屏幕坐标。
    public void Open(Vector2 originScreen, Vector2 topLeftScreen, Vector2 size)
    {
        OpenCanvas(ToCanvas(originScreen), ToCanvas(topLeftScreen), size, true);
    }

    // 同上，画布坐标；hasOrigin = false：没有起点，跳过斜线那一段。
    public void OpenCanvas(Vector2 origin, Vector2 topLeft, Vector2 size, bool hasOrigin = true)
    {
        _size = size;
        Body.sizeDelta = size;
        _window.gameObject.SetActive(true);
        UiStyle.FitTag(_tag);   // 标签是在没激活的时候建的，第一次量出来的宽度不对：激活后重新量
        _tl = ClampTopLeft(topLeft, size);
        _window.anchoredPosition = _tl;
        _origin = origin;
        _hasOrigin = hasOrigin && (_origin - _tl).sqrMagnitude > 16f;

        _t = 0f;
        _animating = true;
        _window.sizeDelta = new Vector2(size.x, 0f);
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _segLine.gameObject.SetActive(false);
        _segEdge.gameObject.SetActive(false);
        Tick(0f);
    }

    // 内容变了：改大小（不重放动画；左上角不动）。
    public void Resize(Vector2 size)
    {
        _size = size;
        Body.sizeDelta = size;
        if (!IsOpen) return;
        _tl = ClampTopLeft(_tl, size);
        _window.anchoredPosition = _tl;
        if (!_animating) _window.sizeDelta = size;
    }

    // 挪到新位置（画布坐标的左上角；不重放动画）。
    public void PlaceCanvas(Vector2 topLeft)
    {
        _tl = ClampTopLeft(topLeft, _size);
        if (IsOpen) _window.anchoredPosition = _tl;
    }

    // 整个浮窗的透明度（提示淡出用）。
    public void SetAlpha(float a)
    {
        _alpha = Mathf.Clamp01(a);
        if (!_animating) _group.alpha = _alpha;
    }

    public void Close()
    {
        _animating = false;
        _segLine.gameObject.SetActive(false);
        _segEdge.gameObject.SetActive(false);
        _window.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!IsOpen) return;
        if (_animating) { Tick(Time.unscaledDeltaTime); return; }
        if (_hasOrigin && KeepTether) SetSegment(_segLine, _origin, _window.anchoredPosition); // 连线一直连着左上角
    }

    void Tick(float dt)
    {
        _t += dt;
        float a = _hasOrigin ? Mathf.Max(0.0001f, lineTime) : 0f;   // 没有起点：跳过斜线这一段
        float b = Mathf.Max(0.0001f, edgeTime);
        float c = Mathf.Max(0.0001f, unfoldTime);
        float t = _t;
        Vector2 tl = _tl, tr = _tl + new Vector2(_size.x, 0f);

        if (t < a)
        {
            // ① 线从起点伸向窗口左上角
            SetSegment(_segLine, _origin, Vector2.Lerp(_origin, tl, EaseOut(t / a)));
            _segEdge.gameObject.SetActive(false);
            return;
        }
        t -= a;
        if (_hasOrigin) SetSegment(_segLine, _origin, tl);
        else _segLine.gameObject.SetActive(false);
        if (t < b)
        {
            // ② 拐成水平，往右伸到右上角，变成窗口上沿
            SetSegment(_segEdge, tl, Vector2.Lerp(tl, tr, EaseInOut(t / b)));
            return;
        }
        t -= b;
        SetSegment(_segEdge, tl, tr);
        _group.alpha = _alpha;
        if (t < c)
        {
            // ③ 窗口从上沿往下展开
            _window.sizeDelta = new Vector2(_size.x, _size.y * EaseOut(t / c));
            return;
        }
        _animating = false;
        _window.sizeDelta = _size;
        _group.alpha = _alpha;
        _group.blocksRaycasts = Interactable;
        _segEdge.gameObject.SetActive(false);                                   // 上沿交给窗口自己的边框
        if (!KeepTether) _segLine.gameObject.SetActive(false);
    }

    // 屏幕坐标 → 画布坐标（画布左下角为原点）。
    public Vector2 ToCanvas(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, screen, null, out Vector2 local);
        return local + Vector2.Scale(_canvasRt.rect.size, _canvasRt.pivot);
    }

    Vector2 ClampTopLeft(Vector2 tl, Vector2 size)
    {
        Vector2 cs = _canvasRt.rect.size;
        tl.x = Mathf.Clamp(tl.x, 4f, Mathf.Max(4f, cs.x - size.x - 4f));
        tl.y = Mathf.Clamp(tl.y, Mathf.Min(size.y + 4f, cs.y - 4f), cs.y - 4f);
        return tl;
    }

    // 一个界面元素在屏幕上的四个角（左下、左上、右上、右下）。Overlay 画布的世界坐标就是屏幕像素。
    public static Vector3[] ScreenCorners(RectTransform rt)
    {
        Vector3[] c = new Vector3[4];
        if (rt != null) rt.GetWorldCorners(c);
        Canvas cv = rt != null ? rt.GetComponentInParent<Canvas>() : null;
        if (cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            Camera cam = cv.worldCamera;
            for (int i = 0; i < 4; i++) c[i] = RectTransformUtility.WorldToScreenPoint(cam, c[i]);
        }
        return c;
    }

    // 浮窗的 1 个界面单位 = 多少屏幕像素。
    public float UnitToPixels => _canvasRt != null && _canvasRt.localScale.x > 0f ? _canvasRt.localScale.x : 1f;

    // ============ 小工具 ============

    static void SetSegment(RectTransform seg, Vector2 from, Vector2 to)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        bool on = len > 0.5f;
        if (seg.gameObject.activeSelf != on) seg.gameObject.SetActive(on);
        if (!on) return;
        seg.anchoredPosition = from;
        seg.sizeDelta = new Vector2(len, seg.sizeDelta.y);
        seg.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    static RectTransform NewSegment(string name, Transform parent)
    {
        RectTransform seg = NewRect(name, parent);
        seg.anchorMin = seg.anchorMax = Vector2.zero;
        seg.pivot = new Vector2(0f, 0.5f);
        seg.sizeDelta = new Vector2(0f, LineWidth);
        Image core = seg.gameObject.AddComponent<Image>();
        core.color = new Color(Green.r, Green.g, Green.b, 0.9f);
        core.raycastTarget = false;
        RectTransform halo = NewRect("Glow", seg);                 // 线两侧很淡的一点光
        halo.anchorMin = new Vector2(0f, 0.5f);
        halo.anchorMax = new Vector2(1f, 0.5f);
        halo.offsetMin = new Vector2(-1f, -1.5f);
        halo.offsetMax = new Vector2(1f, 1.5f);
        Image hi = halo.gameObject.AddComponent<Image>();
        hi.color = new Color(Green.r, Green.g, Green.b, 0.1f);
        hi.raycastTarget = false;
        seg.gameObject.SetActive(false);
        return seg;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}

// 鼠标移进 / 移出一块界面时回调。这块界面要有一个能接收射线的 Graphic。
public class UiHoverZone : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public System.Action onEnter, onExit;
    public bool Hovered { get; private set; }

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { Hovered = true; onEnter?.Invoke(); }
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { Hovered = false; onExit?.Invoke(); }
    void OnDisable() { if (Hovered) { Hovered = false; onExit?.Invoke(); } }
}

```

---

## HudLayout.cs
路径：`Assets/Scripts/HudLayout.cs`

```csharp
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// HUD 布局（运行时整理主界面，不用改场景）：
//   右下角：底部任务栏（HudDock）一排标签按钮：crew | logs | events | goals | build，点了在上面弹出各自的浮窗，
//           几个浮窗同时打开时并排 / 往上叠一行，不互相遮挡。
//           events / logs = 场景里原来的事件栏、日志栏（整块挪进浮窗，逻辑不变）；crew = 幸存者列表；
//           build = 进入 / 退出建造模式（原来的建造按钮藏起来但还在，B 键照样能用）；进入建造模式时建造菜单从右边滑出来。
//   左上角：资源栏（ResourceHud：电力 / 水 / 木材 / 石头 / 矿石的刻度环）。
//   右上角天气浮窗下面：任务汇报（HudToasts：建筑建成、目标完成；四个角展开 / 收回的动画，最新的在最上面）。
//   屏幕上方正中间：天数（电子表风格段码字，第 1 天显示 1……）；右上角：常驻天气浮窗（WeatherPanel）。
//   NPC 对话窗口在左下角（见 NpcChatWindow）。
// 由 WorldManager.Start 调 HudLayout.Ensure() 创建。场景里原有的面板只是被"挪了位置"，各自的逻辑不变。
public class HudLayout : MonoBehaviour
{
    public static HudLayout Instance { get; private set; }

    [Header("左上角：事件 / 日志抽屉")]
    public float drawerWidth = 300f;
    public float margin = 10f;
    public bool drawerOpenOnStart = true;

    [Header("右下角：建造")]
    [Tooltip("建造按钮离屏幕右下角的距离（下面留出 AI 状态文字的位置）")]
    public Vector2 buildButtonOffset = new Vector2(-16f, 60f);

    [Header("天数（屏幕上方正中间）")]
    [Tooltip("（已不用：天数固定在屏幕上方正中间）")]
    [Range(0f, 1f)] public float dayAnchorY = 1f;
    [Tooltip("天数框大小（原来是 96×64）")]
    public Vector2 daySize = new Vector2(150f, 100f);
    [Tooltip("离屏幕上边的距离（只用 y）")]
    public Vector2 dayOffset = new Vector2(-14f, -6f);

    // 建造菜单停靠的位置（右下角锚点坐标，BuildManager 生成菜单时读取）。
    public static Vector2 BuildMenuPos = new Vector2(-16f, 106f);

    public bool DrawerOpen => _drawerOpen;

    RectTransform _drawer;
    UiSlider _drawerSlider;
    TMP_Text _tabLabel;
    // 栏的标题 → 左上角标签：标题文字（会随语言切换）每帧同步到标签上
    readonly System.Collections.Generic.List<TMP_Text> _titleSrc = new System.Collections.Generic.List<TMP_Text>();
    readonly System.Collections.Generic.List<TMP_Text> _titleTag = new System.Collections.Generic.List<TMP_Text>();
    RectTransform _tabArrow;
    bool _drawerOpen;
    TMP_FontAsset _font;

    const float TabWidth = 30f;
    const float TabHeight = 92f;

    public static HudLayout Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("HudLayout").AddComponent<HudLayout>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        LocalizationManager.OnLanguageChanged += RefreshTexts;
    }

    void OnDestroy()
    {
        LocalizationManager.OnLanguageChanged -= RefreshTexts;
        if (Instance == this) Instance = null;
    }

    IEnumerator Start()
    {
        // 等一帧：让场景里各面板（NpcListPanel 运行时生成的按钮、折叠栏测量高度等）都先初始化完。
        yield return null;

        _font = GameFonts.Find();
        Canvas root = FindHudCanvas();
        if (root == null)
        {
            Debug.LogWarning("[HudLayout] 找不到主界面 Canvas，界面布局保持原样。");
            yield break;
        }

        DockLogs();                                // 事件栏 / 日志栏 → 底部任务栏的浮窗
        DockCrew();                                // 幸存者列表 → 底部任务栏的浮窗
        PlaceBuildButton();                        // 建造按钮 → 底部任务栏的 build
        WeatherPanel.Ensure();                     // 天气浮窗：常驻在右上角
        BuildDayCounter(root.transform);
        ResourceHud.Create(root.transform, _font); // 左上角：电力 / 净化水 / 木材 / 石头 / 矿石；顶部中间：终端机按钮
        HudToasts.Ensure();                        // 右上角天气浮窗下面：任务汇报（建筑建成、目标完成）
        HoverInfo.Ensure();                        // 鼠标悬停在 NPC / 建筑上的信息框 + 地图坐标浮窗
        CameraController.Ensure();                 // 滚轮缩放 + 中键拖动画面
        AiScheduler.Ensure();                      // AI 请求调度器（F9 调试面板）
        NpcTaskPanel.Ensure();                     // 底部任务栏的 goals：营地目标浮窗（目标、完成打勾、负责人）
    }

    // ============ 底部任务栏：事件 / 日志 / 幸存者 ============

    class LogWatch { public HudDock.Entry entry; public Transform content; public int count; }
    readonly System.Collections.Generic.List<LogWatch> _logWatch = new System.Collections.Generic.List<LogWatch>();

    void DockLogs()
    {
        RectTransform events = null, logs = null;
        if (EventLogManager.Instance != null)
            events = SectionOf(EventLogManager.Instance.scrollRect != null ? (Component)EventLogManager.Instance.scrollRect : EventLogManager.Instance.contentParent);
        if (LogManager.Instance != null)
            logs = SectionOf(LogManager.Instance.scrollRect != null ? (Component)LogManager.Instance.scrollRect : LogManager.Instance.contentParent);
        if (events == null && logs == null)
        {
            Debug.LogWarning("[HudLayout] 没找到事件栏 / 日志栏，底部任务栏不放 events / logs。");
            return;
        }
        HudDock dock = HudDock.Ensure();
        if (events != null) DockSection(dock, "events", 40, "event_log", events, EventLogManager.Instance != null ? EventLogManager.Instance.contentParent : null);
        if (logs != null) DockSection(dock, "logs", 30, "sys_log", logs, LogManager.Instance != null ? LogManager.Instance.contentParent : null);
        if (EventLogManager.Instance != null) EventLogManager.Instance.eventColor = new Color(1f, 0.6f, 0.56f); // 事件 = 异常：淡红
        if (LogManager.Instance != null) LogManager.Instance.nameColor = UiStyle.Green;                       // NPC 名字：淡绿
        HideLegacyDialogPanel();
    }

    // 场景里的一栏整块挪进底部任务栏的浮窗：浮窗大小跟着这一栏想要的高度走（栏自己还能折叠）。有新条目时按钮闪。
    void DockSection(HudDock dock, string id, int order, string tag, RectTransform sec, Transform content)
    {
        StylePopupSection(sec);
        HudDock.Entry e = dock.Add(id, order, () => id, () => SectionSize(sec), popupTag: tag, interactable: true);
        sec.SetParent(e.popup.Body, false);
        sec.anchorMin = sec.anchorMax = sec.pivot = new Vector2(0f, 1f);
        sec.anchoredPosition = Vector2.zero;
        if (content != null) _logWatch.Add(new LogWatch { entry = e, content = content, count = content.childCount });
    }

    Vector2 SectionSize(RectTransform sec)
    {
        float h = LayoutUtility.GetPreferredHeight(sec);
        if (h < 60f) h = Mathf.Max(sec.rect.height, 160f);
        sec.sizeDelta = new Vector2(drawerWidth, h);
        return new Vector2(drawerWidth, h);
    }

    // 浮窗里的栏：深色底（去掉圆角），标题栏透明，原来的标题字藏起来（浮窗左上角已经有英文标签），折叠箭头淡绿。
    static void StylePopupSection(RectTransform sec)
    {
        if (sec == null) return;
        Image bg = sec.GetComponent<Image>();
        if (bg != null) { bg.sprite = null; bg.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.6f); }
        CollapsibleSection cs = sec.GetComponent<CollapsibleSection>();
        if (cs == null || cs.headerButton == null) return;
        Image hb = cs.headerButton.GetComponent<Image>();
        if (hb != null) { hb.sprite = null; hb.color = Color.clear; } // 透明，但还能点
        foreach (TMP_Text t in cs.headerButton.GetComponentsInChildren<TMP_Text>(true))
            t.color = t == cs.toggleIcon ? UiStyle.Green : Color.clear;
    }

    // 幸存者列表（NpcListPanel 运行时生成的按钮和面板）：面板挪进底部任务栏的浮窗，原来的按钮藏起来。
    void DockCrew()
    {
        GameObject btn = GameObject.Find("NpcListBtn");
        if (btn == null) return;
        Transform panel = btn.transform.parent != null ? btn.transform.parent.Find("NpcListPanel") : null;
        Button ob = btn.GetComponent<Button>();
        if (panel == null || ob == null) return;
        HudDock.Entry e = HudDock.Ensure().Add("crew", 20, CrewLabel, () => new Vector2(180f, 290f),
            onToggle: open => ob.onClick.Invoke(),   // 打开 / 收起都按一下原来的按钮（它负责刷新名单、显示 / 隐藏面板）
            popupTag: "crew", interactable: true);
        RectTransform prt = (RectTransform)panel;
        prt.SetParent(e.popup.Body, false);
        prt.anchorMin = Vector2.zero;
        prt.anchorMax = Vector2.one;
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.offsetMin = new Vector2(4f, 4f);
        prt.offsetMax = new Vector2(-4f, -(UiStyle.TagH + 6f));
        Image pimg = panel.GetComponent<Image>();
        if (pimg != null) pimg.color = Color.clear;   // 底色交给浮窗
        btn.SetActive(false);
    }

    static string CrewLabel()
    {
        WorldState w = WorldManager.Instance != null ? WorldManager.Instance.world : null;
        int k = 0;
        if (w != null) foreach (NpcData n in w.npcs) if (n != null && !n.IsDead) k++;
        return "crew : " + k;
    }

    // ============ 左上角：事件 / 日志抽屉（旧，已不用：事件 / 日志挪到了底部任务栏）============

    void BuildLogDrawer(Transform root)
    {
        RectTransform events = null, logs = null;
        if (EventLogManager.Instance != null)
            events = SectionOf(EventLogManager.Instance.scrollRect != null ? (Component)EventLogManager.Instance.scrollRect : EventLogManager.Instance.contentParent);
        if (LogManager.Instance != null)
            logs = SectionOf(LogManager.Instance.scrollRect != null ? (Component)LogManager.Instance.scrollRect : LogManager.Instance.contentParent);
        if (events == null && logs == null)
        {
            Debug.LogWarning("[HudLayout] 没找到事件栏 / 日志栏，左上角抽屉不创建。");
            return;
        }

        // 抽屉本体：宽度固定，高度跟着里面的栏走（栏自己还能单独折叠）
        _drawer = NewRect("HudLogDrawer", root);
        _drawer.anchorMin = _drawer.anchorMax = _drawer.pivot = new Vector2(0f, 1f);
        _drawer.sizeDelta = new Vector2(drawerWidth, 0f);
        Image drawerImg = _drawer.gameObject.AddComponent<Image>();
        drawerImg.color = Color.clear;          // 透明：事件、日志各自是一个框
        drawerImg.raycastTarget = false;        // 两个框中间的空隙不挡地图
        VerticalLayoutGroup v = _drawer.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(0, 0, 0, 0);
        v.spacing = 10f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        ContentSizeFitter fit = _drawer.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (events != null) events.SetParent(_drawer, false);
        if (logs != null) logs.SetParent(_drawer, false);

        StyleSection(events, "event_log");
        StyleSection(logs, "sys_log");
        if (EventLogManager.Instance != null) EventLogManager.Instance.eventColor = new Color(1f, 0.6f, 0.56f); // 事件 = 异常：淡红
        if (LogManager.Instance != null) LogManager.Instance.nameColor = UiStyle.Green;                       // NPC 名字：淡绿

        BuildDrawerTab();
        AttachNpcList();

        _drawerSlider = _drawer.gameObject.AddComponent<UiSlider>();
        _drawerOpen = drawerOpenOnStart;
        _drawer.anchoredPosition = DrawerPos(_drawerOpen);
        RefreshTexts();

        HideLegacyDialogPanel();
    }

    // 抽屉右侧的小把手：箭头 + 竖排"记录"。
    void BuildDrawerTab()
    {
        RectTransform tab = NewRect("Tab", _drawer);
        tab.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        tab.anchorMin = tab.anchorMax = new Vector2(1f, 1f);
        tab.pivot = new Vector2(0f, 1f);
        tab.anchoredPosition = Vector2.zero;
        tab.sizeDelta = new Vector2(TabWidth, TabHeight);
        Image img = tab.gameObject.AddComponent<Image>();
        img.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.95f);
        UiStyle.Frame(tab, new Color(UiStyle.Green.r, UiStyle.Green.g, UiStyle.Green.b, 0.7f));
        Button b = tab.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(ToggleDrawer);

        TextMeshProUGUI arrow = NewText(tab, "Arrow", 15f);
        arrow.text = "▶";
        arrow.color = UiStyle.Green;
        _tabArrow = arrow.rectTransform;
        _tabArrow.anchorMin = new Vector2(0f, 1f);
        _tabArrow.anchorMax = new Vector2(1f, 1f);
        _tabArrow.pivot = new Vector2(0.5f, 0.5f);
        _tabArrow.sizeDelta = new Vector2(0f, 26f);
        _tabArrow.anchoredPosition = new Vector2(0f, -17f);

        TextMeshProUGUI label = NewText(tab, "Label", 15f);
        label.color = UiStyle.Green;
        Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 4f), new Vector2(0f, -30f));
        _tabLabel = label;
    }

    // 幸存者列表（NpcListPanel 运行时生成的按钮和面板）挂到抽屉把手右边，跟着抽屉一起滑。
    void AttachNpcList()
    {
        GameObject btn = GameObject.Find("NpcListBtn");
        if (btn == null) return;
        RectTransform btnRt = btn.transform as RectTransform;
        Transform panel = btn.transform.parent != null ? btn.transform.parent.Find("NpcListPanel") : null;
        PlaceBesideTab(btnRt, new Vector2(TabWidth + 8f, 0f));
        if (panel != null) PlaceBesideTab(panel as RectTransform, new Vector2(TabWidth + 8f, -(btnRt.sizeDelta.y + 6f)));
    }

    void PlaceBesideTab(RectTransform rt, Vector2 pos)
    {
        if (rt == null) return;
        rt.SetParent(_drawer, false);
        LayoutElement le = rt.GetComponent<LayoutElement>();
        if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
    }

    public void ToggleDrawer() { SetDrawer(!_drawerOpen); }

    // 左边那一列（资源栏，ResourceHud）从哪里开始往下排（离画布顶边的距离）：
    // 事件 / 日志抽屉展开时贴在它下沿下面；收起时排在把手、幸存者列表下面。
    public float LeftColumnTop()
    {
        if (_drawer == null) return margin;
        if (_drawerOpen) return margin + _drawer.rect.height + 10f;
        float bottom = TabHeight;
        foreach (Transform c in _drawer)
        {
            RectTransform rt = c as RectTransform;
            LayoutElement le = rt != null ? rt.GetComponent<LayoutElement>() : null;
            if (rt == null || le == null || !le.ignoreLayout || !rt.gameObject.activeSelf) continue;
            bottom = Mathf.Max(bottom, -rt.anchoredPosition.y + rt.rect.height);
        }
        return margin + bottom + 10f;
    }

    public float LeftMargin => margin;

    public void SetDrawer(bool open)
    {
        if (_drawer == null) return;
        _drawerOpen = open;
        _drawerSlider.SlideTo(DrawerPos(open));
        RefreshTexts();
    }

    // 展开：贴左上角；收起：整个抽屉移到屏幕左边外面，只露出把手。
    Vector2 DrawerPos(bool open)
    {
        return open ? new Vector2(margin, -margin) : new Vector2(-drawerWidth, -margin);
    }

    void RefreshTexts()
    {
        if (_tabLabel != null) _tabLabel.text = L("hud_drawer_tab");
        // 展开时箭头朝左（点一下收起），收起时朝右（点一下展开）
        if (_tabArrow != null) _tabArrow.localEulerAngles = new Vector3(0f, 0f, _drawerOpen ? 180f : 0f);
    }

    // 旧的整块对话面板（事件、日志已经挪走，聊天栏已隐藏）只剩空壳：设成透明、不挡点击。
    // 面板上挂着 ChatManager / EventLogManager / LogManager，所以不 SetActive(false)，只是看不见。
    void HideLegacyDialogPanel()
    {
        if (ChatManager.Instance != null && !ChatManager.Instance.hideLegacyChat) return; // 还在用旧聊天栏：保留
        GameObject panel = EventLogManager.Instance != null ? EventLogManager.Instance.gameObject : null;
        if (panel == null || panel.GetComponent<Canvas>() != null) return;
        if (_drawer != null && _drawer.IsChildOf(panel.transform)) return;
        CanvasGroup g = panel.GetComponent<CanvasGroup>();
        if (g == null) g = panel.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.blocksRaycasts = false;
        g.interactable = false;
    }

    // 事件栏 / 日志栏换成识别框样式：深色底（去掉圆角）+ 淡绿细边；原来的标题字藏起来，
    // 换成框左上角的淡绿标签（文字照抄标题，切换语言也跟着变）；标题栏本身透明，只留右边的箭头和点击折叠。
    // 场景里的物体只改颜色，不改结构；新加的边框 / 标签不参与排版、不挡点击。
    void StyleSection(RectTransform sec, string fallbackTitle)
    {
        if (sec == null) return;
        Image bg = sec.GetComponent<Image>();
        if (bg != null) { bg.sprite = null; bg.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.82f); }

        TMP_Text title = null;
        CollapsibleSection cs = sec.GetComponent<CollapsibleSection>();
        if (cs != null && cs.headerButton != null)
        {
            Image hb = cs.headerButton.GetComponent<Image>();
            if (hb != null) { hb.sprite = null; hb.color = Color.clear; } // 透明，但还能点
            foreach (TMP_Text t in cs.headerButton.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t == cs.toggleIcon) { t.color = UiStyle.Green; continue; }
                if (title == null) title = t;
                t.color = Color.clear;                                     // 原标题藏起来（文字还在，用来同步）
            }
        }

        Image frame = UiStyle.Frame(sec, new Color(UiStyle.Green.r, UiStyle.Green.g, UiStyle.Green.b, 0.75f), 1.2f);
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        frame.transform.SetAsLastSibling();

        TMP_Text tag = UiStyle.Tag(sec, title != null ? title.text : fallbackTitle, UiStyle.Green);
        RectTransform tagRt = (RectTransform)tag.transform.parent;
        tagRt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        tagRt.SetAsLastSibling();
        if (title != null) { _titleSrc.Add(title); _titleTag.Add(tag); }
    }

    // 标题文字变了（切换语言）就更新标签。
    void Update()
    {
        // 事件 / 日志有新条目、浮窗又关着：任务栏按钮闪
        foreach (LogWatch lw in _logWatch)
        {
            if (lw.content == null) continue;
            int n = lw.content.childCount;
            if (n > lw.count && !lw.entry.IsOpen) lw.entry.blink = true;
            lw.count = n;
        }
        for (int i = 0; i < _titleSrc.Count; i++)
            if (_titleSrc[i] != null && _titleTag[i] != null && !string.IsNullOrEmpty(_titleSrc[i].text))
                UiStyle.SetTag(_titleTag[i], _titleSrc[i].text, UiStyle.Green);
    }

    // 从栏里的某个物体往上找，第一个挂了折叠控制器（CollapsibleSection）的就是这一栏。
    static RectTransform SectionOf(Component inside)
    {
        if (inside == null) return null;
        Transform t = inside.transform;
        while (t != null)
        {
            if (t.GetComponent<CollapsibleSection>() != null) return t as RectTransform;
            t = t.parent;
        }
        return null;
    }

    // ============ 右下角：建造按钮 ============

    // 原来的建造按钮藏起来（看不见、点不到，但组件还在：B 键照样能开关蓝图规划），换成底部任务栏最右边的 blueprint。
    void PlaceBuildButton()
    {
        BuildModeToggle toggle = FindFirstObjectByType<BuildModeToggle>(FindObjectsInactive.Include);
        if (toggle == null) return;
        CanvasGroup g = toggle.GetComponent<CanvasGroup>();
        if (g == null) g = toggle.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.blocksRaycasts = false;
        g.interactable = false;
        HudDock dock = HudDock.Ensure();
        dock.Add("build", 60, () => BlueprintDesigner.IsOpenNow ? "blueprint : on  [B]" : "blueprint  [B]",
                 onClick: toggle.OnClick, showInBuildMode: true);
        BuildMenuPos = new Vector2(-dock.rightMargin, dock.bottomMargin + 22f + 10f); // 建造菜单停在任务栏上面
    }

    // ============ 天数 ============

    void BuildDayCounter(Transform root)
    {
        // 透明底 + 电子表风格的段码数字（淡绿色、淡淡发光），下面一行小字 DAY（见 SegmentDisplay.cs）
        // 位置：屏幕上方正中间（天气浮窗在右上角，见 WeatherPanel）
        RectTransform frame = NewRect("HudDay", root);
        frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 1f);
        frame.pivot = new Vector2(0.5f, 1f);
        frame.anchoredPosition = new Vector2(0f, dayOffset.y);
        frame.sizeDelta = daySize;

        RectTransform digits = NewRect("Day", frame);
        Stretch(digits, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        RawImage digitImage = digits.gameObject.AddComponent<RawImage>();
        digitImage.raycastTarget = false;
        digitImage.color = Color.clear; // 第一次画好之前别闪白块
        SegmentText seg = digits.gameObject.AddComponent<SegmentText>();
        seg.subText = "DAY";

        HudDayCounter counter = frame.gameObject.AddComponent<HudDayCounter>();
        counter.segments = seg;

        // 天气改成天数下面常驻的天气浮窗（WeatherPanel），这里不再放天气文字条

        // 顶部中间的状态卡区域往下让一让，别被天数挡住
        if (StatusPanelManager.Instance != null)
        {
            RectTransform sp = StatusPanelManager.Instance.transform as RectTransform;
            if (sp != null && sp.anchorMin.y > 0.99f && sp.anchorMin.x > 0.3f && sp.anchorMin.x < 0.7f)
            {
                float y = -(-dayOffset.y + daySize.y + 6f);
                if (sp.anchoredPosition.y > y) sp.anchoredPosition = new Vector2(sp.anchoredPosition.x, y);
            }
        }
    }

    // ============ 工具 ============

    // 主界面 Canvas = 事件栏 / 日志栏 / 状态卡所在的那个。
    static Canvas FindHudCanvas()
    {
        Component anchor = null;
        if (EventLogManager.Instance != null) anchor = EventLogManager.Instance;
        else if (LogManager.Instance != null) anchor = LogManager.Instance;
        else if (StatusPanelManager.Instance != null) anchor = StatusPanelManager.Instance;
        Canvas c = anchor != null ? anchor.GetComponentInParent<Canvas>() : null;
        return c != null ? c.rootCanvas : null;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    TextMeshProUGUI NewText(Transform parent, string name, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
}

// 顶部的天数：world.day 变了就换数字，并"跳"一下提醒玩家新的一天到了。
public class HudDayCounter : MonoBehaviour
{
    public TMP_Text label;
    public SegmentText segments; // 有它就用电子表数字，没有就用 label
    int _shown = -1;
    float _pulse;

    void Update()
    {
        if ((label == null && segments == null) || WorldManager.Instance == null || WorldManager.Instance.world == null) return;
        int day = WorldManager.Instance.world.day;
        if (day != _shown)
        {
            if (_shown >= 0) _pulse = 1f; // 开局第一次显示不跳
            _shown = day;
            if (segments != null) segments.SetText(day.ToString());
            else label.text = day.ToString();
        }
        if (_pulse > 0f)
        {
            _pulse = Mathf.Max(0f, _pulse - Time.unscaledDeltaTime / 0.45f);
            float s = 1f + 0.35f * _pulse * _pulse;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}

// 顶部的天气 + 气温：每半秒刷新；炎热 / 寒冷 / 异常气温时变色。
public class HudWeather : MonoBehaviour
{
    public TMP_Text label;
    public Image background;
    float _timer;

    void Update()
    {
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f || label == null) return;
        _timer = 0.5f;
        ClimateSystem cs = ClimateSystem.Instance;
        bool show = cs != null;
        label.enabled = show;
        if (background != null) background.enabled = show;
        if (!show) return;
        label.text = cs.HudText(LanguageGuard.IsJp);
        switch (cs.StateOf(cs.CampTemperature))
        {
            case TempState.Hot: label.color = new Color(1f, 0.62f, 0.32f); break;
            case TempState.Cold: label.color = new Color(0.55f, 0.8f, 1f); break;
            case TempState.ExtremeHot:
            case TempState.ExtremeCold: label.color = new Color(0.9f, 0.45f, 1f); break;
            default: label.color = Color.white; break;
        }
    }
}

// 让一个 UI 面板平滑地滑到指定位置（抽屉、建造菜单用）。
// 用不受暂停影响的时间：建造模式会把 timeScale 设成 0。
public class UiSlider : MonoBehaviour
{
    public float duration = 0.22f;
    Coroutine _co;

    public void SlideTo(Vector2 target, Action done = null)
    {
        RectTransform rt = (RectTransform)transform;
        if (_co != null) { StopCoroutine(_co); _co = null; }
        if (!isActiveAndEnabled || duration <= 0f)
        {
            rt.anchoredPosition = target;
            if (done != null) done();
            return;
        }
        _co = StartCoroutine(Run(rt, rt.anchoredPosition, target, done));
    }

    IEnumerator Run(RectTransform rt, Vector2 from, Vector2 to, Action done)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            rt.anchoredPosition = from + (to - from) * k;
            yield return null;
        }
        rt.anchoredPosition = to;
        _co = null;
        if (done != null) done();
    }
}

```

---

## HudDock.cs
路径：`Assets/Scripts/HudDock.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 底部任务栏（右下角一排标签按钮，风格统一成任务栏的样子：淡绿底色 + 等宽英文字）：
//   从左到右：crew | logs | events | goals | build（各模块自己 Add 进来，按 order 排）。
//   · 点按钮：在这一排上面弹出它的浮窗（UiPopup，线从按钮伸到浮窗左上角 → 上沿 → 往下展开），再点一下收起。
//   · 同时打开好几个浮窗时不互相遮挡：从屏幕右边开始往左并排；一行放不下就在上面再起一行（并列）。
//   · build 按钮没有浮窗：点了进入 / 退出建造模式。建造模式下只留 build 按钮，其它按钮和浮窗都收起来。
//   · 模块有新东西（新事件、新日志、目标完成）可以把 blink 设成 true：按钮黄绿交替闪，打开浮窗就停。
// 用法：HudDock.Ensure().Add("goals", 50, () => "goals : 2", () => 内容大小, onToggle: open => {...}, popupTag: "objectives");
// ============================================================================
public class HudDock : MonoBehaviour
{
    public static HudDock Instance { get; private set; }

    public float rightMargin = 16f;
    public float bottomMargin = 16f;
    public float buttonGap = 8f;
    public float popupGap = 12f;      // 并排的浮窗之间
    public float popupLift = 14f;     // 浮窗下沿离按钮这一排多高

    const float BtnFont = 15f;
    static readonly Color Green = UiStyle.Green;

    public class Entry
    {
        public string id;
        public int order;                 // 从左到右排的顺序（越大越靠右）
        public Func<string> label;        // 按钮上的字
        public Func<Vector2> measure;     // 浮窗内容大小；null = 没有浮窗
        public Action onClick;            // 没有浮窗的按钮：点了做什么
        public Action<bool> onToggle;     // 浮窗打开（true）/ 收起（false）时
        public bool showInBuildMode;
        public bool blink;                // 有新东西：按钮黄绿交替闪
        public UiPopup popup;
        public RectTransform btn;
        public TMP_Text text;
        public Image fill;
        public bool IsOpen => popup != null && popup.IsOpen;
    }

    readonly List<Entry> _entries = new List<Entry>();
    RectTransform _canvasRt;
    float _blinkT, _labelTimer;

    public static HudDock Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("HudDock").AddComponent<HudDock>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        GameObject cgo = new GameObject("HudDockCanvas");
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60; // 悬停信息框（70）在它上面
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        _canvasRt = (RectTransform)cgo.transform;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public Entry Add(string id, int order, Func<string> label, Func<Vector2> measure = null, Action onClick = null,
                     Action<bool> onToggle = null, string popupTag = null, bool interactable = false, bool showInBuildMode = false)
    {
        Entry e = new Entry
        {
            id = id, order = order, label = label, measure = measure, onClick = onClick, onToggle = onToggle,
            showInBuildMode = showInBuildMode,
        };
        GameObject b = new GameObject("Dock_" + id, typeof(RectTransform));
        b.transform.SetParent(_canvasRt, false);
        e.btn = (RectTransform)b.transform;
        e.btn.anchorMin = e.btn.anchorMax = e.btn.pivot = new Vector2(1f, 0f);
        e.text = UiStyle.Tag(e.btn, id, Green, BtnFont);
        e.fill = e.text.transform.parent.GetComponent<Image>();
        e.fill.raycastTarget = true;
        Button button = e.fill.gameObject.AddComponent<Button>();
        button.targetGraphic = e.fill;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => Press(e));
        if (measure != null)
        {
            e.popup = UiPopup.Create("DockPopup_" + id, 65);
            e.popup.transform.SetParent(transform, false);
            e.popup.SetTag(popupTag ?? id);
            e.popup.Interactable = interactable;
            e.popup.KeepTether = false;   // 并排之后线会穿过别的浮窗：打开完就收掉
        }
        _entries.Add(e);
        _entries.Sort((x, y) => x.order.CompareTo(y.order));
        RefreshLabel(e);
        return e;
    }

    void Press(Entry e)
    {
        if (e.popup == null) { e.onClick?.Invoke(); RefreshLabel(e); return; }
        if (e.IsOpen) Close(e);
        else Open(e);
    }

    public void Open(Entry e)
    {
        if (e == null || e.popup == null || e.IsOpen) return;
        e.blink = false;
        e.onToggle?.Invoke(true);
        Dictionary<Entry, Vector2> tl = LayoutPopups(e);
        foreach (KeyValuePair<Entry, Vector2> kv in tl)
        {
            Vector2 size = kv.Key.measure();
            if (kv.Key == e) kv.Key.popup.OpenCanvas(ButtonTopLeft(e), kv.Value, size);
            else { kv.Key.popup.Resize(size); kv.Key.popup.PlaceCanvas(kv.Value); }
        }
        RefreshLabel(e);
    }

    public void Close(Entry e)
    {
        if (e == null || !e.IsOpen) return;
        e.popup.Close();
        e.onToggle?.Invoke(false);
        RefreshLabel(e);
    }

    void Update()
    {
        bool build = BuildManager.Instance != null && BuildManager.Instance.IsBuildMode;

        // 按钮从右往左排；建造模式下只留 build
        float x = -rightMargin;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry e = _entries[i];
            bool show = !build || e.showInBuildMode;
            if (e.btn.gameObject.activeSelf != show) e.btn.gameObject.SetActive(show);
            if (!show) { if (e.IsOpen) Close(e); continue; }
            e.btn.anchoredPosition = new Vector2(x, bottomMargin);
            x -= e.btn.sizeDelta.x + buttonGap;
        }

        _labelTimer -= Time.unscaledDeltaTime;
        if (_labelTimer <= 0f)
        {
            _labelTimer = 0.25f;
            foreach (Entry e in _entries) RefreshLabel(e);
        }

        // 有新东西：黄绿交替闪
        _blinkT += Time.unscaledDeltaTime;
        bool on = Mathf.Repeat(_blinkT, 1f) < 0.5f;
        foreach (Entry e in _entries)
        {
            Color c = e.blink && !e.IsOpen && on ? UiStyle.Yellow : Green;
            if (e.fill.color != c) e.fill.color = c;
        }

        // 打开着的浮窗：内容大小会变，每帧重新并排一次
        bool any = false;
        foreach (Entry e in _entries) if (e.IsOpen) { any = true; break; }
        if (!any) return;
        foreach (KeyValuePair<Entry, Vector2> kv in LayoutPopups(null))
        {
            kv.Key.popup.Resize(kv.Key.measure());
            kv.Key.popup.PlaceCanvas(kv.Value);
        }
    }

    // 打开着的浮窗（加上正要打开的 opening）从右往左并排，一行放不下就往上再起一行。返回每个浮窗的左上角（画布坐标）。
    Dictionary<Entry, Vector2> LayoutPopups(Entry opening)
    {
        Dictionary<Entry, Vector2> result = new Dictionary<Entry, Vector2>();
        float w = _canvasRt.rect.width;
        float right = w - rightMargin;
        float bottom = bottomMargin + ButtonHeight() + popupLift;
        float rowH = 0f;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry e = _entries[i];
            if (e.popup == null || (!e.IsOpen && e != opening)) continue;
            Vector2 s = e.measure();
            if (right - s.x < 16f && rowH > 0f)
            {
                bottom += rowH + popupGap;
                right = w - rightMargin;
                rowH = 0f;
            }
            result[e] = new Vector2(right - s.x, bottom + s.y);
            right -= s.x + popupGap;
            rowH = Mathf.Max(rowH, s.y);
        }
        return result;
    }

    // 给别的东西（建筑完成提示）用：在 [xMin, xMax] 这一段（画布坐标），任务栏按钮和打开着的浮窗上面从多高开始是空的。
    public float FreeTop(float xMin, float xMax)
    {
        float top = bottomMargin + ButtonHeight() + popupLift;
        foreach (Entry e in _entries)
        {
            if (!e.IsOpen) continue;
            Vector2 tl = e.popup.Window.anchoredPosition;
            Vector2 s = e.popup.Size;
            if (tl.x + s.x < xMin || tl.x > xMax) continue;
            top = Mathf.Max(top, tl.y + popupGap);
        }
        return top;
    }

    float ButtonHeight()
    {
        foreach (Entry e in _entries) return e.btn.sizeDelta.y;
        return BtnFont + 7f;
    }

    // 按钮左上角（画布坐标，左下角为原点）。
    Vector2 ButtonTopLeft(Entry e)
    {
        float w = _canvasRt.rect.width;
        Vector2 p = e.btn.anchoredPosition;
        return new Vector2(w + p.x - e.btn.sizeDelta.x, p.y + e.btn.sizeDelta.y);
    }

    void RefreshLabel(Entry e)
    {
        string text = e.label != null ? e.label() : e.id;
        if (e.popup != null) text += e.IsOpen ? "  [-]" : "  [+]";
        UiStyle.SetTag(e.text, text, e.fill.color);
        RectTransform tag = (RectTransform)e.text.transform.parent;
        if (tag.sizeDelta.x < 14f) UiStyle.FitTag(e.text);
        e.btn.sizeDelta = tag.sizeDelta;
    }
}

```

---

## HudToasts.cs
路径：`Assets/Scripts/HudToasts.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 任务汇报（右上角，天气浮窗下面，右边和天气浮窗对齐）：
//   · 一座建筑建成（ConstructionManager.OnSiteBuilt）→「build : done」+「雨水收集器 建成了 / 施工：田中、铃木」
//   · 营地目标完成（CampGoals.OnGoalDone）→「objective : done」+「目标完成：将营地用围墙围起来 / 负责人：……」
//   动画和 NPC 详细信息的锁定框一样：四个发光的角从中间往外展开到框的四个角；
//   背景板（深色底 + 淡绿细框）始终正好是四个角围出来的那一块——角伸到哪里，背景板就到哪里，里面的字也只露出这一块。
//   显示 showSeconds 秒后倒着播一遍：四个角往中间收回，背景板跟着一起缩小，缩到中间就消失。
//   最新的汇报永远在最上面，旧的往下滑（向下滚动）；每条都完整地放完自己的时间和收回动画，
//   来了新的也不会让旧的提前结束。
// 由 HudLayout.Start 调 Ensure() 创建。
// ============================================================================
public class HudToasts : MonoBehaviour
{
    public static HudToasts Instance { get; private set; }

    public float showSeconds = 6f;     // 完全展开后停留多久
    public float expandTime = 0.22f;   // 展开 / 收回各用多久
    public float width = 300f;
    public float topGap = 8f;          // 和天气浮窗之间
    public float gap = 8f;             // 汇报之间
    public float slideSpeed = 12f;     // 往下滑的快慢（越大越快）

    static readonly Color Green = UiStyle.Green;

    class Toast
    {
        public RectTransform root, bg, content;
        public RectTransform[] corners = new RectTransform[4];
        public Vector2 size;
        public float age;
        public float y = float.NaN;    // 现在的中心高度（画布坐标），往目标位置滑
    }

    RectTransform _canvasRt;
    readonly List<Toast> _toasts = new List<Toast>();   // 新的在前

    public static HudToasts Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("HudToasts").AddComponent<HudToasts>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        GameObject cgo = new GameObject("HudToastCanvas");
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 72;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasRt = (RectTransform)cgo.transform;
        ConstructionManager.OnSiteBuilt += OnBuilt;
        CampGoals.OnGoalDone += OnGoalDone;
    }

    void OnDestroy()
    {
        ConstructionManager.OnSiteBuilt -= OnBuilt;
        CampGoals.OnGoalDone -= OnGoalDone;
        if (Instance == this) Instance = null;
    }

    void OnBuilt(string site, List<string> crew)
    {
        string sub = crew != null && crew.Count > 0 ? LF("toast_crew", string.Join(LanguageGuard.Pick("、", "・"), crew)) : null;
        Show("build : done", LF("toast_built", site), sub);
    }

    void OnGoalDone(CampGoals.Goal g)
    {
        if (g == null) return;
        List<string> owners = CampGoals.Owners(g);
        string sub = owners == null ? LF("taskpanel_owner", L("taskpanel_owner_ai"))
                   : owners.Count > 0 ? LF("taskpanel_owner", string.Join(LanguageGuard.Pick("、", "・"), owners)) : null;
        Show("objective : done", LF("toast_goal_done", CampGoals.Text(g)), sub);
    }

    public void Show(string tag, string title, string sub)
    {
        Toast t = new Toast();
        t.root = NewRect("Toast", _canvasRt);
        t.root.anchorMin = t.root.anchorMax = Vector2.zero;            // 画布左下角为原点
        t.root.pivot = new Vector2(0.5f, 0.5f);

        // 背景板：大小跟着四个角走；RectMask2D 让里面的内容只露出背景板这一块
        t.bg = NewRect("Bg", t.root);
        t.bg.anchorMin = t.bg.anchorMax = t.bg.pivot = new Vector2(0.5f, 0.5f);
        Image bgImg = t.bg.gameObject.AddComponent<Image>();
        bgImg.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.9f);
        bgImg.raycastTarget = false;
        t.bg.gameObject.AddComponent<RectMask2D>();
        UiStyle.Frame(t.bg, new Color(Green.r, Green.g, Green.b, 0.55f));

        // 内容：固定成完整大小、居中，被背景板裁着（背景板从中间长大，字也从中间往外露出来）
        t.content = NewRect("Content", t.bg);
        t.content.anchorMin = t.content.anchorMax = t.content.pivot = new Vector2(0.5f, 0.5f);
        TMP_Text tagText = UiStyle.Tag(t.content, tag, Green);
        TextMeshProUGUI text = NewText(t.content, 15f);
        text.text = title + (string.IsNullOrEmpty(sub) ? "" : "\n<size=85%><color=#9DB3A4>" + sub + "</color></size>");
        float tw = width - 24f;
        float h = Mathf.Ceil(text.GetPreferredValues(text.text, tw, 0f).y);
        if (h < 18f) h = string.IsNullOrEmpty(sub) ? 20f : 38f;
        RectTransform tr = text.rectTransform;
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(12f, -(UiStyle.TagH + 6f));
        tr.sizeDelta = new Vector2(tw, h);
        UiStyle.FitTag(tagText);

        t.size = new Vector2(width, UiStyle.TagH + 6f + h + 12f);
        t.root.sizeDelta = t.size;
        t.content.sizeDelta = t.size;

        // 四个发光的角（和 NPC 锁定框同一张贴图）：轴心 = 角的拐点，翻转出另外三个角
        Texture2D tex = HoverInfo.SharedCornerTexture();
        Vector2[] flips = { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) }; // 左上 / 右上 / 左下 / 右下
        for (int i = 0; i < 4; i++)
        {
            RectTransform c = NewRect("Corner" + i, t.root);
            c.anchorMin = c.anchorMax = new Vector2(0.5f, 0.5f);
            c.sizeDelta = new Vector2(HoverInfo.CornerSize, HoverInfo.CornerSize);
            c.pivot = new Vector2(HoverInfo.CornerPad / HoverInfo.CornerSize, 1f - HoverInfo.CornerPad / HoverInfo.CornerSize);
            c.localScale = new Vector3(flips[i].x, flips[i].y, 1f);
            RawImage img = c.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.color = Green;
            img.raycastTarget = false;
            t.corners[i] = c;
        }

        _toasts.Insert(0, t);   // 最新的放最上面；旧的不提前结束，只是往下滑
        Animate(t, 0f);
        Restack(0f);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float life = expandTime * 2f + showSeconds;
        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            Toast t = _toasts[i];
            t.age += dt;
            if (t.root == null || t.age >= life)
            {
                if (t.root != null) Destroy(t.root.gameObject);
                _toasts.RemoveAt(i);
                continue;
            }
            Animate(t, t.age);
        }
        Restack(dt);
    }

    // 展开程度 e（0 = 缩在中间，1 = 完全展开）：先展开（缓出），停留，再倒着播回去。
    float Expand(float age)
    {
        float k = Mathf.Max(0.0001f, expandTime);
        if (age < k) return EaseOut(age / k);
        if (age < k + showSeconds) return 1f;
        return EaseOut(1f - (age - k - showSeconds) / k);   // 倒着播：角往中间收
    }

    // 四个角和背景板一起：角伸到哪里，背景板就到哪里。
    void Animate(Toast t, float age)
    {
        float e = Expand(age);
        Vector2 half = t.size * 0.5f * e;
        t.corners[0].anchoredPosition = new Vector2(-half.x, half.y);
        t.corners[1].anchoredPosition = new Vector2(half.x, half.y);
        t.corners[2].anchoredPosition = new Vector2(-half.x, -half.y);
        t.corners[3].anchoredPosition = new Vector2(half.x, -half.y);
        t.bg.sizeDelta = half * 2f;
        bool visible = e > 0.01f;
        if (t.bg.gameObject.activeSelf != visible) t.bg.gameObject.SetActive(visible);
        foreach (RectTransform c in t.corners) if (c.gameObject.activeSelf != visible) c.gameObject.SetActive(visible);
    }

    // 从上往下排：最新的在最上面（贴着天气浮窗下沿），旧的依次往下；位置变了就平滑地滑过去（向下滚动）。
    // 一条汇报收回消失之前一直占着自己的位置，消失后下面的再往上补。
    void Restack(float dt)
    {
        if (_toasts.Count == 0 || _canvasRt == null) return;
        Vector2 cs = _canvasRt.rect.size;
        float xMax = cs.x - WeatherPanel.RightMargin;
        float top = cs.y - WeatherPanel.BottomFromTop - topGap;
        float k = dt > 0f ? 1f - Mathf.Exp(-slideSpeed * dt) : 1f;
        foreach (Toast t in _toasts)
        {
            if (t.root == null) continue;
            float target = top - t.size.y * 0.5f;
            t.y = float.IsNaN(t.y) ? target : Mathf.Lerp(t.y, target, k);
            t.root.anchoredPosition = new Vector2(xMax - width * 0.5f, t.y);
            top -= t.size.y + gap;
        }
    }

    static TextMeshProUGUI NewText(Transform parent, float size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = GameFonts.Find();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = UiStyle.TextMain;
        t.richText = true;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] args) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, args) : key;
}

```

---

## ResourceHud.cs
路径：`Assets/Scripts/ResourceHud.cs`

```csharp
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 资源栏（运行时生成，不用改场景）：
//   · 屏幕左边、事件 / 日志栏下面，由上到下：电力 | 净化水 | 木材 | 石头 | 矿石。
//     每一个 = 圆形格子刻度环（ArcGauge：24 个一样大的小方格，从正上方顺时针亮起）+ 环正中间的符号图标。
//     不写字、不显示数字，看符号认（闪电 / 水滴 / 树 / 石头 / 晶体，代码画的发光图标）。所有环一样大。
//     刻度环 = 进度：电力 = 储电 / 电池容量；净化水 = 够喝的时间 / 参谋"偏低线"的 2 倍；材料 = 数量 / MatFull。
//     这一列跟着日志抽屉走：抽屉展开时贴在它下沿下面，收起时往上挪（HudLayout.LeftColumnTop）；不会超出屏幕下沿。
//   · 点任意一个资源图标：在右边弹出一个大框，所有资源的详细数据都在里面（再点一下收起）。
//     打开动画和 NPC 对话窗口一样（UiPopup）；每种资源一段，段标题是淡绿底色的英文标签（power / water / wood / stone / ore）。
//   · 顶部中间原来的「终端机」按钮先去掉了（天数现在在顶部正中，见 HudLayout）。
//   · 颜色（HudGlow）：充足 = 淡蓝；平时 = 淡绿；不足 = 淡黄 + 不规则闪烁。
//       电力：充足 = 电池八成以上、没断电、没有没接线的设备；不足 = 有设备断电，或电池快空了还在亏电。
//       净化水：充足 = 刻度环满格；不足 = 有人口渴，或只够喝参谋"紧急线"以内（默认 60 秒）。
//       材料：充足 = 满 MatFull 个；不足 = 领导定的建造项目还缺它 / 营地还没围好、石头不够修一段墙。
// 由 HudLayout 在生成天数之后调用 ResourceHud.Create。数据每半秒刷新一次（用不受暂停影响的时间）。
public class ResourceHud : MonoBehaviour
{
    public static ResourceHud Instance { get; private set; }

    const float PanelH = 64f, TermW = 92f, TopY = -8f;
    const float RingSize = 64f, IconSize = 46f, RingGap = 10f;  // 刻度环直径 / 环中间的图标 / 上下间距（所有资源一样大）
    const int MatFull = 20;                                     // 材料到这么多算刻度环满格（= 充足）
    const float DetailW = 330f;                                 // 详细数据大框的宽度
    static readonly string[] Keys = { "power", "water", ResourceInfo.WoodItem, ResourceInfo.StoneItem, ResourceInfo.OreItem };
    static readonly IconShape[] Shapes = { IconShape.Bolt, IconShape.Drop, IconShape.Tree, IconShape.Rock, IconShape.Ore };

    static readonly Color PanelBg = new Color(0.06f, 0.07f, 0.1f, 0.85f);
    static readonly Color SubColor = new Color(0.68f, 0.72f, 0.8f);

    enum IconShape { Bolt, Drop, Tree, Rock, Ore }

    class Cell
    {
        public string key;
        public HudGlow glow;
        public ArcGauge ring;   // 上层（按比例亮）
        public RectTransform rt;
    }

    class Section
    {
        public string key;
        public RectTransform head;
        public TMP_Text tag;
        public TextMeshProUGUI text;
    }

    TMP_FontAsset _font;
    RectTransform _col;
    readonly Cell[] _cells = new Cell[5];
    float _timer, _colY = -1f;

    // 详细数据大框
    UiPopup _detail;
    readonly List<Section> _sections = new List<Section>();
    float _detailTimer;

    // root = 主界面 Canvas。
    public static ResourceHud Create(Transform root, TMP_FontAsset font)
    {
        if (Instance != null || root == null) return Instance;
        RectTransform rt = NewRect("HudResources", root);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        ResourceHud hud = rt.gameObject.AddComponent<ResourceHud>();
        hud._font = font;
        hud.Build(rt, root);
        return hud;
    }

    void Awake() { if (Instance == null) Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Build(RectTransform top, Transform canvas)
    {
        // 顶部中间的「终端机」按钮先去掉了（OnTerminalClicked 留着，以后要放回来直接用）

        // 左边：电力 | 净化水 | 木材 | 石头 | 矿石（事件 / 日志栏下面，由上到下）
        _col = NewRect("HudResourceColumn", canvas);
        _col.anchorMin = _col.anchorMax = _col.pivot = new Vector2(0f, 1f);
        _col.sizeDelta = new Vector2(RingSize, Keys.Length * (RingSize + RingGap) - RingGap);
        for (int i = 0; i < Keys.Length; i++) _cells[i] = BuildCell(_col, i);
        PlaceColumn(0f);

        Refresh();
    }

    // 一个资源：圆形格子刻度环 + 环正中间的符号图标。点一下：弹出 / 收起详细数据大框。
    Cell BuildCell(RectTransform col, int i)
    {
        Cell c = new Cell { key = Keys[i] };
        c.rt = NewRect("Res_" + c.key, col);
        c.rt.anchorMin = c.rt.anchorMax = c.rt.pivot = new Vector2(0f, 1f);
        c.rt.anchoredPosition = new Vector2(0f, -i * (RingSize + RingGap));
        c.rt.sizeDelta = new Vector2(RingSize, RingSize);

        Image hit = c.rt.gameObject.AddComponent<Image>();   // 看不见，只用来接收点击
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        Button btn = c.rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        btn.transition = Selectable.Transition.None;
        RectTransform from = c.rt;
        btn.onClick.AddListener(() => ToggleDetail(from));

        c.glow = c.rt.gameObject.AddComponent<HudGlow>();
        ArcGauge back = Ring(c.rt, "RingBack");             // 刻度底：一整圈、淡
        back.SetFill(1f);
        foreach (Image s in back.Segments) c.glow.AddGraphic(s, 0.32f);
        c.ring = Ring(c.rt, "Ring");                        // 按比例亮
        c.ring.SetFill(0f);
        foreach (Image s in c.ring.Segments) c.glow.AddGraphic(s, 1f);
        RawImage icon = Icon(c.rt, RingSize * 0.5f, IconSize);
        c.glow.AddIcon(icon, GlowIcon(Shapes[i], 0), GlowIcon(Shapes[i], 1), 1f, GlowIcon(Shapes[i], 2));
        return c;
    }

    static ArcGauge Ring(RectTransform cell, string name)
    {
        RectTransform rt = NewRect(name, cell);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(RingSize, RingSize);
        ArcGauge g = rt.gameObject.AddComponent<ArcGauge>();
        g.segments = 24;
        g.thickness = 5f;
        g.gapDeg = 5f;
        g.startDeg = 90f;
        g.Build(RingSize);
        return g;
    }

    void Update()
    {
        PlaceColumn(Time.unscaledDeltaTime);
        if (_detail != null && _detail.IsOpen)
        {
            _detailTimer -= Time.unscaledDeltaTime;
            if (_detailTimer <= 0f) { _detailTimer = 0.5f; _detail.Resize(LayoutDetail()); }
        }
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = 0.5f;
        Refresh();
    }

    // 左边资源栏：贴在事件 / 日志抽屉下面（抽屉高度变了 / 收起了就平滑地挪过去），不超出屏幕下沿。
    void PlaceColumn(float dt)
    {
        if (_col == null) return;
        HudLayout hl = HudLayout.Instance;
        float target = hl != null ? hl.LeftColumnTop() : 10f;
        RectTransform canvasRt = _col.parent as RectTransform;
        if (canvasRt != null) target = Mathf.Min(target, canvasRt.rect.height - _col.sizeDelta.y - 8f);
        target = Mathf.Max(target, 10f);
        float x = hl != null ? hl.LeftMargin : 10f;
        _colY = _colY < 0f || dt <= 0f ? target : Mathf.Lerp(_colY, target, 1f - Mathf.Exp(-12f * dt));
        _col.anchoredPosition = new Vector2(x, -_colY);
    }

    Cell CellOf(string key)
    {
        foreach (Cell c in _cells) if (c != null && c.key == key) return c;
        return null;
    }

    void Refresh()
    {
        // —— 电力 ——
        Cell pc = CellOf("power");
        PowerGrid.Summary p = PowerGrid.Total();
        if (p.capacity <= 0f && p.produced <= 0f)
        {
            pc.ring.SetFill(0f);
            pc.glow.SetWarning(false);
            pc.glow.SetGood(false);
        }
        else
        {
            pc.ring.SetFill(p.capacity > 0f ? p.stored / p.capacity : 0f);
            // 电力不足：有设备被断电，或者电池快空了而且还在亏电
            float net = p.produced - p.consumed;
            bool lowPower = p.shed > 0 || (p.capacity > 0f && p.stored < p.capacity * 0.15f && net < 0f);
            pc.glow.SetWarning(lowPower);
            pc.glow.SetGood(!lowPower && p.capacity > 0f && p.stored >= p.capacity * 0.8f && p.unlinkedDevices == 0);
        }

        // —— 净化水 ——
        Cell wc = CellOf("water");
        int water = WaterWorks.StoredWater;
        float ratio = WaterRatio();
        wc.ring.SetFill(ratio);
        bool lowWater = WaterWorks.ThirstyCount > 0 || WaterWorks.DaysLeft < CampAdvisor.WaterUrgentDays;
        wc.glow.SetWarning(lowWater);
        wc.glow.SetGood(!lowWater && water > 0 && ratio >= 1f);

        // —— 材料 ——
        WorldState world = WorldManager.Instance != null ? WorldManager.Instance.world : null;
        bool needWalls = NpcIntentBrain.WallsNeeded();
        int wallCost = WallStone();
        for (int i = 2; i < _cells.Length; i++)
        {
            Cell c = _cells[i];
            int have = world != null ? ItemUseRules.GetCount(c.key, world) : 0;
            c.ring.SetFill((float)have / MatFull);
            bool warn = ProjectLack(c.key, out _) > 0 || (c.key == ResourceInfo.StoneItem && needWalls && have < wallCost);
            c.glow.SetWarning(warn);
            c.glow.SetGood(!warn && have >= MatFull);
        }
    }

    // 净化水刻度环：够喝到参谋"偏低线"的 2 倍算满格。
    static float WaterRatio()
    {
        int water = WaterWorks.StoredWater;
        float days = WaterWorks.DaysLeft;
        float full = Mathf.Max(0.01f, CampAdvisor.WaterLowDays * 2f);
        return float.IsInfinity(days) ? (water > 0 ? 1f : 0f) : Mathf.Clamp01(days / full);
    }

    // 点「终端机」：建好了就打开终端面板；没建 / 施工中就告诉玩家怎么办。
    void OnTerminalClicked()
    {
        TerminalController t = TerminalController.Instance;
        string msg = null;
        if (t == null)
            msg = LanguageGuard.Pick("还没有 AI终端机：点右下角「建造」→「基础」→「AI终端机」，放下后退出建造模式，NPC 会去施工。",
                                     "AI端末がまだない：右下の「建築」→「基礎」→「AI端末」を置き、建築モードを出るとNPCが建てに行く。");
        else if (!t.isBuilt)
            msg = LanguageGuard.Pick("AI终端机还在施工，等 NPC 建好再打开。", "AI端末はまだ建設中。NPCが建て終わるまで待とう。");
        else if (TerminalPanelUI.Instance != null) TerminalPanelUI.Instance.Open();
        else msg = LanguageGuard.Pick("场景里没有终端面板（TerminalPanelUI），打不开。", "シーンに端末パネル（TerminalPanelUI）がない。");
        if (msg != null && EventLogManager.Instance != null && WorldManager.Instance != null)
            EventLogManager.Instance.AddEvent(WorldManager.Instance.world.day, msg);
    }

    // ============ 详细数据大框（点任意资源图标）============

    void ToggleDetail(RectTransform from)
    {
        if (_detail != null && _detail.IsOpen) { _detail.Close(); return; }
        if (_detail == null) BuildDetail();
        Vector2 size = LayoutDetail();
        _detailTimer = 0.5f;
        Vector3[] c = UiPopup.ScreenCorners(from);   // 0 左下、1 左上、2 右上、3 右下
        Vector3[] col = UiPopup.ScreenCorners(_col);
        float k = _detail.UnitToPixels;
        // 大框在资源栏右边，上沿比点的那个图标低一点：线从图标右上角伸到大框左上角，再变成上沿往右展开
        Vector2 topLeft = new Vector2(col[2].x + 18f * k, c[2].y - 14f * k);
        _detail.Open(c[2], topLeft, size);
        _detail.Resize(LayoutDetail());   // 打开（激活）之后再排一次：标签宽度、文字高度这时才量得准
    }

    void BuildDetail()
    {
        _detail = UiPopup.Create("ResourceDetail", 75);   // 自己一个画布（不挂在主界面画布下面）
        _detail.SetTag("resources");
        foreach (string key in Keys)
        {
            Section s = new Section { key = key };
            s.head = NewRect("Head_" + key, _detail.Body);
            s.head.anchorMin = s.head.anchorMax = s.head.pivot = new Vector2(0f, 1f);
            s.head.sizeDelta = new Vector2(DetailW - 24f, UiStyle.TagH);
            s.tag = UiStyle.Tag(s.head, key, UiStyle.Green);   // 段标题：淡绿底色的英文标签（power / water / wood / stone / ore）
            s.text = Text(_detail.Body, "Text_" + key, 14f, UiStyle.TextMain, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(DetailW - 28f, 20f));
            s.text.richText = true;
            s.text.textWrappingMode = TextWrappingModes.Normal;
            s.text.overflowMode = TextOverflowModes.Overflow;
            _sections.Add(s);
        }
    }

    // 填文字、从上往下排好，返回大框的大小。
    Vector2 LayoutDetail()
    {
        bool jp = LanguageGuard.IsJp;
        float y = UiStyle.TagH + 12f;   // 大框自己的标签下面开始
        foreach (Section s in _sections)
        {
            StringBuilder sb = new StringBuilder();
            switch (s.key)
            {
                case "power": PowerText(sb); break;
                case "water": WaterText(sb, jp); break;
                default:      MaterialText(sb, s.key); break;
            }
            string text = sb.ToString().TrimEnd('\n');
            s.head.anchoredPosition = new Vector2(12f, -y);
            UiStyle.FitTag(s.tag);   // 标签是在浮窗没打开时建的，打开后要重新量宽度（不然只露出第一个字母）
            y += UiStyle.TagH + 5f;
            s.text.text = text;
            float h = Mathf.Ceil(s.text.GetPreferredValues(text, DetailW - 28f, 0f).y);
            RectTransform tr = s.text.rectTransform;
            tr.anchoredPosition = new Vector2(16f, -y);
            tr.sizeDelta = new Vector2(DetailW - 28f, h);
            y += h + 12f;
        }
        return new Vector2(DetailW, y);
    }

    void PowerText(StringBuilder sb)
    {
        PowerGrid.Summary p = PowerGrid.Total();
        int turbines = 0, batteries = 0;
        foreach (PowerNode n in PowerNode.All)
        {
            if (n == null || !n.IsBuilt) continue;
            if (n.kind == PowerNodeKind.Turbine) turbines++;
            else if (n.kind == PowerNodeKind.Battery) batteries++;
        }
        sb.AppendLine(L("tip_power_title"));
        if (p.capacity <= 0f && p.produced <= 0f) sb.AppendLine(L("tip_power_none"));
        else
        {
            sb.AppendLine(LF("tip_power_stored", p.stored.ToString("0.#"), p.capacity.ToString("0")));
            sb.AppendLine(LF("tip_power_flow", p.produced.ToString("0.#"), p.consumed.ToString("0.#")));
            sb.AppendLine(LF("tip_power_devices", turbines, batteries));
            if (p.shed > 0) sb.AppendLine(Warn(LF("tip_power_shed", p.shed)));
            if (p.unlinkedDevices > 0) sb.AppendLine(Warn(LF("tip_power_unlinked", p.unlinkedDevices)));
            if (CellOf("power").glow.Good) sb.AppendLine(Good(L("tip_state_good")));
        }
        sb.AppendLine(Hint(L("tip_power_hint")));
    }

    void WaterText(StringBuilder sb, bool jp)
    {
        sb.AppendLine(L("tip_water_title"));
        sb.AppendLine(LF("tip_water_stored", WaterWorks.StoredWater));
        sb.AppendLine(LF("tip_water_demand", WaterWorks.DailyDemand.ToString("0.0"), CampAdvisor.DaysPhrase(WaterWorks.DaysLeft, jp)));
        int c = WaterWorks.CollectorCount, p = WaterWorks.PurifierCount;
        sb.AppendLine(c == 0 ? Warn(L("tip_water_no_collector")) : LF("tip_water_collect", c, WaterWorks.RawTotal, WaterWorks.RawCapacity));
        if (p == 0) sb.AppendLine(Warn(L("tip_water_no_purifier")));
        else
        {
            sb.AppendLine(LF("tip_water_purify", p, WaterWorks.PurifiedLastTurn));
            if (!CampAdvisor.PurifierLinked()) sb.AppendLine(Warn(L("tip_water_unlinked")));
        }
        int thirsty = WaterWorks.ThirstyCount;
        if (thirsty > 0) sb.AppendLine(Warn(LF("tip_water_thirsty", thirsty)));
        ClimateSystem cs = ClimateSystem.Instance;
        if (cs != null && (cs.Rain != PrecipLevel.None || cs.Snow != PrecipLevel.None)) sb.AppendLine(L("tip_water_rain"));
        if (CellOf("water").glow.Good) sb.AppendLine(Good(L("tip_state_good")));
        sb.AppendLine(Hint(L("tip_water_hint")));
    }

    void MaterialText(StringBuilder sb, string id)
    {
        WorldState w = WorldManager.Instance != null ? WorldManager.Instance.world : null;
        int have = w != null ? ItemUseRules.GetCount(id, w) : 0;
        sb.AppendLine(ItemName(id) + "　" + LF("tip_mat_have", have));
        sb.AppendLine(L("tip_mat_from_" + id));

        // 能用来建什么（已解锁的建筑里要用到它的）
        List<string> uses = new List<string>();
        foreach (BuildableData d in NpcIntentBrain.BuildCandidates())
            foreach (MaterialCost c in NpcIntentBrain.CostOf(d))
                if (c != null && c.materialName == id && c.amount > 0) uses.Add(d.LocalizedName + "×" + c.amount);
        sb.AppendLine(uses.Count > 0 ? LF("tip_mat_used", string.Join(LanguageGuard.Pick("、", "・"), uses)) : Hint(L("tip_mat_unused")));

        int lack = ProjectLack(id, out BuildableData project);
        if (lack > 0) sb.AppendLine(Warn(LF("tip_mat_project", project.LocalizedName, lack)));
        if (id == ResourceInfo.StoneItem && NpcIntentBrain.WallsNeeded() && CampZone.Instance != null)
            sb.AppendLine(LF("tip_mat_wall", CampZone.Instance.OpenCount, WallStone()));

        // 谁在采
        List<string> names = new List<string>();
        if (w != null)
            foreach (NpcData n in w.npcs)
                if (n != null && !n.IsDead && n.role == "gather" && n.roleTarget == id) names.Add(n.npcName);
        sb.AppendLine(names.Count > 0 ? LF("tip_mat_gatherers", string.Join(LanguageGuard.Pick("、", "・"), names)) : Hint(L("tip_mat_nobody")));
        if (have >= MatFull) sb.AppendLine(Good(L("tip_state_good")));
    }

    static string Warn(string s) => "<color=#FFE36A>" + s + "</color>";
    static string Good(string s) => "<color=#A8E0FF>" + s + "</color>";
    static string Hint(string s) => "<color=#8E9490>" + s + "</color>";

    // 领导定的建造项目还缺多少这种材料（没有项目 / 不缺 = 0）。
    static int ProjectLack(string id, out BuildableData project)
    {
        project = NpcSociety.Project;
        if (project == null) return 0;
        foreach (MaterialCost c in NpcIntentBrain.CostOf(project))
            if (c != null && c.materialName == id)
            {
                WorldState w = WorldManager.Instance != null ? WorldManager.Instance.world : null;
                int have = w != null ? ItemUseRules.GetCount(id, w) : 0;
                return Mathf.Max(0, c.amount - have);
            }
        return 0;
    }

    // 修一段墙要几块石头。
    static int WallStone()
    {
        BuildableData wall = CampZone.WallData();
        if (wall == null) return 2;
        foreach (MaterialCost c in NpcIntentBrain.CostOf(wall))
            if (c != null && c.materialName == ResourceInfo.StoneItem) return Mathf.Max(1, c.amount);
        return 2;
    }

    // ============ 小工具 ============

    // 图标：中心在 (centerX, 竖直居中)，size 见方（贴图四周留了发光的边，实际符号约占六成）。
    RawImage Icon(RectTransform panel, float centerX, float size)
    {
        RectTransform rt = NewRect("Icon", panel);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(centerX, 0f);
        rt.sizeDelta = new Vector2(size, size);
        RawImage img = rt.gameObject.AddComponent<RawImage>();
        img.raycastTarget = false;
        return img;
    }

    TextMeshProUGUI Text(RectTransform parent, string name, float size, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 sizeDelta)
    {
        RectTransform rt = NewRect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = _font != null ? _font : GameFonts.Find();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    static string ItemName(string id) => string.IsNullOrEmpty(id) ? "" : ItemDatabase.Instance != null ? ItemDatabase.Instance.GetName(id) : GameLexicon.NameOf(id);
    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] args) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, args) : key;

    // ============ 代码画的发光符号 ============
    // 闪电 / 水滴 / 树 / 石头 / 矿石 × 淡绿 / 淡黄 / 淡蓝三套（state 0 / 1 / 2），每张全局只画一次。
    static readonly Dictionary<int, Texture2D> _iconTex = new Dictionary<int, Texture2D>();

    static Texture2D GlowIcon(IconShape shape, int state)
    {
        int key = (int)shape * 3 + state;
        if (_iconTex.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
        const int N = 96;                    // 贴图 96 像素，符号画在中间 56 像素，四周留给发光
        const float S = 56f / 32f, O = (N - 56) * 0.5f;
        float[] cov = new float[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int hit = 0;                 // 4×4 超采样抗锯齿
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                        if (IconHit(shape, new Vector2((x + (sx + 0.5f) / 4f - O) / S, (y + (sy + 0.5f) / 4f - O) / S))) hit++;
                cov[y * N + x] = hit / 16f;
            }
        Color c = state == 1 ? HudGlow.Yellow : state == 2 ? HudGlow.Blue : HudGlow.Green;
        Color g = state == 1 ? HudGlow.YellowGlow : state == 2 ? HudGlow.BlueGlow : HudGlow.GreenGlow;
        SegmentPainter.Style st = new SegmentPainter.Style
        {
            r = c.r, g = c.g, b = c.b, gr = g.r, gg = g.g, gb = g.b,
            glow = 0.75f, glowRadius = 9f,
        };
        byte[] px = SegmentPainter.Compose(cov, null, N, N, st);
        Color32[] cols = new Color32[N * N];
        for (int k = 0; k < cols.Length; k++) cols[k] = new Color32(px[k * 4], px[k * 4 + 1], px[k * 4 + 2], px[k * 4 + 3]);
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        t.name = "Icon" + shape + state;
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(cols);
        t.Apply(false);
        _iconTex[key] = t;
        return t;
    }

    // 符号形状（32×32 的坐标，y 朝上）
    static readonly Vector2[] BoltPoly = { new Vector2(18, 31), new Vector2(6, 14), new Vector2(15, 14), new Vector2(12, 1), new Vector2(26, 19), new Vector2(17, 19), new Vector2(22, 31) };
    // 树：三层三角形的松树 + 树干
    static readonly Vector2[] TreeTop = { new Vector2(16, 31), new Vector2(23, 20), new Vector2(9, 20) };
    static readonly Vector2[] TreeMid = { new Vector2(16, 25), new Vector2(26, 13), new Vector2(6, 13) };
    static readonly Vector2[] TreeLow = { new Vector2(16, 18), new Vector2(29, 6), new Vector2(3, 6) };
    // 石头：一大一小两块有棱角的石头，大的上面一道裂缝
    static readonly Vector2[] RockPoly = { new Vector2(2, 3), new Vector2(21, 3), new Vector2(24, 10), new Vector2(20, 21), new Vector2(11, 25), new Vector2(4, 19), new Vector2(1, 10) };
    static readonly Vector2[] RockSmall = { new Vector2(22.5f, 3), new Vector2(31, 3), new Vector2(31, 9), new Vector2(27.5f, 13), new Vector2(24.5f, 11) };
    static readonly Vector2[] RockCrack = { new Vector2(11, 26), new Vector2(13.5f, 16), new Vector2(9, 10), new Vector2(10.5f, 6) };
    // 矿石：中间一根大晶体 + 两边各一根小晶体
    static readonly Vector2[] OreBig = { new Vector2(16, 31), new Vector2(22, 17), new Vector2(16, 2), new Vector2(10, 17) };
    static readonly Vector2[] OreL = { new Vector2(7, 23), new Vector2(10.5f, 12), new Vector2(7, 3), new Vector2(3.5f, 12) };
    static readonly Vector2[] OreR = { new Vector2(25, 21), new Vector2(28.5f, 11), new Vector2(25, 3), new Vector2(21.5f, 11) };

    static bool IconHit(IconShape shape, Vector2 p)
    {
        switch (shape)
        {
            case IconShape.Bolt: return InPoly(p, BoltPoly);
            case IconShape.Drop:
            {
                // 水滴：下面一个圆 + 上面一个尖角
                float dx = p.x - 16f, dy = p.y - 12f;
                bool circle = dx * dx + dy * dy <= 10f * 10f;
                bool cone = p.y >= 12f && p.y <= 30f && Mathf.Abs(dx) <= 10f * (30f - p.y) / 18f;
                return circle || cone;
            }
            case IconShape.Tree:
                return InPoly(p, TreeTop) || InPoly(p, TreeMid) || InPoly(p, TreeLow) || (p.x >= 13.5f && p.x <= 18.5f && p.y >= 1f && p.y <= 7f);
            case IconShape.Rock:
                return (InPoly(p, RockPoly) && DistToPolyline(p, RockCrack) > 1.1f) || InPoly(p, RockSmall);
            case IconShape.Ore:
                return InPoly(p, OreBig) || InPoly(p, OreL) || InPoly(p, OreR);
            default: return false;
        }
    }

    static bool InPoly(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }

    static float DistToPolyline(Vector2 p, Vector2[] line)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Vector2 a = line[i], b = line[i + 1], ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            best = Mathf.Min(best, (a + ab * t - p).magnitude);
        }
        return best;
    }
}

```

---

## ArcGauge.cs
路径：`Assets/Scripts/ArcGauge.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
// 圆形格子刻度环（资源栏用）：一圈 segments 个一样大的小方格，从正上方顺时针排。
//   fill（0~1）决定亮几格（有一点就亮一格）：没亮的格子直接隐藏。
//   常用法：同一个位置放两层——底层 SetFill(1)、很淡（刻度底），上层 SetFill(比例)、正常亮度。
//   每一格都是普通的 Image（不用自定义网格，保证一定画得出来），颜色交给 HudGlow 管（见 Segments）。
//   所有格子大小完全一样，没有长短刻度。
// 用法：ArcGauge g = go.AddComponent<ArcGauge>(); g.Build(直径); g.SetFill(0.4f);
// ============================================================================
public class ArcGauge : MonoBehaviour
{
    [Range(4, 60)] public int segments = 24;
    public float thickness = 5f;          // 格子的径向厚度（界面单位）
    public float gapDeg = 4f;             // 格子之间的缝（度）
    public float startDeg = 90f;          // 起点（0° = 右，90° = 上），顺时针排
    [Range(0f, 1f)] public float fill = 1f;

    readonly List<Image> _segs = new List<Image>();
    public IReadOnlyList<Image> Segments => _segs;

    // 按直径生成格子（重复调用会重建）。
    public void Build(float diameter)
    {
        foreach (Image s in _segs) if (s != null) Destroy(s.gameObject);
        _segs.Clear();
        int n = Mathf.Max(4, segments);
        float step = 360f / n;
        float rc = diameter * 0.5f - thickness * 0.5f;                                  // 格子中心所在的半径
        float w = 2f * rc * Mathf.Sin(Mathf.Max(1f, step - gapDeg) * 0.5f * Mathf.Deg2Rad); // 格子的切向宽度（弦长）
        for (int i = 0; i < n; i++)
        {
            float a = startDeg - (i + 0.5f) * step;
            GameObject go = new GameObject("Seg" + i, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * rc;
            rt.sizeDelta = new Vector2(w, thickness);
            rt.localEulerAngles = new Vector3(0f, 0f, a - 90f);                         // 宽边沿着圆周
            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            _segs.Add(img);
        }
        Apply();
    }

    public void SetFill(float f)
    {
        fill = Mathf.Clamp01(f);
        Apply();
    }

    void Apply()
    {
        int n = _segs.Count;
        int lit = fill <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(fill * n - 0.0001f), 1, n);
        for (int i = 0; i < n; i++)
            if (_segs[i] != null && _segs[i].gameObject.activeSelf != (i < lit)) _segs[i].gameObject.SetActive(i < lit);
    }
}

```

---

## SegmentDisplay.cs
路径：`Assets/Scripts/SegmentDisplay.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
// 电子表风格的段码字（像卡西欧电子表 / DS-Digital 那种），完全用代码画，不需要字体文件。
//   · 数字用 7 段，字母（D / A / Y 等）用 14 段；整体右斜；
//   · 自带淡淡的发光（把字形模糊一遍垫在下面）；没亮的段可以留一点点"残影"，像真的液晶屏；
//   · 背景透明。
// 用法：挂在带 RawImage 的 UI 物体上，调 SetText("12")；下面那行小字是 subText（默认 "DAY"）。
// 只有文字变化时才重画一次贴图（天数一天才变一次），平时没有开销。
// ============================================================================
[RequireComponent(typeof(RawImage))]
public class SegmentText : MonoBehaviour
{
    [Header("颜色")]
    public Color color = new Color(0.72f, 1f, 0.78f, 1f);      // 淡绿色
    public Color glowColor = new Color(0.45f, 1f, 0.6f, 1f);
    [Range(0f, 1.5f)] public float glowStrength = 0.6f;
    [Tooltip("发光扩散多远（贴图像素）")]
    [Range(1, 16)] public int glowRadius = 7;
    [Tooltip("没亮的段的残影浓度（0 = 不要残影）")]
    [Range(0f, 0.3f)] public float ghostAlpha = 0.06f;

    [Header("字形")]
    [Tooltip("右斜角度")]
    [Range(0f, 20f)] public float slantDeg = 8f;
    [Tooltip("贴图分辨率 = UI 尺寸 × 这个倍数（越大越清晰）")]
    [Range(1, 4)] public int resolution = 2;
    [Tooltip("大数字高度占框高的比例")]
    [Range(0.2f, 0.9f)] public float mainHeight = 0.5f;
    [Tooltip("下面一行小字")]
    public string subText = "DAY";
    [Tooltip("小字高度占框高的比例（0 = 不要小字）")]
    [Range(0f, 0.4f)] public float subHeight = 0.17f;
    [Tooltip("水平对齐：0 = 靠左，0.5 = 居中，1 = 靠右")]
    [Range(0f, 1f)] public float align = 0.5f;

    RawImage _img;
    Texture2D _tex;
    string _text;

    public void SetText(string text)
    {
        if (text == _text && _tex != null) return;
        _text = text;
        Redraw();
    }

    // 换颜色（HudGlow 切换 正常绿 / 警告黄 时调用）；颜色真的变了才重画。
    public void SetPalette(Color core, Color glow)
    {
        if (core == color && glow == glowColor) return;
        color = core;
        glowColor = glow;
        if (_tex != null) Redraw();
    }

    public void Redraw()
    {
        if (_img == null) _img = GetComponent<RawImage>();
        RectTransform rt = (RectTransform)transform;
        int w = Mathf.Max(8, Mathf.RoundToInt(rt.rect.width * resolution));
        int h = Mathf.Max(8, Mathf.RoundToInt(rt.rect.height * resolution));
        SegmentPainter.Style st = new SegmentPainter.Style
        {
            r = color.r, g = color.g, b = color.b,
            gr = glowColor.r, gg = glowColor.g, gb = glowColor.b,
            glow = glowStrength, glowRadius = glowRadius * resolution / 2f,
            ghost = ghostAlpha, slant = slantDeg,
            mainHeight = mainHeight, subHeight = subHeight, align = align,
        };
        byte[] px = SegmentPainter.Paint(_text ?? "", subText ?? "", w, h, st);

        if (_tex == null || _tex.width != w || _tex.height != h)
        {
            if (_tex != null) Destroy(_tex);
            _tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            _tex.name = "SegmentText";
            _tex.filterMode = FilterMode.Bilinear;
            _tex.wrapMode = TextureWrapMode.Clamp;
        }
        Color32[] c = new Color32[w * h];
        for (int i = 0; i < c.Length; i++)
            c[i] = new Color32(px[i * 4], px[i * 4 + 1], px[i * 4 + 2], px[i * 4 + 3]);
        _tex.SetPixels32(c);
        _tex.Apply(false);
        _img.texture = _tex;
        if (_img.color.a <= 0f) _img.color = Color.white; // 开始时设成透明防闪白；透明度留给 HudGlow 做闪烁

    }

    void OnRectTransformDimensionsChange()
    {
        if (_tex != null && isActiveAndEnabled) Redraw();
    }

    void OnDestroy()
    {
        if (_tex != null) Destroy(_tex);
    }
}

// 纯计算：把段码字画成 RGBA 像素（不依赖 Unity，可以离线出预览图）。
public static class SegmentPainter
{
    public struct Style
    {
        public float r, g, b;        // 字的颜色
        public float gr, gg, gb;     // 发光颜色
        public float glow, glowRadius, ghost, slant;
        public float mainHeight, subHeight;
        public float align;          // 0 靠左 / 0.5 居中 / 1 靠右
    }

    // 段的编号：
    //   0 上横  1 右上竖  2 右下竖  3 下横  4 左下竖  5 左上竖  6 中横（整条，数字用）
    //   7 中横左半  8 中横右半  9 中竖上  10 中竖下  11 左上斜  12 右上斜  13 左下斜  14 右下斜
    //   15 上横（右边缩短）16 下横（右边缩短）→ 右边两个角空出来，就是 D
    const int SegCount = 17;

    static int Glyph(char ch)
    {
        switch (char.ToUpperInvariant(ch))
        {
            case '0': return Bits(0, 1, 2, 3, 4, 5);
            case '1': return Bits(1, 2);
            case '2': return Bits(0, 1, 6, 4, 3);
            case '3': return Bits(0, 1, 6, 2, 3);
            case '4': return Bits(5, 6, 1, 2);
            case '5': return Bits(0, 5, 6, 2, 3);
            case '6': return Bits(0, 5, 4, 3, 2, 6);
            case '7': return Bits(0, 1, 2);
            case '8': return Bits(0, 1, 2, 3, 4, 5, 6);
            case '9': return Bits(0, 1, 2, 3, 5, 6);
            case '-': return Bits(6);
            case '/': return Bits(13, 12);
            case 'A': return Bits(4, 5, 0, 1, 2, 7, 8);
            case 'D': return Bits(15, 16, 1, 2, 4, 5);
            case 'Y': return Bits(11, 12, 10);
            case 'E': return Bits(0, 5, 4, 3, 7);
            case 'H': return Bits(5, 4, 1, 2, 7, 8);
            case 'L': return Bits(5, 4, 3);
            case 'O': return Bits(0, 1, 2, 3, 4, 5);
            case 'P': return Bits(0, 1, 5, 4, 7, 8);
            case 'S': return Bits(0, 5, 6, 2, 3);
            case 'T': return Bits(0, 9, 10);
            case 'U': return Bits(5, 4, 3, 2, 1);
            case 'N': return Bits(4, 5, 11, 14, 2, 1);
            case 'M': return Bits(4, 5, 11, 12, 1, 2);
            case 'W': return Bits(5, 4, 13, 14, 2, 1);
            case 'R': return Bits(0, 1, 5, 4, 7, 8, 14);
            case 'I': return Bits(0, 9, 10, 3);
            case 'C': return Bits(0, 5, 4, 3);
            case 'F': return Bits(0, 5, 4, 7);
            default: return 0;
        }
    }

    static bool IsDigitLike(char ch) => (ch >= '0' && ch <= '9') || ch == '-';

    static int Bits(params int[] s)
    {
        int b = 0;
        foreach (int i in s) b |= 1 << i;
        return b;
    }

    public static byte[] Paint(string main, string sub, int w, int h, Style st)
    {
        float[] core = new float[w * h];
        float[] ghost = new float[w * h];
        float tan = (float)Math.Tan(st.slant * Math.PI / 180.0);

        // 大数字（7 段）
        float mh = h * st.mainHeight;
        float sh = st.subHeight > 0f && sub.Length > 0 ? h * st.subHeight : 0f;
        float gapY = sh > 0f ? h * 0.07f : 0f;
        float total = mh + gapY + sh;
        float mainBase = (h - total) * 0.5f + sh + gapY; // 贴图 y 向上
        DrawLine(core, ghost, w, h, main, mainBase, mh, tan, st.ghost > 0f, 0.2f, st.align, st.glowRadius);
        if (sh > 0f) DrawLine(core, null, w, h, sub, (h - total) * 0.5f, sh, tan, false, 0.42f, st.align, st.glowRadius);
        return Compose(core, ghost, w, h, st);
    }

    // 覆盖率 → RGBA：字本体 + 模糊出来的发光 + 残影。图标也用这个（ghost 传 null）。
    public static byte[] Compose(float[] core, float[] ghost, int w, int h, Style st)
    {
        // 发光：字形模糊几遍
        float[] glow = (float[])core.Clone();
        float[] tmp = new float[w * h];
        int rad = Math.Max(1, (int)Math.Round(st.glowRadius / 1.7f));
        for (int p = 0; p < 3; p++) BoxBlur(glow, tmp, w, h, rad);

        byte[] px = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            float c = core[i];
            float gA = Math.Min(1f, glow[i] * st.glow) * (1f - c);
            float hA = ghost != null ? ghost[i] * st.ghost * (1f - c) * (1f - gA) : 0f;
            float a = c + gA + hA;
            if (a <= 0.002f) continue;
            float r = (st.r * c + st.gr * gA + st.r * hA) / a;
            float g = (st.g * c + st.gg * gA + st.g * hA) / a;
            float b = (st.b * c + st.gb * gA + st.b * hA) / a;
            px[i * 4] = ToByte(r);
            px[i * 4 + 1] = ToByte(g);
            px[i * 4 + 2] = ToByte(b);
            px[i * 4 + 3] = ToByte(a);
        }
        return px;
    }

    static byte ToByte(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v * 255f + 0.5f)));

    // 画一行字，水平居中。height = 字高（像素），baseY = 字底边的 y。
    static void DrawLine(float[] core, float[] ghost, int w, int h, string text, float baseY, float height, float tan, bool withGhost, float spacing, float align, float pad)
    {
        if (string.IsNullOrEmpty(text)) return;
        float gw = height * 0.52f;           // 字宽
        float th = height * 0.13f;           // 笔画粗细
        float sp = height * spacing;         // 字间距
        int n = text.Length;
        float lineW = height * tan;          // 斜过去多占的宽度也算上
        for (int i = 0; i < n; i++) lineW += Advance(text, i, gw, th, sp, i == n - 1);
        float maxW = Math.Max(4f, w - pad * 2f);
        if (lineW > maxW)                    // 位数太多就整体缩小
        {
            float k = maxW / lineW;
            baseY += height * (1f - k) * 0.5f; // 缩小后仍然竖直居中
            height *= k; gw *= k; th *= k; sp *= k; lineW = maxW;
        }
        float gx = pad + (maxW - lineW) * align;
        for (int i = 0; i < n; i++)
        {
            char ch = text[i];
            float adv = Advance(text, i, gw, th, sp, i == n - 1);
            if (ch == '.')                   // 小数点：底部一个小方块
            {
                Dot(core, w, h, gx + th * 0.1f, baseY, tan, th * 1.15f);
                gx += adv;
                continue;
            }
            int bits = Glyph(ch);
            int ghostBits = withGhost && IsDigitLike(ch) ? Bits(0, 1, 2, 3, 4, 5, 6) : 0;
            for (int s = 0; s < SegCount; s++)
            {
                bool on = (bits & (1 << s)) != 0;
                bool gh = (ghostBits & (1 << s)) != 0;
                if (!on && !gh) continue;
                Segment(s, gw, height, out float ax, out float ay, out float bx, out float by, out bool diag);
                Stamp(on ? core : ghost, w, h, gx, baseY, tan, ax, ay, bx, by, th, diag, height);
            }
            gx += adv;
        }
    }

    // 一个字占多宽（含后面的间距）；小数点很窄，前后间距也减半。
    static float Advance(string text, int i, float gw, float th, float sp, bool last)
    {
        bool dot = text[i] == '.';
        bool nextDot = !last && text[i + 1] == '.';
        float width = dot ? th * 1.4f : gw;
        if (last) return width;
        return width + (dot || nextDot ? sp * 0.45f : sp);
    }

    static void Dot(float[] buf, int w, int h, float x, float baseY, float tan, float size)
    {
        float r = size * 0.5f, cx = x + r, cy = r;
        int py0 = Math.Max(0, (int)Math.Floor(baseY - 1)), py1 = Math.Min(h - 1, (int)Math.Ceiling(baseY + size + 1));
        int px0 = Math.Max(0, (int)Math.Floor(x - 1)), px1 = Math.Min(w - 1, (int)Math.Ceiling(x + size + size * tan + 2));
        for (int py = py0; py <= py1; py++)
        {
            float fy = py + 0.5f - baseY;
            for (int px = px0; px <= px1; px++)
            {
                float fx = px + 0.5f - fy * tan;
                float d = Math.Max(Math.Abs(fx - cx) - r, Math.Abs(fy - cy) - r);
                float cov = 0.5f - d;
                if (cov <= 0f) continue;
                if (cov > 1f) cov = 1f;
                int i = py * w + px;
                if (cov > buf[i]) buf[i] = cov;
            }
        }
    }

    // 段在字形里的两个端点（字形坐标：左下角 0,0，宽 W 高 H）。
    static void Segment(int s, float W, float H, out float ax, out float ay, out float bx, out float by, out bool diag)
    {
        float M = H * 0.5f, C = W * 0.5f;
        diag = false;
        switch (s)
        {
            case 0: ax = 0; ay = H; bx = W; by = H; break;
            case 1: ax = W; ay = H; bx = W; by = M; break;
            case 2: ax = W; ay = M; bx = W; by = 0; break;
            case 3: ax = 0; ay = 0; bx = W; by = 0; break;
            case 4: ax = 0; ay = 0; bx = 0; by = M; break;
            case 5: ax = 0; ay = M; bx = 0; by = H; break;
            case 6: ax = 0; ay = M; bx = W; by = M; break;
            case 7: ax = 0; ay = M; bx = C; by = M; break;
            case 8: ax = C; ay = M; bx = W; by = M; break;
            case 9: ax = C; ay = H; bx = C; by = M; break;
            case 10: ax = C; ay = M; bx = C; by = 0; break;
            case 11: ax = 0; ay = H; bx = C; by = M; diag = true; break;
            case 12: ax = W; ay = H; bx = C; by = M; diag = true; break;
            case 13: ax = 0; ay = 0; bx = C; by = M; diag = true; break;
            case 15: ax = 0; ay = H; bx = W * 0.8f; by = H; break;
            case 16: ax = 0; ay = 0; bx = W * 0.8f; by = 0; break;
            case 14: ax = W; ay = 0; bx = C; by = M; diag = true; break;
            default: ax = ay = bx = by = 0; break;
        }
    }

    // 把一段画进覆盖率数组（抗锯齿）。直段两头是 45° 尖角（电子表的样子），斜段是平头。
    static void Stamp(float[] buf, int w, int h, float gx, float baseY, float tan,
                      float ax, float ay, float bx, float by, float th, bool diag, float H)
    {
        float gap = th * 0.28f;              // 段和段之间的小缝
        float dx = bx - ax, dy = by - ay;
        float len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-3f) return;
        float ux = dx / len, uy = dy / len;
        float half = th * 0.5f;
        // 斜段从角上往里缩一点，别和横竖段糊在一起
        float trimA = diag ? th * 1.1f : gap, trimB = diag ? th * 0.9f : gap;
        float L = len - trimA - trimB;
        if (L <= 0f) return;
        float sx = ax + ux * trimA, sy = ay + uy * trimA;

        // 包围盒（贴图像素）
        float minX = Math.Min(ax, bx) - th, maxX = Math.Max(ax, bx) + th;
        float minY = Math.Min(ay, by) - th, maxY = Math.Max(ay, by) + th;
        int py0 = Math.Max(0, (int)Math.Floor(baseY + minY));
        int py1 = Math.Min(h - 1, (int)Math.Ceiling(baseY + maxY));
        int px0 = Math.Max(0, (int)Math.Floor(gx + minX + Math.Min(0f, minY * tan)));
        int px1 = Math.Min(w - 1, (int)Math.Ceiling(gx + maxX + Math.Max(0f, maxY * tan)));
        const float inv = 0.70710678f;
        for (int py = py0; py <= py1; py++)
        {
            float fy = py + 0.5f - baseY;              // 字形坐标 y
            float shift = fy * tan;                    // 斜体：越高越往右
            for (int px = px0; px <= px1; px++)
            {
                float fx = px + 0.5f - gx - shift;
                float rx = fx - sx, ry = fy - sy;
                float t = rx * ux + ry * uy;           // 沿段方向
                float s = Math.Abs(-rx * uy + ry * ux); // 垂直方向
                float d;
                if (diag) d = Math.Max(s - half, Math.Max(-t, t - L));
                else d = Math.Max(s - half, Math.Max((s - t) * inv, (s - (L - t)) * inv));
                float cov = 0.5f - d;
                if (cov <= 0f) continue;
                if (cov > 1f) cov = 1f;
                int i = py * w + px;
                if (cov > buf[i]) buf[i] = cov;
            }
        }
    }

    // 盒式模糊（横一遍竖一遍），三遍近似高斯。
    static void BoxBlur(float[] v, float[] tmp, int w, int h, int r)
    {
        float norm = 1f / (2 * r + 1);
        for (int y = 0; y < h; y++)
        {
            float acc = 0f;
            int row = y * w;
            for (int k = -r; k <= r; k++) acc += v[row + Clamp(k, 0, w - 1)];
            for (int x = 0; x < w; x++)
            {
                tmp[row + x] = acc * norm;
                acc += v[row + Clamp(x + r + 1, 0, w - 1)] - v[row + Clamp(x - r, 0, w - 1)];
            }
        }
        for (int x = 0; x < w; x++)
        {
            float acc = 0f;
            for (int k = -r; k <= r; k++) acc += tmp[Clamp(k, 0, h - 1) * w + x];
            for (int y = 0; y < h; y++)
            {
                v[y * w + x] = acc * norm;
                acc += tmp[Clamp(y + r + 1, 0, h - 1) * w + x] - tmp[Clamp(y - r, 0, h - 1) * w + x];
            }
        }
    }

    static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
}

// ============================================================================
// HUD 发光组：一块信息（图标 + 标题 + 数字 + 进度条）一起变色、一起闪。
//   正常：淡绿色；SetWarning(true)：转成淡黄色，并且不规则地闪烁（多数时候亮着，偶尔暗一下 / 灭一下 / 连闪）。
//   段码字和发光图标在切换颜色时重画一次；闪烁只改透明度，不重画，几乎没有开销。
// ============================================================================
public class HudGlow : MonoBehaviour
{
    public static readonly Color Green = new Color(0.72f, 1f, 0.78f, 1f);
    public static readonly Color GreenGlow = new Color(0.45f, 1f, 0.6f, 1f);
    public static readonly Color Yellow = new Color(1f, 0.93f, 0.55f, 1f);
    public static readonly Color YellowGlow = new Color(1f, 0.82f, 0.32f, 1f);
    public static readonly Color Blue = new Color(0.66f, 0.88f, 1f, 1f);       // 充足：淡蓝
    public static readonly Color BlueGlow = new Color(0.38f, 0.72f, 1f, 1f);

    class Target { public Graphic g; public SegmentText seg; public Texture normalTex, warnTex, goodTex; public float alpha; }
    readonly List<Target> _targets = new List<Target>();

    public bool Warning { get; private set; }
    public bool Good { get; private set; }     // 充足（淡蓝）；不足（Warning，淡黄闪烁）优先
    Color Base => Warning ? Yellow : Good ? Blue : Green;
    Color Glow => Warning ? YellowGlow : Good ? BlueGlow : GreenGlow;
    float _flick = 1f, _next;

    public void AddSegment(SegmentText s, float alpha = 1f)
    {
        if (s == null) return;
        _targets.Add(new Target { g = s.GetComponent<Graphic>(), seg = s, alpha = alpha });
        s.SetPalette(Base, Glow);
        Apply();
    }

    // good：充足时用的淡蓝贴图（可空 = 充足时也用平时那张）。
    public void AddIcon(RawImage img, Texture normal, Texture warn, float alpha = 1f, Texture good = null)
    {
        if (img == null) return;
        Target t = new Target { g = img, normalTex = normal, warnTex = warn, goodTex = good, alpha = alpha };
        _targets.Add(t);
        img.texture = TexOf(t);
        Apply();
    }

    Texture TexOf(Target t) => Warning ? t.warnTex : Good && t.goodTex != null ? t.goodTex : t.normalTex;

    // 充足 / 不充足（淡蓝 / 平时的淡绿）。
    public void SetGood(bool on)
    {
        if (on == Good) return;
        Good = on;
        RefreshPalette();
        Apply();
    }

    void RefreshPalette()
    {
        foreach (Target t in _targets)
        {
            if (t.seg != null) t.seg.SetPalette(Base, Glow);
            else if (t.normalTex != null && t.g is RawImage ri) ri.texture = TexOf(t);
        }
    }

    public void AddGraphic(Graphic g, float alpha = 1f)
    {
        if (g == null) return;
        _targets.Add(new Target { g = g, alpha = alpha });
        Apply();
    }

    public void SetWarning(bool on)
    {
        if (on == Warning) return;
        Warning = on;
        RefreshPalette();
        _flick = 1f;
        _next = Time.unscaledTime + UnityEngine.Random.Range(0.1f, 0.5f);
        Apply();
    }

    void Update()
    {
        if (!Warning) return;
        float now = Time.unscaledTime;
        if (now < _next) return;
        if (_flick < 0.99f)
        {
            // 暗完了：多数时候恢复亮，偶尔紧接着再闪一下（连闪）
            if (UnityEngine.Random.value < 0.3f) { _flick = UnityEngine.Random.Range(0.15f, 0.5f); _next = now + UnityEngine.Random.Range(0.03f, 0.08f); }
            else { _flick = 1f; _next = now + UnityEngine.Random.Range(0.12f, 1.1f); }
        }
        else
        {
            float r = UnityEngine.Random.value;
            if (r < 0.55f) { _flick = UnityEngine.Random.Range(0.3f, 0.6f); _next = now + UnityEngine.Random.Range(0.03f, 0.1f); }      // 暗一下
            else if (r < 0.85f) { _flick = 0.08f; _next = now + UnityEngine.Random.Range(0.04f, 0.15f); }                              // 灭一下
            else { _flick = 0.75f; _next = now + UnityEngine.Random.Range(0.2f, 0.5f); }                                              // 稍暗一会儿
        }
        Apply();
    }

    void Apply()
    {
        Color baseCol = Base;
        float f = Warning ? _flick : 1f;
        foreach (Target t in _targets)
        {
            if (t.g == null) continue;
            float a = t.alpha * f;
            if (t.seg != null || t.normalTex != null) t.g.color = new Color(1f, 1f, 1f, a); // 颜色画在贴图里
            else t.g.color = new Color(baseCol.r, baseCol.g, baseCol.b, a);
        }
    }
}

```

---

## WeatherPanel.cs
路径：`Assets/Scripts/WeatherPanel.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 天气浮窗：一直显示在屏幕右上角，和其它浮窗一样的样式（UiPopup：深色底 + 淡绿细框 + 左上角「weather」标签），
//   进游戏时播一次展开动画，之后常驻；屏幕大小变了也贴着右上角。
//   左边一列（每行 = 发光符号 + 一句说明）：
//     雨：小雨 = 一滴倾斜的水滴；中雨 = 两滴并排；大雨 = 三滴（两滴并排，上面再一滴）。没下雨 → 小雨的符号不亮灯（很暗）
//     雪：小雪 = 一片雪花；中雪 / 大雪的排法和雨一样。没下雪 → 小雪的符号不亮灯
//     风：测风袋（截尖的圆锥、袋口是个洞、袋身有条纹）——微风垂得很低，中风抬起来一些，大风吹到水平。没风 → 微风的符号不亮灯
//     冰雹（没有等级）：空心六边形 + 中间一片雪花。没有冰雹 → 不亮灯
//   右边：营地气温（段码数字）。正常 = 淡绿，寒冷 = 淡蓝，炎热 = 红（极端时颜色更深）。
//   符号都是代码画的（和资源栏的图标同一种画法），每种只画一次。
// 由 HudLayout.Start 调 Ensure() 创建；数据来自 ClimateSystem。
// ============================================================================
public class WeatherPanel : MonoBehaviour
{
    public static WeatherPanel Instance { get; private set; }

    const float W = 340f, RowH = 48f, IconSize = 46f, LeftW = 196f;
    const float DimAlpha = 0.16f;   // 不亮灯的符号

    static readonly Color Green = HudGlow.Green, GreenGlow = HudGlow.GreenGlow;
    static readonly Color ColdC = new Color(0.62f, 0.85f, 1f), ColdGlow = new Color(0.35f, 0.65f, 1f);
    static readonly Color HotC = new Color(1f, 0.45f, 0.4f), HotGlow = new Color(1f, 0.28f, 0.22f);
    static readonly Color ExtColdC = new Color(0.45f, 0.65f, 1f), ExtHotC = new Color(1f, 0.25f, 0.2f);

    enum Shape { RainLight, RainModerate, RainHeavy, SnowLight, SnowModerate, SnowHeavy, WindBreeze, WindModerate, WindStrong, Hail }

    class Row { public RawImage icon; public TextMeshProUGUI label; }

    UiPopup _popup;
    Row _rain, _snow, _wind, _hail;
    SegmentText _temp;
    TextMeshProUGUI _tempLabel;
    float _timer;

    public static WeatherPanel Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("WeatherPanel").AddComponent<WeatherPanel>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        _popup = UiPopup.Create("WeatherPopup", 60);
        _popup.transform.SetParent(transform, false);
        _popup.SetTag("weather");
        _popup.KeepTether = false;
        _popup.Interactable = false;
        Build(_popup.Body);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Build(RectTransform body)
    {
        float y0 = UiStyle.TagH + 10f;
        _rain = MakeRow(body, 0, y0);
        _snow = MakeRow(body, 1, y0);
        _wind = MakeRow(body, 2, y0);
        _hail = MakeRow(body, 3, y0);

        // 右边：气温
        RectTransform tr = NewRect("Temp", body);
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(LeftW + 8f, -(y0 + 8f));
        tr.sizeDelta = new Vector2(W - LeftW - 20f, 96f);
        RawImage img = tr.gameObject.AddComponent<RawImage>();
        img.raycastTarget = false;
        _temp = tr.gameObject.AddComponent<SegmentText>();
        _temp.subText = "TEMP";
        _temp.mainHeight = 0.58f;
        _temp.align = 0.5f;
        _temp.glowRadius = 6;

        _tempLabel = NewText(body, 15f);
        RectTransform lr = _tempLabel.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0f, 1f);
        lr.anchoredPosition = new Vector2(LeftW + 8f, -(y0 + 110f));
        lr.sizeDelta = new Vector2(W - LeftW - 20f, 24f);
        _tempLabel.alignment = TextAlignmentOptions.Center;

        // 中间一条淡淡的竖线分开左右
        RectTransform sep = NewRect("Sep", body);
        sep.anchorMin = sep.anchorMax = sep.pivot = new Vector2(0f, 1f);
        sep.anchoredPosition = new Vector2(LeftW, -(y0 + 2f));
        sep.sizeDelta = new Vector2(1f, RowH * 4f - 4f);
        Image si = sep.gameObject.AddComponent<Image>();
        si.color = new Color(Green.r, Green.g, Green.b, 0.25f);
        si.raycastTarget = false;
    }

    Row MakeRow(RectTransform body, int i, float y0)
    {
        Row r = new Row();
        RectTransform ir = NewRect("Icon" + i, body);
        ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0f, 1f);
        ir.anchoredPosition = new Vector2(12f, -(y0 + i * RowH));
        ir.sizeDelta = new Vector2(IconSize, IconSize);
        r.icon = ir.gameObject.AddComponent<RawImage>();
        r.icon.raycastTarget = false;
        r.label = NewText(body, 15f);
        RectTransform lr = r.label.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0f, 1f);
        lr.anchoredPosition = new Vector2(12f + IconSize + 10f, -(y0 + i * RowH + 12f));
        lr.sizeDelta = new Vector2(LeftW - IconSize - 30f, 22f);
        return r;
    }

    public static float PanelHeight => UiStyle.TagH + 10f + RowH * 4f + 8f;
    static Vector2 PanelSize => new Vector2(W, PanelHeight);

    public float rightMargin = 14f, topMargin = 8f;

    // 天气浮窗的下沿离屏幕顶边多远、右边距多少（任务汇报 HudToasts 排在它下面、右边对齐）。
    public static float BottomFromTop => (Instance != null ? Instance.topMargin : 8f) + PanelHeight;
    public static float RightMargin => Instance != null ? Instance.rightMargin : 14f;

    // 贴着屏幕右上角（画布坐标，左下角为原点）。
    Vector2 TopLeft()
    {
        Vector2 cs = _popup.CanvasSize;
        return new Vector2(cs.x - rightMargin - W, cs.y - topMargin);
    }

    void Update()
    {
        if (!_popup.IsOpen)
        {
            Refresh();
            _popup.OpenCanvas(Vector2.zero, TopLeft(), PanelSize, false);   // 进游戏时展开一次，之后一直开着
            return;
        }
        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = 0.5f;
        Refresh();
        _popup.PlaceCanvas(TopLeft());   // 屏幕大小变了也贴着天数框
    }

    string ButtonLabel()
    {
        ClimateSystem cs = ClimateSystem.Instance;
        return cs != null ? "weather : " + Mathf.RoundToInt(cs.CampTemperature) + "°" : "weather";
    }

    void Refresh()
    {
        ClimateSystem cs = ClimateSystem.Instance;
        PrecipLevel rain = cs != null ? cs.Rain : PrecipLevel.None;
        PrecipLevel snow = cs != null ? cs.Snow : PrecipLevel.None;
        WindLevel wind = cs != null ? cs.Wind : WindLevel.None;
        bool hail = cs != null && cs.Hail;

        SetRow(_rain, rain == PrecipLevel.Heavy ? Shape.RainHeavy : rain == PrecipLevel.Moderate ? Shape.RainModerate : Shape.RainLight,
               rain != PrecipLevel.None, L("wx_rain_" + rain.ToString().ToLowerInvariant()));
        SetRow(_snow, snow == PrecipLevel.Heavy ? Shape.SnowHeavy : snow == PrecipLevel.Moderate ? Shape.SnowModerate : Shape.SnowLight,
               snow != PrecipLevel.None, L("wx_snow_" + snow.ToString().ToLowerInvariant()));
        SetRow(_wind, wind == WindLevel.Strong ? Shape.WindStrong : wind == WindLevel.Moderate ? Shape.WindModerate : Shape.WindBreeze,
               wind != WindLevel.None, L("wx_wind_" + wind.ToString().ToLowerInvariant()));
        SetRow(_hail, Shape.Hail, hail, L(hail ? "wx_hail" : "wx_hail_none"));

        // 气温：正常淡绿 / 寒冷淡蓝 / 炎热红
        float t = cs != null ? cs.CampTemperature : 20f;
        TempState st = cs != null ? cs.StateOf(t) : TempState.Normal;
        Color c = Green, g = GreenGlow;
        string key = "wx_temp_normal";
        switch (st)
        {
            case TempState.Cold: c = ColdC; g = ColdGlow; key = "wx_temp_cold"; break;
            case TempState.ExtremeCold: c = ExtColdC; g = ColdGlow; key = "wx_temp_ext_cold"; break;
            case TempState.Hot: c = HotC; g = HotGlow; key = "wx_temp_hot"; break;
            case TempState.ExtremeHot: c = ExtHotC; g = HotGlow; key = "wx_temp_ext_hot"; break;
        }
        _temp.SetPalette(c, g);
        _temp.SetText(Mathf.RoundToInt(t).ToString());
        _tempLabel.text = t.ToString("0.#") + "℃　" + L(key);
        _tempLabel.color = c;
    }

    static void SetRow(Row r, Shape shape, bool lit, string text)
    {
        r.icon.texture = Icon(shape);
        r.icon.color = new Color(1f, 1f, 1f, lit ? 1f : DimAlpha);
        r.label.text = text;
        r.label.color = lit ? UiStyle.TextMain : new Color(0.55f, 0.58f, 0.56f, 1f);
    }

    // ============ 代码画的天气符号（32×32 的坐标，y 朝上）============

    static readonly Dictionary<Shape, Texture2D> _tex = new Dictionary<Shape, Texture2D>();

    static Texture2D Icon(Shape shape)
    {
        if (_tex.TryGetValue(shape, out Texture2D cached) && cached != null) return cached;
        const int N = 96;
        const float S = 72f / 32f, O = (N - 72) * 0.5f;   // 符号画在中间 72 像素，四周留给发光
        float[] cov = new float[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                        if (Hit(shape, new Vector2((x + (sx + 0.5f) / 4f - O) / S, (y + (sy + 0.5f) / 4f - O) / S))) hit++;
                cov[y * N + x] = hit / 16f;
            }
        SegmentPainter.Style st = new SegmentPainter.Style
        {
            r = Green.r, g = Green.g, b = Green.b, gr = GreenGlow.r, gg = GreenGlow.g, gb = GreenGlow.b,
            glow = 0.7f, glowRadius = 8f,
        };
        byte[] px = SegmentPainter.Compose(cov, null, N, N, st);
        Color32[] cols = new Color32[N * N];
        for (int k = 0; k < cols.Length; k++) cols[k] = new Color32(px[k * 4], px[k * 4 + 1], px[k * 4 + 2], px[k * 4 + 3]);
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        t.name = "Weather" + shape;
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(cols);
        t.Apply(false);
        _tex[shape] = t;
        return t;
    }

    static bool Hit(Shape s, Vector2 p)
    {
        switch (s)
        {
            // 雨：小雨一滴（倾斜）/ 中雨两滴并排 / 大雨三滴（两滴并排，上面再一滴）
            case Shape.RainLight:    return Drop(p, new Vector2(14.5f, 11.5f), 6.8f);
            case Shape.RainModerate: return Drop(p, new Vector2(8.5f, 12f), 5.2f) || Drop(p, new Vector2(21.5f, 12f), 5.2f);
            case Shape.RainHeavy:    return Drop(p, new Vector2(8f, 6.5f), 4f) || Drop(p, new Vector2(21f, 6.5f), 4f) || Drop(p, new Vector2(14.5f, 20f), 4f);
            // 雪：排法和雨一样
            case Shape.SnowLight:    return Flake(p, new Vector2(16f, 16f), 13f);
            case Shape.SnowModerate: return Flake(p, new Vector2(8.5f, 16f), 7.5f) || Flake(p, new Vector2(23.5f, 16f), 7.5f);
            case Shape.SnowHeavy:    return Flake(p, new Vector2(8.5f, 9f), 7f) || Flake(p, new Vector2(23.5f, 9f), 7f) || Flake(p, new Vector2(16f, 23.5f), 7f);
            // 冰雹（没有等级）：空心六边形，中间一片雪花
            case Shape.Hail:         return HexRing(p, new Vector2(16f, 16f), 14.5f, 1.5f) || Flake(p, new Vector2(16f, 16f), 8f);
            // 风：测风袋（风向袋）——小风垂得很低，中风抬起来一些，大风吹到水平
            case Shape.WindBreeze:   return WindSock(p, 58f);
            case Shape.WindModerate: return WindSock(p, 30f);
            case Shape.WindStrong:   return WindSock(p, 0f);
            default: return false;
        }
    }

    // 倾斜的水滴：下面一个圆，往右上方收成尖；里面一道小弧当高光。c = 圆心，r = 圆的半径。
    static bool Drop(Vector2 p, Vector2 c, float r)
    {
        Vector2 q = Rotate(p - c, 22f) / r;   // 转回"尖朝正上方"的坐标，再按大小缩放
        const float h = 2.3f;                 // 尖离圆心多高（半径的倍数）
        bool body;
        if (q.x * q.x + q.y * q.y <= 1f) body = true;
        else
        {
            float ty = 1f / h, tx = Mathf.Sqrt(1f - ty * ty);   // 从尖到圆的切点
            body = q.y >= ty && q.y <= h && Mathf.Abs(q.x) <= tx * (h - q.y) / (h - ty);
        }
        if (!body) return false;
        // 高光：左下方一小段弧（挖空）
        float d = q.magnitude, a = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg;
        return !(d > 0.55f && d < 0.72f && a > 150f && a < 235f) && !(d > 0.55f && d < 0.72f && a < -125f);
    }

    // 雪花：六条主枝，每条枝上一对小叉。c = 中心，r = 枝长。
    static bool Flake(Vector2 p, Vector2 c, float r)
    {
        float w = Mathf.Max(0.75f, r * 0.085f);
        for (int k = 0; k < 6; k++)
        {
            float a = (90f + k * 60f) * Mathf.Deg2Rad;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            if (Seg(p, c, c + d * r) < w) return true;
            Vector2 m = c + d * r * 0.58f;                         // 小叉长在枝的六成处
            for (int side = -1; side <= 1; side += 2)
            {
                float b = a + side * 45f * Mathf.Deg2Rad;
                Vector2 e = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                if (Seg(p, m, m + e * r * 0.32f) < w) return true;
            }
        }
        return Circle(p, c.x, c.y, w * 1.4f);
    }

    // 空心六边形（尖朝上）：边线粗 w。
    static bool HexRing(Vector2 p, Vector2 c, float r, float w)
    {
        for (int k = 0; k < 6; k++)
        {
            float a0 = (90f + k * 60f) * Mathf.Deg2Rad, a1 = (90f + (k + 1) * 60f) * Mathf.Deg2Rad;
            if (Seg(p, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r) < w) return true;
        }
        return false;
    }

    // 测风袋：左边一根竖杆，杆顶挂一只截了尖的圆锥（大口朝杆、口是一个空心椭圆 = 中间的洞），
    // 袋身一圈圈条纹（实心、空心交替）。droopDeg = 袋子往下垂的角度（0 = 水平）。
    static bool WindSock(Vector2 p, float droopDeg)
    {
        Vector2 pole0 = new Vector2(4.5f, 1.5f), pole1 = new Vector2(4.5f, 29.5f);
        if (Seg(p, pole0, pole1) < 1.1f || Circle(p, pole1.x, pole1.y + 0.6f, 1.6f)) return true;   // 杆 + 杆顶的小球

        Vector2 root = new Vector2(6.5f, 26f);            // 袋口挂在杆顶下面一点
        float a = -droopDeg * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nrm = new Vector2(-dir.y, dir.x);
        Vector2 q = p - root;
        float u = Vector2.Dot(q, dir), v = Vector2.Dot(q, nrm);
        const float L = 23f, w0 = 5f, w1 = 2.2f, lip = 1.6f, line = 0.9f;
        // 袋口：空心椭圆（看得到里面的洞）
        float eu = u / lip, ev = v / w0, e = eu * eu + ev * ev;
        float eIn = (u / (lip - line)) * (u / (lip - line)) + (v / (w0 - line)) * (v / (w0 - line));
        if (e <= 1f && eIn > 1f) return true;
        if (u < 0f || u > L) return false;
        float half = w0 - (w0 - w1) * u / L;              // 越往尖越细
        if (Mathf.Abs(v) > half) return false;
        if (u <= lip * 0.2f) return false;
        // 条纹：五段，实心 / 空心交替；空心段只画上下两条边和段与段之间的线
        int band = Mathf.Min(4, (int)((u - lip * 0.2f) / ((L - lip * 0.2f) / 5f)));
        if (band % 2 == 0) return true;
        float bandStart = lip * 0.2f + band * (L - lip * 0.2f) / 5f, bandEnd = bandStart + (L - lip * 0.2f) / 5f;
        return Mathf.Abs(v) > half - line || u - bandStart < line * 0.6f || bandEnd - u < line * 0.6f || (band == 4 && u > L - line);
    }

    static Vector2 Rotate(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
        return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
    }

    static bool Circle(Vector2 p, float x, float y, float r) { float dx = p.x - x, dy = p.y - y; return dx * dx + dy * dy <= r * r; }

    static float Seg(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return (a + ab * t - p).magnitude;
    }

    // ============ 小工具 ============

    static TextMeshProUGUI NewText(Transform parent, float size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = GameFonts.Find();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = UiStyle.TextMain;
        t.alignment = TextAlignmentOptions.Left;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
}

```

---

## HoverInfo.cs
路径：`Assets/Scripts/HoverInfo.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

// 鼠标悬停信息框：
//   NPC：鼠标停在 NPC 上一小会儿，弹出锁定框（姓名、职业、正在做什么、生命 / 饥饿 / 体力 ……）。
//   建筑 / 资源的悬停信息框已经去掉（会在鼠标没指着终端机时也弹出来）。
// 左下角的位置浮窗：一直显示，淡绿标签「location」+ 鼠标指着的这一格的地形、资源（内容由 CellInfo 的各个提供者写，不显示 xy 坐标）。
//   不用点、不用停，鼠标移到哪一格就显示哪一格。
// 点开某个 NPC 的对话窗口后，鼠标没指着别的 NPC 时，他的锁定框一直显示（窗口关掉才消失）。
// NPC 的锁定框：四个角框住 NPC（淡绿色微光，和天数数字同色），信息写在左上角外面；出现时四个角从中间展开（expandTime 秒）。
//   和生命值联动：生命从 100 往 0 掉，颜色 绿 → 黄 → 红 平滑过渡，故障抖动越来越大（有上限）、电流闪烁越来越频繁。
//   NPC 死亡瞬间：不用悬停也自动弹出锁定框（盖过当前悬停），四条线从四个角往中心延伸（deathCrossTime 秒），
//   然后每行文字从左到右划掉（默认一共 0.8 秒播完），停留 deathHoldTime 秒后淡出；文字后面垫一块半透明黑色底板。悬停在已死亡的 NPC 上直接显示划掉后的样子。
// 鼠标在 UI 上时不显示锁定框（坐标浮窗保留最后一格）。用不受暂停影响的时间（建造模式会暂停游戏）。
// 由 HudLayout 调 HoverInfo.Ensure() 创建，自带一个最上层的 Canvas。
public class HoverInfo : MonoBehaviour
{
    public static HoverInfo Instance { get; private set; }

    [Tooltip("鼠标停多久才弹出（秒）")]
    public float delay = 0.25f;
    [Tooltip("信息框最宽多少（1920×1080 下的像素）")]
    public float maxWidth = 300f;

    [Header("左下角位置浮窗（一直显示）")]
    [Tooltip("离屏幕左下角多远（1920 宽的画布像素）")]
    public Vector2 cellPanelMargin = new Vector2(18f, 18f);
    [Tooltip("浮窗宽度")]
    public float cellPanelWidth = 280f;
    [Tooltip("垫多暗的底（0 = 没有底板；地面太亮看不清字时调高，比如 0.5）")]
    [Range(0f, 1f)] public float cellPanelBackdrop = 0f;

    [Header("NPC 锁定框")]
    [Tooltip("四个角从中间展开用多久（秒）")]
    public float expandTime = 0.1f;
    [Tooltip("四个角离 NPC 图片边缘留多少（像素）")]
    public float framePadding = 6f;
    [Tooltip("文字微光（关掉 = 纯色文字）")]
    public bool textGlow = true;

    [Header("NPC 锁定框：生命值联动")]
    public Color hpMidColor = new Color(1f, 0.9f, 0.35f, 1f);    // 一半血：黄（比之前更饱和，浅色地面上也看得清）
    public Color hpLowColor = new Color(1f, 0.38f, 0.32f, 1f);   // 没血：红
    [Tooltip("生命为 0 时最大抖动幅度（像素）")]
    public float maxJitter = 3f;
    [Tooltip("生命为 0 时每秒电流闪烁次数")]
    public float maxFlickerRate = 7f;

    [Header("NPC 锁定框：死亡")]
    [Tooltip("四条线从四个角延伸到中心用多久（秒）")]
    public float deathCrossTime = 0.3f;
    [Tooltip("每行文字被划掉用多久（秒）")]
    public float deathStrikeTime = 0.3f;
    [Tooltip("下一行比上一行晚多久开始划（秒）。默认值下十字 + 五行划线正好 0.8 秒播完")]
    public float deathStrikeStagger = 0.05f;
    [Tooltip("动画播完后停留多久（秒）")]
    public float deathHoldTime = 2f;
    [Tooltip("最后淡出用多久（秒）")]
    public float deathFadeTime = 0.4f;

    // 死亡锁定框一共显示多久：动画（十字 + 五行划线）+ 停留 + 淡出
    float DeathShowTime => deathCrossTime + deathStrikeStagger * 4f + deathStrikeTime + deathHoldTime + deathFadeTime;

    [Header("NPC 锁定框：文字底板")]
    public Color textBgColor = new Color(0.04f, 0.045f, 0.05f, 0.82f);
    public Vector2 textBgPadding = new Vector2(6f, 4f);

    Camera _cam;
    RectTransform _canvasRt;

    GameObject _target;      // 正在悬停的 NPC
    NpcView _npc;
    float _hover, _refresh;

    // —— NPC 锁定框 ——
    RectTransform _npcRoot, _npcTextRt;
    readonly RectTransform[] _corners = new RectTransform[4]; // 左上 / 右上 / 左下 / 右下
    readonly RawImage[] _cornerImgs = new RawImage[4];
    TextMeshProUGUI _npcText;
    bool _npcShown;
    float _npcAnim;
    float _hpTarget = 1f, _hpShown = 1f;        // 生命比例（目标 / 显示用，平滑靠近）
    float _glitchTimer, _flickTimer, _flickLeft, _flickAlpha = 1f, _flickBright;
    readonly Vector2[] _cornerJitter = new Vector2[4];
    Vector2 _textJitter;
    Material _npcMat;

    // —— 死亡效果 ——
    readonly RectTransform[] _crossLines = new RectTransform[4];
    readonly RawImage[] _crossImgs = new RawImage[4];
    readonly List<RectTransform> _strikes = new List<RectTransform>();
    readonly List<RawImage> _strikeImgs = new List<RawImage>();
    bool _deathFx;            // 这次显示要画死亡效果（十字线 + 划线）
    float _deathFxT;          // 死亡效果的时间轴（悬停已死亡的 NPC 时直接给一个很大的值 = 画完的样子）
    string _deathId;          // 正在播放死亡效果的 NPC（不用悬停）
    GameObject _deathGo;
    float _deathT = -1f;      // < 0 = 没有在播放
    Bounds _lastBounds;       // NPC 物体淡出销毁后，框停在最后的位置
    readonly HashSet<string> _knownDead = new HashSet<string>();
    bool _deadInit;
    float _deathCheck;
    Color _fxColor = Color.white;
    RectTransform _npcBg;
    Image _npcBgImg;
    Image _npcFrame;                          // 识别框的细边（UiStyle.Frame）
    TMP_Text _npcTag, _cellTag;               // 框左上角的标签（UiStyle.Tag）
    float _fxAlpha = 1f;

    // —— 左下角位置浮窗 ——
    RectTransform _cellRoot, _cellTextRt;
    TextMeshProUGUI _cellText;
    CanvasGroup _cellGroup;
    Image _cellBackdrop;
    Vector2 _cellTarget, _cellSize;   // 目标大小 / 现在显示的大小（平滑靠近）
    float _cellAnim, _cellRefresh;
    Vector2Int _cellCur = new Vector2Int(int.MinValue, int.MinValue);   // 最后指着的格子（鼠标离开地图后保留）

    public static HoverInfo Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("HoverInfo").AddComponent<HoverInfo>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void BuildUI()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70; // 在建造菜单（50）上面
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0f;
        _canvasRt = (RectTransform)transform;

        TMP_FontAsset font = GameFonts.Find();
        BuildNpcFrame(font);
        BuildCellPanel(font);
    }

    // NPC 锁定框：四个发光的角 + 左上角的文字（透明底、淡绿色微光）。
    void BuildNpcFrame(TMP_FontAsset font)
    {
        _npcRoot = NewRect("NpcFrame", transform);
        _npcRoot.anchorMin = _npcRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _npcRoot.sizeDelta = Vector2.zero;
        Texture2D tex = CornerTexture();
        Vector2[] flips = { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
        for (int i = 0; i < 4; i++)
        {
            RectTransform c = NewRect("Corner" + i, _npcRoot);
            c.anchorMin = c.anchorMax = new Vector2(0.5f, 0.5f);
            c.sizeDelta = new Vector2(CornerSize, CornerSize);
            c.pivot = new Vector2(CornerPad / CornerSize, 1f - CornerPad / CornerSize); // 轴心 = 角的拐点
            c.localScale = new Vector3(flips[i].x, flips[i].y, 1f);                      // 翻转出另外三个角
            RawImage img = c.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            _corners[i] = c;
            _cornerImgs[i] = img;
        }

        // 死亡时的四条线（从中心到四个角），和角框同样的发光线条
        for (int i = 0; i < 4; i++)
        {
            RectTransform l = NewRect("DeathLine" + i, _npcRoot);
            l.anchorMin = l.anchorMax = new Vector2(0.5f, 0.5f);
            l.pivot = new Vector2(0f, 0.5f);
            RawImage li = l.gameObject.AddComponent<RawImage>();
            li.texture = LineTexture();
            li.raycastTarget = false;
            l.gameObject.SetActive(false);
            _crossLines[i] = l;
            _crossImgs[i] = li;
        }

        // 文字底板（识别框样式：深色半透明底 + 细边框 + 左上角标签「human : online」），在文字下面。
        // 边框和标签的颜色跟着生命值变（绿 → 黄 → 红），也跟着闪烁
        _npcBg = NewRect("TextBg", _npcRoot);
        _npcBg.anchorMin = _npcBg.anchorMax = new Vector2(0.5f, 0.5f);
        _npcBgImg = _npcBg.gameObject.AddComponent<Image>();
        _npcBgImg.color = textBgColor;
        _npcBgImg.raycastTarget = false;
        _npcFrame = UiStyle.Frame(_npcBg, HudGlow.Green);
        _npcTag = UiStyle.Tag(_npcBg, "human : online", HudGlow.Green);

        _npcTextRt = NewRect("Text", _npcRoot);
        _npcTextRt.anchorMin = _npcTextRt.anchorMax = new Vector2(0.5f, 0.5f);
        _npcTextRt.pivot = new Vector2(0f, 0f);
        _npcText = _npcTextRt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) _npcText.font = font;
        _npcText.fontSize = 17f;
        _npcText.color = HudGlow.Green;
        _npcText.alignment = TextAlignmentOptions.BottomLeft;
        _npcText.textWrappingMode = TextWrappingModes.Normal;
        _npcText.raycastTarget = false;
        // 微光：TMP 的 Underlay（柔和的同色阴影，不偏移）。
        // 改完材质要让 TMP 重算每个字的网格边距，否则光晕被字块边缘切掉，变成一块块半透明底色。
        Material m = textGlow ? _npcText.fontMaterial : null;
        if (m != null)
        {
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(HudGlow.GreenGlow.r, HudGlow.GreenGlow.g, HudGlow.GreenGlow.b, 0.4f));
            m.SetFloat("_UnderlayOffsetX", 0f);
            m.SetFloat("_UnderlayOffsetY", 0f);
            m.SetFloat("_UnderlayDilate", 0f);
            m.SetFloat("_UnderlaySoftness", 0.45f);
            _npcText.extraPadding = true;
            _npcText.UpdateMeshPadding();
            _npcMat = m;
        }
        _npcRoot.gameObject.SetActive(false);
    }

    public const float CornerSize = 32f, CornerPad = 9f, CornerArm = 14f, CornerThick = 2.5f;

    // 角框贴图给别的界面用（建筑完成提示 HudToasts 也是四个角展开 / 收回）。
    public static Texture2D SharedCornerTexture() => CornerTexture();

    // 一个左上角的角框（┌），四周留出发光的位置；颜色和天数数字一样（淡绿 + 微光）。
    static Texture2D _cornerTex;
    static Texture2D CornerTexture()
    {
        if (_cornerTex != null) return _cornerTex;
        const int S = 2;                                        // 2 倍分辨率
        int N = (int)(CornerSize * S);
        float pad = CornerPad * S, arm = CornerArm * S, th = CornerThick * S;
        float top = N - pad;                                    // 贴图 y 向上：拐点在 (pad, N - pad)
        float[] cov = new float[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float h = Overlap(x, x + 1, pad, pad + arm) * Overlap(y, y + 1, top - th, top);   // 横
                float v = Overlap(x, x + 1, pad, pad + th) * Overlap(y, y + 1, top - arm, top);   // 竖
                cov[y * N + x] = Mathf.Min(1f, Mathf.Max(h, v));
            }
        // 画成白色，用 RawImage.color 上色（生命值联动要随时变色）；光晕稍暗一点，染色后显得更饱和
        SegmentPainter.Style st = new SegmentPainter.Style
        {
            r = 1f, g = 1f, b = 1f, gr = 0.85f, gg = 0.85f, gb = 0.85f,
            glow = 0.85f, glowRadius = 6f * S,
        };
        byte[] px = SegmentPainter.Compose(cov, null, N, N, st);
        Color32[] cols = new Color32[N * N];
        for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(px[i * 4], px[i * 4 + 1], px[i * 4 + 2], px[i * 4 + 3]);
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        t.name = "HoverCorner";
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(cols);
        t.Apply(false);
        return _cornerTex = t;
    }

    // 一条横向的发光线（宽度可以随便拉伸）：中间实线 CornerThick 粗，上下留发光。
    static Texture2D _lineTex;
    static Texture2D LineTexture()
    {
        if (_lineTex != null) return _lineTex;
        const int S = 2, W = 4;
        int H = (int)((CornerThick + CornerPad * 2f) * S);
        float c = H * 0.5f, half = CornerThick * S * 0.5f;
        float[] cov = new float[W * H];
        for (int y = 0; y < H; y++)
        {
            float v = Overlap(y, y + 1, c - half, c + half);
            for (int x = 0; x < W; x++) cov[y * W + x] = v;
        }
        SegmentPainter.Style st = new SegmentPainter.Style { r = 1f, g = 1f, b = 1f, gr = 0.85f, gg = 0.85f, gb = 0.85f, glow = 0.85f, glowRadius = 6f * S };
        byte[] px = SegmentPainter.Compose(cov, null, W, H, st);
        Color32[] cols = new Color32[W * H];
        for (int i = 0; i < cols.Length; i++) cols[i] = new Color32(px[i * 4], px[i * 4 + 1], px[i * 4 + 2], px[i * 4 + 3]);
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t.name = "HoverLine";
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(cols);
        t.Apply(false);
        return _lineTex = t;
    }

    static float LineHeight => CornerThick + CornerPad * 2f;

    static float Overlap(float a0, float a1, float b0, float b1) => Mathf.Clamp01(Mathf.Min(a1, b1) - Mathf.Max(a0, b0));

    // NPC 文字：去掉原来各行的颜色，统一淡绿色；原来的灰色副信息改成稍淡一点（保留层次）。
    static readonly System.Text.RegularExpressions.Regex ColorOpen = new System.Text.RegularExpressions.Regex("<color=#?[0-9A-Fa-f]{6,8}>");
    static string GreenText(string s)
    {
        s = ColorOpen.Replace(s, "<alpha=#B8>");
        return s.Replace("</color>", "<alpha=#FF>");
    }

    void SetNpcText(string text, float hp01)
    {
        _hpTarget = Mathf.Clamp01(hp01);
        _npcText.text = GreenText(text);
        Vector2 pref = _npcText.GetPreferredValues(_npcText.text, maxWidth, 0f);
        _npcTextRt.sizeDelta = new Vector2(Mathf.Min(pref.x, maxWidth) + 2f, pref.y);
        if (!_npcShown)
        {
            _npcShown = true;
            _npcAnim = 0f;
            _hpShown = _hpTarget;   // 刚弹出：直接用当前生命，不从满血渐变
            _flickLeft = 0f; _flickAlpha = 1f; _flickBright = 0f;
            _npcRoot.gameObject.SetActive(true);
        }
    }

    // 四个角框住 NPC 图片（屏幕上的范围），文字放在左上角外面；刚出现时从中间展开。
    void PlaceNpc(GameObject go)
    {
        if (!_npcShown || _cam == null) return;
        if (go != null)
        {
            SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
            _lastBounds = sr != null ? sr.bounds : new Bounds(go.transform.position, new Vector3(0.6f, 0.9f, 0f));
        }
        Bounds b = _lastBounds; // 物体已经销毁（死亡淡出后）：停在最后的位置
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, _cam.WorldToScreenPoint(b.min), null, out Vector2 lo)) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, _cam.WorldToScreenPoint(b.max), null, out Vector2 hi)) return;
        lo -= new Vector2(framePadding, framePadding);
        hi += new Vector2(framePadding, framePadding);
        Vector2 center = (lo + hi) * 0.5f;

        _npcAnim = Mathf.Min(1f, _npcAnim + (expandTime > 0f ? Time.unscaledDeltaTime / expandTime : 1f));
        float e = 1f - (1f - _npcAnim) * (1f - _npcAnim) * (1f - _npcAnim); // 缓出：先快后慢
        Vector2[] pts = { new Vector2(lo.x, hi.y), new Vector2(hi.x, hi.y), new Vector2(lo.x, lo.y), new Vector2(hi.x, lo.y) };
        UpdateHpFx(Time.unscaledDeltaTime);
        for (int i = 0; i < 4; i++) _corners[i].anchoredPosition = Vector2.LerpUnclamped(center, pts[i], e) + _cornerJitter[i];

        // 文字：左上角外面；顶上放不下就放到框的下面
        Rect r = _canvasRt.rect;
        Vector2 size = _npcTextRt.sizeDelta;
        float left = Mathf.Lerp(center.x, lo.x, e);
        float topY = Mathf.Lerp(center.y, hi.y, e);
        float botY = Mathf.Lerp(center.y, lo.y, e);
        float th = UiStyle.TagH;                     // 底板上面多出来的标签高度
        bool below = hi.y + 4f + size.y + textBgPadding.y * 2f + th > r.yMax;
        _npcTextRt.pivot = new Vector2(0f, below ? 1f : 0f);
        _npcText.alignment = below ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.BottomLeft;
        float x = Mathf.Clamp(left, r.xMin + 4f + textBgPadding.x, r.xMax - size.x - 4f - textBgPadding.x);
        float gapY = 4f + textBgPadding.y; // 留出底板的边，别压到角框
        _npcTextRt.anchoredPosition = new Vector2(x, below ? botY - gapY - th : topY + gapY) + _textJitter;
        _npcText.alpha = e * _flickAlpha * _fxAlpha;

        // 底板跟着文字（含抖动），四周多留一点；随展开 / 淡出变透明，不跟着闪烁
        _npcBg.pivot = _npcTextRt.pivot;
        _npcBg.anchoredPosition = _npcTextRt.anchoredPosition + new Vector2(-textBgPadding.x, below ? textBgPadding.y + th : -textBgPadding.y);
        _npcBg.sizeDelta = new Vector2(Mathf.Max(size.x + textBgPadding.x * 2f, UiStyle.TagWidth(_npcTag) + 10f),
                                       size.y + textBgPadding.y * 2f + th);
        _npcBgImg.color = new Color(textBgColor.r, textBgColor.g, textBgColor.b, textBgColor.a * e * _fxAlpha);

        // 边框和标签：生命值的颜色，跟着闪烁
        float fa = e * _fxAlpha * _flickAlpha;
        _npcFrame.color = new Color(_fxColor.r, _fxColor.g, _fxColor.b, fa);
        UiStyle.SetTag(_npcTag, NpcTagText(), new Color(_fxColor.r, _fxColor.g, _fxColor.b, fa));
        _npcTag.alpha = fa;

        UpdateDeathFx(center);
    }

    // 锁定框标签：生命 > 75% 在线，> 20% 警告，再低是危险；死了是 lost。
    string NpcTagText()
    {
        if (_deathFx) return "human : lost";
        if (_hpShown > 0.75f) return "human : online";
        return _hpShown > 0.2f ? "human : warning" : "human : critical";
    }

    // 死亡效果：① 四条线从四个角延伸到中心（deathCrossTime）；② 之后每行文字从左到右划一条线（一行比一行晚一点）。
    void UpdateDeathFx(Vector2 center)
    {
        if (!_deathFx)
        {
            foreach (RectTransform l in _crossLines) if (l.gameObject.activeSelf) l.gameObject.SetActive(false);
            foreach (RectTransform l in _strikes) if (l.gameObject.activeSelf) l.gameObject.SetActive(false);
            return;
        }
        float a = _flickAlpha * _fxAlpha;
        Color lineCol = new Color(_fxColor.r, _fxColor.g, _fxColor.b, a);

        // ① 十字线：从四个角往中心延伸（跟着角的抖动走）
        float p = deathCrossTime > 0f ? Mathf.Clamp01(_deathFxT / deathCrossTime) : 1f;
        float ep = 1f - (1f - p) * (1f - p);
        for (int i = 0; i < 4; i++)
        {
            RectTransform l = _crossLines[i];
            Vector2 from = _corners[i].anchoredPosition;
            Vector2 d = center - from;
            float len = d.magnitude * ep;
            bool on = len > 0.5f;
            if (l.gameObject.activeSelf != on) l.gameObject.SetActive(on);
            if (!on) continue;
            l.anchoredPosition = from;
            l.sizeDelta = new Vector2(len, LineHeight);
            l.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _crossImgs[i].color = lineCol;
        }

        // ② 划线：沿每行文字的中线，从左到右
        TMP_TextInfo info = _npcText.textInfo;
        int lines = info != null ? info.lineCount : 0;
        int k = 0;
        for (int i = 0; i < lines && i < info.lineInfo.Length; i++)
        {
            TMP_LineInfo li = info.lineInfo[i];
            if (li.visibleCharacterCount <= 0) continue;
            float x0 = li.lineExtents.min.x, x1 = li.lineExtents.max.x;
            float yc = (li.lineExtents.min.y + li.lineExtents.max.y) * 0.5f;
            float start = deathCrossTime + k * deathStrikeStagger;
            float q = deathStrikeTime > 0f ? Mathf.Clamp01((_deathFxT - start) / deathStrikeTime) : 1f;
            float eq = 1f - (1f - q) * (1f - q);
            RectTransform st = Strike(k);
            bool on = eq > 0.001f;
            if (st.gameObject.activeSelf != on) st.gameObject.SetActive(on);
            k++;
            if (!on) continue;
            st.anchorMin = st.anchorMax = _npcTextRt.pivot;   // TMP 的坐标以文字框的轴心为原点
            st.anchoredPosition = new Vector2(x0 - 2f, yc) + Vector2.zero;
            st.sizeDelta = new Vector2((x1 - x0 + 4f) * eq, LineHeight);
            _strikeImgs[k - 1].color = new Color(_fxColor.r, _fxColor.g, _fxColor.b, _npcText.alpha);
        }
        for (int i = k; i < _strikes.Count; i++) if (_strikes[i].gameObject.activeSelf) _strikes[i].gameObject.SetActive(false);
    }

    RectTransform Strike(int i)
    {
        while (_strikes.Count <= i)
        {
            RectTransform l = NewRect("Strike" + _strikes.Count, _npcTextRt);
            l.pivot = new Vector2(0f, 0.5f);
            RawImage img = l.gameObject.AddComponent<RawImage>();
            img.texture = LineTexture();
            img.raycastTarget = false;
            _strikes.Add(l);
            _strikeImgs.Add(img);
        }
        return _strikes[i];
    }

    // 生命值联动：颜色（绿→黄→红）、故障抖动、电流闪烁。danger = 0（满血）… 1（没血）。
    void UpdateHpFx(float dt)
    {
        _hpShown = Mathf.MoveTowards(_hpShown, _hpTarget, dt * 0.8f); // 掉血 / 回血时颜色平滑变化
        float d = 1f - _hpShown;

        // 颜色：0 → 0.5 绿到黄，0.5 → 1 黄到红（用平滑曲线，过渡不生硬）
        Color col = d < 0.5f ? Color.Lerp(HudGlow.Green, hpMidColor, Mathf.SmoothStep(0f, 1f, d * 2f))
                             : Color.Lerp(hpMidColor, hpLowColor, Mathf.SmoothStep(0f, 1f, (d - 0.5f) * 2f));

        // 电流闪烁：频率随危险程度升高；闪的时候大多是暗一下，偶尔是一下发白的"电弧"
        float rate = maxFlickerRate * Mathf.Pow(d, 1.3f);
        if (_flickLeft > 0f)
        {
            _flickLeft -= dt;
            if (_flickLeft <= 0f) { _flickAlpha = 1f; _flickBright = 0f; }
        }
        else if (rate > 0.01f)
        {
            _flickTimer -= dt;
            if (_flickTimer <= 0f)
            {
                _flickTimer = Random.Range(0.4f, 1.6f) / rate;      // 下一次闪烁（不规则）
                _flickLeft = Random.Range(0.03f, 0.09f);
                if (Random.value < 0.7f) { _flickAlpha = Random.Range(0.15f, 0.55f); _flickBright = 0f; }
                else { _flickAlpha = 1f; _flickBright = Random.Range(0.45f, 0.8f); } // 一下变黑的"断电"闪
                if (Random.value < 0.25f * d) _flickTimer = Random.Range(0.04f, 0.1f); // 危险时常常连闪
            }
        }
        Color baseCol = col;
        col = Color.Lerp(col, Color.black, _flickBright);

        // 故障抖动：幅度随危险程度平滑变大（最大 maxJitter 像素）；隔一小段时间跳一次位置，横向为主，像信号不稳
        float amp = maxJitter * d * d;
        _glitchTimer -= dt;
        if (_glitchTimer <= 0f)
        {
            _glitchTimer = Mathf.Lerp(0.12f, 0.035f, d);
            bool jump = amp > 0.05f && Random.value < Mathf.Lerp(0.25f, 0.9f, d);
            for (int i = 0; i < 4; i++)
                _cornerJitter[i] = jump ? new Vector2(Random.Range(-amp, amp), Random.Range(-amp, amp) * 0.4f) : Vector2.zero;
            _textJitter = jump && Random.value < 0.6f ? new Vector2(Random.Range(-amp, amp) * 1.3f, 0f) : Vector2.zero;
        }
        if (_flickLeft > 0f && _flickAlpha < 1f) _textJitter.x += Random.Range(-amp, amp); // 闪烁那一下顺便错位

        float a = _flickAlpha * _fxAlpha;
        _fxColor = col;
        foreach (RawImage img in _cornerImgs) img.color = new Color(col.r, col.g, col.b, a);
        _npcText.color = new Color(col.r, col.g, col.b, 1f); // 透明度由 PlaceNpc 里的 alpha 控制
        if (_npcMat != null)
        {
            // 绿色时是同色微光；变黄 / 变红后微光逐渐换成深色柔边，浅色地面上也看得清
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.45f, d));
            Color glow = new Color(baseCol.r * 0.75f, baseCol.g * 0.75f, baseCol.b * 0.75f, 0.4f);
            Color shade = new Color(0.05f, 0.03f, 0.02f, 0.65f);
            Color u = Color.Lerp(glow, shade, k);
            _npcMat.SetColor("_UnderlayColor", new Color(u.r, u.g, u.b, u.a * a));
        }
    }

    void HideNpc()
    {
        _deathFx = false;
        _fxAlpha = 1f;
        if (!_npcShown) return;
        _npcShown = false;
        _npcRoot.gameObject.SetActive(false);
    }

    void Update()
    {
        if (_cam == null) _cam = Camera.main;
        GameObject t = null;
        NpcView npc = null;
        bool onMap = false;
        Vector2 sp = Vector2.zero;
        Vector3 wp = Vector3.zero;
        if (_cam != null && Mouse.current != null && !PointerOverUI())
        {
            sp = Mouse.current.position.ReadValue();
            wp = _cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -_cam.transform.position.z));
            wp.z = 0f;
            onMap = true;
            FindTarget(wp, out t, out npc);
        }
        // 正在和某个 NPC 对话：鼠标没指着别的东西时，他的锁定框一直留着（对话窗口的连线就接在框的左上角）
        if (t == null)
        {
            NpcView pinned = ChatPinnedNpc();
            if (pinned != null) { t = pinned.gameObject; npc = pinned; }
        }
        UpdateTarget(t, npc);
        UpdateCell(onMap, wp);
    }

    // 对话窗口开着的那个 NPC（没开 / 他已经不在场景里时返回 null）。
    static NpcView ChatPinnedNpc()
    {
        NpcChatWindow w = NpcChatWindow.Instance;
        if (w == null || !w.IsOpen || string.IsNullOrEmpty(w.CurrentNpcId)) return null;
        NpcMover m = NpcView.GetMover(w.CurrentNpcId);
        return m != null ? m.GetComponent<NpcView>() : null;
    }

    // NPC 的锁定框。
    void UpdateTarget(GameObject t, NpcView npc)
    {
        CheckDeaths();
        if (_deathT >= 0f) { UpdateDeathPin(); return; } // 正在播放死亡效果：盖过悬停

        if (t != _target)
        {
            _target = t;
            _npc = npc;
            _hover = 0f;
            Hide();
        }
        if (_target == null || _npc == null) return;

        _hover += Time.unscaledDeltaTime;
        if (_hover < delay) return;

        _refresh -= Time.unscaledDeltaTime;
        if (!_npcShown || _refresh <= 0f)
        {
            _refresh = 0.25f;
            string text = NpcText(_npc);
            if (string.IsNullOrEmpty(text)) { Hide(); return; }
            SetNpcText(text, NpcHp01(_npc));
            NpcData nd = FindNpc(_npc.npcId);
            if (nd != null && nd.IsDead && !_deathFx) { _deathFx = true; _deathFxT = 99f; } // 已死亡：直接画划掉后的样子
        }
        PlaceNpc(_target);
    }

    // 每 0.2 秒看一次有没有 NPC 刚死（开局就已经死的不算）。
    void CheckDeaths()
    {
        _deathCheck -= Time.unscaledDeltaTime;
        if (_deathCheck > 0f) return;
        _deathCheck = 0.2f;
        if (WorldManager.Instance == null || WorldManager.Instance.world == null || WorldManager.Instance.world.npcs == null) return;
        foreach (NpcData n in WorldManager.Instance.world.npcs)
        {
            if (n == null || !n.IsDead || _knownDead.Contains(n.id)) continue;
            _knownDead.Add(n.id);
            if (_deadInit) StartDeathPin(n.id);
        }
        _deadInit = true;
    }

    void StartDeathPin(string id)
    {
        NpcMover mover = NpcView.GetMover(id);
        if (mover == null) return; // 场景里没有这个 NPC 的物体：不弹
        Hide();
        _target = null;
        _npc = null;
        _deathId = id;
        _deathGo = mover.gameObject;
        _deathT = 0f;
        _refresh = 0f;
    }

    // 死亡锁定框：跟着 NPC（淡出销毁后停在最后的位置），播完十字线和划线，到时间淡出。
    void UpdateDeathPin()
    {
        _deathT += Time.unscaledDeltaTime;
        if (_deathT >= DeathShowTime)
        {
            _deathT = -1f;
            _deathId = null;
            _deathGo = null;
            HideNpc();
            return;
        }
        _refresh -= Time.unscaledDeltaTime;
        if (!_npcShown || _refresh <= 0f)
        {
            _refresh = 0.25f;
            string text = NpcTextById(_deathId);
            if (string.IsNullOrEmpty(text)) { _deathT = -1f; HideNpc(); return; }
            SetNpcText(text, 0f);
        }
        _deathFx = true;
        _deathFxT = _deathT;
        _fxAlpha = deathFadeTime > 0f ? Mathf.Clamp01((DeathShowTime - _deathT) / deathFadeTime) : 1f; // 最后淡出
        PlaceNpc(_deathGo != null ? _deathGo : null);
    }

    // ============ 左下角位置浮窗 ============
    // 一直显示：淡绿标签「location」+ 这一格的信息（CellInfo：地形、资源……，不显示 xy 坐标）。
    // 不用点、不用停：鼠标指到哪一格就立刻显示哪一格；鼠标移到界面上 / 地图外时保留最后一格。
    // 内容行数变了，高度平滑地跟过去（下沿贴着屏幕底，往上长）；游戏开始时淡入一次。

    const float CellPad = 8f;           // 文字离浮窗边缘多远（垫了暗底时才看得出来）
    const float CellGap = 5f;           // 标签和文字之间
    const float CellExpandTime = 0.25f;

    void BuildCellPanel(TMP_FontAsset font)
    {
        _cellRoot = NewRect("CellPanel", transform);
        _cellRoot.anchorMin = _cellRoot.anchorMax = _cellRoot.pivot = Vector2.zero;   // 画布左下角

        // 可选的暗底（默认 0 = 没有底板）
        RectTransform bg = NewRect("Backdrop", _cellRoot);
        bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one;
        bg.offsetMin = bg.offsetMax = Vector2.zero;
        _cellBackdrop = bg.gameObject.AddComponent<Image>();
        _cellBackdrop.color = new Color(textBgColor.r, textBgColor.g, textBgColor.b, 0f);
        _cellBackdrop.raycastTarget = false;
        bg.gameObject.SetActive(false);

        // 标签 + 文字：贴着浮窗的左上角（往上长时跟着上沿走），开始时淡入
        RectTransform content = NewRect("Content", _cellRoot);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = new Vector2(CellPad, -CellPad);
        content.sizeDelta = new Vector2(cellPanelWidth - CellPad * 2f, UiStyle.TagH);
        _cellGroup = content.gameObject.AddComponent<CanvasGroup>();
        _cellGroup.blocksRaycasts = false;
        _cellGroup.interactable = false;
        _cellTag = UiStyle.Tag(content, "location", HudGlow.Green);

        _cellTextRt = NewRect("Text", content);
        _cellTextRt.anchorMin = _cellTextRt.anchorMax = _cellTextRt.pivot = new Vector2(0f, 1f);
        _cellTextRt.anchoredPosition = new Vector2(0f, -(UiStyle.TagH + CellGap));
        _cellText = _cellTextRt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) _cellText.font = font;
        _cellText.fontSize = 15f;
        _cellText.color = HudGlow.Green;
        _cellText.richText = true;
        _cellText.alignment = TextAlignmentOptions.TopLeft;
        _cellText.textWrappingMode = TextWrappingModes.Normal;
        _cellText.raycastTarget = false;
        // 没有底板：给字加一圈柔和的暗边（TMP 的 Underlay），亮的地面上也看得清
        Material m = _cellText.fontMaterial;
        if (m != null)
        {
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.75f));
            m.SetFloat("_UnderlayOffsetX", 0f);
            m.SetFloat("_UnderlayOffsetY", 0f);
            m.SetFloat("_UnderlayDilate", 0.2f);
            m.SetFloat("_UnderlaySoftness", 0.5f);
            _cellText.extraPadding = true;
            _cellText.UpdateMeshPadding();
        }

        RefreshCell();
        _cellSize = _cellTarget;
        AnimateCell(0f);
    }

    void UpdateCell(bool onMap, Vector3 wp)
    {
        float dt = Time.unscaledDeltaTime;
        bool changed = false;
        GridManager g = GridManager.Instance;
        if (onMap && g != null)
        {
            Vector2Int cell = g.WorldToCell(wp);
            if (g.InBounds(cell.x, cell.y) && cell != _cellCur) { _cellCur = cell; changed = true; }
        }
        _cellRefresh -= dt;
        if (changed || _cellRefresh <= 0f) RefreshCell();   // 换了一格立刻刷新；同一格每 0.25 秒刷新一次（资源被采走、切换语言等）
        AnimateCell(dt);
    }

    void RefreshCell()
    {
        _cellRefresh = 0.25f;
        GridManager g = GridManager.Instance;
        bool has = g != null && _cellCur.x != int.MinValue && g.InBounds(_cellCur.x, _cellCur.y);
        string text = has ? CellInfo.Describe(_cellCur, LanguageGuard.IsJp) : null;
        if (string.IsNullOrEmpty(text)) text = L("grid_idle");
        if (UiStyle.TagWidth(_cellTag) < 14f) UiStyle.FitTag(_cellTag);   // 第一次量不出来时再量一次
        if (_cellText.text != text) _cellText.text = text;

        float inner = Mathf.Max(60f, cellPanelWidth - CellPad * 2f);
        float h = Mathf.Ceil(_cellText.GetPreferredValues(text, inner, 0f).y);
        if (h < 14f) h = 19f * text.Split('\n').Length;              // 量不出来：按行数估
        _cellTextRt.sizeDelta = new Vector2(inner, h);
        float w = Mathf.Max(cellPanelWidth, UiStyle.TagWidth(_cellTag) + CellPad * 2f);
        _cellTarget = new Vector2(w, CellPad * 2f + UiStyle.TagH + CellGap + h);
    }

    // 大小平滑靠近目标；刚出现时淡入。
    void AnimateCell(float dt)
    {
        _cellAnim = Mathf.Min(1f, _cellAnim + dt / CellExpandTime);
        float e = 1f - (1f - _cellAnim) * (1f - _cellAnim) * (1f - _cellAnim);   // 缓出
        _cellSize = Vector2.Lerp(_cellSize, _cellTarget, 1f - Mathf.Exp(-18f * dt));
        _cellRoot.anchoredPosition = cellPanelMargin;
        _cellRoot.sizeDelta = _cellSize;
        _cellGroup.alpha = e;
        float ba = cellPanelBackdrop * e;
        bool bOn = ba > 0.001f;
        if (_cellBackdrop.gameObject.activeSelf != bOn) _cellBackdrop.gameObject.SetActive(bOn);
        if (bOn) _cellBackdrop.color = new Color(textBgColor.r, textBgColor.g, textBgColor.b, ba);
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;

    // ============ 找悬停的对象 ============

    // 只找 NPC（建筑 / 资源的悬停信息框已经去掉；地形、资源看左下角的坐标浮窗）。
    void FindTarget(Vector3 wp, out GameObject target, out NpcView npc)
    {
        target = null;
        npc = null;
        foreach (Collider2D h in Physics2D.OverlapPointAll(wp))
        {
            if (h == null) continue;
            NpcView v = h.GetComponentInParent<NpcView>();
            if (v != null && !string.IsNullOrEmpty(v.npcId)) { npc = v; target = v.gameObject; return; }
        }
    }

    bool PointerOverUI()
    {
        if (EventSystem.current == null || Mouse.current == null) return false;
        PointerEventData data = new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, results);
        return results.Count > 0;
    }

    // ============ 文字 ============

    static float NpcHp01(NpcView view)
    {
        NpcData n = FindNpc(view.npcId);
        return n != null ? Mathf.Clamp01(n.health / 100f) : 1f;
    }

    static string NpcText(NpcView view) => NpcTextById(view.npcId);

    static string NpcTextById(string id)
    {
        NpcData n = FindNpc(id);
        if (n == null) return null;
        bool jp = LanguageGuard.IsJp;
        string doing;
        if (n.IsDead) doing = "<color=#FF6B6B>" + (jp ? "死亡" : "已死亡") + "</color>";
        else if (n.isBroken) doing = "<color=#C77DFF>" + (jp ? "人格崩壊" : "人格崩解") + "</color>";
        else if (!string.IsNullOrEmpty(n.currentAction)) doing = n.currentAction;
        else doing = jp ? "待機中" : "空闲";

        string s = "<b>" + n.npcName + "</b>";
        if (!string.IsNullOrEmpty(n.profession)) s += "  <size=80%><color=#9AA5B8>" + n.profession + "</color></size>";
        // 领导 / 今天的分工（NpcSociety）
        string roleTag = NpcSociety.IsLeader(n) ? NpcSociety.RoleName("leader") : "";
        if (NpcSociety.HasRole(n)) roleTag += (roleTag.Length > 0 ? "・" : "") + NpcSociety.RoleName(n.role);
        if (roleTag.Length > 0) s += "  <size=80%>[" + roleTag + "]</size>";
        s += "\n" + (jp ? "行動：" : "正在：") + doing;
        // 饥饿值 / 水分：100 = 不饿 / 不渴（死亡时也显示，死亡效果要把这几行划掉）
        s += "\n<size=82%><color=#C8CFDC>" + (jp ? "生命 " : "生命 ") + Mathf.RoundToInt(Mathf.Max(0f, n.health)) +
             (jp ? "　満腹 " : "　饥饿 ") + Mathf.RoundToInt(n.satiety) + "</color></size>";
        s += "\n<size=82%><color=#C8CFDC>" + (jp ? "水分 " : "水分 ") + Mathf.RoundToInt(n.water) +
             (jp ? "　体力 " : "　体力 ") + Mathf.RoundToInt(n.energy) + "</color>";
        // 安全感：低于他自己的底线时标黄（"不安"），这时他会自己想办法（NpcSecurity / NpcIntentBrain）
        bool uneasy = !n.IsDead && NpcSecurity.Insecure(n);
        s += (jp ? "<color=#C8CFDC>　安心感 </color>" : "<color=#C8CFDC>　安全感 </color>") +
             (uneasy ? "<color=#FFE36A>" + Mathf.RoundToInt(n.security) + (jp ? "（不安）" : "（不安）") + "</color>"
                     : "<color=#C8CFDC>" + Mathf.RoundToInt(n.security) + "</color>") + "</size>";
        // 身上带着什么（物品栏 NpcInventory）
        if (!n.IsDead) s += "\n<size=82%><color=#8E9490>" + (jp ? "所持 " : "携带 ") + "</color><color=#C8CFDC>" + NpcInventory.Describe(n, jp) + "</color></size>";
        if (n.IsDead) s += "\n<size=82%>" + (jp ? "バイタル反応なし" : "无生命体征") + "</size>";
        else
        {
            // 状态词条（濒死 / 受伤 / 生病 / 饥饿 / 口渴 / 疲惫……）
            List<HealthTag> tags = NpcHealth.Tags(n);
            if (tags.Count == 0) s += "\n<size=82%>" + Good(jp ? "健康" : "健康") + "</size>";
            else
            {
                List<string> names = new List<string>();
                foreach (HealthTag t in tags) names.Add("<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(NpcHealth.TagColor(t), Color.white, 0.35f)) + ">" + NpcHealth.TagName(n, t, jp) + "</color>");
                s += "\n<size=82%>" + string.Join("・", names) + "</size>";
            }
        }
        return s;
    }

    static string Good(string s) => "<color=#74DB8C>" + s + "</color>";

    static NpcData FindNpc(string id)
    {
        if (WorldManager.Instance == null || WorldManager.Instance.world == null) return null;
        foreach (NpcData n in WorldManager.Instance.world.npcs) if (n.id == id) return n;
        return null;
    }

    void Hide() => HideNpc();

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}

```

---

## CellInfo.cs
路径：`Assets/Scripts/CellInfo.cs`

```csharp
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// ============================================================================
// 格子信息（左下角一直显示的位置浮窗「location」，HoverInfo 负责显示）。
// 浮窗里的每一行由一个「信息提供者」(ICellInfoProvider) 写：第一行 xy 坐标（在标签下面），然后是地形 / 资源（TerrainCellInfo），
// 以后加地形 / 资源 / 危险度……只要新写一个提供者并注册，不用改浮窗本身：
//
//   public class TerrainInfoProvider : ICellInfoProvider
//   {
//       public int Order => 10;                                   // 排在坐标（0）后面
//       public void Append(Vector2Int cell, CellInfoBuilder b, bool jp)
//       {
//           TerrainType t = TerrainMap.Get(cell);                // 你的地形数据
//           b.Line(jp ? "地形" : "地形", t.Name(jp));               // 一行：标签 + 内容
//           if (t.moveCost > 1f) b.Line(jp ? "移動" : "移动", "-" + ((t.moveCost - 1f) * 100f).ToString("0") + "%", "#FFB060");
//       }
//   }
//   // 游戏开始时注册一次（例如地形系统的 Awake 里）：
//   CellInfo.Register(new TerrainInfoProvider());
//
// 坐标系：x = 列（从左往右 0 起），y = 行（从下往上 0 起），和 GridManager 的格子坐标一致。
// 玩家在对话里说 "去 6,7" / "(6,7)" / "x6 y7" 都能认出来（GridManager.LabelToCell）。
// ============================================================================
public interface ICellInfoProvider
{
    int Order { get; }                                          // 越小越靠上
    void Append(Vector2Int cell, CellInfoBuilder b, bool jp);   // 往浮窗里写这一格的信息（没有就什么都不写）
}

// 写浮窗内容的小工具：统一"标签 + 内容"的排版。
public class CellInfoBuilder
{
    readonly StringBuilder _sb = new StringBuilder();

    public bool IsEmpty => _sb.Length == 0;

    // 一行：灰色标签 + 内容（可指定内容颜色，如 "#FFB060"）。
    public void Line(string label, string value, string valueColor = null)
    {
        if (_sb.Length > 0) _sb.Append('\n');
        if (!string.IsNullOrEmpty(label)) _sb.Append("<color=#9AA5B8>").Append(label).Append("</color>  ");
        if (!string.IsNullOrEmpty(valueColor)) _sb.Append("<color=").Append(valueColor).Append('>').Append(value).Append("</color>");
        else _sb.Append(value);
    }

    // 一行自由文字（已带富文本也可以）。
    public void Raw(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (_sb.Length > 0) _sb.Append('\n');
        _sb.Append(text);
    }

    public override string ToString() => _sb.ToString();
}

public static class CellInfo
{
    static readonly List<ICellInfoProvider> _providers = new List<ICellInfoProvider>();
    static bool _defaults;

    public static void Register(ICellInfoProvider p)
    {
        EnsureDefaults();
        if (p == null || _providers.Contains(p)) return;
        _providers.Add(p);
        _providers.Sort((a, b) => a.Order.CompareTo(b.Order));
    }

    public static void Unregister(ICellInfoProvider p) { _providers.Remove(p); }

    // 这一格的浮窗内容（地图外返回空字符串）。
    public static string Describe(Vector2Int cell, bool jp)
    {
        EnsureDefaults();
        GridManager g = GridManager.Instance;
        if (g == null || !g.InBounds(cell.x, cell.y)) return "";
        CellInfoBuilder b = new CellInfoBuilder();
        foreach (ICellInfoProvider p in _providers)
        {
            try { p.Append(cell, b, jp); }
            catch (System.Exception e) { Debug.LogWarning("[CellInfo] " + p.GetType().Name + " 出错：" + e.Message); }
        }
        return b.ToString();
    }

    static void EnsureDefaults()
    {
        if (_defaults) return;
        _defaults = true;
        _providers.Add(new CoordinateInfoProvider());   // 第一行：xy 坐标（显示在「location」标签下面）
        _providers.Sort((a, b) => a.Order.CompareTo(b.Order));
    }
}

// 默认提供者：xy 坐标。
public class CoordinateInfoProvider : ICellInfoProvider
{
    public int Order => 0;

    public void Append(Vector2Int cell, CellInfoBuilder b, bool jp)
    {
        b.Raw("<color=#9AA5B8>X</color> <b>" + cell.x + "</b>　<color=#9AA5B8>Y</color> <b>" + cell.y + "</b>");
    }
}

```

---

## NpcChatWindow.cs
路径：`Assets/Scripts/NpcChatWindow.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

// NPC 专属对话窗口（运行时自建 UI，不用在场景里摆）。
// 点场景里的 NPC / 幸存者列表 / 日志里的名字 → 弹出这个 NPC 的对话窗口：
//   上方标题栏：「会話 — 名字（职业）」，右边是 正気（精神状态）和 信頼（信任度）；
//   中间：他自己的聊天记录（来自 NpcMemory）——NPC 的话是左边的灰色气泡，玩家的话是右边的绿框气泡，
//         系统消息（开始行动、转交给别人……）是居中的绿色「>> 」行；
//   下方：「> 」开头的输入框，Enter 发送。
// 外观用 UiStyle 那一套（"ABA 监控终端"）：深色底、淡绿色细边框、左上角实心标签「comm_link : 名字」，
//   NPC 的气泡是灰框 + 灰色名字标签，玩家的气泡是绿框 + 绿色「AI」标签，系统行是等宽字体的「>> 」。
// 打开动画：从这个 NPC 锁定框的左上角伸出一条线 → 线到达窗口的右上角后转成水平、往左变成窗口的上沿
//           → 窗口从这条线往下展开。
// 连线：展开后，锁定框 → 窗口右上角的那条线一直保留，跟着 NPC 和窗口移动（NPC 在屏幕外时连到屏幕边上）。
//       点这条线：镜头锁定这个 NPC，把他放在画面中心并一直跟随；再点一次、手动移动镜头或关窗口就解除。
// 操作：Enter 发送、Esc 先退出输入再关窗口、Y 重新打开上次的窗口；拖窗口可以挪动（拖不出屏幕）。
// 窗口只负责显示和输入；玩家发出的话交给 NpcAgent 处理（OnPlayerMessage）。
// 计划文件：NPC 交来的 / 玩家发出去的建造蓝图显示成一张文件卡片（缩略图 + 名称 + 内容 + 签名 + 状态），
//           点一下在蓝图规划里打开（批准 / 不允许 / 修改）；蓝图状态变了卡片跟着变色。
public class NpcChatWindow : MonoBehaviour
{
    public static NpcChatWindow Instance { get; private set; }

    // 输入框是否正在打字（其他系统据此屏蔽快捷键，见 ChatManager.InputFocused）。
    public static bool InputFocused => Instance != null && Instance.IsOpen && Instance._input != null && Instance._input.isFocused;

    // 玩家在窗口里发了一句话：(npcId, 内容)。
    public event Action<string, string> OnPlayerMessage;

    // 某个 NPC 的窗口被关掉 / 换成了别人（日志里点过变灰的名字据此恢复颜色）。
    public static event Action<string> OnNpcClosed;

    [Header("外观")]
    public TMP_FontAsset font;                              // 不拖会自动借用 NPC 列表等面板的中日文字体
    public Vector2 windowSize = new Vector2(440f, 560f);
    public Vector2 defaultPosition = new Vector2(350f, 16f); // 窗口左下角离屏幕左下角的位置（左上角抽屉的右边）
    public int maxShown = 60;                               // 窗口里最多显示多少条（完整记录在档案文件里）

    [Header("打开动画（秒）")]
    [Tooltip("线从锁定框左上角伸到窗口右上角")]
    public float lineTime = 0.16f;
    [Tooltip("线转成水平、往左变成窗口上沿")]
    public float edgeTime = 0.16f;
    [Tooltip("窗口从上沿往下展开")]
    public float unfoldTime = 0.2f;

    public bool IsOpen => _window != null && _window.gameObject.activeSelf;
    public string CurrentNpcId { get; private set; }
    public string LastNpcId { get; private set; }

    Canvas _canvas;
    RectTransform _canvasRt, _window, _body;
    CanvasGroup _windowGroup;
    TMP_Text _thinking, _placeholder, _status, _headerTag;
    ScrollRect _scroll;
    RectTransform _scrollRt, _content;
    TMP_InputField _input;
    readonly HashSet<string> _thinkingIds = new HashSet<string>();
    int _scrollFrames;
    float _statusTimer;

    // —— 打开动画 ——
    RectTransform _segLine, _segEdge;   // 连线（锁定框 → 窗口右上角，展开后一直保留）和水平线（窗口上沿）
    Image _lineGlow;
    TMP_Text _trackLabel;               // 镜头跟随时，连线的 NPC 那头显示「[ TRACKING ]」
    bool _lineHover;
    bool _animating;
    float _animT;
    bool _hasOrigin;
    Vector2 _origin, _tl, _tr;          // 都是"画布左下角为原点"的坐标

    const float HeaderH = 28f;
    const float NameTagSize = 16f;                  // 标题标签（名字）的字号，标签高 = 字号 + 7
    const float InputH = 36f;
    const float Pad = 10f;
    const float InvH = 40f;                         // 物品栏一行（标题栏下面）的高度
    const float MsgFont = 15f;

    static readonly Color Green = new Color(0.72f, 1f, 0.78f, 1f);          // 和天数数字、锁定框同色
    static readonly Color PanelColor = new Color(0.055f, 0.063f, 0.067f, 0.94f);
    static readonly Color HeaderColor = new Color(0.085f, 0.095f, 0.1f, 1f);
    static readonly Color NpcBubble = new Color(0.1f, 0.108f, 0.112f, 1f);
    static readonly Color PlayerBubble = new Color(0.05f, 0.075f, 0.06f, 1f);
    static readonly Color SystemColor = new Color(0.6f, 0.92f, 0.68f, 1f);

    // 确保场景里有一个窗口（没有就创建）。
    public static NpcChatWindow Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("NpcChatWindow").AddComponent<NpcChatWindow>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (font == null) font = GameFonts.Find();
        Build();
        _window.gameObject.SetActive(false);
        NpcChat.OnPosted += HandlePosted;
        LocalizationManager.OnLanguageChanged += RefreshTexts;
        BlueprintSystem.OnChanged += RefreshPlanCards;
    }

    void OnDestroy()
    {
        NpcChat.OnPosted -= HandlePosted;
        LocalizationManager.OnLanguageChanged -= RefreshTexts;
        BlueprintSystem.OnChanged -= RefreshPlanCards;
        if (Instance == this) Instance = null;
    }

    // ============ 打开 / 关闭 ============

    // 打开和某个 NPC 的对话窗口（已经开着别人的，就换成这个人，并从他的锁定框重新播一次打开动画）。
    public void Open(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return;
        string previous = IsOpen ? CurrentNpcId : null;
        if (previous != null && previous != npcId && OnNpcClosed != null) OnNpcClosed(previous);
        if (previous != null && previous != npcId) StopTracking(); // 换人了：镜头不再跟着上一个人

        CurrentNpcId = npcId;
        LastNpcId = npcId;
        _window.gameObject.SetActive(true);
        RefreshHeader();
        RebuildMessages();
        RefreshThinking();
        StartOpenAnimation(npcId);
        FocusInput();
    }

    // 重新打开上次的窗口（没有就找第一个活着的 NPC）。
    public void OpenLast()
    {
        string id = LastNpcId;
        if (string.IsNullOrEmpty(id) && WorldManager.Instance != null)
            foreach (NpcData n in WorldManager.Instance.world.npcs)
                if (!n.IsDead) { id = n.id; break; }
        if (!string.IsNullOrEmpty(id)) Open(id);
    }

    public void Close()
    {
        StopAnimation();
        StopTracking();
        _segLine.gameObject.SetActive(false);
        _trackLabel.gameObject.SetActive(false);
        if (_input != null) _input.DeactivateInputField();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _window.gameObject.SetActive(false);
        string closed = CurrentNpcId;
        CurrentNpcId = null;
        if (!string.IsNullOrEmpty(closed) && OnNpcClosed != null) OnNpcClosed(closed);
    }

    // 在输入栏末尾插入一段文字（点地图格子时插入格子编号用）。窗口没开返回 false。
    public bool AppendToInput(string s)
    {
        if (!IsOpen || _input == null || string.IsNullOrEmpty(s)) return false;
        _input.text = string.IsNullOrEmpty(_input.text) ? s : _input.text + " " + s;
        FocusInput();
        _input.caretPosition = _input.text.Length;
        return true;
    }

    // 显示/隐藏"某某在想……"（等 LLM 回复时）。
    public void SetThinking(string npcId, bool on)
    {
        if (string.IsNullOrEmpty(npcId)) return;
        if (on) _thinkingIds.Add(npcId); else _thinkingIds.Remove(npcId);
        RefreshThinking();
    }

    // ============ 每帧 ============

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (IsOpen && kb.escapeKey.wasPressedThisFrame)
            {
                if (_input.isFocused) { _input.DeactivateInputField(); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }
                else Close();
            }
            else if (kb.yKey.wasPressedThisFrame && !ChatManager.InputFocused && !IsAnyInputSelected())
            {
                if (!IsOpen) OpenLast();
                else FocusInput();
            }
        }

        if (IsOpen)
        {
            if (_animating) TickAnimation(Time.unscaledDeltaTime);
            _statusTimer -= Time.unscaledDeltaTime;
            if (_statusTimer <= 0f) { _statusTimer = 0.25f; RefreshHeader(); }
        }
    }

    void LateUpdate()
    {
        // 新消息加进来后，布局要一两帧才算准，这几帧都把滚动条拉到底。
        if (_scrollFrames > 0 && _scroll != null)
        {
            _scrollFrames--;
            Canvas.ForceUpdateCanvases();
            _scroll.verticalNormalizedPosition = 0f;
        }
        if (IsOpen && !_animating) UpdateTether();
    }

    // 别的输入框（如果有）正被选中时，不抢 Y 键。
    static bool IsAnyInputSelected()
    {
        if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null) return false;
        return EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null;
    }

    // ============ 打开动画 ============

    void StartOpenAnimation(string npcId)
    {
        // 先按完整大小摆好、限制在屏幕内，再记下左上角 / 右上角
        _window.sizeDelta = windowSize;
        UiWindowDragger.ClampInside(_window);
        _tl = _window.anchoredPosition;                 // 窗口轴心在左上角，锚点在画布左下角
        _tr = _tl + new Vector2(windowSize.x, 0f);
        _hasOrigin = TryGetLockOnCorner(npcId, out _origin) && (_origin - _tr).sqrMagnitude > 16f;

        _animT = 0f;
        _animating = true;
        _window.sizeDelta = new Vector2(windowSize.x, 0f);
        _windowGroup.alpha = 0f;
        _windowGroup.blocksRaycasts = false;
        _segLine.gameObject.SetActive(false);
        _segEdge.gameObject.SetActive(false);
        TickAnimation(0f);
    }

    void TickAnimation(float dt)
    {
        _animT += dt;
        float a = _hasOrigin ? Mathf.Max(0.0001f, lineTime) : 0f;   // 没有起点：跳过斜线这一段
        float b = Mathf.Max(0.0001f, edgeTime);
        float c = Mathf.Max(0.0001f, unfoldTime);
        float t = _animT;

        if (t < a)
        {
            // ① 线从锁定框左上角伸向窗口右上角
            float p = EaseOut(t / a);
            SetSegment(_segLine, _origin, Vector2.Lerp(_origin, _tr, p));
            _segEdge.gameObject.SetActive(false);
            return;
        }
        t -= a;
        if (_hasOrigin) SetSegment(_segLine, _origin, _tr);   // 连线留着，不消失
        else _segLine.gameObject.SetActive(false);
        if (t < b)
        {
            // ② 到了右上角拐成水平，往左伸到左上角，变成窗口上沿
            float q = EaseInOut(t / b);
            SetSegment(_segEdge, _tr, Vector2.Lerp(_tr, _tl, q));
            return;
        }
        t -= b;
        SetSegment(_segEdge, _tr, _tl);
        _windowGroup.alpha = 1f;
        if (t < c)
        {
            // ③ 窗口从上沿往下展开（里面的内容不动，被窗口边缘逐渐露出来）
            float h = windowSize.y * EaseOut(t / c);
            _window.sizeDelta = new Vector2(windowSize.x, h);
            return;
        }
        FinishAnimation();
    }

    void FinishAnimation()
    {
        _animating = false;
        _window.sizeDelta = windowSize;
        _windowGroup.alpha = 1f;
        _windowGroup.blocksRaycasts = true;
        _segEdge.gameObject.SetActive(false);   // 上沿交给窗口自己的边框；连线由 UpdateTether 每帧更新
        _scrollFrames = 3;
    }

    // ============ 连线（锁定框 → 窗口右上角）============

    // 每帧：一头跟着 NPC 的锁定框左上角，一头跟着窗口右上角（窗口被拖动也跟着）。
    void UpdateTether()
    {
        bool tracking = IsTracking();
        if (!TryGetLockOnCorner(CurrentNpcId, out Vector2 from))
        {
            // NPC 不在了（死亡被移除等）：收起连线
            _segLine.gameObject.SetActive(false);
            _trackLabel.gameObject.SetActive(false);
            if (tracking) StopTracking();
            return;
        }
        Vector2 tr = _window.anchoredPosition + new Vector2(_window.sizeDelta.x, 0f);
        SetSegment(_segLine, from, tr);

        // 鼠标指着 / 正在跟随：线变粗、光变亮，表示可以点
        bool strong = _lineHover || tracking;
        _segLine.sizeDelta = new Vector2(_segLine.sizeDelta.x, strong ? 3f : 2f);
        _lineGlow.color = new Color(Green.r, Green.g, Green.b, strong ? 0.35f : 0.18f);

        _trackLabel.gameObject.SetActive(tracking);
        if (tracking) _trackLabel.rectTransform.anchoredPosition = from + new Vector2(0f, 6f);
    }

    // 点连线：镜头锁定 / 解锁这个 NPC。
    public void OnTetherClicked()
    {
        CameraController cam = CameraController.Ensure();
        NpcMover mover = NpcView.GetMover(CurrentNpcId);
        if (cam == null || mover == null) return;
        if (cam.IsFollowing(mover.transform)) cam.StopFollow();
        else cam.Follow(mover.transform);
    }

    public void OnTetherHover(bool on) { _lineHover = on; }

    bool IsTracking()
    {
        CameraController cam = CameraController.Instance;
        NpcMover mover = NpcView.GetMover(CurrentNpcId);
        return cam != null && mover != null && cam.IsFollowing(mover.transform);
    }

    // 关窗口 / 换人时：如果镜头正跟着这个人，就解除。
    void StopTracking()
    {
        if (IsTracking()) CameraController.Instance.StopFollow();
    }

    void StopAnimation()
    {
        if (_animating) FinishAnimation();
    }

    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // 把一条线段摆到 from → to（线段的轴心在左端，按角度旋转）。
    static void SetSegment(RectTransform seg, Vector2 from, Vector2 to)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        bool on = len > 0.5f;
        if (seg.gameObject.activeSelf != on) seg.gameObject.SetActive(on);
        if (!on) return;
        seg.anchoredPosition = from;
        seg.sizeDelta = new Vector2(len, seg.sizeDelta.y);
        seg.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    // 这个 NPC 锁定框的左上角（画布左下角为原点）。NPC 不在场景里 / 在镜头后面时返回 false。
    bool TryGetLockOnCorner(string npcId, out Vector2 pos)
    {
        pos = Vector2.zero;
        Camera cam = Camera.main;
        NpcMover mover = NpcView.GetMover(npcId);
        if (cam == null || mover == null) return false;
        SpriteRenderer sr = mover.GetComponentInChildren<SpriteRenderer>();
        Bounds bounds = sr != null ? sr.bounds : new Bounds(mover.transform.position, new Vector3(0.6f, 0.9f, 0f));
        Vector3 sp = cam.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.max.y, 0f));
        if (sp.z < 0f) return false;

        // 锁定框比 NPC 图片大一圈（HoverInfo.framePadding，按 1920 宽的画布算）→ 换算成屏幕像素
        float padUnits = HoverInfo.Instance != null ? HoverInfo.Instance.framePadding : 6f;
        float padPx = padUnits * Screen.width / 1920f;
        sp += new Vector3(-padPx, padPx, 0f);

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, sp, null, out Vector2 local)) return false;
        Rect r = _canvasRt.rect;
        pos = local - r.min;                                           // 换成"左下角为原点"
        pos.x = Mathf.Clamp(pos.x, 0f, r.width);                      // 在屏幕外：从屏幕边上出发
        pos.y = Mathf.Clamp(pos.y, 0f, r.height);
        return true;
    }

    // ============ 标题栏 ============

    void RefreshHeader()
    {
        NpcData npc = Npc(CurrentNpcId);
        if (npc == null) return;
        _status.text = "<color=#8E9490>" + L("stat_sanity") + " :</color> " + MentalTag(npc) +
                       "　<color=#8E9490>" + L("stat_trust") + " :</color> <color=#B8FFC7>" + Mathf.RoundToInt(npc.playerTrust) + "</color>";
        // 标签里直接写名字（不显示职业）；死了换成灰色的 signal_lost
        UiStyle.SetTag(_headerTag, (npc.IsDead ? "signal_lost : " : "comm_link : ") + npc.npcName, npc.IsDead ? UiStyle.Gray : UiStyle.Green);
        RefreshInventory();
    }

    static string MentalTag(NpcData n)
    {
        if (n.IsDead) return "<color=#8C8C8C>" + L("chatwin_dead") + "</color>";
        switch (MentalState.GetLevel(n))
        {
            case SanityLevel.Dazed:         return "<color=#FFE36A>" + L("mental_dazed") + "</color>";
            case SanityLevel.Hallucinating: return "<color=#C080FF>" + L("mental_halluc") + "</color>";
            case SanityLevel.Broken:        return "<color=#FF6A60>" + L("mental_broken") + "</color>";
            default:                        return "<color=#B8FFC7>" + L("mental_lucid") + "</color>";
        }
    }

    // ============ 消息 ============

    void HandlePosted(string npcId, ChatEntry e)
    {
        if (!IsOpen || npcId != CurrentNpcId || e == null) return;
        if (e.Role == ChatRole.Other) return; // 和别的 NPC 的闲聊只记在档案里，不显示在这个窗口
        AddLine(e);
        RefreshHeader();
    }

    void RebuildMessages()
    {
        _cards.Clear();
        for (int i = _content.childCount - 1; i >= 0; i--)
        {
            Transform c = _content.GetChild(i);
            if (_thinking != null && c == _thinking.transform) continue;
            c.SetParent(null);
            Destroy(c.gameObject);
        }
        List<ChatEntry> all = NpcMemory.All(CurrentNpcId);
        List<ChatEntry> shown = new List<ChatEntry>();
        for (int i = all.Count - 1; i >= 0 && shown.Count < maxShown; i--)
            if (all[i].Role != ChatRole.Other) shown.Insert(0, all[i]);
        foreach (ChatEntry e in shown) AddLine(e, false);
        ScrollToBottom();
    }

    // 内容区的宽度（窗口宽 - 滚动区两边 - 排版留白）。
    float ContentWidth => windowSize.x - 16f - 16f;

    void AddLine(ChatEntry e, bool scroll = true)
    {
        switch (e.Role)
        {
            case ChatRole.Player: AddBubble(L("chatwin_you"), Quote(e.text), true); break;
            case ChatRole.Npc:    AddBubble(e.speaker, Quote(e.text), false); break;
            default:
                if (BlueprintSystem.TryParseMarker(e.text, out string bpId)) AddPlanCard(bpId);   // 计划文件
                else AddSystemLine(e.text);
                break;
        }
        if (_thinking != null) _thinking.transform.SetAsLastSibling();

        // 超出显示上限：删最旧的一条（完整记录仍在档案文件里）
        int lines = _content.childCount - (_thinking != null ? 1 : 0);
        if (lines > maxShown)
        {
            Transform oldest = _content.GetChild(0);
            if (_thinking != null && oldest == _thinking.transform) oldest = _content.GetChild(1);
            oldest.SetParent(null);
            Destroy(oldest.gameObject);
        }
        if (scroll) ScrollToBottom();
    }

    // 台词加上引号（日语「」，中文“”）；本来就带引号的不重复加。
    static string Quote(string s)
    {
        s = (s ?? "").Trim();
        if (s.Length == 0) return s;
        char f = s[0];
        if (f == '「' || f == '“' || f == '"' || f == '『') return s;
        return LanguageGuard.IsJp ? "「" + s + "」" : "“" + s + "”";
    }

    // 一条对话：识别框式的气泡，左上角贴着说话人的标签。NPC 靠左（灰框 + 灰标签），玩家靠右（绿框 + 「AI」标签）。
    void AddBubble(string speaker, string text, bool player)
    {
        float width = ContentWidth;
        float maxBubble = Mathf.Round(width * 0.86f);
        const float padX = 12f, padY = 8f;

        RectTransform item = NewRect("Msg", _content);
        LayoutElement le = item.gameObject.AddComponent<LayoutElement>();

        RectTransform bubble = NewRect("Bubble", item);
        Image bg = bubble.gameObject.AddComponent<Image>();
        bg.color = player ? PlayerBubble : NpcBubble;
        bg.raycastTarget = false;
        UiStyle.Frame(bubble, player ? Green : UiStyle.Gray, 1.2f);
        TMP_Text tag = UiStyle.Tag(bubble, player ? "AI" : (speaker ?? ""), player ? Green : UiStyle.Gray, 12f);

        TextMeshProUGUI t = NewText(bubble, "Text", MsgFont, TextAlignmentOptions.TopLeft);
        t.richText = true;
        t.color = UiStyle.TextMain;
        t.text = "<noparse>" + text + "</noparse>";

        // 气泡大小：短句按实际宽度，长句到最大宽度后换行；至少比标签宽一点
        float maxText = maxBubble - padX * 2f;
        float textW = Mathf.Min(Mathf.Ceil(t.GetPreferredValues(t.text).x) + 2f, maxText);
        float textH = Mathf.Ceil(t.GetPreferredValues(t.text, textW, 0f).y);
        float tagH = 12f + 7f;
        float bw = Mathf.Max(textW + padX * 2f, UiStyle.TagWidth(tag) + 24f);
        float bh = tagH + 4f + textH + padY * 2f;

        bubble.anchorMin = bubble.anchorMax = bubble.pivot = new Vector2(player ? 1f : 0f, 1f);
        bubble.anchoredPosition = new Vector2(player ? -2f : 2f, -2f);
        bubble.sizeDelta = new Vector2(bw, bh);
        Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(padX, padY), new Vector2(-padX, -(padY + tagH + 4f)));

        le.preferredHeight = bh + 4f;
    }

    // 系统消息：居中的绿色小字，前面加「>> 」（原文两边的括号去掉）。
    void AddSystemLine(string text)
    {
        string s = (text ?? "").Trim();
        if (s.Length >= 2 && (s[0] == '（' || s[0] == '(') && (s[s.Length - 1] == '）' || s[s.Length - 1] == ')'))
            s = s.Substring(1, s.Length - 2);
        TextMeshProUGUI t = NewText(_content, "System", 13f, TextAlignmentOptions.Top);
        t.font = UiStyle.Mono;
        t.richText = true;
        t.color = SystemColor;
        t.text = "<noparse>>> " + s + "</noparse>";
    }

    // ============ 计划文件（建造蓝图）卡片 ============

    class PlanCard
    {
        public string id;
        public RectTransform root;
        public Image bg, frame;
        public TMP_Text tag, title, info, status, open;
        public bool hover;
    }

    readonly List<PlanCard> _cards = new List<PlanCard>();
    static readonly Color PlanBg = new Color(0.035f, 0.07f, 0.055f, 1f);
    static readonly Color PlanBgHover = new Color(0.06f, 0.12f, 0.09f, 1f);
    static readonly Color PlanRed = new Color(1f, 0.42f, 0.42f, 1f);

    // 一张计划文件卡片：玩家（AI）发出去的靠右，NPC 交来的靠左。点一下在蓝图规划里打开。
    void AddPlanCard(string bpId)
    {
        Blueprint bp = BlueprintSystem.Find(bpId);
        bool mine = bp != null && bp.ByAI;
        float w = Mathf.Round(ContentWidth * 0.86f);
        const float h = 104f;

        RectTransform item = NewRect("Plan", _content);
        LayoutElement le = item.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = h + 4f;

        RectTransform card = NewRect("Card", item);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(mine ? 1f : 0f, 1f);
        card.anchoredPosition = new Vector2(mine ? -2f : 2f, -2f);
        card.sizeDelta = new Vector2(w, h);
        PlanCard pc = new PlanCard { id = bpId, root = card };
        pc.bg = card.gameObject.AddComponent<Image>();
        pc.bg.color = PlanBg;
        Button btn = card.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = pc.bg;
        btn.onClick.AddListener(() => BlueprintDesigner.OpenFile(bpId));
        UiHoverZone hz = card.gameObject.AddComponent<UiHoverZone>();
        hz.onEnter = () => { pc.hover = true; StyleCard(pc); };
        hz.onExit = () => { pc.hover = false; StyleCard(pc); };
        pc.frame = UiStyle.Frame(card, Green, 1.2f);
        pc.tag = UiStyle.Tag(card, "file : " + (bp != null ? bp.FileName : bpId + ".plan"), Green, 12f);

        // 缩略图：几何示意（青色方块 = 蓝图里的建筑）
        RectTransform thumb = NewRect("Thumb", card);
        thumb.anchorMin = thumb.anchorMax = thumb.pivot = new Vector2(0f, 1f);
        thumb.anchoredPosition = new Vector2(10f, -27f);
        thumb.sizeDelta = new Vector2(72f, 54f);
        RawImage ri = thumb.gameObject.AddComponent<RawImage>();
        ri.raycastTarget = false;
        Texture2D tex = PlanThumbnail(bp, 72, 54);
        ri.texture = tex;
        thumb.gameObject.AddComponent<OwnedTexture>().tex = tex;   // 卡片销毁时贴图一起销毁
        UiStyle.Frame(thumb, new Color(Green.r, Green.g, Green.b, 0.35f), 1f);

        float tx = 92f, tw = w - tx - 10f;
        pc.title = PlanText(card, 14f, tx, -26f, tw, UiStyle.TextMain, false);
        pc.info = PlanText(card, 12.5f, tx, -46f, tw, UiStyle.TextSub, false);
        pc.status = PlanText(card, 12f, tx, -65f, tw, Green, true);
        pc.open = PlanText(card, 12f, 10f, -84f, w - 20f, Green, true);
        _cards.Add(pc);
        StyleCard(pc);
    }

    TMP_Text PlanText(RectTransform parent, float size, float x, float y, float w, Color color, bool mono)
    {
        TextMeshProUGUI t = NewText(parent, "Text", size, TextAlignmentOptions.TopLeft);
        if (mono && UiStyle.Mono != null) t.font = UiStyle.Mono;
        t.color = color;
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, size + 6f);
        return t;
    }

    // 卡片颜色跟着蓝图状态：等批准 = 黄、否决 = 红、被修改 = 灰、其他（已批准 / 建造中 / 建成 / 已保存）= 绿。
    void StyleCard(PlanCard pc)
    {
        if (pc == null || pc.root == null) return;
        Blueprint bp = BlueprintSystem.Find(pc.id);
        Color c;
        string st;
        if (bp == null) { c = UiStyle.Gray; st = L("chatwin_plan_missing"); }
        else
        {
            switch (bp.status)
            {
                case BlueprintStatus.Pending: c = UiStyle.Yellow; break;
                case BlueprintStatus.Rejected: c = PlanRed; break;
                case BlueprintStatus.Modified: c = UiStyle.Gray; break;
                default: c = Green; break;
            }
            st = BlueprintSystem.StatusText(bp.status);
            if (bp.status == BlueprintStatus.Building) st += "  " + bp.built + "/" + bp.placed;
        }
        pc.bg.color = pc.hover ? PlanBgHover : PlanBg;
        pc.frame.color = new Color(c.r, c.g, c.b, pc.hover ? 1f : 0.8f);
        UiStyle.SetTag(pc.tag, "file : " + (bp != null ? bp.FileName : pc.id + ".plan"), c);
        pc.title.text = "<noparse>" + (bp != null ? bp.name : pc.id) + "</noparse>";
        pc.info.text = bp != null ? BlueprintSystem.ItemLine(bp) : "";
        pc.status.text = (bp != null ? "SIGN: " + bp.authorName + "  ·  " : "") + "<color=#" + Hex(c) + ">" + st + "</color>";
        bool review = bp != null && bp.status == BlueprintStatus.Pending;
        pc.open.text = (pc.hover ? "> " : "  ") + L(review ? "chatwin_plan_review" : "chatwin_plan_open") + (pc.hover ? "_" : "");
        pc.open.color = review ? UiStyle.Yellow : Green;
    }

    void RefreshPlanCards()
    {
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            if (_cards[i].root == null) { _cards.RemoveAt(i); continue; }
            StyleCard(_cards[i]);
        }
    }

    static string Hex(Color c)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f).ToString("X2") + Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f).ToString("X2") + Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f).ToString("X2");
    }

    // 计划文件的缩略图：深绿底 + 网格点 + 每一项一个青色方块（按整份蓝图的范围缩放）。
    static Texture2D PlanThumbnail(Blueprint bp, int w, int h)
    {
        const int S = 2;   // 2 倍分辨率
        int W = w * S, H = h * S;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PlanThumb" };
        Color32[] px = new Color32[W * H];
        Color32 bg = new Color32(6, 16, 11, 255), dot = new Color32(26, 56, 37, 255), fill = new Color32(30, 96, 112, 255), edge = new Color32(115, 242, 255, 255);
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        for (int y = 3; y < H; y += 8)
            for (int x = 3; x < W; x += 8) px[y * W + x] = dot;
        if (bp != null && bp.items.Count > 0)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (BlueprintItem it in bp.items)
            {
                minX = Mathf.Min(minX, it.origin.x);
                minY = Mathf.Min(minY, it.origin.y);
                maxX = Mathf.Max(maxX, it.origin.x + it.size.x);
                maxY = Mathf.Max(maxY, it.origin.y + it.size.y);
            }
            float bw = maxX - minX, bh = maxY - minY;
            float scale = Mathf.Min(10f, Mathf.Min((W - 12f) / Mathf.Max(1f, bw), (H - 12f) / Mathf.Max(1f, bh)));
            float ox = (W - bw * scale) * 0.5f, oy = (H - bh * scale) * 0.5f;
            foreach (BlueprintItem it in bp.items)
            {
                int x0 = Mathf.RoundToInt(ox + (it.origin.x - minX) * scale);
                int y0 = Mathf.RoundToInt(oy + (it.origin.y - minY) * scale);
                int x1 = Mathf.Max(x0 + 1, Mathf.RoundToInt(ox + (it.origin.x + it.size.x - minX) * scale) - 1);
                int y1 = Mathf.Max(y0 + 1, Mathf.RoundToInt(oy + (it.origin.y + it.size.y - minY) * scale) - 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        bool border = x == x0 || x == x1 || y == y0 || y == y1;
                        px[y * W + x] = border ? edge : fill;
                    }
            }
        }
        t.SetPixels32(px);
        t.Apply(false);
        return t;
    }

    void ScrollToBottom()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
        Canvas.ForceUpdateCanvases();
        if (_scroll != null) _scroll.verticalNormalizedPosition = 0f;
        _scrollFrames = 3;
    }

    void RefreshThinking()
    {
        if (_thinking == null) return;
        bool show = IsOpen && CurrentNpcId != null && _thinkingIds.Contains(CurrentNpcId);
        if (show)
        {
            NpcData npc = Npc(CurrentNpcId);
            _thinking.text = ">> " + LF("chatwin_thinking", npc != null ? npc.npcName : "");
            _thinking.transform.SetAsLastSibling();
        }
        _thinking.gameObject.SetActive(show);
        if (show) ScrollToBottom();
    }

    void RefreshTexts()
    {
        if (_placeholder != null) _placeholder.text = L("chatwin_placeholder");
        if (IsOpen) { RefreshHeader(); RebuildMessages(); RefreshThinking(); }
    }

    void Submit()
    {
        if (_input == null || string.IsNullOrEmpty(CurrentNpcId)) return;
        string text = _input.text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        _input.text = "";
        string id = CurrentNpcId;
        if (OnPlayerMessage != null) OnPlayerMessage(id, text);
        FocusInput();
    }

    void FocusInput()
    {
        if (_input == null || !IsOpen) return;
        _input.Select();
        _input.ActivateInputField();
    }

    // ============ 搭 UI ============

    void Build()
    {
        GameObject canvasGo = new GameObject("NpcChatCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 300;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRt = (RectTransform)canvasGo.transform;

        // 窗口本体：轴心在左上角（展开动画改的是高度，上沿不动）；RectMask2D 让里面的内容随高度逐渐露出
        _window = NewRect("Window", canvasGo.transform);
        _window.anchorMin = _window.anchorMax = Vector2.zero;
        _window.pivot = new Vector2(0f, 1f);
        _window.sizeDelta = windowSize;
        _window.anchoredPosition = defaultPosition + new Vector2(0f, windowSize.y);
        Image panel = _window.gameObject.AddComponent<Image>();
        panel.color = PanelColor;
        Outline edge = _window.gameObject.AddComponent<Outline>();          // 淡绿色细边框
        edge.effectColor = new Color(Green.r, Green.g, Green.b, 0.85f);
        edge.effectDistance = new Vector2(1.5f, -1.5f);
        Outline glow = _window.gameObject.AddComponent<Outline>();          // 外面再淡淡一圈，像微光
        glow.effectColor = new Color(Green.r, Green.g, Green.b, 0.12f);
        glow.effectDistance = new Vector2(4f, -4f);
        _window.gameObject.AddComponent<RectMask2D>();
        _windowGroup = _window.gameObject.AddComponent<CanvasGroup>();
        AddDragger(_window.gameObject);

        // 内容层：固定为完整大小、贴着窗口上沿（窗口变矮时内容不跟着挤，只是被遮住）
        _body = NewRect("Body", _window);
        _body.anchorMin = _body.anchorMax = _body.pivot = new Vector2(0f, 1f);
        _body.anchoredPosition = Vector2.zero;
        _body.sizeDelta = windowSize;

        BuildHeader();
        BuildInventory();

        // 消息区（可滚动；在物品栏下面）
        _scrollRt = NewRect("Scroll", _body);
        Stretch(_scrollRt, Vector2.zero, Vector2.one, new Vector2(8f, InputH + Pad * 2f), new Vector2(-8f, -(HeaderH + InvH + 12f)));
        _scroll = _scrollRt.gameObject.AddComponent<ScrollRect>();
        _scroll.horizontal = false;
        _scroll.vertical = true;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 30f;

        RectTransform viewport = NewRect("Viewport", _scrollRt);
        Stretch(viewport, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image vpImg = viewport.gameObject.AddComponent<Image>();   // 透明底：让滚轮在空白处也能滚
        vpImg.color = new Color(0f, 0f, 0f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        _scroll.viewport = viewport;

        _content = NewRect("Content", viewport);
        _content.anchorMin = new Vector2(0f, 1f);
        _content.anchorMax = new Vector2(1f, 1f);
        _content.pivot = new Vector2(0.5f, 1f);
        _content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup vlg = _content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(8, 8, 8, 8);
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        ContentSizeFitter fit = _content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _scroll.content = _content;

        _thinking = NewText(_content, "Thinking", 13f, TextAlignmentOptions.Top);
        _thinking.font = UiStyle.Mono;
        _thinking.color = new Color(0.62f, 0.66f, 0.66f);
        _thinking.gameObject.SetActive(false);

        BuildInput();
        BuildSegments(canvasGo.transform);
    }

    // 标题栏（一行）：左上角实心标签「comm_link : 名字」，右边 正気 / 信頼（等宽字）+ 关闭按钮；最下面一条淡绿细线。
    void BuildHeader()
    {
        RectTransform header = NewRect("Header", _body);
        Stretch(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -HeaderH), Vector2.zero);
        Image hb = header.gameObject.AddComponent<Image>();
        hb.color = HeaderColor;
        hb.raycastTarget = false;

        RectTransform line = NewRect("Line", header);
        Stretch(line, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f));
        Image li = line.gameObject.AddComponent<Image>();
        li.color = new Color(Green.r, Green.g, Green.b, 0.3f);
        li.raycastTarget = false;

        _headerTag = UiStyle.Tag(header, "comm_link : ---", Green, NameTagSize);
        float rowH = NameTagSize + 7f;                 // 和标签同高，文字对齐

        _status = NewText(header, "Status", 13f, TextAlignmentOptions.Right);
        _status.font = UiStyle.Mono;
        _status.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(_status.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-240f, -rowH), new Vector2(-34f, 0f));

        Button close = NewButton(header, "Close", "×", 20f, new Color(0f, 0f, 0f, 0f), out TMP_Text closeLabel);
        closeLabel.color = new Color(0.62f, 0.66f, 0.66f);
        RectTransform cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(1f, 1f);
        cr.sizeDelta = new Vector2(28f, rowH);
        cr.anchoredPosition = new Vector2(-4f, 0f);
        close.onClick.AddListener(Close);
    }

    // ============ 物品栏（标题栏下面一行 NpcInventory.Slots 格）============
    // 每格：物品名 + 小字（手枪 = 子弹 6/8，其他 = 数量）；空格子是暗的「—」。只显示，拿 / 放靠对话里下指令。
    readonly List<TextMeshProUGUI> _invTexts = new List<TextMeshProUGUI>();
    readonly List<Outline> _invEdges = new List<Outline>();
    int _invRev = -1;
    string _invNpc;

    void BuildInventory()
    {
        RectTransform row = NewRect("Inventory", _body);
        Stretch(row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(Pad, -(HeaderH + 6f + InvH)), new Vector2(-Pad, -(HeaderH + 6f)));
        int count = NpcInventory.Slots;
        const float gap = 5f;
        for (int i = 0; i < count; i++)
        {
            RectTransform slot = NewRect("Slot" + i, row);
            slot.anchorMin = new Vector2((float)i / count, 0f);
            slot.anchorMax = new Vector2((float)(i + 1) / count, 1f);
            slot.offsetMin = new Vector2(i == 0 ? 0f : gap * 0.5f, 0f);
            slot.offsetMax = new Vector2(i == count - 1 ? 0f : -gap * 0.5f, 0f);
            Image bg = slot.gameObject.AddComponent<Image>();
            bg.color = new Color(0.035f, 0.04f, 0.045f, 1f);
            bg.raycastTarget = false;
            _invEdges.Add(UiStyle.Border(bg, new Color(Green.r, Green.g, Green.b, 0.15f), 1f));
            TextMeshProUGUI t = NewText(slot, "Item", 12f, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 1f), new Vector2(-2f, -1f));
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.lineSpacing = -12f;
            t.raycastTarget = false;
            _invTexts.Add(t);
        }
    }

    void RefreshInventory()
    {
        if (_invTexts.Count == 0) return;
        NpcData npc = Npc(CurrentNpcId);
        if (npc == null) return;
        if (_invRev == NpcInventory.Revision && _invNpc == npc.id) return;   // 没变就不重画
        _invRev = NpcInventory.Revision;
        _invNpc = npc.id;
        List<ItemStack> items = new List<ItemStack>();
        if (npc.inventory != null) foreach (ItemStack s in npc.inventory) if (s != null && s.count > 0) items.Add(s);
        for (int i = 0; i < _invTexts.Count; i++)
        {
            bool has = i < items.Count && !npc.IsDead;
            if (has)
            {
                string sub = NpcInventory.SlotSub(npc, items[i]);
                _invTexts[i].text = "<color=#E6E8E3>" + NpcInventory.ItemName(items[i].itemName) + "</color>" +
                                    (sub.Length > 0 ? "\n<size=85%><color=#8E9490>" + sub + "</color></size>" : "");
            }
            else _invTexts[i].text = "<color=#3A403C>—</color>";
            _invEdges[i].effectColor = new Color(Green.r, Green.g, Green.b, has ? 0.5f : 0.12f);
        }
    }

    // 输入框：细边框，左边一个绿色「>」，Enter 发送。
    void BuildInput()
    {
        RectTransform box = NewRect("Input", _body);
        Stretch(box, Vector2.zero, new Vector2(1f, 0f), new Vector2(Pad, Pad), new Vector2(-Pad, Pad + InputH));
        Image boxImg = box.gameObject.AddComponent<Image>();
        boxImg.color = new Color(0.035f, 0.04f, 0.045f, 1f);
        Outline bo = box.gameObject.AddComponent<Outline>();
        bo.effectColor = UiStyle.Gray;
        bo.effectDistance = new Vector2(1f, -1f);

        TextMeshProUGUI prompt = NewText(box, "Prompt", 15f, TextAlignmentOptions.Left);
        prompt.font = UiStyle.Mono;
        prompt.text = ">";
        prompt.color = Green;
        prompt.fontStyle = FontStyles.Bold;
        Stretch(prompt.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(10f, 0f), new Vector2(26f, 0f));

        RectTransform area = NewRect("Text Area", box);
        Stretch(area, Vector2.zero, Vector2.one, new Vector2(28f, 4f), new Vector2(-10f, -4f));
        area.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI ph = NewText(area, "Placeholder", 14f, TextAlignmentOptions.Left);
        ph.color = new Color(0.5f, 0.54f, 0.54f, 0.9f);
        ph.textWrappingMode = TextWrappingModes.NoWrap;
        ph.overflowMode = TextOverflowModes.Ellipsis;
        ph.text = L("chatwin_placeholder");
        Stretch(ph.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        _placeholder = ph;
        TextMeshProUGUI tx = NewText(area, "Text", 15f, TextAlignmentOptions.Left);
        tx.textWrappingMode = TextWrappingModes.NoWrap;
        tx.richText = false;
        Stretch(tx.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // TMP_InputField 先在"关闭"状态下挂上并接好引用，再打开——避免它初始化时找不到文字组件。
        box.gameObject.SetActive(false);
        _input = box.gameObject.AddComponent<TMP_InputField>();
        _input.textViewport = area;
        _input.textComponent = tx;
        _input.placeholder = ph;
        if (font != null) _input.fontAsset = font;
        _input.pointSize = 15f;
        _input.lineType = TMP_InputField.LineType.SingleLine;
        _input.characterLimit = 200;
        _input.richText = false;
        _input.caretColor = Green;
        _input.customCaretColor = true;
        _input.selectionColor = new Color(Green.r, Green.g, Green.b, 0.3f);
        _input.targetGraphic = boxImg;
        _input.onSubmit.AddListener(_ => Submit());
        box.gameObject.SetActive(true);
    }

    // 打开动画用的两条线（画在窗口外面，所以挂在画布上，不受窗口遮罩影响）。
    void BuildSegments(Transform parent)
    {
        _segLine = NewSegment("Tether", parent);
        _lineGlow = _segLine.Find("Glow").GetComponent<Image>();
        // 点击范围：比线粗得多的透明条（线只有 2 像素，直接点很难点中）
        RectTransform hit = NewRect("Hit", _segLine);
        Stretch(hit, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -9f), new Vector2(0f, 9f));
        Image hitImg = hit.gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hit.gameObject.AddComponent<ChatTetherHandle>();

        _segEdge = NewSegment("OpenEdge", parent);

        _trackLabel = NewText(parent, "Tracking", 12f, TextAlignmentOptions.BottomLeft);
        _trackLabel.text = "[ TRACKING ]";
        _trackLabel.color = Green;
        _trackLabel.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform lr = _trackLabel.rectTransform;
        lr.anchorMin = lr.anchorMax = Vector2.zero;
        lr.pivot = new Vector2(0f, 0f);
        lr.sizeDelta = new Vector2(140f, 18f);
        _trackLabel.gameObject.SetActive(false);
    }

    static RectTransform NewSegment(string name, Transform parent)
    {
        RectTransform seg = NewRect(name, parent);
        seg.anchorMin = seg.anchorMax = Vector2.zero;
        seg.pivot = new Vector2(0f, 0.5f);
        seg.sizeDelta = new Vector2(0f, 2f);
        Image core = seg.gameObject.AddComponent<Image>();
        core.color = Green;
        core.raycastTarget = false;
        RectTransform halo = NewRect("Glow", seg);                 // 线两侧淡淡的光
        Stretch(halo, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-2f, -4f), new Vector2(2f, 4f));
        Image hi = halo.gameObject.AddComponent<Image>();
        hi.color = new Color(Green.r, Green.g, Green.b, 0.18f);
        hi.raycastTarget = false;
        seg.gameObject.SetActive(false);
        return seg;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    void AddDragger(GameObject go)
    {
        UiWindowDragger d = go.AddComponent<UiWindowDragger>();
        d.target = _window;
        d.canvas = _canvas;
    }

    TextMeshProUGUI NewText(Transform parent, string name, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    Button NewButton(Transform parent, string name, string label, float size, Color color, out TMP_Text labelText)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        TextMeshProUGUI t = NewText(rt, "Label", size, TextAlignmentOptions.Center);
        t.text = label;
        Stretch(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        labelText = t;
        return b;
    }

    static NpcData Npc(string id)
    {
        return WorldManager.Instance != null && !string.IsNullOrEmpty(id) ? WorldManager.Instance.GetNpcById(id) : null;
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] args) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, args) : key;
}

// 对话窗口连线的点击范围：点一下 = 镜头锁定 / 解锁这个 NPC；鼠标指着时线变亮。
public class ChatTetherHandle : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public void OnPointerClick(PointerEventData e) { if (NpcChatWindow.Instance != null) NpcChatWindow.Instance.OnTetherClicked(); }
    public void OnPointerEnter(PointerEventData e) { if (NpcChatWindow.Instance != null) NpcChatWindow.Instance.OnTetherHover(true); }
    public void OnPointerExit(PointerEventData e) { if (NpcChatWindow.Instance != null) NpcChatWindow.Instance.OnTetherHover(false); }
}

// 拖动移动窗口（挂在标题栏 / 窗口底板上）。窗口不会被拖出屏幕。
public class UiWindowDragger : MonoBehaviour, IDragHandler
{
    public RectTransform target;
    public Canvas canvas;

    public void OnDrag(PointerEventData eventData)
    {
        if (target == null) return;
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        target.anchoredPosition += eventData.delta / Mathf.Max(0.01f, scale);
        ClampInside(target);
    }

    // 把窗口整个限制在父物体（这里是全屏的 Canvas）范围内。
    public static void ClampInside(RectTransform rt)
    {
        RectTransform parent = rt.parent as RectTransform;
        if (parent == null) return;
        Rect pr = parent.rect;
        Rect r = rt.rect;
        Vector2 lp = rt.localPosition;
        float dx = 0f, dy = 0f;
        if (lp.x + r.xMin < pr.xMin) dx = pr.xMin - (lp.x + r.xMin);
        else if (lp.x + r.xMax > pr.xMax) dx = pr.xMax - (lp.x + r.xMax);
        if (lp.y + r.yMin < pr.yMin) dy = pr.yMin - (lp.y + r.yMin);
        else if (lp.y + r.yMax > pr.yMax) dy = pr.yMax - (lp.y + r.yMax);
        if (dx != 0f || dy != 0f) rt.anchoredPosition += new Vector2(dx, dy);
    }
}

// 找一个能显示中日文的 TMP 字体：借用场景里其他面板已经设置好的字体。
public static class GameFonts
{
    static TMP_FontAsset _cached;

    public static TMP_FontAsset Find()
    {
        if (_cached != null) return _cached;
        if (NpcIdleManager.Instance != null && NpcIdleManager.Instance.BubbleFont != null)
            return _cached = NpcIdleManager.Instance.BubbleFont;
        NpcListPanel list = UnityEngine.Object.FindFirstObjectByType<NpcListPanel>(FindObjectsInactive.Include);
        if (list != null && list.font != null) return _cached = list.font;
        TerminalPanelUI term = UnityEngine.Object.FindFirstObjectByType<TerminalPanelUI>(FindObjectsInactive.Include);
        if (term != null && term.font != null) return _cached = term.font;
        StoragePanelUI storage = UnityEngine.Object.FindFirstObjectByType<StoragePanelUI>(FindObjectsInactive.Include);
        if (storage != null && storage.font != null) return _cached = storage.font;
        StatusPanelManager status = UnityEngine.Object.FindFirstObjectByType<StatusPanelManager>(FindObjectsInactive.Include);
        if (status != null && status.font != null) return _cached = status.font;
        // 场景里一个面板都没有（比如 CombatTest 测试场景）：退回用 TMP 设置里的默认字体（项目里设的是 NotoSansSC，能显示中文）
        if (TMP_Settings.defaultFontAsset != null) return _cached = TMP_Settings.defaultFontAsset;
        // 连默认字体都没设，才真的报警告
        Debug.LogWarning("[NpcChatWindow] 没找到中日文字体，对话窗口的字可能显示成方块。请把 NPC 列表用的 TMP 字体拖到 NpcChatWindow.font。");
        return null;
    }
}

// 跟着物体一起销毁的贴图（对话框里计划文件的缩略图）。
public class OwnedTexture : MonoBehaviour
{
    public Texture tex;
    void OnDestroy() { if (tex != null) Destroy(tex); }
}

```

---

## ChatManager.cs
路径：`Assets/Scripts/ChatManager.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;

// 聊天框管理器（简单稳定版）：直接生成消息条 + 限制最多条数 + 自动滚到底。
public class ChatManager : MonoBehaviour
{
    public static ChatManager Instance { get; private set; }

    // 供外部（如 BuildModeToggle）查询"玩家是否正在打字"，用 isFocused 而不是 EventSystem 选中状态。
    // 新版的 NPC 专属对话窗口（NpcChatWindow）在打字时也算，快捷键会被屏蔽。
    public static bool InputFocused =>
        (Instance != null && Instance.inputField != null && Instance.inputField.isFocused) || NpcChatWindow.InputFocused;

    [Header("旧版共用聊天栏")]
    [Tooltip("新版改为每个 NPC 一个专属对话窗口（NpcChatWindow）。勾选时隐藏这里的旧聊天栏，只保留事件和日志。")]
    public bool hideLegacyChat = true;

    [Header("界面引用（Inspector 拖进来）")]
    public TMP_InputField inputField;      // 输入框
    public Button sendButton;              // 发送按钮
    public Transform contentParent;        // Scroll View 里的 Content
    public GameObject messageItemPrefab;   // MessageItem 预制体
    public ScrollRect scrollRect;          // 滚动视图
    public TMP_Text panelTitleText;        // 对话框顶部标题（TitleText 节点）

    [Header("颜色")]
    public Color playerColor = new Color(0.4f, 0.8f, 1f); // 玩家文字：浅蓝
    public Color npcColor = Color.white;                  // NPC 文字：白

    [Header("性能")]
    public int maxMessages = 80; // 最多保留多少条，超过就删最老的（足够任何演示，也不会卡）

    // 玩家发消息事件，NPC 控制器订阅它来响应。
    public event System.Action<string> OnPlayerMessage;

    void Awake()
    {
        Instance = this;
        // 清除上次 Play 模式残留的消息子物体
        if (contentParent != null)
            foreach (Transform child in contentParent)
                Destroy(child.gameObject);
    }

    void Start()
    {
        sendButton.onClick.AddListener(OnSend);
        inputField.onSubmit.AddListener(OnInputSubmit);
        RefreshLocalizedTexts(); // 启动时先按当前语言显示一次
        if (hideLegacyChat) HideLegacySection();
    }

    // 隐藏旧的共用聊天栏（输入框所在的 ChatSection），事件栏和日志栏照常显示。
    void HideLegacySection()
    {
        Transform t = inputField != null ? inputField.transform : null;
        while (t != null && t.name != "ChatSection") t = t.parent;
        if (t != null) t.gameObject.SetActive(false);
    }

    // 订阅语言切换：语言一变就刷新输入框占位文字和发送按钮文字。
    void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;
    }
    void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
    }

    // 刷新输入框占位文字、发送按钮文字、面板标题（按当前语言）。
    void RefreshLocalizedTexts()
    {
        if (LocalizationManager.Instance == null) return;

        TMP_Text placeholder = inputField.placeholder as TMP_Text;
        if (placeholder != null) placeholder.text = LocalizationManager.Instance.Get("chat_placeholder");

        TMP_Text sendLabel = sendButton.GetComponentInChildren<TMP_Text>();
        if (sendLabel != null) sendLabel.text = LocalizationManager.Instance.Get("chat_send");

        if (panelTitleText != null) panelTitleText.text = LocalizationManager.Instance.Get("chat_panel_title");
    }

    void Update()
    {
        if (hideLegacyChat) return; // 旧聊天栏已隐藏：Y / Esc 交给 NpcChatWindow
        if (Keyboard.current == null || inputField == null) return;

        // 输入栏聚焦中，按 Esc → 释放聚焦（退出对话模式）
        if (inputField.isFocused && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            inputField.DeactivateInputField();
            // 同时清除 EventSystem 选中，否则 currentSelectedGameObject 仍指向输入框
            // 导致 BuildModeToggle 误判为"输入栏仍聚焦"而屏蔽 B 键
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            return;
        }

        // 没聚焦时，按 Y → 激活输入栏（进入对话模式）
        if (!inputField.isFocused && Keyboard.current.yKey.wasPressedThisFrame)
        {
            inputField.ActivateInputField();
        }
    }

    void OnInputSubmit(string text) { OnSend(); }

    public void OnSend()
    {
        string content = inputField.text.Trim();
        if (string.IsNullOrEmpty(content)) return;

        // 玩家的名字走翻译表（中文"你"，日语"あなた"）
        AddMessage(LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("player_speaker") : "你",
                   content, playerColor);
        inputField.text = "";
        inputField.ActivateInputField();

        OnPlayerMessage?.Invoke(content); // 通知 NPC 控制器
    }

    // 往聊天框加一条消息。speaker 为空时只显示内容（事件类消息可复用）。
    public void AddMessage(string speaker, string content, Color color)
    {
        // 栏位已不存在（比如停止 Play 后 AI 回复才到）就不生成，否则消息会掉进编辑器场景的最外层
        if (contentParent == null || messageItemPrefab == null) return;

        GameObject item = Instantiate(messageItemPrefab, contentParent);
        TMP_Text label = item.GetComponentInChildren<TMP_Text>();
        label.text = string.IsNullOrEmpty(speaker) ? content : speaker + "：" + content;
        label.color = color;

        // 超过上限：删掉最老的一条（第 0 个子物体）。
        // 注意：Destroy() 是延迟到这一帧结束才真正生效的，如果紧接着调用 Canvas.ForceUpdateCanvases()
        // 强制刷新，Unity 会在这个物体"已标记销毁但还没真正销毁"的中间状态去处理它的渲染/裁切，
        // 在 RectMask2D 下会报 CanvasRenderer 相关报错。所以先把它从层级里摘出来，再 Destroy。
        if (contentParent.childCount > maxMessages)
        {
            Transform oldest = contentParent.GetChild(0);
            oldest.SetParent(null);
            Destroy(oldest.gameObject);
        }

        // 重建布局，修正新条目位置，并滚到底显示最新。
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)contentParent);
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;
    }
}

```

---

## VirtualChatList.cs
路径：`Assets/Scripts/VirtualChatList.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

// 一条消息的纯数据（不含任何 GameObject）。要多少条都行，几乎不耗性能。
public class ChatMessage
{
    public string speaker;
    public string content;
    public Color color;
    public float height;     // 缓存高度，-1 表示还没测过

    public ChatMessage(string speaker, string content, Color color)
    {
        this.speaker = speaker;
        this.content = content;
        this.color = color;
        this.height = -1f;
    }

    // speaker 为空时只显示内容，不加“：”
    public string FullText => string.IsNullOrEmpty(speaker) ? content : speaker + "：" + content;
}

// UI 虚拟化滚动列表（动态高度）。无论几千条，场上只保留可视区那十几个真实物体。
public class VirtualChatList : MonoBehaviour
{
    [Header("引用")]
    public ScrollRect scrollRect;
    public RectTransform content;
    public GameObject itemPrefab;

    [Header("布局参数")]
    public float spacing = 8f;
    public float padding = 10f;
    public int bufferCount = 2;

    private List<ChatMessage> _messages = new List<ChatMessage>();
    private List<float> _offsets = new List<float>();
    private float _totalHeight = 0f;

    private Dictionary<int, RectTransform> _activeItems = new Dictionary<int, RectTransform>();
    private Queue<RectTransform> _pool = new Queue<RectTransform>();

    private TMP_Text _measureText;
    private bool _needsScrollToBottom = false; // 标记：本帧加了消息，布局更新后要滚到底

    void Start()
    {
        scrollRect.onValueChanged.AddListener(OnScroll);

        GameObject measureGo = Instantiate(itemPrefab, content);
        measureGo.name = "__MeasureText__";
        _measureText = measureGo.GetComponentInChildren<TMP_Text>();
        measureGo.SetActive(false);
    }

    void OnScroll(Vector2 _)
    {
        Refresh();
    }

    // 【改】LateUpdate：等本帧所有布局都更新完，再做“滚到底”。
    // 这样无论同一帧连发多少条，宽度/高度/位置都已就绪，滚动才准。
    void LateUpdate()
    {
        if (_needsScrollToBottom)
        {
            _needsScrollToBottom = false;
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
            Refresh();
        }
    }

    // 【改】实时获取可视区高度，而不是 Start 时缓存一次（避免首帧读到错的值）。
    float ViewportHeight => scrollRect.viewport.rect.height;

    // 【改】实时获取内容宽度；若还没就绪（<=0），退而用 viewport 宽度兜底。
    float ContentWidth
    {
        get
        {
            float w = content.rect.width;
            if (w <= 1f) w = scrollRect.viewport.rect.width; // 内容宽度还没算出来时的后备
            return w;
        }
    }

    // 外部调用：添加一条消息。
    public void AddMessage(string speaker, string text, Color color)
    {
        ChatMessage msg = new ChatMessage(speaker, text, color);
        msg.height = MeasureHeight(msg);

        _messages.Add(msg);

        float topOffset = padding + _totalHeight;
        _offsets.Add(topOffset);
        _totalHeight += msg.height + spacing;

        content.sizeDelta = new Vector2(content.sizeDelta.x, _totalHeight + padding);

        // 【改】不在这里立即滚动，改为标记，等 LateUpdate 布局稳定后再滚。
        _needsScrollToBottom = true;
        Refresh();
    }

    // 【改】用实时宽度测高；宽度异常时给个保底高度，避免算出 0 把布局搞乱。
    float MeasureHeight(ChatMessage msg)
    {
        float width = ContentWidth;
        Vector2 size = _measureText.GetPreferredValues(msg.FullText, width, 0f);
        float h = size.y;
        if (h <= 1f) h = 24f; // 保底，防止测出 0 导致偏移全乱
        return h;
    }

    void Refresh()
    {
        if (_messages.Count == 0) return;

        float scrollY = content.anchoredPosition.y;
        float viewTop = scrollY;
        float viewBottom = scrollY + ViewportHeight; // 【改】用实时高度

        int first = FindFirstVisible(viewTop) - bufferCount;
        int last = FindFirstVisible(viewBottom) + bufferCount;
        first = Mathf.Clamp(first, 0, _messages.Count - 1);
        last = Mathf.Clamp(last, 0, _messages.Count - 1);

        // 1. 回收不在区间内的（带判空安全网）。
        List<int> toRecycle = new List<int>();
        foreach (var kv in _activeItems)
            if (kv.Key < first || kv.Key > last)
                toRecycle.Add(kv.Key);

        foreach (int idx in toRecycle)
        {
            RectTransform item = _activeItems[idx];
            if (item == null) { _activeItems.Remove(idx); continue; }
            item.gameObject.SetActive(false);
            _pool.Enqueue(item);
            _activeItems.Remove(idx);
        }

        // 2. 显示区间内还没有物体的。
        for (int i = first; i <= last; i++)
        {
            if (_activeItems.ContainsKey(i)) continue;
            RectTransform item = GetFromPool();
            SetupItem(item, i);
            _activeItems[i] = item;
        }
    }

    int FindFirstVisible(float y)
    {
        int lo = 0, hi = _messages.Count - 1, result = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (_offsets[mid] <= y) { result = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return result;
    }

    RectTransform GetFromPool()
    {
        if (_pool.Count > 0)
        {
            RectTransform r = _pool.Dequeue();
            if (r == null) return GetFromPool(); // 万一池里有被销毁的，跳过
            r.gameObject.SetActive(true);
            return r;
        }
        GameObject go = Instantiate(itemPrefab, content);
        return go.GetComponent<RectTransform>();
    }

    void SetupItem(RectTransform item, int index)
    {
        ChatMessage msg = _messages[index];

        TMP_Text label = item.GetComponentInChildren<TMP_Text>();
        label.text = msg.FullText;
        label.color = msg.color;

        item.anchorMin = new Vector2(0f, 1f);
        item.anchorMax = new Vector2(1f, 1f);
        item.pivot = new Vector2(0.5f, 1f);
        item.offsetMin = new Vector2(0f, item.offsetMin.y);
        item.offsetMax = new Vector2(0f, item.offsetMax.y);

        item.anchoredPosition = new Vector2(0f, -_offsets[index]);
        item.sizeDelta = new Vector2(item.sizeDelta.x, msg.height);
    }
}

```

---

## NpcSpeechBubble.cs
路径：`Assets/Scripts/NpcSpeechBubble.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using TMPro;

// NPC 头顶的对话气泡（世界空间，跟着 NPC 走）。纯表现层。
// 用法：NpcSpeechBubble.Show(npc的transform, "台词", 秒数); NpcSpeechBubble.Hide(npc的transform);
// 每个 NPC 只有一个气泡，重复 Show 会直接换字。背景和小尾巴的贴图在运行时生成，不需要美术资源。
// 字体、字号、宽度、高度、层级读 NpcIdleManager 上的设置（没有管理器就用默认值）。
public class NpcSpeechBubble : MonoBehaviour
{
    static readonly Dictionary<Transform, NpcSpeechBubble> _bubbles = new Dictionary<Transform, NpcSpeechBubble>();
    static Sprite _bodySprite;
    static Sprite _tailSprite;

    static readonly Color BodyColor = new Color(0.07f, 0.08f, 0.11f, 0.88f); // 深色半透明，和状态卡同一风格
    static readonly Color TextColor = new Color(0.93f, 0.95f, 1f, 1f);

    const float PadX = 0.14f;   // 文字左右留白（世界单位）
    const float PadY = 0.09f;   // 文字上下留白
    const float TailH = 0.08f;  // 小尾巴高度

    Transform _target;
    SpriteRenderer _body;
    SpriteRenderer _tail;
    TextMeshPro _text;
    float _hideAt;
    float _alpha;
    bool _showing;

    // —— 对外接口 ——

    // 在 target 头顶显示一句话，持续 seconds 秒后自动淡出。
    public static void Show(Transform target, string content, float seconds)
    {
        if (target == null || string.IsNullOrEmpty(content)) return;
        if (!_bubbles.TryGetValue(target, out NpcSpeechBubble b) || b == null)
        {
            b = Create(target);
            _bubbles[target] = b;
        }
        b.SetContent(content, seconds);
    }

    // 立刻收起 target 的气泡（淡出）。
    public static void Hide(Transform target)
    {
        if (target == null) return;
        if (_bubbles.TryGetValue(target, out NpcSpeechBubble b) && b != null)
            b._showing = false;
    }

    // 查询：target 头顶现在有没有正在显示的气泡（NpcRig 用它决定要不要换成"说话"表情）。只读，不改任何东西。
    public static bool IsShowing(Transform target)
    {
        if (target == null) return false;                                  // 没给 NPC → 当然没有气泡
        return _bubbles.TryGetValue(target, out NpcSpeechBubble b)         // 先找这个 NPC 有没有气泡
               && b != null                                                // 气泡物体还在（没被销毁）
               && b._showing;                                              // 而且正在显示（不是淡出 / 隐藏中）
    }

    // —— 内部实现 ——

    static NpcSpeechBubble Create(Transform target)
    {
        GameObject go = new GameObject("SpeechBubble_" + target.name);
        NpcSpeechBubble b = go.AddComponent<NpcSpeechBubble>();
        b._target = target;
        b.Build();
        return b;
    }

    void Build()
    {
        NpcIdleManager cfg = NpcIdleManager.Instance;
        int order = cfg != null ? cfg.bubbleSortingOrder : 500;

        // 背景（圆角矩形，九宫格拉伸）
        GameObject bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(transform, false);
        _body = bodyGo.AddComponent<SpriteRenderer>();
        _body.sprite = BodySprite();
        _body.drawMode = SpriteDrawMode.Sliced;
        _body.color = BodyColor;
        _body.sortingOrder = order;
        RenderMats.MakeUnlit(_body);                                // 2D 光照：气泡一直看得清

        // 小尾巴（指向说话的人）
        GameObject tailGo = new GameObject("Tail");
        tailGo.transform.SetParent(transform, false);
        _tail = tailGo.AddComponent<SpriteRenderer>();
        _tail.sprite = TailSprite();
        _tail.color = BodyColor;
        _tail.sortingOrder = order;
        RenderMats.MakeUnlit(_tail);

        // 文字（3D 版 TextMeshPro，画在背景上面一层）
        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(transform, false);
        _text = textGo.AddComponent<TextMeshPro>();
        TMP_FontAsset font = cfg != null ? cfg.BubbleFont : null;
        if (font != null) _text.font = font; // 中日文字体（没有的话中文会变方块）
        _text.fontSize = cfg != null ? cfg.bubbleFontSize : 2.4f;
        _text.alignment = TextAlignmentOptions.Center;
        _text.textWrappingMode = TextWrappingModes.Normal;
        _text.overflowMode = TextOverflowModes.Overflow;
        _text.richText = false;
        _text.color = TextColor;
        MeshRenderer mr = textGo.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = order + 1;
    }

    void SetContent(string content, float seconds)
    {
        NpcIdleManager cfg = NpcIdleManager.Instance;
        float maxW = cfg != null ? cfg.bubbleMaxWidth : 3.2f;

        // 上一句淡出后气泡会被隐藏，先重新显示再算尺寸（隐藏状态下 TMP 量不准）。
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            _alpha = 0f;
        }

        // 按文字实际大小算气泡尺寸：短句窄、长句自动换行。
        _text.text = content;
        Vector2 pref = _text.GetPreferredValues(content, maxW, 50f); // 宽度限制 maxW，高度不限
        float w = Mathf.Min(pref.x, maxW);
        float h = pref.y;
        _text.rectTransform.sizeDelta = new Vector2(w, h);

        float bw = w + PadX * 2f;
        float bh = h + PadY * 2f;
        float centerY = TailH + bh * 0.5f;
        _body.size = new Vector2(bw, bh);
        _body.transform.localPosition = new Vector3(0f, centerY, 0f);
        _text.transform.localPosition = new Vector3(0f, centerY, 0f);
        _tail.transform.localPosition = new Vector3(0f, TailH * 0.5f + 0.005f, 0f);

        _hideAt = Time.time + seconds;
        _showing = true;
        Follow();
        ApplyAlpha();
    }

    void LateUpdate()
    {
        if (_target == null) { Destroy(gameObject); return; } // NPC 没了（死亡淡出后销毁），气泡跟着消失

        if (_showing && Time.time >= _hideAt) _showing = false;
        _alpha = Mathf.MoveTowards(_alpha, _showing ? 1f : 0f, Time.deltaTime * 6f); // 约 0.15 秒淡入淡出
        Follow();
        ApplyAlpha();

        if (!_showing && _alpha <= 0f) gameObject.SetActive(false);
    }

    // 跟在 NPC 头顶。
    void Follow()
    {
        NpcIdleManager cfg = NpcIdleManager.Instance;
        float offsetY = cfg != null ? cfg.bubbleOffsetY : 0.55f;
        Vector3 p = _target.position;
        transform.position = new Vector3(p.x, p.y + offsetY, p.z);
    }

    // 透明度 + 一点点弹出缩放。
    void ApplyAlpha()
    {
        Color c = BodyColor;
        c.a *= _alpha;
        _body.color = c;
        _tail.color = c;
        _text.alpha = _alpha;
        float s = Mathf.Lerp(0.85f, 1f, _alpha);
        transform.localScale = new Vector3(s, s, 1f);
    }

    void OnDestroy()
    {
        if (!ReferenceEquals(_target, null)
            && _bubbles.TryGetValue(_target, out NpcSpeechBubble b)
            && ReferenceEquals(b, this))
            _bubbles.Remove(_target);
    }

    // —— 运行时生成的贴图 ——

    // 圆角矩形（白色，颜色由 SpriteRenderer.color 染）。带九宫格边框，可任意拉伸。
    static Sprite BodySprite()
    {
        if (_bodySprite != null) return _bodySprite;
        const int size = 32;
        const float r = 10f;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float cx = Mathf.Clamp(fx, r, size - r);
                float cy = Mathf.Clamp(fy, r, size - r);
                float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy));
                float a = Mathf.Clamp01(r - d + 0.5f); // 边缘抗锯齿
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _bodySprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
                                    0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        return _bodySprite;
    }

    // 向下的小三角。
    static Sprite TailSprite()
    {
        if (_tailSprite != null) return _tailSprite;
        const int w = 16, h = 8;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float half = (y + 0.5f) / h * (w * 0.5f); // 底部尖、顶部宽
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(half - Mathf.Abs(x + 0.5f - w * 0.5f) + 0.5f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _tailSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return _tailSprite;
    }
}

```

---

## NpcTaskPanel.cs
路径：`Assets/Scripts/NpcTaskPanel.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 任务浮窗（底部任务栏 HudDock 里的「goals」）：营地现在的目标、完成了没有、谁负责。
//   · 点任务栏上的「goals : 2」弹出浮窗，再点一下收起；有目标完成了但你还没看到时，按钮黄绿交替闪。
//   · 浮窗打开动画：线从按钮伸到浮窗左上角 → 变成上沿 → 往下展开（UiPopup）。和其它浮窗并排，不互相遮挡（HudDock）。
//   · 每个目标两行：
//       □ 目标1　将营地用围墙围起来
//         负责人：田中、铃木
//     完成时：方块里画一个勾（两笔），接着一条线把目标文字划掉、文字变灰；过几秒从列表里拿掉。
//     浮窗关着的时候完成的目标，下次打开时再播这段动画。
//   · 目标从哪来、怎么算完成、负责人是谁：见 CampGoals。
//   · 进入建造模式时按钮和浮窗都收起来（HudDock 处理）。
// 由 HudLayout.Start 调 Ensure() 创建。
// ============================================================================
public class NpcTaskPanel : MonoBehaviour
{
    public static NpcTaskPanel Instance { get; private set; }

    public float width = 400f;
    public float refreshInterval = 0.5f;
    [Header("完成动画（秒）")]
    public float checkTime = 0.3f;    // 方块里画勾
    public float strikeTime = 0.4f;   // 划掉目标文字

    const float RowH = 46f, BottomPad = 10f, BoxSize = 16f, TextX = 38f;
    static float TopPad => UiStyle.TagH + 10f;
    static readonly Color Green = UiStyle.Green;
    static readonly Color DoneGray = new Color(0.56f, 0.58f, 0.56f, 1f);
    static readonly Color OwnerColor = new Color(0.62f, 0.7f, 0.65f, 1f);

    class Row
    {
        public CampGoals.Goal goal;
        public RectTransform root, stroke1, stroke2, strike;
        public TextMeshProUGUI title, owner;
        public float animT = -1f;    // -1 = 没在播；>= 0 = 播到第几秒
    }

    HudDock.Entry _entry;
    UiPopup _popup;
    TextMeshProUGUI _empty;
    readonly List<Row> _rows = new List<Row>();
    int _rowsVersion = -1;
    float _refresh;

    // 勾的三个点（方块左下角为原点，方块 16×16）
    static readonly Vector2 CheckA = new Vector2(3.5f, 8.5f), CheckB = new Vector2(7f, 4.5f), CheckC = new Vector2(13.5f, 13f);

    public static NpcTaskPanel Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("NpcTaskPanel").AddComponent<NpcTaskPanel>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Build();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Build()
    {
        _entry = HudDock.Ensure().Add("goals", 50, ButtonLabel, PopupSize, onToggle: OnToggle, popupTag: "objectives");
        _popup = _entry.popup;
        _empty = NewText(_popup.Body, "Empty", 14f, OwnerColor);
        RectTransform er = _empty.rectTransform;
        er.anchorMin = er.anchorMax = er.pivot = new Vector2(0f, 1f);
        er.anchoredPosition = new Vector2(14f, -TopPad);
        er.sizeDelta = new Vector2(width - 28f, 22f);
    }

    void Update()
    {
        _refresh -= Time.unscaledDeltaTime;
        if (_refresh <= 0f)
        {
            _refresh = refreshInterval;
            CampGoals.Tick();
            if (_popup.IsOpen) SyncRows();
            // 有完成了但还没看到的目标：任务栏按钮闪
            bool unseen = false;
            foreach (CampGoals.Goal g in CampGoals.All) if (g.Done && !g.animated) { unseen = true; break; }
            _entry.blink = unseen;
        }
        if (_popup.IsOpen && !_popup.Animating) Animate(Time.unscaledDeltaTime);
    }

    string ButtonLabel()
    {
        int open = 0;
        foreach (CampGoals.Goal g in CampGoals.All) if (!g.Done) open++;
        return "goals : " + open;
    }

    void OnToggle(bool open)
    {
        if (!open) return;
        CampGoals.Tick();
        SyncRows();
    }

    // ============ 浮窗 ============

    Vector2 PopupSize()
    {
        int n = Mathf.Max(1, _rows.Count);
        return new Vector2(Mathf.Max(width, (_popup != null ? _popup.TagWidth : 0f) + 24f), TopPad + n * RowH + BottomPad);
    }

    // 目标列表变了就重排；没变就只更新文字（负责人会变）。
    void SyncRows()
    {
        IReadOnlyList<CampGoals.Goal> goals = CampGoals.All;
        bool same = _rowsVersion == CampGoals.Version && _rows.Count == goals.Count;
        if (!same)
        {
            foreach (Row r in _rows) if (r.root != null) Destroy(r.root.gameObject);
            _rows.Clear();
            for (int i = 0; i < goals.Count; i++) _rows.Add(MakeRow(goals[i], i));
            _rowsVersion = CampGoals.Version;
            _popup.Resize(PopupSize());
        }
        _empty.gameObject.SetActive(_rows.Count == 0);
        _empty.text = L("taskpanel_empty");

        for (int i = 0; i < _rows.Count; i++)
        {
            Row r = _rows[i];
            r.title.text = LF("taskpanel_goal_no", i + 1) + "　" + CampGoals.Text(r.goal);
            List<string> owners = CampGoals.Owners(r.goal);
            r.owner.text = owners == null ? LF("taskpanel_owner", L("taskpanel_owner_ai"))
                         : owners.Count == 0 ? L("taskpanel_owner_none")
                         : LF("taskpanel_owner", string.Join(LanguageGuard.Pick("、", "・"), owners));
            if (r.animT < 0f) ShowDone(r, r.goal.Done && r.goal.animated);
        }
    }

    Row MakeRow(CampGoals.Goal g, int i)
    {
        Row r = new Row { goal = g };
        r.root = NewRect("Goal" + i, _popup.Body);
        r.root.anchorMin = r.root.anchorMax = r.root.pivot = new Vector2(0f, 1f);
        r.root.anchoredPosition = new Vector2(0f, -(TopPad + i * RowH));
        r.root.sizeDelta = new Vector2(width, RowH);

        RectTransform box = NewRect("Box", r.root);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0f, 1f);
        box.anchoredPosition = new Vector2(14f, -3f);
        box.sizeDelta = new Vector2(BoxSize, BoxSize);
        UiStyle.Frame(box, new Color(Green.r, Green.g, Green.b, 0.9f), 1.5f);
        r.stroke1 = Stroke(box);
        r.stroke2 = Stroke(box);

        r.title = NewText(r.root, "Title", 15f, UiStyle.TextMain);
        RectTransform tr = r.title.rectTransform;
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(TextX, 0f);
        tr.sizeDelta = new Vector2(width - TextX - 12f, 22f);

        r.strike = NewRect("Strike", tr);
        r.strike.anchorMin = r.strike.anchorMax = new Vector2(0f, 0.5f);
        r.strike.pivot = new Vector2(0f, 0.5f);
        r.strike.anchoredPosition = Vector2.zero;
        r.strike.sizeDelta = new Vector2(0f, 2f);
        Image si = r.strike.gameObject.AddComponent<Image>();
        si.color = new Color(Green.r, Green.g, Green.b, 0.85f);
        si.raycastTarget = false;

        r.owner = NewText(r.root, "Owner", 13f, OwnerColor);
        RectTransform or = r.owner.rectTransform;
        or.anchorMin = or.anchorMax = or.pivot = new Vector2(0f, 1f);
        or.anchoredPosition = new Vector2(TextX, -22f);
        or.sizeDelta = new Vector2(width - TextX - 12f, 20f);
        return r;
    }

    // 已完成（并且动画放过了）：勾画满、文字划掉变灰；没完成：都收起来。
    void ShowDone(Row r, bool done)
    {
        SetSegment(r.stroke1, CheckA, done ? CheckB : CheckA);
        SetSegment(r.stroke2, CheckB, done ? CheckC : CheckB);
        r.strike.sizeDelta = new Vector2(done ? StrikeWidth(r) : 0f, 2f);
        r.title.color = done ? DoneGray : UiStyle.TextMain;
        r.owner.color = done ? DoneGray : OwnerColor;
    }

    // 刚完成的目标：画勾（两笔）→ 划掉文字。
    void Animate(float dt)
    {
        foreach (Row r in _rows)
        {
            if (r.goal == null || !r.goal.Done || r.goal.animated) continue;
            if (r.animT < 0f) r.animT = 0f;
            r.animT += dt;
            float t = r.animT;
            float first = checkTime * 0.4f, second = checkTime - first;
            SetSegment(r.stroke1, CheckA, Vector2.Lerp(CheckA, CheckB, EaseOut(t / Mathf.Max(0.001f, first))));
            SetSegment(r.stroke2, CheckB, Vector2.Lerp(CheckB, CheckC, EaseOut((t - first) / Mathf.Max(0.001f, second))));
            float s = EaseOut((t - checkTime) / Mathf.Max(0.001f, strikeTime));
            r.strike.sizeDelta = new Vector2(StrikeWidth(r) * s, 2f);
            r.title.color = Color.Lerp(UiStyle.TextMain, DoneGray, s);
            r.owner.color = Color.Lerp(OwnerColor, DoneGray, s);
            if (t >= checkTime + strikeTime)
            {
                r.goal.animated = true;
                r.goal.animatedAt = Time.time;
                r.animT = -1f;
                ShowDone(r, true);
            }
        }
    }

    static float StrikeWidth(Row r)
    {
        float w = r.title.GetPreferredValues(r.title.text).x;
        return Mathf.Min(w + 4f, r.title.rectTransform.rect.width);
    }

    // ============ 小工具 ============

    RectTransform Stroke(RectTransform box)
    {
        RectTransform s = NewRect("Check", box);
        s.anchorMin = s.anchorMax = Vector2.zero;   // 方块左下角为原点
        s.pivot = new Vector2(0f, 0.5f);
        s.sizeDelta = new Vector2(0f, 2.5f);
        Image img = s.gameObject.AddComponent<Image>();
        img.color = Green;
        img.raycastTarget = false;
        s.gameObject.SetActive(false);
        return s;
    }

    static void SetSegment(RectTransform seg, Vector2 from, Vector2 to)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        bool on = len > 0.3f;
        if (seg.gameObject.activeSelf != on) seg.gameObject.SetActive(on);
        if (!on) return;
        seg.anchoredPosition = from;
        seg.sizeDelta = new Vector2(len + 1f, seg.sizeDelta.y);   // +1：两笔接头处不留缝
        seg.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    static TextMeshProUGUI NewText(Transform parent, string name, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = GameFonts.Find();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = color;
        t.richText = true;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static int CountAlive()
    {
        WorldState w = WorldManager.Instance != null ? WorldManager.Instance.world : null;
        if (w == null) return 0;
        int k = 0;
        foreach (NpcData n in w.npcs) if (n != null && !n.IsDead) k++;
        return k;
    }

    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] args) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, args) : key;
}

```

---

## BlueprintInbox.cs
路径：`Assets/Scripts/BlueprintInbox.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 左下角的「NPC 找你有事」提示（位置浮窗上面，一条一条往上叠）：
//   NPC 交来一份建造蓝图（BlueprintSystem.Propose）→ 弹出一张小卡片：左边是他的头像（四角框），
//   头像左上角一个闪烁的黄色感叹号；右边写「田中：有一份建造计划想给你看 / 营地围墙计划 · 围墙×12」。
//   出现 / 消失的动画和建筑完成提示一样：四个角从中间展开，背景板跟着角走；消失时倒着收回。
//   点卡片 → 打开和他的对话窗口（对话框里有那份计划文件），卡片收起来。
//   玩家用别的方式打开了和他的对话、或者这份计划已经批准 / 否决 / 在修改了，卡片也会自己收起来。
// 由 BlueprintSystem 自动创建。
// ============================================================================
public class BlueprintInbox : MonoBehaviour
{
    public static BlueprintInbox Instance { get; private set; }

    public float width = 330f;
    public float height = 78f;
    public float leftMargin = 18f;
    [Tooltip("最下面一张卡片的下沿离屏幕底多高（下面是位置浮窗）")]
    public float bottom = 150f;
    public float gap = 8f;
    public float expandTime = 0.22f;

    static readonly Color Green = UiStyle.Green;

    class Card
    {
        public string bpId, npcId;
        public RectTransform root, bg, content, badge;
        public RectTransform[] corners = new RectTransform[4];
        public Image badgeImg;
        public float age;
        public bool closing;
        public float closeT;
        public float y;   // 现在的高度（平滑地挪到目标位置）
    }

    RectTransform _canvasRt;
    readonly List<Card> _cards = new List<Card>();   // 新的在前（最下面）
    static Sprite _dot;

    public static BlueprintInbox Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("BlueprintInbox").AddComponent<BlueprintInbox>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        GameObject cgo = new GameObject("BlueprintInboxCanvas");
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 74;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        _canvasRt = (RectTransform)cgo.transform;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // 新的一份计划：弹出卡片。
    public void Push(Blueprint bp)
    {
        if (bp == null) return;
        foreach (Card c in _cards) if (c.bpId == bp.id) return;
        NpcData n = WorldManager.Instance != null ? WorldManager.Instance.GetNpcById(bp.authorId) : null;
        Card card = Build(bp, n);
        card.y = bottom;
        _cards.Insert(0, card);
    }

    // 计划已经处理了（批准 / 否决 / 修改 / 看过了）：卡片收起来。
    public void Remove(string bpId)
    {
        foreach (Card c in _cards)
            if (c.bpId == bpId && !c.closing) { c.closing = true; c.closeT = 0f; }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        NpcChatWindow cw = NpcChatWindow.Instance;
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            Card c = _cards[i];
            if (c.root == null) { _cards.RemoveAt(i); continue; }
            Blueprint bp = BlueprintSystem.Find(c.bpId);
            if (!c.closing && (bp == null || bp.status != BlueprintStatus.Pending || (cw != null && cw.IsOpen && cw.CurrentNpcId == c.npcId)))
            {
                c.closing = true;
                c.closeT = 0f;
            }
            c.age += dt;
            float e;
            if (c.closing)
            {
                c.closeT += dt;
                e = 1f - Ease(c.closeT / Mathf.Max(0.01f, expandTime));
                if (c.closeT >= expandTime) { Destroy(c.root.gameObject); _cards.RemoveAt(i); continue; }
            }
            else e = Ease(c.age / Mathf.Max(0.01f, expandTime));
            Animate(c, e);
            // 感叹号：一闪一闪
            if (c.badgeImg != null)
            {
                float a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(c.age * 4f));
                c.badgeImg.color = new Color(UiStyle.Yellow.r, UiStyle.Yellow.g, UiStyle.Yellow.b, a);
            }
        }
        // 从下往上排（新的在最下面），平滑地挪过去
        float y = bottom;
        foreach (Card c in _cards)
        {
            if (c.root == null) continue;
            c.y = Mathf.Lerp(c.y, y, 1f - Mathf.Exp(-12f * dt));
            c.root.anchoredPosition = new Vector2(leftMargin + width * 0.5f, c.y + height * 0.5f);
            y += height + gap;
        }
    }

    // 四个角和背景板一起展开（e：0 = 缩在中间，1 = 完全展开）。
    void Animate(Card c, float e)
    {
        Vector2 half = new Vector2(width, height) * 0.5f * e;
        c.corners[0].anchoredPosition = new Vector2(-half.x, half.y);
        c.corners[1].anchoredPosition = new Vector2(half.x, half.y);
        c.corners[2].anchoredPosition = new Vector2(-half.x, -half.y);
        c.corners[3].anchoredPosition = new Vector2(half.x, -half.y);
        c.bg.sizeDelta = half * 2f;
        bool visible = e > 0.01f;
        if (c.bg.gameObject.activeSelf != visible) c.bg.gameObject.SetActive(visible);
        foreach (RectTransform r in c.corners) if (r.gameObject.activeSelf != visible) r.gameObject.SetActive(visible);
        if (c.badge != null && c.badge.gameObject.activeSelf != (e > 0.9f)) c.badge.gameObject.SetActive(e > 0.9f);
    }

    Card Build(Blueprint bp, NpcData n)
    {
        Card c = new Card { bpId = bp.id, npcId = bp.authorId };
        c.root = NewRect("PlanRequest", _canvasRt);
        c.root.anchorMin = c.root.anchorMax = Vector2.zero;
        c.root.pivot = new Vector2(0.5f, 0.5f);
        c.root.sizeDelta = new Vector2(width, height);

        // 背景板（点它 = 打开对话）：大小跟着四个角走，RectMask2D 让内容只露出背景板这一块
        c.bg = NewRect("Bg", c.root);
        c.bg.anchorMin = c.bg.anchorMax = c.bg.pivot = new Vector2(0.5f, 0.5f);
        Image bgImg = c.bg.gameObject.AddComponent<Image>();
        bgImg.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.92f);
        c.bg.gameObject.AddComponent<RectMask2D>();
        UiStyle.Frame(c.bg, new Color(Green.r, Green.g, Green.b, 0.55f));
        Button btn = c.bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bgImg;
        btn.transition = Selectable.Transition.None;
        string npcId = c.npcId, bpId = c.bpId;
        btn.onClick.AddListener(() => Open(npcId, bpId));

        c.content = NewRect("Content", c.bg);
        c.content.anchorMin = c.content.anchorMax = c.content.pivot = new Vector2(0.5f, 0.5f);
        c.content.sizeDelta = new Vector2(width, height);

        // 头像：他在地图上的样子（四角框框住）
        RectTransform av = NewRect("Avatar", c.content);
        av.anchorMin = av.anchorMax = av.pivot = new Vector2(0f, 0.5f);
        av.anchoredPosition = new Vector2(12f, 0f);
        av.sizeDelta = new Vector2(54f, 54f);
        Image avBg = av.gameObject.AddComponent<Image>();
        avBg.color = new Color(0.06f, 0.1f, 0.08f, 1f);
        avBg.raycastTarget = false;
        Sprite face = NpcSprite(bp.authorId);
        RectTransform pic = NewRect("Pic", av);
        pic.anchorMin = Vector2.zero; pic.anchorMax = Vector2.one;
        pic.offsetMin = new Vector2(4f, 4f); pic.offsetMax = new Vector2(-4f, -4f);
        Image picImg = pic.gameObject.AddComponent<Image>();
        picImg.raycastTarget = false;
        if (face != null) { picImg.sprite = face; picImg.preserveAspect = true; picImg.color = Color.white; }
        else picImg.color = new Color(Green.r, Green.g, Green.b, 0.25f);
        SmallCorners(av, 54f);

        // 感叹号（头像左上角，黄色圆点 + 「!」）
        c.badge = NewRect("Badge", c.content);
        c.badge.anchorMin = c.badge.anchorMax = c.badge.pivot = new Vector2(0.5f, 0.5f);
        c.badge.anchoredPosition = new Vector2(-width * 0.5f + 12f, 27f);
        c.badge.sizeDelta = new Vector2(20f, 20f);
        c.badgeImg = c.badge.gameObject.AddComponent<Image>();
        c.badgeImg.sprite = DotSprite();
        c.badgeImg.color = UiStyle.Yellow;
        c.badgeImg.raycastTarget = false;
        TextMeshProUGUI bang = NewText(c.badge, 15f, UiStyle.Ink, TextAlignmentOptions.Center);
        bang.fontStyle = FontStyles.Bold;
        bang.text = "!";
        Fill(bang.rectTransform);

        // 文字
        TextMeshProUGUI t = NewText(c.content, 14f, UiStyle.TextMain, TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        string name = n != null ? n.npcName : bp.authorName;
        t.text = "<color=#B8FFC7>" + name + "</color>  " + ProgressionRules.L("bp_inbox_line") +
                 "\n<size=88%>" + bp.name + "</size>\n<size=80%><color=#9DB3A4>" + BlueprintSystem.ItemLine(bp) + "</color></size>";
        RectTransform tr = t.rectTransform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(78f, 8f); tr.offsetMax = new Vector2(-10f, -10f);

        TMP_Text tag = UiStyle.Tag(c.content, "request : plan", Green, 11f);
        tag.transform.parent.SetAsLastSibling();

        // 四个发光的角（和 NPC 锁定框同一张贴图）
        Texture2D tex = HoverInfo.SharedCornerTexture();
        Vector2[] flips = { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
        for (int i = 0; i < 4; i++)
        {
            RectTransform k = NewRect("Corner" + i, c.root);
            k.anchorMin = k.anchorMax = new Vector2(0.5f, 0.5f);
            k.sizeDelta = new Vector2(HoverInfo.CornerSize, HoverInfo.CornerSize);
            k.pivot = new Vector2(HoverInfo.CornerPad / HoverInfo.CornerSize, 1f - HoverInfo.CornerPad / HoverInfo.CornerSize);
            k.localScale = new Vector3(flips[i].x, flips[i].y, 1f);
            RawImage img = k.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.color = Green;
            img.raycastTarget = false;
            c.corners[i] = k;
        }
        Animate(c, 0f);
        return c;
    }

    void Open(string npcId, string bpId)
    {
        Remove(bpId);
        NpcChatWindow.Ensure().Open(npcId);
    }

    // 头像框的四个小角。
    static void SmallCorners(RectTransform box, float size)
    {
        Texture2D tex = HoverInfo.SharedCornerTexture();
        float k = Mathf.Clamp(size / 60f, 0.4f, 1f);
        float cs = HoverInfo.CornerSize * k;
        Vector2[] flips = { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
        Vector2[] pos = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
        for (int i = 0; i < 4; i++)
        {
            RectTransform r = NewRect("C" + i, box);
            r.anchorMin = r.anchorMax = pos[i];
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(cs, cs);
            r.pivot = new Vector2(HoverInfo.CornerPad / HoverInfo.CornerSize, 1f - HoverInfo.CornerPad / HoverInfo.CornerSize);
            r.localScale = new Vector3(flips[i].x, flips[i].y, 1f);
            RawImage img = r.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.color = Green;
            img.raycastTarget = false;
        }
    }

    // NPC 在地图上用的图（当头像）。
    public static Sprite NpcSprite(string npcId)
    {
        NpcMover m = string.IsNullOrEmpty(npcId) ? null : NpcView.GetMover(npcId);
        if (m == null) return null;
        SpriteRenderer sr = m.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.sprite : null;
    }

    static Sprite DotSprite()
    {
        if (_dot != null) return _dot;
        const int n = 32;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - r) * n * 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply(false);
        return _dot = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    static TextMeshProUGUI NewText(Transform parent, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = GameFonts.Find();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = color;
        t.richText = true;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
}

```

---

## ScreenEffectManager.cs
路径：`Assets/Scripts/ScreenEffectManager.cs`

```csharp
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 通用屏幕效果系统：提供「闪色」「相机震动」「横幅文字」三种效果。
// 各事件可组合调用，做出各自的视觉反馈。运行时自建所需UI，不依赖预先摆放。
//
// 【用法】
//   场景里建个空物体挂本脚本。事件里调用：
//     ScreenEffectManager.Instance.Flash(color, duration);
//     ScreenEffectManager.Instance.Shake(strength, duration);
//     ScreenEffectManager.Instance.Banner("空间扭曲", color);
//   或用组合快捷方法 PlayEventEffect(type)。
// 横幅是识别框样式（见 UiStyle）：红色细边 + 左上角红标签「anomaly : space_warp」+ 大字 + 一行等宽小字；
//   出现时先画一条横线，再从这条线上下展开。
public class ScreenEffectManager : MonoBehaviour
{
    public static ScreenEffectManager Instance { get; private set; }

    private Canvas _canvas;          // 专用的顶层Canvas（盖在最上面）
    private Image _flashImage;       // 全屏闪色用的Image
    private RectTransform _bannerBox; // 横幅的框
    private TextMeshProUGUI _bannerText;
    private TextMeshProUGUI _bannerSub;  // 框里下面那行等宽小字
    private TMP_Text _bannerTag;
    private Image _bannerFrame;
    private CanvasGroup _bannerGroup;
    private Coroutine _bannerCo;

    private Camera _cam;
    private Vector3 _camBasePos;
    private Coroutine _shakeCo;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
    }

    void Start()
    {
        _cam = Camera.main;
        if (_cam != null) _camBasePos = _cam.transform.localPosition;
    }

    // 运行时创建一个顶层Canvas + 闪色Image + 横幅Text。
    void BuildUI()
    {
        // 顶层Canvas
        GameObject canvasGo = new GameObject("ScreenEffectCanvas");
        canvasGo.transform.parent = transform;
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 999; // 盖在所有UI之上
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f); // 和其它界面同一个基准
        scaler.matchWidthOrHeight = 0.5f;

        // 全屏闪色Image（初始透明，不挡点击）
        GameObject flashGo = new GameObject("FlashImage");
        flashGo.transform.parent = canvasGo.transform;
        _flashImage = flashGo.AddComponent<Image>();
        _flashImage.color = new Color(0, 0, 0, 0);
        _flashImage.raycastTarget = false;
        RectTransform fr = _flashImage.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
        fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;

        // 横幅（屏幕中上方）：深色半透明底 + 红色细边 + 左上角标签 + 大字 + 等宽小字
        GameObject bannerGo = new GameObject("Banner", typeof(RectTransform));
        bannerGo.transform.SetParent(canvasGo.transform, false);
        _bannerBox = (RectTransform)bannerGo.transform;
        _bannerBox.anchorMin = _bannerBox.anchorMax = new Vector2(0.5f, 0.76f);
        _bannerBox.pivot = new Vector2(0.5f, 0.5f);
        _bannerBox.sizeDelta = new Vector2(640f, 150f);
        Image bbg = bannerGo.AddComponent<Image>();
        bbg.color = new Color(UiStyle.Panel.r, UiStyle.Panel.g, UiStyle.Panel.b, 0.86f);
        bbg.raycastTarget = false;
        _bannerFrame = UiStyle.Frame(_bannerBox, UiStyle.Red, 2f);
        _bannerTag = UiStyle.Tag(_bannerBox, "anomaly : detected", UiStyle.Red, 16f);

        TMP_FontAsset jp = GameFonts.Find();
        _bannerText = BannerText("Text", jp, 46f, new Vector2(0f, -18f));
        _bannerText.fontStyle = FontStyles.Bold;
        _bannerSub = BannerText("Sub", UiStyle.Mono, 17f, new Vector2(0f, -62f));
        _bannerSub.color = UiStyle.RedText;

        _bannerGroup = bannerGo.AddComponent<CanvasGroup>();
        _bannerGroup.alpha = 0;
        _bannerGroup.blocksRaycasts = false;
        _bannerGroup.interactable = false;
    }

    TextMeshProUGUI BannerText(string name, TMP_FontAsset font, float size, Vector2 centerOffset)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(_bannerBox, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = UiStyle.TextMain;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = false;
        t.raycastTarget = false;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(-24f, size + 14f);
        rt.anchoredPosition = centerOffset + new Vector2(0f, 26f);
        return t;
    }

    // ============ 三种基础效果 ============

    // 屏幕闪色：color淡入到峰值透明度再淡出。
    public void Flash(Color color, float duration = 0.6f, float maxAlpha = 0.5f)
    {
        StartCoroutine(FlashCo(color, duration, maxAlpha));
    }
    IEnumerator FlashCo(Color color, float duration, float maxAlpha)
    {
        float half = duration * 0.5f;
        // 淡入
        for (float t = 0; t < half; t += Time.deltaTime)
        {
            float a = Mathf.Lerp(0, maxAlpha, t / half);
            _flashImage.color = new Color(color.r, color.g, color.b, a);
            yield return null;
        }
        // 淡出
        for (float t = 0; t < half; t += Time.deltaTime)
        {
            float a = Mathf.Lerp(maxAlpha, 0, t / half);
            _flashImage.color = new Color(color.r, color.g, color.b, a);
            yield return null;
        }
        _flashImage.color = new Color(color.r, color.g, color.b, 0);
    }

    // 相机震动：只算一个偏移量。有 CameraController（缩放 / 拖动）时由它叠加到镜头上；
    // 没有时这里直接加减偏移——都不会把镜头"复位"到开局位置（否则缩放、拖动过的画面会被拉回去）。
    public static Vector3 ShakeOffset { get; private set; }

    public void Shake(float strength = 0.15f, float duration = 0.4f)
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;
        if (_shakeCo != null) StopCoroutine(_shakeCo);
        SetShake(Vector3.zero);
        _shakeCo = StartCoroutine(ShakeCo(strength, duration));
    }
    IEnumerator ShakeCo(float strength, float duration)
    {
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float damper = 1f - (t / duration); // 逐渐减弱
            Vector2 off = Random.insideUnitCircle * strength * damper;
            SetShake(new Vector3(off.x, off.y, 0));
            yield return null;
        }
        SetShake(Vector3.zero); // 复位（只去掉偏移）
        _shakeCo = null;
    }

    void SetShake(Vector3 off)
    {
        if (CameraController.Instance == null && _cam != null)
            _cam.transform.localPosition += off - ShakeOffset;
        ShakeOffset = off;
    }

    // 横幅：短暂显示一个识别框（大字 = text）。color 用在大字的微光上（各事件自己的颜色）；
    // tag = 左上角标签里冒号后面的词（如 "space_warp"），不给就是 "detected"。
    public void Banner(string text, Color color, float holdTime = 1.5f, string tag = null)
    {
        if (_bannerCo != null) StopCoroutine(_bannerCo); // 连着来两个事件：后一个直接替换前一个
        _bannerCo = StartCoroutine(BannerCo(text, color, holdTime, tag));
    }
    IEnumerator BannerCo(string text, Color color, float holdTime, string tag)
    {
        _bannerText.text = text;
        _bannerText.color = Color.Lerp(UiStyle.TextMain, color, 0.35f);
        UiStyle.SetTag(_bannerTag, "anomaly : " + (string.IsNullOrEmpty(tag) ? "detected" : tag), UiStyle.Red);
        int day = WorldManager.Instance != null && WorldManager.Instance.world != null ? WorldManager.Instance.world.day : 0;
        _bannerSub.text = ">> ANOMALY DETECTED // DAY " + day.ToString("00");

        // 框的宽度跟着大字走
        float w = Mathf.Max(_bannerText.GetPreferredValues(text).x, _bannerSub.GetPreferredValues(_bannerSub.text).x) + 96f;
        w = Mathf.Max(w, UiStyle.TagWidth(_bannerTag) + 140f);
        _bannerBox.sizeDelta = new Vector2(Mathf.Clamp(w, 520f, 1500f), 150f);

        // 出现：先画一条横线（从中间往两边），再从横线上下展开，最后文字闪两下亮起来
        _bannerGroup.alpha = 1;
        _bannerText.alpha = 0f; _bannerSub.alpha = 0f;
        const float lineTime = 0.16f, openTime = 0.16f;
        for (float t = 0; t < lineTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / lineTime, 3f);
            _bannerBox.localScale = new Vector3(k, 0.03f, 1f);
            yield return null;
        }
        for (float t = 0; t < openTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / openTime, 3f);
            _bannerBox.localScale = new Vector3(1f, Mathf.Lerp(0.03f, 1f, k), 1f);
            yield return null;
        }
        _bannerBox.localScale = Vector3.one;
        float[] blink = { 1f, 0.2f, 1f, 0.4f, 1f };
        foreach (float a in blink)
        {
            _bannerText.alpha = a; _bannerSub.alpha = a;
            yield return new WaitForSecondsRealtime(0.04f);
        }

        yield return new WaitForSeconds(holdTime);
        // 淡出
        for (float t = 0; t < 0.5f; t += Time.deltaTime)
        { _bannerGroup.alpha = 1 - t / 0.5f; yield return null; }
        _bannerGroup.alpha = 0;
        _bannerCo = null;
    }

    // ============ 事件专用组合效果 ============
    // 事件里直接调这个，传事件type，播放对应的组合视觉。
    public void PlayEventEffect(string type)
    {
        switch (type)
        {
            case "space_warp": // 空间扭曲：紫色闪 + 较强震动 + 横幅
                Flash(new Color(0.49f, 0.36f, 1f), 0.5f, 0.45f); // 紫
                Shake(0.25f, 0.5f);
                Banner(GetBannerText("event_banner_space_warp"), new Color(0.49f, 0.36f, 1f), 1.5f, "space_warp");
                break;

            case "time_disorder": // 时间失序：青白闪 + 轻微震动 + 横幅
                Flash(new Color(0.6f, 0.9f, 1f), 0.8f, 0.4f); // 青白
                Shake(0.08f, 0.3f);
                Banner(GetBannerText("event_banner_time_disorder"), new Color(0.31f, 0.66f, 1f), 1.5f, "time_disorder");
                break;

            case "storm": // 亚空间风暴：铅灰闪 + 持续震动 + 横幅
                Flash(new Color(0.35f, 0.4f, 0.45f), 0.9f, 0.5f);
                Shake(0.18f, 1.2f);
                Banner(GetBannerText("event_banner_storm"), new Color(0.75f, 0.85f, 0.95f), 1.5f, "storm");
                break;

            case "creature_incursion": // 造物来袭：暗红闪 + 震动 + 横幅
                Flash(new Color(0.45f, 0.05f, 0.1f), 0.7f, 0.5f);
                Shake(0.15f, 0.6f);
                Banner(GetBannerText("event_banner_creature_incursion"), new Color(1f, 0.45f, 0.5f), 1.6f, "creature_incursion");
                break;

            case "raid": // 掠夺者来袭：橙闪 + 轻震 + 横幅
                Flash(new Color(0.9f, 0.45f, 0.1f), 0.5f, 0.4f);
                Shake(0.08f, 0.4f);
                Banner(GetBannerText("event_banner_raid"), new Color(1f, 0.7f, 0.35f), 1.6f, "raid");
                break;

            case "whisper_vision": // 低语与幻象：暗紫黑雾 + 无震动 + 横幅
                Flash(new Color(0.15f, 0.05f, 0.2f), 1.2f, 0.55f); // 暗紫
                Banner(GetBannerText("event_banner_whisper_vision"), new Color(0.7f, 0.5f, 0.9f), 1.5f, "whisper_vision");
                break;

            default:
                break;
        }
    }

    // 按当前语言取横幅文字（LocalizationManager 不存在时兜底返回 key本身，避免报空）。
    string GetBannerText(string key)
    {
        return LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    }
}

```

---

## WorldClickRouter.cs
路径：`Assets/Scripts/WorldClickRouter.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// 场景点击统一入口（界面层）：鼠标左键点地图上的东西 → 弹出对应的窗口。
//   · 幸存者（NPC）   → 对话窗口（NpcChatWindow，原来写在 NPC 预制体的 NpcClickHandler 里）
//   · ABA 队员 / 敌人 → 信息浮窗（名字、生命、状态……）
//   · 建筑           → 信息浮窗（名字、类别、耐久、电力）；终端机这种有自己面板的，交给它自己（IWorldClick）
//   · 资源点         → 信息浮窗（能采到什么、采集进度）
//   点空地 / 右键 / Esc 关掉信息浮窗；目标死了 / 没了浮窗自己关。
//   蓝图（规划区）不管：点蓝图照旧由 ConstructionManager 弹施工指派。建造模式 / 接电线时不响应。
//
// 【怎么判断点中了谁】不靠 OnMouseDown（它只发给鼠标下第一个碰撞体，主场景地面 Tilemap 的碰撞体会把 NPC 挡住；
//   敌人、ABA 队员身上也没有碰撞体）。改成：人物看身上精灵图的范围（选离鼠标最近的），建筑 / 资源看鼠标所在的格子。
//   优先级：NPC > ABA 队员 > 敌人 > 建筑 > 资源（人站在建筑上时点的是人）。
//
// 【以后加新东西的弹窗】不用改这里：
//   · 想自己开专用面板：在那个物体上的脚本实现 IWorldClick（返回 true = 自己处理了）。
//   · 想改信息浮窗的内容：实现 IWorldInfo（标题、几行文字、血条）。
// 场景里不用摆：游戏一开始自动生成（跨场景保留）。
// ============================================================================

// 被点中时自己处理（比如终端机打开终端面板）。返回 true = 处理了，不再弹通用信息浮窗。
public interface IWorldClick
{
    bool OnWorldClick();
}

// 自定义信息浮窗的内容（不实现就用这里按类型写好的默认内容）。
public interface IWorldInfo
{
    string InfoTag { get; }                    // 浮窗左上角的小标签（英文短词，如 "turret"）
    string InfoTitle { get; }                  // 标题（名字）
    float InfoHp01 { get; }                    // 血条 0~1；< 0 = 不显示血条
    void InfoLines(List<string> lines);        // 往里加几行说明（可以用 TMP 富文本）
}

public class WorldClickRouter : MonoBehaviour
{
    public static WorldClickRouter Instance { get; private set; }

    [Header("信息浮窗")]
    public float width = 300f;
    public float refreshInterval = 0.25f;      // 浮窗里的数值多久刷新一次（秒）
    [Tooltip("人物精灵范围往外放宽多少（单位），太小的角色也好点")]
    public float pickPadding = 0.06f;

    enum Kind { None, Npc, Aba, Enemy, Building, Resource }

    struct Target
    {
        public Kind kind;
        public GameObject go;
        public bool Valid => kind != Kind.None && go != null;
    }

    Camera _cam;
    UiPopup _popup;
    TextMeshProUGUI _title, _lines;
    RectTransform _barBg, _barFill;
    Image _barFillImg;
    Target _shown;
    float _nextRefresh;
    readonly List<string> _buf = new List<string>();

    static readonly Color HpGreen = new Color(0.47f, 0.82f, 0.5f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (Instance == null) new GameObject("WorldClickRouter").AddComponent<WorldClickRouter>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ============ 每帧 ============

    void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) HandleClick(mouse);
            else if (mouse.rightButton.wasPressedThisFrame && !PointerOverUI(mouse)) CloseInfo();
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) CloseInfo();

        if (_popup != null && _popup.IsOpen)
        {
            if (!StillValid(_shown)) { CloseInfo(); return; }
            if (Time.unscaledTime >= _nextRefresh) { Fill(_shown); _nextRefresh = Time.unscaledTime + refreshInterval; }
            Follow(_shown);
        }
    }

    void HandleClick(Mouse mouse)
    {
        if (PointerOverUI(mouse)) return;                                        // 点在界面上：让按钮 / 输入框处理
        if (WireTool.Active || (BuildManager.Instance != null && BuildManager.Instance.IsBuildMode)) return;
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;
        Vector2 sp = mouse.position.ReadValue();
        Vector3 wp = _cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -_cam.transform.position.z));
        wp.z = 0f;

        Target t = Pick(wp);
        if (!t.Valid) { CloseInfo(); return; }

        if (t.kind == Kind.Npc) { CloseInfo(); OpenNpc(t.go.GetComponent<NpcView>()); return; }

        IWorldClick custom = t.go.GetComponentInParent<IWorldClick>();
        if (custom != null && custom.OnWorldClick()) { CloseInfo(); return; }  // 有专用面板的（终端机等）

        ShowInfo(t);
    }

    // ============ 点中了谁 ============

    Target Pick(Vector3 wp)
    {
        GridManager g = GridManager.Instance;
        Vector2Int cell = g != null ? g.WorldToCell(wp) : Vector2Int.zero;
        bool onSite = g != null && ConstructionSite.At(cell) != null;           // 蓝图：交给施工指派

        // 1. 幸存者
        GameObject best = null; float bestD = float.MaxValue;
        foreach (NpcView v in NpcView.GetAllViews())
            if (v != null && !string.IsNullOrEmpty(v.npcId) && v.gameObject.activeInHierarchy) Consider(v.gameObject, wp, ref best, ref bestD);
        if (best == null)
            foreach (Collider2D h in Physics2D.OverlapPointAll(wp))            // 兜底：NPC 身上的碰撞体
            {
                NpcView v = h != null ? h.GetComponentInParent<NpcView>() : null;
                if (v != null && !string.IsNullOrEmpty(v.npcId)) { best = v.gameObject; break; }
            }
        if (best != null) return new Target { kind = Kind.Npc, go = best };
        if (onSite) return default(Target);

        // 2. ABA 队员
        foreach (AbaOperative a in AbaOperative.All)
            if (a != null && a.Alive && a.Visible) Consider(a.gameObject, wp, ref best, ref bestD);
        if (best != null) return new Target { kind = Kind.Aba, go = best };

        // 3. 敌人
        foreach (Enemy e in Enemy.All)
            if (e != null && e.Alive && e.Visible) Consider(e.gameObject, wp, ref best, ref bestD);
        if (best != null) return new Target { kind = Kind.Enemy, go = best };

        // 4. 有自己点击处理的东西（IWorldClick，比如场景里摆的终端机）：看碰撞体
        foreach (Collider2D h in Physics2D.OverlapPointAll(wp))
        {
            if (h == null) continue;
            if (h.GetComponentInParent<IWorldClick>() is Component c) return new Target { kind = Kind.Building, go = c.gameObject };
        }

        // 5. 建筑：先看鼠标所在的格子，再看高出占地的那部分图（风机、终端机的上半截）
        if (g != null)
        {
            BuildingFootprint fp = BuildingFootprint.At(cell);
            if (fp == null)
                foreach (BuildingFootprint f in BuildingFootprint.All)
                    if (f != null && f.GetComponent<ConstructionSite>() == null) Consider(f.gameObject, wp, ref best, ref bestD);
            if (fp != null && fp.GetComponent<ConstructionSite>() == null) best = fp.gameObject;
            if (best != null) return new Target { kind = Kind.Building, go = best };

            // 6. 资源点
            ResourceNode r = ResourceNode.At(cell);
            if (r != null) return new Target { kind = Kind.Resource, go = r.gameObject };
        }
        return default(Target);
    }

    // 鼠标在这个物体的精灵图范围里 → 记下离中心最近的那个
    void Consider(GameObject go, Vector3 wp, ref GameObject best, ref float bestD)
    {
        if (!SpriteBounds(go, out Bounds b)) return;
        b.Expand(pickPadding * 2f);
        if (!b.Contains(new Vector3(wp.x, wp.y, b.center.z))) return;
        float d = ((Vector2)b.center - (Vector2)wp).sqrMagnitude;
        if (d < bestD) { bestD = d; best = go; }
    }

    // 物体身上看得见的精灵图合起来的范围（不算地面层的影子、血迹）
    static bool SpriteBounds(GameObject go, out Bounds b)
    {
        b = default(Bounds);
        bool any = false;
        foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null || !sr.enabled || sr.sprite == null || sr.sortingOrder < 0 || sr.color.a < 0.05f) continue;
            if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
        }
        return any;
    }

    static bool StillValid(Target t)
    {
        if (!t.Valid || !t.go.activeInHierarchy) return false;
        switch (t.kind)
        {
            case Kind.Aba: { AbaOperative a = t.go.GetComponent<AbaOperative>(); return a != null && a.Alive; }
            case Kind.Enemy: { Enemy e = t.go.GetComponent<Enemy>(); return e != null && e.Alive; }
        }
        return true;
    }

    // ============ 幸存者：对话窗口 ============

    static void OpenNpc(NpcView v)
    {
        if (v == null || string.IsNullOrEmpty(v.npcId)) return;
        NpcAgent agent = FindAnyObjectByType<NpcAgent>();
        if (agent != null) agent.SwitchTarget(v.npcId);    // 同时切换对话目标（里面会打开窗口）
        else NpcChatWindow.Ensure().Open(v.npcId);
    }

    // ============ 信息浮窗 ============

    void ShowInfo(Target t)
    {
        EnsurePopup();
        _shown = t;
        Vector2 size = Fill(t);
        _nextRefresh = Time.unscaledTime + refreshInterval;
        Vector2 origin = AnchorCanvas(t);
        _popup.OpenCanvas(origin, TopLeftFor(origin, size), size, true);
    }

    public void CloseInfo()
    {
        if (_popup != null && _popup.IsOpen) _popup.Close();
        _shown = default(Target);
    }

    // 浮窗跟着目标走（目标在动的时候）
    void Follow(Target t)
    {
        if (_popup.Animating) return;
        Vector2 origin = AnchorCanvas(t);
        _popup.PlaceCanvas(TopLeftFor(origin, _popup.Size));
    }

    Vector2 AnchorCanvas(Target t)
    {
        if (_cam == null) _cam = Camera.main;
        Vector3 p = t.go.transform.position;
        if (SpriteBounds(t.go, out Bounds b)) p = new Vector3(b.max.x, b.center.y, 0f);   // 目标的右边缘
        Vector3 s = _cam != null ? _cam.WorldToScreenPoint(p) : Vector3.zero;
        return _popup.ToCanvas(s);
    }

    Vector2 TopLeftFor(Vector2 origin, Vector2 size)
    {
        Vector2 tl = origin + new Vector2(40f, size.y * 0.5f + 30f);
        if (tl.x + size.x > _popup.CanvasSize.x - 8f) tl.x = origin.x - 40f - size.x - 120f;   // 右边放不下就放左边
        return tl;
    }

    // 按目标类型写内容，返回浮窗大小
    Vector2 Fill(Target t)
    {
        string tag, title; float hp01 = -1f;
        _buf.Clear();
        IWorldInfo info = t.go.GetComponentInParent<IWorldInfo>();
        if (info != null) { tag = info.InfoTag; title = info.InfoTitle; hp01 = info.InfoHp01; info.InfoLines(_buf); }
        else
            switch (t.kind)
            {
                case Kind.Aba: FillAba(t.go.GetComponent<AbaOperative>(), out tag, out title, out hp01); break;
                case Kind.Enemy: FillEnemy(t.go.GetComponent<Enemy>(), out tag, out title, out hp01); break;
                case Kind.Building: FillBuilding(t.go, out tag, out title, out hp01); break;
                case Kind.Resource: FillResource(t.go.GetComponent<ResourceNode>(), out tag, out title); break;
                default: tag = "info"; title = t.go.name; break;
            }

        _popup.SetTag(string.IsNullOrEmpty(tag) ? "info" : tag);
        _title.text = title;
        _lines.text = string.Join("\n", _buf);

        float y = UiStyle.TagH + 10f;
        Place(_title.rectTransform, 14f, y, width - 28f, 26f);
        y += 30f;
        bool bar = hp01 >= 0f;
        _barBg.gameObject.SetActive(bar);
        if (bar)
        {
            Place(_barBg, 14f, y, width - 28f, 6f);
            _barFill.anchorMax = new Vector2(Mathf.Clamp01(hp01), 1f);
            _barFillImg.color = hp01 > 0.5f ? HpGreen : (hp01 > 0.25f ? UiStyle.Yellow : UiStyle.Red);
            y += 14f;
        }
        float lh = _buf.Count > 0 ? _lines.GetPreferredValues(_lines.text, width - 28f, 0f).y : 0f;
        Place(_lines.rectTransform, 14f, y, width - 28f, lh);
        y += lh + 12f;

        Vector2 size = new Vector2(width, y);
        if (_popup.IsOpen && !_popup.Animating && _popup.Size != size) _popup.Resize(size);
        return size;
    }

    void FillEnemy(Enemy e, out string tag, out string title, out float hp01)
    {
        tag = "enemy"; title = e != null ? e.Name : "?"; hp01 = -1f;
        if (e == null || e.Def == null) return;
        EnemyDef d = e.Def;
        float max = Mathf.Max(1f, Mathf.Max(d.maxHp, e.Hp));
        hp01 = e.Hp / max;
        _buf.Add(Row("wclick_hp", Mathf.CeilToInt(e.Hp) + " / " + Mathf.CeilToInt(max)));
        _buf.Add(Row("wclick_kind", L(d.kind == EnemyKind.Creature ? "wclick_creature" : "wclick_human") + " · " + L(d.tier == EnemyTier.Strong ? "wclick_strong" : "wclick_weak")));
        _buf.Add(Row("wclick_goal", L("wclick_goal_" + e.goal.ToString().ToLowerInvariant())));
        _buf.Add(Row("wclick_state", L("wclick_st_" + e.state.ToString().ToLowerInvariant())));
        _buf.Add(Row("wclick_dmg", d.damage.ToString("0.#") + "  (" + L(d.attackRange > 1.5f ? "wclick_ranged" : "wclick_melee") + ")"));
        if (d.wallDamage > 0f) _buf.Add(Warn(L("wclick_wallbreaker")));
        if (d.sanityAura > 0f) _buf.Add(Warn(L("wclick_sanity")));
    }

    void FillAba(AbaOperative a, out string tag, out string title, out float hp01)
    {
        tag = "aba"; title = "?"; hp01 = -1f;
        if (a == null) return;
        title = LF("wclick_aba_title", a.Callsign);
        float max = Mathf.Max(1f, a.MaxHp);
        hp01 = a.Hp / max;
        _buf.Add(Row("wclick_hp", Mathf.CeilToInt(a.Hp) + " / " + Mathf.CeilToInt(max)));
        _buf.Add(Row("wclick_stamina", Mathf.RoundToInt(a.Stamina) + " / 100"));
        if (a.Weapon != null)
        {
            string w = a.Weapon.def != null ? a.Weapon.def.Label : a.Weapon.id;
            string mag = a.Reloading ? L("wclick_reloading") : Mathf.RoundToInt(a.MagFraction * a.Weapon.magSize) + " / " + a.Weapon.magSize;
            _buf.Add(Row("wclick_weapon", w + "   " + mag));
        }
    }

    void FillBuilding(GameObject go, out string tag, out string title, out float hp01)
    {
        tag = "building"; hp01 = -1f;
        BuildingFootprint fp = go.GetComponent<BuildingFootprint>();
        BuildableData d = StructureHealth.DataOf(fp);
        title = d != null ? d.LocalizedName : L("wclick_building");
        if (d != null) _buf.Add(Row("wclick_category", L("wclick_cat_" + d.category.ToString().ToLowerInvariant())));
        StructureHealth sh = go.GetComponent<StructureHealth>();
        if (sh != null && sh.maxHp > 0f)
        {
            hp01 = sh.hp / sh.maxHp;
            _buf.Add(Row("wclick_dura", Mathf.CeilToInt(sh.hp) + " / " + Mathf.CeilToInt(sh.maxHp)));
        }
        else _buf.Add(Row("wclick_dura", L("wclick_intact")));
        PowerNode pn = go.GetComponentInChildren<PowerNode>();
        if (pn != null)
        {
            string p = L(pn.powered || pn.IsGenerator ? "wclick_powered" : "wclick_unpowered");
            if (pn.IsStorage) p += "   " + L("wclick_charge") + " " + Mathf.RoundToInt(pn.charge);
            _buf.Add(Row("wclick_power", p));
        }
        if (fp != null) _buf.Add(Row("wclick_size", fp.size.x + " × " + fp.size.y));
    }

    void FillResource(ResourceNode r, out string tag, out string title)
    {
        tag = "resource"; title = "?";
        if (r == null) return;
        bool jp = IsJp;
        title = r.DisplayName(jp);
        // HoverText 第一行是加粗的名字（标题已经有了），后面几行是采集信息
        string[] parts = r.HoverText(jp).Split('\n');
        for (int i = 1; i < parts.Length; i++) _buf.Add(parts[i]);
    }

    // ============ 浮窗外观 ============

    void EnsurePopup()
    {
        if (_popup != null) return;
        _popup = UiPopup.Create("WorldInfoPopup", 70);
        _popup.transform.SetParent(transform, false);
        _popup.KeepTether = false;      // 目标会动：连线会跟不上，打开完就收掉
        _popup.Interactable = false;    // 鼠标穿过去（不挡地图点击）
        RectTransform body = _popup.Body;

        _title = NewText(body, 19f);
        _title.fontStyle = FontStyles.Bold;

        _barBg = NewRect("HpBar", body);
        Image bg = _barBg.gameObject.AddComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.12f);
        bg.raycastTarget = false;
        _barFill = NewRect("Fill", _barBg);
        _barFill.anchorMin = Vector2.zero; _barFill.anchorMax = Vector2.one;
        _barFill.offsetMin = _barFill.offsetMax = Vector2.zero;
        _barFillImg = _barFill.gameObject.AddComponent<Image>();
        _barFillImg.raycastTarget = false;

        _lines = NewText(body, 15f);
        _lines.color = UiStyle.TextSub;
        _lines.textWrappingMode = TextWrappingModes.Normal;
        _lines.overflowMode = TextOverflowModes.Overflow;
        _lines.lineSpacing = 6f;
    }

    static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
    }

    static TextMeshProUGUI NewText(Transform parent, float size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = GameFonts.Find();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = UiStyle.TextMain;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // ============ 小工具 ============

    static string Row(string labelKey, string value) => "<color=#8E9490>" + L(labelKey) + "</color>   " + value;
    static string Warn(string text) => "<color=#FF6B61>" + text + "</color>";

    static bool PointerOverUI(Mouse mouse)
    {
        if (EventSystem.current == null) return false;
        PointerEventData data = new PointerEventData(EventSystem.current) { position = mouse.position.ReadValue() };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, results);
        return results.Count > 0;
    }

    static bool IsJp => LocalizationManager.Instance != null && LocalizationManager.Instance.current == Language.Japanese;
    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] a) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, a) : string.Format(key, a);
}

```

---

## TerminalPanelUI.cs
路径：`Assets/Scripts/TerminalPanelUI.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

// AI 终端机面板：点击终端机打开。画面是一台老电脑的命令台（TerminalConsole）：
//   · 第一次启动（以及断电后重新上线）：显像管开机 → 一屏 BIOS / DOS 风格的开机滚动（TerminalBoot，脚本在本地化表 term_boot_xx）
//     → login: AI → ACCESS GRANTED → 主菜单。按任意键 / 点屏幕可以跳过。之后再打开直接进主菜单。
//   · 主菜单：终端机信息（等级、算力槽、发电、储电、用电、天气、净化水）+ 分级菜单：
//       [1] 科技     → 科技列表 → 科技详情（研究）
//       [2] 登录成员 → 成员列表（NPC）→ 成员档案（建立通讯 = 打开对话 / 定位 = 镜头移过去）
//       [3] 合成     → 配方列表 → 配方详情（合成）
//       [4] 升级     → 升级列表 → 升级详情（升级）
//       [5] 能源管理 → 电网 / 水源概况 + 用电设备 → 设备（调档位）
//       [6] 任务队列 （算力槽里正在处理 / 排队的任务）
//       [0] 注销     （显像管关机，关掉面板）
//   · 操作：数字键选菜单（或鼠标点那一行），Backspace / Esc 返回上一级（主菜单按 Esc = 注销）。
//     列表一页 7 项，[8] 上一页 [9] 下一页。按下的数字会先出现在提示符后面，再执行。
//   · 终端机断电 / 停机：显示离线画面；恢复后自动重新开机。
// 窗口还是游戏里统一的浮窗（UiPopup：深色底 + 淡绿细框 + 左上角标签「terminal : online」），打开时上沿拉开再往下展开（没有从终端机伸过来的线）。
// 挂在场景里的常驻空物体上（和 TerminalDatabase 放一起即可），不要挂在终端机预制体上。
public class TerminalPanelUI : MonoBehaviour
{
    public static TerminalPanelUI Instance { get; private set; }

    [Header("字体（拖入中日文 TMP 字体，否则中文会变方块）")]
    public TMP_FontAsset font;

    [Header("设置")]
    public float refreshInterval = 0.25f; // 打开时多久刷新一次（进度条要动，所以快一点）
    [Tooltip("每次打开都播开机滚动（调试用）；关掉 = 只在第一次启动 / 断电后重新上线时播")]
    public bool bootEveryTime = false;

    enum TPage { Offline, Home, TechList, TechDetail, Users, UserDetail, CraftList, CraftDetail, UpgradeList, UpgradeDetail, Power, Device, Jobs }

    const float W = 960f, H = 620f;   // 浮窗大小（1920×1080 下的界面单位）
    const int PerPage = 7;            // 列表一页几项（数字键 1~7；8 / 9 翻页；0 返回）
    const int DevPerPage = 5;         // 能源页上面还有概况，设备一页少放几个

    const string OkHex = TerminalConsole.OkHex, WarnHex = TerminalConsole.WarnHex, BadHex = TerminalConsole.BadHex;
    const string PurpleHex = TerminalConsole.PurpleHex, BrightHex = TerminalConsole.BrightHex;
    static readonly Color OkColor = new Color(0.455f, 0.86f, 0.55f, 1f);
    static readonly Color BadColor = new Color(1f, 0.42f, 0.42f, 1f);

    UiPopup _popup;
    TerminalConsole _con;
    TerminalBoot _boot;
    TPage _page = TPage.Home;
    int _pageNo, _listPageNo;   // 列表现在第几页 / 进详情前列表在第几页
    string _sel;                // 详情页的对象：配方 / 科技 id、升级到的等级、NPC id
    PowerNode _selDev;
    float _timer, _bootEndWait = -1f, _pendingT;
    Action _pending;            // 按了数字键：先在提示符上显示，过一小会儿再执行
    bool _opening, _booting, _closing;
    int _bootedFor;             // 已经开过机的终端机（GetInstanceID）；断电 / 换了一台就要重新开机
    string _tagText;

    readonly List<TerminalConsole.Spec> _specs = new List<TerminalConsole.Spec>();
    readonly List<TerminalConsole.Spec> _specPool = new List<TerminalConsole.Spec>();
    int _specN;
    readonly Dictionary<int, Action> _acts = new Dictionary<int, Action>();   // 这一页每个数字键做什么
    readonly Dictionary<int, string> _why = new Dictionary<int, string>();    // 不能选的菜单：为什么

    public bool IsOpen => _popup != null && _popup.IsOpen;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
    }

    // ================= 打开 / 关闭 =================

    // 打开面板（TerminalClickHandler 点击终端机时调用）。已经开着就什么都不做。
    public void Open()
    {
        TerminalController tc = TerminalController.Instance;
        if (tc == null || IsOpen) return;
        EnsureConsole();
        Vector2 cs = _popup.CanvasSize;
        Vector2 tl = new Vector2((cs.x - W) * 0.5f, (cs.y + H) * 0.5f);   // 屏幕正中
        _closing = false;
        _pending = null;
        _con.CancelCrt();
        _con.ClearScreen();          // 浮窗展开时是黑屏，展开完再开机 / 进菜单
        _con.SetSkipZone(false);
        _con.SetChrome(false);
        _popup.OpenCanvas(tl, tl, new Vector2(W, H), false);   // 没有起点：不画从终端机伸过来的线，直接上沿展开
        _opening = true;
        RefreshTag(tc);
    }

    // 立刻关掉（右上角 [x]、进建造模式、打开对话……）。
    public void Close()
    {
        _closing = false;
        _opening = false;
        _pending = null;
        _booting = false;
        _boot = null;
        if (_con != null) _con.CancelCrt();
        if (_popup != null) _popup.Close();
    }

    // 注销：显像管关机动画，播完关掉。
    void Logout()
    {
        if (_closing) return;
        _closing = true;
        _con.Feedback("> " + L("term_logout_msg"), TerminalConsole.Dim, 1f);
        _con.CrtOff(() => { _closing = false; if (_popup != null) _popup.Close(); });
    }

    // ================= 每帧 =================

    void Update()
    {
        TerminalController tc = TerminalController.Instance;
        if (tc != null && !tc.IsOnline()) _bootedFor = 0;   // 断电 / 停机：下次要重新开机
        if (_popup == null || !_popup.IsOpen) return;
        if (tc == null) { Close(); return; }                // 终端机被拆了
        if (BuildManager.Instance != null && BuildManager.Instance.IsBuildMode) { Close(); return; }   // 进建造模式：收起

        float dt = Time.unscaledDeltaTime;
        _con.Tick(dt);
        RefreshTag(tc);

        if (_opening)
        {
            if (!_popup.Animating) AfterOpen(tc);
            return;
        }
        if (_booting) { TickBoot(dt); return; }
        if (_closing) return;

        // 断电 → 离线画面；恢复供电 → 重新开机
        if (!tc.IsOnline() && _page != TPage.Offline) { ShowOffline(); return; }
        if (tc.IsOnline() && _page == TPage.Offline) { StartBoot(); return; }

        if (_pending != null)
        {
            _pendingT -= dt;
            if (_pendingT <= 0f) RunPending();
        }
        else HandleKeys();

        _timer += dt;
        if (_timer >= refreshInterval) { _timer = 0f; Render(false); }
    }

    // 浮窗展开完了：第一次（或断电重启后）播开机滚动，否则直接进主菜单。
    void AfterOpen(TerminalController tc)
    {
        _opening = false;
        if (!tc.IsOnline()) { ShowOffline(); return; }
        if (bootEveryTime || _bootedFor != tc.GetInstanceID()) { StartBoot(); return; }
        _con.SetChrome(true);
        _con.CrtOn();
        _page = TPage.Home;
        _pageNo = 0;
        Render(true);
        _con.Feedback("> " + L("term_welcome"), TerminalConsole.Dim, 3f);
    }

    void StartBoot()
    {
        _booting = true;
        _bootEndWait = -1f;
        _pending = null;
        _con.ClearScreen();
        _con.SetChrome(false);
        _con.SetSkipZone(true, L("term_boot_skip"));
        _con.CrtOn();
        _boot = new TerminalBoot(_con, BootLines(), BootVars());
    }

    void TickBoot(float dt)
    {
        if (AnyKeyDown()) { EndBoot(); return; }
        if (_con.CrtBusy || _boot == null) return;
        _boot.Tick(dt);
        _con.SetRawLines(_boot.Visible(_con.Capacity));
        if (!_boot.Finished) return;
        if (_bootEndWait < 0f) _bootEndWait = 0.5f;   // ACCESS GRANTED 停一下
        _bootEndWait -= dt;
        if (_bootEndWait <= 0f) EndBoot();
    }

    // 开机结束（播完或跳过）：清屏（亮线闪一下）→ 主菜单。
    void EndBoot()
    {
        if (!_booting) return;
        _booting = false;
        _boot = null;
        TerminalController tc = TerminalController.Instance;
        if (tc != null) _bootedFor = tc.GetInstanceID();
        _con.SetSkipZone(false);
        _con.SetChrome(true);
        _con.CrtOn();
        _page = TPage.Home;
        _pageNo = 0;
        Render(true);
    }

    void ShowOffline()
    {
        _booting = false;
        _boot = null;
        _pending = null;
        _con.SetSkipZone(false);
        _con.SetChrome(true);
        _page = TPage.Offline;
        Render(true);
    }

    // ================= 输入 =================

    void HandleKeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || ChatManager.InputFocused) return;   // 在对话框里打字时不抢键
        for (int d = 0; d <= 9; d++) if (DigitDown(kb, d)) { Press(d); return; }
        if (kb.backspaceKey.wasPressedThisFrame) { BackKey(); return; }
        // Esc：对话窗口开着时先让它关对话
        if (kb.escapeKey.wasPressedThisFrame && !(NpcChatWindow.Instance != null && NpcChatWindow.Instance.IsOpen)) BackKey();
    }

    static bool AnyKeyDown()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && !ChatManager.InputFocused && kb.anyKey.wasPressedThisFrame;
    }

    static bool DigitDown(Keyboard kb, int d)
    {
        switch (d)
        {
            case 0: return kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame;
            case 1: return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
            case 2: return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
            case 3: return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
            case 4: return kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
            case 5: return kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame;
            case 6: return kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame;
            case 7: return kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame;
            case 8: return kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame;
            default: return kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame;
        }
    }

    // 选菜单（数字键 / 点那一行）：数字先出现在提示符后面，过 0.09 秒再执行；不能选的显示原因。
    void Press(int key)
    {
        if (_booting || _opening || _closing || _pending != null) return;
        if (!_acts.TryGetValue(key, out Action act)) return;
        _con.Echo(key.ToString());
        if (_why.TryGetValue(key, out string why))
        {
            _con.Feedback("ERROR: " + why, BadColor, 3.5f);
            _pending = () => { };   // 让输入的数字在提示符上停一下再清掉
            _pendingT = 0.3f;
            return;
        }
        _pending = act;
        _pendingT = 0.09f;
    }

    void BackKey()
    {
        if (_booting || _opening || _closing || _pending != null) return;
        _con.Echo(_page == TPage.Home ? "logout" : "cd ..");
        _pending = Back;
        _pendingT = 0.12f;
    }

    void RunPending()
    {
        Action a = _pending;
        _pending = null;
        _con.Echo("");
        TPage before = _page;
        a?.Invoke();
        if (_page == before && !_closing && IsOpen) Render(false);
    }

    // ================= 页面切换 =================

    void Go(TPage p) { _page = p; Render(true); }
    void Enter(TPage p) { _pageNo = 0; Go(p); }
    void Detail(TPage p, string id) { _listPageNo = _pageNo; _sel = id; Go(p); }
    void DetailDev(PowerNode d) { _listPageNo = _pageNo; _selDev = d; Go(TPage.Device); }

    void Back()
    {
        switch (_page)
        {
            case TPage.Home: Logout(); return;
            case TPage.Offline: Close(); return;
            case TPage.TechDetail: _pageNo = _listPageNo; Go(TPage.TechList); return;
            case TPage.UserDetail: _pageNo = _listPageNo; Go(TPage.Users); return;
            case TPage.CraftDetail: _pageNo = _listPageNo; Go(TPage.CraftList); return;
            case TPage.UpgradeDetail: _pageNo = _listPageNo; Go(TPage.UpgradeList); return;
            case TPage.Device: _pageNo = _listPageNo; Go(TPage.Power); return;
            default: Go(TPage.Home); return;
        }
    }

    void Render(bool animate)
    {
        if (_con == null || _booting) return;
        Begin();
        switch (_page)
        {
            case TPage.Offline: PageOffline(); break;
            case TPage.Home: PageHome(); break;
            case TPage.TechList: PageTechList(); break;
            case TPage.TechDetail: PageTechDetail(); break;
            case TPage.Users: PageUsers(); break;
            case TPage.UserDetail: PageUserDetail(); break;
            case TPage.CraftList: PageCraftList(); break;
            case TPage.CraftDetail: PageCraftDetail(); break;
            case TPage.UpgradeList: PageUpgradeList(); break;
            case TPage.UpgradeDetail: PageUpgradeDetail(); break;
            case TPage.Power: PagePower(); break;
            case TPage.Device: PageDevice(); break;
            case TPage.Jobs: PageJobs(); break;
        }
        _con.SetPage(_specs, animate);
        _con.SetPrompt(PathText());
        _con.SetStatus("ABA-DOS 6.22  //  SURVIVAL SUPPORT AI", StatusRight());
    }

    // ================= 各页 =================

    void PageHome()
    {
        bool jp = LanguageGuard.IsJp;
        TerminalWorkshop ws = TerminalWorkshop.Current;
        PowerGrid.Summary p = PowerGrid.Total();
        Title(L("term_home_title"));
        Txt(Lbl("term_lbl_level") + ProgressionRules.TierLabel(ProgressionRules.Tier) +
            Col(52) + Faint(ws != null ? LF("term_slots", ws.running.Count, ws.Slots, ws.waiting.Count) : "-"));
        if (p.capacity <= 0f && p.produced <= 0f) Txt(Lbl("term_lbl_produce") + Faint(L("term_no_power")));
        else
        {
            Txt(Lbl("term_lbl_produce") + "+" + p.produced.ToString("0.#") + L("term_per_turn"));
            float r = p.capacity > 0f ? p.stored / p.capacity : 0f;
            Txt(Lbl("term_lbl_store") + p.stored.ToString("0.#") + " / " + p.capacity.ToString("0") + Col(52) + Bar(r, 16));
            string use = p.consumed.ToString("0.#") + " / " + p.demand.ToString("0.#") + L("term_per_turn");
            if (p.shed > 0) use += "  " + C(BadHex, LF("term_shed", p.shed));
            Txt(Lbl("term_lbl_use") + use);
        }
        ClimateSystem cs = ClimateSystem.Instance;
        if (cs != null) Txt(Lbl("term_lbl_weather") + cs.HudText(jp));
        Txt(Lbl("term_lbl_water") + LF("term_water_line", WaterWorks.StoredWater, CampAdvisor.DaysPhrase(WaterWorks.DaysLeft, jp)));
        Rule();
        Item(1, Menu("term_menu_tech", "TECH", TechSummary()), () => Enter(TPage.TechList));
        Item(2, Menu("term_menu_users", "USERS", UsersSummary()), () => Enter(TPage.Users));
        Item(3, Menu("term_menu_craft", "CRAFT", CraftSummary()), () => Enter(TPage.CraftList));
        Item(4, Menu("term_menu_upgrade", "UPGRADE", UpgradeSummary()), () => Enter(TPage.UpgradeList));
        Item(5, Menu("term_menu_power", "POWER", LF("term_sum_power", Devices().Count)), () => Enter(TPage.Power));
        Item(6, Menu("term_menu_jobs", "JOBS", ws != null ? LF("term_sum_jobs", ws.running.Count, ws.waiting.Count) : "-"), () => Enter(TPage.Jobs));
        Gap();
        Item(0, Menu("term_menu_logout", "LOGOUT", ""), Logout);
    }

    // —— 科技 ——
    void PageTechList()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        Title(L("term_menu_tech") + Col(62) + Faint(TechSummary()));
        int count = db != null ? db.techs.Count : 0;
        int start = ClampPage(count, PerPage), end = Mathf.Min(count, start + PerPage);
        if (count == 0) Txt("  " + L("term_empty"), TerminalConsole.Dim);
        for (int i = start; i < end; i++)
        {
            TechData t = db.techs[i];
            string id = t.id;
            Item(i - start + 1, (ProgressionRules.HasTech(id) ? "● " : "  ") + db.TechName(id) + Col(46) + TechState(t), () => Detail(TPage.TechDetail, id));
        }
        Pager(count, PerPage);
    }

    void PageTechDetail()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        TechData t = db != null ? db.GetTech(_sel) : null;
        if (t == null) { NotFound(); return; }
        Title(db.TechName(t.id) + Col(62) + TechState(t));
        string desc = db.TechDesc(t.id);
        if (!string.IsNullOrEmpty(desc)) Para("  " + desc, TerminalConsole.Dim);
        Txt(Lbl("term_lbl_cost") + ProgressionRules.DescribeCost(t.cost));
        Txt(Lbl("term_lbl_time") + LF("term_seconds", t.researchTime.ToString("0")));
        Txt(Lbl("term_lbl_require") + ProgressionRules.TierLabel(t.requiredTier) + PrereqText(t.prerequisites));
        TerminalJob j = FindJob(TerminalJobType.Research, t.id, out bool running);
        if (j != null && running) Txt(Lbl("term_lbl_state") + Bar(j.Progress01, 20) + "  " + LF("term_remaining", j.remaining.ToString("0")));
        Rule();
        if (!ProgressionRules.HasTech(t.id))
        {
            bool can = ProgressionRules.CanResearch(t, out string reason);
            if (j != null) { can = false; reason = L("job_already_queued"); }
            string id = t.id;
            Item(1, L("btn_research") + (can ? "" : Col(40) + Faint(reason)), () => DoResearch(id), can ? null : reason);
        }
        Gap();
        Item(0, L("term_back"), Back);
    }

    string TechState(TechData t)
    {
        if (ProgressionRules.HasTech(t.id)) return C(OkHex, L("term_done"));
        TerminalJob j = FindJob(TerminalJobType.Research, t.id, out bool running);
        if (j != null) return running ? C(BrightHex, L("tech_researching")) + " " + Bar(j.Progress01, 10) : Faint(L("term_queued"));
        if (!ProgressionRules.IsTechUnlocked(t, out _)) return Faint("[" + L("lock_short_tech") + "/" + ProgressionRules.TierLabel(t.requiredTier) + "]");
        return L("term_ready");
    }

    // —— 登录成员（NPC）——
    void PageUsers()
    {
        List<NpcData> list = Npcs();
        Title(L("term_menu_users") + Col(62) + Faint(UsersSummary()));
        int count = list.Count;
        if (count == 0) Txt("  " + L("term_user_none"), TerminalConsole.Dim);
        else Txt(Faint("     UID" + Col(17) + L("term_col_name") + Col(38) + L("term_col_role") + Col(60) + L("term_col_state")));
        int start = ClampPage(count, PerPage), end = Mathf.Min(count, start + PerPage);
        for (int i = start; i < end; i++)
        {
            NpcData n = list[i];
            if (n == null) continue;
            string id = n.id;
            Item(i - start + 1, Uid(i) + Col(17) + n.npcName + Col(38) + RoleText(n) + Col(60) + StateText(n, true), () => Detail(TPage.UserDetail, id));
        }
        Pager(count, PerPage);
    }

    void PageUserDetail()
    {
        List<NpcData> list = Npcs();
        NpcData n = FindNpc(_sel);
        if (n == null) { NotFound(); return; }
        bool jp = LanguageGuard.IsJp;
        Title(Uid(list.IndexOf(n)) + "  " + n.npcName + Col(62) + StateText(n, false));
        Txt(Lbl("term_user_job") + (string.IsNullOrEmpty(n.profession) ? "—" : n.profession));
        Txt(Lbl("term_user_role") + RoleText(n));
        string doing;
        if (n.IsDead) doing = C(BadHex, L("term_user_dead"));
        else if (n.isBroken) doing = C(PurpleHex, L("term_user_broken"));
        else doing = string.IsNullOrEmpty(n.currentAction) ? L("term_user_idle") : n.currentAction;
        Txt(Lbl("term_user_doing") + doing);
        Txt(Lbl("term_user_vitals") + LF("term_user_vitals_fmt", R(n.health), R(n.satiety), R(n.water), R(n.energy)));
        bool uneasy = NpcSecurity.Insecure(n);
        Txt(Lbl("term_user_security") + (uneasy ? C(WarnHex, R(n.security) + L("term_user_uneasy")) : R(n.security).ToString()));
        Txt(Lbl("term_user_trust") + R(n.playerTrust) + Col(36) + Bar(n.playerTrust / 100f, 10));
        Txt(Lbl("term_user_state") + HealthText(n, jp));
        if (n.traits != null && n.traits.Count > 0) Txt(Lbl("term_user_traits") + string.Join("・", n.traits));
        Rule();
        string id = n.id;
        bool canTalk = !n.IsDead && NpcChatWindow.Instance != null;
        Item(1, L("term_user_call"), () => CallNpc(id), canTalk ? null : L("term_user_offline"));
        bool canLocate = NpcView.GetMover(id) != null && CameraController.Instance != null;
        Item(2, L("term_user_locate"), () => LocateNpc(id), canLocate ? null : L("term_user_offline"));
        Gap();
        Item(0, L("term_back"), Back);
    }

    // —— 合成 ——
    void PageCraftList()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        Title(L("term_menu_craft") + Col(62) + Faint(CraftSummary()));
        int count = db != null ? db.recipes.Count : 0;
        int start = ClampPage(count, PerPage), end = Mathf.Min(count, start + PerPage);
        if (count == 0) Txt("  " + L("term_empty"), TerminalConsole.Dim);
        for (int i = start; i < end; i++)
        {
            RecipeData r = db.recipes[i];
            string id = r.id;
            Item(i - start + 1, ProgressionRules.ItemName(r.outputItemId) + " ×" + r.outputCount + Col(46) + CraftState(r), () => Detail(TPage.CraftDetail, id));
        }
        Pager(count, PerPage);
    }

    void PageCraftDetail()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        RecipeData r = db != null ? db.GetRecipe(_sel) : null;
        if (r == null) { NotFound(); return; }
        Title(ProgressionRules.ItemName(r.outputItemId) + " ×" + r.outputCount + Col(62) + CraftState(r));
        string desc = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetDesc(r.outputItemId) : "";
        if (!string.IsNullOrEmpty(desc)) Para("  " + desc, TerminalConsole.Dim);
        Txt(Lbl("term_lbl_cost") + ProgressionRules.DescribeCost(r.inputs));
        Txt(Lbl("term_lbl_time") + LF("term_seconds", r.craftTime.ToString("0")));
        Txt(Lbl("term_lbl_require") + ProgressionRules.TierLabel(r.requiredTier) + (string.IsNullOrEmpty(r.requiredTechId) ? "" : "　" + TechCheck(r.requiredTechId)));
        TerminalJob j = FindJob(TerminalJobType.Craft, r.id, out bool running);
        if (j != null && running) Txt(Lbl("term_lbl_state") + Bar(j.Progress01, 20) + "  " + LF("term_remaining", j.remaining.ToString("0")));
        Rule();
        bool can = ProgressionRules.CanCraft(r, out string reason);
        string id = r.id;
        Item(1, L("btn_craft") + (can ? "" : Col(40) + Faint(reason)), () => DoCraft(id), can ? null : reason);
        Gap();
        Item(0, L("term_back"), Back);
    }

    string CraftState(RecipeData r)
    {
        if (!ProgressionRules.IsRecipeUnlocked(r, out _)) return Faint("[" + LockShort(r.requiredTier, r.requiredTechId) + "]");
        int queued = QueuedCount(TerminalJobType.Craft, r.id);
        string q = queued > 0 ? "  " + Faint(L("term_queued") + " ×" + queued) : "";
        return (ProgressionRules.CanCraft(r, out string why) ? L("term_can_craft") : Faint(why)) + q;
    }

    // —— 升级 ——
    void PageUpgradeList()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        Title(L("term_menu_upgrade") + Col(62) + Faint(L("term_current") + " " + ProgressionRules.TierLabel(ProgressionRules.Tier)));
        int count = db != null ? db.upgrades.Count : 0;
        int start = ClampPage(count, PerPage), end = Mathf.Min(count, start + PerPage);
        if (count == 0) Txt("  " + L("term_empty"), TerminalConsole.Dim);
        for (int i = start; i < end; i++)
        {
            TerminalUpgradeStep s = db.upgrades[i];
            string lv = s.toLevel.ToString();
            Item(i - start + 1, LF("upgrade_to", ProgressionRules.TierLabel(s.toLevel)) + Col(46) + UpgradeState(s), () => Detail(TPage.UpgradeDetail, lv));
        }
        Pager(count, PerPage);
    }

    void PageUpgradeDetail()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        int.TryParse(_sel, out int lv);
        TerminalUpgradeStep s = db != null ? db.GetUpgrade(lv) : null;
        if (s == null) { NotFound(); return; }
        TerminalWorkshop ws = TerminalWorkshop.Current;
        Title(LF("upgrade_to", ProgressionRules.TierLabel(s.toLevel)) + Col(62) + UpgradeState(s));
        string note = db.UpgradeNote(s);
        if (!string.IsNullOrEmpty(note)) Para("  " + note, TerminalConsole.Dim);
        Txt(Lbl("term_lbl_slots") + LF("term_slots_info", ws != null ? ws.Slots : 1));
        Txt(Lbl("term_lbl_cost") + ProgressionRules.DescribeCost(s.cost));
        Txt(Lbl("term_lbl_time") + LF("term_seconds", s.upgradeTime.ToString("0")));
        Txt(Lbl("term_lbl_require") + ProgressionRules.TierLabel(s.toLevel - 1) + (string.IsNullOrEmpty(s.requiredTechId) ? "" : "　" + TechCheck(s.requiredTechId)));
        TerminalJob j = FindJob(TerminalJobType.Upgrade, s.toLevel.ToString(), out bool running);
        if (j != null && running) Txt(Lbl("term_lbl_state") + Bar(j.Progress01, 20) + "  " + LF("term_remaining", j.remaining.ToString("0")));
        Rule();
        if (ProgressionRules.Tier < s.toLevel)
        {
            bool can = ProgressionRules.CanUpgrade(s, out string reason);
            if (ws != null && ws.HasJobOfType(TerminalJobType.Upgrade)) { can = false; reason = L("job_already_queued"); }
            Item(1, L("btn_upgrade") + (can ? "" : Col(40) + Faint(reason)), () => DoUpgrade(lv), can ? null : reason);
        }
        else if (ProgressionRules.Tier >= ProgressionRules.MaxTier) Txt("  " + L("term_max_level"), TerminalConsole.Dim);
        Gap();
        Item(0, L("term_back"), Back);
    }

    string UpgradeState(TerminalUpgradeStep s)
    {
        if (ProgressionRules.Tier >= s.toLevel) return C(OkHex, L("upgrade_done"));
        TerminalJob j = FindJob(TerminalJobType.Upgrade, s.toLevel.ToString(), out bool running);
        if (j != null) return running ? Bar(j.Progress01, 10) : Faint(L("term_queued"));
        if (ProgressionRules.Tier < s.toLevel - 1) return Faint("[" + ProgressionRules.TierLabel(s.toLevel - 1) + "]");
        return ProgressionRules.CanUpgrade(s, out string why) ? L("term_can_upgrade") : Faint(why);
    }

    // —— 能源 ——
    void PagePower()
    {
        bool jp = LanguageGuard.IsJp;
        Title(L("term_menu_power"));
        foreach (string line in PowerLines(jp)) Para("  " + line);
        List<PowerNode> devs = Devices();
        if (devs.Count == 0) Para("  " + PowerHint(jp), TerminalConsole.Dim);
        Rule();
        Txt("  " + DevHeader(devs.Count, jp), TerminalConsole.Dim);
        int start = ClampPage(devs.Count, DevPerPage), end = Mathf.Min(devs.Count, start + DevPerPage);
        for (int i = start; i < end; i++)
        {
            PowerNode d = devs[i];
            Item(i - start + 1, d.DisplayName + Col(44) + LF("term_dev_short", d.level) + Col(58) + DevStatus(d, jp), () => DetailDev(d));
        }
        Pager(devs.Count, DevPerPage);
    }

    void PageDevice()
    {
        PowerNode d = _selDev;
        if (d == null) { NotFound(); return; }
        bool jp = LanguageGuard.IsJp;
        Title(d.DisplayName);
        Txt(Lbl("term_lbl_gear") + LF("term_dev_level", d.level, PowerGrid.MaxLevel));
        Txt(Lbl("term_lbl_state") + DevStatus(d, jp));
        Para("  " + PowerHint(jp), TerminalConsole.Dim);
        Rule();
        Item(1, L("term_dev_up"), () => SetDevLevel(d, d.level + 1), d.level >= PowerGrid.MaxLevel ? L("term_dev_max") : null);
        Item(2, L("term_dev_down"), () => SetDevLevel(d, d.level - 1), d.level <= 0 ? L("term_dev_min") : null);
        Item(3, L("term_dev_off"), () => SetDevLevel(d, 0), d.level <= 0 ? L("term_dev_min") : null);
        Gap();
        Item(0, L("term_back"), Back);
    }

    // —— 任务队列 ——
    void PageJobs()
    {
        TerminalWorkshop ws = TerminalWorkshop.Current;
        Title(L("term_menu_jobs") + Col(62) + Faint(ws != null ? LF("term_slots", ws.running.Count, ws.Slots, ws.waiting.Count) : ""));
        if (ws == null) Txt("  TerminalWorkshop ?", BadColor);
        else
        {
            if (ws.running.Count == 0 && ws.waiting.Count == 0) Txt("  " + L("term_idle"), TerminalConsole.Dim);
            foreach (TerminalJob j in ws.running)
                Txt("  " + C(OkHex, "RUN ") + " " + TerminalWorkshop.JobLabel(j) + Faint("  (" + JobKind(j) + ")") +
                    Col(52) + Bar(j.Progress01, 14) + "  " + j.remaining.ToString("0") + "s");
            foreach (TerminalJob j in ws.waiting)
                Txt("  " + Faint("WAIT") + " " + TerminalWorkshop.JobLabel(j) + Faint("  (" + JobKind(j) + ")"));
            if (TerminalController.Instance != null && !TerminalController.Instance.IsOnline()) Txt("  " + C(WarnHex, L("term_jobs_paused")));
        }
        Gap();
        Item(0, L("term_back"), Back);
    }

    void PageOffline()
    {
        Txt("ABA-BIOS Ver 4.03");
        Txt(L("term_power") + " ........ " + C(BadHex, "[OFF]"));
        Gap();
        Para("  " + L("term_offline_msg"), TerminalConsole.Dim);
        Gap();
        Item(0, L("btn_close"), Close);
    }

    void NotFound()
    {
        Txt("  " + L("term_not_found"), BadColor);
        Gap();
        Item(0, L("term_back"), Back);
    }

    // ================= 操作 =================

    void DoResearch(string id)
    {
        TerminalWorkshop ws = TerminalWorkshop.Current;
        TerminalDatabase db = TerminalDatabase.Instance;
        if (ws == null || db == null) return;
        bool ok = ws.TryEnqueueResearch(db.GetTech(id), out string msg);
        Result(ok, msg);
    }

    void DoCraft(string id)
    {
        TerminalWorkshop ws = TerminalWorkshop.Current;
        TerminalDatabase db = TerminalDatabase.Instance;
        if (ws == null || db == null) return;
        bool ok = ws.TryEnqueueCraft(db.GetRecipe(id), out string msg);
        Result(ok, msg);
    }

    void DoUpgrade(int lv)
    {
        TerminalWorkshop ws = TerminalWorkshop.Current;
        TerminalDatabase db = TerminalDatabase.Instance;
        if (ws == null || db == null) return;
        bool ok = ws.TryEnqueueUpgrade(db.GetUpgrade(lv), out string msg);
        Result(ok, msg);
    }

    void SetDevLevel(PowerNode d, int lv)
    {
        if (d == null) return;
        PowerGrid.SetLevel(d, lv);
        Result(true, LF("term_dev_set", d.DisplayName, d.level));
    }

    // 建立通讯：关掉终端机，打开和他的对话窗口。
    void CallNpc(string id)
    {
        NpcChatWindow w = NpcChatWindow.Instance;
        if (w == null) return;
        Close();
        w.Open(id);
    }

    // 定位：关掉终端机（不然挡在画面中间），镜头移到他那里。
    void LocateNpc(string id)
    {
        NpcMover m = NpcView.GetMover(id);
        if (m == null || CameraController.Instance == null) return;
        Close();
        CameraController.Instance.LookAt(m.transform.position);
    }

    void Result(bool ok, string msg)
    {
        _con.Feedback((ok ? "> " : "ERROR: ") + msg, ok ? OkColor : BadColor, 4f);
        Render(false);
    }

    // ================= 写一页的小工具 =================

    void Begin()
    {
        _specs.Clear();
        _specN = 0;
        _acts.Clear();
        _why.Clear();
    }

    TerminalConsole.Spec NewSpec()
    {
        if (_specN >= _specPool.Count) _specPool.Add(new TerminalConsole.Spec());
        TerminalConsole.Spec s = _specPool[_specN++];
        s.text = ""; s.key = -1; s.enabled = true; s.wrap = false; s.rule = false; s.color = default(Color);
        _specs.Add(s);
        return s;
    }

    void Txt(string t, Color c = default(Color)) { TerminalConsole.Spec s = NewSpec(); s.text = t; s.color = c; }
    void Para(string t, Color c = default(Color)) { TerminalConsole.Spec s = NewSpec(); s.text = t; s.color = c; s.wrap = true; }
    void Rule() { NewSpec().rule = true; }
    void Gap() { NewSpec(); }
    void Title(string t) { Txt("<b>" + t + "</b>", TerminalConsole.Bright); Rule(); }

    // 菜单行：「 [1] 科技 ……」；why != null = 不能选（变暗，选了显示原因）。
    void Item(int key, string label, Action act, string why = null)
    {
        TerminalConsole.Spec s = NewSpec();
        s.key = key;
        s.text = " [" + key + "] " + label;
        s.enabled = why == null;
        _acts[key] = act;
        if (why != null) _why[key] = why;
    }

    int ClampPage(int count, int per)
    {
        int pages = Mathf.Max(1, (count + per - 1) / per);
        _pageNo = Mathf.Clamp(_pageNo, 0, pages - 1);
        return _pageNo * per;
    }

    // 列表最后：[8] 上一页 / [9] 下一页（需要时）+ [0] 返回。
    void Pager(int count, int per)
    {
        int pages = Mathf.Max(1, (count + per - 1) / per);
        Gap();
        if (pages > 1)
        {
            if (_pageNo > 0) Item(8, L("term_prev"), () => { _pageNo--; Render(true); });
            if (_pageNo < pages - 1) Item(9, L("term_next"), () => { _pageNo++; Render(true); });
            Txt("      " + Faint(LF("term_page", _pageNo + 1, pages)));
        }
        Item(0, L("term_back"), Back);
    }

    static string Col(float pct) => "<pos=" + pct.ToString("0") + "%>";
    static string Faint(string s) => "<alpha=#80>" + s + "<alpha=#FF>";
    static string C(string hex, string s) => "<color=" + hex + ">" + s + "</color>";
    static string Lbl(string key) => "  " + Faint(L(key)) + Col(20);
    static string Menu(string key, string en, string sum) => L(key) + Col(24) + Faint(en) + Col(40) + Faint(sum);
    static int R(float v) => Mathf.RoundToInt(Mathf.Max(0f, v));

    // 文字进度条 [####......] 45%
    static string Bar(float r, int n)
    {
        r = Mathf.Clamp01(r);
        int k = Mathf.RoundToInt(r * n);
        return "[" + C(BrightHex, new string('#', k)) + Faint(new string('.', n - k)) + "] " + Mathf.RoundToInt(r * 100f) + "%";
    }

    // ================= 数据 =================

    static List<NpcData> Npcs()
    {
        WorldManager wm = WorldManager.Instance;
        return wm != null && wm.world != null && wm.world.npcs != null ? wm.world.npcs : new List<NpcData>();
    }

    static NpcData FindNpc(string id)
    {
        foreach (NpcData n in Npcs()) if (n != null && n.id == id) return n;
        return null;
    }

    static string Uid(int i) => "U-" + (Mathf.Max(0, i) + 1).ToString("000");
    static int Day() => WorldManager.Instance != null && WorldManager.Instance.world != null ? WorldManager.Instance.world.day : 1;

    static string RoleText(NpcData n)
    {
        string s = NpcSociety.IsLeader(n) ? NpcSociety.RoleName("leader") : "";
        if (NpcSociety.HasRole(n)) s += (s.Length > 0 ? "·" : "") + NpcSociety.RoleName(n.role);
        return s.Length > 0 ? s : Faint(L("term_user_idle"));
    }

    // ONLINE（活着）/ OFFLINE（死亡）/ CORRUPTED（人格崩解）；brief = 列表里顺便写生命和第一个状态词条。
    static string StateText(NpcData n, bool brief)
    {
        if (n.IsDead) return C(BadHex, "OFFLINE");
        if (n.isBroken) return C(PurpleHex, "CORRUPTED");
        string s = C(OkHex, "ONLINE") + "  HP " + R(n.health);
        if (brief)
        {
            List<HealthTag> tags = NpcHealth.Tags(n);
            if (tags.Count > 0) s += "  " + C(WarnHex, NpcHealth.TagName(n, tags[0], LanguageGuard.IsJp));
        }
        return s;
    }

    static string HealthText(NpcData n, bool jp)
    {
        if (n.IsDead) return C(BadHex, L("term_user_dead"));
        List<HealthTag> tags = NpcHealth.Tags(n);
        if (tags.Count == 0) return C(OkHex, L("term_user_healthy"));
        List<string> names = new List<string>();
        foreach (HealthTag t in tags)
            names.Add("<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(NpcHealth.TagColor(t), Color.white, 0.35f)) + ">" + NpcHealth.TagName(n, t, jp) + "</color>");
        return string.Join("・", names);
    }

    static TerminalJob FindJob(TerminalJobType type, string id, out bool running)
    {
        running = false;
        TerminalWorkshop ws = TerminalWorkshop.Current;
        if (ws == null) return null;
        foreach (TerminalJob j in ws.running) if (j.type == type && j.targetId == id) { running = true; return j; }
        foreach (TerminalJob j in ws.waiting) if (j.type == type && j.targetId == id) return j;
        return null;
    }

    static int QueuedCount(TerminalJobType type, string id)
    {
        TerminalWorkshop ws = TerminalWorkshop.Current;
        if (ws == null) return 0;
        int c = 0;
        foreach (TerminalJob j in ws.running) if (j.type == type && j.targetId == id) c++;
        foreach (TerminalJob j in ws.waiting) if (j.type == type && j.targetId == id) c++;
        return c;
    }

    static string JobKind(TerminalJob j) =>
        L(j.type == TerminalJobType.Craft ? "term_tab_craft" : j.type == TerminalJobType.Research ? "term_tab_tech" : "term_tab_upgrade");

    static string TechSummary()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        if (db == null) return "-";
        int done = 0;
        foreach (TechData t in db.techs) if (ProgressionRules.HasTech(t.id)) done++;
        return LF("term_sum_tech", done, db.techs.Count);
    }

    static string UsersSummary()
    {
        int alive = 0, dead = 0;
        foreach (NpcData n in Npcs()) { if (n == null) continue; if (n.IsDead) dead++; else alive++; }
        return LF("term_sum_users", alive, dead);
    }

    static string CraftSummary()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        if (db == null) return "-";
        int can = 0;
        foreach (RecipeData r in db.recipes) if (ProgressionRules.CanCraft(r, out _)) can++;
        return LF("term_sum_craft", can, db.recipes.Count);
    }

    static string UpgradeSummary()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        int next = ProgressionRules.Tier + 1;
        if (db == null || next > ProgressionRules.MaxTier || db.GetUpgrade(next) == null) return L("term_max_level");
        return LF("term_sum_next", ProgressionRules.TierLabel(next));
    }

    // 用电设备（加温器 / 降温器 / 水源净化器），按种类、位置排好。
    static List<PowerNode> Devices()
    {
        List<PowerNode> devs = new List<PowerNode>();
        foreach (PowerNode p in PowerNode.All) if (p != null && p.IsDevice) devs.Add(p);
        devs.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : a.Cell.x != b.Cell.x ? a.Cell.x.CompareTo(b.Cell.x) : a.Cell.y.CompareTo(b.Cell.y));
        return devs;
    }

    static string DevHeader(int count, bool jp)
    {
        if (count == 0)
            return jp ? "電気を使う設備はまだない（ヒーター／クーラーは「生活」・端末 Lv1、浄水器は「生産」から）"
                      : "还没有用电设备（加温器 / 降温器在「生活」里建，需要终端机 Lv1；水源净化器在「生产」里）";
        return jp ? "設備（段階 0＝オフ、最大 " + PowerGrid.MaxLevel + "）" : "设备（档位 0 = 关，最高 " + PowerGrid.MaxLevel + "）";
    }

    static string DevStatus(PowerNode d, bool jp)
    {
        if (!d.IsBuilt) return C("#9DB3A4", jp ? "建設中" : "施工中");
        if (d.level == 0) return C("#9DB3A4", jp ? "オフ" : "关闭");
        if (d.kind == PowerNodeKind.Purifier && d.powered)
            return C(OkHex, (jp ? "浄化中 " : "净化中 ") + d.workAmount + (jp ? "杯" : "份") + " -" + PowerGrid.PurifierPower(d.workAmount).ToString("0.#") + (jp ? "電" : "电"));
        if (d.kind == PowerNodeKind.Purifier && WaterWorks.RawTotal <= 0) return C("#9DB3A4", jp ? "待機（雨水なし）" : "待机（没有雨水）");
        if (d.powered)
            return C(OkHex, (d.kind == PowerNodeKind.Heater ? "+" : "-") + (d.level * PowerGrid.DegreesPerLevel) + "℃ -" + PowerGrid.DemandOf(d).ToString("0.#") + (jp ? "電" : "电"));
        if (d.network == null || (d.network.Generators == 0 && d.network.Batteries == 0)) return C(BadHex, jp ? "未接続" : "没接电");
        return C(BadHex, jp ? "電力不足" : "电力不足");
    }

    // 能源页的概况：天气 / 风力、水源、每个电网、没接上的设备。
    static List<string> PowerLines(bool jp)
    {
        List<string> lines = new List<string>();
        ClimateSystem cs = ClimateSystem.Instance;
        if (cs != null)
            lines.Add((jp ? "天気：" : "天气：") + cs.HudText(jp) +
                      (jp ? "　風力発電：1台 " : "　风力发电：每台 ") + cs.WindPowerPerTurn.ToString("0.#") + (jp ? " /ターン（AI端末にも内蔵）" : " /回合（终端机也自带一台）"));
        lines.Add(jp
            ? "水：浄化水 " + WaterWorks.StoredWater + "（1日 " + WaterWorks.DailyDemand.ToString("0.#") + " 消費）　雨水タンク " + WaterWorks.CollectorCount + " 基（雨水 " + WaterWorks.RawTotal + "/" + WaterWorks.RawCapacity + "）　浄水器 " + WaterWorks.PurifierCount + " 台（前ターン +" + WaterWorks.PurifiedLastTurn + "）"
            : "水：净化水 " + WaterWorks.StoredWater + "（每天喝 " + WaterWorks.DailyDemand.ToString("0.#") + "）　雨水收集器 " + WaterWorks.CollectorCount + " 台（存雨水 " + WaterWorks.RawTotal + "/" + WaterWorks.RawCapacity + "）　净化器 " + WaterWorks.PurifierCount + " 台（上回合 +" + WaterWorks.PurifiedLastTurn + "）");

        List<string> unlinked = new List<string>();
        foreach (PowerGrid.Network n in PowerGrid.Networks)
        {
            int devices = 0;
            foreach (PowerNode p in n.nodes) if (p.IsDevice) devices++;
            if (n.Generators == 0 && n.Batteries == 0)
            {
                foreach (PowerNode p in n.nodes) if (p.IsDevice) unlinked.Add(p.DisplayName);
                continue;
            }
            if (n.nodes.Count == 1 && devices == 0 && n.nodes[0].kind == PowerNodeKind.Turbine)
            {
                unlinked.Add(n.nodes[0].DisplayName);
                continue;
            }
            string shed = n.Shed > 0 ? C(BadHex, jp ? "　停止 " + n.Shed + " 台" : "　断电 " + n.Shed + " 台") : "";
            lines.Add((jp ? "電力網" : "电网") + n.id + "：" + (jp ? "発電 " : "发电 ") + n.Produced.ToString("0.#") +
                      (jp ? "　消費 " : "　用电 ") + n.Consumed.ToString("0.#") + "/" + n.Demand.ToString("0.#") +
                      (jp ? "　蓄電 " : "　储电 ") + n.Stored.ToString("0.#") + "/" + n.Capacity.ToString("0") +
                      (jp ? "（発電機 " : "（发电机 ") + n.Generators + (jp ? "・電池 " : "、电池 ") + n.Batteries + (jp ? "・設備 " : "、设备 ") + devices + "）" + shed);
        }
        if (unlinked.Count > 0) lines.Add(C("#FFB060", (jp ? "未接続：" : "没接电线：") + string.Join("、", unlinked)));
        return lines;
    }

    static string PowerHint(bool jp)
    {
        return jp
            ? "「電線」で発電機・蓄電池・設備をつなぐ。余った電気は蓄電池へ（効率 " + (PowerGrid.ChargeEfficiency * 100f).ToString("0") + "%）。足りない時は浄水器から先に止まる。ヒーター／クーラー 1/2/3段階：消費 " + PowerGrid.ClimateLevelPower[1] + "/" + PowerGrid.ClimateLevelPower[2] + "/" + PowerGrid.ClimateLevelPower[3] + "、±" + PowerGrid.DegreesPerLevel + "℃ずつ（半径" + PowerGrid.RadiusCells + "マス）。浄水器：1段階で最大 " + WaterWorks.PurifyPerLevel + " 杯、浄化した分だけ消費。"
            : "用「电线」把发电机、蓄电池和设备连起来。多余的电充进电池（效率 " + (PowerGrid.ChargeEfficiency * 100f).ToString("0") + "%），电不够时先停净化器。加温器/降温器 1/2/3 档耗电 " + PowerGrid.ClimateLevelPower[1] + "/" + PowerGrid.ClimateLevelPower[2] + "/" + PowerGrid.ClimateLevelPower[3] + "，每档 ±" + PowerGrid.DegreesPerLevel + "℃（半径 " + PowerGrid.RadiusCells + " 格）；净化器每档最多净化 " + WaterWorks.PurifyPerLevel + " 份，按净化量耗电。";
    }

    string LockShort(int tier, string techId)
    {
        if (ProgressionRules.Tier < tier) return ProgressionRules.TierLabel(tier);
        if (!ProgressionRules.HasTech(techId)) return L("lock_short_tech");
        return "";
    }

    string PrereqText(string[] pres)
    {
        if (pres == null || pres.Length == 0) return "";
        string s = "";
        foreach (string p in pres) s += "　" + TechCheck(p);
        return s;
    }

    // 科技名 + 是否已满足（○ 绿 / × 红）
    string TechCheck(string techId)
    {
        bool ok = ProgressionRules.HasTech(techId);
        return (ok ? "<color=" + OkHex + ">○" : "<color=" + BadHex + ">×") + ProgressionRules.TechName(techId) + "</color>";
    }

    // 提示符里的路径：~ / ~/tech / ~/tech/雨水净化 ……
    string PathText()
    {
        TerminalDatabase db = TerminalDatabase.Instance;
        switch (_page)
        {
            case TPage.TechList: return "~/tech";
            case TPage.TechDetail: return "~/tech/" + (db != null ? db.TechName(_sel) : _sel);
            case TPage.Users: return "~/users";
            case TPage.UserDetail: { NpcData n = FindNpc(_sel); return "~/users/" + (n != null ? Uid(Npcs().IndexOf(n)) : "?"); }
            case TPage.CraftList: return "~/craft";
            case TPage.CraftDetail: { RecipeData r = db != null ? db.GetRecipe(_sel) : null; return "~/craft/" + (r != null ? ProgressionRules.ItemName(r.outputItemId) : "?"); }
            case TPage.UpgradeList: return "~/upgrade";
            case TPage.UpgradeDetail: return "~/upgrade/lv" + _sel;
            case TPage.Power: return "~/power";
            case TPage.Device: return "~/power/" + (_selDev != null ? _selDev.DisplayName : "?");
            case TPage.Jobs: return "~/jobs";
            default: return "~";
        }
    }

    string StatusRight()
    {
        TerminalController tc = TerminalController.Instance;
        bool online = tc != null && tc.IsOnline();
        return "DAY " + Day() + "  |  " + ProgressionRules.TierLabel(ProgressionRules.Tier) + "  |  " + (online ? "ONLINE" : "OFFLINE");
    }

    void RefreshTag(TerminalController tc)
    {
        string tag = !tc.isBuilt ? "terminal : building" : (tc.IsOnline() ? "terminal : online" : "terminal : offline");
        if (tag != _tagText) { _tagText = tag; _popup.SetTag(tag); }
    }

    // 开机脚本里 {users} 之类要换成的数字。
    Dictionary<string, string> BootVars()
    {
        int generators = 0;
        foreach (PowerNode n in PowerNode.All) if (n != null && n.IsBuilt && n.IsGenerator) generators++;
        int alive = 0;
        List<NpcData> npcs = Npcs();
        foreach (NpcData n in npcs) if (n != null && !n.IsDead) alive++;
        TerminalWorkshop ws = TerminalWorkshop.Current;
        return new Dictionary<string, string>
        {
            { "users", npcs.Count.ToString() },
            { "alive", alive.ToString() },
            { "turbines", generators.ToString() },
            { "slots", (ws != null ? ws.Slots : 1).ToString() },
            { "tier", ProgressionRules.TierLabel(ProgressionRules.Tier) },
            { "day", Day().ToString() },
        };
    }

    // 开机脚本：本地化表里的 term_boot_01、02……（读到没有的编号为止）。
    static List<string> BootLines()
    {
        List<string> list = new List<string>();
        for (int i = 1; i <= 99; i++)
        {
            string key = "term_boot_" + i.ToString("00");
            string s = L(key);
            if (s == key) break;
            list.Add(s);
        }
        return list;
    }

    // ================= 搭 UI =================

    void BuildUI()
    {
        // 浮窗（和资源详细、任务栏浮窗同一个样式），自己一个画布
        _popup = UiPopup.Create("TerminalPopup", 410);   // 比仓库面板高一点
        _popup.transform.SetParent(transform, false);
        _popup.Interactable = true;    // 挡住点击，不穿透到地图
        _popup.KeepTether = false;     // 镜头会动：打开完就把线收掉
        _tagText = "terminal : online";
        _popup.SetTag(_tagText);
        _popup.Body.sizeDelta = new Vector2(W, H);

        // 右上角关闭：和底部任务栏按钮一样的淡绿标签
        Button close = NewTagButton(_popup.Body, "Close", "[x]");
        Place((RectTransform)close.transform, W - 58f, 5f, 44f, UiStyle.TagH);
        close.onClick.AddListener(Close);
    }

    // 命令台画面（标签下面）：第一次打开时才建（这时字体肯定都找得到了）。
    void EnsureConsole()
    {
        if (_con != null) return;
        if (font == null) font = GameFonts.Find();
        _con = new TerminalConsole(_popup.Body, 14f, 30f, W - 28f, H - 44f);
        _con.OnPick += Press;
        _con.OnSkip += EndBoot;
    }

    Button NewTagButton(Transform parent, string name, string text)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = UiStyle.Green;
        Button b = go.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        GameObject tgo = new GameObject("Label", typeof(RectTransform));
        tgo.transform.SetParent(go.transform, false);
        TextMeshProUGUI label = tgo.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset mono = UiStyle.Mono;
        if (mono != null) label.font = mono;
        label.text = text;
        label.fontSize = UiStyle.TagFont + 1f;
        label.color = UiStyle.Ink;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;
        return b;
    }

    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static string L(string key) => ProgressionRules.L(key);
    static string LF(string key, params object[] a) => ProgressionRules.LF(key, a);
}

```

---

## TerminalConsole.cs
路径：`Assets/Scripts/TerminalConsole.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// ============================================================================
// AI 终端机的"命令台"画面（TerminalPanelUI 用）：
//   · 一行一行的等宽绿字（淡绿微光）+ 很淡的扫描线 + 偶尔一下的屏幕闪烁，像老电脑的显示器。
//   · 菜单行（[1] 科技 ……）：鼠标移上去反色（淡绿底 + 深色字），点一下 = 按对应的数字键。
//   · 顶部状态栏（反色的一条）、底部提示符「AI@ABA:~/tech$ 」+ 闪烁的光标块、提示符上面一行反馈文字。
//   · 换页时文字像打字一样很快地刷出来；开机 / 注销时有显像管开机 / 关机的动画（一条亮线展开 / 收拢）。
// 每一行用 Spec 描述（文字、是不是菜单行、能不能选、要不要自动换行……），整页一起交给 SetPage。
// 字体用 UiStyle.Mono（等宽的 Courier Prime，中日文自动回退到游戏字体）；列对齐用 TMP 的 <pos=xx%>。
// ============================================================================
public class TerminalConsole
{
    public const float LineH = 22f;
    public const float FontSize = 17f;
    public const float StatusCol = 58f;   // 开机滚动里 [OK] 那一栏的位置（行宽的百分比）

    public static readonly Color Green = UiStyle.Green;
    public static readonly Color Bright = new Color(0.9f, 1f, 0.92f, 1f);
    public static readonly Color Dim = new Color(0.72f, 1f, 0.78f, 0.55f);
    public const string OkHex = "#74DB8C", WarnHex = "#FFE36A", BadHex = "#FF6B6B", PurpleHex = "#C77DFF", BrightHex = "#E6FFEC";

    // 一行的内容
    public class Spec
    {
        public string text = "";
        public int key = -1;          // 菜单行：数字键 0~9；-1 = 普通行
        public bool enabled = true;   // 菜单行能不能选（不能选的变暗）
        public bool wrap;             // 自动换行（长说明）
        public bool rule;             // 分隔线（自动铺满一行的 -）
        public Color color;           // alpha = 0：默认淡绿
    }

    class Line
    {
        public GameObject go;
        public RectTransform rt;
        public TextMeshProUGUI text;
        public Image hl;
        public string shown;
        public int len;   // 去掉标签后的字数（打字效果用）
    }

    public event Action<int> OnPick;   // 点了某个菜单行（参数 = 它的数字键）
    public event Action OnSkip;        // 开机时点了屏幕（跳过）

    readonly TMP_FontAsset _font;
    readonly Material _glow;
    readonly RectTransform _screen, _content, _lines, _statusBar, _cursor, _crt, _feedbackRt, _promptRt, _skip;
    readonly TextMeshProUGUI _statusL, _statusR, _prompt, _feedback, _measure, _hint;
    readonly CanvasGroup _group;
    readonly Image _crtImg;
    readonly RawImage _scan;
    float _w, _h;
    float _linesW, _linesH;
    readonly List<Line> _pool = new List<Line>();
    readonly List<Spec> _specs = new List<Spec>();
    readonly List<Spec> _rawPool = new List<Spec>();
    int _hover = -1, _revealTotal;
    float _reveal = -1f, _revealSpeed = 1400f;          // _reveal < 0 = 全部显示
    float _blink, _flickT = 3f, _flickLeft, _flickA = 1f, _fbLeft;
    string _path, _echo = "";
    bool _chrome = true;
    int _crtMode;                                        // 0 无，1 开机（亮线展开），2 关机（亮线收拢）
    float _crtT, _crtDur;
    Action _crtDone;
    string _ruleText;
    float _ruleW = -1f;
    bool _rendering;

    public bool CrtBusy => _crtMode != 0;
    public int Capacity => Mathf.Max(1, Mathf.FloorToInt(_linesH / LineH));   // 这一屏能放几行
    public float LinesWidth => _linesW - 8f;                                  // 一行字的可用宽度

    // parent：浮窗的 Body（左上角为原点）；x, y, w, h：屏幕区域（界面单位）
    public TerminalConsole(RectTransform parent, float x, float y, float w, float h)
    {
        _w = w; _h = h;
        _font = UiStyle.Mono;   // 等宽（Courier Prime），中日文回退到游戏字体
        if (_font != null && _font.material != null)
        {
            // 所有行共用一个带微光的材质（TMP Underlay：同色柔光，不偏移）
            _glow = new Material(_font.material);
            _glow.EnableKeyword("UNDERLAY_ON");
            _glow.SetColor("_UnderlayColor", new Color(0.45f, 1f, 0.6f, 0.3f));
            _glow.SetFloat("_UnderlayOffsetX", 0f);
            _glow.SetFloat("_UnderlayOffsetY", 0f);
            _glow.SetFloat("_UnderlayDilate", 0f);
            _glow.SetFloat("_UnderlaySoftness", 0.45f);
        }

        _screen = NewRect("Screen", parent);
        Place(_screen, x, y, w, h);
        Image bg = _screen.gameObject.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.06f, 0.04f, 0.6f);   // 显示器的底色（微微发绿）
        bg.raycastTarget = false;

        _content = NewRect("Content", _screen);
        Stretch(_content, 0f, 0f);
        _group = _content.gameObject.AddComponent<CanvasGroup>();

        // 顶部状态栏（反色的一条）
        _statusBar = NewRect("StatusBar", _content);
        Place(_statusBar, 0f, 0f, w, 22f);
        Image sbi = _statusBar.gameObject.AddComponent<Image>();
        sbi.color = new Color(Green.r, Green.g, Green.b, 0.85f);
        sbi.raycastTarget = false;
        _statusL = NewText(_statusBar, 14f, UiStyle.Ink, TextAlignmentOptions.Left, false);
        Stretch(_statusL.rectTransform, 8f, 8f);
        _statusR = NewText(_statusBar, 14f, UiStyle.Ink, TextAlignmentOptions.Right, false);
        Stretch(_statusR.rectTransform, 8f, 8f);

        // 行区（超出的部分裁掉）
        _lines = NewRect("Lines", _content);
        _lines.gameObject.AddComponent<RectMask2D>();

        // 提示符上面一行：操作结果 / 错误
        _feedbackRt = NewRect("Feedback", _content);
        Place(_feedbackRt, 10f, h - 52f, w - 20f, LineH);
        _feedback = NewText(_feedbackRt, FontSize - 1f, Green, TextAlignmentOptions.Left, true);
        Stretch(_feedback.rectTransform, 4f, 4f);

        // 提示符 + 光标块
        _promptRt = NewRect("Prompt", _content);
        Place(_promptRt, 10f, h - 28f, w - 20f, LineH);
        _prompt = NewText(_promptRt, FontSize, Green, TextAlignmentOptions.Left, true);
        Stretch(_prompt.rectTransform, 4f, 4f);
        _cursor = NewRect("Cursor", _promptRt);
        _cursor.anchorMin = _cursor.anchorMax = new Vector2(0f, 0.5f);
        _cursor.pivot = new Vector2(0f, 0.5f);
        _cursor.sizeDelta = new Vector2(9f, 16f);
        Image ci = _cursor.gameObject.AddComponent<Image>();
        ci.color = Green;
        ci.raycastTarget = false;

        // 开机时右下角的「按任意键跳过」
        _hint = NewText(_content, 13f, Dim, TextAlignmentOptions.Right, false);
        Place(_hint.rectTransform, 10f, h - 24f, w - 20f, 20f);
        _hint.gameObject.SetActive(false);

        // 量字宽用（看不见）
        _measure = NewText(_content, FontSize, new Color(0f, 0f, 0f, 0f), TextAlignmentOptions.Left, false);
        Place(_measure.rectTransform, 0f, 0f, 10f, 10f);

        // 跳过区：开机时点屏幕任意处
        _skip = NewRect("SkipZone", _screen);
        Stretch(_skip, 0f, 0f);
        Image sk = _skip.gameObject.AddComponent<Image>();
        sk.color = new Color(0f, 0f, 0f, 0f);
        Button skb = _skip.gameObject.AddComponent<Button>();
        skb.transition = Selectable.Transition.None;
        skb.targetGraphic = sk;
        skb.onClick.AddListener(() => OnSkip?.Invoke());
        _skip.gameObject.SetActive(false);

        // 扫描线（盖在字上面，很淡）
        RectTransform scan = NewRect("Scanlines", _screen);
        Stretch(scan, 0f, 0f);
        RawImage si = scan.gameObject.AddComponent<RawImage>();
        si.texture = ScanTexture();
        si.uvRect = new Rect(0f, 0f, 1f, h / 3f);
        si.color = new Color(0f, 0f, 0f, 0.28f);
        si.raycastTarget = false;
        _scan = si;

        // 显像管开机 / 关机的亮线
        _crt = NewRect("CrtLine", _screen);
        _crt.anchorMin = _crt.anchorMax = _crt.pivot = new Vector2(0.5f, 0.5f);
        _crtImg = _crt.gameObject.AddComponent<Image>();
        _crtImg.raycastTarget = false;
        _crt.gameObject.SetActive(false);

        SetChrome(true);
    }

    // ============ 外部调用 ============

    // 状态栏 + 提示符 + 反馈行（开机滚动时关掉，整屏都给开机文字）。
    public void SetChrome(bool on)
    {
        _chrome = on;
        _statusBar.gameObject.SetActive(on);
        _promptRt.gameObject.SetActive(on);
        _feedbackRt.gameObject.SetActive(on);
        _hint.gameObject.SetActive(!on && _skip.gameObject.activeSelf);
        float top = on ? 30f : 8f, bottom = on ? 58f : 30f;
        _linesW = _w - 20f;
        _linesH = _h - top - bottom;
        Place(_lines, 10f, top, _linesW, _linesH);
        _ruleW = -1f;
    }

    // 改屏幕的位置和大小（蓝图规划的命令行要列 NPC 名单时往上长高）。x, y：左上角（相对 parent）。
    public void SetRect(float x, float y, float w, float h)
    {
        _w = w; _h = h;
        Place(_screen, x, y, w, h);
        _statusBar.sizeDelta = new Vector2(w, 22f);
        Place(_feedbackRt, 10f, h - 52f, w - 20f, LineH);
        Place(_promptRt, 10f, h - 28f, w - 20f, LineH);
        Place(_hint.rectTransform, 10f, h - 24f, w - 20f, 20f);
        if (_scan != null) _scan.uvRect = new Rect(0f, 0f, 1f, h / 3f);
        SetChrome(_chrome);
        Render();
    }

    // 换一页，但前面 keepLines 行直接显示、只有后面新加的行像打字一样打出来（命令行一行行往下写用）。
    public void SetPageFrom(List<Spec> specs, int keepLines, float charsPerSecond = 900f)
    {
        _specs.Clear();
        _specs.AddRange(specs);
        if (_hover >= _specs.Count) _hover = -1;
        _reveal = -1f;
        Render();
        if (keepLines >= _specs.Count) return;
        int acc = 0;
        for (int i = 0; i < keepLines && i < _pool.Count; i++) acc += _pool[i].len + 3;
        _reveal = acc;
        _revealSpeed = Mathf.Max(60f, charsPerSecond);
        ApplyReveal();
    }

    public bool Revealing => _reveal >= 0f;
    public float Height => _h;

    // 开机时：点屏幕跳过 + 右下角提示。
    public void SetSkipZone(bool on, string hint = null)
    {
        _skip.gameObject.SetActive(on);
        if (hint != null) _hint.text = hint;
        _hint.gameObject.SetActive(on && !_chrome);
    }

    // 换一整页（animate = 新的一页：像打字一样刷出来；false = 只是数据刷新，不重放）。
    public void SetPage(List<Spec> specs, bool animate)
    {
        _specs.Clear();
        _specs.AddRange(specs);
        if (animate) { _hover = -1; _reveal = 0f; }
        Render();
        if (animate) _revealSpeed = Mathf.Max(1400f, _revealTotal / 0.3f);   // 一页最多 0.3 秒刷完
    }

    // 开机滚动：直接给一串文字（每帧都可能变）。
    public void SetRawLines(List<string> lines)
    {
        while (_rawPool.Count < lines.Count) _rawPool.Add(new Spec());
        _specs.Clear();
        for (int i = 0; i < lines.Count; i++)
        {
            Spec s = _rawPool[i];
            s.text = lines[i]; s.key = -1; s.enabled = true; s.wrap = false; s.rule = false; s.color = default(Color);
            _specs.Add(s);
        }
        _hover = -1;
        _reveal = -1f;
        Render();
    }

    public void ClearScreen()
    {
        _specs.Clear();
        _hover = -1;
        _reveal = -1f;
        Render();
        _feedback.text = "";
        _fbLeft = 0f;
    }

    public void SetStatus(string left, string right)
    {
        if (_statusL.text != left) _statusL.text = left;
        if (_statusR.text != right) _statusR.text = right;
    }

    // 提示符「AI@ABA:<path>$ 」（换了路径就清掉刚输入的字）。
    public void SetPrompt(string path)
    {
        if (path == _path) return;
        _path = path;
        _echo = "";
        UpdatePrompt();
    }

    // 提示符后面"输入"的字（按数字键时先显示出来，再执行）。
    public void Echo(string typed)
    {
        _echo = typed ?? "";
        UpdatePrompt();
    }

    public void Feedback(string text, Color color, float seconds)
    {
        _feedback.text = text;
        _feedback.color = color;
        _feedback.alpha = 1f;
        _fbLeft = seconds;
    }

    // 显像管开机：中间一条亮线横向拉开，再上下展开成整屏，字跟着亮起来。
    public void CrtOn()
    {
        _crtMode = 1; _crtT = 0f; _crtDur = 0.34f; _crtDone = null;
        _crt.gameObject.SetActive(true);
        _crt.sizeDelta = new Vector2(4f, 2f);
    }

    // 显像管关机：整屏压成一条亮线，再缩成一个点；播完调 done。
    public void CrtOff(Action done)
    {
        _crtMode = 2; _crtT = 0f; _crtDur = 0.3f; _crtDone = done;
        _crt.gameObject.SetActive(true);
    }

    // 取消显像管动画（面板被直接关掉时：别让关机动画的回调留到下次打开再执行）。
    public void CancelCrt()
    {
        _crtMode = 0;
        _crtDone = null;
        _crt.gameObject.SetActive(false);
    }

    // 一段文字的宽度（界面单位，含行尾空格）。
    public float Measure(string s)
    {
        string t = StripTags(s ?? "");
        return _measure.GetPreferredValues(t + "|").x - _measure.GetPreferredValues("|").x;
    }

    public void Tick(float dt)
    {
        // 光标块闪烁
        _blink += dt;
        bool on = _chrome && _crtMode == 0 && Mathf.Repeat(_blink, 1f) < 0.55f;
        if (_cursor.gameObject.activeSelf != on) _cursor.gameObject.SetActive(on);

        // 打字效果（显像管动画播完才开始）
        if (_reveal >= 0f && _crtMode == 0)
        {
            _reveal += dt * _revealSpeed;
            if (_reveal >= _revealTotal) _reveal = -1f;
            ApplyReveal();
        }

        // 反馈行：到时间淡出
        if (_fbLeft > 0f)
        {
            _fbLeft -= dt;
            _feedback.alpha = Mathf.Clamp01(_fbLeft / 0.6f);
            if (_fbLeft <= 0f) _feedback.text = "";
        }

        // 偶尔闪一下（很短、很轻）
        _flickT -= dt;
        float flick = 1f;
        if (_flickLeft > 0f) { _flickLeft -= dt; flick = _flickA; }
        else if (_flickT <= 0f)
        {
            _flickT = UnityEngine.Random.Range(2.5f, 7f);
            _flickLeft = UnityEngine.Random.Range(0.03f, 0.08f);
            _flickA = UnityEngine.Random.Range(0.8f, 0.92f);
        }
        _group.alpha = flick * TickCrt(dt);
    }

    // ============ 画 ============

    void Render()
    {
        _rendering = true;
        float y = 0f;
        for (int i = 0; i < _specs.Count; i++)
        {
            Spec s = _specs[i];
            Line L = GetLine(i);
            if (!L.go.activeSelf) L.go.SetActive(true);
            bool menu = s.key >= 0;
            bool hov = menu && i == _hover;
            string txt = s.rule ? RuleText() : (s.text ?? "");
            if (hov) txt = StripColors(txt);   // 反色时去掉行里的颜色，统一深色字
            Color col = s.color.a > 0f ? s.color : Green;
            if (menu && !s.enabled) col = Dim;
            L.text.color = hov ? UiStyle.Ink : col;
            L.hl.color = hov ? new Color(Green.r, Green.g, Green.b, 0.88f) : new Color(0f, 0f, 0f, 0f);
            L.hl.raycastTarget = menu;
            L.text.textWrappingMode = s.wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            L.text.alignment = s.wrap ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left;
            if (L.shown != txt) { L.text.text = txt; L.shown = txt; L.len = StripTags(txt).Length; }
            float h = LineH;
            if (s.wrap) h = Mathf.Max(LineH, Mathf.Ceil(L.text.GetPreferredValues(txt, LinesWidth, 0f).y) + 4f);
            L.rt.anchoredPosition = new Vector2(0f, -y);
            L.rt.sizeDelta = new Vector2(_linesW, h);
            y += h;
        }
        for (int i = _specs.Count; i < _pool.Count; i++)
            if (_pool[i].go.activeSelf) _pool[i].go.SetActive(false);
        ApplyReveal();
        _rendering = false;
    }

    void ApplyReveal()
    {
        int acc = 0;
        for (int i = 0; i < _specs.Count && i < _pool.Count; i++)
        {
            Line L = _pool[i];
            int vis = _reveal < 0f ? 99999 : Mathf.Clamp(Mathf.FloorToInt(_reveal) - acc, 0, 99999);
            if (L.text.maxVisibleCharacters != vis) L.text.maxVisibleCharacters = vis;
            acc += L.len + 3;   // 行和行之间稍微停一下
        }
        _revealTotal = acc;
    }

    Line GetLine(int i)
    {
        while (_pool.Count <= i)
        {
            int idx = _pool.Count;
            Line L = new Line();
            L.rt = NewRect("Line" + idx, _lines);
            L.rt.anchorMin = L.rt.anchorMax = L.rt.pivot = new Vector2(0f, 1f);
            L.go = L.rt.gameObject;
            L.hl = L.go.AddComponent<Image>();   // 反色的底（平时透明），也是鼠标的点击区域
            L.hl.color = new Color(0f, 0f, 0f, 0f);
            Button b = L.go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = L.hl;
            b.onClick.AddListener(() => Click(idx));
            UiHoverZone hz = L.go.AddComponent<UiHoverZone>();
            hz.onEnter = () => SetHover(idx);
            hz.onExit = () => { if (_hover == idx) SetHover(-1); };
            L.text = NewText(L.rt, FontSize, Green, TextAlignmentOptions.Left, true);
            Stretch(L.text.rectTransform, 4f, 4f);
            _pool.Add(L);
        }
        return _pool[i];
    }

    void Click(int idx)
    {
        if (idx < 0 || idx >= _specs.Count || _specs[idx].key < 0) return;
        OnPick?.Invoke(_specs[idx].key);
    }

    void SetHover(int idx)
    {
        if (_hover == idx) return;
        _hover = idx;
        // 正在画（隐藏多余的行会触发移出）或者面板已经关了：只记下来，不重画
        if (_rendering || !_screen.gameObject.activeInHierarchy) return;
        Render();
    }

    void UpdatePrompt()
    {
        string text = "AI@ABA:" + (_path ?? "~") + "$ " + _echo;
        _prompt.text = text;
        _cursor.anchoredPosition = new Vector2(4f + Measure(text) + 1f, 0f);
    }

    // 显像管动画；返回字的透明度（动画中 0，开机后半段慢慢亮起来）。
    float TickCrt(float dt)
    {
        if (_crtMode == 0) return 1f;
        _crtT += dt;
        float p = Mathf.Clamp01(_crtT / Mathf.Max(0.01f, _crtDur));
        float w, h, a, content;
        if (_crtMode == 1)
        {
            if (p < 0.45f) { float k = Ease(p / 0.45f); w = Mathf.Lerp(4f, _w, k); h = 2f; a = 1f; content = 0f; }
            else { float k = Ease((p - 0.45f) / 0.55f); w = _w; h = Mathf.Lerp(2f, _h, k); a = 1f - k; content = k; }
        }
        else
        {
            if (p < 0.5f) { float k = Ease(p / 0.5f); w = _w; h = Mathf.Lerp(_h, 2f, k); a = Mathf.Lerp(0.15f, 1f, k); }
            else { float k = Ease((p - 0.5f) / 0.5f); w = Mathf.Lerp(_w, 2f, k); h = 2f; a = 1f - k * 0.3f; }
            content = 0f;
        }
        _crt.sizeDelta = new Vector2(w, h);
        _crtImg.color = new Color(0.85f, 1f, 0.9f, a);
        if (p < 1f) return content;

        int mode = _crtMode;
        _crtMode = 0;
        _crt.gameObject.SetActive(false);
        if (mode == 2)
        {
            Action cb = _crtDone;
            _crtDone = null;
            cb?.Invoke();
            return 0f;
        }
        return 1f;
    }

    // 分隔线：一行 -，铺满宽度（量一次 - 的宽度）。
    string RuleText()
    {
        if (_ruleText != null && Mathf.Abs(_ruleW - _linesW) < 0.5f) return _ruleText;
        float dash = _measure.GetPreferredValues("----------").x / 10f;
        int n = dash > 0.5f ? Mathf.FloorToInt((LinesWidth - 4f) / dash) : 80;
        _ruleText = "<alpha=#55>" + new string('-', Mathf.Clamp(n, 4, 220));
        if (dash > 0.5f) _ruleW = _linesW;   // 量不出来（还没激活）就下次再量
        return _ruleText;
    }

    // ============ 小工具 ============

    static readonly Regex TagRx = new Regex("<[^>]*>");
    static readonly Regex ColorRx = new Regex("</?color[^>]*>");
    public static string StripTags(string s) => TagRx.Replace(s, "");
    static string StripColors(string s) => ColorRx.Replace(s, "");
    static float Ease(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }

    static Texture2D _scanTex;
    static Texture2D ScanTexture()
    {
        if (_scanTex != null) return _scanTex;
        Texture2D t = new Texture2D(1, 3, TextureFormat.RGBA32, false);
        t.name = "TerminalScanlines";
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Repeat;
        t.SetPixels32(new Color32[] { new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 255) });
        t.Apply(false);
        return _scanTex = t;
    }

    TextMeshProUGUI NewText(Transform parent, float size, Color c, TextAlignmentOptions align, bool glow)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        if (glow && _glow != null) t.fontSharedMaterial = _glow;   // 先设字体再设材质（设字体会重置材质）
        t.fontSize = size;
        t.color = c;
        t.alignment = align;
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // 左上角为原点放一个框。
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void Stretch(RectTransform rt, float left, float right)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, 0f);
        rt.offsetMax = new Vector2(-right, 0f);
    }
}

// ============================================================================
// 开机滚动：一行一行播开机脚本（文字来自本地化表 term_boot_01、02……，可以直接改那里）。
// 行里可以写这些指令：
//   {dots}        点点点一直铺到状态那一栏，后面的字（[OK] 之类）对齐在同一列
//   {count:4096}  数字从 0 数到 4096（补零）
//   {bar}         进度条 [####....] 从 0% 到 100%
//   {pw:8}        一个一个打出 8 个 *
//   {wait:0.5}    停 0.5 秒
//   {hex:12}      （单独一行）一口气刷 12 行内存数据，屏幕往上滚
//   {users} {alive} {turbines} {slots} {tier} {day}：换成当前的数字
// [OK] [ON] [LOCKED] 绿色，[WARN] 黄色，[FAIL] [NO CARRIER] [OFF] 红色，ACCESS GRANTED 加亮。
// ============================================================================
public class TerminalBoot
{
    enum K { Text, Dots, Count, Bar, Pw, Wait }
    class Seg { public K k; public string s = ""; public float f; public int n; }
    class BLine { public readonly List<Seg> segs = new List<Seg>(); public int hex; public int dots = -1; }

    static readonly Regex Directive = new Regex(@"\{(dots|count|bar|pw|wait|hex)(?::([0-9.]+))?\}");
    static readonly Regex Var = new Regex(@"\{(\w+)\}");
    static readonly Regex OkTok = new Regex(@"\[(OK|ON|LOCKED|READY)\]");
    static readonly Regex WarnTok = new Regex(@"\[(WARN|SKIP)\]");
    static readonly Regex BadTok = new Regex(@"\[(FAIL|OFF|LOST|NO CARRIER|ERROR)\]");

    readonly TerminalConsole _con;
    readonly List<BLine> _script = new List<BLine>();
    readonly List<string> _out = new List<string>();    // 已经打完的行
    readonly List<string> _view = new List<string>();
    readonly System.Random _rng = new System.Random(2071);
    int _line, _seg, _hexDone, _addr = 0x7C00;
    float _t, _delay;

    public bool Finished { get; private set; }

    public TerminalBoot(TerminalConsole con, IList<string> lines, Dictionary<string, string> vars)
    {
        _con = con;
        if (lines != null) foreach (string raw in lines) _script.Add(Parse(raw, vars));
        if (_script.Count == 0) Finished = true;
    }

    public void Tick(float dt)
    {
        float budget = dt;
        for (int guard = 0; guard < 200 && budget > 0f && !Finished; guard++)
        {
            if (_delay > 0f)
            {
                float use = Mathf.Min(_delay, budget);
                _delay -= use;
                budget -= use;
                continue;
            }
            if (_line >= _script.Count) { Finished = true; break; }
            BLine L = _script[_line];
            if (L.hex > 0)
            {
                // 内存数据：每 0.022 秒一行，刷得飞快
                _t += budget;
                budget = 0f;
                while (_t >= 0.022f && _hexDone < L.hex) { _t -= 0.022f; _out.Add(HexRow()); _hexDone++; }
                if (_hexDone >= L.hex) Next(0.06f);
                break;
            }
            if (_seg >= L.segs.Count)
            {
                _out.Add(Build(L, L.segs.Count, 1f));
                Next(0.03f + (float)_rng.NextDouble() * 0.06f);   // 行和行之间停一下（不规则）
                continue;
            }
            float need = Duration(L.segs[_seg]) - _t;
            if (budget >= need) { budget -= need; _t = 0f; _seg++; }
            else { _t += budget; budget = 0f; }
        }
        if (!Finished && _line >= _script.Count && _delay <= 0f) Finished = true;
    }

    // 屏幕上要显示的行：最后 capacity 行（打到一半的那行也算，后面跟一个光标）。
    public List<string> Visible(int capacity)
    {
        _view.Clear();
        string cur = null;
        if (!Finished && _line < _script.Count && _script[_line].hex == 0 && _delay <= 0f)
        {
            BLine L = _script[_line];
            float p = _seg < L.segs.Count ? _t / Mathf.Max(0.0001f, Duration(L.segs[_seg])) : 1f;
            cur = Build(L, _seg, p) + "<alpha=#AA>_";
        }
        int total = _out.Count + (cur != null ? 1 : 0);
        int start = Mathf.Max(0, total - capacity);
        for (int i = start; i < _out.Count; i++) _view.Add(_out[i]);
        if (cur != null) _view.Add(cur);
        return _view;
    }

    void Next(float delay)
    {
        _line++;
        _seg = 0;
        _t = 0f;
        _hexDone = 0;
        _delay = delay;
    }

    static float Duration(Seg s)
    {
        switch (s.k)
        {
            case K.Text: return s.s.Length / 900f;
            case K.Dots: return 0.1f;
            case K.Count: return 0.5f;
            case K.Bar: return 0.85f;
            case K.Pw: return s.n * 0.07f;
            default: return s.f;
        }
    }

    // 拼出一行：upto 之前的段完整，第 upto 段播到 p（0~1）。
    string Build(BLine L, int upto, float p)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < L.segs.Count && i <= upto; i++)
        {
            Seg s = L.segs[i];
            float q = i < upto ? 1f : Mathf.Clamp01(p);
            switch (s.k)
            {
                case K.Text:
                    sb.Append(q >= 1f ? s.s : s.s.Substring(0, Mathf.Clamp(Mathf.FloorToInt(s.s.Length * q), 0, s.s.Length)));
                    break;
                case K.Dots:
                    if (L.dots < 0) L.dots = DotsFor(sb.ToString());
                    sb.Append('.', Mathf.FloorToInt(L.dots * q));
                    if (q >= 1f) sb.Append("<pos=").Append(TerminalConsole.StatusCol.ToString("0", CultureInfo.InvariantCulture)).Append("%>");
                    break;
                case K.Count:
                    string target = s.n.ToString(CultureInfo.InvariantCulture);
                    sb.Append(Mathf.RoundToInt(s.n * q).ToString(CultureInfo.InvariantCulture).PadLeft(target.Length, '0'));
                    break;
                case K.Bar:
                    int c = Mathf.RoundToInt(20f * q);
                    sb.Append('[').Append('#', c).Append('.', 20 - c).Append("] ")
                      .Append(Mathf.RoundToInt(100f * q).ToString(CultureInfo.InvariantCulture).PadLeft(3)).Append('%');
                    break;
                case K.Pw:
                    sb.Append('*', Mathf.FloorToInt(s.n * q));
                    break;
            }
        }
        return Colorize(sb.ToString());
    }

    // 点点点要铺多少个：从这行已有的字一直到状态栏那一列。
    int DotsFor(string prefix)
    {
        float col = _con.LinesWidth * TerminalConsole.StatusCol / 100f;
        float dot = _con.Measure("..........") / 10f;
        if (dot <= 0.5f) return 8;
        return Mathf.Clamp(Mathf.FloorToInt((col - _con.Measure(prefix) - 10f) / dot), 2, 160);
    }

    // 一行假的内存数据：地址 + 16 个字节 + 对应的字符。
    string HexRow()
    {
        StringBuilder sb = new StringBuilder("<alpha=#88>  ");
        sb.Append(_addr.ToString("X8")).Append("  ");
        char[] asc = new char[16];
        for (int i = 0; i < 16; i++)
        {
            int b = _rng.Next(256);
            sb.Append(b.ToString("X2")).Append(i == 7 ? "  " : " ");
            asc[i] = b >= 0x21 && b < 0x7F && b != '<' && b != '>' ? (char)b : '.';
        }
        sb.Append(" |").Append(asc).Append('|');
        _addr += 16;
        return sb.ToString();
    }

    static string Colorize(string s)
    {
        s = OkTok.Replace(s, "<color=" + TerminalConsole.OkHex + ">[$1]</color>");
        s = WarnTok.Replace(s, "<color=" + TerminalConsole.WarnHex + ">[$1]</color>");
        s = BadTok.Replace(s, "<color=" + TerminalConsole.BadHex + ">[$1]</color>");
        return s.Replace("ACCESS GRANTED", "<color=" + TerminalConsole.BrightHex + "><b>ACCESS GRANTED</b></color>");
    }

    static BLine Parse(string raw, Dictionary<string, string> vars)
    {
        // 先把 {users} 之类换成数字（指令名不在 vars 里，保持原样）
        string s = Var.Replace(raw ?? "", m => vars != null && vars.TryGetValue(m.Groups[1].Value, out string v) ? v : m.Value);
        BLine L = new BLine();
        int pos = 0;
        foreach (Match m in Directive.Matches(s))
        {
            if (m.Index > pos) L.segs.Add(new Seg { k = K.Text, s = s.Substring(pos, m.Index - pos) });
            string name = m.Groups[1].Value;
            float f = 0f;
            if (m.Groups[2].Success) float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out f);
            switch (name)
            {
                case "dots": L.segs.Add(new Seg { k = K.Dots }); break;
                case "count": L.segs.Add(new Seg { k = K.Count, n = Mathf.Max(1, (int)f) }); break;
                case "bar": L.segs.Add(new Seg { k = K.Bar }); break;
                case "pw": L.segs.Add(new Seg { k = K.Pw, n = Mathf.Max(1, (int)f) }); break;
                case "wait": L.segs.Add(new Seg { k = K.Wait, f = f }); break;
                case "hex": L.hex = Mathf.Max(1, (int)f); break;
            }
            pos = m.Index + m.Length;
        }
        if (pos < s.Length) L.segs.Add(new Seg { k = K.Text, s = s.Substring(pos) });
        return L;
    }
}

```

---

## StoragePanelUI.cs
路径：`Assets/Scripts/StoragePanelUI.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem; // 项目用新输入系统（和 BuildModeToggle 一样）
using TMPro;

// 营地仓库面板：显示公共仓库里的物品，选中后可以"使用"在当前对话的 NPC 身上。
// 设定上：仓库由 AI 终端机管理，玩家（AI）决定稀缺物资给谁用——这是资源取舍的核心体验。
// UI 全部运行时自动生成；按 I 键或调用 Toggle() 开关。
public class StoragePanelUI : MonoBehaviour
{
    [Header("字体（拖入和 NpcCard 相同的中日文 TMP 字体，否则中文会变方块）")]
    public TMP_FontAsset font;

    [Header("设置")]
    public float refreshInterval = 0.3f;  // 打开时每隔多少秒刷新一次数量
    public bool startOpen = false;        // 开局是否打开

    // —— 运行时生成的 UI 引用 ——
    private GameObject _panel;            // 整个面板（开关就是显示/隐藏它）
    private RectTransform _listRoot;      // 左侧物品列表的父物体
    private TMP_Text _title, _targetText; // 标题、"使用对象：X"
    private TMP_Text _detailName, _detailDesc, _detailEffect, _feedback; // 右侧详情
    private Button _useButton;            // "使用"按钮
    private TMP_Text _useButtonText;

    // 每一行物品：按钮 + 名字 + 数量。
    private class Row { public string id; public Image bg; public TMP_Text name; public TMP_Text count; }
    private readonly List<Row> _rows = new List<Row>();
    private string _selectedId;           // 当前选中的物品 id
    private float _timer;
    private NpcAgent _agent;              // 用来知道"当前对话目标"是谁

    // 颜色（和游戏整体的深色科技感一致）
    static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.11f, 0.94f);
    static readonly Color RowColor = new Color(0.14f, 0.16f, 0.22f, 1f);
    static readonly Color RowSelColor = new Color(0.25f, 0.35f, 0.6f, 1f);
    static readonly Color Accent = new Color(0.31f, 0.66f, 1f);
    static readonly Color SubColor = new Color(0.65f, 0.7f, 0.8f);

    void Start()
    {
        BuildUI();
        _panel.SetActive(startOpen);
        if (startOpen) Refresh();
    }

    void Update()
    {
        // 输入栏聚焦时不响应快捷键（和建造模式 B 键同样的处理）
        if (!ChatManager.InputFocused && Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
            Toggle();

        if (_panel == null || !_panel.activeSelf) return;
        _timer += Time.deltaTime;
        if (_timer >= refreshInterval) { _timer = 0f; Refresh(); }
    }

    // 开/关面板（也可以绑到 UI 按钮的 OnClick 上）。
    public void Toggle()
    {
        if (_panel == null) return;
        _panel.SetActive(!_panel.activeSelf);
        if (_panel.activeSelf) { _feedback.text = ""; Refresh(); }
    }

    // ================= 刷新显示 =================
    void Refresh()
    {
        if (WorldManager.Instance == null || ItemDatabase.Instance == null) return;
        WorldState world = WorldManager.Instance.world;

        _title.text = L("storage_title") + "  <size=70%><color=#9AA5B8>[I]</color></size>";

        // 当前使用对象 = 当前对话目标 NPC。
        NpcData target = GetTarget();
        string targetName = target != null ? target.npcName : L("storage_no_target");
        _targetText.text = L("storage_target") + targetName;

        // 收集"数量>0"的物品 id（顺序跟仓库一致）。
        List<string> ids = new List<string>();
        foreach (ItemStack s in world.sharedStorage)
            if (s.count > 0) ids.Add(s.itemName);

        // 物品种类变了才重建列表，否则只改数字（避免按钮一直被销毁重建）。
        if (!SameIds(ids)) RebuildRows(ids);
        foreach (Row r in _rows)
        {
            r.name.text = ItemDatabase.Instance.GetName(r.id);
            r.count.text = "×" + ItemUseRules.GetCount(r.id, world);
            r.bg.color = r.id == _selectedId ? RowSelColor : RowColor;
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
            _detailName.text = "";
            _detailDesc.text = L(_rows.Count == 0 ? "storage_empty" : "storage_pick_hint");
            _detailEffect.text = "";
            _useButton.gameObject.SetActive(false);
            return;
        }

        ItemData item = ItemDatabase.Instance.Get(_selectedId);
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
                ? LF("storage_use_on", target.npcName)
                : L("btn_use");
        }
    }

    // 把效果数值写成一行文字，如"饥饿 -30　体力 +10"。
    string DescribeEffect(ItemData item)
    {
        if (!item.IsUsable) return "<color=#9AA5B8>" + L("item_cat_" + item.category.ToString().ToLower()) + "</color>";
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
            _feedback.text = "<color=#5FD69A>" + LF("log_use_item", target.npcName, itemName) + "</color>";
        }
        else
        {
            _feedback.text = "<color=#FF6B6B>" + L(failKey) + "</color>";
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
        // 自己的顶层 Canvas（盖在普通 UI 上面，但低于事件横幅/GameOver）
        GameObject canvasGo = new GameObject("StorageCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasGo.AddComponent<GraphicRaycaster>(); // 没有它按钮点不了

        // 面板本体：屏幕中央 760×480
        _panel = new GameObject("StoragePanel", typeof(RectTransform));
        _panel.transform.SetParent(canvasGo.transform, false);
        Image bg = _panel.AddComponent<Image>();
        bg.color = PanelColor; // raycastTarget 默认开着 → 点面板不会穿透到地图格子
        RectTransform prt = (RectTransform)_panel.transform;
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(760, 480);

        // 标题 + 使用对象
        _title = NewText(_panel.transform, "Title", "", 30, Accent, TextAlignmentOptions.Left);
        Place(_title.rectTransform, 24, 18, 500, 40);
        _targetText = NewText(_panel.transform, "Target", "", 20, SubColor, TextAlignmentOptions.Left);
        Place(_targetText.rectTransform, 24, 62, 500, 28);

        // 关闭按钮 ×
        Button close = NewButton(_panel.transform, "Close", new Color(0.3f, 0.2f, 0.25f), out TMP_Text closeText);
        Place((RectTransform)close.transform, 760 - 56, 16, 40, 40);
        closeText.text = "×"; closeText.fontSize = 28;
        close.onClick.AddListener(Toggle);

        // 左侧列表区
        GameObject list = new GameObject("List", typeof(RectTransform));
        list.transform.SetParent(_panel.transform, false);
        _listRoot = (RectTransform)list.transform;
        Place(_listRoot, 24, 104, 320, 352);

        // 右侧详情区
        _detailName = NewText(_panel.transform, "DetailName", "", 26, Color.white, TextAlignmentOptions.Left);
        Place(_detailName.rectTransform, 368, 104, 368, 36);
        _detailDesc = NewText(_panel.transform, "DetailDesc", "", 19, SubColor, TextAlignmentOptions.TopLeft);
        _detailDesc.enableWordWrapping = true;
        Place(_detailDesc.rectTransform, 368, 146, 368, 130);
        _detailEffect = NewText(_panel.transform, "DetailEffect", "", 20, Color.white, TextAlignmentOptions.Left);
        _detailEffect.enableWordWrapping = true;
        Place(_detailEffect.rectTransform, 368, 282, 368, 56);

        _useButton = NewButton(_panel.transform, "UseButton", new Color(0.2f, 0.45f, 0.85f), out _useButtonText);
        Place((RectTransform)_useButton.transform, 368, 348, 368, 52);
        _useButton.onClick.AddListener(OnClickUse);

        _feedback = NewText(_panel.transform, "Feedback", "", 18, Color.white, TextAlignmentOptions.Left);
        _feedback.enableWordWrapping = true;
        Place(_feedback.rectTransform, 368, 408, 368, 48);
    }

    // 按物品 id 列表重建左侧的行。
    void RebuildRows(List<string> ids)
    {
        foreach (Row r in _rows) Destroy(r.bg.gameObject);
        _rows.Clear();

        const float rowH = 40f, gap = 6f;
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i]; // 闭包要用局部变量，不能直接用 ids[i]
            Button b = NewButton(_listRoot, "Row_" + id, RowColor, out TMP_Text nameText);
            Place((RectTransform)b.transform, 0, i * (rowH + gap), 320, rowH);
            nameText.alignment = TextAlignmentOptions.Left;
            nameText.margin = new Vector4(14, 0, 60, 0); // 左边留白、右边给数量让位

            TMP_Text countText = NewText(b.transform, "Count", "", 20, Accent, TextAlignmentOptions.Right);
            RectTransform crt = countText.rectTransform;
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(0, 0); crt.offsetMax = new Vector2(-14, 0);

            b.onClick.AddListener(() => OnClickRow(id));
            _rows.Add(new Row { id = id, bg = b.GetComponent<Image>(), name = nameText, count = countText });
        }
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

    TMP_Text NewText(Transform parent, string name, string content, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = content; t.fontSize = size; t.color = color; t.alignment = align;
        t.enableWordWrapping = false; t.raycastTarget = false; t.richText = true;
        if (font != null) t.font = font;
        return t;
    }

    Button NewButton(Transform parent, string name, Color color, out TMP_Text label)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        Button b = go.AddComponent<Button>();
        label = NewText(go.transform, "Label", "", 21, Color.white, TextAlignmentOptions.Center);
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
        return b;
    }

    static string L(string key) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : key;
    static string LF(string key, params object[] a) => LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat(key, a) : key;
}

```

---

## NpcListPanel.cs
路径：`Assets/Scripts/NpcListPanel.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// NPC 列表面板：左上角按钮切换显示，列出所有 NPC，点击名字打开状态卡。
// 纯代码建 UI，不需要在 Prefab / Inspector 里手动拼节点。
public class NpcListPanel : MonoBehaviour
{
    [Header("字体（Inspector 拖入 NotoSansSC）")]
    public TMP_FontAsset font; // 用于渲染中日文 NPC 名字

    GameObject _panel;   // 列表面板根节点
    Transform  _content; // 每个 NPC 按钮的父节点
    bool _isVisible;

    void Start()
    {
        // 找到场景里的 Canvas 作为 UI 父节点
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) { Debug.LogWarning("NpcListPanel: 找不到 Canvas"); return; }

        BuildToggleButton(canvas.transform);
        BuildPanel(canvas.transform);
        _panel.SetActive(false); // 默认隐藏
    }

    // ─── 切换按钮（左上角，BuildModeBtn 正下方）─────────────────────────
    void BuildToggleButton(Transform parent)
    {
        GameObject go = new GameObject("NpcListBtn", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        // 锚在左上角，BuildModeBtn 占了 y=-10 到 -48，我们从 -54 开始
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot     = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(10f, -54f);
        rt.sizeDelta = new Vector2(120f, 38f);

        Image img = go.AddComponent<Image>();
        img.color = new Color(0.18f, 0.25f, 0.45f, 0.9f); // 蓝调，区别于绿色建造按钮

        Button btn = go.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor      = new Color(0.18f, 0.25f, 0.45f, 0.9f);
        cb.highlightedColor = new Color(0.23f, 0.32f, 0.58f, 1.0f);
        cb.pressedColor     = new Color(0.11f, 0.15f, 0.27f, 0.9f);
        btn.colors = cb;
        btn.onClick.AddListener(Toggle);

        // 文字：挂 LocalizedText 跟随语言切换（幸存者列表 / 生存者リスト）
        TextMeshProUGUI txt = MakeTMPLabel(go.transform, "", 16);
        txt.alignment = TextAlignmentOptions.Center;
        LocalizedText lt = txt.gameObject.AddComponent<LocalizedText>();
        lt.key = "npc_list_title";
        lt.Refresh(); // AddComponent 时 key 还未赋值导致 OnEnable 里刷新无效，手动补一次
    }

    // ─── 列表面板（左上角，切换按钮下方）────────────────────────────────
    void BuildPanel(Transform parent)
    {
        // 面板背景
        _panel = new GameObject("NpcListPanel", typeof(RectTransform));
        _panel.transform.SetParent(parent, false);

        RectTransform panelRt = _panel.GetComponent<RectTransform>();
        panelRt.anchorMin = panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot     = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(10f, -98f); // 切换按钮(38px)下方 + 6px 间距
        panelRt.sizeDelta = new Vector2(150f, 260f);

        _panel.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.15f, 0.92f);

        // ScrollRect
        ScrollRect scroll = _panel.AddComponent<ScrollRect>();
        scroll.horizontal = false;

        // Viewport（带 Mask，防止内容溢出）
        GameObject vp = new GameObject("Viewport", typeof(RectTransform));
        vp.transform.SetParent(_panel.transform, false);
        RectTransform vpRt = vp.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = new Vector2(4f, 4f);
        vpRt.offsetMax = new Vector2(-4f, -4f);
        Image vpImg = vp.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0.01f); // Mask 需要有 Graphic 才能遮罩
        vp.AddComponent<Mask>().showMaskGraphic = false;
        scroll.viewport = vpRt;

        // Content（NPC 按钮的父节点，高度自适应）
        GameObject content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(vp.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot     = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = Vector2.zero;

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.spacing             = 4f;
        vlg.padding             = new RectOffset(4, 4, 4, 4);
        vlg.childControlWidth   = true;
        vlg.childControlHeight  = false;
        vlg.childForceExpandWidth  = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = contentRt;
        _content = content.transform;

        // 面板初次填充（此时可能 WorldManager 还没完全就绪，用 Invoke 延一帧）
        Invoke(nameof(RefreshList), 0.1f);
    }

    // ─── 切换显示 / 隐藏 ─────────────────────────────────────────────────
    void Toggle()
    {
        _isVisible = !_isVisible;
        if (_isVisible) RefreshList(); // 每次打开时刷新（以防 NPC 数量变化）
        _panel.SetActive(_isVisible);
    }

    // ─── 重建 NPC 按钮列表 ───────────────────────────────────────────────
    void RefreshList()
    {
        // 清除旧按钮
        foreach (Transform child in _content)
            Destroy(child.gameObject);

        if (WorldManager.Instance?.world?.npcs == null) return;

        foreach (var npc in WorldManager.Instance.world.npcs)
        {
            string capturedId = npc.id; // 闭包需要独立变量

            // 按钮背景
            GameObject btnGo = new GameObject(npc.npcName, typeof(RectTransform));
            btnGo.transform.SetParent(_content, false);
            btnGo.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 32f);

            Image img = btnGo.AddComponent<Image>();
            img.color = new Color(0.2f, 0.2f, 0.3f, 0.8f);

            Button btn = btnGo.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor      = new Color(0.20f, 0.20f, 0.30f, 0.8f);
            cb.highlightedColor = new Color(0.30f, 0.30f, 0.45f, 1.0f);
            cb.pressedColor     = new Color(0.12f, 0.12f, 0.18f, 0.8f);
            btn.colors = cb;
            btn.onClick.AddListener(() =>
            {
                NpcChatWindow.Ensure().Open(capturedId); // 打开他的对话窗口（头像、状态、词条都在上面）
            });

            // 名字文字（左对齐，留 8px 缩进）
            TextMeshProUGUI txt = MakeTMPLabel(btnGo.transform, npc.npcName, 15);
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform trt = txt.GetComponent<RectTransform>();
            trt.offsetMin = new Vector2(8f, 0f);
            trt.offsetMax = new Vector2(-8f, 0f);
        }
    }

    // ─── 工具：在 parent 下创建一个铺满的 TMP 文字节点 ──────────────────
    TextMeshProUGUI MakeTMPLabel(Transform parent, string text, float size)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text      = text;
        tmp.fontSize  = size;
        tmp.color     = Color.white;
        if (font != null) tmp.font = font;

        return tmp;
    }
}

```

---

## NpcCardUI.cs
路径：`Assets/Scripts/NpcCardUI.cs`

```csharp
using TMPro;
using UnityEngine.UI;
using UnityEngine;


// 单张 NPC 状态卡片：在 Awake 里用代码自己搭出 名字 + 四条进度条，
// 尺寸全部由代码精确控制，不依赖任何布局组，避免“被布局组锁死/挤扁”的问题。
public class NpcCardUI : MonoBehaviour
{
    [HideInInspector] public string npcId;
    [HideInInspector] public NpcAgent npcAgent; // 由 StatusPanelManager 生成卡片时塞进来

    [Header("字体（把你的中日文 TMP 字体资源拖进来，否则中文会变方块）")]
    public TMP_FontAsset font;

    [Header("尺寸参数（一般不用改）")]
    public float cardWidth = 280f;   // 卡片宽
    public float nameHeight = 22f;   // 名字行高
    public float rowHeight = 22f;    // 每条进度条那一行的高
    public float rowSpacing = 4f;    // 行间距
    public float labelWidth = 46f;   // 左侧标签宽
    public float valueWidth = 36f;   // 右侧数字宽
    public float barHeight = 14f;    // 进度条本身的高
    public float pad = 6f;           // 内边距

    // 把每条进度条要用到的两个东西打包：填充条 + 数字文字。
    private class BarRef { public RectTransform fill; public TMP_Text value; }
    private TMP_Text _nameText;
    private BarRef _hunger, _energy, _sanity, _health;

    // 记下四条进度条的"标签文字"和它们对应的翻译 key，切换语言时用来刷新。
    private TMP_Text _hungerLabel, _energyLabel, _sanityLabel, _healthLabel;

    void Awake()
    {
        BuildUI();
    }

    // 订阅语言切换：语言一变就刷新标签文字。
    void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += RefreshLabels;
    }
    void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= RefreshLabels;
    }


    // 用代码搭出整张卡片的内部结构。
    void BuildUI()
    {
        // 卡片背景设成深色半透明，方便白字显示。
        Image bg = GetComponent<Image>();
        if (bg != null) bg.color = new Color(0.1f, 0.1f, 0.12f, 0.85f);

        float startY = pad + nameHeight + 4f;                          // 第一行进度条的起始 Y
        float total = startY + 4f * (rowHeight + rowSpacing) + pad;    // 卡片总高

        // 用 LayoutElement 告诉外层的 Vertical Layout Group：这张卡该多宽多高。
        LayoutElement le = GetComponent<LayoutElement>();
        if (le == null) le = gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = cardWidth;
        le.preferredHeight = total;

        // 名字（顶部一整行）
        _nameText = NewText(transform, "NameText", "—", TextAlignmentOptions.Left);
        SetTopStretch(_nameText.rectTransform, pad, nameHeight, pad);

        // 四条进度条，从上往下依次排。标签文字用翻译表取（跟随当前语言）。
        _hunger = BuildRow("stat_hunger", startY + 0 * (rowHeight + rowSpacing), out _hungerLabel);
        _energy = BuildRow("stat_energy", startY + 1 * (rowHeight + rowSpacing), out _energyLabel);
        _sanity = BuildRow("stat_sanity", startY + 2 * (rowHeight + rowSpacing), out _sanityLabel);
        _health = BuildRow("stat_health", startY + 3 * (rowHeight + rowSpacing), out _healthLabel);

        // 在字段区加（让卡片知道点了之后通知谁）：
        UnityEngine.UI.Button btn = gameObject.GetComponent<UnityEngine.UI.Button>();
        if (btn == null) btn = gameObject.AddComponent<UnityEngine.UI.Button>();
        btn.onClick.AddListener(() =>
        {
            if (npcAgent != null)
                npcAgent.SwitchTarget(npcId); // 切换当前对话目标为本卡的 NPC
        });
    }

    // 语言切换时，重新取一遍标签文字。
    void RefreshLabels()
    {
        if (_hungerLabel != null) _hungerLabel.text = Loc("stat_hunger");
        if (_energyLabel != null) _energyLabel.text = Loc("stat_energy");
        if (_sanityLabel != null) _sanityLabel.text = Loc("stat_sanity");
        if (_healthLabel != null) _healthLabel.text = Loc("stat_health");
    }

    // 取翻译文本的小助手；管理器还没就绪时退回 key，避免报错。
    string Loc(string key)
    {
        return LocalizationManager.Instance != null
            ? LocalizationManager.Instance.Get(key)
            : key;
    }


    // 搭一行：左标签 + 中间进度条(底+填充) + 右数字。
    // labelKey 是翻译 key；out labelText 把标签文字对象传出去，方便切语言时更新。
    BarRef BuildRow(string labelKey, float yTop, out TMP_Text labelText)
    {
        GameObject row = new GameObject("Row_" + labelKey, typeof(RectTransform));
        row.transform.SetParent(transform, false);
        SetTopStretch((RectTransform)row.transform, yTop, rowHeight, pad);

        // 左侧标签：贴左，固定宽。文字用翻译表取。
        TMP_Text lab = NewText(row.transform, "Label", Loc(labelKey), TextAlignmentOptions.Left);
        RectTransform lrt = lab.rectTransform;
        lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(0, 1); lrt.pivot = new Vector2(0, 0.5f);
        lrt.sizeDelta = new Vector2(labelWidth, 0); lrt.anchoredPosition = Vector2.zero;
        labelText = lab; // 传出去

        // 进度条底：在标签和数字之间横向拉伸，垂直居中、固定高。
        Image barBg = NewImage(row.transform, "BarBg", new Color(0.25f, 0.25f, 0.25f, 1f));
        RectTransform brt = barBg.rectTransform;
        brt.anchorMin = new Vector2(0, 0.5f); brt.anchorMax = new Vector2(1, 0.5f); brt.pivot = new Vector2(0.5f, 0.5f);
        brt.offsetMin = new Vector2(labelWidth + 4f, -barHeight / 2f);   // 左边给标签让位
        brt.offsetMax = new Vector2(-(valueWidth + 4f), barHeight / 2f); // 右边给数字让位

        // 填充条：贴在底条左边，靠改它的宽度来表示百分比（不用 fillAmount，最稳）。
        Image fill = NewImage(barBg.transform, "BarFill", Color.green);
        RectTransform frt = fill.rectTransform;
        frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(0, 1); frt.pivot = new Vector2(0, 0.5f);
        frt.anchoredPosition = Vector2.zero; frt.sizeDelta = Vector2.zero; // 宽度在 Refresh 里设

        // 右侧数字：贴右，固定宽。
        TMP_Text val = NewText(row.transform, "Value", "0", TextAlignmentOptions.Right);
        RectTransform vrt = val.rectTransform;
        vrt.anchorMin = new Vector2(1, 0); vrt.anchorMax = new Vector2(1, 1); vrt.pivot = new Vector2(1, 0.5f);
        vrt.sizeDelta = new Vector2(valueWidth, 0); vrt.anchoredPosition = Vector2.zero;

        return new BarRef { fill = frt, value = val };
    }

    // 用一份 NPC 数据刷新这张卡。
    public void Refresh(NpcData npc)
    {
        if (npc == null) return;
        npcId = npc.id;
        if (_nameText != null) _nameText.text = npc.npcName;
        SetBar(_hunger, npc.hunger);
        SetBar(_energy, npc.energy);
        SetBar(_sanity, npc.sanity);
        SetBar(_health, npc.health);
    }

    // 设置单条进度条：填充宽度 = 底条宽度 × 比例；颜色随高低绿→红。
    void SetBar(BarRef bar, float value)
    {
        if (bar == null || bar.fill == null) return;
        float ratio = Mathf.Clamp01(value / 100f);
        RectTransform barBg = (RectTransform)bar.fill.parent;
        float w = barBg.rect.width;                                  // 底条当前实际宽
        bar.fill.sizeDelta = new Vector2(w * ratio, 0);              // 填充条宽度按比例
        bar.fill.GetComponent<Image>().color = Color.Lerp(Color.red, Color.green, ratio);
        if (bar.value != null) bar.value.text = Mathf.RoundToInt(value).ToString();
    }

    // —— 下面三个是建 UI 的小工具 ——

    // 让一个 RectTransform 在父物体里“顶部横向拉伸”：紧贴顶部、左右留 side 边距、高 height、距顶 yTop。
    void SetTopStretch(RectTransform rt, float yTop, float height, float side)
    {
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
        rt.offsetMin = new Vector2(side, -(yTop + height));
        rt.offsetMax = new Vector2(-side, -yTop);
    }

    TMP_Text NewText(Transform parent, string name, string content, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TMP_Text t = go.AddComponent<TextMeshProUGUI>();
        t.text = content; t.fontSize = 16; t.alignment = align;
        t.color = Color.white; t.textWrappingMode = TextWrappingModes.NoWrap; // 用新 API 代替过时的 enableWordWrapping
        if (font != null) t.font = font; // 用你指定的中日文字体
        return t;
    }

    Image NewImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }
}

```

---

## StatusPanelManager.cs
路径：`Assets/Scripts/StatusPanelManager.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

// 状态面板总管：按需打开指定 NPC 的状态卡，允许多张卡同时存在，每张可单独关闭。
// 【新版】状态卡已并入 NPC 对话窗口（NpcChatWindow 上方的头像 + 状态条 + 词条）。
//   useChatWindow 勾选时（默认）：不再生成卡片，顶部的卡片底板也隐藏；谁调 OpenCard 都改为打开对话窗口。
public class StatusPanelManager : MonoBehaviour
{
    public static StatusPanelManager Instance { get; private set; }

    [Header("引用")]
    public Transform contentParent;   // 卡片生成在谁下面（StatusPanel 的 Content）
    public GameObject npcCardPrefab;  // NpcCard 预制体
    public NpcAgent npcAgent;         // 当前对话目标（Inspector 拖入）
    public TMP_FontAsset font;        // 中日文字体，传给关闭按钮的 × 文字用

    [Header("新版：状态集成到对话窗口")]
    [Tooltip("勾选：不再弹出 NPC 状态卡，改为打开该 NPC 的对话窗口（头像、状态条、词条都在窗口上方）。取消勾选恢复旧的状态卡。")]
    public bool useChatWindow = true;

    [Header("刷新设置")]
    public float refreshInterval = 0.5f; // 每隔多少秒刷新一次数值

    // 关闭某张卡时触发，参数为被关闭的 npcId（LogClickHandler 用来恢复名字颜色）
    public static event System.Action<string> OnCardClosed;

    // 当前已打开的卡片，npcId → 卡实例。
    private Dictionary<string, NpcCardUI> _cards = new Dictionary<string, NpcCardUI>();
    private float _timer;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // 不再开局自动生成所有卡，改成按需打开
    }

    void Start()
    {
        // 新版不用卡片：把顶部那块半透明底板藏起来（物体本身保留，别的脚本还会找它）
        if (useChatWindow)
        {
            Image bg = GetComponent<Image>();
            if (bg != null) bg.enabled = false;
        }
    }

    // 打开指定 NPC 的状态卡。
    // 已开着 → 移到最前；没开 → 新建一张。
    public void OpenCard(string npcId)
    {
        if (useChatWindow) { NpcChatWindow.Ensure().Open(npcId); return; }

        // 已经开着：把它移到列表末尾（视觉上最前），直接返回
        if (_cards.ContainsKey(npcId))
        {
            _cards[npcId].transform.SetAsLastSibling();
            return;
        }

        NpcData npc = WorldManager.Instance.GetNpcById(npcId);
        if (npc == null) { Debug.LogWarning("OpenCard: 找不到 NPC id=" + npcId); return; }

        // 实例化卡片并初始化
        GameObject go = Instantiate(npcCardPrefab, contentParent);
        NpcCardUI card = go.GetComponent<NpcCardUI>();
        card.npcAgent = npcAgent;
        card.Refresh(npc);
        _cards[npcId] = card;

        // 在卡片右上角追加关闭按钮
        AddCloseButton(go, npcId);
    }

    // 关闭并销毁指定 NPC 的卡片，同时广播事件让日志里的名字恢复原色。
    void CloseCard(string npcId)
    {
        if (!_cards.ContainsKey(npcId)) return;
        Destroy(_cards[npcId].gameObject);
        _cards.Remove(npcId);
        OnCardClosed?.Invoke(npcId);
    }

    // 在卡片右上角用代码追加一个 × 关闭按钮。
    void AddCloseButton(GameObject cardGo, string npcId)
    {
        // 按钮根节点
        GameObject btnGo = new GameObject("CloseBtn", typeof(RectTransform));
        btnGo.transform.SetParent(cardGo.transform, false);

        // 定位到右上角，20×20
        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot     = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(20f, 20f);
        rt.anchoredPosition = new Vector2(-2f, -2f);

        // 背景：深红色半透明
        Image img = btnGo.AddComponent<Image>();
        img.color = new Color(0.75f, 0.15f, 0.15f, 0.9f);

        // 按钮组件：点击关闭
        Button btn = btnGo.AddComponent<Button>();
        string id = npcId; // 闭包捕获
        btn.onClick.AddListener(() => CloseCard(id));

        // × 文字
        GameObject txtGo = new GameObject("X", typeof(RectTransform));
        txtGo.transform.SetParent(btnGo.transform, false);
        RectTransform trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;

        TextMeshProUGUI txt = txtGo.AddComponent<TextMeshProUGUI>();
        txt.text = "×";
        txt.fontSize = 13f;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = Color.white;
        if (font != null) txt.font = font;
    }

    void Update()
    {
        // 定时刷新已打开的卡片数值
        _timer += Time.deltaTime;
        if (_timer >= refreshInterval)
        {
            _timer = 0f;
            RefreshAll();
        }
    }

    // 刷新所有当前打开的卡片数值。
    void RefreshAll()
    {
        if (WorldManager.Instance == null || WorldManager.Instance.world == null) return;
        foreach (var kv in _cards)
        {
            NpcData npc = WorldManager.Instance.GetNpcById(kv.Key);
            if (npc != null) kv.Value.Refresh(npc);
        }
    }
}

```

---

## EventLogManager.cs
路径：`Assets/Scripts/EventLogManager.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 事件日志面板管理器：只负责把一条条事件文字显示在左上角面板里，并自动滚到底。
// 结构和 ChatManager 类似，但没有输入框——它是只读的。
public class EventLogManager : MonoBehaviour
{
    public static EventLogManager Instance { get; private set; } // 单例，方便别处直接调用

    [Header("界面引用（在 Inspector 里拖进来）")]
    public Transform contentParent;       // 事件条生成在谁下面（EventLogPanel 里的 Content）
    public GameObject eventItemPrefab;    // 一条事件的预制体（复用 MessageItem）
    public ScrollRect scrollRect;         // 滚动视图，用于自动滚到底

    public Color eventColor = new Color(1f, 0.6f, 0.3f); // 事件文字颜色，橙色（亚空间氛围）

    void Awake()
    {
        // 简单单例：保证全局只有一个，方便 AIDirector 直接 EventLogManager.Instance.AddEvent(...)
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        // 清除上次 Play 模式残留的事件条目
        if (contentParent != null)
            foreach (Transform child in contentParent)
                Destroy(child.gameObject);
    }

    // 往日志里加一条事件。day=第几天，content=事件描述。
    public void AddEvent(int day, string content)
    {
        // 栏位已不存在（比如停止 Play 后 AI 回复才到）就不生成，否则消息会掉进编辑器场景的最外层
        if (contentParent == null || eventItemPrefab == null) return;

        GameObject item = Instantiate(eventItemPrefab, contentParent);
        TMP_Text label = item.GetComponentInChildren<TMP_Text>();

        // 前面带上天数，像“[第3天] 墙壁渗出黑雾……”
        // 前缀走翻译表（中文"[第3天] "，日语"[3日目] "）
        string prefix = LocalizationManager.Instance != null
            ? LocalizationManager.Instance.GetFormat("event_day_prefix", day)
            : "[第" + day + "天] ";
        label.text = prefix + content;
        label.color = eventColor;

        // 立刻重建布局，修正新条目位置（和聊天框同一个坑的同一个解法）。
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)contentParent);

        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f; // 滚到底，露出最新事件
    }
}

```

---

## LogManager.cs
路径：`Assets/Scripts/LogManager.cs`

```csharp
using UnityEngine;
using TMPro;
using UnityEngine.UI;

// 行为日志管理器：把 NPC 的行为（吃饭/休息/搜寻等）显示成一条条日志。
// 和 EventLogManager 结构一样，但这个只放"NPC 行为"，并且把 NPC 名字高亮显示。
// NpcDecisionRules.Execute 产生行为后，调用 LogManager.Instance.AddLog(npcName, content) 写进来。
public class LogManager : MonoBehaviour
{
    public static LogManager Instance { get; private set; }

    [Header("UI 引用")]
    public Transform contentParent;     // 日志条生成在谁下面（日志栏里的 Content）
    public GameObject logItemPrefab;    // 一条日志的预制体（可复用 MessageItem）
    public ScrollRect scrollRect;       // 滚动视图，用于自动滚到底

    [Header("颜色")]
    public Color logColor = new Color(0.8f, 0.8f, 0.8f);          // 普通日志文字：灰白
    public Color nameColor = new Color(0.4f, 0.85f, 1f);          // NPC 名字高亮：浅蓝

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // 添加一条 NPC 行为日志。
    // npcName：行为主体的名字（会被高亮）；content：完整行为描述；
    // npcId：可选，有值时名字同时包上 TMP link 标签，点击可打开状态卡。
    public void AddLog(string npcName, string content, string npcId = "")
    {
        if (contentParent == null || logItemPrefab == null) return;

        GameObject item = Instantiate(logItemPrefab, contentParent);
        TMP_Text label = item.GetComponentInChildren<TMP_Text>();
        if (label == null) return;

        // 开启富文本（TMP 默认开启，这里确保一下）
        label.richText = true;
        label.color = logColor;

        // 把内容里出现的 NPC 名字，用颜色+下划线标签包起来高亮。
        // 有 npcId 时额外加 link 标签让名字可点击，并准备点击后变灰的版本。
        string hex = ColorUtility.ToHtmlStringRGB(nameColor);
        string highlighted = content;
        if (!string.IsNullOrEmpty(npcName) && content.Contains(npcName))
        {
            if (string.IsNullOrEmpty(npcId))
            {
                // 无 npcId：只高亮颜色，不可点击
                highlighted = content.Replace(npcName, $"<color=#{hex}>{npcName}</color>");
                label.text = highlighted;
            }
            else
            {
                // 有 npcId：原始版（蓝色+下划线）和点击后版（灰色+下划线）各存一份
                string originalText = content.Replace(npcName,
                    $"<link=\"{npcId}\"><u><color=#{hex}>{npcName}</color></u></link>");
                string clickedText = content.Replace(npcName,
                    $"<link=\"{npcId}\"><u><color=#888888>{npcName}</color></u></link>");
                label.text = originalText;

                // 挂点击处理器，同时把两份文本告诉它
                LogClickHandler handler = label.gameObject.AddComponent<LogClickHandler>();
                handler.npcId       = npcId;
                handler.originalText = originalText;
                handler.clickedText  = clickedText;
            }
        }
        else
        {
            label.text = highlighted;
        }

        // 立刻重建布局，修正新条目位置（和聊天框/事件栏同一个坑的同一个解法）。
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)contentParent);

        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 0f; // 滚到底，露出最新日志
    }
}

```

---

## LogClickHandler.cs
路径：`Assets/Scripts/LogClickHandler.cs`

```csharp
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

// 挂在每条日志 item 的 TMP_Text 节点上。
// 点击 NPC 名字 link → 打开他的对话窗口 + 名字变灰；窗口关掉或换人时名字恢复原色。
[RequireComponent(typeof(TMP_Text))]
public class LogClickHandler : MonoBehaviour, IPointerClickHandler
{
    // 由 LogManager 在 AddComponent 之后立即写入
    public string npcId;
    public string originalText;  // 蓝色+下划线版本
    public string clickedText;   // 灰色+下划线版本

    TMP_Text _text;

    void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    void Start()
    {
        // 订阅"对话窗口关掉 / 换人"事件，用于恢复名字颜色
        NpcChatWindow.OnNpcClosed += OnCardClosed;
    }

    void OnDestroy()
    {
        NpcChatWindow.OnNpcClosed -= OnCardClosed;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (_text == null) return;

        // 找到点击位置命中的 link 索引（Screen Space Overlay 不需要相机，传 null）
        int linkIndex = TMP_TextUtilities.FindIntersectingLink(_text, eventData.position, null);
        if (linkIndex < 0) return;

        string id = _text.textInfo.linkInfo[linkIndex].GetLinkID();
        if (id != npcId) return;

        // 打开他的对话窗口，同时把名字换成灰色（表示"已查看"）
        NpcChatWindow.Ensure().Open(npcId);
        _text.text = clickedText;
    }

    // 对话窗口关掉 / 换成别人时触发，npcId 匹配就恢复名字原色
    void OnCardClosed(string closedNpcId)
    {
        if (closedNpcId == npcId)
            _text.text = originalText;
    }
}

```

---

## CollapsibleSection.cs
路径：`Assets/Scripts/CollapsibleSection.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

// 通用折叠节控制器：点击标题按钮，平滑展开/折叠内容区域。
// 用 LayoutElement.preferredHeight + RectMask2D 实现动画，不用 SetActive。
// 挂在任何需要折叠功能的面板上（整体对话框、对话栏、事件栏、日志栏各挂一个）。
public class CollapsibleSection : MonoBehaviour
{
    [Header("引用（Inspector 拖进来）")]
    public Button headerButton;       // 点击触发折叠/展开的按钮
    public LayoutElement bodyWrapper; // 内容区外层，挂了 LayoutElement + RectMask2D

    [Header("动画")]
    public float animDuration = 0.2f; // 动画时长，0.2 秒在 60fps 下约 12 帧，平滑不卡

    [Header("箭头图标（可选）")]
    public TMP_Text toggleIcon;        // 展开时显示 ▼，折叠时显示 ▶

    [Header("备用高度")]
    public float defaultHeight = 200f; // 内容为空时的占位高度，Step 2 测试用

    bool isExpanded = true;
    float naturalHeight = -1f;  // 展开时的高度，Start 里自动测量
    Coroutine currentAnim;

    void Start()
    {
        // 注册点击事件
        headerButton.onClick.AddListener(Toggle);

        // 强制刷新布局后，读取内容区域的实际高度作为"自然高度"
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyWrapper.transform);
        naturalHeight = ((RectTransform)bodyWrapper.transform).rect.height;

        // 内容为空时（Step 2 测试阶段），用 defaultHeight 备用，保证动画可见
        if (naturalHeight < 1f)
            naturalHeight = defaultHeight;

        // 把 preferredHeight 锁到自然高度，后续动画在 naturalHeight ↔ 0 之间
        bodyWrapper.preferredHeight = naturalHeight;
    }

    // 切换展开/折叠状态
    public void Toggle()
    {
        isExpanded = !isExpanded;
        float target = isExpanded ? naturalHeight : 0f;

        // 同步更新箭头图标文字
        if (toggleIcon != null) toggleIcon.text = isExpanded ? "▼" : "▶";

        // 如果上一个动画还没结束，直接中断它，从当前高度开始新动画
        if (currentAnim != null) StopCoroutine(currentAnim);
        currentAnim = StartCoroutine(Animate(target));
    }

    IEnumerator Animate(float targetHeight)
    {
        float startHeight = bodyWrapper.preferredHeight;
        float elapsed = 0f;

        while (elapsed < animDuration)
        {
            elapsed += Time.deltaTime;
            // SmoothStep 让动画头尾有缓动（先加速后减速），比 Lerp 线性更自然
            float t = Mathf.SmoothStep(0f, 1f, elapsed / animDuration);
            bodyWrapper.preferredHeight = Mathf.Lerp(startHeight, targetHeight, t);
            yield return null;
        }

        // 动画结束后精确设到目标值，避免浮点误差
        bodyWrapper.preferredHeight = targetHeight;
        currentAnim = null;
    }
}

```

---

## MainMenuController.cs
路径：`Assets/Scripts/MainMenuController.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// メインメニュー（主界面）のコントローラー。
//   - タイトル表示
//   - ゲーム開始（ゲームシーンをロード）
//   - AIプロバイダー選択（本地Ollama / Claude / OpenAI / Gemini）
//   - 言語切替（中/日）
//   - マップシード（地图种子）：入力 / ランダム / おすすめ、右側にミニマップのプレビュー（MapSeed / TerrainGenerator）
//   - 終了
//
// UIは実行時に自動生成する（あとで自由に美術差し替え可能）。
//
// 【用法】
//   1. 新しいシーン「MainMenu」を作る。
//   2. 空物体に本スクリプトを付ける。
//   3. Build Settings に MainMenu と ゲームシーン の両方を登録。
//   4. gameSceneName に、あなたのゲームシーンの名前を入れる。
public class MainMenuController : MonoBehaviour
{
    [Header("ゲームシーン名（Build Settingsに登録した名前）")]
    public string gameSceneName = "GameScene"; // ←あなたのゲームシーン名に変更

    [Header("タイトル")]
    public string titleText = "亜空間サバイバル";
    public string subtitleText = "SUBSPACE SURVIVAL";

    // 色（世界観に合わせた深い紺＋青紫）
    private readonly Color BG = new Color(0.04f, 0.055f, 0.10f);
    private readonly Color ACCENT = new Color(0.31f, 0.66f, 1f);
    private readonly Color ACCENT2 = new Color(0.49f, 0.36f, 1f);
    private readonly Color TEXT = new Color(0.91f, 0.93f, 0.96f);
    private readonly Color SUB = new Color(0.6f, 0.65f, 0.75f);

    [Header("字体（内置字体不含中日文字，必须指定）")]
    public Font zhFont;   // 中文用：NotoSansSC-Regular.ttf
    public Font jaFont;   // 日文用：NotoSansJP-Regular.ttf

    private Text _providerLabel;
    private Text _langLabel;
    private GameObject _canvasGo;   // 当前UI根节点。切语言时销毁重建。

    // AIClientHub がまだ無い場合に備え、選択を覚えておく。
    private AIProvider _selectedProvider = AIProvider.LocalOllama;

    // —— 地图种子（マップシード）——
    private InputField _seedInput;
    private RawImage _seedPreview;
    private AspectRatioFitter _seedFit;
    private Text _seedInfo;
    private Texture2D _seedTex;
    private string _seedText;          // 切语言重建界面时保留
    private float _previewDelay = -1f; // 打字时等一会儿再刷新预览

    void Start()
    {
        // 既存の選択があれば引き継ぐ。
        if (AIClientHub.Instance != null) _selectedProvider = AIClientHub.Instance.provider;
        BuildUI();
    }

    void BuildUI()
    {
        // 重建前先销毁旧的UI，避免切语言时叠加出第二套界面。
        if (_canvasGo != null) Destroy(_canvasGo);

        // Canvas
        GameObject canvasGo = new GameObject("MainMenuCanvas");
        _canvasGo = canvasGo;
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasGo.AddComponent<GraphicRaycaster>();

        // 背景
        Image bg = NewImage(canvasGo.transform, "BG", BG);
        Stretch(bg.rectTransform);

        // 装飾の円（亜空間の渦イメージ）
        Image circle = NewImage(canvasGo.transform, "Circle", new Color(ACCENT2.r, ACCENT2.g, ACCENT2.b, 0.10f));
        SetRect(circle.rectTransform, new Vector2(0.62f, 0.55f), new Vector2(1.05f, 1.15f));

        // タイトル
        Text title = NewText(canvasGo.transform, "Title", titleText, 64, ACCENT, TextAnchor.MiddleLeft, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.1f, 0.72f), new Vector2(0.9f, 0.85f));
        // サブタイトル
        Text sub = NewText(canvasGo.transform, "Subtitle", subtitleText, 22, SUB, TextAnchor.MiddleLeft, FontStyle.Normal);
        SetRect(sub.rectTransform, new Vector2(0.105f, 0.66f), new Vector2(0.9f, 0.72f));

        // —— ボタン群 ——
        // 開始
        MakeButton(canvasGo.transform, "btn_start", GetLoc("btn_start", "ゲーム開始", "开始游戏"),
            new Vector2(0.1f, 0.50f), new Vector2(0.42f, 0.57f), ACCENT, OnStart);

        // AIプロバイダー選択（トグル式：押すたびに切り替え）
        _providerLabel = MakeButton(canvasGo.transform, "btn_provider", ProviderDisplay(),
            new Vector2(0.1f, 0.41f), new Vector2(0.42f, 0.48f), ACCENT2, OnCycleProvider);

        // 言語切替
        _langLabel = MakeButton(canvasGo.transform, "btn_lang", LangDisplay(),
            new Vector2(0.1f, 0.32f), new Vector2(0.42f, 0.39f), new Color(0.3f,0.35f,0.45f), OnToggleLang);

        // 終了
        MakeButton(canvasGo.transform, "btn_quit", GetLoc("btn_quit", "終了", "退出"),
            new Vector2(0.1f, 0.23f), new Vector2(0.42f, 0.30f), new Color(0.3f,0.2f,0.25f), OnQuit);

        // key設置の注意書き（クラウド選択時のみ意味がある）
        Text hint = NewText(canvasGo.transform, "Hint",
            GetLoc("menu_hint",
                "クラウドAIを使う場合は、各自のAPIキーが必要です。",
                "使用云端AI需要各自的API key。"),
            15, SUB, TextAnchor.LowerLeft, FontStyle.Normal);
        SetRect(hint.rectTransform, new Vector2(0.1f, 0.05f), new Vector2(0.9f, 0.12f));

        // 地图种子（右侧）
        BuildSeedPanel(canvasGo.transform);
    }

    // ============ 地图种子（マップシード）============
    // 同じシード → 同じ地形（湖・沼・木・石・鉱石の配置）。ゲーム開始時に MapSeed.Set() で保存し、ゲームシーンの TerrainSystem が読む。

    void BuildSeedPanel(Transform root)
    {
        if (string.IsNullOrEmpty(_seedText)) _seedText = MapSeed.NewRandom(); // 毎回新しいランダムシードから

        Image panel = NewImage(root, "SeedPanel", new Color(0.07f, 0.09f, 0.15f, 0.88f));
        SetRect(panel.rectTransform, new Vector2(0.50f, 0.16f), new Vector2(0.92f, 0.64f));
        Transform p = panel.transform;

        Text title = NewText(p, "SeedTitle", GetLoc("seed_title", "マップシード", "地图种子"), 22, ACCENT, TextAnchor.MiddleLeft, FontStyle.Bold);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.87f), new Vector2(0.95f, 0.97f));

        // 入力欄 + ランダム
        _seedInput = MakeInput(p, _seedText, new Vector2(0.05f, 0.72f), new Vector2(0.68f, 0.84f));
        _seedInput.onValueChanged.AddListener(v => { _seedText = v; _previewDelay = 0.3f; });
        Text rnd = MakeButton(p, "btn_seed_random", GetLoc("seed_random", "ランダム", "随机"),
            new Vector2(0.70f, 0.72f), new Vector2(0.95f, 0.84f), ACCENT2, () => SetSeed(MapSeed.NewRandom()));
        rnd.fontSize = 18;

        // おすすめ / 前回のシード
        string last = MapSeed.Last;
        bool hasLast = !string.IsNullOrEmpty(last);
        int n = 4;
        string[] chips = new string[n];
        string[] labels = new string[n];
        int k = 0;
        if (hasLast) { chips[k] = last; labels[k] = GetLoc("seed_last", "前回", "上次"); k++; }
        for (int i = 0; k < n && i < MapSeed.Presets.Length; i++) { chips[k] = MapSeed.Presets[i]; labels[k] = MapSeed.Presets[i]; k++; }
        float x0 = 0.05f, w = 0.90f / n;
        for (int i = 0; i < k; i++)
        {
            string seed = chips[i];
            Color c = hasLast && i == 0 ? new Color(0.35f, 0.3f, 0.5f) : new Color(0.22f, 0.27f, 0.38f);
            Text chip = MakeButton(p, "btn_seed_" + i, labels[i], new Vector2(x0 + i * w + 0.006f, 0.60f), new Vector2(x0 + (i + 1) * w - 0.006f, 0.69f), c, () => SetSeed(seed));
            chip.fontSize = 14;
        }

        // ミニマップ（1 マス = 1 ピクセル）
        Image frame = NewImage(p, "PreviewFrame", new Color(1f, 1f, 1f, 0.10f));
        SetRect(frame.rectTransform, new Vector2(0.05f, 0.16f), new Vector2(0.95f, 0.57f));
        GameObject pv = new GameObject("Preview");
        pv.transform.SetParent(frame.transform, false);
        _seedPreview = pv.AddComponent<RawImage>();
        _seedPreview.raycastTarget = false;
        RectTransform prt = _seedPreview.rectTransform;
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = new Vector2(3f, 3f); prt.offsetMax = new Vector2(-3f, -3f);
        _seedFit = pv.AddComponent<AspectRatioFitter>();
        _seedFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        _seedFit.aspectRatio = 72f / 33f;

        _seedInfo = NewText(p, "SeedInfo", "", 14, SUB, TextAnchor.MiddleLeft, FontStyle.Normal);
        SetRect(_seedInfo.rectTransform, new Vector2(0.05f, 0.02f), new Vector2(0.95f, 0.15f));

        RefreshSeedPreview();
    }

    InputField MakeInput(Transform parent, string value, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject("SeedInput");
        go.transform.SetParent(parent, false);
        Image bg = go.AddComponent<Image>();
        bg.color = new Color(0.02f, 0.03f, 0.06f, 0.95f);
        SetRect(bg.rectTransform, anchorMin, anchorMax);
        InputField f = go.AddComponent<InputField>();

        Text txt = NewText(go.transform, "Text", "", 20, TEXT, TextAnchor.MiddleLeft, FontStyle.Normal);
        txt.supportRichText = false;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap; // 入力欄の文字は InputField が自分でスクロールさせる
        Stretch(txt.rectTransform);
        txt.rectTransform.offsetMin = new Vector2(10f, 2f); txt.rectTransform.offsetMax = new Vector2(-10f, -2f);

        Text ph = NewText(go.transform, "Placeholder", GetLoc("seed_placeholder", "シードを入力（空欄＝ランダム）", "输入种子（留空 = 随机）"), 16, SUB, TextAnchor.MiddleLeft, FontStyle.Italic);
        Stretch(ph.rectTransform);
        ph.rectTransform.offsetMin = new Vector2(10f, 2f); ph.rectTransform.offsetMax = new Vector2(-10f, -2f);

        f.targetGraphic = bg;
        f.textComponent = txt;
        f.placeholder = ph;
        f.lineType = InputField.LineType.SingleLine;
        f.characterLimit = 32;
        f.text = value;
        return f;
    }

    void SetSeed(string seed)
    {
        _seedText = seed;
        if (_seedInput != null) _seedInput.text = seed; // onValueChanged でもう一度予約されるが、すぐ描き直しておく
        RefreshSeedPreview();
    }

    void Update()
    {
        if (_previewDelay < 0f) return;
        _previewDelay -= Time.unscaledDeltaTime;
        if (_previewDelay <= 0f) { _previewDelay = -1f; RefreshSeedPreview(); }
    }

    void RefreshSeedPreview()
    {
        if (_seedPreview == null || _seedInfo == null) return;
        try
        {
            string seed = MapSeed.Normalize(_seedText);
            if (string.IsNullOrEmpty(seed))
            {
                _seedPreview.enabled = false;
                _seedInfo.text = GetLoc("seed_empty", "空欄のまま始めるとランダムなマップになる。", "留空开始 = 随机地图。");
                return;
            }
            TerrainMap map = MapSeed.Preview(seed);
            _seedTex = TerrainArt.Preview(map, _seedTex);
            _seedPreview.texture = _seedTex;
            _seedPreview.enabled = true;
            if (_seedFit != null) _seedFit.aspectRatio = map.width / (float)Mathf.Max(1, map.height);
            _seedInfo.text = TerrainArt.Summary(map, IsJp);
        }
        catch (System.Exception e) { Debug.LogWarning("[MainMenu] シードのプレビューに失敗：" + e.Message); }
    }

    bool IsJp => LocalizationManager.Instance != null && LocalizationManager.Instance.current == Language.Japanese;

    // ============ ボタンのアクション ============

    void OnStart()
    {
        // 選んだ provider を Hub に反映（Hubは DontDestroyOnLoad なのでゲームへ引き継がれる）。
        if (AIClientHub.Instance != null)
            AIClientHub.Instance.SetProvider(_selectedProvider);

        // マップシードを保存（空欄ならランダム）→ ゲームシーンの TerrainSystem がこれで地形を作る
        MapSeed.Set(_seedInput != null ? _seedInput.text : _seedText);

        if (string.IsNullOrEmpty(gameSceneName))
        { Debug.LogError("[MainMenu] gameSceneName が未設定"); return; }
        SceneManager.LoadScene(gameSceneName);
    }

    void OnCycleProvider()
    {
        // 4つを順番に切り替え。
        _selectedProvider = (AIProvider)(((int)_selectedProvider + 1) % 4);
        if (AIClientHub.Instance != null) AIClientHub.Instance.SetProvider(_selectedProvider);
        if (_providerLabel != null) _providerLabel.text = ProviderDisplay();
    }

    void OnToggleLang()
    {
        if (LocalizationManager.Instance != null) LocalizationManager.Instance.Toggle();
        // UIを丸ごと作り直す：字体も文言も新しい言語に切り替わる。
        // （ラベルだけ差し替えると、タイトルや他のボタンが古い言語のまま残る）
        BuildUI();
    }

    void OnQuit()
    {
        Debug.Log("[MainMenu] 終了");
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ============ 表示文字列 ============

    string ProviderDisplay()
    {
        string name;
        switch (_selectedProvider)
        {
            case AIProvider.Claude: name = "Claude"; break;
            case AIProvider.OpenAI: name = "ChatGPT"; break;
            case AIProvider.Gemini: name = "Gemini"; break;
            default:                name = GetLoc("provider_local", "ローカル", "本地"); break;
        }
        string prefix = GetLoc("provider_prefix", "AI：", "AI：");
        return prefix + name;
    }

    string LangDisplay()
    {
        // 「押すと切り替わる先」を表示。
        bool isJp = LocalizationManager.Instance != null
                    && LocalizationManager.Instance.current == Language.Japanese;
        return isJp ? "言語：日本語 / 中文" : "语言：中文 / 日本語";
    }

    // ローカライズ取得（LocalizationManager にキーがあればそれを、無ければ引数のフォールバックを使う）。
    string GetLoc(string key, string ja, string zh)
    {
        if (LocalizationManager.Instance != null)
        {
            string v = LocalizationManager.Instance.Get(key);
            if (v != key) return v; // 見つかった
        }
        bool isJp = LocalizationManager.Instance != null
                    && LocalizationManager.Instance.current == Language.Japanese;
        return isJp ? ja : zh;
    }

    // ============ UI生成ヘルパー ============

    Text MakeButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Color color, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name);
        go.transform.parent = parent;
        Image img = go.AddComponent<Image>();
        img.color = new Color(color.r, color.g, color.b, 0.9f);
        SetRect(img.rectTransform, anchorMin, anchorMax);

        Button btn = go.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        Text txt = NewText(go.transform, "Label", label, 26, TEXT, TextAnchor.MiddleCenter, FontStyle.Bold);
        Stretch(txt.rectTransform);
        return txt;
    }

    Image NewImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.parent = parent;
        Image img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    // 按当前语言取字体：日文用 jaFont，中文用 zhFont。
    // 两种字体的汉字字形不同（如「间」/「間」），分开才正确。
    // 没在 Inspector 指定时退回内置字体（只能显示英文，用于兜底提醒）。
    Font CurrentFont()
    {
        bool isJp = LocalizationManager.Instance != null
                    && LocalizationManager.Instance.current == Language.Japanese;
        Font f = isJp ? jaFont : zhFont;
        if (f == null) f = zhFont != null ? zhFont : jaFont;   // 只配了一个就都用它
        if (f == null)
        {
            Debug.LogWarning("[MainMenu] 未指定 zhFont/jaFont，中日文字将无法显示。");
            f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        return f;
    }

    Text NewText(Transform parent, string name, string content, int size, Color color, TextAnchor anchor, FontStyle style)
    {
        GameObject go = new GameObject(name);
        go.transform.parent = parent;
        Text t = go.AddComponent<Text>();
        t.font = CurrentFont();
        t.text = content;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.fontStyle = style;
        // 【重要】溢出模式必须设为 Overflow。
        // legacy Text 默认 verticalOverflow=Truncate：只要一行文字的行高
        // 超过框的高度，Unity 就把整行【完全不画出来】（不是裁一半）。
        // 本界面标题字号64、框高只有52，默认设置下会一个字都看不见。
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }
    void SetRect(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min; r.anchorMax = max;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }
}

```

---

## AIStatusIndicator.cs
路径：`Assets/Scripts/AIStatusIndicator.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;

// AI 状态インジケーター：画面隅に、現在の AI 状態を小さく表示する。
//   - 今どちらを使っているか（ローカル Ollama / クラウド Claude）
//   - クラウドの API key が読み込めているか
//
// 打包後は Unity の Console が見えないため、この表示で
// 「key が読めているか」「今どちらを使っているか」を目で確認できる。
//
// 【用法】場面に空物体を作り、本スクリプトを付けるだけ。UIは実行時に自動生成。
public class AIStatusIndicator : MonoBehaviour
{
    [Header("表示設定")]
    public bool showIndicator = true;   // 表示するか（発表本番で隠したい時は false）
    public int fontSize = 18;

    private Text _text;

    void Start()
    {
        // 右下角改成 NPC 任务栏（NpcTaskPanel），这里不再显示；AI 状态看 F9 的 AI 调度面板。
        // BuildUI();
    }

    void Update()
    {
        if (_text == null) return;
        _text.enabled = showIndicator;
        if (!showIndicator) return;

        _text.text = BuildStatusString();
    }

    string BuildStatusString()
    {
        if (AIClientHub.Instance == null) return "AI: 未初期化";

        AIProvider p = AIClientHub.Instance.provider;
        string mode = AIClientHub.Instance.CurrentProviderName();

        // ローカルは key 不要。
        if (p == AIProvider.LocalOllama)
            return $"AI: {mode}";

        // クラウド各社の key 状態を見る。
        bool hasKey = false;
        bool clientExists = true;
        switch (p)
        {
            case AIProvider.Claude:
                clientExists = ClaudeAIClient.Instance != null;
                hasKey = clientExists && ClaudeAIClient.Instance.HasApiKey;
                break;
            case AIProvider.OpenAI:
                clientExists = OpenAIClient.Instance != null;
                hasKey = clientExists && OpenAIClient.Instance.HasApiKey;
                break;
            case AIProvider.Gemini:
                clientExists = GeminiAIClient.Instance != null;
                hasKey = clientExists && GeminiAIClient.Instance.HasApiKey;
                break;
        }

        string keyState = !clientExists ? "クライアント無し"
                        : hasKey ? "APIキー：読込OK"
                        : "APIキー：未検出";

        return $"AI: {mode}   |   {keyState}";
    }

    void BuildUI()
    {
        GameObject canvasGo = new GameObject("AIStatusCanvas");
        canvasGo.transform.parent = transform;
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

        GameObject txtGo = new GameObject("AIStatusText");
        txtGo.transform.parent = canvasGo.transform;
        _text = txtGo.AddComponent<Text>();
        _text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _text.fontSize = fontSize;
        _text.alignment = TextAnchor.LowerRight;
        _text.color = new Color(0.6f, 0.7f, 0.85f, 0.9f);
        _text.raycastTarget = false;

        // 右下に配置。
        RectTransform r = _text.rectTransform;
        r.anchorMin = new Vector2(0.5f, 0f);
        r.anchorMax = new Vector2(1f, 0.05f);
        r.offsetMin = new Vector2(0, 6);
        r.offsetMax = new Vector2(-12, 30);
    }
}

```

---

## LocalizedText.cs
路径：`Assets/Scripts/LocalizedText.cs`

```csharp
using UnityEngine;
using TMPro;

// 通用本地化文本组件：挂在任何需要跟随语言切换的 UI 文本上。
// 用法：把这个脚本挂到带 TMP_Text 的 UI 物体上，在 Inspector 填一个 key（如 "tab_chat"），
// 它会自动在游戏开始时、以及每次语言切换时，把文本设成对应语言的翻译。
// 省去给每个 UI 手写监听的麻烦。
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [Tooltip("翻译表里的 key，如 tab_chat / tab_event / btn_close")]
    public string key;

    private TMP_Text _text;

    void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    void OnEnable()
    {
        // 订阅语言切换事件，切换时自动刷新。
        LocalizationManager.OnLanguageChanged += Refresh;
        Refresh(); // 启用时先刷一次（保证初始语言正确）
    }

    void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= Refresh;
    }

    // 按当前语言刷新文本。外部代码动态挂载时可手动调用一次。
    public void Refresh()
    {
        if (_text == null || string.IsNullOrEmpty(key)) return;
        if (LocalizationManager.Instance == null) return;
        _text.text = LocalizationManager.Instance.Get(key);
    }
}

```

