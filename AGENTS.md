# Agent guidance

This repository will build a .NET library that renders HTML into QuestPDF documents.
Read `README.md` and the documents under `docs/` before changing behavior.

## Build and test

```bash
dotnet restore
dotnet build --configuration Release --no-restore
dotnet test --configuration Release --no-build
```

Tests run with Microsoft.Testing.Platform.

## Repository rules

- The library targets `net8.0` and `net472`; verify every public API on both targets.
- Do not add NuGet publishing, release automation or generated package output.
- Do not set `QuestPDF.Settings.License` inside the library; the consuming application owns it.
- Preserve visible text and make unsupported input observable through diagnostics.
- Keep public APIs small and avoid exposing the internal node tree or any third-party HTML type.
- Treat all HTML as untrusted: no network access or file access by default, allowlisted URL schemes, bounded depth and size.
- Add focused tests for new behavior and use the smallest targeted command first.
- Follow `.editorconfig` and keep changes surgical.
- This repository is public: no company names, customer names or business data in code, tests, snapshots, samples or history. Use invented content only.
- Do not commit secrets, local configuration, `bin`, `obj`, test results or package artifacts.
- Markdown documentation is currently written in French.

## Structure

- `src/Coldwire.QuestPDF.Html/`: library.
- `tests/Coldwire.QuestPDF.Html.Tests/`: tests.
- `docs/superpowers/specs/`: specifications and their status.
- `spike/`: throwaway experiments, only on spike branches.

## Current status

The specification `docs/superpowers/specs/2026-12-22-conception-initiale.md` is approved.
Tiers A (`p br strong em u`) and A1-A3 (`ul ol li`, `a[href]` limited to http/https/mailto, `span style="color:#RRGGBB"`) are implemented; B1, B2 and B3 are implemented behind `HtmlProfile.LegacyIE` (IE aliases, extended `style=""`, tables with a bounded grid: `MaxTableCells`, 64 columns, 2000 rows, 5 nested levels); tier C needs its own go-ahead.
Visual snapshots are PNG files compared byte for byte; regenerate with `UPDATE_SNAPSHOTS=1` and review the images.
