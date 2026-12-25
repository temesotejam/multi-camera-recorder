using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MultiCameraRecorder;

public partial class MainWindow : System.Windows.Window
{
 private readonly ObservableCollection<CameraChoice> _choices = new();
 private CameraWorker? _worker1, _worker2;
 private bool _loading, _recording;

 public MainWindow()
 {
  InitializeComponent();
  Camera1Combo.ItemsSource = _choices;
  Camera2Combo.ItemsSource = _choices;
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
  GlobalStatus.Text = found.Count == 0 ? "カメラが見つかりません。Windowsのカメラ権限を確認してください。" : $"{found.Count}台のカメラを検出しました。";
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
  else if (second != null) Camera2Status.Text = "同じカメラが選択されています";
 }

 private CameraWorker CreateWorker(CameraChoice choice, Image image, TextBlock status)
 {
  var worker = new CameraWorker(choice.Index, choice.Name);
  worker.FrameReady += bitmap => Dispatcher.BeginInvoke(() => image.Source = bitmap);
  worker.StatusChanged += message => Dispatcher.BeginInvoke(() => status.Text = message);
  return worker;
 }

 private void RecordButton_Click(object sender, RoutedEventArgs e)
 {
  if (_recording) return;
  if (_worker1 == null && _worker2 == null) { GlobalStatus.Text = "録画するカメラを選択してください。"; return; }
  var dir = Path.Combine(Path.GetFullPath(FolderTextBox.Text.Trim()), DateTime.Now.ToString("yyyyMMdd_HHmmss"));
  Directory.CreateDirectory(dir);
  if (_worker1 != null) _worker1.BeginRecording(Path.Combine(dir, "camera_01.mp4"));
  if (_worker2 != null) _worker2.BeginRecording(Path.Combine(dir, "camera_02.mp4"));
  _recording = true;
  RecordButton.IsEnabled = false; StopButton.IsEnabled = true; ScanButton.IsEnabled = false;
  GlobalStatus.Text = $"録画中: {dir}";
 }

 private void StopButton_Click(object sender, RoutedEventArgs e) => StopRecording();

 private void StopRecording()
 {
  _worker1?.EndRecording(); _worker2?.EndRecording();
  _recording = false;
  RecordButton.IsEnabled = true; StopButton.IsEnabled = false; ScanButton.IsEnabled = true;
  GlobalStatus.Text = "録画を終了しました。";
 }

 private void BrowseButton_Click(object sender, RoutedEventArgs e)
 {
  var dialog = new OpenFolderDialog { Title = "録画ファイルの保存先を選択" };
  if (dialog.ShowDialog() == true) FolderTextBox.Text = dialog.FolderName;
 }

 private void StopWorkers()
 {
  _worker1?.Dispose(); _worker2?.Dispose(); _worker1 = null; _worker2 = null;
  Camera1Image.Source = null; Camera2Image.Source = null;
  Camera1Status.Text = "未接続"; Camera2Status.Text = "未接続";
 }
}

public sealed record CameraChoice(int Index, string Name)
{
 public override string ToString() => Name;
}