using System;
using System.Threading;

namespace Microsoft.Maui.ApplicationModel
{
	public static partial class MainThread
	{
		static bool PlatformIsMainThread
		{
			get
			{
				var implementation = Volatile.Read(ref s_mainThreadImplementation);
				if (implementation is not null)
					return implementation.IsMainThread();

				return PlatformUtils.IsMainThread;
			}
		}

		static void PlatformBeginInvokeOnMainThread(Action action)
		{
			var implementation = Volatile.Read(ref s_mainThreadImplementation);
			if (implementation is not null)
				implementation.BeginInvokeOnMainThread(action);
			else
				PlatformUtils.BeginInvokeOnMainThread(action);
		}
	}
}
