using System.Net;
using System.Text;
using VSR.Models;
using VSR.Services;
using VSRAuto.ApiSources;
using VSRAuto.Engine;
using VSRAuto.Tasks;

var fails = 0;
void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }

var now = new DateTime(2026, 12, 7);
Check("month_start", TemplateVariables.Expand("{month_start}", now) == "01/12/2026");
Check("month_end fmt", TemplateVariables.Expand("{month_end:yyyy-MM-dd}", now) == "2026-12-31");
Check("prev_month", TemplateVariables.Expand("Tháng {prev_month_start:MM/yyyy}", now) == "Tháng 11/2026");
Check("quarter", TemplateVariables.Expand("{quarter_start}-{quarter_end}", now) == "01/10/2026-31/12/2026");
try { TemplateVariables.Expand("{bogus}", now); Check("bad var throws", false); } catch (FormatException) { Check("bad var throws", true); }

var plain = "mat-khau-bi-mat";
var enc = SecretProtector.Protect(plain);
Check("dpapi roundtrip", enc != plain && SecretProtector.Unprotect(enc) == plain);

var dir = Path.Combine(Path.GetTempPath(), "vsrauto-" + Guid.NewGuid().ToString("N"));
var store = new TaskStore(dir);
var t = TaskStore.VbcddhPreset(); t.Source.ProtectedSecret = enc;
store.Save(new[] { t });
Check("secret not in file", !File.ReadAllText(store.FilePath).Contains(plain));
store.RecordRun(t.Id, now, true, "ok");
var back = store.Load().Single();
Check("store roundtrip", back.Name == t.Name && back.LastRunOk == true && back.Source.Parameters.Count == 5);
Directory.Delete(dir, true);

