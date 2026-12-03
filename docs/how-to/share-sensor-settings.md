# Share a sensor's settings between computers

Save a sensor's driver settings once and use them on every computer: its X-ray source, tube current, timeouts and the other settings the
sensor's driver lists, and the image settings `Bits`, `ByteOrder16` and `Polarity`. A USB sensor that moves between operatories then needs
no setting on each computer. What stays on each computer: the sensor's USB ID and other hardware identifiers, and the driver install.

![Capture settings of a sensor not stored yet: the move notice, the Shared column, the USB ID selected and not shared](../screenshots/howto-capture-settings-shared.png)

## Move the device's settings (once)

1. On the computer where the sensor is set up, open **Setup** > **Imaging** > **Devices**, double-click the sensor, then
   **Capture settings** (needs the Setup permission). The line under the file name says "These settings are kept on this computer only.
   Saving moves the ones marked Shared to the database, for every computer."
2. Check the **Shared** column. `Bits`, `ByteOrder16`, `Polarity` and the display image keys `DisplayItem` and `RawCategory` (the category for 16-bit originals, [take X-rays](take-x-rays.md#the-16-bit-original)) say **all computers**. Each driver setting (`Source.*`) has an **X**
   when it is shared; the sensor's USB ID and other hardware identifiers start without one. To change it, select the row and tick or untick
   **Shared: every computer uses this value** under the list (or click its Shared cell).
3. Click **Save**. The confirmation lists what moves to the database; the save is recorded in the security log.

## On every other computer

1. Open the same device's **Capture settings**. The shared rows show the saved values. If the line under the file name says
   "capture.ini on this computer still has driver settings for this device, which are no longer used; Save removes them", click **Save**.
2. Fill in this computer's own values (the rows without an X, such as the USB ID), and **Save**.

If `Bits`, `ByteOrder16`, `Polarity`, `DisplayItem` or `RawCategory` changed, run the device's **Test capture** once, on any computer.

## When the capture says the settings were changed outside

"The shared setting ... of this device was changed outside Open PMS - Dental; review it in Setup." (or "The driver settings of this
device were changed outside ...") means the saved values no longer match the last save in the security log. Open **Capture settings**:
the rows that differ are marked "changed outside Open PMS - Dental". Check them, correct them if needed, and click **Save**.

Reference: [the clinic setup runbook, section 15](../admin/intraoral-capture-setup.md#15-sensor-source-13-continuous-mode-device-events-device-online-opt-in)
and the design, [sensor-settings-per-device.md](../specs/sensor-settings-per-device.md).
