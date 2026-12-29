# Installs, starts, and uninstalls GrammarMaster on Windows. Meant for a test machine: it stops with an error if GrammarMaster is already installed.
param([Parameter(Mandatory)][string]$Setup, [string]$Earlier)
$ErrorActionPreference = 'Stop'
$app = "$env:LOCALAPPDATA\Programs\GrammarMaster"; $data = "$env:LOCALAPPDATA\GrammarMaster"
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GrammarMaster'
if ((Test-Path $app) -or (Test-Path $data)) { throw 'GrammarMaster is already on this computer.' }
$script:failed = 0
function Check($name, $ok) { if ($ok) { "PASS  $name" } else { "FAIL  $name"; $script:failed++ } }
[Environment]::OSVersion.VersionString
Get-FileHash $Setup | Format-List Hash

# Click through the pages, as a person would
$p = Start-Process $Setup -PassThru; $sh = New-Object -ComObject WScript.Shell; Start-Sleep 6
Check 'Setup window opens' (-not $p.HasExited -and $p.MainWindowTitle -like 'GrammarMaster*')
foreach ($wait in 2, 2, 1) { [void]$sh.AppActivate($p.Id); Start-Sleep 1; $sh.SendKeys('{ENTER}'); Start-Sleep $wait }
for ($i = 0; $i -lt 60 -and -not (Test-Path $key); $i++) { Start-Sleep 1 }
Start-Sleep 5; Check 'Clicking through setup installs the app' ((Test-Path "$app\GrammarMaster.exe") -and (Test-Path $key))
[void]$sh.AppActivate($p.Id); Start-Sleep 1; $sh.SendKeys('{ENTER}')
for ($i = 0; $i -lt 60; $i++) { $g = Get-Process GrammarMaster -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0; if ($g) { break }; Start-Sleep 1 }
Check 'Finish starts the app and its window opens' ([bool]$g)
Start-Sleep 5; Check 'Progress and lesson files are created' ((Test-Path "$data\user.db") -and (Test-Path "$data\content.db"))
$errors = Get-Content "$data\logs\*" | Select-String '"level":"(Error|Critical)"'; $errors; Check 'The log has no errors' (-not $errors)
$q = Start-Process $Setup '/S' -PassThru -Wait; Check 'Setup refuses to replace an open app' ($q.ExitCode -ne 0)
if ($g) { [void]$g.CloseMainWindow(); [void]$g.WaitForExit(15000) }; Check 'The app closes normally' ($g -and $g.HasExited)
$q = Start-Process $Setup '/S' -PassThru -Wait; Check 'Installing again over the app works' ($q.ExitCode -eq 0 -and (Test-Path "$app\GrammarMaster.exe"))
Start-Process "$app\Uninstall.exe" '/S' -Wait; for ($i = 0; $i -lt 30 -and (Test-Path $app); $i++) { Start-Sleep 1 }
Check 'Uninstall removes the program and keeps progress' (-not (Test-Path $app) -and -not (Test-Path $key) -and (Test-Path "$data\user.db"))

if ($Earlier) {
  # A real upgrade: the earlier release makes its own progress file, and then the new setup replaces it
  function Open-App { $x = Start-Process "$app\GrammarMaster.exe" -PassThru; for ($i = 0; $i -lt 60; $i++) { $x.Refresh(); if ($x.HasExited -or $x.MainWindowHandle -ne 0) { break }; Start-Sleep 1 }; Start-Sleep 5; $x }
  function Close-App($x) { [void]$x.CloseMainWindow(); [void]$x.WaitForExit(15000) }
  Remove-Item -Recurse -Force $data; Start-Process $Earlier '/S' -Wait; $v1 = (Get-ItemProperty $key).DisplayVersion; Close-App (Open-App); $before = (Get-Item "$data\user.db").CreationTimeUtc
  # The daily reminder is on, as if the learner had chosen it in Settings
  '{"Active":"","Learners":[{"Id":"","Name":"Main learner"}],"Next":1,"Reminder":"19:30"}' | Set-Content "$data\learners.json"
  $q = Start-Process $Setup '/S' -PassThru -Wait; $v2 = (Get-ItemProperty $key).DisplayVersion; Check "Upgrade from $v1 to $v2 works" ($q.ExitCode -eq 0 -and $v1 -ne $v2)
  $g = Open-App; Check 'The upgraded app opens its window' (-not $g.HasExited -and $g.MainWindowHandle -ne 0); Check 'The progress file is kept and backed up' ((Get-Item "$data\user.db").CreationTimeUtc -eq $before -and [bool](Get-ChildItem "$data\backups\*$(if ($v1 -eq '1.0.0') { 'before-upgrade' })*.gmbackup")) # 1.0.0 had an older format of the progress file; later releases have the same one, so only the daily backup is made
  $errors = Get-Content "$data\logs\*" | Select-String '"level":"(Error|Critical)"'; $errors; Check 'The log has no errors after the upgrade' (-not $errors)
  $t = Get-ScheduledTask 'GrammarMaster reminder*' -ErrorAction SilentlyContinue; $t.Actions | Format-List Execute, Arguments; Check 'The daily reminder is in the Windows Task Scheduler' ($t -and $t.Actions[0].Execute.Trim('"') -eq "$app\GrammarMaster.exe" -and $t.Actions[0].Arguments -eq '--remind'); Close-App $g
  if ($t) { $t | Start-ScheduledTask; for ($i = 0; $i -lt 30; $i++) { $r = Get-Process GrammarMaster -ErrorAction SilentlyContinue | Where-Object MainWindowTitle -eq 'GrammarMaster reminder'; if ($r) { break }; Start-Sleep 1 }; Check 'The reminder window appears' ([bool]$r); if ($r) { Close-App $r; Check 'Closing the reminder does not open the app' $r.HasExited } }
  Start-Process "$app\Uninstall.exe" '/S' -Wait; for ($i = 0; $i -lt 30 -and (Test-Path $app); $i++) { Start-Sleep 1 }
  Check 'Uninstall also removes the reminder' (-not (Test-Path $app) -and -not (Get-ScheduledTask 'GrammarMaster reminder*' -ErrorAction SilentlyContinue))
}
"$script:failed failed"; if ($script:failed) { exit 1 }
