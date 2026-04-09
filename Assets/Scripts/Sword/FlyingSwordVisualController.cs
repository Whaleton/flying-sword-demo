using UnityEngine;

/// <summary>
/// 飞剑视觉控制器（视觉层）。
///
/// 职责：
///   · 管理三关节位置：Tip（剑尖）、Center（剑身）、Hilt（剑柄）
///   · 横向摆动：围绕逻辑中线左右摆动（sin 波）
///   · 转向偏离角：转向后注入初始偏离，指数衰减回零
///   · 三关节拖曳：Tip 快、Center 中、Hilt 慢，自然产生甩尾感
///   · 调用 SwordConstraintSolver 维持长度约束和角度约束
///   · 使用 LineRenderer 渲染剑身和调试路径
///   · 待机时轻微悬浮微摆动
///
/// 执行顺序：使用 LateUpdate()，保证在 FlyingSwordController.Update() 之后读取最新逻辑位置。
/// </summary>
[RequireComponent(typeof(FlyingSwordController))]
public class FlyingSwordVisualController : MonoBehaviour
{
    // ══════════════════════════════════════════════════════════════════════
    // Inspector 参数
    // ══════════════════════════════════════════════════════════════════════

    [Header("── 几何参数 ──────────────────────────────")]
    [Tooltip("Tip 到 Center 的固定距离")]
    public float tipCenterLength  = 0.35f;
    [Tooltip("Center 到 Hilt 的固定距离")]
    public float centerHiltLength = 0.35f;

    [Header("── 关节跟随速度 ─────────────────────────")]
    [Tooltip("剑尖（Tip）追踪视觉锚点的速度（越大越灵敏）")]
    public float tipFollowSpeed    = 14f;
    [Tooltip("剑身（Center）追踪目标的速度（应低于 Tip）")]
    public float centerFollowSpeed = 6f;
    [Tooltip("剑柄（Hilt）跟随速度比例（0=极慢/极大拖曳，1=与 Center 等速）")]
    [Range(0.05f, 1f)]
    public float hiltFollowLag     = 0.35f;
    [Tooltip("全局速度缩放（不影响相对速度比例）")]
    public float posFollowSharpness = 1f;

    [Header("── 横向摆动 ──────────────────────────────")]
    [Tooltip("平飞基础摆动幅度（单位：格子）")]
    public float baseSwayAmplitude           = 0.10f;
    [Tooltip("转向后摆动幅度倍数（转向瞬间生效，然后衰减）")]
    public float turnSwayAmplitudeMultiplier = 3.5f;
    [Tooltip("摆动频率（Hz 近似值，值越大摆动越快）")]
    public float swayFrequency               = 3.5f;
    [Tooltip("摆动幅度衰减速率（越大衰减越快，越快恢复基础摆动）")]
    public float swayDecayRate               = 1.8f;

    [Header("── 飞行准度（转向偏离角）───────────────")]
    [Tooltip("刚转向后，飞剑视觉方向相对逻辑中线的初始偏离角（度）。\n" +
             "值越小越准，值越大越飘。建议范围：10°~45°。")]
    public float turnSwayInitialAngle = 28f;

    [Header("── 刚度 ──────────────────────────────────")]
    [Tooltip("飞剑趋向 180° 笔直状态的回复强度 [0,1]。\n" +
             "1 = 完全笔直（硬质飞剑）；0 = 完全软（拖尾明显）。")]
    [Range(0f, 1f)]
    public float stiffness = 0.60f;

    [Header("── 其他约束参数 ──────────────────────────")]
    [Tooltip("角度约束允许的最大弯折角（当前仅用于参数参考，可留默认值）")]
    public float maxBendAngle         = 40f;
    [Tooltip("弯折回复阻尼（影响关节惯性，值越大越稳）")]
    public float bendRecoveryDamping  = 6f;
    [Tooltip("约束求解迭代次数（推荐 3~6）")]
    public int   solverIterations     = 4;

