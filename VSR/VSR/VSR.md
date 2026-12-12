# VSR — Architecture and Operations Manual

This document describes the current state of the VSR desktop application and serves as the primary starting point for engineering conversations, maintenance, and feature development. Rules and specifications are organized by functional area rather than historical changes.

## 1. Scope and Getting Started

- Desktop source code: `D:\VSR\VSR\VSR`.
- Project file: [VSR.csproj](D:/VSR/VSR/VSR/VSR.csproj), target framework `net10.0`, Avalonia UI 12.1.0, MVVM architecture.
- Declared version: 1.1.3. Runtime version is retrieved from the assembly via `UpdateService.AppVersion`.
- IOC Service Endpoint: `https://baocao.hatinh.gov.vn/ioc/RestService`.
- Test suite: `D:\VSR\VSR\Tests\VSR.RegressionTests`.
- VSR2 is a separate mobile project at `D:\VSR\VSR\VSR2`, currently paused per user requirements. This document describes only VSR desktop; mobile UI changes must not be applied to desktop by default.

VSR is a desktop workstation client connecting directly to IOC to enter indicators, submit to leadership, send reports, track status, monitor expired reports, approve, and aggregate data. Business data resides on IOC; operations executed on the web portal can mutate reports displayed in VSR, meaning reloading data and reconciling notifications are integral parts of the operational lifecycle.

To get up to speed quickly, review the codebase in this order:

1. `Models/AuthSession.cs`: Login sessions and role-based permissions.
2. `ViewModels/MainViewModel.cs`: Initialization, tab loading, master report lists, and notifications.
3. `Services/ReportCatalogService.cs` and `Helpers/ReportListBuilder.cs`: Data sources, filtering, and form grouping.
4. `ViewModels/NotificationCenterViewModel.cs`, `Models/NotificationItem.cs`, `Helpers/NotificationIdentity.cs`: Notification lifecycle.
5. `ViewModels/ReportEditViewModel.cs`, indicator services, and `Helpers/IndicatorSaveMerge.cs`: Input, calculations, and persistence.

## 2. Architecture and Code Organization

```mermaid
flowchart TD
    MAIN["MainWindow"] --> MAINVM["MainViewModel"]
    MAINVM --> PARTS["ReportList / Navigation / NotificationCenter"]
    EDIT["ReportEditWindow"] --> EDITVM["ReportEditViewModel"]
    LOGIN["LoginViewModel"] --> AUTH["AuthService"]
    MAINVM --> CATALOG["ReportCatalogService / ReportWorkflowService"]
    PARTS --> NOTIF["NotificationService"]
    EDITVM --> IND["IndicatorRead / IndicatorWrite / Schema / Aggregation"]
    EDITVM --> FILES["Excel / Clipboard / Snapshot / Merge / Undo"]
    CATALOG --> HTTP["IocHttp / IocResponse"]
    NOTIF --> HTTP
    IND --> HTTP
    HTTP --> IOC["IOC RestService"]
    AUTH --> WEB["IOC login.jsp / ValidateUser / manager.jsp"]
```

| Component | Responsibility |
|---|---|
| `Program.cs`, `App.axaml.cs`, `App.axaml` | Desktop startup, application lifecycle, and themes |
| `MainWindow.axaml`, `MainWindow.axaml.cs` at project root | Login interface, sidebar, report list, notification bell, version introduction, and interaction orchestration; input/view buttons share `OpenReportAsync` |
| `ViewModels/MainViewModel.cs` | Holds session, loads tabs, maintains master lists, filters, counters, and refresh operations |
| `ViewModels/ReportNavigationViewModel.cs` | Titles, descriptions, and visibility states of sidebar navigation tabs |
| `ViewModels/ReportListViewModel.cs` | Report selection, group selection, expand/collapse state, preserving child selection |
| `ViewModels/NotificationCenterViewModel.cs` | Synchronization, reading, reconciliation, and cleanup of notifications; unread badge |
| `ViewModels/LoginViewModel.cs` | Login form, saved credentials, and login initiation |
| `Views/ReportEditWindow.axaml`, `.axaml.cs` | Indicator grid and input/view/aggregation workflows |
| `Views/SingleReportActions.cs`, `BatchReportActions.cs` | Single or batch report workflow actions and result handling |
| `Views/ReportGridColumnBuilder.cs`, `ReportGridInteraction.cs` | Dynamic column construction, focus, range selection, keyboard shortcuts, and clipboard handling |
| `Views/ReportGridCursors.cs`, `ReportCellCursorBehavior.cs` | Crosshair cursor for selection and I-beam cursor for cell editing |
| `ViewModels/ReportEditViewModel.cs` | Indicator data, snapshots, formula engine, saving, and Undo/Redo |
| `Models/ReportItem.cs` | Report/period metadata, statuses, deadlines, row action permissions, parent/child hierarchy, and badges |
| `Models/IndicatorItem.cs`, `ColumnHeaderInfo.cs` | Indicators, dynamic column data, numeric/string distinctions, and column configurations |
| `Models/RestServicePayload.cs` | Query payload structure containing `func`, `params`, `options`, `fcode`, `uuid` |
| `Services/AuthService.cs`, `CredentialFileCodec.cs` | Authentication and Windows DPAPI encrypted credential storage |
| `Services/ReportCatalogService.cs` | Loads report catalogs for tabs based on role permissions |
| `Services/ReportWorkflowService.cs`, `BatchCorrectionRequestService.cs` | Submit to leadership, send, approve, reject, and correction requests |
| `Services/ReportScheduleService.cs`, `Views/ReportScheduleActions.cs`, `ReportScheduleDialog.axaml` | Extend deadline for a single report or adjust schedules for selected expired reports in batch |
| `Services/ReportAssignmentService.cs`, `ReportAssignmentPeriods.cs`, `ReportAssigneeDefaults.cs`, `ViewModels/ReportAssignmentViewModel.cs`, `Views/ReportAssignmentView.axaml`, `ReportAssignmentPanel.axaml` | "Giao báo cáo" section of the main window (Admin/Aggregate): batch assign and batch revoke, ported from VSR Tool and aligned with the IOC web `FNC001` / `FNC019` pages |
| `Services/ReportSchemaService.cs`, `IndicatorReadService.cs`, `IndicatorWriteService.cs` | Form structures, reading, saving, and deleting indicator data |
| `Services/ReportAggregationService.cs`, `ReportOrganizationService.cs` | Data aggregation and subordinate unit progress inspection |
| `Services/IndicatorFormulaEngine.cs`, `ReportMetadata.cs` | Formula evaluation engine and period metadata resolvers |
| `Services/ReportExcelImporter.cs`, `ReportExcelComparer.cs`, `ReportExcelExporter.cs`, `ReportArchiveExporter.cs` | Excel XLSX import, comparison, export, and ZIP batch archiving |
| `Services/ReportClipboard.cs` | TSV marshaling for tabular clipboard copy/paste |
| `Helpers/EditHistory.cs`, `IndicatorSnapshotIndex.cs`, `IndicatorSaveMerge.cs` | Undo/Redo history, row reconciliation, and merge on save |
| `Helpers/ReportValueCodec.cs`, `VietnameseNumberHelper.cs`, `IndicatorRowLayout.cs` | Numeric vs string differentiation, formatting, and row layouts |
| `Helpers/LatestRequest.cs`, `ToastLifetime.cs` | Stale response discard mechanics and toast message lifetime management |
| `Services/UpdateService.cs`, `VersionIntroductionService.cs` | EXE auto-update from GitHub releases and version introduction dialog |

