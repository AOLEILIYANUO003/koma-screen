using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;

namespace Koma
{
    public static class Themes
    {
        private static ResourceDictionary _stylesDict;
        private static FontFamily _appFontFamily;

        public static FontFamily AppFontFamily
        {
            get
            {
                if (_appFontFamily == null)
                {
                    try
                    {
                        _appFontFamily = new FontFamily(new Uri("pack://application:,,,/"), "./fonts/#Inter, Microsoft YaHei");
                    }
                    catch
                    {
                        _appFontFamily = new FontFamily("Inter, Microsoft YaHei, Microsoft YaHei UI");
                    }
                }
                return _appFontFamily;
            }
        }

        public static FontFamily MonoFontFamily
        {
            get
            {
                return AppFontFamily;
            }
        }

        public static void ApplyTabularFigures(TextBlock tb)
        {
            if (tb != null)
            {
                Typography.SetNumeralAlignment(tb, FontNumeralAlignment.Tabular);
            }
        }

        public static bool IsDarkName(string theme)
        {
            return string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
        }

        public static void ApplyTheme(Application app, string themeName)
        {
            if (app == null) return;
            bool dark = IsDarkName(themeName);

            ResourceDictionary colors = BuildColorDictionary(dark);
            if (_stylesDict == null)
            {
                _stylesDict = BuildControlStylesDictionary();
            }

            app.Resources.MergedDictionaries.Clear();
            app.Resources.MergedDictionaries.Add(colors);
            app.Resources.MergedDictionaries.Add(_stylesDict);
        }

