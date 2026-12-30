using System.Management.Automation;
using PwshPrompt.Consts;
using PwshPrompt.Enums;
using PwshPrompt.IO;
using PwshPrompt.IO.Confirm;
using PwshPrompt.Types;
using PwshPrompt.Utils;

namespace PwshPrompt.Cmdlets;

/// <summary>
/// <para>Prompts the user with a yes/no question and outputs a <c>[bool]</c>.</para>
///
/// <para>The options are rendered side by side with the current item highlighted. The user changes the
/// selection with the Left/Right arrow keys or the option hotkeys (<c>y</c>/<c>n</c> by default) and confirms
/// with Enter. Hotkeys only move the selections. Enter is always required.</para>
///
/// <para><b>Hotkeys:</b> each option's hotkey is the first letter (or digit) of its label, so
/// <c>-YesLabel Delete -NoLabel Keep</c> uses <c>d</c>/<c>k</c>. When a label does not start with a letter
/// or digit, or both labels start with the same character, the hotkeys fall back to <c>y</c>/<c>n</c>.</para>
///
/// <para>Option labels and descriptions are shown on a single line. Line breaks are replaced with spaces and
/// text that does not fit the terminal is truncated.</para>
///
/// <para><b>Cancelling:</b> Escape outputs <c>$false</c>, regardless of <c>-Default</c> or the highlighted
/// option. Ctrl-C stops the pipeline.</para>
///
/// <para><b>Terminating errors:</b></para>
/// <list type="bullet">
/// <item><description><c>ParameterDefinitionError</c> - a parameter was defined incorrectly by the caller
/// (<c>-Message</c>, <c>-Title</c>, a label or a description is not a string or hashtable, or a label has
/// no text). These represent developer mistakes.</description></item>
/// <item><description><c>NonInteractiveTerminal</c> - no interactive terminal is attached and
/// <c>-Default</c> was not passed explicitly.</description></item>
/// </list>
/// </summary>
/// <example>
/// <code>if (Prompt-Confirm "Continue?") { ... }</code>
/// <para>Asks a yes/no question. No is highlighted until the user changes it.</para>
/// </example>
/// <example>
/// <code>Prompt-Confirm "Overwrite existing config?" -Default Yes</code>
/// <para>Starts with Yes highlighted, so pressing Enter returns yes.</para>
/// </example>
/// <example>
/// <code>Prompt-Confirm "Drop the production database?" -Title "Danger" -YesLabel Drop -NoLabel Cancel -Danger `
///   -YesDescription "All tables and data are permanently deleted. This action can not be undone." `
///   -NoDescription "Nothing is changed"</code>
/// <para>Custom labels with hotkeys <c>d</c>/<c>c</c>, a red 'Drop' option and a description under the focused option.</para>
/// </example>
/// <example>
/// <code>Prompt-Confirm "Delete ${File}?" -Force:$Force</code>
/// <para>Outputs <c>$true</c> without prompting when the caller passes <c>-Force</c>.</para>
/// </example>
/// <example>
/// <code>foreach ($File in $Files) {
///   if (Prompt-Confirm "Delete ${File}?") { Remove-Item $File }
/// }</code>
/// <para>Escape counts as 'no' and the loop continues with the next file. Ctrl-C stops the loop.</para>
/// </example>
[Cmdlet("Prompt", "Confirm", HelpUri = "https://github.com/soulshined/pwsh-prompt/wiki/Prompt-Confirm")]
[OutputType(typeof(bool))]
public class PromptConfirmCmdlet : PSCmdlet
{
	/// <summary>
	/// <para>The question to display to the user. Accepts a <see cref="Label"/> configuration:
	/// a plain string or a hashtable.</para>
	///
	/// <para>An invalid type (neither string nor hashtable) throws a terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Position = 0, Mandatory = true, ValueFromPipeline = true,
		HelpMessage = "The question to prompt. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object Message { get; set; } = null!;

	/// <summary>
	/// <para>Optional title displayed above the question. Defaults to bold styling.
	/// Accepts a <see cref="Label"/> configuration: a plain string or a hashtable.</para>
	///
	/// <para>An invalid type (neither string nor hashtable) throws a terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Title displayed above the question. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object? Title { get; set; }

	/// <summary>
	/// <para>The item highlighted when the prompt first appears. Defaults to <c>No</c>.</para>
	///
	/// <para>Without an interactive terminal, an explicitly passed <c>-Default</c> is output without prompting.</para>
	/// </summary>
	[Parameter(Mandatory = false, HelpMessage = "Option highlighted initially (Yes or No). Defaults to No.")]
	[ValidateSet("Yes", "No")]
	public string Default { get; set; } = "No";

	/// <summary>
	/// <para>Display text for the yes option. Defaults to <c>Yes</c>. Accepts a <see cref="Label"/>
	/// configuration: a plain string or a hashtable. The first character of the text is the option's hotkey.</para>
	///
	/// <para>An invalid type or an empty <c>Text</c> throws a terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Display text for the yes option. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object? YesLabel { get; set; }

	/// <summary>
	/// <para>Display text for the no option. Defaults to <c>No</c>. Accepts a <see cref="Label"/>
	/// configuration: a plain string or a hashtable. The first character of the text is the option's hotkey.</para>
	///
	/// <para>An invalid type or an empty <c>Text</c> throws a terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Display text for the no option. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object? NoLabel { get; set; }

