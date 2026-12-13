using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests
{
	public partial class StepperHandlerTests
	{
		Gtk.SpinButton GetNativeStepper(StepperHandler stepperHandler) =>
			stepperHandler.PlatformView;

		double GetPlatformValue(StepperHandler stepperHandler) =>
			GetNativeStepper(stepperHandler).GetValue();

		double GetNativeMaximum(StepperHandler stepperHandler)
		{
			GetNativeStepper(stepperHandler).GetRange(out _, out var max);
			return max;
		}

		double GetNativeMinimum(StepperHandler stepperHandler)
		{
			GetNativeStepper(stepperHandler).GetRange(out var min, out _);
			return min;
		}
	}
}
