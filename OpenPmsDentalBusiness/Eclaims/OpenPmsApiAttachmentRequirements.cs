// CH-ATTACH (docs/specs/clearinghouse-followups.md, section 9; docs/port-notes/CH-ATTACH.md): the payer's attachment requirements as Send Claims
// warnings. For claims whose clearinghouse is the OpenPMS API, the API says which report types (PWK01) each payer requires for the claim's procedure
// codes (getClearinghousePayerAttachmentRequirements); a required type the claim does not show (its attachment boxes and counts in Edit Claim, its
// images, its narrative) becomes a warning in the Warnings column. A warning never blocks the send; an empty answer, a payer the API does not know,
// or an API that cannot be reached gives no warning (the reason is logged, IDs only). One call per payer and code set in a validation.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using ClaimEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class OpenPmsApiAttachmentRequirements {
		///<summary>What the claim is sent for: its ClaimNum, the payer's carrier (CarrierNum and electronic ID) and the procedure codes sent.</summary>
		public sealed class ClaimToCheck {
			public long ClaimNum;
			public long CarrierNum;
			public string ElectId="";
			public List<string> ListProcCodes=new List<string>();
			///<summary>The report types the claim shows (GetReportTypesOnClaim).</summary>
			public HashSet<string> HashSetTypesOnClaim=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			///<summary>CLAIM-ENCLOSURES-2: the claim has something attached (OpenPmsApiClaimAttachments.HasAttachments) and its attachments are set to
			///By Mail.</summary>
			public bool IsAttachmentsByMail;
		}

		///<summary>The claims to check, from the practice database: each claim's carrier (its plan's) and the codes sent for its procedures (a
		///claim's total payments, with no procedure, are left out).</summary>
		public static List<ClaimToCheck> GetClaimsToCheck(List<Claim> listClaims) {
			List<ClaimToCheck> listClaimsToCheck=new List<ClaimToCheck>();
			if(listClaims.Count==0) {
				return listClaimsToCheck;
			}
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(listClaims.Select(x => x.ClaimNum).ToList());
			Dictionary<long,InsPlan> dictPlans=InsPlans.GetPlans(listClaims.Select(x => x.PlanNum).Distinct().ToList()).ToDictionary(x => x.PlanNum);
			//CLAIM-ENCLOSURES-2: the claims' images in Edit Claim's list (the claim list carries none) and which were attached from radiographs.
			List<ClaimAttach> listClaimAttaches=ClaimAttachKinds.GetAttachmentsForClaims(listClaims.Select(x => x.ClaimNum).ToList());
			HashSet<string> hashSetRadiographFiles=new HashSet<string>(
				ClaimAttachKinds.GetRadiographFileNames(listClaimAttaches.Select(x => x.ActualFileName??"").ToList()),StringComparer.Ordinal);
			foreach(Claim claim in listClaims) {
				Claim claimWithAttaches=claim.Copy();
				claimWithAttaches.Attachments=listClaimAttaches.Where(x => x.ClaimNum==claim.ClaimNum).ToList();
				listClaimsToCheck.Add(MakeClaimToCheck(claimWithAttaches,ClaimAttachKinds.HasRadiograph(claimWithAttaches.Attachments,hashSetRadiographFiles),
					dictPlans.GetValueOrDefault(claim.PlanNum),listClaimProcs));
			}
			return listClaimsToCheck;
		}

		private static ClaimToCheck MakeClaimToCheck(Claim claim,bool hasRadiographImage,InsPlan? insPlan,IEnumerable<ClaimProc> listClaimProcs) {
			ClaimToCheck claimToCheck=new ClaimToCheck { ClaimNum=claim.ClaimNum,HashSetTypesOnClaim=GetReportTypesOnClaim(claim,hasRadiographImage),
				IsAttachmentsByMail=ClaimAttaches.HasFlag(claim.AttachedFlags,ClaimAttaches.FlagMail) && OpenPmsApiClaimAttachments.HasAttachments(claim) };
			if(insPlan!=null) {
				claimToCheck.CarrierNum=insPlan.CarrierNum;
				claimToCheck.ElectId=Carriers.GetCarrier(insPlan.CarrierNum)?.ElectID??"";
			}
			claimToCheck.ListProcCodes=listClaimProcs.Where(x => x.ClaimNum==claim.ClaimNum && x.ProcNum!=0 && !string.IsNullOrWhiteSpace(x.CodeSent))
				.Select(x => x.CodeSent.Trim()).ToList();
			return claimToCheck;
		}

		///<summary>READS-RD6: GetClaimsToCheck through the OpenPMS API: each claim as Edit Claim reads it, up to four at once. Waits for the answers. A claim that is gone is left out. When a claim cannot
		///be read, the rest is not asked for: these are warnings, so what was read is enough to go on (logged, IDs only).</summary>
		public static List<ClaimToCheck> ReadClaimsToCheck(List<long> listClaimNums) {
			ClaimToCheck?[] arrayClaimsToCheck=new ClaimToCheck?[listClaimNums.Count];
			Parallel.For(0,listClaimNums.Count,new ParallelOptions { MaxDegreeOfParallelism=4 },(i,parallelLoopState) => {
				try {
					ClaimEditData? claimEditData=ClaimReads.Read(listClaimNums[i]);
					if(claimEditData==null) {
						return;
					}
					arrayClaimsToCheck[i]=MakeClaimToCheck(claimEditData.Claim,
						claimEditData.Claim.Attachments.Exists(x => claimEditData.DictImageTypes.TryGetValue(x.ActualFileName??"",out ImageType imageType) && imageType==ImageType.Radiograph),
						claimEditData.LoadData.ListInsPlans.Find(x => x.PlanNum==claimEditData.Claim.PlanNum),claimEditData.LoadData.ListClaimProcs);
				}
				catch(ApiException ex) {
					ApiLog.Write("READS-RD6: claim "+listClaimNums[i]+" could not be read for the warnings about attachments; Insurance Claims gives none for the rest. "+ex.ToLogLine());
					parallelLoopState.Stop();
				}
			});
			return arrayClaimsToCheck.Where(x => x!=null).Select(x => x!).ToList();
		}

		///<summary>The X12 report types (PWK01) in words, as the specification names them (ClearinghouseReportTypeCode).</summary>
		public static string GetTypeName(string reportType) {
			switch(reportType.ToUpperInvariant()) {
				case "B4": return "a referral form";
				case "DA": return "dental models";
				case "DG": return "a diagnostic report";
				case "EB": return "an explanation of benefits";
				case "OZ": return "support data";
				case "P6": return "periodontal charts";
				case "RB": return "radiographs";
				case "RR": return "a radiology report";
				case "XP": return "photographs";
				case "03": return "a narrative";
				default: return reportType;
			}
		}

		///<summary>The report types the claim shows in Edit Claim: the attachment boxes (EoB, Narrative, Perio Chart, Misc Support Data), the counts
		///(radiographs, images, models), the images in its list (support data) and its narrative text.</summary>
		public static HashSet<string> GetReportTypesOnClaim(Claim claim) {
			return GetReportTypesOnClaim(claim,hasRadiographImage:false);
		}

		///<summary>As GetReportTypesOnClaim(claim), and radiographs (RB) when an image in its list was attached from a radiograph (CLAIM-ENCLOSURES-2:
		///the 837 to the OpenPMS API says RB for it).</summary>
		public static HashSet<string> GetReportTypesOnClaim(Claim claim,bool hasRadiographImage) {
			HashSet<string> hashSetTypes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string flags=claim.AttachedFlags??"";
			if(flags.Contains("EoB")) {
				hashSetTypes.Add("EB");
			}
			if(flags.Contains("Perio")) {
				hashSetTypes.Add("P6");
			}
			if(flags.Contains("Note") || !string.IsNullOrWhiteSpace(claim.Narrative)) {
				hashSetTypes.Add("03");
			}
			if(flags.Contains("Misc") || claim.AttachedImages>0 || (claim.Attachments!=null && claim.Attachments.Count>0)) {
				hashSetTypes.Add("OZ");
			}
			if(claim.AttachedImages>0) {
				hashSetTypes.Add("XP");
			}
			if(claim.Radiographs>0 || hasRadiographImage) {
				hashSetTypes.Add("RB");
			}
			if(claim.AttachedModels>0) {
				hashSetTypes.Add("DA");
			}
			return hashSetTypes;
		}

		///<summary>The API's payer for a claim's carrier: the payer listing the CarrierNum, else the one listing the carrier's electronic ID (ignoring
		///case). Null when none does.</summary>
		public static ClearinghousePayer? FindPayer(IEnumerable<ClearinghousePayer> listPayers,long carrierNum,string electId) {
			List<ClearinghousePayer> listPayersAll=listPayers.ToList();
			ClearinghousePayer? clearinghousePayer=listPayersAll.FirstOrDefault(x => carrierNum!=0 && x.CarrierNums!=null && x.CarrierNums.Contains(carrierNum));
			if(clearinghousePayer!=null) {
				return clearinghousePayer;
			}
			string electIdTrimmed=(electId??"").Trim();
			if(electIdTrimmed=="") {
				return null;
			}
			return listPayersAll.FirstOrDefault(x => x.PayerIds.Any(y => string.Equals(y.Trim(),electIdTrimmed,StringComparison.OrdinalIgnoreCase)));
		}

		///<summary>The warning for one claim: each required report type the claim does not show, with the codes that need it, e.g. "Payer requires
		///radiographs for D2740/D2750". Recommended types and notes are not warnings. Empty when nothing is missing.</summary>
		public static string GetWarning(IEnumerable<GetClearinghousePayerAttachmentRequirementsResponseItemsItem> listItems,HashSet<string> hashSetTypesOnClaim) {
			//type -> the codes that require it, in the order asked
			Dictionary<string,List<string>> dictCodesByType=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
			List<string> listTypesInOrder=new List<string>();
			foreach(GetClearinghousePayerAttachmentRequirementsResponseItemsItem item in listItems) {
				foreach(string type in item.Required??new List<string>()) {
					if(string.IsNullOrWhiteSpace(type) || hashSetTypesOnClaim.Contains(type)) {
						continue;
					}
					if(!dictCodesByType.TryGetValue(type,out List<string>? listCodes)) {
						listCodes=new List<string>();
						dictCodesByType[type]=listCodes;
						listTypesInOrder.Add(type);
					}
					if(!listCodes.Contains(item.ProcCode,StringComparer.OrdinalIgnoreCase)) {
						listCodes.Add(item.ProcCode);
					}
				}
			}
			if(listTypesInOrder.Count==0) {
				return "";
			}
			return "Payer requires "+string.Join("; ",listTypesInOrder.Select(x => GetTypeName(x)+" for "+string.Join("/",dictCodesByType[x])));
		}

		///<summary>The warnings by ClaimNum for the claims (only those with a warning). funcListPayers is called once, and only when a claim has codes;
		///funcGetRequirements once per payer and code set. An API failure stops the checks and keeps the warnings found so far (logged, IDs only).
		///</summary>
		public static Dictionary<long,string> GetWarnings(IEnumerable<ClaimToCheck> listClaims,Func<List<ClearinghousePayer>> funcListPayers,
			Func<long,IReadOnlyCollection<string>,List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem>> funcGetRequirements)
		{
			Dictionary<long,string> dictWarnings=new Dictionary<long,string>();
			List<ClearinghousePayer>? listPayers=null;
			Dictionary<string,List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem>> dictAnswers=
				new Dictionary<string,List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem>>(StringComparer.Ordinal);
			try {
				foreach(ClaimToCheck claimToCheck in listClaims) {
					List<string> listCodes=claimToCheck.ListProcCodes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().ToUpperInvariant())
						.Distinct(StringComparer.Ordinal).OrderBy(x => x,StringComparer.Ordinal).ToList();//procedure codes are upper case (ADA)
					if(listCodes.Count==0) {
						continue;
					}
					listPayers??=funcListPayers();
					ClearinghousePayer? clearinghousePayer=FindPayer(listPayers,claimToCheck.CarrierNum,claimToCheck.ElectId);
					if(clearinghousePayer==null) {
						continue;//a payer the API does not know: nothing to check
					}
					string key=clearinghousePayer.PayerNum.ToString(CultureInfo.InvariantCulture)+"|"+string.Join(",",listCodes);
					if(!dictAnswers.TryGetValue(key,out List<GetClearinghousePayerAttachmentRequirementsResponseItemsItem>? listItems)) {
						listItems=funcGetRequirements(clearinghousePayer.PayerNum,listCodes);
						dictAnswers[key]=listItems;
					}
					string warning=GetWarning(listItems,claimToCheck.HashSetTypesOnClaim);
					if(warning!="") {
						dictWarnings[claimToCheck.ClaimNum]=warning;
					}
				}
			}
			catch(ClearinghouseApiNotServedException) {
				ApiLog.Write("CH-ATTACH: the API does not serve the payers' attachment requirements; Send Claims gives no requirement warnings.");
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-ATTACH: the payers' attachment requirements could not be read; Send Claims gives no requirement warnings for the rest. "
					+ex.ToLogLine());
			}
			return dictWarnings;
		}
	}
}
