# Chart perio by voice

Call the readings out while you probe; they go into the Perio Chart as you speak. The words are read by the practice's own transcription computer, and
no sound is kept.

It needs dictation turned on for the practice ([Set up dictation](set-up-dictation.md)) and the **Dictate** permission. Without them the
microphone button beside the number pad starts this computer's own speech recognition, as before.

## Start

1. Open the patient's **Perio Chart**, press **Add** for today's exam, and press **Start Voice Charting** beside the number pad.

   ![Start Voice Charting beside the number pad](../screenshots/howto-perio-voice-start.png)

2. Read: "three two three", "four three four". Each tooth's three readings go in along the chart's path, and the chart goes on to the next
   tooth. The panel at the lower left shows, in large, the tooth and side the next readings go to, and what was heard last. The readings just
   entered are blue in the chart; in the blue-gray rows (recession, for example) they have a line around them.

   ![The Perio Chart listening: the next tooth and side in large, the last readings blue](../screenshots/howto-perio-voice-listening.png)

3. Press **Stop Voice Charting**, or say "stop". The exam is saved as always, when you close the window or choose another exam,
   and every minute while you chart. **Setup** in the Perio Chart's menu changes how often (**Save readings every**; 0 is off). If another user changed the exam meanwhile,
   your readings are saved as a new exam, which is selected in the list, and you go on charting.

With a worn microphone, press your **Perio** button: the selected patient's Perio Chart opens and listens, with a rising tone. When there is no
exam of today yet, it adds one, as **Add** does: three rising notes instead of two, and the panel says "Today's exam was added." Press the
button again to stop. An exam added by mistake stays until you delete it, as any exam. **Undo**, **Back**, **Next Tooth** and **Pause** work from the buttons too.

You can click, type and use the number pad while it listens. What you say goes on from the cell you clicked.

After you change **Triplets**, **Ging Marg +**, the direction, the advance order or **Show previous exams**, say the tooth and side again: "tooth five facial three two three".
The chart may be at another tooth than the one you read last.

## When it did not catch something

Nothing more is entered until you say where you are. That way no reading lands on the wrong tooth.

![The panel asking for the tooth and side](../screenshots/howto-perio-voice-say-tooth.png)

- Say the tooth and its side, with the readings if you like: "tooth fourteen facial three two three". Or click the cell.
- If it asks **Skipped teeth: 1, 16, 17 and 32. Is that right?**, look at the list and press **They Are Right**, or say "skipped teeth are right".
- Places framed in orange are to be looked at: a number may have been missed, a reading is over 9, or the readings may have been a
  tooth's number ("Tooth 14?"). Correct them, or press **Checked**.

## What you can say

| Say | It does |
|---|---|
| "three two three", "323" | The next three readings. One or two alone are entered too |
| "tooth fourteen facial", "fourteen lingual" | Goes there. Use the practice's own tooth numbers. "Buccal" and "palatal" work too |
| "facial", "lingual" | The other side of the tooth, before you read it |
| "bleeding", "suppuration", "plaque", "calculus" | On the last reading. Said again, takes it off |
| "bleeding mesial", "plaque distal", "bleeding lingual" | On that place of the tooth just read |
| "recession two two one", "gingival margin plus two plus two plus one" | The gingival margin of the tooth just read; "plus" is above the CEJ |
| "MGJ seven six seven" | The mucogingival junction. The chart works out the attached gingiva |
| "furcation two buccal", "mobility one" | Furcation at that place; the tooth's mobility |
| "recession", then readings, then "probing" | Stays in that row until you say "probing" |
| "skip", "missing", "skip tooth five" | Marks the tooth skipped in this exam |
| "undo" | Takes back all of what the last phrase entered |
| "back", "next tooth", "resume path" | The start of this side, or the side before; the next side; the first empty place |
| "repeat" | Says the last readings aloud. It does not listen meanwhile; a tone says when it does again |
| "stop listening", "start listening" | Pauses and goes on. "Stop" ends it |
| "triplets" | One number for all three places, on and off |
| "new perio exam", "copy previous exam" | As the **Add** and **Copy** buttons |

Pause for a moment after each side. If you go faster than the text comes, the panel says **Slow** and how far behind it is; nothing is lost.

No sound tells you that something was not entered, because the microphone would hear it: look at the panel now and then.

## If something is wrong

| The panel says | Do |
|---|---|
| Which exam? The exam selected is from another day | **Add Today's Exam**, or **Chart in This Exam** if you mean it |
| Today's exam could not be added | Press **Add Today's Exam**, or **Add**: the program then says why |
| The transcription computer is off, or busy with another program | **Use This Computer's Speech Recognition**, or type |
| Voice charting stopped: three phrases in a row were not caught | Start again. If it goes on, check the microphone in **Setup > Chart > Dictation** |
| No sound from the microphone | Turn the microphone on, or choose it in **Setup > Chart > Dictation** |
| The microphone was disconnected | Connect it and start again; look at the last readings |
| Not entered: a window was open over the chart | Close that window, then say the tooth, its side and the readings |
| Ging Marg + is ticked | Untick it, then say the tooth, its side and "recession two two one"; or say "plus" before each number |
| Voice charting stopped: Open PMS could not enter what was heard | Look at the last readings and the skipped teeth, correct them by hand, and start again |
| The chart does not show what was heard | Look at the framed places, correct them by hand, and start again |
| Paused: nothing was charted for 5 minutes | **Resume**. The minutes are set for each computer in **Setup > Chart > Dictation**, [This Computer](set-up-dictation.md#4-choose-and-test-this-computers-microphone) |

If you close the window while the last words are still being read, it waits for them, then closes by itself.

Reference: [scribe-structured-entry.md](../specs/scribe-structured-entry.md), section 3.
