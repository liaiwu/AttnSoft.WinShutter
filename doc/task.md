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
| 完成（带 warning） | wire-list-controls | 四条缺口接完 ＋ 现网 4.8 三发回显，**2026-12-25 归档** `archive/2026-12-25-wire-list-controls/`；两条 warning：`entries` 从未命中（**2026-12-27 现网已命中，此条销**，见 `doc/active/progress.md` 续 7）、「≥N」分支未验 |
| **在跑** | values-gap-closeout | 值层现网缺口收口。已做完：`currencymanager` 措辞降格、原生 `TreeView`、`typed-dataset-derive`、UIA 取消＋属性打包、归属按控件各带一份＋列名指纹、`net48` 双目标、`MetaProbe`、自述收成 `Trace` 一处、双位数发布＋位数 launcher、窗体计数键与 `--name` 二层筛、4.8 那棵树错位的三因、**绑定列名**（解 `Control` 的 PropertyStore 属性袋）、**两发之差**（CLI `--watch` ＋ MCP 第三个工具 `diff`）、**控件掉出 ControlView 树的成因**（目标主窗被最小化）、**超时后输出部分树与 UIA 计时归因**（后两件 2026-12-27 在自建慢 provider 上第一次跑通，顺带查出两条新账：往返基线无效、host 互斥在超时后有洞）。提交状态一律现取（`git log --oneline -3`、`git status --porcelain`），本表不抄哈希——抄过两轮都漂；D35／D36／D37／D38／D40／D41、往返基线、复核修复与值层排序全序修复已完成并实测（同构 314/314 差集 0/0）；现网一发销掉 D40 4.8 活进程、UIA 缓存打包、`currencymanager` 三件；Law 2026-12-27 已把复核后四项**全裁并办完**：建 4.8 常驻靶 `test/CtlTarget48/`（产物 11→12，顺手把「net48 产物打真 4.8 活进程」验穿）、`SameCheck` 差分档数法、`--watch` 撞闸语义、现网再扫一发 `--referrers`（「关了还活着」首次有机制级证据）。又收掉三件：`entries` 现网第一发就撞上（**原判据的键名是错的**，条目数组归 `fields.listitems`）；**D47** 未绑定原生列表框把 `entries` 数组的容量当条数（现网真 3522 报成 4096，常驻判据进 4.8 靶头 ⑤）；**D48** dump 的位数由工具自己读、`--arch` 降为可省（顺带验实：64 位写手造的 32 位 dump 是读不动的死路，正路 `dotnet run tools\make-dump.cs -a x86`）。再收两格：**值层排序补成全序**、**D42 唯一剩的 `editors[].windowThread`**（窗口归属线程，2026-12-27 落地并实测：靶上全等于消息泵那条线程的 tid 且由 ClrMD 的栈独立对上、dump 档整档闸掉并 `notApplicable` 点名、两前端同构 314→**317**）。Todo **49 完成／1 未完成**：只剩 `uia-walk-subprocess`（触发线 dormant，本地推不动）｜ 细目见 `doc/active/plan.md` |
| 完成 | sample-and-diff | `--watch` 前台采样（stdout 变 NDJSON）＋ MCP 会话内 `diff`（2026-12-27 实测；比较器只有 Core 一份，两前端同形由 SameCheck 的差分一轮钉） |
| 完成 | dual-bitness-release | x86/x64 自包含发布、位数 launcher、golden 回归（2026-12-27：三方键路径差集 0、值层去耗时逐字节等；x86 那一路用真 32 位托管进程验过） |
| 完成 | read-from-dump | 从崩溃转储读值（此时没有 UIA）——2026-12-27 实测：4.8 与 net10 的 dump 都读通，同一靶活体 vs dump 值层零不等；`--arch` 已降为可省（D48），64 位写手造的 32 位 dump 验实是死路 ｜ 细目见 `doc/active/progress.md`（续 6／续 8） |
| 完成 | ui-portrait | **整份画像不做**（D42：身份+值+坐标+三棵树同一份结果里都有，再拼一份只让默认档体积翻倍），只落 `editors[].windowThread` 一格（窗口归属线程，2026-12-27 实测）｜ 细目见 `doc/active/plan.md` 同 slug 那条 |

## 已完成主题
| 主题 | 时间 | 归档 |
|------|------|------|