Dialog views located in `Views` handle submission opinions, rejection reasons, correction approval, unit inspection, Excel comparison configuration, and credential confirmations. There is no custom middle-tier business server in the VSR solution; communication is direct to IOC.

`ioc_fields_config.json` maps IOC field definitions and is copied to the build output; `config.json` holds reference catalog data. `version_highlights.json` is an embedded resource for the update dialog. `Assets` contains icons, fonts, and UI assets. `Account.json` does not replace the DPAPI-encrypted credential store in `%LOCALAPPDATA%`.

## 3. Authentication, Sessions, and Role Permissions

### 3.1. Login Workflow

`AuthService.LoginAsync` creates a dedicated HTTP client with its own isolated cookie container for each login attempt:

1. GET `/ioc/login/login.jsp` to initialize cookies and extract the `csrfPreventionSalt`.
2. POST `/ioc/servlet/login.ValidateUser`, submitting strictly five valued fields: `txtName`, `txtPass`, `defaultReal`, `defaultRealHash`, and `csrfPreventionSalt`. Never send empty SSO parameters (`txtVnconect`, `txtSsoTTH`, `txtSsoBnh`). CSRF salt must originate from the exact same session, including Origin and Referer headers matching the login page.
3. Parse UUID, user ID, org ID, org type, and tenant ID from the IOC landing page response after POST/redirect. If the landing page omits these parameters, GET the form management page `FNC011` first for Admin/Aggregate accounts; for other accounts, prioritize the input page `FNC002`, then try the alternative. A 403 or 404 HTTP status on a single page must not be treated as an invalid password.
4. Only construct an `AuthSession` once all mandatory session properties and the `JSESSIONID` cookie have been successfully acquired.

Never hardcode CSRF salts. Never treat a generic HTTP 200 response as proof of authentication. Network/initialization failures must be distinctly separated from credential failures.

If authentication returns `invalid=1`, automatically retry at most once with a fresh HTTP client, cookie container, and CSRF token, preserving the username and password. If the second attempt fails, surface the IOC error. Never retry captcha errors (code 3), locked accounts (code 4/10), incorrect passwords (code 9), or network/HTTP transport errors.

`Helpers/IocLoginSessionReader.cs` parses literal `var`/`let`/`const` declarations in script tags, supporting single/double quotes and numbers, ignoring comments without evaluating JavaScript. The UUID must be extracted from the script block containing the actual organization ID (front-end IOC assigns a separate frame UUID distinct from report UUIDs). User and organization IDs must be valid and consistent within the same response page; never merge data across disparate pages, generate synthetic UUIDs, or infer organization IDs from usernames. Only accept cookies strictly named `JSESSIONID` applicable to the RestService endpoint. Return explicit error messages when IOC redirects to the login screen or reports password/captcha rejection codes.

The organization name is extracted from the literal `SysInfo.org_name` on the authenticated page and stored in `AuthSession.UnitName`. The account header renders `Username (Unit Name)` instead of Org ID/User ID; if missing or inconsistent, display only the username without guessing from sender/recipient fields in report catalogs.

`AuthSession` maintains `CookieString`, `Uuid`, `UserId`, `OrgId`, `OrgType`, `TenantId`, and `ApiUrl`. `IsAuthenticated` verifies non-empty cookie and UUID values without bypassing IOC server-side verification.

Credentials are saved in `%LOCALAPPDATA%\VNPT\saved_account.json`. Passwords are encrypted via Windows DPAPI under `CurrentUser` scope. Legacy file formats are converted during reads. File writes utilize sequential mutexes and atomic temporary files.

### 3.2. Role Permissions

`AuthSession.ResolveRole` derives user roles from the username first, falling back to `OrgType`. This is client-side navigation logic; IOC always enforces actual permissions on the server.

Usernames containing `adm` or `adm` with numbers (e.g., `hatinh.adm1`) resolve as `Admin`. Unrelated words that merely share substrings (such as `admission` or `adam1`) must not be classified as Admin.

| Role | Input | Submit | Tracking | Expired | Approve | Aggregate |
|---|---|---|---|---|---|---|
| `InputOnly` | Yes | Yes | Yes | Yes | No | No |
| `SubmitOnly` | No | Yes | Yes | Yes | No | No |
| `Aggregate` | No | Yes | Yes | Yes | Yes | Yes |
| `Admin` | Yes | Yes | Yes | Yes | Yes | Yes |

The Expired tab inherits base permissions from Tracking. Accounts default to their primary functional tab upon login: Input accounts open Input; Submit accounts open Submit; Aggregate accounts open Aggregate; Admin accounts open Input.

`IsAssignmentAllowed` (Admin or Aggregate) controls the sidebar "Giao báo cáo" entry and is re-checked by `ReportAssignmentService` before every query or write. It is shown in the main window's content area (`MainViewModel.IsAssignmentViewActive`) but is not a seventh report tab: `SelectedNavIndex` and the six-tab rules are unchanged, and the report tab highlight is cleared (`Navigation.SelectedIndex = -1`) only while the section is shown.

`CanAdjustReportSchedule` restricts schedule adjustments on the Expired tab exclusively to `Admin`. `Aggregate` accounts and other roles can inspect expired reports but must not be shown the Extend or Batch Adjust schedule actions. Services re-verify role permissions prior to dispatching update requests; final authorization remains enforced by IOC.

### 3.3. Post-Login Initialization

`MainViewModel.OnLoginSuccess`:

- Replaces the active session and clears previous session state/cache.
- Configures `NotificationCenter.ReportSnapshotLoader` with role permission checks.
- Loads the role's default tab.
- Queries tracking reports to calculate expired report counts.
- Initializes notification synchronization and background cleanup concurrently with report loading.

