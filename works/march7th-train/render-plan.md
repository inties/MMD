# 游戏参考渲染校准

目标是让三月七与观景车厢的静态渲染尽量接近用户提供的游戏参考。角色展示图用于检查角色材质，游戏车厢图用于检查环境照明；以 Unity MCP 的 Game 画面验收，不处理动画。

| 阶段 | 工作范围 | 验收与提交边界 |
| --- | --- | --- |
| 01 定制后处理 | 使用 StarRail CustomBloom、CustomTonemapping，校准整体颜色和亮部过渡 | 同机位前后图、GPT-6 Astra 视觉检验及修改建议；代码与效果记录独立提交 |
| 02 角色材质与阴影 | 核对模型尺寸相关参数、脸部与材质分区，恢复刘海、自阴影和地面投影 | 全身及面部对照，保留角色参考中的粉发、肤色与蓝紫服装层次；独立检验和提交 |
| 03 车厢照明与材质 | 核对顶灯、室内主次照明、地板反射、金属及窗外环境 | 车厢广角和角色机位对照，暖顶灯、冷窗景、清晰材质区别；独立检验和提交 |
| 04 整体收敛与复现 | 统一角色与环境，固化制作参数，验证保存和重新打开后的结果 | 最终同机位对比、Astra 复审、复现入口与剩余差距；独立提交 |

每个阶段先保存实际 Game 对比图，再由 GPT-6 Astra 子智能体按该阶段范围检验。根据检验修正后提交，不能把后续阶段的未完成工作作为本阶段已解决的成果。

长期保留的效果图和检验记录位于 `outputs/march7th-train/render-milestones/`。原始模型、动作与派生受限资产留在本地排除目录，提交中保留制作代码和参数；所有提交仅保存在本地。

## 当前验收状态

- 01 定制后处理：Astra 检验通过，代码 `c85ec9a`；[效果对比与检验](../../outputs/march7th-train/render-milestones/01-post-processing/README.md)。
- 02 角色材质与阴影：经过修改，Astra 复审通过；[效果对比与两轮检验](../../outputs/march7th-train/render-milestones/02-character/README.md)。
- 03 车厢照明与材质：经过修改，Astra 复审通过，代码 `ed525d8`；[效果对比与两轮检验](../../outputs/march7th-train/render-milestones/03-carriage/README.md)。
- 04 整体收敛与复现：重新加载场景后核对通过，Astra 整体复审通过；[最终对比、参数和剩余差距](../../outputs/march7th-train/render-milestones/04-final/README.md)。
