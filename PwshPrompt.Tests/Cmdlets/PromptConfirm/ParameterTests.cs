using System.Collections;
using System.Management.Automation;
using PwshPrompt.Cmdlets;
using PwshPrompt.Consts;
using PwshPrompt.Tests.Helpers;
using Xunit;
using static PwshPrompt.Tests.Helpers.TestBuffer;

namespace PwshPrompt.Tests.Cmdlets.PromptConfirm;

[CollectionDefinition(nameof(PromptConfirmCollection), DisableParallelization = true)]
public class PromptConfirmCollection { }

/// <summary>
/// Swaps <see cref="PromptConfirmCmdlet.CreateBuffer"/> for the duration of a test. Every test class that
/// invokes Prompt-Confirm belongs to <see cref="PromptConfirmCollection"/> so the static is never shared.
/// </summary>
internal sealed class BufferScope : IDisposable
{
	private readonly Func<PwshPrompt.IO.IBuffer> _previous = PromptConfirmCmdlet.CreateBuffer;

	public TestBuffer Buffer { get; }

	public BufferScope(TestBuffer buffer)
	{
		Buffer = buffer;
		PromptConfirmCmdlet.CreateBuffer = () => buffer;
	}

	public void Dispose() => PromptConfirmCmdlet.CreateBuffer = _previous;
}

[Collection(nameof(PromptConfirmCollection))]
public class ParameterTests
{
	private static readonly ConsoleKeyInfo Enter = Key(ConsoleKey.Enter, '\r');
	private static readonly ConsoleKeyInfo Escape = Key(ConsoleKey.Escape, '\x1b');

	private static CmdletResult Invoke(TestBuffer buffer, Dictionary<string, object?> parameters)
	{
		using BufferScope scope = new(buffer);
		using CmdletHarness harness = new();
		return harness.Invoke("Prompt-Confirm", parameters);
	}

	private static CmdletResult Run(TestBuffer buffer, string script)
	{
		using BufferScope scope = new(buffer);
		using CmdletHarness harness = new();
		return harness.Run(script);
	}

	#region Answers

