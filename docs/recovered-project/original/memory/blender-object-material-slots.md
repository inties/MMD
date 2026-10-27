---
name: blender-object-material-slots
description: Export the renderer's object material overrides and keep original IDs beyond render evaluation.
metadata:
  type: project
---

读取实际渲染对象的 `material_slots`，对象级覆盖优先于 `to_mesh().materials`；缓存材质时保留 `Material.original`。渲染回调内仅读取数据，所有烘焙材质修改在回调结束后执行。清空槽之前保存每个面的 `material_index`，填入临时材质后恢复。

**Why:** 公告纸张有 16 项对象覆盖，网格材质指向其他贴图，导致 Unity 与正式 MP4 内容不一致。回调内改材质曾令 Blender 崩溃；缓存求值材质则在渲染图释放后出现 `StructRNA of type Material has been removed`。清空材质槽会将面编号重置为 0，曾使 26 个多材质网格使用第一槽着色，虽然总三角数依然正确。

**How to apply:** 网格导出与图集烘焙共用实际对象槽。刷新绑定不重算动画，核对源与动画摘要；原生烘焙、Unity 同帧图和音乐对齐分别验证。将纸张与其实际源贴图放大对照，图集 UV 对位检查不能替代绑定检查；同时核对每个源/烘焙子网格的三角数。
