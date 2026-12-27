# 技术亮点与验证方法

[返回首页](../../README.md) · [架构图](Architecture.md) · [演示流程](Demo.md)

<a id="wall-and-grapple"></a>

## P9 · 连续换墙与松索翻转

**2026-12-27 · Unity 2022.3.22f1c1**　两段回放来自完整工程的 Game 视图，按正常速度播放。角色根位移仍由 Motor 执行。

| 回放 | 观察位置 | 动作如何衔接 |
|---|---|---|
| [连续换墙](wall-relay.webp) | 约 3.4 秒起 | 侧旋、前翻、侧旋，最后蹬向横杆。空中翻转结束前，迎墙姿势逐渐接管手脚。 |
| [三梁练习](grapple.webp) | 约 3.9 秒起 | 前两次松索优先接下一梁。第三次松索后展体、侧旋、前翻，收身滚入疾跑。 |

**换墙为何丢过翻转**　早期分支把所有指定飞行时间的换墙都交给了跨步姿势。即使角色速度、路线与完赛时间一致，完整翻转也可能消失。现在 [TransferStyle](../../Assets/ControllerFusion/Samples/Animation/Library/TransferStyle.cs) 区分长短飞行，底层片段的防跳变处理放到花式采样之前。横杆摆出时还会根据目标墙距离和当前速度判断能否完成紧凑前翻。

**松索后能翻几圈**　[AirPoseProbe](../../Assets/ControllerFusion/Samples/Animation/Playback/AirPoseProbe.cs) 沿预测抛物线分段扫过胶囊，为下一次翻转和落地预留空间。[GrappleFlight](../../Assets/ControllerFusion/Samples/Animation/Playback/GrappleFlight.cs) 在每圈开始前重新判断。快速重挂可以打断动作，临近地面时直接准备落地。预测只覆盖当前轨迹，突然改变方向或移动障碍仍会影响结果。

本轮交替墙 24.70 秒，随后 F12 空中接力 15.40 秒。复看了正常换墙、快速重挂和临近平台松手，完整工程 EditMode 152/152 通过。全程 I 的数据沿用下方 P8 历史记录。

<a id="grapple"></a>

## P8 · 右键钩索与高速跑

**2026-12-26 · Unity 2022.3.22f1c1**　使用 Input System 虚拟键鼠，画面采样 60 Hz，物理步长 0.02 秒。按 9 进入独立练习，左 Shift 与 W 起跑，三次按住右键并在越过梁下后松开。[完整记录](traces/grapple.csv) 包含 490 帧，[当时的动图](https://github.com/yanziqing668-maker/ControllerFusion-Parkour/blob/9da0edb6663538dbdbb3da50940b56f6c0e88ac6/docs/showcase/grapple.webp) 从第 22 帧开始，按正常速度播放。

| 第一次进入离索腾空的帧 | 前向速度 Z（m/s） | 向上速度 Y（m/s） | 接下来的动作 |
|---|---:|---:|---|
| 102 | 18.534 | 6.367 | 第 131 帧挂住第二梁 |
| 180 | 21.868 | 6.816 | 第 211 帧挂住第三梁 |
| 257 | 21.620 | 7.565 | 第 390 帧进入翻滚，第 452 帧切入疾跑状态 |

**状态切换与动画过渡有时间差。** 第 452 帧角色已经开始疾跑，动画仍在淡出翻滚。第 461 到 490 帧，Animator 基础层的当前片段 Mvm_Boost 权重为 1，跑姿修正权重为 0，平面速度为 9.52 m/s。表中 sprint_clip 只在疾跑状态记录当前片段，不含下一状态的混合权重。速度来自角色运动采样，沿练习场 Z 轴为正向。

**动作与工程调整**

- 横杆握点、绕杆转身、双墙换向和翻转接杆各自处理接触时序。衣摆与发束跟随角色运动，表现参数集中在 [MotionArt](../../Assets/ControllerFusion/Samples/Animation/Library/MotionArt.cs)。
- 右键从冲刺绑定中移出。抓杆窗口移到 [HorizontalSwingSettings](../../Packages/com.controllerfusion.parkour/Runtime/Configuration/HorizontalSwingSettings.cs)，墙跑、横杆和钩索共用腾空起步逻辑。钩索的绳长约束参考[摆荡中的动量与重力](https://coolasjake.github.io/projects/grappling-hooks.html)，由项目的固定物理步执行。
- 高速跑回到动作库原片。关闭额外转肩、前倾和摆臂，保留独立的落地回冲。墙跑继续使用原始墙跑片段。
- 完整工程 EditMode 151/151 通过。先跑 I 再跑 F12，分别为 85.37 秒和 15.38 秒。与调整跑姿前的 P5 基线比较，6,095 帧的角色状态、赛段、视野角、冲刺强度一致。该轮全程原始采集留在本地，公开的三梁记录可用首页 Python 命令独立核对。

以下保留早期故障分析和 P3 性能基线。本次没有重新测量主线程或 GC 性能。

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
