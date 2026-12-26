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
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace SwiftFinder
{
    public class MainWindow : Window
    {
        private AppSettings _settings;
        private ObservableCollection<TabSession> _tabs;
        private TabSession _activeTab;
        private List<FileItem> _allFolderItems;
        private ObservableCollection<FileItem> _visibleItems;

        // Dual Pane Secondary State
        private string _secondaryPath;
        private Stack<string> _secondaryBackStack;
        private ObservableCollection<FileItem> _secondaryItems;
        private bool _secondaryPaneFocused;

        // Filters, Tags & Undo
        private CategoryFilter _categoryFilter;
        private string _activeTagFilter;
        private Stack<UndoEntry> _undoStack;
        private Dictionary<CategoryFilter, Button> _filterButtons;

        private SortField _sortField;
        private bool _sortAscending;
        private ViewMode _viewMode;
        private bool _isDeepSearchActive;
        private CancellationTokenSource _searchCts;
        private CancellationTokenSource _thumbCts;
        private CancellationTokenSource _previewCts;
        private FileSystemWatcher _watcher;
        private DispatcherTimer _watcherDebounce;
        private DispatcherTimer _toastTimer;
        private Point _dragStartPoint;
        private bool _isDraggingSelection;

        // UI Elements
        private Border _rootOuterBorder;
        private StackPanel _tabStripPanel;
        private Button _backBtn;
        private Button _forwardBtn;
        private Button _upBtn;
        private Button _themeBtn;
        private Button _previewToggleBtn;
        private Button _dualPaneBtn;
        private Button _listModeBtn;
        private Button _gridModeBtn;

        private Border _breadcrumbContainer;
        private StackPanel _breadcrumbPanel;
        private TextBox _pathInputBox;

        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private Button _deepSearchPillBtn;
        private Button _clearSearchBtn;

        private ColumnDefinition _sidebarCol;
        private Border _sidebarBorder;
        private StackPanel _sidebarFavoritesPanel;
        private StackPanel _sidebarTagsPanel;
        private TextBlock _sidebarDevicesHeader;
        private StackPanel _sidebarDevicesPanel;
        private StackPanel _sidebarDrivesPanel;
        private DispatcherTimer _deviceChangeDebounce;
        private List<PortableDeviceInfo> _connectedDevices;

        private StackPanel _filterChipPanel;
        private Border _activeTagBanner;
        private TextBlock _activeTagBannerText;

        private ColumnDefinition _secondaryPaneCol;
        private Border _primaryAccentTopBar;
        private Border _secondaryPaneBorder;
        private Border _secondaryAccentTopBar;
        private TextBlock _secondaryPathTitle;
        private ListBox _secondaryListBox;

        private const string THIS_PC_PATH = "__THIS_PC__";

        private Button _cmdCutBtn;
        private Button _cmdCopyBtn;
        private Button _cmdPasteBtn;
        private Button _cmdRenameBtn;
        private Button _cmdDeleteBtn;
        private Button _thisPcSidebarBtn;
        private ScrollViewer _thisPcOverlay;
        private StackPanel _thisPcContent;

        private Border _columnHeaderBorder;
        private TextBlock _hdrNameSort;
        private TextBlock _hdrDateSort;
        private TextBlock _hdrTypeSort;
        private TextBlock _hdrSizeSort;

        private ListBox _fileListBox;
        private Border _emptyStateOverlay;
        private TextBlock _emptyTitleText;
        private TextBlock _emptySubText;
        private Button _emptyActionBtn;

        private ColumnDefinition _inspectorCol;
        private Border _inspectorBorder;
        private StackPanel _inspectorContent;

        private TextBlock _statusLeftText;
        private Button _hiddenToggleBtn;
        private TextBlock _speedBadgeText;
        private Border _toastBorder;
        private TextBlock _toastText;
        private TranslateTransform _toastTranslate;

        private DataTemplate _listItemTemplate;
        private DataTemplate _gridItemTemplate;
        private DataTemplate _compactDualItemTemplate;
        private ItemsPanelTemplate _listPanelTemplate;
        private ItemsPanelTemplate _gridPanelTemplate;

        private string _missingCliPathWarning;

        public MainWindow(string initialPath)
        {
            _settings = FileService.LoadSettings();
            _tabs = new ObservableCollection<TabSession>();
            _allFolderItems = new List<FileItem>();
            _visibleItems = new ObservableCollection<FileItem>();
            _secondaryItems = new ObservableCollection<FileItem>();
            _secondaryBackStack = new Stack<string>();
            _undoStack = new Stack<UndoEntry>();
            _filterButtons = new Dictionary<CategoryFilter, Button>();
            _connectedDevices = new List<PortableDeviceInfo>();
            _categoryFilter = CategoryFilter.All;

            _sortField = ParseSortField(_settings.SortFieldName);
            _sortAscending = _settings.SortAscending;
            _viewMode = string.Equals(_settings.ViewModeName, "Grid", StringComparison.OrdinalIgnoreCase) ? ViewMode.Grid : ViewMode.List;

            Title = "SwiftFinder";
            Icon = IconFactory.CreateBrandLogoImage();
            Width = _settings.WindowWidth;
            Height = _settings.WindowHeight;
            MinWidth = 820;
            MinHeight = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            SetResourceReference(BackgroundProperty, "BgCanvas");

            WindowChrome chrome = new WindowChrome
            {
                CaptionHeight = 42,
                ResizeBorderThickness = new Thickness(6),
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(this, chrome);

            BuildTemplates();
            BuildLayout();
            SetupWatcherTimer();
            SetupKeyboardAndMouseBindings();

            this.SourceInitialized += delegate
            {
                NativeWin32.ApplyWindowDwmAttributes(this, _settings.IsDarkMode);
                HwndSource src = PresentationSource.FromVisual(this) as HwndSource;
                if (src != null) src.AddHook(WndProcHook);
            };
            this.Loaded += delegate
            {
                LightningIndexService.EnsureStarted();
                if (!string.IsNullOrEmpty(_missingCliPathWarning))
                {
                    ShowToast("바로가기 대상 폴더를 찾을 수 없어요: " + _missingCliPathWarning);
                    _missingCliPathWarning = null;
                }
            };
            this.StateChanged += OnWindowStateChanged;
            this.Closing += OnWindowClosing;

            string startDir = ResolveInitialPath(initialPath);
            _secondaryPath = (!string.IsNullOrEmpty(_settings.SecondaryPanePath) && Directory.Exists(_settings.SecondaryPanePath))
                ? _settings.SecondaryPanePath
                : (NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Downloads) ?? startDir);

            CreateNewTab(startDir, true);
            RefreshSidebar();
            ApplyPanelVisibility();
            ApplyDualPaneVisibility();
            ApplyViewModeVisuals();
            UpdateFilterChipVisuals();
            UpdateSortHeaderIndicators();
        }

        private string ResolveInitialPath(string cliPath)
        {
            string chosen = null;
            if (!string.IsNullOrEmpty(cliPath))
            {
                if (Directory.Exists(cliPath)) chosen = cliPath;
                else _missingCliPathWarning = cliPath;
            }
            if (chosen == null)
            {
                if (!string.IsNullOrEmpty(_settings.LastPath) && Directory.Exists(_settings.LastPath)) chosen = _settings.LastPath;
                else
                {
                    string desktop = NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Desktop);
                    if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop)) chosen = desktop;
                    else chosen = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                }
            }
            if (!string.IsNullOrEmpty(chosen) && chosen.Length >= 2 && chosen[1] == ':')
            {
                chosen = char.ToUpperInvariant(chosen[0]) + chosen.Substring(1);
            }
            return chosen;
        }

        private SortField ParseSortField(string name)
        {
            if (string.Equals(name, "Modified", StringComparison.OrdinalIgnoreCase)) return SortField.Modified;
            if (string.Equals(name, "Type", StringComparison.OrdinalIgnoreCase)) return SortField.Type;
            if (string.Equals(name, "Size", StringComparison.OrdinalIgnoreCase)) return SortField.Size;
            return SortField.Name;
        }

        // ============================================================
        // Item Templates (List View, Grid View, Compact Dual Pane)
        // ============================================================
        private void BuildTemplates()
        {
            string listTemplateXaml = @"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Grid Opacity='{Binding ItemOpacity}'>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width='32'/>
            <ColumnDefinition Width='*'/>
            <ColumnDefinition Width='142'/>
            <ColumnDefinition Width='124'/>
            <ColumnDefinition Width='92'/>
        </Grid.ColumnDefinitions>
        <Image Grid.Column='0' Source='{Binding Icon}' Width='22' Height='22'
               HorizontalAlignment='Left' VerticalAlignment='Center'
               RenderOptions.BitmapScalingMode='HighQuality'/>
        <StackPanel Grid.Column='1' Orientation='Horizontal' VerticalAlignment='Center' Margin='2,0,12,0'>
            <TextBlock Text='{Binding Name}' VerticalAlignment='Center'
                       FontSize='13.5' TextTrimming='CharacterEllipsis'
                       Foreground='{DynamicResource TextPrimary}'/>
            <Ellipse Width='8' Height='8' Margin='8,1,0,0' VerticalAlignment='Center'
                     Fill='{Binding TagBrush}' Visibility='{Binding TagVisibility}'/>
        </StackPanel>
        <TextBlock Grid.Column='2' Text='{Binding ModifiedFormatted}' VerticalAlignment='Center'
                   FontSize='12.5' Foreground='{DynamicResource TextTertiary}' Margin='4,0'/>
        <TextBlock Grid.Column='3' Text='{Binding TypeLabel}' VerticalAlignment='Center'
                   FontSize='12.5' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource TextTertiary}' Margin='4,0'/>
        <TextBlock Grid.Column='4' Text='{Binding SizeFormatted}' VerticalAlignment='Center'
                   HorizontalAlignment='Right' FontSize='12.5' Foreground='{DynamicResource TextSecondary}'/>
    </Grid>
</DataTemplate>";

            string compactDualXaml = @"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Grid Opacity='{Binding ItemOpacity}'>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width='28'/>
            <ColumnDefinition Width='*'/>
            <ColumnDefinition Width='76'/>
        </Grid.ColumnDefinitions>
        <Image Grid.Column='0' Source='{Binding Icon}' Width='20' Height='20'
               HorizontalAlignment='Left' VerticalAlignment='Center'
               RenderOptions.BitmapScalingMode='HighQuality'/>
        <StackPanel Grid.Column='1' Orientation='Horizontal' VerticalAlignment='Center' Margin='2,0,8,0'>
            <TextBlock Text='{Binding Name}' VerticalAlignment='Center'
                       FontSize='13' TextTrimming='CharacterEllipsis'
                       Foreground='{DynamicResource TextPrimary}'/>
            <Ellipse Width='7' Height='7' Margin='6,1,0,0' VerticalAlignment='Center'
                     Fill='{Binding TagBrush}' Visibility='{Binding TagVisibility}'/>
        </StackPanel>
        <TextBlock Grid.Column='2' Text='{Binding SizeFormatted}' VerticalAlignment='Center'
                   HorizontalAlignment='Right' FontSize='12' Foreground='{DynamicResource TextTertiary}'/>
    </Grid>
</DataTemplate>";

            string gridTemplateXaml = @"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <StackPanel Width='108' HorizontalAlignment='Center' Opacity='{Binding ItemOpacity}'>
        <Grid Width='68' Height='68' HorizontalAlignment='Center' Margin='0,0,0,7'>
            <Border Width='66' Height='66' CornerRadius='12' ClipToBounds='True'>
                <Image Source='{Binding GridVisual}' Width='58' Height='58' Stretch='Uniform'
                       HorizontalAlignment='Center' VerticalAlignment='Center'
                       RenderOptions.BitmapScalingMode='HighQuality'/>
            </Border>
            <Ellipse Width='9' Height='9' HorizontalAlignment='Right' VerticalAlignment='Top' Margin='0,2,2,0'
                     Fill='{Binding TagBrush}' Visibility='{Binding TagVisibility}'/>
        </Grid>
        <TextBlock Text='{Binding Name}' FontSize='12' TextAlignment='Center'
                   TextWrapping='Wrap' TextTrimming='CharacterEllipsis' MaxHeight='34' LineHeight='16'
                   Foreground='{DynamicResource TextPrimary}'/>
    </StackPanel>
</DataTemplate>";

            string listPanelXaml = @"
<ItemsPanelTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <VirtualizingStackPanel IsVirtualizing='True' VirtualizationMode='Recycling'/>
</ItemsPanelTemplate>";

            string gridPanelXaml = @"
<ItemsPanelTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <WrapPanel Orientation='Horizontal' Margin='10,8'/>
</ItemsPanelTemplate>";

            _listItemTemplate = (DataTemplate)XamlReader.Parse(listTemplateXaml);
            _compactDualItemTemplate = (DataTemplate)XamlReader.Parse(compactDualXaml);
            _gridItemTemplate = (DataTemplate)XamlReader.Parse(gridTemplateXaml);
            _listPanelTemplate = (ItemsPanelTemplate)XamlReader.Parse(listPanelXaml);
            _gridPanelTemplate = (ItemsPanelTemplate)XamlReader.Parse(gridPanelXaml);
        }

        // ============================================================
        // Build Apple HIG + Toss TDS Unified Layout
        // ============================================================
        private void BuildLayout()
        {
            _rootOuterBorder = new Border { BorderThickness = new Thickness(1) };
            _rootOuterBorder.SetResourceReference(Border.BorderBrushProperty, "BorderDefault");
            _rootOuterBorder.SetResourceReference(Border.BackgroundProperty, "BgCanvas");

            Grid rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) }); // Row 0: Titlebar + Multi-Tab Bar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) }); // Row 1: Address Bar + Search
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) }); // Row 2: Windows 11 Command Bar
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Row 3: Split Body
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) }); // Row 4: Status Bar

            rootGrid.Children.Add(BuildTitleTabBar());

            UIElement toolbar = BuildToolbar();
            Grid.SetRow(toolbar, 1);
            rootGrid.Children.Add(toolbar);

            UIElement commandBar = BuildWindowsCommandBar();
            Grid.SetRow(commandBar, 2);
            rootGrid.Children.Add(commandBar);

            Grid bodyGrid = new Grid();
            _sidebarCol = new ColumnDefinition { Width = new GridLength(224) };
            bodyGrid.ColumnDefinitions.Add(_sidebarCol);
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _inspectorCol = new ColumnDefinition { Width = new GridLength(286) };
            bodyGrid.ColumnDefinitions.Add(_inspectorCol);

            _sidebarBorder = BuildSidebar();
            Grid.SetColumn(_sidebarBorder, 0);
            bodyGrid.Children.Add(_sidebarBorder);

            UIElement centerWorkspace = BuildCenterWorkspace();
            Grid.SetColumn(centerWorkspace, 1);
            bodyGrid.Children.Add(centerWorkspace);

            _inspectorBorder = BuildInspectorPane();
            Grid.SetColumn(_inspectorBorder, 2);
            bodyGrid.Children.Add(_inspectorBorder);

            Grid.SetRow(bodyGrid, 3);
            rootGrid.Children.Add(bodyGrid);

            UIElement statusBar = BuildStatusBar();
            Grid.SetRow(statusBar, 4);
            rootGrid.Children.Add(statusBar);

            _toastBorder = BuildToastOverlay();
            Grid.SetRowSpan(_toastBorder, 5);
            rootGrid.Children.Add(_toastBorder);

            _rootOuterBorder.Child = rootGrid;
            this.Content = _rootOuterBorder;
        }

        private UIElement BuildTitleTabBar()
        {
            Border bar = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 0, 8, 0)
            };
            bar.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            bar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 14, 0)
            };
            Image brandLogo = new Image
            {
                Source = IconFactory.CreateBrandLogoImage(),
                Width = 24,
                Height = 24,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(brandLogo, BitmapScalingMode.HighQuality);
            brand.Children.Add(brandLogo);

            TextBlock brandTitle = new TextBlock
            {
                Text = "SwiftFinder",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            brandTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            brand.Children.Add(brandTitle);
            Grid.SetColumn(brand, 0);
            g.Children.Add(brand);

            StackPanel tabRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _tabStripPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            tabRow.Children.Add(_tabStripPanel);

            Button addTabBtn = new Button
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = "새 탭 (Ctrl+T)",
                Content = CreateGlyph("plus", 13, null, 1.8)
            };
            addTabBtn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            WindowChrome.SetIsHitTestVisibleInChrome(addTabBtn, true);
            addTabBtn.Click += delegate
            {
                string target = _activeTab != null ? _activeTab.CurrentPath : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                CreateNewTab(target, true);
            };
            tabRow.Children.Add(addTabBtn);

            Grid.SetColumn(tabRow, 1);
            g.Children.Add(tabRow);

            StackPanel winBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Button minBtn = new Button { ToolTip = "최소화", Content = CreateGlyph("minimize", 12, null, 1.6) };
            minBtn.SetResourceReference(Button.StyleProperty, "WindowChromeButton");
            WindowChrome.SetIsHitTestVisibleInChrome(minBtn, true);
            minBtn.Click += delegate { this.WindowState = WindowState.Minimized; };
            winBtns.Children.Add(minBtn);

            Button maxBtn = new Button { ToolTip = "최대화 / 복원", Content = CreateGlyph("maximize", 11, null, 1.5) };
            maxBtn.SetResourceReference(Button.StyleProperty, "WindowChromeButton");
            WindowChrome.SetIsHitTestVisibleInChrome(maxBtn, true);
            maxBtn.Click += delegate
            {
                this.WindowState = (this.WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
            };
            winBtns.Children.Add(maxBtn);

            Button closeBtn = new Button { ToolTip = "닫기", Content = CreateGlyph("close", 12, null, 1.6) };
            closeBtn.SetResourceReference(Button.StyleProperty, "WindowCloseButton");
            WindowChrome.SetIsHitTestVisibleInChrome(closeBtn, true);
            closeBtn.Click += delegate { this.Close(); };
            winBtns.Children.Add(closeBtn);

            Grid.SetColumn(winBtns, 2);
            g.Children.Add(winBtns);

            bar.Child = g;
            return bar;
        }

        private UIElement BuildToolbar()
        {
            Border toolbar = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 0, 12, 0)
            };
            toolbar.SetResourceReference(Border.BackgroundProperty, "BgToolbar");
            toolbar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftNav = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };

            Button sidebarBtn = CreateToolbarBtn("sidebar", "사이드바 토글 (Ctrl+B)");
            sidebarBtn.Click += delegate
            {
                _settings.ShowSidebar = !_settings.ShowSidebar;
                ApplyPanelVisibility();
            };
            leftNav.Children.Add(sidebarBtn);

            leftNav.Children.Add(CreateVerticalDivider());

            _backBtn = CreateToolbarBtn("back", "뒤로 (Alt+←)");
            _backBtn.Click += delegate { GoBack(); };
            leftNav.Children.Add(_backBtn);

            _forwardBtn = CreateToolbarBtn("forward", "앞으로 (Alt+→)");
            _forwardBtn.Click += delegate { GoForward(); };
            leftNav.Children.Add(_forwardBtn);

            _upBtn = CreateToolbarBtn("up", "상위 폴더 (Alt+↑)");
            _upBtn.Click += delegate { GoUp(); };
            leftNav.Children.Add(_upBtn);

            Button refreshBtn = CreateToolbarBtn("refresh", "새로 고침 (F5)");
            refreshBtn.Click += delegate { ReloadCurrentDirectory(true); };
            leftNav.Children.Add(refreshBtn);

            Grid.SetColumn(leftNav, 0);
            g.Children.Add(leftNav);

            // Breadcrumb & Direct Path Input
            _breadcrumbContainer = new Border
            {
                Height = 34,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 0, 8, 0),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.IBeam
            };
            _breadcrumbContainer.SetResourceReference(Border.BackgroundProperty, "BgInput");
            _breadcrumbContainer.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            _breadcrumbContainer.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource == _breadcrumbContainer || e.OriginalSource is ScrollViewer || e.OriginalSource == _breadcrumbPanel)
                {
                    EnterPathEditMode();
                }
            };

            Grid pathGrid = new Grid();
            ScrollViewer crumbScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalAlignment = VerticalAlignment.Center
            };
            _breadcrumbPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            crumbScroll.Content = _breadcrumbPanel;
            pathGrid.Children.Add(crumbScroll);

            _pathInputBox = new TextBox
            {
                Visibility = Visibility.Collapsed,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 13,
                Padding = new Thickness(4, 0, 4, 0)
            };
            _pathInputBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _pathInputBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBlue");
            _pathInputBox.SetResourceReference(TextBox.FontFamilyProperty, "MonoFontFamily");
            _pathInputBox.KeyDown += OnPathInputKeyDown;
            _pathInputBox.LostFocus += delegate { ExitPathEditMode(); };
            pathGrid.Children.Add(_pathInputBox);

            _breadcrumbContainer.Child = pathGrid;
            Grid.SetColumn(_breadcrumbContainer, 1);
            g.Children.Add(_breadcrumbContainer);

            // Right Controls
            StackPanel rightTools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Search Pill
            Border searchPill = new Border
            {
                Width = 216,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 6, 0),
                Margin = new Thickness(0, 0, 8, 0)
            };
            searchPill.SetResourceReference(Border.BackgroundProperty, "BgInput");
            searchPill.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement searchIcon = CreateGlyph("search", 14, null, 1.7);
            ((System.Windows.Shapes.Path)searchIcon).SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "TextTertiary");
            ((FrameworkElement)searchIcon).Margin = new Thickness(0, 0, 7, 0);
            ((FrameworkElement)searchIcon).VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(searchIcon, 0);
            sg.Children.Add(searchIcon);

            Grid inputOverlay = new Grid();
            _searchPlaceholder = new TextBlock
            {
                Text = "빠른 검색 (Ctrl+F)",
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _searchPlaceholder.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            inputOverlay.Children.Add(_searchPlaceholder);

            _searchBox = new TextBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 12.5
            };
            _searchBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _searchBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBlue");
            _searchBox.TextChanged += OnSearchTextChanged;
            _searchBox.KeyDown += OnSearchBoxKeyDown;
            inputOverlay.Children.Add(_searchBox);

            Grid.SetColumn(inputOverlay, 1);
            sg.Children.Add(inputOverlay);

            _deepSearchPillBtn = new Button
            {
                Content = "하위",
                Visibility = Visibility.Collapsed,
                Height = 22,
                Padding = new Thickness(7, 0, 7, 0),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(4, 0, 2, 0),
                ToolTip = "하위 폴더 전체 검색 (Enter)"
            };
            _deepSearchPillBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            _deepSearchPillBtn.Click += delegate { TriggerDeepSearch(); };
            Grid.SetColumn(_deepSearchPillBtn, 2);
            sg.Children.Add(_deepSearchPillBtn);

            _clearSearchBtn = new Button
            {
                Width = 22,
                Height = 22,
                Visibility = Visibility.Collapsed,
                ToolTip = "검색 지우기 (Esc)",
                Content = CreateGlyph("close", 10, null, 1.8)
            };
            _clearSearchBtn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            _clearSearchBtn.Click += delegate { ClearSearch(); };
            Grid.SetColumn(_clearSearchBtn, 3);
            sg.Children.Add(_clearSearchBtn);

            searchPill.Child = sg;
            rightTools.Children.Add(searchPill);

            // Segmented List/Grid Control
            Border segTrack = new Border
            {
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 6, 0)
            };
            segTrack.SetResourceReference(Border.BackgroundProperty, "BgPill");

            StackPanel segPanel = new StackPanel { Orientation = Orientation.Horizontal };
            _listModeBtn = CreateSegmentBtn("list", "목록 보기");
            _listModeBtn.Click += delegate { SwitchViewMode(ViewMode.List); };
            segPanel.Children.Add(_listModeBtn);

            _gridModeBtn = CreateSegmentBtn("grid", "격자 보기");
            _gridModeBtn.Click += delegate { SwitchViewMode(ViewMode.Grid); };
            segPanel.Children.Add(_gridModeBtn);

            segTrack.Child = segPanel;
            rightTools.Children.Add(segTrack);

            // Lightning PC-Wide Search (Ctrl+Space)
            Button boltBtn = CreateToolbarBtn("bolt", "번개 검색 — 전체 PC 즉시 검색 (Ctrl+Space)");
            boltBtn.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
            boltBtn.Click += delegate { OpenLightningSearch(); };
            rightTools.Children.Add(boltBtn);

            // Storage Analytics Dashboard (Ctrl+Shift+A)
            Button chartBtn = CreateToolbarBtn("chart", "저장 공간 · 폴더 통계 분석 (Ctrl+Shift+A)");
            chartBtn.Click += delegate { OpenAnalyticsDashboard(); };
            rightTools.Children.Add(chartBtn);

            // Smart File Organizer & Duplicate Cleaner (Ctrl+Shift+O)
            Button orgBtn = CreateToolbarBtn("sparkle", "스마트 파일 정리 · 중복 제거 (Ctrl+Shift+O)");
            orgBtn.Click += delegate { OpenSmartOrganizer(); };
            rightTools.Children.Add(orgBtn);

            rightTools.Children.Add(CreateVerticalDivider());

            // Command Palette (Ctrl+K)
            Button cmdBtn = CreateToolbarBtn("command", "커맨드 팔레트 (Ctrl+K)");
            cmdBtn.Click += delegate { OpenCommandPalette(); };
            rightTools.Children.Add(cmdBtn);

            // Dual Pane Split View (Ctrl+Shift+D)
            _dualPaneBtn = CreateToolbarBtn("split", "듀얼 페인 분할 보기 (Ctrl+Shift+D)");
            _dualPaneBtn.Click += delegate { ToggleDualPane(); };
            rightTools.Children.Add(_dualPaneBtn);

            // New Folder
            Button newFolderBtn = CreateToolbarBtn("newfolder", "새 폴더 (Ctrl+Shift+N)");
            newFolderBtn.Click += delegate { PromptNewFolder(); };
            rightTools.Children.Add(newFolderBtn);

            // Preview Pane Toggle
            _previewToggleBtn = CreateToolbarBtn("preview", "미리보기 패널 (Space)");
            _previewToggleBtn.Click += delegate
            {
                _settings.ShowPreviewPane = !_settings.ShowPreviewPane;
                ApplyPanelVisibility();
                UpdateInspector();
            };
            rightTools.Children.Add(_previewToggleBtn);

            // Light / Dark Mode Toggle
            _themeBtn = CreateToolbarBtn(_settings.IsDarkMode ? "sun" : "moon", "다크 / 라이트 테마 전환");
            _themeBtn.Click += delegate { ToggleTheme(); };
            rightTools.Children.Add(_themeBtn);

            Grid.SetColumn(rightTools, 2);
            g.Children.Add(rightTools);

            toolbar.Child = g;
            return toolbar;
        }

        private UIElement BuildWindowsCommandBar()
        {
            Border bar = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 0, 12, 0)
            };
            bar.SetResourceReference(Border.BackgroundProperty, "BgCanvas");
            bar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftCmds = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // Windows 11 style "+ 새 폴더" primary pill
            Button newBtn = CreateCommandPillBtn("newfolder", "새 폴더", "새 폴더 만들기 (Ctrl+Shift+N)", true);
            newBtn.Click += delegate { PromptNewFolder(); };
            leftCmds.Children.Add(newBtn);

            leftCmds.Children.Add(CreateVerticalDivider());

            _cmdCutBtn = CreateCommandIconOnlyBtn("cut", "잘라내기 (Ctrl+X)");
            _cmdCutBtn.Click += delegate { CopyOrCutSelected(true); };
            leftCmds.Children.Add(_cmdCutBtn);

            _cmdCopyBtn = CreateCommandIconOnlyBtn("copy", "복사 (Ctrl+C)");
            _cmdCopyBtn.Click += delegate { CopyOrCutSelected(false); };
            leftCmds.Children.Add(_cmdCopyBtn);

            _cmdPasteBtn = CreateCommandIconOnlyBtn("paste", "붙여넣기 (Ctrl+V)");
            _cmdPasteBtn.Click += delegate { PasteIntoCurrent(); };
            leftCmds.Children.Add(_cmdPasteBtn);

            _cmdRenameBtn = CreateCommandIconOnlyBtn("rename", "이름 바꾸기 / 일괄 변경 (F2)");
            _cmdRenameBtn.Click += delegate { PromptRenameSelected(); };
            leftCmds.Children.Add(_cmdRenameBtn);

            _cmdDeleteBtn = CreateCommandIconOnlyBtn("trash", "삭제 (Del)");
            _cmdDeleteBtn.Click += delegate { DeleteSelected(false); };
            leftCmds.Children.Add(_cmdDeleteBtn);

            leftCmds.Children.Add(CreateVerticalDivider());

            Button boltCmd = CreateCommandPillBtn("bolt", "번개 검색", "전체 PC 번개 검색 (Ctrl+Space)", false);
            boltCmd.Click += delegate { OpenLightningSearch(); };
            leftCmds.Children.Add(boltCmd);

            Button chartCmd = CreateCommandPillBtn("chart", "통계 분석", "저장 공간 · 폴더 통계 (Ctrl+Shift+A)", false);
            chartCmd.Click += delegate { OpenAnalyticsDashboard(); };
            leftCmds.Children.Add(chartCmd);

            Button orgCmd = CreateCommandPillBtn("sparkle", "스마트 정리", "자동 정리 · 중복 제거 (Ctrl+Shift+O)", false);
            orgCmd.Click += delegate { OpenSmartOrganizer(); };
            leftCmds.Children.Add(orgCmd);

            Grid.SetColumn(leftCmds, 0);
            g.Children.Add(leftCmds);

            StackPanel rightQuick = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button sortNameBtn = CreateCommandPillBtn("sort", "정렬", "이름 / 수정일 / 크기 순환 정렬", false);
            sortNameBtn.Click += delegate
            {
                if (_sortField == SortField.Name) SortBy(SortField.Modified);
                else if (_sortField == SortField.Modified) SortBy(SortField.Size);
                else SortBy(SortField.Name);
            };
            rightQuick.Children.Add(sortNameBtn);

            Grid.SetColumn(rightQuick, 1);
            g.Children.Add(rightQuick);

            bar.Child = g;
            return bar;
        }

        private Button CreateCommandPillBtn(string iconKey, string label, string tooltip, bool accent)
        {
            Button btn = new Button
            {
                Height = 28,
                Padding = new Thickness(9, 0, 10, 0),
                Margin = new Thickness(0, 0, 4, 0),
                ToolTip = tooltip,
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Button.StyleProperty, accent ? "TossSecondaryButton" : "BreadcrumbButton");

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            UIElement glyph = CreateGlyph(iconKey, 13.5, null, 1.65);
            if (accent) ((System.Windows.Shapes.Path)glyph).SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "AccentBlue");
            ((FrameworkElement)glyph).Margin = new Thickness(0, 0, 6, 0);
            ((FrameworkElement)glyph).VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(glyph);

            TextBlock tb = new TextBlock { Text = label, FontSize = 12, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            tb.SetResourceReference(TextBlock.ForegroundProperty, accent ? "TextPrimary" : "TextSecondary");
            sp.Children.Add(tb);

            btn.Content = sp;
            return btn;
        }

        private Button CreateCommandIconOnlyBtn(string iconKey, string tooltip)
        {
            Button btn = new Button
            {
                Width = 30,
                Height = 28,
                Margin = new Thickness(1, 0, 1, 0),
                ToolTip = tooltip,
                Content = CreateGlyph(iconKey, 14, null, 1.6)
            };
            btn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            return btn;
        }

        private void UpdateCommandBarStates()
        {
            if (_cmdCopyBtn == null) return;
            bool hasSel = (_fileListBox != null && _fileListBox.SelectedItems.Count > 0);
            bool isThisPc = (_activeTab != null && _activeTab.CurrentPath == THIS_PC_PATH);
            _cmdCutBtn.IsEnabled = hasSel && !isThisPc;
            _cmdCopyBtn.IsEnabled = hasSel && !isThisPc;
            _cmdRenameBtn.IsEnabled = hasSel && !isThisPc;
            _cmdDeleteBtn.IsEnabled = hasSel && !isThisPc;
            _cmdPasteBtn.IsEnabled = !isThisPc;
        }

        private Border BuildSidebar()
        {
            Border sb = new Border
            {
                BorderThickness = new Thickness(0, 0, 1, 0)
            };
            sb.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            sb.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(10, 10, 10, 10)
            };

            StackPanel stack = new StackPanel();

            // Windows 11 "내 PC" (This PC) Home button at very top
            _thisPcSidebarBtn = CreateSidebarLocationButton(new SidebarLocation { Label = "내 PC", Path = THIS_PC_PATH, IconKey = "pc" });
            _thisPcSidebarBtn.Margin = new Thickness(0, 0, 0, 8);
            stack.Children.Add(_thisPcSidebarBtn);

            stack.Children.Add(CreateSidebarSectionHeader("즐겨찾기"));
            _sidebarFavoritesPanel = new StackPanel { Margin = new Thickness(0, 2, 0, 10) };
            stack.Children.Add(_sidebarFavoritesPanel);

            // Apple Finder Color Tags Row
            stack.Children.Add(CreateSidebarSectionHeader("태그"));
            _sidebarTagsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(10, 4, 6, 12)
            };
            foreach (string tagKey in TagPalette.Keys)
            {
                string key = tagKey;
                Button dotBtn = new Button
                {
                    Width = 26,
                    Height = 26,
                    Margin = new Thickness(0, 0, 6, 0),
                    ToolTip = TagPalette.GetLabel(key) + " 태그 항목 모아보기",
                    Cursor = Cursors.Hand
                };
                dotBtn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
                dotBtn.Content = new Ellipse
                {
                    Width = 11,
                    Height = 11,
                    Fill = TagPalette.GetBrush(key)
                };
                dotBtn.Click += delegate { OpenTagFilterView(key); };
                _sidebarTagsPanel.Children.Add(dotBtn);
            }
            stack.Children.Add(_sidebarTagsPanel);

            _sidebarDevicesHeader = CreateSidebarSectionHeader("연결된 기기");
            _sidebarDevicesHeader.Visibility = Visibility.Collapsed;
            stack.Children.Add(_sidebarDevicesHeader);
            _sidebarDevicesPanel = new StackPanel { Margin = new Thickness(0, 2, 0, 10), Visibility = Visibility.Collapsed };
            stack.Children.Add(_sidebarDevicesPanel);

            stack.Children.Add(CreateSidebarSectionHeader("저장 공간"));
            _sidebarDrivesPanel = new StackPanel { Margin = new Thickness(0, 2, 0, 10) };
            stack.Children.Add(_sidebarDrivesPanel);

            stack.Children.Add(CreateSidebarSectionHeader("빠른 도구"));
            Button boltSideBtn = CreateSimpleSidebarAction("번개 검색 (전체 PC)", "bolt");
            boltSideBtn.Click += delegate { OpenLightningSearch(); };
            stack.Children.Add(boltSideBtn);

            Button chartSideBtn = CreateSimpleSidebarAction("용량 · 통계 분석", "chart");
            chartSideBtn.Click += delegate { OpenAnalyticsDashboard(); };
            stack.Children.Add(chartSideBtn);

            Button orgSideBtn = CreateSimpleSidebarAction("스마트 정리 · 중복 제거", "sparkle");
            orgSideBtn.Click += delegate { OpenSmartOrganizer(); };
            stack.Children.Add(orgSideBtn);

            Button recycleBtn = CreateSimpleSidebarAction("휴지통 열기", "trash");
            recycleBtn.Click += delegate
            {
                try { Process.Start("explorer.exe", "shell:RecycleBinFolder"); } catch { }
            };
            stack.Children.Add(recycleBtn);

            Button terminalBtn = CreateSimpleSidebarAction("현재 위치 터미널", "terminal");
            terminalBtn.Click += delegate { OpenTerminalAtCurrent(); };
            stack.Children.Add(terminalBtn);

            Button shortcutSelfBtn = CreateSimpleSidebarAction("바탕화면에 바로가기 만들기", "desktop");
            shortcutSelfBtn.Click += delegate { CreateSelfDesktopShortcut(); };
            stack.Children.Add(shortcutSelfBtn);

            sv.Content = stack;
            sb.Child = sv;
            return sb;
        }

        private UIElement BuildCenterWorkspace()
        {
            Grid workspace = new Grid();
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _secondaryPaneCol = new ColumnDefinition { Width = new GridLength(0) };
            workspace.ColumnDefinitions.Add(_secondaryPaneCol);

            // Primary Left Pane
            UIElement primaryPane = BuildPrimaryPane();
            Grid.SetColumn(primaryPane, 0);
            workspace.Children.Add(primaryPane);

            // Secondary Right Pane (Dual-Pane Split View)
            _secondaryPaneBorder = BuildSecondaryPane();
            Grid.SetColumn(_secondaryPaneBorder, 1);
            workspace.Children.Add(_secondaryPaneBorder);

            return workspace;
        }

        private UIElement BuildPrimaryPane()
        {
            Grid center = new Grid();
            center.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2) }); // Active pane indicator
            center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Filter chip bar
            center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Column header
            center.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // File list

            _primaryAccentTopBar = new Border { Height = 2, Background = Brushes.Transparent };
            Grid.SetRow(_primaryAccentTopBar, 0);
            center.Children.Add(_primaryAccentTopBar);

            // Toss Quick Category Filter Pill Bar
            Border filterBar = new Border
            {
                Height = 36,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 0, 14, 0)
            };
            filterBar.SetResourceReference(Border.BackgroundProperty, "BgCanvas");
            filterBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _filterChipPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            AddFilterChip(CategoryFilter.All, "전체");
            AddFilterChip(CategoryFilter.Folder, "폴더");
            AddFilterChip(CategoryFilter.Image, "이미지");
            AddFilterChip(CategoryFilter.Document, "문서");
            AddFilterChip(CategoryFilter.Code, "코드");
            AddFilterChip(CategoryFilter.Media, "미디어");
            AddFilterChip(CategoryFilter.Archive, "압축");
            Grid.SetColumn(_filterChipPanel, 0);
            fg.Children.Add(_filterChipPanel);

            // Active Tag View Banner
            _activeTagBanner = new Border
            {
                Visibility = Visibility.Collapsed,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 3, 8, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            _activeTagBanner.SetResourceReference(Border.BackgroundProperty, "AccentBlueSoft");
            StackPanel tagSp = new StackPanel { Orientation = Orientation.Horizontal };
            _activeTagBannerText = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            _activeTagBannerText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
            tagSp.Children.Add(_activeTagBannerText);

            Button exitTagBtn = new Button
            {
                Width = 18,
                Height = 18,
                Content = CreateGlyph("close", 9, null, 1.8),
                ToolTip = "태그 보기 닫기"
            };
            exitTagBtn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            exitTagBtn.Click += delegate { ExitTagFilterView(); };
            tagSp.Children.Add(exitTagBtn);
            _activeTagBanner.Child = tagSp;
            Grid.SetColumn(_activeTagBanner, 1);
            fg.Children.Add(_activeTagBanner);

            filterBar.Child = fg;
            Grid.SetRow(filterBar, 1);
            center.Children.Add(filterBar);

            // Column Header Bar
            _columnHeaderBorder = new Border
            {
                Height = 32,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 0, 20, 0)
            };
            _columnHeaderBorder.SetResourceReference(Border.BackgroundProperty, "BgCanvas");
            _columnHeaderBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid hdrGrid = new Grid();
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(142) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });

            UIElement nameHdr = CreateColumnHeaderButton("이름", SortField.Name, HorizontalAlignment.Left, out _hdrNameSort);
            Grid.SetColumn(nameHdr, 1);
            hdrGrid.Children.Add(nameHdr);

            UIElement dateHdr = CreateColumnHeaderButton("수정한 날짜", SortField.Modified, HorizontalAlignment.Left, out _hdrDateSort);
            Grid.SetColumn(dateHdr, 2);
            hdrGrid.Children.Add(dateHdr);

            UIElement typeHdr = CreateColumnHeaderButton("종류", SortField.Type, HorizontalAlignment.Left, out _hdrTypeSort);
            Grid.SetColumn(typeHdr, 3);
            hdrGrid.Children.Add(typeHdr);

            UIElement sizeHdr = CreateColumnHeaderButton("크기", SortField.Size, HorizontalAlignment.Right, out _hdrSizeSort);
            Grid.SetColumn(sizeHdr, 4);
            hdrGrid.Children.Add(sizeHdr);

            _columnHeaderBorder.Child = hdrGrid;
            Grid.SetRow(_columnHeaderBorder, 2);
            center.Children.Add(_columnHeaderBorder);

            // File ListBox
            _fileListBox = new ListBox
            {
                ItemsSource = _visibleItems,
                SelectionMode = SelectionMode.Extended,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(0, 6, 0, 10),
                AllowDrop = true
            };
            VirtualizingStackPanel.SetIsVirtualizing(_fileListBox, true);
            VirtualizingStackPanel.SetVirtualizationMode(_fileListBox, VirtualizationMode.Recycling);
            ScrollViewer.SetHorizontalScrollBarVisibility(_fileListBox, ScrollBarVisibility.Disabled);

            _fileListBox.GotFocus += delegate { SetActivePane(false); };
            _fileListBox.SelectionChanged += delegate
            {
                UpdateStatusBarSelection();
                UpdateInspector();
            };
            _fileListBox.MouseDoubleClick += OnFileListDoubleClick;
            _fileListBox.PreviewMouseDown += OnFileListPreviewMouseDown;
            _fileListBox.PreviewMouseMove += OnFileListPreviewMouseMove;
            _fileListBox.PreviewMouseUp += delegate { _isDraggingSelection = false; };
            _fileListBox.DragOver += OnFileListDragOver;
            _fileListBox.Drop += OnFileListDrop;
            _fileListBox.ContextMenuOpening += OnFileContextMenuOpening;
            _fileListBox.ContextMenu = new ContextMenu();

            Grid.SetRow(_fileListBox, 3);
            center.Children.Add(_fileListBox);

            // Empty State Overlay
            _emptyStateOverlay = new Border { Visibility = Visibility.Collapsed, Background = Brushes.Transparent };
            StackPanel emptyStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Border emptyCircle = new Border
            {
                Width = 56,
                Height = 56,
                CornerRadius = new CornerRadius(28),
                Margin = new Thickness(0, 0, 0, 14),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            emptyCircle.SetResourceReference(Border.BackgroundProperty, "BgCardSubtle");
            UIElement emptyGlyph = CreateGlyph("folder", 24, null, 1.6);
            ((System.Windows.Shapes.Path)emptyGlyph).SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "TextTertiary");
            emptyCircle.Child = emptyGlyph;
            emptyStack.Children.Add(emptyCircle);

            _emptyTitleText = new TextBlock
            {
                Text = "폴더가 비어 있어요",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6)
            };
            _emptyTitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            emptyStack.Children.Add(_emptyTitleText);

            _emptySubText = new TextBlock
            {
                Text = "새 폴더를 만들거나 파일을 끌어다 놓아 보세요.",
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            };
            _emptySubText.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            emptyStack.Children.Add(_emptySubText);

            _emptyActionBtn = new Button
            {
                Content = "새 폴더 만들기",
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(16, 9, 16, 9)
            };
            _emptyActionBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            _emptyActionBtn.Click += delegate
            {
                if (_activeTab != null && PortableDeviceService.IsMtpPath(_activeTab.CurrentPath)) ReloadCurrentDirectory(true);
                else if (!string.IsNullOrWhiteSpace(_searchBox.Text)) TriggerDeepSearch();
                else if (_categoryFilter != CategoryFilter.All) SetCategoryFilter(CategoryFilter.All);
                else PromptNewFolder();
            };
            emptyStack.Children.Add(_emptyActionBtn);

            _emptyStateOverlay.Child = emptyStack;
            Grid.SetRow(_emptyStateOverlay, 3);
            center.Children.Add(_emptyStateOverlay);

            // Windows 11 "내 PC" (This PC) Dashboard View
            _thisPcOverlay = new ScrollViewer
            {
                Visibility = Visibility.Collapsed,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(22, 18, 22, 22)
            };
            _thisPcOverlay.SetResourceReference(ScrollViewer.BackgroundProperty, "BgCanvas");
            _thisPcContent = new StackPanel();
            _thisPcOverlay.Content = _thisPcContent;
            Grid.SetRow(_thisPcOverlay, 1);
            Grid.SetRowSpan(_thisPcOverlay, 3);
            center.Children.Add(_thisPcOverlay);

            return center;
        }

        private void RenderThisPcView()
        {
            _thisPcContent.Children.Clear();

            // 1. Drives Section (Windows 11 Drive Cards)
            TextBlock drvHdr = new TextBlock { Text = "장치 및 드라이브", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(2, 0, 0, 12) };
            drvHdr.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _thisPcContent.Children.Add(drvHdr);

            WrapPanel drvWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 22) };
            foreach (SidebarLocation drv in FileService.GetDriveLocations())
            {
                SidebarLocation localDrv = drv;
                Button card = new Button
                {
                    Width = 248,
                    Height = 84,
                    Margin = new Thickness(0, 0, 12, 12),
                    Padding = new Thickness(14, 12, 14, 12),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                card.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");

                Grid cg = new Grid();
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border icBox = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                icBox.SetResourceReference(Border.BackgroundProperty, "AccentBlueSoft");
                UIElement dGlyph = CreateGlyph("drive", 16, null, 1.7);
                ((System.Windows.Shapes.Path)dGlyph).SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "AccentBlue");
                icBox.Child = dGlyph;
                Grid.SetColumn(icBox, 0);
                cg.Children.Add(icBox);

                StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                TextBlock title = new TextBlock { Text = localDrv.Label, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
                title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                info.Children.Add(title);

                Border trk = new Border { Height = 6, CornerRadius = new CornerRadius(3), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 5) };
                trk.SetResourceReference(Border.BackgroundProperty, "DriveBarTrack");
                Grid bg = new Grid();
                double pct = Math.Max(0.03, Math.Min(1.0, localDrv.UsedRatio));
                bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
                bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1.0 - pct), GridUnitType.Star) });
                Border fill = new Border { CornerRadius = new CornerRadius(3) };
                fill.SetResourceReference(Border.BackgroundProperty, localDrv.UsedRatio > 0.90 ? "AccentDanger" : (localDrv.UsedRatio > 0.80 ? "AccentWarning" : "AccentBlue"));
                Grid.SetColumn(fill, 0);
                bg.Children.Add(fill);
                trk.Child = bg;
                info.Children.Add(trk);

                TextBlock sub = new TextBlock { Text = localDrv.Subtitle, FontSize = 11 };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
                info.Children.Add(sub);
                Grid.SetColumn(info, 1);
                cg.Children.Add(info);

                card.Content = cg;
                card.Click += delegate { NavigateTo(localDrv.Path); };
                drvWrap.Children.Add(card);
            }

            // Connected USB Phones right alongside Drives (Windows Explorer This PC style!)
            foreach (PortableDeviceInfo dev in _connectedDevices)
            {
                PortableDeviceInfo localDev = dev;
                Button dCard = new Button
                {
                    Width = 248,
                    Height = 84,
                    Margin = new Thickness(0, 0, 12, 12),
                    Padding = new Thickness(14, 12, 14, 12),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand
                };
                dCard.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");

                Grid cg = new Grid();
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border icBox = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
                icBox.SetResourceReference(Border.BackgroundProperty, "AccentBlueSoft");
                UIElement pGlyph = CreateGlyph("phone", 16, null, 1.7);
                ((System.Windows.Shapes.Path)pGlyph).SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "AccentSuccess");
                icBox.Child = pGlyph;
                Grid.SetColumn(icBox, 0);
                cg.Children.Add(icBox);

                StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                TextBlock title = new TextBlock { Text = localDev.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
                title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                info.Children.Add(title);

                TextBlock sub = new TextBlock { Text = localDev.TypeLabel + " · USB 연결됨", FontSize = 11.5 };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "AccentSuccess");
                info.Children.Add(sub);
                Grid.SetColumn(info, 1);
                cg.Children.Add(info);

                dCard.Content = cg;
                dCard.Click += delegate { NavigateTo(localDev.ShellPath); };
                drvWrap.Children.Add(dCard);
            }
            _thisPcContent.Children.Add(drvWrap);

            // 2. Quick Access Folders Section
            TextBlock favHdr = new TextBlock { Text = "자주 쓰는 폴더", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(2, 0, 0, 12) };
            favHdr.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _thisPcContent.Children.Add(favHdr);

            WrapPanel favWrap = new WrapPanel();
            foreach (SidebarLocation fav in FileService.GetFavoriteLocations(_settings.PinnedFolders))
            {
                SidebarLocation localFav = fav;
                Button fCard = new Button
                {
                    Width = 172,
                    Height = 56,
                    Margin = new Thickness(0, 0, 10, 10),
                    Padding = new Thickness(12, 8, 12, 8),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Cursor = Cursors.Hand
                };
                fCard.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");

                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new Image { Source = IconFactory.GetCategoryIcon(FileCategory.Folder), Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0) });
                TextBlock fl = new TextBlock { Text = localFav.Label, FontSize = 13, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                fl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                sp.Children.Add(fl);
                fCard.Content = sp;
                fCard.Click += delegate { NavigateTo(localFav.Path); };
                favWrap.Children.Add(fCard);
            }
            _thisPcContent.Children.Add(favWrap);
        }

        private Border BuildSecondaryPane()
        {
            Border pane = new Border
            {
                BorderThickness = new Thickness(1, 0, 0, 0),
                Visibility = Visibility.Collapsed
            };
            pane.SetResourceReference(Border.BackgroundProperty, "BgCanvas");
            pane.SetResourceReference(Border.BorderBrushProperty, "BorderDefault");

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _secondaryAccentTopBar = new Border { Height = 2, Background = Brushes.Transparent };
            Grid.SetRow(_secondaryAccentTopBar, 0);
            g.Children.Add(_secondaryAccentTopBar);

            // Secondary Header Bar
            Border hdr = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(8, 0, 8, 0)
            };
            hdr.SetResourceReference(Border.BackgroundProperty, "BgToolbar");
            hdr.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid hg = new Grid();
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel navBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button secBack = CreateToolbarBtn("back", "보조 창 뒤로");
            secBack.Width = 26; secBack.Height = 26;
            secBack.Click += delegate
            {
                if (_secondaryBackStack.Count > 0) LoadSecondaryDirectory(_secondaryBackStack.Pop(), false);
            };
            navBtns.Children.Add(secBack);

            Button secUp = CreateToolbarBtn("up", "보조 창 상위 폴더");
            secUp.Width = 26; secUp.Height = 26;
            secUp.Click += delegate
            {
                if (PortableDeviceService.IsMtpPath(_secondaryPath))
                {
                    string mp = PortableDeviceService.GetParentPath(_secondaryPath);
                    if (!string.IsNullOrEmpty(mp)) LoadSecondaryDirectory(mp, true);
                }
                else
                {
                    DirectoryInfo p = Directory.GetParent((_secondaryPath ?? "").TrimEnd('\\'));
                    if (p != null) LoadSecondaryDirectory(p.FullName, true);
                }
            };
            navBtns.Children.Add(secUp);
            Grid.SetColumn(navBtns, 0);
            hg.Children.Add(navBtns);

            _secondaryPathTitle = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(6, 0, 6, 0)
            };
            _secondaryPathTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            Grid.SetColumn(_secondaryPathTitle, 1);
            hg.Children.Add(_secondaryPathTitle);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button transferBtn = new Button
            {
                Content = "⇄ 복사 (F6)",
                Height = 24,
                Padding = new Thickness(8, 0, 8, 0),
                FontSize = 11,
                Margin = new Thickness(0, 0, 4, 0),
                ToolTip = "선택한 항목을 반대쪽 창으로 복사 (F6)"
            };
            transferBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            transferBtn.Click += delegate { TransferBetweenPanes(false); };
            rightBtns.Children.Add(transferBtn);

            Button closeSec = CreateToolbarBtn("close", "분할 보기 닫기");
            closeSec.Width = 24; closeSec.Height = 24;
            closeSec.Click += delegate { ToggleDualPane(); };
            rightBtns.Children.Add(closeSec);

            Grid.SetColumn(rightBtns, 2);
            hg.Children.Add(rightBtns);

            hdr.Child = hg;
            Grid.SetRow(hdr, 1);
            g.Children.Add(hdr);

            // Secondary Virtualized ListBox
            _secondaryListBox = new ListBox
            {
                ItemsSource = _secondaryItems,
                ItemTemplate = _compactDualItemTemplate,
                ItemsPanel = _listPanelTemplate,
                SelectionMode = SelectionMode.Extended,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(0, 6, 0, 10),
                AllowDrop = true
            };
            _secondaryListBox.SetResourceReference(ListBox.ItemContainerStyleProperty, "FileListItemStyle");
            VirtualizingStackPanel.SetIsVirtualizing(_secondaryListBox, true);
            VirtualizingStackPanel.SetVirtualizationMode(_secondaryListBox, VirtualizationMode.Recycling);
            ScrollViewer.SetHorizontalScrollBarVisibility(_secondaryListBox, ScrollBarVisibility.Disabled);

            _secondaryListBox.GotFocus += delegate { SetActivePane(true); };
            _secondaryListBox.PreviewMouseDown += delegate(object s, MouseButtonEventArgs e)
            {
                SetActivePane(true);
                if (e.ChangedButton == MouseButton.Left)
                {
                    _dragStartPoint = e.GetPosition(_secondaryListBox);
                    _isDraggingSelection = (FindFileItemUnderPoint(e.OriginalSource as DependencyObject) != null);
                }
            };
            _secondaryListBox.PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!_isDraggingSelection || e.LeftButton != MouseButtonState.Pressed) return;
                Point pos = e.GetPosition(_secondaryListBox);
                if (Math.Abs(pos.X - _dragStartPoint.X) > 10 || Math.Abs(pos.Y - _dragStartPoint.Y) > 10)
                {
                    _isDraggingSelection = false;
                    List<FileItem> sel = GetSecondarySelectedItems();
                    if (sel.Count == 0) return;
                    string[] paths = sel.Select(delegate(FileItem x) { return x.FullPath; }).ToArray();
                    DragDrop.DoDragDrop(_secondaryListBox, new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy | DragDropEffects.Move);
                }
            };
            _secondaryListBox.MouseDoubleClick += delegate(object s, MouseButtonEventArgs e)
            {
                FileItem clicked = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
                if (clicked != null)
                {
                    if (clicked.IsDirectory) LoadSecondaryDirectory(clicked.FullPath, true);
                    else LaunchFile(clicked.FullPath);
                }
            };
            _secondaryListBox.DragOver += OnFileListDragOver;
            _secondaryListBox.Drop += OnSecondaryListDrop;

            Grid.SetRow(_secondaryListBox, 2);
            g.Children.Add(_secondaryListBox);

            pane.Child = g;
            return pane;
        }

        private void AddFilterChip(CategoryFilter filter, string label)
        {
            Button btn = new Button
            {
                Content = label,
                FontSize = 12,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
            btn.Click += delegate { SetCategoryFilter(filter); };
            _filterButtons[filter] = btn;
            _filterChipPanel.Children.Add(btn);
        }

        private void SetCategoryFilter(CategoryFilter filter)
        {
            _categoryFilter = filter;
            UpdateFilterChipVisuals();
            ApplyFilterToVisibleItems();
            LoadVisibleThumbnailsAsync();
        }

        private void UpdateFilterChipVisuals()
        {
            foreach (KeyValuePair<CategoryFilter, Button> kv in _filterButtons)
            {
                if (kv.Key == _categoryFilter)
                {
                    kv.Value.SetResourceReference(Button.BackgroundProperty, "BgSelected");
                    kv.Value.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
                    kv.Value.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    kv.Value.Background = Brushes.Transparent;
                    kv.Value.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
                    kv.Value.FontWeight = FontWeights.Normal;
                }
            }
        }

        // ============================================================
        // Dual Pane Logic
        // ============================================================
        private void ToggleDualPane()
        {
            _settings.DualPaneEnabled = !_settings.DualPaneEnabled;
            ApplyDualPaneVisibility();
            ShowToast(_settings.DualPaneEnabled ? "듀얼 페인 분할 보기를 켰어요" : "단일 보기로 전환했어요");
        }

        private void ApplyDualPaneVisibility()
        {
            if (_settings.DualPaneEnabled)
            {
                _secondaryPaneCol.Width = new GridLength(1, GridUnitType.Star);
                _secondaryPaneBorder.Visibility = Visibility.Visible;
                _dualPaneBtn.SetResourceReference(Button.BackgroundProperty, "BgSelected");
                _dualPaneBtn.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
                LoadSecondaryDirectory(_secondaryPath, false);
                SetActivePane(false);
            }
            else
            {
                _secondaryPaneCol.Width = new GridLength(0);
                _secondaryPaneBorder.Visibility = Visibility.Collapsed;
                _dualPaneBtn.Background = Brushes.Transparent;
                _dualPaneBtn.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
                _primaryAccentTopBar.Background = Brushes.Transparent;
                _secondaryAccentTopBar.Background = Brushes.Transparent;
                _secondaryPaneFocused = false;
            }
            ApplyViewModeVisuals();
        }

        private void SetActivePane(bool isSecondary)
        {
            _secondaryPaneFocused = isSecondary;
            if (!_settings.DualPaneEnabled)
            {
                _primaryAccentTopBar.Background = Brushes.Transparent;
                return;
            }
            if (isSecondary)
            {
                _primaryAccentTopBar.Background = Brushes.Transparent;
                _secondaryAccentTopBar.SetResourceReference(Border.BackgroundProperty, "AccentBlue");
            }
            else
            {
                _secondaryAccentTopBar.Background = Brushes.Transparent;
                _primaryAccentTopBar.SetResourceReference(Border.BackgroundProperty, "AccentBlue");
            }
        }

        private async void LoadSecondaryDirectory(string path, bool pushBack)
        {
            if (string.IsNullOrEmpty(path)) return;
            bool isMtp = PortableDeviceService.IsMtpPath(path);
            if (!isMtp && !Directory.Exists(path)) return;

            if (pushBack && !string.IsNullOrEmpty(_secondaryPath) && !string.Equals(_secondaryPath, path, StringComparison.OrdinalIgnoreCase))
            {
                _secondaryBackStack.Push(_secondaryPath);
            }
            _secondaryPath = path;
            if (!isMtp) _settings.SecondaryPanePath = path;

            if (isMtp)
            {
                _secondaryPathTitle.Text = PortableDeviceService.GetFriendlyName(path);
                _secondaryPathTitle.ToolTip = PortableDeviceService.GetFriendlyName(path) + " (USB 연결)";
                DirectoryScanResult mtpScan = await PortableDeviceService.EnumerateShellFolderAsync(path);
                List<FileItem> sortedMtp = FileService.SortItems(mtpScan.Items, _sortField, _sortAscending);
                _secondaryItems.Clear();
                foreach (FileItem fi in sortedMtp) _secondaryItems.Add(fi);
                return;
            }

            string folderName = System.IO.Path.GetFileName(path.TrimEnd('\\'));
            _secondaryPathTitle.Text = string.IsNullOrEmpty(folderName) ? path : folderName + "  (" + path + ")";
            _secondaryPathTitle.ToolTip = path;

            DirectoryScanResult scan = FileService.EnumerateDirectoryFast(path, _settings.ShowHiddenFiles);
            ApplyTagsToItems(scan.Items);
            List<FileItem> sorted = FileService.SortItems(scan.Items, _sortField, _sortAscending);
            _secondaryItems.Clear();
            foreach (FileItem fi in sorted) _secondaryItems.Add(fi);
        }

        private List<FileItem> GetSecondarySelectedItems()
        {
            List<FileItem> list = new List<FileItem>();
            foreach (object o in _secondaryListBox.SelectedItems)
            {
                FileItem fi = o as FileItem;
                if (fi != null) list.Add(fi);
            }
            return list;
        }

        private async void TransferBetweenPanes(bool isMove)
        {
            if (!_settings.DualPaneEnabled || _activeTab == null) return;
            List<FileItem> sourceItems = _secondaryPaneFocused ? GetSecondarySelectedItems() : GetSelectedItems();
            string targetDir = _secondaryPaneFocused ? _activeTab.CurrentPath : _secondaryPath;

            if (sourceItems.Count == 0)
            {
                ShowToast("먼저 복사할 파일이나 폴더를 선택해 주세요");
                return;
            }

            try
            {
                string srcParent = _secondaryPaneFocused ? _secondaryPath : _activeTab.CurrentPath;
                bool srcIsMtp = PortableDeviceService.IsMtpPath(srcParent);
                bool dstIsMtp = PortableDeviceService.IsMtpPath(targetDir);
                int count = 0;

                if (srcIsMtp && !dstIsMtp)
                {
                    List<string> names = sourceItems.Select(delegate(FileItem x) { return x.Name; }).ToList();
                    ShowToast("기기에서 PC로 복사하는 중...");
                    count = await PortableDeviceService.CopyMtpItemsToLocalAsync(srcParent, names, targetDir);
                }
                else if (!srcIsMtp && dstIsMtp)
                {
                    List<string> paths = sourceItems.Select(delegate(FileItem x) { return x.FullPath; }).ToList();
                    ShowToast("PC에서 기기로 전송하는 중...");
                    count = await PortableDeviceService.CopyLocalFilesToMtpAsync(paths, targetDir);
                }
                else if (!srcIsMtp && !dstIsMtp)
                {
                    List<string> paths = sourceItems.Select(delegate(FileItem x) { return x.FullPath; }).ToList();
                    count = await Task.Run(delegate { return FileService.PasteFiles(paths, targetDir, isMove); });
                }

                ReloadCurrentDirectory(false);
                LoadSecondaryDirectory(_secondaryPath, false);
                ShowToast(string.Format("{0}개 항목을 반대쪽 창으로 {1}", count, isMove ? "이동했어요" : "복사했어요"));
            }
            catch (Exception ex)
            {
                ShowToast("전송 실패: " + ex.Message);
            }
        }

        private async void OnSecondaryListDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;

            bool isMove = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            string dest = _secondaryPath;
            FileItem targetItem = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
            if (targetItem != null && targetItem.IsDirectory) dest = targetItem.FullPath;

            try
            {
                int count = await Task.Run(delegate { return FileService.PasteFiles(dropped, dest, isMove); });
                if (count > 0)
                {
                    LoadSecondaryDirectory(_secondaryPath, false);
                    ReloadCurrentDirectory(false);
                    ShowToast(string.Format("{0}개 항목을 보조 창으로 {1}", count, isMove ? "이동했어요" : "복사했어요"));
                }
            }
            catch (Exception ex)
            {
                ShowToast("드래그 작업 실패: " + ex.Message);
            }
        }

        // ============================================================
        // Inspector / Quick Look Pane (Images, Code, ZIP, Folder Size, SHA-256)
        // ============================================================
        private Border BuildInspectorPane()
        {
            Border pane = new Border { BorderThickness = new Thickness(1, 0, 0, 0) };
            pane.SetResourceReference(Border.BackgroundProperty, "BgInspector");
            pane.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(16, 16, 16, 16)
            };

            _inspectorContent = new StackPanel();
            sv.Content = _inspectorContent;
            pane.Child = sv;
            return pane;
        }

        private async void UpdateInspector()
        {
            if (!_settings.ShowPreviewPane) return;
            if (_previewCts != null) _previewCts.Cancel();
            _previewCts = new CancellationTokenSource();
            CancellationToken ct = _previewCts.Token;

            _inspectorContent.Children.Clear();
            List<FileItem> selected = GetSelectedItems();

            if (selected.Count == 0)
            {
                RenderEmptyInspector();
                return;
            }

            if (selected.Count > 1)
            {
                RenderMultiSelectionInspector(selected);
                return;
            }

            FileItem item = selected[0];
            bool isZip = !item.IsDirectory && string.Equals(item.Extension, ".zip", StringComparison.OrdinalIgnoreCase);

            // 1. Preview Visual Card
            Border previewCard = new Border
            {
                Height = 186,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 14),
                ClipToBounds = true
            };
            previewCard.SetResourceReference(Border.BackgroundProperty, "BgCard");
            previewCard.SetResourceReference(Border.BorderBrushProperty, "BorderDefault");

            if (!item.IsDirectory && FileService.IsPreviewableImage(item.Extension))
            {
                Image imgEl = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(8) };
                RenderOptions.SetBitmapScalingMode(imgEl, BitmapScalingMode.HighQuality);
                previewCard.Child = imgEl;
                _inspectorContent.Children.Add(previewCard);

                BitmapSource bmp = await IconFactory.LoadThumbnailAsync(item.FullPath, 420);
                if (!ct.IsCancellationRequested && bmp != null) imgEl.Source = bmp;
            }
            else if (isZip)
            {
                ScrollViewer zipSv = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Padding = new Thickness(12, 10, 12, 10)
                };
                TextBlock zipTxt = new TextBlock
                {
                    Text = "ZIP 내부 목록 읽는 중...",
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap
                };
                zipTxt.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFontFamily");
                zipTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                zipSv.Content = zipTxt;
                previewCard.Child = zipSv;
                _inspectorContent.Children.Add(previewCard);

                string zipSummary = await Task.Run(delegate { return FileService.PreviewZipContents(item.FullPath, 40); }, ct);
                if (!ct.IsCancellationRequested) zipTxt.Text = zipSummary;
            }
            else if (!item.IsDirectory && FileService.IsPreviewableText(item.Extension))
            {
                ScrollViewer txtSv = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Padding = new Thickness(12, 10, 12, 10)
                };
                TextBlock codeTxt = new TextBlock
                {
                    Text = "미리보기 불러오는 중...",
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap
                };
                codeTxt.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFontFamily");
                codeTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                txtSv.Content = codeTxt;
                previewCard.Child = txtSv;
                _inspectorContent.Children.Add(previewCard);

                string content = await Task.Run(delegate { return FileService.ReadTextPreview(item.FullPath, 24576); }, ct);
                if (!ct.IsCancellationRequested)
                {
                    codeTxt.Text = string.IsNullOrEmpty(content) ? "(텍스트 미리보기를 지원하지 않는 형식입니다)" : content;
                }
            }
            else
            {
                StackPanel iconCenter = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                iconCenter.Children.Add(new Image
                {
                    Source = item.Icon,
                    Width = 74,
                    Height = 74,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                if (!item.IsDirectory && !string.IsNullOrEmpty(item.Extension))
                {
                    Border extBadge = new Border
                    {
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(8, 3, 8, 3),
                        Margin = new Thickness(0, 10, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    extBadge.SetResourceReference(Border.BackgroundProperty, "BgCardSubtle");
                    TextBlock extLbl = new TextBlock
                    {
                        Text = item.Extension.TrimStart('.').ToUpperInvariant(),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold
                    };
                    extLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                    extBadge.Child = extLbl;
                    iconCenter.Children.Add(extBadge);
                }
                previewCard.Child = iconCenter;
                _inspectorContent.Children.Add(previewCard);
            }

            // 2. Title & Tag Dot + Type
            TextBlock nameTxt = new TextBlock
            {
                Text = item.Name,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4)
            };
            nameTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _inspectorContent.Children.Add(nameTxt);

            TextBlock typeTxt = new TextBlock
            {
                Text = item.TypeLabel + (string.IsNullOrEmpty(item.TagKey) ? "" : " · " + TagPalette.GetLabel(item.TagKey) + " 태그"),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 14)
            };
            typeTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            _inspectorContent.Children.Add(typeTxt);

            // 3. Action Buttons
            if (isZip)
            {
                Button extractBtn = new Button
                {
                    Content = "새 폴더에 압축 풀기",
                    Height = 36,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                extractBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
                extractBtn.Click += delegate { ExtractZipItem(item, true); };
                _inspectorContent.Children.Add(extractBtn);
            }
            else
            {
                Button openBtn = new Button
                {
                    Content = item.IsDirectory ? "폴더 열기" : "열기",
                    Height = 36,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                openBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
                openBtn.Click += delegate { OpenItem(item); };
                _inspectorContent.Children.Add(openBtn);
            }

            Grid quickRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            quickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button copyPathBtn = new Button { Content = "경로 복사", Height = 32, FontSize = 12 };
            copyPathBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            copyPathBtn.Click += delegate
            {
                Clipboard.SetText(item.FullPath);
                ShowToast("경로를 복사했어요");
            };
            Grid.SetColumn(copyPathBtn, 0);
            quickRow.Children.Add(copyPathBtn);

            Button secondQuickBtn = new Button
            {
                Content = item.IsDirectory ? "총 용량 계산" : "SHA-256 복사",
                Height = 32,
                FontSize = 12
            };
            secondQuickBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            Grid.SetColumn(secondQuickBtn, 2);
            quickRow.Children.Add(secondQuickBtn);
            _inspectorContent.Children.Add(quickRow);

            // Quick Tag Dots Bar in Inspector
            StackPanel tagBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 14)
            };
            TextBlock tagPrompt = new TextBlock
            {
                Text = "태그",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 10, 0)
            };
            tagPrompt.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            tagBar.Children.Add(tagPrompt);

            foreach (string tk in TagPalette.Keys)
            {
                string localKey = tk;
                Button tb = new Button
                {
                    Width = 22,
                    Height = 22,
                    Margin = new Thickness(0, 0, 5, 0),
                    ToolTip = TagPalette.GetLabel(localKey) + " 태그",
                    Content = new Ellipse
                    {
                        Width = string.Equals(item.TagKey, localKey, StringComparison.OrdinalIgnoreCase) ? 13 : 9,
                        Height = string.Equals(item.TagKey, localKey, StringComparison.OrdinalIgnoreCase) ? 13 : 9,
                        Fill = TagPalette.GetBrush(localKey)
                    }
                };
                tb.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
                tb.Click += delegate
                {
                    string nextTag = string.Equals(item.TagKey, localKey, StringComparison.OrdinalIgnoreCase) ? "" : localKey;
                    SetTagForItems(new List<FileItem> { item }, nextTag);
                    UpdateInspector();
                };
                tagBar.Children.Add(tb);
            }
            _inspectorContent.Children.Add(tagBar);

            // 4. Toss Key-Value Info Card
            Border infoCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 10, 14, 10)
            };
            infoCard.SetResourceReference(Border.BackgroundProperty, "BgCard");
            infoCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            StackPanel infoRows = new StackPanel();
            TextBlock sizeValBlock = AddInfoRow(infoRows, item.IsDirectory ? "항목 수" : "크기", item.IsDirectory ? "계산 중..." : item.SizeFormatted);
            TextBlock deepSizeVal = item.IsDirectory ? AddInfoRow(infoRows, "총 용량", "버튼으로 계산") : null;
            AddInfoRow(infoRows, "수정한 날짜", item.Modified == DateTime.MinValue ? "—" : item.Modified.ToString("yyyy. M. d. HH:mm"));
            AddInfoRow(infoRows, "만든 날짜", item.Created == DateTime.MinValue ? "—" : item.Created.ToString("yyyy. M. d. HH:mm"));
            AddInfoRow(infoRows, "위치", System.IO.Path.GetDirectoryName(item.FullPath) ?? item.FullPath);

            infoCard.Child = infoRows;
            _inspectorContent.Children.Add(infoCard);

            if (item.IsDirectory)
            {
                string folderPath = item.FullPath;
                secondQuickBtn.Click += async delegate
                {
                    if (deepSizeVal != null) deepSizeVal.Text = "계산 중...";
                    Tuple<long, int, int> res = await FileService.CalculateFolderSizeAsync(folderPath, ct);
                    if (!ct.IsCancellationRequested && deepSizeVal != null)
                    {
                        deepSizeVal.Text = string.Format("{0} ({1}개 파일)", FileItem.FormatBytes(res.Item1), res.Item3);
                        ShowToast("폴더 총 용량: " + FileItem.FormatBytes(res.Item1));
                    }
                };

                Tuple<int, int> counts = await Task.Run(delegate
                {
                    DirectoryScanResult sub = FileService.EnumerateDirectoryFast(folderPath, _settings.ShowHiddenFiles);
                    int dirs = 0; int files = 0;
                    foreach (FileItem fi in sub.Items) { if (fi.IsDirectory) dirs++; else files++; }
                    return Tuple.Create(dirs, files);
                }, ct);

                if (!ct.IsCancellationRequested)
                {
                    sizeValBlock.Text = string.Format("폴더 {0} · 파일 {1}", counts.Item1, counts.Item2);
                }
            }
            else
            {
                string filePath = item.FullPath;
                secondQuickBtn.Click += async delegate
                {
                    secondQuickBtn.Content = "계산 중...";
                    secondQuickBtn.IsEnabled = false;
                    try
                    {
                        string hash = await FileService.ComputeSha256Async(filePath, ct);
                        if (!ct.IsCancellationRequested && !string.IsNullOrEmpty(hash))
                        {
                            Clipboard.SetText(hash);
                            ShowToast("SHA-256 해시를 복사했어요");
                        }
                    }
                    catch { ShowToast("해시 계산 실패"); }
                    finally
                    {
                        secondQuickBtn.Content = "SHA-256 복사";
                        secondQuickBtn.IsEnabled = true;
                    }
                };
            }
        }

        private void RenderEmptyInspector()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 18, 16, 18),
                Margin = new Thickness(0, 0, 0, 14)
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            StackPanel sp = new StackPanel();
            TextBlock title = new TextBlock
            {
                Text = _activeTab != null ? _activeTab.Title : "SwiftFinder",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            sp.Children.Add(title);

            TextBlock sub = new TextBlock
            {
                Text = string.Format("전체 항목 {0}개", _visibleItems.Count),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 12)
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            sp.Children.Add(sub);

            TextBlock hint = new TextBlock
            {
                Text = "파일이나 폴더를 선택하면 이미지·코드·ZIP 미리보기와 해시·용량 도구가 바로 표시돼요.",
                FontSize = 12.5,
                LineHeight = 19,
                TextWrapping = TextWrapping.Wrap
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sp.Children.Add(hint);

            card.Child = sp;
            _inspectorContent.Children.Add(card);

            Border keyCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12, 14, 12)
            };
            keyCard.SetResourceReference(Border.BackgroundProperty, "BgCard");
            keyCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            StackPanel ks = new StackPanel();
            TextBlock kh = new TextBlock
            {
                Text = "빠른 단축키",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            };
            kh.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            ks.Children.Add(kh);

            AddInfoRow(ks, "번개 검색", "Ctrl + Space");
            AddInfoRow(ks, "용량 통계 분석", "Ctrl + Shift + A");
            AddInfoRow(ks, "스마트 정리", "Ctrl + Shift + O");
            AddInfoRow(ks, "커맨드 팔레트", "Ctrl + K");
            AddInfoRow(ks, "분할 보기", "Ctrl + Shift + D");
            AddInfoRow(ks, "미리보기", "Space");
            AddInfoRow(ks, "실행 취소", "Ctrl + Z");

            keyCard.Child = ks;
            _inspectorContent.Children.Add(keyCard);
        }

        private void RenderMultiSelectionInspector(List<FileItem> selected)
        {
            long totalSize = 0;
            int folderCount = 0;
            int fileCount = 0;
            foreach (FileItem f in selected)
            {
                if (f.IsDirectory) folderCount++;
                else { fileCount++; totalSize += f.Size; }
            }

            Border card = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 20, 16, 18),
                Margin = new Thickness(0, 0, 0, 14)
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            StackPanel sp = new StackPanel();
            TextBlock title = new TextBlock
            {
                Text = string.Format("{0}개 항목 선택됨", selected.Count),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            sp.Children.Add(title);

            TextBlock sub = new TextBlock
            {
                Text = string.Format("폴더 {0}개 · 파일 {1}개 · {2}", folderCount, fileCount, FileItem.FormatBytes(totalSize)),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 16)
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sp.Children.Add(sub);

            Button batchRenameBtn = new Button { Content = "일괄 이름 바꾸기 (F2)", Height = 36, Margin = new Thickness(0, 0, 0, 8) };
            batchRenameBtn.SetResourceReference(Button.StyleProperty, "TossPrimaryButton");
            batchRenameBtn.Click += delegate { PromptBatchRename(selected); };
            sp.Children.Add(batchRenameBtn);

            Button zipBtn = new Button { Content = "ZIP으로 압축하기", Height = 34, Margin = new Thickness(0, 0, 0, 8) };
            zipBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            zipBtn.Click += delegate { CompressSelectedToZip(selected); };
            sp.Children.Add(zipBtn);

            Button delBtn = new Button { Content = "휴지통으로 보내기", Height = 34 };
            delBtn.SetResourceReference(Button.StyleProperty, "TossSecondaryButton");
            delBtn.Click += delegate { DeleteSelected(false); };
            sp.Children.Add(delBtn);

            card.Child = sp;
            _inspectorContent.Children.Add(card);
        }

        private TextBlock AddInfoRow(StackPanel parent, string label, string value)
        {
            Grid row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock lbl = new TextBlock
            {
                Text = label,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Top
            };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            Grid.SetColumn(lbl, 0);
            row.Children.Add(lbl);

            TextBlock val = new TextBlock
            {
                Text = value,
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextAlignment = TextAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = value
            };
            val.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            Grid.SetColumn(val, 1);
            row.Children.Add(val);

            parent.Children.Add(row);
            return val;
        }

        // ============================================================
        // Command Palette (Ctrl+K)
        // ============================================================
        private void OpenLightningSearch()
        {
            PowerToolsDialogs.ShowLightningSearch(
                this,
                delegate(string targetDir, string selectFullPath)
                {
                    if (!string.IsNullOrEmpty(targetDir) && Directory.Exists(targetDir))
                    {
                        SetActivePane(false);
                        NavigateTo(targetDir);
                        if (!string.IsNullOrEmpty(selectFullPath))
                        {
                            FileItem match = _visibleItems.FirstOrDefault(delegate(FileItem f)
                            {
                                return string.Equals(f.FullPath, selectFullPath, StringComparison.OrdinalIgnoreCase);
                            });
                            if (match != null)
                            {
                                _fileListBox.SelectedItem = match;
                                _fileListBox.ScrollIntoView(match);
                            }
                        }
                    }
                },
                delegate(string msg) { ShowToast(msg); });
        }

        private void OpenAnalyticsDashboard()
        {
            if (_activeTab == null || PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
            {
                ShowToast("로컬 PC 폴더에서 용량·통계 분석을 사용할 수 있어요");
                return;
            }
            PowerToolsDialogs.ShowAnalyticsDashboard(
                this,
                _activeTab.CurrentPath,
                delegate(string targetDir) { SetActivePane(false); NavigateTo(targetDir); },
                delegate(string msg) { ShowToast(msg); },
                delegate { ReloadCurrentDirectory(false); });
        }

        private void OpenSmartOrganizer()
        {
            if (_activeTab == null || PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
            {
                ShowToast("로컬 PC 폴더에서 스마트 파일 정리를 사용할 수 있어요");
                return;
            }
            PowerToolsDialogs.ShowSmartOrganizer(
                this,
                _activeTab.CurrentPath,
                delegate(UndoEntry undo) { _undoStack.Push(undo); },
                delegate(string msg) { ShowToast(msg); },
                delegate { ReloadCurrentDirectory(false); });
        }

        private void OpenCommandPalette()
        {
            List<CommandPaletteItem> cmds = new List<CommandPaletteItem>();

            // Core Actions
            cmds.Add(new CommandPaletteItem { Title = "번개 검색 (전체 PC 즉시 검색)", Subtitle = "초성 검색 · ext: · size:>100mb 지원", Shortcut = "Ctrl+Space", IconKey = "bolt", Category = "검색", Execute = delegate { OpenLightningSearch(); } });
            cmds.Add(new CommandPaletteItem { Title = "저장 공간 · 폴더 통계 분석", Subtitle = "유형별 용량 차트 · 상위 폴더 · 대용량 파일", Shortcut = "Ctrl+Shift+A", IconKey = "chart", Category = "분석", Execute = delegate { OpenAnalyticsDashboard(); } });
            cmds.Add(new CommandPaletteItem { Title = "스마트 파일 정리 · 중복 파일 제거", Subtitle = "유형별·날짜별 자동 정리 + SHA-256 중복 탐지", Shortcut = "Ctrl+Shift+O", IconKey = "sparkle", Category = "정리", Execute = delegate { OpenSmartOrganizer(); } });
            cmds.Add(new CommandPaletteItem { Title = "듀얼 페인 분할 보기 토글", Subtitle = "좌우 2개 폴더 나란히 보기", Shortcut = "Ctrl+Shift+D", IconKey = "split", Category = "보기", Execute = delegate { ToggleDualPane(); } });
            cmds.Add(new CommandPaletteItem { Title = "새 폴더 만들기", Subtitle = "현재 위치에 폴더 생성", Shortcut = "Ctrl+Shift+N", IconKey = "newfolder", Category = "작업", Execute = delegate { PromptNewFolder(); } });
            cmds.Add(new CommandPaletteItem { Title = "새 텍스트 파일 만들기", Subtitle = "빈 텍스트 파일 생성", Shortcut = "", IconKey = "document", Category = "작업", Execute = delegate { PromptNewTextFile(); } });
            cmds.Add(new CommandPaletteItem { Title = "일괄 이름 바꾸기", Subtitle = "선택한 항목 한 번에 이름 변경", Shortcut = "F2", IconKey = "rename", Category = "작업", Execute = delegate
            {
                List<FileItem> sel = GetSelectedItems();
                if (sel.Count >= 2) PromptBatchRename(sel);
                else if (sel.Count == 1) PromptRenameSelected();
                else ShowToast("이름을 바꿀 항목을 먼저 선택해 주세요");
            }});
            cmds.Add(new CommandPaletteItem { Title = "선택 항목 ZIP 압축", Subtitle = "현재 폴더에 ZIP 파일 생성", Shortcut = "", IconKey = "zip", Category = "작업", Execute = delegate
            {
                List<FileItem> sel = GetSelectedItems();
                if (sel.Count > 0) CompressSelectedToZip(sel);
                else ShowToast("압축할 항목을 먼저 선택해 주세요");
            }});
            cmds.Add(new CommandPaletteItem { Title = "다크 / 라이트 테마 전환", Subtitle = "Toss × Apple 시멘틱 테마", Shortcut = "", IconKey = _settings.IsDarkMode ? "sun" : "moon", Category = "보기", Execute = delegate { ToggleTheme(); } });
            cmds.Add(new CommandPaletteItem { Title = "미리보기 패널 토글", Subtitle = "Quick Look 인스펙터 열기/닫기", Shortcut = "Space", IconKey = "preview", Category = "보기", Execute = delegate { _settings.ShowPreviewPane = !_settings.ShowPreviewPane; ApplyPanelVisibility(); UpdateInspector(); } });
            cmds.Add(new CommandPaletteItem { Title = "목록 보기 / 격자 보기 전환", Subtitle = "아이콘 썸네일 카드 전환", Shortcut = "", IconKey = _viewMode == ViewMode.List ? "grid" : "list", Category = "보기", Execute = delegate { SwitchViewMode(_viewMode == ViewMode.List ? ViewMode.Grid : ViewMode.List); } });
            cmds.Add(new CommandPaletteItem { Title = "숨김 파일 및 폴더 표시 전환", Subtitle = _settings.ShowHiddenFiles ? "현재 ON" : "현재 OFF", Shortcut = "Ctrl+H", IconKey = "folder", Category = "보기", Execute = delegate { ToggleHiddenFiles(); } });
            cmds.Add(new CommandPaletteItem { Title = "실행 취소 (Undo)", Subtitle = _undoStack.Count > 0 ? _undoStack.Peek().Description : "되돌릴 작업 없음", Shortcut = "Ctrl+Z", IconKey = "undo", Category = "작업", Execute = delegate { PerformUndo(); } });
            cmds.Add(new CommandPaletteItem { Title = "현재 위치에서 터미널 열기", Subtitle = "PowerShell 실행", Shortcut = "", IconKey = "terminal", Category = "도구", Execute = delegate { OpenTerminalAtCurrent(); } });
            cmds.Add(new CommandPaletteItem { Title = "바탕화면에 SwiftFinder 바로가기 만들기", Subtitle = "바탕 화면에 앱 아이콘 생성", Shortcut = "", IconKey = "desktop", Category = "도구", Execute = delegate { CreateSelfDesktopShortcut(); } });

            // Recent Folders
            foreach (string rec in _settings.RecentFolders)
            {
                if (!Directory.Exists(rec)) continue;
                string target = rec;
                string name = System.IO.Path.GetFileName(target.TrimEnd('\\'));
                if (string.IsNullOrEmpty(name)) name = target;
                cmds.Add(new CommandPaletteItem
                {
                    Title = name,
                    Subtitle = "최근 방문 · " + target,
                    IconKey = "clock",
                    Category = "최근",
                    Execute = delegate { NavigateTo(target); }
                });
            }

            // Favorites & Drives
            foreach (SidebarLocation fav in FileService.GetFavoriteLocations(_settings.PinnedFolders))
            {
                string target = fav.Path;
                cmds.Add(new CommandPaletteItem { Title = fav.Label, Subtitle = target, IconKey = fav.IconKey, Category = "즐겨찾기", Execute = delegate { NavigateTo(target); } });
            }
            foreach (PortableDeviceInfo dev in _connectedDevices)
            {
                string target = dev.ShellPath;
                cmds.Add(new CommandPaletteItem { Title = dev.Name, Subtitle = dev.TypeLabel + " · USB 연결됨", IconKey = "phone", Category = "연결된 기기", Execute = delegate { NavigateTo(target); } });
            }
            foreach (SidebarLocation drv in FileService.GetDriveLocations())
            {
                string target = drv.Path;
                cmds.Add(new CommandPaletteItem { Title = drv.Label, Subtitle = drv.Subtitle, IconKey = "drive", Category = "드라이브", Execute = delegate { NavigateTo(target); } });
            }

            CommandPaletteItem selected = TossDialogs.ShowCommandPalette(this, cmds);
            if (selected != null && selected.Execute != null)
            {
                selected.Execute();
            }
        }

        // ============================================================
        // Apple Finder Color Tags
        // ============================================================
        private void ApplyTagsToItems(List<FileItem> items)
        {
            if (_settings.FileTags == null || _settings.FileTags.Count == 0) return;
            foreach (FileItem fi in items)
            {
                string tag;
                if (_settings.FileTags.TryGetValue(fi.FullPath, out tag))
                {
                    fi.TagKey = tag;
                }
            }
        }

        private void SetTagForItems(List<FileItem> items, string tagKey)
        {
            foreach (FileItem fi in items)
            {
                if (string.IsNullOrEmpty(tagKey))
                {
                    _settings.FileTags.Remove(fi.FullPath);
                    fi.TagKey = "";
                }
                else
                {
                    _settings.FileTags[fi.FullPath] = tagKey;
                    fi.TagKey = tagKey;
                }
            }
            FileService.SaveSettings(_settings);
            ShowToast(string.IsNullOrEmpty(tagKey) ? "태그를 해제했어요" : TagPalette.GetLabel(tagKey) + " 태그를 지정했어요");
        }

        private void OpenTagFilterView(string tagKey)
        {
            _activeTagFilter = tagKey;
            _activeTagBannerText.Text = TagPalette.GetLabel(tagKey) + " 태그 모아보기";
            _activeTagBanner.Visibility = Visibility.Visible;

            List<FileItem> tagged = new List<FileItem>();
            foreach (KeyValuePair<string, string> kv in _settings.FileTags)
            {
                if (!string.Equals(kv.Value, tagKey, StringComparison.OrdinalIgnoreCase)) continue;
                FileItem fi = FileService.CreateFileItemFromPath(kv.Key);
                if (fi != null)
                {
                    fi.TagKey = kv.Value;
                    tagged.Add(fi);
                }
            }

            _allFolderItems = FileService.SortItems(tagged, _sortField, _sortAscending);
            ApplyFilterToVisibleItems();
            _speedBadgeText.Text = string.Format("태그 항목 {0}개", tagged.Count);
            if (_viewMode == ViewMode.Grid) LoadVisibleThumbnailsAsync();
        }

        private void ExitTagFilterView()
        {
            _activeTagFilter = null;
            _activeTagBanner.Visibility = Visibility.Collapsed;
            if (_activeTab != null) LoadDirectory(_activeTab.CurrentPath, false);
        }

        // ============================================================
        // ZIP Archive Operations, Batch Rename, and Undo (Ctrl+Z)
        // ============================================================
        private async void CompressSelectedToZip(List<FileItem> items)
        {
            if (_activeTab == null || items == null || items.Count == 0) return;
            string destDir = _activeTab.CurrentPath;
            ShowToast("ZIP으로 압축하는 중...");

            try
            {
                string createdZip = await Task.Run(delegate { return FileService.CreateZipArchive(items, destDir); });
                ReloadCurrentDirectory(false);
                if (!string.IsNullOrEmpty(createdZip))
                {
                    ShowToast(System.IO.Path.GetFileName(createdZip) + " 생성 완료");
                }
            }
            catch (Exception ex)
            {
                ShowToast("압축 실패: " + ex.Message);
            }
        }

        private async void ExtractZipItem(FileItem zipItem, bool createSubfolder)
        {
            if (_activeTab == null || zipItem == null) return;
            string destDir = _activeTab.CurrentPath;
            ShowToast("압축을 푸는 중...");

            try
            {
                await Task.Run(delegate { FileService.ExtractZipArchive(zipItem.FullPath, destDir, createSubfolder); });
                ReloadCurrentDirectory(false);
                ShowToast("압축을 모두 풀었어요");
            }
            catch (Exception ex)
            {
                ShowToast("압축 풀기 실패: " + ex.Message);
            }
        }

        private void PromptBatchRename(List<FileItem> items)
        {
            List<Tuple<FileItem, string>> plan = TossDialogs.ShowBatchRenameDialog(this, items);
            if (plan == null || plan.Count == 0) return;

            try
            {
                List<Tuple<string, string, bool>> done = FileService.ExecuteBatchRename(plan);
                if (done.Count > 0)
                {
                    _undoStack.Push(new UndoEntry
                    {
                        Description = string.Format("일괄 이름 바꾸기 ({0}개)", done.Count),
                        UndoAction = delegate
                        {
                            foreach (Tuple<string, string, bool> r in done)
                            {
                                if (r.Item3 && Directory.Exists(r.Item2)) Directory.Move(r.Item2, r.Item1);
                                else if (!r.Item3 && File.Exists(r.Item2)) File.Move(r.Item2, r.Item1);
                            }
                        }
                    });
                    ReloadCurrentDirectory(false);
                    ShowToast(string.Format("{0}개 이름을 한 번에 바꿨어요", done.Count));
                }
            }
            catch (Exception ex)
            {
                ShowToast("일괄 이름 변경 실패: " + ex.Message);
            }
        }

        private void PerformUndo()
        {
            if (_undoStack.Count == 0)
            {
                ShowToast("되돌릴 작업이 없어요");
                return;
            }
            UndoEntry entry = _undoStack.Pop();
            try
            {
                entry.UndoAction();
                ReloadCurrentDirectory(false);
                ShowToast(entry.Description + " 작업을 되돌렸어요");
            }
            catch (Exception ex)
            {
                ShowToast("실행 취소 실패: " + ex.Message);
            }
        }

        // ============================================================
        // Status Bar & Toast
        // ============================================================
        private UIElement BuildStatusBar()
        {
            Border bar = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(14, 0, 14, 0)
            };
            bar.SetResourceReference(Border.BackgroundProperty, "BgToolbar");
            bar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusLeftText = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            _statusLeftText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            Grid.SetColumn(_statusLeftText, 0);
            g.Children.Add(_statusLeftText);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _hiddenToggleBtn = new Button
            {
                Content = _settings.ShowHiddenFiles ? "숨김 표시 ON" : "숨김 표시 OFF",
                FontSize = 11.5,
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(0, 0, 12, 0),
                ToolTip = "숨김 파일 및 폴더 표시 전환 (Ctrl+H)"
            };
            _hiddenToggleBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
            _hiddenToggleBtn.Click += delegate { ToggleHiddenFiles(); };
            right.Children.Add(_hiddenToggleBtn);

            StackPanel speedPill = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Ellipse dot = new Ellipse { Width = 6, Height = 6, Margin = new Thickness(0, 0, 6, 0) };
            dot.SetResourceReference(Ellipse.FillProperty, "AccentSuccess");
            speedPill.Children.Add(dot);

            _speedBadgeText = new TextBlock { Text = "준비됨", FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
            _speedBadgeText.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            _speedBadgeText.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFontFamily");
            speedPill.Children.Add(_speedBadgeText);

            right.Children.Add(speedPill);
            Grid.SetColumn(right, 1);
            g.Children.Add(right);

            bar.Child = g;
            return bar;
        }

        private Border BuildToastOverlay()
        {
            _toastTranslate = new TranslateTransform(0, 18);
            Border toast = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 44),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(18, 10, 18, 10),
                Opacity = 0,
                IsHitTestVisible = false,
                RenderTransform = _toastTranslate,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 4, Opacity = 0.22 }
            };
            toast.SetResourceReference(Border.BackgroundProperty, "BgToast");

            _toastText = new TextBlock { FontSize = 13, FontWeight = FontWeights.Medium };
            _toastText.SetResourceReference(TextBlock.ForegroundProperty, "TextToast");
            toast.Child = _toastText;

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
            _toastTimer.Tick += delegate { _toastTimer.Stop(); HideToast(); };

            return toast;
        }

        private void ShowToast(string message)
        {
            _toastText.Text = message;
            _toastTimer.Stop();
            DoubleAnimation fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            DoubleAnimation slideUp = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            _toastBorder.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            _toastTranslate.BeginAnimation(TranslateTransform.YProperty, slideUp);
            _toastTimer.Start();
        }

        private void HideToast()
        {
            _toastBorder.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220)));
            _toastTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, TimeSpan.FromMilliseconds(220)));
        }

        // ============================================================
        // Tabs & Navigation
        // ============================================================
        private void CreateNewTab(string path, bool activate)
        {
            TabSession tab = new TabSession(path);
            _tabs.Add(tab);
            if (activate) ActivateTab(tab);
            else RenderTabs();
        }

        private void ActivateTab(TabSession tab)
        {
            if (tab == null) return;
            foreach (TabSession t in _tabs) t.IsActive = (t == tab);
            _activeTab = tab;
            RenderTabs();
            ClearSearchStateOnly();
            LoadDirectory(tab.CurrentPath, false);
        }

        private void CloseTab(TabSession tab)
        {
            if (tab == null) return;
            if (_tabs.Count <= 1) { this.Close(); return; }
            int idx = _tabs.IndexOf(tab);
            _tabs.Remove(tab);
            if (tab == _activeTab) ActivateTab(_tabs[Math.Min(idx, _tabs.Count - 1)]);
            else RenderTabs();
        }

        private void RenderTabs()
        {
            _tabStripPanel.Children.Clear();
            foreach (TabSession t in _tabs)
            {
                TabSession localTab = t;
                Border pill = new Border
                {
                    Height = 30,
                    MaxWidth = 185,
                    MinWidth = 88,
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(11, 0, 7, 0),
                    Margin = new Thickness(0, 0, 5, 0),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                WindowChrome.SetIsHitTestVisibleInChrome(pill, true);

                if (localTab.IsActive)
                {
                    pill.SetResourceReference(Border.BackgroundProperty, "BgCanvas");
                    pill.SetResourceReference(Border.BorderBrushProperty, "BorderDefault");
                }
                else
                {
                    pill.Background = Brushes.Transparent;
                    pill.BorderBrush = Brushes.Transparent;
                }

                Grid tg = new Grid();
                tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock lbl = new TextBlock
                {
                    Text = localTab.Title,
                    FontSize = 12.5,
                    FontWeight = localTab.IsActive ? FontWeights.SemiBold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                lbl.SetResourceReference(TextBlock.ForegroundProperty, localTab.IsActive ? "TextPrimary" : "TextSecondary");
                Grid.SetColumn(lbl, 0);
                tg.Children.Add(lbl);

                if (_tabs.Count > 1)
                {
                    Button xBtn = new Button
                    {
                        Width = 18,
                        Height = 18,
                        Content = CreateGlyph("close", 9, null, 1.8),
                        ToolTip = "탭 닫기 (Ctrl+W)"
                    };
                    xBtn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
                    xBtn.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; CloseTab(localTab); };
                    Grid.SetColumn(xBtn, 1);
                    tg.Children.Add(xBtn);
                }

                pill.Child = tg;
                pill.MouseLeftButtonDown += delegate { ActivateTab(localTab); };
                pill.MouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle) CloseTab(localTab); };
                pill.MouseEnter += delegate { if (!localTab.IsActive) pill.SetResourceReference(Border.BackgroundProperty, "BgHover"); };
                pill.MouseLeave += delegate { if (!localTab.IsActive) pill.Background = Brushes.Transparent; };

                _tabStripPanel.Children.Add(pill);
            }
        }

        private void NavigateTo(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string clean = path.Trim();
            bool isThisPc = (clean == THIS_PC_PATH);
            bool isMtp = !isThisPc && PortableDeviceService.IsMtpPath(clean);

            if (!isThisPc && !isMtp)
            {
                if (clean.Length >= 2 && clean[1] == ':') clean = char.ToUpperInvariant(clean[0]) + clean.Substring(1);
                if (clean.Length == 2 && clean[1] == ':') clean += "\\";

                if (!Directory.Exists(clean))
                {
                    if (File.Exists(clean)) { LaunchFile(clean); return; }
                    ShowToast("경로를 찾을 수 없어요: " + clean);
                    return;
                }
            }

            if (_secondaryPaneFocused && _settings.DualPaneEnabled)
            {
                LoadSecondaryDirectory(clean, true);
                return;
            }

            if (_activeTab != null && !string.Equals(_activeTab.CurrentPath, clean, StringComparison.OrdinalIgnoreCase))
            {
                _activeTab.BackStack.Push(_activeTab.CurrentPath);
                _activeTab.ForwardStack.Clear();
            }

            _activeTagFilter = null;
            _activeTagBanner.Visibility = Visibility.Collapsed;
            ClearSearchStateOnly();
            LoadDirectory(clean, false);
        }

        private void GoBack()
        {
            if (_activeTab == null || _activeTab.BackStack.Count == 0) return;
            string prev = _activeTab.BackStack.Pop();
            _activeTab.ForwardStack.Push(_activeTab.CurrentPath);
            ClearSearchStateOnly();
            LoadDirectory(prev, false);
        }

        private void GoForward()
        {
            if (_activeTab == null || _activeTab.ForwardStack.Count == 0) return;
            string next = _activeTab.ForwardStack.Pop();
            _activeTab.BackStack.Push(_activeTab.CurrentPath);
            ClearSearchStateOnly();
            LoadDirectory(next, false);
        }

        private void GoUp()
        {
            if (_activeTab == null || string.IsNullOrEmpty(_activeTab.CurrentPath)) return;
            if (PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
            {
                string mtpParent = PortableDeviceService.GetParentPath(_activeTab.CurrentPath);
                if (!string.IsNullOrEmpty(mtpParent)) NavigateTo(mtpParent);
                return;
            }
            DirectoryInfo parent = Directory.GetParent(_activeTab.CurrentPath.TrimEnd('\\'));
            if (parent != null) NavigateTo(parent.FullName);
        }

        private void ReloadCurrentDirectory(bool showToast)
        {
            if (!string.IsNullOrEmpty(_activeTagFilter))
            {
                OpenTagFilterView(_activeTagFilter);
                return;
            }
            if (_activeTab == null) return;
            LoadDirectory(_activeTab.CurrentPath, true);
            if (_settings.DualPaneEnabled) LoadSecondaryDirectory(_secondaryPath, false);
            RefreshSidebar();
            if (showToast) ShowToast("새로 고쳤어요");
        }

        private void RecordRecentFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            _settings.RecentFolders.RemoveAll(delegate(string p) { return string.Equals(p, path, StringComparison.OrdinalIgnoreCase); });
            _settings.RecentFolders.Insert(0, path);
            if (_settings.RecentFolders.Count > 15) _settings.RecentFolders.RemoveRange(15, _settings.RecentFolders.Count - 15);
        }

        private async void LoadDirectory(string path, bool preserveScroll)
        {
            CancelSearchAndThumbs();
            bool isThisPc = (path == THIS_PC_PATH);
            bool isMtp = !isThisPc && PortableDeviceService.IsMtpPath(path);

            if (_activeTab != null)
            {
                _activeTab.CurrentPath = isThisPc ? THIS_PC_PATH : path;
                if (!isMtp && !isThisPc) _settings.LastPath = path;
            }
            if (!isMtp && !isThisPc) RecordRecentFolder(path);

            RenderTabs();
            RenderBreadcrumbs(path);
            UpdateNavigationButtons();
            HighlightActiveSidebarItem(path);

            if (isThisPc)
            {
                StopWatching();
                _allFolderItems = new List<FileItem>();
                _visibleItems.Clear();
                _emptyStateOverlay.Visibility = Visibility.Collapsed;
                RenderThisPcView();
                _thisPcOverlay.Visibility = Visibility.Visible;
                _speedBadgeText.Text = "내 PC";
                UpdateStatusBarSelection();
                UpdateCommandBarStates();
                UpdateInspector();
                return;
            }
            _thisPcOverlay.Visibility = Visibility.Collapsed;

            if (isMtp)
            {
                StopWatching();
                _speedBadgeText.Text = "기기 불러오는 중...";
                DirectoryScanResult mtpScan = await PortableDeviceService.EnumerateShellFolderAsync(path);
                if (_activeTab == null || !string.Equals(_activeTab.CurrentPath, path, StringComparison.OrdinalIgnoreCase)) return;

                if (!string.IsNullOrEmpty(mtpScan.ErrorMessage))
                {
                    _allFolderItems = new List<FileItem>();
                    _visibleItems.Clear();
                    ShowEmptyState("기기에 연결할 수 없어요", mtpScan.ErrorMessage, true);
                    _emptyActionBtn.Content = "다시 확인하기 (F5)";
                    _speedBadgeText.Text = string.Format("MTP {0:0.0} ms", mtpScan.ElapsedMs);
                    UpdateStatusBarSelection();
                    UpdateInspector();
                    return;
                }

                _allFolderItems = FileService.SortItems(mtpScan.Items, _sortField, _sortAscending);
                ApplyFilterToVisibleItems();
                if (_allFolderItems.Count == 0 && string.IsNullOrEmpty(PortableDeviceService.GetParentPath(path)))
                {
                    ShowEmptyState("휴대폰 저장 공간이 잠겨 있어요", "스마트폰 잠금을 해제하고 화면에서 '파일 전송(MTP) 허용'을 누른 뒤 다시 확인해 주세요.", true);
                    _emptyActionBtn.Content = "다시 확인하기 (F5)";
                }

                _speedBadgeText.Text = string.Format("USB MTP {0:0.0} ms", mtpScan.ElapsedMs);
                UpdateStatusBarSelection();
                UpdateInspector();
                return;
            }

            StartWatchingDirectory(path);

            DirectoryScanResult scan = FileService.EnumerateDirectoryFast(path, _settings.ShowHiddenFiles);

            if (!string.IsNullOrEmpty(scan.ErrorMessage))
            {
                _allFolderItems = new List<FileItem>();
                _visibleItems.Clear();
                ShowEmptyState("폴더를 열 수 없어요", scan.ErrorMessage, false);
                _speedBadgeText.Text = string.Format("스캔 {0:0.0} ms", scan.ElapsedMs);
                UpdateStatusBarSelection();
                UpdateInspector();
                return;
            }

            ApplyTagsToItems(scan.Items);
            _allFolderItems = FileService.SortItems(scan.Items, _sortField, _sortAscending);
            ApplyFilterToVisibleItems();

            _speedBadgeText.Text = string.Format("스캔 {0:0.0} ms", scan.ElapsedMs);
            UpdateStatusBarSelection();
            UpdateInspector();

            LoadVisibleThumbnailsAsync();
        }

        private void ApplyFilterToVisibleItems()
        {
            string q = (_searchBox.Text ?? "").Trim();
            _visibleItems.Clear();

            IEnumerable<FileItem> source = _allFolderItems;
            if (_categoryFilter != CategoryFilter.All)
            {
                source = source.Where(delegate(FileItem f) { return FileService.MatchesCategoryFilter(f, _categoryFilter); });
            }
            if (!string.IsNullOrEmpty(q) && !_isDeepSearchActive)
            {
                source = source.Where(delegate(FileItem f) { return f.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0; });
            }

            foreach (FileItem item in source) _visibleItems.Add(item);

            if (_visibleItems.Count == 0)
            {
                if (!string.IsNullOrEmpty(q))
                {
                    ShowEmptyState("일치하는 파일이 없어요", "'" + q + "' 결과를 현재 폴더에서 찾지 못했어요.", true);
                    _emptyActionBtn.Content = "하위 폴더 전체 검색";
                }
                else if (_categoryFilter != CategoryFilter.All)
                {
                    ShowEmptyState("선택한 유형의 항목이 없어요", "전체 보기로 돌아가면 모든 항목을 볼 수 있어요.", true);
                    _emptyActionBtn.Content = "전체 보기";
                }
                else
                {
                    ShowEmptyState("폴더가 비어 있어요", "새 폴더를 만들거나 파일을 끌어다 놓아 보세요.", true);
                    _emptyActionBtn.Content = "새 폴더 만들기";
                }
            }
            else
            {
                _emptyStateOverlay.Visibility = Visibility.Collapsed;
            }

            UpdateStatusBarSelection();
        }

        private void ShowEmptyState(string title, string sub, bool showAction)
        {
            _emptyTitleText.Text = title;
            _emptySubText.Text = sub;
            _emptyActionBtn.Visibility = showAction ? Visibility.Visible : Visibility.Collapsed;
            _emptyStateOverlay.Visibility = Visibility.Visible;
        }

        // ============================================================
        // Breadcrumbs, Search & Sidebar
        // ============================================================
        private void RenderBreadcrumbs(string path)
        {
            _breadcrumbPanel.Children.Clear();
            if (string.IsNullOrEmpty(path)) return;

            if (path == THIS_PC_PATH)
            {
                Button pcBtn = new Button { Content = "내 PC", FontWeight = FontWeights.SemiBold };
                pcBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
                pcBtn.SetResourceReference(Button.ForegroundProperty, "TextPrimary");
                _breadcrumbPanel.Children.Add(pcBtn);
                return;
            }

            if (PortableDeviceService.IsMtpPath(path))
            {
                List<Tuple<string, string>> chain = PortableDeviceService.GetBreadcrumbChain(path);
                for (int i = 0; i < chain.Count; i++)
                {
                    string targetPath = chain[i].Item2;
                    bool isLast = (i == chain.Count - 1);
                    Button segBtn = new Button
                    {
                        Content = chain[i].Item1,
                        FontWeight = isLast ? FontWeights.SemiBold : FontWeights.Normal
                    };
                    segBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
                    if (isLast) segBtn.SetResourceReference(Button.ForegroundProperty, "TextPrimary");
                    segBtn.Click += delegate { SetActivePane(false); NavigateTo(targetPath); };
                    _breadcrumbPanel.Children.Add(segBtn);

                    if (!isLast)
                    {
                        UIElement sep = CreateGlyph("chevronRight", 10, null, 1.7);
                        ((FrameworkElement)sep).Margin = new Thickness(1, 0, 1, 0);
                        ((FrameworkElement)sep).Opacity = 0.45;
                        ((FrameworkElement)sep).VerticalAlignment = VerticalAlignment.Center;
                        _breadcrumbPanel.Children.Add(sep);
                    }
                }
                return;
            }

            string trimmed = path.TrimEnd('\\');
            string[] parts = trimmed.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            string cumulative = "";

            for (int i = 0; i < parts.Length; i++)
            {
                cumulative = (i == 0) ? parts[0] + "\\" : System.IO.Path.Combine(cumulative, parts[i]);
                string targetPath = cumulative;
                bool isLast = (i == parts.Length - 1);

                Button segBtn = new Button
                {
                    Content = parts[i],
                    FontWeight = isLast ? FontWeights.SemiBold : FontWeights.Normal
                };
                segBtn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");
                if (isLast) segBtn.SetResourceReference(Button.ForegroundProperty, "TextPrimary");
                segBtn.Click += delegate { SetActivePane(false); NavigateTo(targetPath); };
                _breadcrumbPanel.Children.Add(segBtn);

                if (!isLast)
                {
                    UIElement sep = CreateGlyph("chevronRight", 10, null, 1.7);
                    ((FrameworkElement)sep).Margin = new Thickness(1, 0, 1, 0);
                    ((FrameworkElement)sep).Opacity = 0.45;
                    ((FrameworkElement)sep).VerticalAlignment = VerticalAlignment.Center;
                    _breadcrumbPanel.Children.Add(sep);
                }
            }
        }

        private void EnterPathEditMode()
        {
            if (_activeTab == null) return;
            _breadcrumbPanel.Visibility = Visibility.Collapsed;
            _pathInputBox.Text = _activeTab.CurrentPath;
            _pathInputBox.Visibility = Visibility.Visible;
            _breadcrumbContainer.SetResourceReference(Border.BackgroundProperty, "BgInputFocus");
            _breadcrumbContainer.SetResourceReference(Border.BorderBrushProperty, "AccentBlue");
            _pathInputBox.Focus();
            _pathInputBox.SelectAll();
        }

        private void ExitPathEditMode()
        {
            _pathInputBox.Visibility = Visibility.Collapsed;
            _breadcrumbPanel.Visibility = Visibility.Visible;
            _breadcrumbContainer.SetResourceReference(Border.BackgroundProperty, "BgInput");
            _breadcrumbContainer.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
        }

        private void OnPathInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                string typed = _pathInputBox.Text.Trim();
                ExitPathEditMode();
                SetActivePane(false);
                NavigateTo(typed);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ExitPathEditMode();
                _fileListBox.Focus();
                e.Handled = true;
            }
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            string text = _searchBox.Text ?? "";
            bool hasText = !string.IsNullOrEmpty(text);
            _searchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            _clearSearchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
            _deepSearchPillBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;

            _isDeepSearchActive = false;
            if (_searchCts != null) { _searchCts.Cancel(); _searchCts = null; }
            ApplyFilterToVisibleItems();
        }

        private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(_searchBox.Text))
            {
                TriggerDeepSearch();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ClearSearch();
                _fileListBox.Focus();
                e.Handled = true;
            }
        }

        private async void TriggerDeepSearch()
        {
            if (_activeTab == null) return;
            string query = (_searchBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(query)) return;

            if (_searchCts != null) _searchCts.Cancel();
            _searchCts = new CancellationTokenSource();
            CancellationToken ct = _searchCts.Token;

            _isDeepSearchActive = true;
            _speedBadgeText.Text = "하위 폴더 검색 중...";

            try
            {
                DirectoryScanResult res = await FileService.DeepSearchAsync(_activeTab.CurrentPath, query, _settings.ShowHiddenFiles, ct, 600);
                if (ct.IsCancellationRequested) return;

                ApplyTagsToItems(res.Items);
                List<FileItem> sorted = FileService.SortItems(res.Items, _sortField, _sortAscending);
                _visibleItems.Clear();
                foreach (FileItem item in sorted) _visibleItems.Add(item);

                if (_visibleItems.Count == 0)
                {
                    ShowEmptyState("하위 폴더에도 결과가 없어요", "'" + query + "' 와 일치하는 항목을 찾지 못했어요.", false);
                }
                else _emptyStateOverlay.Visibility = Visibility.Collapsed;

                _speedBadgeText.Text = string.Format("전체 검색 {0:0} ms ({1}건)", res.ElapsedMs, _visibleItems.Count);
                UpdateStatusBarSelection();
                if (_viewMode == ViewMode.Grid) LoadVisibleThumbnailsAsync();
            }
            catch { }
        }

        private void ClearSearch()
        {
            _searchBox.Text = "";
            _isDeepSearchActive = false;
            if (_searchCts != null) { _searchCts.Cancel(); _searchCts = null; }
            ApplyFilterToVisibleItems();
        }

        private void ClearSearchStateOnly()
        {
            if (_searchBox != null && !string.IsNullOrEmpty(_searchBox.Text)) _searchBox.Text = "";
            _isDeepSearchActive = false;
        }

        private async void RefreshSidebar()
        {
            _sidebarFavoritesPanel.Children.Clear();
            foreach (SidebarLocation loc in FileService.GetFavoriteLocations(_settings.PinnedFolders))
            {
                _sidebarFavoritesPanel.Children.Add(CreateSidebarLocationButton(loc));
            }

            _sidebarDrivesPanel.Children.Clear();
            foreach (SidebarLocation drv in FileService.GetDriveLocations())
            {
                _sidebarDrivesPanel.Children.Add(CreateSidebarDriveCard(drv));
            }

            try
            {
                List<PortableDeviceInfo> devices = await PortableDeviceService.GetConnectedDevicesAsync();
                Dispatcher.Invoke(new Action(delegate
                {
                    _connectedDevices = devices;
                    _sidebarDevicesPanel.Children.Clear();
                    if (devices.Count > 0)
                    {
                        _sidebarDevicesHeader.Visibility = Visibility.Visible;
                        _sidebarDevicesPanel.Visibility = Visibility.Visible;
                        foreach (PortableDeviceInfo dev in devices)
                        {
                            _sidebarDevicesPanel.Children.Add(CreateSidebarDeviceCard(dev));
                        }
                    }
                    else
                    {
                        _sidebarDevicesHeader.Visibility = Visibility.Collapsed;
                        _sidebarDevicesPanel.Visibility = Visibility.Collapsed;
                    }
                    if (_activeTab != null) HighlightActiveSidebarItem(_activeTab.CurrentPath);
                }));
            }
            catch { }

            if (_activeTab != null)
            {
                Dispatcher.Invoke(new Action(delegate { HighlightActiveSidebarItem(_activeTab.CurrentPath); }));
            }
        }

        private Button CreateSidebarDeviceCard(PortableDeviceInfo dev)
        {
            Button btn = new Button
            {
                Tag = dev.ShellPath,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 1, 0, 3),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement icon = CreateGlyph("phone", 15, null, 1.65);
            ((FrameworkElement)icon).Margin = new Thickness(0, 0, 9, 0);
            ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(icon, 0);
            row.Children.Add(icon);

            StackPanel textSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock nameLbl = new TextBlock
            {
                Text = dev.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            nameLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            textSp.Children.Add(nameLbl);

            TextBlock subLbl = new TextBlock
            {
                Text = dev.TypeLabel + " · USB",
                FontSize = 11
            };
            subLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            textSp.Children.Add(subLbl);
            Grid.SetColumn(textSp, 1);
            row.Children.Add(textSp);

            Ellipse connDot = new Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            connDot.SetResourceReference(Ellipse.FillProperty, "AccentSuccess");
            Grid.SetColumn(connDot, 2);
            row.Children.Add(connDot);

            Border wrap = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6, 10, 6), Background = Brushes.Transparent, Child = row };
            btn.Content = wrap;
            btn.Template = CreateCleanBorderButtonTemplate(wrap.CornerRadius);
            btn.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
            btn.Click += delegate { NavigateTo(dev.ShellPath); };
            return btn;
        }

        private Button CreateSidebarLocationButton(SidebarLocation loc)
        {
            Button btn = new Button
            {
                Tag = loc.Path,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };

            // Windows 11 Fluent 3px left vertical accent indicator + content
            Grid rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border accentPill = new Border
            {
                Name = "FluentAccentPill",
                Width = 3,
                Height = 16,
                CornerRadius = new CornerRadius(1.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Hidden
            };
            accentPill.SetResourceReference(Border.BackgroundProperty, "AccentBlue");
            Grid.SetColumn(accentPill, 0);
            rowGrid.Children.Add(accentPill);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            UIElement icon = CreateGlyph(loc.IconKey, 15, null, 1.65);
            ((FrameworkElement)icon).Margin = new Thickness(2, 0, 10, 0);
            ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(icon);

            TextBlock lbl = new TextBlock
            {
                Text = loc.Label,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            row.Children.Add(lbl);
            Grid.SetColumn(row, 1);
            rowGrid.Children.Add(row);

            Border wrap = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 5.5, 10, 5.5), Background = Brushes.Transparent, Child = rowGrid };
            btn.Content = wrap;
            btn.Template = CreateCleanBorderButtonTemplate(wrap.CornerRadius);
            btn.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
            btn.Click += delegate { NavigateTo(loc.Path); };

            if (loc.IsPinned)
            {
                ContextMenu cm = new ContextMenu();
                MenuItem unpin = new MenuItem { Header = "즐겨찾기에서 고정 해제" };
                unpin.Click += delegate
                {
                    _settings.PinnedFolders.RemoveAll(delegate(string p) { return string.Equals(p, loc.Path, StringComparison.OrdinalIgnoreCase); });
                    FileService.SaveSettings(_settings);
                    RefreshSidebar();
                    ShowToast("고정을 해제했어요");
                };
                cm.Items.Add(unpin);
                btn.ContextMenu = cm;
            }

            return btn;
        }

        private Button CreateSidebarDriveCard(SidebarLocation drv)
        {
            Button btn = new Button
            {
                Tag = drv.Path,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 2, 0, 4),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };

            StackPanel stack = new StackPanel();
            StackPanel topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            UIElement icon = CreateGlyph("drive", 15, null, 1.65);
            ((FrameworkElement)icon).Margin = new Thickness(0, 0, 8, 0);
            ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Center;
            topRow.Children.Add(icon);

            TextBlock lbl = new TextBlock
            {
                Text = drv.Label,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            topRow.Children.Add(lbl);
            stack.Children.Add(topRow);

            Border track = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0, 0, 0, 5), ClipToBounds = true };
            track.SetResourceReference(Border.BackgroundProperty, "DriveBarTrack");

            Grid barGrid = new Grid();
            double pct = Math.Max(0.03, Math.Min(1.0, drv.UsedRatio));
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1.0 - pct), GridUnitType.Star) });

            Border fill = new Border { CornerRadius = new CornerRadius(2.5) };
            fill.SetResourceReference(Border.BackgroundProperty, drv.UsedRatio > 0.90 ? "AccentDanger" : (drv.UsedRatio > 0.80 ? "AccentWarning" : "AccentBlue"));
            Grid.SetColumn(fill, 0);
            barGrid.Children.Add(fill);
            track.Child = barGrid;
            stack.Children.Add(track);

            TextBlock sub = new TextBlock { Text = drv.Subtitle, FontSize = 11 };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            stack.Children.Add(sub);

            Border wrap = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6.5, 10, 6.5), Background = Brushes.Transparent, Child = stack };
            btn.Content = wrap;
            btn.Template = CreateCleanBorderButtonTemplate(wrap.CornerRadius);
            btn.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
            btn.Click += delegate { NavigateTo(drv.Path); };
            return btn;
        }

        private Button CreateSimpleSidebarAction(string label, string iconKey)
        {
            Button btn = new Button
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            UIElement icon = CreateGlyph(iconKey, 14, null, 1.6);
            ((FrameworkElement)icon).Margin = new Thickness(0, 0, 10, 0);
            ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(icon);

            TextBlock lbl = new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            row.Children.Add(lbl);

            Border wrap = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5.5, 10, 5.5), Background = Brushes.Transparent, Child = row };
            btn.Content = wrap;
            btn.Template = CreateCleanBorderButtonTemplate(wrap.CornerRadius);
            btn.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
            return btn;
        }

        private ControlTemplate CreateCleanBorderButtonTemplate(CornerRadius cornerRadius)
        {
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "RootBd";
            bd.SetValue(Border.CornerRadiusProperty, cornerRadius);
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            tpl.VisualTree = bd;
            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("BgHover"), "RootBd"));
            tpl.Triggers.Add(hover);
            return tpl;
        }

        private void HighlightActiveSidebarItem(string currentPath)
        {
            ApplySingleSidebarHighlight(_thisPcSidebarBtn, currentPath);
            UpdateSidebarGroupHighlight(_sidebarFavoritesPanel, currentPath);
            UpdateSidebarGroupHighlight(_sidebarDevicesPanel, currentPath);
            UpdateSidebarGroupHighlight(_sidebarDrivesPanel, currentPath);
        }

        private void ApplySingleSidebarHighlight(Button btn, string currentPath)
        {
            if (btn == null) return;
            string tag = btn.Tag as string;
            if (tag == null) return;
            string normCurrent = (currentPath ?? "").TrimEnd('\\');
            bool active = string.Equals(tag.TrimEnd('\\'), normCurrent, StringComparison.OrdinalIgnoreCase);

            if (active)
            {
                btn.SetResourceReference(Button.BackgroundProperty, "BgSidebarActive");
                btn.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
            }

            // Toggle Windows 11 3px Fluent left accent pill if present
            Border wrap = btn.Content as Border;
            if (wrap != null && wrap.Child is Grid)
            {
                Grid g = (Grid)wrap.Child;
                if (g.Children.Count > 0 && g.Children[0] is Border)
                {
                    Border pill = (Border)g.Children[0];
                    if (pill.Name == "FluentAccentPill")
                    {
                        pill.Visibility = active ? Visibility.Visible : Visibility.Hidden;
                    }
                }
            }
        }

        private void UpdateSidebarGroupHighlight(StackPanel panel, string currentPath)
        {
            if (panel == null) return;
            foreach (UIElement el in panel.Children)
            {
                Button btn = el as Button;
                if (btn != null) ApplySingleSidebarHighlight(btn, currentPath);
            }
        }

        // ============================================================
        // Core File Operations
        // ============================================================
        private List<FileItem> GetSelectedItems()
        {
            List<FileItem> list = new List<FileItem>();
            foreach (object o in _fileListBox.SelectedItems)
            {
                FileItem fi = o as FileItem;
                if (fi != null) list.Add(fi);
            }
            return list;
        }

        private async void OpenItem(FileItem item)
        {
            if (item == null) return;
            if (item.IsDirectory)
            {
                NavigateTo(item.FullPath);
            }
            else if (_activeTab != null && PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
            {
                ShowToast("기기에서 파일을 여는 중...");
                string localCopy = await PortableDeviceService.CopySingleMtpFileToTempAsync(_activeTab.CurrentPath, item.Name);
                if (!string.IsNullOrEmpty(localCopy)) LaunchFile(localCopy);
                else ShowToast("기기에서 파일을 불러올 수 없어요");
            }
            else if (string.Equals(item.Extension, ".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string targetFolder = FileService.ResolveShortcutTargetFolder(item.FullPath);
                if (!string.IsNullOrEmpty(targetFolder))
                {
                    if (Directory.Exists(targetFolder)) NavigateTo(targetFolder);
                    else ShowToast("바로가기 대상 폴더를 찾을 수 없어요: " + targetFolder);
                }
                else
                {
                    LaunchFile(item.FullPath);
                }
            }
            else
            {
                LaunchFile(item.FullPath);
            }
        }

        private void LaunchFile(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { ShowToast("파일을 열 수 없어요: " + ex.Message); }
        }

        private void CopyOrCutSelected(bool isCut)
        {
            List<FileItem> sel = GetSelectedItems();
            if (sel.Count == 0) return;

            foreach (FileItem f in _allFolderItems) f.IsCut = false;
            if (isCut) { foreach (FileItem f in sel) f.IsCut = true; }

            FileService.SetClipboardFiles(sel.Select(delegate(FileItem x) { return x.FullPath; }), isCut);
            ShowToast(string.Format("{0}개 항목을 {1}", sel.Count, isCut ? "잘라냈어요" : "복사했어요"));
        }

        private async void PasteIntoCurrent()
        {
            if (_activeTab == null) return;
            bool isCut;
            List<string> files = FileService.GetClipboardFiles(out isCut);
            if (files.Count == 0) return;

            string destDir = _activeTab.CurrentPath;
            try
            {
                int count = 0;
                if (PortableDeviceService.IsMtpPath(destDir))
                {
                    ShowToast("기기로 파일 전송 중...");
                    count = await PortableDeviceService.CopyLocalFilesToMtpAsync(files, destDir);
                }
                else
                {
                    count = await Task.Run(delegate { return FileService.PasteFiles(files, destDir, isCut); });
                }
                if (count > 0)
                {
                    if (isCut && !PortableDeviceService.IsMtpPath(destDir)) Clipboard.Clear();
                    ReloadCurrentDirectory(false);
                    ShowToast(string.Format("{0}개 항목을 {1}", count, isCut ? "이동했어요" : "붙여넣었어요"));
                }
            }
            catch (Exception ex) { ShowToast("붙여넣기 실패: " + ex.Message); }
        }

        private async void PromptNewFolder()
        {
            if (_activeTab == null) return;
            string name = TossDialogs.ShowInputDialog(this, "새 폴더 만들기", "현재 폴더에 만들 새 폴더 이름을 입력해 주세요.", "새 폴더", "만들기", false);
            if (string.IsNullOrWhiteSpace(name)) return;

            try
            {
                if (PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
                {
                    await PortableDeviceService.CreateFolderInMtpAsync(_activeTab.CurrentPath, name);
                    ReloadCurrentDirectory(false);
                    ShowToast("기기에 새 폴더를 만들었어요");
                    return;
                }
                string full = FileService.GetUniquePath(System.IO.Path.Combine(_activeTab.CurrentPath, name), true);
                Directory.CreateDirectory(full);
                _undoStack.Push(new UndoEntry
                {
                    Description = "새 폴더 만들기",
                    UndoAction = delegate { if (Directory.Exists(full) && Directory.GetFileSystemEntries(full).Length == 0) Directory.Delete(full); }
                });
                ReloadCurrentDirectory(false);
                ShowToast("새 폴더를 만들었어요");
            }
            catch (Exception ex) { ShowToast("폴더 생성 실패: " + ex.Message); }
        }

        private void PromptNewTextFile()
        {
            if (_activeTab == null) return;
            string name = TossDialogs.ShowInputDialog(this, "새 텍스트 파일", "만들 파일 이름을 입력해 주세요.", "새 문서.txt", "만들기", true);
            if (string.IsNullOrWhiteSpace(name)) return;

            try
            {
                string full = FileService.GetUniquePath(System.IO.Path.Combine(_activeTab.CurrentPath, name), false);
                File.WriteAllText(full, "");
                ReloadCurrentDirectory(false);
                ShowToast("새 파일을 만들었어요");
            }
            catch (Exception ex) { ShowToast("파일 생성 실패: " + ex.Message); }
        }

        private void PromptRenameSelected()
        {
            List<FileItem> sel = GetSelectedItems();
            if (sel.Count > 1)
            {
                PromptBatchRename(sel);
                return;
            }
            if (sel.Count != 1) return;
            FileItem item = sel[0];

            string newName = TossDialogs.ShowInputDialog(this, "이름 바꾸기", "새로운 이름을 입력해 주세요.", item.Name, "변경하기", !item.IsDirectory);
            if (string.IsNullOrWhiteSpace(newName) || string.Equals(newName, item.Name, StringComparison.Ordinal)) return;

            try
            {
                string dir = System.IO.Path.GetDirectoryName(item.FullPath);
                string oldPath = item.FullPath;
                string newPath = System.IO.Path.Combine(dir, newName);
                bool isDir = item.IsDirectory;
                if (isDir) Directory.Move(oldPath, newPath);
                else File.Move(oldPath, newPath);

                _undoStack.Push(new UndoEntry
                {
                    Description = "이름 바꾸기",
                    UndoAction = delegate
                    {
                        if (isDir && Directory.Exists(newPath)) Directory.Move(newPath, oldPath);
                        else if (!isDir && File.Exists(newPath)) File.Move(newPath, oldPath);
                    }
                });

                ReloadCurrentDirectory(false);
                ShowToast("이름을 바꿨어요");
            }
            catch (Exception ex) { ShowToast("이름 변경 실패: " + ex.Message); }
        }

        private async void DeleteSelected(bool permanent)
        {
            List<FileItem> sel = GetSelectedItems();
            if (sel.Count == 0) return;

            if (permanent)
            {
                string targetLabel = sel.Count == 1 ? "'" + sel[0].Name + "'" : sel.Count + "개 항목";
                bool ok = TossDialogs.ShowConfirmDialog(this, "완전히 삭제할까요?", targetLabel + "을(를) 영구적으로 삭제하면 복구할 수 없어요.", "영구 삭제", true);
                if (!ok) return;
            }

            try
            {
                if (_activeTab != null && PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
                {
                    foreach (FileItem fi in sel)
                    {
                        await PortableDeviceService.DeleteMtpItemAsync(_activeTab.CurrentPath, fi.Name);
                    }
                    ReloadCurrentDirectory(false);
                    ShowToast(string.Format("기기에서 {0}개 항목 삭제를 요청했어요", sel.Count));
                    return;
                }
                int count = await Task.Run(delegate { return FileService.DeleteItems(sel, permanent); });
                ReloadCurrentDirectory(false);
                ShowToast(permanent ? string.Format("{0}개 항목을 영구 삭제했어요", count) : string.Format("{0}개 항목을 휴지통으로 보냈어요", count));
            }
            catch (Exception ex) { ShowToast("삭제 실패: " + ex.Message); }
        }

        private void PinFolderToSidebar(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;
            bool exists = _settings.PinnedFolders.Any(delegate(string p) { return string.Equals(p, folderPath, StringComparison.OrdinalIgnoreCase); });
            if (!exists)
            {
                _settings.PinnedFolders.Add(folderPath);
                FileService.SaveSettings(_settings);
                RefreshSidebar();
                ShowToast("사이드바 즐겨찾기에 고정했어요");
            }
            else ShowToast("이미 즐겨찾기에 고정되어 있어요");
        }

        private void CreateDesktopShortcutForItems(List<FileItem> items)
        {
            if (items == null || items.Count == 0) return;
            int created = 0;
            bool hasDir = false;
            try
            {
                foreach (FileItem fi in items)
                {
                    if (PortableDeviceService.IsMtpPath(fi.FullPath)) continue;
                    if (fi.IsDirectory) hasDir = true;
                    FileService.CreateDesktopShortcut(fi.FullPath, null, fi.Name, fi.IsDirectory);
                    created++;
                }
                if (created > 0)
                {
                    ShowToast(hasDir
                        ? (created == 1 ? "SwiftFinder로 열리는 바탕화면 바로가기를 만들었어요" : string.Format("바탕화면에 바로가기 {0}개를 만들었어요 (폴더는 SwiftFinder로 열림)", created))
                        : (created == 1 ? "바탕화면에 바로가기를 만들었어요" : string.Format("바탕화면에 바로가기 {0}개를 만들었어요", created)));
                }
            }
            catch (Exception ex) { ShowToast("바로가기 생성 실패: " + ex.Message); }
        }

        private void CreateSelfDesktopShortcut()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                FileService.CreateDesktopShortcut(exePath, "SwiftFinder", "SwiftFinder - 초경량 네이티브 Windows 파일 탐색기", false);
                ShowToast("바탕화면에 SwiftFinder 바로가기를 만들었어요");
            }
            catch (Exception ex) { ShowToast("바로가기 생성 실패: " + ex.Message); }
        }

        private void OpenTerminalAtCurrent()
        {
            if (_activeTab == null || !Directory.Exists(_activeTab.CurrentPath)) return;
            try
            {
                Process.Start(new ProcessStartInfo("powershell.exe") { WorkingDirectory = _activeTab.CurrentPath, UseShellExecute = true });
            }
            catch { }
        }

        private void ShowNativeProperties(string path)
        {
            WindowInteropHelper helper = new WindowInteropHelper(this);
            NativeWin32.ShowFileProperties(path, helper.Handle);
        }

        // ============================================================
        // Context Menu (ZIP, Batch Rename, Tags, Dual Pane, Properties)
        // ============================================================
        private void OnFileContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            ContextMenu cm = _fileListBox.ContextMenu;
            cm.Items.Clear();

            List<FileItem> sel = GetSelectedItems();
            if (sel.Count > 0)
            {
                FileItem first = sel[0];

                AddMenuItem(cm, "열기", "Enter", delegate { OpenItem(first); });
                if (sel.Count == 1 && first.IsDirectory)
                {
                    AddMenuItem(cm, "새 탭에서 열기", "가운데 클릭", delegate { CreateNewTab(first.FullPath, true); });
                    AddMenuItem(cm, "사이드바에 고정", "", delegate { PinFolderToSidebar(first.FullPath); });
                }

                if (_settings.DualPaneEnabled)
                {
                    AddMenuItem(cm, "반대쪽 창으로 복사", "F6", delegate { TransferBetweenPanes(false); });
                }

                cm.Items.Add(new Separator());
                AddMenuItem(cm, "복사", "Ctrl+C", delegate { CopyOrCutSelected(false); });
                AddMenuItem(cm, "잘라내기", "Ctrl+X", delegate { CopyOrCutSelected(true); });
                if (Clipboard.ContainsFileDropList())
                {
                    AddMenuItem(cm, "붙여넣기", "Ctrl+V", delegate { PasteIntoCurrent(); });
                }

                // ZIP compression & extraction
                cm.Items.Add(new Separator());
                AddMenuItem(cm, "ZIP으로 압축하기", "", delegate { CompressSelectedToZip(sel); });
                if (sel.Count == 1 && !first.IsDirectory && string.Equals(first.Extension, ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    AddMenuItem(cm, "여기에 압축 풀기", "", delegate { ExtractZipItem(first, false); });
                    AddMenuItem(cm, "새 폴더에 압축 풀기", "", delegate { ExtractZipItem(first, true); });
                }

                // Color Tags
                MenuItem tagMenu = new MenuItem { Header = "태그 지정" };
                foreach (string tk in TagPalette.Keys)
                {
                    string key = tk;
                    MenuItem tm = new MenuItem { Header = "●  " + TagPalette.GetLabel(key), Foreground = TagPalette.GetBrush(key) };
                    tm.Click += delegate { SetTagForItems(sel, key); UpdateInspector(); };
                    tagMenu.Items.Add(tm);
                }
                tagMenu.Items.Add(new Separator());
                MenuItem clearTag = new MenuItem { Header = "태그 해제" };
                clearTag.Click += delegate { SetTagForItems(sel, ""); UpdateInspector(); };
                tagMenu.Items.Add(clearTag);
                cm.Items.Add(tagMenu);

                cm.Items.Add(new Separator());
                if (sel.Count == 1)
                {
                    AddMenuItem(cm, "이름 바꾸기", "F2", delegate { PromptRenameSelected(); });
                    AddMenuItem(cm, first.IsDirectory ? "바탕화면에 바로가기 (SwiftFinder로 열기)" : "바탕화면에 바로가기 만들기", "", delegate { CreateDesktopShortcutForItems(sel); });
                    AddMenuItem(cm, "경로 복사", "", delegate { Clipboard.SetText(first.FullPath); ShowToast("경로를 복사했어요"); });
                    AddMenuItem(cm, "속성", "Alt+Enter", delegate { ShowNativeProperties(first.FullPath); });
                }
                else
                {
                    AddMenuItem(cm, string.Format("일괄 이름 바꾸기 ({0}개)", sel.Count), "F2", delegate { PromptBatchRename(sel); });
                    AddMenuItem(cm, "바탕화면에 바로가기 (폴더는 SwiftFinder로 열기)", "", delegate { CreateDesktopShortcutForItems(sel); });
                }

                cm.Items.Add(new Separator());
                AddMenuItem(cm, "휴지통으로 보내기", "Del", delegate { DeleteSelected(false); });
                AddMenuItem(cm, "영구 삭제", "Shift+Del", delegate { DeleteSelected(true); });
            }
            else
            {
                AddMenuItem(cm, "새 폴더 만들기", "Ctrl+Shift+N", delegate { PromptNewFolder(); });
                AddMenuItem(cm, "새 텍스트 파일", "", delegate { PromptNewTextFile(); });
                cm.Items.Add(new Separator());
                if (Clipboard.ContainsFileDropList())
                {
                    AddMenuItem(cm, "붙여넣기", "Ctrl+V", delegate { PasteIntoCurrent(); });
                    cm.Items.Add(new Separator());
                }
                AddMenuItem(cm, "커맨드 팔레트 열기", "Ctrl+K", delegate { OpenCommandPalette(); });
                AddMenuItem(cm, "듀얼 페인 분할 보기", "Ctrl+Shift+D", delegate { ToggleDualPane(); });
                AddMenuItem(cm, "현재 폴더 고정하기", "", delegate { if (_activeTab != null) PinFolderToSidebar(_activeTab.CurrentPath); });
                AddMenuItem(cm, "현재 폴더 바탕화면에 바로가기 (SwiftFinder로 열기)", "", delegate
                {
                    if (_activeTab != null && !PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
                    {
                        try
                        {
                            FileService.CreateDesktopShortcut(_activeTab.CurrentPath, null, _activeTab.Title, true);
                            ShowToast("SwiftFinder로 열리는 바탕화면 바로가기를 만들었어요");
                        }
                        catch (Exception ex) { ShowToast("바로가기 생성 실패: " + ex.Message); }
                    }
                });
                AddMenuItem(cm, "터미널에서 열기", "", delegate { OpenTerminalAtCurrent(); });
                AddMenuItem(cm, "기본 Windows 탐색기에서 열기", "", delegate { if (_activeTab != null) Process.Start("explorer.exe", _activeTab.CurrentPath); });
                AddMenuItem(cm, "새로 고침", "F5", delegate { ReloadCurrentDirectory(true); });
            }
        }

        private void AddMenuItem(ContextMenu cm, string header, string gesture, RoutedEventHandler click)
        {
            MenuItem mi = new MenuItem { Header = header, InputGestureText = gesture };
            mi.Click += click;
            cm.Items.Add(mi);
        }

        // ============================================================
        // Keyboard, Mouse & Drag/Drop
        // ============================================================
        private void SetupKeyboardAndMouseBindings()
        {
            this.PreviewKeyDown += OnWindowPreviewKeyDown;
            this.PreviewMouseDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.XButton1) { GoBack(); e.Handled = true; }
                else if (e.ChangedButton == MouseButton.XButton2) { GoForward(); e.Handled = true; }
            };
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            bool isTyping = (_searchBox.IsKeyboardFocused || _pathInputBox.IsKeyboardFocused);
            ModifierKeys mods = Keyboard.Modifiers;

            if (mods == ModifierKeys.Control && e.Key == Key.Space)
            {
                OpenLightningSearch();
                e.Handled = true;
                return;
            }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.F)
            {
                OpenLightningSearch();
                e.Handled = true;
                return;
            }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.A)
            {
                OpenAnalyticsDashboard();
                e.Handled = true;
                return;
            }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.O)
            {
                OpenSmartOrganizer();
                e.Handled = true;
                return;
            }
            if (mods == ModifierKeys.Control && (e.Key == Key.K || e.Key == Key.P))
            {
                OpenCommandPalette();
                e.Handled = true;
                return;
            }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.D)
            {
                ToggleDualPane();
                e.Handled = true;
                return;
            }
            if (mods == ModifierKeys.Control && e.Key == Key.L) { EnterPathEditMode(); e.Handled = true; return; }
            if (mods == ModifierKeys.Control && e.Key == Key.F) { _searchBox.Focus(); _searchBox.SelectAll(); e.Handled = true; return; }
            if (mods == ModifierKeys.Control && e.Key == Key.T) { CreateNewTab(_activeTab != null ? _activeTab.CurrentPath : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), true); e.Handled = true; return; }
            if (mods == ModifierKeys.Control && e.Key == Key.W) { CloseTab(_activeTab); e.Handled = true; return; }
            if (mods == ModifierKeys.Control && e.Key == Key.Tab)
            {
                if (_tabs.Count > 1) ActivateTab(_tabs[(_tabs.IndexOf(_activeTab) + 1) % _tabs.Count]);
                e.Handled = true; return;
            }
            if (mods == ModifierKeys.Control && e.Key == Key.B) { _settings.ShowSidebar = !_settings.ShowSidebar; ApplyPanelVisibility(); e.Handled = true; return; }
            if (mods == ModifierKeys.Control && e.Key == Key.H) { ToggleHiddenFiles(); e.Handled = true; return; }
            if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.N) { PromptNewFolder(); e.Handled = true; return; }
            if (e.Key == Key.F5) { ReloadCurrentDirectory(true); e.Handled = true; return; }
            if (e.Key == Key.F6 && _settings.DualPaneEnabled) { TransferBetweenPanes((mods & ModifierKeys.Shift) != 0); e.Handled = true; return; }
            if (mods == ModifierKeys.Alt && e.SystemKey == Key.Left) { GoBack(); e.Handled = true; return; }
            if (mods == ModifierKeys.Alt && e.SystemKey == Key.Right) { GoForward(); e.Handled = true; return; }
            if (mods == ModifierKeys.Alt && e.SystemKey == Key.Up) { GoUp(); e.Handled = true; return; }

            if (isTyping) return;

            if (mods == ModifierKeys.Control && e.Key == Key.Z) { PerformUndo(); e.Handled = true; }
            else if (e.Key == Key.Space) { _settings.ShowPreviewPane = !_settings.ShowPreviewPane; ApplyPanelVisibility(); UpdateInspector(); e.Handled = true; }
            else if (e.Key == Key.Enter)
            {
                List<FileItem> sel = GetSelectedItems();
                if (sel.Count == 1)
                {
                    if (mods == ModifierKeys.Alt) ShowNativeProperties(sel[0].FullPath);
                    else OpenItem(sel[0]);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Back) { GoUp(); e.Handled = true; }
            else if (e.Key == Key.F2) { PromptRenameSelected(); e.Handled = true; }
            else if (e.Key == Key.Delete) { DeleteSelected((mods & ModifierKeys.Shift) != 0); e.Handled = true; }
            else if (mods == ModifierKeys.Control && e.Key == Key.C) { CopyOrCutSelected(false); e.Handled = true; }
            else if (mods == ModifierKeys.Control && e.Key == Key.X) { CopyOrCutSelected(true); e.Handled = true; }
            else if (mods == ModifierKeys.Control && e.Key == Key.V) { PasteIntoCurrent(); e.Handled = true; }
            else if (mods == ModifierKeys.Control && e.Key == Key.A) { _fileListBox.SelectAll(); e.Handled = true; }
        }

        private void OnFileListDoubleClick(object sender, MouseButtonEventArgs e)
        {
            FileItem clicked = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
            if (clicked != null) OpenItem(clicked);
        }

        private void OnFileListPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            SetActivePane(false);
            if (e.ChangedButton == MouseButton.Middle)
            {
                FileItem clicked = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
                if (clicked != null && clicked.IsDirectory)
                {
                    CreateNewTab(clicked.FullPath, false);
                    ShowToast("새 탭에서 열었어요");
                    e.Handled = true;
                }
                return;
            }

            if (e.ChangedButton == MouseButton.Left)
            {
                _dragStartPoint = e.GetPosition(_fileListBox);
                FileItem clicked = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
                _isDraggingSelection = (clicked != null);
                if (clicked == null && Keyboard.Modifiers == ModifierKeys.None) _fileListBox.UnselectAll();
            }
            else if (e.ChangedButton == MouseButton.Right)
            {
                FileItem clicked = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
                if (clicked == null) _fileListBox.UnselectAll();
                else if (!_fileListBox.SelectedItems.Contains(clicked))
                {
                    _fileListBox.SelectedItems.Clear();
                    _fileListBox.SelectedItems.Add(clicked);
                }
            }
        }

        private void OnFileListPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingSelection || e.LeftButton != MouseButtonState.Pressed) return;
            Point pos = e.GetPosition(_fileListBox);
            if (Math.Abs(pos.X - _dragStartPoint.X) > 10 || Math.Abs(pos.Y - _dragStartPoint.Y) > 10)
            {
                _isDraggingSelection = false;
                List<FileItem> sel = GetSelectedItems();
                if (sel.Count == 0) return;
                string[] paths = sel.Select(delegate(FileItem x) { return x.FullPath; }).ToArray();
                DragDrop.DoDragDrop(_fileListBox, new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy | DragDropEffects.Move);
            }
        }

        private void OnFileListDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) ? DragDropEffects.Move : DragDropEffects.Copy;
            }
            else e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private async void OnFileListDrop(object sender, DragEventArgs e)
        {
            if (_activeTab == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;

            bool isMove = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            string dest = _activeTab.CurrentPath;
            FileItem targetItem = FindFileItemUnderPoint(e.OriginalSource as DependencyObject);
            if (targetItem != null && targetItem.IsDirectory) dest = targetItem.FullPath;

            try
            {
                int count = 0;
                if (PortableDeviceService.IsMtpPath(dest))
                {
                    ShowToast("기기로 파일 전송 중...");
                    count = await PortableDeviceService.CopyLocalFilesToMtpAsync(dropped, dest);
                }
                else
                {
                    count = await Task.Run(delegate { return FileService.PasteFiles(dropped, dest, isMove); });
                }
                if (count > 0)
                {
                    ReloadCurrentDirectory(false);
                    ShowToast(string.Format("{0}개 항목을 {1}", count, isMove ? "이동했어요" : "복사했어요"));
                }
            }
            catch (Exception ex) { ShowToast("드래그 작업 실패: " + ex.Message); }
        }

        private FileItem FindFileItemUnderPoint(DependencyObject source)
        {
            while (source != null)
            {
                ListBoxItem lbi = source as ListBoxItem;
                if (lbi != null) return lbi.DataContext as FileItem;
                source = VisualTreeHelper.GetParent(source);
            }
            return null;
        }

        // ============================================================
        // View Mode, Sort, Theme, Watcher & Helpers
        // ============================================================
        private void SwitchViewMode(ViewMode mode)
        {
            _viewMode = mode;
            _settings.ViewModeName = mode == ViewMode.Grid ? "Grid" : "List";
            ApplyViewModeVisuals();
            if (mode == ViewMode.Grid) LoadVisibleThumbnailsAsync();
        }

        private void ApplyViewModeVisuals()
        {
            if (_viewMode == ViewMode.List)
            {
                bool compactDual = _settings.DualPaneEnabled;
                _columnHeaderBorder.Visibility = compactDual ? Visibility.Collapsed : Visibility.Visible;
                _fileListBox.ItemTemplate = compactDual ? _compactDualItemTemplate : _listItemTemplate;
                _fileListBox.ItemsPanel = _listPanelTemplate;
                _fileListBox.SetResourceReference(ListBox.ItemContainerStyleProperty, "FileListItemStyle");
                _listModeBtn.SetResourceReference(Button.BackgroundProperty, "BgPillActive");
                _listModeBtn.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
                _gridModeBtn.Background = Brushes.Transparent;
                _gridModeBtn.SetResourceReference(Button.ForegroundProperty, "TextTertiary");
            }
            else
            {
                _columnHeaderBorder.Visibility = Visibility.Collapsed;
                _fileListBox.ItemTemplate = _gridItemTemplate;
                _fileListBox.ItemsPanel = _gridPanelTemplate;
                _fileListBox.SetResourceReference(ListBox.ItemContainerStyleProperty, "FileGridItemStyle");
                _gridModeBtn.SetResourceReference(Button.BackgroundProperty, "BgPillActive");
                _gridModeBtn.SetResourceReference(Button.ForegroundProperty, "AccentBlue");
                _listModeBtn.Background = Brushes.Transparent;
                _listModeBtn.SetResourceReference(Button.ForegroundProperty, "TextTertiary");
            }
        }

        private async void LoadVisibleThumbnailsAsync()
        {
            if (_thumbCts != null) _thumbCts.Cancel();
            _thumbCts = new CancellationTokenSource();
            CancellationToken ct = _thumbCts.Token;

            // 1. Load real native Windows app icons for .lnk, .exe, .url, .ico, .msi (both List & Grid view!)
            List<FileItem> shellItems = _visibleItems
                .Where(delegate(FileItem f) { return IconFactory.NeedsNativeShellIcon(f); })
                .Take(200).ToList();

            foreach (FileItem fi in shellItems)
            {
                if (ct.IsCancellationRequested) break;
                BitmapSource shIcon = await IconFactory.LoadShellIconAsync(fi.FullPath);
                if (ct.IsCancellationRequested) break;
                if (shIcon != null)
                {
                    fi.Icon = shIcon;
                    if (_viewMode == ViewMode.Grid) fi.Thumbnail = shIcon;
                }
            }

            // 2. Load image thumbnails in Grid View
            if (_viewMode != ViewMode.Grid) return;

            List<FileItem> imageItems = _visibleItems
                .Where(delegate(FileItem f) { return !f.IsDirectory && f.Thumbnail == null && FileService.IsPreviewableImage(f.Extension); })
                .Take(120).ToList();

            foreach (FileItem fi in imageItems)
            {
                if (ct.IsCancellationRequested) break;
                BitmapSource thumb = await IconFactory.LoadThumbnailAsync(fi.FullPath, 130);
                if (ct.IsCancellationRequested) break;
                if (thumb != null) fi.Thumbnail = thumb;
            }
        }

        private void SortBy(SortField field)
        {
            if (_sortField == field) _sortAscending = !_sortAscending;
            else { _sortField = field; _sortAscending = (field == SortField.Name || field == SortField.Type); }

            _settings.SortFieldName = _sortField.ToString();
            _settings.SortAscending = _sortAscending;
            UpdateSortHeaderIndicators();

            _allFolderItems = FileService.SortItems(_allFolderItems, _sortField, _sortAscending);
            ApplyFilterToVisibleItems();
        }

        private void UpdateSortHeaderIndicators()
        {
            string arrow = _sortAscending ? " ↑" : " ↓";
            _hdrNameSort.Text = _sortField == SortField.Name ? arrow : "";
            _hdrDateSort.Text = _sortField == SortField.Modified ? arrow : "";
            _hdrTypeSort.Text = _sortField == SortField.Type ? arrow : "";
            _hdrSizeSort.Text = _sortField == SortField.Size ? arrow : "";
        }

        private void ToggleHiddenFiles()
        {
            _settings.ShowHiddenFiles = !_settings.ShowHiddenFiles;
            _hiddenToggleBtn.Content = _settings.ShowHiddenFiles ? "숨김 표시 ON" : "숨김 표시 OFF";
            ReloadCurrentDirectory(false);
            ShowToast(_settings.ShowHiddenFiles ? "숨김 항목을 표시해요" : "숨김 항목을 숨겼어요");
        }

        private void ToggleTheme()
        {
            _settings.IsDarkMode = !_settings.IsDarkMode;
            ThemeManager.ApplyTheme(Application.Current.Resources, _settings.IsDarkMode);
            NativeWin32.ApplyWindowDwmAttributes(this, _settings.IsDarkMode);
            _themeBtn.Content = CreateGlyph(_settings.IsDarkMode ? "sun" : "moon", 15, null, 1.65);
            ShowToast(_settings.IsDarkMode ? "다크 모드로 전환했어요" : "라이트 모드로 전환했어요");
        }

        private void ApplyPanelVisibility()
        {
            _sidebarCol.Width = _settings.ShowSidebar ? new GridLength(224) : new GridLength(0);
            _sidebarBorder.Visibility = _settings.ShowSidebar ? Visibility.Visible : Visibility.Collapsed;

            _inspectorCol.Width = _settings.ShowPreviewPane ? new GridLength(286) : new GridLength(0);
            _inspectorBorder.Visibility = _settings.ShowPreviewPane ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateNavigationButtons()
        {
            if (_activeTab == null) return;
            _backBtn.IsEnabled = _activeTab.BackStack.Count > 0;
            _forwardBtn.IsEnabled = _activeTab.ForwardStack.Count > 0;
            if (PortableDeviceService.IsMtpPath(_activeTab.CurrentPath))
            {
                _upBtn.IsEnabled = !string.IsNullOrEmpty(PortableDeviceService.GetParentPath(_activeTab.CurrentPath));
            }
            else
            {
                _upBtn.IsEnabled = Directory.GetParent(_activeTab.CurrentPath.TrimEnd('\\')) != null;
            }
        }

        private void UpdateStatusBarSelection()
        {
            UpdateCommandBarStates();
            if (_activeTab != null && _activeTab.CurrentPath == THIS_PC_PATH)
            {
                _statusLeftText.Text = "내 PC · 드라이브 및 연결된 기기";
                return;
            }
            List<FileItem> sel = GetSelectedItems();
            if (sel.Count == 0)
            {
                _statusLeftText.Text = string.Format("항목 {0}개", _visibleItems.Count);
            }
            else
            {
                long bytes = 0; bool hasFile = false;
                foreach (FileItem f in sel) { if (!f.IsDirectory) { bytes += f.Size; hasFile = true; } }
                _statusLeftText.Text = hasFile
                    ? string.Format("항목 {0}개 중 {1}개 선택됨 ({2})", _visibleItems.Count, sel.Count, FileItem.FormatBytes(bytes))
                    : string.Format("항목 {0}개 중 {1}개 선택됨", _visibleItems.Count, sel.Count);
            }
        }

        private void SetupWatcherTimer()
        {
            _watcherDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            _watcherDebounce.Tick += delegate
            {
                _watcherDebounce.Stop();
                if (!_isDeepSearchActive && string.IsNullOrEmpty(_activeTagFilter) && _activeTab != null && !PortableDeviceService.IsMtpPath(_activeTab.CurrentPath) && Directory.Exists(_activeTab.CurrentPath))
                {
                    LoadDirectory(_activeTab.CurrentPath, true);
                }
            };

            _deviceChangeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
            _deviceChangeDebounce.Tick += delegate
            {
                _deviceChangeDebounce.Stop();
                RefreshSidebar();
            };
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_DEVICECHANGE = 0x0219;
            if (msg == WM_DEVICECHANGE)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _deviceChangeDebounce.Stop();
                    _deviceChangeDebounce.Start();
                }));
            }
            return IntPtr.Zero;
        }

        private void StartWatchingDirectory(string path)
        {
            StopWatching();
            try
            {
                _watcher = new FileSystemWatcher(path)
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = true
                };
                FileSystemEventHandler onChange = delegate { Dispatcher.BeginInvoke(new Action(delegate { _watcherDebounce.Stop(); _watcherDebounce.Start(); })); };
                RenamedEventHandler onRename = delegate { Dispatcher.BeginInvoke(new Action(delegate { _watcherDebounce.Stop(); _watcherDebounce.Start(); })); };
                _watcher.Created += onChange;
                _watcher.Deleted += onChange;
                _watcher.Renamed += onRename;
            }
            catch { }
        }

        private void StopWatching()
        {
            if (_watcher != null)
            {
                try { _watcher.EnableRaisingEvents = false; _watcher.Dispose(); } catch { }
                _watcher = null;
            }
        }

        private void CancelSearchAndThumbs()
        {
            if (_searchCts != null) { _searchCts.Cancel(); _searchCts = null; }
            if (_thumbCts != null) { _thumbCts.Cancel(); _thumbCts = null; }
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            _rootOuterBorder.Margin = (this.WindowState == WindowState.Maximized) ? new Thickness(7) : new Thickness(0);
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            StopWatching();
            CancelSearchAndThumbs();
            if (this.WindowState == WindowState.Normal)
            {
                _settings.WindowWidth = this.Width;
                _settings.WindowHeight = this.Height;
            }
            FileService.SaveSettings(_settings);
        }

        private UIElement CreateGlyph(string key, double size, Brush overrideBrush, double strokeThickness)
        {
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(IconFactory.GetGlyphData(key)),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size
            };
            if (overrideBrush != null) p.Stroke = overrideBrush;
            else
            {
                p.SetBinding(System.Windows.Shapes.Path.StrokeProperty, new Binding("Foreground")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
                });
            }
            return p;
        }

        private Button CreateToolbarBtn(string iconKey, string tooltip)
        {
            Button btn = new Button
            {
                ToolTip = tooltip,
                Margin = new Thickness(1, 0, 1, 0),
                Content = CreateGlyph(iconKey, 15, null, 1.65)
            };
            btn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            return btn;
        }

        private Button CreateSegmentBtn(string iconKey, string tooltip)
        {
            Button btn = new Button
            {
                Width = 30,
                Height = 28,
                ToolTip = tooltip,
                Content = CreateGlyph(iconKey, 14, null, 1.65)
            };
            btn.SetResourceReference(Button.StyleProperty, "ToolbarIconButton");
            return btn;
        }

        private UIElement CreateVerticalDivider()
        {
            Border div = new Border { Width = 1, Height = 16, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            div.SetResourceReference(Border.BackgroundProperty, "BorderDefault");
            return div;
        }

        private TextBlock CreateSidebarSectionHeader(string title)
        {
            TextBlock tb = new TextBlock { Text = title, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 4, 0, 5) };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            return tb;
        }

        private UIElement CreateColumnHeaderButton(string title, SortField field, HorizontalAlignment align, out TextBlock sortIndicator)
        {
            Button btn = new Button
            {
                HorizontalAlignment = align,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 4, 4, 4),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };
            btn.SetResourceReference(Button.StyleProperty, "BreadcrumbButton");

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock lbl = new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
            sp.Children.Add(lbl);

            sortIndicator = new TextBlock { Text = "", FontSize = 11, FontWeight = FontWeights.Bold };
            sortIndicator.SetResourceReference(TextBlock.ForegroundProperty, "AccentBlue");
            sp.Children.Add(sortIndicator);

            btn.Content = sp;
            btn.Click += delegate { SortBy(field); };
            return btn;
        }
    }
}
