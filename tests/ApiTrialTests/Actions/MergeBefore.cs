// Merge Patients as the program did it before the API does it: the last version of this program that had it, the commit before 98d98f7c0 (Patients.MergeTwoPatients,
// Patients.MergeTwoPatientPointOfNoReturn, Patients.MoveEmailForMerge, PatientNotes.Merge and FormPatientMerge's image files, signals and log). For the trial's direct side only.
// What the move changed on purpose is done here as the API does it, so that the rest is compared; each such line says so (docs/port-notes/SP-STMT.md).
/*=============================================================================================================
Open Dental GPL license Copyright (C) 2003  Jordan Sparks, DMD.  http://www.open-dent.com,  www.docsparks.com
See header in FormOpenDental.cs for complete text.  Redistributions must retain this text.
===============================================================================================================*/
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;

namespace ApiTrialTests.Actions {
	public static class MergeBefore {
		///<summary>listFieldsFromMerged: the patient fields for which the window's question was answered Yes.</summary>
		public static void Merge(long patFrom,long patTo,List<string> listFieldsFromMerged) {
			Patient patientFrom=Patients.GetPat(patFrom);
			Patient patientTo=Patients.GetPat(patTo);
			long guarantorFrom=patientFrom.Guarantor;
			List<Task> listTasksPatient=Tasks.RefreshPatientTickets(patFrom);//Get this before the merge, because the merge updates Task.KeyNum.
			List<PatField> listPatFieldsTo=PatFields.Refresh(patTo).ToList();
			List<PatField> listPatFieldsToDelete=new List<PatField>();
			List<PatField> listPatFieldsToUpdate=new List<PatField>();
			foreach(PatField patFieldFrom in PatFields.Refresh(patFrom)) {
				List<PatField> listMatches=listPatFieldsTo.FindAll(x => x.FieldName==patFieldFrom.FieldName);
				if(listMatches.Count>0 && !listFieldsFromMerged.Contains(patFieldFrom.FieldName)) {
					continue;
				}
				patFieldFrom.PatNum=patTo;
				listPatFieldsToUpdate.Add(patFieldFrom);
				listPatFieldsToDelete.AddRange(listMatches);
			}
			MergeRecords(patTo,patFrom,listPatFieldsToDelete,listPatFieldsToUpdate);
			Signalods.SetInvalid(InvalidType.TaskPatient,KeyType.Undefined,patTo);//Ensure anyone viewing Patient tab of new pat gets refreshed.
			Signalods.Insert(listTasksPatient.Select(x => new Signalod { IType=InvalidType.Task,FKeyType=KeyType.Task,FKey=x.TaskNum,DateViewing=DateTime.MinValue }).ToArray());
			MoveFiles(patientFrom,patientTo);
			//The API's text names the merged chart by its number, not by the patient's name (owner, 2026-12-20).
			SecurityLogs.MakeLogEntry(EnumPermType.PatientMerge,patTo,"Patient: patient #"+patFrom+"\r\nPatNum From: "+patFrom+"\r\nPatNum To: "+patTo);
			//The program stored the balances when an account was opened next; the API does it at once.
			ServedBefore.ShowAccount(patTo);
			if(guarantorFrom!=patFrom && guarantorFrom!=Patients.GetPat(patTo).Guarantor) {
				ServedBefore.ShowAccount(guarantorFrom);
			}
		}

