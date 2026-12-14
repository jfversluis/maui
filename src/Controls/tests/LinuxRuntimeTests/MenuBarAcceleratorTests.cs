using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class MenuBarAcceleratorTests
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
		Assert.Equal("<Shift><Control>f", shortcut.GetTrigger()!.ToString());
		Assert.True(shortcut.GetAction()!.Activate(Gtk.ShortcutActionFlags.Exclusive, platformMenuBar, null));
		Assert.Equal(1, clicks);

		// Adding an accelerator at runtime goes through the mapper and rebuilds model and shortcuts.
		plain.KeyboardAccelerators.Add(new KeyboardAccelerator { Modifiers = KeyboardAcceleratorModifiers.Alt, Key = "F2" });
		Assert.Equal("<Alt>F2", AccelAt(SubmenuAt(model, 0), 1));
		Assert.Equal(2, Shortcuts(platformMenuBar).Count);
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
			if (controllers.GetObject(i) is not Gtk.ShortcutController controller)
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
