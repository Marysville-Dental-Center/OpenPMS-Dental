# Choose several procedure codes at once

Add an exam, a cleaning and X-rays to a patient in one go, or give an auto note all its codes, from the Procedure Codes list.

## Choose them in the list

1. Open the list where you add codes: **Procedure List** in the Chart's Enter Treatment, or **Add** in Edit Appointment.
2. Click the first code. Hold **Ctrl** and click each other one, or hold **Shift** to take all between.
3. When the next code is not in view, search again or choose another category, and click it with **Ctrl** too. The line under the list
   names what you have chosen, like **Chosen (3): D0120, D0274, D1110**. A click without Ctrl starts anew with that code alone, and
   **Clear** takes all of it away.
4. Click **OK**. To take only one code, double-click it.

![The Procedure Codes list with four codes chosen, named in the line under it](../screenshots/howto-several-codes.png)

## What happens then

- **In the Chart** the codes go in like a procedure button with the same codes: with the teeth and surfaces that are marked, the priority and
  the entry status. **Edit Procedure** opens for a code that still needs a tooth, a surface or a quadrant.
- **In Edit Appointment** codes that need no tooth or area go onto the appointment at once. **Edit Procedure** then opens for each of the
  others. **Cancel** there leaves that one out, and the next one opens.
- **In Auto Note Edit** the button **...** beside **Procedure codes** opens the list. The codes you choose come after those in the box, and
  none is added twice.

When the server doesn't answer in between, Open PMS stops there and names the codes that were not entered.

See [the design](../specs/choose-several-codes.md).