		///<summary>The images in a folder: moved into the kept patient's, under another name when it has a file of that name.</summary>
		private static void MoveFiles(Patient patientFrom,Patient patientTo) {
			if(PrefC.AtoZfolderUsed!=DataStorageType.LocalAtoZ) {
				return;
			}
			string atozPath=ImageStore.GetPreferredAtoZpath();
			string atozFrom=ImageStore.GetPatientFolder(patientFrom,atozPath);
			string atozTo=ImageStore.GetPatientFolder(patientTo,atozPath);
			if(atozFrom==atozTo) {
				DataCore.NonQ("UPDATE document SET PatNum="+POut.Long(patientTo.PatNum)+" WHERE PatNum="+POut.Long(patientFrom.PatNum));
				return;
			}
			foreach(string pathFrom in Directory.GetFiles(atozFrom)) {
				string fileName=Path.GetFileName(pathFrom);
				string destFileName=fileName;
				string destFilePath=ODFileUtils.CombinePaths(atozTo,fileName);
				if(File.Exists(destFilePath)) {
					destFileName=patientFrom.PatNum.ToString()+"_"+fileName;
					destFilePath=ODFileUtils.CombinePaths(atozTo,destFileName);
				}
				File.Copy(pathFrom,destFilePath);
				DataCore.NonQ("UPDATE document SET PatNum="+POut.Long(patientTo.PatNum)+",FileName='"+POut.String(destFileName)+"' WHERE PatNum="+POut.Long(patientFrom.PatNum)
					+" AND FileName='"+POut.String(fileName)+"'");
				File.Delete(pathFrom);
			}
		}

		private static CustReference? GetCustReference(long patNum) {
			return CustReferenceCrud.SelectMany("SELECT * FROM custreference WHERE PatNum="+POut.Long(patNum)+" ORDER BY DateMostRecent DESC").FirstOrDefault();
		}

		private static void MoveEmailForMerge(Patient patientFrom,Patient patientTo) {
			if(patientFrom==null || patientTo==null || string.IsNullOrEmpty(patientFrom.Email)) {
				return;
			}
			DataCore.NonQ("UPDATE patient SET Email='' WHERE PatNum="+POut.Long(patientFrom.PatNum));
			//The API names a chart in a log by its number as a reference, "patient #5" (owner, 2026-12-20).
			string logText="Patient merge: the e-mail address of patient #"+POut.Long(patientFrom.PatNum)+" was cleared";
			if(string.IsNullOrEmpty(patientTo.Email)) {
				DataCore.NonQ("UPDATE patient SET Email='"+POut.String(patientFrom.Email)+"' WHERE PatNum="+POut.Long(patientTo.PatNum));
				patientTo.Email=patientFrom.Email;
				logText+=" and given to the chart kept, which had none";
			}
			patientFrom.Email="";
			SecurityLogs.MakeLogEntry(EnumPermType.PatientMerge,patientTo.PatNum,logText+" (the address moves to the chart kept).");
		}

		private static void MergeNotes(Patient patFrom,Patient patTo) {
			PatientNote patNoteFrom=PatientNotes.Refresh(patFrom.PatNum,patFrom.Guarantor);//Never returns null.
			PatientNote patNoteTo=PatientNotes.Refresh(patTo.PatNum,patTo.Guarantor);//Never returns null.
			PatientNote patNoteToOld=patNoteTo.Copy();
			string strMergeDiv="\r\n";
			if(!string.IsNullOrEmpty(patNoteTo.FamFinancial)) {//FamFinancial
				patNoteTo.FamFinancial+=strMergeDiv;
			}
			patNoteTo.FamFinancial+=patNoteFrom.FamFinancial;
			//Skip ApptPhone, no longer used as of 4/2007.
			if(!string.IsNullOrEmpty(patNoteTo.Medical)) {//Medical
				patNoteTo.Medical+=strMergeDiv;
			}
			patNoteTo.Medical+=patNoteFrom.Medical;
			if(!string.IsNullOrEmpty(patNoteTo.Service)) {//Service
				patNoteTo.Service+=strMergeDiv;
			}
			patNoteTo.Service+=patNoteFrom.Service;
			if(!string.IsNullOrEmpty(patNoteTo.MedicalComp)) {//MedicalComp
				patNoteTo.MedicalComp+=strMergeDiv;
			}
			patNoteTo.MedicalComp+=patNoteFrom.MedicalComp;
			if(!string.IsNullOrEmpty(patNoteTo.Treatment)) {//Treatment
				patNoteTo.Treatment+=strMergeDiv;
			}
			patNoteTo.Treatment+=patNoteFrom.Treatment;
			if(string.IsNullOrEmpty(patNoteTo.ICEName)) {//ICEName, only change if patNotTo was not set.
				patNoteTo.ICEName+=patNoteFrom.ICEName;
			}
			if(string.IsNullOrEmpty(patNoteTo.ICEPhone)) {//ICEPhone, only change if patNotTo was not set.
				patNoteTo.ICEPhone+=patNoteFrom.ICEPhone;
			}
			if(patNoteTo.OrthoMonthsTreatOverride==-1) {//OrthoMonthsTreatOverride, only change if patNoteTo was not set.
				patNoteTo.OrthoMonthsTreatOverride=patNoteFrom.OrthoMonthsTreatOverride;
			}
			if(patNoteTo.DateOrthoPlacementOverride==DateTime.MinValue) {//DateOrthoPlacementOverride, only change if patNotTo was not set (owner, 2026-12-05: was !=, which overwrote a set date and never filled an unset one).
				patNoteTo.DateOrthoPlacementOverride=patNoteFrom.DateOrthoPlacementOverride;
			}
			PatientNotes.Update(patNoteTo,patNoteToOld,patTo.Guarantor);//Will cause the guarantor's FamFinancial field to be updated.
		}

