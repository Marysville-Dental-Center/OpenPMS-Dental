# Chart an exam by voice

Call the exam out: missing teeth, existing work, and what you want to watch. Each thing you say becomes a line in the Chart's **Dictation** tab and a
half-strength mark on its tooth. Somebody checks the lines and adds them to the chart. Until then nothing is saved. The words are read by the
practice's own transcription computer.

It needs dictation turned on for the practice ([Set up dictation](set-up-dictation.md)) and the **Dictate** permission.

## Call it out

1. Select the patient, open the **Chart**, and choose the tab **Dictation**, after Missing/Primary.
2. Press **Voice Charting** and speak: "missing one, sixteen, seventeen and thirty-two", "MO amalgam on three", "root canal and crown on thirty". The
   tab shows in large what it read last, and under it the words it heard.

   ![The Dictation tab listening, its lines in the list and at half strength on the tooth chart](../screenshots/howto-chart-exam-listening.png)

3. Press **Stop Voice Charting**, or say "stop".

With a worn microphone, press your **Observations** button: the selected patient's Chart opens on this tab and listens. Press it again to
stop. **Undo** and **Back** take back the last phrase, and **Pause** pauses.

**To record the whole exam instead,** press **Dictate**, choose **Exam**, speak, and press **Stop and Send**. When the text is there, check it and press **Add to
List**. A dictation you leave for later waits in **Dictations** on the main toolbar.

## Check it and add it to the chart

A yellow line is not sure of something, says what under it, and is not ticked. Only ticked lines are added.

![Lines to check: an implant on a tooth not marked missing, and a bridge without its pontics](../screenshots/howto-chart-exam-check.png)

1. Select a line; its tooth is selected on the chart. A click on a tooth selects its line.
2. Correct it with **Tooth**, **Surfaces** or **Code**, tick **Done here** for work of your own practice, or press **Remove Line**. A line may offer more:
   - **Also mark #19 missing**, for an implant or a pontic on a tooth that is not marked missing.
   - **PFM**, **Ceramic** and **Metal**, for a bridge whose material was not said.
   - **Remember for "Veneer"**, after you picked a code for a kind of work that had none: the practice uses it from then on. It needs the Setup
     permission.
3. Tick what is right, see who it was **Dictated by**, and press **Add to Chart**.

A line that could not be saved stays, with the reason; the others are added. Findings are also added at the end of today's group note. When there is no such note to
write in, or it is signed, the program shows the lines for you to copy.

**Another patient:** when you select one while lines wait, the program asks whether to add them, throw them away, or stay. Lines are kept in this computer's
memory only. When the program logs you off, they are gone, and it tells you what they were when you log on again.

## What you can say

Use the practice's own tooth numbers. Pause for a moment between one thing and the next.

| Say | It becomes |
|---|---|
| "missing one and sixteen", "nineteen is missing", "missing all lower teeth" | Missing teeth |
| "existing crown on fourteen", "fourteen has a crown", "root canal and crown on thirty" | Existing work, done elsewhere |
| "crown on fourteen, done here" | Existing work of your practice |
| "MO amalgam on three", "composite on eight, mesial" | A filling with its surfaces |
| "PFM bridge three to five, pontic on four" | The crowns and the pontic, with the codes of that material. Say the material and which teeth are pontics |
| "implant at nineteen", "upper denture", "night guard" | Existing work of a tooth, an arch, or the mouth |
| "watch nineteen occlusal", "caries on three mesial", "fracture on eight" | A finding: a condition on the chart when the practice has a code for it, and a line in the visit's note |
| "no, seventeen"; "sorry, DO" | Corrects the tooth or the surfaces said last |
| "undo", "scratch that" | Takes back the last phrase |
| "stop" | Ends it |

The measurements of a root canal are read too: "tooth thirty, MB twenty-one and a half, reference MB cusp, size twenty-five" becomes a line for the visit's note.

Treatment is not charted here: "three MO caries, plan composite" stays in the list as you said it. [Dictate treatment](dictate-treatment.md) with **Dictate** > **Treatment**.

## If something is wrong

| You see | Do |
|---|---|
| **Go on: Waiting for the rest** | You stopped in the middle ("existing crown on"). Say the rest |
| A line **Not read**, with your words | Enter it by hand if it belongs on the chart. The line above it may be yellow: what was not understood could have changed it |
| No code for a kind of work | Pick it with **Code**, or have it set once in [Setup > Chart > Dictation, Words](set-up-dictation.md#7-check-the-words-for-kinds-of-work) |
| **On the chart already: correct it there** | You corrected, or took back, a line that was added before. The chart was not changed: correct it in Progress Notes or on the tooth chart |
| Already on the chart | The same work is on that tooth. Tick it only if it is there twice |
| **Slow** | The text comes later than you speak; nothing is lost |
| The transcription computer is off, or busy with another program | The last words were not entered. The lines stay; start again later, or enter the rest by hand |
| It paused itself | Nothing was said for some minutes. Press **Resume** |

Reference: [the design](../specs/scribe-structured-entry.md), section 4, and [every form that is read](../port-notes/SCRIBE-2.md#the-grammar-as-built).
