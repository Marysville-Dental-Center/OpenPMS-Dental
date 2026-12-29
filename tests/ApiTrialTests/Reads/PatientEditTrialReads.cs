// READS-G10: Edit Patient and its referral windows (docs/port-notes/READS-EDITPAT.md): the one object that each window is filled from, made both ways, as the window shows it to this user.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace ApiTrialTests.Reads {
	public static class PatientEditTrialReads {
		private const string TABLE=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Edit Patient, everything it opens with") { Operations=new[] { ApiOperations.GetPatientEdit },Rights=new[] { EnumPermType.PatientEdit },
				Cases=x => GetPatNums(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowPatient(ReadPatient(patNum),isRouted:false),
					() => ShowPatient(Ask(y => PatientEditReads.ReadAsync(patNum,y)),isRouted:true)) { Rules=new ReadRules {
						Keys={ [TABLE+"Patient"]="PatNum",[TABLE+"Members"]="PatNum",[TABLE+"Guardians"]="GuardianNum",[TABLE+"RefAttaches"]="RefAttachNum",[TABLE+"Facts"]="Fact" },
						TablesWithoutOrder=new[] { TABLE+"Guardians",TABLE+"Facts" } } }) };//a relationship is found by its two patients
			yield return new ReadTrial("The next chart number") { Operations=new[] { ApiOperations.GetNextChartNumber },Rights=new[] { EnumPermType.PatientEdit },
				Cases=x => new[] { new ReadCase("now",() => Patients.GetNextChartNum(),() => Ask(PatientEditReads.ReadNextChartNumberAsync)) } };
			yield return new ReadTrial("A patient's referrals") { Operations=new[] { ApiOperations.GetPatientReferrals },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule,EnumPermType.TPModule,
				EnumPermType.AccountModule,EnumPermType.AppointmentsModule },
				Cases=x => GetPatNumsReferred(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowReferrals(PatientReferralsParts.FromDatabase(patNum)),
					() => ShowReferrals(Ask(y => ReferralReads.ReadOfPatientAsync(patNum,isBackground:false,y)))) { Rules=new ReadRules {
						Keys={ [TABLE+"RefAttaches"]="RefAttachNum",[TABLE+"Facts"]="Fact" } } }) };
			yield return new ReadTrial("Edit Referral, everything it opens with") { Operations=new[] { ApiOperations.GetReferralWhole,ApiOperations.ListRecordUses },
				Cases=x => GetReferralNums(x).Select(referralNum => new ReadCase("ReferralNum "+referralNum,() => ShowReferral(Referrals.GetReferral(referralNum),
						ReferralEditParts.FromDatabase(Referrals.GetReferral(referralNum),isNew:false,Security.IsAuthorized(EnumPermType.ReferralEdit,true)),isRouted:false),
					() => {
						ReferralEditParts referralEditParts=Ask(y => ReferralReads.ReadAsync(referralNum,y));
						return ShowReferral(referralEditParts.Referral!,referralEditParts,isRouted:true);
					}) { Rules=new ReadRules { Keys={ [TABLE+"Referral"]="ReferralNum",[TABLE+"Commlogs"]="CommlogNum",[TABLE+"Uses"]="Way,Name" },TablesWithoutOrder=new[] { TABLE+"Uses" } } }) };
		}

		///<summary>As ScreenLoader, but it waits for the answer: there is no window here.</summary>
		private static T Ask<T>(Func<CancellationToken,System.Threading.Tasks.Task<T>> read) {
			return System.Threading.Tasks.Task.Run(() => read(CancellationToken.None)).GetAwaiter().GetResult();
		}

		#region The arguments
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=FamilyReads.GetPatNums(readData);
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT PatNum FROM patientrace GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE EmployerNum>0 ORDER BY PatNum LIMIT 1");
			Add("SELECT PatNum FROM patient WHERE ResponsParty>0 ORDER BY PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE SSN!='' ORDER BY PatNum LIMIT 2");
			Add("SELECT FKey FROM deflink WHERE LinkType="+(int)DefLinkType.Patient+" ORDER BY DefLinkNum LIMIT 2");
			Add("SELECT PatNum FROM commoptout WHERE PatNum>0 ORDER BY PatNum LIMIT 3");
			listPatNums=listPatNums.Distinct().Where(x => Patients.GetPat(x)!=null).ToList();
			//The program makes the rows of the patient's note and of the EHR data when it reads them first. That is none of the reading that is compared.
			foreach(long patNum in listPatNums) {
				PatientNotes.Refresh(patNum,Patients.GetPat(patNum).Guarantor);
				EhrPatients.Refresh(patNum);
			}
			return listPatNums;
		}

		///<summary>With the most, with one that names a procedure, with a slip, and without any.</summary>
		private static List<long> GetPatNumsReferred(ReadData readData) {
			return readData.GetNums("(SELECT PatNum FROM refattach WHERE PatNum IN (SELECT PatNum FROM patient) GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3)"
				+" UNION (SELECT PatNum FROM refattach WHERE ProcNum>0 ORDER BY RefAttachNum LIMIT 2)"
				+" UNION (SELECT PatNum FROM sheet WHERE SheetType="+(int)SheetTypeEnum.ReferralSlip+" AND IsDeleted=0 ORDER BY SheetNum LIMIT 2)"
				+" UNION (SELECT PatNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Complete+" ORDER BY AptNum LIMIT 1)"
				+" UNION (SELECT PatNum FROM patient WHERE PatStatus=0 AND PatNum NOT IN (SELECT PatNum FROM refattach) ORDER BY PatNum LIMIT 1)");
		}

		///<summary>Those that are used the most, a patient, one with entries, with clinics, with a number, a hidden one, and one that nobody uses.</summary>
		private static List<long> GetReferralNums(ReadData readData) {
			return readData.GetNums("SELECT ReferralNum FROM referral WHERE ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM refattach GROUP BY ReferralNum ORDER BY COUNT(*) DESC,ReferralNum LIMIT 3) a)"
				+" OR ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM referral WHERE PatNum>0 ORDER BY SSN DESC,ReferralNum LIMIT 2) b)"
				+" OR ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM commlog WHERE ReferralNum>0 ORDER BY CommlogNum LIMIT 2) c)"
				+" OR ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM referralcliniclink ORDER BY ReferralClinicLinkNum LIMIT 2) d)"
				+" OR ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM referral WHERE SSN!='' AND PatNum=0 ORDER BY ReferralNum LIMIT 1) e)"
				+" OR ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM referral WHERE IsHidden=1 ORDER BY ReferralNum LIMIT 1) f)"
				+" OR ReferralNum IN (SELECT * FROM (SELECT ReferralNum FROM referral WHERE ReferralNum NOT IN (SELECT ReferralNum FROM refattach) ORDER BY ReferralNum LIMIT 1) g)");
		}
		#endregion The arguments

		#region What the windows show
		private static PatientEditParts ReadPatient(long patNum) {
			Family family=Patients.GetFamily(patNum);
			return PatientEditParts.FromDatabase(family.GetPatient(patNum),family);
		}

		private static DataSet ShowPatient(PatientEditParts patientEditParts,bool isRouted) {
			DataSet dataSet=new DataSet();
			DataTable tableFacts=new DataTable("Facts") { Columns={ "Fact","Value" } };
			void AddFact(string fact,object? value) => tableFacts.Rows.Add(fact,ReadResult.ToText(value));
			dataSet.Tables.Add(FamilyReads.MakeRows("Patient",new[] { patientEditParts.Patient }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Members",patientEditParts.Family.ListPats));
			FamilyReads.Mask(dataSet.Tables["Patient"]!,isRouted);
			FamilyReads.Mask(dataSet.Tables["Members"]!,isRouted);
			dataSet.Tables.Add(FamilyReads.MakeRows("PatientNote",new[] { patientEditParts.PatientNote },nameof(PatientNote.PatNum),nameof(PatientNote.ICEName),nameof(PatientNote.ICEPhone),nameof(PatientNote.Pronoun),
				nameof(PatientNote.Consent)));
			dataSet.Tables.Add(FamilyReads.MakeRows("EhrPatient",new[] { patientEditParts.EhrPatient },nameof(EhrPatient.PatNum),nameof(EhrPatient.MotherMaidenFname),nameof(EhrPatient.MotherMaidenLname),
				nameof(EhrPatient.MedicaidState),nameof(EhrPatient.SexualOrientation),nameof(EhrPatient.SexualOrientationNote),nameof(EhrPatient.GenderIdentity),nameof(EhrPatient.GenderIdentityNote),
				nameof(EhrPatient.DischargeDate)));
			dataSet.Tables.Add(FamilyReads.MakeRows("Guardians",patientEditParts.ListGuardians));
			dataSet.Tables.Add(FamilyReads.MakeRows("RefAttaches",patientEditParts.ListRefAttaches));
			AddFact("races",string.Join(", ",patientEditParts.ListRaces.Select(x => x.CdcrecCode+" "+x.Description+" "+x.HeirarchicalCode).OrderBy(x => x,StringComparer.Ordinal)));
			AddFact("employer",patientEditParts.EmployerName);
			AddFact("restricted",patientEditParts.IsRestricted);
			AddFact("specialty",patientEditParts.DefLinkSpecialty?.DefNum??0);
			AddFact("no texts",patientEditParts.CommOptOutEdit.IsTextAll);
			AddFact("no e-mail",patientEditParts.CommOptOutEdit.IsEmailAll);
			AddFact("responsible party",patientEditParts.ResponsPartyName);
			AddFact("age",patientEditParts.AgeText);
			OpenPmsDentalBusiness.PatientEditSameForFamily sameForFamily=patientEditParts.SameForFamily;
			AddFact("same for family, address",sameForFamily.AddressSameForFamily);
			AddFact("same for family, billing and providers",sameForFamily.BillingProviderSameForFamily);
			AddFact("same for family, notes",sameForFamily.AddrPhoneNotesSameForFamily);
			AddFact("same for family, phones",sameForFamily.EmailPhoneSameForFamily);
			AddFact("same for family, arrive early",sameForFamily.ArriveEarlySameForFamily);
			AddFact("same for the super family, address",sameForFamily.AddressSameForSuperFamilyVisible ? sameForFamily.AddressSameForSuperFamily.ToString() : "not there");
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		private static DataSet ShowReferrals(PatientReferralsParts patientReferralsParts) {
			DataSet dataSet=new DataSet();
			DataTable tableFacts=new DataTable("Facts") { Columns={ "Fact","Value" } };
			dataSet.Tables.Add(FamilyReads.MakeRows("RefAttaches",patientReferralsParts.ListRefAttaches));
			foreach(RefAttach refAttach in patientReferralsParts.ListRefAttaches) {
				tableFacts.Rows.Add("procedure of "+refAttach.RefAttachNum,patientReferralsParts.GetProcDescription(refAttach.ProcNum));
				tableFacts.Rows.Add("slips of "+refAttach.RefAttachNum,string.Join(", ",patientReferralsParts.GetSlips(refAttach.ReferralNum).Select(x => x.SheetNum+" "+ReadResult.ToText(x.DateTimeSheet))));
			}
			tableFacts.Rows.Add("who refers",patientReferralsParts.GetProvNumReferring());
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		private static DataSet ShowReferral(Referral referral,ReferralEditParts referralEditParts,bool isRouted) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Referral",new[] { referral }));
			if(referral.PatNum>0) {//only then is it hidden (FrmReferralEdit)
				FamilyReads.Mask(dataSet.Tables["Referral"]!,isRouted);
			}
			dataSet.Tables.Add(FamilyReads.MakeRows("Commlogs",referralEditParts.ListCommlogs));
			DataTable tableUses=new DataTable("Uses") { Columns={ "Way","Name","Times" } };
			AddUses(tableUses,"to",referralEditParts.ListPatientsTo);
			AddUses(tableUses,"from",referralEditParts.ListPatientsFrom);
			dataSet.Tables.Add(tableUses);
			DataTable tableClinics=new DataTable("Clinics") { Columns={ "ClinicNum" } };
			referralEditParts.ListClinicNums.OrderBy(x => x).ToList().ForEach(x => tableClinics.Rows.Add(x));
			dataSet.Tables.Add(tableClinics);
			return dataSet;
		}

		///<summary>Two patients of one name are one line with (2) from the database, and two lines from the API (docs/port-notes/READS-EDITPAT.md, "What is different then"): each name once here.</summary>
		private static void AddUses(DataTable tableUses,string way,List<string> listLines) {
			foreach(IGrouping<string,int> grouping in listLines.Select(x => Regex.Match(x,@"^(?<name>.*?)( \((?<times>[0-9]+)\))?$",RegexOptions.Singleline))
				.GroupBy(x => x.Groups["name"].Value,x => x.Groups["times"].Success ? int.Parse(x.Groups["times"].Value) : 1,StringComparer.Ordinal))
			{
				tableUses.Rows.Add(way,grouping.Key,grouping.Sum());
			}
		}
		#endregion What the windows show
	}
}
