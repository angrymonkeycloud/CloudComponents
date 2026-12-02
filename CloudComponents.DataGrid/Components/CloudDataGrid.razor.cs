using AngryMonkey.CloudComponents.DataGrid.Models;
using CloudIcons.Icons;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Globalization;

namespace AngryMonkey.CloudComponents.DataGrid.Components;

/// <summary>
/// Single entry point for the full grid experience.
/// Composes <see cref="CloudDataGridHeader"/> (optional), <see cref="CloudDataGridBody"/>,
/// and <see cref="CloudDataGridFooter"/> internally.
///
/// Owns all data-fetching state (loading, searching, pagination, sort, error/empty
/// messages) via the <see cref="DataProvider"/> callback, or from <see cref="Rows"/> the page already has.
/// </summary>
public partial class CloudDataGrid : IAsyncDisposable
{
    #region Parameters

    /// <summary>When set, renders a <see cref="CloudDataGridHeader"/> above the table.</summary>
    [Parameter] public CloudDataGridHeaderOptions? Header { get; set; }

    [Inject] private IJSRuntime JS { get; set; } = default!;

    /// <summary>Column definitions, in display order.</summary>
    [Parameter] public List<CloudDataGridColumn> Columns { get; set; } = [];

    /// <summary>
    /// Called whenever the grid needs data — on initial load, page change, sort change,
    /// or search change. Return <see cref="CloudDataGridDataResult.ErrorMessage"/> to surface
    /// a soft error instead of rows.
    /// </summary>
    [Parameter] public Func<CloudDataGridDataRequest, Task<CloudDataGridDataResult?>>? DataProvider { get; set; }

    /// <summary>
    /// The rows, when the page already has them (instead of <see cref="DataProvider"/>): the grid sorts, searches and
    /// pages them itself, and shows them again whenever a new list is given. Build them with
    /// <see cref="CloudDataGridRow.For{TItem}"/> over columns made with <see cref="CloudDataGridColumn.For{TItem}"/>.
    /// </summary>
    [Parameter] public IReadOnlyList<CloudDataGridRow>? Rows { get; set; }

    /// <summary>
    /// Called when a row is clicked anywhere outside its own controls - to open what it is about. A control in a cell
    /// that should not open the row stops the click itself (<c>@onclick:stopPropagation</c>).
    /// </summary>
    [Parameter] public EventCallback<CloudDataGridRow> OnRowClick { get; set; }

    /// <summary>Shows the footer - the range shown and the pager - under the rows. Off for a list whose page already says how many there are.</summary>
    [Parameter] public bool ShowFooter { get; set; } = true;

    /// <summary>Shows the column head (labels, sorting, resizing). Off for a short list whose rows say what they are.</summary>
    [Parameter] public bool ShowHead { get; set; } = true;

    /// <summary>Renders a checkbox column for row selection when true.</summary>
    [Parameter] public bool AllowSelection { get; set; }

    /// <summary>Ids of the currently selected rows. Supports two-way binding.</summary>
    [Parameter] public List<Guid>? SelectedRecords { get; set; }

    /// <summary>Raised whenever the selection changes.</summary>
    [Parameter] public EventCallback<List<Guid>> SelectedRecordsChanged { get; set; }

    /// <summary>Renders a drag handle on each row for reordering when true.</summary>
    [Parameter] public bool AllowReordering { get; set; }

    /// <summary>Raised after the user drops a dragged row at a new position.</summary>
    [Parameter] public EventCallback<CloudDataGridRowReorder> OnRowsReordered { get; set; }

    /// <summary>Raised when any button action is activated (row or header).</summary>
    [Parameter] public EventCallback<CloudDataGridActionEventArgs> OnActionClicked { get; set; }

    /// <summary>Explicit row actions merged with any from <see cref="Header"/>.</summary>
    [Parameter] public List<CloudDataGridAction>? RowActions { get; set; }

    /// <summary>Optional per-row filter; return false to hide an action on a specific row.</summary>
    [Parameter] public Func<CloudDataGridRow, CloudDataGridAction, bool>? ActionFilter { get; set; }

    /// <summary>Additional CSS class(es) appended to the root element.</summary>
    [Parameter] public string? CssClass { get; set; }

