# Unity MMD Studio

正式仓库位于 `C:\repos\UnityMmdStudio`。原 Codex 目录保留同盘硬链接兼容副本，文件内容共享；后续开发和 Git 操作请统一使用正式仓库。

独立的本地 MMD 制作与渲染工程。首部迁移作品为普拉娜《好梦歌》教室完整舞蹈，视觉基准为既有 Blender EEVEE 正式 64 采样成片。完整动画已可播放，并按用户明确授权导出 [2560×1440、MSAA4 全片候选](build/prana-haomengge-classroom-full/full-1440p-msaa4/unity-full.mp4)，外观尚未验收。

工程使用 Unity 2022.3.62f3，源 Blender 为 5.2.1 LTS。第三方资产及派生数据仅供已授权的本地非商业制作，来源和许可记录在 `works/`。

## 打开与复现

已有本地资源时，打开 `UnityProject/`，加载 `Assets/LocalOnly/Imported/Production.unity`，按 Play 播放完整时间线。

首次复现按顺序运行以下入口，具体操作见 [入门指南](docs/tutorials/first-run.md)：

1. `tools/prepare_local_dependencies.ps1`：准备本机已有依赖。
2. `tools/export_work.ps1`：读取源场景并导出作品数据。
3. `tools/bake_environment.ps1`：烘焙环境材质。
4. `tools/run_unity.ps1`：导入 Unity 工程。

外部路径见 [PATH.md](PATH.md)，完整步骤见 [迁移工作流](docs/workflows/migration.md)。

动作、模型和场景的下载入口、使用限制、Shader 与作者渲染经验见 [MMD 素材与制作资料索引](docs/reference/mmd-resources/README.md)。

## 评审与状态

本地 [评审页](build/review.html) 提供 10 秒左右同步对比片、同区域放大、七帧对照与抗锯齿候选；该页面需要本地生成的评审资源。验收区间为源帧 270–569（9–19 秒），涵盖角色近景、头发运动和四次原始切镜。左右使用实际编码视频，静态图标明编码前后。

墙面与地板的高频纹理、软阴影局部形状和金属细高光仍有差异，时间抗锯齿（TAA）仍有拖影，当前采用空间抗锯齿候选。现有测量可说明录制或回读吞吐，尚无独立 GPU 耗时和实际显示帧率的成功证据。技术边界见 [渲染参考](docs/reference/rendering-gaps.md)，数据检查通过不代表外观验收通过。

评审复现与音画检查见 [TEST.md](TEST.md)，区域及选项由 [作品验收配置](works/prana-haomengge-classroom-full/acceptance.json) 维护。全片输出前须完成视觉验收，或取得用户对候选全片输出的明确授权；候选输出仍须经过外观验收才能作为交付。

项目成果见 [PROGRESS.md](PROGRESS.md)，工程边界见 [架构决定](docs/decisions/001-project-layout.md)。
