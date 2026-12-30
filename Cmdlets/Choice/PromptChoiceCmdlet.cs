using System.Collections;
using System.Management.Automation;
using PwshPrompt.IO;
using PwshPrompt.IO.Choice;
using PwshPrompt.Configs;
using PwshPrompt.Enums;
using PwshPrompt.Types;
using PwshPrompt.Consts;
using PwshPrompt.Utils;

namespace PwshPrompt.Cmdlets;

/// <summary>
/// <para>Prompts the user to select one or more items from an interactive picker.</para>
///
/// <para>Choices are rendered as a navigable list in the terminal. The user selects via arrow keys,
/// digit keys (1-based page-relative), or hotkeys defined on individual items. When
/// <c>-Multiple</c> is set, the user may toggle multiple selections before confirming with Enter.</para>
///
/// <para>Pressing <c>/</c> starts a fuzzy search that narrows the choices as the user types. See
/// <c>-Search</c> to change the key, the redraw debounce, or match highlighting.</para>
///
/// <para><b>Output:</b> An <c>int[]</c> of 0-based indices into the original <c>-Choices</c> array,
/// or <c>$null</c> when the user cancels with Escape. Ctrl-C stops the pipeline.</para>
///
/// <para><b>Terminating errors:</b></para>
/// <list type="bullet">
/// <item><description><c>ParameterDefinitionError</c> — a parameter was defined incorrectly by the caller
/// (mixed non-hashtable element types in <c>-Choices</c>, missing <c>Value</c> key in a hashtable
/// choice, unknown key in a hashtable choice, <c>-Message</c> or <c>-Title</c> is not a string or
/// hashtable, <c>-Message</c> text exceeds 228 characters, <c>-Default</c> index is out of range,
/// unknown key in <c>-AlternateBuffer</c>, unknown key or invalid value in <c>-Search</c>, a choice
/// <c>HotKey</c> equal to the search key). These represent developer mistakes and are thrown
/// before the picker is shown.</description></item>
/// <item><description><c>NonInteractiveTerminal</c> — the cmdlet requires an interactive terminal
/// (a real console with <c>Console.KeyAvailable</c> support) but none is attached. Thrown
/// when the picker starts.</description></item>
/// </list>
///
/// <para><b>Non-terminating errors:</b> None. All errors are terminating.</para>
///
/// <para><b>Color format:</b> See <see cref="AnsiColor"/> for the color tuple format used by all
/// <c>ForegroundColor</c>/<c>fg</c> and <c>BackgroundColor</c>/<c>bg</c> keys.</para>
///
/// <para><b>Style format:</b> See <see cref="TextStyle"/> for the valid text decoration flags.</para>
///
/// <para><b>Label format:</b> See <see cref="Label"/> for the hashtable format used by
/// <c>-Message</c>, <c>-Title</c>, and nested item/pagination configs.</para>
///
/// <para><b>Buffer configuration:</b> See <see cref="BufferConfig"/>, <see cref="BorderConfig"/>,
/// <see cref="ItemConfig"/>, and <see cref="PaginationConfig"/> for the <c>-AlternateBuffer</c>
/// hashtable schema.</para>
/// </summary>
/// <example>
/// <code>Prompt-Choice @("Red", "Green", "Blue") "Pick a color"</code>
/// <para>Presents a single-select picker. Returns the selected index (e.g. <c>@(1)</c> for "Green").</para>
/// </example>
/// <example>
/// <code>$items = @(
///   @{ Value = "dev"; Description = "Development"; HotKey = "d" },
///   @{ Value = "staging"; HotKey = "s" },
///   @{ Value = "prod"; Description = "Production"; HotKey = "p" }
/// )
/// Prompt-Choice $items "Deploy to:" -Multiple</code>
/// <para>Presents a multi-select picker with hotkeys and descriptions.</para>
/// </example>
/// <example>
/// <code>$dbs = @(
///   @{ Value = "Redis"; HelpMessage = "Fast in-memory cache"; Description = "In-memory key-value store.`nSupports pub/sub, streams, and sorted sets." },
///   @{ Value = "PostgreSQL"; HelpMessage = "Relational DB"; Description = "Advanced open-source relational database.`nFull SQL compliance with JSONB and range types." },
///   @{ Value = "MongoDB"; HelpMessage = "Document store" }
/// )
/// Prompt-Choice $dbs "Pick a database"</code>
/// <para>Items with HelpMessage show it dimmed inline (or in the status bar if too long). Press F1 to view items with descriptions to view the full description.</para>
/// </example>
/// <example>
/// <code>Prompt-Choice @("A","B","C") "Choose" -Default 2 -CycleMode Cycle</code>
/// <para>Pre-selects index 2 ("C") and wraps navigation within the current page.</para>
/// </example>
/// <example>
/// <code>Prompt-Choice @("One","Two","Three") "Select" -AlternateBuffer @{}</code>
/// <para>Renders the picker in the alternate screen buffer with default styling.</para>
/// </example>
/// <example>
/// <code>Prompt-Choice @("Alpha","Beta","Gamma") "Pick one" -AlternateBuffer @{
///   fg = @("White", "255;255;255")
///   bg = @("DarkBlue", "0;0;139")
///   Border = @{
///     hs = "═"; vs = "║"
///     tl = "╔"; tr = "╗"
///     bl = "╚"; br = "╝"
///     Color = @("Cyan", "0;255;255")
///   }
/// }</code>
/// <para>Renders in the alternate screen buffer with custom colors and double-line box-drawing border.</para>
/// </example>
/// <example>
/// <code>$verbs = (Get-Verb).Verb
/// Prompt-Choice $verbs "Pick a verb" -Search @{
///   Key = "s"
///   Debounce = 200
///   HighlightColor = @("Cyan", "0;255;255")
/// }</code>
/// <para>Press <c>s</c> and type (e.g. <c>cnv</c> for Convert, ConvertFrom and ConvertTo) to narrow a long list. The list redraws 200ms after the last keystroke and matched characters are shown in cyan.</para>
/// </example>
[Cmdlet("Prompt", "Choice", HelpUri = "https://github.com/soulshined/pwsh-prompt/wiki/Prompt-Choice")]
[OutputType(typeof(int[]))]
public class PromptChoiceCmdlet : PSCmdlet
{

