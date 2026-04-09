using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 飞剑逻辑控制器（逻辑层）。
///
/// 职责：
///   · 维护状态机（Idle / Moving）
///   · 维护当前格子坐标和逻辑世界坐标
///   · 沿 Manhattan 路径按格子逐段推进
///   · 检测逻辑转向，触发 OnTurnDetected 事件
///   · 飞行期间拒绝新的鼠标点击输入
///
/// 逻辑层完全不受视觉摆动影响，LogicalPosition 始终严格沿格子中线移动。
/// </summary>
public class FlyingSwordController : MonoBehaviour
{
    // ── Inspector ────────────────────────────────────────────────────────
    [Header("移动速度（格/秒）")]
    public float moveSpeed = 5f;

    [Header("引用")]
    [Tooltip("棋盘对象（GridBoard 脚本所在的 GameObject）")]
    public GridBoard board;

    [Header("起始格子")]
    public Vector2Int startCell = new Vector2Int(1, 1);

    // ── 状态机 ────────────────────────────────────────────────────────────
    public enum SwordState { Idle, Moving }

    /// <summary>当前状态（只读）。</summary>
    public SwordState CurrentState { get; private set; } = SwordState.Idle;

    // ── 逻辑位置（供 FlyingSwordVisualController 每帧读取）────────────────
    /// <summary>当前逻辑锚点的世界坐标（严格沿格子中线，不含视觉摆动）。</summary>
    public Vector3 LogicalPosition { get; private set; }

    /// <summary>当前逻辑前进方向（单位向量）。</summary>
    public Vector2 PathForward { get; private set; }

    /// <summary>当前路径格子序列（供视觉层调试渲染）。</summary>
    public IReadOnlyList<Vector2Int> PathCells => pathCells;

    /// <summary>棋盘引用（供视觉层调试渲染）。</summary>
    public GridBoard Board => board;

    // ── 事件 ─────────────────────────────────────────────────────────────
    /// <summary>
    /// 逻辑路径发生转向时触发。
    /// 参数：(旧方向 Vector2, 新方向 Vector2)。
    /// </summary>
    public event Action<Vector2, Vector2> OnTurnDetected;

    /// <summary>飞剑到达目的地时触发，参数为目标世界坐标。</summary>
    public event Action<Vector3> OnArrived;

    // ── 私有路径状态 ──────────────────────────────────────────────────────
    List<Vector2Int> pathCells   = new List<Vector2Int>();
    int              segIndex;    // 当前段索引（pathCells[segIndex] → pathCells[segIndex+1]）
    float            segProgress; // 当前段内进度 [0, 1)

    // ── 视觉控制器引用 ────────────────────────────────────────────────────
    FlyingSwordVisualController visual;

    // ── 生命周期 ──────────────────────────────────────────────────────────
    void Awake()
    {
        visual = GetComponent<FlyingSwordVisualController>();
        if (visual == null)
            Debug.LogError("[FlyingSwordController] 未找到 FlyingSwordVisualController！请确保同一 GameObject 上挂有该脚本。");
    }

    void Start()
    {
        // 订阅棋盘点击事件
        if (board == null)
        {
            Debug.LogError("[FlyingSwordController] 请在 Inspector 中指定 GridBoard！");
            return;
        }
        board.OnCellClicked += HandleCellClicked;

        // 初始化逻辑位置
        LogicalPosition = board.CellCenter(startCell);
        PathForward     = Vector2.right;

        // 通知视觉层初始化
        visual?.Initialize(LogicalPosition, PathForward);
    }

    void OnDestroy()
    {
        if (board != null)
            board.OnCellClicked -= HandleCellClicked;
    }

    void Update()
    {
        if (CurrentState == SwordState.Moving)
            AdvanceAlongPath();
    }

