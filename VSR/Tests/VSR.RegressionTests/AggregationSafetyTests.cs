using System.Text.Json;
using VSR.Models;
using VSR.Services;
using VSR.ViewModels;
using LocalRestServer = OrganizationServiceTests.LocalRestServer;

internal static class AggregationSafetyTests
{
    private static void Check(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }

    public static async Task RunAsync()
    {
        await SequentialAndChildIsolation();
        await RejectUnsafeSources();
        await RelaxedFrontendCompatibility();
        await RepeatedIndicatorCodes();
        await DestinationStructureStillProtected();
        await ValidBlankResults();
        await SparseSourceIndicators();
        await MissingCatalogOrganizationUsesLoginScope();
        await DestinationValidation();
        await EditorFailureIsAtomic();
        await SharedWriteLock();
        await BatchReentrancy();
        await DuplicateBatchDestinations();
        Console.WriteLine("PASS: Aggregate safety regression suite completed");
    }

    private static AuthSession Session(string url) => new()
    {
        ApiUrl = url, CookieString = "session=synthetic-aggregation", Uuid = "synthetic-aggregation",
        TenantId = "85", OrgId = "100"
    };
    private static ReportItem Report() => new()
    {
        Category = ReportCategoryType.Aggregate, ObjId = "456", TimeId = "202610",
        TargetOrgId = "100", InputGrantId = "701", ObjName = "Synthetic aggregate",
        TimeName = "Tháng 10/2026", PeriodTypeName = "Tháng"
    };
    private static List<ColumnHeaderInfo> Headers() => new()
    { new() { AttrId = "500", AttrCode = "SYN", FldCode = "FN01", Field = "FN01", DataType = "Real" } };
    private static List<IndicatorItem> EditorRows()
    {
        var row = new IndicatorItem { IndId = "10", IndCode = "A", FieldId = "900", OrgId = "100" };
        row.SetColumnValue("FN01", "99");
        row.CaptureServerSnapshot(new[] { "FN01" });
        return new() { row };
    }

    private static async Task SequentialAndChildIsolation()
    {
        foreach (var justSaved in new[] { false, true })
        {
            var fixture = new Fixture { JustSaved = justSaved };
            await using var server = new LocalRestServer(fixture.Respond);
            var session = Session(server.Url);
            var service = new ReportAggregationService();
            var approved = await service.AggregateReportAsync(session, Report(), onlyApproved: true);
            Check(approved.Success == !justSaved, "Unexpected approved result: " + approved.Message);
            Check(fixture.Master == (justSaved ? "99" : "12"), "Approved mode saved wrong sources");
            var all = await service.AggregateReportAsync(session, Report());
            Check(all.Success && fixture.Master == "23", "All aggregation failed: " + all.Message);
            Check(fixture.Children.SequenceEqual(new[] { "5", "7", "11" }) && fixture.Statuses.SequenceEqual(justSaved ? new[] { 0, 0, 0 } : new[] { 4, 4, 0 }),
                "Child input values/status changed during aggregation");
            Check(fixture.Writes == (justSaved ? 1 : 2), "Unexpected writes for approved/all sequence");
            Check(server.Requests.Where(r => IsMutation(r.Body)).All(r => Procedure(r.Body) == "FNC003_P220" && SaveArgs(r.Body)[1] == "100"),
                "Aggregation issued a mutation for a child or a workflow operation");
        }
        Console.WriteLine("PASS: Approved then all reads newly saved/unsubmitted children without writing their data or changing their status");
    }

