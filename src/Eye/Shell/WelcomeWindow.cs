using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Notchify.Core;

namespace Notchify.Shell
{
    public class WelcomeWindow : Window
    {
        private TextBox _box = new TextBox();

        public WelcomeWindow()
        {
            try
            {
                Width = 380;
                Height = 220;
                WindowStyle = WindowStyle.None;
                AllowsTransparency = true;
                Background = Brushes.Transparent;
                ResizeMode = ResizeMode.NoResize;
                Topmost = true;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;

                var light = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE));
                var dim = new SolidColorBrush(Color.FromRgb(0xAA, 0xAA, 0xAA));
                var field = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
                var edge = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3A));

                var root = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11)),
                    BorderBrush = edge,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(24)
                };
                root.MouseLeftButtonDown += (s, e) =>
                {
                    try { DragMove(); } catch { }
                };

                var panel = new StackPanel();

                panel.Children.Add(new TextBlock
                {
                    Text = "Welcome to Eye",
                    Foreground = light,
                    FontSize = 20,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 0, 6)
                });

                panel.Children.Add(new TextBlock
                {
                    Text = "What should I call you?",
                    Foreground = dim,
                    FontSize = 14,
                    Margin = new Thickness(0, 0, 0, 14)
                });

                _box = new TextBox
                {
                    Background = field,
                    Foreground = light,
                    CaretBrush = light,
                    BorderBrush = edge,
                    BorderThickness = new Thickness(1),
                    FontSize = 14,
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 0, 0, 18)
                };
                _box.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter)
                    {
                        e.Handled = true;
                        Submit();
                    }
                };
                panel.Children.Add(_box);

                var buttons = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right
                };

                var skip = new Button
                {
                    Content = "Skip",
                    Width = 90,
                    Height = 30,
                    Margin = new Thickness(0, 0, 10, 0),
                    Background = field,
                    Foreground = light,
                    BorderBrush = edge
                };
                skip.Click += (s, e) =>
                {
                    try { Close(); } catch { }
                };

                var ok = new Button
                {
                    Content = "Continue",
                    Width = 90,
                    Height = 30,
                    Background = new SolidColorBrush(Color.FromRgb(0x2D, 0x6C, 0xDF)),
                    Foreground = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x2D, 0x6C, 0xDF))
                };
                ok.Click += (s, e) => Submit();

                buttons.Children.Add(skip);
                buttons.Children.Add(ok);
                panel.Children.Add(buttons);

                root.Child = panel;
                Content = root;

                Loaded += (s, e) =>
                {
                    try
                    {
                        Activate();
                        _box.Focus();
                        Keyboard.Focus(_box);
                    }
                    catch { }
                };
                ContentRendered += (s, e) =>
                {
                    try { _box.Focus(); } catch { }
                };
            }
            catch
            {
            }
        }

        private void Submit()
        {
            try
            {
                string name = (_box.Text ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    return;
                }
                SettingsStore.Current.Behavior.UserName = name;
                SettingsStore.SaveNow();
                Close();
            }
            catch
            {
                try { Close(); } catch { }
            }
        }
    }
}
