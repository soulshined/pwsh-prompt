using System.Globalization;
using System.Text;
using PwshPrompt.Consts;
using PwshPrompt.Configs;
using PwshPrompt.Types;
using PwshPrompt.Utils;

namespace PwshPrompt.IO.Choice;

internal sealed partial class Picker
{
	private const string NO_MATCHES = "No matches";

	private char? PendingHighSurrogate;

	#region Search - State

	private void StartSearch()
	{
		IsSearching = true;
		Render();
	}

	private void HandleSearchKey(ConsoleKeyInfo key)
	{
		char? high_surrogate = PendingHighSurrogate;
		PendingHighSurrogate = null;

		switch (key.Key)
		{
			case ConsoleKey.Enter:
				CommitSearch();
				return;
			case ConsoleKey.Escape:
				ClearSearch();
				Render();
				return;
			case ConsoleKey.Backspace:
				if (SearchQuery.Length == 0)
					return;
				SearchQuery.Length -= SearchQuery.Length >= 2 && char.IsLowSurrogate(SearchQuery[^1]) ? 2 : 1;
				QueueSearch();
				return;
		}

		if (key.KeyChar == '\0' || char.IsControl(key.KeyChar))
			return;

		// The console should support multi-character options as emojis, one per surrogate
		if (char.IsHighSurrogate(key.KeyChar))
		{
			PendingHighSurrogate = key.KeyChar;
			return;
		}

		if (char.IsLowSurrogate(key.KeyChar))
		{
			if (high_surrogate is null)
				return;
			SearchQuery.Append(high_surrogate.Value);
		}

		SearchQuery.Append(key.KeyChar);
		QueueSearch();
	}

	private void QueueSearch()
	{
		if (Search.Debounce == 0)
		{
			ApplySearch();
			Render();
			return;
		}

		IsSearchPending = true;
		SearchDebounce.Restart();
		RedrawSearchLine();
	}

	private void CommitSearch()
	{
		IsSearching = false;
		if (IsSearchPending)
			ApplySearch();
		Render();
	}

	private void ClearSearch()
	{
		int focused_ordinal = Items.Length > 0 ? Items[CurrentIndex].Ordinal : 0;

		IsSearching = false;
		IsSearchPending = false;
		SearchQuery.Clear();
		Items = AllItems;
		MatchPositions = new int[]?[AllItems.Length];
		CurrentIndex = focused_ordinal;
	}

	private void ApplySearch()
	{
		IsSearchPending = false;
		CurrentIndex = 0;

		if (SearchQuery.Length == 0)
		{
			Items = AllItems;
			MatchPositions = new int[]?[AllItems.Length];
			return;
		}

		string query = SearchQuery.ToString();
		List<(Item Item, FuzzyMatch Match)> results = new();
		foreach (Item item in AllItems)
		{
			if (FuzzyMatcher.Match(query, item.DisplayText) is FuzzyMatch match)
				results.Add((item, match));
		}

		results.Sort(static (a, b) => a.Match.Score != b.Match.Score
			? b.Match.Score.CompareTo(a.Match.Score)
			: a.Item.Ordinal.CompareTo(b.Item.Ordinal));

		Items = new Item[results.Count];
		MatchPositions = new int[]?[results.Count];
		for (int i = 0; i < results.Count; i++)
		{
			Items[i] = results[i].Item;
			MatchPositions[i] = results[i].Match.Positions;
		}
	}

	#endregion Search - State

	#region Search - Rendering

	// Replaces the tagline while a search is being typed or is applied.
	private void RenderSearchLine(StringBuilder buffer)
	{
		bool has_border = BufferConfig.HasValue;
		int inner_width = has_border ? CachedWidth - 2 : CachedWidth;

		string status = $"  {Items.Length}/{AllItems.Length}";
		if (SupportsMultiple && SelectedIndices.Count > 0)
			status += $"  ❬{SelectedIndices.Count}❭ selected";

		string prefix = "  " + Search.Key + " ";
		int caret_width = IsSearching ? 1 : 0;
		int status_width = status.VisualWidth();
		int prefix_width = prefix.VisualWidth();
		string query = SearchQuery.ToString()
			.TruncateStartIf(Math.Max(1, inner_width - prefix_width - caret_width - status_width - 1));
		int used_width = prefix_width + query.VisualWidth() + caret_width + status_width;

		if (has_border)
		{
			BorderConfig border = BufferConfig!.Value.Border;
			buffer.Append(ANSI.COLOR.Foreground(border.Color))
			      .Append(border.VerticalSide)
			      .Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR);
		}

