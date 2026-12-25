using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace SwiftFinder
{
    public class LightningRowVm
    {
        public string Name { get; set; }
        public string ParentDir { get; set; }
        public string FullPath { get; set; }
        public string SizeFormatted { get; set; }
        public string ModifiedFormatted { get; set; }
        public bool IsDirectory { get; set; }
        public ImageSource Icon { get; set; }
    }

    public static class PowerToolsDialogs
    {
        private static Color Hex(string h) { return (Color)ColorConverter.ConvertFromString(h); }
        private static SolidColorBrush Solid(string h) { SolidColorBrush b = new SolidColorBrush(Hex(h)); b.Freeze(); return b; }

        private static Window CreateFloatingWindow(Window owner, double width, double height)
        {
            return new Window
            {
                Owner = owner,
                Width = width,
                Height = height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false
            };
        }

        private static Border CreateCardShell(UIElement child)
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(18),
                ClipToBounds = false,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 32,
                    ShadowDepth = 10,
                    Opacity = ThemeManager.IsDarkMode ? 0.6 : 0.2
                }
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderDefault");
            card.Child = child;
            return card;
        }

        // ============================================================
        // 1. Lightning PC-Wide Search Window (Ctrl+Space)
        // ============================================================
        public static void ShowLightningSearch(Window owner, Action<string, string> onJumpToPath, Action<string> onShowToast)
        {
            LightningIndexService.EnsureStarted();

            Window dlg = CreateFloatingWindow(owner, 860, 620);
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search input
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Filter chips
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) }); // Divider
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Results
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Status footer

            // Top Search Header
            Grid header = new Grid { Margin = new Thickness(20, 16, 16, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed && e.OriginalSource == header) dlg.DragMove();
            };

            Border boltBadge = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            boltBadge.SetResourceReference(Border.BackgroundProperty, "AccentBlueSoft");
            System.Windows.Shapes.Path boltPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(IconFactory.GetGlyphData("bolt")),
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                Width = 16,
                Height = 16
            };
            boltPath.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "AccentBlue");
            boltBadge.Child = boltPath;
            Grid.SetColumn(boltBadge, 0);
            header.Children.Add(boltBadge);

            Grid inputGrid = new Grid { VerticalAlignment = VerticalAlignment.Center };
            TextBlock placeholder = new TextBlock
            {
                Text = "번개 검색 — 파일명, 초성(ㅂㅌ), ext:mp4, size:>100mb ...",
                FontSize = 15,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            placeholder.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            inputGrid.Children.Add(placeholder);

            TextBox queryBox = new TextBox
            {
                FontSize = 15.5,
                FontWeight = FontWeights.Medium,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            queryBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            queryBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBlue");
            inputGrid.Children.Add(queryBox);
            Grid.SetColumn(inputGrid, 1);
            header.Children.Add(inputGrid);

            Button closeBtn = new Button
            {
                Width = 30,
                Height = 30,
                Content = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(IconFactory.GetGlyphData("close")),
                    StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Stretch = Stretch.Uniform,
                    Width = 12,
                    Height = 12,
                    Stroke = Solid("#8B95A1")
                },
                ToolTip = "닫기 (Esc)"
            };
            closeBtn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            closeBtn.Click += delegate { dlg.Close(); };
            Grid.SetColumn(closeBtn, 2);
            header.Children.Add(closeBtn);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Filter Chips Row
            StackPanel chipRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(18, 0, 18, 12)
            };

            CategoryFilter activeCat = CategoryFilter.All;
            long activeMinSize = 0;
            List<Button> chipBtns = new List<Button>();

            ObservableCollection<LightningRowVm> rows = new ObservableCollection<LightningRowVm>();
            TextBlock statusTxt = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            statusTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");

            Action runSearch = null;

            Action<string, CategoryFilter, long> addChip = delegate(string lbl, CategoryFilter cf, long minSz)
            {
                Button b = new Button
                {
                    Content = lbl,
                    FontSize = 12,
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(0, 0, 6, 0),
                    Tag = Tuple.Create(cf, minSz)
                };
                b.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
                chipBtns.Add(b);
                b.Click += delegate
                {
                    activeCat = cf;
                    activeMinSize = minSz;
                    foreach (Button cb in chipBtns)
                    {
                        Tuple<CategoryFilter, long> t = (Tuple<CategoryFilter, long>)cb.Tag;
                        bool on = (t.Item1 == activeCat && t.Item2 == activeMinSize);
                        if (on)
                        {
                            cb.SetResourceReference(Button.BackgroundProperty, "BgSelected");
                            cb.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
                            cb.FontWeight = FontWeights.SemiBold;
                        }
                        else
                        {
                            cb.Background = Brushes.Transparent;
                            cb.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
                            cb.FontWeight = FontWeights.Normal;
                        }
                    }
                    if (runSearch != null) runSearch();
                };
                chipRow.Children.Add(b);
            };

            addChip("전체", CategoryFilter.All, 0);
            addChip("대용량 >100MB", CategoryFilter.All, 100L * 1024 * 1024);
            addChip("폴더", CategoryFilter.Folder, 0);
            addChip("이미지", CategoryFilter.Image, 0);
            addChip("문서", CategoryFilter.Document, 0);
            addChip("동영상·오디오", CategoryFilter.Media, 0);
            addChip("코드", CategoryFilter.Code, 0);
            addChip("압축", CategoryFilter.Archive, 0);

            // Highlight default "전체" chip
            chipBtns[0].SetResourceReference(Button.BackgroundProperty, "BgSelected");
            chipBtns[0].SetResourceReference(Button.ForegroundProperty, "AccentBlue");
            chipBtns[0].FontWeight = FontWeights.SemiBold;

            Grid.SetRow(chipRow, 1);
            root.Children.Add(chipRow);

            Border div = new Border { Height = 1 };
            div.SetResourceReference(Border.BackgroundProperty, "BorderSubtle");
            Grid.SetRow(div, 2);
            root.Children.Add(div);

            // Results Virtualized ListBox
            string rowTplXaml = @"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width='30'/>
            <ColumnDefinition Width='*'/>
            <ColumnDefinition Width='86'/>
            <ColumnDefinition Width='114'/>
        </Grid.ColumnDefinitions>
        <Image Grid.Column='0' Source='{Binding Icon}' Width='22' Height='22' HorizontalAlignment='Left' VerticalAlignment='Center'/>
        <StackPanel Grid.Column='1' VerticalAlignment='Center' Margin='2,0,10,0'>
            <TextBlock Text='{Binding Name}' FontSize='13' FontWeight='Medium' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource TextPrimary}'/>
            <TextBlock Text='{Binding ParentDir}' FontSize='11' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource TextTertiary}'/>
        </StackPanel>
        <TextBlock Grid.Column='2' Text='{Binding SizeFormatted}' FontSize='12' HorizontalAlignment='Right' VerticalAlignment='Center' Foreground='{DynamicResource TextSecondary}'/>
        <TextBlock Grid.Column='3' Text='{Binding ModifiedFormatted}' FontSize='11.5' HorizontalAlignment='Right' VerticalAlignment='Center' Foreground='{DynamicResource TextTertiary}'/>
    </Grid>
