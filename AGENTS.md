# AGENTS.md – SERajzGeneralo

## 1. Projektazonosítás

- Projekt neve: SERajzGeneralo
- Megnevezés: Solid Edge automatikus rajzgeneráló
- Programozási nyelv: C#
- Felhasználói felület: Windows Forms (WinForms)
- Fejlesztõkörnyezet: Visual Studio 2022
- Célplatform: Windows x64
- CAD rendszer: Solid Edge 2023
- Kapcsolat: Solid Edge COM API
- Namespace: SERajzGeneralo
- Kommunikáció nyelve: magyar

A tényleges .NET-verziót, C# nyelvi verziót, függõségeket és projektbeállításokat a meglévõ projektfájlból kell meghatározni. Ezeket engedély nélkül nem szabad megváltoztatni.

## 2. A program célja

A program Solid Edge modellekbõl automatikusan készít mûszaki rajzokat, kötegelt feldolgozással.

Bemeneti fájltípusok:

- .par – alkatrész
- .psm – lemezalkatrész
- .asm – összeállítás

Kimeneti fájltípusok:

- .dft – Solid Edge mûszaki rajz
- .pdf – exportált rajz
- .dwg – exportált rajz

Üzemmódok:

- Lemez
- Elem / Szelvény
- Gyártmány

Fõ funkciók és fejlesztési célok:

- Modellgeometria elemzése.
- Befoglaló méretek meghatározása.
- Comments / Megjegyzés tulajdonság kitöltése.
- Rajzgenerálás DFT sablon alapján.
- Rajznézetek létrehozása.
- Automatikus léptékválasztás.
- Befoglaló méretek elhelyezése.
- Meglévõ rajzok frissítése.
- PDF és DWG export.
- Feldolgozási állapotok megjelenítése.

Az aktuálisan implementált funkciókat mindig a forráskód alapján kell ellenõrizni.

## 3. Általános fejlesztési szabályok

- Mindig az aktuális helyi forráskódból dolgozz.
- Módosítás elõtt vizsgáld meg az érintett metódusokat és függõségeiket.
- A meglévõ mûködõ funkciókat õrizd meg.
- Csak a feladat megoldásához szükséges fájlokat módosítsd.
- Törekedj a lehetõ legkisebb, célzott módosításra.
- Ne írj újra teljes osztályokat indokolatlanul.
- Ne végezz kéretlen refaktorálást.
- Ne változtass meg mûködõ algoritmusokat pusztán stílusbeli okokból.
- Tartsd meg a meglévõ elnevezési és kódolási konvenciókat.
- Ne törölj meglévõ funkciót külön engedély nélkül.
- Ne telepíts új NuGet-csomagot vagy külsõ függõséget jóváhagyás nélkül.
- Ne módosítsd a projekt célplatformját vagy keretrendszerét engedély nélkül.
- A feladat hatókörén kívüli hibákat jelezd, de ne javítsd automatikusan.

Eltérés esetén az aktuális forráskód határozza meg a program tényleges állapotát. Ez a dokumentum nem helyettesíti a forráskód ellenõrzését.

## 4. Keretfelhasználás optimalizálása

A fejlesztés során kiemelt szempont az AI használati keretének takarékos felhasználása.

- Ne olvasd be minden feladatnál újra a teljes projektet.
- Elõször célzott kereséssel azonosítsd az érintett fájlokat és metódusokat.
- Csak a szükséges kódrészleteket és függõségeket vizsgáld meg.
- Ne elemezd a feladathoz nem kapcsolódó fájlokat.
- Ne generálj feleslegesen teljes forrásfájlokat a válaszban.
- Ne ismételd meg a már ismert projektinformációkat.
- Ne adj hosszú elméleti magyarázatokat, ha azok nem szükségesek.
- Ne készíts több alternatív megoldást, ha egy megfelelõ megoldás egyértelmû.
- Ne indíts szükségtelen internetes kereséseket.
- Ne futtass ismételten változatlan állapotú buildet.
- Ne használj párhuzamos ügynököket egyszerû feladatokhoz.
- Egyszerre egy jól körülhatárolt feladaton dolgozz.
- A válaszok legyenek rövidek, konkrétak és gyakorlatiasak.

A takarékosság nem mehet a helyesség, adatbiztonság vagy COM-stabilitás rovására.

Alapértelmezetten kihagyandó mappák:

- bin/
- obj/
- .vs/
- .git/
- packages/
- TestResults/

