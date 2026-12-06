using PwshPrompt.Utils;
using Xunit;

namespace PwshPrompt.Tests.Unit;

public class FuzzyMatcherTests
{
	public class Matching
	{
		[Fact]
		public void Empty_query_matches_with_no_positions()
		{
			FuzzyMatch? match = FuzzyMatcher.Match("", "anything");
			Assert.NotNull(match);
			Assert.Empty(match.Value.Positions);
		}

		[Fact]
		public void Subsequence_matches()
		{
			FuzzyMatch? match = FuzzyMatcher.Match("pgs", "PostgreSQL");
			Assert.NotNull(match);
		}

		[Fact]
		public void Out_of_order_characters_do_not_match()
		{
			Assert.Null(FuzzyMatcher.Match("sgp", "PostgreSQL"));
		}

		[Fact]
		public void Missing_character_does_not_match()
		{
			Assert.Null(FuzzyMatcher.Match("redx", "Redis"));
		}

		[Fact]
		public void Query_longer_than_text_does_not_match()
		{
			Assert.Null(FuzzyMatcher.Match("redis-cache", "Redis"));
		}

		[Fact]
		public void Positions_point_at_matched_chars()
		{
			FuzzyMatch? match = FuzzyMatcher.Match("ace", "abcde");
			Assert.Equal(new[] { 0, 2, 4 }, match!.Value.Positions);
		}

		[Fact]
		public void Positions_use_tightest_window()
		{
			// a greedy forward scan would start at index 0; the backward pass tightens to "ab" at 4-5
			FuzzyMatch? match = FuzzyMatcher.Match("ab", "a---ab");
			Assert.Equal(new[] { 4, 5 }, match!.Value.Positions);
		}
	}

	public class SmartCase
	{
		[Fact]
		public void Lowercase_query_ignores_case()
		{
			Assert.NotNull(FuzzyMatcher.Match("redis", "REDIS"));
		}

		[Fact]
		public void Uppercase_in_query_is_case_sensitive()
		{
			Assert.Null(FuzzyMatcher.Match("Redis", "redis"));
			Assert.NotNull(FuzzyMatcher.Match("Redis", "Redis"));
		}
	}

	public class Scoring
	{
		private static int Score(string query, string text) => FuzzyMatcher.Match(query, text)!.Value.Score;

		[Fact]
		public void Consecutive_beats_scattered()
		{
			Assert.True(Score("red", "redis") > Score("red", "rabbit-eat-dog"));
		}

		[Fact]
		public void Prefix_beats_middle()
		{
			Assert.True(Score("pro", "production") > Score("pro", "reproduce"));
		}

		[Fact]
		public void Word_boundary_beats_mid_word()
		{
			Assert.True(Score("ws", "web-server") > Score("ws", "browsers"));
		}

		[Fact]
		public void CamelCase_hump_beats_mid_word()
		{
			Assert.True(Score("gs", "getSettings") > Score("gs", "bigsur"));
		}
	}
}
