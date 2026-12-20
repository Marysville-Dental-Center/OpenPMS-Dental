# Gallery pictures without a desktop, 2026-12-20

Why some gallery and how-to pictures can be drawn while the owner is away from the computer and others cannot, what was tried to close
that gap, and what would close it. It changes no code. The owner's decision: record the investigation; build nothing for now
([owner-questions.md](../decisions/owner-questions.md#gallery-pictures-without-a-desktop-2026-12-20)).

## Summary

- **The galleries draw a window in one of three ways, and only one of them needs a desktop.** WinForms windows paint themselves into a
  bitmap through GDI (`DrawToBitmap`), which works in any session. Windows shown off screen and taken with `PrintWindow` (the softphone,
  message boxes, Edit Insurance Plan, the window checks) also work in a disconnected session. WPF content (`RenderTargetBitmap`) is drawn
  only by WPF's own renderer, and that renderer draws nothing in a session without a display.
- **A disconnected Remote Desktop session has no display.** Windows lists no display device in it, only the stand-in screen `WinDisc`.
  A filled square drawn through `RenderTargetBitmap` comes out empty there, so every WPF picture is blank. The galleries already check
  this and stop with "run the gallery on a connected desktop" (`RendersWpf()` in `ControlPictures`, `WpfGalleryKit` and
  `CaptureSettingsGallery`; [WINCHK-HEADLESS](../port-notes/WINCHK-HEADLESS.md) found the same for the window checks).
- **No setting or session change open to a user without administrator rights gives WPF a display** (section 2).
- **One route works without a display: XPS.** WPF writes a window as an XPS page (vector shapes, glyphs and images) without its renderer,
  and Windows' own XPS rasterizer draws that page into a bitmap. Real Front Desk windows came out complete in a disconnected session,
  with the layout of the WPF-drawn picture and only the smoothing at text edges different (section 3).
- **The notes that say the PrintWindow galleries need a connected desktop are out of date** for a disconnected session (section 4). They
  were left as they are.

## 1. How the galleries draw a window

| Way | Used by | In a disconnected session |
|---|---|---|
| `Control.DrawToBitmap` (GDI): the window and its controls paint themselves into a bitmap, nothing shown | Most WinForms galleries: FitGallery, DocScreenshots, HowToScreenshots, the FB galleries and others | Draws |
| `PrintWindow` on a window shown off screen | SoftphoneWindowTests, ThemedMessageBoxGallery, ClaimDeliveryGallery, ImgDispGallery's message box, FormInsPlanWindowTests, the window checks (`Shot.cs`) | Draws (section 4) |
| `RenderTargetBitmap` (WPF's renderer) | The Frm windows (`WpfGalleryKit.Render`: Front Desk, eForms, Online Scheduling, OS-EMAIL, Claim Search; CrmWindowGallery), the WPF control pictures of UiRefreshTests (`ControlPictures.RenderWpf`), the imaging viewer and capture galleries, the tooth chart's pictures, the window checks' WPF pictures | Blank |

Files that use `RenderTargetBitmap` or its helpers, by test project: UiRefreshTests 22, OpenPmsApiTests 9, ToothChartImageTests 7,
WindowChecksTests 6, ImagingCaptureTests 4, EFormPrintTests 1, PrintGuardTests 1.

The DirectX tooth chart has no device in such a session either ([WINCHK-HEADLESS](../port-notes/WINCHK-HEADLESS.md)), and WebView2 panes
(the PDF viewer, the video player) were not tried.

## 2. What was tried to make WPF draw

All on the project's build PC (Windows 11 Pro), in a disconnected Remote Desktop session of a user without administrator rights. The test
is the one `RendersWpf()` uses: a black 12 x 12 square in a 16 x 16 `RenderTargetBitmap`, its centre pixel's alpha read back.

| Try | Result |
|---|---|
| The session as it is | No display device (`EnumDisplayDevices` lists none; `Screen.AllScreens` is the stand-in `WinDisc`, 1920 x 1080). Alpha 0: nothing drawn |
| WPF's software-only mode (`RenderOptions.ProcessRenderMode = SoftwareOnly`), in a new process | Rendering tier 0, alpha 0. Software rendering still needs a display |
| A scheduled task that runs whether the user is signed in or not (S4U), so the process runs in the non-interactive session | Refused: "Access is denied". Registering one needs administrator rights (or the batch logon right) |
| A process started through the WMI service (`Win32_Process.Create`) | Started in the same disconnected session (session id unchanged), alpha 0 |

Not tried, because they need an administrator or would show the desktop to others:

- **Moving the session to the console** (`tscon <session> /dest:console`) gives it the physical display while nobody is connected. It needs
  administrator rights, and it leaves the signed-in desktop showing, unlocked, on the computer's own screen.
- **A second account kept signed in through a Remote Desktop connection to the computer itself** gives a session that stays connected. It
  needs a second account and its password stored for the connection.
- **Whether WPF draws in session 0** (a service, or a task registered by an administrator) is unknown; session 0 may have no display either.

## 3. The XPS route

How it works, in the test's process on its STA thread:

1. The window is hosted and laid out as `WpfGalleryKit.Render` does it (a hidden `HwndSource`, the layout passes, 400 ms of the
   dispatcher for `ui:Grid`'s column fit).
2. `XpsDocumentWriter.Write(frm)` (ReachFramework, part of the WPF runtime) writes the window as one XPS page: vector paths, glyph runs with
   their fonts embedded as subsets, and images. This walks the visual tree and does not need WPF's renderer.
3. Windows' XPS Document API opens the file (`XpsOMObjectFactory`, CLSID `E974D26D-3D9B-4D47-88CC-3872F2DC3585`: package, document
   sequence, first document, first page reference, page).
4. Windows' XPS rasterizer (`xpsrasterservice.dll`, CLSID `503E79BF-1D09-4764-9D72-1EB0C65967C6`, `IXpsRasterizationFactory`) makes a
   rasterizer for the page at 96 dpi times the scale, anti-aliased (`XPSRAS_RENDERING_MODE_ANTIALIASED` for text and the rest).
   `RasterizeRect(0, 0, width x scale, height x scale)` returns a 32-bit premultiplied BGRA WIC bitmap, saved as PNG.

The interfaces are declared in the Windows SDK's `xpsobjectmodel.h` and `xpsrassvc.h`; only the methods up to the one called need
declaring, in their vtable order. Two pitfalls met in the prototype:

- `IWICBitmapSource.CopyPixels`'s buffer must be marshalled as `[Out, MarshalAs(UnmanagedType.LPArray)] byte[]`. A plain `byte[]` in a COM
  interface is marshalled as a SAFEARRAY and corrupts the heap (the process ends with 0xC0000374).
- The XPS OM keeps the XPS file open until its objects are released (`Marshal.ReleaseComObject`), so the next picture cannot reuse the name.

What it gave:

- A WPF sample (a border, a text block and a themed button) at 100%, and Front Desk Devices (`devices-devices`), a new PIN
  (`pin-self-shown`) and Edit Setting (`setting-boolean`) at 100% and 150%, all through `FrontDeskWindowGallery`'s own fictional windows,
  in about 4 s for the six pictures. In the same process `RendersWpf()` was false.
- **Compared with WPF's own picture** of the same window (`docs/screenshots/howto-front-desk-devices.png`, drawn on a connected desktop):
  the same size (1100 x 600) and layout; the tabs, grid, colours, buttons and text in the same places. 82,873 of the 660,000 pixels
  differ (12.6%), 60,030 of them by more than 64 of 255 in a channel. In the zoomed crop looked at (the grid's caption, header and first row), the differences were at text edges:
  the XPS rasterizer smooths glyphs a little differently from WPF.

What it cannot carry, from how XPS serialization works (not tried):

- **3D** (`Viewport3D`: the tooth chart), **effects** (blur, drop shadow) and **visual brushes** are drawn into the page as bitmaps by WPF's
  renderer, so they would come out blank in the same way.
- **Hosted windows** (`HwndHost`, WebView2, WinForms inside WPF) are not part of the visual tree and are left out.

What building it would take: one shared helper used by `WpfGalleryKit.Render`, `ControlPictures.RenderWpf`/`RenderVisual` and the
imaging galleries. It would draw with `RenderTargetBitmap` when `RendersWpf()` is true and otherwise through XPS, mark the pictures it drew
through XPS (their names or the gallery's captions), and stop with the present message where the window holds something XPS cannot
carry. Because the text edges differ, a picture drawn through XPS never has the same hash as one WPF drew. An approval in
`approved.tsv` holds for pictures drawn the same way, and the tests that compare with pinned WPF pictures (the eForm and pinned-text
pictures of [UI-11-final](../port-notes/UI-11-final.md)) would keep needing WPF's renderer.

## 4. PrintWindow in a disconnected session

- A plain WinForms window shown off screen, printed with `PrintWindow` with flags 0, 1 (`PW_CLIENTONLY`) and 2
  (`PW_RENDERFULLCONTENT`), came out complete each time, as did `DrawToBitmap`.
- `SoftphoneWindowTests.Gallery_SoftphoneWindows_At100And150` (`OPMS_SOFTPHONE_GALLERY`) passed and wrote all 60 pictures, complete.
- [WINCHK-HEADLESS](../port-notes/WINCHK-HEADLESS.md) found the same for a locked session: "PrintWindow pictures are unaffected".

These still say the PrintWindow pictures need a connected desktop: [docs/screenshots/README.md](../screenshots/README.md) (the softphone)
and `tests/SoftphoneTests/SoftphoneWindowTests.cs` (its comments and the message for a picture of one colour). They were left unchanged.