	[Fact]
	public void Outputs_false_by_default()
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = "Continue?" });
		Assert.False(result.HadTerminatingError);
		Assert.Equal(false, result.Output[0].BaseObject);
	}

	[Fact]
	public void Default_yes_outputs_true()
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = "Continue?", ["Default"] = "Yes" });
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	[Fact]
	public void Default_is_case_insensitive()
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = "Continue?", ["Default"] = "yes" });
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	[Fact]
	public void Message_binds_positionally()
	{
		CmdletResult result = Run(new TestBuffer(Key(ConsoleKey.LeftArrow), Enter), "Prompt-Confirm 'Continue?'");
		Assert.False(result.HadTerminatingError);
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	[Fact]
	public void Message_binds_from_pipeline()
	{
		CmdletResult result = Run(new TestBuffer(Enter), "'Continue?' | Prompt-Confirm");
		Assert.False(result.HadTerminatingError);
		Assert.Equal(false, result.Output[0].BaseObject);
	}

	[Fact]
	public void Custom_label_hotkeys()
	{
		CmdletResult result = Invoke(new TestBuffer(Key(ConsoleKey.NoName, 'd'), Enter), new()
		{
			["Message"] = "Delete?",
			["YesLabel"] = "Delete",
			["NoLabel"] = "Keep"
		});
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	[Fact]
	public void Colliding_label_hotkeys_fall_back_to_y_and_n()
	{
		CmdletResult result = Invoke(new TestBuffer(Key(ConsoleKey.NoName, 'y'), Enter), new()
		{
			["Message"] = "Proceed?",
			["YesLabel"] = "Proceed",
			["NoLabel"] = "Pause"
		});
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	[Fact]
	public void Non_alphanumeric_label_falls_back_to_default_hotkey()
	{
		TestBuffer buffer = new(Key(ConsoleKey.NoName, 'y'), Enter);
		CmdletResult result = Invoke(buffer, new()
		{
			["Message"] = "Ship it?",
			["YesLabel"] = "+ Ship"
		});
		Assert.Equal(true, result.Output[0].BaseObject);
		Assert.Contains("+ Ship (y)", buffer.AllWritten);
	}

	[Fact]
	public void Only_custom_yes_label_keeps_n_for_no()
	{
		CmdletResult result = Invoke(new TestBuffer(Key(ConsoleKey.NoName, 'd'), Key(ConsoleKey.NoName, 'n'), Enter), new()
		{
			["Message"] = "Delete?",
			["YesLabel"] = "Delete"
		});
		Assert.Equal(false, result.Output[0].BaseObject);
	}

	[Fact]
	public void Label_hashtable_is_accepted()
	{
		TestBuffer buffer = new(Enter);
		CmdletResult result = Invoke(buffer, new()
		{
			["Message"] = new Hashtable { ["Text"] = "Continue?", ["Style"] = "Italic" },
			["Title"] = new Hashtable { ["Text"] = "Heads up" },
			["YesLabel"] = new Hashtable { ["Text"] = "Sure", ["fg"] = Colors.GREEN },
			["NoDescription"] = new Hashtable { ["Text"] = "Nothing happens" }
		});
		Assert.False(result.HadTerminatingError);
		Assert.Contains("Heads up", buffer.AllWritten);
		Assert.Contains("ure", buffer.AllWritten);
		Assert.Contains("Nothing happens", buffer.AllWritten);
	}

	[Theory]
	[InlineData("\n")]
	[InlineData("\r\n")]
	[InlineData("\r")]
	[InlineData("\n\n")]
	public void Line_breaks_in_labels_and_descriptions_become_spaces(string line_break)
	{
		TestBuffer buffer = new(Key(ConsoleKey.LeftArrow), Key(ConsoleKey.RightArrow), Key(ConsoleKey.LeftArrow), Enter);
		CmdletResult result = Invoke(buffer, new()
		{
			["Message"] = "Continue?",
			["YesLabel"] = $"Delete{line_break}all",
			["NoLabel"] = new Hashtable { ["Text"] = $"Keep{line_break}all" },
			["YesDescription"] = $"Line one{line_break}Line two",
			["NoDescription"] = new Hashtable { ["Text"] = $"Line three{line_break}Line four" }
		});
		Assert.Equal(true, Assert.Single(result.Output).BaseObject);
		Assert.Equal(
			new[] { "Continue?", ">  Delete all    Keep all", "  Line one Line two" },
			TestTerminal.Replay(buffer, 80, skip_last: 2).VisibleLines);
		Assert.Equal(new[] { "Continue?", "> Delete all" }, TestTerminal.Replay(buffer, 80).VisibleLines);
	}

	[Fact]
	public void Leading_line_break_does_not_affect_the_hotkey()
	{
		CmdletResult result = Invoke(new TestBuffer(Key(ConsoleKey.NoName, 'd'), Enter), new()
		{
			["Message"] = "Delete?",
			["YesLabel"] = "\nDelete"
		});
		Assert.Equal(true, Assert.Single(result.Output).BaseObject);
	}

	[Fact]
	public void Message_keeps_its_line_breaks()
	{
		TestBuffer buffer = new(Key(ConsoleKey.LeftArrow), Enter);
		Invoke(buffer, new() { ["Message"] = "First\nSecond" });
		Assert.Equal(new[] { "First", "Second", "> Yes" }, TestTerminal.Replay(buffer, 80).VisibleLines);
	}

	[Fact]
	public void Danger_colors_string_yes_label_red()
	{
		TestBuffer buffer = new(Enter);
		Invoke(buffer, new() { ["Message"] = "Drop?", ["Danger"] = true });
		Assert.Contains(AnsiColor.From(ConsoleColor.Red).Fg, buffer.AllWritten);
	}

	[Fact]
	public void Danger_keeps_hashtable_yes_label_colors()
	{
		TestBuffer buffer = new(Enter);
		Invoke(buffer, new()
		{
			["Message"] = "Drop?",
			["Danger"] = true,
			["YesLabel"] = new Hashtable { ["Text"] = "Drop", ["fg"] = Colors.MAGENTA }
		});
		Assert.DoesNotContain(AnsiColor.From(ConsoleColor.Red).Fg, buffer.AllWritten);
		Assert.Contains(AnsiColor.From(ConsoleColor.Magenta).Fg, buffer.AllWritten);
	}

	[Fact]
	public void Danger_keeps_wrapped_hashtable_yes_label_colors()
	{
		TestBuffer buffer = new(Enter);
		CmdletResult result = Run(buffer,
			"$Label = [psobject]::new(@{ Text = 'Drop'; fg = @('Magenta', 'Magenta') }); Prompt-Confirm 'Drop?' -Danger -YesLabel $Label");
		Assert.False(result.HadTerminatingError);
		Assert.DoesNotContain(AnsiColor.From(ConsoleColor.Red).Fg, buffer.AllWritten);
		Assert.Contains(AnsiColor.From(ConsoleColor.Magenta).Fg, buffer.AllWritten);
	}

	[Fact]
	public void Danger_does_not_change_default()
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = "Drop?", ["Danger"] = true, ["Default"] = "Yes" });
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	#endregion

	#region Force and non-interactive

	[Fact]
	public void Force_outputs_true_without_prompting()
	{
		TestBuffer buffer = new();
		CmdletResult result = Invoke(buffer, new() { ["Message"] = "Continue?", ["Force"] = true });
		Assert.Equal(true, result.Output[0].BaseObject);
		Assert.Empty(buffer.Written);
	}

	[Fact]
	public void Force_wins_over_default_no()
	{
		CmdletResult result = Invoke(new TestBuffer(), new() { ["Message"] = "Continue?", ["Force"] = true, ["Default"] = "No" });
		Assert.Equal(true, result.Output[0].BaseObject);
	}

	[Theory]
	[InlineData("Yes", true)]
	[InlineData("No", false)]
	public void Non_interactive_outputs_explicit_default(string value, bool expected)
	{
		TestBuffer buffer = new() { IsInputRedirected = true };
		CmdletResult result = Invoke(buffer, new() { ["Message"] = "Continue?", ["Default"] = value });
		Assert.False(result.HadTerminatingError);
		Assert.Equal(expected, result.Output[0].BaseObject);
		Assert.Empty(buffer.Written);
	}

	[Fact]
	public void Non_interactive_without_default_throws()
	{
		CmdletResult result = Invoke(new TestBuffer { IsInputRedirected = true }, new() { ["Message"] = "Continue?" });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	#endregion

	#region Cancelling

	[Theory]
	[InlineData("Continue")]
	[InlineData("Stop")]
	[InlineData("SilentlyContinue")]
	[InlineData("Ignore")]
	public void Escape_outputs_false_without_error(string error_action)
	{
		CmdletResult result = Invoke(new TestBuffer(Escape), new() { ["Message"] = "Continue?", ["ErrorAction"] = error_action });
		Assert.False(result.HadTerminatingError);
		Assert.Equal(false, Assert.Single(result.Output).BaseObject);
		Assert.Empty(result.Errors);
	}

	[Fact]
	public void Escape_outputs_false_when_yes_is_focused()
	{
		CmdletResult result = Invoke(new TestBuffer(Escape), new() { ["Message"] = "Continue?", ["Default"] = "Yes" });
		Assert.Equal(false, Assert.Single(result.Output).BaseObject);
	}

	[Fact]
	public void Escape_does_not_run_past_a_guard_clause()
	{
		CmdletResult result = Run(new TestBuffer(Escape),
			"function Remove-All { if (-not (Prompt-Confirm 'Drop?')) { return }; 'dropped' }; Remove-All");
		Assert.False(result.HadTerminatingError);
		Assert.Empty(result.Output);
	}

	[Fact]
	public void Ctrl_c_stops_the_pipeline()
	{
		CmdletResult result = Run(new TestBuffer(Key(ConsoleKey.C, '\x03', ConsoleModifiers.Control)),
			"Prompt-Confirm 'Continue?' -ErrorAction Ignore; 'after'");
		Assert.Empty(result.Output);
	}

	#endregion

	#region Parameter errors

	[Fact]
	public void Message_invalid_type_throws()
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = 42 });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Theory]
	[InlineData("Title")]
	[InlineData("YesLabel")]
	[InlineData("NoLabel")]
	[InlineData("YesDescription")]
	[InlineData("NoDescription")]
	public void Label_parameter_invalid_type_throws(string parameter)
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = "Continue?", [parameter] = 42 });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Theory]
	[InlineData("YesLabel")]
	[InlineData("NoLabel")]
	public void Label_hashtable_without_text_throws(string parameter)
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new()
		{
			["Message"] = "Continue?",
			[parameter] = new Hashtable { ["Style"] = "Bold" }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Theory]
	[InlineData("YesLabel")]
	[InlineData("NoLabel")]
	public void Label_hashtable_with_blank_text_throws(string parameter)
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new()
		{
			["Message"] = "Continue?",
			[parameter] = new Hashtable { ["Text"] = "  " }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Default_outside_set_throws()
	{
		CmdletResult result = Invoke(new TestBuffer(Enter), new() { ["Message"] = "Continue?", ["Default"] = "Maybe" });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterArgumentValidationError", result.TerminatingErrorId);
	}

	#endregion
}
