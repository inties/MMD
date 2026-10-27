---
name: blender-render-depsgraph
description: 最终渲染细分与视口求值不能混用于跨引擎迁移
metadata:
  type: project
---

`bpy.context.evaluated_depsgraph_get()`返回VIEWPORT求值，不代表最终渲染网格。本作品同样450个环境实例在VIEWPORT中为377993三角，在RENDER中为720941三角；主要来自链接资产不同的视口/渲染细分设置。

**Why:** 静默使用较低视口细节会改变轮廓和阴影，也会把减少的几何负载误报成引擎性能提升。链接资产的修改器还不能随意在原ID上调整。

**How to apply:** tools/blender/export_scene.py通过不着色、不写图的临时RenderEngine读取RENDER依赖图，并记录geometry_evaluation；只在新仓库保存导出结果。性能报告写入实际环境三角数，旧视口几何的图片和计时不得作为最终结果沿用。
