# 01 定制后处理

将 URP Bloom 与 Neutral 色调映射替换为 StarRail CustomBloom 和 CustomTonemapping。两图使用相同相机与静态姿态，来自 Unity MCP 的 Game 渲染输出。

| 调整前 | 调整后 |
| --- | --- |
| ![URP 后处理](before.png) | ![StarRail 后处理](after.png) |

使用 CustomBloom：Intensity 0.35、Threshold 0.8、CharactersOnly false；CustomTonemapping：ACES，保留包内默认曲线。URP Bloom、Tonemapping 关闭，避免重复处理。参数已经写入 `UnityProject/Assets/Mmd/Editor/StageMaterials.cs` 的制作入口。

GPT-6 Astra 视觉检验：可接受。沙发红色、裙摆蓝紫色及金属边框更明确，部分灰雾感降低；顶棚和后墙的暗部层次仍不足。检验建议保留当前曲线和 Bloom，先修正角色材质和车厢照明，顶灯完成后复查光晕，避免通过整体曝光造成皮肤与地板发白。

这次验收仅确认定制后处理替换的收益，角色与车厢整体还原尚未完成。详细检验见 [review.md](review.md)。

Unity 工程代码提交：`c85ec9a`（`feat: use StarRail custom bloom and tonemapping`）。
