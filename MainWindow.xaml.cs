using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Kubeczki
{
    public class DesignLayer
    {
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "Text";
        public string? ShapeType { get; set; }
        public bool FlipX { get; set; }
        public bool HasShadow { get; set; }
        public BitmapSource? OriginalBitmap { get; set; }
        public double Brightness { get; set; }
        public double Contrast { get; set; }
        public double Saturation { get; set; }
        public bool Grayscale { get; set; }
        public bool Sepia { get; set; }
        public bool RemoveWhiteBg { get; set; }
        public string Mask { get; set; } = "None";

        public FrameworkElement Element { get; set; } = null!;
        public ScaleTransform Scale { get; set; } = new(1, 1);
        public RotateTransform Rotate { get; set; } = new(0);
        public override string ToString() => Name;
    }

    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _animTimer;
        private readonly List<DesignLayer> _layers = new();
        private readonly Stack<string> _undoStack = new();
        private static readonly JsonSerializerOptions SafeJsonOpts = new() { MaxDepth = 16, WriteIndented = true };
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OGS", "Kubeczki", "settings.json");

        private DesignLayer? _selectedLayer;
        private bool _isDragging3D, _isDraggingLayer, _isDark = true, _suppressUiEvents;
        private Point _lastMouse3D, _dragOffset;
        private double _rotDirection = 1.0;
        private string _lang = "PL";
        private ImageBrush? _scenePhotoBrush;

        private GeometryModel3D _modPrint = new(), _modOuter = new(), _modRim = new(), _modInner = new(), _modHandle = new();

        public MainWindow()
        {
            SecurityShield.Initialize();
            InitializeComponent();
            LoadUserSettings();

            CmbFonts.ItemsSource = Fonts.SystemFontFamilies.OrderBy(f => f.Source).ToList();
            CmbFonts.SelectedItem = Fonts.SystemFontFamilies.FirstOrDefault(f => f.Source == "Segoe UI") ?? Fonts.SystemFontFamilies.First();

            ApplyLightingPreset("Studio");
            BuildMugScene(MugPreset.Classic330);
            AddDefaultWelcomeText();

            _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _animTimer.Tick += (_, _) =>
            {
                if (ChkAutoRotate.IsChecked == true && !_isDragging3D)
                    RotY.Angle = (RotY.Angle + SldRotSpeed.Value * _rotDirection) % 360.0;
            };
            _animTimer.Start();
        }

        private void LoadUserSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), SafeJsonOpts);
                    if (s != null)
                    {
                        _isDark = s.IsDark;
                        _lang = s.Language ?? "PL";
                        ApplyThemeResources();
                        foreach (ComboBoxItem ci in CmbLang.Items)
                            if (ci.Tag?.ToString() == _lang) { CmbLang.SelectedItem = ci; break; }
                        ApplyLanguage();
                    }
                }
            }
            catch { }
        }

        private void SaveUserSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new AppSettings { IsDark = _isDark, Language = _lang }, SafeJsonOpts));
            }
            catch { }
        }

        private void BtnShield_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(SecurityShield.GetStatusReport(), "KUBECZKI 4.0.0 — Tarcza Bezpieczeństwa OGŚ", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ApplyLightingPreset(string preset)
        {
            var g = new Model3DGroup();
            switch (preset)
            {
                case "Warm":
                    g.Children.Add(new AmbientLight(Color.FromRgb(72, 60, 52)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(255, 224, 185), new Vector3D(-0.5, -0.45, -0.8)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(220, 175, 130), new Vector3D(0.75, -0.2, -0.4)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(255, 240, 210), new Vector3D(0.1, 0.35, 0.9)));
                    break;
                case "Cool":
                    g.Children.Add(new AmbientLight(Color.FromRgb(54, 66, 84)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(215, 236, 255), new Vector3D(-0.5, -0.5, -0.8)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(135, 180, 245), new Vector3D(0.8, -0.25, -0.35)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(200, 220, 240), new Vector3D(0.05, 0.3, 0.9)));
                    break;
                case "Dramatic":
                    g.Children.Add(new AmbientLight(Color.FromRgb(28, 30, 36)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(255, 255, 255), new Vector3D(-0.85, -0.35, -0.55)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(70, 95, 140), new Vector3D(0.9, 0.1, -0.2)));
                    break;
                default:
                    g.Children.Add(new AmbientLight(Color.FromRgb(66, 70, 80)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(232, 236, 244), new Vector3D(-0.5, -0.5, -0.8)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(158, 180, 216), new Vector3D(0.8, -0.2, -0.35)));
                    g.Children.Add(new DirectionalLight(Color.FromRgb(216, 207, 196), new Vector3D(0.1, 0.3, 0.9)));
                    break;
            }
            LightsVisual.Content = g;
        }

        private void CmbLighting_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded && CmbLighting.SelectedItem is ComboBoxItem ci && ci.Tag is string preset) ApplyLightingPreset(preset);
        }

        private void PushUndo() { try { _undoStack.Push(JsonSerializer.Serialize(BuildProjectSnapshot(), SafeJsonOpts)); } catch { } }

        private void BtnUndo_Click(object sender, RoutedEventArgs e)
        {
            if (_undoStack.Count == 0) return;
            var proj = JsonSerializer.Deserialize<KubekProject>(_undoStack.Pop(), SafeJsonOpts);
            if (proj != null) LoadProjectSnapshot(proj);
            TxtStatus.Text = "Cofnięto ostatnią zmianę.";
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Key == Key.Z) { BtnUndo_Click(this, new RoutedEventArgs()); e.Handled = true; }
                else if (e.Key == Key.D) { BtnDuplicate_Click(this, new RoutedEventArgs()); e.Handled = true; }
            }
        }

        private void AddDefaultWelcomeText()
        {
            var tb = new TextBlock
            {
                Text = "KUBECZKI 4.0", FontSize = 36, FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Segoe UI"), Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            var layer = CreateLayer(tb, "TXT: KUBECZKI 4.0", "Text");
            Canvas.SetLeft(tb, 115); Canvas.SetTop(tb, 80);
            SelectLayer(layer);
        }

        private void BuildMugScene(MugPreset preset)
        {
            var meshes = MugMeshBuilder.Build(preset);
            var group = new Model3DGroup();
            _modPrint = new GeometryModel3D { Geometry = meshes.PrintWrap };
            _modOuter = new GeometryModel3D { Geometry = meshes.OuterBase };
            _modRim = new GeometryModel3D { Geometry = meshes.Rim };
            _modInner = new GeometryModel3D { Geometry = meshes.InnerWall };
            _modHandle = new GeometryModel3D { Geometry = meshes.Handle };

            group.Children.Add(_modOuter); group.Children.Add(_modPrint); group.Children.Add(_modRim);
            if (meshes.InnerWall.Positions.Count > 0) group.Children.Add(_modInner);
            if (meshes.Handle.Positions.Count > 0) group.Children.Add(_modHandle);
            MugVisual.Content = group;
            UpdateMaterials();
        }

        private MaterialGroup MakeCeramicMaterial(Brush diffuseBrush, double gloss)
        {
            var mg = new MaterialGroup();
            mg.Children.Add(new DiffuseMaterial(diffuseBrush));
            if (gloss > 0.02)
            {
                byte sv = (byte)(gloss * 200);
                mg.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(sv, sv, sv)), 22 + gloss * 95));
            }
            return mg;
        }

        private void UpdateMaterials()
        {
            if (_modPrint == null) return;
            double gloss = SldGloss?.Value ?? 0.65;
            var printBrush = new VisualBrush(DesignCanvas) { Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.RelativeToBoundingBox };
            RenderOptions.SetCachingHint(printBrush, CachingHint.Cache);

            _modPrint.Material = MakeCeramicMaterial(printBrush, gloss);
            _modOuter.Material = MakeCeramicMaterial(ParseBrush(HexOuter.Text, Colors.White), gloss);
            _modRim.Material = MakeCeramicMaterial(ParseBrush(HexRim.Text, Colors.White), gloss);
            _modInner.Material = MakeCeramicMaterial(ParseBrush(HexInner.Text, Colors.White), gloss * 0.75);
            _modHandle.Material = MakeCeramicMaterial(ParseBrush(HexHandle.Text, Colors.White), gloss);

            DesignCanvas.Background = ParseBrush(HexWrapBg.Text, Colors.White);
            ViewportContainer.Background = _scenePhotoBrush ?? (Brush)ParseBrush(HexSceneBg.Text, Color.FromRgb(30, 36, 48));
        }

        private static SolidColorBrush ParseBrush(string? hex, Color fallback)
        {
            try { if (!string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex.Trim()) is Color c) return new SolidColorBrush(c); } catch { }
            return new SolidColorBrush(fallback);
        }

        private DesignLayer CreateLayer(FrameworkElement el, string name, string kind)
        {
            var scale = new ScaleTransform(1, 1); var rotate = new RotateTransform(0);
            var tg = new TransformGroup(); tg.Children.Add(scale); tg.Children.Add(rotate);
            el.RenderTransform = tg; el.RenderTransformOrigin = new Point(0.5, 0.5); el.Cursor = Cursors.SizeAll;

            var layer = new DesignLayer { Name = name, Kind = kind, Element = el, Scale = scale, Rotate = rotate };
            el.Tag = layer; DesignCanvas.Children.Add(el); _layers.Add(layer);
            RefreshLayerList();
            return layer;
        }

        private void RefreshLayerList()
        {
            _suppressUiEvents = true;
            LstLayers.ItemsSource = null;
            LstLayers.ItemsSource = _layers.AsEnumerable().Reverse().ToList();
            if (_selectedLayer != null) LstLayers.SelectedItem = _selectedLayer;
            _suppressUiEvents = false;
        }

        private void SelectLayer(DesignLayer? layer)
        {
            _selectedLayer = layer; _suppressUiEvents = true; LstLayers.SelectedItem = layer;
            if (layer != null)
            {
                double sx = Math.Abs(layer.Scale.ScaleX), sy = Math.Abs(layer.Scale.ScaleY);
                SldScaleX.Value = Math.Clamp(sx, SldScaleX.Minimum, SldScaleX.Maximum);
                SldScaleY.Value = Math.Clamp(sy, SldScaleY.Minimum, SldScaleY.Maximum);
                SldRotate.Value = layer.Rotate.Angle; SldOpacity.Value = layer.Element.Opacity;
                TxtScaleXVal.Text = $"{Math.Round(sx * 100)}%"; TxtScaleYVal.Text = $"{Math.Round(sy * 100)}%";
                TxtRotateVal.Text = $"{Math.Round(layer.Rotate.Angle)}°"; TxtOpacityVal.Text = $"{Math.Round(layer.Element.Opacity * 100)}%";

                if (layer.Kind == "Text" && layer.Element is TextBlock tb)
                {
                    TextPropsPanel.Visibility = Visibility.Visible; ImagePropsPanel.Visibility = Visibility.Collapsed;
                    TxtLayerContent.Visibility = Visibility.Visible; CmbFonts.Visibility = Visibility.Visible; TxtFontSize.Visibility = Visibility.Visible; ChkBold.Visibility = Visibility.Visible;
                    TxtLayerContent.Text = tb.Text; TxtFontSize.Text = tb.FontSize.ToString("0");
                    ChkBold.IsChecked = tb.FontWeight == FontWeights.Bold; ChkTextShadow.IsChecked = layer.HasShadow;
                    CmbFonts.SelectedItem = tb.FontFamily;
                    if (tb.Foreground is SolidColorBrush scb) TxtTextColor.Text = $"#{scb.Color.R:X2}{scb.Color.G:X2}{scb.Color.B:X2}";
                }
                else if (layer.Kind == "Shape" && layer.Element is System.Windows.Shapes.Path p)
                {
                    TextPropsPanel.Visibility = Visibility.Visible; ImagePropsPanel.Visibility = Visibility.Collapsed;
                    TxtLayerContent.Visibility = Visibility.Collapsed; CmbFonts.Visibility = Visibility.Collapsed; TxtFontSize.Visibility = Visibility.Collapsed; ChkBold.Visibility = Visibility.Collapsed;
                    ChkTextShadow.IsChecked = layer.HasShadow;
                    if (p.Fill is SolidColorBrush scb) TxtTextColor.Text = $"#{scb.Color.R:X2}{scb.Color.G:X2}{scb.Color.B:X2}";
                }
                else if (layer.Kind == "Image")
                {
                    TextPropsPanel.Visibility = Visibility.Collapsed; ImagePropsPanel.Visibility = Visibility.Visible;
                    SldBright.Value = layer.Brightness; SldContrast.Value = layer.Contrast; SldSat.Value = layer.Saturation;
                    ChkGray.IsChecked = layer.Grayscale; ChkSepia.IsChecked = layer.Sepia; ChkRemoveWhite.IsChecked = layer.RemoveWhiteBg;
                    foreach (ComboBoxItem ci in CmbMask.Items) if (ci.Tag?.ToString() == layer.Mask) { CmbMask.SelectedItem = ci; break; }
                }
            }
            else { TextPropsPanel.Visibility = Visibility.Collapsed; ImagePropsPanel.Visibility = Visibility.Collapsed; }
            _suppressUiEvents = false;
        }

        private void BtnTilePattern_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null || _selectedLayer.Kind != "Image" || _selectedLayer.OriginalBitmap == null)
            {
                TxtStatus.Text = "Zaznacz warstwę obrazka, aby wygenerować wzór kafelkowy.";
                return;
            }
            PushUndo();
            var filtered = ImageProcessor.ApplyFilters(_selectedLayer.OriginalBitmap, _selectedLayer.Brightness, _selectedLayer.Contrast, _selectedLayer.Saturation, _selectedLayer.Grayscale, _selectedLayer.Sepia, _selectedLayer.RemoveWhiteBg);
            var tiled = ImageProcessor.GenerateTiledPattern(filtered, 6, 3);
            _selectedLayer.OriginalBitmap = tiled;
            _selectedLayer.Brightness = 0; _selectedLayer.Contrast = 0; _selectedLayer.Saturation = 0;
            _selectedLayer.Grayscale = false; _selectedLayer.Sepia = false; _selectedLayer.RemoveWhiteBg = false; _selectedLayer.Mask = "None";

            if (_selectedLayer.Element is Image img)
            {
                img.Source = tiled; img.Stretch = Stretch.Fill; img.Width = DesignCanvas.Width; img.Height = DesignCanvas.Height;
                Canvas.SetLeft(img, 0); Canvas.SetTop(img, 0); img.Clip = null;
            }
            _selectedLayer.Scale.ScaleX = 1; _selectedLayer.Scale.ScaleY = 1; _selectedLayer.Rotate.Angle = 0;
            SelectLayer(_selectedLayer);
            TxtStatus.Text = "Wygenerowano wzór kafelkowy.";
        }

        private void ApplyImageFilters(DesignLayer layer)
        {
            if (layer.Kind != "Image" || layer.OriginalBitmap == null || layer.Element is not Image img) return;
            img.Source = ImageProcessor.ApplyFilters(layer.OriginalBitmap, layer.Brightness, layer.Contrast, layer.Saturation, layer.Grayscale, layer.Sepia, layer.RemoveWhiteBg);
            ApplyMask(layer);
        }

        private void ApplyMask(DesignLayer layer) { if (layer.Element is Image img) img.Clip = ImageProcessor.BuildMaskGeometry(layer.Mask, img.Width, img.Height); }

        private void ImgFilter_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUiEvents || _selectedLayer == null || _selectedLayer.Kind != "Image") return;
            _selectedLayer.Brightness = SldBright.Value; _selectedLayer.Contrast = SldContrast.Value; _selectedLayer.Saturation = SldSat.Value;
            _selectedLayer.Grayscale = ChkGray.IsChecked == true; _selectedLayer.Sepia = ChkSepia.IsChecked == true; _selectedLayer.RemoveWhiteBg = ChkRemoveWhite.IsChecked == true;
            ApplyImageFilters(_selectedLayer);
        }

        private void CmbMask_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUiEvents || _selectedLayer == null || _selectedLayer.Kind != "Image") return;
            if (CmbMask.SelectedItem is ComboBoxItem ci && ci.Tag is string m) { _selectedLayer.Mask = m; ApplyMask(_selectedLayer); }
        }

        private void BtnResetFilters_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null || _selectedLayer.Kind != "Image") return;
            _selectedLayer.Brightness = 0; _selectedLayer.Contrast = 0; _selectedLayer.Saturation = 0;
            _selectedLayer.Grayscale = false; _selectedLayer.Sepia = false; _selectedLayer.RemoveWhiteBg = false; _selectedLayer.Mask = "None";
            SelectLayer(_selectedLayer); ApplyImageFilters(_selectedLayer);
        }

        private static System.Windows.Shapes.Path CreateShapeElement(string shapeType, Brush fill)
        {
            string data = shapeType switch
            {
                "Heart" => "M 50,92 C 20,70 0,48 0,28 C 0,12 12,0 28,0 C 38,0 46,6 50,15 C 54,6 62,0 72,0 C 88,0 100,12 100,28 C 100,48 80,70 50,92 Z",
                "Star" => "M 50,2 L 63,36 L 98,38 L 71,60 L 80,95 L 50,75 L 20,95 L 29,60 L 2,38 L 37,36 Z",
                _ => "M 50,0 A 50,50 0 1 1 49.99,0 Z"
            };
            return new System.Windows.Shapes.Path { Data = Geometry.Parse(data), Fill = fill, Stretch = Stretch.Uniform, Width = 90, Height = 90 };
        }

        private void BtnAddShape_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string st) return;
            PushUndo();
            var color = st == "Heart" ? Colors.Crimson : (st == "Star" ? Colors.Gold : Color.FromRgb(59, 130, 246));
            var p = CreateShapeElement(st, new SolidColorBrush(color));
            Canvas.SetLeft(p, 185); Canvas.SetTop(p, 60);
            var layer = CreateLayer(p, $"SHP: {st}", "Shape"); layer.ShapeType = st; SelectLayer(layer);
        }

        private void Align_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null || sender is not Button btn || btn.Tag is not string mode) return;
            PushUndo();
            var el = _selectedLayer.Element;
            double w = double.IsNaN(el.Width) ? el.ActualWidth : el.Width, h = double.IsNaN(el.Height) ? el.ActualHeight : el.Height;
            switch (mode)
            {
                case "Left": Canvas.SetLeft(el, 10); break;
                case "Right": Canvas.SetLeft(el, DesignCanvas.Width - w - 10); break;
                case "Top": Canvas.SetTop(el, 10); break;
                case "Bottom": Canvas.SetTop(el, DesignCanvas.Height - h - 10); break;
                case "Center": Canvas.SetLeft(el, (DesignCanvas.Width - w) / 2.0); Canvas.SetTop(el, (DesignCanvas.Height - h) / 2.0); break;
            }
        }

        private void BtnDuplicate_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null) return;
            PushUndo();
            var sl = SerializeLayer(_selectedLayer); sl.Left += 18; sl.Top += 14; sl.Name += " (kopia)";
            var copy = DeserializeLayer(sl); if (copy != null) SelectLayer(copy);
        }

        private SavedLayer SerializeLayer(DesignLayer l)
        {
            var sl = new SavedLayer
            {
                Name = l.Name, Kind = l.Kind, ShapeType = l.ShapeType,
                Left = double.IsNaN(Canvas.GetLeft(l.Element)) ? 0 : Canvas.GetLeft(l.Element),
                Top = double.IsNaN(Canvas.GetTop(l.Element)) ? 0 : Canvas.GetTop(l.Element),
                Width = l.Element.Width, Height = l.Element.Height,
                ScaleX = Math.Abs(l.Scale.ScaleX), ScaleY = Math.Abs(l.Scale.ScaleY),
                FlipX = l.FlipX, Rotate = l.Rotate.Angle, Opacity = l.Element.Opacity,
                HasShadow = l.HasShadow, Brightness = l.Brightness, Contrast = l.Contrast,
                Saturation = l.Saturation, Grayscale = l.Grayscale, Sepia = l.Sepia, RemoveWhiteBg = l.RemoveWhiteBg, Mask = l.Mask
            };
            if (l.Kind == "Text" && l.Element is TextBlock tb)
            {
                sl.Text = tb.Text; sl.FontFamily = tb.FontFamily.Source; sl.FontSize = tb.FontSize; sl.IsBold = tb.FontWeight == FontWeights.Bold;
                if (tb.Foreground is SolidColorBrush scb) sl.ColorHex = $"#{scb.Color.R:X2}{scb.Color.G:X2}{scb.Color.B:X2}";
            }
            else if (l.Kind == "Shape" && l.Element is System.Windows.Shapes.Path p && p.Fill is SolidColorBrush scb)
                sl.ColorHex = $"#{scb.Color.R:X2}{scb.Color.G:X2}{scb.Color.B:X2}";
            else if (l.Kind == "Image" && l.OriginalBitmap != null)
            {
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(l.OriginalBitmap));
                using var ms = new MemoryStream(); enc.Save(ms); sl.ImageBase64 = Convert.ToBase64String(ms.ToArray());
            }
            return sl;
        }

        private DesignLayer? DeserializeLayer(SavedLayer sl)
        {
            FrameworkElement? el = null; BitmapSource? origBmp = null;
            if (sl.Kind == "Text")
                el = new TextBlock { Text = sl.Text ?? "", FontFamily = new FontFamily(sl.FontFamily ?? "Segoe UI"), FontSize = sl.FontSize, FontWeight = sl.IsBold ? FontWeights.Bold : FontWeights.Normal, Foreground = ParseBrush(sl.ColorHex, Colors.Black) };
            else if (sl.Kind == "Shape")
            {
                el = CreateShapeElement(sl.ShapeType ?? "Heart", ParseBrush(sl.ColorHex, Colors.Crimson));
                if (!double.IsNaN(sl.Width) && sl.Width > 0) el.Width = sl.Width;
                if (!double.IsNaN(sl.Height) && sl.Height > 0) el.Height = sl.Height;
            }
            else if (sl.Kind == "Image" && !string.IsNullOrEmpty(sl.ImageBase64))
            {
                byte[] bytes = Convert.FromBase64String(sl.ImageBase64);
                var bmp = new BitmapImage();
                using (var ms = new MemoryStream(bytes)) { bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.EndInit(); }
                bmp.Freeze(); origBmp = bmp;
                el = new Image { Source = bmp, Width = sl.Width, Height = sl.Height, Stretch = Stretch.Fill };
            }
            if (el == null) return null;

            Canvas.SetLeft(el, sl.Left); Canvas.SetTop(el, sl.Top); el.Opacity = sl.Opacity;
            var layer = CreateLayer(el, sl.Name, sl.Kind);
            layer.ShapeType = sl.ShapeType; layer.FlipX = sl.FlipX; layer.HasShadow = sl.HasShadow;
            layer.Scale.ScaleX = (sl.FlipX ? -1 : 1) * sl.ScaleX; layer.Scale.ScaleY = sl.ScaleY; layer.Rotate.Angle = sl.Rotate;
            layer.OriginalBitmap = origBmp; layer.Brightness = sl.Brightness; layer.Contrast = sl.Contrast; layer.Saturation = sl.Saturation;
            layer.Grayscale = sl.Grayscale; layer.Sepia = sl.Sepia; layer.RemoveWhiteBg = sl.RemoveWhiteBg; layer.Mask = sl.Mask;

            if (layer.HasShadow) el.Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 2, Opacity = 0.75, Color = Colors.Black };
            if (layer.Kind == "Image") ApplyImageFilters(layer);
            return layer;
        }

        private KubekProject BuildProjectSnapshot()
        {
            var proj = new KubekProject
            {
                Model = (CmbModel.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Classic330",
                Lighting = (CmbLighting.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Studio",
                HexOuter = HexOuter.Text, HexInner = HexInner.Text, HexRim = HexRim.Text,
                HexHandle = HexHandle.Text, HexWrapBg = HexWrapBg.Text, HexSceneBg = HexSceneBg.Text, Gloss = SldGloss.Value
            };
            foreach (var l in _layers) proj.Layers.Add(SerializeLayer(l));
            return proj;
        }

        private void LoadProjectSnapshot(KubekProject proj)
        {
            _layers.Clear(); DesignCanvas.Children.Clear();
            HexOuter.Text = proj.HexOuter; HexInner.Text = proj.HexInner; HexRim.Text = proj.HexRim;
            HexHandle.Text = proj.HexHandle; HexWrapBg.Text = proj.HexWrapBg; HexSceneBg.Text = proj.HexSceneBg; SldGloss.Value = proj.Gloss;
            foreach (ComboBoxItem item in CmbModel.Items) if (item.Tag?.ToString() == proj.Model) { CmbModel.SelectedItem = item; break; }
            foreach (ComboBoxItem item in CmbLighting.Items) if (item.Tag?.ToString() == proj.Lighting) { CmbLighting.SelectedItem = item; break; }
            foreach (var sl in proj.Layers) DeserializeLayer(sl);
            SelectLayer(_layers.LastOrDefault()); UpdateMaterials();
        }

        private void BtnSaveProject_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "Projekt KUBECZKI|*.kubek", FileName = "MojKubek.kubek" };
            if (dlg.ShowDialog() != true) return;
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(BuildProjectSnapshot(), SafeJsonOpts));
            TxtStatus.Text = $"Zapisano projekt: {Path.GetFileName(dlg.FileName)}";
        }

        private void BtnOpenProject_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Projekt KUBECZKI|*.kubek" };
            if (dlg.ShowDialog() != true) return;
            if (!SecurityShield.IsSafeProjectFile(dlg.FileName, out string reason))
            {
                MessageBox.Show(reason, "🛡️ Tarcza Bezpieczeństwa OGŚ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var proj = JsonSerializer.Deserialize<KubekProject>(File.ReadAllText(dlg.FileName), SafeJsonOpts);
                if (proj != null) { LoadProjectSnapshot(proj); TxtStatus.Text = $"Wczytano bezpiecznie: {Path.GetFileName(dlg.FileName)}"; }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "KUBECZKI 4.0.0", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void CmbLang_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded && CmbLang.SelectedItem is ComboBoxItem item && item.Tag is string lang) { _lang = lang; ApplyLanguage(); SaveUserSettings(); }
        }

        private void ApplyLanguage()
        {
            if (_lang == "EN")
            {
                Title = "KUBECZKI 4.0.0 — 3D Studio + OGŚ Shield";
                BtnOpenProj.Content = "📂 Open"; BtnSaveProj.Content = "💾 Save"; BtnUndo.Content = "↩ Undo"; BtnShield.Content = "🛡️ Shield OK";
                ChkMirrorSublim.Content = "Sublimation"; BtnExportPrint.Content = "🖨️ 300 DPI"; BtnExportSnap.Content = "📸 PNG 3D";
                BtnExportPack.Content = "📦 Mockup Pack"; BtnExportMp4.Content = "🎬 MP4 HD";
                TxtHint3D.Text = "🖱️ Drag to rotate • Scroll to zoom";
                BtnCamFront.Content = "Front"; BtnCamLeft.Content = "Left"; BtnCamRight.Content = "Right"; BtnCamHandle.Content = "Handle";
                ChkAutoRotate.Content = "Auto-rotate"; LblSpeed.Text = "Speed:"; ChkTransparentPng.Content = "Transparent PNG";
                LblFlatTitle.Text = "Flat Print Layout (210 × 95 mm)"; ChkGuides.Content = "Guides"; LblDragHint.Text = "Drag • Scroll = scale";
                BtnAddImg.Content = "🖼️ Image"; BtnAddTxt.Content = "🔤 Text"; BtnFitCover.Content = "⤢ Fill"; BtnStretchFull.Content = "↔ 100%"; BtnTilePattern.Content = "⊞ Tiles";
                TabLayers.Header = "📑 Layers & Effects"; TabColors.Header = "🎨 Colors & 3D Scene";
                LblAlign.Text = "Align:"; ChkLockAspect.Content = "🔗 Aspect"; LblScaleX.Text = "Width (X):"; LblScaleY.Text = "Height (Y):"; LblRotate.Text = "Rotate:"; LblOpacity.Text = "Opacity:";
                LblTextProps.Text = "Text / Shape:"; ChkTextShadow.Content = "Shadow"; LblTextColor.Text = "Color (#HEX):";
                LblImgFilters.Text = "Image Filters & Mask"; LblBright.Text = "Brightness:"; LblContrast.Text = "Contrast:"; LblSat.Text = "Saturation:";
                ChkGray.Content = "Grayscale"; ChkRemoveWhite.Content = "✨ Remove white bg"; LblMask.Text = "Mask:";
                LblLighting.Text = "3D Lighting:"; LblColOuter.Text = "Mug Base:"; LblColInner.Text = "Interior:"; LblColRim.Text = "Rim / Cap:";
                LblColHandle.Text = "Handle:"; LblColWrap.Text = "Print Bg:"; LblColScene.Text = "3D Scene Bg:"; BtnScenePhoto.Content = "🖼️ Photo"; LblGloss.Text = "Ceramic Gloss:";
                BtnTheme.Content = _isDark ? "☀️ Light" : "🌙 Dark";
            }
            else if (_lang == "DE")
            {
                Title = "KUBECZKI 4.0.0 — 3D Studio + OGŚ Schutz";
                BtnOpenProj.Content = "📂 Öffnen"; BtnSaveProj.Content = "💾 Speichern"; BtnUndo.Content = "↩ Zurück"; BtnShield.Content = "🛡️ Schutz OK";
                ChkMirrorSublim.Content = "Sublimation"; BtnExportPrint.Content = "🖨️ 300 DPI"; BtnExportSnap.Content = "📸 PNG 3D";
                BtnExportPack.Content = "📦 Mockup Pack"; BtnExportMp4.Content = "🎬 MP4 HD";
                TxtHint3D.Text = "🖱️ Ziehen zum Drehen • Mausrad = Zoom";
                BtnCamFront.Content = "Vorne"; BtnCamLeft.Content = "Links"; BtnCamRight.Content = "Rechts"; BtnCamHandle.Content = "Henkel";
                ChkAutoRotate.Content = "Auto-Drehung"; LblSpeed.Text = "Tempo:"; ChkTransparentPng.Content = "Transparenter PNG";
                LblFlatTitle.Text = "Druckvorlage (210 × 95 mm)"; ChkGuides.Content = "Hilfslinien"; LblDragHint.Text = "Ziehen • Rad = Größe";
                BtnAddImg.Content = "🖼️ Bild"; BtnAddTxt.Content = "🔤 Text"; BtnFitCover.Content = "⤢ Füllen"; BtnStretchFull.Content = "↔ 100%"; BtnTilePattern.Content = "⊞ Kacheln";
                TabLayers.Header = "📑 Ebenen & Effekte"; TabColors.Header = "🎨 Farben & 3D-Szene";
                LblAlign.Text = "Ausrichten:"; ChkLockAspect.Content = "🔗 Proportion"; LblScaleX.Text = "Breite (X):"; LblScaleY.Text = "Höhe (Y):"; LblRotate.Text = "Drehung:"; LblOpacity.Text = "Deckkraft:";
                LblTextProps.Text = "Text / Form:"; ChkTextShadow.Content = "Schatten"; LblTextColor.Text = "Farbe (#HEX):";
                LblImgFilters.Text = "Bildfilter & Maske"; LblBright.Text = "Helligkeit:"; LblContrast.Text = "Kontrast:"; LblSat.Text = "Sättigung:";
                ChkGray.Content = "Schwarzweiß"; ChkRemoveWhite.Content = "✨ Weiß entfernen"; LblMask.Text = "Maske:";
                LblLighting.Text = "3D-Licht:"; LblColOuter.Text = "Tassenbasis:"; LblColInner.Text = "Innenfarbe:"; LblColRim.Text = "Rand / Deckel:";
                LblColHandle.Text = "Henkel:"; LblColWrap.Text = "Druck-Bg:"; LblColScene.Text = "3D-Hintergrund:"; BtnScenePhoto.Content = "🖼️ Foto"; LblGloss.Text = "Keramikglanz:";
                BtnTheme.Content = _isDark ? "☀️ Hell" : "🌙 Dunkel";
            }
            else
            {
                Title = "KUBECZKI 4.0.0 — Studio 3D + Tarcza OGŚ";
                BtnOpenProj.Content = "📂 Otwórz"; BtnSaveProj.Content = "💾 Zapisz"; BtnUndo.Content = "↩ Cofnij"; BtnShield.Content = "🛡️ Tarcza OK";
                ChkMirrorSublim.Content = "Sublimacja"; BtnExportPrint.Content = "🖨️ 300 DPI"; BtnExportSnap.Content = "📸 PNG 3D";
                BtnExportPack.Content = "📦 Mockup Pack"; BtnExportMp4.Content = "🎬 MP4 HD";
                TxtHint3D.Text = "🖱️ Przeciągnij, aby obrócić • Kółko = przybliżenie";
                BtnCamFront.Content = "Przód"; BtnCamLeft.Content = "Lewo"; BtnCamRight.Content = "Prawo"; BtnCamHandle.Content = "Ucho";
                ChkAutoRotate.Content = "Auto-obrót"; LblSpeed.Text = "Prędkość:"; ChkTransparentPng.Content = "Przezroczyste tło PNG";
                LblFlatTitle.Text = "Płaski układ nadruku (210 × 95 mm)"; ChkGuides.Content = "Siatka"; LblDragHint.Text = "Przeciągaj • Kółko = skala";
                BtnAddImg.Content = "🖼️ Obraz"; BtnAddTxt.Content = "🔤 Tekst"; BtnFitCover.Content = "⤢ Wypełnij"; BtnStretchFull.Content = "↔ 100%"; BtnTilePattern.Content = "⊞ Kafelki";
                TabLayers.Header = "📑 Warstwy i Efekty"; TabColors.Header = "🎨 Kolory i Scena 3D";
                LblAlign.Text = "Wyrównaj:"; ChkLockAspect.Content = "🔗 Proporcje"; LblScaleX.Text = "Szerokość (X):"; LblScaleY.Text = "Wysokość (Y):"; LblRotate.Text = "Obrót:"; LblOpacity.Text = "Krycie:";
                LblTextProps.Text = "Ustawienia napisu / kształtu:"; ChkTextShadow.Content = "Cień"; LblTextColor.Text = "Kolor (#HEX):";
                LblImgFilters.Text = "Filtry zdjęcia i maska"; LblBright.Text = "Jasność:"; LblContrast.Text = "Kontrast:"; LblSat.Text = "Nasycenie:";
                ChkGray.Content = "Czarno-biały"; ChkRemoveWhite.Content = "✨ Usuń białe tło"; LblMask.Text = "Maska:";
                LblLighting.Text = "Oświetlenie 3D:"; LblColOuter.Text = "Baza kubka:"; LblColInner.Text = "Wnętrze:"; LblColRim.Text = "Rant / Korek:";
                LblColHandle.Text = "Ucho:"; LblColWrap.Text = "Tło nadruku:"; LblColScene.Text = "Tło sceny 3D:"; BtnScenePhoto.Content = "🖼️ Zdjęcie"; LblGloss.Text = "Połysk ceramiki:";
                BtnTheme.Content = _isDark ? "☀️ Jasny" : "🌙 Ciemny";
            }
        }

        private void ChkGuides_Changed(object sender, RoutedEventArgs e) { if (GuidesOverlay != null) GuidesOverlay.Visibility = ChkGuides.IsChecked == true ? Visibility.Visible : Visibility.Collapsed; }

        private void BtnScenePhoto_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Obrazy|*.png;*.jpg;*.jpeg;*.bmp;*.webp" };
            if (dlg.ShowDialog() != true) return;
            if (!SecurityShield.IsSafeImageFile(dlg.FileName, out string reason))
            {
                MessageBox.Show(reason, "🛡️ Tarcza Bezpieczeństwa OGŚ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var bmp = new BitmapImage(); bmp.BeginInit(); bmp.UriSource = new Uri(dlg.FileName); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit();
            _scenePhotoBrush = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
            BtnClearPhoto.Visibility = Visibility.Visible; UpdateMaterials();
        }

        private void BtnClearScenePhoto_Click(object sender, RoutedEventArgs e) { _scenePhotoBrush = null; BtnClearPhoto.Visibility = Visibility.Collapsed; UpdateMaterials(); }

        private void CmbModel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded && CmbModel.SelectedItem is ComboBoxItem item && item.Tag is string tag && Enum.TryParse<MugPreset>(tag, out var preset))
            {
                if ((preset == MugPreset.Enamel || preset == MugPreset.Bidon600) && HexRim.Text == "#FFFFFF") HexRim.Text = "#18181B";
                BuildMugScene(preset); TxtStatus.Text = $"{item.Content}";
            }
        }

        private void BtnAddImage_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Obrazy|*.png;*.jpg;*.jpeg;*.bmp;*.webp" };
            if (dlg.ShowDialog() != true) return;
            if (!SecurityShield.IsSafeImageFile(dlg.FileName, out string reason))
            {
                MessageBox.Show(reason, "🛡️ Tarcza Bezpieczeństwa OGŚ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            PushUndo();
            var bmp = new BitmapImage(); bmp.BeginInit(); bmp.UriSource = new Uri(dlg.FileName); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze();
            var img = new Image { Source = bmp, Stretch = Stretch.Fill };
            var layer = CreateLayer(img, $"IMG: {Path.GetFileName(dlg.FileName)}", "Image");
            layer.OriginalBitmap = bmp; SelectLayer(layer); FitLayerCover(layer);
            TxtStatus.Text = $"🛡️ Plik zweryfikowany i dodany: {Path.GetFileName(dlg.FileName)}";
        }

        private void FitLayerCover(DesignLayer layer)
        {
            layer.FlipX = false; layer.Scale.ScaleX = 1; layer.Scale.ScaleY = 1; layer.Rotate.Angle = 0;
            if (layer.Element is Image img && layer.OriginalBitmap != null)
            {
                double cw = DesignCanvas.Width, ch = DesignCanvas.Height;
                double imgRatio = (double)layer.OriginalBitmap.PixelWidth / Math.Max(1, layer.OriginalBitmap.PixelHeight);
                double w = imgRatio > (cw / ch) ? ch * imgRatio : cw, h = imgRatio > (cw / ch) ? ch : cw / imgRatio;
                img.Stretch = Stretch.Fill; img.Width = w; img.Height = h;
                Canvas.SetLeft(img, (cw - w) / 2.0); Canvas.SetTop(img, (ch - h) / 2.0); ApplyMask(layer);
            }
            SelectLayer(layer);
        }

        private void BtnFitCover_Click(object sender, RoutedEventArgs e) { if (_selectedLayer != null) { PushUndo(); FitLayerCover(_selectedLayer); } }

        private void BtnFlipX_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null) return; PushUndo();
            _selectedLayer.FlipX = !_selectedLayer.FlipX;
            _selectedLayer.Scale.ScaleX = (_selectedLayer.FlipX ? -1 : 1) * Math.Abs(_selectedLayer.Scale.ScaleX);
        }

        private void BtnStretchFull_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null) return; PushUndo();
            _selectedLayer.FlipX = false; _selectedLayer.Scale.ScaleX = 1; _selectedLayer.Scale.ScaleY = 1; _selectedLayer.Rotate.Angle = 0;
            if (_selectedLayer.Element is Image img)
            {
                img.Stretch = Stretch.Fill; img.Width = DesignCanvas.Width; img.Height = DesignCanvas.Height;
                Canvas.SetLeft(img, 0); Canvas.SetTop(img, 0); ApplyMask(_selectedLayer);
            }
            SelectLayer(_selectedLayer);
        }

        private void BtnAddText_Click(object sender, RoutedEventArgs e)
        {
            PushUndo();
            var tb = new TextBlock { Text = "Twój napis", FontSize = 34, FontWeight = FontWeights.Bold, FontFamily = CmbFonts.SelectedItem as FontFamily ?? new FontFamily("Segoe UI"), Foreground = ParseBrush(TxtTextColor.Text, Color.FromRgb(17, 24, 39)) };
            Canvas.SetLeft(tb, 140); Canvas.SetTop(tb, 85); SelectLayer(CreateLayer(tb, "TXT: Twój napis", "Text"));
        }

        private void BtnDeleteLayer_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null) return; PushUndo();
            DesignCanvas.Children.Remove(_selectedLayer.Element); _layers.Remove(_selectedLayer);
            _selectedLayer = _layers.LastOrDefault(); RefreshLayerList(); SelectLayer(_selectedLayer);
        }

        private void BtnLayerUp_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null) return; int idx = _layers.IndexOf(_selectedLayer);
            if (idx >= 0 && idx < _layers.Count - 1) { PushUndo(); _layers.RemoveAt(idx); _layers.Insert(idx + 1, _selectedLayer); RebuildCanvasZOrder(); }
        }

        private void BtnLayerDown_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedLayer == null) return; int idx = _layers.IndexOf(_selectedLayer);
            if (idx > 0) { PushUndo(); _layers.RemoveAt(idx); _layers.Insert(idx - 1, _selectedLayer); RebuildCanvasZOrder(); }
        }

        private void RebuildCanvasZOrder() { DesignCanvas.Children.Clear(); foreach (var l in _layers) DesignCanvas.Children.Add(l.Element); RefreshLayerList(); }
        private void LstLayers_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (!_suppressUiEvents) SelectLayer(LstLayers.SelectedItem as DesignLayer); }

        private void SldScaleX_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUiEvents || _selectedLayer == null) return;
            _selectedLayer.Scale.ScaleX = (_selectedLayer.FlipX ? -1 : 1) * SldScaleX.Value; TxtScaleXVal.Text = $"{Math.Round(SldScaleX.Value * 100)}%";
            if (ChkLockAspect.IsChecked == true) { _suppressUiEvents = true; SldScaleY.Value = SldScaleX.Value; _selectedLayer.Scale.ScaleY = SldScaleX.Value; TxtScaleYVal.Text = $"{Math.Round(SldScaleY.Value * 100)}%"; _suppressUiEvents = false; }
        }

        private void SldScaleY_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUiEvents || _selectedLayer == null) return;
            _selectedLayer.Scale.ScaleY = SldScaleY.Value; TxtScaleYVal.Text = $"{Math.Round(SldScaleY.Value * 100)}%";
            if (ChkLockAspect.IsChecked == true) { _suppressUiEvents = true; SldScaleX.Value = SldScaleY.Value; _selectedLayer.Scale.ScaleX = (_selectedLayer.FlipX ? -1 : 1) * SldScaleY.Value; TxtScaleXVal.Text = $"{Math.Round(SldScaleX.Value * 100)}%"; _suppressUiEvents = false; }
        }

        private void LayerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUiEvents || _selectedLayer == null) return;
            _selectedLayer.Rotate.Angle = SldRotate.Value; _selectedLayer.Element.Opacity = SldOpacity.Value;
            TxtRotateVal.Text = $"{Math.Round(SldRotate.Value)}°"; TxtOpacityVal.Text = $"{Math.Round(SldOpacity.Value * 100)}%";
        }

        private void TextProp_Changed(object sender, EventArgs e)
        {
            if (_suppressUiEvents || _selectedLayer == null) return;
            _selectedLayer.HasShadow = ChkTextShadow.IsChecked == true;
            _selectedLayer.Element.Effect = _selectedLayer.HasShadow ? new DropShadowEffect { BlurRadius = 6, ShadowDepth = 2, Opacity = 0.75, Color = Colors.Black } : null;
            if (_selectedLayer.Kind == "Text" && _selectedLayer.Element is TextBlock tb)
            {
                tb.Text = TxtLayerContent.Text; _selectedLayer.Name = $"TXT: {tb.Text}";
                if (double.TryParse(TxtFontSize.Text, out double fs) && fs >= 6 && fs <= 200) tb.FontSize = fs;
                tb.FontWeight = ChkBold.IsChecked == true ? FontWeights.Bold : FontWeights.Normal;
                if (CmbFonts.SelectedItem is FontFamily ff) tb.FontFamily = ff;
                tb.Foreground = ParseBrush(TxtTextColor.Text, Colors.Black); RefreshLayerList();
            }
            else if (_selectedLayer.Kind == "Shape" && _selectedLayer.Element is System.Windows.Shapes.Path p) p.Fill = ParseBrush(TxtTextColor.Text, Colors.Crimson);
        }

        private void Colors_Changed(object sender, TextChangedEventArgs e) { if (IsLoaded) UpdateMaterials(); }
        private void SldGloss_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) { if (IsLoaded) UpdateMaterials(); }

        private void Swatch_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                var p = tag.Split(':'); if (p.Length != 2) return;
                switch (p[0])
                {
                    case "Outer": HexOuter.Text = p[1]; break;
                    case "Inner": HexInner.Text = p[1]; break;
                    case "Rim": HexRim.Text = p[1]; break;
                    case "Handle": HexHandle.Text = p[1]; break;
                    case "WrapBg": HexWrapBg.Text = p[1]; break;
                    case "SceneBg": _scenePhotoBrush = null; BtnClearPhoto.Visibility = Visibility.Collapsed; HexSceneBg.Text = p[1]; UpdateMaterials(); break;
                }
            }
        }

        private void DesignCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var pos = e.GetPosition(DesignCanvas); DesignLayer? hit = null;
            for (int i = _layers.Count - 1; i >= 0; i--)
            {
                var el = _layers[i].Element; var p = e.GetPosition(el);
                if (p.X >= -10 && p.Y >= -10 && p.X <= el.ActualWidth + 10 && p.Y <= el.ActualHeight + 10) { hit = _layers[i]; break; }
            }
            if (hit != null)
            {
                PushUndo(); SelectLayer(hit); _isDraggingLayer = true;
                double left = double.IsNaN(Canvas.GetLeft(hit.Element)) ? 0 : Canvas.GetLeft(hit.Element);
                double top = double.IsNaN(Canvas.GetTop(hit.Element)) ? 0 : Canvas.GetTop(hit.Element);
                _dragOffset = new Point(pos.X - left, pos.Y - top); DesignCanvas.CaptureMouse();
            }
        }

        private void DesignCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingLayer || _selectedLayer == null) return;
            var pos = e.GetPosition(DesignCanvas);
            Canvas.SetLeft(_selectedLayer.Element, pos.X - _dragOffset.X); Canvas.SetTop(_selectedLayer.Element, pos.Y - _dragOffset.Y);
        }

        private void DesignCanvas_MouseUp(object sender, MouseButtonEventArgs e) { if (_isDraggingLayer) { _isDraggingLayer = false; DesignCanvas.ReleaseMouseCapture(); } }

        private void DesignCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_selectedLayer == null) return;
            double f = e.Delta > 0 ? 1.06 : 0.94;
            _selectedLayer.Scale.ScaleX = (_selectedLayer.FlipX ? -1 : 1) * Math.Clamp(Math.Abs(_selectedLayer.Scale.ScaleX) * f, 0.1, 4.0);
            _selectedLayer.Scale.ScaleY = Math.Clamp(Math.Abs(_selectedLayer.Scale.ScaleY) * f, 0.1, 4.0);
            SelectLayer(_selectedLayer); e.Handled = true;
        }

        private void Viewport_MouseDown(object sender, MouseButtonEventArgs e) { _isDragging3D = true; _lastMouse3D = e.GetPosition(ViewportContainer); ViewportContainer.CaptureMouse(); }
        private void Viewport_MouseUp(object sender, MouseButtonEventArgs e) { _isDragging3D = false; ViewportContainer.ReleaseMouseCapture(); }
        private void Viewport_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging3D) return; var pos = e.GetPosition(ViewportContainer);
            RotY.Angle = (RotY.Angle + (pos.X - _lastMouse3D.X) * 0.65) % 360.0;
            RotX.Angle = Math.Clamp(RotX.Angle + (pos.Y - _lastMouse3D.Y) * 0.45, -75, 75);
            _lastMouse3D = pos;
        }

        private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            double z = Math.Clamp(MainCamera.Position.Z - e.Delta * 0.003, 3.2, 10.5);
            MainCamera.Position = new Point3D(0, 0.4 * (z / 5.8), z); MainCamera.LookDirection = new Vector3D(0, -MainCamera.Position.Y, -z);
        }

        private void CamPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string tag) { var p = tag.Split(','); RotY.Angle = double.Parse(p[0]); RotX.Angle = double.Parse(p[1]); ChkAutoRotate.IsChecked = false; }
        }

        private void BtnFlipDir_Click(object sender, RoutedEventArgs e) => _rotDirection *= -1.0;

        private void SavePrint300Dpi(string path)
        {
            bool mirror = ChkMirrorSublim.IsChecked == true;
            int w = 2480, h = 1122;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (mirror) dc.PushTransform(new ScaleTransform(-1, 1, w / 2.0, h / 2.0));
                dc.DrawRectangle(new VisualBrush(DesignCanvas), null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path); enc.Save(fs);
        }

        private RenderTargetBitmap Capture3DFrame(bool transparentBg)
        {
            int w = Math.Max(600, (int)MainViewport.ActualWidth), h = Math.Max(600, (int)MainViewport.ActualHeight);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            if (transparentBg) rtb.Render(MainViewport);
            else
            {
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(ViewportContainer.Background, null, new Rect(0, 0, w, h));
                    dc.DrawRectangle(new VisualBrush(MainViewport), null, new Rect(0, 0, w, h));
                }
                rtb.Render(dv);
            }
            return rtb;
        }

        private RenderTargetBitmap Capture3DFrameHD(int targetW, int targetH)
        {
            double actW = Math.Max(1, MainViewport.ActualWidth), actH = Math.Max(1, MainViewport.ActualHeight);
            var rtb = new RenderTargetBitmap(targetW, targetH, 96.0 * (targetW / actW), 96.0 * (targetH / actH), PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) dc.DrawRectangle(ViewportContainer.Background, null, new Rect(0, 0, actW, actH));
            rtb.Render(dv); rtb.Render(MainViewport);
            return rtb;
        }

        private void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(path); enc.Save(fs);
        }

        private void BtnExportPrint_Click(object sender, RoutedEventArgs e)
        {
            bool mirror = ChkMirrorSublim.IsChecked == true;
            var dlg = new SaveFileDialog { Filter = "PNG 300 DPI|*.png", FileName = mirror ? "Kubek_Sublimacja_ODBICIE_300DPI.png" : "Kubek_Nadruk_210x95mm_300DPI.png" };
            if (dlg.ShowDialog() != true) return;
            SavePrint300Dpi(dlg.FileName);
            TxtStatus.Text = $"Zapisano 300 DPI: {Path.GetFileName(dlg.FileName)}";
        }

        private void BtnExportSnapshot_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = "Kubek_3D_Migawka.png" };
            if (dlg.ShowDialog() != true) return;
            SavePng(Capture3DFrame(ChkTransparentPng.IsChecked == true), dlg.FileName);
            TxtStatus.Text = $"Zapisano migawkę 3D: {Path.GetFileName(dlg.FileName)}";
        }

        private void BtnExportMockupPack_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog { Title = "Wybierz folder dla paczki Mockup Pack" };
            if (dlg.ShowDialog() != true) return;
            bool wasAuto = ChkAutoRotate.IsChecked == true; ChkAutoRotate.IsChecked = false;
            double origY = RotY.Angle, origX = RotX.Angle;
            bool trans = ChkTransparentPng.IsChecked == true;
            try
            {
                var shots = new (string file, double ry, double rx)[]
                {
                    ("01_Przod.png", 0, 4), ("02_Lewo.png", 90, 4), ("03_Prawo.png", -90, 4), ("04_Perspektywa_3_4.png", 35, 12)
                };
                foreach (var s in shots)
                {
                    RotY.Angle = s.ry; RotX.Angle = s.rx;
                    MainViewport.UpdateLayout(); Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
                    SavePng(Capture3DFrame(trans), Path.Combine(dlg.FolderName, s.file));
                }
                SavePrint300Dpi(Path.Combine(dlg.FolderName, "05_Nadruk_300DPI.png"));
                TxtStatus.Text = $"Zapisano Mockup Pack (5 plików) w: {dlg.FolderName}";
            }
            finally { RotY.Angle = origY; RotX.Angle = origX; ChkAutoRotate.IsChecked = wasAuto; }
        }

        private async void BtnExportMp4_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "Wideo MP4 (H.264 Full HD)|*.mp4", FileName = "Kubek_3D_360_HD.mp4" };
            if (dlg.ShowDialog() != true) return;

            bool wasAuto = ChkAutoRotate.IsChecked == true; ChkAutoRotate.IsChecked = false;
            double origAngle = RotY.Angle; BtnExportMp4.IsEnabled = false;
            try
            {
                double ratio = Math.Max(1, MainViewport.ActualWidth) / Math.Max(1, MainViewport.ActualHeight);
                int vidH = 1080, vidW = Math.Clamp(((int)Math.Round(vidH * ratio) / 2) * 2, 640, 1920), totalFrames = 120;
                var frames = new List<byte[]>(totalFrames);
                for (int i = 0; i < totalFrames; i++)
                {
                    RotY.Angle = (origAngle + i * (360.0 / totalFrames)) % 360.0;
                    MainViewport.UpdateLayout(); Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
                    frames.Add(Mp4Exporter.BitmapToBottomUpBgra(Capture3DFrameHD(vidW, vidH), vidW, vidH));
                    if (i % 10 == 0) TxtStatus.Text = $"Renderowanie Full HD MP4: {i}/{totalFrames}...";
                }
                TxtStatus.Text = "Kodowanie wideo H.264 12 Mbps...";
                await Mp4Exporter.SaveMp4Async(frames, vidW, vidH, dlg.FileName, 30);
                TxtStatus.Text = $"Zapisano wideo Full HD MP4 ({vidW}x{vidH}): {Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex) { MessageBox.Show($"Błąd eksportu MP4: {ex.Message}", "KUBECZKI 4.0.0", MessageBoxButton.OK, MessageBoxImage.Error); }
            finally { RotY.Angle = origAngle; ChkAutoRotate.IsChecked = wasAuto; BtnExportMp4.IsEnabled = true; }
        }

        private void ApplyThemeResources()
        {
            var res = Application.Current.Resources;
            if (_isDark)
            {
                res["BgMain"] = new SolidColorBrush(Color.FromRgb(15, 17, 23)); res["BgPanel"] = new SolidColorBrush(Color.FromRgb(23, 26, 35));
                res["BgCard"] = new SolidColorBrush(Color.FromRgb(32, 37, 52)); res["BorderCol"] = new SolidColorBrush(Color.FromRgb(46, 53, 72));
                res["TextMain"] = new SolidColorBrush(Color.FromRgb(241, 245, 249)); res["TextMuted"] = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            }
            else
            {
                res["BgMain"] = new SolidColorBrush(Color.FromRgb(241, 245, 249)); res["BgPanel"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                res["BgCard"] = new SolidColorBrush(Color.FromRgb(248, 250, 252)); res["BorderCol"] = new SolidColorBrush(Color.FromRgb(203, 213, 225));
                res["TextMain"] = new SolidColorBrush(Color.FromRgb(15, 23, 42)); res["TextMuted"] = new SolidColorBrush(Color.FromRgb(100, 116, 139));
            }
        }

        private void BtnTheme_Click(object sender, RoutedEventArgs e)
        {
            _isDark = !_isDark;
            ApplyThemeResources();
            ApplyLanguage();
            SaveUserSettings();
        }
    }
}
