// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain readers of the data layer, a record or a patient's records as they stand in the table: every column of each row, both ways, for every user of the
// trial. What the user may not see is not known in the API's row, and is taken out of the database's here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using Appointment=OpenPmsDentalBusiness.Appointment;
using Benefit=OpenPmsDentalBusiness.Benefit;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Etrans=OpenPmsDentalBusiness.Etrans;
using Guardian=OpenPmsDentalBusiness.Guardian;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using Patient=OpenPmsDentalBusiness.Patient;
using PatientLink=OpenPmsDentalBusiness.PatientLink;
using ProcNote=OpenPmsDentalBusiness.ProcNote;
using Procedure=OpenPmsDentalBusiness.Procedure;
using RefAttach=OpenPmsDentalBusiness.RefAttach;
using Sheet=OpenPmsDentalBusiness.Sheet;

namespace ApiTrialTests.Reads {
	public static class PlainReads {
		///<summary>Nobody has it.</summary>
		private const long NOBODY=999999999;
		private static readonly EnumPermType[] _arrayRightsPatient={ EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,EnumPermType.ClaimView };

		public static IEnumerable<ReadTrial> Get() {
			return GetPatients().Concat(GetInsurance()).Concat(GetProcedures()).Concat(GetLedger()).Concat(GetOfAutomations()).Concat(GetSheets());
		}

