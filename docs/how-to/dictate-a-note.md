# Dictate a note

Speak a chart note instead of typing it. The text is shown to you first; nothing goes into the note before you add it, and nothing is saved
before you save the note.

Dictation has to be turned on for the practice ([Set up dictation](set-up-dictation.md)), and your user needs the **Dictate** permission.
Until then none of what follows is shown.

## Dictate

1. Open the visit's group note and press **Dictate**, beside Auto Note. (In the Chart's Progress Notes: right-click in the note you are
   typing and choose **Dictate**. In a locked note: **Append**, then Dictate.)

   ![The Group Note window's Dictate button beside Auto Note](../screenshots/howto-dictate-group-note.png)

   From **Edit Procedure**, press **Dictate** beside the procedure's note: the visit's group note opens over the window and records. If the visit has no
   group note yet, one is started for it; cancel it, and nothing of it stays. Save or cancel the note, and you are back in Edit Procedure with
   your changes as you left them. Dictate says why when it cannot: the procedure is not saved yet, or the visit has two group notes.

   ![Edit Procedure's Dictate button beside the procedure's note](../screenshots/howto-dictate-edit-procedure.png)

2. The **Dictation** window opens beside the note and records. Check the patient's name and who is **Speaking**, and that the blue bar moves
   when you talk.

   ![The Dictation window while it records: the patient, the note, who speaks, the time and the level](../screenshots/howto-dictate-recording.png)

3. Speak. **Pause** for an interruption. Then press **Stop and Send** (or Enter, or Dictate again, which says **Stop** meanwhile). If you chose
   to hold Dictate in **Setup > Chart > Dictation**, keep it down while you speak and let go to send (from Edit Procedure, press it once to start and once
   more, in the note, to stop). The shortcut key set there works like Dictate.
4. A few seconds later the text is there. Read it, correct it, and press **Add to Note**: it goes in where the cursor is.

   ![The Dictation window with the text to check](../screenshots/howto-dictate-ready.png)

5. Save the note as always. That finishes the dictation: its recording and its text outside the note are deleted.

## A summary, or an auto note filled in

When the practice has drafts on ([Set up dictation](set-up-dictation.md#6-turn-on-drafts)), the window has a list, **Show**, over the text:

- **As Dictated**: what you said.
- **Summary**: the dictation written as a short chart note.
- **Filled Template**: one of the practice's auto notes, its prompts filled from what you said. **Choose Template** picks the auto note
  (double-click it); it is offered again the next time.

A draft is made when you choose it, and takes up to two minutes. If you chose Summary or Filled Template as **Show first**, it is made for every dictation, and its text sent,
as soon as the text is ready. Meanwhile, and when it cannot be made, the text as dictated is
below, and **Add as Dictated** adds it.

![The Dictation window with a summary: one sentence marked, the list of what to check, and the dictation below](../screenshots/howto-dictate-summary.png)

1. **Read it.** A draft can be wrong. What was not found in your dictation is marked and listed under **To check**; so are questions.
2. Click a sentence, or a line of the list: the words it rests on are marked in the dictation below. A click in the text also plays them ([below](#play-start-over-throw-away)).
3. Correct it by typing. A place you changed is no longer marked. Your changes stay when you look at another text in **Show**.
4. Press **Add to Note**. With marks left it asks once.

![A filled auto note: what was said is in its blanks, and a blank nobody spoke about is still there](../screenshots/howto-dictate-template.png)

In a filled template, a blank you did not speak about stays in the note, to be filled with **Edit Auto Note** as always. **Completed Procedures** is
filled by Open PMS. An answer that is not one of the prompt's own responses is not used; the list says so.

**[patient]** in a draft stands for the patient's name or number, taken out before the text left the practice; **[birth date]**, **[phone]**, **[email]**, **[address]** and **[number]** say what it was.
Write it in, or take it out.

What you see first is your choice: **Setup** > **Chart** > **Dictation**, **This Computer**, **Show first**. With Summary or Filled Template, each dictation's text is then sent to the language
model provider by itself.

## Play, start over, throw away

**Play** plays the recording, for the person who made it. To hear one place again, click in the text: the recording plays from that passage, and the passage you hear is underlined. In a summary or a
filled template, a click plays from where those words were said. **Stop** stops it. (It needs a current OpenPMS API; with an older one a click only places the cursor.)

![The Dictation window playing from the passage clicked, which is underlined](../screenshots/howto-dictate-play.png)

**Dictate Again** starts over. **Throw Away** deletes the dictation; it asks first.
Ctrl+Z in the note takes an added text out again. Adding text to a signed note clears the signature, as typing does.

A recording is at most 30 minutes long: the window says when 5 are left, then stops and sends it.

## When the text takes longer

Close the window and go on working. The dictation waits for you in **Dictations** on the main toolbar, with the number waiting:

![The Dictations window with the dictations waiting to be reviewed](../screenshots/howto-dictate-dictations.png)

- **Open** opens the patient's Chart and the note, with the text to check beside it.
- **Copy Text** is for a note that can no longer be opened: paste the text where it belongs, then **Throw Away**.
- **Retry** sends again what could not be sent or transcribed.
- **Show** lists another provider's dictations, if the practice lets you review them.

A dictation nobody reviews is deleted after the days the practice chose; its row says so 2 days before.

## If something is wrong

| The window says | Do |
|---|---|
| No sound from the microphone | Turn the microphone on, or choose it in **Setup > Chart > Dictation** |
| The transcription computer is off, or busy with another program | Nothing: go on dictating. The recording is kept and transcribed later |
| The recording could not be sent; it is kept on this computer | **Retry** once the OpenPMS API answers, or later from **Dictations** on the same computer |
| The microphone was disconnected | **Send** what you said until then, or **Throw Away** |
| This text is not in the note yet | You pressed Save before **Add to Note**. Add it, or close the Dictation window to leave it in Dictations |
| Your changes to the text are not in the note. Close without them? | **Add to Note** keeps them. **Close Without the Changes** leaves the dictation in Dictations as it was transcribed |
| Your changes are only in this window | The dictation was added or thrown away on another computer. **Copy Text** if you need your changes |
| A note in the Chart's Progress Notes has changes that are not saved | Save that note there (Ctrl+Enter), or drop its changes (Esc). Then press **Add to Note**, or your button, again |
| This computer has not finished saving the recording | **Retry** in a moment: the recording is there |
| No usable draft came back, or the language model provider is not answering | **Try Again**, or **Add as Dictated** |
| This was dictated before drafts were turned on | Your OpenPMS API is an older one: a template cannot be filled from it. **Dictate Again**, or use the text or a summary |
| The screen changed meanwhile | The note closed as you pressed the button. Press it again |

If the program or the computer stops while you record, the recording is offered to you the next time you sign in on that computer.

Open PMS does not log you off while you speak. A paused recording, or one that hears nothing, does not keep you signed in: if the automatic log off
ends it, you hear the falling tone, and the recording is offered to you when you sign in again on that computer.

## With a worn microphone and buttons

Connect your microphone and your buttons to the computer of the room you are in, and select the patient. Press the **Note** button: today's
group note opens and records, with a rising tone (with Edit Procedure in front, the group note of that procedure's visit). Press it again to stop and send, with a falling tone. **Pause** pauses and goes on.

Two low tones mean nothing started; the Dictation window says why, for example that there is no group note for today yet, or that another
window has to be finished first.

Reference: [scribe-1-dictation.md](../specs/scribe-1-dictation.md); drafts: [scribe-structured-entry.md](../specs/scribe-structured-entry.md), section 5.
