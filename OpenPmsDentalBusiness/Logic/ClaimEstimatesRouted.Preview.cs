// CLAIMS-MOVE-8 (docs/specs/claims-move-program.md, sections 4.1 and 7): the estimate computations that save nothing (Procedures.ComputeEstimates
// with saveToDb false: the Treatment Plan's lists, Edit Procedure's and Edit All Procedures' open windows, the fee and frequency checks, the claim's
// recalculation) with the claims area served by the OpenPMS API: previewClaimEstimates computes them with the API's one estimate rule and writes
// nothing; the caller's list is left as the program's code leaves it (rows updated in place, new rows added with ClaimProcNum 0, rows of coverage
// no longer current marked DoDelete).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static partial class ClaimEstimatesRouted {
		///<summary>FB-4e: how the program shows staff that a preview failed (set once at start-up, as ClaimsOutsideRouted.ActionShowProgram is); it
		///shows one notice after the window or module finished, however many procedures failed. Null: logged only.</summary>
		public static Action<string>? ActionShowPreviewFailure { get; set; }

		///<summary>Procedures.ComputeEstimates with saveToDb false: previewClaimEstimates for the procedure as the caller holds it (saved or not, with
		///its unsaved estimate rows), the procedures of its loop list before it (Cumulative) and its history (History); claimProcs is then what the
		///program's code leaves: each row of the answer copied into the caller's row (by ClaimProcNum, or a new row's procedure, plan and
		///subscriber), a row not in the list added, a current estimate row the answer left out marked DoDelete (and taken out with
		///isClaimProcRemoveNeeded). A caller that passed no coverage is answered locally: every estimate row of the procedure is marked DoDelete, as
		///the program's code does with no current plan, and nothing is sent.</summary>
		public static void PreviewEstimates(Procedure proc,long patNum,List<ClaimProc> claimProcs,bool isInitialEntry,bool isClaimProcRemoveNeeded,
			bool useProcDateOnProc,List<PatPlan>? patPlans,List<ClaimProcHist>? histList,List<ClaimProcHist>? loopList)
		{
			List<ClaimProc> listClaimProcsProc=claimProcs.FindAll(x => x.ProcNum==proc.ProcNum);
			if(patPlans!=null && patPlans.Count==0) {
				MarkDeleted(claimProcs,listClaimProcsProc.FindAll(x => x.PlanNum!=0 && IsEstimate(x)),isClaimProcRemoveNeeded);
				return;
			}
			ClaimEstimatePreviewRequest claimEstimatePreviewRequest=MakePreviewRequest(proc,patNum,listClaimProcsProc,isInitialEntry,useProcDateOnProc,
				histList,loopList,out int procIndex);
			ClaimEstimatePreview claimEstimatePreview;
			try {
				claimEstimatePreview=ApiClaims.PreviewEstimates(claimEstimatePreviewRequest);
			}
			catch(ApiException ex) {
				//FB-4e (staff report, 2026-12-19: Treatment Plan closed the program): the preview saves nothing, so a refusal or the API not answering
				//leaves the caller's list as it is, the estimates last saved, and the module or window goes on, as SaveTreatPlanEstimatesShown does.
				ApiLog.Write("CLAIMS-MOVE: previewClaimEstimates for patient "+patNum.ToString(CultureInfo.InvariantCulture)+", procedure "
					+proc.ProcNum.ToString(CultureInfo.InvariantCulture)+" failed: "+ex.ToLogLine()+"; the estimates last saved are shown.");
				ActionShowPreviewFailure?.Invoke(Lans.g("ClaimEstimatesRouted","The insurance estimates could not be updated through the OpenPMS API; "
					+"the estimates shown are the ones last saved.")+"\r\n"+ClaimsAreaRouted.GetUserText(ex));
				return;
			}
			List<Api.ClaimProc> listClaimProcsApi=claimEstimatePreview.Items.Where(x => x.ProcIndex==procIndex).SelectMany(x => x.ClaimProcs).ToList();
			ApplyPreview(proc,claimProcs,listClaimProcsProc,listClaimProcsApi,isClaimProcRemoveNeeded);
			if(proc.ProcStatus==ProcStat.TP && !IsCopiedForHygieneFee(proc)) {
				//As the program's code ends: the sales tax estimate of a treatment-planned procedure, from its write-offs (a computation, no write).
				proc.TaxAmt=SalesTaxProcs.IsSalesTaxProc(proc) ? 0 : ClaimProcs.ComputeSalesTax(proc,claimProcs,true);
			}
		}

		///<summary>Section 7's callers that compute before their procedure is saved (Edit Appointment's and Appointment Procedures' Add: a procedure
		///inserted as deleted, treatment-planned only in memory; Treatment Plan's Update Fees: the fee saved after the call): with the claims area
		///served the API computes from the database, so the procedure is saved first (Procedures.Update against procedureInDb, what the database
		///holds). Returns whether it saved; with the area not served nothing is done and the program's order stays.</summary>
		public static bool SaveBeforeEstimates(Procedure procedure,Procedure procedureInDb) {
			if(!ApiClaims.IsClaimsAreaServed()) {
				return false;
			}
			Procedures.Update(procedure,procedureInDb);
			return true;
		}

		///<summary>The preview's body: the loop list's procedures before this one by number (their stored values), then this procedure as the caller
		///holds it (its number when saved), with the caller's rows of it (procIndex: its index).</summary>
		public static ClaimEstimatePreviewRequest MakePreviewRequest(Procedure proc,long patNum,List<ClaimProc> listClaimProcsProc,bool isInitialEntry,
			bool useProcDateOnProc,List<ClaimProcHist>? histList,List<ClaimProcHist>? loopList,out int procIndex)
		{
			ClaimEstimatePreviewRequest claimEstimatePreviewRequest=new ClaimEstimatePreviewRequest { PatNum=patNum };
			List<long> listProcNumsBefore=(loopList??new List<ClaimProcHist>()).Select(x => x.ProcNum).Where(x => x>0 && x!=proc.ProcNum).Distinct().ToList();
			foreach(long procNum in listProcNumsBefore) {
				claimEstimatePreviewRequest.Procedures.Add(new ClaimEstimatePreviewRequestProceduresItem { ProcNum=procNum });
			}
			procIndex=claimEstimatePreviewRequest.Procedures.Count;
			ProcedureUpdate procedureUpdate=new ProcedureUpdate();
			CopyByName(proc,procedureUpdate);
			procedureUpdate.IsLingualClassV=null;//a row read through the API has it, an estimate doesn't depend on it, and the preview refuses it
			claimEstimatePreviewRequest.Procedures.Add(new ClaimEstimatePreviewRequestProceduresItem {
				ProcNum=proc.ProcNum>0 ? proc.ProcNum : (long?)null,
				Procedure=procedureUpdate,
				IsInitialEntry=isInitialEntry ? (bool?)true : null,
				UseProcDateOnProc=useProcDateOnProc ? (bool?)true : null,
			});
			if(listClaimProcsProc.Count>0) {
				claimEstimatePreviewRequest.ClaimProcs=new List<ClaimEstimatePreviewRequestClaimProcsItem>();
				foreach(ClaimProc claimProc in listClaimProcsProc) {
					ClaimEstimatePreviewRequestClaimProcsItem claimProcsItem=new ClaimEstimatePreviewRequestClaimProcsItem();
					CopyByName(claimProc,claimProcsItem);
					claimProcsItem.ClaimProcNum=claimProc.ClaimProcNum>0 ? claimProc.ClaimProcNum : (long?)null;
					claimProcsItem.ProcIndex=procIndex;
					claimEstimatePreviewRequest.ClaimProcs.Add(claimProcsItem);
				}
			}
			claimEstimatePreviewRequest.History=histList!=null ? (bool?)true : null;
			claimEstimatePreviewRequest.Cumulative=listProcNumsBefore.Count>0 ? (bool?)true : null;
			return claimEstimatePreviewRequest;
		}

		///<summary>The answer's rows into the caller's list, as the program's computation leaves it.</summary>
		public static void ApplyPreview(Procedure proc,List<ClaimProc> claimProcs,List<ClaimProc> listClaimProcsProc,List<Api.ClaimProc> listClaimProcsApi,
			bool isClaimProcRemoveNeeded)
		{
			HashSet<ClaimProc> hashSetKept=new HashSet<ClaimProc>();
			foreach(Api.ClaimProc claimProcApi in listClaimProcsApi) {
				ClaimProc? claimProc=null;
				if(claimProcApi.ClaimProcNum>0) {
					claimProc=listClaimProcsProc.FirstOrDefault(x => x.ClaimProcNum==claimProcApi.ClaimProcNum);
				}
				else {
					claimProc=listClaimProcsProc.FirstOrDefault(x => x.ClaimProcNum==0 && !hashSetKept.Contains(x) && x.PlanNum==(claimProcApi.PlanNum??0)
						&& x.InsSubNum==(claimProcApi.InsSubNum??0));
				}
				if(claimProc==null) {
					claimProc=new ClaimProc();
					CopyByName(claimProcApi,claimProc);
					claimProc.ProcNum=proc.ProcNum;
					claimProcs.Add(claimProc);
				}
				else {
					CopyByName(claimProcApi,claimProc);
				}
				claimProc.DoDelete=false;
				hashSetKept.Add(claimProc);
			}
			MarkDeleted(claimProcs,listClaimProcsProc.FindAll(x => !hashSetKept.Contains(x) && x.PlanNum!=0 && IsEstimate(x)),isClaimProcRemoveNeeded);
		}

		private static bool IsEstimate(ClaimProc claimProc) {
			return claimProc.Status==ClaimProcStatus.Estimate || claimProc.Status==ClaimProcStatus.CapEstimate;
		}

		private static void MarkDeleted(List<ClaimProc> claimProcs,List<ClaimProc> listClaimProcsDeleted,bool isClaimProcRemoveNeeded) {
			foreach(ClaimProc claimProc in listClaimProcsDeleted) {
				claimProc.DoDelete=true;
			}
			if(isClaimProcRemoveNeeded) {
				claimProcs.RemoveAll(x => listClaimProcsDeleted.Contains(x));
			}
		}

		#region Copy by name
		///<summary>Copies each public field or property of objectFrom into the writable one of objectTo with the same name, converting between the
		///program's types and the API's (double and decimal; DateTime and DateOnly or DateTimeOffset, a program date before 1880 as null; an enum and
		///its name or number; a program key of 0, "none", as null). A null value, or one that does not convert, is skipped: the target keeps its
		///value.</summary>
		public static void CopyByName(object objectFrom,object objectTo) {
			Dictionary<string,Func<object?>> dictGetters=new Dictionary<string,Func<object?>>(StringComparer.Ordinal);
			foreach(FieldInfo fieldInfo in objectFrom.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance)) {
				dictGetters[fieldInfo.Name]=() => fieldInfo.GetValue(objectFrom);
			}
			foreach(PropertyInfo propertyInfo in objectFrom.GetType().GetProperties(BindingFlags.Public|BindingFlags.Instance)) {
				if(propertyInfo.CanRead && propertyInfo.GetIndexParameters().Length==0 && !dictGetters.ContainsKey(propertyInfo.Name)) {
					dictGetters[propertyInfo.Name]=() => propertyInfo.GetValue(objectFrom);
				}
			}
			foreach(FieldInfo fieldInfo in objectTo.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance)) {
				if(!fieldInfo.IsInitOnly && dictGetters.TryGetValue(fieldInfo.Name,out Func<object?>? funcGet)
					&& TryConvert(funcGet(),fieldInfo.FieldType,out object? value))
				{
					fieldInfo.SetValue(objectTo,value);
				}
			}
			foreach(PropertyInfo propertyInfo in objectTo.GetType().GetProperties(BindingFlags.Public|BindingFlags.Instance)) {
				if(propertyInfo.CanWrite && propertyInfo.GetIndexParameters().Length==0 && dictGetters.TryGetValue(propertyInfo.Name,out Func<object?>? funcGet)
					&& TryConvert(funcGet(),propertyInfo.PropertyType,out object? value))
				{
					propertyInfo.SetValue(objectTo,value);
				}
			}
		}

		private static bool TryConvert(object? valueFrom,Type typeTo,out object? value) {
			value=null;
			if(valueFrom==null) {
				return false;
			}
			Type type=Nullable.GetUnderlyingType(typeTo)??typeTo;
			//A key the program holds as 0 (no appointment, clinic, priority...) is null in the API, which refuses 0 ("a key, or null"): every
			//optional long of the API's models is a key. Left out, as every null is (ApiJson): for a saved procedure the API then reads the stored
			//key, so a key the window cleared but has not saved yet is not seen (the program's code read the window's). Sending 0 had every estimate
			//preview of a procedure with an empty key refused, and Treatment Plan stopped with "The request is not valid".
			if(type==typeof(long) && typeTo!=type && valueFrom is long longValue && longValue==0) {
				return false;
			}
			try {
				if(type.IsInstanceOfType(valueFrom) && !type.IsEnum) {
					value=valueFrom;
					return true;
				}
				if(type.IsEnum) {
					if(valueFrom is string text) {
						if(Enum.TryParse(type,text,ignoreCase:true,out object? valueEnum) && valueEnum!=null) {
							value=valueEnum;
							return true;
						}
						return false;
					}
					if(valueFrom.GetType().IsEnum && valueFrom.GetType()==type) {
						value=valueFrom;
						return true;
					}
					if(valueFrom is long || valueFrom is int || valueFrom is byte) {
						value=Enum.ToObject(type,valueFrom);
						return true;
					}
					return false;
				}
				if(type==typeof(string)) {
					if(valueFrom.GetType().IsEnum) {
						value=valueFrom.ToString();
						return true;
					}
					return false;
				}
				if(type==typeof(DateOnly)) {
					if(valueFrom is DateTime dateTime) {
						if(dateTime.Year<1880) {
							return false;
						}
						value=DateOnly.FromDateTime(dateTime);
						return true;
					}
					return false;
				}
				if(type==typeof(DateTimeOffset)) {
					if(valueFrom is DateTime dateTime && dateTime.Year>=1880) {
						value=PracticeClock.ToApiOrByThisComputer(dateTime);
						return true;
					}
					return false;
				}
				if(type==typeof(DateTime)) {
					if(valueFrom is DateOnly dateOnly) {
						value=dateOnly.ToDateTime(TimeOnly.MinValue);
						return true;
					}
					if(valueFrom is DateTimeOffset dateTimeOffset) {
						value=PracticeClock.FromApi(dateTimeOffset);
						return true;
					}
					return false;
				}
				if(type==typeof(decimal)) {
					if(valueFrom is double doubleValue) {
						if(double.IsNaN(doubleValue) || double.IsInfinity(doubleValue) || Math.Abs(doubleValue)>7.9e27) {
							return false;
						}
						value=(decimal)doubleValue;
						return true;
					}
					if(valueFrom is float || valueFrom is int || valueFrom is long) {
						value=Convert.ToDecimal(valueFrom,CultureInfo.InvariantCulture);
						return true;
					}
					return false;
				}
				if(type==typeof(double)) {
					if(valueFrom is decimal || valueFrom is float || valueFrom is int || valueFrom is long) {
						value=Convert.ToDouble(valueFrom,CultureInfo.InvariantCulture);
						return true;
					}
					return false;
				}
				if(type==typeof(long) || type==typeof(int) || type==typeof(byte) || type==typeof(short)) {
					if(valueFrom is long || valueFrom is int || valueFrom is byte || valueFrom is short || valueFrom.GetType().IsEnum) {
						value=Convert.ChangeType(Convert.ToInt64(valueFrom,CultureInfo.InvariantCulture),type,CultureInfo.InvariantCulture);
						return true;
					}
					return false;
				}
			}
			catch(Exception ex) when(ex is OverflowException || ex is InvalidCastException || ex is ArgumentException || ex is FormatException) {
				return false;
			}
			return false;
		}
		#endregion Copy by name
	}
}
