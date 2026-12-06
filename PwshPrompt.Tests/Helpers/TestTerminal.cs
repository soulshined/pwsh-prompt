using System.Globalization;
using System.Text.RegularExpressions;
using PwshPrompt.Utils;

namespace PwshPrompt.Tests.Helpers;

/// <summary>
/// Minimal terminal emulator that replays written output, including automatic line wrapping, so tests
/// can assert on what is actually visible. The screen height is unbounded, so scrolling is not emulated.
/// </summary>
internal sealed class TestTerminal
{
	private static readonly Regex CSI = new(@"\G\x1b\[(\??)([\d;]*)([A-Za-z])", RegexOptions.Compiled);

	private readonly int _width;
	private readonly List<string[]> _rows = new();
	private int _row;
	private int _column;
	private string _last_element = " ";

	public TestTerminal(int width) => _width = width;

	public IReadOnlyList<string> Lines => _rows.Select(r => string.Concat(r).TrimEnd()).ToList();
	public IReadOnlyList<string> VisibleLines => Lines.Where(l => l.Length > 0).ToList();

	/// <summary>Replays everything written to the buffer, except the last <paramref name="skip_last"/> writes.</summary>
	public static TestTerminal Replay(TestBuffer buffer, int width, int skip_last = 0)
	{
		TestTerminal terminal = new(width);
		foreach (string text in buffer.Written.Take(buffer.Written.Count - skip_last))
			terminal.Write(text);
		return terminal;
	}

	public void Write(string text)
	{
		int i = 0;
		while (i < text.Length)
		{
			Match match = CSI.Match(text, i);
			if (match.Success)
			{
				if (match.Groups[1].Length == 0)
					Execute(match.Groups[3].Value[0], match.Groups[2].Value);
				i += match.Length;
				continue;
			}

			string element = StringInfo.GetNextTextElement(text, i);
			i += element.Length;

			if (element[0] is '\r' or '\n')
			{
				_column = 0;
				if (element[^1] == '\n')
					_row++;
				continue;
			}

			Put(element);
		}
	}

	private void Execute(char command, string arguments)
	{
		int count = int.TryParse(arguments, out int parsed) ? parsed : 1;
		switch (command)
		{
			case 'm':
				break;
			case 'A':
				_row = Math.Max(0, _row - count);
				break;
			case 'B':
				_row += count;
				break;
			case 'b':
				for (int i = 0; i < count; i++)
					Put(_last_element);
				break;
			case 'K' when arguments == "2":
				Array.Fill(Row(), " ");
				break;
			default:
				throw new NotSupportedException($"CSI {arguments}{command} is not emulated");
		}
	}

	private void Put(string element)
	{
		_last_element = element;
		int width = Math.Max(1, element.VisualWidth());
		if (_column + width > _width)
		{
			_row++;
			_column = 0;
		}

		string[] row = Row();
		row[_column] = element;
		for (int i = 1; i < width; i++)
			row[_column + i] = "";
		_column += width;
	}

	private string[] Row()
	{
		while (_rows.Count <= _row)
			_rows.Add(Enumerable.Repeat(" ", _width).ToArray());
		return _rows[_row];
	}
}
