Solid Edge 2023 natív nézettörés tulajdonságainak csak olvasási diagnosztikája

1. A Solid Edge-ben nyiss meg egy rajzot, amelyen kézzel létrehoztál legalább egy nézettörést.
2. Hagyd ezt a DFT-t aktív dokumentumként.
3. Fordítsd le a BreakPairReader.csproj fájlt x64 konfigurációban, majd futtasd a BreakPairReader.exe fájlt.
4. A program a lapok, nézetek és töréspárok adatait a konzolra írja ki.

A segédprogram csak a már futó Solid Edge példányhoz csatlakozik. Nem indítja el a Solid Edge-et,
nem hoz létre, nem töröl és nem módosít COM objektumot, és nem menti a dokumentumot.
