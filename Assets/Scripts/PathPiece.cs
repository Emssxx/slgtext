using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// 能沿路径拉长的建造物：倒刺圈、水管（设计部提示单「建造物素材导入 · 可无限延长的建造物」）。
//   · 每一小格是一座单独的建造物（占地 1×1）。在蓝图规划（BPLAN）里拖一下就放一排，Shift 拖放一圈；
//     每格单独占用，中途碰到障碍的格子放不下（跳过）。
//   · 外观由这一格和上下左右相邻的同类格子一起决定（自动拼接）：
//       倒刺圈：横着连在一起的一排，由最左边那格统一画——沿直线每 0.65 单位摆一圈螺旋（单元宽 0.75，相邻交叠 0.1），
//               最后不满一圈的部分用 Tiled 裁掉，不压缩；竖着的一排每格摆一圈。
//       水管：每格一节，自动挑接口——直管（横 / 竖）、拐弯 L、三通 T、十字。直管用 Tiled 平铺，接口图盖在直管上面。
//   · 一律是「重复」不是「拉伸」：拖得再长，每一段都是原比例。
//   · 还没建好（蓝图 / 施工中）半透明，建好后不透明。
// 由 NewBuildings 生成的模板自带这个组件，不用改场景。
// ============================================================================
public class PathPiece : MonoBehaviour
{
    public enum Kind { Barbed, Pipe }
    public Kind kind;

    const string Art = "BuildingArt/";
    const float CoilStep = 0.65f;        // 倒刺圈：每隔多远摆一圈（单元宽 0.75 − 交叠 0.1）
    const float PipeWidth = 0.2f;        // 水管管径

    // 每种东西：格子 → 那一格的组件（找邻居用）
    static readonly Dictionary<Kind, Dictionary<Vector2Int, PathPiece>> _map = new Dictionary<Kind, Dictionary<Vector2Int, PathPiece>>();
    static readonly HashSet<Kind> _dirty = new HashSet<Kind>();   // 哪种东西要重新拼一遍外观
    static Sprite _coil, _straight, _cross, _l, _t;

    Vector2Int _cell;
    bool _registered;
    bool _built;                          // 建好了没有（没建好 = 半透明）
    Transform _art;                       // 外观都挂在这下面，重拼时整个删掉重建

    public Vector2Int Cell => _cell;
    public bool Built => _built;

    static Dictionary<Vector2Int, PathPiece> Map(Kind k)
    {
        if (!_map.TryGetValue(k, out Dictionary<Vector2Int, PathPiece> m)) { m = new Dictionary<Vector2Int, PathPiece>(); _map[k] = m; }
        return m;
    }

    void Start()
    {
        // 自己在哪一格：放置时 BuildManager 挂的 BuildingFootprint 记着；没有就按位置算
        BuildingFootprint fp = GetComponent<BuildingFootprint>();
        GridManager g = GridManager.Instance;
        if (fp != null) _cell = fp.origin;
        else if (g != null) _cell = g.WorldToCell(transform.position);
        Map(kind)[_cell] = this;
        _registered = true;
        if (kind == Kind.Pipe)
        {
            // 水管贴地：整节当一个整体放在顺序 0（地砖 -1 之上、人 / 建筑 1 之下），永远在脚下
            UnityEngine.Rendering.SortingGroup sg = GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (sg == null) sg = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            sg.sortingOrder = 0;
        }
        _dirty.Add(kind);                 // 自己和邻居都要重拼
    }

    void OnDestroy()
    {
        if (!_registered) return;
        Dictionary<Vector2Int, PathPiece> m = Map(kind);
        if (m.TryGetValue(_cell, out PathPiece p) && p == this) m.Remove(_cell);
        _dirty.Add(kind);                 // 少了一格：邻居重拼
    }

    // 施工完成（BuildManager.FinishConstruction 发的消息）
    void OnBuildComplete()
    {
        _built = true;
        _dirty.Add(kind);
    }

    // 一帧最多重拼一次：谁先跑到这里谁来拼这一种的全部格子
    void LateUpdate()
    {
        if (!_dirty.Contains(kind)) return;
        _dirty.Remove(kind);
        RebuildAll(kind);
    }

    static void RebuildAll(Kind k)
    {
        LoadArt();
        foreach (PathPiece p in Map(k).Values) if (p != null) p.Rebuild();
    }

    static void LoadArt()
    {
        if (_coil != null) return;
        _coil = Resources.Load<Sprite>(Art + "BarbedCoil");
        _straight = Resources.Load<Sprite>(Art + "Pipe/Pipe_Straight");
        _cross = Resources.Load<Sprite>(Art + "Pipe/Pipe_Cross");
        _l = Resources.Load<Sprite>(Art + "Pipe/Pipe_L");
        _t = Resources.Load<Sprite>(Art + "Pipe/Pipe_T");
    }

