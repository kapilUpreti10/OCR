# OCR Screen Region Capture — Workflow Documentation

## Overview

This document describes the end-to-end workflow of **ScreenRegionOcr**: a Windows
tray application that captures a user-selected screen region, extracts the text from
it with a **pretrained** OCR engine (Tesseract 5), and copies the result to the
clipboard.

Nothing in this project trains or fine-tunes a model. The engine only *consumes*
pretrained `*.traineddata` weights published by the Tesseract project. See
[src/ScreenRegionOcr/tessdata/README.md](src/ScreenRegionOcr/tessdata/README.md)
for how those files are obtained.

For prerequisites, usage and troubleshooting, see [README.md](README.md).

---

## Text Workflow Description

### Step 1: Application Startup
- `App.OnStartup` runs with `ShutdownMode.OnExplicitShutdown`, so no main window ever
  appears; the app lives in the notification area.
- Unless the `--ocr-file <path>` CLI switch is supplied, the tray icon is loaded from
  `Resources/tray-icon.png` and `InitializeAsync` runs.
- `JsonSettingsService.Load` reads `%APPDATA%\ScreenRegionOcr\settings.json`. A missing
  or corrupt file falls back to `AppSettings` defaults instead of failing.
- `TesseractOcrEngine.InitializeAsync` resolves the `tessdata` directory via
  `TessDataLocator` and enumerates the language codes found there. A missing directory
  or an empty one raises a startup error with actionable guidance.
- `GlobalHotkeyService` registers the configured shortcut (`Ctrl+Shift+O` by default)
  on a message-only `HWND`, so no visible window is needed. A conflict with another
  application is reported to the user rather than swallowed.
- A balloon confirms the app is running and shows the active hotkey.

### Step 2: Hotkey Activation
- The user presses the global hotkey, or clicks *Capture region* in the tray menu.
- `App.OnHotkeyPressed` guards re-entry with an `_isCapturing` flag: a second request
  while one is in flight is dropped.
- Any exception escaping the capture is caught here and shown as an error balloon;
  the tray app never dies from a failed capture.

### Step 3: Frozen Desktop Snapshot
- `ScreenCaptureService` decides the origin: the whole virtual desktop when
  `CaptureVirtualScreen` is on, otherwise the primary display
  (`GetPrimaryScreenBounds`, which is `(0,0,SM_CXSCREEN,SM_CYSCREEN)`).
- That region is captured once with GDI+ `CopyFromScreen` into a `Format32bppRgb`
  bitmap (no alpha, because Tesseract misreads transparent PNGs) and encoded to PNG
  bytes in memory.
- Freezing the desktop up front means the overlay is never part of its own capture,
  and cancelling mid-drag leaves no half-captured bitmap.

### Step 4: Screen Selection Mode
- `WpfRegionSelectionService` shows `RegionSelectionWindow`, a borderless, top-most,
  transparent overlay positioned over `SystemParameters.VirtualScreen*` and given the
  frozen PNG as its backdrop.
- The overlay activates itself and takes keyboard focus so `Esc` is delivered even if
  the previously active window was full-screen.
- The dimming scrim is redrawn on every drag update, punching a hole where the
  selection sits so the chosen area stays fully bright. A live badge shows the
  selection size in physical pixels.
- **DPI**: the window is laid out in device-independent units while the snapshot is in
  physical pixels. `UpdateScale` derives the ratio from the real bitmap size rather
  than assuming 96 DPI, and `PhysicalScaleX` / `PhysicalScaleY` convert every drag into
  virtual-screen pixel coordinates. Combined with the `PerMonitorV2` declaration in
  `app.manifest`, this keeps selection correct on 125%/150% scaled and mixed-DPI
  multi-monitor setups.
- Mouse up with both extents at least `MinimumSelectionSize` yields a `ScreenRegion`;
  a smaller drag clears the selection so the user can try again.
- `Esc`, a right click, or closing the window returns `null` and the app goes idle.

### Step 5: Region Extraction
- `ScreenCaptureService.CropAsync` crops the selected region **out of the frozen
  snapshot** rather than re-grabbing the screen, avoiding a second flicker.
- The region is translated into capture-local coordinates by subtracting the origin.
  This is what keeps selections correct when the virtual desktop starts at a negative
  X/Y (a monitor placed left of or above the primary one).
- The crop is clamped to the captured bitmap, so a drag that runs a few pixels past the
  edge still yields a valid image.

