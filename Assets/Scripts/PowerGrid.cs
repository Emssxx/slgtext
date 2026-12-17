using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// 电力系统（纯规则）——参考 RimWorld / 缺氧 / 冰汽时代这类建造生存游戏的通用做法：
//   · 发电机只发电不存电；电存在「电池」里：AI 终端机自带一块小电池，另外可以建「蓄电池」。
//   · 每回合按这个顺序结算（每张电网各算各的）：
//       1. 电池自放电（每回合漏掉 SelfDischarge）
//       2. 可用电力 = 本回合发电 + 电池里的电
//       3. 设备按优先级依次供电：加温器 / 降温器（保命）先，水源净化器后；
//          电不够时从优先级低的开始断电（拉闸限电），而不是全网一起停。
//       4. 发电有剩：充进电池（充电效率 ChargeEfficiency，有损耗；电池满了多的就浪费）
//          发电不够：差额从电池里放出来。
//   · 设备耗电：
//       加温器 / 降温器：按档位查表 ClimateLevelPower（档位越高越费电，3 档比 1 档贵 4.5 倍——开高档是"烧钱"）。
//       水源净化器：只在真正干活时用电，按这一回合实际净化的雨水量算（没雨水 = 待机不耗电）。
//   · 电线：不是建筑，是"连线"——在建造模式里选「电线」，先点一个节点、再点另一个节点就连上（再连一次就拆掉）。
//     连在一起的节点组成一张电网；没连线的设备拿不到电。
// 数值全部集中在下面的静态字段里，方便以后调平衡。
// ============================================================================
public static class PowerGrid
{
    // —— 电池 ——
    public static float TerminalCapacity = 10f;    // AI 终端机自带的小电池
    public static float BatteryCapacity = 50f;     // 一座蓄电池能存多少电
    public static float ChargeEfficiency = 0.8f;   // 充电效率：充 1 电只存进 0.8
    public static float SelfDischarge = 0.01f;     // 电池每回合自放电比例（1%）

    // —— 设备 ——
    public static float[] ClimateLevelPower = { 0f, 1f, 2.5f, 4.5f }; // 加温器 / 降温器 0~3 档每回合耗电
    public static float PurifierPowerPerLevel = 1f; // 净化器满负荷时每档每回合耗电（实际按处理量折算）
    public static float DegreesPerLevel = 5f;      // 加温器 / 降温器每档改变多少度
    public static float Radius = 5f;               // 加温器 / 降温器的作用半径（世界单位 = 细分前的大格；显示给玩家时换算成小格，见 RadiusCells）
    public static int MaxLevel = 3;                // 最高档位
    // —— 电线 / 电线杆（12-16 供电规则改动）——
    //   电线只连三种东西：发电机（含终端机自带的小风机）、蓄电池（含终端机自带的小电池）、电线杆。
    //   用电设备（机炮、加温器、降温器、净化器……）不拉线：占地中心落在某根通电电线杆的供电范围里就有电。
    public static int MaxLinkCells = 8;            // 一根电线最长几小格（12-16：8 小格）
    public static float MaxLinkLength => MaxLinkCells * CellSize;   // 换算成世界单位
    public static int PoleRangeCells = 7;          // 电线杆供电范围：以杆为中心的正方形边长（小格，奇数；可调 5～9）
    public static int PoleMaxLinks = 4;            // 每根电线杆最多接几根线
    public static float PoleMaxHp = 100f;          // 电线杆耐久（可调 60～150）
    // —— 有电就开的设备的耗电（每回合；demo 先不考虑消费，全是 0。以后填正数就会参与供电结算）——
    public static float TurretPower = 0f;          // 机炮（方案卡初稿：待机 0.5 / 开火 2）
    public static float LampPower = 0f;            // 三脚灯（初稿：亮着 0.5）
    public static float LaptopPower = 0f;          // 便携电脑（初稿：0.2）
    public static int PoleRangeHalf =>Mathf.Max(0, (PoleRangeCells - 1) / 2);   // 往外几小格（7×7 → 3）

    // 换算成小格数（给玩家看的"半径 X 格"）
    public static int RadiusCells => Mathf.RoundToInt(Radius / CellSize);
    static float CellSize => GridManager.Instance != null && GridManager.Instance.cellSize > 0f ? GridManager.Instance.cellSize : 1f;

    class Link
    {
        public PowerNode a, b;
        public LineRenderer line;
    }

    public class Network
    {
        public int id;
        public readonly List<PowerNode> nodes = new List<PowerNode>();
        public float Stored, Capacity;     // 电池里的电 / 电池总容量
        public float Produced;             // 本回合发电
        public float Demand;               // 本回合设备想用的电
        public float Consumed;             // 本回合设备实际用掉的电
        public float Charged, Wasted;      // 充进电池的 / 电池满了浪费掉的
        public int Shed;                   // 本回合因为电不够被断电的设备数
        public int Generators, Batteries;
        public float Net => Produced - Consumed; // 发电 - 用电（正数 = 有富余）
    }

    static readonly List<Link> _links = new List<Link>();
    static readonly List<Network> _networks = new List<Network>();
    static Material _lineMat;
    static bool _dirty = true;