</DataTemplate>";

            string listPanelXaml = @"
<ItemsPanelTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <VirtualizingStackPanel IsVirtualizing='True' VirtualizationMode='Recycling'/>
</ItemsPanelTemplate>";

            ListBox listBox = new ListBox
            {
                ItemsSource = rows,
                ItemTemplate = (DataTemplate)XamlReader.Parse(rowTplXaml),
                ItemsPanel = (ItemsPanelTemplate)XamlReader.Parse(listPanelXaml),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(6, 6, 6, 6)
            };
            listBox.SetResourceReference(ListBox.ItemContainerStyleProperty, "FileListItemStyle");
            ScrollViewer.SetHorizontalScrollBarVisibility(listBox, ScrollBarVisibility.Disabled);
            Grid.SetRow(listBox, 3);
            root.Children.Add(listBox);

            // Footer with live index status + Jump/Open/Refresh actions
            Border footer = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 10, 18, 10),
                CornerRadius = new CornerRadius(0, 0, 18, 18)
            };
            footer.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            footer.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftStatus = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Ellipse statusDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 8, 0) };
            statusDot.SetResourceReference(Ellipse.FillProperty, "AccentSuccess");
            leftStatus.Children.Add(statusDot);
            leftStatus.Children.Add(statusTxt);
            Grid.SetColumn(leftStatus, 0);
            fg.Children.Add(leftStatus);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button reindexBtn = new Button { Content = "인덱스 갱신", Height = 30, Padding = new Thickness(12, 0, 12, 0), FontSize = 12, Margin = new Thickness(0, 0, 8, 0) };
            reindexBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            reindexBtn.Click += delegate
            {
                LightningIndexService.StartRebuildIndex();
                if (onShowToast != null) onShowToast("전체 PC 인덱스를 새로 구축하고 있어요");
            };
            rightBtns.Children.Add(reindexBtn);

            Button jumpBtn = new Button { Content = "파일 위치로 이동", Height = 30, Padding = new Thickness(14, 0, 14, 0), FontSize = 12 };
            jumpBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            Action jumpSelected = delegate
            {
                LightningRowVm vm = listBox.SelectedItem as LightningRowVm;
                if (vm == null) return;
                string targetDir = vm.IsDirectory ? vm.FullPath : vm.ParentDir;
                dlg.Close();
                if (onJumpToPath != null) onJumpToPath(targetDir, vm.FullPath);
            };
            jumpBtn.Click += delegate { jumpSelected(); };
            rightBtns.Children.Add(jumpBtn);

            Grid.SetColumn(rightBtns, 1);
            fg.Children.Add(rightBtns);
            footer.Child = fg;
            Grid.SetRow(footer, 4);
            root.Children.Add(footer);

            Action openSelected = delegate
            {
                LightningRowVm vm = listBox.SelectedItem as LightningRowVm;
                if (vm == null) return;
                if (vm.IsDirectory)
                {
                    dlg.Close();
                    if (onJumpToPath != null) onJumpToPath(vm.FullPath, null);
                }
                else
                {
                    try { Process.Start(new ProcessStartInfo(vm.FullPath) { UseShellExecute = true }); } catch { }
                    dlg.Close();
                }
            };

            runSearch = delegate
            {
                string q = queryBox.Text ?? "";
                placeholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

                LightningSearchResult res = LightningIndexService.Search(q, activeCat, activeMinSize, 250);
                rows.Clear();
                foreach (IndexEntry e in res.Matches)
                {
                    DateTime mod = e.ModifiedTicks > 0 ? new DateTime(e.ModifiedTicks) : DateTime.MinValue;
                    rows.Add(new LightningRowVm
                    {
                        Name = e.Name,
                        ParentDir = System.IO.Path.GetDirectoryName(e.FullPath) ?? e.FullPath,
                        FullPath = e.FullPath,
                        SizeFormatted = e.IsDirectory ? "폴더" : FileItem.FormatBytes(e.Size),
                        ModifiedFormatted = mod == DateTime.MinValue ? "—" : mod.ToString("yyyy. M. d."),
                        IsDirectory = e.IsDirectory,
                        Icon = IconFactory.GetCategoryIcon(e.Category)
                    });
                }

                if (rows.Count > 0) listBox.SelectedIndex = 0;

                if (LightningIndexService.IsIndexing)
                {
                    statusTxt.Text = string.Format("전체 PC 인덱싱 중... ({0:N0}개 스캔됨)  ·  결과 {1:N0}건 ({2:0.0} ms)",
                        LightningIndexService.LiveScanCount, res.TotalMatched, res.ElapsedMs);
                }
                else
                {
                    statusTxt.Text = string.Format("인덱스 {0:N0}개  ·  일치 {1:N0}건  ·  {2:0.1} ms",
                        LightningIndexService.TotalCount, res.TotalMatched, res.ElapsedMs);
                }
            };

            Action onIdxStatus = delegate
            {
                try { dlg.Dispatcher.BeginInvoke(new Action(delegate { runSearch(); })); } catch { }
            };
            LightningIndexService.StatusChanged += onIdxStatus;
            dlg.Closed += delegate { LightningIndexService.StatusChanged -= onIdxStatus; };

            queryBox.TextChanged += delegate { runSearch(); };
            listBox.MouseDoubleClick += delegate { openSelected(); };

            dlg.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { dlg.Close(); e.Handled = true; }
                else if (e.Key == Key.Enter)
                {
                    if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) jumpSelected();
                    else openSelected();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && rows.Count > 0)
                {
                    listBox.SelectedIndex = Math.Min(rows.Count - 1, listBox.SelectedIndex + 1);
                    listBox.ScrollIntoView(listBox.SelectedItem);
                    e.Handled = true;
                }
                else if (e.Key == Key.Up && rows.Count > 0)
                {
                    listBox.SelectedIndex = Math.Max(0, listBox.SelectedIndex - 1);
                    listBox.ScrollIntoView(listBox.SelectedItem);
                    e.Handled = true;
                }
            };

            dlg.Content = CreateCardShell(root);
            dlg.Loaded += delegate
            {
                runSearch();
                queryBox.Focus();
            };
            dlg.ShowDialog();
        }

        // ============================================================
        // 2. Toss × Apple Storage & Folder Analytics Dashboard
        // ============================================================
        public static void ShowAnalyticsDashboard(Window owner, string folderPath, Action<string> onNavigateToFolder, Action<string> onShowToast, Action onFilesChanged)
        {
            Window dlg = CreateFloatingWindow(owner, 900, 660);
            CancellationTokenSource cts = new CancellationTokenSource();
            dlg.Closed += delegate { cts.Cancel(); };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) }); // Divider
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Scrollable dashboard

            // Header
            Grid hdr = new Grid { Margin = new Thickness(22, 16, 18, 14) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed && e.OriginalSource == hdr) dlg.DragMove();
            };

            StackPanel titleSp = new StackPanel();
            TextBlock mainTitle = new TextBlock { Text = "저장 공간 · 폴더 통계 분석", FontSize = 18, FontWeight = FontWeights.Bold };
            mainTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            titleSp.Children.Add(mainTitle);

            TextBlock pathSub = new TextBlock { Text = folderPath, FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            pathSub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            titleSp.Children.Add(pathSub);
            Grid.SetColumn(titleSp, 0);
            hdr.Children.Add(titleSp);

            Button closeBtn = new Button { Content = "닫기", Height = 32, Padding = new Thickness(14, 0, 14, 0), FontSize = 12.5 };
            closeBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            closeBtn.Click += delegate { dlg.Close(); };
            Grid.SetColumn(closeBtn, 1);
            hdr.Children.Add(closeBtn);
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            Border div = new Border { Height = 1 };
            div.SetResourceReference(Border.BackgroundProperty, "BorderSubtle");
            Grid.SetRow(div, 1);
            root.Children.Add(div);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(22, 18, 22, 20) };
            StackPanel body = new StackPanel();
            sv.Content = body;
            Grid.SetRow(sv, 2);
            root.Children.Add(sv);

            // Loading Indicator
            TextBlock loadingTxt = new TextBlock
            {
                Text = "고속 Win32 스캔으로 용량과 통계를 분석하고 있어요...",
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 160, 0, 0)
            };
            loadingTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            body.Children.Add(loadingTxt);

            Action loadReport = async delegate
            {
                FolderAnalyticsReport report = await AnalyticsAndOrganizerService.AnalyzeFolderAsync(folderPath, cts.Token);
                if (cts.IsCancellationRequested) return;

                body.Children.Clear();

                // 1. Top 3 Toss KPI Cards
                Grid kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 18) };
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border k1 = CreateKpiCard("총 사용 용량", FileItem.FormatBytes(report.TotalBytes), "하위 폴더 전체 합계", "AccentBlue");
                Grid.SetColumn(k1, 0); kpiGrid.Children.Add(k1);

                Border k2 = CreateKpiCard("파일 · 폴더 수", string.Format("{0:N0}개", report.TotalFiles), string.Format("폴더 {0:N0}개 포함", report.TotalFolders), "TextPrimary");
                Grid.SetColumn(k2, 2); kpiGrid.Children.Add(k2);

                Border k3 = CreateKpiCard("분석 속도", string.Format("{0:0.0} ms", report.ElapsedMs), "Win32 네이티브 스캔", "AccentSuccess");
                Grid.SetColumn(k3, 4); kpiGrid.Children.Add(k3);
                body.Children.Add(kpiGrid);

                // 2. Apple macOS Storage Segmented Bar Card
                Border storageCard = new Border
                {
                    CornerRadius = new CornerRadius(14),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(18, 16, 18, 16),
                    Margin = new Thickness(0, 0, 0, 18)
                };
                storageCard.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
                storageCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

                StackPanel stStack = new StackPanel();
                TextBlock stTitle = new TextBlock { Text = "유형별 용량 분포", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) };
                stTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                stStack.Children.Add(stTitle);

                // Multi-color stacked pill bar
                Border barOuter = new Border { Height = 16, CornerRadius = new CornerRadius(8), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 14) };
                barOuter.SetResourceReference(Border.BackgroundProperty, "DriveBarTrack");

                Grid stackedBar = new Grid();
                for (int i = 0; i < report.Categories.Count; i++)
                {
                    CategoryStat c = report.Categories[i];
                    double w = Math.Max(0.015, c.Ratio);
                    stackedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
                    Border seg = new Border
                    {
                        Background = Solid(c.ColorHex),
                        Margin = new Thickness(i == 0 ? 0 : 1.5, 0, 0, 0),
                        ToolTip = string.Format("{0}: {1} ({2:0.1}%)", c.Label, FileItem.FormatBytes(c.TotalBytes), c.Ratio * 100)
                    };
                    Grid.SetColumn(seg, i);
                    stackedBar.Children.Add(seg);
                }
                barOuter.Child = stackedBar;
                stStack.Children.Add(barOuter);

                // Legend WrapPanel
                WrapPanel legend = new WrapPanel();
                foreach (CategoryStat c in report.Categories)
                {
                    StackPanel itemSp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 6) };
                    itemSp.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = Solid(c.ColorHex), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
                    TextBlock lbl = new TextBlock
                    {
                        Text = string.Format("{0}  {1} ({2:0.#}%)", c.Label, FileItem.FormatBytes(c.TotalBytes), c.Ratio * 100),
                        FontSize = 12
                    };
                    lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                    itemSp.Children.Add(lbl);
                    legend.Children.Add(itemSp);
                }
                stStack.Children.Add(legend);
                storageCard.Child = stStack;
                body.Children.Add(storageCard);

                // 3. Two-Column Section: Top 10 Folders | Top 15 Large Files
                Grid cols = new Grid();
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                // Left: Top Folders Horizontal Bar Chart
                Border folderCard = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(16, 14, 16, 14) };
                folderCard.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
                folderCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

                StackPanel fStack = new StackPanel();
                TextBlock fTitle = new TextBlock { Text = "상위 용량 폴더 TOP 10 (클릭해 이동)", FontSize = 13.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) };
                fTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                fStack.Children.Add(fTitle);

                foreach (FolderStat fs in report.TopFolders)
                {
                    FolderStat localFs = fs;
                    Button rowBtn = new Button
                    {
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        Padding = new Thickness(8, 6, 8, 6),
                        Margin = new Thickness(0, 1, 0, 2),
                        Cursor = Cursors.Hand
                    };
                    rowBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");

                    StackPanel rs = new StackPanel();
                    Grid topLine = new Grid { Margin = new Thickness(0, 0, 0, 5) };
                    topLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    topLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    TextBlock fn = new TextBlock { Text = localFs.Name, FontSize = 12.5, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis };
                    fn.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                    Grid.SetColumn(fn, 0); topLine.Children.Add(fn);

                    TextBlock fv = new TextBlock { Text = string.Format("{0} ({1:0.#}%)", FileItem.FormatBytes(localFs.TotalBytes), localFs.Ratio * 100), FontSize = 11.5 };
                    fv.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                    Grid.SetColumn(fv, 1); topLine.Children.Add(fv);
                    rs.Children.Add(topLine);

                    Border track = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), ClipToBounds = true };
                    track.SetResourceReference(Border.BackgroundProperty, "DriveBarTrack");
                    Grid bg = new Grid();
                    double r = Math.Max(0.02, Math.Min(1.0, localFs.Ratio));
                    bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(r, GridUnitType.Star) });
                    bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1.0 - r), GridUnitType.Star) });
                    Border fill = new Border { CornerRadius = new CornerRadius(2.5) };
                    fill.SetResourceReference(Border.BackgroundProperty, "AccentBlue");
                    Grid.SetColumn(fill, 0); bg.Children.Add(fill);
                    track.Child = bg;
                    rs.Children.Add(track);

                    rowBtn.Content = rs;
                    rowBtn.Click += delegate
                    {
                        if (Directory.Exists(localFs.FullPath))
                        {
                            dlg.Close();
                            if (onNavigateToFolder != null) onNavigateToFolder(localFs.FullPath);
                        }
                    };
                    fStack.Children.Add(rowBtn);
                }

                // Extension summary pills at bottom of left card
                if (report.TopExtensions.Count > 0)
                {
                    TextBlock extTitle = new TextBlock { Text = "주요 확장자 분포", FontSize = 12.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 8) };
                    extTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                    fStack.Children.Add(extTitle);

                    WrapPanel extWrap = new WrapPanel();
                    foreach (ExtensionStat es in report.TopExtensions)
                    {
                        Border pill = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 6) };
                        pill.SetResourceReference(Border.BackgroundProperty, "BgCard");
                        TextBlock et = new TextBlock { Text = string.Format("{0} · {1} ({2})", es.Extension, FileItem.FormatBytes(es.TotalBytes), es.FileCount), FontSize = 11 };
                        et.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                        pill.Child = et;
                        extWrap.Children.Add(pill);
                    }
                    fStack.Children.Add(extWrap);
                }

                folderCard.Child = fStack;
                Grid.SetColumn(folderCard, 0);
                cols.Children.Add(folderCard);

                // Right: Top 15 Largest Files with One-Click Delete / Open
                Border fileCard = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(16, 14, 16, 14) };
                fileCard.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
                fileCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

                StackPanel lfStack = new StackPanel();
                TextBlock lfTitle = new TextBlock { Text = "대용량 파일 TOP 15 (용량 정리)", FontSize = 13.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) };
                lfTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                lfStack.Children.Add(lfTitle);

                foreach (FileItem fi in report.LargestFiles)
                {
                    FileItem localFi = fi;
                    Grid row = new Grid { Margin = new Thickness(0, 3, 0, 5) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    Image ic = new Image { Source = localFi.Icon, Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetColumn(ic, 0); row.Children.Add(ic);

                    StackPanel infoSp = new StackPanel { Margin = new Thickness(4, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                    TextBlock nm = new TextBlock { Text = localFi.Name, FontSize = 12.5, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = localFi.FullPath };
                    nm.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                    infoSp.Children.Add(nm);

                    TextBlock sz = new TextBlock { Text = localFi.SizeFormatted, FontSize = 11 };
                    sz.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
                    infoSp.Children.Add(sz);
                    Grid.SetColumn(infoSp, 1); row.Children.Add(infoSp);

                    Button goBtn = new Button { Content = "열기", Height = 24, Padding = new Thickness(8, 0, 8, 0), FontSize = 11, Margin = new Thickness(0, 0, 4, 0) };
                    goBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
                    goBtn.Click += delegate
                    {
                        string parent = System.IO.Path.GetDirectoryName(localFi.FullPath);
                        if (!string.IsNullOrEmpty(parent)) { dlg.Close(); if (onNavigateToFolder != null) onNavigateToFolder(parent); }
                    };
                    Grid.SetColumn(goBtn, 2); row.Children.Add(goBtn);

                    Button delBtn = new Button { Content = "삭제", Height = 24, Padding = new Thickness(8, 0, 8, 0), FontSize = 11 };
                    delBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
                    delBtn.SetResourceReference(Button.ForegroundProperty, "AccentDanger");
                    delBtn.Click += delegate
                    {
                        try
                        {
                            FileService.DeleteItems(new List<FileItem> { localFi }, false);
                            row.Visibility = Visibility.Collapsed;
                            if (onShowToast != null) onShowToast(localFi.Name + " 휴지통으로 보냈어요");
                            if (onFilesChanged != null) onFilesChanged();
                        }
                        catch { }
                    };
                    Grid.SetColumn(delBtn, 3); row.Children.Add(delBtn);

                    lfStack.Children.Add(row);
                }

                fileCard.Child = lfStack;
                Grid.SetColumn(fileCard, 2);
                cols.Children.Add(fileCard);

                body.Children.Add(cols);
            };

            dlg.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) dlg.Close(); };
            dlg.Content = CreateCardShell(root);
            dlg.Loaded += delegate { loadReport(); };
            dlg.ShowDialog();
        }

        private static Border CreateKpiCard(string label, string bigValue, string sub, string valueBrushKey)
        {
            Border c = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(16, 14, 16, 14) };
            c.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            c.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            StackPanel sp = new StackPanel();
            TextBlock l = new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            l.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            sp.Children.Add(l);

            TextBlock v = new TextBlock { Text = bigValue, FontSize = 22, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) };
            v.SetResourceReference(TextBlock.ForegroundProperty, valueBrushKey);
            sp.Children.Add(v);

            TextBlock s = new TextBlock { Text = sub, FontSize = 11.5 };
            s.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sp.Children.Add(s);

            c.Child = sp;
            return c;
        }

        // ============================================================
        // 3. Smart Auto-Organizer & Duplicate File Cleaner Modal
        // ============================================================
        public static void ShowSmartOrganizer(Window owner, string folderPath, Action<UndoEntry> onPushUndo, Action<string> onShowToast, Action onFilesChanged)
        {
            Window dlg = CreateFloatingWindow(owner, 720, 610);
            CancellationTokenSource dupCts = null;
            dlg.Closed += delegate { if (dupCts != null) dupCts.Cancel(); };

            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header + Mode Tabs
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) }); // Divider
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body

            // Header
            Grid hdr = new Grid { Margin = new Thickness(22, 16, 18, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed && e.OriginalSource == hdr) dlg.DragMove();
            };

            StackPanel tSp = new StackPanel();
            TextBlock title = new TextBlock { Text = "스마트 파일 정리", FontSize = 18, FontWeight = FontWeights.Bold };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            tSp.Children.Add(title);

            TextBlock sub = new TextBlock { Text = "대상 폴더: " + folderPath, FontSize = 12, Margin = new Thickness(0, 3, 0, 10), TextTrimming = TextTrimming.CharacterEllipsis };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            tSp.Children.Add(sub);

            // Segmented Tabs: Auto Organize | Duplicate Cleaner
            StackPanel tabBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button tabOrgBtn = new Button { Content = "자동 폴더 정리", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 6, 0), FontSize = 12.5 };
            tabOrgBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
            Button tabDupBtn = new Button { Content = "중복 파일 찾기", Padding = new Thickness(12, 6, 12, 6), FontSize = 12.5 };
            tabDupBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
            tabBtns.Children.Add(tabOrgBtn);
            tabBtns.Children.Add(tabDupBtn);
            tSp.Children.Add(tabBtns);
            Grid.SetColumn(tSp, 0);
            hdr.Children.Add(tSp);

            Button closeBtn = new Button { Content = "닫기", Height = 32, Padding = new Thickness(14, 0, 14, 0), FontSize = 12.5, VerticalAlignment = VerticalAlignment.Top };
            closeBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            closeBtn.Click += delegate { dlg.Close(); };
            Grid.SetColumn(closeBtn, 1);
            hdr.Children.Add(closeBtn);
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            Border div = new Border { Height = 1 };
            div.SetResourceReference(Border.BackgroundProperty, "BorderSubtle");
            Grid.SetRow(div, 1);
            root.Children.Add(div);

            Grid contentHost = new Grid { Margin = new Thickness(22, 16, 22, 20) };
            Grid.SetRow(contentHost, 2);
            root.Children.Add(contentHost);

            // ---------------- TAB 1: AUTO ORGANIZER ----------------
            Grid orgView = new Grid();
            orgView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Strategy cards
            orgView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Options + Summary
            orgView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Preview list
            orgView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // CTA

            OrganizeStrategy currentStrategy = OrganizeStrategy.ByCategory;
            List<OrganizeMoveItem> currentPlan = new List<OrganizeMoveItem>();

            Grid stratGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            stratGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stratGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            stratGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stratGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            stratGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button sCatBtn = CreateStrategyCard("유형별 정리", "이미지·문서·동영상·코드");
            Button sDateBtn = CreateStrategyCard("연도·월별 정리", "2026-12, 2026-11 형식");
            Button sExtBtn = CreateStrategyCard("확장자별 정리", "PDF·PNG·ZIP 확장자별");
            Grid.SetColumn(sCatBtn, 0); stratGrid.Children.Add(sCatBtn);
            Grid.SetColumn(sDateBtn, 2); stratGrid.Children.Add(sDateBtn);
            Grid.SetColumn(sExtBtn, 4); stratGrid.Children.Add(sExtBtn);
            Grid.SetRow(stratGrid, 0);
            orgView.Children.Add(stratGrid);

            Grid optRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            optRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            optRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock planSummaryTxt = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            planSummaryTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
            Grid.SetColumn(planSummaryTxt, 0);
            optRow.Children.Add(planSummaryTxt);

            CheckBox skipLnkChk = new CheckBox { Content = "바로가기(.lnk) 제외", IsChecked = true, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand };
            skipLnkChk.SetResourceReference(CheckBox.ForegroundProperty, "TextSecondary");
            Grid.SetColumn(skipLnkChk, 1);
            optRow.Children.Add(skipLnkChk);
            Grid.SetRow(optRow, 1);
            orgView.Children.Add(optRow);

            Border previewCard = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 14) };
            previewCard.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            previewCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            ScrollViewer prevSv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel prevStack = new StackPanel();
            prevSv.Content = prevStack;
            previewCard.Child = prevSv;
            Grid.SetRow(previewCard, 2);
            orgView.Children.Add(previewCard);

            Button applyOrgBtn = new Button { Content = "지금 정리하기 (Ctrl+Z로 되돌리기 가능)", Height = 42, FontSize = 14 };
            applyOrgBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            Grid.SetRow(applyOrgBtn, 3);
            orgView.Children.Add(applyOrgBtn);

            Action refreshPlan = delegate
            {
                sCatBtn.SetResourceReference(Button.BackgroundProperty, currentStrategy == OrganizeStrategy.ByCategory ? "BgSelected" : "BgSidebar");
                sDateBtn.SetResourceReference(Button.BackgroundProperty, currentStrategy == OrganizeStrategy.ByYearMonth ? "BgSelected" : "BgSidebar");
                sExtBtn.SetResourceReference(Button.BackgroundProperty, currentStrategy == OrganizeStrategy.ByExtension ? "BgSelected" : "BgSidebar");

                currentPlan = AnalyticsAndOrganizerService.BuildOrganizePlan(folderPath, currentStrategy, skipLnkChk.IsChecked == true);
                prevStack.Children.Clear();

                if (currentPlan.Count == 0)
                {
                    planSummaryTxt.Text = "정리할 파일이 없어요 (이미 깔끔하게 정리되어 있어요)";
                    applyOrgBtn.IsEnabled = false;
                    return;
                }

                applyOrgBtn.IsEnabled = true;
                var grouped = currentPlan.GroupBy(delegate(OrganizeMoveItem x) { return x.TargetFolderName; })
                    .OrderByDescending(delegate(IGrouping<string, OrganizeMoveItem> g) { return g.Count(); })
                    .ToList();

                planSummaryTxt.Text = string.Format("총 {0}개 파일이 {1}개 폴더로 깔끔하게 정리돼요", currentPlan.Count, grouped.Count);

                foreach (IGrouping<string, OrganizeMoveItem> grp in grouped)
                {
                    long grpBytes = grp.Sum(delegate(OrganizeMoveItem x) { return x.Size; });
                    Border grpHdr = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 3, 0, 3) };
                    grpHdr.SetResourceReference(Border.BackgroundProperty, "BgCard");

                    Grid gg = new Grid();
                    gg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    gg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    StackPanel left = new StackPanel();
                    StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal };
                    titleLine.Children.Add(new Image { Source = IconFactory.GetCategoryIcon(FileCategory.Folder), Width = 17, Height = 17, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
                    TextBlock gn = new TextBlock { Text = grp.Key, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                    gn.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                    titleLine.Children.Add(gn);
                    left.Children.Add(titleLine);

                    string sampleNames = string.Join(", ", grp.Take(4).Select(delegate(OrganizeMoveItem x) { return x.FileName; }));
                    if (grp.Count() > 4) sampleNames += string.Format(" 외 {0}개", grp.Count() - 4);
                    TextBlock gs = new TextBlock { Text = sampleNames, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 12, 0) };
                    gs.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
                    left.Children.Add(gs);
                    Grid.SetColumn(left, 0); gg.Children.Add(left);

                    TextBlock gc = new TextBlock { Text = string.Format("{0}개 · {1}", grp.Count(), FileItem.FormatBytes(grpBytes)), FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                    gc.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
                    Grid.SetColumn(gc, 1); gg.Children.Add(gc);

                    grpHdr.Child = gg;
                    prevStack.Children.Add(grpHdr);
                }
            };

            sCatBtn.Click += delegate { currentStrategy = OrganizeStrategy.ByCategory; refreshPlan(); };
            sDateBtn.Click += delegate { currentStrategy = OrganizeStrategy.ByYearMonth; refreshPlan(); };
            sExtBtn.Click += delegate { currentStrategy = OrganizeStrategy.ByExtension; refreshPlan(); };
            skipLnkChk.Checked += delegate { refreshPlan(); };
            skipLnkChk.Unchecked += delegate { refreshPlan(); };

            applyOrgBtn.Click += delegate
            {
                if (currentPlan.Count == 0) return;
                try
                {
                    List<Tuple<string, string>> moved = AnalyticsAndOrganizerService.ExecuteOrganizePlan(currentPlan);
                    if (moved.Count > 0 && onPushUndo != null)
                    {
                        onPushUndo(new UndoEntry
                        {
                            Description = string.Format("스마트 파일 정리 ({0}개)", moved.Count),
                            UndoAction = delegate
                            {
                                HashSet<string> createdDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                foreach (Tuple<string, string> pair in moved)
                                {
                                    if (File.Exists(pair.Item2))
                                    {
                                        createdDirs.Add(System.IO.Path.GetDirectoryName(pair.Item2));
                                        File.Move(pair.Item2, pair.Item1);
                                    }
                                }
                                foreach (string d in createdDirs)
                                {
                                    try { if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d); } catch { }
                                }
                            }
                        });
                    }
                    if (onFilesChanged != null) onFilesChanged();
                    if (onShowToast != null) onShowToast(string.Format("{0}개 파일을 깔끔하게 정리했어요 (Ctrl+Z로 되돌리기)", moved.Count));
                    dlg.Close();
                }
                catch (Exception ex)
                {
                    if (onShowToast != null) onShowToast("정리 실패: " + ex.Message);
                }
            };

            // ---------------- TAB 2: DUPLICATE CLEANER ----------------
            Grid dupView = new Grid { Visibility = Visibility.Collapsed };
            dupView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Controls
            dupView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Results
            dupView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Cleanup CTA

            Grid dupTop = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            dupTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dupTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            CheckBox subDirChk = new CheckBox { Content = "하위 폴더까지 함께 중복 검사", IsChecked = true, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand };
            subDirChk.SetResourceReference(CheckBox.ForegroundProperty, "TextPrimary");
            Grid.SetColumn(subDirChk, 0); dupTop.Children.Add(subDirChk);

            Button scanDupBtn = new Button { Content = "중복 파일 스캔 시작", Height = 34, Padding = new Thickness(14, 0, 14, 0), FontSize = 12.5 };
            scanDupBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            Grid.SetColumn(scanDupBtn, 1); dupTop.Children.Add(scanDupBtn);
            Grid.SetRow(dupTop, 0);
            dupView.Children.Add(dupTop);

            Border dupListWrap = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 14) };
            dupListWrap.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            dupListWrap.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            ScrollViewer dupSv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel dupStack = new StackPanel();
            TextBlock dupInitHint = new TextBlock { Text = "SHA-256 해시로 내용이 100% 동일한 중복 파일만 정확히 찾아드려요.", FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 110, 0, 0) };
            dupInitHint.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            dupStack.Children.Add(dupInitHint);
            dupSv.Content = dupStack;
            dupListWrap.Child = dupSv;
            Grid.SetRow(dupListWrap, 1);
            dupView.Children.Add(dupListWrap);

            Button cleanDupBtn = new Button { Content = "중복 복사본 휴지통으로 정리하기", Height = 42, FontSize = 14, IsEnabled = false };
            cleanDupBtn.SetResourceReference(Button.StyleProperty, "TossDangerButton");
            Grid.SetRow(cleanDupBtn, 2);
            dupView.Children.Add(cleanDupBtn);

            List<FileItem> checkedDuplicates = new List<FileItem>();

            scanDupBtn.Click += async delegate
            {
                if (dupCts != null) dupCts.Cancel();
                dupCts = new CancellationTokenSource();
                scanDupBtn.IsEnabled = false;
                cleanDupBtn.IsEnabled = false;
                checkedDuplicates.Clear();
                dupStack.Children.Clear();

                TextBlock busy = new TextBlock { Text = "파일 크기 비교 및 SHA-256 정밀 스캔 중...", FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 110, 0, 0) };
                busy.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
                dupStack.Children.Add(busy);

                List<DuplicateGroup> groups = await AnalyticsAndOrganizerService.FindDuplicatesAsync(folderPath, subDirChk.IsChecked == true, dupCts.Token);
                scanDupBtn.IsEnabled = true;
                dupStack.Children.Clear();

                if (groups.Count == 0)
                {
                    TextBlock none = new TextBlock { Text = "중복 파일이 발견되지 않았어요!", FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 110, 0, 0) };
                    none.SetResourceReference(TextBlock.ForegroundProperty, "AccentSuccess");
                    dupStack.Children.Add(none);
                    return;
                }

                long totalWaste = groups.Sum(delegate(DuplicateGroup g) { return g.WastedBytes; });
                int totalDupFiles = groups.Sum(delegate(DuplicateGroup g) { return g.Files.Count - 1; });

                TextBlock sumTxt = new TextBlock
                {
                    Text = string.Format("중복 {0}개 그룹 ({1}개 복사본) 발견  ·  {2} 절약 가능", groups.Count, totalDupFiles, FileItem.FormatBytes(totalWaste)),
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                sumTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
                dupStack.Children.Add(sumTxt);

                foreach (DuplicateGroup grp in groups)
                {
                    Border gCard = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 8) };
                    gCard.SetResourceReference(Border.BackgroundProperty, "BgCard");
                    StackPanel gs = new StackPanel();

                    TextBlock gh = new TextBlock { Text = string.Format("{0}  ·  개당 {1} ({2}개)", grp.Files[0].Name, FileItem.FormatBytes(grp.FileSize), grp.Files.Count), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
                    gh.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                    gs.Children.Add(gh);

                    for (int i = 0; i < grp.Files.Count; i++)
                    {
                        FileItem f = grp.Files[i];
                        bool isOriginal = (i == 0);
                        if (!isOriginal) checkedDuplicates.Add(f);

                        TextBlock line = new TextBlock
                        {
                            Text = (isOriginal ? "[원본 유지] " : "[삭제 예정] ") + f.FullPath,
                            FontSize = 11.5,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            Margin = new Thickness(4, 1.5, 0, 1.5)
                        };
                        line.SetResourceReference(TextBlock.ForegroundProperty, isOriginal ? "AccentSuccess" : "AccentDanger");
                        gs.Children.Add(line);
                    }
                    gCard.Child = gs;
                    dupStack.Children.Add(gCard);
                }

                cleanDupBtn.Content = string.Format("중복 복사본 {0}개 휴지통으로 정리하기 ({1} 절약)", checkedDuplicates.Count, FileItem.FormatBytes(totalWaste));
                cleanDupBtn.IsEnabled = checkedDuplicates.Count > 0;
            };

            cleanDupBtn.Click += async delegate
            {
                if (checkedDuplicates.Count == 0) return;
                try
                {
                    int deleted = await Task.Run(delegate { return FileService.DeleteItems(checkedDuplicates, false); });
                    if (onFilesChanged != null) onFilesChanged();
                    if (onShowToast != null) onShowToast(string.Format("중복 파일 {0}개를 휴지통으로 정리했어요", deleted));
                    dlg.Close();
                }
                catch (Exception ex) { if (onShowToast != null) onShowToast("정리 실패: " + ex.Message); }
            };

            contentHost.Children.Add(orgView);
            contentHost.Children.Add(dupView);

            Action<bool> switchTab = delegate(bool showOrg)
            {
                orgView.Visibility = showOrg ? Visibility.Visible : Visibility.Collapsed;
                dupView.Visibility = showOrg ? Visibility.Collapsed : Visibility.Visible;
                tabOrgBtn.SetResourceReference(Button.BackgroundProperty, showOrg ? "BgSelected" : "BgCardSubtle");
                tabOrgBtn.SetResourceReference(Button.ForegroundProperty, showOrg ? "AccentBlue" : "TextSecondary");
                tabOrgBtn.FontWeight = showOrg ? FontWeights.Bold : FontWeights.Normal;
                tabDupBtn.SetResourceReference(Button.BackgroundProperty, !showOrg ? "BgSelected" : "BgCardSubtle");
                tabDupBtn.SetResourceReference(Button.ForegroundProperty, !showOrg ? "AccentBlue" : "TextSecondary");
                tabDupBtn.FontWeight = !showOrg ? FontWeights.Bold : FontWeights.Normal;
            };

            tabOrgBtn.Click += delegate { switchTab(true); };
            tabDupBtn.Click += delegate { switchTab(false); };

            dlg.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) dlg.Close(); };
            dlg.Content = CreateCardShell(root);
            dlg.Loaded += delegate
            {
                switchTab(true);
                refreshPlan();
            };
            dlg.ShowDialog();
        }

        private static Button CreateStrategyCard(string title, string desc)
        {
            Button b = new Button
            {
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(14, 12, 14, 12),
                Cursor = Cursors.Hand
            };
            b.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");

            StackPanel sp = new StackPanel();
            TextBlock t = new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 3) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            sp.Children.Add(t);

            TextBlock d = new TextBlock { Text = desc, FontSize = 11.5 };
            d.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            sp.Children.Add(d);

            b.Content = sp;
            return b;
        }
    }
}