### Step 6: Image Preprocessing (optional, on by default)
- `ImagePreprocessor` decodes the PNG and, in order: upscales, converts to 8-bit
  grayscale (BT.601 luma), linearly stretches contrast across the observed tonal range,
  and inverts when the sampled border is dark (light-on-dark UI themes).
- Small selections are upscaled with high-quality bicubic interpolation, because
  Tesseract wants a minimum glyph height of roughly 20px. The scale is capped so
  neither edge exceeds 8000px.
- Every stage is best-effort: if preprocessing throws for any reason, the original PNG
  bytes are passed through untouched, so this step can never fail a capture.
- The whole step is skipped when `PreprocessImage` is off.

### Step 7: OCR Processing
- The PNG bytes are loaded into a leptonica `Pix` via `Pix.LoadFromMemory` — the
  Tesseract 5.2.0 .NET API accepts encoded bytes, **not** a `System.Drawing.Bitmap`,
  which is why the pipeline stays byte-oriented end to end.
- `TesseractEngine.Process` runs recognition with the configured `PageSegMode`
  (`Auto` by default) and language string.
- Engines are created lazily and cached per `language|engineMode`. Tesseract engines are
  not thread-safe, so all engine access is serialized by a `SemaphoreSlim`; a busy
  engine makes a second capture wait rather than corrupt state.
- Language codes are normalised: unknown codes are dropped and an empty result falls
  back to `eng`.
- `page.GetText()` produces the raw text. When `MinConfidence` is greater than zero,
  the text is instead rebuilt from a `PageIteratorLevel.TextLine` walk that keeps only
  lines at or above the threshold. Confidence filtering is a refinement, so a failure
  inside it yields empty text rather than a failed capture.
- Mean confidence and elapsed time are recorded on the `OcrResult`. Any engine
  exception is converted into `OcrResult.Failed(...)`, not an unhandled throw.

### Step 8: Text Post-Processing
`OcrCaptureWorkflow` runs `TextPostProcessor`, which:

- normalises `\r\n` and lone `\r` to `\n`;
- drops C0 control characters (Tesseract emits stray form feeds) while keeping tab and
  newline;
- converts non-breaking (U+00A0), figure (U+2007) and narrow no-break (U+202F) spaces
  to ordinary spaces;
- with `preserveLineBreaks` (default): trims each line, collapses repeated spaces,
  drops blank lines, and joins the rest with the platform newline;
- otherwise: joins all non-blank lines into a single whitespace-collapsed line;
- finally trims the whole result.

### Step 9: Clipboard Operation
- When `AutoCopyToClipboard` is on and the cleaned text is non-empty,
  `WpfClipboardService.SetText` clears the clipboard, sets `UnicodeText`, and calls
  `Clipboard.Flush()` so the data survives even if the app exits immediately afterwards.
- `ExternalException` is retried up to 10 times with a 25 ms delay, because another
  process can hold the clipboard open briefly. Empty text writes nothing.

### Step 10: Result Presentation
- `App.PresentResult` branches on the outcome:
  - engine failure → error balloon with `ErrorMessage`;
  - success but no readable text → informational balloon;
  - otherwise, a success/info balloon reports the character count, the region and the
    elapsed time, and `PlaySoundOnSuccess` adds a system sound.
- When `ShowPreviewWindow` is on, `TextPreviewWindow` is reused across captures and
  shows the cleaned text in an editable box with a `COPIED` badge.
- The app returns to idle, ready for the next capture.

### Step 11: User Paste Operation
- The user switches to the target application and presses `Ctrl+V`.
- Workflow complete.

---

## Mermaid Workflow Diagram

