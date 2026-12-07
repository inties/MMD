# 三月七交互验证

日期：2026-11-06。目标工程为 `C:\repos\MmdAuthorResearchRecovery\UnityProject`，Unity 2022.3.62f3 / URP 14.0.12，通过本机 Unity MCP 操作。

正式场景为 `Assets/LocalOnly/march7th-train/generated/Work.unity`。角色已持久挂接 NaturalFaceMotion、CharacterMotionStateMachine、CharacterMovementConstraint、SupportFootContact 和 RealtimeSecondaryMotion；车厢挂接九个简化盒碰撞。WorkPlayback 保持启用，状态机接管时跳过旧片尾重播。WorkBuilder.ConfigureInteraction 复用现有对象完成装配，生成入口调用同一方法；本轮直接增量保存当前场景，没有执行完整 Prepare、反射烘焙、模型转换或播放器构建。

| 项目 | 本轮结果 |
| --- | --- |
| 表情和视线 | 正常近景可见闭眼、睁眼及瞳孔偏转，微笑变化较轻。场景参数为 smile 18、brow 8、gaze ±8°/±4°；复用现有 BlendShape 和眼骨。 |
| 状态与移动 | 8.204 秒完成 Dance→Walk→Run→Walk→Dance；424 个正常帧及 424 次相机渲染完成回调。走/跑规范化时间分别达到 2.2768、2.0414，原播放器保持启用且没有打断循环。 |
| 接触 | 实际车厢内出现阻挡、接地、支撑权重与抬脚释放；根位移约 4.065 米，由 CharacterController 统一施加。 |
| 缓存归属 | 普通舞蹈采用原缓存加六胸骨实时叠加，走跑采用实时；状态切换期间互斥检查通过。 |
| 舞蹈胸部 | 独立 120 帧数值短验通过，223 根缓存骨逐帧位置与旋转分量误差为零；这是求解预览，不是 GPU 性能测量。 |
| 走跑裙摆 | **未通过**。原真实走跑报告的最大骨端胶囊穿入 37.408 毫米，横向长度变化 2.102（约 210%）；本轮可视检查不覆盖或撤销该失败。 |

[正常播放报告](../../UnityProject/tmp/integration-20261106-173831/normal-play-report.txt)和[少量样本](../../UnityProject/tmp/integration-20261106-173831/normal-play-samples.csv)记录状态、视线、表情、支撑及缓存归属。[闭眼画面](../../UnityProject/tmp/integration-20261106-173831/face-blink.png)、[视线画面 A](../../UnityProject/tmp/integration-20261106-173831/face-gaze-a.png)、[视线画面 B](../../UnityProject/tmp/integration-20261106-173831/face-gaze-b.png)及[末段表情](../../UnityProject/tmp/integration-20261106-173831/face-expression-late.png)来自正常播放的临时近景，已逐张检查。原远景下轻微眼球与口角运动会较难辨认；近景仅用于验证，没有保存到用户相机。

[舞蹈胸部报告](../../UnityProject/tmp/secondary-motion/validation-dance-baked-breasts.json)与[真实走跑失败报告](../../UnityProject/tmp/locomotion/validation-real-walk-run.json)保留各自范围。裙摆失败定位到受 45° 限位的裙骨，且原始目标骨端与简化大腿胶囊存在重叠；阻尼、接触方向和角限三次局部实验均未改善，已恢复原实现并停止扩大求解器。碰撞目前检查骨端与胶囊，不代表完整网格或自碰撞已经通过。

停播后已核对：正式组件仍存在，播放器启用、原角色 active=true、无临时 smoke/floor 对象，场景 dirty=false。角色起始位置 (0, −0.004, 0)、车厢根比例 1、相机位置 (0.120, 1.290, 3.380)、原旋转和 FOV 38 保留。当前生成配置同步角色高度和车厢比例；完整 Prepare 仍属于重建流程，不用于保存任意手调场景。

过程限制：首次编辑器状态读取超时两秒，随后读取成功；首次近景探针发现播放未运行、播放器处于禁用状态，未开始采样，恢复并保存后完成上述有效短验。Console Error 为零，仍有既有的 MSAA 开启导致 TAA 停用警告。Git status 返回“必须在工作树中运行”，本轮使用文件哈希守卫和精确锚点保护已有修改，未改 Git 配置或提交。

集成前的当前场景副本、磁盘场景和两个共享脚本备份位于 `UnityProject/tmp/integration-20261106-173831/`。素材限本地使用，源文件及派生片段的哈希见 sources.json。
