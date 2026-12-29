# DRAWING-HANDLES: the drawing objects that closed windows leave behind

Windows allows a process 10,000 drawing (GDI) objects: fonts, brushes, bitmaps. The next one fails, with "Parameter is not valid" or "Win32 handle that was passed to Icon is not valid", and the program ends.
`BPAYTests` ended that way on a computer with 16 GB, after 251 of its 432 tests.

**DH1. A window that was disposed without being closed stayed in memory** (Open Dental's own). `FormODBase.ListODFormsSubscribed` has the windows that get the signals of other computers. A window came into it when it was shown and left it only when
it was closed. One that was disposed instead was kept for good, with about 33 drawing objects for Edit Payment, and still got signals. It now also leaves when it is disposed. By reading, the program closes each
window before it disposes it (or never showed it), and the splash window is no such window, so this affected mainly the tests, which do it all the time. `BPAYTests` now ends with some 730 objects. Test: `WindowHandlesTests.AWindowDisposedWithoutClosing_IsNotKept`.

**DH2. What closed windows leave to the garbage collector.** Measured on 2026-12-29 (`FB2Tests`, `WindowHandlesTests`): each of the most used windows opened and closed 40 times. After a collection the number is what it was: nothing is lost. Before
it, a closed window has left some 20 to 100 objects: Edit Patient and Edit Insurance Plan about 100, Edit Claim 60, Payment 45, Edit Appointment and Edit Task 30.
The collector goes by memory and knows nothing of Windows' limit, and in those 40 openings it did not once look at its oldest generation, where a window is that stood open for a while. So the main window now looks at the number every
5 seconds, also while a dialog is open (`CodeBase/Utilities/DrawingHandles.cs`). From 5,000 on, the collector runs beside the program, and the objects go. When they are still in use, it runs again only 500 objects later.
Nobody has reported a program that ended this way; this is a precaution. Test: `WhatClosedWindowsLeft_GoesInTime`.

**Windows on threads of their own**, ten threads for each kind of window: Windows Forms frees what it keeps for a thread when the thread ends. Progress windows (`ODProgress`) and message boxes keep nothing (`ProgressWindows_KeepNoHandles`).
A window with a WPF part (`ElementHost`, Commlog, Select Patient) keeps 5 drawing objects and one window for each thread, unless the thread ends with `Dispatcher.InvokeShutdown`. The program opens those on its main thread, which stays; a new
thread that shows WPF has to end so.
