namespace Microsoft.Maui.Animations
{
	/// <inheritdoc/>
	public class PlatformTicker : Ticker
	{
		uint _sourceId;

		/// <inheritdoc/>
		public override bool IsRunning => _sourceId != 0;

		/// <inheritdoc/>
		public override void Start()
		{
			if (_sourceId != 0)
				return;

			var interval = MaxFps > 0 ? (uint)(1000 / MaxFps) : 16u;
			_sourceId = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, interval, OnTick);
		}

		/// <inheritdoc/>
		public override void Stop()
		{
			if (_sourceId == 0)
				return;

			GLib.Functions.SourceRemove(_sourceId);
			_sourceId = 0;
		}

		bool OnTick()
		{
			if (_sourceId == 0)
				return false;

			Fire?.Invoke();
			return _sourceId != 0;
		}
	}
}
