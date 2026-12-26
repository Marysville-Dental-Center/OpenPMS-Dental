// The treatment plan windows against a scratch database (BUGS-PROCS; docs/specs/api-treatment-plans.md, section 9): Sign TP keeps what the user
// did not touch, a typed name takes the other signature along, a cleared signature has no date, and a save never erases a signature stored
// meanwhile. The windows are built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.UI;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class TreatPlanWindowDbTests {
		private const string POINTS="10,10;20,20;30,15";
		private static readonly DateTime _dateSigned=new DateTime(2026,3,2,10,30,0);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,false);
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
		}

		///<summary>A saved plan with one row; signed by the patient, and the practice, when their typed names are not null.</summary>
		private static TreatPlan NewSavedPlan(string? namePatient=null,string? namePractice=null) {
			Patient patient=PatientT.CreatePatient(suffix:"TpWin",lName:"Sample",fName:"Jane");
			TreatPlan treatPlan=new TreatPlan { PatNum=patient.PatNum,TPStatus=TreatPlanStatus.Saved,Heading="Option A",Note="Two crowns.\r\nSecond line.",
				DateTP=new DateTime(2026,3,1),TPType=TreatPlanType.Insurance };
			TreatPlans.Insert(treatPlan);
			ProcTPs.InsertOrUpdate(new ProcTP { TreatPlanNum=treatPlan.TreatPlanNum,PatNum=patient.PatNum,Descript="Crown",PatAmt=250,ProcCode="Z7201",
				ToothNumTP="",Surf="",Prognosis="",Dx="",ProcAbbr="" },true);
			treatPlan=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			if(namePatient!=null || namePractice!=null) {
				Sign(treatPlan,namePatient,namePractice);
			}
			return TreatPlans.GetOne(treatPlan.TreatPlanNum);
		}

		///<summary>In a translated program the audit, New TP and Edit Treatment Plan name the same plans in the same words (api-treatment-plans.md, section 9).</summary>
		[TestMethod]
		public void Translated_TheUnassignedPlanIsKnownInEveryWindow_AndMadeActiveUnderItsNewName() {
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			try {
				Translate();
				Patient patient=PatientT.CreatePatient(suffix:"TpLang",lName:"Sample",fName:"Jane");
				TreatPlan treatPlan=new TreatPlan { PatNum=patient.PatNum,TPStatus=TreatPlanStatus.Inactive,Heading="Sin asignar",Note="",TPType=TreatPlanType.Insurance };
				TreatPlans.Insert(treatPlan);
				List<string> listHeadings=new List<string>();
				List<string> listMessages=WindowRig.Run(() => {
					CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("es-MX");
					using FormTreatPlanCurEdit formTreatPlanCurEdit=new FormTreatPlanCurEdit { TreatPlanCur=TreatPlans.GetOne(treatPlan.TreatPlanNum) };
					Assert.AreNotEqual(IntPtr.Zero,formTreatPlanCurEdit.Handle);
					WindowRig.Call(formTreatPlanCurEdit,"FormTreatPlanCurEdit_Load");
					WindowRig.Call(formTreatPlanCurEdit,"butMakeActive_Click");
					listHeadings.Add(formTreatPlanCurEdit.TreatPlanCur.Heading);
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("; ",listMessages));
				CollectionAssert.AreEqual(new[] { "Plan activo" },listHeadings);
				//New TP stored English before: such a plan is known too
				Assert.IsTrue(TreatPlans.IsHeading(new TreatPlan { Heading="Inactive Treatment Plan" },TreatPlans.HEADING_INACTIVE));
				Assert.IsFalse(TreatPlans.IsUnassigned(new TreatPlan { TPStatus=TreatPlanStatus.Active,Heading="Sin asignar" }));
			}
			finally {
				CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("es-MX");
				DataCore.NonQ("DELETE FROM languageforeign WHERE ClassType='TreatPlans'");
				LanguageForeigns.RefreshCache();
				CultureInfo.CurrentCulture=cultureInfo;
				LanguageForeigns.RefreshCache();
			}
		}

		///<summary>Saving the active plan leaves the completed visit of a group complete, though an attach of it is left on another plan (api-treatment-plans.md, section 9, 23).</summary>
		[TestMethod]
		public void SaveActivePlan_ACompletedVisitStaysComplete_ItsGroupStaysInProcess() {
			Patient patient=PatientT.CreatePatient(suffix:"TpVisit",lName:"Sample",fName:"Jane");
			Procedure procedureDone=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.C,"",50);
			Procedure procedureToCome=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TP,"",50);
			Procedure procedureOther=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TP,"",50);
			ProcMultiVisits.CreateGroup(new List<Procedure> { procedureDone,procedureToCome });
			TreatPlan treatPlanActive=new TreatPlan { PatNum=patient.PatNum,TPStatus=TreatPlanStatus.Active,Heading="Active Treatment Plan",Note="" };
			TreatPlan treatPlanOther=new TreatPlan { PatNum=patient.PatNum,TPStatus=TreatPlanStatus.Inactive,Heading="Option B",Note="" };
			TreatPlans.Insert(treatPlanActive);
			TreatPlans.Insert(treatPlanOther);
			TreatPlanAttaches.Insert(new TreatPlanAttach { TreatPlanNum=treatPlanActive.TreatPlanNum,ProcNum=procedureToCome.ProcNum });
			TreatPlanAttaches.Insert(new TreatPlanAttach { TreatPlanNum=treatPlanOther.TreatPlanNum,ProcNum=procedureDone.ProcNum });
			TreatPlanAttaches.Insert(new TreatPlanAttach { TreatPlanNum=treatPlanOther.TreatPlanNum,ProcNum=procedureOther.ProcNum });
			List<TreatPlanAttach> listTreatPlanAttachesAll=TreatPlanAttaches.GetAllForPatNum(patient.PatNum);
			TreatPlans.SyncTreatPlanStatusWithProcs(treatPlanActive,false,listTreatPlanAttachesAll.FindAll(x => x.TreatPlanNum==treatPlanActive.TreatPlanNum),
				listTreatPlanAttachesAll,new List<Procedure> { procedureToCome });
			List<ProcMultiVisit> listProcMultiVisits=ProcMultiVisits.GetGroupsForProcsFromDb(procedureDone.ProcNum);
			Assert.AreEqual(ProcStat.C,listProcMultiVisits.Single(x => x.ProcNum==procedureDone.ProcNum).ProcStatus);
			Assert.AreEqual(ProcStat.TP,listProcMultiVisits.Single(x => x.ProcNum==procedureToCome.ProcNum).ProcStatus);
			Assert.IsTrue(listProcMultiVisits.All(x => x.IsInProcess),"One visit is complete and one is planned: the group is in process.");
			Assert.AreEqual(ProcStat.TPi,Procedures.GetOneProc(procedureOther.ProcNum,false).ProcStatus,"A planned procedure that is not on the active plan is inactive, as before.");
		}

		private static void Translate() {
			CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("es-MX");
			foreach((string english,string translation) in new[] { ("Unassigned","Sin asignar"),("Active Treatment Plan","Plan activo"),("Inactive Treatment Plan","Plan inactivo") }) {
				LanguageForeigns.Insert(new LanguageForeign { ClassType="TreatPlans",English=english,Culture="es-MX",Translation=translation,Comments="" });
				Lans.g("TreatPlans",english);//the first time only records the phrase
			}
			LanguageForeigns.RefreshCache();
			Assert.AreEqual("Sin asignar",Lans.g("TreatPlans","Unassigned"));
		}

		///<summary>As the website or a tablet signs it.</summary>
		private static void Sign(TreatPlan treatPlan,string? namePatient,string? namePractice) {
			treatPlan=treatPlan.Copy();
			treatPlan.SignatureText=namePatient??"";
			treatPlan.SignaturePracticeText=namePractice??"";
			byte[] byteArrayKey=Encoding.UTF8.GetBytes(TreatPlans.GetKeyDataForSignatureSaving(treatPlan,ProcTPs.RefreshForTP(treatPlan.TreatPlanNum)));
			if(namePatient!=null) {
				treatPlan.Signature=SigBox.EncryptSigString(byteArrayKey,POINTS);
				treatPlan.DateTSigned=_dateSigned;
			}
			if(namePractice!=null) {
				treatPlan.SignaturePractice=SigBox.EncryptSigString(byteArrayKey,POINTS);
				treatPlan.DateTPracticeSigned=_dateSigned;
			}
			TreatPlans.Update(treatPlan);
		}

		private static bool IsValid(TreatPlan treatPlan,string signature) {
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.TreatPlan };
			signatureBoxWrapper.FillSignature(false,TreatPlans.GetKeyDataForSignatureHash(treatPlan,ProcTPs.RefreshForTP(treatPlan.TreatPlanNum)),signature);
			return !signatureBoxWrapper.SigIsBlank;
		}

		private static void DrawIn(FormTPsign formTPsign,string box) {
			SignatureBoxWrapper signatureBoxWrapper=WindowRig.Get<SignatureBoxWrapper>(formTPsign,box);
			signatureBoxWrapper.ClearSignature();
			WindowRig.Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(5,5),new PointF(9,9) });
		}

		///<summary>Sign TP, opened on the plan with the module's copy, then the action, then Save. The sheet has the fields named, besides both boxes.</summary>
		private static List<string> SignTp(TreatPlan treatPlan,Action<FormTPsign>? action=null,params string[] arrayTypedNameFields) {
			return WindowRig.Run(() => {
				Sheet sheet=new Sheet();
				sheet.SheetFields=new List<SheetField> { new SheetField { FieldType=SheetFieldType.SigBox,FieldName="" },
					new SheetField { FieldType=SheetFieldType.SigBoxPractice,FieldName="" } };
				sheet.SheetFields.AddRange(arrayTypedNameFields.Select(x => new SheetField { FieldType=SheetFieldType.OutputText,FieldName=x,FieldValue="" }));
				sheet.Parameters=new List<SheetParameter> { new SheetParameter(true,"TreatPlan") };
				using FormTPsign formTPsign=new FormTPsign { TreatPlanCur=treatPlan,SheetTP=sheet,DoPrintUsingSheets=true,PrintDocumentCur=new PrintDocument(),TotalPages=1 };
				Assert.AreNotEqual(IntPtr.Zero,formTPsign.Handle);
				WindowRig.Call(formTPsign,"FormTPsign_Load");
				action?.Invoke(formTPsign);
				WindowRig.Call(formTPsign,"butSave_Click");
			});
		}

		///<summary>Plans 1: the sheet has no typed name, so the stored one stays and the signature stays valid.</summary>
		[TestMethod]
		public void SignTp_SheetWithoutTypedNames_KeepsTheStoredNameAndTheSignature() {
			TreatPlan treatPlan=NewSavedPlan("Jane Sample");
			SignTp(treatPlan.Copy());
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("Jane Sample",treatPlanDb.SignatureText);
			Assert.AreEqual(treatPlan.Signature,treatPlanDb.Signature);
			Assert.IsTrue(IsValid(treatPlanDb,treatPlanDb.Signature));
		}

		///<summary>Plans 3: filling in the stored name is not signing.</summary>
		[TestMethod]
		public void SignTp_OpenAndSave_IsNotSigning() {
			TreatPlan treatPlan=NewSavedPlan("Jane Sample","Dr. Example");
			SignTp(treatPlan.Copy(),null,"SignatureText","SignaturePracticeText");
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual(_dateSigned,treatPlanDb.DateTSigned);
			Assert.AreEqual(_dateSigned,treatPlanDb.DateTPracticeSigned);
			Assert.AreEqual(treatPlan.Signature,treatPlanDb.Signature);
			Assert.AreEqual(treatPlan.SignaturePractice,treatPlanDb.SignaturePractice);
		}

		///<summary>Plans 2: the practice signs with a typed name after the patient signed; the key of both changes.</summary>
		[TestMethod]
		public void SignTp_PracticeSignsWithAName_ThePatientsSignatureStaysValid() {
			TreatPlan treatPlan=NewSavedPlan("");
			SignTp(treatPlan.Copy(),formTPsign => {
				WindowRig.Get<System.Windows.Forms.TextBox>(formTPsign,"textTypeSigPractice").Text="Dr. Example";
				DrawIn(formTPsign,"signatureBoxWrapperPractice");
			},"SignatureText","SignaturePracticeText");
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("Dr. Example",treatPlanDb.SignaturePracticeText);
			Assert.IsTrue(IsValid(treatPlanDb,treatPlanDb.SignaturePractice),"The practice's.");
			Assert.IsTrue(IsValid(treatPlanDb,treatPlanDb.Signature),"The patient's.");
			Assert.AreEqual(_dateSigned,treatPlanDb.DateTSigned,"The patient did not sign again.");
			Assert.AreEqual(DateTime.Today,treatPlanDb.DateTPracticeSigned.Date);
		}

		///<summary>Plans 4.</summary>
		[TestMethod]
		public void SignTp_Cleared_HasNoSigningDate() {
			TreatPlan treatPlan=NewSavedPlan("");
			SignTp(treatPlan.Copy(),formTPsign => WindowRig.Get<SignatureBoxWrapper>(formTPsign,"signatureBoxWrapper").ClearSignature());
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("",treatPlanDb.Signature);
			Assert.AreEqual(DateTime.MinValue,treatPlanDb.DateTSigned);
		}

		///<summary>Plans 5: the patient signs on a tablet while Sign TP is open for the practice's signature.</summary>
		[TestMethod]
		public void SignTp_SignedElsewhereWhileOpen_IsRefused() {
			TreatPlan treatPlan=NewSavedPlan();
			List<string> listMessages=SignTp(treatPlan.Copy(),formTPsign => {
				DrawIn(formTPsign,"signatureBoxWrapperPractice");
				Sign(treatPlan,"Jane Sample",null);
			});
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			StringAssert.Contains(listMessages.Single(),"was signed");
			Assert.AreEqual("Jane Sample",treatPlanDb.SignatureText);
			Assert.IsTrue(IsValid(treatPlanDb,treatPlanDb.Signature));
			Assert.AreEqual("",treatPlanDb.SignaturePractice);
		}

		///<summary>Plans 5: Edit Treatment Plan opened from a module read before the plan was signed.</summary>
		[TestMethod]
		public void EditSavedPlan_FromAnOldCopy_KeepsTheSignatureStoredSince() {
			TreatPlan treatPlanModule=NewSavedPlan();
			Sign(treatPlanModule,null,"Dr. Example");
			WindowRig.Run(() => {
				using FormTreatPlanEdit formTreatPlanEdit=new FormTreatPlanEdit(treatPlanModule);
				Assert.AreNotEqual(IntPtr.Zero,formTreatPlanEdit.Handle);
				WindowRig.Call(formTreatPlanEdit,"FormTreatPlanEdit_Load");
				Assert.IsFalse(WindowRig.Get<Control>(formTreatPlanEdit,"butSave").Enabled,"The practice's alone locks the window too (RULES-B, B5).");
				WindowRig.Get<Control>(formTreatPlanEdit,"textHeading").Text="Option B";
				WindowRig.Call(formTreatPlanEdit,"butSave_Click");//even so: the window read the plan again, so the signature is not written over
			});
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlanModule.TreatPlanNum);
			Assert.AreEqual("Option B",treatPlanDb.Heading);
			Assert.AreNotEqual("",treatPlanDb.SignaturePractice);
			Assert.AreEqual(_dateSigned,treatPlanDb.DateTPracticeSigned);
		}

		///<summary>RULES-B, B5 and B7 (docs/specs/inventory-answers.md): signed by either party the plan is locked, and it takes Clear Signature, Save and
		///then Delete.</summary>
		[TestMethod]
		public void EditSavedPlan_SignedByEither_IsLocked_AndDeletedOnlyAfterClearing() {
			foreach(bool isPractice in new[] { false,true }) {
				TreatPlan treatPlan=isPractice ? NewSavedPlan(null,"Dr. Example") : NewSavedPlan("Jane Sample");
				BoxStop Edit(params string[] arrayMethods) {
					return BoxlessWindow.Run(() => {
						using FormTreatPlanEdit formTreatPlanEdit=new FormTreatPlanEdit(treatPlan);
						Assert.AreNotEqual(IntPtr.Zero,formTreatPlanEdit.Handle);
						WindowRig.Call(formTreatPlanEdit,"FormTreatPlanEdit_Load");
						bool isSigned=TreatPlanSigning.IsSigned(TreatPlans.GetOne(treatPlan.TreatPlanNum));
						Assert.AreEqual(!isSigned,WindowRig.Get<Control>(formTreatPlanEdit,"butSave").Enabled);
						Assert.AreEqual(isSigned,WindowRig.Get<TextBoxBase>(formTreatPlanEdit,"textNote").ReadOnly);
						Assert.AreEqual(isSigned,WindowRig.Get<Control>(formTreatPlanEdit,"butSigClear").Enabled);
						foreach(string method in arrayMethods) {
							WindowRig.Call(formTreatPlanEdit,method);
						}
					});
				}
				Assert.AreEqual(BoxStop.OtherBox,Edit("butDelete_Click"));
				Assert.AreEqual(BoxStop.OtherBox,Edit("butSigClear_Click","butDelete_Click"));
				Assert.AreEqual(1,ProcTPs.RefreshForTP(treatPlan.TreatPlanNum).Count,"Nor a row.");
				Assert.IsNotNull(TreatPlans.GetOne(treatPlan.TreatPlanNum));
				Assert.AreEqual(BoxStop.None,Edit("butSigClear_Click","butSave_Click"));
				Assert.IsFalse(TreatPlanSigning.IsSigned(TreatPlans.GetOne(treatPlan.TreatPlanNum)));
				Assert.AreEqual(BoxStop.None,Edit("butDelete_Click"));
				Assert.IsNull(TreatPlans.GetOne(treatPlan.TreatPlanNum));
			}
		}

		///<summary>A plan presented by a user who is not among the users any more (an old database): the plan opens, and Save keeps the number until another presenter, or none, is picked.</summary>
		[TestMethod]
		public void EditSavedPlan_PresenterIsGone_Opens_AndSaveKeepsTheNumberUntilAnotherIsPicked() {
			const long USER_GONE=987654;
			TreatPlan treatPlan=NewSavedPlan();
			TreatPlan treatPlanOld=treatPlan.Copy();
			treatPlan.UserNumPresenter=USER_GONE;
			TreatPlans.Update(treatPlan,treatPlanOld);
			void Edit(string heading,long? userNumPicked=null) {
				WindowRig.Run(() => {
					using FormTreatPlanEdit formTreatPlanEdit=new FormTreatPlanEdit(treatPlan);
					Assert.AreNotEqual(IntPtr.Zero,formTreatPlanEdit.Handle);
					WindowRig.Call(formTreatPlanEdit,"FormTreatPlanEdit_Load");
					Assert.AreEqual("(unknown)",WindowRig.Get<Control>(formTreatPlanEdit,"textPresenter").Text);
					WindowRig.Get<Control>(formTreatPlanEdit,"textHeading").Text=heading;
					if(userNumPicked!=null) {
						typeof(FormTreatPlanEdit).GetMethod("SetPresenter",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formTreatPlanEdit,new object[] { userNumPicked.Value });
					}
					WindowRig.Call(formTreatPlanEdit,"butSave_Click");
				});
			}
			Edit("Option B");
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("Option B",treatPlanDb.Heading);
			Assert.AreEqual(USER_GONE,treatPlanDb.UserNumPresenter);
			Edit("Option C",userNumPicked:0);
			Assert.AreEqual(0,TreatPlans.GetOne(treatPlan.TreatPlanNum).UserNumPresenter,"None was picked.");
			treatPlanOld=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			TreatPlan treatPlanGone=treatPlanOld.Copy();
			treatPlanGone.UserNumPresenter=USER_GONE;
			TreatPlans.Update(treatPlanGone,treatPlanOld);
			Userod userod=Userods.GetFirstOrDefault(x => !x.IsHidden);
			Assert.IsNotNull(userod);
			Edit("Option D",userNumPicked:userod.UserNum);
			Assert.AreEqual(userod.UserNum,TreatPlans.GetOne(treatPlan.TreatPlanNum).UserNumPresenter,"Another was picked.");
		}

		///<summary>Plans 5: signed while Edit Treatment Plan was open.</summary>
		[TestMethod]
		public void EditSavedPlan_SignedElsewhereWhileOpen_IsRefused() {
			TreatPlan treatPlan=NewSavedPlan();
			List<string> listMessages=WindowRig.Run(() => {
				using FormTreatPlanEdit formTreatPlanEdit=new FormTreatPlanEdit(treatPlan);
				Assert.AreNotEqual(IntPtr.Zero,formTreatPlanEdit.Handle);
				WindowRig.Call(formTreatPlanEdit,"FormTreatPlanEdit_Load");
				WindowRig.Get<Control>(formTreatPlanEdit,"textNote").Text="Another note.";
				Sign(treatPlan,"Jane Sample",null);
				WindowRig.Call(formTreatPlanEdit,"butSave_Click");
			});
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			StringAssert.Contains(listMessages.Single(),"was signed");
			Assert.AreEqual(treatPlan.Note,treatPlanDb.Note);
			Assert.IsTrue(IsValid(treatPlanDb,treatPlanDb.Signature));
		}

		///<summary>Plans 10: Make Active, then Cancel, changes nothing in the Chart's list; plans 5: another plan's window saves only what changed.</summary>
		[TestMethod]
		public void EditActivePlan_MakeActiveThenCancel_LeavesTheCallersPlan() {
			Patient patient=PatientT.CreatePatient(suffix:"TpActive",lName:"Sample",fName:"John");
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Inactive Treatment Plan",treatPlanStatus:TreatPlanStatus.Inactive);
			TreatPlan treatPlanChart=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			WindowRig.Run(() => {
				using FormTreatPlanCurEdit formTreatPlanCurEdit=new FormTreatPlanCurEdit { TreatPlanCur=treatPlanChart };
				Assert.AreNotEqual(IntPtr.Zero,formTreatPlanCurEdit.Handle);
				WindowRig.Call(formTreatPlanCurEdit,"FormTreatPlanCurEdit_Load");
				WindowRig.Call(formTreatPlanCurEdit,"butMakeActive_Click");
				Assert.AreEqual(TreatPlanStatus.Active,formTreatPlanCurEdit.TreatPlanCur.TPStatus);
			});
			Assert.AreEqual(TreatPlanStatus.Inactive,treatPlanChart.TPStatus);
			Assert.AreEqual("Inactive Treatment Plan",treatPlanChart.Heading);
		}
	}
}
