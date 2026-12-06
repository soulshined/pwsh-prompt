# Search Configuration
## about_SearchConfig

# SHORT DESCRIPTION
Configures the fuzzy search in Prompt-Choice.

# LONG DESCRIPTION
Search is always available in Prompt-Choice. Press the search key (`/` by
default) and type to narrow the choices. Pass `-Search` only to configure it.

```
Prompt-Choice $choices "Pick one" -Search @{
    Key            = "/"
    Debounce       = 100
    Highlight      = $true
    HighlightColor = @("214", "255;175;0")
}
```

## Matching

- Only each choice's `Value` text is searched
- The typed characters must appear in order, but not necessarily next to each
  other. For example, `pgs` matches `PostgreSQL`
- Case is ignored unless the query contains an uppercase character
- Results are ranked best match first. Matches at the start of a word, after a
  separator (space, `-`, `_`, `.`, `/`), at a camelCase hump, or as a run of
  consecutive characters rank higher. Ties keep their original order
- The output always holds indices into the original `-Choices` array, no
  matter how the results were ordered

## Keys while searching

```
<search key>   Start typing a search (or edit the confirmed one)
Enter          Confirm the search and navigate the results
Backspace      Delete the last character
Esc            Clear the search
```

With a confirmed search, `Esc` clears the search first and cancels the prompt
on the next press.

In multi-select mode, existing/new selections are kept while the search changes, and
Ctrl-a toggles only the visible results on the current page.

## Keys

All keys are case-insensitive.

```
Key              [string]          Default: "/"
    Single character that starts a search. Whitespace, digits and "?" are
    not allowed. A choice whose HotKey equals the search key throws a
    terminating ParameterDefinitionError.

Debounce         [int]             Default: 100
    Milliseconds to wait after the last keystroke before redrawing the
    choices. The query itself is always redrawn immediately. 0 redraws the
    choices on every keystroke.

Highlight        [bool]            Default: $true
    Highlight the matched characters in each choice.

HighlightColor   [string, string]  Default: @("214", "255;175;0")
    Foreground color of the highlighted characters. See about_Color.
```

An unknown key or invalid value throws a terminating `ParameterDefinitionError`.

# SEE ALSO
[Prompt-Choice](https://github.com/soulshined/pwsh-prompt/wiki/Prompt-Choice)

[about_Color](https://github.com/soulshined/pwsh-prompt/wiki/about_Color)
