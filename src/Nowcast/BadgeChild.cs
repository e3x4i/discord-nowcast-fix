using System;

namespace Nowcast
{
	internal sealed class BadgeChild : IDisposable
	{
		internal IntPtr Handle;

		internal int Id;

		internal bool Alive
		{
			get
			{
				if (Handle != IntPtr.Zero)
				{
					return BadgeProcessGroup.WaitForSingleObject(Handle, 0u) == 258;
				}
				return false;
			}
		}

		public void Dispose()
		{
			if (!(Handle == IntPtr.Zero))
			{
				if (Alive)
				{
					BadgeProcessGroup.TerminateProcess(Handle, 0u);
					BadgeProcessGroup.WaitForSingleObject(Handle, 2000u);
				}
				BadgeProcessGroup.CloseHandle(Handle);
				Handle = IntPtr.Zero;
			}
		}
	}
}
