# Installs, starts, and uninstalls GrammarMaster on Windows. Meant for a test machine: it stops with an error if GrammarMaster is already installed.
param([Parameter(Mandatory)][string]$Setup)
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
"$script:failed failed"; if ($script:failed) { exit 1 }
