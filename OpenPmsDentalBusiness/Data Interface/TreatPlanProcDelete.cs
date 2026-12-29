// FB-3d (docs/specs/fb3-revisions.md, section 5): deleting the selected procedures of the active treatment plan from the Treatment Plan module.
// The checks are those of the Chart's Delete for treatment-planned procedures (ControlChart.CanDeleteRow and DeleteRows); the deletion is
// Procedures.Delete with the security log entry the Chart writes. The question and the messages stay in the window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness {
	///<summary>Why a selected procedure is not deleted from the treatment plan.</summary>
	public enum EnumTpDeleteSkip {
		///<summary>Deleted.</summary>
		None,
		///<summary>Not a treatment-planned procedure (completed, existing, deleted, or locked).</summary>
		NotTreatmentPlanned,
		///<summary>Without the Procedure Delete permission at its entry date.</summary>
		Security,
		///<summary>Part of an ortho case.</summary>
		OrthoCase,
		///<summary>The last of a pre-authorization's procedures: deleting it would leave the pre-authorization empty.</summary>
		Preauth,
		///<summary>A payment split is attached to it.</summary>
		PaySplit,
		///<summary>Procedures.Delete refused it (attached to a claim or another record); the reason is the exception's message.</summary>
		Refused,
	}

	///<summary>The outcome of a deletion: the procedures deleted and the skipped ones by reason.</summary>
	public class TpDeleteResult {
		public List<long> ListProcNumsDeleted=new List<long>();
		public Dictionary<EnumTpDeleteSkip,int> DictSkipped=new Dictionary<EnumTpDeleteSkip,int>();
		public List<string> ListRefusedMessages=new List<string>();
		///<summary>Set when nothing was deleted because the selection as a whole is refused (an appointment's required procedure, or an appointment
		///left without procedures while appointments require them).</summary>
		public string Refusal="";
	}

	///<summary>The rules and the deletion of FB-3d. Middle Tier: the methods call business methods that each handle the Middle Tier.</summary>
	public static class TreatPlanProcDelete {
		///<summary>Why one procedure would be skipped, or None. listProcNumsSelected: every procedure being deleted (the pre-authorization rule
		///looks at all of them); listClaimProcsPreauth: the claimprocs of the pre-authorizations the procedures are on; funcIsAuthorized: the
		///Procedure Delete permission at a date. No database.</summary>
		public static EnumTpDeleteSkip GetSkip(Procedure procedure,ICollection<long> listProcNumsSelected,IEnumerable<ClaimProc> listClaimProcsPreauth,
			IEnumerable<PaySplit> listPaySplits,IEnumerable<OrthoProcLink> listOrthoProcLinks,Func<DateTime,bool> funcIsAuthorized)
		{
			if(!procedure.ProcStatus.In(ProcStat.TP,ProcStat.TPi) || procedure.IsLocked) {
				return EnumTpDeleteSkip.NotTreatmentPlanned;
			}
			if(listOrthoProcLinks.Any(x => x.ProcNum==procedure.ProcNum)) {
				return EnumTpDeleteSkip.OrthoCase;
			}
			if(!funcIsAuthorized(procedure.DateEntryC)) {//the Chart checks a treatment-planned procedure at its entry date
				return EnumTpDeleteSkip.Security;
			}
			List<ClaimProc> listClaimProcs=listClaimProcsPreauth.Where(x => x.Status==ClaimProcStatus.Preauth && x.ClaimNum!=0).ToList();
			List<long> listClaimNums=listClaimProcs.Where(x => x.ProcNum==procedure.ProcNum).Select(x => x.ClaimNum).Distinct().ToList();
			foreach(long claimNum in listClaimNums) {
				List<long> listProcNumsOnClaim=listClaimProcs.Where(x => x.ClaimNum==claimNum && x.ProcNum!=0).Select(x => x.ProcNum).Distinct().ToList();
				if(listProcNumsOnClaim.All(x => listProcNumsSelected.Contains(x))) {
					return EnumTpDeleteSkip.Preauth;
				}
			}
			if(listPaySplits.Any(x => x.ProcNum==procedure.ProcNum)) {
				return EnumTpDeleteSkip.PaySplit;
			}
			return EnumTpDeleteSkip.None;
		}

		///<summary>The question asked before deleting: "Delete D2740 Crown, ceramic from the treatment plan?" for one, else "Delete n procedures from
		///the treatment plan?".</summary>
		public static string GetQuestion(IList<Procedure> listProcedures) {
			if(listProcedures.Count==1) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(listProcedures[0].CodeNum);
				return Lans.g("TreatPlanProcDelete","Delete")+" "+procedureCode.ProcCode+" "+procedureCode.Descript+" "
					+Lans.g("TreatPlanProcDelete","from the treatment plan?");
			}
			return Lans.g("TreatPlanProcDelete","Delete")+" "+listProcedures.Count+" "+Lans.g("TreatPlanProcDelete","procedures from the treatment plan?");
		}

		///<summary>One line for each reason procedures were skipped, as the Chart's Delete says it, or "" when none was.</summary>
		public static string GetSkippedMessage(TpDeleteResult result) {
			List<string> listLines=new List<string>();
			foreach(KeyValuePair<EnumTpDeleteSkip,int> pair in result.DictSkipped.OrderBy(x => x.Key)) {
				string text;
				switch(pair.Key) {
					case EnumTpDeleteSkip.NotTreatmentPlanned:
						text="Not allowed to delete completed procedures from here.";
						break;
					case EnumTpDeleteSkip.Security:
						text="Not allowed to delete procedures due to security.";
						break;
					case EnumTpDeleteSkip.OrthoCase:
						text="Not allowed to delete procedures that are linked to ortho cases. Detach the procedure or delete the ortho case first.";
						break;
					case EnumTpDeleteSkip.Preauth:
						text="Not allowed to delete the last TP procedure attached to a preauth.";
						break;
					case EnumTpDeleteSkip.PaySplit:
						text="Not allowed to delete TP procedures with payments attached.";
						break;
					case EnumTpDeleteSkip.Refused:
						text="Not deleted:";
						break;
					default:
						continue;
				}
				listLines.Add(Lans.g("TreatPlanProcDelete",text)+" "+pair.Value+" "+Lans.g("TreatPlanProcDelete","item(s) skipped."));
			}
			listLines.AddRange(result.ListRefusedMessages);
			return string.Join("\r\n",listLines);
		}

		///<summary>Deletes the procedures that pass the checks, writes the Chart's security log entry for each, and synchronises the patient's
		///recalls. Nothing is deleted when the selection is refused as a whole (result.Refusal). The permission is checked silently; the window
		///reports the skipped ones (GetSkippedMessage). listProceduresShown: the same as the window has them, for the codes of those that the OpenPMS API refuses.
		///dictETagsShown: their versions, when the window was read through the OpenPMS API; none of those is read again.</summary>
		public static TpDeleteResult Delete(long patNum,List<long> listProcNums,List<Procedure>? listProceduresShown=null,IReadOnlyDictionary<long,string>? dictETagsShown=null) {
			if(ProceduresArea.IsOn()) {
				return DeleteRouted(listProcNums,listProceduresShown??new List<Procedure>(),dictETagsShown??new Dictionary<long,string>());
			}
			TpDeleteResult result=new TpDeleteResult();
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNums.Distinct().ToList(),false).FindAll(x => x.PatNum==patNum);
			if(listProcedures.Count==0) {
				return result;
			}
			List<Procedure> listProceduresTp=listProcedures.FindAll(x => x.ProcStatus.In(ProcStat.TP,ProcStat.TPi) && !x.IsLocked);
			string refusal=Appointments.CheckRequiredProcForApptType(listProceduresTp);
			if(refusal!="") {
				result.Refusal=refusal;
				return result;
			}
			if(PrefC.GetBool(PrefName.ApptsRequireProc) && Appointments.GetApptsGoingToBeEmpty(listProceduresTp).Count>0) {
				result.Refusal=Lans.g("TreatPlanProcDelete","At least one procedure must be attached to the appointment.");
				return result;
			}
			List<long> listProcNumsSelected=listProcedures.Select(x => x.ProcNum).ToList();
			List<ClaimProc> listClaimProcsForProcs=ClaimProcs.RefreshForProcs(listProcNumsSelected);
			List<long> listClaimNumsPreauth=listClaimProcsForProcs.Where(x => x.Status==ClaimProcStatus.Preauth && x.ClaimNum!=0)
				.Select(x => x.ClaimNum).Distinct().ToList();
			List<ClaimProc> listClaimProcsPreauth=listClaimNumsPreauth.Count==0 ? new List<ClaimProc>() : ClaimProcs.RefreshForClaims(listClaimNumsPreauth);
			List<PaySplit> listPaySplits=PaySplits.GetForProcs(listProcNumsSelected);
			List<OrthoProcLink> listOrthoProcLinks=OrthoProcLinks.GetManyForProcs(listProcNumsSelected);
			foreach(Procedure procedure in listProcedures) {
				EnumTpDeleteSkip skip=GetSkip(procedure,listProcNumsSelected,listClaimProcsPreauth,listPaySplits,listOrthoProcLinks,
					date => Security.IsAuthorized(EnumPermType.ProcDelete,date,true));
				if(skip==EnumTpDeleteSkip.None) {
					try {
						Procedures.Delete(procedure.ProcNum);//also deletes the claimprocs
					}
					catch(Exception ex) {//Procedures.ValidateDelete throws a plain Exception with the reason: on a claim, an insurance payment, referrals
						skip=EnumTpDeleteSkip.Refused;
						result.ListRefusedMessages.Add(ProcedureCodes.GetStringProcCode(procedure.CodeNum)+": "+ex.Message);
					}
				}
				if(skip!=EnumTpDeleteSkip.None) {
					result.DictSkipped.TryGetValue(skip,out int count);
					result.DictSkipped[skip]=count+1;
					continue;
				}
				result.ListProcNumsDeleted.Add(procedure.ProcNum);
				SecurityLogs.MakeLogEntry(EnumPermType.ProcDelete,patNum,ProcedureCodes.GetStringProcCode(procedure.CodeNum)+" ("
					+procedure.ProcStatus+"), "+procedure.ProcFee.ToStringNetFx("c"));
			}
			if(result.ListProcNumsDeleted.Count>0) {
				Recalls.Synch(patNum);
			}
			return result;
		}

		///<summary>MA-ROUTE-PROC (docs/specs/api-procedures.md, W25): Delete through the OpenPMS API, which makes the checks, the deletes, the recalls and the log.
		///</summary>
		private static TpDeleteResult DeleteRouted(List<long> listProcNums,List<Procedure> listProceduresShown,IReadOnlyDictionary<long,string> dictETagsShown) {
			TpDeleteResult result=new TpDeleteResult();
			if(listProcNums.Count==0) {
				return result;
			}
			Api.ProceduresDeleted proceduresDeleted;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				//One without a version is told by its number alone: the row of the screen does not say that it is locked, and the API skips it with its reason.
				List<Procedure> listProcedures=listProcNums.Distinct().Select(x => (dictETagsShown.ContainsKey(x) ? listProceduresShown.Find(y => y.ProcNum==x) : null)??new Procedure { ProcNum=x }).ToList();
				proceduresDeleted=ProcedureSaves.DeleteMany(listProcedures,"TreatmentPlan",dictETagsShown);
			}
			catch(Api.ApiException ex) {
				result.Refusal=ProcedureCalls.GetUserText(ex);
				return result;
			}
			result.ListProcNumsDeleted.AddRange(proceduresDeleted.Deleted);
			foreach(Api.ProceduresDeletedSkippedItem proceduresDeletedSkippedItem in proceduresDeleted.Skipped) {
				EnumTpDeleteSkip skip=GetSkip(proceduresDeletedSkippedItem.Reason);
				result.DictSkipped.TryGetValue(skip,out int count);
				result.DictSkipped[skip]=count+1;
				if(skip==EnumTpDeleteSkip.Refused) {
					Procedure procedure=listProceduresShown.Find(x => x.ProcNum==proceduresDeletedSkippedItem.ProcNum);
					result.ListRefusedMessages.Add((procedure==null ? "" : ProcedureCodes.GetStringProcCode(procedure.CodeNum)+": ")+proceduresDeletedSkippedItem.Detail);
				}
			}
			return result;
		}

		///<summary>The API's reason for a skipped procedure as this list's; one this build does not know is shown with its words.</summary>
		private static EnumTpDeleteSkip GetSkip(string reason) {
			switch(reason) {
				case "Completed":
					return EnumTpDeleteSkip.NotTreatmentPlanned;
				case "OrthoCase":
					return EnumTpDeleteSkip.OrthoCase;
				case "NotAllowed":
					return EnumTpDeleteSkip.Security;
				case "Preauth":
					return EnumTpDeleteSkip.Preauth;
				case "Payments":
					return EnumTpDeleteSkip.PaySplit;
				default:
					return EnumTpDeleteSkip.Refused;
			}
		}
	}
}
