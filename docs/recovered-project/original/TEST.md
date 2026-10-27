# 可回放验证

## 执行约定

在仓库根目录使用 PowerShell，工具路径见 [PATH.md](PATH.md)，首次导入见 [入门指南](docs/tutorials/first-run.md)。普通 Python 用于数据检查与标签生成；依赖 `bpy` 的脚本由 Blender 后台运行。

`run_unity.ps1` 和 `render_work.ps1` 启动进程后立即返回；后续步骤须等待进程结束并核对日志、报告和完成标志。重复录制使用新的输出名。

下表 Unity 方法均使用 `MmdStudio.Editor.Validation` 前缀；出图加 `-Graphics -Backend D3D11`，跨 API 对照另用 `-Backend OpenGLCore` 重跑：

```powershell
./tools/run_unity.ps1 -Method MmdStudio.Editor.Validation.ValidatePoses
./tools/run_unity.ps1 -Method MmdStudio.Editor.Validation.ValidateGpuOutline -Graphics -Backend D3D11
```

## 数据、动画与材质

| 入口 | 核对内容 |
| --- | --- |
| `python tools/verify_exchange.py` | 原始与烘焙网格摘要、最终渲染几何、逐材质槽三角数、动画摘要、时间线边界、音乐与静止尾段、导出端蒙皮误差 |
| `ValidatePoses` | 七帧各 201 点的实际 `BakeMesh` 位置，容差 20 微米 |
| `ValidateGpuOutline -Graphics` | GPU 描边与源 Solidify 偏移，容差 20 微米 |
| `ValidateCutHistory -Graphics` | 64 次原始切镜、重复帧和下一连续帧的历史清理 |
| `python tools/verify_ltc.py` | 六组 LTC 面光源能量与 512×512 独立数值积分，最大相对误差阈值 15% |

UV 改动用 `tools/bake_environment.ps1 -Mesh <geometry-id> -Force -ValidateUV` 生成源位置图，将 `MMD_MESH_IDS` 设为所选网格 ID 的逗号列表，运行 `UpdateSelectedAndValidateUv` 核对 GPU 插值位置。

材质绑定变更用 Blender 打开正式源场景，运行 `tools/blender/refresh_material_slots.py`，核对源与动画摘要；重烘焙受影响网格，设置 `MMD_MESH_IDS` 后运行 `RefreshAppearanceReview`。选择性验证结束后清除该环境变量。

## 渲染与同帧对照

| 方法或工具 | 验证用途 |
| --- | --- |
| `PrepareReview` | 固定帧、空间抗锯齿候选、90 帧诊断序列与播放器构建 |
| `CaptureQualityFrames` | 同次绘制的双尺寸图像与源像素重建滤波，结合独立 CPU 结果核对 |
| `tools/compare_frames.py` | 正式 MP4 与 Unity 的相同源帧对照 |
| `tools/compare_apis.py` | 相同帧、尺寸与抗锯齿下的 OpenGL/D3D11 对照 |
| `InspectPhysicalMapping` | 线性 EXR 漫反射、高光、法线，隔离正常阴影、无阴影和仅世界光 |
| `InspectSurfaceResiduals` | 法线图集、原始几何法线和矩形光源阴影足迹 |
| `InspectTextureFiltering` | 全局强制与按纹理过滤，核对实际纹理数量及全局设置 |

截图前检查源 Shader 编译错误，相机保持 16:9。光学与光度参数由 Blender 中的 `tools/blender/export_optics.py` 和 `export_photometry.py` 刷新，两者均核对正式源摘要。

检查时区分 PNG 的 sRGB 字节与线性 EXR，确认参数变体实际生效。连续运动与外观须独立验收，边界见 [渲染参考](docs/reference/rendering-gaps.md) 和 [长期经验](MEMORY.md)。

## 连续录制与音画检查

下例录制源帧 270–569；也可用 `-Frames 90 -StartFrame 900` 生成较短诊断片。

```powershell
./tools/render_work.ps1 -Frames 300 -StartFrame 270 -OutputName review-ten-new
```

完成后核对 `capture.json` 完成标志和 PNG 数量。以下步骤均传 `--capture-directory build/<work-id>/<output-name>`，所列 Blender 脚本位于 `tools/blender/`：

1. Python 运行 `tools/check_capture_frames.py`，检查连续编号、唯一帧与原始切镜。
2. Blender 依次运行 `encode_short.py`、`check_short.py`、`check_audio.py`，检查解码帧数、30 fps、音轨及原曲波形的采样偏移和相关系数。
3. Python 运行 `tools/make_comparison_labels.py`，随后 Blender 运行 `encode_comparison.py`；合成采用实际编码视频，保留署名，原音乐仅播放一次。
4. Blender 再运行 `check_short.py`、`check_audio.py`，均加 `--manifest comparison-encode.json`，分别传 `--report comparison-decoded-check.json` 和 `--report comparison-audio-check.json`。
5. Blender 运行 `check_comparison_sync.py` 核对首尾、切镜处的左右位置和源帧对应，再运行 `export_comparison_previews.py` 导出近景、头发运动与切镜样本。

最后用 Python 运行 `tools/make_acceptance.py`、`tools/make_review.py`，按作品配置生成同区域、同整数倍率的放大图和评审页；这两个脚本不传录制目录。

Blender 调用形式为 `blender.exe --background --factory-startup --python-exit-code 1 --python <script> -- <arguments>`；刷新源材质或光学参数还需在 `--python` 前传入正式源 `.blend` 路径。

全片录制省略 `Frames` 和 `StartFrame` 前须满足 [输出条件](README.md)，另核对 4783 帧、159.433333 秒、整首音乐同步及静止尾段。

## 性能测量

播放器构建完成后顺序测量；`-Label` 使用新名称，避免覆盖旧报告：

```powershell
./tools/run_probe.ps1 -Backend D3D11 -AA SubpixelMorphologicalAntiAliasing -Scale 1 -Label review-new -AwaitExit
./tools/run_probe.ps1 -Backend D3D11 -AA MSAA4 -Scale 1 -Label review-new -AwaitExit
./tools/run_probe.ps1 -Backend D3D11 -AA MSAA4 -Scale 2 -Label review-new -AwaitExit
```

默认预热 32 帧后测量 600 帧，包含完整尺寸同步 RGB 回读，排除源像素重建滤波、编码和写盘。加 `-RecordFrames -Frames 90 -SourceFrame 900` 测含 PNG 写盘的诊断录制；生产录制吞吐取自 `render_work.ps1` 报告。

`-Mode Native` 核对正常相机回调，零回调判为测量失败。编码帧率、回读或录制吞吐、CPU/GPU 耗时和实际显示帧率分别报告，缺少证据的计时标记为不可用。
