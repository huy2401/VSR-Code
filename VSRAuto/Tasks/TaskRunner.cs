using System.Text.Json;
using System.IO;
using System.Text;
using VSR.Models;
using VSR.Services;
using VSRAuto.ApiSources;
using VSRAuto.Engine;

namespace VSRAuto.Tasks;

public sealed record RunResult(bool Success, string Summary, List<string> Log);

/// <summary>Chạy một tác vụ: đăng nhập IOC → chọn báo cáo → gọi API → ánh xạ → lưu → (trình lãnh đạo → gửi).</summary>
public sealed class TaskRunner
{
    private readonly AuthService _auth = new();
    private readonly ReportCatalogService _catalog = new();
    private readonly IndicatorReadService _reader = new();
    private readonly IndicatorWriteService _writer = new();
    private readonly ReportWorkflowService _workflow = new();
    private readonly AutoFillEngine _engine = new();
    private readonly TaskStore _store;
    public TaskRunner(TaskStore store) => _store = store;

    /// <summary>Được gọi khi IOC yêu cầu đổi mật khẩu. Trả về mật khẩu mới sau khi đã đổi thành công, hoặc null nếu hủy. Để null khi chạy nền.</summary>
    public Func<PasswordChangeChallenge, Task<string?>>? PasswordChangeHandler { get; set; }

