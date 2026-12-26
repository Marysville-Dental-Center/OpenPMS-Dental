# Set up dictation

Staff speak a note instead of typing it: Open PMS records it, a computer of the practice turns it into text, and the text is checked before
it goes into the note. This guide is for the administrator: the folder the recordings pass through, turning dictation on, and the
microphones and buttons the providers wear. Everything is in **Setup** > **Chart** > **Dictation**.

## Before you start

- The computer has an OpenPMS API address ([set up the OpenPMS API](set-up-the-openpms-api.md)). Without one the menu item is not shown.
- The practice has a transcription computer: one computer that runs the transcription service and reports to the OpenPMS API.
- **Practice** and **Providers' Devices** need the **Security Admin** permission; without it they can only be looked at. Anyone may set
  **This Computer**.

## 1. Make the dictation folder

Recordings wait in a shared folder until they are transcribed and reviewed, then they are deleted. Make a folder of its own on the
practice's file server, with these rights:

| Who | On the folder | On the files |
|---|---|---|
| Staff who dictate | Make files; **not** list the folder | Read and delete only the files they made |
| The transcription service's account | Everything it needs to read, list and delete | Read and delete every file |
| Everyone else | Nothing | Nothing |

On a Windows server, as an administrator, with your own folder, groups and account in place of the examples:

```powershell
New-Item -ItemType Directory D:\Dictation
icacls D:\Dictation /inheritance:r /grant:r "Administrators:F" "EXAMPLE\Dental Staff:(WD,X,RA,RC,S)" "CREATOR OWNER:(OI)(IO)M" "EXAMPLE\transcription:(OI)(CI)M"
New-SmbShare -Name dictation -Path D:\Dictation -EncryptData $true -ChangeAccess "EXAMPLE\Dental Staff","EXAMPLE\transcription"
```

- `CREATOR OWNER` is what lets each person read and delete the files they made themselves, and nobody else's.
- `-EncryptData` encrypts the recordings on the network.
- Leave the folder out of backups and of any program that copies or indexes shared files: the recordings are patient data and are meant to
  be gone after the review.

## 2. Turn dictation on

![Setup > Chart > Dictation, Practice tab](../screenshots/howto-dictation-practice.png)

1. **Setup** > **Chart** > **Dictation**, tab **Practice**. Select **Dictation folder**, click **Edit...** and type the shared folder, for example
   `\\server.example.com\dictation`.
2. Select **Dictation**, **Edit...**, and turn it on.
3. Click **Save**. Open PMS first makes and deletes a file in the folder from this computer. When it cannot, it says why, and you choose
   whether to save all the same. The line under the list then says whether dictation is on.
4. Give the users who dictate the permission **Dictate** in **Setup** > **Users and Security** > **Security**, under the Chart Module.

**Who may review dictations for a provider** lists the users who, besides the person who dictated, see a provider's dictations and can add
them to the notes: click **Add User...**, choose the user, and check the providers. This list is saved at once.

## 3. Check the transcription computer

![Setup > Chart > Dictation, Transcription Computer tab](../screenshots/howto-dictation-computer.png)

Tab **Transcription Computer** says whether it is ready, busy with another program or off, what it runs on, and how many dictations wait.
A red **Working without the graphics card** means it works, but much slower. When it cannot reach the dictation folder, check the rights of
its account in step 1.

## 4. Choose and test this computer's microphone

![Setup > Chart > Dictation, This Computer tab](../screenshots/howto-dictation-microphone.png)

On each computer staff dictate at:

1. Tab **This Computer**: choose the microphone, click **Test** and speak for 5 seconds. You hear yourself, and the line under the level says
   whether the microphone is good enough: under 16,000 Hz more words are misheard. Nothing is sent, and the recording is deleted.
2. For a key that does the same as **Dictate**, click **Shortcut key** and press it: a letter or digit with Ctrl and Shift, or F13 to F24,
   which a foot pedal can send.
3. **Voice charting pauses itself after ... minutes without a reading**: how long [perio](chart-perio-by-voice.md) and [the exam](chart-an-exam-by-voice.md) by voice go on
   listening when nothing is charted, 1 to 60 minutes; 0 for never.
4. Choose whether you press **Dictate** to start and again to stop, or hold it down while you speak. This is your own choice and follows you
   to every computer; the rest belongs to the computer.
5. **Show first** is what you see when a dictation is ready to check: As Dictated, Summary or Filled Template. It can be chosen once the practice
   has drafts on (step 6), and is your own too. **With Summary or Filled Template, the text of each of your dictations is sent to the language model provider by itself
   as soon as it is ready**; Open PMS asks once. With As Dictated a text is sent only when you choose a summary or a template for it.
6. Click **Save**.

## 5. Add what each provider wears

A provider can wear a microphone and a small remote with buttons. Every computer then knows whose they are, so a dictation has the right
provider whoever is signed in.

