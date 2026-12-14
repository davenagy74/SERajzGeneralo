# SERajzGeneralo IV

SERajzGeneralo is a Windows desktop utility that creates and updates Solid Edge technical drawings in batches. Version **4.0.0-rc1** targets Solid Edge 2023 and has a Hungarian user interface. See the [Hungarian README](README.md) or follow the [fictional demo](docs/DEMO.en.md).

## What it does

| Workflow | Inputs and outputs |
| --- | --- |
| Plate and profile drawings | Select part or sheet-metal models (`.par`, `.psm`) and a Draft template. The tool analyzes geometry, updates the model's Comments property, generates native views and adds dimensions where the geometry supports them. |
| Assembly drawings | Select an assembly (`.asm`) to create drawing views without automatic part dimensioning. |
| Assembly reports | Inspect occurrences from a main assembly. Create a detailed quantity table or a simple product list in a Draft drawing, manage existing tables, and export report data to `.xlsx`. A local JSON cache can be reused after confirmation. |
| Drawing updates | Update existing Draft drawings (`.dft`) and export PDF and DWG next to the drawings. |

The drawing sheet's scale is linked to its main view through Solid Edge. The interface provides file-level status, a collapsible log and a stop request that takes effect between files.

## Architecture

- [Program.cs](SERajzGeneralo/Program.cs) starts the WinForms interface on an STA thread. [Form8.cs](SERajzGeneralo/Form8.cs) handles file selection, templates, batch commands and status.
- [SolidEdgeWorker.cs](SERajzGeneralo/SolidEdgeWorker.cs) orchestrates batches. Its connection, geometry, property, drawing and export operations are split across partial-class files. The [OLE message filter](SERajzGeneralo/OleMessageFilter.cs) handles temporarily rejected COM calls.
- [PlateDimensioner.cs](SERajzGeneralo/PlateDimensioner.cs) and [SectionDimensioner.cs](SERajzGeneralo/SectionDimensioner.cs) apply Solid Edge dimensions. Separate geometry and layout helpers handle the calculations.
- [AssemblyOccurrenceReader.cs](SERajzGeneralo/AssemblyOccurrenceReader.cs) reads the occurrence tree through COM. [AssemblyReport.cs](SERajzGeneralo/AssemblyReport.cs) computes quantities separately from COM, groups parts by their immediate product assembly, and reports parts without an assigned product separately. Draft table creation, the local JSON cache and Excel export are separate components.

## Requirements

- Windows x64 with Solid Edge 2023 installed and its COM type libraries registered.
- Visual Studio 2022 with the **.NET desktop development** workload and the **.NET Framework 4.8 Developer Pack**. The x64 project uses **C# 7.3**.
- A locally available Solid Edge Draft template you are authorized to use. The drawing interface expects a landscape A4 template.
- Six Solid Edge COM wrappers, generated locally. The repository excludes proprietary runtime binaries and optional local branding assets.

## Build from source

From a Visual Studio Developer PowerShell in the repository root:

```powershell
MSBuild.exe .\SERajzGeneralo.sln /t:Build /p:Configuration=Debug /p:Platform=x64
```

The executable is written to `SERajzGeneralo/bin/x64/Debug/`. The default build resolves the registered Solid Edge COM libraries.

If MSBuild stalls at `ResolveComReferences` or `ResolveComReference`, use verified wrappers already generated from your own Solid Edge 2023 installation, for example from a successful Release x64 build. The required DLLs are `Interop.SolidEdgeConstants.dll`, `Interop.SolidEdgeDraft.dll`, `Interop.SolidEdgeFramework.dll`, `Interop.SolidEdgeFrameworkSupport.dll`, `Interop.SolidEdgeGeometry.dll` and `Interop.SolidEdgePart.dll`. Point the checked-in fallback targets at the folder containing those files:

```powershell
$interop = (Resolve-Path (Read-Host 'Folder containing the local Interop DLLs')).Path
$targets = (Resolve-Path .\Build\LocalInterop.targets).Path
MSBuild.exe .\SERajzGeneralo\SERajzGeneralo.csproj /t:Build /p:Configuration=Debug /p:Platform=x64 "/p:CustomAfterMicrosoftCommonTargets=$targets" "/p:SolidEdgeInteropDir=$interop" /p:GenerateResourceMSBuildRuntime=CurrentRuntime /p:GenerateResourceMSBuildArchitecture=CurrentArchitecture /m:1
```

The fallback copies the six wrappers next to the executable.

## Test

In the same Developer PowerShell, set `$interop` to the local wrapper folder as shown above and run:

```powershell
.\Build\Test.ps1 -SolidEdgeInteropDir $interop
```

The script compiles and runs the six C# test programs in [Tests](Tests/). They exercise plate dimension layout, profile geometry, the experimental break planner, assembly quantities, report table layout, the JSON cache and workbook output. The [manual demo](docs/DEMO.en.md) covers the Solid Edge integration, generated views and drawing exports.

## 4.0.0-rc1 limitations

- Drawing views are unbroken. Intelligent view breaks and their scale optimization remain experimental and disabled in the application.
- Automatic dimensions depend on the geometry and generated view. Review generated dimensions, scale and table placement before using a drawing in production.
- Generation can update the model's Comments property. The application writes outputs beside the input files and can replace existing DFT, PDF and DWG files. Use copies for evaluation.
- Assembly counting expects repeated instances of the same assembly file to have consistent direct components. Inconsistent component lists and circular references are rejected.
- The standalone tests do not exercise live COM behavior. See the [changelog](CHANGELOG.md) and [roadmap](ROADMAP.md) for release scope.
