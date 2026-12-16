<#
.SYNOPSIS
    Empaqueta el proyecto AdoptaUnNuevoAmigo en un archivo .zip limpio
    excluyendo carpetas generadas (.git, bin, obj, node_modules, .vs, wwwroot/assets).
#>
param(
    [string]$Salida = (Join-Path (Split-Path -Parent $PSScriptRoot) "AdoptaUnNuevoAmigo_EntregaFinal.zip")
)

$ErrorActionPreference = "Stop"
$raiz = Split-Path -Parent $PSScriptRoot
$tempDir = Join-Path $env:TEMP ("adopta_zip_" + [guid]::NewGuid().ToString("N"))

try {
    New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

    $excluirCarpetas = @(".git", ".vs", "bin", "obj", "node_modules", "TestResults")
    $excluirArchivos = @("*.user", "*.suo", "*.zip")

    $robocopyArgs = @(
        $raiz,
        $tempDir,
        "/E",
        "/NFL", "/NDL", "/NJH", "/NJS", "/NC", "/NS",
        "/XD"
    ) + $excluirCarpetas + @("/XF") + $excluirArchivos

    & robocopy @robocopyArgs | Out-Null
    if ($LASTEXITCODE -gt 7) {
        throw "Robocopy falló con código $LASTEXITCODE."
    }

    if (Test-Path $Salida) {
        Remove-Item -Force $Salida
    }

    Compress-Archive -Path (Join-Path $tempDir "*") -DestinationPath $Salida -CompressionLevel Optimal
    $tamanoMb = [math]::Round((Get-Item $Salida).Length / 1MB, 2)
    Write-Host "Paquete limpio generado en: $Salida ($tamanoMb MB)"
}
finally {
    if (Test-Path $tempDir) {
        Remove-Item -Recurse -Force $tempDir -ErrorAction SilentlyContinue
    }
}
