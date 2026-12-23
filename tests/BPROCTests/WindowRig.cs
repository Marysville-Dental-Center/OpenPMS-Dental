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
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			List<string> listMessages=new List<string>();
			HashSet<Form> hashSetForms=new HashSet<Form>();
			Thread thread=new Thread(() => {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					foreach(Form form in Application.OpenForms.Cast<Form>().Where(x => x.Modal && x.Visible).ToList()) {
						if(hashSetForms.Add(form)) {
							listMessages.Add(string.Join(" ",form.Controls.Cast<Control>().Select(x => x.Text)));
						}
						form.Close();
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
			thread.Join();
			exceptionDispatchInfo?.Throw();
			return listMessages;
		}

		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Call(object window,string method) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			object?[] arrayArgs=methodInfo!.GetParameters().Length==0 ? new object?[0] : new object?[] { null,EventArgs.Empty };
			methodInfo.Invoke(window,arrayArgs);
		}

		///<summary>A handler with its own event arguments.</summary>
		public static void CallWith(object window,string method,EventArgs eventArgs) {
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
