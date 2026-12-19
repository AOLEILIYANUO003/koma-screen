using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Koma
{
    public class MonitorTopologyBar : UserControl
    {
        private Canvas _stageCanvas;
        private TextBlock _selTitle;
        private TextBlock _selResText;
        private CheckBox _chkScreenEnabled;
        private Border _modePillContainer;
        private RadioButton _rbSplitRows;
        private RadioButton _rbSingleRow;

        private IList<MonitorDescriptor> _monitors;
        private AppConfig _config;
        private string _selectedKey;
        private bool _isDark;
        private bool _isSyncing;

        public event Action<string> MonitorSelected;
        public event Action<string, bool> MonitorEnabledChanged;
        public event Action<string, LayoutMode> MonitorModeChanged;

        public MonitorTopologyBar()
        {
            Focusable = false;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Auto);
            Content = BuildVisualTree();
        }

        private UIElement BuildVisualTree()
        {
            Grid root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(248) });

            // Left: Spatial Multi-Monitor Topology Stage
            Border stageBorder = new Border();
            stageBorder.CornerRadius = new CornerRadius(9);
            stageBorder.BorderThickness = new Thickness(1);
            stageBorder.Height = 94;
            stageBorder.Margin = new Thickness(0, 0, 14, 0);
            stageBorder.SetResourceReference(Border.BackgroundProperty, "MonitorStageBg");
            stageBorder.SetResourceReference(Border.BorderBrushProperty, "MonitorStageBorder");
            stageBorder.SnapsToDevicePixels = true;
            stageBorder.ClipToBounds = true;

            _stageCanvas = new Canvas();
            _stageCanvas.Background = Brushes.Transparent;
            _stageCanvas.SizeChanged += delegate { RebuildStageTiles(); };
            stageBorder.Child = _stageCanvas;

            Grid.SetColumn(stageBorder, 0);
            root.Children.Add(stageBorder);

            // Right: Selected Monitor Quick Controls
            StackPanel rightCol = new StackPanel();
            rightCol.VerticalAlignment = VerticalAlignment.Center;

            // Row 1: Monitor Name + Resolution Pill
            Grid hdrRow = new Grid();
            hdrRow.Margin = new Thickness(0, 0, 0, 7);
            hdrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _selTitle = new TextBlock();
            _selTitle.Text = "显示器 1 · 主屏";
            _selTitle.FontSize = 13.5;
            _selTitle.FontWeight = FontWeights.SemiBold;
            _selTitle.VerticalAlignment = VerticalAlignment.Center;
            _selTitle.TextTrimming = TextTrimming.CharacterEllipsis;
            _selTitle.SetResourceReference(TextBlock.ForegroundProperty, "InkPrimary");
            hdrRow.Children.Add(_selTitle);

            Border resPill = new Border();
            resPill.CornerRadius = new CornerRadius(5);
            resPill.Padding = new Thickness(7, 2, 7, 2);
            resPill.Margin = new Thickness(6, 0, 0, 0);
            resPill.VerticalAlignment = VerticalAlignment.Center;
            resPill.SetResourceReference(Border.BackgroundProperty, "RecessedBg");

            _selResText = new TextBlock();
            _selResText.Text = "1440×2560";
            _selResText.FontSize = 11.5;
            _selResText.FontWeight = FontWeights.SemiBold;
            _selResText.FontFamily = Themes.MonoFontFamily;
            Themes.ApplyTabularFigures(_selResText);
            _selResText.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            resPill.Child = _selResText;

            Grid.SetColumn(resPill, 1);
            hdrRow.Children.Add(resPill);
            rightCol.Children.Add(hdrRow);

            // Row 2: Enable Toggle for Selected Screen
            Grid enableRow = new Grid();
            enableRow.Margin = new Thickness(0, 0, 0, 9);
            enableRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            enableRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock enableLbl = new TextBlock();
            enableLbl.Text = "启用此屏分镜";
            enableLbl.FontSize = 13;
            enableLbl.FontWeight = FontWeights.Medium;
            enableLbl.VerticalAlignment = VerticalAlignment.Center;
            enableLbl.SetResourceReference(TextBlock.ForegroundProperty, "InkSecondary");
            enableRow.Children.Add(enableLbl);

            _chkScreenEnabled = new CheckBox();
            _chkScreenEnabled.SetResourceReference(StyleProperty, "PillToggleStyle");
            _chkScreenEnabled.Checked += delegate { OnEnableToggleChanged(true); };
            _chkScreenEnabled.Unchecked += delegate { OnEnableToggleChanged(false); };
            Grid.SetColumn(_chkScreenEnabled, 1);
            enableRow.Children.Add(_chkScreenEnabled);
            rightCol.Children.Add(enableRow);

            // Row 3: Layout Mode Segmented Pill (上下分镜 | 单层分栏)
            _modePillContainer = new Border();
            _modePillContainer.CornerRadius = new CornerRadius(8);
            _modePillContainer.Padding = new Thickness(2.5);
            _modePillContainer.SetResourceReference(Border.BackgroundProperty, "SegmentBg");

            Grid modeGrid = new Grid();
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _rbSplitRows = new RadioButton();
            _rbSplitRows.GroupName = "KomaScreenModeGroup";
            _rbSplitRows.Content = "上下分镜";
            _rbSplitRows.SetResourceReference(StyleProperty, "SegmentRadioStyle");
            _rbSplitRows.Checked += delegate { OnModeRadioChanged(LayoutMode.SplitRows); };
            Grid.SetColumn(_rbSplitRows, 0);
            modeGrid.Children.Add(_rbSplitRows);

            _rbSingleRow = new RadioButton();
            _rbSingleRow.GroupName = "KomaScreenModeGroup";
            _rbSingleRow.Content = "单层分栏";
            _rbSingleRow.SetResourceReference(StyleProperty, "SegmentRadioStyle");
            _rbSingleRow.Checked += delegate { OnModeRadioChanged(LayoutMode.SingleRow); };
            Grid.SetColumn(_rbSingleRow, 1);
            modeGrid.Children.Add(_rbSingleRow);

            _modePillContainer.Child = modeGrid;
            rightCol.Children.Add(_modePillContainer);

            Grid.SetColumn(rightCol, 1);
            root.Children.Add(rightCol);

            return root;
        }

        private void OnEnableToggleChanged(bool enabled)
        {
            if (_isSyncing || string.IsNullOrEmpty(_selectedKey)) return;
            if (MonitorEnabledChanged != null)
            {
                MonitorEnabledChanged(_selectedKey, enabled);
            }
        }

        private void OnModeRadioChanged(LayoutMode mode)
        {
            if (_isSyncing || string.IsNullOrEmpty(_selectedKey)) return;
            if (MonitorModeChanged != null)
            {
                MonitorModeChanged(_selectedKey, mode);
            }
        }

        public void UpdateState(IList<MonitorDescriptor> monitors, AppConfig config, string selectedScreenKey, bool isDark)
        {
            _monitors = monitors;
            _config = config;
            _selectedKey = selectedScreenKey;
            _isDark = isDark;

            MonitorDescriptor selected = FindMonitor(selectedScreenKey);
            if (selected == null && monitors != null && monitors.Count > 0)
            {
                selected = monitors[0];
                _selectedKey = selected.ScreenKey;
            }

            _isSyncing = true;
            try
            {
                if (selected != null && config != null)
                {
                    ScreenProfile prof = config.GetOrCreateProfile(selected.ScreenKey, selected.IsPrimary, selected.IsPortrait);
                    string role = GetRoleTag(selected);
                    _selTitle.Text = string.Format("显示器 {0} · {1}", selected.DisplayNumber, role);
                    _selResText.Text = string.IsNullOrEmpty(selected.ResolutionLabel)
                        ? string.Format("{0}×{1}", selected.MonW, selected.MonH)
                        : selected.ResolutionLabel;
                    _chkScreenEnabled.IsChecked = prof.Enabled;
                    _rbSplitRows.IsChecked = (prof.Mode == LayoutMode.SplitRows);
                    _rbSingleRow.IsChecked = (prof.Mode == LayoutMode.SingleRow);
                    _modePillContainer.IsEnabled = prof.Enabled;
                    _modePillContainer.Opacity = prof.Enabled ? 1.0 : 0.48;
                }
                else
                {
                    _selTitle.Text = "未检测到显示器";
                    _selResText.Text = "--";
                    _chkScreenEnabled.IsChecked = false;
                    _rbSplitRows.IsChecked = true;
                    _modePillContainer.IsEnabled = false;
                    _modePillContainer.Opacity = 0.48;
                }
            }
            finally
            {
                _isSyncing = false;
            }

            RebuildStageTiles();
        }

        private MonitorDescriptor FindMonitor(string key)
        {
            if (_monitors == null || string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < _monitors.Count; i++)
            {
                if (string.Equals(_monitors[i].ScreenKey, key, StringComparison.OrdinalIgnoreCase))
                {
                    return _monitors[i];
                }
            }
            return null;
        }

        private static string GetRoleTag(MonitorDescriptor m)
        {
            if (m == null) return "";
            if (m.IsPrimary) return m.IsPortrait ? "主屏(竖)" : "主屏";
            return m.IsPortrait ? "竖屏" : "横屏";
        }

        private class TileLayout
        {
            public MonitorDescriptor Mon;
            public double W;
            public double H;
            public double X;
            public double Y;
            public double CenterYNorm;
        }

        private void RebuildStageTiles()
        {
            if (_stageCanvas == null) return;
            _stageCanvas.Children.Clear();

            if (_monitors == null || _monitors.Count == 0) return;

            double stageW = _stageCanvas.ActualWidth;
            double stageH = _stageCanvas.ActualHeight;
            if (stageW < 40) stageW = 240;
            if (stageH < 30) stageH = 84;

            int count = _monitors.Count;
            double padX = 10;
            double padY = 8;
            double gutter = (count >= 4) ? 5.0 : 7.0;
            double maxTileH = stageH - padY * 2;

            // Compute vertical bounds across all monitors to reflect real relative height offset
            int minT = int.MaxValue;
            int maxB = int.MinValue;
            for (int i = 0; i < count; i++)
            {
                if (_monitors[i].MonT < minT) minT = _monitors[i].MonT;
                if (_monitors[i].MonB > maxB) maxB = _monitors[i].MonB;
            }
            double totalVertSpan = Math.Max(1.0, (double)(maxB - minT));

            List<TileLayout> tiles = new List<TileLayout>();
            double rawSumW = 0;
            for (int i = 0; i < count; i++)
            {
                MonitorDescriptor m = _monitors[i];
                TileLayout tl = new TileLayout();
                tl.Mon = m;
                if (m.IsPortrait)
                {
                    tl.H = Math.Min(maxTileH, 66.0);
                    double ratio = (m.MonH > 0) ? ((double)m.MonW / (double)m.MonH) : 0.5625;
                    ratio = Math.Max(0.56, Math.Min(0.72, ratio));
                    tl.W = Math.Max(42.0, Math.Round(tl.H * ratio));
                }
                else
                {
                    double ratio = (m.MonH > 0) ? ((double)m.MonW / (double)m.MonH) : 1.777;
                    ratio = Math.Max(1.38, Math.Min(1.90, ratio));
                    tl.H = Math.Min(maxTileH - 12.0, 48.0);
                    tl.W = Math.Max(62.0, Math.Round(tl.H * ratio));
                    if (tl.W > 86.0) tl.W = 86.0;
                }
                double midY = m.MonT + (m.MonH * 0.5);
                tl.CenterYNorm = (midY - minT) / totalVertSpan;
                rawSumW += tl.W;
                tiles.Add(tl);
            }

            double availW = stageW - padX * 2 - gutter * Math.Max(0, count - 1);
            double shrink = 1.0;
            if (rawSumW > availW && rawSumW > 1.0)
            {
                shrink = availW / rawSumW;
                for (int i = 0; i < tiles.Count; i++)
                {
                    tiles[i].W = Math.Max(32.0, Math.Floor(tiles[i].W * shrink));
                    tiles[i].H = Math.Max(30.0, Math.Floor(tiles[i].H * shrink));
                }
            }

            double finalTotalW = gutter * Math.Max(0, count - 1);
            for (int i = 0; i < tiles.Count; i++) finalTotalW += tiles[i].W;

            double curX = Math.Round((stageW - finalTotalW) * 0.5);
            for (int i = 0; i < tiles.Count; i++)
            {
                TileLayout tl = tiles[i];
                tl.X = curX;
                curX += tl.W + gutter;

                // Blend real relative vertical offset with gentle centering
                double targetCenterY = padY + tl.CenterYNorm * (stageH - padY * 2);
                double idealY = targetCenterY - tl.H * 0.5;
                double centeredY = (stageH - tl.H) * 0.5;
                double y = (idealY * 0.45) + (centeredY * 0.55);
                if (y < padY) y = padY;
                if (y + tl.H > stageH - padY) y = stageH - padY - tl.H;
                tl.Y = Math.Round(y);

                UIElement tileEl = CreateMonitorTileElement(tl);
                Canvas.SetLeft(tileEl, tl.X);
                Canvas.SetTop(tileEl, tl.Y);
                _stageCanvas.Children.Add(tileEl);
            }
        }

        private UIElement CreateMonitorTileElement(TileLayout tl)
        {
            MonitorDescriptor m = tl.Mon;
            ScreenProfile prof = (_config != null)
                ? _config.GetOrCreateProfile(m.ScreenKey, m.IsPrimary, m.IsPortrait)
                : null;
            bool isEnabled = (prof != null && prof.Enabled);
            bool isSelected = string.Equals(m.ScreenKey, _selectedKey, StringComparison.OrdinalIgnoreCase);
            LayoutMode mode = (prof != null) ? prof.Mode : (m.IsPortrait ? LayoutMode.SplitRows : LayoutMode.SingleRow);

            Border tile = new Border();
            tile.Width = tl.W;
            tile.Height = tl.H;
            tile.CornerRadius = new CornerRadius(6.5);
            tile.Cursor = Cursors.Hand;
            tile.SnapsToDevicePixels = true;
            tile.BorderThickness = new Thickness(isSelected ? 1.8 : 1.0);
            tile.SetResourceReference(Border.BackgroundProperty, "MonitorTileBg");
            tile.SetResourceReference(Border.BorderBrushProperty,
                isSelected ? "MonitorTileSelectedBorder" : "MonitorTileBorder");

            string roleFull = GetRoleTag(m);
            string stateStr = isEnabled ? "已启用" : "未启用";
            tile.ToolTip = string.Format("显示器 {0} ({1}) · {2} · {3}",
                m.DisplayNumber, roleFull, m.ResolutionLabel, stateStr);

            Grid inner = new Grid();
            inner.ClipToBounds = true;

            // Subtle miniature manga-panel wireframe hint when enabled
            if (isEnabled)
            {
                Canvas wire = new Canvas();
                wire.IsHitTestVisible = false;
                double iw = Math.Max(10, tl.W - 6);
                double ih = Math.Max(10, tl.H - 6);
                Color lineCol = _isDark
                    ? Color.FromArgb(46, 96, 165, 250)
                    : Color.FromArgb(36, 37, 99, 235);
                Color topCol = _isDark
                    ? Color.FromArgb(44, 240, 106, 67)
                    : Color.FromArgb(32, 217, 93, 57);

                if (prof != null && prof.TopPct > 0)
                {
                    double th = Math.Max(3, ih * (prof.TopPct / 100.0));
                    Rectangle topBand = new Rectangle();
                    topBand.Width = iw;
                    topBand.Height = th;
                    topBand.RadiusX = 2;
                    topBand.RadiusY = 2;
                    topBand.Fill = new SolidColorBrush(topCol);
                    Canvas.SetLeft(topBand, 2);
                    Canvas.SetTop(topBand, 2);
                    wire.Children.Add(topBand);
                }

                if (mode == LayoutMode.SplitRows)
                {
                    Line hMid = new Line();
                    hMid.X1 = 4;
                    hMid.X2 = iw;
                    hMid.Y1 = ih * 0.62;
                    hMid.Y2 = ih * 0.62;
                    hMid.Stroke = new SolidColorBrush(lineCol);
                    hMid.StrokeThickness = 1;
                    wire.Children.Add(hMid);
                }
                else
                {
                    Line vMid = new Line();
                    vMid.X1 = iw * 0.52;
                    vMid.X2 = iw * 0.52;
                    vMid.Y1 = 5;
                    vMid.Y2 = ih - 2;
                    vMid.Stroke = new SolidColorBrush(lineCol);
                    vMid.StrokeThickness = 1;
                    wire.Children.Add(vMid);
                }

                inner.Children.Add(wire);
            }

            // Status Dot top-right
            Ellipse dot = new Ellipse();
            dot.Width = 6;
            dot.Height = 6;
            dot.HorizontalAlignment = HorizontalAlignment.Right;
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(0, 4.5, 4.5, 0);
            dot.SetResourceReference(Shape.FillProperty, isEnabled ? "StatusOnline" : "StatusSleep");
            inner.Children.Add(dot);

            // Center label: [1] + short tag
            StackPanel lblSp = new StackPanel();
            lblSp.HorizontalAlignment = HorizontalAlignment.Center;
            lblSp.VerticalAlignment = VerticalAlignment.Center;
            lblSp.Margin = new Thickness(2, 2, 2, 1);

            TextBlock numTxt = new TextBlock();
            numTxt.Text = string.Format("[{0}]", m.DisplayNumber);
            numTxt.FontSize = (tl.W < 40) ? 10 : 11;
            numTxt.FontWeight = FontWeights.SemiBold;
            numTxt.FontFamily = Themes.MonoFontFamily;
            Themes.ApplyTabularFigures(numTxt);
            numTxt.HorizontalAlignment = HorizontalAlignment.Center;
            numTxt.SetResourceReference(TextBlock.ForegroundProperty,
                isSelected ? "InkPrimary" : "InkSecondary");
            lblSp.Children.Add(numTxt);

            TextBlock tagTxt = new TextBlock();
            tagTxt.Text = m.IsPrimary ? "主屏" : (m.IsPortrait ? "竖屏" : "横屏");
            tagTxt.FontSize = (tl.W < 40) ? 9.5 : 11;
            tagTxt.FontWeight = isSelected ? FontWeights.Medium : FontWeights.Normal;
            tagTxt.HorizontalAlignment = HorizontalAlignment.Center;
            tagTxt.Margin = new Thickness(0, 1, 0, 0);
            tagTxt.SetResourceReference(TextBlock.ForegroundProperty,
                isEnabled ? "InkPrimary" : "InkMuted");
            lblSp.Children.Add(tagTxt);

            inner.Children.Add(lblSp);
            tile.Child = inner;

            string keyCopy = m.ScreenKey;
            tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (MonitorSelected != null)
                {
                    MonitorSelected(keyCopy);
                }
            };

            tile.MouseEnter += delegate
            {
                if (!isSelected)
                {
                    tile.SetResourceReference(Border.BackgroundProperty, "MonitorTileHoverBg");
                }
            };
            tile.MouseLeave += delegate
            {
                tile.SetResourceReference(Border.BackgroundProperty, "MonitorTileBg");
            };

            return tile;
        }
    }
}
