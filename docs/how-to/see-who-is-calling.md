# See who is calling

With the softphone on ([Turn on the softphone](turn-on-the-softphone.md)) and the OpenPMS API's CRM there for the signed-in user (an API
address and the **Communication Contacts** permission), an incoming call shows who is calling, and the calls the softphone places and
answers are recorded in the CRM, so the timeline and the follow-up inbox know who called whom and from which workstation. Design:
[specs/crm.md](../specs/crm.md), section 13.

## An incoming call

The notice opens at once with the number and the phone system's caller name; **Answer** is ready, and nothing waits for the lookup. Under the
caller name, a band says who the number is: "Looking up who is calling..." for a moment, then

- **a patient**: the name, which of the chart's numbers it is, "Has an appointment booked", and the number's CRM contact with what is waiting
  for it in the inbox. **Open chart** opens the patient in the Family module (the notice stays on top while the call rings); **Open contact**
  opens the CRM contact;
- **several matches** (a family's home number, an insurance carrier): a list; **Open chart** opens the selected patient, and "<N> more..."
  opens Select Patient with the number;
- **a CRM contact** (a lead, a business, spam): its status, who it is assigned to and what waits in the inbox; **Open contact**;
- **a new number**: **Add and open** adds it to the CRM and opens it;
- a hidden number, one of the practice's own lines, or "Open PMS could not look up who is calling in time." when the API is slow.

None of the buttons answers or declines the call. A user without Communication Contacts sees the number only.

![An incoming call from a patient with a CRM contact](../screenshots/howto-softphone-caller.png)

## During the call

The softphone window shows the same band for the call, with **Open chart** and **Open contact** at hand. A call placed from a patient's
chart shows that patient. The line at the top is the workstation's line from the OpenPMS API (its extension and the line it calls out
on); a line that is not working shows in amber.

![The softphone during a call from a patient](../screenshots/howto-softphone-caller-call.png)

**Got their number?** A caller with a hidden number who gives it during the call: type it in the box and click **Move this call to that
number**; the call is filed under that number's contact, which then shows in the band.

![Got their number? for a caller with a hidden number](../screenshots/howto-softphone-got-their-number.png)

## What is recorded

Each call the softphone places is recorded in the CRM before it is dialled (the API gives the number to dial, with the workstation's dial
prefix), with the patient it was placed from; each call answered here is recorded as answered by this user at this workstation, so the
inbox says "Answered by <user>". When the API does not answer within 2 seconds, the call is dialled anyway and only the phone system's
history has it. Nothing of a number or a name is written to the program's log.

The pictures are drawn by the opt-in test `SoftphoneWindowTests.HowToScreenshots_Softphone` ([how screenshots are made](../screenshots/README.md)).
