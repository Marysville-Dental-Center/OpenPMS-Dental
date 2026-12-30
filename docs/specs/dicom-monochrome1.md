# X-rays stored the other way round (MONOCHROME1): how they should look

Status: **for the owner to decide.** Nothing is built. The [DICOM reader](dicom-reader.md) reads these files; this is about how they are drawn.

## The fault

A DICOM file says whether its low values are black (MONOCHROME2) or white (MONOCHROME1). The program ignores that when it draws: a MONOCHROME1 X-ray shows as a negative, with enamel dark and air bright. With 12 bits
stored it is worse: the import keeps a window in the wrong order (for example 205 to 35), and the picture is only black and white.

Only files that come from elsewhere can be of this kind. The program's own X-rays are always MONOCHROME2, so none of them changes with any of the answers below.

## Why it is a choice

Some of these images were seen as they are, and somebody may have set their brightness or pressed Invert to see them the right way round. Nothing stored tells an old image from a new one, nor a window set by hand from
the import's. So what is corrected for new images also changes some old ones.

## The three answers

In each of them the window counts over the stored values, a window in the wrong order is read in the right one, and new imports get one in the right order. The OpenPMS API draws the same pictures by the same rule.

| | New images | Old ones that nobody inverted | Old ones inverted by hand | Invert | Cost |
|---|---|---|---|---|---|
| **A.** Turned after the window, except with a saved inversion | right | become right | stay right | does nothing on these images | a button without effect |
| **B.** Drawn as today; the import saves an inversion with the image | right | stay negative; those with a window in the wrong order become right | stay right | works | a second save for each import, in the program and in the API; gamma works the wrong way round on them |
| **C.** Always turned after the window | right | become right | become a negative until somebody presses Invert once | works | one press for each of these images |

## Recommendation: C

It is what the standard means, the simplest rule, the same on both sides, and it stores nothing. Its one cost is easy to see and to undo: an image that was inverted by hand shows as a negative, and Invert puts it right.
The update could list these images first (a MONOCHROME1 file with a saved inversion), so that they are looked at once. A keeps them right without a press, and takes away Invert for all of these images for good. B changes
the least, and leaves the fault in every old image.

With any answer: tests for new images, for old ones with and without a saved inversion, and that no X-ray of the program's own changes; pictures before and after; a line in the release notes that says which images look different.
