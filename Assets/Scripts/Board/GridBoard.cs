using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战棋棋盘：生成格子视觉、提供坐标转换、处理鼠标悬停/点击。
/// 棋盘左下角对齐 transform.position。
/// 建议在 Inspector 将 transform.position 设为 (-columns*cellSize/2, -rows*cellSize/2, 0)
/// 以便棋盘居中于屏幕。
/// </summary>
public class GridBoard : MonoBehaviour
{
    // ── Inspector ────────────────────────────────────────────────────────
    [Header("棋盘尺寸")]
    public int   columns  = 10;
    public int   rows     = 10;
    public float cellSize = 1.0f;

    [Header("颜色")]
    public Color cellColor     = new Color(0.10f, 0.14f, 0.20f, 1f);
    public Color hoverColor    = new Color(0.22f, 0.33f, 0.52f, 1f);
    public Color gridLineColor = new Color(0.28f, 0.40f, 0.65f, 0.9f);

    // ── 事件 ─────────────────────────────────────────────────────────────
    /// <summary>玩家点击合法格子时触发，传入格子坐标。</summary>
    public event Action<Vector2Int> OnCellClicked;

    // ── 私有字段 ──────────────────────────────────────────────────────────
    SpriteRenderer[,] cellRenderers;
    Vector2Int hoveredCell = new Vector2Int(-1, -1);
    Camera mainCamera;

    // ── 生命周期 ──────────────────────────────────────────────────────────
    void Awake()
    {
        mainCamera = Camera.main;
        BuildBoard();
    }

    void Update()
    {
        HandleMouseInput();
    }

    // ── 棋盘生成 ──────────────────────────────────────────────────────────
    void BuildBoard()
    {
        cellRenderers = new SpriteRenderer[columns, rows];
        Sprite squareSprite = CreateSquareSprite();

        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                var go = new GameObject($"Cell[{x},{y}]");
                go.transform.SetParent(transform);
                go.transform.position = CellCenter(x, y);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite       = squareSprite;
                sr.color        = cellColor;
                sr.sortingOrder = 0;

                // 留出约 2% 间隙，让网格线可见
                go.transform.localScale = Vector3.one * cellSize * 0.98f;

                cellRenderers[x, y] = sr;
            }
        }

        DrawGridLines();
    }

    void DrawGridLines()
    {
        var parent = new GameObject("GridLines");
        parent.transform.SetParent(transform);

        Vector3 origin = transform.position;

        // 竖线：x 轴方向，每条从底端到顶端
        for (int x = 0; x <= columns; x++)
        {
            float wx = origin.x + x * cellSize;
            AddLine(parent.transform,
                new Vector3(wx, origin.y,                    -0.05f),
                new Vector3(wx, origin.y + rows * cellSize,  -0.05f),
                $"VLine_{x}");
        }

        // 横线：y 轴方向，每条从左端到右端
        for (int y = 0; y <= rows; y++)
        {
            float wy = origin.y + y * cellSize;
            AddLine(parent.transform,
                new Vector3(origin.x,                      wy, -0.05f),
                new Vector3(origin.x + columns * cellSize, wy, -0.05f),
                $"HLine_{y}");
        }
    }

    void AddLine(Transform parent, Vector3 a, Vector3 b, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);

        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startWidth = lr.endWidth = cellSize * 0.018f;
        lr.startColor = lr.endColor = gridLineColor;
        lr.material   = CreateUnlitMaterial();
        lr.sortingOrder = 1;
    }

    // ── 鼠标输入 ──────────────────────────────────────────────────────────
    void HandleMouseInput()
    {
        if (mainCamera == null) return;

        Vector2 mouseWorld = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        Vector2Int cell    = WorldToGrid(mouseWorld);

        // 悬停高亮（仅合法格子）
        if (cell != hoveredCell)
        {
            if (IsValid(hoveredCell))
                cellRenderers[hoveredCell.x, hoveredCell.y].color = cellColor;

            hoveredCell = cell;

            if (IsValid(hoveredCell))
                cellRenderers[hoveredCell.x, hoveredCell.y].color = hoverColor;
        }

        // 点击
        if (Input.GetMouseButtonDown(0) && IsValid(cell))
            OnCellClicked?.Invoke(cell);
    }

    // ── 公共坐标转换 ──────────────────────────────────────────────────────
    /// <summary>返回格子 (x, y) 中心的世界坐标。</summary>
    public Vector3 CellCenter(int x, int y)
        => transform.position + new Vector3((x + 0.5f) * cellSize, (y + 0.5f) * cellSize, 0f);

    /// <summary>返回格子 cell 中心的世界坐标。</summary>
    public Vector3 CellCenter(Vector2Int cell)
        => CellCenter(cell.x, cell.y);

    /// <summary>世界坐标 → 棋盘格子坐标（不保证在棋盘范围内）。</summary>
    public Vector2Int WorldToGrid(Vector2 worldPos)
    {
        Vector2 local = worldPos - (Vector2)transform.position;
        return new Vector2Int(
            Mathf.FloorToInt(local.x / cellSize),
            Mathf.FloorToInt(local.y / cellSize));
    }

    /// <summary>判断格子坐标是否在棋盘范围内。</summary>
    public bool IsValid(Vector2Int cell)
        => cell.x >= 0 && cell.x < columns && cell.y >= 0 && cell.y < rows;

    // ── 内部工具 ──────────────────────────────────────────────────────────
    static Sprite CreateSquareSprite()
    {
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    static Material CreateUnlitMaterial()
    {
        // 在 URP 项目中优先使用 URP 无光照 Shader，否则回退到 Sprites/Default
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                 ?? Shader.Find("Sprites/Default")
                 ?? Shader.Find("Hidden/InternalErrorShader");
        return new Material(sh);
    }
}