    [Header("── 渲染外观 ──────────────────────────────")]
    public Color swordTipColor  = new Color(1.0f, 0.98f, 0.85f, 1f);  // 白银色剑尖
    public Color swordHiltColor = new Color(0.75f, 0.60f, 0.20f, 1f); // 金黄色剑柄
    public float swordLineWidth = 0.055f;
    [Tooltip("调试路径线颜色（剩余路径折线）")]
    public Color pathDebugColor = new Color(0.0f, 1.0f, 0.9f, 0.35f);
    [Tooltip("是否显示调试路径线")]
    public bool  showDebugPath  = true;

    // ══════════════════════════════════════════════════════════════════════
    // 私有状态
    // ══════════════════════════════════════════════════════════════════════

    // 逻辑控制器引用
    FlyingSwordController ctrl;

    // 三关节世界坐标（2D）
    Vector2 tipPos, centerPos, hiltPos;

    // 摆动状态
    float currentSwayAmplitude;  // 当前摆动幅度（动态变化，趋向 baseSwayAmplitude）
    float currentTurnOvershoot;  // 当前转向偏离量（世界空间，沿 pathRight 方向）

    // 渲染
    LineRenderer swordLine;
    LineRenderer pathLine;

    // ══════════════════════════════════════════════════════════════════════
    // 生命周期
    // ══════════════════════════════════════════════════════════════════════

    void Awake()
    {
        ctrl = GetComponent<FlyingSwordController>();
        ctrl.OnTurnDetected += HandleTurnDetected;

        SetupRenderers();
    }

    void OnDestroy()
    {
        if (ctrl != null)
            ctrl.OnTurnDetected -= HandleTurnDetected;
    }

    // ── 由 FlyingSwordController.Start() 调用 ────────────────────────────

    /// <summary>初始化三关节位置。</summary>
    public void Initialize(Vector3 worldPos, Vector2 forward)
    {
        Vector2 pos = (Vector2)worldPos;
        Vector2 fwd = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector2.right;

        // 初始摆放：Tip 在前，Hilt 在后
        tipPos    = pos + fwd * tipCenterLength;
        centerPos = pos;
        hiltPos   = pos - fwd * centerHiltLength;

        currentSwayAmplitude = baseSwayAmplitude;
        currentTurnOvershoot = 0f;
    }

    /// <summary>飞剑到达目标后由 FlyingSwordController 调用。</summary>
    public void OnArrived(Vector3 worldPos)
    {
        // 平滑收束：大幅降低摆动、清零转向偏离
        currentSwayAmplitude = baseSwayAmplitude * 0.15f;
        currentTurnOvershoot = 0f;
    }

    // ══════════════════════════════════════════════════════════════════════
    // 每帧更新（LateUpdate 保证在逻辑层 Update 之后执行）
    // ══════════════════════════════════════════════════════════════════════

    void LateUpdate()
    {
        float dt = Time.deltaTime;

        DecaySwayState(dt);
        UpdateJoints(dt);
        UpdateRenderers();
    }

    // ── 摆动状态衰减 ──────────────────────────────────────────────────────

    void DecaySwayState(float dt)
    {
        float t = 1f - Mathf.Exp(-swayDecayRate * dt);

        // 摆动幅度衰减回基础值
        currentSwayAmplitude = Mathf.Lerp(currentSwayAmplitude, baseSwayAmplitude, t);

        // 转向偏离衰减回零
        currentTurnOvershoot = Mathf.Lerp(currentTurnOvershoot, 0f, t);
    }

    // ── 关节位置更新 ──────────────────────────────────────────────────────

