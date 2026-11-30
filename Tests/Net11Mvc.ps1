$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_HOME=$env:TEMP
$fixture=Join-Path $env:TEMP ('mvc11-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$app=Join-Path $fixture 'Portal'
dotnet new mvc -f net11.0 -n Portal -o $app --no-restore
if($LASTEXITCODE){throw 'Failed to generate the .NET 11 MVC application'}
$area=New-Item -Type Directory "$app/Areas/Billing/Views/Shared" -Force
'<script src="http://example.invalid/review.js"></script>' | Set-Content "$area/_Layout.cshtml"
dotnet build $app -p:NuGetAudit=false --source "$env:USERPROFILE/.nuget/packages" --nologo -v quiet
if($LASTEXITCODE){throw 'The .NET 11 MVC template build failed'}
$vsix=(Resolve-Path (Join-Path $PSScriptRoot '../Extension/bin/Release/net472/BeautifyCode.Extension.vsix')).Path
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($vsix,"$fixture/package")
$output=& "$fixture/package/Scanner/BeautifyCode.exe" scan $app
if($LASTEXITCODE -ne 1 -or !($output -match 'Areas\\Billing\\Views\\Shared\\_Layout.cshtml\(1\): HTTP-ASSET \[area=Billing\]')){throw ($output -join [Environment]::NewLine)}
$output | Select-Object -Last 1
Write-Output 'Verified packaged source scanner on a built net11.0 MVC application and custom Billing Area.'
