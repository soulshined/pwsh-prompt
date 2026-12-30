# Changelog

## v0.1.0

- Add Prompt-Choice fuzzy search
    - Keybind is `/` to fuzzy search choices. Results are ranked best match first and matched characters are highlighted
    - Adds `-Search` parameter to configure the search `Key` of an object/choice, also can configure the redraw debounce (ms), and highlight / highlightColor. See `about_SearchConfig`
    - A choice `HotKey` equal to the search key now throws a terminating `ParameterDefinitionError`
- Adds `Prompt-Confirm` cmdlet: a yes/no prompt that outputs a `[bool]`. Effectively a wrapper for a simple Prompt-Choice for confirmation.
    - `-Default Yes|No` (defaults to `No`)
    - `-YesLabel` / `-NoLabel` accept a Label configuration per normal conventions. The first letter of each label is its hotkey automatically, falling back to `y`/`n` on a collision
    - `-YesDescription` / `-NoDescription` shows a description under the highlighted option
    - `-Danger` styles the 'yes' option in red
    - `-Force` outputs `$true` without prompting (basically auto-confirming)
    - Escape outputs `$false`
    - Without an interactive terminal, an explicitly passed `-Default` is output. Otherwise a terminating `NonInteractiveTerminal` error is thrown
- Fixed piping into cmdlets
    - Label parameters now accept values wrapped in a `PSObject` (piped strings)
    - `Prompt-Input`: a piped `-Message` was rejected with a `ParameterDefinitionError`
    - `Prompt-Choice`: piped `-Choices` failed with a null reference error. Piped choices are now collected and shown in a single picker
- Fixed `Prompt-Choice` leaving stale lines on screen when the expanded legend is wider than the terminal
- Fixed `Prompt-Choice` docs stating Ctrl-C outputs `$null` when it stops the pipeline

## v0.0.4
- Prompt-Input `-Validation`
    - Fixed documentation examples using incorrect PowerShell syntax (comma operator precedence caused the message string to be consumed by the comparison instead of being a separate tuple element)
    - Updated fallback error message when validation fails without a custom message - previously said "cannot be converted to {type}" (identical to type conversion errors), now distinguishes validation failures
    - Added integration tests covering `-Validation` with `-ExpectedType`, custom messages, and the `$_` pipeline variable receiving correctly typed values

## v0.0.3

- Prompt-Input
    - New -ExpectedType variants
        - `sbyte`
        - `hex` | input hex value returns a `string` without the `0x` prefix
        - `timezone` | input timezone id returns a `TimeZoneInfo`

Minor updates to documentation verbiage and formatting and added more examples to cmdlets

## v0.0.1

Hello World