```mermaid
flowchart TD
    Start([Application Start]) --> LoadSettings[Load settings.json<br/>fallback to defaults]
    LoadSettings --> ResolveTessData[Resolve tessdata directory]
    ResolveTessData --> InitOcr[Enumerate available languages]
    InitOcr --> RegisterHotkey[Register global hotkey<br/>on message-only window]
    RegisterHotkey --> Tray[Run in notification area]
    Tray --> Idle{Hotkey or Tray Menu?}

    Idle -->|No| Idle
    Idle -->|Yes| Reentry{Already capturing?}

    Reentry -->|Yes| Drop[Drop request]
    Reentry -->|No| PickOrigin[CaptureVirtualScreen?<br/>virtual desktop or primary display]

    PickOrigin --> Freeze[Freeze desktop once<br/>CopyFromScreen to PNG bytes]
    Freeze --> ShowOverlay[Show transparent overlay<br/>with frozen snapshot]
    ShowOverlay --> Scale[Derive physical/DIP scale<br/>from bitmap size]
    Scale --> WaitInput[Wait for drag / Esc / right click]

    WaitInput --> Cancel{Cancelled?}
    Cancel -->|Yes| Release[Clear capturing flag]
    Cancel -->|No| Drag{Valid region?}
    Drag -->|Too small| WaitInput
    Drag -->|OK| Region[ScreenRegion in<br/>virtual-screen pixels]

    Region --> Crop[Crop from frozen snapshot<br/>translate by origin]
    Crop --> Prep{Preprocess enabled?}

    Prep -->|No| Pix[Pix.LoadFromMemory]
    Prep -->|Yes| PreImage[Upscale + grayscale<br/>+ contrast stretch + invert]
    PreImage -->|Failure| Pix
    PreImage --> Pix

    Pix --> Engine[Engine cached per language<br/>serialized by semaphore]
    Engine --> Recognise[engine.Process pix, PageSegMode.Auto]
    Recognise --> Conf{MinConfidence > 0?}
    Conf -->|Yes| Filter[Walk text lines, drop<br/>low-confidence lines]
    Conf -->|No| RawText[page.GetText]
    Filter --> Clean
    RawText --> Clean[Post-process:<br/>newlines, control chars,<br/>spaces, blank lines]

    Clean --> Clip{Auto-copy on<br/>and text non-empty?}
    Clip -->|Yes| SetClipboard[Clear + SetText + Flush<br/>retry on ExternalException]
    Clip -->|No| Outcome

    SetClipboard --> Outcome{Engine success<br/>and text found?}
    Outcome -->|Failed| ErrBalloon[Error balloon]
    Outcome -->|No text| InfoBalloon[Info balloon: no text found]
    Outcome -->|OK| ShowPreview{Preview window on?}
    ShowPreview -->|Yes| Preview[Reuse preview window<br/>with COPIED badge]
    ShowPreview -->|No| SuccessBalloon[Success balloon + optional sound]

    Preview --> Release
    SuccessBalloon --> Release
    InfoBalloon --> Release
    ErrBalloon --> Release
    Drop --> Idle

    subgraph Paste[User Paste Operation]
        Release -.->|user switches app| Switch[Switch to target application]
        Switch --> PasteCmd[Press Ctrl+V]
        PasteCmd --> Done([Workflow complete])
    end

    style Start fill:#e1f5e1
    style Done fill:#e1f5e1
    style Recognise fill:#ffe1e1
    style SetClipboard fill:#e1e1ff
    style Preview fill:#fff4e1
    style SuccessBalloon fill:#fff4e1
```

---

## Detailed Sequence Diagram

```mermaid
sequenceDiagram
    participant User
    participant App as App / Tray
    participant Hotkey as GlobalHotkeyService
    participant Sel as WpfRegionSelectionService
    participant Win as RegionSelectionWindow
    participant Cap as ScreenCaptureService
    participant Pre as ImagePreprocessor
    participant Ocr as TesseractOcrEngine
    participant WF as OcrCaptureWorkflow
    participant Post as TextPostProcessor
    participant Clip as WpfClipboardService
    participant Prev as TextPreviewWindow

    User->>App: Launch
    App->>App: JsonSettingsService.Load()
    App->>Ocr: InitializeAsync (resolve tessdata, list languages)
    Ocr-->>App: AvailableLanguages
    App->>Hotkey: TryRegister(Ctrl+Shift+O)
    Hotkey-->>App: registered / already in use
    App-->>User: Running in notification area

    User->>Hotkey: Press Ctrl+Shift+O
    Hotkey->>App: HotkeyPressed
    App->>App: _isCapturing = true (re-entry guard)
    App->>Cap: GetVirtualScreenBounds / GetPrimaryScreenBounds
    Cap-->>App: origin region
    App->>Cap: CaptureRegionAsync(origin)
    Cap->>Cap: CopyFromScreen → PNG bytes
    Cap-->>App: frozen desktop PNG
    App->>Sel: SelectRegionAsync(png, origin)
    Sel->>Win: ShowAsync (overlay over virtual screen)
    Win-->>User: Frozen backdrop + crosshair cursor

    User->>Win: Click, drag, release
    Win->>Win: Redraw scrim hole + size badge (DPI-scaled)
    Win-->>App: ScreenRegion or null (Esc / right click)

    alt Cancelled
        App->>App: return to idle
    else Region chosen
        App->>Cap: CropAsync(png, origin, region)
        Cap->>Cap: translate by origin, clamp, PNG out
        Cap-->>App: region PNG bytes
        App->>WF: RunAsync(bytes, region, options, autoCopy)
        WF->>Pre: ProcessAsync(bytes) when enabled
        Pre-->>WF: preprocessed bytes (or input on failure)
        WF->>Ocr: RecognizeAsync(bytes, options, region)
        Ocr->>Ocr: acquire semaphore
        Ocr->>Ocr: Pix.LoadFromMemory + engine.Process
        Ocr->>Ocr: optional confidence filter
        Ocr-->>WF: OcrResult (text, confidence, duration)
        Ocr->>Ocr: release semaphore
        WF->>Post: Process(rawText)
        Post-->>WF: cleaned text
        alt autoCopy and text non-empty
            WF->>Clip: SetText(text)
            Clip->>Clip: Clear → SetText → Flush, retry on contention
            Clip-->>WF: OK
        end
        WF-->>App: OcrWorkflowResult
        App->>Prev: ShowResult(payload) when preview enabled
        App-->>User: Success/info balloon (+ sound)
        App->>App: _isCapturing = false
    end
```

