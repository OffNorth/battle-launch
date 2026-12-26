# Branche le menu de mod sur Marlow Bay déjà lancé, sans modifier le jeu : on demande à son moteur .NET de charger MarlowMod.Hook.dll.
param([int]$Id = 0)
$ErrorActionPreference = 'Stop'
if (-not $Id) {
    $game = @(Get-Process -Name 'MarlowBay' -ErrorAction SilentlyContinue)
    if (-not $game) { Write-Host 'Start Marlow Bay first, then run this script.' -ForegroundColor Yellow; exit 1 }
    $Id = $game[0].Id
}
$hook = Join-Path $PSScriptRoot 'MarlowMod.Hook.dll'
if (-not (Test-Path $hook) -or -not (Test-Path (Join-Path $PSScriptRoot 'MarlowMod.Menu.dll'))) { Write-Host 'Extract the whole zip first (right click, Extract All).' -ForegroundColor Yellow; exit 1 }

# Canal de diagnostic de .NET : un tube nommé sous Windows, une prise locale ailleurs.
if ($env:OS -eq 'Windows_NT') { $name = "dotnet-diagnostic-$Id" }
else { $name = (Get-ChildItem "/tmp/dotnet-diagnostic-$Id-*-socket" | Select-Object -First 1).FullName }
$pipe = New-Object System.IO.Pipes.NamedPipeClientStream('.', $name, [System.IO.Pipes.PipeDirection]::InOut)
try {
    $pipe.Connect(5000)
    # Message « ApplyStartupHook » : en-tête de 20 octets, puis le chemin en UTF-16 précédé de sa longueur.
    $path = [System.Text.Encoding]::Unicode.GetBytes($hook + [char]0)
    $msg = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter($msg)
    $w.Write([System.Text.Encoding]::ASCII.GetBytes("DOTNET_IPC_V1`0"))
    $w.Write([UInt16](20 + 4 + $path.Length))
    $w.Write([byte]4); $w.Write([byte]7); $w.Write([UInt16]0)
    $w.Write([UInt32]($path.Length / 2)); $w.Write($path)
    $bytes = $msg.ToArray()
    $pipe.Write($bytes, 0, $bytes.Length); $pipe.Flush()
    $back = New-Object byte[] 24
    $got = 0; while ($got -lt 24) { $n = $pipe.Read($back, $got, 24 - $got); if ($n -le 0) { break }; $got += $n }
    if ($got -ge 18 -and $back[17] -eq 0) { Write-Host 'Mod loaded. In the game: Insert or F1 = menu, F2 = teleport, F3 = fly.' -ForegroundColor Green }
    else { Write-Host ('The game refused (code {0:X8}).' -f [BitConverter]::ToUInt32($back, 20)) -ForegroundColor Red; exit 1 }
}
finally { $pipe.Dispose() }
