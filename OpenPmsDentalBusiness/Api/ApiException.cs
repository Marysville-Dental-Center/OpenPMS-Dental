// The failures of a call to the OpenPMS API. Package API-0 (docs/specs/openpms-api-mode.md, sections 3.3 and 3.11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A call to the OpenPMS API that failed. Message is for the user: the problem's title (RFC 9457 problem details, which never carry patient
	///data) or a sentence of the program's own. Status is the HTTP status (0 when no answer came), Code the problem's stable code, RequestId its
	///instance (the request's ID, for the API's log and support). Nothing in it is a token or a request body.</summary>
	public class ApiException:Exception {
		///<summary>The API's refusal, or its absence, behind ex: ex itself, or what an exception of the program was made of that says it in the program's words for staff (ApplicationException and its kinds,
		///or Exception itself). Null for anything else: a fault of the program.</summary>
		public static ApiException? FindIn(Exception? ex) {
			while(ex!=null) {
				if(ex is ApiException apiException) {
					return apiException;
				}
				if(!(ex is ApplicationException) && ex.GetType()!=typeof(Exception)) {
					return null;
				}
				ex=ex.InnerException;
			}
			return null;
		}

		public string OperationId { get; }
		public int Status { get; }
		public string Code { get; }
		public string RequestId { get; }
		///<summary>Seconds the server asked to wait (Retry-After), or null.</summary>
		public int? RetryAfterSeconds { get; }
		///<summary>The problem's field errors (API-2, 3.7.1): at most ApiFieldError.MaxCount, cleaned; each with its code.</summary>
		public IReadOnlyList<ApiFieldError> FieldErrors { get; internal set; }=Array.Empty<ApiFieldError>();
		///<summary>API-SESSION-END (docs/specs/openpms-api-mode.md, 3.14): how the session ended, as a refused refreshAuthSession says it with code
		///session_ended (AuthRefreshRefused.EndedReason: Idle, Expired, SignedOut, Revoked, RefreshReused, ClientRevoked), kept only when short and
		///of safe characters (ApiTransport.GetEndedReason); "" when the answer gave none.</summary>
		public string EndedReason { get; internal set; }="";
		///<summary>CLAIMS-MOVE (docs/specs/claims-move-program.md, section 3): the problem's question of a 409 question (a prompt of the program the
		///API asks back; the caller shows it and sends the request again with the answer), bounded (ApiTransport.GetQuestion); null when none.</summary>
		public ApiQuestion? Question { get; internal set; }
		///<summary>MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, 5.2): why a 409 confirm_required asks (Reason: definition_in_use): the program asks in its
		///own words and sends the request again with it in Confirm. "" for every other answer.</summary>
		public string ConfirmReason { get; internal set; }="";
		///<summary>MA-ROUTE-SECURITY: with ConfirmReason acts_for_client, the names of the programs that work as the user who would be hidden; empty otherwise. For the question alone, never
		///logged.</summary>
		public IReadOnlyList<string> Clients { get; internal set; }=Array.Empty<string>();
		///<summary>With ConfirmReason different_company, the name of the QuickBooks Online company that was chosen; "" otherwise. For the question alone, never logged.</summary>
		public string CompanyName { get; internal set; }="";
		///<summary>With ConfirmReason users_type_again, how many users have a password stored that goes with the save; 0 otherwise.</summary>
		public int CountUsers { get; internal set; }
		///<summary>With 409 secret_needed_again, the passwords that the save needs again, as a server's address is changed (SecretsAgain); empty otherwise.</summary>
		public IReadOnlyList<SecretNeeded> SecretsNeeded { get; internal set; }=Array.Empty<SecretNeeded>();
		///<summary>With ConfirmReason sent_before, the accounts that were sent to Transworld before; empty otherwise. For the question alone, never logged.</summary>
		public IReadOnlyList<ProblemAccountsItem> AccountsSentBefore { get; internal set; }=Array.Empty<ProblemAccountsItem>();
		///<summary>savePatientEdit's future_appointments: the scheduled appointments of a patient who died; empty otherwise.</summary>
		public IReadOnlyList<ProblemAppointmentsItem> FutureAppointments { get; internal set; }=Array.Empty<ProblemAppointmentsItem>();
		///<summary>With chart_number_taken, the name of the patient who has the number; "" otherwise. For the message shown, never logged.</summary>
		public string TakenBy { get; internal set; }="";
		///<summary>With on_a_sheet, the image or mount that a sheet shows, by its name; "" when the API doesn't tell it. For the message shown, never logged.</summary>
		public string NameOnASheet { get; internal set; }="";
		///<summary>With patient_merged, the patient whose chart was kept, over every further merge; 0 when the API names nobody. Not from References, which has only what the message shown names.</summary>
		public long PatNumKept { get; internal set; }
		///<summary>That patient's name, null when it is not told. Shown only, never logged or stored.</summary>
		public string? NameOfKept { get; internal set; }
		///<summary>CLAIMS-MOVE-4: the problem's detail, kept only for the codes whose detail the specification says is the program's words for staff
		///(ApiTransport.CodesWithUserDetail: claim_not_made), cleaned and bounded; for the message shown, never logged. "" otherwise.</summary>
		public string UserDetail { get; internal set; }="";
		///<summary>Of a file that is too large (file_too_large): the most the server takes, in megabytes, when it says so; 0 otherwise.</summary>
		public int MaxFileMegabytes { get; internal set; }
		///<summary>createPatientClone (docs/specs/api-patients.md, 7.1): the clone that was made though the call failed after it, 0 for none.</summary>
		public long PatNumClone { get; internal set; }
		///<summary>MA-ROUTE-PROC: the place, from 0, of the entry the refusal is about, when the request had several (createProcedures); -1 when it names none.</summary>
		public int Entry { get; internal set; }=-1;
		public const string CodeAppointmentConflicts="appointment_conflicts";
		///<summary>mergeOperatories: the appointments that would overlap when the operatories are one, the first 200 by number; empty otherwise.</summary>
		public IReadOnlyList<long> AptNums { get; internal set; }=Array.Empty<long>();
		///<summary>saveDeposit's 409: the patient payments that somebody else has put on a deposit, changed or deleted; empty otherwise. For the window, which marks them.</summary>
		public IReadOnlyList<long> PayNums { get; internal set; }=Array.Empty<long>();
		///<summary>As PayNums, the insurance payments.</summary>
		public IReadOnlyList<long> ClaimPaymentNums { get; internal set; }=Array.Empty<long>();
		///<summary>How many would overlap, those that AptNums doesn't name too.</summary>
		public int CountAppointments { get; internal set; }
		///<summary>NAMES (record-names.md, section 8): the records the problem's texts name by number (Problem.references), checked; shown by their
		///names where the refusal is shown to staff (ClaimsAreaRouted.GetUserText), never logged with names.</summary>
		public IReadOnlyList<RecordReference> References { get; internal set; }=Array.Empty<RecordReference>();

		///<summary>MAY-BE-WITH-PAYER: the deliveries a 409 may_be_with_payer is about (Problem.MayBeWithPayer), checked and bounded; empty for any other.</summary>
		public IReadOnlyList<ProblemMayBeWithPayerItem> MayBeWithPayer { get; internal set; }=Array.Empty<ProblemMayBeWithPayerItem>();

		///<summary>MA-ROUTE-LEDGER: the run of the API's workflow that a refusal is about (run_stopped), 0 for none. Not in References: the program has no such record.</summary>
		public long RunNum { get; internal set; }
		///<summary>MA-ROUTE-LEDGER: the card transaction that a refusal is about (card_transaction_open), 0 for none.</summary>
		public long CardTransactionNum { get; internal set; }
		///<summary>MA-ROUTE-LEDGER: with entered_since, what the same user entered after this save had stopped; null for every other answer.</summary>
		public Ledger.EnteredSince? EnteredSince { get; internal set; }
		///<summary>LEGACY-SEND: with a 422 idempotency_mismatch of beginLegacyClaimSend, the send that the key began; with a 409 send_settled of submitClearinghouseBatch, the
		///send whose batch it was. 0 for none (an older API does not say).</summary>
		public long LegacySendNum { get; internal set; }
		///<summary>LEGACY-SEND: an earlier try of the same request went out and got no answer, so the API may have done what it asked, whatever this answer to a later try says.</summary>
		public bool IsEarlierTryLost { get; internal set; }

		///<summary>The API said that it saved (2xx), and its answer cannot be read or used: it must not be done again as if nothing had happened. A message that says "not saved" is wrong then.</summary>
		public bool IsSavedUnread => Status>=200 && Status<300 && Code=="invalid_answer" && IsOfSave;

		public const string CodeRecordBusy="record_busy";
		///<summary>Another save held the record for as long as the API waits: nothing was written, and the same request may be sent again. Not a refusal of what was sent: what is kept to be sent again after a
		///503 is kept after this too. Only a claim batch says nothing of an earlier try with it (OpenPmsApiClearinghouse).</summary>
		public bool IsRecordBusy => Status==409 && Code==CodeRecordBusy;

		///<summary>What staff read for it.</summary>
		public static string GetBusyText() {
			return Lans.g("ApiException","Someone else is saving this right now. Nothing was saved. Please try again.");
		}

		private const string CodeSaveInDoubt="save_in_doubt";
		///<summary>The API can't say whether it saved: it may have. Not a refusal, though it is a 409: nothing is sent again by itself, and no key of an earlier try helps. The message says where to look first
		///(GetInDoubtText).</summary>
		public bool IsSaveInDoubt => Status==409 && Code==CodeSaveInDoubt;

		///<summary>It was saved, or may have been. Whoever shows the failure doesn't say that it was not saved.</summary>
		public bool IsMaybeSaved => IsSavedUnread || IsSaveInDoubt;

		///<summary>Whether the API may have done what it was asked: as IsMaybeSaved, and when no answer came to this or an earlier try, or the server failed. False for a refusal, and when nothing went out.</summary>
		public bool IsMaybeDone => IsMaybeSaved || IsEarlierTryLost || Status>=500 || (this is ApiUnavailableException apiUnavailableException && apiUnavailableException.MayHaveReachedApi);

		///<summary>The operation writes. False for a question, whose failure left nothing behind.</summary>
		public bool IsOfSave => _hashSetSaves.Contains(OperationId);

		///<summary>The message for the user, after textNotSaved ("The note was not saved:") when that is so.</summary>
		public string GetMessageAfter(string textNotSaved,string textBetween="\r\n") {
			return IsMaybeSaved ? Message : textNotSaved+textBetween+Message;
		}

		///<summary>For a window with words of its own for an API that does not answer: those, but the plain reason when the user is locked.</summary>
		public string GetNoAnswerText(string textNotAnswering) {
			return ApiUserLockedException.Find(this)!=null ? Message : textNotAnswering;
		}

		///<summary>What staff read when no answer came, or only one that says that there is none now (502, 503, 504).</summary>
		public static string GetNotAvailableText() {
			return Lans.g("ApiException","The OpenPMS API is not available right now. Please try again in a minute.");
		}

		///<summary>What a screen says in place of what it could not read, before the line that it keeps trying, or of the button that does. So without "Please try again".</summary>
		public static string GetNoticeText(Exception? exception) {
			if(!(exception is ApiException apiException)) {
				return Lans.g("ApiException","The answer of the OpenPMS API cannot be used.");
			}
			return apiException.Message==GetNotAvailableText() ? Lans.g("ApiException","The OpenPMS API is not available right now.") : apiException.Message;
		}

		///<summary>What staff read for a status that comes without words of the API's own.</summary>
		public static string GetStatusText(string operationId,int status,string requestId) {
			if(status==502 || status==503 || status==504) {
				return GetNotAvailableText();
			}
			if(status>=500) {
				return Lans.g("ApiException","The OpenPMS API had an error. Please try again; if it stays, tell your administrator:")+"\r\n"+operationId+", "+status+(requestId=="" ? "" : ", "+requestId);
			}
			return "The OpenPMS API answered "+operationId+" with status "+status+".";
		}

		///<summary>What staff read for save_in_doubt: what may have been done, and where to look before it is done again.</summary>
		public static string GetInDoubtText(string operationId) {
			switch(operationId) {
				case "sendEmailMessage":
					return Lans.g("ApiException","The e-mail may have been sent. Look at the patient's sent e-mails before you send it again.");
				case "sendCommText":
					return Lans.g("ApiException","The text message may have been sent. Look at the patient's text messages before you send it again.");
				case "sendTransworldPlacements":
					return Lans.g("ApiException","The account may have been placed with Transworld. Look at the account's collection entries before you send it again.");
				case "sendClaims":
				case "resendClaim":
				case "submitClearinghouseBatch":
					return Lans.g("ApiException","The claim may have been sent. Look at its history before you send it again.");
				case "sendStatements":
				case "createBillingStatements":
					return Lans.g("ApiException","The statements may have been made or sent. Look at the list in Billing before you do it again.");
				case "startFeeToolRun":
					return Lans.g("ApiException","The change of the fees may have been started. Look at the fee schedule before you start it again.");
				case "runWorkflowJob":
					return Lans.g("ApiException","The run may have been started. Look at the list of runs in Workflow before you start it again.");
			}
			if((operationId.StartsWith("run",StringComparison.Ordinal) && operationId.EndsWith("Charges",StringComparison.Ordinal)) || operationId=="runAging") {
				return Lans.g("ApiException","The run may have been started. Look at the list of its runs before you start it again.");
			}
			return Lans.g("ApiException","It may have been saved. Look before you save again.");
		}

		///<summary>The operations that write, by their IDs.</summary>
		private static readonly HashSet<string> _hashSetSaves=new HashSet<string>(ApiOperations.All.Concat(Rows.ApiRowTables.All
			.SelectMany(x => new[] { x.Get,x.Create,x.Update,x.Delete,x.GetAll,x.ReplaceAll }).Where(x => x!=null).Select(x => x!))
			.Where(x => x.IsSave).Select(x => x.OperationId),StringComparer.Ordinal);

		///<summary>For an answer that cannot be read or used (invalid_answer): what (a sentence), and for a save that it was done.</summary>
		public static ApiException MakeUnread(string operationId,int status,string what,Exception? inner=null) {
			ApiException apiException=new ApiException(operationId,status,"invalid_answer","",what,null,inner);
			return !apiException.IsSavedUnread ? apiException : new ApiException(operationId,status,"invalid_answer","",
				Lans.g("ApiException","It was saved, but the program cannot use the OpenPMS API's answer. Look at what was saved before you do it again.")+"\r\n"+what,null,inner);
		}

		public ApiException(string operationId,int status,string code,string requestId,string message,int? retryAfterSeconds=null,Exception? inner=null)
			:base(message,inner)
		{
			OperationId=operationId;
			Status=status;
			Code=code;
			RequestId=requestId;
			RetryAfterSeconds=retryAfterSeconds;
		}

		///<summary>The line for the log: operation, status, code and request ID, and the names of the fields refused (FB-4h, the first ten; never
		///their messages, which could quote a value), each with the API's code when it gave one ("Claim.ClinicNum:invalid_key"; a code is of a-z0-9_,
		///ApiTransport.GetFieldErrors); never a token, a body, a detail or a path.</summary>
		public string ToLogLine() {
			return OperationId+": status="+Status+" code="+(Code==""?"-":Code)+(EndedReason==""?"":" reason="+EndedReason)
				+" request="+(RequestId==""?"-":RequestId)
				+(FieldErrors.Count==0 ? "" : " fields="+string.Join(",",FieldErrors.Take(10).Select(x => x.Code=="" ? x.Field : x.Field+":"+x.Code))+(FieldErrors.Count>10 ? ",..." : ""))
				+" ("+GetType().Name+")";
		}
	}

	///<summary>CLAIMS-MOVE: a question the API asks back (Problem.question): its code, the program's words, and the choices, each a label for staff and
	///the value sent back in Answers under the code. Immutable.</summary>
	public sealed class ApiQuestion {
		public const int ChoicesMax=10;
		///<summary>RX-ALLERGIES: the drug of a prescription is one that the patient is allergic to. Its text names the drug and the allergies.</summary>
		public const string CodeRxAllergy="rx_allergy";
		///<summary>The most claims a question may name (question.claimNums).</summary>
		public const int ClaimNumsMax=500;
		public string Code { get; }
		public string Text { get; }
		public IReadOnlyList<(string label,string value)> Choices { get; }
		///<summary>G15 (OpenPMS-Dental-API 158811d): the claims the question is about (the next insurance's claims a Print answer leaves for the
		///client to print); empty when it names none.</summary>
		public IReadOnlyList<long> ClaimNums { get; }
		///<summary>MA-ROUTE-PROC (docs/specs/api-procedures.md, 5.1): what a question about procedures names beside its text, 0 or -1 for none: the code an auto
		///code suggests (auto_code), the place of the entry it is about (from 0), the newer note (note_merge).</summary>
		public long CodeNum { get; internal set; }
		public int Entry { get; internal set; }=-1;
		public long ProcNoteNum { get; internal set; }
		///<summary>MA-ROUTE-LEDGER: the question of entered_since, which the program makes itself: what was entered since, and what the window saves. Null for a question of the API's own.</summary>
		public Ledger.EnteredSince? EnteredSince { get; internal set; }
		public object? Saved { get; internal set; }
		///<summary>NAMES: the records that Text names by number, for ClaimsAreaRouted.GetQuestionText. Their names are answer data: shown only, never logged.</summary>
		public IReadOnlyList<RecordReference> References { get; internal set; }=Array.Empty<RecordReference>();
		///<summary>era_supplemental: the API knows what is on the claim already (question.payment), and its text says it.</summary>
		public bool HasPayment { get; internal set; }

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
		///<summary>LEGACY-SEND: the request, or an earlier try of it, went out before the connection failed, so the API may have done what it asked. False
		///when no try ever reached the API.</summary>
		public bool MayHaveReachedApi { get; internal set; }
		///<summary>The call's own time limit ended it before an answer began.</summary>
		public bool IsTimeUp { get; internal set; }

		public ApiUnavailableException(string operationId,string message,Exception? inner=null)
			:base(operationId,0,"","",message,null,inner)
		{
		}
	}

	///<summary>No new session for the user who is signed in, because the user is locked for a few minutes (423 locked_out: somebody typed wrong passwords for them). To a window it is a call that got
	///no answer: nothing was done, what is typed stays, try again. Message says until about when.</summary>
	public sealed class ApiUserLockedException:ApiUnavailableException {
		public const string CODE_LOCKED_OUT="locked_out";

		///<summary>Message's place at the start of the program and right after a log on, where nothing is open yet and somebody else can log on instead.</summary>
		public string MessageAtStart { get; }

		///<summary>dateTimeUntil: on this computer's clock.</summary>
		public ApiUserLockedException(DateTimeOffset dateTimeUntil,Exception? inner=null)
			:base(ApiOperations.CreateAuthSession.OperationId,GetText(dateTimeUntil,
				", because a wrong password was entered for it several times, perhaps on another computer. You are still signed in. Keep your window open and try again then."),inner)
		{
			MessageAtStart=GetText(dateTimeUntil,
				", because a wrong password was entered for it several times, perhaps on another computer: click Retry then, or let somebody else log on.");
		}

		private static string GetText(DateTimeOffset dateTimeUntil,string textAfterTime) {
			DateTime dateTimeShown=dateTimeUntil.DateTime.AddMinutes(1).AddTicks(-1);//"until 10:45" for 10:44:20 too
			return Lans.g("ApiException","Your user is locked until about")+" "+dateTimeShown.ToShortTimeString()+Lans.g("ApiException",textAfterTime);
		}

		///<summary>The exception itself, or the one for which an area cannot be used (ApiAreaUnavailableException); null when it is something else.</summary>
		public static ApiUserLockedException? Find(Exception? ex) {
			return ex as ApiUserLockedException??(ex as ApiAreaUnavailableException)?.InnerException as ApiUserLockedException;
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
		///<summary>Of an operation on several procedures: those that changed (the problem's ProcNums, bounded); empty for any other. Never shown as numbers.</summary>
		public IReadOnlyList<long> ProcNums { get; internal set; }=Array.Empty<long>();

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

	///<summary>MA-ROUTE-IMAGES: 404 for an image or a mount that a window shows: somebody deleted it since. Thrown only where that is what is gone, not for a 404 of another
	///record. Message says it in the program's words.</summary>
	public sealed class ApiDeletedElsewhereException:ApiException {
		///<summary>what: "image", "mount".</summary>
		public ApiDeletedElsewhereException(ApiException apiException,string what)
			:base(apiException.OperationId,404,apiException.Code,apiException.RequestId,"This "+what+" was deleted on another computer.",null,apiException)
		{
		}
	}

	///<summary>API-ROWS (docs/specs/api-rows.md, section 3): 409 in_use: the row is not deleted (or the list not saved without it), because other
	///records use it. The business class makes the program's own message from UsedBy and Count; Message is the API's sentence, without a name.
	///</summary>
	public class ApiInUseException:ApiException {
		public const string CODE_IN_USE="in_use";
		///<summary>The first records that use it, as many as the program lists.</summary>
		public IReadOnlyList<ApiInUseReference> UsedBy { get; }
		///<summary>How many there are in all.</summary>
		public long Count { get; }
		///<summary>Every kind of record that uses it, with how many, when the operation says so (deleteSheetDef: Problem.UsedBy); empty otherwise. A kind may be one this program
		///does not know.</summary>
		public IReadOnlyList<(string kind,int count)> UsedByKinds { get; internal set; }=Array.Empty<(string,int)>();

		public ApiInUseException(string operationId,string requestId,string message,IReadOnlyList<ApiInUseReference> usedBy,long? count)
			:base(operationId,409,CODE_IN_USE,requestId,message)
		{
			UsedBy=usedBy;
			Count=Math.Max(count??0,usedBy.Count);
		}
	}

	///<summary>A record that uses the row a 409 in_use is about: its kind ("Appointment"), number, and the API's name for it (null when it gave none or
	///withheld it). The name is for the screen only, never logged or stored. Immutable.</summary>
	public sealed class ApiInUseReference {
		public string Kind { get; }
		public long Num { get; }
		public string? Name { get; }

		public ApiInUseReference(string kind,long num,string? name) {
			Kind=kind;
			Num=num;
			Name=name;
		}
	}

	///<summary>403: the signed-in user may not do this (the API checks the program's own permissions on every request).</summary>
	public class ApiForbiddenException:ApiException {
		///<summary>The API named the permissions that would have been enough (Problem.Permissions), and the message has them.</summary>
		public bool IsPermissionNamed { get; internal set; }

		public ApiForbiddenException(string operationId,string code,string requestId,string message)
			:base(operationId,403,code,requestId,message)
		{
		}
	}
}
