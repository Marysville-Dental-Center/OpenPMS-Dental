// MA-ROUTE-APPT (docs/specs/api-appointments.md, section 6): the rows of the appointments area, described as tools/api-client/rows.txt describes the plain tables
// (docs/specs/api-rows.md, section 2). They are to move there: made by the same generator from the pinned specification, 682c7be. Appointment types, laboratories
// and appointment views are in the generated list already.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentTables {
		private static readonly ApiRowEnum _enumApptPriority=new ApiRowEnum("ApptPriority",("Normal",0),("ASAP",1));
		private static readonly ApiRowEnum _enumApptStatus=new ApiRowEnum("ApptStatus",("None",0),("Scheduled",1),("Complete",2),("UnschedList",3),("ASAP",4),("Broken",5),("Planned",6),("PtNote",7),("PtNoteCompleted",8));
		private static readonly ApiRowEnum _enumSchedStatus=new ApiRowEnum("SchedStatus",("Open",0),("Override",1),("Holiday",2));
		private static readonly ApiRowEnum _enumScheduleType=new ApiRowEnum("ScheduleType",("Practice",0),("Provider",1),("Blockout",2),("Employee",3),("WebSchedASAP",4));

		///<summary>An appointment. Never saved as a plain row: its description turns what a save changes into the request, and an answer into the row.</summary>
		public static ApiRowTable Appointment { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Appointment),"appointment","/appointments","AptNum",new[] {
			new ApiRowColumn("AptNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("AptStatus",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumApptStatus),
			new ApiRowColumn("Pattern",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Confirmed",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("TimeLocked",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Op",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProvHyg",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("AptDateTime",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("NextAptNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("UnschedStatus",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsNewPatient",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ProcDescript",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("Assistant",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("IsHygiene",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateTimeArrived",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeSeated",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeDismissed",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("InsPlan1",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("InsPlan2",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("DateTimeAskedToArrive",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProcsColored",ApiRowKind.Text,ApiRowUse.None),
			new ApiRowColumn("ColorOverride",ApiRowKind.Colour,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("AppointmentTypeNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("SecUserNumEntry",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("SecDateTEntry",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("Priority",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumApptPriority),
			new ApiRowColumn("ProvBarText",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("PatternSecondary",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ItemOrderPlanned",ApiRowKind.Whole,ApiRowUse.None),
			new ApiRowColumn("IsMirrored",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getAppointment","GET","/appointments/{AptNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			notServed:new Dictionary<string,string> { ["SecurityHash"]="a checksum of the program's, which nothing reads" });

		///<summary>A block of the schedule. Never saved as a plain row (hours by the day, blockouts whole): its description turns an answer into the row.</summary>
		public static ApiRowTable Schedule { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Schedule),"schedule","/schedules","ScheduleNum",new[] {
			new ApiRowColumn("ScheduleNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("SchedDate",ApiRowKind.Date,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("StartTime",ApiRowKind.Time,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("StopTime",ApiRowKind.Time,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("SchedType",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumScheduleType),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("BlockoutType",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Status",ApiRowKind.Enum,ApiRowUse.Create|ApiRowUse.Update,apiRowEnum:_enumSchedStatus),
			new ApiRowColumn("EmployeeNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
		},
			get:new ApiOperation("getSchedule","GET","/schedules/{ScheduleNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule,Schedules",typeRequest:null,typeResponse:typeof(JsonObject)));

		///<summary>The operatories, saved as one list; a row is hidden, never deleted.</summary>
		public static ApiRowTable Operatory { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.Operatory),"operatory","/operatories","OperatoryNum",new[] {
			new ApiRowColumn("OperatoryNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("OpName",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("Abbrev",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsHidden",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ProvDentist",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace,isNullable:true),
			new ApiRowColumn("ProvHygienist",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace,isNullable:true),
			new ApiRowColumn("IsHygiene",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("ClinicNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace,isNullable:true),
			new ApiRowColumn("SetProspective",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("IsWebSched",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace),
			new ApiRowColumn("OperatoryType",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update|ApiRowUse.Replace,isNullable:true),
		},
			get:new ApiOperation("getOperatory","GET","/operatories/{OperatoryNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			getAll:new ApiOperation("getAllOperatorys","GET","/operatories/All","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			replaceAll:new ApiOperation("replaceOperatorys","PUT","/operatories","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:true,permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			placeColumn:"ItemOrder",
			notServed:new Dictionary<string,string> { ["IsNewPatAppt"]="read by nothing since the Web Sched links replaced it" });

		///<summary>A lab case, saved with its products (saveLabCase).</summary>
		public static ApiRowTable LabCase { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.LabCase),"labcase","/labcases","LabCaseNum",new[] {
			new ApiRowColumn("LabCaseNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("LaboratoryNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("AptNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("PlannedAptNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeDue",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeCreated",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeSent",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeRecd",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("DateTimeChecked",ApiRowKind.DateTime,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("ProvNum",ApiRowKind.Key,ApiRowUse.Create|ApiRowUse.Update,isNullable:true),
			new ApiRowColumn("Instructions",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("LabFee",ApiRowKind.Money,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			new ApiRowColumn("InvoiceNum",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getLabCase","GET","/labcases/{LabCaseNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule,ChartModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)));

		///<summary>A product of a lab case, saved with it.</summary>
		public static ApiRowTable LabCaseProduct { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.LabCaseProduct),"labcaseproduct","/labcaseproducts","LabCaseProductNum",new[] {
			new ApiRowColumn("LabCaseProductNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("LabCaseNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("Material",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Shade",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("ToothRange",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("Notes",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getLabCaseProduct","GET","/labcaseproducts/{LabCaseProductNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule,ChartModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject)),
			notServed:new Dictionary<string,string> { ["GlidewellProduct"]="a value of the vendor's list, which is not published: the API leaves it as it is" });

		///<summary>A turnaround time of a laboratory, saved with it (saveLaboratory).</summary>
		public static ApiRowTable LabTurnaround { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.LabTurnaround),"labturnaround","/labturnarounds","LabTurnaroundNum",new[] {
			new ApiRowColumn("LabTurnaroundNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("LaboratoryNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
			new ApiRowColumn("Description",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DaysPublished",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("DaysActual",ApiRowKind.Whole,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getLabTurnaround","GET","/labturnarounds/{LabTurnaroundNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)));

		///<summary>The double booking rules, plain rows.</summary>
		public static ApiRowTable AppointmentRule { get; }=new ApiRowTable(typeof(OpenPmsDentalBusiness.AppointmentRule),"appointmentrule","/appointmentrules","AppointmentRuleNum",new[] {
			new ApiRowColumn("AppointmentRuleNum",ApiRowKind.Key,ApiRowUse.None),
			new ApiRowColumn("RuleDesc",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeStart",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("CodeEnd",ApiRowKind.Text,ApiRowUse.Create|ApiRowUse.Update),
			new ApiRowColumn("IsEnabled",ApiRowKind.YesNo,ApiRowUse.Create|ApiRowUse.Update),
		},
			get:new ApiOperation("getAppointmentRule","GET","/appointmentrules/{AppointmentRuleNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject)),
			create:new ApiOperation("createAppointmentRule","POST","/appointmentrules","1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			update:new ApiOperation("updateAppointmentRule","PUT","/appointmentrules/{AppointmentRuleNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,permission:"Setup",typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject)),
			delete:new ApiOperation("deleteAppointmentRule","DELETE","/appointmentrules/{AppointmentRuleNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:true,permission:"Setup",typeRequest:null,typeResponse:null));
	}
}