    /// <summary>Target of row links. Defaults to <c>_parent</c>.</summary>
    [Parameter] public string LinkTarget { get; set; } = "_parent";

    [Parameter] public string LoadingText { get; set; } = "retrieving data...";
    [Parameter] public string SearchingText { get; set; } = "searching...";

    /// <summary>Placeholder rendered for null cell values.</summary>
    [Parameter] public string EmptyCellText { get; set; } = "--";

    /// <summary>
    /// Displays complete cell text by allowing rows to grow and text to wrap.
    /// Defaults to false so rows remain fixed-height and overflowing text is truncated.
    /// </summary>
    [Parameter] public bool DisplayAllText { get; set; }

    /// <summary>Summary rows aligned to the data columns (for example, "Total" and a value).</summary>
    [Parameter] public List<CloudDataGridFooterRow> ColumnFooterRows { get; set; } = [];

    /// <summary>Keeps <see cref="ColumnFooterRows"/> visible at the bottom of the scrolling table.</summary>
    [Parameter] public bool FixedColumnFooter { get; set; } = true;

    /// <summary>Height reserved for the optional viewport-anchored note beneath each row.</summary>
    [Parameter] public double RowNoteHeight { get; set; } = 24;

    /// <summary>
    /// Always reserves note space. Enable this for infinite data when later pages may introduce notes,
    /// keeping the virtualization item size stable before those pages are loaded.
    /// </summary>
    [Parameter] public bool ReserveRowNoteSpace { get; set; }

    /// <summary>Shows row notes when rows provide them.</summary>
    [Parameter] public bool ShowRowNotes { get; set; } = true;

    /// <summary>Groups rows that provide category keys beneath category headers.</summary>
    [Parameter] public bool EnableRowCategories { get; set; } = true;

    /// <summary>Allows category headers created from row category keys to collapse and expand.</summary>
    [Parameter] public bool AllowCategoryCollapse { get; set; } = true;

    /// <summary>Category keys currently collapsed. Supports two-way binding.</summary>
    [Parameter] public HashSet<string>? CollapsedCategories { get; set; }

    [Parameter] public EventCallback<HashSet<string>> CollapsedCategoriesChanged { get; set; }

    /// <summary>Optional custom content for category headers.</summary>
    [Parameter] public RenderFragment<CloudDataGridCategoryContext>? CategoryHeaderTemplate { get; set; }

    /// <summary>Fixed row height in pixels. Overrides the <c>--cloudcomponents-grid-row-height</c> CSS variable.</summary>
    [Parameter] public double? RowHeight { get; set; }

    /// <summary>Number of body rows the grid is sized for (also the page size sent to <see cref="DataProvider"/>).</summary>
    [Parameter] public int? RowsPerPage { get; set; }

    /// <summary>
    /// How the body is sized vertically. <see cref="CloudDataGridHeightMode.FullHeight"/> (default)
    /// fills the parent container so only the row area scrolls, <see cref="CloudDataGridHeightMode.RowHeight"/>
    /// fixes it to <see cref="RowsPerPage"/> rows, and <see cref="CloudDataGridHeightMode.Auto"/> grows to fit
    /// content (optionally capped by <see cref="MaxHeight"/>).
    /// </summary>
    [Parameter] public CloudDataGridHeightMode HeightMode { get; set; } = CloudDataGridHeightMode.FullHeight;

    /// <summary>
    /// Maximum height in pixels applied when <see cref="HeightMode"/> is <see cref="CloudDataGridHeightMode.Auto"/>.
    /// Once content grows past this height the grid scrolls internally, matching <see cref="CloudDataGridHeightMode.FullHeight"/>.
    /// Ignored for the other height modes.
    /// </summary>
    [Parameter] public double? MaxHeight { get; set; }

    /// <summary>How the grid navigates between pages. Defaults to <see cref="CloudDataGridPagingMode.Pages"/>.</summary>
    [Parameter] public CloudDataGridPagingMode PagingMode { get; set; } = CloudDataGridPagingMode.Pages;

    /// <summary>Text of the load-more button when <see cref="PagingMode"/> is <see cref="CloudDataGridPagingMode.LoadMore"/>.</summary>
    [Parameter] public string LoadMoreText { get; set; } = "load more";

