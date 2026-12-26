using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;
using DrawingColor = System.Drawing.Color;
using DrawingFont = System.Drawing.Font;

/// Shared design tokens for the Daylight Atelier (light) and Night Guard (dark) themes.
sealed class UiPalette
{
    public bool Dark;
    public string CanvasHex, SurfaceHex, SurfaceAltHex, SurfaceHoverHex;
    public string StageTopHex, StageBotHex;
    public string BorderHex, BorderStrongHex;
    public string InkHex, Ink2Hex, Ink3Hex;
    public string AccentHex, AccentHoverHex, AccentBtnFgHex, AccentSoftHex, AccentBorderHex, AccentInkHex;
    public string OkHex, DangerHex, DangerSoftHex;
    public string WarnBgHex, WarnBorderHex, WarnInkHex;
    public string SegBgHex, SegActiveHex, TrackHex, ScrollThumbHex, ScrollThumbHoverHex;
    public string KbdBgHex, KbdBorderHex, PopupBgHex;

    public MediaBrush Canvas => Brush(CanvasHex);
    public MediaBrush Surface => Brush(SurfaceHex);
    public MediaBrush SurfaceAlt => Brush(SurfaceAltHex);
    public MediaBrush SurfaceHover => Brush(SurfaceHoverHex);
    public MediaBrush Border => Brush(BorderHex);
    public MediaBrush BorderStrong => Brush(BorderStrongHex);
    public MediaBrush Ink => Brush(InkHex);
    public MediaBrush Ink2 => Brush(Ink2Hex);
    public MediaBrush Ink3 => Brush(Ink3Hex);
    public MediaBrush Accent => Brush(AccentHex);
    public MediaBrush AccentHover => Brush(AccentHoverHex);
    public MediaBrush AccentBtnFg => Brush(AccentBtnFgHex);
    public MediaBrush AccentSoft => Brush(AccentSoftHex);
    public MediaBrush AccentBorder => Brush(AccentBorderHex);
    public MediaBrush AccentInk => Brush(AccentInkHex);
    public MediaBrush Ok => Brush(OkHex);
    public MediaBrush Danger => Brush(DangerHex);
    public MediaBrush DangerSoft => Brush(DangerSoftHex);
    public MediaBrush WarnBg => Brush(WarnBgHex);
    public MediaBrush WarnBorder => Brush(WarnBorderHex);
    public MediaBrush WarnInk => Brush(WarnInkHex);
    public MediaBrush SegBg => Brush(SegBgHex);
    public MediaBrush SegActive => Brush(SegActiveHex);
    public MediaBrush Track => Brush(TrackHex);
    public MediaBrush KbdBg => Brush(KbdBgHex);
    public MediaBrush KbdBorder => Brush(KbdBorderHex);

    public static MediaColor ColorOf(string hex) => (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
    public static SolidColorBrush Brush(string hex) { var b = new SolidColorBrush(ColorOf(hex)); b.Freeze(); return b; }
    public static DrawingColor GdiColor(string hex)
    {
        var c = ColorOf(hex);
        return DrawingColor.FromArgb(c.A, c.R, c.G, c.B);
    }
}

/// Central visual system: palette resolution, crisp ClearType typography, custom WPF control templates, DWM titlebar dark mode, and WinForms tray menu renderer.
static class UiTheme
{
    public static readonly MediaFontFamily UiFont = new MediaFontFamily("Noto Sans SC, Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");