    // ── 点击事件处理 ──────────────────────────────────────────────────────
    void HandleCellClicked(Vector2Int target)
    {
        // 飞行中：无响应
        if (CurrentState != SwordState.Idle) return;

        // 点击当前格子：不移动
        if (target == startCell && pathCells.Count == 0) return;

        // 获取当前逻辑格子坐标（起点）
        Vector2Int currentCell = (pathCells.Count > 0)
            ? pathCells[pathCells.Count - 1]  // 上次路径终点
            : startCell;

        if (target == currentCell) return;

        // 构建路径
        pathCells   = ManhattanPath.Build(currentCell, target);
        segIndex    = 0;
        segProgress = 0f;

        if (pathCells.Count < 2) return;

        // 设置初始前进方向
        PathForward  = CalcSegDir(0);
        CurrentState = SwordState.Moving;
    }

    // ── 路径推进 ──────────────────────────────────────────────────────────
    void AdvanceAlongPath()
    {
        // 用剩余距离处理高速下跨段的情况
        float distLeft = moveSpeed * Time.deltaTime;

        while (distLeft > 1e-6f && segIndex < pathCells.Count - 1)
        {
            Vector3 segStart = board.CellCenter(pathCells[segIndex]);
            Vector3 segEnd   = board.CellCenter(pathCells[segIndex + 1]);
            float   segLen   = Vector3.Distance(segStart, segEnd); // = cellSize

            float remaining = segLen * (1f - segProgress);

            if (distLeft >= remaining)
            {
                // 消耗完本段
                distLeft   -= remaining;
                segProgress = 0f;
                segIndex++;

                // 更新逻辑位置到新段起点
                LogicalPosition = board.CellCenter(pathCells[segIndex]);

                if (segIndex >= pathCells.Count - 1)
                {
                    // 已到终点
                    ArriveAtDestination();
                    return;
                }

                // 检查转向
                Vector2 oldDir = PathForward;
                Vector2 newDir = CalcSegDir(segIndex);

                if (Vector2.Dot(oldDir, newDir) < 0.99f) // 方向发生变化
                {
                    PathForward = newDir;
                    OnTurnDetected?.Invoke(oldDir, newDir);
                }
                else
                {
                    PathForward = newDir;
                }
            }
            else
            {
                // 在本段内继续推进
                segProgress  += distLeft / segLen;
                distLeft      = 0f;

                Vector3 segStart2 = board.CellCenter(pathCells[segIndex]);
                Vector3 segEnd2   = board.CellCenter(pathCells[segIndex + 1]);
                LogicalPosition   = Vector3.Lerp(segStart2, segEnd2, segProgress);
            }
        }
    }

    void ArriveAtDestination()
    {
        Vector2Int finalCell = pathCells[pathCells.Count - 1];
        LogicalPosition = board.CellCenter(finalCell);

        // 用最终格子更新起始参考（下次点击用）
        startCell    = finalCell;
        CurrentState = SwordState.Idle;

        OnArrived?.Invoke(LogicalPosition);
        visual?.OnArrived(LogicalPosition);

        // 清空路径（保留终点格子以便下次判断当前格子）
        pathCells = new List<Vector2Int> { finalCell };
    }

    // ── 工具 ──────────────────────────────────────────────────────────────
    Vector2 CalcSegDir(int idx)
    {
        Vector3 s = board.CellCenter(pathCells[idx]);
        Vector3 e = board.CellCenter(pathCells[idx + 1]);
        return ((Vector2)(e - s)).normalized;
    }

    // ── Gizmos（Scene 视图可视化）────────────────────────────────────────
#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        // 逻辑锚点（黄色球）
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(LogicalPosition, 0.08f);

        // 逻辑路径折线（青色）
        if (board == null || pathCells == null || pathCells.Count < 2) return;
        Gizmos.color = new Color(0f, 1f, 1f, 0.6f);
        for (int i = segIndex; i < pathCells.Count - 1; i++)
        {
            Vector3 a = board.CellCenter(pathCells[i]);
            Vector3 b = board.CellCenter(pathCells[i + 1]);
            a.z = b.z = -0.15f;
            Gizmos.DrawLine(a, b);
        }

        // 前进方向（绿色箭头）
        Gizmos.color = Color.green;
        Gizmos.DrawRay(LogicalPosition, (Vector3)(PathForward * 0.3f));
    }
#endif
}
