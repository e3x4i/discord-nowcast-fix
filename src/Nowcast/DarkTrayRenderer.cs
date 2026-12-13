using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Nowcast
{
	internal sealed class DarkTrayRenderer : ToolStripProfessionalRenderer
	{
		private sealed class Colors : ProfessionalColorTable
		{
			private static Color Surface = Color.FromArgb(16, 16, 16);

			private static Color Line = Color.FromArgb(45, 45, 45);

			private static Color Hover = Color.FromArgb(35, 35, 35);

			public override Color ToolStripDropDownBackground
			{
				get
				{
					return Surface;
				}
			}

			public override Color ImageMarginGradientBegin
			{
				get
				{
					return Surface;
				}
			}

			public override Color ImageMarginGradientMiddle
			{
				get
				{
					return Surface;
				}
			}

			public override Color ImageMarginGradientEnd
			{
				get
				{
					return Surface;
				}
			}

			public override Color MenuBorder
			{
				get
				{
					return Line;
				}
			}

			public override Color MenuItemBorder
			{
				get
				{
					return Hover;
				}
			}

			public override Color MenuItemSelected
			{
				get
				{
					return Hover;
				}
			}

			public override Color MenuItemSelectedGradientBegin
			{
				get
				{
					return Hover;
				}
			}

			public override Color MenuItemSelectedGradientEnd
			{
				get
				{
					return Hover;
				}
			}

			public override Color SeparatorDark
			{
				get
				{
					return Line;
				}
			}

			public override Color SeparatorLight
			{
				get
				{
					return Surface;
				}
			}
		}

		private static readonly Color Surface = Color.FromArgb(16, 16, 16);

		private static readonly Color Hover = Color.FromArgb(38, 38, 38);

		public DarkTrayRenderer()
			: base(new Colors
			{
				UseSystemColors = false
			})
		{
			RoundedEdges = false;
		}

		protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
		{
			using (SolidBrush brush = new SolidBrush(Surface))
			{
				e.Graphics.FillRectangle(brush, e.AffectedBounds);
			}
		}

		protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
		{
			using (Pen pen = new Pen(Color.FromArgb(45, 45, 45)))
			{
				e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
			}
		}

		protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
		{
			using (SolidBrush brush = new SolidBrush(Surface))
			{
				e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
			}
			if (!e.Item.Selected && !e.Item.Pressed)
			{
				return;
			}
			Rectangle rectangle = new Rectangle(2, 2, e.Item.Width - 4, e.Item.Height - 4);
			int num = 10;
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				using (SolidBrush brush2 = new SolidBrush(Hover))
				{
					graphicsPath.AddArc(rectangle.Left, rectangle.Top, num, num, 180f, 90f);
					graphicsPath.AddArc(rectangle.Right - num, rectangle.Top, num, num, 270f, 90f);
					graphicsPath.AddArc(rectangle.Right - num, rectangle.Bottom - num, num, num, 0f, 90f);
					graphicsPath.AddArc(rectangle.Left, rectangle.Bottom - num, num, num, 90f, 90f);
					graphicsPath.CloseFigure();
					SmoothingMode smoothingMode = e.Graphics.SmoothingMode;
					e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
					e.Graphics.FillPath(brush2, graphicsPath);
					e.Graphics.SmoothingMode = smoothingMode;
				}
			}
		}

		protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
		{
			using (Pen pen = new Pen(Color.FromArgb(42, 42, 42)))
			{
				e.Graphics.DrawLine(pen, 12, e.Item.Height / 2, e.Item.Width - 12, e.Item.Height / 2);
			}
		}

		protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
		{
			e.TextColor = (e.Item.Enabled ? Color.FromArgb(234, 232, 228) : Color.FromArgb(110, 110, 110));
			e.TextRectangle = new Rectangle(14, 0, e.Item.Width - 28, e.Item.Height);
			e.TextFormat = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
			base.OnRenderItemText(e);
		}
	}
}
