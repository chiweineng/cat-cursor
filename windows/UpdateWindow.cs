using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Button = System.Windows.Controls.Button;
using Ellipse = System.Windows.Shapes.Ellipse;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;
using Skin = global::Style;
using WpfStyle = System.Windows.Style;

/// Discovery / confirmation dialog styled with Cat Cursor's Daylight Atelier / Night Guard design system.
sealed class UpdateWindow : Window
{
    readonly UiPalette palette;

    public UpdateWindow(Window owner, Skin currentStyle, UpdateRelease release, bool mandatory, Version currentVersion = null, bool dark = false)
    {
        palette = UiTheme.ForDark(dark);
        var p = palette;
        UiTheme.ApplyWindowChrome(this, p);
        Resources = UiTheme.BuildResources(p);

        bool hasVisibleOwner = owner != null && owner.IsVisible && owner.WindowState != WindowState.Minimized;
        if (hasVisibleOwner) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        Title = mandatory ? "需要更新才能继续使用" : "发现新版本";
        Width = 510; Height = 430; MinWidth = 430; MinHeight = 360;
        ShowInTaskbar = !hasVisibleOwner;

        string currentText = (currentVersion ?? UpdateProtocol.CurrentVersion).ToString(3);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Top header panel with Surface background and bottom 1px hairline
        var headerStack = new StackPanel();
        var titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };

