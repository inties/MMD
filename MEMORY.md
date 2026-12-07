---
name: project-memory-index
description: Unity 重建工程、MMD 资料与历史渲染经验索引
metadata:
  type: project
---

# 项目记忆索引

旧 Unity 工程已丢失，本次工程根据新提供的素材重新建立，当前入口以 PATH.md 为准。以下渲染经验不表示旧实现已经恢复；原文见 `docs/recovered-project/original/memory/`。

- [[current-repository-scope]]：当前资料目录与历史工程路径的边界。

- [[unity-process-environment]]：Unity 许可证与包管理启动环境。
- [[unity-render-verification]]：同帧蒙皮缓存与隐藏窗口的验证边界。
- [[unity-humanoid-reference]]：真实绑定姿态与源关节回归，避免动作首帧成为错误参考。
- [[blender-render-depsgraph]]：最终渲染细分的求值边界。
- [[blender-material-atlas]]：源 UV、图集密度和 GPU 对位验证。
- [[blender-object-material-slots]]：对象级材质覆盖和求值材质的生命周期。
- [[manual-shadow-uv]]：自定义阴影的跨 API 纹理坐标。
- [[unity-camera-background]]：URP 背景色彩空间与透明门户。
- [[source-shading-semantics]]：原生节点、灯光范围、阴影接收面与像素滤波。
- [[unity-force-anisotropy]]：质量设置的纹理采样覆盖与 PNG 颜色解码。
- [[unity-starrail-rendering]]：当前 MMD 蒙皮渲染节点的单位，以及角色主光与顶棚阴影的分层。

- [[unity-visible-feature-verification]]：正式入口的持久挂载与用户可见效果验收。

完整条目位于 `memory/<name>.md`，均以事实、原因（Why）和应用方法（How to apply）记录。

- [[face-motion-visible-acceptance]]
