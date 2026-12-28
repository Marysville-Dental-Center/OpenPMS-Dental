// Database tests for the patient and family bugs fixed on 2026-12-22 (docs/specs/api-patients.md, section 9; docs/port-notes/BUGS-PATIENTS.md), on
// a scratch database (see ScratchDb): notes and referrals keep what another computer saved, Deceased keeps the appointments of a refused save,
// new family members, clones, imports and the Patient Status tool keep the e-mail rule, popups follow their families. Synthetic rows only.
// Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BAUDITTests {
	[TestClass]
	public partial class PatientSavesDbTests {
		private static readonly string DB_NAME=ScratchDb.NewName();
		private static string? _skipReason;
		private static int _counter;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				ScratchDb.DropStale();
				ScratchDb.Create(DB_NAME);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			try {
				ScratchDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//No server: nothing was made. The name is unique to this run, and a later run drops it once it is stale.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(DB_NAME);
			Security.CurUser=new Userod { UserNum=1,UserName="baudittest" };
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
		}

		#region Helpers
		private static string NewEmail() {
			return "synthetic"+(++_counter).ToString(CultureInfo.InvariantCulture)+"@example.com";
		}

		private static Patient AddPatient(long guarantor=0,long superFamily=0,string email="",PatientStatus patientStatus=PatientStatus.Patient) {
			Patient patient=new Patient {
				LName="Saves"+(++_counter).ToString("000",CultureInfo.InvariantCulture),FName="Synthetic",PatStatus=patientStatus,Email=email,
				Birthdate=new DateTime(1980,1,1),HmPhone="(503)555-0101",WirelessPhone="(503)555-0102",WkPhone="(503)555-0103",
			};
			Patients.Insert(patient,false);
			Patient patientOld=patient.Copy();
			patient.Guarantor=guarantor==0 ? patient.PatNum : guarantor;
			patient.SuperFamily=superFamily==-1 ? patient.PatNum : superFamily;
			Patients.Update(patient,patientOld);
			return Patients.GetPat(patient.PatNum);
		}

		private static string Scalar(string command) {
			return DataCore.GetScalar(command);
		}

		private static long AddFutureAppointment(long patNum,int daysAhead) {
			Appointment appointment=new Appointment { PatNum=patNum,AptStatus=ApptStatus.Scheduled,AptDateTime=DateTime.Today.AddDays(daysAhead).AddHours(10),
				Pattern="/XX/" };
			return OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(appointment);
		}

		private static void SaveLikeEditPatient(Patient patient,Patient patientOld,List<long>? listAptNumsToDelete=null) {
			PatientNote patientNote=PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
			EhrPatient ehrPatient=EhrPatients.Refresh(patient.PatNum);
			Patients.SavePatientEdit(Security.CurUser,patient,patientOld,patientNote,patientNote.Copy(),ehrPatient,ehrPatient.Clone(),
				Patients.GetFamily(patient.PatNum),false,false,false,false,false,false,false,false,null,0,new List<PatientRace>(),null,listAptNumsToDelete);
		}

		private static long AddPopup(long patNum,EnumPopupLevel popupLevel,string description) {
			return Popups.Insert(new Popup { PatNum=patNum,PopupLevel=popupLevel,Description=description });
		}
		#endregion Helpers

		#region 1: one row, several windows
		[TestMethod]
		public void Note_ASaveOfOneField_KeepsWhatOthersSavedMeanwhile() {
			Patient guarantor=AddPatient();
			Patient member=AddPatient(guarantor.PatNum);
			PatientNotes.Refresh(member.PatNum,guarantor.PatNum);
			DataCore.NonQ("UPDATE patientnote SET Medical='old summary',Treatment='old treatment' WHERE PatNum="+POut.Long(member.PatNum));
			PatientNote patientNote=PatientNotes.Refresh(member.PatNum,guarantor.PatNum);//the module reads the row
			//Another computer saves the other fields.
			DataCore.NonQ("UPDATE patientnote SET Medical='new summary',Treatment='new treatment',UserNumOrthoLocked=7 WHERE PatNum="+POut.Long(member.PatNum));
			DataCore.NonQ("UPDATE patientnote SET Medical='guarantor summary' WHERE PatNum="+POut.Long(guarantor.PatNum));
			PatientNote patientNoteOld=patientNote.Copy();
			patientNote.FamFinancial="Pays on Fridays";
			PatientNotes.Update(patientNote,patientNoteOld,guarantor.PatNum);
			PatientNote patientNoteDb=PatientNotes.Refresh(member.PatNum,guarantor.PatNum);
			Assert.AreEqual("new summary",patientNoteDb.Medical);
			Assert.AreEqual("new treatment",patientNoteDb.Treatment);
			Assert.AreEqual(7L,patientNoteDb.UserNumOrthoLocked,"The ortho chart stays locked.");
			Assert.AreEqual("Pays on Fridays",patientNoteDb.FamFinancial);
			Assert.AreEqual("Pays on Fridays",Scalar("SELECT FamFinancial FROM patientnote WHERE PatNum="+POut.Long(guarantor.PatNum)));
			Assert.AreEqual("guarantor summary",Scalar("SELECT Medical FROM patientnote WHERE PatNum="+POut.Long(guarantor.PatNum)));
		}

		[TestMethod]
		public void Note_AMembersSave_KeepsTheFamilysNewerFinancialNote() {
			Patient guarantor=AddPatient();
			Patient member=AddPatient(guarantor.PatNum);
			PatientNote patientNote=PatientNotes.Refresh(member.PatNum,guarantor.PatNum);
			DataCore.NonQ("UPDATE patientnote SET FamFinancial='Newer note' WHERE PatNum="+POut.Long(guarantor.PatNum));
			PatientNote patientNoteOld=patientNote.Copy();
			patientNote.Treatment="Crown next";
			PatientNotes.Update(patientNote,patientNoteOld,guarantor.PatNum);
			PatientNote patientNoteDb=PatientNotes.Refresh(member.PatNum,guarantor.PatNum);
			Assert.AreEqual("Newer note",patientNoteDb.FamFinancial);
			Assert.AreEqual("Crown next",patientNoteDb.Treatment);
		}

		[TestMethod]
		public void Note_LineEndsOfATextBox_AreNoChange() {
			Patient patient=AddPatient();
			PatientNote patientNote=PatientNotes.Refresh(patient.PatNum,patient.PatNum);
			patientNote.Medical="line one\r\nline two";
			PatientNote patientNoteOld=patientNote.Copy();
			DataCore.NonQ("UPDATE patientnote SET Medical='newer' WHERE PatNum="+POut.Long(patient.PatNum));
			patientNote.Medical="line one\nline two";
			PatientNotes.Update(patientNote,patientNoteOld,patient.PatNum);
			Assert.AreEqual("newer",Scalar("SELECT Medical FROM patientnote WHERE PatNum="+POut.Long(patient.PatNum)));
		}

		[TestMethod]
		public void Note_NoGuarantorYet_MakesNoRowForPatientZero() {
			Patient patient=AddPatient();
			PatientNotes.Refresh(patient.PatNum,0);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM patientnote WHERE PatNum=0"));
		}

		[TestMethod]
		public void EhrPatient_EditPatientsSave_KeepsTheVaccineAnswer() {
			Patient patient=AddPatient();
			EhrPatient ehrPatient=EhrPatients.Refresh(patient.PatNum);
			EhrPatient ehrPatientOld=ehrPatient.Clone();
			DataCore.NonQ("UPDATE ehrpatient SET VacShareOk="+POut.Int((int)YN.Yes)+" WHERE PatNum="+POut.Long(patient.PatNum));
			ehrPatient.MedicaidState="OR";
			EhrPatients.Update(ehrPatient,ehrPatientOld);
			EhrPatient ehrPatientDb=EhrPatients.Refresh(patient.PatNum);
			Assert.AreEqual(YN.Yes,ehrPatientDb.VacShareOk);
			Assert.AreEqual("OR",ehrPatientDb.MedicaidState);
		}
		#endregion

		#region 2: Deceased and the future appointments
		[TestMethod]
		public void Deceased_ARefusedSave_KeepsTheAppointments_ASavedOneDeletesThoseAgreed() {
			string email=NewEmail();
			AddPatient(email:email);
			Patient patientOld=AddPatient();
			long aptNumAgreed=AddFutureAppointment(patientOld.PatNum,10);
			long aptNumMadeLater=AddFutureAppointment(patientOld.PatNum,20);
			List<long> listAptNums=new List<long> { aptNumAgreed };
			Patient patient=patientOld.Copy();
			patient.PatStatus=PatientStatus.Deceased;
			patient.Email=email;//refused by the database: another patient's chart has it
			Assert.ThrowsExactly<ODException>(() => SaveLikeEditPatient(patient,patientOld,listAptNums));
			Assert.AreEqual(2,Appointments.GetFutureSchedApts(patientOld.PatNum).Count);
			patient.Email="";
			SaveLikeEditPatient(patient,patientOld,listAptNums);
			Assert.AreEqual(PatientStatus.Deceased,Patients.GetPat(patientOld.PatNum).PatStatus);
			CollectionAssert.AreEqual(new[] { aptNumMadeLater },Appointments.GetFutureSchedApts(patientOld.PatNum).Select(x => x.AptNum).ToArray(),
				"Only the appointments staff were shown are deleted.");
		}

		[TestMethod]
		public void Deceased_ByAutomation_ARefusedChange_KeepsTheAppointments() {
			string email=NewEmail();
			AddPatient(email:email);
			Patient patient=AddPatient(email:email,patientStatus:PatientStatus.Archived);
			AddFutureAppointment(patient.PatNum,10);
			Automations.Insert(new Automation { Description="Synthetic",Autotrigger=EnumAutomationTrigger.BillingTypeSet,ProcCodes="",MessageContent="",
				AutoAction=AutomationAction.ChangePatStatus,PatStatus=PatientStatus.Deceased });
			Automations.RefreshCache();
			AutomationConditions.RefreshCache();
			List<string> listMessages=new List<string>();
			try {
				Automations.Trigger<string>(EnumAutomationTrigger.BillingTypeSet,null,patient.PatNum,
					new Dictionary<long,Dictionary<long,DateTime>>(),x => listMessages.Add(x),(message,title) => true,null,null,null);
			}
			finally {
				DataCore.NonQ("DELETE FROM automation");
				Automations.RefreshCache();
			}
			Assert.AreEqual(PatientStatus.Archived,Patients.GetPat(patient.PatNum).PatStatus);
			Assert.AreEqual(1,Appointments.GetFutureSchedApts(patient.PatNum).Count);
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],"already on another patient's chart");
		}
		#endregion

		#region 3 to 7: new members and the e-mail rule
		[TestMethod]
		public void NewFamilyMember_IsInTheFamily_WithThePhonesAndWithoutTheEmail() {
			Patient guarantor=AddPatient(superFamily:-1,email:NewEmail());
			Patient member=Patients.GetNewFamilyMember(guarantor,guarantor,isPriProvLeftToSelect:true);
			Patients.Insert(member,false);
			member=Patients.GetPat(member.PatNum);
			Assert.AreEqual("",member.Email);
			Assert.AreEqual("(503)555-0102",member.WirelessPhone);
			Assert.AreEqual(guarantor.PatNum,member.Guarantor);
			Assert.AreEqual(guarantor.PatNum,member.SuperFamily);
			Assert.AreEqual(PatientStatus.Deleted,member.PatStatus,"Until Edit Patient saves it.");
			Assert.AreEqual(0L,member.PriProv);
			Patient memberSaved=member.Copy();
			memberSaved.PatStatus=PatientStatus.Patient;
			memberSaved.FName="Added";
			SaveLikeEditPatient(memberSaved,member);
			Assert.AreEqual(2,Patients.GetFamily(guarantor.PatNum).ListPats.Length);
		}

		[TestMethod]
		public void Clone_OfAPatientWithAnEmail_IsMadeAndSynchronized_WithoutTheEmail() {
			Patient patient=AddPatient(email:NewEmail());
			Patient clone=Patients.CreateCloneAndSynch(patient,primaryProvNum:1);
			clone=Patients.GetPat(clone.PatNum);
			Assert.AreEqual("",clone.Email);
			Assert.AreEqual("(503)555-0101",clone.HmPhone,"The other demographics are copied.");
			Patient patientOld=patient.Copy();
			patient.City="Testville";
			Patients.Update(patient,patientOld);
			Patients.SynchClonesWithPatient(patient);
			Assert.AreEqual("Testville",Patients.GetPat(clone.PatNum).City);
			Assert.AreNotEqual("",Patients.GetPat(patient.PatNum).Email,"The patient keeps the address.");
		}

		[TestMethod]
		public void Clone_ArchivedWithTheSameEmail_ComesBackWithoutIt() {
			string email=NewEmail();
			Patient patient=AddPatient(email:email);
			Patient clone=AddPatient(email:email,patientStatus:PatientStatus.Archived);
			Patients.SynchCloneWithPatient(patient,clone);
			clone=Patients.GetPat(clone.PatNum);
			Assert.AreEqual(PatientStatus.Patient,clone.PatStatus);
			Assert.AreEqual("",clone.Email);
			Assert.AreEqual(email,Patients.GetPat(patient.PatNum).Email);
		}

		[TestMethod]
		public void EFormAutoImport_AnotherPatientsEmail_IsLeftOut_TheRestIsImported() {
			string email=NewEmail();
			AddPatient(email:email);
			Patient patient=AddPatient();
			EForm eForm=new EForm { PatNum=patient.PatNum,Description="Synthetic form",ListEFormFields=new List<EFormField> {
				new EFormField { DbLink="Email",ValueString=email,ValueLabel="Email",FieldType=EnumEFormFieldType.TextField,AutoImport=true },
				new EFormField { DbLink="City",ValueString="Testville",ValueLabel="City",FieldType=EnumEFormFieldType.TextField,AutoImport=true },
			} };
			List<string> listChanges=EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			patient=Patients.GetPat(patient.PatNum);
			Assert.AreEqual("",patient.Email);
			Assert.AreEqual("Testville",patient.City);
			Assert.AreEqual(1,listChanges.Count,string.Join("; ",listChanges));
			CollectionAssert.AreEqual(new[] { EFormImport.GetEmailNotImportedText() },listNotImported);
			StringAssert.Contains(EFormImport.GetNotImportedMessage(listNotImported),"Ask the patient for a different e-mail address");
			Assert.IsFalse(Scalar("SELECT GROUP_CONCAT(LogText) FROM securitylog WHERE PatNum="+POut.Long(patient.PatNum)).Contains(email));
		}

		[TestMethod]
		public void Import834_AMemberWithAnotherPatientsEmail_IsUpdatedWithoutIt() {
			string email=NewEmail();
			AddPatient(email:email);
			Patient patient=AddPatient();
			Patient patientFile=patient.Copy();
			patientFile.Email=email;
			patientFile.City="Testville";
			patientFile.Zip=null;
			patientFile.State=null;
			Hx834_Member hx834_Member=new Hx834_Member { Pat=patientFile };
			hx834_Member.MergePatientIntoDbPatient(Patients.GetPat(patient.PatNum));
			Patient patientDb=Patients.GetPat(patient.PatNum);
			Assert.IsTrue(hx834_Member.IsEmailLeftOut);
			Assert.AreEqual("",patientDb.Email);
			Assert.AreEqual("Testville",patientDb.City);
		}

		///<summary>The window saves in one click handler, so only the order in its source can be tested: the e-mail and address checks come before the
		///first thing written.</summary>
		[TestMethod]
		public void SheetImport_ChecksTheEmailAndTheAddress_BeforeItWritesAnything() {
			string source=File.ReadAllText(ScratchDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormSheetImport.cs")));
			int indexStart=source.IndexOf("private void butImport_Click(",StringComparison.Ordinal);
			int indexEmail=source.IndexOf("PatientEmailRule.GetSaveProblem(",indexStart,StringComparison.Ordinal);
			int indexAddress=source.IndexOf("PatientL.VerifyPatientAddressInteraction(",indexStart,StringComparison.Ordinal);
			int indexInsurance=source.IndexOf("ValidateAndImportInsurance(true)",indexStart,StringComparison.Ordinal);
			int indexUpdate=source.IndexOf("Patients.Update(_patient,_patientOld);",indexStart,StringComparison.Ordinal);
			Assert.IsTrue(indexStart>0 && indexEmail>indexStart && indexAddress>indexEmail && indexInsurance>indexAddress && indexUpdate>indexInsurance);
		}

		[TestMethod]
		public void StatusTool_LeavesTheOnesWhoseEmailIsTaken_ChangesAndLogsTheOthers() {
			string email=NewEmail();
			Patient first=AddPatient(email:email,patientStatus:PatientStatus.Archived);
			Patient second=AddPatient(email:email,patientStatus:PatientStatus.Archived);
			Patient third=AddPatient(patientStatus:PatientStatus.Archived);
			PatientStatusChangeResult patientStatusChangeResult=Patients.ChangeStatuses(new List<Patient> { first,second,third },PatientStatus.Patient,"Test","Synthetic change");
			CollectionAssert.AreEqual(new[] { first.PatNum,third.PatNum },patientStatusChangeResult.ListPatientsChanged.Select(x => x.PatNum).ToArray());
			Assert.AreEqual(1,patientStatusChangeResult.ListRefused.Count);
			Assert.AreEqual(second.PatNum,patientStatusChangeResult.ListRefused[0].patient.PatNum);
			StringAssert.Contains(patientStatusChangeResult.ListRefused[0].reason,first.LName);
			Assert.AreEqual(PatientStatus.Archived,Patients.GetPat(second.PatNum).PatStatus);
			Assert.AreEqual(PatientStatus.Patient,Patients.GetPat(third.PatNum).PatStatus);
			CollectionAssert.AreEquivalent(new[] { first.PatNum,third.PatNum },
				DataCore.GetTable("SELECT PatNum FROM securitylog WHERE LogText='Synthetic change'").Select().Select(x => PIn.Long(x["PatNum"].ToString())).ToArray());
		}
		#endregion

		#region 8, 14, 17, 18
		[TestMethod]
		public void AddFamily_NoSecondaryProviderPicked_IsNone() {
			List<Provider> listProviders=new List<Provider> { new Provider { ProvNum=11 },new Provider { ProvNum=12 } };
			Assert.AreEqual(12L,Providers.GetProvNumAfterNone(listProviders,2));
			Assert.AreEqual(0L,Providers.GetProvNumAfterNone(listProviders,0));
			Assert.AreEqual(0L,Providers.GetProvNumAfterNone(listProviders,-1));
			Assert.AreEqual(0L,Providers.GetProvNumAfterNone(listProviders,3));
		}

		[TestMethod]
		public void ReferralAttachment_FromAndCustom_HaveNoProvider() {
			Assert.AreEqual(5L,RefAttaches.GetProvNumToStore(ReferralType.RefTo,5));
			Assert.AreEqual(0L,RefAttaches.GetProvNumToStore(ReferralType.RefTo,-1));
			Assert.AreEqual(0L,RefAttaches.GetProvNumToStore(ReferralType.RefFrom,5));
			Assert.AreEqual(0L,RefAttaches.GetProvNumToStore(ReferralType.RefCustom,5));
		}

		[TestMethod]
		public void DeletedPatientWithAnAppointment_IsArchived_OthersLeft() {
			Patient patientDeleted=AddPatient(patientStatus:PatientStatus.Deleted);
			Patient patientActive=AddPatient();
			Assert.IsTrue(Patients.ArchiveDeletedPatient(patientDeleted.PatNum));
			Assert.IsFalse(Patients.ArchiveDeletedPatient(patientActive.PatNum));
			Assert.AreEqual(PatientStatus.Archived,Patients.GetPat(patientDeleted.PatNum).PatStatus);
			Assert.AreEqual(PatientStatus.Patient,Patients.GetPat(patientActive.PatNum).PatStatus);
		}

		[TestMethod]
		public void Reactivation_NoRowYet_GetsOneWithTheStatus() {
			Patient patient=AddPatient();
			Reactivations.SetStatus(patient.PatNum,0,41);
			Reactivations.SetStatus(patient.PatNum,0,42);
			List<Reactivation> listReactivations=Reactivations.Refresh(patient.PatNum);
			Assert.AreEqual(1,listReactivations.Count);
			Assert.AreEqual(42L,listReactivations[0].ReactivationStatus);
		}

		///<summary>Postcards, labels and e-mails of the Reactivation list: in the order of the list, not of the patient numbers.</summary>
		[TestMethod]
		public void Reactivation_Addresses_AreInTheOrderOfTheList() {
			Patient guarantorA=AddPatient();
			Patient guarantorB=AddPatient();
			Patient memberB1=AddPatient(guarantorB.PatNum);
			Patient memberA=AddPatient(guarantorA.PatNum);
			Patient memberB2=AddPatient(guarantorB.PatNum);
			Patient alone=AddPatient();
			string GetPatNums(bool groupFamilies,params Patient[] patientArray) {
				return string.Join(" ",Reactivations.GetAddrTable(patientArray.Select(x => x.PatNum).ToList(),groupFamilies).Select().Select(x => x["patNums"].ToString()));
			}
			Patient[] patientArrayShown={ alone,memberB2,memberA,guarantorB,guarantorA,memberB1 };
			Assert.AreEqual(Numbers(" ",patientArrayShown),GetPatNums(false,patientArrayShown));
			Assert.AreEqual(Numbers(" ",patientArrayShown.Reverse().ToArray()),GetPatNums(false,patientArrayShown.Reverse().ToArray()));
			//A family stands where its first selected patient stands, and names its patients in the order of the list.
			Assert.AreEqual(alone.PatNum+" "+Numbers(",",memberB2,guarantorB,memberB1)+" "+Numbers(",",memberA,guarantorA),
				GetPatNums(true,patientArrayShown));
			Assert.AreEqual(memberA.PatNum+" "+Numbers(",",memberB1,memberB2),GetPatNums(true,memberA,memberB1,memberB2));
		}

		///<summary>Postcards, labels and e-mails of the Recall list: in the order in which its rows are shown, whatever the sort box says.</summary>
		[TestMethod]
		public void Recall_Addresses_AreInTheOrderOfTheList() {
			Patient guarantorA=AddPatient();
			Patient guarantorB=AddPatient();
			Patient memberB1=AddPatient(guarantorB.PatNum);
			Patient memberA=AddPatient(guarantorA.PatNum);
			Patient memberB2=AddPatient(guarantorB.PatNum);
			Patient alone=AddPatient();
			Dictionary<long,long> dictionaryRecallNums=new Dictionary<long,long>();
			int days=0;
			foreach(Patient patient in new[] { memberB1,guarantorA,alone,memberB2,memberA,guarantorB }) {//Neither the names' order nor the numbers'.
				dictionaryRecallNums[patient.PatNum]=OpenPmsDentalBusiness.Crud.RecallCrud.Insert(new Recall { PatNum=patient.PatNum,RecallTypeNum=1,
					DateDue=new DateTime(2030,1,1).AddDays(days++),Note="" });
			}
			string GetPatNums(bool groupFamilies,params Patient[] patientArray) {
				return string.Join(" ",Recalls.GetAddrTable(patientArray.Select(x => dictionaryRecallNums[x.PatNum]).ToList(),groupFamilies)
					.Select().Select(x => x["patNums"].ToString()));
			}
			Patient[] patientArrayShown={ alone,memberB2,memberA,guarantorB,guarantorA,memberB1 };
			CheckOrderOfTheList(GetPatNums,patientArrayShown,alone.PatNum+" "+Numbers(",",memberB2,guarantorB,memberB1)+" "+Numbers(",",memberA,guarantorA));
			Assert.AreEqual(memberA.PatNum+" "+Numbers(",",memberB1,memberB2),GetPatNums(true,memberA,memberB1,memberB2));
			//The recalls of a family's row, for the commlogs and statuses, and its text are in the same order.
			System.Data.DataRow dataRow=Recalls.GetAddrTable(new List<long> { dictionaryRecallNums[memberB2.PatNum],dictionaryRecallNums[memberB1.PatNum] },true).Rows[0];
			Assert.AreEqual(dictionaryRecallNums[memberB2.PatNum]+","+dictionaryRecallNums[memberB1.PatNum],dataRow["recallNums"].ToString());
			Assert.AreEqual("Synthetic:  1/4/2030\r\nSynthetic:  1/1/2030",dataRow["famList"].ToString());
		}

		///<summary>Postcards and labels of the Confirmation list: in the order in which its rows are shown.</summary>
		[TestMethod]
		public void Confirmation_Addresses_AreInTheOrderOfTheList() {
			Patient guarantorA=AddPatient();
			Patient guarantorB=AddPatient();
			Patient memberB1=AddPatient(guarantorB.PatNum);
			Patient memberA=AddPatient(guarantorA.PatNum);
			Patient memberB2=AddPatient(guarantorB.PatNum);
			Patient alone=AddPatient();
			Dictionary<long,long> dictionaryAptNums=new Dictionary<long,long>();
			int hours=8;
			foreach(Patient patient in new[] { memberB1,guarantorA,alone,memberB2,memberA,guarantorB }) {
				dictionaryAptNums[patient.PatNum]=AddAppointment(patient.PatNum,new DateTime(2031,3,3,hours++,0,0));
			}
			string GetPatNums(bool groupFamilies,params Patient[] patientArray) {
				return string.Join(" ",Appointments.GetAddrTable(patientArray.Select(x => dictionaryAptNums[x.PatNum]).ToList(),groupFamilies)
					.Select().Select(x => x["patNums"].ToString()));
			}
			Patient[] patientArrayShown={ alone,memberB2,memberA,guarantorB,guarantorA,memberB1 };
			CheckOrderOfTheList(GetPatNums,patientArrayShown,alone.PatNum+" "+Numbers(",",memberB2,guarantorB,memberB1)+" "+Numbers(",",memberA,guarantorA));
			Assert.AreEqual(memberA.PatNum+" "+Numbers(",",memberB1,memberB2),GetPatNums(true,memberA,memberB1,memberB2));
			Assert.AreEqual(0,Appointments.GetAddrTable(new List<long> { long.MaxValue },true).Rows.Count);//deleted since the list was filled
		}

		///<summary>Grouped by family, the Confirmation list shows a family's appointments by their time, so its postcard, e-mail and text name them so;
		///the family stands where its last appointment stands.</summary>
		[TestMethod]
		public void Confirmation_List_ShowsAFamilyByTime() {
			Patient guarantorA=AddPatient();
			Patient memberA1=AddPatient(guarantorA.PatNum);
			Patient memberA2=AddPatient(guarantorA.PatNum);
			Patient alone=AddPatient();
			DateTime date=new DateTime(2032,4,5);
			long aptNumAlone=AddAppointment(alone.PatNum,date.AddHours(10));
			long aptNumLast=AddAppointment(guarantorA.PatNum,date.AddHours(15));
			long aptNumFirst=AddAppointment(memberA2.PatNum,date.AddHours(8));
			long aptNumMiddle=AddAppointment(memberA1.PatNum,date.AddHours(11));
			List<long> listAptNums=Appointments.GetConfirmList(date,date,0,new List<long>(),true,true,true,0,true).Select().Select(x => PIn.Long(x["AptNum"].ToString())).ToList();
			CollectionAssert.AreEqual(new[] { aptNumAlone,aptNumFirst,aptNumMiddle,aptNumLast },listAptNums);
			System.Data.DataTable table=Appointments.GetAddrTable(listAptNums,true);
			Assert.AreEqual(alone.PatNum+" "+Numbers(",",memberA2,memberA1,guarantorA),string.Join(" ",table.Select().Select(x => x["patNums"].ToString())));
			Assert.AreEqual(guarantorA.PatNum.ToString(),table.Rows[1]["PatNum"].ToString());//The commlog is of the family's last appointment, as before.
		}

		private static string Numbers(string separator,params Patient[] patientArray) {
			return string.Join(separator,patientArray.Select(x => x.PatNum));
		}

		private static long AddAppointment(long patNum,DateTime dateTime) {
			return OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(new Appointment { PatNum=patNum,AptDateTime=dateTime,AptStatus=ApptStatus.Scheduled,
				Pattern="/XX/",Note="",ProcDescript="" });
		}

		///<summary>The rows as shown and the other way round, one for each patient, and one for each family.</summary>
		private static void CheckOrderOfTheList(Func<bool,Patient[],string> funcGetPatNums,Patient[] patientArrayShown,string expectedFamilies) {
			Assert.AreEqual(Numbers(" ",patientArrayShown),funcGetPatNums(false,patientArrayShown));
			Patient[] patientArrayReversed=Enumerable.Reverse(patientArrayShown).ToArray();
			Assert.AreEqual(Numbers(" ",patientArrayReversed),funcGetPatNums(false,patientArrayReversed));
			Assert.AreEqual(expectedFamilies,funcGetPatNums(true,patientArrayShown));
		}
		#endregion

		#region 10, 15: popups
		[TestMethod]
		public void Popups_AFamilyLeavingASuperFamily_SeesEachOnce() {
			Patient head=AddPatient(superFamily:-1);
			Patient guarantor=AddPatient(superFamily:head.PatNum);
			Patient memberA=AddPatient(guarantor.PatNum,head.PatNum);
			Patient memberB=AddPatient(guarantor.PatNum,head.PatNum);
			AddPopup(head.PatNum,EnumPopupLevel.SuperFamily,"from the head");
			AddPopup(memberA.PatNum,EnumPopupLevel.SuperFamily,"from the family");
			Popups.CopyForFamilyLeavingSuperFamily(guarantor.PatNum,head.PatNum);
			DataCore.NonQ("UPDATE patient SET SuperFamily=0 WHERE Guarantor="+POut.Long(guarantor.PatNum));
			foreach(Patient patient in new[] { guarantor,memberA,memberB }) {
				CollectionAssert.AreEquivalent(new[] { "from the head","from the family" },
					Popups.GetForPatient(Patients.GetPat(patient.PatNum)).Select(x => x.Description).ToArray());
			}
			CollectionAssert.AreEquivalent(new[] { "from the head","from the family" },
				Popups.GetForPatient(Patients.GetPat(head.PatNum)).Select(x => x.Description).ToArray(),"The super family keeps both.");
		}

		[TestMethod]
		public void Popups_DeletedList_ShowsNoEarlierVersions_InASuperFamily() {
			Patient head=AddPatient(superFamily:-1);
			long popupNum=AddPopup(head.PatNum,EnumPopupLevel.Family,"current");
			Popups.Insert(new Popup { PatNum=head.PatNum,PopupLevel=EnumPopupLevel.Family,Description="earlier version",IsArchived=true,PopupNumArchive=popupNum });
			CollectionAssert.AreEqual(new[] { "current" },Popups.GetDeletedForFamily(head).Select(x => x.Description).ToArray());
		}

		[TestMethod]
		public void Popups_OfADeletedGuarantorInNoSuperFamily_NeverGoToPatientZero() {
			Patient patient=AddPatient();
			AddPopup(patient.PatNum,EnumPopupLevel.SuperFamily,"left over");
			Popups.MoveForDeletePat(patient);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM popup WHERE PatNum=0"));
		}
		#endregion

		#region 11, 12: referrals
		[TestMethod]
		public void Referral_ASaveFromAnOlderCopy_KeepsNewerColumns() {
			Referral referral=new Referral { LName="Referrer",FName="Synthetic",Telephone="5035550101",Phone2="",Note="old",DisplayNote="" };
			Referrals.Insert(referral);
			Referral referralOld=referral.Copy();
			DataCore.NonQ("UPDATE referral SET Note='newer' WHERE ReferralNum="+POut.Long(referral.ReferralNum));
			referral.Telephone="5035550102";
			Referrals.Update(referral,referralOld);
			Referral referralDb=OpenPmsDentalBusiness.Crud.ReferralCrud.SelectOne(referral.ReferralNum);
			Assert.AreEqual("newer",referralDb.Note);
			Assert.AreEqual("5035550102",referralDb.Telephone);
		}

		[TestMethod]
		public void ReferralClinics_ClearedAreRemoved_ThoseThePickerDoesNotOfferStay() {
			CollectionAssert.AreEqual(new long[] { 2,9 },ReferralClinicLinks.GetClinicNumsToSave(new List<long> { 0,2 },new List<long> { 0,1,2 },new List<long> { 1,9 }));
			ReferralClinicLinks.InsertClinicLinksForReferral(8801,new List<long> { 1,2 });
			ReferralClinicLinks.InsertClinicLinksForReferral(8801,new List<long>(),doDeleteOldLinks:true);
			Assert.AreEqual(0,ReferralClinicLinks.GetAllForReferral(8801).Count);
		}

		[TestMethod]
		public void ReferralMerge_MovesEveryReference_AndAClaimsReferringProviderStopsADelete() {
			Referral referralInto=new Referral { LName="Into",FName="Synthetic",Telephone="",Phone2="",Note="",DisplayNote="" };
			Referral referralFrom=new Referral { LName="From",FName="Synthetic",Telephone="",Phone2="",Note="",DisplayNote="" };
			Referrals.Insert(referralInto);
			Referrals.Insert(referralFrom);
			Patient patient=AddPatient();
			string from=POut.Long(referralFrom.ReferralNum);
			long claimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(new Claim { PatNum=patient.PatNum,ClaimType="P",ClaimStatus="W",ReferringProv=referralFrom.ReferralNum });
			Assert.ThrowsExactly<ApplicationException>(() => Referrals.Delete(referralFrom));
			DataCore.NonQ("UPDATE claim SET OrderingReferralNum="+from+" WHERE ClaimNum="+POut.Long(claimNum));
			long procNum=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(new Procedure { PatNum=patient.PatNum,OrderingReferralNum=referralFrom.ReferralNum });
			long commlogNum=OpenPmsDentalBusiness.Crud.CommlogCrud.Insert(new Commlog { ReferralNum=referralFrom.ReferralNum,CommDateTime=DateTime.Now,Note="Synthetic" });
			Assert.IsTrue(Referrals.MergeReferrals(referralInto.ReferralNum,referralFrom.ReferralNum));
			string into=POut.Long(referralInto.ReferralNum);
			Assert.AreEqual(into,Scalar("SELECT ReferringProv FROM claim WHERE ClaimNum="+POut.Long(claimNum)));
			Assert.AreEqual(into,Scalar("SELECT OrderingReferralNum FROM claim WHERE ClaimNum="+POut.Long(claimNum)));
			Assert.AreEqual(into,Scalar("SELECT OrderingReferralNum FROM procedurelog WHERE ProcNum="+POut.Long(procNum)));
			Assert.AreEqual(into,Scalar("SELECT ReferralNum FROM commlog WHERE CommlogNum="+POut.Long(commlogNum)));
		}
		#endregion

		#region 16: two families combined
		[TestMethod]
		public void CombineFamilies_OnlyTheGuarantorHoldsTheJoinedUrgentNote() {
			Patient guarantor=AddPatient();
			Patient member=AddPatient(guarantor.PatNum);
			Patient mover=AddPatient();
			DataCore.NonQ("UPDATE patient SET FamFinUrgNote='kept' WHERE PatNum="+POut.Long(guarantor.PatNum));
			DataCore.NonQ("UPDATE patient SET FamFinUrgNote='moved',Guarantor="+POut.Long(guarantor.PatNum)+" WHERE PatNum="+POut.Long(mover.PatNum));
			Patients.CombineGuarantors(Patients.GetFamily(guarantor.PatNum),Patients.GetPat(mover.PatNum));
			Assert.AreEqual("keptmoved",Patients.GetPat(guarantor.PatNum).FamFinUrgNote);
			Assert.AreEqual("",Patients.GetPat(member.PatNum).FamFinUrgNote);
			Assert.AreEqual("",Patients.GetPat(mover.PatNum).FamFinUrgNote);
		}
		#endregion
	}
}
