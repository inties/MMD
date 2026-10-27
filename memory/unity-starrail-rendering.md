---
name: unity-starrail-rendering
description: 当前 MMD 工程的 StarRail 模型尺度与角色造型主光
metadata:
  type: project
---

规则与事实：本工程导入的角色蒙皮渲染节点带有 100 倍缩放。StarRail 控制器从渲染节点的世界缩放计算 `_ModelScale`，因此只缩小描边参数不能修正其他深度相关效果。当前制作入口保留骨架变换，把蒙皮渲染节点归一为 1，并将作者工具生成的描边平滑法线存入派生网格切线；Game 中的角色尺寸和姿态保持一致。

**Why:** 错误尺度同时影响描边、轮廓光和刘海深度效果。另外，车厢顶棚会把方向主光挡住，使头发长期落在 Ramp 暗部；继续提高主光强度会先损失肤色和衣料层次。

**How to apply:** `StarRailMaterials.PrepareGeometry` 在材质绑定前准备渲染节点与派生网格，不改骨架或 Avatar。URP 命名渲染层使用 Environment（位 0）和 Character（位 1）；角色渲染掩码为 2，造型主光的照明掩码为 3、投影掩码为 2。局部环境灯保留环境投影。新增渲染层必须同时更新全局设置的有效层，否则 URP 会裁掉未命名的位。其他模型应重新用 Game 图验证尺寸与受光，不能直接套用本工程的归一处理。
