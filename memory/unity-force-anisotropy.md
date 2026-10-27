---
name: unity-force-anisotropy
description: Unity 质量级别可覆盖纹理采样，字节 PNG 像素需显式颜色解码
metadata:
  type: project
---

规则：复现源纹理采样时同时核对 QualitySettings.anisotropicFiltering 与纹理 anisoLevel。当前源为 2，Unity ForceEnable 会将 1–9 提升到 9。原始 PNG 字节像素与线性 EXR 不可直接比较。

**Why:** 早期仅改纹理为 Trilinear/2，图像完全不变；全局强制覆盖令两个变体仍以 9 采样。同步检查器把 PNG 的 sRGB 数值再做一次显示转换，也会制造约 0.26 的假误差。

**How to apply:** 将全局模式设为 Per Texture，纹理设为源级别，记录实际纹理数量和全局模式后出图比较。当前 872 张环境纹理已验证。Blender Python 读取字节 PNG 后显式解码 sRGB；浮点 EXR 保持线性。对比视频使用实际编码输出，并独立检查切镜两侧的源帧对应。参见 [[source-shading-semantics]]。