		#region Patients
		private static IEnumerable<ReadTrial> GetPatients() {
			yield return MakePatients("Patients.GetPat",new[] { "PatientRows.IsOn" },new[] { ApiRowTables.Get<Patient>().Get! },x => ToList(Patients.GetPat(x)));
			yield return MakePatients("Patients.GetLim",Array.Empty<string>(),new[] { ApiRowTables.Get<Patient>().Get! },x => ToList(Patients.GetLim(x)),PatientRows.ColumnsLim.ToArray());
			yield return MakePatients("Family.GetLim",Array.Empty<string>(),new[] { ApiRowTables.Get<Patient>().Get! },x => ToList(Family.GetLim(x)),GetColumnsLim(false));
			//The other rights that a patient's own row is given for are not enough for the family (PLAIN-READS, "Rights").
			yield return new ReadTrial("Patients.GetFamily") { Operations=new[] { ApiOperations.GetPatientFamily },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,EnumPermType.ClaimView },
				Cases=x => FamilyReads.GetPatNums(x).Select(y => MakeCase("PatNum "+y,() => Patients.GetFamily(y).ListPats)) };
			yield return new ReadTrial("Patients.GetFamilies") { Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,false,y => Patients.GetFamilies(y).SelectMany(z => z.ListPats)) };
			yield return new ReadTrial("Patients.GetLimForPats") { Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,true,y => Patients.GetLimForPats(y),GetColumnsLim(false)) };
			yield return new ReadTrial("Patients.GetLimForPats, with the clinic") { Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,false,y => Patients.GetLimForPats(y,doIncludeClinicNum:true),GetColumnsLim(true)) };
			yield return MakeByPatient("Guardians.Refresh","GuardianNum",new[] { ApiRowTables.Get<Guardian>().List! },new[] { EnumPermType.FamilyModule },Guardians.Refresh,"FamilyRows.IsOn");
			yield return new ReadTrial("Patients.GetBySuperFamily") { Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,
				Cases=x => x.GetNums("SELECT DISTINCT SuperFamily FROM patient WHERE SuperFamily>0 ORDER BY SuperFamily DESC LIMIT 3").Append(NOBODY).SelectMany(y => new[] {
					MakeCase("SuperFamily "+y,() => Patients.GetBySuperFamily(y)),MakeCase("SuperFamily "+y+", its guarantors",() => Patients.GetSuperFamilyGuarantors(y)) }) };
			yield return new ReadTrial("PatientLinks.GetLinks, merges") { Operations=new[] { ApiOperations.GetPatientMergedInto,ApiRowTables.Get<Patient>().List! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule },
				Cases=x => x.GetNums("SELECT PatNum FROM patient WHERE PatNum IN (SELECT PatNumFrom FROM patientlink WHERE LinkType="+(int)PatientLinkType.Merge+") OR PatNum IN (SELECT PatNumTo FROM patientlink WHERE LinkType="
					+(int)PatientLinkType.Merge+") OR PatNum=(SELECT MIN(PatNum) FROM patient) ORDER BY PatNum DESC LIMIT 7").Select(y => new ReadCase("PatNum "+y,() => ShowMerges(y))) };//of patients who are there: nobody opens one who is gone
			yield return new ReadTrial("Patients.GetMultPats") { Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,true,y => Patients.GetMultPats(y)) };
			yield return new ReadTrial("Patients.GetGuarForPat") { Operations=new[] { ApiRowTables.Get<Patient>().Get! },Rights=_arrayRightsPatient,
				Cases=x => FamilyReads.GetPatNums(x).Append(NOBODY).Select(y => MakeCase("PatNum "+y,() => ToList(Patients.GetGuarForPat(y)))) };
			yield return new ReadTrial("Patients.GetGuarantorsForPatNums") { Operations=new[] { ApiRowTables.Get<Patient>().List! },Rights=_arrayRightsPatient,Cases=x => {
				List<long> listPatNums=x.GetNums("SELECT PatNum FROM patient ORDER BY PatNum DESC LIMIT 700").Append(NOBODY).ToList();
				return new[] { MakeValueCase("the last ones",() => string.Join(",",Patients.GetGuarantorsForPatNums(listPatNums).OrderBy(y => y))) };
			} };
		}

		///<summary>What the switch to the chart that was kept goes by: whether, and to whom.</summary>
		private static string ShowMerges(long patNum) {
			List<PatientLink> listPatientLinks=PatientLinks.GetMergeLinks(new List<long> { patNum });
			if(!PatientLinks.WasPatientMerged(patNum,listPatientLinks)) {
				return "not merged";
			}
			return "merged into "+string.Join(",",Patients.GetMultPats(listPatientLinks.Where(x => x.PatNumTo!=patNum).Select(x => x.PatNumTo).ToList())
				.Where(x => x.PatStatus==PatientStatus.Patient || x.PatStatus==PatientStatus.Inactive).Select(x => x.PatNum).OrderBy(x => x));
		}

		///<summary>What was used of the patient's benefits: a line for each, and the sum.</summary>
		private static string ShowHistory(long patNum,DateTime dateTimeNow) {
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			List<InsSub> listInsSubs=InsSubs.GetMany(listPatPlans.Select(x => x.InsSubNum).ToList());
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<ClaimProcHist> listClaimProcHists=ClaimProcs.GetHistList(patNum,Benefits.Refresh(listPatPlans,listInsSubs),listPatPlans,listInsPlans,dateTimeNow.Date,listInsSubs);
			return string.Join("\n",listClaimProcHists.Select(x => string.Join(" ",x.InsSubNum,x.PatNum,x.ProcNum,x.ClaimNum,x.StrProcCode,x.Status,x.ProcDate.ToString("yyyy-MM-dd"),x.Amount,x.Deduct,x.Surf,x.ToothNum,x.ToothRange,x.NoBillIns))
				.OrderBy(x => x,StringComparer.Ordinal))+"\n"+listClaimProcHists.Count+" rows, "+listClaimProcHists.Sum(x => x.Amount).ToString("n2")+" used, "+listClaimProcHists.Sum(x => x.Deduct).ToString("n2")+" deductible";
		}

		private static string[] GetColumnsLim(bool hasClinicNum) {
			return PatientRows.ColumnsLim.Where(x => x!=nameof(Patient.Birthdate) && (hasClinicNum || x!=nameof(Patient.ClinicNum))).ToArray();
		}

		private static IEnumerable<Patient> ToList(Patient? patient) {
			return patient==null ? Array.Empty<Patient>() : new[] { patient };
		}

		private static ReadTrial MakePatients(string name,string[] arrayCovers,ApiOperation[] arrayOperations,Func<long,IEnumerable<Patient>> funcRead,params string[] arrayColumns) {
			return new ReadTrial(name) { Covers=arrayCovers,Operations=arrayOperations,Rights=_arrayRightsPatient,
				Cases=x => FamilyReads.GetPatNums(x).Append(NOBODY).Select(y => MakeCase("PatNum "+y,() => funcRead(y),arrayColumns)) };
		}

		///<summary>Of each kind, with nobody among them; and more than one question takes.</summary>
		private static IEnumerable<ReadCase> MakeForMany(ReadData readData,bool isEverybody,Func<List<long>,IEnumerable<Patient>> funcRead,params string[] arrayColumns) {
			List<long> listPatNums=FamilyReads.GetPatNums(readData).Append(NOBODY).ToList();
			yield return MakeCase("of each kind",() => funcRead(listPatNums.ToList()),arrayColumns);
			if(isEverybody) {
				List<long> listEverybody=readData.GetNums("SELECT PatNum FROM patient ORDER BY PatNum DESC LIMIT 2500");
				yield return MakeCase("everybody",() => funcRead(listEverybody.ToList()),arrayColumns);
			}
		}

		private static ReadCase MakeCase(string name,Func<IEnumerable<Patient>> funcRead,params string[] arrayColumns) {
			return new ReadCase(name,() => Show(funcRead(),isRouted:false,arrayColumns),() => Show(funcRead(),isRouted:true,arrayColumns)) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//each is found by its number
		}

		private static DataTable Show(IEnumerable<Patient> enumerablePatients,bool isRouted,string[] arrayColumns) {
			DataTable table=FamilyReads.MakeRows("Patients",enumerablePatients,arrayColumns);
			foreach(DataRow dataRow in table.Rows) {
				dataRow[nameof(Patient.SSN)]=Patients.SSNFormatHelper(dataRow[nameof(Patient.SSN)] as string??"",!isRouted && !Security.IsAuthorized(EnumPermType.PatientSSNView,true));
				if(!isRouted && table.Columns.Contains(nameof(Patient.Birthdate)) && (long)dataRow[nameof(Patient.PatNum)]>0 && !Security.IsAuthorized(EnumPermType.PatientDOBView,true)) {
					dataRow[nameof(Patient.Birthdate)]=ReadTable.NOT_KNOWN;
				}
			}
			return table;
		}
		#endregion Patients

		#region Insurance
		private static readonly EnumPermType[] _arrayRightsInsSub={ EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.InsuranceVerification };
		private static readonly EnumPermType[] _arrayRightsInsPlan=_arrayRightsInsSub;

		private static IEnumerable<ReadTrial> GetInsurance() {
			yield return MakeByKey("InsSubs.GetOne","inssub","InsSubNum",ApiRowTables.Get<InsSub>().Get!,_arrayRightsInsSub,InsSubs.GetOne,"InsuranceRows.IsOn");
			yield return MakeByKey("InsPlans.RefreshOne","insplan","PlanNum",ApiRowTables.Get<InsPlan>().Get!,_arrayRightsInsPlan,InsPlans.RefreshOne);
			yield return MakeByKey("PatPlans.GetByPatPlanNum","patplan","PatPlanNum",ApiRowTables.Get<PatPlan>().Get!,_arrayRightsInsPlan,PatPlans.GetByPatPlanNum);
			yield return MakeByKeys("InsSubs.GetMany","inssub","InsSubNum",ApiRowTables.Get<InsSub>().List!,_arrayRightsInsSub,InsSubs.GetMany);
			yield return MakeByKeys("InsPlans.GetPlans","insplan","PlanNum",ApiRowTables.Get<InsPlan>().List!,_arrayRightsInsPlan,InsPlans.GetPlans);
			yield return MakeByKeys("InsPlans.RefreshForSubList","insplan","PlanNum",ApiRowTables.Get<InsPlan>().List!,_arrayRightsInsPlan,
				x => InsPlans.RefreshForSubList(x.ConvertAll(y => new OpenPmsDentalBusiness.InsSub { PlanNum=y })));
			yield return MakeByKeys("PatPlans.GetPatPlans","patplan","PatPlanNum",ApiRowTables.Get<PatPlan>().List!,_arrayRightsInsPlan,PatPlans.GetPatPlans);
			yield return MakeByPatient("PatPlans.Refresh","PatPlanNum",new[] { ApiRowTables.Get<PatPlan>().List! },_arrayRightsInsPlan,PatPlans.Refresh);
			yield return MakeByKey("InsPendings.GetOne","inspending","InsPendingNum",ApiRowTables.Get<InsPending>().Get!,new[] { EnumPermType.FamilyModule },InsPendings.GetOne);
			yield return MakeByPatient("InsPendings.GetForPat","InsPendingNum",new[] { ApiRowTables.Get<InsPending>().List! },new[] { EnumPermType.FamilyModule },InsPendings.GetForPat);
			yield return MakeByPatient("PatPlans.GetPatPlansForPat","PatPlanNum",new[] { ApiRowTables.Get<PatPlan>().List! },_arrayRightsInsPlan,PatPlans.GetPatPlansForPat);
			yield return MakeByPatient("InsSubs.GetListForSubscriber","InsSubNum",new[] { ApiRowTables.Get<InsSub>().List! },_arrayRightsInsSub,InsSubs.GetListForSubscriber);
			//Asked with the patient's coverage and its subscriptions: the rights are those that all three lists have.
			yield return MakeByPatient("Benefits.Refresh","BenefitNum",new[] { ApiRowTables.Get<Benefit>().List!,ApiRowTables.Get<InsSub>().List! },new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule,EnumPermType.InsuranceVerification },x => {
				List<PatPlan> listPatPlans=PatPlans.Refresh(x);
				return Benefits.Refresh(listPatPlans,InsSubs.GetMany(listPatPlans.ConvertAll(y => y.InsSubNum)));
			});
			yield return MakeByKeys("Benefits.GetForPlanOrPatPlan","insplan","PlanNum",ApiRowTables.Get<Benefit>().List!,new[] { EnumPermType.FamilyModule,EnumPermType.TPModule,EnumPermType.ClaimView,EnumPermType.AccountModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule,EnumPermType.InsuranceVerification },
				x => x.SelectMany(y => Benefits.GetForPlanOrPatPlan(y,0)).OrderBy(y => y.BenefitNum),"BenefitNum");
			yield return MakeByKeys("SubstitutionLinks.GetAllForPlans","insplan","PlanNum",ApiRowTables.Get<SubstitutionLink>().List!,new[] { EnumPermType.FamilyModule,EnumPermType.TPModule },
				x => SubstitutionLinks.GetAllForPlans(x.ToArray()),"SubstitutionLinkNum");
			//Its rights are those that both lists have.
			yield return MakeByPatient("InsSubs.RefreshForFam","InsSubNum",new[] { ApiRowTables.Get<InsSub>().List!,ApiRowTables.Get<PatPlan>().List! },_arrayRightsInsSub,
				x => InsSubs.RefreshForFam(new Family(new List<Patient> { new Patient { PatNum=x } })));
		}
		#endregion Insurance

		#region Procedures, claim procedures, appointments and referrals
		private static readonly EnumPermType[] _arrayRightsProcedure={ EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.AccountModule,EnumPermType.ClaimView };
		private static readonly EnumPermType[] _arrayRightsClaimProc={ EnumPermType.ClaimView,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule };

		private static IEnumerable<ReadTrial> GetProcedures() {
			yield return MakeByKey("Procedures.GetOneProc","procedurelog","ProcNum",ApiRowTables.Get<Procedure>().Get!,_arrayRightsProcedure,x => OrNull(Procedures.GetOneProc(x,includeNote:false)),"ProcedureRows.IsOn");
			yield return MakeNotes("Procedures.GetOneProc, with its note",x => x.Select(y => Procedures.GetOneProc(y,includeNote:true)).Where(y => y.ProcNum!=0),hasSecond:false);
			yield return MakeByKeys("Procedures.GetManyProc","procedurelog","ProcNum",ApiRowTables.Get<Procedure>().List!,_arrayRightsProcedure,x => Procedures.GetManyProc(x,includeNote:false));
			yield return MakeNotes("Procedures.GetManyProc, with their notes",x => Procedures.GetManyProc(x,includeNote:true),hasSecond:true);
			yield return MakeByPatient("Procedures.Refresh","ProcNum",new[] { ApiRowTables.Get<Procedure>().List! },_arrayRightsProcedure,Procedures.Refresh);
			yield return MakeByPatient("Procedures.RefreshForProcCodeNums","ProcNum",new[] { ApiRowTables.Get<Procedure>().List! },_arrayRightsProcedure,
				x => Procedures.RefreshForProcCodeNums(x,ProcedureCodes.GetWhere(y => y.CodeNum%2==1).ConvertAll(y => y.CodeNum)));
			//The words on a sheet that the program fills (StaticTextData), and which X-rays are kept twice
			yield return MakeByPatient("TreatPlans.Refresh","TreatPlanNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.TreatPlan>().List! },new[] { EnumPermType.TPModule,EnumPermType.ChartModule },TreatPlans.Refresh,
				"TreatPlans.Refresh");
			yield return MakeByPatient("Appointments.GetOneOrderedByItemOrder","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },
				x => Appointments.GetOneOrderedByItemOrder(x) is Appointment appointment ? new[] { appointment } : Array.Empty<Appointment>(),"Appointments.GetOneOrderedByItemOrder");
			//Everybody may read the popups, but who has none of the modules can choose no patient
			yield return new ReadTrial("Popups.GetForFamily") { Covers=new[] { "Popups.GetForFamily" },Operations=new[] { ApiOperations.ListFamilyPopups },
				IsForUser=() => (ApiOperations.GetPatient.Permission??"").Split(',').Any(y => Security.IsAuthorized(Enum.Parse<EnumPermType>(y),DateTime.Today,true)),Cases=x =>
				x.GetNums("SELECT DISTINCT popup.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum ORDER BY popup.PatNum LIMIT 5").Select(y => MakeValueCase("PatNum "+y,() => string.Join(",",Popups.GetForFamily(Patients.GetPat(y))
					.GroupBy(z => (z.PopupLevel,z.PatNum)).Select(z => z.Key.PopupLevel+" "+z.Key.PatNum+" "+string.Join(" ",z.Select(a => a.PopupNum).OrderBy(a => a)))))) };
			yield return new ReadTrial("Popups.GetArchivesForPopup") { Operations=new[] { ApiRowTables.Get<Popup>().List! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT DISTINCT PopupNumArchive FROM popup WHERE PopupNumArchive>0 ORDER BY PopupNumArchive LIMIT 5").Append(0).Select(y => MakeValueCase("PopupNum "+y,() => string.Join("\n",
					Popups.GetArchivesForPopup(y).Select(z => string.Join(" ",z.PopupNum,z.PatNum,z.PopupLevel,z.UserNum,z.IsArchived,ReadResult.ToText(z.DateTimeEntry),ReadResult.ToText(z.DateTimeDisabled),z.Description.Length))))) };
			yield return new ReadTrial("DocumentPairs.GetForDocs") { Operations=new[] { ApiOperations.ListDocumentPairs },Rights=new[] { EnumPermType.ImagingModule },Cases=x => new[] {
				MakeValueCase("of every document",() => string.Join(",",DocumentPairs.GetForDocs(x.GetNums("SELECT DocNum FROM document ORDER BY DocNum").ToList())
					.Select(y => string.Join(" ",y.DocumentPairNum,y.DocNumOriginal,y.DocNumDisplay,y.CaptureId,y.Rendering,y.Adjustments,y.ImagingDeviceNum)))) } };
			yield return new ReadTrial("Procedures.GetProcForPatByToothSurfStat") { Operations=new[] { ApiRowTables.Get<Procedure>().List! },Rights=_arrayRightsProcedure,Cases=x =>
				x.GetNums("SELECT ProcNum FROM procedurelog WHERE ProcStatus=1 AND ToothNum REGEXP '^[0-9]+$' ORDER BY ProcNum DESC LIMIT 6").Select(y => new { ProcNum=y,PatNum=x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcNum="+y).First(),
					ToothNum=(int)x.GetNums("SELECT ToothNum FROM procedurelog WHERE ProcNum="+y).First() }).Select(y => MakeValueCase("ProcNum "+y.ProcNum,() => string.Join(",",new[] { "","O","ol","MOD" }.Select(z =>
						Procedures.GetProcForPatByToothSurfStat(y.PatNum,y.ToothNum,z,ProcStat.TP)?.ProcNum??0)))) };
			yield return WithoutOrder(MakeByPatient("Procedures.GetCompletedForDateRange","ProcNum",new[] { ApiRowTables.Get<Procedure>().List! },_arrayRightsProcedure,
				x => Procedures.GetCompletedForDateRange(DateTime.Today.AddYears(-1),DateTime.Today,listPatNums:new List<long> { x },includeGroupNote:true)));
			yield return new ReadTrial("ProcNotes.GetNewestForProc, GetProcNotesForProc") { Operations=new[] { ApiRowTables.Get<ProcNote>().List! },Rights=new[] { EnumPermType.ChartModule },Cases=x =>
				x.GetNums("SELECT ProcNum FROM procnote WHERE ProcNum>0 GROUP BY ProcNum ORDER BY COUNT(*) DESC,ProcNum LIMIT 5").Append(NOBODY).SelectMany(y => new[] {
					MakeRowsCase("the newest, ProcNum "+y,"ProcNoteNum",() => ProcNotes.GetNewestForProc(y) is ProcNote procNote ? new[] { procNote } : Array.Empty<ProcNote>()),
					MakeRowsCase("all, ProcNum "+y,"ProcNoteNum",() => ProcNotes.GetProcNotesForProc(y)) }) };
			yield return new ReadTrial("Procedures.GetProcsForSingle") { Operations=new[] { ApiRowTables.Get<Procedure>().List! },Rights=_arrayRightsProcedure,Cases=x =>
				x.GetNums("SELECT DISTINCT AptNum FROM procedurelog WHERE AptNum>0 ORDER BY AptNum DESC LIMIT 5").Select(y => MakeRowsCase("AptNum "+y,"ProcNum",() => Procedures.GetProcsForSingle(y,isPlanned:false)))
					.Concat(x.GetNums("SELECT DISTINCT PlannedAptNum FROM procedurelog WHERE PlannedAptNum>0 ORDER BY PlannedAptNum DESC LIMIT 3")
						.Select(y => MakeRowsCase("PlannedAptNum "+y,"ProcNum",() => Procedures.GetProcsForSingle(y,isPlanned:true)))) };
			yield return MakeByPatient("ClaimProcs.Refresh","ClaimProcNum",new[] { ApiRowTables.Get<ClaimProc>().List! },_arrayRightsClaimProc,x => ClaimProcs.Refresh(x),"ClaimProcRows.IsOn");
			yield return MakeOfClaimProcs("ClaimProcs.GetForProcs","ProcNum",x => ClaimProcs.GetForProcs(x));
			yield return MakeOfClaimProcs("ClaimProcs.GetForProcs, some statuses","ProcNum",x => ClaimProcs.GetForProcs(x,new List<ClaimProcStatus> { ClaimProcStatus.Received,ClaimProcStatus.Estimate }));
			yield return MakeOfClaimProcs("ClaimProcs.RefreshForClaims","ClaimNum",ClaimProcs.RefreshForClaims);
			yield return MakeOfClaimProcs("ClaimProcs.GetClaimWriteOffTotal","ClaimNum",x => x.Take(40).SelectMany(y => ClaimProcs.RefreshForClaims(new List<long> { y }).GroupBy(z => z.ProcNum)
				.Select(z => new ClaimProc { ClaimProcNum=z.Min(a => a.ClaimProcNum),ClaimNum=y,ProcNum=z.Key,WriteOff=ClaimProcs.GetClaimWriteOffTotal(y,z.Key,new List<ClaimProc>()) })).ToList());
			yield return MakeByKey("Appointments.GetOneApt","appointment","AptNum",ApiRowTables.Get<Appointment>().Get!,new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Appointments.GetOneApt,
				"AppointmentCalls.IsPlainReadOn");
			yield return MakeByPatient("Allergies.GetPatientData","AllergyNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.Allergy>().List! },new[] { EnumPermType.ChartModule,EnumPermType.FamilyModule },Allergies.GetPatientData);
			yield return MakeByPatient("Diseases.GetPatientData","DiseaseNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.Disease>().List! },new[] { EnumPermType.ChartModule,EnumPermType.FamilyModule },Diseases.GetPatientData);
			yield return MakeByPatient("MedicationPats.GetPatientData","MedicationPatNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.MedicationPat>().List! },new[] { EnumPermType.ChartModule,EnumPermType.FamilyModule },MedicationPats.GetPatientData);
			yield return MakeByPatient("ToothInitials.GetPatientData","ToothInitialNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.ToothInitial>().List! },new[] { EnumPermType.ChartModule },ToothInitials.GetPatientData);
			yield return MakeByPatient("OrthoCharts.GetPatientData","OrthoChartNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.OrthoChart>().List! },new[] { EnumPermType.ChartModule },OrthoCharts.GetPatientData);
			yield return MakeByPatient("OrthoChartRows.GetPatientData","OrthoChartRowNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.OrthoChartRow>().List! },new[] { EnumPermType.ChartModule },OrthoChartRows.GetPatientData);
			yield return MakeByPatient("OrthoHardwares.GetPatientData","OrthoHardwareNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.OrthoHardware>().List! },new[] { EnumPermType.ChartModule },OrthoHardwares.GetPatientData);
			yield return MakeByPatient("OrthoCases.Refresh","OrthoCaseNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.OrthoCase>().List! },new[] { EnumPermType.AccountModule,EnumPermType.ChartModule },OrthoCases.Refresh);
			yield return MakeByPatient("OrthoCases.GetManyForPats","OrthoCaseNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.OrthoCase>().List! },new[] { EnumPermType.AccountModule,EnumPermType.ChartModule },
				x => OrthoCases.GetManyForPats(new List<long> { x }),"OrthoRows.IsOn");
			yield return MakeByPatient("OrthoProcLinks.GetPatientData","OrthoProcLinkNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.OrthoCase>().List!,ApiRowTables.Get<OpenPmsDentalBusiness.OrthoProcLink>().List! },
				new[] { EnumPermType.AccountModule,EnumPermType.ChartModule },x => OrthoProcLinks.GetPatientData(OrthoCases.Refresh(x)));
			yield return MakeByPatient("PatFields.GetPatientData","PatFieldNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.PatField>().List! },new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule },PatFields.GetPatientData);
			yield return MakeByPatient("RefAttaches.GetPatientData","RefAttachNum",new[] { ApiRowTables.Get<RefAttach>().List! },new[] { EnumPermType.ChartModule,EnumPermType.FamilyModule },RefAttaches.GetPatientData);
			yield return new ReadTrial("Procedures.GetProcsMultApts") { Operations=new[] { ApiRowTables.Get<Procedure>().List! },Rights=_arrayRightsProcedure,Cases=x => new[] { MakeRowsCase("several, planned ones too","ProcNum",() => Procedures.GetProcsMultApts(
				x.GetNums("(SELECT DISTINCT AptNum FROM procedurelog WHERE AptNum>0 ORDER BY AptNum DESC LIMIT 5) UNION (SELECT DISTINCT PlannedAptNum FROM procedurelog WHERE PlannedAptNum>0 ORDER BY PlannedAptNum DESC LIMIT 3)").ToList())) } };
			//With a benefit of the whole family, what the others used counts, whatever clinic it was in: a user who is limited to clinics must get the same sums as everybody.
			yield return new ReadTrial("ClaimProcs.GetHistList") { Operations=new[] { ApiRowTables.Get<ClaimProc>().List!,ApiRowTables.Get<Procedure>().List! },Rights=new[] { EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ClaimView,EnumPermType.ChartModule,EnumPermType.AppointmentsModule },Cases=x =>
				x.GetNums("(SELECT DISTINCT patplan.PatNum FROM patplan INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum INNER JOIN benefit ON benefit.PlanNum=inssub.PlanNum AND benefit.CoverageLevel="+(int)BenefitCoverageLevel.Family
					+" INNER JOIN claimproc ON claimproc.InsSubNum=patplan.InsSubNum AND claimproc.PatNum!=patplan.PatNum AND claimproc.Status="+(int)ClaimProcStatus.Received+" ORDER BY patplan.PatNum DESC LIMIT 5)"
					+" UNION (SELECT MAX(PatNum) FROM claimproc WHERE Status="+(int)ClaimProcStatus.Received+")").Where(y => y>0).Select(y => new ReadCase("PatNum "+y,() => ShowHistory(y,x.Now))) };
			yield return MakeByPatient("Appointments.GetForPat","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Appointments.GetForPat);
			yield return MakeByPatient("Appointments.GetPatientData","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Appointments.GetPatientData);
			yield return new ReadTrial("ProcGroupItems.Refresh") { Operations=new[] { ApiOperations.ListProcedureGroupNotes },Rights=new[] { EnumPermType.ChartModule },Cases=x => FamilyReads.GetPatNums(x).Append(NOBODY)
				.Concat(x.GetNums("SELECT DISTINCT procedurelog.PatNum FROM procgroupitem INNER JOIN procedurelog ON procedurelog.ProcNum=procgroupitem.GroupNum ORDER BY procedurelog.PatNum DESC LIMIT 5")).Distinct()
				.Select(y => MakeValueCase("PatNum "+y,() => string.Join(",",ProcGroupItems.Refresh(y).Select(z => z.GroupNum+" "+z.ProcNum).OrderBy(z => z,StringComparer.Ordinal)))) };
			yield return new ReadTrial("Procedures.AreAnyComplete") { Operations=new[] { ApiRowTables.Get<Procedure>().List! },Rights=_arrayRightsProcedure,Cases=x => FamilyReads.GetPatNums(x).Append(NOBODY)
				.Select(y => MakeValueCase("PatNum "+y,() => Procedures.AreAnyComplete(y).ToString())) };
			yield return new ReadTrial("What a claim's carriers, codes and patient's part are") { Covers=new[] { "Carriers.GetForClaim","ProcedureCodes.GetForClaim","ClaimProcs.GetPatPortionForClaim" },
				Operations=new[] { ApiRowTables.Get<ClaimProc>().List!,ApiRowTables.Get<Procedure>().List!,ApiRowTables.Get<InsPlan>().List!,ApiRowTables.Get<OpenPmsDentalBusiness.Adjustment>().List! },
				Rights=new[] { EnumPermType.AccountModule },//the one right that all four take
				Cases=x => x.GetNums("SELECT ClaimNum FROM claim ORDER BY ClaimNum DESC LIMIT 6").Select(y => new { ClaimNum=y,PatNum=x.GetNums("SELECT PatNum FROM claim WHERE ClaimNum="+y).First() })
					.Select(y => MakeValueCase("ClaimNum "+y.ClaimNum,() => {
						Claim claim=new Claim { ClaimNum=y.ClaimNum,PatNum=y.PatNum };
						return string.Join(",",Carriers.GetForClaim(claim).Select(z => z.CarrierNum).OrderBy(z => z))+" | "+string.Join(",",ProcedureCodes.GetForClaim(y.ClaimNum).Select(z => z.ProcCode).OrderBy(z => z,StringComparer.Ordinal))
							+" | "+ClaimProcs.GetPatPortionForClaim(claim).ToString(System.Globalization.CultureInfo.InvariantCulture);
					})) };
			yield return new ReadTrial("What the providers of a new visit are") { Covers=new[] { "Appointments.AssignFieldsForOperatory" },Operations=new[] { ApiOperations.GetScheduleDay },
				Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.Schedules },Cases=x => x.GetNums("SELECT OperatoryNum FROM scheduleop ORDER BY ScheduleOpNum DESC LIMIT 5").Distinct().Select(op => {
					long scheduleNum=x.GetNums("SELECT MAX(ScheduleNum) FROM scheduleop WHERE OperatoryNum="+op).First();
					long days=x.GetNums("SELECT TO_DAYS(SchedDate) FROM schedule WHERE ScheduleNum="+scheduleNum).FirstOrDefault();
					return MakeValueCase("OperatoryNum "+op,() => {
						Appointment appointment=Appointments.AssignFieldsForOperatory(new Appointment { Op=op,AptDateTime=new DateTime(1,1,1).AddDays(Math.Max(days-366,0)).AddHours(10) });//TO_DAYS counts from the year 0
						return appointment.ProvNum+" "+appointment.ProvHyg+" "+appointment.IsHygiene+" "+appointment.ClinicNum;
					});
				}) };
			yield return MakeByPatient("Appointments.GetAppointmentsForPat","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },x => Appointments.GetAppointmentsForPat(x));
			EnumPermType[] arrayRightsRecall={ EnumPermType.AppointmentsModule,EnumPermType.FamilyModule };
			yield return MakeByKey("Recalls.GetRecall","recall","RecallNum",ApiRowTables.Get<OpenPmsDentalBusiness.Recall>().Get!,arrayRightsRecall,Recalls.GetRecall);
			yield return MakeByKeys("Recalls.GetMultRecalls","recall","RecallNum",ApiRowTables.Get<OpenPmsDentalBusiness.Recall>().List!,arrayRightsRecall,Recalls.GetMultRecalls);
			yield return new ReadTrial("Recalls of several patients") { Covers=new[] { "Recalls.GetList" },Operations=new[] { ApiRowTables.Get<OpenPmsDentalBusiness.Recall>().List! },Rights=arrayRightsRecall,
				Cases=x => {
					List<long> listPatNums=x.GetNums("SELECT DISTINCT PatNum FROM recall ORDER BY PatNum DESC LIMIT 40").Append(NOBODY).ToList();
					return new[] { MakeRowsCase("some with recalls and nobody","RecallNum",() => Recalls.GetList(listPatNums.ToList()).OrderBy(y => y.RecallNum)) };
				} };
			yield return MakeByRow("Diseases.GetDiseasesForPatient","disease","PatNum",ApiRowTables.Get<OpenPmsDentalBusiness.Disease>().List!,new[] { EnumPermType.ChartModule,EnumPermType.FamilyModule },
				x => Diseases.Refresh(x).Select(y => y.DiseaseDefNum).Distinct().OrderBy(y => y).SelectMany(y => Diseases.GetDiseasesForPatient(x,y,showActiveOnly:true).Concat(Diseases.GetDiseasesForPatient(x,y,showActiveOnly:false)))
					.OrderBy(y => y.DiseaseNum).DistinctBy(y => y.DiseaseNum),"DiseaseNum");
			yield return MakeByPatient("Appointments.GetFutureSchedApts","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },x => Appointments.GetFutureSchedApts(x));
			yield return MakeByPatient("Appointments.GetTodaysApptsForPat","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Appointments.GetTodaysApptsForPat);
			yield return MakeByPatient("Appointments.GetUnschedApptsForPat","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Appointments.GetUnschedApptsForPat);
			yield return MakeByPatient("Appointments.GetAppointmentsForProcs","AptNum",new[] { ApiRowTables.Get<Appointment>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },
				x => Appointments.GetAppointmentsForProcs(Procedures.Refresh(x)));
			yield return MakeByPatient("Claims.Refresh","ClaimNum",new[] { ApiRowTables.Get<Claim>().List! },new[] { EnumPermType.ClaimView },Claims.Refresh);
			yield return MakeByKeys("Claims.GetClaimsFromClaimNums","claim","ClaimNum",ApiRowTables.Get<Claim>().List!,new[] { EnumPermType.ClaimView },Claims.GetClaimsFromClaimNums);
			yield return MakeByKeys("Etranss.GetMany","etrans","EtransNum",ApiRowTables.Get<Etrans>().List!,new[] { EnumPermType.ClaimView },x => Etranss.GetMany(x.ToArray()));
			yield return MakeByPatient("RefAttaches.RefreshFiltered","RefAttachNum",new[] { ApiRowTables.Get<RefAttach>().List! },new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule },
				x => RefAttaches.RefreshFiltered(x,true,0));
			yield return MakeByPatient("Recalls.GetList","RecallNum",new[] { ApiRowTables.Get<OpenPmsDentalBusiness.Recall>().List! },new[] { EnumPermType.AppointmentsModule,EnumPermType.FamilyModule },
				x => Recalls.GetList(x).OrderBy(y => y.RecallNum));
			yield return new ReadTrial("The messages to Canada's claim networks") { Covers=new[] { "CanadaRows.IsOn" },Operations=new[] { ApiRowTables.Get<Etrans>().List! },Rights=new[] { EnumPermType.ClaimView },Cases=x =>
				x.GetNums("SELECT DISTINCT ClaimNum FROM etrans WHERE ClaimNum>0 ORDER BY ClaimNum DESC LIMIT 20").Append(NOBODY).SelectMany(claimNum => new[] {
					MakeRowsCase("all of claim "+claimNum,"EtransNum",() => Etranss.GetAllForOneClaim(claimNum)),MakeRowsCase("sent of claim "+claimNum,"EtransNum",() => Etranss.GetHistoryOneClaim(claimNum)) })
				.Concat(x.GetNums("SELECT DISTINCT OfficeSequenceNumber FROM etrans WHERE OfficeSequenceNumber>0 ORDER BY OfficeSequenceNumber DESC LIMIT 20").Append(999998).SelectMany(number => new[] {
					MakeRowsCase("with the number "+number,"EtransNum",() => Etranss.GetManyForSequenceNumberCanada((int)number)),
					MakeValueCase("the newest with the number "+number,() => (Etranss.GetForSequenceNumberCanada(number.ToString(System.Globalization.CultureInfo.InvariantCulture))?.EtransNum??0).ToString()) })) };
			yield return new ReadTrial("The texts of messages") { Covers=new[] { "CanadaRows.IsOn" },Operations=new[] { ApiOperations.GetEtransMessageText },Rights=new[] { EnumPermType.ClaimView },Cases=x =>
				x.GetNums("SELECT EtransMessageTextNum FROM etransmessagetext ORDER BY EtransMessageTextNum DESC LIMIT 20").Select(num => MakeValueCase("text "+num,() => EtransMessageTexts.GetMessageText(num))) };
			yield return new ReadTrial("The CDAnet carriers that were asked before") { Covers=new[] { "CanadaRows.IsOn" },Operations=new[] { ApiRowTables.Get<Carrier>().List! },
				Rights=ApiRowTables.Get<Carrier>().List!.Permission.Split(',').Select(y => System.Enum.Parse<EnumPermType>(y)).ToArray(),
				Cases=x => new[] { MakeRowsCase("all","CarrierNum",() => Carriers.GetCdaCarriersInUse().OrderBy(y => y.CarrierNum)) } };
			yield return new ReadTrial("When claims were sent, and of which ones nobody knows it") { Covers=new[] { "Etranss.GetClaimNumsSentWithin","UnconfirmedSends.GetForClaims" },
				Operations=new[] { ApiRowTables.Get<Etrans>().List! },Rights=new[] { EnumPermType.ClaimView },Cases=x => {
					const int SECONDS_SIXTY_YEARS=60*365*24*3600;
					List<long> listClaimNums=x.GetNums("SELECT DISTINCT ClaimNum FROM etrans WHERE ClaimNum>0 ORDER BY ClaimNum DESC LIMIT 700").Append(NOBODY).ToList();
					string ShowSent(int seconds,EtransType etransType) => string.Join(",",Etranss.GetClaimNumsSentWithin(listClaimNums.ToList(),seconds,etransType).OrderBy(y => y));
					return new[] { MakeValueCase("sent, ever",() => ShowSent(SECONDS_SIXTY_YEARS,EtransType.ClaimSent)),MakeValueCase("printed, ever",() => ShowSent(SECONDS_SIXTY_YEARS,EtransType.ClaimPrinted)),
						MakeValueCase("sent, in the last second",() => ShowSent(1,EtransType.ClaimSent)),
						MakeValueCase("nobody knows whether they were sent",() => string.Join(",",OpenPmsDentalBusiness.Eclaims.UnconfirmedSends.GetForClaims(listClaimNums.ToList()).OrderBy(y => y.Key)
							.Select(y => y.Key+" "+y.Value.ToString("s",System.Globalization.CultureInfo.InvariantCulture)))) };
				} };
		}

		private static Procedure? OrNull(Procedure procedure) {
			return procedure.ProcNum==0 ? null : procedure;
		}

		///<summary>The note and its signatures are no columns of the procedure's table.</summary>
		private static ReadTrial MakeNotes(string name,Func<List<long>,IEnumerable<Procedure>> funcRead,bool hasSecond) {
			return new ReadTrial(name) { Operations=new[] { ApiRowTables.Get<ProcNote>().List! },Rights=new[] { EnumPermType.ChartModule },Cases=x => {
				List<long> listProcNums=x.GetNums("SELECT DISTINCT ProcNum FROM procnote WHERE ProcNum>0 ORDER BY ProcNum DESC LIMIT 20").Append(NOBODY).ToList();
				return new[] { new ReadCase("the last ones with a note",() => {
					DataTable table=new DataTable("Notes") { Columns={ { "ProcNum",typeof(long) },"Note","User","Signature","Second" } };
					foreach(Procedure procedure in funcRead(listProcNums.ToList())) {
						table.Rows.Add(procedure.ProcNum,procedure.Note,procedure.UserNum,procedure.Signature+"|"+procedure.SigIsTopaz,hasSecond ? procedure.UserNum2+"|"+procedure.Signature2+"|"+procedure.SigIsTopaz2 : "");
					}
					return table;
				}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="ProcNum" } } } };
			} };
		}

		private static ReadTrial MakeOfClaimProcs(string name,string column,Func<List<long>,List<ClaimProc>> funcRead) {
			return new ReadTrial(name) { Operations=new[] { ApiRowTables.Get<ClaimProc>().List! },Rights=_arrayRightsClaimProc,Cases=x => {
				List<long> listNums=x.GetNums("SELECT DISTINCT "+column+" FROM claimproc WHERE "+column+">0 ORDER BY "+column+" DESC LIMIT 700").Append(NOBODY).ToList();
				ReadCase readCase=MakeRowsCase("the last ones","ClaimProcNum",() => funcRead(listNums.ToList()));
				readCase.Rules.TablesWithoutOrder=new[] { ReadResult.NAME };//the program asks the database for none
				return new[] { readCase };
			} };
		}
		#endregion Procedures, claim procedures, appointments and referrals

		#region Ledger
		private static IEnumerable<ReadTrial> GetLedger() {
			EnumPermType[] arrayRights={ EnumPermType.AccountModule };
			yield return MakeByKeys("Payments.GetPayments","payment","PayNum",ApiRowTables.Get<Payment>().List!,arrayRights,Payments.GetPayments);
			yield return MakeByKeys("PaySplits.GetForAdjustments","adjustment","AdjNum",ApiRowTables.Get<PaySplit>().List!,arrayRights,PaySplits.GetForAdjustments,"SplitNum");
			yield return MakeByKeys("PaySplits.GetForProcs","procedurelog","ProcNum",ApiRowTables.Get<PaySplit>().List!,arrayRights,PaySplits.GetForProcs,"SplitNum");
			yield return WithoutOrder(MakeByKeys("PaySplits.GetForPayPlans","payplan","PayPlanNum",ApiRowTables.Get<PaySplit>().List!,arrayRights,PaySplits.GetForPayPlans,"SplitNum"));
			yield return MakeByKey("PayPlans.GetOne","payplan","PayPlanNum",ApiRowTables.Get<PayPlan>().Get!,arrayRights,PayPlans.GetOne,"LedgerRows.IsOn");
			yield return MakeByKeys("PayPlans.GetMany","payplan","PayPlanNum",ApiRowTables.Get<PayPlan>().List!,arrayRights,x => PayPlans.GetMany(x.ToArray()));
			yield return MakeByPatient("PayPlans.GetForPats","PayPlanNum",new[] { ApiRowTables.Get<PayPlan>().List! },arrayRights,x => PayPlans.GetForPats(new List<long> { x },x));
			yield return MakeByKeys("Adjustments.GetMany","adjustment","AdjNum",ApiRowTables.Get<Adjustment>().List!,arrayRights,Adjustments.GetMany);
			yield return MakeByKeys("Adjustments.GetForProcs","procedurelog","ProcNum",ApiRowTables.Get<Adjustment>().List!,arrayRights,Adjustments.GetForProcs,"AdjNum");
			yield return MakeByPatient("Adjustments.Refresh","AdjNum",new[] { ApiRowTables.Get<Adjustment>().List! },arrayRights,Adjustments.Refresh);
			yield return MakeByKey("Adjustments.GetOne","adjustment","AdjNum",ApiRowTables.Get<Adjustment>().Get!,arrayRights,Adjustments.GetOne);
			yield return MakeByPatient("Adjustments.GetAdjustForPats","AdjNum",new[] { ApiRowTables.Get<Adjustment>().List! },arrayRights,x => Adjustments.GetAdjustForPats(new List<long> { x }).OrderBy(y => y.AdjNum));
			yield return MakeByPatient("Payments.Refresh","PayNum",new[] { ApiRowTables.Get<Payment>().List! },arrayRights,x => Payments.Refresh(x).OrderBy(y => y.PayNum));
			yield return MakeByPatient("Payments.GetTransfers","PayNum",new[] { ApiRowTables.Get<Payment>().List! },arrayRights,x => Payments.GetTransfers(new List<long> { x }).OrderBy(y => y.PayNum));
			yield return MakeByPatient("PaySplits.GetForPats","SplitNum",new[] { ApiRowTables.Get<PaySplit>().List! },arrayRights,x => PaySplits.GetForPats(new List<long> { x }).OrderBy(y => y.SplitNum));
			yield return MakeByKeys("PaySplits.GetForPayPlanCharges","payplancharge","PayPlanChargeNum",ApiRowTables.Get<PaySplit>().List!,arrayRights,x => PaySplits.GetForPayPlanCharges(x).OrderBy(y => y.SplitNum),"SplitNum");
			yield return MakeByRow("PaySplits.GetForPayment","paysplit","PayNum",ApiRowTables.Get<PaySplit>().List!,arrayRights,x => PaySplits.GetForPayment(x).OrderBy(y => y.SplitNum),"SplitNum");
			yield return MakeByKeys("PaySplits.GetForPayments","payment","PayNum",ApiRowTables.Get<PaySplit>().List!,arrayRights,x => PaySplits.GetForPayments(x).OrderBy(y => y.SplitNum),"SplitNum");
			yield return MakeByKey("PayPlanCharges.GetOne","payplancharge","PayPlanChargeNum",ApiRowTables.Get<PayPlanCharge>().Get!,arrayRights,PayPlanCharges.GetOne);
			yield return MakeByKeys("PayPlanCharges.GetMany","payplancharge","PayPlanChargeNum",ApiRowTables.Get<PayPlanCharge>().List!,arrayRights,x => PayPlanCharges.GetMany(x).OrderBy(y => y.PayPlanChargeNum));
			yield return MakeByKeys("PayPlanCharges.GetForPayPlans","payplan","PayPlanNum",ApiRowTables.Get<PayPlanCharge>().List!,arrayRights,
				x => PayPlanCharges.GetForPayPlans(x).OrderBy(y => y.ChargeDate).ThenBy(y => y.PayPlanChargeNum),"PayPlanChargeNum");
			yield return MakeByKeys("PayPlanLinks.GetForPayPlans","payplan","PayPlanNum",ApiRowTables.Get<PayPlanLink>().List!,arrayRights,x => PayPlanLinks.GetForPayPlans(x).OrderBy(y => y.PayPlanLinkNum),"PayPlanLinkNum");
			yield return MakeByKeys("PayPlanLinks.GetForFKeysAndLinkType","procedurelog","ProcNum",ApiRowTables.Get<PayPlanLink>().List!,arrayRights,
				x => PayPlanLinks.GetForFKeysAndLinkType(x,PayPlanLinkType.Procedure).OrderBy(y => y.PayPlanLinkNum),"PayPlanLinkNum");
			yield return MakeByKeys("PayPlanCharges.GetPatientPayPlanCreditsForProcs","procedurelog","ProcNum",ApiRowTables.Get<PayPlanCharge>().List!,arrayRights,
				x => PayPlanCharges.GetPatientPayPlanCreditsForProcs(x).OrderBy(y => y.PayPlanChargeNum),"PayPlanChargeNum");
			yield return new ReadTrial("PayPlanLinks.GetListForLinkTypeAndFKeys") { Operations=new[] { ApiRowTables.Get<PayPlanLink>().List! },Rights=arrayRights,Cases=x =>
				x.GetNums("SELECT AdjNum FROM adjustment ORDER BY AdjNum DESC LIMIT 12").Append(NOBODY).Select(y => MakeValueCase("AdjNum "+y,() =>
					string.Join(",",PayPlanLinks.GetListForLinkTypeAndFKeys(PayPlanLinkType.Adjustment,new List<long> { y })))) };
			yield return new ReadTrial("Adjustments.GetAmtAllocated") { Operations=new[] { ApiRowTables.Get<PaySplit>().List! },Rights=arrayRights,Cases=x =>
				x.GetNums("SELECT DISTINCT AdjNum FROM paysplit WHERE AdjNum!=0 ORDER BY AdjNum DESC LIMIT 8").Append(NOBODY).Select(y => MakeValueCase("AdjNum "+y,() => Adjustments.GetAmtAllocated(y,0).ToString("n2"))) };
			yield return new ReadTrial("PayPlanPeriodsSkipped.GetDates") { Operations=new[] { ApiOperations.GetPayPlanEdit },Rights=arrayRights,Cases=x =>
				x.GetNums("SELECT PayPlanNum FROM payplan WHERE IsDynamic=1 ORDER BY PayPlanNum DESC LIMIT 6").Select(y => MakeValueCase("PayPlanNum "+y,() =>
					string.Join(",",PayPlanPeriodsSkipped.GetDates(y).OrderBy(z => z).Select(z => z.ToString("yyyy-MM-dd"))))) };
			yield return MakeByKey("InstallmentPlans.GetOne","installmentplan","InstallmentPlanNum",ApiRowTables.Get<InstallmentPlan>().Get!,arrayRights,InstallmentPlans.GetOne);
			yield return MakeByPatient("PaySplits.GetUnearnedForPats","SplitNum",new[] { ApiRowTables.Get<PaySplit>().List! },arrayRights,x => PaySplits.GetUnearnedForPats(new List<long> { x }).OrderBy(y => y.SplitNum));
			yield return new ReadTrial("Payments.HasSameCardPaymentOnDate") { Operations=new[] { ApiRowTables.Get<Payment>().List! },Rights=arrayRights,Cases=x =>
				x.GetNums("(SELECT PayNum FROM payment WHERE PaymentSource!=0 ORDER BY PayNum DESC LIMIT 5) UNION (SELECT PayNum FROM payment ORDER BY PayNum DESC LIMIT 3)").SelectMany(payNum => {
					Payment? payment=null;
					string Describe(bool isExcluded) {
						payment??=Payments.GetPayment(payNum);
						return payment==null ? "" : Payments.HasSameCardPaymentOnDate(payment.PatNum,payment.PayAmt,payment.PayDate,isExcluded ? payNum : 0).ToString();
					}
					return new[] { MakeValueCase("PayNum "+payNum,() => Describe(false)),MakeValueCase("PayNum "+payNum+", itself aside",() => Describe(true)) };
				}) };
			yield return new ReadTrial("Statements.GetStatement") { Operations=new[] { ApiOperations.GetStatement },Rights=new[] { EnumPermType.AccountModule,EnumPermType.Billing },Cases=x =>
				x.GetNums("SELECT StatementNum FROM statement ORDER BY StatementNum DESC LIMIT 8").Append(NOBODY).Select(y => new ReadCase("StatementNum "+y,() =>
					FamilyReads.MakeRows("Statement",new[] { Statements.GetStatement(y) },"StatementNum","PatNum","DateSent","DateRangeFrom","DateRangeTo","Note","NoteBold","Mode_","HidePayment","SinglePatient","Intermingled","IsSent",
						"IsReceipt","IsInvoice","SuperFamily","StatementType","IsBalValid","BalTotal","InsEst"))) };
			yield return MakeByRow("InstallmentPlans.GetForFams","installmentplan","PatNum",ApiRowTables.Get<InstallmentPlan>().List!,arrayRights,x => InstallmentPlans.GetForFams(new List<long> { x }).Values,"InstallmentPlanNum");
		}
		#endregion Ledger

		#region What the automations ask
		private static IEnumerable<ReadTrial> GetOfAutomations() {
			yield return new ReadTrial("PatRestrictions.IsRestricted") { Operations=new[] { ApiRowTables.Get<PatRestriction>().List! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule },
				Cases=x => x.GetNums("SELECT DISTINCT PatNum FROM patrestriction ORDER BY PatNum DESC LIMIT 5").Concat(FamilyReads.GetPatNums(x)).Append(NOBODY).Distinct()
					.Select(y => MakeValueCase("PatNum "+y,() => PatRestrictions.IsRestricted(y,PatRestrict.ApptSchedule).ToString())) };
		}

		///<summary>One value in place of rows.</summary>
		private static ReadCase MakeValueCase(string name,Func<string> funcRead) {
			return new ReadCase(name,() => {
				DataTable table=new DataTable("Value") { Columns={ "Value" } };
				table.Rows.Add(funcRead());
				return table;
			});
		}
		#endregion What the automations ask

		#region Sheets that show an image
		private static IEnumerable<ReadTrial> GetSheets() {
			EnumPermType[] arrayRights={ EnumPermType.FamilyModule,EnumPermType.ChartModule };
			ApiOperation[] arrayOperations={ ApiRowTables.Get<Sheet>().List! };
			yield return new ReadTrial("Sheets.GetForDocument") { Covers=new[] { "SheetRows.IsOn" },Operations=arrayOperations,Rights=arrayRights,
				Cases=x => x.GetNums("(SELECT DISTINCT CAST(FieldValue AS SIGNED) FROM sheetfield WHERE FieldType="+(int)SheetFieldType.PatImage+" AND FieldValue REGEXP '^[1-9][0-9]*$' ORDER BY SheetFieldNum DESC LIMIT 10) "
					+"UNION (SELECT DISTINCT DocNum FROM sheet WHERE DocNum>0 ORDER BY SheetNum DESC LIMIT 5)").Append(NOBODY).Distinct().Select(y => MakeRowsCase("DocNum "+y,"SheetNum",() => Sheets.GetForDocument(y))) };
			yield return new ReadTrial("Sheets.GetForMount") { Operations=arrayOperations,Rights=arrayRights,
				Cases=x => x.GetNums("SELECT DISTINCT CAST(SUBSTRING(FieldValue,10) AS SIGNED) FROM sheetfield WHERE FieldType="+(int)SheetFieldType.PatImage+" AND FieldValue REGEXP '^MountNum:[1-9][0-9]*$' LIMIT 5")
					.Append(NOBODY).Select(y => MakeRowsCase("MountNum "+y,"SheetNum",() => Sheets.GetForMount(y))) };
			yield return MakeByPatient("Sheets.GetForPatientForToday","SheetNum",arrayOperations,arrayRights,Sheets.GetForPatientForToday);
		}
		#endregion Sheets that show an image

		#region Any table
		private static ReadCase MakeRowsCase<T>(string name,string key,Func<IEnumerable<T>> funcRead) where T:TableBase {
			return new ReadCase(name,() => FamilyReads.MakeRows("Rows",funcRead())) { Rules=new ReadRules { Keys={ [ReadResult.NAME]=key } } };
		}

		///<summary>The first and the last rows of the table, and nobody.</summary>
		private static ReadTrial MakeByKey<T>(string name,string table,string key,ApiOperation apiOperation,EnumPermType[] arrayRights,Func<long,T> funcRead,params string[] arrayCovers) where T:TableBase {
			return new ReadTrial(name) { Covers=arrayCovers,Operations=new[] { apiOperation },Rights=arrayRights,
				Cases=x => x.GetNums("(SELECT "+key+" FROM "+table+" ORDER BY "+key+" LIMIT 5) UNION (SELECT "+key+" FROM "+table+" ORDER BY "+key+" DESC LIMIT 5)").Append(NOBODY)
					.Select(y => MakeRowsCase(key+" "+y,key,() => funcRead(y) is T row ? new[] { row } : Array.Empty<T>())) };
		}

		///<summary>For some that rows of the table name in a column, and nobody.</summary>
		private static ReadTrial MakeByRow<T>(string name,string table,string column,ApiOperation apiOperation,EnumPermType[] arrayRights,Func<long,IEnumerable<T>> funcRead,string key) where T:TableBase {
			return new ReadTrial(name) { Operations=new[] { apiOperation },Rights=arrayRights,
				Cases=x => x.GetNums("SELECT "+column+" FROM "+table+" WHERE "+column+">0 GROUP BY "+column+" ORDER BY COUNT(*) DESC,"+column+" LIMIT 6").Append(NOBODY).Select(y => MakeRowsCase(column+" "+y,key,() => funcRead(y))) };
		}

		///<summary>More than one question takes, the last first, and nobody among them. keyOfRows: where the rows are another table's than the numbers.</summary>
		///<summary>Many rows by their numbers. The program asks the database for no order.</summary>
		private static ReadTrial MakeByKeys<T>(string name,string table,string key,ApiOperation apiOperation,EnumPermType[] arrayRights,Func<List<long>,IEnumerable<T>> funcRead,string keyOfRows="") where T:TableBase {
			return WithoutOrder(new ReadTrial(name) { Operations=new[] { apiOperation },Rights=arrayRights,Cases=x => {
				List<long> listNums=x.GetNums("SELECT "+key+" FROM "+table+" ORDER BY "+key+" DESC LIMIT 1200").Append(NOBODY).ToList();
				return new[] { MakeRowsCase("the last ones",keyOfRows=="" ? key : keyOfRows,() => funcRead(listNums.ToList())) };
			} });
		}

		///<summary>The program asks the database for no order.</summary>
		private static ReadTrial WithoutOrder(ReadTrial readTrial) {
			Func<ReadData,IEnumerable<ReadCase>> funcCases=readTrial.Cases;
			readTrial.Cases=x => funcCases(x).Select(y => {
				y.Rules.TablesWithoutOrder=new[] { ReadResult.NAME };
				return y;
			});
			return readTrial;
		}

		private static ReadTrial MakeByPatient<T>(string name,string key,ApiOperation[] arrayOperations,EnumPermType[] arrayRights,Func<long,IEnumerable<T>> funcRead,params string[] arrayCovers) where T:TableBase {
			return new ReadTrial(name) { Covers=arrayCovers,Operations=arrayOperations,Rights=arrayRights,Cases=x => FamilyReads.GetPatNums(x).Append(NOBODY).Select(y => MakeRowsCase("PatNum "+y,key,() => funcRead(y))) };
		}
		#endregion Any table
	}
}
