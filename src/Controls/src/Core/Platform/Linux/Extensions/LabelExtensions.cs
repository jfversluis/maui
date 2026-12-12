using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls.Platform
{
	internal static class LabelExtensions
	{
		public static void UpdateText(this Gtk.Label platformLabel, Label label)
		{
			var text = TextTransformUtilities.GetTransformedText(label.Text, label.TextTransform);

			if (label.TextType == TextType.Html)
			{
				// Pango markup is not HTML, so HTML text is shown without its formatting.
				platformLabel.SetText(StripHtml(text));
				return;
			}

			if (label.FormattedText is { } formatted && formatted.Spans.Count > 0)
			{
				platformLabel.SetMarkup(BuildPangoMarkup(formatted, label.TextTransform));
				return;
			}

			platformLabel.SetText(text ?? string.Empty);
		}

		public static void UpdateLineBreakMode(this Gtk.Label platformLabel, Label label) =>
			platformLabel.UpdateLineBreakMode(label.LineBreakMode, label.MaxLines);

		internal static void UpdateLineBreakMode(this Gtk.Label platformLabel, LineBreakMode mode, int maxLines)
		{
			var wrap = mode is LineBreakMode.WordWrap or LineBreakMode.CharacterWrap;

			platformLabel.SetWrap(wrap || maxLines > 1);
			platformLabel.SetWrapMode(mode == LineBreakMode.CharacterWrap ? Pango.WrapMode.Char : Pango.WrapMode.WordChar);
			platformLabel.SetEllipsize(mode switch
			{
				LineBreakMode.HeadTruncation => Pango.EllipsizeMode.Start,
				LineBreakMode.MiddleTruncation => Pango.EllipsizeMode.Middle,
				LineBreakMode.TailTruncation => Pango.EllipsizeMode.End,
				_ when maxLines > 0 => Pango.EllipsizeMode.End,
				_ => Pango.EllipsizeMode.None,
			});
		}

		public static void UpdateMaxLines(this Gtk.Label platformLabel, Label label)
		{
			platformLabel.SetLines(label.MaxLines > 0 ? label.MaxLines : -1);
			platformLabel.UpdateLineBreakMode(label);
		}

		static string BuildPangoMarkup(FormattedString formatted, TextTransform labelTransform)
		{
			var sb = new StringBuilder();

			foreach (var span in formatted.Spans)
			{
				if (string.IsNullOrEmpty(span.Text))
					continue;

				var transform = span.TextTransform != TextTransform.Default ? span.TextTransform : labelTransform;
				var text = GLib.Functions.MarkupEscapeText(TextTransformUtilities.GetTransformedText(span.Text, transform), -1);
				var attributes = new StringBuilder();

				if (span.TextColor is { } textColor)
					attributes.Append(" foreground=\"").Append(textColor.ToHex()).Append('"');
				if (span.BackgroundColor is { } backgroundColor)
					attributes.Append(" background=\"").Append(backgroundColor.ToHex()).Append('"');
				if (span.FontSize > 0)
					attributes.Append(CultureInfo.InvariantCulture, $" font_size=\"{(int)(span.FontSize * Pango.Constants.SCALE)}\"");
				if (!string.IsNullOrEmpty(span.FontFamily))
					attributes.Append(" font_family=\"").Append(GLib.Functions.MarkupEscapeText(span.FontFamily, -1)).Append('"');
				if (span.FontAttributes.HasFlag(FontAttributes.Bold))
					attributes.Append(" weight=\"bold\"");
				if (span.FontAttributes.HasFlag(FontAttributes.Italic))
					attributes.Append(" style=\"italic\"");
				if (span.TextDecorations.HasFlag(TextDecorations.Underline))
					attributes.Append(" underline=\"single\"");
				if (span.TextDecorations.HasFlag(TextDecorations.Strikethrough))
					attributes.Append(" strikethrough=\"true\"");
				if (span.CharacterSpacing != 0)
					attributes.Append(CultureInfo.InvariantCulture, $" letter_spacing=\"{(int)(span.CharacterSpacing * Pango.Constants.SCALE)}\"");

				if (attributes.Length > 0)
					sb.Append("<span").Append(attributes).Append('>').Append(text).Append("</span>");
				else
					sb.Append(text);
			}

			return sb.ToString();
		}

		static string StripHtml(string? html)
		{
			if (string.IsNullOrEmpty(html))
				return string.Empty;

			var sb = new StringBuilder(html.Length);
			var inTag = false;
			foreach (var c in html)
			{
				if (c == '<')
					inTag = true;
				else if (c == '>')
					inTag = false;
				else if (!inTag)
					sb.Append(c);
			}

			return WebUtility.HtmlDecode(sb.ToString());
		}
	}
}