        public static ResourceDictionary BuildColorDictionary(bool dark)
        {
            ResourceDictionary d = new ResourceDictionary();

            if (!dark)
            {
                // Cloud Dancer 2026 Light (Swiss Bento x Editorial Koma)
                SetBrush(d, "WindowBg", "#F4F2EE");
                SetBrush(d, "WindowBorder", "#DDD8CE");
                SetBrush(d, "CardBg", "#FFFFFF");
                SetBrush(d, "CardBorder", "#E6E2DA");
                SetBrush(d, "RecessedBg", "#ECE8E0");
                SetBrush(d, "RecessedHoverBg", "#E2DDD3");
                SetBrush(d, "KeycapBg", "#F0ECE4");
                SetBrush(d, "KeycapBorder", "#DDD7CB");
                SetBrush(d, "KeycapFg", "#3B3936");
                SetBrush(d, "InkPrimary", "#161618");
                SetBrush(d, "InkSecondary", "#4D4A45");
                SetBrush(d, "InkMuted", "#6E6A63");
                SetBrush(d, "PrimaryBtnBg", "#18181B");
                SetBrush(d, "PrimaryBtnHover", "#2C2C31");
                SetBrush(d, "PrimaryBtnPress", "#09090B");
                SetBrush(d, "PrimaryBtnFg", "#FAF9F6");
                SetBrush(d, "PrimaryBtnKeycapBg", "#2D2D33");
                SetBrush(d, "PrimaryBtnKeycapFg", "#D6D3CD");
                SetBrush(d, "GhostBtnHover", "#EAE6DD");
                SetBrush(d, "GhostBtnPress", "#E0DBD0");
                SetBrush(d, "GhostBtnBorder", "#DDD8CE");
                SetBrush(d, "AccentTop", "#D95D39");
                SetBrush(d, "AccentMid", "#2563EB");
                SetBrush(d, "AccentBot", "#10B981");
                SetBrush(d, "AccentTopSoft", "#1FD95D39");
                SetBrush(d, "AccentMidSoft", "#1C2563EB");
                SetBrush(d, "AccentBotSoft", "#1C10B981");
                SetBrush(d, "ToggleOffBg", "#D6D1C7");
                SetBrush(d, "ToggleOnBg", "#18181B");
                SetBrush(d, "ToggleThumbOff", "#FFFFFF");
                SetBrush(d, "ToggleThumbOn", "#FFFFFF");
                SetBrush(d, "SegmentBg", "#ECE8E0");
                SetBrush(d, "SegmentActiveBg", "#FFFFFF");
                SetBrush(d, "SegmentActiveBorder", "#DDD8CE");
                SetBrush(d, "SegmentActiveFg", "#161618");
                SetBrush(d, "SegmentInactiveFg", "#524F49");
                SetBrush(d, "SliderTrackBg", "#E5E0D7");
                SetBrush(d, "SliderThumbBg", "#FFFFFF");
                SetBrush(d, "SliderThumbBorder", "#18181B");
                SetBrush(d, "StatusOnline", "#10B981");
                SetBrush(d, "StatusSleep", "#9C978E");
                SetBrush(d, "DividerLine", "#EFECE6");
                SetBrush(d, "OverlayScrim", "#44161618");
                SetBrush(d, "CloseHoverBg", "#FDE8E8");
                SetBrush(d, "CloseHoverFg", "#DC2626");
                // Tray Popup & Topology Tokens
                SetBrush(d, "TrayPopupBg", "#FCFAF7");
                SetBrush(d, "TrayPopupBorder", "#DCD7CD");
                SetBrush(d, "TrayItemHoverBg", "#F0ECE4");
                SetBrush(d, "TrayItemPressBg", "#E6E1D7");
                SetBrush(d, "TrayDangerHoverBg", "#FDECE7");
                SetBrush(d, "TrayDangerFg", "#C84B28");
                SetBrush(d, "MonitorStageBg", "#F1EDE5");
                SetBrush(d, "MonitorStageBorder", "#E3DED4");
                SetBrush(d, "MonitorTileBg", "#FFFFFF");
                SetBrush(d, "MonitorTileHoverBg", "#FAF8F4");
                SetBrush(d, "MonitorTileSelectedBorder", "#18181B");
                SetBrush(d, "MonitorTileBorder", "#D6D1C6");
                SetBrush(d, "MicroCardBg", "#FAF8F5");
                SetBrush(d, "MicroCardBorder", "#E8E4DC");
                SetBrush(d, "ScrollThumbBg", "#C9C4BA");
                SetBrush(d, "ScrollThumbHoverBg", "#A8A297");
                d["CardShadowOpacity"] = 0.045;
                d["WinBorderColorRef"] = (uint)0x00CED8DD; // COLORREF BGR for #DDD8CE
            }
            else
            {
                // Obsidian Pro Dark (Linear / Raycast x Koma)
                SetBrush(d, "WindowBg", "#0E0F12");
                SetBrush(d, "WindowBorder", "#262932");
                SetBrush(d, "CardBg", "#16181D");
                SetBrush(d, "CardBorder", "#252830");
                SetBrush(d, "RecessedBg", "#1F222A");
                SetBrush(d, "RecessedHoverBg", "#292D37");
                SetBrush(d, "KeycapBg", "#232731");
                SetBrush(d, "KeycapBorder", "#343947");
                SetBrush(d, "KeycapFg", "#D1D5DB");
                SetBrush(d, "InkPrimary", "#F4F5F7");
                SetBrush(d, "InkSecondary", "#B4BBC6");
                SetBrush(d, "InkMuted", "#8E96A4");
                SetBrush(d, "PrimaryBtnBg", "#F3F4F6");
                SetBrush(d, "PrimaryBtnHover", "#E5E7EB");
                SetBrush(d, "PrimaryBtnPress", "#D1D5DB");
                SetBrush(d, "PrimaryBtnFg", "#0E0F12");
                SetBrush(d, "PrimaryBtnKeycapBg", "#DCDFE6");
                SetBrush(d, "PrimaryBtnKeycapFg", "#272A33");
                SetBrush(d, "GhostBtnHover", "#20232C");
                SetBrush(d, "GhostBtnPress", "#292D38");
                SetBrush(d, "GhostBtnBorder", "#2A2E39");
                SetBrush(d, "AccentTop", "#F06A43");
                SetBrush(d, "AccentMid", "#60A5FA");
                SetBrush(d, "AccentBot", "#34D399");
                SetBrush(d, "AccentTopSoft", "#2BF06A43");
                SetBrush(d, "AccentMidSoft", "#2860A5FA");
                SetBrush(d, "AccentBotSoft", "#2834D399");
                SetBrush(d, "ToggleOffBg", "#2D313C");
                SetBrush(d, "ToggleOnBg", "#F3F4F6");
                SetBrush(d, "ToggleThumbOff", "#9CA3AF");
                SetBrush(d, "ToggleThumbOn", "#0E0F12");
                SetBrush(d, "SegmentBg", "#1F222A");
                SetBrush(d, "SegmentActiveBg", "#2C303B");
                SetBrush(d, "SegmentActiveBorder", "#3B404E");
                SetBrush(d, "SegmentActiveFg", "#F4F5F7");
                SetBrush(d, "SegmentInactiveFg", "#A0A7B4");
                SetBrush(d, "SliderTrackBg", "#282C36");
                SetBrush(d, "SliderThumbBg", "#16181D");
                SetBrush(d, "SliderThumbBorder", "#F3F4F6");
                SetBrush(d, "StatusOnline", "#34D399");
                SetBrush(d, "StatusSleep", "#6B7280");
                SetBrush(d, "DividerLine", "#222630");
                SetBrush(d, "OverlayScrim", "#78000000");
                SetBrush(d, "CloseHoverBg", "#3A1F23");
                SetBrush(d, "CloseHoverFg", "#F87171");
                // Tray Popup & Topology Tokens
                SetBrush(d, "TrayPopupBg", "#16181E");
                SetBrush(d, "TrayPopupBorder", "#2A2E3A");
                SetBrush(d, "TrayItemHoverBg", "#222631");
                SetBrush(d, "TrayItemPressBg", "#2B303E");
                SetBrush(d, "TrayDangerHoverBg", "#35201D");
                SetBrush(d, "TrayDangerFg", "#F57C58");
                SetBrush(d, "MonitorStageBg", "#111318");
                SetBrush(d, "MonitorStageBorder", "#232630");
                SetBrush(d, "MonitorTileBg", "#1B1E26");
                SetBrush(d, "MonitorTileHoverBg", "#222631");
                SetBrush(d, "MonitorTileSelectedBorder", "#F3F4F6");
                SetBrush(d, "MonitorTileBorder", "#2E3340");
                SetBrush(d, "MicroCardBg", "#1B1E25");
                SetBrush(d, "MicroCardBorder", "#262A34");
                SetBrush(d, "ScrollThumbBg", "#343947");
                SetBrush(d, "ScrollThumbHoverBg", "#4B5266");
                d["CardShadowOpacity"] = 0.22;
                d["WinBorderColorRef"] = (uint)0x00322926; // COLORREF BGR for #262932
            }

            return d;
        }

