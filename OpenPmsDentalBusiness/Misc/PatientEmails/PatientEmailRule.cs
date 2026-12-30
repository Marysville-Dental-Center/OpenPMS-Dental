// UNIQUE-EMAIL (docs/specs/unique-patient-email.md; owner, 2026-12-05): no two patients share an e-mail address; NonPatient, Archived and
// Deleted charts are exempt (owner, 2026-12-05: "allow nonpatient, deleted and archived patient"). Held by the unique key portal_active_email_uniq on the patient portal column patient._portal_active_email (schema step 2026120501). This class
// has the rule's message, the duplicate-key test, the read of every shared address (the check before the upgrade and the report) and the
// look-up of the patient who has an address (the checks before a save). Patient data never goes into a log here: counts and PatNums only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using MySqlConnector;
using OpenPmsDentalBusiness.ForkMigrations;

namespace OpenPmsDentalBusiness {
	///<summary>A patient whose e-mail address another patient also has.</summary>
	[Serializable]
	public class PatientEmailShared {
		///<summary>The address as the key compares it: one spelling per group (the database's), so rows with the same GroupEmail share it.</summary>
		public string GroupEmail="";
		public long PatNum;
		public string LName="";
		public string FName="";
		public PatientStatus PatStatus;
		public DateTime Birthdate;
		///<summary>Read through the OpenPMS API, which has no birth date for a user who may not see it: Birthdate is empty then, and the mask is shown.</summary>
		public bool IsBirthdateHidden;
		///<summary>The patient's own spelling of the address (it may differ from GroupEmail in case or trailing spaces).</summary>
		public string Email="";
	}

	///<summary>The texts of the window of shared addresses (FormPatientEmailShared). Pure.</summary>
	public static class PatientEmailSharedText {
		public static string GetIntro(bool isUpgrade,int countAddresses,int countPatients) {
			string counts=countPatients.ToString(CultureInfo.InvariantCulture)+" "+Lans.g("Patients","patients share")+" "
				+countAddresses.ToString(CultureInfo.InvariantCulture)+" "+Lans.g("Patients","e-mail address(es).");
			if(isUpgrade) {
				return Lans.g("Patients","The update cannot run yet:")+" "+counts+" "+Lans.g("Patients","Each patient needs a different one, or none. "
					+"Nothing was changed. Print or export this list, correct these patients in the release you ran before, then start this one again.");
			}
			if(countPatients==0) {
				return Lans.g("Patients","No two patients share an e-mail address.");
			}
			return counts+" "+Lans.g("Patients","Each patient must have a different e-mail address, or none: change them in Edit Patient.");
		}

		///<summary>For Adopt Database, before anything is changed.</summary>
		public static string GetIntroAdoption(int countAddresses,int countPatients) {
			return Lans.g("Patients","The database cannot be adopted yet:")+" "+countPatients.ToString(CultureInfo.InvariantCulture)+" "+Lans.g("Patients","patients share")+" "
				+countAddresses.ToString(CultureInfo.InvariantCulture)+" "+Lans.g("Patients","e-mail address(es).")+" "+Lans.g("Patients","Each patient needs a different one, or none. "
				+"Nothing was changed. Print or export this list, correct these patients in Open Dental, then restore a new copy and adopt that.");
		}
	}

	public static class PatientEmailRule {
		///<summary>The schema step that sets the rule (db/migrations/2026120501_patient_email_unique.sql).</summary>
		public const string STEP_LEVEL="2026120501";
		///<summary>The program's exit code when the upgrade stops because patients share an address (ForkVersionGuard's codes are 170 to 176).
		///</summary>
		public const int EXIT_CODE_SHARED_EMAILS=177;
		///<summary>The statuses the rule exempts (the column is NULL for them): NonPatient (1), Archived (3) and Deleted (4). A merge archives the chart it
		///merges from.</summary>
		public static readonly PatientStatus[] ArrayStatusesExempt={ PatientStatus.NonPatient,PatientStatus.Archived,PatientStatus.Deleted };
		///<summary>The SQL condition on PatStatus for the charts the rule covers, the same as the column's expression and the step's check.</summary>
		public const string SQL_COVERED="`PatStatus` NOT IN (1,3,4)";
		///<summary>Every patient whose non-empty address another patient has, among the charts the rule covers, compared as the key compares (the
		///column's collation: case and trailing spaces ignored), by address then PatNum. The same comparison as the step's check line.</summary>
		public const string SQL_SHARED="SELECT d.`Email` GroupEmail,p.`PatNum`,p.`LName`,p.`FName`,p.`PatStatus`,p.`Birthdate`,p.`Email` "
			+"FROM `patient` p INNER JOIN (SELECT `Email` FROM `patient` WHERE `Email`<>'' AND "+SQL_COVERED+" GROUP BY `Email` HAVING COUNT(*)>1) d "
			+"ON p.`Email`=d.`Email` WHERE p."+SQL_COVERED+" ORDER BY d.`Email`,p.`PatNum`";

