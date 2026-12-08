// API-SET-2 (docs/specs/api-practice-settings.md, section 4.1): the gallery and the layout audit of minors in the form: the text field editor with
// Used as, the signature box editor with the built-in condition "Patient is a minor", the parent picker, and the Fill eForm window with a field
// only a minor's guardian sees, shown for a minor and hidden for an adult. The real windows with a fictional consent form, no network and no
// database (the preferences and patient field definitions they read are put in the caches). The audit runs everywhere; the pictures are opt-in
// (OPMS_APISET2_GALLERY: <window>-<state>-<100|150>.png; OPMS_UI_DOC_SCREENSHOTS: the how-to picture) and need a connected desktop. The
// gallery's states reach the new members by name (the before pictures were drawn by them on the code before the change). Also the editors' and
// the picker's save paths with the reserved names.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using WpfControls;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EFormMinorsGallery {
		private const string PatientIsMinor="{PatientIsMinor}";
		///<summary>Every window and state of the gallery, by its file name.</summary>
		private static readonly string[] _arrayStates={
			"textbox-plain","textbox-signername","textbox-signerrelationship","sigbox-minor","picker","picker-minor-selected","fill-minor","fill-adult",
		};

		[TestMethod]
		public void Gallery_EFormMinors_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_APISET2_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_APISET2_GALLERY names the folder for the minors-in-the-form pictures.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a "
						+"connected desktop.");
				}
				FillCaches();
				foreach(string state in _arrayStates) {
					if(state=="picker-minor-selected" && !HasMinorRules()) {
						continue;//the code before the change has no such entry
					}
					foreach(float scale in new[] { 1f,1.5f }) {
						WpfGalleryKit.Render(CreateWindow(state),Path.Combine(folder!,state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The how-to picture (docs/how-to/set-up-patient-forms-and-the-patient-app.md), at 100%. Opt-in: OPMS_UI_DOC_SCREENSHOTS names the
		///folder (docs/screenshots/README.md).</summary>
		[TestMethod]
		public void HowToScreenshots_EFormMinors() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_DOC_SCREENSHOTS");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_DOC_SCREENSHOTS names the folder for the how-to screenshots.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run it on a connected desktop.");
				}
				FillCaches();
				WpfGalleryKit.Render(CreateWindow("textbox-signername"),Path.Combine(folder!,"howto-eforms-minor-field.png"),1f);
			});
		}

		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			WpfGalleryKit.RunSta(() => {
				FillCaches();
				foreach(string state in _arrayStates) {
					if(state=="picker-minor-selected" && !HasMinorRules()) {
						continue;
					}
					listProblems.AddRange(WpfGalleryKit.Audit(CreateWindow(state)).Select(x => state+": "+x));
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"EFormMinorsLayoutAudit.txt"),listProblems);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		///<summary>The text field editor: "Used as" sets the Reportable Name and a name typed sets "Used as" (any case); the picker's "Patient is a
		///minor" shows as such with no value to pick; Save stores {PatientIsMinor} with an empty value and the reserved name as the specification
		///spells it.</summary>
		[TestMethod]
		public void TextEditor_UsedAsAndPatientIsMinor_SavedAsTheReservedNames() {
			WpfGalleryKit.RunSta(() => {
				FillCaches();
				FrmEFormTextBoxEdit frmEFormTextBoxEdit=(FrmEFormTextBoxEdit)CreateWindow("textbox-plain");
				EFormField eFormField=frmEFormTextBoxEdit.EFormFieldCur;
				WpfControls.UI.ComboBox comboUsedAs=GetControl<WpfControls.UI.ComboBox>(frmEFormTextBoxEdit,"comboUsedAs");
				WpfControls.UI.TextBox textReportableName=GetControl<WpfControls.UI.TextBox>(frmEFormTextBoxEdit,"textReportableName");
				Assert.AreEqual(EnumEFormSignerUse.None,comboUsedAs.GetSelected<EnumEFormSignerUse>());
				comboUsedAs.SetSelectedEnum(EnumEFormSignerUse.SignerRelationship);
				Invoke(frmEFormTextBoxEdit,"ComboUsedAs_SelectionTrulyChanged");
				Assert.AreEqual("SignerRelationship",textReportableName.Text);
				textReportableName.Text="signername";
				Assert.AreEqual(EnumEFormSignerUse.SignerName,comboUsedAs.GetSelected<EnumEFormSignerUse>(),"A name typed in any case sets the choice.");
				textReportableName.Text="GuardianName";
				Assert.AreEqual(EnumEFormSignerUse.None,comboUsedAs.GetSelected<EnumEFormSignerUse>());
				textReportableName.Text="signername";
				EFormConditionBoxes eFormConditionBoxes=GetControl<EFormConditionBoxes>(frmEFormTextBoxEdit,"_eFormConditionBoxes");
				eFormConditionBoxes.SetPicked(EFormMinorRules.PatientIsMinor);
				Assert.AreEqual("Patient is a minor",GetControl<WpfControls.UI.TextBox>(frmEFormTextBoxEdit,"textCondParent").Text);
				Assert.IsFalse(GetControl<WpfControls.UI.TextBox>(frmEFormTextBoxEdit,"textCondValue").IsEnabled,"No value to pick.");
				Assert.IsFalse(GetControl<WpfControls.UI.Button>(frmEFormTextBoxEdit,"butPickValue").IsEnabled);
				Invoke(frmEFormTextBoxEdit,"butSave_Click");
				Assert.AreEqual("SignerName",eFormField.ReportableName,"Stored as the specification spells it.");
				Assert.AreEqual(EFormMinorRules.PatientIsMinor,eFormField.ConditionalParent);
				Assert.AreEqual("",eFormField.ConditionalValue);
				//Picking an ordinary parent afterwards gives back the value box.
				eFormConditionBoxes.SetPicked("Has dental insurance");
				Assert.IsTrue(GetControl<WpfControls.UI.TextBox>(frmEFormTextBoxEdit,"textCondValue").IsEnabled);
				Assert.AreEqual("Has dental insurance",eFormConditionBoxes.GetConditionalParent());
			});
		}

		///<summary>Every field editor loads the condition as "Patient is a minor" and saves it back unchanged.</summary>
		[TestMethod]
		public void SigBoxEditor_LoadsAndSavesTheCondition() {
			WpfGalleryKit.RunSta(() => {
				FillCaches();
				FrmEFormSigBoxEdit frmEFormSigBoxEdit=(FrmEFormSigBoxEdit)CreateWindow("sigbox-minor");
				Assert.AreEqual("Patient is a minor",GetControl<WpfControls.UI.TextBox>(frmEFormSigBoxEdit,"textCondParent").Text);
				Invoke(frmEFormSigBoxEdit,"butSave_Click");
				Assert.AreEqual(EFormMinorRules.PatientIsMinor,frmEFormSigBoxEdit.EFormFieldCur.ConditionalParent);
				Assert.AreEqual("",frmEFormSigBoxEdit.EFormFieldCur.ConditionalValue);
			});
		}

		///<summary>The picker lists "Patient is a minor" first and returns the reserved name with no value; a field labelled with the reserved name
		///(imported) is not offered.</summary>
		[TestMethod]
		public void Picker_PatientIsMinorFirst_ReturnedWithNoValue() {
			WpfGalleryKit.RunSta(() => {
				FillCaches();
				List<EFormField> listEFormFields=GetConsentFields();
				listEFormFields.Add(Field(EnumEFormFieldType.CheckBox,EFormMinorRules.PatientIsMinor));
				FrmEFormFieldPicker frmEFormFieldPicker=new FrmEFormFieldPicker();
				frmEFormFieldPicker.ListEFormFields=listEFormFields;
				frmEFormFieldPicker.IsMultiple=true;
				WpfGalleryKit.RaiseLoad(frmEFormFieldPicker);
				WpfControls.UI.ListBox listBox=GetControl<WpfControls.UI.ListBox>(frmEFormFieldPicker,"listBoxFieldLabels");
				Assert.AreEqual(4,listBox.Items.Count,"Patient is a minor, Birthdate, Has dental insurance, I have read the treatment information.");
				listBox.SelectedIndex=0;
				Assert.AreEqual(EFormMinorRules.PatientIsMinor,listBox.GetSelected<string>());
				GetControl<WpfControls.UI.TextBox>(frmEFormFieldPicker,"textCondValue").Text="Yes";
				Invoke(frmEFormFieldPicker,"butSave_Click");
				Assert.AreEqual(EFormMinorRules.PatientIsMinor,frmEFormFieldPicker.ParentSelected);
				Assert.AreEqual("",frmEFormFieldPicker.ValueSelected);
			});
		}

		private static void Invoke(object instance,string method) {
			instance.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(instance,new object[] { instance,EventArgs.Empty });
		}

		private static bool HasMinorRules() {
			return typeof(EFormField).GetField("PatientMinor")!=null;
		}

		///<summary>The preferences and patient field definitions the editors and the fill control read, in the caches without a database.</summary>
		private static void FillCaches() {
			List<Pref> listPrefs=new List<Pref>();
			listPrefs.Add(new Pref { PrefNum=1,PrefName=PrefName.EformsSpaceToRightEachField.ToString(),ValueString="10",Comments="" });
			listPrefs.Add(new Pref { PrefNum=2,PrefName=PrefName.EformsSpaceBelowEachField.ToString(),ValueString="10",Comments="" });
			Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(listPrefs));
			PatFieldDefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PatFieldDefCrud.ListToTable(new List<PatFieldDef>()));
		}

		private static EFormField Field(EnumEFormFieldType fieldType,string label,string value="",string conditionalParent="",string reportableName="") {
			EFormField eFormField=new EFormField();
			eFormField.FieldType=fieldType;
			eFormField.ValueLabel=label;
			eFormField.ValueLabelEnglish=label;
			eFormField.ValueString=value;
			eFormField.ConditionalParent=conditionalParent;
			eFormField.ReportableName=reportableName;
			eFormField.FontScale=100;
			return eFormField;
		}

		private static EFormField Label(string text,string conditionalParent="") {
			System.Windows.Documents.FlowDocument flowDocument=new System.Windows.Documents.FlowDocument();
			flowDocument.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run(text)));
			return Field(EnumEFormFieldType.Label,EFormFields.SerializeFlowDocument(flowDocument),conditionalParent:conditionalParent);
		}

		///<summary>A fictional consent form: the patient's answers, then a part only a minor's guardian sees (its name and relationship used as the
		///signer's), then the signature.</summary>
		private static List<EFormField> GetConsentFields() {
			List<EFormField> listEFormFields=new List<EFormField>();
			listEFormFields.Add(Label("Consent for Treatment"));
			listEFormFields.Add(Field(EnumEFormFieldType.TextField,"Patient name","Alex Sample"));
			listEFormFields.Add(Field(EnumEFormFieldType.DateField,"Birthdate",new DateTime(2014,3,14).ToShortDateString()));
			EFormField eFormFieldRadio=Field(EnumEFormFieldType.RadioButtons,"Has dental insurance","Yes");
			eFormFieldRadio.PickListVis="Yes|No";
			eFormFieldRadio.PickListDb="|";
			listEFormFields.Add(eFormFieldRadio);
			listEFormFields.Add(Field(EnumEFormFieldType.CheckBox,"I have read the treatment information","X"));
			listEFormFields.Add(Label("The patient is a minor: a parent or guardian answers below and signs.",PatientIsMinor));
			listEFormFields.Add(Field(EnumEFormFieldType.TextField,"Parent or guardian's name","Jordan Sample",PatientIsMinor,"SignerName"));
			listEFormFields.Add(Field(EnumEFormFieldType.TextField,"Relationship to the patient","Parent",PatientIsMinor,"SignerRelationship"));
			listEFormFields.Add(Field(EnumEFormFieldType.SigBox,"Signature"));
			for(int i=0;i<listEFormFields.Count;i++) {
				listEFormFields[i].ItemOrder=i;
			}
			return listEFormFields;
		}

		///<summary>Sets the resolved condition on every field (the new code only): "Minor" or "NotMinor".</summary>
		private static void SetPatientMinor(List<EFormField> listEFormFields,string value) {
			FieldInfo? fieldInfo=typeof(EFormField).GetField("PatientMinor");
			if(fieldInfo==null) {
				return;
			}
			object enumValue=Enum.Parse(fieldInfo.FieldType,value);
			foreach(EFormField eFormField in listEFormFields) {
				fieldInfo.SetValue(eFormField,enumValue);
			}
		}

		private static EFormDef GetDef() {
			return new EFormDef { EFormDefNum=1,Description="Consent for Treatment",FormType=EnumEFormType.Consent,SpaceBelowEachField=-1,SpaceToRightEachField=-1,
				MaxWidth=450 };
		}

		private static T GetControl<T>(object instance,string name) {
			return (T)instance.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(instance)!;
		}

		///<summary>A window in a state, laid out (its Load raised), with fictional values.</summary>
		private static System.Windows.FrameworkElement CreateWindow(string state) {
			List<EFormField> listEFormFields=GetConsentFields();
			switch(state) {
				case "textbox-plain":
				case "textbox-signername":
				case "textbox-signerrelationship": {
					FrmEFormTextBoxEdit frmEFormTextBoxEdit=new FrmEFormTextBoxEdit();
					EFormField eFormField=state=="textbox-plain" ? listEFormFields[1] : state=="textbox-signername" ? listEFormFields[6] : listEFormFields[7];
					frmEFormTextBoxEdit.EFormFieldCur=eFormField;
					frmEFormTextBoxEdit.EFormDefCur=GetDef();
					frmEFormTextBoxEdit.ListEFormFields=listEFormFields;
					WpfGalleryKit.RaiseLoad(frmEFormTextBoxEdit);
					return frmEFormTextBoxEdit;
				}
				case "sigbox-minor": {
					listEFormFields[8].ConditionalParent=PatientIsMinor;
					FrmEFormSigBoxEdit frmEFormSigBoxEdit=new FrmEFormSigBoxEdit();
					frmEFormSigBoxEdit.EFormFieldCur=listEFormFields[8];
					frmEFormSigBoxEdit.ListEFormFields=listEFormFields;
					WpfGalleryKit.RaiseLoad(frmEFormSigBoxEdit);
					return frmEFormSigBoxEdit;
				}
				case "picker":
				case "picker-minor-selected": {
					FrmEFormFieldPicker frmEFormFieldPicker=new FrmEFormFieldPicker();
					frmEFormFieldPicker.ListEFormFields=listEFormFields;
					frmEFormFieldPicker.ListSelectedIndices.Add(8);
					WpfGalleryKit.RaiseLoad(frmEFormFieldPicker);
					if(state=="picker-minor-selected") {
						GetControl<WpfControls.UI.ListBox>(frmEFormFieldPicker,"listBoxFieldLabels").SelectedIndex=0;
					}
					return frmEFormFieldPicker;
				}
				case "fill-minor":
				case "fill-adult": {
					SetPatientMinor(listEFormFields,state=="fill-minor" ? "Minor" : "NotMinor");
					EForm eForm=new EForm();
					eForm.Description="Consent for Treatment";
					eForm.FormType=EnumEFormType.Consent;
					eForm.DateTimeShown=new DateTime(2026,12,8,9,30,0);
					eForm.MaxWidth=450;
					eForm.SpaceBelowEachField=-1;
					eForm.SpaceToRightEachField=-1;
					eForm.ListEFormFields=listEFormFields;
					eForm.IsNew=true;
					FrmEFormFillEdit frmEFormFillEdit=new FrmEFormFillEdit();
					frmEFormFillEdit.EFormCur=eForm;
					WpfGalleryKit.RaiseLoad(frmEFormFillEdit);
					return frmEFormFillEdit;
				}
			}
			throw new ArgumentException("No such state: "+state);
		}
	}
}
