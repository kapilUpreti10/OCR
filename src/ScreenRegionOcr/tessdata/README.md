# Model files (Tesseract `.traineddata`)

This folder must contain the **pretrained** Tesseract model files. The application
never trains anything; it only loads and runs the weights published by the
Tesseract project.

## Quick setup

From the repository root, run:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\download-tessdata.ps1
```

Or download manually:

1. Open <https://github.com/tesseract-ocr/tessdata_fast/releases>
2. Download `eng.traineddata` (the "fast" build is several times smaller than
   "best" and is accurate enough for screen text)
3. Save it as `src\ScreenRegionOcr\tessdata\eng.traineddata`

## Additional languages

Place any number of `*.traineddata` files here — the settings dialog lists them
automatically. For example:

| Code   | Language           | Download                                    |
| ------ | ------------------ | ------------------------------------------- |
| `eng`  | English            | https://github.com/tesseract-ocr/tessdata_fast/raw/main/eng.traineddata |
| `spa`  | Spanish            | https://github.com/tesseract-ocr/tessdata_fast/raw/main/spa.traineddata |
| `fra`  | French             | https://github.com/tesseract-ocr/tessdata_fast/raw/main/fra.traineddata |
| `deu`  | German             | https://github.com/tesseract-ocr/tessdata_fast/raw/main/deu.traineddata |
| `hin`  | Hindi              | https://github.com/tesseract-ocr/tessdata_fast/raw/main/hin.traineddata |
| `chi_sim` | Chinese (Simplified) | https://github.com/tesseract-ocr/tessdata_fast/raw/main/chi_sim.traineddata |

> For better accuracy on poor-quality scans or handwriting, use the **best**
> build from <https://github.com/tesseract-ocr/tessdata_best> instead. Both
> builds are loaded identically by this application.

## Fallback locations

If this folder is empty the engine also looks at, in order:

1. The `TESSDATA_PREFIX` / `TESSDATA_PATH` environment variables
2. `tessdata` next to `ScreenRegionOcr.exe`
3. `%ProgramFiles%\Tesseract-OCR\tessdata` (if a full Tesseract install exists)

## Licensing

All `*.traineddata` files above are distributed under the
[Apache License 2.0](https://github.com/tesseract-ocr/tessdata_best/blob/main/LICENSE)
by the Tesseract contributors. Bundling them with this application is permitted
under that license; this file is not redistributed by this repository.