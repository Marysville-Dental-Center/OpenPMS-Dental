using System;
using System.Collections;
using System.Data;
using System.Reflection;
using DataConnectionBase;

namespace OpenPmsDentalBusiness{
	
	
	///<summary></summary>
	public class PatientNotes{
		///<summary></summary>
		public static PatientNote GetPatientData(long patNum,long guarantor) {
			Meth.NoCheckMiddleTierRole();
			return Refresh(patNum,guarantor);
		}

		///<summary>Gets the PatientNote for the patient passed in.
		///Inserts a row into the database for the patient AND for the guarantor passed in if one does not exist for either.
		///The PatientNote returned always has the guarantor's FamFinancial value which should always override all family member's value.</summary>
		public static PatientNote Refresh(long patNum,long guarantor) {
			//RemotingRole check is needed here even though this method does not run methods, it does however call multiple private methods.
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<PatientNote>(MethodBase.GetCurrentMethod(),patNum,guarantor);
			}
			if(guarantor==0) {
				guarantor=patNum;//A patient who has no guarantor yet is their own. Never a row for patient 0.
			}
			PatientNote patientNote=GetOne(patNum);
			if(patientNote==null) {
				InsertRowIfDirect(patNum);
				//Do NOT go back to the database to get the newly inserted row because there could be replication delay for larger customers.
				//Instead, just fill in the patientNote object with default values.
				patientNote=new PatientNote();
				patientNote.PatNum=patNum;
			}
			PatientNote patientNoteGuarantor;
			//Check to see if the patient passed in IS the guarantor.
			if(patNum==guarantor) {
				//Do NOT try and insert yet another row for the guarantor if the guarantor IS the patient that we just inserted a new row for.
				//Make a deep copy of the current patientNote instead.
				patientNoteGuarantor=patientNote.Copy();
			}
			else {//Guarantor is a different patient than the patNum passed in.
				patientNoteGuarantor=GetOne(guarantor);
				if(patientNoteGuarantor==null) {
					InsertRowIfDirect(guarantor);
					//Do NOT go back to the database to get the newly inserted row because there could be replication delay for larger customers.
					//Instead, just fill in the patientNote object with default values.
					patientNoteGuarantor=new PatientNote();
					patientNoteGuarantor.PatNum=guarantor;
				}
			}
			//Always override the family memeber's FamFinancial value with that of the guarantors (old behavior).
			patientNote.FamFinancial=patientNoteGuarantor.FamFinancial;
			return patientNote;
		}

