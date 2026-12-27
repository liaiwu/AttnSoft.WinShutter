using System.Diagnostics;
using System.Text;
using System.Text.Json;

// 两前端同构检查（**不含期望值**，只做机械比对）：同一组参数分别喂 CLI 与 MCP，把两份结果 JSON 展平成
// 键路径集合再比差集。为什么刻意不写期望：期望值写死在 `test/CtlTarget/Program.cs` 头注释里，
// 这里再抄一份就是第二处真相，必然漂移（那份归靶头管，本件只管"两个前端交出去的形状一不一样"）。
//
// 用法（两个靶先起着，跑法见 test/README.md）：
//   SameCheck [--pid A] [--pid2 B] [--cli <WinShutter.exe>] [--mcp <WinShutter.Mcp.exe>]
//     A ＝ 默认方式起的 CtlTarget；B ＝ `CtlTarget.exe --hidden` 起的第二个实例。
//     B 那一发专门覆盖 `PathCheck.Notes[]`——它只在"有句柄却不在 UIA 树里、改用 FromHandle 补"时才出现，
//     从前只能等现网撞，2026-12-25 起靶上有 `--hidden` 就每次都有。
//   矩阵之外还有一轮**差分**（2026-12-26 加）：CLI 用 `--watch 1 --watch-count 2`（stdout 是 NDJSON，
//   逐行展平），MCP 用 capture×2 ＋ `diff`；两边的 diff 文档形状必须同构，少一边就判不过——
//   "两边都没有"比"两边都有且相同"更容易发生，所以这一条单独亮出来。
// 退出码：0＝差集为空、Notes 两侧都在、差分两侧都跑到；1＝有差集、哪一发没跑出来、Notes 或差分缺席。
string? pidA = null, pidB = null, cliPath = null, mcpPath = null;
for (int i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--pid": pidA = args[++i]; break;
        case "--pid2": pidB = args[++i]; break;
        case "--cli": cliPath = args[++i]; break;
        case "--mcp": mcpPath = args[++i]; break;
        default: Console.Error.WriteLine($"不认识的参数：{args[i]}"); return 2;
    }

string? root = RepoRoot();
cliPath ??= FindExe(root, @"src\WinShutter.Cli\bin", "WinShutter.exe");
mcpPath ??= FindExe(root, @"src\WinShutter.Mcp\bin", "WinShutter.Mcp.exe");
if (cliPath is null || mcpPath is null)
{
    Console.Error.WriteLine("没找到两个前端的产物（先 dotnet build -c Release，或用 --cli/--mcp 指定）");
    return 2;
}
if (pidA is null)
{
    Console.Error.WriteLine("必须给 --pid <默认靶>；建议再给 --pid2 <CtlTarget --hidden 起的实例>，否则 Notes 那条覆盖不到");
    return 2;
}

// 矩阵固定，换它就是换数法——**只跟同矩阵的历史比**（旧记录 279/279 就是这套 8 发）
(string Name, string[] Cli, string McpArgs, bool OnB)[] matrix =
[
    ("threads", Array.Empty<string>(), "{}", false),
    ("ui", ["--ui"], """{"ui":true}""", false),
    ("uia", ["--uia"], """{"uia":true}""", false),
    ("values", ["--values"], """{"values":true}""", false),
    ("values+ui+uia", ["--values", "--ui", "--uia"], """{"values":true,"ui":true,"uia":true}""", false),
    ("attach+values", ["--attach", "--values"], """{"attach":true,"values":true}""", false),
    ("referrers", ["--referrers", "Ghost"], """{"referrers":"Ghost"}""", false),
    ("hidden:values+ui+uia", ["--values", "--ui", "--uia"], """{"values":true,"ui":true,"uia":true}""", true),
];

SortedSet<string> cli = [], mcp = [];
List<string> problems = [];
bool notesCli = false, notesMcp = false;
// 差分那份文档两边都得有：少一边就是那一侧根本没跑到 diff，比出来的"无差集"是空话
bool diffCli = false, diffMcp = false;