![Setup > Chart > Dictation, Providers' Devices tab](../screenshots/howto-dictation-devices.png)

1. Connect the microphone, or its receiver, to this computer. Tab **Providers' Devices**, **Add Microphone...**: choose it, give it a name staff
   recognize, choose the provider, and click **Save**. A provider may have several, for example one in each room.
2. Connect the remote and click **Add Buttons...**. When Open PMS asks, press a button on it.
3. Choose the provider and what the button does. For each other button, click **Press the Button...**, press it, and choose what it does.
   Click **Save**.

![What each button does](../screenshots/howto-dictation-buttons.png)

- **Note** starts and ends a dictation into the visit's note; **Pause** pauses it.
- **Perio** opens the selected patient's Perio Chart and [charts by voice](chart-perio-by-voice.md); the same button ends it. **Undo**, **Back** and
  **Next Tooth** work while it does.
- **Observations** opens the selected patient's Chart on its Dictation tab and [charts the exam by voice](chart-an-exam-by-voice.md); the same button ends it. **Undo**, **Back** and
  **Pause** work while it does.
- **Treatment** opens the selected patient's Chart on its Dictation tab and [records a treatment](dictate-treatment.md); the same button stops and sends it. **Pause** pauses it.
- **"This button also types or acts in the window in front":** Windows gives the key to the program in front as well. Set the remote to send
  F13 to F24 if it can.
- **Model only** beside a device: Windows cannot tell it from another of the same model. Give another provider a different model.
- A provider who is hidden later stays in the list, marked **(hidden)**, until you change or remove the device.

## 6. Turn on drafts

With drafts on, a user can ask for a summary of a dictation, or have an auto note filled from it ([Dictate a note](dictate-a-note.md#a-summary-or-an-auto-note-filled-in)),
have a [dictated treatment](dictate-treatment.md), [next step, lab case or medical history](dictate-next-steps.md) made into lines to check, and have a [claim narrative](write-a-claim-narrative.md), a [referral letter](write-a-referral-letter.md) or the patient's [visit summary](write-a-visit-summary.md) written from the chart.
They are off until you turn them on, because **the text of those dictations, and the chart's notes a document is written from, then leave the practice**:

- The practice's OpenPMS API sends it to its language model provider: a document when a user presses **Write**, a dictated note when a user asks for a summary or a template,
  or by itself as soon as it is ready for a user whose **Show first** (step 4) is one of those. The text of a dictated treatment, next step, lab case or medical history is
  sent by itself as soon as it is ready, since its lines are the draft. The recording is never sent.
- The patient's name, birth date, numbers and address are taken out first. What was said or noted can still identify a patient, so **the practice needs an
  agreement with the provider that covers patient information**.
- The provider's key is kept on the OpenPMS API's server. No computer of the practice talks to the provider itself.

1. **Setup** > **Chart** > **Dictation**, tab **Practice**. Select **Drafts by the language model**, click **Edit...**, read what it says, and turn it on.
2. Click **Save** and answer **Yes**. The line under the list says that drafts are on.

![Edit Setting for drafts, with what leaves the practice](../screenshots/howto-dictation-drafts-setting.png)

Turned off again, nothing more is sent, and the Dictation window is as before. The documents' buttons go with the next sign-in.

## 7. Check the words for kinds of work

When an exam is [called out](chart-an-exam-by-voice.md), "crown" or "MO amalgam" needs one of your procedure codes. The tab **Words** has every kind of work with a code
for each case it depends on: how many surfaces, front or back teeth, upper or lower, primary or permanent. It is filled in for you, from your own Auto Codes, procedure
buttons and code list; you check it once.

![Setup > Chart > Dictation, Words tab](../screenshots/howto-dictation-words.png)

1. Start at the top: red lines have no code, and yellow ones say what to check. **Code from** tells where each code came from.
2. Select a line and click **Edit...** to pick the code from your list and the cases it is for. **Take Code Away** leaves it without one: the program then asks when it is said.

   ![The code for a kind of work](../screenshots/howto-dictation-word.png)

3. **Code for a finding with no treatment planned** is for what is only watched ("watch nineteen"). Pick a condition code of yours, or leave it at none: a finding is then a line in the
   visit's note only.
4. Click **Save**. Until you do, only the codes marked **In use today** are used.

Changing the page needs the **Setup** permission. **Remember** in the Chart adds to the same page.

## 8. Turn on recorded visits

A consultation can be [recorded and made into a note](record-a-visit.md). **Recording laws differ by state, and many need everyone's consent.** The program asks the patient, shows
the announcement to read aloud, asks whether everyone in the room agreed, and deletes the recording where someone did not; the words are your practice's own. Have them
checked by someone who knows your state's law.

It needs drafts (step 6): what is said is written out in the practice, and its text goes to the language model provider as a draft's does, with the patient's name and numbers taken out.

1. **Setup** > **Chart** > **Dictation**, tab **Practice**, under **Recorded visits**: select each of these, click **Edit...** and fill it in.
   - **Consent text**: what the patient reads and agrees to, once. When you change it, every patient is asked again.
   - **Announcement read aloud**: said at the start of each recording, before everyone in the room is asked.
   - **Appointment types recorded**: Record Visit is offered at these alone, for example consultations and new patient exams.
2. The others have values already: how long a recording may be (60 minutes), the line to say after a pause, how long **"Did everyone agree?"** waits (120 seconds; then the
   recording is deleted), and how long the question waits when another patient is opened (60 seconds; then the recording is paused).
3. Select **Record visits**, turn it on, click **Save**, read what it says and answer **Yes**. The lines under the list say what is still missing, if anything.

![Setup > Chart > Dictation, Practice tab with recorded visits](../screenshots/howto-visit-setup.png)

Staff see **Record Visit** after their next sign-in. Each needs the **Dictate** permission, also to see a patient's answer in **Medical**.

Reference: [the design of dictation](../specs/scribe-1-dictation.md), section 8, and [storage, privacy and security](../specs/scribing.md#10-storage-privacy-and-security).
