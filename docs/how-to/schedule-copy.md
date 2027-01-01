# The schedule while the server does not answer

When the OpenPMS API does not answer, the schedule cannot be shown. Each computer therefore keeps a copy of today and the next open day, with phone numbers and medical alerts, for reading only.

![Schedule Copy](../screenshots/howto-schedule-copy.png)

## Open the copy

- **Open PMS is running:** where the schedule should be, click **Show the Copy of** with its time.
- **You just started Open PMS:** the message that the server does not answer has the button **Show the Copy of** beside **Retry**.
- **You were logged off:** the button is in the log-on window.

After the start and after a log-off you see the copy only in your own Windows session, and only if your Windows account is linked to your user. See [Link users to their Windows accounts](link-users-to-windows-accounts.md).

No button means that this computer has no copy for you. Try the computer that you used last.

## Work with it

1. Look at the line at the top: it says how old the copy is. What was changed since is not in it.
2. Choose the day, and the order: by operatory or by time. **Print** prints the day that you see.
3. Write down on paper what you change, and whom you called.
4. When the line says "The schedule is back", click **Show the Schedule** and enter what you wrote down.

**Medical:** "Not entered" means that nobody asked yet, not that there is nothing. Where the list says nothing about allergies, ask the patient.

Opening and printing the copy is in the Audit Trail as soon as the server answers again.

## Settings

**Setup** > **Preferences** > **Appointment - General**, **Copy of the Schedule**: on or off, how often it is made, how many working days, and **Don't keep a copy on this computer for my Windows account** where several people share one Windows account.

More: [what is kept and how it is protected](../specs/schedule-copy.md).
