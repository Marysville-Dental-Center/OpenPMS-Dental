// SP-RECALL (docs/specs/scheduled-processes-api.md, section 3; the owner, 2026-12-12: "Whole area (Recommended)"): the recalls area through the
// OpenPMS API, which is the one writer of recall, recalltype and recalltrigger and keeps the one recall rule. One method per recall write of the
// program (the call-site table of the service's design, OpenPMS-Dental-API-Service docs/recalls-area.md, section 8), the mapping between the
// API's objects and the program's table classes, and the few rules the program keeps to decide whether to ask at all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbInterval=OpenPmsDentalBusiness.Interval;
using DbRecall=OpenPmsDentalBusiness.Recall;
using DbRecallType=OpenPmsDentalBusiness.RecallType;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The recalls area through the signed-in user's session (ApiConnection). The business methods (Recalls, RecallTypes, RecallTriggers,
	///Patients.UpdateRecalls, Database Maintenance) call these once ApiRouting.IsRouted(ApiArea.Recalls) is true. The API writes the security log
	///entries with the program's texts, so these methods write none. Throws ApiException.</summary>
	public static class ApiRecalls {
		public const string ResourcePath="/recalls";
		///<summary>The feature that says the API does every recall write the program does (specification 5c8de69).</summary>
		public const string FeatureRecallsArea="RecallsArea";
		///<summary>The settings part and key of the automatic Prophy and Perio switch (the forksetting row RecallSwitchProphyPerio, kept by the API).
		///</summary>
		public const string SettingsPart="Recalls";
		public const string KeySwitchProphyPerio="Recalls.SwitchProphyPerio";
		///<summary>The longest From the API takes for applyPatientStatusToRecalls.</summary>
		public const int FromMaxLength=100;

		///<summary>The operations the area's adapters use; the server must list them all (and the feature RecallsArea) for the area to be served.</summary>
		public static string[] OperationIds { get; }=new[] {
			"synchRecalls","synchRecallsScheduled","applyPatientStatusToRecalls","synchAllRecalls","getRecallSynchProgress",
			"getRecall","createRecall","updateRecall","deleteRecall","setRecallStatuses","switchRecallType",
			"getRecallType","createRecallType","updateRecallType","setRecallTypeTriggers","applyRecallTypeInterval","deleteRecallTypeRecalls",
			"repairRecallsWithMissingType","repairRecallTriggersWithBadCode","getSettingValues","updateSettingValues",
		};

		#region Session
		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		private static ApiSession GetSession() {
			return FuncGetSessionOverride!=null ? FuncGetSessionOverride() : ApiConnection.GetSession();
		}

		///<summary>For the reads of the Recall List (RecallListReads).</summary>
		internal static ApiResponse<T> SendRead<T>(ApiCall apiCall) where T:class {
			return Send<T>(apiCall);
		}

		private static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return GetSession().Send<T>(apiCall);
		}

		private static Dictionary<string,long> PathRecall(long recallNum) {
			return new Dictionary<string,long> { { "RecallNum",recallNum } };
		}

		private static Dictionary<string,long> PathType(long recallTypeNum) {
			return new Dictionary<string,long> { { "RecallTypeNum",recallTypeNum } };
		}
		#endregion Session

		#region The recall rule after the program's own writes
		///<summary>synchRecalls: the one recall rule for the patient (it also sets the scheduled dates). Returns the patient's recalls.</summary>
		public static List<DbRecall> Synch(long patNum) {
			RecallList recallList=Send<RecallList>(new ApiCall(ApiOperations.SynchRecalls) { Body=new SynchRecallsRequest { PatNum=patNum } }).Value!;
			return recallList.Items.Where(x => x!=null).Select(ToDb).ToList();
		}

		///<summary>synchRecallsScheduled: the patient's recalls' scheduled dates from their appointments.</summary>
		public static List<DbRecall> SynchScheduled(long patNum) {
			RecallList recallList=Send<RecallList>(new ApiCall(ApiOperations.SynchRecallsScheduled) {
				Body=new SynchRecallsScheduledRequest { PatNum=patNum } }).Value!;
			return recallList.Items.Where(x => x!=null).Select(ToDb).ToList();
		}

		///<summary>applyPatientStatusToRecalls, after the patient's new status was saved (the API reads it): statusBefore is what it was, from where it
		///was changed, in the program's words (the security log's "Recall disabled from the ...").</summary>
		public static void ApplyPatientStatus(long patNum,PatientStatus statusBefore,string from) {
			Send<RecallList>(new ApiCall(ApiOperations.ApplyPatientStatusToRecalls) {
				Body=new ApplyPatientStatusToRecallsRequest { PatNum=patNum,PatStatusBefore=statusBefore.ToString(),From=CleanFrom(from) } });
		}

		///<summary>Whether a status change can change the patient's recalls, as the program's Patients.UpdateRecalls decided: the new status disables
		///them (Archived, Deceased, Inactive, NonPatient, Prospective, and Deleted as the Family module does), or the patient became a patient again.
		///Otherwise nothing is asked.</summary>
		public static bool IsPatientStatusApplied(PatientStatus statusNow,PatientStatus statusBefore) {
			if(IsDisablingStatus(statusNow)) {
				return true;
			}
			return statusNow==PatientStatus.Patient && statusBefore!=PatientStatus.Patient;
		}

		///<summary>What staff read before they give many patients another status (Patient Status Setter). "" when no recall changes.</summary>
		public static string GetNoteBeforeStatus(PatientStatus statusTo,PatientStatus statusBefore) {
			if(!IsPatientStatusApplied(statusTo,statusBefore)) {
				return "";
			}
			return statusTo==PatientStatus.Patient ? "Their recalls are turned on again, but the due dates that they had before do not come back."
				: "Their recalls are turned off and lose their due dates, also those typed by hand. The dates do not come back when the patients become Patient again.";
		}

		public static bool IsDisablingStatus(PatientStatus patientStatus) {
			switch(patientStatus) {
				case PatientStatus.Archived:
				case PatientStatus.Deceased:
				case PatientStatus.Inactive:
				case PatientStatus.NonPatient:
				case PatientStatus.Prospective:
				case PatientStatus.Deleted:
					return true;
				default:
					return false;
			}
		}

		///<summary>From as the API takes it: control characters dropped, at most FromMaxLength characters, never empty.</summary>
		public static string CleanFrom(string? from) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in from??"") {
				if(!char.IsControl(c)) {
					stringBuilder.Append(c);
				}
			}
			string text=stringBuilder.ToString().Trim();
			if(text.Length>FromMaxLength) {
				text=text.Substring(0,FromMaxLength).TrimEnd();
			}
			return text=="" ? "Open PMS" : text;
		}

		///<summary>PERF-FIX (docs/specs/performance-fixes.md, 2.4): one job of ApiConnection.RecallSyncs, on its worker: the sync, in the session of
		///the sign-in it was asked in (never another), a refusal logged as TryAfterWrite logs it.</summary>
		public static void RunQueuedSync(long patNum,RecallSyncKind recallSyncKind,long generationSignIn) {
			string what=recallSyncKind==RecallSyncKind.Synch ? "The recall sync" : "The scheduled dates' sync";
			TryAfterWrite(() => {
				Func<ApiSession> funcGetSession=FuncGetSessionOverride??(() => ApiConnection.GetSession(generationSignIn));
				bool isRouted;
				if(ApiRouting.FuncIsRoutedOverride!=null) {
					isRouted=ApiRouting.FuncIsRoutedOverride(ApiArea.Recalls);
				}
				else {
					isRouted=ApiRouting.IsRouted(ApiArea.Recalls,ApiConnection.GetAddress()!=null,() => {
						funcGetSession();
						return ApiConnection.GetCapabilities();
					},ApiConnection.FailFast,ApiConnection.GetAddressText());
				}
				if(!isRouted) {
					return;
				}
				ApiSession apiSession=funcGetSession();
				if(recallSyncKind==RecallSyncKind.Synch) {
					apiSession.Send<RecallList>(new ApiCall(ApiOperations.SynchRecalls) { Body=new SynchRecallsRequest { PatNum=patNum } });
				}
				else {
					apiSession.Send<RecallList>(new ApiCall(ApiOperations.SynchRecallsScheduled) { Body=new SynchRecallsScheduledRequest { PatNum=patNum } });
				}
			},what,patNum);
		}

		///<summary>Runs a request that follows one of the program's own writes (a procedure, an appointment, insurance history, a patient's status):
		///the program's write is already saved, so a request the API refuses or cannot take is logged (what and the patient's number, never more) and
		///not thrown; the patient's recalls follow at their next change or the API's nightly Recall Sync. Returns whether it was done.</summary>
		public static bool TryAfterWrite(Action action,string what,long patNum) {
			try {
				action();
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("SP-RECALL: "+what+" for patient "+patNum.ToString(CultureInfo.InvariantCulture)+" was not done: "+ex.ToLogLine());
				return false;
			}
		}
		#endregion The recall rule after the program's own writes

		#region Recalls
		///<summary>listRecalls with this area's own answer. The plain readers (Recalls.GetRecall, GetMultRecalls, GetList of several patients) take its rows from ApiRows.</summary>
		private static readonly ApiOperation _apiOperationListRecalls=new ApiOperation("listRecalls","GET","/recalls","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,
			permission:"AppointmentsModule,FamilyModule",typeRequest:null,typeResponse:typeof(RecallList));

		///<summary>As Recalls.GetList of one patient, who has at most one recall of each type: one page.</summary>
		public static List<DbRecall> GetForPat(long patNum) {
			RecallList recallList=SendRead<RecallList>(new ApiCall(_apiOperationListRecalls) { Query=new[] { KeyValuePair.Create("PatNum",patNum.ToString(CultureInfo.InvariantCulture)),
				KeyValuePair.Create("Limit","1000") } }).Value!;
			return recallList.Next==null ? recallList.Items.Select(ToDb).ToList() : throw Rows.ApiRowValues.MakeInvalidAnswer(_apiOperationListRecalls.OperationId,nameof(recallList.Next));
		}

		///<summary>createRecall: the patient's new recall; sets and returns its RecallNum. Saved again in the same window after a lost answer, it is there once, with what was changed since. funcAsk: asked when
		///another window sent the same recall before and got no answer (EnteredAgain), as Payment asks; null: never.</summary>
		public static long Insert(DbRecall recall,Func<ApiQuestion,string?>? funcAsk=null) {
			RecallCreate recallCreate=new RecallCreate {
				PatNum=recall.PatNum,
				RecallTypeNum=recall.RecallTypeNum,
				DateDue=ToDate(recall.DateDue),
				RecallInterval=ToApi<RecallCreateRecallInterval>(recall.RecallInterval),
				RecallStatus=recall.RecallStatus==0 ? (long?)null : recall.RecallStatus,
				Note=recall.Note??"",
				IsDisabled=recall.IsDisabled,
				DisableUntilBalance=(decimal)recall.DisableUntilBalance,
				DisableUntilDate=ToDate(recall.DisableUntilDate),
				Priority=recall.Priority.ToString(),
				TimePatternOverride=recall.TimePatternOverride??"",
			};
			Rows.KeptCreateAsked? keptCreateAsked=funcAsk==null ? null : new Rows.KeptCreateAsked(Lans.g("EnteredAgain","A new recall for this patient"),
				Lans.g("EnteredAgain","If you aren't sure, choose Cancel and look at the patient's recalls."),funcAsk);
			Recall recallApi=Rows.KeptCreates.Send<Recall>(GetSession(),recall,new ApiCall(ApiOperations.CreateRecall) { Body=recallCreate },x => {
				recall.RecallNum=x.RecallNum??0;
				Update(recall);
			},keptCreateAsked,x => Send<Recall>(new ApiCall(ApiOperations.GetRecall) { PathValues=PathRecall(x.RecallNum??0) }).Value!=null).Value!;
			recall.RecallNum=recallApi.RecallNum??0;
			return recall.RecallNum;
		}

		///<summary>updateRecall with the recall as the window has it: every field the program edits, blank dates and no status sent as null. Read
		///first for its ETag.</summary>
		public static void Update(DbRecall recall) {
			ApiResponse<Recall> apiResponseRead=Send<Recall>(new ApiCall(ApiOperations.GetRecall) { PathValues=PathRecall(recall.RecallNum) });
			RecallUpdate recallUpdate=ToUpdate(recall,out List<string> listNullFields);
			try {
				Send<Recall>(new ApiCall(ApiOperations.UpdateRecall) { PathValues=PathRecall(recall.RecallNum),Body=recallUpdate,NullFields=listNullFields,
					IfMatch=apiResponseRead.ETag });
			}
			catch(ApiPreconditionFailedException ex) {
				throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,"recall");
			}
		}

		///<summary>updateRecall with what was changed since recallOld, the window's last reading; whatever else was changed in it since stays (ChangedFields.Save). False when nothing was.</summary>
		public static bool Update(DbRecall recall,DbRecall recallOld) {
			Dictionary<string,long> dictPath=PathRecall(recallOld.RecallNum);
			return Rows.ChangedFields.Save(recall,recallOld,"recall",ApiOperations.UpdateRecall,ToBody,() => {
				ApiResponse<Recall> apiResponse=Send<Recall>(new ApiCall(ApiOperations.GetRecall) { PathValues=dictPath });
				return (ToDb(apiResponse.Value!),apiResponse.ETag);
			},(body,eTag) => ToDb(Send<Recall>(new ApiCall(ApiOperations.UpdateRecall) { PathValues=dictPath,Body=body,IfMatch=eTag }).Value!))!=null;
		}

		private static JsonObject ToBody(DbRecall recall) {
			JsonObject jsonObject=JsonSerializer.SerializeToNode(ToUpdate(recall,out List<string> listNullFields),ApiJson.Options)!.AsObject();
			listNullFields.ForEach(x => jsonObject[x]=null);
			return jsonObject;
		}

		///<summary>The update body of a recall: the fields the program's windows edit, with the names of those sent as null (no date, no status).
		///</summary>
		public static RecallUpdate ToUpdate(DbRecall recall,out List<string> listNullFields) {
			listNullFields=new List<string>();
			RecallUpdate recallUpdate=new RecallUpdate {
				RecallTypeNum=recall.RecallTypeNum,
				DateDue=ToDate(recall.DateDue),
				RecallInterval=ToApi<RecallUpdateRecallInterval>(recall.RecallInterval),
				RecallStatus=recall.RecallStatus==0 ? (long?)null : recall.RecallStatus,
				Note=recall.Note??"",
				IsDisabled=recall.IsDisabled,
				DisableUntilBalance=(decimal)recall.DisableUntilBalance,
				DisableUntilDate=ToDate(recall.DisableUntilDate),
				Priority=recall.Priority.ToString(),
				TimePatternOverride=recall.TimePatternOverride??"",
			};
			if(recallUpdate.DateDue==null) {
				listNullFields.Add("DateDue");
			}
			if(recallUpdate.DisableUntilDate==null) {
				listNullFields.Add("DisableUntilDate");
			}
			if(recallUpdate.RecallStatus==null) {
				listNullFields.Add("RecallStatus");
			}
			return recallUpdate;
		}

		///<summary>deleteRecall, read first for its ETag.</summary>
		public static void Delete(long recallNum) {
			ApiResponse<Recall> apiResponseRead=Send<Recall>(new ApiCall(ApiOperations.GetRecall) { PathValues=PathRecall(recallNum) });
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteRecall) { PathValues=PathRecall(recallNum),IfMatch=apiResponseRead.ETag });
		}

		///<summary>The most recalls that setRecallStatuses takes in one call.</summary>
		private const int RecallNumsMax=1000;

		///<summary>setRecallStatuses (the recall list after sending, and its Set Status): the API combines the e-mailed and texted statuses of each as the
		///program did. 0 is no status. Returns the recalls whose status was not set because they are gone; that of the others is. Throws ApiException.</summary>
		public static List<long> SetStatuses(IEnumerable<long> enumerableRecallNums,long recallStatus) {
			List<long> listRecallNumsGone=new List<long>();
			foreach(long[] arrayRecallNums in enumerableRecallNums.Distinct().Chunk(RecallNumsMax)) {
				RecallStatusResult recallStatusResult=Send<RecallStatusResult>(new ApiCall(ApiOperations.SetRecallStatuses) {
					Body=new SetRecallStatusesRequest { RecallNums=arrayRecallNums.ToList(),RecallStatus=recallStatus==0 ? (long?)null : recallStatus },
					NullFields=recallStatus==0 ? new[] { "RecallStatus" } : null }).Value!;
				listRecallNumsGone.AddRange(recallStatusResult.NotSet.Select(x => x.RecallNum));
			}
			if(listRecallNumsGone.Count>0) {
				ApiLog.Write("SP-RECALL: no status was set for the recalls that are gone: "+string.Join(", ",listRecallNumsGone.Select(x => x.ToString(CultureInfo.InvariantCulture))));
			}
			return listRecallNumsGone;
		}

		///<summary>switchRecallType (Recalls for Patient's Set Perio and Set Prophy): the recall to the other special type, then the patient's sync.
		///</summary>
		public static DbRecall SwitchType(long recallNum,long recallTypeNumTarget) {
			Recall recall=Send<Recall>(new ApiCall(ApiOperations.SwitchRecallType) { PathValues=PathRecall(recallNum),
				Body=new SwitchRecallTypeRequest { RecallTypeNum=recallTypeNumTarget } }).Value!;
			return ToDb(recall);
		}
		#endregion Recalls

		#region Recall Sync for all patients
		///<summary>synchAllRecalls: starts a run of the practice's RecallSync job (409 run_in_progress or job_disabled as the API refuses).</summary>
		public static RecallSynchProgress SynchAll() {
			return Send<RecallSynchProgress>(new ApiCall(ApiOperations.SynchAllRecalls)).Value!;
		}

		///<summary>getRecallSynchProgress: the latest run of the job.</summary>
		public static RecallSynchProgress GetSynchProgress() {
			return Send<RecallSynchProgress>(new ApiCall(ApiOperations.GetRecallSynchProgress)).Value!;
		}
		#endregion Recall Sync for all patients

		#region Recall types and triggers
		///<summary>createRecallType; sets and returns its RecallTypeNum.</summary>
		public static long InsertType(DbRecallType recallType) {
			RecallTypeCreate recallTypeCreate=new RecallTypeCreate {
				Description=recallType.Description??"",
				DefaultInterval=ToApi<RecallTypeCreateDefaultInterval>(recallType.DefaultInterval),
				TimePattern=recallType.TimePattern??"",
				Procedures=recallType.Procedures??"",
				AppendToSpecial=recallType.AppendToSpecial,
			};
			RecallType recallTypeApi=Rows.KeptCreates.Send<RecallType>(GetSession(),recallType,new ApiCall(ApiOperations.CreateRecallType) { Body=recallTypeCreate }).Value!;
			recallType.RecallTypeNum=recallTypeApi.RecallTypeNum??0;
			return recallType.RecallTypeNum;
		}

		///<summary>updateRecallType: what was changed since recallTypeOld, the window's last reading (ChangedFields.Save). False when nothing was.</summary>
		public static bool UpdateType(DbRecallType recallType,DbRecallType recallTypeOld) {
			Dictionary<string,long> dictPath=PathType(recallType.RecallTypeNum);
			return Rows.ChangedFields.Save(recallType,recallTypeOld,"recall type",ApiOperations.UpdateRecallType,x => new JsonObject {
				[nameof(RecallTypeUpdate.Description)]=x.Description??"",
				[nameof(RecallTypeUpdate.DefaultInterval)]=new JsonObject { ["Years"]=x.DefaultInterval.Years,["Months"]=x.DefaultInterval.Months,["Weeks"]=x.DefaultInterval.Weeks,["Days"]=x.DefaultInterval.Days },
				[nameof(RecallTypeUpdate.TimePattern)]=x.TimePattern??"",
				[nameof(RecallTypeUpdate.Procedures)]=x.Procedures??"",
				[nameof(RecallTypeUpdate.AppendToSpecial)]=x.AppendToSpecial,
			},() => {
				ApiResponse<RecallType> apiResponse=Send<RecallType>(new ApiCall(ApiOperations.GetRecallType) { PathValues=dictPath });
				return (ToDb(apiResponse.Value!),apiResponse.ETag);
			},(body,eTag) => ToDb(Send<RecallType>(new ApiCall(ApiOperations.UpdateRecallType) { PathValues=dictPath,Body=body,IfMatch=eTag }).Value!))!=null;
		}

		private static DbRecallType ToDb(RecallType recallType) {
			return new DbRecallType { RecallTypeNum=recallType.RecallTypeNum??0,Description=recallType.Description??"",TimePattern=recallType.TimePattern??"",Procedures=recallType.Procedures??"",
				AppendToSpecial=recallType.AppendToSpecial??false,DefaultInterval=FromApi(recallType.DefaultInterval?.Years,recallType.DefaultInterval?.Months,recallType.DefaultInterval?.Weeks,
				recallType.DefaultInterval?.Days) };
		}

		///<summary>setRecallTypeTriggers: the type's triggers become exactly these procedure codes (each once).</summary>
		public static void SetTriggers(long recallTypeNum,IEnumerable<long> enumerableCodeNums) {
			SendTriggers(recallTypeNum,ToTriggers(enumerableCodeNums));
		}

		///<summary>The same for a window that showed enumerableCodeNumsShown: what was added and taken out there comes to what is stored now (funcReadStored).</summary>
		public static void SetTriggers(long recallTypeNum,IEnumerable<long> enumerableCodeNums,IEnumerable<long> enumerableCodeNumsShown,Func<IEnumerable<long>> funcReadStored) {
			Rows.ChangedWhole.Save(ApiOperations.SetRecallTypeTriggers,"recall type",ToTriggers(enumerableCodeNums),ToTriggers(enumerableCodeNumsShown),() => ToTriggers(funcReadStored()),
				x => SendTriggers(recallTypeNum,x));
		}

		private static JsonObject ToTriggers(IEnumerable<long> enumerableCodeNums) {
			return new JsonObject { [nameof(SetRecallTypeTriggersRequest.CodeNums)]=new JsonArray(enumerableCodeNums.Where(x => x>0).Distinct().Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
		}

		private static void SendTriggers(long recallTypeNum,JsonObject jsonObjectBody) {
			Send<RecallTriggerList>(new ApiCall(ApiOperations.SetRecallTypeTriggers) { PathValues=PathType(recallTypeNum),Body=jsonObjectBody });
		}

		///<summary>applyRecallTypeInterval: the type's current default interval to the enabled recalls that had intervalBefore. Returns how many changed.
		///</summary>
		public static int ApplyInterval(long recallTypeNum,DbInterval intervalBefore) {
			return Send<ApplyRecallTypeIntervalResponse>(new ApiCall(ApiOperations.ApplyRecallTypeInterval) { PathValues=PathType(recallTypeNum),
				Body=new ApplyRecallTypeIntervalRequest { IntervalBefore=ToApi<Interval>(intervalBefore) } }).Value!.RecallsChanged;
		}

		///<summary>deleteRecallTypeRecalls (a type without triggers). Returns how many were deleted. recallTypeShown: as the window opened it; when somebody has made another type of it since, nothing is deleted, where
		///the API compares what was read.</summary>
		public static int DeleteRecallsOfType(long recallTypeNum,DbRecallType? recallTypeShown=null) {
			string? eTag=null;
			if(recallTypeShown!=null && Rows.ChangedWhole.IsAsReadCompared()) {
				ApiResponse<RecallType> apiResponseRead=Send<RecallType>(new ApiCall(ApiOperations.GetRecallType) { PathValues=PathType(recallTypeNum) });
				DbRecallType recallType=ToDb(apiResponseRead.Value!);
				if(recallType.Description!=recallTypeShown.Description || recallType.DefaultInterval.ToInt()!=recallTypeShown.DefaultInterval.ToInt() || recallType.TimePattern!=recallTypeShown.TimePattern
					|| recallType.Procedures!=recallTypeShown.Procedures)
				{
					throw Rows.ApiRowAdapter<TableBase>.MakeChangedElsewhere(ApiOperations.DeleteRecallTypeRecalls,"recall type");
				}
				eTag=apiResponseRead.ETag;
			}
			return Send<DeleteRecallTypeRecallsResponse>(new ApiCall(ApiOperations.DeleteRecallTypeRecalls) { PathValues=PathType(recallTypeNum),IfMatch=eTag })
				.Value!.RecallsDeleted;
		}
		#endregion Recall types and triggers

		#region Database Maintenance
		///<summary>repairRecallsWithMissingType: Check counts; Fix also adds the temporary recall types.</summary>
		public static RepairRecallsWithMissingTypeResponse RepairMissingTypes(bool isFix) {
			return Send<RepairRecallsWithMissingTypeResponse>(new ApiCall(ApiOperations.RepairRecallsWithMissingType) {
				Body=new RepairRecallsWithMissingTypeRequest { Mode=isFix ? "Fix" : "Check" } }).Value!;
		}

		///<summary>repairRecallTriggersWithBadCode: Check counts; Fix also deletes them.</summary>
		public static RepairRecallTriggersWithBadCodeResponse RepairTriggers(bool isFix) {
			return Send<RepairRecallTriggersWithBadCodeResponse>(new ApiCall(ApiOperations.RepairRecallTriggersWithBadCode) {
				Body=new RepairRecallTriggersWithBadCodeRequest { Mode=isFix ? "Fix" : "Check" } }).Value!;
		}
		#endregion Database Maintenance

		#region The automatic Prophy and Perio switch
		///<summary>Recalls.SwitchProphyPerio from the API's settings (off when it has no value).</summary>
		public static bool GetSwitchProphyPerio() {
			ApiResponse<SystemSettingValues> apiResponse=ReadSettings();
			return ReadBool(apiResponse.Value!.Values,KeySwitchProphyPerio);
		}

		///<summary>Saves Recalls.SwitchProphyPerio through updateSettingValues (part Recalls); the API writes the security log entry. Returns whether
		///it changed.</summary>
		public static bool SaveSwitchProphyPerio(bool isOn) {
			ApiResponse<SystemSettingValues> apiResponseRead=ReadSettings();
			if(ReadBool(apiResponseRead.Value!.Values,KeySwitchProphyPerio)==isOn) {
				return false;
			}
			JsonObject jsonObjectBody=new JsonObject { ["Values"]=new JsonObject { [KeySwitchProphyPerio]=isOn } };
			try {
				Send<SystemSettingValues>(new ApiCall(ApiOperations.UpdateSettingValues) {
					Query=new[] { new KeyValuePair<string,string>("Part",SettingsPart) },Body=jsonObjectBody,IfMatch=apiResponseRead.ETag });
			}
			catch(ApiPreconditionFailedException ex) {
				throw ApiPreconditionFailedException.WithMessage(ex.OperationId,ex.Code,ex.RequestId,ApiSettingsClient.MessageChanged);
			}
			return true;
		}

		private static ApiResponse<SystemSettingValues> ReadSettings() {
			return Send<SystemSettingValues>(new ApiCall(ApiOperations.GetSettingValues) {
				Query=new[] { new KeyValuePair<string,string>("Part",SettingsPart) } });
		}

		///<summary>A Boolean of a part's values; false when absent or not a Boolean.</summary>
		public static bool ReadBool(JsonElement jsonElementValues,string key) {
			if(jsonElementValues.ValueKind!=JsonValueKind.Object || !jsonElementValues.TryGetProperty(key,out JsonElement jsonElement)) {
				return false;
			}
			return jsonElement.ValueKind==JsonValueKind.True;
		}
		#endregion The automatic Prophy and Perio switch

		#region Mapping
		///<summary>A recall of the API as the program's table class: no date is 0001-01-01, no status 0.</summary>
		public static DbRecall ToDb(Recall recall) {
			return new DbRecall {
				RecallNum=recall.RecallNum??0,
				PatNum=recall.PatNum??0,
				DateDueCalc=FromDate(recall.DateDueCalc),
				DateDue=FromDate(recall.DateDue),
				DatePrevious=FromDate(recall.DatePrevious),
				RecallInterval=FromApi(recall.RecallInterval?.Years,recall.RecallInterval?.Months,recall.RecallInterval?.Weeks,recall.RecallInterval?.Days),
				RecallStatus=recall.RecallStatus??0,
				Note=recall.Note??"",
				IsDisabled=recall.IsDisabled??false,
				DateTStamp=PracticeClock.FromApi(recall.DateTStamp),
				RecallTypeNum=recall.RecallTypeNum??0,
				DisableUntilBalance=(double)(recall.DisableUntilBalance??0m),
				DisableUntilDate=FromDate(recall.DisableUntilDate),
				DateScheduled=FromDate(recall.DateScheduled),
				Priority=recall.Priority=="ASAP" ? RecallPriority.ASAP : RecallPriority.Normal,
				TimePatternOverride=recall.TimePatternOverride??"",
			};
		}

		///<summary>The program's interval as one of the API's interval objects (they differ only by name).</summary>
		public static T ToApi<T>(DbInterval interval) where T:class,new() {
			JsonObject jsonObject=new JsonObject { ["Years"]=interval.Years,["Months"]=interval.Months,["Weeks"]=interval.Weeks,["Days"]=interval.Days };
			return jsonObject.Deserialize<T>(ApiJson.Options)!;
		}

		public static DbInterval FromApi(int? years,int? months,int? weeks,int? days) {
			return new DbInterval(days??0,weeks??0,months??0,years??0);
		}

		///<summary>No date (0001-01-01, or any year before 1880, the program's blank) is null.</summary>
		public static DateOnly? ToDate(DateTime date) {
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		public static DateTime FromDate(DateOnly? date) {
			return date==null ? DateTime.MinValue : date.Value.ToDateTime(TimeOnly.MinValue);
		}
		#endregion Mapping
	}
}
