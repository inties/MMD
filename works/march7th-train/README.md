# 三月七与星穹列车观景车厢

本作品使用用户提供的三月七 PMX、观景车厢 PMX 和 `export.fbx` 骨骼动作。Unity 工程位于仓库根目录的 `UnityProject/`，本作品的受限数据统一放在 `Assets/LocalOnly/march7th-train/`。`export.bip` 保留为原始输入，播放使用后来提供的 FBX。

## 渲染方案

当前采用 [StarRail NPR Shader](https://github.com/stalomeow/StarRailNPRShader)，固定提交为 `bf44567f389834b8be5e3095e5ff507caa8764fb`。角色使用 MMD 模式、分区材质、平滑描边、自阴影、刘海投影与地面投影；通过渲染层使车厢顶棚不遮住角色的造型主光。工程使用线性色彩空间、HDR 和 MSAA 4x。

车厢采用 URP Lit 材质，顶灯使用独立发光材质，配合暖白局部灯、环境底光、屏幕空间反射与烘焙反射贴图。后处理使用 StarRail 定制 Bloom 和 Tonemapping。当前素材缺少原始 FaceMap 与游戏天空，因此脸部明暗和窗外星云仍有差距。

四阶段静态渲染的对比图、GPT-6 Astra 检验和代码提交记录见[渲染阶段计划](render-plan.md)。[作者说明](https://srshader.stalomeow.com/latest/)是当前材质与管线配置依据；早期 NiloToon 教学 Shader 保留在第三方目录中。

## 资产与制作参数

- [work.json](work.json)：源路径、骨骼映射、车厢比例、角色位置、相机与输出参数。PMX 使用 0.08 米单位换算，车厢另缩放为 0.5，使座椅与约 1.63 米角色的比例适合当前构图。
- [sources.json](sources.json)：原始输入的 SHA-256、提供路径、工具版本、许可与来源；[credits.txt](credits.txt)用于视频画面署名。动作原作者信息未提供，署名保留待补。
- PMX 转换保留 UV、原纹理绑定和表情数据。人形 Avatar 使用实际参与蒙皮的腿部 D 骨链，依据真实绑定骨架校准水平手臂与直腿参考，独立于动作首帧。脚部 IK 关闭，以保留源动作的关节姿态；角色整体高度为 0.05 米，补偿鞋底与地面的间隙。
- 动作按源 30 fps 播放，首尾共 1157 个采样，完整视频约 38.57 秒；输出 1920×1080、H.264。未提供音频，因此不添加音轨。
- 头发、裙摆及相连饰带使用 PMX 原有刚体和关节离线求解，缓存 223 根次级骨骼；保留身体碰撞体，未选中的部位保持原动作。预热两秒，每帧 10 个子步、30 次约束迭代；Unity 在 Animator 后回放缓存，不再实时求解同一套物理。
- 这是骨骼重定向与物理候选，没有源 FBX 之外的面部动画。Blender Bullet 与 MMD 原生求解器存在差异，也没有本作品的正式参考成片，不能声明与原作者作品视觉一致。

## 输出与验收

播放器位于 `build/march7th-train/player/`。关节修复版候选输出位于 `build/march7th-train/candidate-20261027-04-joint-fix/`；录制序列、完成报告、视频和完整解码结果保存在同一输出目录。`candidate-20261027-03-physics/` 为保留错误参考姿态的物理版对照，前两版保留早期导入与脚部 IK 配置。

当前 Unity 静态渲染已完成分阶段视觉检验；本次验收覆盖静态画面，以上历史播放器和视频候选保留原记录。既有源动作参考姿态与关节修复、物理缓存及逐帧姿态校验入口保持原有范围。复现步骤见[运行指南](../../docs/tutorials/unity-first-run.md)，本次外观配置及差距见[渲染阶段计划](render-plan.md)。第三方模型、场景和动作仅限本地使用，不上传、不公开、不再分发。
