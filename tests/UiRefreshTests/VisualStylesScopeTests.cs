// What the scope promises holds whatever ran before it (docs/port-notes/UI-13.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class VisualStylesScopeTests {
		///<summary>Windows Forms registers the window class of each kind of control once for the whole process, from the version of Windows' controls that the first one's thread has then. A test that made the
		///handle of a date picker without visual styles left the old one to every later test, in the scope too. It must not matter which test comes first.</summary>
		[TestMethod]
		public void InTheScope_ADatePickerHasVisualStyles_AlsoAfterOneThatWasMadeOutsideIt() {
			StaRunner.Run(() => {
				using(DateTimePicker dateTimePicker=new DateTimePicker()) {
					Assert.AreNotEqual(IntPtr.Zero,dateTimePicker.Handle);
				}
				using VisualStylesScope visualStylesScope=new VisualStylesScope();
				Assert.IsTrue(visualStylesScope.IsActive);
				using DateTimePicker dateTimePickerInScope=new DateTimePicker();
				Assert.AreNotEqual(IntPtr.Zero,dateTimePickerInScope.Handle);
				Assert.IsFalse(UiInputFrame.GetDropButtonRectangle(dateTimePickerInScope).IsEmpty,"The date picker in the scope is Windows' control of version 5, which doesn't tell where its button is.");
			});
		}
	}
}
