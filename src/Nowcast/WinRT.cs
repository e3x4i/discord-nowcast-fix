using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Nowcast
{
	internal static class WinRT
	{
		private static readonly MethodInfo asTask = typeof(WindowsRuntimeSystemExtensions).GetMethods().First((MethodInfo m) => m.Name == "AsTask" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");

		public static Type Type(string name, string assembly)
		{
			return System.Type.GetType(name + ", " + assembly + ", ContentType=WindowsRuntime", true);
		}

		public static object Await(object operation, Type result, int timeoutMs)
		{
			Task task = (Task)asTask.MakeGenericMethod(result).Invoke(null, new object[1] { operation });
			if (!task.Wait(timeoutMs))
			{
				throw new TimeoutException("no answer in " + timeoutMs + " ms");
			}
			return task.GetType().GetProperty("Result").GetValue(task);
		}

		public static object Get(object target, Type type, string property)
		{
			return type.GetProperty(property).GetValue(target);
		}

		public static object Call(object target, Type type, string method)
		{
			return type.GetMethod(method, System.Type.EmptyTypes).Invoke(target, null);
		}

		public static Stream AsStream(object inputStream)
		{
			Type type = Type("Windows.Storage.Streams.IInputStream", "Windows.Storage.Streams");
			return (Stream)typeof(WindowsRuntimeStreamExtensions).GetMethod("AsStreamForRead", new Type[1] { type }).Invoke(null, new object[1] { inputStream });
		}
	}
}
