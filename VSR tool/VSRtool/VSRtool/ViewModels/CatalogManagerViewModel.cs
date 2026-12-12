using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VSRtool.Models;
using VSRtool.Services;

namespace VSRtool.ViewModels;

public class CatalogManagerViewModel : ViewModelBase
{
    private readonly ApiService _apiService;
    private AuthSession? _session;
    private CancellationTokenSource? _cts;

    // Catalog Type selection
    private ObservableCollection<KeyValuePair<string, string>> _catalogTypes = new();
    private KeyValuePair<string, string> _selectedCatalogType;
    private string _customObjId = "15824";

    // Tree nodes
    private ObservableCollection<CatalogNodeItem> _rootNodes = new();
    private List<CatalogNodeItem> _allFlatNodes = new();
    private int _totalItemsCount = 0;
    private int _checkedItemsCount = 0;

    // UI state & logs
    private bool _isLoadingTree = false;
    private bool _isDeleting = false;
    private string _logText = string.Empty;

    public CatalogManagerViewModel(ApiService apiService)
    {
        _apiService = apiService;
    }

    #region Properties

    public ObservableCollection<KeyValuePair<string, string>> CatalogTypes
    {
        get => _catalogTypes;
        set => SetProperty(ref _catalogTypes, value);
    }

    public KeyValuePair<string, string> SelectedCatalogType
    {
        get => _selectedCatalogType;
        set
        {
            if (SetProperty(ref _selectedCatalogType, value))
            {
                CustomObjId = value.Value ?? string.Empty;
            }
        }
    }

    public string CustomObjId
    {
        get => _customObjId;
        set => SetProperty(ref _customObjId, value);
    }

    public ObservableCollection<CatalogNodeItem> RootNodes
    {
        get => _rootNodes;
        set => SetProperty(ref _rootNodes, value);
    }

    public int TotalItemsCount
    {
        get => _totalItemsCount;
        set => SetProperty(ref _totalItemsCount, value);
    }

    public int CheckedItemsCount
    {
        get => _checkedItemsCount;
        set => SetProperty(ref _checkedItemsCount, value);
    }

    public bool IsLoadingTree
    {
        get => _isLoadingTree;
        set => SetProperty(ref _isLoadingTree, value);
    }

    public bool IsDeleting
    {
        get => _isDeleting;
        set => SetProperty(ref _isDeleting, value);
    }

    public string LogText
    {
        get => _logText;
        set => SetProperty(ref _logText, value);
    }

    #endregion

    public async Task InitializeAsync(AuthSession session)
    {
        _session = session;
        WriteLog("Đang tải danh sách danh mục chỉ tiêu từ API...");

        try
        {
            var types = await _apiService.FetchCatalogTypesAsync(session);
            CatalogTypes = new ObservableCollection<KeyValuePair<string, string>>(types);
            if (CatalogTypes.Count > 0)
            {
                SelectedCatalogType = CatalogTypes.First();
            }

            WriteLog($"✅ Đã tải xong danh sách danh mục ({types.Count} danh mục). Hãy bấm 'Tải danh mục' để tải cây chỉ tiêu.");
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi khởi tạo danh mục: {ex.Message}");
        }
    }

    public async Task LoadCatalogTreeAsync()
    {
        if (_session == null)
        {
            WriteLog("❌ Lỗi: Phiên đăng nhập không hợp lệ.");
            return;
        }

        if (string.IsNullOrWhiteSpace(CustomObjId))
        {
            WriteLog("⚠️ Vui lòng nhập hoặc chọn OBJ_ID danh mục.");
            return;
        }

        IsLoadingTree = true;
        WriteLog($"Đang tải cây chỉ tiêu cho OBJ_ID={CustomObjId}...");

        try
        {
            var roots = await _apiService.FetchCatalogTreeAsync(_session, CustomObjId);
            RootNodes = new ObservableCollection<CatalogNodeItem>(roots);

            // Collect all flat nodes and listen to selection changes
            _allFlatNodes.Clear();
            foreach (var r in roots)
            {
                CollectFlat(r, _allFlatNodes);
            }

            TotalItemsCount = _allFlatNodes.Count;
            UpdateCheckedCount();

            WriteLog($"✅ Tải thành công cây chỉ tiêu: {TotalItemsCount} mục, {roots.Count} nhóm gốc.");
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi tải cây chỉ tiêu: {ex.Message}");
        }
        finally
        {
            IsLoadingTree = false;
        }
    }

    private void CollectFlat(CatalogNodeItem node, List<CatalogNodeItem> list)
    {
        list.Add(node);
        node.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CatalogNodeItem.IsChecked))
            {
                UpdateCheckedCount();
            }
        };

        foreach (var child in node.Children)
        {
            CollectFlat(child, list);
        }
    }

    private void UpdateCheckedCount()
    {
        var checkedSet = GetCheckedAndDescendants();
        CheckedItemsCount = checkedSet.Count;
    }

    public void SelectAll()
    {
        foreach (var r in RootNodes)
        {
            r.SetCheckedInternal(true, cascadeDown: true, cascadeUp: false);
        }
        UpdateCheckedCount();
    }

    public void DeselectAll()
    {
        foreach (var r in RootNodes)
        {
            r.SetCheckedInternal(false, cascadeDown: true, cascadeUp: false);
        }
        UpdateCheckedCount();
    }

    public void ExpandAll()
    {
        foreach (var n in _allFlatNodes) n.IsExpanded = true;
    }

    public void CollapseAll()
    {
        foreach (var n in _allFlatNodes) n.IsExpanded = false;
    }

    public List<CatalogNodeItem> GetCheckedAndDescendants()
    {
        var checkedRoots = _allFlatNodes.Where(n => n.IsChecked).ToList();
        var ordered = new List<CatalogNodeItem>();
        var visited = new HashSet<string>();

        foreach (var node in checkedRoots)
        {
            var descendants = node.GetAllDescendantsBottomUp();
            foreach (var d in descendants)
            {
                if (visited.Add(d.FieldId))
                {
                    ordered.Add(d);
                }
            }
        }

        return ordered;
    }

    public async Task DeleteCheckedNodesAsync()
    {
        if (_session == null)
        {
            WriteLog("❌ Lỗi: Phiên đăng nhập không hợp lệ.");
            return;
        }

        var toDelete = GetCheckedAndDescendants();
        if (toDelete.Count == 0)
        {
            WriteLog("⚠️ Vui lòng tích chọn ít nhất một chỉ tiêu để xóa.");
            return;
        }

        IsDeleting = true;
        _cts = new CancellationTokenSource();

        try
        {
            await _apiService.DeleteCatalogNodesAsync(
                _session,
                toDelete,
                WriteLog,
                _cts.Token
            );

            // Reload tree after deletion
            await LoadCatalogTreeAsync();
        }
        catch (Exception ex)
        {
            WriteLog($"❌ Lỗi thực thi xóa: {ex.Message}");
        }
        finally
        {
            IsDeleting = false;
        }
    }

    public void CancelDelete()
    {
        _cts?.Cancel();
    }

    public void ClearLog()
    {
        LogText = string.Empty;
    }

    public void WriteLog(string message)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        LogText += $"[{time}] {message}\n";
    }
}