    public static IReadOnlyList<Network> Networks { get { Rebuild(); return _networks; } }

    // ============ 每回合结算 ============

    // windPower：这一回合每台发电机发多少电（由天气决定）。
    public static void Tick(float windPower)
    {
        EnsureTerminalNode();
        _dirty = true;   // 电池电量变了，「哪根杆通着电」可能也变了 → 每回合重新分一次设备归哪张电网
        Rebuild();
        int rawLeft = WaterWorks.RawTotal; // 净化器按收集器里还剩多少雨水来安排工作量（所有电网共用水管）

        foreach (Network n in _networks)
        {
            n.Produced = n.Demand = n.Consumed = n.Charged = n.Wasted = 0f;
            n.Shed = 0;

            // 1. 自放电
            foreach (PowerNode s in n.nodes)
                if (s.IsStorage && s.IsBuilt) s.charge = Mathf.Max(0f, s.charge * (1f - SelfDischarge));

            // 2. 发电
            foreach (PowerNode g in n.nodes)
                if (g.IsGenerator && g.IsBuilt) n.Produced += windPower;
            float available = n.Produced + StoredIn(n);

            // 3. 按优先级供电
            List<PowerNode> devices = new List<PowerNode>();
            bool live = HasPower(n);   // 这张电网有没有电（有建好的发电机，或电池里还有电）
            foreach (PowerNode d in n.nodes)
            {
                if (!d.IsConsumer) continue;   // 只看用电设备（发电机 / 电池 / 电线杆跳过）
                d.powered = false;
                d.workAmount = 0;
                if (d.IsAlwaysOn && DemandOf(d) <= 0f) { d.powered = d.IsBuilt && live; continue; }   // 机炮 / 灯 / 电脑：不耗电时，电网有电就算有电
                if (d.IsBuilt && (d.IsAlwaysOn || d.level > 0)) devices.Add(d);   // 要耗电的：排队按优先级分电
            }
            devices.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.level.CompareTo(b.level));
            foreach (PowerNode d in devices)
            {
                float need;
                int work = 0;
                if (d.kind == PowerNodeKind.Purifier)
                {
                    work = Mathf.Min(d.level * WaterWorks.PurifyPerLevel, rawLeft);
                    if (work <= 0) continue; // 没雨水：待机
                    need = PurifierPower(work);
                }
                else need = DemandOf(d);
                if (need <= 0f) continue;

                n.Demand += need;
                if (available + 0.0001f < need) { n.Shed++; continue; } // 电不够：这台断电
                available -= need;
                n.Consumed += need;
                d.powered = true;
                d.workAmount = work;
                rawLeft -= work;
            }

            // 4. 富余充电 / 不足放电
            float net = n.Produced - n.Consumed;
            if (net >= 0f) Charge(n, net);
            else Draw(n, -net);
            n.Stored = StoredIn(n);
        }
        _dirty = true;   // 电池可能刚好放空了：下一帧重新算一次电线杆 / 机炮有没有电
        RefreshLines();
    }

    // 这张电网有没有电：有建好的发电机（终端机自带的小风机也算），或者电池里还有电。
    static bool HasPower(Network n)
    {
        if (n == null) return false;
        foreach (PowerNode g in n.nodes)
        {
            if (g == null) continue;
            if (g.IsGenerator && g.IsBuilt) return true;           // 有发电机
            if (g.IsStorage && g.charge > 0.01f) return true;      // 电池里有电
        }
        return false;
    }

    // ============ 电线杆的供电范围（12-16）============

    // 用电设备的「占地中心」（世界坐标）：多格建筑按占地算，没有占地信息就用物体位置。
    public static Vector3 CenterOf(PowerNode n)
    {
        if (n.hasPowerCenter) return n.powerCenter;   // 电脑：按桌子的占地中心
        BuildingFootprint fp = n.GetComponent<BuildingFootprint>();
        if (fp != null && GridManager.Instance != null) return GridManager.Instance.AreaCenter(fp.origin, fp.size);
        return n.transform.position;
    }

    // 某个点在不在这根杆的供电范围里（以杆所在小格为中心、边长 PoleRangeCells 小格的正方形）。
    public static bool PoleCovers(Vector3 polePos, Vector3 pos)
    {
        float half = (PoleRangeHalf + 0.5f) * CellSize + 0.001f;   // 中心到正方形边的距离（多给一点点，压线也算）
        return Mathf.Abs(pos.x - polePos.x) <= half && Mathf.Abs(pos.y - polePos.y) <= half;
    }

    // 某个位置从哪根杆取电：罩着它的杆里，离它最近、并且通着电的那根；
    // 罩着它的杆都没电 → 返回最近的那根（这时 hasPower = false）；没有杆罩着 → null。
    public static PowerNode FeederAt(Vector3 pos, out bool hasPower)
    {
        Rebuild();                              // 先把电网分好
        return FindFeeder(pos, out hasPower);
    }

    // 真正找杆的地方（Rebuild 里面也用，所以这里不再调 Rebuild，免得绕圈）。
    static PowerNode FindFeeder(Vector3 pos, out bool hasPower)
    {
        PowerNode bestLive = null, bestAny = null;
        float dLive = float.MaxValue, dAny = float.MaxValue;
        foreach (PowerNode p in PowerNode.All)
        {
            if (p == null || p.kind != PowerNodeKind.Pole || !p.IsBuilt) continue;   // 只有建好的电线杆供电
            if (!PoleCovers(p.transform.position, pos)) continue;
            float d = (p.transform.position - pos).sqrMagnitude;
            if (d < dAny) { dAny = d; bestAny = p; }
            if (HasPower(p.network) && d < dLive) { dLive = d; bestLive = p; }
        }
        hasPower = bestLive != null;
        return bestLive != null ? bestLive : bestAny;
    }

    // 每帧最多重算一次（PowerNode.Update 调）：有改动（放杆、拆杆、接线、建成……）时立刻更新有电 / 没电。
    static int _lastRefreshFrame = -1;
    public static void Refresh()
    {
        if (Time.frameCount == _lastRefreshFrame) return;
        _lastRefreshFrame = Time.frameCount;
        if (Rebuild()) RefreshLines();
    }

    // 点用电设备想接线时的提示（中日文走 LocalizationManager）。
    public static string NotWiredMessage(PowerNode n)
    {
        string name = n != null ? n.DisplayName : "";
        return LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat("power_wire_consumer", name)
                                                    : name + " 不用接线，放在电线杆旁边就有电。";
    }

    // 加温器 / 降温器在某个档位每回合耗多少电。
    public static float DemandOf(PowerNode d)
    {
        if (d != null && d.IsAlwaysOn)   // 有电就开的设备：按上面的参数（demo 都是 0）
            return d.kind == PowerNodeKind.Turret ? TurretPower : d.kind == PowerNodeKind.Lamp ? LampPower : LaptopPower;
        if (d == null || !d.IsDevice || d.level <= 0) return 0f;
        if (d.kind == PowerNodeKind.Purifier) return d.level * PurifierPowerPerLevel;
        return ClimateLevelPower[Mathf.Clamp(d.level, 0, ClimateLevelPower.Length - 1)];
    }

    // 净化 work 份雨水要多少电（满负荷 = 每档 PurifyPerLevel 份 / PurifierPowerPerLevel 电）。
    public static float PurifierPower(int work)
    {
        return WaterWorks.PurifyPerLevel > 0 ? work * PurifierPowerPerLevel / WaterWorks.PurifyPerLevel : 0f;
    }

    public static float CapacityOf(PowerNode n)
    {
        if (n == null || !n.IsBuilt) return 0f;
        if (n.kind == PowerNodeKind.Terminal) return TerminalCapacity;
        if (n.kind == PowerNodeKind.Battery) return BatteryCapacity;
        return 0f;
    }

    static float StoredIn(Network n)
    {
        float s = 0f;
        foreach (PowerNode g in n.nodes) if (g.IsStorage) s += g.charge;
        return s;
    }

    static float CapacityIn(Network n)
    {
        float c = 0f;
        foreach (PowerNode g in n.nodes) c += CapacityOf(g);
        return c;
    }

    // 把富余的电充进电池（有损耗）。
    static void Charge(Network n, float amount)
    {
        float energy = amount * ChargeEfficiency;
        foreach (PowerNode s in n.nodes)
        {
            if (!s.IsStorage || energy <= 0f) continue;
            float space = Mathf.Max(0f, CapacityOf(s) - s.charge);
            float put = Mathf.Min(space, energy);
            s.charge += put;
            energy -= put;
            n.Charged += put;
        }
        n.Wasted = ChargeEfficiency > 0f ? energy / ChargeEfficiency : 0f;
    }

    // 从电池里取电（先取存得多的）。
    static void Draw(Network n, float amount)
    {
        while (amount > 0.0001f)
        {
            PowerNode best = null;
            foreach (PowerNode s in n.nodes)
                if (s.IsStorage && s.charge > 0.0001f && (best == null || s.charge > best.charge)) best = s;
            if (best == null) break;
            float take = Mathf.Min(best.charge, amount);
            best.charge -= take;
            amount -= take;
        }
    }

    // 某个位置因为加温器 / 降温器而改变了多少度（只算通电的）。
    public static float TemperatureOffsetAt(Vector3 pos)
    {
        float off = 0f;
        foreach (PowerNode d in PowerNode.All)
        {
            if (d == null || !d.IsDevice || !d.powered || d.level <= 0) continue;
            if (d.kind != PowerNodeKind.Heater && d.kind != PowerNodeKind.Cooler) continue;
            Vector3 p = d.transform.position;
            float dx = p.x - pos.x, dy = p.y - pos.y;
            if (dx * dx + dy * dy > Radius * Radius) continue;
            off += (d.kind == PowerNodeKind.Heater ? 1f : -1f) * d.level * DegreesPerLevel;
        }
        return off;
    }

    // ============ 汇总（顶部资源栏 / 终端机用）============

    public struct Summary
    {
        public float stored, capacity, produced, demand, consumed;
        public int shed, devices, unlinkedDevices;
    }

    // 所有能用上电的电网加在一起（有电池或有设备的）。
    public static Summary Total()
    {
        Rebuild();
        Summary s = new Summary();
        foreach (Network n in _networks)
        {
            int devices = 0;
            foreach (PowerNode p in n.nodes) if (p.IsDevice && p.IsBuilt) devices++;
            if (n.Generators == 0 && n.Batteries == 0) { s.unlinkedDevices += devices; continue; }
            if (n.Batteries == 0 && devices == 0) continue; // 孤零零的发电机：发的电没地方用，不算
            s.stored += StoredIn(n);
            s.capacity += CapacityIn(n);
            s.produced += n.Produced;
            s.demand += n.Demand;
            s.consumed += n.Consumed;
            s.shed += n.Shed;
            s.devices += devices;
        }
        return s;
    }

    // ============ 节点 / 电线 ============

    // 调档位（AI 终端机「能源」页）。加温器 / 降温器调高时，电池里的电够就立刻按差价通电，不用等下一回合。
    public static void SetLevel(PowerNode d, int level)
    {
        if (d == null || !d.IsDevice) return;
        float oldNeed = d.powered ? DemandOf(d) : 0f;
        d.level = Mathf.Clamp(level, 0, MaxLevel);
        if (d.level == 0) { d.powered = false; return; }
        if (d.kind == PowerNodeKind.Purifier || !d.IsBuilt) return; // 净化器在回合结算时才用电
        Rebuild();
        Network n = d.network;
        float extra = DemandOf(d) - oldNeed;
        if (extra <= 0f) return;
        if (n != null && StoredIn(n) + 0.0001f >= extra)
        {
            Draw(n, extra);
            n.Consumed += extra;
            n.Stored = StoredIn(n);
            d.powered = true;
        }
        else d.powered = false;
    }

    public static PowerNode NodeAt(Vector2Int cell)
    {
        EnsureTerminalNode();
        foreach (PowerNode n in PowerNode.All)
        {
            if (n == null) continue;
            BuildingFootprint fp = n.GetComponent<BuildingFootprint>(); // 多格建筑：点到占地里任何一格都算
            if (fp != null ? fp.Contains(cell) : n.Cell == cell) return n;
        }
        return null;
    }

    public static bool AreLinked(PowerNode a, PowerNode b)
    {
        foreach (Link l in _links)
            if ((l.a == a && l.b == b) || (l.a == b && l.b == a)) return true;
        return false;
    }

    // 连上 / 拆掉一根电线。返回给玩家看的提示文字。
    public static string ToggleLink(PowerNode a, PowerNode b)
    {
        if (a == null || b == null || a == b) return "";
        // 12-16：用电设备不接线（只有发电机、蓄电池、电线杆能接）
        if (!a.IsWired) return NotWiredMessage(a);
        if (!b.IsWired) return NotWiredMessage(b);
        for (int i = 0; i < _links.Count; i++)
        {
            Link l = _links[i];
            if ((l.a == a && l.b == b) || (l.a == b && l.b == a))
            {
                if (l.line != null) Object.Destroy(l.line.gameObject);
                _links.RemoveAt(i);
                _dirty = true;
                return LanguageGuard.Pick("拆掉了电线：", "電線を外した：") + a.DisplayName + " — " + b.DisplayName;
            }
        }
        if (Vector3.Distance(a.transform.position, b.transform.position) > MaxLinkLength + 0.001f)
            return LanguageGuard.Pick("太远了，电线最长 " + MaxLinkCells + " 格。", "遠すぎる。電線は最長 " + MaxLinkCells + " マスまで。");
        // 电线杆最多接 PoleMaxLinks 根线，满了就接不上
        PowerNode full = IsPoleFull(a) ? a : IsPoleFull(b) ? b : null;
        if (full != null)
            return LocalizationManager.Instance != null ? LocalizationManager.Instance.GetFormat("power_wire_full", full.DisplayName, PoleMaxLinks)
                                                        : full.DisplayName + " 已经接满 " + PoleMaxLinks + " 根线了。";
        Link nl = new Link { a = a, b = b, line = CreateLine(IsHeavy(a) || IsHeavy(b)) };
        _links.Add(nl);
        _dirty = true;
        RefreshLines();
        return LanguageGuard.Pick("接上了电线：", "電線をつないだ：") + a.DisplayName + " — " + b.DisplayName;
    }

    // 开局预置营地（StartingCamp）用：直接接上一根线，不检查长度和杆的接线上限（布局是设计部按规则排好的，
    // 对齐网格后可能差一两小格，不能因为这个让开局的电断掉）。已经有这根线就不重复接。只接能接线的东西。
    public static bool AddLinkDirect(PowerNode a, PowerNode b)
    {
        if (a == null || b == null || a == b || !a.IsWired || !b.IsWired) return false;
        foreach (Link l in _links)
            if ((l.a == a && l.b == b) || (l.a == b && l.b == a)) return true;   // 已经接着了
        if (Vector3.Distance(a.transform.position, b.transform.position) > MaxLinkLength + 0.001f)
            Debug.LogWarning("[PowerGrid] 开局预置的电线超过 " + MaxLinkCells + " 小格：" + a.DisplayName + " — " + b.DisplayName + "（照样接上）");
        _links.Add(new Link { a = a, b = b, line = CreateLine(IsHeavy(a) || IsHeavy(b)) });
        _dirty = true;
        RefreshLines();
        return true;
    }

    // 这根电线杆的线是不是已经接满了（不是电线杆 → false）。
    static bool IsPoleFull(PowerNode n)
    {
        if (n == null || n.kind != PowerNodeKind.Pole) return false;
        int count = 0;
        foreach (Link l in _links) if (l.a == n || l.b == n) count++;   // 数一数接在它上面的线
        return count >= PoleMaxLinks;
    }

    // AI 终端机自带一台小型风力发电机和一块小电池：给场景里的终端机补一个电力节点。
    public static void EnsureTerminalNode()
    {
        TerminalController t = TerminalController.Instance;
        if (t == null || t.GetComponent<PowerNode>() != null) return;
        PowerNode n = t.gameObject.AddComponent<PowerNode>();
        n.kind = PowerNodeKind.Terminal;
        _dirty = true;
    }

    public static void MarkDirty() { _dirty = true; }

    // 连通的节点合成一张电网（并查集）。返回 true = 这次真的重算了。
    //   12-16：只有能接线的（发电机 / 蓄电池 / 电线杆 / 终端机）靠电线连成电网；
    //   用电设备不连线，挂到「罩着它、离它最近、通着电」的那根杆的电网里——只是挂进去，不会把两张网连起来。
    static bool Rebuild()
    {
        // 清掉两端已被销毁的电线
        for (int i = _links.Count - 1; i >= 0; i--)
        {
            Link l = _links[i];
            if (l.a == null || l.b == null)
            {
                if (l.line != null) Object.Destroy(l.line.gameObject);
                _links.RemoveAt(i);
                _dirty = true;
            }
        }
        if (!_dirty) return false;
        _dirty = false;

        List<PowerNode> nodes = new List<PowerNode>();      // 能接线的节点
        List<PowerNode> consumers = new List<PowerNode>();  // 用电设备（靠电线杆供电）
        foreach (PowerNode n in PowerNode.All)
        {
            if (n == null) continue;
            if (n.IsConsumer) consumers.Add(n); else nodes.Add(n);
        }
        Dictionary<PowerNode, PowerNode> parent = new Dictionary<PowerNode, PowerNode>();
        foreach (PowerNode n in nodes) parent[n] = n;
        foreach (Link l in _links)
        {
            if (!parent.ContainsKey(l.a) || !parent.ContainsKey(l.b)) continue;
            PowerNode ra = Find(parent, l.a), rb = Find(parent, l.b);
            if (ra != rb) parent[ra] = rb;
        }

        _networks.Clear();
        Dictionary<PowerNode, Network> byRoot = new Dictionary<PowerNode, Network>();
        foreach (PowerNode n in nodes)
        {
            PowerNode r = Find(parent, n);
            if (!byRoot.TryGetValue(r, out Network net))
            {
                net = new Network { id = _networks.Count + 1 };
                byRoot[r] = net;
                _networks.Add(net);
            }
            net.nodes.Add(n);
            n.network = net;
        }
        foreach (Network net in _networks)
        {
            net.Generators = 0;
            net.Batteries = 0;
            foreach (PowerNode n in net.nodes)
            {
                if (n.IsGenerator) net.Generators++;
                if (n.IsStorage) net.Batteries++;
            }
            net.Capacity = CapacityIn(net);
            net.Stored = StoredIn(net);
        }

        // 电线杆亮不亮：建好了、并且所在电网有电
        foreach (PowerNode n in nodes)
            if (n.kind == PowerNodeKind.Pole) n.powered = n.IsBuilt && HasPower(n.network);

        // 用电设备：找给它供电的杆，挂进那根杆的电网；没有杆罩着 → 自己单独一张（没电的）网
        foreach (PowerNode c in consumers)
        {
            PowerNode pole = FindFeeder(CenterOf(c), out bool live);
            Network net = pole != null ? pole.network : null;
            if (net == null)
            {
                net = new Network { id = _networks.Count + 1 };
                _networks.Add(net);
            }
            net.nodes.Add(c);
            c.network = net;
            if (c.IsAlwaysOn && DemandOf(c) <= 0f) c.powered = c.IsBuilt && live;   // 不耗电的机炮 / 灯 / 电脑：马上更新有电 / 没电
            else if (!live) c.powered = false;                  // 有档位的设备：杆没电了立刻断；接上电要等回合结算才通
        }
        return true;
    }

    static PowerNode Find(Dictionary<PowerNode, PowerNode> parent, PowerNode n)
    {
        while (parent[n] != n) { parent[n] = parent[parent[n]]; n = parent[n]; }
        return n;
    }

    // ============ 电线的画法 ============

    // 12-12 换成设计部的电线图（提示单「建造物素材导入 · 电线规则」）：
    //   · 用电线图中间一段当平铺贴图（Wire_Single 单根 / Wire_Double 双股），沿线重复，不拉伸——越长重复越多次；
    //   · 线会下垂：下垂量 = 两点距离 × 0.12（最多 0.6），用 12 个点画成弧线；
    //   · 接到发电机 / 终端机这类大设备用双股，其他用单根；
    //   · 接线点按设备的图来定（WireAnchor）；断电时线压暗 30%。
    const string WireArt = "BuildingArt/Wire/";
    const int WirePoints = 12;               // 弧线用几个点
    const float SagPerUnit = 0.12f, MaxSag = 0.6f;
    static Material _matSingle, _matDouble;

    // 双股线：接发电机 / 终端机（大功率设备）。机炮以后接电时也算。
    static bool IsHeavy(PowerNode n) => n != null && (n.kind == PowerNodeKind.Turbine || n.kind == PowerNodeKind.Terminal);

    // 电线图 → 材质（只建一次）。图缺了就退回原来的纯色线。
    static Material WireMaterial(bool heavy)
    {
        Material m = heavy ? _matDouble : _matSingle;
        if (m != null) return m;
        Texture2D tex = Resources.Load<Texture2D>(WireArt + (heavy ? "Wire_Double" : "Wire_Single"));
        m = new Material(Shader.Find("Sprites/Default"));
        if (tex != null) { tex.wrapMode = TextureWrapMode.Repeat; m.mainTexture = tex; }
        if (heavy) _matDouble = m; else _matSingle = m;
        return m;
    }

    static LineRenderer CreateLine(bool heavy)
    {
        GameObject go = new GameObject(heavy ? "PowerWire_Double" : "PowerWire_Single");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        Material m = WireMaterial(heavy);
        lr.material = m;
        lr.positionCount = WirePoints;
        bool art = m.mainTexture != null;
        if (art)
        {
            // 单根线芯粗 0.04；贴图上下有留白，所以整条线宽按贴图高度换算
            Texture t = m.mainTexture;
            float unitPerPx = 0.04f / 34f;                             // 原图一股线约 34 像素 = 0.04 单位
            lr.startWidth = lr.endWidth = t.height * unitPerPx;
            lr.textureMode = LineTextureMode.Tile;                     // 沿线平铺，不拉伸
            lr.textureScale = new Vector2(1f / (t.width * unitPerPx), 1f);   // 一段贴图在世界里多长
        }
        else lr.startWidth = lr.endWidth = 0.07f;
        lr.numCapVertices = 0;
        lr.sortingOrder = 5;                                           // 在设备之上（设备 0～1），雾（100）之下
        lr.useWorldSpace = true;
        return lr;
    }

    // 设备上的接线点（相对设备中心，单位）。按设计部提示单：
    //   风力发电机 = 塔身离地 0.5（电表盒）；蓄电池 = 右侧红色接线头；其他先接在中心。
    //   电线杆（12-16，v3 图）= 杆顶接线盒左右两个黄色接头：线的另一头在左边就接左点，在右边（或正上下方）接右点。
    static readonly Vector3 PoleLeftAnchor = new Vector3(-0.120f, 1.950f, 0f);
    static readonly Vector3 PoleRightAnchor = new Vector3(0.113f, 1.950f, 0f);
    static Vector3 WireAnchor(PowerNode n, Vector3 otherEnd)
    {
        Vector3 p = n.transform.position;
        switch (n.kind)
        {
            case PowerNodeKind.Pole: return p + (otherEnd.x < p.x ? PoleLeftAnchor : PoleRightAnchor);
            case PowerNodeKind.Turbine: return p + new Vector3(0f, 0.5f, 0f);
            case PowerNodeKind.Battery: return p + new Vector3(0.37f, 0.18f, 0f);
            case PowerNodeKind.Terminal: return BottomLeft(n.gameObject, p);   // 12-13 用户定：AI 终端机接在左下角
            default: return p;
        }
    }

    // 建筑图的左下角（所有图层合起来的外框，往里收一点，让线头搭在机身上）
    static Vector3 BottomLeft(GameObject go, Vector3 fallback)
    {
        bool any = false;
        Bounds b = default(Bounds);
        foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
        }
        if (!any) return fallback;
        const float inset = 0.08f;
        return new Vector3(b.min.x + inset, b.min.y + inset, fallback.z);
    }

    // 有电：原色；没电：压暗 30%。电线下垂成弧线。
    static void RefreshLines()
    {
        Rebuild();
        foreach (Link l in _links)
        {
            if (l.line == null || l.a == null || l.b == null) continue;
            Vector3 a = WireAnchor(l.a, l.b.transform.position), b = WireAnchor(l.b, l.a.transform.position);
            // 左边的点在前，贴图方向一致
            if (b.x < a.x) { Vector3 t = a; a = b; b = t; }
            float sag = Mathf.Min(MaxSag, Vector3.Distance(a, b) * SagPerUnit);
            if (l.line.positionCount != WirePoints) l.line.positionCount = WirePoints;
            for (int i = 0; i < WirePoints; i++)
            {
                float k = i / (float)(WirePoints - 1);
                Vector3 p = Vector3.Lerp(a, b, k);
                p.y -= sag * 4f * k * (1f - k);                         // 抛物线：中间垂得最低
                l.line.SetPosition(i, p);
            }
            Network n = l.a.network;
            bool live = HasPower(n);   // 和电线杆、机炮用同一个判断
            bool art = l.line.sharedMaterial != null && l.line.sharedMaterial.mainTexture != null;
            Color c = art ? (live ? Color.white : new Color(0.7f, 0.7f, 0.7f, 1f))   // 电线图：断电压暗 30%
                          : (live ? new Color(1f, 0.85f, 0.3f, 0.9f) : new Color(0.55f, 0.55f, 0.6f, 0.8f));
            l.line.startColor = l.line.endColor = c;
        }
    }

    // 新的一局：清空电线。
    public static void Clear()
    {
        foreach (Link l in _links) if (l.line != null) Object.Destroy(l.line.gameObject);
        _links.Clear();
        _networks.Clear();
        _dirty = true;
    }
}