	/// <summary>
	/// Description shown dimmed below the options while the yes option is highlighted.
	/// Accepts a <see cref="Label"/> configuration: a plain string or a hashtable.
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Description shown while the yes option is highlighted. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object? YesDescription { get; set; }

	/// <summary>
	/// Description shown dimmed below the options while the no option is highlighted.
	/// Accepts a <see cref="Label"/> configuration: a plain string or a hashtable.
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Description shown while the no option is highlighted. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object? NoDescription { get; set; }

	/// <summary>
	/// Styles the yes option in red to identify a destructive action. Styling only. The initial item is
	/// still decided by <c>-Default</c>. A <c>-YesLabel</c> hashtable keeps its own colors.
	/// </summary>
	[Parameter(Mandatory = false, HelpMessage = "Style the yes option in red for destructive actions. Does not change -Default.")]
	public SwitchParameter Danger { get; set; }

	/// <summary>
	/// Outputs <c>$true</c> without prompting.
	/// </summary>
	[Parameter(Mandatory = false, HelpMessage = "Output $true without prompting.")]
	public SwitchParameter Force { get; set; }

	internal static Func<IBuffer> CreateBuffer { get; set; } = static () => new PwshPrompt.IO.Buffer();

	private Label _messageLabel;
	private Label? _titleLabel;
	private ConfirmOption _yes;
	private ConfirmOption _no;
	private bool _defaultYes;

	/// <inheritdoc />
	protected override void ProcessRecord()
	{
		ResolveParameters();

		if (Force)
		{
			WriteObject(true);
			return;
		}

		IBuffer buffer = CreateBuffer();
		if (buffer.IsInputRedirected)
		{
			WriteNonInteractiveResult();
			return;
		}

		bool? result = null;
		try
		{
			result = new ConfirmPrompt(
				_messageLabel,
				_titleLabel,
				_yes,
				_no,
				_defaultYes,
				Host.UI.RawUI,
				buffer).Run();
		}
		catch (InvalidOperationException)
		{
			WriteNonInteractiveResult();
			return;
		}

		WriteObject(result ?? false);
	}

	/// <summary>
	/// Resolves the label parameters and hotkeys. Runs per record rather than in <c>BeginProcessing</c>
	/// because <c>-Message</c> is not bound yet there when it comes from the pipeline.
	/// </summary>
	private void ResolveParameters()
	{
		_defaultYes = string.Equals(Default, "Yes", StringComparison.OrdinalIgnoreCase);

		try
		{
			if (Title is not null)
				_titleLabel = Label.FromParameter(Host.UI.RawUI, null, Title, nameof(Title), TextStyle.Bold);

			_messageLabel = Label.FromParameter(Host.UI.RawUI, null, Message, nameof(Message));

			Label yes_label = ResolveOptionLabel(YesLabel, "Yes", nameof(YesLabel));
			Label no_label = ResolveOptionLabel(NoLabel, "No", nameof(NoLabel));

			if (Danger && Label.Unwrap(YesLabel) is not System.Collections.Hashtable)
				yes_label.ForegroundColor = AnsiColor.From(ConsoleColor.Red);

			char yes_key = ResolveHotKey(yes_label.Text, 'y');
			char no_key = ResolveHotKey(no_label.Text, 'n');
			if (yes_key == no_key)
				(yes_key, no_key) = ('y', 'n');

			_yes = new ConfirmOption(yes_label, yes_key, ResolveDescription(YesDescription, nameof(YesDescription)));
			_no = new ConfirmOption(no_label, no_key, ResolveDescription(NoDescription, nameof(NoDescription)));
		}
		catch (PSArgumentException ex)
		{
			ThrowTerminatingError(new ErrorRecord(
				ex,
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				ex.ParamName));
		}
	}

	/// <summary>
	/// Outputs <c>-Default</c> when it was passed explicitly, otherwise throws a terminating <c>NonInteractiveTerminal</c> error.
	/// </summary>
	private void WriteNonInteractiveResult()
	{
		if (MyInvocation.BoundParameters.ContainsKey(nameof(Default)))
		{
			WriteObject(_defaultYes);
			return;
		}

		ThrowTerminatingError(new ErrorRecord(
			new InvalidOperationException("Prompt-Confirm requires an interactive terminal. Pass -Default or -Force to return without one"),
			"NonInteractiveTerminal",
			ErrorCategory.ResourceUnavailable,
			null));
	}

	private Label ResolveOptionLabel(object? value, string fallback, string parameter_name)
	{
		Label label = Label.FromParameter(Host.UI.RawUI, null, value ?? fallback, parameter_name);
		if (string.IsNullOrWhiteSpace(label.Text))
			throw new PSArgumentException($"{parameter_name} text cannot be empty", parameter_name);

		return label with { Text = label.Text.CollapseNewlines() };
	}

	private Label? ResolveDescription(object? value, string parameter_name)
	{
		if (value is null) return null;

		Label label = Label.FromParameter(Host.UI.RawUI, null, value, parameter_name, TextStyle.Dim);
		return label with { Text = label.Text.CollapseNewlines() };
	}

	private static char ResolveHotKey(string text, char fallback)
	{
		return char.IsLetterOrDigit(text[0]) ? char.ToLowerInvariant(text[0]) : fallback;
	}
}
