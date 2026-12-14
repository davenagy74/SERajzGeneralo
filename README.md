# SERajzGeneralo IV

[Full English documentation](README.en.md) · [Fictional demo scenario](docs/DEMO.en.md)

A Windowsos WinForms alkalmazás Solid Edge modellekből készít műszaki rajzokat. A **4.0.0-rc1** kiadásjelölt lemez-, szelvény- és gyártmányrajzokat kezel. A fő funkciók a natív lépték, a lemez- és szelvényméretezés, a gyártmánykimutatás és gyártmánylista, a táblázatfrissítés, a helyi JSON gyorsítótár, valamint az Excel-, PDF- és DWG-export.

## Rendszerkövetelmények

- Windows x64, telepített Solid Edge 2023 és regisztrált Solid Edge COM típuskönyvtárak.
- Visual Studio 2022, .NET asztali fejlesztési munkaterhelés és .NET Framework 4.8 Developer Pack. A projekt C# 7.3 nyelvi beállítást használ x64 konfigurációban.
- Futtatáshoz saját, jogszerűen használható Solid Edge DFT rajzsablon. A sablon útvonala helyi beállítás.

## Fordítás

A Visual Studio Developer PowerShell ablakából, a repo gyökerében:

```powershell
MSBuild.exe .\SERajzGeneralo.sln /t:Build /p:Configuration=Debug /p:Platform=x64
```

Az alkalmazás a `SERajzGeneralo/bin/x64/Debug/` mappába kerül. Az elsődleges eljárás a Solid Edge COM referenciafeloldásával állítja elő az Interop burkolókat.

Ha a `ResolveComReferences` / `ResolveComReference` lépés elakad, használj a saját Solid Edge 2023 telepítésedből előállított, korábban ellenőrzött Interop DLL-eket. Az előző működő eljárás egy sikeres helyi Release x64 build burkolóit használta. A hat fájl neve `Interop.SolidEdge{Constants,Draft,Framework,FrameworkSupport,Geometry,Part}.dll`. A forráskiadás ezeket nem tartalmazza. A binárisok mappájának teljes útvonalát add át az alábbi paraméterrel:

```powershell
$interop = (Resolve-Path (Read-Host 'A helyi Interop DLL-ek mappája')).Path
$targets = (Resolve-Path .\Build\LocalInterop.targets).Path
MSBuild.exe .\SERajzGeneralo\SERajzGeneralo.csproj /t:Build /p:Configuration=Debug /p:Platform=x64 "/p:CustomAfterMicrosoftCommonTargets=$targets" "/p:SolidEdgeInteropDir=$interop" /p:GenerateResourceMSBuildRuntime=CurrentRuntime /p:GenerateResourceMSBuildArchitecture=CurrentArchitecture /m:1
```

A tartalék eljárás a hat helyi burkolót a kimenet mellé másolja. A helyi `app.ico` és `se_logo.png` opcionális arculati fájlok.

A C# tesztek újrafordítása és futtatása ugyanabban a fejlesztői PowerShell ablakban:

```powershell
.\Build\Test.ps1 -SolidEdgeInteropDir $interop
```

## Állapot és korlátozások

A kiadásjelölt töretlen rajznézeteket generál. Az intelligens nézettörés a IV. verzióban kísérleti és kikapcsolt funkció. A C# tesztek a geometriai és kimutatási logikát ellenőrzik. A COM-integráció és a rajzi kimenet kézi ellenőrzéséhez Solid Edge 2023 és elkülönített mintafájlok szükségesek. A generálás és az export a bemenetek mellett hozhat létre vagy cserélhet ki kimeneti fájlokat.

Lásd a [változásnaplót](CHANGELOG.md) és a [fejlesztési tervet](ROADMAP.md).

## English summary

SERajzGeneralo IV is a Windows x64 WinForms tool for creating and updating drawings from Solid Edge 2023 models. It supports plate and profile dimensions, assembly reports, and Excel, PDF and DWG exports. Build with Visual Studio 2022 and the .NET Framework 4.8 Developer Pack. The COM interop files must be generated locally from Solid Edge. Version 4.0.0-rc1 uses unbroken drawing views.
