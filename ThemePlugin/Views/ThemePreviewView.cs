using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ThemePlugin.Views
{
    /// <summary>
    /// This preview owns a private palette dictionary. It demonstrates representative host UI without merging
    /// resources into Application.Current, so browsing settings never changes the live application theme.
    /// </summary>
    public sealed class ThemePreviewView : UserControl
    {
        private static readonly IReadOnlyDictionary<string, Color> DefaultColors = new Dictionary<string, Color>
        {
            ["WindowBackgroundColor"] = Color.FromRgb(0x10, 0x12, 0x17),
            ["SidebarBackgroundColor"] = Color.FromRgb(0x15, 0x18, 0x1F),
            ["CardBackgroundColor"] = Color.FromRgb(0x19, 0x1D, 0x25),
            ["InputBackgroundColor"] = Color.FromRgb(0x11, 0x14, 0x1A),
            ["BorderColor"] = Color.FromRgb(0x2A, 0x30, 0x3C),
            ["AccentColor"] = Color.FromRgb(0x7C, 0x5C, 0xFC),
            ["PrimaryTextColor"] = Color.FromRgb(0xF4, 0xF6, 0xFA),
            ["SecondaryTextColor"] = Color.FromRgb(0xA8, 0xAF, 0xBC)
        };

        private readonly ResourceDictionary? _themeResources;

        public ThemePreviewView(string displayName, Uri? resourceUri)
        {
            if (resourceUri is not null)
                _themeResources = new ResourceDictionary { Source = resourceUri };

            Content = CreatePreview(displayName);
        }

        private FrameworkElement CreatePreview(string displayName)
        {
            Border frame = new()
            {
                Height = 226,
                Background = Brush("WindowBackgroundColor"),
                BorderBrush = Brush("BorderColor"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                ClipToBounds = true
            };
            Grid layout = new();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            layout.ColumnDefinitions.Add(new ColumnDefinition());
            frame.Child = layout;

            Border sidebar = new() { Background = Brush("SidebarBackgroundColor"), Padding = new Thickness(12) };
            StackPanel sidebarContent = new();
            sidebarContent.Children.Add(Text("SIMULCAST", 10, FontWeights.Bold, "AccentColor"));
            sidebarContent.Children.Add(Spacer(17));
            sidebarContent.Children.Add(NavigationItem("Receivers", true));
            sidebarContent.Children.Add(NavigationItem("Plugins", false));
            sidebarContent.Children.Add(NavigationItem("Settings", false));
            sidebar.Child = sidebarContent;
            layout.Children.Add(sidebar);

            Grid content = new() { Margin = new Thickness(15, 12, 15, 14) };
            Grid.SetColumn(content, 1);
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(11) });
            content.RowDefinitions.Add(new RowDefinition());
            content.Children.Add(Text(displayName, 15, FontWeights.SemiBold, "PrimaryTextColor"));

            Border card = new()
            {
                Background = Brush("CardBackgroundColor"),
                BorderBrush = Brush("BorderColor"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(13)
            };
            Grid.SetRow(card, 2);
            StackPanel cardContent = new();
            cardContent.Children.Add(Text("Receiver Overview", 12, FontWeights.SemiBold, "PrimaryTextColor"));
            cardContent.Children.Add(Text("Representative plugin-provided UI preview", 9, FontWeights.Normal, "SecondaryTextColor", new Thickness(0, 4, 0, 10)));
            cardContent.Children.Add(CreateInput());
            cardContent.Children.Add(CreateButtons());
            card.Child = cardContent;
            content.Children.Add(card);
            layout.Children.Add(content);
            return frame;
        }

        private FrameworkElement NavigationItem(string text, bool selected)
        {
            Border item = new()
            {
                Margin = new Thickness(0, 0, 0, 7),
                Padding = new Thickness(8, 7, 8, 7),
                Background = selected ? Brush("AccentColor", 0.24) : Brushes.Transparent,
                CornerRadius = new CornerRadius(5),
                Child = Text(text, 10, selected ? FontWeights.SemiBold : FontWeights.Normal, selected ? "PrimaryTextColor" : "SecondaryTextColor")
            };
            return item;
        }

        private FrameworkElement CreateInput()
        {
            Border input = new()
            {
                Height = 32,
                Background = Brush("InputBackgroundColor"),
                BorderBrush = Brush("BorderColor"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 0, 9, 0),
                Child = Text("Channel 103", 10, FontWeights.Normal, "SecondaryTextColor")
            };
            ((TextBlock)input.Child).VerticalAlignment = VerticalAlignment.Center;
            return input;
        }

        private FrameworkElement CreateButtons()
        {
            Grid buttons = new() { Margin = new Thickness(0, 10, 0, 0) };
            buttons.ColumnDefinitions.Add(new ColumnDefinition());
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            buttons.ColumnDefinitions.Add(new ColumnDefinition());
            buttons.Children.Add(CreateButton("Refresh", false));
            Border primary = CreateButton("Set Channel", true);
            Grid.SetColumn(primary, 2);
            buttons.Children.Add(primary);
            return buttons;
        }

        private Border CreateButton(string text, bool primary)
        {
            return new Border
            {
                Height = 30,
                Background = primary ? Brush("AccentColor") : Brush("InputBackgroundColor"),
                BorderBrush = primary ? Brush("AccentColor") : Brush("BorderColor"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Child = Text(text, 10, FontWeights.SemiBold, "PrimaryTextColor", new Thickness(0), TextAlignment.Center)
            };
        }

        private SolidColorBrush Brush(string key, double opacity = 1)
        {
            Color color = _themeResources?[key] is Color themeColor ? themeColor : DefaultColors[key];
            SolidColorBrush brush = new(color) { Opacity = opacity };
            brush.Freeze();
            return brush;
        }

        private TextBlock Text(string value, double size, FontWeight weight, string colorKey, Thickness? margin = null, TextAlignment alignment = TextAlignment.Left)
        {
            return new TextBlock
            {
                Text = value,
                FontSize = size,
                FontWeight = weight,
                Foreground = Brush(colorKey),
                Margin = margin ?? new Thickness(0),
                TextAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static Border Spacer(double height)
        {
            return new Border { Height = height };
        }
    }
}
