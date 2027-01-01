# A claim that may have been sent

Sometimes nobody knows whether a claim reached the payer: the connection broke off, or the payer's site stopped answering. A claim that arrives twice can be refused as a duplicate, or be paid twice and asked back. So Open PMS never sends such a
claim again by itself, and asks before you do. This page says what the words mean and what to do.

**One rule for all: not listed does not mean that it did not arrive.** A payer's site can take a day or more to show a claim. Send again only when the payer or the clearinghouse says that they do not have it.

## What the claim says

| In Insurance Claims, Claims to Send, Edit Claim or the Account | What it means | What you do |
|---|---|---|
| **Being sent since ...** | Somebody is sending it now | Wait |
| **May have been sent** | It was sent through your own clearinghouse, and nobody knows how it ended | Ask the clearinghouse. Then settle it: **It Went Out** or **It Did Not Go Out** ([the steps](send-claims-through-your-own-clearinghouse.md#a-claim-that-may-have-been-sent)) |
| **May be with the payer: don't send it again** | The server looks for it on the payer's site, several times over some days | Wait. When it is found, the claim shows **Delivered** |
| **Failed: check with the payer before resending**, **ask the payer before you send it again**, or **Not found on the payer's site** | The server has looked and not found it, or nobody could look | Call or write to the payer. Only if they don't have it: send it again |
| **Failed**, with another reason | The payer does not have it | Correct what the reason says, and send it again |

After a click on **Send** the program can also say: "The claim may have been sent. Look at its history before you send it again." Then do that first.

## When you send it again

1. Open PMS shows a warning that names each claim. The default answer is **No**.
2. Click **Yes** only when the payer or the clearinghouse said that they do not have it. Write in the claim's note whom you asked, and when.
3. In Insurance Claims, **No** leaves the other claims selected. The next click sends them.

The same warning comes before you print such a claim.

## Predeterminations

A predetermination can be in doubt in the same way: "nobody knows whether it arrived". Ask the payer, or click the cell in the Treatment Plan to send none.

More: [send claims through the OpenPMS API](send-claims-through-the-openpms-api.md#a-claim-that-may-be-with-the-payer),
[send claims through your own clearinghouse connection](send-claims-through-your-own-clearinghouse.md).
