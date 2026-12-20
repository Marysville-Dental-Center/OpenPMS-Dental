// The failures of a call to the OpenPMS API. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3 and 3.11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A call to the OpenPMS API that failed. Message is for the user: the problem's title (RFC 9457 problem details, which never carry patient
	///data) or a sentence of the program's own. Status is the HTTP status (0 when no answer came), Code the problem's stable code, RequestId its
	///instance (the request's ID, for the API's log and support). Nothing in it is a token or a request body.</summary>
	public class ApiException:Exception {
		public string OperationId { get; }
		public int Status { get; }
		public string Code { get; }
		public string RequestId { get; }
		///<summary>Seconds the server asked to wait (Retry-After), or null.</summary>
		public int? RetryAfterSeconds { get; }
		///<summary>The problem's field errors (API-2, 3.7.1): at most ApiFieldError.MaxCount, cleaned; shown with their messages, logged by field and code only (ToLogLine).</summary>
		public IReadOnlyList<ApiFieldError> FieldErrors { get; internal set; }=Array.Empty<ApiFieldError>();
		///<summary>API-SESSION-END (docs/specs/openpms-api-mode.md, 3.14): how the session ended, as a refused refreshAuthSession says it with code
		///session_ended (AuthRefreshRefused.EndedReason: Idle, Expired, SignedOut, Revoked, RefreshReused, ClientRevoked), kept only when short and
		///of safe characters (ApiTransport.GetEndedReason); "" when the answer gave none.</summary>
		public string EndedReason { get; internal set; }="";
		///<summary>CLAIMS-MOVE (docs/specs/claims-move-program.md, section 3): the problem's question of a 409 question (a prompt of the program the
		///API asks back; the caller shows it and sends the request again with the answer), bounded (ApiTransport.GetQuestion); null when none.</summary>
		public ApiQuestion? Question { get; internal set; }
		///<summary>CLAIMS-MOVE-4: the problem's detail, kept only for the codes whose detail the specification says is the program's words for staff
		///(ApiTransport.CodesWithUserDetail: claim_not_made), cleaned and bounded; for the message shown, never logged. "" otherwise.</summary>
		public string UserDetail { get; internal set; }="";
		///<summary>NAMES (record-names.md, section 8): the records the problem's texts name by number (Problem.references), checked; shown by their
		///names where the refusal is shown to staff (ClaimsAreaRouted.GetUserText), never logged with names.</summary>
		public IReadOnlyList<RecordReference> References { get; internal set; }=Array.Empty<RecordReference>();

		public ApiException(string operationId,int status,string code,string requestId,string message,int? retryAfterSeconds=null,Exception? inner=null)
			:base(message,inner)
		{
			OperationId=operationId;
			Status=status;
			Code=code;
			RequestId=requestId;
			RetryAfterSeconds=retryAfterSeconds;
		}

		///<summary>The most field errors ToLogLine names; the rest are counted.</summary>
		public const int LogFieldErrorsMax=10;

		///<summary>The line for the log: operation, status, code and request ID, then the field errors by field and code ("fields=Claim.ClinicNum:invalid_key");
		///never a token, a body, a detail, a field error's message or a path.</summary>
		public string ToLogLine() {
			return OperationId+": status="+Status+" code="+(Code==""?"-":Code)+(EndedReason==""?"":" reason="+EndedReason)
				+" request="+(RequestId==""?"-":RequestId)+GetFieldErrorsLogText()+" ("+GetType().Name+")";
		}

		///<summary>" fields=Field:code,..." (at most LogFieldErrorsMax, then "+n more"), "" when the problem had none. A field name is already of
		///A-Za-z0-9_.[] and a code of a-z0-9_ (ApiTransport.GetFieldErrors), so neither can carry patient data; "-" for a field error without a code.</summary>
		private string GetFieldErrorsLogText() {
			if(FieldErrors.Count==0) {
				return "";
			}
			List<string> listParts=new List<string>();
			for(int i=0;i<FieldErrors.Count && i<LogFieldErrorsMax;i++) {
				listParts.Add(FieldErrors[i].Field+":"+(FieldErrors[i].Code==""?"-":FieldErrors[i].Code));
			}
			int countMore=FieldErrors.Count-listParts.Count;
			return " fields="+string.Join(",",listParts)+(countMore>0 ? " +"+countMore.ToString(System.Globalization.CultureInfo.InvariantCulture)+" more" : "");
		}
	}

	///<summary>CLAIMS-MOVE: a question the API asks back (Problem.question): its code, the program's words, and the choices, each a label for staff and
	///the value sent back in Answers under the code. Immutable.</summary>
	public sealed class ApiQuestion {
		public const int ChoicesMax=10;
		///<summary>The most claims a question may name (question.claimNums).</summary>
		public const int ClaimNumsMax=500;
		public string Code { get; }
		public string Text { get; }
		public IReadOnlyList<(string label,string value)> Choices { get; }
		///<summary>G15 (OpenPMS-Dental-API 158811d): the claims the question is about (the next insurance's claims a Print answer leaves for the
		///client to print); empty when it names none.</summary>
		public IReadOnlyList<long> ClaimNums { get; }

		public ApiQuestion(string code,string text,IReadOnlyList<(string label,string value)> choices,IReadOnlyList<long>? claimNums=null) {
			Code=code;
			Text=text;
			Choices=choices;
			ClaimNums=claimNums??Array.Empty<long>();
		}
	}

	///<summary>One field error of a problem (Problem.errors): the field as the API names it ("Settings.Steps[1].TemplateNum"), its message, and its
	///code ("invalid_key"; "" when the API's code was missing or not of a-z0-9_).</summary>
	public sealed class ApiFieldError {
		public const int MaxCount=50;
		public string Field { get; }
		public string Message { get; }
		public string Code { get; }

		public ApiFieldError(string field,string message,string code="") {
			Field=field;
			Message=message;
			Code=code;
		}
	}

	///<summary>The API could not be reached: not answering, the connection broke, the answer timed out, or the TLS handshake failed (the server's
	///certificate refused, with the reason). A routed area is unavailable until the API is back; nothing falls back to the database (3.3).</summary>
	public class ApiUnavailableException:ApiException {
		public ApiUnavailableException(string operationId,string message,Exception? inner=null)
			:base(operationId,0,"","",message,null,inner)
		{
		}
	}

	///<summary>The API's setup on this computer is incomplete: no client certificate set or found, its private key missing, the office CA file
	///missing or unreadable, or no address. Nothing was sent.</summary>
	public class ApiConfigurationException:ApiException {
		public ApiConfigurationException(string message,Exception? inner=null)
			:base("",0,"","",message,null,inner)
		{
		}
	}

	///<summary>412: the object changed since it was read (its ETag no longer matches If-Match). The user is told to reopen it (owner, 2026-11-29: "Refuse
	///with a message").</summary>
	public class ApiPreconditionFailedException:ApiException {
		public ApiPreconditionFailedException(string operationId,string code,string requestId)
			:base(operationId,412,code,requestId,GetUserMessage("item"))
		{
		}

		///<summary>CRM-1: the same refusal worded for what changed ("contact", "note").</summary>
		public ApiPreconditionFailedException(string operationId,string code,string requestId,string what)
			:base(operationId,412,code,requestId,GetUserMessage(what))
		{
		}

		private ApiPreconditionFailedException(string operationId,string code,string requestId,string message,int status)
			:base(operationId,status,code,requestId,message)
		{
		}

		///<summary>API-SET-1: the same refusal with its own message (the settings windows say to reload them).</summary>
		public static ApiPreconditionFailedException WithMessage(string operationId,string code,string requestId,string message) {
			return new ApiPreconditionFailedException(operationId,code,requestId,message,412);
		}

		///<summary>"This appointment was changed on another computer. Close it and open it again to see the change." for what = "appointment".</summary>
		public static string GetUserMessage(string what) {
			return "This "+what+" was changed on another computer. Close it and open it again to see the change.";
		}
	}

	///<summary>403: the signed-in user may not do this (the API checks the program's own permissions on every request).</summary>
	public class ApiForbiddenException:ApiException {
		public ApiForbiddenException(string operationId,string code,string requestId,string message)
			:base(operationId,403,code,requestId,message)
		{
		}
	}
}
