# Delete procedures from the treatment plan

Remove planned procedures in the Treatment Plan module without opening each one.

![The Treatment Plan module with two procedures selected and the Delete button beside Save TP](../screenshots/howto-tp-delete.png)

## Delete

1. In the **Treatment Plan** module, with the active plan shown, select the procedures in the **Procedures** grid: click, Ctrl+click or
   Shift+click.
2. Click **Delete** (between Save TP and Refresh), or press the **Delete** key.
3. The program asks "Delete 2 procedures from the treatment plan?". **Yes** is the default: press **Enter** or click Yes. **No** keeps them.

The procedures are deleted as the Chart deletes them, with the same checks. You need the Procedure Delete permission; a procedure with a
payment on it, part of an ortho case, or the last procedure of a pre-authorization is skipped, and a message says which and why. When the
selection would remove a procedure its appointment requires, or leave an appointment without procedures while appointments require them,
nothing is deleted and the message says why.

A saved plan is a record and does not change: to delete from it, show the active plan. The Chart's own Delete asks the same Yes/No question.

See [the design](../specs/fb3-revisions.md#5-fb-3d-deleting-procedures-from-the-treatment-plan).