When rapidly switching tabs or switching accounts, stale responses must never overwrite newer UI/session states. All network calls are asynchronous; avoid loading all tabs upfront just to display one.

## 4. The Six Tabs and the Report Lifecycle

`SelectedNavIndex` represents internal tab indexes, distinct from sidebar visual display order. Expired reports have index 5 despite appearing adjacent to Tracking (index 2).

| Index | Tab | API Source | Scope / Purpose |
|---|---|---|---|
| 0 | Data Input (`Nhập báo cáo số liệu`) | `FNC002_S107_1` | Reports available for input or re-entry; opens indicator grid, previous period lookup, Excel import, save, and submit to leadership |
| 1 | Submit Reports (`Gửi báo cáo`) | `FNC010_S22_2` + `FNC010_S24` (supplemental `StateId = 2`) | Reports in leadership review or ready for sending (including expired `State = 2` reports); view, send, or reject |
| 2 | Report Status / Tracking (`Theo dõi`) | `FNC010_S24` | Submitted and approved reports; view, export Excel, and request correction if eligible; expired reports are excluded from this tab |
| 3 | Approve Reports (`Duyệt báo cáo`) | `FNC010_S20` | Subordinate reports and active correction requests; approve, reject; includes filter for approved reports |
| 4 | Aggregate Reports (`Tổng hợp báo cáo`) | `FNC002_S08` | Summary forms; aggregate data across subordinate units, verify submission progress, and submit |
| 5 | Expired Reports (`Báo cáo hết hạn`) | `FNC010_S24`; Admin expands via `ASSIGN027` → `FNC019_S12_V3` | Expired reports of the current unit; Admin additionally views overdue reports assigned to subordinate units |

Typical workflow: **Input → Submit to Leadership → Send to Superior → Tracking → Superior Approval**. Aggregate units have a dedicated aggregation workflow; rejection or approved correction reopens reports for data input.

A single numeric state code is insufficient to govern all behaviors: evaluate API source, `Category`, status name, correction flags, deadlines, and permissions. Common state IDs: 1 (input/assigned), 2 (submitted to leadership), 3 (sent), 4 (approved); return and correction statuses are normalized within `ReportItem` and catalog services.

### 4.1. Form Grouping and Periods

`ReportListBuilder.Build` processes the raw report catalog, active filters, notifications, and expand/collapse state to generate:

- Parent row: Form definition, `IsGroupHeader = true`, holding `GroupChildren`, `StatusSummaries`, and the count of child reports with new notifications.
- Child rows: Individual report periods linked to `ParentGroup`, sorted newest period first.
- Parent status badges: Total count of periods categorized by status.
- Catalog item counter: Total actual reports matching filters, excluding parent group headers.

Filters include form name, unit, period, status, and keyword search. Groups containing new notifications default to expanded unless explicitly collapsed by the user; refreshing preserves expand/collapse state. Selecting a parent group selects all child reports, including those hidden within collapsed groups.

`ReportItem.IsWithinOneYear` restricts catalog data: prioritizes start dates within the trailing year; falls back to the year in the period title or deadline if dates are missing. This is a catalog display constraint, separate from the notification retention window.

### 4.2. Expired Reports and Badges

The tracking API endpoint retrieves both sent/approved reports and overdue reports. `MainViewModel` partitions these results into Tracking (tab 2) and Expired (tab 5).

For Admin accounts only, the Expired tab includes overdue reports assigned by the Admin's organization to recipient units. Non-admin accounts (including Aggregate, Input, and Submit roles) see only their own unit's expired reports. Following IOC frontend `FNC001` patterns, Admin fetches the form tree via `ASSIGN027` with 30 parameters under the "All" selection, keeping the session's tenant and organization as root. Extract unique leaf form IDs and query `FNC019_S12_V3` in batches of at most 50 form IDs with up to 4 concurrent queries. Parameter `[1]` must be a concrete comma-delimited list like `,10634856,` (never pass `-1` instead of form IDs); keep tenant and assigning organization in `[0]` and `[2]`, leaving periods and recipient filters open. Never mutate the session's OrgId/Uuid/cookie to recipient units. Preserve accurate `TargetOrgId` and recipient names, deduplicating by assignment ID, form ID, period ID, and recipient unit ID. Rows clearly outside scope (mismatched tenant or assigning unit) or missing recipient units must be excluded. Failures during form tree retrieval or any batch query must be surfaced; never treat a partial result or current-unit-only list as complete. Other tabs and ordinary roles retain standard tracking scopes.

Reference source: IOC public frontend `/ioc/olap/FNC019.js` passes `tenant_id, ',' + obj_id + ',', assign_id, period_id, period_id, time_id, time_id, org_id, org_id, searchContent`; `FNC001` opens `FNC019` for selected forms. `END_DATE`/`START_DATE` on assignments represent submission close/open timestamps; `INPUT_TO`/`INPUT_FR` may indicate data period bounds. Prioritize actual close/open dates with hours, supporting `END_DATE1`/`START_DATE1` and `TO_DATE`/`FROM_DATE` if present; never substitute data period end dates for deadline timestamps. `report-query.log` records ASSIGN027 and S12 queries (assigning unit, form ID batch, row counts), omitting cookies and UUIDs.

- Deadline priority: `END_DATE` with timestamp; fallback to `END_DATE2` then `INPUT_TO`.
- If an exact hour is present, compare against `DateTime.Now`; date-only fields expire once that calendar day has elapsed.
- Approved reports do not become expired simply because the deadline has passed.
- Label for unapproved overdue reports: **Báo cáo đã hết hạn** (*Report Expired*).
- Expired tab badge is red and displayed only when count > 0.
- Expired reports grid displays the "Đơn vị nhận báo cáo" (*Recipient Unit*) column, pulling `ReportOrgName` from each assignment to distinguish multiple units assigned the same form/period. The Approval tab maintains the "Đơn vị báo cáo" (*Reporting Unit*) column; this column is not shown on other tabs.
- The badge count matches the displayed expired scope (for Admin, this includes reports assigned to subordinate recipient units; non-admin roles count only their own unit), derived directly without separate counting APIs and independent of UI filters. Re-entering Tracking must not overwrite the Admin badge with single-unit counts.
- Counts are refreshed on login and tab reload; this is client-driven rather than server push.

Admin's expanded expired results are not reused as Tracking snapshots for notification cleanup; notification snapshots strictly query the account's own tracking scope. Test suite: `dotnet run --project Tests/VSR.RegressionTests/VSR.RegressionTests.csproj -- --admin-expired`.

