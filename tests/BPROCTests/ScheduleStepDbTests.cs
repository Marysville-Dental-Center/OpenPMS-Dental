// The schedule is drawn in steps that come from stored numbers: the rows of a view for each increment, the minutes of an increment, the size of the font. One that is 0 or below, as an old row can have it,
// must not stop the program: with 0 rows the lines were drawn for ever, and again after each start, as the program remembers the view. Nothing is shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace BPROCTests {
	[TestClass]
	public class ScheduleStepDbTests {
		private static readonly TimeSpan _timeSpanLimit=TimeSpan.FromSeconds(30);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		///<summary>On a thread of its own, which is left behind when it does not end: a drawing that never ends fails this test and holds up no other.</summary>
		private static void RunWithLimit(Action action) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			}) { IsBackground=true };
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(_timeSpanLimit),"The schedule is still being drawn after "+_timeSpanLimit.TotalSeconds+" seconds.");
			exceptionDispatchInfo?.Throw();
		}

		///<summary>The size of the whole day's picture, drawn with these numbers in the order in which the Appointments module sets them.</summary>
		private static Size Draw(float rowsPerIncr,float minPerIncr,float sizeFont) {
			using ControlApptPanel controlApptPanel=new ControlApptPanel { Size=new Size(900,600) };
			controlApptPanel.BeginUpdate();
			controlApptPanel.RowsPerIncr=2;//as if another view was shown before
			controlApptPanel.MinPerIncr=minPerIncr;
			controlApptPanel.SizeFont=sizeFont;
			controlApptPanel.RowsPerIncr=rowsPerIncr;
			controlApptPanel.EndUpdate();
			Bitmap? bitmap=(Bitmap?)typeof(ControlApptPanel).GetField("_bitmapMain",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlApptPanel);
			Assert.IsNotNull(bitmap,"The day was drawn.");
			return bitmap.Size;
		}

		[TestMethod]
		[DataRow(0f,10f,8f)]
		[DataRow(-1f,10f,8f)]
		[DataRow(float.NaN,10f,8f)]
		[DataRow(1f,0f,8f)]
		[DataRow(1f,10f,0f)]
		[DataRow(0f,0f,0f)]
		public void ANumberBelowOne_CountsAsTheUsualOne(float rowsPerIncr,float minPerIncr,float sizeFont) {
			RunWithLimit(() => {
				Size sizeUsual=Draw(1,10,8);
				Assert.IsTrue(sizeUsual.Height>24*6*8,"The whole day: "+sizeUsual);
				Assert.AreEqual(sizeUsual,Draw(rowsPerIncr,minPerIncr,sizeFont));
			});
		}

		///<summary>What the setup can save is drawn as it is.</summary>
		[TestMethod]
		public void TheNumbersOfTheSetup_AreTaken() {
			RunWithLimit(() => {
				int height=Draw(1,10,8).Height-1;
				Assert.AreEqual((height*2,height*3,height*2),(Draw(2,10,8).Height-1,Draw(3,10,8).Height-1,Draw(1,5,8).Height-1));
			});
		}
	}
}
