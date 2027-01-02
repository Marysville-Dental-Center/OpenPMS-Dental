# Images shared with the patient, and before and after

Status (2027-01-01): design; being built in the order of section 9. Not in a release yet. Owner decisions:
[owner-questions.md](../decisions/owner-questions.md#images-shared-with-the-patient-and-before-and-after-2027-01-01).

## 1. Goal

A provider shows the patient an X-ray, a photo, a whole mount or a **before and after** in the patient portal. A before and after is two pictures of the same teeth under one slider.

**Staff take pictures as they always do. The rest is done for them:** the OpenPMS API finds the two pictures that belong together, lines them up and chooses what they both show. What is left to a person is one decision: does
the patient see it. That is one button, and the patient's name stands on it.

The program draws, asks and shows. Finding, lining up, drawing the patient's picture and deciding who may see it are the OpenPMS API's, so that every client shows the same.

## 2. What the patient gets, and what stays as it is

- **Nothing is shared without the button.** What the API made by itself is seen by staff only.
- **The two images are never changed.** A before and after is two image numbers and where its frame lies on each.
- **Only moved, turned, zoomed and mirrored,** never bent. No colours, no brightness, nothing on the teeth: a photo is shown as the camera took it, an X-ray through its own window.
- The patient gets a picture that the API drew and kept. An image changed afterwards stays as it was for the patient until somebody shares it again; the window says so, and its button is there again.
- Drawings on an image, and what an image analysis found, are never in it. The Share window says so where an image has some.

## 3. Who may

| What | Permission |
|---|---|
| Share, change the words, share again | **Share Images With Patients** (`ImageShare`, 10208; [openpms-api-permissions.md](openpms-api-permissions.md)). Nobody has it after the update; the administrator gives it to the providers' user group |
| Stop sharing | `ImageShare` or `ImageEdit`, whatever the date limit: who sees a mistake can end it |
| Make or change a before and after | `ImageCreate` or `ImageShare` |
| Delete one | `ImageShare`, `ImageEdit` within its date limit (the day it was made), or with `ImageCreate` whoever made it |

All of it also needs the Imaging module's permission. The API checks each again. Who lacks one is told which, as everywhere ([ui-organization.md](ui-organization.md), U8).

## 4. Where it is ([ui-organization.md](ui-organization.md))

| Part | Place | Rule |
|---|---|---|
| **Before and After**, **Share with Patient...** | Imaging module's toolbar, after Paste; the same two at the end of the menu of the list, and of the picture | U3, U7 |
| The finished before and afters | In the list of images under a heading of their own, **Before and After**, above the categories. It is no image category | U3 |
| **Shared**, **Seen** | Behind an image's text in the list; below the picture since when, by whom and how often it was opened | on the record |
| **Before and after, ready**: the finished slider itself, the teeth, both days, the views, **Share all 3 with <name>**, **Tell the patient by e-mail**, **Look Closer**, **Put Away** | At the top of the Imaging module, above the list and the images, only while there is one. Under it in one line what the API isn't sure of: **To look at**, with the reason and **Look**. No sound, no count, no task | U4, U12 |
| **Before and After** of a completed procedure | The row's right-click menu in the Chart's progress notes. Disabled with the reason when a picture is missing | U5, its one shortcut |
| "Before and after ready: 2" | One line in the appointment's bubble. Nothing on the appointment, no menu entry, no count on the toolbar | U4 |
| **The earlier picture over the live one** | The camera session | section 7 |
| The permission | Security window, last of the Imaging module's | |

**An exception to U8:** as long as the OpenPMS API doesn't list the feature `ImageShares` (resource `/imageshares`), these places are not there at all. It is decided once, from what the API lists when somebody signs in, and nothing
comes or goes while staff work. It ends when every client of the API that staff use has the feature.

**In a mount** one picture can be selected, not two. With one selected, **Before and After** asks for the other with the window in which an image is picked.

## 5. The window Before and After

An ordinary window. **It opens finished:** the slider as the patient will see it, and at its right

- the title, in plain words from the teeth ("Your upper front tooth"), never a procedure's name or code;
- who will see it, by name, and what stands in the way ("No e-mail address in the chart: nobody can sign in yet");
- **Tell the patient by e-mail**, ticked; without a way to tell them, the reason instead;
- **Share with <name>**. Afterwards it says since when it is shared, and **Stop Sharing** takes the button's place. Who may make but not share has **Save** there;
- **Put Away**, for one that the API made and nobody wants;
- **Adjust**, closed at first.

**Several views of the same two days** (front, left, right) are in one window. All of them stand small beside the button, which shares them at once and says how many: whoever presses it has seen everything that goes out. It can be pressed
only when the pictures of every view are there and none is **to look at**. Such a one is shared by itself, by who looks at it, lined up by hand, or put away. Another title, or two places that did not help, leave it to look at.

**An image that is changed in between.** The frame lies in parts of a picture, so an image that was cropped or turned after the two were lined up is another one. Each side comes with the version of its image at that time (`SourceVersion`), and the program gives both back when it
saves or shares; of one that is kept it also gives its `Version`. When one has changed, the API refuses the whole save (409 `source_changed`) and nothing is shared: both are lined up and fetched again, and staff look again. A picture is kept by
that version, so one that staff see is never older than the version that is given back.

**Cancel, or closing the window, while it is on its way** stops what was not sent yet. Else the window stays until the answer is there, and says that it was shared already; **Stop Sharing** ends it. Who may not share but has Image Edit opens
Share with Patient for what is shared already, and can end it there.

**A question before something goes.** When an image, a mount or anything in it is deleted or moved to another patient, and the patient sees it by itself, in a mount that is shared, or as one side of a before and after, the program says so first.

**When the API isn't sure,** it still shows its best try, with one sentence and **Match Two Points**. Both pictures then lie beside each other: click a tooth in the left and the same in the right, twice. After the fourth click the API
lines them up again. Sharing isn't blocked by it: if it looks right, it is.

The places are kept: **Match Two Points** again adds a third and a fourth.

**Adjust** has the title, both labels, dates on or off, and the words for the patient (500 letters). The mouse and the arrow keys move the left picture, the right one, or the frame over both; the wheel and two buttons zoom, two turn by a tenth of a degree
(held, they go on), one flips. The frame's corners can be dragged, in a shape of 4:3, 1:1, 3:4, 16:9 or any. **Undo** takes back a step, **Reset** goes back to what the API proposed, **Swap** makes the other picture the before. Helping lines
lie over both while something is moved; they can also lie beside each other. A line says when an edge of the frame stays black.

### The slider

A control of its own, drawn from two pictures and where the frame lies on each; so it can show what is being moved before the API has drawn it.

- **The line follows** a drag that begins anywhere on the picture, and a click. The before is at the left of it.
- **Keyboard:** Left and Right 1 percent, with Ctrl 10, Page Up and Page Down 10, Home only the after, End only the before.
- **Labels and dates stand above the picture**, outside it, so that the line never covers them.
- For a screen reader it is a slider: its value is the percentage, its name says what lies at each side.
- It keeps the frame's shape in any size, and its line, knob and text grow with the screen's scale.

### Where the frame lies

As the specification has it (`ImageComparisonFrame`): `X`, `Y` the frame's middle and `Width` its width, in parts of the whole picture; `Degrees` clockwise; `IsFlipped`. A place in the frame is `(u, v)`, from its middle, in parts of its
width. On a picture of `w` by `h` pixels it shows what is there at

1. `a = -u` when flipped, else `u`; `b = v`.
2. `x = X w + Width w (a cos - b sin)`, `y = Y h + Width w (a sin + b cos)`.

Everything else follows from it: drawing (the inverse), dragging, zoom and turn about the frame's middle, the part that stays black (the frame's area that lies outside the picture), and the points that a person marks.

