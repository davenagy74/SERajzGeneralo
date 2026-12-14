param([Parameter(Mandatory = $true)][string]$SolidEdgeInteropDir)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'SERajzGeneralo'
$output = Join-Path $project 'obj\x64\Debug\SourceTests'
$msbuild = Get-Command MSBuild.exe -CommandType Application
$compiler = Join-Path (Split-Path -Parent $msbuild.Source) 'Roslyn\csc.exe'
New-Item -ItemType Directory -Force -Path $output | Out-Null

$references = @('System.Xml.Linq.dll', 'System.IO.Compression.dll',
    'System.IO.Compression.FileSystem.dll', 'System.Runtime.Serialization.dll')
foreach ($suffix in 'Constants', 'Draft', 'Framework', 'FrameworkSupport', 'Geometry', 'Part') {
    $dll = Join-Path $SolidEdgeInteropDir "Interop.SolidEdge$suffix.dll"
    Copy-Item -LiteralPath $dll -Destination $output
    $references += (Resolve-Path -LiteralPath $dll).Path
}
$referenceArguments = foreach ($reference in $references) { "/r:$reference" }
$sources = @('AssemblyReport', 'AssemblyReportExcel', 'AssemblyReportCache', 'AssemblyOccurrenceReader',
    'AssemblyReportTableSettings', 'PlateDimensionLayout', 'SectionGeometryAnalysis', 'SectionBreakPlanner') |
    ForEach-Object { Join-Path $project "$_.cs" }

foreach ($test in Get-ChildItem -LiteralPath (Join-Path $root 'Tests') -Filter '*Tests.cs' | Sort-Object Name) {
    $exe = Join-Path $output ($test.BaseName + '.exe')
    & $compiler /nologo /langversion:7.3 /platform:x64 "/out:$exe" @referenceArguments @sources $test.FullName
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $($test.Name)" }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Test failed: $($test.Name)" }
    Write-Output "Passed: $($test.BaseName)"
}