    public static readonly UiPalette Light = new UiPalette
    {
        Dark = false,
        CanvasHex = "#F3F2EE",
        SurfaceHex = "#FFFFFF",
        SurfaceAltHex = "#F7F6F2",
        SurfaceHoverHex = "#EFECE5",
        StageTopHex = "#FAF9F5",
        StageBotHex = "#F0EEE8",
        BorderHex = "#181C1917",
        BorderStrongHex = "#291C1917",
        InkHex = "#1C1917",
        Ink2Hex = "#57534E",
        Ink3Hex = "#78716C",
        AccentHex = "#D99116",
        AccentHoverHex = "#C27E0D",
        AccentBtnFgHex = "#FFFFFF",
        AccentSoftHex = "#FEF7E7",
        AccentBorderHex = "#EAB338",
        AccentInkHex = "#8C5705",
        OkHex = "#16A34A",
        DangerHex = "#DC2626",
        DangerSoftHex = "#FEF2F2",
        WarnBgHex = "#FFF8E6",
        WarnBorderHex = "#F0C35A",
        WarnInkHex = "#855200",
        SegBgHex = "#EAE8E1",
        SegActiveHex = "#FFFFFF",
        TrackHex = "#E2DFD6",
        ScrollThumbHex = "#301C1917",
        ScrollThumbHoverHex = "#581C1917",
        KbdBgHex = "#FFFFFF",
        KbdBorderHex = "#DCD9CF",
        PopupBgHex = "#FFFFFF"
    };

    public static readonly UiPalette Dark = new UiPalette
    {
        Dark = true,
        CanvasHex = "#171615",
        SurfaceHex = "#201F1D",
        SurfaceAltHex = "#282624",
        SurfaceHoverHex = "#322F2C",
        StageTopHex = "#232220",
        StageBotHex = "#1A1917",
        BorderHex = "#18FFFAF0",
        BorderStrongHex = "#2BFFFAF0",
        InkHex = "#F5F4F0",
        Ink2Hex = "#B8B3AA",
        Ink3Hex = "#8F8980",
        AccentHex = "#EAB338",
        AccentHoverHex = "#F5C34E",
        AccentBtnFgHex = "#171615",
        AccentSoftHex = "#28EAB338",
        AccentBorderHex = "#8EEAB338",
        AccentInkHex = "#FAD375",
        OkHex = "#22C55E",
        DangerHex = "#F87171",
        DangerSoftHex = "#26F87171",
        WarnBgHex = "#22EAB338",
        WarnBorderHex = "#70EAB338",
        WarnInkHex = "#FBD37A",
        SegBgHex = "#141312",
        SegActiveHex = "#2B2926",
        TrackHex = "#38342F",
        ScrollThumbHex = "#30FFFAF0",
        ScrollThumbHoverHex = "#58FFFAF0",
        KbdBgHex = "#2B2926",
        KbdBorderHex = "#423E38",
        PopupBgHex = "#252321"
    };