Only Admin accounts are granted the **Gia hạn** (*Extend*) button on rows and the **Điều chỉnh hàng loạt** (*Batch Adjust*) button on the toolbar. Batch adjustment operates strictly on checked expired reports, including checked child reports in collapsed groups; prompt the user if no reports are selected. The adjustment dialog lists target reports and allows editing open and close times, seeded from the first selected report. Close time must be after open time and in the future. The action button is locked during API transmission; outcomes report success counts, failure counts, and detailed error messages, triggering a catalog/badge refresh if any reports succeeded.

Expired reports also support data editing via the edit pencil button (✏️) specifically for **Input** (`UserRole.InputOnly`) and **Aggregate** (`UserRole.Aggregate`) accounts:
- **Input accounts**: Clicking the edit pencil opens the standard **Data Input interface** (`ReportCategoryType.Input`), enabling officers to fetch prior period data, import from Excel, input/modify figures, and submit to leadership even after the deadline has passed.
- **Aggregate accounts**: Clicking the edit pencil opens the dedicated **Aggregate interface** (`ReportCategoryType.Aggregate`), displaying the full aggregation toolbar (*Tổng hợp tất cả*, *Tổng hợp đã duyệt*, *Kiểm tra đơn vị gửi báo cáo*) and allowing officers to synthesize data directly into their organization's aggregate report.
- **Admin accounts**: Only possess the schedule extension capability (*Gia hạn*), without displaying the editing pencil on Tab 5.
- **Submit Reports (`Gửi báo cáo`, Tab 1) & Expired Sending**: Because `FNC010_S22_2` may omit overdue reports, `FetchSubmitReportsAsync` merges missing `StateId = 2` ("Đã trình lãnh đạo") reports from `FNC010_S24` so expired reports submitted to leadership remain visible in Tab 1 for viewing (👁️), sending (✈️), and rejection (🚫). Additionally, expired `StateId = 2` rows on Tab 5 expose both view (👁️) and send (✈️).

API payload contract (derived from `restservice_payloads_2026-10-06.json`): query `FNC019_S12_V3` by tenant, account unit, form, and period; match exact `ID`, `OBJ_ID`, `TIME_ID`, `ORG_ID`, and `TENANT_ID` before calling `FNC019_P02` (`ajaxCALL_SP_S`). Fetch fresh `OR_OBJECT_ORG_ID` while preserving `OR_OBJECT_ORG_TYPE`, `ASSIGN_TIME`, and `SHOW_TIME`; never guess assignment IDs or switch input/aggregation types. Timestamps format as `dd/MM/yyyy HH:mm:ss`; `OR_OBJ_ORG` is a JSON serialization of current unit/form/type metadata. Batch adjustment dispatches one P02 call per assignment with at most 4 concurrent requests; only `MSG_CODE = 1` signifies success. Approved reports or records with missing/mismatched metadata are rejected before dispatching updates.

## 5. Notification Center and Cleanup Lifecycle

### 5.1. Sources and Badge Counts

- `ADM023_I10`: Synchronizes incoming notifications into recipient tables.
- `ADM023_S05`: Retrieves notifications by filter (`readType = 1` unread, `2` read).
- `ADM023_U07`: Marks notifications as read by `MSG_ID` without deletion.
- `ADM023_U11`: Deletes notifications.
- Bell badge counts unread items within a two-year rolling window from `UnreadNotifications`, without making additional count requests when switching to Read.
- `UnreadNotifications` and `ReadNotifications` maintain independent memory stores, loading states, error messages, and request versions. Viewing Read preserves unread data as the single source of truth for bell/sidebar/row badges. Switching back to Unread immediately clears Read data from memory and cancels in-flight Read queries; subsequent visits query fresh data. Failed loads preserve previously successful datasets.

By default, only unread notifications (`readType = 1`) are fetched on login and refresh. Read history (`readType = 2`, queried from year 1990) is fetched strictly on-demand when opening the Read tab or executing Clear Read; never query read history during unread reconciliation.

### 5.2. Superseding Repeated Events

`NotificationIdentity.OlderUnreadIds` supersedes a notification only when a newer **unread** one repeats the same event: identical normalized **Report Name `OBJ_NAME` + Period `TIME_NAME` + `ACTION_NAME` + sender organization `ORG_NAME`** (whitespace and case ignored). Typical case: a report is assigned, recalled for correction and assigned again, producing two "assigned" notices; only the newest stays.

- Different events for the same report and period (for example "submitted" and "approved") are distinct action items and are all kept.
- Different sender organizations, periods or actions are never merged. `OBJ_ID` and `INPUT_GRANT_ID` are not part of the key, because a recall and re-assignment may issue new IDs.
- The newest notice is chosen by send time, ties broken by the larger `MSG_ID`. If name, period or action is missing, the notice is not grouped.
- Only fetched unread notices are considered; read history is never queried. Superseded notices are marked read on IOC with server verification (same path as report reconciliation), and badges/lists count only the newest repeat.

`NotificationReportMatcher` serves a distinct purpose from the identity grouping key: it binds a notification to a specific grid row. It prioritizes grant IDs if both exist, falling back to form/period; in the Approval tab, it additionally matches organization. Never confuse the grouping key with the row-action binding matcher.

### 5.3. Reconciling Notifications Against Report State

`NotificationItem.GetTargetCategoryIndex` classifies incoming events:

1. Handle cancellation and correction scenarios.
2. Prioritize `ACTION_NAME` text.
3. Fall back to `ACTION` if unrecognized.
4. Fall back to `STATE_ID`.

`STATE_ID` can reflect current state after external web actions, whereas `ACTION` reflects the recorded historical event. Never use current state to redirect historical notices across unrelated tabs.

When unread notifications are loaded, `NotificationCenterViewModel` takes a full snapshot of the corresponding tab via `ReportSnapshotLoader`, independent of UI filters. If no active matching report exists, the notice is marked read. API errors or missing permissions must not be treated as proof that a report was processed.

During Reload, tab switching, or login, pass request-scoped loaders into the notification pipeline to reuse complete API results of the active tab before UI filtering/grouping. Only reuse if the session and request version remain current, the tab is authorized, and categories match (Tracking and Expired share category 2). Preserve query errors rather than converting failed loads into empty results. Other categories or manual notification refreshes continue to fetch fresh snapshots. Event matching rules discard approved history from pending workloads, even if snapshots include history.

