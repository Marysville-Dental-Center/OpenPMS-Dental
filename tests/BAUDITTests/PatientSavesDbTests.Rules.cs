// RULES-A (docs/specs/inventory-answers.md, section 1; docs/port-notes/RULES-A.md) on the scratch database of PatientSavesDbTests: the Family module's
// commands (A1) and delete (A6), a patient's referrals (A3) and the HL7 messages with another patient's e-mail address (A7). Each command is run with
// its permission, and without it, when nothing may be written. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;

namespace BAUDITTests {
	public partial class PatientSavesDbTests {
		#region Helpers
		private static long _userNumLast=910000;

		///<summary>Logs in a user whose only group has these permissions.</summary>
		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=OpenPmsDentalBusiness.Crud.UserGroupCrud.Insert(new UserGroup { Description="Rules "+(++_counter) });
			for(int i=0;i<arrayPermTypes.Length;i++) {
				OpenPmsDentalBusiness.Crud.GroupPermissionCrud.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=arrayPermTypes[i],
					NewerDate=DateTime.MinValue,NewerDays=0,FKey=0 });
			}
			long userNum=++_userNumLast;
			OpenPmsDentalBusiness.Crud.UserGroupAttachCrud.Insert(new UserGroupAttach { UserNum=userNum,UserGroupNum=userGroupNum });
			Security.CurUser=null;//The cache refresh would otherwise look for the made-up current user among the users.
			Cache.Refresh(InvalidType.Security);
			Security.CurUser=new Userod { UserNum=userNum,UserName="rules"+userNum };
		}

		///<summary>What the commands can write: family, notes, clone links, popups, pending insurance, referrals, the Audit Trail.</summary>
		private static string Snapshot() {
			string[] arrayCommands={
				"SELECT PatNum,PatStatus,Guarantor,SuperFamily,HasSuperBilling,FamFinUrgNote,City,ChartNumber FROM patient ORDER BY PatNum",
				"SELECT PatNumFrom,PatNumTo FROM patientlink ORDER BY PatientLinkNum","SELECT PopupNum,PatNum,PopupLevel FROM popup ORDER BY PopupNum",
				"SELECT InsPendingNum FROM inspending ORDER BY InsPendingNum","SELECT RefAttachNum,ReferralNum,ItemOrder,Note FROM refattach ORDER BY RefAttachNum",
				"SELECT SecurityLogNum FROM securitylog ORDER BY SecurityLogNum",
			};
			return string.Join("\n",arrayCommands.Select(x => string.Join("|",DataCore.GetTable(x).Select().Select(y => string.Join(",",y.ItemArray)))));
		}

		///<summary>The texts of the patient's Audit Trail entries under the permission, the oldest first, without the birth date's (AddPatient makes one).</summary>
		private static List<string> GetLogs(long patNum,EnumPermType permType=EnumPermType.PatientEdit) {
			return DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+POut.Long(patNum)+" AND PermType="+POut.Int((int)permType)
				+" AND LogText NOT LIKE 'Patient birthdate%' ORDER BY SecurityLogNum").Select().Select(x => x["LogText"].ToString()!).ToList();
		}

		private static string Ref(Patient patient) {
			return "patient #"+patient.PatNum;
		}

		private static Patient Fresh(Patient patient) {
			return Patients.GetPat(patient.PatNum);
		}

		private static Family Fam(Patient patient) {
			return Patients.GetFamily(patient.PatNum);
		}
		#endregion Helpers

		#region A1: families
		[TestMethod]
		public void FamilyCommands_WithoutPatientEdit_WriteNothing() {
			Patient guarantor=AddPatient();
			Patient member=AddPatient(guarantor.PatNum);
			Patient other=AddPatient(superFamily:-1);
			Patient inSuperFamily=AddPatient(superFamily:other.PatNum);
			Patient clone=AddPatient();
			PatientLinks.Insert(new PatientLink { PatNumFrom=member.PatNum,PatNumTo=clone.PatNum,LinkType=PatientLinkType.Clone });
			AddPopup(guarantor.PatNum,EnumPopupLevel.Family,"family");
			AddPopup(other.PatNum,EnumPopupLevel.SuperFamily,"super family");
			LogInWith(EnumPermType.SuperFamilyDisband,EnumPermType.FamilyModule);
			string before=Snapshot();
			Assert.IsFalse(Patients.MakeGuarantor(Fam(member),Fresh(member)),"Set as Guarantor");
			Assert.IsFalse(Patients.MoveToNewFamily(Fresh(member)),"Move to a new family");
			Assert.IsFalse(Patients.MoveToFamily(Fresh(member),Fresh(other)),"Move to another family");
			Assert.IsFalse(Patients.MoveGuarantorToFamily(Fresh(guarantor),new List<Patient>(),Fresh(other)),"Move the guarantor");
			Assert.IsFalse(Patients.StartSuperFamily(Fresh(guarantor)),"Super family: Add, the first");
			Assert.IsFalse(Patients.AddToSuperFamily(Fresh(guarantor),other.PatNum,false),"Super family: Add");
			Assert.IsFalse(Patients.JoinSuperFamilies(other.PatNum,guarantor.PatNum),"Super family: Add, all members");
			Assert.IsFalse(Patients.RemoveFromSuperFamily(Fam(inSuperFamily),Fresh(inSuperFamily)),"Super family: Remove");
			Assert.IsFalse(Patients.DisbandSuperFamilyOf(Fresh(other)),"Super family: Disband, with its own permission only");
			Assert.IsNull(Patients.AddClone(Fresh(guarantor),null,null,null,null,1,0),"Clones: Add");
			Assert.IsFalse(Patients.SynchronizeClones(Fresh(member),Fam(member),new List<InsPlan>(),new List<InsSub>(),new List<Benefit>(),new List<PatPlan>(),
				out string result),"Clones: Synch");
			Assert.AreEqual("",result);
			Assert.IsFalse(Patients.BreakClones(Fresh(clone)),"Clones: Break");
			Assert.IsFalse(Patients.DeleteFromFamily(Fresh(member)),"Delete");
			Assert.AreEqual(before,Snapshot());
			LogInWith(EnumPermType.PatientEdit);
			before=Snapshot();
			Assert.IsFalse(Patients.DisbandSuperFamilyOf(Fresh(other)),"Super family: Disband, without its own permission");
			Assert.AreEqual(before,Snapshot());
		}

		[TestMethod]
		public void MakeGuarantor_OfASuperFamilysHead_TakesBothOver_WithOneLine() {
			LogInWith(EnumPermType.PatientEdit);
			Patient guarantor=AddPatient(superFamily:-1);
			Patient member=AddPatient(guarantor.PatNum,guarantor.PatNum);
			Patient otherFamily=AddPatient(superFamily:guarantor.PatNum);
			Assert.IsTrue(Patients.MakeGuarantor(Fam(member),Fresh(member)));
			Assert.AreEqual(member.PatNum,Fresh(guarantor).Guarantor);
			Assert.AreEqual(member.PatNum,Fresh(member).Guarantor);
			Assert.AreEqual(member.PatNum,Fresh(otherFamily).SuperFamily);
			CollectionAssert.AreEqual(new[] { "Patient made the guarantor of the family. The previous guarantor was "+Ref(guarantor)+"." },GetLogs(member.PatNum));
			Assert.AreEqual(0,GetLogs(guarantor.PatNum).Count);
		}

		///<summary>A patient whose chart nobody has opened has no patientnote row.</summary>
		[TestMethod]
		public void MakeGuarantor_OfAPatientWithoutANoteRow_KeepsTheFamilysFinancialNote() {
			LogInWith(EnumPermType.PatientEdit);
			Patient guarantor=AddPatient();
			Patient member=AddPatient(guarantor.PatNum);
			PatientNotes.Refresh(guarantor.PatNum,guarantor.PatNum);
			DataCore.NonQ("UPDATE patientnote SET FamFinancial='Pays on Fridays' WHERE PatNum="+POut.Long(guarantor.PatNum));
			DataCore.NonQ("DELETE FROM patientnote WHERE PatNum="+POut.Long(member.PatNum));
			Assert.IsTrue(Patients.MakeGuarantor(Fam(member),Fresh(member)));
			Assert.AreEqual("Pays on Fridays",DataCore.GetScalar("SELECT FamFinancial FROM patientnote WHERE PatNum="+POut.Long(member.PatNum)));
			Assert.AreEqual("",DataCore.GetScalar("SELECT FamFinancial FROM patientnote WHERE PatNum="+POut.Long(guarantor.PatNum)));
		}

		///<summary>Auto Ortho Claims: the practice's months of treatment, not 0, for a patient without a patientnote row, as for one whose row has no override.</summary>
		[TestMethod]
		public void OutstandingOrtho_OfAPatientWithoutANoteRow_HasThePracticesMonths() {
			LogInWith(EnumPermType.PatientEdit);
			Patient patient=AddPatient();
			long carrierNum=OpenPmsDentalBusiness.Crud.CarrierCrud.Insert(new Carrier { CarrierName="Synthetic Carrier" });
			long planNum=OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum,OrthoType=OrthoClaimType.InitialPlusPeriodic });
			long insSubNum=OpenPmsDentalBusiness.Crud.InsSubCrud.Insert(new InsSub { PlanNum=planNum,Subscriber=patient.PatNum });
			OpenPmsDentalBusiness.Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patient.PatNum,InsSubNum=insSubNum,Ordinal=1,OrthoAutoNextClaimDate=DateTime.Today });
			string GetMonths() {
				return PatPlans.GetOutstandingOrtho().Select("PatNum="+POut.Long(patient.PatNum)).Single()["MonthsTreat"].ToString()!;
			}
			string months=PrefC.GetByte(PrefName.OrthoDefaultMonthsTreat).ToString(System.Globalization.CultureInfo.InvariantCulture);
			Assert.AreNotEqual("0",months);
			DataCore.NonQ("DELETE FROM patientnote WHERE PatNum="+POut.Long(patient.PatNum));
			Assert.AreEqual(months,GetMonths(),"No row.");
			PatientNotes.Refresh(patient.PatNum,patient.PatNum);
			Assert.AreEqual(months,GetMonths(),"A row without an override.");
			DataCore.NonQ("UPDATE patientnote SET OrthoMonthsTreatOverride=18 WHERE PatNum="+POut.Long(patient.PatNum));
			Assert.AreEqual("18",GetMonths());
		}

		[TestMethod]
		public void Move_ToANewAndToAnotherFamily_OneLineEach() {
			LogInWith(EnumPermType.PatientEdit);
			Patient guarantor=AddPatient();
			Patient member=AddPatient(guarantor.PatNum);
			Patient other=AddPatient(superFamily:-1);
			Assert.IsTrue(Patients.MoveToNewFamily(Fresh(member)));
			Assert.AreEqual(member.PatNum,Fresh(member).Guarantor);
			Assert.IsTrue(Patients.MoveToFamily(Fresh(member),Fresh(other)));
			Assert.AreEqual(other.PatNum,Fresh(member).Guarantor);
			Assert.AreEqual(other.PatNum,Fresh(member).SuperFamily);
			Assert.IsFalse(Patients.MoveToFamily(Fresh(member),Fresh(other)),"already there");
			CollectionAssert.AreEqual(new[] { "Patient moved from family of '"+guarantor.PatNum+"' to new family.",
				"Patient moved from family of '"+member.PatNum+"' to existing family of '"+other.PatNum+"'" },GetLogs(member.PatNum));
		}

		[TestMethod]
		public void MoveTheGuarantor_CombinesTheFamilies_OneLineForEachPatientMoved() {
			LogInWith(EnumPermType.PatientEdit);
			Patient guarantor=AddPatient();
			Patient merged=AddPatient(guarantor.PatNum,patientStatus:PatientStatus.Archived);
			Patient other=AddPatient();
			DataCore.NonQ("UPDATE patient SET FamFinUrgNote='kept' WHERE PatNum="+POut.Long(other.PatNum));
			DataCore.NonQ("UPDATE patient SET FamFinUrgNote=' moved' WHERE PatNum="+POut.Long(guarantor.PatNum));
			Assert.IsTrue(Patients.MoveGuarantorToFamily(Fresh(guarantor),new List<Patient> { Fresh(merged) },Fresh(other)));
			Assert.AreEqual(other.PatNum,Fresh(guarantor).Guarantor);
			Assert.AreEqual(other.PatNum,Fresh(merged).Guarantor);
			Assert.AreEqual("kept moved",Fresh(other).FamFinUrgNote);
			Assert.AreEqual("",Fresh(guarantor).FamFinUrgNote);
			string line="Patient moved from family of '"+guarantor.PatNum+"' to existing family of '"+other.PatNum+"'";
			CollectionAssert.AreEqual(new[] { line },GetLogs(guarantor.PatNum));
			CollectionAssert.AreEqual(new[] { line },GetLogs(merged.PatNum));
		}

		[TestMethod]
		public void MoveTheGuarantor_ToTheirOwnFamily_KeepsItsNotes() {
			LogInWith(EnumPermType.PatientEdit);
			Patient guarantor=AddPatient();
			PatientNotes.Refresh(guarantor.PatNum,guarantor.PatNum);
			DataCore.NonQ("UPDATE patient SET FamFinUrgNote='urgent' WHERE PatNum="+POut.Long(guarantor.PatNum));
			DataCore.NonQ("UPDATE patientnote SET FamFinancial='financial' WHERE PatNum="+POut.Long(guarantor.PatNum));
			Assert.IsFalse(Patients.MoveGuarantorToFamily(Fresh(guarantor),new List<Patient>(),Fresh(guarantor)));
			Assert.AreEqual("urgent",Fresh(guarantor).FamFinUrgNote);
			Assert.AreEqual("financial",Scalar("SELECT FamFinancial FROM patientnote WHERE PatNum="+POut.Long(guarantor.PatNum)));
			Assert.AreEqual(0,GetLogs(guarantor.PatNum).Count);
		}
		#endregion A1: families

		#region A1: super families
		[TestMethod]
		public void SuperFamily_StartedAddedToAndLeft_TheLinesNameTheHeads() {
			LogInWith(EnumPermType.PatientEdit);
			Patient head=AddPatient();
			Patient member=AddPatient(head.PatNum);
			Patient added=AddPatient();
			Assert.IsTrue(Patients.StartSuperFamily(Fresh(member)));
			Assert.AreEqual(head.PatNum,Fresh(head).SuperFamily);
			Assert.AreEqual(head.PatNum,Fresh(member).SuperFamily);
			CollectionAssert.AreEqual(new[] { "Patient added to superfamily. Previous superfamily guarantor: none, and current superfamily guarantor: "+Ref(head)+"." },
				GetLogs(member.PatNum),"the new head, never patient 0");
			Assert.IsTrue(Patients.AddToSuperFamily(Fresh(added),head.PatNum,isPreviousDisbanded:false));
			Assert.AreEqual(head.PatNum,Fresh(added).SuperFamily);
			Assert.IsTrue(Patients.RemoveFromSuperFamily(Fam(added),Fresh(added)));
			Assert.AreEqual(0L,Fresh(added).SuperFamily);
			CollectionAssert.AreEqual(new[] { "Patient added to superfamily. Previous superfamily guarantor: none, and current superfamily guarantor: "+Ref(head)+".",
				"Patient removed from superfamily. Previous superfamily guarantor: "+Ref(head)+"." },GetLogs(added.PatNum));
		}

		[TestMethod]
		public void SuperFamily_OfAnotherHead_JoinedOrDisbandedFirst_EveryMemberHasALine() {
			LogInWith(EnumPermType.PatientEdit);
			Patient head=AddPatient(superFamily:-1);
			Patient headJoined=AddPatient(superFamily:-1);
			Patient memberJoined=AddPatient(superFamily:headJoined.PatNum);
			Assert.IsTrue(Patients.JoinSuperFamilies(headJoined.PatNum,head.PatNum));
			foreach(Patient patient in new[] { headJoined,memberJoined }) {
				Assert.AreEqual(head.PatNum,Fresh(patient).SuperFamily);
				CollectionAssert.AreEqual(new[] { "Patient added to superfamily. Previous superfamily guarantor: "+Ref(headJoined)
					+", and current superfamily guarantor: "+Ref(head)+"." },GetLogs(patient.PatNum));
			}
			Patient headDisbanded=AddPatient(superFamily:-1);
			Patient memberDisbanded=AddPatient(superFamily:headDisbanded.PatNum);
			Assert.IsTrue(Patients.AddToSuperFamily(Fresh(headDisbanded),head.PatNum,isPreviousDisbanded:true));
			Assert.AreEqual(head.PatNum,Fresh(headDisbanded).SuperFamily);
			Assert.AreEqual(0L,Fresh(memberDisbanded).SuperFamily);
			CollectionAssert.AreEqual(new[] { "Patient added to superfamily. Previous superfamily guarantor: "+Ref(headDisbanded)
				+", and current superfamily guarantor: "+Ref(head)+"." },GetLogs(headDisbanded.PatNum));
			CollectionAssert.AreEqual(new[] { "Patient removed from superfamily. Previous superfamily guarantor: "+Ref(headDisbanded)+". Superfamily Disbanded." },
				GetLogs(memberDisbanded.PatNum));
		}

		[TestMethod]
		public void SuperFamily_Disbanded_WithBothPermissions() {
			LogInWith(EnumPermType.PatientEdit,EnumPermType.SuperFamilyDisband);
			Patient head=AddPatient(superFamily:-1);
			Patient member=AddPatient(superFamily:head.PatNum);
			Assert.IsTrue(Patients.DisbandSuperFamilyOf(Fresh(member)));
			Assert.AreEqual(0L,Fresh(head).SuperFamily);
			Assert.AreEqual(0L,Fresh(member).SuperFamily);
			string line="Patient removed from superfamily. Previous superfamily guarantor: "+Ref(head)+". Superfamily Disbanded.";
			CollectionAssert.AreEqual(new[] { line },GetLogs(head.PatNum));
			CollectionAssert.AreEqual(new[] { line },GetLogs(member.PatNum));
			CollectionAssert.AreEqual(new[] { "The super family for "+Ref(member)+" was disbanded." },GetLogs(member.PatNum,EnumPermType.SuperFamilyDisband));
		}
		#endregion A1: super families

		#region A1: clones
		[TestMethod]
		public void Clones_AddedSynchronizedAndBroken_EachWithItsLine() {
			LogInWith(EnumPermType.PatientEdit);
			Patient original=AddPatient();
			Patient clone1=Patients.AddClone(Fresh(original),null,null,null,null,1,0)!;
			Patient clone2=Patients.AddClone(Fresh(original),null,null,null,null,1,0)!;
			CollectionAssert.Contains(GetLogs(clone1.PatNum),"Patient added as a clone of "+Ref(original)+".");
			Assert.IsTrue(PatientLinks.IsPatientAClone(clone2.PatNum));
			DataCore.NonQ("UPDATE patient SET City='Testville' WHERE PatNum="+POut.Long(original.PatNum));
			Assert.IsTrue(Patients.SynchronizeClones(Fresh(original),Fam(original),new List<InsPlan>(),new List<InsSub>(),new List<Benefit>(),new List<PatPlan>(),
				out string result));
			StringAssert.Contains(result,"Testville");
			string lineSynch="Demographics and insurance plans synchronized from "+Ref(original)+" of the same clone group.";
			CollectionAssert.Contains(GetLogs(clone1.PatNum),lineSynch);
			CollectionAssert.Contains(GetLogs(clone2.PatNum),lineSynch);
			Assert.IsTrue(Patients.BreakClones(Fresh(clone1)));
			Assert.IsFalse(PatientLinks.IsPatientAClone(clone1.PatNum));
			Assert.IsTrue(PatientLinks.IsPatientAClone(clone2.PatNum));
			Assert.AreEqual("Patient is no longer a clone of "+Ref(original)+".",GetLogs(clone1.PatNum).Last());
			Assert.IsTrue(Patients.BreakClones(Fresh(original)));
			Assert.IsFalse(PatientLinks.IsPatientAClone(clone2.PatNum));
			CollectionAssert.AreEqual(new[] { "Patient no longer has clones. They were "+Ref(clone2)+"." },GetLogs(original.PatNum));
		}
		#endregion A1: clones

		#region A3: a patient's referrals
		private static RefAttach AddRefAttach(Patient patient,string lName,int itemOrder) {
			Referral referral=new Referral { LName=lName,FName="Synthetic",Telephone="",Phone2="",Note="",DisplayNote="" };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			RefAttach refAttach=new RefAttach { PatNum=patient.PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefFrom,ItemOrder=itemOrder,Note="" };
			RefAttaches.Insert(refAttach);
			return refAttach;
		}

		[TestMethod]
		public void PatientReferral_ChangedOrMoved_WithoutReferralAdd_WritesNothing() {
			Patient patient=AddPatient();
			RefAttach refAttach=AddRefAttach(patient,"First",0);
			RefAttach refAttachOther=AddRefAttach(patient,"Second",1);
			LogInWith(EnumPermType.PatientEdit,EnumPermType.RefAttachDelete);
			string before=Snapshot();
			RefAttach refAttachOld=refAttach.Copy();
			refAttach.Note="Changed";
			Assert.IsFalse(RefAttaches.UpdateAsUser(refAttach,refAttachOld));
			Assert.IsFalse(RefAttaches.SwapOrder(refAttach,refAttachOther));
			Assert.AreEqual(before,Snapshot());
		}

		[TestMethod]
		public void PatientReferral_ChangedOrMoved_WithReferralAdd_IsSavedAndLogged() {
			LogInWith(EnumPermType.RefAttachAdd);
			Patient patient=AddPatient();
			RefAttach refAttach=AddRefAttach(patient,"First",0);
			RefAttach refAttachOther=AddRefAttach(patient,"Second",1);
			RefAttach refAttachOld=refAttach.Copy();
			Assert.IsTrue(RefAttaches.UpdateAsUser(refAttach,refAttachOld),"nothing changed");
			refAttach.Note="Changed";
			Assert.IsTrue(RefAttaches.UpdateAsUser(refAttach,refAttachOld));
			refAttachOld=refAttach.Copy();
			refAttach.ReferralNum=refAttachOther.ReferralNum;
			Assert.IsTrue(RefAttaches.UpdateAsUser(refAttach,refAttachOld));
			CollectionAssert.AreEqual(new[] { "Referral attachment edited for referral #"+refAttachOld.ReferralNum,
				"Referral attachment changed from: '"+Referrals.GetNameFL(refAttachOld.ReferralNum)+"' to: '"+Referrals.GetNameFL(refAttach.ReferralNum)+"'" },
				GetLogs(patient.PatNum,EnumPermType.RefAttachAdd));
			Assert.AreEqual("Changed",RefAttaches.GetOne(refAttach.RefAttachNum).Note);
			Assert.IsTrue(RefAttaches.SwapOrder(refAttach,refAttachOther));
			CollectionAssert.AreEqual(new[] { refAttachOther.RefAttachNum,refAttach.RefAttachNum },
				RefAttaches.Refresh(patient.PatNum).Select(x => x.RefAttachNum).ToArray());
		}
		#endregion A3: a patient's referrals

		#region A6: a patient's delete
		[TestMethod]
		public void Delete_ImagesAndEForms_StopIt_WithTheirCounts() {
			Patient patient=AddPatient();
			Patient other=AddPatient();
			Assert.AreEqual(0,Patients.GetDeleteBlockers(Fresh(patient),Fam(patient)).Count);
			OpenPmsDentalBusiness.Crud.MountCrud.Insert(new Mount { PatNum=patient.PatNum,Description="Synthetic",Note="",ColorBack=Color.Black });
			OpenPmsDentalBusiness.Crud.DocumentCrud.Insert(new Document { PatNum=patient.PatNum,FileName="a.jpg" });
			OpenPmsDentalBusiness.Crud.DocumentCrud.Insert(new Document { PatNum=patient.PatNum,FileName="b.jpg" });
			OpenPmsDentalBusiness.Crud.DocumentCrud.Insert(new Document { PatNum=patient.PatNum,FileName="c.jpg",MountItemNum=77 });//in the mount
			OpenPmsDentalBusiness.Crud.EFormCrud.Insert(new EForm { PatNum=patient.PatNum,Description="Synthetic",DateTimeShown=DateTime.Now });
			OpenPmsDentalBusiness.Crud.EFormCrud.Insert(new EForm { PatNum=other.PatNum,Description="Synthetic",DateTimeShown=DateTime.Now });
			CollectionAssert.AreEqual(new[] { "eForms: 1","Images: 3" },Patients.GetDeleteBlockers(Fresh(patient),Fam(patient)));
			AddFutureAppointment(patient.PatNum,10);
			CollectionAssert.AreEqual(new[] { "Appointments","eForms: 1","Images: 3" },Patients.GetDeleteBlockers(Fresh(patient),Fam(patient)),
				"beside what the message named before");
		}

		[TestMethod]
		public void Delete_TakesThePendingInsuranceWithIt() {
			LogInWith(EnumPermType.PatientEdit);
			Patient guarantor=AddPatient(superFamily:-1);
			Patient patient=AddPatient(guarantor.PatNum,guarantor.PatNum);
			foreach(Patient patientInsured in new[] { patient,guarantor }) {
				InsPendings.Insert(new InsPending { PatNum=patientInsured.PatNum,PatNumSubscriber=guarantor.PatNum,SubscriberID="123",CarrierName="Example Dental" });
			}
			Assert.AreEqual(0,Patients.GetDeleteBlockers(Fresh(patient),Fam(patient)).Count,"pending insurance does not stop it");
			Assert.IsTrue(Patients.DeleteFromFamily(Fresh(patient)));
			Patient patientDb=Fresh(patient);
			Assert.AreEqual(PatientStatus.Deleted,patientDb.PatStatus);
			Assert.AreEqual(patient.PatNum,patientDb.Guarantor);
			Assert.AreEqual(0L,patientDb.SuperFamily);
			Assert.AreEqual(0,InsPendings.GetForPat(patient.PatNum).Count);
			Assert.AreEqual(1,InsPendings.GetForPat(guarantor.PatNum).Count);
			CollectionAssert.AreEqual(new[] { "Patient deleted" },GetLogs(patient.PatNum));
		}
		#endregion A6: a patient's delete

		#region A7: HL7 messages with another patient's e-mail address
		private static HL7Msg ProcessHl7(string segments) {
			string text="MSH|^~\\&|Sender||Receiver||20261222100000||ADT^A08^ADT_A08|"+(++_counter)+"|P|2.6\r\nEVN|A08|20261222100000\r\n"+segments+"PV1|1|O\r\n";
			MessageParser.Process(new MessageHL7(text),false);
			return OpenPmsDentalBusiness.Crud.HL7MsgCrud.SelectMany("SELECT * FROM hl7msg ORDER BY HL7MsgNum DESC LIMIT 1").Single();
		}

		private static string EmailField(string email) {
			return "^PRN^PH^^^503^5550199~^PRN^Internet^"+email;
		}

		[TestMethod]
		public void Hl7_AMessagesNote_IsSavedAlone_AMessageSentMeanwhileStaysSent() {
			HL7Msg hL7Msg=new HL7Msg { HL7Status=HL7MessageStatus.OutPending,MsgText="MSH|synthetic",Note="",DateTStamp=DateTime.Now };
			HL7Msgs.Insert(hL7Msg);//the window opens on it
			DataCore.NonQ("UPDATE hl7msg SET HL7Status="+POut.Int((int)HL7MessageStatus.OutSent)+" WHERE HL7MsgNum="+POut.Long(hL7Msg.HL7MsgNum));//the HL7 service
			HL7Msgs.UpdateNote(hL7Msg.HL7MsgNum,"It's synthetic");
			HL7Msg hL7MsgDb=OpenPmsDentalBusiness.Crud.HL7MsgCrud.SelectOne(hL7Msg.HL7MsgNum);
			Assert.AreEqual(HL7MessageStatus.OutSent,hL7MsgDb.HL7Status,"Pending again, the service would send it a second time.");
			Assert.AreEqual("It's synthetic",hL7MsgDb.Note);
			string source=System.IO.File.ReadAllText(System.IO.Path.Combine(GetRoot(),"OpenPmsDental","Forms","FormHL7MsgEdit.cs"));
			Assert.IsFalse(source.Contains("HL7Msgs.Update("),"The window saves the note alone.");
		}

		private static string GetRoot() {
			System.IO.DirectoryInfo directoryInfo=new System.IO.DirectoryInfo(AppContext.BaseDirectory);
			while(!System.IO.Directory.Exists(System.IO.Path.Combine(directoryInfo.FullName,"OpenPmsDental","Forms"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo.FullName;
		}

		[TestMethod]
		public void Hl7_ATakenEmail_IsLeftOut_TheRestIsTaken_AndTheNoteSaysSo() {
			HL7Defs.EnableInternalForTests(HL7InternalType.HL7v2_6);
			HL7Defs.RefreshCache();
			try {
				string emailTaken=NewEmail();
				string emailOwn=NewEmail();
				AddPatient(email:emailTaken);
				Patient patient=AddPatient(email:emailOwn);
				string pid="PID|1|"+patient.PatNum+"||A"+patient.PatNum+"|"+patient.LName+"^Changed||19800101|M|||1 Example St^^Testville^OR^97301||";
				HL7Msg hl7Msg=ProcessHl7(pid+EmailField(emailTaken)+"||||||\r\n");
				Patient patientDb=Fresh(patient);
				Assert.AreEqual(HL7MessageStatus.InProcessed,hl7Msg.HL7Status);
				Assert.AreEqual("Changed",patientDb.FName);
				Assert.AreEqual("Testville",patientDb.City);
				Assert.AreEqual(emailOwn,patientDb.Email,"the patient keeps the address they had");
				Assert.AreEqual("The e-mail address was left out: it is already on another patient's chart. PatNum: "+patient.PatNum,hl7Msg.Note);
				string emailNew=NewEmail();
				hl7Msg=ProcessHl7(pid+EmailField(emailNew)+"||||||\r\n");
				Assert.AreEqual(emailNew,Fresh(patient).Email,"a free address is taken");
				Assert.AreEqual("",hl7Msg.Note);
			}
			finally {
				DataCore.NonQ("DELETE FROM hl7def");
				HL7Defs.RefreshCache();
			}
		}

		[TestMethod]
		public void Hl7_ANewPatientAndGuarantorWithOneEmail_AreBothMade_OnlyOneHasIt() {
			HL7Defs.EnableInternalForTests(HL7InternalType.eCWStandalone);//its GT1 names the guarantor by chart number
			HL7Defs.RefreshCache();
			try {
				string email=NewEmail();
				string lName="Hl7new"+(++_counter);
				HL7Msg hl7Msg=ProcessHl7("PID|1|C"+_counter+"|||"+lName+"^Child||20150101|M|||1 Example St^^Testville^OR^97301||"+EmailField(email)+"||||||\r\n"
					+"GT1|1|G"+_counter+"|"+lName+"^Parent||1 Example St^^Testville^OR^97301|"+EmailField(email)+"||19800101|F\r\n");
				DataTable table=DataCore.GetTable("SELECT FName,Email FROM patient WHERE LName='"+POut.String(lName)+"' ORDER BY FName");
				Assert.AreEqual(HL7MessageStatus.InProcessed,hl7Msg.HL7Status,hl7Msg.Note);
				Assert.AreEqual("Child="+email+",Parent=",string.Join(",",table.Select().Select(x => x["FName"]+"="+x["Email"])),hl7Msg.Note);
				StringAssert.Contains(hl7Msg.Note,"The e-mail address was left out: it is already on another patient's chart.");
			}
			finally {
				DataCore.NonQ("DELETE FROM hl7def");
				HL7Defs.RefreshCache();
			}
		}
		#endregion A7: HL7 messages with another patient's e-mail address

		[TestMethod]
		public void Hl7_AnImportedProcedureOfAnInsuredPatient_HasItsEstimate() {
			HL7Defs.EnableInternalForTests(HL7InternalType.HL7v2_6);
			HL7Defs.RefreshCache();
			try {
				Patient patient=AddPatient();
				ProcedureCode procedureCode=new ProcedureCode { ProcCode="H"+(++_counter).ToString("0000"),Descript="Synthetic exam",AbbrDesc="SynEx",ProcTime="/X/",TreatArea=TreatmentArea.Mouth };
				ProcedureCodes.Insert(procedureCode);
				ProcedureCodes.RefreshCache();
				long carrierNum=OpenPmsDentalBusiness.Crud.CarrierCrud.Insert(new Carrier { CarrierName="Synthetic Dental" });
				long planNum=OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum,PlanType="" });
				long insSubNum=OpenPmsDentalBusiness.Crud.InsSubCrud.Insert(new InsSub { PlanNum=planNum,Subscriber=patient.PatNum,SubscriberID="SYN0001",ReleaseInfo=true,AssignBen=true });
				OpenPmsDentalBusiness.Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patient.PatNum,InsSubNum=insSubNum,Ordinal=1 });
				OpenPmsDentalBusiness.Crud.BenefitCrud.Insert(new Benefit { PlanNum=planNum,CodeNum=procedureCode.CodeNum,BenefitType=InsBenefitType.CoInsurance,Percent=80,
					MonetaryAmt=-1,TimePeriod=BenefitTimePeriod.CalendarYear });
				HL7Msg hL7Msg=ProcessHl7("PID|1|"+patient.PatNum+"|||"+patient.LName+"^"+patient.FName+"||19800101|M|||1 Example St^^Testville^OR^97301\r\n"
					+"PR1|1||"+procedureCode.ProcCode+"^^CD2^^^^2014||20261222|TP\r\n");
				DataTable table=DataCore.GetTable("SELECT claimproc.PlanNum,claimproc.InsSubNum,claimproc.Percentage FROM procedurelog INNER JOIN claimproc ON claimproc.ProcNum=procedurelog.ProcNum "
					+"WHERE procedurelog.PatNum="+POut.Long(patient.PatNum));
				Assert.AreEqual(HL7MessageStatus.InProcessed,hL7Msg.HL7Status,hL7Msg.Note);
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM procedurelog WHERE PatNum="+POut.Long(patient.PatNum)),hL7Msg.Note);
				//The message ends before the phone fields, as HL7 allows for trailing empty ones: it used to stop the whole message.
				Assert.AreEqual(patient.HmPhone,Fresh(patient).HmPhone,"What is not sent stays.");
				Assert.AreEqual(1,table.Rows.Count,"One estimate, for the patient's plan.");
				Assert.AreEqual(planNum+" "+insSubNum+" 80",table.Rows[0]["PlanNum"]+" "+table.Rows[0]["InsSubNum"]+" "+table.Rows[0]["Percentage"]);
				//Completed on a day to come: not taken, as everywhere else; planned for one, it is.
				string dateNextMonth=DateTime.Today.AddMonths(1).ToString("yyyyMMdd");
				foreach(string status in new[] { "C","TP" }) {
					ProcessHl7("PID|1|"+patient.PatNum+"|||"+patient.LName+"^"+patient.FName+"||19800101|M|||1 Example St^^Testville^OR^97301\r\n"
						+"PR1|1||"+procedureCode.ProcCode+"^^CD2^^^^2014||"+dateNextMonth+"|"+status+"\r\n");
				}
				Assert.AreEqual("0 2",DataCore.GetScalar("SELECT CONCAT(SUM(ProcStatus="+POut.Int((int)ProcStat.C)+"),' ',COUNT(*)) FROM procedurelog WHERE PatNum="+POut.Long(patient.PatNum)));
			}
			finally {
				DataCore.NonQ("DELETE FROM hl7def");
				HL7Defs.RefreshCache();
			}
		}
	}
}
