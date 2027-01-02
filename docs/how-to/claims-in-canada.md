# Claims in a Canadian practice

What a practice in Canada can do with Open PMS, and what has to wait.

**Open PMS isn't certified by the Canadian Dental Association. Ask your network before you send.** The association takes claims only from software that it has certified for CDAnet. Open PMS writes the messages all the same, so it is your
network that says whether it takes them. If it doesn't, print claims and mail them.

## What works, and what doesn't yet

| | |
|---|---|
| Claims and predeterminations made by Canada's rules, with lab fees and at most seven procedures on a claim | yes |
| The claim on paper, in the form for Canada | yes |
| RAMQ (Quebec): a file of the claims, which you upload yourself | yes |
| Sending through CDAnet: claims, predeterminations, reversals, attachments, eligibility, the mailbox (Outstanding), reconciliations | yes, with the software number that your network gives you |
| ITRANS 1 | no: it was retired on June 30, 2026. Set such a clearinghouse to **ITRANS 2.0** |

We have tested this with made-up claims and made-up answers only, never with a network or with RAMQ. Look closely at your first claims.

## Set it up

1. **The server.** The OpenPMS API has to be later than 1.0.0. Its administrator turns claims to Canada on in its settings, where they are off at first, and gives it its key for the program links if it has none yet.
2. **Every computer.** In Windows, set the region to **English (Canada)** or **French (Canada)**.
3. **The practice.** In **Setup** > **Preferences**, under **Main Window - General** on the page **Miscellaneous**, choose the same for **Language and region used by program**. Both have to be Canada: when only one of the two is, Open PMS says so at the start and sends nothing to a network.

**When Open PMS doesn't start** on a computer set to Canada and says that the OpenPMS API doesn't take Canada's claims, something of step 1 is missing: the version, the setting or the key.

## Send through CDAnet

Open PMS doesn't talk to ITRANS or to a network itself. It puts each message as a file into a folder on the computer, where the service of the CDA or of the network takes it, and waits for the answer in the same folder.

1. Ask your network whether it takes claims from Open PMS, and for the **software number** it gives Open PMS. It has three letters or digits and stands in every message.
2. In **Setup** > **Family / Insurance** > **Clearinghouses**, open the clearinghouse. Its **Format** is **Canadian**.
3. Enter the number as **Software number (from your network)**. Without it Open PMS sends nothing and says why. With clinics, it is the practice's: choose **Unassigned/Default** to enter it.
4. Choose the folder for **Claim Export Path** with **Browse**. It is the folder that the service was set up with.
5. Choose **Download EOBs and Auto Receive** if the payment in an answer is to be entered by itself. With **Do Not Download EOBs** the answer is kept and no payment is entered: you enter it yourself.

### When no answer comes

Open PMS waits up to 2 minutes for the answer. When none comes, nobody knows whether the claim arrived, and it shows **May have been sent**. If the answer comes later, Open PMS reads it by itself, and the mark goes away. Until then the claim can't be
sent again, changed or deleted.

1. Ask the carrier or your network whether they have the claim, or click **Outstanding** in **Insurance Claims**.
2. In **Edit Claim**, or with a right-click in **Insurance Claims**, click **It Went Out** or **It Did Not Go Out**. After **It Did Not Go Out** you can send it again.

Not listed doesn't mean that it didn't arrive: [a claim that may have been sent](a-claim-that-may-have-been-sent.md).

## Claims on paper

Open the claim in **Edit Claim** and click **Print**. When the payment comes, [enter it](enter-a-claim-payment.md) as any other.

## RAMQ

1. In **Insurance Claims**, select the claims for RAMQ and click **Send E-Claims**. Open PMS writes a file into the folder of that clearinghouse (**Setup** > **Family / Insurance** > **Clearinghouses**) and says where it is.
2. Upload the file to RAMQ yourself.
3. The claims stay **Waiting to Send**, because Open PMS can't know whether you uploaded the file. When you have, open each claim and set its **Claim Status** to **Sent**.

Reference: [the design](../specs/canada-claims-program.md), [port note CANADA-LS7](../port-notes/CANADA-LS7.md).
