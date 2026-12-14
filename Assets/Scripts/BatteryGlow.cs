using UnityEngine;
using UnityEngine.Rendering.Universal;   // Light2D

// ============================================================================
// 蓄电池的蓝光（设计部提示单「建造物素材导入 · 蓄电池动态光」）
//   · 电池罐里那团蓝色电流：一盏 2D 点光，强度 0.6 ↔ 1.0 呼吸（周期 1.8 秒）；
//   · 每 2～5 秒随机「电火花」一下：0.06 秒亮到 1.4；
//   · 跟电量挂钩：强度 × (0.3 + 0.7 × 电量%)，没电时灭；还没建好（蓝图）时也不亮。
// PowerBuildings 生成蓄电池时自动挂上，不用改场景。
// ============================================================================
public class BatteryGlow : MonoBehaviour
{
    public PowerNode node;                                        // 这座蓄电池的电力节点（读电量）
    public Color color = new Color32(0x7F, 0xD8, 0xFF, 0xFF);     // 电流的浅蓝
    public float minIntensity = 0.6f, maxIntensity = 1.0f;        // 呼吸的上下限
    public float breathPeriod = 1.8f;                             // 呼吸一次几秒
    public float sparkIntensity = 1.4f, sparkTime = 0.06f;        // 电火花
    public float sparkMinGap = 2f, sparkMaxGap = 5f;              // 两次电火花间隔几秒
    public float innerRadius = 0.2f, outerRadius = 1.2f;          // 光的范围

    Light2D _light;
    float _phase;                                                 // 每座电池呼吸节奏错开一点
    float _nextSpark, _sparkLeft;

    void Start()
    {
        _light = WorldLighting.CreatePoint("BatteryLight", transform, color, 0f, outerRadius, 360f);
        if (_light != null) _light.pointLightInnerRadius = innerRadius;
        _phase = Random.value * breathPeriod;
        _nextSpark = Random.Range(sparkMinGap, sparkMaxGap);
    }

    void Update()
    {
        if (_light == null) return;
        float charge01 = Charge01();
        if (charge01 <= 0f) { _light.intensity = 0f; return; }   // 没电 / 没建好：灭

        // 呼吸：正弦波在 min 和 max 之间来回
        float t = (Time.time + _phase) / Mathf.Max(0.1f, breathPeriod);
        float k = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f);
        float intensity = Mathf.Lerp(minIntensity, maxIntensity, k);

        // 电火花：隔一会儿猛地亮一下
        _nextSpark -= Time.deltaTime;
        if (_nextSpark <= 0f) { _sparkLeft = sparkTime; _nextSpark = Random.Range(sparkMinGap, sparkMaxGap); }
        if (_sparkLeft > 0f) { _sparkLeft -= Time.deltaTime; intensity = sparkIntensity; }

        _light.intensity = intensity * (0.3f + 0.7f * charge01);  // 电越少越暗
    }

    // 电量 0～1。没有节点（测试场景）按满电算；蓝图还没建好算 0。
    float Charge01()
    {
        if (node == null) return 1f;
        if (!node.IsBuilt) return 0f;
        return Mathf.Clamp01(node.charge / Mathf.Max(0.01f, PowerGrid.BatteryCapacity));
    }
}
