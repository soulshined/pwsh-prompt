namespace PwshPrompt.Utils;

/// <summary>
/// A successful fuzzy match higher <see cref="Score"/> is a better match, and
/// <see cref="Positions"/> holds the char index in the text of each query character.
/// </summary>
internal readonly record struct FuzzyMatch(int Score, int[] Positions);

/// <summary>
/// <para>Subsequence ("fuzzy") matcher in the style of fzf v1: every query character must appear in
/// the text in order, but not necessarily adjacent.</para>
///
/// <para>Case is ignored unless the query contains an uppercase character (smart case).</para>
///
/// <para>Scoring rewards matches at word boundaries (start of text, after a separator, camelCase
/// humps) and runs of consecutive characters, and penalizes gaps between matched characters.</para>
/// </summary>
internal static class FuzzyMatcher
{
	private const int SCORE_MATCH = 16;
	private const int SCORE_GAP_START = -3;
	private const int SCORE_GAP_EXTENSION = -1;
	private const int BONUS_BOUNDARY = 8;
	private const int BONUS_CAMEL = 7;
	private const int BONUS_CONSECUTIVE = 4;
	private const int BONUS_FIRST_CHAR_MULTIPLIER = 2;

	internal static FuzzyMatch? Match(string query, string text)
	{
		if (query.Length == 0)
			return new FuzzyMatch(0, Array.Empty<int>());

		bool case_sensitive = query.Any(char.IsUpper);

		// Forward pass find where the first complete subsequence ends
		int query_index = 0;
		int end = -1;
		for (int i = 0; i < text.Length; i++)
		{
			if (CharEquals(text[i], query[query_index], case_sensitive) && ++query_index == query.Length)
			{
				end = i;
				break;
			}
		}

		if (end < 0)
			return null;

		// Backward pass walk back from the end to find the tightest window holding the query
		int start = 0;
		query_index = query.Length - 1;
		for (int i = end; i >= 0; i--)
		{
			if (CharEquals(text[i], query[query_index], case_sensitive) && --query_index < 0)
			{
				start = i;
				break;
			}
		}

		int[] positions = new int[query.Length];
		int score = 0;
		int consecutive = 0;
		int first_bonus = 0;
		bool in_gap = false;
		query_index = 0;

		for (int i = start; i <= end && query_index < query.Length; i++)
		{
			if (!CharEquals(text[i], query[query_index], case_sensitive))
			{
				score += in_gap ? SCORE_GAP_EXTENSION : SCORE_GAP_START;
				in_gap = true;
				consecutive = 0;
				first_bonus = 0;
				continue;
			}

			int bonus = Bonus(text, i);
			if (consecutive == 0)
				first_bonus = bonus;
			else
			{
				// A run keeps the bonus of the boundary that started it.
				if (bonus >= BONUS_BOUNDARY && bonus > first_bonus)
					first_bonus = bonus;
				bonus = Math.Max(Math.Max(bonus, first_bonus), BONUS_CONSECUTIVE);
			}

			score += SCORE_MATCH + (query_index == 0 ? bonus * BONUS_FIRST_CHAR_MULTIPLIER : bonus);
			positions[query_index++] = i;
			consecutive++;
			in_gap = false;
		}

		return new FuzzyMatch(score, positions);
	}

	private static bool CharEquals(char text_char, char query_char, bool case_sensitive)
		=> case_sensitive
			? text_char == query_char
			: char.ToLowerInvariant(text_char) == char.ToLowerInvariant(query_char);

	private static int Bonus(string text, int index)
	{
		if (index == 0)
			return BONUS_BOUNDARY;

		char prev = text[index - 1];
		char current = text[index];

		if (!char.IsLetterOrDigit(prev) && char.IsLetterOrDigit(current))
			return BONUS_BOUNDARY;
		if (char.IsLower(prev) && char.IsUpper(current))
			return BONUS_CAMEL;
		if (!char.IsDigit(prev) && char.IsDigit(current))
			return BONUS_CAMEL;
		return 0;
	}
}
