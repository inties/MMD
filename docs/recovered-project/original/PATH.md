# 路径地图

正式仓库：`C:\repos\UnityMmdStudio`。原 Codex 工作目录仅作兼容入口；后续开发和 Git 操作统一使用正式仓库。

## 项目入口

| 路径 | 职责 |
| --- | --- |
| `UnityProject/` | Unity 工程、项目设置与依赖锁 |
| `UnityProject/Assets/Mmd/Editor/` | 通用本地导入与验证工具 |
| `UnityProject/Assets/Mmd/Runtime/`、`UnityProject/Assets/Mmd/Resources/` | 时间线播放、渲染实现与运行时资源 |
| `UnityProject/Assets/LocalOnly/` | 不入 Git 的本地派生资产 |
| `UnityProject/Assets/StreamingAssets/LocalOnly/` | 不入 Git 的完整烘焙时间线 |
| `tools/`、`tools/blender/` | 构建与校验入口、只读 Blender 导出工具 |
| `works/` | 作品参数、资产来源与验收记录 |
| `docs/tutorials/`、`docs/workflows/` | 入门与操作流程 |
| `docs/reference/`、`docs/decisions/` | 技术参考与设计决定 |
| `docs/reference/mmd-resources/` | MMD 素材、许可核验、Shader 与作者渲染制作资料 |
| `memory/` | 长期经验条目，由 [MEMORY.md](MEMORY.md) 索引 |
| `build/` | 现有制作流水线的本地构建、录制与评审输出，不入 Git |
| `tmp/` | 可删除的临时代码、日志与验证暂存 |

## 外部依赖

| 依赖 | 本机位置或来源 |
| --- | --- |
| Unity 2022.3.62f3 | `C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe` |
| Blender 5.2 | `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe` |
| Python 3.12 | `C:\Users\dengliyuan01\AppData\Local\Programs\Python\Python312\python.exe` |
| 只读 Blender 源仓库 | `C:\Users\dengliyuan01\Documents\Codex\2026-10-15\task-4` |
| 只读 URP 离线包来源 | `C:\Users\dengliyuan01\Documents\Codex\2026-10-15\task-2\ChillReconstruction\LocalPackages`，仅复制依赖 |
| LTC 面光源参考数据 | [作者仓库](https://github.com/selfshadow/ltc_code)，固定版本与许可见 `UnityProject/Assets/Mmd/ThirdParty/Ltc/` |