    public static string? FindSavedPassword(string username)
    {
        var paths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Account.json"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VNPT", "saved_account.json")
        };
        foreach (var path in paths.Where(File.Exists))
        {
            try
            {
                var acc = CredentialFileCodec.Deserialize(File.ReadAllText(path)).Accounts
                    .FirstOrDefault(a => a.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
                if (acc != null) return acc.Password;
            }
            catch { }
        }
        return null;
    }

    /// <param name="dryRun">true: chỉ xem trước, không ghi/trình/gửi.</param>
    public async Task<RunResult> RunAsync(AutoTask task, bool dryRun, DateTime? now = null, CancellationToken ct = default)
    {
        var log = new List<string>();
        var at = now ?? DateTime.Now;
        void L(string m) => log.Add($"[{DateTime.Now:HH:mm:ss}] {m}");
        RunResult Finish(bool ok, string summary)
        {
            if (log.Count == 0 || !log[^1].EndsWith(summary, StringComparison.Ordinal)) L(summary);
            if (!dryRun) _store.RecordRun(task.Id, DateTime.Now, ok, summary);
            return new RunResult(ok, summary, log);
        }
        // Bản chạy ngầm và bản có giao diện không được cùng ghi lên IOC một lúc.
        using var writeLock = dryRun ? null : _store.TryLock("ghi.lock");
        if (!dryRun && writeLock == null)
        {
            L("Đang có tác vụ khác chạy (VSRAuto hoặc bản chạy ngầm). Bỏ qua lần này.");
            return new RunResult(false, "Đang có tác vụ khác chạy, chưa thực hiện.", log);
        }
        try
        {
            var (session, reports, resolveError) = await ResolveAsync(task);
            if (session == null || reports.Count == 0) return Finish(false, resolveError);
            // Nhiều kỳ mà API không nhận ngày của kỳ thì mọi kỳ sẽ bị điền cùng một bộ số → không cho chạy.
            if (reports.Count > 1 && !DependsOnPeriod(task.Source))
                return Finish(false, $"Có {reports.Count} kỳ cần nhập nhưng nguồn API không dùng ngày của kỳ ({{period_start}}, {{period_end}}…), các kỳ sẽ bị điền cùng một số liệu. Chưa ghi gì.");
            if (reports.Count == 1)
            {
                var one = await RunReportAsync(task, session, reports[0], dryRun, at, L, ct);
                return Finish(one.Ok, one.Summary);
            }
            L($"Điền {reports.Count} kỳ, từ cũ đến mới.");
            var failed = new List<string>();
            foreach (var item in reports)
            {
                ct.ThrowIfCancellationRequested();
                var (ok, summary) = await RunReportAsync(task, session, item, dryRun, at, L, ct);
                L($"{item.TimeName}: {summary}");
                if (!ok) failed.Add($"{item.TimeName}: {summary}");
            }
            return Finish(failed.Count == 0, failed.Count == 0 ? $"Xong {reports.Count} kỳ." : $"{failed.Count}/{reports.Count} kỳ lỗi. {failed[0]}");
        }
        catch (Exception ex) { return Finish(false, "Lỗi: " + ex.Message); }
    }

    /// <summary>Gửi trạng thái sau khi lưu rồi đọc lại để chắc IOC đã nhận. Trả về rỗng nếu ổn.</summary>
    private async Task<string> MarkEnteringAsync(AuthSession session, ReportItem report)
    {
        var sent = await _workflow.MarkEnteringAsync(session, report);
        if (!sent.Success) return "Gửi trạng thái 'Đang nhập liệu, tổng hợp' thất bại: " + sent.Message;
        var (reports, error) = await _catalog.GetReportsForTabAsync(session, 0);
        var after = reports.FirstOrDefault(r => r.InputGrantId == report.InputGrantId);
        if (after == null) return $"Đã gửi trạng thái nhưng không đọc lại được báo cáo, hãy kiểm tra trên web. {error}";
        return IsEntering(after) ? "" : $"IOC chưa nhận trạng thái 'Đang nhập liệu, tổng hợp' (hiện là '{after.DisplayStatusName}').";
    }

    public static bool IsEntering(ReportItem report) => report.DisplayStatusName.StartsWith("Đang nhập", StringComparison.Ordinal);

    /// <summary>true khi dữ liệu API phụ thuộc kỳ báo cáo (biến {period_…} hoặc tab "Kỳ báo cáo").</summary>
    public static bool DependsOnPeriod(ApiSourceConfig c) =>
        c.PeriodBindings.Count > 0
        || new[] { c.Url, c.Body == ApiBodyKind.Json ? c.RawBody : "", c.RowFilter }
            .Concat(c.QueryParams.Concat(c.Parameters).Concat(c.Headers).Where(p => p.Enabled).Select(p => p.Value))
            .Any(v => v.Contains("{period_", StringComparison.Ordinal));

    private async Task<(bool Ok, string Summary)> RunReportAsync(AutoTask task, AuthSession session, ReportItem report, bool dryRun, DateTime at, Action<string> L, CancellationToken ct)
    {
        (bool Ok, string Summary) Done(bool ok, string summary)
        {
            L(summary);
            return (ok, summary);
        }
        try
        {
            L($"Báo cáo đích: {report.ObjName} — {report.TimeName}");

            var schema = await _reader.GetReportIndicatorsAsync(session, report);
            if (!string.IsNullOrWhiteSpace(schema.ErrorMessage)) return Done(false, "Tải cấu trúc lỗi: " + schema.ErrorMessage);

            var period = PeriodInfo.FromReport(report);
            // Ngày trình/gửi: tính trước khi ghi, viết sai thì dừng luôn để không gửi nhầm ngày.
            DateTime? sendFrom = null;
            if (task.Action != AutoAction.SaveOnly && !string.IsNullOrWhiteSpace(task.SendDate))
            {
                sendFrom = period?.Offset(task.SendDate);
                if (sendFrom == null) return Done(false, $"Ngày trình/gửi '{task.SendDate}' không dùng được (viết dạng {{period_end}}-5, và báo cáo phải xác định được kỳ). Chưa ghi gì.");
            }
            var source = new ConfigurableApiSource(task.Source);
            var data = await source.FetchAsync(at, period, ct);
            var truncatedNote = source.LastTruncated ? $"Chỉ lấy {task.Source.Paging.MaxRecords} bản ghi đầu theo cấu hình (chế độ thử) — số liệu chưa đầy đủ." : null;
            var mapped = AutoFillEngine.ApplyMapping(data, task.Mapping);
            // Phương án 2: mọi dòng API là chỉ tiêu con của một chỉ tiêu cha → chỉ khớp trong các con của chỉ tiêu cha đó.
            IndicatorItem? parent = null;
            if (task.DynamicRows.Enabled)
            {
                var (p, parentError) = AutoFillEngine.FindDynamicParent(schema.Indicators, task.DynamicRows);
                if (p == null) return Done(false, "Không thể thêm chỉ tiêu động: " + parentError);
                parent = p;
            }
            List<IndicatorItem> Candidates() => parent == null ? schema.Indicators
                : schema.Indicators.Where(i => i.IsSubInd && i.ParentId == parent.IndId).ToList();
            var rowMaps = parent == null ? task.Mapping.RowMaps : null;
            // Cùng một khóa (mã/tên) ở nhiều dòng API: giữ dòng xuất hiện đầu tiên, loại các dòng sau.
            var (deduped, dropped) = DropDuplicateKeys(mapped);
            mapped = deduped;
            // Chốt an toàn: số chỉ tiêu con trên báo cáo nhiều hơn hẳn số dòng API → báo cáo có thể đang bị nhân đôi dòng.
            // Lưu lúc này sẽ gửi cả bảng phình to (dễ quá thời gian của IOC) nên dừng, không ghi gì.
            if (parent != null)
            {
                var existingChildren = schema.Indicators.Count(i => i.IsSubInd && i.ParentId == parent.IndId);
                if (existingChildren > mapped.Count * 1.2 + 20)
                    return Done(false, $"Báo cáo đang có {existingChildren} chỉ tiêu con dưới '{parent.IndName}', nhiều hơn hẳn {mapped.Count} dòng API — có thể bị trùng dòng. Dừng, chưa ghi gì. Cần dọn dòng trùng trước khi chạy lại.");
            }
            string? dupWarning = null;
            var overflow = AutoFillEngine.FindSplitOverflow(mapped, task.Mapping.Fields);
            var overflowWarning = overflow.Count > 0
                ? $"{overflow.Count} nội dung dài hơn số cột đã chia, phần dư không được ghi. Ví dụ: {string.Join("; ", overflow.Take(2))}."
                : null;
            // Chia lô khi phải thêm nhiều chỉ tiêu mới: mỗi lô thêm tối đa 1000 dòng rồi lưu và tải lại.
            // Một lần lưu quá lớn (vài nghìn dòng mới) dễ vượt giới hạn ~5 phút của IOC và bị cắt kết nối.
            // Lô bị cắt vẫn có thể đã lưu trên máy chủ; lần chạy sau khớp theo mã nên không thêm trùng.
            var batch = 1000;
            var limit = task.DynamicRows.MaxNewPerRun <= 0 ? int.MaxValue : task.DynamicRows.MaxNewPerRun; // 0 = không giới hạn
            var addedNames = new List<string>();
            var totalEdited = 0;
            List<string> warnings;
            for (var batchNo = 1; ; batchNo++)
            {
                var snapshot = PartialSave.Snapshot(schema.Indicators, schema.Headers);
                var (rows, warns, unmatched) = _engine.BuildPreviewDetailed(mapped, Candidates(), schema.Headers, rowMaps);
                warnings = warns;
                var more = false; var pending = 0; var thisAdded = 0;
                if (parent != null && unmatched.Count > 0)
                {
                    var toAdd = unmatched.Select(u => (Api: u, Name: AutoFillEngine.DynamicName(u, task.DynamicRows)))
                        .Where(x => x.Name.Length > 0)
                        .GroupBy(x => AutoFillEngine.NormalizeKey(x.Api.KeyKind == "code" ? x.Api.UnitName : x.Name)).Select(g => g.First()).ToList();
                    // IOC luôn nối dòng mới vào CUỐI nhóm theo thứ tự trong gói lưu, không đổi được chỗ dòng đã có
                    // (đã thử: không theo STT, mã hay IND_ID). API trả mới nhất trước → thêm từ cũ nhất đến mới nhất
                    // để báo cáo luôn là "cũ ở trên, mới ở dưới", kể cả khi chia lô và ở các lần chạy sau.
                    toAdd.Reverse();
                    if (batchNo == 1 && toAdd.Count > limit)
                        return Done(false, $"Cần thêm {toAdd.Count} chỉ tiêu mới, vượt giới hạn {limit} mỗi lần chạy. Không ghi gì; kiểm tra API/khớp tên hoặc tăng giới hạn.");
                    // Chia lô khi chạy thật: mỗi lô thêm tối đa BatchSize chỉ tiêu rồi lưu, tải lại cấu trúc để lô sau nhận đúng IND_ID do IOC cấp.
                    var take = batch > 0 && !dryRun && toAdd.Count > batch ? toAdd.Take(batch).ToList() : toAdd;
                    more = take.Count < toAdd.Count; pending = toAdd.Count - take.Count;
                    // Nối vào cuối nhóm, đúng như IOC sẽ hiển thị sau khi lưu. Thêm cả lô một lần để không dò lại danh sách cho từng dòng.
                    var usedCodes = schema.Indicators.Select(i => AutoFillEngine.NormalizeKey(i.IndCode)).ToHashSet();
                    var created = SubIndicatorFactory.AddSubIndicators(schema.Indicators, parent!, report, session, take.Select(x => x.Name).ToList());
                    if (created.Count != take.Count) return Done(false, "Không thêm được chỉ tiêu con dưới: " + parent!.IndName);
                    for (var k = 0; k < take.Count; k++)
                    {
                        AutoFillEngine.ApplySubIndicatorDefaults(created[k], take[k].Api, schema.Indicators, isNew: true, usedCodes);
                        addedNames.Add(take[k].Name); thisAdded++;
                    }
                    (rows, warns, unmatched) = _engine.BuildPreviewDetailed(mapped, Candidates(), schema.Headers, rowMaps);
                    warnings = warns;
                    if (more) warnings.RemoveAll(w => w.StartsWith("Không khớp", StringComparison.Ordinal));
                }
                // Thông số mặc định (tên/đơn vị/STT) của chỉ tiêu con đã có — chỉ dưới chỉ tiêu cha cho phép thêm dòng.
                var defaultsUpdated = _engine.LastMatches.Where(m => m.Ind.IsSubInd && !m.Ind.IsNewSubIndicator)
                    .Count(m => AutoFillEngine.ApplySubIndicatorDefaults(m.Ind, m.Api, schema.Indicators, isNew: false));
                if (!more && truncatedNote != null) warnings.Add(truncatedNote);
                if (!more && dupWarning != null) warnings.Add(dupWarning);
                if (!more && overflowWarning != null) warnings.Add(overflowWarning);
                if (!more && warnings.Count > 0) L($"Có {warnings.Count} cảnh báo.");
                var changes = rows.Where(r => r.Status == "Cập nhật").ToList();
                if (dryRun)
                {
                    var editRows = changes.Where(c => c.Target is { IsNewSubIndicator: false }).Select(c => c.Target).Distinct().Count();
                    var batches = batch > 0 ? $" (khi chạy thật sẽ chia thành {Math.Max(1, (addedNames.Count + batch - 1) / batch)} lô × {batch})" : "";
                    return Done(true, $"[Chạy thử] Sẽ thêm {addedNames.Count} dòng, sửa {editRows} dòng{batches}. Chưa ghi gì.");
                }

                if (changes.Count > 0 || thisAdded > 0 || defaultsUpdated > 0)
                {
                    _engine.ApplyPreviewToIndicators(changes, schema.Indicators);
                    IndicatorFormulaEngine.ApplyColumnFormulas(schema.Indicators, schema.Headers);
                    if (task.TruncateLongText)
                    {
                        var cut = TruncateLongValues(schema.Indicators, schema.Headers);
                        if (cut.Count > 0) L($"Đã cắt bớt {cut.Count} ô quá dài.");
                    }
                    var invalid = ValidateBeforeSave(schema.Indicators, schema.Headers);
                    if (invalid != null) return Done(false, (batchNo > 1 ? $"Dừng ở lô {batchNo} (đã lưu {addedNames.Count - thisAdded} chỉ tiêu ở các lô trước). " : "") + "Không lưu: " + invalid);
                    // Chỉ gửi các dòng thay đổi kèm chỉ tiêu cha (FNC003_P221), tối đa 1000 dòng mỗi lần gửi.
                    IndicatorFormulaEngine.RecalculateParentSums(schema.Indicators, schema.Headers);
                    IndicatorFormulaEngine.ApplyColumnFormulas(schema.Indicators, schema.Headers);
                    var dirty = PartialSave.ChangedRows(schema.Indicators, schema.Headers, snapshot);
                    var chunks = PartialSave.Chunks(schema.Indicators, dirty, batch);
                    var newRows = dirty.Count(d => d.IsNewSubIndicator);
                    if (dirty.Count > 0) L($"Gửi IOC: thêm {newRows} dòng, sửa {dirty.Count - newRows} dòng.");
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (var c = 0; c < chunks.Count; c++)
                    {
                        var save = await PartialSave.SaveRowsAsync(session, report, chunks[c], schema.Headers);
                        if (!save.Success) return Done(false, (batchNo > 1 || c > 0 ? "Dừng giữa chừng (một phần đã lưu). " : "") + "Lưu thất bại: " + save.Message);
                    }
                    if (dirty.Count > 0)
                    {
                        L($"IOC phản hồi sau {watch.Elapsed.TotalSeconds:0.0} giây.");
                        var check = await _reader.GetReportIndicatorsAsync(session, report);
                        if (!string.IsNullOrWhiteSpace(check.ErrorMessage))
                            return Done(false, $"Đã gửi {dirty.Count} dòng nhưng đọc lại để kiểm tra lỗi: " + check.ErrorMessage);
                        var bad = PartialSave.Unsaved(dirty, check.Indicators, schema.Headers);
                        if (bad.Count > 0)
                            return Done(false, $"Đã gửi {dirty.Count} dòng nhưng đọc lại thấy {bad.Count} dòng chưa khớp: {string.Join("; ", bad.Take(3))}. Không trình/gửi.");
                        totalEdited += dirty.Count - newRows;
                    }
                }
                if (!more) break;
                schema = await _reader.GetReportIndicatorsAsync(session, report);
                if (!string.IsNullOrWhiteSpace(schema.ErrorMessage))
                    return Done(false, $"Đã lưu {addedNames.Count} chỉ tiêu nhưng tải lại cấu trúc để làm lô tiếp theo lỗi: " + schema.ErrorMessage);
                // Danh sách chỉ tiêu vừa tải lại là các đối tượng mới: phải tìm lại chỉ tiêu cha trong danh sách này.
                var (reParent, reParentError) = AutoFillEngine.FindDynamicParent(schema.Indicators, task.DynamicRows);
                if (reParent == null) return Done(false, $"Đã lưu {addedNames.Count} chỉ tiêu nhưng không tìm lại được chỉ tiêu cha để làm lô tiếp theo: " + reParentError);
                parent = reParent;
            }

            // Lần lưu nào cũng gửi trạng thái, kể cả khi số liệu không đổi: không gửi thì IOC không cập nhật updatedate.
            var stateError = await MarkEnteringAsync(session, report);
            if (stateError.Length > 0) return Done(false, "Đã lưu. " + stateError);
            L("Đã gửi trạng thái 'Đang nhập liệu, tổng hợp'.");
            var counts = $"thêm {addedNames.Count} dòng, sửa {totalEdited} dòng";
            if (task.Action == AutoAction.SaveOnly) return Done(true, $"Hoàn thành: {counts}.");
            if (at.Date < sendFrom) return Done(true, $"Hoàn thành: {counts}. Chưa trình/gửi: đợi đến {sendFrom:dd/MM/yyyy}.");
            if (warnings.Count > 0 && !task.AllowPartialMatch)
                return Done(false, $"Đã lưu ({counts}) nhưng còn {warnings.Count} cảnh báo nên KHÔNG trình/gửi, ví dụ: {warnings[0]} Kiểm tra lại hoặc bật 'cho phép khớp một phần'.");

            var submit = await _workflow.SubmitReportToLeaderAsync(session, report, "");
            if (!submit.Success) return Done(false, "Đã lưu nhưng trình lãnh đạo thất bại: " + submit.Message);
            if (task.Action == AutoAction.SaveAndSubmit) return Done(true, $"Hoàn thành: {counts}, đã trình lãnh đạo.");

            var send = await _workflow.SendReportsAsync(session, new List<ReportItem> { report });
            if (!send.Success) return Done(false, "Đã trình nhưng gửi báo cáo thất bại: " + send.Message);
            return Done(true, $"Hoàn thành: {counts}, đã trình và gửi báo cáo.");
        }
        catch (Exception ex) { return Done(false, "Lỗi: " + ex.Message); }
    }

    /// <summary>Cắt các ô chuỗi (đang sửa) dài hơn độ dài tối đa của cột, thêm "…". Trả về mô tả các ô đã cắt.</summary>
    public static List<string> TruncateLongValues(List<IndicatorItem> indicators, List<ColumnHeaderInfo> headers)
    {
        var cut = new List<string>();
        foreach (var i in indicators.Where(i => i.IsEditable))
            foreach (var h in headers.Where(h => h.IsStringColumn && i.IsCellEditable(h.FldCode)))
            {
                var v = i.GetColumnValue(h.FldCode) ?? "";
                var max = h.MaxLength > 0 ? h.MaxLength : 1000;
                if (v.Length <= max) continue;
                // Ngắt ở dấu cách/dấu câu như khi chia cột, để không cắt đôi chữ; chừa 1 ký tự cho "…".
                var head = AutoFillEngine.SplitText(v, Math.Max(1, max - 1))[0];
                i.SetColumnValue(h.FldCode, head.TrimEnd() + "…");
                cut.Add($"{i.IndName} – {h.HeaderName}: {v.Length}→{max}");
            }
        return cut;
    }

    /// <summary>Kiểm tra giống VSR trước khi lưu: chuỗi vượt độ dài tối đa của cột, ký tự '$' (IOC dùng làm dấu phân cách tham số).</summary>
    /// <summary>
    /// Kiểm tra IOC xếp thứ tự chỉ tiêu con theo gì (thứ tự gửi, STT, mã hay thứ tự tạo). Chỉ chạy khi chỉ tiêu cha đang trống;
    /// tạo các dòng thử tên "TEST_THUTU_*", lưu, đọc lại, rồi xóa hết các dòng thử.
    /// </summary>
    public async Task<List<string>> OrderTestAsync(AutoTask task, CancellationToken ct = default)
    {
        var log = new List<string>();
        void L(string m) { log.Add($"[{DateTime.Now:HH:mm:ss}] {m}"); Console.WriteLine(log[^1]); }
        var (session, reports, err) = await ResolveAsync(task);
        var report = reports.LastOrDefault();
        if (session == null || report == null) { L("Lỗi: " + err); return log; }
        L($"Báo cáo: {report.ObjName} — {report.TimeName}");

        async Task<(OrderSchema? Schema, IndicatorItem? Parent)> Load()
        {
            var sc = await _reader.GetReportIndicatorsAsync(session, report);
            if (!string.IsNullOrWhiteSpace(sc.ErrorMessage)) { L("Tải cấu trúc lỗi: " + sc.ErrorMessage); return (null, null); }
            var (p, e) = AutoFillEngine.FindDynamicParent(sc.Indicators, task.DynamicRows);
            if (p == null) L("Không tìm thấy chỉ tiêu cha: " + e);
            return (new OrderSchema(sc.Indicators, sc.Headers, sc.AttrId, sc.TopIndId), p);
        }
        List<IndicatorItem> Kids(OrderSchema sc, IndicatorItem p) => sc.Indicators.Where(i => i.IsSubInd && i.ParentId == p.IndId).ToList();
        void Show(string title, List<IndicatorItem> kids)
        {
            L(title);
            foreach (var k in kids) L($"   {k.IndName,-14} IND_ID={k.IndId,-10} STT={k.SttDisplay,-4} MÃ={k.IndCode}");
        }
        async Task<bool> Save(OrderSchema sc, string what)
        {
            var r = await _writer.SaveReportDataAsync(session, report, sc.Indicators, sc.Headers, sc.TopIndId, sc.AttrId);
            L($"Lưu ({what}): {(r.Success ? "OK" : "LỖI " + r.Message)}");
            return r.Success;
        }
        IndicatorItem Add(OrderSchema sc, IndicatorItem parent, IndicatorItem? after, string name, string code, string stt)
        {
            var it = after == null
                ? SubIndicatorFactory.AddSubIndicator(sc.Indicators, parent, report, session, name, insertFirst: true)!
                : SubIndicatorFactory.AddSubIndicator(sc.Indicators, after, report, session, name)!;
            it.IndCode = code; it.SttDisplay = stt;
            return it;
        }

        var (schema, parent) = await Load();
        if (schema == null || parent == null) return log;
        if (Kids(schema, parent).Count > 0) { L($"Dừng: '{parent.IndName}' đang có {Kids(schema, parent).Count} chỉ tiêu con. Phép thử chỉ chạy khi nhóm trống để không đụng dữ liệu thật."); return log; }
        try
        {
            // Bước 1: gửi B, C, A. STT: B=3, C=1, A=2. Mã: TT_B, TT_C, TT_A.
            // Thứ tự gửi/thứ tự tạo = B,C,A; theo STT = C,A,B; theo mã = A,B,C.
            var b = Add(schema, parent, null, "TEST_THUTU_B", "TT_B", "3");
            var c = Add(schema, parent, b, "TEST_THUTU_C", "TT_C", "1");
            Add(schema, parent, c, "TEST_THUTU_A", "TT_A", "2");
            if (!await Save(schema, "bước 1: gửi B, C, A")) return log;
            (schema, parent) = await Load(); if (schema == null || parent == null) return log;
            Show("Bước 1 — IOC trả về (gửi B,C,A | STT→C,A,B | mã→A,B,C):", Kids(schema, parent));

            // Bước 2: thêm D ở ĐẦU gói, STT=9 (lớn nhất), mã TT_Z (cuối theo mã).
            Add(schema, parent, null, "TEST_THUTU_D", "TT_Z", "9");
            if (!await Save(schema, "bước 2: thêm D ở đầu gói, STT 9, mã TT_Z")) return log;
            (schema, parent) = await Load(); if (schema == null || parent == null) return log;
            Show("Bước 2 — D lên đầu: theo thứ tự gửi | D xuống cuối: theo thứ tự tạo, STT hoặc mã:", Kids(schema, parent));

            // Bước 3: đảo ngược thứ tự các dòng đã có trong gói, không đổi STT/mã.
            var kids = Kids(schema, parent);
            var idx = kids.Select(k => schema.Indicators.IndexOf(k)).ToList();
            if (idx.Count > 0 && idx.Max() - idx.Min() + 1 == idx.Count)
            {
                var start = idx.Min(); kids.Reverse();
                for (var k = 0; k < kids.Count; k++) { schema.Indicators[start + k] = kids[k]; kids[k].IsModified = true; }
                if (!await Save(schema, "bước 3: gửi các dòng đã có theo thứ tự ngược")) return log;
                (schema, parent) = await Load(); if (schema == null || parent == null) return log;
                Show("Bước 3 — nếu đảo theo: dòng đã có cũng theo thứ tự gửi; nếu giữ nguyên: dòng đã có giữ chỗ:", Kids(schema, parent));
            }
        }
        finally
        {
            var (sc, p) = await Load();
            if (sc != null && p != null)
            {
                var tests = Kids(sc, p).Where(k => k.IndName.StartsWith("TEST_THUTU_", StringComparison.Ordinal)).ToList();
                foreach (var t in tests)
                {
                    var (ok, msg) = await _writer.DeleteIndicatorAsync(session, report, t.IndId);
                    if (!ok) L($"Không xóa được {t.IndName} (IND_ID {t.IndId}): {msg}");
                }
                var (sc2, p2) = await Load();
                var left = sc2 != null && p2 != null ? Kids(sc2, p2).Count(k => k.IndName.StartsWith("TEST_THUTU_", StringComparison.Ordinal)) : -1;
                L(left == 0 ? $"Đã xóa {tests.Count} dòng thử, nhóm trống trở lại." : $"Còn {left} dòng thử chưa xóa — xóa tay các dòng TEST_THUTU_* trên IOC.");
            }
        }
        return log;
    }

    /// <summary>Giữ dòng đầu tiên của mỗi khóa (mã/tên dòng), loại các dòng sau; dòng không có khóa giữ nguyên.</summary>
    public static (List<ApiUnitMetricRow> Kept, List<ApiUnitMetricRow> Dropped) DropDuplicateKeys(List<ApiUnitMetricRow> rows)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<ApiUnitMetricRow>(); var dropped = new List<ApiUnitMetricRow>();
        foreach (var r in rows)
        {
            var key = AutoFillEngine.NormalizeKey(r.UnitName);
            if (key.Length == 0 || seen.Add(key)) kept.Add(r); else dropped.Add(r);
        }
        return (kept, dropped);
    }

    /// <summary>Chọn giữ giá trị mới (từ API) cho mọi ô đang xung đột; trả về mô tả từng ô (máy chủ → mới).</summary>
    public static List<string> KeepApiValuesOnConflicts(IEnumerable<IndicatorItem> indicators, IReadOnlyList<ColumnHeaderInfo> headers)
    {
        var list = new List<string>();
        foreach (var ind in indicators)
            foreach (var col in headers)
            {
                if (!ind.HasConflict(col.FldCode)) continue;
                list.Add($"{ind.IndName} / {col.HeaderName}: '{ind.GetConflictingServerValue(col.FldCode)}' → '{ind.GetColumnValue(col.FldCode)}'");
                ind.ResolveConflictKeepingLocal(col.FldCode);
            }
        return list;
    }

    public static string? ValidateBeforeSave(List<IndicatorItem> indicators, List<ColumnHeaderInfo> headers)
    {
        var tooLong = indicators.Where(i => i.IsEditable)
            .SelectMany(i => headers.Where(h => h.IsStringColumn && i.IsCellEditable(h.FldCode))
                .Select(h => (Ind: i, Col: h, Val: i.GetColumnValue(h.FldCode) ?? "")))
            .Where(x => x.Val.Length > (x.Col.MaxLength > 0 ? x.Col.MaxLength : 1000)).Take(3).ToList();
        if (tooLong.Count > 0)
            return "dữ liệu chuỗi vượt số ký tự tối đa của cột (" + string.Join("; ", tooLong.Select(x => $"{x.Ind.IndName} – {x.Col.HeaderName}: {x.Val.Length}/{x.Col.MaxLength}")) + "). Tăng độ dài cột trong thiết kế báo cáo hoặc bỏ ánh xạ trường này.";
        var dollar = indicators.Where(i => i.IsModified || i.IsNewSubIndicator)
            .Where(i => (i.IndName + i.IndCode + i.IndUnit).Contains('$') || headers.Any(h => (i.GetColumnValue(h.FldCode) ?? "").Contains('$')))
            .Take(3).Select(i => i.IndName).ToList();
        if (dollar.Count > 0)
            return "dữ liệu có ký tự '$' mà IOC không nhận khi lưu: " + string.Join("; ", dollar);
        return null;
    }

    private string? ResolvePassword(AutoTask task)
    {
        if (!string.IsNullOrEmpty(task.Target.ProtectedPassword))
            return SecretProtector.Unprotect(task.Target.ProtectedPassword);
        return FindSavedPassword(task.Target.IocUsername);
    }

    private async Task<(AuthSession? Session, string Error)> LoginAsync(AutoTask task)
    {
        var password = ResolvePassword(task);
        if (string.IsNullOrEmpty(password)) return (null, $"Chưa có mật khẩu IOC cho tài khoản '{task.Target.IocUsername}'. Nhập mật khẩu ở tab Chung.");
        var (session, error, challenge) = await _auth.LoginWithChallengeAsync(task.Target.IocUsername, password);
        if (challenge != null)
        {
            if (PasswordChangeHandler == null)
                return (null, "IOC yêu cầu đổi mật khẩu. Mở VSR Auto và chạy thử một lần để đổi mật khẩu.");
            var newPassword = await PasswordChangeHandler(challenge);
            if (string.IsNullOrEmpty(newPassword)) return (null, "Đã hủy đổi mật khẩu IOC.");
            task.Target.ProtectedPassword = SecretProtector.Protect(newPassword);
            _store.UpdateIocPassword(task.Id, newPassword);
            (session, error, challenge) = await _auth.LoginWithChallengeAsync(task.Target.IocUsername, newPassword);
            if (challenge != null) return (null, "IOC vẫn yêu cầu đổi mật khẩu.");
        }
        return session?.IsAuthenticated == true ? (session, "") : (null, "Đăng nhập IOC thất bại: " + error);
    }

    /// <summary>Danh sách báo cáo cần nhập (mã — tên) để chọn mã báo cáo.</summary>
    public async Task<(List<string> Items, string Error)> LoadReportListAsync(AutoTask task)
    {
        var (session, err) = await LoginAsync(task);
        if (session == null) return (new(), err);
        var (reports, error) = await _catalog.GetReportsForTabAsync(session, 0);
        var named = reports.Where(r => !r.IsGroupHeader && !string.IsNullOrWhiteSpace(r.ObjName)).ToList();
        var items = named.Select(r => string.IsNullOrWhiteSpace(r.ObjCode) ? r.ObjName : $"{r.ObjCode} | {r.ObjName}").Distinct().OrderBy(x => x).ToList();
        var withCode = named.Count(r => !string.IsNullOrWhiteSpace(r.ObjCode));
        var info = $"{named.Count} dòng báo cáo, {withCode} dòng có mã báo cáo.";
        if (items.Count == 0) return (items, $"IOC không trả báo cáo nào cần nhập cho tài khoản này. {error}".Trim());
        return (items, withCode == 0 ? "Danh sách IOC không kèm mã báo cáo; dùng tên báo cáo để khớp. " + info : "");
    }

    private async Task<(AuthSession? Session, List<ReportItem> Reports, string Error)> ResolveAsync(AutoTask task)
    {
        var (session, loginError) = await LoginAsync(task);
        if (session == null) return (null, new(), loginError);
        var (reports, error) = await _catalog.GetReportsForTabAsync(session, 0);
        var code = AutoFillEngine.NormalizeKey(task.Target.ReportCode);
        var legacyName = AutoFillEngine.NormalizeKey(task.Target.ReportNameContains);
        if (code.Length == 0 && legacyName.Length == 0) return (null, new(), "Chưa nhập mã báo cáo.");
        var rowsOnly = reports.Where(r => !r.IsGroupHeader).ToList();
        var matched = code.Length > 0 ? rowsOnly.Where(r => AutoFillEngine.NormalizeKey(r.ObjCode) == code).ToList() : new List<ReportItem>();
        // IOC có thể không trả mã báo cáo: khi không khớp mã thì khớp theo tên (chứa chuỗi đã nhập).
        if (matched.Count == 0)
        {
            var nameKey = code.Length > 0 ? code : legacyName;
            matched = rowsOnly.Where(r => AutoFillEngine.NormalizeKey(r.ObjName).Contains(nameKey)).ToList();
        }
        if (matched.Count == 0) return (null, new(), $"Không có báo cáo cần nhập với mã '{task.Target.ReportCode}'. {error}");

        var (selected, selectError) = SelectPeriods(matched, task.Target.AllPeriods);
        return selectError.Length > 0 ? (null, new(), selectError) : (session, selected, "");
    }

    /// <summary>Chọn báo cáo cần điền: mọi kỳ (cũ → mới) hoặc chỉ kỳ mới nhất. Một kỳ có hơn một báo cáo khớp thì báo lỗi.</summary>
    public static (List<ReportItem> Reports, string Error) SelectPeriods(List<ReportItem> matched, bool all)
    {
        var groups = matched.Select(r => (r, p: PeriodInfo.FromReport(r)))
            .GroupBy(x => (Start: x.p?.Start ?? DateTime.MinValue, End: x.p?.End ?? DateTime.MinValue, Id: x.p == null ? (x.r.TimeId ?? "").Trim() : ""))
            .OrderBy(g => g.Key.Start).ThenBy(g => g.Key.End).ThenBy(g => g.Key.Id, StringComparer.Ordinal)
            .Select(g => g.Select(x => x.r).ToList()).ToList();
        if (!all) groups = groups.TakeLast(1).ToList();
        if (groups.FirstOrDefault(g => g.Count > 1) is { } dup)
            return (new(), $"Có {dup.Count} báo cáo khớp cùng một kỳ; cần thu hẹp để tránh ghi nhầm: " + string.Join("; ", dup.Take(5).Select(c => c.ObjName + " / " + c.TimeName + " / " + c.OrgName)));
        return (groups.Select(g => g[0]).ToList(), "");
    }

    /// <summary>Lấy danh sách cột của báo cáo đích để chọn khi ánh xạ.</summary>
    /// <summary>Các chỉ tiêu cha cho phép thêm dòng của báo cáo tải gần nhất.</summary>
    public List<string> LastParents { get; private set; } = new();

    public async Task<(List<string> Columns, List<string> Indicators, string Error)> LoadColumnsAsync(AutoTask task, DateTime? now = null)
    {
        var (session, reports, error) = await ResolveAsync(task);
        var report = reports.LastOrDefault();
        if (session == null || report == null) return (new(), new(), error);
        var schema = await _reader.GetReportIndicatorsAsync(session, report);
        if (!string.IsNullOrWhiteSpace(schema.ErrorMessage)) return (new(), new(), schema.ErrorMessage);
        var indicators = schema.Indicators.Where(i => !i.IsHeader && !string.IsNullOrWhiteSpace(i.IndName)).Select(i => $"{i.IndCode} | {i.IndName}").ToList();
        LastParents = schema.Indicators.Where(i => i.AllowAddRow && !i.IsSubInd && !string.IsNullOrWhiteSpace(i.IndName)).Select(i => i.IndName).ToList();
        return (schema.Headers.Select(h => h.HeaderName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList(), indicators, "");
    }

    /// <summary>Tác vụ đến hạn chạy tại thời điểm now (dùng cho bộ hẹn giờ và --run-due).</summary>
    public static bool IsDue(AutoTask t, DateTime now)
    {
        if (!t.Enabled || LastSlot(t.Schedule, now) is not { } slot) return false;
        // Lỡ lịch tuần/tháng (máy tắt) thì chạy bù khi mở lại; chưa biết mốc nào thì chỉ chạy đúng ngày hẹn.
        var done = t.LastRunAt > t.Schedule.Since || t.Schedule.Since == null ? t.LastRunAt : t.Schedule.Since;
        return done == null ? slot.Date == now.Date : done < slot;
    }

    public static readonly string[] WeekDays = { "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy", "Chủ nhật" };

    /// <summary>Giờ hẹn gần nhất đã đến (hằng ngày: chỉ tính hôm nay). null: thủ công, chưa đến giờ hoặc ngày/giờ viết sai.</summary>
    public static DateTime? LastSlot(ScheduleConfig s, DateTime now)
    {
        if (!TimeOnly.TryParse(s.DailyTime, System.Globalization.CultureInfo.InvariantCulture, out var time)) return null;
        if (s.Kind == ScheduleKind.Daily) return now >= now.Date + time.ToTimeSpan() ? now.Date + time.ToTimeSpan() : null;
        if (s.Kind == ScheduleKind.Manual) return null;
        // Xét cả tuần/tháng trước và sau vì {period_end}+N, {period_start}-N có thể rơi ra ngoài kỳ.
        var range = s.Kind == ScheduleKind.Weekly ? 150 : 40;
        return Enumerable.Range(-range, 2 * range + 1).Select(i => ScheduledDay(s, now, i) + time.ToTimeSpan()).Where(d => d <= now).Max();
    }

    /// <summary>Ngày hẹn trong tuần/tháng cách hiện tại offset kỳ; null nếu ô ngày viết sai.</summary>
    public static DateTime? ScheduledDay(ScheduleConfig s, DateTime now, int offset = 0)
    {
        var weekly = s.Kind == ScheduleKind.Weekly; var day = s.Day.Trim();
        var start = weekly ? now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7) + 7 * offset) : new DateTime(now.Year, now.Month, 1).AddMonths(offset);
        var end = weekly ? start.AddDays(6) : start.AddMonths(1).AddDays(-1);
        if (day.Contains('{')) return new PeriodInfo("", PeriodKind.Range, start, end).Offset(day);
        if (weekly) { var i = Array.FindIndex(WeekDays, d => d.Equals(day, StringComparison.OrdinalIgnoreCase)); return i < 0 ? null : start.AddDays(i); }
        return int.TryParse(day, out var n) && n is >= 1 and <= 31 ? start.AddDays(Math.Min(n, end.Day) - 1) : null;
    }
}

internal sealed record OrderSchema(List<IndicatorItem> Indicators, List<ColumnHeaderInfo> Headers, string AttrId, string TopIndId);
