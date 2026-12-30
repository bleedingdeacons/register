<#
.SYNOPSIS
Builds Register's UI-test app, installs it on one Android device and runs the UI tests.

.DESCRIPTION
The app it installs is "Register UI Tests", with an id of its own. The Register
the device already has is not touched, replaced or read. The tests take over
the device's screen, so nobody can use it until they finish.

.EXAMPLE
Utils\ui-tests.ps1 -Serial R5CX81X7C8P

.EXAMPLE
Utils\ui-tests.ps1 -Serial R5CX81X7C8P -NoBuild -Flow AdminFlow
#>
[CmdletBinding()]
param(
	# The device, as "adb devices" lists it. Never guessed.
	[Parameter(Mandatory)] [string] $Serial,

	# One class from the Flows folder, instead of them all.
	[string] $Flow = '*',

	# Use the app already on the device.
	[switch] $NoBuild
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$app = Join-Path $repo 'TheBleedingDeacons.Intergroup.Register'
$tests = Join-Path $repo 'TheBleedingDeacons.Intergroup.Register.UiTests'

function Assert-Success([string] $what) {
	if ($LASTEXITCODE -ne 0) { throw "$what failed ($LASTEXITCODE)." }
}

if (-not $NoBuild) {
	dotnet build $app -c Debug -p:RegisterAndroidOnly=true -p:RegisterUiTests=true -nologo -v:minimal
	Assert-Success 'Building the UI-test app'

	$apk = Get-ChildItem (Join-Path $app 'bin\uitests') -Recurse -Filter '*.uitests-Signed.apk' |
		Sort-Object LastWriteTime | Select-Object -Last 1
	if (-not $apk) { throw 'The build left no UI-test APK.' }

	# An incremental install of a .NET app reports success and dies at launch.
	adb -s $Serial install --no-incremental -r $apk.FullName
	Assert-Success 'Installing the UI-test app'
}

$previous = $env:REGISTER_UITEST_SERIAL
try {
	$env:REGISTER_UITEST_SERIAL = $Serial
	dotnet run --project $tests -- --filter-class "TheBleedingDeacons.Intergroup.Register.UiTests.Flows.$Flow"
	exit $LASTEXITCODE
}
finally {
	$env:REGISTER_UITEST_SERIAL = $previous
}
