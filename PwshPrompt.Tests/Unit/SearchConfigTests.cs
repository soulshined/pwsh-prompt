using System.Collections;
using System.Management.Automation;
using PwshPrompt.Configs;
using PwshPrompt.Consts;
using Xunit;

namespace PwshPrompt.Tests.Unit;

public class SearchConfigTests
{
	public class Defaults
	{
		[Fact]
		public void Null_hashtable_uses_defaults()
		{
			SearchConfig sc = SearchConfig.FromParameter(null, "Search");
			Assert.Equal('/', sc.Key);
			Assert.Equal(100, sc.Debounce);
			Assert.True(sc.Highlight);
			Assert.Equal(ANSI.COLOR.AMBER, sc.HighlightColor);
		}

		[Fact]
		public void Default_struct_uses_defaults()
		{
			SearchConfig sc = default;
			Assert.Equal('/', sc.Key);
			Assert.Equal(100, sc.Debounce);
			Assert.True(sc.Highlight);
		}

		[Fact]
		public void Empty_hashtable_uses_defaults()
		{
			SearchConfig sc = SearchConfig.FromParameter(new Hashtable(), "Search");
			Assert.Equal('/', sc.Key);
			Assert.Equal(100, sc.Debounce);
		}
	}

	public class Pass
	{
		[Fact]
		public void Key_from_string()
		{
			SearchConfig sc = SearchConfig.FromParameter(new Hashtable { { "Key", "f" } }, "Search");
			Assert.Equal('f', sc.Key);
		}

		[Fact]
		public void Key_from_char()
		{
			SearchConfig sc = SearchConfig.FromParameter(new Hashtable { { "key", 'f' } }, "Search");
			Assert.Equal('f', sc.Key);
		}

		[Fact]
		public void Debounce_zero_allowed()
		{
			SearchConfig sc = SearchConfig.FromParameter(new Hashtable { { "Debounce", 0 } }, "Search");
			Assert.Equal(0, sc.Debounce);
		}

		[Fact]
		public void Debounce_numeric_string_converted()
		{
			SearchConfig sc = SearchConfig.FromParameter(new Hashtable { { "Debounce", "250" } }, "Search");
			Assert.Equal(250, sc.Debounce);
		}

		[Fact]
		public void Highlight_false()
		{
			SearchConfig sc = SearchConfig.FromParameter(new Hashtable { { "HIGHLIGHT", false } }, "Search");
			Assert.False(sc.Highlight);
		}

		[Fact]
		public void HighlightColor_parsed()
		{
			SearchConfig sc = SearchConfig.FromParameter(
				new Hashtable { { "HighlightColor", new object[] { "Cyan", "0;255;255" } } }, "Search");
			Assert.Equal("14", sc.HighlightColor.Index);
			Assert.Equal("0;255;255", sc.HighlightColor.RGB);
		}
	}

	public class Fail
	{
		[Theory]
		[InlineData("")]
		[InlineData("ab")]
		[InlineData(" ")]
		[InlineData("5")]
		[InlineData("?")]
		public void Invalid_key_throws(string key)
		{
			Assert.Throws<PSArgumentException>(() =>
				SearchConfig.FromParameter(new Hashtable { { "Key", key } }, "Search"));
		}

		[Fact]
		public void Non_string_key_throws()
		{
			Assert.Throws<PSArgumentException>(() =>
				SearchConfig.FromParameter(new Hashtable { { "Key", 1 } }, "Search"));
		}

		[Theory]
		[InlineData(-1)]
		[InlineData("abc")]
		[InlineData(true)]
		public void Invalid_debounce_throws(object debounce)
		{
			Assert.Throws<PSArgumentException>(() =>
				SearchConfig.FromParameter(new Hashtable { { "Debounce", debounce } }, "Search"));
		}

		[Fact]
		public void Non_bool_highlight_throws()
		{
			Assert.Throws<PSArgumentException>(() =>
				SearchConfig.FromParameter(new Hashtable { { "Highlight", "yes" } }, "Search"));
		}

		[Fact]
		public void Invalid_highlight_color_throws()
		{
			Assert.Throws<PSArgumentException>(() =>
				SearchConfig.FromParameter(new Hashtable { { "HighlightColor", "Red" } }, "Search"));
		}

		[Fact]
		public void Unknown_key_throws()
		{
			Assert.Throws<PSArgumentException>(() =>
				SearchConfig.FromParameter(new Hashtable { { "Filter", true } }, "Search"));
		}
	}
}
