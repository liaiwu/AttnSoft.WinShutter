using AttnSoft.WinShutter.Core;
using AttnSoft.WinShutter.Core.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Serilog;
using Serilog.Events;

namespace AttnSoft.WinShutter.Mcp;

/// <summary>
/// stdio MCP host：把 Core 的采集能力暴露成 <c>capture</c> 工具。
/// **不常驻**——每个目标起一个、位数与目标一致（x86 目标起 x86 那份产物），会话结束就退；
/// 会话内的连续快照与对比由 host 进程活着这段时间承载，不等于后台服务。
/// </summary>
internal static class Program
{
    private static async Task<int> Main()
    {
        // 控制台编码定成 UTF-8（宿主按 UTF-8 解日志与协议帧，重定向后默认的 ANSI 码页会把中文变成乱码）。
        // 显式不要 BOM：stdio MCP 的 stdout 是帧通道，开头多三个字节就把第一条帧毁了。
        Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        // stdio transport 一启动，stdout 就是 JSON-RPC 帧通道：本文件与引擎的诊断一律只写 stderr。
        // 级别固定 Info（MCP 场景没有 argv，--quiet/--verbose 那套是 CLI 前端的）。
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(LogEventLevel.Information)
            .Enrich.FromLogContext()   // 每次 capture 推一个 run 进来，让日志行与结果 _meta.RunId 同号
            .WriteTo.Sink(new StderrSink(json: false))
            .CreateLogger();

        Trace.Info(Trace.Mcp, "WinShutter MCP host 启动 位数={Tool} pid={Pid}",
            Environment.Is64BitProcess ? "x64" : "x86", Environment.ProcessId);

        try
        {
            McpServerOptions options = new()
            {
                ServerInfo = new Implementation
                {
                    Name = "winshutter",
                    Version = typeof(CaptureEngine).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
                },
                Capabilities = new ServerCapabilities { Tools = new ToolsCapability() },
                ServerInstructions = CaptureTool.ServerInstructions,
                Handlers = CaptureTool.CreateHandlers(),
            };

            await using McpServer server = McpServer.Create(new StdioServerTransport(options), options);
            await server.RunAsync();
            return 0;
        }
        catch (Exception e)
        {
            Trace.Fatal(Trace.Mcp, e, "WinShutter MCP host 失败: {Type}", e.GetType().Name);
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
