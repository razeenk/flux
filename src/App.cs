using System;
using System.IO;
using System.Runtime;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace VeloPlayer
{
    public static class Program
    {
        private static SolidColorBrush FreezeBrush(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static void ApplyDarkThemeResources(Application app)
        {
            WebplayerTheme.Initialize();

            SolidColorBrush bgDeep = WebplayerTheme.Bg;
            SolidColorBrush surface = WebplayerTheme.Surface;
            SolidColorBrush surfaceHover = WebplayerTheme.SurfaceHover;
            SolidColorBrush surfaceActive = WebplayerTheme.SurfaceActive;
            SolidColorBrush border = WebplayerTheme.Border;
            SolidColorBrush text = WebplayerTheme.Text;
            SolidColorBrush muted = WebplayerTheme.Muted;
            SolidColorBrush accent = WebplayerTheme.Accent;
            FontFamily bodyFont = WebplayerTheme.BodyFont;

            // Default body font (Inter) for all TextBlocks & Controls
            Style textBlockStyle = new Style(typeof(TextBlock));
            textBlockStyle.Setters.Add(new Setter(TextBlock.FontFamilyProperty, bodyFont));
            app.Resources.Add(typeof(TextBlock), textBlockStyle);

            Style textBoxStyle = new Style(typeof(TextBox));
            textBoxStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            app.Resources.Add(typeof(TextBox), textBoxStyle);

            // Clean ListBoxItem
            Style listItemStyle = new Style(typeof(ListBoxItem));
            listItemStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            listItemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            listItemStyle.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0)));
            listItemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            listItemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            app.Resources.Add(typeof(ListBoxItem), listItemStyle);

            // Modern rounded dark Button template (no default Windows light-blue hover)
            ControlTemplate btnTemplate = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "BtnBorder";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetValue(Border.SnapsToDevicePixelsProperty, true);

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            btnTemplate.VisualTree = bd;

            Trigger hoverTrig = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrig.Setters.Add(new Setter(Border.OpacityProperty, 0.90, "BtnBorder"));
            hoverTrig.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "BtnBorder"));
            btnTemplate.Triggers.Add(hoverTrig);

            Trigger pressTrig = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressTrig.Setters.Add(new Setter(Border.OpacityProperty, 0.78, "BtnBorder"));
            btnTemplate.Triggers.Add(pressTrig);

            Style btnStyle = new Style(typeof(Button));
            btnStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            btnStyle.Setters.Add(new Setter(Control.TemplateProperty, btnTemplate));
            btnStyle.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));
            app.Resources.Add(typeof(Button), btnStyle);

            // Minimal dark ScrollBar (6px) & Sleek Amber Slider (4px track + 12px thumb) via single XamlReader parse
            ResourceDictionary trackDict = (ResourceDictionary)XamlReader.Parse(
                @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                                      xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
                    <Style TargetType='{x:Type ScrollBar}'>
                        <Setter Property='Width' Value='6'/>
                        <Setter Property='MinWidth' Value='6'/>
                        <Setter Property='Template'>
                            <Setter.Value>
                                <ControlTemplate TargetType='{x:Type ScrollBar}'>
                                    <Grid Background='#0B0C0E'>
                                        <Track x:Name='PART_Track' IsDirectionReversed='True'>
                                            <Track.Thumb>
                                                <Thumb>
                                                    <Thumb.Template>
                                                        <ControlTemplate TargetType='{x:Type Thumb}'>
                                                            <Border x:Name='ThumbPill' Background='#2A2D34' CornerRadius='3' Margin='0.5'/>
                                                            <ControlTemplate.Triggers>
                                                                <Trigger Property='IsMouseOver' Value='True'>
                                                                    <Setter TargetName='ThumbPill' Property='Background' Value='#8A8D93'/>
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
                    </Style>
                    <Style TargetType='{x:Type Slider}'>
                        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
                        <Setter Property='Template'>
                            <Setter.Value>
                                <ControlTemplate TargetType='{x:Type Slider}'>
                                    <Grid VerticalAlignment='Center' Background='Transparent' MinHeight='18'>
                                        <Border x:Name='TrackBg' Height='3' CornerRadius='1.5' Background='#4DFFFFFF' VerticalAlignment='Center'/>
                                        <Track x:Name='PART_Track'>
                                            <Track.DecreaseRepeatButton>
                                                <RepeatButton Command='{x:Static Slider.DecreaseLarge}'>
                                                    <RepeatButton.Template>
                                                        <ControlTemplate TargetType='{x:Type RepeatButton}'>
                                                            <Grid Height='18' Background='Transparent'>
                                                                <Border x:Name='FillBar' Height='3' CornerRadius='1.5' Background='#E8A33D' VerticalAlignment='Center'/>
                                                            </Grid>
                                                            <ControlTemplate.Triggers>
                                                                <DataTrigger Binding='{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType={x:Type Slider}}}' Value='True'>
                                                                    <Setter TargetName='FillBar' Property='Height' Value='5'/>
                                                                    <Setter TargetName='FillBar' Property='CornerRadius' Value='2.5'/>
                                                                </DataTrigger>
                                                            </ControlTemplate.Triggers>
                                                        </ControlTemplate>
                                                    </RepeatButton.Template>
                                                </RepeatButton>
                                            </Track.DecreaseRepeatButton>
                                            <Track.IncreaseRepeatButton>
                                                <RepeatButton Command='{x:Static Slider.IncreaseLarge}'>
                                                    <RepeatButton.Template>
                                                        <ControlTemplate TargetType='{x:Type RepeatButton}'>
                                                            <Border Height='18' Background='Transparent'/>
                                                        </ControlTemplate>
                                                    </RepeatButton.Template>
                                                </RepeatButton>
                                            </Track.IncreaseRepeatButton>
                                            <Track.Thumb>
                                                <Thumb Cursor='Hand'>
                                                    <Thumb.Template>
                                                        <ControlTemplate TargetType='{x:Type Thumb}'>
                                                            <Grid Width='14' Height='14' Background='Transparent'>
                                                                <Border x:Name='Dot' Width='10' Height='10' CornerRadius='5' Background='#E8A33D' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                                                            </Grid>
                                                            <ControlTemplate.Triggers>
                                                                <DataTrigger Binding='{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType={x:Type Slider}}}' Value='True'>
                                                                    <Setter TargetName='Dot' Property='Width' Value='14'/>
                                                                    <Setter TargetName='Dot' Property='Height' Value='14'/>
                                                                    <Setter TargetName='Dot' Property='CornerRadius' Value='7'/>
                                                                </DataTrigger>
                                                            </ControlTemplate.Triggers>
                                                        </ControlTemplate>
                                                    </Thumb.Template>
                                                </Thumb>
                                            </Track.Thumb>
                                        </Track>
                                    </Grid>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property='IsMouseOver' Value='True'>
                                            <Setter TargetName='TrackBg' Property='Height' Value='5'/>
                                            <Setter TargetName='TrackBg' Property='CornerRadius' Value='2.5'/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </Setter.Value>
                        </Setter>
                    </Style>
                </ResourceDictionary>");
            app.Resources.MergedDictionaries.Add(trackDict);

            // ToolTip dark styling
            Style tipStyle = new Style(typeof(ToolTip));
            tipStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            tipStyle.Setters.Add(new Setter(Control.BackgroundProperty, surfaceHover));
            tipStyle.Setters.Add(new Setter(Control.ForegroundProperty, text));
            tipStyle.Setters.Add(new Setter(Control.BorderBrushProperty, border));
            tipStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            tipStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 4, 8, 4)));
            tipStyle.Setters.Add(new Setter(Control.FontSizeProperty, 11.2));
            app.Resources.Add(typeof(ToolTip), tipStyle);

            // Dark ContextMenu & MenuItem (exact VideoCard.module.css .dropdown)
            SolidColorBrush ctxBg = WebplayerTheme.DropdownBg;
            SolidColorBrush ctxBorder = WebplayerTheme.DropdownBorder;
            SolidColorBrush ctxHover = WebplayerTheme.NavHoverBg;

            FrameworkElementFactory ctxBd = new FrameworkElementFactory(typeof(Border));
            ctxBd.SetValue(Border.BackgroundProperty, ctxBg);
            ctxBd.SetValue(Border.BorderBrushProperty, ctxBorder);
            ctxBd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            ctxBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            ctxBd.SetValue(Border.PaddingProperty, new Thickness(8));
            ctxBd.SetValue(FrameworkElement.MinWidthProperty, 180.0);
            FrameworkElementFactory ctxStack = new FrameworkElementFactory(typeof(StackPanel));
            ctxStack.SetValue(Panel.IsItemsHostProperty, true);
            ctxStack.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Cycle);
            ctxBd.AppendChild(ctxStack);
            ControlTemplate ctxTpl = new ControlTemplate(typeof(ContextMenu)) { VisualTree = ctxBd };

            Style ctxStyle = new Style(typeof(ContextMenu));
            ctxStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            ctxStyle.Setters.Add(new Setter(Control.TemplateProperty, ctxTpl));
            ctxStyle.Setters.Add(new Setter(ContextMenu.HasDropShadowProperty, true));
            app.Resources.Add(typeof(ContextMenu), ctxStyle);

            FrameworkElementFactory miBd = new FrameworkElementFactory(typeof(Border));
            miBd.Name = "ItemBd";
            miBd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            miBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            miBd.SetValue(Border.PaddingProperty, new Thickness(12, 10, 12, 10));
            FrameworkElementFactory miGrid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory miC0 = new FrameworkElementFactory(typeof(ColumnDefinition));
            miC0.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            FrameworkElementFactory miC1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            miC1.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            miGrid.AppendChild(miC0);
            miGrid.AppendChild(miC1);
            FrameworkElementFactory miHeader = new FrameworkElementFactory(typeof(ContentPresenter));
            miHeader.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            miHeader.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            miGrid.AppendChild(miHeader);
            FrameworkElementFactory miArrow = new FrameworkElementFactory(typeof(TextBlock));
            miArrow.Name = "Arrow";
            miArrow.SetValue(Grid.ColumnProperty, 1);
            miArrow.SetValue(TextBlock.TextProperty, "▸");
            miArrow.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 0, 0, 0));
            miArrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            miArrow.SetValue(TextBlock.ForegroundProperty, muted);
            miArrow.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            miGrid.AppendChild(miArrow);

            FrameworkElementFactory miPopup = new FrameworkElementFactory(typeof(Popup));
            miPopup.Name = "PART_Popup";
            miPopup.SetValue(Popup.AllowsTransparencyProperty, true);
            miPopup.SetBinding(Popup.IsOpenProperty, new Binding("IsSubmenuOpen") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
            miPopup.SetValue(Popup.PlacementProperty, PlacementMode.Right);
            miPopup.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);
            FrameworkElementFactory subBd = new FrameworkElementFactory(typeof(Border));
            subBd.SetValue(Border.BackgroundProperty, ctxBg);
            subBd.SetValue(Border.BorderBrushProperty, ctxBorder);
            subBd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            subBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            subBd.SetValue(Border.PaddingProperty, new Thickness(8));
            subBd.SetValue(FrameworkElement.MinWidthProperty, 150.0);
            FrameworkElementFactory subStack = new FrameworkElementFactory(typeof(StackPanel));
            subStack.SetValue(Panel.IsItemsHostProperty, true);
            subStack.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Cycle);
            subBd.AppendChild(subStack);
            miPopup.AppendChild(subBd);
            miGrid.AppendChild(miPopup);
            miBd.AppendChild(miGrid);

            ControlTemplate menuItemTpl = new ControlTemplate(typeof(MenuItem)) { VisualTree = miBd };
            Trigger miHasItems = new Trigger { Property = MenuItem.HasItemsProperty, Value = true };
            miHasItems.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Arrow"));
            menuItemTpl.Triggers.Add(miHasItems);
            Trigger miHighlight = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            miHighlight.Setters.Add(new Setter(Border.BackgroundProperty, ctxHover, "ItemBd"));
            menuItemTpl.Triggers.Add(miHighlight);

            Style menuItemStyle = new Style(typeof(MenuItem));
            menuItemStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            menuItemStyle.Setters.Add(new Setter(Control.TemplateProperty, menuItemTpl));
            menuItemStyle.Setters.Add(new Setter(Control.ForegroundProperty, text));
            menuItemStyle.Setters.Add(new Setter(Control.FontSizeProperty, 13.6));
            menuItemStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Medium));
            menuItemStyle.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            app.Resources.Add(typeof(MenuItem), menuItemStyle);

            FrameworkElementFactory sepBd = new FrameworkElementFactory(typeof(Border));
            sepBd.SetValue(FrameworkElement.HeightProperty, 1.0);
            sepBd.SetValue(Border.BackgroundProperty, border);
            sepBd.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 4, 6, 4));
            ControlTemplate sepTpl = new ControlTemplate(typeof(Separator)) { VisualTree = sepBd };
            Style sepStyle = new Style(typeof(Separator));
            sepStyle.Setters.Add(new Setter(Control.TemplateProperty, sepTpl));
            app.Resources.Add(typeof(Separator), sepStyle);

            // Clean Amber CheckBox for SettingsModal
            FrameworkElementFactory chkRoot = new FrameworkElementFactory(typeof(StackPanel));
            chkRoot.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            chkRoot.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
            chkRoot.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            FrameworkElementFactory chkBox = new FrameworkElementFactory(typeof(Border));
            chkBox.Name = "ChkBox";
            chkBox.SetValue(FrameworkElement.WidthProperty, 16.0);
            chkBox.SetValue(FrameworkElement.HeightProperty, 16.0);
            chkBox.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            chkBox.SetValue(Border.BackgroundProperty, bgDeep);
            chkBox.SetValue(Border.BorderBrushProperty, border);
            chkBox.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
            chkBox.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            chkBox.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            FrameworkElementFactory chkMark = new FrameworkElementFactory(typeof(TextBlock));
            chkMark.Name = "ChkMark";
            chkMark.SetValue(TextBlock.TextProperty, "✓");
            chkMark.SetValue(TextBlock.ForegroundProperty, bgDeep);
            chkMark.SetValue(TextBlock.FontSizeProperty, 11.0);
            chkMark.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            chkMark.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            chkMark.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            chkMark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            chkBox.AppendChild(chkMark);
            chkRoot.AppendChild(chkBox);
            FrameworkElementFactory chkCp = new FrameworkElementFactory(typeof(ContentPresenter));
            chkCp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            chkRoot.AppendChild(chkCp);

            ControlTemplate chkTpl = new ControlTemplate(typeof(CheckBox)) { VisualTree = chkRoot };
            Trigger chkChecked = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            chkChecked.Setters.Add(new Setter(Border.BackgroundProperty, accent, "ChkBox"));
            chkChecked.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "ChkBox"));
            chkChecked.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "ChkMark"));
            chkTpl.Triggers.Add(chkChecked);
            Trigger chkHover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            chkHover.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "ChkBox"));
            chkTpl.Triggers.Add(chkHover);

            Style chkStyle = new Style(typeof(CheckBox));
            chkStyle.Setters.Add(new Setter(Control.FontFamilyProperty, bodyFont));
            chkStyle.Setters.Add(new Setter(Control.TemplateProperty, chkTpl));
            chkStyle.Setters.Add(new Setter(Control.ForegroundProperty, text));
            chkStyle.Setters.Add(new Setter(Control.FontSizeProperty, 15.0));
            chkStyle.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            app.Resources.Add(typeof(CheckBox), chkStyle);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                string profileDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "VeloPlayer");
                if (!Directory.Exists(profileDir)) Directory.CreateDirectory(profileDir);
                ProfileOptimization.SetProfileRoot(profileDir);
                ProfileOptimization.StartProfile("startup.jit");
            }
            catch
            {
            }

            string vlcError;
            if (!VlcBootstrap.EnsureInitialized(out vlcError))
            {
                MessageBox.Show(
                    vlcError + "\n\nPlease install 64-bit VLC media player or verify C:\\Program Files\\VideoLAN\\VLC exists.",
                    "Flux Player - Missing LibVLC",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return 1;
            }

            AppSettings settings = AppSettings.Load();
            if (args != null && args.Length > 0 && !string.IsNullOrEmpty(args[0]))
            {
                string argPath = args[0].Trim('"');
                if (Directory.Exists(argPath))
                {
                    settings.AddSource(argPath);
                }
                else if (File.Exists(argPath))
                {
                    settings.AddSource(Path.GetDirectoryName(argPath));
                }
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            ApplyDarkThemeResources(app);

            MainWindow mainWindow = new MainWindow(settings);
            app.MainWindow = mainWindow;
            return app.Run(mainWindow);
        }
    }
}