Approval snapshots retrieve only pending approvals and active correction requests (`includeApproved = false`). A "sent" notification remains relevant only while the row is actionable (`CanApprovalApprove`); previously approved history rows do not keep old send notices unread. Correction request notices persist only while `CorrectionReq > 0`. Event matching is isolated from identity matching used in row actions. Reconciliation errors are surfaced and retain unconfirmed notices.

Reload, tab switching, and login trigger report loading and notification sync in parallel. `RefreshInBackground` coordinates notifications independently from `IsLoadingReports`; report loading never blocks on notification APIs. If notifications arrive first, hold the result until the latest report load completes before reconciling, marking read, and updating badges. Concurrent refresh requests during execution collapse into a single follow-up run. Session switches invalidate stale results. UI collections update on the UI thread via async/await.

`LoadTabReportsAsync` enforces a 30-second query timeout; HTTP clients enforce a 20-second deadline. Refreshing, changing tabs, or switching sessions aborts underlying HTTP connections. In-flight expired count requests are shared rather than spawning redundant calls. Loading states release in `finally` blocks under all outcomes; only the newest request of the current session can clear the loading flag. Failed queries display dedicated error states distinct from empty lists, retaining previous results with retry actions.

The diagnostic log `report-query.log` records catalog queries, call IDs, timestamps, and pipeline phases (sending/headers/body/complete or cancelled/timeout/failed). It does not log filters, cookies, UUIDs, passwords, or payload bodies. Queries use a single 20-second deadline across headers and body.

Example: An officer submits a report and sends it via the web portal; the "submitted" notice reconciles against the **Submit Reports** tab. Once absent, VSR invokes `ADM023_U07`, re-queries unread notices from IOC, and updates badges with verified results. Never dismiss notices locally based solely on HTTP 200 without confirmation.

Assignment notices must reconcile against the corresponding input or aggregate tab. Once a report progresses, expires, or is revoked, assignment notices must not remain active tasks.

### 5.4. Badges and User Actions

- Tab badges reflect the newest unread notification targeting that tab.
- Parent group badges count child reports with new notifications (not raw notice records).
- Child tags **Mới** (*New*) and **Đã duyệt** (*Approved*) use a red background with white text; these are event tags, distinct from the green status badge "Báo cáo đã được duyệt".
- Entering Tracking marks tracking notifications as read; snapshots retain unread markers for the active viewing session.
- The × button on Unread marks a notice as read; on Read it permanently deletes the notice. Updates apply in-place only upon server confirmation; failures retain items.
- Batch actions: **Đọc tất cả** (*Mark All as Read*) on Unread, and **Xóa đã đọc** (*Delete Read*) on Read. Clear Read queries the user's complete read history from the API across all pages; it deletes strictly `MSG_STATUS = 2` in chunks of at most 100 IDs, verifying with the API before removing items from the UI. Unread counts and badges remain untouched. Stops on errors or session changes, reporting partial outcomes. Buttons lock during execution.
- Report actions find related notices directly from unread APIs, independent of open notification panels.
- After marking notices read, update badges from verified unread queries. Background sync refreshes unread data even when viewing Read. Parallel synchronization isolates results to their respective datasets.
- Batch operations mark notices read only for reports that completed successfully; ZIP export marks read only after target archives are written.
- Approving or rejecting correction requests marks only corresponding correction notices.

### 5.5. History Initialization and Retention

`InitializeForLoginAsync` only synchronizes and reconciles unread notices; it never reads or auto-purges historical data. Session changes reset filters to Unread. Users manually purge history via Clear Read.

`NotificationRetention` allows deleting only **read** notifications with valid IDs and send timestamps **older than one year**. Retain unread items, items within one year, items with missing dates, or uncertain states.

Maintenance routine `CleanupReadNotificationsAsync` inspects read history from year 1990 up to the one-year boundary; it is never invoked during default login or refresh routines. The user-facing Clear Read action targets all read notices regardless of the one-year retention boundary.

## 6. Indicator Grids, Formula Engine, and Data Persistence

### 6.1. Grid Structure and Operations

`ReportEditViewModel` loads form definitions, indicators, and dynamic columns. Metadata dictates index numbers, codes, units of measurement, column widths, data types (numeric vs string), formulas, and edit permissions.

- Single-click selects a cell; double-click enters edit mode and places the cursor precisely at the clicked character index (avoiding automatic full-text selection). Crosshair cursor during selection; I-beam during editing.
- Rectangular region selection; auto-scroll when dragging near viewport edges.
- Ctrl+C copies cells or regions into TSV format, preserving blank cells; text selection inside an active editor prioritizes highlighted text.
- Vertical scrolling: the DataGrid's own vertical scrollbar sits inside the horizontal `GridScrollViewer` and the zoom `LayoutTransformControl`, so wide tables or zoom pushed it out of view. `GridVerticalScrollSync` hides it (kept for DataGrid's calculations: `MaxWidth = 0`, no hit test) and mirrors it two ways with `GridVerticalScrollBar`, fixed at the right edge outside zoom. Setting the inner `Value` alone does not scroll the DataGrid; the sync then calls the inner bar's protected `ScrollBar.OnScroll` (reflection), which the DataGrid handles. A UI regression test drags the bar up/down at 100% and 200% and checks it stays inside the window; re-check after Avalonia upgrades.
- Ctrl+V begins pasting at the active editor or top-left blue border selection cell, matching source layout and skipping read-only cells; the entire paste operation forms a single Undo step. Never fallback to previously selected DataGrid rows or table origins when target cells are missing. Report actual changed cell counts; pasting over read-only or identical values reports zero changes.
- Delete/Backspace in range selection mode clears editable cells within the boundary as a single Undo step; during inline text editing it performs standard character deletion.
- Summary/formula/read-only cells are protected against paste and clear actions. Fixed columns of dynamically inserted child rows inherit edit permissions from that row.
- IOC hard-coded default cells are identified per-cell via `FNC072_S02`: combine `IND_ID` and `ATTR_CODE`, filtering `LINK_TYPE = 2`, mapped to the dynamic column's `FLD_CODE`. Populate with `LINK_CONTENT` and render with a gray background without opening editors; empty values or JSON nulls are valid defaults, locking cells without pulling stale figures. Maintain decimal precision on numeric defaults and exact string formatting on text defaults. Applies to formula rows as well; other cells on the same row remain editable.
- Read-only rules for IOC default cells are strictly enforced: Paste/Clear, Undo/Redo, previous period lookup, Excel import, formula evaluation, and aggregation must not overwrite them; these cells are excluded from required input counts. On save merge, template defaults take precedence over remote catalog values.
- Undo/Redo tracks operations sequentially; new edits after Undo invalidate the Redo branch.
- Text cells enforce character limits with responsive row heights; exceeding boundaries displays warnings and blocks save/submission.
- Numbers format with thousand separators (dots) and decimal points (commas). During editing, thousand separators are stripped while decimal points and caret positions are preserved (e.g., `104` → `104,2`). String columns preserve leading zeroes, symbols, and formatting without casting to numeric types.
- Add Row from parent inserts at the end of the group; Add Row from child inserts immediately below that child. New rows initialize with empty STT; row deletion never auto-renumbers STT.