{
    // 11/12/2026 là thứ sáu.
    var fri = new DateTime(2026, 12, 11, 8, 0, 0);
    var weekly = new AutoTask { Enabled = true, Schedule = { Kind = ScheduleKind.Weekly, Day = "Thứ hai", DailyTime = "07:00", Since = fri } };
    Check("weekly: new schedule does not run past slot", !TaskRunner.IsDue(weekly, fri.AddMinutes(1)));
    Check("weekly: due next monday at time", !TaskRunner.IsDue(weekly, new DateTime(2026, 12, 14, 6, 59, 0)) && TaskRunner.IsDue(weekly, new DateTime(2026, 12, 14, 7, 0, 0)));
    Check("weekly: missed slot runs later", TaskRunner.IsDue(weekly, new DateTime(2026, 12, 16, 9, 0, 0)));
    weekly.LastRunAt = new DateTime(2026, 12, 14, 7, 0, 5);
    Check("weekly: once per week", !TaskRunner.IsDue(weekly, new DateTime(2026, 12, 20, 23, 0, 0)) && TaskRunner.IsDue(weekly, new DateTime(2026, 12, 21, 7, 0, 0)));
    Check("weekly: no history runs only on its day", !TaskRunner.IsDue(new AutoTask { Enabled = true, Schedule = { Kind = ScheduleKind.Weekly, Day = "Thứ hai" } }, fri));
    var monthly = new ScheduleConfig { Kind = ScheduleKind.Monthly, Day = "31", DailyTime = "07:00" };
    Check("monthly: short month uses last day", TaskRunner.LastSlot(monthly, new DateTime(2027, 2, 28, 8, 0, 0)) == new DateTime(2027, 2, 28, 7, 0, 0));
    Check("monthly: before day uses previous month", TaskRunner.LastSlot(monthly, new DateTime(2027, 1, 5)) == new DateTime(2026, 12, 31, 7, 0, 0));
    DateTime? Slot(ScheduleKind k, string d, DateTime at) => TaskRunner.LastSlot(new ScheduleConfig { Kind = k, Day = d, DailyTime = "07:00" }, at);
    Check("schedule: period_end is end of month", Slot(ScheduleKind.Monthly, "{period_end}", new DateTime(2026, 12, 31, 8, 0, 0)) == new DateTime(2026, 12, 31, 7, 0, 0)
        && Slot(ScheduleKind.Monthly, "{period_end}-5", new DateTime(2026, 12, 26, 8, 0, 0)) == new DateTime(2026, 12, 26, 7, 0, 0));
    Check("schedule: period_end+1 falls in next month", Slot(ScheduleKind.Monthly, "{period_end}+1", new DateTime(2027, 1, 1, 8, 0, 0)) == new DateTime(2027, 1, 1, 7, 0, 0)
        && Slot(ScheduleKind.Monthly, "{period_end}+1", new DateTime(2027, 1, 1, 6, 0, 0)) == new DateTime(2026, 12, 1, 7, 0, 0));
    Check("schedule: period_end is sunday of the week", Slot(ScheduleKind.Weekly, "{period_end}", new DateTime(2026, 12, 13, 8, 0, 0)) == new DateTime(2026, 12, 13, 7, 0, 0));
    Check("schedule: wrong day never runs", Slot(ScheduleKind.Monthly, "Thứ hai", fri) == null && Slot(ScheduleKind.Weekly, "", fri) == null && Slot(ScheduleKind.Monthly, "32", fri) == null);
    Check("schedule: wrong time never runs", TaskRunner.LastSlot(new ScheduleConfig { Kind = ScheduleKind.Daily, DailyTime = "7h" }, fri) == null);
    var oldDir = Path.Combine(Path.GetTempPath(), "vsrauto-old-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(oldDir);
    var oldStore = new TaskStore(oldDir);
    File.WriteAllText(oldStore.FilePath, "[{\"Name\":\"a\",\"Schedule\":{\"Kind\":\"Interval\",\"IntervalMinutes\":60}},{\"Name\":\"b\",\"Schedule\":{\"Kind\":\"Daily\"}}]");
    var old = oldStore.Load();
    Check("schedule: old interval file still loads as manual", old.Count == 2 && old[0].Schedule.Kind == ScheduleKind.Manual && old[1].Schedule.Kind == ScheduleKind.Daily);
    old[0].Schedule.Kind = ScheduleKind.Monthly; oldStore.Save(old);
    Check("schedule: monthly round trips and clones", oldStore.Load()[0].Schedule.Kind == ScheduleKind.Monthly && old[0].Clone().Schedule.Kind == ScheduleKind.Monthly);
    Directory.Delete(oldDir, true);
}
var daily = new AutoTask { Enabled = true, Schedule = { Kind = ScheduleKind.Daily, DailyTime = "07:00" } };
Check("daily due after time", TaskRunner.IsDue(daily, now.AddHours(8)));
daily.LastRunAt = now.AddHours(7.5);
Check("daily not twice", !TaskRunner.IsDue(daily, now.AddHours(9)));
Check("disabled never due", !TaskRunner.IsDue(new AutoTask { Enabled = false, Schedule = { Kind = ScheduleKind.Daily, DailyTime = "00:00" } }, now));

// Fake API server
var port = new Random().Next(20000, 40000);
using var listener = new HttpListener(); listener.Prefixes.Add($"http://127.0.0.1:{port}/"); listener.Start();
string? seenAuth = null, seenBody = null;
_ = Task.Run(async () =>
{
    while (listener.IsListening)
    {
        var ctx = await listener.GetContextAsync();
        seenAuth = ctx.Request.Headers["Authorization"];
        seenBody = new StreamReader(ctx.Request.InputStream).ReadToEnd();
        var json = Encoding.UTF8.GetBytes("{\"data\":{\"items\":[{\"don_vi\":\"Sở A\",\"tong\":\"5\"},{\"don_vi\":\"Sở B\",\"tong\":7}]}}");
        ctx.Response.OutputStream.Write(json); ctx.Response.Close();
    }
});
var cfg = new ApiSourceConfig
{
    Url = $"http://127.0.0.1:{port}/api", Auth = ApiAuthKind.Basic, Username = "u", ProtectedSecret = SecretProtector.Protect("p"),
    ArrayPath = "data.items", RowKeyField = "don_vi",
    Parameters = { new KeyValue { Name = "from", Value = "{month_start}" } }
};
var rows = await new ConfigurableApiSource(cfg).FetchAsync(now);
Check("fetch rows", rows.Count == 2 && rows[0].UnitName == "Sở A" && rows[1].Metrics["tong"] == "7");
Check("basic auth sent", seenAuth == "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("u:p")));
Check("date var in body", seenBody == "from=01/12/2026");
listener.Stop();

var mapped = AutoFillEngine.ApplyMapping(rows, new MappingConfig { AutoMapByHeaderName = false, Fields = { new FieldMap { ApiField = "tong", Column = "Tổng số" } } });
Check("mapping renames", mapped[0].Metrics.ContainsKey("Tổng số") && !mapped[0].Metrics.ContainsKey("tong") && !mapped[0].Metrics.ContainsKey("don_vi"));
var c1 = CurlImporter.Parse("""curl 'https://x.vn/api/get?from=01%2F12%2F2026&q=a+b' -H 'Authorization: Bearer tok123' -H 'Accept: application/json'""");
Check("curl get", c1.Source.Method == ApiMethod.Get && c1.Source.Url == "https://x.vn/api/get" && c1.Source.QueryParams.Count == 2 && c1.Source.QueryParams[1].Value == "a b");
Check("curl bearer", c1.Source.Auth == ApiAuthKind.Bearer && c1.PlainSecret == "tok123" && c1.Source.Headers.Count == 1);
var c2 = CurlImporter.Parse("""curl -X POST "https://x.vn/ws" -H "Content-Type: application/json" -H "Cookie: SESSIONID=abc" --data-raw '{"a":1}'""");
Check("curl json", c2.Source.Method == ApiMethod.Post && c2.Source.Body == ApiBodyKind.Json && c2.Source.RawBody == "{\"a\":1}" && c2.Source.Headers.Any(h => h.Name == "Cookie"));
var c3 = CurlImporter.Parse("curl https://x.vn/p -u user:pw -d maubaocao=abc -d domain=https%3A%2F%2Fd.vn");
Check("curl form+basic", c3.Source.Body == ApiBodyKind.Form && c3.Source.Parameters.Count == 2 && c3.Source.Parameters[1].Value == "https://d.vn" && c3.Source.Auth == ApiAuthKind.Basic && c3.Source.Username == "user" && c3.PlainSecret == "pw");
try { CurlImporter.Parse("wget x"); Check("not curl throws", false); } catch (FormatException) { Check("not curl throws", true); }
var pm = PeriodInfo.TryParse("202606", "2");
Check("period month", pm != null && pm.Start == new DateTime(2026, 6, 1) && pm.End == new DateTime(2026, 6, 30) && pm.Label == "Tháng 06/2026");
var pq = PeriodInfo.TryParse("20262", "3");
Check("period quarter", pq != null && pq.Start == new DateTime(2026, 4, 1) && pq.End == new DateTime(2026, 6, 30));
Check("period year/day/half", PeriodInfo.TryParse("2026")!.End == new DateTime(2026, 12, 31) && PeriodInfo.TryParse("20260615")!.Start == new DateTime(2026, 6, 15) && PeriodInfo.TryParse("20262", "8")!.Start == new DateTime(2026, 7, 1));
var pw53 = PeriodInfo.TryParse("2026053", "6");
Check("period week 53 (ISO)", pw53 != null && pw53.Start == new DateTime(2026, 12, 28) && pw53.End == new DateTime(2027, 1, 3));
var pw1 = PeriodInfo.TryParse("2027001", "6");
Check("period week 1 next year", pw1 != null && pw1.Start == new DateTime(2027, 1, 4));
Check("period week 53 invalid year", PeriodInfo.TryParse("2025053", "6") == null);
{
    // Ưu tiên Ngày bắt đầu/kết thúc (INPUT_FR/INPUT_TO), không dùng Ngày mở/đóng (StartDate/EndDate).
    var rr = new ReportItem { TimeId = "2026", PeriodTypeName = "Năm", StartDate = "05/01/2026", EndDate = "20/01/2027", PeriodStartDate = "01/01/2026", PeriodEndDate = "31/12/2026 23:59:59" };
    var rp = PeriodInfo.FromReport(rr);
    Check("period from report dates (not open/close dates)", rp != null && rp.FromReportDates && rp.Start == new DateTime(2026, 1, 1) && rp.End == new DateTime(2026, 12, 31) && rp.Kind == PeriodKind.Year);
    var rr2 = new ReportItem { TimeId = "202606", PeriodTypeName = "Tháng", StartDate = "01/07/2026", EndDate = "10/07/2026" };
    var rp2 = PeriodInfo.FromReport(rr2);
    Check("period falls back to code when no report dates", rp2 != null && !rp2.FromReportDates && rp2.Start == new DateTime(2026, 6, 1) && rp2.End == new DateTime(2026, 6, 30));
}
Check("period invalid", PeriodInfo.TryParse("202613", "2") == null && PeriodInfo.TryParse("abc") == null);
Check("period vars", TemplateVariables.Expand("{period_start}-{period_end:yyyy-MM-dd}-{period_code}", now, pm) == "01/06/2026-2026-06-30-202606");
try { TemplateVariables.Expand("{period_start}", now); Check("period var needs period", false); } catch (FormatException) { Check("period var needs period", true); }

var port2 = new Random().Next(40001, 50000);
using var l2 = new HttpListener(); l2.Prefixes.Add($"http://127.0.0.1:{port2}/"); l2.Start();
string? body2 = null;
_ = Task.Run(async () => { while (l2.IsListening) { var c = await l2.GetContextAsync(); body2 = new StreamReader(c.Request.InputStream).ReadToEnd(); c.Response.OutputStream.Write(Encoding.UTF8.GetBytes("[]")); c.Response.Close(); } });
var cfg2 = new ApiSourceConfig
{
    Url = $"http://127.0.0.1:{port2}/x",
    Parameters = { new KeyValue { Name = "tu", Value = "{today}" }, new KeyValue { Name = "den", Value = "{month_end}" }, new KeyValue { Name = "ky", Value = "" } },
    PeriodBindings = { new PeriodBinding { Field = "tu", Kind = PeriodValueKind.Start }, new PeriodBinding { Field = "den", Kind = PeriodValueKind.End, Format = "yyyy-MM-dd" }, new PeriodBinding { Field = "ky", Kind = PeriodValueKind.Code } }
};
await new ConfigurableApiSource(cfg2).FetchRawAsync(now, pm);
Check("period binding applied", body2 == "tu=01/06/2026&den=2026-06-30&ky=202606");
cfg2.Parameters[0].Value = "01/07/2026"; cfg2.Parameters[1].Value = "31/12/2026";
await new ConfigurableApiSource(cfg2).FetchRawAsync(now, pm);
Check("form body like Postman keeps / and :, still escapes & = space", new StreamReader(ConfigurableApiSource.FormBody(new Dictionary<string, string> { ["d"] = "https://x.vn", ["q"] = "a&b=c d" }).ReadAsStream()).ReadToEnd() == "d=https://x.vn&q=a%26b%3Dc%20d");
Check("typed numbers beat period binding; variables/blank still follow it", body2 == "tu=01/07/2026&den=31/12/2026&ky=202606");
cfg2.Parameters[0].Value = "{today}"; cfg2.Parameters[1].Value = "{today}";
try { await new ConfigurableApiSource(cfg2).FetchRawAsync(now, null); Check("binding needs period", false); } catch (InvalidOperationException) { Check("binding needs period", true); }
l2.Stop();
// --- Chỉ tiêu động ---
var parentA = new IndicatorItem { IndId = "10", IndCode = "1", IndName = "Nhóm đơn vị", IndType = "1", GroupId = "1", AllowAddRow = true, RootId = "10" };
var childA = new IndicatorItem { IndId = "11", IndCode = "1.1", IndName = "Sở A", ParentId = "10", IsSubInd = true, Level = 1 };
var tail = new IndicatorItem { IndId = "20", IndCode = "2", IndName = "Tổng", IndType = "1", GroupId = "1" };
var all = new List<IndicatorItem> { parentA, childA, tail };
var rep = new ReportItem { ObjId = "77", TargetOrgId = "5" };
var created = SubIndicatorFactory.AddSubIndicator(all, parentA, rep, new AuthSession { OrgId = "5" }, "Sở B");
Check("factory inserts at group end", created != null && all.IndexOf(created) == 2 && all[3] == tail);
Check("factory fields", created!.IndId == "-1" && created.IsNewSubIndicator && created.IsSubInd && created.ParentId == "10" && created.IndName == "Sở B" && created.IndCode.Split('_')[1] == "77" && created.IsEditable);
var top = SubIndicatorFactory.AddSubIndicator(all, parentA, rep, new AuthSession { OrgId = "5" }, "Mới nhất", insertFirst: true);
Check("factory insertFirst puts new row right under parent", all.IndexOf(top!) == all.IndexOf(parentA) + 1 && all[all.IndexOf(top!) + 1] == childA);
var after = SubIndicatorFactory.AddSubIndicator(all, top!, rep, new AuthSession { OrgId = "5" }, "Kế tiếp");
Check("new row after anchor keeps API order", all.IndexOf(after!) == all.IndexOf(top!) + 1);
all.Remove(top!); all.Remove(after!);
var (par, perr) = AutoFillEngine.FindDynamicParent(all, new DynamicRowsConfig());
Check("auto parent", par == parentA && perr == "");
all.Add(new IndicatorItem { IndId = "30", IndCode = "3", IndName = "Nhóm khác", AllowAddRow = true });
Check("ambiguous parent refused", AutoFillEngine.FindDynamicParent(all, new DynamicRowsConfig()).Parent == null);
Check("named parent", AutoFillEngine.FindDynamicParent(all, new DynamicRowsConfig { ParentMatch = "nhom khac" }).Parent?.IndId == "30");
Check("no add-row parent", AutoFillEngine.FindDynamicParent(new List<IndicatorItem> { tail }, new DynamicRowsConfig()).Parent == null);
var eng = new AutoFillEngine();
var hdr = new List<ColumnHeaderInfo> { new ColumnHeaderInfo { HeaderName = "Tổng số", FldCode = "F1", Field = "F1" } };
var apiRows = new List<ApiUnitMetricRow>
{
    new() { UnitName = "Sở A", Metrics = { ["Tổng số"] = "5" } },
    new() { UnitName = "Sở C", Metrics = { ["Tổng số"] = "9" } }
};
var prev = eng.BuildPreviewDetailed(apiRows, new List<IndicatorItem> { parentA, childA, created }, hdr);
Check("unmatched detected", prev.Unmatched.Count == 1 && prev.Unmatched[0].UnitName == "Sở C" && prev.Rows.Count == 1);
var added = SubIndicatorFactory.AddSubIndicator(all, parentA, rep, new AuthSession { OrgId = "5" }, "Sở C");
var prev2 = eng.BuildPreviewDetailed(apiRows, all, hdr);
Check("rerun idempotent after add", prev2.Unmatched.Count == 0 && prev2.Rows.Count(r => r.IndicatorName == "Sở C") == 1);
{
    // Chạy lại cùng khóa nhưng số liệu đổi: ghi đè lên đúng chỉ tiêu đã có (không thêm mới), dòng không đổi thì "Giữ nguyên".
    var ck = new IndicatorItem { IndId = "50", IndCode = "N1", IndName = "VB A", IndType = "1", GroupId = "1", IsSubInd = true, ParentId = "10" };
    var ck2 = new IndicatorItem { IndId = "51", IndCode = "N2", IndName = "VB B", IndType = "1", GroupId = "1", IsSubInd = true, ParentId = "10" };
    ck.SetColumnValue("F1", "1"); ck2.SetColumnValue("F1", "2");
    var again = new List<ApiUnitMetricRow>
    {
        new() { UnitName = "N1", KeyKind = "code", Metrics = { ["Tổng số"] = "1" } },
        new() { UnitName = "N2", KeyKind = "code", Metrics = { ["Tổng số"] = "7" } }
    };
    var pr = eng.BuildPreviewDetailed(again, new List<IndicatorItem> { ck, ck2 }, hdr);
    Check("rerun overwrites same code (changed only)", pr.Unmatched.Count == 0 && pr.Rows.Count == 2
        && pr.Rows.Single(r => r.IndicatorCode == "N1").Status == "Giữ nguyên"
        && pr.Rows.Single(r => r.IndicatorCode == "N2").Status == "Cập nhật" && pr.Rows.Single(r => r.IndicatorCode == "N2").NewValue == "7");
}
Check("dynamic name field", AutoFillEngine.DynamicName(new ApiUnitMetricRow { UnitName = "x", Metrics = { ["ten"] = " Sở D " } }, new DynamicRowsConfig { NameField = "ten" }) == "Sở D");
// --- Tổng hợp + phân trang ---
ApiUnitMetricRow R(string dv, string tt, string han, string sl = "1") => new() { UnitName = "", Metrics = { ["dv"] = dv, ["trangthai"] = tt, ["thoihan"] = han, ["sl"] = sl } };
var raw = new List<ApiUnitMetricRow> { R("Sở Y tế", "Hoàn thành", "30/11/2026", "2"), R("Sở Y tế", "Đang xử lý", "01/01/2026", "3"), R("Sở Y tế", "Đang xử lý", "30/12/2026"), R("Sở GD", "Hoàn thành", "01/01/2026"), R("", "x", "01/01/2026") };
var agg = Aggregator.Apply(raw, new AggregationConfig
{
    Enabled = true, GroupField = "dv",
    Measures =
    {
        new MeasureConfig { Name = "Tổng", Func = AggFunc.Count },
        new MeasureConfig { Name = "Xong", Func = AggFunc.Count, Filter = "trangthai = hoàn thành" },
        new MeasureConfig { Name = "QuáHạn", Func = AggFunc.Count, Filter = "trangthai != Hoàn thành; thoihan < {today}" },
        new MeasureConfig { Name = "TổngSL", Func = AggFunc.Sum, Field = "sl" },
        new MeasureConfig { Name = "TT", Func = AggFunc.CountDistinct, Field = "trangthai" }
    }
}, now);
var y = agg.First(a => a.UnitName == "Sở Y tế");
Check("agg groups skip empty key", agg.Count == 2);
Check("agg count/filter", y.Metrics["Tổng"] == "3" && y.Metrics["Xong"] == "1" && y.Metrics["QuáHạn"] == "1");
Check("agg sum/distinct", y.Metrics["TổngSL"] == "6" && y.Metrics["TT"] == "2");
Check("agg zero kept", agg.First(a => a.UnitName == "Sở GD").Metrics["QuáHạn"] == "0");
try { Aggregator.ParseFilter("abc", now); Check("bad filter throws", false); } catch (FormatException) { Check("bad filter throws", true); }
Check("empty filter ops", Aggregator.ParseFilter("x empty", now)[0](new Dictionary<string, string> { ["x"] = " " }) && !Aggregator.ParseFilter("x !empty", now)[0](new Dictionary<string, string> { ["x"] = " " }));

var port3 = new Random().Next(50001, 60000);
using var l3 = new HttpListener(); l3.Prefixes.Add($"http://127.0.0.1:{port3}/"); l3.Start();
var bodies = new List<string>();
_ = Task.Run(async () =>
{
    while (l3.IsListening)
    {
        var c = await l3.GetContextAsync();
        var b = new StreamReader(c.Request.InputStream).ReadToEnd(); bodies.Add(b);
        var page = int.Parse(System.Text.RegularExpressions.Regex.Match(b, @"pagenumber=(\d+)").Groups[1].Value);
        var items = Enumerable.Range((page - 1) * 2, 2).Where(i => i < 5).Select(i => $"{{\"id\":{i},\"dv\":\"D{i % 2}\"}}");
        c.Response.OutputStream.Write(Encoding.UTF8.GetBytes($"{{\"total\":5,\"data\":[{string.Join(",", items)}]}}")); c.Response.Close();
    }
});
var pcfg = new ApiSourceConfig
{
    Url = $"http://127.0.0.1:{port3}/p", Paging = { Enabled = true, PageSize = 2 },
    Aggregation = { Enabled = true, GroupField = "dv", Measures = { new MeasureConfig { Name = "N", Func = AggFunc.Count } } }
};
var prow = await new ConfigurableApiSource(pcfg).FetchAsync(now);
Check("paging fetches all pages + aggregates", bodies.Count == 3 && prow.Sum(r => int.Parse(r.Metrics["N"])) == 5 && bodies[0].Contains("pagesize=2"));
pcfg.Paging.MaxPages = 2;
try { await new ConfigurableApiSource(pcfg).FetchAsync(now); Check("incomplete paging refused", false); } catch (InvalidDataException) { Check("incomplete paging refused", true); }
pcfg.Paging.MaxPages = 200; pcfg.Paging.MaxRecords = 3;
{
    var capSrc = new ConfigurableApiSource(pcfg);
    var capped = await capSrc.FetchAllRawRowsAsync(now);
    Check("max records caps without error", capped.Rows.Count == 3 && capSrc.LastTruncated && capSrc.LastTotal == 5);
}
pcfg.Paging.MaxRecords = 0;
pcfg.Aggregation.Enabled = false; pcfg.RowFilter = "id >= 3";
{
    var fr = await new ConfigurableApiSource(pcfg).FetchAsync(now);
    Check("row filter keeps matching rows", fr.Count == 2 && fr.All(r => int.Parse(r.Metrics["id"]) >= 3));
}
pcfg.RowFilter = "id = 0 | 4";
{
    var fr2 = await new ConfigurableApiSource(pcfg).FetchAsync(now);
    Check("row filter OR alternatives", fr2.Count == 2 && fr2.Select(r => r.Metrics["id"]).OrderBy(x => x).SequenceEqual(new[] { "0", "4" }));
}
pcfg.RowFilter = "id = 1; id = 2";
{
    var fr3 = await new ConfigurableApiSource(pcfg).FetchAsync(now);
    Check("same field twice is AND (none)", fr3.Count == 0);
}
pcfg.RowFilter = "id >= 3"; pcfg.Paging.MaxRecords = 1;
{
    var cs = new ConfigurableApiSource(pcfg);
    var cr = await cs.FetchAllRawRowsAsync(now);
    Check("cap counts after filter", cr.Rows.Count == 1 && int.Parse(cr.Rows[0].Metrics["id"]) >= 3 && cs.LastTruncated && cs.LastBeforeFilter >= 4);
}
pcfg.Paging.MaxRecords = 0; pcfg.RowFilter = "";
l3.Stop();
{
    var port4 = new Random().Next(40001, 50000);
    using var l4 = new HttpListener(); l4.Prefixes.Add($"http://127.0.0.1:{port4}/"); l4.Start();
    _ = Task.Run(async () => { while (l4.IsListening) { var c = await l4.GetContextAsync(); c.Response.OutputStream.Write(Encoding.UTF8.GetBytes("{\"total\":9,\"data\":[{\"id\":1},{\"id\":2}]}")); c.Response.Close(); } });
    var rcfg = new ApiSourceConfig { Url = $"http://127.0.0.1:{port4}/p", Paging = { Enabled = true, PageSize = 2 } };
    try { await new ConfigurableApiSource(rcfg).FetchAsync(now); Check("repeated page refused", false); } catch (InvalidDataException) { Check("repeated page refused", true); }
    l4.Stop();
}
// --- Ánh xạ chỉ tiêu / cột mặc định ---
var i1 = new IndicatorItem { IndId = "1", IndCode = "TT012", IndName = "Sở Y tế", IndType = "1", GroupId = "1" };
var i2 = new IndicatorItem { IndId = "2", IndCode = "TT013", IndName = "Sở Y tế (khối 2)", IndType = "1", GroupId = "1" };
var inds = new List<IndicatorItem> { i1, i2 };
var kr = new List<ApiUnitMetricRow> { new() { UnitName = "x", Metrics = { ["ma"] = "TT013", ["Tổng số"] = "7" } } };
var kmap = AutoFillEngine.ApplyMapping(kr, new MappingConfig { KeyField = "ma", KeyBy = RowMatchKind.ByCode });
var kprev = eng.BuildPreviewDetailed(kmap, inds, hdr);
Check("key field exact by code", kprev.Rows.Count == 1 && kprev.Rows[0].IndicatorCode == "TT013");
var nmap = AutoFillEngine.ApplyMapping(new List<ApiUnitMetricRow> { new() { UnitName = "x", Metrics = { ["ten"] = "Sở Y tế", ["Tổng số"] = "7" } } }, new MappingConfig { KeyField = "ten", KeyBy = RowMatchKind.ByName });
var nprev = eng.BuildPreviewDetailed(nmap, inds, hdr);
Check("key by name is exact (no fuzzy ambiguity)", nprev.Rows.Count == 1 && nprev.Rows[0].IndicatorCode == "TT012");
var rm = eng.BuildPreviewDetailed(new List<ApiUnitMetricRow> { new() { UnitName = "SYT", Metrics = { ["Tổng số"] = "3" } } }, inds, hdr, new List<RowMap> { new() { ApiValue = "SYT", Indicator = "TT013 | Sở Y tế (khối 2)" } });
Check("manual row map wins", rm.Rows.Count == 1 && rm.Rows[0].IndicatorCode == "TT013");
var dm = AutoFillEngine.ApplyMapping(new List<ApiUnitMetricRow> { new() { UnitName = "x", Metrics = { ["dvt"] = "Hồ sơ", ["stt"] = "5", ["Tổng số"] = "1" } } },
    new MappingConfig { Fields = { new FieldMap { ApiField = "dvt", Column = "Đơn vị tính (mặc định)" }, new FieldMap { ApiField = "stt", Column = "STT" } } });
Check("default columns carried, not written as data", dm[0].Defaults!["unit"] == "Hồ sơ" && dm[0].Defaults!["stt"] == "5" && !dm[0].Metrics.ContainsKey("dvt") && !dm[0].Metrics.ContainsKey("Đơn vị tính"));
// --- Thông số mặc định chỉ áp cho chỉ tiêu con dưới cha cho phép thêm ---
var pAdd = new IndicatorItem { IndId = "100", IndCode = "P", IndName = "Cha thêm được", AllowAddRow = true };
var pNo = new IndicatorItem { IndId = "200", IndCode = "Q", IndName = "Cha không thêm" };
var sub1 = new IndicatorItem { IndId = "101", IndCode = "P.1", IndName = "Cũ", IndUnit = "A", ParentId = "100", IsSubInd = true };
var sub2 = new IndicatorItem { IndId = "201", IndCode = "Q.1", IndName = "Cũ", ParentId = "200", IsSubInd = true };
var every = new List<IndicatorItem> { pAdd, sub1, pNo, sub2 };
var dapi = new ApiUnitMetricRow { UnitName = "k", Metrics = { }, Defaults = new() { ["name"] = "Mới", ["unit"] = "Hồ sơ", ["stt"] = "3", ["code"] = "X1" } };
Check("defaults applied to sub under add-row parent", AutoFillEngine.ApplySubIndicatorDefaults(sub1, dapi, every, false) && sub1.IndName == "Mới" && sub1.IndUnit == "Hồ sơ" && sub1.SttDisplay == "3" && sub1.IndCode == "P.1");
Check("existing sub keeps its code", sub1.IndCode == "P.1");
Check("sub under non-add parent untouched", !AutoFillEngine.ApplySubIndicatorDefaults(sub2, dapi, every, false) && sub2.IndName == "Cũ");
Check("normal indicator untouched", !AutoFillEngine.ApplySubIndicatorDefaults(pAdd, dapi, every, false) && pAdd.IndName == "Cha thêm được");
var sub3 = new IndicatorItem { IndId = "-1", IndCode = "gen", ParentId = "100", IsSubInd = true, IsNewSubIndicator = true };
every.Add(sub3);
Check("new sub may take mapped code", AutoFillEngine.ApplySubIndicatorDefaults(sub3, dapi, every, true) && sub3.IndCode == "X1");
// --- quy đổi giá trị + ghép trường + mẫu Danh sách công việc ---
Check("translate hit", AutoFillEngine.TranslateValue("3", TaskStore.TinhTrangTable) == "Đã thực hiện (đúng hạn)");
Check("translate miss keeps", AutoFillEngine.TranslateValue("9", TaskStore.TinhTrangTable) == "9");
Check("translate empty table", AutoFillEngine.TranslateValue("1", "") == "1");
{
    var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["sokyhieu"] = "12/QĐ", ["trichyeu"] = "Về  việc A" };
    Check("template merge", AutoFillEngine.TryResolveField(m, "{sokyhieu} - {trichyeu}", out var mv) && mv == "12/QĐ - Về việc A");
    {
    var kq = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["ketquathuchien"] = "{'id': 'A1','trangthai': '1','ykien': 'Đã báo cáo xong','giaitrinh': '','files': [{'filename': 'x.pdf'}]}", ["rong"] = "" };
    Check("extract key single-quote", AutoFillEngine.TryResolveField(kq, "ketquathuchien#ykien", out var kv1) && kv1 == "Đã báo cáo xong");
    Check("extract key in template", AutoFillEngine.TryResolveField(kq, "{ketquathuchien#ykien} (id {ketquathuchien#id})", out var kv2) && kv2 == "Đã báo cáo xong (id A1)");
    {
    var rich = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["kq"] = "{'trangthai': '1','vanbantraloi_loaivanban': 'Công văn','vanbantraloi_sokyhieu': '3448/SKHCN-CN&ĐMST','vanbantraloi_ngayky': '04/11/2026'}", ["kq2"] = "{'trangthai': '1','vanbantraloi_sokyhieu': ''}" };
    var tpl = "Đã hoàn thành [[(Có văn bản trả lời: {kq#vanbantraloi_loaivanban} số {kq#vanbantraloi_sokyhieu} ngày {kq#vanbantraloi_ngayky})]]";
    Check("translate inside template", AutoFillEngine.TryResolveField(rich, "{kq#trangthai|0=Chưa hoàn thành;1=Đã hoàn thành} [[(VB: {kq#vanbantraloi_sokyhieu})]]", out var o4) && o4 == "Đã hoàn thành (VB: 3448/SKHCN-CN&ĐMST)");
    Check("translate unknown code keeps raw", AutoFillEngine.TryResolveField(rich, "{kq#trangthai|0=Chưa}", out var o5) && o5 == "1");
    Check("optional group kept when complete", AutoFillEngine.TryResolveField(rich, tpl, out var o1) && o1 == "Đã hoàn thành (Có văn bản trả lời: Công văn số 3448/SKHCN-CN&ĐMST ngày 04/11/2026)");
    Check("optional group dropped when empty", AutoFillEngine.TryResolveField(rich, "Đã hoàn thành [[(VB: {kq2#vanbantraloi_sokyhieu})]]", out var o2) == false || o2 == "Đã hoàn thành");
    Check("optional group dropped, fixed text stays", AutoFillEngine.TryResolveField(rich, "{kq#trangthai} [[(VB: {kq2#vanbantraloi_sokyhieu})]]", out var o3) && o3 == "1");
}
Check("extract empty key => none", !AutoFillEngine.TryResolveField(kq, "ketquathuchien#giaitrinh", out _));
    var multi = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["k"] = "[{\"ykien\": \"A\"},{\"ykien\": \"B\"}]" };
    Check("extract multiple joined", AutoFillEngine.TryResolveField(multi, "k#ykien", out var kv3) && kv3 == "A; B");
}
{
    var cols = new List<ColumnHeaderInfo> { new() { FldCode = "F1", AttrCode = "A1", DataType = "String" } };
    var root = new IndicatorItem { IndId = "1", IndName = "Cha", IndType = "2", ParentId = "" };
    var kidA = new IndicatorItem { IndId = "2", IndName = "A", IsSubInd = true, ParentId = "1" };
    var kidB = new IndicatorItem { IndId = "3", IndName = "B", IsSubInd = true, ParentId = "1" };
    var kidC = new IndicatorItem { IndId = "4", IndName = "C", IsSubInd = true, ParentId = "1" };
    var rowsP = new List<IndicatorItem> { root, kidA, kidB, kidC };
    var snap = PartialSave.Snapshot(rowsP, cols);
    kidA.SetColumnValue("F1", "x"); kidC.SetColumnValue("F1", "y");
    var changedRows = PartialSave.ChangedRows(rowsP, cols, snap);
    Check("partial changed rows", changedRows.SequenceEqual(new[] { kidA, kidC }));
    var parts = PartialSave.Chunks(rowsP, changedRows, 1);
    Check("partial chunks keep parent", parts.Count == 2 && parts[0].SequenceEqual(new[] { root, kidA }) && parts[1].SequenceEqual(new[] { root, kidC }));
    Check("partial unsaved", PartialSave.Unsaved(changedRows, rowsP, cols).Count == 0
        && PartialSave.Unsaved(changedRows, new List<IndicatorItem> { root, new() { IndId = "2", IndName = "A" }, kidB, kidC }, cols).SequenceEqual(new[] { "A" }));
}
{
    // Thêm hàng loạt phải giống hệt thêm từng dòng.
    List<IndicatorItem> Tree() => new()
    {
        new() { IndId = "1", IndName = "Cha", IndCode = "P", AllowAddRow = true },
        new() { IndId = "2", IndName = "Cũ", IndCode = "7_x", ParentId = "1", IsSubInd = true, Level = 1 },
        new() { IndId = "9", IndName = "Nhóm sau", IndCode = "Q" }
    };
    var one = Tree(); var many = Tree();
    var who = new AuthSession { OrgId = "5" }; var rp = new ReportItem { ObjId = "10" };
    foreach (var nm in new[] { "a", "b", "c" }) SubIndicatorFactory.AddSubIndicator(one, one[0], rp, who, nm);
    SubIndicatorFactory.AddSubIndicators(many, many[0], rp, who, new[] { "a", "b", "c" });
    string Shape(List<IndicatorItem> l) => string.Join(";", l.Select(x => $"{x.IndName}|{x.IndCode.Split('_')[0]}|{x.ParentId}|{x.Level}|{x.Stt}"));
    Check("bulk add equals one-by-one", Shape(one) == Shape(many));

    // Đổi tên theo API vẫn phải ghi được số liệu trong cùng lần chạy.
    var renamed = new IndicatorItem { IndId = "3", IndName = "Tên cũ", IndCode = "M1" };
    var pv = new List<AutoFillPreviewRow> { new() { Target = renamed, IndicatorName = "Tên cũ", IndicatorCode = "M1", ColumnCode = "F1", NewValue = "5", Status = "Cập nhật" } };
    renamed.IndName = "Tên mới";
    new AutoFillEngine().ApplyPreviewToIndicators(pv, new List<IndicatorItem> { renamed });
    Check("renamed row still gets values", renamed.GetColumnValue("F1") == "5");
}
Check("template none", !AutoFillEngine.TryResolveField(m, "{x}", out _));
    var preset = TaskStore.VbcddhPreset();
    var prows = new List<ApiUnitMetricRow> { new() { UnitName = "", Metrics = new(StringComparer.OrdinalIgnoreCase) { ["NoteID"] = "A1", ["sokyhieu"] = "12/QĐ", ["trichyeu"] = "Việc A", ["tinhtrang"] = "4", ["donvithuchien"] = "Sở X" } } };
    var res = AutoFillEngine.ApplyMapping(prows, preset.Mapping);
    Check("preset key by code", res[0].UnitName == "A1" && res[0].KeyKind == "code");
    Check("preset translated", res[0].Metrics["Trạng thái"] == "Đã thực hiện (quá hạn)");
    Check("preset defaults", res[0].Defaults!["name"] == "12/QĐ - Việc A" && res[0].Defaults["unit"] == "Sở X" && res[0].Defaults["code"] == "A1");
}
{
    // Cắt chuỗi dài theo độ dài cột
    var th = new List<ColumnHeaderInfo> { new ColumnHeaderInfo { HeaderName = "Nội dung", FldCode = "C1", Field = "C1", DataType = "3", MaxLength = 10 } };
    var ti = new IndicatorItem { IndId = "1", IndCode = "X", IndName = "VB X", IndType = "1", GroupId = "1" };
    ti.SetColumnValue("C1", "0123456789ABCDEF");
    Check("too long blocked", TaskRunner.ValidateBeforeSave(new List<IndicatorItem> { ti }, th) != null);
    var cutList = TaskRunner.TruncateLongValues(new List<IndicatorItem> { ti }, th);
    Check("truncate to max", cutList.Count == 1 && ti.GetColumnValue("C1") == "012345678…" && TaskRunner.ValidateBeforeSave(new List<IndicatorItem> { ti }, th) == null);
    ti.SetColumnValue("C1", "abc defg hijk");
    TaskRunner.TruncateLongValues(new List<IndicatorItem> { ti }, th);
    Check("truncate at word boundary", ti.GetColumnValue("C1") == "abc defg…");
}
{
    // Bearer đăng nhập lấy token: lấy token một lần, dùng lại, 401 thì lấy token mới và gửi lại đúng một lần.
    ApiTokenProvider.CachePath = Path.Combine(Path.GetTempPath(), "vsrauto-token-test-" + Guid.NewGuid().ToString("N") + ".json");
    var tport = new Random().Next(50001, 60000);
    using var tl = new HttpListener(); tl.Prefixes.Add($"http://127.0.0.1:{tport}/"); tl.Start();
    int logins = 0, dataCalls = 0; string goodToken = "tok-1"; var tokAuths = new List<string>(); string? loginBody = null;
    _ = Task.Run(async () =>
    {
        while (tl.IsListening)
        {
            HttpListenerContext c; try { c = await tl.GetContextAsync(); } catch { return; }
            var path = c.Request.Url!.AbsolutePath;
            if (path == "/api/tokens")
            {
                logins++; loginBody = new StreamReader(c.Request.InputStream).ReadToEnd();
                var bytes = Encoding.UTF8.GetBytes("{\"token\":\"" + goodToken + "\",\"refreshToken\":\"r\"}");
                c.Response.OutputStream.Write(bytes);
            }
            else
            {
                dataCalls++; var auth = c.Request.Headers["Authorization"] ?? ""; tokAuths.Add(auth);
                if (auth != "Bearer " + goodToken) c.Response.StatusCode = 401;
                else c.Response.OutputStream.Write(Encoding.UTF8.GetBytes("{\"data\":{\"chiTieu\":[{\"maChiTieu\":\"VPUB_07\",\"giaTri\":5}]}}"));
            }
            c.Response.Close();
        }
    });
    var tcfg = new ApiSourceConfig { Url = $"http://127.0.0.1:{tport}/api/v1/chitieuvpubs", Method = ApiMethod.Get, Auth = ApiAuthKind.BearerLogin,
        TokenUrl = $"http://127.0.0.1:{tport}/api/tokens", Username = "vpub", ProtectedSecret = SecretProtector.Protect("p@ss"), ArrayPath = "data.chiTieu" };
    var r1 = await new ConfigurableApiSource(tcfg).FetchAllRawRowsAsync(DateTime.Now);
    var r2 = await new ConfigurableApiSource(tcfg).FetchAllRawRowsAsync(DateTime.Now);
    Check("token login sends JSON userName/password once and reuses the token", logins == 1 && dataCalls == 2 && r1.Rows.Count == 1 && r2.Rows.Count == 1
        && r1.Rows[0].Metrics["maChiTieu"] == "VPUB_07" && loginBody == "{\"userName\":\"vpub\",\"password\":\"p@ss\"}" && tokAuths.All(a => a == "Bearer tok-1"));
    goodToken = "tok-2"; // máy chủ thu hồi token cũ
    var r3 = await new ConfigurableApiSource(tcfg).FetchAllRawRowsAsync(DateTime.Now);
    Check("401 refreshes the token once and retries", logins == 2 && r3.Rows.Count == 1 && tokAuths[^1] == "Bearer tok-2" && dataCalls == 4);
    var tokRaw = new ConfigurableApiSource(tcfg); await tokRaw.FetchRawAsync(DateTime.Now);
    Check("raw request log hides the token", tokRaw.LastRawRequest.Contains("Authorization: Bearer ***") && !tokRaw.LastRawRequest.Contains("tok-2"));
    ApiTokenProvider.Invalidate(tcfg.TokenUrl, tcfg.Username);
    tcfg.ProtectedSecurityCode = SecretProtector.Protect("MBV1");
    await new ConfigurableApiSource(tcfg).FetchAllRawRowsAsync(DateTime.Now);
    Check("token login sends securityCode when set", loginBody == "{\"userName\":\"vpub\",\"password\":\"p@ss\",\"securityCode\":\"MBV1\"}");
    tl.Stop(); try { File.Delete(ApiTokenProvider.CachePath!); } catch { }
    ApiTokenProvider.CachePath = null;
}
{
    // Trùng khóa: giữ dòng đầu, loại dòng sau (giữ thứ tự).
    var d1 = new ApiUnitMetricRow { UnitName = "7B4586" }; var d2 = new ApiUnitMetricRow { UnitName = "7B4586" }; var d3 = new ApiUnitMetricRow { UnitName = "AAA" };
    var (keptRows, droppedRows) = TaskRunner.DropDuplicateKeys(new List<ApiUnitMetricRow> { d1, d3, d2 });
    Check("duplicate keys keep first row, drop later", keptRows.Count == 2 && keptRows[0] == d1 && keptRows[1] == d3 && droppedRows.Count == 1 && droppedRows[0] == d2);
}
{
    // Ô xung đột: tác vụ tự động giữ số liệu mới từ API, lần lưu sau ghi đè lên giá trị máy chủ.
    var ch = new List<ColumnHeaderInfo> { new ColumnHeaderInfo { HeaderName = "Tình trạng", FldCode = "C1", Field = "C1" } };
    var ci = new IndicatorItem { IndId = "1", IndCode = "X", IndName = "VB X", IndType = "1", GroupId = "1" };
    ci.RestoreSavedCellValue("C1", "1");
    ci.SetColumnValue("C1", "3");
    ci.SetConflict("C1", "2");
    var kept = TaskRunner.KeepApiValuesOnConflicts(new List<IndicatorItem> { ci }, ch);
    Check("conflict keeps API value and rebases on server value", kept.Count == 1 && kept[0].Contains("'2' → '3'") && !ci.HasConflict("C1")
        && ci.GetColumnValue("C1") == "3" && ci.GetOriginalColumnValue("C1") == "2" && ci.IsCellModified("C1"));
}
{
    // Chia nội dung dài thành nhiều cột, ngắt ở dấu cách/dấu câu, không cắt đôi chữ
    var words = string.Join(" ", Enumerable.Range(1, 400).Select(i => "chữ" + i)); // ~2.6k ký tự
    var parts = AutoFillEngine.SplitText(words, 1000);
    Check("split parts within size", parts.All(p => p.Length <= 1000) && parts.Count == 3);
    Check("split keeps words whole", string.Join(" ", parts) == words && parts.All(p => !p.StartsWith(" ") && !p.EndsWith(" ")));
    var m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["noidung"] = words, ["ngan"] = "Ngắn gọn" };
    Check("part 1 via field", AutoFillEngine.TryResolveField(m, "noidung[1:1000]", out var p1) && p1 == parts[0]);
    Check("part 2 via field", AutoFillEngine.TryResolveField(m, "noidung[2:1000]", out var p2) && p2 == parts[1]);
    Check("short text: part 1 full, part 2 none", AutoFillEngine.TryResolveField(m, "ngan[1:1000]", out var s1) && s1 == "Ngắn gọn" && !AutoFillEngine.TryResolveField(m, "ngan[2:1000]", out _));
    var commaText = new string('a', 995) + ", " + new string('b', 20);
    var cp = AutoFillEngine.SplitText(commaText, 997);
    Check("break after comma within limit", cp[0] == new string('a', 995) + "," && cp[1] == new string('b', 20));
    var noBreak = new string('x', 2500);
    Check("no separator: hard cut", AutoFillEngine.SplitText(noBreak, 1000).Select(p => p.Length).SequenceEqual(new[] { 1000, 1000, 500 }));
}
{
    var longText = string.Join(" ", Enumerable.Range(1, 500).Select(i => "từ" + i)); // ~2.9k ký tự → 3 đoạn × 1000
    var orow = new List<ApiUnitMetricRow> { new() { UnitName = "N9", Metrics = new(StringComparer.OrdinalIgnoreCase) { ["noidung"] = longText } } };
    var two = new List<FieldMap> { new() { ApiField = "noidung[1:1000]", Column = "C1" }, new() { ApiField = "noidung[2:1000]", Column = "C2" } };
    Check("overflow detected with 2 parts", AutoFillEngine.FindSplitOverflow(orow, two).Count == 1);
    two.Add(new() { ApiField = "{noidung[3:1000]}", Column = "C3" });
    Check("no overflow with 3 parts", AutoFillEngine.FindSplitOverflow(orow, two).Count == 0);
    var omap = AutoFillEngine.ApplyMapping(orow, new MappingConfig { AutoMapByHeaderName = false, Fields = two });
    Check("3 parts rejoin to original", string.Join(" ", new[] { "C1", "C2", "C3" }.Select(c => omap[0].Metrics[c])) == longText);
}
{
    Check("html br to newline", AutoFillEngine.CleanHtml("1. Mục A<br>- Dự án X: 100%<BR/>2. Mục B") == "1. Mục A\n- Dự án X: 100%\n2. Mục B");
    Check("html entities/tags", AutoFillEngine.CleanHtml("<p>A&nbsp;&amp;&nbsp;B</p><b>C</b>") == "A & B\nC");
    Check("plain text untouched", AutoFillEngine.CleanHtml("Sở Y tế  - 1/2") == "Sở Y tế  - 1/2");
    var mm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["k"] = "dòng 1\ndòng   2" };
    Check("template keeps newline", AutoFillEngine.TryResolveField(mm, "{k}", out var kv) && kv == "dòng 1\ndòng 2");
}
{
    // Thống kê TTHC: mỗi đơn vị một dòng, kèm dòng tổng và cột tính thêm.
    var tthc = TaskStore.TthcPreset();
    var body = "{\"data\":{\"chiTieu\":[" +
        "{\"maChiTieu\":\"VPUB_07\",\"giaTri\":250,\"chiTietDonVi\":[{\"maDinhDanh\":\"H1\",\"tenDonVi\":\"Sở A\",\"giaTri\":29}]}," +
        "{\"maChiTieu\":\"VPUB_14\",\"giaTri\":96.5,\"tuSo\":193,\"mauSo\":200,\"chiTietDonVi\":[{\"maDinhDanh\":\"H1\",\"tenDonVi\":\"Sở A\",\"tuSo\":18,\"mauSo\":20}]}," +
        "{\"maChiTieu\":\"VPUB_15\",\"tuSo\":180,\"chiTietDonVi\":[{\"maDinhDanh\":\"H1\",\"tenDonVi\":\"Sở A\",\"giaTri\":null,\"tuSo\":null}]}]}}";
    var units = Pivot.Apply(new ConfigurableApiSource(tthc.Source).Parse(body), tthc.Source.Pivot);
    Check("pivot: total row + one row per unit", units.Count == 2 && units[0].UnitName == "Tổng" && units[1].UnitName == "Sở A" && units[1].Metrics["maDinhDanh"] == "H1");
    Check("pivot: derived column, skipped when a term is missing", units[0].Metrics["DungHan"] == "13" && !units[1].Metrics.ContainsKey("DungHan"));
    var mappedUnits = AutoFillEngine.ApplyMapping(units, tthc.Mapping);
    Check("pivot: mapped by unit name", mappedUnits[1].UnitName == "Sở A" && mappedUnits[1].KeyKind == "name" && mappedUnits[1].Metrics["Trong kỳ"] == "29");
    var junePeriod = PeriodInfo.TryParse("202606")!;
    tthc.Source.Url = "http://127.0.0.1:1/x"; tthc.Source.Auth = ApiAuthKind.None;
    var q = new ConfigurableApiSource(tthc.Source);
    try { await q.FetchRawAsync(DateTime.Now, junePeriod); } catch (HttpRequestException) { }
    Check("pivot preset: period bound to nam/ky", q.LastRequestSummary == "loaiThoiGian=thang; nam=2026; ky=6; chiTietDonVi=true");
}
{
    // Đăng nhập SSO: ứng dụng (127.0.0.1) chuyển sang máy chủ đăng nhập (localhost), gửi biểu mẫu, quay về nhận token.
    ApiTokenProvider.CachePath = Path.Combine(Path.GetTempPath(), "vsrauto-sso-test-" + Guid.NewGuid().ToString("N") + ".json");
    var aport = new Random().Next(30000, 39000); var iport = aport + 1;
    using var app = new HttpListener(); app.Prefixes.Add($"http://127.0.0.1:{aport}/"); app.Start();
    using var ids = new HttpListener(); ids.Prefixes.Add($"http://localhost:{iport}/"); ids.Start();
    var posts = new List<string>(); var captcha = false; string? sentAuth = null, sentTenant = null;
    async Task Serve(HttpListener l, Action<HttpListenerContext> handle)
    {
        while (l.IsListening) { HttpListenerContext c; try { c = await l.GetContextAsync(); } catch { return; } handle(c); c.Response.Close(); }
    }
    void Redirect(HttpListenerContext c, string to) { c.Response.StatusCode = 302; c.Response.Headers["Location"] = to; }
    void Html(HttpListenerContext c, string s) => c.Response.OutputStream.Write(Encoding.UTF8.GetBytes(s));
    _ = Serve(app, c =>
    {
        var u = c.Request.Url!;
        if (u.AbsolutePath == "/sso/in")
        {
            if (u.Query.Contains("code=abc")) Redirect(c, "/home?token=eyJh.eyJi.sig&refreshToken=r");
            else Redirect(c, $"http://localhost:{iport}/login");
        }
        else { sentAuth = c.Request.Headers["Authorization"]; sentTenant = c.Request.Headers["Tenant"]; Html(c, "{\"data\":{\"chiTieu\":[{\"maChiTieu\":\"VPUB_07\",\"giaTri\":1}]}}"); }
    });
    _ = Serve(ids, c =>
    {
        if (c.Request.HttpMethod == "POST")
        {
            var body = new StreamReader(c.Request.InputStream).ReadToEnd(); posts.Add(body);
            Redirect(c, body.Contains("password=dung") ? $"http://127.0.0.1:{aport}/sso/in?code=abc" : "/login?authFailure=true");
        }
        else Html(c, (captcha ? "<div class=\"g-recaptcha\"></div>" : "") + "<form action=\"/commonauth\" method=\"post\" id=\"loginForm\"><input type=\"hidden\" name=\"sessionDataKey\" value='k1'/></form>");
    });
    var scfg = new ApiSourceConfig { Url = $"http://127.0.0.1:{aport}/api", Method = ApiMethod.Get, Auth = ApiAuthKind.SsoLogin,
        TokenUrl = $"http://127.0.0.1:{aport}/sso/in", Username = "nguoidung", ProtectedSecret = SecretProtector.Protect("dung"), ArrayPath = "data.chiTieu" };
    await new ConfigurableApiSource(scfg).FetchAllRawRowsAsync(DateTime.Now);
    await new ConfigurableApiSource(scfg).FetchAllRawRowsAsync(DateTime.Now);
    Check("sso: logs in once, reuses the app token", posts.Count == 1 && posts[0] == "username=nguoidung&password=dung&sessionDataKey=k1" && sentAuth == "Bearer eyJh.eyJi.sig" && sentTenant == "root");
    async Task<string> Fail(string user, string pass)
    {
        try { await SsoLogin.GetTokenAsync(scfg.TokenUrl, user, pass, 10, default); return ""; } catch (Exception ex) { return ex.Message; }
    }
    Check("sso: wrong password sent once only", (await Fail("x", "sai")).Contains("sai tên đăng nhập") && posts.Count == 2);
    captcha = true;
    Check("sso: stops on CAPTCHA without sending the password", (await Fail("x", "dung")).Contains("CAPTCHA") && posts.Count == 2);
    app.Stop(); ids.Stop(); try { File.Delete(ApiTokenProvider.CachePath!); } catch { }
    ApiTokenProvider.CachePath = null;
}
{
    var r = new List<ApiUnitMetricRow> { new() { UnitName = "A", Metrics = new(StringComparer.OrdinalIgnoreCase) { ["x"] = "2", ["y"] = "3" } } };
    Pivot.Apply(r, new PivotConfig { Derived = { new KeyValue { Name = "z", Value = "x + y" } } });
    Check("derived field without pivot", r[0].Metrics["z"] == "5");
    var two = new List<ColumnHeaderInfo> { new() { HeaderName = "Quá hạn", FldCode = "C1" }, new() { HeaderName = "Quá hạn", FldCode = "C2" } };
    var ind = new IndicatorItem { IndId = "1", IndCode = "A", IndName = "A", IndType = "1", GroupId = "1" };
    var (cells, _) = new AutoFillEngine().BuildPreview(new() { new() { UnitName = "A", KeyKind = "name", Metrics = new() { ["Quá hạn"] = "1", ["Quá hạn#2"] = "9" } } }, new() { ind }, two);
    Check("duplicate column name picked by #2", cells.Count == 2 && cells[0].ColumnCode == "C1" && cells[1].ColumnCode == "C2");
}
{
    var bgStore = new TaskStore(Path.Combine(Path.GetTempPath(), "vsrauto-bg-" + Guid.NewGuid().ToString("N")));
    Check("background: by exe name or flag only", BackgroundRun.IsRequested(@"C:\x\VSRAuto-ChayNgam.exe", []) && BackgroundRun.IsRequested(@"C:\x\VSRAuto.exe", ["--chay-ngam"])
        && !BackgroundRun.IsRequested(@"C:\x\VSRAuto.exe", []) && !BackgroundRun.IsRequested(@"C:\x\VSRAuto-ChayNgam.exe", ["--list"]));
    using (bgStore.TryLock("ghi.lock"))
    {
        Check("lock: second holder refused", bgStore.TryLock("ghi.lock") == null);
        var busy = await new TaskRunner(bgStore).RunAsync(new AutoTask(), false);
        Check("run refused while another run writes", !busy.Success && busy.Summary.StartsWith("Đang có tác vụ khác"));
    }
    var bgCode = await BackgroundRun.RunAsync(bgStore);
    Check("background: no enabled task, logs and exits 0", bgCode.ExitCode == 0 && bgCode.Title == "Không có tác vụ nào đang bật" && File.ReadAllText(BackgroundRun.LogPath(bgStore, DateTime.Now)).Contains("Không có tác vụ nào đang bật"));
    bgStore.Save(new[] { new AutoTask { Name = "hẹn 8 giờ", Enabled = true, Schedule = { Kind = ScheduleKind.Daily, DailyTime = "08:00" } } });
    var early = await BackgroundRun.RunAsync(bgStore, DateTime.Today.AddHours(7.8));
    Check("background: runs only tasks that are due, silent otherwise", early.ExitCode == 0 && early.Title == "Chưa đến giờ chạy" && early.Tasks.Count == 0 && !early.ShowToast && bgStore.Load()[0].LastRunAt == null);
    var due = await BackgroundRun.RunAsync(bgStore, DateTime.Today.AddHours(8.1));
    Check("background: due task runs and is shown", due.Tasks.Count == 1 && due.ShowToast && bgStore.Load()[0].LastRunAt != null);
    Directory.Delete(bgStore.Directory, true);
}
{
    var oct = PeriodInfo.TryParse("202610", "2")!;
    Check("send date: end-5, spaces, start+2, plain", oct.Offset("{period_end}-5") == new DateTime(2026, 10, 26) && oct.Offset(" {period_end} - 5 ") == new DateTime(2026, 10, 26)
        && oct.Offset("{period_start}+2") == new DateTime(2026, 10, 3) && oct.Offset("{period_end}") == new DateTime(2026, 10, 31));
    Check("send date: invalid refused", oct.Offset("26/10") == null && oct.Offset("{today}-5") == null && oct.Offset("{period_end}-") == null && oct.Offset("") == null);
}
{
    var oct = PeriodInfo.TryParse("202610", "2")!;
    string X(string t) => TemplateVariables.Expand(t, new DateTime(2026, 12, 10), oct);
    Check("date math inside braces", X("{period_end-6:yyyy-MM-dd}") == "2026-10-25" && X("{period_end - 6}") == "25/10/2026" && X("{period_start+2}") == "03/10/2026" && X("{today-10:dd/MM}") == "30/11");
    Check("date math outside braces, whole value only", X("{period_end} - 6") == "25/10/2026" && X("{period_end:yyyy-MM-dd}-6") == "2026-10-25"
        && X("Tháng {period_start:MM} - 2026") == "Tháng 10 - 2026");
    Check("date math in JSON body", X("{ \"denNgay\": \"{period_end-6:yyyy-MM-dd}\" }") == "{ \"denNgay\": \"2026-10-25\" }");
    Check("send date accepts inside-brace form", oct.Offset("{period_end-6}") == new DateTime(2026, 10, 25));
}
{
    VSR.Models.ReportItem Rp(string id, string org = "A") => new() { TimeId = id, TimeName = id, ObjName = "BC", OrgName = org };
    var many = new List<VSR.Models.ReportItem> { Rp("202611"), Rp("202609"), Rp("202610") };
    Check("periods: latest only", TaskRunner.SelectPeriods(many, false).Reports.Select(r => r.TimeId).SequenceEqual(new[] { "202611" }));
    Check("periods: all, oldest first", TaskRunner.SelectPeriods(many, true).Reports.Select(r => r.TimeId).SequenceEqual(new[] { "202609", "202610", "202611" }));
    Check("periods: two reports in one period refused", TaskRunner.SelectPeriods(new() { Rp("202610"), Rp("202610", "B") }, true).Error.Length > 0);
    Check("periods: older duplicate ignored in latest mode", TaskRunner.SelectPeriods(new() { Rp("202609"), Rp("202609", "B"), Rp("202610") }, false).Error.Length == 0);
    var src = new ApiSourceConfig { Body = ApiBodyKind.Json, RawBody = "{ \"tuNgay\": \"{period_start:yyyy-MM-dd}\" }" };
    Check("depends on period: json body", TaskRunner.DependsOnPeriod(src));
    src.Body = ApiBodyKind.Form;
    Check("depends on period: unused json body ignored", !TaskRunner.DependsOnPeriod(src));
}
{
    Check("entering state detected", TaskRunner.IsEntering(new VSR.Models.ReportItem { Status = "7" }) && !TaskRunner.IsEntering(new VSR.Models.ReportItem { Status = "1" }));
}
{
    var cols = new List<VSR.Models.ColumnHeaderInfo> { new() { FldCode = "F1", AttrCode = "A1" } };
    var old = new VSR.Models.IndicatorItem { IndId = "7", IndName = "cũ", IsSubInd = true, ParentId = "1" };
    var fresh = new VSR.Models.IndicatorItem { IndId = "-1", IndName = "mới", IsSubInd = true, ParentId = "1", IsNewSubIndicator = true };
    fresh.SetColumnValue("F1", "5");
    var json = System.Text.Json.JsonDocument.Parse(PartialSave.BuildJson(new[] { fresh }, cols)).RootElement;
    Check("partial save sends only given rows", json.GetArrayLength() == 1 && json[0].GetProperty("IND_ID").GetString() == "-1" && json[0].GetProperty("TEMP_IND_ID").GetString() == "temp1" && json[0].GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString() == "5");
}
{
    // IOC hiển thị "1.527", API trả "1527": cùng một số, không được gửi lại.
    var numCols = new List<ColumnHeaderInfo> { new() { FldCode = "F1", Field = "F1", AttrCode = "A1", HeaderName = "Kỳ trước" } };
    var numRow = new IndicatorItem { IndId = "7", IndName = "Công an" };
    numRow.SetColumnValue("F1", "1.527");
    string StatusOf(string v) => new AutoFillEngine().BuildPreviewDetailed(new List<ApiUnitMetricRow> { new() { UnitName = "Công an", Metrics = { ["Kỳ trước"] = v } } },
        new List<IndicatorItem> { numRow }, numCols).Rows.Single().Status;
    Check("thousands separator is not a change", StatusOf("1527") == "Giữ nguyên" && StatusOf("1528") == "Cập nhật");
    string Sent(string v)
    {
        var r = new AutoFillEngine().BuildPreviewDetailed(new List<ApiUnitMetricRow> { new() { UnitName = "Công an", Metrics = { ["Kỳ trước"] = v } } },
            new List<IndicatorItem> { numRow }, numCols).Rows.Single();
        var sent = new IndicatorItem { IndId = "7" }; sent.SetColumnValue("F1", r.NewValue);
        return System.Text.Json.JsonDocument.Parse(PartialSave.BuildJson(new[] { sent }, numCols)).RootElement[0].GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString()!;
    }
    Check("API numbers are sent unchanged", Sent("1.567") == "1.567" && Sent("1567") == "1567" && Sent("-0.125") == "-0.125" && Sent("99.5") == "99.5");
}
{
    var tr = new ApiUnitMetricRow { Metrics = new(StringComparer.OrdinalIgnoreCase) { ["ma"] = "A1", ["ten"] = "Sở A", ["loai"] = "ho-so" } };
    var tcols = ApiTable.Columns(new TableConfig(), new[] { tr });
    var ratio = new ApiUnitMetricRow { Metrics = new(StringComparer.OrdinalIgnoreCase) { ["a"] = "1", ["b"] = "2", ["c"] = "8", ["z"] = "0" } };
    Pivot.Apply(new() { ratio }, new PivotConfig { Derived = { new() { Name = "r", Value = "a + b / c + z" }, new() { Name = "bad", Value = "a / z" } } });
    Check("derived ratio is a percentage, zero denominator blank", ratio.Metrics["r"] == "37.5" && !ratio.Metrics.ContainsKey("bad"));
    Check("table: every field shown by default", tcols.Count == 3 && tcols.All(c => c.Show) && ApiTable.Title(tcols[0]) == "ma");
    var kind = new TableColumn { Field = "loai", Title = "Đơn vị tính" };
    ApiTable.Rename(kind, "ho-so", "Hồ sơ");
    var conf = new TableConfig { Columns = { kind, new() { Field = "{ma} - {ten}" } } };
    conf = System.Text.Json.JsonSerializer.Deserialize<AutoTask>(System.Text.Json.JsonSerializer.Serialize(new AutoTask { Table = conf }))!.Table;
    tcols = ApiTable.Columns(conf, new[] { tr });
    Check("table: config kept, only chosen columns", tcols.Count == 2 && ApiTable.Title(tcols[0]) == "Đơn vị tính" && ApiTable.Fields(new[] { tr }).Count == 3);
    Check("table: value renamed, template joined", ApiTable.Display(tcols[0], ApiTable.Raw(tcols[0], tr)) == "Hồ sơ" && ApiTable.Raw(tcols[1], tr) == "A1 - Sở A");
    ApiTable.Rename(tcols[0], "ho-so", "");
    Check("table: empty name restores original", ApiTable.Display(tcols[0], "ho-so") == "ho-so");
}
{
    var day = new DateTime(2026, 12, 11); var dec = PeriodInfo.TryParse("202612")!;
    var src = new ApiSourceConfig
    {
        Url = "https://x.vn/api", Method = ApiMethod.Post, Body = ApiBodyKind.Json, Auth = ApiAuthKind.BearerLogin, TokenUrl = "https://x.vn/tokens", Username = "realuser",
        ProtectedSecret = SecretProtector.Protect("realpass"), ProtectedSecurityCode = SecretProtector.Protect("realcode"),
        RawBody = "{\n \"tuNgay\": \"{period_start:yyyy-MM-dd}\", \"ten\": \"O'Neil\", \"password\": \"realpass\" }",
        Headers = { new() { Name = "Cookie", Value = "realcookie" } }, QueryParams = { new() { Name = "access_token", Value = "realtoken" }, new() { Name = "q", Value = "a b" } }
    };
    var steps = await CurlExporter.ExportAsync(src, day, dec);
    var text = string.Join("\n", steps.Select(x => x.Command));
    Check("curl export: token step then call", steps.Count == 2 && steps[0].Command.Contains("https://x.vn/tokens") && steps[1].Command.Contains("Bearer TOKEN"));
    Check("curl export: no real credentials", !text.Contains("real"));
    var again = CurlImporter.Parse(steps[1].Command).Source;
    Check("curl export: can be imported again", again.Url == "https://x.vn/api" && again.Method == ApiMethod.Post && again.Body == ApiBodyKind.Json
        && again.RawBody.Contains("\"tuNgay\": \"2026-12-01\"") && again.RawBody.Contains("O'Neil") && again.QueryParams.Any(p => p.Name == "q" && p.Value == "a b"));
    var ps = await CurlExporter.ExportAsync(src, day, dec, powerShell: true);
    Check("curl export: PowerShell pipes JSON", ps[0].Command.StartsWith("'{\"userName\"") && ps[0].Command.Contains("| curl.exe") && ps[1].Command.Contains("O''Neil") && !ps[1].Command.Contains("real"));
    var form = new ApiSourceConfig { Url = "https://x.vn/f", Auth = ApiAuthKind.Basic, Username = "realuser", ProtectedSecret = SecretProtector.Protect("realpass"),
        Parameters = { new() { Name = "tu", Value = "01/07/2026" }, new() { Name = "pwd", Value = "realpass" } } };
    var one = (await CurlExporter.ExportAsync(form, day, dec)).Single().Command;
    Check("curl export: form and basic", !one.Contains("real") && one.Contains("-u 'TEN_DANG_NHAP:MAT_KHAU'") && CurlImporter.Parse(one).Source.Parameters.Any(p => p.Name == "tu" && p.Value == "01/07/2026"));
}
Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED");
return fails == 0 ? 0 : 1;
