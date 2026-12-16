# Attach images to a claim

Attach a patient's X-rays and photos to a claim by picking them from thumbnails: each picture on its own, dated, with its tooth numbers.

![Attach Images for a fictional patient: bitewings, FMX films and photos under their folders, two films selected and the second one previewed](../screenshots/howto-attach-images.png)

## Attach pictures

1. Open the claim in **Edit Claim**, then the **Attachments** tab, and click **Add** under **Attached Images**. **Attach Images** opens.
2. The patient's pictures are under their folders, newest first. Under each picture are its date and its tooth numbers (its description
   when it has no teeth). A picture in a mount, such as one film of a bitewing series, is shown and attached on its own.
3. Click a picture to see it large on the right, as the claim will get it. **Ctrl**+click adds or removes one, **Shift**+click selects a
   run of them; the arrow keys move and **Ctrl+A** selects all.
4. Click **Attach** (or double-click a picture). The selected pictures are added to the claim's attachments, and the radiograph count
   goes up by one for each.

**Import**, **Snipping Tool** and **Paste Image** still add a picture from a file, a snip or the clipboard; it is saved in the claim
attachments folder and attached at once.

## Choose the folders it shows

By default every folder shows. To show only some (for example BWs, FMXs, Panos, Tooth Charts and Photos):

1. **Setup** > **Definitions** > **Image Categories**, and double-click a folder.
2. Check **Show when attaching images to a claim**, and **Save**. Do the same for each folder to show.

Once one folder is checked, only the checked folders show. Uncheck them all to show every folder again.

![The FMXs folder's edit window with Show when attaching images to a claim checked](../screenshots/howto-image-folder-claims.png)

## See also

- Sending the attached images with the claim: [Send claims through the OpenPMS API](send-claims-through-the-openpms-api.md#attachments).
- Reference: [the design, section 4](../specs/fb4-revisions.md#4-fb-4c-claim-attachments-as-pictures), [port note FB-4](../port-notes/FB-4.md).
