# SERajzGeneralo – projektkontextus

## Projektbeállítások

- Klasszikus WinForms `WinExe`, **.NET Framework 4.8**. Mindkét x64 konfiguráció explicit **C# 7.3** beállítást használ. Az x64 kimenet a projektmappához képest `bin\x64\Debug\` vagy `bin\x64\Release\`.
- A megoldás Any CPU konfigurációkat is tartalmaz. A projekt alapértelmezett platformja `AnyCPU`, ha nincs átadva platform. A Debug|AnyCPU tényleges célja x64, a Release|AnyCPU célja AnyCPU. Ezekben nincs explicit `LangVersion`.
- A projekt hat Solid Edge COM típuskönyvtárat hivatkozik (`SolidEdgeConstants`, `SolidEdgeDraft`, `SolidEdgeFramework`, `SolidEdgeFrameworkSupport`, `SolidEdgeGeometry`, `SolidEdgePart`). A burkolókat a `tlbimp` állítja elő, az interop típusok beágyazása ki van kapcsolva.

## Fő osztályok és belépési pontok

| Típus | Hely és szerep |
| --- | --- |
| `Program` | [Program.cs](SERajzGeneralo/Program.cs), az STA jelölésű `Main` indítja a `Form1` ablakot. |
| `Form1` | [Form8.cs](SERajzGeneralo/Form8.cs) és `Form8.Designer.cs`. A `BuildCustomUI` építi a felületet, a `LoadBrandAssets` és a `LoadLastTemplate` tölti be az arculati fájlokat és az utolsó sablonútvonalat. A `BtnStart_Click` és a `BtnUpdateExport_Click` indítja a két kötegelt műveletet. |
| `WorkMode` | A [SolidEdgeWorker.cs](SERajzGeneralo/SolidEdgeWorker.cs) felsorolása (`Lemez`, `Elem`, `Gyartmany`). |
| `SolidEdgeWorker` | A [SolidEdgeWorker.cs](SERajzGeneralo/SolidEdgeWorker.cs) tartalmazza a generálási köteget és a `ProcessSingleFile` modellkezelését. |
| `OleMessageFilter` | Az [OleMessageFilter.cs](SERajzGeneralo/OleMessageFilter.cs) kezeli az OLE üzenetszűrőt. Az átmenetileg visszautasított COM-hívást (`dwRejectType == 2`) 150 ms múlva próbáltatja újra. |

A [projektfájl](SERajzGeneralo/SERajzGeneralo.csproj) a `Form8.cs` párt fordítja. A mappában található korábbi `Form2`–`Form7` fájlok kívül esnek a fordítási listán.

- [SolidEdgeWorker.Connection.cs](SERajzGeneralo/SolidEdgeWorker.Connection.cs) – `ConnectToSolidEdge` és a kimutatás diagnosztikai belépési pontjai.
- [SolidEdgeWorker.Geometry.cs](SERajzGeneralo/SolidEdgeWorker.Geometry.cs) – `AnalyzeGeometry`, testkiválasztás és geometriai segédmetódusok.
- [SolidEdgeWorker.Properties.cs](SERajzGeneralo/SolidEdgeWorker.Properties.cs) – `WriteCommentProperty`, a modell adatlapjának kezelése.
- [SolidEdgeWorker.Drawing.cs](SERajzGeneralo/SolidEdgeWorker.Drawing.cs) – `CreateDrawing`, lépték, vetületek és méretezés.
- [SolidEdgeWorker.Export.cs](SERajzGeneralo/SolidEdgeWorker.Export.cs) – `RunUpdateAndExport`, `UpdateAndExportDrawing`, PDF és DWG.

## Solid Edge COM kapcsolat

A generálás és az export sorosan, közvetlenül a WinForms STA szálán fut. A felület a naplózásnál és fájlonként `Application.DoEvents()` hívással dolgozza fel az üzeneteket. A leállítási jelzőt a következő fájl előtt ellenőrzi a worker. Az önálló kimutatás-ellenőrzés a modális [AssemblyReportForm.cs](SERajzGeneralo/AssemblyReportForm.cs) ablakból külön STA szálon fut.

A `ConnectToSolidEdge` először a futó `SolidEdge.Application` példányt kéri le `Marshal.GetActiveObject` hívással. Sikertelenség esetén COM-on keresztül új példányt hoz létre, és láthatóvá teszi. A köteg elején regisztrálja az OLE szűrőt és kikapcsolja a Solid Edge riasztásait. A `finally` ágban a `DisplayAlerts` értékét `true`-ra állítja, majd visszavonja a szűrőt. A dokumentumok megnyitása, mentése és bezárása körül `DoIdle` hívások vannak. Az alkalmazáspéldányt futva hagyja.

## Rajzgenerálás és export

