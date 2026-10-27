# Unity 本地工程运行指南

仓库根目录为 `C:\repos\MmdAuthorResearchRecovery`，Unity 工程根目录为其中的 `UnityProject/`。使用 Unity 2022.3.62f3 打开后，加载 `Assets/LocalOnly/march7th-train/generated/Work.unity`，点击 Play 播放源动作。

## 资产和配置

`works/march7th-train/work.json` 指定模型、场景、动作、人形骨骼映射、相机和输出尺寸。原始文件、转换后的 FBX、生成材质和场景都位于 `UnityProject/Assets/LocalOnly/march7th-train/`。来源、许可、摘要和署名位于同名作品目录。第三方数据不进入版本控制。动作导出报告同时保存真实静止骨架和源关节角度，避免把动作首帧误当人形参考姿态。

需要重新转换 PMX 时，在仓库根目录运行：

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' --background --factory-startup --python-exit-code 1 --python tools/blender/prepare_assets.py -- --work works/march7th-train/work.json
```

转换脚本只读取源文件，保留原有 UV、材质和表情；Unity 网格不包含 PMX 刚体辅助对象。BIP 原文件仅归档，播放使用用户补充的 FBX。

## 头发与裙摆物理

`work.json` 的 `physics` 指定本地缓存和参与求解的骨骼。制作时导出 Unity 人形动作与脚部 IK 的实际姿态，使用模型原有的刚体、关节、碰撞形状和材质参数在 Blender Bullet 中求解；Unity 播放时只在 Animator 之后应用已烘焙的次级骨骼变换。

更换动作后先重新读取 FBX 的参考骨架与源动作；`--motion-only` 保留已有模型和场景转换结果：

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' --background --factory-startup --python-exit-code 1 --python tools/blender/prepare_assets.py -- --work works/march7th-train/work.json --motion-only
```

更换动作或骨骼映射后，关闭本工程的编辑器，先重建人形参考与作品场景：

```powershell
./tools/run_unity.ps1 -Method MmdStudio.Editor.WorkBuilder.Prepare -Log tmp/physics/prepare.log
```

等待进程退出并确认关节验证通过，再导出姿态：

```powershell
./tools/run_unity.ps1 -Method MmdStudio.Editor.PhysicsExchange.Export -Log tmp/physics/export.log
```

等待导出进程退出，再烘焙：

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' --background --factory-startup --python-exit-code 1 --python tools/blender/bake_secondary_physics.py -- --work works/march7th-train/work.json
```

姿态交换文件放在 `tmp/physics/`；保留的物理缓存和报告放在作品的 `LocalOnly/physics/`。当前配置保留两秒静止预热，以每帧 10 个子步求解头发、裙摆及相连饰带，身体动作和未选中的部位保持原样。脚部 IK 关闭，脚底间隙由作品整体位置控制。Blender Bullet 与 MMD 原生求解器存在差异，实际效果以本次 Unity 候选视频为准。

## 构建与录制

关闭本工程的 Unity 编辑器，再运行：

```powershell
./tools/run_unity.ps1
```

命令返回进程 ID 和日志路径。等待该进程退出，检查日志中的构建结果；成功后播放器位于 `build/march7th-train/player/MmdWork.exe`。需要打开编辑器时运行 `./tools/run_unity.ps1 -OpenEditor`。

每次录制使用新名称。下例录制完整动作；增加 `-Frames 90` 可先录三秒检查片。

```powershell
./tools/render_work.ps1 -OutputName review-new
```

等待播放器退出并确认 `build/march7th-train/review-new/frames/capture.json` 中 `complete` 为 true，再编码：

```powershell
python tools/encode_capture.py build/march7th-train/review-new/frames --output build/march7th-train/review-new/march7th-train.mp4 --credits works/march7th-train/credits.txt
```

编码器拒绝覆盖已有视频，检查序列编号、完成的相机回调、帧间变化与完整解码帧数。当前输入没有音频，输出无音轨。编码帧率、录制吞吐及显示帧率分别报告，不能互相代替。
