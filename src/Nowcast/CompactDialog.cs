using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nowcast
{
	internal sealed class CompactDialog : Window
	{
		internal readonly StackPanel Actions = new StackPanel();

		internal readonly TextBlock Detail = new TextBlock
		{
			TextWrapping = TextWrapping.Wrap
		};

		internal CompactDialog(string title, string detail, Window owner)
		{
UiLanguage.Observe(this);
			Title = title;
			Width = Math.Min(336.0, SystemParameters.WorkArea.Width);
			MinHeight = 282.0;
			SizeToContent = SizeToContent.Height;
			WindowStyle = WindowStyle.None;
			ResizeMode = ResizeMode.NoResize;
			AllowsTransparency = true;
			Background = Brushes.Transparent;
			if (owner != null && owner.IsVisible && owner.WindowState != WindowState.Minimized)
			{
				Owner = owner;
			}
			WindowStartupLocation = ((Owner == null) ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner);
			if (owner != null)
			{
				Resources = owner.Resources;
			}
			else
			{
				using (FileStream stream = File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "theme", "Theme.xaml")))
				{
					Resources = (ResourceDictionary)XamlReader.Load((Stream)stream);
				}
			}
			Grid grid = new Grid
			{
				RowDefinitions = 
				{
					new RowDefinition
					{
						Height = GridLength.Auto
					},
					new RowDefinition(),
					new RowDefinition
					{
						Height = GridLength.Auto
					}
				}
			};
			DockPanel dockPanel = new DockPanel();
			Button button = new Button
			{
				Content = "×",
				ToolTip = "Закрыть",
				Width = 34.0,
				Height = 34.0,
				MinHeight = 34.0,
				Padding = new Thickness(0.0),
				FontSize = 20.0,
				Style = (Style)FindResource("Quiet")
			};
			AutomationProperties.SetName(button, "Закрыть");
			button.Click += delegate
			{
				Close();
			};
			DockPanel.SetDock(button, Dock.Right);
			dockPanel.Children.Add(button);
			Image element = new Image
			{
				Width = 32.0,
				Height = 32.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Source = new BitmapImage(new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "icon.png")))
			};
			dockPanel.Children.Add(element);
			dockPanel.MouseLeftButtonDown += (object sender, MouseButtonEventArgs e) =>
			{
				if (!e.Handled)
				{
					DragMove();
				}
			};
			grid.Children.Add(dockPanel);
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(0.0, 20.0, 0.0, 22.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel.Children.Add(new TextBlock
			{
				Text = title,
				FontSize = 21.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = (Brush)FindResource("Ink"),
				TextWrapping = TextWrapping.Wrap
			});
			Detail.Text = detail;
			Detail.Foreground = (Brush)FindResource("Muted");
			Detail.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stackPanel.Children.Add(Detail);
			Grid.SetRow(stackPanel, 1);
			grid.Children.Add(stackPanel);
			Grid.SetRow(Actions, 2);
			grid.Children.Add(Actions);
			Content = new Border
			{
				CornerRadius = new CornerRadius(14.0),
				Padding = new Thickness(22.0),
				BorderThickness = new Thickness(1.0),
				BorderBrush = (Brush)FindResource("Line"),
				Background = (Brush)FindResource("Surface"),
				Child = grid
			};
			PreviewKeyDown += (object sender, KeyEventArgs e) =>
			{
				if (e.Key == Key.Escape)
				{
					e.Handled = true;
					Close();
				}
			};
		}
	}
}

