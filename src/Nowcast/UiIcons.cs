using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Nowcast
{
	internal static class UiIcons
	{
		internal static FrameworkElement Create(string name, Brush stroke, double size = 18.0)
		{
			string source;
			switch (name)
			{
			case "Edit":
				source = "M4,16 L16,4 L20,8 L8,20 L3,21 Z M13,7 L17,11";
				break;
			case "folder":
				source = "M3,7 Q3,5 5,5 L10,5 L12,8 L20,8 Q21,8 21,10 L21,18 Q21,20 19,20 L5,20 Q3,20 3,18 Z";
				break;
			case "Lock":
				source = "M7,10 L7,7 C7,0 17,0 17,7 L17,10 M6,10 L18,10 Q20,10 20,12 L20,20 Q20,22 18,22 L6,22 Q4,22 4,20 L4,12 Q4,10 6,10 Z M12,15 L12,18";
				break;
			case "Music":
				source = "M9,17 L9,5 L20,3 L20,15 M9,9 L20,7 M9,17 C9,22 2,22 2,18 C2,14 9,14 9,17 M20,15 C20,20 13,20 13,16 C13,12 20,12 20,15";
				break;
			case "Активность":
				source = "M5,4 L19,4 Q21,4 21,6 L21,18 Q21,20 19,20 L5,20 Q3,20 3,18 L3,6 Q3,4 5,4 Z M10,8 L16,12 L10,16 Z";
				break;
			case "Мои статусы":
				source = "M7,3 L19,3 Q21,3 21,5 L21,17 M5,7 L15,7 Q17,7 17,9 L17,19 Q17,21 15,21 L5,21 Q3,21 3,19 L3,9 Q3,7 5,7 Z";
				break;
			case "Приложения":
				source = "M3,3 L10,3 L10,10 L3,10 Z M14,3 L21,3 L21,10 L14,10 Z M3,14 L10,14 L10,21 L3,21 Z M14,14 L21,14 L21,21 L14,21 Z";
				break;
			case "Каталог":
				source = "M3,4 L10,4 L10,11 L3,11 Z M14,4 L21,4 L21,11 L14,11 Z M3,14 L10,14 L10,20 L3,20 Z M14,14 L21,14 L21,20 L14,20 Z";
				break;
			case "Профиль":
				source = "M16,7 A4,4 0 1 1 8,7 A4,4 0 1 1 16,7 M4,21 L4,19 C4,12 20,12 20,19 L20,21";
				break;
			case "Оформление":
				source = "M3,5 L21,5 L21,19 L3,19 Z M4,17 L9,11 L13,15 L16,12 L21,17 M17,8 L17,9";
				break;
			case "Статистика":
				source = "M3,3 L3,21 L21,21 M7,17 L7,12 M12,17 L12,7 M17,17 L17,4";
				break;
			case "Настройки":
				source = "M3,6 L8,6 M12,6 L21,6 M3,12 L15,12 M19,12 L21,12 M3,18 L5,18 M9,18 L21,18 M8,3 L12,3 L12,9 L8,9 Z M15,9 L19,9 L19,15 L15,15 Z M5,15 L9,15 L9,21 L5,21 Z";
				break;
			case "Pause":
				source = "M8,5 L8,19 M16,5 L16,19";
				break;
			case "Значки":
				source = "M7,3 L17,3 L17,10 C17,17 7,17 7,10 Z M7,5 L3,5 L3,8 Q3,12 8,12 M17,5 L21,5 L21,8 Q21,12 16,12 M12,16 L12,21 M8,21 L16,21";
				break;
			case "Play":
				source = "M8,4 L20,12 L8,20 Z";
				break;
			default:
				source = "M5,7 L5,17 L19,17 L19,7 Z M8,11 L11,14 L14,10 L19,16";
				break;
			}
			Path element = new Path
			{
				Data = Geometry.Parse(source),
				Stroke = stroke,
				StrokeThickness = 1.6,
				StrokeStartLineCap = PenLineCap.Round,
				StrokeEndLineCap = PenLineCap.Round,
				StrokeLineJoin = PenLineJoin.Round
			};
			Canvas canvas = new Canvas
			{
				Width = 24.0,
				Height = 24.0
			};
			canvas.Children.Add(element);
			return new Viewbox
			{
				Width = size,
				Height = size,
				Child = canvas,
				VerticalAlignment = VerticalAlignment.Center,
				IsHitTestVisible = false
			};
		}
	}
}
