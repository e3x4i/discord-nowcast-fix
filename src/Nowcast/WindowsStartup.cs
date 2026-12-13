using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Nowcast
{
	internal static class WindowsStartup
	{
		private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

		private const string RunName = "NowcastFixNative";

		private const string Preferences = "Software\\NowcastFix\\Preferences";

		private const string Asked = "StartupPromptShown";

		internal static bool Enabled()
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
			{
				return registryKey != null && registryKey.GetValue("NowcastFixNative") != null;
			}
		}

		internal static void SetEnabled(bool enable)
		{
			if (enable)
			{
				using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
				{
					registryKey.SetValue("NowcastFixNative", ReleaseInfo.StartupCommand(Assembly.GetExecutingAssembly().Location));
					return;
				}
			}
			using (RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", true))
			{
				if (registryKey2 != null)
				{
					registryKey2.DeleteValue("NowcastFixNative", false);
				}
			}
		}

		internal static void FirstRun(Func<bool?> ask)
		{
			using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\NowcastFix\\Preferences"))
			{
				if (!object.Equals(registryKey.GetValue("StartupPromptShown"), 1))
				{
					bool? flag = ask();
					registryKey.SetValue("StartupPromptShown", 1, RegistryValueKind.DWord);
					if (flag.HasValue)
					{
						SetEnabled(flag.Value);
					}
				}
			}
		}

		internal static bool? Ask()
		{
			bool? choice = null;
			Window dialog = new Window
			{
				Title = UiLanguage.T("Автозагрузка Nowcast"),
				Width = 480.0,
				SizeToContent = SizeToContent.Height,
				WindowStyle = WindowStyle.None,
				AllowsTransparency = true,
				Background = Brushes.Transparent,
				ResizeMode = ResizeMode.NoResize,
				WindowStartupLocation = WindowStartupLocation.CenterScreen,
				ShowInTaskbar = true,
				FontFamily = new FontFamily("Segoe UI"),
				FontSize = 14.0
			};
			using (FileStream stream = File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "theme", "Theme.xaml")))
			{
				dialog.Resources = (ResourceDictionary)XamlReader.Load((Stream)stream);
			}
			StackPanel stackPanel = new StackPanel();
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 22.0),
				LastChildFill = true
			};
			Button button = new Button
			{
				Content = "×",
				Style = (Style)dialog.FindResource("Quiet"),
				Width = 34.0,
				Height = 32.0,
				Padding = new Thickness(0.0),
				FontSize = 20.0,
				ToolTip = "Закрыть"
			};
			AutomationProperties.SetName(button, "Закрыть");
			button.Click += delegate
			{
				dialog.Close();
			};
			DockPanel.SetDock(button, Dock.Right);
			dockPanel.Children.Add(button);
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			Image element = new Image
			{
				Source = new BitmapImage(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "icon.png"))),
				Width = 29.0,
				Height = 29.0
			};
			stackPanel2.Children.Add(element);
			stackPanel2.Children.Add(new TextBlock
			{
				Text = "Nowcast",
				FontSize = 16.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = (Brush)dialog.FindResource("Ink"),
				Margin = new Thickness(9.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			});
			dockPanel.Children.Add(stackPanel2);
			stackPanel2.MouseLeftButtonDown += delegate
			{
				dialog.DragMove();
			};
			stackPanel.Children.Add(dockPanel);
			stackPanel.Children.Add(new TextBlock
			{
				Text = "Запускать вместе с Windows?",
				FontSize = 25.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = (Brush)dialog.FindResource("Ink"),
				TextWrapping = TextWrapping.Wrap
			});
			stackPanel.Children.Add(new TextBlock
			{
				Text = "При входе в Windows Nowcast запустится в трее, без открытия окна. Автозапуск можно изменить в настройках.",
				Foreground = (Brush)dialog.FindResource("Muted"),
				TextWrapping = TextWrapping.Wrap,
				LineHeight = 21.0,
				Margin = new Thickness(0.0, 9.0, 0.0, 23.0)
			});
			StackPanel stackPanel3 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Right
			};
			Button button2 = new Button
			{
				Content = "Нет",
				MinWidth = 72.0,
				Height = 37.0
			};
			Button button3 = new Button
			{
				Content = "Да, запускать",
				Style = (Style)dialog.FindResource("Primary"),
				MinWidth = 130.0,
				Height = 37.0,
				Margin = new Thickness(8.0, 0.0, 0.0, 0.0)
			};
			button2.Click += delegate
			{
				choice = false;
				dialog.Close();
			};
			button3.Click += delegate
			{
				choice = true;
				dialog.Close();
			};
			dialog.PreviewKeyDown += (object sender, KeyEventArgs key) =>
			{
				if (key.Key == Key.Escape)
				{
					key.Handled = true;
					dialog.Close();
				}
			};
			stackPanel3.Children.Add(button2);
			stackPanel3.Children.Add(button3);
			stackPanel.Children.Add(stackPanel3);
			dialog.Content = new Border
			{
				CornerRadius = new CornerRadius(17.0),
				BorderThickness = new Thickness(1.0),
				BorderBrush = (Brush)dialog.FindResource("Line"),
				Background = (Brush)dialog.FindResource("Surface"),
				Margin = new Thickness(8.0),
				Padding = new Thickness(24.0, 18.0, 24.0, 21.0),
				Child = stackPanel
			};
			UiLanguage.Observe(dialog); dialog.ShowDialog();
			return choice;
		}
	}
}

