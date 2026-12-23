# 任务总览

## 当前主题
把 WinShutter 做成能真上现场用的 .NET 桌面进程只读取证工具

## 主题目标
一条命令读出一个运行中桌面程序的线程与栈、句柄压力、两棵控件树，输出稳定 JSON；随后加上控件的值与多次采样对比。

## 任务队列
| 状态 | 任务 | 一句话 |
|------|------|--------|
| 在跑 | split-core-cli-mcp | 三层骨架：Core 引擎库 ＋ CLI ＋ MCP |
| 排队 | read-control-values | 读编辑器值与网格数据 |
| 排队 | sample-and-diff | `--watch` 前台采样；MCP 会话内连续快照与 `diff` |
| 排队 | dual-bitness-release | x86/x64 自包含发布、位数 launcher、golden 回归 |
| 排队 | read-from-dump | 从崩溃转储读值（此时没有 UIA） |
| 排队 | ui-portrait | 一份 JSON 把身份+值+坐标+线程拼齐 |

## 已完成主题
| 主题 | 时间 | 归档 |
|------|------|------|