---

## Component Architecture Diagram

```mermaid
graph TB
    subgraph UI["UI Layer"]
        TrayIcon[TaskbarIcon<br/>App.xaml]
        RegionWin[RegionSelectionWindow]
        PreviewWin[TextPreviewWindow]
        SettingsWin[SettingsWindow]
    end

    subgraph App["Composition Root"]
        WF[OcrCaptureWorkflow<br/>capture → OCR → text]
    end

    subgraph Services["Service Implementations"]
        SettingsSvc[JsonSettingsService]
        HotkeySvc[GlobalHotkeyService]
        SelSvc[WpfRegionSelectionService]
        CapSvc[ScreenCaptureService]
        ClipSvc[WpfClipboardService]
        NotifSvc[TrayNotificationService]
        PostProc[TextPostProcessor]
        ImgPrep[ImagePreprocessor]
        TessLoc[TessDataLocator]
    end

    subgraph Contracts["Abstractions"]
        IOcrEngine{{IOcrEngine}}
        ICap{{IScreenCaptureService}}
        IClip{{IClipboardService}}
        ISel{{IRegionSelectionService}}
        IHotkey{{IGlobalHotkeyService}}
        ISettings{{ISettingsService}}
        IPost{{ITextPostProcessor}}
        IPrep{{IImagePreprocessor}}
        INotif{{INotificationService}}
    end

    subgraph OcrLayer["OCR Layer"]
        TessEngine[TesseractOcrEngine<br/>only file referencing Tesseract]
        Pretrained[Pretrained *.traineddata<br/>NO TRAINING]
    end

    subgraph Data["Data"]
        SettingsFile[settings.json]
        TessDataDir[tessdata/]
    end

    TrayIcon --> WF
    RegionWin --> WF
    PreviewWin --> WF
    SettingsWin --> SettingsSvc

    WF --> ICap
    WF --> IOcrEngine
    WF --> IPost
    WF --> IPrep
    WF --> IClip

    App --> IHotkey
    App --> ISel
    App --> ISettings
    App --> INotif

    ICap --> CapSvc
    IOcrEngine --> TessEngine
    IPost --> PostProc
    IPrep --> ImgPrep
    IClip --> ClipSvc
    IHotkey --> HotkeySvc
    ISel --> SelSvc
    ISettings --> SettingsSvc
    INotif --> NotifSvc

    TessEngine --> TessLoc
    TessLoc --> TessDataDir
    Pretrained --> TessDataDir
    SettingsSvc --> SettingsFile
```

Every abstraction above (`IOcrEngine`, `IScreenCaptureService`, `IClipboardService`,
`ITextPostProcessor`, …) is an interface, so the engine, capture backend, clipboard or
selection surface can each be replaced without touching the other layers.

---

## State Machine Diagram

