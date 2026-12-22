// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, sections 2 and 5), on the scratch database (Fb2Db): what each document is written from (what is
// in, what is not, never another patient's), the practice's own aftercare texts, and what the buttons do: the claim's note and its attachment in Edit
// Claim, the practice's letter, the e-mail and the PDF, each changing nothing until its own window's Save. Synthetic patients and notes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using UiRefreshTests;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class DocumentDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTime _dateVisit=new DateTime(2026,12,8);
		private bool _isUnitTestBefore;
		private Patient _patient=null!;
		private long _provNum;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_isUnitTestBefore=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=true;
			Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ChartModule,EnumPermType.ClaimView,EnumPermType.ClaimSentEdit,EnumPermType.ClaimSend,EnumPermType.ImageCreate,
				EnumPermType.EmailSend);
			_patient=PatientT.CreatePatientWithInsurance(lName:"Namewell",fName:"Quillon"+Guid.NewGuid().ToString("N").Substring(0,6));
			_provNum=Providers.GetFirst(true).ProvNum;
		}

		[TestCleanup]
		public void Cleanup() {
			ODBuild.IsUnitTest=_isUnitTestBefore;
			FormOpenDental.PatNumCur=0;
		}

		#region Helpers
		private Procedure NewProcedure(string code,ProcStat procStat,string tooth="",DateTime? date=null,string note="",Patient? patient=null,string surf="") {
			Procedure procedure=ProcedureT.CreateProcedure(patient??_patient,code,procStat,tooth,100,procDate:date??_dateVisit,provNum:_provNum,surf:surf);
			if(note!="") {
				InsertNote(procedure,note);
			}
			return procedure;
		}

		private static void InsertNote(Procedure procedure,string note,int minutes=0) {
			ProcNotes.Insert(new ProcNote { PatNum=procedure.PatNum,ProcNum=procedure.ProcNum,UserNum=Security.CurUser.UserNum,Note=note,
				EntryDateTime=procedure.ProcDate.AddHours(10).AddMinutes(minutes) });
		}

		private Procedure NewGroupNote(string note,params Procedure[] arrayProcedures) {
			Procedure procedure=new Procedure { PatNum=arrayProcedures[0].PatNum,ProcStatus=ProcStat.EC,DateEntryC=_dateVisit,ProcDate=arrayProcedures[0].ProcDate,
				ProvNum=_provNum,CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode) };
			Procedures.Insert(procedure);
			foreach(Procedure procedureIn in arrayProcedures) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedureIn.ProcNum,GroupNum=procedure.ProcNum });
			}
			InsertNote(procedure,note);
			return procedure;
		}

		private Claim NewClaim(params Procedure[] arrayProcedures) {
			InsSub insSub=InsSubs.GetOne(PatPlans.Refresh(_patient.PatNum)[0].InsSubNum);
			Claim claim=new Claim { PatNum=_patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="W",
				DateService=_dateVisit,ProvTreat=_provNum,ProvBill=_provNum,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm) };
			Claims.Insert(claim);
			for(int i=0;i<arrayProcedures.Length;i++) {
				ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=arrayProcedures[i].ProcNum,PatNum=_patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,
					ProvNum=_provNum,Status=ClaimProcStatus.NotReceived,FeeBilled=100,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,ProcDate=arrayProcedures[i].ProcDate,
					DateCP=arrayProcedures[i].ProcDate,CodeSent=ProcedureCodes.GetStringProcCode(arrayProcedures[i].CodeNum),LineNumber=(byte)(i+1) });
			}
			return Claims.GetClaim(claim.ClaimNum);
		}

		private static string GetText(DocumentKind documentKind,DocumentSources documentSources) {
			return DocumentRequestText.Build(documentKind,documentSources.Items).Text;
		}

		private static void AssertNotIn(string text,params string[] arrayWords) {
			foreach(string word in arrayWords) {
				Assert.IsFalse(text.Contains(word,StringComparison.OrdinalIgnoreCase),word+" is in: "+text);
			}
		}

		private void AssertNamesNobody(string text) {
			AssertNotIn(text,"Namewell","Quillon");
			if(_patient.PatNum>999) {//in a new scratch database it can be a tooth's number too
				AssertNotIn(text,_patient.PatNum.ToString());
			}
			Assert.IsTrue(text.Contains("Patient: [patient name]",StringComparison.Ordinal));
		}

		private static string Describe(string code) {
			return code+" "+ProcedureCodes.GetProcCode(code).Descript;
		}
		#endregion Helpers

		#region What each is written from
		[TestMethod]
		public void AClaim_ItsProceduresTheirNotesAndFindings_AndNothingElse() {
			Procedure procedureCrown=NewProcedure("D2740",ProcStat.C,"14",note:"Old words, replaced since.");
			InsertNote(procedureCrown,"Cusp broke off.",minutes:5);
			Procedure procedureExam=NewProcedure("D0140",ProcStat.C,note:"Exam note not on the claim.");
			Procedure procedureDeleted=NewProcedure("D2950",ProcStat.C,"14",note:"Entered by mistake.");
			NewGroupNote("Buildup placed, then prepared.",procedureCrown,procedureExam);
			NewGroupNote("Another day entirely.",NewProcedure("D1110",ProcStat.C,date:_dateVisit.AddMonths(-6)));
			NewProcedure("D2391",ProcStat.Cn,"14",_dateVisit.AddDays(-9),"Painful on biting.");
			NewProcedure("D2391",ProcStat.Cn,"19",_dateVisit.AddDays(-9),"Another tooth hurts.");
			NewProcedure("D3330",ProcStat.TP,"14",note:"Planned words.");
			Patient patientOther=PatientT.CreatePatient(lName:"Elsewhere",fName:"Other");
			NewProcedure("D2391",ProcStat.Cn,"14",_dateVisit,"Of another patient.",patientOther);
			Claim claim=NewClaim(procedureCrown,procedureDeleted);
			//A claimproc that points at another patient's procedure (an old database error) brings nothing in.
			ClaimProcs.Insert(new ClaimProc { ClaimNum=claim.ClaimNum,ProcNum=NewProcedure("D2740",ProcStat.C,"3",note:"Of another patient.",patient:patientOther).ProcNum,
				PatNum=_patient.PatNum,PlanNum=claim.PlanNum,InsSubNum=claim.InsSubNum,ProvNum=_provNum });
			Procedures.Delete(procedureDeleted.ProcNum,forceDelete:true);
			DocumentSources documentSources=DocumentSourceReader.ReadForClaim(claim);
			string text=GetText(DocumentKind.ClaimNarrative,documentSources);
			CollectionAssert.AreEqual(new[] { DocumentSource.HeadingClaimProcedures,DocumentSource.HeadingNotes,DocumentSource.HeadingNotes,DocumentSource.HeadingFindings },
				documentSources.Items.Select(x => x.Heading).ToList(),text);
			StringAssert.Contains(text,"- December 8, 2026: "+Describe("D2740")+", tooth 14, completed\r\n");
			StringAssert.Contains(text,"Cusp broke off.");
			StringAssert.Contains(text,"the visit's note:\r\nBuildup placed, then prepared.");
			StringAssert.Contains(text,"- November 29, 2026: "+Describe("D2391")+", tooth 14; Painful on biting.");
			AssertNotIn(text,"replaced since","not on the claim","by mistake","Another day","Another tooth","Planned words","Of another patient","Perio readings");
			AssertNamesNobody(text);
			CollectionAssert.AreEqual(new[] { "Procedure, 12/8/2026","Procedure note, 12/8/2026","Group note, 12/8/2026","Condition, 11/29/2026" },
				documentSources.Items.Select(x => x.From).ToList());
			Assert.AreEqual(text,GetText(DocumentKind.ClaimNarrative,DocumentSourceReader.ReadForClaim(claim)),"the same each time");
			StringAssert.StartsWith(documentSources.Names.PatientName,"Quillon");
			Assert.AreEqual(Providers.GetProv(_provNum).GetFormalName(),documentSources.Names.DoctorName);
		}

		[TestMethod]
		public void APerioClaim_HasTheReadingsOfItsTeeth_FromTheExamBeforeIt() {
			void Exam(DateTime date,int depth,Patient patient) {
				long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=patient.PatNum,ExamDate=date,ProvNum=_provNum });
				void Measure(PerioSequenceType perioSequenceType,int tooth,int value,int lingual,int toothValue=-1) {
					PerioMeasures.Insert(new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,IntTooth=tooth,ToothValue=toothValue,MBvalue=value,Bvalue=value<0 ? -1 : value-1,
						DBvalue=value,MLvalue=lingual,Lvalue=-1,DLvalue=lingual });
				}
				Measure(PerioSequenceType.Probing,3,depth,depth-1);
				Measure(PerioSequenceType.GingMargin,3,2,102);
				Measure(PerioSequenceType.BleedSupPlaqCalc,3,(int)BleedingFlags.Blood,0);
				Measure(PerioSequenceType.Mobility,3,-1,-1,1);
				Measure(PerioSequenceType.Probing,12,3,3);
			}
			Exam(_dateVisit.AddMonths(-12),4,_patient);
			Exam(_dateVisit.AddDays(-7),6,_patient);
			Exam(_dateVisit.AddMonths(3),9,_patient);
			Exam(_dateVisit.AddDays(-1),8,PatientT.CreatePatient());
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode("D4341");
			procedureCode.TreatArea=TreatmentArea.Quad;
			ProcedureCodes.Update(procedureCode);
			ProcedureCodes.RefreshCache();
			string text=GetText(DocumentKind.ClaimNarrative,DocumentSourceReader.ReadForClaim(NewClaim(NewProcedure("D4341",ProcStat.C,surf:"UR"))));
			StringAssert.Contains(text,", quadrant UR, completed");
			StringAssert.Contains(text,"Exam of December 1, 2026, in millimetres, facial / lingual, each mesial, middle, distal:\r\n"
				+"Tooth 3: probing depths 6 5 6 / 5 - 5; recession 2 1 2 / 0 - 0; bleeding on probing; mobility 1\r\n");
			AssertNotIn(text,"Tooth 12","probing depths 4","probing depths 9","probing depths 8");
			AssertNotIn(GetText(DocumentKind.ClaimNarrative,DocumentSourceReader.ReadForClaim(NewClaim(NewProcedure("D2740",ProcStat.C,"3")))),"probing depths");
		}

		private RefAttach NewReferral(string note,long procNum=0) {
			Referral referral=new Referral { LName="Placeholder",FName="Morgan",IsDoctor=true,Specialty=Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true)[0].DefNum,
				EMail="morgan.placeholder@example.com",Address="22 Fixture Lane",Address2="",City="Exampleville",ST="WA",Zip="00000" };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			RefAttach refAttach=new RefAttach { ReferralNum=referral.ReferralNum,PatNum=_patient.PatNum,RefType=ReferralType.RefTo,RefDate=_dateVisit,Note=note,ProcNum=procNum,ProvNum=_provNum };
			RefAttaches.Insert(refAttach);
			return refAttach;
		}

		[TestMethod]
		public void AReferral_TheVisitOfItsDay_AndTheTeethReferred() {
			Procedure procedureExam=NewProcedure("D0140",ProcStat.C,date:_dateVisit.AddDays(-2));
			NewGroupNote("Tooth 30 aches at night.",procedureExam);
			NewGroupNote("After the referral.",NewProcedure("D0140",ProcStat.C,date:_dateVisit.AddDays(1)));
			NewProcedure("D2740",ProcStat.TP,"30");
			NewProcedure("D2392",ProcStat.TP,"19");
			NewProcedure("D2391",ProcStat.Cn,"30",note:"Deep decay.");
			NewProcedure("D2391",ProcStat.Cn,"3",note:"Small decay.");
			string text=GetText(DocumentKind.ReferralLetter,DocumentSourceReader.ReadForReferral(NewReferral("evaluate #30 for root canal treatment")));
			StringAssert.Contains(text,"Referred on December 8, 2026 to a specialist ("+Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true)[0].ItemName+")\r\nReason: evaluate #30");
			StringAssert.Contains(text,"Tooth 30 aches at night.");
			StringAssert.Contains(text,"Deep decay.");
			StringAssert.Contains(text,"Planned treatment\r\n- "+Describe("D2740")+", tooth 30");
			AssertNotIn(text,"After the referral","tooth 19","Small decay","Placeholder","Morgan");
			AssertNamesNobody(text);
			text=GetText(DocumentKind.ReferralLetter,DocumentSourceReader.ReadForReferral(NewReferral("second opinion")));
			StringAssert.Contains(text,"tooth 19","with no tooth named, every plan is offered");
			StringAssert.Contains(text,"Small decay.");
		}

		[TestMethod]
		public void AVisit_WhatWasDone_WhatIsPlanned_TheNextAppointment() {
			Procedure procedure=NewProcedure("D7140",ProcStat.C,"17");
			NewProcedure("D0140",ProcStat.C);
			NewProcedure("D1110",ProcStat.C,date:_dateVisit.AddMonths(-6),note:"Of the visit before.");
			NewGroupNote("Extracted under local anesthetic.",procedure);
			NewProcedure("D2392",ProcStat.TP,"19",surf:"MO");
			NewProcedure("D2391",ProcStat.TPi,"20");
			NewProcedure("D2391",ProcStat.Cn,"21",note:"A finding, not said to the patient.");
			Appointment appointment=AppointmentT.CreateAppointment(_patient.PatNum,DateTime.Today.AddDays(20).AddHours(10),0,_provNum);
			AppointmentT.CreateAppointment(PatientT.CreatePatient().PatNum,DateTime.Today.AddDays(1).AddHours(9),0,_provNum);
			DocumentSources documentSources=DocumentSourceReader.ReadForVisit(_patient.PatNum,_dateVisit);
			string text=GetText(DocumentKind.VisitSummary,documentSources);
			StringAssert.Contains(text,Describe("D7140")+", tooth 17, completed");
			StringAssert.Contains(text,"Extracted under local anesthetic.");
			StringAssert.Contains(text,"Planned treatment\r\n- "+Describe("D2392")+", tooth 19");
			StringAssert.Contains(text,"Next appointment\r\n- "+appointment.AptDateTime.ToString("dddd, MMMM d, yyyy",System.Globalization.CultureInfo.InvariantCulture)+", 10:00 AM");
			AssertNotIn(text,"visit before","tooth 20","A finding");
			AssertNamesNobody(text);
			CollectionAssert.AreEquivalent(new[] { "D0140","D7140" },documentSources.Codes.Select(x => x.ProcCode).ToList());
			StringAssert.StartsWith(documentSources.Names.PatientName,"Quillon");
			Assert.IsFalse(documentSources.Names.PatientName.Contains("Namewell",StringComparison.Ordinal),"the summary speaks to the patient");
			CollectionAssert.AreEqual(new[] { _dateVisit,_dateVisit.AddMonths(-6) },DocumentSourceReader.GetVisitDates(_patient.PatNum));
			Assert.AreEqual(0,DocumentSourceReader.ReadForVisit(PatientT.CreatePatient().PatNum,_dateVisit).Items.Count);
		}

		[TestMethod]
		public void TeethInANote_AreFoundAsStaffWriteThem() {
			CollectionAssert.AreEqual(new[] { "30","14","A" },DocumentSourceReader.FindTeeth("eval #30, tooth 14 and # a; 3 visits, tooth 45, #30",ToothNumberingNomenclature.Universal));
			CollectionAssert.AreEqual(new[] { "19" },DocumentSourceReader.FindTeeth("tooth 36",ToothNumberingNomenclature.FDI));
			Assert.AreEqual(0,DocumentSourceReader.FindTeeth(null,ToothNumberingNomenclature.Universal).Count);
		}
		#endregion What each is written from

		#region The practice's own aftercare
		[TestMethod]
		public void AnAftercareText_IsKeptForItsCodes_LoggedWithoutItsWords_AndTakenAway() {
			NewProcedure("D7140",ProcStat.C,"17");
			NewProcedure("D0140",ProcStat.C);
			long codeNum=ProcedureCodes.GetCodeNum("D7140");
			const string words="Bite on the gauze.\r\n\r\n\"No\" straw; caf\u00e9 later.";
			AftercareTexts.Save(new AftercareText(new[] { codeNum },words));
			Assert.AreEqual(words,DocumentSourceReader.ReadForVisit(_patient.PatNum,_dateVisit).AftercareTexts.Single().Text,"word for word, a new line too");
			string log=Fb2Db.Scalar("SELECT GROUP_CONCAT(LogText) FROM securitylog WHERE LogText LIKE '%aftercare%'");
			StringAssert.Contains(log,"D7140");
			AssertNotIn(log,"gauze");
			AftercareTexts.Remove(new[] { codeNum });
			Assert.AreEqual(0,DocumentSourceReader.ReadForVisit(_patient.PatNum,_dateVisit).AftercareTexts.Count);
			Fb2Db.LogInWith(EnumPermType.ChartModule);
			Assert.ThrowsExactly<ApplicationException>(() => AftercareTexts.Save(new AftercareText(new[] { codeNum },words)),"the practice's setup takes its permission");
		}
		#endregion The practice's own aftercare

		#region What the buttons do
		private static Sheet Roundtrip(Sheet sheet) {
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM sheet WHERE PatNum="+sheet.PatNum),"nothing is saved by making it");
			return sheet;
		}

		[TestMethod]
		public void ALetter_IsThePracticesLetterWithTheText_NothingInItReadAsAField() {
			StaRunner.Run(() => {
				RefAttach refAttach=NewReferral("evaluate #30");
				string text="Thank you for seeing them. [nameL] [referral.nameFL]\r\n\r\n"+string.Join("\r\n\r\n",Enumerable.Range(1,60).Select(x => "Paragraph "+x+" of a long letter."));
				Sheet sheet=Roundtrip(DocumentWindows.MakeLetter(refAttach,text));
				Assert.AreEqual(SheetTypeEnum.ReferralLetter,sheet.SheetType);
				List<string> listValues=sheet.SheetFields.Select(x => x.FieldValue).ToList();
				CollectionAssert.Contains(listValues,text,"as it was written");
				CollectionAssert.Contains(listValues,"Dear Morgan:");
				CollectionAssert.DoesNotContain(listValues,"letter text");
				byte[] arrayPdf=DocumentWindows.MakePdf(sheet);
				Assert.AreEqual("%PDF",Encoding.ASCII.GetString(arrayPdf,0,4));
				string? folder=Environment.GetEnvironmentVariable("OPMS_DOCUMENTS_PDF");
				if(!string.IsNullOrEmpty(folder)) {//to look at
					Directory.CreateDirectory(folder);
					File.WriteAllBytes(Path.Combine(folder,"letter-long.pdf"),arrayPdf);
				}
			});
		}

		[TestMethod]
		public void ASummary_IsAPageForThePatient_TheEmailUnsent_ThePdfFiledOnlyWhenAsked() {
			StaRunner.Run(() => {
				Patient patientOld=_patient.Copy();
				_patient.Email="quillon@example.com";
				Patients.Update(_patient,patientOld);
				const string text="We took out tooth 17.\r\n\r\nAftercare\r\nBite on the gauze.";
				Sheet sheet=Roundtrip(DocumentWindows.MakeSummary(_patient.PatNum,text));
				Assert.IsTrue(sheet.SheetFields.Any(x => x.FieldValue==text));
				Assert.AreEqual("Visit Summary",sheet.Description);
				EmailMessage emailMessage=DocumentWindows.MakeEmail(_patient,text,_dateVisit,EmailAddresses.GetNewEmailDefault(Security.CurUser.UserNum,0));
				Assert.AreEqual("quillon@example.com",emailMessage.ToAddress);
				Assert.AreEqual(text,emailMessage.BodyText);
				Assert.AreEqual(_patient.PatNum,emailMessage.PatNum);
				string? folder=Environment.GetEnvironmentVariable("OPMS_DOCUMENTS_PDF");
				if(!string.IsNullOrEmpty(folder)) {//to look at
					Directory.CreateDirectory(folder);
					File.WriteAllBytes(Path.Combine(folder,"summary.pdf"),DocumentWindows.MakePdf(DocumentWindows.MakeSummary(_patient.PatNum,
						"Your visit on Tuesday, December 8, 2026\r\n\r\nQuillon, today we took out tooth 17. It could not be saved.\r\n\r\n"+text)));
				}
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM emailmessage WHERE PatNum="+_patient.PatNum));
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM document WHERE PatNum="+_patient.PatNum));
				DataStorageType dataStorageTypeBefore=PrefC.AtoZfolderUsed;
				Prefs.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
				Cache.Refresh(InvalidType.Prefs);
				try {
					long defNumCategory=Defs.GetDefsForCategory(DefCat.ImageCats,true)[0].DefNum;
					Document document=Documents.GetByNum(DocumentWindows.File(sheet,_patient.PatNum,"Visit summary, 12/8/2026",defNumCategory).DocNum);
					Assert.AreEqual("Visit summary, 12/8/2026",document.Description);
					Assert.AreEqual(defNumCategory,document.DocCategory);
					Assert.AreEqual(".pdf",Path.GetExtension(document.FileName));
				}
				finally {
					Prefs.UpdateInt(PrefName.AtoZfolderUsed,(int)dataStorageTypeBefore);
					Cache.Refresh(InvalidType.Prefs);
				}
			});
		}
		#endregion What the buttons do

		#region Visit summaries
		[TestMethod]
		public void TwoVisitsOfAPatient_AreTwoWindows_EachNamedByItsDay() {
			StaRunner.Run(() => {
				using Form formMain=new Form();
				using DocumentStage documentStage=new DocumentStage(formMain);
				DateTime dateBefore=_dateVisit.AddMonths(-6);
				NewProcedure("D7140",ProcStat.C,"17");
				NewProcedure("D1110",ProcStat.C,date:dateBefore);
				documentStage.Windows.WriteVisitSummary(_patient.PatNum);//from the Chart: the last visit
				FrmDocumentDraft frmLast=documentStage.FindVisitSummary(_patient.PatNum,_dateVisit)!;
				Assert.IsNull(documentStage.FindVisitSummary(_patient.PatNum,dateBefore));
				documentStage.Windows.WriteVisitSummary(_patient.PatNum,dateBefore.AddHours(9),77);//from that day's Edit Appointment
				FrmDocumentDraft frmBefore=documentStage.FindVisitSummary(_patient.PatNum,dateBefore)!;
				Assert.AreNotSame(frmLast,frmBefore);
				StringAssert.StartsWith(frmBefore.Text,"Visit Summary, "+dateBefore.ToString("d")+" - Quillon");
				StringAssert.StartsWith(frmLast.Text,"Visit Summary, "+_dateVisit.ToString("d")+" - Quillon");
				documentStage.Windows.WriteVisitSummary(_patient.PatNum,_dateVisit.AddHours(9));
				Assert.AreSame(frmLast,documentStage.FindVisitSummary(_patient.PatNum,_dateVisit),"the same visit's comes forward");
				Assert.AreSame(frmLast,documentStage.FindVisitSummary(_patient.PatNum,default));
				//Another day chosen in a window: it is that day's then.
				frmLast.CloseNow();
				frmBefore.Draft.SetVisit(_dateVisit);
				Assert.AreSame(frmBefore,documentStage.FindVisitSummary(_patient.PatNum,_dateVisit));
				StringAssert.StartsWith(frmBefore.Text,"Visit Summary, "+_dateVisit.ToString("d"));
				Assert.IsNull(documentStage.FindVisitSummary(PatientT.CreatePatient().PatNum,_dateVisit));
			});
		}

		[TestMethod]
		public void EditAppointment_SaysThatASummaryNeedsANewerApi_ToThoseWhoMayReadTheChart() {
			StaRunner.Run(() => {
				using Form formMain=new Form();
				using DocumentStage documentStage=new DocumentStage(formMain,hasAftercare:false);
				Appointment appointment=AppointmentT.CreateAppointment(_patient.PatNum,_dateVisit.AddHours(10),0,_provNum);
				void Check(bool isThere,DocumentStage documentStageUsed,bool isWritable) {
					FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum) { FuncDocumentWindows=() => documentStageUsed.Windows };
					typeof(FormApptEdit).GetMethod("VisitSummary_Load",FLAGS)!.Invoke(formApptEdit,null);//all of Load needs the practice's whole setup, and Dispose needs Load
					Assert.AreEqual(isThere,FindControl(formApptEdit,"butVisitSummary")!=null);
					Assert.AreEqual(isWritable,FindControl(formApptEdit,"butVisitSummary")?.Enabled??false);
					Assert.AreEqual(isThere && !isWritable ? DocumentDraftTexts.SummaryNeedsNewerApiShort : "",FindControl(formApptEdit,"labelVisitSummary")?.Text??"");
				}
				Check(isThere:true,documentStage,isWritable:false);
				Fb2Db.LogInWith(EnumPermType.AppointmentEdit);
				Check(isThere:false,documentStage,isWritable:false);
				Fb2Db.LogInWith(EnumPermType.AppointmentEdit,EnumPermType.ChartModule);
				using DocumentStage documentStageNewer=new DocumentStage(formMain);
				Check(isThere:true,documentStageNewer,isWritable:true);
			});
		}
		#endregion Visit summaries

		#region Edit Claim
		private FormClaimEdit OpenClaim(Claim claim,DocumentStage documentStage) {
			FormOpenDental.PatNumCur=_patient.PatNum;
			FormClaimEdit formClaimEdit=new FormClaimEdit(claim,_patient,Patients.GetFamily(_patient.PatNum)) { IsNew=false,StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,Opacity=0,
				FuncDocumentWindows=() => documentStage.Windows };
			formClaimEdit.Show();
			Application.DoEvents();
			return formClaimEdit;
		}

		private static T Call<T>(FormClaimEdit formClaimEdit,string name,params object[] arrayArgs) {
			return (T)typeof(FormClaimEdit).GetMethod(name,FLAGS)!.Invoke(formClaimEdit,arrayArgs)!;
		}

		private static Control? FindControl(Control control,string name) {
			return control.Controls.Find(name,searchAllChildren:true).FirstOrDefault();
		}

		private static void CloseQuietly(FormClaimEdit formClaimEdit) {
			typeof(FormClaimEdit).GetField("_isClosingWithoutQuestion",FLAGS)!.SetValue(formClaimEdit,true);
			formClaimEdit.Close();
			formClaimEdit.Dispose();
		}

		[TestMethod]
		public void EditClaim_TheNarrativeGoesIntoTheNoteOnTheScreen_AndTheClaimWaitsForAnOpenOne() {
			StaRunner.Run(() => {
				using Form formMain=new Form();
				using DocumentStage documentStage=new DocumentStage(formMain);
				Claim claim=NewClaim(NewProcedure("D2740",ProcStat.C,"14",note:"Cusp broke off."));
				FormClaimEdit formClaimEdit=OpenClaim(claim,documentStage);
				try {
					Control butNarrative=FindControl(formClaimEdit,"butNarrative")!;
					Assert.IsTrue(butNarrative.Enabled);
					Assert.IsTrue(Call<bool>(formClaimEdit,"Narrative_CanClose"),"no narrative is open");
					Call<object>(formClaimEdit,"butNarrative_Click",new object?[] { null,EventArgs.Empty }!);
					FrmDocumentDraft frmDocumentDraft=documentStage.Windows.FindNarrative(claim.ClaimNum)!;
					Assert.AreEqual(DocumentDraftState.Choosing,frmDocumentDraft.Draft.State);
					StringAssert.Contains(frmDocumentDraft.Draft.TextSources,"Cusp broke off.");
					DocumentStage.SetWritten(frmDocumentDraft.Draft,"The cusp broke off.");
					Assert.IsFalse(Call<bool>(formClaimEdit,"Narrative_CanClose"),"saving, sending and closing wait for it");
					Assert.IsTrue(frmDocumentDraft.Press(FrmDocumentDraft.TextPutInNote));
					Assert.IsNull(documentStage.Windows.FindNarrative(claim.ClaimNum),"it did its work");
					Assert.AreEqual("The cusp broke off.",FindControl(formClaimEdit,"textNote")!.Text);
					Assert.AreEqual("",Claims.GetClaim(claim.ClaimNum).ClaimNote,"the claim's own Save saves it");
					Assert.IsTrue(Call<bool>(formClaimEdit,"Narrative_CanClose"));
					//One that was copied for another window holds nothing up, until it is changed.
					Call<object>(formClaimEdit,"butNarrative_Click",new object?[] { null,EventArgs.Empty }!);
					frmDocumentDraft=documentStage.Windows.FindNarrative(claim.ClaimNum)!;
					DocumentStage.SetWritten(frmDocumentDraft.Draft,"The cusp broke off.");
					frmDocumentDraft.Draft.MarkUsed();
					frmDocumentDraft.Draft.SetMain("The whole cusp broke off.");
					Assert.IsFalse(Call<bool>(formClaimEdit,"Narrative_CanClose"));
					frmDocumentDraft.Draft.MarkUsed();
					Assert.IsTrue(Call<bool>(formClaimEdit,"Narrative_CanClose"));
					Assert.IsNull(documentStage.Windows.FindNarrative(claim.ClaimNum),"it goes with the claim");
					//An open one with no text goes with the claim.
					Call<object>(formClaimEdit,"butNarrative_Click",new object?[] { null,EventArgs.Empty }!);
					Assert.IsNotNull(documentStage.Windows.FindNarrative(claim.ClaimNum));
				}
				finally {
					CloseQuietly(formClaimEdit);
				}
				Assert.IsNull(documentStage.Windows.FindNarrative(claim.ClaimNum));
			});
		}

		[TestMethod]
		public void EditClaim_TheNarrativeIsAttachedAsAttachFilesAttachesAText() {
			StaRunner.Run(() => {
				string folder=Path.Combine(Path.GetTempPath(),"OpmsDocumentAtoZ"+Guid.NewGuid().ToString("N"));
				Directory.CreateDirectory(Path.Combine(folder,"A"));//as an images folder has
				string pathBefore=PrefC.GetString(PrefName.DocPath);
				Prefs.UpdateString(PrefName.DocPath,folder);
				Cache.Refresh(InvalidType.Prefs);
				using Form formMain=new Form();
				using DocumentStage documentStage=new DocumentStage(formMain);
				Claim claim=NewClaim(NewProcedure("D2740",ProcStat.C,"14"));
				FormClaimEdit formClaimEdit=OpenClaim(claim,documentStage);
				try {
					//Not the OpenPMS API's connection, which gets the pages as pictures (PdfLibraryTests).
					typeof(FormClaimEdit).GetField("_clearinghouse",FLAGS)!.SetValue(formClaimEdit,new Clearinghouse());
					DocumentUseResult documentUseResult=Call<DocumentUseResult>(formClaimEdit,"Narrative_Attach","The cusp broke off.\r\n\r\n"+new string('x',600));
					Assert.IsTrue(documentUseResult.IsUsed,documentUseResult.Message);
					ClaimAttach claimAttach=((Claim)typeof(FormClaimEdit).GetField("_claim",FLAGS)!.GetValue(formClaimEdit)!).Attachments.Single();
					Assert.AreEqual("Narrative.pdf",claimAttach.DisplayedFileName);
					Assert.IsTrue(Directory.GetFiles(folder,claimAttach.ActualFileName,SearchOption.AllDirectories).Length==1);
					Assert.IsTrue(((OpenPmsDental.UI.CheckBox)FindControl(formClaimEdit,"checkAttachNarrative")!).Checked);
					Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM claimattach WHERE ClaimNum="+claim.ClaimNum),"the claim's own Save saves it");
				}
				finally {
					CloseQuietly(formClaimEdit);
					Prefs.UpdateString(PrefName.DocPath,pathBefore);
					Cache.Refresh(InvalidType.Prefs);
					Directory.Delete(folder,recursive:true);
				}
			});
		}

		[TestMethod]
		public void EditClaim_NoButtonWithDraftsOff_AndNoneThatWorksOnAClaimThatCannotBeChanged() {
			StaRunner.Run(() => {
				using Form formMain=new Form();
				Claim claim=NewClaim(NewProcedure("D2740",ProcStat.C,"14"));
				using(DocumentStage documentStageOff=new DocumentStage(formMain,areDraftsOn:false)) {
					FormClaimEdit formClaimEdit=OpenClaim(claim,documentStageOff);
					Assert.IsNull(FindControl(formClaimEdit,"butNarrative"));
					CloseQuietly(formClaimEdit);
				}
				using DocumentStage documentStage=new DocumentStage(formMain);
				Userod userodOther=Fb2Db.LogInWith(EnumPermType.ClaimView);
				Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claim.ClaimNum,userodOther.UserNum,"FRONT-2",5));
				Fb2Db.LogInWith(EnumPermType.ClaimView,EnumPermType.ClaimSentEdit,EnumPermType.ChartModule);
				FormClaimEdit formClaimEditLocked=OpenClaim(claim,documentStage);
				try {
					Assert.IsFalse(FindControl(formClaimEditLocked,"butNarrative")!.Enabled,"someone else has the claim");
					Assert.AreNotEqual("",Call<string>(formClaimEditLocked,"Narrative_SetNote","late words"));
					Assert.IsFalse(Call<DocumentUseResult>(formClaimEditLocked,"Narrative_Attach","late words").IsUsed);
					Assert.AreEqual("",FindControl(formClaimEditLocked,"textNote")!.Text);
				}
				finally {
					CloseQuietly(formClaimEditLocked);
					RecordLocks.Release(RecordLocks.TYPE_CLAIM,claim.ClaimNum,userodOther.UserNum,"FRONT-2");
				}
			});
		}

		[TestMethod]
		public void WithoutTheChartsPermission_NoDocumentOpens() {
			StaRunner.Run(() => {
				using Form formMain=new Form();
				using DocumentStage documentStage=new DocumentStage(formMain);
				Fb2Db.LogInWith(EnumPermType.ClaimView);
				Claim claim=NewClaim(NewProcedure("D2740",ProcStat.C,"14"));
				try {
					documentStage.Windows.WriteNarrative(new DocumentNarrative(claim,ClaimNoteRoom.For(claim,null,EnumClaimMedType.Dental,null),formMain));
				}
				catch(Exception ex) when(ODBuild.IsUnitTest) {
					Assert.IsNotNull(ex,"a message box in a unit test throws");
				}
				Assert.IsNull(documentStage.Windows.FindNarrative(claim.ClaimNum));
			});
		}
		#endregion Edit Claim
	}
}