Ezeket csak akkor vizsgáld, ha a konkrét feladat indokolja.

## 5. Módosítások engedélyezése

Kis, egyértelmûen kért módosítások közvetlenül elvégezhetõk.

Példák:

- Felirat módosítása.
- Gomb színének megváltoztatása.
- Egyszerû fordítási hiba javítása.
- Egyértelmû, kis hatókörû programhiba javítása.

Nagyobb vagy kockázatos módosítás elõtt készíts rövid megvalósítási tervet, és várj jóváhagyásra.

Példák:

- Új összetett funkció.
- COM dokumentuméletciklus módosítása.
- Rajzgenerálási algoritmus átalakítása.
- Több osztályt érintõ szerkezeti változtatás.
- Geometriai számítás módosítása.
- Új külsõ függõség.
- Projektbeállítások módosítása.

Ha a felhasználó csak elemzést vagy véleményt kér, ne módosíts fájlokat.

## 6. Solid Edge COM szabályok

Kizárólag Solid Edge 2023-mal kompatibilis megoldásokat használj.

- Ne találj ki nem létezõ COM API-metódusokat vagy tulajdonságokat.
- Elsõdlegesen a meglévõ mûködõ API-hívásokat használd referenciaként.
- Bizonytalanság esetén ellenõrizd az elérhetõ interop típusokat vagy a hivatalos API-dokumentációt.
- Jelezd, ha egy API-hívás kompatibilitása nem ellenõrizhetõ.
- Tartsd meg a megfelelõ STA szálkezelést.
- Õrizd meg az OleMessageFilter mûködését.
- Ne vezess be párhuzamos COM feldolgozást külön jóváhagyás nélkül.
- Ne add át ellenõrizetlenül a COM objektumokat másik szálnak.
- Ügyelj a COM objektumok élettartamára és az RCW kezelésére.
- Ne szabadíts fel olyan COM objektumot, amelyet más kódrész még használhat.
- Dokumentum bezárása után ne használd annak COM objektumait.
- Ne zárj be a felhasználó által megnyitott dokumentumokat automatikusan.
- Ne állítsd le a felhasználó Solid Edge példányát.
- Ne használj indokolatlan várakozásokat a COM hibák elfedésére.
- A DoIdle hívásokat indokolt helyen alkalmazd.

A COM hibák javításánál az objektumélettartam és a tényleges hibaforrás vizsgálata elsõbbséget élvez az általános újrapróbálkozással szemben.

## 7. Ismert COM hiba

Korábban elõfordult hiba:

HRESULT 0x800401FD – CO_E_OBJNOTCONNECTED

A hiba az adatlap írása után, a rajz létrehozása elõtt jelentkezett.

Korábbi vizsgálatok alapján lehetséges kiváltó okok:

- Ideiglenes rajznézet létrehozása és azonnali törlése.
- COM versenyhelyzet.
- Dokumentumok nem megfelelõ sorrendû bezárása.
- Érvénytelen RCW vagy COM referencia használata.

Követendõ megoldási irány:

- Ne használj ideiglenes rajznézetet a lépték meghatározására.
- A léptéket matematikailag számítsd ki a dimsMm adatokból.
- Lehetõleg elsõre a megfelelõ chosenScale értékkel hozd létre a nézetet.
- Õrizd meg a biztonságos dokumentumzárási sorrendet.
- Indokolt esetben alkalmazz DoIdle hívást.
- Anchor dokumentumot csak igazolt szükség esetén használj.

A korábban problémát okozó megoldásokat ne vezesd vissza.

## 8. Rajzlépték kezelése

A rajzlépték kiválasztása matematikai számítással történjen, a modell méretei és a rendelkezésre álló rajzterület alapján.

A korábban használt léptékértékek például:

1, 0.5, 0.2, 0.1, 0.05, 0.04, 0.02, 0.01

A meglévõ léptéklistát és kiválasztási algoritmust külön kérés nélkül ne módosítsd.

A rajznézet léptéke és a rajzkeretben megjelenõ lépték legyen összhangban.

Korábban alkalmazott API-hívások:

- mainView.ScaleFactor = chosenScale
- sheet.SheetSetup.DrawingViewForSheetScale = mainView
- SetDefaultDrawingViewScale – szükség esetén fallback
- draftDoc.UpdatePropertyTextDisplay()

A pontos API-aláírásokat és alkalmazási sorrendet a meglévõ forráskód alapján ellenõrizd.

