using System.Management.Automation;
using System.Management.Automation.Host;
using System.Text;
using PwshPrompt.Consts;
using PwshPrompt.Enums;
using PwshPrompt.Types;
using PwshPrompt.Utils;

namespace PwshPrompt.IO.Confirm;

internal readonly record struct ConfirmOption(Label Label, char HotKey, Label? Description);

internal sealed class ConfirmPrompt
{
	private readonly Label? Title;
	private readonly Label Message;
	private readonly ConfirmOption Yes;
	private readonly ConfirmOption No;
	private readonly bool HasDescriptions;
	private readonly PSHostRawUserInterface PSUI;
	private readonly IBuffer _buffer;
	private bool IsYesFocused;

	internal ConfirmPrompt(
		Label message,
		Label? title,
		ConfirmOption yes,
		ConfirmOption no,
		bool defaultYes,
		PSHostRawUserInterface rawUI,
		IBuffer buffer)
	{
		Message = message;
		Title = title;
		Yes = yes;
		No = no;
		HasDescriptions = yes.Description.HasValue || no.Description.HasValue;
		IsYesFocused = defaultYes;
		PSUI = rawUI;
		_buffer = buffer;
	}

	/// <summary>
	/// Renders the prompt and blocks until the user confirms with Enter or cancels with Escape.
	/// </summary>
	/// <returns>The focused item on Enter or <c>null</c> when cancelled with Escape.</returns>
	/// <exception cref="PipelineStoppedException">Thrown when the user presses Ctrl+C.</exception>
	internal bool? Run()
	{
		bool previous_ctrl_c = _buffer.TreatControlCAsInput;
		_buffer.TreatControlCAsInput = true;

		try
		{
			_buffer.Write(ANSI.SEQUENCE.DISABLE_CURSOR);
			RenderHeader();

			if (HasDescriptions)
				_buffer.Write("\n" + ANSI.SEQUENCE.MoveCursorUp(1));

			RenderOptions();

			while (true)
			{
				ConsoleKeyInfo key = _buffer.ReadKey(intercept: true);

				if (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control))
				{
					Finish(null);
					throw new PipelineStoppedException();
				}

				switch (key.Key)
				{
					case ConsoleKey.Enter:
						Finish(IsYesFocused);
						return IsYesFocused;
					case ConsoleKey.Escape:
						Finish(null);
						return null;
					case ConsoleKey.LeftArrow:
						Focus(yes: true);
						continue;
					case ConsoleKey.RightArrow:
						Focus(yes: false);
						continue;
				}

				char ch = char.ToLowerInvariant(key.KeyChar);
				if (ch == Yes.HotKey)
					Focus(yes: true);
				else if (ch == No.HotKey)
					Focus(yes: false);
			}
		}
		finally
		{
			_buffer.Write(ANSI.SEQUENCE.ENABLE_CURSOR);
			_buffer.TreatControlCAsInput = previous_ctrl_c;
		}
	}

	private void Focus(bool yes)
	{
		if (IsYesFocused == yes) return;

		IsYesFocused = yes;
		RenderOptions();
	}

	#region Rendering

	private void RenderHeader()
	{
		StringBuilder sb = new();
		if (Title.HasValue)
			sb.Append(Title.Value.ToString()).Append('\n');

		sb.Append(Message.ToString()).Append('\n');
		_buffer.Write(sb.ToString());
	}

	/// <summary>
	/// Redraws the options line, and the description line below it when any option has a description.
	/// The cursor is always set to the start of the options line.
	/// </summary>
	private void RenderOptions()
	{
		(int yes_max, int no_max) = FitLabels();

		StringBuilder sb = new();
		sb.Append('\r')
		  .Append(ANSI.SEQUENCE.ERASE_ENTIRE_LINE)
		  .Append("> ");
		AppendOption(sb, Yes, IsYesFocused, yes_max);
		sb.Append("  ");
		AppendOption(sb, No, !IsYesFocused, no_max);

		if (HasDescriptions)
		{
			Label? description = (IsYesFocused ? Yes : No).Description;
			sb.Append('\n').Append(ANSI.SEQUENCE.ERASE_ENTIRE_LINE);
			if (description.HasValue)
				sb.Append("  ").Append(description.Value.ToString(Math.Max(1, PSUI.WindowSize.Width - 3)));
			sb.Append(ANSI.SEQUENCE.MoveCursorUp(1)).Append('\r');
		}

		_buffer.Write(sb.ToString());
	}

	/// <summary>
	/// The width available to each label so the options stay on one line because redrawing only erases
	/// a single line. A label shorter than its half leaves a ghost line of the remaining content.
	/// </summary>
	private (int YesMax, int NoMax) FitLabels()
	{
		int yes_width = Yes.Label.Text.VisualWidth();
		int no_width = No.Label.Text.VisualWidth();

		int available = PSUI.WindowSize.Width
						- 1 /* last column, terminals wrap when it is filled */
						- 4 /* "> " char and the gap between the options */
						- OptionChromeWidth(Yes)
						- OptionChromeWidth(No);

		if (yes_width + no_width <= available)
			return (yes_width, no_width);

		int yes_max = Math.Max(1, Math.Max(available / 2, available - no_width));
		int no_max = Math.Max(1, available - Math.Min(yes_width, yes_max));
		return (yes_max, no_max);
	}

	private static bool StartsWithHotKey(ConfirmOption option)
		=> char.ToLowerInvariant(option.Label.Text[0]) == option.HotKey;

	private static int OptionChromeWidth(ConfirmOption option)
		=> 2 /* padding */ + (StartsWithHotKey(option) ? 0 : 4 /* " (y)" */);

	/// <summary>
	/// Appends an option in its label's color, reversed when focused. The hotkey is underlined when
	/// it is the first character of the label, otherwise it is shown after the label: <c>Delete (y)</c>.
	/// </summary>
	private static void AppendOption(StringBuilder sb, ConfirmOption option, bool focused, int max_width)
	{
		Label label = option.Label;
		TextStyle style = focused ? label.Style | TextStyle.Reverse : label.Style;

		if (label.BackgroundColor.HasValue)
			sb.Append(ANSI.COLOR.Background(label.BackgroundColor.Value));
		if (label.ForegroundColor.HasValue)
			sb.Append(ANSI.COLOR.Foreground(label.ForegroundColor.Value));
		sb.Append(style.ToAnsi()).Append(' ');

		string text = label.Text.VisualWidth() <= max_width ? label.Text : label.Text.TruncateIf(max_width);
		if (StartsWithHotKey(option))
		{
			sb.Append(ANSI.SEQUENCE.UNDERLINE).Append(text[0]);
			if (!style.HasFlag(TextStyle.Underline))
				sb.Append(ANSI.SEQUENCE.RESET_UNDERLINE);
			sb.Append(text, 1, text.Length - 1);
		}
		else
			sb.Append(text).Append(" (").Append(option.HotKey).Append(')');

		sb.Append(' ').Append(ANSI.SEQUENCE.RESET);
	}

	/// <summary>
	/// Clears the interactive lines. When finished, the options line is replaced by <c>&gt; result</c>
	/// and the cursor moves to the next line, matching how Prompt-Input leaves its prompt.
	/// </summary>
	private void Finish(bool? result)
	{
		StringBuilder sb = new();
		sb.Append('\r').Append(ANSI.SEQUENCE.ERASE_ENTIRE_LINE);

		if (HasDescriptions)
			sb.Append('\n')
			  .Append(ANSI.SEQUENCE.ERASE_ENTIRE_LINE)
			  .Append(ANSI.SEQUENCE.MoveCursorUp(1))
			  .Append('\r');

		if (result.HasValue)
			sb.Append("> ").Append((result.Value ? Yes : No).Label.ToString()).Append('\n');

		_buffer.Write(sb.ToString());
	}

	#endregion
}