    /// <summary>Unmatched attributes (e.g. <c>data-*</c>) rendered on the root element.</summary>
    [Parameter(CaptureUnmatchedValues = true)] public Dictionary<string, object>? AdditionalAttributes { get; set; }

    #endregion

    #region Data state

    private CloudDataGridDataResult? _data;
    private bool _loading;
    private bool _searching;
    private string? _search;
    private CloudDataGridSort? _sort;

    private int PageSize => PagingMode == CloudDataGridPagingMode.None ? int.MaxValue : RowsPerPage ?? 30;

    // The rows last shown in local mode, so a new list (not the same one again) is shown again.
    private IReadOnlyList<CloudDataGridRow>? _shownRows;

    private string? DataMessage
    {
        get
        {
            if (_data?.ErrorMessage is { Length: > 0 } err)
                return err;

            if (_data != null && _data.Rows.Count == 0)
                return string.IsNullOrWhiteSpace(_search)
                    ? "No records."
                    : $"No records match \"{_search}\".";

            return null;
        }
    }

    protected override async Task OnInitializedAsync()
    {
        if (DataProvider is null && Rows is null)
            throw new InvalidOperationException("CloudDataGrid needs either a DataProvider or Rows.");

        InitExportContent();
        await RestorePreferencesAsync();
        _shownRows = Rows;
        await ExecuteAsync(page: 1, isAppend: false);
    }

    protected override async Task OnParametersSetAsync()
    {
        // Local rows: a new list replaces what is shown, keeping the search and sort the person chose.
        if (_data is not null && Rows is not null && !ReferenceEquals(Rows, _shownRows))
        {
            _shownRows = Rows;
            _data = LocalPage(new CloudDataGridDataRequest { Page = 1, PageSize = PageSize, Search = _search, Sort = _sort });
        }
    }

    /// <summary>The page of <see cref="Rows"/> a request asks for: searched in every cell, sorted by the column's values.</summary>
    private CloudDataGridDataResult LocalPage(CloudDataGridDataRequest request)
    {
        IEnumerable<CloudDataGridRow> rows = Rows ?? [];

        if (!string.IsNullOrWhiteSpace(request.Search))
            rows = rows.Where(row => row.Cells.Any(cell => (cell is CloudDataGridCell rich ? rich.Value : cell)?.ToString()?.Contains(request.Search, StringComparison.OrdinalIgnoreCase) == true));

        if (request.Sort is { } sort)
        {
            Func<CloudDataGridRow, object?> key = row => row.Cells.ElementAtOrDefault(sort.ColumnIndex) is CloudDataGridCell rich ? rich.Value : row.Cells.ElementAtOrDefault(sort.ColumnIndex);
            rows = sort.Direction == CloudDataGridSortDirection.Descending
                ? rows.OrderByDescending(key, CloudDataGridBody.CellComparer.Instance)
                : rows.OrderBy(key, CloudDataGridBody.CellComparer.Instance);
        }

        List<CloudDataGridRow> matching = [.. rows];

        // Rows the page already has are all given at once when the grid draws only those in view (InfiniteScroll) or
        // shows every one (None): selecting all then means all of them, not the ones scrolled past.
        int pageSize = request.PageSize <= 0 || PagingMode is CloudDataGridPagingMode.InfiniteScroll or CloudDataGridPagingMode.None
            ? Math.Max(matching.Count, 1)
            : request.PageSize;
        int skip = pageSize >= matching.Count ? 0 : (Math.Max(request.Page, 1) - 1) * pageSize;

        return new CloudDataGridDataResult
        {
            Page = request.Page,
            PageSize = request.PageSize,
            Total = matching.Count,
            Rows = [.. matching.Skip(skip).Take(pageSize)]
        };
    }

    private Task<CloudDataGridDataResult?> FetchAsync(CloudDataGridDataRequest request) =>
        Rows is not null ? Task.FromResult<CloudDataGridDataResult?>(LocalPage(request)) : DataProvider!(request);

