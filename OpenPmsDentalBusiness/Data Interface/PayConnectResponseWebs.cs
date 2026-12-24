using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class PayConnectResponseWebs{
		#region Get Methods	
		///<summary>Gets one PayConnectResponseWeb from the db.</summary>
		public static PayConnectResponseWeb GetOne(long payConnectResponseWebNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<PayConnectResponseWeb>(MethodBase.GetCurrentMethod(),payConnectResponseWebNum);
			}
			return Crud.PayConnectResponseWebCrud.SelectOne(payConnectResponseWebNum);
		}

		public static PayConnectResponseWeb GetOneByPayNum(long payNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<PayConnectResponseWeb>(MethodBase.GetCurrentMethod(),payNum);
			}
			string command=$"SELECT * FROM payconnectresponseweb WHERE PayNum={POut.Long(payNum)}";
			return Crud.PayConnectResponseWebCrud.SelectOne(command);
		}

		public static PayConnectResponseWeb GetOneByRefNumber(string refNumber) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<PayConnectResponseWeb>(MethodBase.GetCurrentMethod(),refNumber);
			}
			string command=$"SELECT * FROM payconnectresponseweb WHERE RefNumber='{POut.String(refNumber)}'";
			return Crud.PayConnectResponseWebCrud.SelectOne(command);
		}

		///<summary>Gets all PayConnectResponseWebs that have a status of Pending from the db.</summary>
		public static List<PayConnectResponseWeb> GetAllPending() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<PayConnectResponseWeb>>(MethodBase.GetCurrentMethod());
			}
			return Crud.PayConnectResponseWebCrud.SelectMany("SELECT * FROM payconnectresponseweb WHERE ProcessingStatus='"+PayConnectWebStatus.Pending.ToString()+"'");
		}
		#endregion Get Methods

		#region Insert
		///<summary>The payment's note, which the answer keeps a copy of, without a whole card number that somebody typed into it (docs/specs/api-ledger.md, section 9, number 77).</summary>
		private static void MaskCardNumbers(PayConnectResponseWeb payConnectResponseWeb) {
			if(payConnectResponseWeb.PayNote!=null) {
				payConnectResponseWeb.PayNote=VendorDirect.CardNote.WithoutCardNumbers(payConnectResponseWeb.PayNote,null,payConnectResponseWeb.RefNumber);
			}
		}

		///<summary></summary>
		public static long Insert(PayConnectResponseWeb payConnectResponseWeb){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				payConnectResponseWeb.PayConnectResponseWebNum=Meth.GetLong(MethodBase.GetCurrentMethod(),payConnectResponseWeb);
				return payConnectResponseWeb.PayConnectResponseWebNum;
			}
			MaskCardNumbers(payConnectResponseWeb);
			return Crud.PayConnectResponseWebCrud.Insert(payConnectResponseWeb);
		}
		#endregion Insert

		#region Update
		///<summary></summary>
		public static void Update(PayConnectResponseWeb payConnectResponseWeb){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),payConnectResponseWeb);
				return;
			}
			MaskCardNumbers(payConnectResponseWeb);
			Crud.PayConnectResponseWebCrud.Update(payConnectResponseWeb);
		}
		#endregion Update

		#region Misc Methods
		public static void HandleResponseError(PayConnectResponseWeb responseWeb,string resStr) {
			responseWeb.LastResponseStr=resStr;
			if(responseWeb.ProcessingStatus==PayConnectWebStatus.Created) {
				responseWeb.ProcessingStatus=PayConnectWebStatus.CreatedError;
			}
			else if(responseWeb.ProcessingStatus==PayConnectWebStatus.Pending) {
				responseWeb.ProcessingStatus=PayConnectWebStatus.PendingError;
			}
			else {
				responseWeb.ProcessingStatus=PayConnectWebStatus.UnknownError;
			}
			responseWeb.DateTimeLastError=MiscData.GetNowDateTime();
		}
		#endregion Misc Methods
	}
}