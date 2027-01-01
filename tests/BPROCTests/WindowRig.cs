// Drives a window of the program without showing it (BUGS-PROCS): its handlers and controls by name, on a single-threaded apartment thread, as
// tests/OpenPmsApiTests/DictationNoteWindowTests.cs does. A message box the window shows is closed as its X does (Cancel or No), and its text kept.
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
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BPROCTests {
	public static class WindowRig {
		///<summary>Runs the action on its own STA thread. Returns the texts of the message boxes that were shown and closed.</summary>
		public static List<string> Run(Action action) {
			return Run(action,form => false);
		}

		///<summary>funcActOn: called once for each window that opens, with true when it does something with it (BeginInvoke); the others are closed.</summary>
		public static List<string> Run(Action action,Func<Form,bool> funcActOn) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			List<string> listMessages=new List<string>();
			HashSet<Form> hashSetForms=new HashSet<Form>();
			HashSet<Form> hashSetFormsLeft=new HashSet<Form>();
			Thread thread=new Thread(() => {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible).ToList()) {
						if(IsProgressRunning(form)) {
							continue;//it closes by itself; closing it is the user's Cancel, so a read that takes longer than a tick would be lost
						}
						if(hashSetForms.Add(form)) {
							string text=string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text));
							listMessages.Add(string.IsNullOrWhiteSpace(text) ? "("+form.GetType().Name+")" : text);
							if(funcActOn(form)) {
								hashSetFormsLeft.Add(form);
							}
						}
						if(!hashSetFormsLeft.Contains(form)) {
							form.Close();
							//A box with Yes and No has nothing that its close box would mean, as Windows' own: the answer is No. One that took the Close is still visible here, with its result.
							if(!form.IsDisposed && form.Visible && form.DialogResult==DialogResult.None) {
								GetControls(form).OfType<Button>().FirstOrDefault(x => x.Text=="&No")?.PerformClick();
							}
						}
					}
				};
				timer.Start();
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex is TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			if(!thread.Join(TimeSpan.FromMinutes(2))) {//it is a background thread: it ends with the test host
				Assert.Fail("The window's thread did not end in two minutes, and it goes on beside the tests after this one, which can fail by it. A window stayed open: "+string.Join(" | ",listMessages)
					+"\r\n"+GetWhatTheDatabaseDoes());
			}
			exceptionDispatchInfo?.Throw();
			return listMessages;
		}

		private static IEnumerable<Control> GetControls(Control control) => control.Controls.Cast<Control>().SelectMany(x => GetControls(x).Prepend(x));

		///<summary>A lock of another suite's test on the whole server stops every other one: what each connection waits for, by its state alone.</summary>
		private static string GetWhatTheDatabaseDoes() {
			try {
				return "The connections that are not idle: "+string.Join(", ",OpenPmsDentalBusiness.DataCore.GetTable("SELECT DB,COMMAND,STATE,TIME FROM information_schema.PROCESSLIST WHERE COMMAND!='Sleep' ORDER BY TIME DESC").Rows
					.Cast<System.Data.DataRow>().Select(x => x["DB"]+" "+x["COMMAND"]+" ("+x["STATE"]+") "+x["TIME"]+" s"));
			}
			catch(Exception ex) {
				return "The database could not be asked: "+ex.GetType().Name;
			}
		}

		///<summary>True for a progress window (ProgressWin) whose action still runs. One that shows its history waits for the user when it is done:
		///its bar is hidden then, and it is closed as any other window. By reflection: the projects of the tests don't all reference WPF's host.</summary>
		private static bool IsProgressRunning(Form form) {
			object? elementHost=form.GetType().GetField("ElementHostUI")?.GetValue(form);
			object? child=elementHost?.GetType().GetProperty("Child")?.GetValue(elementHost);
			if(child==null || child.GetType().Name!="FrmProgressAuto") {
				return false;
			}
			object? progressBar=child.GetType().GetMethod("FindName",new[] { typeof(string) })?.Invoke(child,new object[] { "progressBar" });
			return progressBar?.GetType().GetProperty("Visibility")?.GetValue(progressBar)?.ToString()!="Collapsed";
		}

		///<summary>The pictures of a mount or an image come in the background (SPEED step 3): lets the window's thread take them until all are there.</summary>
		public static void WaitForPictures(OpenPmsDental.ControlImageDisplay controlImageDisplay) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(60);
			while(controlImageDisplay.IsLoadingPictures) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"The pictures did not come.");
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Call(object window,string method) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			object?[] arrayArgs=methodInfo!.GetParameters().Length==0 ? new object?[0] : new object?[] { null,EventArgs.Empty };
			methodInfo.Invoke(window,arrayArgs);
		}

		///<summary>A method of the window that takes these.</summary>
		public static void CallThis(object window,string method,params object[] arrayArgs) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			methodInfo!.Invoke(window,arrayArgs);
		}

		[System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
		private static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		///<summary>ALT and the letter, as Windows sends it to the control that has the focus, and what comes of it.</summary>
		public static void PressAlt(Control control,char letter) {
			Assert.IsTrue(control.Focused,control.Name+" has no focus.");
			Post(control,0x0106,letter,0x20000001);//WM_SYSCHAR
		}

		///<summary>The letter alone.</summary>
		public static void PressLetter(Control control,char letter) {
			Assert.IsTrue(control.Focused,control.Name+" has no focus.");
			Post(control,0x0102,letter,1);//WM_CHAR
		}

		private static void Post(Control control,int msg,char letter,int lParam) {
			Assert.IsTrue(PostMessage(control.Handle,msg,new IntPtr(letter),new IntPtr(lParam)));
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(300);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>Opens the cell of a grid and types into it, without leaving it.</summary>
		public static TextBoxBase TypeInCell(OpenPmsDental.UI.GridOD gridOD,int col,int row,string text) {
			gridOD.SetSelected(new System.Drawing.Point(col,row));
			TextBoxBase textBox=Get<TextBoxBase>(gridOD,"textEdit");
			textBox.Focus();
			textBox.Text=text;
			return textBox;
		}

		///<summary>A handler with its own event arguments (a grid's are no EventArgs).</summary>
		public static void CallWith(object window,string method,object eventArgs) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			methodInfo!.Invoke(window,new object?[] { null,eventArgs });
		}

		public static T Get<T>(object window,string field) {
			FieldInfo? fieldInfo=window.GetType().GetField(field,FLAGS);
			Assert.IsNotNull(fieldInfo,"No field "+field);
			return (T)fieldInfo!.GetValue(window)!;
		}

		public static void Set(object window,string field,object value) {
			FieldInfo? fieldInfo=window.GetType().GetField(field,FLAGS);
			Assert.IsNotNull(fieldInfo,"No field "+field);
			fieldInfo!.SetValue(window,value);
		}
	}
}
