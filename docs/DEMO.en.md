# Reproducible Solid Edge demo

This manual scenario uses newly created fictional CAD files. The dimensions and quantities below are expected checkpoints, rather than results from a completed run.

## Make the fixture

1. Create a disposable working folder. Start with a blank metric part and use a millimetre sketch to draw a **120 × 80 mm** rectangle. Extrude it **8 mm** and save the part as `L001-DemoPlate.par`. Use a neutral material name and leave project and company properties blank.
2. Create `DemoCarrier.asm` with **two occurrences** of the part. Separate the plates so both are visible in the assembly.
3. Create `DemoMain.asm` with **three occurrences** of `DemoCarrier.asm`. Use the same subassembly document for all three and leave the six plates present in the assembly configuration. The expected total is **six plates**.
4. Copy an authorized, neutral A4 landscape DFT template to the demo folder as `DemoTemplate.dft`. Use a template without customer data, logos or linked models. Keep any source templates outside the demo processing list.

## Run and inspect

| Step | Action | Expected checkpoint |
| --- | --- | --- |
| Review quantities | Set **Fő összeállítás (.asm)** to `DemoMain.asm` and select **Gyártmánykimutatás ellenőrzése**. | The line for the plate under `DemoCarrier` shows 2 per product × 3 products = 6. |
| Generate a plate drawing | Browse to `DemoTemplate.dft`, use **Lemez** mode, select **Részletes gyártmánykimutatás**, and add only `L001-DemoPlate.par` to the processing list. Click **RAJZOK GENERÁLÁSA**. | A new `L001-DemoPlate.dft` appears alongside the model. Inspect the views, 120 × 80 × 8 mm nominal dimensions, the native scale and the quantity table. |
| Export drawing files | Select the generated DFT and use **FRISSÍTÉS + PDF/DWG**. | The PDF and DWG are written beside the DFT. Open both exports and check the page contents. |
| Export the report | In the assembly report review window, use the Excel export action and save it under a fictional name. | The workbook shows the same plate quantity. |

Record the Solid Edge version and any difference between expected and observed behavior. Keep the fixture and generated CAD files local.

## Portfolio captures

Capture the report review window with the six-plate total and the Draft sheet with its views and report table. Frame the drawing or report itself so the screenshots omit absolute paths, account names, recent documents and unrelated windows. Inspect the saved images and their metadata before publishing. Label a capture with the version and the demo step it actually shows.
