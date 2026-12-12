using System;

namespace Microsoft.Maui.LifecycleEvents
{
	/// <summary>Adds Linux (GTK 4) lifecycle event configuration to a lifecycle builder.</summary>
	public static class LinuxLifecycleExtensions
	{
		public static ILifecycleBuilder AddLinux(this ILifecycleBuilder builder, Action<ILinuxLifecycleBuilder> configureDelegate)
		{
			var linux = new LifecycleBuilder(builder);

			configureDelegate?.Invoke(linux);

			return builder;
		}

		class LifecycleBuilder : ILinuxLifecycleBuilder
		{
			readonly ILifecycleBuilder _builder;

			public LifecycleBuilder(ILifecycleBuilder builder)
			{
				_builder = builder;
			}

			public void AddEvent<TDelegate>(string eventName, TDelegate action)
				where TDelegate : Delegate
			{
				_builder.AddEvent(eventName, action);
			}
		}
	}
}
