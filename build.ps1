$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$ProgressPreference='SilentlyContinue'
New-Item -ItemType Directory -Force -Path build,build/pkg | Out-Null
$archive='build/easytier.zip'
if(!(Test-Path $archive)){
 Invoke-WebRequest 'https://github.com/EasyTier/EasyTier/releases/download/v2.6.4/easytier-windows-x86_64-v2.6.4.zip' -OutFile $archive -UseBasicParsing
}
if((Get-FileHash $archive).Hash -ne '27AF91E270E554709B048BD32327FEFD2DFCE5062AE1E8701AF7550C6F525F84'){throw 'EasyTier archive hash mismatch'}
Expand-Archive $archive build/et -Force
foreach($name in 'easytier-cli.exe','easytier-core.exe','wintun.dll','WinDivert64.sys'){
 Copy-Item -LiteralPath "build/et/easytier-windows-x86_64/$name" -Destination build/pkg -Force
}
Copy-Item licenses/*.txt build/pkg -Force
Compress-Archive build/pkg/* build/package.zip -Force
$framework="C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$refs="/r:System.Web.Extensions.dll,System.IO.Compression.dll,System.Xaml.dll,$framework\WPF\PresentationCore.dll,$framework\WPF\PresentationFramework.dll,$framework\WPF\WindowsBase.dll"
$opts=@('/nologo','/platform:x64','/codepage:65001','/optimize+',$refs,'/res:build/package.zip,package','/res:Main.xaml,ui','/res:help.txt,help')
& "$framework\csc.exe" @opts /target:winexe /win32manifest:app.manifest /win32icon:app.ico "/out:build\TongYouLAN.exe" App.cs Engine.cs
if($LASTEXITCODE){throw 'Build failed'}
