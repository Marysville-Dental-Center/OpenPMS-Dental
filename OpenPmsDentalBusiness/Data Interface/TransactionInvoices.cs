using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.AccountingArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class TransactionInvoices{

		///<summary>With the document, when it is kept in the database. Null when it is gone.</summary>
		public static TransactionInvoice GetOne(long transactionInvoiceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<TransactionInvoice>(MethodBase.GetCurrentMethod(),transactionInvoiceNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Accounting)) {//RD-7
				return AccountingReads.GetInvoice(transactionInvoiceNum);
			}
			string command="SELECT * FROM transactioninvoice WHERE TransactionInvoiceNum = "+POut.Long(transactionInvoiceNum);
			return Crud.TransactionInvoiceCrud.SelectOne(command);
		}

		///<summary>Used only to get the name of the file, so we're not querying the entire document data (which could be multiple megabytes).</summary>
		public static string GetName(long transactionInvoiceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod(),transactionInvoiceNum);
			}
			string command="SELECT FileName FROM transactioninvoice WHERE TransactionInvoiceNum = "+POut.Long(transactionInvoiceNum);
			return Db.GetScalar(command);
		}

		///<summary></summary>
		public static long Insert(TransactionInvoice transactionInvoice) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				transactionInvoice.TransactionInvoiceNum=Meth.GetLong(MethodBase.GetCurrentMethod(),transactionInvoice);
				return transactionInvoice.TransactionInvoiceNum;
			}
			AccountingCalls.CheckDirect("TransactionInvoices.Insert");//routed, the document is saved with the transaction
			return Crud.TransactionInvoiceCrud.Insert(transactionInvoice);
		}

		///<summary></summary>
		public static void Delete(long transactionInvoiceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),transactionInvoiceNum);
				return;
			}
			AccountingCalls.CheckDirect("TransactionInvoices.Delete");//the same
			Crud.TransactionInvoiceCrud.Delete(transactionInvoiceNum);
		}
		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.
		#region Methods - Get

		
		///<summary>Gets one TransactionInvoice from the db.</summary>
		public static TransactionInvoice GetOne(long transactionInvoiceNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<TransactionInvoice>(MethodBase.GetCurrentMethod(),transactionInvoiceNum);
			}
			return Crud.TransactionInvoiceCrud.SelectOne(transactionInvoiceNum);
		}
		#endregion Methods - Get
		#region Methods - Modify
		///<summary></summary>
		public static void Update(TransactionInvoice transactionInvoice){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),transactionInvoice);
				return;
			}
			Crud.TransactionInvoiceCrud.Update(transactionInvoice);
		}

		#endregion Methods - Modify
		#region Methods - Misc
		

		
		#endregion Methods - Misc
		*/



	}
}