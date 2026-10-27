---
name: unity-process-environment
description: 本执行环境下Unity许可证与包管理进程的启动边界
metadata:
  type: project
---

Unity 2022.3.62f3 的许可证连接依赖本机客户端 IPC。包管理器 UPM 启动时依赖 `ALLUSERSPROFILE`；该变量缺失曾导致 `The "path" argument must be of type string. Received undefined`，尚未开始解析具体依赖。

**Why:** 许可证IPC和缺失的标准环境变量会伪装成工程或依赖损坏；重装软件、改动既有工程或下载包不能解决该原因。

**How to apply:** 通过 `tools/run_unity.ps1` 启动本仓库。出现相同日志先检查当前进程环境和许可证连接；缺少变量时在启动进程中使用已有 `ProgramData` 补齐，不更改系统全局环境变量或其他 Unity 工程。许可证连接失败时结合当前执行环境诊断。
