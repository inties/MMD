---
name: unity-camera-background
description: Match the source world through transparent portals using URP's sRGB camera background interface.
metadata:
  type: project
---

URP 14.0.12 将相机背景颜色从 sRGB 转到当前颜色空间。源世界辐射是线性值，写入 `Camera.backgroundColor` 时使用其 `.gamma`；光照 Shader 的线性辐射向量继续直接写入。

**Why:** 原门户正面透明、背面发光，室内实际看到常量世界背景。直接将线性值写给相机会使窗口过暗；误将发光背面用于正面则出现紫灰色。修复后典型像素 `(68,77,89)`，原生检查 `(69,77,88)`。

**How to apply:** 核对当前管线源码的背景色转换，分别验证相机清屏颜色与表面/光照颜色。先确认门户实际可见面和透明分支；透明面 AOV 全黑不能直接解释为天空节点不存在。使用同帧原生检查和明确的背景像素区域验证。