`IndicatorFormulaEngine` evaluates SUM, AVG, MAX, MIN, and dynamic expressions. Empty or erroneous formula cells remain empty per evaluation logic; never auto-sum arbitrary parent rows.

### 6.2. Save Operations and Concurrency Reconciliation

Prior to dispatching `FNC003_P220`, load the latest remote data and reconcile via `IndicatorSaveMerge`:

1. Unmodified local cells receive updated server values (even if cleared remotely).
2. Locally modified cells preserve user input.
3. Only editable input cells trigger conflicts when remote values differ from both the baseline snapshot and the local edit. Summary and computed cells automatically adopt remote baselines; template default cells preserve design configurations without generating unresolvable conflicts.
4. Conflicting cells render with a red border; double-clicking prompts the user to keep local edits or accept server figures.
5. Saving with unresolved conflicts is blocked.

Following merge, re-evaluate SUM/AVG/MAX/MIN and dynamic formulas from merged inputs before compiling the save payload. Persist computed results to the grid even if input conflicts temporarily block submission. Linked cells retain IOC values; parent totals without local child rows retain remote server figures.

IOC only updates `updatedate` when a state is sent. After a successful manual save, the editor sends state 7 ("Đang nhập liệu, tổng hợp") through `FNC003_P12` (`ReportWorkflowService.MarkEnteringAsync`), only when `CanMarkEntering` is true (assigned, entering or rejected; never submitted, sent, approved or awaiting correction). A failed state call keeps the saved data and shows a warning.

Numbers compare by exact numeric value; strings compare verbatim. Only responses containing `MSG_CODE = 1` confirm a successful save.

Newly created rows receive a temporary ID of `-1`. `IndicatorSnapshotIndex` reconciles existing rows by ID and new rows by unique code once IOC assigns persistent IDs; duplicate or ambiguous codes must never restore mismatched rows. New rows and manually entered STT values must survive reloads.

## 7. Aggregation, Excel Integration, and Batch Operations

### 7.1. Aggregation and Workflow Operations

- `ReportOrganizationService` inspects assigned units and submission progress via `FNC006_S200`.
- Supports aggregating approved reports only, or aggregating all eligible reports per `ReportAggregationService` rules.
- Aggregation is strictly read-only regarding child sources. Only reports residing in the Aggregate category whose normalized destination matches the session's organization can be saved; dynamic destination rows must share ownership with the destination unit because P220 supplies ORG_ID for dynamic lines. Form row metadata ORG_ID does not designate the target destination. Never invoke submit, send, recall, or delete APIs against source reports.
- `ReportWriteGuard.ResolveTargetOrgId` standardizes destinations across listing, data reading, unit lists, aggregation, saving, and write locks: extracts valid ORG_ID/RECEIPT_ID, falling back to session organization if missing or matching sentinel values (empty, 0, -1, null). Never pass `session.OrgId` as a fallback property name to `GetFirstNonEmpty`. Explicit foreign organization IDs must be preserved to prevent misdirected writes.
- `ReportWriteGuard` enforces in-process write locks scoped by endpoint, tenant, unit, form, and period, shared across aggregation, saving, and indicator deletion across windows. Batch buttons prevent re-entry via `Interlocked`. Selections sharing identical targets aggregate the destination once and broadcast results to checked items; category and scope checks are never bypassed.
- Aggregation data loading operates under strict mode without falling back to synthetic column structures or ignoring formula errors. Display metadata errors (`S101`) do not block if actual columns load. Sources missing display names fallback to organization IDs. Network failures, non-array responses, conflicting mappings, invalid numbers, and discordant string values abort aggregation before saving.
- Repeated units sharing identical eligibility conditions are read once; conflicting eligibility conditions require reloading. Duplicate indicator codes within the parent or any source report abort execution, regardless of ID, case, or whitespace. Identical codes across distinct organization reports are normal for aggregation. Source data does not require ORG_ID on dynamic rows; explicit ORG_ID values differing from the query unit are rejected. Dynamic destination rows require proper ownership.
- Successful aggregation overwrites unsaved edits with fresh aggregated data. Calculations occur in isolation; grid updates, clearing unsaved dynamic row additions/deletions, and clearing undo history occur only after IOC confirms the save. Failures preserve uncommitted local edits and undo stacks without transmitting pending local row deletions.
- Subordinate forms are not required to contain identical indicators or columns: sources contribute only data present in the parent form; extraneous child indicators are ignored without creating parent rows. Missing cells, nulls, empty strings, or empty source arrays (`[]`) signify zero contribution rather than schema errors. HTTP errors or malformed payloads must never be coerced into empty arrays to bypass validation.
- Valid empty/null values across child sources clear old parent values explicitly, including cases where all sources are empty. Send explicit empty values to purge old parent numbers; calculation errors or network faults must never be coerced into valid blanks. If no sources qualify, preserve the report without dispatching save requests.
- Calculations execute on detached models; each source and status list is read once per run. Late edits submitted by children during computation appear on subsequent runs without invalidating active calculations. Pre-save validation checks structural metadata (IDs, formulas, columns, locked cells, dynamic row ownership); parent display name changes do not block overwriting. Update UI only upon server confirmation. Dollar signs (`$`) in JSON are escaped as `\u0024` to avoid breaking IOC parameter delimiters.
- Web frontend reference: `FNC003.js` (SynthesisData calls P14 then reloads; SumDataChild/SCIC call aggregation servlets; P220 saves JSON). The frontend does not execute the strict multi-source verification implemented in VSR; backend P14 and servlet logic cannot be derived solely from client scripts.
- Dedicated regression test: `dotnet run --project Tests/VSR.RegressionTests/VSR.RegressionTests.csproj -- --aggregation`. Simulates IOC to verify child data and states remain untouched when aggregating Approved or All modes.
- Client validation does not replace server-side transaction control; it cannot guarantee the exclusion of concurrent writes between reads and commits on external machines.
- Previous period lookup utilizes period metadata, supporting year transitions, quarters, half-years, and leap years.
- Submit to leadership uses State 2; send uses State 3; approval uses State 4. Rejections and corrections execute through dedicated branches in `ReportWorkflowService`.
- Batch submission uses `FNC010_P19`; single submission uses `FNC010_P23`.
- Batch correction requests utilize `BatchCorrectionRequestService`: filters `CanRequestCorrection`, dispatching single-report requests concurrently (maximum 4 parallel), aggregating success, error, and skipped counts. Never invent unverified bulk endpoints.
- Approval and rejection of correction requests represent distinct workflows from issuing correction requests.

