using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform;

/// <summary>
/// Keeps one application-priority CSS provider per widget and lets independent
/// mappers own separate declarations on it.
/// </summary>
internal static class WidgetCssExtensions
{
	sealed class CssState
	{
		public readonly OrderedDictionary<(string Selector, string Property), string> Rules = new();
		public Gtk.CssProvider? Provider;
		public Gtk.CssProvider? DescendantProvider;
		public readonly List<WeakReference<Gtk.Widget>> Descendants = [];
	}

	static readonly ConditionalWeakTable<Gtk.Widget, CssState> s_states = new();

	/// <summary>
	/// Replaces the CSS declarations owned by <paramref name="property"/>. Null or
	/// empty CSS removes them.
	/// </summary>
	internal static void UpdateCss(this Gtk.Widget widget, string? css, [CallerMemberName] string property = "")
		=> widget.UpdateSelectorCss("*", css, property);

	/// <summary>
	/// Replaces the CSS declarations owned by <paramref name="property"/> for a descendant
	/// <paramref name="selector"/> of the widget, such as <c>* &gt; trough &gt; slider</c>.
	/// </summary>
	/// <remarks>
	/// A per-widget provider styles only its own widget, so rules for descendant nodes are
	/// also installed on the internal child widgets up to the selector's depth. Call
	/// <see cref="RefreshDescendantCss"/> after the native widget creates children lazily.
	/// </remarks>
	internal static void UpdateSelectorCss(this Gtk.Widget widget, string selector, string? css, [CallerMemberName] string property = "")
	{
		if (!s_states.TryGetValue(widget, out var state))
		{
			if (string.IsNullOrWhiteSpace(css))
				return;
			state = s_states.GetValue(widget, static _ => new CssState());
		}

		var key = (selector, property);
		// Equal-specificity declarations follow the latest mapper update.
		state.Rules.Remove(key);
		if (!string.IsNullOrWhiteSpace(css))
			state.Rules.Add(key, css);

		if (state.Rules.Count == 0)
		{
			RemoveDescendantProvider(state);
			state.DescendantProvider?.Dispose();
			if (state.Provider is not null)
			{
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but still requires them for per-widget providers.
				widget.GetStyleContext().RemoveProvider(state.Provider);
#pragma warning restore CS0618
				state.Provider.Dispose();
				state.Provider = null;
			}
			s_states.Remove(widget);
			return;
		}

		var stylesheet = GetStylesheet(state);
		if (state.Provider is null)
		{
			state.Provider = Gtk.CssProvider.New();
			state.Provider.LoadFromString(stylesheet);
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but still requires them for per-widget providers.
			widget.GetStyleContext().AddProvider(state.Provider, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
#pragma warning restore CS0618
		}
		else
		{
			state.Provider.LoadFromString(stylesheet);
		}

		ApplyDescendantRules(widget, state);
	}

	/// <summary>Reapplies descendant rules after the widget has created or replaced internal children.</summary>
	internal static void RefreshDescendantCss(this Gtk.Widget widget)
	{
		if (s_states.TryGetValue(widget, out var state))
			ApplyDescendantRules(widget, state);
	}

	static void ApplyDescendantRules(Gtk.Widget widget, CssState state)
	{
		RemoveDescendantProvider(state);

		var depth = 0;
		var rules = new List<string>();
		foreach (var rule in state.Rules)
		{
			if (rule.Key.Selector == "*")
				continue;
			rules.Add($"{rule.Key.Selector} {{ {rule.Value} }}");
			depth = Math.Max(depth, GetSelectorDepth(rule.Key.Selector));
		}

		if (rules.Count == 0)
		{
			state.DescendantProvider?.Dispose();
			state.DescendantProvider = null;
			return;
		}

		state.DescendantProvider ??= Gtk.CssProvider.New();
		state.DescendantProvider.LoadFromString(string.Join("\n", rules));
		AddDescendantProvider(widget, state, depth);
	}

	// "* > trough > slider" targets grandchildren; "header" targets direct children.
	static int GetSelectorDepth(string selector)
	{
		var parts = selector.Split('>', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
		return parts.Length > 0 && parts[0] == "*" ? parts.Length - 1 : parts.Length;
	}

	static void AddDescendantProvider(Gtk.Widget parent, CssState state, int depth)
	{
		if (depth <= 0)
			return;

		for (var child = parent.GetFirstChild(); child is not null; child = child.GetNextSibling())
		{
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but still requires them for per-widget providers.
			child.GetStyleContext().AddProvider(state.DescendantProvider!, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
#pragma warning restore CS0618
			state.Descendants.Add(new WeakReference<Gtk.Widget>(child));
			AddDescendantProvider(child, state, depth - 1);
		}
	}

	static void RemoveDescendantProvider(CssState state)
	{
		if (state.DescendantProvider is not null)
		{
			foreach (var reference in state.Descendants)
			{
				if (reference.TryGetTarget(out var child))
				{
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but still requires them for per-widget providers.
					child.GetStyleContext().RemoveProvider(state.DescendantProvider);
#pragma warning restore CS0618
				}
			}
		}
		state.Descendants.Clear();
	}

	internal static string GetCss(this Gtk.Widget widget) =>
		s_states.TryGetValue(widget, out var state) ? GetStylesheet(state) : string.Empty;

	static string GetStylesheet(CssState state) =>
		string.Join("\n", state.Rules.Select(rule => $"{rule.Key.Selector} {{ {rule.Value} }}"));

	internal static void ClearCss(this Gtk.Widget widget)
	{
		if (!s_states.TryGetValue(widget, out var state))
			return;

		RemoveDescendantProvider(state);
		state.DescendantProvider?.Dispose();
		if (state.Provider is not null)
		{
#pragma warning disable CS0618 // GTK 4.10 deprecated style contexts but still requires them for per-widget providers.
			widget.GetStyleContext().RemoveProvider(state.Provider);
#pragma warning restore CS0618
			state.Provider.Dispose();
		}
		s_states.Remove(widget);
	}

	// GTK CSS needs '.' decimals and an ASCII minus sign, which some cultures don't use.
	internal static string CssPx(double value) => value.ToString(CultureInfo.InvariantCulture) + "px";

	internal static string ToCssColor(this Color color) => color.ToCssColor(color.Alpha);

	internal static string ToCssColor(this Color color, double alpha) =>
		string.Create(CultureInfo.InvariantCulture,
			$"rgba({(int)(color.Red * 255)},{(int)(color.Green * 255)},{(int)(color.Blue * 255)},{Math.Clamp(alpha, 0, 1):0.###})");

	internal static string? ToCssBackground(this Paint? paint)
	{
		switch (paint)
		{
			case SolidPaint { Color: not null } solid:
				// Clear background-image too: themes such as Yaru draw buttons with
				// background-image: image(white), which overrides background-color.
				return $"background-color: {solid.Color.ToCssColor()}; background-image: none;";
			case LinearGradientPaint linear:
				return string.Create(CultureInfo.InvariantCulture,
					$"background-image: linear-gradient({GetGradientAngle(linear.StartPoint, linear.EndPoint):F0}deg, {GetStops(linear)}); background-color: transparent;");
			case RadialGradientPaint radial:
				// GTK rejects a percentage size for a circular gradient, so use an
				// ellipse with the same relative radius on both axes.
				var r = radial.Radius * 100;
				return string.Create(CultureInfo.InvariantCulture,
					$"background-image: radial-gradient(ellipse {r:F0}% {r:F0}% at {radial.Center.X * 100:F0}% {radial.Center.Y * 100:F0}%, {GetStops(radial)}); background-color: transparent;");
			default:
				return null;
		}
	}

	static string GetStops(GradientPaint paint) =>
		string.Join(", ", paint.GradientStops
			.OrderBy(s => s.Offset)
			.Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Color.ToCssColor()} {s.Offset * 100:F0}%")));

	// CSS gradient angles: 0deg = bottom-to-top, 90deg = left-to-right.
	static double GetGradientAngle(Point start, Point end)
	{
		var degrees = Math.Atan2(end.X - start.X, -(end.Y - start.Y)) * 180.0 / Math.PI;
		return (degrees + 360) % 360;
	}

	internal static string? ToCssShadow(this IShadow? shadow)
	{
		if (shadow?.Paint is not SolidPaint { Color: not null } paint)
			return null;

		// Shadow.Opacity scales the brush's own alpha, as on the other platforms.
		var alpha = paint.Color.Alpha * shadow.Opacity;
		if (alpha <= 0)
			return null;

		return string.Create(CultureInfo.InvariantCulture,
			$"box-shadow: {shadow.Offset.X:F0}px {shadow.Offset.Y:F0}px {shadow.Radius:F0}px {paint.Color.ToCssColor(alpha)};");
	}
}