    /// <summary>Reloads from page 1, clearing any active search and sort.</summary>
    public Task ReloadAsync()
    {
        _sort = null;
        _search = null;
        _data = null;
        return ExecuteAsync(page: 1, isAppend: false);
    }

    private async Task ExecuteAsync(int page, bool isAppend, bool isSearch = false)
    {
        _searching = isSearch;
        _loading = !isSearch && !isAppend;
        await InvokeAsync(StateHasChanged);

        CloudDataGridDataRequest request = new()
        {
            Page = page,
            PageSize = PageSize,
            Search = _search,
            Sort = _sort,
            IsAppend = isAppend,
            Total = _data?.Total ?? 0
        };

        CloudDataGridDataResult? result = null;

        try
        {
            result = await FetchAsync(request);
        }
        catch (Exception ex)
        {
            result = new CloudDataGridDataResult { ErrorMessage = ex.Message };
        }
        finally
        {
            if (result != null && isAppend && _data != null)
            {
                _data.Rows.AddRange(result.Rows);
                _data.Page = result.Page;
                _data.Total = result.Total;
                _data.ErrorMessage = result.ErrorMessage;
            }
            else
            {
                _data = result ?? new CloudDataGridDataResult { ErrorMessage = "Failed to load data." };
            }

            _loading = false;
            _searching = false;
            await InvokeAsync(StateHasChanged);
        }
    }

    private Task OnPageChanged(CloudDataGridPaginationType type)
    {
        if (_data == null) return Task.CompletedTask;

        if (type == CloudDataGridPaginationType.LeftArrow)
        {
            int prev = _data.Page - 1;
            return prev < 1 ? Task.CompletedTask : ExecuteAsync(prev, isAppend: false);
        }

        bool append = PagingMode is CloudDataGridPagingMode.InfiniteScroll or CloudDataGridPagingMode.LoadMore;
        return ExecuteAsync(_data.Page + 1, isAppend: append);
    }

    private async Task OnSortChanged(CloudDataGridSort sort)
    {
        _sort = sort;
        await SavePreferencesAsync();
        await ExecuteAsync(page: 1, isAppend: false);
    }

    private Task OnSearchChanged(string? query)
    {
        _search = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
        if (string.IsNullOrEmpty(PreferenceKey)) _sort = null;
        return ExecuteAsync(page: 1, isAppend: false, isSearch: true);
    }

    private Task OnRefreshAsync() => string.IsNullOrEmpty(PreferenceKey) ? ReloadAsync() : RefreshAsync();

    #endregion

    #region Export

    private const string KeyExport = "__export";

    // Lazy-loaded JS module reference.
    private IJSObjectReference? _jsModule;

    private async Task<IJSObjectReference> GetJsModuleAsync()
    {
        _jsModule ??= await JS.InvokeAsync<IJSObjectReference>("import",
            "./_content/AngryMonkey.CloudComponents.DataGrid/cloudgrid.js");
        return _jsModule;
    }

    public async ValueTask DisposeAsync()
    {
        if (_jsModule != null)
            await _jsModule.DisposeAsync();
    }

    private async Task ExportCurrentPageAsync()
    {
        if (_closeExportPanel != null) await _closeExportPanel();
        if (_data == null) return;
        await DownloadCsvAsync(_data.Rows, "current-page");
    }

    private async Task ExportAllAsync()
    {
        if (_closeExportPanel != null) await _closeExportPanel();

        // Fetch every record with the current search+sort but no paging limit.
        CloudDataGridDataResult? allData = null;

        try
        {
            allData = await FetchAsync(new CloudDataGridDataRequest
            {
                Page = 1,
                PageSize = _data?.Total > 0 ? _data.Total : int.MaxValue,
                Search = _search,
                Sort = _sort,
                IsAppend = false,
                Total = _data?.Total ?? 0
            });
        }
        catch { /* swallow — export will be empty */ }

        if (allData != null)
            await DownloadCsvAsync(allData.Rows, "all-records");
    }

    private async Task ExportSelectionAsync()
    {
        if (_closeExportPanel != null) await _closeExportPanel();
        IEnumerable<CloudDataGridRow> rows = _data?.Rows.Where(r => _selectedRecords.Contains(r.Id)) ?? [];
        await DownloadCsvAsync(rows, "selection");
    }