		private static void MergeRecords(long patTo,long patFrom,List<PatField> patFieldsToDelete,List<PatField> patFieldsToUpdate) {
			string command="";
			//Update and remove all patfields that were added to the list above.
			for(int i=0;i<patFieldsToDelete.Count;i++) {
				PatFields.Delete(patFieldsToDelete[i]);
			}
			for(int j=0;j<patFieldsToUpdate.Count;j++) {
				PatFields.Update(patFieldsToUpdate[j]);
			}
			Patient patientFrom=Patients.GetPat(patFrom);
			Patient patientTo=Patients.GetPat(patTo);
			MoveEmailForMerge(patientFrom,patientTo);
			//CustReference.  We need to combine patient from and patient into entries to have the into patient information from both.
			CustReference? custRefFrom=GetCustReference(patientFrom.PatNum);
			CustReference? custRefTo=GetCustReference(patientTo.PatNum);
			if(custRefFrom!=null && custRefTo!=null) { //If either of these are null, do nothing.  This is an internal only table so we didn't bother fixing it/warning users here.
				CustReference newCustRef=new CustReference();
				newCustRef.CustReferenceNum=custRefTo.CustReferenceNum; //Use same primary key so we can update.
				newCustRef.PatNum=patientTo.PatNum;
				if(custRefTo.DateMostRecent > custRefFrom.DateMostRecent) {
					newCustRef.DateMostRecent=custRefTo.DateMostRecent; //Use the most recent date.
				}
				else {
					newCustRef.DateMostRecent=custRefFrom.DateMostRecent; //Use the most recent date.
				}
				if(custRefTo.Note=="") {
					newCustRef.Note=custRefFrom.Note;
				}
				else if(custRefFrom.Note=="") {
					newCustRef.Note=custRefTo.Note;
				}
				else {//Both entries have a note
					newCustRef.Note=(custRefTo.Note+" | "+custRefFrom.Note); /*Combine in a | delimited string*/
				}
				newCustRef.IsBadRef=(custRefFrom.IsBadRef || custRefTo.IsBadRef);  //If either entry is a bad reference, count as a bad reference.
				CustReferences.Update(newCustRef); //Overwrites the old custRefTo entry.
			}
			//Merge ehrpatient.  We only do something here if there is a FROM patient entry and no INTO patient entry, in which case we change the patnum on the row to bring it over.
			EhrPatient ehrPatFrom=EhrPatients.GetOne(patientFrom.PatNum);
			EhrPatient ehrPatTo=EhrPatients.GetOne(patientTo.PatNum);
			if(ehrPatFrom!=null && ehrPatTo==null) {  //There is an entry for the FROM patient, but not the INTO patient.
				ehrPatFrom.PatNum=patientTo.PatNum;
				//The program updated the row by its new number, which moved nothing; the owner chose the fix with the move (docs/port-notes/SP-STMT.md).
				DataCore.NonQ("UPDATE ehrpatient SET PatNum="+POut.Long(patTo)+" WHERE PatNum="+POut.Long(patFrom));
			}
			//Move the patient documents if they are stored in the database.
			//We do not have to worry about documents having the same name when storing within the database, only physical documents need to be renamed.
			//Physical documents are handled on the client side (not here) due to middle tier issues.
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				//Storing documents in the database.  Simply update the PatNum column accordingly. 
				//This query cannot be ran below where all the other tables are handled dyncamically because we do NOT want to update the PatNums in the case that documents are stored physically.
				command="UPDATE document "
					+"SET PatNum="+POut.Long(patTo)+" "
					+"WHERE PatNum="+POut.Long(patFrom);
				DataCore.NonQ(command);
			}
			//If the 'patFrom' had any ties to guardians, they should be deleted to prevent duplicate entries.
			command="DELETE FROM guardian"
				+" WHERE PatNumChild="+POut.Long(patFrom)
				+" OR PatNumGuardian="+POut.Long(patFrom);
			DataCore.NonQ(command);
			//Merge patient notes prior to updating the patient table, otherwise the wrong notes might bet set.
			MergeNotes(patientFrom,patientTo);
			//Update all guarantor foreign keys to change them from 'patFrom' to 
			//the guarantor of 'patTo'. This will effectively move all 'patFrom' family members 
			//to the family defined by 'patTo' in the case that 'patFrom' is a guarantor. If
			//the guarantor for 'patTo' is 'patFrom' then set the guarantor for the family instead to
			//'patTo'. If 'patFrom' is not a guarantor, then this command will have no effect and is
			//thus safe to always be run.
			long newGuarantor=patFrom==patientTo.Guarantor ? patientTo.PatNum : patientTo.Guarantor;
			List<Patient> listPatients=Patients.GetAllPatientsForGuarantor(patFrom);
			for(int i=0;i<listPatients.Count;i++) {
				Patient patientNew=listPatients[i].Copy();
				patientNew.Guarantor=newGuarantor; //Changing guarantor requires rehashing
				Patients.Update(patientNew,listPatients[i]);
			}
			//Update tables where the PatNum should be changed to the guarantor of the patient being merged into.
			//Only accomplishes anything if the patFrom is a guarantor. Otherwise, no effect.
			string[] listGuarantorToGuarantor={"famaging", "tsitranslog"};
			for(int i=0;i<listGuarantorToGuarantor.Length;i++) {
				command="UPDATE " +POut.String(listGuarantorToGuarantor[i]) + " "
					+"SET PatNum="+POut.Long(newGuarantor)+" "
					+"WHERE PatNum="+POut.Long(patFrom);
				DataCore.NonQ(command);
			}
			//At this point, the 'patFrom' is a regular patient and is absoloutely not a guarantor.
			//inssub.Subscriber is a hashed field and changes below, so remember patFrom's subscriber rows to rehash them afterwards.
			//Now modify all PatNum foreign keys from 'patFrom' to 'patTo' to complete the majority of the
			//merge of the records between the two accounts.			
			for(int i=0;i<Patients.StringArrayPatNumForeignKeys.Length;i++) {
				string[] tableAndKeyName=Patients.StringArrayPatNumForeignKeys[i].Split(new char[] {'.'});
				if((tableAndKeyName[0]=="supplyledger" || tableAndKeyName[0]=="supplyprocpending") && !InventoryTracking.IsInstalled()) {
					continue;//Inventory tracking (fork): a database without the inventory tables (a scratch database from the Open Dental schema).
				}
				command="UPDATE "+tableAndKeyName[0]
					+" SET "+tableAndKeyName[1]+"="+POut.Long(patTo)
					+" WHERE "+tableAndKeyName[1]+"="+POut.Long(patFrom);
				DataCore.NonQ(command);
			}
			//inspending rows moved with the loop above. A row whose patient is now also its subscriber must be Self.
			DataCore.NonQ("UPDATE inspending SET Relationship="+POut.Int((int)Relat.Self)+" WHERE PatNum="+POut.Long(patTo)
				+" AND PatNumSubscriber="+POut.Long(patTo)+" AND Relationship!="+POut.Int((int)Relat.Self));
			//Update the 'HasIns' column, and handle discount plans.
			//If the combined patient has insurance, we want to make sure we update 'HasIns' and 
			//remove any discount plan. If the combined patient has no insurance, only merge in 
			//the 'patFrom' discount plan if 'patTo' doesn't have a discount plan already.
			if(PatPlans.GetPatPlansForPat(patTo).Count>0) { //If the merged patient has insurance
				//Set HasIns to true
				command="UPDATE patient "
					+"SET HasIns='I' "
					+"WHERE PatNum="+POut.Long(patTo);
				DataCore.NonQ(command);
				//Remove discount plans if necessary
				if(DiscountPlanSubs.HasDiscountPlan(patTo)) {
					DiscountPlanSubs.DeleteForPatient(patTo);
				}
			}
			else if(!DiscountPlanSubs.HasDiscountPlan(patTo)) { //If patTo has no discount plan or insurance
				//Set the discount plan if there isn't one already
				command="UPDATE discountplansub "
					+"SET PatNum="+POut.Long(patTo)+" "
					+"WHERE PatNum="+POut.Long(patFrom);
				DataCore.NonQ(command);
			}
			//Clean up any remaining discount plans on the old patient.
			if(DiscountPlanSubs.HasDiscountPlan(patFrom)) {
				DiscountPlanSubs.DeleteForPatient(patFrom);
			}
			//We have to move over the tasks belonging to the 'patFrom' patient in a seperate step because
			//the KeyNum field of the task table might be a foreign key to something other than a patnum,
			//including possibly an appointment number.
			command="UPDATE task "
				+"SET KeyNum="+POut.Long(patTo)+" "
				+"WHERE KeyNum="+POut.Long(patFrom)+" AND ObjectType="+((int)TaskObjectType.Patient);
			DataCore.NonQ(command);
			//We have to move over the tasks belonging to the 'patFrom' patient in a seperate step because the KeyNum field of the taskhist table might be 
			//  a foreign key to something other than a patnum, including possibly an appointment number.
			command="UPDATE taskhist "
				+"SET KeyNum="+POut.Long(patTo)+" "
				+"WHERE KeyNum="+POut.Long(patFrom)+" AND ObjectType="+((int)TaskObjectType.Patient);
			DataCore.NonQ(command);
			//We have to move over the tasks belonging to the 'patFrom' patient in a seperate step because the IDInternal field of the oidexternal table 
			//  might be a foreign key to something other than a patnum depending on the IDType
			//There are 4 cases:
			//1) Neither patTo nor patFrom have used DoseSpot.  In this case, there is nothing to do.
			//2) Only patTo has used DoseSpot and patFrom has not.  Nothing to do.
			//3) Only patFrom has used DoseSpot and patTo has not.  Move the DoseSpot OID for patFrom to patTo, to preserve DoseSpot eRx history when clicking through.
			//4) Both patTo and patFrom have used DoseSpot.  Do nothing.  DoseSpot history for patFrom will be archived and no longer used.
			OIDExternal doseSpotRoot=DoseSpot.GetDoseSpotRootOid();
			bool hasPatToUsedDoseSpot=false;
			if(doseSpotRoot!=null) {
				OIDExternal oidPatTo=DoseSpot.GetDoseSpotPatID(patTo);
				hasPatToUsedDoseSpot=(oidPatTo!=null);
			}
			command="UPDATE oidexternal "
				+"SET IDInternal="+POut.Long(patTo)+" "
				+"WHERE IDInternal="+POut.Long(patFrom)+" AND IDType='"+(IdentifierType.Patient.ToString())+"' "
				+(hasPatToUsedDoseSpot?"AND rootExternal!='"+DoseSpot.GetDoseSpotRoot()+"."+POut.Int((int)IdentifierType.Patient)+"'":"");
			DataCore.NonQ(command);
			//Mark the patient where data was pulled from as archived unless the patient is already marked as deceased.
			//We need to have the patient marked either archived or deceased so that it is hidden by default, and
			//we also need the customer to be able to access the account again in case a particular table gets missed
			//in the merge tool after an update to Open Dental. This will allow our customers to remerge the missing
			//data after a bug fix is released. 
			command="UPDATE patient "
				+"SET PatStatus="+((int)PatientStatus.Archived)+" "
				+"WHERE PatNum="+POut.Long(patFrom)+" "
				+"AND PatStatus!="+((int)PatientStatus.Deceased);
			DataCore.NonQ(command);
			//Set remove PatFrom from the superfamily if they currently belong in one by setting patient.SuperFamily to 0.
			if(patientFrom.SuperFamily!=0) {
				command="UPDATE patient SET patient.SuperFamily=0 WHERE patient.PatNum="+POut.Long(patFrom)+";";
				DataCore.NonQ(command);
			}
			//Update patplan.Ordinal in case multiple patplans wound up with the same Ordinal
			List<PatPlan> listPatPlans=PatPlans.GetPatPlansForPat(patTo).OrderBy(x => x.Ordinal).ToList();
			PatPlan patPlanPrimary=listPatPlans.FirstOrDefault();
			if(patPlanPrimary != null) {
				PatPlans.SetOrdinal(patPlanPrimary.PatPlanNum,patPlanPrimary.Ordinal);//Will reset all other Ordinals to consecutive values.
			}
			//This updates the referrals with the new patient information from the merge.
			Referral referral=Referrals.GetFirstOrDefault(x => x.PatNum==patFrom);
			if(referral!=null) {
				Referral referralOld=referral.Copy();
				referral.PatNum=patientTo.PatNum;
				referral.LName=patientTo.LName;
				referral.FName=patientTo.FName;
				referral.MName=patientTo.MiddleI;
				referral.Address=patientTo.Address;
				referral.Address2=patientTo.Address2;
				referral.City=patientTo.City;
				referral.ST=patientTo.State;
				referral.SSN=patientTo.SSN;
				referral.Zip=patientTo.Zip;
				referral.Telephone=ReferralPhones.FromPatientPhone(patientTo.HmPhone);//25.4: the same copy as Edit Referral (up to 30 characters)
				referral.EMail=patientTo.Email;
				Referrals.Update(referral,referralOld);
				Referrals.RefreshCache();
			}
			ServedBefore.SynchRecalls(patTo);  //Update patient's recalls now that merge is completed.
			//Delete all Clone PatientLinks for this patient, it has been merged into another patient.
			PatientLinks.DeletePatNumTos(patFrom,PatientLinkType.Clone);
			//Delete any existing PatientLinks between these two patients of type Clone.
			DataCore.NonQ("DELETE FROM patientlink WHERE ((PatNumTo="+POut.Long(patFrom)+" AND PatNumFrom="+POut.Long(patTo)+") "
				+"OR (PatNumTo="+POut.Long(patTo)+" AND PatNumFrom="+POut.Long(patFrom)+")) AND LinkType="+POut.Int((int)PatientLinkType.Clone));
			//Create a link from the from patient to the to patient.
			PatientLink patLink=new PatientLink();
			patLink.PatNumFrom=patFrom;
			patLink.PatNumTo=patTo;
			patLink.LinkType=PatientLinkType.Merge;
			PatientLinks.Insert(patLink);
			//Update any remaining Clones PatientLinks and set their PatNumFrom fields to the merged into patnum. The clones will now be cloned from the merged into patient.
			DataCore.NonQ("UPDATE patientlink SET PatNumFrom="+POut.Long(patTo)+" WHERE PatNumFrom="+POut.Long(patFrom)+" AND LinkType="+POut.Int((int)PatientLinkType.Clone));
		}
	}
}
