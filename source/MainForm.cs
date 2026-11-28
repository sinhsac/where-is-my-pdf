using System.Diagnostics;
using System.Globalization;
using System.Text;
using WhereIsMyPdf.Core.Models;
using WhereIsMyPdf.Core.Services;

namespace WhereIsMyPdf;

internal sealed class MainForm : Form
{
    private readonly SearchIndexStore _store;
    private readonly FolderIndexer _indexer;
    private readonly AppSettings _settings;
    private readonly string _settingsPath;
    private readonly System.Windows.Forms.Timer _liveSearchTimer;

    private CancellationTokenSource? _indexingCts;
    private bool _isIndexing;
    private bool _suppressSearchEvents;
    private string _activeQuery = string.Empty;
    private List<GridRowItem> _currentRows = new();

    // Menu items
    private MenuStrip _menuStrip = null!;
    private ToolStripMenuItem _mnuFile = null!;
    private ToolStripMenuItem _mnuScanFolder = null!;
    private ToolStripMenuItem _mnuReindexAll = null!;
    private ToolStripMenuItem _mnuManageFolders = null!;
    private ToolStripMenuItem _mnuPruneMissing = null!;
    private ToolStripMenuItem _mnuExportCsv = null!;
    private ToolStripMenuItem _mnuClearIndex = null!;
    private ToolStripMenuItem _mnuExit = null!;

    private ToolStripMenuItem _mnuView = null!;
    private ToolStripMenuItem _mnuShowPreview = null!;
    private ToolStripMenuItem _mnuLiveSearch = null!;
    private ToolStripMenuItem _mnuShowAll = null!;
    private ToolStripMenuItem _mnuShowScanned = null!;
    private ToolStripMenuItem _mnuShowErrors = null!;

    private ToolStripMenuItem _mnuLanguage = null!;
    private ToolStripMenuItem _mnuLangEn = null!;
    private ToolStripMenuItem _mnuLangVi = null!;

    private ToolStripMenuItem _mnuHelp = null!;
    private ToolStripMenuItem _mnuSyntax = null!;
    private ToolStripMenuItem _mnuGitHub = null!;
    private ToolStripMenuItem _mnuAbout = null!;

    // Search & filter bar
    private ComboBox _cmbSearch = null!;
    private Button _btnSearch = null!;
    private Button _btnScan = null!;
    private Button _btnReindex = null!;
    private Button _btnCancel = null!;
    private Label _lblFolder = null!;
    private ComboBox _cmbFolderFilter = null!;
    private Label _lblSort = null!;
    private ComboBox _cmbSort = null!;

    // Main split view
    private SplitContainer _splitContainer = null!;
    private DataGridView _grid = null!;
    private ContextMenuStrip _gridContextMenu = null!;
    private ToolStripMenuItem _ctxOpenPdf = null!;
    private ToolStripMenuItem _ctxOpenFolder = null!;
    private ToolStripMenuItem _ctxCopyPath = null!;
    private ToolStripMenuItem _ctxCopySnippet = null!;

    // Preview pane
    private Label _lblPreviewTitle = null!;
    private Label _lblPreviewMeta = null!;
    private Button _btnPreviewOpenPdf = null!;
    private Button _btnPreviewOpenFolder = null!;
    private Button _btnPreviewCopyPath = null!;
    private RichTextBox _rtbPreview = null!;

    // Status bar
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;
    private ToolStripStatusLabel _lblStats = null!;
    private ToolStripProgressBar _progressBar = null!;

    public MainForm()
    {
        _settingsPath = AppPaths.GetSettingsPath();
        _settings = AppSettings.Load(_settingsPath);

        _store = new SearchIndexStore(AppPaths.GetDatabasePath());
        _store.Initialize();
        _indexer = new FolderIndexer(_store);

        _liveSearchTimer = new System.Windows.Forms.Timer { Interval = 220 };
        _liveSearchTimer.Tick += (_, _) =>
        {
            _liveSearchTimer.Stop();
            if (_settings.LiveSearch && !_isIndexing)
            {
                ExecuteSearch(recordHistory: false);
            }
        };

        InitializeUi();
        ApplyLocalization();
        LoadSearchHistory();
        ReloadFolderFilter();
        UpdateStatsBar();
        LoadAllDocuments(null);
    }

    private void InitializeUi()
    {
        Font = new Font("Segoe UI", 9.5F);
        Size = new Size(Math.Max(960, _settings.WindowWidth), Math.Max(600, _settings.WindowHeight));
        MinimumSize = new Size(860, 520);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        AllowDrop = true;

        try
        {
            string? exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                Icon = Icon.ExtractAssociatedIcon(exePath);
            }
        }
        catch
        {
            // Ignore icon load failures on edge environments
        }

        // MenuStrip
        _menuStrip = new MenuStrip();

        _mnuFile = new ToolStripMenuItem();
        _mnuScanFolder = new ToolStripMenuItem { ShortcutKeys = Keys.Control | Keys.O };
        _mnuReindexAll = new ToolStripMenuItem { ShortcutKeys = Keys.F5 };
        _mnuManageFolders = new ToolStripMenuItem();
        _mnuPruneMissing = new ToolStripMenuItem();
        _mnuExportCsv = new ToolStripMenuItem();
        _mnuClearIndex = new ToolStripMenuItem();
        _mnuExit = new ToolStripMenuItem { ShortcutKeys = Keys.Alt | Keys.F4 };