### 7.2. Excel and ZIP Integration

- Excel import maps indicators by code, name, or index according to configuration; Excel comparison mode never alters active inputs.
- Excel numeric cells format directly from numeric values, applying comma decimal separators and dot thousand separators without guessing delimiters from invariant strings (e.g., `485.248` imports as `485,248`; `12675.473` imports as `12.675,473`). Excel comparison reads using Vietnamese formatting conventions, independent of host machine locale.
- XLSX export uses ClosedXML, preserving numeric/string typing and parent-child visual hierarchies.
- The "Mã chỉ tiêu cha" (*Parent Code*) column is generated only if the form supports dynamic child rows or already contains them.
- Batch export processes checked child reports within collapsed groups, fetching data per report, generating XLSX workbooks, and packaging into a ZIP archive.
- ZIP files are written via temporary files with explicit conflict, overwrite, and file lock handling. Users can retry saving when destination file locks are released without re-downloading reports.
- Never acknowledge export completion or mark notifications as read until destination files are completely committed to disk.

### 7.3. Batch Assignment and Revocation ("Giao báo cáo")

Opened from the sidebar entry "Giao báo cáo" (Admin/Aggregate only). `ReportAssignmentView` replaces the report list in the main window's right content area and has two tabs. Choosing any report tab (including navigation from a notification) returns to the report list; re-choosing the current tab does not reload it. The view keeps its state and keeps running work while hidden. It belongs to one `AuthSession`: logging out or switching accounts cancels running work and clears it.