// Pole = 电线杆、Turret = 机炮、Lamp = 三脚架探照灯、Laptop = 便携电脑（12-16 新加，放在最后，前面几种的编号不变）
public enum PowerNodeKind { Terminal, Turbine, Heater, Cooler, Purifier, Battery, Pole, Turret, Lamp, Laptop }

// 电力节点：挂在终端机、风力发电机、蓄电池、加温器、降温器、水源净化器上。
public class PowerNode : MonoBehaviour
{
    public static readonly List<PowerNode> All = new List<PowerNode>();

    public PowerNodeKind kind;
    public bool built = true;     // 施工完成才发电 / 用电（建造系统会发 OnBuildPlaced / OnBuildComplete）
    public int level;             // 设备档位（0 = 关）
    public bool powered;          // 这一回合有没有通上电
    public float charge;          // 电池里存的电（终端机 / 蓄电池）
    public SpriteRenderer gauge;  // 蓄电池的电量条（可空）
    public GameObject offCover;   // 电线杆：没电时盖在状态灯小窗上的暗块（可空）
    public Behaviour onLight;     // 电线杆：有电时亮的小光（可空）
    public TurretAnim turret;     // 机炮：把有电 / 没电告诉机炮的动画（没电 = 绿灯灭、缺电图标、不能开火）

