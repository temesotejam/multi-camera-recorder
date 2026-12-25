using Microsoft.Win32;
using OpenCvSharp;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MultiCameraRecorder;

public partial class MainWindow : System.Windows.Window
{
 private readonly List<CameraSession> _sessions = new();
 private readonly DispatcherTimer _recordTimer = new() { Interval = TimeSpan.FromSeconds(1) };
 private readonly Stopwatch _recordClock = new();
 private bool _loading, _recording;
 private string? _currentSessionDirectory;

 public MainWindow()
 {
  InitializeComponent();
  FolderTextBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "MultiCameraRecorder");
  _recordTimer.Tick += (_, _) => RecordingElapsed.Text = _recordClock.Elapsed.ToString(@"hh\:mm\:ss");
  Loaded += (_, _) => _ = ScanCamerasAsync();
  Closed += (_, _) => StopWorkers();
 }

 private async void ScanButton_Click(object sender, RoutedEventArgs e) => await ScanCamerasAsync();

 private async Task ScanCamerasAsync()
 {
  if (_recording || _loading) return;
  _loading = true;
  ScanButton.IsEnabled = false;
  GlobalStatus.Text = "カメラを検索しています...";
  StopWorkers();
  CameraPanels.Children.Clear();

  var found = await Task.Run(() =>
  {
   var list = new List<CameraChoice>();
   int misses = 0;
   for (int i = 0; i < 32; i++)
   {
    bool detected = false;
    try
    {
     using var cap = new VideoCapture(i, VideoCaptureAPIs.DSHOW);
     if (cap.IsOpened())
     {
      using var frame = new Mat();
      if (cap.Read(frame) && !frame.Empty())
      {
       list.Add(new CameraChoice(i, $"Camera {i} ({frame.Width}×{frame.Height})"));
       detected = true;
      }
     }
    }
    catch { }
    misses = detected ? 0 : misses + 1;
    if (i >= 7 && misses >= 6) break;
   }
   return list;
  });

  _loading = false;
  ScanButton.IsEnabled = true;
  if (found.Count == 0)
  {
   GlobalStatus.Text = "カメラが見つかりません。接続とWindowsのカメラ権限を確認してください。";
   RecordButton.IsEnabled = false;
   return;
  }

  var selector = new CameraSelectionWindow(found.Select(x => (x.Index, x.Name)).ToList()) { Owner = this };
  if (selector.ShowDialog() != true)
  {
   GlobalStatus.Text = "カメラ選択がキャンセルされました。";
   RecordButton.IsEnabled = false;
   return;
  }

  var selected = found.Where(x => selector.SelectedIndices.Contains(x.Index)).ToList();
  foreach (var choice in selected)
  {
   var session = CreateSession(choice);
   _sessions.Add(session);
   CameraPanels.Children.Add(CreateCameraCard(session));
   session.Worker.Start();
  }

  RecordButton.IsEnabled = _sessions.Count > 0;
  GlobalStatus.Text = $"{_sessions.Count} 台を選択中です。録画開始ボタンで一括録画できます。";
 }

 private CameraSession CreateSession(CameraChoice choice)
 {
  var image = new Image { Stretch = Stretch.Uniform };
  var status = new TextBlock
  {
   Text = "接続待ち",
   Foreground = new SolidColorBrush(Color.FromRgb(143, 224, 223)),
   FontSize = 11,
   FontWeight = FontWeights.SemiBold,
   VerticalAlignment = VerticalAlignment.Center
  };
  var worker = new CameraWorker(choice.Index, choice.Name);
  worker.FrameReady += bitmap => Dispatcher.BeginInvoke(() => image.Source = bitmap);
  worker.StatusChanged += message => Dispatcher.BeginInvoke(() =>
  {
   if (_recording && message.StartsWith("録画中", StringComparison.Ordinal))
    status.Text = "● REC";
   else if (message.StartsWith("接続中", StringComparison.Ordinal) || message == "プレビュー中")
    status.Text = _recording ? "● REC待機" : "● LIVE";
   else
    status.Text = message;
  });
  return new CameraSession(choice, worker, image, status);
 }

 private Border CreateCameraCard(CameraSession session)
 {
  var header = new Grid { Margin = new Thickness(2, 0, 2, 10) };
  header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
  header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
  var titleStack = new StackPanel();
  titleStack.Children.Add(new TextBlock
  {
   Text = $"CAMERA {session.Choice.Index + 1:00}",
   FontSize = 10, FontWeight = FontWeights.Bold,
   Foreground = new SolidColorBrush(Color.FromRgb(98, 201, 208))
  });
  titleStack.Children.Add(new TextBlock
  {
   Text = session.Choice.Name, FontSize = 14, FontWeight = FontWeights.SemiBold,
   Foreground = Brushes.White, Margin = new Thickness(0, 3, 8, 0),
   TextTrimming = TextTrimming.CharacterEllipsis
  });
  header.Children.Add(titleStack);
  var statusPill = new Border
  {
   Background = new SolidColorBrush(Color.FromRgb(32, 60, 75)),
   CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 5, 10, 5),
   Child = session.Status, VerticalAlignment = VerticalAlignment.Center
  };
  Grid.SetColumn(statusPill, 1);
  header.Children.Add(statusPill);

  var preview = new Border
  {
   Height = 220,
   Background = new SolidColorBrush(Color.FromRgb(8, 14, 24)),
   CornerRadius = new CornerRadius(12),
   ClipToBounds = true,
   BorderBrush = new SolidColorBrush(Color.FromRgb(38, 55, 80)),
   BorderThickness = new Thickness(1),
   Child = session.Preview
  };

  var content = new StackPanel();
  content.Children.Add(header);
  content.Children.Add(preview);
  return new Border
  {
   Width = 480,
   Margin = new Thickness(7),
   Padding = new Thickness(12),
   Background = new SolidColorBrush(Color.FromRgb(20, 31, 49)),
   BorderBrush = new SolidColorBrush(Color.FromRgb(38, 55, 80)),
   BorderThickness = new Thickness(1),
   CornerRadius = new CornerRadius(16),
   Child = content
  };
 }

 private void RecordButton_Click(object sender, RoutedEventArgs e)
 {
  if (_recording) return;
  if (_sessions.Count == 0)
  {
   GlobalStatus.Text = "録画できるカメラがありません。先にカメラを検索してください。";
   return;
  }

  try
  {
   var root = Path.GetFullPath(FolderTextBox.Text.Trim());
   _currentSessionDirectory = Path.Combine(root, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
   Directory.CreateDirectory(_currentSessionDirectory);

   int queued = 0;
   foreach (var session in _sessions)
   {
    var file = Path.Combine(_currentSessionDirectory, $"camera_{session.Choice.Index + 1:00}.mp4");
    session.Worker.BeginRecording(file);
    queued++;
   }

   _recording = true;
   _recordClock.Restart();
   RecordingElapsed.Text = "00:00:00";
   RecordingFolderLabel.Text = $"{queued} 台を録画中 · {_currentSessionDirectory}";
   RecordingBanner.Visibility = Visibility.Visible;
   _recordTimer.Start();
   RecordButton.IsEnabled = false;
   StopButton.IsEnabled = true;
   ScanButton.IsEnabled = false;
   foreach (var session in _sessions) session.Status.Text = "● REC";
   GlobalStatus.Text = $"{queued} 台のカメラに録画開始を指示しました。";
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
  foreach (var session in _sessions)
  {
   session.Worker.EndRecording();
   session.Status.Text = "● LIVE";
  }
  _recordTimer.Stop();
  _recordClock.Stop();
  _recording = false;
  RecordingBanner.Visibility = Visibility.Collapsed;
  RecordButton.IsEnabled = _sessions.Count > 0;
  StopButton.IsEnabled = false;
  ScanButton.IsEnabled = true;
  GlobalStatus.Text = $"{_sessions.Count} 台の録画を停止しました。保存先: {_currentSessionDirectory}";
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
   Process.Start("explorer.exe", "\"" + target + "\"");
  }
  catch (Exception ex) { GlobalStatus.Text = "フォルダを開けません: " + ex.Message; }
 }

 private void StopWorkers()
 {
  foreach (var session in _sessions) session.Worker.Dispose();
  _sessions.Clear();
 }

 private sealed record CameraSession(CameraChoice Choice, CameraWorker Worker, Image Preview, TextBlock Status);
 private sealed record CameraChoice(int Index, string Name);
}