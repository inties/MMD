# 普拉娜《好梦歌》Unity 迁移

源作品为Classroom B、角色方案1、clean-anime-v1正式64采样完整成片。资产来源和限制见 provenance.json 与 sources/。本地非商业使用；不得上传或公开源动作及其烘焙派生数据。

输出时间线0–4782，30fps，159.433333秒；源场景61–4843的隐藏物理预热已经排除。音乐157.966521秒，保留1.466813秒静音尾部。运行时380根实际加权骨骼、32个相对形变；保留完整逐帧姿态，未做关键帧精简。

本地工程：`UnityProject/Assets/LocalOnly/Imported/Production.unity`。验证结果：`build/validation/`。同帧证据：`build/comparison/compare-*.png`。诊断短片：`build/short/unity-diagnostic.mp4`（源时间30–33秒，90帧）。

当前动画数据已通过独立Unity蒙皮数值核对，外观未验收，完整Unity成片未输出。渲染差异及适用边界见 [渲染参考](../../docs/reference/rendering-gaps.md)。
