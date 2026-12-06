using System.Collections;
using System.Management.Automation;
using PwshPrompt.Consts;

namespace PwshPrompt.Configs;

/// <summary>
/// <para>Configures the fuzzy search in <c>Prompt-Choice</c>. Search is always available this
/// configuration only changes how it behaves.</para>
///
/// <para>Hashtable keys (case-insensitive):</para>
/// <list type="bullet">
/// <item><description><c>Key</c> (<c>[string]</c>, default <c>/</c>) - single character that starts a search. Must not be whitespace, a digit, or <c>?</c>.</description></item>
/// <item><description><c>Debounce</c> (<c>[int]</c>, default <c>100</c>) - milliseconds to wait after the last keystroke before the item list is redrawn. <c>0</c> redraws on every keystroke.</description></item>
/// <item><description><c>Highlight</c> (<c>[bool]</c>, default <c>$true</c>) - highlight the matched characters in each item.</description></item>
/// <item><description><c>HighlightColor</c> (<c>[string, string]</c>) - foreground color of the highlighted characters.</description></item>
/// </list>
/// </summary>
internal readonly struct SearchConfig {
	internal const char DEFAULT_KEY = '/';
	internal const int DEFAULT_DEBOUNCE = 100;

	private readonly char? _key;
	private readonly int? _debounce;
	private readonly bool? _highlight;
	private readonly AnsiColor? _highlightColor;

	private SearchConfig(char? key, int? debounce, bool? highlight, AnsiColor? highlight_color) {
		_key = key;
		_debounce = debounce;
		_highlight = highlight;
		_highlightColor = highlight_color;
	}

	internal char Key => _key ?? DEFAULT_KEY;
	internal int Debounce => _debounce ?? DEFAULT_DEBOUNCE;
	internal bool Highlight => _highlight ?? true;
	internal AnsiColor HighlightColor => _highlightColor ?? ANSI.COLOR.AMBER;

	internal static SearchConfig FromParameter(Hashtable? ht, string parameter_name) {
		if (ht is null)
			return new SearchConfig(null, null, null, null);

		char? key = null;
		int? debounce = null;
		bool? highlight = null;
		AnsiColor? highlight_color = null;

		foreach (DictionaryEntry entry in ht) {
			string? entry_key = entry.Key.ToString();
			if (entry_key is null) continue;

			object? value = entry.Value is PSObject pso ? pso.BaseObject : entry.Value;

			if (string.Equals(entry_key, "Key", StringComparison.OrdinalIgnoreCase))
				key = ParseKey(value, parameter_name);
			else if (string.Equals(entry_key, "Debounce", StringComparison.OrdinalIgnoreCase))
				debounce = ParseDebounce(value, parameter_name);
			else if (string.Equals(entry_key, "Highlight", StringComparison.OrdinalIgnoreCase))
				highlight = value is bool b
					? b
					: throw new PSArgumentException($"{parameter_name}.Highlight must be $true or $false.", parameter_name);
			else if (string.Equals(entry_key, "HighlightColor", StringComparison.OrdinalIgnoreCase))
				highlight_color = AnsiColor.Parse(value, "HighlightColor");
			else
				throw new PSArgumentException(
					$"Unknown key '{entry_key}' in {parameter_name} hashtable. Valid keys: Key, Debounce, Highlight, HighlightColor",
					parameter_name);
		}

		return new SearchConfig(key, debounce, highlight, highlight_color);
	}

	private static char ParseKey(object? value, string parameter_name) {
		char? key = value switch {
			char c => c,
			string { Length: 1 } s => s[0],
			_ => null
		};

		if (key is null)
			throw new PSArgumentException($"{parameter_name}.Key must be a single character.", parameter_name);

		char ch = key.Value;
		if (char.IsWhiteSpace(ch) || char.IsControl(ch) || char.IsDigit(ch) || ch == '?')
			throw new PSArgumentException(
				$"{parameter_name}.Key '{ch}' is not allowed. Whitespace, digits and '?' are reserved by the picker.",
				parameter_name);

		return ch;
	}

	private static int ParseDebounce(object? value, string parameter_name) {
		if (value is bool || !LanguagePrimitives.TryConvertTo(value, out int debounce) || debounce < 0)
			throw new PSArgumentException(
				$"{parameter_name}.Debounce must be a non-negative number of milliseconds.", parameter_name);

		return debounce;
	}
}
