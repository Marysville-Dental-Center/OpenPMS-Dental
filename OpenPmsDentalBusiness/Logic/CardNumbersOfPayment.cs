// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, section 9, number 78): the card companies' numbers that a payment's rows of the web pages have, for a void with the ledger through the OpenPMS API. The
// payment's card transaction is asked first; after these rows the payment itself, and its note last. Read only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness {
	public static class CardNumbersOfPayment {
		///<summary>Tests only: the numbers without a database.</summary>
		public static Func<long,List<string>>? FuncGetOverride;

		///<summary>The numbers that could be voided, from the first of the two tables that has any: X-Web and Global Payments V1's web page, PayConnect's. More than one: nobody may guess.</summary>
		public static List<string> Get(long payNum) {
			if(FuncGetOverride!=null) {
				return FuncGetOverride(payNum);
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod(),payNum);
			}
			foreach(string command in new[] {
				"SELECT TransactionType,TransactionID FROM xwebresponse WHERE PaymentNum="+POut.Long(payNum)+" ORDER BY XWebResponseNum",
				"SELECT TransType,RefNumber FROM payconnectresponseweb WHERE PayNum="+POut.Long(payNum)+" ORDER BY PayConnectResponseWebNum" })
			{
				List<string> listNumbers=CardTransactionToVoid.GetNumbersToVoid(Db.GetTable(command).Rows.Cast<DataRow>().Select(x => (x[0].ToString()??"",x[1].ToString()??"")));
				if(listNumbers.Count>0) {
					return listNumbers;
				}
			}
			return new List<string>();
		}
	}
}
