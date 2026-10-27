---
name: manual-shadow-uv
description: 手工阴影矩阵仍需正确转换各 API 的纹理 Y 方向
metadata:
  type: project
---

自定义阴影顶点使用 GL.GetGPUProjectionMatrix 后，接收端仍需将 NDC 转为当前 API 的纹理 UV。对顶部为原点的纹理，通过 UNITY_UV_STARTS_AT_TOP 翻转采样 Y；不能把 GPU 投影矩阵转换理解为已经处理了采样坐标。

**Why:** 错误 UV 在 OpenGL 下可以正常出图，在 D3D11 下却会使主体明暗和地板遮挡明显不同；这不是风格选择。修正后，七个固定帧的 API 平均像素差均小于 0.26%。

**How to apply:** 修改 SourceShadows.hlsl 或阴影投影后，分别使用两个 API 运行 CaptureQualityFrames，并以 tools/compare_apis.py 对照相同 MSAA、宽高比和输出帧。先解决 API 差异，再讨论与正式基准的外观差异。