    private async Task DownloadCsvAsync(IEnumerable<CloudDataGridRow> rows, string scope)
    {
        string csv = BuildCsv(rows);
        string fileName = $"cloudgrid-export-{scope}-{DateTime.Now:yyyyMMdd-HHmmss}.csv";
        IJSObjectReference module = await GetJsModuleAsync();
        await module.InvokeVoidAsync("downloadTextFile", fileName, csv, "text/csv;charset=utf-8");
    }

    private string BuildCsv(IEnumerable<CloudDataGridRow> rows)
    {
        // Header row from column labels (skip image columns).
        IEnumerable<string> header = Columns
            .Where(c => !c.IsImage)
            .Select(c => CloudDataGridCsv.Field(c.Label));

        // Data rows — skip image columns by index.
        int[] skipIndexes = Columns
            .Select((c, i) => (c, i))
            .Where(t => t.c.IsImage)
            .Select(t => t.i)
            .ToArray();

        IEnumerable<string> dataLines = rows.Select(row =>
            string.Join(',', row.Cells
                .Select((cell, i) => (cell, i))
                .Where(t => !skipIndexes.Contains(t.i))
                .Select(t => CloudDataGridCsv.Field(t.cell is CloudDataGridCell richCell ? richCell.Value : t.cell))));

        return string.Join(Environment.NewLine,
            [string.Join(',', header), .. dataLines]);
    }

    /// <summary>
    /// Supplied to the built-in Export <see cref="CloudDataGridAction"/> as its ChildContent.
    /// Defined as a property so it can reference instance methods.
    /// Assigned in CloudDataGrid.razor @code block.
    /// </summary>
    private RenderFragment? _exportContent;

    /// <summary>
    /// Callback that closes the export focus panel. Set as the Export action's
    /// <see cref="CloudDataGridAction.OnDeactivated"/> so the header can trigger it,
    /// and also called directly after each export button click.
    /// </summary>
    private Func<Task>? _closeExportPanel;

    #endregion

    #region Header

    /// <summary>
    /// Wraps <see cref="Header"/> so the grid always owns the search callback,
    /// regardless of what the caller passes in.
    /// </summary>
    private CloudDataGridHeaderOptions? ActiveHeader
    {
        get
        {
            if (Header == null) return null;

            // Inject the built-in Export action when AllowExport is set.
            List<CloudDataGridAction> actions = [.. Header.Actions];

            if (Header.AllowExport && _exportContent != null)
            {
                // Only add if not already present (avoid duplicates on re-renders).
                if (!actions.Any(a => a.Key == KeyExport))
                {
                    actions.Add(new CloudDataGridAction
                    {
                        Key = KeyExport,
                        Text = "Export",
                        Tooltip = "Export",
                        Type = CloudDataGridActionType.Element,
                        ChildContent = _exportContent,
                        ShowInMore = true,
                        ShowOnHeader = true,
                        // Capture the header's cancel handle so export buttons can self-close.
                        OnActivated = cancelFn => { _closeExportPanel = cancelFn; },
                        OnDeactivated = () => { _closeExportPanel = null; return Task.CompletedTask; }
                    });
                }
            }

            return new CloudDataGridHeaderOptions
            {
                Label = Header.Label,
                Actions = actions,
                OnActionClicked = Header.OnActionClicked,
                AllowSearch = Header.AllowSearch,
                SearchDebounceMilliseconds = Header.SearchDebounceMilliseconds,
                OnSearchChanged = EventCallback.Factory.Create<string?>(this, OnSearchChanged),
                AllowRefresh = Header.AllowRefresh,
                OnRefresh = EventCallback.Factory.Create(this, OnRefreshAsync),
                ExtraActions = Header.ExtraActions
            };
        }
    }

    #endregion

    #region Selection

    private List<Guid> _selectedRecords = [];
    private List<Guid>? _lastSelectedRecordsParameter;
    private HashSet<string> _collapsedCategories = new(StringComparer.Ordinal);
    private HashSet<string>? _lastCollapsedCategoriesParameter;

