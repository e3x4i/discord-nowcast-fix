using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Nowcast
{
	internal sealed class DeletePresetDialog : Window
	{
		internal readonly Button DeleteButton = new Button
		{
			Content = "Удалить статус",
			MinWidth = 130.0
		};

		internal readonly Button CancelButton = new Button
		{
			Content = "Отмена",
			IsCancel = true,
			IsDefault = true,
			MinWidth = 96.0,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};

		public DeletePresetDialog(Window owner, string name)
			: this(owner, "Удалить статус?", "«" + name + "» исчезнет из сохранённых статусов. Текущая активность в Discord останется прежней.", "Удалить статус")
		{
		}

		public DeletePresetDialog(Window owner, string heading, string description, string action, bool confirmation = true)
		{
			Owner = owner;
			Resources = owner.Resources;
			Title = heading;
			Width = 460.0;
			SizeToContent = SizeToContent.Height;
			UseLayoutRounding = true;
			SnapsToDevicePixels = true;
			DeleteButton.Content = action;
			WindowStartupLocation = WindowStartupLocation.CenterOwner;
			WindowStyle = WindowStyle.None;
			ResizeMode = ResizeMode.NoResize;
			ShowInTaskbar = false;
			Background = (Brush)FindResource("Surface");
			Foreground = (Brush)FindResource("Ink");
			FontFamily = owner.FontFamily;
			FontSize = 14.0;
			Border border = new Border
			{
				BorderBrush = (Brush)FindResource("Line"),
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(24.0),
				Background = Background
			};
			StackPanel stackPanel = (StackPanel)(border.Child = new StackPanel());
			Content = border;
			TextBlock textBlock = new TextBlock
			{
				Text = heading,
				FontSize = 20.0,
				FontWeight = FontWeights.SemiBold,
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
			};
			textBlock.MouseLeftButtonDown += delegate
			{
				DragMove();
			};
			stackPanel.Children.Add(textBlock);
			stackPanel.Children.Add(new TextBlock
			{
				Text = description,
				TextWrapping = TextWrapping.Wrap,
				Foreground = (Brush)FindResource("Muted"),
				Margin = new Thickness(0.0, 0.0, 0.0, 24.0)
			});
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Right
			};
			stackPanel.Children.Add(stackPanel2);
			stackPanel2.Children.Add(CancelButton);
			if (confirmation)
			{
				stackPanel2.Children.Add(DeleteButton);
			}
			else
			{
				CancelButton.Content = "Понятно";
				CancelButton.Margin = new Thickness(0.0);
			}
			CancelButton.Click += delegate
			{
				DialogResult = false;
			};
			DeleteButton.Click += delegate
			{
				DialogResult = true;
			};
			PreviewKeyDown += (object sender, KeyEventArgs e) =>
			{
				if (e.Key == Key.Escape)
				{
					e.Handled = true;
					DialogResult = false;
				}
			};
		}
	}
}
