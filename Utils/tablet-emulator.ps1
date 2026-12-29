<#
.SYNOPSIS
Starts an Android emulator shaped like the meeting tablet, a Lenovo Tab M11 (TB330FU).

.DESCRIPTION
Creates the virtual tablet the first time, starts it, waits until Android is
ready and prints its serial for Utils\ui-tests.ps1.

It copies the TB330FU's screen, memory and Android version. It is not the same
machine: the processor is this PC's, and Lenovo's own changes to Android are not there.

.EXAMPLE
Utils\ui-tests.ps1 -Serial (Utils\tablet-emulator.ps1)

.EXAMPLE
Utils\tablet-emulator.ps1 -Recreate -Like adb-HVA7H44E-Z3HpLR._adb-tls-connect._tcp.
#>
[CmdletBinding()]
param(
	# A connected TB330FU to copy the screen of, instead of the figures below.
	[string] $Like,

	# Throw the virtual tablet away, with everything on it, and make it again.
	[switch] $Recreate,

	# The TB330FU has 4 GB. Less is kinder to a PC with little to spare.
	[int] $MemoryMb = 4096,

	[int] $Port = 5554
)

$ErrorActionPreference = 'Stop'
$name = 'Register_TB330FU'
$image = 'system-images;android-35;google_apis_tablet;x86_64'

# Lenovo's figures for the panel, turned on its side. The real one is upright by nature and
# used sideways; this one has no upright, so it is landscape however it is started.
# Lenovo does not publish the density: 240 is an assumption until -Like reads a real tablet's.
$width, $height, $density = 1920, 1200, 240

$sdk = $env:ANDROID_HOME
if (-not $sdk) { throw 'Set ANDROID_HOME to the Android SDK.' }
$emulator = Join-Path $sdk 'emulator\emulator.exe'
$tools = Join-Path $sdk 'cmdline-tools\latest\bin'
# An updated JDK leaves JAVA_HOME naming the folder it replaced, and Google's tools then refuse to start.
if (-not $env:JAVA_HOME -or -not (Test-Path (Join-Path $env:JAVA_HOME 'bin\java.exe'))) {
	$jdk = Get-ChildItem "$env:ProgramFiles\Android\openjdk" -Directory -ErrorAction SilentlyContinue | Select-Object -Last 1
	if (-not $jdk) { throw 'JAVA_HOME names no Java, and Visual Studio has not installed one.' }
	$env:JAVA_HOME = $jdk.FullName
}

$missing = @(
	if (-not (Test-Path $emulator)) { 'emulator' }
	if (-not (Test-Path (Join-Path $sdk ($image -replace ';', '\')))) { $image }
)
if ($missing) {
	throw "Not installed: $($missing -join ', '). As administrator, run: `$env:JAVA_HOME = '$env:JAVA_HOME'; & '$tools\sdkmanager.bat' $(($missing | ForEach-Object { "'$_'" }) -join ' ')"
}

$serial = "emulator-$Port"
if (-not ((Get-CimInstance Win32_OptionalFeature -Filter "Name='HypervisorPlatform'").InstallState -eq 1)) {
	throw 'The emulator needs a Windows feature that is off. As administrator, run: Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -All   then restart the PC.'
}

if ((adb devices) -match "^$serial\s") {
	throw "$serial is already running. Close it, or choose another -Port."
}

$avds = if ($env:ANDROID_AVD_HOME) { $env:ANDROID_AVD_HOME } else { Join-Path $HOME '.android\avd' }
$config = Join-Path $avds "$name.avd\config.ini"
if ($Recreate -or $Like -or -not (Test-Path $config)) {
	if ($Like) {
		$screen = (adb -s $Like shell 'wm size; wm density') -join "`n"
		if ($screen -notmatch 'Physical size: (\d+)x(\d+)') { throw "Could not read the screen of ${Like}: $screen" }
		$height, $width = [int]$Matches[1], [int]$Matches[2] | Sort-Object
		if ($screen -notmatch 'Physical density: (\d+)') { throw "Could not read the density of ${Like}: $screen" }
		$density = $Matches[1]
	}

	# cmd gives the answer: Windows PowerShell can put a byte-order mark before it, which avdmanager refuses.
	$env:REGISTER_AVDMANAGER = "$tools\avdmanager.bat"
	cmd /c "echo no| ""%REGISTER_AVDMANAGER%"" create avd --force --name $name --package ""$image""" | Out-Null
	if ($LASTEXITCODE -ne 0) { throw 'Creating the virtual tablet failed.' }

	$settings = [ordered]@{
		'avd.ini.displayname'   = 'Lenovo TB330FU (Register)'
		'hw.device.manufacturer' = 'Lenovo'
		'hw.device.name'        = 'TB330FU'
		'hw.lcd.width'          = $width
		'hw.lcd.height'         = $height
		'hw.lcd.density'        = $density
		'hw.initialOrientation' = 'landscape'
		'hw.ramSize'            = $MemoryMb
		# The tablet has only the keyboard on its screen, which covers half the page.
		'hw.keyboard'           = 'no'
		'hw.gpu.enabled'        = 'yes'
		'hw.gpu.mode'           = 'auto'
		'showDeviceFrame'       = 'no'
		'disk.dataPartition.size' = '6G'
	}
	$kept = Get-Content $config | Where-Object { $settings.Keys -notcontains ($_ -split '=')[0].Trim() }
	Set-Content $config -Value (@($kept) + ($settings.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }))
}

# No snapshot: every start is a clean boot, so one run cannot inherit another's trouble.
$process = Start-Process $emulator -PassThru -ArgumentList '-avd', $name, '-port', $Port, '-no-snapshot', '-no-boot-anim', '-memory', $MemoryMb
$deadline = (Get-Date).AddMinutes(5)
# Until Android answers, adb complains, and Windows PowerShell would take a hidden complaint for a failure.
$ErrorActionPreference = 'Continue'
while ((adb -s $serial shell getprop sys.boot_completed 2>$null) -ne '1') {
	if ($process.HasExited) { throw "The emulator stopped ($($process.ExitCode)). Run & '$emulator' -accel-check to see whether it can run here." }
	if ((Get-Date) -gt $deadline) { throw "$serial had not finished starting after five minutes." }
	Start-Sleep -Seconds 2
}

$ErrorActionPreference = 'Stop'

# It is nobody's tablet, so it has no lock screen to be stopped by.
adb -s $serial shell locksettings set-disabled true | Out-Null
adb -s $serial shell input keyevent KEYCODE_MENU | Out-Null
# Android's own "Viewing full screen" tip would cover the app the first time it opens.
adb -s $serial shell settings put secure immersive_mode_confirmations confirmed | Out-Null
# Google's tablet image would rather squeeze an app into a band than turn for it.
adb -s $serial shell wm set-ignore-orientation-request false | Out-Null
# Stay landscape when the emulator's own rotate button is pressed. A new tablet can
# undo this while it settles in, so it has to hold for five looks running.
$held = 0
for ($look = 0; $look -lt 30 -and $held -lt 5; $look++) {
	if ((adb -s $serial shell wm user-rotation) -eq 'lock 0') { $held++ }
	else {
		$held = 0
		adb -s $serial shell wm user-rotation lock 0 | Out-Null
	}
	Start-Sleep -Seconds 1
}
if ($held -lt 5) { throw "$serial would not stay in landscape." }
Write-Host "${serial}: $((adb -s $serial shell 'wm size; wm density; getprop ro.build.version.release') -join ', ')"
$serial
