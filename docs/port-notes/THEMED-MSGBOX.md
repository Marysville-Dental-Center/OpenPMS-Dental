# THEMED-MSGBOX: every message box in the program's theme (built)

Design: [themed-message-box.md](../specs/themed-message-box.md), from the owner's report of 2026-12-16 ("Retry window not consistent with
the theme") and the choice "Every message box (Recommended)"; the owner's three answers (English buttons, monitor scaling only, every
window waits) are in the [decision record](../decisions/owner-questions.md#themed-msgbox-every-message-box-takes-the-programs-theme-2026-12-16).

## What was built

| Slice | What | Where |
|---|---|---|
| 1. The window | `UiMessageBox` (the entry: Windows Forms' and WPF's overloads, the owner, the thread, the fallback), `FormUiMessageBox` (a plain window: `UiPlainWindow.Attach`, the program's title band, the Fluent icon in its token, the text in the body token, stock buttons in the shared look, the default button filled with Accent), `UiMessageBoxLayout` (Windows' buttons, texts, default button, Esc, close box and `WM_COMMAND` ids, the icons, the clipboard text, the layout from measured sizes); four Fluent icons (`MessageInformation`, `MessageQuestion`, `MessageWarning`, `MessageError`) | `CodeBase/UI/`, `icons/manifest.json`, `third-party/fluentui-system-icons/` |
| 2. The routing | `ODMessageBox` shows `UiMessageBox`, with default-button and WPF-typed overloads; `FormProgressBase.MsgBoxShow` calls `UiMessageBox` with the progress window as owner; `MsgBox` calls `UiMessageBox`; `OpenPmsDental.MessageBox` moved to WpfControlsOD; an internal `MessageBox : ODMessageBox` in CodeBase, WpfControls, Business, the graph library, ODR, CentralManager, ServiceManager, the database settings and the updater; Business's `OpenPmsDental.UI` files call `ODMessageBox`, and Eligibility Response's grid printer, a class outside any namespace, `OpenPmsDental.MessageBox` (the guard found it); the 17 qualified calls to Windows' box (Claims to Send's Retry among them, now with its warning icon and No as the default in the program's box) are unqualified | section 4 of the design |
| 3. The gallery | G-THEMED-MSGBOX: Windows' box before, the themed box at 100% and 150% after, the set of design section 7 | `ThemedMessageBoxGallery` (opt-in `OPMS_THEMED_MSGBOX_GALLERY`) |

What stays Windows': the common dialogs, other processes' messages, the exes and libraries without CodeBase (UpdateFileCopier, RdlDesign,
RdlViewer), the developer tools, and the fallback when the session is not interactive or the window cannot be made (design section 5).

## Behaviour kept from Windows' box

Esc and the close box answer Cancel where there is one and OK on an OK box; a Yes/No or Abort/Retry/Ignore box has no close box and
ignores Esc, Alt+F4 and a posted `WM_CLOSE`. Enter presses the default button, an access key (with or without Alt) its button, Ctrl+C
copies the box in Windows' format. `WM_COMMAND` with Windows' ids (IDOK to IDCONTINUE) answers as Windows' box does. The box plays
Windows' sound for its icon. It is owned by the given window, else the active one; with no owner it shows in the taskbar. A call from a
thread without a message loop (MTA) shows the box on its own STA thread.

## Tests

- `ThemedMessageBoxTests` (UiRefreshTests): the rules without a window; the window built at 100% and 150% for every kind and icon, a
  wrapped text and a scrolling one (parts inside the window and apart, the default and cancel buttons, the close box, the marker
  property, the accessible names, the button text fitting, the tokens); the window shown, answered by Enter, Esc, an access key, a close
  request, Windows' ids and `BM_CLICK`, from an STA and a worker thread, with WPF's types.
- `ThemedMessageBoxGuardTests` (UiRefreshTests): no method of the program's assemblies or its shipped exes calls Windows Forms' or WPF's
  `MessageBox.Show` (read from the built IL: calls, method groups, delegates) except `UiMessageBox`'s fallback; the hiding classes exist.
- Coverage (`coverage.tsv`), the layout grid (`grid-windows/14.tsv`) and the UI-13 inventory list the new files and the message box rows.
- The WindowChecks harness finds the themed box (`Native.IsMessageBox`: Windows' dialog class or the box's window property) and reads its
  Windows Forms label, text field and buttons; every `#32770` comparison goes through it. The galleries' helpers (`ClaimDeliveryGallery`,
  `ClaimRetryGallery`, `ImgDispGallery`) show the themed box, or Windows' box for a before picture.
