namespace Microsoft.Maui.Handlers
{
	public partial class StepperHandler : ViewHandler<IStepper, Gtk.SpinButton>
	{
		protected override Gtk.SpinButton CreatePlatformView()
		{
			var spinButton = Gtk.SpinButton.NewWithRange(0, 100, 1);
			spinButton.SetNumeric(true);
			return spinButton;
		}

		protected override void ConnectHandler(Gtk.SpinButton platformView)
		{
			base.ConnectHandler(platformView);
			platformView.OnValueChanged += OnValueChanged;
		}

		protected override void DisconnectHandler(Gtk.SpinButton platformView)
		{
			platformView.OnValueChanged -= OnValueChanged;
			base.DisconnectHandler(platformView);
		}

		void OnValueChanged(Gtk.SpinButton sender, System.EventArgs args)
		{
			if (VirtualView is { } stepper && stepper.Value != sender.GetValue())
				stepper.Value = sender.GetValue();
		}

		public static void MapMinimum(IViewHandler handler, IStepper stepper) =>
			UpdateRange(handler, stepper);

		public static void MapMaximum(IViewHandler handler, IStepper stepper) =>
			UpdateRange(handler, stepper);

		public static void MapIncrement(IViewHandler handler, IStepper stepper)
		{
			if (handler.PlatformView is not Gtk.SpinButton spinButton)
				return;

			spinButton.SetIncrements(stepper.Interval, stepper.Interval * 10);
			spinButton.SetDigits(GetDigits(stepper.Interval));
		}

		public static void MapValue(IViewHandler handler, IStepper stepper)
		{
			if (handler.PlatformView is Gtk.SpinButton spinButton && spinButton.GetValue() != stepper.Value)
				spinButton.SetValue(stepper.Value);
		}

		static void UpdateRange(IViewHandler handler, IStepper stepper)
		{
			if (handler.PlatformView is not Gtk.SpinButton spinButton)
				return;

			spinButton.SetRange(stepper.Minimum, System.Math.Max(stepper.Minimum, stepper.Maximum));
			spinButton.SetValue(stepper.Value);
		}

		static uint GetDigits(double interval)
		{
			uint digits = 0;
			while (digits < 6 && System.Math.Abs(interval - System.Math.Round(interval)) > 1e-9)
			{
				interval *= 10;
				digits++;
			}
			return digits;
		}
	}
}
