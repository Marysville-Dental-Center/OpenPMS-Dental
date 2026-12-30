// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, S13 to S16 and 3.13): what enters insurance from outside through the OpenPMS API: an 834 enrollment file's
// members, Trojan's plan files, the Canadian carrier list and the pending insurance of a form; and Database Maintenance's fixes of the area's tables. The
// program reads the files and asks its questions; the API writes, with the logs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class ImportCalls {
		private const string SOURCE_834="Ins834";
		private const string LEAVE_OUT="LeaveOut";

		#region 834
		///<summary>A member of an 834 file who is a patient already: the columns the file changes, logged as the import's. Nothing is sent when none does. True when the API left out the new e-mail address,
		///because another patient has it: the patient has the old one again.</summary>
		public static bool SavePatient(Patient patient,Patient patientOld) {
			JsonObject? jsonObjectAnswer=PatientCalls.SaveChanged(ApiRowTables.Get<Patient>(),patient,PatientCalls.GetChanged(ApiRowTables.Get<Patient>(),patient,patientOld),patientOld,"patient",
				new JsonObject { ["SameForFamily"]=new JsonArray(),["Source"]=SOURCE_834,["WhenEmailTaken"]=LEAVE_OUT });
			string emailOld=patientOld.Email??"";
			if((patient.Email??"")==emailOld || jsonObjectAnswer?.ContainsKey(nameof(Patient.Email))!=true || ((string?)jsonObjectAnswer[nameof(Patient.Email)]??"")!=emailOld) {
				return false;
			}
			patient.Email=emailOld;
			return true;
		}

		///<summary>A member of an 834 file who is new: a patient who heads a family of their own. The answer is put into the patient. True when the API left out the e-mail address, because another patient has
		///it.</summary>
		public static bool CreatePatient(Patient patient) {
			bool hasEmail=!string.IsNullOrEmpty(patient.Email);
			ApiRowTable apiRowTable=ApiRowTables.Get<Patient>();
			Patient patientEmpty=new Patient();
			JsonObject jsonObjectBody=PatientCalls.ToBody(apiRowTable,patient,apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)
				&& !ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,patient),ApiRowValues.FromField(x,patientEmpty))));
			jsonObjectBody[nameof(Patient.PatStatus)]=patient.PatStatus.ToString();
			jsonObjectBody[nameof(Patient.Gender)]=patient.Gender.ToString();
			jsonObjectBody["DuplicateOk"]=true;//the import has looked for the patient by name and birth date
			jsonObjectBody["Source"]=SOURCE_834;
			jsonObjectBody["WhenEmailTaken"]=LEAVE_OUT;
			Patient patientStored=PatientSaves.ToPatient(InsuranceCalls.Save<JsonObject>(patient,ApiOperations.CreatePatient,jsonObjectBody,"",isCreating:true),
				ApiOperations.CreatePatient.OperationId);
			SetupListRefusal.CopyColumns(patientStored,patient);
			return hasEmail && string.IsNullOrEmpty(patient.Email);
		}

		public static InsPlanMemberImport ImportMember(ImportInsPlanMemberRequest importInsPlanMemberRequest) {
			return InsuranceCalls.Save<InsPlanMemberImport>(importInsPlanMemberRequest,ApiOperations.ImportInsPlanMember,importInsPlanMemberRequest,"");
		}
		#endregion 834

		#region Trojan
		///<summary>One plan of Trojan's file: carrier, employer, group, the notes of every subscription, the benefits when isUpdatingBenefits, and the plan's note unless
		///null. False when no plan has the Trojan ID, and for a blank one: nothing is sent then.</summary>
		public static bool ApplyTrojan(TrojanObject trojanObject,Carrier carrier,bool isUpdatingBenefits,string? planNote) {
			if(!TrojanDeletedPlans.IsTrojanID(trojanObject.TROJANID)) {
				return false;
			}
			TextFit.FitRow(carrier);
			JsonObject jsonObjectBody=InsuranceCalls.ToBody(new ApplyTrojanPlanRequest { TrojanID=trojanObject.TROJANID,Carrier=CarrierCalls.ToDetails(carrier),
				EmployerName=TextFit.Start(trojanObject.ENAME,ColumnWidths.Get<Employer>(nameof(Employer.EmpName))),GroupName=InsPlans.FitGroupName(trojanObject.PLANDESC),GroupNum=InsPlans.FitGroupNum(trojanObject.POLICYNO),BenefitNotes=trojanObject.BenefitNotes??"",
				PlanNote=planNote });
			if(isUpdatingBenefits) {
				JsonArray jsonArrayBenefits=InsPlanEditCalls.ToJson(trojanObject.BenefitList);
				foreach(JsonObject jsonObjectBenefit in jsonArrayBenefits.OfType<JsonObject>()) {
					jsonObjectBenefit.Remove(nameof(Benefit.YearlyMaximum));//Trojan doesn't know it: the API carries over what was decided (docs/specs/yearly-maximum-mark.md, section 5)
				}
				jsonObjectBody[nameof(ApplyTrojanPlanRequest.Benefits)]=jsonArrayBenefits;
			}
			return InsuranceCalls.Post<TrojanPlanResult>(ApiOperations.ApplyTrojanPlan,jsonObjectBody,timeout:InsuranceCalls.TimeoutMany).PlanNum!=null;
		}

		///<summary>The plans of a Trojan ID that Trojan deleted: marked in their note, without the ID, and nobody covered by them any more. Nothing is sent for a blank ID.
		///</summary>
		public static void DropTrojan(string trojanId) {
			if(!TrojanDeletedPlans.IsTrojanID(trojanId)) {
				return;
			}
			InsuranceCalls.Post<JsonObject>(ApiOperations.DropTrojanPlan,new DropTrojanPlanRequest { TrojanID=trojanId },timeout:InsuranceCalls.TimeoutMany);
		}
		#endregion Trojan

		///<summary>The Canadian network's carrier list. listImport: what is taken from it besides the network's facts ("Phone", "Address", "Name", "AddMissing").</summary>
		public static void ImportCanadianCarriers(List<CanadianCarrierEntry> listEntries,List<string> listImport,bool isAutomatic) {
			InsuranceCalls.Post<CanadianCarrierImport>(ApiOperations.ImportCanadianCarriers,new ImportCanadianCarriersRequest { Carriers=listEntries,Import=listImport,
				IsAutomatic=isAutomatic },timeout:InsuranceCalls.TimeoutMany);
		}

		///<summary>READS-SIGNALS: whether the API keeps the text of the Canadian list itself, as the entry of type ItransNcpl: where insurance setup is read through it, for a server that is only saved through can be older than
		///ListText. Otherwise the program looks into the database for the list imported last, and stores the new one there.</summary>
		public static bool IsCanadianListKept() {
			return ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup) && InsuranceCalls.IsRouted();
		}

		///<summary>The same with the text of the list, which the API keeps unless a carrier could not be written. isSame: nothing was imported, for an automatic import brought the list that was imported last.
		///countSkipped: carriers that could not be written.</summary>
		public static (bool isSame,int countSkipped) ImportCanadianCarriers(List<CanadianCarrierEntry> listEntries,List<string> listImport,bool isAutomatic,string listText,DateTime dateTimeList) {
			CanadianCarrierImport canadianCarrierImport=InsuranceCalls.Post<CanadianCarrierImport>(ApiOperations.ImportCanadianCarriers,new ImportCanadianCarriersRequest { Carriers=listEntries,Import=listImport,
				IsAutomatic=isAutomatic,ListText=listText,ListDateTime=PracticeClock.ToApi(dateTimeList) },timeout:InsuranceCalls.TimeoutMany);//without a time: now
			return (canadianCarrierImport.IsSameList==true,canadianCarrierImport.Skipped);
		}

		///<summary>InsPendings.Convert. Throws ApplicationException when it was refused.</summary>
		public static InsPendingConvertResult ConvertPending(long insPendingNum,long carrierNum,long planNum,int ordinal,List<long> listInsPendingNumsAlso) {
			JsonObject jsonObject=InsuranceCalls.Refusing(() => InsuranceCalls.Post<JsonObject>(ApiOperations.ConvertInsPending,new ConvertInsPendingRequest {
				CarrierNum=carrierNum,PlanNum=planNum,Ordinal=ordinal>0 ? ordinal : (int?)null,AlsoInsPendingNums=listInsPendingNumsAlso },
				nameof(InsPending.InsPendingNum),insPendingNum));
			List<long> ToKeys(string name) => (jsonObject[name] as JsonArray??new JsonArray()).Select(x => SetupListsApi.GetLong(x)).ToList();
			return new InsPendingConvertResult { CarrierNum=SetupListsApi.GetLong(jsonObject["CarrierNum"]),PlanNum=SetupListsApi.GetLong(jsonObject["PlanNum"]),
				InsSubNum=SetupListsApi.GetLong(jsonObject["InsSubNum"]),IsCarrierCreated=(bool?)jsonObject["IsCarrierCreated"]??false,
				IsPlanCreated=(bool?)jsonObject["IsPlanCreated"]??false,IsInsSubCreated=(bool?)jsonObject["IsInsSubCreated"]??false,ListPatPlanNums=ToKeys("PatPlanNums"),
				ListPatNumsChanged=ToKeys("PatNumsChanged"),ListNotes=(jsonObject["Notes"] as JsonArray??new JsonArray()).Select(x => (string?)x??"").ToList() };
		}

		///<summary>The API's answers name a patient by number ("patient #12: ..."); staff read the name, as the program's own notes have it. funcGetName:
		///Patients.GetNameFL.</summary>
		public static List<string> NamePatients(List<string> listNotes,Func<long,string> funcGetName) {
			return listNotes.Select(x => Regex.Replace(x,@"^patient #(\d{1,18})(?=:)",match => {
				string name=funcGetName(long.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture));
				return string.IsNullOrEmpty(name) ? match.Value : name;
			},RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)).ToList();
		}
	}

	///<summary>Database Maintenance's checks whose fix writes insurance setup or fees (runInsuranceMaintenanceCheck). Finding and the breakdown stay reads of the
	///program.</summary>
	public static class InsuranceMaintenance {
		///<summary>The area's tables, whose rows only the API writes once the area is routed.</summary>
		private static readonly string[] _arrayAreaTables=InsuranceOperations.Tables.Select(x => x.TableName).Concat(new[] { "clearinghouse","insbluebook","insbluebookrule",
			"inseditlog","inseditpatlog","insverifyhist","insplanpreference" }).ToArray();

		public static bool IsAreaTable(string tableName) {
			return _arrayAreaTables.Contains(tableName.ToLowerInvariant());
		}

		public static bool IsFixRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && InsuranceCalls.IsOn();
		}

		///<summary>The check's Fix: the program's log text as the API answers it, or, when it could not be done, a line naming the check and the API's words.</summary>
		public static string RunFix(string checkName,bool verbose) {
			return RunFix(checkName,verbose,out _);
		}

		public static string RunFix(string checkName,bool verbose,out int numberFixed) {
			numberFixed=0;
			try {
				InsuranceCalls.IsRouted();//throws when the API cannot be used
				InsuranceMaintenanceCheckResult result=InsuranceCalls.Post<InsuranceMaintenanceCheckResult>(ApiOperations.RunInsuranceMaintenanceCheck,
					new RunInsuranceMaintenanceCheckRequest { Check=checkName,Mode="Fix",Verbose=verbose ? true : (bool?)null },timeout:InsuranceCalls.TimeoutMany);
				numberFixed=result.NumberFound;
				return result.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-INS: runInsuranceMaintenanceCheck "+checkName+" (Fix) refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
