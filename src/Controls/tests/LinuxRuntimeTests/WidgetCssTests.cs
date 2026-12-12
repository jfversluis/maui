using System.Globalization;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;

namespace Microsoft.Maui.Controls.LinuxRuntimeTests;

[Collection("GTK runtime")]
public class WidgetCssTests
{
	sealed class CssHarness
	{
		readonly Dictionary<int, Gtk.Widget> _widgets = [];

		public string Update(int id, string selector, string property, string? css)
		{
			if (!_widgets.TryGetValue(id, out var widget))
				_widgets[id] = widget = Gtk.Label.New(null);
			widget.UpdateSelectorCss(selector, css, property);
			return widget.GetCss();
		}

		public void Clear()
		{
			foreach (var widget in _widgets.Values)
				widget.ClearCss();
		}
	}

	static CssHarness CreateStyles()
	{
		Gtk.Module.Initialize();
		Gtk.Functions.Init();
		return new CssHarness();
	}

	[GtkRuntimeTheory]
	[InlineData(false)]
	[InlineData(true)]
	public void Update_LabelAndButtonProperties_PreservesEveryFragment(bool reverse)
	{
		var styles = CreateStyles();
		(string Property, string Css)[] fragments =
		[
			("MapBackground", "background-color: white; background-image: none;"),
			("MapTextColor", "color: red;"),
			("MapFont", "font-size: 32px; font-family: \"Open Sans\";"),
			("MapPadding", "padding: 4px 8px;"),
			("MapTextDecorations", "text-decoration: underline;"),
			("MapCharacterSpacing", "letter-spacing: 0px;"),
			("MapLineHeight", "line-height: 1.5;"),
			("MapStrokeThickness", "border-width: 2px; border-style: solid;"),
			("MapShadow", "box-shadow: 2px 2px 4px black;")
		];

		var css = string.Empty;
		foreach (var fragment in reverse ? fragments.Reverse() : fragments)
			css = styles.Update(1, "*", fragment.Property, fragment.Css);

		foreach (var fragment in fragments)
			Assert.Contains($"* {{ {fragment.Css} }}", css, StringComparison.Ordinal);
		Assert.Equal(fragments.Length, css.Split('\n').Length);
	}

	[GtkRuntimeFact]
	public void Update_FontChange_ReplacesEntireFragmentWithoutLeavingOldAttributes()
	{
		var styles = CreateStyles();
		styles.Update(1, "*", "MapFont", "font-size: 32px; font-family: \"Open Sans\"; font-weight: 700; font-style: italic;");
		styles.Update(1, "*", "MapTextColor", "color: red;");

		var css = styles.Update(1, "*", "MapFont", "font-size: 24px;");

		Assert.Contains("* { font-size: 24px; }", css, StringComparison.Ordinal);
		Assert.Contains("* { color: red; }", css, StringComparison.Ordinal);
		Assert.DoesNotContain("32px", css, StringComparison.Ordinal);
		Assert.DoesNotContain("font-family", css, StringComparison.Ordinal);
		Assert.DoesNotContain("font-weight", css, StringComparison.Ordinal);
		Assert.DoesNotContain("font-style", css, StringComparison.Ordinal);
		Assert.Equal(2, css.Split('\n').Length);
	}

	[GtkRuntimeTheory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData(" ")]
	public void Update_Reset_RemovesOnlyThatProperty(string? reset)
	{
		var styles = CreateStyles();
		styles.Update(1, "*", "MapTextColor", "color: red;");
		styles.Update(1, "*", "MapFont", "font-size: 32px;");

		Assert.Equal("* { font-size: 32px; }", styles.Update(1, "*", "MapTextColor", reset));
		Assert.Equal(string.Empty, styles.Update(1, "*", "MapFont", reset));
		Assert.Equal("* { color: blue; }", styles.Update(1, "*", "MapTextColor", "color: blue;"));
	}

	[GtkRuntimeFact]
	public void Update_Selectors_KeepIndependentRulesAndCanResetOne()
	{
		var styles = CreateStyles();
		styles.Update(1, "*", "MapColor", "color: red;");
		styles.Update(1, "* > text > placeholder", "MapColor", "color: gray;");
		var css = styles.Update(1, "* > image:last-child", "MapColor", "color: blue;");

		Assert.Contains("* { color: red; }", css, StringComparison.Ordinal);
		Assert.Contains("* > text > placeholder { color: gray; }", css, StringComparison.Ordinal);
		Assert.Contains("* > image:last-child { color: blue; }", css, StringComparison.Ordinal);

		css = styles.Update(1, "* > text > placeholder", "MapColor", null);
		Assert.DoesNotContain("placeholder", css, StringComparison.Ordinal);
		Assert.Contains("* { color: red; }", css, StringComparison.Ordinal);
		Assert.Contains("* > image:last-child { color: blue; }", css, StringComparison.Ordinal);
	}

	[GtkRuntimeFact]
	public void Update_ChildWidgets_DoNotShareStylesEvenForTheSameMapper()
	{
		var styles = CreateStyles();
		styles.Update(1, "*", "UpdateNavBarStyle", "background-color: white;");
		styles.Update(2, "*", "UpdateNavBarStyle", "color: red;");
		styles.Update(3, "*", "UpdateNavBarStyle", "color: blue;");

		Assert.Equal("* { color: green; }", styles.Update(2, "*", "UpdateNavBarStyle", "color: green;"));
		Assert.Equal(string.Empty, styles.Update(3, "*", "UpdateNavBarStyle", null));
		Assert.Equal("* { background-color: white; }", styles.Update(1, "*", "Unused", null));
	}

