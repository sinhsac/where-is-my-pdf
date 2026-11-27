namespace WhereIsMyPdf;

internal static class Strings
{
    private static readonly Dictionary<string, (string En, string Vi)> Map = new(StringComparer.Ordinal)
    {
        ["AppTitle"] = ("Where Is My PDF", "Where Is My PDF"),
        ["MenuFile"] = ("&File", "&Tệp"),
        ["MenuScanFolder"] = ("&Scan Folder…", "&Quét thư mục…"),
        ["MenuReindexAll"] = ("&Re-index All Folders", "&Quét lại tất cả thư mục"),
        ["MenuManageFolders"] = ("&Manage Indexed Folders…", "&Quản lý thư mục đã lập chỉ mục…"),
        ["MenuPruneMissing"] = ("&Remove Missing Files", "&Dọn file đã bị xóa"),
        ["MenuExportCsv"] = ("&Export Results to CSV…", "&Xuất kết quả ra CSV…"),
        ["MenuClearIndex"] = ("&Clear Entire Index…", "&Xóa toàn bộ chỉ mục…"),
        ["MenuExit"] = ("E&xit", "&Thoát"),

        ["MenuView"] = ("&View", "&Hiển thị"),
        ["MenuShowPreview"] = ("Show &Preview Pane", "Hiện khung &xem trước"),
        ["MenuLiveSearch"] = ("&Live Search As You Type", "Tìm &tức thì khi gõ"),
        ["MenuShowAll"] = ("Browse &All Indexed PDFs", "Xem &tất cả PDF đã quét"),
        ["MenuShowScanned"] = ("Show &Scanned / No-Text PDFs", "Xem PDF &scan / không có chữ"),
        ["MenuShowErrors"] = ("Show &Failed PDFs", "Xem PDF bị &lỗi"),

        ["MenuLanguage"] = ("&Language", "&Ngôn ngữ"),
        ["MenuHelp"] = ("&Help", "&Trợ giúp"),
        ["MenuSyntax"] = ("&Search Syntax Guide", "&Hướng dẫn cú pháp tìm kiếm"),
        ["MenuGitHub"] = ("&GitHub Repository", "Trang &GitHub dự án"),
        ["MenuAbout"] = ("&About Where Is My PDF", "&Giới thiệu"),

        ["BtnSearch"] = ("Search", "Tìm kiếm"),
        ["BtnScan"] = ("Scan Folder", "Quét thư mục"),
        ["BtnReindex"] = ("Re-index", "Quét lại"),
        ["BtnCancel"] = ("Cancel", "Hủy"),
        ["BtnOpenPdf"] = ("Open PDF", "Mở PDF"),
        ["BtnOpenFolder"] = ("Show in Explorer", "Mở thư mục"),
        ["BtnCopyPath"] = ("Copy Path", "Chép đường dẫn"),

        ["LblFolderFilter"] = ("Folder:", "Thư mục:"),
        ["LblSort"] = ("Sort:", "Sắp xếp:"),
        ["AllFolders"] = ("All Indexed Folders", "Tất cả thư mục"),
        ["SortRelevance"] = ("Relevance", "Độ khớp"),
        ["SortModified"] = ("Newest Modified", "Mới cập nhật"),
        ["SortFileName"] = ("File Name (A–Z)", "Tên file (A–Z)"),
        ["SortPage"] = ("Page Number", "Số trang"),

        ["ColFileName"] = ("File Name", "Tên tệp"),
        ["ColPage"] = ("Page", "Trang"),
        ["ColSnippet"] = ("Match Snippet", "Đoạn khớp"),
        ["ColFolder"] = ("Folder", "Thư mục"),
        ["ColSize"] = ("Size", "Dung lượng"),
        ["ColModified"] = ("Modified", "Cập nhật"),
        ["ColStatus"] = ("Status", "Trạng thái"),

        ["StatusIndexed"] = ("Indexed", "Đã quét"),
        ["StatusScanned"] = ("Scanned (No Text)", "Scan (không chữ)"),
        ["StatusError"] = ("Error", "Lỗi"),
        ["StatusMissing"] = ("Missing", "Không tồn tại"),

        ["CtxOpenPdf"] = ("Open PDF", "Mở tệp PDF"),
        ["CtxOpenFolder"] = ("Show in Explorer", "Mở vị trí tệp"),
        ["CtxCopyPath"] = ("Copy Full Path", "Sao chép đường dẫn"),
        ["CtxCopySnippet"] = ("Copy Matched Text", "Sao chép đoạn khớp"),

        ["SearchPlaceholder"] = ("Search inside PDFs (e.g. invoice 2026, \"exact phrase\", A OR B, A NOT draft)…", "Tìm nội dung trong PDF (vd: hoa don 2026, \"cụm từ chính xác\", A OR B, A NOT nhap)…"),
        ["PreviewEmpty"] = ("Select a search result to preview the matched page text with highlighted keywords.\n\nTip: Drag & drop any folder or PDF file onto this window to index it immediately.", "Chọn một kết quả để xem trước nội dung trang và tô sáng từ khóa khớp.\n\nMẹo: Kéo thả trực tiếp thư mục hoặc file PDF vào cửa sổ này để quét ngay."),
        ["PreviewNoText"] = ("No extractable text found in this PDF (it may be a scanned/image-only document or failed to parse).", "Không trích xuất được văn bản từ PDF này (có thể là file scan dạng ảnh hoặc file lỗi)."),

        ["StatsFormat"] = ("{0:N0} PDFs • {1:N0} pages • {2:N0} scanned • {3}", "{0:N0} PDF • {1:N0} trang • {2:N0} file scan • {3}"),
        ["SearchResultStatus"] = ("{0:N0} match(es) in {1} ms", "Tìm thấy {0:N0} kết quả trong {1} ms"),
        ["BrowseStatus"] = ("Showing {0:N0} document(s)", "Đang hiển thị {0:N0} tài liệu"),
        ["IndexingStatus"] = ("Indexing {0}/{1}: {2}", "Đang quét {0}/{1}: {2}"),
        ["ReadyStatus"] = ("Ready — drop PDFs or click Scan Folder to begin.", "Sẵn sàng — kéo thả PDF hoặc bấm Quét thư mục để bắt đầu."),

        ["MsgScanDoneTitle"] = ("Indexing Complete", "Quét hoàn tất"),
        ["MsgScanDoneBody"] = ("Source: {0}\n\nTotal PDFs found: {1:N0}\nNewly indexed: {2:N0}\nSkipped (unchanged): {3:N0}\nScanned / no text: {4:N0}\nErrors: {5:N0}\nElapsed: {6:F1}s{7}", "Nguồn: {0}\n\nTổng số file PDF: {1:N0}\nQuét mới / cập nhật: {2:N0}\nBỏ qua (không đổi): {3:N0}\nPDF scan (không có chữ): {4:N0}\nLỗi: {5:N0}\nThời gian: {6:F1} giây{7}"),
        ["MsgCancelledSuffix"] = ("\n\n(Cancelled by user)", "\n\n(Đã hủy bởi người dùng)"),
        ["MsgNoFolders"] = ("No indexed folders yet. Click 'Scan Folder' to add your first PDF directory.", "Chưa có thư mục nào được lập chỉ mục. Bấm 'Quét thư mục' để thêm thư mục PDF đầu tiên."),
        ["MsgPruned"] = ("Removed {0:N0} missing file(s) from the index.", "Đã xóa {0:N0} tệp không còn tồn tại khỏi chỉ mục."),
        ["MsgConfirmClear"] = ("Clear all indexed documents and watched folders? Your actual PDF files will NOT be deleted.", "Xóa toàn bộ chỉ mục và danh sách thư mục? Các file PDF gốc trên máy sẽ KHÔNG bị ảnh hưởng."),
        ["MsgFileMissing"] = ("File no longer exists on disk:\n{0}", "Tệp không còn tồn tại trên đĩa:\n{0}"),
        ["MsgExportDone"] = ("Exported {0:N0} row(s) to:\n{1}", "Đã xuất {0:N0} dòng ra tệp:\n{1}"),
        ["MsgNoRowsToExport"] = ("There are no results to export.", "Không có kết quả nào để xuất."),

        ["SyntaxTitle"] = ("Search Syntax Guide", "Hướng dẫn cú pháp tìm kiếm"),
        ["SyntaxBody"] = (
            "Where Is My PDF uses SQLite FTS5 full-text search with diacritic-insensitive matching:\n\n" +
            "• Multiple words (AND):   invoice 2026\n" +
            "• Exact phrase:           \"annual financial report\"\n" +
            "• Boolean OR:             contract OR agreement\n" +
            "• Exclude terms (NOT):    invoice NOT draft\n" +
            "• Prefix matching:        pay  (matches payment, payable, payroll)\n" +
            "• Diacritic-insensitive:  hoa don  (matches Hóa đơn)\n" +
            "• Filename & content:     matches both PDF file names and page text\n\n" +
            "Shortcuts:\n" +
            "• Ctrl+F / Ctrl+L: Focus search box\n" +
            "• Ctrl+O: Scan folder\n" +
            "• F5: Re-index all folders\n" +
            "• Double-click row / Enter: Open PDF",
            "Where Is My PDF dùng SQLite FTS5 hỗ trợ tìm toàn văn không phân biệt dấu tiếng Việt:\n\n" +
            "• Nhiều từ (AND):          hoa don 2026\n" +
            "• Cụm từ chính xác:        \"báo cáo tài chính\"\n" +
            "• Toán tử OR:              hop dong OR bien ban\n" +
            "• Loại trừ (NOT):          hoa don NOT nhap\n" +
            "• Khớp tiền tố:            thanh  (khớp thanh toán, thành công...)\n" +
            "• Không phân biệt dấu:     hoa don  (khớp Hóa đơn)\n" +
            "• Tìm cả tên file & nội dung trang PDF\n\n" +
            "Phím tắt:\n" +
            "• Ctrl+F / Ctrl+L: Nhảy vào ô tìm kiếm\n" +
            "• Ctrl+O: Quét thư mục\n" +
            "• F5: Quét lại tất cả thư mục\n" +
            "• Click đúp dòng / Enter: Mở file PDF"),

        ["AboutBody"] = (
            "Where Is My PDF v1.0.0\n\n" +
            "Instant, 100% offline full-text PDF search engine for Windows.\n" +
            "Powered by .NET 8, SQLite FTS5, and PdfPig.\n\n" +
            "License: MIT\n" +
            "GitHub: https://github.com/sinhsac/where-is-my-pdf",
            "Where Is My PDF v1.0.0\n\n" +
            "Công cụ tìm kiếm toàn văn trong PDF hoàn toàn offline cho Windows.\n" +
            "Xây dựng trên .NET 8, SQLite FTS5 và PdfPig.\n\n" +
            "Giấy phép: MIT\n" +
            "GitHub: https://github.com/sinhsac/where-is-my-pdf"),

        ["FoldersTitle"] = ("Manage Indexed Folders", "Quản lý thư mục đã lập chỉ mục"),
        ["FoldersAdd"] = ("Add Folder…", "Thêm thư mục…"),
        ["FoldersRemove"] = ("Remove Selected", "Xóa thư mục đã chọn"),
        ["FoldersClose"] = ("Close", "Đóng"),
        ["FoldersConfirmRemove"] = ("Remove '{0}' from watched folders?\n\nClick Yes to also remove its indexed PDFs from search results, or No to keep them.", "Xóa '{0}' khỏi danh sách thư mục?\n\nChọn Yes để xóa luôn các PDF thuộc thư mục này khỏi chỉ mục, hoặc No để chỉ bỏ theo dõi."),
    };

    public static string Get(string lang, string key)
    {
        if (!Map.TryGetValue(key, out var pair))
        {
            return key;
        }

        return string.Equals(lang, "vi", StringComparison.OrdinalIgnoreCase) ? pair.Vi : pair.En;
    }

    public static string Format(string lang, string key, params object[] args)
    {
        return string.Format(Get(lang, key), args);
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB" };
        double val = bytes;
        int unit = 0;
        while (val >= 1024 && unit < units.Length - 1)
        {
            val /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} B" : $"{val:F1} {units[unit]}";
    }
}
