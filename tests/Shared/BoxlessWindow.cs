// Drives a window of the program without showing it and without ever showing a message box: with ODBuild.IsUnitTest on, MessageBox and MsgBox throw
// instead (CodeBase/Controls/MessageBox.cs, CodeBase/UI/UiMessageBox.cs), so a question can never wait for a click. What a box says is tested on the method that makes the
// text; here only that the handler stopped at one, and whether it was the refusal of a permission.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalTests {
	internal enum BoxStop {
		///<summary>The action ran to its end.</summary>
		None,
		///<summary>It stopped at the message of Security.IsAuthorized.</summary>
		NotAuthorized,
		///<summary>It stopped at any other message or question.</summary>
		OtherBox,
	}

	internal static class BoxlessWindow {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>Runs the action on its own STA thread. A message box ends it, as if the program stood there.</summary>
		internal static BoxStop Run(Action action) {
			Exception? exception=null;
			bool isUnitTestWas=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=true;
			try {
				Thread thread=new Thread(() => {
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
					try {
						action();
					}
					catch(Exception ex) {
						exception=ex;
					}
				});
				thread.SetApartmentState(ApartmentState.STA);
				thread.IsBackground=true;
				thread.Start();
				Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(2)),"The window did not come back.");
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestWas;
			}
			if(exception==null) {
				return BoxStop.None;
			}
			Exception exceptionBase=exception.GetBaseException();
			if(exceptionBase is ApplicationException && exceptionBase.Message=="Message boxes are not allowed for unit tests.") {
				return exceptionBase.StackTrace!.Contains("Security.IsAuthorized") ? BoxStop.NotAuthorized : BoxStop.OtherBox;
			}
			throw new AssertFailedException("The window failed: "+exception,exception);
		}

		internal static void Call(object window,string method,params object?[] arrayArgs) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			if(arrayArgs.Length==0) {
				arrayArgs=new object?[methodInfo.GetParameters().Length];
			}
			methodInfo.Invoke(window,arrayArgs);
		}

		internal static T Get<T>(object window,string field) {
			FieldInfo? fieldInfo=window.GetType().GetField(field,FLAGS);
			Assert.IsNotNull(fieldInfo,"No field "+field);
			return (T)fieldInfo.GetValue(window)!;
		}
	}
}
