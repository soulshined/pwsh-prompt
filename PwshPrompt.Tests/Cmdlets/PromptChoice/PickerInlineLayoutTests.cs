using System.Management.Automation.Host;
using PwshPrompt.Enums;
using PwshPrompt.IO.Choice;
using PwshPrompt.Tests.Helpers;
using PwshPrompt.Types;
using Xunit;
using static PwshPrompt.Tests.Helpers.TestBuffer;

namespace PwshPrompt.Tests.Cmdlets.PromptChoice;

public class PickerInlineLayoutTests
{
	private const int HEIGHT = 24;

	private static TestBuffer RunPicker(int width, int item_count, bool multiple, string? description, params ConsoleKeyInfo[] keys)
	{
		TestPSHostRawUI raw_ui = new() { WindowSize = new Size(width, HEIGHT) };
		TestBuffer buffer = new(keys.Append(Key(ConsoleKey.Enter, '\r')).ToArray());
		Item[] items = Enumerable.Range(0, item_count)
			.Select(i => new Item { Ordinal = i, Value = $"item{i}", DisplayText = $"item{i}", Description = i == 0 ? description : null })
			.ToArray();
		new Picker(items, new Label(raw_ui, null, "Pick"), null, CycleMode.Next, null, 0, multiple, raw_ui, buffer).Run();
		return buffer;
	}

	private static ConsoleKeyInfo Help => Key(ConsoleKey.NoName, '?');
	private static ConsoleKeyInfo Down => Key(ConsoleKey.DownArrow);

	// The last three writes restore the cursor and clear the block
	private static IReadOnlyList<string> LinesBeforeExit(TestBuffer buffer, int width)
		=> TestTerminal.Replay(buffer, width, skip_last: 3).VisibleLines;

	[Theory]
	[InlineData(40, 50, true)]
	[InlineData(60, 50, true)]
	[InlineData(80, 50, true)]
	[InlineData(86, 50, true)]
	[InlineData(87, 50, true)]
	[InlineData(120, 50, true)]
	[InlineData(40, 50, false)]
	[InlineData(40, 3, true)]
	[InlineData(40, 17, true)]
	[InlineData(40, 18, true)]
	[InlineData(40, 19, true)]
	[InlineData(40, 20, true)]
	public void Expanded_legend_redraws_in_place(int width, int item_count, bool multiple)
	{
		// The first item has a description, so moving off of it also changes the height of the legend
		TestBuffer buffer = RunPicker(width, item_count, multiple, "details", Help, Down, Down, Key(ConsoleKey.UpArrow), Key(ConsoleKey.UpArrow), Down);

		IReadOnlyList<string> lines = LinesBeforeExit(buffer, width);
		Assert.Single(lines, l => l.Trim() == "Pick");
		Assert.Single(lines, l => l.Contains("Esc Cancel"));
		Assert.Contains("/ Search", lines[^1]);
		// Includes the trailing cursor row
		Assert.InRange(TestTerminal.Replay(buffer, width, skip_last: 3).Lines.Count, 1, HEIGHT);
		Assert.Empty(TestTerminal.Replay(buffer, width).VisibleLines);
	}

	[Fact]
	public void Expanded_legend_wraps_between_entries()
	{
		TestBuffer buffer = RunPicker(80, 50, true, null, Help);

		IReadOnlyList<string> lines = LinesBeforeExit(buffer, 80);
		Assert.Equal("  Esc Cancel • ↑/↓ Navigate • Space Toggle • Enter Confirm • PgUp/PgDn Page", lines[^2]);
		Assert.Equal("  / Search", lines[^1]);
	}

	[Fact]
	public void Collapsing_the_legend_removes_the_wrapped_rows()
	{
		TestBuffer buffer = RunPicker(80, 50, true, null, Help, Help);

		IReadOnlyList<string> lines = LinesBeforeExit(buffer, 80);
		Assert.Single(lines, l => l.Trim() == "Pick");
		Assert.Equal("  ? Help", lines[^1]);
	}
}
