using System.Text;
using PwshPrompt.Consts;
using PwshPrompt.Configs;
using PwshPrompt.Utils;

namespace PwshPrompt.IO.Choice;

internal sealed partial class Picker
{
	internal static class Legend
	{
		public const string CANCEL       = "Esc Cancel";
		public const string CLEAR_SEARCH = "Esc Clear search";
		public const string PAGED        = CANCEL + " • ↑/↓ Navigate • Enter Confirm • PgUp/PgDn Page";
		public const string SINGLE       = CANCEL + " • ↑/↓ Navigate • Enter Confirm";
		public const string MULTI_PAGED  = CANCEL + " • ↑/↓ Navigate • Space Toggle • Enter Confirm • PgUp/PgDn Page";
		public const string MULTI        = CANCEL + " • ↑/↓ Navigate • Space Toggle • Enter Confirm";
		public const string SEARCHING    = "Esc Clear • Enter Confirm search • Backspace Delete";
		public const string COMPACT      = "? Help";
		public const string SEPARATOR    = " • ";
	}

	private string BuildLegend(bool is_paged) {
		string legend;
		if (IsSearching)
			legend = Legend.SEARCHING;
		else {
			if (SupportsMultiple)
				legend = is_paged ? Legend.MULTI_PAGED : Legend.MULTI;
			else
				legend = is_paged ? Legend.PAGED : Legend.SINGLE;

			if (SearchQuery.Length > 0)
				legend = Legend.CLEAR_SEARCH + legend[Legend.CANCEL.Length..];

			if (Items.Length > 0 && Items[CurrentIndex].Description is not null)
				legend += " • F1 Details";

			legend += $" • {Search.Key} Search";
		}

		return ShouldShowFullLegend || legend.Length < CachedWidth - 4 ? legend : Legend.COMPACT;
	}

	// The inline legend wraps between entries, so every row it takes up can be counted and cleared.
	private List<string> BuildInlineLegendLines(bool is_paged) {
		int max_width = CachedWidth - 3;
		List<string> lines = new();

		foreach (string entry in BuildLegend(is_paged).Split(Legend.SEPARATOR)) {
			if (lines.Count > 0 && (lines[^1] + Legend.SEPARATOR + entry).VisualWidth() <= max_width)
				lines[^1] += Legend.SEPARATOR + entry;
			else
				lines.Add(entry);
		}

		return lines;
	}

	private void RenderLegend(StringBuilder buffer) {
		bool is_paged = TotalPages > 1;

		if (BufferConfig.HasValue) {
			string legend_text = BuildLegend(is_paged);
			BorderConfig border = BufferConfig.Value.Border;
			int right_padding = Math.Max(0, CachedWidth - 4 - legend_text.Length);
			buffer.Append(ANSI.COLOR.Foreground(border.Color))
			      .Append(border.VerticalSide)
			      .Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR)
			      .Append(ANSI.COLOR.Foreground(ANSI.COLOR.GRAY_LIGHT))
			      .Append("  ")
			      .Append(legend_text)
			      .Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR)
			      .Append(' ', right_padding)
			      .Append(ANSI.COLOR.Foreground(border.Color))
			      .Append(border.VerticalSide)
			      .Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR)
			      .Append('\n');
		} else {
			foreach (string line in BuildInlineLegendLines(is_paged))
				buffer.Append(ANSI.COLOR.Foreground(ANSI.COLOR.GRAY_LIGHT)).Append("  ")
				      .Append(line)
				      .Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR).Append('\n');
		}
	}
}
