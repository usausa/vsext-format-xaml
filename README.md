# VSExtensions.FormatXaml

XAML フォーマッターのプロジェクト枠です。整形・保存時整形は未実装です。

- Core: 整形・設定の共有処理
- Tools: .NET Tool（`format-xaml`）
- VisualStudio: Visual Studio 2026 18.12 以降・18.x / x64 向け VSIX
- Tests: 共通テスト

ビルド環境: Windows、.NET SDK 11.0.100 系、.NET 10 ランタイム、PowerShell 7、JetBrains InspectCode（`jb`、確認版 2026.3.0.1）。

```powershell
pwsh -NoProfile -File build.ps1 -AllowEmptyTests
```

`Publish/` に Tool の NuGet パッケージと VSIX、`artifacts/` にログ・レポートを出力します。CLI は現在 `--version` のみ対応します。

Jenkins は既存の Windows 実行環境を使い、Pipeline script from SCM の Script Path を `jenkins.txt` に設定します。必須プラグインは Pipeline、Git、Warnings NG、MSTest、Coverage です。共有フォルダー配布・Slack・表示灯は既定で無効です。

現在テストは0件です。テストを追加したら `ALLOW_EMPTY_TESTS` を無効にしてください。VS へのインストールと保存連携の実機試験は別途実施します。

