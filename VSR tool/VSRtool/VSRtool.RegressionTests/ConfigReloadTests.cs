using VSRtool.Models;
using VSRtool.Services;

static class ConfigReloadTests
{
    private const string WeeklyConfig = """
        {"default_assignees":{"CTKTXH_TUAN":{"Sở Tài Chính":[
          "Phòng Ngân sách","Phòng Giá và Công sản","Phòng Tổng hợp","Phòng Doanh nghiệp và Đầu tư"
        ]}}}
        """;

    public static void Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "VSRtool-config-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var project = Path.Combine(root, "VSRtool");
            Directory.CreateDirectory(project);
            File.WriteAllText(Path.Combine(project, "VSRtool.csproj"), "<Project />");
            var sourcePath = Path.Combine(project, "config.json");
            File.WriteAllText(sourcePath, WeeklyConfig.Replace("Phòng Ngân sách", "Bản gốc"));
            var finance = new OrgItem { OrgId = "101", OrgName = "Sở Tài Chính" };
            foreach (var relativeOutput in new[] { "bin/Debug/net10.0", "bin/Release/net10.0", "bin/Release/net10.0/win-x64/publish" })
            {
                var output = Path.Combine(project, relativeOutput);
                Directory.CreateDirectory(output);
                var copyPath = Path.GetFullPath(Path.Combine(output, "config.json"));
                File.WriteAllText(copyPath, WeeklyConfig);
                Check(ReportAssigneeConfig.GetConfigPath(output) == copyPath,
                    "Debug, Release and publish outputs must read the config beside the executable.");
                var messages = new List<string>();
                var config = ReportAssigneeConfig.LoadFromDirectory(output, messages.Add);
                Check(config.GetUnits("CTKTXH_TUAN", finance).Contains("Phòng Ngân sách")
                    && !config.GetUnits("CTKTXH_TUAN", finance).Contains("Bản gốc"),
                    "The project-folder config must not override the executable-side config.");
                Check(messages.Single().Contains(copyPath), "Log the exact path that was successfully loaded.");

                File.WriteAllText(copyPath, WeeklyConfig.Replace("Phòng Giá và Công sản", "Phòng mới"));
                var updated = ReportAssigneeConfig.LoadFromDirectory(output);
                Check(updated.GetUnits("CTKTXH_TUAN", finance).Contains("Phòng mới"),
                    "The next load must read the edited executable-side file without a build or restart.");

                File.WriteAllText(copyPath, "{ invalid json");
                messages.Clear();
                var invalid = ReportAssigneeConfig.LoadFromDirectory(output, messages.Add);
                Check(invalid.GetUnits("CTKTXH_TUAN", finance).Count == 0 && messages.Single().Contains(copyPath),
                    "An invalid config must report its path and never fall back to another copy.");
                File.Delete(copyPath);
                messages.Clear();
                var missing = ReportAssigneeConfig.LoadFromDirectory(output, messages.Add);
                Check(missing.GetUnits("CTKTXH_TUAN", finance).Count == 0 && messages.Single().Contains(copyPath),
                    "A missing config must not silently revive another copy.");
            }

            var deployed = Path.Combine(root, "standalone");
            Directory.CreateDirectory(deployed);
            var deployedConfig = Path.Combine(deployed, "config.json");
            File.WriteAllText(deployedConfig, WeeklyConfig);
            Check(ReportAssigneeConfig.GetConfigPath(deployed) == deployedConfig,
                "Standalone deployments must use their own executable-side config, even if another project exists nearby.");
            File.WriteAllText(deployedConfig, WeeklyConfig.Replace("Phòng Ngân sách", "Phòng riêng"));
            Check(ReportAssigneeConfig.LoadFromDirectory(deployed).GetUnits("CTKTXH_TUAN", finance).Contains("Phòng riêng"),
                "Standalone config edits must also take effect on the next load without rebuilding.");
            Console.WriteLine("PASS: Config is always read beside the executable; edits reload without builds; path diagnostics remain correct.");
        }
        finally
        {
            // Delete only the uniquely named fixture created directly inside the temporary directory.
            var parent = Path.GetDirectoryName(Path.GetFullPath(root));
            if (!string.Equals(parent, Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Config fixture is outside its intended temporary directory.");
            Directory.Delete(root, recursive: true);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