		///<summary>Whether the rule exempts a chart of this status (it may share an address).</summary>
		public static bool IsExempt(PatientStatus patientStatus) {
			return ArrayStatusesExempt.Contains(patientStatus);
		}

		///<summary>The rule's one message: who already has the address, by name and birth date (NAMES: never the internal number), the birth date only where this user may see it.</summary>
		public static string GetMessage(string lName,string fName,DateTime birthdate) {
			return GetMessage(lName,fName,birthdate,Patients.IsBirthdateHidden());
		}

		public static string GetMessage(string lName,string fName,DateTime birthdate,bool isBirthdateHidden) {
			string born=birthdate.Year>1880 && !isBirthdateHidden ? ", "+Lans.g("Patients","born")+" "+birthdate.ToShortDateString() : "";
			return GetMessage(lName+", "+fName+born);
		}

		///<summary>name: as it is shown.</summary>
		private static string GetMessage(string name) {
			return Lans.g("Patients","This e-mail address is already on another patient's chart:")+" "+name+". "
				+Lans.g("Patients","Each patient must have a different e-mail address, or none (Non-patient, Archived and Deleted charts are exempt).");
		}

		///<summary>True for MariaDB's duplicate-entry error (1062) on the rule's key only.</summary>
		public static bool IsDuplicateKeyError(Exception? ex) {
			return ex is MySqlException mySqlException && mySqlException.Number==1062
				&& mySqlException.Message.Contains(SchemaVerifier.PortalActiveEmailIndex,StringComparison.Ordinal);
		}

