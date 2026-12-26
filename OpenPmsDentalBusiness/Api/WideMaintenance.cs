// MA-ROUTE-TASKS, round two (docs/port-notes/MA-ROUTE-TASKS.md, "Checks and tools over every table"): Database Maintenance's checks and tools that write nearly every table.
// With an area routed the OpenPMS API does the part of that area's tables, and the program the rest, so that no table has two writers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api {
	///<summary>An area whose maintenance operation has DatesNoZeros, TablesWithClinicNumNegative and SpecialCharactersInNotes for its own tables. Immutable.</summary>
	public sealed class WideArea {
		public ApiArea Area { get; }
		public ApiOperation Operation { get; }
		///<summary>The tables that only the API writes once the area is routed.</summary>
		public IReadOnlyCollection<string> Tables { get; }
		///<summary>Whether one of its tables has a column that SpecialCharactersInNotes cleans; the operation has that check only then.</summary>
		public bool HasNotesCheck { get; }

		internal WideArea(ApiArea apiArea,ApiOperation apiOperation,string tables,bool hasNotesCheck=true) {
			Area=apiArea;
			Operation=apiOperation;
			HasNotesCheck=hasNotesCheck;
			Tables=new HashSet<string>(tables.Split(' '),StringComparer.OrdinalIgnoreCase);
		}

		public bool HasTable(string tableName) {
			return ((HashSet<string>)Tables).Contains(tableName);
		}
	}

	///<summary>What the API did of a check.</summary>
	public sealed class WideFix {
		///<summary>The program's log text as the API answers it; for a refusal a line naming the check and the API's words.</summary>
		public string Log { get; set; }="";
		public long NumberFixed { get; set; }
		public bool IsRefused { get; set; }
	}

	public static class WideMaintenance {
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(10);
		///<summary>Claims and insurance setup have their own (ClaimsMaintenanceRouted, InsuranceMaintenance). Every table with a date that an area writes through the API belongs here,
		///or into the test that compares this list with the program's writers (WideMaintenanceTablesTests), with the reason why not. A table stands with the area whose operation looks
		///at it, not always with the one that saves it: recalls with appointments, statements with the ledger, routine maintenance with the setup lists.</summary>
		private static readonly WideArea[] _arrayAreas={
			new WideArea(ApiArea.Patients,ApiOperations.RunPatientsMaintenanceCheck,"address ehrpatient employer formpat guardian patfield patient patientlink "
				+"patientnote patientrace patrestriction payortype phonenumber popup question reactivation refattach referral referralcliniclink"),
			new WideArea(ApiArea.Procedures,ApiOperations.RunProceduresMaintenanceCheck,"codegroup orthocase orthoplanlink orthoproclink orthoschedule proccodenote procedurecode procedurelog "
				+"procgroupitem procmultivisit procnote"),
			new WideArea(ApiArea.Appointments,ApiOperations.RunAppointmentsMaintenanceCheck,"appointment appointmentrule appointmenttype apptfield apptview apptviewitem histappointment labcase "
				+"labcaseproduct laboratory labturnaround operatory plannedappt recall schedule scheduleop userodapptview"),
			new WideArea(ApiArea.Clinical,ApiOperations.RunClinicalMaintenanceCheck,"allergy allergydef disease diseasedef medication medicationpat familyhealth vitalsign rxpat erxlog perioexam "
				+"periomeasure toothinitial orthochart orthochartrow orthocharttab orthocharttablink orthohardware orthohardwarespec orthorx "
				+"cpt ehrcode ehrlab ehrlabclinicalinfo ehrlabimage ehrlabnote ehrlabresult ehrlabresultscopyto ehrlabspecimen ehrlabspecimencondition ehrlabspecimenrejectreason "
				+"labpanel labresult medicalorder medlab medlabfacattach medlabfacility medlabresult medlabspecimen "
				+"cdspermission drugmanufacturer drugunit eduresource ehramendment ehraptobs ehrcareplan ehrmeasureevent ehrnotperformed ehrprovkey ehrsummaryccd ehrtrigger encounter "
				+"hieclinic icd9 intervention oidinternal reminderrule vaccinedef vaccineobs vaccinepat "
				+"evaluation evaluationcriterion evaluationcriteriondef evaluationdef gradingscale gradingscaleitem reqneeded reqstudent schoolclass schoolcourse"),
			new WideArea(ApiArea.Images,ApiOperations.RunImagesMaintenanceCheck,"document documentpair eform eformdef eformfield eformfielddef eobattach imagedraw mount mountitem mountitemguide "
				+"pearlrequest screen screengroup screenpat sheet sheetdef sheetfield sheetfielddef",hasNotesCheck:false),
			new WideArea(ApiArea.Ledger,ApiOperations.RunLedgerMaintenanceCheck,"adjustment creditcard deposit installmentplan payment payplan payplancharge payplanlink payplantemplate paysplit "
				+"payterminal recurringcharge repeatcharge statement tsitranslog xchargetransaction"),
			//commloghist: the API leaves the dates of this trace as they are, and so must the program: the row says what was, and only the API writes it. A date of zeros there is named.
			new WideArea(ApiArea.TasksCommlog,ApiOperations.RunTasksMaintenanceCheck,"alertcategory alertcategorylink alertitem alertread alertsub commlog commloghist sigmessage signalod "
				+"smsfrommobile smstomobile task taskancestor taskattachment taskhist tasklist tasknote tasksubscription taskunread"),
			new WideArea(ApiArea.TimeClock,ApiOperations.RunTimeCardMaintenanceCheck,"clockevent employee payperiod timeadjust timecardrule",hasNotesCheck:false),
			new WideArea(ApiArea.Accounting,ApiOperations.RunAccountingMaintenanceCheck,"account accountingautopay journalentry reconcile transaction transactioninvoice",
				hasNotesCheck:false),
			new WideArea(ApiArea.Supplies,ApiOperations.RunSuppliesMaintenanceCheck,"supplier supply supplycount supplycountline supplyledger supplylot supplyneeded supplyorder supplyorderitem "
				+"supplyproccode supplyprocpending supplysetting",
				hasNotesCheck:false),
			new WideArea(ApiArea.TreatmentPlans,ApiOperations.RunTreatPlansMaintenanceCheck,"proctp treatplan treatplandecline",hasNotesCheck:false),
			new WideArea(ApiArea.SetupLists,ApiOperations.RunSetupMaintenanceCheck,"certemployee computer dashboardcell definition dispsupply equipment forksetting imagingdevicesetting "
				+"maintitem maintrecord pharmacy scheduledprocess"),
			//securitylog, dbmlog and entrylog are the area's too, and never change: DatesNoZeros names them (DatabaseMaintenances.IsNeverChanged).
			new WideArea(ApiArea.Security,ApiOperations.RunSecurityMaintenanceCheck,"userod grouppermission forkgrouppermission clinic provider sshhostkey",hasNotesCheck:false),
			new WideArea(ApiArea.Email,ApiOperations.RunEmailMaintenance,"emailmessage",hasNotesCheck:false),
		};

		///<summary>Tests only: answers in place of the API.</summary>
		public static Func<WideArea,string,WideFix>? FuncRunOverride { get; set; }
		///<summary>Tests only: answers cleanNotesWhiteSpace and cleanInvalidCharacters in place of the API.</summary>
		public static Func<ApiOperation,List<string>,object>? FuncCleanOverride { get; set; }

		///<summary>Tests only: what the server serves, in place of the session's capabilities.</summary>
		public static Func<SystemCapabilities?>? FuncGetCapabilitiesOverride { get; set; }

		private static bool IsOn(ApiArea apiArea) {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(apiArea) : ApiRouting.AreasInThisBuild.Contains(apiArea);
		}

		///<summary>The routed areas for a Fix, none for a mode that only reads.</summary>
		public static List<WideArea> GetAreas(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix ? _arrayAreas.Where(x => IsOn(x.Area)).ToList() : new List<WideArea>();
		}

		///<summary>The Fix of one of the three checks for the area's tables.</summary>
		public static WideFix RunFix(WideArea wideArea,string checkName) {
			if(FuncRunOverride!=null) {
				return FuncRunOverride(wideArea,checkName);
			}
			try {
				ApiRouting.IsRouted(wideArea.Area);//throws when the API cannot be used
				if(wideArea.Area==ApiArea.Email) {
					return RunFixEmail(checkName);
				}
				JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(wideArea.Operation) { Timeout=_timeout,
					Body=new JsonObject { ["Check"]=checkName,["Mode"]=nameof(DbmMode.Fix) } }).Value!;
				if(!(jsonObject["Log"] is JsonValue jsonValueLog) || !jsonValueLog.TryGetValue(out string? log)
					|| !(jsonObject["NumberFound"] is JsonValue jsonValueNumber) || !jsonValueNumber.TryGetValue(out long numberFixed))
				{
					throw ApiRowValues.MakeInvalidAnswer(wideArea.Operation.OperationId,"Log");
				}
				return new WideFix { Log=log??"",NumberFixed=numberFixed };
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: "+wideArea.Operation.OperationId+" "+checkName+" refused: "+ex.ToLogLine());
				return MakeRefused(wideArea.Area,checkName,ex.Message);
			}
		}

		private static WideFix MakeRefused(ApiArea apiArea,string checkName,string reason) {
			return new WideFix { Log=checkName+" ("+ApiRouting.GetAreaText(apiArea)+"): "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+reason+"\r\n",IsRefused=true };
		}

		///<summary>The e-mail area is routed in every build, also with a server older than this check, which would answer 400: only one that lists the feature is asked.</summary>
		private static WideFix RunFixEmail(string checkName) {
			SystemCapabilities? systemCapabilities=FuncGetCapabilitiesOverride!=null ? FuncGetCapabilitiesOverride() : ApiConnection.GetCapabilities();
			if(!EmailApiClient.IsDateCheckServed(systemCapabilities)) {
				ApiLog.Write("WIDE-MAINTENANCE: "+checkName+" not sent: the API does not list the feature "+EmailApiClient.FeatureEmailDateCheck+".");
				return MakeRefused(ApiArea.Email,checkName,Lans.g("FormDatabaseMaintenance","not available in this version of the OpenPMS API."));
			}
			RunEmailMaintenanceResponse response=ApiEmail.GetClient().RunMaintenance(checkName,isFix:true);
			return new WideFix { Log=response.Log??"",NumberFixed=response.Count };
		}

		#region Notes and texts, by column
		///<summary>Whether only the API writes this column's table.</summary>
		public static bool IsColumnRouted(string tableName) {
			ApiArea? apiArea=GetArea(tableName);
			return apiArea!=null && IsOn(apiArea.Value);
		}

		///<summary>Of the tables with a column these tools change; null for the rest, which the program always writes.</summary>
		private static ApiArea? GetArea(string tableName) {
			return InsuranceMaintenance.IsAreaTable(tableName) ? ApiArea.InsuranceSetup : _arrayAreas.FirstOrDefault(x => x.HasTable(tableName))?.Area;
		}

		///<summary>cleanNotesWhiteSpace for these columns ("commlog.Note"). Throws ApiException, with nothing written.</summary>
		public static WhiteSpaceResult CleanWhiteSpace(List<string> listColumns) {
			return Clean<WhiteSpaceResult>(ApiOperations.CleanNotesWhiteSpace,listColumns,new CleanNotesWhiteSpaceRequest { Columns=listColumns,Mode="Fix" });
		}

		///<summary>cleanInvalidCharacters for these columns, with its line in the security log. Throws ApiException, with nothing written.</summary>
		public static InvalidCharactersResult CleanInvalidCharacters(List<string> listColumns) {
			return Clean<InvalidCharactersResult>(ApiOperations.CleanInvalidCharacters,listColumns,new CleanInvalidCharactersRequest { Columns=listColumns,Mode="Fix" });
		}

		private static T Clean<T>(ApiOperation apiOperation,List<string> listColumns,object body) where T:class {
			if(FuncCleanOverride!=null) {
				return (T)FuncCleanOverride(apiOperation,listColumns);
			}
			foreach(ApiArea? apiArea in listColumns.Select(x => GetArea(x.Split('.')[0])).Where(x => x!=null).Distinct()) {
				ApiRouting.IsRouted(apiArea!.Value);//throws when the API cannot be used
			}
			return SetupListCalls.Send<T>(new ApiCall(apiOperation) { Timeout=_timeout,Body=body }).Value!;
		}
		#endregion Notes and texts, by column
	}
}
