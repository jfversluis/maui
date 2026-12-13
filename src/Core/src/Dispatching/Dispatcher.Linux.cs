using System;
using System.Threading;

namespace Microsoft.Maui.Dispatching
{
	/// <inheritdoc/>
	public partial class Dispatcher : IDispatcher
	{
		static int s_mainThreadId;

		readonly int _threadId;

		internal Dispatcher(int threadId)
		{
			_threadId = threadId;
		}

		/// <summary>
		/// Records the thread that runs the GLib default main context. <see cref="MauiGtkApplication.Run(string[])"/>
		/// sets it before it builds the MAUI app; until then the first thread to request a dispatcher is used.
		/// </summary>
		internal static void SetMainThread(int threadId) =>
			Volatile.Write(ref s_mainThreadId, threadId);

		internal static void EnsureMainThread(int threadId) =>
			Interlocked.CompareExchange(ref s_mainThreadId, threadId, 0);

		internal static int MainThreadId => Volatile.Read(ref s_mainThreadId);

		bool IsDispatchRequiredImplementation() =>
			Environment.CurrentManagedThreadId != _threadId;

		static bool DispatchImplementation(Action action)
		{
			GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, () =>
			{
				action();
				return false;
			});
			return true;
		}

		static bool DispatchDelayedImplementation(TimeSpan delay, Action action)
		{
			GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, ToMilliseconds(delay), () =>
			{
				action();
				return false;
			});
			return true;
		}

		static DispatcherTimer CreateTimerImplementation() => new DispatcherTimer();

		internal static uint ToMilliseconds(TimeSpan value) =>
			(uint)Math.Clamp(value.TotalMilliseconds, 0, uint.MaxValue);
	}

	/// <inheritdoc/>
	partial class DispatcherTimer : IDispatcherTimer
	{
		uint _sourceId;

		/// <inheritdoc/>
		public TimeSpan Interval { get; set; }

		/// <inheritdoc/>
		public bool IsRepeating { get; set; } = true;

		/// <inheritdoc/>
		public bool IsRunning { get; private set; }

		/// <inheritdoc/>
		public event EventHandler? Tick;

		/// <inheritdoc/>
		public void Start()
		{
			if (IsRunning)
				return;

			IsRunning = true;
			_sourceId = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, Dispatcher.ToMilliseconds(Interval), OnTimerTick);
		}

		/// <inheritdoc/>
		public void Stop()
		{
			if (!IsRunning)
				return;

			IsRunning = false;
			if (_sourceId != 0)
			{
				GLib.Functions.SourceRemove(_sourceId);
				_sourceId = 0;
			}
		}

		bool OnTimerTick()
		{
			if (!IsRunning)
				return false;

			Tick?.Invoke(this, EventArgs.Empty);

			if (IsRepeating && IsRunning)
				return true;

			// Returning false destroys the GLib source, so it must not be removed again.
			_sourceId = 0;
			IsRunning = false;
			return false;
		}
	}

	/// <inheritdoc/>
	public partial class DispatcherProvider
	{
		static Dispatcher? GetForCurrentThreadImplementation()
		{
			var threadId = Environment.CurrentManagedThreadId;
			Dispatcher.EnsureMainThread(threadId);
			return Dispatcher.MainThreadId == threadId ? new Dispatcher(threadId) : null;
		}
	}
}