        _mnuScanFolder.Click += async (_, _) => await PromptAndScanFolderAsync();
        _mnuReindexAll.Click += async (_, _) => await ReindexAllFoldersAsync();
        _mnuManageFolders.Click += async (_, _) => await OpenManageFoldersAsync();
        _mnuPruneMissing.Click += (_, _) => PruneMissingFiles();
        _mnuExportCsv.Click += (_, _) => ExportCurrentResultsToCsv();
        _mnuClearIndex.Click += (_, _) => ClearIndex();
        _mnuExit.Click += (_, _) => Close();

        _mnuFile.DropDownItems.AddRange(new ToolStripItem[]
        {
            _mnuScanFolder,
            _mnuReindexAll,
            _mnuManageFolders,
            new ToolStripSeparator(),
            _mnuPruneMissing,
            _mnuExportCsv,
            new ToolStripSeparator(),
            _mnuClearIndex,
            new ToolStripSeparator(),
            _mnuExit
        });

        _mnuView = new ToolStripMenuItem();
        _mnuShowPreview = new ToolStripMenuItem { CheckOnClick = true, Checked = _settings.ShowPreviewPane };
        _mnuLiveSearch = new ToolStripMenuItem { CheckOnClick = true, Checked = _settings.LiveSearch };
        _mnuShowAll = new ToolStripMenuItem();
        _mnuShowScanned = new ToolStripMenuItem();
        _mnuShowErrors = new ToolStripMenuItem();

        _mnuShowPreview.CheckedChanged += (_, _) =>
        {
            _settings.ShowPreviewPane = _mnuShowPreview.Checked;
            _splitContainer.Panel2Collapsed = !_settings.ShowPreviewPane;
        };
        _mnuLiveSearch.CheckedChanged += (_, _) => _settings.LiveSearch = _mnuLiveSearch.Checked;
        _mnuShowAll.Click += (_, _) => LoadAllDocuments(null);
        _mnuShowScanned.Click += (_, _) => LoadAllDocuments(DocumentStatus.NoTextScanned);
        _mnuShowErrors.Click += (_, _) => LoadAllDocuments(DocumentStatus.Error);

        _mnuView.DropDownItems.AddRange(new ToolStripItem[]
        {
            _mnuShowPreview,
            _mnuLiveSearch,
            new ToolStripSeparator(),
            _mnuShowAll,
            _mnuShowScanned,
            _mnuShowErrors
        });

        _mnuLanguage = new ToolStripMenuItem();
        _mnuLangEn = new ToolStripMenuItem("English");
        _mnuLangVi = new ToolStripMenuItem("Tiếng Việt");
        _mnuLangEn.Click += (_, _) => SetLanguage("en");
        _mnuLangVi.Click += (_, _) => SetLanguage("vi");
        _mnuLanguage.DropDownItems.AddRange(new ToolStripItem[] { _mnuLangEn, _mnuLangVi });

        _mnuHelp = new ToolStripMenuItem();
        _mnuSyntax = new ToolStripMenuItem { ShortcutKeys = Keys.F1 };
        _mnuGitHub = new ToolStripMenuItem();
        _mnuAbout = new ToolStripMenuItem();

        _mnuSyntax.Click += (_, _) => MessageBox.Show(this, T("SyntaxBody"), T("SyntaxTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        _mnuGitHub.Click += (_, _) => OpenExternal("https://github.com/sinhsac/where-is-my-pdf");
        _mnuAbout.Click += (_, _) => MessageBox.Show(this, T("AboutBody"), T("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);

        _mnuHelp.DropDownItems.AddRange(new ToolStripItem[] { _mnuSyntax, _mnuGitHub, new ToolStripSeparator(), _mnuAbout });
        _menuStrip.Items.AddRange(new ToolStripItem[] { _mnuFile, _mnuView, _mnuLanguage, _mnuHelp });
        MainMenuStrip = _menuStrip;

        // Top search & toolbar panel
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            Padding = new Padding(10, 8, 10, 6),
            BackColor = Color.FromArgb(246, 248, 250)
        };

        var searchRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            ColumnCount = 5,
            RowCount = 1
        };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _cmbSearch = new ComboBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 11F),
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.Suggest,
            AutoCompleteSource = AutoCompleteSource.ListItems
        };
        _cmbSearch.KeyDown += SearchBox_KeyDown;
        _cmbSearch.TextChanged += SearchBox_TextChanged;
        _cmbSearch.SelectionChangeCommitted += (_, _) => BeginInvoke(() => ExecuteSearch(recordHistory: false));

        _btnSearch = CreateActionButton(Color.FromArgb(14, 116, 144), Color.White, 100);
        _btnSearch.Click += (_, _) => ExecuteSearch(recordHistory: true);

        _btnScan = CreateActionButton(Color.FromArgb(37, 99, 235), Color.White, 112);
        _btnScan.Click += async (_, _) => await PromptAndScanFolderAsync();