        var iconImg = new Image
        {
            Width = 36, Height = 36,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(iconImg, BitmapScalingMode.HighQuality);
        using (var headBmp = Still.Head(currentStyle ?? Skin.Builtins[0], 80))
        {
            var data = headBmp.LockBits(new System.Drawing.Rectangle(0, 0, headBmp.Width, headBmp.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                var src = BitmapSource.Create(headBmp.Width, headBmp.Height, 96, 96, PixelFormats.Pbgra32, null, data.Scan0, data.Stride * data.Height, data.Stride);
                src.Freeze();
                iconImg.Source = src;
            }
            finally { headBmp.UnlockBits(data); }
        }
        var avatarBox = new Border
        {
            Width = 44, Height = 44,
            CornerRadius = new CornerRadius(12),
            Background = p.AccentSoft,
            BorderBrush = p.AccentBorder,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Top,
            SnapsToDevicePixels = true,
            Child = iconImg
        };
        DockPanel.SetDock(avatarBox, Dock.Left);
        titleRow.Children.Add(avatarBox);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock
        {
            Text = mandatory ? "需要更新才能继续使用" : "发现新版本 v" + release.latestVersion,
            FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = p.Ink,
            TextWrapping = TextWrapping.Wrap
        });

        var versionText = new TextBlock { FontSize = 12 };
        versionText.Inlines.Add(new Run("当前 v" + currentText) { Foreground = p.Ink2 });
        versionText.Inlines.Add(new Run("  →  ") { Foreground = p.Ink3 });
        versionText.Inlines.Add(new Run("新版 v" + release.latestVersion) { Foreground = p.AccentInk, FontWeight = FontWeights.SemiBold });
        titleStack.Children.Add(new Border
        {
            Background = p.SurfaceAlt, BorderBrush = p.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 3, 10, 3),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0),
            SnapsToDevicePixels = true,
            Child = versionText
        });
        titleRow.Children.Add(titleStack);
        headerStack.Children.Add(titleRow);

        var policyText = new TextBlock
        {
            Text = mandatory
                ? "当前版本已停止支持。更新后程序会自动重启，你的自定义样式与设置都会完整保留。"
                : "更新完成后猫咪光标会自动重启，你的自定义样式与所有设置都会完整保留。",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5, LineHeight = 19,
            Foreground = mandatory ? p.WarnInk : p.Ink2
        };
        if (mandatory)
        {
            headerStack.Children.Add(new Border
            {
                Background = p.WarnBg, BorderBrush = p.WarnBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 9, 12, 9),
                SnapsToDevicePixels = true,
                Child = policyText
            });
        }
        else headerStack.Children.Add(policyText);

        var headerBar = new Border
        {
            Background = p.Surface,
            BorderBrush = p.Border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(22, 18, 22, 16),
            SnapsToDevicePixels = true,
            Child = headerStack
        };
        Grid.SetRow(headerBar, 0);
        root.Children.Add(headerBar);

        // Scrollable release notes card
        var notesList = new StackPanel { Margin = new Thickness(16, 0, 14, 14) };
        var lines = ParseNotes(release.notes);
        for (int i = 0; i < lines.Count; i++)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, i == lines.Count - 1 ? 0 : 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new Ellipse
            {
                Width = 5, Height = 5,
                Fill = p.Accent,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 9, 10, 0)
            };
            Grid.SetColumn(dot, 0);
            row.Children.Add(dot);

            var text = new TextBlock
            {
                Text = lines[i],
                FontSize = 13, LineHeight = 21,
                Foreground = p.Ink,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            notesList.Children.Add(row);
        }

        var notesGrid = new Grid();
        notesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        notesGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var notesHeading = new TextBlock
        {
            Text = "更新说明",
            FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = p.Ink3,
            Margin = new Thickness(16, 13, 16, 10)
        };
        Grid.SetRow(notesHeading, 0);
        notesGrid.Children.Add(notesHeading);

        var notesScroll = new ScrollViewer
        {
            Content = notesList,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetRow(notesScroll, 1);
        notesGrid.Children.Add(notesScroll);

        var notesCard = new Border
        {
            Background = p.Surface, BorderBrush = p.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Margin = new Thickness(22, 16, 22, 16),
            SnapsToDevicePixels = true,
            Child = notesGrid
        };
        Grid.SetRow(notesCard, 1);
        root.Children.Add(notesCard);

        // Footer actions
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(22, 0, 22, 18)
        };
        var later = ActionButton(mandatory ? "退出程序" : "稍后提醒", p.Surface, p.SurfaceHover, p.BorderStrong, p.Ink, isCancel: true);
        later.Margin = new Thickness(0, 0, 10, 0);
        later.Click += (o, e) => { DialogResult = false; };
        var update = ActionButton("立即更新", p.Accent, p.AccentHover, null, p.AccentBtnFg, isDefault: true);
        update.FontWeight = FontWeights.SemiBold;
        update.Click += (o, e) => { DialogResult = true; };
        actions.Children.Add(later);
        actions.Children.Add(update);
        Grid.SetRow(actions, 2);
        root.Children.Add(actions);

        Content = root;
        Loaded += (o, e) => update.Focus();
    }

    static List<string> ParseNotes(string raw)
    {
        var items = new List<string>();
        if (!string.IsNullOrWhiteSpace(raw))
        {
            foreach (var part in raw.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                string line = CleanBullet(part.Trim());
                if (!string.IsNullOrEmpty(line)) items.Add(line);
            }
        }
        if (items.Count == 0) items.Add("优化体验与稳定性。");
        return items;
    }

    static string CleanBullet(string line)
    {
        if (string.IsNullOrEmpty(line)) return line;
        if (line.Length >= 2 && (line[0] == '-' || line[0] == '*' || line[0] == '•' || line[0] == '·') && char.IsWhiteSpace(line[1]))
            return line.Substring(2).TrimStart();
        int i = 0;
        while (i < line.Length && char.IsDigit(line[i])) i++;
        if (i > 0 && i < line.Length)
        {
            if (line[i] == '、') return line.Substring(i + 1).TrimStart();
            if (line[i] == '.' && i + 1 < line.Length && char.IsWhiteSpace(line[i + 1]))
                return line.Substring(i + 2).TrimStart();
        }
        return line;
    }

    Button ActionButton(string text, Brush bg, Brush hoverBg, Brush borderBrush, Brush fg, bool isDefault = false, bool isCancel = false)
    {
        var borderFactory = new FrameworkElementFactory(typeof(Border), "b");
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
        borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        borderFactory.SetValue(Border.PaddingProperty, new Thickness(18, 0, 18, 0));
        borderFactory.SetValue(Border.HeightProperty, 34.0);
        borderFactory.SetValue(Border.MinWidthProperty, 100.0);
        borderFactory.SetValue(UIElement.SnapsToDevicePixelsProperty, true);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "b"));
        var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.78, "b"));
        template.Triggers.Add(hover);
        template.Triggers.Add(pressed);

        return new Button
        {
            Content = text,
            Background = bg,
            BorderBrush = borderBrush ?? Brushes.Transparent,
            BorderThickness = borderBrush != null ? new Thickness(1) : new Thickness(0),
            Foreground = fg,
            FontSize = 13,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = TryFindResource("focus") as WpfStyle,
            IsDefault = isDefault,
            IsCancel = isCancel,
            Template = template
        };
    }

    /// For automated UI visual verification.
    public void Snap(string path)
    {
        var root = (FrameworkElement)Content;
        var dpi = VisualTreeHelper.GetDpi(this);
        int pw = (int)Math.Max(1, Math.Round(root.ActualWidth * dpi.DpiScaleX));
        int ph = (int)Math.Max(1, Math.Round(root.ActualHeight * dpi.DpiScaleY));
        var r = new RenderTargetBitmap(pw, ph, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var v = new DrawingVisual();
        using (var g = v.RenderOpen())
        {
            g.DrawRectangle(palette.Canvas, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            g.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        r.Render(v);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(r));
        using (var f = File.Create(path)) enc.Save(f);
    }
}
