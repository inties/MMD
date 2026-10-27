---
name: source-shading-semantics
description: 原生节点、有限光照范围和接收面深度的等效验证
metadata:
  type: project
---

规则：跨引擎先分离线性漫反射、高光、法线、仅世界光及阴影通道，再核对原生着色语义。当前源 Glossy 的掠射颜色等于本色；Bump 在完整 Distance 法线归一化后混合 Strength；灯光有按能量与阈值计算的有限影响范围。相机未量化世界颜色和原生照明探针辐射需分别记录。

**Why:** 直接套用白色掠射项、把 Strength 乘入高度梯度或省略有限范围，都会造成材质和地板亮度偏差。PCSS 将邻近纹素深度与固定接收深度比较，还会令斜地板错误遮挡自身。

**How to apply:** 使用相同源帧、相机与线性色彩空间输出 AOV，核对无阴影、仅世界光及正常光照三种模式。阴影接收深度由几何平面推导到实际纹素中心。像素重建半径从源相机输出记录读取；单次空间渲染后的滤波与跨帧累积分别记录。参见 [[unity-camera-background]]、[[manual-shadow-uv]] 和 `docs/reference/rendering-gaps.md`。
