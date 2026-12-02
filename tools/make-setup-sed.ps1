$root = 'C:\Users\MUL\Desktop\Dynamic Island windows'
$sed = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=1
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName=$root\installer\VINSOR-Island-Setup.exe
FriendlyName=VINSOR Island Setup
AppLaunched=install.cmd
PostInstallCmd=<None>
AdminQuietInstCmd=<None>
UserQuietInstCmd=<None>
SourceFiles=SourceFiles
[Strings]
FILE0="VinsorIsland.exe"
FILE1="install.cmd"
FILE2="uninstall.cmd"
[SourceFiles]
SourceFiles0=$root\installer\
[SourceFiles0]
%FILE0%=
%FILE1%=
%FILE2%=
"@
$out = Join-Path $root 'installer\vinsor_setup.sed'
[System.IO.File]::WriteAllText($out, ($sed -replace "`r?`n", "`r`n"), [System.Text.Encoding]::ASCII)
Write-Output ('wrote ' + $out + ' bytes=' + (Get-Item $out).Length)
