$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find "MSBuild\**\Bin\Roslyn\csc.exe" | Select-Object -First 1
if(!$vs){throw 'Visual Studio Build Tools Roslyn required'}
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$src = if(Test-Path 'icon.base64'){'.'}else{'..\MoOLVa-Disk-Analyzer-2.8'}
foreach($pair in @('icon.base64,MoOLVa.ico','photo.base64,night.jpg')) {
 $a=$pair.Split(',')
 [IO.File]::WriteAllBytes((Join-Path $PWD $a[1]),[Convert]::FromBase64String((Get-Content "$src\$($a[0])" -Raw).Trim()))
}
New-Item -ItemType Directory -Force out | Out-Null
$exe="out\MoOLVa_PC_Cleaner_5.0_Portable_x64.exe"
$refs=@('System','System.Core','System.Xml','System.Management','System.Windows.Forms','System.Drawing','System.Xaml','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase') | ForEach-Object {"/r:$fw\$_.dll"}
& $vs /nologo /target:winexe /langversion:latest /platform:x64 /codepage:65001 /optimize+ /win32manifest:app.manifest /win32icon:MoOLVa.ico /resource:Design.xaml,design /resource:night.jpg,night "/out:$exe" $refs *.cs
if($LASTEXITCODE -ne 0){throw 'Compiler failed'}
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if(!(Test-Path $iscc)){choco install innosetup -y --no-progress}
& $iscc /Qp Setup.iss
if($LASTEXITCODE -ne 0){throw 'Setup failed'}

