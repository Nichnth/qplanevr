# Helpers for the user test. Started by the two .cmd files in this folder.
param([string]$Do, [string]$Runs = "$env:USERPROFILE\AppData\LocalLow\Nichnth\Quadplane VR Trainer\runs")
$ErrorActionPreference = 'Stop'
$code = Join-Path $Runs 'participant.txt'
$flights = Join-Path $Runs 'flights.csv'

if ($Do -eq 'set') {
    $now = if (Test-Path $code) { (Get-Content $code -Raw).Trim() } else { '' }
    Write-Host "Current participant: $(if ($now) { $now } else { 'none' })"
    $p = (Read-Host 'New participant code, for example P01 (empty = end the user test)').Trim().ToUpper()
    if (-not $p) { if (Test-Path $code) { Remove-Item $code }; Write-Host 'User test ended. Flights are no longer logged for the sheet.'; return }
    if ($p -notmatch '^P\d{2}$') { Write-Host "'$p' is not a code like P01. Nothing changed."; return }
    New-Item -ItemType Directory -Force $Runs | Out-Null
    [IO.File]::WriteAllText($code, $p)
    $n = if (Test-Path $flights) { @(Import-Csv $flights | Where-Object participant -eq $p).Count } else { 0 }
    Write-Host "Participant is now $p ($n flights logged so far)."
    if ($n -gt 0) { Write-Host 'This code already has flights: new ones are added to them.' }
    return
}

if ($Do -eq 'copy') {
    if (-not (Test-Path $flights)) { Write-Host "No flights yet: $flights"; return }
    $rows = @(Import-Csv $flights)
    $rows | Group-Object participant | ForEach-Object { Write-Host ("{0}: {1} flights" -f $_.Name, $_.Count) }
    $p = (Read-Host 'Participant to copy (empty = all)').Trim().ToUpper()
    if ($p) { $rows = @($rows | Where-Object participant -eq $p) }
    if ($rows.Count -eq 0) { Write-Host 'No flights for that code.'; return }
    $metrics = 'TimeToAltitude','TakeoffOvershoot','TakeoffDrift','HoverAltitudeRms','HoverPositionRms','HoverMaxDrift','HoverHeadingRms',
               'TransitionAltitudeLoss','TransitionDuration','CruiseAltitudeRms','TouchdownDistance','TouchdownDescent','StickSmoothness','LimitViolations'
    $blocks = @(
        @('B (Partisipan)', @('participant')),
        @('D (Misi)', @('mission')),
        @('F to V (Status ... LimitViolations)', (@('status','reason','seconds') + $metrics)))
    Write-Host "`n$($rows.Count) rows. In 'Data Penerbangan', use the same first empty row for all three pastes."
    Write-Host 'Columns A, C, E and W are formulas: do not paste over them.'
    foreach ($b in $blocks) {
        $text = ($rows | ForEach-Object { $r = $_; ($b[1] | ForEach-Object { $r.$_ }) -join "`t" }) -join "`r`n"
        Set-Clipboard -Value $text
        Read-Host "`nCopied: column $($b[0]). Paste it with Ctrl+Shift+V, then press Enter here" | Out-Null
    }
    Write-Host 'Done. Compare column W (Skor) with the score in the game:'
    $rows | Format-Table participant, mission, status, score, when -AutoSize
    return
}
