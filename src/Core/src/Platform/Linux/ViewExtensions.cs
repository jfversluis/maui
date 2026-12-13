using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform
{
	public static partial class ViewExtensions
	{
		public static void UpdateIsEnabled(this Gtk.Widget platformView, IView view) =>
			platformView.SetSensitive(view.IsEnabled);

		public static void Focus(this Gtk.Widget platformView, FocusRequest request)
		{
			bool result;
			try
			{
				result = platformView.GrabFocus();
			}
			catch (Exception)
			{
				result = false;
			}
			request.TrySetResult(result);
		}

		public static void Unfocus(this Gtk.Widget platformView, IView view)
		{
			if (platformView.GetRoot() is Gtk.Window window && window.GetFocus() is Gtk.Widget focused &&
				(focused == platformView || focused.IsAncestor(platformView)))
			{
				window.SetFocus(null);
			}
		}

		// GTK has no "hidden but laid out" state: an invisible widget gets no allocation, so
		// Hidden keeps the widget visible and transparent, as on Windows.
		public static void UpdateVisibility(this Gtk.Widget platformView, IView view)
		{
			platformView.SetVisible(view.Visibility != Visibility.Collapsed);
			platformView.UpdateOpacity(view);
		}

		public static Task UpdateBackgroundImageSourceAsync(this Gtk.Widget platformView, IImageSource? imageSource, IImageSourceServiceProvider? provider)
			=> Task.CompletedTask;

		public static void UpdateBackground(this Gtk.Widget platformView, IView view) =>
			platformView.UpdateCss(view.Background.ToCssBackground(), nameof(IView.Background));

		public static void UpdateClipsToBounds(this Gtk.Widget platformView, IView view)
		{
			if (view is ILayout layout)
				platformView.SetOverflow(layout.ClipsToBounds ? Gtk.Overflow.Hidden : Gtk.Overflow.Visible);
		}

		public static void UpdateAutomationId(this Gtk.Widget platformView, IView view)
		{
			if (!string.IsNullOrEmpty(view.AutomationId))
				platformView.SetName(view.AutomationId);
		}

		public static void UpdateClip(this Gtk.Widget platformView, IView view)
		{
			var clip = view.Clip;
			if (clip is null)
			{
				platformView.SetOverflow(Gtk.Overflow.Visible);
				platformView.UpdateCss(null, nameof(IView.Clip));
				return;
			}

			// GTK CSS can only clip to a (rounded) rectangle, so derive the corner radius
			// from the geometry: an ellipse is four curves, a rounded rectangle four
			// curves joined by lines. Other geometries clip to the view bounds.
			platformView.SetOverflow(Gtk.Overflow.Hidden);
			var bounds = new Rect(0, 0, Math.Max(1, view.Frame.Width), Math.Max(1, view.Frame.Height));
			var path = clip.PathForBounds(bounds);
			int curves = 0, lines = 0;
			foreach (var operation in path.SegmentTypes)
			{
				if (operation == PathOperation.Cubic || operation == PathOperation.Quad || operation == PathOperation.Arc)
					curves++;
				else if (operation == PathOperation.Line)
					lines++;
			}

			string css;
			if (curves > 0 && lines == 0)
				css = "border-radius: 50%;";
			else if (curves > 0)
				css = $"border-radius: {WidgetCssExtensions.CssPx(Math.Max(0, path.FirstPoint.X - path.Bounds.X))};";
			else
				css = "border-radius: 0;";

			platformView.UpdateCss(css, nameof(IView.Clip));
		}

		public static void UpdateShadow(this Gtk.Widget platformView, IView view) =>
			platformView.UpdateCss(view.Shadow.ToCssShadow(), nameof(IView.Shadow));

		public static void UpdateBorder(this Gtk.Widget platformView, IView view) { }

		public static void UpdateOpacity(this Gtk.Widget platformView, IView view) =>
			platformView.UpdateOpacity(view.Visibility == Visibility.Hidden ? 0 : view.Opacity);

		internal static void UpdateOpacity(this Gtk.Widget platformView, double opacity) =>
			LayoutPanel.SetOpacity(platformView, opacity);

		public static void UpdateSemantics(this Gtk.Widget platformView, IView view)
		{
			var semantics = view.Semantics;
			if (semantics is null)
			{
				platformView.SetAccessibleText(Gtk.AccessibleProperty.Description, null);
				if (GtkRuntime.SupportsAccessibleHelpText)
					platformView.SetAccessibleText(Gtk.AccessibleProperty.HelpText, null);
				platformView.SetHeading(false);
				return;
			}

			if (GtkRuntime.SupportsAccessibleHelpText)
			{
				platformView.SetAccessibleText(Gtk.AccessibleProperty.Description, semantics.Description);
				platformView.SetAccessibleText(Gtk.AccessibleProperty.HelpText, semantics.Hint);
			}
			else
			{
				// GtkAccessibleProperty.HelpText was added in GTK 4.16. Keep the hint on
				// older runtimes without passing an unknown enum value to GTK.
				var description = string.Join(" — ",
					new[] { semantics.Description, semantics.Hint }.Where(value => !string.IsNullOrWhiteSpace(value)));
				platformView.SetAccessibleText(Gtk.AccessibleProperty.Description, description);
			}
			platformView.SetHeading(semantics.HeadingLevel != SemanticHeadingLevel.None);
		}

		public static void UpdateFlowDirection(this Gtk.Widget platformView, IView view)
		{
			platformView.SetDirection(view.FlowDirection switch
			{
				FlowDirection.RightToLeft => Gtk.TextDirection.Rtl,
				FlowDirection.LeftToRight => Gtk.TextDirection.Ltr,
				_ => Gtk.TextDirection.None,
			});
		}

		public static void UpdateTranslationX(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateTranslationY(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateScale(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateRotation(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateRotationX(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateRotationY(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateAnchorX(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		public static void UpdateAnchorY(this Gtk.Widget platformView, IView view) => platformView.UpdateTransformation(view);

		internal static void UpdateTransformation(this Gtk.Widget platformView, IView view)
		{
			if (platformView.GetParent() is LayoutPanel panel)
				panel.UpdateChildTransform(platformView, view);
		}

		public static void InvalidateMeasure(this Gtk.Widget platformView, IView view) =>
			LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateWidth(this Gtk.Widget platformView, IView view) => LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateHeight(this Gtk.Widget platformView, IView view) => LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateMinimumHeight(this Gtk.Widget platformView, IView view) => LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateMaximumHeight(this Gtk.Widget platformView, IView view) => LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateMinimumWidth(this Gtk.Widget platformView, IView view) => LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateMaximumWidth(this Gtk.Widget platformView, IView view) => LayoutPanel.InvalidateLayout(platformView);

		public static void UpdateToolTip(this Gtk.Widget platformView, ToolTip? tooltip)
		{
			var text = tooltip?.Content?.ToString();
			platformView.SetTooltipText(string.IsNullOrEmpty(text) ? null : text);
		}

		internal static Rect GetPlatformViewBounds(this IView view) =>
			view.ToPlatform() is Gtk.Widget widget ? widget.GetPlatformViewBounds() : view.Frame;

		internal static Rect GetPlatformViewBounds(this Gtk.Widget platformView)
		{
			if (platformView.GetRoot() is Gtk.Widget root && platformView.ComputeBounds(root, out var bounds))
				return new Rect(bounds.GetX(), bounds.GetY(), bounds.GetWidth(), bounds.GetHeight());

			return new Rect(0, 0, platformView.GetWidth(), platformView.GetHeight());
		}

		internal static Matrix4x4 GetViewTransform(this IView view) => Matrix4x4.Identity;

		// Used by MAUI XAML Hot Reload.
		// Consult XET if updating!
		internal static Rect GetBoundingBox(this IView view) => view.GetPlatformViewBounds();

		internal static Gtk.Widget? GetParent(this Gtk.Widget? view) => view?.GetParent();

		internal static IWindow? GetHostedWindow(this IView? view) =>
			(view?.Handler?.PlatformView as Gtk.Widget).GetHostedWindow();

		internal static IWindow? GetHostedWindow(this Gtk.Widget? view) =>
			view?.GetRoot() is Gtk.Window window ? window.GetWindow() : null;

		public static void UpdateInputTransparent(this Gtk.Widget nativeView, IViewHandler handler, IView view) =>
			nativeView.SetCanTarget(!view.InputTransparent);

		internal static bool IsLoaded(this Gtk.Widget? platformView) =>
			platformView?.GetRealized() == true;

		internal static IDisposable OnLoaded(this Gtk.Widget platformView, Action action)
		{
			if (platformView.IsLoaded())
			{
				action();
				return new ActionDisposable(() => { });
			}

			ActionDisposable? disposable = null;
			void OnRealize(Gtk.Widget sender, EventArgs args)
			{
				disposable?.Dispose();
				action();
			}

			platformView.OnRealize += OnRealize;
			disposable = new ActionDisposable(() => platformView.OnRealize -= OnRealize);
			return disposable;
		}

		internal static IDisposable OnUnloaded(this Gtk.Widget platformView, Action action)
		{
			if (!platformView.IsLoaded())
			{
				action();
				return new ActionDisposable(() => { });
			}

			ActionDisposable? disposable = null;
			void OnUnrealize(Gtk.Widget sender, EventArgs args)
			{
				disposable?.Dispose();
				action();
			}

			platformView.OnUnrealize += OnUnrealize;
			disposable = new ActionDisposable(() => platformView.OnUnrealize -= OnUnrealize);
			return disposable;
		}

		internal static T? GetChildAt<T>(this Gtk.Widget platformView, int index) where T : Gtk.Widget
		{
			var child = platformView.GetFirstChild();
			for (var i = 0; child is not null && i < index; i++)
				child = child.GetNextSibling();

			return child as T;
		}

		// GTK desktop sessions have no application-controlled on-screen keyboard; input methods
		// show their own UI when a text widget is focused.
		internal static bool HideSoftInput(this Gtk.Widget platformView) => false;

		internal static bool ShowSoftInput(this Gtk.Widget platformView) => false;

		internal static bool IsSoftInputShowing(this Gtk.Widget platformView) => false;
	}
}
