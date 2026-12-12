using System.Runtime.InteropServices;

namespace Microsoft.Maui.Platforms.Linux.Gtk4.Platform;

// GirCore's subclass generator currently emits class-wide unsafe contexts.
// Register explicitly until it supports the updated C# memory-safety rules.
public partial class GtkLayoutPanel : Gtk.Fixed, GObject.GTypeProvider
{
	// SAFETY: Both callbacks are static unmanaged entry points with GTK's ABI.
	// GObject keeps the registered type and its callbacks for the process lifetime.
	static readonly GObject.Type s_type = unsafe (
		GObject.Internal.SubclassRegistrar.Register<GtkLayoutPanel, Gtk.Fixed>(&ClassInit, null, null));

	/// <summary>Returns the registered native widget type.</summary>
	public static new GObject.Type GetGType() => s_type;

	/// <summary>Creates a layout panel with the specified native construction properties.</summary>
	public static new GtkLayoutPanel NewWithProperties(GObject.ConstructArgument[] constructArguments)
	{
		var instance = GObject.Internal.Object.NewWithProperties(s_type, constructArguments);
		if (!GObject.Internal.InstanceCache.TryGetObject(instance, out var wrapper))
			throw new InvalidOperationException("GTK did not construct a layout panel wrapper.");

		GObject.Internal.Object.RefSink(instance);
		GObject.Internal.Object.Unref(instance);
		return (GtkLayoutPanel)wrapper;
	}

	/// <summary>Initializes a wrapper for a native layout panel.</summary>
	protected internal GtkLayoutPanel(Gtk.Internal.FixedHandle handle) : base(handle) => Initialize();

	[UnmanagedCallersOnly]
	static void ClassInit(nint nativeClass, nint classData)
	{
		// SAFETY: GObject supplies writable class storage with an ObjectClass prefix.
		unsafe { ((GObject.Internal.ObjectClassUnmanaged*)nativeClass)->Constructed = &Constructed; }
	}

	[UnmanagedCallersOnly]
	static void Constructed(nint instance)
	{
		if (!GObject.Internal.InstanceCache.TryGetObject(instance, out _))
		{
			var wrapper = new GtkLayoutPanel(new Gtk.Internal.FixedHandle(instance));
			GObject.Internal.InstanceCache.AddToggleRef(wrapper);
		}

		var parent = GObject.Internal.TypeClass.Peek(GObject.Internal.Functions.TypeParent(s_type));
		// SAFETY: The parent class is permanently registered and GObject supplied
		// a live instance. Chain to its constructed vfunc exactly once.
		unsafe { ((GObject.Internal.ObjectClassUnmanaged*)parent.DangerousGetHandle())->Constructed(instance); }
	}
}
