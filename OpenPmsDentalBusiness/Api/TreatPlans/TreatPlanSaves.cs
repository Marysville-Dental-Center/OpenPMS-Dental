// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, sections 4 to 7): the saves of treatment plans through the OpenPMS API: the audit, a current plan with its
// procedures, priorities, the note, a plan saved as a copy, a saved plan and its rows, the default note and the maintenance checks. The API makes every check
// first, writes the plan, its links and the procedures that go with it, puts the plans in step, and writes the security log. Signing is TreatPlanSignCalls.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	public static class TreatPlanSaves {
		private const string LAN="TreatPlans";
		private const int COUNT_PAGE=100;
		///<summary>A change of every plan, or a check of all patients, answers when it is done.</summary>
		private static readonly TimeSpan _timeoutMany=TimeSpan.FromMinutes(30);
		private static readonly FieldInfo[] _arrayFields=ApiRowTable.GetDbFields(typeof(TreatPlan)).ToArray();

		#region The audit
		///<summary>TreatPlans.AuditPlans through the API. Runs at every reading of a module, so a failure never throws: it is logged, the module shows the plans as
		///they are stored, and the text returned, for the list's title, says so. "" when they are in step. isStoringEstimates (READS-TP): also those of the active plan's estimates that are behind.</summary>
		public static string Synchronize(long patNum,bool isStoringEstimates=false) {
			JsonObject body=new JsonObject { ["PatNum"]=patNum };
			if(isStoringEstimates) {
				body["StoreEstimates"]=true;
			}
			TreatPlansInStep treatPlansInStep;
			try {
				treatPlansInStep=TreatPlanCalls.Save<TreatPlansInStep>(new object(),ApiOperations.SynchronizeTreatPlans,body).Value!;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TP: the plans of patient "+ProcedureCalls.ToText(patNum)+" were not put in step: "+ex.ToLogLine());
				return Lans.g(LAN,"not up to date, changes are not available now");
			}
			if(treatPlansInStep.Changed) {
				ProcedureSaves.RefreshMultiVisits();
			}
			if(!string.IsNullOrEmpty(treatPlansInStep.EstimatesProblem)) {
				return Lans.g(LAN,"the estimates are not stored:")+" "+treatPlansInStep.EstimatesProblem;
			}
			return "";
		}

		///<summary>TreatPlans.UpdateTreatmentPlanType: every active and inactive plan of the patient gets the type.</summary>
		public static void SetTypes(long patNum,TreatPlanType treatPlanType) {
			string type=treatPlanType.ToString();
			List<ApiTreatPlan> listApiTreatPlans=new List<ApiTreatPlan>();
			TreatPlanList treatPlanList;
			do {
				treatPlanList=TreatPlanCalls.GetSession().Send<TreatPlanList>(new ApiCall(ApiOperations.ListTreatPlans) { Query=new[] {
					new KeyValuePair<string,string>("PatNum",ProcedureCalls.ToText(patNum)),
					new KeyValuePair<string,string>("Limit",ProcedureCalls.ToText(COUNT_PAGE)),
					new KeyValuePair<string,string>("Offset",ProcedureCalls.ToText(listApiTreatPlans.Count)) } }).Value!;
				listApiTreatPlans.AddRange(treatPlanList.Items);
			} while(treatPlanList.Items.Count>=COUNT_PAGE);
			foreach(ApiTreatPlan apiTreatPlan in listApiTreatPlans.Where(x => x.TPStatus!=nameof(TreatPlanStatus.Saved) && x.TPType!=type)) {
				long treatPlanNum=apiTreatPlan.TreatPlanNum??0;
				TreatPlanCalls.Save<JsonObject>(new object(),ApiOperations.UpdateTreatPlan,new JsonObject { ["TPType"]=type },treatPlanNum,
					() => TreatPlanCalls.Read(treatPlanNum).eTag);
			}
		}
		#endregion The audit

		#region An active or inactive plan
		///<summary>Edit Treatment Plan's Save of an active or inactive plan: a new one (treatPlanOld null) or one the window read (treatPlanOld), with all its
		///procedures, and Make Active. The plan's columns, and a new one's key, are set to what is stored. Throws ApiPreconditionFailedException when someone else
		///changed what this save changes: nothing is saved then.</summary>
		///<param name="listProcedures">All that are to be on the plan (TreatPlanProcedures.GetToSave): the others come off.</param>
		///<param name="stored">The plan as it is stored now, with its ETag, when the caller has just read it. Null: read here.</param>
		///<param name="listTreatPlansUnanswered">The plan as this window sent it before without an answer, once for each such save. It may be stored: that is no change of somebody else's, and is changed back with this one.</param>
		public static void SaveCurrent(TreatPlan treatPlan,TreatPlan? treatPlanOld,bool isMakingActive,List<Procedure> listProcedures,(TreatPlan treatPlan,string eTag)? stored=null,
			IReadOnlyCollection<TreatPlan>? listTreatPlansUnanswered=null)
		{
			List<TreatPlan> listTreatPlansOwn=(listTreatPlansUnanswered??Array.Empty<TreatPlan>()).ToList();//what can be stored without anybody else
			if(treatPlanOld!=null) {
				listTreatPlansOwn.Add(treatPlanOld);
			}
			JsonObject body=new JsonObject();
			if(treatPlanOld==null || isMakingActive || listTreatPlansOwn.Exists(x => x.Heading!=treatPlan.Heading)) {
				body["Heading"]=treatPlan.Heading;//with MakeActive always: the API would give a plan named by the program its new name again
			}
			if(treatPlanOld==null || listTreatPlansOwn.Exists(x => x.Note!=treatPlan.Note)) {
				body["Note"]=treatPlan.Note??"";
			}
			if(treatPlanOld==null || listTreatPlansOwn.Exists(x => x.TPType!=treatPlan.TPType)) {
				body["TPType"]=treatPlan.TPType.ToString();
			}
			if(isMakingActive) {
				body["MakeActive"]=true;
			}
			body["ProcNums"]=ProcedureSaves.ToArray(listProcedures.Select(x => x.ProcNum).Distinct());
			JsonObject jsonObjectAnswer;
			ApiOperation apiOperation;
			if(treatPlanOld==null) {
				apiOperation=ApiOperations.CreateTreatPlan;
				body["PatNum"]=treatPlan.PatNum;
				jsonObjectAnswer=TreatPlanCalls.Save<JsonObject>(treatPlan,apiOperation,body,isCreating:true).Value!;
			}
			else {
				apiOperation=ApiOperations.SaveTreatPlanEdit;
				jsonObjectAnswer=TreatPlanCalls.Save<JsonObject>(treatPlan,apiOperation,body,treatPlanOld.TreatPlanNum,() => {
					(TreatPlan treatPlanStored,string eTag)=stored??TreatPlanCalls.Read(treatPlanOld.TreatPlanNum);
					//Only what is sent can take away what somebody else wrote: a text that nobody touched here is theirs, and is kept, as the program does it.
					if(!listTreatPlansOwn.Exists(x => x.TPStatus==treatPlanStored.TPStatus)
						|| (body.ContainsKey("Heading") && treatPlanStored.Heading!=treatPlan.Heading && !listTreatPlansOwn.Exists(x => x.Heading==treatPlanStored.Heading))
						|| (body.ContainsKey("Note") && treatPlanStored.Note!=(treatPlan.Note??"") && !listTreatPlansOwn.Exists(x => x.Note==treatPlanStored.Note))
						|| (body.ContainsKey("TPType") && treatPlanStored.TPType!=treatPlan.TPType && !listTreatPlansOwn.Exists(x => x.TPType==treatPlanStored.TPType)))
					{
						throw SetupListCalls.MakeChangedElsewhere(apiOperation,TreatPlanCalls.What);
					}
					return eTag;
				}).Value!;
			}
			TakeStored(treatPlan,TreatPlanCalls.ToPlan(jsonObjectAnswer,apiOperation));
			ProcedureSaves.RefreshMultiVisits();//planned and inactive planned procedures can have changed places
		}

		///<summary>Deletes a plan: an inactive one with its links to procedures, a saved one with its rows. One that is gone already is no failure. Throws
		///ApiException when the API refuses: the active plan, a signed one.</summary>
		public static void Delete(long treatPlanNum) {
			try {
				string eTag=TreatPlanCalls.Read(treatPlanNum).eTag;
				TreatPlanCalls.GetSession().Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteTreatPlan) { PathValues=SetupListCalls.Path("TreatPlanNum",treatPlanNum),IfMatch=eTag });
			}
			catch(ApiException ex) when(ex.Status==404) {
				return;//deleted by someone else, or by the try before whose answer was lost
			}
		}

		///<summary>The priority of procedures on plans of a patient, each plan with its own procedures: a click in the priority list of the Treatment Plan module or
		///the Chart. priority: a TxPriorities DefNum, 0 for none.</summary>
		public static void SetPriorities(long patNum,long priority,List<(long treatPlanNum,List<long> listProcNums)> listPlans) {
			JsonArray jsonArrayPlans=new JsonArray();
			foreach((long treatPlanNum,List<long> listProcNums) in listPlans) {
				List<long> listProcNumsPlan=listProcNums.Where(x => x>0).Distinct().ToList();
				if(listProcNumsPlan.Count>0) {
					jsonArrayPlans.Add((JsonNode)new JsonObject { ["TreatPlanNum"]=treatPlanNum,["ProcNums"]=ProcedureSaves.ToArray(listProcNumsPlan) });
				}
			}
			if(jsonArrayPlans.Count==0) {
				return;
			}
			TreatPlanCalls.Save<TreatPlansInStep>(new object(),ApiOperations.SetTreatPlanPriorities,
				new JsonObject { ["PatNum"]=patNum,["Priority"]=priority==0 ? null : JsonValue.Create(priority),["Plans"]=jsonArrayPlans });
		}
		#endregion An active or inactive plan

		#region The note
		///<summary>TreatPlans.UpdateNote through the API: the note alone. funcGetProblem: why the note of the plan as it is stored may not change, or "". Returns why
		///nothing was written, or "". Throws ApiException when the API cannot be used or refuses for another reason. treatPlanShown: the plan as the module shows it; when somebody else changed its note since,
		///ApiFieldsChangedException.</summary>
		public static string SaveNote(long treatPlanNum,string note,Func<TreatPlan,string> funcGetProblem,TreatPlan? treatPlanShown=null) {
			for(int i=0;;i++) {
				try {
					(TreatPlan treatPlan,string eTag)=TreatPlanCalls.Read(treatPlanNum);
					if(treatPlan.Note==note) {
						return "";
					}
					string problem=funcGetProblem(treatPlan);
					if(problem!="") {
						return problem;
					}
					if(treatPlanShown!=null && !ChangedFields.IsSame(treatPlan.Note,treatPlanShown.Note??"") && !ChangedFields.IsSame(treatPlan.Note,note)) {
						throw new ApiFieldsChangedException(ApiOperations.UpdateTreatPlan,TreatPlanCalls.What,new[] { KeyValuePair.Create(nameof(TreatPlan.Note),(JsonNode?)treatPlan.Note) },
							() => treatPlanShown.Note=treatPlan.Note);
					}
					TreatPlanCalls.Save<JsonObject>(new object(),ApiOperations.UpdateTreatPlan,new JsonObject { ["Note"]=note },treatPlanNum,() => eTag);
					return "";
				}
				catch(ApiException ex) when(ex.Status==404) {
					return "";//deleted meanwhile, for example the audit's "Unassigned" plan: no note to keep
				}
				catch(ApiPreconditionFailedException ex) when(i==0 && !(ex is ApiFieldsChangedException)) {
					//Changed between the read and the save, perhaps signed: read once more, which says so.
				}
			}
		}

		///<summary>How many active and inactive plans have this note, whatever its line ends.</summary>
		public static int CountNotes(string noteOld) {
			return TreatPlanCalls.Save<ReplaceTreatPlanNotesResponse>(new object(),ApiOperations.ReplaceTreatPlanNotes,
				new JsonObject { ["NoteOld"]=noteOld,["CountOnly"]=true },timeout:_timeoutMany).Value!.Count;
		}

		///<summary>Puts the new default note on the active and inactive plans that have the old one.</summary>
		public static void ReplaceNotes(string noteOld,string noteNew) {
			TreatPlanCalls.Save<ReplaceTreatPlanNotesResponse>(new object(),ApiOperations.ReplaceTreatPlanNotes,
				new JsonObject { ["NoteOld"]=noteOld,["NoteNew"]=noteNew },timeout:_timeoutMany);
		}
		#endregion The note

		#region Saved plans
		///<summary>Save TP: the rows as the module shows them, frozen into a new saved plan with this heading. treatPlanNumSource: the active or inactive plan they
		///are shown of, from which the API takes the note and the type. Returns the new plan's key, which treatPlan gets with what is stored. funcAskAgain: asked whether it is the same one as an earlier Save TP of the
		///same procedures of this plan that got no answer, whatever its heading; null: nobody is, and it is another one.</summary>
		public static long SaveCopy(TreatPlan treatPlan,long treatPlanNumSource,List<ProcTP> listProcTPs,Func<ApiQuestion,string?>? funcAskAgain=null) {
			if(treatPlanNumSource<=0) {
				throw new ArgumentException("The plan that is saved must be named.",nameof(treatPlanNumSource));
			}
			SaveTreatPlanRequest saveTreatPlanRequest=new SaveTreatPlanRequest { Heading=treatPlan.Heading,
				DateTP=treatPlan.DateTP.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(treatPlan.DateTP) };//the computer's day, as before
			if(listProcTPs.Count==0) {
				saveTreatPlanRequest.ProcNums=new List<long>();//only a subtotal was selected: a plan without rows, as before
			}
			else {
				saveTreatPlanRequest.Rows=listProcTPs.Select(ToRowShown).ToList();
			}
			ApiOperation apiOperation=ApiOperations.SaveTreatPlan;
			ApiKeptEntry apiKeptEntry=new ApiKeptEntry(apiOperation.OperationId+" "+ProcedureCalls.ToText(treatPlanNumSource)+" "
				+string.Join(",",listProcTPs.Select(x => x.ProcNumOrig).OrderBy(x => x).Select(ProcedureCalls.ToText)),new[] { 0m },
				string.Format(Lans.g("EnteredAgain","Saving the treatment plan \"{0}\""),treatPlan.Heading),apiOperation,
				textUnsure:Lans.g("EnteredAgain","If you aren't sure, choose Cancel and look at the list of treatment plans."));
			JsonObject jsonObjectAnswer=TreatPlanCalls.Save<JsonObject>(treatPlan,apiOperation,ProcedureCalls.ToBody(saveTreatPlanRequest),treatPlanNumSource,isCreating:true,apiKeptEntry:apiKeptEntry,
				funcAskAgain:funcAskAgain,funcIsThere:x => TreatPlanCalls.Read(TreatPlanCalls.ToPlan(x,apiOperation).TreatPlanNum).treatPlan.TreatPlanNum>0).Value!;//404 when it is gone
			TakeStored(treatPlan,TreatPlanCalls.ToPlan(jsonObjectAnswer,apiOperation));
			return treatPlan.TreatPlanNum;
		}

		private static TreatPlanRowShown ToRowShown(ProcTP procTP) {
			return new TreatPlanRowShown {
				ProcNum=procTP.ProcNumOrig,Descript=TextFit.AtWord(procTP.Descript,ColumnWidths.Get<ProcTP>(nameof(ProcTP.Descript))),FeeAmt=(decimal)procTP.FeeAmt,PriInsAmt=(decimal)procTP.PriInsAmt,SecInsAmt=(decimal)procTP.SecInsAmt,
				Discount=(decimal)procTP.Discount,PatAmt=(decimal)procTP.PatAmt,Prognosis=procTP.Prognosis??"",Dx=procTP.Dx??"",ProcAbbr=Cut(procTP.ProcAbbr,50),
				FeeAllowed=(decimal)procTP.FeeAllowed,TaxAmt=(decimal)procTP.TaxAmt,ProvNum=procTP.ProvNum,DateTP=DateOnly.FromDateTime(procTP.DateTP),
				ClinicNum=procTP.ClinicNum,CatPercUCR=(decimal)procTP.CatPercUCR,
			};
		}

		///<summary>A text as the database stores it: cut at its column's length, which the API refuses instead.</summary>
		private static string Cut(string? text,int length) {
			return (text??"").Length<=length ? text??"" : text!.Substring(0,length);
		}

		///<summary>Edit Treatment Plan's Save of a saved plan: what the user changed, and the signatures cleared when the user cleared them. Returns false when nothing
		///changed: nothing is sent, and there is no line. Throws ApiException, with the program's message when the plan was deleted, signed or cleared since the window read it.</summary>
		public static bool SaveSaved(TreatPlan treatPlan,TreatPlan treatPlanOld) {
			ApiOperation apiOperation=ApiOperations.UpdateTreatPlan;
			List<ApiRowField> listChanged=ApiRowTables.Get<TreatPlan>().Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Update)
				&& !ApiRowValues.AreEqual(x,ApiRowValues.FromField(x,treatPlan),ApiRowValues.FromField(x,treatPlanOld))).ToList();
			bool isCleared=HasSignature(treatPlanOld) && !HasSignature(treatPlan);
			if(listChanged.Count==0 && !isCleared) {
				return false;
			}
			TreatPlan treatPlanStored;
			string eTag;
			try {
				(treatPlanStored,eTag)=TreatPlanCalls.Read(treatPlanOld.TreatPlanNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				throw TreatPlanCalls.MakeRefused(apiOperation,"not_found",TreatPlans.GetTextDeleted());
			}
			if(IsSameSignatures(treatPlanStored,treatPlan) && listChanged.All(x => IsStored(x,treatPlanStored,treatPlan))) {
				return true;//saved already: the answer of the try before was lost
			}
			if(!IsSameSignatures(treatPlanStored,treatPlanOld)) {
				throw TreatPlanCalls.MakeRefused(apiOperation,"signature_changed",TreatPlans.GetTextSignaturesChanged());
			}
			if(listChanged.Any(x => !IsStored(x,treatPlanStored,treatPlanOld) && !IsStored(x,treatPlanStored,treatPlan))) {
				throw SetupListCalls.MakeChangedElsewhere(apiOperation,TreatPlanCalls.What);
			}
			JsonObject body=new JsonObject();
			foreach(ApiRowField apiRowField in listChanged) {
				body[apiRowField.Column.Name]=ApiRowValues.ToSend(ApiRowTables.Get<TreatPlan>(),apiRowField,treatPlan);
			}
			if(isCleared) {
				body["ClearSignatures"]=true;
			}
			TreatPlanCalls.Save<JsonObject>(treatPlan,apiOperation,body,treatPlanOld.TreatPlanNum,() => eTag);
			return true;
		}

		private static bool IsStored(ApiRowField apiRowField,TreatPlan treatPlanStored,TreatPlan treatPlan) {
			return ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,treatPlanStored),ApiRowValues.FromField(apiRowField,treatPlan));
		}

		///<summary>A signature or a typed name, which clearing takes away.</summary>
		private static bool HasSignature(TreatPlan treatPlan) {
			return TreatPlanSigning.IsSigned(treatPlan) || !string.IsNullOrEmpty(treatPlan.SignatureText) || !string.IsNullOrEmpty(treatPlan.SignaturePracticeText);
		}

		///<summary>Whether both plans have the same two signatures and typed names (TreatPlans.GetSaveProblem).</summary>
		internal static bool IsSameSignatures(TreatPlan treatPlan1,TreatPlan treatPlan2) {
			return (treatPlan1.Signature??"")==(treatPlan2.Signature??"") && (treatPlan1.SignatureText??"")==(treatPlan2.SignatureText??"")
				&& (treatPlan1.SignaturePractice??"")==(treatPlan2.SignaturePractice??"") && (treatPlan1.SignaturePracticeText??"")==(treatPlan2.SignaturePracticeText??"");
		}

		///<summary>A row of a saved plan, as its window has it and as it was read. The API refuses it once the plan is signed. Returns false when nothing changed: nothing is
		///sent, and there is no line.</summary>
		public static bool SaveRow(ProcTP procTP,ProcTP procTPOld) {
			ProcTP procTPSent=procTP.Copy();
			procTPSent.ToothNumTP=Cut(procTP.ToothNumTP,255);
			procTPSent.Surf=Cut(procTP.Surf,255);
			procTPSent.ProcCode=Cut(procTP.ProcCode,15);
			procTPSent.Prognosis=Cut(procTP.Prognosis,255);
			procTPSent.Dx=Cut(procTP.Dx,255);
			procTPSent.ProcAbbr=Cut(procTP.ProcAbbr,50);
			return GetRowAdapter().Update(procTPSent,procTPOld);
		}

		///<summary>Returns false when it is gone already, which is no failure: whoever deleted it has the line.</summary>
		public static bool DeleteRow(ProcTP procTP) {
			try {
				GetRowAdapter().Delete(procTP);
				return true;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return false;
			}
		}

		private static ApiRowAdapter<ProcTP> GetRowAdapter() {
			return new ApiRowAdapter<ProcTP>(ApiRowTables.Get<ProcTP>(),TreatPlanCalls.GetSession);
		}

		internal static void TakeStored(TreatPlan treatPlan,TreatPlan treatPlanStored) {
			foreach(FieldInfo fieldInfo in _arrayFields) {
				fieldInfo.SetValue(treatPlan,fieldInfo.GetValue(treatPlanStored));
			}
		}
		#endregion Saved plans

		#region Database maintenance
		///<summary>Whether a check of Database Maintenance that writes these tables goes to the API. A check that only counts reads the database, as before.</summary>
		public static bool IsMaintenanceRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && TreatPlanCalls.IsOn();
		}

		///<summary>runTreatPlansMaintenanceCheck in Fix mode: the program's log text as the API answers it, or, when the API cannot run it, a line that says so.</summary>
		public static string RunMaintenance(string checkName,bool verbose) {
			try {
				return TreatPlanCalls.Save<RunTreatPlansMaintenanceCheckResponse>(new object(),ApiOperations.RunTreatPlansMaintenanceCheck,
					new JsonObject { ["Check"]=checkName,["Mode"]=nameof(DbmMode.Fix),["Verbose"]=verbose },timeout:_timeoutMany).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TP: "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance","not fixed:")+" "+ex.Message+"\r\n";
			}
		}
		#endregion Database maintenance
	}
}