## 6. The window Share with Patient

An ordinary window, for one or more images, mounts and before and afters: the patient (name, age, number), who will see it by name, each item as the API draws it for the patient, a field for words, **Tell the patient by e-mail**, **Share with
<name>**, **Cancel**. A click on a small picture shows it large. An item that can't be shared (a PDF, a video) is not in it; the button says so before.

Every save sends what the picture looked like (`SourceVersion`), so nobody shares something else than they saw: when the image changed meanwhile the new picture is shown, and the person presses again.

**Before an image is deleted or moved to another patient,** the question says that it is shared. The API ends the sharing with it.

## 7. The camera

What staff do best is a second photo from the same place. The camera session draws its live picture itself, so the earlier photo of the same view can lie over it.

- **It comes by itself** wherever the API knows an earlier photo of the view that is next (`Views` of the part `Capture`): at 35 percent, mirrored like the live picture in a mirror shot. In the panel at the right, under the
  mount, a box with its date takes it away and brings it back (or the key E), and a slider makes it fainter or stronger. Both are there only while there is such a photo.
- **It is taken by itself when the two meet.** The numbers are one table for every client of the API, and change here and in all of them together:

  | | |
  |---|---|
  | Compared | the earlier photo and the live picture as they show on the screen (mirrored where they are), 128 points wide, gray, softened once, by the direction of their edges and not their brightness; the next look begins 0.16 second after the last is done |
  | They meet when | the likeness is above 0.45, they are less than 2 percent of the width aside, less than 2 degrees turned, and the size is within 4 percent; and the hand is still: the live picture differs from the look before by less than 3 percent in brightness, on average |
  | How long | three such looks in a row; one that fails begins the count anew. Once for each view |
  | Until then | one sentence, for what is furthest off, each measured by its own limit ("A little closer", "Nearly: move a little", "Nearly: turn a little"); "Bring the teeth onto the faint picture" below a likeness of 0.3, or when everything is within its limit and the likeness is not. Then "Hold still...", and from the first good look a green edge |
  | Afterwards | the photo shows for 4 seconds with **Again** and **Next**; it is filed by Next, when the 4 seconds are over, and when the camera is left or anything else is done meanwhile. **Again** throws it away, without any right and without a trace, as nothing was filed yet, and nothing is taken by itself for 2 seconds. Until it is filed it lies on the computer with the photos that wait, so that it is filed when the program stops in between. A filed photo is deleted only with the Image Delete permission, as always. A view that is taken again after that shows the new photo in the mount; the one before is kept beside it, unmounted (in a session without a mount it just stays in the chart), and a line says so at once |

  The button, Space and the camera's own button always work. While the photo shows, a press takes no second one: in the first second it was meant for this photo, later it says Next, as the Right key does. Ctrl+Z is Again there, and T chooses the
  teeth of the photo that shows, which waits for them. Hidden or made fainter, the earlier photo is compared all the same. As teeth are alike, the program also tries the places beside before it says that the two meet. What counts for the before and
  after is the API's lining up afterwards.
