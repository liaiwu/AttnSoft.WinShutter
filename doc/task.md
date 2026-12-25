# 任务总览

## 当前主题
把 WinShutter 做成能真上现场用的 .NET 桌面进程只读取证工具

## 主题目标
一条命令读出一个运行中桌面程序的线程与栈、句柄压力、两棵控件树，输出稳定 JSON；随后加上控件的值与多次采样对比。

## 任务队列
本表只到**主题级**；细粒度待办、验收标准与状态一律看 `doc/active/plan.md`（两处都列任务必然腐烂）。

| 状态 | 任务 | 一句话 |
|------|------|--------|
| 完成 | split-core-cli-mcp | 三层骨架：Core 引擎库 ＋ CLI ＋ MCP（2026-12-24 判 complete） |
| 完成 | read-control-values | 读编辑器值与网格数据；含通用数据源解析与表归属到窗体 |
| 完成 | find-referrers | 反查引用链：谁在攥着不放、经哪些字段（2026-12-24 判 complete，含链语义与取目标口径） |
| 待验收 | wire-list-controls | 四条缺口已接完（列表控件接线＋`BindingSource` 解包＋`mainView` 回跳＋计数独立上限），net10 靶一正一反实测全中，**已提交推送 `939f894`**；不判 complete——4.8 现网那一发未跑（验收第 3 条）|
| 排队 | sample-and-diff | **下一个**：`--watch` 前台采样；MCP 会话内连续快照与 `diff` |
| 排队 | dual-bitness-release | x86/x64 自包含发布、位数 launcher、golden 回归 |
| 排队 | read-from-dump | 从崩溃转储读值（此时没有 UIA） |
| 排队 | ui-portrait | 一份 JSON 把身份+值+坐标+线程拼齐 |

## 已完成主题
| 主题 | 时间 | 归档 |
|------|------|------|
