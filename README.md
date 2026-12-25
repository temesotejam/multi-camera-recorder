# Multi Camera Recorder

Windows 11向けの複数カメラ録画アプリです。

## 機能
- DirectShow経由でカメラデバイスを検索
- 検出したカメラを台数制限なく動的にプレビュー表示（検索インデックス範囲内）
- 1つのボタンで検出カメラすべての録画を開始
- 1つのボタンですべての録画を停止
- カメラごとに独立したMP4ファイルを保存
- 保存先フォルダを指定・エクスプローラーで表示
- 録画中の状態と経過時間を表示

## カメラ検出について
現在の試作版はOpenCVのDirectShowデバイスインデックスを0～31の範囲で調べます。通常のUSBカメラと、DirectShowにRGBストリームを公開するRealSense RGBを対象にしています。カメラ台数のUI・録画処理は2台固定ではなく、検出した台数分のセッションを動的に作成します。実際に同時利用できる台数はUSB帯域、カメラドライバ、PC性能、解像度/FPSなどに依存します。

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
- 実機での最大同時接続台数は未検証です。
- DirectShowで公開されないカメラは検出できません。
- デバイスインデックスは接続順やドライバ状態で変化する場合があります。
- 現在はMP4Vコーデックと公称30 FPSで保存します。実フレームレート・長時間録画・フレーム欠落・USB帯域は実機で検証してください。
- 同期、LED検出、音声録音は実装対象外です。
- 各カメラの取得・録画は独立処理ですが、一括開始は順次指示を送ります。ハードウェア同期ではありません。

## License
MIT
