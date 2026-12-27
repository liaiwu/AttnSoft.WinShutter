# WinShutter

**Capture and drive .NET desktop apps from the outside — a process & UI inspector built for AI agents.**

> 简体中文（主文档）：[README.md](README.md)

WinShutter takes a *shutter* of a running .NET desktop application: its managed threads and stacks, lock/exception state, GDI/USER handle pressure, and its full control tree (names, values, geometry) — as structured JSON an AI agent can reason over. It targets the hard-to-reproduce class of desktop problems: *"the button does nothing"*, *"it gets slower the longer it runs"*, *"I closed the window but memory never comes back"* — where the symptom is transient and the logs are silent.

> Status: **early / alpha.** The read path (inspect a live process or a crash dump) is the current focus. UI *automation* (set a control value, invoke a button) is planned behind an explicit, audited write layer — see [Safety](#safety--read-first).

## Why

Diagnosing a stuck or leaking WinForms/DevExpress desktop app usually means: guess → add logging → ship → wait days to reproduce. WinShutter collapses that to *point at the process, capture a JSON snapshot, read it*. It lines up two layers an ordinary debugger or a log file doesn't capture in one shot:

- **Managed internals** via [ClrMD](https://github.com/microsoft/clrmd) — real thread stacks, per-thread lock counts, unhandled exceptions, and object state on the heap (control edit-values, bound data rows) — with **no breakpoint, no pause beyond a short snapshot, and no mutation**.
- **The UI layer** via Win32 and UI Automation — the control tree with `AutomationId`, labels, `ControlType`, screen rectangles and per-node HWND — including menus and grid column headers that a pure Win32 walk misses (true for the default mode; with off-screen subtree trimming on, off-screen menus/headers are not in the tree).

WinShutter is explicitly **not a debugger**: ClrMD is a *diagnostic*, not a debugging, API. For breakpoints/stepping use a real debugger.

## What it can read

| Subsystem | Source | What you get |
|---|---|---|
| Process | ClrMD | managed threads, full call stacks, `ManagedThreadId`, `LockCount`, current exception, GC/finalizer flags |
| Resources | Win32 `GetGuiResources` | GDI / USER object counts **and their peak** (handle-leak signal) |
| Windows tree | Win32 (`EnumThreadWindows` / `EnumChildWindows`) | every window with ancestor-aware real visibility, enabled state, class, rect |
| UIA tree | UI Automation (`System.Windows.Automation`) | controls with `AutomationId` / `Name` / `ControlType` / rect / HWND, plus menus & grid column headers (default mode; not with `--uia-trim-offscreen` for off-screen ones) |
| Referrer chains | ClrMD GC-root walk (`--referrers`) | which GC root — through which field / array element — is still holding an object alive; the only way to tell "closed but retained" from "garbage awaiting collection" |
| Snapshot diff | `--watch` / MCP `diff` (one shared `Core` comparator) | editor values that changed, table row counts that changed, forms added/removed, and counter deltas; identity-and-counts only, no geometry |
| Dump | `--dump <dmp>` | the same process inspection offline, from a saved crash dump |

Dual-bitness: ships **x86 and x64** builds, because a .NET inspector must match the target's bitness — an x64 reader cannot inspect an x86 process. One command lays out the whole set: `tools\publish-both.cmd` produces `publish\` containing a bitness launcher (`WinShutter.exe`) plus the two self-contained builds in `x86\` and `x64\`. The launcher only asks what bitness the target is, then forwards arguments and output **unchanged**, so there is one name to remember on site. When it cannot tell (`--help`, same-name ambiguity, a dump without `--arch`) it picks the x64 build — "I won't guess" always comes from the engine, never from the launcher.

The engine also targets **net48** (dual `net10.0-windows` and `net48`): a machine that only has .NET Framework 4.8 — which Windows ships — needs no runtime install, and UIA comes from the copy already in the GAC.

## Architecture

```
WinShutter.Core   read-only engine (ClrMD + Win32 + UIA) — library; no stdout, no arg parsing
WinShutter.Cli    thin console front-end: parse args → Core → JSON on stdout, log on stderr
WinShutter.Mcp    stdio MCP server over the same Core — expose inspection as named tools
WinShutter.Launcher  bitness launcher (net48): ask once which bitness the target is, then start x86\ or x64\ — output is copied byte for byte
```

All four share `WinShutter.Core` and one stable JSON contract. `stdout` is reserved for machine output (result JSON / MCP frames); all diagnostics go to `stderr` — never mixed. Distribution is a self-contained **folder**, not a single file — single-file publishing isn't known to break, but ClrMD's dac (native) lookup after extraction into a temp directory has never been verified here, so folders it is. NativeAOT is intentionally **not** a goal because ClrMD and the WPF UIA client are reflection/COM-based and do not support it.

## Quick start

```bash
git clone https://github.com/liaiwu/AttnSoft.WinShutter
cd AttnSoft.WinShutter
dotnet build -c Release

# snapshot a live process (result JSON on stdout, log on stderr)
dotnet run --project src/WinShutter.Cli -- --pid 12345 --ui --uia

# or locate the live target by process name (no .exe needed; ambiguous matches are narrowed first by "is it a .NET process", then by "does it have a visible main window"; still ambiguous → refused, use --pid)
dotnet run --project src/WinShutter.Cli -- --name MyApp --ui

# offline from a dump
dotnet run --project src/WinShutter.Cli -- --dump crash.dmp --arch x64

# don't know the process name? discover first: pid / bitness / loaded CLR / window title / working set (touches no process)
dotnet run --project src/WinShutter.Cli -- --list          # --list-all includes system noise

# Read control values: editor values (editors) and the data tables behind grids (tables); they join the UI trees on HWND
dotnet run --project src/WinShutter.Cli -- --pid 12345 --values --ui --uia

# Keep sampling and report what changed each tick: stdout becomes NDJSON — one document per line
# (first a snapshot, then per tick "snapshot + its diff against the previous one")
dotnet run --project src/WinShutter.Cli -- --pid 12345 --values --watch 2 --watch-count 5

# "It closed but it won't go away" — walk GC roots and report what still holds it
dotnet run --project src/WinShutter.Cli -- --pid 12345 --referrers OrderDialog
```

> **Reading referrer chains:** `referrers.targets[].paths[]` is a root-to-object chain and each `hops[].edge` names the
> field or array element you went through (e.g. `field _items` → `array element +0x20`). `hops` lists only edges
> **between objects**: when a root holds the target directly it is empty — **a 0-hop chain is valid**. The root itself is
> identified by `rootKind`/`rootType`/`rootAddress`, and note that `rootAddress` is the root's own address (a stack slot or
> handle-table entry), not an object address. Chains longer than the hop limit are not reported at all but counted in
> `truncated`, and array targets omit `size` (that number is unreliable for arrays at runtime). The walk is depth-first and
> **not guaranteed shortest**, so paths are sorted by hop count — read the first one. When `rootsSwept=false`
> (timeout, a failure mid-walk, or every target having filled its path quota so the walk stopped early),
> **"no chain reported" proves nothing** — do not read it as "nothing holds it".
> The type name is matched as a **substring**, so `Outer+Nested` and `Outer+<>c` count too — `nestedSeen` says how many of
> the matches are nested types (`compilerGeneratedSeen` is a subset of it). When the target cap bites, matches are ordered
> **object body → nested → compiler-generated**, addresses breaking ties, so the body is always traced first; read only the
> `isNested=false` entries when judging whether "that form is still held".
> It costs more than the value layer (every GC root is walked) but all of that happens on the frozen snapshot: a
> 170 MB heap took 4.7 s, and the target was only suspended for the ~1 s it takes to take the snapshot.

> **The value layer reads the managed heap, not the screen.** A grid cell that never entered edit mode has no
> editor instance — its value lives only in the source `DataTable`. Editors don't answer `WM_GETTEXT` either, and
> UIA's `ValuePattern` returns *display text* (measured: a date cell reads back `12:00` while the managed value is
> `00:00`). So `editors[].value` and `tables[].rows` are the accurate copies; match them to names in the `uia`
> tree by `hwnd`, one hop. Every value carries a `valueState` — `value` / `null` / `dbnull` / `unsupported`
> (this profile can't decode that type) / `unread` — never read "not fetched" as "empty".
> Each editor also carries `windowThread`: **which thread owns this control's window** (an OS thread id, matching `threads[].osThreadId`). In WinForms that's the thread pumping messages on the control's behalf — the first place a cross-thread control access shows up. It answers "who created this window", not "who is servicing it right now". ⚠ Three absences that are not the same thing: no handle anywhere up the parent chain; **dump mode turns the field off entirely** (a dump's `hwnd` is a real handle value from back then — ask today's system about it and you get an unrelated thread id, silently), named in `_meta.notApplicable`; or a handle the system can no longer answer for (destroyed). And when `_meta.values.windowThreadUnmatched` is **not 0**, don't cross-check `windowThread` against `threads[]`.
> Each editor also carries `bindingMember` (which source column it is bound to) and `bindingPath` (the table segment of the original path — with a `DataSet` source, screens write `Table.SP_NO`, so this is `Table`). Bindings live in `Control`'s PropertyStore bag, which both runtime profiles have to crack first. ⚠ **"not bound" and "we couldn't crack the bag" differ**: the discriminator is `_meta.values.bindingBagsUnread` — **only when it is 0** does an absent `bindingMember` mean "not bound".

> **This tool reports what it reads — it masks nothing.** Window text, control display names, editor values and grid
> cells contain exactly what's on screen (usernames, accounts, document numbers, amounts). The line is drawn when the
> output is written into a file, a ticket or a chat: strip it there, by hand. A tool that blanks a field can no longer
> prove whether that field ever had a value — and "we didn't read it" vs. "it's empty" is the one distinction this
> report must keep honest.

> Grid ownership is **self-evidenced**, never guessed: every table carries `via` (the actual field path walked,
> e.g. `dataSource→tables[明细B]`, `dataConnection→dataSource→table`) and `notes` (e.g. "the row set is a DataView
> with a RowFilter — the DataTable holds everything, the screen only a filtered subset"). Grids whose row set
> can't be resolved are listed one by one in `_meta.values.gridNotes`, **typed** — `nullListSource` (BindingContext
> missing, typical in dumps), `lazyList` (DX's lazily-materialised wrapper), `typeSource` (the source is a Type,
> which gets instantiated as an empty list), `objectList` (list of objects: count reported, columns are not on the
> heap), plus two fallbacks — `unresolved` (the shape itself wasn't recognised) and `tableNotScanned` (a table was
> resolved but its address isn't among the `DataTable`s this heap pass collected) —
> and none of them is ever reported as "this table has no rows". Those entries also exist in structured form as
> `_meta.values.unresolved[]` (type / site name / `Hwnd` / `path` / `uiaPath` / kind / field chain); `gridNotes` is
> its text view. `_meta.values.fields` echoes the field
> name each profile slot actually resolved, with `(未命中)` for slots that were looked up and missed.

> A native `TreeView` on screen gets **its own list, `_meta.values.treeViews[]`** — nodes aren't a table, so they
> appear neither in `tables` nor in those notes. Each tree reports its top-level node count, how many nodes are
> materialised on the heap, and the node texts. ⚠ The materialised count is a **floor**: nodes under `VirtualMode`
> or an un-databound level have no `TreeNode` instance at all. An empty list means "this tree really has no nodes";
> only an absent field means "we couldn't read the text slot". Invariant: nodes across all trees \+ unowned
> \+ internal roots == total `TreeNode`s seen.

> To watch something **change**: CLI `--watch <seconds> [--watch-count <n>]` emits one diff per tick next to each snapshot; MCP has a third tool, `diff`, comparing two snapshots the host already took (**no second touch of the target**; the session keeps the last 10, addressable by `_meta.runId`). One comparator lives in `Core`, so both front-ends hand back field-for-field identical diffs. A diff compares **identity and counts** (editors by `hwnd`, tables by `fingerprint` + first owner's `hwnd`, forms by type + site name + title) and **not geometry**; ⚠ it is **not a regression oracle** — on a live target thread counts and stack text drift anyway. If either snapshot lacked `--values` the section says "not compared" instead of "no change"; two tables with the same name and columns share one key (collisions are counted), and every capped section leaves a note — **nothing is dropped silently**.

> Two common walls: **bitness** — an x86 target needs an x86 build; `tools\publish-both.cmd` lays out `publish\` and its launcher picks the right build for you, so this wall disappears (`--list` still tells you which one you're facing). **Integrity level** — if the target runs elevated and you don't, module enumeration fails (`managed` is simply absent in `--list`) and capturing reports *access denied*; relaunch the tool as administrator.

> **UIA off-screen subtree trimming (off by default)**: with `--uia` plus `--uia-trim-offscreen` (MCP `capture` argument `trimOffscreen: true`, only effective when `uia: true`), a node whose own `IsOffscreen=true` is still reported but its children are no longer navigated — this saves the provider's per-element fixed cost. The price is a **different output shape**: a whole batch of nodes is absent from the tree, `Path` ordinals and `ChildCount` change, trimmed nodes carry `ChildrenTrimmed=true` (so `ChildCount=0` no longer means "no children"), and `Warnings` self-reports how many subtrees were trimmed each time (how many nodes were below them cannot be given: they were never walked). **Off-screen menu items and grid column headers are no longer in the tree**, so "including menus and grid column headers" above holds for the default mode only. ⚠ `IsOffscreen` was measured to be unreliable (a normally displayed status bar reports off-screen), so this switch may trim subtrees that are actually visible — use it at your own risk. ⚠ The one exemption: a **top-level window whose own node reports off-screen** (usually minimized or fully hidden) — those trees are **not trimmed at all** and come out complete, with `Warnings` naming how many. Letting a window root participate in trimming would cut the entire tree at its root, and the single remaining node is indistinguishable from "that window has no controls". Cost: while a target is in that state this switch saves nothing. The switch is accepted only with `--uia`; misconfigurations (no `--uia`, or combined with `--list`/`--dump`) exit with code 2.

> A snapshot briefly suspends the target (tens to a few hundred ms). Treat inspecting a production process as a deliberate act.

## Output (illustrative)

One stable JSON document. `SchemaVersion` guards the contract; `_meta` reports what the tool actually covered (bitness, runtime flavor, per-subsystem timing/counts, and what was *not* read) so a consumer can tell "empty" from "not collected". **Sample values below are synthetic.**

```json
{
  "SchemaVersion": 1,
  "Mode": "snapshot",
  "ProcessName": "MyApp",
  "TargetBitness": "x86",
  "ArchitectureMatch": true,
  "Threads": [
    { "ManagedThreadId": 1, "LockCount": 0,
      "Stack": [
        { "Text": "System.Windows.Forms.Application+ThreadContext.RunMessageLoopInner(...)" },
        { "Text": "[InlinedCallFrame] UnsafeNativeMethods.WaitMessage" }
      ] }
  ],
  "GdiObjects": 256, "UserObjects": 205, "GdiObjectsPeak": 265,
  "_meta": { "Flavor": "Desktop", "ElapsedMs": 571, "UiaMs": 196, "Walker": "ControlView", "Unread": [], "NotApplicable": [] }
}
```

## Safety & read-first

- **Read-only by default.** No breakpoints, no single-stepping, no writes to target memory.
- **Writes (planned, gated).** Driving UI — setting values, invoking buttons — will land behind an explicit permission model: environment tagging (production refused unless allowed), an operator/authorization source, preview → confirm → act → read-back, and a non-disableable audit log. A capture, not a command, is the default verb.
- **PII.** Captures from a real process contain usernames, account identifiers, business records and absolute paths — and the tool **masks nothing**: stripping before the output leaves the machine is the operator’s job. Only answer-known fake targets live in this repo; never commit raw captures.

## Roadmap

Read engine → shared `Core` + two front-ends, CLI and MCP (MCP exposes the three tools `targets` / `capture` / `diff`) → control-value extraction (incl. "which column is this editor bound to") → multi-snapshot diff (`--watch` / MCP `diff`) → **crash-dump parity (in progress)** → **then** an audited UI-automation layer.

## License

MIT — see [LICENSE](LICENSE).
