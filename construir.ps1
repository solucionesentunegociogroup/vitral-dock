# Construye VitralDock.exe con el compilador que ya trae Windows. No descarga nada.
$ErrorActionPreference = 'Stop'
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$meta = "$env:WINDIR\System32\WinMetadata"
$src = Join-Path $PSScriptRoot 'src'
$refs = @("$net\System.Runtime.dll", "$net\System.Runtime.InteropServices.WindowsRuntime.dll", "$net\System.Runtime.WindowsRuntime.dll",
  "$meta\Windows.Foundation.winmd", "$meta\Windows.Graphics.winmd", "$meta\Windows.Devices.winmd", "$meta\Windows.Media.winmd", "$meta\Windows.Storage.winmd", "$meta\Windows.UI.winmd", "$meta\Windows.ApplicationModel.winmd", "$meta\Windows.Data.winmd", "$net\System.Threading.Tasks.dll", "$net\WPF\UIAutomationClient.dll", "$net\WPF\UIAutomationTypes.dll", "$net\WPF\WindowsBase.dll", 'System.Management.dll', 'System.Security.dll', 'System.Web.Extensions.dll', 'System.Xml.dll', 'System.dll', 'System.Data.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll') |
  ForEach-Object { "/r:$_" }
# Dos vueltas: la primera saca los efectos del vidrio ya compilados y la segunda los lleva dentro, para que el dock no los compile en cada arranque.
$exe = Join-Path $PSScriptRoot 'VitralDock.exe'; $efectos = Join-Path ([IO.Path]::GetTempPath()) ('vitral-efectos-' + [Guid]::NewGuid().ToString('N') + '.bin'); $dentro = @()
foreach ($vuelta in 1, 2) {
& "$net\csc.exe" /nologo /unsafe /optimize+ /platform:x64 /target:winexe /codepage:65001 /warn:3 `
  "/out:$(Join-Path $PSScriptRoot 'VitralDock.exe')" "/win32icon:$src\vitral.ico" "/resource:$src\vidrio.hlsl,vidrio.hlsl" "/resource:$src\vitral.ico,vitral.ico" "/resource:$src\ingles.txt,ingles.txt" $dentro $refs "$src\Grafico.cs" "$src\Apps.cs" "$src\Abre.cs" "$src\Signos.cs" "$src\Portal.cs" "$src\Enviar.cs" "$src\Granos.cs" "$src\Dock.cs" "$src\Panel.cs" "$src\Barra.cs" "$src\TeclaWin.cs" "$src\Placa.cs" "$src\Vidrio.cs" "$src\Hoja.cs" "$src\MenuVidrio.cs" "$src\MenuApps.cs" "$src\Centro.cs" "$src\Musica.cs" "$src\Oyente.cs" "$src\Superior.cs" "$src\Menus.cs" "$src\Avisos.cs" "$src\Cambio.cs" "$src\Busca.cs" "$src\Preferencias.cs" "$src\Varios.cs" "$src\Emergentes.cs" "$src\Rafagas.cs" "$src\Buscador.cs" "$src\Indicador.cs" "$src\Ventanas.cs" "$src\Bandeja.cs" "$src\Recorte.cs" "$src\Proyectar.cs" "$src\Mas.cs" "$src\Carpetas.cs" "$src\Panorama.cs" "$src\Genio.cs" "$src\Malla.cs" "$src\Tema.cs" "$src\Botones.cs" "$src\Llamadas.cs" "$src\Estable.cs" "$src\Parpadeo.cs" "$src\Apertura.cs" "$src\Recorrido.cs" "$src\Fugas.cs" "$src\Fluidez.cs" "$src\Inicio.cs" "$src\Portapapeles.cs" "$src\Grupos.cs" "$src\Vistazo.cs" "$src\Estante.cs" "$src\Insignias.cs" "$src\Widgets.cs" "$src\Piezas.cs" "$src\Vivo.cs" "$src\Mezclador.cs" "$src\Citas.cs" "$src\Papelera.cs" "$src\Memoria.cs" "$src\Redes.cs" "$src\Letrista.cs" "$src\Rincon.cs" "$src\Pase.cs" "$src\Esquinas.cs" "$src\Timbres.cs" "$src\Gemelo.cs" "$src\Bienvenida.cs" "$src\Idioma.cs" "$src\Actualiza.cs" "$src\Firme.cs"
if ($LASTEXITCODE -ne 0) { throw "La compilación falló." }
  if ($vuelta -eq 1) { Start-Process $exe -ArgumentList "--efectos `"$efectos`"" -Wait; if (-not (Test-Path $efectos)) { throw "No se pudieron preparar los efectos." }; $dentro = @("/resource:$efectos,efectos.bin") }
}
Remove-Item $efectos
'Listo: VitralDock.exe'