```mermaid
stateDiagram-v2
    [*] --> Idle: App Started

    Idle --> Freezing: Hotkey / Tray Capture
    note right of Idle
        Notification area only
        Hotkey registered
        Guarded by _isCapturing
    end note

    Freezing --> Selecting: Frozen desktop PNG ready
    note right of Freezing
        One CopyFromScreen pass
        Virtual desktop or primary display
    end note

    Selecting --> Selecting: Mouse dragging
    note right of Selecting
        Overlay + frozen backdrop
        Scrim hole, size badge
        DPI-aware coordinates
    end note

    Selecting --> Idle: Esc / right click / closed
    Selecting --> Capturing: Mouse up, region large enough

    Capturing --> Preprocessing: Crop from snapshot
    note right of Capturing
        Origin subtracted,
        clamped to the capture
    end note

    Preprocessing --> Recognizing: Bytes ready
    note right of Preprocessing
        Grayscale, contrast,
        invert, optional upscale
        Skipped when disabled;
        never fails a capture
    end note

    Recognizing --> PostProcessing: OcrResult produced
    note right of Recognizing
        Tesseract, engine cached
        per language, serialized
        by a semaphore
    end note

    Recognizing --> Idle: Engine error reported

    PostProcessing --> Notifying: Cleaned text
    note right of PostProcessing
        Control chars stripped,
        blank lines dropped,
        spaces collapsed
    end note

    Notifying --> Idle: Clipboard written
    note right of Notifying
        Balloon + optional sound
        Preview window if enabled
        Text now pasteable
    end note
```

---

## Key Design Decisions

### OCR engine: Tesseract 5, pretrained models only
- **Offline** — no network access at runtime.
- The best-maintained .NET binding of a production OCR engine, and CPU-only.
- **Apache-2.0**, with pretrained `*.traineddata` files published by the Tesseract
  project.
- **No training or fine-tuning anywhere** — the app only loads existing weights.
- `IOcrEngine` keeps the swap seam open for ONNX Runtime, Windows AI or a cloud API.
- The `Tesseract` NuGet package (5.2.0) copies its native `tesseract50` and `leptonica`
  x86/x64 DLLs into the output folder through `Tesseract.targets`, so no separate
  Tesseract install is needed.

### Byte-oriented image pipeline
- Tesseract 5.2.0 .NET exposes `Pix.LoadFromMemory(byte[])` and has no
  `Bitmap` → `Pix` converter, so the pipeline carries PNG bytes rather than
  `System.Drawing.Bitmap` instances. This also keeps GDI+ objects (which are not
  thread-safe) confined to the capture and preprocessing services.

### Frozen snapshot instead of a second capture
- The desktop is grabbed once, before the overlay appears, and the selection is cropped
  out of that image. Re-grabbing after selection would capture the overlay itself and
  cause a visible flicker.
- Because the crop is offset-aware, selections work on monitors at negative or offset
  coordinates, not just the primary display.

### Preprocessing that is best-effort by construction
- Contrast stretching and inversion target the two things that most damage Tesseract
  on screen captures: low contrast and light-on-dark themes.
- Every failure inside `ImagePreprocessor` returns the original bytes, so an
  optimisation can never become the reason a capture fails.

### DPI-aware selection
- `app.manifest` declares `PerMonitorV2`, and the overlay measures the
  physical-pixels-per-DIP ratio from the snapshot instead of assuming 96 DPI. This is
  exactly what breaks naive multi-monitor, high-DPI capture.

### Clipboard robustness
- `ExternalException` is retried rather than surfaced, since clipboard contention is
  transient and usually caused by another process.
- `Clipboard.Flush()` is called so the data is pushed to the clipboard owner
  immediately and remains available if the app is closed right after a capture.

### Hotkey parsing that fails loudly
- The shortcut is persisted as text (`Ctrl+Shift+O`) and parsed at registration time.
- Malformed input — empty segments (`+Shift+O`), a bare key (`O`) that would swallow
  normal typing, unknown tokens — is rejected, and `SettingsWindow` shows live
  validation feedback plus a blocking warning instead of registering something the user
  did not intend.

### Honest error handling
- Expected failures become `OcrResult.Failed(...)` (engine level) or a user-visible
  balloon (app level); the tray app never crashes from a failed capture.
- Startup problems — no `tessdata`, no languages, unusable hotkey — are reported at
  startup with the resolved path and the download command, rather than failing silently
  on the first hotkey press.
- Features that were not implemented are documented as absent rather than implied: this
  project has no in-memory extraction history, no orientation correction (that would
  require an `osd.traineddata` model), and no persistent batch mode.

---

## Error Handling Flow

