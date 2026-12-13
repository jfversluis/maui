using System;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class TimePickerHandler : ViewHandler<ITimePicker, Gtk.Box>
	{
		PickerDialog? _dialog;

		Gtk.Button? Button => PlatformView?.GetFirstChild() as Gtk.Button;

		protected override Gtk.Box CreatePlatformView()
		{
			var box = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
			box.Append(Gtk.Button.NewWithLabel(string.Empty));
			return box;
		}

		protected override void ConnectHandler(Gtk.Box platformView)
		{
			base.ConnectHandler(platformView);
			if (platformView.GetFirstChild() is Gtk.Button button)
				button.OnClicked += OnClicked;
		}

		protected override void DisconnectHandler(Gtk.Box platformView)
		{
			if (platformView.GetFirstChild() is Gtk.Button button)
				button.OnClicked -= OnClicked;
			_dialog?.Close();
			base.DisconnectHandler(platformView);
		}

		void OnClicked(Gtk.Button sender, EventArgs args) => OpenDialog();

		void OpenDialog()
		{
			if (_dialog is not null || VirtualView is not { } timePicker)
				return;

			var time = timePicker.Time ?? DateTime.Now.TimeOfDay;
			var hours = Gtk.SpinButton.NewWithRange(0, 23, 1);
			hours.SetNumeric(true);
			hours.SetWrap(true);
			hours.SetValue(time.Hours);
			var minutes = Gtk.SpinButton.NewWithRange(0, 59, 1);
			minutes.SetNumeric(true);
			minutes.SetWrap(true);
			minutes.SetValue(time.Minutes);

			var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
			row.Append(hours);
			row.Append(Gtk.Label.New(":"));
			row.Append(minutes);

			_dialog = PickerDialog.Show(PlatformView, "Select Time", row,
				() =>
				{
					// Commit text typed into a spin button that still has focus.
					hours.Update();
					minutes.Update();
					if (VirtualView is { } picker)
						picker.Time = new TimeSpan(hours.GetValueAsInt(), minutes.GetValueAsInt(), 0);
				},
				() =>
				{
					_dialog = null;
					if (VirtualView is { } picker)
						picker.IsOpen = false;
				});

			if (_dialog is not null)
				timePicker.IsOpen = true;
		}

		public static void MapFormat(ITimePickerHandler handler, ITimePicker view) =>
			MapTime(handler, view);

		public static void MapTime(ITimePickerHandler handler, ITimePicker view)
		{
			var format = string.IsNullOrEmpty(view.Format) ? "t" : view.Format;
			var text = view.Time is { } time ? DateTime.Today.Add(time).ToString(format) : string.Empty;
			(handler as TimePickerHandler)?.Button?.SetLabel(text);
		}

		public static void MapCharacterSpacing(ITimePickerHandler handler, ITimePicker view) =>
			(handler as TimePickerHandler)?.Button?.UpdateCharacterSpacing(view);

		public static void MapFont(ITimePickerHandler handler, ITimePicker view) =>
			(handler as TimePickerHandler)?.Button?.UpdateFont(view, handler.GetRequiredService<IFontManager>());

		public static void MapTextColor(ITimePickerHandler handler, ITimePicker timePicker) =>
			(handler as TimePickerHandler)?.Button?.UpdateTextColor(timePicker);

		internal static void MapIsOpen(ITimePickerHandler handler, ITimePicker timePicker)
		{
			if (handler is not TimePickerHandler timePickerHandler)
				return;

			if (timePicker.IsOpen)
				timePickerHandler.OpenDialog();
			else
				timePickerHandler._dialog?.Close();
		}
	}
}
