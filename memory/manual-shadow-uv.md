---
name: manual-shadow-uv
description: 手工阴影矩阵仍需正确转换各 API 的纹理 Y 方向
metadata:
  type: project
---

自定义阴影顶点使用 GL.GetGPUProjectionMatrix 后，接收端仍需将 NDC 转为当前 API 的纹理 UV。对顶部为原点的纹理，通过 UNITY_UV_STARTS_AT_TOP 翻转采样 Y；不能把 GPU 投影矩阵转换理解为已经处理了采样坐标。

**Why:** 错误 UV 在 OpenGL 下可以正常出图，在 D3D11 下却会使主体明暗和地板遮挡明显不同；这不是风格选择。修正后，七个固定帧的 API 平均像素差均小于 0.26%。

**How to apply:** 修改自定义阴影投影后，在具备实现的工程中分别通过两个图形 API 捕获相同帧，保持 MSAA、宽高比和输出尺寸一致。先解决 API 差异，再讨论与参考基准的外观差异。
