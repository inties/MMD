# 三月七自然表情与视线

`MmdStudio.NaturalFaceMotion` 挂在三月七的 Animator 所在物体。组件自动寻找面部网格、`頭`、`左目`、`右目`，只控制现有 71 个 BlendShape 中的 `まばたき`（46）、`口角上げ`（29）、`にこり`（3）以及两根眼骨。

默认眨眼间隔 2.6–5.5 秒，首次约 1.2–2 秒；闭合 55ms、停留 25ms、睁开 110ms，12% 概率追加一次双眨。微笑和眉形分别最多 10、5 权重，约每 3–6 秒缓慢变化。视线在头部坐标中水平 ±5°、垂直 ±2.5°，约每 1.4–3.4 秒换目标，以 0.22 秒 SmoothDamp 过渡。眼骨原有 90° 局部基向保留，转动使用头部轴向。

## 安装

1. 将 `NaturalFaceMotion.cs` 放在 `Assets/Mmd/Runtime/`，等待单文件脚本编译；无需导入模型、烘焙、重建 Animator Controller 或构建播放器。
2. 在已完成骨架、Animator 和网格引用配置后挂组件：

```csharp
var faceMotion = animator.GetComponent<MmdStudio.NaturalFaceMotion>();
if (!faceMotion) faceMotion = animator.gameObject.AddComponent<MmdStudio.NaturalFaceMotion>();
faceMotion.animator = animator;
faceMotion.Rebind();
```

3. 若需长期保存，由统筹保存共享场景；可将上面代码放在 `WorkBuilder.Prepare` 的 `StarRailMaterials.ConfigureController(character, animator);` 后，避免重新生成场景丢失组件。此任务不修改共享场景或构建器。
4. 更新模型或手动替换引用前先禁用组件，让它恢复原始表情权重和眼骨局部旋转；完成引用配置后重新启用，或在停播期间调用 `Rebind()` 采集新基值。

## 更新顺序与通道所有权

| 阶段 | 写入范围 |
| --- | --- |
| Animator | 舞蹈/走/跑、身体和头部 |
| SupportFootContact，50 | 支撑脚腿链 |
| BakedSecondaryMotion，100 | 原有头发、裙摆等缓存（实时次级物理启用时由统筹协调停用） |
| RealtimeSecondaryMotion，200 | 头发、裙摆、胸部 |
| NaturalFaceMotion.LateUpdate，300 | 三个专用 BlendShape、未映射的左右眼骨 |

组件不调用 `Animator.Play/Update`，不改速度、控制器、根位移、头部或身体骨骼。眼骨使用绑定时的旋转做绝对偏移，不逐帧累加。Humanoid 眼骨一旦映射到同一目标，组件将停用程序视线并警告。

安装前的 MCP 检查已确认：当前三月七的 `GetBoneTransform(LeftEye/RightEye)` 均为 null；舞蹈 `Take 001` 只有恒零 Humanoid 眼睛肌肉曲线，没有这两根眼骨的 Transform 曲线，也没有 BlendShape 曲线。当前通道由本组件独占。新增控制器/片段应延续这个约定：不要直接绑定上述三个 BlendShape 或眼骨 Transform；若需要完整面部动画，先禁用本组件。运行时组件无法枚举 `UnityEditor.AnimationUtility` 的曲线绑定。

现有 PMX 次级缓存包含 223 根骨骼，缓存名单不含 `頭`、`左目`、`右目`。

随机数使用组件私有种子，不改变 Unity 全局 Random 状态。`Blink01`、`Expression01`、`GazeAngles`、`GazeEnabled`、`BlinkCount` 可供少量 MCP 读数；不逐帧输出日志。

## 最小验证

2026-11-06 在本机 SIH-D-2852、Unity 2022.3.62f3 / Unity MCP 的目标工程以临时运行时组件和距面部约 0.6 米的临时镜头完成 5.513 秒播放。闭眼权重 0→100→0，共 3 次眨眼；微笑/眉形权重达到 3.513/1.757；视线从 (-3.605°, -1.678°) 缓动至 (-0.405°, 1.583°)。舞蹈 normalizedTime 从 0.01839 前进到 0.16147，状态哈希保持 1218321915、速度为 1，手部位置随舞蹈变化。禁用组件后，三个权重恢复 0，两眼恢复 (90°, 0°, 0°)。Console 错误为 0，播放已自动停止，共享场景未保存。

[少量数据样本](../../UnityProject/tmp/natural-face-motion-20261106-171246/report.json)、[闭眼截图](../../UnityProject/tmp/natural-face-motion-20261106-171246/blink.png)、[睁眼截图](../../UnityProject/tmp/natural-face-motion-20261106-171246/open.png) 均仅保存在本地 tmp。截图只确认眨眼闭合和睁眼；表情起伏与视线移动仍需在持久挂载后的用户镜头下目视验收。未运行模型重导入、烘焙、构建或长时间验证。

临时探针首次使用 System.Action 订阅 EditorApplication.update 时编译失败，已停止播放并通过 Unity 反射核实所需 CallbackFunction 类型，修正后本次播放通过。生产组件编译通过。独立组件仍需由统筹按安装步骤持久挂载到共享场景；本验证只临时运行时挂载。

## 集成记录建议

`PROGRESS.md`：`2026-11-06 Added：通过 NaturalFaceMotion 在 Animator 后更新专用 BlendShape 和未映射眼骨，实现自然眨眼、轻微表情与缓动视线，保留身体舞蹈。`

`PATH.md`：`UnityProject/Assets/Mmd/Runtime/NaturalFaceMotion.cs` 为自然表情运行时入口；本说明为安装与更新顺序参考。
