# ControllerFusion · 第三人称高速跑酷

从屋顶起跑，抓杆腾空，蹬墙换向，再用钩索摆过三道高梁。**玩家松手的那一帧，速度、姿态和镜头怎样一起接上下一段动作？**

[实机演示路线](docs/showcase/Demo.md) · [架构与依赖图](docs/showcase/Architecture.md) · [技术亮点与性能证据](docs/showcase/Engineering.md) · [公开范围](docs/showcase/Scope.md)

![连续换墙实机回放，从横杆前翻入墙，交替侧旋和前翻，最后蹬墙接杆](docs/showcase/wall-relay.webp)

**连续换墙**　按 **8** 进入双墙段。上图约 3.4 秒开始，角色依次侧旋、前翻、侧旋，脚先迎向下一面墙，再蹬向横杆。飞行时间较短时保留跨步，给下一次接触留出余地。[动作选择逻辑](Assets/ControllerFusion/Samples/Animation/Playback/WallClipPreview.cs) · [实机复核](docs/showcase/Engineering.md#wall-and-grapple)

| 交替墙练习 | 空中接力 | 钩索练习 | 完整工程测试 |
|---|---|---|---|
| **24.70 s** | **15.40 s** | 3 次挂接 · 松索三连翻 | EditMode 152/152 |

以上是 Unity 2022.3.22f1c1 编辑器内固定输入的验收记录。公开版包含核心 UPM 包、演示源码、测试与实测数据。**完整场景使用的第三方角色、动画和插件未随仓库分发，克隆后无法直接运行图中的关卡。**

## 右键钩索 · 从起跳到落地续跑

![三梁练习实机回放，依次挂接三根横梁，松索后展体、侧旋、前翻，再翻滚续跑](docs/showcase/grapple.webp)

完整工程中按 **9** 进入练习。瞄准菱形，**按住右键** 挂索，WASD 调整方向。越过梁下后松开，利用上升速度接下一根梁。左 Shift 负责冲刺。

- **选点**　[GrappleProbe](Packages/com.controllerfusion.parkour/Runtime/Traversal/GrappleProbe.cs) 同时检查镜头和角色到挂点的视线，避免镜头越过矮墙时角色隔墙挂索。
- **摆荡**　[GrappleSwing](Packages/com.controllerfusion.parkour/Runtime/Motion/GrappleSwing.cs) 预测下一物理步，只在即将超过绳长时修正速度。挂索时右手对准绳线，另一只手保持平衡。
- **松手**　[GrappleFlight](Assets/ControllerFusion/Samples/Animation/Playback/GrappleFlight.cs) 在上升且前方已有挂点时优先准备再出手。最后一次松手后，每完成一圈就重新判断空间。录像约 3.9 秒处能看到展体、侧旋、前翻，随后收身落地。
- **续跑**　落地翻滚后切回原始高速跑片段。前倾、转肩和摆臂的额外修正默认关闭，落地回冲、衣摆和发束单独控制。[动作表现配置](Assets/ControllerFusion/Resources/MotionArt.asset)

[本轮开发记录与实测](docs/showcase/Engineering.md#wall-and-grapple) · [完整操作表](docs/showcase/Demo.md) · [输入与运动分工](docs/showcase/Architecture.md)

## 从一次蹬墙看实现

| ① 沿弧墙接近金色区域 | ② 蹬离墙面，接向对侧 |
|---|---|
| ![沿内弧墙奔跑](docs/showcase/wall.png) | ![Spire 的交替墙接力](docs/showcase/spire.png) |

两张图取自不同赛段。左图看角色与墙面的接触，右图看离墙后的方向与下一个目标。

1. [墙跑状态](Packages/com.controllerfusion.parkour/Runtime/Character/States/Traversal/PlayerWallRunningState.cs) 判断输入、接触面、速度和退出条件。[RigidbodyMotor](Packages/com.controllerfusion.parkour/Runtime/Motion/RigidbodyMotor.cs) 统一提交根运动。
2. [播放层](Assets/ControllerFusion/Samples/Animation/Playback/WallClipPreview.cs) 读取角色帧和手动动作意图。骨盆、脚底对齐后，[手臂 IK](Assets/ControllerFusion/Samples/Animation/Playback/WallContactPose.cs) 再修正贴墙接触。
3. [赛道](Assets/ControllerFusion/Samples/Course/ICourseView.cs) 提供弧线采样，[镜头](Assets/ControllerFusion/Samples/Camera/PracticeView.cs) 根据切线与出口方向控制转向。角色运动仍由 Motor 执行。

![单角色运行流程](docs/showcase/session.svg)

## 不安装 Unity 也可以验证

在仓库根目录运行以下任一命令。两个入口都无需下载演示资产。

```bash
# Python 3.9+，标准库。复核三连摆与续跑，再重算历史回放差异和性能统计
python Tools/Portfolio/verify.py

# .NET 8 SDK。直接编译赛道使用的纯 C# 规则，运行六个合成用例
dotnet run --project Tools/Portfolio -c Release
```

钩索检查读取 [P8 的 490 帧记录](docs/showcase/traces/grapple.csv)，核对三次松手、翻滚和恢复原片。P3 历史回放另行比较赛段、角色状态、视野角和冲刺强度。两种工况共 **6,095 对帧，四列零差异**。[对照报告](docs/performance/P3Playback.csv) 同时保留了空中段主线程 P95 上升的结果。上述命令分别验证历史采集和规则逻辑，不启动 Unity。

## 用自己的角色接入

在 Unity 2022.3 的 Package Manager 中选择 **Add package from disk**，打开 [package.json](Packages/com.controllerfusion.parkour/package.json)。启用 Input System，准备兼容的 Humanoid 角色、控制器和动作资源，再按[接入指南](docs/showcase/Scope.md)装配。演示层还使用 Cinemachine、Animancer 与 URP。

| 想看什么 | 从这里开始 |
|---|---|
| 角色状态与运动 | [Runtime](Packages/com.controllerfusion.parkour/Runtime) |
| 启动、切换、回收 | [ParkourSession](Assets/ControllerFusion/Samples/Bootstrap/ParkourSession.cs) |
| 赛道布局和成绩 | [Course](Assets/ControllerFusion/Samples/Course) · [Challenge](Assets/ControllerFusion/Samples/Challenge) |
| 设计参数与动作库 | [MotionSet](Assets/ControllerFusion/Samples/Animation/Library/MotionSet.cs) · [SkylineProfile](Assets/ControllerFusion/Samples/Course/SkylineProfile.cs) |
| 验收方法 | [EditMode 测试](Assets/ControllerFusion/Tests/Editor) · [采集脚本](Tools/PhaseD/CFDemo18Probe.cs) |
