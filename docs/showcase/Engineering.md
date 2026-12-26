# 技术亮点与验证方法

[返回首页](../../README.md) · [架构图](Architecture.md) · [演示流程](Demo.md)

## 01　弧墙上少一次接触，应该马上坠落吗？

一次提前脱墙可能来自输入中断，也可能来自弯曲表面上的接触漏检。仅凭画面很难区分。开发期间在 Editor 保留 512 步环形记录，记录输入、候选表面、法线和退出原因。在第二面墙分别注入一次零输入和一次无接触结果，两条路径都能单独复现提前坠落。

在[墙跑状态](../../Packages/com.controllerfusion.parkour/Runtime/Character/States/Traversal/PlayerWallRunningState.cs)中，只对已经建立的墙跑容忍一个物理步的中性输入。步长超过 25 ms 时禁用，反向输入仍可主动退出。弧墙上没有有效候选时，沿切向略向前复查一次，仍需同一有效表面并满足距离和法线要求。全程没有延长墙跑计时。

两个故障注入用例从旧版第二面墙跑 61 帧后坠落，变为跑到 158 帧主动蹬出。这个历史故障实验与下方正式回归的输入工况不同。

## 02　把身体对齐到接触点，同时保持运动轨迹

[GroundMotionPreview](../../Assets/ControllerFusion/Samples/Animation/Playback/GroundMotionPreview.cs) 在隔离骨架上采样动作。[GroundBlend](../../Assets/ControllerFusion/Samples/Animation/Playback/GroundBlend.cs) 管片段混合与权重，[GroundContact](../../Assets/ControllerFusion/Samples/Animation/Playback/GroundContact.cs) 处理接触修正。贴墙时，在骨盆位置变化后重新计算肩到目标的距离，限制双骨骼求解长度，接触丢失时平滑减小权重。

[MotionSession](../../Assets/ControllerFusion/Samples/Animation/Playback/MotionSession.cs) 持有临时控制器和片段副本。调事件时间时改副本，生命周期结束时释放。角色原控制器和借用的动作库保留。[会话记录](../performance/P3PlaybackSession.txt) 包含 F4、F5、F7、释放组件与采样器检查。

## 03　静态标线合批的收益与代价

将同一激活根、材质和颜色的静态标线按空间网格合并。格子越大，提交次数越少，视锥剔除也越粗。保留碰撞和独立启停边界，只比较格长从 64 m 到 128 m 的变化。

| 全程、去头 120 帧 | 64 m | 128 m |
|---|---:|---:|
| 绘制调用中位数 | 138 | 121 |
| 绘制调用 P95 | 229.7 | 211 |
| 三角形均值 | 104,092 | 104,825 |

绘制调用中位数下降约 **12.3%**，三角形均值增加约 **0.7%**。详见[实现](../../Assets/ControllerFusion/Samples/Course/PreviewCourse.Guides.cs)与[单变量报告](../performance/P2Grid.csv)。另外，首次建场复用 MaterialPropertyBlock 后，Tint 方法内的 299 笔 24 B 分配消失，合计减少 7,176 B。该数字只覆盖一次建场的目标方法。

## 04　怎样复核动画模块拆分前后的表现

完整工程使用 Unity 2022.3.22f1c1、DX11 Editor、60 Hz 输入回放和 50 Hz 物理。前后版本各一次 I 接 F12，使用[同一输入策略](../../Tools/PhaseD/CFDemo18Probe.cs)。原始记录为 [A · 拆分前](traces/p3view) 和 [B · 拆分后](traces/p3playback)。

```bash
python Tools/Portfolio/verify.py
```

脚本调用[原比较器](../../Tools/PhaseD/check_p2.py)，只选择模式 0 和 8。先检查完赛、帧序、有限数值和两次蹬墙退出，再逐行比较 stage、state、fov、rush，最后核对[已归档的十行统计](../performance/P3Playback.csv)。行为比较使用全部帧，性能统计各去掉开头 120 帧。

| 指标 | 全程 A → B | 空中段 A → B |
|---|---:|---:|
| 帧数 | 5,147 → 5,147 | 948 → 948 |
| 完赛时间 | 85.37 → 85.37 s | 15.38 → 15.38 s |
| 主线程中位 | 6.20 → 6.25 ms | 5.81 → 5.67 ms |
| 主线程 P95 | 7.73 → 7.82 ms | 7.15 → 9.31 ms |
| Editor 全局 GC 中位 | 15,910 → 15,910 B | 15,910 → 15,910 B |

两次空中段均在第 343、598 帧进入跳跃状态。B 的空中段有 49 帧主线程超过 9 ms，集中在第一弧墙。全程相同赛段的慢帧数量从 6 降至 3。现有样本不足以判定原因，后续可在第 241–360 帧窗口对照 Profiler Timeline。

**结论边界**　四列一致只覆盖记录中的离散状态、赛段、视野角与冲刺强度。没有逐骨骼、像素、偏航角或 GPU 时间比较。Editor 全局 GC 包含引擎、编辑器和采集开销，不能换算为角色分配量或独立程序帧率。
