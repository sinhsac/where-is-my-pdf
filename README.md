<p align="center">
  <img src="docs/banner.png" alt="Where Is My PDF — Instant Offline Full-Text PDF Search for Windows" width="100%" />
</p>

<h1 align="center">Where Is My PDF</h1>

<p align="center">
  <strong>Instant, 100% offline full-text PDF search engine for Windows — zero Java, zero cloud uploads, single portable <code>.exe</code>.</strong>
</p>

<p align="center">
  <a href="https://github.com/sinhsac/where-is-my-pdf/actions/workflows/ci.yml"><img src="https://github.com/sinhsac/where-is-my-pdf/actions/workflows/ci.yml/badge.svg" alt="CI Build & Test" /></a>
  <a href="https://github.com/sinhsac/where-is-my-pdf/releases"><img src="https://img.shields.io/github/v/release/sinhsac/where-is-my-pdf?include_prereleases&sort=semver" alt="Latest Release" /></a>
  <a href="https://github.com/sinhsac/where-is-my-pdf/releases"><img src="https://img.shields.io/github/downloads/sinhsac/where-is-my-pdf/total" alt="Downloads" /></a>
  <a href="source/find_my_pdf.csproj"><img src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 8" /></a>
  <a href="source/find_my_pdf.csproj"><img src="https://img.shields.io/badge/Platform-Windows%20x64-0078D6?logo=windows&logoColor=white" alt="Windows" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-green.svg" alt="License: MIT" /></a>
  <a href="https://github.com/sinhsac/where-is-my-pdf/stargazers"><img src="https://img.shields.io/github/stars/sinhsac/where-is-my-pdf?style=social" alt="GitHub Stars" /></a>
</p>

---

Have hundreds or thousands of PDF invoices, contracts, research papers, manuals, or ebooks scattered across folders — and Windows Search still fails to find the phrase you know is inside one of them?

**Where Is My PDF** indexes your local PDF folders page-by-page into a local **SQLite FTS5** database and searches every word in **milliseconds** — showing the exact **page number**, a **highlighted text preview**, and one-click actions to open the file or reveal it in Explorer.

## Quick Download (Windows, No Installation)

