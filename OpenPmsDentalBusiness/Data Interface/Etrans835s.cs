using CodeBase;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class Etrans835s{

		#region Methods - Get
		///<summary></summary>
		public static List<Etrans835> GetByEtransNums(params long[] arrayEtransNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Etrans835>>(MethodBase.GetCurrentMethod(),arrayEtransNums);
			}
			if(arrayEtransNums.Length==0) {
				return new List<Etrans835>();
			}
			string command="SELECT * FROM etrans835 WHERE EtransNum IN("+string.Join(",",arrayEtransNums)+")";
			return Crud.Etrans835Crud.SelectMany(command);
		}

		///<summary>All parameters are optional and will be excluded from the query if not set.
		///Strings are considered not set if blank, dates are considered not set if equal to DateTime.MinVal, decimals are not set if negative.
		///An ERA whose amount can't be read passes insPaidMin and insPaidMax: it is stored with 0, and staff would never see the payment.</summary>
		public static List<Etrans835> GetFiltered(DateTime dateFrom,DateTime dateTo,string carrierName,string checkTraceNum,decimal insPaidMin,decimal insPaidMax,
			string controlId,List<X835AutoProcessed> listAutoProcessedStatuses=null,bool DoIncludeAcknolwedged=true,params X835Status[] arrayStatuses)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Etrans835>>(MethodBase.GetCurrentMethod(),dateFrom,dateTo,carrierName,checkTraceNum,
					insPaidMin,insPaidMax,controlId,listAutoProcessedStatuses,DoIncludeAcknolwedged,arrayStatuses);
			}
			string command="SELECT * FROM etrans835 "
				+"INNER JOIN etrans on etrans.EtransNum=etrans835.EtransNum ";
			List<string> listJoinClauses=new List<string>();
			if(carrierName!="") {
				listJoinClauses.Add("LOWER(TRIM(etrans835.PayerName)) LIKE '%"+POut.String(carrierName.ToLower().Trim())+"%'");
			}
			if(checkTraceNum!="") {
				listJoinClauses.Add("LOWER(TRIM(etrans835.TransRefNum)) LIKE '%"+POut.String(checkTraceNum.ToLower().Trim())+"%'");
			}
			if(insPaidMin >= 0) {
				listJoinClauses.Add("(etrans835.InsPaid >= "+POut.Decimal(insPaidMin)+" OR etrans835.InsPaid=0)");//Of those with 0, the ones whose amount can be read are taken out below.
			}
			if(insPaidMax >= 0) {
				listJoinClauses.Add("etrans835.InsPaid <= "+POut.Decimal(insPaidMax));
			}
			if(controlId!="") {
				listJoinClauses.Add("LOWER(TRIM(etrans835.ControlId)) LIKE '%"+POut.String(controlId.ToLower().Trim())+"%'");
			}
			if(arrayStatuses.Length > 0) {
				listJoinClauses.Add("etrans835.Status IN ("+string.Join(",",arrayStatuses.Select(x => (int)x))+")");
			}
			if(!DoIncludeAcknolwedged) {
				listJoinClauses.Add("etrans835.IsApproved="+POut.Bool(false));
			}
			if(!listAutoProcessedStatuses.IsNullOrEmpty()) {
				listJoinClauses.Add("etrans835.AutoProcessed IN ("+string.Join(",",listAutoProcessedStatuses.Select(x => (int)x))+")");
			}
			if(listJoinClauses.Count > 0) {
				command+=" AND "+string.Join(" AND ",listJoinClauses);
			}
			List<string> listWhereClauses=new List<string>();
			if(dateFrom!=DateTime.MinValue) {
				listWhereClauses.Add(DbHelper.DtimeToDate("etrans.DateTimeTrans")+" >= "+POut.Date(dateFrom));
			}
			if(dateTo!=DateTime.MinValue) {
				listWhereClauses.Add(DbHelper.DtimeToDate("etrans.DateTimeTrans")+" <= "+POut.Date(dateTo));
			}
			if(listWhereClauses.Count > 0) {
				command+=" WHERE "+string.Join(" AND ",listWhereClauses);
			}
			List<Etrans835> listEtrans835s=Crud.Etrans835Crud.SelectMany(command);
			if(insPaidMin>0) {
				List<Etrans835> listEtrans835sZero=listEtrans835s.FindAll(x => CompareDouble.IsZero(x.InsPaid));
				HashSet<long> hashSetNotRead=GetEtransNumsAmountNotRead(Etranss.GetMany(listEtrans835sZero.Select(x => x.EtransNum).ToArray()),listEtrans835sZero);
				listEtrans835s.RemoveAll(x => CompareDouble.IsZero(x.InsPaid) && !hashSetNotRead.Contains(x.EtransNum));
			}
			return listEtrans835s;
		}

		///<summary>The EtransNums of those that don't say how much was paid, or where it can't be read. Such a one is stored with 0, so only the files of those are read, a part at a time.</summary>
		public static HashSet<long> GetEtransNumsAmountNotRead(List<Etrans> listEtrans,List<Etrans835> listEtrans835s) {
			Meth.NoCheckMiddleTierRole();
			const int messagesAtOnce=100;
			HashSet<long> hashSetZero=new HashSet<long>(listEtrans835s.Where(x => CompareDouble.IsZero(x.InsPaid)).Select(x => x.EtransNum));
			List<IGrouping<long,Etrans>> listGroups=listEtrans.Where(x => x.EtransMessageTextNum!=0 && hashSetZero.Contains(x.EtransNum)).GroupBy(x => x.EtransMessageTextNum).ToList();
			HashSet<long> hashSetNotRead=new HashSet<long>();
			for(int i=0;i<listGroups.Count;i+=messagesAtOnce) {
				List<IGrouping<long,Etrans>> listGroupsPart=listGroups.Skip(i).Take(messagesAtOnce).ToList();
				Dictionary<long,string> dictMessageTexts=EtransMessageTexts.GetMessageTexts(listGroupsPart.Select(x => x.Key).ToList());
				foreach(IGrouping<long,Etrans> group in listGroupsPart) {
					if(!dictMessageTexts.TryGetValue(group.Key,out string messageText835) || !IsPaymentAmountNotRead(messageText835,"",null)) {//All payments of the file first: most often they can all be read.
						continue;
					}
					hashSetNotRead.UnionWith(group.Where(x => IsPaymentAmountNotRead(messageText835,x.TranSetId835,x)).Select(x => x.EtransNum));
				}
			}
			return hashSetNotRead;
		}
		#endregion Methods - Get

		#region Methods - Modify
		///<summary></summary>
		public static long Insert(Etrans835 etrans835){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				etrans835.Etrans835Num=Meth.GetLong(MethodBase.GetCurrentMethod(),etrans835);
				return etrans835.Etrans835Num;
			}
			return Crud.Etrans835Crud.Insert(etrans835);
		}

		///<summary></summary>
		public static void Update(Etrans835 etrans835,Etrans835 oldEtrans835){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),etrans835,oldEtrans835);
				return;
			}
			Crud.Etrans835Crud.Update(etrans835,oldEtrans835);
		}

		public static void Upsert(Etrans835 etrans835,X835 x835,X835AutoProcessed newAutoProcessedStatus=X835AutoProcessed.None) {
			Etrans835 oldEtrans835=etrans835.Copy();
			if(newAutoProcessedStatus!=X835AutoProcessed.None) {
				etrans835.AutoProcessed=newAutoProcessedStatus;
			}
			etrans835.PayerName=x835.PayerName;
			etrans835.TransRefNum=x835.TransRefNum;
			etrans835.InsPaid=(double)x835.InsPaid;
			etrans835.ControlId=x835.ControlId;
			etrans835.PaymentMethodCode=x835.PaymentMethodCode;
			List<string> listPatNames=x835.ListClaimsPaid.Select(x => x.PatientName.ToString()).Distinct().ToList();
			etrans835.PatientName=(listPatNames.Count>0 ? listPatNames[0] : "");
			if(listPatNames.Count>1) {
				etrans835.PatientName="("+POut.Long(listPatNames.Count)+")";
			}
			etrans835.Status=x835.GetStatus();
			if(etrans835.Etrans835Num==0) {
				Insert(etrans835);
			}
			else {
				Update(etrans835,oldEtrans835);
			}
		}

		///<summary>After an insurance payment was saved with another check number, or claims were attached to it: the stored status, which the list of ERAs shows, of the ERAs of its claims, as when the ERA
		///window is closed. Of those with the payment's number the ones that are not finalized, and those with the number it had before (checkNumOld), which may have been entered by that number only.
		///The payment is saved already, so a failure is only logged. The OpenPMS API does the same in its own saves of a payment.</summary>
		public static void UpdateStatusesForPayment(long claimPaymentNum,string checkNum,string checkNumOld="") {
			if((string.IsNullOrWhiteSpace(checkNum) && string.IsNullOrWhiteSpace(checkNumOld)) || Api.ApiClaims.IsClaimsAreaServed()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),claimPaymentNum,checkNum,checkNumOld);
				return;
			}
			UpdateStatuses("INNER JOIN claimproc ON claimproc.ClaimNum=etrans835attach.ClaimNum "
				+"WHERE claimproc.ClaimPaymentNum="+POut.Long(claimPaymentNum)+" AND claimproc.ClaimNum!=0",checkNum,checkNumOld);
		}

		///<summary>After claims were taken out of an insurance payment with this check number, or the payment was deleted: their ERAs with this number, as UpdateStatusesForPayment.</summary>
		public static void UpdateStatusesForDetached(List<long> listClaimNums,string checkNum) {
			if(listClaimNums==null || listClaimNums.Count==0 || string.IsNullOrWhiteSpace(checkNum) || Api.ApiClaims.IsClaimsAreaServed()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listClaimNums,checkNum);
				return;
			}
			UpdateStatuses("WHERE etrans835attach.ClaimNum IN ("+string.Join(",",listClaimNums.Select(x => POut.Long(x)))+") AND etrans835attach.ClaimNum!=0","",checkNum);
		}

		private static void UpdateStatuses(string joinAndWhere,string checkNum,string checkNumGone) {
			List<Etrans835> listEtrans835s;
			try {
				string command="SELECT DISTINCT etrans835.* FROM etrans835 INNER JOIN etrans835attach ON etrans835attach.EtransNum=etrans835.EtransNum "+joinAndWhere;
				listEtrans835s=Crud.Etrans835Crud.SelectMany(command).FindAll(x => EraPaymentLookups.IsSameCheckNum(checkNumGone,x.TransRefNum)
					|| (EraPaymentLookups.IsSameCheckNum(checkNum,x.TransRefNum) && !x.Status.In(X835Status.Finalized,X835Status.FinalizedSomeDetached,X835Status.FinalizedAllDetached)));
			}
			catch(Exception ex) {
				LogStatusNotUpdated("the ERAs of an insurance payment's claims",ex);
				return;
			}
			for(int i=0;i<listEtrans835s.Count;i++) {
				try {
					UpdateStatus(listEtrans835s[i]);
				}
				catch(Exception ex) {
					LogStatusNotUpdated("the ERA of etrans "+listEtrans835s[i].EtransNum.ToString(CultureInfo.InvariantCulture),ex);
				}
			}
		}

		///<summary>The exception's type only: a database's message can quote values.</summary>
		private static void LogStatusNotUpdated(string eras,Exception ex) {
			ODException.SwallowAnyException(() => Logger.WriteLine("The stored status of "+eras+" stays as it was after a payment was saved: "+ex.GetType().Name,"Eclaims"));
		}

		///<summary>From the ERA's file and what the claims have now. A file that cannot be read, or is not this ERA's, throws.</summary>
		private static void UpdateStatus(Etrans835 etrans835) {
			Etrans etrans=Etranss.GetEtrans(etrans835.EtransNum);
			X835 x835=new X835(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),etrans.TranSetId835,Etrans835Attaches.GetForEtrans(etrans.EtransNum));
			if(!EraPaymentLookups.IsSameCheckNum(x835.TransRefNum,etrans835.TransRefNum)) {
				throw new ODException("The ERA's file has another check number than its record.");
			}
			Upsert(etrans835,x835);
		}

		#endregion Methods - Modify
		#region Methods - Misc
		#endregion Methods - Misc

		#region M2-ERA: ERAs Automatically Processed report filters (Open Dental 25.4)
		///<summary>Removes, at the same index from both lists, the ERAs that the ERAs Automatically Processed report hides: with doShowPreAuths false,
		///ERAs whose claims are all predeterminations; with doShowZeroPayments false, ERAs whose total payment is zero. The lists must be 1:1 and in the
		///same order (EtransL.GetEraDataFiltered). The ERA text is loaded only when it is asked.</summary>
		public static void RemoveHiddenForAutoProcessedReport(List<Etrans> listEtrans,List<Etrans835> listEtrans835s,bool doShowPreAuths,
			bool doShowZeroPayments)
		{
			Meth.NoCheckMiddleTierRole();
			if((doShowPreAuths && doShowZeroPayments) || listEtrans==null || listEtrans835s==null) {
				return;
			}
			Dictionary<long,string> dictMessageTexts=new Dictionary<long,string>();
			//Without PreAuths all of them; without $0 payments those of $0, whose amount may be one that could not be read.
			List<long> listEtransMessageTextNums=listEtrans.Where((x,i) => x!=null && x.EtransMessageTextNum!=0 && (!doShowPreAuths || (i<listEtrans835s.Count && listEtrans835s[i]!=null && CompareDouble.IsZero(listEtrans835s[i].InsPaid))))
				.Select(x => x.EtransMessageTextNum).Distinct().ToList();
			if(listEtransMessageTextNums.Count>0) {
				dictMessageTexts=EtransMessageTexts.GetMessageTexts(listEtransMessageTextNums);
			}
			for(int i=Math.Min(listEtrans.Count,listEtrans835s.Count)-1;i>=0;i--) {
				Etrans etrans=listEtrans[i];
				string messageText835="";
				if(etrans!=null && dictMessageTexts.ContainsKey(etrans.EtransMessageTextNum)) {
					messageText835=dictMessageTexts[etrans.EtransMessageTextNum];
				}
				if(!IsHiddenForAutoProcessedReport(listEtrans835s[i],messageText835,etrans?.TranSetId835,doShowPreAuths,doShowZeroPayments,etrans)) {
					continue;
				}
				listEtrans.RemoveAt(i);
				listEtrans835s.RemoveAt(i);
			}
		}

		///<summary>True when the report hides this ERA: Show $0 Payments is off and the ERA's total payment (BPR02, etrans835.InsPaid) is zero, or Show
		///PreAuths is off and every claim on the ERA is a predetermination (see IsPreauthOnly). Both on: never hidden. An amount that could not be read is stored as
		///zero, and is no $0 payment. etrans: the row, when it is there, for which payment of the file is meant.</summary>
		public static bool IsHiddenForAutoProcessedReport(Etrans835 etrans835,string messageText835,string tranSetId835,bool doShowPreAuths,
			bool doShowZeroPayments,Etrans etrans=null)
		{
			Meth.NoCheckMiddleTierRole();
			if(!doShowZeroPayments && etrans835!=null && CompareDouble.IsZero(etrans835.InsPaid) && !IsPaymentAmountNotRead(messageText835,tranSetId835,etrans)) {
				return true;
			}
			if(!doShowPreAuths && IsPreauthOnly(messageText835,tranSetId835,etrans)) {
				return true;
			}
			return false;
		}

		///<summary>True when the 835 has at least one claim (CLP loop) and every claim is a predetermination (CLP02 = 25, "Predetermination Pricing
		///Only - No Payment", the same test as Hx835_Claim.IsPreauth). Looks at the EOB (transaction set) the etrans stands for; an etrans from 14.2
		///and older with a blank TranSetId835 stands for every EOB in the file. False for text that is not X12. Reads the segments only, no
		///database.</summary>
		public static bool IsPreauthOnly(string messageText835,string tranSetId835,Etrans etrans=null) {
			Meth.NoCheckMiddleTierRole();
			List<X12Transaction> listX12Transactions=GetX12Transactions(messageText835,tranSetId835,etrans);
			List<X12Segment> listSegmentsClp=listX12Transactions
				.Where(x => x.Segments!=null)
				.SelectMany(x => x.Segments)
				.Where(x => x!=null && x.SegmentID=="CLP")
				.ToList();
			return listSegmentsClp.Count>0 && listSegmentsClp.All(x => x.Get(2)=="25");
		}

		///<summary>True when the ERA doesn't say how much was paid, or it can't be read (EraNotRead).</summary>
		private static bool IsPaymentAmountNotRead(string messageText835,string tranSetId835,Etrans etrans) {
			return GetX12Transactions(messageText835,tranSetId835,etrans).Any(x => {
				string amount=x.Segments?.FirstOrDefault(y => y.SegmentID=="BPR")?.Get(2)??"";
				return amount.Trim()=="" || !EraNotRead.TryReadAmount(amount,out decimal _);
			});
		}

		///<summary>The payment that the etrans stands for, or all of the file for one from 14.2 and older with a blank TranSetId835. Empty for text that is not X12.</summary>
		private static List<X12Transaction> GetX12Transactions(string messageText835,string tranSetId835,Etrans etrans) {
			X12object x12object=X12object.ToX12object(messageText835);
			List<X12Transaction> listX12Transactions=x12object==null ? new List<X12Transaction>() : EraTransactions.GetAll(x12object);
			if(listX12Transactions.Count<2 || string.IsNullOrEmpty(tranSetId835)) {
				return listX12Transactions;
			}
			return new List<X12Transaction>() { listX12Transactions[EraTransactions.GetIndex(listX12Transactions,etrans,tranSetId835,out int _)] };
		}
		#endregion M2-ERA: ERAs Automatically Processed report filters (Open Dental 25.4)
	}

	///<summary>M2-ERA (Open Dental 25.4): the Show PreAuths and Show $0 Payments choices of the ERAs Automatically Processed report, remembered per
	///user (UserNum) while the program runs. Both default to on, which shows what 24.3 showed. Kept in memory: a userodpref row would need a new
	///UserOdFkeyType value, which belongs to the registry packages (see docs/port-notes/M2-ERA.md).</summary>
	public class EraAutoProcessedReportFilters {
		private static readonly object _lock=new object();
		private static readonly Dictionary<long,EraAutoProcessedReportFilters> _dictByUserNum=new Dictionary<long,EraAutoProcessedReportFilters>();
		///<summary>Show ERAs whose claims are all predeterminations.</summary>
		public bool DoShowPreAuths=true;
		///<summary>Show ERAs whose total payment is zero.</summary>
		public bool DoShowZeroPayments=true;

		///<summary>The choices the user made last in this session, or the defaults (both on). Returns a copy.</summary>
		public static EraAutoProcessedReportFilters GetForUser(long userNum) {
			lock(_lock) {
				if(_dictByUserNum.TryGetValue(userNum,out EraAutoProcessedReportFilters filters)) {
					return new EraAutoProcessedReportFilters() { DoShowPreAuths=filters.DoShowPreAuths,DoShowZeroPayments=filters.DoShowZeroPayments };
				}
			}
			return new EraAutoProcessedReportFilters();
		}

		///<summary>Remembers the user's choices for the rest of the session.</summary>
		public static void SetForUser(long userNum,bool doShowPreAuths,bool doShowZeroPayments) {
			lock(_lock) {
				_dictByUserNum[userNum]=new EraAutoProcessedReportFilters() { DoShowPreAuths=doShowPreAuths,DoShowZeroPayments=doShowZeroPayments };
			}
		}

		///<summary>Forgets every user's choices. For tests.</summary>
		public static void ClearAll() {
			lock(_lock) {
				_dictByUserNum.Clear();
			}
		}
	}
}