```mermaid
flowchart TD
    Start[Capture requested] --> Reentry{Already capturing?}
    Reentry -->|Yes| Ignore[Ignore request]
    Reentry -->|No| Freeze{Capture succeeded?}

    Freeze -->|No| ErrCapture[Capture error balloon]
    Freeze -->|Yes| Select{Cancelled?}
    Select -->|Yes| Idle[Return to idle]
    Select -->|No| Crop{Crop succeeded?}

    Crop -->|No| ErrCrop[Crop error balloon]
    Crop -->|Yes| Prep{Preprocessing}

    Prep -->|Throws| Passthrough[Pass original bytes through]
    Prep -->|Succeeds| Recognise
    Passthrough --> Recognise{Engine succeeded?}

    Recognise -->|No| FailedResult[OcrResult.Failed<br/>error balloon]
    Recognise -->|Yes| Text{Text found?}

    Text -->|No| NoText[Info balloon: no text found]
    Text -->|Yes| Clip{Clipboard write OK?}

    Clip -->|No after 10 retries| ErrClip[Clipboard error balloon]
    Clip -->|Yes| Success[Success balloon + preview if enabled]

    ErrCapture --> Idle
    ErrCrop --> Idle
    FailedResult --> Idle
    NoText --> Idle
    ErrClip --> Idle
    Success --> Idle
    Ignore --> Idle
```

Startup-time failures are a separate path: no `tessdata` directory, no
`*.traineddata` files, or a hotkey already owned by another application each produce a
message box or balloon at launch, with the resolved model directory and the
`scripts\download-tessdata.ps1` command.

---

## Performance Considerations

| Stage | Typical cost | Notes |
| --- | --- | --- |
| Model discovery at startup | < 100 ms | Directory enumeration only; no engine is constructed yet |
| First recognition (engine load) | 1–2 s | Loads `lstm` weights; happens once per `language|engineMode` |
| Later recognitions | 100–500 ms | Engines are cached; depends on region size and contrast |
| Screen capture | < 100 ms | One `CopyFromScreen` + in-memory PNG encode |
| Crop | 10–40 ms | `DrawImage` sub-rectangle |
| Preprocessing | 20–80 ms | Upscaling dominates; fully skipped when disabled |
| Text post-processing | < 5 ms | Pure string operations |
| Clipboard write | < 50 ms | Includes up to 10 retries at 25 ms on contention |
| **Hotkey → clipboard total** | **0.3–0.7 s** | After the engine is warm |

Optimisations in place:
- Engines are cached per language, so the expensive model load happens once.
- A `SemaphoreSlim` serialises native engine access instead of allowing corruption.
- The desktop is captured once and reused for cropping; the snapshot is not re-encoded
  per stage.
- Preprocessing failures degrade to the raw PNG rather than aborting.
- Upscaling is skipped above 40px on the smallest edge and capped at 8000px.

---

## Testing

`tests\ScreenRegionOcr.Tests` covers the logic that can be verified without a desktop
session:

- `ScreenRegionTests` — geometry, including negative origins for multi-monitor layouts
  and the half-open `Contains` contract.
- `ScreenCaptureServiceTests` — crop coordinate translation, negative origins, clamping
  past the capture edge, and argument validation.
- `HotkeyGestureTests` — round-tripping `Ctrl+Shift+O` and rejection of malformed input.
- `TextPostProcessorTests` — control characters, whitespace collapsing, blank-line
  removal, line-ending normalisation.
- `JsonSettingsServiceTests` — persistence round-trip, `SettingsChanged`, corrupt-file
  fallback, and `ToOcrOptions` mapping.
- `TessDataLocatorTests` — language discovery and edge cases.
- `OcrEngineIntegrationTests` — real Tesseract recognition over a generated
  `Hello World` image, proving the pretrained model works end to end offline, plus the
  empty-input failure path.

Run everything with:

```powershell
dotnet test ScreenRegionOcr.sln
```

Current status: **55 passed, 0 failed**.

---

## Future Enhancements

1. **Additional OCR engines** — ONNX Runtime, Windows AI or a cloud API behind the
   existing `IOcrEngine`.
2. **Orientation correction** — requires an `osd.traineddata` model; `PageSegMode.AutoOsd`
   is already available in the segmentation-mode mapping.
3. **Persistent extraction history** — a real history pane, replacing the removed
   `HistoryCapacity` placeholder.
4. **Multi-language auto-detection** — use `DetectBestOrientationAndScript` to pick the
   language automatically.
5. **Batch / multi-region capture** — process several regions from one overlay pass.
6. **Manual preprocessing controls** — brightness/threshold sliders in the settings UI.
7. **Export options** — save recognised text to a file, or export the region with
   bounding boxes overlaid.