        private static void SetBrush(ResourceDictionary d, string key, string hex)
        {
            Color c = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            d[key] = b;
        }

        private static ResourceDictionary BuildControlStylesDictionary()
        {
            const string xaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

  <!-- Ultra-thin Sleek Slider -->
  <Style x:Key=""SleekSliderStyle"" TargetType=""Slider"">
    <Setter Property=""SnapsToDevicePixels"" Value=""True"" />
    <Setter Property=""IsSnapToTickEnabled"" Value=""True"" />
    <Setter Property=""TickFrequency"" Value=""1"" />
    <Setter Property=""IsMoveToPointEnabled"" Value=""True"" />
    <Setter Property=""Height"" Value=""20"" />
    <Setter Property=""VerticalAlignment"" Value=""Center"" />
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkPrimary}"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Slider"">
          <Grid VerticalAlignment=""Center"" Background=""Transparent"" Height=""20"">
            <Border Height=""4"" CornerRadius=""2"" VerticalAlignment=""Center""
                    Background=""{DynamicResource SliderTrackBg}"" />
            <Track x:Name=""PART_Track"" VerticalAlignment=""Center"">
              <Track.DecreaseRepeatButton>
                <RepeatButton Command=""Slider.DecreaseLarge"" Focusable=""False"">
                  <RepeatButton.Template>
                    <ControlTemplate TargetType=""RepeatButton"">
                      <Border Height=""4"" CornerRadius=""2,0,0,2"" VerticalAlignment=""Center""
                              Background=""{Binding RelativeSource={RelativeSource AncestorType=Slider}, Path=Foreground}""
                              Opacity=""0.88"" />
                    </ControlTemplate>
                  </RepeatButton.Template>
                </RepeatButton>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command=""Slider.IncreaseLarge"" Focusable=""False"">
                  <RepeatButton.Template>
                    <ControlTemplate TargetType=""RepeatButton"">
                      <Border Height=""16"" Background=""Transparent"" />
                    </ControlTemplate>
                  </RepeatButton.Template>
                </RepeatButton>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb Focusable=""False"" Width=""15"" Height=""15"">
                  <Thumb.Template>
                    <ControlTemplate TargetType=""Thumb"">
                      <Grid Width=""15"" Height=""15"" Background=""Transparent"">
                        <Border x:Name=""ThumbCircle"" Width=""12.5"" Height=""12.5"" CornerRadius=""6.25""
                                HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                                Background=""{DynamicResource SliderThumbBg}""
                                BorderBrush=""{Binding RelativeSource={RelativeSource AncestorType=Slider}, Path=Foreground}""
                                BorderThickness=""2"" />
                      </Grid>
                      <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                          <Setter TargetName=""ThumbCircle"" Property=""Width"" Value=""14.5"" />
                          <Setter TargetName=""ThumbCircle"" Property=""Height"" Value=""14.5"" />
                          <Setter TargetName=""ThumbCircle"" Property=""CornerRadius"" Value=""7.25"" />
                        </Trigger>
                        <Trigger Property=""IsDragging"" Value=""True"">
                          <Setter TargetName=""ThumbCircle"" Property=""Width"" Value=""13.5"" />
                          <Setter TargetName=""ThumbCircle"" Property=""Height"" Value=""13.5"" />
                          <Setter TargetName=""ThumbCircle"" Property=""CornerRadius"" Value=""6.75"" />
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter Property=""Opacity"" Value=""0.42"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern Pill ToggleSwitch (CheckBox) -->
  <Style x:Key=""PillToggleStyle"" TargetType=""CheckBox"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""VerticalAlignment"" Value=""Center"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""CheckBox"">
          <Border x:Name=""PillTrack"" Width=""38"" Height=""21"" CornerRadius=""10.5""
                  Background=""{DynamicResource ToggleOffBg}"" Padding=""3""
                  SnapsToDevicePixels=""True"">
            <Border x:Name=""PillKnob"" Width=""15"" Height=""15"" CornerRadius=""7.5""
                    HorizontalAlignment=""Left"" VerticalAlignment=""Center""
                    Background=""{DynamicResource ToggleThumbOff}"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsChecked"" Value=""True"">
              <Setter TargetName=""PillTrack"" Property=""Background"" Value=""{DynamicResource ToggleOnBg}"" />
              <Setter TargetName=""PillKnob"" Property=""HorizontalAlignment"" Value=""Right"" />
              <Setter TargetName=""PillKnob"" Property=""Background"" Value=""{DynamicResource ToggleThumbOn}"" />
            </Trigger>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""PillTrack"" Property=""Opacity"" Value=""0.90"" />
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter TargetName=""PillTrack"" Property=""Opacity"" Value=""0.42"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Compact Pill Toggle for Tray Menu Per-Screen Quick Switches -->
  <Style x:Key=""CompactPillToggleStyle"" TargetType=""CheckBox"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""VerticalAlignment"" Value=""Center"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""CheckBox"">
          <Border x:Name=""PillTrack"" Width=""32"" Height=""18"" CornerRadius=""9""
                  Background=""{DynamicResource ToggleOffBg}"" Padding=""2.5""
                  SnapsToDevicePixels=""True"">
            <Border x:Name=""PillKnob"" Width=""13"" Height=""13"" CornerRadius=""6.5""
                    HorizontalAlignment=""Left"" VerticalAlignment=""Center""
                    Background=""{DynamicResource ToggleThumbOff}"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsChecked"" Value=""True"">
              <Setter TargetName=""PillTrack"" Property=""Background"" Value=""{DynamicResource ToggleOnBg}"" />
              <Setter TargetName=""PillKnob"" Property=""HorizontalAlignment"" Value=""Right"" />
              <Setter TargetName=""PillKnob"" Property=""Background"" Value=""{DynamicResource ToggleThumbOn}"" />
            </Trigger>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""PillTrack"" Property=""Opacity"" Value=""0.90"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Segmented Pill Control Item (RadioButton) -->
  <Style x:Key=""SegmentRadioStyle"" TargetType=""RadioButton"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""FontSize"" Value=""12.5"" />
    <Setter Property=""FontWeight"" Value=""Normal"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource SegmentInactiveFg}"" />
    <Setter Property=""HorizontalContentAlignment"" Value=""Center"" />
    <Setter Property=""VerticalContentAlignment"" Value=""Center"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""RadioButton"">
          <Border x:Name=""SegBg"" CornerRadius=""6.5"" Padding=""8,6""
                  Background=""Transparent"" BorderThickness=""1"" BorderBrush=""Transparent""
                  SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""SegBg"" Property=""Background"" Value=""{DynamicResource RecessedHoverBg}"" />
            </Trigger>
            <Trigger Property=""IsChecked"" Value=""True"">
              <Setter TargetName=""SegBg"" Property=""Background"" Value=""{DynamicResource SegmentActiveBg}"" />
              <Setter TargetName=""SegBg"" Property=""BorderBrush"" Value=""{DynamicResource SegmentActiveBorder}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource SegmentActiveFg}"" />
              <Setter Property=""FontWeight"" Value=""Medium"" />
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter Property=""Opacity"" Value=""0.45"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Header Minimalist 2-Tab Navigation Pill Radio -->
  <Style x:Key=""NavTabRadioStyle"" TargetType=""RadioButton"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""FontSize"" Value=""13"" />
    <Setter Property=""FontWeight"" Value=""Normal"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource SegmentInactiveFg}"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""RadioButton"">
          <Border x:Name=""TabBg"" CornerRadius=""7"" Padding=""12,5""
                  Background=""Transparent"" BorderThickness=""1"" BorderBrush=""Transparent""
                  SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""TabBg"" Property=""Background"" Value=""{DynamicResource RecessedHoverBg}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource InkPrimary}"" />
            </Trigger>
            <Trigger Property=""IsChecked"" Value=""True"">
              <Setter TargetName=""TabBg"" Property=""Background"" Value=""{DynamicResource SegmentActiveBg}"" />
              <Setter TargetName=""TabBg"" Property=""BorderBrush"" Value=""{DynamicResource SegmentActiveBorder}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource SegmentActiveFg}"" />
              <Setter Property=""FontWeight"" Value=""Medium"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Primary Ink CTA Button -->
  <Style x:Key=""PrimaryInkButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource PrimaryBtnFg}"" />
    <Setter Property=""Background"" Value=""{DynamicResource PrimaryBtnBg}"" />
    <Setter Property=""FontSize"" Value=""13"" />
    <Setter Property=""FontWeight"" Value=""Medium"" />
    <Setter Property=""Padding"" Value=""15,8"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""BtnBorder"" CornerRadius=""9"" Padding=""{TemplateBinding Padding}""
                  Background=""{TemplateBinding Background}"" SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""BtnBorder"" Property=""Background"" Value=""{DynamicResource PrimaryBtnHover}"" />
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""BtnBorder"" Property=""Background"" Value=""{DynamicResource PrimaryBtnPress}"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Ghost Secondary Button -->
  <Style x:Key=""GhostButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkSecondary}"" />
    <Setter Property=""Background"" Value=""Transparent"" />
    <Setter Property=""FontSize"" Value=""12.5"" />
    <Setter Property=""FontWeight"" Value=""Medium"" />
    <Setter Property=""Padding"" Value=""12,7"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""GhostBorder"" CornerRadius=""8"" Padding=""{TemplateBinding Padding}""
                  Background=""{TemplateBinding Background}""
                  BorderBrush=""{DynamicResource GhostBtnBorder}"" BorderThickness=""1""
                  SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""GhostBorder"" Property=""Background"" Value=""{DynamicResource GhostBtnHover}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource InkPrimary}"" />
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""GhostBorder"" Property=""Background"" Value=""{DynamicResource GhostBtnPress}"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Header Minimalist Icon Button -->
  <Style x:Key=""HeaderIconButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Width"" Value=""28"" />
    <Setter Property=""Height"" Value=""28"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkSecondary}"" />
    <Setter Property=""Background"" Value=""Transparent"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""IconBg"" CornerRadius=""7"" Background=""{TemplateBinding Background}""
                  SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""IconBg"" Property=""Background"" Value=""{DynamicResource RecessedBg}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource InkPrimary}"" />
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""IconBg"" Property=""Background"" Value=""{DynamicResource RecessedHoverBg}"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Header Close Button -->
  <Style x:Key=""HeaderCloseButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Width"" Value=""28"" />
    <Setter Property=""Height"" Value=""28"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkSecondary}"" />
    <Setter Property=""Background"" Value=""Transparent"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""CloseBg"" CornerRadius=""7"" Background=""{TemplateBinding Background}""
                  SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""CloseBg"" Property=""Background"" Value=""{DynamicResource CloseHoverBg}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource CloseHoverFg}"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Precision Stepper Mini Button (- / +) -->
  <Style x:Key=""StepperButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Width"" Value=""24"" />
    <Setter Property=""Height"" Value=""24"" />
    <Setter Property=""FontSize"" Value=""14"" />
    <Setter Property=""FontWeight"" Value=""Medium"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkPrimary}"" />
    <Setter Property=""Background"" Value=""{DynamicResource RecessedBg}"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""StepBg"" CornerRadius=""6"" Background=""{TemplateBinding Background}""
                  SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Margin=""0,-1,0,0"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""StepBg"" Property=""Background"" Value=""{DynamicResource RecessedHoverBg}"" />
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""StepBg"" Property=""Opacity"" Value=""0.78"" />
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter Property=""Opacity"" Value=""0.42"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Custom WPF Tray Popup Menu Item Button -->
  <Style x:Key=""TrayMenuItemButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkPrimary}"" />
    <Setter Property=""Background"" Value=""Transparent"" />
    <Setter Property=""HorizontalContentAlignment"" Value=""Stretch"" />
    <Setter Property=""Padding"" Value=""10,8"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""ItemBg"" CornerRadius=""8"" Padding=""{TemplateBinding Padding}""
                  Background=""{TemplateBinding Background}"" SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                              VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""ItemBg"" Property=""Background"" Value=""{DynamicResource TrayItemHoverBg}"" />
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""ItemBg"" Property=""Background"" Value=""{DynamicResource TrayItemPressBg}"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Custom WPF Tray Popup Danger/Exit Item Button (Subtle Vermilion Hover) -->
  <Style x:Key=""TrayDangerItemButtonStyle"" TargetType=""Button"">
    <Setter Property=""Cursor"" Value=""Hand"" />
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Foreground"" Value=""{DynamicResource InkSecondary}"" />
    <Setter Property=""Background"" Value=""Transparent"" />
    <Setter Property=""HorizontalContentAlignment"" Value=""Stretch"" />
    <Setter Property=""Padding"" Value=""10,8"" />
    <Setter Property=""TextOptions.TextFormattingMode"" Value=""Ideal"" />
    <Setter Property=""TextOptions.TextRenderingMode"" Value=""ClearType"" />
    <Setter Property=""TextOptions.TextHintingMode"" Value=""Auto"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""DangerBg"" CornerRadius=""8"" Padding=""{TemplateBinding Padding}""
                  Background=""{TemplateBinding Background}"" SnapsToDevicePixels=""True"">
            <ContentPresenter HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                              VerticalAlignment=""Center"" />
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""DangerBg"" Property=""Background"" Value=""{DynamicResource TrayDangerHoverBg}"" />
              <Setter Property=""Foreground"" Value=""{DynamicResource TrayDangerFg}"" />
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""DangerBg"" Property=""Opacity"" Value=""0.84"" />
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Minimalist Slim 6px Floating Pill ScrollViewer -->
  <Style x:Key=""ThinScrollViewerStyle"" TargetType=""ScrollViewer"">
    <Setter Property=""Focusable"" Value=""False"" />
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ScrollViewer"">
          <Grid Background=""{TemplateBinding Background}"">
            <ScrollContentPresenter x:Name=""PART_ScrollContentPresenter""
                                    CanContentScroll=""{TemplateBinding CanContentScroll}""
                                    CanHorizontallyScroll=""False""
                                    CanVerticallyScroll=""False""
                                    Content=""{TemplateBinding Content}""
                                    ContentTemplate=""{TemplateBinding ContentTemplate}""
                                    Margin=""{TemplateBinding Padding}"" />
            <ScrollBar x:Name=""PART_VerticalScrollBar""
                       Orientation=""Vertical""
                       HorizontalAlignment=""Right""
                       VerticalAlignment=""Stretch""
                       Width=""6""
                       Margin=""0,4,3,4""
                       Background=""Transparent""
                       Cursor=""Arrow""
                       Focusable=""False""
                       Minimum=""0""
                       Maximum=""{TemplateBinding ScrollableHeight}""
                       ViewportSize=""{TemplateBinding ViewportHeight}""
                       Value=""{Binding VerticalOffset, Mode=OneWay, RelativeSource={RelativeSource TemplatedParent}}""
                       Visibility=""{TemplateBinding ComputedVerticalScrollBarVisibility}"">
              <ScrollBar.Template>
                <ControlTemplate TargetType=""ScrollBar"">
                  <Grid Width=""6"" Background=""Transparent"" SnapsToDevicePixels=""True"">
                    <Track x:Name=""PART_Track"" IsDirectionReversed=""True"" Focusable=""False"">
                      <Track.DecreaseRepeatButton>
                        <RepeatButton Command=""ScrollBar.PageUpCommand"" Focusable=""False"" IsTabStop=""False"">
                          <RepeatButton.Template>
                            <ControlTemplate TargetType=""RepeatButton"">
                              <Border Background=""Transparent"" />
                            </ControlTemplate>
                          </RepeatButton.Template>
                        </RepeatButton>
                      </Track.DecreaseRepeatButton>
                      <Track.Thumb>
                        <Thumb Focusable=""False"" Cursor=""Arrow"">
                          <Thumb.Template>
                            <ControlTemplate TargetType=""Thumb"">
                              <Border x:Name=""ThumbPill""
                                      Width=""6""
                                      CornerRadius=""3""
                                      Background=""{DynamicResource ScrollThumbBg}""
                                      Opacity=""0.82""
                                      SnapsToDevicePixels=""True"" />
                              <ControlTemplate.Triggers>
                                <Trigger Property=""IsMouseOver"" Value=""True"">
                                  <Setter TargetName=""ThumbPill"" Property=""Background"" Value=""{DynamicResource ScrollThumbHoverBg}"" />
                                  <Setter TargetName=""ThumbPill"" Property=""Opacity"" Value=""1.0"" />
                                </Trigger>
                                <Trigger Property=""IsDragging"" Value=""True"">
                                  <Setter TargetName=""ThumbPill"" Property=""Background"" Value=""{DynamicResource ScrollThumbHoverBg}"" />
                                  <Setter TargetName=""ThumbPill"" Property=""Opacity"" Value=""1.0"" />
                                </Trigger>
                              </ControlTemplate.Triggers>
                            </ControlTemplate>
                          </Thumb.Template>
                        </Thumb>
                      </Track.Thumb>
                      <Track.IncreaseRepeatButton>
                        <RepeatButton Command=""ScrollBar.PageDownCommand"" Focusable=""False"" IsTabStop=""False"">
                          <RepeatButton.Template>
                            <ControlTemplate TargetType=""RepeatButton"">
                              <Border Background=""Transparent"" />
                            </ControlTemplate>
                          </RepeatButton.Template>
                        </RepeatButton>
                      </Track.IncreaseRepeatButton>
                    </Track>
                  </Grid>
                </ControlTemplate>
              </ScrollBar.Template>
            </ScrollBar>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

</ResourceDictionary>";

            return (ResourceDictionary)XamlReader.Parse(xaml);
        }
    }
}
