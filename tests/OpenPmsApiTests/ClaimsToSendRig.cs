// READS-RD6 (docs/port-notes/READS-RD6.md, part 2; docs/specs/api-reads.md, section 15): getClaimsToSend and getClaimHistory from a stand-in, over the rows of a scratch database. The facts of the answers are
// read here by themselves, not by the program's own reading of the window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	///<summary>Both lists; a list is replaced, never changed in place, as the server's threads read it.</summary>
	internal sealed class ClaimsToSendPractice:ScreenPractice {
		public const string PathToSend="/api/v1/claims/ToSend";
		public const string PathHistory="/api/v1/claims/History";
		///<summary>As many transactions as one answer has, at least; whole days.</summary>
		public int CountHistoryMax=1000;
		public volatile List<ClaimToSend> ListToSend=new List<ClaimToSend>();
		public volatile List<ClaimHistoryItem> ListHistory=new List<ClaimHistoryItem>();
		///<summary>Left out of the answer of the claims, as "Items" or "Items.PatName".</summary>
		public volatile string PartMissing="";

		public ClaimsToSendPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path==PathToSend || path==PathHistory;
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			return path==PathHistory ? MakeHistory(dictQuery) : MakeToSend();
		}

		public JsonObject MakeToSend() {
			JsonObject jsonObject=new JsonObject { ["Items"]=ToArray(ListToSend.Select(x => ToNode(x))),
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(ListToSend.Where(x => x.PatNum!=null).Select(x => (JsonNode)x.PatNum!.Value).Distinct().ToArray()) } };
			if(PartMissing.StartsWith("Items.",StringComparison.Ordinal)) {
				jsonObject["Items"]![0]!.AsObject().Remove(PartMissing.Substring(6));
			}
			else if(PartMissing!="") {
				jsonObject.Remove(PartMissing);
			}
			return jsonObject;
		}

		public JsonObject MakeHistory(Dictionary<string,string> dictQuery) {
			string DayOf(ClaimHistoryItem item) => item.DateTimeTrans!.Value.ToLocalTime().ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string[] arrayTypes=dictQuery["Types"].Split(',');
			List<ClaimHistoryItem> listItems=ListHistory.Where(x => arrayTypes.Contains(x.Etype) && string.CompareOrdinal(DayOf(x),dictQuery["DateFrom"])>=0 && string.CompareOrdinal(DayOf(x),dictQuery["DateTo"])<=0
				&& (!dictQuery.ContainsKey("ItemsBefore") || string.CompareOrdinal(DayOf(x),dictQuery["ItemsBefore"])<0)).OrderBy(x => x.DateTimeTrans).ToList();
			string? dayFirst=listItems.Count<=CountHistoryMax ? null : DayOf(listItems[listItems.Count-CountHistoryMax]);
			return new JsonObject { ["Items"]=ToArray(listItems.Where(x => dayFirst==null || string.CompareOrdinal(DayOf(x),dayFirst)>=0).Select(x => ToNode(x))),
				["ItemsNext"]=dayFirst!=null && string.CompareOrdinal(DayOf(listItems[0]),dayFirst)<0 ? dayFirst : null };
		}

		///<summary>As the database has them now, while the program still reads it there.</summary>
		public static List<ClaimToSend> ReadToSend() {
			return Crud.ClaimCrud.SelectMany("SELECT claim.* FROM claim INNER JOIN patient ON patient.PatNum=claim.PatNum WHERE ClaimStatus IN('W','P') "
				+"ORDER BY claim.DateService,patient.LName,patient.FName,claim.ClaimNum").Select(MakeToSendItem).ToList();
		}

		private static ClaimToSend MakeToSendItem(B.Claim claim) {
			B.Patient patient=Crud.PatientCrud.SelectOne(claim.PatNum);
			B.Carrier carrier=Crud.CarrierCrud.SelectOne(Crud.InsPlanCrud.SelectOne(claim.PlanNum).CarrierNum);
			List<long> listCodeNums=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE ClaimNum="+claim.ClaimNum+" AND ProcNum>0 ORDER BY ClaimProcNum")
				.Select(x => Crud.ProcedureCrud.SelectOne(x.ProcNum).CodeNum).ToList();
			B.PatPlan? patPlan=Crud.PatPlanCrud.SelectMany("SELECT * FROM patplan WHERE PatNum="+claim.PatNum+" AND InsSubNum="+claim.InsSubNum+" ORDER BY Ordinal").FirstOrDefault();
			long clearinghouseNum=B.Clearinghouses.AutomateClearinghouseHqSelection(carrier.ElectID,claim.MedType);
			return new ClaimToSend { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,PatName=patient.LName+", "+patient.FName+(patient.MiddleI=="" ? "" : " "+patient.MiddleI),ClaimStatus=claim.ClaimStatus,
				DateService=DateOnly.FromDateTime(claim.DateService),CarrierName=carrier.CarrierName,CarrierNum=carrier.CarrierNum,ClinicNum=claim.ClinicNum==0 ? (long?)null : claim.ClinicNum,ProvTreat=claim.ProvTreat==0 ? (long?)null : claim.ProvTreat,
				MedType=claim.MedType.ToString(),NoSendElect=carrier.NoSendElect.ToString(),ClearinghouseNum=clearinghouseNum==0 ? (long?)null : clearinghouseNum,Ordinal=patPlan?.Ordinal??0,
				CanSendElect=carrier.NoSendElect==B.NoSendElectType.SendElect || (carrier.NoSendElect==B.NoSendElectType.NoSendSecondaryElect && patPlan?.Ordinal==1),
				ProcCodes=listCodeNums.Select(x => Crud.ProcedureCodeCrud.SelectOne(x).ProcCode).ToList(),CustomTracking=claim.CustomTracking==0 ? (long?)null : claim.CustomTracking,
				SecDateTEdit=new DateTimeOffset(claim.SecDateTEdit) };
		}

		public static List<ClaimHistoryItem> ReadHistory() {
			return Crud.EtransCrud.SelectMany("SELECT * FROM etrans ORDER BY DateTimeTrans").Select(x => {
				B.Patient? patient=x.PatNum==0 ? null : Crud.PatientCrud.SelectOne(x.PatNum);
				long? OrNull(long key) => key==0 ? (long?)null : key;
				return new ClaimHistoryItem { EtransNum=x.EtransNum,DateTimeTrans=new DateTimeOffset(x.DateTimeTrans),Etype=x.Etype.ToString(),PatNum=OrNull(x.PatNum),
					PatName=patient==null ? x.PatientNameRaw : patient.LName+", "+patient.FName,CarrierName=x.CarrierNum==0 ? x.CarrierNameRaw : Crud.CarrierCrud.SelectOne(x.CarrierNum).CarrierName,
					Clearinghouse=x.ClearingHouseNum==0 ? "" : Crud.ClearinghouseCrud.SelectOne(x.ClearingHouseNum).Description,ClaimNum=OrNull(x.ClaimNum),AckCode=x.AckCode,Note=x.Note,UserNum=OrNull(x.UserNum),
					OfficeSequenceNumber=x.OfficeSequenceNumber,CarrierTransCounter=x.CarrierTransCounter,TranSetId835=x.TranSetId835,EtransMessageTextNum=OrNull(x.EtransMessageTextNum) };
			}).ToList();
		}
	}
}
