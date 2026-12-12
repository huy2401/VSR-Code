using System;
using System.Linq;
using Avalonia;
using VSRAuto.Tasks;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace VSRAuto;

internal sealed class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (BackgroundRun.IsRequested(Environment.ProcessPath, args))
        {
            var report = BackgroundRun.RunAsync(new TaskStore()).GetAwaiter().GetResult();
            // Không hiện được thông báo (vd Task Scheduler chạy khi chưa đăng nhập Windows) thì bỏ qua, kết quả đã có trong nhật ký.
            if (report.ShowToast) try { App.CreateMainWindow = () => new ToastWindow(report); BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); } catch (Exception) { }
            return report.ExitCode;
        }
        if (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal))
            return RunCli(args).GetAwaiter().GetResult();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool AttachConsole(int pid);

    /// <summary>--list | --run-task &lt;tên|id&gt; [--dry-run] | --run-due. Mã thoát: 0 thành công, 1 có tác vụ lỗi, 2 sai tham số.</summary>
    private static async System.Threading.Tasks.Task<int> RunCli(string[] args)
    {
        AttachConsole(-1);
        var store = new TaskStore();
        var tasks = store.Load();
        var dry = args.Contains("--dry-run");
        var runner = new TaskRunner(store);
        switch (args[0])
        {
            case "--list":
                foreach (var t in tasks) Console.WriteLine($"{t.Id}\t{(t.Enabled ? "bật" : "tắt")}\t{t.Schedule.Kind}\t{t.Name}");
                return 0;
            case "--run-task":
                var key = args.Length > 1 ? args[1] : "";
                var task = tasks.FirstOrDefault(t => t.Id == key || t.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (task == null) { Console.Error.WriteLine("Không tìm thấy tác vụ: " + key); return 2; }
                var mi = Array.IndexOf(args, "--max-records");
                if (mi >= 0)
                {
                    if (!dry || mi + 1 >= args.Length || !int.TryParse(args[mi + 1], out var maxRec) || maxRec < 1)
                    { Console.Error.WriteLine("--max-records <N> chỉ dùng cùng --dry-run (chỉ áp dụng cho lần chạy này, không lưu cấu hình)."); return 2; }
                    task.Source.Paging.MaxRecords = maxRec;
                }
                return await RunOne(runner, task, dry);
            case "--api-values":
            {
                // --api-values <tác vụ> <trường>[,<trường>...] [--no-date]: đếm giá trị các trường trong dữ liệu API (chỉ đọc).
                var k = args.Length > 1 ? args[1] : "";
                var t = tasks.FirstOrDefault(x => x.Id == k || x.Name.Equals(k, StringComparison.OrdinalIgnoreCase));
                if (t == null || args.Length < 3) { Console.Error.WriteLine("--api-values <tác vụ> <trường,...> [--no-date]"); return 2; }
                if (args.Contains("--no-date"))
                    t.Source.Parameters.RemoveAll(p => p.Name.EndsWith("_from", StringComparison.OrdinalIgnoreCase) || p.Name.EndsWith("_to", StringComparison.OrdinalIgnoreCase));
                var src = new VSRAuto.ApiSources.ConfigurableApiSource(t.Source);
                var (rows, total, pages) = await src.FetchAllRawRowsAsync(DateTime.Now);
                Console.WriteLine($"{rows.Count} bản ghi (API báo {total}), {pages} trang. Tham số: {src.LastRequestSummary}");
                if (rows.Count > 0) Console.WriteLine("Các trường: " + string.Join(", ", rows[0].Metrics.Keys));
                foreach (var f in args[2].Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    Console.WriteLine($"== {f}");
                    string Val(VSRAuto.ApiSources.ApiUnitMetricRow r) => ValOf(r, f);
                    string ValOf(VSRAuto.ApiSources.ApiUnitMetricRow r, string f)
                    {
                        var parts = f.Split('#', 2);
                        if (!r.Metrics.TryGetValue(parts[0], out var v)) return "(không có)";
                        if (parts.Length == 1) return v;
                        if (r.Raw.ValueKind == System.Text.Json.JsonValueKind.Object && r.Raw.TryGetProperty(parts[0], out var rawEl))
                            v = rawEl.ValueKind == System.Text.Json.JsonValueKind.String ? rawEl.GetString() ?? "" : rawEl.GetRawText();
                        // trường JSON lồng: lấy mọi giá trị của khóa con (mảng hoặc đối tượng)
                        try
                        {
                            using var doc = System.Text.Json.JsonDocument.Parse(v);
                            var vals = new System.Collections.Generic.List<string>();
                            void Walk(System.Text.Json.JsonElement e)
                            {
                                if (e.ValueKind == System.Text.Json.JsonValueKind.Array) foreach (var x in e.EnumerateArray()) Walk(x);
                                else if (e.ValueKind == System.Text.Json.JsonValueKind.Object)
                                    foreach (var pr in e.EnumerateObject())
                                        if (pr.Name.Equals(parts[1], StringComparison.OrdinalIgnoreCase)) vals.Add(pr.Value.ToString()); else Walk(pr.Value);
                            }
                            Walk(doc.RootElement);
                            if (vals.Count == 0 && parts[1] == "*" && doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Undefined)
                                return "khóa: " + string.Join(",", (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array ? (doc.RootElement.GetArrayLength() > 0 ? doc.RootElement[0] : doc.RootElement) : doc.RootElement) is var o && o.ValueKind == System.Text.Json.JsonValueKind.Object ? o.EnumerateObject().Select(x => x.Name) : Enumerable.Empty<string>());
                            return vals.Count == 0 ? "(trống)" : string.Join(" | ", vals);
                        }
                        catch
                        {
                            // Dạng {'khóa': 'giá trị', ...} (nháy đơn) của API VBCDDH.
                            var ms = System.Text.RegularExpressions.Regex.Matches(v, @"'(\w+)'\s*:\s*'([^']*)'");
                            if (ms.Count == 0) return v.Length == 0 ? "(trống)" : "(không đọc được)";
                            if (parts[1] == "*") return "khóa: " + string.Join(",", ms.Select(m => m.Groups[1].Value).Distinct());
                            var hit = ms.Where(m => m.Groups[1].Value.Equals(parts[1], StringComparison.OrdinalIgnoreCase)).Select(m => m.Groups[2].Value).ToList();
                            return hit.Count == 0 ? "(không có khóa)" : string.Join(" | ", hit);
                        }
                    }
                    foreach (var g in rows.GroupBy(r => f.Contains('+') ? string.Join(" / ", f.Split('+').Select(sub => { var keep = f; return ValOf(r, sub); })) : Val(r)).OrderByDescending(g => g.Count()))
                        Console.WriteLine($"   {(g.Key.Length > 400 ? g.Key[..400] + "…" : g.Key),-82} {g.Count()}");
                }
                return 0;
            }
            case "--api-find":
            {
                // --api-find <tác vụ> <chuỗi>: in nguyên bản ghi API có chứa chuỗi (vd số ký hiệu văn bản), chỉ đọc.
                var k = args.Length > 1 ? args[1] : "";
                var t = tasks.FirstOrDefault(x => x.Id == k || x.Name.Equals(k, StringComparison.OrdinalIgnoreCase));
                if (t == null || args.Length < 3) { Console.Error.WriteLine("--api-find <tác vụ> <chuỗi>"); return 2; }
                t.Source.Parameters.RemoveAll(p => p.Name.EndsWith("_from", StringComparison.OrdinalIgnoreCase) || p.Name.EndsWith("_to", StringComparison.OrdinalIgnoreCase));
                var (rows, _, _) = await new VSRAuto.ApiSources.ConfigurableApiSource(t.Source).FetchAllRawRowsAsync(DateTime.Now);
                foreach (var r in rows.Where(r => r.Raw.GetRawText().Contains(args[2], StringComparison.OrdinalIgnoreCase)).Take(5))
                    Console.WriteLine(r.Raw.GetRawText());
                return 0;
            }
            case "--order-test":
            {
                var k = args.Length > 1 ? args[1] : "";
                var t = tasks.FirstOrDefault(x => x.Id == k || x.Name.Equals(k, StringComparison.OrdinalIgnoreCase));
                if (t == null) { Console.Error.WriteLine("Không tìm thấy tác vụ: " + k); return 2; }
                await runner.OrderTestAsync(t);
                return 0;
            }
            case "--run-due":
                var exit = 0;
                foreach (var t in tasks.Where(t => TaskRunner.IsDue(t, DateTime.Now)))
                    if (await RunOne(runner, t, dry) != 0) exit = 1;
                return exit;
            default:
                Console.Error.WriteLine("Lệnh: --list | --order-test <tên|id> | --run-task <tên|id> [--dry-run [--max-records N]] | --run-due [--dry-run]");
                return 2;
        }
    }

    private static async System.Threading.Tasks.Task<int> RunOne(TaskRunner runner, AutoTask task, bool dry)
    {
        Console.WriteLine($"== {task.Name}");
        var r = await runner.RunAsync(task, dry);
        foreach (var line in r.Log) Console.WriteLine(line);
        return r.Success ? 0 : 1;
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}

