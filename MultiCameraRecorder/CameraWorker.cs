using OpenCvSharp;
using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Media.Imaging;

namespace MultiCameraRecorder;

public sealed class CameraWorker : IDisposable
{
 private readonly int _index;
 private readonly string _name;
 private readonly object _gate = new();
 private Thread? _thread;
 private volatile bool _running;
 private string? _requestedPath;
 private bool _stopRecording;
 private VideoWriter? _writer;

 public event Action<BitmapSource>? FrameReady;
 public event Action<string>? StatusChanged;

 public CameraWorker(int index, string name) { _index = index; _name = name; }

 public void Start()
 {
  if (_running) return;
  _running = true;
  _thread = new Thread(CaptureLoop) { IsBackground = true, Name = $"Camera-{_index}" };
  _thread.Start();
 }

 public void BeginRecording(string path)
 {
  lock (_gate) { _requestedPath = path; _stopRecording = false; }
 }

 public void EndRecording()
 {
  lock (_gate) { _stopRecording = true; _requestedPath = null; }
 }

 private void CaptureLoop()
 {
  try
  {
   using var capture = new VideoCapture(_index, VideoCaptureAPIs.DSHOW);
   if (!capture.IsOpened()) { StatusChanged?.Invoke("カメラを開けません: " + _name); return; }
   capture.Set(VideoCaptureProperties.BufferSize, 1);
   StatusChanged?.Invoke("接続中: " + _name);
   using var frame = new Mat();
   var previewClock = Stopwatch.StartNew();
   long lastPreviewMs = -100;

   while (_running)
   {
    if (!capture.Read(frame) || frame.Empty()) { Thread.Sleep(5); continue; }
    HandleRecordingRequest(frame);
    if (_writer != null)
    {
     try { _writer.Write(frame); }
     catch (Exception ex) { StatusChanged?.Invoke("録画エラー: " + ex.Message); ReleaseWriter(); }
    }
    if (previewClock.ElapsedMilliseconds - lastPreviewMs >= 66)
    {
     lastPreviewMs = previewClock.ElapsedMilliseconds;
     try { var bytes = frame.ToBytes(".bmp");
      using var stream = new MemoryStream(bytes);
      var bitmap = new BitmapImage();
      bitmap.BeginInit();
      bitmap.CacheOption = BitmapCacheOption.OnLoad;
      bitmap.StreamSource = stream;
      bitmap.EndInit();
      bitmap.Freeze();
      FrameReady?.Invoke(bitmap); } catch { }
    }
   }
   ReleaseWriter();
  }
  catch (Exception ex) { StatusChanged?.Invoke("カメラエラー: " + ex.Message); }
  finally { _running = false; }
 }

 private void HandleRecordingRequest(Mat frame)
 {
  string? path = null; bool stop = false;
  lock (_gate)
  {
   if (_requestedPath != null) { path = _requestedPath; _requestedPath = null; }
   if (_stopRecording) { stop = true; _stopRecording = false; }
  }
  if (stop) ReleaseWriter();
  if (path == null) return;
  try
  {
   var size = new OpenCvSharp.Size(frame.Width, frame.Height);
   _writer = new VideoWriter(path, FourCC.MP4V, 30.0, size);
   if (!_writer.IsOpened()) { ReleaseWriter(); StatusChanged?.Invoke("MP4を作成できませんでした: " + path); return; }
   StatusChanged?.Invoke("録画中: " + Path.GetFileName(path));
  }
  catch (Exception ex) { ReleaseWriter(); StatusChanged?.Invoke("録画開始エラー: " + ex.Message); }
 }

 private void ReleaseWriter()
 {
  try { _writer?.Release(); _writer?.Dispose(); } catch { }
  _writer = null;
  StatusChanged?.Invoke("プレビュー中");
 }

 public void Dispose()
 {
  _running = false;
  if (_thread != null && _thread.IsAlive) _thread.Join(2500);
  ReleaseWriter();
 }
}