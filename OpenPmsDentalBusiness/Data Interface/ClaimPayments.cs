using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class ClaimPayments {
		///<summary></summary>
		public static DataTable GetForClaim(long claimNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),claimNum);
			}
			DataTable table=new DataTable();
			table.Columns.Add("amount");
			table.Columns.Add("payType");
			table.Columns.Add("BankBranch");
			table.Columns.Add("ClaimPaymentNum");
			table.Columns.Add("checkDate");
			table.Columns.Add("CheckNum");
			table.Columns.Add("Note");
			List<DataRow> listDataRows=new List<DataRow>();
			string command="SELECT BankBranch,claimpayment.ClaimPaymentNum,CheckNum,CheckDate,"
				+"SUM(claimproc.InsPayAmt) amount,Note,PayType "
				+"FROM claimpayment,claimproc "
				+"WHERE claimpayment.ClaimPaymentNum = claimproc.ClaimPaymentNum "
				+"AND claimproc.ClaimNum = '"+POut.Long(claimNum)+"' "
				+"GROUP BY claimpayment.ClaimPaymentNum, BankBranch, CheckDate, CheckNum, Note, PayType";
			DataTable tableRaw=Db.GetTable(command);
			DateTime date;
			for(int i=0;i<tableRaw.Rows.Count;i++) {
				DataRow dataRow=table.NewRow();
				dataRow["amount"]=PIn.Double(tableRaw.Rows[i]["amount"].ToString()).ToStringNetFx("F");
				dataRow["payType"]=Defs.GetName(DefCat.InsurancePaymentType,PIn.Long(tableRaw.Rows[i]["PayType"].ToString()));
				dataRow["BankBranch"]=tableRaw.Rows[i]["BankBranch"].ToString();
				dataRow["ClaimPaymentNum"]=tableRaw.Rows[i]["ClaimPaymentNum"].ToString();
				date=PIn.Date(tableRaw.Rows[i]["CheckDate"].ToString());
				dataRow["checkDate"]=date.ToShortDateString();
				dataRow["CheckNum"]=tableRaw.Rows[i]["CheckNum"].ToString();
				dataRow["Note"]=tableRaw.Rows[i]["Note"].ToString();
				table.Rows.Add(dataRow);
			}
			return table;
		}
		
		///<summary>Gets all claimpayments of the specified claimpayment type, within the specified date range and from the specified clinic. 
		///No clinics means all clinics, 0 for claimpaytype means all types.</summary>
		public static DataTable GetForDateRange(DateTime dateFrom,DateTime dateTo,List<long> listClinicNums,long claimpayGroup) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateFrom,dateTo,listClinicNums,claimpayGroup);
			}
			string command="SELECT claimpayment.*,"
				+"(CASE WHEN (SELECT COUNT(*) FROM eobattach WHERE eobattach.ClaimPaymentNum=claimpayment.ClaimPaymentNum)>0 THEN 1 ELSE 0 END) hasEobAttach "
				+"FROM claimpayment "
				+"WHERE CheckDate >= "+POut.Date(dateFrom)+" "
				+"AND CheckDate <= "+POut.Date(dateTo)+" ";
			command+=Clinics.GetAndInClinics("ClinicNum",listClinicNums);
			if(claimpayGroup!=0) {
				command+="AND PayGroup="+POut.Long(claimpayGroup)+" ";
			}
			command+="ORDER BY CheckDate";
			return Db.GetTable(command);
		}

		public static List<ClaimPayment> GetClaimPaymentsWithEobAttach(List<long> listClaimPaymentNums) {
			if(listClaimPaymentNums.Count==0) {
				return new List<ClaimPayment>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ClaimPayment>>(MethodBase.GetCurrentMethod(),listClaimPaymentNums);
			}
			string command="SELECT * "
				+"FROM claimpayment "
				+"INNER JOIN eobattach ON eobattach.ClaimPaymentNum=claimpayment.ClaimPaymentNum "
				+"WHERE claimpayment.ClaimPaymentNum IN("+string.Join(",",listClaimPaymentNums.Select(x => POut.Long(x)))+") "
				+"GROUP BY claimpayment.ClaimPaymentNum";
			return Crud.ClaimPaymentCrud.SelectMany(command);
		}

		public static List<ClaimPayment> GetByClaimPaymentNums(List<long> listClaimPaymentNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ClaimPayment>>(MethodBase.GetCurrentMethod(),listClaimPaymentNums);
			}
			if(listClaimPaymentNums.Count==0) {
				return new List<ClaimPayment>();
			}
			string command="SELECT * "
				+"FROM claimpayment "
				+"WHERE ClaimPaymentNum IN("+string.Join(",",listClaimPaymentNums.Select(x => POut.Long(x)))+")";
			return Crud.ClaimPaymentCrud.SelectMany(command);
		}

		///<summary>Gets all unattached claimpayments for display in a new deposit.  Excludes payments before dateStart and partials.</summary>
		public static List<ClaimPayment> GetForDeposit(DateTime dateStart,List<long> listClinicNums,List<long> listPayTypes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ClaimPayment>>(MethodBase.GetCurrentMethod(),dateStart,listClinicNums,listPayTypes);
			}
			string command=
				"SELECT * FROM claimpayment "
				+"INNER JOIN definition ON claimpayment.PayType=definition.DefNum "
				+"WHERE DepositNum = 0 "
				+"AND definition.ItemValue='' "//Check if payment type should show in the deposit slip.  'N'=not show, empty string means should show.
				+"AND CheckDate >= "+POut.Date(dateStart);
			command+=Clinics.GetAndInClinics("ClinicNum",listClinicNums);
			for(int i=0;i<listPayTypes.Count;i++) {
				if(i==0) {
					command+=" AND PayType IN ("+listPayTypes[0];
				}
				else {
					command+=","+listPayTypes[i];
				}
				if(i==listPayTypes.Count-1) {
					command+=")";
				}
			}
			command+=" AND IsPartial=0"//Don't let users attach partial insurance payments to deposits.
				+" AND CheckAmt!=0"//Users kept complaining about zero dollar insurance payments showing up, so don't show them.
				//Order by the date on the check, and then the incremental order of the creation of each payment (doesn't affect random primary keys).
				//It was an internal complaint that checks on the same date show up in a 'random' order.
				//The real fix for this issue would be to add a time column and order by it by that instead of the PK.
				+" ORDER BY CheckDate,ClaimPaymentNum";//Not usual pattern to order by PK
			return Crud.ClaimPaymentCrud.SelectMany(command);
		}

		///<summary>Gets all claimpayments for one specific deposit.</summary>
		public static ClaimPayment[] GetForDeposit(long depositNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ClaimPayment[]>(MethodBase.GetCurrentMethod(),depositNum);
			}
			string command=
				"SELECT * FROM claimpayment "
				+"INNER JOIN definition ON claimpayment.PayType=definition.DefNum "
				+"WHERE DepositNum = "+POut.Long(depositNum)
				+" AND definition.ItemValue=''"//Check if payment type should show in the deposit slip.  'N'=not show, empty string means should show.
				//Order by the date on the check, and then the incremental order of the creation of each payment (doesn't affect random primary keys).
				//It was an internal complaint that checks on the same date show up in a 'random' order.
				//The real fix for this issue would be to add a time column and order by it by that instead of the PK.
				+" ORDER BY CheckDate,ClaimPaymentNum";//Not usual pattern to order by PK
			return Crud.ClaimPaymentCrud.SelectMany(command).ToArray();
		}

		///<summary>Gets one claimpayment directly from database.</summary>
		public static ClaimPayment GetOne(long claimPaymentNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ClaimPayment>(MethodBase.GetCurrentMethod(),claimPaymentNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Claims)) {//API-READS: null for one that is gone, as below; throws ApiException when there is no answer
				return Api.Rows.ApiRows.Get<ClaimPayment>(claimPaymentNum);
			}
			string command=
				"SELECT * FROM claimpayment "
				+"WHERE ClaimPaymentNum = "+POut.Long(claimPaymentNum);
			return Crud.ClaimPaymentCrud.SelectOne(command);
		}

		///<summary>Gets a list of ClaimPayments from the db. Returns an empty list if not found.</summary>
		public static List<ClaimPayment> GetClaimPaymentsForApi(int limit,int offset,DateTime dateSecEdit) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ClaimPayment>>(MethodBase.GetCurrentMethod(),limit,offset,dateSecEdit);
			}
			string command="SELECT * FROM claimpayment ";
			if(dateSecEdit>DateTime.MinValue) {
				command+="WHERE SecDateTEdit >="+POut.DateT(dateSecEdit)+" ";
			}
			command+="ORDER BY ClaimPaymentNum DESC "
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.ClaimPaymentCrud.SelectMany(command);
		}

		///<summary>Returns the number of partial batch insurance payments or if there are any claimprocs with status Received that have InsPayAmts but 
		///are not associated to a claim payment. Used to warn users that reports will be inaccurate until insurance payments are finalized.</summary>
		public static int GetPartialPaymentsCount() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod());
			}
			//Union together two queries that look for incomplete insurance payments.
			//The first query will look for any partial batch insurance payments.
			//The second query will look for any claim payments (InsPayAmt > 0) that do not have a claim payment (no check / not finalized).
			string command=@"
				SELECT COUNT(*) 
				FROM ((SELECT claimpayment.ClaimPaymentNum 
					FROM claimpayment 
					WHERE claimpayment.IsPartial = 1 
					AND claimpayment.CheckDate <= "+POut.Date(DateTime.Now)+@" 
					AND claimpayment.CheckDate >= "+POut.Date(DateTime.Now.AddMonths(-1))+@")
						UNION ALL
					(SELECT claimproc.ClaimProcNum 
					FROM claimproc
					WHERE claimproc.ClaimPaymentNum = 0
					AND claimproc.InsPayAmt != 0 
					AND claimproc.Status IN("+POut.Int((int)ClaimProcStatus.Received)+","+POut.Int((int)ClaimProcStatus.Supplemental)+","
					+POut.Int((int)ClaimProcStatus.CapClaim)+@") 
					AND claimproc.DateEntry <= "+POut.Date(DateTime.Now)+@" 
					AND claimproc.DateEntry >= "+POut.Date(DateTime.Now.AddMonths(-1))+@"
					AND claimproc.IsTransfer=0
					GROUP BY claimproc.ClaimNum)
				) partialpayments";//claimproc.DateEntry is updated when payment is received.
			return PIn.Int(Db.GetCount(command),false);
		}

		///<summary></summary>
		public static long Insert(ClaimPayment claimPayment) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				claimPayment.ClaimPaymentNum=Meth.GetLong(MethodBase.GetCurrentMethod(),claimPayment);
				return claimPayment.ClaimPaymentNum;
			}
			//Security.CurUser.UserNum gets set on MT by the DtoProcessor so it matches the user from the client WS.
			claimPayment.SecUserNumEntry=Security.CurUser.UserNum;
			claimPayment.Note=GetNoteToStore(claimPayment);
			return Crud.ClaimPaymentCrud.Insert(claimPayment);
		}

		///<summary>The note as it is stored: a whole card number that somebody typed into it is not (docs/specs/api-ledger.md, section 9, number 77). The check's number stays, those of the electronic
		///remittance advice and of the PaySuite payment it came from, and those that stood behind a processor's label in the stored note or that a card run wrote there.</summary>
		public static string GetNoteToStore(ClaimPayment claimPayment) {
			Meth.NoCheckMiddleTierRole();
			if(claimPayment.Note==null) {
				return null;
			}
			string note=GetNoteOfNew(claimPayment);
			if(note==claimPayment.Note || claimPayment.ClaimPaymentNum==0) {
				return note;
			}
			return VendorDirect.CardNote.WithoutCardNumbers(claimPayment.Note,claimPayment.ProcessorNote+"\n"+GetOne(claimPayment.ClaimPaymentNum)?.Note,
				GetNumbersOfRows(claimPayment.ClaimPaymentNum).Append(claimPayment.CheckNum).ToArray());
		}

		///<summary>GetNoteToStore for a payment that is not saved yet: nothing of it is stored, so nothing is looked up.</summary>
		public static string GetNoteOfNew(ClaimPayment claimPayment) {
			Meth.NoCheckMiddleTierRole();
			return claimPayment.Note==null ? null : VendorDirect.CardNote.WithoutCardNumbers(claimPayment.Note,claimPayment.ProcessorNote,claimPayment.CheckNum);
		}

		///<summary>The check or trace number of an electronic remittance advice, which can be longer than the payment's column: the payment then has its beginning, as always, and
		///its note the whole number, to look for at the bank. ERAs are compared by their own number (etrans835.TransRefNum), never by the payment's.</summary>
		public static void SetCheckNum(ClaimPayment claimPayment,string checkNum) {
			Meth.NoCheckMiddleTierRole();
			claimPayment.CheckNum=TextFit.Start(checkNum,ColumnWidths.Get<ClaimPayment>(nameof(ClaimPayment.CheckNum)));
			if(claimPayment.CheckNum==(checkNum??"")) {
				return;
			}
			string noteNum=Lans.g("X835","Check or EFT trace number:")+" "+checkNum;
			claimPayment.Note=string.IsNullOrEmpty(claimPayment.Note) ? noteNum : claimPayment.Note+"\r\n"+noteNum;
			claimPayment.ProcessorNote=checkNum;//not a card's number, however many digits it has (GetNoteToStore)
		}

		///<summary>The numbers that the payment's own rows have: those of its electronic remittance advice (835) and of PaySuite.</summary>
		public static List<string> GetNumbersOfRows(long claimPaymentNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod(),claimPaymentNum);
			}
			string num=POut.Long(claimPaymentNum);
			string command="SELECT etrans835.TransRefNum FROM claimproc INNER JOIN etrans835attach ON etrans835attach.ClaimNum=claimproc.ClaimNum "
				+"INNER JOIN etrans835 ON etrans835.EtransNum=etrans835attach.EtransNum WHERE claimproc.ClaimPaymentNum="+num
				+" UNION SELECT PaymentId FROM paysuitepayment WHERE ClaimPaymentNum="+num+" UNION SELECT PaymentReference FROM paysuitepayment WHERE ClaimPaymentNum="+num
				+" UNION SELECT AssociatedPaymentId FROM paysuitepayment WHERE ClaimPaymentNum="+num;
			return Db.GetListString(command);
		}

		///<summary>If trying to change the amount and attached to a deposit, it will throw an error, so surround with try catch.</summary>
		public static void Update(ClaimPayment claimPayment,bool isDepNew=false){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),claimPayment,isDepNew);
				return;
			}
			string checkNumOld=null;//null when it was not read
			if(!isDepNew && claimPayment.DepositNum!=0 && PrefC.GetBool(PrefName.ShowAutoDeposit)) {
				//Each kind of payment added up by itself: joined together, each amount counted once for every payment of the other kind.
				string cmd="SELECT deposit.Amount,"
					+"(SELECT COALESCE(SUM(claimpayment.CheckAmt),0) FROM claimpayment WHERE claimpayment.DepositNum=deposit.DepositNum "
						+"AND claimpayment.ClaimPaymentNum!="+POut.Long(claimPayment.ClaimPaymentNum)+")"
					+"+(SELECT COALESCE(SUM(payment.PayAmt),0) FROM payment WHERE payment.DepositNum=deposit.DepositNum) depAmtOthers,"
					+"(SELECT COUNT(*) FROM claimpayment WHERE claimpayment.ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+" AND claimpayment.DepositNum=deposit.DepositNum "
						+"AND ABS(claimpayment.CheckAmt-("+POut.Double(claimPayment.CheckAmt)+"))<0.005) countUnchanged,"
					+"(SELECT claimpayment.CheckNum FROM claimpayment WHERE claimpayment.ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+") checkNumOld "
					+"FROM deposit "
					+"WHERE deposit.DepositNum="+POut.Long(claimPayment.DepositNum);
				DataTable table=Db.GetTable(cmd);
				if(table.Rows.Count==0) {
					claimPayment.DepositNum=0;
				}
				else if(PIn.Long(table.Rows[0]["countUnchanged"].ToString())==0//on this deposit already with this amount: nothing about the deposit changes
					&& !CompareDouble.IsEqual(PIn.Double(table.Rows[0]["depAmtOthers"].ToString())+claimPayment.CheckAmt,PIn.Double(table.Rows[0]["Amount"].ToString())))
				{
					throw new ApplicationException(Lans.g("ClaimPayments","Not allowed to change the amount on checks attached to deposits."));
				}
				if(table.Rows.Count>0) {
					checkNumOld=PIn.String(table.Rows[0]["checkNumOld"].ToString());
				}
			}
			else {
				string command="SELECT DepositNum,CheckAmt,CheckNum FROM claimpayment "
				+"WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum);
				DataTable table=Db.GetTable(command);
				if(table.Rows.Count==0){
					return;
				}
				if(table.Rows[0][0].ToString()!="0"//if claimpayment is already attached to a deposit
					&& PIn.Double(table.Rows[0][1].ToString())!=claimPayment.CheckAmt)//and checkAmt changes
				{
					throw new ApplicationException(Lans.g("ClaimPayments","Not allowed to change the amount on checks attached to deposits."));
				}
				checkNumOld=PIn.String(table.Rows[0]["CheckNum"].ToString());
			}
			claimPayment.Note=GetNoteToStore(claimPayment);
			Crud.ClaimPaymentCrud.Update(claimPayment);
			if((claimPayment.CheckNum??"")!=checkNumOld) {
				Etrans835s.UpdateStatusesForPayment(claimPayment.ClaimPaymentNum,claimPayment.CheckNum,checkNumOld);
			}
		}

		///<summary>Surround by try catch, because it will throw an exception if trying to delete a claimpayment attached to a deposit or if there are eobs attached.</summary>
		public static void Delete(ClaimPayment claimPayment){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),claimPayment);
				return;
			}
			//validate deposits
			string command="SELECT DepositNum,CheckNum FROM claimpayment "
				+"WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum);
			DataTable table=Db.GetTable(command);
			if(table.Rows.Count==0){
				return;
			}
			string checkNum=PIn.String(table.Rows[0]["CheckNum"].ToString());
			if(table.Rows[0][0].ToString()!="0" && !HasAutoDeposit(claimPayment)){//if claimpayment is already attached to a deposit and was not created automatically
				throw new ApplicationException(Lans.g("ClaimPayments","Not allowed to delete a payment attached to a deposit."));
			}
			//validate eobs
			command="SELECT COUNT(*) FROM eobattach WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum);
			if(Db.GetScalar(command)!="0") {
				throw new ApplicationException(Lans.g("ClaimPayments","Not allowed to delete this payment because EOBs are attached."));
			}
			if(table.Rows[0][0].ToString()!="0") {//deposit was created automatically. Delete deposit.
				Deposit deposit=Deposits.GetOne(claimPayment.DepositNum);
				if(deposit!=null) {
					Deposits.Delete(deposit);
				}
			}
			List<long> listClaimNums=new List<long>();
			if(!string.IsNullOrWhiteSpace(checkNum)) {//Without a number no ERA was entered by it.
				listClaimNums=Db.GetListLong("SELECT DISTINCT ClaimNum FROM claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
			}
			command="UPDATE claimproc SET "
				+"DateInsFinalized='0001-01-01' "
				+"WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+" "
				+"AND (SELECT SecDateEntry FROM claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+")=CURDATE()";
			Db.NonQ(command);
			command= "UPDATE claimproc SET "
				+"ClaimPaymentNum=0 "
				+"WHERE claimpaymentNum="+POut.Long(claimPayment.ClaimPaymentNum);
			//MessageBox.Show(string command);
			Db.NonQ(command);
			command= "DELETE FROM claimpayment "
				+"WHERE ClaimPaymentnum ="+POut.Long(claimPayment.ClaimPaymentNum);
			//MessageBox.Show(string command);
 			Db.NonQ(command);
			Etrans835s.UpdateStatusesForDetached(listClaimNums,checkNum);
		}

		///<summary>Returns the number of payments from the passed in claimpaymentnums that are attached to a deposit other than IgnoreDepositNum.</summary>
		public static int GetCountAttachedToDeposit(List<long> listClaimPaymentNums,long ignoreDepositNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),listClaimPaymentNums,ignoreDepositNum);
			}
			if(listClaimPaymentNums.Count==0) {
				return 0;
			}
			string command="";
			command="SELECT COUNT(*) FROM claimpayment WHERE ClaimPaymentNum IN("+string.Join(",",listClaimPaymentNums)+") AND DepositNum!=0";
			if(ignoreDepositNum!=0) {
				command+=" AND DepositNum!="+POut.Long(ignoreDepositNum);
			}
			return PIn.Int(Db.GetCount(command));
		}

		///<summary>Whether the signed-in user may delete this payment or change its claims (ANS-ACCESS, Six permissions): an unfinished (partial) one with Insurance Payment Create, or as any other with
		///Insurance Payment Edit, within its date limit and the lock date. Unless suppressed, a message says so when not.</summary>
		public static bool IsChangeAuthorized(ClaimPayment claimPayment,bool suppressMessage) {
			Meth.NoCheckMiddleTierRole();
			if(claimPayment.IsPartial && Security.IsAuthorized(EnumPermType.InsPayCreate,true)) {
				return true;
			}
			return Security.IsAuthorized(EnumPermType.InsPayEdit,claimPayment.CheckDate,suppressMessage);
		}

		///<summary>Why Delete would refuse the payment, as it is stored, but for its EOBs: the text for the user, "" when it would not, or the payment is gone.</summary>
		public static string GetReasonNotDeletable(long claimPaymentNum) {
			Meth.NoCheckMiddleTierRole();
			ClaimPayment claimPayment=GetOne(claimPaymentNum);
			if(claimPayment!=null && claimPayment.DepositNum!=0 && !HasAutoDeposit(claimPayment)) {
				return Lans.g("ClaimPayments","Not allowed to delete a payment attached to a deposit.");
			}
			return "";
		}

		///<summary>True when the payment's deposit was made for it alone: the ShowAutoDeposit preference is on, and this one insurance payment is all there is on the deposit. One with a patient payment or an
		///accounting transaction is a deposit slip that staff made: its amount never follows the insurance payment's, and it is never deleted with it.</summary>
		public static bool HasAutoDeposit(ClaimPayment claimPayment) {
			if(claimPayment==null || claimPayment.DepositNum==0 || !PrefC.GetBool(PrefName.ShowAutoDeposit)) {
				return false;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),claimPayment);
			}
			string depositNum=POut.Long(claimPayment.DepositNum);
			string command="SELECT (SELECT COUNT(*) FROM claimpayment WHERE DepositNum="+depositNum+")=1 "
				+"AND NOT EXISTS(SELECT * FROM payment WHERE DepositNum="+depositNum+") "
				+"AND NOT EXISTS(SELECT * FROM transaction WHERE DepositNum="+depositNum+")";
			return Db.GetScalar(command)=="1";
		}
	}

	

	


}









