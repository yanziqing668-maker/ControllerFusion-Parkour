# 公开范围与接入方式

[返回首页](../../README.md) · [工程架构](Architecture.md) · [现场演示](Demo.md)

## 公开版本包含什么

- [本地 UPM 包](../../Packages/com.controllerfusion.parkour) 提供运行时角色、状态机、物理运动、动作配置、输入和编辑器装配工具。
- [演示层源码](../../Assets/ControllerFusion/Samples) 与 [测试](../../Assets/ControllerFusion/Tests/Editor) 保留完整工程目录关系，供阅读和接入。仓库还包含赛道和屏幕特效的着色器源码。
- [规则示例](../../Tools/Portfolio/Program.cs) 链接真实 Challenge 源文件。六个合成检查覆盖起跑线、路线成绩隔离、失败不计分、退出重试和变更规则。合成时间不代表实机成绩。
- 截图和动图来自项目内的 Unity Game 视图。演示使用第三方角色、动作资源与工具，画面中的角色造型和原始动作素材归各自权利人所有。项目的技术展示聚焦控制器、动作整合、赛道、镜头和验证方法。

## 使用自己的 Unity 工程

1. 在 Unity 2022.3 中创建工程，打开 Package Manager → Add package from disk，选中克隆目录里的 `Packages/com.controllerfusion.parkour/package.json`。只安装这一个包即可开始核心层接入。
2. 启用 Input System，准备直立胶囊、Humanoid Animator、Avatar 和兼容的 Animator Controller。选择角色根对象，执行 **Controller Fusion → Configure Selected Character**。
3. 检查 Ground Layer、Support Layers 和移动参考相机，在墙体配置 WallTraversalSurface。执行 **Validate Selected Character**，按提示补齐状态路径、动画事件和 IK Pass。自有角色的接触时序需要单独标定。
4. 使用钩索时，给可挂接的梁或高墙设置 Ground Layer 内的实体碰撞体，保证挂点高于角色且路径无遮挡。默认输入的 Grapple 绑定鼠标右键，外部输入可写入 FusionInputFrame.GrappleHeld。旧动作表没有 Grapple 时，其余动作仍可用。
5. 接入演示层时还需自行准备 Animancer、Cinemachine 2.9.7、URP、动作总库、动画图、场景与资源绑定。不要直接将全部演示脚本导入缺少依赖的 Unity 工程。

**持索动画**　公开的 [MotionArt](../../Assets/ControllerFusion/Resources/MotionArt.asset) 将持索片段留空，默认回退到角色的悬挂姿势。完整演示使用 Wall_Jump_Cross_Air_R，配合右手 IK。接入时在“钩索摆荡 → 持索腾空片段”指定自己的 Humanoid 动画，并按角色调整混合权重。

按键 9 生成的练习路线、菱形提示与索线由演示层提供，单独安装核心包时需自行接入表现。公开版本不包含完整场景、角色模型、第三方插件源码、动作片段、烘焙库、音频原件、可执行文件或本地开发历史。截图与验收结果来自完整工程。152 个 EditMode 用例中有依赖完整资产的用例。公开版可独立执行的验证入口详见[首页](../../README.md)。

## 来源与使用范围

控制器设计参考了 Try_GenshinMove 的角色状态组织方式与第三人称控制器课程中的 Animator、Root Motion、动作匹配和 IK 思路。演示接入 Animancer 与 Cinemachine，使用 CLazy 动作资源及《原神》角色琴的参考模型。仓库未附第三方原项目。本次公开用于作品展示和技术审阅，未附加开源许可证或第三方素材再分发授权。
