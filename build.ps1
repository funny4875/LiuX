param([string]$Compiler="x86_64-w64-mingw32-clang++.exe", [string]$TableDirectory=(Join-Path ([Environment]::GetFolderPath("Desktop")) "XLiu"), [switch]$BundleTables)
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
 New-Item -ItemType Directory -Force dist | Out-Null
 if($BundleTables) {
  foreach($name in @("liu-uni.tab","liu-uni2.tab","liu-uni3.tab","liu-uni4.tab","XLiu.ini")) {
   $source=Join-Path $TableDirectory $name
   if(-not (Test-Path -LiteralPath $source -PathType Leaf)){throw "Missing required XLiu file: $source"}
   Copy-Item -LiteralPath $source -Destination (Join-Path "dist" $name) -Force
  }
 }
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
 $bundleValue=if($BundleTables){"1"}else{"0"}
 $packageName=if($BundleTables){"LiuX-0.9.11-personal-x64.msi"}else{"LiuX-0.9.11-x64.msi"}
 wix build installer/LiuX.wxs -arch x64 -d "BundleTables=$bundleValue" -o (Join-Path "dist" $packageName)
 if($LASTEXITCODE){throw "MSI build failed"}
} finally {Pop-Location}

