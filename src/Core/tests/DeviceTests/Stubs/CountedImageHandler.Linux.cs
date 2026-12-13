using System.Collections.Generic;

namespace Microsoft.Maui.DeviceTests.Stubs
{
	public partial class CountedImageHandler
	{
		protected override Gtk.Picture CreatePlatformView()
		{
			var picture = base.CreatePlatformView();
			picture.OnNotify += (sender, args) =>
			{
				if (args.Pspec.GetName() == "paintable")
					Log(picture.GetPaintable(), "Paintable");
			};
			return picture;
		}

		public List<(string Member, object Value)> ImageEvents { get; } = new List<(string, object)>();

		void Log(object value, string member)
		{
			ImageEvents.Add((member, value));
		}
	}
}