    protected override void OnParametersSet()
    {
        // Re-sync only when the parameter instance changes so user toggles survive re-renders.
        if (!ReferenceEquals(SelectedRecords, _lastSelectedRecordsParameter))
        {
            _lastSelectedRecordsParameter = SelectedRecords;
            _selectedRecords = SelectedRecords is null ? [] : [.. SelectedRecords];
        }


        if (!ReferenceEquals(CollapsedCategories, _lastCollapsedCategoriesParameter))
        {
            _lastCollapsedCategoriesParameter = CollapsedCategories;
            _collapsedCategories = CollapsedCategories is null
                ? new HashSet<string>(StringComparer.Ordinal)
                : new HashSet<string>(CollapsedCategories, StringComparer.Ordinal);
        }
    }

    private async Task OnBodySelectionChanged(List<Guid> updated)
    {
        _selectedRecords = updated;
        await SelectedRecordsChanged.InvokeAsync(_selectedRecords);
    }

    private async Task OnBodyCollapsedCategoriesChanged(HashSet<string> updated)
    {
        _collapsedCategories = updated;
        await CollapsedCategoriesChanged.InvokeAsync(new HashSet<string>(_collapsedCategories, StringComparer.Ordinal));
    }

    #endregion

    #region Row actions

    private List<CloudDataGridAction> AllRowActions
    {
        get
        {
            IEnumerable<CloudDataGridAction> fromHeader = Header?.Actions.Where(a => a.ShowOnRow) ?? [];
            IEnumerable<CloudDataGridAction> explicit_ = RowActions ?? [];
            return [.. fromHeader, .. explicit_.Where(a => !fromHeader.Any(h => h.Key == a.Key))];
        }
    }

    private List<Guid> HeaderSelectedRecords => AllowSelection ? _selectedRecords : [];

    #endregion

    #region Body state (resize / drag adjectives on root)

    private bool _isResizing;
    private bool _isDragging;

    private async Task OnBodyResizingChanged(bool resizing)
    {
        _isResizing = resizing;
        await InvokeAsync(StateHasChanged);
    }

    private async Task OnBodyDraggingChanged(bool dragging)
    {
        _isDragging = dragging;
        await InvokeAsync(StateHasChanged);
    }

    #endregion

    #region Footer

    private int FooterRangeStart => _data == null ? 0
        : PagingMode == CloudDataGridPagingMode.Pages ? (_data.PageSize * (_data.Page - 1)) + 1
        : 1;

    private int FooterRangeEnd => _data == null ? 0
        : PagingMode == CloudDataGridPagingMode.Pages ? (_data.PageSize * (_data.Page - 1)) + _data.Rows.Count
        : _data.Rows.Count;

    private bool FooterHasPreviousPage => _data != null && FooterRangeStart > 1;
    private bool FooterHasNextPage => _data != null && FooterRangeEnd < _data.Total;
    private int FooterSelectedCount => AllowSelection ? _selectedRecords.Count : 0;

    #endregion

    #region CSS

    private string RootClasses
    {
        get
        {
            List<string> classes = [];

            // Only FullHeight stretches the root to fill its parent; RowHeight/Auto must stay
            // intrinsically sized so they never get forced taller than their content demands.
            if (HeightMode == CloudDataGridHeightMode.FullHeight) classes.Add("_full-height");
            if (AllowSelection) classes.Add("_selectable");
            if (AllowReordering) classes.Add("_reorderable");
            if (_loading || _searching) classes.Add("_busy");
            if (_isResizing) classes.Add("_resizing");
            if (_isDragging) classes.Add("_rowdragging");
            if (!string.IsNullOrWhiteSpace(CssClass)) classes.Add(CssClass);

            return string.Join(' ', classes);
        }
    }

    private string RootStyle => string.Join("; ", new[]
    {
        RowHeight.HasValue ? $"--cloudcomponents-grid-row-height: {RowHeight.Value.ToString(CultureInfo.InvariantCulture)}px" : null,
        $"--cloudcomponents-grid-note-height: {(ShowRowNotes && (ReserveRowNoteSpace || (_data?.Rows.Any(row => !string.IsNullOrWhiteSpace(row.Note)) ?? false)) ? RowNoteHeight : 0).ToString(CultureInfo.InvariantCulture)}px"
    }.Where(value => value != null));

    #endregion
}
