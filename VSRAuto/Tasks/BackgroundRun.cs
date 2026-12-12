namespace VSRAuto.Tasks;

/// <summary>
/// Chạy ngầm: không mở cửa sổ chính, chỉ chạy các tác vụ đang "bật" đã đến giờ hẹn mà chưa chạy (giống bộ hẹn giờ trong app) rồi tự thoát.
/// Dùng khi file exe có chữ "ChayNgam" trong tên (VSRAuto-ChayNgam.exe là bản chép đổi tên của VSRAuto.exe) hoặc có tham số --chay-ngam.
/// </summary>
public static class BackgroundRun
{
    public static bool IsRequested(string? exePath, string[] args) =>
        args.Contains("--chay-ngam") ||
        (args.Length == 0 && Path.GetFileNameWithoutExtension(exePath ?? "").Contains("ChayNgam", StringComparison.OrdinalIgnoreCase));

    public static string LogPath(TaskStore store, DateTime at) => Path.Combine(store.Directory, "logs", $"chay-ngam-{at:yyyy-MM}.log");

    /// <summary>Kết quả để thông báo. ExitCode: 0 thành công, 1 có tác vụ lỗi hoặc đang có bản chạy ngầm khác.</summary>
    public sealed record Report(int ExitCode, string Title, List<(string Name, bool Ok, string Summary)> Tasks)
    {
        public bool Ok => ExitCode == 0;
        /// <summary>Chỉ báo khi có chạy hoặc có lỗi: Task Scheduler mở bản này nhiều lần mỗi ngày, lần chưa đến giờ thì im lặng.</summary>
        public bool ShowToast => Tasks.Count > 0 || ExitCode != 0;
    }

    public static async Task<Report> RunAsync(TaskStore store, DateTime? now = null)
    {
        // Bấm hai lần liên tiếp: lần sau thoát ngay, không chạy trùng.
        using var single = store.TryLock("chay-ngam.lock");
        if (single == null) return new Report(1, "VSRAuto đang chạy ngầm rồi", new());
        var path = LogPath(store, DateTime.Now);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        void Log(string m) => File.AppendAllText(path, m + Environment.NewLine);
        Log($"===== Bắt đầu {DateTime.Now:dd/MM/yyyy HH:mm:ss}");
        var exit = 0; var title = ""; var done = new List<(string, bool, string)>();
        try
        {
            var enabled = store.Load().Where(t => t.Enabled).ToList();
            var tasks = enabled.Where(t => TaskRunner.IsDue(t, now ?? DateTime.Now)).ToList();
            if (enabled.Count == 0) { title = "Không có tác vụ nào đang bật"; Log(title + "."); }
            else if (tasks.Count == 0) { title = "Chưa đến giờ chạy"; Log($"Chưa có tác vụ nào đến giờ chạy ({enabled.Count} tác vụ đang bật)."); }
            var runner = new TaskRunner(store);
            foreach (var task in tasks)
            {
                Log($"== {task.Name}");
                var r = await runner.RunAsync(task, false);
                foreach (var line in r.Log) Log(line);
                if (!r.Success) exit = 1;
                done.Add((task.Name, r.Success, r.Summary));
            }
        }
        catch (Exception ex) { Log("Lỗi: " + ex.Message); exit = 1; done.Add(("Lỗi", false, ex.Message)); }
        Log($"===== Kết thúc {DateTime.Now:HH:mm:ss}, mã {exit}");
        return new Report(exit, title.Length > 0 ? title : exit == 0 ? "Đã chạy xong API" : "Chạy API có lỗi", done);
    }
}
