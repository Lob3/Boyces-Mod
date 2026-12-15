# Windows co-op setup

Install r2modman and select Risk of Rain 2 on Steam once. Open **BoycesMod-0.7.1-Setup.exe**. Setup verifies and installs the seven packaged mods offline. Restart r2modman, select **Boyces Coop 071** and choose **Start modded**. You can read the model credits and third-party licenses in the setup window.

Setup uses the current account’s %APPDATA%\r2modmanPlus-local\RiskOfRain2\profiles folder. If you moved your manager’s data, drag your own **profiles** folder onto the executable or pass the full path as its only argument. Setup leaves other profiles, game files and manager settings alone. It needs no administrator rights.

A repeat installation reuses a matching profile and preserves your generated configuration. If the original copy is incomplete or changed, setup installs in a separate numbered folder. Select the name shown in the setup window.

## Build and test

Use PowerShell 7 and Visual Studio Build Tools with Roslyn on Windows. Download the full co-op profile ZIP for the source version, then run these commands from the project root.

~~~powershell
./Installer/Build.ps1 -ProfileZip ./BoycesMod-0.7.1-FullProfile.zip -Test
./Installer/Build.ps1 -ProfileZip ./BoycesMod-0.7.1-FullProfile.zip -OutDir ./dist
~~~

The test command runs the packaged installer’s file operations in a new scratch folder under ../work/test-installer071. It never starts the desktop interface or installs into your real profile. The second command builds an unsigned Windows executable using the system .NET Framework libraries. The embedded SHA-256 check detects accidental damage to the payload. It does not authenticate the publisher.
