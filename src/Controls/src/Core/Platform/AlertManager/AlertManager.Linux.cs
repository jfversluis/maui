using System;
using Microsoft.Maui.Controls.Internals;

namespace Microsoft.Maui.Controls.Platform
{
	internal partial class AlertManager
	{
		private partial IAlertManagerSubscription CreateSubscription(IMauiContext mauiContext)
		{
			var platformWindow = mauiContext.GetPlatformWindow();

			return new AlertRequestHelper(Window, platformWindow);
		}

		internal sealed partial class AlertRequestHelper
		{
			internal AlertRequestHelper(Window virtualView, Gtk.Window platformView)
			{
				VirtualView = virtualView;
				PlatformView = platformView;
			}

			public Window VirtualView { get; }

			public Gtk.Window PlatformView { get; }

			// TODO: Remove this obsolete method in a future release.
			public partial void OnPageBusy(Page sender, bool enabled)
			{
			}

			public partial void OnAlertRequested(Page sender, AlertArguments arguments)
			{
				if (!PageIsInThisWindow(sender))
					return;

				var (dialog, content) = CreateDialog(arguments.Title ?? string.Empty, arguments.Message);
				var completion = new DialogCompletion<bool>(dialog, arguments.SetResult, false);

				var buttons = CreateButtonRow();
				if (!string.IsNullOrEmpty(arguments.Cancel))
					buttons.Append(CreateButton(arguments.Cancel, () => completion.Complete(false)));
				if (!string.IsNullOrEmpty(arguments.Accept))
					buttons.Append(CreateButton(arguments.Accept, () => completion.Complete(true), "suggested-action"));
				if (string.IsNullOrEmpty(arguments.Accept) && string.IsNullOrEmpty(arguments.Cancel))
					buttons.Append(CreateButton("OK", () => completion.Complete(false)));

				content.Append(buttons);
				dialog.Present();
			}

			public partial void OnActionSheetRequested(Page sender, ActionSheetArguments arguments)
			{
				if (!PageIsInThisWindow(sender))
					return;

				var (dialog, content) = CreateDialog(arguments.Title ?? string.Empty, null);
				var completion = new DialogCompletion<string>(dialog, arguments.SetResult, arguments.Cancel!);

				if (arguments.Buttons is not null)
				{
					foreach (var text in arguments.Buttons)
					{
						if (text is not null)
							content.Append(CreateButton(text, () => completion.Complete(text)));
					}
				}

				if (!string.IsNullOrEmpty(arguments.Destruction))
					content.Append(CreateButton(arguments.Destruction, () => completion.Complete(arguments.Destruction), "destructive-action"));
				if (!string.IsNullOrEmpty(arguments.Cancel))
					content.Append(CreateButton(arguments.Cancel, () => completion.Complete(arguments.Cancel)));

				dialog.Present();
			}

			public partial void OnPromptRequested(Page sender, PromptArguments arguments)
			{
				if (!PageIsInThisWindow(sender))
					return;

				var (dialog, content) = CreateDialog(arguments.Title ?? string.Empty, arguments.Message);
				var completion = new DialogCompletion<string>(dialog, arguments.SetResult, null!);

				var entry = Gtk.Entry.New();
				if (!string.IsNullOrEmpty(arguments.Placeholder))
					entry.SetPlaceholderText(arguments.Placeholder);
				if (arguments.MaxLength >= 0)
					entry.SetMaxLength(arguments.MaxLength);
				if (!string.IsNullOrEmpty(arguments.InitialValue))
					entry.GetBuffer().SetText(arguments.InitialValue, -1);
				entry.InputPurpose = arguments.Keyboard.ToInputPurpose();
				content.Append(entry);

				var buttons = CreateButtonRow();
				buttons.Append(CreateButton(arguments.Cancel ?? "Cancel", () => completion.Complete(null!)));
				buttons.Append(CreateButton(arguments.Accept ?? "OK", () => completion.Complete(entry.GetBuffer().GetText()), "suggested-action"));
				entry.OnActivate += (_, _) => completion.Complete(entry.GetBuffer().GetText());
				content.Append(buttons);

				dialog.Present();
				entry.GrabFocus();
			}

			(Gtk.Window Dialog, Gtk.Box Content) CreateDialog(string title, string? message)
			{
				var dialog = Gtk.Window.New();
				dialog.SetTitle(title);
				dialog.SetModal(true);
				dialog.SetTransientFor(PlatformView);
				dialog.SetDestroyWithParent(true);
				dialog.SetResizable(false);
				dialog.SetDefaultSize(400, -1);
				dialog.AddCssClass("dialog");

				// Like native GTK dialogs, Escape dismisses with the cancel result.
				var keyController = Gtk.EventControllerKey.New();
				// Capture phase, so a focused prompt entry doesn't consume the key first.
				keyController.SetPropagationPhase(Gtk.PropagationPhase.Capture);
				keyController.OnKeyPressed += (_, args) =>
				{
					if (args.Keyval != Gdk.Constants.KEY_Escape)
						return false;

					dialog.Close();
					return true;
				};
				dialog.AddController(keyController);

				var content = Gtk.Box.New(Gtk.Orientation.Vertical, 12);
				content.SetMarginTop(20);
				content.SetMarginBottom(20);
				content.SetMarginStart(20);
				content.SetMarginEnd(20);

				if (!string.IsNullOrEmpty(message))
				{
					var label = Gtk.Label.New(message);
					label.SetWrap(true);
					label.SetXalign(0);
					content.Append(label);
				}

				dialog.SetChild(content);
				return (dialog, content);
			}

			static Gtk.Box CreateButtonRow()
			{
				var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
				row.SetHalign(Gtk.Align.End);
				return row;
			}

			static Gtk.Button CreateButton(string text, Action onClicked, string? cssClass = null)
			{
				var button = Gtk.Button.NewWithLabel(text);
				if (cssClass is not null)
					button.AddCssClass(cssClass);
				button.OnClicked += (_, _) => onClicked();
				return button;
			}

			bool PageIsInThisWindow(Page page) =>
				page?.Window == VirtualView;

			sealed class DialogCompletion<T>
			{
				readonly Gtk.Window _dialog;
				readonly Action<T> _setResult;
				bool _completed;

				public DialogCompletion(Gtk.Window dialog, Action<T> setResult, T dismissResult)
				{
					_dialog = dialog;
					_setResult = setResult;
					dialog.OnCloseRequest += (_, _) =>
					{
						Complete(dismissResult, close: false);
						return false;
					};
				}

				public void Complete(T result) => Complete(result, close: true);

				void Complete(T result, bool close)
				{
					if (_completed)
						return;

					_completed = true;
					_setResult(result);
					if (close)
						_dialog.Close();
				}
			}
		}
	}
}
