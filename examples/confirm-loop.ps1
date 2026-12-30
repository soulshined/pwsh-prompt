param([switch]$Force)

Import-Module "$PSScriptRoot/../bin/Debug/pwsh-prompt/pwsh-prompt.psd1" -Force -DisableNameChecking -ErrorAction SilentlyContinue

$Files = @("debug.log", "cache.tmp", "notes.bak")

# Escape counts as 'no' and moves on to the next file, Ctrl-C stops the loop
$Selected = foreach ($File in $Files) {
	if (Prompt-Confirm "Delete ${File}?" -YesLabel "Delete" -NoLabel "Skip" -Default Yes -Force:$Force) {
		$File
	}
}

Write-Host ""
if ($Selected) {
	Write-Host "Files you chose to delete:" -ForegroundColor Cyan
	foreach ($File in $Selected) {
		Write-Host "  $File" -ForegroundColor Green
	}
}
else {
	Write-Host "  Nothing selected" -ForegroundColor DarkGray
}
Write-Host ""
