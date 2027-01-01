# Send claims through your own clearinghouse connection

Keep sending claims from Open PMS through the clearinghouse the practice has a contract with, while the OpenPMS API makes and keeps the claims. You send as you always did. What is new: when nobody
knows whether a claim went out, Open PMS says so, holds the claim back, and lets you settle it, so that no payer gets a claim twice.

## Set it up

1. **Setup** > **Family / Insurance** > **Clearinghouses**: the clearinghouse is in the list, with its login and folders, and is the default for dental claims (**Set Default** > **Dental**).
2. Open it and look at its format: **5010**. The old format 4010 is no longer sent; a connection that is still set to it is refused until you choose 5010.
3. In the **Claims** group, turn **Legacy Open Dental claims** on and click **Save**. The window says if it cannot be changed yet, for example while claims are being sent.
4. Restart Open PMS on every computer.

![Clearinghouses: the Claims group says who sends the claims](../screenshots/howto-own-clearinghouse-setting.png)

The computers need the OpenPMS API to send: if it does not answer, nothing is sent or printed, and Open PMS says so. A practice in Canada can't use this version.

## Every day

- **Send E-Claims**, **Print** and **Get Reports** in **Insurance Claims**, and **Send** in **Edit Claim**, work as before.
- While claims are being sent, their rows say **Being sent since** with the time, the user and the computer. Nobody else can send or print them meanwhile.

## A claim that may have been sent

The internet can break off, or a computer can stop, just as claims go out. Then the claim's row in **Insurance Claims** says **May have been sent**, and there is an alert, **A claim may have been
sent: settle it**. Open PMS does not send or print the claim until you settle it. Sometimes it settles itself: when a report from the clearinghouse names the claim, it counts as sent.

![Insurance Claims with a claim that is being sent and one that may have been sent (fictional patients)](../screenshots/howto-own-clearinghouse-insurance-claims.png)

1. Look with the clearinghouse (its website or program), or ask the payer, whether they have the claim. **Not listed does not mean that it did not arrive:** a claim can take a day or more to show.
2. In **Insurance Claims**, right-click the claim (or select several first), or open it and use the buttons in its **Delivery** row:
   - **It Went Out:** the claim counts as sent. If the next insurance's claim can go now, Open PMS asks about it, as after any send.
   - **It Did Not Go Out:** Open PMS asks first whether the payer or the clearinghouse said that they do not have it. **Yes**: the claim waits again, and you send it as usual.
3. If other claims went in the same file, Open PMS names them and asks whether the answer is the same for them. **Yes** settles them all, **No** only the ones you chose.

If the OpenPMS API finds out meanwhile that the clearinghouse has the claims, it says so, and they count as sent.

While a claim is still **being sent**, only the person who is sending it can settle it, on the same computer: if Open PMS stopped there, start it again first. Everybody else waits: without a result, the
row changes to **May have been sent** after a while.

![Edit Claim: the Delivery row of a claim that may have been sent, with its two buttons (fictional patient)](../screenshots/howto-own-clearinghouse-edit-claim.png)

Settling needs the permission Claim Send.

## Switch to sending through the OpenPMS API

Click **Get Reports** in Insurance Claims first. After the switch, reports of claims that you sent through your own connection no longer come by themselves; Clearinghouses reminds you when claims went out
in the last 14 days. Then turn **Legacy Open Dental claims** off ([send claims through the OpenPMS API](send-claims-through-the-openpms-api.md)).

Reference: [the design](../specs/legacy-claims-sending.md), [port note LEGACY-LS6](../port-notes/LEGACY-LS6.md).
