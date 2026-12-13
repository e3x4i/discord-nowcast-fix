using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Nowcast
{
	internal sealed class BadgeProcessGroup : IDisposable
	{
		private struct BasicLimits
		{
			public long ProcessTime;

			public long JobTime;

			public uint Flags;

			public UIntPtr MinWorking;

			public UIntPtr MaxWorking;

			public uint ProcessCount;

			public UIntPtr Affinity;

			public uint Priority;

			public uint Scheduling;
		}

		private struct IoCounters
		{
			public ulong ReadOps;

			public ulong WriteOps;

			public ulong OtherOps;

			public ulong ReadBytes;

			public ulong WriteBytes;

			public ulong OtherBytes;
		}

		private struct Limits
		{
			public BasicLimits Basic;

			public IoCounters Io;

			public UIntPtr ProcessMemory;

			public UIntPtr JobMemory;

			public UIntPtr PeakProcess;

			public UIntPtr PeakJob;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct Startup
		{
			public int Size;

			public string Reserved;

			public string Desktop;

			public string Title;

			public int X;

			public int Y;

			public int Width;

			public int Height;

			public int CharsX;

			public int CharsY;

			public int Fill;

			public int Flags;

			public short Show;

			public short ReservedSize;

			public IntPtr Reserved2;

			public IntPtr Input;

			public IntPtr Output;

			public IntPtr Error;
		}

		private struct ProcessInfo
		{
			public IntPtr Process;

			public IntPtr Thread;

			public int ProcessId;

			public int ThreadId;
		}

		private IntPtr job;

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool SetInformationJobObject(IntPtr job, int type, ref Limits limits, uint size);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool TerminateJobObject(IntPtr job, uint exitCode);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern bool CreateProcess(string application, StringBuilder command, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string folder, ref Startup startup, out ProcessInfo info);

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern uint ResumeThread(IntPtr thread);

		[DllImport("kernel32.dll")]
		internal static extern bool CloseHandle(IntPtr handle);

		[DllImport("kernel32.dll")]
		internal static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

		[DllImport("kernel32.dll")]
		internal static extern bool TerminateProcess(IntPtr process, uint exitCode);

		internal BadgeProcessGroup()
		{
			job = CreateJobObject(IntPtr.Zero, null);
			if (job == IntPtr.Zero)
			{
				throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось создать группу процессов.");
			}
			Limits limits = new Limits
			{
				Basic = 
				{
					Flags = 8192u
				}
			};
			if (!SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf(typeof(Limits))))
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				Dispose();
				throw new Win32Exception(lastWin32Error, "Не удалось включить завершение дочерних процессов при выходе.");
			}
		}

		internal static string Quote(string value)
		{
			StringBuilder stringBuilder = new StringBuilder("\"");
			int num = 0;
			string text = value ?? "";
			foreach (char c in text)
			{
				switch (c)
				{
				case '\\':
					num++;
					continue;
				case '"':
					stringBuilder.Append('\\', num * 2 + 1);
					stringBuilder.Append(c);
					break;
				default:
					stringBuilder.Append('\\', num);
					stringBuilder.Append(c);
					break;
				}
				num = 0;
			}
			stringBuilder.Append('\\', num * 2);
			stringBuilder.Append('"');
			return stringBuilder.ToString();
		}

		internal BadgeChild Launch(BadgeGame game, string folder, string helper)
		{
			if (job == IntPtr.Zero)
			{
				throw new ObjectDisposedException("BadgeProcessGroup");
			}
			if (BadgeCatalogue.SafeRelativePath(game.Executable) != game.Executable)
			{
				throw new InvalidDataException("Недопустимый путь игры.");
			}
			string value = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
			string fullPath = Path.GetFullPath(Path.Combine(folder, game.Executable));
			if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidDataException("Путь игры выходит за папку сессии.");
			}
			Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
			File.Copy(helper, fullPath, true);
			Startup startup = new Startup
			{
				Size = Marshal.SizeOf(typeof(Startup))
			};
			StringBuilder command = new StringBuilder(Quote(fullPath) + " " + Quote(game.Name) + (string.IsNullOrWhiteSpace(game.Arguments) ? "" : (" " + game.Arguments)));
			ProcessInfo info;
			if (!CreateProcess(fullPath, command, IntPtr.Zero, IntPtr.Zero, false, 134217732u, IntPtr.Zero, Path.GetDirectoryName(fullPath), ref startup, out info))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось запустить «" + game.Name + "».");
			}
			try
			{
				if (!AssignProcessToJobObject(job, info.Process))
				{
					throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows отклонила защищённую группу процессов.");
				}
				if (ResumeThread(info.Thread) == uint.MaxValue)
				{
					throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось запустить окно активности.");
				}
				return new BadgeChild
				{
					Handle = info.Process,
					Id = info.ProcessId
				};
			}
			catch
			{
				TerminateProcess(info.Process, 1u);
				WaitForSingleObject(info.Process, 2000u);
				CloseHandle(info.Process);
				throw;
			}
			finally
			{
				CloseHandle(info.Thread);
			}
		}

		internal void Kill()
		{
			if (job != IntPtr.Zero && !TerminateJobObject(job, 0u))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось остановить группу процессов.");
			}
		}

		public void Dispose()
		{
			if (job != IntPtr.Zero)
			{
				CloseHandle(job);
				job = IntPtr.Zero;
			}
		}
	}
}
