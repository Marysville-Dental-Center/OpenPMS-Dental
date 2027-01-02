# Share images and a before and after with the patient

Show a patient an X-ray, a photo or a **before and after** in the practice's patient portal. Open PMS brings no portal page yet: this is for a practice whose website uses the OpenPMS API and shows the pictures there. Take the pictures as always: the server finds the two that belong together, lines them up and cuts them to the same place. What is left to you is
to look, and to press **Share**.

Nothing is shared until somebody presses the button, and the two pictures themselves are never changed.

![A before and after: the two photos under one slider, with the patient's name on the button](../screenshots/howto-before-after.png)

## Before you start

- Your OpenPMS API has the feature. Without it, none of what this page describes is in the program.
- The administrator gives the **Share Images With Patients** permission (**Setup > Users and Security**, under the Imaging module) to those who may share. After an update nobody has it.
- The patient signs in to the practice's portal with the e-mail address in the chart. Without one you can share all the same; the window says that nobody can sign in yet.

## Share a before and after

1. In the appointment's bubble, **Before and after: 1 ready** says that there is one. Open the patient in **Imaging**: it lies at the top, ready.
2. Move the line with the mouse, or with **Left** and **Right**. **Home** and **End** go to the two sides.
3. Press **Share with** and the patient's name. **Tell the patient by e-mail** (or by text) is there when they can be told.

Several views of the same two days go out together: **Share all 3 with**. They stand small beside the button; click one to see it large. When one of them is **To look at**, look at it first.

**Look Closer** opens it in a window of its own, with the words for the patient and everything below. **Put Away** takes it from the top; it is not shared, and stays in the list of images.

One **to look at** was not lined up for sure. Look at it first; if the teeth don't lie on each other, see below.

![What is ready, at the top of Imaging](../screenshots/howto-before-after-ready.png)

Three more ways to it:

- **Imaging**, the list at the left: what was made is under **Before and After**.
- **Chart**: right-click a completed procedure that changes how teeth look, then **Before and After**. Where there is none, the menu says why.
- **Any two images**: in **Imaging** click one, hold **Ctrl** and click the other, then **Before and After**.

## When the teeth don't lie on each other

- **Match Two Points**: click the same two places in both pictures. The server lines them up by these.
- **Adjust**: move, turn, zoom or mirror one picture, or move the frame, with the mouse, the arrow keys or the buttons. **Undo** takes back the last step. The title, the words under the pictures and the dates are here too.

**Only Save** keeps what you did without sharing it.

## Share single images

1. In **Imaging**, select one or more images.
2. Press **Share with Patient**.
3. Write a few words under a picture if you like, and press **Share with** and the patient's name.

PDFs, videos and other files can't be shared. Drawings on an image are not shown to the patient.

![Sharing four images](../screenshots/howto-share-images.png)

## See whether it was opened, and stop sharing

A shared image has a mark in the list of images. Its window says since when it is shared, by whom, and when it was opened. **Stop Sharing** ends it at once.

An image that is changed after it was shared stays as it was for the patient, until you share it again. The window says when that is so.

## Take the same picture again

With the intraoral camera or a webcam the photo from last time lies faintly over the live picture, so that the new one is taken from the same place.

1. In **Imaging**, open the menu of **Camera** and choose **Same views as last time**; or use the photo mount you use otherwise.
2. Bring the teeth onto the faint picture. A line of text says what is still off: *A little closer*, *Nearly: turn a little*.
3. Hold still. The photo is taken by itself when the two meet. The button, **Space** and the camera's own button work at any time.
4. The photo shows for 4 seconds. Do nothing, or press **Next**, to go on; **Again** (or **Ctrl+Z**) throws it away and takes another. **T** chooses its teeth.

**E** takes the faint picture away and brings it back; the slider beside it makes it fainter or stronger. It is never part of the photo.

![The earlier photo over the live picture](../screenshots/howto-camera-earlier-photo.png)

## More

What is made by itself, who may do what, and how it works: [share-images.md](../specs/share-images.md). The camera itself: [Take intraoral photos](take-intraoral-photos.md).