		buffer.Append(BackgroundColor).Append(ForegroundColor)
		      .Append(prefix)
		      .Append(query);

		if (IsSearching)
			buffer.Append(ANSI.SEQUENCE.REVERSE_VIDEO).Append(' ').Append(ANSI.SEQUENCE.RESET_REVERSE_VIDEO);

		buffer.Append(ANSI.SEQUENCE.DIM).Append(status).Append(ANSI.SEQUENCE.RESET_BOLD_DIM);

		if (has_border)
		{
			BorderConfig border = BufferConfig!.Value.Border;
			buffer.Append(BackgroundColor)
			      .Append(' ', Math.Max(0, inner_width - used_width))
			      .Append(ANSI.COLOR.Foreground(border.Color))
			      .Append(border.VerticalSide)
			      .Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR);
		}

		buffer.Append('\n');
	}

	// Redraws only the search line, so typing stays responsive while the item list waits for the debounce.
	private void RedrawSearchLine()
	{
		StringBuilder sb = new();

		if (BufferConfig.HasValue)
		{
			if (ANSI.Supports24bit())
				sb.Append(ANSI.COLOR.Background(BufferConfig.Value.BackgroundColor));
			sb.Append(ANSI.SEQUENCE.MoveCursorTo(ItemListStartLine, 1))
			  .Append(ANSI.SEQUENCE.ERASE_ENTIRE_LINE);
			RenderTagLine(sb);
		}
		else
		{
			// The cursor rests on the trailing row of the inline block; the search line's trailing
			// newline already moves it one row back down.
			int rows_up = RenderedLineCount - 1 - ItemListStartLine;
			sb.Append(ANSI.SEQUENCE.MoveCursorUp(rows_up))
			  .Append('\r')
			  .Append(ANSI.SEQUENCE.ERASE_ENTIRE_LINE);
			RenderTagLine(sb);
			if (rows_up > 1)
				sb.Append(ANSI.SEQUENCE.MoveCursorDown(rows_up - 1));
			sb.Append('\r');
		}

		_buffer.Write(sb.ToString());
	}

	private string BuildNoMatchesLine()
	{
		const string indent = "    ";

		if (!BufferConfig.HasValue)
			return indent + ANSI.SEQUENCE.DIM + NO_MATCHES + ANSI.SEQUENCE.RESET_BOLD_DIM;

		BorderConfig border = BufferConfig.Value.Border;
		int right_padding = Math.Max(0, CachedWidth - 2 - indent.Length - NO_MATCHES.Length);
		return new StringBuilder()
			.Append(BackgroundColor)
			.Append(ANSI.COLOR.Foreground(border.Color))
			.Append(border.VerticalSide)
			.Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR)
			.Append(BackgroundColor).Append(ForegroundColor)
			.Append(indent)
			.Append(ANSI.SEQUENCE.DIM).Append(NO_MATCHES).Append(ANSI.SEQUENCE.RESET_BOLD_DIM)
			.Append(' ', right_padding)
			.Append(ANSI.COLOR.Foreground(border.Color))
			.Append(border.VerticalSide)
			.Append(ANSI.SEQUENCE.RESET_FOREGROUND_COLOR)
			.ToString();
	}

	// Wraps each matched text element in the highlight color. Positions are char indices into the
	// untruncated display text, so matches past a truncation point fall on the ellipsis or are dropped.
	private string HighlightMatches(string text, int[]? positions, string restore_fg)
	{
		if (!Search.Highlight || positions is null || positions.Length == 0)
			return text;

		string highlight_fg = ANSI.COLOR.Foreground(Search.HighlightColor);
		StringBuilder sb = new(text.Length + positions.Length * (highlight_fg.Length + restore_fg.Length));
		int next = 0;

		TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text);
		while (enumerator.MoveNext())
		{
			string element = enumerator.GetTextElement();
			int start = enumerator.ElementIndex;

			while (next < positions.Length && positions[next] < start)
				next++;

			if (next < positions.Length && positions[next] < start + element.Length)
				sb.Append(highlight_fg).Append(element).Append(restore_fg);
			else
				sb.Append(element);
		}

		return sb.ToString();
	}

	#endregion Search - Rendering
}
