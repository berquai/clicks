$ErrorActionPreference = 'Stop'
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Set-Location $PSScriptRoot
$common = @('/nologo', '/target:winexe', '/optimize+', '/codepage:65001',
            '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')

# 1) simgesiz derle, simgeyi üret
& $csc @common /out:_tmp.exe Program.cs
if ($LASTEXITCODE) { exit 1 }
Start-Process -Wait -FilePath .\_tmp.exe -ArgumentList '--ico', "`"$PSScriptRoot\clicks.ico`""
Remove-Item .\_tmp.exe

# 2) simgeli son derleme
& $csc @common /win32icon:clicks.ico /out:clicks.exe Program.cs
if ($LASTEXITCODE) { exit 1 }
Get-Item .\clicks.exe | Select-Object Name, Length
