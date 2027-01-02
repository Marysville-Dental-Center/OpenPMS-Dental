# HL7-WINDOWS: the program's windows, once the OpenPMS API exchanges the HL7 messages

The program's side of steps 2 to 6 of the [design](../specs/api-hl7.md#6-the-programs-side). It acts on the features that the server lists on `/hl7msgs` (`Hl7Calls.IsExchanged`). With a server that lists none, as version 1.0.0, turning on a definition or eClinicalWorks is refused as
before, and no window asks for or sends anything new.

| Window | What is new |
|---|---|
| **HL7 Def Edit** | **Connection**: whether it runs, the last contact, and what is wrong, in the API's words; the same after a save that could not connect, which is saved all the same. **Allowed Addresses** (TCP/IP): who may connect; with none the window asks first. Folders must be on a share. HL7 Server and HL7 Service Name are gone: the API's server exchanges the messages |
| **HL7 Message Edit** | **Process Again** for a message that could not be taken, **Send Again** for one that could not be sent. The window then shows the message as it is now. A note typed before is saved first |
| **HL7 Messages** | Opens on the message of an alert (`OpenHl7Message`, or the resource `/hl7msgs/{n}`) |
| **Edit Appointment**, Finish and Send, Notes PDF | One charge through `sendHl7Charges` after the save. When it is not sent, the appointment stays saved, the window says why, and the program stays open; the button offers it again when the appointment is opened |
| **Chart**, HL7 button; **Treatment Plan**, Save | The same call |
| **eClinicalWorks** (Program Links) | HL7 server, HL7 service name and Default User Group are gone. No user is made from eClinicalWorks' sign-in any more; what is stored of the three stays as it is. The folders of the older messages must be on a share too |

- **Messages about patients and appointments** are written by the API with their saves: `HL7Msgs.IsToBeSent` is false then, and the program builds none.
- **A charge without an answer** is remembered by what it is about (patient, appointment, and the procedures, the notes or the treatment plan), with the session's other unanswered saves, for 23 hours: whatever window is open, and whoever else is sent in
  between. The same goes again word for word, so the other program gets it once. Notes that were changed since go with the earlier try's key: when that try never arrived they are the one message, and when it did the API refuses another content for its key;
  the earlier try is then asked what became of it. Of Notes PDF, and of a treatment plan that was signed or changed since, the new one follows, and staff read that the earlier one was sent too. Finish and Send sends nothing more, and says so. Staff read "may have been sent", never "was not" (`Hl7Calls.GetTextNotSent`).
  The 23 hours count from the first try, as the API forgets a key a day after its first use; then staff are asked before anything goes.
- **Sent before** (`already_sent`, perhaps from another computer) is no failure: staff read the API's words alone. Of an appointment the API answers so only when nothing is left to send, so the program closes
  after Finish and Send. Of the Chart's procedures it answers so as soon as one was sent: none goes, and its words name the ones to leave out.
  When some of an appointment's procedures had gone before, the others are sent without them, and staff read which (`ProcNumsSentBefore`).
- **The program closes after Finish and Send only when the charges have gone.** Before, it closed also when no message could be made. A program that can't make the message itself first asks the API once more whether it exchanges messages by now.
- **A saved treatment plan that didn't go** is sent from where it is: Save TP on a saved plan asks, and sends it. The program doesn't know whether it went before, and the question says so.
- **Allowed addresses** go with a definition over TCP alone. Refused are `0.0.0.0`, `::`, group and broadcast addresses, and of folders `localhost` and a computer's whole disk (`c$`), each with a word.
- **Send Again for a message that was sent** asks first and makes a new message, which the window then shows. It is offered once the specification that the client is made from has `SendAgain` at `retryHL7Msg` (`Hl7Calls.IsRetryOffered` looks at the generated
  request); until then nothing shows it. For a message without a control number, as eClinicalWorks' older ones, the question says that the other program can't tell the two apart.
- **Fixed on the way:** the PDFs were sent with zeros behind them (design, section 8, 51).
- **Stays for now:** the program's own writers and readers, and the separate HL7 program, until the API does all of it (design, 6.2).

Tests: `SetupLists2Tests` (the part `Hl7`), `Hl7WriteGateTests`, `AlertOpenTests`, `ProgramLinkPrefsTests` (OpenPmsApiTests); `Hl7GuardTests` (ODOPTSTests: the windows themselves, with and without the features); `ProgramNamesTests`.

How-to: [Exchange HL7 messages with another program](../how-to/exchange-hl7-messages.md).

**Lines for the release notes**, for the version that comes with a server that exchanges HL7 messages:

- HL7 messages are exchanged by the OpenPMS API's server, with no HL7 service on a computer. HL7 Def Edit shows whether the connection runs and who may connect.
- A message that failed raises an alert that opens it, and can be processed or sent again.
- Folders for HL7 messages must be on a share that the server can reach.
- Corrected: a charge's PDF was sent with zeros behind its end.
- Corrected: after an eClinicalWorks definition, another definition's messages could take its formats.