    void UpdateJoints(float dt)
    {
        Vector2 logicalPos = (Vector2)ctrl.LogicalPosition;
        Vector2 pf         = ctrl.PathForward;
        if (pf.sqrMagnitude < 0.001f) pf = Vector2.right;

        // ── 计算视觉锚点 ────────────────────────────────────────────────
        Vector2 visualAnchor = CalcVisualAnchor(logicalPos, pf);

        // ── 各关节理想目标位置（沿剑轴分布）──────────────────────────
        // Tip 在最前（visualAnchor），Center 和 Hilt 沿逻辑前进方向向后排列
        Vector2 tipTarget    = visualAnchor;
        Vector2 centerTarget = visualAnchor - pf * tipCenterLength;
        Vector2 hiltTarget   = visualAnchor - pf * (tipCenterLength + centerHiltLength);

        // ── 指数平滑追踪（不同速度 → 自然拖曳感）──────────────────────
        // 指数插值：与帧率无关，1 - e^(-k*dt)
        float tipAlpha    = 1f - Mathf.Exp(-tipFollowSpeed    * posFollowSharpness * dt);
        float centerAlpha = 1f - Mathf.Exp(-centerFollowSpeed * posFollowSharpness * dt);
        float hiltAlpha   = 1f - Mathf.Exp(-centerFollowSpeed * posFollowSharpness * hiltFollowLag * dt);

        tipPos    = Vector2.Lerp(tipPos,    tipTarget,    tipAlpha);
        centerPos = Vector2.Lerp(centerPos, centerTarget, centerAlpha);
        hiltPos   = Vector2.Lerp(hiltPos,   hiltTarget,   hiltAlpha);

        // ── 约束求解（维持长度 + 角度，产生近似笔直但带轻微弯折的飞剑）
        SwordConstraintSolver.Solve(
            ref tipPos, ref centerPos, ref hiltPos,
            tipCenterLength, centerHiltLength,
            stiffness, solverIterations);
    }

    // ── 视觉锚点计算 ──────────────────────────────────────────────────────

    Vector2 CalcVisualAnchor(Vector2 logicalPos, Vector2 pathForward)
    {
        if (ctrl.CurrentState == FlyingSwordController.SwordState.Idle)
        {
            // 待机：轻微悬浮（双频正弦合成，产生有机感）
            float ix = Mathf.Sin(Time.time * 1.05f) * baseSwayAmplitude * 0.30f;
            float iy = Mathf.Sin(Time.time * 1.70f) * baseSwayAmplitude * 0.45f;
            return logicalPos + new Vector2(ix, iy);
        }

        // 飞行：横向摆动（垂直于前进方向）+ 转向偏离
        // pathRight = 将 pathForward 逆时针旋转 90°
        Vector2 pathRight = new Vector2(-pathForward.y, pathForward.x);

        // 基础正弦摆动 + 转向偏离叠加
        float sinSway    = currentSwayAmplitude * Mathf.Sin(swayFrequency * Time.time);
        float totalSway  = sinSway + currentTurnOvershoot;

        return logicalPos + pathRight * totalSway;
    }

    // ── 转向事件处理 ──────────────────────────────────────────────────────

    void HandleTurnDetected(Vector2 oldDir, Vector2 newDir)
    {
        // 转向后增强摆动幅度
        currentSwayAmplitude = baseSwayAmplitude * turnSwayAmplitudeMultiplier;

        // 计算偏离方向（用叉积判断左转/右转）
        // cross > 0 → 左转（逆时针）；cross < 0 → 右转（顺时针）
        float cross = oldDir.x * newDir.y - oldDir.y * newDir.x;
        float sign  = -Mathf.Sign(cross); // 向外甩：右转→向右偏，左转→向左偏

        // 将偏离角转换为世界空间偏移量
        // 偏离角对应在剑尖处的横向偏移 ≈ 总剑长 * tan(angle)
        float swordHalfLen  = tipCenterLength + centerHiltLength;
        float overshootDist = swordHalfLen * Mathf.Tan(turnSwayInitialAngle * Mathf.Deg2Rad);
        currentTurnOvershoot = sign * overshootDist;
    }

    // ══════════════════════════════════════════════════════════════════════
    // 渲染
    // ══════════════════════════════════════════════════════════════════════

