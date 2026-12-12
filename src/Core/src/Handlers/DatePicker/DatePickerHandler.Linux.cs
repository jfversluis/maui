using System;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	public partial class DatePickerHandler : ViewHandler<IDatePicker, Gtk.Box>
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
			if (_dialog is not null || VirtualView is not { } datePicker)
				return;

			var calendar = Gtk.Calendar.New();
			var date = datePicker.Date ?? DateTime.Today;
			calendar.SetYear(date.Year);
			calendar.SetMonth(date.Month - 1);
			calendar.SetDay(date.Day);

			_dialog = PickerDialog.Show(PlatformView, "Select Date", calendar,
				() =>
				{
					if (VirtualView is not { } picker)
						return;

					var year = Math.Clamp(calendar.GetYear(), 1, 9999);
					var month = Math.Clamp(calendar.GetMonth() + 1, 1, 12);
					var day = Math.Clamp(calendar.GetDay(), 1, DateTime.DaysInMonth(year, month));
					picker.Date = Clamp(new DateTime(year, month, day), picker);
				},
				() =>
				{
					_dialog = null;
					if (VirtualView is { } picker)
						picker.IsOpen = false;
				});

			if (_dialog is not null)
				datePicker.IsOpen = true;
		}

		public static partial void MapFormat(IDatePickerHandler handler, IDatePicker datePicker) =>
			MapDate(handler, datePicker);

		public static partial void MapDate(IDatePickerHandler handler, IDatePicker datePicker)
		{
			var date = datePicker.Date ?? DateTime.Today;
			var format = string.IsNullOrEmpty(datePicker.Format) ? "d" : datePicker.Format;
			(handler as DatePickerHandler)?.Button?.SetLabel(date.ToString(format));
		}

		public static partial void MapMinimumDate(IDatePickerHandler handler, IDatePicker datePicker) =>
			ClampDate(datePicker);

		public static partial void MapMaximumDate(IDatePickerHandler handler, IDatePicker datePicker) =>
			ClampDate(datePicker);

		public static partial void MapCharacterSpacing(IDatePickerHandler handler, IDatePicker datePicker) =>
			(handler as DatePickerHandler)?.Button?.UpdateCharacterSpacing(datePicker);

		public static partial void MapFont(IDatePickerHandler handler, IDatePicker datePicker) =>
			(handler as DatePickerHandler)?.Button?.UpdateFont(datePicker, handler.GetRequiredService<IFontManager>());

		public static partial void MapTextColor(IDatePickerHandler handler, IDatePicker datePicker) =>
			(handler as DatePickerHandler)?.Button?.UpdateTextColor(datePicker);

		internal static partial void MapIsOpen(IDatePickerHandler handler, IDatePicker datePicker)
		{
			if (handler is not DatePickerHandler datePickerHandler)
				return;

			if (datePicker.IsOpen)
				datePickerHandler.OpenDialog();
			else
				datePickerHandler._dialog?.Close();
		}

		static void ClampDate(IDatePicker datePicker)
		{
			if (datePicker.Date is { } date)
			{
				var clamped = Clamp(date, datePicker);
				if (clamped != date)
					datePicker.Date = clamped;
			}
		}

		static DateTime Clamp(DateTime date, IDatePicker datePicker)
		{
			if (datePicker.MinimumDate is { } minimum && date < minimum)
				return minimum;
			if (datePicker.MaximumDate is { } maximum && date > maximum)
				return maximum;
			return date;
		}
	}
}
