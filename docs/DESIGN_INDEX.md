# Design Index

CoffeeSan14Editor の設計情報を読むための入口です。
毎回すべての docs や解析一時物を読まず、触る面だけに進みます。

## 読む順番

1. `docs/DESIGN_INDEX.md`
2. `docs/tool_design.md`
3. 触る機能の `docs/*.md`
4. 関連する C# だけ

Do not search `bin/`, `obj/`, `analysis_tmp_san14/`, `dist/`, `tmpfaceinspect/`, or `.vs/`.
Game data (`*.s14`) and decoded dumps (`*.dec`) are local artifacts, not the default start.

| 作業 | 先に読む文書 | 主な実装入口 |
| --- | --- | --- |
| いまの設計 | `docs/tool_design.md` | `tool/San14OfficerTool/` |
| 起動とビルド | `README.md` | `tool/San14OfficerTool/San14OfficerTool.csproj` |
| 武将レコード | `docs/san14_custom_officer_format.md` | `Models/OfficerRecord.cs`, `Services/San14DataStore.cs` |
| UI / バンク / 適用 | `docs/tool_design.md` | `MainWindow.xaml.cs` と `MainWindow.Banks.cs` |
| 武将編集 | `docs/tool_design.md` | `MainWindow.Officers.cs` |
| CSV | `docs/tool_design.md` | `MainWindow.Csv.cs`, `Services/CsvImporter.cs` |
| AI 伝記 / 名づけ | `docs/tool_design.md` | `MainWindow.Ai.cs`, `Services/AiBiographyService.cs` |
| 顔 CG | `docs/tool_design.md` | `MainWindow.Faces.cs`, `Services/FaceStore.cs` |
| フィルタ | `docs/tool_design.md` | `MainWindow.Filters.cs` |
| 音声解析メモ | `docs/san14_audio_modding_notes.md` | `tools/san14_audio_probe.py`。通常の武将編集では開かない |

## 文書の役割

- `README.md` は起動・ビルド案内。
- `docs/tool_design.md` は現行仕様と安全な編集手順。
- `analysis_tmp_san14/` はローカル解析作業場であり、現行アプリではない。