1. Go to the **[Releases page](https://github.com/sinhsac/where-is-my-pdf/releases)** (or download the latest build from **[GitHub Actions → Artifacts](https://github.com/sinhsac/where-is-my-pdf/actions/workflows/ci.yml)**).
2. Download **`WhereIsMyPdf-*-win-x64-standalone.exe`** (no .NET runtime or installer required).
3. Double-click to run, then click **Scan Folder** (or **drag & drop** a folder onto the window).

> **100% Private & Portable:** Your index is stored locally in a `data/where-is-my-pdf.db` file beside the app (or `%LocalAppData%\WhereIsMyPdf` if placed in a read-only folder). Nothing ever leaves your computer.

## Why Where Is My PDF?

| Feature | **Where Is My PDF** | Windows Search | DocFetcher | Adobe Acrobat Search |
| :--- | :---: | :---: | :---: | :---: |
| **Single portable `.exe` (no install)** | Yes | Built-in | Needs Java Runtime | Heavy installer |
| **Sub-10ms SQLite FTS5 full-text search** | Yes | Slow / flaky on PDFs | Fast (Lucene) | Slow (scans live) |
| **Exact page number + highlighted preview** | Yes | No | Yes | Partial |
| **Diacritic-insensitive search** (`hoa don` → `Hóa đơn`) | Yes | Partial | Limited | No |
| **Detects scanned / image-only PDFs** | Yes | No | No | No |
| **Incremental re-indexing (skips unchanged files)** | Yes | Background service | Manual | Re-reads every time |
| **100% offline, zero telemetry, MIT open-source** | Yes | OS telemetry | EPL | Proprietary |

## Key Features

- **Blazing-Fast SQLite FTS5 Search**: Sub-10ms BM25-ranked full-text search across thousands of PDF pages, indexing both **file names** and **page-by-page text**.
- **Search-As-You-Type & Rich Query Syntax**: Supports live debounced search, prefix matching, exact `"quoted phrases"`, boolean `AND` / `OR` / `NOT`, and **Unicode diacritic-insensitive matching** (e.g., searching `hoa don` matches `Hóa đơn`, `resume` matches `résumé`).
- **Exact Page Snippets & Highlighted Preview**: Instantly see which page matched with a snippet in the results grid and a full page preview pane with every matching keyword highlighted in yellow.
- **One-Click Actions**: Double-click any match (or press `Enter`) to open the PDF in your default viewer, right-click to **Show in Explorer**, copy the full path, copy the matched snippet, or **export search results to CSV**.
- **Incremental Background Indexing**: Scans folders asynchronously with a live progress bar and **Cancel** button — automatically skipping unchanged PDFs (by size and modified timestamp) and pruning deleted files.
- **Scanned / Image-Only PDF Detection**: Automatically flags PDFs that contain zero extractable text so you know which documents need OCR.
- **Drag & Drop + Watched Folders**: Drop folders or individual `.pdf` files onto the window, manage indexed directories, filter results by folder, and re-index everything with `F5`.
- **Bilingual Interface (English & Vietnamese)**: Switch cleanly between **English** and **Tiếng Việt** from the **Language** menu without restarting.
- **100% Permissive License Stack**: Built with **.NET 8**, **PdfPig** (Apache-2.0), and **Microsoft.Data.Sqlite** (MIT) — completely free of AGPL dependencies.

## Search Syntax Cheatsheet

| Query Example | What It Matches |
| :--- | :--- |
| `invoice 2026` | Pages containing both `invoice*` and `2026*` (prefix-enabled AND) |
| `"annual financial report"` | Pages containing the exact phrase |
| `contract OR agreement` | Pages containing either `contract*` or `agreement*` |
| `invoice NOT draft` | Pages containing `invoice*` while excluding `draft*` |
| `hoa don` | Diacritic-insensitive match for `Hóa đơn` |
| `2026-Q4.pdf` | Matches PDF file names as well as document text |

### Keyboard Shortcuts

- `Ctrl+F` / `Ctrl+L` — Focus search bar
- `Ctrl+O` — Scan a PDF folder
- `F5` — Re-index all watched folders & prune missing files
- `Enter` / Double-click — Open selected PDF
- `F1` — Open search syntax guide

## Tech Stack & Architecture

```text
where-is-my-pdf/
├── find-my-pdf.sln
├── .github/workflows/
│   ├── ci.yml                              # Windows CI: build, test & publish portable .exe artifacts
│   └── release.yml                         # Tag-triggered GitHub Release publisher with SHA256SUMS
├── docs/
│   └── banner.png                          # Project hero & social preview banner
├── source/
│   ├── find_my_pdf.csproj                  # .NET 8 WinForms desktop app (WhereIsMyPdf.exe)
│   ├── Program.cs                          # Application entry point
│   ├── MainForm.cs                         # Search UI, split preview, drag-drop, CSV export
│   ├── FoldersDialog.cs                    # Watched folders manager dialog
│   ├── Localization.cs                     # Built-in English & Vietnamese UI strings
│   ├── search.ico                          # Application icon
│   └── WhereIsMyPdf.Core/                  # Platform-independent .NET 8 core library
│       ├── Models/Models.cs                # Records & DTOs (documents, results, stats, progress)
│       └── Services/
│           ├── PdfTextExtractor.cs         # PdfPig reading-order page-by-page text extractor
│           ├── SearchIndexStore.cs         # SQLite WAL + FTS5 (unicode61) index & BM25 search
│           ├── FtsQueryParser.cs           # Safe FTS5 query builder & highlight term extractor
│           ├── FolderIndexer.cs            # Async incremental directory & file indexer
│           └── AppSettings.cs              # Portable data directory & JSON settings
└── tests/
    └── WhereIsMyPdf.Tests/                 # xUnit unit & end-to-end PDF indexing tests
```

## Build From Source

### Prerequisites

- **Windows 10/11** (64-bit)
- **[.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)**

### Build, Test & Publish

```powershell
# Clone the repository
git clone https://github.com/sinhsac/where-is-my-pdf.git
cd where-is-my-pdf

# Restore, build, and run unit + end-to-end tests
dotnet build find-my-pdf.sln -c Release
dotnet test tests/WhereIsMyPdf.Tests/WhereIsMyPdf.Tests.csproj -c Release

# Run the desktop app
dotnet run --project source/find_my_pdf.csproj -c Release

# Publish a standalone zero-install single-file .exe
dotnet publish source/find_my_pdf.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

### Automated Releases via GitHub Actions

- Every push or pull request to `main` runs **`.github/workflows/ci.yml`** on `windows-latest`: builds the solution, runs the xUnit test suite, and uploads both `WhereIsMyPdf-win-x64-standalone.exe` and `WhereIsMyPdf-win-x64-portable.zip` as downloadable build artifacts.
- Pushing a semantic version tag (e.g. `git tag v1.0.0 && git push origin v1.0.0`) runs **`.github/workflows/release.yml`** and automatically publishes a GitHub Release with attached `.exe`, `.zip`, and `SHA256SUMS.txt`.

## Roadmap

- [ ] Optional OCR integration for scanned / image-only PDFs (e.g., Tesseract or [document-to-markdown](https://github.com/sinhsac/document-to-markdown))
- [ ] Real-time `FileSystemWatcher` auto-indexing for watched folders
- [ ] Dark theme toggle & custom font size for preview pane
- [ ] CLI companion tool for scripting and terminal search

## Contributing

Contributions, bug reports, and feature requests are welcome! Feel free to open an [Issue](https://github.com/sinhsac/where-is-my-pdf/issues) or submit a Pull Request.

If you find **Where Is My PDF** useful, consider giving the repository a **Star** — it helps others discover the project!

## License

This project is licensed under the **MIT License** — see the [LICENSE](LICENSE) file for details.
