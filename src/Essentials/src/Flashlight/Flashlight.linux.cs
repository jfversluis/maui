using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Devices
{
	class FlashlightImplementation : IFlashlight
	{
		public Task<bool> IsSupportedAsync() => Task.FromResult(false);

		public Task TurnOnAsync() =>
			throw new FeatureNotSupportedException("Flashlight is not available on Linux desktop.");

		public Task TurnOffAsync() =>
			throw new FeatureNotSupportedException("Flashlight is not available on Linux desktop.");
	}
}