foreach ((string name, string[] cliExtra, string mcpArgs, bool onB) in matrix)
{
    if (onB && pidB is null) continue;      // 没给第二个靶就少这一发（会照实在输出里说）
    string pid = onB ? pidB! : pidA;
    Console.Error.WriteLine($"  [cli] {name} …");
    string json = RunCli(cliPath, ["--pid", pid, .. cliExtra]);   // CLI 只认 --pid，裸 pid 会被当未知参数（八发全空返回过）
    if (json.Length == 0) { problems.Add($"CLI {name} 没输出"); continue; }
    foreach (string p in Flatten(json)) cli.Add(p);
    if (onB) notesCli = json.Contains("\"Notes\"");
}

List<(string Name, string Args, bool OnB)> calls = [.. matrix.Where(c => !c.OnB || pidB is not null)
                                                 .Select(c => (c.Name, c.McpArgs, c.OnB))];
foreach (string? target in new[] { pidA, pidB }.Where(t => t is not null).Cast<string>())
{
    // 一个目标起一个 host（与 MCP 前端"不常驻、位数跟目标一致"的口径一致）
    bool forB = target == pidB;
    List<(string Name, string Tool, string Args)> subset =
        [.. calls.Where(c => c.OnB == forB).Select(c => (c.Name, "capture", c.Args))];
    if (subset.Count == 0) continue;
    foreach ((string name, string json) in RunMcp(mcpPath, target, subset))
    {
        if (json.Length == 0) { problems.Add($"MCP {name} 没内容"); continue; }
        foreach (string p in Flatten(json)) mcp.Add(p);
        if (forB) notesMcp = json.Contains("\"Notes\"");
    }
}

// —— 差分这一档单独一轮（矩阵里那些是"一发一份文档"，它两边都不是）——
// CLI：--watch 采两发就退，stdout 是 NDJSON（第一行快照，之后每行"快照＋差"）；
// MCP：同一 host 里 capture 两次，再调 diff。两边都比的是"差这份文档的形状"。
Console.Error.WriteLine("  [cli] watch+diff …");
string stream = RunCli(cliPath, ["--pid", pidA, "--values", "--watch", "1", "--watch-count", "2"]);
foreach (string line in stream.Split('\n'))
{
    string l = line.Trim();
    if (l.Length == 0 || !l.StartsWith('{')) continue;
    // 差分文档里**有元素才存在的键**（Counters[].Key 这类）不参与比对：两条流各自独立采两拍，一侧恰好
    // 无变化、另一侧恰好线程数漂一个，差集就不是形状问题（实测三遍里两遍 318/314，多出的正是 Counters[].* 那 4 条）。
    // 数组本身（X[]）照比——"这一档在不在"那层的形状差仍然抓得到；而差分文档由同一份
    // SerializeDiff(Compare(...)) 产出，两个前端都不二次加工，元素级形状本来不可能有两样。
    bool isDiff = IsDiffDoc(l);
    foreach (string p in Flatten(l)) { if (!(isDiff && ElementShape(p))) cli.Add(p); }
    if (isDiff) diffCli = true;
}
if (stream.Length == 0) problems.Add("CLI watch+diff 没输出（--watch/--watch-count 没实现或 --watch-count 没生效）");

foreach ((string name, string json) in RunMcp(mcpPath, pidA,
    [("watch:capture1", "capture", """{"values":true}"""), ("watch:capture2", "capture", """{"values":true}"""),
     ("watch:diff", "diff", "{}")]))
{
    if (json.Length == 0) { problems.Add($"MCP {name} 没内容"); continue; }
    bool isDiff = name == "watch:diff" && IsDiffDoc(json);
    foreach (string p in Flatten(json)) { if (!(isDiff && ElementShape(p))) mcp.Add(p); }
    if (isDiff) diffMcp = true;
}

List<string> onlyCli = [.. cli.Except(mcp)];
List<string> onlyMcp = [.. mcp.Except(cli)];
Console.WriteLine($"同构矩阵 {(pidB is null ? "7 发（没给 --pid2，少了 Notes 那一发）" : "8 发")} ＋ 差分一轮：CLI {cli.Count} 条键路径，MCP {mcp.Count} 条");
Console.WriteLine($"  只在 CLI：{onlyCli.Count}{(onlyCli.Count > 0 ? "\n    " + string.Join("\n    ", onlyCli.Take(40)) : "")}");
Console.WriteLine($"  只在 MCP：{onlyMcp.Count}{(onlyMcp.Count > 0 ? "\n    " + string.Join("\n    ", onlyMcp.Take(40)) : "")}");
if (pidB is not null)
    Console.WriteLine($"  PathCheck.Notes：CLI {(notesCli ? "在" : "**缺席**")}、MCP {(notesMcp ? "在" : "**缺席**")}（两个靶里有一个不是 --hidden 起的就会这样）");
