# VSExtensions.FormatXaml

XAML フォーマッターです。現在は P0（技術検証）の段階で、整形は未実装です。検証状況は [docs/validation/P0検証.md](docs/validation/P0検証.md) を参照してください。

- Core: 整形・設定の共有処理
- Tools: .NET Tool（`format-xaml`）
- VisualStudio: Visual Studio 2026 18.12 以降・18.x / x64 向け VSIX
- Tests: 共通テスト

ビルド環境: Windows、.NET SDK 11.0.100 系、.NET 10 ランタイム、JetBrains InspectCode（`jb`）。

```powershell
dotnet build VSExtensions.FormatXaml.slnx -c Release
```

Jenkins は Pipeline script from SCM の Script Path を `jenkins.txt` に設定します。`Publish/Extension/` に VSIX、`Publish/Tool/` に Tool の NuGet パッケージを出力します。CLI は現在 `--version` のみ対応します。
