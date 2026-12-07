# 001：资料仓库边界

当前仓库维护 MMD 资料与根据新素材重新建立的 Unity 工程。目录职责以 [PATH.md](../../PATH.md) 为准；历史作品说明不表示旧工程、资产或验收产物仍然存在。当前作品配置在 `works/`，受限素材和派生数据在 `UnityProject/Assets/LocalOnly/`，录制输出在 `build/`，临时验证在 `tmp/`。

原文归档保持不变。误删前的 Unity 工程、导出工具和构建文件不属于当前可用内容；新工程的实现和验证独立记录。原工程结构保存在 [历史归档](../recovered-project/original/docs/decisions/001-project-layout.md)。

## Git 恢复点

同一个远端使用 `master` 保存资料仓库，使用 `unity-main` 保存独立的 Unity 历史。这个资料恢复点对应 Unity 提交 `f9ecdb417fbf892b9d9ba7eae2c685d8888681c6`。

```powershell
git clone --branch master '<远端地址>' MmdAuthorResearchRecovery
Set-Location MmdAuthorResearchRecovery
git clone --branch unity-main '<远端地址>' UnityProject
git -C UnityProject checkout --detach f9ecdb417fbf892b9d9ba7eae2c685d8888681c6
```

如需原样恢复当前场景，还需要从本地副本放回 `UnityProject/Assets/LocalOnly/march7th-train/`。其中包含原始素材、派生文件和保存了手调设置的场景。素材来源见[作品说明](../../works/march7th-train/README.md)，本机依赖及重新生成步骤见[运行指南](../tutorials/unity-first-run.md)。
