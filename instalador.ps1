# Construye el dock y despues VitralDock-Instalar.exe, un solo archivo con todo dentro. No descarga nada.
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'construir.ps1')
$src = Join-Path $PSScriptRoot 'src'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /warn:3 `
  "/out:$(Join-Path $PSScriptRoot 'VitralDock-Instalar.exe')" "/win32icon:$src\vitral.ico" "/win32manifest:$src\instalador.manifest" `
  "/resource:$(Join-Path $PSScriptRoot 'VitralDock.exe'),VitralDock.exe" "/resource:$(Join-Path $PSScriptRoot 'README.md'),LEEME.md" "/resource:$(Join-Path $PSScriptRoot 'LICENSE'),LICENCIA.txt" "/resource:$src\vitral.ico,vitral.ico" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll "$src\Instalador.cs" "$src\Inicio.cs"
if ($LASTEXITCODE -ne 0) { throw 'La compilación del instalador falló.' }
'Listo: VitralDock-Instalar.exe'