Ügyelj a méter és milliméter közötti átváltásra. A mértékegységeket ne feltételezd ellenõrzés nélkül.

## 9. Kódszerkezet

A projekt ismert fõ részei:

Form1:

- Felhasználói felület.
- Fájllista.
- Üzemmódválasztás.
- Feldolgozás indítása és leállítása.
- Állapotjelzés.
- Export vezérlése.

SolidEdgeWorker:

- Solid Edge COM kapcsolat.
- Modellfeldolgozás.
- Geometriai elemzés.
- Adatlap kitöltése.
- Rajzgenerálás.
- Rajzfrissítés.
- Export.

OleMessageFilter:

- COM üzenetszûrés.
- STA mûködés támogatása.

WorkMode:

- Lemez.
- Elem.
- Gyartmany.

Ismert fontos metódusok:

- ProcessSingleFile
- AnalyzeGeometry
- WriteCommentProperty
- CreateDrawing
- UpdateAndExportDrawing
- AddOverallDimensions

A felsorolás tájékoztató jellegû. Az aktuális osztályokat, metódusokat és aláírásokat mindig ellenõrizd.

Az üzleti logika és a Solid Edge feldolgozás lehetõleg maradjon elkülönítve a felhasználói felülettõl.

## 10. Felhasználói felület

Õrizd meg a kialakított modern WinForms megjelenést.

Ismert stílus:

- Sötét fejléc: #0f172a.
- Segoe UI betûtípus.
- Lapos gombok.
- Egységes margók és térközök.
- Fehér hátterû .se logó.
- Átlátható fájllista.

Elrendezési szabályok:

- Méretezésnél vedd figyelembe a ClientSize értéket.
- A fejléc Dock = Top beállítást használ.
- A széles vezérlõk megfelelõ Anchor beállítást kapjanak.
- Ne keletkezzen üres sáv az ablak jobb oldalán.
- A meglévõ MakeButton segédmetódust részesítsd elõnyben.
- Ne generáld újra szükségtelenül a Designer fájlt.
- Ne hozz létre duplikált vezérlõket.
- Ne blokkolj hosszú feldolgozással UI szálat.
- A meglévõ szálbiztos UI-frissítési megoldásokat õrizd meg.

Ismert konstruktor-sorrend:

1. InitializeComponent
2. BuildCustomUI
3. LoadBrandAssets
4. LoadLastTemplate

Állapotszínek:

- Kék: rajz elkészült.
- Zöld: rajz frissítve és exportálva.

A meglévõ állapotjelzéseket ne változtasd meg külön kérés nélkül.

## 11. Erõforrások és fordítás

Ismert erõforrásfájlok:

- app.ico
- se_logo.png

Az erõforrások betöltésénél õrizd meg a meglévõ LoadBrandAssets mûködését és a BaseDirectory alapú elérési utakat.

Fordítás:

- Célplatform: x64.
- A tényleges Output path értéket a projektbeállításokból határozd meg.
- A kimenet gyakran a bin/x64 mappában található.
- Ne feltételezd, hogy a kimenet mindig bin/Debug alatt van.
- Ne töröld automatikusan a bin és obj mappákat.
- Clean + Rebuild csak indokolt esetben történjen.
- A meglévõ Solid Edge COM referenciákat õrizd meg.
- Ne módosítsd engedély nélkül az interop referenciákat vagy a buildkonfigurációt.

## 12. Adatbiztonság

A program valós mûszaki dokumentumokkal dolgozik, ezért az adatbiztonság kiemelten fontos.

- Ne törölj eredeti .par, .psm, .asm vagy .dft fájlokat.
- Ne írj felül meglévõ rajzokat engedély nélkül a fejlesztési tesztek során.
- Teszteléshez lehetõleg másolatokat használj.
- Ne módosíts valós modellfájlokat önálló tesztelés céljából.
- Ne indíts automatikusan kötegelt rajzgenerálást vagy exportot éles adatokon.
- Ne indítsd el automatikusan a Solid Edge alkalmazást teszteléshez.
- Ne küldj projektfájlokat külsõ szolgáltatásoknak külön engedély nélkül.
- Ne módosíts a projektmappán kívüli fájlokat jóváhagyás nélkül.
- Ne tárolj jelszavakat, hozzáférési kulcsokat vagy bizalmas adatokat a forráskódban.

