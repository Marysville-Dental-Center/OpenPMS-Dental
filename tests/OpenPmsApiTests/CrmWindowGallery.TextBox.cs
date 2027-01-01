// crm.md 14.14: the box in which staff write a text message is six lines high at the windows' smallest size, with Send text and Picture... beside it, and
// grows with the window; the calls, texts and notes under it grow more. The contact window and the patient's Communication window, small and large.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	public partial class CrmWindowGallery {
		private const string SuffixLarge="-large";

		///<summary>text-typing-large and the others: the state without the suffix, in a window of 1600 by 960.</summary>
		private static FrameworkElement CreateLarge(string state) {
			FrameworkElement frameworkElement=Create(state.Substring(0,state.Length-SuffixLarge.Length));
			frameworkElement.Width=1600;
			frameworkElement.Height=960;
			return frameworkElement;
		}

		///<summary>What stands where, once the window is laid out: the box, the band's height, and the list under it.</summary>
		private static (Size Box,double Band,double List,double LineHeight) TextBoxSizes(string state) {
			FrameworkElement frameworkElement=Create(state);
			LayOut(frameworkElement);
			FrameworkElement band=(FrameworkElement)frameworkElement.FindName("ctrlTextBox");
			FrameworkElement box=(FrameworkElement)band.FindName("textMessage");
			FrameworkElement list=(FrameworkElement)(frameworkElement.FindName("gridEntries")??frameworkElement.FindName("gridTimeline"));
			System.Windows.Controls.TextBlock textBlock=new System.Windows.Controls.TextBlock { Text="Ag",FontSize=((WpfControls.UI.Label)band.FindName("labelHint")).FontSize };
			textBlock.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
			return (new Size(box.ActualWidth,box.ActualHeight),band.ActualHeight,list.ActualHeight,textBlock.DesiredSize.Height);
		}

		[TestMethod]
		[DataRow("text-typing",6)]
		[DataRow("text-long",4)]//its long counter has a line of its own, taken from the box
		[DataRow("patient-comm-texts",6)]
		public void TheBoxForATextMessage_IsSixLinesHigh_AndGrowsWithTheWindow_TheListMore(string state,int lines) {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				(Size Box,double Band,double List,double LineHeight) small=TextBoxSizes(state);
				(Size Box,double Band,double List,double LineHeight) large=TextBoxSizes(state+SuffixLarge);
				if(small.Box.Height<lines*small.LineHeight) {
					listProblems.Add("The box is "+small.Box.Height+" high, less than "+lines+" lines of "+small.LineHeight+".");
				}
				if(small.List<170) {
					listProblems.Add("The list is only "+small.List+" high.");
				}
				if(large.Box.Height<=small.Box.Height || large.Box.Width<=small.Box.Width+400) {
					listProblems.Add("The box does not grow with the window: "+small.Box+", "+large.Box+".");
				}
				if(large.List-small.List<=large.Box.Height-small.Box.Height) {
					listProblems.Add("The list grows less than the box: "+small.List+" to "+large.List+", "+small.Box+" to "+large.Box+".");
				}
			});
			Assert.AreEqual("",string.Join(" ",listProblems));
		}

		///<summary>A long counter (a text that goes as a picture message, special characters) never takes the reminder's place.</summary>
		[TestMethod]
		public void TheReminderAboutHealthDetails_StaysBesideALongCounter() {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				foreach(string state in new[] { "text-typing","text-long","text-unicode","text-toolong","text-picture" }) {
					FrameworkElement frameworkElement=Create(state);
					LayOut(frameworkElement);
					FrameworkElement band=(FrameworkElement)frameworkElement.FindName("ctrlTextBox");
					WpfControls.UI.Label labelHint=(WpfControls.UI.Label)band.FindName("labelHint");
					WpfControls.UI.Label labelCounter=(WpfControls.UI.Label)band.FindName("labelCounter");
					if(!labelHint.Visible || labelHint.Text!=OpenPmsDentalBusiness.Api.Comm.CommFormat.TextHint || !labelCounter.Visible || labelCounter.Text=="") {
						listProblems.Add(state+": \""+labelHint.Text+"\" "+labelHint.Visible+", \""+labelCounter.Text+"\" "+labelCounter.Visible+".");
					}
				}
			});
			Assert.AreEqual("",string.Join(" ",listProblems));
		}

		[TestMethod]
		public void TheBand_IsAsHighInEveryState_SoNothingUnderItMoves() {
			List<string> listProblems=new List<string>();
			RunSta(() => {
				double height=TextBoxSizes("text-ready").Band;
				foreach(string state in new[] { "text-typing","text-unicode","text-long","text-toolong","text-picture","text-picture-preparing","text-from","text-quiet",
					"text-stop","text-nottextable","text-stopped","text-testmode","text-limit","text-refused","text-sending","text-noanswer" })
				{
					(Size Box,double Band,double List,double LineHeight) sizes=TextBoxSizes(state);
					if(Math.Abs(sizes.Band-height)>0.5) {
						listProblems.Add(state+": "+sizes.Band+", not "+height+".");
					}
				}
			});
			Assert.AreEqual("",string.Join(" ",listProblems));
		}
	}
}
