# Bring back a deleted ERA

An ERA that was deleted by mistake can come back as the payer sent it, until it is 90 days old. You need **Claim Send** and **Insurance Payment Create**, and a server of version 1.1.

![Deleted ERAs](../screenshots/howto-deleted-eras.png)

1. In the Manage module, open **ERAs** and click **Deleted ERAs** at the bottom.
2. Select the ERA and click **Import Again**.
3. Was its payment entered by hand meanwhile? Then click **No**: with the ERA back, it could be entered a second time. Otherwise click **Yes**.
4. Refresh the list of ERAs. The ERA is there in a moment. Where the carrier's ERAs are posted automatically, it is posted too.

A payment file can hold several ERAs. All that were deleted come back together; those that are there stay as they are.

## When Open PMS fetches the reports itself

With **Legacy Open Dental claims** on, the ERA comes back with its file:

1. Find the file in the folder `Archive_` with the year, in the clearinghouse's Report Path.
2. Move it back into the Report Path.
3. In Send Claims, click **Get Reports**.

## Before you delete one

When claims of the ERA are still open, Open PMS names them and asks once more. Once the ERA is gone, nobody is reminded that the payer has paid them.

More: [how it works](../specs/deleted-era-again.md).