		///<summary>Whether the database has the rule's key yet (the step ran). Before it, nothing is checked, as the database allows the save.</summary>
		public static bool IsKeyPresent() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod());
			}
			if(Api.PatientsArea.FamilyRows.IsOn()) {
				return true;//the OpenPMS API applies the step when it is installed
			}
			string command="SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='patient' "
				+"AND INDEX_NAME='"+SchemaVerifier.PortalActiveEmailIndex+"'";
			return Db.GetLong(command)>0;
		}

		///<summary>Every patient who shares an address with another (SQL_SHARED). Empty when none. listClinicNums (Clinics.GetClinicNumsOfAll): only patients of these clinics.
		///Empty means no limit.</summary>
		public static List<PatientEmailShared> GetShared(List<long>? listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<PatientEmailShared>>(MethodBase.GetCurrentMethod(),listClinicNums);
			}
			DataTable table=Db.GetTable("SELECT s.* FROM ("+SQL_SHARED+") s INNER JOIN patient ON patient.PatNum=s.PatNum WHERE TRUE"
				+Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums)+" ORDER BY s.GroupEmail,s.PatNum");
			List<PatientEmailShared> listShared=new List<PatientEmailShared>();
			foreach(DataRow dataRow in table.Rows) {
				listShared.Add(new PatientEmailShared {
					GroupEmail=PIn.String(dataRow["GroupEmail"].ToString()),
					PatNum=PIn.Long(dataRow["PatNum"].ToString()),
					LName=PIn.String(dataRow["LName"].ToString()),
					FName=PIn.String(dataRow["FName"].ToString()),
					PatStatus=(PatientStatus)PIn.Int(dataRow["PatStatus"].ToString()),
					Birthdate=PIn.Date(dataRow["Birthdate"].ToString()),
					Email=PIn.String(dataRow["Email"].ToString()),
				});
			}
			return listShared;
		}

		///<summary>The groups of GetShared, one per address, in order.</summary>
		public static List<List<PatientEmailShared>> Group(List<PatientEmailShared> listShared) {
			return listShared.GroupBy(x => x.GroupEmail,StringComparer.Ordinal).Select(x => x.ToList()).ToList();
		}

		///<summary>Another patient the rule covers who has this address, compared as the key compares, or null (also for an empty address).
		///Parameterized.</summary>
		public static Patient? GetOtherWithEmail(string? email,long patNumExclude) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Patient?>(MethodBase.GetCurrentMethod(),email,patNumExclude);
			}
			if(string.IsNullOrEmpty(email)) {
				return null;
			}
			if(Api.PatientsArea.FamilyRows.IsOn()) {
				return Api.PatientsArea.PatientSearches.FindByEmail(email).Where(x => x.PatNum!=patNumExclude && !IsExempt(x.PatStatus) && AreSame(x.Email,email)).OrderBy(x => x.PatNum).FirstOrDefault();
			}
			using MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(DataConnection.GetCurrentConnectionString());
			mySqlConnection.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM patient WHERE Email=@email AND PatNum<>@patNum AND "+SQL_COVERED+" ORDER BY PatNum LIMIT 1",
				mySqlConnection);
			mySqlCommand.Parameters.Add(new MySqlParameter("@email",email));
			mySqlCommand.Parameters.Add(new MySqlParameter("@patNum",patNumExclude));
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			using DataTable table=new DataTable();
			table.Load(mySqlDataReader);
			return Crud.PatientCrud.TableToList(table).FirstOrDefault();
		}

		///<summary>The message for a save of this address by this patient with this status, or "" when no other patient the rule covers has it, the
		///status is exempt, or the rule is not in force yet.</summary>
		public static string GetSaveProblem(string? email,long patNum,PatientStatus patientStatus) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrEmpty(email) || IsExempt(patientStatus) || !IsKeyPresent()) {
				return "";
			}
			Patient? patientOther=GetOtherWithEmail(email,patNum);
			return patientOther==null ? "" : GetMessage(patientOther.LName,patientOther.FName,patientOther.Birthdate);
		}

		///<summary>For imports of many patients or values, which nobody can answer a question for: when another patient has the address about to be saved,
		///puts back the patient's own (emailOld), so the rest is imported. True when it did; the caller tells staff.</summary>
		public static bool KeepEmailIfTaken(Patient patient,string? emailOld) {
			Meth.NoCheckMiddleTierRole();
			if(patient.Email==emailOld || GetSaveProblem(patient.Email,patient.PatNum,patient.PatStatus)=="") {
				return false;
			}
			patient.Email=emailOld??"";
			return true;
		}

		///<summary>Patients.Update for an import, as KeepEmailIfTaken: true when the address was left out and the rest was saved. Saved through the OpenPMS API, it is the API that knows whether
		///another patient has the address: with its refusal nothing was stored, and the rest is sent without it.</summary>
		public static bool UpdateOrLeaveEmailOut(Patient patient,Patient patientOld) {
			Meth.NoCheckMiddleTierRole();
			if(!Api.PatientsArea.PatientCalls.IsRouted()) {
				bool isLeftOut=KeepEmailIfTaken(patient,patientOld.Email);
				Patients.Update(patient,patientOld);
				return isLeftOut;
			}
			try {
				Patients.Update(patient,patientOld);
				return false;
			}
			catch(ODException ex) when((ex.InnerException as Api.ApiException)?.Code=="email_taken" && patient.Email!=patientOld.Email) {
				patient.Email=patientOld.Email;
				Patients.Update(patient,patientOld);
				return true;
			}
		}

		///<summary>Two of these addresses that the key would count as the same (Add Family's members among themselves), as indexes, or null. The
		///key's collation ignores case, accents and trailing spaces; this compares the same way.</summary>
		public static Tuple<int,int>? FindSameAmong(IReadOnlyList<string> listEmails) {
			for(int i=0;i<listEmails.Count;i++) {
				for(int j=i+1;j<listEmails.Count;j++) {
					if(listEmails[i]!="" && listEmails[j]!="" && AreSame(listEmails[i],listEmails[j])) {
						return Tuple.Create(i,j);
					}
				}
			}
			return null;
		}

		///<summary>Whether two addresses are the same for the key: equal ignoring case, accents and trailing spaces.</summary>
		public static bool AreSame(string emailA,string emailB) {
			return DbText.IsSame(emailA,emailB);
		}

		///<summary>An ODException with the rule's message for a save that hit the key, naming the other patient when found.</summary>
		public static ODException MakeException(string? email,long patNum,Exception inner) {
			Patient? patientOther=null;
			string nameOther="";
			try {
				if(Api.PatientsArea.FamilyRows.IsOn()) {//PLAIN-READS: whom the API names with its refusal, if it does
					nameOther=(inner as Api.ApiException)?.References.FirstOrDefault(x => x.Kind==RecordKind.Patient && x.Num!=patNum)?.Name??"";
				}
				else {
					patientOther=GetOtherWithEmail(email,patNum);
				}
			}
			catch(MySqlException ex) {
				//The error text can quote values, so only its number is logged.
				Logger.WriteLine("UNIQUE-EMAIL: the other patient could not be read (PatNum "+patNum.ToString(CultureInfo.InvariantCulture)+", MariaDB error "
					+ex.Number.ToString(CultureInfo.InvariantCulture)+").","PatientEmail");
			}
			string message=nameOther!="" ? GetMessage(nameOther) : patientOther==null
				? Lans.g("Patients","This e-mail address is already on another patient's chart. Each patient must have a different e-mail address, or none "
					+"(Non-patient, Archived and Deleted charts are exempt).")
				: GetMessage(patientOther.LName,patientOther.FName,patientOther.Birthdate);
			return new ODException(message,inner);
		}
	}
}
