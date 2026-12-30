using System.Management.Automation;
using System.Management.Automation.Host;
using PwshPrompt.Consts;
using PwshPrompt.Enums;
using PwshPrompt.IO.Confirm;
using PwshPrompt.Tests.Helpers;
using PwshPrompt.Types;
using Xunit;
using static PwshPrompt.Tests.Helpers.TestBuffer;

namespace PwshPrompt.Tests.Cmdlets.PromptConfirm;

public class ConfirmPromptTests
{
	private static readonly PSHostRawUserInterface RawUI = new TestPSHostRawUI();

	private static ConfirmOption Option(string text, char hotkey, string? description = null)
		=> new(new Label(RawUI, null, text), hotkey, description is null ? null : new Label(RawUI, null, description, TextStyle.Dim));

	private static ConfirmPrompt Create(
		TestBuffer buffer,
		bool defaultYes = false,
		ConfirmOption? yes = null,
		ConfirmOption? no = null,
		string? title = null)
		=> new(
			new Label(RawUI, null, "Continue?"),
			title is null ? null : new Label(RawUI, null, title, TextStyle.Bold),
			yes ?? Option("Yes", 'y'),
			no ?? Option("No", 'n'),
			defaultYes,
			RawUI,
			buffer);

	private static ConsoleKeyInfo Char(char ch) => Key(ConsoleKey.NoName, ch);
	private static ConsoleKeyInfo Enter => Key(ConsoleKey.Enter, '\r');

	#region Answers

	[Fact]
	public void Enter_accepts_default_no()
	{
		Assert.False(Create(new TestBuffer(Enter)).Run());
	}

	[Fact]
	public void Enter_accepts_default_yes()
	{
		Assert.True(Create(new TestBuffer(Enter), defaultYes: true).Run());
	}

	[Fact]
	public void Left_arrow_focuses_yes()
	{
		Assert.True(Create(new TestBuffer(Key(ConsoleKey.LeftArrow), Enter)).Run());
	}

	[Fact]
	public void Right_arrow_focuses_no()
	{
		Assert.False(Create(new TestBuffer(Key(ConsoleKey.RightArrow), Enter), defaultYes: true).Run());
	}

	[Fact]
	public void Arrows_do_not_wrap()
	{
		Assert.True(Create(new TestBuffer(Key(ConsoleKey.LeftArrow), Key(ConsoleKey.LeftArrow), Enter)).Run());
	}

	[Theory]
	[InlineData('y')]
	[InlineData('Y')]
	public void Yes_hotkey_focuses_yes_case_insensitive(char ch)
	{
		Assert.True(Create(new TestBuffer(Char(ch), Enter)).Run());
	}

	[Fact]
	public void No_hotkey_focuses_no()
	{
		Assert.False(Create(new TestBuffer(Char('n'), Enter), defaultYes: true).Run());
	}

	[Fact]
	public void Hotkey_does_not_submit_without_enter()
	{
		TestBuffer buffer = new(Char('y'), Char('n'), Enter);
		Assert.False(Create(buffer).Run());
	}

	[Fact]
	public void Custom_hotkeys_are_used()
	{
		TestBuffer buffer = new(Char('d'), Enter);
		Assert.True(Create(buffer, yes: Option("Delete", 'd'), no: Option("Keep", 'k')).Run());
	}

	[Fact]
	public void Unrelated_keys_are_ignored()
	{
		TestBuffer buffer = new(Char('x'), Key(ConsoleKey.UpArrow), Key(ConsoleKey.Tab, '\t'), Enter);
		Assert.True(Create(buffer, defaultYes: true).Run());
	}

	#endregion

	#region Cancelling

	[Fact]
	public void Escape_returns_null()
	{
		Assert.Null(Create(new TestBuffer(Key(ConsoleKey.Escape, '\x1b'))).Run());
	}

	[Fact]
	public void Ctrl_c_stops_the_pipeline()
	{
		TestBuffer buffer = new(Key(ConsoleKey.C, '\x03', ConsoleModifiers.Control));
		Assert.Throws<PipelineStoppedException>(() => Create(buffer).Run());
	}

	[Fact]
	public void Ctrl_c_restores_cursor_and_ctrl_c_mode()
	{
		TestBuffer buffer = new(Key(ConsoleKey.C, '\x03', ConsoleModifiers.Control));
		Assert.Throws<PipelineStoppedException>(() => Create(buffer).Run());
		Assert.False(buffer.TreatControlCAsInput);
		Assert.EndsWith(ANSI.SEQUENCE.ENABLE_CURSOR, buffer.AllWritten);
	}

	#endregion

	#region Rendering

	[Fact]
	public void Renders_title_message_and_labels()
	{
		TestBuffer buffer = new(Enter);
		Create(buffer, title: "Heads up").Run();
		Assert.Contains("Heads up", buffer.AllWritten);
		Assert.Contains("Continue?", buffer.AllWritten);
		Assert.Contains("Y" + ANSI.SEQUENCE.RESET_UNDERLINE + "es", buffer.AllWritten);
		Assert.Contains("N" + ANSI.SEQUENCE.RESET_UNDERLINE + "o", buffer.AllWritten);
	}

	[Fact]
	public void Hotkey_matching_first_letter_is_underlined()
	{
		TestBuffer buffer = new(Enter);
		Create(buffer, yes: Option("Delete", 'd')).Run();
		Assert.Contains(ANSI.SEQUENCE.UNDERLINE + "D" + ANSI.SEQUENCE.RESET_UNDERLINE + "elete", buffer.AllWritten);
	}

