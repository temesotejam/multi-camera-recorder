using Microsoft.Win32;
using OpenCvSharp;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MultiCameraRecorder;

public partial class MainWindow : System.Windows.Window
{
 private readonly ObservableCollection<CameraChoice> _choices = new();
 private readonly DispatcherTimer _recordTimer = new() { Interval = TimeSpan.FromSeconds(1) };
 private readonly Stopwatch _recordClock = new();
 private CameraWorker? _worker1, _worker2;
 private bool _loading, _recording;
 private string? _currentSessionDirectory;

 public MainWindow()
 {
  InitializeComponent();
  Camera1Combo.ItemsSource = _choices;
  Camera2Combo.ItemsSource = _choices;
  FolderTextBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "MultiCameraRecorder");
  _recordTimer.Tick += (_, _) => RecordingElapsed.Text = _recordClock.Elapsed.ToString(@"hh\:mm\:ss");
  Loaded += (_, _) => _ = ScanCamerasAsync();
  Closed += (_, _) => StopWorkers();
 }

 private async void ScanButton_Click(object sender, RoutedEventArgs e) => await ScanCamerasAsync();

 private async Task ScanCamerasAsync()
 {
  if (_recording) return;
  _loading = true;
  ScanButton.IsEnabled = false;
  GlobalStatus.Text = "カメラを検索しています...";
  StopWorkers();
  _choices.Clear();

  var found = await Task.Run(() =>
  {
   var list = new List<CameraChoice>();
   for (int i = 0; i < 10; i++)
   {
    try
    {
     using var cap = new VideoCapture(i, VideoCaptureAPIs.DSHOW);
     if (!cap.IsOpened()) continue;
     using var frame = new Mat();
     if (cap.Read(frame) && !frame.Empty())
      list.Add(new CameraChoice(i, $"Camera {i} ({frame.Width}×{frame.Height})"));
    }
    catch { }
   }
   return list;
  });

  foreach (var item in found) _choices.Add(item);
  Camera1Combo.SelectedIndex = found.Count > 0 ? 0 : -1;
  Camera2Combo.SelectedIndex = found.Count > 1 ? 1 : -1;
  _loading = false;
  ScanButton.IsEnabled = true;
  GlobalStatus.Text = found.Count == 0
   ? "カメラが見つかりません。Windowsのカメラ権限を確認してください。"
   : $"{found.Count} 台のカメラを検出しました。使用するカメラを選択してください。";
  RefreshWorkers();
 }

 private void CameraCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
 {
  if (!_loading && !_recording && IsLoaded) RefreshWorkers();
 }

 private void RefreshWorkers()
 {
  StopWorkers();
  var first = Camera1Combo.SelectedItem as CameraChoice;
  var second = Camera2Combo.SelectedItem as CameraChoice;
  if (first != null) { _worker1 = CreateWorker(first, Camera1Image, Camera1Status); _worker1.Start(); }
  if (second != null && second.Index != first?.Index) { _worker2 = CreateWorker(second, Camera2Image, Camera2Status); _worker2.Start(); }
  else if (second != null) Camera2Status.Text = "同じカメラです";
 }

 private CameraWorker CreateWorker(CameraChoice choice, Image image, TextBlock status)
 {
  var worker = new CameraWorker(choice.Index, choice.Name);
  worker.FrameReady += bitmap => Dispatcher.BeginInvoke(() => image.Source = bitmap);
  worker.StatusChanged += message => Dispatcher.BeginInvoke(() =>
  {
   status.Text = message.StartsWith("録画中", StringComparison.Ordinal) ? "● REC" :
                 message.StartsWith("接続中", StringComparison.Ordinal) || message == "プレビュー中" ? "● LIVE" : message;
  });
  return worker;
 }

 private void RecordButton_Click(object sender, RoutedEventArgs e)
 {
  if (_recording) return;
  if (_worker1 == null && _worker2 == null)
  {
   GlobalStatus.Text = "録画するカメラを選択してください。";
   return;
  }

  try
  {
   var root = Path.GetFullPath(FolderTextBox.Text.Trim());
   _currentSessionDirectory = Path.Combine(root, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
   Directory.CreateDirectory(_currentSessionDirectory);
   if (_worker1 != null) _worker1.BeginRecording(Path.Combine(_currentSessionDirectory, "camera_01.mp4"));
   if (_worker2 != null) _worker2.BeginRecording(Path.Combine(_currentSessionDirectory, "camera_02.mp4"));

   _recording = true;
   _recordClock.Restart();
   RecordingElapsed.Text = "00:00:00";
   RecordingFolderLabel.Text = _currentSessionDirectory;
   RecordingBanner.Visibility = Visibility.Visible;
   _recordTimer.Start();
   RecordButton.IsEnabled = false;
   StopButton.IsEnabled = true;
   ScanButton.IsEnabled = false;
   Camera1Status.Text = _worker1 != null ? "● REC" : "未選択";
   Camera2Status.Text = _worker2 != null ? "● REC" : "未選択";
   GlobalStatus.Text = "録画中です。終了するまでカメラを切断しないでください。";
  }
  catch (Exception ex)
  {
   GlobalStatus.Text = "録画を開始できません: " + ex.Message;
   _currentSessionDirectory = null;
  }
 }

 private void StopButton_Click(object sender, RoutedEventArgs e) => StopRecording();

 private void StopRecording()
 {
  if (!_recording) return;
  _worker1?.EndRecording();
  _worker2?.EndRecording();
  _recordTimer.Stop();
  _recordClock.Stop();
  _recording = false;
  RecordingBanner.Visibility = Visibility.Collapsed;
  RecordButton.IsEnabled = true;
  StopButton.IsEnabled = false;
  ScanButton.IsEnabled = true;
  if (_worker1 != null) Camera1Status.Text = "● LIVE";
  if (_worker2 != null) Camera2Status.Text = "● LIVE";
  GlobalStatus.Text = "録画を終了しました。保存先: " + _currentSessionDirectory;
  OpenFolderButton.IsEnabled = true;
 }

 private void BrowseButton_Click(object sender, RoutedEventArgs e)
 {
  var dialog = new OpenFolderDialog { Title = "録画ファイルの保存先を選択" };
  if (dialog.ShowDialog() == true) FolderTextBox.Text = dialog.FolderName;
 }

 private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
 {
  try
  {
   var target = _currentSessionDirectory != null && Directory.Exists(_currentSessionDirectory)
    ? _currentSessionDirectory
    : Path.GetFullPath(FolderTextBox.Text.Trim());
   Directory.CreateDirectory(target);
   Process.Start(new ProcessStartInfo("explorer.exe", $"\\"{target}\\"") { UseShellExecute = true });
  }
  catch (Exception ex)
  {
   GlobalStatus.Text = "フォルダを開けません: " + ex.Message;
  }
 }

 private void StopWorkers()
 {
  _worker1?.Dispose(); _worker2?.Dispose();
  _worker1 = null; _worker2 = null;
  Camera1Image.Source = null; Camera2Image.Source = null;
  Camera1Status.Text = "未接続"; Camera2Status.Text = "未接続";
 }
}

public sealed record CameraChoice(int Index, string Name)
{
 public override string ToString() => Name;
}