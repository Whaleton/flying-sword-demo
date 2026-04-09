using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manhattan 路径生成工具（静态类）。
/// 策略：先沿 X 轴走完，再沿 Y 轴走完。
/// 路径中所有相邻格子均为横平竖直，不走斜线，不跳格。
/// </summary>
public static class ManhattanPath
{
    /// <summary>
    /// 从 from 到 to 生成格子坐标序列（包含首尾两端）。
    /// 示例：from=(0,0), to=(3,2) → [(0,0),(1,0),(2,0),(3,0),(3,1),(3,2)]
    /// </summary>
    public static List<Vector2Int> Build(Vector2Int from, Vector2Int to)
    {
        var path = new List<Vector2Int>();
        path.Add(from);

        int x  = from.x;
        int y  = from.y;
        int dx = (to.x > x) ? 1 : (to.x < x) ? -1 : 0;
        int dy = (to.y > y) ? 1 : (to.y < y) ? -1 : 0;

        // 先走 X 方向
        while (x != to.x)
        {
            x += dx;
            path.Add(new Vector2Int(x, y));
        }

        // 再走 Y 方向
        while (y != to.y)
        {
            y += dy;
            path.Add(new Vector2Int(x, y));
        }

        return path;
    }
}
