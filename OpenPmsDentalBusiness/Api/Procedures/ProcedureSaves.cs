// MA-ROUTE-PROC (docs/specs/api-procedures.md, 4.1 to 4.3): the saves of procedures through the OpenPMS API: Edit Procedure's (saveProcedure), new ones
// (createProcedures), several at once (changeProcedureStatuses, updateProcedures, discountProcedures, updateTreatPlanFees) and the deletes. The API
// makes every check first, writes the claim procedures, adjustments, payments, notes, recalls and appointments that go with a save, computes the
// estimates, and writes the security log. A caller writes and computes none of that again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What Edit Procedure saves.</summary>
	public sealed class ProcedureSave {
		///<summary>As the window has it. Its columns, and after a new one's save its ProcNum, are set to what is stored.</summary>
		public Procedure Procedure { get; }
		///<summary>As the window opened with it: only what differs is sent. For a new procedure what the window opened with, for its provider.</summary>
		public Procedure ProcedureOld { get; }
		///<summary>The whole note, null when neither it nor its signature is to be saved.</summary>
		public string? Note { get; set; }
		///<summary>The newest note row when the window opened, 0 for none; null: not checked.</summary>
		public long? ProcNoteNumSeen { get; set; }
		///<summary>What the user chose in the merge window for a newer note, and that note's row.</summary>
		public string? MergeChoice { get; set; }
		public long? ProcNoteNumMerged { get; set; }
		public string? NoteMerged { get; set; }
		///<summary>The user was asked already whether another user's signature may go.</summary>
		public bool IsSignatureClearedConfirmed { get; set; }
		public ProcNoteSignature? Signature { get; set; }
		public bool IsFeeTyped { get; set; }
		public bool IsQuickAdd { get; set; }
		///<summary>The claims the procedure was on in the window: with others now, its estimates are left alone. Null: not checked.</summary>
		public List<long>? ClaimNumsSeen { get; set; }
		///<summary>Answers the window has already asked for, by the question's code.</summary>
		public Dictionary<string,string> Answers { get; }=new Dictionary<string,string>(StringComparer.Ordinal);
		///<summary>The plans a new planned procedure goes on; none for the active one.</summary>
		public List<long> TreatPlanNums { get; set; }=new List<long>();

		public ProcedureSave(Procedure procedure,Procedure procedureOld) {
			Procedure=procedure;
			ProcedureOld=procedureOld;
		}
	}

	public static class ProcedureSaves {
		///<summary>The ProcNum of a new procedure while its Edit Procedure window is open: nothing is stored before its save, and no row has this number (0 has: a
		///claim's totals, a payment on no procedure).</summary>
		public const long PROCNUM_UNSAVED=-1;
		///<summary>What a save never sends: whose the procedure is, a lab's parent and the appointments are changed by other operations (the API takes a deleted
		///appointment off by itself), and the CPOE mark is the API's.</summary>
		private static readonly string[] _arrayColumnsNotSent=new[] { "PatNum","ProcNumLab","AptNum","PlannedAptNum","IsCpoe" };
		private static readonly FieldInfo[] _arrayFields=ApiRowTable.GetDbFields(typeof(Procedure)).Where(x => x.Name!=nameof(Procedure.OldCode)).ToArray();

		#region Edit Procedure
		///<summary>Saves an existing procedure as Edit Procedure does, in one call, and puts what is stored into its columns. funcAsk puts a question of the API to
		///the user. Throws ApiPreconditionFailedException when someone else changed what this save changes, or the procedure's status or code, since the window
		///opened; ApiConfirmDeclinedException when the user stopped it. Nothing is saved then.</summary>
		public static void Save(ProcedureSave procedureSave,Func<ApiQuestion,string?>? funcAsk) {
			Procedure procedure=procedureSave.Procedure;
			JsonObject jsonObjectChanges=GetChanges(procedure,procedureSave.ProcedureOld);
			SaveProcedureRequest saveProcedureRequest=new SaveProcedureRequest {
				Note=procedureSave.Note,
				ProcNoteNumSeen=procedureSave.ProcNoteNumSeen,
				MergeChoice=procedureSave.MergeChoice,
				ProcNoteNumMerged=procedureSave.ProcNoteNumMerged,
				NoteMerged=procedureSave.NoteMerged,
				ConfirmSignaturesCleared=ToTrue(procedureSave.IsSignatureClearedConfirmed),
				Signature=procedureSave.Signature,
				IsFeeTyped=ToTrue(procedureSave.IsFeeTyped),
				IsQuickAdd=ToTrue(procedureSave.IsQuickAdd),
				ClaimNumsSeen=procedureSave.ClaimNumsSeen,
				Answers=procedureSave.Answers.Count==0 ? null : procedureSave.Answers,
			};
			JsonObject body=ProcedureCalls.ToBody(saveProcedureRequest);
			if(jsonObjectChanges.Count>0) {
				body["Procedure"]=jsonObjectChanges;
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(procedure,ApiOperations.SaveProcedure,body,funcAsk,
				ProcedureCalls.Path("ProcNum",procedure.ProcNum),() => ReadETag(procedure,procedureSave.ProcedureOld,jsonObjectChanges));
			TakeStored(procedure,apiResponse.Value!,ApiOperations.SaveProcedure.OperationId);
			AfterStatusesChanged(new List<(Procedure,ProcStat)> { (procedure,procedureSave.ProcedureOld.ProcStatus) });
		}

		///<summary>Saves what differs between the two rows and nothing else: a window of another area that also keeps a value on the procedure (Edit Claim's place of
		///service). A question of the API stops it.</summary>
		public static void SaveFields(Procedure procedure,Procedure procedureOld) {
			if(GetChanges(procedure,procedureOld).Count>0) {
				Save(new ProcedureSave(procedure,procedureOld),null);
			}
		}

		///<summary>Saves the new procedure of an Edit Procedure window, of which nothing is stored yet (PROCNUM_UNSAVED); its number and columns are put into
		///it.</summary>
		public static void Create(ProcedureSave procedureSave,Func<ApiQuestion,string?>? funcAsk) {
			Procedure procedure=procedureSave.Procedure;
			JsonObject jsonObjectEntry=ToEntry(procedure);
			if(!string.IsNullOrEmpty(procedureSave.Note)) {
				jsonObjectEntry["Note"]=procedureSave.Note;
			}
			JsonObject jsonObjectEdited=ProcedureCalls.ToBody(new ProcedureEntryEdited {
				ProvNumOpened=procedureSave.ProcedureOld.ProvNum!=procedure.ProvNum && procedureSave.ProcedureOld.ProvNum>0 ? procedureSave.ProcedureOld.ProvNum : (long?)null,
				Signature=procedureSave.Signature,
				IsQuickAdd=ToTrue(procedureSave.IsQuickAdd),
				Answers=procedureSave.Answers.Count==0 ? null : procedureSave.Answers,
			});
			JsonObject body=new JsonObject { ["PatNum"]=procedure.PatNum,["Entries"]=new JsonArray(jsonObjectEntry),["Edited"]=jsonObjectEdited };
			if(procedureSave.TreatPlanNums.Count>0) {
				body["TreatPlanNums"]=ToArray(procedureSave.TreatPlanNums);
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(procedure,ApiOperations.CreateProcedures,body,funcAsk,isCreating:true);
			TakeStored(procedure,GetItems(apiResponse.Value!,ApiOperations.CreateProcedures.OperationId,1)[0],ApiOperations.CreateProcedures.OperationId);
			AfterStatusesChanged(new List<(Procedure,ProcStat)> { (procedure,ProcStat.D) });
		}

		///<summary>Edit Procedure's Delete: a procedure that is not locked, with every check and log of the window.</summary>
		public static void Delete(Procedure procedure) {
			ProcedureCalls.Save<ApiEmpty>(procedure,ApiOperations.DeleteProcedure,null,null,ProcedureCalls.Path("ProcNum",procedure.ProcNum),
				() => ReadETag(procedure,procedure,new JsonObject()));
			RefreshMultiVisits();
		}

		///<summary>Edit Procedure's Invalidate, of a locked procedure.</summary>
		public static void Invalidate(Procedure procedure) {
			ProcedureCalls.Save<ApiEmpty>(procedure,ApiOperations.InvalidateProcedure,null,null,ProcedureCalls.Path("ProcNum",procedure.ProcNum),
				() => ReadETag(procedure,procedure,new JsonObject()));
			RefreshMultiVisits();
		}
		#endregion Edit Procedure

		#region Chart entry
		///<summary>Adds procedures as one click of the chart or of the Treatment Plan module's Add Procedures does. Each row holds what was entered and the
		///program's defaults (its provider, fee, place of service, ...), its Note the first note; its ProcNum and columns are set to what is stored.
		///listMultiVisitGroups: groups of places in listProcedures. isFromTreatPlan: logged as the Treatment Plan module's.</summary>
		public static void Add(long patNum,List<Procedure> listProcedures,List<long>? listTreatPlanNums,List<List<int>>? listMultiVisitGroups,bool isFromTreatPlan,
			Func<ApiQuestion,string?>? funcAsk)
		{
			if(listProcedures.Count==0) {
				return;
			}
			JsonArray jsonArrayEntries=new JsonArray();
			foreach(Procedure procedure in listProcedures) {
				JsonObject jsonObjectEntry=ToEntry(procedure);
				if(!string.IsNullOrEmpty(procedure.Note)) {
					jsonObjectEntry["Note"]=procedure.Note;
				}
				jsonArrayEntries.Add((JsonNode)jsonObjectEntry);
			}
			JsonObject body=new JsonObject { ["PatNum"]=patNum,["Entries"]=jsonArrayEntries };
			if(isFromTreatPlan) {
				body["Source"]="TreatmentPlan";
			}
			if(listTreatPlanNums!=null && listTreatPlanNums.Count>0) {
				body["TreatPlanNums"]=ToArray(listTreatPlanNums);
			}
			if(listMultiVisitGroups!=null && listMultiVisitGroups.Count>0) {
				body["MultiVisitGroups"]=new JsonArray(listMultiVisitGroups.Select(x => (JsonNode?)new JsonArray(x.Select(y => (JsonNode?)JsonValue.Create(y)).ToArray())).ToArray());
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(listProcedures,ApiOperations.CreateProcedures,body,funcAsk,isCreating:true);
			List<JsonObject> listItems=GetItems(apiResponse.Value!,ApiOperations.CreateProcedures.OperationId,listProcedures.Count);
			for(int i=0;i<listProcedures.Count;i++) {
				TakeStored(listProcedures[i],listItems[i],ApiOperations.CreateProcedures.OperationId);
			}
			AfterStatusesChanged(listProcedures.Select(x => (x,ProcStat.D)).ToList(),listMultiVisitGroups!=null && listMultiVisitGroups.Count>0);
		}
		#endregion Chart entry

		#region Several at once
		///<summary>Set Complete, Set EC and Set EO of the chart. dateEntry: the day of a procedure on no appointment. provNum: the provider they become, 0 to keep
		///theirs. Returns them as stored, in the order given, and what the API left undone.</summary>
		public static (List<Procedure> listProcedures,List<string> listWarnings) ChangeStatuses(List<Procedure> listProcedures,ProcStat procStat,DateTime dateEntry,long provNum,
			Func<ApiQuestion,string?>? funcAsk)
		{
			JsonObject body=new JsonObject { ["ProcNums"]=ToNums(listProcedures),["ProcStatus"]=procStat.ToString() };
			if(dateEntry.Year>1880) {
				body["ProcDate"]=ToDate(dateEntry);
			}
			if(provNum>0) {
				body["ProvNum"]=provNum;
			}
			(List<Procedure> listStored,List<string> listWarnings)=SendMany(listProcedures,ApiOperations.ChangeProcedureStatuses,body,funcAsk);
			AfterStatusesChanged(listStored.Select((x,i) => (x,listProcedures[i].ProcStatus)).ToList());
			return (listStored,listWarnings);
		}

		///<summary>Edit All Procedures: a date, provider and clinic, each null when it stays.</summary>
		public static (List<Procedure> listProcedures,List<string> listWarnings) EditAll(List<Procedure> listProcedures,DateTime? date,long? provNum,long? clinicNum,
			Dictionary<string,string> dictAnswers,Func<ApiQuestion,string?>? funcAsk)
		{
			JsonObject body=new JsonObject { ["ProcNums"]=ToNums(listProcedures) };
			if(date!=null) {
				body["ProcDate"]=ToDate(date.Value);
			}
			if(provNum!=null) {
				body["ProvNum"]=provNum.Value;
			}
			if(clinicNum!=null) {
				body["ClinicNum"]=clinicNum.Value;
			}
			if(dictAnswers.Count>0) {
				body["Answers"]=new JsonObject(dictAnswers.Select(x => new KeyValuePair<string,JsonNode?>(x.Key,JsonValue.Create(x.Value))));
			}
			return SendMany(listProcedures,ApiOperations.UpdateProcedures,body,funcAsk);
		}

		///<summary>The Treatment Plan module's Discount: a percent of each fee. Those of an ortho case are skipped, which a warning says.</summary>
		public static (List<Procedure> listProcedures,List<string> listWarnings) Discount(List<Procedure> listProcedures,decimal percent,Func<ApiQuestion,string?>? funcAsk) {
			return SendMany(listProcedures,ApiOperations.DiscountProcedures,new JsonObject { ["ProcNums"]=ToNums(listProcedures),["Percent"]=percent },funcAsk,isSubset:true);
		}

		///<summary>The Treatment Plan module's Update Fees, for all the patient's planned procedures. treatPlanNum: the plan it is asked from.</summary>
		public static void UpdateTreatPlanFees(long patNum,long treatPlanNum) {
			JsonObject body=new JsonObject { ["PatNum"]=patNum };
			if(treatPlanNum>0) {
				body["TreatPlanNum"]=treatPlanNum;
			}
			ProcedureCalls.Save<JsonObject>(new object(),ApiOperations.UpdateTreatPlanFees,body);
		}

		///<summary>Approves radiology orders. A failure throws; the callers without a user action log it (MarkCpoeInBackground).</summary>
		public static void SetCpoe(List<long> listProcNums) {
			foreach(long[] arrayProcNums in listProcNums.Distinct().Chunk(500)) {//the most one request takes
				ProcedureCalls.Save<JsonObject>(new object(),ApiOperations.SetProceduresCpoe,new JsonObject { ["ProcNums"]=ToArray(arrayProcNums) });
			}
		}

		///<summary>The mark Edit Procedure leaves when a provider only looked at a procedure: no user action, so it neither waits nor stops anything.</summary>
		public static System.Threading.Tasks.Task MarkCpoeInBackground(long procNum) {
			ApiSession apiSession=ProcedureCalls.GetSession();//of the user signed in now
			return System.Threading.Tasks.Task.Run(() => {
				try {
					apiSession.Send<JsonObject>(new ApiCall(ApiOperations.SetProceduresCpoe) { Body=new JsonObject { ["ProcNums"]=new JsonArray(procNum) },
						IdempotencyKey=Guid.NewGuid().ToString("N") });
				}
				catch(ApiException ex) {
					ApiLog.Write("MA-ROUTE-PROC: procedure "+ProcedureCalls.ToText(procNum)+" was not marked as CPOE: "+ex.ToLogLine());
				}
			});
		}

		///<summary>The Procedure Lock Tool. Returns how many became locked.</summary>
		public static long Lock(DateTime dateFrom,DateTime dateTo) {
			return ProcedureCalls.Save<ProceduresLocked>(new object(),ApiOperations.LockProcedures,
				new JsonObject { ["DateFrom"]=ToDate(dateFrom),["DateTo"]=ToDate(dateTo) }).Value!.Locked;
		}

		///<summary>Deletes the rows selected in a module: source "Chart" or "TreatmentPlan". Those that may not go are skipped, with the reason. Throws when the
		///whole is refused.</summary>
		public static ProceduresDeleted DeleteMany(List<Procedure> listProcedures,string source) {
			ProceduresDeleted proceduresDeleted=ProcedureCalls.Save<ProceduresDeleted>(listProcedures,ApiOperations.DeleteProcedures,
				new JsonObject { ["ProcNums"]=ToNums(listProcedures),["Source"]=source }).Value!;
			RefreshMultiVisits();
			return proceduresDeleted;
		}

		private static (List<Procedure>,List<string>) SendMany(List<Procedure> listProcedures,ApiOperation apiOperation,JsonObject body,Func<ApiQuestion,string?>? funcAsk,
			bool isSubset=false)
		{
			JsonObject jsonObjectAnswer=ProcedureCalls.Save<JsonObject>(listProcedures,apiOperation,body,funcAsk).Value!;
			List<Procedure> listStored=GetItems(jsonObjectAnswer,apiOperation.OperationId,isSubset ? -1 : listProcedures.Count)
				.Select(x => (Procedure)ApiRowValues.FromJson(ApiRowTables.Get<Procedure>(),x,apiOperation.OperationId)).ToList();
			List<string> listWarnings=(jsonObjectAnswer["Warnings"] as JsonArray)?.Select(x => x?.GetValueKind()==System.Text.Json.JsonValueKind.String ? x.GetValue<string>() : "")
				.Where(x => x!="").ToList()??new List<string>();
			return (listStored,listWarnings);
		}
		#endregion Several at once

		#region This computer after a save
		///<summary>Tests only: instead of reading the cache of multi-visit groups from the database.</summary>
		public static Action? ActionRefreshMultiVisitsOverride { get; set; }

		///<summary>The groups in process, which this computer keeps, after a save that can change them. The API signals the other computers.</summary>
		internal static void RefreshMultiVisits() {
			if(ActionRefreshMultiVisitsOverride!=null) {
				ActionRefreshMultiVisitsOverride();
				return;
			}
			ProcMultiVisits.RefreshCache();
		}

		///<summary>What this computer does once statuses are stored: the Materials used panel (and the attachments prompt) of each procedure completed now, and the cache
		///of the multi-visit groups.</summary>
		private static void AfterStatusesChanged(List<(Procedure procedure,ProcStat procStatOld)> listChanged,bool isGrouped=false) {
			if(isGrouped || listChanged.Any(x => x.procStatOld!=ProcStat.D && x.procedure.ProcStatus!=x.procStatOld)) {
				RefreshMultiVisits();
			}
			foreach((Procedure procedure,ProcStat procStatOld) in listChanged) {
				if(procedure.ProcStatus==ProcStat.C && procStatOld!=ProcStat.C) {
					InventoryTracking.NotifyProcSetComplete(procedure.ProcNum);
				}
			}
		}
		#endregion This computer after a save

		#region Rows
		///<summary>What differs from the row the window loaded, as the request's Procedure. Throws InvalidOperationException for a change this save cannot carry: it
		///must not be dropped in silence.</summary>
		internal static JsonObject GetChanges(Procedure procedure,Procedure procedureOld) {
			if(procedure.PatNum!=procedureOld.PatNum || procedure.ProcNumLab!=procedureOld.ProcNumLab || procedure.IsLocked!=procedureOld.IsLocked) {
				throw new InvalidOperationException("Procedure: the OpenPMS API's saveProcedure does not take a changed patient, lab or lock.");
			}
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Procedure>().Fields.Where(x => IsSent(x,ApiRowUse.Update))) {
				if(!ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,procedure),ApiRowValues.FromField(apiRowField,procedureOld))) {
					jsonObject[apiRowField.Column.Name]=ApiRowValues.ToSend(ApiRowTables.Get<Procedure>(),apiRowField,procedure);
				}
			}
			return jsonObject;
		}

		///<summary>A new procedure as an entry: every column it takes, but the numbers of an appointment and of a lab's parent, which an entry has none of, and an
		///empty key or date, which the API fills with its default as the program's row has it.</summary>
		internal static JsonObject ToEntry(Procedure procedure) {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Procedure>().Fields.Where(x => IsSent(x,ApiRowUse.Create))) {
				JsonNode? jsonNode=ApiRowValues.ToSend(ApiRowTables.Get<Procedure>(),apiRowField,procedure);
				if(jsonNode!=null || apiRowField.Column.Name==nameof(Procedure.ClinicNum) || apiRowField.Column.Name==nameof(Procedure.SiteNum)) {
					jsonObject[apiRowField.Column.Name]=jsonNode;
				}
			}
			return jsonObject;
		}

		private static bool IsSent(ApiRowField apiRowField,ApiRowUse apiRowUse) {
			return apiRowField.Column.Uses.HasFlag(apiRowUse) && !_arrayColumnsNotSent.Contains(apiRowField.Column.Name);
		}

		///<summary>Reads the procedure for its ETag. The API saves only the fields sent, so what someone else changed beside them stays; a column this save changes,
		///the status or the code that is no longer what the window loaded is someone else's change, and nothing is sent.</summary>
		private static string ReadETag(Procedure procedure,Procedure procedureOld,JsonObject jsonObjectChanges) {
			ApiOperation apiOperation=ApiRowTables.Get<Procedure>().Get!;
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=ProcedureCalls.Path("ProcNum",procedure.ProcNum) });
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Procedure>().Fields) {
				string name=apiRowField.Column.Name;
				if(!jsonObjectChanges.ContainsKey(name) && name!=nameof(Procedure.ProcStatus) && name!=nameof(Procedure.CodeNum) && name!=nameof(Procedure.IsLocked)) {
					continue;
				}
				object? valueStored=NoteInactive(name,ApiRowValues.FromAnswer(apiRowField,apiResponse.Value!,apiOperation.OperationId));
				if(!ApiRowValues.AreEqual(apiRowField,valueStored,NoteInactive(name,ApiRowValues.FromField(apiRowField,procedureOld)))
					&& !ApiRowValues.AreEqual(apiRowField,valueStored,NoteInactive(name,ApiRowValues.FromField(apiRowField,procedure))))
				{
					throw SetupLists.SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveProcedure,"procedure");
				}
			}
			return apiResponse.ETag;
		}

		///<summary>Planned on an active or on an inactive plan only: the plans' audit changes one to the other while a window is open.</summary>
		private static object? NoteInactive(string name,object? value) {
			return name==nameof(Procedure.ProcStatus) && Equals(value,nameof(ProcStat.TPi)) ? nameof(ProcStat.TP) : value;
		}

		///<summary>Puts the stored row into the procedure's columns; its note and signature, which are rows of their own, stay as the caller has them.</summary>
		private static void TakeStored(Procedure procedure,JsonObject jsonObject,string operationId) {
			Procedure procedureStored=(Procedure)ApiRowValues.FromJson(ApiRowTables.Get<Procedure>(),jsonObject,operationId);
			foreach(FieldInfo fieldInfo in _arrayFields) {
				fieldInfo.SetValue(procedure,fieldInfo.GetValue(procedureStored));
			}
		}

		///<summary>The items of an answer. count: how many there must be, in the order sent; -1 for any number.</summary>
		private static List<JsonObject> GetItems(JsonObject jsonObject,string operationId,int count) {
			if(!(jsonObject["Items"] is JsonArray jsonArray) || jsonArray.Any(x => !(x is JsonObject)) || (count>=0 && jsonArray.Count!=count)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"Items");
			}
			return jsonArray.Select(x => x!.AsObject()).ToList();
		}

		private static JsonArray ToNums(List<Procedure> listProcedures) {
			return ToArray(listProcedures.Select(x => x.ProcNum));
		}

		internal static JsonArray ToArray(IEnumerable<long> enumerableNums) {
			return new JsonArray(enumerableNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		internal static string ToDate(DateTime date) {
			return date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
		}

		private static bool? ToTrue(bool value) {
			return value ? true : (bool?)null;
		}
		#endregion Rows
	}
}