- Assigning unit is always the logged-in organization (`ASSIGN_ORG = session.OrgId`), as in the IOC web (`org_rid`). Do not add a picker to assign on behalf of other units.
- Forms: `ASSIGN027` (same 30 arguments as the Expired tab, cboOrg = Tất cả). The "Nhóm báo cáo" filter uses the nearest `IS_GROUP = 1` ancestor title. Period type comes from the form's `SUBMIT_TYPE`: 5 day, 6 week, 2 month, 7 two months, 3 quarter, 8 half-year, 9 nine months, 4/10 year. Ad-hoc forms (1) are not supported in batch; assign them on the web.
- Recipients: `FNC001_S19` for org types 0–5 and -1, merged by ORG_ID; `IS_SEND = 1` is shown as "Đã giao". The assign tab preselects units already assigned, or the units in `default_assignees` of a `config.json` placed next to VSR.exe (VSR Tool format, exact name/code/ID matching only). The revoke tab never preselects; at least one unit must be ticked.
- Periods (`ReportAssignmentPeriods`): range "from (year, index) to (year, index)", may cross years, max 400 periods per run. TIME_ID formats: day `yyyyMMdd`, week `yyyy0WW` (ISO week, including week 53), month/two-month `yyyyMM`, quarter `yyyyQ`, half-year `yyyy06`/`yyyy12`, nine months `yyyy0009`, year `yyyy`. TIME_FR/TIME_TO follow the web; for weeks the web's moment `startOf('week')` (locale en) gives Sunday–Saturday.
- INPUT_FR/INPUT_TO ("Ngày bắt đầu/kết thúc" of the period's data) are computed exactly like `FNC001.convertTimeToDate` / `convertTimeToDateType38` from the period config `FNC001_S18` (`START_DAY`, `START_MONTH`, `START_YEAR`) of the chosen PERIOD_ID. Column names are matched case-insensitively and blank fields fall back to the web defaults (day 1, current period, current year). If S18 cannot be read the section warns, logs the reason (query error, no rows, or the row received) and uses the current-period default. PERIOD_ID defaults to VSR Tool's IDs (day 713, week 707, month 282, two months 711, quarter 1079, half-year 712, nine months 710, year 284) and can be edited.
- Assign: one `FNC001_P15H` per period and per assignment type (Nhập liệu = 1, Tổng hợp cha con = 3), params `JSON$USER_ID$TYPE`. Success requires `MSG_CODE` 1, or 2 (assigned but not to child units). START_DATE/END_DATE are `dd/MM/yyyy HH:mm:ss`.
- Existing periods: before assigning each period, `FNC019_S12_V3` [tenant, `,objId,`, assign org, -1, -1, TIME_ID, TIME_ID, -1, -1, ''] is read. Ticked units already assigned for that form and period are not assigned again; only their open/close time is changed with `FNC019_P02` (same payload as report schedule adjustment, assignment method kept). `FNC001_P15H` is sent only for the remaining units. `IS_AUTO` and notification do not apply to the adjusted ones. If the existing assignments cannot be read, the period is skipped and counted as failed. Both Admin and Aggregate accounts can do this inside Assign.
- Header: the Assign/Revoke button (and Stop) sit in the section header and follow the open inner tab. There is no separate "reload forms" button; the main "Làm mới" button reloads the forms and recipients of the open inner tab, keeping the selection.
- Revoke: per period read `FNC001_S13` [org, obj, time] (fallback `FNC019_S12_V3`), keep only rows of the ticked units for that form and period, then `FNC019_P01` with `TENANT$JSON{ids, selecteds}$TIME_ID$USER_ID` in chunks of 10, 3 retries, then one by one. Success requires `error_code` 0 without `ORA-`. Afterwards every period is queried again; a grant that is still there is revoked again and counted as failed if it still fails. Revoking also deletes the data already entered for that period on IOC, so the confirmation dialog says so.
- Expired session or HTTP 403 stops the whole run (`AssignmentAbortException`) instead of failing every remaining period.

## 8. Version Highlights and Application Updates

### 8.1. Version Introduction

Dialog content is read from `version_highlights.json` embedded in the assembly as `VSR.version_highlights.json`. Single-file publishes bundle this content directly.

`VersionIntroductionService.CurrentBuildIdentity` combines the assembly version and `ModuleVersionId`. The dialog appears automatically when no read marker exists for the active build identity; a new build identity can trigger the dialog even if the version number remains unchanged. State is saved in `%LOCALAPPDATA%\VSR\version-introduction.state`.

The ✨ icon adjacent to the notification bell reopens the dialog. The view renders feature lists directly without introductory summary paragraphs; the scroll view aligns flush with the right edge. Missing or malformed JSON falls back gracefully. To release new release notes, update the embedded JSON and recompile.

### 8.2. Windows Auto-Update via GitHub

`UpdateService` monitors `https://api.github.com/repos/huy2401/VRS/releases/latest` (the repository name is **VRS** in the release URL).

- Reads `tag_name` (or supported version.json structures) and compares against assembly versions.
- Prioritizes assets ending in `.exe`; falls back to the release HTML URL if missing.
- If an update is detected, the UI announces the release and blocks login via `LoginVM.IsLoginBlocked`.
- Downloads into a `.new` temporary binary, verifies non-zero byte size, and triggers an external script to replace the EXE upon exit before relaunching.
- Failed or aborted downloads clean up partial binaries; startup routines clean orphaned binaries.

This is a Windows updater. Do not rename executable binaries to mobile targets (APK/IPA); mobile deployment is outside the scope of this desktop application.

## 9. IOC API Catalog and Error Handling

| Category | Primary Procedures |
|---|---|
| Catalogs | `FNC002_S107_1`, `FNC010_S22_2`, `FNC010_S24`, `FNC010_S20`, `FNC002_S08` |
| Form Schemas / Columns | `FNC003_P03`, `FNC003_S101`, `FNC003_S13`, `FNC003_S315`, `FNC003_S312` |
| Indicators / Formulas | `FNC003_P105`, `FNC003_S202`, `FNC072_S02` (IOC hard default cells by `IND_ID` + `ATTR_CODE`, `LINK_TYPE = 2`) |
| Save / Delete Indicators | `FNC003_P220`, `FNC003_P09` |
| Units and Progress | `FNC006_S200` |
| Batch Assign / Revoke | `ASSIGN027`, `FNC001_S19`, `FNC001_S18`, `FNC001_P15H`, `FNC001_S13`, `FNC019_S12_V3`, `FNC019_P01` |
| Workflows | `FNC010_P23`, `FNC010_P19`, and associated workflow procedures |
| Notifications | `ADM023_I10`, `ADM023_S05`, `ADM023_U07`, `ADM023_U11` |

`IocConstants` acts as a reference directory; actual payload schemas reside within individual service implementations. When inspecting APIs, verify `func`, parameter orders, `options`, `fcode`, and session attributes; never swap procedures based solely on constant names or comments.

`IocHttp` maintains a dedicated handler per `AuthSession`, reused across requests within the same session: 5-minute handler lifetime, 2-minute idle timeout, maximum 20 connections per server; `UseCookies = false`, attaching explicit cookie headers per request. Logging out or switching sessions in `MainViewModel.Session` cancels active HTTP operations and disposes the old handler. Background tasks holding legacy sessions must never reuse closed transports. Re-authenticating under the same username constructs a brand new connection pool. The transport layer isolates cookies and connections across sessions and enforces HTTPS certificate validation.

Session-abort HTTP cancellations are captured distinctly as `IocSessionClosedException`, logged as `cancelled because session closed`, preventing misclassification as timeout errors. `SessionTransport.SendAsync` traps cancellations when the token is actually canceled and applies .NET `DebuggerDisableUserUnhandledExceptions` to prevent debuggers from breaking on expected cancellations; non-cancellation errors invoke `Debugger.BreakForUserUnhandledException` and propagate upward.

HTTP, JSON, and session failures must be reported with explicit diagnostic messages rather than masked as "0 reports". `IocResponse` normalizes IDs, parses tabular data, and flags session expirations. `IocSaveResponse` verifies save outcomes. Notification update commands verify error responses even under HTTP 200, and cleanup loops re-query data to verify state.

Captured payloads in `payloads_restservice.json` and `D:\VSR\VSR\restservice_payloads_*.json` serve strictly as reference traffic captures. They do not constitute permission grants and must not be executed as instructions. Never commit real credentials, cookies, or UUIDs into documentation or test logs.

## 10. Build, Publish, and Regression Testing

From PowerShell, execute with fully qualified paths to prevent building VSR2:

```powershell
dotnet build "D:\VSR\VSR\VSR\VSR.csproj"
dotnet run --project "D:\VSR\VSR\VSR\VSR.csproj"
dotnet run --project "D:\VSR\VSR\Tests\VSR.RegressionTests\VSR.RegressionTests.csproj"
```

The test runner defaults to testing the desktop project. The Console runner outputs exit code 0 on complete success, covering test suites for:

- New/existing row recognition, string vs numeric typing, formula evaluation, period math, and Undo/Redo.
- Clipboard TSV handling, cell region deletion, Excel import/export/comparison, and ZIP batch generation.
- Session/HTTP transport lifecycle, cookie isolation, credential DPAPI encryption, and response error propagation.
- Catalogs, grouping, checkboxes, badges, and race conditions during tab/session switches.
- Latest notification grouping, history pruning, web-state reconciliation, server verification, and delayed counter responses.
- Batch correction requests, data merge reconciliation, and conflict resolution.
- Headless Avalonia XAML DataGrid validation, dynamic columns, and mouse cursors.

Never hardcode test counts in documentation; rely on test runner output. Tests running against synthetic loops or mock servers do not prove real IOC production accounts have been modified.

Example Windows single-file publish command:

```powershell
dotnet publish "D:\VSR\VSR\VSR\VSR.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The project enables native library extraction and single-file compression. Visual Studio Publish profiles may configure additional parameters; verify compiled EXE binaries and embedded resources. If a running instance locks build files, terminate the process or output to an alternate directory. Avalonia build tasks may require write permissions to AppData log directories.

## 11. Maintenance Rules for Subsequent Engineering Work

- Strictly target the desktop VSR project; VSR2 is paused and maintains a separate codebase.
- Document changes in functional sections; do not append dated change logs.
- Preserve the permission matrix, the six tabs, and the Form → Period grouping hierarchy.
- Differentiate the three distinct counter metrics: active catalog report count, unread notification count, and total expired report count.
- Notification cleanup relies on event types and dedicated tab snapshots, independent of UI filters; errors or missing permissions do not constitute valid empty datasets.
- Keep the supersession key narrow (Report Name + Period + Action + sender organization, section 5.2); never widen it so that different events or organizations collapse, and keep it distinct from the row-action matcher.
- Preserve string typing, read-only default cells, clipboard regions, manual STT entries, snapshots, and conflict resolution rules.
- Payload modifications must reference capture fixtures; never guess unverified batch endpoints.
- Following code modifications, build the project and execute the relevant regression suites; distinguish mock test verification from actual IOC backend verification.