    [System.NonSerialized] public PowerGrid.Network network;
    [System.NonSerialized] public int workAmount; // 净化器：这一回合要净化多少份雨水

    public bool IsGenerator => kind == PowerNodeKind.Terminal || kind == PowerNodeKind.Turbine;
    public bool IsStorage => kind == PowerNodeKind.Terminal || kind == PowerNodeKind.Battery;
    // 有档位的用电设备（终端机「能源」页里能调档的那些）
    public bool IsDevice => kind == PowerNodeKind.Heater || kind == PowerNodeKind.Cooler || kind == PowerNodeKind.Purifier;
    // 12-16：能接电线的 = 发电机、蓄电池（终端机两样都自带）、电线杆
    public bool IsWired => kind == PowerNodeKind.Terminal || kind == PowerNodeKind.Turbine || kind == PowerNodeKind.Battery || kind == PowerNodeKind.Pole;
    // 12-16：靠电线杆供电的用电设备（不接线）
    public bool IsConsumer => IsDevice || IsAlwaysOn;
    // 没有档位、有电就开的用电设备（机炮、三脚灯、电脑）。耗电看 PowerGrid 里的参数，demo 全是 0
    public bool IsAlwaysOn => kind == PowerNodeKind.Turret || kind == PowerNodeKind.Lamp || kind == PowerNodeKind.Laptop;