	/// <summary>
	/// <para>The list of choices to present to the user. Must contain at least one element.</para>
	///
	/// <para>Accepts an array of any object type. All non-hashtable elements must share the same type;
	/// mixing different non-hashtable types (e.g. strings and integers) throws a terminating
	/// <c>ParameterDefinitionError</c>. Hashtable elements may be freely intermixed with any
	/// non-hashtable type.</para>
	///
	/// <para>Hashtable elements are parsed into <c>Item</c> structs. Valid keys (case-insensitive):</para>
	/// <list type="bullet">
	/// <item><description><c>Value</c> (required) — the display text for the choice.</description></item>
	/// <item><description><c>Description</c> (alias <c>desc</c>) — full description text. The first line is shown as a dimmed preview under the focused item. Press F1 to open a scrollable details view of the complete description. Supports multi-line text (<c>`n</c> in PowerShell).</description></item>
	/// <item><description><c>HotKey</c> (alias <c>hk</c>) — a single character that selects this choice when pressed.</description></item>
	/// <item><description><c>HelpMessage</c> (alias <c>help</c>) — short help text shown dimmed inline next to the item when space permits; otherwise displayed in italic in the status bar above the legend.</description></item>
	/// <item><description><c>Style</c> — text style (see <see cref="TextStyle"/>).</description></item>
	/// <item><description><c>ForegroundColor</c> (alias <c>fg</c>) — foreground color (see <see cref="AnsiColor"/>).</description></item>
	/// <item><description><c>BackgroundColor</c> (alias <c>bg</c>) — background color (see <see cref="AnsiColor"/>).</description></item>
	/// </list>
	///
	/// <para>A hashtable missing the <c>Value</c> key, or containing an unknown key, throws a
	/// terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Position = 0, Mandatory = true, ValueFromPipeline = true,
		HelpMessage = "Array of choices to present. Must not be empty")]
	[ValidateNotNullOrEmpty]
	public object[] Choices { get; set; } = null!;

	/// <summary>
	/// <para>The prompt message displayed above the choice list. Accepts a <see cref="Label"/>
	/// configuration: a plain string or a hashtable.</para>
	///
	/// <para>The resolved text must not exceed 228 characters (3 lines × 76 columns). Exceeding this
	/// limit throws a terminating <c>ParameterDefinitionError</c>.</para>
	///
	/// <para>An invalid type (neither string nor hashtable) throws a terminating
	/// <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Position = 1, Mandatory = true,
		HelpMessage = "The prompt message. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object Message { get; set; } = null!;

	/// <summary>
	/// <para>Optional title displayed above the prompt message. When using the inline renderer,
	/// the title defaults to a snow-white foreground with bold styling.</para>
	///
	/// <para>Accepts a <see cref="Label"/> configuration: a plain string or a hashtable.</para>
	///
	/// <para>An invalid type (neither string nor hashtable) throws a terminating
	/// <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Title displayed above the prompt. Accepts a Label configuration: a string or hashtable. See `about_Label`.")]
	[ValidateNotNullOrWhiteSpace]
	public object? Title { get; set; }

	/// <summary>
	/// <para>The 0-based index into <c>-Choices</c> to pre-select when the picker appears.
	/// Defaults to <c>0</c> (the first item).</para>
	///
	/// <para>Must be non-negative (enforced by <c>[ValidateRange]</c>) and less than the number of
	/// choices. An out-of-range value throws a terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Mandatory = false, HelpMessage = "0-based index of the initially selected choice. Must be less than the number of choices.")]
	[ValidateRange(0, int.MaxValue)]
	public int Default { get; set; } = 0;

	/// <summary>
	/// <para>Arrow-key boundary behavior when the cursor reaches the top or bottom of a page.
	/// Valid <see cref="CycleMode"/> values:</para>
	/// <list type="bullet">
	/// <item><description><c>Next</c> (default) — advances to the next or previous page.</description></item>
	/// <item><description><c>Cycle</c> — wraps around within the current page.</description></item>
	/// <item><description><c>Stop</c> — halts at the boundary; no movement.</description></item>
	/// </list>
	/// </summary>
	[Parameter(Mandatory = false, HelpMessage = "Arrow-key boundary behavior: Next, Cycle, or Stop")]
	public CycleMode CycleMode { get; set; } = CycleMode.Next;

	/// <summary>
	/// When set, the user may toggle multiple selections (with Space or hotkeys) before confirming
	/// with Enter. The output array contains all selected indices.
	/// </summary>
	[Parameter(Mandatory = false, HelpMessage = "Allow multi-select. Users toggle choices with Space and confirm with Enter.")]
	public SwitchParameter Multiple { get; set; }

	/// <summary>
	/// <para>Renders the picker in the terminal's alternate screen buffer instead of inline.
	/// Pass an empty hashtable <c>@{}</c> for default appearance, or customize.
	/// See <see cref="BufferConfig"/> for the full hashtable schema.</para>
	///
	/// <para>Hashtable keys (case-insensitive):</para>
	/// <list type="bullet">
	/// <item><description><c>ForegroundColor</c> / <c>fg</c> — base foreground color (see <see cref="AnsiColor"/>).</description></item>
	/// <item><description><c>BackgroundColor</c> / <c>bg</c> — base background color (see <see cref="AnsiColor"/>).</description></item>
	/// <item><description><c>Border</c> — border characters and color (see <see cref="BorderConfig"/>).</description></item>
	/// <item><description><c>Item</c> — item appearance and multi-select indicators (see <see cref="ItemConfig"/>).</description></item>
	/// <item><description><c>Pagination</c> — pagination indicator labels (see <see cref="PaginationConfig"/>).</description></item>
	/// </list>
	///
	/// <para>An unknown key throws a terminating <c>ParameterDefinitionError</c>.</para>
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Alternate buffer appearance. `@{}` for defaults. See `about_BufferConfig`.")]
	public Hashtable? AlternateBuffer { get; set; }

	/// <summary>
	/// <para>Configures fuzzy search. Search is always available this is strictly for behavior customization.
	/// Press the search key (<c>/</c> by default) and type to narrow the choices.
	/// Matching is done against each choice's <c>Value</c> text. The typed characters must appear
	/// in order but not necessarily next to each other, and results are ranked best match first.
	/// Case is ignored unless the query contains an uppercase character.
	/// See <see cref="SearchConfig"/> for the full hashtable schema.</para>
	///
	/// <para>While typing, every key goes to the query. <c>Enter</c> confirms the search and returns use to
	/// navigating the results, <c>Backspace</c> deletes a character, and <c>Esc</c> clears the search.
	/// With a confirmed search, <c>Esc</c> clears the search first and cancels the prompt on the next press.
	/// Selections made in multi-select mode are kept while the search changes.
	/// The output always holds indices into the original <c>-Choices</c> array.</para>
	///
	/// <para>Hashtable keys (case-insensitive):</para>
	/// <list type="bullet">
	/// <item><description><c>Key</c> - single character that starts a search. Default <c>/</c>. Whitespace, digits and <c>?</c> are not allowed.</description></item>
	/// <item><description><c>Debounce</c> - milliseconds to wait after the last keystroke before redrawing the choices. Default <c>100</c>; <c>0</c> redraws on every keystroke.</description></item>
	/// <item><description><c>Highlight</c> - <c>$true</c> (default) or <c>$false</c> to highlight the matched characters.</description></item>
	/// <item><description><c>HighlightColor</c> - foreground color of the highlighted characters (see <see cref="AnsiColor"/>).</description></item>
	/// </list>
	///
	/// <para>An unknown key or invalid value throws a terminating <c>ParameterDefinitionError</c>, as does
	/// a choice whose <c>HotKey</c> is the search key.</para>
	/// </summary>
	[Parameter(Mandatory = false,
		HelpMessage = "Fuzzy search configuration: Key, Debounce, Highlight, HighlightColor. See `about_SearchConfig`.")]
	public Hashtable? Search { get; set; }

	internal static Func<IBuffer> CreateBuffer { get; set; } = static () => new PwshPrompt.IO.Buffer();

	private readonly List<object> _collectedChoices = new();
	private Types.Items _choices;
	private Label _messageLabel;
	private Label? _titleLabel;
	private BufferConfig? _bufferConfig;
	private SearchConfig _searchConfig;

	/// <inheritdoc />
	protected override void BeginProcessing()
	{
		try
		{
			if (AlternateBuffer is not null)
				_bufferConfig = BufferConfig.FromParameter(AlternateBuffer, nameof(AlternateBuffer), Host.UI.RawUI);

			_messageLabel = Label.FromParameter(Host.UI.RawUI, _bufferConfig, Message, nameof(Message));

			if (Title is not null) {
				_titleLabel = Label.FromParameter(Host.UI.RawUI, _bufferConfig, Title, nameof(Title), TextStyle.Bold);

				if (_bufferConfig is null || Label.Unwrap(Title) is string) {
					Label label = _titleLabel.Value;
					label.ForegroundColor = ANSI.COLOR.SNOW;
					_titleLabel = label;
				}
			}

			if (_bufferConfig is null || Label.Unwrap(Message) is string) {
				Label label = _messageLabel;
				label.ForegroundColor = ANSI.COLOR.SNOW;
				_messageLabel = label;
			}
		}
		catch (PSArgumentException ex)
		{
			ThrowTerminatingError(new ErrorRecord(
				ex,
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				ex.ParamName == nameof(Message) ? Message : ex.ParamName == nameof(Title) ? Title : AlternateBuffer));
		}

		if (_messageLabel.Text.VisualWidth() > 76 * 3)
		{
			ThrowTerminatingError(new ErrorRecord(
				new PSArgumentException(
					"Message text exceeds the maximum allowed length of 228 characters.",
					nameof(Message)),
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				Message));
		}

		try
		{
			_searchConfig = SearchConfig.FromParameter(Search, nameof(Search));
		}
		catch (PSArgumentException ex)
		{
			ThrowTerminatingError(new ErrorRecord(
				ex,
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				Search));
		}
	}

	/// <summary>
	/// Collects the choices only. The picker runs in <see cref="EndProcessing"/> once every choice is known
	/// </summary>
	protected override void ProcessRecord()
	{
		_collectedChoices.AddRange(Choices);
	}

	/// <inheritdoc />
	protected override void EndProcessing()
	{
		object[] choices = _collectedChoices.ToArray();

		try
		{
			_choices = Types.Items.FromParameter(choices, nameof(Choices));
		}
		catch (PSArgumentException ex)
		{
			ThrowTerminatingError(new ErrorRecord(
				ex,
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				choices));
		}

		if (Default >= _choices.Count)
		{
			ThrowTerminatingError(new ErrorRecord(
				new PSArgumentException(
					$"Default index {Default} is out of range. Must be less than {_choices.Count}",
					nameof(Default)),
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				Default));
		}

		for (int i = 0; i < _choices.Count; i++)
		{
			if (_choices[i].HotKey != _searchConfig.Key)
				continue;

			ThrowTerminatingError(new ErrorRecord(
				new PSArgumentException(
					$"Choice at index {i} uses HotKey '{_searchConfig.Key}', which is the search key. Use a different HotKey or set another search key with -Search @{{ Key = '...' }}",
					nameof(Choices)),
				"ParameterDefinitionError",
				ErrorCategory.InvalidArgument,
				choices[i]));
		}

		try
		{
			Picker selector = new(
				_choices.ToArray(),
				_messageLabel,
				_titleLabel,
				CycleMode,
				_bufferConfig,
				Default,
				Multiple.IsPresent,
				Host.UI.RawUI,
				CreateBuffer(),
				_searchConfig);

			int[]? result = selector.Run();
			if (result != null)
				WriteObject(result);
		}
		catch (InvalidOperationException)
		{
			ThrowTerminatingError(new ErrorRecord(
				new InvalidOperationException("Prompt-Choice requires an interactive terminal"),
				"NonInteractiveTerminal",
				ErrorCategory.ResourceUnavailable,
				null));
		}
	}
}