- **The camera never waits for the server.** A photo that is taken, by a press or by itself, lies on the computer first and then goes into the chart behind the screen, in the order in which the photos were taken; the next view is next at once. One that
  could not be saved is kept with the unsaved photos, and a notice names its view and stays until it can have been read; its place is empty again. **End** releases the camera at once and closes the session when the last photo is in the chart, which it says;
  pressed again it closes now. Another patient, or leaving the module, never waits. What is still on its way then is saved all the same, and a failure is told by the module.
- **Never in the photo.** It is painted over the live picture, not into it; neither a photo nor a frozen picture ever holds it.
- **Same views as last time**, at the top of the Camera button's list when there are any: the session then goes through the views in the order in which they were taken last time. What a plain click on **Camera** opens stays
  [what Setup says](imaging-camera-button.md).
- The new photo is filed with the earlier one's number (`ViewOfDocNum`), so the API needn't guess. A photo that is kept on the computer first keeps the number too.
- The photo mount **Before and after photos** keeps its name: its two photos are such a pair by themselves.
- Only for cameras whose live picture the program draws (intraoral cameras and webcams); not for TWAIN, scanners and X-ray sensors.

## 8. The box "(L) Show in Patient Portal" goes

An image category had a box that said patients see its images. Nothing read it, and a whole category is the wrong thing to share: one place decides what a patient sees, image by image.

- The box goes from **Edit Image Category**, "PatientPortal" from the list of categories, and the folder with the globe in the list of images becomes an ordinary folder.
- **A stored `L` stays**: the window writes back the letters that it has no box for (`ImageCategoryLetters`).
- `Documents.GetPatientPortalDocsForPat`, which nothing called, goes.

## 9. Order

| | What | Needs |
|---|---|---|
| A | The permission, the box `L` | nothing |
| B | The slider | nothing |
| C | The two windows, on made-up answers | nothing |
| D | The calls and reads, generated from the specification (`saveImageShares`, the new parts of `getImagesModule`, `getChartModule`, `getAppointmentPeriod`; `Drawn`, `Frame`, `ShareNum` of `getDocumentFile`) | the specification's commit |
| E | Imaging: toolbar, menus, marks, heading, notice | D |
| F | The Chart's row, the appointment's bubble | D |
| G | The camera: the faint picture, then the views | the drawing nothing, the views D |
| H | How-to guide with pictures, release notes | E to G |

## 10. Tests

- The frame: the formula's four numbers on known places, there and back; drag, zoom and turn keep the middle where it should be; the black part of frames inside, half outside and turned.
- The slider: mouse, every key, limits, its shape in any size, the two pictures at the two sides of the line (pixels), the same at 150 percent.
- The windows without a window: what each permission, state and answer shows and sends; no save without the button; the name on the button; an older answer never over a newer one.
- The letter: a category with `L` opened and saved keeps it, in its place.
- The camera: a frozen picture and a photo never hold the earlier one.
- Galleries at 100 and 150 percent, made-up drawings only.
