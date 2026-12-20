// PAYER-FREQ (docs/specs/payer-history-frequencies.md, sections 1.3 and 2; OpenPMS-Dental-API c292bee and 29015f8): the payer's history and
// frequency limits read before a visit, the program's part in Edit Appointment. Whether the API serves it (feature PayerHistory on
// /workflow/jobs with listWorkflowFrequencyChecks and readWorkflowFrequencyCheck), the appointment's check (listWorkflowFrequencyChecks?AptNum=)
// and its status line, a person's "read again" (readWorkflowFrequencyCheck, 409 payer_history_off, 422 nothing_to_read), whether the button is
// shown and enabled, and the event the API sends when the answer is in (workflow.frequencycheck.updated). No window code: Edit Appointment only
// draws this. The log gets the operation, the appointment's number and the status, never patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>Edit Appointment's Read Payer History button: shown (the API serves it), enabled, and the tooltip saying why not when it is not.</summary>
	public sealed class PayerHistoryButton {
		public bool IsVisible { get; set; }
		public bool IsEnabled { get; set; }
		public string ToolTip { get; set; }="";
	}

	///<summary>The appointment's check as read (null: the API lists none for it) and its status line ("" for none).</summary>
	public sealed class PayerHistoryRead {
		public WorkflowFrequencyCheck? Check { get; set; }
		public string Line { get; set; }="";
	}

	///<summary>A read again asked: done (the check as the API answered it, Waiting), or refused with the words to show.</summary>
	public sealed class PayerHistoryCallResult {
		public bool IsDone { get; set; }
		public WorkflowFrequencyCheck? Check { get; set; }
		public string ErrorText { get; set; }="";
	}

	public sealed class PayerHistoryClient {
		///<summary>The feature that says the API reads the payer's history before a visit (decision 2026-12-19).</summary>
		public const string Feature="PayerHistory";
		public const string ResourcePath="/workflow/jobs";
		///<summary>409 of readWorkflowFrequencyCheck: the feature or Workflow.PayerHistory.Enabled is off.</summary>
		public const string CodePayerHistoryOff="payer_history_off";
		///<summary>422 of readWorkflowFrequencyCheck: the appointment is not scheduled, holds no procedure of Codes, or no plan the check reaches.</summary>
		public const string CodeNothingToRead="nothing_to_read";
		///<summary>The event when an appointment's check changed (asked, read, its lines or amounts); it names the appointment and its patient.</summary>
		public const string EventUpdated="workflow.frequencycheck.updated";
		public const string StateWaiting="Waiting";
		public const string StateRead="Read";
		public const string StateReadEarlier="ReadEarlier";
		public const string StateUnread="Unread";
		public const string StateMissed="Missed";
		public const string TextWaiting="Payer history: waiting for the payer";
		public const string TextUnread="Payer history: not read (the payer could not be read)";
		///<summary>Missed: the visit's day passed before an answer was read. The design's table has no line for it (a gap reported to the lead).</summary>
		public const string TextMissed="Payer history: not read before the visit";
		public const string TextButton="Read Payer History";
		public const string TipPermission="Reading the payer's history needs the Insurance Verification permission.";
		public const string TipNotSaved="Save the appointment first: the payer's history is read for a saved appointment.";
		public const string TipNotScheduled="The payer's history is read only for a scheduled appointment.";
		public const string TipAsk="Ask the payer now for this patient's history and frequency limits; the estimates are recomputed when the answer is in.";

		///<summary>The operations the button and its line need: with the feature, the API lists both.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] { ApiOperations.ListWorkflowFrequencyChecks.OperationId,
			ApiOperations.ReadWorkflowFrequencyCheck.OperationId });

		///<summary>Tests and the gallery only: decides IsServedKept instead of the capabilities.</summary>
		public static Func<bool>? FuncIsServedOverride { get; set; }

		private readonly Func<ApiSession> _funcSession;
		private readonly Action<string> _actionLog;

		///<summary>funcSession: ApiConnection.GetSession in the program. actionLog: ApiLog.Write unless a test gives its own.</summary>
		public PayerHistoryClient(Func<ApiSession> funcSession,Action<string>? actionLog=null) {
			_funcSession=funcSession;
			_actionLog=actionLog??ApiLog.Write;
		}

		#region Capabilities
		///<summary>Section 2: the feature PayerHistory on /workflow/jobs and both operations, at a supported version. False for null (the capabilities
		///could not be read): with an older API, Edit Appointment is as before.</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,Feature) && ApiRouting.IsServed(systemCapabilities,OperationIds);
		}

		///<summary>IsServed for this computer: an API address and the capabilities this sign-in's session read. Sends nothing, never throws: for a
		///window's layout.</summary>
		public static bool IsServedKept() {
			if(FuncIsServedOverride!=null) {
				return FuncIsServedOverride();
			}
			if(ApiConnection.GetAddress()==null) {
				return false;
			}
			return IsServed(ApiConnection.GetCapabilities());
		}
		#endregion Capabilities

		#region The button and its line
		///<summary>Section 1.3: hidden unless the API serves it; enabled for a user with InsuranceVerification (the operation's permission) on a saved,
		///scheduled appointment; otherwise disabled with the tooltip saying why (the permission first).</summary>
		public static PayerHistoryButton GetButton(bool isServed,bool hasPermission,bool isSaved,bool isScheduled) {
			PayerHistoryButton payerHistoryButton=new PayerHistoryButton { IsVisible=isServed };
			if(!isServed) {
				return payerHistoryButton;
			}
			if(!hasPermission) {
				payerHistoryButton.ToolTip=TipPermission;
			}
			else if(!isSaved) {
				payerHistoryButton.ToolTip=TipNotSaved;
			}
			else if(!isScheduled) {
				payerHistoryButton.ToolTip=TipNotScheduled;
			}
			else {
				payerHistoryButton.IsEnabled=true;
				payerHistoryButton.ToolTip=TipAsk;
			}
			return payerHistoryButton;
		}

		///<summary>The status line for the check (null: not listed, no line): Read or ReadEarlier "Payer history: read {DateTimeRead, short date and
		///time}; patient owes {PatientOwes, currency}", Waiting, Unread, Missed; a state this build does not know has no line. Times in this computer's
		///time zone, the date, time and amount in culture (a person reads them).</summary>
		public static string GetLine(WorkflowFrequencyCheck? workflowFrequencyCheck,CultureInfo cultureInfo,Func<string,string>? funcTranslate=null) {
			Func<string,string> translate=funcTranslate??(x => x);
			if(workflowFrequencyCheck==null) {
				return "";
			}
			switch(workflowFrequencyCheck.State) {
				case StateRead:
				case StateReadEarlier:
					string owes=Math.Max(0m,workflowFrequencyCheck.PatientOwes).ToString("C",cultureInfo);
					if(workflowFrequencyCheck.DateTimeRead==null) {
						return translate("Payer history: read")+"; "+translate("patient owes")+" "+owes;
					}
					string read=workflowFrequencyCheck.DateTimeRead.Value.ToLocalTime().DateTime.ToString("g",cultureInfo);
					return translate("Payer history: read")+" "+read+"; "+translate("patient owes")+" "+owes;
				case StateWaiting:
					return translate(TextWaiting);
				case StateUnread:
					return translate(TextUnread);
				case StateMissed:
					return translate(TextMissed);
			}
			return "";
		}

		///<summary>Whether an event is the appointment's: its Key (the appointment) or its Resource /workflow/frequencychecks/{AptNum}.</summary>
		public static bool IsEventFor(ApiEvent apiEvent,long aptNum) {
			if(aptNum<=0 || apiEvent.Type!=EventUpdated) {
				return false;
			}
			if(apiEvent.Key==aptNum) {
				return true;
			}
			string resource=(apiEvent.Resource??"").TrimEnd('/');
			string tail="/workflow/frequencychecks/"+aptNum.ToString(CultureInfo.InvariantCulture);
			return resource.EndsWith(tail,StringComparison.Ordinal);
		}

		///<summary>A refusal of the read again in staff words: 409 payer_history_off and 422 nothing_to_read in the API's words (the problem's detail,
		///else its title); any other as every API refusal (its message, with the records it names).</summary>
		public static string GetRefusalText(ApiException apiException) {
			if((apiException.Status==409 && apiException.Code==CodePayerHistoryOff) || (apiException.Status==422 && apiException.Code==CodeNothingToRead)) {
				return apiException.UserDetail!="" ? apiException.UserDetail : apiException.Message;
			}
			return ClaimsAreaRouted.GetUserText(apiException);
		}

		///<summary>A key for one click, so a retry of the same click is answered once: the appointment and the moment.</summary>
		public static string MakeIdempotencyKey(long aptNum,DateTimeOffset dateTimeClick) {
			return "opms-payerhist-a"+aptNum.ToString(CultureInfo.InvariantCulture)+"-"+dateTimeClick.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
		}
		#endregion The button and its line

		#region The calls
		///<summary>listWorkflowFrequencyChecks?AptNum=: the appointment's check, or null when the API lists none for it. Throws ApiException.</summary>
		public WorkflowFrequencyCheck? List(long aptNum) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> {
				new KeyValuePair<string,string>("AptNum",aptNum.ToString(CultureInfo.InvariantCulture)),
			};
			WorkflowFrequencyCheckList? workflowFrequencyCheckList=_funcSession().Send<WorkflowFrequencyCheckList>(
				new ApiCall(ApiOperations.ListWorkflowFrequencyChecks) { Query=listQuery }).Value;
			return workflowFrequencyCheckList?.Items?.FirstOrDefault(x => x!=null && x.AptNum==aptNum);
		}

		///<summary>The line read for the window: the check and its line; null when the read failed (logged with its code only: the window then shows
		///no line). Never throws for the API's failures.</summary>
		public PayerHistoryRead? ReadLine(long aptNum,CultureInfo cultureInfo,Func<string,string>? funcTranslate=null) {
			try {
				WorkflowFrequencyCheck? workflowFrequencyCheck=List(aptNum);
				return new PayerHistoryRead { Check=workflowFrequencyCheck,Line=GetLine(workflowFrequencyCheck,cultureInfo,funcTranslate) };
			}
			catch(ApiException ex) {
				_actionLog("PAYER-FREQ: the payer history of appointment "+aptNum.ToString(CultureInfo.InvariantCulture)+" could not be read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>readWorkflowFrequencyCheck (POST /workflow/frequencychecks/{AptNum}/Read, each plan the check reaches): the check as it is now,
		///Waiting. Throws ApiException (409 payer_history_off, 422 nothing_to_read, 403, 404).</summary>
		public WorkflowFrequencyCheck Read(long aptNum,string idempotencyKey) {
			return _funcSession().Send<WorkflowFrequencyCheck>(new ApiCall(ApiOperations.ReadWorkflowFrequencyCheck) {
				PathValues=new Dictionary<string,long> { { "AptNum",aptNum } },Body=new ReadWorkflowFrequencyCheckRequest(),IdempotencyKey=idempotencyKey }).Value
				?? new WorkflowFrequencyCheck { AptNum=aptNum,State=StateWaiting };
		}

		///<summary>The button's call: done with the check answered, or refused with the words to show (GetRefusalText). Never throws for the API's
		///failures; each outcome is logged with numbers only.</summary>
		public PayerHistoryCallResult ReadAgain(long aptNum,string idempotencyKey) {
			string apt=aptNum.ToString(CultureInfo.InvariantCulture);
			try {
				WorkflowFrequencyCheck workflowFrequencyCheck=Read(aptNum,idempotencyKey);
				_actionLog("PAYER-FREQ: the payer history of appointment "+apt+" was asked for again.");
				return new PayerHistoryCallResult { IsDone=true,Check=workflowFrequencyCheck };
			}
			catch(ApiException ex) {
				_actionLog("PAYER-FREQ: reading the payer history of appointment "+apt+" again was refused: "+ex.ToLogLine());
				return new PayerHistoryCallResult { ErrorText=GetRefusalText(ex) };
			}
		}
		#endregion The calls
	}
}