	[GtkRuntimeFact]
	public void Update_CssValuesWithSeparators_AreNotParsedAsDeclarations()
	{
		var styles = CreateStyles();
		const string font = "font-family: \"Family; with: punctuation\"; font-size: 24px;";
		styles.Update(1, "*", "MapFont", font);

		Assert.Contains(font, styles.Update(1, "*", "MapTextColor", "color: red;"), StringComparison.Ordinal);
		Assert.DoesNotContain("font-family", styles.Update(1, "*", "MapFont", "font-size: 32px;"), StringComparison.Ordinal);
	}

	[GtkRuntimeFact]
	public void Update_OverlappingDeclarations_LatestMapperWinsWithoutLosingOtherRules()
	{
		var styles = CreateStyles();
		styles.Update(1, "*", "MapCornerRadius", "border-radius: 10px;");
		styles.Update(1, "*", "MapClip", "border-radius: 50%;");
		styles.Update(1, "*", "MapTextColor", "color: red;");

		var css = styles.Update(1, "*", "MapCornerRadius", "border-radius: 20px;");

		Assert.EndsWith("* { border-radius: 20px; }", css, StringComparison.Ordinal);
		Assert.Contains("* { border-radius: 50%; }", css, StringComparison.Ordinal);
		Assert.Contains("* { color: red; }", css, StringComparison.Ordinal);
		Assert.DoesNotContain("10px", css, StringComparison.Ordinal);

		css = styles.Update(1, "*", "MapClip", "border-radius: 25%;");
		Assert.EndsWith("* { border-radius: 25%; }", css, StringComparison.Ordinal);
		Assert.DoesNotContain("50%", css, StringComparison.Ordinal);
	}

	[GtkRuntimeFact]
	public void Clear_DisconnectAndReconnect_DoesNotRetainAnyWidgetStyles()
	{
		var styles = CreateStyles();
		styles.Update(1, "*", "MapFont", "font-size: 32px;");
		styles.Update(2, "*", "MapTextColor", "color: red;");

		styles.Clear();

		Assert.Equal("* { letter-spacing: 0px; }", styles.Update(1, "*", "MapCharacterSpacing", "letter-spacing: 0px;"));
		Assert.Equal(string.Empty, styles.Update(2, "*", "Unused", null));
	}

	// A culture with ',' decimals and the U+2212 minus sign that ICU uses for sv-SE, nb-NO and fi-FI.
	static CultureInfo CommaDecimalCulture()
	{
		var culture = (CultureInfo)CultureInfo.GetCultureInfo("sv-SE").Clone();
		culture.NumberFormat.NumberDecimalSeparator = ",";
		culture.NumberFormat.NegativeSign = "\u2212";
		return culture;
	}

	static T WithCulture<T>(CultureInfo culture, Func<T> action)
	{
		var previous = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = culture;
		try
		{
			return action();
		}
		finally
		{
			CultureInfo.CurrentCulture = previous;
		}
	}

	[Fact]
	public void ToGtkColor_CommaDecimalCulture_UsesInvariantAlpha()
	{
		var css = WithCulture(CommaDecimalCulture(), () =>
			new Color(1f, 0f, 0f, 0.5f).ToCssColor(0.5));

		Assert.Equal("rgba(255,0,0,0.5)", css);
	}

	[Fact]
	public void BuildShadowCss_NegativeOffsetsInCommaDecimalCulture_UsesInvariantNumbers()
	{
		var css = WithCulture(CommaDecimalCulture(), () =>
			WidgetCssExtensions.ToCssShadow(new TestShadow(new SolidPaint(Colors.Black), 8, 0.5f, new Point(-4, -4))));

		Assert.Equal("box-shadow: -4px -4px 8px rgba(0,0,0,0.5);", css);
	}

	[Theory]
	[InlineData(-0.5, "-0.5px")]
	[InlineData(1.5, "1.5px")]
	[InlineData(0d, "0px")]
	public void CssPx_CommaDecimalCulture_UsesInvariantNumbers(double value, string expected)
	{
		Assert.Equal(expected, WithCulture(CommaDecimalCulture(), () => WidgetCssExtensions.CssPx(value)));
	}

	[Theory]
	[InlineData(1f, 0f)]
	[InlineData(0f, 1f)]
	[InlineData(-1f, 1f)]
	public void BuildShadowCss_NoVisibleAlpha_RemovesShadow(float colorAlpha, float opacity)
	{
		var shadow = new TestShadow(new SolidPaint(new Color(0f, 0f, 0f, colorAlpha)), 4, opacity, new Point(2, 2));

		Assert.Null(WidgetCssExtensions.ToCssShadow(shadow));
	}

	[Fact]
	public void BuildShadowCss_ScalesBrushAlphaByOpacity()
	{
		var shadow = new TestShadow(new SolidPaint(new Color(0f, 0f, 1f, 0.5f)), 4, 0.5f, new Point(2, 3));

		Assert.Equal("box-shadow: 2px 3px 4px rgba(0,0,255,0.25);", WidgetCssExtensions.ToCssShadow(shadow));
	}

	sealed record TestShadow(Paint Paint, float Radius, float Opacity, Point Offset) : IShadow;
}
