using System;
using System.Runtime.InteropServices;

namespace Microsoft.Maui.Platform;

internal partial class WindowRootViewContainer : Gtk.Box, GObject.GTypeProvider
{
	// SAFETY: The static entry points match GObject's class initialization ABI
	// and remain valid for the registered type's process lifetime.
	static readonly GObject.Type s_type = unsafe (
		GObject.Internal.SubclassRegistrar.Register<WindowRootViewContainer, Gtk.Box>(&ClassInit, null, null));

	/// <summary>Returns the registered native widget type.</summary>
	public static new GObject.Type GetGType() => s_type;

	/// <summary>Creates a root container with the specified native construction properties.</summary>
	public static new WindowRootViewContainer NewWithProperties(GObject.ConstructArgument[] constructArguments)
	{
		var instance = GObject.Internal.Object.NewWithProperties(s_type, constructArguments);
		if (!GObject.Internal.InstanceCache.TryGetObject(instance, out var wrapper))
			throw new InvalidOperationException("GTK did not construct a root container wrapper.");

		GObject.Internal.Object.RefSink(instance);
		GObject.Internal.Object.Unref(instance);
		return (WindowRootViewContainer)wrapper;
	}

	/// <summary>Initializes a wrapper for a native root container.</summary>
	protected internal WindowRootViewContainer(Gtk.Internal.BoxHandle handle) : base(handle) => Initialize();

	[UnmanagedCallersOnly]
	static void ClassInit(nint nativeClass, nint classData)
	{
		// SAFETY: GObject supplies writable class storage with an ObjectClass prefix.
		unsafe
		{
			((GObject.Internal.ObjectClassUnmanaged*)nativeClass)->Constructed = &Constructed;
		}
	}

	[UnmanagedCallersOnly]
	static void Constructed(nint instance)
	{
		if (!GObject.Internal.InstanceCache.TryGetObject(instance, out _))
		{
			var wrapper = new WindowRootViewContainer(new Gtk.Internal.BoxHandle(instance));
			GObject.Internal.InstanceCache.AddToggleRef(wrapper);
		}

		var parent = GObject.Internal.TypeClass.Peek(GObject.Internal.Functions.TypeParent(s_type));
		// SAFETY: The permanently registered parent owns a constructed vfunc;
		// invoke it once with the live instance provided by GObject.
		unsafe
		{
			((GObject.Internal.ObjectClassUnmanaged*)parent.DangerousGetHandle())->Constructed(instance);
		}
	}
}
