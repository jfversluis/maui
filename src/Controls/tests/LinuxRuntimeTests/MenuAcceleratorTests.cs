using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class MenuAcceleratorTests
{
	[GtkRuntimeFact]
	public void KeyboardAccelerators_AreShownInTheMenuModelAndActivateTheItem()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);

		var clicks = 0;
		var item = new MenuFlyoutItem { Text = "Custom File" };
		item.Clicked += (_, _) => clicks++;
		item.KeyboardAccelerators.Add(new KeyboardAccelerator { Modifiers = KeyboardAcceleratorModifiers.Ctrl | KeyboardAcceleratorModifiers.Shift, Key = "F" });
		var plain = new MenuFlyoutItem { Text = "Plain" };
		var macOnly = new MenuFlyoutItem { Text = "Mac only" };
		macOnly.KeyboardAccelerators.Add(new KeyboardAccelerator { Modifiers = KeyboardAcceleratorModifiers.Cmd, Key = "1" });
		var file = new MenuBarItem { Text = "File" };
		file.Add(item);
		file.Add(plain);
		file.Add(macOnly);
		var menuBar = new MenuBar { file };

		var platformMenuBar = (Gtk.PopoverMenuBar)menuBar.ToPlatform(context);
		var model = (Gio.MenuModel)platformMenuBar.GetMenuModel()!;
		var fileMenu = SubmenuAt(model, 0);

		Assert.Equal("<Control><Shift>f", AccelAt(fileMenu, 0));
		Assert.Null(AccelAt(fileMenu, 1));
		Assert.Null(AccelAt(fileMenu, 2));

		var shortcut = Assert.Single(Shortcuts(platformMenuBar));
		Assert.NotNull(shortcut.GetTrigger());
		Assert.True(shortcut.GetAction()!.Activate(Gtk.ShortcutActionFlags.Exclusive, platformMenuBar, null));
		Assert.Equal(1, clicks);

		// Adding an accelerator at runtime goes through the mapper and rebuilds model and shortcuts.
		plain.KeyboardAccelerators.Add(new KeyboardAccelerator { Modifiers = KeyboardAcceleratorModifiers.Alt, Key = "F2" });
		Assert.Equal("<Alt>F2", AccelAt(SubmenuAt(model, 0), 1));
		Assert.Equal(2, Shortcuts(platformMenuBar).Count);
	}

	[GtkRuntimeFact]
	public void ContextFlyoutAccelerators_WorkWhileTheMenuIsClosed()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);

		var clicks = 0;
		var item = new MenuFlyoutItem { Text = "Increment" };
		item.Clicked += (_, _) => clicks++;
		item.KeyboardAccelerators.Add(new KeyboardAccelerator { Modifiers = KeyboardAcceleratorModifiers.Shift, Key = "B" });
		var disabled = new MenuFlyoutItem { Text = "Disabled", IsEnabled = false };
		disabled.Clicked += (_, _) => clicks += 100;
		disabled.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = "C" });
		var flyout = new MenuFlyout { item, disabled };
		var button = new Button { Text = "Owner" };
		FlyoutBase.SetContextFlyout(button, flyout);

		var widget = (Gtk.Widget)button.ToPlatform(context);
		var shortcuts = Shortcuts(widget);

		Assert.Equal(2, shortcuts.Count);
		Assert.True(shortcuts[0].GetAction()!.Activate(Gtk.ShortcutActionFlags.Exclusive, widget, null));
		Assert.False(shortcuts[1].GetAction()!.Activate(Gtk.ShortcutActionFlags.Exclusive, widget, null));
		Assert.Equal(1, clicks);

		FlyoutBase.SetContextFlyout(button, null);
		Assert.Empty(Shortcuts(widget));
	}

	[GtkRuntimeFact]
	public void ContextFlyouts_TakeSecondaryClicksBeforeBuiltInMenusAndYieldToNestedFlyouts()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		using var app = MauiApp.CreateBuilder().UseMauiApp<Application>().Build();
		var context = new MauiContext(app.Services);

		var entry = new Entry();
		FlyoutBase.SetContextFlyout(entry, new MenuFlyout { new MenuFlyoutItem { Text = "Entry item" } });
		var button = new Button { Text = "Inner" };
		var innerFlyout = new MenuFlyout { new MenuFlyoutItem { Text = "Button item" } };
		FlyoutBase.SetContextFlyout(button, innerFlyout);
		var label = new Label { Text = "No flyout" };
		var layout = new VerticalStackLayout { entry, button, label };
		FlyoutBase.SetContextFlyout(layout, new MenuFlyout { new MenuFlyoutItem { Text = "Layout item" } });

		var layoutWidget = (Gtk.Widget)layout.ToPlatform(context);
		var entryWidget = (Gtk.Widget)entry.Handler!.PlatformView!;
		var buttonWidget = (Gtk.Widget)button.Handler!.PlatformView!;
		var labelWidget = (Gtk.Widget)label.Handler!.PlatformView!;

		// GtkText and WebKit claim secondary clicks in their own handlers; the flyout must see them first.
		var gesture = Assert.Single(SecondaryClickGestures(entryWidget));
		Assert.Equal(Gtk.PropagationPhase.Capture, gesture.GetPropagationPhase());

		var outer = ContextFlyoutController.Get(layoutWidget)!;
		Assert.True(outer.HasNestedFlyout(entryWidget.GetFirstChild() ?? entryWidget));
		Assert.True(outer.HasNestedFlyout(buttonWidget));
		Assert.False(outer.HasNestedFlyout(labelWidget));
		Assert.False(outer.HasNestedFlyout(layoutWidget));

		innerFlyout.Clear();
		Assert.False(outer.HasNestedFlyout(buttonWidget));
	}

	static List<Gtk.GestureClick> SecondaryClickGestures(Gtk.Widget widget)
	{
		var result = new List<Gtk.GestureClick>();
		var controllers = widget.ObserveControllers();
		for (uint i = 0; i < controllers.GetNItems(); i++)
		{
			if (controllers.GetObject(i) is Gtk.GestureClick click && click.GetButton() == 3)
				result.Add(click);
		}

		return result;
	}

	static Gio.MenuModel SubmenuAt(Gio.MenuModel model, int index) =>
		model.GetItemLink(index, "submenu")!;

	static string? AccelAt(Gio.MenuModel menu, int index)
	{
		// Items are grouped into sections; flatten them.
		var flat = new List<(Gio.MenuModel Menu, int Index)>();
		for (var s = 0; s < menu.GetNItems(); s++)
		{
			if (menu.GetItemLink(s, "section") is { } section)
			{
				for (var i = 0; i < section.GetNItems(); i++)
					flat.Add((section, i));
			}
			else
			{
				flat.Add((menu, s));
			}
		}

		var (owner, position) = flat[index];
		return owner.GetItemAttributeValue(position, "accel", GLib.VariantType.String)?.GetString(out _);
	}

	static List<Gtk.Shortcut> Shortcuts(Gtk.Widget widget)
	{
		var result = new List<Gtk.Shortcut>();
		var controllers = widget.ObserveControllers();
		for (uint i = 0; i < controllers.GetNItems(); i++)
		{
			if (controllers.GetObject(i) is not Gtk.ShortcutController controller || controller.GetScope() != Gtk.ShortcutScope.Global)
				continue;

			for (uint j = 0; j < controller.GetNItems(); j++)
			{
				if (controller.GetObject(j) is Gtk.Shortcut shortcut)
					result.Add(shortcut);
			}
		}

		return result;
	}
}