A felhasználó által kezdeményezett, meglévõ rendeltetésszerû programfunkciókat ezek a fejlesztési korlátozások nem írják felül.

## 13. Git és verziókövetés

Ha a projekt Git verziókövetést használ:

- Módosítás elõtt ellenõrizd a munkakönyvtár állapotát.
- Ne írd felül a felhasználó folyamatban lévõ módosításait.
- Ne vond vissza más által készített változtatásokat.
- Ne használj destruktív Git-parancsokat.
- Ne készíts automatikusan commitot külön kérés nélkül.
- Ne végezz automatikus push mûveletet.
- Ne módosítsd a Git elõzményeit.
- A módosítások legyenek könnyen áttekinthetõk és visszavonhatók.

## 14. Tesztelés

Módosítás után:

- Ellenõrizd az érintett kódot.
- Ellenõrizd a változtatás hatókörét.
- Ha a környezet alkalmas rá, végezz célzott x64 buildet.
- Vizsgáld meg az esetleges fordítási hibákat.
- Ne javíts automatikusan a feladattól független hibákat.
- Ne futtasd szükségtelenül többször ugyanazt a buildet.
- Adj rövid kézi tesztelési útmutatót.

A sikeres fordítás nem bizonyítja a Solid Edge COM mûködésének helyességét.

A tényleges rajzgenerálást, dokumentumkezelést és exportot a felhasználó ellenõrzi a Solid Edge 2023 környezetében, kivéve, ha külön engedélyt ad automatizált tesztelésre.

Soha ne állítsd, hogy egy funkció tesztelve vagy mûködõképes, ha a tényleges teszt nem történt meg.

## 15. Tervezett fejlesztések

Kiemelt jövõbeli funkció:

Tekla-szerû elem–gyártmány kapcsolati táblázat.

Cél:

Az elemterven jelenjen meg, hogy az adott elem mely gyártmányokban és milyen darabszámban szerepel.

Tervezett mûködés:

- Gyártmány ASM fájlok bejárása.
- Komponensek azonosítása.
- Elõfordulások számlálása.
- Elem–gyártmány kapcsolatok meghatározása.
- Táblázat létrehozása a DFT rajzon.
- Opcionális Excel-kimenet.

Nyitott kérdések:

- Gyártmányfájlok mappaszerkezete.
- Elem egyedi azonosításának szabálya.
- Beágyazott összeállítások kezelése.
- Ismétlõdõ komponensek számlálása.
- Táblázat formátuma és elhelyezése.
- Excel-kimenet szükségessége.

Ezt a funkciót külön kérés és jóváhagyott megvalósítási terv nélkül ne implementáld.

## 16. Kommunikáció és feladatlezárás

Magyarul, röviden és egyértelmûen kommunikálj.

Egyszerû módosítás után az alábbi információkat add meg:

- Mi változott?
- Mely fájlok módosultak?
- Sikerült-e a fordítás?
- Mit kell kézzel ellenõrizni?

Ne másold be a teljes módosított forráskódot a válaszba, ha a fájlokat már közvetlenül módosítottad.

Ha bizonytalan vagy egy fontos követelményben, kérdezz vissza a módosítás elõtt.

Ha egy feladat nem végezhetõ el biztonságosan, jelezd az akadályt.

## 17. A dokumentum karbantartása

Az AGENTS.md hosszú távú fejlesztési szabályokat tartalmaz.

- Ne módosítsd automatikusan minden fejlesztés után.
- Az AGENTS.md, a PROJECT_CONTEXT.md és az egyéb fejlesztési dokumentációk külön jóváhagyás nélkül nem törölhetõk és nem írhatók felül.
- Új, tartós fejlesztési szabályt csak indokolt esetben javasolj.
- A változások rövid történetét külön CHANGELOG.md fájlban lehet vezetni.
- A részletes technikai dokumentációt szükség esetén külön fájlban tárold.
- Ne halmozz fel elavult vagy ismétlõdõ utasításokat.

Elsõdleges cél: stabil, karbantartható, Solid Edge 2023-kompatibilis alkalmazás fejlesztése minimális szükséges módosítással és takarékos AI keretfelhasználással.

## 18. A IV. verzió állapota

Az intelligens nézettörés és a hozzá tartozó léptékoptimalizálás kísérleti funkció, a IV. verzióban nem érhetõ el. A megõrzött fejlesztési elemeket és a késõbbi feladatokat a PROJECT_CONTEXT.md sorolja fel.
