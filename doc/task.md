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
| 完成（带 warning） | wire-list-controls | 四条缺口接完 ＋ 现网 4.8 三发回显，**2026-12-25 归档** `archive/2026-12-25-wire-list-controls/`；两条 warning：`entries` 从未命中、「≥N」分支未验 |
| **在跑** | values-gap-closeout | 值层现网缺口收口。已做完：`currencymanager` 措辞降格、原生 `TreeView`、`typed-dataset-derive`、UIA 取消＋属性打包、归属按控件各带一份＋列名指纹、`net48` 双目标、`MetaProbe`、自述收成 `Trace` 一处、双位数发布＋位数 launcher、窗体计数键与 `--name` 二层筛、4.8 那棵树错位的三因、**绑定列名**（解 `Control` 的 PropertyStore 属性袋）、**两发之差**（CLI `--watch` ＋ MCP 第三个工具 `diff`）、**控件掉出 ControlView 树的成因**（目标主窗被最小化）、**超时后输出部分树与 UIA 计时归因**（后两件 2026-12-27 在自建慢 provider 上第一次跑通，顺带查出两条新账：往返基线无效、host 互斥在超时后有洞）。已推送 `9c6dca9`／`9c08055`；D35／D36／D37／D38／D40／D41、往返基线、复核修复与值层排序全序修复已完成并实测（工作区未提交，同构 314/314 差集 0/0）；现网一发销掉 D40 4.8 活进程、UIA 缓存打包、`currencymanager` 三件；Law 2026-12-27 已把复核后四项**全裁并办完**：建 4.8 常驻靶 `test/CtlTarget48/`（产物 11→12，顺手把「net48 产物打真 4.8 活进程」验穿）、`SameCheck` 差分档数法、`--watch` 撞闸语义、现网再扫一发 `--referrers`（「关了还活着」首次有机制级证据）。Todo 45 完成／4 未完成，剩的全挂现网：`read-from-dump`、`entries`（见 `doc/active/plan.md` Todo）｜ 细目见 `doc/active/plan.md` |
| 完成 | sample-and-diff | `--watch` 前台采样（stdout 变 NDJSON）＋ MCP 会话内 `diff`（2026-12-27 实测；比较器只有 Core 一份，两前端同形由 SameCheck 的差分一轮钉） |
| 完成 | dual-bitness-release | x86/x64 自包含发布、位数 launcher、golden 回归（2026-12-27：三方键路径差集 0、值层去耗时逐字节等；x86 那一路用真 32 位托管进程验过） |
| 排队 | read-from-dump | 从崩溃转储读值（此时没有 UIA） |
| 排队 | ui-portrait | 一份 JSON 把身份+值+坐标+线程拼齐 |

## 已完成主题
| 主题 | 时间 | 归档 |
|------|------|------|
