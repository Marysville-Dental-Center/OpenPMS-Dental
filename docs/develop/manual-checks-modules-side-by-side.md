# Checks by hand: modules side by side (FB-2c)

The automated tests and galleries cover the rules, the wiring and the drawing of [modules side by side](../specs/fb2-modules-side-by-side.md).
What they cannot do is move real windows between monitors, drag with a mouse or run a device. These checks are done in the program, on a
test database with fictional patients, before a release that includes FB-2c. Each line says what to do and what should happen; note any
difference in the port note it comes from.

**Set-up:** a computer with two monitors, one at 100% and one at 150% if possible, a 1920-pixel-wide monitor for the right side, and a user
who may open every module.

## A module in its own window ([port note FB-2c-1](../port-notes/FB-2c-1.md), [FB-2c-2](../port-notes/FB-2c-2.md))

| Do | Expect |
|---|---|
| Right-click Account on the module bar, **Open in its own window** | It opens maximised on the second monitor; the button gets an outline and a window mark |
| Change the patient in Family, then in Account's window, then with Select Patient | Both show the same patient every time |
| Add an insurance plan in Family | Account's window refreshes |
| Type a financial note in Account's window, click into Family | The note is saved (open the patient again to see it) |
| Minimise Account's window, change the patient, restore it | It shows the new patient |
| Drag Account's window from the 100% monitor to the 150% one | It lays itself out again; nothing is cut |
| Log off and on, then exit and start the program again | The window closes, then opens again where it was |
| Open Appointments in its own window, drag an appointment from its pinboard to the main window's schedule | The appointment is placed |
| Open the Chart in its own window, move it to the 150% monitor | The tooth chart draws at the new scale |
| Open Imaging in its own window, start a camera session from it | The session runs and its pictures go to that patient |

## The right side of the main window ([port note FB-2c-5](../port-notes/FB-2c-5.md))

| Do | Expect |
|---|---|
| On the 1920-pixel monitor at 100%, show Family, right-click Account, **Show on the right side** | Account appears on the right with "Beside Family:" above it; nothing in either module is cut |
| Drag the line between the two modules both ways | The border moves; it stops before either module gets too narrow |
| Maximise the main window, then restore it, then make it narrower by hand | The right side follows; when there is no room it closes, and comes back when there is |
| Click Chart, then Family again | Chart shows alone (or with its own choice); Family comes back with Account on the right |
| Choose **Open Account in its own window** in "Beside Family:" | Account moves into its own window; the right side closes |
| Move the main window to the 150% monitor | If Family and Account no longer fit, the right side closes; the module bar's menu says "Not enough room beside Family" |
| Sign in as another user | That user's own choices apply (none until they choose) |
