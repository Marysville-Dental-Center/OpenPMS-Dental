# Take images out of a mount and group images into one

Take one image, or every image, out of a mount as single images, put single images you select into a new mount, or drag a single image
into a mount you have. Nothing is copied
and nothing is deleted: each image keeps its file, its adjustments, its teeth and its signature.

![Group into Mount with five bitewings: four by teeth and date, one to the unmounted area](../screenshots/howto-mount-group.png)

## Take an image out of a mount

1. In **Imaging**, open the mount and click the image.
2. Right-click it and choose **Save as Single Image**, then **OK**. For an image in the unmounted area under the mount, select it there and
   click **Single Image**.
3. The image appears in the image list, in the mount's category, selected. The mount keeps an empty slot. An image without a description
   gets the mount's and the slot's, for example "FMX, #3-5".

To take every image out, right-click the mount in the image list (or the mount outside its slots) and choose **Split into Single Images**.
The emptied mount is deleted, unless it has a note or drawings of its own.

## Group images into a mount

1. In the image list, **Ctrl+click** each image (or **Shift+click** for a range). The last one clicked is shown.

   ![Three X-rays selected in the image list](../screenshots/howto-mount-group-selected.png)

2. Right-click one of them and choose **Group into Mount...**.
3. Pick a **Layout**: a mount layout from Setup, or **Simple grid** with its number of **Columns**. Images go to the slots whose teeth
   match theirs, the rest by the date taken; move one with **Up** and **Down**, or press **By teeth** or **By date**. Images beyond the
   slots go to the mount's unmounted area.
4. Check the **Category**, **Description** and **Date**, then **OK**. The new mount is selected.

Taking images out needs **Image Edit**; grouping also needs **Image Create**. A signed image also needs **Signed Image Edit**. PDFs,
videos and other files cannot go into a mount. If someone changed one of the images on another computer, nothing is changed and the list
refreshes. To undo, group the images again, or split the mount.

## Drag a single image into a mount

1. In **Imaging**, click the mount in the image list so it shows.
2. Drag a single image from the image list onto a slot. The slot under the pointer is outlined; elsewhere the pointer says no.

   ![A single image dragged over the empty third slot of a bitewing mount, the slot outlined](../screenshots/howto-mount-drop.png)

3. Let go. An empty slot takes the image. On a filled slot, the image already there moves to the unmounted area under the mount; nothing
   is deleted. Dropped on the unmounted area (shown when the mount has unmounted images), the image joins it.

The image keeps its file, date, adjustments and signature, takes the mount's category, and the slot's teeth when it has none. The same
permissions as grouping apply, and only the mount's own patient's images go in. To undo, take the image out again (**Save as Single
Image**).

## More

The designs: [fb2-blockouts-and-mounts.md](../specs/fb2-blockouts-and-mounts.md), section 5;
[imaging-viewer-enhance-and-mount-drop.md](../specs/imaging-viewer-enhance-and-mount-drop.md), section 2.
