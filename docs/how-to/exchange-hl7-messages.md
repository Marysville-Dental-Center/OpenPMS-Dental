# Exchange HL7 messages with another program

An HL7 definition lets Open PMS and another program (a medical records system, a hospital, a laboratory) tell each other about patients,
appointments and charges. The OpenPMS API's server exchanges the messages, so no computer of the practice has to stay on for it, and no
separate HL7 service is installed.

This needs an OpenPMS API server whose version exchanges HL7 messages. With an older one, turning on a definition is refused, with that reason.

![HL7 Def Edit with a definition over TCP/IP: the ports, the addresses that may connect, and whether the connection runs](../screenshots/howto-hl7-definition.png)

## Turn on a definition

You need the Setup permission.

1. **Setup** > **Advanced Setup** > **HL7**. Select the definition made for the other program and click **Copy**, then double-click the copy.
2. Check **Enabled** and choose how the messages travel in **ModeTx**:
   - **File:** the two folders where the programs leave messages for each other. Both must be on a share that the OpenPMS API's server can
     reach, for example `\\server\share\folder`. A folder on a computer's own disk is refused.
   - **TcpIp:** the port on which the server listens, the address and port of the other program, and in **Allowed Addresses** the
     addresses of the computers that may connect. Nobody else can, and with none named the other program cannot send messages here.
   - **Sftp**, for a laboratory: its server, folder, user name and password.
3. Click **Save**. The server tries the connection at once and the window says when it does not work yet. The definition is saved all the
   same, because the other program may be off at the moment.

Open the definition again at any time: **Connection** says whether it runs, when it last had contact, and what is wrong.

## When a message fails

An alert says that a message could not be taken, or could not be sent, and why. It opens **HL7 Messages** at that message.

![HL7 Message Edit with a message that could not be taken, the reason in its note, and Process Again](../screenshots/howto-hl7-message.png)

1. Double-click the message. Its **Note** gives the reason.
2. Put right what the reason names, here or in the other program.
3. Click **Process Again**, or **Send Again** for a message that could not be sent. The window then shows how it went.

All messages are in **Setup** > **Advanced Setup** > **HL7** > **History**.

## When a charge is not sent

**Finish and Send** in Edit Appointment saves the appointment first and then sends the charge. If the charge is not sent, the appointment
stays saved, Open PMS stays open and a message says why. Open the appointment again and click the button again: the procedures are not
sent twice. A treatment plan that was saved but not sent goes the same way: select the saved plan and click **Save TP**.

Reference: [the design](../specs/api-hl7.md).
