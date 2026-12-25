// THEMED-MSGBOX (docs/specs/themed-message-box.md, sections 2 to 4; docs/port-notes/THEMED-MSGBOX.md): the program's message box, in its
// theme. Every message box of the program comes here (ODMessageBox, its progress window path, MsgBox and the namespaces' MessageBox classes)
// and answers exactly as Windows' box would: DialogResult or WPF's MessageBoxResult. The owner is the window the call names, else the calling
// thread's active window, as Windows Forms and WPF pass it. The box is modal to the calling thread's windows, as the program's own dialogs
// (the owner, 2026-12-16: every window waits). A thread that is not STA (a worker) shows it on a new STA thread it waits for. Windows' own box
// is kept where the program cannot take the window: a process that is not interactive (a service), or a failure to make the window, logged.
// No state: every call stands alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CodeBase {
	///<summary>Shows the program's themed message box (FormUiMessageBox) and returns Windows' answer.</summary>
	public static class UiMessageBox {
		#region Windows Forms types
		public static DialogResult Show(string? text) {
			return Show(null,text,"",MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(string? text,string? caption) {
			return Show(null,text,caption,MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(string? text,string? caption,MessageBoxButtons messageBoxButtons) {
			return Show(null,text,caption,messageBoxButtons,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(string? text,string? caption,MessageBoxButtons messageBoxButtons,MessageBoxIcon messageBoxIcon) {
			return Show(null,text,caption,messageBoxButtons,messageBoxIcon,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(string? text,string? caption,MessageBoxButtons messageBoxButtons,MessageBoxIcon messageBoxIcon,
			MessageBoxDefaultButton messageBoxDefaultButton)
		{
			return Show(null,text,caption,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton);
		}

		public static DialogResult Show(IWin32Window? owner,string? text) {
			return Show(owner,text,"",MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(IWin32Window? owner,string? text,string? caption) {
			return Show(owner,text,caption,MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(IWin32Window? owner,string? text,string? caption,MessageBoxButtons messageBoxButtons) {
			return Show(owner,text,caption,messageBoxButtons,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
		}

		public static DialogResult Show(IWin32Window? owner,string? text,string? caption,MessageBoxButtons messageBoxButtons,MessageBoxIcon messageBoxIcon) {
			return Show(owner,text,caption,messageBoxButtons,messageBoxIcon,MessageBoxDefaultButton.Button1);
		}

		///<summary>The box with every option of Windows Forms' MessageBox.Show that the program uses. Windows' own box answers instead in a process
		///that is not interactive, and when the window cannot be made.</summary>
		public static DialogResult Show(IWin32Window? owner,string? text,string? caption,MessageBoxButtons messageBoxButtons,MessageBoxIcon messageBoxIcon,
			MessageBoxDefaultButton messageBoxDefaultButton)
		{
			Func<DialogResult> funcWindows=() => owner==null
				? System.Windows.Forms.MessageBox.Show(text,caption,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton)
				: System.Windows.Forms.MessageBox.Show(owner,text,caption,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton);
			return ShowCore(new UiMessageBoxRequest(text,caption,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton),owner,funcWindows);
		}

		///<summary>The box with the buttons' own words (arrayLabels, left to right), for a question whose Yes and No say more than that. Where Windows' own box answers, which has only its
		///own words, they are said under the text.</summary>
		public static DialogResult ShowLabels(IWin32Window? owner,string? text,string? caption,MessageBoxButtons messageBoxButtons,string[] arrayLabels,MessageBoxIcon messageBoxIcon,
			MessageBoxDefaultButton messageBoxDefaultButton)
		{
			UiMessageBoxRequest request=new UiMessageBoxRequest(text,caption,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton,arrayLabels);
			DialogResult[] arrayResults=UiMessageBoxLayout.GetButtonResults(messageBoxButtons);
			string textWindows=text+"\r\n";
			for(int i=0;i<arrayResults.Length;i++) {
				textWindows+="\r\n"+UiMessageBoxLayout.GetButtonText(arrayResults[i]).Replace("&","")+": "+arrayLabels[i];
			}
			return ShowCore(request,owner,() => System.Windows.Forms.MessageBox.Show(owner,textWindows,caption,messageBoxButtons,messageBoxIcon,messageBoxDefaultButton));
		}
		#endregion Windows Forms types

		#region WPF types
		public static System.Windows.MessageBoxResult Show(string? text,string? caption,System.Windows.MessageBoxButton messageBoxButton) {
			return Show(text,caption,messageBoxButton,System.Windows.MessageBoxImage.None,System.Windows.MessageBoxResult.None);
		}

		public static System.Windows.MessageBoxResult Show(string? text,string? caption,System.Windows.MessageBoxButton messageBoxButton,
			System.Windows.MessageBoxImage messageBoxImage)
		{
			return Show(text,caption,messageBoxButton,messageBoxImage,System.Windows.MessageBoxResult.None);
		}

		///<summary>The box with the options of WPF's MessageBox.Show (no owner: the active window, as WPF takes it). Windows' box through WPF
		///answers instead where the Windows Forms overloads use Windows' box.</summary>
		public static System.Windows.MessageBoxResult Show(string? text,string? caption,System.Windows.MessageBoxButton messageBoxButton,
			System.Windows.MessageBoxImage messageBoxImage,System.Windows.MessageBoxResult messageBoxResultDefault)
		{
			Func<DialogResult> funcWindows=() => UiMessageBoxLayout.ToWinForms(
				System.Windows.MessageBox.Show(text??"",caption??"",messageBoxButton,messageBoxImage,messageBoxResultDefault));
			UiMessageBoxRequest request=new UiMessageBoxRequest(text,caption,UiMessageBoxLayout.ToWinForms(messageBoxButton),
				UiMessageBoxLayout.ToWinForms(messageBoxImage),UiMessageBoxLayout.ToDefaultButton(messageBoxButton,messageBoxResultDefault));
			return UiMessageBoxLayout.ToWpf(ShowCore(request,null,funcWindows));
		}
		#endregion WPF types

		#region Core
		///<summary>Shows the request: on this thread when it is STA, else on a new STA thread this one waits for; Windows' box (funcWindows) in a
		///process that is not interactive.</summary>
		private static DialogResult ShowCore(UiMessageBoxRequest request,IWin32Window? owner,Func<DialogResult> funcWindows) {
			if(ODBuild.IsUnitTest) {//as ODMessageBox.ShowHelper; MsgBox calls this class directly, and its box waited for a click nobody makes
				throw new ApplicationException("Message boxes are not allowed for unit tests.");
			}
			if(!Environment.UserInteractive) {
				return funcWindows();//a service: exactly as before
			}
			//The owner's handle is read on the calling thread, as Windows Forms reads it; no owner: this thread's active window.
			IntPtr hwndOwner=owner==null ? GetActiveWindow() : owner.Handle;
			if(hwndOwner!=IntPtr.Zero && !IsWindow(hwndOwner)) {
				hwndOwner=IntPtr.Zero;
			}
			if(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA) {
				return ShowOnThisThread(request,hwndOwner,funcWindows);
			}
			DialogResult dialogResult=DialogResult.None;
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					UiTheme.InitWinForms();//the thread's renderer, as every UI thread sets it (the box has no strip, but the rule is per thread)
					dialogResult=ShowOnThisThread(request,hwndOwner,funcWindows);
				}
				catch(Exception ex) {//carried to the calling thread and rethrown there as it was
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Name="UiMessageBox";
			thread.Start();
			thread.Join();
			exceptionDispatchInfo?.Throw();
			return dialogResult;
		}

		///<summary>Makes the window on this (STA) thread and shows it modally, owned by hwndOwner when there is one (no taskbar button then), on
		///the owner's monitor, else the primary. A failure before the window is shown is logged and Windows' box answers.</summary>
		private static DialogResult ShowOnThisThread(UiMessageBoxRequest request,IntPtr hwndOwner,Func<DialogResult> funcWindows) {
			FormUiMessageBox? formUiMessageBox=null;
			try {
				formUiMessageBox=new FormUiMessageBox(request);
				formUiMessageBox.ShowInTaskbar=hwndOwner==IntPtr.Zero;
				Screen screen=hwndOwner==IntPtr.Zero ? Screen.PrimaryScreen! : Screen.FromHandle(hwndOwner);
				formUiMessageBox.Location=screen.WorkingArea.Location;//so the window is made on that monitor, at its dpi; centred at Load
				if(hwndOwner==IntPtr.Zero) {
					return formUiMessageBox.ShowDialog();
				}
				return formUiMessageBox.ShowDialog(new OwnerWindow(hwndOwner));
			}
			catch(Exception ex) when(ex is Win32Exception || ex is InvalidOperationException || ex is ArgumentException || ex is ExternalException) {
				if(formUiMessageBox!=null && formUiMessageBox.WasShown) {
					throw;//the box was up: the failure is not the window's making, and the question was asked
				}
				Logger.WriteException(ex,"MessageBox");
				return funcWindows();
			}
			finally {
				formUiMessageBox?.Dispose();
			}
		}

		///<summary>A window handle as an owner.</summary>
		private sealed class OwnerWindow:IWin32Window {
			public IntPtr Handle { get; }

			public OwnerWindow(IntPtr handle) {
				Handle=handle;
			}
		}

		[DllImport("user32.dll")]
		private static extern IntPtr GetActiveWindow();
		[DllImport("user32.dll")]
		private static extern bool IsWindow(IntPtr hWnd);
		#endregion Core
	}
}
