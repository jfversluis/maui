using System;

namespace Microsoft.Maui.Devices
{
	partial class VibrationImplementation : IVibration
	{
		public bool IsSupported => false;

		void PlatformVibrate()
		{
		}

		void PlatformVibrate(TimeSpan duration)
		{
		}

		void PlatformCancel()
		{
		}
	}
}