        _btnReindex = CreateActionButton(Color.FromArgb(71, 85, 105), Color.White, 92);
        _btnReindex.Click += async (_, _) => await ReindexAllFoldersAsync();

        _btnCancel = CreateActionButton(Color.FromArgb(220, 38, 38), Color.White, 84);
        _btnCancel.Visible = false;
        _btnCancel.Click += (_, _) => _indexingCts?.Cancel();

        searchRow.Controls.Add(_cmbSearch, 0, 0);
        searchRow.Controls.Add(_btnSearch, 1, 0);
        searchRow.Controls.Add(_btnScan, 2, 0);
        searchRow.Controls.Add(_btnReindex, 3, 0);
        searchRow.Controls.Add(_btnCancel, 4, 0);

        var filterRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };

        _lblFolder = new Label { AutoSize = true, Margin = new Padding(0, 6, 6, 0) };
        _cmbFolderFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 340,
            Margin = new Padding(0, 2, 16, 0)
        };
        _cmbFolderFilter.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressSearchEvents)
            {
                RefreshActiveView();
            }
        };

        _lblSort = new Label { AutoSize = true, Margin = new Padding(0, 6, 6, 0) };
        _cmbSort = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 175,
            Margin = new Padding(0, 2, 0, 0)
        };
        _cmbSort.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressSearchEvents)
            {
                RefreshActiveView();
            }
        };

        filterRow.Controls.Add(_lblFolder);
        filterRow.Controls.Add(_cmbFolderFilter);
        filterRow.Controls.Add(_lblSort);
        filterRow.Controls.Add(_cmbSort);

        topPanel.Controls.Add(filterRow);
        topPanel.Controls.Add(searchRow);

        // Split container — initialize with an explicit Size inside BeginInit/EndInit
        // so WinForms never throws InvalidOperationException on default 150px width.
        _splitContainer = new SplitContainer();
        ((System.ComponentModel.ISupportInitialize)_splitContainer).BeginInit();
        _splitContainer.SuspendLayout();
        _splitContainer.Size = new Size(1200, 600);
        _splitContainer.Dock = DockStyle.Fill;
        _splitContainer.Orientation = Orientation.Vertical;
        _splitContainer.SplitterWidth = 6;
        _splitContainer.Panel1MinSize = 300;
        _splitContainer.Panel2MinSize = 240;
        _splitContainer.SplitterDistance = 740;
        _splitContainer.Panel2Collapsed = !_settings.ShowPreviewPane;

        // Results DataGridView
        _grid = new BufferedDataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            AutoGenerateColumns = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = Color.FromArgb(230, 234, 240),
            EnableHeadersVisualStyles = false
        };
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
        _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _grid.ColumnHeadersHeight = 32;
        _grid.RowTemplate.Height = 28;
        _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        _grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "FileName", DataPropertyName = nameof(GridRowItem.FileName), Width = 220 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Page", DataPropertyName = nameof(GridRowItem.PageDisplay), Width = 68 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Snippet", DataPropertyName = nameof(GridRowItem.Snippet), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 220 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Folder", DataPropertyName = nameof(GridRowItem.DirectoryPath), Width = 190 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Size", DataPropertyName = nameof(GridRowItem.SizeDisplay), Width = 78 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Modified", DataPropertyName = nameof(GridRowItem.ModifiedDisplay), Width = 122 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", DataPropertyName = nameof(GridRowItem.StatusDisplay), Width = 105 });

        _grid.SelectionChanged += (_, _) => UpdatePreviewPane();
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                OpenSelectedPdf();
            }
        };
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OpenSelectedPdf();
            }
        };

        // Context Menu
        _gridContextMenu = new ContextMenuStrip();
        _ctxOpenPdf = new ToolStripMenuItem();
        _ctxOpenFolder = new ToolStripMenuItem();
        _ctxCopyPath = new ToolStripMenuItem();
        _ctxCopySnippet = new ToolStripMenuItem();

        _ctxOpenPdf.Click += (_, _) => OpenSelectedPdf();
        _ctxOpenFolder.Click += (_, _) => RevealSelectedInExplorer();
        _ctxCopyPath.Click += (_, _) => CopySelectedPath();
        _ctxCopySnippet.Click += (_, _) => CopySelectedSnippet();

        _gridContextMenu.Items.AddRange(new ToolStripItem[]
        {
            _ctxOpenPdf,
            _ctxOpenFolder,
            new ToolStripSeparator(),
            _ctxCopyPath,
            _ctxCopySnippet
        });
        _grid.ContextMenuStrip = _gridContextMenu;
        _grid.CellMouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                _grid.ClearSelection();
                _grid.Rows[e.RowIndex].Selected = true;
            }
        };

        _splitContainer.Panel1.Controls.Add(_grid);

        // Preview pane
        var previewHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 94,
            Padding = new Padding(10, 8, 10, 6),
            BackColor = Color.FromArgb(248, 250, 252)
        };

        _lblPreviewTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            AutoEllipsis = true
        };

        _lblPreviewMeta = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = Color.FromArgb(71, 85, 105),
            AutoEllipsis = true
        };

        var previewButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 0)
        };

        _btnPreviewOpenPdf = new Button { Height = 26, AutoSize = true, Enabled = false };
        _btnPreviewOpenFolder = new Button { Height = 26, AutoSize = true, Enabled = false };
        _btnPreviewCopyPath = new Button { Height = 26, AutoSize = true, Enabled = false };

        _btnPreviewOpenPdf.Click += (_, _) => OpenSelectedPdf();
        _btnPreviewOpenFolder.Click += (_, _) => RevealSelectedInExplorer();
        _btnPreviewCopyPath.Click += (_, _) => CopySelectedPath();

        previewButtons.Controls.Add(_btnPreviewOpenPdf);
        previewButtons.Controls.Add(_btnPreviewOpenFolder);
        previewButtons.Controls.Add(_btnPreviewCopyPath);

        previewHeader.Controls.Add(previewButtons);
        previewHeader.Controls.Add(_lblPreviewMeta);
        previewHeader.Controls.Add(_lblPreviewTitle);

        _rtbPreview = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            Font = new Font("Consolas", 9.5F),
            WordWrap = true,
            HideSelection = false,
            Padding = new Padding(8)
        };

        _splitContainer.Panel2.Controls.Add(_rtbPreview);
        _splitContainer.Panel2.Controls.Add(previewHeader);

        // StatusStrip
        _statusStrip = new StatusStrip();
        _lblStatus = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _progressBar = new ToolStripProgressBar { Visible = false, Width = 180, Style = ProgressBarStyle.Continuous };
        _lblStats = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Left, Padding = new Padding(8, 0, 4, 0) };
        _statusStrip.Items.AddRange(new ToolStripItem[] { _lblStatus, _progressBar, _lblStats });

        Controls.Add(_splitContainer);
        Controls.Add(topPanel);
        Controls.Add(_menuStrip);
        Controls.Add(_statusStrip);

        _splitContainer.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)_splitContainer).EndInit();

        Shown += (_, _) =>
        {
            ApplySafeSplitterDistance(0.62);
            _cmbSearch.Focus();
        };

        KeyDown += MainForm_KeyDown;
        DragEnter += MainForm_DragEnter;
        DragDrop += MainForm_DragDrop;
        FormClosing += MainForm_FormClosing;
    }

    private void ApplySafeSplitterDistance(double ratio)
    {
        if (_splitContainer.Panel2Collapsed)
        {
            return;
        }

        int min = _splitContainer.Panel1MinSize;
        int max = _splitContainer.Width - _splitContainer.Panel2MinSize - _splitContainer.SplitterWidth;
        if (max >= min)
        {
            int desired = (int)(_splitContainer.Width * ratio);
            _splitContainer.SplitterDistance = Math.Clamp(desired, min, max);
        }
    }

    private static Button CreateActionButton(Color backColor, Color foreColor, int width)
    {
        return new Button
        {
            Width = width,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = foreColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Margin = new Padding(6, 1, 0, 1),
            Cursor = Cursors.Hand
        };
    }

    private string T(string key) => Strings.Get(_settings.Language, key);
    private string TF(string key, params object[] args) => Strings.Format(_settings.Language, key, args);

    private void SetLanguage(string lang)
    {
        _settings.Language = lang;
        _settings.Save(_settingsPath);
        ApplyLocalization();
        ReloadFolderFilter();
        UpdateStatsBar();
        RefreshActiveView();
    }

    private void ApplyLocalization()
    {
        _mnuLangEn.Checked = !string.Equals(_settings.Language, "vi", StringComparison.OrdinalIgnoreCase);
        _mnuLangVi.Checked = string.Equals(_settings.Language, "vi", StringComparison.OrdinalIgnoreCase);

        _mnuFile.Text = T("MenuFile");
        _mnuScanFolder.Text = T("MenuScanFolder");
        _mnuReindexAll.Text = T("MenuReindexAll");
        _mnuManageFolders.Text = T("MenuManageFolders");
        _mnuPruneMissing.Text = T("MenuPruneMissing");
        _mnuExportCsv.Text = T("MenuExportCsv");
        _mnuClearIndex.Text = T("MenuClearIndex");
        _mnuExit.Text = T("MenuExit");

        _mnuView.Text = T("MenuView");
        _mnuShowPreview.Text = T("MenuShowPreview");
        _mnuLiveSearch.Text = T("MenuLiveSearch");
        _mnuShowAll.Text = T("MenuShowAll");
        _mnuShowScanned.Text = T("MenuShowScanned");
        _mnuShowErrors.Text = T("MenuShowErrors");

        _mnuLanguage.Text = T("MenuLanguage");
        _mnuHelp.Text = T("MenuHelp");
        _mnuSyntax.Text = T("MenuSyntax");
        _mnuGitHub.Text = T("MenuGitHub");
        _mnuAbout.Text = T("MenuAbout");

        _btnSearch.Text = T("BtnSearch");
        _btnScan.Text = T("BtnScan");
        _btnReindex.Text = T("BtnReindex");
        _btnCancel.Text = T("BtnCancel");

        _btnPreviewOpenPdf.Text = T("BtnOpenPdf");
        _btnPreviewOpenFolder.Text = T("BtnOpenFolder");
        _btnPreviewCopyPath.Text = T("BtnCopyPath");

        _lblFolder.Text = T("LblFolderFilter");
        _lblSort.Text = T("LblSort");

        _suppressSearchEvents = true;
        int prevSort = Math.Max(0, _cmbSort.SelectedIndex);
        _cmbSort.Items.Clear();
        _cmbSort.Items.Add(T("SortRelevance"));
        _cmbSort.Items.Add(T("SortModified"));
        _cmbSort.Items.Add(T("SortFileName"));
        _cmbSort.Items.Add(T("SortPage"));
        _cmbSort.SelectedIndex = Math.Min(prevSort, _cmbSort.Items.Count - 1);
        _suppressSearchEvents = false;

        _grid.Columns["FileName"]!.HeaderText = T("ColFileName");
        _grid.Columns["Page"]!.HeaderText = T("ColPage");
        _grid.Columns["Snippet"]!.HeaderText = T("ColSnippet");
        _grid.Columns["Folder"]!.HeaderText = T("ColFolder");
        _grid.Columns["Size"]!.HeaderText = T("ColSize");
        _grid.Columns["Modified"]!.HeaderText = T("ColModified");
        _grid.Columns["Status"]!.HeaderText = T("ColStatus");

        _ctxOpenPdf.Text = T("CtxOpenPdf");
        _ctxOpenFolder.Text = T("CtxOpenFolder");
        _ctxCopyPath.Text = T("CtxCopyPath");
        _ctxCopySnippet.Text = T("CtxCopySnippet");

        if (_currentRows.Count == 0)
        {
            _rtbPreview.Text = T("PreviewEmpty");
        }
    }

    private void LoadSearchHistory()
    {
        _suppressSearchEvents = true;
        string current = _cmbSearch.Text;
        _cmbSearch.Items.Clear();
        foreach (string item in _store.GetSearchHistory(25))
        {
            _cmbSearch.Items.Add(item);
        }
        _cmbSearch.Text = current;
        _suppressSearchEvents = false;
    }

    private void ReloadFolderFilter()
    {
        _suppressSearchEvents = true;
        string? selectedFolder = GetSelectedFolderFilter();
        _cmbFolderFilter.Items.Clear();
        _cmbFolderFilter.Items.Add(new FolderFilterItem(null, T("AllFolders")));

        int selectedIdx = 0;
        var folders = _store.GetWatchedFolders();
        for (int i = 0; i < folders.Count; i++)
        {
            var f = folders[i];
            _cmbFolderFilter.Items.Add(new FolderFilterItem(f.FolderPath, f.FolderPath));
            if (selectedFolder is not null && string.Equals(selectedFolder, f.FolderPath, StringComparison.OrdinalIgnoreCase))
            {
                selectedIdx = i + 1;
            }
        }

        _cmbFolderFilter.SelectedIndex = selectedIdx;
        _suppressSearchEvents = false;
    }

    private string? GetSelectedFolderFilter()
    {
        return _cmbFolderFilter.SelectedItem is FolderFilterItem item ? item.FolderPath : null;
    }

    private SearchSortOrder GetSelectedSortOrder()
    {
        return _cmbSort.SelectedIndex switch
        {
            1 => SearchSortOrder.ModifiedDesc,
            2 => SearchSortOrder.FileNameAsc,
            3 => SearchSortOrder.PageAsc,
            _ => SearchSortOrder.Relevance
        };
    }

    private void UpdateStatsBar()
    {
        var stats = _store.GetStats();
        Text = $"{T("AppTitle")} — {stats.TotalDocuments:N0} PDFs";
        _lblStats.Text = TF("StatsFormat", stats.TotalDocuments, stats.TotalPages, stats.ScannedNoTextDocuments, Strings.FormatBytes(stats.TotalSizeBytes));
    }

    private void RefreshActiveView()
    {
        if (string.IsNullOrWhiteSpace(_cmbSearch.Text))
        {
            LoadAllDocuments(null);
        }
        else
        {
            ExecuteSearch(recordHistory: false);
        }
    }

    private void ExecuteSearch(bool recordHistory)
    {
        string query = _cmbSearch.Text.Trim();
        _activeQuery = query;

        if (string.IsNullOrEmpty(query))
        {
            LoadAllDocuments(null);
            return;
        }

        var response = _store.Search(query, GetSelectedFolderFilter(), GetSelectedSortOrder(), limit: 500);
        _currentRows = response.Results.Select(r => new GridRowItem
        {
            DocumentId = r.DocumentId,
            FilePath = r.FilePath,
            FileName = r.FileName,
            DirectoryPath = r.DirectoryPath,
            PageNumber = r.PageNumber,
            PageCount = r.PageCount,
            PageDisplay = r.PageNumber > 0 ? $"{r.PageNumber}/{r.PageCount}" : "—",
            Snippet = string.IsNullOrEmpty(r.Snippet) ? r.FileName : r.Snippet,
            SizeDisplay = Strings.FormatBytes(r.FileSizeBytes),
            ModifiedDisplay = r.LastModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            StatusDisplay = FormatStatus(r.Status)
        }).ToList();

        BindGrid();
        _lblStatus.Text = TF("SearchResultStatus", _currentRows.Count, response.ElapsedMilliseconds);

        if (recordHistory)
        {
            _store.RecordSearchHistory(query);
            LoadSearchHistory();
        }
    }

    private void LoadAllDocuments(DocumentStatus? statusFilter)
    {
        _activeQuery = string.Empty;
        var docs = _store.GetDocuments(statusFilter, GetSelectedFolderFilter(), limit: 2000);
        _currentRows = docs.Select(d => new GridRowItem
        {
            DocumentId = d.Id,
            FilePath = d.FilePath,
            FileName = d.FileName,
            DirectoryPath = d.DirectoryPath,
            PageNumber = d.PageCount > 0 ? 1 : 0,
            PageCount = d.PageCount,
            PageDisplay = d.PageCount > 0 ? $"1/{d.PageCount}" : "0",
            Snippet = d.ErrorMessage ?? (d.Status == DocumentStatus.NoTextScanned ? T("StatusScanned") : d.FilePath),
            SizeDisplay = Strings.FormatBytes(d.FileSizeBytes),
            ModifiedDisplay = d.LastModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            StatusDisplay = FormatStatus(d.Status)
        }).ToList();

        BindGrid();
        _lblStatus.Text = _currentRows.Count > 0 ? TF("BrowseStatus", _currentRows.Count) : T("ReadyStatus");
    }

    private void BindGrid()
    {
        _grid.DataSource = null;
        _grid.DataSource = _currentRows;
        UpdatePreviewPane();
    }

    private string FormatStatus(DocumentStatus status) => status switch
    {
        DocumentStatus.Indexed => T("StatusIndexed"),
        DocumentStatus.NoTextScanned => T("StatusScanned"),
        DocumentStatus.Error => T("StatusError"),
        _ => T("StatusMissing")
    };

    private GridRowItem? GetSelectedRow()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            return null;
        }

        return _grid.SelectedRows[0].DataBoundItem as GridRowItem;
    }

    private void UpdatePreviewPane()
    {
        var row = GetSelectedRow();
        bool hasRow = row is not null;
        _btnPreviewOpenPdf.Enabled = hasRow;
        _btnPreviewOpenFolder.Enabled = hasRow;
        _btnPreviewCopyPath.Enabled = hasRow;

        if (row is null)
        {
            _lblPreviewTitle.Text = T("AppTitle");
            _lblPreviewMeta.Text = string.Empty;
            _rtbPreview.Text = T("PreviewEmpty");
            return;
        }

        _lblPreviewTitle.Text = row.FileName;
        _lblPreviewMeta.Text = $"{T("ColPage")} {row.PageDisplay} • {row.SizeDisplay} • {row.FilePath}";

        string pageText = _store.GetPageText(row.DocumentId, row.PageNumber).Normalize(NormalizationForm.FormC);
        if (string.IsNullOrWhiteSpace(pageText))
        {
            _rtbPreview.Text = T("PreviewNoText");
            return;
        }

        _rtbPreview.SuspendLayout();
        _rtbPreview.Text = pageText;
        _rtbPreview.SelectAll();
        _rtbPreview.SelectionBackColor = Color.White;
        _rtbPreview.SelectionColor = Color.FromArgb(15, 23, 42);

        HighlightTermsInPreview(pageText, _activeQuery);
        _rtbPreview.ResumeLayout();
    }

    private void HighlightTermsInPreview(string pageText, string rawQuery)
    {
        var terms = FtsQueryParser.ExtractHighlightTerms(rawQuery);
        if (terms.Count == 0)
        {
            _rtbPreview.Select(0, 0);
            return;
        }

        string normalizedPage = RemoveDiacritics(pageText);
        int firstMatchIndex = -1;

        foreach (string term in terms)
        {
            string normalizedTerm = RemoveDiacritics(term);
            if (normalizedTerm.Length == 0)
            {
                continue;
            }

            int startIndex = 0;
            while (startIndex < normalizedPage.Length)
            {
                int idx = normalizedPage.IndexOf(normalizedTerm, startIndex, StringComparison.OrdinalIgnoreCase);
                if (idx < 0)
                {
                    break;
                }

                if (firstMatchIndex < 0 || idx < firstMatchIndex)
                {
                    firstMatchIndex = idx;
                }

                int safeLen = Math.Min(normalizedTerm.Length, pageText.Length - idx);
                if (safeLen > 0)
                {
                    _rtbPreview.Select(idx, safeLen);
                    _rtbPreview.SelectionBackColor = Color.FromArgb(254, 240, 138);
                    _rtbPreview.SelectionColor = Color.Black;
                }

                startIndex = idx + normalizedTerm.Length;
            }
        }

        if (firstMatchIndex >= 0)
        {
            _rtbPreview.Select(firstMatchIndex, 0);
            _rtbPreview.ScrollToCaret();
        }
        else
        {
            _rtbPreview.Select(0, 0);
        }
    }

    private static string RemoveDiacritics(string text)
    {
        string formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(text.Length);
        foreach (char c in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private async Task PromptAndScanFolderAsync()
    {
        if (_isIndexing)
        {
            return;
        }

        using var dlg = new FolderBrowserDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath))
        {
            return;
        }

        await RunIndexingAsync(
            ct => _indexer.IndexFolderAsync(dlg.SelectedPath, _settings.IncludeSubfolders, forceReindex: false, CreateProgress(), ct),
            showSummaryDialog: true);
    }

    private async Task ReindexAllFoldersAsync()
    {
        if (_isIndexing)
        {
            return;
        }

        var folders = _store.GetWatchedFolders();
        if (folders.Count == 0)
        {
            MessageBox.Show(this, T("MsgNoFolders"), T("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await RunIndexingAsync(async ct =>
        {
            var sw = Stopwatch.StartNew();
            int total = 0, indexed = 0, skipped = 0, scanned = 0, errors = 0;
            bool cancelled = false;
            var progress = CreateProgress();

            foreach (var folder in folders)
            {
                if (ct.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                if (!Directory.Exists(folder.FolderPath))
                {
                    continue;
                }

                var sub = await _indexer.IndexFolderAsync(folder.FolderPath, folder.IncludeSubfolders, forceReindex: false, progress, ct);
                total += sub.TotalFiles;
                indexed += sub.IndexedCount;
                skipped += sub.SkippedCount;
                scanned += sub.ScannedNoTextCount;
                errors += sub.ErrorCount;
                if (sub.WasCancelled)
                {
                    cancelled = true;
                    break;
                }
            }

            _store.PruneMissingFiles();
            sw.Stop();
            return new IndexingSummary($"{folders.Count} folder(s)", total, indexed, skipped, scanned, errors, sw.Elapsed, cancelled);
        }, showSummaryDialog: true);
    }

    private async Task OpenManageFoldersAsync()
    {
        if (_isIndexing)
        {
            return;
        }

        using var dlg = new FoldersDialog(_store, _settings.Language);
        dlg.ShowDialog(this);

        if (dlg.FoldersChanged)
        {
            ReloadFolderFilter();
            UpdateStatsBar();
            RefreshActiveView();
        }

        if (!string.IsNullOrWhiteSpace(dlg.FolderToScanOnClose))
        {
            await RunIndexingAsync(
                ct => _indexer.IndexFolderAsync(dlg.FolderToScanOnClose, _settings.IncludeSubfolders, forceReindex: false, CreateProgress(), ct),
                showSummaryDialog: true);
        }
    }

    private IProgress<IndexingProgress> CreateProgress()
    {
        return new Progress<IndexingProgress>(p =>
        {
            if (p.TotalFiles > 0)
            {
                _progressBar.Maximum = p.TotalFiles;
                _progressBar.Value = Math.Min(p.ProcessedFiles, p.TotalFiles);
            }
            _lblStatus.Text = TF("IndexingStatus", p.ProcessedFiles, p.TotalFiles, p.CurrentFile);
        });
    }

    private async Task RunIndexingAsync(Func<CancellationToken, Task<IndexingSummary>> work, bool showSummaryDialog)
    {
        _isIndexing = true;
        _indexingCts = new CancellationTokenSource();
        SetIndexingUiState(true);

        try
        {
            var summary = await work(_indexingCts.Token);
            ReloadFolderFilter();
            UpdateStatsBar();
            RefreshActiveView();

            if (showSummaryDialog)
            {
                string cancelledSuffix = summary.WasCancelled ? T("MsgCancelledSuffix") : string.Empty;
                MessageBox.Show(
                    this,
                    TF("MsgScanDoneBody",
                        summary.SourceLabel,
                        summary.TotalFiles,
                        summary.IndexedCount,
                        summary.SkippedCount,
                        summary.ScannedNoTextCount,
                        summary.ErrorCount,
                        summary.Elapsed.TotalSeconds,
                        cancelledSuffix),
                    T("MsgScanDoneTitle"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, T("StatusError"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _indexingCts?.Dispose();
            _indexingCts = null;
            _isIndexing = false;
            SetIndexingUiState(false);
        }
    }

    private void SetIndexingUiState(bool indexing)
    {
        _btnScan.Enabled = !indexing;
        _btnReindex.Enabled = !indexing;
        _mnuScanFolder.Enabled = !indexing;
        _mnuReindexAll.Enabled = !indexing;
        _mnuManageFolders.Enabled = !indexing;
        _mnuClearIndex.Enabled = !indexing;
        _btnCancel.Visible = indexing;
        _progressBar.Visible = indexing;
        _progressBar.Value = 0;
    }

    private void PruneMissingFiles()
    {
        int removed = _store.PruneMissingFiles();
        UpdateStatsBar();
        RefreshActiveView();
        MessageBox.Show(this, TF("MsgPruned", removed), T("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ClearIndex()
    {
        if (MessageBox.Show(this, T("MsgConfirmClear"), T("AppTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        _store.ClearIndex();
        ReloadFolderFilter();
        UpdateStatsBar();
        LoadAllDocuments(null);
    }

    private void ExportCurrentResultsToCsv()
    {
        if (_currentRows.Count == 0)
        {
            MessageBox.Show(this, T("MsgNoRowsToExport"), T("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv",
            FileName = $"where-is-my-pdf-results-{DateTime.Now:yyyyMMdd-HHmm}.csv"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("FileName,Page,FilePath,Snippet,Size,Modified,Status");
        foreach (var row in _currentRows)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.FileName),
                CsvEscape(row.PageDisplay),
                CsvEscape(row.FilePath),
                CsvEscape(row.Snippet),
                CsvEscape(row.SizeDisplay),
                CsvEscape(row.ModifiedDisplay),
                CsvEscape(row.StatusDisplay)));
        }

        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        MessageBox.Show(this, TF("MsgExportDone", _currentRows.Count, dlg.FileName), T("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static string CsvEscape(string value)
    {
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private void OpenSelectedPdf()
    {
        var row = GetSelectedRow();
        if (row is null)
        {
            return;
        }

        if (!File.Exists(row.FilePath))
        {
            MessageBox.Show(this, TF("MsgFileMissing", row.FilePath), T("StatusMissing"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        OpenExternal(row.FilePath);
    }

    private void RevealSelectedInExplorer()
    {
        var row = GetSelectedRow();
        if (row is null)
        {
            return;
        }

        if (File.Exists(row.FilePath))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{row.FilePath}\"") { UseShellExecute = true });
        }
        else if (Directory.Exists(row.DirectoryPath))
        {
            OpenExternal(row.DirectoryPath);
        }
    }

    private void CopySelectedPath()
    {
        var row = GetSelectedRow();
        if (row is not null)
        {
            Clipboard.SetText(row.FilePath);
        }
    }

    private void CopySelectedSnippet()
    {
        var row = GetSelectedRow();
        if (row is not null && !string.IsNullOrEmpty(row.Snippet))
        {
            Clipboard.SetText(row.Snippet);
        }
    }

    private static void OpenExternal(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            _liveSearchTimer.Stop();
            ExecuteSearch(recordHistory: true);
        }
    }

    private void SearchBox_TextChanged(object? sender, EventArgs e)
    {
        if (_suppressSearchEvents || !_settings.LiveSearch)
        {
            return;
        }

        _liveSearchTimer.Stop();
        _liveSearchTimer.Start();
    }

    private void MainForm_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && (e.KeyCode == Keys.F || e.KeyCode == Keys.L))
        {
            e.SuppressKeyPress = true;
            _cmbSearch.Focus();
            _cmbSearch.SelectAll();
        }
    }

    private void MainForm_DragEnter(object? sender, DragEventArgs e)
    {
        if (!_isIndexing && e.Data is not null && e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effect = DragDropEffects.Copy;
        }
    }

    private async void MainForm_DragDrop(object? sender, DragEventArgs e)
    {
        if (_isIndexing || e.Data?.GetData(DataFormats.FileDrop) is not string[] dropped || dropped.Length == 0)
        {
            return;
        }

        var folders = dropped.Where(Directory.Exists).ToList();
        var pdfFiles = dropped.Where(f => File.Exists(f) && f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)).ToList();

        if (folders.Count == 0 && pdfFiles.Count == 0)
        {
            return;
        }

        await RunIndexingAsync(async ct =>
        {
            var sw = Stopwatch.StartNew();
            int total = 0, indexed = 0, skipped = 0, scanned = 0, errors = 0;
            bool cancelled = false;
            var progress = CreateProgress();

            foreach (string folder in folders)
            {
                var sub = await _indexer.IndexFolderAsync(folder, _settings.IncludeSubfolders, forceReindex: false, progress, ct);
                total += sub.TotalFiles;
                indexed += sub.IndexedCount;
                skipped += sub.SkippedCount;
                scanned += sub.ScannedNoTextCount;
                errors += sub.ErrorCount;
                if (sub.WasCancelled) { cancelled = true; break; }
            }

            if (!cancelled && pdfFiles.Count > 0)
            {
                var sub = await _indexer.IndexFilesAsync(pdfFiles, forceReindex: false, progress, ct);
                total += sub.TotalFiles;
                indexed += sub.IndexedCount;
                skipped += sub.SkippedCount;
                scanned += sub.ScannedNoTextCount;
                errors += sub.ErrorCount;
                cancelled = sub.WasCancelled;
            }

            sw.Stop();
            return new IndexingSummary("Drag & Drop", total, indexed, skipped, scanned, errors, sw.Elapsed, cancelled);
        }, showSummaryDialog: true);
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _indexingCts?.Cancel();
        if (WindowState == FormWindowState.Normal)
        {
            _settings.WindowWidth = Width;
            _settings.WindowHeight = Height;
        }
        _settings.Save(_settingsPath);
        _store.Dispose();
    }

    private sealed class BufferedDataGridView : DataGridView
    {
        public BufferedDataGridView()
        {
            DoubleBuffered = true;
        }
    }

    private sealed record FolderFilterItem(string? FolderPath, string DisplayText)
    {
        public override string ToString() => DisplayText;
    }

    private sealed class GridRowItem
    {
        public long DocumentId { get; init; }
        public string FilePath { get; init; } = string.Empty;
        public string FileName { get; init; } = string.Empty;
        public string DirectoryPath { get; init; } = string.Empty;
        public int PageNumber { get; init; }
        public int PageCount { get; init; }
        public string PageDisplay { get; init; } = string.Empty;
        public string Snippet { get; init; } = string.Empty;
        public string SizeDisplay { get; init; } = string.Empty;
        public string ModifiedDisplay { get; init; } = string.Empty;
        public string StatusDisplay { get; init; } = string.Empty;
    }
}
