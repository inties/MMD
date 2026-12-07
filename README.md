# MMD 项目迁移清单

资料和作品配置保存在 `master`，Unity 工程保存在 `unity-main`。新电脑上的目录结构、对应提交和检出命令见 [Git 恢复说明](docs/decisions/001-project-layout.md#git-恢复点)。

## 本地素材

要原样恢复当前作品，复制整个 `UnityProject/Assets/LocalOnly/march7th-train/` 到新电脑的同一路径，保留 `.meta` 文件。素材和派生文件按项目约定在本机之间传输。下表中的路径相对于该素材目录。

| 路径 | 内容与恢复方式 |
| --- | --- |
| `source/motion/` | 优先复制 `export.fbx`、`export.bip` 和 `export.json`。其中 FBX 用于当前播放，BIP 是原始输入，JSON 记录导出的骨骼信息。舞蹈没有已登记的下载地址。 |
| `source/character/`、`source/stage/` | 三月七模型及贴图、观景车厢模型及贴图。下载来源和校验值见 [素材来源](works/march7th-train/sources.json)。 |
| `locomotion/` | 走跑源骨架和动画有固定下载版本。为保留当前交互效果，一并复制已经转换的走跑、舞蹈片段和动画控制器。来源见 [走跑素材记录](works/march7th-train/locomotion-sources.json)。 |
| `converted/`、`generated/`、`physics/` | 包含转换后的网格、生成材质、手调场景 `generated/Work.unity` 和物理缓存。需要复现当前场景时整组复制。重新生成的步骤见 [Unity 运行指南](docs/tutorials/unity-first-run.md)。 |

`build/` 和 `UnityProject/Library/` 可从工程重建，迁移时可跳过。新电脑放回素材后，用 Unity 2022.3.62f3 打开 `UnityProject/`，加载 `Assets/LocalOnly/march7th-train/generated/Work.unity` 并播放检查。
