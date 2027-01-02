# Decide predeterminations

The provider decides, in the Treatment Plan module, which procedures get a predetermination (a preauthorization) from the patient's
insurance. Open PMS then makes and sends each one by itself: no one opens Edit Claim or presses Send. The OpenPMS API keeps the decisions
and each procedure's state, and files the follow-up tasks.

## Before you start

- The providers' user group has **Predetermination Decision** (Setup > Users and Security > Security, under the OpenPMS API's permissions). Without it the
  column is shown read-only.
- The practice has a default dental clearinghouse that sends 837 claims (Setup > Family / Insurance > Clearinghouses).
- A practice that changed its Treatment Plan display fields adds **Predet** in Setup > Display Fields (Treatment Plan category).

## Decide in the Treatment Plan module

![The Treatment Plan module's Predet column: a candidate, ticked, unticked, sent, answered and lapsed procedures](../screenshots/howto-predet-column.png)

1. Open the patient's current treatment plan. The **Predet** column, first in the procedure grid, shows each treatment-planned procedure:
   - `?` (red): a code the patient's carrier or the practice lists for a predetermination, not decided yet.
   - ☑: a predetermination will be sent (one that somebody made by hand is sent from Insurance Claims). ☐: none. Blank: not decided, not a listed code.
   - `Sent 12/06`, `$820.50 / $430` (the plan pays / the patient pays) and `Lapsed`, as the payer's answer comes in.
   - `Declined 12/10`: the patient chose another treatment option on that day, and only the options they declined hold this procedure.
     It cannot be changed and no predetermination is sent for it. If the provider saves the option again, the procedure counts again,
     with the earlier tick or untick ([see declined treatment options](see-declined-treatment-options.md)).
   Rest the mouse on a cell to see more: when it was sent and when the answer is expected, the payer's notes, when the estimate lapses.
2. Click a cell to tick it, or click a ticked one to untick it. To decide several at once, select their rows and press **Space**.
3. Move on. Once the patient's decisions have been left alone for the quiet time (15 minutes unless changed), or as soon as you open
   another patient or leave the module, Open PMS makes one preauthorization for the patient's primary plan with the ticked procedures and
   sends it through the clearinghouse. The cell then shows **Sent**. If Open PMS was closed before then, the next sign-in on any computer
   makes and sends it, or the next time somebody opens the patient's treatment plan. The same holds for one that still waits since an
   earlier version.

Where the practice's server sends the predeterminations, nobody has to be signed in, and Open PMS may be closed: the server makes and
sends them some minutes after the last tick. Rest the mouse on a ticked cell: it says so. With Legacy Open Dental claims on, Open PMS
does it as described above.

To keep one back, set its status to Unsent or Hold in Edit Claim: Open PMS then neither sends it nor makes another. Send it from Send
Claims when it may go.

If something stops it (no clearinghouse, a procedure marked "Do not bill to ins", procedures of different clinics), nothing is made, the
procedures stay ticked, and an alert in the **Alerts** window says why ("A predetermination was not sent";
[work through the alerts](use-the-workflow-window.md#work-through-the-work-list)). If the preauthorization is made but cannot be sent
(missing claim data, a clearinghouse that does not send 837s), it waits in Send Claims and the alert says why. Fix the reason and open the
patient again: the program sends it then, and the alert clears by itself. The alert names the patient and the procedures by number only.

Where the practice's server sends the predeterminations, opening the patient is not enough: when the reason is fixed, **take the tick away
and set it again**. The server then sends it after the quiet time. One procedure of the patient is enough. Or, if the preauthorization
waits in Send Claims, send it there. Without either, the server tries again a day later.

**Sent?** in red: the predetermination was sent, but nobody knows whether it arrived. Open PMS does not send it again by itself. Ask the payer or the clearinghouse before you send it again, even if it is not listed there yet.

A sent predetermination is not changed in the column: to withdraw it, right-click its cell, choose **Withdraw Predetermination...** and
pick the task list; a task is filed for the person who calls the payer.

The `[PreAuth]` marker in the Description column, the Chart's reminder and the appointment's PreAuth tag follow the decision: an unticked
procedure is no longer flagged, nor is one only declined options hold, and a ticked one shows **PreAuth on its way** in grey. They flag the same codes as the column's `?`,
the practice's list included, and also a code only a secondary carrier lists: that predetermination is made by hand, with the
PreAuthorization button ([one rule](../specs/predetermination-decision.md#7-one-rule-for-needs-a-predetermination)).

## Booking while the answer is out

![Edit Appointment's note: the predetermination expected about 12/13, and an answered one's figures](../screenshots/howto-predet-appt.png)

A predetermination's answer can take a week or more. Book the appointment as usual: nothing is blocked. When the appointment holds
treatment-planned procedures with a predetermination, **Edit Appointment** says what is known, above the appointment note:

- Booked before the answer is expected: "Predetermination expected about 12/13: the patient's portion is an estimate until then." Tell
  the patient; whether to wait is their choice.
- Otherwise, while it is out: when it was sent and when the answer is expected.
- Answered: what the plan pays and what the patient pays.
- In red, first: the payer's estimate lapses before the visit, or has lapsed. Tick the procedure again in the Treatment Plan module for a
  new predetermination, or book the visit earlier.

The follow-up tasks (the patient's portion rose, no answer two working days before the visit) are filed by the OpenPMS API in the task
list chosen below; the program files none.

## Set up the codes, the quiet time and the follow-up

![Setup > Family / Insurance > Predeterminations](../screenshots/howto-predet-setup.png)

Open **Setup** > **Family / Insurance** > **Predeterminations** (needs Setup):

- **Candidate procedure codes**: codes and ranges the practice always marks `?`, besides each carrier's own list (Edit Carrier). Type
  them as in Edit Carrier (`D2740, D6010-D6199`), or click **...** to pick them.
- **Quiet time before sending**: 1 to 240 minutes.
- **Follow-up, kept by the OpenPMS API** (needs Workflow Setup to change): how much the patient's portion may rise before a task asks the
  front desk to tell the patient; how many working days before the appointment a missing answer files a task; the days to an answer the
  API assumes for a payer until it has measured enough of the practice's answers; how many answers it measures and needs; and the task
  list for these tasks (the front desk's unless chosen). If the API does not answer, that part is blank and says why; the codes and the
  quiet time can still be saved.

Click **Save**.

## See also

- [The design: predeterminations decided by the provider](../specs/predetermination-decision.md).
- [Send claims and check eligibility through the OpenPMS API](send-claims-through-the-openpms-api.md).
