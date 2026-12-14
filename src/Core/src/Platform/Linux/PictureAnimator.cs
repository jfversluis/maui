#nullable enable
using System;

namespace Microsoft.Maui.Platform
{
	/// <summary>
	/// Plays a GdkPixbuf animation in a <see cref="Gtk.Picture"/>, one frame per GLib timeout.
	/// </summary>
	internal sealed class PictureAnimator : IDisposable
	{
		// gdk-pixbuf reports GIF frames without a delay as 20 ms. Browsers show such frames for 100 ms.
		const int UnspecifiedFrameDelay = 20;
		const int DefaultFrameDelay = 100;

		readonly Gtk.Picture _picture;
		readonly GdkPixbuf.PixbufAnimation _animation;
		// The animation advances on its own clock, so pausing and resuming continues from the same frame.
		readonly GLib.TimeVal _time = new();
		GdkPixbuf.PixbufAnimationIter? _iterator;
		Gdk.Texture? _frame;
		uint _timeoutId;

		public PictureAnimator(Gtk.Picture picture, GdkPixbuf.PixbufAnimation animation)
		{
			_picture = picture;
			_animation = animation;
		}

		public void Start()
		{
			if (_timeoutId != 0)
				return;

			if (_iterator is null)
			{
				_iterator = _animation.GetIter(_time);
				ShowFrame(_iterator);
			}

			ScheduleNextFrame(_iterator);
		}

		public void Stop()
		{
			if (_timeoutId == 0)
				return;

			GLib.Functions.SourceRemove(_timeoutId);
			_timeoutId = 0;
		}

		public void Dispose()
		{
			Stop();
			_frame?.Dispose();
			_frame = null;
			_iterator?.Dispose();
			_iterator = null;
		}

		void ScheduleNextFrame(GdkPixbuf.PixbufAnimationIter iterator)
		{
			// A negative delay means the current frame is the last one.
			var delay = iterator.GetDelayTime();
			if (delay < 0)
				return;

			var interval = delay <= UnspecifiedFrameDelay ? DefaultFrameDelay : delay;
			_timeoutId = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, (uint)interval, () =>
			{
				_timeoutId = 0;
				if (_iterator is not GdkPixbuf.PixbufAnimationIter current)
					return false;

				_time.Add(Math.Max(current.GetDelayTime(), 1) * 1000L);
				if (current.Advance(_time))
					ShowFrame(current);

				ScheduleNextFrame(current);
				return false;
			});
		}

		void ShowFrame(GdkPixbuf.PixbufAnimationIter iterator)
		{
			var frame = Gdk.Texture.NewForPixbuf(iterator.GetPixbuf());
			_picture.SetPaintable(frame);
			_frame?.Dispose();
			_frame = frame;
		}
	}
}
