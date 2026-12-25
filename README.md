# Multi Camera Recorder

Windows 11向けの2台同時録画アプリ（初期プロトタイプ）です。

## 機能
- DirectShow経由でカメラを検索（デバイス番号0～9）
- 2台のカメラを同時プレビュー
- 1つの操作で録画開始・終了
- カメラごとに独立したMP4ファイルを保存
- 保存先フォルダを指定可能

## ビルド
.NET 8 SDK（Windows x64）をインストールし、リポジトリのルートで実行します。

```powershell
dotnet restore
dotnet build .\MultiCameraRecorder.sln -c Release
dotnet publish .\MultiCameraRecorder\MultiCameraRecorder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
```

生成物: `publish\MultiCameraRecorder.exe`

## GitHub Actions
mainへのpush、Pull Request、タグ `v*` のpushでWindowsビルドを実行します。タグpush時には単一EXEをGitHub Releaseへ添付します。

## 注意
- 初期版は実機検証前のプロトタイプです。
- DirectShowで公開されないカメラは検出できません。RealSense RGBが見つからない場合はMedia Foundation等の別バックエンドが必要です。
- デバイス番号は接続順などで変化する場合があります。
- 現在はMP4Vコーデックと公称30 FPSで保存します。実フレームレート・長時間録画・フレーム欠落・USB帯域は実機で検証してください。
- 同期、LED検出、音声録音は実装対象外です。
- 片方のカメラに問題が起きた場合の復旧・エラー表示は今後改善します。

## License
MIT
