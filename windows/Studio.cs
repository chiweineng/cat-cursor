using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using Skin = global::Style;

/// The window where you pick, change and make characters — redesigned with Daylight Atelier / Night Guard themes.
sealed class Studio : Window
{
    readonly Model model;
    readonly UpdateController updater;
    readonly Func<bool> hasYarn;
    readonly Action toggleYarn;
    readonly Action<Action> unsubscribeYarn;
    readonly Action yarnHandler;
    readonly Animator anim = new Animator();
    Act act = Act.idle;
    bool bones, filling, localYarn;
    int tab;
    string catFilter = "all";
    UiPalette P;

    // Live stage & header elements rebuilt per theme
    Image stage, badge;
    StackPanel side, gallery, filterBar;
    ScrollViewer shelf, panel;
    CheckBox power;
    Ellipse powerDot;
    TextBlock powerLabel, stageCharName, stageActBadge, stageTurnReadout, yarnBtnText, updateNote;
    Button boneBtn, yarnBtn, deleteBtn, tabStyleBtn, tabCursorBtn, checkUpdateBtn;
    readonly Dictionary<Act, Button> moves = new Dictionary<Act, Button>();
    readonly List<Action<Style>> updates = new List<Action<Style>>();

    WriteableBitmap frame;
    Surface canvas;
    TimeSpan last;
    string shown = "", listed = "", form = "";

    public Studio(Model m, int firstTab = 0, UpdateController updater = null, Func<bool> hasYarn = null, Action toggleYarn = null, Action<Action> subscribeYarn = null, Action<Action> unsubscribeYarn = null)
    {
        model = m;
        this.updater = updater;
        this.hasYarn = hasYarn;
        this.toggleYarn = toggleYarn;
        this.unsubscribeYarn = unsubscribeYarn;
        yarnHandler = () => Dispatcher.BeginInvoke(new Action(RefreshYarnButton));
        tab = firstTab;

        Title = "猫咪光标";
        var work = SystemParameters.WorkArea;
        MinWidth = 760;
        MinHeight = 560;
        Width = Math.Min(1000, Math.Max(MinWidth, work.Width - 24));
        Height = Math.Min(770, Math.Max(MinHeight, work.Height - 24));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        BuildLayout();
        Play(Act.idle);
        Tab(tab);
        Refresh();

        model.Changed += Refresh;
        model.Toggled += Refresh;
        model.ThemeChanged += OnThemeChanged;
        subscribeYarn?.Invoke(yarnHandler);
        if (updater != null) updater.StatusChanged += RefreshUpdateUi;
        CompositionTarget.Rendering += Tick;
        Closed += (o, e) =>
        {
            model.Changed -= Refresh;
            model.Toggled -= Refresh;
            model.ThemeChanged -= OnThemeChanged;
            this.unsubscribeYarn?.Invoke(yarnHandler);
            if (updater != null) updater.StatusChanged -= RefreshUpdateUi;
            CompositionTarget.Rendering -= Tick;
            canvas?.Dispose();
            model.Save();
        };
    }

    void OnThemeChanged()
    {
        listed = "";
        form = "";
        shown = "";
        BuildLayout();
        ApplyMoveVisuals();
        ApplyTabVisuals();
        Refresh();
    }