    // 电脑这种没有自己占地的设备：用桌子的占地中心判断在不在电线杆范围里（hasPowerCenter = true 时生效）
    [System.NonSerialized] public bool hasPowerCenter;
    [System.NonSerialized] public Vector3 powerCenter;

    // 供电优先级：数字小的先供电（电不够时数字大的先断）。
    public int Priority => kind == PowerNodeKind.Purifier ? 1 : 0;

    // 终端机按它自己的"建成"状态算。
    public bool IsBuilt => kind == PowerNodeKind.Terminal
        ? (TerminalController.Instance != null && TerminalController.Instance.isBuilt)
        : built;

    public Vector2Int Cell => GridManager.Instance != null ? GridManager.Instance.WorldToCell(transform.position) : Vector2Int.zero;

    public string KindName
    {
        get
        {
            switch (kind)
            {
                case PowerNodeKind.Terminal: return LanguageGuard.Pick("AI终端机", "AI端末");
                case PowerNodeKind.Turbine: return LanguageGuard.Pick("风力发电机", "風力発電機");
                case PowerNodeKind.Heater: return LanguageGuard.Pick("营地加温器", "拠点ヒーター");
                case PowerNodeKind.Purifier: return LanguageGuard.Pick("水源净化器", "浄水器");
                case PowerNodeKind.Battery: return LanguageGuard.Pick("蓄电池", "蓄電池");
                case PowerNodeKind.Pole: return Loc("power_pole", "电线杆");          // 12-16 新加的名字走翻译表
                case PowerNodeKind.Turret: return Loc("power_turret", "ABA61-A 机炮");
                case PowerNodeKind.Lamp: return Loc("power_lamp", "三脚架探照灯");
                case PowerNodeKind.Laptop: return Loc("power_laptop", "便携电脑");
                default: return LanguageGuard.Pick("营地降温器", "拠点クーラー");
            }
        }
    }

