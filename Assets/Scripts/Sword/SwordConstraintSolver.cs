using UnityEngine;

/// <summary>
/// 飞剑三关节约束求解器（静态工具类）。
///
/// 三关节结构：Tip → Center → Hilt
///   Tip    ：剑尖，主导关节，由外部驱动。
///   Center ：剑身中点，被 Tip 拖动。
///   Hilt   ：剑柄，被 Center 拖动，并受角度约束影响。
///
/// 每轮迭代执行：
///   1. 长度约束 Tip→Center  ：保持 |Tip-Center| = tipCenterLength
///   2. 角度约束 Tip→Center→Hilt：飞剑趋向笔直（stiffness 控制强度）
///   3. 长度约束 Center→Hilt ：保持 |Center-Hilt| = centerHiltLength
/// </summary>
public static class SwordConstraintSolver
{
    /// <summary>
    /// 执行多轮约束迭代。
    /// </summary>
    /// <param name="tip">剑尖位置（仅被外部移动，约束不修改它）。</param>
    /// <param name="center">剑身中点位置（会被修改）。</param>
    /// <param name="hilt">剑柄位置（会被修改）。</param>
    /// <param name="tipCenterLength">Tip-Center 目标距离。</param>
    /// <param name="centerHiltLength">Center-Hilt 目标距离。</param>
    /// <param name="stiffness">角度约束强度 [0,1]：0=完全软、1=完全直。</param>
    /// <param name="iterations">迭代轮数（推荐 3-6）。</param>
    public static void Solve(
        ref Vector2 tip,
        ref Vector2 center,
        ref Vector2 hilt,
        float tipCenterLength,
        float centerHiltLength,
        float stiffness,
        int   iterations)
    {
        for (int i = 0; i < iterations; i++)
        {
            // ① 长度约束：拖动 Center 到距 Tip 正确距离处（Tip 不动）
            EnforceLength(tip, ref center, tipCenterLength);

            // ② 角度约束：将 Hilt 推向"Tip→Center 方向的延伸"（使剑趋向笔直）
            EnforceAngle(tip, center, ref hilt, centerHiltLength, stiffness);

            // ③ 长度约束：拖动 Hilt 到距 Center 正确距离处（Center 不动）
            EnforceLength(center, ref hilt, centerHiltLength);
        }
    }

    // ── 私有约束方法 ──────────────────────────────────────────────────────

    /// <summary>
    /// 长度约束：将 b 移动到距 a 恰好 targetLength 处，方向不变。
    /// a 固定，只移动 b。
    /// </summary>
    static void EnforceLength(Vector2 a, ref Vector2 b, float targetLength)
    {
        Vector2 delta = b - a;
        float   len   = delta.magnitude;
        if (len < 1e-6f)
        {
            // 重叠时给一个默认偏移防止 NaN
            b = a + Vector2.up * targetLength;
            return;
        }
        b = a + delta * (targetLength / len);
    }

    /// <summary>
    /// 角度约束：将 hilt 向"从 tip 过 center 延伸"的方向靠拢。
    /// 理想情况：(center - tip).normalized == (hilt - center).normalized，即 180° 夹角（笔直）。
    /// stiffness 控制插值强度：越高越直，越低拖尾越明显。
    /// </summary>
    static void EnforceAngle(
        Vector2 tip, Vector2 center, ref Vector2 hilt,
        float hiltLength, float stiffness)
    {
        // 理想方向：从 tip 看向 center 的方向延伸下去
        Vector2 idealDir = (center - tip);
        float   idealLen = idealDir.magnitude;
        if (idealLen < 1e-6f) return;
        idealDir /= idealLen;

        // 实际方向：从 center 看向 hilt
        Vector2 actualDir = hilt - center;
        float   actualLen = actualDir.magnitude;
        if (actualLen < 1e-6f)
        {
            hilt = center + idealDir * hiltLength;
            return;
        }
        actualDir /= actualLen;

        // 按 stiffness 混合：stiffness=1 完全贴理想方向；stiffness=0 保持原方向
        Vector2 blended = Vector2.Lerp(actualDir, idealDir, stiffness);
        if (blended.sqrMagnitude < 1e-10f) blended = idealDir;
        hilt = center + blended.normalized * hiltLength;
    }
}
