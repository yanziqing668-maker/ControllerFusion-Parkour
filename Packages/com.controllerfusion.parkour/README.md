# ControllerFusion Parkour · Unity 2022.3

Install this local UPM package by selecting package.json in Unity Package Manager. It includes the character runtime, Input System bindings, default movement profiles and editor setup tools. Supply your own character and Animator Controller.

[中文接入指南](../../docs/showcase/Scope.md) · [模块架构](../../docs/showcase/Architecture.md)

## Grappling

The default Player action map uses the right mouse button for Grapple and left Shift for Dash and Sprint. Hold to swing, steer with movement input and release to carry momentum. Existing action maps can omit Grapple. Custom input providers set FusionInputFrame.GrappleHeld.

Assign a movement camera and put solid overhead beams or walls on the character's Ground Layer. Targeting checks visibility from both the camera and the character. Tune range, steering and pull in the movement profile. The package exposes GrappleTarget and GrappleAnchor. The marker, cable renderer, character poses and three-beam practice route belong to the separate [sample layer](../../Assets/ControllerFusion/Samples).
