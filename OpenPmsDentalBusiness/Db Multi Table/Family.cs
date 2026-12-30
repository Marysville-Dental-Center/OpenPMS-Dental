using CodeBase;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness
{
	///<summary>Family is now Deprecated. We will just use a list of patients from now on. We already have methods for converting patients to name strings, etc. Other methods that are currently in family simply belong in the Patients class.</summary>
	public class Family{
		///<summary></summary>
		public Family(){
			ListPats=new Patient[0];
		}

		///<summary></summary>
		public Family(List<Patient> listPats){
			ListPats=listPats.ToArray();
		}

		///<summary>List of patients in the family.</summary>
		public Patient[] ListPats;

		///<summary>READS-EDITPAT: the names of those who aren't of the family and stand beside it (somebody's guardian, a responsible party), as the answer of the OpenPMS API told them. Null: the database is
		///asked for them.</summary>
		private List<Patient> _listPatientsOther;

		///<summary>From then on the names of others come from here, and one who is not here has none, as one whose chart is gone.</summary>
		public void SetPatientsOther(List<Patient> listPatientsOther) {
			_listPatientsOther=listPatientsOther;
		}

		private Patient GetOther(long patNum) {
			return _listPatientsOther==null ? GetLim(patNum) : _listPatientsOther.Find(x => x.PatNum==patNum)??new Patient();
		}

		///<summary>The guarantor of the family.</summary>
		public Patient Guarantor {
			get {
				return ListPats.FirstOrDefault(x => x.Guarantor==x.PatNum);
			}
		}

		///<summary>Tries to get the LastName,FirstName of the patient from this family.  If not found, then gets the name from the database.</summary>
		public string GetNameInFamLF(long myPatNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<ListPats.Length;i++){
				if(ListPats[i].PatNum==myPatNum){
					return ListPats[i].GetNameLF();
				}
			}
			return GetOther(myPatNum).GetNameLF();
		}

		///<summary>Gets last, (preferred) first middle</summary>
		public string GetNameInFamLFI(int myi){
			Meth.NoCheckMiddleTierRole();
			return Patients.GetNameLF(ListPats[myi].LName,ListPats[myi].FName,ListPats[myi].Preferred,ListPats[myi].MiddleI);
		}

		///<summary>Gets a formatted name from the family list.  If the patient is not in the family list, then it gets that info from the database.</summary>
		public string GetNameInFamFL(long myPatNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<ListPats.Length;i++){
				if(ListPats[i].PatNum==myPatNum){
					return ListPats[i].GetNameFL();
				}
			}
			return GetOther(myPatNum).GetNameFL();
		}

		///<summary>Gets a formatted name from the family list.  If the patient is not in the family list, then it gets that info from the database.</summary>
		public string GetNameInFamFLnoPref(long myPatNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<ListPats.Length;i++) {
				if(ListPats[i].PatNum==myPatNum) {
					return ListPats[i].GetNameFLnoPref();
				}
			}
			return GetOther(myPatNum).GetNameFLnoPref();
		}

		///<summary>Gets (preferred)first middle last</summary>
		public string GetNameInFamFLI(int myi){
			Meth.NoCheckMiddleTierRole();
			string retStr="";
			if(!string.IsNullOrEmpty(ListPats[myi].Preferred)){
				retStr="'"+ListPats[myi].Preferred+"' ";
			}
			retStr+=Patients.GetNameFLnoPref(ListPats[myi].LName,ListPats[myi].FName,ListPats[myi].MiddleI);
			return retStr;
		}

		///<summary>Gets first name from the family list.  If the patient is not in the family list, then it gets that info from the database.  Includes preferred.</summary>
		public string GetNameInFamFirst(long myPatNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<ListPats.Length;i++){
				if(ListPats[i].PatNum==myPatNum){
					return ListPats[i].GetNameFirst();
				}
			}
			return GetOther(myPatNum).GetNameFirst();
		}

		///<summary>Gets first name from the family list.  If the patient is not in the family list, then it gets that info from the database.  Includes preferred and last name.</summary>
		public string GetNameInFamFirstOrPreferredOrLast(long myPatNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i = 0;i<ListPats.Length;i++) {
				if(ListPats[i].PatNum==myPatNum) {
					return ListPats[i].GetNameFirstOrPreferredOrLast();
				}
			}
			return GetOther(myPatNum).GetNameFirstOrPreferredOrLast();
		}

		///<summary>Returns a list of all PatNums for the family.</summary>
		public List<long> GetPatNums() {
			if(ListPats.IsNullOrEmpty()) {
				return new List<long>();
			}
			return ListPats.Select(x => x.PatNum).Distinct().ToList();
		}

		///<summary>The index of the patient within the family.  Returns -1 if not found.</summary>
		public int GetIndex(long patNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<ListPats.Length;i++){
				if(ListPats[i].PatNum==patNum){
					return i;
				}
			}
			return -1;
		}

		///<summary>Gets a copy of a specific patient from within the family. Does not make a call to the database.</summary>
		public Patient GetPatient(long patNum) {
			Meth.NoCheckMiddleTierRole();
			Patient retVal=null;
			for(int i=0;i<ListPats.Length;i++){
				if(ListPats[i].PatNum==patNum){
					retVal=ListPats[i].Copy();
					break;
				}
			}
			return retVal;
		}

		/// <summary>Duplicate of the same class in Patients.  Gets nine of the most useful fields from the db for the given patnum.</summary>
		public static Patient GetLim(long patNum) {
			if(patNum!=0 && Api.PatientsArea.PatientRows.IsOn()) {//PLAIN-READS
				Patient patient=Api.PatientsArea.PatientRows.Get(patNum);
				return patient==null ? new Patient()
					: Api.PatientsArea.PatientRows.ToLim(patient,Api.PatientsArea.PatientRows.ColumnsLim.Where(x => x!=nameof(Patient.Birthdate) && x!=nameof(Patient.ClinicNum)));
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Patient>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(patNum==0){
				return new Patient();
			}
			string command= 
				"SELECT PatNum,LName,FName,MiddleI,Preferred,CreditType,Guarantor,HasIns,SSN " 
				+"FROM patient "
				+"WHERE PatNum = '"+patNum.ToString()+"'";
 			DataTable table=Db.GetTable(command);
			if(table.Rows.Count==0){
				return new Patient();
			}
			Patient Lim=new Patient();
			Lim.PatNum     = PIn.Long  (table.Rows[0][0].ToString());
			Lim.LName      = PIn.String(table.Rows[0][1].ToString());
			Lim.FName      = PIn.String(table.Rows[0][2].ToString());
			Lim.MiddleI    = PIn.String(table.Rows[0][3].ToString());
			Lim.Preferred  = PIn.String(table.Rows[0][4].ToString());
			Lim.CreditType = PIn.String(table.Rows[0][5].ToString());
			Lim.Guarantor  = PIn.Long  (table.Rows[0][6].ToString());
			Lim.HasIns     = PIn.String(table.Rows[0][7].ToString());
			Lim.SSN        = PIn.String(table.Rows[0][8].ToString());
			return Lim;
		}

		public bool IsInFamily(long patNum) {
			return ListPats.Any(x => x.PatNum==patNum);
		}

		public bool HasArchivedMember() {
			return ListPats.Any(x => x.PatStatus==PatientStatus.Archived);
		}

		///<summary>Replaces all patient family fields in the given message with the given patient's family information.  Returns the resulting string.
		///Replaces: [FamilyList]</summary>
		public static string ReplaceFamily(string message,Patient pat,EmailType emailType=EmailType.Regular,bool isLast=true,MessageFacts messageFacts=null) {
			if(pat==null) {
				return message;
			}
			Family fam=messageFacts!=null ? new Family(messageFacts.ListFamily) : Patients.GetFamily(pat.PatNum);
			string retVal=message;
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[FamilyList]",string.Join(",",(fam?.ListPats??new Patient[0])
				.Select(x => Patients.GetNameFirstOrPrefML(x.LName,x.FName,x.Preferred,x.MiddleI))),emailType);
			return ReplaceTags.Finish(retVal,isLast);
		}

	}
}
