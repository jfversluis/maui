using System.Collections.Generic;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.DeviceTests.Stubs
{
	public class CustomImageCacheStub
	{
		readonly Dictionary<Color, (Gdk.Texture Texture, int Count)> _cache = new();

		public IReadOnlyDictionary<Color, (Gdk.Texture Texture, int Count)> Cache => _cache;

		public Gdk.Texture Get(Color color)
		{
			if (_cache.TryGetValue(color, out var cacheItem))
			{
				_cache[color] = (cacheItem.Texture, cacheItem.Count + 1);
				return cacheItem.Texture;
			}

			var texture = BaseImageSourceServiceTests.CreateTexture(100, 100, color);
			_cache[color] = (texture, 1);
			return texture;
		}

		public void Return(Color color)
		{
			if (_cache.TryGetValue(color, out var cacheItem))
			{
				if (cacheItem.Count == 1)
					_cache.Remove(color);
				else
					_cache[color] = (cacheItem.Texture, cacheItem.Count - 1);
			}
		}
	}
}
