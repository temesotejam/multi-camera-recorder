using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MultiCameraRecorder;

public sealed class CameraSelectionWindow : Window
{
 private readonly List<CheckBox> _checks = new();
 public IReadOnlyList<int> SelectedIndices { get; private set; } = Array.Empty<int>();

 public CameraSelectionWindow(IReadOnlyList<(int Index, string Name)> cameras, IReadOnlyCollection<int>? preselected = null)
 {
  Title = "使用するカメラを選択";
  Width = 560;
  Height = 560;
  MinWidth = 440;
  MinHeight = 380;
  WindowStartupLocation = WindowStartupLocation.CenterOwner;
  ResizeMode = ResizeMode.CanResize;
  Background = new SolidColorBrush(Color.FromRgb(11, 18, 32));
  Foreground = Brushes.White;

  var root = new Grid { Margin = new Thickness(20) };
  root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
  root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
  root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
  root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

  var title = new TextBlock { Text = "録画するカメラを選択", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
  root.Children.Add(title);

  var description = new TextBlock
  {
   Text = $"検出した {cameras.Count} 台から使用するカメラだけにチェックを入れてください。",
   Foreground = new SolidColorBrush(Color.FromRgb(160, 178, 202)),
   Margin = new Thickness(0, 8, 0, 12)
  };
  Grid.SetRow(description, 1);
  root.Children.Add(description);

  var list = new StackPanel();
  foreach (var camera in cameras)
  {
   var check = new CheckBox
   {
    Content = camera.Name,
    Tag = camera.Index,
    IsChecked = preselected == null || preselected.Contains(camera.Index),
    Foreground = Brushes.White,
    FontSize = 14,
    Padding = new Thickness(10, 10, 10, 10),
    Margin = new Thickness(0, 3, 0, 3),
    Background = new SolidColorBrush(Color.FromRgb(23, 38, 59)),
    Template = CreateCheckBoxTemplate()
   };
   _checks.Add(check);
   var row = new Border
   {
    Background = new SolidColorBrush(Color.FromRgb(23, 38, 59)),
    BorderBrush = new SolidColorBrush(Color.FromRgb(55, 75, 101)),
    BorderThickness = new Thickness(1),
    CornerRadius = new CornerRadius(10),
    Margin = new Thickness(0, 4, 0, 4),
    Child = check
   };
   check.Checked += (_, _) => { row.Background = new SolidColorBrush(Color.FromRgb(24, 57, 72)); row.BorderBrush = new SolidColorBrush(Color.FromRgb(54, 190, 190)); };
   check.Unchecked += (_, _) => { row.Background = new SolidColorBrush(Color.FromRgb(23, 38, 59)); row.BorderBrush = new SolidColorBrush(Color.FromRgb(55, 75, 101)); };
   if (check.IsChecked == true) { row.Background = new SolidColorBrush(Color.FromRgb(24, 57, 72)); row.BorderBrush = new SolidColorBrush(Color.FromRgb(54, 190, 190)); }
   list.Children.Add(row);
  }

  var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
  Grid.SetRow(scroll, 2);
  root.Children.Add(scroll);

  var footer = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 14, 0, 0) };
  var selectAll = MakeButton("すべて選択");
  selectAll.Click += (_, _) => _checks.ForEach(x => x.IsChecked = true);
  var clear = MakeButton("すべて解除");
  clear.Click += (_, _) => _checks.ForEach(x => x.IsChecked = false);
  var cancel = MakeButton("キャンセル");
  cancel.Click += (_, _) => { DialogResult = false; };
  var ok = MakeButton("このカメラで開始");
  ok.Background = new SolidColorBrush(Color.FromRgb(37, 105, 133));
  ok.Click += (_, _) =>
  {
   SelectedIndices = _checks.Where(x => x.IsChecked == true).Select(x => (int)x.Tag).ToArray();
   if (SelectedIndices.Count == 0)
   {
    MessageBox.Show(this, "少なくとも1台のカメラを選択してください。", "カメラ未選択", MessageBoxButton.OK, MessageBoxImage.Information);
    return;
   }
   DialogResult = true;
  };
  footer.Children.Add(selectAll);
  footer.Children.Add(clear);
  footer.Children.Add(cancel);
  footer.Children.Add(ok);
  Grid.SetRow(footer, 3);
  root.Children.Add(footer);
  Content = root;
 }

 private static ControlTemplate CreateCheckBoxTemplate()
 {
  var template = new ControlTemplate(typeof(CheckBox));
  var row = new FrameworkElementFactory(typeof(DockPanel));
  row.SetValue(DockPanel.LastChildFillProperty, true);
  var indicator = new FrameworkElementFactory(typeof(Border), "CheckIndicator");
  indicator.SetValue(FrameworkElement.WidthProperty, 25.0);
  indicator.SetValue(FrameworkElement.HeightProperty, 25.0);
  indicator.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 13, 0));
  indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
  indicator.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(10, 20, 34)));
  indicator.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(133, 154, 180)));
  indicator.SetValue(Border.BorderThicknessProperty, new Thickness(2));
  indicator.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
  var mark = new FrameworkElementFactory(typeof(TextBlock), "CheckMark");
  mark.SetValue(TextBlock.TextProperty, "✓");
  mark.SetValue(TextBlock.FontSizeProperty, 18.0);
  mark.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
  mark.SetValue(TextBlock.ForegroundProperty, Brushes.White);
  mark.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
  mark.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
  mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
  indicator.AppendChild(mark);
  row.AppendChild(indicator);
  var content = new FrameworkElementFactory(typeof(ContentPresenter));
  content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
  content.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
  row.AppendChild(content);
  template.VisualTree = row;
  var selected = new Trigger { Property = CheckBox.IsCheckedProperty, Value = true };
  selected.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(27, 151, 158)), "CheckIndicator"));
  selected.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(111, 239, 225)), "CheckIndicator"));
  selected.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckMark"));
  template.Triggers.Add(selected);
  var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
  hover.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(111, 169, 220)), "CheckIndicator"));
  template.Triggers.Add(hover);
  return template;
 }

 private static Button MakeButton(string text) => new()
 {
  Content = text,
  Foreground = Brushes.White,
  Background = new SolidColorBrush(Color.FromRgb(38, 55, 80)),
  BorderThickness = new Thickness(0),
  Padding = new Thickness(12, 9, 12, 9),
  Margin = new Thickness(3),
  Cursor = System.Windows.Input.Cursors.Hand
 };
}