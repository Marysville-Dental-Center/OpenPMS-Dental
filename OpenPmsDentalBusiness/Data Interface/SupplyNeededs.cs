using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.SuppliesArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class SupplyNeededs {
		///<summary>Gets all SupplyNeededs.</summary>
		public static List<SupplyNeeded> CreateObjects() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyNeeded>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Supplies)) {//RD-7
				return Api.Rows.ApiRows.List<SupplyNeeded>().OrderBy(x => x.DateAdded).ThenBy(x => x.SupplyNeededNum).ToList();
			}
			string command="SELECT * FROM supplyneeded ORDER BY DateAdded,SupplyNeededNum";
			return Crud.SupplyNeededCrud.SelectMany(command);
		}

		///<summary></summary>
		public static long Insert(SupplyNeeded supplyNeeded) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				supplyNeeded.SupplyNeededNum=Meth.GetLong(MethodBase.GetCurrentMethod(),supplyNeeded);
				return supplyNeeded.SupplyNeededNum;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				return ApiRows.Insert(supplyNeeded);
			}
			return Crud.SupplyNeededCrud.Insert(supplyNeeded);
		}

		///<summary>supplyNeededOld: the entry as the window read it. Through the OpenPMS API only what differs from it is saved, and ApiFieldsChangedException when somebody else changed the same since.</summary>
		public static void Update(SupplyNeeded supplyNeeded,SupplyNeeded supplyNeededOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyNeeded,supplyNeededOld);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				ChangedFields.SaveRow(supplyNeeded,supplyNeededOld,"entry");
				return;
			}
			Crud.SupplyNeededCrud.Update(supplyNeeded);
		}

		///<summary></summary>
		public static void DeleteObject(SupplyNeeded supplyNeeded){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyNeeded);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplyCalls.Area.DeleteRow<SupplyNeeded>(supplyNeeded.SupplyNeededNum);
				return;
			}
			Crud.SupplyNeededCrud.Delete(supplyNeeded.SupplyNeededNum);
		}
	}

	


	


}