    public static bool SystemPrefersDark()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                if (k?.GetValue("AppsUseLightTheme") is int v) return v == 0;
            }
        }
        catch { }
        return false;
    }

    public static bool IsDark(string pref) => pref == "dark" || (pref == "system" && SystemPrefersDark());
    public static UiPalette For(string pref) => IsDark(pref) ? Dark : Light;
    public static UiPalette ForDark(bool dark) => dark ? Dark : Light;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void ApplyWindowChrome(Window w, UiPalette p)
    {
        w.Background = p.Canvas;
        w.Foreground = p.Ink;
        w.FontFamily = UiFont;
        w.FontSize = 13;
        w.UseLayoutRounding = true;
        w.SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(w, TextRenderingMode.ClearType);
        RenderOptions.SetClearTypeHint(w, ClearTypeHint.Enabled);

        void ApplyDwm()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(w).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = p.Dark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            }
            catch { }
        }
        if (new WindowInteropHelper(w).Handle != IntPtr.Zero) ApplyDwm();
        else w.SourceInitialized += (o, e) => ApplyDwm();
    }

    public static ResourceDictionary BuildResources(UiPalette p)
    {
        string xaml = $@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <SolidColorBrush x:Key='C.Canvas' Color='{p.CanvasHex}'/>
  <SolidColorBrush x:Key='C.Surface' Color='{p.SurfaceHex}'/>
  <SolidColorBrush x:Key='C.SurfaceAlt' Color='{p.SurfaceAltHex}'/>
  <SolidColorBrush x:Key='C.SurfaceHover' Color='{p.SurfaceHoverHex}'/>
  <SolidColorBrush x:Key='C.Border' Color='{p.BorderHex}'/>
  <SolidColorBrush x:Key='C.BorderStrong' Color='{p.BorderStrongHex}'/>
  <SolidColorBrush x:Key='C.Ink' Color='{p.InkHex}'/>
  <SolidColorBrush x:Key='C.Ink2' Color='{p.Ink2Hex}'/>
  <SolidColorBrush x:Key='C.Ink3' Color='{p.Ink3Hex}'/>
  <SolidColorBrush x:Key='C.Accent' Color='{p.AccentHex}'/>
  <SolidColorBrush x:Key='C.AccentHover' Color='{p.AccentHoverHex}'/>
  <SolidColorBrush x:Key='C.AccentBtnFg' Color='{p.AccentBtnFgHex}'/>
  <SolidColorBrush x:Key='C.AccentSoft' Color='{p.AccentSoftHex}'/>
  <SolidColorBrush x:Key='C.AccentBorder' Color='{p.AccentBorderHex}'/>
  <SolidColorBrush x:Key='C.AccentInk' Color='{p.AccentInkHex}'/>
  <SolidColorBrush x:Key='C.Danger' Color='{p.DangerHex}'/>
  <SolidColorBrush x:Key='C.DangerSoft' Color='{p.DangerSoftHex}'/>
  <SolidColorBrush x:Key='C.Track' Color='{p.TrackHex}'/>
  <SolidColorBrush x:Key='C.ScrollThumb' Color='{p.ScrollThumbHex}'/>
  <SolidColorBrush x:Key='C.ScrollThumbHover' Color='{p.ScrollThumbHoverHex}'/>
  <SolidColorBrush x:Key='C.PopupBg' Color='{p.PopupBgHex}'/>

  <Style x:Key='focus'>
    <Setter Property='Control.Template'>
      <Setter.Value>
        <ControlTemplate>
          <Border Margin='-2' CornerRadius='10' BorderThickness='2' BorderBrush='{{StaticResource C.Accent}}'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern rounded pill / action chip button -->
  <Style x:Key='chipBtn' TargetType='Button'>
    <Setter Property='Background' Value='{{StaticResource C.SurfaceAlt}}'/>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink2}}'/>
    <Setter Property='BorderBrush' Value='{{StaticResource C.Border}}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='{{TemplateBinding BorderThickness}}' CornerRadius='8' Height='28' Padding='11,0' SnapsToDevicePixels='True'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.86'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.70'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.42'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Toolbar / secondary button (32px height) -->
  <Style x:Key='toolBtn' TargetType='Button'>
    <Setter Property='Background' Value='{{StaticResource C.SurfaceAlt}}'/>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink}}'/>
    <Setter Property='BorderBrush' Value='{{StaticResource C.Border}}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='{{TemplateBinding BorderThickness}}' CornerRadius='8' Height='30' Padding='11,0' SnapsToDevicePixels='True'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.86'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.70'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.42'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Segmented tab button -->
  <Style x:Key='segBtn' TargetType='Button'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink2}}'/>
    <Setter Property='FontSize' Value='13'/>
    <Setter Property='FontWeight' Value='Medium'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{{TemplateBinding Background}}' CornerRadius='7' Height='30' Padding='10,0' SnapsToDevicePixels='True'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.9'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Gallery character tile -->
  <Style x:Key='tile' TargetType='Button'>
    <Setter Property='Background' Value='{{StaticResource C.SurfaceAlt}}'/>
    <Setter Property='BorderBrush' Value='{{StaticResource C.Border}}'/>
    <Setter Property='BorderThickness' Value='1.5'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='{{TemplateBinding BorderThickness}}' CornerRadius='11' Padding='5,6' SnapsToDevicePixels='True'>
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.9'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.76'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Filter pill -->
  <Style x:Key='filterBtn' TargetType='Button'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink3}}'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{{TemplateBinding Background}}' CornerRadius='6' Padding='8,3' SnapsToDevicePixels='True'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.82'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Color swatch button -->
  <Style x:Key='colorBtn' TargetType='Button'>
    <Setter Property='Background' Value='{{StaticResource C.SurfaceAlt}}'/>
    <Setter Property='BorderBrush' Value='{{StaticResource C.Border}}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='1' CornerRadius='8' Height='28' Padding='8,0' SnapsToDevicePixels='True'>
            <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{{StaticResource C.SurfaceHover}}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Compact Toggle Switch (38x22) for settings rows -->
  <Style x:Key='switch' TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Border x:Name='t' Width='38' Height='22' CornerRadius='11' Background='{{StaticResource C.Track}}' BorderBrush='{{StaticResource C.Border}}' BorderThickness='1' SnapsToDevicePixels='True'>
            <Ellipse x:Name='k' Width='16' Height='16' Fill='#FFFFFF' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='2,0'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='t' Property='Background' Value='{{StaticResource C.Accent}}'/>
              <Setter TargetName='t' Property='BorderBrush' Value='Transparent'/>
              <Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='t' Property='Opacity' Value='.42'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Large Master Toggle Switch (44x25) for top bar -->
  <Style x:Key='switchLg' TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Border x:Name='t' Width='44' Height='25' CornerRadius='12.5' Background='{{StaticResource C.Track}}' BorderBrush='{{StaticResource C.Border}}' BorderThickness='1' SnapsToDevicePixels='True'>
            <Ellipse x:Name='k' Width='19' Height='19' Fill='#FFFFFF' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='2,0'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='t' Property='Background' Value='{{StaticResource C.Accent}}'/>
              <Setter TargetName='t' Property='BorderBrush' Value='Transparent'/>
              <Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern Rounded TextBox (replaces Win7 grey box) -->
  <Style TargetType='TextBox'>
    <Setter Property='Background' Value='{{StaticResource C.SurfaceAlt}}'/>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink}}'/>
    <Setter Property='CaretBrush' Value='{{StaticResource C.Accent}}'/>
    <Setter Property='BorderBrush' Value='{{StaticResource C.Border}}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Height' Value='30'/>
    <Setter Property='Padding' Value='8,0'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='bd' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='{{TemplateBinding BorderThickness}}' CornerRadius='8' SnapsToDevicePixels='True'>
            <ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Margin='6,0'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='{{StaticResource C.BorderStrong}}'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{{StaticResource C.Surface}}'/>
              <Setter TargetName='bd' Property='BorderBrush' Value='{{StaticResource C.Accent}}'/>
              <Setter TargetName='bd' Property='BorderThickness' Value='1.5'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern Custom ComboBox (completely replaces Win7 grey gradient dropdown) -->
  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink}}'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Padding' Value='10,6'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='bd' Background='{{TemplateBinding Background}}' CornerRadius='6' Padding='{{TemplateBinding Padding}}' Margin='3,1' SnapsToDevicePixels='True'>
            <ContentPresenter VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='bd' Property='Background' Value='{{StaticResource C.SurfaceHover}}'/></Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{{StaticResource C.AccentSoft}}'/>
              <Setter Property='Foreground' Value='{{StaticResource C.AccentInk}}'/>
              <Setter Property='FontWeight' Value='SemiBold'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Background' Value='{{StaticResource C.SurfaceAlt}}'/>
    <Setter Property='Foreground' Value='{{StaticResource C.Ink}}'/>
    <Setter Property='BorderBrush' Value='{{StaticResource C.Border}}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Height' Value='30'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton x:Name='toggle' Focusable='False' IsChecked='{{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={{RelativeSource TemplatedParent}}}}' ClickMode='Press' Cursor='Hand'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border x:Name='bd' Background='{{StaticResource C.SurfaceAlt}}' BorderBrush='{{StaticResource C.Border}}' BorderThickness='1' CornerRadius='8' SnapsToDevicePixels='True'>
                    <Grid>
                      <Grid.ColumnDefinitions>
                        <ColumnDefinition Width='*'/>
                        <ColumnDefinition Width='28'/>
                      </Grid.ColumnDefinitions>
                      <Path Grid.Column='1' Data='M 0 0 L 4.5 4.5 L 9 0' Stroke='{{StaticResource C.Ink3}}' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='{{StaticResource C.BorderStrong}}'/></Trigger>
                    <Trigger Property='IsChecked' Value='True'>
                      <Setter TargetName='bd' Property='Background' Value='{{StaticResource C.Surface}}'/>
                      <Setter TargetName='bd' Property='BorderBrush' Value='{{StaticResource C.Accent}}'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter IsHitTestVisible='False' Content='{{TemplateBinding SelectionBoxItem}}' ContentTemplate='{{TemplateBinding SelectionBoxItemTemplate}}' Margin='10,0,28,0' VerticalAlignment='Center' HorizontalAlignment='Left'/>
            <Popup x:Name='PART_Popup' Placement='Bottom' PlacementTarget='{{Binding ElementName=toggle}}' VerticalOffset='4' IsOpen='{{TemplateBinding IsDropDownOpen}}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
              <Border MinWidth='{{Binding ActualWidth, ElementName=toggle}}' MaxHeight='240' Background='{{StaticResource C.PopupBg}}' BorderBrush='{{StaticResource C.BorderStrong}}' BorderThickness='1' CornerRadius='10' Padding='0,3' SnapsToDevicePixels='True'>
                <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
                  <ItemsPresenter/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Slim Modern Slider -->
  <Style x:Key='part' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='IsTabStop' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RepeatButton'>
          <Border Background='Transparent' Height='20'>
            <Border Background='{{TemplateBinding Background}}' Height='4' CornerRadius='2'/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='Slider'>
    <Setter Property='Height' Value='20'/>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{{StaticResource focus}}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Background='{{StaticResource C.Accent}}' Style='{{StaticResource part}}'/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Background='{{StaticResource C.Track}}' Style='{{StaticResource part}}'/></Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Width='16' Height='16'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Ellipse Fill='#FFFFFF' Stroke='{{StaticResource C.Accent}}' StrokeThickness='1.6'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
          <ControlTemplate.Triggers>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.42'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Slim 6px unobtrusive ScrollBar (replaces bulky Win7 grey bars) -->
  <Style x:Key='slimThumb' TargetType='Thumb'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Thumb'>
          <Border x:Name='th' Background='{{StaticResource C.ScrollThumb}}' CornerRadius='3' Margin='1'/>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='th' Property='Background' Value='{{StaticResource C.ScrollThumbHover}}'/></Trigger>
            <Trigger Property='IsDragging' Value='True'><Setter TargetName='th' Property='Background' Value='{{StaticResource C.ScrollThumbHover}}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='7'/>
    <Setter Property='MinWidth' Value='7'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.Thumb><Thumb Style='{{StaticResource slimThumb}}'/></Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='7'/>
        <Setter Property='MinHeight' Value='7'/>
        <Setter Property='Template'>
          <Setter.Value>
            <ControlTemplate TargetType='ScrollBar'>
              <Track x:Name='PART_Track' IsDirectionReversed='False'>
                <Track.Thumb><Thumb Style='{{StaticResource slimThumb}}'/></Track.Thumb>
              </Track>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Trigger>
    </Style.Triggers>
  </Style>