    bool Has(int dx, int dy) => Map(kind).TryGetValue(new Vector2Int(_cell.x + dx, _cell.y + dy), out PathPiece p) && p != null;

    static float Cs => GridManager.Instance != null ? GridManager.Instance.cellSize : 1f / 3f;

    // 重拼这一格的外观
    void Rebuild()
    {
        if (_art != null) Destroy(_art.gameObject);
        _art = new GameObject("Art").transform;
        _art.SetParent(transform, false);
        if (kind == Kind.Barbed) BuildCoil();
        else BuildPipe();
    }

    // ---------------- 倒刺圈 ----------------
    void BuildCoil()
    {
        if (_coil == null) return;
        float cs = Cs;
        bool l = Has(-1, 0), r = Has(1, 0);
        if (l) return;                                       // 横排里不是最左边那格：由最左边那格画
        if (r)
        {
            // 横排的头：数一数往右连着几格，整排一起画
            int n = 1;
            bool allBuilt = _built;
            Dictionary<Vector2Int, PathPiece> m = Map(kind);
            while (m.TryGetValue(new Vector2Int(_cell.x + n, _cell.y), out PathPiece p) && p != null) { allBuilt &= p.Built; n++; }
            float len = n * cs;                              // 整排多长
            float left = -cs * 0.5f;                         // 从这一格的左边开始
            float unit = _coil.bounds.size.x;                // 一圈多宽（0.75）
            float bottom = -cs * 0.5f;                       // 螺旋的底 = 格子下沿
            float alpha = allBuilt ? 1f : 0.5f;
            float end = left + len;
            float x = left;
            for (int i = 0; i < 500; i++)
            {
                float w = Mathf.Min(unit, end - x);          // 最后一圈放不下整圈：只显示 w 那么宽（裁掉，不压缩）
                if (w <= 0.02f) break;
                AddCoil(new Vector3(x + w * 0.5f, bottom, 0f), w, alpha, i);
                if (x + unit >= end - 0.001f) break;         // 已经铺到头了
                x += CoilStep;                               // 下一圈：和这一圈交叠 0.1
            }
            return;
        }
        // 单独一格，或竖着的一排：每格一圈，居中
        AddCoil(new Vector3(0f, -cs * 0.5f, 0f), _coil.bounds.size.x, _built ? 1f : 0.5f, 0);
    }

    void AddCoil(Vector3 local, float width, float alpha, int i)
    {
        GameObject go = new GameObject("Coil" + i);
        go.transform.SetParent(_art, false);
        go.transform.localPosition = local;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _coil;
        float full = _coil.bounds.size.x;
        if (width < full - 0.001f)
        {
            sr.drawMode = SpriteDrawMode.Tiled;              // 裁：只显示前面 width 那么宽，不压缩
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(width, _coil.bounds.size.y);
        }
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.sortingOrder = 0;
    }

    // ---------------- 水管 ----------------
    void BuildPipe()
    {
        if (_straight == null) return;
        float cs = Cs;
        bool u = Has(0, 1), d = Has(0, -1), l = Has(-1, 0), r = Has(1, 0);
        int count = (u ? 1 : 0) + (d ? 1 : 0) + (l ? 1 : 0) + (r ? 1 : 0);
        float alpha = _built ? 1f : 0.5f;

        // 直管：没拐弯也没分叉（0～2 个邻居且在一条线上）
        bool horizontal = l || r || (!u && !d);
        bool straight = count <= 1 || (count == 2 && ((l && r) || (u && d)));
        if (straight)
        {
            SpriteRenderer sr = AddPipe(_straight, 0, alpha, horizontal ? 0f : 90f);
            sr.drawMode = SpriteDrawMode.Tiled;              // 平铺：一格一节，连起来任意长
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(cs, PipeWidth);
            return;
        }
        // 接口图下面垫一小段直管，免得接口和相邻直管之间有缝
        if (count == 4) { AddPipe(_cross, 1, alpha, 0f); return; }
        if (count == 3)
        {
            // T 原图开口：上、下、右（缺左）
            float rot = !l ? 0f : !d ? 90f : !r ? 180f : 270f;
            AddPipe(_t, 1, alpha, rot);
            return;
        }
        // 拐弯 L 原图开口：上、右
        float lr = (u && r) ? 0f : (u && l) ? 90f : (l && d) ? 180f : 270f;
        AddPipe(_l, 1, alpha, lr);
    }

    SpriteRenderer AddPipe(Sprite s, int order, float alpha, float rotZ)
    {
        GameObject go = new GameObject(s != null ? s.name : "Pipe");
        go.transform.SetParent(_art, false);
        go.transform.localEulerAngles = new Vector3(0f, 0f, rotZ);   // 逆时针转：90° 时 上→左、右→上
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.sortingOrder = order;                             // 接口盖在直管上面
        return sr;
    }
}
