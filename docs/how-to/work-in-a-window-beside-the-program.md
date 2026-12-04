# Work in a window beside the program

Keep a record open while you use the rest of the program: look at another module, check the schedule, then come back to it. These windows
open beside the program instead of blocking it: **Perio Chart**, **Lab Case**, **Anesthetic Record**, **Commlog**, **Insurance Plan**,
**Edit Patient**, **Edit Procedure**, **Edit Appointment**, **Payment** and **Edit Claim**.

![The Perio Chart in its own window, opened full screen, with a fictional patient's exam](../screenshots/howto-window-beside-perio.png)

## Steps

1. Open the window as you always do (for example **Perio Chart** from the Chart module). Its title ends with the patient's name.
2. Click back into the main window whenever you need to. The window stays open: minimise, maximise or move it to another monitor like any
   window, and find it again by its button on the taskbar.
3. Opening the same record again brings its open window forward; there is one window per record.
4. Save with the window's own **OK** or **Save**, as before. The modules showing the patient are refreshed.

## When you change the patient, log off or close the program

Windows of another patient close when you select a different patient, so an open window always belongs to the patient on screen. A window
with unsaved edits asks first, for example "Save changes to Lab Case for Sampleton, Alex before switching patients?":

- **Yes** saves and closes it (if the save is refused, the window stays open and the patient does not change);
- **No** closes it without saving;
- **Cancel** keeps it open, and the main window stays on its patient.

Logging off or closing the program asks the same question for every window ("... before closing?"); **Cancel** stops the log off or close.

To see two modules at once instead, see [see two modules at once](see-two-modules-at-once.md). The design is
[windows beside the program](../specs/fb2d-windows-beside-the-program.md).
