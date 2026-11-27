# where-is-my-pdf

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Language: C#](https://img.shields.io/badge/C%23-.NET%20Framework%203.5-239120?logo=csharp&logoColor=white)](source/find_my_pdf.csproj)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%20Forms-0078D6?logo=windows&logoColor=white)](source/find_my_pdf.csproj)
[![Database: SQLite](https://img.shields.io/badge/Database-SQLite-003B57?logo=sqlite&logoColor=white)](source/find_my_pdf.csproj)

A lightweight Windows desktop utility built with C# WinForms, iTextSharp, and SQLite for recursively indexing local PDF folders and running fast full-text keyword searches across document contents.

## Key Features

- **Recursive Folder Indexing**: Select any local directory to scan all subdirectories for `.pdf` files and extract page-by-page text content using `iTextSharp`.
- **Local SQLite Storage**: Automatically initializes and stores indexed file paths, extracted text, metadata, and search history in a local SQLite database (`xdb.xdb`).
- **Full-Text Keyword Search**: Query indexed PDF contents by keyword and view matching file paths, extracted text, and status in a sortable results grid.
- **Search History Dropdown**: Automatically saves previous search queries and loads up to 20 recent terms into the search combo box for quick reuse.
- **Live Index Counter**: Displays the total number of indexed PDF files directly in the application window title bar.

## Tech Stack

- **Language & UI**: C#, Windows Forms (`.NET Framework 3.5` / `net35`)
- **PDF Text Extraction**: [iTextSharp](https://www.nuget.org/packages/iTextSharp) (`5.5.13.3`)
- **Local Database**: [System.Data.SQLite](https://www.nuget.org/packages/System.Data.SQLite) (`1.0.116`)
- **IDE / Build System**: Visual Studio 2022 (`find-my-pdf.sln`) / MSBuild / .NET SDK

## Project Structure

```text
where-is-my-pdf/
├── find-my-pdf.sln                  # Visual Studio solution file
├── LICENSE                          # MIT License
├── README.md
└── source/
    ├── find_my_pdf.csproj           # WinForms project configuration (net35)
    ├── Program.cs                   # Application entry point
    ├── frmMain.cs                   # Main form logic (SQLite, indexing, search, history)
    ├── frmMain.Designer.cs          # WinForms UI layout definition
    ├── frmMain.resx                 # Form resources
    ├── PDFUtils.cs                  # iTextSharp page-by-page PDF text extractor
    ├── PdfInfo.cs                   # Indexed PDF metadata model
    ├── Settings.cs                  # Application settings partial class
    ├── search.ico                   # Application icon
    └── Properties/
        ├── Settings.settings        # SQL queries and UI label templates
        └── Settings.Designer.cs     # Generated settings bindings
```

## Prerequisites

- **Windows** (Windows Forms desktop runtime)
- **.NET Framework 3.5** (runtime and developer targeting pack for building `net35`)
- **Visual Studio 2022** (with the *.NET desktop development* workload) or the **.NET SDK / MSBuild**

## Getting Started

1. **Clone the repository**

   ```bash
   git clone https://github.com/sinhsac/where-is-my-pdf.git
   cd where-is-my-pdf
   ```

2. **Build the solution**

   - **Visual Studio**: Open `find-my-pdf.sln`, restore NuGet packages, and build or press **F5** to run.
   - **CLI**:

     ```bash
     dotnet build find-my-pdf.sln -c Release
     ```

3. **Run the application**

   Launch the compiled executable from `source/bin/Release/net35/` (or `source/bin/Debug/net35/` for Debug builds).

## Usage

> **Note:** The desktop interface labels and dialogs are currently in Vietnamese.

1. **Index PDF files**: Open the top menu **File → Quét PDF** (*Scan PDF*) and choose a folder. The app recursively scans all `.pdf` files inside that directory, extracts their text into `xdb.xdb`, and reports how many files succeeded or failed.
2. **Search by keyword**: Enter a keyword in the search box and press **Enter** or click **Tìm kiếm** (*Search*). Matching results are displayed with three columns:
   - **Đường dẫn** (*File Path*)
   - **Nội dung** (*Extracted Text Content*)
   - **Trạng thái** (*Status*)
3. **Reuse previous searches**: Open the search box dropdown to select from previously executed keywords stored in `search_history`.

## Database Schema

On first launch, the application automatically creates `xdb.xdb` in its working directory with two tables defined in `source/Properties/Settings.settings`:

- `pdfs`: Stores `id`, `pdf_path` (`UNIQUE`), `pdf_text_content`, `pdf_file_name`, `pdf_keyword`, `status`, `created_at`, and `updated_at`.
- `search_history`: Stores `id`, `search_text` (`UNIQUE`), and `created_at`.

## License

This project is licensed under the MIT License — see the [LICENSE](LICENSE) file for details.
