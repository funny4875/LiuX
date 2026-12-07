param([string]$Compiler="x86_64-w64-mingw32-clang++.exe")
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
 New-Item -ItemType Directory -Force dist | Out-Null
 $bridge="native/LiuTsfBridge"
 $sources=Get-ChildItem $bridge -Filter *.cpp | ForEach-Object FullName
 $windres=$Compiler -replace 'clang\+\+\.exe$','windres.exe'
 & $windres "$bridge/icon.rc" -O coff -o dist/LiuX-icon.o
 if($LASTEXITCODE){throw "TSF icon build failed"}
 & $Compiler -std=c++17 -O2 -static -shared -o dist/LiuX.Tsf.dll @sources dist/LiuX-icon.o "$bridge/UclTsfBridge.def" -lole32 -loleaut32 -luuid -ladvapi32 -luser32
 if($LASTEXITCODE){throw "TSF build failed"}
 & $Compiler -std=c++17 -O2 -static -shared -o dist/ProfileControl.dll native/ProfileControl.cpp -lole32 -luuid -luser32
 if($LASTEXITCODE){throw "Profile build failed"}
 & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /platform:x64 /out:dist/LiuX.exe /win32icon:assets/LiuX.ico /r:System.Web.Extensions.dll /r:System.Web.dll /r:System.Security.dll /resource:data/BPMFBase.txt,BPMFBase.txt /resource:data/BPMFMappings.txt,BPMFMappings.txt /resource:data/ChewingCommon.txt,ChewingCommon.txt /resource:data/phrase.occ,phrase.occ @(Get-ChildItem src -Filter *.cs | ForEach-Object FullName)
 if($LASTEXITCODE){throw "Application build failed"}
 wix build installer/LiuX.wxs -arch x64 -o dist/LiuX-0.9.10-x64.msi
 if($LASTEXITCODE){throw "MSI build failed"}
} finally {Pop-Location}

