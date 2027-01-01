// READS-SETUP (docs/port-notes/READS-SETUP.md, "The lines of the Audit Trail"): what the program enters in the Audit Trail beside a save, told to the OpenPMS API (logAuditLines), which writes the
// sentence. The windows and modules by one table, from the permission and the text that the program writes today; everything else says its kind itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>The lines of one process (one instance, ApiConnection.AuditLines). Thread-safe.</summary>
	public sealed class AuditTrailLines {
		///<summary>The window of a line by what the program writes when it opens. Some windows have two texts.</summary>
		private static readonly Dictionary<(EnumPermType,string),string> _dictWindows=new Dictionary<(EnumPermType,string),string> {
			{ (EnumPermType.Setup,"Appointment Field Defs"),"AppointmentFieldDefs" },
			{ (EnumPermType.Setup,"Appointment Rules"),"AppointmentRules" },
			{ (EnumPermType.Setup,"Appointment Types"),"AppointmentTypes" },
			{ (EnumPermType.Setup,"Appointment Views"),"AppointmentViews" },
			{ (EnumPermType.Setup,"Auto Codes"),"AutoCodes" },
			{ (EnumPermType.AutoNoteQuickNoteEdit,"Auto Notes Setup"),"AutoNotes" },
			{ (EnumPermType.Setup,"Automation"),"Automation" },
			{ (EnumPermType.Backup,"FormBackup was accessed"),"Backup" },
			{ (EnumPermType.Billing,""),"Billing" },
			{ (EnumPermType.Setup,"Billing/Finance Charges window opened"),"BillingFinanceCharges" },
			{ (EnumPermType.Setup,"Claim Forms"),"ClaimForms" },
			{ (EnumPermType.Setup,"Clearinghouses"),"Clearinghouses" },
			{ (EnumPermType.Setup,"Code Groups"),"CodeGroups" },
			{ (EnumPermType.Setup,"Computers"),"Computers" },
			{ (EnumPermType.Setup,"Confirmation Setup"),"ConfirmationSetup" },
			{ (EnumPermType.Setup,"Counties"),"Counties" },
			{ (EnumPermType.Setup,"Database Maintenance"),"DatabaseMaintenance" },
			{ (EnumPermType.Setup,"Default CC Procedures"),"DefaultCreditCardProcedures" },
			{ (EnumPermType.DefEdit,"Definitions"),"Definitions" },
			{ (EnumPermType.Setup,"Dental School Classes"),"DentalSchoolClasses" },
			{ (EnumPermType.Setup,"Dental School Courses"),"DentalSchoolCourses" },
			{ (EnumPermType.Setup,"Dental Schools"),"DentalSchools" },
			{ (EnumPermType.Setup,"Discount Plans"),"DiscountPlans" },
			{ (EnumPermType.Setup,"Display Fields"),"DisplayFields" },
			{ (EnumPermType.Setup,"EForms"),"EForms" },
			{ (EnumPermType.Setup,"EHR"),"Ehr" },
			{ (EnumPermType.Setup,"Email"),"Email" },
			{ (EnumPermType.Setup,"Employees"),"Employees" },
			{ (EnumPermType.FeeSchedEdit,"Fee Schedule Groups"),"FeeScheduleGroups" },
			{ (EnumPermType.Setup,"Fee Schedule Tools"),"FeeScheduleTools" },
			{ (EnumPermType.Setup,"File Monitor opened."),"FileMonitor" },
			{ (EnumPermType.GraphicalReportSetup,"Accessed graphical reports setup controls."),"GraphicalReportSetup" },
			{ (EnumPermType.Setup,"HIE"),"Hie" },
			{ (EnumPermType.Setup,"HL7"),"Hl7" },
			{ (EnumPermType.Setup,"Imaging"),"Imaging" },
			{ (EnumPermType.Setup,"Imaging Devices"),"ImagingDevices" },
			{ (EnumPermType.Setup,"Insurance Blue Book"),"InsuranceBlueBook" },
			{ (EnumPermType.Setup,"Insurance Categories"),"InsuranceCategories" },
			{ (EnumPermType.Setup,"Insurance Filing Codes"),"InsuranceFilingCodes" },
			{ (EnumPermType.Setup,"Insurance Verification"),"InsuranceVerification" },
			{ (EnumPermType.Setup,"Laboratories"),"Laboratories" },
			{ (EnumPermType.Setup,"Late Charges window"),"LateCharges" },
			{ (EnumPermType.Setup,"Messaging"),"Messaging" },
			{ (EnumPermType.Setup,"Mounts"),"Mounts" },
			{ (EnumPermType.Setup,"Online Scheduling"),"OnlineScheduling" },
			{ (EnumPermType.Setup,"Operatories"),"Operatories" },
			{ (EnumPermType.Setup,"Patient Field Defs"),"PatientFieldDefs" },
			{ (EnumPermType.Setup,"Payer IDs"),"PayerIds" },
			{ (EnumPermType.Setup,"Pay Plan Templates"),"PayPlanTemplates" },
			{ (EnumPermType.Setup,"Practice Info"),"PracticeInfo" },
			{ (EnumPermType.Reports,"Practice Web"),"PracticeWeb" },
			{ (EnumPermType.Setup,"Predeterminations"),"Predeterminations" },
			{ (EnumPermType.PrinterSetup,"Printers"),"Printers" },
			{ (EnumPermType.Setup,"Procedure Buttons"),"ProcedureButtons" },
			{ (EnumPermType.Setup,"Definitions"),"ProcedureCodeCategories" },
			{ (EnumPermType.Setup,"Program Links"),"ProgramLinks" },
			{ (EnumPermType.ProviderEdit,"Provider Setup"),"Providers" },
			{ (EnumPermType.Setup,"Questionnaire"),"Questionnaire" },
			{ (EnumPermType.Setup,"Reactivation"),"Reactivation" },
			{ (EnumPermType.Setup,"Recall"),"Recall" },
			{ (EnumPermType.Setup,"Recall Types"),"RecallTypes" },
			{ (EnumPermType.Setup,"Required Fields"),"RequiredFields" },
			{ (EnumPermType.Setup,"Requirements Needed"),"RequirementsNeeded" },
			{ (EnumPermType.Setup,"Rx"),"Rx" },
			{ (EnumPermType.SecurityAdmin,"Security Window"),"Security" },
			{ (EnumPermType.Setup,"Sheets"),"Sheets" },
			{ (EnumPermType.Setup,"ShowForms"),"SheetOptions" },
			{ (EnumPermType.ShowFeatures,"Show Features"),"ShowFeatures" },
			{ (EnumPermType.Setup,"Sites"),"Sites" },
			{ (EnumPermType.Setup,"StateAbbrs"),"StateAbbreviations" },
			{ (EnumPermType.Setup,"Task"),"Tasks" },
			{ (EnumPermType.Setup,"Time Card Setup"),"TimeCards" },
			{ (EnumPermType.Setup,"Translations"),"Translations" },
			{ (EnumPermType.Setup,"Opened Update Window."),"Update" },
			{ (EnumPermType.Setup,"Update Setup window accessed."),"UpdateSetup" },
			{ (EnumPermType.DefEdit,"Definitions."),"Definitions" },
			{ (EnumPermType.DefEdit,"Defs"),"Definitions" },
			{ (EnumPermType.Setup,"Update Setup window accesssed."),"UpdateSetup" },
			{ (EnumPermType.SecurityAdmin,"Update Setup window accesssed."),"UpdateSetup" },
		};
		private static readonly Dictionary<EnumPermType,string> _dictModules=new Dictionary<EnumPermType,string> {
			{ EnumPermType.AccountModule,"Account" },
			{ EnumPermType.TPModule,"TreatPlan" },
			{ EnumPermType.ChartModule,"Chart" },
		};
		private readonly PrintLogQueue _queue;
		private readonly object _lock=new object();
		///<summary>The patient that each module showed last, in this sign-in.</summary>
		private readonly Dictionary<string,long> _dictPatNumsOfModules=new Dictionary<string,long>();

		public AuditTrailLines(PrintLogQueue queue) {
			_queue=queue;
		}

		///<summary>The lines that wait to be sent, with the one that is on its way.</summary>
		public int CountQueued() {
			return _queue.CountQueued();
		}

		///<summary>Whether the lines go to the OpenPMS API, as what is printed does (PrintLog). They do since version 1.0.</summary>
		public static bool IsOn() {
			return AuditTrails.IsOpeningRecordedByApi() && SecurityCalls.IsOn();
		}

		///<summary>actionSend of the program's own queue.</summary>
		public static void Send(JsonObject body,string idempotencyKey,long generationSignIn) {
			SecurityCalls.SendApart(() => ApiConnection.GetSession(generationSignIn),new ApiCall(ApiOperations.LogAuditLines) { Body=body,IdempotencyKey=idempotencyKey });
		}

		///<summary>The last step of SecurityLogs.MakeLogEntry. True when the API gets the line, or has no need of it. False for a line that this table doesn't know: it is written as before.</summary>
		public bool TryTell(SecurityLog securityLog) {
			if(!IsOn() || securityLog.UserNum!=(Security.CurUser?.UserNum??0) || securityLog.LogSource!=LogSources.None || securityLog.FKey!=0) {
				return false;
			}
			string text=securityLog.LogText??"";
			if(securityLog.PatNum==0 && _dictWindows.TryGetValue((securityLog.PermType,text),out string? window)) {
				Tell(new ApiAuditLine { Kind="WindowOpened",Window=window });
				return true;
			}
			if(securityLog.PatNum==0) {
				return false;
			}
			if(securityLog.PermType==EnumPermType.PatientSelected) {
				Tell(new ApiAuditLine { Kind="PatientSelected",PatNum=securityLog.PatNum });
				return true;
			}
			if(text!="" || !_dictModules.TryGetValue(securityLog.PermType,out string? module)) {
				return false;
			}
			lock(_lock) {
				if(_dictPatNumsOfModules.TryGetValue(module,out long patNumLast) && patNumLast==securityLog.PatNum) {
					return true;//the module was refreshed
				}
				_dictPatNumsOfModules[module]=securityLog.PatNum;
			}
			Tell(new ApiAuditLine { Kind="ModuleOpened",Module=module,PatNum=securityLog.PatNum });
			return true;
		}

		///<summary>A line beside what was done: sent in the background, and again while the API can't store it. Returns at once.</summary>
		public void Tell(ApiAuditLine apiAuditLine) {
			_queue.Enqueue(MakeBody(apiAuditLine));
		}

		///<summary>For what was done and is no save: the API gets the line, or the program writes its own (actionOwn).</summary>
		public static void Enter(ApiAuditLine apiAuditLine,Action actionOwn) {
			if(IsOn()) {
				ApiConnection.AuditLines.Tell(apiAuditLine);
				return;
			}
			actionOwn();
		}

		///<summary>For a line that the OpenPMS API writes with the save or the answer beside it, and for what was canceled, which has no line there: the program writes it (actionOwn) only while the lines
		///are its own.</summary>
		public static void EnterOwn(Action actionOwn) {
			if(!IsOn()) {
				actionOwn();
			}
		}

		///<summary>For data that leave the program: they may only once this has returned. Throws ApiException when the line could not be entered. Nothing while the program writes its own line, which comes
		///afterwards, as before.</summary>
		public static void EnterBefore(ApiAuditLine apiAuditLine) {
			if(IsOn()) {
				Send(MakeBody(apiAuditLine),Guid.NewGuid().ToString("N"),ApiConnection.GetGenerationSignIn());
			}
		}

		///<summary>The card company's number as a line takes it; null for none, and for anything else than letters, digits, dots, lines and dashes.</summary>
		public static string? ToReference(string? number) {
			return number!=null && number.Length>0 && number.Length<=64 && number.All(x => char.IsAsciiLetterOrDigit(x) || x=='.' || x=='_' || x=='-') ? number : null;
		}

		internal static JsonObject MakeBody(ApiAuditLine apiAuditLine) {
			return JsonSerializer.SerializeToNode(new AuditLines { Lines=new List<ApiAuditLine> { apiAuditLine } },ApiJson.Options)!.AsObject();
		}

		///<summary>Before the sign-in's session ends. Never throws.</summary>
		public void EndSignIn(TimeSpan limit) {
			_queue.EndSignIn(limit);
			lock(_lock) {
				_dictPatNumsOfModules.Clear();
			}
		}
	}
}
