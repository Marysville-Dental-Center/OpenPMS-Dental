// RX-ALLERGIES (docs/specs/rx-allergies.md): a prescription against the patient's own allergies, in the windows that write one and print it. On a scratch database; nothing is printed.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RxAllergyTests {
		private static long _provNum;

		///<summary>A patient with an active allergy to codeine.</summary>
		private static Patient MakePatient(string suffix) {
			ProcDb.Begin();
			_provNum=ProviderT.CreateProvider("RxAl");
			Patient patient=PatientT.CreatePatient(suffix:"RxAllergy"+suffix,lName:"Sample",fName:"Jane",priProvNum:_provNum);
			AllergyDef? allergyDef=AllergyDefs.GetAll(true).Find(x => x.Description=="Codeine");
			long allergyDefNum=allergyDef?.AllergyDefNum??AllergyDefs.Insert(new AllergyDef { Description="Codeine" });
			Allergies.Insert(new Allergy { PatNum=patient.PatNum,AllergyDefNum=allergyDefNum,Reaction="hives",StatusIsActive=true });
			return patient;
		}

		private static RxPat MakeRx(Patient patient,string drug) {
			return new RxPat { PatNum=patient.PatNum,ProvNum=_provNum,RxDate=DateTime.Today,Drug=drug,Sig="Take one",Disp="10",Refills="0",Notes="",SendStatus=RxSendStatus.Unsent };
		}

		///<summary>What is shown, the page view (in place of the printer) as "(FormPrintPreview)". isYes: the answer to the question of the allergy.</summary>
		private static List<string> Act(string way,Patient patient,bool isYes=false) {
			return WindowRig.Run(() => {
				if(way=="typed") {
					using FormRxEdit formRxEdit=new FormRxEdit(patient,MakeRx(patient,"")) { IsNew=true };
					Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
					WindowRig.Call(formRxEdit,"FormRxEdit_Load");
					WindowRig.Get<Control>(formRxEdit,"textDrug").Text="Codeine";
					WindowRig.Call(formRxEdit,"butSave_Click");
					return;
				}
				if(way=="from the list, without a rule") {
					RxDefs.Insert(new RxDef { Drug="Codeine 30 mg",Sig="",Disp="",Refills="",Notes="",PatientInstruction="" });
					using FormRxSelect formRxSelect=new FormRxSelect(patient);
					Assert.AreNotEqual(IntPtr.Zero,formRxSelect.Handle);
					WindowRig.Call(formRxSelect,"FormRxSelect_Load");
					GridOD grid=WindowRig.Get<GridOD>(formRxSelect,"gridMain");
					grid.SetSelected(grid.ListGridRows.FindIndex(x => ((RxDef)x.Tag).Drug=="Codeine 30 mg"),true);
					WindowRig.Call(formRxSelect,"RxSelected");
					return;
				}
				RxPats.Insert(MakeRx(patient,"Codeine 30 mg"));
				if(way=="an old one, printed in its window") {
					using FormRxEdit formRxEdit=new FormRxEdit(patient,RxPats.GetAllForPat(patient.PatNum).Single());
					Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
					WindowRig.Call(formRxEdit,"FormRxEdit_Load");
					WindowRig.Call(formRxEdit,"butPrint_Click");
					return;
				}
				using FormRxManage formRxManage=new FormRxManage(patient);
				Assert.AreNotEqual(IntPtr.Zero,formRxManage.Handle);
				WindowRig.Call(formRxManage,"FormRxManage_Load");
				WindowRig.Get<GridOD>(formRxManage,"gridMain").SetSelected(0,true);
				WindowRig.Call(formRxManage,"butPrintSelect_Click");
			},form => {
				if(form is FormRxEdit) {
					form.BeginInvoke(new Action(() => {
						WindowRig.Call(form,"butSave_Click");
						if(form.DialogResult==DialogResult.None) {
							form.Close();
						}
					}));
					return true;
				}
				if(isYes && form.Controls.Cast<Control>().Any(x => x.Text.Contains("allergic"))) {
					WindowRig.CallThis(form,"Answer",DialogResult.Yes);
					return true;
				}
				return false;//closed: No
			});
		}

		///<summary>Only a template with a rule of its own was looked at: a typed drug, one of the list without a rule and an old prescription went out without a word.</summary>
		[TestMethod]
		[DataRow("typed")]
		[DataRow("from the list, without a rule")]
		[DataRow("an old one, printed in its window")]
		[DataRow("an old one, printed from the list")]
		public void ADrugThatThePatientIsAllergicTo_IsAskedAbout_AndNoStopsIt(string way) {
			Patient patient=MakePatient("No");
			List<string> listShown=Act(way,patient);
			string stored=string.Join(", ",RxPats.GetAllForPat(patient.PatNum).Select(x => x.Drug+" "+x.SendStatus));
			Assert.AreEqual(1,listShown.Count(x => x.Contains("allergic to Codeine (hives)")),"Shown: "+string.Join(" | ",listShown)+". Stored: "+stored);
			Assert.IsFalse(listShown.Contains("(FormPrintPreview)"),"printed after a No");
			Assert.AreEqual(way.StartsWith("an old one") ? "Codeine 30 mg Unsent" : "",stored);
		}

		[TestMethod]
		public void Yes_Prescribes_AndTheQuestionComesOnce() {
			Patient patient=MakePatient("Yes");
			List<string> listShown=Act("typed",patient,isYes:true);
			StringAssert.Contains(listShown.Single(x => x.Contains("allergic")),"Codeine: this patient is allergic to Codeine (hives). Prescribe it anyway?");
			Assert.AreEqual("Codeine",RxPats.GetAllForPat(patient.PatNum).Single().Drug);
			//Only the directions change: nobody is asked again at Save.
			WindowRig.Run(() => {
				RxPat rxPat=RxPats.GetAllForPat(patient.PatNum).Single();
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat);
				Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
				WindowRig.Call(formRxEdit,"FormRxEdit_Load");
				WindowRig.Get<Control>(formRxEdit,"textSig").Text="Take two";
				WindowRig.Call(formRxEdit,"butSave_Click");
			}).ForEach(x => Assert.IsFalse(x.Contains("allergic"),x));
			Assert.AreEqual("Take two",RxPats.GetAllForPat(patient.PatNum).Single().Sig);
			//Two buttons in one window: Save would ask again after a cancelled print otherwise.
			listShown=WindowRig.Run(() => {
				using FormRxEdit formRxEdit=new FormRxEdit(patient,RxPats.GetAllForPat(patient.PatNum).Single());
				Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
				WindowRig.Call(formRxEdit,"FormRxEdit_Load");
				RxAllergiesL rxAllergiesL=WindowRig.Get<RxAllergiesL>(formRxEdit,"_rxAllergiesL");
				Assert.IsTrue(rxAllergiesL.IsToPrescribe("Codeine",0));
				Assert.IsTrue(rxAllergiesL.IsToPrescribe("Codeine",0),"asked before");
				Assert.AreEqual("Codeine (hives)",WindowRig.Get<TextBox>(formRxEdit,"textAllergies").Text);
			},form => {
				if(!form.Controls.Cast<Control>().Any(x => x.Text.Contains("allergic"))) {//the test's user may have no right to edit one, which the window says as it opens
					return false;
				}
				WindowRig.CallThis(form,"Answer",DialogResult.Yes);
				return true;
			});
			Assert.AreEqual(1,listShown.Count(x => x.Contains("allergic")),string.Join(" | ",listShown));
		}

		///<summary>The rule of a template comes as before, and what it has said is not asked a second time. An inactive allergy never counts.</summary>
		[TestMethod]
		public void ARuleOfTheList_IsNotSaidTwice_AndAnInactiveAllergyNever() {
			Patient patient=MakePatient("Rule");
			WindowRig.Run(() => {
				RxPat rxPat=MakeRx(patient,"Codeine 30 mg");
				using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=true,ListAllergiesSaid=new List<string> { "Codeine" } };
				Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
				WindowRig.Call(formRxEdit,"FormRxEdit_Load");
				WindowRig.Call(formRxEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formRxEdit.DialogResult);
			}).ForEach(x => Assert.Fail(x));
			Allergy allergy=Allergies.Refresh(patient.PatNum).Single();
			Allergy allergyOld=allergy.Copy();
			allergy.StatusIsActive=false;
			Allergies.Update(allergy,allergyOld);
			Assert.AreEqual(0,Act("typed",patient).Count,"inactive");
			Assert.AreEqual(2,RxPats.GetAllForPat(patient.PatNum).Count);
		}

		///<summary>Nothing is stored in silence when nobody can tell what the patient is allergic to.</summary>
		[TestMethod]
		public void AllergiesThatCannotBeRead_StopTheSave_AndTheWindowSaysSo() {
			Patient patient=MakePatient("Away");
			List<string> listShown=WindowRig.Run(() => {
				using FormRxEdit formRxEdit=new FormRxEdit(patient,MakeRx(patient,"Ibuprofen 600 mg")) { IsNew=true };
				Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
				RxAllergies.FuncReadOverride=x => throw new OpenPmsDentalBusiness.Api.ApiException("listAllergies",503,"","","The OpenPMS API does not answer.",null);
				try {
					WindowRig.Call(formRxEdit,"FormRxEdit_Load");
					WindowRig.Call(formRxEdit,"butSave_Click");
				}
				finally {
					RxAllergies.FuncReadOverride=null;
				}
				Assert.AreEqual(DialogResult.None,formRxEdit.DialogResult);
				WindowRig.Call(formRxEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formRxEdit.DialogResult,"there is an answer again");
			});
			Assert.IsTrue(listShown.Exists(x => x.Contains("neither saved nor printed")),string.Join(" | ",listShown));
			Assert.AreEqual(1,RxPats.GetAllForPat(patient.PatNum).Count);
		}
	}
}