    void SetupRenderers()
    {
        // ── 剑身 LineRenderer（3 个点：Tip → Center → Hilt）────────────
        swordLine = gameObject.AddComponent<LineRenderer>();
        swordLine.useWorldSpace  = true;
        swordLine.positionCount  = 3;
        swordLine.startWidth     = swordLineWidth;
        swordLine.endWidth       = swordLineWidth * 0.35f; // 剑柄端略细
        swordLine.numCapVertices = 4;
        swordLine.material       = CreateUnlitMaterial();
        swordLine.colorGradient  = MakeGradient(swordTipColor, swordHiltColor);
        swordLine.sortingOrder   = 10;
        swordLine.alignment      = LineAlignment.View;

        // ── 路径调试 LineRenderer ──────────────────────────────────────
        var pathGO = new GameObject("PathDebugLine");
        pathGO.transform.SetParent(transform);

        pathLine = pathGO.AddComponent<LineRenderer>();
        pathLine.useWorldSpace  = true;
        pathLine.startWidth     = pathLine.endWidth = 0.025f;
        pathLine.startColor     = pathLine.endColor = pathDebugColor;
        pathLine.material       = CreateUnlitMaterial();
        pathLine.sortingOrder   = 2;
        pathLine.alignment      = LineAlignment.View;
    }

    void UpdateRenderers()
    {
        // 剑身（z=-0.2f 确保在棋盘上方）
        const float Z_SWORD = -0.20f;
        swordLine.SetPosition(0, new Vector3(tipPos.x,    tipPos.y,    Z_SWORD));
        swordLine.SetPosition(1, new Vector3(centerPos.x, centerPos.y, Z_SWORD));
        swordLine.SetPosition(2, new Vector3(hiltPos.x,   hiltPos.y,   Z_SWORD));

        // 调试路径线（显示剩余路径）
        if (!showDebugPath || ctrl.Board == null)
        {
            pathLine.positionCount = 0;
            return;
        }

        var cells = ctrl.PathCells;
        if (cells == null || cells.Count < 2)
        {
            pathLine.positionCount = 0;
            return;
        }

        pathLine.positionCount = cells.Count;
        for (int i = 0; i < cells.Count; i++)
        {
            Vector3 p = ctrl.Board.CellCenter(cells[i]);
            p.z = -0.12f;
            pathLine.SetPosition(i, p);
        }
    }

    // ── 工具方法 ──────────────────────────────────────────────────────────

    static Material CreateUnlitMaterial()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                 ?? Shader.Find("Sprites/Default")
                 ?? Shader.Find("Hidden/InternalErrorShader");
        return new Material(sh);
    }

    static Gradient MakeGradient(Color a, Color b)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    // ── Scene 视图 Gizmos ─────────────────────────────────────────────────
#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        // Tip（白色小球）
        Gizmos.color = new Color(1f, 1f, 1f, 0.9f);
        Gizmos.DrawWireSphere(new Vector3(tipPos.x, tipPos.y, 0f), 0.07f);

        // Center（黄色小球）
        Gizmos.color = new Color(1f, 0.9f, 0f, 0.9f);
        Gizmos.DrawWireSphere(new Vector3(centerPos.x, centerPos.y, 0f), 0.055f);

        // Hilt（橙色小球）
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.9f);
        Gizmos.DrawWireSphere(new Vector3(hiltPos.x, hiltPos.y, 0f), 0.07f);

        // 连线（淡灰色）
        Gizmos.color = new Color(0.7f, 0.7f, 0.7f, 0.5f);
        Gizmos.DrawLine(
            new Vector3(tipPos.x, tipPos.y, 0f),
            new Vector3(hiltPos.x, hiltPos.y, 0f));

        // 视觉锚点（绿色叉）
        if (ctrl != null)
        {
            Vector2 logPos = (Vector2)ctrl.LogicalPosition;
            Vector2 pf     = ctrl.PathForward;
            if (pf.sqrMagnitude < 0.001f) pf = Vector2.right;
            Vector2 anchor = CalcVisualAnchor(logPos, pf);
            Gizmos.color = new Color(0f, 1f, 0f, 0.8f);
            float r = 0.1f;
            Gizmos.DrawLine(new Vector3(anchor.x - r, anchor.y, 0f), new Vector3(anchor.x + r, anchor.y, 0f));
            Gizmos.DrawLine(new Vector3(anchor.x, anchor.y - r, 0f), new Vector3(anchor.x, anchor.y + r, 0f));
        }
    }
#endif
}
