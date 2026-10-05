# ScreenRegionOcr

A Windows tray application that lets you press a global hotkey, draw a rectangle
around any part of the screen, OCR that region with **pretrained Tesseract 5**
models, and copy the extracted text to the clipboard automatically.

This project does **not** train or fine-tune OCR models. It only loads existing
Tesseract `*.traineddata` files.

## Features

- Global hotkey capture (`Ctrl+Shift+O` by default)
- DPI-aware region selection over the virtual desktop or the primary display
- Offline OCR with Tesseract 5 and pretrained model files
- Optional image preprocessing: grayscale, contrast stretch, dark-theme inversion and
  small-image upscaling
- Automatic clipboard copy with retry handling and `Clipboard.Flush()`
- Editable preview window
- Tray icon, tray menu and settings dialog
- Sound notification that can be disabled in settings
- Engine abstraction (`IOcrEngine`) so another OCR backend can be swapped in later
- CLI smoke mode for end-to-end OCR verification

## Requirements

- Windows
- .NET SDK 9.0+
- A Tesseract `*.traineddata` model file in `src\ScreenRegionOcr\tessdata\`

The `Tesseract` NuGet package copies its native x86/x64 DLLs automatically during
build; a separate Tesseract installation is not required.

## Quick start

From the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\download-tessdata.ps1
dotnet build ScreenRegionOcr.sln
dotnet run --project src\ScreenRegionOcr\ScreenRegionOcr.csproj
```

Then press `Ctrl+Shift+O`, drag a screen region, release the mouse, and paste with
`Ctrl+V` in another app.

## Downloading pretrained OCR models

The English model can be downloaded with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\download-tessdata.ps1
```

That creates:

```text
src\ScreenRegionOcr\tessdata\eng.traineddata
```

Additional languages can be added by placing more `*.traineddata` files in the same
folder. The settings window lists them automatically. See
`src\ScreenRegionOcr\tessdata\README.md` for details.

## Build and test

```powershell
dotnet build ScreenRegionOcr.sln
dotnet test ScreenRegionOcr.sln
```

Current verification:

```text
Build succeeded.
Passed! - Failed: 0, Passed: 55, Skipped: 0, Total: 55
```

## OCR smoke test

A generated sample image is included under `tests\ScreenRegionOcr.Tests\TestData`.
After building, run:

```powershell
src\ScreenRegionOcr\bin\Debug\net9.0-windows\ScreenRegionOcr.exe --ocr-file tests\ScreenRegionOcr.Tests\TestData\sample.png
```

Expected output includes:

```text
Hello World
```

## Usage

### Tray menu

- **Capture region** — starts selection mode
- **Settings...** — choose language, hotkey and preprocessing options
- **About** — app information
- **Exit** — unregisters the hotkey and closes the tray app

### Selection controls

- Drag with left mouse button: select a region
- Release left mouse button: capture and OCR
- `Esc` or right click: cancel

### Settings

Default settings are stored in:

```text
%APPDATA%\ScreenRegionOcr\settings.json
```

The main options are:

- OCR language (`eng` by default)
- Hotkey (`Ctrl+Shift+O` by default)
- Auto-copy to clipboard
- Show preview window
- Image preprocessing
- Small-image upscaling
- Include all monitors (virtual screen) or only the primary display
- Play a sound when text has been captured
- Minimum selection size

## Project structure

```text
ScreenRegionOcr.sln
Directory.Build.props
scripts\download-tessdata.ps1
src\ScreenRegionOcr\
  App.xaml / App.xaml.cs
  Models\
  Services\
    Abstractions\
    Capture\
    Configuration\
    Imaging\
    Input\
    Ocr\
    Platform\
    Selection\
    Text\
    Workflow\
  UI\
  tessdata\
tests\ScreenRegionOcr.Tests\
tools\TestDataGen\
WORKFLOW.md
```

## Architecture notes

- `App.RunCaptureAsync` handles the UI-side capture flow: freeze desktop, show overlay,
  crop the selected region and present the result.
- `OcrCaptureWorkflow` coordinates preprocessing, OCR, text cleanup and clipboard copy
  for an already-captured image.
- `TesseractOcrEngine` is the only service that references the `Tesseract` NuGet
  package.
- `IOcrEngine` keeps the rest of the application independent from Tesseract.
- `ScreenCaptureService` captures physical-pixel screen regions and encodes them to
  PNG bytes in memory.
- `TextPostProcessor` cleans the OCR result before clipboard copy.

See `WORKFLOW.md` for the full text workflow and Mermaid diagrams.

## Troubleshooting

### Missing `eng.traineddata`

Run:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\download-tessdata.ps1
```

Or manually place `eng.traineddata` in:

```text
src\ScreenRegionOcr\tessdata\eng.traineddata
```

### Hotkey does not work

Another app may already be using that shortcut. Open **Settings...** from the tray
menu and choose a different shortcut such as `Alt+F9`.

### OCR output is poor

Try selecting a slightly larger region and keep preprocessing enabled. Tesseract is
most accurate on high-contrast printed text. For poor scans, try replacing the
`tessdata_fast` model with the larger `tessdata_best` model.

### Clipboard copy fails

The clipboard can be temporarily locked by another application. The app already
retries clipboard writes; if it still fails, try again after closing clipboard-heavy
apps such as remote desktop, clipboard managers or screen recorders.

### Rotated text is not corrected

Orientation correction is not currently implemented. It would require an additional
`osd.traineddata` model and a separate orientation pass.

## Licensing

- Application code: project-local license if one is added by the repository owner.
- Tesseract OCR engine: Apache License 2.0.
- Tesseract `*.traineddata` files: Apache License 2.0, published by the Tesseract
  project.
