using System.Collections;
using System.Diagnostics;
using System.Management.Automation.Host;
using PwshPrompt.Configs;
using PwshPrompt.Consts;
using PwshPrompt.Enums;
using PwshPrompt.IO;
using PwshPrompt.IO.Choice;
using PwshPrompt.Tests.Helpers;
using PwshPrompt.Types;
using Xunit;
using static PwshPrompt.Tests.Helpers.TestBuffer;

namespace PwshPrompt.Tests.Cmdlets.PromptChoice;

public class PickerSearchTests
{
	private static readonly PSHostRawUserInterface RawUI = new TestPSHostRawUI();

	private static readonly string[] FRUITS = { "apple", "banana", "cherry" };

	private static Item[] MakeItems(params string[] values)
		=> values.Select((v, i) => new Item { Ordinal = i, Value = v, DisplayText = v }).ToArray();

	private static Item[] MakeItemsWithHotKey(params (string value, char hotkey)[] entries)
		=> entries.Select((e, i) => new Item { Ordinal = i, Value = e.value, DisplayText = e.value, HotKey = e.hotkey }).ToArray();

	private static SearchConfig MakeSearchConfig(Hashtable ht) => SearchConfig.FromParameter(ht, "Search");

	private static BufferConfig MakeBufferConfig()
		=> BufferConfig.FromParameter(new Hashtable(), "AlternateBuffer", RawUI);

	private static Picker CreatePicker(
		Item[] items,
		IBuffer buffer,
		bool multiple = false,
		BufferConfig? bufferConfig = null,
		SearchConfig? search = null)
	{
		return new Picker(
			items,
			new Label(RawUI, bufferConfig, "Pick"),
			null,
			CycleMode.Next,
			bufferConfig,
			0,
			multiple,
			RawUI,
			buffer,
			search);
	}

	private static ConsoleKeyInfo Char(char ch) => Key(ConsoleKey.NoName, ch);
	private static ConsoleKeyInfo Slash => Char('/');
	private static ConsoleKeyInfo Enter => Key(ConsoleKey.Enter, '\r');
	private static ConsoleKeyInfo Esc => Key(ConsoleKey.Escape, '\x1b');
	private static ConsoleKeyInfo Backspace => Key(ConsoleKey.Backspace, '\b');
	private static ConsoleKeyInfo Down => Key(ConsoleKey.DownArrow);
	private static ConsoleKeyInfo Space => Key(ConsoleKey.Spacebar, ' ');

	#region Single selection

