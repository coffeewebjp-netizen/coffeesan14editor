# CoffeeSan14Editor

『三國志14』の新武将データを編集・解析するための Windows 向けツールです。

## 構成

- `tool/San14OfficerTool`: .NET 8 WPF アプリ本体
- `tool/San14OfficerTool.Msi`: WiX Toolset 6 による MSI プロジェクト
- `tool/San14OfficerTool.Setup`: ZIP 内蔵型セットアップ EXE
- `tools`: 音声コンテナ解析・KTAC 差し替え用 Python スクリプト
- `docs`: バイナリ形式、顔 CG、名品、音声解析、設計資料

設計情報の入口は `docs/DESIGN_INDEX.md` です。

## ビルド

```powershell
dotnet build .\tool\San14OfficerTool\San14OfficerTool.csproj
```

対象環境は Windows、.NET 8 です。ゲームデータを書き換える前にゲームを終了し、必ずバックアップを作成してください。
