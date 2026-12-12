using System;
using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Handlers
{
	// The navigation bar (title, back button and toolbar items) is provided by the window
	// toolbar (ToolbarHandler) like on Windows; this handler only hosts the page stack.
	public partial class NavigationViewHandler : ViewHandler<IStackNavigationView, Gtk.Box>
	{
		const uint TransitionDuration = 250;

		Gtk.Stack? _stack;
		IReadOnlyList<IView> _currentStack = Array.Empty<IView>();

		protected override Gtk.Box CreatePlatformView()
		{
			var container = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
			container.SetHexpand(true);
			container.SetVexpand(true);

			_stack = Gtk.Stack.New();
			_stack.SetHexpand(true);
			_stack.SetVexpand(true);
			_stack.SetHhomogeneous(false);
			_stack.SetVhomogeneous(false);
			_stack.SetTransitionDuration(TransitionDuration);
			container.Append(_stack);

			return container;
		}

		protected override void DisconnectHandler(Gtk.Box platformView)
		{
			_currentStack = Array.Empty<IView>();
			base.DisconnectHandler(platformView);
		}

		public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
		{
			if (CurrentPage is IView page)
				return page.Measure(widthConstraint, heightConstraint);

			return base.GetDesiredSize(widthConstraint, heightConstraint);
		}

		public override void PlatformArrange(Rect rect)
		{
			base.PlatformArrange(rect);

			// Only reached when this view is arranged by a parent layout panel; the pages then
			// cannot drive their own root layout, so arrange the visible page here.
			if (CurrentPage is IView page)
			{
				page.Measure(rect.Width, rect.Height);
				page.Arrange(new Rect(0, 0, rect.Width, rect.Height));
			}
		}

		IView? CurrentPage => _currentStack.Count > 0 ? _currentStack[_currentStack.Count - 1] : null;

		public static void RequestNavigation(INavigationViewHandler arg1, IStackNavigation arg2, object? arg3)
		{
			if (arg1 is NavigationViewHandler platformHandler && arg3 is NavigationRequest request)
				platformHandler.NavigateTo(request);
			else
				throw new InvalidOperationException("Args must be NavigationRequest");
		}

		void NavigateTo(NavigationRequest request)
		{
			var mauiContext = MauiContext ?? throw new InvalidOperationException("MauiContext cannot be null");
			var stack = _stack ?? throw new InvalidOperationException("The navigation stack has not been created");
			var newStack = request.NavigationStack;
			var previousTop = CurrentPage;

			var kept = new HashSet<Gtk.Widget>();
			Gtk.Widget? top = null;
			foreach (var page in newStack)
			{
				var widget = (Gtk.Widget)page.ToPlatform(mauiContext);
				kept.Add(widget);

				if (widget.GetParent() != stack)
				{
					widget.Unparent();
					widget.SetHexpand(true);
					widget.SetVexpand(true);
					stack.AddChild(widget);
				}

				top = widget;
			}

			var isPop = previousTop is not null && !Contains(newStack, previousTop);
			stack.SetTransitionType(!request.Animated || previousTop is null
				? Gtk.StackTransitionType.None
				: isPop ? Gtk.StackTransitionType.SlideRight : Gtk.StackTransitionType.SlideLeft);

			if (top is not null)
				stack.SetVisibleChild(top);

			var removed = new List<Gtk.Widget>();
			for (var child = stack.GetFirstChild(); child is not null; child = child.GetNextSibling())
			{
				if (!kept.Contains(child))
					removed.Add(child);
			}

			_currentStack = newStack;

			if (removed.Count > 0)
			{
				if (stack.GetTransitionType() == Gtk.StackTransitionType.None)
				{
					RemovePages(stack, removed);
				}
				else
				{
					// Keep popped pages until the slide-out transition has finished.
					GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, TransitionDuration + 50, () =>
					{
						RemovePages(stack, removed);
						return false;
					});
				}
			}

			VirtualView.NavigationFinished(newStack);
		}

		void RemovePages(Gtk.Stack stack, List<Gtk.Widget> pages)
		{
			foreach (var widget in pages)
			{
				if (widget.GetParent() != stack || IsInCurrentStack(widget))
					continue;

				stack.Remove(widget);
			}
		}

		bool IsInCurrentStack(Gtk.Widget widget)
		{
			foreach (var page in _currentStack)
			{
				if (page.Handler is IPlatformViewHandler handler && (handler.ContainerView ?? handler.PlatformView) == widget)
					return true;
			}

			return false;
		}

		static bool Contains(IReadOnlyList<IView> stack, IView view)
		{
			foreach (var page in stack)
			{
				if (page == view)
					return true;
			}

			return false;
		}
	}
}
