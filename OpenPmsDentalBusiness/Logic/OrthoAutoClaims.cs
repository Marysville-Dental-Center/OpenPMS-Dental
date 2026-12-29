// Ortho Auto Claims (docs/port-notes/CLAIMS-MOVE-9.md): what becomes of the monthly procedure when its claim is refused, or when nobody knows whether the claim was made.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDentalBusiness {
	///<summary>The OpenPMS API did not say that it made the claim of a monthly procedure. IsSurelyNotMade: it refused it, or was never asked; otherwise the claim may exist.</summary>
	public sealed class OrthoAutoClaimException:ClaimsAreaFailedException {
		public bool IsSurelyNotMade { get; }

		public OrthoAutoClaimException(string message,ApiException? apiException,bool isSurelyNotMade):base(message,apiException!) {
			IsSurelyNotMade=isSurelyNotMade;
		}
	}

	///<summary>What an earlier try left of a row of the window: its procedure (null for none), and whether that has its claim.</summary>
	public sealed class OrthoAutoEarlier {
		public Procedure? Procedure { get; }
		public bool HasClaim { get; }

		public OrthoAutoEarlier(Procedure? procedure,bool hasClaim) {
			Procedure=procedure;
			HasClaim=hasClaim;
		}
	}

	///<summary>What became of one row of the window.</summary>
	public sealed class OrthoAutoMade {
		///<summary>The claim is there, made now or by an earlier try.</summary>
		public bool IsMade { get; internal set; }
		///<summary>Nobody knows whether the claim was made: the procedure stays, and the next try sends the same request again.</summary>
		public bool IsUnknown { get; internal set; }
		///<summary>Why there is no claim, for the screen; "" when there is one.</summary>
		public string Reason { get; internal set; }="";

		///<summary>Nothing was tried, for this reason.</summary>
		public static OrthoAutoMade NotTried(string reason) {
			return new OrthoAutoMade { Reason=reason };
		}
	}

	public static class OrthoAutoClaims {
		///<summary>One request per procedure and coverage: sent again after a lost answer, it is answered with the claim that it made and makes no second one.</summary>
		public static string MakeKey(long procNum,long patPlanNum) {
			return "opms-orthoauto"+procNum.ToString(CultureInfo.InvariantCulture)+"-"+patPlanNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Whether the API surely made no claim: it refused the request, or never got it. Not after a lost answer, a failure of the server, an answer that cannot be read or one
		///of something before the API.</summary>
		public static bool IsSurelyNotMade(ApiException apiException) {
			if(apiException.IsEarlierTryLost || apiException.IsSaveInDoubt) {
				return false;
			}
			if(apiException is ApiUnavailableException apiUnavailableException) {
				return !apiUnavailableException.MayHaveReachedApi;
			}
			if(apiException.Status==0) {
				return true;//the API is not set up on this computer, or not asked since it did not answer before
			}
			return apiException.Status>=400 && apiException.Status<500 && apiException.Status!=408 && !LegacyFinish.IsNotTheApis(apiException) && !LegacyFinish.IsBusy(apiException)
				&& !apiException.Code.StartsWith("idempotency_",StringComparison.Ordinal);//the first request with the key is still running, or had another content
		}

		///<summary>One row: the procedure an earlier try left or a new one, then its claim. A procedure made here goes again when its claim was surely not made; one that was there before
		///stays. actionCreateClaim throws when there is no claim; funcRemove is false when the procedure is on a claim all the same, and throws when it cannot go.</summary>
		public static OrthoAutoMade Make(OrthoAutoEarlier orthoAutoEarlier,Func<Procedure> funcCreateProcedure,Action<Procedure> actionCreateClaim,Func<Procedure,bool> funcRemove) {
			if(orthoAutoEarlier.HasClaim) {
				return new OrthoAutoMade { IsMade=true };
			}
			Procedure procedure;
			try {
				procedure=orthoAutoEarlier.Procedure??funcCreateProcedure();
			}
			catch(ApiException ex) {//W31: no claim was asked for. If only the answer got lost, the next try finds the procedure (GetEarlier).
				return new OrthoAutoMade { Reason=ProcedureCalls.GetUserText(ex) };
			}
			try {
				actionCreateClaim(procedure);
				return new OrthoAutoMade { IsMade=true };
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ApiException) {
				string reason=ex is ClaimsAreaFailedException claimsAreaFailedException ? claimsAreaFailedException.GetUserText()
					: ex is ApiException apiException ? ClaimsAreaRouted.GetUserText(apiException) : ex.Message;
				if(!(ex is OrthoAutoClaimException orthoAutoClaimException) || !orthoAutoClaimException.IsSurelyNotMade) {
					return new OrthoAutoMade { IsUnknown=true,Reason=reason };
				}
				if(orthoAutoEarlier.Procedure==null) {
					try {
						if(!funcRemove(procedure)) {
							return new OrthoAutoMade { IsUnknown=true,Reason=reason };
						}
					}
					catch(Exception exRemove) when(exRemove is ApplicationException || exRemove is ApiException) {//the next try goes on with this procedure
						ApiLog.Write("Ortho Auto Claims: procedure "+procedure.ProcNum.ToString(CultureInfo.InvariantCulture)+" without a claim was not removed: "
							+(exRemove is ClaimsAreaFailedException claimsAreaFailedExceptionRemove ? claimsAreaFailedExceptionRemove.GetLogText()
								: exRemove is ApiException apiExceptionRemove ? apiExceptionRemove.ToLogLine() : exRemove.GetType().Name));
					}
				}
				return new OrthoAutoMade { Reason=reason };
			}
		}

		///<summary>What an earlier try left: the completed procedure of the code, without a fee, on the day the claim is due, which is on no claim or on one of this coverage. One on
		///a claim of another coverage is that coverage's.</summary>
		public static OrthoAutoEarlier GetEarlier(long patNum,long codeNum,DateTime dateDue,long insSubNum) {
			DataTable table=Db.GetTable("SELECT procedurelog.ProcNum,claim.InsSubNum FROM procedurelog "
				+"LEFT JOIN claimproc ON claimproc.ProcNum=procedurelog.ProcNum AND claimproc.ClaimNum>0 AND claimproc.Status!="+POut.Enum(ClaimProcStatus.Preauth)+" "
				+"LEFT JOIN claim ON claim.ClaimNum=claimproc.ClaimNum "
				+"WHERE procedurelog.PatNum="+POut.Long(patNum)+" AND procedurelog.CodeNum="+POut.Long(codeNum)+" AND procedurelog.ProcDate="+POut.Date(dateDue)
				+" AND procedurelog.ProcStatus="+POut.Enum(ProcStat.C)+" AND procedurelog.ProcFee=0 ORDER BY procedurelog.ProcNum");
			List<(long procNum,long insSubNum)> listRows=table.Select().Select(x => (PIn.Long(x["ProcNum"].ToString()),PIn.Long(x["InsSubNum"].ToString()))).ToList();
			if(listRows.Any(x => x.insSubNum==insSubNum)) {
				return new OrthoAutoEarlier(null,true);
			}
			long procNum=listRows.GroupBy(x => x.procNum).Where(x => x.All(y => y.insSubNum==0)).Select(x => x.Key).FirstOrDefault();
			return new OrthoAutoEarlier(procNum==0 ? null : Procedures.GetOneProc(procNum,false),false);
		}

		///<summary>Takes back the procedure that was just made for a claim that was refused. False: it is on a claim, and stays.</summary>
		public static bool Remove(Procedure procedure) {
			if(ClaimProcs.RefreshForProc(procedure.ProcNum).Any(x => x.ClaimNum>0)) {
				return false;
			}
			if(ProceduresArea.IsRouted()) {
				try {
					ProcedureSaves.CancelStored(procedure);//asks what the window asks; a delete asks for the right to delete completed procedures
				}
				catch(ApiException ex) when(ex.Code=="not_new") {//a claim was made with it
					return false;
				}
				return true;
			}
			Procedures.Delete(procedure.ProcNum,forceDelete:true);//nothing is on it yet: no call to the API is needed, which may be what does not answer
			return true;
		}

		///<summary>What the window says at the end about the rows without a claim: the patients by name, each with the reason.</summary>
		public static string GetText(IReadOnlyList<(string patient,OrthoAutoMade orthoAutoMade)> listRows) {
			const int max=10;
			string MakeLines(List<(string patient,OrthoAutoMade orthoAutoMade)> list) {
				return string.Concat(list.Take(max).Select(x => "\r\n"+x.patient+": "+x.orthoAutoMade.Reason))
					+(list.Count>max ? "\r\n"+string.Format(Lans.g("FormOrthoAutoClaims","and {0} more"),list.Count-max) : "");
			}
			string text="";
			List<(string patient,OrthoAutoMade orthoAutoMade)> listRefused=listRows.Where(x => !x.orthoAutoMade.IsMade && !x.orthoAutoMade.IsUnknown).ToList();
			if(listRefused.Count>0) {
				text+="\r\n\r\n"+Lans.g("FormOrthoAutoClaims","No claim was made for:")+MakeLines(listRefused);
			}
			List<(string patient,OrthoAutoMade orthoAutoMade)> listUnknown=listRows.Where(x => x.orthoAutoMade.IsUnknown).ToList();
			if(listUnknown.Count>0) {
				text+="\r\n\r\n"+Lans.g("FormOrthoAutoClaims","The claim may have been made all the same. If the patient is still listed, generate the claim again: nothing is made twice.")+MakeLines(listUnknown);
			}
			return text;
		}
	}
}
