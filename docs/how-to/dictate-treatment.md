# Dictate treatment

Say what you plan and what you did. Each treatment becomes a line in the Chart's **Dictation** tab that says what it will do: plan it, set a planned procedure
complete, or record existing work. You check the lines; those that pass every check are ticked already, the others wait for you. Nothing is planned, completed or billed before you press
**Add to Chart**.

It needs dictation and drafts turned on for the practice ([Set up dictation](set-up-dictation.md#6-turn-on-drafts)) and the **Dictate** permission. With drafts off, you get the
text of what you said and no lines.

## Dictate it

1. Select the patient, open the **Chart**, and choose the tab **Dictation**.
2. Press **Dictate** and choose **Treatment**.

   ![Dictate's list: Treatment, Treatment Done, Exam, Next Steps, Lab Case and Medical History](../screenshots/howto-dictate-menu.png)

3. Say all of it, with the practice's own tooth numbers: "Plan MO composite on three, priority one. Completed the MO filling on nineteen, two carpules of lidocaine
   with epi, shade A2."
4. Press **Stop and Send**. The lines come into the list by themselves, usually in a minute or two. You can go on working; if you leave the Chart, the dictation waits in
   **Dictations** on the main toolbar, and **Add to List** there brings its lines.

- **From one planned procedure:** select it in Progress Notes, then choose **Treatment Done: #14 ...** in the same list, and say how it went. It is that procedure the words are about.
- **With a worn microphone:** press your **Treatment** button, and press it again to stop and send.

## Check it and add it to the chart

![Treatment lines: planned, set complete with the fee, existing work, and yellow lines with a question](../screenshots/howto-dictate-treatment-lines.png)

| Kind | What Add to Chart does |
|---|---|
| **Set complete** | Sets that planned procedure complete, as the Chart's own Set Complete does. It is charged: the line shows the planned date and the fee |
| **Plan** | Adds the procedure to the treatment plan |
| **Existing**, **Done here** | Records work already in the mouth, done elsewhere or by your own practice. Not billed |
| **For the note** | Adds the line to the visit's group note |
| **Not read** | Nothing: you said it, and no line has it. Enter it by hand, press **Put in the Note**, or take the line away |

1. Read each line beside the words it comes from. A yellow line is not sure of something, says what under it, and is not ticked.
2. Correct it with **Tooth**, **Surfaces** or **Code**. **More** has its kind, priority, prognosis and units.
3. **Which Planned Procedure?** is asked when more than one could be meant. Pick it, or say it was none of them.

   ![Which planned procedure was completed, with each one's fee](../screenshots/howto-dictate-treatment-which.png)

4. Tick what is right, and untick what is not. Beside **Add to Chart** stands how many will be planned and set complete, and the money that charges.
5. Press **Add to Chart**. A line that could not be saved stays, with the reason; the others are added. A line the visit's note could not take comes back too.

**Say that it was done.** A **Set complete** line is ticked for you only when your words say it plainly, with the tooth, the surfaces and the work: "Completed the MO composite on three." With "MO on
three", "the crown will be done" or "completed tooth three" it waits for your tick.

**Dictated on another day:** the lines name that day and wait for your ticks. They are entered with it, and go into that day's note. For today's date instead, choose **More > Date**.

**Completed, but not planned:** the program never bills work that was not planned. It is listed as work **Done here**, not ticked. To bill it, plan it first.

**Another tooth, code or fee:** a planned procedure is completed as it was planned. When something else was done, correct the planned procedure in Edit Procedure first.

## Root canal measurements

Working lengths are read in both ways of speaking. Say the tooth, the canal, the length and the reference point: "Tooth thirty. MB twenty-one and a half, reference MB cusp, size
twenty-five." It becomes a line for the visit's note. When the tooth was not said, the line asks for it.

## If something is wrong

| You see | Do |
|---|---|
| **The words name another tooth: check** (or area, or surfaces) | The line has something you did not say. Correct it with **Tooth**, **Surfaces** or **More > Area**, or tick it if it is right |
| **The words do not say plainly that it was done** | Tick it if it was done |
| **Some of this dictation was added before** | It came back from Dictations. Tick only what is not on the chart yet, and take the rest away |
| **The fee was ... and is now ...** | The planned procedure was changed meanwhile. Tick it if the new fee is right |
| **These lines were dictated by another provider** | A list is of one provider. Add those lines, or throw them away, then press **Add to List** |
| **Check the jaw: + is upper, - is lower** | With Haderup tooth numbers, compare the sign with what was said, then tick the line or correct it with **Tooth** |
| **Not found in the dictation: check** | Nothing you said supports it. Take the line away unless you know it is right |
| **No lines**, with a reason | Open the dictation in **Dictations**: your words are there. **Try Again** asks once more; **Add as Dictated** puts the text into the visit's group note |
| A question of the draft at the end of the list | It holds nothing up. Answer it by correcting a line, or take it away |
| The transcription computer is off | The recording is kept, and is transcribed when the computer is back |

Reference: [the design](../specs/scribe-structured-entry.md#6-treatment-scribe-4) and [the port note](../port-notes/SCRIBE-4b.md).