    public string DisplayName
    {
        get
        {
            Vector2Int c = Cell;
            string label = GridManager.Instance != null ? GridManager.Instance.CellToLabel(c.x, c.y) : "";
            return KindName + (label.Length > 0 ? "（" + label + "）" : "");
        }
    }

    // 翻译表取字；翻译表还没准备好时用中文兜底
    static string Loc(string key, string fallback) => LocalizationManager.Instance != null ? LocalizationManager.Instance.Get(key) : fallback;

    void OnEnable() { All.Add(this); PowerGrid.MarkDirty(); }
    void OnDisable() { All.Remove(this); PowerGrid.MarkDirty(); }

    void OnBuildPlaced() { built = false; PowerGrid.MarkDirty(); }
    void OnBuildComplete() { built = true; PowerGrid.MarkDirty(); }

    void Update()
    {
        PowerGrid.Refresh();   // 有改动就重算电网（每帧最多算一次，没改动时几乎不花时间）

        // 电线杆的状态灯：有电 = 小窗原色 + 淡绿小光；没电 = 盖上暗块、关光（直接切，不闪）
        if (offCover != null && offCover.activeSelf == powered) offCover.SetActive(!powered);
        if (onLight != null) onLight.enabled = powered;
        // 机炮：有电 / 没电交给机炮动画（绿灯、缺电图标、能不能开火都由它管）
        if (turret != null) turret.powered = powered;

        if (gauge == null) return;
        float cap = PowerGrid.CapacityOf(this);
        float fill = cap > 0f ? Mathf.Clamp01(charge / cap) : 0f;
        gauge.enabled = IsBuilt && fill > 0.001f;
        gauge.transform.localScale = new Vector3(1f, fill, 1f);
    }
}

