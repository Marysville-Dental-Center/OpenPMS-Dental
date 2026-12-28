// READS-APPT (docs/port-notes/READS-APPT.md, parts 1 and 5): Edit Appointment in one answer of the OpenPMS API: getAppointmentEdit, or getNewAppointmentEdit for an appointment that nothing has stored yet.
// The answer has facts; here they are made into the rows and tables that the window makes from the database (ApptEdit.LoadData).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>Two are equal when they ask the same.</summary>
	public sealed class AppointmentEditQuestion:IApiScreenAsked,IEquatable<AppointmentEditQuestion> {
		private const string PARTS_NEW="Comms,Balances,EstPatientPortion";
		private const string PARTS_STORED="Comms,LabCases,Balances,EstPatientPortion";
		///<summary>0 for one that nothing has stored yet.</summary>
		public long AptNum { get; }
		private readonly long _patNum;
		private readonly ApptStatus _apptStatus;
		private readonly DateTime _dateAppt;
		private readonly bool _isSchool;

		private AppointmentEditQuestion(long aptNum,long patNum,ApptStatus apptStatus,DateTime dateAppt) {
			AptNum=aptNum;
			_patNum=patNum;
			_apptStatus=apptStatus;
			_dateAppt=dateAppt.Date;
			_isSchool=aptNum>0 && !PrefC.GetBool(PrefName.EasyHideDentalSchools);
		}

		public static AppointmentEditQuestion ForStored(long aptNum) {
			return new AppointmentEditQuestion(aptNum,0,ApptStatus.None,DateTime.MinValue);
		}

		///<summary>What is listed for a new one depends on its status and its day.</summary>
		public static AppointmentEditQuestion ForNew(Appointment appointment) {
			return new AppointmentEditQuestion(0,appointment.PatNum,appointment.AptStatus,appointment.AptDateTime);
		}

		internal ApiOperation Operation => AptNum>0 ? ApiOperations.GetAppointmentEdit : ApiOperations.GetNewAppointmentEdit;

		public ApiCall MakeCall() {
			if(AptNum>0) {
				return new ApiCall(Operation) { PathValues=new Dictionary<string,long> { [nameof(AptNum)]=AptNum },
					Query=new[] { KeyValuePair.Create("Parts",PARTS_STORED+(_isSchool ? ",Requirements" : "")) } };
			}
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>> { KeyValuePair.Create("PatNum",AppointmentCalls.ToText(_patNum)),
				KeyValuePair.Create("AptStatus",_apptStatus.ToString()) };
			if(_dateAppt.Year>1880) {
				listParameters.Add(KeyValuePair.Create("AptDate",_dateAppt.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)));
			}
			listParameters.Add(KeyValuePair.Create("Parts",PARTS_NEW));
			return new ApiCall(Operation) { Query=listParameters };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			//Of a stored one the answer says whom it covers.
			return new ApiScreenScope(patNums:_patNum>0 ? new[] { _patNum } : null).WithRequest((MakeCall().Query??Array.Empty<KeyValuePair<string,string>>()).Select(x => x.Key),
				funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:AptNum>0 ? AptNum : (long?)null);
		}

		public bool Equals(AppointmentEditQuestion? other) {
			return other!=null && AptNum==other.AptNum && _patNum==other._patNum && _apptStatus==other._apptStatus && _dateAppt==other._dateAppt && _isSchool==other._isSchool;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as AppointmentEditQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(AptNum,_patNum,_apptStatus,_dateAppt);
		}
	}

	///<summary>A plan as the window shows it: its number and its carrier's name; 0 and "" for none.</summary>
	public readonly struct AppointmentEditPlanShown {
		public long PlanNum { get; }
		public string CarrierName { get; }

		internal AppointmentEditPlanShown(AppointmentEditPlan? appointmentEditPlan) {
			PlanNum=appointmentEditPlan?.PlanNum??0;
			CarrierName=appointmentEditPlan?.CarrierName??"";
		}
	}

	///<summary>One answer, made into what the window works with off its thread.</summary>
	public sealed class AppointmentEditData {
		private const int ROWS_PER_PAGE=1000;
		private const int PAGES_MAX=100;
		///<summary>Until the generated client has it.</summary>
		private static readonly ApiOperation _apiOperationListCommlogs=new ApiOperation("listCommlogs","GET","/commlogs","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
			permission:"FamilyModule,ChartModule,AccountModule,AppointmentsModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject));
		private readonly string _operationId;
		public AppointmentEditQuestion Question { get; }
		///<summary>As it is stored, with its version (ETagShown); null for one that is not.</summary>
		public Appointment? Appointment { get; }
		///<summary>With the columns that the window shows, and the age where the birth date is left out. Not a whole row: never saved as one.</summary>
		public Patient Patient { get; }
		///<summary>It is masked for this user: the answer does not have it.</summary>
		public bool IsBirthdateLeftOut { get; }
		///<summary>What the window makes from the database too: procedures and what each costs the patient, the other appointments they are on, fields, communications, lab cases, the patient's rows, requirements. The
		///family, the plans, the benefits and the history are not in the answer: they are read when somebody adds or opens a procedure.</summary>
		public ApptEdit.LoadData LoadData { get; }=new ApptEdit.LoadData();
		///<summary>Of the appointment, for one that is complete, broken or a patient note.</summary>
		public AppointmentEditPlanShown PlanAppt1 { get; }
		public AppointmentEditPlanShown PlanAppt2 { get; }
		///<summary>Of the patient today, for every other.</summary>
		public AppointmentEditPlanShown PlanPat1 { get; }
		public AppointmentEditPlanShown PlanPat2 { get; }
		///<summary>There are log entries older than those of the answer.</summary>
		public bool HasMoreComms { get; }
		public bool IsHL7MessageSent { get; }
		///<summary>The subscriptions of the patient's coverage whose plan is gone: the coverage is not in the answer, and they are to be repaired.</summary>
		public IReadOnlyList<long> ListInsSubNumsToRepair { get; }

		///<summary>Throws ApiException when a part that was asked for is missing or cannot be read.</summary>
		public AppointmentEditData(AppointmentEditQuestion appointmentEditQuestion,JsonObject jsonObject) {
			Question=appointmentEditQuestion;
			_operationId=appointmentEditQuestion.Operation.OperationId;
			AppointmentEditWindow window;
			try {
				window=jsonObject.Deserialize<AppointmentEditWindow>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
			bool isStored=appointmentEditQuestion.AptNum>0;
			foreach(string name in new[] { nameof(window.Patient),nameof(window.Procedures),nameof(window.OtherAppointments),nameof(window.ApptFields),nameof(window.Comms),nameof(window.Balances) }
				.Concat(isStored ? new[] { nameof(window.Appointment),nameof(window.LabCases) } : new string[0]))
			{
				if(jsonObject[name]==null) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,name);//missing is not empty
				}
			}
			if(isStored) {
				Appointment=(Appointment)ApiRowValues.FromRead(ApiRowTables.Get<Appointment>(),jsonObject[nameof(window.Appointment)]!.AsObject(),_operationId);
				Appointment.ETagShown=window.Appointment!.ETag;
			}
			Patient=MakePatient(window.Patient);
			Patient.EstBalance=(double)window.Balances!.EstBalance;
			IsBirthdateLeftOut=!jsonObject[nameof(window.Patient)]!.AsObject().ContainsKey(nameof(AppointmentEditPatient.Birthdate));
			PlanAppt1=new AppointmentEditPlanShown(window.ApptInsPlan1);
			PlanAppt2=new AppointmentEditPlanShown(window.ApptInsPlan2);
			PlanPat1=new AppointmentEditPlanShown(window.PatInsPlan1);
			PlanPat2=new AppointmentEditPlanShown(window.PatInsPlan2);
			HasMoreComms=window.HasMoreComms==true;
			IsHL7MessageSent=window.IsHL7MessageSent==true;
			ListInsSubNumsToRepair=window.InvalidPatPlans.Where(x => x.PatNum==Patient.PatNum && !x.IsSubscriptionGone).Select(x => x.InsSubNum).Distinct().ToList();
			LoadData.ListProceduresForAppointment=MakeProcedures(window.Procedures,jsonObject);
			LoadData.ListProcPortions=window.Procedures.Select(x => new Appointments.ProcPortion { ProcNum=x.ProcNum??0,
				Amount=x.PatientPortion??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(x.PatientPortion)) }).ToList();
			LoadData.ListAppointments=window.OtherAppointments.Where(x => x.AptNum!=appointmentEditQuestion.AptNum).Select(x => new Appointment { AptNum=x.AptNum,PatNum=Patient.PatNum,AptStatus=ReadEnum<ApptStatus>(x.AptStatus,nameof(x.AptStatus)),
				AptDateTime=PracticeClock.FromApi(x.AptDateTime),NextAptNum=x.NextAptNum??0,ProcDescript=x.ProcDescript }).ToList();
			LoadData.TableApppointmentFields=MakeFields(window.ApptFields);
			LoadData.TableComms=MakeComms(window.Comms!);
			LoadData.ListLabCases=(window.LabCases??new List<AppointmentEditWindowLabCasesItem>()).Select(MakeLabCase).ToList();
			LoadData.ListReqStudents=(window.Requirements??new List<AppointmentEditWindowRequirementsItem>()).Select(x => new ReqStudent { ReqStudentNum=x.ReqStudentNum,ProvNum=x.ProvNum??0,Descript=x.Descript,
				DateCompleted=x.DateCompleted?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,PatNum=Patient.PatNum,AptNum=appointmentEditQuestion.AptNum }).ToList();
			LoadData.TablePatients=Appointments.MakePatTable(Patient,(double)window.Balances!.FamilyBalance,window.PatientPortion??0);
		}

		private TEnum ReadEnum<TEnum>(string? text,string name) where TEnum:struct,Enum {
			if(string.IsNullOrEmpty(text)) {
				return default;
			}
			return Enum.TryParse(text,out TEnum value) && Enum.IsDefined(value) ? value : throw ApiRowValues.MakeInvalidAnswer(_operationId,name);
		}

		private Patient MakePatient(AppointmentEditPatient patient) {
			return new Patient { PatNum=patient.PatNum,Guarantor=patient.Guarantor??0,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,
				Birthdate=patient.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,AgeTold=patient.AgeYears,HmPhone=patient.HmPhone,WkPhone=patient.WkPhone,WirelessPhone=patient.WirelessPhone,
				TxtMsgOk=ReadEnum<YN>(patient.TxtMsgOk,nameof(patient.TxtMsgOk)),Email=patient.Email,CreditType=patient.CreditType,BillingType=patient.BillingType??0,AddrNote=patient.AddrNote,SiteNum=patient.SiteNum??0,
				PriProv=patient.PriProv??0,SecProv=patient.SecProv??0,ClinicNum=patient.ClinicNum??0,PatStatus=ReadEnum<PatientStatus>(patient.PatStatus,nameof(patient.PatStatus)),
				AskToArriveEarly=patient.AskToArriveEarly,Position=ReadEnum<PatientPosition>(patient.Position,nameof(patient.Position)),Gender=ReadEnum<PatientGender>(patient.Gender,nameof(patient.Gender)) };
		}

		///<summary>In the order of the Chart's list. The signature itself is not there; Edit Procedure reads it.</summary>
		private List<Procedure> MakeProcedures(List<AppointmentEditProcedure> listFacts,JsonObject jsonObject) {
			List<Procedure> listProcedures=AppointmentPeriodTables.ReadRows<Procedure>(jsonObject[nameof(AppointmentEditWindow.Procedures)],_operationId);
			for(int i=0;i<listProcedures.Count;i++) {
				listProcedures[i].Note=listFacts[i].Note;
				listProcedures[i].UserNum=listFacts[i].NoteUserNum??0;
			}
			ProcedureLogic.SortProcedures(listProcedures);
			return listProcedures;
		}

		private static DataTable MakeFields(List<AppointmentEditWindowApptFieldsItem> listFields) {
			DataTable table=new DataTable("ApptFields");
			table.Columns.Add("ApptFieldNum");
			table.Columns.Add("FieldName");
			table.Columns.Add("FieldValue");
			foreach(AppointmentEditWindowApptFieldsItem field in listFields) {
				table.Rows.Add(field.ApptFieldNum?.ToString(CultureInfo.InvariantCulture)??"",field.FieldName,field.FieldValue);
			}
			return table;
		}

		private DataTable MakeComms(List<AppointmentEditComm> listComms) {
			DataTable table=Appointments.MakeCommTable();
			foreach(AppointmentEditComm comm in listComms) {
				DataRow dataRow=table.NewRow();
				dataRow["commDateTime"]=PracticeClock.FromApi(comm.DateTime);
				bool isEmail=comm.EmailMessageNum!=null;
				dataRow["CommlogNum"]=AppointmentCalls.ToText(comm.CommlogNum??0);
				dataRow["CommSource"]=isEmail ? "" : ((int)ReadEnum<CommItemSource>(comm.CommSource,nameof(comm.CommSource))).ToString(CultureInfo.InvariantCulture);
				dataRow["CommType"]=isEmail ? "" : AppointmentCalls.ToText(comm.CommType??0);
				dataRow["EmailMessageNum"]=AppointmentCalls.ToText(comm.EmailMessageNum??0);
				dataRow["EmailMessageHideIn"]="0";//those hidden here are not in the answer
				dataRow[isEmail ? "Subject" : "Note"]=comm.Text;
				table.Rows.Add(dataRow);
			}
			return table;
		}

		private LabCase MakeLabCase(AppointmentEditWindowLabCasesItem labCase) {
			return new LabCase { LabCaseNum=labCase.LabCaseNum,PatNum=Patient.PatNum,LaboratoryNum=labCase.LaboratoryNum??0,ProvNum=labCase.ProvNum??0,Instructions=labCase.Instructions,
				DateTimeSent=PracticeClock.FromApi(labCase.DateTimeSent),DateTimeDue=PracticeClock.FromApi(labCase.DateTimeDue),DateTimeRecd=PracticeClock.FromApi(labCase.DateTimeRecd),
				DateTimeChecked=PracticeClock.FromApi(labCase.DateTimeChecked) };
		}

		///<summary>Whether the two are the same appointment as stored, but for its description, which follows its procedures.</summary>
		public static bool IsSameButProcedures(Appointment appointment1,Appointment appointment2) {
			return ApiRowTables.Get<Appointment>().Fields.Where(x => x.Column.Name!="ProcDescript" && x.Column.Name!="ProcsColored" && x.Column.Name!="DateTStamp")
				.All(x => ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,appointment1),ApiRowValues.FromField(x,appointment2)));
		}

		///<summary>All log entries of a patient, for those that are older than the answer's. It waits for the answers. Throws ApiException.</summary>
		public static List<Commlog> ReadCommlogs(long patNum) {
			Meth.NoCheckMiddleTierRole();
			List<Commlog> listCommlogs=new List<Commlog>();
			for(int page=0;page<PAGES_MAX;page++) {
				JsonObject jsonObject=AppointmentCalls.Send<JsonObject>(new ApiCall(_apiOperationListCommlogs) { IsBackground=true,
					Query=new[] { KeyValuePair.Create("PatNum",AppointmentCalls.ToText(patNum)),KeyValuePair.Create("Offset",AppointmentCalls.ToText(listCommlogs.Count)),
						KeyValuePair.Create("Limit",AppointmentCalls.ToText(ROWS_PER_PAGE)) } }).Value!;
				List<Commlog> listOfPage=ReadCommlogs(jsonObject["Items"]);
				listCommlogs.AddRange(listOfPage);
				if(jsonObject["Next"]==null || listOfPage.Count==0) {
					break;
				}
			}
			return listCommlogs;
		}

		///<summary>With the columns that the window shows.</summary>
		private static List<Commlog> ReadCommlogs(JsonNode? jsonNode) {
			List<ApiCommlog>? listItems;
			try {
				listItems=jsonNode?.Deserialize<List<ApiCommlog>>(ApiJson.Options);
			}
			catch(JsonException) {
				listItems=null;//the reason could quote a value
			}
			if(listItems==null) {
				throw ApiRowValues.MakeInvalidAnswer(_apiOperationListCommlogs.OperationId,"Items");
			}
			return listItems.Select(x => new Commlog { CommlogNum=x.CommlogNum??0,CommDateTime=PracticeClock.FromApi(x.CommDateTime),CommType=x.CommType??0,Note=x.Note??"",
				CommSource=Enum.TryParse(x.CommSource,out CommItemSource commItemSource) ? commItemSource : CommItemSource.User }).ToList();
		}

		///<summary>The table of the answer with the entries older than its own.</summary>
		public static DataTable AddOlderComms(DataTable tableComms,IEnumerable<Commlog> enumerableCommlogs) {
			HashSet<string> hashSetNums=tableComms.Rows.Cast<DataRow>().Select(x => x["CommlogNum"].ToString()!).ToHashSet();
			DataTable table=tableComms.Copy();
			foreach(Commlog commlog in enumerableCommlogs) {
				if(!hashSetNums.Add(AppointmentCalls.ToText(commlog.CommlogNum))) {
					continue;
				}
				DataRow dataRow=table.NewRow();
				dataRow["commDateTime"]=commlog.CommDateTime;
				dataRow["CommlogNum"]=AppointmentCalls.ToText(commlog.CommlogNum);
				dataRow["CommSource"]=((int)commlog.CommSource).ToString(CultureInfo.InvariantCulture);
				dataRow["CommType"]=AppointmentCalls.ToText(commlog.CommType);
				dataRow["EmailMessageNum"]="0";
				dataRow["EmailMessageHideIn"]="0";
				dataRow["Note"]=commlog.Note;
				table.Rows.Add(dataRow);
			}
			return Appointments.SortCommTable(table);
		}
	}
}
