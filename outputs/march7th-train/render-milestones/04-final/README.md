# 04 整体静态渲染与复现

| 初始基线 | 保存并重新打开后的结果 |
| --- | --- |
| ![初始渲染](before.png) | ![最终静态渲染](after.png) |

![面部近景](face.png)

![车厢广角](carriage.png)

这组图片全部来自 Unity MCP 的 Game 渲染。最终场景已保存并重新加载，角色材质、头发分区、顶灯渐变和地板效果保持稳定。GPT-6 Astra 对全身、面部和车厢三图做了整体复审，判定可接受，没有发现回退或新的阻断问题。

## 使用入口

当前场景位于 `UnityProject/Assets/LocalOnly/march7th-train/generated/Work.unity`，默认相机为角色全身机位。[render-state.json](render-state.json) 记录重新加载后核对的关键参数，并提供面部和车厢对照机位的位置、目标与视野角度。

制作参数由 `UnityProject/Assets/Mmd/Editor/StarRailMaterials.cs`、`StageMaterials.cs`、`WorkBuilder.cs` 维护；作品入口是根目录 `works/march7th-train/work.json`。Unity 工程内的同名作品配置已同步为相同车厢比例。

本次只验收静态渲染，原有动画、物理缓存和历史视频候选保留原范围。

代码提交依次为 `c85ec9a`（定制后处理）、`888fc60` / `7aa80bc`（角色）、`ed525d8`（车厢）、`731468b`（依赖与作品配置）。根目录 Git 保存本阶段记录和全部对比图。

## 仍有差距的部分

- 原始 FaceMap 缺失，脸颊和鼻部明暗仍较平。
- 程序星空缺少游戏星云的真实云团结构。
- 顶灯柔光扩散、地板灯具倒影和脚底接触阴影还有提升空间。

当前结果是基于现有素材的静态渲染校准，不是逐像素复现。各阶段检验和提交见[阶段计划](../../../../works/march7th-train/render-plan.md)。
