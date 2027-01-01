// Drives a payment window without showing it (BUGS-LEDGER), as tests/BPROCTests/WindowRig.cs, but a message box gets the answer the test wants and a dialog the
// window opens can be worked (a card window's Save button). A box or a dialog the test says nothing about is closed as its X does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BPAYTests {
	public static class LedgerWindowRig {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>Runs the action on its own STA thread. funcAnswer gets each message box's text, null closes it; funcDialog gets each other modal window once,
		///true when the test worked it itself. Returns the texts of the message boxes, in order. Fails after timeSpanLimit (2 minutes) with the windows that nothing closed, and takes them
		///away, so that the tests after it run.</summary>
		public static List<string> Run(Action action,Func<string,DialogResult?>? funcAnswer=null,Func<Form,bool>? funcDialog=null,TimeSpan? timeSpanLimit=null) {
			using ManualResetEventSlim manualResetEventSlimOver=new ManualResetEventSlim();
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			List<string> listMessages=new List<string>();
			HashSet<Form> hashSetForms=new HashSet<Form>();
			bool isUnitTestWas=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=false;//message boxes are shown, and answered below
			Thread thread=new Thread(() => {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=30 };
				timer.Tick+=(sender,e) => {
					if(manualResetEventSlimOver.IsSet) {
						timer.Stop();
						Application.ExitThread();//takes every window of this thread away without asking it
						return;
					}
					foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible).ToList()) {
						bool isMessage=form.GetType().Name=="FormUiMessageBox";
						if(form.Text=="Progress" && !isMessage) {
							continue;//it closes itself when its work is done
						}
						if(!hashSetForms.Add(form)) {
							if(isMessage) {
								form.Close();
							}
							continue;
						}
						try {
							if(isMessage) {
								string text=string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text));
								listMessages.Add(text);
								DialogResult dialogResult=funcAnswer?.Invoke(text)??(text.Contains("&Yes") ? DialogResult.No : text.Contains("Cancel") ? DialogResult.Cancel : DialogResult.OK);
								form.GetType().GetMethod("Answer",FLAGS)!.Invoke(form,new object[] { dialogResult });
								continue;
							}
							if(funcDialog!=null && funcDialog(form)) {
								continue;
							}
							form.Close();
						}
						catch(Exception ex) {
							exceptionDispatchInfo??=ExceptionDispatchInfo.Capture(ex);
							form.Close();
						}
					}
				};
				timer.Start();
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo??=ExceptionDispatchInfo.Capture(ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			TimeSpan timeSpan=timeSpanLimit??TimeSpan.FromMinutes(2);
			if(!thread.Join(timeSpan)) {//a window that nothing closes would hold the whole run
				string text="After "+timeSpan.TotalSeconds+" seconds still open: "+string.Join(", ",Application.OpenForms.Cast<Form>().Select(x => x.GetType().Name))
					+". Messages: "+string.Join(" | ",listMessages.ToArray())+(exceptionDispatchInfo==null ? "" : ". First error: "+exceptionDispatchInfo.SourceException);
				manualResetEventSlimOver.Set();
				bool isEnded=thread.Join(TimeSpan.FromSeconds(20));
				ODBuild.IsUnitTest=isUnitTestWas;
				Assert.Fail(text+(isEnded ? "" : ". They could not be closed: the tests after this one may fail too."));
			}
			ODBuild.IsUnitTest=isUnitTestWas;
			exceptionDispatchInfo?.Throw();
			return listMessages;
		}

		///<summary>Calls a window's method: without arguments, with the ones given, or an event handler with null and EventArgs.Empty.</summary>
		public static object? Call(object window,string method,params object?[] arrayArgs) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			ParameterInfo[] arrayParameters=methodInfo!.GetParameters();
			if(arrayArgs.Length==0 && arrayParameters.Length==2 && typeof(EventArgs).IsAssignableFrom(arrayParameters[1].ParameterType)) {
				arrayArgs=new object?[] { null,arrayParameters[1].ParameterType==typeof(MouseEventArgs) ? new MouseEventArgs(MouseButtons.Left,1,1,1,0) : EventArgs.Empty };
			}
			if(arrayArgs.Length<arrayParameters.Length) {
				arrayArgs=arrayArgs.Concat(arrayParameters.Skip(arrayArgs.Length).Select(x => x.DefaultValue)).ToArray();
			}
			return methodInfo.Invoke(window,arrayArgs);
		}

		public static T Get<T>(object window,string field) {
			FieldInfo? fieldInfo=window.GetType().GetField(field,FLAGS);
			Assert.IsNotNull(fieldInfo,"No field "+field);
			return (T)fieldInfo!.GetValue(window)!;
		}

		public static void Set(object window,string field,object? value) {
			FieldInfo? fieldInfo=window.GetType().GetField(field,FLAGS);
			Assert.IsNotNull(fieldInfo,"No field "+field);
			fieldInfo!.SetValue(window,value);
		}

		[System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
		private static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		///<summary>Enter, or a letter with ALT or alone, as Windows sends it to the control that has the focus, and what comes of it.</summary>
		public static void Press(Control control,char key,bool isAlt=true) {
			Assert.IsTrue(control.Focused,control.Name+" has no focus.");
			bool isEnter=key=='\r';
			Assert.IsTrue(PostMessage(control.Handle,isEnter ? 0x0100 : isAlt ? 0x0106 : 0x0102,new IntPtr(key),new IntPtr(isEnter || !isAlt ? 1 : 0x20000001)));//WM_KEYDOWN, WM_SYSCHAR, WM_CHAR
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(300);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>Shows the window where nobody sees it, runs the action with it open, and closes it if the action has not.</summary>
		public static void WithOpen(Form form,Action action) {
			form.ShowInTaskbar=false;
			form.Opacity=0;
			form.Show();
			Application.DoEvents();
			try {
				action();
			}
			finally {
				if(!form.IsDisposed) {
					form.Dispose();
				}
			}
		}
	}
}
