$ErrorActionPreference='Stop'
$cli=Join-Path $PSScriptRoot '..\Audit\bin\Release\net472\BeautifyCode.exe'
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('BeautifyCodeTest-'+[guid]::NewGuid())
$views=New-Item -ItemType Directory -Path "$fixture\Areas\Admin\Views\Shared" -Force
$path=Join-Path $views '_Layout.cshtml'
$content=@"
@* <script src="http://ignored.example/a.js"></script> *@
<script src="https://cdn.example/approved.js"></script>
<script src="http://cdn.example/jquery-3.4.1.min.js"></script>
@Html.Raw(Model.Description)
"@
[IO.File]::WriteAllText($path,$content,[Text.UTF8Encoding]::new($true))
$pin='sha384-'+[Convert]::ToBase64String([byte[]]::new(48))
$pins=Join-Path $fixture 'pins.tsv'
[IO.File]::WriteAllText($pins,("https://cdn.example/approved.js"+[char]9+$pin))
$before=& $cli scan $fixture $pins
if($LASTEXITCODE -ne 1 -or ($before -join ' ') -notmatch '5 findings' -or
   ($before -join ' ') -notmatch 'area=Admin' -or ($before -join ' ') -notmatch '_Layout.cshtml\(4\): RAW-HTML'){throw ($before -join [Environment]::NewLine)}
$result=& $cli fix $fixture $pins
if($LASTEXITCODE -ne 1 -or ($result -join ' ') -notmatch 'Applied 1 approved'){throw ($result -join [Environment]::NewLine)}
$expected=$content.Replace('approved.js">','approved.js" integrity="'+$pin+'" crossorigin="anonymous">')
if([IO.File]::ReadAllText($path) -cne $expected){throw 'Unexpected file change'}
if([IO.File]::ReadAllBytes($path)[0] -ne 239){throw 'BOM lost'}
$folder=($result | Where-Object {$_ -like 'Backups: *'}).Substring(9)
$backup=Get-Item (Join-Path $folder 'Areas\Admin\Views\Shared\_Layout.cshtml')
if([IO.File]::ReadAllText($backup.FullName) -cne $content){throw 'Incorrect backup'}
$again=& $cli fix $fixture $pins
if(($again -join ' ') -notmatch 'Applied 0 approved'){throw 'Repeated edit'}
Write-Output 'Passed Area discovery, comment exclusion, trusted-pin edit, backup, BOM and repeat-fix checks.'


