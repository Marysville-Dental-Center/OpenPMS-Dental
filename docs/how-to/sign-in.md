# Sign in

You sign in to Open PMS with your Windows account: the name and password that you use for Windows. There is no separate password for Open PMS.

## On your own Windows session

Start Open PMS. It opens without asking.

## On a computer that several people share

1. In the log-on window, pick your name. Or tick **Type my Windows account** and type it.
2. Under **Windows password**, type the password that you use to sign in to Windows. Your old Open PMS password doesn't work any more.
3. Press Enter.

![The log-on window: the list of names, Windows password, the badge, and Type my Windows account](../screenshots/howto-sign-in.png)

**With a badge:** swipe it in the log-on window. It works as long as your Windows account is active.

**The next person at a shared computer** chooses **Log Off** first and then signs in. Until then everything that is entered stands under the name of the one before.

**To sign off:** **Log Off** in the menu. Lock Windows (Windows key + L) when you leave a computer that runs under your own account, since Open PMS stays open there.

## Sign something as another person

**Change User** in a signature box, the ortho chart or a task asks for the Windows password in the same way. Whoever is signed in to the program stays signed in.

## When it doesn't work

| The window says | What to do |
|---|---|
| The name or the password is wrong, or the account is linked to no user | Type your Windows password again, not your old Open PMS password. If it goes on, ask an administrator of Open PMS whether your account is linked |
| **This user has no Windows account in Open PMS, or is locked after failed log in attempts.** | Wait five minutes and try once more. If it says the same, an administrator of Open PMS links your account ([how](link-users-to-windows-accounts.md)) |
| **The whole number of this badge has not been entered yet.** | Sign in with your Windows password. An administrator enters the badge once: in Edit User, click in the **Badge ID** box and swipe the card |
| The password has expired or must be changed | Change it in Windows first: Ctrl+Alt+Del, **Change a password** |
| The account is switched off, has expired, or is locked in Windows | Ask whoever looks after the practice's Windows accounts. Open PMS can't unlock it |
| **Account has been locked due to failed log in attempts.** | You are locked in Open PMS, after five wrong tries within five minutes. Wait five minutes, or ask an administrator to unlock you in **Setup** > **Users and Security** > **Security** |
| Open PMS starts by itself for you, and then says why you can't go on, for example **Your user is locked until about** a time | Wait and click **Retry**. Somebody else who needs this computer clicks **Log On as Somebody Else** |
| Windows' server does not answer | Nobody can sign in until it does. Whoever is signed in goes on working, so don't log off. [What works meanwhile](when-the-server-is-away.md) |

You forgot your password? Whoever looks after the Windows accounts gives you a new one. An administrator of Open PMS can't.

## When somebody leaves the practice

1. Switch off their Windows account. That ends their password and their badge.
2. Hide their user in **Setup** > **Users and Security** > **Security**. That ends a session that is still open.

More: [link users to their Windows accounts](link-users-to-windows-accounts.md).