1. A fájllista több `.par`, `.psm`, `.asm` és `.dft` fájlt fogad. A generálás érvényes DFT sablont kér, a rajzfájlokat kihagyja. Lemez és Elem módban az ASM fájlokat is kiszűri, és választható az L/E névelőtag szerinti szűrés.
2. Lemez és Elem módban a worker megnyitja a modellt. Az `AnalyzeGeometry` az első modelltest síklapjai, élei és vetületi kiterjedései alapján becsli a méreteket és a főnézet tájolását. Tartalék útvonal a `GetExactRange`. A modellméreteket méterről milliméterre váltja. Lemez módban a Comments/Megjegyzés értéke `hossz×szélesség×vastagság` (a fájlban `x` az elválasztó), Elem módban az első kötőjel utáni részbe kerül a kerekített hossz. A modell mentése és bezárása megelőzi a DFT létrehozását.
3. A `CreateDrawing` a sablonból új DFT-t hoz létre, az aktív laphoz modellhivatkozást és főnézetet rendel (`AddPartView` vagy `AddAssemblyView`). A főnézet kezdő léptékét a befoglaló méretek és a rögzített rajzterület alapján számítja a `1, 0.5, 0.2, 0.1, 0.05, 0.04, 0.02, 0.01` sorból. A kód a lapléptéket a főnézethez köti, tartalékként `SetDefaultDrawingViewScale`-t hív, és frissíti a tulajdonságszövegeket.
4. Mindhárom mód jobb oldali vetületet készít. Elem módban felfelé, Gyártmány módban lefelé hajtott vetület is készül. A `DimensionViewComplete` Lemez és Elem módban befoglaló, furat- és letörésméreteket próbál elhelyezni a főnézeten, Elem módban a felső vetületen is. Az `AddOverallDimensions` az oldalnézet vízszintes befoglalóját méretezi. A DFT a modell mellé kerül.
5. A külön **Frissítés és export** művelet a listában lévő DFT-ket és a modellek mellől megtalált azonos nevű DFT-ket dolgozza fel. Minden lapon megkísérli a nézetek frissítését, frissíti a tulajdonságszövegeket, menti a DFT-t, majd PDF-et és DWG-t ír mellé. A napló és a folyamatjelző fájlonként frissül. A sikeres generálás kék, a sikeres frissítés és export zöld.

## Eltérések és pontosítások az AGENTS.md-hez

- **UI-szál.** A feldolgozás szinkron módon a felületi szálon fut. A `DoEvents` idején kezelhetők a felületi üzenetek.
- **Dokumentumtulajdonlás.** A modell és az exportálandó DFT megnyitása után a `finally` ág mindig megkísérli a bezárást, ha kapott dokumentumobjektumot. A kód nem ellenőrzi, hogy azt korábban a felhasználó nyitotta-e meg. A meglévő azonos nevű DFT/PDF/DWG kimenetet a program a mentés előtt törli.
- **Gyártmány mód.** A főnézet tájolása az alapértelmezett `5`, a lépték számítása a rögzített `100 × 100 × 10 mm` adatokból indul. Ebben a módban nincs modellgeometriai elemzés, adatlapírás vagy automatikus méretezés.

## Elem–gyártmány kimutatás

- [AssemblyOccurrenceReader.cs](SERajzGeneralo/AssemblyOccurrenceReader.cs) járja be a fő ASM-et. A közvetlen ASM komponensek a gyártmányok. Az [AssemblyReport.cs](SERajzGeneralo/AssemblyReport.cs) COM-függetlenül összesít, és külön kezeli a gyártmányhoz nem rendelt elemeket.
- Az Elem / Szelvény mód bekapcsolható rajzi kimutatása a fő ASM-et egyszer olvassa be a fájlciklus előtt. A köteg újból felhasználja a kapott jelentést, és ebben az üzemmódban kihagyja az adatlapírást és a modell mentését.
- Az [AssemblyReportTable.cs](SERajzGeneralo/AssemblyReportTable.cs) natív táblát illeszt be a DFT mentése előtt. A sablon négy keretvonalából határozza meg a rögzített jobb felső sarkot, és a lap nézeteinek és méreteinek kiterjedésével ellenőrzi a helyet. Az azonosíthatatlan keretet vagy a helyhiányt naplózza. A meglévő DFT-k exportálási útvonala külön marad.

A leírás forráskód-ellenőrzésen alapul. A Solid Edge 2023 alatti tényleges COM-viselkedést futtatással nem ellenőriztem.


## Aktuális fejlesztési állapot (IV. verzió)

- A rajzgenerálás minden üzemmódban a töretlen nézetek útvonalát használja. A rajzpecsét léptéke natívan a fő rajznézetet követi.
- Az intelligens nézettörés és a hozzá tartozó léptékoptimalizálás kísérleti állapotban maradt, a IV. verzióban nem érhető el. A forráskódot az `ExperimentalViewBreaksEnabled` kapcsoló különíti el az aktív feldolgozástól. A [tervező](SERajzGeneralo/SectionBreakPlanner.cs), a [tesztjei](Tests/SectionBreakPlannerTests.cs) és a [diagnosztikai eszköz](SERajzGeneralo/Diagnostics/BreakPairReader/BreakPairReader.csproj) megmaradtak.

### Későbbi fejlesztések

- Átláthatóbb, moduláris kezelőfelület.
- Automatikus csavarszámláló.
- Automatizált csavarbehelyezés.
- Solid Edge Draft Add-In.
- Az intelligens nézettörés felülvizsgálata.
- További méretezési finomítások.
