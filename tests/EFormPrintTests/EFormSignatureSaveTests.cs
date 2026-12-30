// BUGS-IMAGES 14 and 32 (docs/specs/api-images-forms.md, section 9): what a save of the Fill eForm window does to a signature, on the real fill
// control and signature box, without the window: a signature made in the session stays valid over the formatted answers, a signature made before
// stays exactly as it is with its answers, and one that shows as invalid is not erased by a save. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace EFormPrintTests {
	[TestClass]
	public class EFormSignatureSaveTests {
		private const string PHONE_TYPED="5555550100";
		private const string PHONE_FORMATTED="(555)555-0100";

		[TestInitialize]
		public void TestInitialize() {
			EFormPrintDb.Begin();
		}

		private static EFormField Field(EnumEFormFieldType eFormFieldType,string dbLink,string value,string label="") {
			return new EFormField { FieldType=eFormFieldType,DbLink=dbLink,ValueString=value,ValueLabel=label,PickListVis="",PickListDb="",ConditionalParent="",ConditionalValue="",
				ReportableName="",FontScale=100 };
		}

		private static List<EFormField> MakeFields(string phone,string ssn) {
			return new List<EFormField> { Field(EnumEFormFieldType.TextField,"WirelessPhone",phone,"Phone"),Field(EnumEFormFieldType.TextField,"SSN",ssn,"SSN"),
				Field(EnumEFormFieldType.TextField,"","Some words","Notes"),Field(EnumEFormFieldType.SigBox,"","","Signature") };
		}

		private static CtrlEFormFill MakeFill(List<EFormField> listEFormFields,bool isSetupMode=false) {
			CtrlEFormFill ctrlEFormFill=new CtrlEFormFill { ListEFormFields=listEFormFields,PatNum=EFormPrintDb.PatNum,Zoom=1,Width=500,Height=650,IsSetupMode=isSetupMode };
			ctrlEFormFill.Measure(new Size(500,650));
			ctrlEFormFill.Arrange(new Rect(new Size(500,650)));
			ctrlEFormFill.UpdateLayout();
			ctrlEFormFill.RefreshLayout();
			return ctrlEFormFill;
		}

		private static T Child<T>(EFormField eFormField) where T:class {
			return (((eFormField.TagOD as Border)!.Child as StackPanel)!.Children[1] as T)!;
		}

		private static SignatureBoxWrapper Box(EFormField eFormField) {
			return Child<WpfControls.UI.SignatureBoxWrapper>(eFormField).signatureBoxWrapper;
		}

		///<summary>Draws in the box, as a pen does: it clears first and says that it changed.</summary>
		private static void Sign(EFormField eFormField) {
			SignatureBoxWrapper signatureBoxWrapper=Box(eFormField);
			signatureBoxWrapper.ClearSignature();
			SignatureBox signatureBox=(SignatureBox)typeof(SignatureBoxWrapper).GetField("signatureBox",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!
				.GetValue(signatureBoxWrapper)!;
			signatureBox.SetPointList(new List<System.Drawing.PointF> { new System.Drawing.PointF(5,5),new System.Drawing.PointF(9,9) });
		}

		///<summary>What FrmEFormFillEdit.TryToSaveData does with the answers.</summary>
		private static void Save(CtrlEFormFill ctrlEFormFill,string? maskedSSNOld=null) {
			ctrlEFormFill.MaskedSSNOld=maskedSSNOld;
			ctrlEFormFill.DoFinishAnswers=true;
			ctrlEFormFill.FillFieldsFromControls();
			EForm eForm=new EForm { FormType=EnumEFormType.PatientForm,ListEFormFields=ctrlEFormFill.ListEFormFields };
			Assert.AreEqual("",EForms.Validate(eForm,maskedSSNOld,doKeepAnswers:ctrlEFormFill.IsEarlierSignatureKept()).ErrorMsg);
		}

		///<summary>The form opened again shows a signature, and not "Invalid Signature".</summary>
		private static bool IsValidWhenOpenedAgain(List<EFormField> listEFormFields) {
			string value=listEFormFields.Single(x => x.FieldType==EnumEFormFieldType.SigBox).ValueString;
			Assert.IsTrue(value.Length>1,"There is a signature.");
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
			signatureBoxWrapper.FillSignature(value[0]=='1',EForms.GetSignatureKeyData(listEFormFields),value.Substring(1));
			return signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank;
		}

		///<summary>Bug 14.</summary>
		[TestMethod]
		public void SignedAfterAPhoneNumberAndSsnWereTyped_OpensValid() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=MakeFields("","");
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields);
				Child<WpfControls.UI.TextBox>(listEFormFields[0]).Text=PHONE_TYPED;
				Child<WpfControls.UI.TextBox>(listEFormFields[1]).Text="123456789";
				Sign(listEFormFields[3]);
				Save(ctrlEFormFill);
				Assert.AreEqual(PHONE_FORMATTED,listEFormFields[0].ValueString);
				Assert.AreEqual("123-45-6789",listEFormFields[1].ValueString);
				Assert.IsTrue(IsValidWhenOpenedAgain(listEFormFields));
				//Saved to Images, or saved again in the same window: the same answers and a valid signature.
				ctrlEFormFill.RefreshLayout();
				Save(ctrlEFormFill);
				Assert.AreEqual(PHONE_FORMATTED,listEFormFields[0].ValueString);
				Assert.IsTrue(IsValidWhenOpenedAgain(listEFormFields));
				return true;
			});
		}

		///<summary>A form signed elsewhere over the number as it was typed there: another save, of its date for example, rewrote the number and with it
		///made the signature invalid.</summary>
		[TestMethod]
		public void SignedBeforeThisOpening_TheAnswersAndTheSignatureStayExactlyAsTheyAre() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=MakeFields(PHONE_TYPED,"123456789");
				listEFormFields[2].PatientMinor=EnumEFormPatientMinor.NotMinor;//an answer only a minor's guardian gives, of a patient who has grown up
				listEFormFields[2].ConditionalParent=EFormMinorRules.PatientIsMinor;
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields);
				Sign(listEFormFields[3]);
				ctrlEFormFill.FillFieldsFromControls();
				List<string> listValues=listEFormFields.Select(x => x.ValueString).ToList();
				Assert.IsTrue(IsValidWhenOpenedAgain(listEFormFields));
				ctrlEFormFill=MakeFill(listEFormFields);//opened again
				Assert.IsTrue(ctrlEFormFill.IsEarlierSignatureKept());
				Save(ctrlEFormFill);
				CollectionAssert.AreEqual(listValues,listEFormFields.Select(x => x.ValueString).ToList());
				Assert.IsTrue(IsValidWhenOpenedAgain(listEFormFields));
				return true;
			});
		}

		///<summary>A changed answer still clears an earlier signature, and then the answers are formatted as before.</summary>
		[TestMethod]
		public void AnAnswerChangedAfterUnlock_ClearsTheEarlierSignature() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=MakeFields(PHONE_TYPED,"");
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields);
				Sign(listEFormFields[3]);
				ctrlEFormFill.FillFieldsFromControls();
				ctrlEFormFill=MakeFill(listEFormFields);
				Child<WpfControls.UI.TextBox>(listEFormFields[2]).Text="Other words";
				Assert.IsFalse(ctrlEFormFill.IsEarlierSignatureKept());
				Save(ctrlEFormFill);
				Assert.AreEqual("0",listEFormFields[3].ValueString);
				Assert.AreEqual(PHONE_FORMATTED,listEFormFields[0].ValueString);
				return true;
			});
		}

		///<summary>Bug 124 of api-chart-clinical.md: a medication list stored as text closed the program when its form was opened. It opens, prints and saves as one entry, and what nobody changed
		///stays as another program stored it, because the signature is over exactly that. A list that nobody filled in became an empty list, and the signature invalid.</summary>
		[TestMethod]
		[DataRow("Dorvexamin 10 mg,\r\nTamberlite")]
		[DataRow("[ {\"StrengthFreq\":null, \"MedName\":\"Dorvexamin\"} ]")]
		[DataRow("")]
		public void AMedicationListOfAnotherProgram_StaysAsItIsStored_AndTheSignatureValid(string stored) {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=MakeFields("","");
				listEFormFields[2]=Field(EnumEFormFieldType.MedicationList,"","",Newtonsoft.Json.JsonConvert.SerializeObject(new EFormMedListLayout()));
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields);
				//Signed elsewhere, over the text as it is stored.
				listEFormFields[2].ValueString=stored;
				Sign(listEFormFields[3]);
				SignatureBoxWrapper signatureBoxWrapper=Box(listEFormFields[3]);
				listEFormFields[3].ValueString=(signatureBoxWrapper.GetSigIsTopaz() ? "1" : "0")+signatureBoxWrapper.GetSignature(EForms.GetSignatureKeyData(listEFormFields));
				Assert.IsTrue(IsValidWhenOpenedAgain(listEFormFields));
				ctrlEFormFill=MakeFill(listEFormFields);//opened: the window reads the answers and lays them out once more
				ctrlEFormFill.FillFieldsFromControls();
				ctrlEFormFill.RefreshLayout();
				Assert.IsTrue(Box(listEFormFields[3]).IsValid);
				Save(ctrlEFormFill);
				Assert.AreEqual(stored,listEFormFields[2].ValueString);
				Assert.IsTrue(IsValidWhenOpenedAgain(listEFormFields));
				if(stored=="") {
					return true;
				}
				//Changed: it is stored as the program does, and the signature is cleared.
				Grid gridMeds=Child<Grid>(listEFormFields[2]);
				WpfControls.UI.TextBox textBox=gridMeds.Children.OfType<WpfControls.UI.TextBox>().First();
				StringAssert.StartsWith(textBox.Text,"Dorvexamin");
				textBox.Text="Tamberlite";
				Save(ctrlEFormFill);
				Assert.AreEqual("[{\"MedName\":\"Tamberlite\",\"StrengthFreq\":\"\"}]",listEFormFields[2].ValueString);
				Assert.AreEqual("0",listEFormFields[3].ValueString);
				return true;
			});
		}

		///<summary>In the eForm's layout, a medication list's Add ended with an error where the layout has a signature too: there is no signature box to clear.</summary>
		[TestMethod]
		public void AddInAMedicationListOfALayout_WithASignature_AddsARow() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=MakeFields("","");
				EFormField eFormField=Field(EnumEFormFieldType.MedicationList,"","",Newtonsoft.Json.JsonConvert.SerializeObject(new EFormMedListLayout()));
				listEFormFields.Insert(0,eFormField);
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields,isSetupMode:true);
				Assert.IsNull(Child<WpfControls.UI.SignatureBoxWrapper>(listEFormFields[4]));
				Grid gridMeds=Child<Grid>(eFormField);
				int countRows=gridMeds.RowDefinitions.Count;
				StackPanel stackPanelFooter=(StackPanel)((StackPanel)gridMeds.Parent).Children[2];
				typeof(CtrlEFormFill).GetMethod("ButtonAdd_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(ctrlEFormFill,new object[] { stackPanelFooter.Children[0],EventArgs.Empty });
				Assert.AreEqual(countRows+1,gridMeds.RowDefinitions.Count);
				return true;
			});
		}

		///<summary>Bug 32: a save of a form whose signature shows as invalid erased the signature.</summary>
		[TestMethod]
		public void ASignatureThatShowsAsInvalid_IsNotErasedByASave() {
			StaRunner.Run(() => {
				List<EFormField> listEFormFields=MakeFields("","");
				CtrlEFormFill ctrlEFormFill=MakeFill(listEFormFields);
				Sign(listEFormFields[3]);
				ctrlEFormFill.FillFieldsFromControls();
				string signature=listEFormFields[3].ValueString;
				listEFormFields[2].ValueString="Changed outside the program";
				ctrlEFormFill=MakeFill(listEFormFields);
				Assert.IsFalse(Box(listEFormFields[3]).IsValid);
				Save(ctrlEFormFill);
				Assert.AreEqual(signature,listEFormFields[3].ValueString);
				return true;
			});
		}
	}
}
