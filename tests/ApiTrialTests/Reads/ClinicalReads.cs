// READS-G10: the small clinical windows (docs/port-notes/READS-CLINICAL.md): a patient's problems, allergies, medications, prescriptions, interventions, encounters and family health, the pop-ups of a family, and the
// radiology orders of the user; what Medical shows, a prescription and its alerts, and the rules for clinical decisions.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class ClinicalReads {
		private const string NAME="Clinical, ";

		public static IEnumerable<ReadTrial> Get() {
			yield return MakeOfPatient<Allergy>("allergies","allergy",new[] { "Allergies.Refresh","Allergies.GetAll" },("all",x => Allergies.Refresh(x)),("with the inactive",x => Allergies.GetAll(x,showInactive:true)),
				("active",x => Allergies.GetAll(x,showInactive:false)));
			yield return MakeOfPatient<Disease>("problems","disease",new[] { "Diseases.Refresh","Diseases.GetPatientDiseases" },("all",x => Diseases.Refresh(x)),("active",x => Diseases.Refresh(x,showActiveOnly:true)),
				("as Medical shows them",x => Diseases.GetPatientDiseases(x,includeInactive:false)),("as Medical shows all",x => Diseases.GetPatientDiseases(x,includeInactive:true)));
			yield return MakeOfPatient<MedicationPat>("medications","medicationpat",new[] { "MedicationPats.Refresh","MedicationPats.GetMedPatsForReconcile" },("all",x => MedicationPats.Refresh(x,includeDiscontinued:true)),
				("taken now",x => MedicationPats.Refresh(x,includeDiscontinued:false)),("to reconcile",x => MedicationPats.GetMedPatsForReconcile(x)));
			yield return MakeOfPatient<RxPat>("prescriptions","rxpat",new[] { "RxPats.GetAllTypesForPat" },("prescriptions",x => RxPats.GetAllTypesForPat(x)));
			yield return MakeOfPatient<Intervention>("interventions","intervention",new[] { "Interventions.Refresh" },("all",x => Interventions.Refresh(x)),("tobacco",x => Interventions.Refresh(x,InterventionCodeSet.TobaccoCessation)));
			yield return MakeOfPatient<Encounter>("encounters","encounter",new[] { "Encounters.Refresh" },("all",x => Encounters.Refresh(x)));
			yield return MakeOfPatient<FamilyHealth>("family health","familyhealth",new[] { "FamilyHealths.GetFamilyHealthForPat" },("all",x => FamilyHealths.GetFamilyHealthForPat(x)));
			yield return new ReadTrial(NAME+"the patient dashboard") { Operations=new[] { ApiOperations.GetPatientDashboard },Rights=new[] { EnumPermType.DashboardWidget },
				Cases=x => x.GetNums("SELECT SheetDefNum FROM sheetdef WHERE SheetType="+(int)SheetTypeEnum.PatientDashboardWidget+" ORDER BY SheetDefNum DESC LIMIT 3").SelectMany(sheetDefNum =>
					WithNotes(x.GetNums("SELECT PatNum FROM patient WHERE PatNum IN(8000012,8000021,8000031) OR PatNum IN(SELECT * FROM (SELECT PatNum FROM patplan ORDER BY PatPlanNum DESC LIMIT 3) insured) ORDER BY PatNum"))
						.Select(patNum => new ReadCase("SheetDefNum "+sheetDefNum+", PatNum "+patNum,() => ShowDashboard(DashboardFacts.Read(Patients.GetPat(patNum),SheetDefs.GetSheetDef(sheetDefNum)),sheetDefNum),() => {
							DashboardQuestion dashboardQuestion=new DashboardQuestion(patNum,sheetDefNum,Clinics.ClinicNum);//as the dashboard beside the module asks
							return ShowDashboard(DashboardReads.Read(dashboardQuestion,ClinicalCalls.GetSession().Send<JsonObject>(dashboardQuestion.MakeCall()).Value!),sheetDefNum);
						}))) };
			yield return new ReadTrial(NAME+"vaccine codes one by one") { Covers=new[] { "Cvxs.GetByCode","Cvxs.GetOneFromDb","Cvxs.CodeExists","Cvxs.HasCodes","Cvxs.GetAll","Cvxs.GetBySearchText" },Operations=new[] { ApiOperations.ListCvxs },
				Cases=x => {
					using DataTable table=new DataConnection().GetTable("SELECT CvxCode FROM cvx WHERE CvxCode!='' ORDER BY CvxCode LIMIT 2");
					string[] arrayCodes=table.Rows.Cast<DataRow>().Select(y => y[0].ToString()!).Append("NOCODE").ToArray();
					return new[] { new ReadCase("all",() => string.Join(",",Cvxs.GetAll().Select(y => y.CvxNum).Order())+" "+Cvxs.HasCodes()),
						new ReadCase("by words",() => string.Join(" | ",new[] { "","vaccine","a 1" }.Select(y => string.Join(",",Cvxs.GetBySearchText(y).Select(z => z.CvxNum).Order())))) }.Concat(arrayCodes.Select(code => new ReadCase(code,
						() => Cvxs.GetByCode(code)?.Description+" "+Cvxs.GetOneFromDb(code)?.CvxNum+" "+Cvxs.CodeExists(code))));
				} };
			yield return new ReadTrial(NAME+"races and ethnicities") { Covers=new[] { "PatientRaces.GetForPatient" },Operations=new[] { ApiOperations.ListPatientRaces },Rights=new[] { EnumPermType.FamilyModule },
				Cases=x => x.GetNums("SELECT DISTINCT PatNum FROM patientrace WHERE PatNum>0 ORDER BY PatNum LIMIT 3").Select(patNum => new ReadCase("PatNum "+patNum,
					() => string.Join("\n",PatientRaces.GetForPatient(patNum).OrderBy(y => y.PatientRaceNum).Select(y => y.PatientRaceNum+" "+y.CdcrecCode+" "+y.Description+" "+y.IsEthnicity+" "+y.HeirarchicalCode)))) };
			yield return new ReadTrial(NAME+"the patients of a name and a birthday") { Covers=new[] { "Patients.GetListPatNumsByNameAndBirthday" },Operations=new[] { ApiOperations.SearchPatients },
				Cases=x => x.GetNums("SELECT PatNum FROM patient WHERE LName!='' AND FName!='' AND Birthdate>'1880-01-01' ORDER BY PatNum DESC LIMIT 5").Select(patNum => {
					using DataTable table=new DataConnection().GetTable("SELECT LName,FName,Birthdate FROM patient WHERE PatNum="+patNum);//told by its number alone
					(string lName,string fName,DateTime birthdate)=(table.Rows[0][0].ToString()!,table.Rows[0][1].ToString()!,Convert.ToDateTime(table.Rows[0][2],CultureInfo.InvariantCulture));
					return new ReadCase("as PatNum "+patNum,() => string.Join(" | ",new[] { Patients.GetListPatNumsByNameAndBirthday(lName,fName,birthdate),Patients.GetListPatNumsByNameAndBirthday(lName.ToUpperInvariant(),fName,birthdate,isPreferredMatch:true),
						Patients.GetListPatNumsByNameAndBirthday(lName,fName.Substring(1),birthdate,isExactMatch:false) }.Select(y => string.Join(",",y.Order()))));
				}) };
			//Who may not see a birth date gets none: Add Family then asks, as for a patient without one
			yield return new ReadTrial(NAME+"the patients of a name") { Covers=new[] { "Patients.GetListByName" },Operations=new[] { ApiOperations.SearchPatients },
				Cases=x => x.GetNums("SELECT PatNum FROM patient WHERE LName!='' AND FName!='' AND PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY PatNum DESC LIMIT 5").Select(patNum => {
					using DataTable table=new DataConnection().GetTable("SELECT LName,FName FROM patient WHERE PatNum="+patNum);//told by its number alone
					(string lName,string fName)=(table.Rows[0][0].ToString()!,table.Rows[0][1].ToString()!);
					return new ReadCase("as PatNum "+patNum,() => string.Join(" | ",new[] { Patients.GetListByName(lName,fName,0),Patients.GetListByName(lName.ToUpperInvariant(),fName,patNum) }
						.Select(y => string.Join(",",y.OrderBy(z => z.PatNum).Select(z => z.PatNum+" "+z.PatStatus)))));
				}) };
			yield return new ReadTrial(NAME+"the members of an enrollment file") { Covers=new[] { "Patients.GetAllPatsFor834Imports" },Operations=new[] { ApiOperations.SearchPatients },
				Cases=x => new[] { new ReadCase("ten patients and nobody",() => {
					List<Patient> listMembers=x.GetNums("SELECT PatNum FROM patient WHERE LName!='' AND FName!='' AND Birthdate>'1880-01-01' AND PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY PatNum DESC LIMIT 10").Select(patNum => {
						using DataTable table=new DataConnection().GetTable("SELECT LName,FName,Birthdate FROM patient WHERE PatNum="+patNum);
						return new Patient { LName=table.Rows[0][0].ToString(),FName=table.Rows[0][1].ToString(),Birthdate=Convert.ToDateTime(table.Rows[0][2],CultureInfo.InvariantCulture) };
					}).Append(new Patient { LName="Sample-nobody",FName="Nemo",Birthdate=new DateTime(1901,2,3) }).ToList();
					List<PatientFor834Import> listPatients=MemberMatches.IsOn() ? MemberMatches.Find(listMembers) : Patients.GetAllPatsFor834Imports();
					listPatients.Sort();
					return string.Join("\n",listMembers.Select((y,i) => i+": "+string.Join(",",PatientFor834Import.GetPatientLimitedsByNameAndBirthday(y,listPatients).Select(z => z.PatNum).Distinct().Order())));
				}) } };
			yield return MakeOfPatient<RefAttach>("referrals with a summary of care","refattach",new[] { "RefAttaches.GetRefAttachesForSummaryOfCareForPat" },("all",x => RefAttaches.GetRefAttachesForSummaryOfCareForPat(x)));
			yield return new ReadTrial(NAME+"automations to run") { Operations=new[] { ApiOperations.ListAutomationsToRun },Cases=x => GetPatNumsOfAutomations(x).Select(patNum => new ReadCase("PatNum "+patNum,
				() => ShowAutomations(patNum,isRouted:false),() => ShowAutomations(patNum,isRouted:true)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="AutomationNum" } } }) };
			yield return new ReadTrial("Clinical, names of vaccine codes") { Covers=new[] { "Cvxs.GetNames" },Operations=new[] { ApiOperations.ListCvxs },Rights=new EnumPermType[0],Cases=x => new[] { 1,3 }.Select(count =>
				new ReadCase(count+" codes",() => string.Join(",",Cvxs.GetNames(new List<string> { "20","115","999999" }.Take(count).ToList()).OrderBy(y => y.Key,StringComparer.Ordinal).Select(y => y.Key+"="+y.Value)))) };
			yield return new ReadTrial(NAME+"pop-ups of a family") { Covers=new[] { "FamilyPopupList.Get" },Operations=new[] { ApiOperations.ListFamilyPopups },
				Cases=x => GetPatNumsOfPopups(x).Select(y => Patients.GetPat(y)).SelectMany(patient => new[] { false,true }.Select(withArchived => new ReadCase("PatNum "+patient.PatNum+(withArchived ? ", deleted ones too" : ""),
					() => ShowPopups(FamilyPopupList.Get(patient,withArchived))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="PopupNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } })) };//the window sorts them
			yield return new ReadTrial(NAME+"radiology orders of the user") { Covers=new[] { "RadiologyOrderList.Get" },Operations=new[] { ApiOperations.ListRadiologyOrders },
				Cases=_ => new[] { new ReadCase("the user's",() => ShowOrders(RadiologyOrderList.Get(Security.CurUser.ProvNum))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="ProcNum" },
					OrderColumns={ [ReadResult.NAME]="AptDateTime" } } } } };
			yield return MakeOfPatient<Vitalsign>("vital signs","vitalsign",new[] { "Vitalsigns.Refresh","Vitalsigns.GetOneWithValidHeightAndWeight" },("all",x => Vitalsigns.Refresh(x)),
				("the newest with height and weight",x => new[] { Vitalsigns.GetOneWithValidHeightAndWeight(x) }.Where(y => y!=null).ToList()));
			yield return MakeOfPatient<EhrMeasureEvent>("measure events","ehrmeasureevent",new[] { "EhrMeasureEvents.RefreshByType" },("tobacco use",x => EhrMeasureEvents.RefreshByType(x,EhrMeasureEventType.TobaccoUseAssessed)),
				("medications documented",x => EhrMeasureEvents.RefreshByType(x,EhrMeasureEventType.CurrentMedsDocumented)));
			yield return new ReadTrial(NAME+"measure events of all patients") { Covers=new[] { "EhrMeasureEvents.GetAllByTypeFromDB","EhrMeasureEvents.GetLatestInfoByType" },Operations=new[] { ApiRowTables.Get<EhrMeasureEvent>().List! },
				Rights=new[] { EnumPermType.ChartModule },Cases=x => new[] { new ReadCase("all of two years",() => ShowEvents(DateTime.Today.AddYears(-2),DateTime.Today,null)),new ReadCase("all",() => ShowEvents(new DateTime(1900,1,1),DateTime.MaxValue,null)) }
					.Concat(x.GetNums("SELECT EventType FROM ehrmeasureevent GROUP BY EventType ORDER BY COUNT(*) DESC,EventType LIMIT 4").Append((long)EhrMeasureEventType.PatientList).Distinct()
						.Select(num => new ReadCase("kind "+num,() => ShowEvents(new DateTime(1900,1,1),DateTime.Today.AddDays(-1),(EhrMeasureEventType)num)+"\nthe newest: "+EhrMeasureEvents.GetLatestInfoByType((EhrMeasureEventType)num)))) };
			yield return MakeOfPatient<RxPat>("prescriptions that aren't controlled","rxpat",new[] { "RxPats.GetPermissableForDateRange" },("of 20 years",x => RxPats.GetPermissableForDateRange(x,DateTime.Today.AddYears(-20),DateTime.Today)),
				("of one",x => RxPats.GetPermissableForDateRange(x,DateTime.Today.AddYears(-1),DateTime.Today)));
			//Without Secure Messaging of the third summary, which says through the API that it can't check web mail yet.
			yield return new ReadTrial(NAME+"the EHR window's summary of a patient") { Covers=new[] { "EhrMeasures.GetInOrder","EhrMeasures.FillMuSecureMessaging","Procedures.GetProcsRadiologyCpoeForPat","ProcNotes.GetProcNotesForPat" },
				Operations=new[] { ApiRowTables.Get<EhrMeasureEvent>().List!,ApiRowTables.Get<ProcNote>().List!,ApiRowTables.Get<RxPat>().List! },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetPatNumsMedical(x).Concat(x.GetNums("SELECT PatNum FROM procnote WHERE PatNum>0 GROUP BY PatNum ORDER BY MAX(ProcNoteNum) DESC LIMIT 3")).Distinct().Select(patNum => new ReadCase("PatNum "+patNum,() => {
					Patient patient=Patients.GetPat(patNum);
					(DateTime dateStart,DateTime dateEnd)=(DateTime.Today.AddYears(-1),DateTime.Today);
					return ShowMeasures(EhrMeasures.GetMu(patient,dateStart,dateEnd))+"\n"+ShowMeasures(EhrMeasures.GetMu2(patient,dateStart,dateEnd))+"\n"
						+ShowMeasures(EhrMeasures.GetMu2Mod(patient,dateStart,dateEnd).FindAll(y => y.MeasureType!=EhrMeasureType.SecureMessaging));
				})) };
			yield return MakeOne<Vitalsign>("one exam of vital signs","vitalsign","VitalsignNum",new[] { "Vitalsigns.GetOne" },("",x => Vitalsigns.GetOne(x)));
			yield return MakeOne<EhrNotPerformed>("one reason why something was not done","ehrnotperformed","EhrNotPerformedNum",new[] { "EhrNotPerformeds.GetOne" },("",x => EhrNotPerformeds.GetOne(x)));
			yield return MakeOne<Disease>("one problem","disease","DiseaseNum",new[] { "Diseases.GetOne" },("",x => Diseases.GetOne(x)));
			yield return MakeOne<RxPat>("one prescription","rxpat","RxNum",new[] { "RxPats.GetRx" },("",x => RxPats.GetRx(x)));
			yield return new ReadTrial(NAME+"what an exam of vital signs belongs to") { Covers=new[] { "Vitalsigns.GetFromEhrNotPerformedNum","Vitalsigns.GetListFromPregDiseaseNum" },
				Operations=new[] { ApiRowTables.Get<Vitalsign>().List! },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT EhrNotPerformedNum FROM ehrnotperformed ORDER BY EhrNotPerformedNum LIMIT 3").Append(999999999)//not 0, which most exams have and no window asks for
					.Select(y => new ReadCase("EhrNotPerformedNum "+y,() => FamilyReads.MakeRows("Exams",new[] { Vitalsigns.GetFromEhrNotPerformedNum(y) })))
					.Concat(x.GetNums("SELECT DiseaseNum FROM disease ORDER BY DiseaseNum LIMIT 3").Select(y => new ReadCase("DiseaseNum "+y,() => FamilyReads.MakeRows("Exams",Vitalsigns.GetListFromPregDiseaseNum(y))))) };
			yield return new ReadTrial(NAME+"when a pop-up was changed last") { Covers=new[] { "Popups.GetLastEditDateTimeForPopup" },Operations=new[] { ApiRowTables.Get<Popup>().List! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT PopupNum FROM popup WHERE PopupNumArchive=0 ORDER BY PopupNum LIMIT 5").Select(y => new ReadCase("PopupNum "+y,() => ReadResult.ToText(Popups.GetLastEditDateTimeForPopup(y)))) };
			yield return new ReadTrial(NAME+"the pop-ups to show for a patient") { Covers=new[] { "Popups.GetForPatient" },Operations=new[] { ApiRowTables.Get<Popup>().List! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT DISTINCT PatNum FROM popup WHERE PatNum>0 ORDER BY PatNum LIMIT 5").Select(y => new ReadCase("PatNum "+y,() => FamilyReads.MakeRows("PopUps",Popups.GetForPatient(Patients.GetPat(y)).OrderBy(z => z.PopupNum)))) };
			yield return new ReadTrial(NAME+"an allergy's definition by its UNII") { Covers=new[] { "AllergyDefs.GetByUnii" },Operations=new[] { ApiRowTables.Get<AllergyDef>().List! },
				Cases=x => x.GetNums("SELECT AllergyDefNum FROM allergydef WHERE UniiCode!='' ORDER BY AllergyDefNum LIMIT 3").Select(y => AllergyDefs.GetOne(y).UniiCode).Append("TESTUNII09").Distinct()
					.Select(y => new ReadCase("UniiCode "+y,() => FamilyReads.MakeRows("Definitions",new[] { AllergyDefs.GetByUnii(y,"") }))) };
			yield return MakeCoded("interventions with the names of their codes","intervention","CodedRows.GetInterventions",ApiRowTables.Get<Intervention>().List!,x => ShowCoded(CodedRows.GetInterventions(x),y => y.InterventionNum));
			yield return MakeCoded("encounters with the names of their codes","encounter","CodedRows.GetEncounters",ApiRowTables.Get<Encounter>().List!,x => ShowCoded(CodedRows.GetEncounters(x),y => y.EncounterNum));
			yield return new ReadTrial(NAME+"Medical, a patient as the window shows them") { Operations=new[] { ApiOperations.GetMedicalHistory },Rights=new[] { EnumPermType.ChartModule },Writes=new[] { EnumPermType.MedicalInfoViewed },
				IsLineEachTime=true,IsReread=true,Cases=x => WithNotes(GetPatNumsMedical(x)).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowMedicalDirect(patNum),() => ShowMedicalRouted(patNum)) { Rules=new ReadRules {
					Keys={ [TABLE+"Medications"]="MedicationPatNum",[TABLE+"Problems"]="DiseaseNum",[TABLE+"Allergies"]="AllergyNum",[TABLE+"AllergyNames"]="AllergyNum",[TABLE+"Vitalsigns"]="VitalsignNum",
						[TABLE+"FamilyHealths"]="FamilyHealthNum",[TABLE+"Assessments"]="EhrMeasureEventNum",[TABLE+"Interventions"]="InterventionNum",[TABLE+"CodedNames"]="Kind,RowNum",[TABLE+"Codes"]="Kind,Code",
						[TABLE+"Facts"]="Fact" },
					TablesWithoutOrder=new[] { "Medications","Problems","Allergies","AllergyNames","Vitalsigns","FamilyHealths","Assessments","Interventions","CodedNames","Codes" }.Select(y => TABLE+y).ToArray() } }) };//by day where the window sorts, else by number
			yield return new ReadTrial(NAME+"Edit Rx") { Operations=new[] { ApiOperations.GetRxPatEdit,ApiOperations.GetNewRxPatEdit },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetRxNums(x).Select(rxNum => MakeRx("RxNum "+rxNum,() => RxPats.GetRx(rxNum),rxNum)).Concat(x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcStatus IN (1,2) GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2")
					.Select(patNum => MakeRx("a new one, PatNum "+patNum,() => new RxPat { PatNum=patNum,RxDate=DateTime.Today },0))) };
			yield return new ReadTrial(NAME+"alerts of a prescription") { Covers=new[] { "RxAlertOfPatient.Get" },Operations=new[] { ApiOperations.ListRxAlertMatches },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetRxDefNums(x).SelectMany(rxDefNum => GetPatNumsMedical(x).Select(patNum => new ReadCase("RxDefNum "+rxDefNum+", PatNum "+patNum,() => ShowAlerts(RxAlertOfPatient.Get(patNum,rxDefNum))) {
					Rules=new ReadRules { TablesWithoutOrder=new[] { ReadResult.NAME } } })) };
			yield return new ReadTrial(NAME+"whether the note of a problem is the patient's own") { Covers=new[] { "PatientsOwnWords.ReadForms" },Rights=new[] { EnumPermType.ChartModule,EnumPermType.FamilyModule },//the problem's: the forms take more
				Operations=new[] { ApiRowTables.Get<Disease>().Get!,ApiOperations.GetPatientForms,ApiOperations.GetEFormWhole,ApiOperations.GetSheetWhole },
				Cases=x => x.GetNums("(SELECT DiseaseNum FROM disease INNER JOIN eform ON eform.PatNum=disease.PatNum WHERE PatNote!='' GROUP BY DiseaseNum ORDER BY DiseaseNum LIMIT 3) UNION (SELECT DiseaseNum FROM disease INNER JOIN sheet "
					+"ON sheet.PatNum=disease.PatNum AND sheet.IsDeleted=0 AND sheet.SheetType IN ("+(int)SheetTypeEnum.PatientForm+","+(int)SheetTypeEnum.MedicalHistory+") WHERE PatNote!='' GROUP BY DiseaseNum ORDER BY DiseaseNum LIMIT 3)")
					.Select(diseaseNum => new ReadCase("DiseaseNum "+diseaseNum,() => {
						Disease disease=Diseases.GetOne(diseaseNum);
						return new PatientsOwnWords(disease.PatNum).IsProblem(disease.PatNote).ToString();
					})) };
			yield return new ReadTrial(NAME+"rules for clinical decisions") { Covers=new[] { "EhrTriggers.TriggerMatch","EhrTriggers.TriggerMatchEach" },Operations=new[] { ApiOperations.MatchEhrTriggers },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetPatNumsMedical(x).SelectMany(patNum => new[] {
					new ReadCase("all definitions, PatNum "+patNum,() => ShowRules(EhrTriggers.TriggerMatchEach(GetDefinitions(x),Patients.GetPat(patNum)))),
					new ReadCase("a new medication, PatNum "+patNum,() => ShowRules(GetDefinitions(x).OfType<Medication>().Take(3).Select(y => EhrTriggers.TriggerMatch(y,Patients.GetPat(patNum),isNew:true)).ToList())) }) };
		}

		private const string TABLE=ReadResult.NAME+".";

		///<summary>By number: the program's question leaves the order of two of the same moment open.</summary>
		private static string ShowEvents(DateTime dateStart,DateTime dateEnd,EhrMeasureEventType? ehrMeasureEventType) {
			return string.Join("\n",EhrMeasureEvents.GetAllByTypeFromDB(dateStart,dateEnd,ehrMeasureEventType??default,isAll:ehrMeasureEventType==null).OrderBy(x => x.EhrMeasureEventNum)
				.Select(x => x.EhrMeasureEventNum+" "+x.EventType+" "+x.DateTEvent.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+" "+x.PatNum+" "+x.MoreInfo));
		}

		private static string ShowMeasures(List<EhrMu> listEhrMus) {
			return string.Join("\n",listEhrMus.Select(x => x.MeasureType+" "+x.Met+" | "+x.Details+" | "+x.Action+" | "+x.Action2));
		}

		private static JsonObject Send(ApiCall apiCall) {
			return ClinicalCalls.GetSession().Send<JsonObject>(apiCall).Value!;
		}

		private static DataTable MakeTable(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
			return table;
		}

		#region Rows with the names of their codes
		private static ReadTrial MakeCoded(string name,string table,string covers,ApiOperation apiOperation,Func<long,DataTable> func) {
			return new ReadTrial(NAME+name) { Covers=new[] { covers },Operations=new[] { apiOperation },
				Rights=(apiOperation.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray(),
				Cases=x => x.GetNums("SELECT PatNum FROM "+table+" WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3").Select(patNum => new ReadCase("PatNum "+patNum,() => func(patNum)) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="RowNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
		}

		private static DataTable ShowCoded<T>(List<CodedRow<T>> listCodedRows,Func<T,long> funcGetKey) where T:TableBase {
			DataTable table=new DataTable { Columns={ "RowNum","Name" } };
			listCodedRows.ForEach(x => table.Rows.Add(funcGetKey(x.Row),x.Name??""));
			return table;
		}
		#endregion Rows with the names of their codes

		#region Medical
		///<summary>Those with medical rows, with a coverage, and with neither.</summary>
		private static List<long> GetPatNumsOfAutomations(ReadData readData) {
			return GetPatNumsMedical(readData).Concat(readData.GetNums("(SELECT PatNum FROM patplan WHERE Ordinal=1 AND PatNum IN(SELECT PatNum FROM patient) ORDER BY PatNum LIMIT 8) UNION "
				+"(SELECT patient.PatNum FROM patplan INNER JOIN patient ON patient.PatNum=patplan.PatNum INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum WHERE DateTerm>'1880-01-01' ORDER BY PatNum LIMIT 5) UNION "
				+"(SELECT PatNum FROM patient WHERE PatStatus=0 AND Birthdate<'1880-01-01' ORDER BY PatNum DESC LIMIT 3) UNION (SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY Birthdate DESC,PatNum LIMIT 3)")).Distinct().ToList();
		}

		///<summary>Of the made-up ones (tools/ApiTrial/read-rows.sql, and the old rows with an age), whether each would run. None is run.</summary>
		private static DataTable ShowAutomations(long patNum,bool isRouted) {
			DataTable table=new DataTable { Columns={ { "AutomationNum",typeof(long) },{ "IsMet",typeof(bool) } } };
			foreach(List<string> listProcCodes in new[] { new List<string> { "READAUTO" },new List<string> { "OR060","OR070" } }) {
				AutomationsAsked? automationsAsked=isRouted ? new AutomationsAsked(patNum,EnumAutomationTrigger.ProcedureComplete,listProcCodes,null) : null;
				foreach(Automation automation in Automations.GetDeepCopy().Where(x => AutomationClinicMismatches.GetAutomationCodes(x).Intersect(listProcCodes).Any())) {
					table.Rows.Add(automation.AutomationNum,Automations.IsMet<object?>(automation,EnumAutomationTrigger.ProcedureComplete,listProcCodes,patNum,null,automationsAsked));
				}
			}
			return table;
		}

		private static List<long> GetPatNumsMedical(ReadData readData) {
			List<long> listPatNums=new[] { "medicationpat","disease","allergy","vitalsign","familyhealth","ehrmeasureevent","intervention" }
				.SelectMany(x => readData.GetNums("SELECT PatNum FROM "+x+" WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT PatNum FROM patient WHERE SmokingSnoMed!='' ORDER BY PatNum LIMIT 1")).Concat(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY PatNum LIMIT 1")).Distinct().ToList();
			HashSet<long> hashSetThere=readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus!="+(int)PatientStatus.Deleted
				+(Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,true) ? "" : " AND PatStatus!="+(int)PatientStatus.Archived)).ToHashSet();
			return listPatNums.FindAll(hashSetThere.Contains);
		}

		///<summary>The program makes the row for the notes of a patient who has none while it reads. Reading through the API writes nothing, so it is done before.</summary>
		private static List<long> WithNotes(List<long> listPatNums) {
			listPatNums.ForEach(x => PatientNotes.Refresh(x,Patients.GetPat(x).Guarantor));
			return listPatNums;
		}

		private static DataSet ShowMedicalDirect(long patNum) {
			SecurityLogs.MakeLogEntry(EnumPermType.MedicalInfoViewed,patNum,"Patient medical information viewed");//as FormMedical
			Patient patient=Patients.GetPat(patNum);
			PatientNote patientNote=PatientNotes.Refresh(patNum,patient.Guarantor);
			(EhrMeasureEvent? ehrMeasureEvent,long ehrNotPerformedNum)=MedicalHistoryDirect.GetDocumentedToday(patNum);
			MedicalTobacco medicalTobacco=MedicalHistoryDirect.GetTobaccoCodes();
			medicalTobacco.ListAssessments=MedicalHistoryDirect.GetAssessments(patNum);
			medicalTobacco.ListInterventions=MedicalHistoryDirect.GetInterventions(patNum);
			medicalTobacco.ListMedicationPats=MedicalHistoryDirect.GetCessationMedicationPats(patNum);
			if(patient.SmokingSnoMed!="") {
				medicalTobacco.DictSmokingStatuses[patient.SmokingSnoMed]=Snomeds.GetByCode(patient.SmokingSnoMed)?.Description;
			}
			List<Allergy> listAllergies=Allergies.GetAll(patNum,showInactive:true);
			return ShowMedical(MedicationPats.Refresh(patNum,includeDiscontinued:true),Diseases.GetPatientDiseases(patNum,includeInactive:true),listAllergies,x => AllergyDefs.GetOne(x.AllergyDefNum)?.Description,Vitalsigns.Refresh(patNum),
				FamilyHealths.GetFamilyHealthForPat(patNum),medicalTobacco,("premedication",patient.Premed),("urgent",patient.MedUrgNote),("smoking",patient.SmokingSnoMed),("medical",patientNote.Medical),
				("medical, whole",patientNote.MedicalComp),("service",patientNote.Service),("documented",ehrMeasureEvent?.EhrMeasureEventNum??0),("not documented",ehrNotPerformedNum));
		}

		private static DataSet ShowMedicalRouted(long patNum) {
			MedicalHistoryQuestion medicalHistoryQuestion=new MedicalHistoryQuestion(patNum,isEhr:true);
			MedicalHistoryData medicalHistoryData=new MedicalHistoryData(medicalHistoryQuestion,Send(medicalHistoryQuestion.MakeCall()));
			return ShowMedical(medicalHistoryData.MakeMedicationPats(true),medicalHistoryData.MakeDiseases(true),medicalHistoryData.MakeAllergies(true),x => medicalHistoryData.GetAllergyName(x.AllergyNum),medicalHistoryData.MakeVitalsigns(),
				medicalHistoryData.MakeFamilyHealths(),medicalHistoryData.Tobacco!,("premedication",medicalHistoryData.Premed),("urgent",medicalHistoryData.MedUrgNote),("smoking",medicalHistoryData.SmokingSnoMed),
				("medical",medicalHistoryData.NoteMedical),("medical, whole",medicalHistoryData.NoteMedicalComp),("service",medicalHistoryData.NoteService),("documented",medicalHistoryData.EhrMeasureEventNumToday),
				("not documented",medicalHistoryData.EhrNotPerformedNumToday));
		}

		private static DataSet ShowMedical(List<MedicationPat> listMedicationPats,List<Disease> listDiseases,List<Allergy> listAllergies,Func<Allergy,string?> funcGetName,List<Vitalsign> listVitalsigns,List<FamilyHealth> listFamilyHealths,
			MedicalTobacco medicalTobacco,params (string fact,object? value)[] arrayFacts)
		{
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Medications",listMedicationPats));
			dataSet.Tables.Add(FamilyReads.MakeRows("Problems",listDiseases));
			dataSet.Tables.Add(FamilyReads.MakeRows("Allergies",listAllergies));
			dataSet.Tables.Add(FamilyReads.MakeRows("Vitalsigns",listVitalsigns));
			dataSet.Tables.Add(FamilyReads.MakeRows("FamilyHealths",listFamilyHealths));
			dataSet.Tables.Add(FamilyReads.MakeRows("Assessments",medicalTobacco.ListAssessments.Select(x => x.Row)));
			dataSet.Tables.Add(FamilyReads.MakeRows("Interventions",medicalTobacco.ListInterventions.Select(x => x.Row)));
			DataTable tableNames=MakeTable("AllergyNames","AllergyNum","Name");
			listAllergies.ForEach(x => tableNames.Rows.Add(x.AllergyNum,funcGetName(x)??"none"));
			dataSet.Tables.Add(tableNames);
			DataTable tableCoded=MakeTable("CodedNames","Kind","RowNum","Name");
			medicalTobacco.ListAssessments.ForEach(x => tableCoded.Rows.Add("assessment",x.Row.EhrMeasureEventNum,(x.Name??"none")+" | "+(x.NameResult??"none")));
			medicalTobacco.ListInterventions.ForEach(x => tableCoded.Rows.Add("intervention",x.Row.InterventionNum,x.Name??"none"));
			medicalTobacco.ListMedicationPats.ForEach(x => tableCoded.Rows.Add("medication",x.Row.MedicationPatNum,x.Name??"none"));
			dataSet.Tables.Add(tableCoded);
			DataTable tableCodes=MakeTable("Codes","Kind","Code","Name");
			foreach(KeyValuePair<string,string?> keyValuePair in medicalTobacco.DictSmokingStatuses) {
				tableCodes.Rows.Add("smoking",keyValuePair.Key,keyValuePair.Value??"none");
			}
			if(medicalTobacco.ListCodesAssessment.Count>0) {//else the tab is off, and the program does not read the others
				foreach((string kind,List<EhrCode> listEhrCodes) in new[] { ("assessment",medicalTobacco.ListCodesAssessment),("user",medicalTobacco.ListCodesUser),("non-user",medicalTobacco.ListCodesNonUser),
					("status used",medicalTobacco.ListCodesStatusUsed),("counseling",medicalTobacco.ListCodesCounseling),("medication",medicalTobacco.ListCodesMedication),("intervention used",medicalTobacco.ListCodesInterventionUsed) })
				{
					listEhrCodes.ForEach(x => tableCodes.Rows.Add(kind,x.CodeValue,x.Description));
				}
			}
			dataSet.Tables.Add(tableCodes);
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			arrayFacts.ToList().ForEach(x => tableFacts.Rows.Add(x.fact,ReadResult.ToText(x.value)));
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}
		#endregion Medical

		#region Prescriptions
		private static List<long> GetRxNums(ReadData readData) {
			string there=" FROM rxpat INNER JOIN patient ON patient.PatNum=rxpat.PatNum AND patient.PatStatus NOT IN ("+(int)PatientStatus.Deleted+","+(int)PatientStatus.Archived+") WHERE rxpat.RxType=0";
			return readData.GetNums("SELECT rxpat.RxNum"+there+" ORDER BY rxpat.RxNum DESC LIMIT 5").Concat(readData.GetNums("SELECT rxpat.RxNum"+there+" AND rxpat.ProcNum>0 ORDER BY rxpat.RxNum LIMIT 3"))
				.Concat(readData.GetNums("SELECT rxpat.RxNum"+there+" AND rxpat.RxNum IN (SELECT sheetfield.FieldValue FROM sheetfield INNER JOIN sheet ON sheet.SheetNum=sheetfield.SheetNum AND sheet.SheetType="+(int)SheetTypeEnum.Rx
					+" WHERE sheetfield.FieldName='RxNum') ORDER BY rxpat.RxNum LIMIT 3")).Distinct().ToList();
		}

		private static ReadCase MakeRx(string name,Func<RxPat> funcGetRx,long rxNum) {
			return new ReadCase(name,() => {
				RxPat rxPat=funcGetRx();
				List<Procedure> listProcedures=RxPatEditData.GetProceduresDirect(rxPat,rxPat.RxDate.Year<1880 ? DateTime.Today : rxPat.RxDate);
				return ShowRx(rxNum==0 ? null : rxPat,rxNum==0 ? 0 : Sheets.GetRx(rxPat.PatNum,rxPat.RxNum)?.SheetNum??0,listProcedures,x => ProcMultiVisits.IsProcInProcess(x.ProcNum));
			},() => {
				RxPatEditQuestion rxPatEditQuestion=new RxPatEditQuestion(rxNum,funcGetRx().PatNum);
				RxPatEditData rxPatEditData=new RxPatEditData(rxPatEditQuestion,Send(rxPatEditQuestion.MakeCall()));
				return ShowRx(rxPatEditData.RxPat,rxPatEditData.SheetNum,rxPatEditData.ListProcedures,x => rxPatEditData.ProcNumsInProcess.Contains(x.ProcNum));
			}) { Rules=new ReadRules { Keys={ [TABLE+"Rx"]="RxNum",[TABLE+"Procedures"]="ProcNum",[TABLE+"Facts"]="Fact" } } };
		}

		private static DataSet ShowRx(RxPat? rxPat,long sheetNum,List<Procedure> listProcedures,Func<Procedure,bool> funcIsInProcess) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Rx",new[] { rxPat }));
			DataTable tableProcedures=MakeTable("Procedures","ProcNum","CodeNum","ProcStatus","DateTP","DateComplete","ToothNum","Surf","IsInProcess");
			listProcedures.ForEach(x => tableProcedures.Rows.Add(x.ProcNum,x.CodeNum,x.ProcStatus,ReadResult.ToText(x.DateTP),ReadResult.ToText(x.DateComplete),x.ToothNum,x.Surf,funcIsInProcess(x)));
			dataSet.Tables.Add(tableProcedures);
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			tableFacts.Rows.Add("sheet",ReadResult.ToText(sheetNum));
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		private static List<long> GetRxDefNums(ReadData readData) {
			return readData.GetNums("SELECT RxDefNum FROM rxalert WHERE RxDefNum IN (SELECT RxDefNum FROM rxdef) GROUP BY RxDefNum ORDER BY COUNT(*) DESC,RxDefNum LIMIT 3");
		}

		private static DataTable ShowAlerts(List<RxAlertOfPatient> listRxAlertOfPatients) {
			DataTable table=new DataTable { Columns={ "Kind","Name","Message","IsHighSignificance" } };
			listRxAlertOfPatients.ForEach(x => table.Rows.Add(x.Kind,x.Name,x.Message,x.IsHighSignificance));
			return table;
		}
		#endregion Prescriptions

		#region Rules
		///<summary>A few of each kind that a rule can name, those that patients have most first; and one whose definition is gone.</summary>
		private static List<object?> GetDefinitions(ReadData readData) {
			List<object?> listDefinitions=new List<object?> { null };
			listDefinitions.AddRange(readData.GetNums("SELECT DiseaseDefNum FROM disease GROUP BY DiseaseDefNum ORDER BY COUNT(*) DESC,DiseaseDefNum LIMIT 10").Select(x => DiseaseDefs.GetItem(x)));
			listDefinitions.AddRange(readData.GetNums("SELECT MedicationNum FROM medicationpat WHERE MedicationNum>0 GROUP BY MedicationNum ORDER BY COUNT(*) DESC,MedicationNum LIMIT 10").Select(x => Medications.GetMedication(x)));
			listDefinitions.AddRange(readData.GetNums("SELECT AllergyDefNum FROM allergy GROUP BY AllergyDefNum ORDER BY COUNT(*) DESC,AllergyDefNum LIMIT 10").Select(x => AllergyDefs.GetOne(x)));
			return listDefinitions;
		}

		private static DataTable ShowRules(IReadOnlyList<List<CDSIntervention>> listInterventions) {
			DataTable table=new DataTable { Columns={ "Place","Rule","Text","References","Instructions","Bibliography" } };
			for(int i=0;i<listInterventions.Count;i++) {
				foreach(CDSIntervention cdsIntervention in listInterventions[i]??new List<CDSIntervention>()) {
					table.Rows.Add(i,cdsIntervention.EhrTrigger.EhrTriggerNum,cdsIntervention.InterventionMessage,string.Join(" | ",cdsIntervention.TriggerObjects.Select(x => x.Type+" "+x.Code+" "+x.CodeSystem+" "+x.Description)),
						cdsIntervention.EhrTrigger.Instructions,cdsIntervention.EhrTrigger.Bibliography);
				}
			}
			return table;
		}
		#endregion Rules

		///<summary>The three patients with the most of them, and one without any. The question names no order but that of the encounters.</summary>
		private static ReadTrial MakeOfPatient<T>(string name,string table,string[] arrayCovers,params (string name,Func<long,List<T>> func)[] arrayQuestions) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return new ReadTrial(NAME+name) { Covers=arrayCovers,Operations=new[] { apiRowTable.List! },
				Rights=(apiRowTable.List!.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray(),
				Cases=x => x.GetNums("SELECT PatNum FROM "+table+" WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3")
					.Concat(x.GetNums("SELECT PatNum FROM patient WHERE NOT EXISTS(SELECT 1 FROM "+table+" WHERE "+table+".PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1"))
					.SelectMany(patNum => arrayQuestions.Select(y => new ReadCase(y.name+", PatNum "+patNum,() => y.func(patNum)) { Rules=new ReadRules { ColumnsLeftOut=apiRowTable.NotServed.Keys.ToList(),
						TablesWithoutOrder=typeof(T)==typeof(Encounter) ? Array.Empty<string>() : new[] { ReadResult.NAME },
						OrderColumns={ [ReadResult.NAME]=typeof(T)==typeof(Encounter) ? nameof(Encounter.DateEncounter) : "" } } })) };
		}

		///<summary>The first and the last few of the table, and a number that no row has.</summary>
		private static ReadTrial MakeOne<T>(string name,string table,string key,string[] arrayCovers,(string name,Func<long,T?> func) question) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return new ReadTrial(NAME+name) { Covers=arrayCovers,Operations=new[] { apiRowTable.Get! },
				Rights=(apiRowTable.Get!.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray(),
				Cases=x => x.GetNums("SELECT "+key+" FROM "+table+" ORDER BY "+key+" LIMIT 3").Concat(x.GetNums("SELECT "+key+" FROM "+table+" ORDER BY "+key+" DESC LIMIT 3")).Append(999999999).Distinct()
					.Select(y => new ReadCase(key+" "+y,() => FamilyReads.MakeRows("Row",new[] { question.func(y) }))) };
		}

		private static List<long> GetPatNumsOfPopups(ReadData readData) {
			return readData.GetNums("SELECT popup.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum GROUP BY popup.PatNum ORDER BY COUNT(*) DESC,popup.PatNum LIMIT 3")
				.Concat(readData.GetNums("SELECT other.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum INNER JOIN patient other ON other.Guarantor=patient.Guarantor AND other.PatNum!=patient.PatNum ORDER BY other.PatNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT other.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum AND patient.SuperFamily>0 INNER JOIN patient other ON other.SuperFamily=patient.SuperFamily "
					+"AND other.Guarantor!=patient.Guarantor ORDER BY other.PatNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY PatNum LIMIT 1")).Distinct().ToList();
		}

		///<summary>What each box shows. A treatment-planned procedure counts only with an active plan.</summary>
		private static DataTable ShowDashboard(DashboardFacts dashboardFacts,long sheetDefNum) {
			DataTable table=new DataTable { Columns={ "Box","Row","Shown" } };
			foreach(SheetField sheetField in dashboardFacts.MakeSheet(SheetDefs.GetSheetDef(sheetDefNum)).SheetFields) {
				if(sheetField.FieldType==SheetFieldType.StaticText) {
					table.Rows.Add("Text",sheetField.SheetFieldDefNum,sheetField.FieldValue);
				}
				if(sheetField.FieldType==SheetFieldType.PatImage) {
					table.Rows.Add("Picture",sheetField.SheetFieldDefNum,(dashboardFacts.DictTexts==null ? DashboardFacts.GetPicture(sheetField.FieldValue) : dashboardFacts.DictPictures[sheetField.SheetFieldDefNum])?.DocNum??0);
				}
			}
			for(int i=0;i<dashboardFacts.ListApptOthers.Count;i++) {
				ApptOther apptOther=dashboardFacts.ListApptOthers[i];
				table.Rows.Add("Appointment",i,string.Join("|",apptOther.AptNum,apptOther.AptStatus,ReadResult.ToText(apptOther.AptDateTime),apptOther.Pattern,apptOther.ProvNum,apptOther.ClinicNum,apptOther.NextAptNum,
					apptOther.ProcDescript,apptOther.Note,dashboardFacts.ListPlannedAppts.Exists(x => x.AptNum==apptOther.AptNum)));
			}
			for(int i=0;i<dashboardFacts.ListCoverages.Count;i++) {
				CoverageLeft coverageLeft=dashboardFacts.ListCoverages[i];
				table.Rows.Add("Coverage",i,string.Join("|",new object?[] { coverageLeft.PatPlanNum,coverageLeft.AnnualMax,coverageLeft.Deductible,coverageLeft.DeductibleRemaining,coverageLeft.Used,coverageLeft.Pending,
					coverageLeft.Remaining }.Select(x => ReadResult.ToText(x))));
			}
			if(dashboardFacts.ToothChart!=null) {
				table.Rows.Add("Tooth chart",0,(dashboardFacts.TreatPlanActive!=null)+"|"+string.Join(",",dashboardFacts.ListApptsToday.SelectMany(x => new[] { x.ProvNum,x.ProvHyg }).Where(x => x>0).Distinct()));
				foreach(Procedure procedure in dashboardFacts.ToothChart.GetProcedures().OrderBy(x => x.ProcNum)) {
					table.Rows.Add("Procedure",procedure.ProcNum,string.Join("|",ReadResult.ToText(procedure.ProcDate),procedure.CodeNum,procedure.ProcStatus,procedure.ToothNum,procedure.ToothRange,procedure.Surf,procedure.ProvNum,
						procedure.HideGraphics,dashboardFacts.ToothChart.HashSetLingualClassV.Contains(procedure.ProcNum)));
				}
				table.Rows.Add("Tooth initials",0,string.Join(",",dashboardFacts.ToothChart.ListToothInitials.Select(x => x.ToothInitialNum).OrderBy(x => x)));
				table.Rows.Add("Hardware",0,string.Join(",",dashboardFacts.ToothChart.ListOrthoHardwares.Select(x => x.OrthoHardwareNum).OrderBy(x => x)));
			}
			return table;
		}

		private static DataTable ShowPopups(FamilyPopupList familyPopupList) {
			DataTable table=new DataTable { Columns={ "PopupNum","PatNum","Patient","PopupLevel","IsForPatient","DateTimeEntry","DateTimeDisabled","IsArchived","Description","UserNum" } };
			foreach(Popup popup in familyPopupList.ListPopups) {
				table.Rows.Add(popup.PopupNum,popup.PatNum,familyPopupList.GetName(popup.PatNum),popup.PopupLevel,familyPopupList.PopupNumsForPatient.Contains(popup.PopupNum),ReadResult.ToText(popup.DateTimeEntry),
					ReadResult.ToText(popup.DateTimeDisabled),popup.IsArchived,popup.Description,popup.UserNum);
			}
			return table;
		}

		private static DataTable ShowOrders(List<RadiologyOrderRow> listRadiologyOrderRows) {
			DataTable table=new DataTable { Columns={ "ProcNum","PatNum","CodeNum","AptDateTime","Patient" } };
			listRadiologyOrderRows.ForEach(x => table.Rows.Add(x.Procedure.ProcNum,x.Procedure.PatNum,x.Procedure.CodeNum,ReadResult.ToText(x.AptDateTime),x.PatientName));
			return table;
		}
	}
}
