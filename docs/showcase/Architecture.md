# 从启动到离场

[返回首页](../../README.md) · [演示流程](Demo.md) · [技术证据](Engineering.md)

![单角色运行流程](session.svg)

## 编译依赖

下图依据七个项目运行时程序集的 asmdef。箭头从使用者指向直接依赖，省略引擎与第三方库。调试入口仍在 Assembly-CSharp。

```mermaid
flowchart TD
    B[Bootstrap] --> C[Camera]
    B --> A[Animation]
    B --> R[Runtime]
    B --> Q[Course]
    C --> Q
    C --> E[Effects]
    C --> A
    C --> R
    E --> A
    E --> R
    A --> R
    Q --> R
    Q --> H[Challenge]
    classDef base fill:#12364a,stroke:#52d5d5,color:#fff
    classDef top fill:#3e315f,stroke:#b690f5,color:#fff
    class R,H base
    class B top
```

[Runtime](../../Packages/com.controllerfusion.parkour/Runtime/ControllerFusion.Runtime.asmdef) 只依赖引擎与 Input System。[Challenge](../../Assets/ControllerFusion/Samples/Challenge/ControllerFusion.Challenge.asmdef) 禁用引擎引用，可单独编译。[Animation](../../Assets/ControllerFusion/Samples/Animation/ControllerFusion.Animation.asmdef) 依赖 Runtime 和 Animancer，不能反向调用镜头、特效或调试代码。

赛道调用镜头时，控制流与编译依赖方向不同。Course 定义 [ICourseView](../../Assets/ControllerFusion/Samples/Course/ICourseView.cs)，Camera 提供 [PracticeView](../../Assets/ControllerFusion/Samples/Camera/PracticeView.cs)，Bootstrap 注入实现。赛道只报告接近方向、切线、进度和出口方向。自动转向速度、接近出口后的取景策略由镜头实现决定。

## 一帧里发生什么

| 时机 | 调用及数据 | 需要维持的约束 |
|---|---|---|
| 场景启动 | [FusionLabOverlay](../../Assets/ControllerFusion/Samples/Debug/FusionLabOverlay.cs) 在正式场景创建 [ParkourSession](../../Assets/ControllerFusion/Samples/Bootstrap/ParkourSession.cs) | 动画成功创建后再挂镜头。赛道延迟到第一次选择路线时创建 |
| 运动更新 | [状态机](../../Packages/com.controllerfusion.parkour/Runtime/Character/States/PlayerMovementStateMachine.cs) 选择动作，Motor 处理速度和根姿态 | 固定物理步与画面帧可以不同步。即时状态和带帧序的动作采样分开使用 |
| Update | [快捷键层](../../Assets/ControllerFusion/Samples/Debug/PracticeShortcuts.cs) 读取 X/Z、A/D，传递 AirStyleInput；播放更新后推进赛道，再处理切换按键 | 动画代码不访问 Keyboard。F4 切控制器，F5 保留当前动作并切换镜头偏好 |
| LateUpdate | 执行序号 20 对齐姿态，30 执行 [WallContactPose](../../Assets/ControllerFusion/Samples/Animation/Playback/WallContactPose.cs) | 骨盆修正后重新求解手臂。镜头不写角色骨骼 |
| 退出 | 赛道、镜头反馈、[动画会话](../../Assets/ControllerFusion/Samples/Animation/Playback/MotionSession.cs) 依次释放 | 清理自有副本与采样骨架，保留原始配置。只恢复仍由自己持有的引用 |

## 配置的生效时机

| 数据源 | 读取边界 | 为什么 |
|---|---|---|
| FusionMovementProfile | 抓杆时取得参数 | 同一次摆动遵循同一组运动参数 |
| [SkylineProfile](../../Assets/ControllerFusion/Samples/Course/SkylineProfile.cs) 布局 | 首次生成赛道 | 障碍、合批标线和提示共用坐标，修改后重新进入 Play |
| SkylineProfile 转向参数 | 重开路线 | 允许单独调镜头，复用碰撞体 |
| [CircuitProfile](../../Assets/ControllerFusion/Samples/Course/CircuitProfile.cs) | 重开路线 | 有效规则改变时清空本次会话的五条路线纪录 |
| [MotionSet](../../Assets/ControllerFusion/Samples/Animation/Library/MotionSet.cs) | 会话建立时绑定，播放期读取部分参数 | 片段映射、时序和曲线可配置，选择规则仍有代码参与 |

仍需代码维护的范围包括弧墙拓扑、部分抓取几何条件、动作状态转换和提示文案。Effects 通过 SlideLens 类型引用 Animation。相机与特效通过每角色的 CircuitFeedback 传递数据，屏幕着色器的全局参数仍按单玩家使用。