// 建造模式里的「电线」工具：先点一个电力节点，再点另一个 → 连上（已连着就拆掉）。
public static class WireTool
{
    public static bool Active { get; private set; }
    static PowerNode _selected;
    public static PowerNode Selected => _selected;   // 电线模式里点中的第一个节点（PowerRangeView：选中电线杆时显示范围）
    static GameObject _marker;

    public static void Toggle()
    {
        if (Active) Deactivate();
        else { Active = true; Say(LanguageGuard.Pick("电线模式：先点一个发电机 / 蓄电池 / 电线杆，再点另一个把它们连起来（再连一次就拆掉）。用电设备不接线，放在电线杆旁边就有电。", "電線モード：発電機・蓄電池・電柱を一つクリックし、次に別のものをクリックするとつながる（もう一度つなぐと外れる）。電気を使う設備は配線不要、電柱の近くに置けば通電する。")); }
    }

    public static void Deactivate()
    {
        Active = false;
        Select(null);
    }

    public static void HandleClick(Vector2Int cell)
    {
        PowerNode node = PowerGrid.NodeAt(cell);
        if (node == null)
        {
            Select(null);
            Say(LanguageGuard.Pick("这里没有可以接电线的设备（终端机、风力发电机、蓄电池、电线杆）。", "ここには電線をつなげる設備がない（端末・風力発電機・蓄電池・電柱）。"));
            return;
        }
        if (!node.IsWired)   // 12-16：用电设备不接线
        {
            Select(null);
            Say(PowerGrid.NotWiredMessage(node));
            return;
        }
        if (_selected == null) { Select(node); return; }
        if (_selected == node) { Select(null); return; }
        Say(PowerGrid.ToggleLink(_selected, node));
        Select(null);
    }