	[Fact]
	public void Hotkey_not_in_label_is_shown_after_label()
	{
		TestBuffer buffer = new(Enter);
		Create(buffer, yes: Option("Absolutely", 'y'), no: Option("Abort", 'n')).Run();
		Assert.Contains("Absolutely (y)", buffer.AllWritten);
		Assert.Contains("Abort (n)", buffer.AllWritten);
	}

	[Fact]
	public void Focused_option_is_reversed()
	{
		TestBuffer buffer = new(Enter);
		Create(buffer).Run();
		string first_render = buffer.Written.First(w => w.Contains("> "));
		int no_index = first_render.IndexOf(ANSI.SEQUENCE.UNDERLINE + "N", StringComparison.Ordinal);
		int reverse_index = first_render.IndexOf(TextStyle.Reverse.ToAnsi(), StringComparison.Ordinal);
		Assert.InRange(reverse_index, 0, no_index);
		Assert.True(reverse_index > first_render.IndexOf(ANSI.SEQUENCE.UNDERLINE + "Y", StringComparison.Ordinal));
	}

	[Fact]
	public void Answer_replaces_options_line()
	{
		TestBuffer buffer = new(Char('y'), Enter);
		Create(buffer).Run();
		string last = buffer.Written.Last(w => w.Contains("> "));
		Assert.Contains("> ", last);
		Assert.Contains("Yes", last);
		Assert.EndsWith("\n", last.Replace(ANSI.SEQUENCE.ENABLE_CURSOR, ""));
	}

	[Fact]
	public void Escape_leaves_no_answer()
	{
		TestBuffer buffer = new(Key(ConsoleKey.Escape, '\x1b'));
		Create(buffer).Run();
		string last = buffer.Written[^2];
		Assert.DoesNotContain("> ", last);
	}

	[Fact]
	public void Description_follows_focus()
	{
		TestBuffer buffer = new(Key(ConsoleKey.LeftArrow), Enter);
		Create(buffer, yes: Option("Yes", 'y', "yes-desc"), no: Option("No", 'n', "no-desc")).Run();
		List<string> renders = buffer.Written.Where(w => w.Contains("> ") && w.Contains("desc")).ToList();
		Assert.Contains("no-desc", renders[0]);
		Assert.Contains("yes-desc", renders[1]);
	}

	[Fact]
	public void No_description_line_without_descriptions()
	{
		TestBuffer buffer = new(Enter);
		Create(buffer).Run();
		Assert.DoesNotContain(ANSI.SEQUENCE.MoveCursorUp(1), buffer.AllWritten);
	}

	[Fact]
	public void Hotkey_for_focused_option_does_not_redraw()
	{
		TestBuffer buffer = new(Char('n'), Enter);
		Create(buffer).Run();
		Assert.Single(buffer.Written, w => w.Contains("> ") && w.Contains(TextStyle.Reverse.ToAnsi()));
	}

	#endregion

	#region Narrow terminals

	private static TestBuffer RunAtWidth(int width, ConfirmOption yes, ConfirmOption no)
	{
		TestPSHostRawUI raw_ui = new() { WindowSize = new Size(width, 24) };
		TestBuffer buffer = new(Key(ConsoleKey.LeftArrow), Key(ConsoleKey.RightArrow), Key(ConsoleKey.LeftArrow), Enter);
		new ConfirmPrompt(new Label(raw_ui, null, "Continue?"), null, yes, no, false, raw_ui, buffer).Run();
		return buffer;
	}

	// The last two writes are the answer and the cursor restore
	private static IReadOnlyList<string> LinesBeforeAnswer(TestBuffer buffer, int width)
		=> TestTerminal.Replay(buffer, width, skip_last: 2).VisibleLines;

	[Theory]
	[InlineData(20)]
	[InlineData(40)]
	[InlineData(59)]
	[InlineData(60)]
	[InlineData(61)]
	[InlineData(80)]
	public void Wide_options_stay_on_one_line(int width)
	{
		TestBuffer buffer = RunAtWidth(width, Option("Delete all production tables", 'd'), Option("Keep everything as it is", 'k'));

		IReadOnlyList<string> lines = LinesBeforeAnswer(buffer, width);
		Assert.Equal(2, lines.Count);
		Assert.Equal("Continue?", lines[0]);
		Assert.StartsWith(">  D", lines[1]);
		Assert.Contains("  K", lines[1]);
	}

	[Theory]
	[InlineData(30)]
	[InlineData(40)]
	public void Wide_options_with_fallback_hotkeys_and_description_stay_in_place(int width)
	{
		TestBuffer buffer = RunAtWidth(width,
			Option("Delete all production tables", 'y', "Everything is gone, forever and ever and ever"),
			Option("Do not delete anything at all", 'n'));

		IReadOnlyList<string> lines = LinesBeforeAnswer(buffer, width);
		Assert.Equal(3, lines.Count);
		Assert.Contains("(y)", lines[1]);
		Assert.Contains("(n)", lines[1]);
		Assert.StartsWith("  Everything", lines[2]);
	}

	[Fact]
	public void Short_label_leaves_its_space_to_the_wide_one()
	{
		TestBuffer buffer = RunAtWidth(40, Option("Delete all production tables", 'd'), Option("No", 'n'));
		Assert.Equal(">  Delete all production tables    No", LinesBeforeAnswer(buffer, 40)[1]);
	}

	[Fact]
	public void Answer_shows_the_full_label()
	{
		TestBuffer buffer = RunAtWidth(40, Option("Delete all production tables", 'd'), Option("Keep everything as it is", 'k'));
		Assert.Equal(new[] { "Continue?", "> Delete all production tables" }, TestTerminal.Replay(buffer, 40).VisibleLines);
	}

	#endregion
}
