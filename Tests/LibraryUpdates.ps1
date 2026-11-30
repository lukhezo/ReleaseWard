param([string]$cli=(Join-Path $PSScriptRoot '..\Audit\bin\Release\net472\BeautifyCode.exe'))
$ErrorActionPreference='Stop'
$base=Join-Path ([IO.Path]::GetTempPath()) ('NxAssets-'+[guid]::NewGuid())
$root=Join-Path $base 'solution'
$classic=New-Item -Type Directory "$root/Classic/Scripts" -Force
$modern=New-Item -Type Directory "$root/Modern/wwwroot/lib/bootstrap/dist/css" -Force
$area=New-Item -Type Directory "$root/Modern/Areas/Admin/Views/Shared" -Force
$release=New-Item -Type Directory "$base/approved" -Force
'<Project><PropertyGroup><TargetFrameworkVersion>v4.6</TargetFrameworkVersion></PropertyGroup></Project>' | Set-Content "$root/Classic/Web.csproj"
'<Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>' | Set-Content "$root/Modern/Web.csproj"
'<packages><package id="jQuery" version="1.12.4"/></packages>' | Set-Content "$root/Classic/packages.config"
'{"libraries":[{"library":"bootstrap@4.6.2"}]}' | Set-Content "$root/Modern/libman.json"
'<%@ Master Language="C#" %><script src="~/Scripts/jquery-1.12.4.min.js"></script>' | Set-Content "$root/Classic/Site.Master"
'<%-- <script src="http://excluded.example/script.js"></script> --%>' | Set-Content "$root/Classic/Test.ascx"
'<%@ Page Language="C#" %>' | Set-Content "$root/Classic/Default.aspx"
'<link rel="stylesheet" href="~/lib/bootstrap/dist/css/bootstrap.min.css">' | Set-Content "$area/_Layout.cshtml"
$jq='Classic/Scripts/jquery-1.12.4.min.js'
$bs='Modern/wwwroot/lib/bootstrap/dist/css/bootstrap.min.css'
'/*! jQuery v1.12.4 | test */' | Set-Content "$root/$jq"
'@charset "UTF-8";', '/*! Bootstrap v4.6.2 (test) */' | Set-Content "$root/$bs"
'/*! jQuery v3.7.1 | test */' | Set-Content "$release/jquery-3.7.1.min.js"
'@charset "UTF-8";/*! Bootstrap v5.3.8 (test) */' | Set-Content "$release/bootstrap.min.css"
$out=& $cli scan $root
foreach($token in 'FRAMEWORK-46','JQUERY-LOCAL','BOOTSTRAP-LOCAL-EOL','LIBRARY-DECLARATION','Site.Master','2 client library files'){
 if(!($out -match $token)){throw "Missing $token"}
}
if($out -match 'HTTP-ASSET'){throw 'Comment produced a finding'}
foreach($pair in @(@($jq,'jquery-3.7.1.min.js'),@($bs,'bootstrap.min.css'))){
 $file=$pair[0];$approved=Join-Path $release $pair[1]
 $before=(Get-FileHash "$root/$file").Hash
 & $cli update-library $root $file $approved | Out-Null
 if($LASTEXITCODE -ne 0 -or (Get-FileHash "$root/$file").Hash -ne $before){throw 'Preview changed source or failed'}
 $updated=& $cli update-library $root $file $approved --apply
 if($LASTEXITCODE -ne 0 -or (Get-FileHash "$root/$file").Hash -ne (Get-FileHash $approved).Hash){throw "Update failed: $updated"}
 $backup=($updated | Where-Object {$_ -like 'Backup: *'}).Substring(8)
 if((Get-FileHash $backup).Hash -ne $before){throw 'Backup mismatch'}
}
$out=& $cli scan $root
if(($out -match 'JQUERY-LOCAL|BOOTSTRAP-LOCAL-EOL|CVE-2020-11022') -or !($out -match 'LEGACY-ASSET-NAME')){throw "Post-update status incorrect: $out"}
Write-Output 'Mixed .NET Framework 4.6 and net10.0 asset inventory, preview, update, backup and rescan passed.'

