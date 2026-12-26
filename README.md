# ControllerFusion · 第三人称高速跑酷

从屋顶起跑，连续摆过横杆，沿内外两面弧墙换向，再绕竖杆落地。这个 Unity 客户端项目关注一个问题：**高速连续动作中，怎样让物理轨迹、角色姿态和镜头在同一时刻衔接？**

[实机演示路线](docs/showcase/Demo.md) · [架构与依赖图](docs/showcase/Architecture.md) · [技术亮点与性能证据](docs/showcase/Engineering.md) · [公开范围](docs/showcase/Scope.md)

![Skyline 实机画面，角色在城市上空抓住横杆，前方是下一段屋顶](docs/showcase/skyline.png)

| 完整赛道 | 空中接力 | 动画配置 | 完整工程测试 |
|---|---|---|---|
| **85.37 s** · 5,147 帧 | **15.38 s** · 948 帧 | 62 槽 · 0 错误 | EditMode 116/116 |

以上是 Unity 2022.3.22f1c1 编辑器内固定输入的验收记录。公开版包含核心 UPM 包、演示源码、测试与实测数据。**完整场景使用的第三方角色、动画和插件未随仓库分发，克隆后无法直接运行图中的关卡。**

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
# Python 3.9+，标准库。重新计算两次采集的逐帧差异和性能统计
python Tools/Portfolio/verify.py

# .NET 8 SDK。直接编译赛道使用的纯 C# 规则，运行六个合成用例
dotnet run --project Tools/Portfolio -c Release
```

逐帧比较覆盖赛段、角色状态、视野角和冲刺强度。两种工况共 **6,095 对帧，四列零差异**。[对照报告](docs/performance/P3Playback.csv) 同时保留了空中段主线程 P95 上升的结果。上述命令分别验证历史采集和规则逻辑，不启动 Unity。

## 用自己的角色接入

在 Unity 2022.3 的 Package Manager 中选择 **Add package from disk**，打开 [package.json](Packages/com.controllerfusion.parkour/package.json)。启用 Input System，准备兼容的 Humanoid 角色、控制器和动作资源，再按[接入指南](docs/showcase/Scope.md)装配。演示层还使用 Cinemachine、Animancer 与 URP。

| 想看什么 | 从这里开始 |
|---|---|
| 角色状态与运动 | [Runtime](Packages/com.controllerfusion.parkour/Runtime) |
| 启动、切换、回收 | [ParkourSession](Assets/ControllerFusion/Samples/Bootstrap/ParkourSession.cs) |
| 赛道布局和成绩 | [Course](Assets/ControllerFusion/Samples/Course) · [Challenge](Assets/ControllerFusion/Samples/Challenge) |
| 设计参数与动作库 | [MotionSet](Assets/ControllerFusion/Samples/Animation/Library/MotionSet.cs) · [SkylineProfile](Assets/ControllerFusion/Samples/Course/SkylineProfile.cs) |
| 验收方法 | [EditMode 测试](Assets/ControllerFusion/Tests/Editor) · [采集脚本](Tools/PhaseD/CFDemo18Probe.cs) |
