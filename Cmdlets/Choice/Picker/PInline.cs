using System.Text;
using PwshPrompt.Consts;

namespace PwshPrompt.IO.Choice;

internal sealed partial class Picker
{
	private const int INLINE_MAX_PAGE_SIZE = 20;

	private void RenderInline() {
		StringBuilder buffer = new();

		int line_count = 1 /* tagline */
						+ 1 /* status bar */
						+ 1 /* trailing cursor row for ClearRenderedBlock */
						;

		if (Title.HasValue) {
			RenderTitle(buffer);
			line_count += 1;
		}

		int message_lines_len = RenderMessage(buffer);
		line_count += message_lines_len;

		ItemListStartLine = (Title.HasValue ? 1 : 0) + message_lines_len;
		RenderTagLine(buffer);

		// The legend has an extra entry when paged, so its height is needed before the page size is known.
		int max_unpaged_items = CachedHeight - line_count - BuildInlineLegendLines(is_paged: false).Count;
		bool is_paged = Items.Length > Math.Clamp(max_unpaged_items, 1, INLINE_MAX_PAGE_SIZE);
		line_count += BuildInlineLegendLines(is_paged).Count;

		int max_items = CachedHeight - line_count;

		if (max_items < Items.Length)
			max_items -= 1 /* margin above pagination */
						+ 1 /* pagination line */
						;

		int available_item_lines = Math.Min(
				Math.Clamp(max_items, 1, INLINE_MAX_PAGE_SIZE),
				Math.Max(1, Items.Length) /* "No matches" line when a search hides every item */
		);

		line_count += RenderItemList(buffer, pad_to_page_size: false, available_items_line_count: available_item_lines);

		if (Items.Length > available_item_lines) {
			buffer.Append('\n'); // pagination margin
			RenderPaginationIndicator(buffer, available_item_lines);
			line_count += 2;
		}

		RenderStatusBar(buffer);
		RenderLegend(buffer);

		if (RenderedLineCount == 0) {
			_buffer.Write(new string('\n', line_count));
			_buffer.Write(ANSI.SEQUENCE.MoveCursorUp(line_count));
		} else {
			ClearRenderedBlock();
		}

		_buffer.Write(buffer.ToString());
		RenderedLineCount = line_count;
	}
}
