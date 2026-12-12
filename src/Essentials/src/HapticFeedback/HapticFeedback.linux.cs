namespace Microsoft.Maui.Devices
{
	partial class HapticFeedbackImplementation : IHapticFeedback
	{
		public bool IsSupported => false;

		public void Perform(HapticFeedbackType type)
		{
		}
	}
}
