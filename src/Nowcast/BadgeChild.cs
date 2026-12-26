using System;

namespace Nowcast
{
	internal sealed class BadgeChild : IDisposable
	{
		internal IntPtr Handle;

		internal int Id;
		internal BadgeRpc Rpc;

		internal bool Alive
		{
			get
			{
				if (Handle != IntPtr.Zero)
				{
					return BadgeProcessGroup.WaitForSingleObject(Handle, 0u) == 258 && (Rpc == null || Rpc.Alive);
				}
				return false;
			}
		}

		public void Dispose()
		{
			if(Rpc!=null){Rpc.Dispose();Rpc=null;}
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
