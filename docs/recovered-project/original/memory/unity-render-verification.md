---
name: unity-render-verification
description: Unity同帧蒙皮缓存和隐藏窗口性能计数的验证方法
metadata:
  type: project
---

同一个编辑器帧内多次SubmitRenderRequest会复用蒙皮结果，即使骨骼Transform已经改变、BakeMesh数值正确，后续图片仍可能保留首个姿态。静帧诊断使用新建短生命周期蒙皮渲染器；连续运动和TAA需要正常原生渲染循环。隐藏窗口的Update计数也不代表GPU完成绘制。

**Why:** 相机与骨骼数据已正确改变时，错误的截图或计数方法仍会产生可信外观的假结果。该问题曾导致一组同帧姿态截图和首次性能计数被作废，失败记录保留在validation-history.json。

**How to apply:** 固定姿态先独立验证BakeMesh，再检查图像确实变化。隐藏窗口用显式GPU渲染与同步像素回读测输出吞吐；正常相机循环必须有endCameraRendering回调佐证，缺少回调时该测量失败。单独报告CPU/GPU计时可用性、编码fps和物理显示是否测量。不要用同编辑器帧手动渲染验证TAA运动历史。
