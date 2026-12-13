using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Nowcast
{
	internal sealed class SmoothExpander : Expander
	{
		private ContentPresenter presenter;

		private int transition;

		public override void OnApplyTemplate()
		{
			base.OnApplyTemplate();
			presenter = GetTemplateChild("Expansion") as ContentPresenter;
			CompleteTransition();
		}

		protected override void OnExpanded()
		{
			Reveal(true);
			base.OnExpanded();
		}

		protected override void OnCollapsed()
		{
			Reveal(false);
			base.OnCollapsed();
		}

		private void Reveal(bool open)
		{
			ApplyTemplate();
			if (presenter == null)
			{
				return;
			}
			double fromValue = (presenter.IsVisible ? presenter.ActualHeight : 0.0);
			int version = ++transition;
			presenter.BeginAnimation(FrameworkElement.HeightProperty, null);
			presenter.Height = double.NaN;
			presenter.Visibility = Visibility.Visible;
			presenter.ClipToBounds = true;
			presenter.Measure(new Size(Math.Max(1.0, ActualWidth), double.PositiveInfinity));
			double num = (open ? presenter.DesiredSize.Height : 0.0);
			if (!IsVisible || !SystemParameters.ClientAreaAnimation)
			{
				CompleteTransition();
				return;
			}
			presenter.Height = num;
			DoubleAnimation doubleAnimation = new DoubleAnimation(fromValue, num, TimeSpan.FromMilliseconds(150.0))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseInOut
				},
				FillBehavior = FillBehavior.Stop
			};
			doubleAnimation.Completed += delegate
			{
				if (version == transition)
				{
					CompleteTransition();
				}
			};
			presenter.BeginAnimation(FrameworkElement.HeightProperty, doubleAnimation, HandoffBehavior.SnapshotAndReplace);
		}

		internal void CompleteTransition()
		{
			transition++;
			if (presenter != null)
			{
				presenter.BeginAnimation(FrameworkElement.HeightProperty, null);
				presenter.Height = double.NaN;
				presenter.Visibility = ((!IsExpanded) ? Visibility.Collapsed : Visibility.Visible);
			}
		}
	}
}