Console.WriteLine($"  差分文档：CLI {(diffCli ? "在" : "**缺席**")}、MCP {(diffMcp ? "在" : "**缺席**")}" +
                  "（CLI 靠 --watch --watch-count 2，MCP 靠 capture×2 ＋ diff；少一边就是那一侧没跑到，无差集不算数）");
foreach (string p in problems) Console.WriteLine("  · " + p);

bool ok = onlyCli.Count == 0 && onlyMcp.Count == 0 && problems.Count == 0 && diffCli && diffMcp &&
          (pidB is null || (notesCli && notesMcp));
Console.WriteLine(ok ? "结论：两前端同构，无差集" : "结论：不同构，见上面差集/问题");
return ok ? 0 : 1;

/// <summary>这份文档是不是差分（看 JSON 的 <c>Mode</c>，别在整串里找 <c>"diff"</c> 子串——值里带引号的
/// "diff" 一样能撞上）。解析失败一律当"不是"。</summary>
static bool IsDiffDoc(string json)
{
    try
    {
        using JsonDocument d = JsonDocument.Parse(json);
        return d.RootElement.ValueKind == JsonValueKind.Object &&
               d.RootElement.TryGetProperty("Mode", out JsonElement m) &&
               m.ValueKind == JsonValueKind.String && m.GetString() == "diff";
    }
    catch (JsonException) { return false; }
}

/// <summary>这个键路径是不是"只有数组元素里才有"的（<c>Counters[].Key</c>）。差分文档里这类键随内容出现与消失，
/// 所以不参与两前端比对（判据见上面差分那一段）；<c>X[]</c> 本身（这一档在不在）不受影响。</summary>
static bool ElementShape(string path) => path.Contains("[].", StringComparison.Ordinal);

static string RunCli(string exe, string[] a)
{
    using Process p = Start(exe, string.Join(' ', a));
    Task<string> outp = p.StandardOutput.ReadToEndAsync();      // 先在后台读空，否则管道满了双方互等
    if (!p.WaitForExit(180_000)) { try { p.Kill(); } catch { } return ""; }   // 单发上限：referrers 自己就有 90 s，别在这儿再掐短
    return outp.Result;
}

/// <summary>起一个 host，按换行分隔的 JSON-RPC 依次发 tools/call。
/// ⚠ stdout 必须由一条后台线程整条抽走、主线程按 id 限时等：直接 `ReadLine()` 阻塞的话，
/// host 少回一帧（参数被拒、回了 id 为 null 的解析错误帧）就把整个检查挂死——2026-12-25 实测卡过一次。</summary>
static List<(string Name, string Json)> RunMcp(string exe, string pid, List<(string Name, string Tool, string Args)> calls)
{
    List<(string, string)> got = [];
    using Process p = Start(exe, "");
    var lines = new System.Collections.Concurrent.BlockingCollection<string>();
    new Thread(() =>
    {
        try { string? l; while ((l = p.StandardOutput.ReadLine()) is not null) lines.Add(l); }
        catch { }
        finally { lines.CompleteAdding(); }
    })
    { IsBackground = true }.Start();

    StreamWriter w = p.StandardInput;
    string ExpectId(int id, int budgetMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < budgetMs)
        {
            if (!lines.TryTake(out string? raw, budgetMs - (int)sw.ElapsedMilliseconds)) return "";   // 超时：不再干等
            string line = (raw ?? "").Trim();
            if (line.Length == 0 || !line.StartsWith('{')) continue;
            try
            {
                using JsonDocument d = JsonDocument.Parse(line);
                if (d.RootElement.TryGetProperty("id", out JsonElement i) &&
                    i.TryGetInt32(out int n) && n == id) return line;
            }
            catch (JsonException) { /* 不是帧 */ }
        }
        Console.Error.WriteLine($"  · 等 id={id} 的帧超过 {budgetMs / 1000} s，放弃（host 可能回了 id 为空的错误帧）");
        return "";
    }

    w.Write("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"SameCheck","version":"1"}}}""" + "\n");
    w.Flush();
    if (ExpectId(1, 30_000).Length == 0) { Stop(p); return got; }
    w.Write("""{"jsonrpc":"2.0","method":"notifications/initialized"}""" + "\n");
    w.Flush();
    int id = 100;
    foreach ((string name, string tool, string argObj) in calls)
    {
        int thisId = id++;
        Console.Error.WriteLine($"  [mcp] {name} …");
        // 拼串而不是内插原始字面量：JSON 尾部连着四个右括号，$$""" 会把它们当转义层级读（CS9007）
        // pid 只塞给 capture：diff 那一档 schema 是 additionalProperties=false，多塞一个 pid 会被当成未知参数拒掉
        string arguments = tool == "capture"
            ? (argObj == "{}" ? """{"pid":""" + pid + "}" : """{"pid":""" + pid + "," + argObj[1..^1] + "}")
            : argObj;
        // 这一行用转义串而不是原始字面量：内容里连着三个右花括号，原始字面量要么吃 $ 层数、
        // 要么被当转义层级读（CS9007），而这里没有一段内容是"看起来像 JSON 的整块"，转义更直白
        w.Write("{\"jsonrpc\":\"2.0\",\"id\":" + thisId + ",\"method\":\"tools/call\",\"params\":{\"name\":\""
                + tool + "\",\"arguments\":" + arguments + "}}\n");
        w.Flush();
        string line = ExpectId(thisId, 200_000);   // 单发上限，同上
        string json = "";
        if (line.Length > 0)
        {
            try
            {
                using JsonDocument d = JsonDocument.Parse(line);
                StringBuilder sb = new();
                if (d.RootElement.TryGetProperty("result", out JsonElement res) &&
                    res.TryGetProperty("content", out JsonElement content))
                    foreach (JsonElement c in content.EnumerateArray())
                        if (c.TryGetProperty("text", out JsonElement t)) sb.Append(t.GetString());
                json = sb.ToString();
            }
            catch (JsonException) { }
        }
        got.Add((name, json));
    }
    Stop(p);
    return got;
}

