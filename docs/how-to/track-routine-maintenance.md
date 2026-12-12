# Track routine maintenance

Keep the office's routines on schedule (a sterilizer spore test, waterline tests, an eyewash flush, any equipment or compliance task) and
keep a record of every time one is done. The list starts empty: the office defines its own items.

![The maintenance board: three items overdue, one due soon, one upcoming](../screenshots/howto-maintenance-board.png)

## Set up an item (once per routine)

1. **Manage** module > **Maintenance** opens the board. Click **Add Item** (needs Maintenance Setup).
2. Enter the **name**, what to do, the **schedule** (every N days, weeks, months or years; on chosen weekdays; or N units after the last
   time it was done), how many days ahead it shows as **due soon**, and who it is **assigned to** (a user or a user group).
3. Add the **checklist** steps and the **results** to record (pass or fail, yes or no, a number with limits, text, a date or an
   attachment). Click **Save**.
4. To show what a step looks for (a colour gradient, a test strip, a reference pattern), select the step and click **Picture...**: a JPEG,
   PNG, BMP or GIF of up to 20 MB. **Remove Picture** takes it off. One picture per step.
5. A **Yes/No** result has a **Failing answer**: **No** (the usual: "Was the pattern even?"), **Yes** ("Were there holes?") or **None**
   (the answer is only recorded).

![A Yes/No result that fails on No](../screenshots/howto-maintenance-yes-no.png)

![Editing a maintenance item](../screenshots/howto-maintenance-item.png)

## Record that it was done

1. On the board, select the item and click **Record**.
2. Click a step to see its picture beside the checklist (**View Picture** opens it full size); click it again, or its Done box, to tick it.
3. Double-click each result to enter it, add a note, and click **Save**. The user and the time are recorded; a failed, out-of-range or
   failing-answer result is flagged.
4. When a check fails, **Corrective actions** appears under the note: describe what was done about it. It must be filled in to save.

![Recording a spore test: its checklist and results](../screenshots/howto-maintenance-record.png)

![A failed check with its corrective actions, and the step's reference picture](../screenshots/howto-maintenance-step-picture.png)

## Due dates fall on work days

A due date never falls on a day the office is closed: it moves to the last **work day** before it. A work day is a day someone (a
provider or an employee) is scheduled and that is not a practice holiday. Past the last scheduled day, the weekdays in **Work Days...** on
the board count (Monday to Friday until changed; needs Maintenance Setup). The item window's next due line says when a date was moved.

![Work Days: the weekdays used past the last scheduled day](../screenshots/howto-maintenance-work-days.png)

## Stay on top of it

- The board lists **overdue** items first (red), then **due soon** (yellow), then upcoming. **Mine only** shows your items.
- Overdue and due-soon items also raise **alerts** in the **Alerts** menu (the OpenPMS API raises them): to the assigned person; to an
  assigned group as one alert, which any member's acknowledgement acknowledges for all; to everyone with Maintenance Setup when nobody
  is assigned. **Open** opens the board on the item. The alert goes away by itself once the item is recorded done.
- **History** and **All History** list every completion, with its results and corrective actions, and **Print** and **Export** for an inspection. A completion is never deleted;
  its recorder can **Correct** it, and the correction is logged.

## With the OpenPMS API

Maintenance works through the OpenPMS API on every computer: [Parts of the program that use the API](set-up-the-openpms-api.md#parts-of-the-program-that-use-the-api).
The API keeps the items, completions and audit entries. On a computer without an API address, or when the API is not answering, the board
says so and offers **Retry**.

## More

The full design: [routine-maintenance.md](../specs/routine-maintenance.md) and round 2, step pictures, Yes/No results, corrective actions and
work days: [routine-maintenance-2.md](../specs/routine-maintenance-2.md).
