using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Nowcast
{
	internal static class WindowTitles
	{
		private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr window);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetWindowTextLength(IntPtr window);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);

		public static List<string> Read()
		{
			List<string> titles = new List<string>();
			EnumWindows((IntPtr window, IntPtr parameter) =>
			{
				if (!IsWindowVisible(window))
				{
					return true;
				}
				int windowTextLength = GetWindowTextLength(window);
				if (windowTextLength == 0)
				{
					return true;
				}
				StringBuilder stringBuilder = new StringBuilder(windowTextLength + 1);
				GetWindowText(window, stringBuilder, stringBuilder.Capacity);
				titles.Add(stringBuilder.ToString());
				return true;
			}, IntPtr.Zero);
			return titles;
		}
	}
}
