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
InstallPrompt=%InstallPrompt%
DisplayLicense=
FinishMessage=%FinishMessage%
TargetName=C:\Users\lulik\Documents\Codex\2026-11-27\po-kat-extra\outputs\flowx-setup.exe
FriendlyName=FlowX Setup
AppLaunched=powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File Bootstrap-Setup.ps1
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
SourceFiles=SourceFiles
[Strings]
InstallPrompt=Install FlowX for the current Windows user?
FinishMessage=FlowX setup has finished.
[SourceFiles]
SourceFiles0=C:\Users\lulik\Documents\Codex\2026-11-23\add-the-library-and-add-in\work\flowX\iexpress-bundle\
[SourceFiles0]
%FILE0%=
%FILE1%=
FILE0="flowx-setup-payload.zip"
FILE1="Bootstrap-Setup.ps1"