</ResourceDictionary>";
        return (ResourceDictionary)XamlReader.Parse(xaml);
    }

    /// Styles WinForms tray ContextMenuStrip to match the active Daylight / Night theme.
    public static void StyleTrayMenu(ContextMenuStrip menu, bool dark)
    {
        var p = ForDark(dark);
        menu.Renderer = new TrayMenuRenderer(p);
        menu.BackColor = UiPalette.GdiColor(p.SurfaceHex);
        menu.ForeColor = UiPalette.GdiColor(p.InkHex);
        menu.ShowImageMargin = true;
        menu.ShowCheckMargin = false;
        menu.Padding = new Padding(4, 5, 4, 5);
        menu.Font = PickGdiFont(9.5f);
    }

    public static void StyleTrayDropDown(ToolStripDropDownMenu dropDown, bool dark)
    {
        var p = ForDark(dark);
        dropDown.Renderer = new TrayMenuRenderer(p);
        dropDown.BackColor = UiPalette.GdiColor(p.SurfaceHex);
        dropDown.ForeColor = UiPalette.GdiColor(p.InkHex);
        dropDown.ShowImageMargin = true;
        dropDown.ShowCheckMargin = false;
        dropDown.Padding = new Padding(4, 5, 4, 5);
        dropDown.Font = PickGdiFont(9.5f);
    }

    static DrawingFont cachedMenuFont;
    static DrawingFont PickGdiFont(float sizePt)
    {
        if (cachedMenuFont != null) return cachedMenuFont;
        foreach (var name in new[] { "Noto Sans SC", "Microsoft YaHei UI", "Segoe UI" })
        {
            try { using (var fam = new System.Drawing.FontFamily(name)) return cachedMenuFont = new DrawingFont(fam, sizePt, System.Drawing.FontStyle.Regular); }
            catch (ArgumentException) { }
        }
        return cachedMenuFont = System.Drawing.SystemFonts.MenuFont;
    }

    sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
    {
        readonly UiPalette p;
        readonly DrawingColor bg, border, ink, inkMuted, hoverBg, hoverBorder, sep, accent;

        public TrayMenuRenderer(UiPalette palette) : base(new EmptyColorTable(palette))
        {
            p = palette;
            bg = UiPalette.GdiColor(p.SurfaceHex);
            border = p.Dark ? DrawingColor.FromArgb(62, 58, 53) : DrawingColor.FromArgb(222, 219, 211);
            ink = UiPalette.GdiColor(p.InkHex);
            inkMuted = UiPalette.GdiColor(p.Ink3Hex);
            hoverBg = p.Dark ? DrawingColor.FromArgb(52, 46, 33) : DrawingColor.FromArgb(254, 247, 231);
            hoverBorder = p.Dark ? DrawingColor.FromArgb(140, 234, 179, 56) : DrawingColor.FromArgb(234, 179, 56);
            sep = p.Dark ? DrawingColor.FromArgb(46, 44, 41) : DrawingColor.FromArgb(234, 232, 225);
            accent = UiPalette.GdiColor(p.AccentHex);
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var r = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            using (var pen = new System.Drawing.Pen(border, 1)) e.Graphics.DrawRectangle(pen, r);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(3, 1, e.Item.Bounds.Width - 7, e.Item.Bounds.Height - 3);
            using (var path = RoundRect(r, 6))
            using (var b = new SolidBrush(hoverBg))
            using (var pen = new System.Drawing.Pen(hoverBorder, 1))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var pen = new System.Drawing.Pen(sep, 1)) e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? inkMuted : e.Item.ForeColor != DrawingColor.Empty && e.Item.ForeColor != System.Drawing.SystemColors.ControlText ? e.Item.ForeColor : ink;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            using (var pen = new System.Drawing.Pen(accent, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 5, cy), new PointF(cx - 1, cy + 4), new PointF(cx + 6, cy - 4) });
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = inkMuted;
            base.OnRenderArrow(e);
        }

        static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            int d = rad * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        sealed class EmptyColorTable : ProfessionalColorTable
        {
            readonly DrawingColor bg;
            public EmptyColorTable(UiPalette p) { bg = UiPalette.GdiColor(p.SurfaceHex); }
            public override DrawingColor ToolStripDropDownBackground => bg;
            public override DrawingColor ImageMarginGradientBegin => bg;
            public override DrawingColor ImageMarginGradientMiddle => bg;
            public override DrawingColor ImageMarginGradientEnd => bg;
        }
    }
}
