using System;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace SwiftFinder
{
    public class App : Application
    {
        [STAThread]
        public static void Main(string[] args)
        {
            App app = new App();
            app.InitializeStylesAndTheme();

            string initialPath = null;
            if (args != null && args.Length > 0)
            {
                string candidate = args[0].Trim('"');
                if (!Directory.Exists(candidate) && !File.Exists(candidate) && args.Length > 1)
                {
                    candidate = string.Join(" ", args).Trim('"');
                }
                if (Directory.Exists(candidate)) initialPath = candidate;
                else if (File.Exists(candidate)) initialPath = Path.GetDirectoryName(candidate);
            }

            MainWindow win = new MainWindow(initialPath);
            app.Run(win);
        }

        private void InitializeStylesAndTheme()
        {
            AppSettings settings = FileService.LoadSettings();
            ThemeManager.ApplyTheme(this.Resources, settings.IsDarkMode);

            this.Resources["AppFontFamily"] = new FontFamily("Noto Sans KR, Segoe UI, Malgun Gothic");
            this.Resources["MonoFontFamily"] = new FontFamily("Consolas, Courier New");

            string xamlStyles = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

    <Style TargetType='Window'>
        <Setter Property='FontFamily' Value='{StaticResource AppFontFamily}'/>
        <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
        <Setter Property='TextOptions.TextFormattingMode' Value='Display'/>
        <Setter Property='TextOptions.TextRenderingMode' Value='ClearType'/>
        <Setter Property='RenderOptions.BitmapScalingMode' Value='HighQuality'/>
    </Style>

    <Style TargetType='ToolTip'>
        <Setter Property='Background' Value='{DynamicResource BgToast}'/>
        <Setter Property='Foreground' Value='{DynamicResource TextToast}'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='10,6'/>
        <Setter Property='FontSize' Value='12'/>
        <Setter Property='FontFamily' Value='{StaticResource AppFontFamily}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ToolTip'>
                    <Border Background='{TemplateBinding Background}' CornerRadius='8' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter/>
                    </Border>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='ToolbarIconButton' TargetType='Button'>
        <Setter Property='Width' Value='32'/>
        <Setter Property='Height' Value='32'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Foreground' Value='{DynamicResource TextSecondary}'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='8'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgHover}'/>
                            <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgPressed}'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter Property='Opacity' Value='0.32'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='WindowChromeButton' TargetType='Button'>
        <Setter Property='Width' Value='36'/>
        <Setter Property='Height' Value='30'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Foreground' Value='{DynamicResource TextSecondary}'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='7' Margin='2,0'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgHover}'/>
                            <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='WindowCloseButton' TargetType='Button' BasedOn='{StaticResource WindowChromeButton}'>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='7' Margin='2,0'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='#F04452'/>
                            <Setter Property='Foreground' Value='#FFFFFF'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='TossPrimaryButton' TargetType='Button'>
        <Setter Property='Background' Value='{DynamicResource AccentBlue}'/>
        <Setter Property='Foreground' Value='{DynamicResource TextOnAccent}'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='14,8'/>
        <Setter Property='FontWeight' Value='SemiBold'/>
        <Setter Property='FontSize' Value='13'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource AccentBlueHover}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Bd' Property='Opacity' Value='0.88'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='TossSecondaryButton' TargetType='Button'>
        <Setter Property='Background' Value='{DynamicResource BgCardSubtle}'/>
        <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='12,8'/>
        <Setter Property='FontWeight' Value='Medium'/>
        <Setter Property='FontSize' Value='13'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgHover}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgPressed}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='TossDangerButton' TargetType='Button'>
        <Setter Property='Background' Value='{DynamicResource AccentDanger}'/>
        <Setter Property='Foreground' Value='#FFFFFF'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='14,8'/>
        <Setter Property='FontWeight' Value='SemiBold'/>
        <Setter Property='FontSize' Value='13'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Opacity' Value='0.9'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='BreadcrumbButton' TargetType='Button'>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Foreground' Value='{DynamicResource TextSecondary}'/>
        <Setter Property='Padding' Value='7,4'/>
        <Setter Property='FontSize' Value='12.5'/>
        <Setter Property='FontWeight' Value='Medium'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='6' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgHover}'/>
                            <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ContextMenu'>
        <Setter Property='Background' Value='{DynamicResource BgCard}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource BorderDefault}'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='5'/>
        <Setter Property='HasDropShadow' Value='True'/>
        <Setter Property='FontFamily' Value='{StaticResource AppFontFamily}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ContextMenu'>
                    <Border Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}'
                            CornerRadius='12'
                            Padding='{TemplateBinding Padding}'
                            MinWidth='206'>
                        <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
                    </Border>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='MenuItem'>
        <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
        <Setter Property='FontSize' Value='13'/>
        <Setter Property='Padding' Value='10,7'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='MenuItem'>
                    <Border x:Name='Bd' Background='Transparent' CornerRadius='7' Padding='{TemplateBinding Padding}' Margin='0,1'>
                        <Grid>
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width='*'/>
                                <ColumnDefinition Width='Auto'/>
                            </Grid.ColumnDefinitions>
                            <ContentPresenter ContentSource='Header' VerticalAlignment='Center'/>
                            <TextBlock Grid.Column='1' Text='{TemplateBinding InputGestureText}'
                                       Foreground='{DynamicResource TextTertiary}'
                                       FontSize='11.5' Margin='18,0,0,0' VerticalAlignment='Center'/>
                            <Popup x:Name='PART_Popup' Placement='Right' IsOpen='{TemplateBinding IsSubmenuOpen}' AllowsTransparency='True' Focusable='False'>
                                <Border Background='{DynamicResource BgCard}' BorderBrush='{DynamicResource BorderDefault}' BorderThickness='1' CornerRadius='12' Padding='5' MinWidth='150'>
                                    <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
                                </Border>
                            </Popup>
                        </Grid>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource BgSelected}'/>
                            <Setter Property='Foreground' Value='{DynamicResource AccentBlue}'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter Property='Opacity' Value='0.4'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'>
        <Setter Property='Height' Value='1'/>
        <Setter Property='Margin' Value='8,4'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Separator'>
                    <Border Height='1' Background='{DynamicResource BorderSubtle}'/>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ScrollBar'>
        <Setter Property='Width' Value='8'/>
        <Setter Property='MinWidth' Value='8'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ScrollBar'>
                    <Grid Background='Transparent'>
                        <Track x:Name='PART_Track' IsDirectionReversed='True'>
                            <Track.Thumb>
                                <Thumb MinHeight='28'>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType='Thumb'>
                                            <Border x:Name='ThumbBd' Background='{DynamicResource ScrollbarThumb}' CornerRadius='4' Margin='1.5,2'/>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property='IsMouseOver' Value='True'>
                                                    <Setter TargetName='ThumbBd' Property='Background' Value='{DynamicResource ScrollbarThumbHover}'/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
        <Style.Triggers>
            <Trigger Property='Orientation' Value='Horizontal'>
                <Setter Property='Height' Value='8'/>
                <Setter Property='MinHeight' Value='8'/>
                <Setter Property='Width' Value='Auto'/>
                <Setter Property='MinWidth' Value='0'/>
                <Setter Property='Template'>
                    <Setter.Value>
                        <ControlTemplate TargetType='ScrollBar'>
                            <Grid Background='Transparent'>
                                <Track x:Name='PART_Track' IsDirectionReversed='False'>
                                    <Track.Thumb>
                                        <Thumb MinWidth='28'>
                                            <Thumb.Template>
                                                <ControlTemplate TargetType='Thumb'>
                                                    <Border x:Name='ThumbBd' Background='{DynamicResource ScrollbarThumb}' CornerRadius='4' Margin='2,1.5'/>
                                                    <ControlTemplate.Triggers>
                                                        <Trigger Property='IsMouseOver' Value='True'>
                                                            <Setter TargetName='ThumbBd' Property='Background' Value='{DynamicResource ScrollbarThumbHover}'/>
                                                        </Trigger>
                                                    </ControlTemplate.Triggers>
                                                </ControlTemplate>
                                            </Thumb.Template>
                                        </Thumb>
                                    </Track.Thumb>
                                </Track>
                            </Grid>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Trigger>
        </Style.Triggers>
    </Style>

    <Style x:Key='FileListItemStyle' TargetType='ListBoxItem'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
        <Setter Property='Padding' Value='0'/>
        <Setter Property='Margin' Value='10,1,10,1'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ListBoxItem'>
                    <Border x:Name='RowBd' Background='Transparent' BorderBrush='Transparent'
                            BorderThickness='1' CornerRadius='9' Padding='10,0' Height='38'>
                        <ContentPresenter VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='RowBd' Property='Background' Value='{DynamicResource BgHover}'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='RowBd' Property='Background' Value='{DynamicResource BgSelected}'/>
                            <Setter TargetName='RowBd' Property='BorderBrush' Value='{DynamicResource BgSelectedBorder}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='FileGridItemStyle' TargetType='ListBoxItem'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Padding' Value='0'/>
        <Setter Property='Margin' Value='5'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ListBoxItem'>
                    <Border x:Name='CardBd' Background='Transparent' BorderBrush='Transparent'
                            BorderThickness='1.2' CornerRadius='14' Width='126' Height='124' Padding='8,10,8,8'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Top'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='CardBd' Property='Background' Value='{DynamicResource BgHover}'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='CardBd' Property='Background' Value='{DynamicResource BgSelected}'/>
                            <Setter TargetName='CardBd' Property='BorderBrush' Value='{DynamicResource BgSelectedBorder}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";

            ResourceDictionary stylesDict = (ResourceDictionary)XamlReader.Parse(xamlStyles);
            this.Resources.MergedDictionaries.Add(stylesDict);
        }
    }
}