    static void Select(PowerNode n)
    {
        _selected = n;
        if (_marker != null) { Object.Destroy(_marker); _marker = null; }
        if (n == null) return;
        _marker = new GameObject("WireSelection");
        _marker.transform.position = n.transform.position;
        BuildingFootprint fp = n.GetComponent<BuildingFootprint>(); // 选中框和建筑一样大
        if (fp != null && GridManager.Instance != null)
            _marker.transform.localScale = new Vector3(fp.size.x * GridManager.Instance.cellSize, fp.size.y * GridManager.Instance.cellSize, 1f);
        SpriteRenderer sr = _marker.AddComponent<SpriteRenderer>();
        sr.sprite = PowerBuildings.OutlineSprite();
        sr.color = new Color(1f, 0.85f, 0.3f, 0.95f);
        sr.sortingOrder = 12;
        RenderMats.MakeUnlit(sr);                                   // 2D 光照：选中框一直看得清
    }

    static void Say(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return;
        Debug.Log("[电线] " + msg);
        if (EventLogManager.Instance != null && WorldManager.Instance != null)
            EventLogManager.Instance.AddEvent(WorldManager.Instance.world.day, msg);
    }
}

// 风力发电机的叶片：按风力转（终端机自带的小风机没有画）。
public class TurbineSpinner : MonoBehaviour
{
    public PowerNode node;
    SpriteRenderer _sr;

    void Awake() { _sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        bool built = node == null || node.IsBuilt;
        if (_sr != null) { Color c = _sr.color; c.a = built ? 1f : 0.5f; _sr.color = c; }
        if (!built) return;
        float speed = 0f;
        ClimateSystem cs = ClimateSystem.Instance;
        if (cs != null)
        {
            if (cs.StormActive) speed = 900f;
            else if (cs.Wind == WindLevel.Strong) speed = 600f;
            else if (cs.Wind == WindLevel.Moderate) speed = 320f;
            else if (cs.Wind == WindLevel.Breeze) speed = 60f;
        }
        transform.Rotate(0f, 0f, -speed * Time.deltaTime);
    }
}
