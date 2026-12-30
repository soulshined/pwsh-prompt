using System.Collections;
using System.Management.Automation;
using PwshPrompt.Cmdlets;
using PwshPrompt.Consts;
using PwshPrompt.Enums;
using PwshPrompt.IO;
using PwshPrompt.Tests.Helpers;
using Xunit;
using static PwshPrompt.Tests.Helpers.TestBuffer;

namespace PwshPrompt.Tests.Cmdlets.PromptChoice;

public class ParameterTests : IDisposable
{
	private readonly CmdletHarness _harness = new();

	public void Dispose() => _harness.Dispose();

	private CmdletResult Invoke(Dictionary<string, object?> parameters)
	{
		if (!parameters.ContainsKey("Choices"))
			parameters["Choices"] = new object[] { "a", "b", "c" };
		if (!parameters.ContainsKey("Message"))
			parameters["Message"] = "Pick one";
		return _harness.Invoke("Prompt-Choice", parameters);
	}

	#region Pass tests
	// These pass parameter validation but fail when the picker starts with NonInteractiveTerminal
	// because there is no real console attached.

	[Fact]
	public void String_array_choices()
	{
		var result = Invoke(new() { ["Choices"] = new object[] { "a", "b", "c" } });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Int_array_choices()
	{
		var result = Invoke(new() { ["Choices"] = new object[] { 1, 2, 3 } });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Hashtable_choices_with_Value_key()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { new Hashtable { { "Value", "opt1" } } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Single_element_choices()
	{
		var result = Invoke(new() { ["Choices"] = new object[] { "only" } });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Mixed_string_and_hashtable_choices()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { "a", new Hashtable { { "Value", "b" } } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Mixed_int_and_hashtable_choices()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { 1, new Hashtable { { "Value", "b" } } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Message_as_string()
	{
		var result = Invoke(new() { ["Message"] = "Pick one" });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Message_as_hashtable_with_Text()
	{
		var result = Invoke(new() {
			["Message"] = new Hashtable { { "Text", "Pick" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Title_as_string()
	{
		var result = Invoke(new() { ["Title"] = "My Title" });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Title_as_hashtable_with_Text_and_Style()
	{
		var result = Invoke(new() {
			["Title"] = new Hashtable { { "Text", "T" }, { "Style", "Bold" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Default_zero_with_one_choice()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { "only" },
			["Default"] = 0
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void CycleMode_Cycle()
	{
		var result = Invoke(new() { ["CycleMode"] = CycleMode.Cycle });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void CycleMode_Stop()
	{
		var result = Invoke(new() { ["CycleMode"] = CycleMode.Stop });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Multiple_switch()
	{
		var result = Invoke(new() { ["Multiple"] = true });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void AlternateBuffer_empty_hashtable()
	{
		var result = Invoke(new() { ["AlternateBuffer"] = new Hashtable() });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void AlternateBuffer_with_fg_bg()
	{
		var result = Invoke(new() {
			["AlternateBuffer"] = new Hashtable {
				{ "fg", new object[] { "White", "255;255;255" } },
				{ "bg", new object[] { "DarkBlue", "0;0;139" } }
			}
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Search_with_all_keys()
	{
		var result = Invoke(new() {
			["Search"] = new Hashtable {
				{ "Key", "s" },
				{ "Debounce", 0 },
				{ "Highlight", false },
				{ "HighlightColor", new object[] { "Cyan", "0;255;255" } }
			}
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Slash_hotkey_allowed_when_search_key_changed()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { new Hashtable { { "Value", "a" }, { "HotKey", "/" } } },
			["Search"] = new Hashtable { { "Key", "s" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("NonInteractiveTerminal", result.TerminatingErrorId);
	}

	[Fact]
	public void Piped_choices_are_collected_before_validation()
	{
		var result = _harness.Run("'a', 'b', 'c' | Prompt-Choice -Message 'Pick one' -Default 2");
		Assert.Equal("NonInteractiveTerminal", result.FirstErrorId);
	}

	#endregion

	#region Fail tests

	[Fact]
	public void Search_unknown_key()
	{
		var result = Invoke(new() {
			["Search"] = new Hashtable { { "Bogus", 1 } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Search_negative_debounce()
	{
		var result = Invoke(new() {
			["Search"] = new Hashtable { { "Debounce", -1 } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void HotKey_equal_to_default_search_key()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] {
				new Hashtable { { "Value", "a" } },
				new Hashtable { { "Value", "b" }, { "HotKey", "/" } }
			}
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void HotKey_equal_to_custom_search_key()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { new Hashtable { { "Value", "a" }, { "HotKey", "s" } } },
			["Search"] = new Hashtable { { "Key", "s" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Mixed_string_and_int_choices()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { "a", 1 }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Hashtable_choices_missing_Value()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { new Hashtable { { "Description", "x" } } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Hashtable_choices_with_unknown_key()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { new Hashtable { { "Value", "x" }, { "Unknown", "y" } } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Integer_Message()
	{
		var result = Invoke(new() { ["Message"] = 42 });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Message_hashtable_missing_Text()
	{
		var result = Invoke(new() {
			["Message"] = new Hashtable { { "Style", "Bold" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Integer_Title()
	{
		var result = Invoke(new() { ["Title"] = 42 });
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Title_hashtable_missing_Text()
	{
		var result = Invoke(new() {
			["Title"] = new Hashtable { { "ForegroundColor", "Red" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Default_exceeds_choices_count()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { "a", "b", "c" },
			["Default"] = 3
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Default_one_with_single_choice()
	{
		var result = Invoke(new() {
			["Choices"] = new object[] { "only" },
			["Default"] = 1
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void AlternateBuffer_unknown_key()
	{
		var result = Invoke(new() {
			["AlternateBuffer"] = new Hashtable { { "UnknownKey", "x" } }
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Message_exceeding_228_chars()
	{
		var result = Invoke(new() {
			["Message"] = new string('x', 229)
		});
		Assert.True(result.HadTerminatingError);
		Assert.Equal("ParameterDefinitionError", result.TerminatingErrorId);
	}

	[Fact]
	public void Piped_choices_Default_out_of_range()
	{
		var result = _harness.Run("'a', 'b' | Prompt-Choice -Message 'Pick one' -Default 2");
		Assert.Equal("ParameterDefinitionError", result.FirstErrorId);
	}

	[Fact]
	public void Piped_choices_mixed_types_across_records()
	{
		var result = _harness.Run("'a', 1 | Prompt-Choice -Message 'Pick one'");
		Assert.Equal("ParameterDefinitionError", result.FirstErrorId);
	}

	#endregion

	#region Interactive
	// PromptChoiceCmdlet.CreateBuffer is static. Tests that invoke Prompt-Choice belong in this class,
	// because xUnit never runs tests of the same class in parallel.

	private static CmdletResult WithBuffer(TestBuffer buffer, Func<CmdletResult> invoke)
	{
		Func<IBuffer> previous = PromptChoiceCmdlet.CreateBuffer;
		PromptChoiceCmdlet.CreateBuffer = () => buffer;
		try
		{
			return invoke();
		}
		finally
		{
			PromptChoiceCmdlet.CreateBuffer = previous;
		}
	}

	private string RenderInAlternateBuffer(object message, object? title = null)
	{
		TestBuffer buffer = new(Key(ConsoleKey.Enter, '\r'));
		Dictionary<string, object?> parameters = new()
		{
			["Message"] = message,
			["AlternateBuffer"] = new Hashtable { ["fg"] = Colors.GREEN }
		};
		if (title is not null)
			parameters["Title"] = title;

		CmdletResult result = WithBuffer(buffer, () => Invoke(parameters));
		Assert.False(result.HadTerminatingError);
		return buffer.AllWritten;
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void String_message_is_snow_in_alternate_buffer(bool wrapped)
	{
		string written = RenderInAlternateBuffer(wrapped ? new PSObject("Pick") : "Pick");
		Assert.Contains(ANSI.COLOR.SNOW.Fg, written);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void String_title_is_snow_in_alternate_buffer(bool wrapped)
	{
		// A hashtable message is not snow, so only the title can be
		string written = RenderInAlternateBuffer(
			new Hashtable { ["Text"] = "Pick" },
			wrapped ? new PSObject("Heads up") : "Heads up");
		Assert.Contains(ANSI.COLOR.SNOW.Fg, written);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Hashtable_message_and_title_keep_the_alternate_buffer_color(bool wrapped)
	{
		Hashtable message = new() { ["Text"] = "Pick" };
		Hashtable title = new() { ["Text"] = "Heads up" };
		string written = wrapped
			? RenderInAlternateBuffer(new PSObject(message), new PSObject(title))
			: RenderInAlternateBuffer(message, title);
		Assert.Contains("Pick", written);
		Assert.Contains("Heads up", written);
		Assert.DoesNotContain(ANSI.COLOR.SNOW.Fg, written);
	}

	[Theory]
	[InlineData("'Pick'")]
	[InlineData("([psobject]::new('Pick'))")]
	public void String_message_from_a_script_is_snow_in_alternate_buffer(string message)
	{
		TestBuffer buffer = new(Key(ConsoleKey.Enter, '\r'));
		CmdletResult result = WithBuffer(buffer, () => _harness.Run(
			$"Prompt-Choice a, b {message} -AlternateBuffer @{{ fg = @('Green', 'Green') }}"));
		Assert.Empty(result.Errors);
		Assert.Contains(ANSI.COLOR.SNOW.Fg, buffer.AllWritten);
	}

	[Fact]
	public void Piped_choices_are_shown_in_a_single_picker()
	{
		TestBuffer buffer = new(Key(ConsoleKey.DownArrow), Key(ConsoleKey.DownArrow), Key(ConsoleKey.Enter, '\r'));
		CmdletResult result = WithBuffer(buffer, () => _harness.Run("'a', 'b', 'c' | Prompt-Choice -Message 'Pick one'"));
		Assert.Empty(result.Errors);
		Assert.Equal(new[] { 2 }, Assert.Single(result.Output).BaseObject);
	}

	[Fact]
	public void Escape_outputs_nothing()
	{
		TestBuffer buffer = new(Key(ConsoleKey.Escape, '\x1b'));
		CmdletResult result = WithBuffer(buffer, () => Invoke(new()));
		Assert.False(result.HadTerminatingError);
		Assert.Empty(result.Output);
	}

	#endregion
}
