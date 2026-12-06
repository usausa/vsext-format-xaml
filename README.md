# VSExtensions.FormatXaml

XAML フォーマッターのプロジェクト枠です。整形・保存時整形は未実装です。

- Core: 整形・設定の共有処理
- Tools: .NET Tool（`format-xaml`）
- VisualStudio: Visual Studio 2026 18.12 以降・18.x / x64 向け VSIX
- Tests: 共通テスト

ビルド環境: Windows、.NET SDK 11.0.100 系、.NET 10 ランタイム、JetBrains InspectCode（`jb`）。

```powershell
dotnet build VSExtensions.FormatXaml.slnx -c Release
```

Jenkins は Pipeline script from SCM の Script Path を `jenkins.txt` に設定します。`Publish/` に Tool の NuGet パッケージと VSIX を出力します。CLI は現在 `--version` のみ対応します。

現在テストは0件のため、`jenkins.txt` のテスト実行に `--ignore-exit-code 8` を指定しています。テストを追加したら削除してください。
