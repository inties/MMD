# 打开和复现当前作品

1. 使用 Unity 2022.3.62f3。`tools/prepare_local_dependencies.ps1` 仅复制本机既有依赖，不安装软件。
2. `tools/export_work.ps1` 从 works 中固定摘要的源正式场景读取并导出；不保存 Blender 源场景。
3. `tools/bake_environment.ps1` 求值环境源节点并生成本地图集；`-Force` 重新生成。随后使用 `tools/run_unity.ps1` 导入作品。加 `-OpenEditor -Graphics` 打开新工程，在 Project 中打开 `Assets/LocalOnly/Imported/Production.unity`，按 Play 播放。
4. 菜单 MMD Studio 提供导入、姿态校验和固定帧截图。Baked production timeline 上的 Preview Frame 为输出帧号；运行时从0开始播放，最后一帧为4782。
5. 按 TEST.md 生成证据；同帧外观与短片通过后，才进入完整输出。

本地第三方原始和派生数据不随源码再分发。资产来源与原始限制位于作品 sources/ 和 provenance.json；`.meta` 保留身份，原始资源需要来自已有授权的本地源仓库。
