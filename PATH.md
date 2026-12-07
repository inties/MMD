# 路径地图

当前仓库：`C:\repos\MmdAuthorResearchRecovery`，维护 MMD 资料及本次重新建立的 Unity 制作工程。原工程的历史路径和验收状态不沿用到新工程。

根目录 Git 管理资料、作品配置和效果记录；`UnityProject/` 保留独立 Git 历史，管理 Unity 代码、依赖和工程设置。

## 当前目录

| 路径 | 职责 |
| --- | --- |
| `docs/reference/` | 素材目录、下载与许可表、作者渲染资料和出处索引 |
| `docs/recovered-project/` | 原项目文档的恢复说明、原文归档与来源记录 |
| `docs/decisions/` | 仓库范围与结构说明 |
| `memory/` | 长期经验及反馈，由 MEMORY.md 索引 |
| `works/` | 当前作品配置、来源与许可、候选验收记录，以及明确标注的历史作品说明 |
| `UnityProject/` | Unity 工程、依赖锁与项目设置 |
| `UnityProject/Assets/Mmd/` | 通用导入构建工具、播放器与固定版本 Shader |
| `UnityProject/Assets/Mmd/Runtime/` | 表情、走跑状态机、移动接触与次级运动组件；由 WorkBuilder.ConfigureInteraction 统一挂接 |
| `UnityProject/Assets/LocalOnly/march7th-train/locomotion/` | 固定来源的本地走跑素材、Humanoid 派生片段和交互控制器 |
| `works/march7th-train/interaction-validation.md` | 正式场景交互验证、证据入口与剩余裙摆问题 |
| `UnityProject/Assets/LocalOnly/` | 不入 Git 的受限原始素材和派生资产 |
| `tools/`、`tools/blender/` | 本地资产转换、Unity 启动、录制和视频编码入口 |
| `tools/vendor/` | 固定版本的转换依赖及许可 |
| `build/` | 不入 Git 的播放器、录制序列和候选视频 |
| `outputs/` | 需要保留的渲染阶段对比、视觉检验和参数记录 |
| `tmp/` | 可删除的临时代码、日志与验证暂存 |


## 本机依赖

| 工具 | 路径或定位方式 |
| --- | --- |
| Unity 2022.3.62f3 | `C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe` |
| Blender 5.2 | `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe` |
| Python 3.12 | `C:\Users\dengliyuan01\AppData\Local\Programs\Python\Python312\python.exe` |
| URP | Unity 内置包源，版本由 `UnityProject/Packages/` 锁定 |
| FFmpeg | Python 包 `imageio-ffmpeg`，通过包 API 定位 |
