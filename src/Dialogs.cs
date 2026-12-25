using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace SwiftFinder
{
    public static class TossDialogs
    {
        public static string ShowInputDialog(Window owner, string title, string subtitle, string initialValue, string confirmLabel, bool selectNameWithoutExtension)
        {
            string result = null;
            Window dlg = new Window
            {
                Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false
            };

            Border card = CreateModalCard(390, new Thickness(24, 22, 24, 22));
            StackPanel root = new StackPanel();

            TextBlock titleBlock = new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) };
            titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            root.Children.Add(titleBlock);

            if (!string.IsNullOrEmpty(subtitle))
            {
                TextBlock subBlock = new TextBlock { Text = subtitle, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) };
                subBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                root.Children.Add(subBlock);
            }

            TextBox inputBox;
            Border inputWrap = CreateStyledInput(initialValue ?? "", true, out inputBox);
            inputWrap.Margin = new Thickness(0, 0, 0, 20);
            root.Children.Add(inputWrap);

            Grid btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button cancelBtn = CreateActionButton("취소", false, false);
            cancelBtn.Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            Grid.SetColumn(cancelBtn, 0);
            btnRow.Children.Add(cancelBtn);

            Button okBtn = CreateActionButton(confirmLabel, true, false);
            okBtn.Click += delegate { result = inputBox.Text.Trim(); dlg.DialogResult = true; dlg.Close(); };
            Grid.SetColumn(okBtn, 2);
            btnRow.Children.Add(okBtn);

            root.Children.Add(btnRow);
            card.Child = root;
            dlg.Content = card;

            dlg.Loaded += delegate
            {
                inputBox.Focus();
                if (selectNameWithoutExtension && !string.IsNullOrEmpty(inputBox.Text))
                {
                    int dot = inputBox.Text.LastIndexOf('.');
                    if (dot > 0) inputBox.Select(0, dot); else inputBox.SelectAll();
                }
                else inputBox.SelectAll();
            };

            dlg.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { result = inputBox.Text.Trim(); dlg.DialogResult = true; dlg.Close(); }
                else if (e.Key == Key.Escape) { dlg.DialogResult = false; dlg.Close(); }
            };

            return (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(result)) ? result : null;
        }

        public static bool ShowConfirmDialog(Window owner, string title, string message, string confirmLabel, bool isDestructive)
        {
            Window dlg = new Window
            {
                Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false
            };

            Border card = CreateModalCard(380, new Thickness(24, 22, 24, 22));
            StackPanel root = new StackPanel();

            TextBlock titleBlock = new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
            titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            root.Children.Add(titleBlock);

            TextBlock msgBlock = new TextBlock { Text = message, FontSize = 13.5, LineHeight = 20, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 22) };
            msgBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            root.Children.Add(msgBlock);

            Grid btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button cancelBtn = CreateActionButton("취소", false, false);
            cancelBtn.Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            Grid.SetColumn(cancelBtn, 0);
            btnRow.Children.Add(cancelBtn);

            Button okBtn = CreateActionButton(confirmLabel, !isDestructive, isDestructive);
            okBtn.Click += delegate { dlg.DialogResult = true; dlg.Close(); };
            Grid.SetColumn(okBtn, 2);
            btnRow.Children.Add(okBtn);

            root.Children.Add(btnRow);
            card.Child = root;
            dlg.Content = card;

            dlg.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { dlg.DialogResult = true; dlg.Close(); }
                else if (e.Key == Key.Escape) { dlg.DialogResult = false; dlg.Close(); }
            };

            return dlg.ShowDialog() == true;
        }

        public static CommandPaletteItem ShowCommandPalette(Window owner, List<CommandPaletteItem> allCommands)
        {
            CommandPaletteItem chosen = null;
            Window dlg = new Window
            {
                Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false
            };

            Border card = CreateModalCard(540, new Thickness(0));
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid searchHeader = new Grid { Margin = new Thickness(18, 14, 18, 14) };
            searchHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            System.Windows.Shapes.Path sIcon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(IconFactory.GetGlyphData("search")),
                StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Stretch = Stretch.Uniform, Width = 17, Height = 17, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
            };
            sIcon.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "AccentBlue");
            Grid.SetColumn(sIcon, 0);
            searchHeader.Children.Add(sIcon);

            Grid inputStack = new Grid();
            TextBlock placeholder = new TextBlock { Text = "명령어, 즐겨찾기, 최근 폴더 검색...", FontSize = 15, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            placeholder.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            inputStack.Children.Add(placeholder);

            TextBox queryBox = new TextBox { FontSize = 15, BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center };
            queryBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            queryBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBlue");
            inputStack.Children.Add(queryBox);
            Grid.SetColumn(inputStack, 1);
            searchHeader.Children.Add(inputStack);

            Border escPill = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 3, 7, 3), VerticalAlignment = VerticalAlignment.Center };
            escPill.SetResourceReference(Border.BackgroundProperty, "BgCardSubtle");
            TextBlock escTxt = new TextBlock { Text = "ESC", FontSize = 11, FontWeight = FontWeights.SemiBold };
            escTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            escPill.Child = escTxt;
            Grid.SetColumn(escPill, 2);
            searchHeader.Children.Add(escPill);

            Grid.SetRow(searchHeader, 0);
            root.Children.Add(searchHeader);

            Border div = new Border { Height = 1 };
            div.SetResourceReference(Border.BackgroundProperty, "BorderSubtle");
            Grid.SetRow(div, 1);
            root.Children.Add(div);

            ListBox resultsList = new ListBox { MaxHeight = 340, MinHeight = 120, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(8, 8, 8, 8) };
            ScrollViewer.SetHorizontalScrollBarVisibility(resultsList, ScrollBarVisibility.Disabled);
            Grid.SetRow(resultsList, 2);
            root.Children.Add(resultsList);

            Border footer = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 9, 16, 9), CornerRadius = new CornerRadius(0, 0, 18, 18) };
            footer.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            footer.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            TextBlock hintTxt = new TextBlock { Text = "↑↓ 이동  ·  Enter 실행  ·  Esc 닫기", FontSize = 11.5 };
            hintTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            footer.Child = hintTxt;
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            List<CommandPaletteItem> filtered = new List<CommandPaletteItem>();
            Action refreshList = delegate
            {
                string q = (queryBox.Text ?? "").Trim();
                placeholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
                resultsList.Items.Clear();
                filtered.Clear();

                IEnumerable<CommandPaletteItem> matches = allCommands;
                if (!string.IsNullOrEmpty(q))
                {
                    matches = allCommands.Where(delegate(CommandPaletteItem c)
                    {
                        return (c.Title != null && c.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (c.Subtitle != null && c.Subtitle.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               (c.Category != null && c.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                    });
                }

                foreach (CommandPaletteItem item in matches.Take(25))
                {
                    filtered.Add(item);
                    resultsList.Items.Add(BuildPaletteRow(item));
                }
                if (resultsList.Items.Count > 0) resultsList.SelectedIndex = 0;
            };

            Action executeSelected = delegate
            {
                int idx = resultsList.SelectedIndex;
                if (idx >= 0 && idx < filtered.Count)
                {
                    chosen = filtered[idx];
                    dlg.DialogResult = true;
                    dlg.Close();
                }
            };

            queryBox.TextChanged += delegate { refreshList(); };
            resultsList.MouseDoubleClick += delegate { executeSelected(); };
            resultsList.MouseLeftButtonUp += delegate { executeSelected(); };

            dlg.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { dlg.DialogResult = false; dlg.Close(); e.Handled = true; }
                else if (e.Key == Key.Enter) { executeSelected(); e.Handled = true; }
                else if (e.Key == Key.Down)
                {
                    if (resultsList.Items.Count > 0) { resultsList.SelectedIndex = (resultsList.SelectedIndex + 1) % resultsList.Items.Count; resultsList.ScrollIntoView(resultsList.SelectedItem); }
                    e.Handled = true;
                }
                else if (e.Key == Key.Up)
                {
                    if (resultsList.Items.Count > 0) { resultsList.SelectedIndex = (resultsList.SelectedIndex - 1 + resultsList.Items.Count) % resultsList.Items.Count; resultsList.ScrollIntoView(resultsList.SelectedItem); }
                    e.Handled = true;
                }
            };

            card.Child = root;
            dlg.Content = card;
            dlg.Loaded += delegate { refreshList(); queryBox.Focus(); };
            dlg.Deactivated += delegate { try { if (dlg.IsVisible) dlg.Close(); } catch { } };
            dlg.ShowDialog();
            return chosen;
        }

        private static ListBoxItem BuildPaletteRow(CommandPaletteItem item)
        {
            ListBoxItem lbi = new ListBoxItem { Padding = new Thickness(0), Margin = new Thickness(0, 1, 0, 1), HorizontalContentAlignment = HorizontalAlignment.Stretch, Cursor = Cursors.Hand };
            lbi.SetResourceReference(ListBoxItem.StyleProperty, "FileListItemStyle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            System.Windows.Shapes.Path glyph = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(IconFactory.GetGlyphData(item.IconKey ?? "command")),
                StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Stretch = Stretch.Uniform, Width = 15, Height = 15, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
            };
            glyph.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "TextSecondary");
            Grid.SetColumn(glyph, 0);
            g.Children.Add(glyph);

            StackPanel textCol = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock title = new TextBlock { Text = item.Title, FontSize = 13.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            textCol.Children.Add(title);

            if (!string.IsNullOrEmpty(item.Subtitle))
            {
                TextBlock sub = new TextBlock { Text = "  " + item.Subtitle, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 240 };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
                textCol.Children.Add(sub);
            }
            Grid.SetColumn(textCol, 1);
            g.Children.Add(textCol);

            if (!string.IsNullOrEmpty(item.Shortcut))
            {
                Border badge = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 2, 7, 2), VerticalAlignment = VerticalAlignment.Center };
                badge.SetResourceReference(Border.BackgroundProperty, "BgCardSubtle");
                TextBlock sc = new TextBlock { Text = item.Shortcut, FontSize = 11, FontWeight = FontWeights.Medium };
                sc.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                badge.Child = sc;
                Grid.SetColumn(badge, 2);
                g.Children.Add(badge);
            }

            lbi.Content = g;
            return lbi;
        }

        public static List<Tuple<FileItem, string>> ShowBatchRenameDialog(Window owner, List<FileItem> items)
        {
            List<Tuple<FileItem, string>> finalPlan = null;
            Window dlg = new Window
            {
                Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false
            };

            Border card = CreateModalCard(540, new Thickness(24, 22, 24, 22));
            StackPanel root = new StackPanel();

            TextBlock title = new TextBlock { Text = string.Format("일괄 이름 바꾸기 ({0}개)", items.Count), FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            root.Children.Add(title);

            TextBlock sub = new TextBlock { Text = "바뀔 이름을 아래에서 실시간으로 확인한 뒤 한 번에 적용해요.", FontSize = 12.5, Margin = new Thickness(0, 0, 0, 16) };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            root.Children.Add(sub);

            Grid row1 = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBox findBox;
            StackPanel findCol = CreateLabeledInput("찾을 텍스트", "", out findBox);
            Grid.SetColumn(findCol, 0);
            row1.Children.Add(findCol);

            TextBox replaceBox;
            StackPanel repCol = CreateLabeledInput("바꿀 텍스트", "", out replaceBox);
            Grid.SetColumn(repCol, 2);
            row1.Children.Add(repCol);
            root.Children.Add(row1);

            Grid row2 = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBox prefixBox;
            StackPanel preCol = CreateLabeledInput("앞에 붙이기 (접두사)", "", out prefixBox);
            Grid.SetColumn(preCol, 0);
            row2.Children.Add(preCol);

            TextBox suffixBox;
            StackPanel sufCol = CreateLabeledInput("뒤에 붙이기 (접미사)", "", out suffixBox);
            Grid.SetColumn(sufCol, 2);
            row2.Children.Add(sufCol);
            root.Children.Add(row2);

            CheckBox addNumChk = new CheckBox { Content = "끝에 순번 붙이기 (_01, _02, ...)", FontSize = 13, Margin = new Thickness(0, 0, 0, 14), Cursor = Cursors.Hand };
            addNumChk.SetResourceReference(CheckBox.ForegroundProperty, "TextPrimary");
            root.Children.Add(addNumChk);

            TextBlock previewLbl = new TextBlock { Text = "변경 미리보기", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            previewLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            root.Children.Add(previewLbl);

            Border previewWrap = new Border { Height = 165, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 18) };
            previewWrap.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            previewWrap.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            ScrollViewer previewSv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel previewStack = new StackPanel();
            previewSv.Content = previewStack;
            previewWrap.Child = previewSv;
            root.Children.Add(previewWrap);

            Func<List<Tuple<FileItem, string>>> computePlan = delegate
            {
                List<Tuple<FileItem, string>> plan = new List<Tuple<FileItem, string>>();
                string find = findBox.Text ?? "";
                string rep = replaceBox.Text ?? "";
                string pre = prefixBox.Text ?? "";
                string suf = suffixBox.Text ?? "";
                bool addNum = (addNumChk.IsChecked == true);
                int padWidth = items.Count >= 100 ? 3 : 2;

                for (int i = 0; i < items.Count; i++)
                {
                    FileItem fi = items[i];
                    string baseName = fi.IsDirectory ? fi.Name : Path.GetFileNameWithoutExtension(fi.Name);
                    string ext = fi.IsDirectory ? "" : fi.Extension;
                    if (!string.IsNullOrEmpty(find)) baseName = baseName.Replace(find, rep);
                    string newBase = pre + baseName + suf;
                    if (addNum) newBase += "_" + (i + 1).ToString().PadLeft(padWidth, '0');
                    plan.Add(Tuple.Create(fi, newBase + ext));
                }
                return plan;
            };

            Action refreshPreview = delegate
            {
                previewStack.Children.Clear();
                foreach (Tuple<FileItem, string> pair in computePlan().Take(40))
                {
                    bool changed = !string.Equals(pair.Item1.Name, pair.Item2, StringComparison.Ordinal);
                    Grid row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    TextBlock oldTxt = new TextBlock { Text = pair.Item1.Name, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
                    oldTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
                    Grid.SetColumn(oldTxt, 0);
                    row.Children.Add(oldTxt);

                    TextBlock arrow = new TextBlock { Text = "→", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
                    arrow.SetResourceReference(TextBlock.ForegroundProperty, changed ? "AccentBlue" : "TextTertiary");
                    Grid.SetColumn(arrow, 1);
                    row.Children.Add(arrow);

                    TextBlock newTxt = new TextBlock { Text = pair.Item2, FontSize = 12, FontWeight = changed ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
                    newTxt.SetResourceReference(TextBlock.ForegroundProperty, changed ? "AccentBlue" : "TextSecondary");
                    Grid.SetColumn(newTxt, 2);
                    row.Children.Add(newTxt);
                    previewStack.Children.Add(row);
                }
            };

            findBox.TextChanged += delegate { refreshPreview(); };
            replaceBox.TextChanged += delegate { refreshPreview(); };
            prefixBox.TextChanged += delegate { refreshPreview(); };
            suffixBox.TextChanged += delegate { refreshPreview(); };
            addNumChk.Checked += delegate { refreshPreview(); };
            addNumChk.Unchecked += delegate { refreshPreview(); };

            Grid btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button cancelBtn = CreateActionButton("취소", false, false);
            cancelBtn.Click += delegate { dlg.DialogResult = false; dlg.Close(); };
            Grid.SetColumn(cancelBtn, 0);
            btnRow.Children.Add(cancelBtn);

            Button okBtn = CreateActionButton("일괄 적용하기", true, false);
            okBtn.Click += delegate { finalPlan = computePlan(); dlg.DialogResult = true; dlg.Close(); };
            Grid.SetColumn(okBtn, 2);
            btnRow.Children.Add(okBtn);

            root.Children.Add(btnRow);
            card.Child = root;
            dlg.Content = card;

            dlg.Loaded += delegate { refreshPreview(); findBox.Focus(); };
            dlg.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { dlg.DialogResult = false; dlg.Close(); } };
            return dlg.ShowDialog() == true ? finalPlan : null;
        }

        private static Border CreateModalCard(double width, Thickness padding)
        {
            Border card = new Border
            {
                Width = width, CornerRadius = new CornerRadius(18), Padding = padding, Margin = new Thickness(18), BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 28, ShadowDepth = 8, Opacity = ThemeManager.IsDarkMode ? 0.55 : 0.16 }
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderDefault");
            return card;
        }

        private static Border CreateStyledInput(string initialValue, bool accentBorder, out TextBox box)
        {
            Border inputWrap = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(accentBorder ? 1.5 : 1), Padding = new Thickness(11, 7, 11, 7) };
            inputWrap.SetResourceReference(Border.BackgroundProperty, "BgInput");
            inputWrap.SetResourceReference(Border.BorderBrushProperty, accentBorder ? "AccentBlue" : "BorderDefault");
            box = new TextBox { Text = initialValue, FontSize = 13.5, BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center };
            box.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            box.SetResourceReference(TextBox.CaretBrushProperty, "AccentBlue");
            inputWrap.Child = box;
            return inputWrap;
        }

        private static StackPanel CreateLabeledInput(string label, string initialValue, out TextBox box)
        {
            StackPanel sp = new StackPanel();
            TextBlock lbl = new TextBlock { Text = label, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 5) };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sp.Children.Add(lbl);
            sp.Children.Add(CreateStyledInput(initialValue, false, out box));
            return sp;
        }

        private static Button CreateActionButton(string label, bool isPrimary, bool isDestructive)
        {
            Button btn = new Button { Content = label, Height = 40, FontSize = 14, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand };
            if (isDestructive) btn.SetResourceReference(Button.StyleProperty, "TossDangerButton");
            else if (isPrimary) btn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            else btn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            return btn;
        }
    }
}
