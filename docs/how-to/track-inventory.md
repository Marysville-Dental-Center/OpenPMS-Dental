# Track inventory

Stock of supplies goes down by itself when procedures are completed. Scanning a barcode receives orders and counts stock; supplies can be
tracked by lot and expiry date; low stock and expiring lots raise alerts. Tracking is off until you turn it on.

![The Materials used window after a composite filling: the procedure's default materials, ready to confirm](../screenshots/howto-inventory-materials-used.png)

## Turn it on (once)

1. **Setup** > **Manage** > **Inventory** (or, in the **Manage** module, **Supply Inventory** > **Inventory** > **Setup**): tick
   **Inventory tracking is on**, set how many days before expiry to be alerted, and click **Save** (needs Setup).

   ![Inventory setup](../screenshots/howto-inventory-setup.png)

2. For each supply (**Supply Inventory** > **Supplies**, double-click it): enter its barcode and a **Reorder Level** (the low-stock alert),
   and tick **Tracked by lot and expiry** for supplies with lot numbers, and **Implant (lot on procedure)** to record the lot with the
   patient's procedure.
3. **Default Materials...** in the same window (or **Supply Inventory** > **Inventory** > **Default Materials of Procedure Codes**): give
   each procedure code the supplies it uses, with quantities.

## Every day

- **Completing a procedure** opens **Materials used** (above) with the code's default materials. Change a quantity, scan or **Add** an item,
  **Remove** one, then **OK**: what is confirmed is deducted, soonest-expiring lot first. Un-completing or deleting the procedure puts it back.
- **Receiving an order:** **Supply Inventory** > **Orders**, select the order, **Receive**. Scan each item as you unpack it (each scan adds one), enter lot
  and expiry for lot-tracked supplies, then **Post**.
- **Alerts:** low stock and lots expiring soon appear in the **Alerts** menu of the users who hold **Inventory Adjust**. The OpenPMS API
  checks every 5 minutes and raises one alert for all of them: acknowledging it acknowledges it for everyone. **Open** opens Supply
  Inventory on the supply. An alert goes away by itself once the stock is received or counted, or the lot is used up.

## Count stock

**Supply Inventory** > **Stock Count**. Scan each item (each scan adds one) or type the counted quantity. Each row is saved as it is counted,
so a count can be closed and resumed on any workstation. Enter a **Reason** and click **Post** to write the differences (needs Inventory Adjust).

![A stock count in progress: three items counted, one short](../screenshots/howto-inventory-stock-count.png)

## More

- **Reports** > **Standard**, **Lists**, **Supply Usage** (or **Supply Inventory** > **Inventory** > **Usage Report**): quantity and cost
  used, by item and by procedure code.
- The full design: [inventory-tracking.md](../specs/inventory-tracking.md).
