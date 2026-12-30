// The Family module's commands that change who belongs to a family, a super family or a clone group, and its Delete (docs/specs/inventory-answers.md,
// A1 and A6; docs/port-notes/RULES-A.md). Each needs Patient Edit (Disband also its own permission) and leaves its Audit Trail line, which names
// patients by number only. The window asks its questions, then calls these; without the permission they write nothing and return false.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {
	public partial class Patients {
		#region Family
		///<summary>Set as Guarantor: the patient becomes the guarantor of their family, and the head of its super family when the old guarantor was.
		///</summary>
		public static bool MakeGuarantor(Family family,Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.SetGuarantor(patient.PatNum);
				return true;
			}
			long guarantorOld=patient.Guarantor;
			if(patient.SuperFamily==guarantorOld) {//guarantor is also the head of a super family
				MoveSuperFamily(patient.SuperFamily,patient.PatNum);
			}
			ChangeGuarantorToCur(family,patient);
			LogFamilyChange(patient.PatNum,"Patient made the guarantor of the family. The previous guarantor was "+RefPat(guarantorOld)+".");
			return true;
		}

		///<summary>Move, not the guarantor, to a family of their own. They stay in the super family. isCollectionsConfirmed, here and in the other moves: staff
		///were told that the family is with a collection agency and went on; the API asks for it.</summary>
		public static bool MoveToNewFamily(Patient patient,bool isCollectionsConfirmed=false) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.Move(patient.PatNum,0,isCollectionsConfirmed);
				patient.Guarantor=patient.PatNum;
				return true;
			}
			Patient patientOld=patient.Copy();
			Popups.CopyForMovingFamilyMember(patient);//Family level popups. Those of the super family stay with it.
			patient.Guarantor=patient.PatNum;
			Update(patient,patientOld);
			LogFamilyChange(patient.PatNum,"Patient moved from family of '"+Num(patientOld.Guarantor)+"' to new family.");
			return true;
		}

		///<summary>Move, not the guarantor, to the family of patientInNewFamily. False, with nothing written, when it is the family they are in.</summary>
		public static bool MoveToFamily(Patient patient,Patient patientInNewFamily,bool isCollectionsConfirmed=false) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies() || patientInNewFamily.Guarantor==patient.Guarantor) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.Move(patient.PatNum,patientInNewFamily.PatNum,isCollectionsConfirmed);
				patient.Guarantor=patientInNewFamily.Guarantor;
				patient.SuperFamily=patientInNewFamily.SuperFamily;
				return true;
			}
			Patient patientOld=patient.Copy();
			Popups.CopyForMovingFamilyMember(patient);
			MoveToFamilyHelper(patient,patientInNewFamily);
			LogMovedToFamily(patientOld,patient);
			return true;
		}

		///<summary>Move, the guarantor, to the family of patientInNewFamily: the two families become one, with the notes of both on the new guarantor.
		///Members who were merged into another chart go along; listPatientsMerged has them (empty when the guarantor is alone). False, with nothing written, when it is
		///the guarantor's own family: joining a family to itself would erase its notes.</summary>
		public static bool MoveGuarantorToFamily(Patient patient,List<Patient> listPatientsMerged,Patient patientInNewFamily,bool isCollectionsConfirmed=false)
		{
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies() || patientInNewFamily.Guarantor==patient.Guarantor) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.Move(patient.PatNum,patientInNewFamily.PatNum,isCollectionsConfirmed);
				patient.Guarantor=patientInNewFamily.Guarantor;
				patient.SuperFamily=patientInNewFamily.SuperFamily;
				return true;
			}
			for(int i=0;i<listPatientsMerged.Count;i++) {
				Patient patientMergedOld=listPatientsMerged[i].Copy();
				listPatientsMerged[i].Guarantor=patientInNewFamily.Guarantor;
				listPatientsMerged[i].SuperFamily=patientInNewFamily.SuperFamily;
				Update(listPatientsMerged[i],patientMergedOld);
				LogMovedToFamily(patientMergedOld,listPatientsMerged[i]);
			}
			Patient patientOld=patient.Copy();
			MoveToFamilyHelper(patient,patientInNewFamily);
			LogMovedToFamily(patientOld,patient);
			CombineGuarantors(GetFamily(patient.PatNum),patient);
			return true;
		}

		private static void MoveToFamilyHelper(Patient patient,Patient patientInNewFamily) {
			Patient patientOld=patient.Copy();
			if(patient.SuperFamily!=patientInNewFamily.SuperFamily && patient.SuperFamily!=0) {//Out of a super family, with popups of its own.
				Popups.CopyForMovingSuperFamily(patient,patientInNewFamily.SuperFamily);
			}
			patient.Guarantor=patientInNewFamily.Guarantor;
			patient.SuperFamily=patientInNewFamily.SuperFamily;
			Update(patient,patientOld);
		}
		#endregion Family

		#region Super family
		///<summary>Add, when the family is in no super family: it becomes one, headed by its guarantor.</summary>
		public static bool StartSuperFamily(Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.AddToSuperFamily(patient.PatNum,0);
				return true;
			}
			AssignToSuperfamily(patient.Guarantor,patient.Guarantor);
			LogAddedToSuperFamily(patient.PatNum,0,patient.Guarantor);
			return true;
		}

		///<summary>Add another family: the family of patientAdded joins the super family. isPreviousDisbanded: its guarantor heads another super family of
		///several families, which is disbanded first; its popups stay with their families.</summary>
		public static bool AddToSuperFamily(Patient patientAdded,long superFamily,bool isPreviousDisbanded) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.AddToSuperFamily(patientAdded.PatNum,superFamily,isPreviousDisbanded ? "Disband" : "");
				return true;
			}
			if(isPreviousDisbanded) {
				List<long> listPatNums=GetAllFamilyPatNumsForSuperFam(new List<long> { patientAdded.SuperFamily });
				listPatNums.Remove(patientAdded.PatNum);//their own line is below
				DisbandSuperFamilyHelper(patientAdded,listPatNums);
			}
			AssignToSuperfamily(patientAdded.Guarantor,superFamily);
			LogAddedToSuperFamily(patientAdded.PatNum,patientAdded.SuperFamily,superFamily);
			return true;
		}

		///<summary>Add another family, whose guarantor heads another super family: every member of that one joins the super family.</summary>
		public static bool JoinSuperFamilies(long superFamilyFrom,long superFamilyTo) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.AddToSuperFamily(superFamilyFrom,superFamilyTo,"MoveAll");
				return true;
			}
			List<long> listPatNums=GetAllFamilyPatNumsForSuperFam(new List<long> { superFamilyFrom });
			MoveSuperFamily(superFamilyFrom,superFamilyTo);
			for(int i=0;i<listPatNums.Count;i++) {
				LogAddedToSuperFamily(listPatNums[i],superFamilyFrom,superFamilyTo);
			}
			return true;
		}

		///<summary>Remove: the family leaves its super family, with one copy of each of its popups.</summary>
		public static bool RemoveFromSuperFamily(Family family,Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.RemoveFromSuperFamily(patient.PatNum);
				return true;
			}
			Popups.CopyForFamilyLeavingSuperFamily(patient.Guarantor,patient.SuperFamily);//once for the family, not once for each member
			for(int i=0;i<family.ListPats.Length;i++) {
				Patient patientMember=family.ListPats[i].Copy();
				patientMember.SuperFamily=0;
				Update(patientMember,family.ListPats[i]);
				LogFamilyChange(patientMember.PatNum,Lans.g("ControlFamily","Patient removed from superfamily. Previous superfamily guarantor:")
					+" "+RefPat(patient.SuperFamily)+".");
			}
			return true;
		}

		///<summary>Disband: needs Super Family Disband and Patient Edit.</summary>
		public static bool DisbandSuperFamilyOf(Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies() || !Security.IsAuthorized(EnumPermType.SuperFamilyDisband,suppressMessage:true)) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.DisbandSuperFamily(patient.PatNum);
				return true;
			}
			DisbandSuperFamilyHelper(patient,GetAllFamilyPatNumsForSuperFam(new List<long> { patient.SuperFamily }));
			SecurityLogs.MakeLogEntry(EnumPermType.SuperFamilyDisband,patient.PatNum,Lans.g("ControlFamily","The super family for")+" "+RefPat(patient.PatNum)
				+" "+Lans.g("ControlFamily","was disbanded."));
			return true;
		}

		private static void DisbandSuperFamilyHelper(Patient patient,List<long> listPatNumsLogged) {
			Popups.RemoveForDisbandingSuperFamily(patient);//the popups stay with their families
			for(int i=0;i<listPatNumsLogged.Count;i++) {
				LogFamilyChange(listPatNumsLogged[i],Lans.g("ControlFamily","Patient removed from superfamily. Previous superfamily guarantor:")
					+" "+RefPat(patient.SuperFamily)+Lans.g("ControlFamily",". Superfamily Disbanded."));
			}
			DisbandSuperFamily(patient.SuperFamily);
		}
		#endregion Super family

		#region Clones
		///<summary>Add a clone. Null, with nothing written, without the permission. specialtyDefNum is saved with a clone made by the OpenPMS API only; else the
		///window saves it. actionWarn: shows what was left undone with a clone that was made (its insurance).</summary>
		public static Patient? AddClone(Patient patientMaster,Family? family,List<InsPlan>? listInsPlans,List<InsSub>? listInsSubs,List<Benefit>? listBenefits,
			long provNum,long clinicNum,long specialtyDefNum=0,Action<string>? actionWarn=null)
		{
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return null;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT: with its insurance coverage
				try {
					return FamilySaves.CreateClone(patientMaster.PatNum,provNum,clinicNum,specialtyDefNum);
				}
				catch(ApiException ex) when(ex.PatNumClone>0) {//made: a second try would make another one
					actionWarn?.Invoke(Lans.g("ControlFamily","The clone was made, but its insurance could not be copied. Click Synchronize to copy it."));
					return new Patient { PatNum=ex.PatNumClone };
				}
			}
			Patient patientClone=CreateCloneAndSynch(patientMaster,family,listInsPlans,listInsSubs,listBenefits,provNum,clinicNum);
			LogFamilyChange(patientClone.PatNum,"Patient added as a clone of "+RefPat(patientMaster.PatNum)+".");
			return patientClone;
		}

		///<summary>Break: a clone leaves its clone group; from the original, every link of the group is removed.</summary>
		public static bool BreakClones(Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.BreakClones(patient.PatNum);
				return true;
			}
			if(PatientLinks.IsPatientAClone(patient.PatNum)) {
				long patNumOriginal=PatientLinks.GetOriginalPatNumFromClone(patient.PatNum);
				PatientLinks.DeletePatNumTos(patient.PatNum,PatientLinkType.Clone);
				LogFamilyChange(patient.PatNum,"Patient is no longer a clone of "+RefPat(patNumOriginal)+".");
				return true;
			}
			List<long> listPatNumsClones=PatientLinks.GetPatNumsLinkedFrom(patient.PatNum,PatientLinkType.Clone);
			PatientLinks.DeletePatNumFroms(patient.PatNum,PatientLinkType.Clone);
			LogFamilyChange(patient.PatNum,"Patient no longer has clones. They were "+string.Join(", ",listPatNumsClones.Select(x => RefPat(x)))+".");
			return true;
		}

		///<summary>Synchronize: the patient's demographics and insurance plans to the other charts of the clone group. result says what changed, in words
		///for staff ("" when nothing did). Each chart changed has its own Audit Trail line. Surround with try/catch (ODException: the e-mail rule).
		///</summary>
		public static bool SynchronizeClones(Patient patient,Family family,List<InsPlan> listInsPlans,List<InsSub> listInsSubs,List<Benefit> listBenefits,
			List<PatPlan> listPatPlans,out string result,List<long>? listPatNumsGroup=null)
		{
			Meth.NoCheckMiddleTierRole();
			result="";
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				result=SynchClonesRouted(patient,listPatNumsGroup);
				return true;
			}
			result=SynchClonesWithPatient(patient,family,listInsPlans,listInsSubs,listBenefits,listPatPlans);
			return true;
		}

		///<summary>The API copies the demographics and the coverage to every chart of the clone group. What changed is worded as when the program copied them: from the
		///charts as they were before, and the coverage's lines as the API gives them.</summary>
		private static string SynchClonesRouted(Patient patient,List<long>? listPatNumsGroup) {
			if(listPatNumsGroup==null && FamilyRows.IsOn()) {
				throw new ArgumentNullException(nameof(listPatNumsGroup));//the module that is read through the API has them
			}
			if(listPatNumsGroup==null) {
				long patNumOriginal=PatientLinks.IsPatientAClone(patient.PatNum) ? PatientLinks.GetOriginalPatNumFromClone(patient.PatNum) : patient.PatNum;
				listPatNumsGroup=PatientLinks.GetPatNumsLinkedFromRecursive(patNumOriginal,PatientLinkType.Clone);
			}
			List<long> listPatNums=listPatNumsGroup.FindAll(x => x!=patient.PatNum);
			Patient[] arrayPatients=GetMultPats(listPatNums);
			List<PatientCloneSyncPatientsItem> listItems=FamilySaves.SyncClones(patient.PatNum);
			System.Text.StringBuilder stringBuilder=new System.Text.StringBuilder();
			for(int i=0;i<arrayPatients.Length;i++) {
				string changes=GetDemographicChangesText(SynchCloneDemographics(patient,arrayPatients[i],listPatNumsGroup[0]));//in memory: the API has written them. The original comes first in the group.
				PatientCloneSyncPatientsItem? item=listItems.Find(x => x.PatNum==arrayPatients[i].PatNum);
				changes=item!=null && item.Changes.Count>0 ? changes : "";
				changes+=string.Concat((item?.Coverage?.Lines??new List<string>()).Select(x => x+"\r\n"));
				if(!string.IsNullOrWhiteSpace(changes)) {
					stringBuilder.AppendLine(GetCloneChangesText(arrayPatients[i],changes));
				}
			}
			return stringBuilder.ToString();
		}
		#endregion Clones

		#region Delete
		///<summary>What stops a patient's delete, as the OpenPMS API answers it: the lines of GetDeleteBlockers, in their order. One that this program doesn't know is shown as it comes.</summary>
		public static List<string> GetDeleteBlockers(Api.ApiInUseException apiInUseException) {
			Meth.NoCheckMiddleTierRole();
			return apiInUseException.UsedByKinds.Select(x => Lans.g("ControlFamily",x.kind)+(x.kind=="eForms" || x.kind=="Images" ? ": "+x.count.ToString(CultureInfo.CurrentCulture) : "")).ToList();
		}

		///<summary>What stops a patient's delete, a line of the message for each kind. Empty: the patient may be deleted. Images (a mount counts as
		///one) and eForms are named with their number. Pending insurance does not stop it: it is deleted with the patient.</summary>
		public static List<string> GetDeleteBlockers(Patient patient,Family family) {
			Meth.NoCheckMiddleTierRole();
			long patNum=patient.PatNum;
			List<string> listLines=new List<string>();
			void AddIf(bool isFound,string text) {
				if(isFound) {
					listLines.Add(Lans.g("ControlFamily",text));
				}
			}
			void AddCount(int count,string text) {
				if(count>0) {
					listLines.Add(Lans.g("ControlFamily",text)+": "+count.ToString(CultureInfo.CurrentCulture));
				}
			}
			AddIf(Procedures.Refresh(patNum).Count>0,"Procedures");
			AddIf(Appointments.GetPatientData(patNum).Count>0,"Appointments");
			AddIf(Claims.Refresh(patNum).Count>0,"Claims");
			AddIf(Adjustments.Refresh(patNum).Length>0,"Adjustments");
			AddIf(PaySplits.Refresh(patNum).Length>0,"Payments");
			AddIf(ClaimProcs.Refresh(patNum).Count>0,"Procedures attached to claims");
			AddIf(Commlogs.Refresh(patNum).Count>0,"Commlog entries");
			AddIf(PayPlans.GetDependencyCount(patNum)>0,"Payment plans");
			//Has a patplan or is a subscriber to an insplan.
			AddIf(PatPlans.Refresh(patNum).Count>0 || InsSubs.RefreshForFam(family).Any(x => x.Subscriber==patNum),"Insurance plans");
			AddIf(RefAttaches.Refresh(patNum).Count>0,"Referrals");
			AddIf(MedicationPats.Refresh(patNum,false).Count>0,"Medications");
			AddIf(patNum==patient.SuperFamily,"Attached Super Family");
			AddIf(Sheets.GetForPatient(patNum).Count>0,"Sheets");
			AddCount(EForms.GetForPatient(patNum).Count,"eForms");
			AddCount(Documents.GetPatientData(patNum).Count(x => x.MountItemNum==0)+Mounts.GetPatientData(patNum).Count,"Images");
			AddIf(RepeatCharges.Refresh(patNum).Length>0,"Repeating Charges");
			AddIf(CreditCards.Refresh(patNum).Count>0,"Credit Cards");
			AddIf(RegistrationKeys.GetForPatient(patNum).Length>0,"Registration Keys");
			AddIf(PerioExams.HasPerio(patNum),"Perio Chart");
			AddIf(GetClonePatNumsAll(patNum).Count>1,"Attached Clones");//The list always includes the patient.
			AddIf(DiscountPlanSubs.GetDiscountPlanNumForPat(patNum)>0,"Discount Plan");
			AddIf(Allergies.GetAll(patNum,true).Any(),"Allergies");
			AddIf(Diseases.GetPatientDiseases(patNum,includeInactive:true).Any(),"Problems");
			return listLines;
		}

		///<summary>Delete in the Family module: the chart gets the status Deleted, leaves its family and super family, and its pending insurance is
		///deleted, as when a new patient is cancelled. GetDeleteBlockers comes first. The patient's columns are set here.</summary>
		public static bool DeleteFromFamily(Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(!CanEditFamilies()) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				FamilySaves.Delete(patient.PatNum);
				patient.PatStatus=PatientStatus.Deleted;
				patient.ChartNumber="";
				patient.ClinicNum=0;
				patient.FeeSched=0;
				patient.Guarantor=patient.PatNum;
				patient.SuperFamily=0;
				return true;
			}
			Patient patientOld=patient.Copy();
			patient.PatStatus=PatientStatus.Deleted;
			patient.ChartNumber="";
			patient.ClinicNum=0;
			patient.FeeSched=0;
			Popups.MoveForDeletePat(patient);//while the patient still names the family and super family
			patient.Guarantor=patient.PatNum;
			patient.SuperFamily=0;
			Update(patient,patientOld);
			InsPendings.DeleteForPatient(patient.PatNum);
			UpdateRecalls(patient,patientOld,"Family Module");//SP-RECALL: the OpenPMS API disables the deleted patient's recalls
			LogFamilyChange(patient.PatNum,"Patient deleted");
			return true;
		}
		#endregion Delete

		#region Helpers
		private static bool CanEditFamilies() {
			return Security.IsAuthorized(EnumPermType.PatientEdit,suppressMessage:true);
		}

		private static string RefPat(long patNum) {
			return RecordReferenceText.OfOrNone(RecordKind.Patient,patNum);
		}

		private static string Num(long num) {
			return num.ToString(CultureInfo.InvariantCulture);
		}

		private static void LogFamilyChange(long patNum,string logText) {
			SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,patNum,logText);
		}

		private static void LogMovedToFamily(Patient patientOld,Patient patient) {
			LogFamilyChange(patient.PatNum,"Patient moved from family of '"+Num(patientOld.Guarantor)+"' to existing family of '"+Num(patient.Guarantor)+"'");
		}

		private static void LogAddedToSuperFamily(long patNum,long superFamilyOld,long superFamily) {
			LogFamilyChange(patNum,Lans.g("ControlFamily","Patient added to superfamily. Previous superfamily guarantor:")+" "+RefPat(superFamilyOld)
				+Lans.g("ControlFamily",", and current superfamily guarantor:")+" "+RefPat(superFamily)+".");
		}
		#endregion Helpers
	}
}
