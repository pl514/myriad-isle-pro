using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace IslandShot
{
    // 点任务栏左边"四块方块"弹出来的大面板：搜索 + 已固定 + 正在运行。
    // 独立窗口（主窗只有 1000x440，装不下这么大的面板）。
    // 外观跟着皮肤走：原皮 = 任务栏条拉长（22 圆角 + 细白描边）；
    // 赛博皮 = 切角外框 + 霓虹描边 + HUD 标线（和任务栏条同一套语言）。
    internal sealed class StartPanelWindow : Window
    {
        const double PanelWidth = 880;
        const double PanelHeight = 722;
        const double ChamferCyber = 16;

        static readonly Color BgPlain = Color.FromRgb(24, 28, 38);
        static readonly Color Line = Color.FromArgb(46, 255, 255, 255);
        static readonly Color TextMain = Color.FromRgb(234, 238, 246);
        static readonly Color TextDim = Color.FromArgb(160, 226, 232, 244);

        readonly Border addButton;
        readonly TextBox search;
        readonly TextBlock statusText;
        readonly Border searchHost;
        readonly Border shell;
        readonly Grid shellHost;
        List<TaskBarEntry> entries = new List<TaskBarEntry>();
        readonly bool cyber = AskCyberSkin.On;
        readonly bool shellCyber = AskCyberSkin.On;

        internal event Action Dismissed;
        bool closing;

        internal StartPanelWindow()
        {
            // 原皮保持原皮；赛博皮也自己画，不让 NeonSkin 自动叠 deck。
            NeonSkin.Protect(this);
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            Width = PanelWidth;
            Height = PanelHeight;
            Opacity = 0;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            // ---------- 头部 ----------
            var title = new TextBlock
            {
                Text = cyber ? "START // 万象岛" : "万象岛 · 开始",
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 11.5 : 13.5,
                FontWeight = cyber ? FontWeights.Normal : FontWeights.SemiBold,
                Foreground = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.92) : new SolidColorBrush(TextMain),
                VerticalAlignment = VerticalAlignment.Center
            };

            var hint = new TextBlock
            {
                Text = cyber ? "ESC // 关闭" : "Esc 关闭",
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 10 : 11,
                Foreground = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.5) : new SolidColorBrush(TextDim),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var headRow = new Grid { Height = 20 };
            headRow.Children.Add(title);
            headRow.Children.Add(hint);

            // ---------- 搜索框 ----------
            search = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(TextMain),
                CaretBrush = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 1) : new SolidColorBrush(TextMain),
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 12 : 13,
                Padding = new Thickness(12, 0, 10, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            search.TextChanged += delegate { Rebuild(); };
            search.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { HidePanel(); e.Handled = true; }
            };

            var placeholder = new TextBlock
            {
                Text = cyber ? "> 搜索程序或窗口_" : "搜索程序或窗口",
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 11.5 : 13,
                Foreground = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.35) : new SolidColorBrush(Color.FromArgb(110, 226, 232, 244)),
                Margin = new Thickness(13, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            search.TextChanged += delegate
            {
                placeholder.Visibility = string.IsNullOrEmpty(search.Text) ? Visibility.Visible : Visibility.Collapsed;
            };

            var searchInner = new Grid();
            searchInner.Children.Add(search);
            searchInner.Children.Add(placeholder);

            searchHost = new Border
            {
                Height = 38,
                CornerRadius = cyber ? new CornerRadius(0) : new CornerRadius(10),
                Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(26, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderBrush = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.45) : new SolidColorBrush(Line),
                BorderThickness = new Thickness(1),
                Child = searchInner,
                Margin = new Thickness(0, 16, 0, 18)
            };
            if (cyber) searchHost.Clip = NeonChrome.Chamfer(PanelWidth - 48, 38, 7);

            // ---------- 搜索框右边的"添加"按钮（功能待定） ----------
            addButton = new Border
            {
                Height = 38,
                Width = 92,
                CornerRadius = cyber ? new CornerRadius(0) : new CornerRadius(10),
                Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(26, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderBrush = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.45) : new SolidColorBrush(Line),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(10, 8, 0, 4),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "添加",
                    FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                    FontSize = cyber ? 11 : 12,
                    Foreground = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.92) : new SolidColorBrush(Color.FromRgb(226, 232, 244)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            if (cyber) addButton.Clip = NeonChrome.Chamfer(92, 38, 7);
            addButton.MouseEnter += delegate
            {
                addButton.Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(52, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(56, 255, 255, 255));
            };
            addButton.MouseLeave += delegate
            {
                addButton.Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(26, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            };
            addButton.MouseLeftButtonUp += delegate { ShowAddMenu(); };

            // Grid 两列：搜索框自适应 + 添加按钮固定，绝不允许溢出被裁
            var searchRow = new Grid();
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchHost.Margin = new Thickness(0, 8, 0, 4);
            searchHost.Width = double.NaN;
            searchHost.HorizontalAlignment = HorizontalAlignment.Stretch;
            Grid.SetColumn(searchHost, 0);
            Grid.SetColumn(addButton, 1);
            if (cyber)
            {
                searchHost.SizeChanged += delegate
                {
                    if (searchHost.ActualWidth > 10)
                        searchHost.Clip = NeonChrome.Chamfer(searchHost.ActualWidth, 38, 7);
                };
            }
            searchRow.Children.Add(searchHost);
            searchRow.Children.Add(addButton);

            // ---------- 分组按钮：应用 / 文件（固定两组） ----------
            var groupRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
            groupApp = MakeGroupButton("应用", 0);
            groupFile = MakeGroupButton("文件", 1);
            groupRow.Children.Add(groupApp);
            groupRow.Children.Add(groupFile);

            // ---------- 内容区：用户用「添加」维护的清单（分页，一页 7×5） ----------
            appsPanel = new UniformGrid
            {
                Columns = 7,
                Rows = 5,
                Margin = new Thickness(0, 0, 0, 0)
            };
            var body = new StackPanel();
            body.Children.Add(appsPanel);

            var scroller = new ScrollViewer
            {
                Content = body,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,   // 装不下就往右翻，不再上下滚
                Padding = new Thickness(0),
                Margin = new Thickness(0),
                MaxHeight = 530
            };

            statusText = new TextBlock
            {
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 10 : 11,
                Foreground = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.45) : new SolidColorBrush(TextDim),
                Margin = new Thickness(0, 8, 0, 0),
                TextAlignment = TextAlignment.Center,          // 这行文字居中
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };

            var footer = new Grid();
            footer.Children.Add(statusText);

            // 用 Grid 行布局：标题 / 搜索 / 分组 / 网格(*) / 底部状态
            // 网格吃剩余空间 —— 既不会被裁掉第 5 行，也不会在下面留一大块空白
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(headRow, 0);
            Grid.SetRow(searchRow, 1);
            Grid.SetRow(groupRow, 2);
            Grid.SetRow(scroller, 3);
            Grid.SetRow(footer, 4);
            root.Children.Add(headRow);
            root.Children.Add(searchRow);
            root.Children.Add(groupRow);
            root.Children.Add(scroller);
            root.Children.Add(footer);

            // ---------- 外壳：原皮圆角；赛博皮复用任务栏同款 AddHud 边框 ----------
            var contentLayer = new Grid { ClipToBounds = true };
            contentLayer.Children.Add(root);

            shell = new Border
            {
                Background = shellCyber
                    ? Brushes.Transparent
                    : new SolidColorBrush(BgPlain),
                CornerRadius = shellCyber ? new CornerRadius(0) : new CornerRadius(22),
                BorderBrush = shellCyber
                    ? Brushes.Transparent
                    : new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)),
                BorderThickness = new Thickness(shellCyber ? 0 : 1),
                Padding = new Thickness(24, 18, 24, 16),
                Margin = new Thickness(1.5),
                Child = contentLayer
            };
            if (shellCyber)
            {
                shell.Clip = NeonChrome.Chamfer(PanelWidth - 3, PanelHeight - 3, ChamferCyber);
            }

            shellHost = new Grid();
            if (shellCyber)
            {
                shellHost.Clip = NeonChrome.Chamfer(PanelWidth, PanelHeight, ChamferCyber);
                var backdrop = new Grid
                {
                    ClipToBounds = true,
                    IsHitTestVisible = false
                };
                backdrop.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(10, 4, 28))
                });
                backdrop.Children.Add(BuildAmbience());
                // 左侧淡出：面板底色渐隐到透明，避免网格在左边突然截断。
                backdrop.Children.Add(new Border
                {
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new Point(0, 0),
                        EndPoint = new Point(1, 0),
                        GradientStops =
                        {
                            new GradientStop(Color.FromArgb(245, 10, 4, 28), 0),
                            new GradientStop(Color.FromArgb(190, 10, 4, 28), 0.16),
                            new GradientStop(Color.FromArgb(0, 10, 4, 28), 0.34)
                        }
                    }
                });
                shellHost.Children.Add(backdrop);
            }
            shellHost.Children.Add(shell);

            // 添加菜单：内联浮层（挂在面板右上、按钮下方），不新开窗口，避免面板失焦
            addFlyout = new Border
            {
                Width = 176,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 104, 26, 0),
                CornerRadius = shellCyber ? new CornerRadius(0) : new CornerRadius(10),
                Background = shellCyber
                    ? AskCyberSkin.Brush(NeonSkin.Surface2, 0.98)
                    : new SolidColorBrush(Color.FromArgb(252, 38, 42, 52)),
                BorderBrush = shellCyber
                    ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.62)
                    : new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Visibility = Visibility.Collapsed,
                Padding = new Thickness(4)
            };
            if (shellCyber)
            {
                addFlyout.Clip = NeonChrome.Chamfer(176, 76, 8);
                addFlyout.Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = NeonSkin.Cyan, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.28
                };
            }
            var flyStack = new StackPanel();
            flyStack.Children.Add(FlyoutRow("从桌面批量添加", delegate { HideAddMenu(); busy = true; AddFromDesktop(); busy = false; Activate(); }));
            flyStack.Children.Add(FlyoutRow("从文件里添加", delegate { HideAddMenu(); busy = true; AddFromFile(); busy = false; Activate(); }));
            addFlyout.Child = flyStack;
            Panel.SetZIndex(addFlyout, 4000);
            shellHost.Children.Add(addFlyout);

            // 点面板别处时收起浮层
            shellHost.PreviewMouseDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (addFlyout.Visibility != Visibility.Visible) return;
                DependencyObject node = e.OriginalSource as DependencyObject;
                while (node != null)
                {
                    if (ReferenceEquals(node, addFlyout) || ReferenceEquals(node, addButton)) return;
                    node = VisualTreeHelper.GetParent(node);
                }
                HideAddMenu();
            };
            if (shellCyber)
            {
                // 和任务栏条完全同款：金边 + 四角金肩 + 内圈青线
                AskCyberSkin.AddHud(shellHost, PanelWidth - 1, PanelHeight - 1, "", "", ChamferCyber, false);
                AskCyberSkin.AddSeam(shellHost, PanelWidth - 1, PanelHeight - 1, ChamferCyber, true);
            }

            Content = shellHost;

            // 失焦关闭：只留一个极短缓冲，避免菜单/文件对话框刚打开就把面板关掉。
            // 点到面板外时 90ms 内收起，不再等 420ms。
            Deactivated += delegate
            {
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                timer.Tick += delegate
                {
                    timer.Stop();
                    if (busy || menuOpen) return;
                    if (!IsVisible || IsActive) return;
                    HidePanel();
                };
                timer.Start();
            };

            // 滚轮 = 翻页（和 GlassDesk 的启动器一致）
            PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                TurnPage(e.Delta < 0 ? 1 : -1);
                e.Handled = true;
            };

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { HidePanel(); e.Handled = true; }
            };

            SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(this).Handle;
                    // 自己画圆角/切角，别让 DWM 再裁一刀（之前角落里那点透明就是这么来的）
                    int doNotRound = 1;
                    DwmSetWindowAttribute(hwnd, 33, ref doNotRound, sizeof(int));
                }
                catch (Exception) { }
            };
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        UIElement BuildGoldFrame()
        {
            var canvas = new Canvas { IsHitTestVisible = false };
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = NeonChrome.Chamfer(PanelWidth - 1, PanelHeight - 1, ChamferCyber),
                Stroke = AskCyberSkin.Brush(NeonSkin.Yellow, 0.95),
                StrokeThickness = 2.4,
                SnapsToDevicePixels = true
            });
            return canvas;
        }

        // 赛博背景：只画氛围层，不碰外框和内容
        UIElement BuildAmbience()
        {
            double w = PanelWidth - 3, h = PanelHeight - 3;
            var host = new Grid { ClipToBounds = true, IsHitTestVisible = false };

            host.Children.Add(new System.Windows.Shapes.Rectangle {
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.16, 0.10),
                    GradientOrigin = new Point(0.16, 0.10),
                    RadiusX = 0.55,
                    RadiusY = 0.55,
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(46, 0, 229, 255), 0),
                        new GradientStop(Color.FromArgb(0, 0, 229, 255), 1)
                    }
                }
            });
            host.Children.Add(new System.Windows.Shapes.Rectangle {
                Fill = new RadialGradientBrush
                {
                    Center = new Point(0.92, 0.88),
                    GradientOrigin = new Point(0.92, 0.88),
                    RadiusX = 0.48,
                    RadiusY = 0.48,
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(34, 255, 0, 85), 0),
                        new GradientStop(Color.FromArgb(0, 255, 0, 85), 1)
                    }
                }
            });

            // 细网格
            var gridGroup = new DrawingGroup();
            gridGroup.Children.Add(new GeometryDrawing(null,
                new Pen(AskCyberSkin.Brush(NeonSkin.Cyan, 0.055), 1),
                new RectangleGeometry(new Rect(0, 0, 10, 10))));
            host.Children.Add(new System.Windows.Shapes.Rectangle {
                Fill = new DrawingBrush(gridGroup)
                {
                    TileMode = TileMode.Tile,
                    Viewport = new Rect(0, 0, 10, 10),
                    ViewportUnits = BrushMappingMode.Absolute,
                    Stretch = Stretch.None
                }
            });

            var canvas = new Canvas { IsHitTestVisible = false };
            host.Children.Add(canvas);

            // 左上电路走线
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 0,86 H 92 L 126,120 H 214 L 240,146"),
                Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, 0.16), StrokeThickness = 1.2
            });
            canvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 0,112 H 58 L 82,136 H 164"),
                Stroke = AskCyberSkin.Brush(NeonSkin.Yellow, 0.10), StrokeThickness = 1
            });
            foreach (var node in new[] { new Point(92, 86), new Point(126, 120), new Point(214, 120) })
            {
                var dot = new System.Windows.Shapes.Ellipse
                {
                    Width = 4, Height = 4,
                    Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, 0.45),
                    StrokeThickness = 1
                };
                Canvas.SetLeft(dot, node.X - 2); Canvas.SetTop(dot, node.Y - 2);
                canvas.Children.Add(dot);
            }

            // 右侧同心圆 + 竖直数据线
            double cx = w * 0.72, cy = h * 0.46;
            for (int i = 0; i < 4; i++)
            {
                double r = 70 + i * 54;
                var ring = new System.Windows.Shapes.Ellipse
                {
                    Width = r * 2, Height = r * 2,
                    Stroke = AskCyberSkin.Brush(i % 2 == 0 ? NeonSkin.Cyan : NeonSkin.Magenta, 0.075),
                    StrokeThickness = 1
                };
                Canvas.SetLeft(ring, cx - r); Canvas.SetTop(ring, cy - r);
                canvas.Children.Add(ring);
            }
            for (int i = 0; i < 9; i++)
            {
                double x = w - 32 - i * 14;
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = x, Y1 = 46, X2 = x, Y2 = h - 40,
                    Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, 0.035 + (i % 3) * 0.012),
                    StrokeThickness = 1
                });
            }

            // 上下刻度
            for (int i = 0; i < 34; i++)
            {
                double x = 22 + i * 24;
                bool tall = i % 5 == 0;
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = x, Y1 = 3, X2 = x, Y2 = 3 + (tall ? 7 : 4),
                    Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, tall ? 0.24 : 0.11),
                    StrokeThickness = 1
                });
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = x, Y1 = h - 3, X2 = x, Y2 = h - 3 - (tall ? 7 : 4),
                    Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, tall ? 0.20 : 0.09),
                    StrokeThickness = 1
                });
            }

            // 底部透视地板
            for (int i = -5; i <= 5; i++)
            {
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = w / 2, Y1 = h - 20,
                    X2 = w / 2 + i * 150, Y2 = h + 40,
                    Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, 0.055), StrokeThickness = 1
                });
            }
            // 扫光线
            var scan = new System.Windows.Shapes.Line
            {
                X1 = 18, Y1 = h * 0.62, X2 = w - 18, Y2 = h * 0.62,
                Stroke = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0), EndPoint = new Point(1, 0),
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(0, 0, 229, 255), 0),
                        new GradientStop(Color.FromArgb(90, 0, 229, 255), 0.5),
                        new GradientStop(Color.FromArgb(0, 0, 229, 255), 1)
                    }
                },
                StrokeThickness = 1
            };
            canvas.Children.Add(scan);

            return host;
        }

        // 红圈里那条：每个切角内侧再画一小段平行金线
        UIElement BuildInnerChamfers()
        {
            var canvas = new Canvas { IsHitTestVisible = false };
            double w = PanelWidth - 3, h = PanelHeight - 3;
            double inset = 7, len = 19;
            Brush brush = AskCyberSkin.Brush(NeonSkin.Yellow, 0.9);
            Action<double, double, double, double> add = delegate(double x1, double y1, double x2, double y2)
            {
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                    Stroke = brush,
                    StrokeThickness = 1.6,
                    SnapsToDevicePixels = true
                });
            };
            // 左上、右上、左下、右下：都向内偏移一小段，与外框切角平行
            add(inset, inset + len, inset + len, inset);
            add(w - inset - len, inset, w - inset, inset + len);
            add(inset, h - inset - len, inset + len, h - inset);
            add(w - inset - len, h - inset, w - inset, h - inset - len);
            return canvas;
        }

        // 赛博皮：四角金色短肩，和任务栏条同一套语言；面板本身仍是原皮圆角
        UIElement BuildCornerMarks()
        {
            var canvas = new Canvas { IsHitTestVisible = false };
            double w = PanelWidth - 3, h = PanelHeight - 3, inset = 10, len = 22;
            Brush brush = AskCyberSkin.Brush(NeonSkin.Yellow, 0.9);
            Action<double, double, double, double> addLine = delegate(double x1, double y1, double x2, double y2)
            {
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                    Stroke = brush,
                    StrokeThickness = 1.6,
                    SnapsToDevicePixels = true
                });
            };
            addLine(inset, inset + len, inset, inset);
            addLine(inset, inset, inset + len, inset);
            addLine(w - inset - len, inset, w - inset, inset);
            addLine(w - inset, inset, w - inset, inset + len);
            addLine(inset, h - inset - len, inset, h - inset);
            addLine(inset, h - inset, inset + len, h - inset);
            addLine(w - inset - len, h - inset, w - inset, h - inset);
            addLine(w - inset, h - inset, w - inset, h - inset - len);
            return canvas;
        }

        UIElement BuildSeam(double y)
        {
            var line = new System.Windows.Shapes.Line
            {
                X1 = 18, Y1 = y, X2 = PanelWidth - 21, Y2 = y,
                Stroke = AskCyberSkin.Brush(NeonSkin.Cyan, 0.32),
                StrokeThickness = 1,
                IsHitTestVisible = false
            };
            var canvas = new Canvas { IsHitTestVisible = false };
            canvas.Children.Add(line);
            return canvas;
        }

        static TextBlock SectionLabel(string text, bool cyber)
        {
            if (cyber)
            {
                return new TextBlock
                {
                    Text = "▍" + text,
                    FontFamily = NeonSkin.Mono,
                    FontSize = 10.5,
                    Foreground = AskCyberSkin.Brush(NeonSkin.Cyan, 0.75)
                };
            }
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(130, 226, 232, 244))
            };
        }

        internal bool IsOpen { get { return IsVisible; } }

        // 屏幕水平居中，垂直挂在任务栏条下方
        internal void ShowAt(Rect anchor)
        {
            List<TaskBarEntry> list = IslandTaskBar.Collect((uint)System.Diagnostics.Process.GetCurrentProcess().Id);
            entries = list;
            LoadApps();
            SetGroup(0);                              // 每次打开默认落在"应用"组                      // 每次打开都重新读一遍"已添加的应用"
            search.Text = "";
            Rebuild();

            double screenW = SystemParameters.VirtualScreenWidth;
            double screenH = SystemParameters.VirtualScreenHeight;
            double left = SystemParameters.VirtualScreenLeft + (screenW - PanelWidth) / 2;
            left = Math.Max(SystemParameters.VirtualScreenLeft + 8, Math.Min(screenW - PanelWidth - 8 + SystemParameters.VirtualScreenLeft, left));
            double top = anchor.Top + anchor.Height + 8;
            if (top + PanelHeight > SystemParameters.VirtualScreenTop + screenH - 8)
                top = SystemParameters.VirtualScreenTop + screenH - PanelHeight - 8;
            Left = left;
            Top = Math.Max(SystemParameters.VirtualScreenTop + 8, top);

            if (!IsVisible)
            {
                // 入场：0.94 缩放 + 下移 12px 回到原位，同时窗口整体淡入（玻璃面板弹出的手感）
                closing = false;
                Opacity = 0;
                Show();
                Motion.PopIn(shellHost, new Point(0.5, 0.02), 0.18, -40, 260, 0, Motion.Drop);   // 从条那里吐出来
                Motion.Fade(this, 1, 170, Motion.Enter, 0, null);
                // 兜底：动画万一没跑起来（比如元素还没布局），200ms 后强制可见
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!IsVisible) return;
                    if (Opacity < 0.99) { BeginAnimation(OpacityProperty, null); Opacity = 1; }
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
            else
            {
                closing = false;
                BeginAnimation(OpacityProperty, null);
                Opacity = 1;
            }
            try { search.Focus(); } catch (Exception) { }
        }

        // ---------- 应用列表（"添加"按钮维护的清单） ----------

        Panel appsPanel;
        readonly List<string> visibleApps = new List<string>();
        int page;
        const int PageSize = 35;
        StackPanel dotsPanel;
        readonly List<string> apps = new List<string>();
        static bool menuOpen;
        static bool busy;
        Border addFlyout;
        internal static bool MenuOpen { get { return menuOpen; } }

        static string AppsPath
        {
            get
            {
                try { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "start-apps.txt"); }
                catch (Exception) { return null; }
            }
        }

        void LoadApps()
        {
            apps.Clear();
            try
            {
                string path = AppsPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    string item = (line ?? "").Trim();
                    if (item.Length > 0 && (File.Exists(item) || Directory.Exists(item)) && !apps.Contains(item)) apps.Add(item);
                }
            }
            catch (Exception) { }
        }

        void SaveApps()
        {
            try
            {
                string path = AppsPath;
                if (string.IsNullOrEmpty(path)) return;
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
                File.WriteAllLines(path, apps.ToArray(), Encoding.UTF8);
            }
            catch (Exception) { }
        }

        void RenderApps()
        {
            RenderAppsFiltered();
        }

        // 按搜索框内容筛选"已添加的应用"并重画
        Border groupApp;
        Border groupFile;
        int groupFilter;                        // 0 = 应用，1 = 文件

        Border MakeGroupButton(string text, int group)
        {
            bool cyber = shellCyber;
            var border = new Border
            {
                Height = 30,
                Padding = new Thickness(16, 0, 16, 0),
                Margin = new Thickness(0, 0, 8, 0),
                CornerRadius = new CornerRadius(cyber ? 0 : 8),
                Background = Brushes.Transparent,
                BorderBrush = cyber
                    ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.24)
                    : new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                    FontSize = cyber ? 11 : 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = cyber
                        ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.72)
                        : new SolidColorBrush(Color.FromArgb(200, 226, 232, 244))
                }
            };
            border.MouseLeftButtonUp += delegate { SetGroup(group); };
            return border;
        }

        void SetGroup(int group)
        {
            groupFilter = group;
            StyleGroupButton(groupApp, group == 0);
            StyleGroupButton(groupFile, group == 1);
            page = 0;
            RenderAppsFiltered();
        }

        void StyleGroupButton(Border button, bool active)
        {
            if (button == null) return;
            if (shellCyber)
            {
                button.Background = active
                    ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.16)
                    : Brushes.Transparent;
                button.BorderBrush = active
                    ? AskCyberSkin.Brush(NeonSkin.Yellow, 0.86)
                    : AskCyberSkin.Brush(NeonSkin.Cyan, 0.24);
                var mark = button.Child as TextBlock;
                if (mark != null)
                    mark.Foreground = active
                        ? AskCyberSkin.Solid(NeonSkin.Yellow)
                        : AskCyberSkin.Brush(NeonSkin.Cyan, 0.72);
                return;
            }
            button.Background = active
                ? new SolidColorBrush(Color.FromArgb(58, 124, 108, 242))
                : Brushes.Transparent;
            button.BorderBrush = active
                ? new SolidColorBrush(Color.FromArgb(150, 150, 140, 250))
                : new SolidColorBrush(Color.FromArgb(28, 255, 255, 255));
            var text = button.Child as TextBlock;
            if (text != null) text.Foreground = new SolidColorBrush(active ? Colors.White : Color.FromArgb(200, 226, 232, 244));
        }

        // .lnk/.exe/.url/.bat/.cmd 当"应用"，其它当"文件"
        static bool IsAppPath(string path)
        {
            string ext = Path.GetExtension(path ?? "");
            return string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".bat", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".cmd", StringComparison.OrdinalIgnoreCase);
        }

        void RenderAppsFiltered()
        {
            if (appsPanel == null) return;

            string filter = (search == null ? "" : (search.Text ?? "")).Trim();

            // 先算出筛选后的完整列表
            visibleApps.Clear();
            for (int i = 0; i < apps.Count; i++)
            {
                string path = apps[i];
                string name = AppNames.For(path);
                if ((groupFilter == 0) != IsAppPath(path)) continue;      // 0 = 应用组，1 = 文件组
                if (filter.Length > 0
                    && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                    && path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                visibleApps.Add(path);
            }

            int pages = Math.Max(1, (visibleApps.Count + PageSize - 1) / PageSize);
            if (page >= pages) page = pages - 1;
            if (page < 0) page = 0;

            // 只画当前页（一页 35 格）
            appsPanel.Children.Clear();
            int start = page * PageSize;
            for (int i = start; i < visibleApps.Count && i < start + PageSize; i++)
                appsPanel.Children.Add(BuildAppTile(visibleApps[i]));

            BuildPageDots(pages);



            if (statusText != null)
            {
                if (cyber)
                {
                    statusText.Text = "◢ INDEX // " + visibleApps.Count + " ITEMS"
                        + (pages > 1 ? " // PAGE " + (page + 1) + "/" + pages : "")
                        + (filter.Length > 0 ? " // FILTER" : "");
                }
                else
                {
                    statusText.Text = "共 " + visibleApps.Count + " 个"
                        + (pages > 1 ? "　第 " + (page + 1) + " / " + pages + " 页（滚轮翻页）" : "")
                        + (filter.Length > 0 ? "　（筛选）" : "");
                }
            }
        }

        // 按内容行数调整面板高度（行数 1~5），并把外框裁剪 / 赛博边框按新高度重画
        void FitHeight(int rows)
        {
            try
            {
                double gridH = rows * 104 + 8;
                double total = 300 + rows * 104;      // 268 = 标题+搜索+分组+底部的固定占用
                if (scrollerRef != null) scrollerRef.MaxHeight = gridH;
                total = Math.Max(300, Math.Min(PanelHeight, total));
                if (Math.Abs(Height - total) < 0.5) return;
                Height = total;
                if (shell != null)
                {
                    shell.Width = PanelWidth;
                    shell.Clip = shellCyber ? NeonChrome.Chamfer(PanelWidth, total, ChamferCyber) : null;
                }
                if (shellHost != null)
                {
                    shellHost.Clip = NeonChrome.Chamfer(PanelWidth, total, ChamferCyber);
                    if (shellCyber)
                    {
                        // 重画 HUD：先摘掉旧的，再加新的（避免叠加）
                        for (int i = shellHost.Children.Count - 1; i >= 0; i--)
                        {
                            var child = shellHost.Children[i];
                            if (!ReferenceEquals(child, shell)) shellHost.Children.RemoveAt(i);
                        }
                        AskCyberSkin.AddHud(shellHost, PanelWidth - 1, total - 1, "", "", ChamferCyber, false);
                    }
                }
                if (dotsPanel != null) BuildPageDots(lastPages);
            }
            catch (Exception) { }
        }

        ScrollViewer scrollerRef;
        int lastPages = 1;

        // 底部页码点：一页一个，当前页高亮，点一下跳过去
        void BuildPageDots(int pages)
        {
            if (dotsPanel == null) return;
            dotsPanel.Children.Clear();
            if (pages <= 1) { dotsPanel.Visibility = Visibility.Collapsed; return; }
            dotsPanel.Visibility = Visibility.Visible;
            for (int i = 0; i < pages; i++)
            {
                int target = i;
                var dot = new Border
                {
                    Width = i == page ? 16 : 6,
                    Height = 6,
                    Margin = new Thickness(3, 0, 3, 0),
                    CornerRadius = shellCyber ? new CornerRadius(0) : new CornerRadius(3),
                    Background = shellCyber
                        ? (i == page ? AskCyberSkin.Solid(NeonSkin.Yellow) : AskCyberSkin.Brush(NeonSkin.Cyan, 0.38))
                        : (i == page
                            ? new SolidColorBrush(Color.FromRgb(124, 108, 242))
                            : new SolidColorBrush(Color.FromArgb(64, 200, 208, 224))),
                    Cursor = Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center
                };
                dot.MouseLeftButtonUp += delegate { page = target; RenderAppsFiltered(); };
                dotsPanel.Children.Add(dot);
            }
        }

        // 滚轮翻页（整页切换，不是滚动）
        void TurnPage(int delta)
        {
            int pages = Math.Max(1, (visibleApps.Count + PageSize - 1) / PageSize);
            if (pages <= 1) return;
            int next = page + delta;
            if (next < 0 || next >= pages) return;
            page = next;
            RenderAppsFiltered();
            var shift = new TranslateTransform(delta > 0 ? 26 : -26, 0);
            appsPanel.RenderTransform = shift;
            shift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(delta > 0 ? 26 : -26, 0, TimeSpan.FromMilliseconds(160)));
        }

        UIElement BuildAppTile(string path)
        {
            bool cyber = shellCyber;
            ImageSource icon = null;
            try { icon = FileIcons.For(path); } catch (Exception) { }

            var image = new Image
            {
                Source = icon,
                Width = 34,
                Height = 34,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            var caption = new TextBlock
            {
                Text = AppNames.For(path),
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 9.5 : 11,
                Foreground = cyber
                    ? AskCyberSkin.Brush(NeonSkin.CyanSoft, 0.9)
                    : new SolidColorBrush(Color.FromRgb(226, 232, 238)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(2, 6, 2, 0),
                MaxWidth = 78
            };

            // 「图标 + 名字」当成一个整体，在格子里垂直居中（光学居中：整体略偏下更耐看）
            var block = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            block.Children.Add(image);
            caption.Margin = new Thickness(2, 7, 2, 0);
            block.Children.Add(caption);

            var tile = new Border
            {
                Width = 104,
                Height = 96,
                Margin = new Thickness(0, 0, 10, 10),
                CornerRadius = cyber ? new CornerRadius(0) : new CornerRadius(10),
                Background = cyber ? new SolidColorBrush(Color.FromArgb(16, 74, 255, 232)) : Brushes.Transparent,
                BorderBrush = cyber
                    ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.18)
                    : new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = path,
                Child = block
            };
            if (cyber) tile.Clip = NeonChrome.Chamfer(104, 96, 9);
            tile.MouseEnter += delegate
            {
                tile.Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(38, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
                if (cyber) tile.BorderBrush = AskCyberSkin.Brush(NeonSkin.Cyan, 0.82);
            };
            tile.MouseLeave += delegate
            {
                tile.Background = cyber ? new SolidColorBrush(Color.FromArgb(16, 74, 255, 232)) : Brushes.Transparent;
                if (cyber) tile.BorderBrush = AskCyberSkin.Brush(NeonSkin.Cyan, 0.18);
            };
            tile.MouseLeftButtonUp += delegate { LaunchApp(path); };

            var menu = new ContextMenu();

            var openLocationItem = new MenuItem { Header = "打开文件所在位置" };
            openLocationItem.Click += delegate { OpenFileLocation(path); };
            menu.Items.Add(openLocationItem);

            var pinItem = new MenuItem { Header = "固定到任务栏" };
            pinItem.Click += delegate
            {
                try
                {
                    IslandTaskBar.Pin(new TaskBarEntry
                    {
                        Title = AppNames.For(path),
                        KeyPath = path,
                        TargetPath = path
                    });
                    if (IslandWindow.Current != null) IslandWindow.Current.RefreshTaskBarPins();
                }
                catch (Exception) { }
            };
            menu.Items.Add(pinItem);

            // 以管理员身份运行（会弹 UAC）
            var adminItem = new MenuItem { Header = "以管理员身份运行" };
            adminItem.Click += delegate
            {
                bool ok = IslandWindow.RunAsAdmin(ResolveTarget(path));
                if (!ok) statusText.Text = "以管理员身份运行失败（已取消或没有权限）";
            };
            menu.Items.Add(adminItem);
            menu.Items.Add(new Separator());

            var packItem = new MenuItem { Header = "打包应用（zip）" };
            packItem.Click += delegate { PackApp(path); };
            menu.Items.Add(packItem);
            menu.Items.Add(new Separator());

            var removeItem = new MenuItem { Header = "从面板移除" };
            removeItem.Click += delegate { apps.Remove(path); SaveApps(); RenderApps(); };
            menu.Items.Add(removeItem);
            menu.Opened += delegate { menuOpen = true; };
            menu.Closed += delegate { menuOpen = false; };
            tile.ContextMenu = menu;
            return tile;
        }

        // 把 .lnk 解析成目标 exe：以管理员身份运行对快捷方式支持不好，直接跑目标更稳
        static string ResolveTarget(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return path;
                if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return path;
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return path;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { path });
                string target = shortcut.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string;
                return string.IsNullOrEmpty(target) ? path : target;
            }
            catch (Exception) { return path; }
        }

        // 快捷方式的「工作目录」（有些 lnk 的 TargetPath 是空的，但工作目录指得对）
        static string ResolveWorkingDir(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return "";
                if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return "";
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return "";
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { path });
                return shortcut.GetType().InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string;
            }
            catch (Exception) { return ""; }
        }

        // 顺着 .lnk 一层层找真身；找不到就返回空串（不要返回原 lnk 路径，否则会打开快捷方式所在的桌面）
        static string ResolveRealTarget(string path)
        {
            string current = path;
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(current); depth++)
            {
                if (!current.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return current;
                string next = ResolveTarget(current);
                if (string.IsNullOrEmpty(next) || string.Equals(next, current, StringComparison.OrdinalIgnoreCase)) return "";
                current = next;
            }
            return "";
        }

        // 目标丢了：看看是不是正在运行，用进程模块路径补上
        static string FindRunningProcessPath(string path)
        {
            try
            {
                string wanted = System.IO.Path.GetFileNameWithoutExtension(path);
                if (string.IsNullOrEmpty(wanted)) return "";
                foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcesses())
                {
                    try
                    {
                        string module = process.MainModule == null ? "" : process.MainModule.FileName;
                        if (string.IsNullOrEmpty(module)) continue;
                        if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(module), wanted, StringComparison.OrdinalIgnoreCase))
                        {
                            process.Dispose();
                            return module;
                        }
                    }
                    catch (Exception) { }
                    try { process.Dispose(); } catch (Exception) { }
                }
            }
            catch (Exception) { }
            return "";
        }

        static void SelectInExplorer(string file)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + file + "\""); }
            catch (Exception) { }
        }

        static void OpenFolder(string folder)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\""); }
            catch (Exception) { }
        }

        // 打开「文件所在位置」：先解析快捷方式真身，再依次兜底
        void OpenFileLocation(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                string source = path.Trim().Trim('"');
                source = Environment.ExpandEnvironmentVariables(source);

                // ① 快捷方式 → 真身
                string real = ResolveRealTarget(source);
                if (!string.IsNullOrEmpty(real) && System.IO.File.Exists(real))
                {
                    SelectInExplorer(real);
                    return;
                }
                if (!string.IsNullOrEmpty(real) && System.IO.Directory.Exists(real))
                {
                    OpenFolder(real);
                    return;
                }

                // ② 快捷方式里的工作目录
                string workDir = ResolveWorkingDir(source);
                if (!string.IsNullOrEmpty(workDir) && System.IO.Directory.Exists(workDir))
                {
                    OpenFolder(workDir);
                    return;
                }

                // ③ 原始路径本身就是文件/目录
                if (System.IO.File.Exists(source))
                {
                    SelectInExplorer(source);
                    return;
                }
                if (System.IO.Directory.Exists(source))
                {
                    OpenFolder(source);
                    return;
                }

                // ④ 程序正在运行：用进程模块路径
                string running = FindRunningProcessPath(source);
                if (!string.IsNullOrEmpty(running) && System.IO.File.Exists(running))
                {
                    SelectInExplorer(running);
                    return;
                }

                if (statusText != null) statusText.Text = "找不到这个程序的真实位置（可能是商店应用或已卸载）";
            }
            catch (Exception error)
            {
                if (statusText != null) statusText.Text = "打开位置失败：" + error.Message;
            }
        }

        // 打包应用：先出预览（根目录/文件数/大小/是否安装版），确认后再压
        void PackApp(string path)
        {
            try
            {
                AppPackager.Plan plan = AppPackager.Build(path);
                if (string.IsNullOrEmpty(plan.Root) || plan.FileCount == 0)
                {
                    statusText.Text = "这个条目找不到可打包的程序";
                    return;
                }
                var window = new PackPreviewWindow(plan, delegate(string zip)
                {
                    statusText.Text = "已打包并复制路径：" + System.IO.Path.GetFileName(zip);
                }, delegate(string error)
                {
                    statusText.Text = "打包失败：" + error;
                });
                window.Owner = this;
                window.ShowDialog();
            }
            catch (Exception error) { statusText.Text = "打包失败：" + error.Message; }
        }

        void LaunchApp(string path)
        {
            try
            {
                bool exists = !string.IsNullOrEmpty(path) && (File.Exists(path) || Directory.Exists(path));
                if (!exists) { statusText.Text = "这个项目已经不在了"; return; }
                var info = new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true };
                System.Diagnostics.Process.Start(info);
                // 打开后自动收起面板（留一点时间让启动动作先发出去）
                var closeTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
                closeTimer.Tick += delegate { closeTimer.Stop(); HidePanel(); };
                closeTimer.Start();
            }
            catch (Exception error) { statusText.Text = "打开失败：" + error.Message; }
        }

        // 不用 ContextMenu（独立弹窗会让面板失焦被关），改成面板内的内联小浮层
        void ShowAddMenu()
        {
            if (addFlyout == null) return;
            addFlyout.Visibility = addFlyout.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }

        UIElement FlyoutRow(string text, Action action)
        {
            bool cyber = shellCyber;
            var row = new Border
            {
                Padding = new Thickness(10, 8, 10, 8),
                CornerRadius = new CornerRadius(cyber ? 0 : 7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                    FontSize = cyber ? 10 : 12,
                    Foreground = cyber
                        ? AskCyberSkin.Solid(NeonSkin.Cyan)
                        : new SolidColorBrush(Color.FromRgb(230, 236, 244))
                }
            };
            row.MouseEnter += delegate
            {
                row.Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(44, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
            };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate { action(); };
            return row;
        }

        void HideAddMenu()
        {
            if (addFlyout != null) addFlyout.Visibility = Visibility.Collapsed;
        }

        // 从桌面添加：先把候选列出来让你挑（全选 / 单个），确定后才加入
        // 和 GlassDesk 一样：桌面上的一切都算候选 —— 程序、快捷方式、文件、文件夹、网址
        void AddFromDesktop()
        {
            var candidates = new List<string>();
            try
            {
                string[] folders =
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
                };
                foreach (string folder in folders)
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;

                    foreach (string file in Directory.GetFiles(folder))
                    {
                        string name = Path.GetFileName(file);
                        if (name.StartsWith(".")) continue;                                  // 隐藏项
                        if (string.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!candidates.Contains(file)) candidates.Add(file);
                    }
                    foreach (string dir in Directory.GetDirectories(folder))
                    {
                        string name = Path.GetFileName(dir);
                        if (name.StartsWith(".")) continue;
                        if (!candidates.Contains(dir)) candidates.Add(dir);
                    }
                }
            }
            catch (Exception) { }

            if (candidates.Count == 0) { statusText.Text = "桌面上没有可添加的内容"; return; }

            var picker = new AddPickerWindow { Owner = this };
            picker.Confirmed = delegate(List<string> chosen)
            {
                int added = 0;
                for (int i = 0; i < chosen.Count; i++)
                {
                    if (apps.Contains(chosen[i])) continue;
                    apps.Add(chosen[i]);
                    added++;
                }
                SaveApps();
                RenderApps();
                if (statusText != null) statusText.Text = "从桌面添加了 " + added + " 个";
            };
            busy = true;
            try
            {
                picker.ShowPicker("从桌面添加应用", candidates, new HashSet<string>(apps, StringComparer.OrdinalIgnoreCase));
            }
            finally { busy = false; }
        }
        void AddFromFile()
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "选择要添加的应用",
                    Multiselect = true,
                    Filter = "应用 / 快捷方式|*.lnk;*.exe;*.url;*.bat;*.cmd|所有文件|*.*"
                };
                if (dialog.ShowDialog(this) != true) return;
                int added = 0;
                foreach (string file in dialog.FileNames)
                {
                    if (apps.Contains(file)) continue;
                    apps.Add(file);
                    added++;
                }
                SaveApps();
                RenderApps();
                if (statusText != null) statusText.Text = "添加了 " + added + " 个";
            }
            catch (Exception error)
            {
                if (statusText != null) statusText.Text = "添加失败：" + error.Message;
            }
        }

        internal void ReloadApps()
        {
            LoadApps();
            SetGroup(0);                              // 每次打开默认落在"应用"组
            RenderApps();
        }

        internal void HidePanel()
        {
            if (!IsVisible) return;
            if (closing) return;
            closing = true;

            // 退场：缩小到 0.96 + 上移 8px + 淡出，和入场对称
            Motion.AnimateDouble(this, OpacityProperty, Opacity, 0, 200, Motion.Exit, 0, null);
            Motion.PopOut(shellHost, 0.18, -40, 190, 0, Motion.Enter, delegate
            {
                closing = false;
                try { Hide(); } catch (Exception) { }
                BeginAnimation(OpacityProperty, null);
                Opacity = 1;
                Action handler = Dismissed;
                if (handler != null) { try { handler(); } catch (Exception) { } }
            });
            // 兜底：动画回调没来也要真的收起来，别把面板卡在"半透明挂着"
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += delegate
            {
                timer.Stop();
                if (!closing) return;
                closing = false;
                try { Hide(); } catch (Exception) { }
                BeginAnimation(OpacityProperty, null);
                Opacity = 1;
                Action handler = Dismissed;
                if (handler != null) { try { handler(); } catch (Exception) { } }
            };
            timer.Start();
        }

        void Rebuild()
        {
            RenderAppsFiltered();
            if (true) return;
            string filter = (search == null ? "" : (search.Text ?? "")).Trim();
            int pinnedCount = 0, runningCount = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                TaskBarEntry entry = entries[i];
                if (filter.Length > 0 && !Matches(entry, filter)) continue;
                bool running = entry.Handle != IntPtr.Zero && IslandTaskBar.IsWindowAlive(entry.Handle);
                if (running) runningCount++; else pinnedCount++;
            }
            if (statusText != null)
            {
                statusText.Text = cyber
                    ? "PIN " + pinnedCount + " // RUN " + runningCount + (filter.Length > 0 ? " // FILTER " + filter : "")
                    : "固定 " + pinnedCount + " 项 · 运行中 " + runningCount + " 个窗口" +
                        (filter.Length > 0 ? "　（筛选：" + filter + "）" : "");
            }
        }

        static bool Matches(TaskBarEntry entry, string filter)
        {
            string title = entry.Title ?? "";
            if (title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            try
            {
                string name = Path.GetFileNameWithoutExtension(entry.TargetPath ?? entry.KeyPath ?? "");
                if (!string.IsNullOrEmpty(name) && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            catch (Exception) { }
            return false;
        }

        TextBlock EmptyHint(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 10 : 11.5,
                Foreground = cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.35) : new SolidColorBrush(Color.FromArgb(110, 226, 232, 244)),
                Margin = new Thickness(4, 8, 0, 8)
            };
        }

        UIElement BuildTile(TaskBarEntry entry, bool running)
        {
            ImageSource icon = null;
            try { icon = FileIcons.For(entry.KeyPath); } catch (Exception) { }
            if (icon == null) { try { icon = WindowIcons.For(entry.Handle); } catch (Exception) { } }

            var image = new Image
            {
                Source = icon,
                Width = 38,
                Height = 38,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            string title = entry.Title ?? "";
            if (title.Length > 12) title = title.Substring(0, 12) + "…";

            var name = new TextBlock
            {
                Text = title,
                FontFamily = cyber ? NeonSkin.Mono : new FontFamily("Microsoft YaHei UI"),
                FontSize = cyber ? 9.5 : 11,
                Foreground = new SolidColorBrush(TextMain),
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 6, 2, 0),
                MaxWidth = 84
            };

            var stack = new StackPanel();
            stack.Children.Add(image);
            stack.Children.Add(name);

            var tile = new Border
            {
                Width = 104,
                Height = 96,
                Margin = new Thickness(0, 0, 8, 8),
                CornerRadius = cyber ? new CornerRadius(0) : new CornerRadius(10),
                Background = cyber ? new SolidColorBrush(Color.FromArgb(18, 74, 255, 232)) : Brushes.Transparent,
                BorderThickness = new Thickness(running ? 1 : 0),
                BorderBrush = running
                    ? (cyber ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.55) : new SolidColorBrush(Color.FromArgb(70, 124, 108, 242)))
                    : null,
                Cursor = Cursors.Hand,
                Child = stack
            };
            if (cyber) tile.Clip = NeonChrome.Chamfer(92, 88, 9);

            tile.MouseEnter += delegate
            {
                tile.Background = cyber
                    ? new SolidColorBrush(Color.FromArgb(42, 74, 255, 232))
                    : new SolidColorBrush(Color.FromArgb(32, 255, 255, 255));
                if (cyber) tile.BorderThickness = new Thickness(1);
                if (cyber) tile.BorderBrush = AskCyberSkin.Brush(NeonSkin.Cyan, 0.85);
            };
            tile.MouseLeave += delegate
            {
                tile.Background = cyber ? new SolidColorBrush(Color.FromArgb(18, 74, 255, 232)) : Brushes.Transparent;
                if (cyber)
                {
                    tile.BorderThickness = new Thickness(running ? 1 : 0);
                    tile.BorderBrush = running ? AskCyberSkin.Brush(NeonSkin.Cyan, 0.55) : null;
                }
            };
            tile.MouseLeftButtonUp += delegate
            {
                HidePanel();
                IslandTaskBar.Activate(entry);
            };
            return tile;
        }
    }
}
