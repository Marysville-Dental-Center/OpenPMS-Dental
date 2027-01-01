# Link users to their Windows accounts

Staff [sign in](sign-in.md) to Open PMS with their Windows account. Each user is linked to one account; without a link nobody gets in. This window shows all of them at once.

You need **Security Admin**, and the domain's path in Setup > Users and Security > Security > Global Security Settings.

![Windows Accounts](../screenshots/howto-windows-accounts.png)

## Link everybody

1. In Setup > Users and Security > **Security**, click **Windows Accounts** in the menu.
2. Select the users for whom **To Look At** says "Same name in Windows". Check that it is the right person. Click **Link to Same Name**.
3. For everybody else, select the user, click **Choose Account** and pick the account.
4. Leave users who are no person who signs in without an account.

Each click saves at once and leaves a line in the Audit Trail.

## Look at what is yellow

- **Switched off, locked, or not found in Windows:** the person cannot sign in with it. Whoever looks after the practice's Windows accounts can help, or choose another account.
- **Also linked to**, with a name: whoever uses this account can choose between the users when the program starts. Give each person their own.
- **This user is hidden, but still linked:** click **Remove Link**.

## Show that it works

Start Open PMS on a computer where you are signed in to Windows with your own account. It opens without asking, and **Last Signed In with It** shows the time. Let two administrators try it: with one alone, nobody else can let people in.
"Never yet" is no fault for the others: on a computer where everybody shares one Windows account, nobody can sign in that way.

**A new user:** **Edit User** says when a user is saved without an account. Click **...** beside **Domain User** there to link one, or do it in this window.

**The last administrator:** once people sign in with Windows accounts only, Open PMS asks before the only administrator with a Windows account loses it, is hidden or is no longer an administrator, and before the user group of the last ones loses **Security Admin**. Link another one first.

**The domain's path** in Global Security Settings can then not be emptied, and a path where no domain answers is not saved. If the practice moves to another domain, save its path, stay signed in, and link an administrator again before you log off.

**Badges:** a badge works only for a user who is linked here, and only while their Windows account is active.

More: [what the window shows and why](../specs/windows-accounts-window.md).
