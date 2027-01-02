// What the real fill control stores when one answer of a question follows another, in each order, and what it shows of a stored one (EFormFields.GetRadioStored). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace EFormPrintTests {
	[TestClass]
	public class EFormRadioAnswerTests {
		[TestInitialize]
		public void TestInitialize() {
			EFormPrintDb.Begin();
		}

		private static EFormField Question(string value) {
			return new EFormField { FieldType=EnumEFormFieldType.RadioButtons,DbLink="allergy:Latex",ValueLabel="Latex",ValueString=value,PickListVis="Yes|No|Not sure",PickListDb="Y|N|",ConditionalParent="",
				ConditionalValue="",ReportableName="",FontScale=100 };
		}

		private static CtrlEFormFill Open(EFormField eFormField) {
			CtrlEFormFill ctrlEFormFill=new CtrlEFormFill { ListEFormFields=new List<EFormField> { eFormField },PatNum=EFormPrintDb.PatNum,Zoom=1,Width=500,Height=650 };
			ctrlEFormFill.Measure(new Size(500,650));
			ctrlEFormFill.Arrange(new Rect(new Size(500,650)));
			ctrlEFormFill.UpdateLayout();
			ctrlEFormFill.RefreshLayout();
			return ctrlEFormFill;
		}

		private static List<WpfControls.UI.RadioButton> GetButtons(EFormField eFormField) {
			StackPanel stackPanel=(StackPanel)((Border)eFormField.TagOD).Child;
			return stackPanel.Children.OfType<WrapPanel>().Single().Children.OfType<WpfControls.UI.RadioButton>().ToList();
		}

		private static string GetShown(EFormField eFormField) {
			return string.Join(",",GetButtons(eFormField).Where(x => x.Checked).Select(x => x.Text));
		}

		///<summary>arrayChoices: what the patient clicks, one after the other.</summary>
		[TestMethod]
		[DataRow("Not sure",2)]
		[DataRow("Not sure",1,2)]
		[DataRow("Not sure",0,2)]
		[DataRow("N",2,1)]
		[DataRow("Y",2,0)]
		[DataRow("N",0,2,1)]
		public void TheLastChoice_IsStored_AndShownAgain(string expected,params int[] arrayChoices) {
			StaRunner.Run(() => {
				EFormField eFormField=Question("");
				CtrlEFormFill ctrlEFormFill=Open(eFormField);
				Assert.AreEqual("",GetShown(eFormField),"Nobody has answered yet.");
				foreach(int choice in arrayChoices) {
					List<WpfControls.UI.RadioButton> listRadioButtons=GetButtons(eFormField);
					listRadioButtons.ForEach(x => x.Checked=false);//as the group does at a click
					listRadioButtons[choice].Checked=true;
					ctrlEFormFill.FillFieldsFromControls(eFormField);
				}
				Assert.AreEqual(expected,eFormField.ValueString);
				Open(eFormField);
				Assert.AreEqual(eFormField.PickListVis.Split('|')[arrayChoices.Last()],GetShown(eFormField));
				return true;
			});
		}

		///<summary>An earlier version stored nothing for "Not sure", and showed it for every question without an answer. What is stored says neither, so none is shown, and a save leaves it as it is: a signature may be over it.</summary>
		[TestMethod]
		public void AStoredFormWithoutAnAnswer_ShowsNone_AndStaysAsItIs() {
			StaRunner.Run(() => {
				EFormField eFormField=Question("");
				CtrlEFormFill ctrlEFormFill=Open(eFormField);
				Assert.AreEqual("",GetShown(eFormField));
				ctrlEFormFill.FillFieldsFromControls();
				Assert.AreEqual("",eFormField.ValueString);
				return true;
			});
		}
	}
}