	[Fact]
	public void Confirmed_search_then_Enter_returns_ordinal()
	{
		var buf = new TestBuffer(Slash, Char('c'), Char('h'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	[Fact]
	public void Results_are_ranked_best_first()
	{
		var buf = new TestBuffer(Slash, Char('p'), Char('r'), Char('o'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems("reproduce", "production"), buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Navigation_works_after_search_confirmed()
	{
		// "a" matches all three; alpha ranks first (start of text), then beta, gamma by ordinal
		var buf = new TestBuffer(Slash, Char('a'), Enter, Down, Enter);
		int[]? result = CreatePicker(MakeItems("alpha", "beta", "gamma"), buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Search_matches_value_only()
	{
		Item[] items = {
			new() { Ordinal = 0, Value = "apple", DisplayText = "apple", HelpMessage = "zzz", Description = "zzz" },
			new() { Ordinal = 1, Value = "fizz", DisplayText = "fizz" }
		};
		var buf = new TestBuffer(Slash, Char('z'), Enter, Enter);
		int[]? result = CreatePicker(items, buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	#endregion

	#region Keys while typing

	[Fact]
	public void Arrow_keys_ignored_while_typing()
	{
		var buf = new TestBuffer(Slash, Char('a'), Down, Enter, Enter);
		int[]? result = CreatePicker(MakeItems("alpha", "beta", "gamma"), buf).Run();
		Assert.Equal(new[] { 0 }, result);
	}

	[Fact]
	public void Hotkeys_type_into_query_while_typing()
	{
		// 'n' is apple's hotkey, but while typing it searches and matches only banana
		var items = MakeItemsWithHotKey(("apple", 'n'), ("banana", 'b'), ("cherry", 'c'));
		var buf = new TestBuffer(Slash, Char('n'), Enter, Enter);
		int[]? result = CreatePicker(items, buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Digits_type_into_query_while_typing()
	{
		var buf = new TestBuffer(Slash, Char('1'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems("one", "two1"), buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Question_mark_types_into_query_while_typing()
	{
		var buf = new TestBuffer(Slash, Char('?'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems("no", "what?"), buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Backspace_removes_last_character()
	{
		var buf = new TestBuffer(Slash, Char('c'), Char('x'), Backspace, Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	[Fact]
	public void Backspace_on_empty_query_keeps_typing()
	{
		var buf = new TestBuffer(Slash, Backspace, Char('b'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Ctrl_C_still_stops_while_typing()
	{
		var buf = new TestBuffer(Slash, Key(ConsoleKey.C, '\x03', ConsoleModifiers.Control));
		Assert.Throws<System.Management.Automation.PipelineStoppedException>(
			() => CreatePicker(MakeItems(FRUITS), buf).Run());
	}

	#endregion

	#region Escape

	[Fact]
	public void Esc_while_typing_clears_search_and_keeps_focus()
	{
		// Debounce 0 so the results are applied (and cherry focused) before Esc
		var buf = new TestBuffer(Slash, Char('c'), Esc, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Debounce", 0 } })).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	[Fact]
	public void Esc_before_debounce_keeps_focus_on_unsearched_list()
	{
		var buf = new TestBuffer(Slash, Char('c'), Esc, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 0 }, result);
	}

	[Fact]
	public void Esc_after_confirmed_search_clears_then_cancels()
	{
		var buf = new TestBuffer(Slash, Char('c'), Enter, Esc, Esc);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Null(result);
	}

	[Fact]
	public void Esc_without_search_cancels()
	{
		var buf = new TestBuffer(Esc);
		Assert.Null(CreatePicker(MakeItems(FRUITS), buf).Run());
	}

	#endregion

	#region No matches

	[Fact]
	public void No_matches_shows_message_and_Enter_does_nothing()
	{
		var buf = new TestBuffer(Slash, Char('z'), Enter, Enter, Down, Space, Esc, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Contains("No matches", buf.AllWritten);
		Assert.Contains("0/3", buf.AllWritten);
		Assert.Equal(new[] { 0 }, result);
	}

	[Fact]
	public void No_matches_in_alternate_buffer()
	{
		var buf = new TestBuffer(Slash, Char('z'), Enter, Enter, Esc, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, bufferConfig: MakeBufferConfig()).Run();
		Assert.Contains("No matches", buf.AllWritten);
		Assert.Equal(new[] { 0 }, result);
	}

	#endregion

	#region Multi-select

	[Fact]
	public void Selections_persist_across_search()
	{
		var buf = new TestBuffer(Space, Slash, Char('c'), Char('h'), Enter, Space, Esc, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, multiple: true).Run();
		Assert.Equal(new[] { 0, 2 }, result);
	}

	[Fact]
	public void Ctrl_A_selects_only_visible_results()
	{
		var buf = new TestBuffer(Slash, Char('a'), Char('n'), Enter, Key(ConsoleKey.A, '\x01', ConsoleModifiers.Control), Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, multiple: true).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Hotkey_toggles_ordinal_in_results()
	{
		var items = MakeItemsWithHotKey(("apple", 'x'), ("banana", 'y'), ("cherry", 'z'));
		var buf = new TestBuffer(Slash, Char('c'), Enter, Char('z'), Enter);
		int[]? result = CreatePicker(items, buf, multiple: true).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	[Fact]
	public void Search_line_shows_selected_count()
	{
		var buf = new TestBuffer(Space, Slash, Char('b'), Enter, Enter);
		CreatePicker(MakeItems(FRUITS), buf, multiple: true).Run();
		Assert.Contains("❬1❭ selected", buf.AllWritten);
	}

	#endregion

	#region Configuration

	[Fact]
	public void Custom_search_key()
	{
		var buf = new TestBuffer(Char('s'), Char('b'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Key", "s" } })).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Default_key_is_ignored_when_search_key_changed()
	{
		// '/' is no longer special, so 'b' is not typed into a query and Enter returns the default
		var buf = new TestBuffer(Slash, Char('b'), Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Key", "s" } })).Run();
		Assert.Equal(new[] { 0 }, result);
	}

	[Fact]
	public void Matches_highlighted_by_default()
	{
		var buf = new TestBuffer(Slash, Char('b'), Enter, Enter);
		CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Contains(ANSI.COLOR.AMBER.Fg + "b", buf.AllWritten);
	}

	[Fact]
	public void Highlight_disabled()
	{
		var buf = new TestBuffer(Slash, Char('b'), Enter, Enter);
		CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Highlight", false } })).Run();
		Assert.DoesNotContain(ANSI.COLOR.AMBER.Fg, buf.AllWritten);
	}

	[Fact]
	public void Custom_highlight_color()
	{
		var config = MakeSearchConfig(new Hashtable { { "HighlightColor", new object[] { "Cyan", "0;255;255" } } });
		var buf = new TestBuffer(Slash, Char('b'), Enter, Enter);
		CreatePicker(MakeItems(FRUITS), buf, search: config).Run();
		Assert.Contains(config.HighlightColor.Fg + "b", buf.AllWritten);
		Assert.DoesNotContain(ANSI.COLOR.AMBER.Fg, buf.AllWritten);
	}

	[Fact]
	public void Search_line_shows_query_and_count()
	{
		var buf = new TestBuffer(Slash, Char('b'), Enter, Enter);
		CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Contains("/ b", buf.AllWritten);
		Assert.Contains("1/3", buf.AllWritten);
	}

	[Fact]
	public void Legend_shows_search_key()
	{
		var buf = new TestBuffer(Enter);
		CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Contains("/ Search", buf.AllWritten);
	}

	[Fact]
	public void Search_works_in_alternate_buffer()
	{
		var buf = new TestBuffer(Slash, Char('c'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf, bufferConfig: MakeBufferConfig()).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	#endregion

	#region Debounce

	[Fact]
	public void Debounce_zero_renders_results_on_each_keystroke()
	{
		var buf = new TimedBuffer((Slash, 0), (Char('b'), 0), (Enter, 0), (Enter, 0));
		CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Debounce", 0 } })).Run();
		Assert.Contains(ANSI.COLOR.AMBER.Fg + "b", buf.WrittenBeforeFirstEnter);
	}

	[Fact]
	public void Results_render_after_debounce_elapses()
	{
		var buf = new TimedBuffer((Slash, 0), (Char('b'), 0), (Enter, 300), (Enter, 0));
		CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Debounce", 30 } })).Run();
		Assert.Contains(ANSI.COLOR.AMBER.Fg + "b", buf.WrittenBeforeFirstEnter);
	}

	[Fact]
	public void Results_wait_for_debounce_but_query_echoes_immediately()
	{
		var buf = new TimedBuffer((Slash, 0), (Char('b'), 0), (Enter, 100), (Enter, 0));
		CreatePicker(MakeItems(FRUITS), buf, search: MakeSearchConfig(new Hashtable { { "Debounce", 5000 } })).Run();
		Assert.Contains("/ b", buf.WrittenBeforeFirstEnter);
		Assert.DoesNotContain(ANSI.COLOR.AMBER.Fg, buf.WrittenBeforeFirstEnter);
	}

	// Delivers each key only after its delay (ms after the previous key was read).
	private sealed class TimedBuffer : IBuffer
	{
		private readonly Queue<(ConsoleKeyInfo Key, int Delay)> _keys;
		private readonly Stopwatch _since_last_read = Stopwatch.StartNew();
		private readonly List<string> _written = new();

		public bool TreatControlCAsInput { get; set; }
		public string? WrittenBeforeFirstEnter { get; private set; }

		public TimedBuffer(params (ConsoleKeyInfo Key, int Delay)[] keys)
		{
			_keys = new Queue<(ConsoleKeyInfo, int)>(keys);
		}

		public bool KeyAvailable => _keys.Count > 0 && _since_last_read.ElapsedMilliseconds >= _keys.Peek().Delay;

		public ConsoleKeyInfo ReadKey(bool intercept)
		{
			ConsoleKeyInfo key = _keys.Dequeue().Key;
			if (key.Key == ConsoleKey.Enter && WrittenBeforeFirstEnter is null)
				WrittenBeforeFirstEnter = string.Concat(_written);
			_since_last_read.Restart();
			return key;
		}

		public void Write(string text) => _written.Add(text);
		public void WriteLine() => _written.Add("\n");
	}

	#endregion

	#region Surrogate pairs

	private const char HIGH = '\uD83D';
	private const char LOW = '\uDE00';
	private const string EMOJI = "\uD83D\uDE00";

	[Theory]
	[InlineData(0)]
	[InlineData(100)]
	public void Emoji_typed_as_two_keys_is_searched(int debounce)
	{
		var buf = new TestBuffer(Slash, Char(HIGH), Char(LOW), Enter, Enter);
		int[]? result = CreatePicker(MakeItems("apple", "grin " + EMOJI, "cherry"), buf,
			search: MakeSearchConfig(new Hashtable { ["Debounce"] = debounce })).Run();
		Assert.Equal(new[] { 1 }, result);
		Assert.Contains("/ " + EMOJI, buf.AllWritten);
	}

	[Fact]
	public void Emoji_can_be_typed_in_the_alternate_screen()
	{
		var buf = new TestBuffer(Slash, Char(HIGH), Char(LOW), Enter, Enter);
		int[]? result = CreatePicker(MakeItems("apple", "grin " + EMOJI), buf, bufferConfig: MakeBufferConfig()).Run();
		Assert.Equal(new[] { 1 }, result);
	}

	[Fact]
	public void Half_an_emoji_is_never_written()
	{
		var buf = new TestBuffer(Slash, Char(HIGH), Char(LOW), Backspace, Char('c'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 2 }, result);
		Assert.All(buf.Written, w => Assert.DoesNotContain(HIGH, w.Replace(EMOJI, "")));
		Assert.All(buf.Written, w => Assert.DoesNotContain(LOW, w.Replace(EMOJI, "")));
	}

	[Fact]
	public void Unpaired_high_surrogate_is_dropped()
	{
		var buf = new TestBuffer(Slash, Char(HIGH), Char('c'), Char(LOW), Char('h'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	[Fact]
	public void Pending_high_surrogate_does_not_leak_into_the_next_search()
	{
		var buf = new TestBuffer(Slash, Char(HIGH), Esc, Slash, Char(LOW), Char('c'), Enter, Enter);
		int[]? result = CreatePicker(MakeItems(FRUITS), buf).Run();
		Assert.Equal(new[] { 2 }, result);
	}

	#endregion
}
