using WhereIsMyPdf.Core.Models;
using WhereIsMyPdf.Core.Services;

namespace WhereIsMyPdf;

internal sealed class FoldersDialog : Form
{
    private readonly SearchIndexStore _store;
    private readonly string _lang;
    private readonly ListView _listView;

    public string? FolderToScanOnClose { get; private set; }
    public bool FoldersChanged { get; private set; }

    public FoldersDialog(SearchIndexStore store, string lang)
    {
        _store = store;
        _lang = lang;

        Text = Strings.Get(lang, "FoldersTitle");
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(700, 420);
        MinimumSize = new Size(520, 320);
        ShowInTaskbar = false;
        MinimizeBox = false;

        _listView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false
        };
        _listView.Columns.Add(Strings.Get(lang, "ColFolder"), 470);
        _listView.Columns.Add(Strings.Get(lang, "ColModified"), 180);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };

        var btnClose = new Button { Text = Strings.Get(lang, "FoldersClose"), Width = 100, Height = 30, DialogResult = DialogResult.OK };
        var btnRemove = new Button { Text = Strings.Get(lang, "FoldersRemove"), Width = 150, Height = 30 };
        var btnAdd = new Button { Text = Strings.Get(lang, "FoldersAdd"), Width = 130, Height = 30 };

        btnAdd.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog();
            if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
            {
                FolderToScanOnClose = dlg.SelectedPath;
                DialogResult = DialogResult.OK;
                Close();
            }
        };

        btnRemove.Click += (_, _) =>
        {
            if (_listView.SelectedItems.Count == 0)
            {
                return;
            }

            if (_listView.SelectedItems[0].Tag is not WatchedFolderRecord rec)
            {
                return;
            }

            var answer = MessageBox.Show(
                this,
                Strings.Format(_lang, "FoldersConfirmRemove", rec.FolderPath),
                Strings.Get(_lang, "FoldersTitle"),
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);

            if (answer == DialogResult.Cancel)
            {
                return;
            }

            _store.RemoveWatchedFolder(rec.FolderPath, alsoRemoveDocuments: answer == DialogResult.Yes);
            FoldersChanged = true;
            ReloadFolders();
        };

        buttonPanel.Controls.Add(btnClose);
        buttonPanel.Controls.Add(btnRemove);
        buttonPanel.Controls.Add(btnAdd);

        Controls.Add(_listView);
        Controls.Add(buttonPanel);
        AcceptButton = btnClose;

        ReloadFolders();
    }

    private void ReloadFolders()
    {
        _listView.Items.Clear();
        foreach (var folder in _store.GetWatchedFolders())
        {
            var item = new ListViewItem(folder.FolderPath);
            item.SubItems.Add(folder.LastScannedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            item.Tag = folder;
            _listView.Items.Add(item);
        }
    }
}
