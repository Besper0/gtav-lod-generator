$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish src/Besper.Lod.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o dist/BesperLodTool
    if ($LASTEXITCODE -ne 0) { throw 'Windows derlemesi basarisiz.' }
    Copy-Item README_TR.md dist/BesperLodTool/
    Copy-Item DEPENDENCIES.json dist/BesperLodTool/
    Copy-Item TEST_SONUCU.txt dist/BesperLodTool/
    Copy-Item licenses dist/BesperLodTool/ -Recurse -Force
    Write-Host 'Hazir: dist/BesperLodTool/BesperLodTool.exe'
}
finally { Pop-Location }