    private static async Task RejectUnsafeSources()
    {
        foreach (var mode in new[] { "source-error", "invalid-field", "invalid-attrs", "invalid-result", "formula-invalid", "malformed", "schema-error", "formula-error",
            "invalid-number", "mixed-number", "text-conflict", "duplicate-row", "duplicate-row-equivalent", "duplicate-row-conflict", "duplicate-row-decimal-conflict", "conflicting-unit-status", "foreign-source",
            "ambiguous-code", "preflight-error" })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report());
            Check(!result.Success && fixture.Writes == 0, $"Unsafe {mode} wrote data: {result.Message}");
            Check(!server.Requests.Any(r => IsMutation(r.Body)), "Rejected aggregate made a mutation: " + mode);
        }
        foreach (var mode in new[] { "attr-info", "fallback", "zero", "text-same", "own-dynamic", "reordered" })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report());
            Check(result.Success && fixture.Writes == 1, $"Valid {mode} failed: {result.Message}");
            Check(fixture.Master == (mode == "zero" ? "0" : mode == "text-same" ? "  same text  " : "23"), "Incorrect saved value: " + mode);
        }
        Console.WriteLine("PASS: Source read/schema errors, conflicting mappings and invalid values/formulas stop before any write; valid numeric/text/attribute data still aggregates");
    }

    private static async Task RelaxedFrontendCompatibility()
    {
        foreach (var mode in new[] { "duplicate-source", "source-missing-owner", "foreign-master",
            "missing-unit-name", "display-config-error", "destination-changed", "destination-label-changed", "source-changed", "status-changed", "text-dollar" })
        foreach (var approved in new[] { false, true })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report(), onlyApproved: approved);
            var expected = mode == "text-dollar" ? "Cost $5" : approved ? "12" : "23";
            Check(result.Success && fixture.Writes == 1 && fixture.Master == expected, $"Compatible {mode}/{approved} failed: {result.Message}");
            var requests = server.Requests.ToList();
            Check(requests.Count(r => Procedure(r.Body) == "FNC006_S200") == 1, "Source status was reread");
            var sourceReads = requests.Where(r => Procedure(r.Body) == "FNC003_P105" && SaveArgs(r.Body)[4] != "100").ToList();
            Check(sourceReads.Count == (approved ? 2 : 3) && sourceReads.GroupBy(r => SaveArgs(r.Body)[4]).All(g => g.Count() == 1),
                "Source reread or duplicate assignment was counted twice");
            var writes = requests.Where(r => IsMutation(r.Body)).ToList();
            Check(writes.Count == 1 && Procedure(writes[0].Body) == "FNC003_P220" && SaveArgs(writes[0].Body)[1] == "100",
                "Relaxation changed child data/workflow instead of only writing the parent");
            Check(fixture.Children.SequenceEqual(mode == "source-changed" ? new[] { "77", "7", "11" } : new[] { "5", "7", "11" }),
                "Aggregation wrote to a source");
            if (mode == "status-changed") Check(fixture.Statuses.All(status => status == 1), "Fixture did not advance source status during the run");
            if (mode == "text-dollar")
                Check(SaveArgs(writes[0].Body).Length == 7 && writes[0].Body.Contains("u0024"), "Literal dollar was not preserved safely in JSON");
        }
        Console.WriteLine("PASS: Duplicate assignments count once; source snapshots, parent overwrites, missing display metadata and literal dollars work in both modes without child writes");
    }

    private static async Task RepeatedIndicatorCodes()
    {
        foreach (var duplicateInParent in new[] { false, true })
        foreach (var secondCode in new[] { "A", " a " })
        foreach (var approved in new[] { false, true })
        {
            var fixture = new Fixture { IndicatorRows = (org, _) => new[] { "10", "20" }.Select(id => new Dictionary<string, object>
            {
                ["IND_ID"] = id, ["IND_CODE"] = id == "10" ? "A" : (org == "100") == duplicateInParent ? secondCode : "B",
                ["IND_TYPE"] = "1", ["GROUP_ID"] = "1", ["FIELD_ID"] = "900", ["ORG_ID"] = org, ["PARENT_ID"] = "1",
                ["FN01"] = org == "100" ? "99" : id == "10" ? "1" : "2"
            }).ToList() };
            await using var server = new LocalRestServer(fixture.Respond);
            var originals = EditorRows();
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report(), originals, Headers(), "1", approved);
            Check(!result.Success && fixture.Writes == 0 && result.Message.Contains("mã chỉ tiêu trùng", StringComparison.OrdinalIgnoreCase),
                "Repeated codes must be rejected even with distinct IDs: " + result.Message);
            Check(!server.Requests.Any(r => IsMutation(r.Body)) && originals[0].GetColumnValue("FN01") == "99",
                "Repeated-code rejection wrote data or changed editor values");
        }
        Console.WriteLine("PASS: Repeated codes within parent or source reports stop both modes before any write, including distinct IDs/case/whitespace variants");
    }

    private static async Task DestinationStructureStillProtected()
    {
        foreach (var mode in new[] { "destination-row-removed", "destination-owner-changed", "destination-formula-changed" })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report());
            Check(!result.Success && fixture.Writes == 0, "Structural change was ignored: " + mode);
        }
        Console.WriteLine("PASS: Destination row removal, dynamic ownership changes and formula changes still stop before writing");
    }

    private static async Task ValidBlankResults()
    {
        foreach (var mode in new[] { "source-blank", "source-null", "blank-attrs", "clear-existing", "formula-blank", "one-blank",
            "missing-field", "missing-row", "unmatched-row", "all-source-empty", "source-empty" })
        foreach (var approved in new[] { true, false })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var originals = EditorRows();
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report(), originals, Headers(), "1", approved);
            var expected = mode == "one-blank" ? (approved ? "7" : "18") : mode == "source-empty" ? "12" : "";
            Check(result.Success && fixture.Writes == 1 && fixture.Master == expected, $"Valid blank result {mode}/{approved} failed: {result.Message}");
            Check(result.Indicators[0].GetColumnValue("FN01") == expected && !result.Indicators[0].IsCellModified("FN01"), "Saved blank snapshot is incorrect");
            var writes = server.Requests.Where(r => IsMutation(r.Body)).ToList();
            Check(writes.Count == 1 && Procedure(writes[0].Body) == "FNC003_P220" && SaveArgs(writes[0].Body)[1] == "100", "Blank result wrote outside parent");
            using var data = JsonDocument.Parse(SaveArgs(writes[0].Body)[4]);
            var saved = data.RootElement.EnumerateArray().ToDictionary(r => r.GetProperty("IND_ID").GetString()!,
                r => r.GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString());
            Check(saved["10"] == expected, "Blank was omitted instead of explicitly clearing old parent value");
            if (mode == "clear-existing") Check(saved["20"] == (approved ? "2" : "3"), "Clearing one cell discarded another valid total");
            if (mode == "formula-blank") Check(saved["20"] == "", "Formula with all blank inputs did not clear its old result");
            Check(fixture.Children.SequenceEqual(new[] { "5", "7", "11" }) && fixture.Statuses.SequenceEqual(new[] { 4, 4, 0 }), "Blank aggregation changed child data/status");
        }
        Console.WriteLine("PASS: Valid blanks/nulls clear old parent values explicitly in both modes, including formulas and mixed empty/nonempty sources; child reports remain read-only");
    }

    private static async Task SparseSourceIndicators()
    {
        foreach (var approved in new[] { true, false })
        foreach (var splitUnits in new[] { true, false })
        {
            var fixture = new Fixture { ScreenCase = !splitUnits, MultiColumn = true, TimeId = "2026041",
                IndicatorRows = (org, _) =>
                {
                    var isParent = org == "100";
                    int count = isParent ? 67 : splitUnits ? 25 : 51;
                    if (splitUnits && org == "203") return new(); // A valid source can contain no rows at all.
                    int start = splitUnits && org == "202" ? 25 : 0;
                    var rows = Enumerable.Range(start, count).Select(i => new Dictionary<string, object>
                    {
                        ["IND_ID"] = (10 + i).ToString(), ["IND_CODE"] = "I" + i,
                        ["IND_NAME"] = "Indicator " + i, ["IND_TYPE"] = "1", ["GROUP_ID"] = "1",
                        ["FIELD_ID"] = (900 + i).ToString(), ["ORG_ID"] = org, ["PARENT_ID"] = "1",
                        ["FN01"] = isParent ? "999" : (i + 1).ToString()
                    }).ToList();
                    for (int i = 0; i < rows.Count; i++)
                    {
                        int index = start + i;
                        if (isParent) rows[i]["FN02"] = "999";
                        else if (index % 3 == 0) rows[i]["FN02"] = null!;
                        else if (index % 3 == 1) rows[i]["FN02"] = "";
                        else rows[i]["ATTR_INFO"] = Array.Empty<object>();
                        // A missing field/attribute and explicit null/empty all mean blank.
                    }
                    if (!isParent) rows.Add(new()
                    {
                        ["IND_ID"] = "9999", ["IND_CODE"] = "OUTSIDE_PARENT", ["ORG_ID"] = org, ["FN01"] = "1234"
                    });
                    return rows;
                } };
            await using var server = new LocalRestServer(fixture.Respond);
            var session = Session(server.Url);
            var report = Report(); report.TimeId = "2026041";
            var result = await new ReportAggregationService().AggregateReportAsync(session, report, onlyApproved: approved);
            Check(result.Success && fixture.Writes == 1, "Sparse source was rejected: " + result.Message);
            var write = server.Requests.Single(r => IsMutation(r.Body));
            Check(Procedure(write.Body) == "FNC003_P220" && SaveArgs(write.Body)[1] == "100", "Sparse result wrote to a child");
            using var data = JsonDocument.Parse(SaveArgs(write.Body)[4]);
            Check(data.RootElement.GetArrayLength() == 67, "Source-only indicators created destination rows");
            foreach (var row in data.RootElement.EnumerateArray())
            {
                int index = int.Parse(row.GetProperty("IND_ID").GetString()!) - 10;
                var cells = row.GetProperty("ATTR_INFO").EnumerateArray().ToDictionary(
                    c => c.GetProperty("FLD_CODE").GetString()!, c => c.GetProperty("ATTR_VAL").GetString());
                var expected = index < (splitUnits ? 50 : 51) ? (index + 1).ToString() : "";
                Check(cells["FN01"] == expected && cells["FN02"] == "", "Sparse indicator/column did not save its correct number or explicit blank");
            }
            var readOrgs = server.Requests.Where(r => Procedure(r.Body) == "FNC003_P105").Select(r => SaveArgs(r.Body)[4]).ToList();
            if (!splitUnits) Check(!readOrgs.Contains("202"), "Assigned-only unit entered the source set");
            Check(server.Requests.Where(r => IsMutation(r.Body)).Count() == 1 && fixture.Children.SequenceEqual(new[] { "5", "7", "11" }),
                "Sparse aggregation changed child data");
        }
        Console.WriteLine("PASS: Parent with 67 indicators aggregates 51-row or disjoint child subsets; absent rows/cells stay blank and all writes target only the parent");
    }

    private static async Task DestinationValidation()
    {
        foreach (var change in new Action<ReportItem>[] { r => r.Category = ReportCategoryType.Input,
            r => r.TargetOrgId = "201", r => r.TargetOrgId = "201$100", r => r.ObjId = "456$201", r => r.TimeId = "" })
        {
            var fixture = new Fixture();
            await using var server = new LocalRestServer(fixture.Respond);
            var report = Report(); change(report);
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), report);
            Check(!result.Success && server.Requests.Count == 0, "Invalid report reached IOC");
        }
        foreach (var mode in new[] { "foreign-dynamic", "missing-owner", "duplicate-master" })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report());
            Check(!result.Success && fixture.Writes == 0, "Unsafe master ownership/identity was saved: " + mode);
        }
        Console.WriteLine("PASS: Input reports, child destinations and foreign/ambiguous master rows cannot be written by aggregation");
    }

    private static async Task MissingCatalogOrganizationUsesLoginScope()
    {
        // IOC's aggregate catalog can omit ORG_ID. The editor already loads such
        // reports under the login organization; aggregation must use that same scope.
        foreach (var target in new string?[] { null, "", "0", "-1", "null", "100.0" })
        foreach (var approved in new[] { false, true })
        {
            var fixture = new Fixture { CatalogOrgId = target, ScreenCase = true, TimeId = "2026041" };
            await using var server = new LocalRestServer(fixture.Respond);
            var session = Session(server.Url);
            session.Username = "fixture.tonghop";
            var catalog = await new ReportCatalogService().GetReportsForTabAsync(session, 4);
            Check(catalog.ErrorMessage == "" && catalog.Reports.Count == 1 && catalog.Reports[0].TargetOrgId == "100",
                $"Catalog target '{target}' did not resolve to login unit: {catalog.ErrorMessage}");
            var report = catalog.Reports[0];
            // Also cover already-open report objects created before the catalog fix.
            report.TargetOrgId = target ?? "";
            var result = await new ReportAggregationService().AggregateReportAsync(session, report, onlyApproved: approved);
            Check(result.Success && fixture.Writes == 1 && fixture.Master == "5", $"Weekly aggregation failed with target '{target}': {result.Message}");
            var writes = server.Requests.Where(r => IsMutation(r.Body)).ToList();
            Check(writes.Count == 1 && SaveArgs(writes[0].Body)[1] == "100" && SaveArgs(writes[0].Body)[2] == "2026041",
                "Weekly result did not save only to the parent/login unit");
            using var data = JsonDocument.Parse(SaveArgs(writes[0].Body)[4]);
            var values = data.RootElement[0].GetProperty("ATTR_INFO").EnumerateArray()
                .ToDictionary(a => a.GetProperty("FLD_CODE").GetString()!, a => a.GetProperty("ATTR_VAL").GetString());
            Check(values["FN01"] == "5" && values["FN02"] == "", "Numeric/blank columns did not follow successfully read source data");
            var sourceReads = server.Requests.Where(r => Procedure(r.Body) == "FNC003_P105").Select(r => SaveArgs(r.Body)[4]).ToList();
            Check(sourceReads.Contains("201") && !sourceReads.Contains("202"), "Self or assigned-only child was included as an aggregate source");
            var explicitReport = AggregationSafety.Snapshot(report); explicitReport.TargetOrgId = "100";
            Check(ReportWriteGuard.Key(session, report) == ReportWriteGuard.Key(session, explicitReport), "Fallback target bypassed shared write lock identity");
        }
        // An explicit recipient is authoritative; the fallback must not redirect a child to the parent.
        var unsafeFixture = new Fixture { CatalogOrgId = "0", CatalogReceiptId = "201", ScreenCase = true };
        await using var unsafeServer = new LocalRestServer(unsafeFixture.Respond);
        var unsafeSession = Session(unsafeServer.Url);
        unsafeSession.Username = "fixture.tonghop";
        var unsafeCatalog = await new ReportCatalogService().GetReportsForTabAsync(unsafeSession, 4);
        Check(unsafeCatalog.Reports.Single().TargetOrgId == "201", "Explicit child recipient was silently replaced");
        var rejected = await new ReportAggregationService().AggregateReportAsync(unsafeSession, unsafeCatalog.Reports.Single());
        Check(!rejected.Success && unsafeFixture.Writes == 0, "Explicit child destination was written");
        Console.WriteLine("PASS: Missing/sentinel catalog organization uses the login parent consistently; weekly approved/self/assigned sources save numbers and blanks without child writes");
    }

    private static async Task EditorFailureIsAtomic()
    {
        foreach (var mode in new[] { "source-error", "invalid-number", "save-error" })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var original = EditorRows();
            var result = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report(), original, Headers(), "1");
            Check(!result.Success && original[0].GetColumnValue("FN01") == "99" && !original[0].IsCellModified("FN01"),
                "Failed aggregation changed editor data: " + mode);
        }
        var successFixture = new Fixture();
        await using var successServer = new LocalRestServer(successFixture.Respond);
        var vm = new ReportEditViewModel(Report(), Session(successServer.Url));
        foreach (var r in EditorRows()) vm.AllIndicators.Add(r);
        foreach (var h in Headers()) vm.DynamicHeaders.Add(h);
        var saved = await vm.AggregateReportAsync();
        Check(saved.Success && vm.AllIndicators[0].GetColumnValue("FN01") == "23"
            && !vm.AllIndicators[0].IsCellModified("FN01"), "Successful aggregate did not update editor snapshot: " + saved.Message);
        vm.AllIndicators[0].SetColumnValue("FN01", "77");
        vm.RecordSingleEdit(vm.AllIndicators[0], "FN01", "23", "77");
        var pendingDeletion = new IndicatorItem { IndId = "20", IndCode = "D", IsSubInd = true, OrgId = "100" };
        vm.AllIndicators.Add(pendingDeletion);
        vm.DeleteSubIndicator(pendingDeletion);
        foreach (var code in new[] { "LOCAL_NEW_1", "LOCAL_NEW_2" })
            vm.AllIndicators.Add(new() { IndId = "-1", IndCode = code, IsSubInd = true, IsNewSubIndicator = true, OrgId = "100" });
        var overwritten = await vm.AggregateReportAsync();
        Check(overwritten.Success && successFixture.Writes == 2 && vm.AllIndicators.Count == 1
            && vm.AllIndicators[0].GetColumnValue("FN01") == "23" && !vm.AllIndicators[0].IsCellModified("FN01"),
            "Successful aggregation did not replace unsaved cells/row changes: " + overwritten.Message);
        Check(!vm.Undo() && !vm.Redo(), "Old edit history still points at replaced rows");
        Check(await vm.SaveToServerAsync(), "Save after replacing local row edits failed");
        Check(successServer.Requests.Where(r => IsMutation(r.Body)).All(r => Procedure(r.Body) == "FNC003_P220" && SaveArgs(r.Body)[1] == "100"),
            "Discarded local deletion was sent later, or a child was written");
        // Lưu bằng tay gửi kèm trạng thái 7 để IOC đổi updatedate; báo cáo đã trình/gửi/duyệt thì không được kéo lùi trạng thái.
        Check(successServer.Requests.Count(r => r.Body.Contains("FNC003_P12") && r.Body.Contains("701$7$$")) == 1,
            "Manual save did not send the entering state exactly once");
        Check(new[] { "1", "7", "8" }.All(s => ReportWorkflowService.CanMarkEntering(new ReportItem { Status = s }))
            && new[] { "2", "3", "4", "6" }.All(s => !ReportWorkflowService.CanMarkEntering(new ReportItem { Status = s })),
            "Entering state allowed for the wrong report statuses");
        Check(ReportWorkflowService.StateResultCode("{\"result\":\"0\"}") == 0 && ReportWorkflowService.StateResultCode("{\"result\":-1}") == -1
            && ReportWorkflowService.StateResultCode("{\"result\":[]}") == null && ReportWorkflowService.StateResultCode("x") == null,
            "Entering state result code read wrongly");

        foreach (var mode in new[] { "source-error", "save-error" })
        {
            var fixture = new Fixture { Mode = mode };
            await using var server = new LocalRestServer(fixture.Respond);
            var failedVm = new ReportEditViewModel(Report(), Session(server.Url));
            var original = EditorRows()[0]; original.SetColumnValue("FN01", "77");
            failedVm.AllIndicators.Add(original);
            foreach (var h in Headers()) failedVm.DynamicHeaders.Add(h);
            failedVm.RecordSingleEdit(original, "FN01", "99", "77");
            var firstNew = new IndicatorItem { IndId = "-1", IndCode = "LOCAL_1", IsSubInd = true, IsNewSubIndicator = true };
            var secondNew = new IndicatorItem { IndId = "-1", IndCode = "LOCAL_2", IsSubInd = true, IsNewSubIndicator = true };
            failedVm.AllIndicators.Add(firstNew); failedVm.AllIndicators.Add(secondNew);
            var failed = await failedVm.AggregateReportAsync();
            Check(!failed.Success && failedVm.AllIndicators.SequenceEqual(new[] { original, firstNew, secondNew })
                && original.GetColumnValue("FN01") == "77" && original.IsCellModified("FN01"), "Failed aggregation discarded pending edits/rows");
            Check(failedVm.Undo() && original.GetColumnValue("FN01") == "99", "Failed aggregation cleared local undo history");
        }
        Console.WriteLine("PASS: Successful aggregation replaces unsaved cells and local row changes; failures preserve edits and undo; no pending deletion reaches children");
    }

    private static async Task SharedWriteLock()
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture { BeforeSource = () => { entered.TrySetResult(); Check(release.Wait(8000), "Fixture release timed out"); } };
        await using var server = new LocalRestServer(fixture.Respond);
        var session = Session(server.Url);
        var first = new ReportAggregationService().AggregateReportAsync(session, Report());
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var second = await new ReportAggregationService().AggregateReportAsync(Session(server.Url), Report(), onlyApproved: true).WaitAsync(TimeSpan.FromSeconds(2));
            var input = Report(); input.Category = ReportCategoryType.Input; input.InputGrantId = "999";
            var manual = await new IndicatorWriteService().SaveReportDataAsync(session, input, EditorRows(), Headers(), "1").WaitAsync(TimeSpan.FromSeconds(2));
            var deletion = await new IndicatorWriteService().DeleteIndicatorAsync(session, input, "10").WaitAsync(TimeSpan.FromSeconds(2));
            Check(!second.Success && !manual.Success && !deletion.Success && fixture.Writes == 0, "Shared destination lock failed");
        }
        finally { release.Set(); }
        Check((await first).Success && fixture.Writes == 1, "Original aggregation failed after competing writes");
        Check((await new ReportAggregationService().AggregateReportAsync(session, Report())).Success, "Write lock was not released");
        Console.WriteLine("PASS: Shared destination lock rejects concurrent aggregates, manual saves and deletes across sessions/windows, then releases");
    }

    private static async Task BatchReentrancy()
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fixture = new Fixture { BeforeSource = () => { entered.TrySetResult(); Check(release.Wait(8000), "Fixture release timed out"); } };
        await using var server = new LocalRestServer(fixture.Respond);
        var vm = new MainViewModel { Session = Session(server.Url), ThreadCount = 1 };
        vm.ReportList.FilteredReports.Add(Report());
        var first = vm.BatchAggregateSelectedReportsAsync(true);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var second = await vm.BatchAggregateSelectedReportsAsync(false).WaitAsync(TimeSpan.FromSeconds(2));
            Check(second.SuccessCount == 0 && second.FailCount == 1 && vm.IsBatchAggregating && !first.IsCompleted,
                "Second batch entered or unlocked the first batch");
        }
        finally { release.Set(); }
        var result = await first;
        Check(result.SuccessCount == 1 && !vm.IsBatchAggregating && fixture.Writes == 1, "Batch completion/flag incorrect");
        Console.WriteLine("PASS: Two rapid batch invocations execute one run and keep buttons locked until it completes");
    }

    private static async Task DuplicateBatchDestinations()
    {
        foreach (var parallelism in new[] { 1, 4 })
        {
        var fixture = new Fixture();
        await using var server = new LocalRestServer(fixture.Respond);
        var second = Report(); second.InputGrantId = "999";
        var selected = new List<ReportItem> { Report(), second };
        var completed = new List<ReportItem>();
        var result = await new ReportAggregationService().BatchAggregateReportsAsync(Session(server.Url), selected, parallelism, successfulReports: completed);
        Check(result.FailCount == 0 && result.SuccessCount == 2 && fixture.Writes == 1 && fixture.Master == "23" && completed.SequenceEqual(selected),
            "Duplicate destination was not executed once and reflected on both selected rows");
        }
        var invalidFixture = new Fixture();
        await using var invalidServer = new LocalRestServer(invalidFixture.Respond);
        var input = Report(); input.Category = ReportCategoryType.Input;
        var rejected = await new ReportAggregationService().BatchAggregateReportsAsync(Session(invalidServer.Url), new() { Report(), input }, 4);
        Check(rejected.FailCount == 2 && invalidServer.Requests.Count == 0, "Deduplication bypassed input-report protection");
        Console.WriteLine("PASS: Duplicate batch destinations execute once at any parallelism; all selected rows get the outcome and category validation is preserved");
    }

    private static string Procedure(string body)
    {
        using var json = JsonDocument.Parse(body); var p = json.RootElement.GetProperty("params");
        return string.IsNullOrEmpty(p[0].GetString()) ? p[1].GetString()! : p[0].GetString()!;
    }
    private static bool IsMutation(string body)
    { using var json = JsonDocument.Parse(body); return json.RootElement.GetProperty("func").GetString() == "ajaxCALL_SP_S"; }
    private static string[] SaveArgs(string body)
    { using var json = JsonDocument.Parse(body); return json.RootElement.GetProperty("params")[1].GetString()!.Split('$'); }

    private sealed class Fixture
    {
        public string Mode { get; init; } = "normal";
        public bool JustSaved { get; init; }
        public bool ScreenCase { get; init; }
        public bool MultiColumn { get; init; }
        public Func<string, int, List<Dictionary<string, object>>>? IndicatorRows { get; init; }
        public string TimeId { get; init; } = "202610";
        public string? CatalogOrgId { get; init; }
        public string? CatalogReceiptId { get; init; }
        public Action? BeforeSource { get; init; }
        public string Master = "99";
        public string[] Children = { "5", "7", "11" };
        public int[] Statuses => Mode == "status-changed" && _sourceReads.ContainsKey("202") ? new[] { 1, 1, 1 }
            : JustSaved ? new[] { 0, 0, 0 } : new[] { 4, 4, 0 };
        public int Writes;
        private int _masterReads, _unitReads;
        private readonly Dictionary<string, int> _sourceReads = new();
        private bool _held;
        private static (int, string) Rows(object rows) => (200, JsonSerializer.Serialize(new { result = rows }));
        public (int, string) Respond(string body)
        {
            using var json = JsonDocument.Parse(body);
            var args = json.RootElement.GetProperty("params");
            var proc = Procedure(body);
            if (IsMutation(body))
            {
                Check(proc == "FNC003_P220", "Unexpected workflow/delete mutation: " + proc);
                var parts = SaveArgs(body);
                Check(parts[0] == "85" && parts[1] == "100" && parts[2] == TimeId && parts[3] == "456", "Write escaped parent scope");
                using var data = JsonDocument.Parse(parts[4]);
                foreach (var row in data.RootElement.EnumerateArray())
                    Check(!row.TryGetProperty("ORG_ID", out var org) || org.GetString() == "100", "Payload contains child owner");
                Writes++;
                if (Mode == "save-error") return (503, "unavailable");
                Master = data.RootElement[0].GetProperty("ATTR_INFO")[0].GetProperty("ATTR_VAL").GetString()!;
                return (200, "{\"result\":{\"MSG_CODE\":1}}");
            }
            if (proc == "FNC002_S08")
            {
                var report = new Dictionary<string, object>
                {
                    ["KEY"] = "701", ["OBJ_ID"] = "456", ["TITLE"] = "Synthetic aggregate",
                    ["TIME_ID"] = TimeId, ["TIME_NAME"] = "Tuần 41 năm 2026", ["SUBMIT_TYPE"] = "1",
                    ["STATUS"] = "Đang nhập liệu/tổng hợp", ["ORG_NAME"] = "Parent unit",
                    ["START_DATE"] = DateTime.Today.AddDays(-3).ToString("dd/MM/yyyy")
                };
                if (CatalogOrgId != null) report["ORG_ID"] = CatalogOrgId;
                if (CatalogReceiptId != null) report["RECEIPT_ID"] = CatalogReceiptId;
                return Rows(new[] { report });
            }
            if (proc == "FNC003_P03") return Rows(new[] { new { ATTR_ID = "500", IND_ID = "1", SUBMIT_TYPE = ScreenCase ? "1" : "2" } });
            if (proc is "FNC003_S315" or "FNC003_S312")
            {
                if (ScreenCase || MultiColumn) return Rows(new[]
                {
                    new { IS_LEAF = "1", ATTR_ID = "500", ATTR_CODE = "SYN", ATTR_NAME = "Value", FLD_CODE = "FN01", FIELD = "FN01", DATA_TYPE = "Real" },
                    new { IS_LEAF = "1", ATTR_ID = "501", ATTR_CODE = "SYN2", ATTR_NAME = "Blank", FLD_CODE = "FN02", FIELD = "FN02", DATA_TYPE = "Real" }
                });
                return Mode == "schema-error" ? (503, "unavailable") : Rows(new[] { new { IS_LEAF = "1", ATTR_ID = "500", ATTR_CODE = "SYN", ATTR_NAME = "Value", FLD_CODE = "FN01", FIELD = "FN01", DATA_TYPE = Mode.StartsWith("text-") ? "String" : "Real" } });
            }
            if (proc == "FNC003_S202" && Mode == "formula-error") return (503, "unavailable");
            if (proc == "FNC003_S101" && Mode == "display-config-error") return (503, "unavailable");
            if (proc == "FNC006_S200")
            {
                _unitReads++;
                if (ScreenCase) return Rows(new[]
                {
                    new { ORG_ID = "201", TITLE = "Approved child", STATUS = 4 },
                    new { ORG_ID = "100", TITLE = "Parent unit", STATUS = 7 },
                    new { ORG_ID = "202", TITLE = "Assigned child", STATUS = 1 }
                });
                var units = Enumerable.Range(0, 3).Select(i => new { ORG_ID = (201 + i).ToString(), TITLE = Mode == "missing-unit-name" ? "" : "Child " + i,
                    STATUS = Mode == "status-changed" && _unitReads > 1 ? 1 : Statuses[i], STATUS_STR = JustSaved ? "Đang nhập liệu/Tổng hợp" : "" }).ToList();
                if (Mode == "duplicate-source") units.Add(units[0]);
                if (Mode == "conflicting-unit-status") units.Add(new { ORG_ID = "201", TITLE = "Duplicate", STATUS = 1, STATUS_STR = "" });
                return Rows(units);
            }
            if (proc == "FNC003_P105")
            {
                var org = args[1].GetString()!.Split('$')[4];
                bool master = org == "100";
                if (master) _masterReads++;
                else
                {
                    _sourceReads[org] = _sourceReads.GetValueOrDefault(org) + 1;
                    if (!_held) { _held = true; BeforeSource?.Invoke(); }
                    if (org == "202" && Mode == "source-changed") Children[0] = "77"; // Simulate an external child save after its read.
                    if (org == "203" && Mode == "source-error") return (503, "unavailable");
                    if (org == "203" && Mode == "source-empty") return Rows(Array.Empty<object>());
                    if (Mode == "all-source-empty") return Rows(Array.Empty<object>());
                    if (Mode == "invalid-result") return (200, "{\"result\":{\"MSG_CODE\":0,\"MSG_TEXT\":\"failed\"}}");
                    if (org == "203" && Mode == "malformed") return (200, "not-json");
                }
                if (master && _masterReads > 1 && Mode == "preflight-error") return (503, "unavailable");
                if (IndicatorRows != null) return Rows(IndicatorRows(org, master ? _masterReads : _sourceReads[org]));
                var value = master ? (Mode == "destination-changed" && _masterReads > 1 ? "88" : Master) : Children[int.Parse(org) - 201];
                if (!master && Mode == "source-changed" && _sourceReads[org] > 1) value = "77";
                if (!master && Mode is "source-blank" or "clear-existing" or "source-null" or "blank-attrs" or "formula-blank") value = "";
                if (!master && Mode == "one-blank" && org == "201") value = "";
                if (!master && Mode == "invalid-number") value = "NaN";
                if (!master && Mode == "mixed-number" && org == "203") value = "bad";
                if (!master && Mode == "zero") value = "0";
                if (!master && Mode == "text-same") value = "  same text  ";
                if (!master && Mode == "text-dollar") value = "Cost $5";
                if (!master && Mode == "text-conflict") value = org;
                if (!master && Mode is "duplicate-row-equivalent" or "duplicate-row-decimal-conflict") value = "1.2";
                var row = new Dictionary<string, object>
                {
                    ["IND_ID"] = "10", ["IND_CODE"] = "A", ["IND_NAME"] = "Fixture indicator", ["IND_TYPE"] = "1",
                    ["GROUP_ID"] = "1", ["FIELD_ID"] = "900", ["PARENT_ID"] = "1", ["ORG_ID"] = org, ["FN01"] = value
                };
                if (master && Mode is "foreign-master" or "foreign-dynamic") row["ORG_ID"] = "201";
                if (Mode is "own-dynamic" or "foreign-dynamic" or "missing-owner" or "foreign-source") row["IS_SUB_IND"] = "1";
                if (!master && Mode == "source-missing-owner") { row["IS_SUB_IND"] = "1"; row.Remove("ORG_ID"); }
                if (master && Mode == "destination-label-changed" && _masterReads > 1) row["IND_NAME"] = "Renamed externally";
                if (master && Mode == "destination-owner-changed") { row["IS_SUB_IND"] = "1"; if (_masterReads > 1) row["ORG_ID"] = "201"; }
                if (master && Mode == "destination-formula-changed" && _masterReads > 1) row["FORMULA"] = "{A} * 2";
                if (master && Mode == "missing-owner") row["ORG_ID"] = "";
                if (!master && Mode == "foreign-source") row["ORG_ID"] = "999";
                if (!master && Mode is "missing-row" or "unmatched-row") { row["IND_ID"] = "999"; row["IND_CODE"] = "Z"; }
                if (!master && Mode == "ambiguous-code") row["IND_CODE"] = "B";
                if (!master && Mode == "attr-info") { row.Remove("FN01"); row["ATTR_INFO"] = new[] { new { ATTR_CODE = "SYN", FLD_CODE = "FN01", ATTR_VAL = value } }; }
                if (!master && Mode == "fallback") { row.Remove("FN01"); row["VAL_0"] = value; }
                var rows = new List<Dictionary<string, object>> { row };
                if (ScreenCase) row["FN02"] = master ? "22" : "";
                if (!master && Mode == "missing-field") row.Remove("FN01");
                if (!master && Mode == "invalid-field") row["FN01"] = new { invalid = true };
                if (!master && Mode == "invalid-attrs") { row.Remove("FN01"); row["ATTR_INFO"] = new { invalid = true }; }
                if (!master && Mode == "source-null") row["FN01"] = null!;
                if (!master && Mode == "blank-attrs") { row.Remove("FN01"); row["ATTR_INFO"] = Array.Empty<object>(); }
                if ((master && Mode == "duplicate-master") || (!master && Mode == "duplicate-row")) rows.Add(new(row));
                if (!master && Mode == "duplicate-row-conflict") rows.Add(new(row) { ["FN01"] = "999" });
                if (!master && Mode == "duplicate-row-equivalent") rows.Add(new(row) { ["FN01"] = "1.20" });
                if (!master && Mode == "duplicate-row-decimal-conflict") rows.Add(new(row) { ["FN01"] = "12" });
                if (Mode is "ambiguous-code" or "clear-existing" or "formula-blank" or "formula-invalid" || Mode == "destination-row-removed" && (!master || _masterReads == 1))
                {
                    var other = new Dictionary<string, object>(row) { ["IND_ID"] = "20", ["IND_CODE"] = "B", ["FN01"] = master ? "99" : "1" };
                    if (Mode.StartsWith("formula-")) other["FORMULA"] = Mode == "formula-invalid" ? "{A} / 0" : "{A} * 2";
                    rows.Add(other);
                }
                return Rows(rows);
            }
            return Rows(Array.Empty<object>());
        }
    }
}
