// MA-ROUTE-PROC (docs/specs/api-procedures.md, 4.1 to 4.3): the saves of procedures through the OpenPMS API: Edit Procedure's (saveProcedure), new ones
// (createProcedures), several at once (changeProcedureStatuses, updateProcedures, discountProcedures, updateTreatPlanFees) and the deletes. The API
// makes every check first, writes the claim procedures, adjustments, payments, notes, recalls and appointments that go with a save, computes the
// estimates, and writes the security log. A caller writes and computes none of that again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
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
		///<summary>The version of ProcedureOld, when the API brought it; "": it is read before the save.</summary>
		public string ETagShown { get; set; }="";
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
		///<summary>Do Not Bill to Ins as the person left it, null when they did not click it: its estimates follow, also when the procedure's own mark was so
		///already.</summary>
		public bool? NoBillIns { get; set; }
		///<summary>Whose note and signature it is, null for the signed-in user (Change User).</summary>
		public ApiSigner? Signer { get; set; }
		///<summary>LINGUAL-V: whether the L of its surfaces is a Class V (L5), null when the mark stays as it is. The API keeps the mark, in proclingualclassv.</summary>
		public bool? IsLingualClassV { get; set; }
		///<summary>With a procedure that is stored after its window closed (a quick charge of several): the window's people, whom whoever stores it signs out.</summary>
		public ApiSigners? Signers { get; set; }
		///<summary>With a new procedure: a pad's or digital signature, made with the key its note will have (Note is sent with it, changed or not). It is stored with the note, or nothing is.</summary>
		public ProcNoteSignatureMade? SignatureMade { get; set; }
		///<summary>Who enters a new procedure (ProcedureSources), null for the chart.</summary>
		public string? Source { get; set; }
		///<summary>With ProcedureSources.SalesTax: the completed procedures taxed.</summary>
		public List<long>? SalesTaxProcNums { get; set; }
		///<summary>Canada: the two lab fee boxes when the user changed one, 0 for an empty one; null when they did not. The API changes, makes, attaches or takes away the lab
		///procedures with the save.</summary>
		public List<decimal>? LabFees { get; set; }

		public ProcedureSave(Procedure procedure,Procedure procedureOld) {
			Procedure=procedure;
			ProcedureOld=procedureOld;
		}
	}

	///<summary>createProcedures' and changeProcedureStatuses' Source: who enters them, with which the API writes that place's own log line and follows its own rules.
	///</summary>
	public static class ProcedureSources {
		///<summary>The quick add of Edit Appointment, and an appointment type's.</summary>
		public const string Appointment="Appointment";
		public const string TreatmentPlan="TreatmentPlan";
		public const string Dictation="Dictation";
		public const string QuickCharge="QuickCharge";
		public const string SalesTax="SalesTax";
		public const string Screening="Screening";
		public const string RepeatingCharge="RepeatingCharge";
		///<summary>The monthly procedure of Ortho Auto Claims, completed and without a fee.</summary>
		public const string OrthoAuto="OrthoAuto";
	}

	///<summary>What became of the procedures of one click of the chart.</summary>
	public sealed class ProceduresEntered {
		public List<Procedure> Entered { get; }=new List<Procedure>();
		///<summary>Of a code the practice requires, which the user did not take: Edit Procedure opens on them.</summary>
		public List<Procedure> Declined { get; }=new List<Procedure>();
		public List<(Procedure procedure,ApiException apiException)> Refused { get; }=new List<(Procedure,ApiException)>();
		///<summary>The multi-visit groups were made with them.</summary>
		public bool IsGrouped { get; internal set; }
	}

	public static class ProcedureSaves {
		///<summary>The ProcNum of a new procedure while its Edit Procedure window is open: nothing is stored before its save, and no row has this number (0 has: a
		///claim's totals, a payment on no procedure).</summary>
		public const long PROCNUM_UNSAVED=-1;
		private const string IS_LINGUAL_CLASS_V="IsLingualClassV";
		///<summary>What a save never sends: whose the procedure is, a lab's parent and the appointments are changed by other operations (the API takes a deleted
		///appointment off by itself), and the CPOE mark is the API's.</summary>
		private static readonly string[] _arrayColumnsNotSent=new[] { "PatNum","ProcNumLab","AptNum","PlannedAptNum","IsCpoe" };
		///<summary>What the API takes of the monthly procedure of Ortho Auto Claims; nothing else goes on its row, and no fee.</summary>
		private static readonly string[] _arrayColumnsOrthoAuto=new[] { "CodeNum","ProcStatus","ProcDate","ProvNum","ClinicNum" };
		private static readonly FieldInfo[] _arrayFields=ApiRowTable.GetDbFields(typeof(Procedure)).Where(x => x.Name!=nameof(Procedure.OldCode)).ToArray();

		#region Edit Procedure
		///<summary>Saves an existing procedure as Edit Procedure does, in one call, and puts what is stored into its columns. funcAsk puts a question of the API to
		///the user. Throws ApiPreconditionFailedException when someone else changed what this save changes, or the procedure's status or code, since the window
		///opened; ApiConfirmDeclinedException when the user stopped it. Nothing is saved then.</summary>
		public static void Save(ProcedureSave procedureSave,Func<ApiQuestion,string?>? funcAsk) {
			Procedure procedure=procedureSave.Procedure;
			JsonObject jsonObjectChanges=GetChanges(procedure,procedureSave.ProcedureOld);
			if(jsonObjectChanges.ContainsKey(nameof(Procedure.ProcStatus)) && procedure.ProcStatus==ProcStat.C) {
				//The date in the window's box is the one it was completed on, also when it is the stored one: the API takes its own when none is sent.
				ApiRowField apiRowField=ApiRowTables.Get<Procedure>().Fields.First(x => x.Column.Name==nameof(Procedure.ProcDate));
				jsonObjectChanges[nameof(Procedure.ProcDate)]=ApiRowValues.ToSend(ApiRowTables.Get<Procedure>(),apiRowField,procedure);
			}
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
				IsLocked=ToTrue(procedure.IsLocked && !procedureSave.ProcedureOld.IsLocked),
				NoBillIns=procedureSave.NoBillIns,
				LabFees=procedureSave.LabFees,
				Answers=procedureSave.Answers.Count==0 ? null : procedureSave.Answers,
			};
			JsonObject body=ProcedureCalls.ToBody(saveProcedureRequest);
			if(procedureSave.NoBillIns!=null) {
				jsonObjectChanges.Remove(nameof(Procedure.NoBillIns));//the click says it
			}
			if(jsonObjectChanges.Count>0) {
				body["Procedure"]=jsonObjectChanges;
			}
			if(procedureSave.IsLingualClassV!=null) {//no column of the procedure's row, so not among the changes that are compared
				JsonObject jsonObjectProcedure=jsonObjectChanges.DeepClone().AsObject();
				jsonObjectProcedure[IS_LINGUAL_CLASS_V]=procedureSave.IsLingualClassV.Value;
				body["Procedure"]=jsonObjectProcedure;
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(procedure,ApiOperations.SaveProcedure,body,funcAsk,
				ProcedureCalls.Path("ProcNum",procedure.ProcNum),() => ReadETag(procedure,procedureSave.ProcedureOld,jsonObjectChanges),
				apiSigner:procedureSave.Signer,eTagShown:procedureSave.ETagShown);
			TakeStored(procedure,apiResponse.Value!,ApiOperations.SaveProcedure.OperationId);
			AfterStatusesChanged(new List<(Procedure,ProcStat)> { (procedure,procedureSave.ProcedureOld.ProcStatus) });
		}

		///<summary>Fields that the window fills together: when one was changed, all are as the window has them.</summary>
		private static readonly string[][] _arrayColumnsTogether=new[] {
			new[] { nameof(Procedure.Surf),nameof(Procedure.ToothNum),nameof(Procedure.ToothRange) },
			new[] { nameof(Procedure.DiagnosticCode),nameof(Procedure.DiagnosticCode2),nameof(Procedure.DiagnosticCode3),nameof(Procedure.DiagnosticCode4),nameof(Procedure.IcdVersion) },
			new[] { nameof(Procedure.ProvOrderOverride),nameof(Procedure.OrderingReferralNum) },
			new[] { nameof(Procedure.Prosthesis),nameof(Procedure.DateOriginalProsth),nameof(Procedure.IsDateProsthEst) },
		};
		///<summary>What follows from the code: with another code the window's values are meant.</summary>
		private static readonly string[] _arrayColumnsOfCode=new[] { nameof(Procedure.Surf),nameof(Procedure.ToothNum),nameof(Procedure.ToothRange),nameof(Procedure.Prosthesis),nameof(Procedure.DateOriginalProsth),
			nameof(Procedure.IsDateProsthEst) };

		///<summary>Puts back what is stored where Edit Procedure tidied it by itself and nobody changed it: a surface of a code that takes none, seconds of a time, a gap between diagnosis codes. Sent as a change, the API
		///refuses it for a procedure on a claim, or asks a permission for it that the user may not have, and then not even a note could be saved. procedureUntouched: as the window would have saved it without a
		///touch.</summary>
		public static void KeepStored(Procedure procedure,Procedure procedureOld,Procedure procedureUntouched) {
			List<ApiRowField> listFields=ApiRowTables.Get<Procedure>().Fields.Where(x => IsSent(x,ApiRowUse.Update)).ToList();
			bool IsSame(ApiRowField apiRowField,Procedure procedure1,Procedure procedure2) {
				return ApiRowValues.AreEqual(apiRowField,ApiRowValues.FromField(apiRowField,procedure1),ApiRowValues.FromField(apiRowField,procedure2));
			}
			HashSet<string> hashSetTouched=listFields.Where(x => !IsSame(x,procedure,procedureUntouched)).Select(x => x.Column.Name).ToHashSet(StringComparer.Ordinal);
			foreach(string[] arrayColumns in _arrayColumnsTogether.Where(x => x.Any(hashSetTouched.Contains)).ToList()) {
				hashSetTouched.UnionWith(arrayColumns);
			}
			if(procedure.CodeNum!=procedureOld.CodeNum) {
				hashSetTouched.UnionWith(_arrayColumnsOfCode);
			}
			foreach(ApiRowField apiRowField in listFields.Where(x => !hashSetTouched.Contains(x.Column.Name) && !IsSame(x,procedure,procedureOld))) {
				apiRowField.FieldInfo.SetValue(procedure,apiRowField.FieldInfo.GetValue(procedureOld));
			}
		}

		///<summary>Saves what differs between the two rows and nothing else: a window of another area that also keeps a value on the procedure (Edit Claim's place of
		///service). A question of the API stops it.</summary>
		public static void SaveFields(Procedure procedure,Procedure procedureOld) {
			if(GetChanges(procedure,procedureOld).Count>0) {
				Save(new ProcedureSave(procedure,procedureOld),null);
			}
		}

		///<summary>The procedure's own Do Not Bill to Ins mark, cleared because an estimate of it is billed again. Its other estimates keep theirs, and nothing is computed.
		///</summary>
		public static void ClearNoBillIns(Procedure procedure) {
			JsonObject body=new JsonObject { ["NoBillIns"]=false,["IsNoBillInsOwnOnly"]=true };
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(procedure,ApiOperations.SaveProcedure,body,null,ProcedureCalls.Path("ProcNum",procedure.ProcNum),
				() => ReadETag(procedure,procedure,new JsonObject()));
			TakeStored(procedure,apiResponse.Value!,ApiOperations.SaveProcedure.OperationId);
		}

		///<summary>Saves the new procedure of an Edit Procedure window, of which nothing is stored yet (PROCNUM_UNSAVED); its number and columns are put into
		///it.</summary>
		public static void Create(ProcedureSave procedureSave,Func<ApiQuestion,string?>? funcAsk) {
			Procedure procedure=procedureSave.Procedure;
			JsonObject body=new JsonObject { ["PatNum"]=procedure.PatNum,["Entries"]=new JsonArray(MakeEntry(procedureSave)),["Edited"]=MakeEdited(procedureSave) };
			if(procedureSave.TreatPlanNums.Count>0) {
				body["TreatPlanNums"]=ToArray(procedureSave.TreatPlanNums);
			}
			if(procedureSave.Source!=null) {
				body["Source"]=procedureSave.Source;
			}
			if(procedureSave.SalesTaxProcNums!=null) {
				body["SalesTaxProcNums"]=ToArray(procedureSave.SalesTaxProcNums);
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(procedure,ApiOperations.CreateProcedures,body,funcAsk,isCreating:true,
				apiSigner:procedureSave.Signer,funcTextOfClick:procedureSave.Source==ProcedureSources.QuickCharge || procedureSave.Source==ProcedureSources.SalesTax
					? MakeTextOfClick(new List<Procedure> { procedure }) : null,funcIsThere:AreThere);
			TakeStored(procedure,GetItems(apiResponse.Value!,ApiOperations.CreateProcedures.OperationId,1)[0],ApiOperations.CreateProcedures.OperationId);
			AfterStatusesChanged(new List<(Procedure,ProcStat)> { (procedure,ProcStat.D) });
		}

		private static JsonObject MakeEntry(ProcedureSave procedureSave) {
			JsonObject jsonObjectEntry=ToEntry(procedureSave.Procedure);
			if(!string.IsNullOrEmpty(procedureSave.Note)) {
				jsonObjectEntry["Note"]=procedureSave.Note;
			}
			if(procedureSave.IsLingualClassV==true) {
				jsonObjectEntry[IS_LINGUAL_CLASS_V]=true;
			}
			return jsonObjectEntry;
		}

		private static JsonObject MakeEdited(ProcedureSave procedureSave) {
			Procedure procedure=procedureSave.Procedure;
			return ProcedureCalls.ToBody(new ProcedureEntryEdited {
				ProvNumOpened=procedureSave.ProcedureOld.ProvNum!=procedure.ProvNum && procedureSave.ProcedureOld.ProvNum>0 ? procedureSave.ProcedureOld.ProvNum : (long?)null,
				Signature=procedureSave.Signature,
				DeviceSignature=procedureSave.SignatureMade==null ? null
					: new ProcNoteDeviceSignature { Signature=procedureSave.SignatureMade.Signature,SigIsTopaz=procedureSave.SignatureMade.IsTopaz },
				ExpectedKeyText=procedureSave.SignatureMade?.GetExpectedKeyText(),
				IsQuickAdd=ToTrue(procedureSave.IsQuickAdd),
				IsLocked=ToTrue(procedure.IsLocked),
				NoBillIns=procedureSave.NoBillIns,
				LabFees=procedureSave.LabFees,
				Answers=procedureSave.Answers.Count==0 ? null : procedureSave.Answers,
			});
		}

		///<summary>The codes of one quick charge of the account, each checked by its own Edit Procedure window: one request, so that the Audit Trail has one line that names them
		///all, also when the user was changed in some of the windows. A question the user does not answer leaves its procedure out, and so does a refusal, which names the entry it is about: the others go again in one request. All
		///are checked before the first is stored, so a refusal has stored nothing. One that names no entry is of them all. Throws when the API cannot be reached for several.</summary>
		public static ProceduresEntered CreateQuickCharges(List<ProcedureSave> listProcedureSaves,Func<ApiQuestion,Procedure,string?> funcAsk) {
			ProceduresEntered proceduresEntered=new ProceduresEntered();
			//One request takes so many people: those of any more go by themselves.
			List<long> listUserNumsTogether=GetSigners(listProcedureSaves).Take(ApiSigner.MAX_SEVERAL).Select(x => x.UserNum).ToList();
			List<ProcedureSave> listLeft=listProcedureSaves.FindAll(x => x.Signer==null || listUserNumsTogether.Contains(x.Signer.UserNum));
			foreach(ProcedureSave procedureSave in listProcedureSaves.Except(listLeft).ToList()) {
				ProceduresEntered proceduresEnteredAlone;
				try {
					proceduresEnteredAlone=CreateQuickCharges(new List<ProcedureSave> { procedureSave },funcAsk);
				}
				catch(SetupLists.ApiConfirmDeclinedException) when(proceduresEntered.Entered.Count>0 || proceduresEntered.Refused.Count>0) {//Cancel at the question whether it is the same click: what was entered shows
					return proceduresEntered;
				}
				proceduresEntered.Entered.AddRange(proceduresEnteredAlone.Entered);
				proceduresEntered.Declined.AddRange(proceduresEnteredAlone.Declined);
				proceduresEntered.Refused.AddRange(proceduresEnteredAlone.Refused);
			}
			while(listLeft.Count>0) {
				List<Procedure> listProcedures=listLeft.ConvertAll(x => x.Procedure);
				int entryDeclined=-1;
				string? Ask(ApiQuestion apiQuestion) {
					int entry=Math.Min(Math.Max(apiQuestion.Entry,0),listLeft.Count-1);
					string? answer=funcAsk(apiQuestion,listLeft[entry].Procedure);
					if(!ProcedureCalls.IsGoingOn(apiQuestion,answer) && apiQuestion.Code!=Ledger.EnteredAgain.CodeEnteredAgain) {//that one is about the whole click
						entryDeclined=entry;
					}
					return answer;
				}
				try {
					if(listLeft.Count==1) {
						listLeft[0].Source=ProcedureSources.QuickCharge;
						Create(listLeft[0],Ask);
					}
					else {
						CreateTogether(listProcedureSaves,listLeft,Ask);
					}
					proceduresEntered.Entered.AddRange(listProcedures);
					break;
				}
				catch(SetupLists.ApiConfirmDeclinedException ex) when((entryDeclined>=0 || listLeft.Count==1) && ex.Code!=Ledger.EnteredAgain.CodeEnteredAgain) {
					int entry=Math.Max(entryDeclined,0);
					proceduresEntered.Declined.Add(listProcedures[entry]);
					listLeft.RemoveAt(entry);
				}
				catch(SetupLists.ApiConfirmDeclinedException ex) when(ex.Code==Ledger.EnteredAgain.CodeEnteredAgain
					&& (proceduresEntered.Entered.Count>0 || proceduresEntered.Refused.Count>0))
				{
					break;//what became of those that went alone shows
				}
				catch(ApiException ex) when(proceduresEntered.Entered.Count>0 && !IsRefusal(ex) && !(ex is SetupLists.ApiConfirmDeclinedException)) {//no answer: the same
					proceduresEntered.Refused.AddRange(listProcedures.Select(x => (x,ex)));
					break;
				}
				catch(ApiException ex) when((IsRefusal(ex) || listLeft.Count==1) && ex.Code!=Ledger.EnteredAgain.CodeEnteredAgain) {
					int entry=listLeft.Count==1 ? 0 : ex.Entry;
					if(entry<0 || entry>=listLeft.Count) {
						proceduresEntered.Refused.AddRange(listProcedures.Select(x => (x,ex)));
						break;
					}
					proceduresEntered.Refused.Add((listProcedures[entry],ex));
					listLeft.RemoveAt(entry);
				}
			}
			return proceduresEntered;
		}

		///<summary>Several quick charges in one request. saved: what its Idempotency-Key is kept with while no answer came.</summary>
		private static void CreateTogether(object saved,List<ProcedureSave> listProcedureSaves,Func<ApiQuestion,string?> funcAsk) {
			List<Procedure> listProcedures=listProcedureSaves.ConvertAll(x => x.Procedure);
			JsonObject body=new JsonObject { ["PatNum"]=listProcedures[0].PatNum,["Source"]=ProcedureSources.QuickCharge,
				["Entries"]=new JsonArray(listProcedureSaves.Select(x => (JsonNode?)MakeEntry(x)).ToArray()),
				["EditedEntries"]=new JsonArray(listProcedureSaves.Select(x => (JsonNode?)MakeEdited(x)).ToArray()) };
			List<ApiSigner> listSigners=GetSigners(listProcedureSaves);
			if(listSigners.Count>0) {//then every entry says whose it is, the signed-in user's too; the header has nobody whom none names
				long userNum=ProcedureCalls.GetSession().UserNum;
				for(int i=0;i<listProcedureSaves.Count;i++) {
					body["EditedEntries"]![i]![nameof(ProcedureEntryEdited.SignerUserNum)]=listProcedureSaves[i].Signer?.UserNum??userNum;
				}
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(saved,ApiOperations.CreateProcedures,body,funcAsk,isCreating:true,listSigners:listSigners,
				funcTextOfClick:MakeTextOfClick(listProcedures),funcIsThere:AreThere);
			List<JsonObject> listItems=GetItems(apiResponse.Value!,ApiOperations.CreateProcedures.OperationId,listProcedureSaves.Count);
			for(int i=0;i<listProcedures.Count;i++) {
				TakeStored(listProcedures[i],listItems[i],ApiOperations.CreateProcedures.OperationId);
			}
			AfterStatusesChanged(listProcedures.Select(x => (x,ProcStat.D)).ToList());
		}

		///<summary>The people other than the signed-in user who sign these, each once: one who was changed to in several windows has a session of each.</summary>
		private static List<ApiSigner> GetSigners(List<ProcedureSave> listProcedureSaves) {
			return listProcedureSaves.Where(x => x.Signer!=null).Select(x => x.Signer!).GroupBy(x => x.UserNum).Select(x => x.Last()).ToList();
		}

		///<summary>The API said no, to what was sent: it is there, and another request can be taken.</summary>
		private static bool IsRefusal(ApiException apiException) {
			return !(apiException is SetupLists.ApiConfirmDeclinedException) && apiException.Status>=400 && apiException.Status<500 && apiException.Status!=401
				&& apiException.Status!=429 && !apiException.IsSaveInDoubt && !apiException.IsRecordBusy;//busy: the patient's others would wait as long, one after the other
		}

		///<summary>Stores the new procedure of an open Edit Procedure window before its Save, for what needs its number (a referral, an estimate, an adjustment): as a planned
		///draft, until the Save says what it is. procedure gets its number and what the API alone fills in, and keeps everything else the window has. Returns it as stored,
		///which the window's Save compares with. The window's Cancel takes it back (CancelStored). No code is suggested: that is asked at the Save.</summary>
		public static Procedure StoreNew(Procedure procedure,List<long> listTreatPlanNums) {
			Procedure procedureStored=procedure.Copy();
			procedureStored.ProcStatus=ProcStat.TP;
			procedureStored.Note="";
			procedureStored.IsLocked=false;
			JsonObject jsonObjectEntry=ToEntry(procedureStored);
			jsonObjectEntry.Remove(nameof(Procedure.ProcFee));//the plan's fee; the window's goes with its Save
			JsonObject body=new JsonObject { ["PatNum"]=procedure.PatNum,["Entries"]=new JsonArray(jsonObjectEntry),["IsDraft"]=true };
			if(listTreatPlanNums.Count>0) {
				body["TreatPlanNums"]=ToArray(listTreatPlanNums);
			}
			string operationId=ApiOperations.CreateProcedures.OperationId;
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(procedure,ApiOperations.CreateProcedures,body,isCreating:true);
			TakeStored(procedureStored,GetItems(apiResponse.Value!,operationId,1)[0],operationId);
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Procedure>().Fields.Where(x => !IsSent(x,ApiRowUse.Update))) {
				FieldInfo fieldInfo=_arrayFields.First(x => x.Name==apiRowField.Column.Name);
				fieldInfo.SetValue(procedure,fieldInfo.GetValue(procedureStored));
			}
			return procedureStored;
		}

		///<summary>Cancel in the window of a procedure that StoreNew stored: it is taken back, with its estimates and the adjustments made on it, without a permission or a line in
		///the Audit Trail.</summary>
		public static void CancelStored(Procedure procedureStored) {
			ProcedureCalls.Save<ApiEmpty>(procedureStored,ApiOperations.CancelNewProcedure,null,null,ProcedureCalls.Path("ProcNum",procedureStored.ProcNum));
			RefreshMultiVisits();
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
		///<summary>READS-TP: whether a new procedure goes with only what was typed or chosen, so that nobody reads the coverage and the fees for it: the provider, the clinic, the place of service, the site, the medical
		///and diagnostic codes and the fee are then the API's to fill in, by the rule of ChartModules.SetFieldsForEntry. apiAreaRead: the area whose reading brings the screen that asks. Only to an API that says that it fills
		///them in so (FeatureDefaults): one that does not would store another provider or fee, and nobody would be told. Without it the program works them out and sends them all.</summary>
		public static bool IsLeftToApi(ApiArea apiAreaRead) {
			return ProceduresArea.IsOn() && ApiRouting.IsReadInThisBuild(apiAreaRead) && IsDefaultsServed();
		}

		///<summary>Listed on ProceduresArea.ResourcePath by an API that fills in what an entry of createProcedures leaves out as lookupFee works it out, which gives what tests/BTPTests/ProcedureEntryCases.json expects.</summary>
		public const string FeatureDefaults="NewProcedureDefaults";

		///<summary>Tests only: answers IsDefaultsServed instead of the capabilities.</summary>
		public static Func<bool>? FuncIsDefaultsServedOverride { get; set; }

		///<summary>What the capabilities said last. One entry asks several times, from the click to the save: a session that ends between them must not turn an entry with only what was typed into a whole one with a
		///fee of 0.</summary>
		private static volatile bool _isDefaultsServedLast;

		///<summary>By the capabilities that the session read: nothing is sent. False until some are known.</summary>
		public static bool IsDefaultsServed() {
			if(FuncIsDefaultsServedOverride!=null) {
				return FuncIsDefaultsServedOverride();
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			if(systemCapabilities!=null) {
				_isDefaultsServedLast=IsDefaultsServed(systemCapabilities);
			}
			return _isDefaultsServedLast;
		}

		public static bool IsDefaultsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ProceduresArea.ResourcePath,FeatureDefaults);
		}

		///<summary>For Add and EnterClick: the columns that every entry has (code, tooth, surface, range, dates, priority, status), and those of arrayAlso, which the user chose or the window shows: a column not named is
		///left out, so that a fee of 0 that was typed is still sent when ProcFee is named. Quantity is one of them only when named; the API takes 1.</summary>
		public static string[] GetColumnsTyped(params string[] arrayAlso) {
			return new[] { nameof(Procedure.CodeNum),nameof(Procedure.ToothNum),nameof(Procedure.Surf),nameof(Procedure.ToothRange),nameof(Procedure.DateTP),nameof(Procedure.ProcDate),nameof(Procedure.Priority),
				nameof(Procedure.ProcStatus) }.Concat(arrayAlso).ToArray();
		}

		///<summary>Adds procedures as one click of the chart or of the Treatment Plan module's Add Procedures does. Each row holds what was entered and the
		///program's defaults (its provider, fee, place of service, ...), its Note the first note; its ProcNum and columns are set to what is stored.
		///listMultiVisitGroups: groups of places in listProcedures. source: who enters them (ProcedureSources), null for the chart.
		///dateAppt: with ProcedureSources.Appointment, the day of the appointment. listTeethSelected: the chart's, which the Audit Trail names for a completed one; null for each
		///procedure's own. listLingualClassV: those of listProcedures whose L is a Class V (L5). arrayColumnsTyped (GetColumnsTyped): only these columns are sent, and the API fills in the
		///others; null: every column of the row. funcAskAgain: asked whether it is the same click as one that got no answer (ProcedureCalls.Save), null for funcAsk.</summary>
		public static void Add(long patNum,List<Procedure> listProcedures,List<long>? listTreatPlanNums,List<List<int>>? listMultiVisitGroups,string? source,
			Func<ApiQuestion,string?>? funcAsk,DateTime dateAppt=default(DateTime),List<string>? listTeethSelected=null,List<Procedure>? listLingualClassV=null,string[]? arrayColumnsTyped=null,
			Func<ApiQuestion,string?>? funcAskAgain=null)
		{
			if(listProcedures.Count==0) {
				return;
			}
			JsonArray jsonArrayEntries=new JsonArray();
			foreach(Procedure procedure in listProcedures) {
				JsonObject jsonObjectEntry=ToEntry(procedure);
				if(arrayColumnsTyped!=null) {
					foreach(string column in jsonObjectEntry.Select(x => x.Key).Except(arrayColumnsTyped).ToList()) {
						jsonObjectEntry.Remove(column);
					}
				}
				if(!string.IsNullOrEmpty(procedure.Note)) {
					jsonObjectEntry["Note"]=procedure.Note;
				}
				if(listLingualClassV!=null && listLingualClassV.Contains(procedure)) {
					jsonObjectEntry[IS_LINGUAL_CLASS_V]=true;
				}
				jsonArrayEntries.Add((JsonNode)jsonObjectEntry);
			}
			JsonObject body=new JsonObject { ["PatNum"]=patNum,["Entries"]=jsonArrayEntries };
			if(source!=null) {
				body["Source"]=source;
			}
			if(dateAppt.Year>1880) {
				body["AptDate"]=dateAppt.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			if(listTeethSelected!=null && listProcedures.Exists(x => x.ProcStatus==ProcStat.C)) {
				body["TeethSelected"]=new JsonArray(listTeethSelected.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			}
			if(listTreatPlanNums!=null && listTreatPlanNums.Count>0) {
				body["TreatPlanNums"]=ToArray(listTreatPlanNums);
			}
			if(listMultiVisitGroups!=null && listMultiVisitGroups.Count>0) {
				body["MultiVisitGroups"]=new JsonArray(listMultiVisitGroups.Select(x => (JsonNode?)new JsonArray(x.Select(y => (JsonNode?)JsonValue.Create(y)).ToArray())).ToArray());
			}
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(listProcedures,ApiOperations.CreateProcedures,body,funcAsk,isCreating:true,funcTextOfClick:MakeTextOfClick(listProcedures),
				funcIsThere:AreThere,funcAskAgain:funcAskAgain);
			List<JsonObject> listItems=GetItems(apiResponse.Value!,ApiOperations.CreateProcedures.OperationId,listProcedures.Count);
			for(int i=0;i<listProcedures.Count;i++) {
				TakeStored(listProcedures[i],listItems[i],ApiOperations.CreateProcedures.OperationId);
			}
			AfterStatusesChanged(listProcedures.Select(x => (x,ProcStat.D)).ToList(),listMultiVisitGroups!=null && listMultiVisitGroups.Count>0);
		}

		///<summary>The procedures of one click of the chart, as the program enters them: one that is refused does not keep the others out. They go in one request; refused as a
		///whole, each goes alone, so that the refusal is of the right one. funcGetGroups: the multi-visit groups of the procedures given, null for none; groups go only with
		///the one request. funcAsk: puts a question about a procedure to the user, null for the answer to stop: a declined auto code leaves that procedure out. Throws when
		///the one request got no answer; when the API goes away later, those not entered yet are among the refused. listLingualClassV, arrayColumnsTyped: as for Add.</summary>
		public static ProceduresEntered EnterClick(long patNum,List<Procedure> listProcedures,List<long>? listTreatPlanNums,Func<List<Procedure>,List<List<int>>?> funcGetGroups,
			Func<ApiQuestion,Procedure,string?> funcAsk,List<string>? listTeethSelected=null,List<Procedure>? listLingualClassV=null,string[]? arrayColumnsTyped=null)
		{
			ProceduresEntered proceduresEntered=new ProceduresEntered();
			List<Procedure> listLeft=listProcedures.ToList();
			while(listLeft.Count>0) {
				int entryDeclined=-1;
				List<List<int>>? listGroups=proceduresEntered.Declined.Count==0 ? funcGetGroups(listLeft) : null;
				try {
					Add(patNum,listLeft,listTreatPlanNums,listGroups,null,apiQuestion => {
						int entry=Math.Min(Math.Max(apiQuestion.Entry,0),listLeft.Count-1);
						string? answer=funcAsk(apiQuestion,listLeft[entry]);
						if(answer==null && apiQuestion.Code==ProcedureCalls.CodeAutoCode) {
							entryDeclined=entry;
						}
						return answer;
					},listTeethSelected:listTeethSelected,listLingualClassV:listLingualClassV,arrayColumnsTyped:arrayColumnsTyped);
					proceduresEntered.Entered.AddRange(listLeft);
					proceduresEntered.IsGrouped=listGroups!=null && listGroups.Count>0;
					return proceduresEntered;
				}
				catch(SetupLists.ApiConfirmDeclinedException) when(entryDeclined>=0) {
					proceduresEntered.Declined.Add(listLeft[entryDeclined]);
					listLeft.RemoveAt(entryDeclined);
				}
				catch(ApiException ex) when(ex.Code==Ledger.MoneySaves.CodeDeletedSince) {//of the same click before, which staff said this one is: none is entered by itself now
					throw;
				}
				catch(ApiException ex) when(IsRefusal(ex)) {
					if(listLeft.Count==1) {
						proceduresEntered.Refused.Add((listLeft[0],ex));
						return proceduresEntered;
					}
					break;
				}
			}
			for(int i=0;i<listLeft.Count;i++) {
				Procedure procedure=listLeft[i];
				try {
					Add(patNum,new List<Procedure> { procedure },listTreatPlanNums,null,null,x => funcAsk(x,procedure),listTeethSelected:listTeethSelected,listLingualClassV:listLingualClassV,
						arrayColumnsTyped:arrayColumnsTyped);
					proceduresEntered.Entered.Add(procedure);
				}
				catch(SetupLists.ApiConfirmDeclinedException ex) when(ex.Code==Ledger.EnteredAgain.CodeEnteredAgain) {//Cancel at the question whether it is the same click as before
					if(proceduresEntered.Entered.Count==0 && proceduresEntered.Refused.Count==0) {
						throw;//nothing of this one is entered
					}
					return proceduresEntered;//what was entered before it shows; this one and those after it are left out
				}
				catch(SetupLists.ApiConfirmDeclinedException ex) {
					if(ex.Question?.Code==ProcedureCalls.CodeAutoCode || (ex.InnerException as ApiException)?.Question?.Code==ProcedureCalls.CodeAutoCode) {
						proceduresEntered.Declined.Add(procedure);
					}
				}
				catch(ApiException ex) {
					proceduresEntered.Refused.Add((procedure,ex));
					if(ex.Status==0 || ex.Status>=500 || ex.Status==401 || ex.IsRecordBusy) {//away, or the patient is being saved by someone else: neither can the others be entered
						proceduresEntered.Refused.AddRange(listLeft.Skip(i+1).Select(x => (x,ex)));
						break;
					}
				}
			}
			return proceduresEntered;
		}

		///<summary>The refusals of a click for the user: each reason once, with the procedures it is of, by code and tooth.</summary>
		public static string GetTextRefused(List<(Procedure procedure,ApiException apiException)> listRefused) {
			return string.Join("\r\n\r\n",listRefused.GroupBy(x => ProcedureCalls.GetUserText(x.apiException),StringComparer.Ordinal).Where(x => x.Key!="")
				.Select(x => Lans.g("Procedures","Not entered:")+" "+string.Join(", ",x.Select(y => GetNameEntered(y.procedure.CodeNum,y.procedure.ToothNum,y.procedure.Surf)))+"\r\n"+x.Key));
		}

		///<summary>What staff read of a click that got no answer: "The entry of D0120, D1110 for this patient". The names are made when they are asked; what they are made of is taken now, as the rows can change.</summary>
		private static Func<string> MakeTextOfClick(List<Procedure> listProcedures) {
			const int NAMES_MAX=6;
			List<(long codeNum,string toothNum,string surf)> listEntered=listProcedures.Take(NAMES_MAX).Select(x => (x.CodeNum,x.ToothNum,x.Surf)).ToList();
			bool isMore=listProcedures.Count>NAMES_MAX;
			return () => {
				List<string> listNames=new List<string>();
				try {
					listNames=listEntered.Select(x => GetNameEntered(x.codeNum,x.toothNum,x.surf)).Where(x => x!="").ToList();
				}
				catch(Exception ex) when(ex is ApiException || ex is System.Data.Common.DbException) {//the list of codes can't be read now: the question is asked all the same
					ApiLog.Write("The names of the procedures of an unanswered entry were not read: "+ex.GetType().Name);
				}
				return listNames.Count==0 ? Lans.g("EnteredAgain","The entry of procedures for this patient")
					: string.Format(Lans.g("EnteredAgain","The entry of {0} for this patient"),string.Join(", ",listNames)+(isMore ? ", ..." : ""));
			};
		}

		///<summary>Whether all procedures of an answer of createProcedures are there still, and not deleted.</summary>
		private static bool AreThere(JsonObject jsonObjectAnswer) {
			return (jsonObjectAnswer["Items"] as JsonArray??new JsonArray()).All(x => IsThere(SetupLists.SetupListsApi.GetLong(x?["ProcNum"])));
		}

		internal static bool IsThere(long procNum) {
			return (string?)ProcedureCalls.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.GetProcedure) { PathValues=SetupLists.SetupListCalls.Path("ProcNum",procNum) }).Value!["ProcStatus"]
				!=nameof(ProcStat.D);
		}

		///<summary>A code that is not known on this computer is left out.</summary>
		private static string GetNameEntered(long codeNum,string toothNum,string surf) {
			return (ProcedureCodes.GetStringProcCode(codeNum,doThrowIfMissing:false)
				+(string.IsNullOrEmpty(toothNum) ? "" : " #"+Tooth.Display(toothNum)+(string.IsNullOrEmpty(surf) ? "" : " "+surf))).Trim();
		}

		///<summary>Enters a procedure of which the caller sets only some fields, the API the others by its defaults; its ProcNum and columns are set to what is stored. The
		///manual charge of a repeating charge, and a school screening's, which no setting of the chart stops. saved: what its Idempotency-Key is kept with while no answer
		///came, null for the procedure.</summary>
		public static void Enter(Procedure procedure,JsonObject jsonObjectEntry,string source,object? saved=null) {
			JsonObject body=new JsonObject { ["PatNum"]=procedure.PatNum,["Entries"]=new JsonArray(jsonObjectEntry),["Source"]=source };
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Save<JsonObject>(saved??procedure,ApiOperations.CreateProcedures,body,isCreating:true);
			TakeStored(procedure,GetItems(apiResponse.Value!,ApiOperations.CreateProcedures.OperationId,1)[0],ApiOperations.CreateProcedures.OperationId);
			AfterStatusesChanged(new List<(Procedure,ProcStat)> { (procedure,ProcStat.D) });
		}

		///<summary>The manual charge of a repeating charge's window, with every field the window gives it. window: a second click after a lost answer adds none twice.</summary>
		public static void AddRepeatingCharge(object window,Procedure procedure,long repeatChargeNum) {
			JsonObject jsonObjectEntry=ToEntry(procedure);
			jsonObjectEntry["RepeatChargeNum"]=repeatChargeNum;
			Enter(procedure,jsonObjectEntry,ProcedureSources.RepeatingCharge,window);
		}

		///<summary>The monthly procedure of Ortho Auto Claims (W31): its code, day, provider and clinic. The API stores it without a fee, whatever the fee schedule says. Its estimate comes with its claim (createClaimsFromProcedures), and the window
		///writes the Audit Trail's line when the claim is there.</summary>
		public static void EnterOrthoAuto(Procedure procedure) {
			JsonObject jsonObjectEntry=ToEntry(procedure);
			foreach(string column in jsonObjectEntry.Select(x => x.Key).Except(_arrayColumnsOrthoAuto).ToList()) {
				jsonObjectEntry.Remove(column);
			}
			Enter(procedure,jsonObjectEntry,ProcedureSources.OrthoAuto);
		}
		#endregion Chart entry

		#region Several at once
		///<summary>Set Complete, Set EC and Set EO of the chart. dateEntry: the day of a procedure on no appointment. provNum: the provider they become, 0 to keep
		///theirs. Returns them as stored, in the order given, and what the API left undone.</summary>
		public static (List<Procedure> listProcedures,List<string> listWarnings) ChangeStatuses(List<Procedure> listProcedures,ProcStat procStat,DateTime dateEntry,long provNum,
			Func<ApiQuestion,string?>? funcAsk,string? source=null)
		{
			JsonObject body=new JsonObject { ["ProcNums"]=ToNums(listProcedures),["ProcStatus"]=procStat.ToString() };
			if(dateEntry.Year>1880) {
				body["ProcDate"]=ToDate(dateEntry);
			}
			if(provNum>0) {
				body["ProvNum"]=provNum;
			}
			if(source!=null) {
				body["Source"]=source;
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

		///<summary>What Edit Claim keeps on its procedures, under its own permission: the claim's place of service, or the prosthesis ("I" or "R") with the date of the one
		///before it. The API leaves the prosthesis of a code that is none.</summary>
		public static void EditClaim(List<Procedure> listProcedures,PlaceOfService? placeOfService,string? prosthesis=null,DateTime dateOriginalProsth=default) {
			JsonObject body=new JsonObject { ["ProcNums"]=ToNums(listProcedures),["Source"]="EditClaim" };
			if(placeOfService!=null) {
				body["PlaceService"]=placeOfService.Value.ToString();
			}
			if(prosthesis!=null) {
				body["Prosthesis"]=prosthesis;
				body["DateOriginalProsth"]=dateOriginalProsth.Year>1880 ? ToDate(dateOriginalProsth) : null;
			}
			SendMany(listProcedures,ApiOperations.UpdateProcedures,body,null);
		}

		///<summary>ClaimProsthesis' changes of a claim's procedures: one call for all that get the same. listSaved gets those that were saved, also when a later one throws.
		///</summary>
		public static void EditClaimProsthesis(List<(Procedure procedureNew,Procedure procedureOld)> listChanges,List<(Procedure,Procedure)> listSaved) {
			foreach(IGrouping<(string,DateTime),(Procedure procedureNew,Procedure procedureOld)> grouping in listChanges
				.GroupBy(x => (x.procedureNew.Prosthesis,x.procedureNew.DateOriginalProsth.Date)))
			{
				EditClaim(grouping.Select(x => x.procedureOld).ToList(),null,grouping.Key.Item1,grouping.Key.Item2);
				listSaved.AddRange(grouping);
			}
		}

		///<summary>Edit Claim's place of service, stored before the claim: the save of the claim may mark it as sent, and what is on a sent claim is changed only by who may edit
		///one. listProcedures: those of the claim with another place. funcSaveClaim: false when the claim was not saved, which the user was told: the procedures then have their places
		///back. False also when a place is refused, by an ApiException that is the caller's to show: the claim is not saved then.</summary>
		public static bool SaveClaimWithPlace(List<Procedure> listProcedures,PlaceOfService placeOfService,Func<bool> funcSaveClaim) {
			List<(PlaceOfService placeOfService,List<Procedure> listProcedures)> listBefore=listProcedures.GroupBy(x => x.PlaceService).Select(x => (x.Key,x.ToList())).ToList();
			Procedures.UpdatePlaceServiceOfClaim(listProcedures,placeOfService);
			if(funcSaveClaim()) {
				return true;
			}
			try {
				listBefore.ForEach(x => Procedures.UpdatePlaceServiceOfClaim(x.listProcedures,x.placeOfService));
			}
			catch(ApiException ex) {//the window stays open, and its next save sends the claim's place again
				ApiLog.Write("MA-ROUTE-PROC: a claim was not saved, and its procedures keep the new place of service: "+ex.ToLogLine());
			}
			return false;
		}

		///<summary>Canada: puts lab fees on the procedure they are of. Returns what the API left undone.</summary>
		public static List<string> AttachLabs(long procNum,List<long> listProcNumsLab) {
			return GetWarnings(ProcedureCalls.Save<JsonObject>(new object(),ApiOperations.AttachProcedureLab,new JsonObject { ["ProcNums"]=ToArray(listProcNumsLab) },null,
				ProcedureCalls.Path("ProcNum",procNum)).Value!);
		}

		///<summary>Canada: takes a lab fee off its procedure.</summary>
		public static void DetachLab(long procNumLab) {
			ProcedureCalls.Save<JsonObject>(new object(),ApiOperations.DetachProcedureLab,null,null,ProcedureCalls.Path("ProcNum",procNumLab));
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
			foreach(long[] arrayProcNums in listProcNums.Distinct().Chunk(10000)) {//the most one request takes
				JsonObject body=new JsonObject { ["ProcNums"]=ToArray(arrayProcNums) };
				Rows.ShownRecords.AddETags<OpenPmsDentalBusiness.Procedure>(body,ApiOperations.SetProceduresCpoe,"procedure",arrayProcNums);
				ProcedureCalls.Save<JsonObject>(new object(),ApiOperations.SetProceduresCpoe,body);
			}
		}

		///<summary>The mark Edit Procedure leaves when a provider only looked at a procedure: no user action, so it neither waits nor stops anything.
		///apiSigners: the window's, whose first box says who the provider is; signed out when this is done.</summary>
		public static System.Threading.Tasks.Task MarkCpoeInBackground(long procNum,ApiSigners? apiSigners=null) {
			ApiSession apiSession=ProcedureCalls.GetSession();//of the user signed in now
			return System.Threading.Tasks.Task.Run(() => {
				try {
					//With the line of a procedure flagged by itself, as the program writes it.
					ApiCall apiCall=new ApiCall(ApiOperations.SetProceduresCpoe) { Body=new JsonObject { ["ProcNums"]=new JsonArray(procNum),["Source"]="EditProcedure" },
						IdempotencyKey=Guid.NewGuid().ToString("N") };
					ApiSigner.Put(apiCall,apiSigners?.Get());
					apiSession.Send<JsonObject>(apiCall);
				}
				catch(ApiException ex) {
					ApiLog.Write("MA-ROUTE-PROC: procedure "+ProcedureCalls.ToText(procNum)+" was not marked as CPOE: "+ex.ToLogLine());
				}
				finally {
					apiSigners?.Dispose();
				}
			});
		}

		///<summary>The Procedure Lock Tool. Returns how many became locked.</summary>
		public static long Lock(DateTime dateFrom,DateTime dateTo) {
			return ProcedureCalls.Save<ProceduresLocked>(new object(),ApiOperations.LockProcedures,
				new JsonObject { ["DateFrom"]=ToDate(dateFrom),["DateTo"]=ToDate(dateTo) }).Value!.Locked;
		}

		///<summary>Deletes the rows selected in a module: source "Chart" or "TreatmentPlan". Those that may not go are skipped, with the reason. Throws when the
		///whole is refused. dictETagsShown: the ETags that the module's own answer has (READS-CHART); these procedures are not read once more. When one of them is no
		///longer as shown nothing was deleted, and it is done as without them.</summary>
		public static ProceduresDeleted DeleteMany(List<Procedure> listProcedures,string source,IReadOnlyDictionary<long,string>? dictETagsShown=null) {
			ProceduresDeleted Delete(IReadOnlyDictionary<long,string>? dictETags) {
				return SaveMany<ProceduresDeleted>(listProcedures,ApiOperations.DeleteProcedures,
					new JsonObject { ["ProcNums"]=ToNums(listProcedures),["Source"]=source },null,isGoneLeftOut:true,dictETags).Value!;
			}
			ProceduresDeleted proceduresDeleted;
			try {
				proceduresDeleted=WithETagsShown(listProcedures,dictETagsShown,Delete);
			}
			catch(AllGoneException) {
				return new ProceduresDeleted();//somebody deleted them all meanwhile, as the program finds nothing to do then
			}
			RefreshMultiVisits();
			return proceduresDeleted;
		}

		///<summary>A delete with the ETags that the screen's answer has, and without them when one of the procedures is no longer as shown: nothing was deleted then.</summary>
		internal static ProceduresDeleted WithETagsShown(List<Procedure> listProcedures,IReadOnlyDictionary<long,string>? dictETagsShown,
			Func<IReadOnlyDictionary<long,string>?,ProceduresDeleted> funcDelete)
		{
			try {
				return funcDelete(dictETagsShown);
			}
			catch(ApiException ex) when(dictETagsShown!=null && listProcedures.Any(x => dictETagsShown.ContainsKey(x.ProcNum)) && (ex.Status==404 || ex.Status==412)) {//changed or deleted since it was read
				return funcDelete(null);
			}
		}

		private static (List<Procedure>,List<string>) SendMany(List<Procedure> listProcedures,ApiOperation apiOperation,JsonObject body,Func<ApiQuestion,string?>? funcAsk,
			bool isSubset=false)
		{
			JsonObject jsonObjectAnswer=SaveMany<JsonObject>(listProcedures,apiOperation,body,funcAsk).Value!;
			List<Procedure> listStored=GetItems(jsonObjectAnswer,apiOperation.OperationId,isSubset ? -1 : listProcedures.Count)
				.Select(x => (Procedure)ApiRowValues.FromJson(ApiRowTables.Get<Procedure>(),x,apiOperation.OperationId)).ToList();
			return (listStored,GetWarnings(jsonObjectAnswer));
		}

		private static List<string> GetWarnings(JsonObject jsonObjectAnswer) {
			return (jsonObjectAnswer["Warnings"] as JsonArray)?.Select(x => x?.GetValueKind()==System.Text.Json.JsonValueKind.String ? x.GetValue<string>() : "")
				.Where(x => x!="").ToList()??new List<string>();
		}

		///<summary>Saves several procedures at once, each with the ETag it has just before (ETags): one that someone else changed since the caller read it, in its status, its
		///code, its lock or what this save changes, refuses them all, and the refusal names it. isGoneLeftOut: one that was deleted meanwhile is left out instead, for a
		///delete; AllGoneException when that leaves none. dictETagsShown: those that are known already.</summary>
		internal static ApiResponse<T> SaveMany<T>(List<Procedure> listProcedures,ApiOperation apiOperation,JsonObject body,Func<ApiQuestion,string?>? funcAsk,
			bool isGoneLeftOut=false,IReadOnlyDictionary<long,string>? dictETagsShown=null)
			where T:class
		{
			Dictionary<long,Procedure> dictNamed=listProcedures.Where(x => x.CodeNum!=0).GroupBy(x => x.ProcNum).ToDictionary(x => x.Key,x => x.First());
			try {
				return ProcedureCalls.Save<T>(listProcedures,apiOperation,body,funcAsk,null,() => {
					body["ETags"]=ReadETags(listProcedures,dictNamed,apiOperation,body,out List<long> listProcNumsGone,isGoneLeftOut,dictETagsShown);
					if(listProcNumsGone.Count>0) {
						List<Procedure> listLeft=listProcedures.FindAll(x => !listProcNumsGone.Contains(x.ProcNum));
						if(listLeft.Count==0) {
							throw new AllGoneException();
						}
						body["ProcNums"]=ToNums(listLeft);
					}
					return "";
				});
			}
			catch(ApiPreconditionFailedException ex) when(ex.ProcNums.Count>0) {
				throw MakeChanged(apiOperation,ex.ProcNums.Select(x => dictNamed.TryGetValue(x,out Procedure? procedure) ? procedure : new Procedure { ProcNum=x }).ToList(),ex);
			}
		}

		///<summary>Every procedure of a delete was deleted by somebody else meanwhile.</summary>
		private sealed class AllGoneException:Exception {
		}

		///<summary>The columns a save of several can change; the others are left as they are.</summary>
		private static readonly string[] _arrayColumnsOfMany=new[] { nameof(Procedure.ProcDate),nameof(Procedure.ProvNum),nameof(Procedure.ClinicNum),
			nameof(Procedure.PlaceService),nameof(Procedure.Prosthesis),nameof(Procedure.DateOriginalProsth) };

		///<summary>Each procedure's ETag, by its number. A caller that has only the numbers (CodeNum 0) saw nothing to compare: what is read names them (dictNamed).</summary>
		private static JsonObject ReadETags(List<Procedure> listProcedures,Dictionary<long,Procedure> dictNamed,ApiOperation apiOperation,JsonObject body,
			out List<long> listProcNumsGone,bool isGoneLeftOut,IReadOnlyDictionary<long,string>? dictETagsShown)
		{
			JsonObject jsonObject=new JsonObject();
			listProcNumsGone=new List<long>();
			List<Procedure> listChanged=new List<Procedure>();
			JsonObject jsonObjectCompared=new JsonObject(_arrayColumnsOfMany.Where(body.ContainsKey).Select(x => new KeyValuePair<string,JsonNode?>(x,null)));
			foreach(Procedure procedure in listProcedures) {
				if(jsonObject.ContainsKey(ProcedureCalls.ToText(procedure.ProcNum))) {
					continue;
				}
				if(dictETagsShown!=null && dictETagsShown.TryGetValue(procedure.ProcNum,out string? eTagShown)) {
					jsonObject[ProcedureCalls.ToText(procedure.ProcNum)]=eTagShown;
					continue;
				}
				ApiResponse<JsonObject> apiResponse;
				try {
					apiResponse=ReadStored(procedure.ProcNum);
				}
				catch(ApiException ex) when(ex.Status==404) {
					if(isGoneLeftOut) {
						listProcNumsGone.Add(procedure.ProcNum);
					}
					else {
						listChanged.Add(procedure);//deleted meanwhile
					}
					continue;
				}
				if(isGoneLeftOut && ApiRowValues.FromAnswer(ApiRowTables.Get<Procedure>().Fields.First(x => x.Column.Name==nameof(Procedure.ProcStatus)),apiResponse.Value!,
					ApiRowTables.Get<Procedure>().Get!.OperationId) is nameof(ProcStat.D))
				{
					listProcNumsGone.Add(procedure.ProcNum);//its row stays, deleted
					continue;
				}
				if(procedure.CodeNum==0) {
					dictNamed[procedure.ProcNum]=(Procedure)ApiRowValues.FromJson(ApiRowTables.Get<Procedure>(),apiResponse.Value!,ApiRowTables.Get<Procedure>().Get!.OperationId);
				}
				else if(IsChanged(apiResponse.Value!,procedure,procedure,jsonObjectCompared)) {
					listChanged.Add(procedure);
					continue;
				}
				jsonObject[ProcedureCalls.ToText(procedure.ProcNum)]=apiResponse.ETag;
			}
			if(listChanged.Count>0) {
				throw MakeChanged(apiOperation,listChanged,null);
			}
			return jsonObject;
		}

		///<summary>The refusal names each procedure by its date, code and tooth, in what the user is shown only; the message, which the logs write, does not.</summary>
		private static ApiPreconditionFailedException MakeChanged(ApiOperation apiOperation,List<Procedure> listChanged,ApiPreconditionFailedException? ex) {
			ApiPreconditionFailedException apiPreconditionFailedException=ApiPreconditionFailedException.WithMessage(apiOperation.OperationId,ex?.Code??"changed",ex?.RequestId??"",
				Lans.g("Procedures","Procedures were changed on another computer. Nothing was saved. Look at them again."));
			apiPreconditionFailedException.ProcNums=listChanged.Select(x => x.ProcNum).ToList();
			apiPreconditionFailedException.UserDetail=Lans.g("Procedures","These procedures were changed on another computer. Nothing was saved. Look at them again:")+"\r\n"
				+string.Join("\r\n",listChanged.Select(GetName));
			if(ex==null) {
				ApiLog.Write(apiPreconditionFailedException.ToLogLine());
			}
			return apiPreconditionFailedException;
		}

		///<summary>A procedure as staff know it: its date, code and tooth.</summary>
		private static string GetName(Procedure procedure) {
			if(procedure.CodeNum==0) {
				return Lans.g("Procedures","one that was deleted");
			}
			string tooth=string.IsNullOrEmpty(procedure.ToothNum) ? "" : " #"+Tooth.Display(procedure.ToothNum);
			return (procedure.ProcDate.Year>1880 ? procedure.ProcDate.ToShortDateString()+" " : "")+ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false)+tooth;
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
			if(procedure.PatNum!=procedureOld.PatNum || procedure.ProcNumLab!=procedureOld.ProcNumLab || (procedureOld.IsLocked && !procedure.IsLocked)) {
				throw new InvalidOperationException("Procedure: the OpenPMS API's saveProcedure does not take a changed patient or lab, or an unlock.");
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
		internal static string ReadETag(Procedure procedure,Procedure procedureOld,JsonObject jsonObjectChanges) {
			ApiResponse<JsonObject> apiResponse=ReadStored(procedure.ProcNum);
			if(IsChanged(apiResponse.Value!,procedure,procedureOld,jsonObjectChanges)) {
				throw SetupLists.SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveProcedure,"procedure");
			}
			return apiResponse.ETag;
		}

		private static ApiResponse<JsonObject> ReadStored(long procNum) {
			ApiOperation apiOperation=ApiRowTables.Get<Procedure>().Get!;
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=ProcedureCalls.Path("ProcNum",procNum) });
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"its ETag");
			}
			return apiResponse;
		}

		private static bool IsChanged(JsonObject jsonObjectStored,Procedure procedure,Procedure procedureOld,JsonObject jsonObjectChanges) {
			ApiOperation apiOperation=ApiRowTables.Get<Procedure>().Get!;
			foreach(ApiRowField apiRowField in ApiRowTables.Get<Procedure>().Fields) {
				string name=apiRowField.Column.Name;
				if(!jsonObjectChanges.ContainsKey(name) && name!=nameof(Procedure.ProcStatus) && name!=nameof(Procedure.CodeNum) && name!=nameof(Procedure.IsLocked)) {
					continue;
				}
				object? valueStored=NoteInactive(name,ApiRowValues.FromAnswer(apiRowField,jsonObjectStored,apiOperation.OperationId));
				if(!ApiRowValues.AreEqual(apiRowField,valueStored,NoteInactive(name,ApiRowValues.FromField(apiRowField,procedureOld)))
					&& !ApiRowValues.AreEqual(apiRowField,valueStored,NoteInactive(name,ApiRowValues.FromField(apiRowField,procedure))))
				{
					return true;
				}
			}
			return false;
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
			procedure.IsLingualClassV=jsonObject[IS_LINGUAL_CLASS_V]?.GetValue<bool>();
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
