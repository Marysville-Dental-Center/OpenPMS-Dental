// READS-INSPAY (docs/port-notes/READS-INSPAY.md): insurance payments, their claims and claims without a payment in a scratch database, and getClaimPaymentEdit, listInsurancePayments and listOutstandingClaims
// from a stand-in over the same rows. The facts of the answers are read here by themselves, not by the program's own queries of the windows. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	internal sealed class InsurancePaymentDb {
		public static readonly DateTime DATE=new DateTime(2026,11,20);
		public B.Patient Anna=null!;
		public B.Patient Ben=null!;
		public B.Clinic ClinicNorth=null!;
		public B.Clinic ClinicSouth=null!;
		public long PayGroupOther;
		///<summary>Not finished: 200.00 with claims of 130.00 and 50.00, whose numbers are 2 and 5; the numbers have gaps.</summary>
		public long PaymentPartial;
		///<summary>Finished: 90.00, on an automatic deposit of its own, with an EOB.</summary>
		public long PaymentDone;
		public long ClaimAttachedFirst;
		public long ClaimAttachedSecond;
		///<summary>Of PaymentDone; the same work has a claim to a second insurance.</summary>
		public long ClaimDone;
		public long ClaimSent;
		///<summary>Received with 20.00 that are on no payment, of Ben, at the other clinic.</summary>
		public long ClaimWaiting;
		///<summary>With a claim to each of Anna's two insurances.</summary>
		public long ProcNumTwice;
		private long _defNumPayType;
		private readonly Dictionary<string,(long planNum,long insSubNum)> _dictPlans=new Dictionary<string,(long,long)>();
		private int _count;

		public static InsurancePaymentDb Fill() {
			InsurancePaymentDb insurancePaymentDb=new InsurancePaymentDb();
			insurancePaymentDb.FillAll();
			return insurancePaymentDb;
		}

		private B.Patient AddPatient(string fName) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,MiddleI="Q",PatStatus=B.PatientStatus.Patient,PriProv=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=B.Defs.GetDefsForCategory(B.DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		private B.Clinic AddClinic(string description,string abbr) {
			B.Clinic clinic=new B.Clinic { Description=description,Abbr=abbr,ItemOrder=_count++ };
			clinic.ClinicNum=Crud.ClinicCrud.Insert(clinic);
			return clinic;
		}

		private void AddPlan(string carrierName) {
			long carrierNum=Crud.CarrierCrud.Insert(new B.Carrier { CarrierName=carrierName });
			long planNum=Crud.InsPlanCrud.Insert(new B.InsPlan { CarrierNum=carrierNum,GroupName="Example Group" });
			_dictPlans[carrierName]=(planNum,Crud.InsSubCrud.Insert(new B.InsSub { PlanNum=planNum,Subscriber=Anna.PatNum,SubscriberID="SUB"+planNum }));
		}

		public long AddPayment(DateTime date,double amount,string carrierName,Action<B.ClaimPayment>? action=null) {
			B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=date,CheckAmt=amount,CheckNum="10"+(++_count),CarrierName=carrierName,PayType=_defNumPayType,SecDateEntry=date };
			action?.Invoke(claimPayment);
			return Crud.ClaimPaymentCrud.Insert(claimPayment);
		}

		///<summary>With one row for each amount. claimPaymentNum: 0 for none.</summary>
		public long AddClaim(B.Patient patient,string carrierName,DateTime date,string claimStatus,long clinicNum,double[] arrayAmounts,long claimPaymentNum=0,int paymentRow=0,string claimType="P",long procNum=0) {
			(long planNum,long insSubNum)=_dictPlans[carrierName];
			long claimNum=Crud.ClaimCrud.Insert(new B.Claim { PatNum=patient.PatNum,DateService=date,ClaimType=claimType,ClaimStatus=claimStatus,PlanNum=planNum,InsSubNum=insSubNum,ProvTreat=patient.PriProv,
				ProvBill=patient.PriProv,ClinicNum=clinicNum,ClaimFee=250+(++_count),ClaimIdentifier=patient.PatNum+"/S"+_count,DateReceived=claimStatus=="R" ? DATE : DateTime.MinValue });
			foreach(double amount in arrayAmounts) {
				Crud.ClaimProcCrud.Insert(new B.ClaimProc { ClaimNum=claimNum,PatNum=patient.PatNum,ProcNum=procNum,PlanNum=planNum,InsSubNum=insSubNum,ProvNum=patient.PriProv,ClinicNum=clinicNum,
					Status=claimStatus=="R" ? B.ClaimProcStatus.Received : B.ClaimProcStatus.NotReceived,InsPayAmt=amount,ProcDate=date,DateCP=claimStatus=="R" ? DATE : DateTime.MinValue,
					ClaimPaymentNum=claimPaymentNum,PaymentRow=paymentRow,WriteOffEst=-1,WriteOffEstOverride=-1 });
			}
			return claimNum;
		}

		private void FillAll() {
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,false);
			B.Prefs.UpdateBoolNoCache(B.PrefName.ShowAutoDeposit,true);
			B.Prefs.UpdateBoolNoCache(B.PrefName.PromptForSecondaryClaim,false);
			B.Prefs.UpdateBoolNoCache(B.PrefName.AgingCalculateOnBatchClaimReceipt,false);
			ClinicNorth=AddClinic("North clinic","North");
			ClinicSouth=AddClinic("South clinic","South");
			long defNumAccount=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.AutoDeposit,ItemName="Sample account",ItemValue="0001" });
			PayGroupOther=Crud.DefCrud.Insert(new B.Def { Category=B.DefCat.ClaimPaymentGroups,ItemName="Other group",ItemOrder=9 });
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_defNumPayType=B.Defs.GetDefsForCategory(B.DefCat.InsurancePaymentType,true)[0].DefNum;
			Anna=AddPatient("Anna");
			Ben=AddPatient("Ben");
			AddPlan("Fictional Dental");
			AddPlan("Sample Mutual");
			PaymentPartial=AddPayment(DATE,200,"Fictional Dental",x => { x.IsPartial=true;x.ClinicNum=ClinicNorth.ClinicNum;x.BankBranch="98-1";x.Note="Sample check note";x.DateIssued=DATE.AddDays(-2); });
			ClaimAttachedSecond=AddClaim(Ben,"Fictional Dental",DATE.AddDays(-9),"R",ClinicSouth.ClinicNum,new[] { 50d },PaymentPartial,5);
			ClaimAttachedFirst=AddClaim(Anna,"Fictional Dental",DATE.AddDays(-10),"R",ClinicNorth.ClinicNum,new[] { 100d,30d },PaymentPartial,2);
			long depositNum=Crud.DepositCrud.Insert(new B.Deposit { DateDeposit=DATE.AddDays(-1),Amount=90,Batch="B7",DepositAccountNum=defNumAccount,BankAccountInfo="",Memo="" });
			PaymentDone=AddPayment(DATE.AddDays(-1),90,"Sample Mutual",x => { x.DepositNum=depositNum;x.PayGroup=PayGroupOther; });
			long codeNum=Crud.ProcedureCodeCrud.Insert(new B.ProcedureCode { ProcCode="D2391",Descript="Example",AbbrDesc="Ex",ProcCat=B.Defs.GetDefsForCategory(B.DefCat.ProcCodeCats,true)[0].DefNum });
			ProcNumTwice=Crud.ProcedureCrud.Insert(new B.Procedure { PatNum=Anna.PatNum,CodeNum=codeNum,ProcStatus=B.ProcStat.C,ProcDate=DATE.AddDays(-12),ProcFee=180,ProvNum=Anna.PriProv,UnitQty=1 });
			ClaimDone=AddClaim(Anna,"Sample Mutual",DATE.AddDays(-12),"R",ClinicNorth.ClinicNum,new[] { 90d },PaymentDone,1,procNum:ProcNumTwice);
			AddClaim(Anna,"Fictional Dental",DATE.AddDays(-12),"W",ClinicNorth.ClinicNum,new[] { 0d },claimType:"S",procNum:ProcNumTwice);
			Crud.EobAttachCrud.Insert(new B.EobAttach { ClaimPaymentNum=PaymentDone,FileName="sample.jpg",DateTCreated=DATE,RawBase64="" });
			ClaimSent=AddClaim(Anna,"Sample Mutual",DATE.AddDays(-5),"S",ClinicNorth.ClinicNum,new[] { 0d });
			ClaimWaiting=AddClaim(Ben,"Fictional Dental",DATE.AddDays(-30),"R",ClinicSouth.ClinicNum,new[] { 20d });
			AddClaim(Ben,"Fictional Dental",DATE.AddDays(-4),"S",0,new[] { 0d });
			AddClaim(Ben,"Fictional Dental",DATE.AddDays(-3),"S",0,new[] { 0d },claimType:"PreAuth");//not one that is paid
			AddPayment(DATE.AddDays(-3),15.5,"Fictional Dental");
			AddPayment(DATE.AddDays(-3),20,"Sample Mutual",x => x.ClinicNum=ClinicSouth.ClinicNum);
			AddPayment(DATE.AddYears(-1),33,"Fictional Dental",x => x.Note="Of the year before");
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}

		#region As the API has it
		private static string? ToDate(DateTime dateTime) {
			return dateTime.Year<1880 ? null : dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static JsonObject MakeClaim(B.Claim claim,double insPayAmt) {
			B.Patient patient=Crud.PatientCrud.SelectOne(claim.PatNum);
			B.Carrier carrier=Crud.CarrierCrud.SelectOne(Crud.InsPlanCrud.SelectOne(claim.PlanNum).CarrierNum);
			return new JsonObject { ["ClaimNum"]=claim.ClaimNum,["PatNum"]=claim.PatNum,["PatName"]=patient.LName+", "+patient.FName,["CarrierName"]=carrier.CarrierName,["DateService"]=ToDate(claim.DateService),
				["ProvTreat"]=claim.ProvTreat,["ClinicNum"]=claim.ClinicNum==0 ? (long?)null : claim.ClinicNum,["ClaimStatus"]=claim.ClaimStatus,["ClaimIdentifier"]=claim.ClaimIdentifier,
				["FeeBilled"]=(decimal)claim.ClaimFee,["InsPayAmt"]=(decimal)insPayAmt };
		}

		private static JsonObject MakeCovers(IEnumerable<JsonObject> listClaims) {
			return new JsonObject { ["PatNums"]=new JsonArray(listClaims.Select(x => (long)x["PatNum"]!).Distinct().OrderBy(x => x).Select(x => (JsonNode)x).ToArray()) };
		}

		///<summary>Null: there is no such payment. With its secondary claims; the stand-in takes them out when they are not asked for.</summary>
		private static JsonObject MakePayment(B.ClaimPayment claimPayment) {
			List<B.ClaimProc> listClaimProcs=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE ClaimPaymentNum="+claimPayment.ClaimPaymentNum);
			List<JsonObject> listClaims=listClaimProcs.GroupBy(x => x.ClaimNum).OrderBy(x => x.First().PaymentRow).Select(x => MakeClaim(Crud.ClaimCrud.SelectOne(x.Key),x.Sum(y => y.InsPayAmt))).ToList();
			for(int i=0;i<listClaims.Count;i++) {
				listClaims[i]["PaymentRow"]=i+1;
			}
			List<long> listProcNums=listClaimProcs.Select(x => x.ProcNum).Where(x => x!=0).ToList();
			List<JsonObject> listSecondary=new List<JsonObject>();
			foreach(B.ClaimProc claimProc in listProcNums.SelectMany(x => Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE ProcNum="+x)).Where(x => x.ClaimNum!=0 && x.ClaimPaymentNum!=claimPayment.ClaimPaymentNum)) {
				B.Patient patient=Crud.PatientCrud.SelectOne(claimProc.PatNum);
				if(Crud.ClaimCrud.SelectOne(claimProc.ClaimNum).ClaimType=="S") {
					listSecondary.Add(new JsonObject { ["PatNum"]=claimProc.PatNum,["PatName"]=patient.LName+", "+patient.FName,["ProcDate"]=ToDate(claimProc.ProcDate) });
				}
			}
			B.Deposit? deposit=claimPayment.DepositNum==0 ? null : Crud.DepositCrud.SelectOne(claimPayment.DepositNum);
			JsonObject jsonObjectPayment=ApiRowValues.ToJson(ApiRowTables.Get<B.ClaimPayment>(),claimPayment);
			jsonObjectPayment["ETag"]="\"payment-"+claimPayment.ClaimPaymentNum+"\"";
			return new JsonObject {
				["ClaimPaymentNum"]=claimPayment.ClaimPaymentNum,["ClaimPayment"]=jsonObjectPayment,["HasEob"]=HasEob(claimPayment.ClaimPaymentNum),
				["Deposit"]=deposit==null ? null : new JsonObject { ["DepositNum"]=deposit.DepositNum,["DateDeposit"]=ToDate(deposit.DateDeposit),["DepositAccountNum"]=deposit.DepositAccountNum,
					["Amount"]=(decimal)deposit.Amount,["Batch"]=deposit.Batch,["IsAuto"]=deposit.DepositAccountNum>0 },
				["Claims"]=ScreenPractice.ToArray(listClaims),["TotalAttached"]=(decimal)listClaimProcs.Sum(x => x.InsPayAmt),["Covers"]=MakeCovers(listClaims),
				["SecondaryClaims"]=ScreenPractice.ToArray(listSecondary),
			};
		}

		private static bool HasEob(long claimPaymentNum) {
			return Crud.EobAttachCrud.SelectMany("SELECT * FROM eobattach WHERE ClaimPaymentNum="+claimPaymentNum).Count>0;
		}

		///<summary>What the stand-in answers from now on, as the database has it now.</summary>
		public static void Give(InsurancePaymentPractice insurancePaymentPractice) {
			List<B.ClaimPayment> listClaimPayments=Crud.ClaimPaymentCrud.SelectMany("SELECT * FROM claimpayment ORDER BY CheckDate,ClaimPaymentNum");
			List<JsonObject> listOutstanding=new List<JsonObject>();
			foreach(B.Claim claim in Crud.ClaimCrud.SelectMany("SELECT * FROM claim WHERE ClaimType!='PreAuth' AND ClaimStatus IN ('S','R')")) {
				List<B.ClaimProc> listClaimProcs=Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE ClaimNum="+claim.ClaimNum);
				if(listClaimProcs.Any(x => x.ClaimPaymentNum==0 && x.InsPayAmt!=0) || (claim.ClaimStatus=="S" && listClaimProcs.All(x => x.ClaimPaymentNum==0))) {
					listOutstanding.Add(MakeClaim(claim,listClaimProcs.Sum(x => x.InsPayAmt)));
				}
			}
			Dictionary<long,JsonObject> dictPayments=listClaimPayments.ToDictionary(x => x.ClaimPaymentNum,MakePayment);
			List<JsonObject> listPayments=listClaimPayments.Select(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.ClaimPayment>(),x);
				jsonObject["HasEob"]=HasEob(x.ClaimPaymentNum);
				return jsonObject;
			}).ToList();
			insurancePaymentPractice.Take(dictPayments,listPayments,listOutstanding);
		}

		///<summary>"claim:payment row" of the payment's rows.</summary>
		public static string GetRows(long claimPaymentNum) {
			return string.Join(" ",Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE ClaimPaymentNum="+claimPaymentNum+" ORDER BY PaymentRow,ClaimNum").Select(x => x.ClaimNum+":"+x.PaymentRow).Distinct());
		}
		#endregion As the API has it
	}

	///<summary>The three questions of the insurance payment windows.</summary>
	internal sealed class InsurancePaymentPractice:ScreenPractice {
		private const string LIST="/api/v1/claimpayments/List";
		private const string OUTSTANDING="/api/v1/claims/Outstanding";
		private readonly object _lockFacts=new object();
		private Dictionary<long,JsonObject> _dictPayments=new Dictionary<long,JsonObject>();
		private List<JsonObject> _listPayments=new List<JsonObject>();
		private List<JsonObject> _listOutstanding=new List<JsonObject>();
		///<summary>Of the lists: the newest rows, counted back by whole days.</summary>
		public volatile int PageSize=1000;
		///<summary>While set, the older pages wait for it.</summary>
		public volatile ManualResetEventSlim? HoldOlder;
		///<summary>While set, the answers for a payment wait for it.</summary>
		public volatile ManualResetEventSlim? HoldPayment;
		///<summary>While set, the answers with the outstanding claims wait for it.</summary>
		public volatile ManualResetEventSlim? HoldOutstanding;
		///<summary>Left out of the answer.</summary>
		public volatile string PartMissing="";

		public InsurancePaymentPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		public void Take(Dictionary<long,JsonObject> dictPayments,List<JsonObject> listPayments,List<JsonObject> listOutstanding) {
			lock(_lockFacts) {
				_dictPayments=dictPayments;
				_listPayments=listPayments;
				_listOutstanding=listOutstanding;
			}
		}

		public static string PathOf(long claimPaymentNum) {
			return "/api/v1/claimpayments/"+claimPaymentNum+"/Edit";
		}

		protected override bool IsOfScreen(string path) {
			return path==LIST || path==OUTSTANDING || (path.StartsWith("/api/v1/claimpayments/",StringComparison.Ordinal) && path.EndsWith("/Edit",StringComparison.Ordinal));
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			if(dictQuery.ContainsKey("ItemsBefore")) {
				HoldOlder?.Wait(TimeSpan.FromSeconds(20));
			}
			(path==LIST ? null : path==OUTSTANDING ? HoldOutstanding : HoldPayment)?.Wait(TimeSpan.FromSeconds(20));
			JsonObject? jsonObject;
			lock(_lockFacts) {
				jsonObject=path==LIST ? MakeList(dictQuery) : path==OUTSTANDING ? MakeOutstanding(dictQuery) : MakePayment(path,dictQuery);
			}
			if(jsonObject!=null && PartMissing!="") {
				jsonObject.Remove(PartMissing);
			}
			return jsonObject;
		}

		private JsonObject? MakePayment(string path,Dictionary<string,string> dictQuery) {
			long claimPaymentNum=long.Parse(path=="" ? dictQuery["ClaimPaymentNum"] : path.Split('/')[4],CultureInfo.InvariantCulture);
			if(!_dictPayments.TryGetValue(claimPaymentNum,out JsonObject? jsonObject)) {
				return null;
			}
			jsonObject=(JsonObject)jsonObject.DeepClone();
			if(dictQuery.GetValueOrDefault("Parts")!="SecondaryClaims") {
				jsonObject.Remove("SecondaryClaims");
			}
			return jsonObject;
		}

		private JsonObject MakeList(Dictionary<string,string> dictQuery) {
			string DateOf(JsonObject x) => (string?)x["CheckDate"]??"0001-01-01";
			return MakePage(_listPayments.Where(x => string.CompareOrdinal(DateOf(x),dictQuery["DateFrom"])>=0 && string.CompareOrdinal(DateOf(x),dictQuery["DateTo"])<=0
				&& (!dictQuery.ContainsKey("ClinicNum") || dictQuery["ClinicNum"]==x["ClinicNum"]?.ToString()) && (!dictQuery.ContainsKey("PayGroup") || dictQuery["PayGroup"]==x["PayGroup"]?.ToString())),DateOf,dictQuery);
		}

		private JsonObject MakeOutstanding(Dictionary<string,string> dictQuery) {
			if(dictQuery.Keys.Any(x => x!="CarrierName" && x!="ItemsBefore")) {
				throw new InvalidOperationException("A name or an identifier is in the address.");
			}
			JsonObject jsonObject=MakePage(_listOutstanding.Where(x => ((string)x["CarrierName"]!).Contains(dictQuery.GetValueOrDefault("CarrierName",""),StringComparison.OrdinalIgnoreCase)),
				x => (string?)x["DateService"]??"0001-01-01",dictQuery);
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(jsonObject["Items"]!.AsArray().Select(x => (long)x!["PatNum"]!).Distinct().OrderBy(x => x).Select(x => (JsonNode)x).ToArray()) };
			return jsonObject;
		}

		private JsonObject MakePage(IEnumerable<JsonObject> listItems,Func<JsonObject,string> funcGetDate,Dictionary<string,string> dictQuery) {
			List<JsonObject> listLeft=listItems.Where(x => !dictQuery.ContainsKey("ItemsBefore") || string.CompareOrdinal(funcGetDate(x),dictQuery["ItemsBefore"])<0).ToList();
			List<string> listDates=listLeft.Select(funcGetDate).OrderByDescending(x => x,StringComparer.Ordinal).ToList();
			string dateFrom=listDates.Count<=PageSize ? "" : listDates[PageSize-1];
			List<JsonObject> listPage=listLeft.Where(x => string.CompareOrdinal(funcGetDate(x),dateFrom)>=0).ToList();
			return new JsonObject { ["Items"]=ScreenPractice.ToArray(listPage.Select(x => (JsonObject)x.DeepClone())),["ItemsNext"]=listPage.Count==listLeft.Count ? null : dateFrom };
		}
	}
}
