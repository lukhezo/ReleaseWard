param([string]$RestoreSource)
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$finder=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild=& $finder -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if(!$msbuild){throw 'Visual Studio MSBuild is required.'}
$solution=Join-Path $PSScriptRoot 'BeautifyCode.sln'
$options=@('/nologo','/v:minimal','/p:Configuration=Release')
if($RestoreSource){$options+="/p:RestoreSources=$RestoreSource"}
& $msbuild $solution /t:Restore @options
if($LASTEXITCODE){throw 'Restore failed'}
$assets=Get-Content (Join-Path $PSScriptRoot 'Extension\obj\project.assets.json') -Raw | ConvertFrom-Json
$pkg=$assets.libraries.'Microsoft.VSSDK.BuildTools/18.9.820'.path
$inc=$assets.packageFolders.PSObject.Properties.Name | ForEach-Object {Join-Path $_ "$pkg\tools\VSSDK\inc"} | Where-Object {Test-Path $_} | Select-Object -First 1
$local=New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'Extension\obj\sdkinc')
Copy-Item "$inc\*" $local.FullName -Recurse -Force
& $msbuild $solution @options "/p:VsSDKIncludes=$($local.FullName)"
if($LASTEXITCODE){throw 'Build failed'}

