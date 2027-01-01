# Take X-rays with a sensor

Take a series (BWX, FMX) or a single X-ray from an intraoral sensor. The capture session shows the patient, the mount's slots and each image
as it arrives, so every X-ray goes into the right slot of the right patient.

![The capture session: two of four slots taken, waiting for the exposure of slot 3](../screenshots/howto-xray-session.png)

## Set up (once per computer)

1. Install the sensor's driver and TWAIN source with the supplier's own installer, and connect the sensor.
2. **Setup** > **Imaging** > **Devices** > **Add**: a **Description** staff will recognise, **Device Type** Twain Radiograph, the
   sensor's **Twain Name** picked from the list, then **Capture settings** and **Save**. The first save keeps the sensor's shared settings
   for every computer; on the next computers, open **Capture settings** and **Save** once
   ([share a sensor's settings](share-sensor-settings.md)).
3. Run the device's **Test capture** once; until then images are taken in 8 bits.
4. **Setup** > **Imaging** > **Mounts**: check each mount's slot order, sizes, rotation and tooth numbers.
5. To keep the 16-bit originals apart and work with the sensor software's own display image (only when the TWAIN source's published contract
   offers one): in **Capture settings**, set **DisplayItem** to the item number the contract names, select **RawCategory**, click **New...**
   and keep the name **X-ray originals** (or pick a category without usage letters), then **Save**. The line under the rows says
   "16-bit originals are kept in ...". Run **Test capture** once more: until then X-rays are taken in 8 bits.

   ![Capture settings with the display image on: the category for 16-bit originals selected, New... beside it](../screenshots/howto-capture-settings-display-image.png)

The details for each step: [the clinic setup runbook](../admin/intraoral-capture-setup.md#6-set-up-the-imaging-device-in-open-pms---dental).

## Take a series

1. Select the patient, open **Imaging**, and select a category (not a mount).
2. **Mount / Acquire**: pick the mount and the sensor, then **Create Mount and Acquire**. The capture session opens (above).
3. Check the patient's name and the target slot (yellow) in the green bar, then expose. The X-ray shows in its slot at once, and in
   **Last image**, and the session moves to the next empty slot.
4. To retake, click the slot (or **Retake slot N**); to skip one, **Skip**. Once every slot has an X-ray the sensor stays ready: keep
   exposing, and each further X-ray is added to the layout's unmounted bar as **Extra 1**, **Extra 2**, ..., shown in a strip under the
   slots with the next one in yellow (a skipped slot is taken when you click it). Click **End** when the series is done.

   ![Every slot taken, two extras in the strip under the slots, the sensor waiting for Extra 3](../screenshots/howto-xray-extras.png)

A retake goes into the slot you tapped, and the old X-ray is kept in the unmounted bar. Expose again without tapping the slot and the new
X-ray goes into the next empty slot, under the wrong teeth.

**An image is incomplete?** If a part of an X-ray didn't arrive, the message says how much is missing and where, and that part is striped. The X-ray is
saved in its slot all the same. Let the dentist look at it before anybody exposes again.

**Never re-expose a patient until the images are checked.** If an image seems missing, see
[what to check first](../admin/intraoral-capture-setup.md#1-rules-that-always-apply).

## When the server is away

Go on taking X-rays. Each one waits on this computer and is filed by itself when the server is back. **Don't expose again because an X-ray isn't in the patient's images yet.**

- In a mount that was open already, the session goes on.
- A new mount can't be started: **Mount / Acquire** says so before you expose. Take single images, without a mount, and use **Group into Mount** when the server is back.
- Stay signed in on this computer until the images are filed. After somebody else signed in, they have to be [filed by hand](x-rays-that-wait-on-a-computer.md).

More: [when the server is away](when-the-server-is-away.md).

## Per slot, continuous and batch

- **Per slot** (the usual way): after each exposure the X-ray goes into its slot, and the sensor software starts again for the next slot.
- **Continuous**, when an administrator turned it on: the sensor stays ready between slots, so there is no wait. Everything else is the same.
- **Batch** ("Twain Multi") is never used for patients. It shows nothing until the end and files the X-rays in the order taken, so one
  retake or skipped tooth puts every later X-ray under the wrong teeth.

The comparison and the reasons: [four ways to take X-rays](../admin/intraoral-capture-setup.md#four-ways-to-take-x-rays).

## The 16-bit original

With step 5 set up, each 16-bit X-ray is kept twice: the sensor software's display image goes into the slot (the X-ray staff work with,
adjust, draw on and attach), and the untouched 16-bit original goes into the category for originals. The session says "Saved to slot N
(16-bit original kept)".

![Image Info of an X-ray kept with its 16-bit original: the line about the original and Open](../screenshots/howto-image-info-16-bit-original.png)

- **Info** on the X-ray shows "16-bit original: <category>, <date>" with the rendering's name; **Open** shows the original in a window of its
  own, also when its category is hidden. **Info** on the original says where its display image is.
- **Delete** and **Move to Patient** always take both images; the question names both.
- When the sensor software rotated or mirrored the display image, Info says so: the two images then differ in orientation.

## More

- Double-click **Last image** to open it in a window of its own, for example on the patient's monitor
  ([second monitor](show-images-on-a-second-monitor.md)).
- To send an X-ray to someone, **Export** it as a JPEG (offered first). For a 16-bit X-ray, choose **DICOM** to pass on the file with all its bits.
- A single X-ray: select a category, **Mount / Acquire**, pick only the sensor, **Acquire**.
- Notices, failures and recovery: [the clinic setup runbook](../admin/intraoral-capture-setup.md#9-notices-and-what-they-mean).