		///<summary>Writes only what differs from patientNoteOld, the row as the caller read it: the patient's own columns on the patient's row, and
		///the family's financial note on the guarantor's row. What other windows and computers saved meanwhile (another note, the ortho chart's lock)
		///is kept. Several windows share one row, so there is no update without the old row.</summary>
		public static void Update(PatientNote patientNote,PatientNote patientNoteOld,long guarantor) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),patientNote,patientNoteOld,guarantor);
				return;
			}
			patientNote.FamFinancial=TypedNotes.OfFamily(patientNote.FamFinancial,() => patientNoteOld.FamFinancial,patientNote.PatNum);
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: the family's financial note goes to the row of the patient's guarantor
				Api.PatientsArea.PatientSaves.UpdateNote(patientNote,patientNoteOld);
				return;
			}
			PatientNote patientNoteNew=patientNote.Copy();
			patientNoteNew.Medical=KeepIfSameText(patientNoteOld.Medical,patientNote.Medical);
			patientNoteNew.Service=KeepIfSameText(patientNoteOld.Service,patientNote.Service);
			patientNoteNew.MedicalComp=KeepIfSameText(patientNoteOld.MedicalComp,patientNote.MedicalComp);
			patientNoteNew.Treatment=KeepIfSameText(patientNoteOld.Treatment,patientNote.Treatment);
			Crud.PatientNoteCrud.Update(patientNoteNew,patientNoteOld);//FamFinancial gets skipped
			if(KeepIfSameText(patientNoteOld.FamFinancial,patientNote.FamFinancial)==patientNoteOld.FamFinancial) {
				return;
			}
			if(guarantor==0) {
				guarantor=patientNote.PatNum;
			}
			string command = "UPDATE patientnote SET "
				+ "FamFinancial = '"+POut.String(patientNote.FamFinancial)+"'"
				+" WHERE patnum = '"+POut.Long   (guarantor)+"'";
			Db.NonQ(command);
		}

		///<summary>The treatment note alone, which the Chart shows in a box of its own. Through the OpenPMS API another text that somebody else has saved since patientNoteOld was read is never written over: then
		///ApiFieldsChangedException, whose Accept takes it into patientNoteOld. Saved, patientNoteOld has the new text, for the next save.</summary>
		public static void UpdateTreatment(PatientNote patientNote,PatientNote patientNoteOld,long guarantor) {
			Meth.NoCheckMiddleTierRole();
			if(Api.PatientsArea.PatientCalls.IsRouted()) {
				Api.Rows.ChangedFields.SaveRow(patientNote,patientNoteOld,"patient's note");
				return;
			}
			Update(patientNote,patientNoteOld,guarantor);
			patientNoteOld.Treatment=patientNote.Treatment;
		}

		///<summary>The old text when the new one differs only in its line ends (a text box gives back \n for the \r\n it was given) or in null against
		///empty, else the new one: a note that nobody changed is not written again.</summary>
		private static string KeepIfSameText(string textOld,string textNew) {
			Meth.NoCheckMiddleTierRole();//Private static method.
			if((textOld??"").Replace("\r\n","\n")==(textNew??"").Replace("\r\n","\n")) {
				return textOld;
			}
			return textNew;
		}

		///<summary>Gets the PatientNote for the patient passed in.  The FamFinancial note could be incorrect.
		///Users should call Refresh() to get the correct PatientNote for the patient and guarantor combo.</summary>
		private static PatientNote GetOne(long patNum) {
			Meth.NoCheckMiddleTierRole();//Private static method.
			if(Api.PatientsArea.PatientRows.IsOn()) {//PLAIN-READS
				return Api.Rows.ApiRows.Get<PatientNote>(patNum);
			}
			string command="SELECT * FROM patientnote WHERE PatNum = "+POut.Long(patNum);
			return Crud.PatientNoteCrud.SelectOne(command);
		}

		///<summary>MA-ROUTE-PAT: a read makes no row once the OpenPMS API writes the table: the API makes it with the first note.</summary>
		private static void InsertRowIfDirect(long patNum) {
			if(Api.PatientsArea.PatientCalls.IsDirect()) {
				InsertRow(patNum);
			}
		}

		///<summary></summary>
		private static void InsertRow(long patNum) {
			Meth.NoCheckMiddleTierRole();//Private static method.
			//Random keys not necessary to check because of 1:1 patNum.
			//However, this is a lazy insert, so multiple locations might attempt it.
			//Just in case, we will have it fail silently.
			try {
				string command="INSERT INTO patientnote (PatNum,SecDateTEntry) VALUES('"+patNum+"',"+DbHelper.Now()+")";
				if(DataConnection.DBtype==DatabaseType.MySql) {
					//We may need to do this in Oracle in the future as well.
					//If using Replication, then we need to watch for duplicate errors, because the insert is lazy.
					//Replication servers can insert a patient note with a primary key belonging to another replication server's key range.
					command+=" ON DUPLICATE KEY UPDATE PatNum='"+patNum+"'";
				}
				Db.NonQ(command);
			}
			catch {
				//Fail Silently.
			}			
		}

		///<summary>patientnote.UserNumOrthoLocked value: nobody holds the ortho chart lock.</summary>
		public const long ORTHO_LOCK_NONE=0;
		///<summary>patientnote.UserNumOrthoLocked value: another session with the same user name just took control.</summary>
		public const long ORTHO_LOCK_SAME_USER_TAKEOVER=-1;
		///<summary>patientnote.UserNumOrthoLocked value (Open Dental 25.1 description): the workstation holding the lock switched users locally to sign an
		///ortho chart row. It is held while that switch is in effect, and other workstations treat it as a held lock.</summary>
		public const long ORTHO_LOCK_LOCAL_SWITCH=-5;

		///<summary>True when the UserNumOrthoLocked value means someone holds the ortho chart lock. Every value but 0 does, including -1 and -5.</summary>
		public static bool IsOrthoLockHeld(long userNumOrthoLocked) {
			Meth.NoCheckMiddleTierRole();
			return userNumOrthoLocked!=ORTHO_LOCK_NONE;
		}

		///<summary>Who holds the ortho chart lock, for the "Locked by" label. getUserName turns a UserNum into a name.</summary>
		public static string GetOrthoLockedByText(long userNumOrthoLocked,Func<long,string> getUserName) {
			Meth.NoCheckMiddleTierRole();
			if(userNumOrthoLocked==ORTHO_LOCK_NONE) {
				return Lans.g("PatientNotes","Nobody");
			}
			if(userNumOrthoLocked==ORTHO_LOCK_LOCAL_SWITCH) {
				return Lans.g("PatientNotes","a workstation that changed user to sign");
			}
			if(userNumOrthoLocked==ORTHO_LOCK_SAME_USER_TAKEOVER) {
				return Lans.g("PatientNotes","another session of the same user");
			}
			return getUserName(userNumOrthoLocked);
		}

		///<summary>Returns 0 if not locked. This gets hit every 4 seconds by every open ortho chart, but that's a pretty low load.</summary>
		public static long GetUserNumOrthoLocked(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: writes nothing. Never on a window's own thread (OrthoChartLockWatch).
				return Api.PatientsArea.PatientSaves.GetOrthoLock(patNum);
			}
			string command = "SELECT UserNumOrthoLocked FROM patientnote "
				+" WHERE PatNum = '"+POut.Long (patNum)+"'";
			string raw=Db.GetScalar(command);
			if(raw is null){
				InsertRow(patNum);
				return 0;
			}
			return PIn.Long(raw);
		}

		///<summary>Returns what is stored then: userNum, but through the OpenPMS API the signed-in user for any user.</summary>
		public static long SetUserNumOrthoLocked(long patNum,long userNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),patNum,userNum);
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				return Api.PatientsArea.PatientSaves.SetOrthoLock(patNum,userNum);
			}
			string command = "UPDATE patientnote "
				+" SET UserNumOrthoLocked= '"+POut.Long (userNum)+"'"
				+" WHERE PatNum = '"+POut.Long (patNum)+"'";
			Db.NonQ(command);
			return userNum;
		}


	}
}










