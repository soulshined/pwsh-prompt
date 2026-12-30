Import-Module "$PSScriptRoot/../bin/Debug/pwsh-prompt/pwsh-prompt.psd1" -Force -DisableNameChecking -ErrorAction SilentlyContinue

$Confirmed = Prompt-Confirm "Drop the production database?" `
	-Title @{ Text = "🚨 DANGER"; ForegroundColor = [Colors]::RED; Style = "Bold,Underline" } `
	-YesLabel "Drop" `
	-NoLabel @{ Text = "Keep"; ForegroundColor = [Colors]::GREEN } `
	-YesDescription "All tables and data are permanently deleted. This action cannot be undone." `
	-NoDescription "Nothing is changed" `
	-Danger

Write-Host ""
if ($Confirmed) {
	Write-Host "  💥 Database dropped" -ForegroundColor Red
}
else {
	Write-Host "  ✅ Database kept" -ForegroundColor Green
}
Write-Host ""