    void BuildLayout()
    {
        P = UiTheme.For(model.set.theme);
        UiTheme.ApplyWindowChrome(this, P);
        Resources = UiTheme.BuildResources(P);
        moves.Clear();
        updates.Clear();

        // ---- 1. Top unified brand bar (54px) ----
        badge = new Image { Width = 26, Height = 26, Stretch = Stretch.Uniform };
        var badgeFrame = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(9),
            Background = P.AccentSoft, BorderBrush = P.AccentBorder, BorderThickness = new Thickness(1),
            Child = badge
        };
        var titleText = new TextBlock
        {
            Text = "猫咪光标", FontSize = 16, FontWeight = FontWeights.SemiBold,
            Foreground = P.Ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0)
        };
        var verBadge = new Border
        {
            Background = P.SurfaceAlt, BorderBrush = P.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "v" + UpdateProtocol.CurrentVersionText, FontSize = 12, Foreground = P.Ink3 }
        };
        var brandLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        brandLeft.Children.Add(badgeFrame);
        brandLeft.Children.Add(titleText);
        brandLeft.Children.Add(verBadge);

        // Quick yarn button
        yarnBtnText = new TextBlock { Text = "丢个毛线球", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        var yarnInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        yarnInner.Children.Add(Glyph("M 7,1 A 6,6 0 1 1 6.99,1 Z M 2.5,5 C 5.5,6 9,8.5 11,11.5 M 5,1.5 C 6,5 6,9 4.5,12.5", P.Ink2, 14));
        yarnInner.Children.Add(yarnBtnText);
        yarnBtn = new Button { Content = yarnInner, Style = (System.Windows.Style)Resources["toolBtn"], Margin = new Thickness(0, 0, 12, 0) };
        yarnBtn.Click += (o, e) =>
        {
            if (toggleYarn != null) toggleYarn();
            else localYarn = !localYarn;
            RefreshYarnButton();
        };

        // Master power status + large switch
        powerDot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        powerLabel = new TextBlock { Text = "运行中", FontSize = 12.5, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        power = new CheckBox { Style = (System.Windows.Style)Resources["switchLg"], VerticalAlignment = VerticalAlignment.Center, ToolTip = "全局快捷键：Ctrl + Alt + Shift + C" };
        AutomationProperties.SetName(power, "猫咪光标开关");
        power.Click += (o, e) => model.Toggle(power.IsChecked == true);

        var headRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        headRight.Children.Add(yarnBtn);
        headRight.Children.Add(new Border { Width = 1, Height = 16, Background = P.BorderStrong, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center });
        headRight.Children.Add(powerDot);
        headRight.Children.Add(powerLabel);
        headRight.Children.Add(power);

        var headDock = new DockPanel { Margin = new Thickness(20, 0, 20, 0) };
        DockPanel.SetDock(headRight, Dock.Right);
        headDock.Children.Add(headRight);
        headDock.Children.Add(brandLeft);
        var headBar = new Border
        {
            Height = 54, Background = P.Surface, BorderBrush = P.Border, BorderThickness = new Thickness(0, 0, 0, 1),
            Child = headDock
        };

        // ---- 2. Middle two-column workspace ----
        // 2a. Left: Daylight / Night radial preview stage
        var stageBg = new RadialGradientBrush(UiPalette.ColorOf(P.StageTopHex), UiPalette.ColorOf(P.StageBotHex))
        {
            GradientOrigin = new Point(0.5, 0.46), Center = new Point(0.5, 0.46), RadiusX = 0.72, RadiusY = 0.72
        };
        stageBg.Freeze();

        var view = new Canvas { Width = 436, Height = 320, ClipToBounds = true, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.SizeWE, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var floorFill = new RadialGradientBrush(Color.FromArgb(P.Dark ? (byte)55 : (byte)28, 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
        floorFill.Freeze();
        var floor = new Ellipse { Width = 280, Height = 96, Fill = floorFill };
        Canvas.SetLeft(floor, 78); Canvas.SetTop(floor, 186);
        view.Children.Add(floor);

        stage = new Image { Stretch = Stretch.Fill, Width = 436, Height = 400 };
        if (frame != null) stage.Source = frame;
        Canvas.SetTop(stage, -56);
        view.Children.Add(stage);

        double grab = 0;
        view.MouseLeftButtonDown += (o, e) => { grab = e.GetPosition(view).X; view.CaptureMouse(); };
        view.MouseLeftButtonUp += (o, e) => view.ReleaseMouseCapture();
        view.MouseMove += (o, e) =>
        {
            if (!view.IsMouseCaptured) return;
            double x = e.GetPosition(view).X;
            anim.heading = M.wrapAngle(anim.heading + (float)(x - grab) * 0.014f);
            grab = x;
            UpdateTurnReadout();
        };

        // Top-left status badges inside stage
        stageCharName = new TextBlock { Text = "", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = P.Ink };
        var charPill = new Border
        {
            Background = P.Surface, BorderBrush = P.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 4, 10, 4), Child = stageCharName
        };
        stageActBadge = new TextBlock { Text = "待机", FontSize = 12, FontWeight = FontWeights.Medium, Foreground = P.AccentInk };
        var actPill = new Border
        {
            Background = P.AccentSoft, CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(6, 0, 0, 0), Child = stageActBadge
        };
        var topLeftBadges = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(14, 12, 0, 0) };
        topLeftBadges.Children.Add(charPill);
        topLeftBadges.Children.Add(actPill);

        // Top-right bone toggle inside stage
        var boneInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        boneInner.Children.Add(Glyph("M 3,11 L 11,3 M 2.5,11.5 A 1.5,1.5 0 1 0 2.51,11.5 M 11.5,2.5 A 1.5,1.5 0 1 0 11.51,2.5", P.Ink2, 13));
        boneInner.Children.Add(new TextBlock { Text = "显示骨骼", Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        boneBtn = new Button { Content = boneInner, Style = (System.Windows.Style)Resources["chipBtn"], HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 14, 0) };
        AutomationProperties.SetName(boneBtn, "显示骨骼");
        boneBtn.Click += (o, e) => { bones = !bones; ApplyBoneVisual(); };

        // Bottom subtle drag hint row inside stage
        stageTurnReadout = new TextBlock { Text = "朝向 -132°", FontSize = 12, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center };
        var dragHint = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        dragHint.Children.Add(Glyph("M 4,4 L 1,7 L 4,10 M 10,4 L 13,7 L 10,10 M 1.5,7 L 12.5,7", P.Ink3, 13));
        dragHint.Children.Add(new TextBlock { Text = "按住左右拖动可旋转", FontSize = 12, Foreground = P.Ink3, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var bottomHintDock = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 10) };
        DockPanel.SetDock(dragHint, Dock.Right);
        bottomHintDock.Children.Add(dragHint);
        bottomHintDock.Children.Add(stageTurnReadout);

        var stageGrid = new Grid { MinHeight = 190 };
        stageGrid.Children.Add(new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = view });
        stageGrid.Children.Add(topLeftBadges);
        stageGrid.Children.Add(boneBtn);
        stageGrid.Children.Add(bottomHintDock);

        var stageCard = new Border
        {
            Background = stageBg, BorderBrush = P.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), ClipToBounds = true, Child = stageGrid
        };

        // 2b. Left bottom: Clean low-noise action preview card
        var actHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var actSub = new TextBlock { Text = "点击试看并触发对应反馈", FontSize = 12, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actSub, Dock.Right);
        actHeader.Children.Add(actSub);
        actHeader.Children.Add(new TextBlock { Text = "动作预览", FontSize = 12, FontWeight = FontWeights.Medium, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center });

        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (Act a in Enum.GetValues(typeof(Act)))
        {
            Act cap = a;
            var b = new Button { Content = Acts.Labels[(int)cap], Style = (System.Windows.Style)Resources["chipBtn"], Margin = new Thickness(0, 0, 6, 6) };
            b.Click += (o, e) => { Play(cap); model.Sound(cap); };
            moves[cap] = b;
            wrap.Children.Add(b);
        }
        var actStack = new StackPanel();
        actStack.Children.Add(actHeader);
        actStack.Children.Add(wrap);
        var actCard = new Border
        {
            Background = P.Surface, BorderBrush = P.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 10, 7, 6),
            Margin = new Thickness(0, 12, 0, 0), Child = actStack
        };

        var leftCol = new DockPanel();
        DockPanel.SetDock(actCard, Dock.Bottom);
        leftCol.Children.Add(actCard);
        leftCol.Children.Add(stageCard);

        // 2c. Right column: Modern Inspector Card (340px, flush height with left column)
        tabStyleBtn = new Button { Content = "外观样式", Style = (System.Windows.Style)Resources["segBtn"] };
        tabStyleBtn.Click += (o, e) => Tab(0);
        tabCursorBtn = new Button { Content = "光标设置", Style = (System.Windows.Style)Resources["segBtn"] };
        tabCursorBtn.Click += (o, e) => Tab(1);
        var segGrid = new UniformGrid { Columns = 2 };
        tabStyleBtn.Margin = new Thickness(0, 0, 2, 0);
        tabCursorBtn.Margin = new Thickness(2, 0, 0, 0);
        segGrid.Children.Add(tabStyleBtn);
        segGrid.Children.Add(tabCursorBtn);
        var segShell = new Border { Background = P.SegBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(4), Child = segGrid };
        var segWrap = new Border
        {
            Padding = new Thickness(12, 10, 12, 10),
            BorderBrush = P.Border, BorderThickness = new Thickness(0, 0, 0, 1),
            Child = segShell
        };

        side = new StackPanel { Margin = new Thickness(14, 12, 12, 14) };
        panel = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = side };

        var rightInner = new DockPanel();
        DockPanel.SetDock(segWrap, Dock.Top);
        rightInner.Children.Add(segWrap);
        rightInner.Children.Add(panel);

        var rightCard = new Border
        {
            Width = 340, Margin = new Thickness(16, 0, 0, 0),
            Background = P.Surface, BorderBrush = P.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Child = rightInner
        };

        var mid = new DockPanel { Margin = new Thickness(18, 16, 18, 14) };
        DockPanel.SetDock(rightCard, Dock.Right);
        mid.Children.Add(rightCard);
        mid.Children.Add(leftCol);

        // ---- 3. Bottom style gallery shelf ----
        filterBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        var shelfTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        shelfTitleRow.Children.Add(new TextBlock { Text = "样式列表", FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = P.Ink, VerticalAlignment = VerticalAlignment.Center });
        shelfTitleRow.Children.Add(filterBar);

        var surpriseBtn = MakeIconButton("随机生成", "M 7,1 L 8.5,5 L 12.5,6.5 L 8.5,8 L 7,12 L 5.5,8 L 1.5,6.5 L 5.5,5 Z", P.AccentInk, () =>
        {
            catFilter = "all";
            model.Add(Skin.Surprise());
        });
        surpriseBtn.Background = P.AccentSoft;
        surpriseBtn.BorderBrush = P.AccentBorder;
        surpriseBtn.Foreground = P.AccentInk;

        var copyBtn = MakeIconButton("复制样式", "M 5,5 H 12 V 12 H 5 Z M 3,9 H 2 V 2 H 9 V 3", P.Ink, () =>
        {
            catFilter = "all";
            model.Duplicate();
        });
        copyBtn.Margin = new Thickness(7, 0, 0, 0);

        deleteBtn = MakeIconButton("删除", "M 2,4 H 12 M 5,4 V 2 H 9 V 4 M 10.5,4 L 9.8,12 H 4.2 L 3.5,4", P.Danger, AskDelete);
        deleteBtn.Background = P.DangerSoft;
        deleteBtn.BorderBrush = Brushes.Transparent;
        deleteBtn.Foreground = P.Danger;
        deleteBtn.Margin = new Thickness(7, 0, 0, 0);

        var shelfActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        shelfActions.Children.Add(surpriseBtn);
        shelfActions.Children.Add(copyBtn);
        shelfActions.Children.Add(deleteBtn);

        var bar = new DockPanel { Margin = new Thickness(20, 11, 20, 9), LastChildFill = false };
        DockPanel.SetDock(shelfActions, Dock.Right);
        bar.Children.Add(shelfActions);
        bar.Children.Add(shelfTitleRow);

        gallery = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 20, 10) };
        shelf = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = gallery };
        shelf.PreviewMouseWheel += (o, e) => { shelf.ScrollToHorizontalOffset(shelf.HorizontalOffset - e.Delta); e.Handled = true; };

        var footStack = new StackPanel();
        footStack.Children.Add(bar);
        footStack.Children.Add(shelf);
        var footSurface = new Border
        {
            Background = P.Surface, BorderBrush = P.Border, BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footStack
        };

        var root = new DockPanel { Background = P.Canvas };
        DockPanel.SetDock(headBar, Dock.Top);
        DockPanel.SetDock(footSurface, Dock.Bottom);
        root.Children.Add(headBar);
        root.Children.Add(footSurface);
        root.Children.Add(mid);
        Content = root;

        ApplyBoneVisual();
        ApplyMoveVisuals();
        ApplyTabVisuals();
        UpdateTurnReadout();
    }

    Button MakeIconButton(string text, string pathData, Brush stroke, Action onClick)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(Glyph(pathData, stroke, 13));
        sp.Children.Add(new TextBlock { Text = text, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = sp, Style = (System.Windows.Style)Resources["toolBtn"] };
        AutomationProperties.SetName(b, text);
        b.Click += (o, e) => onClick();
        return b;
    }

    static Viewbox Glyph(string pathData, Brush stroke, double size)
    {
        var path = new Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = stroke,
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        return new Viewbox { Width = size, Height = size, Child = new Canvas { Width = 14, Height = 14, Children = { path } }, VerticalAlignment = VerticalAlignment.Center };
    }

    void ApplyBoneVisual()
    {
        if (boneBtn == null) return;
        bool on = bones && boneBtn.IsEnabled;
        boneBtn.Background = on ? P.AccentSoft : P.Surface;
        boneBtn.BorderBrush = on ? P.AccentBorder : P.Border;
        boneBtn.Foreground = on ? P.AccentInk : P.Ink2;
    }

    void ApplyMoveVisuals()
    {
        foreach (var kv in moves)
        {
            bool active = kv.Key == act;
            kv.Value.Background = active ? P.Accent : P.SurfaceAlt;
            kv.Value.Foreground = active ? P.AccentBtnFg : P.Ink2;
            kv.Value.BorderBrush = active ? Brushes.Transparent : P.Border;
            kv.Value.FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
        }
        if (stageActBadge != null) stageActBadge.Text = Acts.Labels[(int)act];
    }

    void ApplyTabVisuals()
    {
        if (tabStyleBtn == null || tabCursorBtn == null) return;
        tabStyleBtn.Background = tab == 0 ? P.SegActive : Brushes.Transparent;
        tabStyleBtn.Foreground = tab == 0 ? P.Ink : P.Ink2;
        tabStyleBtn.FontWeight = tab == 0 ? FontWeights.SemiBold : FontWeights.Medium;
        tabCursorBtn.Background = tab == 1 ? P.SegActive : Brushes.Transparent;
        tabCursorBtn.Foreground = tab == 1 ? P.Ink : P.Ink2;
        tabCursorBtn.FontWeight = tab == 1 ? FontWeights.SemiBold : FontWeights.Medium;
    }

    void RefreshYarnButton()
    {
        if (yarnBtnText == null || yarnBtn == null) return;
        bool active = hasYarn != null ? hasYarn() : localYarn;
        yarnBtnText.Text = active ? "收起毛线球" : "丢个毛线球";
        yarnBtn.IsEnabled = model.set.enabled;
        yarnBtn.Background = active ? P.AccentSoft : P.SurfaceAlt;
        yarnBtn.BorderBrush = active ? P.AccentBorder : P.Border;
        yarnBtn.Foreground = active ? P.AccentInk : P.Ink2;
    }

    void UpdateTurnReadout()
    {
        if (stageTurnReadout == null) return;
        int deg = (int)Math.Round(anim.heading * 180.0 / Math.PI);
        stageTurnReadout.Text = $"朝向 {deg}°";
    }

    void Play(Act a)
    {
        act = a;
        ApplyMoveVisuals();
        anim.play(a, true);
    }

    void Tab(int i)
    {
        tab = i;
        ApplyTabVisuals();
        form = "";
        Fill();
        panel?.ScrollToTop();
    }

    void Tick(object o, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == last || WindowState == WindowState.Minimized) return;
        float dt = last == TimeSpan.Zero ? 1 / 60f : M.clamp((float)(now - last).TotalSeconds, 0.001f, 0.05f);
        last = now;
        anim.gait = act == Act.run ? 2.7f : 1.5f;
        anim.step(dt);
        if (act.Duration() != null && anim.finished) Play(Act.idle);
        double z = 436 / 240.0 * VisualTreeHelper.GetDpi(this).DpiScaleX;
        int w = (int)(240 * z), h = (int)(220 * z);
        if (canvas == null || canvas.w != w)
        {
            canvas?.Dispose();
            canvas = new Surface(w, h);
            frame = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        }
        if (stage != null && stage.Source != frame) stage.Source = frame;
        Still.Live(canvas, anim, model.Current, (float)z, 0, 0, bones);
        Native.GdiFlush();
        frame.WritePixels(new Int32Rect(0, 0, w, h), canvas.bits, w * h * 4, w * 4);
    }

    static readonly Dictionary<string, BitmapSource> thumbs = new Dictionary<string, BitmapSource>();
    static BitmapSource Source(System.Drawing.Bitmap b)
    {
        using (b)
        {
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try { var s = BitmapSource.Create(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32, null, d.Scan0, d.Stride * d.Height, d.Stride); s.Freeze(); return s; }
            finally { b.UnlockBits(d); }
        }
    }
    public static System.Drawing.Bitmap ThumbPicture(Style s, int px) => Still.Image(s, heading: -2.2f, scale: px / (s.animal == Animal.picture ? 136f : 142f) + 0.0001f, crop: s.animal == Animal.picture ? new System.Drawing.RectangleF(52, 40, 136, 136) : new System.Drawing.RectangleF(52, 38, 142, 142));
    static BitmapSource Thumb(Style s)
    {
        if (thumbs.TryGetValue(s.Key, out var hit)) return hit;
        if (thumbs.Count > 150) thumbs.Clear();
        return thumbs[s.Key] = Source(ThumbPicture(s, 144));
    }

    static string CategoryOf(Style s)
    {
        if (s.animal == Animal.picture) return "sticker";
        if (s.animal == Animal.cat) return "cat";
        return "pet";
    }

    void RefreshFilters(List<Style> all, int customCount)
    {
        if (filterBar == null) return;
        if (catFilter == "custom" && customCount == 0) catFilter = "all";
        filterBar.Children.Clear();
        var items = new List<(string id, string label)>
        {
            ("all", $"全部 {all.Count}"),
            ("cat", "猫咪"),
            ("pet", "萌宠"),
            ("sticker", "贴纸")
        };
        if (customCount > 0) items.Add(("custom", $"我的 {customCount}"));

        foreach (var item in items)
        {
            string fid = item.id;
            bool on = catFilter == fid;
            var b = new Button
            {
                Content = item.label,
                Style = (System.Windows.Style)Resources["filterBtn"],
                Background = on ? P.AccentSoft : Brushes.Transparent,
                Foreground = on ? P.AccentInk : P.Ink3,
                FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
                Margin = new Thickness(0, 0, 2, 0)
            };
            b.Click += (o, e) => { catFilter = fid; listed = ""; Refresh(); };
            filterBar.Children.Add(b);
        }
    }

    void Refresh()
    {
        var s = model.Current;
        power.IsChecked = model.set.enabled;
        powerDot.Fill = model.set.enabled ? P.Ok : P.Ink3;
        powerLabel.Text = model.set.enabled ? "运行中" : "已暂停";
        powerLabel.Foreground = model.set.enabled ? P.Ink : P.Ink3;
        stageCharName.Text = s.name;
        deleteBtn.Visibility = s.IsBuiltin ? Visibility.Collapsed : Visibility.Visible;
        boneBtn.IsEnabled = s.animal != Animal.picture;
        ApplyBoneVisual();
        RefreshYarnButton();

        if (shown != s.Key)
        {
            shown = s.Key;
            badge.Source = Source(Still.Head(s, 64));
        }

        var customSnap = model.CustomSnapshot();
        var list = customSnap.Reverse().Concat(Skin.Builtins).ToList();
        RefreshFilters(list, customSnap.Length);
        var shownList = list.Where(x => catFilter == "all" || (catFilter == "custom" ? !x.IsBuiltin : CategoryOf(x) == catFilter)).ToList();
        string now = P.Dark + "|" + catFilter + "|" + s.id + "|" + string.Join("\n", shownList.Select(x => x.Key));

        if (listed != now)
        {
            listed = now;
            gallery.Children.Clear();
            Button on = null;
            foreach (var x in shownList)
            {
                bool active = x.id == s.id;
                var cardGrid = new Grid { Width = 72 };
                var content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                content.Children.Add(new Image { Source = Thumb(x), Width = 62, Height = 62 });
                content.Children.Add(new TextBlock
                {
                    Text = x.name, FontSize = 12, TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0),
                    Foreground = active ? P.AccentInk : P.Ink,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium
                });
                cardGrid.Children.Add(content);
                if (!x.IsBuiltin)
                {
                    cardGrid.Children.Add(new Ellipse
                    {
                        Width = 6, Height = 6, Fill = P.Accent,
                        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 1, 1, 0), ToolTip = "自定义样式"
                    });
                }
                var b = new Button
                {
                    Content = cardGrid,
                    Style = (System.Windows.Style)Resources["tile"],
                    Margin = new Thickness(0, 0, 8, 0),
                    Background = active ? P.AccentSoft : P.SurfaceAlt,
                    BorderBrush = active ? P.AccentBorder : P.Border
                };
                AutomationProperties.SetName(b, x.name);
                string id = x.id;
                b.Click += (o, e) => model.Select(id);
                gallery.Children.Add(b);
                if (active) on = b;
            }
            on?.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { if (on.IsDescendantOf(shelf)) on.BringIntoView(); }));
        }
        Fill();
    }

    void AskDelete()
    {
        var s = model.Current;
        if (System.Windows.MessageBox.Show(this, "确定要删除“" + s.name + "”吗？删除后无法恢复。", "删除样式", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK)
            model.Remove(s);
    }

    // ---- Right inspector panel (rebuilt only when structural rows change) ----
    void Fill()
    {
        var s = model.Current;
        string need = tab == 1 ? ("cursor|" + P.Dark) : $"{P.Dark} {s.animal} {s.pattern == Pattern.solid} {s.accessory == Accessory.none}";
        if (need != form)
        {
            form = need;
            updateNote = null;
            checkUpdateBtn = null;
            side.Children.Clear();
            updates.Clear();
            if (tab == 0) StyleForm(s);
            else CursorForm();
        }
        filling = true;
        foreach (var u in updates) u(s);
        filling = false;
        RefreshUpdateUi();
    }

    void RefreshUpdateUi()
    {
        if (updateNote != null) updateNote.Text = updater != null ? updater.StatusText : "尚未检查，可点击右侧按钮手动检查";
        if (checkUpdateBtn != null) checkUpdateBtn.IsEnabled = updater != null && !updater.Busy;
    }

    void Section(string title, bool topBorder = true)
    {
        if (topBorder) side.Children.Add(new Border { Height = 1, Background = P.Border, Margin = new Thickness(0, 10, 0, 10) });
        side.Children.Add(new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = P.Ink3, Margin = new Thickness(0, 0, 0, 8) });
    }

    void Row(string label, FrameworkElement control, double labelWidth = 96)
    {
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 9), MinHeight = 30 };
        var l = new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = P.Ink, VerticalAlignment = VerticalAlignment.Center, Width = labelWidth };
        AutomationProperties.SetName(control, label);
        control.VerticalAlignment = VerticalAlignment.Center;
        d.Children.Add(l);
        d.Children.Add(control);
        side.Children.Add(d);
    }

    void Words(string label, Func<Style, string> get, Action<Style, string> put, int max = 40)
    {
        var b = new TextBox { MaxLength = max };
        b.TextChanged += (o, e) => { if (!filling) model.Edit(s => put(s, b.Text)); };
        updates.Add(s => { if (b.Text != get(s)) b.Text = get(s); });
        Row(label, b);
    }

    void Pick(string label, string[] names, Func<Style, int> get, Action<Style, int> put)
    {
        var b = new ComboBox { ItemsSource = names };
        b.SelectionChanged += (o, e) => { if (!filling && b.SelectedIndex >= 0) model.Edit(s => put(s, b.SelectedIndex)); };
        updates.Add(s => b.SelectedIndex = get(s));
        Row(label, b);
    }

    void Slide(string label, double lo, double hi, Func<Style, double> get, Action<Style, double> put, Func<double, string> format)
    {
        var readout = new TextBlock { FontSize = 12, Foreground = P.Ink2, VerticalAlignment = VerticalAlignment.Center };
        var badgeBox = new Border
        {
            Background = P.SurfaceAlt, CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 1, 6, 1), Child = readout
        };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        DockPanel.SetDock(badgeBox, Dock.Right);
        top.Children.Add(badgeBox);
        top.Children.Add(new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = P.Ink, VerticalAlignment = VerticalAlignment.Center });

        var sl = new Slider { Minimum = lo, Maximum = hi, SmallChange = (hi - lo) / 50, LargeChange = (hi - lo) / 10 };
        AutomationProperties.SetName(sl, label);
        sl.ValueChanged += (o, e) =>
        {
            readout.Text = format(sl.Value);
            if (!filling) model.Edit(s => put(s, sl.Value));
        };
        updates.Add(s =>
        {
            double v = get(s);
            if (Math.Abs(sl.Value - v) > 1e-4) sl.Value = v;
            readout.Text = format(v);
        });

        var box = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
        box.Children.Add(top);
        box.Children.Add(sl);
        side.Children.Add(box);
    }

    void Tint(string label, Func<Style, string> get, Action<Style, string> put)
    {
        var dot = new Ellipse { Width = 15, Height = 15, Stroke = P.BorderStrong, StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center };
        var hexLabel = new TextBlock { FontSize = 12, Foreground = P.Ink2, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var inner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        inner.Children.Add(dot);
        inner.Children.Add(hexLabel);

        var b = new Button { Content = inner, Style = (System.Windows.Style)Resources["colorBtn"], HorizontalAlignment = HorizontalAlignment.Right };
        b.Click += (o, e) =>
        {
            using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = Skin.Rgb(get(model.Current)) })
                if (d.ShowDialog(new WinOwner(this)) == System.Windows.Forms.DialogResult.OK)
                {
                    string h = Skin.Hex(d.Color.R, d.Color.G, d.Color.B);
                    model.Edit(s => put(s, h));
                }
        };
        updates.Add(s =>
        {
            string h = get(s);
            var rgb = Skin.Rgb(h);
            var br = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
            br.Freeze();
            dot.Fill = br;
            hexLabel.Text = "#" + h.ToUpperInvariant();
        });
        Row(label, b, 150);
    }

    sealed class WinOwner : System.Windows.Forms.IWin32Window { readonly Window w; public WinOwner(Window w) { this.w = w; } public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(w).Handle; }

    CheckBox SwitchRow(string title, string desc, Func<bool> get, Action<bool> put)
    {
        var sw = new CheckBox { Style = (System.Windows.Style)Resources["switch"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        AutomationProperties.SetName(sw, title);
        sw.Click += (o, e) => put(sw.IsChecked == true);
        updates.Add(s => sw.IsChecked = get());

        var textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textCol.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = P.Ink, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrEmpty(desc))
            textCol.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = P.Ink3, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), LineHeight = 16.5 });

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(sw, Dock.Right);
        row.Children.Add(sw);
        row.Children.Add(textCol);
        side.Children.Add(row);
        return sw;
    }

    void StyleForm(Style s)
    {
        Words("名称", x => x.name, (x, v) => x.name = v);
        var tipRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        tipRow.Children.Add(Glyph("M 7,1.5 A 5.5,5.5 0 1 1 6.99,1.5 Z M 7,6 V 9.5 M 7,4 V 4.3", P.AccentInk, 13));
        tipRow.Children.Add(new TextBlock { Text = "修改任意项将自动另存为你的专属样式", FontSize = 12, Foreground = P.AccentInk, Margin = new Thickness(6, 0, 0, 0), TextWrapping = TextWrapping.Wrap });
        var tipBox = new Border
        {
            Background = P.AccentSoft, CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 10),
            Child = tipRow
        };
        updates.Add(x => tipBox.Visibility = x.IsBuiltin ? Visibility.Visible : Visibility.Collapsed);
        side.Children.Add(tipBox);
        Pick("角色类型", Skin.AnimalLabels, x => (int)x.animal, (x, i) =>
        {
            var a = (Animal)i;
            if (x.word == Skin.Word(x.animal)) x.word = Skin.Word(a);
            if (a == Animal.fox) x.fluff = 2.4f;
            else if (x.animal == Animal.fox) x.fluff = 1;
            x.animal = a;
        });

        if (s.animal == Animal.picture)
        {
            Section("图片与表情");
            Words("表情符号", x => x.emoji, (x, v) => { x.emoji = Last(v); x.imageFile = null; });
            var kbdLine = new WrapPanel { Margin = new Thickness(0, 0, 0, 10), VerticalAlignment = VerticalAlignment.Center };
            kbdLine.Children.Add(new TextBlock { Text = "按下 ", FontSize = 12, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center });
            kbdLine.Children.Add(Keycap("Win"));
            kbdLine.Children.Add(new TextBlock { Text = " + ", FontSize = 12, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center });
            kbdLine.Children.Add(Keycap("."));
            kbdLine.Children.Add(new TextBlock { Text = " 打开系统表情面板", FontSize = 12, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center });
            side.Children.Add(kbdLine);

            var pickBtn = MakeIconButton("使用自定义图片…", "M 2,2 H 12 V 12 H 2 Z M 2,10 L 5.5,6.5 L 8.5,9.5 L 10.5,7.5 L 12,9", P.Ink, ChoosePicture);
            pickBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            pickBtn.BorderBrush = P.BorderStrong;
            side.Children.Add(pickBtn);
        }
        else
        {
            Section("毛色与花纹");
            Pick("花纹", Skin.PatternLabels, x => (int)x.pattern, (x, i) => x.pattern = (Pattern)i);
            Tint("主毛色", x => x.fur, (x, v) => x.fur = v);
            if (s.pattern != Pattern.solid || s.animal == Animal.bear) Tint("辅毛色", x => x.fur2, (x, v) => x.fur2 = v);
            Tint("耳廓内侧", x => x.inner, (x, v) => x.inner = v);

            Section("面部细节");
            Tint("眼睛颜色", x => x.eye, (x, v) => x.eye = v);
            Tint("瞳孔颜色", x => x.pupil, (x, v) => x.pupil = v);
            Slide("眼睛大小", 0.6, 1.4, x => x.eyeSize, (x, v) => x.eyeSize = (float)v, v => v.ToString("0.00", CultureInfo.InvariantCulture) + "×");
            Slide("瞳孔大小", 0.3, 0.95, x => x.pupilSize, (x, v) => x.pupilSize = (float)v, v => v.ToString("0.00", CultureInfo.InvariantCulture) + "×");
            if (s.animal == Animal.cat || s.animal == Animal.bunny || s.animal == Animal.bear)
                SwitchRow("显示小鼻子", "", () => model.Current.nose, v => model.Edit(x => x.nose = v));

            Section("体型比例");
            Slide("胖瘦", 0.8, 1.35, x => x.chub, (x, v) => x.chub = (float)v, v => v.ToString("0.00", CultureInfo.InvariantCulture) + "×");
            Slide("头部大小", 0.8, 1.25, x => x.head, (x, v) => x.head = (float)v, v => v.ToString("0.00", CultureInfo.InvariantCulture) + "×");
            Slide("耳朵大小", 0.5, 1.5, x => x.ears, (x, v) => x.ears = (float)v, v => v.ToString("0.00", CultureInfo.InvariantCulture) + "×");
            Slide("尾巴长度", 0.4, 1.3, x => x.tail, (x, v) => x.tail = (float)v, v => v.ToString("0.00", CultureInfo.InvariantCulture) + "×");
            if (s.animal != Animal.bunny && s.animal != Animal.bear)
                Slide("尾巴蓬松度", 0.8, 3, x => x.fluff, (x, v) => x.fluff = (float)v, v => v.ToString("0.0", CultureInfo.InvariantCulture) + "×");

            Section("配饰");
            Pick("佩戴配饰", Skin.AccessoryLabels, x => (int)x.accessory, (x, i) => x.accessory = (Accessory)i);
            if (s.accessory != Accessory.none) Tint("配饰颜色", x => x.accessoryColor, (x, v) => x.accessoryColor = v);
        }

        Section("贴纸与气泡");
        Tint("描边颜色", x => x.outline, (x, v) => x.outline = v);
        Slide("描边粗细", 0, 2, x => x.outlineWidth, (x, v) => x.outlineWidth = (float)v, v => v.ToString("0.0", CultureInfo.InvariantCulture) + " px");
        Words("叫声台词", x => x.word, (x, v) => x.word = v, 10);
        Tint("爱心与星星", x => x.accent, (x, v) => x.accent = v);
    }

    static string Last(string v)
    {
        var e = StringInfo.GetTextElementEnumerator(v);
        string l = "";
        while (e.MoveNext())
        {
            var t = e.GetTextElement();
            l = l.EndsWith("\u200D") || t == "\uFE0F" || t == "\u200D" || t.StartsWith("\u200D") ? l + t : t;
        }
        return l;
    }

    void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "请选择一张图片（透明背景的 PNG 效果最佳）", Filter = "图片文件|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff" };
        if (d.ShowDialog(this) != true) return;
        try { using (System.Drawing.Image.FromFile(d.FileName)) { } model.UsePicture(d.FileName); }
        catch (Exception e) when (e is OutOfMemoryException || e is System.IO.IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            System.Windows.MessageBox.Show(this, "无法打开该图片，请尝试 PNG 或 JPEG 格式。", "猫咪光标");
        }
    }

    Border Keycap(string text) => new Border
    {
        Background = P.KbdBg, BorderBrush = P.KbdBorder, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(1, 0, 1, 0),
        Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = P.Ink }
    };

    void CursorForm()
    {
        var c = model.set;
        Slider vol = null;
        CheckBox dot = null;

        Slider Level(string label, double lo, double hi, Func<double> get, Action<double> put, Func<double, string> format)
        {
            var readout = new TextBlock { FontSize = 12, Foreground = P.Ink2, VerticalAlignment = VerticalAlignment.Center };
            var badgeBox = new Border { Background = P.SurfaceAlt, CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Child = readout };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            DockPanel.SetDock(badgeBox, Dock.Right);
            top.Children.Add(badgeBox);
            top.Children.Add(new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = P.Ink, VerticalAlignment = VerticalAlignment.Center });

            var sl = new Slider { Minimum = lo, Maximum = hi, SmallChange = (hi - lo) / 50, LargeChange = (hi - lo) / 10 };
            AutomationProperties.SetName(sl, label);
            sl.ValueChanged += (o, e) =>
            {
                readout.Text = format(sl.Value);
                if (!filling) { put(sl.Value); model.SaveSoon(); }
            };
            updates.Add(s =>
            {
                double v = get();
                if (Math.Abs(sl.Value - v) > 1e-4) sl.Value = v;
                readout.Text = format(v);
            });

            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            box.Children.Add(top);
            box.Children.Add(sl);
            side.Children.Add(box);
            return sl;
        }

        Level("光标大小", 36, 150, () => c.size, v => c.size = v, v => ((int)Math.Round(v)) + " px");
        Level("不透明度", 0.3, 1, () => c.opacity, v => c.opacity = v, v => ((int)Math.Round(v * 100)) + "%");

        // Appearance theme switcher (Daylight / Night / System)
        Section("界面主题");
        var themeGrid = new UniformGrid { Columns = 3 };
        var themeBtns = new List<(string key, Button btn)>();
        foreach (var item in new[] { ("light", "晴日暖白"), ("dark", "暗夜护眼"), ("system", "跟随系统") })
        {
            string tk = item.Item1;
            var tb = new Button { Content = item.Item2, Style = (System.Windows.Style)Resources["segBtn"], FontSize = 12, Height = 28 };
            tb.Click += (o, e) => model.SetTheme(tk);
            themeBtns.Add((tk, tb));
            themeGrid.Children.Add(tb);
        }
        updates.Add(s =>
        {
            foreach (var tb in themeBtns)
            {
                bool on = model.set.theme == tb.key;
                tb.btn.Background = on ? P.SegActive : Brushes.Transparent;
                tb.btn.Foreground = on ? P.Ink : P.Ink2;
                tb.btn.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            }
        });
        side.Children.Add(new Border
        {
            Background = P.SegBg, CornerRadius = new CornerRadius(9), Padding = new Thickness(3),
            Margin = new Thickness(0, 0, 0, 6), Child = themeGrid
        });

        Section("指针与智能避让");
        SwitchRow("隐藏系统默认箭头", "仅替换普通箭头，保留输入与缩放指针", () => c.hidePointer, v => { c.hidePointer = v; if (dot != null) dot.IsEnabled = v; model.SaveSoon(); });
        dot = SwitchRow("点击位置显示小圆点", "方便精准定位点击热区", () => c.showDot, v => { c.showDot = v; model.SaveSoon(); });
        dot.IsEnabled = c.hidePointer;
        SwitchRow("打字时自动避让", "键入文字时轻柔淡出不遮挡内容", () => c.hideTyping, v => { c.hideTyping = v; model.SaveSoon(); });
        SwitchRow("长时间离开时自动打盹", "静置后坐下并在 40 秒后入睡省电", () => c.naps, v => { c.naps = v; model.SaveSoon(); });

        Section("音效与启动");
        SwitchRow("开启互动音效", "点击轻拍、滚轮打滚与专属叫声", () => c.sounds, v => { c.sounds = v; if (vol != null) vol.IsEnabled = v; model.SaveSoon(); model.Sound(Act.meow); });
        vol = Level("音效音量", 0.05, 1, () => c.soundVolume, v => { c.soundVolume = v; model.Sound(Act.meow); }, v => ((int)Math.Round(v * 100)) + "%");
        vol.IsEnabled = c.sounds;
        SwitchRow("开机自动启动", "登录 Windows 后静默驻留托盘", () => model.AtLogin, v =>
        {
            try { model.AtLogin = v; }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException)
            {
                System.Windows.MessageBox.Show(this, "Windows 未允许此操作：" + e.Message, "猫咪光标");
            }
            Fill();
        });

        Section("应用更新");
        SwitchRow("自动检查更新", "启动后静默拉取签名更新源", () => c.autoCheckUpdates, v => { c.autoCheckUpdates = v; model.SaveSoon(); });
        var updStack = new StackPanel();
        var updateRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        checkUpdateBtn = new Button
        {
            Content = "检查更新", Style = (System.Windows.Style)Resources["chipBtn"],
            Background = P.Surface, Foreground = P.Ink, BorderBrush = P.BorderStrong
        };
        checkUpdateBtn.Click += (o, e) => updater?.CheckManual();
        DockPanel.SetDock(checkUpdateBtn, Dock.Right);
        updateRow.Children.Add(checkUpdateBtn);
        updateRow.Children.Add(new TextBlock { Text = "当前版本 v" + UpdateProtocol.CurrentVersionText, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = P.Ink, VerticalAlignment = VerticalAlignment.Center });
        updateNote = new TextBlock { Text = updater != null ? updater.StatusText : "尚未检查，可点击右侧按钮手动检查", FontSize = 12, Foreground = P.Ink3, TextWrapping = TextWrapping.Wrap, LineHeight = 17 };
        updStack.Children.Add(updateRow);
        updStack.Children.Add(updateNote);
        side.Children.Add(new Border
        {
            Background = P.SurfaceAlt, BorderBrush = P.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(11, 9, 11, 9),
            Margin = new Thickness(0, 0, 0, 4), Child = updStack
        });
        RefreshUpdateUi();

        Section("互动反应速查");
        var cheatGrid = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 8) };
        foreach (var kv in new[]
        {
            ("点击", "伸爪轻拍"), ("拖拽", "双爪拉动"),
            ("滚轮", "蜷团打滚"), ("调音量", "张嘴叫一声"),
            ("轻晃", "呼噜转圈"), ("猛摇", "转圈晕倒"),
            ("启动中", "歪头等待"), ("静置", "坐下入睡")
        })
        {
            var rowDock = new DockPanel();
            var rightTxt = new TextBlock { Text = kv.Item2, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = P.Ink };
            DockPanel.SetDock(rightTxt, Dock.Right);
            rowDock.Children.Add(rightTxt);
            rowDock.Children.Add(new TextBlock { Text = kv.Item1, FontSize = 12, Foreground = P.Ink3 });
            cheatGrid.Children.Add(new Border
            {
                Background = P.SurfaceAlt, CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(3), Child = rowDock
            });
        }
        side.Children.Add(cheatGrid);

        var hotkeyRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };
        hotkeyRow.Children.Add(new TextBlock { Text = "全局开关：", FontSize = 12, Foreground = P.Ink3, VerticalAlignment = VerticalAlignment.Center });
        string[] keys = { "Ctrl", "Alt", "Shift", "C" };
        for (int i = 0; i < keys.Length; i++)
        {
            if (i > 0) hotkeyRow.Children.Add(new TextBlock { Text = "+", FontSize = 12, Foreground = P.Ink3, Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
            hotkeyRow.Children.Add(Keycap(keys[i]));
        }
        side.Children.Add(hotkeyRow);
    }

    /// For the tests: a crisp DPI-aware picture of the window's contents.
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
            g.DrawRectangle(P.Canvas, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            g.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        r.Render(v);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(r));
        using (var f = System.IO.File.Create(path)) e.Save(f);
    }

    public IEnumerable<string> ClickEverything()     // for the tests: presses every move, tab and style
    {
        void Press(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        foreach (var m in moves) { Press(m.Value); yield return "move " + m.Key; }
        Press(tabCursorBtn); yield return "cursor tab";
        Press(tabStyleBtn); yield return "style tab";
        Press(boneBtn); yield return "bones on";
        Press(boneBtn); yield return "bones off";
        if (catFilter != "all") { catFilter = "all"; listed = ""; Refresh(); }
        for (int i = 0; i < gallery.Children.Count; i++)
        {
            Press((Button)gallery.Children[i]);
            yield return "style " + model.Current.name;
        }
    }
}