static void Stop(Process p)
{
    try { p.StandardInput.Close(); } catch { }
    if (!p.WaitForExit(5_000)) { try { p.Kill(); } catch { } }
}

static Process Start(string exe, string a)
{
    ProcessStartInfo si = new(exe, a)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        RedirectStandardInput = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
        UseShellExecute = false,
        CreateNoWindow = true,
    };
    Process p = Process.Start(si)!;
    // 日志只走 stderr，必须**抽干**否则灌满管道把进程堵死；但绝不能在这里同步 ReadToEnd()——
    // host 活着的时候 stderr 永不关闭，同步读就等于把整条 MCP 腿卡死在起进程这一步（2026-12-25 实测挂住 25 分钟）。
    _ = Task.Run(() => { try { p.StandardError.ReadToEnd(); } catch { } });
    return p;
}

/// <summary>结果 JSON → 键路径；数组下标一律折成 <c>[]</c>，所以"有没有这个键"跟数组长度无关。</summary>
static IEnumerable<string> Flatten(string json)
{
    using JsonDocument d = JsonDocument.Parse(json);
    HashSet<string> set = [];
    Walk(d.RootElement, "", set);
    return set;

    static void Walk(JsonElement e, string prefix, HashSet<string> into)
    {
        if (e.ValueKind is JsonValueKind.Object)
        {
            into.Add(prefix);
            foreach (JsonProperty pr in e.EnumerateObject()) Walk(pr.Value, prefix.Length == 0 ? pr.Name : prefix + "." + pr.Name, into);
        }
        else if (e.ValueKind == JsonValueKind.Array)
        {
            into.Add(prefix + "[]");
            foreach (JsonElement x in e.EnumerateArray()) Walk(x, prefix + "[]", into);
        }
        else into.Add(prefix);
    }
}

static string? RepoRoot()
{
    for (DirectoryInfo? d = new(AppContext.BaseDirectory); d is not null; d = d.Parent)
        if (d.EnumerateFiles("*.slnx").Any()) return d.FullName;
    return null;
}

static string? FindExe(string? root, string relDir, string exeName)
{
    if (root is null) return null;
    string dir = Path.Combine(root, relDir);
    if (!Directory.Exists(dir)) return null;
    foreach (string cfg in new[] { "Release", "Debug" })
    {
        string probe = Path.Combine(dir, cfg, "net10.0-windows", exeName);
        if (File.Exists(probe)) return probe;
    }
    return null;
}
