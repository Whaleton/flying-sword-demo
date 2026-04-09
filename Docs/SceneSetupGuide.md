# 飞剑战棋 Demo —— Unity 场景搭建指南

> **目标环境**：Unity 2022 LTS / 2023 + URP 2D

---

## 一、项目准备

1. 新建 **Unity 2D（URP）** 项目。
2. 将 `Scripts/` 文件夹内的 5 个 `.cs` 文件拷入 `Assets/Scripts/`（或任意 Scripts 目录）。
3. 等待 Unity 编译完成，无报错后继续。

---

## 二、GameObject 结构

```
Scene
├── Camera                  （Main Camera）
├── GridBoard               （棋盘）
└── FlyingSword             （飞剑）
```

---

## 三、逐步搭建

### 3.1 配置相机

选中 **Main Camera**，在 Inspector：

| 属性 | 值 |
|---|---|
| Position | (0, 0, -10) |
| Projection | Orthographic |
| Size | 6.5 |
| Background Color | #10141A（深蓝黑） |
| Clear Flags | Solid Color |

---

### 3.2 创建棋盘 GameObject

1. Hierarchy → **Create Empty** → 命名为 `GridBoard`
2. 挂载脚本：**Add Component → GridBoard**
3. 设置 `Transform.Position`，使棋盘居中：

   对于 **10×10 格子、cellSize=1.0**：
   ```
   Position = (-5, -5, 0)
   ```
   通用公式：`(-columns × cellSize / 2,  -rows × cellSize / 2,  0)`

4. Inspector 中 **GridBoard** 的推荐参数：

   | 参数 | 推荐值 |
   |---|---|
   | Columns | 10 |
   | Rows | 10 |
   | Cell Size | 1.0 |
   | Cell Color | #1A2433 |
   | Hover Color | #3A5585 |
   | Grid Line Color | #4A6699 / Alpha 0.9 |

---

### 3.3 创建飞剑 GameObject

1. Hierarchy → **Create Empty** → 命名为 `FlyingSword`
2. 挂载两个脚本（顺序不影响运行）：
   - **Add Component → FlyingSwordController**
   - **Add Component → FlyingSwordVisualController**

3. 在 **FlyingSwordController** 的 Inspector：

   | 参数 | 值 |
   |---|---|
   | Board | 拖入 `GridBoard` GameObject |
   | Move Speed | 5 |
   | Start Cell | (1, 1) |

4. **FlyingSwordVisualController** 的推荐初始参数：

   | 分类 | 参数 | 推荐值 |
   |---|---|---|
   | 几何 | Tip Center Length | 0.35 |
   | 几何 | Center Hilt Length | 0.35 |
   | 跟随速度 | Tip Follow Speed | 14 |
   | 跟随速度 | Center Follow Speed | 6 |
   | 跟随速度 | Hilt Follow Lag | 0.35 |
   | 跟随速度 | Pos Follow Sharpness | 1.0 |
   | 横向摆动 | Base Sway Amplitude | 0.10 |
   | 横向摆动 | Turn Sway Amplitude Multiplier | 3.5 |
   | 横向摆动 | Sway Frequency | 3.5 |
   | 横向摆动 | Sway Decay Rate | 1.8 |
   | 飞行准度 | **Turn Sway Initial Angle** | **28** |
   | 刚度 | **Stiffness** | **0.60** |
   | 约束 | Solver Iterations | 4 |
   | 约束 | Bend Recovery Damping | 6 |
   | 渲染 | Show Debug Path | ✓（勾选） |

---

### 3.4 材质说明（URP）

脚本内使用以下 Shader 查找逻辑（优先级从高到低）：
1. `Universal Render Pipeline/Particles/Unlit`
2. `Sprites/Default`（传统 Built-in 回退）

如果 LineRenderer 颜色显示为粉色（Shader 缺失），请手动：
- 新建一个 **Unlit/Color** 或 **Sprites/Default** 材质（Inspector → Create → Material）
- 将材质拖到 LineRenderer 的 Material 栏

---

## 四、运行测试

1. 点击 **Play**
2. 鼠标移到棋盘格子上，格子高亮
3. 点击任意格子 → 飞剑从起始位置以横平竖直路径飞向目标
4. 飞行中点击其他格子 → **无响应**（符合要求）
5. 飞剑到达后进入待机状态，悬浮微摆动
6. 再次点击其他格子 → 重新出发

---

## 五、调试可视化说明

### Scene 视图可见（运行时）
- **青色折线**：逻辑路径（严格横平竖直）
- **黄色小球**：当前逻辑锚点
- **绿色箭头**：当前前进方向
- **白色小球**：Tip（剑尖）
- **黄色小球**：Center（剑身）
- **橙色小球**：Hilt（剑柄）
- **绿色十字**：视觉锚点（逻辑位置 + 摆动偏移）

### Game 视图可见（运行时）
- **渐变白→金色线段**：飞剑剑身（Tip-Center-Hilt）
- **半透明青色折线**：剩余路径（可关闭 Show Debug Path）

---

## 六、关键参数调优指南

| 想要的效果 | 调整哪个参数 |
|---|---|
| 飞剑飞得更快 | ↑ Move Speed |
| 剑尖响应更灵敏 | ↑ Tip Follow Speed |
| 拖尾更明显 | ↓ Hilt Follow Lag（如 0.15） |
| 飞剑更硬（笔直） | ↑ Stiffness（接近 1.0） |
| 飞剑更软（弯折明显） | ↓ Stiffness（如 0.3） |
| 转向飘移更大 | ↑ Turn Sway Initial Angle（如 40°） |
| 转向飘移更小 | ↓ Turn Sway Initial Angle（如 10°） |
| 摆动幅度更大 | ↑ Base Sway Amplitude |
| 转向后摆动消失更慢 | ↓ Sway Decay Rate（如 0.8） |
| 摆动频率更快 | ↑ Sway Frequency |

---

## 七、后续扩展建议

- **替换为真实飞剑 Sprite**：在 FlyingSwordVisualController 中，将 LineRenderer 替换为跟随 tipPos/centerPos/hiltPos 的 Sprite 子节点
- **添加寻路障碍**：将 ManhattanPath 替换为 A* 等算法，GridBoard 提供障碍格子集合
- **添加多飞剑支持**：每个 FlyingSword GameObject 独立运行，GridBoard.OnCellClicked 广播给所有剑，各剑自行判断是否响应
- **添加粒子效果**：在 Tip 位置挂 ParticleSystem（流光/剑气拖尾）
- **添加音效**：在 FlyingSwordController 的 Start Moving / OnArrived 回调中触发 AudioSource.Play()
